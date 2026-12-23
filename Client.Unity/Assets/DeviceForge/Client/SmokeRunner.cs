using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// Scripted run of the built player (-smoke &lt;dir&gt;): plays the whole lesson with a shot of every step
    /// (SmokeRunner.Round3.cs), then a company through the real session with every screen at several points, every set piece and
    /// card, and the ending; then writes smoke_result.json and quits. -only &lt;part&gt; limits it: a screen name, lesson, extras,
    /// cards, ending, or one of the parts that only run when asked for: eras, gallery (SmokeRunner.Round4.cs). Logged errors and missing pictures fail the run.
    /// Every shot also runs the mechanical layout checks (UI/LayoutAudit.cs, docs/LAYOUT.md §6): findings are written to
    /// smoke_result.json ("layoutCounts", "layoutViolations") and layout_report.json. They are warnings, except R5
    /// (something drawn outside the screen), which fails the run.
    /// </summary>
    public sealed partial class SmokeRunner : MonoBehaviour
    {
        public string OutputDir;
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _checks = new List<string>();
        private readonly List<UI.LayoutViolation> _layout = new List<UI.LayoutViolation>();
        private int _shot;
        private float _from;

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(type + ": " + condition + "\n" + stack);
            if (_loopState == 0 && condition.StartsWith("Layout update failed", StringComparison.Ordinal)) _loopState = 1;
        }

        // A layout loop names no element: count which ones keep changing during the next frame and report them.
        private int _loopState, _loopFrame, _loopFound;
        private readonly Dictionary<VisualElement, int> _loopCount = new Dictionary<VisualElement, int>();
        private readonly Dictionary<VisualElement, string> _loopRects = new Dictionary<VisualElement, string>();

        private void LoopMoved(GeometryChangedEvent e)
        {
            var el = (VisualElement)e.target;
            int n;
            _loopCount.TryGetValue(el, out n);
            _loopCount[el] = n + 1;
            _loopRects[el] = e.oldRect + " -> " + e.newRect;
        }

        private void FindLoop()
        {
            var root = GameApp.I != null && GameApp.I.Shell != null ? GameApp.I.Shell.Root.panel?.visualTree : null;
            if (root == null || _loopFound >= 6) return;
            if (_loopState == 1)
            {
                _loopCount.Clear(); _loopRects.Clear();
                root.Query<VisualElement>().ForEach(e => e.RegisterCallback<GeometryChangedEvent>(LoopMoved));
                _loopState = 2; _loopFrame = Time.frameCount;
            }
            else if (_loopState == 2 && Time.frameCount > _loopFrame + 2)
            {
                root.Query<VisualElement>().ForEach(e => e.UnregisterCallback<GeometryChangedEvent>(LoopMoved));
                var all = new List<KeyValuePair<VisualElement, int>>(_loopCount);
                all.Sort((a, b) => b.Value.CompareTo(a.Value));
                string s = "";
                for (int i = 0; i < all.Count && i < 12; i++) s += "\n   " + all[i].Value + "x " + UI.LayoutAudit.Path(all[i].Key) + "  " + _loopRects[all[i].Key];
                Debug.Log("[DeviceForge] layout loop after shot " + _shot + " on " + GameApp.I.Shell.Current + ":" + s);
                _loopFound++;
                _loopState = _loopFound < 6 ? 0 : 3;
            }
        }

        private bool _finished;

        private IEnumerator Start()
        {
            yield return Guarded(Run());
            if (!_finished) { _checks.Add("FAIL the run stopped half-way"); Finish(); }   // the result file is always written
        }

        private IEnumerator Run()
        {
            Directory.CreateDirectory(OutputDir);
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return Wait(0.8f);
            _from = Time.realtimeSinceStartup;
            string only = GameApp.Arg("-only") ?? IntentExtra("only");
            var shell = GameApp.I.Shell;
            CheckArt();
            // the parts of 0.3.0 run by themselves: -only eras, -only gallery (tools/shot-parallel.ps1 -Parts)
            if (string.Equals(only, "eras", StringComparison.OrdinalIgnoreCase)) { yield return Guarded(ErasPart(shell)); Finish(); yield break; }
            if (string.Equals(only, "gallery", StringComparison.OrdinalIgnoreCase)) { yield return Guarded(GalleryPart(shell)); Finish(); yield break; }
            Func<string, bool> part = p0 => only == null || string.Equals(only, p0, StringComparison.OrdinalIgnoreCase);
            if (part("lesson"))
            {
                yield return Guarded(LessonPart(shell));
                Session.NewGame(42, "Pip & Co.", 0);
                shell.Show(ScreenId.Home);
                shell.RefreshAll();
                yield return Wait(0.3f);
                if (only != null) { Finish(); yield break; }
            }
            var g = Session.G;
            g.S.Seen.Add("first.sale");   // it would play over the next shots; it has a shot of its own

            // week 0: every screen
            yield return AllScreens(shell, "start", only);

            // a tip popover on Home (touch tips open on tap / long-press; this proves the popover is clamped into the safe area)
            if (only == null || string.Equals(only, "Home", StringComparison.OrdinalIgnoreCase))
            {
                CloseAll(shell);
                shell.Show(ScreenId.Home);
                yield return Wait(0.6f);
                VisualElement target = null;
                shell.Content.Query(className: "df-has-tip").ForEach(e => { if (target == null && e.worldBound.width > 1 && e.resolvedStyle.display != DisplayStyle.None) target = e; });
                bool opened = target != null && UI.Kit.OpenTip(target);
                yield return Wait(0.3f);
                yield return Shot("start_home_tip");
                _checks.Add((opened ? "PASS" : "FAIL") + " tip popover opened on Home");
                UI.Kit.CloseTip();
            }

            bool extras = only == null || string.Equals(only, "extras", StringComparison.OrdinalIgnoreCase);
            bool cards = part("cards") || extras, ending = part("ending") || extras;
            if (only != null && (extras || cards || ending)) only = "-";   // no plain screens then

            if (extras)
            {
                // the shell's own sheets: menu, settings, the wire
                CloseAll(shell);
                Flows.OpenMenu(shell);
                yield return Wait(0.6f);
                yield return Shot("sheet_menu");
                CloseAll(shell);
                Flows.OpenSettings(shell);
                yield return Wait(0.6f);
                yield return Shot("sheet_settings");
                yield return TabShots(shell, "sheet_settings");
                CloseAll(shell);
                Flows.OpenSave(shell);
                yield return Wait(0.5f);
                yield return Shot("sheet_save");
                CloseAll(shell);
                Session.Save("smoke_start");   // so the load sheet has a row
                Flows.OpenLoad(shell);
                yield return Wait(0.5f);
                yield return Shot("sheet_load");
                CloseAll(shell);
                Flows.OpenNewGame(shell, false);
                yield return Wait(0.5f);
                yield return Shot("sheet_newgame");
                CloseAll(shell);
                Flows.OpenRename(shell);
                yield return Wait(0.5f);
                yield return Shot("sheet_rename");
                CloseAll(shell);
                Flows.OpenBankrupt(shell);
                yield return Wait(0.5f);
                yield return Shot("modal_bankrupt");
                CloseAll(shell);
                shell.ToastLayer.Clear();
                shell.Toast("Offer: Metro Mobile wants 28k Pip 1 units at $98 each", UI.Theme.Amber, UI.IconKind.Offers);
                shell.Toast("Could not save", UI.Theme.Red, UI.IconKind.Warn);
                yield return Wait(0.5f);
                yield return Shot("shell_toasts", true);
                shell.ToastLayer.Clear();

                // UI size 150%: clamps at the 640 x 360 u floor on phones; on a desktop it crosses into Regular (a rebuild)
                int before = UI.Layout.UserScale, gen = UI.Layout.Generation;
                var cls = UI.Layout.Class;
                UI.Layout.SetUserScale(150, false);
                shell.Show(ScreenId.Home);
                shell.RefreshAll();
                yield return Wait(0.8f);
                yield return Shot("start_home_ui150");
                _checks.Add("PASS ui size 150%: " + cls + " -> " + UI.Layout.Class + " (" + UI.Layout.Canvas.x.ToString("0") + "x" + UI.Layout.Canvas.y.ToString("0") + " u" + (UI.Layout.Generation != gen ? ", rebuilt" : "") + ")");
                UI.Layout.SetUserScale(before, false);
                yield return Wait(0.5f);
                _checks.Add((UI.Layout.Class == cls ? "PASS" : "FAIL") + " ui size back to " + before + "%: " + UI.Layout.Class);

                if (!Application.isMobilePlatform)
                {
                    // a window resize (desktop): the layout must follow the panel's real size
                    int w0 = Screen.width, h0 = Screen.height;
                    Screen.SetResolution(Mathf.Max(640, w0 * 3 / 4), Mathf.Max(400, h0 * 3 / 4), FullScreenMode.Windowed);
                    yield return Wait(1.2f);
                    shell.Show(ScreenId.Home);
                    shell.RefreshAll();
                    yield return Wait(0.6f);
                    yield return Shot("start_home_resized");
                    _checks.Add("PASS window resized to " + Screen.width + "x" + Screen.height + " px: " + UI.Layout.Class + " " + UI.Layout.Canvas.x.ToString("0") + "x" + UI.Layout.Canvas.y.ToString("0") + " u");
                    Screen.SetResolution(w0, h0, FullScreenMode.Windowed);
                    yield return Wait(1.2f);
                }
            }

            if (extras && GameApp.I.Preview != null)
            {
                // the bench with the shell in x-ray (the transparent device materials must survive the player build)
                CloseAll(shell);
                shell.Show(ScreenId.Bench);
                shell.RefreshAll();
                yield return Wait(0.4f);   // let the Bench push its design (and its own x-ray state) first
                (shell.CurrentScreen as BenchScreen)?.DevState("tab:shell");   // phones: the turntable is on the Shell tab
                yield return Wait(0.3f);
                GameApp.I.Preview.XRay = true;
                yield return Wait(1.0f);
                yield return Shot("bench_xray");
                GameApp.I.Preview.XRay = false;
                yield return Wait(0.4f);
                yield return BenchDraft(shell);
            }

            // the guided opening (§12.2), played through the session
            string err;
            g.StartBreakthrough(LineId.Battery, g.SuggestTeam(LineId.Battery, 1), out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Session.Changed();
            if (extras)
            {
                yield return Modal(shell, "modal_launch", Flows.OpenLaunch, p.Id, 1.0f, UI.Layout.Compact);
                yield return Modal(shell, "modal_order", Flows.OpenOrder, p.Id);
            }
            for (int w = 0; w < 30; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 10000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                {
                    if (extras && !_done.Contains("poweron"))
                        yield return Piece(shell, "poweron", "setpiece_poweron_ready", () => SetPieces.PowerOn.Play(shell, p.Id), 1.0f, false, 0, 0, () => PowerPart(shell));
                    g.CommitLaunch(p.Id, 149, 1, 4000, out err);
                }
                Restock(g, p);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            _checks.Add((p.Stock > 0 ? "PASS" : "FAIL") + " stock on the shelf at week 30 (" + p.Stock + ")");
            yield return AllScreens(shell, "wk30", only);
            if (extras) yield return States(shell);
            if (extras)
            {
                CloseAll(shell);
                shell.OpenWire();
                yield return Wait(0.6f);
                yield return Shot("sheet_wire");
                CloseAll(shell);
                SetPieces.Firsts.Show(shell);
                yield return Wait(0.9f);
                yield return Shot("moment_first_sale");
                yield return Wait(1.8f);
            }
            if (cards) yield return Guarded(CardsPart(shell, p));

            // a year later
            for (int w = 0; w < 30; w++)
            {
                Restock(g, p);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            _checks.Add((p.Stock > 0 ? "PASS" : "FAIL") + " stock on the shelf at week 60 (" + p.Stock + ")");
            yield return AllScreens(shell, "wk60", only);

            if (extras)
            {
                if (g.S.Years.Count > 0)
                {
                    // the report is paged by clicks: shoot all four pages
                    yield return Piece(shell, "yearend", "setpiece_yearend_p1", () => { if (Flows.OpenYearEnd == null) return false; Flows.OpenYearEnd(shell); return SetPieces.SetPiece.IsOpen; }, 2.4f, false, 3);
                }
                else _checks.Add("FAIL year-end report: no year closed by week 60");
                if (g.LastAwards.Count > 0)
                    yield return Piece(shell, "exponight", "setpiece_exponight", () => SetPieces.ExpoNight.Play(shell), 6.0f, false, 0, 0, () => ExpoRest("setpiece_exponight_finale"));
                yield return Guarded(FirstTrophyPart(shell, p));
                yield return Piece(shell, "tierup", "setpiece_tierup", () => { SetPieces.TierUp.Play(shell, 1, 2, null); return SetPieces.SetPiece.IsOpen; }, 1.0f, false, 0, 2.9f);
                foreach (var need in new[] { "modal_launch", "modal_order", "poweron", "launch", "reviewreveal", "reviews", "dilemma", "offer" })
                    if (!_done.Contains(need)) _checks.Add("FAIL never reached: " + need);
            }

            if (extras) yield return Guarded(RoomsPart(shell, p));
            if (ending) Session.Save("smoke_late");
            if (extras) yield return Round2(shell, p.Id);
            if (extras)
            {
                CloseAll(shell);
                yield return Guarded(TitlePart(shell));
            }
            if (ending && Session.Load("smoke_late")) yield return Guarded(EndingPart(shell));
            CloseAll(shell);

            // save and load round trip
            bool saved = Session.Save("smoke");
            int weekBefore = Session.G.S.Week;
            bool loaded = Session.Load("smoke");
            _checks.Add((saved && loaded && Session.G.S.Week == weekBefore ? "PASS" : "FAIL") + " save and load round trip");

            Finish();
        }

        /// <summary>
        /// Keeps the product on the shelf like a careful player: when stock plus batches on the way cover under 10 weeks of
        /// the recent peak, order 10 more weeks (10k to 30k). Sold-out screens would hide most of the figures.
        /// </summary>
        private static void Restock(Game g, Product p)
        {
            if (!g.OnSale(p)) return;
            double rate = 1000;
            for (int i = Math.Max(0, p.Weekly.Count - 8); i < p.Weekly.Count; i++) rate = Math.Max(rate, p.Weekly[i]);
            double covered = p.Stock - p.BulkReserved;
            foreach (var b in p.Batches) covered += b.Units;
            if (covered >= 10 * rate) return;
            string err;
            int units = Math.Min(30000, Math.Max(10000, (int)Math.Ceiling(10 * rate / 1000) * 1000));
            while (units >= 5000 && !g.OrderBatch(p.Id, units, false, out err)) units -= 5000;   // less when the deposit is too much
        }

        /// <summary>Presses an element the way a tap would: a Button through its submit path, anything else with a ClickEvent.</summary>
        private static bool Press(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            if (e is Button) { using (var ev = NavigationSubmitEvent.GetPooled()) { ev.target = e; e.SendEvent(ev); } }
            else using (var ev = ClickEvent.GetPooled()) { ev.target = e; e.SendEvent(ev); }
            return true;
        }

        private static Button FindButton(VisualElement root, params string[] texts)
        {
            Button found = null;
            root?.Query<Button>().ForEach(b => { if (found == null && b.worldBound.width > 1 && Array.IndexOf(texts, string.IsNullOrEmpty(b.text) ? b.Q<Label>("label")?.text ?? "" : b.text) >= 0) found = b; });
            return found;
        }

        /// <summary>Presses a control by name, shoots the sheet it opens and closes it again.</summary>
        private IEnumerator Sheet(Shell shell, string name)
        {
            CloseAll(shell);
            var b = shell.Content.Q(name);
            if (b == null || b.worldBound.width < 1 || !Press(b)) yield break;
            yield return Wait(0.5f);
            if (shell.ModalOpen) yield return Shot("sheet_" + name.Replace('-', '_'));
            CloseAll(shell);
        }

        /// <summary>Shoots the other tabs of the open sheet (its first tab bar); nothing happens on a sheet without one.</summary>
        private IEnumerator TabShots(Shell shell, string name)
        {
            var bar = shell.TopModal?.Q(className: "df-tabs");
            if (bar == null) yield break;
            for (int i = 1; i < bar.childCount; i++)
            {
                if (bar.panel == null) yield break;
                Press(bar[i]);
                yield return Wait(0.45f);
                yield return Shot(name + "_tab" + i);
            }
        }

        /// <summary>
        /// The panes the default screenshots never show: Compact tabs (Bench, Company, Finance, Market) and the
        /// Bench's selection / armed states, so the layout audit covers them too.
        /// </summary>
        private IEnumerator States(Shell shell)
        {
            CloseAll(shell);
            shell.Show(ScreenId.Bench);
            yield return Wait(0.6f);
            var bench = shell.CurrentScreen as BenchScreen;
            // the "arm" state takes a part off the board: snapshot every design and put it back afterwards, so the
            // states pass never changes the game the rest of the run plays (wk60 numbers, set pieces)
            var keep = new List<KeyValuePair<Design, Design>>();
            foreach (var d in Session.G.S.Designs) keep.Add(new KeyValuePair<Design, Design>(d, d.Clone()));
            if (bench != null)
            {
                foreach (var st in new[] { "select", "tab:shell", "tab:specs", "tab:issues", "tab:designs", "tab:parts" })
                {
                    bool ok = false;
                    try { ok = bench.DevState(st); } catch (Exception e) { _errors.Add("bench state " + st + ": " + e.Message); }
                    if (!ok) continue;
                    yield return Wait(0.5f);
                    yield return Shot(st == "select" ? "state_bench_locked_select" : "state_bench_" + st.Replace("tab:", "tab_"));
                    if (st == "select") try { bench.DevState("clear"); } catch (Exception) { }
                }
                try { bench.DevState("clear"); } catch (Exception) { }
                foreach (var st in new[] { "part", "why:0", "star", "build" })
                {
                    bool ok = false;
                    try { ok = bench.DevState(st); } catch (Exception e) { _errors.Add("bench state " + st + ": " + e.Message); }
                    if (!ok) continue;
                    yield return Wait(0.45f);
                    yield return Shot("state_bench_sheet_" + st.Replace(":", ""));
                    CloseAll(shell);
                }
            }
            foreach (var kv in keep)
                foreach (var f in typeof(Design).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                    if (!f.IsInitOnly) f.SetValue(kv.Key, f.GetValue(kv.Value));
            Session.Changed();
            CloseAll(shell);
            shell.Show(ScreenId.Company);
            yield return Wait(0.5f);
            var company = shell.CurrentScreen as CompanyScreen;
            if (company != null && UI.Layout.UseCompactFrame(shell.ContentSize))
            {
                for (int i = 1; i < 3; i++) { company.SelectTab(i); yield return Wait(0.5f); yield return Shot("state_company_tab" + i); }
                company.SelectTab(0);
            }
            yield return Sheet(shell, "company-why");
            CloseAll(shell);
            shell.Show(ScreenId.Finance);
            yield return Wait(0.5f);
            var finance = shell.CurrentScreen as FinanceScreen;
            if (finance != null && UI.Layout.UseCompactFrame(shell.ContentSize))
            {
                for (int i = 1; i < 5; i++) { finance.SelectTab(i); yield return Wait(1.2f); yield return Shot("state_finance_tab" + i); }
                finance.SelectTab(0);
            }
            foreach (var n in new[] { "finance-table", "money-pig" }) yield return Sheet(shell, n);
            CloseAll(shell);
            shell.Show(ScreenId.Market);
            yield return Wait(0.5f);
            var market = shell.CurrentScreen as MarketScreen;
            if (market != null)
            {
                for (int i = 1; i < 5; i++) { market.SelectTab(i); yield return Wait(0.6f); yield return Shot("state_market_tab" + i); }
                if (UI.Layout.Touch)
                {
                    // the callout behind a tap on a shelf dot
                    var chart = shell.Content.Q<MarketShelfChart>();
                    if (chart != null && chart.Dots.Count > 0)
                    {
                        chart.Tapped?.Invoke(new List<int> { chart.Dots[0].Id }, chart.DotPx(chart.Dots[0]));
                        yield return Wait(0.4f);
                        yield return Shot("state_market_dot");
                        market.CancelGesture();
                    }
                }
                market.SelectTab(0);
                yield return Wait(0.3f);
            }

            // Research: a selected tile (its drawer on Compact, the preview on Regular) and the sheets behind the strip
            CloseAll(shell);
            shell.Show(ScreenId.Research);
            yield return Wait(0.5f);
            if (UI.Layout.Touch)   // with a mouse a click on a tile starts the project, which would change the run
            {
                ResearchTile tile = null;
                shell.Content.Query<ResearchTile>().ForEach(t => { if (tile == null && t.State == TileState.Available) tile = t; });
                if (Press(tile)) { yield return Wait(0.6f); yield return Shot("state_research_tile"); shell.CurrentScreen.OnBack(); }
            }
            foreach (var n in new[] { "research-map", "research-rp", "project-0", "spec-Battery" })
            {
                var b = shell.Content.Q(n);
                if (b == null || b.worldBound.width < 1) continue;
                Press(b);
                yield return Wait(0.5f);
                if (shell.ModalOpen) yield return Shot("state_" + n.Replace('-', '_'));
                var choose = shell.TopModal?.Q("bays-choose");
                if (choose != null && Press(choose))
                {
                    yield return Wait(0.6f);
                    yield return Shot("state_research_choose");
                    _checks.Add((shell.Current == ScreenId.Research && !shell.ModalOpen ? "PASS" : "FAIL") + " Choose a project lands on the Research grid");
                    CloseAll(shell);
                    shell.CurrentScreen.OnBack();
                }
                CloseAll(shell);
            }

            // Products: the card's secondary actions and the price sheet (or the inline drawer on Wide)
            shell.Show(ScreenId.Products);
            yield return Wait(0.5f);
            yield return Sheet(shell, "product-why");
            var more = shell.Content.Q("card-more");
            if (Press(more)) { yield return Wait(0.5f); yield return Shot("state_products_more"); CloseAll(shell); }
            if (Press(shell.Content.Q("product-price"))) 
            {
                yield return Wait(0.6f);
                yield return Shot("state_products_price");
                // the price moved by about -10% (not applied): the before and after figures and the dot on the curve
                var curve = shell.TopModal?.Q<ProductPriceCurve>();
                bool moved = curve != null && curve.OnPrice != null;
                if (moved) curve.OnPrice(curve.Price * 0.9);
                else moved = Press(FindButton(shell.TopModal ?? shell.Content, "−10%"));
                if (moved) { yield return Wait(0.4f); yield return Shot("state_products_price_moved"); }
            }
            CloseAll(shell);
        }

        /// <summary>
        /// The Bench's editing states on an unlocked draft (before the first prototype), then a 7 x 13 cell body, which puts a
        /// phone's board into zoom mode. The design is put back afterwards, so the run plays on unchanged.
        /// </summary>
        private IEnumerator BenchDraft(Shell shell)
        {
            var bench = shell.CurrentScreen as BenchScreen;
            if (bench == null || Session.G.S.Designs.Count == 0) yield break;
            var d = Session.G.S.Designs[0];
            var keep = d.Clone();
            bench.DevState("clear");
            foreach (var st in new[] { "select", "arm", "battery", "big" })
            {
                bool ok = true;
                try
                {
                    if (st == "big")
                    {
                        CopyDesign(keep, d);
                        d.W = 64; d.H = 156;
                        Session.Changed();
                    }
                    else ok = bench.DevState(st);
                }
                catch (Exception e) { ok = false; _errors.Add("bench state " + st + ": " + e.Message); }
                if (!ok) continue;
                yield return Wait(0.6f);
                yield return Shot("state_bench_" + st);
                try { bench.DevState("clear"); } catch (Exception) { }
            }
            CopyDesign(keep, d);
            Session.Changed();
        }

        private static void CopyDesign(Design from, Design to)
        {
            var c = from.Clone();   // own parts list
            foreach (var f in typeof(Design).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                if (!f.IsInitOnly) f.SetValue(to, f.GetValue(c));
        }

        private IEnumerator AllScreens(Shell shell, string tag, string only)
        {
            for (int i = 0; i < Shell.RailNames.Length; i++)
            {
                var id = (ScreenId)i;
                if (only != null && !string.Equals(only, id.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                CloseAll(shell);
                shell.Show(id);
                shell.RefreshAll();
                yield return Wait(id == ScreenId.Finance ? 1.1f : 0.65f);   // its figures count up and its chart draws in for up to 0.9 s
                yield return Shot(tag + "_" + id.ToString().ToLowerInvariant());
            }
        }

        private readonly HashSet<string> _done = new HashSet<string>();

        private static void CloseAll(Shell shell)
        {
            int guard = 0;
            Flows.ClearCards();   // a card still waiting its turn would open over the next shot
            while (shell.ModalOpen && guard++ < 20) shell.CloseTopModal();
        }

        /// <summary>The moments that only happen mid-run: shot the first time each one is reachable.</summary>
        private IEnumerator Moments(Shell shell, Game g, Product p)
        {
            if (!_done.Contains("launch") && p.Review != null && p.LaunchWeek >= 0)
            {
                yield return Piece(shell, "launch", "setpiece_launch", () => SetPieces.LaunchShow.PlayNow(shell, p.Id), 0.8f, false, 0, 4.1f);
                yield return Piece(shell, "reviewreveal", "setpiece_review_cards", () => SetPieces.ReviewReveal.Play(shell, p.Id), 0.9f, false, 0, 0, () => CardsTurned(shell));
                yield return Modal(shell, "reviews", Flows.OpenReview, p.Id, 1.6f, UI.Layout.Compact);
            }
            if (!_done.Contains("dilemma") && g.S.Dilemmas.Count > 0)
            {
                var dl = g.S.Dilemmas[0];
                yield return Modal(shell, "dilemma", Flows.OpenDilemma, dl.Id);
                // the same decision dressed as another type (never chosen, put back afterwards)
                int type = dl.Type; string text = dl.Text;
                dl.Type = (int)(type == (int)DilemmaType.DefectStory ? DilemmaType.ExamPromo : DilemmaType.DefectStory);
                if (dl.Type == (int)DilemmaType.DefectStory) dl.Text = "A blog has found that 7% of " + p.Name + " units fail in the first month. Readers want to know what you will do.";
                yield return Modal(shell, "dilemma_other", Flows.OpenDilemma, dl.Id);
                dl.Type = type; dl.Text = text;
            }
            if (!_done.Contains("offer"))
            {
                Offer open = null;
                foreach (var o in g.S.Offers) if (!o.Accepted) { open = o; break; }
                if (open != null)
                {
                    _done.Add("offer");
                    CloseAll(shell);
                    Screens.OffersScreen.Focus(shell, open.Id);
                    shell.RefreshAll();
                    yield return Wait(1.0f);
                    yield return Shot("dealdesk_offer");
                    _checks.Add("PASS deal desk with an offer selected");
                    // the same table after one refused ask; the offer is put back so the run plays on unchanged
                    var keep = new List<KeyValuePair<System.Reflection.FieldInfo, object>>();
                    foreach (var f in typeof(Offer).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)) keep.Add(new KeyValuePair<System.Reflection.FieldInfo, object>(f, f.GetValue(open)));
                    var rounds = open.History;
                    open.History = rounds == null ? null : new List<OfferRound>(rounds);
                    var res = g.Ask(open.Id, open.Reservation * 1.08);
                    if (res == AskResult.Countered)
                    {
                        shell.RefreshAll();
                        yield return Wait(1.2f);
                        yield return Shot("dealdesk_countered");
                        foreach (var kv in keep) kv.Key.SetValue(open, kv.Value);
                        shell.RefreshAll();
                    }
                    else _checks.Add("FAIL deal desk: the ask was not countered (" + res + ")");
                }
            }
            if (!_done.Contains("expoinvite") && g.S.ExpoInviteOpen)
            {
                _done.Add("expoinvite");
                CloseAll(shell);
                Screens.ExpoInvite.Open(shell);
                yield return Wait(1.0f);
                yield return Shot("modal_expo_invite");
                CloseAll(shell);
            }
        }

        /// <summary>Opens a modal through its Flows entry point, screenshots it and closes it.</summary>
        private IEnumerator Modal(Shell shell, string key, Action<Shell, int> open, int id, float wait = 1.0f, bool tabs = false)
        {
            _done.Add(key);
            CloseAll(shell);
            if (open == null) { _checks.Add("FAIL " + key + ": its Flows entry point is not installed"); yield break; }
            open(shell, id);
            bool shown = shell.ModalOpen;
            yield return Wait(wait);
            yield return Shot(key.StartsWith("modal_") ? key : "modal_" + key);
            if (tabs) yield return TabShots(shell, key.StartsWith("modal_") ? key : "modal_" + key);
            _checks.Add((shown ? "PASS " : "FAIL ") + key + (shown ? " opened" : " did not open a modal"));
            CloseAll(shell);
            yield return null;
        }

        /// <summary>
        /// Plays a set piece (they are off in smoke runs unless allowed for this call), waits into it,
        /// optionally skips to its end state, screenshots it and closes it, so nothing waits for a click.
        /// </summary>
        private IEnumerator Piece(Shell shell, string key, string shot, Func<bool> play, float wait, bool skip, int clickPages = 0, float thenWait = 0, Func<IEnumerator> more = null)
        {
            _done.Add(key);
            CloseAll(shell);
            float until = Time.realtimeSinceStartup + 2f;
            while (SetPieces.SetPiece.IsOpen && Time.realtimeSinceStartup < until) { SetPieces.SetPiece.Current?.Close(); yield return null; }
            SetPieces.SetPiece.SmokeAllow = true;
            bool ran;
            try { ran = play(); }
            catch (Exception e) { Debug.LogException(e); ran = false; }
            finally { SetPieces.SetPiece.SmokeAllow = false; }
            if (!ran || SetPieces.SetPiece.Current == null) { _checks.Add("FAIL set piece " + key + " did not open a stage"); CloseAll(shell); yield break; }
            yield return Wait(wait);
            if (skip) { var st = SetPieces.SetPiece.Current; if (st != null) st.Skip(); yield return Wait(0.6f); }
            yield return Shot(shot);
            if (thenWait > 0 && SetPieces.SetPiece.Current != null) { yield return Wait(thenWait); if (SetPieces.SetPiece.Current != null) yield return Shot(shot + "_end"); }
            if (more != null) yield return more();
            for (int pg = 0; pg < clickPages; pg++)
            {
                var st = SetPieces.SetPiece.Current;
                if (st == null || st.Root.childCount == 0) { _checks.Add("FAIL set piece " + key + " closed before page " + (pg + 2)); break; }
                var target = st.Root[0];
                using (var e = ClickEvent.GetPooled()) { e.target = target; target.SendEvent(e); }
                yield return Wait(1.5f);
                yield return Shot(shot.Replace("_p1", "_p" + (pg + 2)));
                if (Press(st.Root.Q("yearend-all"))) { yield return Wait(0.6f); yield return Shot(shot.Replace("_p1", "_all")); shell.CloseTopModal(); yield return Wait(0.5f); }
            }
            _checks.Add("PASS set piece " + key);
            CloseAll(shell);
            yield return Wait(0.3f);
        }

        /// <summary>Expo night after its first shot: on through the awards to the last page.</summary>
        private IEnumerator ExpoRest(string finale)
        {
            for (int i = 0; i < 30; i++)
            {
                var st = SetPieces.SetPiece.Current;
                if (st == null) break;
                if (st.Root.Q("expo-done") != null)
                {
                    yield return Wait(1.1f);
                    yield return Shot(finale);
                    yield break;
                }
                st.Advance();
                yield return Wait(0.3f);
            }
            _checks.Add("FAIL Expo night never reached its last page");
        }

        private static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) yield return null; }

        private IEnumerator Shot(string name, bool toasts = false)
        {
            if (!toasts) GameApp.I.Shell.ToastLayer.Clear();   // toasts from the fast-forwarded weeks would cover the bottom right
            var strip = GameApp.I.Shell.SafeRoot.Q("wire-strip");
            if (strip != null) strip.style.display = DisplayStyle.None;   // and the wire strip (phones) the top of the screen
            yield return null; yield return null;
            string file = Path.Combine(OutputDir, (++_shot).ToString("00") + "_" + name + ".png");
            if (Application.isMobilePlatform)
            {
                // on mobile CaptureScreenshot treats the name as relative to persistentDataPath: grab the frame ourselves
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                try { File.WriteAllBytes(file, tex.EncodeToPNG()); }
                finally { Destroy(tex); }
            }
            else ScreenCapture.CaptureScreenshot(file);
            yield return null; yield return null;
            Audit(Path.GetFileNameWithoutExtension(file));
        }

        /// <summary>Mechanical layout checks of what is on screen: the top modal (plus toasts and tips) if one is open, else the shell.</summary>
        private void Audit(string shot)
        {
            try
            {
                var shell = GameApp.I.Shell;
                var root = GameApp.I.Document.rootVisualElement;
                // the layout service and the panel must agree on the canvas (a mismatch means the layout used a stale size)
                var sz = root.layout.size;
                if (Mathf.Abs(sz.x - UI.Layout.Canvas.x) > 1 || Mathf.Abs(sz.y - UI.Layout.Canvas.y) > 1)
                    _checks.Add("FAIL " + shot + ": panel " + sz.x.ToString("0") + "x" + sz.y.ToString("0") + " u but layout canvas " + UI.Layout.Canvas.x.ToString("0") + "x" + UI.Layout.Canvas.y.ToString("0") + " u");
                var scopes = new List<VisualElement>();
                var top = shell.TopModal;
                if (top != null)
                {
                    scopes.Add(top.userData as VisualElement ?? top);
                    scopes.Add(shell.ToastLayer);
                }
                else scopes.Add(root);
                // tips live on the panel's visual tree, above the document root
                var tip = root.panel?.visualTree.Q("tip");
                if (tip != null) scopes.Add(tip);
                var found = UI.LayoutAudit.Run(shot, scopes);
                // the lesson lies over the screen on purpose: Pip and Skip may touch what they dim
                if (Tutorial.Lesson.Active) found.RemoveAll(v => v.Rule.StartsWith("R6", StringComparison.Ordinal));
                _layout.AddRange(found);
                CountWords(shot, scopes, top != null);
                // R7: the parts on the Bench's board are drawn, not elements: their finger rects come from the board itself
                var bench = shell.CurrentScreen as BenchScreen;
                float pitch; bool zoom; List<Rect> parts;
                if (top == null && UI.Layout.Touch && bench != null && bench.BoardReport(out pitch, out zoom, out parts))
                    foreach (var r in parts)
                        if (r.width < UI.Layout.MinTarget - UI.LayoutAudit.Tol || r.height < UI.Layout.MinTarget - UI.LayoutAudit.Tol)
                            _layout.Add(new UI.LayoutViolation { Shot = shot, Rule = "R7", Path = "bench board part (pitch " + pitch.ToString("0.#") + (zoom ? ", zoom)" : ")"), Rect = r, Value = r.width.ToString("0") + "x" + r.height.ToString("0"), Limit = "44x44" });
            }
            catch (Exception e) { Debug.LogWarning("[DeviceForge] layout audit failed on " + shot + ": " + e); }
        }

        private void Finish()
        {
            _finished = true;
            var counts = new SortedDictionary<string, int>();
            foreach (var v in _layout) { int n; counts.TryGetValue(v.Rule, out n); counts[v.Rule] = n + 1; }
            int offScreen;
            counts.TryGetValue("R5", out offScreen);
            _checks.Add((offScreen == 0 ? "PASS" : "FAIL") + " layout: nothing drawn outside the screen (" + offScreen + " R5)");
            _checks.Add((UI.Art.MissingCount == 0 ? "PASS" : "FAIL") + " art: no picture was asked for that is not there (" + UI.Art.MissingCount + ")");
            _checks.Add("PASS the run took " + (Time.realtimeSinceStartup - _from).ToString("0") + " s, " + _shot + " shots");
            bool passed = _errors.Count == 0;
            foreach (var c in _checks) if (c.StartsWith("FAIL")) passed = false;

            var rep = new StringBuilder();
            rep.Append("{\n  \"layout\": ").Append(UI.LayoutAudit.LayoutJson()).Append(",\n  \"violations\": [");
            for (int i = 0; i < _layout.Count; i++) rep.Append(i > 0 ? ",\n    " : "\n    ").Append(UI.LayoutAudit.ToJson(_layout[i]));
            rep.Append("\n  ]\n}\n");
            File.WriteAllText(Path.Combine(OutputDir, "layout_report.json"), rep.ToString());

            var sb = new StringBuilder();
            sb.Append("{\n  \"passed\": ").Append(passed ? "true" : "false").Append(",\n  \"headless\": ").Append(HeadlessTexture != null ? "true" : "false");
            sb.Append(",\n  \"layout\": ").Append(UI.LayoutAudit.LayoutJson());
            sb.Append(",\n  \"missingArt\": [").Append(MissingJson()).Append("],\n  \"tooManyWords\": [").Append(WordsJson()).Append("]");
            sb.Append(",\n  \"benchEditMs\": {\"last\": ").Append(BenchScreen.LastEditMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append(", \"max\": ").Append(BenchScreen.MaxEditMs.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)).Append("}");
            sb.Append(",\n  \"layoutCounts\": {");
            int k = 0;
            foreach (var kv in counts) sb.Append(k++ > 0 ? ", " : "").Append('"').Append(kv.Key).Append("\": ").Append(kv.Value);
            sb.Append("}");
            // R5 first (they fail the run), then the rest; the full list is in layout_report.json
            var shown = new List<UI.LayoutViolation>();
            foreach (var v in _layout) if (v.Rule == "R5") shown.Add(v);
            foreach (var v in _layout) if (v.Rule != "R5") shown.Add(v);
            sb.Append(",\n  \"layoutViolations\": [");
            for (int i = 0; i < Math.Min(200, shown.Count); i++) sb.Append(i > 0 ? ",\n    " : "\n    ").Append(UI.LayoutAudit.ToJson(shown[i]));
            sb.Append("]");
            sb.Append(",\n  \"checks\": [");
            for (int i = 0; i < _checks.Count; i++) sb.Append(i > 0 ? ", " : "").Append('"').Append(_checks[i]).Append('"');
            sb.Append("],\n  \"errors\": [");
            for (int i = 0; i < Math.Min(20, _errors.Count); i++) sb.Append(i > 0 ? ",\n    " : "\n    ").Append('"').Append(_errors[i].Replace("\\", "/").Replace("\"", "'").Replace("\n", " | ").Replace("\r", "")).Append('"');
            sb.Append("]\n}\n");
            File.WriteAllText(Path.Combine(OutputDir, "smoke_result.json"), sb.ToString());
            Application.Quit(passed ? 0 : 1);
        }

        /// <summary>
        /// Smoke trigger on platforms without a command line. On Android: launch with the intent extra "smoke"
        /// (adb shell am start -n pkg/activity -e smoke 1 [-e only Bench]); the run writes into
        /// persistentDataPath/smoke, cleared first so an old smoke_result.json can never pass for a new run.
        /// Returns null when no smoke run was asked for.
        /// </summary>
        public static string PlatformSmokeDir()
        {
            if (!Application.isMobilePlatform || string.IsNullOrEmpty(IntentExtra("smoke"))) return null;
            string dir = Path.Combine(Application.persistentDataPath, "smoke");
            try { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            catch (Exception e) { Debug.LogWarning("[DeviceForge] could not clear " + dir + ": " + e.Message); }
            Directory.CreateDirectory(dir);
            Debug.Log("[DeviceForge] smoke run, output " + dir);
            return dir;
        }

        /// <summary>A string extra of the intent that started the Android activity (null elsewhere or when absent).</summary>
        public static string IntentExtra(string key)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var intent = activity.Call<AndroidJavaObject>("getIntent"))
                {
                    if (intent == null) return null;
                    return intent.Call<string>("getStringExtra", key);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DeviceForge] intent extra '" + key + "': " + e.Message); return null; }
#elif UNITY_IOS && !UNITY_EDITOR
            // the simulator test passes DEVICEFORGE_SMOKE / DEVICEFORGE_ONLY (.github/workflows/ios-sim-test.yml)
            return Environment.GetEnvironmentVariable("DEVICEFORGE_" + key.ToUpperInvariant());
#else
            return null;
#endif
        }

        /// <summary>With no display (screen off or locked) the UI panel is drawn through a texture so screenshots still show it.</summary>
        public static void EnableHeadlessHudIfNoDisplay(PanelSettings panel)
        {
            if (HeadlessTexture != null || Display.displays[0].renderingWidth > 0) return;
            HeadlessTexture = new RenderTexture(Mathf.Max(64, Screen.width), Mathf.Max(64, Screen.height), 24, RenderTextureFormat.ARGB32);
            HeadlessTexture.Create();
            panel.targetTexture = HeadlessTexture;
            _headlessPanel = panel;
            panel.clearColor = true;
            panel.colorClearValue = new Color(0, 0, 0, 0);
        }

        public static RenderTexture HeadlessTexture { get; private set; }
        private static PanelSettings _headlessPanel;

        /// <summary>The headless texture follows the window size (a resize, or a window Windows shrank to fit the desktop).</summary>
        private void Update()
        {
            FindLoop();
            if (HeadlessTexture == null || _headlessPanel == null) return;
            int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
            if (HeadlessTexture.width == w && HeadlessTexture.height == h) return;
            var old = HeadlessTexture;
            HeadlessTexture = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            HeadlessTexture.Create();
            _headlessPanel.targetTexture = HeadlessTexture;
            old.Release();
            Destroy(old);
        }

        private void OnGUI()
        {
            if (HeadlessTexture == null || Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), HeadlessTexture, ScaleMode.StretchToFill, true);
        }
    }
}
