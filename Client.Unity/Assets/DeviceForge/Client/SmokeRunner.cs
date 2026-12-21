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
    /// Scripted run of the built player (-smoke &lt;dir&gt;): plays the guided opening through the real
    /// session and screenshots every screen at several points, then writes smoke_result.json and quits.
    /// -only &lt;Screen&gt; limits the shots to one screen (faster iteration). Logged errors fail the run.
    /// Every shot also runs the mechanical layout checks (UI/LayoutAudit.cs, docs/LAYOUT.md §6): findings are written to
    /// smoke_result.json ("layoutCounts", "layoutViolations") and layout_report.json. They are warnings, except R5
    /// (something drawn outside the screen), which fails the run.
    /// </summary>
    public sealed class SmokeRunner : MonoBehaviour
    {
        public string OutputDir;
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _checks = new List<string>();
        private readonly List<UI.LayoutViolation> _layout = new List<UI.LayoutViolation>();
        private int _shot;

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }

        private void OnLog(string condition, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) _errors.Add(type + ": " + condition + "\n" + stack);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(OutputDir);
            while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
            yield return Wait(0.8f);
            string only = GameApp.Arg("-only") ?? IntentExtra("only");
            var shell = GameApp.I.Shell;
            var g = Session.G;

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
            if (only != null && extras) only = "-";   // -only extras: just the modals and set pieces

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
                CloseAll(shell);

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
                GameApp.I.Preview.XRay = true;
                yield return Wait(1.0f);
                yield return Shot("bench_xray");
                GameApp.I.Preview.XRay = false;
                yield return Wait(0.4f);
            }

            // the guided opening (§12.2), played through the session
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Session.Changed();
            if (extras)
            {
                yield return Modal(shell, "modal_launch", Flows.OpenLaunch, p.Id);
                yield return Modal(shell, "modal_order", Flows.OpenOrder, p.Id);
            }
            for (int w = 0; w < 30; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 10000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                {
                    if (extras && !_done.Contains("poweron"))
                        yield return Piece(shell, "poweron", "setpiece_poweron", () => SetPieces.PowerOn.Play(shell, p.Id), 2.8f, false);
                    g.CommitLaunch(p.Id, 149, 1, 4000, out err);
                }
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk30", only);
            if (extras) yield return States(shell);
            if (extras)
            {
                CloseAll(shell);
                shell.OpenWire();
                yield return Wait(0.6f);
                yield return Shot("sheet_wire");
                CloseAll(shell);
            }

            // a year later
            for (int w = 0; w < 30; w++)
            {
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                Session.Step();
                CloseAll(shell);
                if (extras) yield return Moments(shell, g, p);
                if (w % 5 == 0) yield return null;
            }
            yield return AllScreens(shell, "wk60", only);

            if (extras)
            {
                if (g.S.Years.Count > 0)
                {
                    // the report is paged by clicks: shoot all four pages
                    yield return Piece(shell, "yearend", "setpiece_yearend_p1", () => { if (Flows.OpenYearEnd == null) return false; Flows.OpenYearEnd(shell); return SetPieces.SetPiece.IsOpen; }, 2.5f, false, 3);
                }
                else _checks.Add("FAIL year-end report: no year closed by week 60");
                if (g.LastAwards.Count > 0)
                    yield return Piece(shell, "exponight", "setpiece_exponight", () => SetPieces.ExpoNight.Play(shell), 5f, false);
                yield return Piece(shell, "tierup", "setpiece_tierup", () => { SetPieces.TierUp.Play(shell, 1, 2, null); return SetPieces.SetPiece.IsOpen; }, 4.2f, false);
                foreach (var need in new[] { "modal_launch", "modal_order", "poweron", "launch", "reviewreveal", "reviews", "dilemma", "offer" })
                    if (!_done.Contains(need)) _checks.Add("FAIL never reached: " + need);
            }

            // save and load round trip
            bool saved = Session.Save("smoke");
            int weekBefore = Session.G.S.Week;
            bool loaded = Session.Load("smoke");
            _checks.Add((saved && loaded && Session.G.S.Week == weekBefore ? "PASS" : "FAIL") + " save and load round trip");

            Finish();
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
            if (bench != null)
            {
                foreach (var st in new[] { "tab:shell", "tab:specs", "tab:issues", "tab:designs", "tab:parts", "select", "arm" })
                {
                    bool ok = false;
                    try { ok = bench.DevState(st); } catch (Exception e) { _errors.Add("bench state " + st + ": " + e.Message); }
                    if (!ok) continue;
                    yield return Wait(0.5f);
                    yield return Shot("state_bench_" + st.Replace("tab:", "tab_"));
                }
                try { bench.DevState("clear"); } catch (Exception) { }
            }
            CloseAll(shell);
            shell.Show(ScreenId.Company);
            yield return Wait(0.5f);
            var company = shell.CurrentScreen as CompanyScreen;
            if (company != null && UI.Layout.UseCompactFrame(shell.ContentSize))
            {
                for (int i = 1; i < 4; i++) { company.SelectTab(i); yield return Wait(0.5f); yield return Shot("state_company_tab" + i); }
                company.SelectTab(0);
            }
            CloseAll(shell);
            shell.Show(ScreenId.Finance);
            yield return Wait(0.5f);
            var finance = shell.CurrentScreen as FinanceScreen;
            if (finance != null && UI.Layout.UseCompactFrame(shell.ContentSize))
            {
                for (int i = 1; i < 4; i++) { finance.SelectTab(i); yield return Wait(0.5f); yield return Shot("state_finance_tab" + i); }
                finance.SelectTab(0);
            }
            CloseAll(shell);
            shell.Show(ScreenId.Market);
            yield return Wait(0.5f);
            var market = shell.CurrentScreen as MarketScreen;
            if (market != null && UI.Layout.UseCompactFrame(shell.ContentSize))
            {
                for (int i = 1; i < 5; i++) { market.SelectTab(i); yield return Wait(0.6f); yield return Shot("state_market_tab" + i); }
                market.SelectTab(0);
            }
            CloseAll(shell);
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
                yield return Wait(0.75f);
                yield return Shot(tag + "_" + id.ToString().ToLowerInvariant());
            }
        }

        private readonly HashSet<string> _done = new HashSet<string>();

        private static void CloseAll(Shell shell)
        {
            int guard = 0;
            while (shell.ModalOpen && guard++ < 20) shell.CloseTopModal();
        }

        /// <summary>The moments that only happen mid-run: shot the first time each one is reachable.</summary>
        private IEnumerator Moments(Shell shell, Game g, Product p)
        {
            if (!_done.Contains("launch") && p.Review != null && p.LaunchWeek >= 0)
            {
                yield return Piece(shell, "launch", "setpiece_launch", () => SetPieces.LaunchShow.PlayNow(shell, p.Id), 3.6f, false);
                yield return Piece(shell, "reviewreveal", "setpiece_review_reveal", () => SetPieces.ReviewReveal.Play(shell, p.Id), 8.5f, false);
                yield return Modal(shell, "reviews", Flows.OpenReview, p.Id, 1.6f);
            }
            if (!_done.Contains("dilemma") && g.S.Dilemmas.Count > 0)
                yield return Modal(shell, "dilemma", Flows.OpenDilemma, g.S.Dilemmas[0].Id);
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
        private IEnumerator Modal(Shell shell, string key, Action<Shell, int> open, int id, float wait = 1.0f)
        {
            _done.Add(key);
            CloseAll(shell);
            if (open == null) { _checks.Add("FAIL " + key + ": its Flows entry point is not installed"); yield break; }
            open(shell, id);
            bool shown = shell.ModalOpen;
            yield return Wait(wait);
            yield return Shot(key.StartsWith("modal_") ? key : "modal_" + key);
            _checks.Add((shown ? "PASS " : "FAIL ") + key + (shown ? " opened" : " did not open a modal"));
            CloseAll(shell);
            yield return null;
        }

        /// <summary>
        /// Plays a set piece (they are off in smoke runs unless allowed for this call), waits into it,
        /// optionally skips to its end state, screenshots it and closes it, so nothing waits for a click.
        /// </summary>
        private IEnumerator Piece(Shell shell, string key, string shot, Func<bool> play, float wait, bool skip, int clickPages = 0)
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
            for (int pg = 0; pg < clickPages; pg++)
            {
                var st = SetPieces.SetPiece.Current;
                if (st == null || st.Root.childCount == 0) { _checks.Add("FAIL set piece " + key + " closed before page " + (pg + 2)); break; }
                var target = st.Root[0];
                using (var e = ClickEvent.GetPooled()) { e.target = target; target.SendEvent(e); }
                yield return Wait(1.8f);
                yield return Shot(shot.Replace("_p1", "_p" + (pg + 2)));
            }
            _checks.Add("PASS set piece " + key);
            CloseAll(shell);
            yield return Wait(0.3f);
        }

        private static IEnumerator Wait(float s) { float t = Time.realtimeSinceStartup + s; while (Time.realtimeSinceStartup < t) yield return null; }

        private IEnumerator Shot(string name)
        {
            GameApp.I.Shell.ToastLayer.Clear();   // toasts from the fast-forwarded weeks would cover the bottom right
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
                _layout.AddRange(UI.LayoutAudit.Run(shot, scopes));
            }
            catch (Exception e) { Debug.LogWarning("[DeviceForge] layout audit failed on " + shot + ": " + e); }
        }

        private void Finish()
        {
            var counts = new SortedDictionary<string, int>();
            foreach (var v in _layout) { int n; counts.TryGetValue(v.Rule, out n); counts[v.Rule] = n + 1; }
            int offScreen;
            counts.TryGetValue("R5", out offScreen);
            _checks.Add((offScreen == 0 ? "PASS" : "FAIL") + " layout: nothing drawn outside the screen (" + offScreen + " R5)");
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
