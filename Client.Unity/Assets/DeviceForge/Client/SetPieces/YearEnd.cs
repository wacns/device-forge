using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>Where the money went, as a waterfall: money in, costs stepping down, what is left. A picture under every bar; builds bar by bar.</summary>
    public sealed class PnlWaterfall : VisualElement
    {
        public struct Step { public string Name, Pic; public double Value; public bool Total; public string Tip; }

        private sealed class Chart : Drawn
        {
            public List<Step> Steps = new List<Step>();
            public float Shown;   // number of bars revealed (fractional = growing)

            protected override void Draw(Painter2D p, Rect r)
            {
                if (Steps.Count == 0) return;
                double run = 0, hi = 0, lo = 0;
                foreach (var s in Steps)
                {
                    if (s.Total) run = s.Value; else run += s.Value;
                    hi = Math.Max(hi, Math.Max(run, s.Total ? s.Value : 0)); lo = Math.Min(lo, run);
                }
                if (hi - lo < 1) hi = lo + 1;
                float Y(double v) { return r.yMax - (float)((v - lo) / (hi - lo)) * r.height; }
                float bw = r.width / Steps.Count;
                float zero = Y(0);
                Line(p, new Vector2(r.xMin, zero), new Vector2(r.xMax, zero), Theme.TextDim, 2);
                run = 0;
                for (int i = 0; i < Steps.Count; i++)
                {
                    var s = Steps[i];
                    double a, b;
                    if (s.Total) { a = 0; b = s.Value; run = s.Value; }
                    else { a = run; b = run + s.Value; run = b; }
                    float k = Mathf.Clamp01(Shown - i);
                    if (k <= 0) break;
                    double bEased = a + (b - a) * k;
                    float y0 = Y(a), y1 = Y(bEased);
                    var rect = new Rect(r.xMin + i * bw + bw * 0.18f, Mathf.Min(y0, y1), bw * 0.64f, Mathf.Max(2, Mathf.Abs(y1 - y0)));
                    Color c = s.Total ? (i == 0 ? Theme.Teal : (s.Value >= 0 ? Theme.Lime : Theme.Red)) : (s.Value >= 0 ? Theme.Lime : new Color(Theme.Red.r, Theme.Red.g, Theme.Red.b, 0.8f));
                    FillRoundRect(p, rect, 4, c);
                    // connector to the next bar
                    if (k >= 1 && i < Steps.Count - 1)
                    {
                        float y = Y(b);
                        for (float x = rect.xMax; x < r.xMin + (i + 1) * bw + bw * 0.18f; x += 6) Line(p, new Vector2(x, y), new Vector2(x + 3, y), Theme.TextFaint, 1);
                    }
                }
            }
        }

        private readonly Chart _chart;
        private readonly VisualElement _labels;
        private readonly List<Label> _values = new List<Label>();

        /// <summary>height &lt;= 0: the chart takes the space left in a flex column (the waterfall grows to fill).</summary>
        public PnlWaterfall(List<Step> steps, float height)
        {
            style.flexDirection = FlexDirection.Column;
            _chart = new Chart();
            _chart.Steps = steps;
            if (height > 0) _chart.style.height = height;
            else
            {
                style.flexGrow = 1; style.flexShrink = 1;
                _chart.style.flexGrow = 1; _chart.style.flexShrink = 1; _chart.style.minHeight = 60;
            }
            Add(_chart);
            _labels = new VisualElement();
            _labels.style.flexDirection = FlexDirection.Row;
            _labels.style.flexShrink = 0;
            _labels.style.marginTop = Theme.Sp(10);
            Add(_labels);
            foreach (var s in steps)
            {
                var col = new VisualElement();
                col.style.flexGrow = 1; col.style.flexBasis = 0;
                col.style.alignItems = Align.Center;
                var v = Kit.Display(Signed(s), Theme.Fs, s.Total ? Theme.Text : (s.Value >= 0 ? Theme.Lime : Theme.Red), true);
                v.style.opacity = 0;
                _values.Add(v);
                col.Add(v);
                col.Add(Kit.Pic(s.Pic, Layout.Compact ? 36 : 56));
                var step = s;
                Kit.Tip(col, () => step.Name + " " + Signed(step) + ". " + step.Tip);
                _labels.Add(col);
            }
        }

        private static string Signed(Step s) { return s.Total ? Game.Money(s.Value) : (s.Value >= 0 ? "+" : "−") + Game.Money(Math.Abs(s.Value)); }

        /// <summary>Reveal bar by bar (with a tick each), or all at once.</summary>
        public void Play(bool instant, float perBar = 0.24f)
        {
            int n = _chart.Steps.Count;
            if (instant)
            {
                _chart.Shown = n; _chart.Redraw();
                foreach (var v in _values) v.style.opacity = 1;
                return;
            }
            Tween.To(perBar * n, k =>
            {
                float shown = k * n;
                int before = Mathf.FloorToInt(_chart.Shown);
                _chart.Shown = shown;
                int after = Mathf.FloorToInt(shown);
                for (int i = before; i < Mathf.Min(after, n); i++) { _values[i].style.opacity = 1; Tween.PopIn(_values[i], 0.25f); Sfx.Tick(1f + 0.06f * i); }
                _chart.Redraw();
            }, Tween.Linear, () => { _chart.Shown = n; foreach (var v in _values) v.style.opacity = 1; _chart.Redraw(); }, 0, _chart);
        }
    }

    /// <summary>
    /// The year-end report (docs/VISUAL.md §3.10): four pages with one picture chart and one short sentence each: the money,
    /// the phones on a podium, the makers as columns, and what next year brings. Next / tap / swipe / → to page; ✕ closes.
    /// Every figure the old tables showed is in the tips and in the "All phones" sheet.
    /// </summary>
    public static class YearEnd
    {
        [AppInit]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.YearEnd] = (sh, e) =>
            {
                if (Session.G == null || Session.G.S.Years.Count == 0 || !Open(sh, Session.G.S.Years.Count - 1))
                    sh.Toast("The year is over", Theme.Teal, "icons/calendar", () => sh.Show(ScreenId.Finance));
            };
            Flows.OpenYearEnd = sh =>
            {
                if (Session.G == null || Session.G.S.Years.Count == 0) { sh.Toast("Your first report comes in December", Theme.Amber, "icons/calendar"); return; }
                Open(sh, Session.G.S.Years.Count - 1);
            };
        }

        /// <summary>Opens the report for G.S.Years[index]. Returns false when set pieces are off (smoke runs).</summary>
        public static bool Open(Shell shell, int index)
        {
            var g = Session.G;
            if (g == null || index < 0 || index >= g.S.Years.Count) return false;
            var rep = g.S.Years[index];
            return SetPiece.Run(shell, stage => Build(stage, g, rep, index));
        }

        /// <summary>Page turning that outlives a relayout: one set of Root handlers per stage (tap, swipe), pointing at the live build.</summary>
        private sealed class Pager
        {
            public Action Next, Prev;
            public int Current = -1;
            public Vector2 Down;
            public bool Pressed, Swiped;
        }

        private static void Build(SetPieceStage stage, Game g, YearReport rep, int index, int startPage = 0, Pager pager = null)
        {
            stage.BeginPhase("yearend", 3);
            stage.Done();   // the report is paged by the player: clicks turn pages, they are not skips
            bool instant = stage.Short || stage.Reduced || stage.Relaying;
            bool compact = stage.Compact || stage.H < 560;
            bool touch = Layout.Touch;
            if (pager == null)
            {
                pager = new Pager();
                RegisterPaging(stage, pager);
            }
            var pg = pager;
            stage.Relayout = () => Build(stage, g, rep, index, Mathf.Max(0, pg.Current), pg);

            var root = new VisualElement();
            root.name = "yearend";
            root.style.position = Position.Absolute;
            root.style.left = 0; root.style.right = 0; root.style.top = 0; root.style.bottom = 0;
            if (stage.Wide && !compact) { root.style.paddingLeft = root.style.paddingRight = 120; root.style.paddingTop = 64; root.style.paddingBottom = 48; }
            else if (!compact) { root.style.paddingLeft = root.style.paddingRight = 48; root.style.paddingTop = 32; root.style.paddingBottom = 24; }
            else { root.style.paddingLeft = root.style.paddingRight = touch ? 4 : Theme.T.Pad; root.style.paddingTop = 2; root.style.paddingBottom = touch ? 0 : 8; }
            stage.Safe.Add(root);
            stage.Back.Add(new SceneArt(stage, "scenes/year_end", 640, 360, 0.5f, 0.35f, 0.32f));
            stage.Back.Add(StageKit.Shade(false, stage.Screen.y, 0.7f));

            // the year, four page pictures, ✕
            var head = Kit.Row(8);
            head.style.flexShrink = 0;
            head.style.minHeight = 44;
            head.Add(Kit.Pic("icons/calendar", compact ? 32 : 48));
            head.Add(Kit.Display(rep.Year.ToString(), compact ? Theme.FsTitle : Theme.FsHuge, Theme.Text, true));
            head.Add(Kit.Spacer());
            var dots = Kit.Row(compact ? 6 : 10);
            head.Add(dots);
            head.Add(Kit.Spacer());
            var x = Kit.IconButton(IconKind.Close, () => stage.Close(), null, Theme.Text);
            x.name = "piece-close";
            head.Add(x);
            root.Add(head);

            var page = new VisualElement();
            page.style.flexGrow = 1; page.style.flexShrink = 1;
            page.style.marginTop = compact ? 4 : 16;
            root.Add(page);

            // footer: [All phones] ... [Back] [[Next]]
            var foot = Kit.Row(12);
            foot.style.marginTop = compact ? 4 : 12;
            foot.style.flexShrink = 0;
            var back = Kit.Button("Back", null, Kit.BtnKind.Ghost);
            back.name = "year-back";
            var next = Kit.Button("Next", null, Kit.BtnKind.Primary);
            next.name = "year-next";
            next.style.minWidth = compact ? 112 : 160;
            var extra = Kit.Row(8);
            foot.Add(extra);
            foot.Add(Kit.Spacer());
            foot.Add(back);
            foot.Add(next);
            root.Add(foot);

            var pages = new List<Func<VisualElement>>
            {
                () => PageMoney(g, rep, instant, compact),
                () => PagePhones(stage, g, rep, instant, compact, extra),
                () => PageMakers(g, rep, instant, compact),
                () => PageNextYear(g, rep, compact),
            };
            string[] pics = { "icons/nav_money", "icons/nav_products", "icons/nav_market", "icons/nav_research" };
            var dotEls = new List<VisualElement>();
            for (int i = 0; i < pages.Count; i++)
            {
                var d = Kit.Pic(pics[i], compact ? 28 : 40);
                dotEls.Add(d); dots.Add(d);
            }

            Action<int> show = null;
            show = i =>
            {
                if (i < 0 || !stage.Alive) return;
                if (i >= pages.Count) { stage.Done(); stage.Close(); return; }
                bool forward = i > pg.Current;
                pg.Current = i;
                page.Clear();
                extra.Clear();
                var el = pages[i]();
                el.style.flexGrow = 1;
                page.Add(el);
                if (stage.Relaying) { }
                else if (instant) SetPiece.Fade(el, 0, 1, stage.Reduced ? 1f : 0.25f);
                else Tween.SlideIn(el, (forward ? 80 : -80) * (compact ? 0.5f : 1f), 0.4f);
                for (int k = 0; k < dotEls.Count; k++)
                {
                    dotEls[k].style.opacity = k == i ? 1f : 0.4f;
                    dotEls[k].style.scale = new Scale(Vector3.one * (k == i ? 1.15f : 0.85f));
                }
                back.style.visibility = i == 0 ? new StyleEnum<Visibility>(Visibility.Hidden) : new StyleEnum<Visibility>(StyleKeyword.Null);
                next.text = i == pages.Count - 1 ? "Done" : "Next";
                if (!stage.Relaying) Sfx.Whoosh();
            };
            pg.Next = () => show(pg.Current + 1);
            pg.Prev = () => show(pg.Current - 1);
            next.clicked += () => show(pg.Current + 1);
            back.clicked += () => show(pg.Current - 1);
            root.focusable = true;
            root.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.RightArrow || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.Space) show(pg.Current + 1);
                if (e.keyCode == KeyCode.LeftArrow) show(pg.Current - 1);
            });
            root.schedule.Execute(() => root.Focus()).StartingIn(50);
            int start = Mathf.Clamp(startPage, 0, pages.Count - 1);
            pg.Current = stage.Relaying ? start : -1;
            show(start);
        }

        /// <summary>
        /// Tap on empty space = next page (not on a button, and not on a figure with a tip on touch: that tap opens the
        /// tip). A horizontal swipe of 60 u turns the page either way, and swallows the click it ends with.
        /// Registered on the stage Root, so a click on Root[0] (the smoke runner's page turn) bubbles here.
        /// </summary>
        private static void RegisterPaging(SetPieceStage stage, Pager pg)
        {
            var r = stage.Root;
            r.RegisterCallback<PointerDownEvent>(e => { pg.Pressed = true; pg.Swiped = false; pg.Down = e.position; }, TrickleDown.TrickleDown);
            r.RegisterCallback<PointerUpEvent>(e =>
            {
                if (!pg.Pressed) return;
                pg.Pressed = false;
                var d = (Vector2)e.position - pg.Down;
                if (Mathf.Abs(d.x) < 60 || Mathf.Abs(d.x) < Mathf.Abs(d.y) * 1.5f) return;
                pg.Swiped = true;
                if (d.x < 0) pg.Next?.Invoke(); else pg.Prev?.Invoke();
            }, TrickleDown.TrickleDown);
            r.RegisterCallback<ClickEvent>(e =>
            {
                if (pg.Swiped) { pg.Swiped = false; return; }
                if (!stage.Alive || stage.Guarded) return;
                for (var t = e.target as VisualElement; t != null && t != r; t = t.parent)
                    if (t is Button || t.ClassListContains("df-hit") || t.ClassListContains("df-btn")) return;
                if (SetPiece.FromTip(e.target as VisualElement, r)) return;
                pg.Next?.Invoke();
            });
        }

        // ---------------------------------------------------------------- pages

        /// <summary>One sentence with a picture before it: the page's whole text.</summary>
        private static VisualElement Say(string pic, string text, bool compact, Color? color = null)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.justifyContent = Justify.Center;
            r.style.flexShrink = 0;
            r.Add(Kit.Pic(pic, compact ? 48 : 88));
            var l = Kit.Display(text, compact ? Theme.FsTitle : Theme.FsHuge, color ?? Theme.Text, true);
            if (!compact) l.style.fontSize = Layout.Wide ? 44 : 34;
            l.style.marginLeft = 10;
            l.style.flexShrink = 1;
            r.Add(l);
            return r;
        }

        private static VisualElement PageMoney(Game g, YearReport rep, bool instant, bool compact)
        {
            var p = new VisualElement();
            bool up = rep.Profit >= 0;
            p.Add(Say(up ? "people/pip_cheer" : "people/pip_worried", up ? "We earned " + Game.Money(rep.Profit) + "!" : "We lost " + Game.Money(-rep.Profit), compact));
            var steps = new List<PnlWaterfall.Step>
            {
                new PnlWaterfall.Step { Name = "Money in", Pic = "icons/cash", Value = rep.Revenue, Total = true, Tip = "Sales after the shops' 25% share, plus bulk orders." },
                new PnlWaterfall.Step { Name = "Making phones", Pic = "icons/stat_stock", Value = -rep.Cogs, Tip = "The unit cost of every phone sold." },
                new PnlWaterfall.Step { Name = "Wages", Pic = "icons/nav_company", Value = -rep.Payroll, Tip = "You and your team, plus goodbyes." },
                new PnlWaterfall.Step { Name = "Research", Pic = "icons/nav_research", Value = -rep.Research, Tip = "Cash paid to start breakthroughs, and courses." },
                new PnlWaterfall.Step { Name = "Ads", Pic = "research/market_posters", Value = -rep.Marketing, Tip = "Weekly ads, launch shows, test groups and the Expo stand." },
                new PnlWaterfall.Step { Name = "Other", Pic = "research/facility_" + Mathf.Clamp(g.S.Facility, 1, 5), Value = -rep.Other, Tip = "Rent, lab levels, tooling, interest, returns, storage and recalls." },
                new PnlWaterfall.Step { Name = "Left over", Pic = "icons/stat_profit", Value = rep.Profit, Total = true, Tip = "Profit" + (rep.Revenue > 0 ? ": " + (rep.Profit / rep.Revenue * 100).ToString("0") + "% of the money that came in" : "") + ". " + Game.Money(rep.CashEnd) + " in the bank at the end of " + rep.Year + "; " + Game.Units(rep.Units) + " phones sold." },
            };
            var well = StageKit.Panel(compact ? 8 : 20);
            well.style.flexGrow = 1; well.style.flexShrink = 1; well.style.minHeight = 0;
            well.style.marginTop = compact ? 4 : 16;
            var wf = new PnlWaterfall(steps, 0);
            well.Add(wf);
            p.Add(well);
            wf.schedule.Execute(() => wf.Play(instant)).StartingIn(instant ? 0 : 350);
            return p;
        }

        /// <summary>Units a product sold in a calendar year (Weekly[i] is the week LaunchWeek + i).</summary>
        public static long UnitsInYear(Product p, int year)
        {
            if (p.LaunchWeek < -520) return 0;
            long u = 0;
            for (int i = 0; i < p.Weekly.Count; i++)
            {
                int w = p.LaunchWeek + i;
                if (w < 0) continue;
                if (Market.YearOf(w) == year) u += p.Weekly[i];
            }
            return u;
        }

        private static List<KeyValuePair<Product, long>> UnitRows(Game g, YearReport rep)
        {
            var rows = new List<KeyValuePair<Product, long>>();
            foreach (var pr in g.S.Products)
            {
                long u = UnitsInYear(pr, rep.Year);
                if (u > 0) rows.Add(new KeyValuePair<Product, long>(pr, u));
            }
            rows.Sort((a, b) => b.Value.CompareTo(a.Value));
            return rows;
        }

        private static string Face(Game g, int owner) { return owner < 0 ? "people/founder" : ArtKeys.Boss(owner); }

        /// <summary>The year's three best sellers on a podium, and the player's own best beside it when it is not among them.</summary>
        private static VisualElement PagePhones(SetPieceStage stage, Game g, YearReport rep, bool instant, bool compact, VisualElement footExtra)
        {
            var p = new VisualElement();
            var rows = UnitRows(g, rep);
            int mine = rows.FindIndex(r => r.Key.Owner < 0);
            string text = rows.Count == 0 ? "Nobody sold a phone" : mine == 0 ? "Our " + rows[0].Key.Name + " sold the most!" : mine > 0 ? "Our best phone: number " + (mine + 1) : "None of ours sold this year";
            p.Add(Say(mine == 0 ? "people/pip_cheer" : mine > 0 ? "icons/trophy_device" : "people/pip_think", text, compact));

            var stand = new VisualElement();
            stand.style.flexDirection = FlexDirection.Row;
            stand.style.alignItems = Align.FlexEnd;
            stand.style.justifyContent = Justify.Center;
            stand.style.flexGrow = 1; stand.style.flexShrink = 1; stand.style.minHeight = 0;
            float area = stage.H - (compact ? 200 : 330);
            float size = Mathf.Clamp(area * 0.62f, 74, 300);
            float[] block = { Mathf.Clamp(area * 0.34f, 40, 200), Mathf.Clamp(area * 0.22f, 32, 130), Mathf.Clamp(area * 0.13f, 26, 80) };
            Color[] metal = { Theme.Hex(0xE8A21E), Theme.Hex(0x9AA6C4), Theme.Hex(0xC07A45) };
            var order = new List<int>();
            foreach (int i in new[] { 1, 0, 2 }) if (i < rows.Count) order.Add(i);
            if (mine > 2) order.Add(mine);
            foreach (int i in order)
            {
                var pr = rows[i].Key;
                long units = rows[i].Value;
                var col = new VisualElement();
                col.style.alignItems = Align.Center;
                col.style.marginLeft = col.style.marginRight = compact ? 4 : 10;
                if (i > 2) col.style.marginLeft = compact ? 24 : 60;
                var still = StageKit.Still(pr.Design, size * (i == 0 ? 1f : 0.86f));
                still.style.marginBottom = -size * 0.12f;   // the foot of the phone stands on the block
                col.Add(still);
                var b = new VisualElement();
                b.style.width = compact ? 128 : 190; b.style.height = block[Mathf.Min(i, 2)];
                b.style.borderTopLeftRadius = b.style.borderTopRightRadius = 10;
                var mc = i > 2 ? Theme.W.CardLight : metal[i];
                Kit.PaintGradient(b, mc, Color.Lerp(mc, Color.black, 0.45f));
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                var place = Kit.Display((i + 1).ToString(), Theme.FsBig, Theme.Text, true);
                b.Add(place);
                col.Add(b);
                var name = new VisualElement();
                name.style.flexDirection = FlexDirection.Row;
                name.style.alignItems = Align.Center;
                name.style.marginTop = 4;
                name.Add(Kit.Portrait(Face(g, pr.Owner), compact ? 34 : 48, Theme.OwnerColor(pr.Owner, g.S.CompanyColor)));
                var t = new VisualElement();
                t.style.marginLeft = 6;
                var nl = Kit.Strong(pr.Name, Theme.FsSmall);
                nl.style.whiteSpace = WhiteSpace.NoWrap;
                t.Add(nl);
                var ul = Kit.Display(Game.Units(units), Theme.Fs, Theme.Text, true);
                t.Add(ul);
                name.Add(t);
                col.Add(name);
                Kit.Tip(col, () => Line(g, rep, pr, units));
                if (!instant) Tween.PopIn(col, 0.35f, 0.15f + 0.18f * (order.Count - 1 - order.IndexOf(i)));
                stand.Add(col);
            }
            p.Add(stand);
            if (rows.Count > 0)
            {
                var all = Kit.ActionButton("All phones", "icons/stat_sales", () => AllPhones(stage, g, rep, rows));
                all.name = "yearend-all";
                footExtra.Add(all);
            }
            return p;
        }

        private static string Line(Game g, YearReport rep, Product pr, long units)
        {
            int band = Mathf.Clamp(pr.Band, 0, 2);
            string s = pr.Name + " by " + g.OwnerName(pr.Owner) + ", " + Defs.BandNames[band] + ", " + Game.Money(pr.Price) + ".\n" + Game.Units(units) + " sold in " + rep.Year + ", " + Game.Units(pr.Units) + " since launch.";
            if (pr.Review == null) return s;
            s += "\nScore " + pr.Review.R.ToString("0.0");
            if (pr.LaunchWeek < 0 || Market.YearOf(pr.LaunchWeek) != rep.Year) return s + ".";
            double med = BandMedian(g, rep.Year, band, pr.Review.R);
            double d = pr.Review.R - med;
            return s + (Math.Abs(d) < 0.05 ? ", right at" : ", " + Math.Abs(d).ToString("0.0") + (d > 0 ? " above" : " below")) + " the middle of this year's " + Defs.BandNames[band] + " launches (" + med.ToString("0.0") + ").";
        }

        /// <summary>The middle score of every phone launched in a band in a year.</summary>
        private static double BandMedian(Game g, int year, int band, double none)
        {
            var list = new List<double>();
            foreach (var q in g.S.Products)
                if (q.Review != null && q.LaunchWeek >= 0 && Market.YearOf(q.LaunchWeek) == year && Mathf.Clamp(q.Band, 0, 2) == band) list.Add(q.Review.R);
            return list.Count > 0 ? Market.Median(list) : none;
        }

        /// <summary>Every phone of the year in a sheet: maker, phone, units as a bar, score. Phones launched this year show their band's middle score as a line.</summary>
        private static void AllPhones(SetPieceStage stage, Game g, YearReport rep, List<KeyValuePair<Product, long>> rows)
        {
            var body = new VisualElement();
            long max = rows[0].Value;
            foreach (var kv in rows)
            {
                var pr = kv.Key; long units = kv.Value;
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 52;
                row.Add(Kit.Portrait(Face(g, pr.Owner), 40, Theme.OwnerColor(pr.Owner, g.S.CompanyColor)));
                row.Add(StageKit.Still(pr.Design, 48));
                var nl = pr.Owner < 0 ? Kit.Strong(pr.Name, Theme.Fs) : Kit.Text(pr.Name, Theme.Fs, Theme.TextDim);
                nl.style.width = Layout.Compact ? 150 : 200; nl.style.flexShrink = 0;
                nl.style.whiteSpace = WhiteSpace.NoWrap; nl.style.overflow = Overflow.Hidden; nl.style.textOverflow = TextOverflow.Ellipsis;
                nl.AddToClassList("df-ellipsis");
                row.Add(nl);
                var bar = new Kit.Bar(Theme.OwnerColor(pr.Owner, g.S.CompanyColor), 14);
                bar.style.flexGrow = 1;
                bar.SetValue((float)units / Math.Max(1, max));
                row.Add(bar);
                var ul = Kit.Display(Game.Units(units), Theme.Fs, Theme.Text, true);
                ul.style.width = 74; ul.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(ul);
                if (pr.Review != null)
                {
                    var s = new Kit.StatPill("icons/star", pr.Review.R.ToString("0.0"), null, true);
                    s.SetColor(Theme.RatingColor(pr.Review.R));
                    s.style.marginLeft = 10;
                    s.style.width = 82;
                    row.Add(s);
                }
                Kit.Tip(row, () => Line(g, rep, pr, units));
                body.Add(row);
            }
            using (Theme.Use(World.Stage)) stage.Shell.OpenSheet("All phones " + rep.Year, body, 820, true);
        }

        /// <summary>The makers as columns: a face on top, as high as the phones it sold. The rivals' plans are in the tips.</summary>
        private static VisualElement PageMakers(Game g, YearReport rep, bool instant, bool compact)
        {
            var p = new VisualElement();
            var units = new long[1 + Defs.Rivals.Length];
            foreach (var kv in UnitRows(g, rep)) if (kv.Key.Owner + 1 < units.Length) units[kv.Key.Owner + 1] += kv.Value;
            var order = new List<int>();
            long all = 0, max = 1;
            for (int i = 0; i < units.Length; i++) { if (i > 0 && units[i] == 0 && !g.RivalHere(i - 1)) continue; order.Add(i); all += units[i]; max = Math.Max(max, units[i]); }
            order.Sort((a, b) => units[b] != units[a] ? units[b].CompareTo(units[a]) : a.CompareTo(b));
            int me = order.IndexOf(0);
            string text = units[0] == 0 ? "We sold nothing this year" : me == 0 ? "We sold the most of all!" : Defs.Rivals[order[me - 1] - 1].Name + " is just ahead of us";
            p.Add(Say(units[0] == 0 ? "people/pip_sad" : me == 0 ? "people/pip_cheer" : ArtKeys.Boss(order[me - 1] - 1, true), text, compact));
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.FlexEnd;
            row.style.justifyContent = Justify.Center;
            row.style.flexGrow = 1; row.style.flexShrink = 1; row.style.minHeight = 0;
            row.style.marginTop = 6;
            float face = compact ? 64 : 110;
            foreach (int i in order)
            {
                int owner = i - 1;
                bool gone = owner >= 0 && owner < g.S.Rivals.Count && g.S.Rivals[owner].Bankrupt;
                var c = Theme.OwnerColor(owner, g.S.CompanyColor);
                var col = new VisualElement();
                col.style.alignItems = Align.Center;
                col.style.justifyContent = Justify.FlexEnd;
                col.style.alignSelf = Align.Stretch;
                col.style.width = compact ? (order.Count > 5 ? 104 : 120) : 170;   // six makers from 2016 on
                col.style.marginLeft = col.style.marginRight = compact ? (order.Count > 5 ? 3 : 6) : 14;
                col.Add(Kit.Portrait(owner < 0 ? "people/founder" : ArtKeys.Boss(owner, gone || me == 0), face, owner < 0 ? Theme.Amber : c));
                var hold = new VisualElement();
                hold.style.flexGrow = 0; hold.style.flexShrink = 1;
                hold.style.width = compact ? 84 : 120;
                hold.style.height = Length.Percent(4 + 48f * units[i] / max);
                hold.style.marginTop = 4;
                hold.style.borderTopLeftRadius = hold.style.borderTopRightRadius = 10;
                Kit.PaintGradient(hold, c, Color.Lerp(c, Color.black, 0.45f));
                hold.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
                if (!instant) Tween.To(0.7f, k => hold.style.scale = new Scale(new Vector3(1, k, 1)), Tween.OutBack, null, 0.2f, hold);
                col.Add(hold);
                var u = Kit.Display(Game.Units(units[i]), Theme.Fs, Theme.Text, true);
                col.Add(u);
                var nl = Kit.Dim(owner < 0 ? g.S.CompanyName : Defs.Rivals[owner].Name, Theme.FsSmall);
                nl.style.unityTextAlign = TextAnchor.MiddleCenter;
                nl.style.whiteSpace = WhiteSpace.NoWrap;
                col.Add(nl);
                long mine = units[i];
                Kit.Tip(col, () =>
                {
                    string s = g.OwnerName(owner) + ": " + Game.Units(mine) + " phones, " + (all > 0 ? (mine * 100.0 / all).ToString("0") : "0") + "% of all the makers sold.";
                    if (owner < 0 || owner >= g.S.Rivals.Count) return s;
                    if (gone) return s + "\nOut of business.";
                    var def = Defs.Rivals[owner];
                    var rs = g.S.Rivals[owner];
                    return s + "\n" + def.Personality + ". " + def.Reaction + ".\n" + (rs.NextRelease > g.S.Week ? "Next phone " + Season(rs.NextRelease) + "." : "A new phone is due any week.");
                });
                row.Add(col);
            }
            p.Add(row);
            return p;
        }

        private static VisualElement PageNextYear(Game g, YearReport rep, bool compact)
        {
            var p = new VisualElement();
            var cards = new List<VisualElement>();
            float w = compact ? 116 : 168, pic = compact ? 72 : 112;
            Action<string, string, string, Color, string> add = (key, title, badge, tile, tip) =>
            {
                var c = new Kit.PicCard(key, title, null, null, false, pic, tile);
                c.style.width = w;
                c.style.marginLeft = c.style.marginRight = compact ? 5 : 8;
                c.style.marginBottom = compact ? 6 : 14;
                var b = Kit.Pic(badge, compact ? 28 : 40);
                b.style.position = Position.Absolute;
                b.style.right = -6; b.style.top = -6;
                c.Add(b);
                Kit.Tip(c, () => tip);
                cards.Add(c);
            };
            // what shops will expect, and whether the company can already make it
            foreach (var m in Rating.MustHaves)
                if (m.Year == rep.Year + 1)
                {
                    bool can = m.Extra >= 0 ? g.S.Tech.Extras.Contains(m.Extra) : !m.Line.HasValue || g.BestGen(m.Line.Value) >= m.Gen;
                    string key = m.Extra >= 0 ? Lines.Extra(m.Extra).Picture : m.Line.HasValue && m.Gen > 0 ? Lines.Gen(m.Line.Value, m.Gen).Picture : "icons/axis_stamina";
                    add(key, m.Name, can ? "icons/state_ok" : "icons/state_warn", can ? Theme.Lime : Theme.Red,
                        "Buyers " + (m.Bands[0] && m.Bands[1] && m.Bands[2] ? "" : "of " + Bands(m.Bands) + " phones ") + "expect this from " + m.Year + ". A phone without it loses score." + (can ? " We can make it." : " We can not make it yet."));
                }
            int wanted = cards.Count;
            // what opens
            foreach (var gen in Game.Dawning(rep.Year + 1))
            {
                if (gen.Gen <= g.BestGen(gen.Line)) continue;
                var x = gen;
                add(x.Picture, x.Name, "icons/state_new", LineColor(x.Line), Lines.Line(x.Line).Name + ": " + x.Number + (string.IsNullOrEmpty(x.News) || x.News == "-" ? "" : ", " + x.News) + ". Opens in " + Month(x.Month) + " " + x.Year + ".");
            }
            foreach (var ex in Lines.Extras)
                if (ex.Year == rep.Year + 1 && !g.S.Tech.Extras.Contains(ex.Id))
                {
                    var x = ex;
                    add(x.Picture, x.Name, "icons/state_new", ArtKeys.Extras, x.Name + ": " + x.Effect + ". Opens in " + Month(x.Month) + " " + x.Year + ".");
                }
            int news = cards.Count;
            foreach (var a in rep.Awards)
                add(ExpoNight.TrophyFor(a), "Our prize", "icons/state_ok", ArtKeys.Money, a);
            // the team photo of the year stands beside the sentence: the faces of that year in the room of that year
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.justifyContent = Justify.Center;
            head.style.flexShrink = 0;
            if (rep.Team != null && rep.Team.Count > 0)
            {
                var photo = TeamPhoto.Of(g, rep.Team, rep.Facility, compact ? 178 : 340);
                photo.style.marginRight = compact ? 14 : 28;
                photo.style.rotate = new Rotate(new Angle(-2));
                head.Add(photo);
            }
            head.Add(Say(news > 0 ? "people/pip_wow" : "people/pip_happy", wanted > 0 ? (rep.Year + 1) + ": shops want more!" : news > 0 ? (rep.Year + 1) + " brings new things!" : (rep.Year + 1) + ": time to polish", compact));
            p.Add(head);
            var wrap = new VisualElement();
            wrap.style.flexDirection = FlexDirection.Row;
            wrap.style.flexWrap = Wrap.Wrap;
            wrap.style.justifyContent = Justify.Center;
            wrap.style.paddingTop = 10;
            for (int i = 0; i < cards.Count; i++) { wrap.Add(cards[i]); Tween.PopIn(cards[i], 0.3f, 0.15f + 0.1f * i); }
            var sc = Kit.Scroll();
            sc.style.flexShrink = 1;
            if (cards.Count == 0) sc.Add(Kit.Empty("scenes/ev_research", "No new parts next year"));
            else sc.Add(wrap);
            sc.contentContainer.style.flexGrow = 1;
            sc.contentContainer.style.justifyContent = Justify.Center;
            p.Add(sc);
            return p;
        }

        private static readonly string[] Months = { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        private static string Month(int m) { return Months[Mathf.Clamp(m, 1, 12) - 1]; }

        /// <summary>The tile colour of a line: that of the skill it needs.</summary>
        private static Color LineColor(LineId line)
        {
            switch (Lines.SkillOf(line)) { case Skill.Circuit: return Theme.Hex(0xFFB02E); case Skill.Craft: return Theme.Hex(0x2EC4B6); default: return Theme.Hex(0x9BD94C); }
        }

        private static string Bands(bool[] on)
        {
            var l = new List<string>();
            for (int i = 0; i < 3; i++) if (on[i]) l.Add(Defs.BandNames[i]);
            return string.Join(" and ", l);
        }

        private static string Season(int week)
        {
            int w = Market.WeekOfYear(week);
            string s = w <= 13 ? "early" : w <= 26 ? "in spring" : w <= 39 ? "in summer" : "late";
            return s + " " + Market.YearOf(week);
        }
    }
}
