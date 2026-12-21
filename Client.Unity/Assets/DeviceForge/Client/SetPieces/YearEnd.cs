using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>A P&amp;L waterfall: a total bar, deltas stepping down, a result bar. Builds term by term.</summary>
    public sealed class PnlWaterfall : VisualElement
    {
        public struct Step { public string Name; public double Value; public bool Total; public string Tip; }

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
                Line(p, new Vector2(r.xMin, zero), new Vector2(r.xMax, zero), Theme.TextFaint, 1);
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
                var n = Kit.Dim(s.Name, Theme.FsSmall);
                n.style.unityTextAlign = TextAnchor.MiddleCenter;
                col.Add(n);
                var step = s;
                if (!string.IsNullOrEmpty(s.Tip)) Kit.Tip(col, () => step.Tip);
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
    /// The year-end report (§11.4, §13.2): a full-screen paged sequence. P&amp;L waterfall, units by
    /// product, ratings against medians, then the "Next year" card. Next / click / → to page; Esc closes.
    /// </summary>
    public static class YearEnd
    {
        [AppInit]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.YearEnd] = (sh, e) =>
            {
                if (Session.G == null || Session.G.S.Years.Count == 0 || !Open(sh, Session.G.S.Years.Count - 1))
                    sh.Toast(e.Text, Theme.Teal, IconKind.Finance, () => sh.Show(ScreenId.Finance));
            };
            Flows.OpenYearEnd = sh =>
            {
                if (Session.G == null || Session.G.S.Years.Count == 0) { sh.Toast("The first year-end report arrives in the last week of December.", Theme.TextDim, IconKind.Finance); return; }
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

            var head = Kit.Row(16);
            head.Add(Kit.Caps(g.S.CompanyName + " · year-end report", Theme.Amber));
            head.Add(Kit.Spacer());
            var dots = Kit.Row(8);
            head.Add(dots);
            root.Add(head);

            var page = new VisualElement();
            page.style.flexGrow = 1; page.style.flexShrink = 1;
            page.style.marginTop = Theme.Sp(28);
            root.Add(page);

            // footer: [Close] (touch: iOS has no Back key) [See all] ... hint ... [Back] [[Next]] (Back beside Next off Wide)
            var foot = Kit.Row(12);
            foot.style.marginTop = Theme.Sp(20);
            foot.style.flexShrink = 0;
            var back = Kit.Button("Back", null, Kit.BtnKind.Ghost);
            var next = Kit.Button("Next", null, Kit.BtnKind.Primary);
            next.style.minWidth = compact ? 112 : 160;
            var extra = Kit.Row(8);
            if (touch) foot.Add(Kit.Button("Close", () => stage.Close(), Kit.BtnKind.Ghost));
            if (stage.Wide && !compact) foot.Add(back);
            foot.Add(extra);
            foot.Add(Kit.Spacer());
            var hintText = touch ? "Swipe or tap Next" : "Click or \u2192 for the next page \u00B7 Esc closes the report";
            var hint = Kit.Caps(hintText, Theme.TextDim);
            hint.style.flexShrink = 1;
            if (!(compact && !touch && stage.W < 700)) foot.Add(hint);
            foot.Add(Kit.Fixed(Theme.Sp(16)));
            if (!(stage.Wide && !compact)) foot.Add(back);
            foot.Add(next);
            root.Add(foot);

            // rows that fit on a Compact page: the page area minus the title block, at 32 u a row plus gaps
            float pageArea = stage.H - 15 - Theme.Sp(28) - Theme.Sp(20) - Theme.T.CtlH - 8;
            int maxRows = compact ? Mathf.Clamp(Mathf.FloorToInt((pageArea - 60) / 34f), 3, 6) : Mathf.Clamp(Mathf.FloorToInt((pageArea - 190) / 50f), 4, 10);

            var pages = new List<Func<VisualElement>>
            {
                () => PagePnl(g, rep, instant, compact),
                () => PageUnits(stage, g, rep, instant, compact, maxRows, extra),
                () => PageRatings(g, rep, instant, compact, compact ? maxRows : Mathf.Clamp(Mathf.FloorToInt((pageArea - 360) / 58f), 3, 10)),
                () => PageNextYear(g, rep, index, compact),
            };
            var dotEls = new List<VisualElement>();
            for (int i = 0; i < pages.Count; i++) { var d = Kit.Dot(Theme.Hairline, 10); dotEls.Add(d); dots.Add(d); }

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
                    dotEls[k].style.backgroundColor = k == i ? Theme.Amber : k < i ? Theme.TextDim : Theme.Hairline;
                    dotEls[k].style.width = k == i ? 26 : 10;
                }
                back.style.visibility = i == 0 ? Visibility.Hidden : Visibility.Visible;
                next.text = i == pages.Count - 1 ? "Done" : "Next";
                if (touch) hint.style.visibility = i == pages.Count - 1 ? Visibility.Hidden : Visibility.Visible;   // there is no Next to tap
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

        private static VisualElement PageTitle(string caps, string title, string sub, bool compact)
        {
            var c = Kit.Col(6);
            c.style.flexShrink = 0;
            c.Add(Kit.Caps(caps, Theme.TextDim));
            c.Add(Kit.Display(title, compact ? Theme.FsTitle : Theme.FsHuge, Theme.Text, true));
            if (!string.IsNullOrEmpty(sub))
            {
                var l = Kit.Text(sub, Theme.Fs, Theme.TextDim);
                if (compact)
                {
                    // one line on Compact; the whole sentence is a tap / hover away
                    l.style.whiteSpace = WhiteSpace.NoWrap;
                    l.style.overflow = Overflow.Hidden;
                    l.style.textOverflow = TextOverflow.Ellipsis;
                    Kit.Tip(l, () => sub);
                }
                c.Add(l);
            }
            return c;
        }

        private static VisualElement PagePnl(Game g, YearReport rep, bool instant, bool compact)
        {
            var p = Kit.Col(24);
            string verdict = rep.Profit >= 0 ? "A profit of " + Game.Money(rep.Profit) + "." : "A loss of " + Game.Money(-rep.Profit) + ".";
            p.Add(PageTitle("Page 1 · profit and loss", rep.Year + " in review", verdict + " " + Game.Units(rep.Units) + " devices sold, and " + Game.Money(rep.CashEnd) + " in the bank at the close.", compact));

            var stats = Kit.Row(48);
            stats.style.flexShrink = 0;
            int fs = compact ? Theme.FsBig : Theme.FsTitle;
            stats.Add(BigStat("Revenue", Game.Money(rep.Revenue), Theme.Teal, "What your products earned after the retailers' 25% cut, plus bulk orders.", fs));
            stats.Add(BigStat("Profit", Game.Money(rep.Profit), rep.Profit >= 0 ? Theme.Lime : Theme.Red, "Revenue minus the cost of the units sold, payroll, research, marketing and everything else.", fs));
            stats.Add(BigStat("Margin", rep.Revenue > 0 ? (rep.Profit / rep.Revenue * 100).ToString("0") + "%" : "—", Theme.Text, "Profit as a share of revenue.", fs));
            stats.Add(BigStat(compact ? "Cash at close" : "Cash at year end", Game.Money(rep.CashEnd), rep.CashEnd >= 0 ? Theme.Text : Theme.Warn, "Cash in the bank on the last week of " + rep.Year + ".", fs));
            p.Add(stats);

            var steps = new List<PnlWaterfall.Step>
            {
                new PnlWaterfall.Step { Name = "Revenue", Value = rep.Revenue, Total = true, Tip = "Sales after the retail cut, plus bulk orders." },
                new PnlWaterfall.Step { Name = "Units sold", Value = -rep.Cogs, Tip = "The unit cost of every device sold (the stock itself was paid for when each batch was ordered and delivered)." },
                new PnlWaterfall.Step { Name = "Payroll", Value = -rep.Payroll, Tip = "You, your engineers and your leads, plus any severance." },
                new PnlWaterfall.Step { Name = "Research", Value = -rep.Research, Tip = "Cash paid to start research projects." },
                new PnlWaterfall.Step { Name = "Marketing", Value = -rep.Marketing, Tip = "Weekly marketing, launch events, focus groups and the Expo stand." },
                new PnlWaterfall.Step { Name = "Other", Value = -rep.Other, Tip = "Rent or upkeep, lab levels, tooling, interest, returns, holding costs and recalls." },
                new PnlWaterfall.Step { Name = "Profit", Value = rep.Profit, Total = true, Tip = "What is left." },
            };
            // Wide: today's 380 u chart; elsewhere the chart fills what the page has left
            var wf = new PnlWaterfall(steps, Layout.Wide && !compact ? 380 : 0);
            p.Add(wf);
            wf.schedule.Execute(() => wf.Play(instant)).StartingIn(instant ? 0 : 350);
            return p;
        }

        private static VisualElement BigStat(string label, string value, Color c, string tip, int size = Theme.FsTitle)
        {
            var s = Kit.Col(4);
            s.Add(Kit.Caps(label));
            s.Add(Kit.Display(value, size, c, true));
            Kit.Tip(s, () => tip);
            return s;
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

        private static VisualElement PageUnits(SetPieceStage stage, Game g, YearReport rep, bool instant, bool compact, int maxRows, VisualElement footExtra)
        {
            var p = Kit.Col(20);
            var rows = UnitRows(g, rep);
            long mine = 0, all = 0;
            foreach (var kv in rows) { all += kv.Value; if (kv.Key.Owner < 0) mine += kv.Value; }
            string sub = all > 0 ? "You sold " + Game.Units(mine) + " of the " + Game.Units(all) + " handsets the tracked makers sold (" + (mine * 100.0 / all).ToString("0") + "%)." : "No handsets sold this year.";
            p.Add(PageTitle("Page 2 · units by product", "Who sold what", sub, compact));

            var list = Kit.Col(compact ? 6 : 10);
            long max = rows.Count > 0 ? rows[0].Value : 1;
            int n = Math.Min(maxRows, rows.Count);
            for (int i = 0; i < n; i++) list.Add(UnitRow(g, rep, rows[i].Key, rows[i].Value, max, instant, i, compact));
            if (rows.Count > n)
            {
                if (compact)
                {
                    // "+N more" opens the whole list in a sheet; the button sits in the footer (no room for a 44 u row)
                    footExtra.Add(Kit.LinkButton("+ " + (rows.Count - n) + " more \u203A", () => AllUnits(stage, g, rep), Theme.Amber));
                }
                else list.Add(Kit.Dim("+ " + (rows.Count - n) + " more with smaller sales.", Theme.FsSmall));
            }
            p.Add(list);
            return p;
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

        /// <summary>One product's bar. Wide / Regular: two-line name block, 40 u. Compact: one line, 32 u (LAYOUT §4.10).</summary>
        private static VisualElement UnitRow(Game g, YearReport rep, Product pr, long u, long max, bool instant, int i, bool compact)
        {
            bool me = pr.Owner < 0;
            var col = Theme.OwnerColor(pr.Owner, g.S.CompanyColor);
            var row = Kit.Row(14);
            row.style.height = compact ? 32 : 40;
            row.style.flexShrink = 0;
            string meta = g.OwnerName(pr.Owner) + " · " + Defs.BandNames[Mathf.Clamp(pr.Band, 0, 2)] + " · " + Game.Money(pr.Price);
            if (compact)
            {
                var name = Kit.Row(8);
                name.style.width = 300; name.style.flexShrink = 1; name.style.overflow = Overflow.Hidden;
                var nl = me ? Kit.Strong(pr.Name, Theme.Fs, Theme.Text) : Kit.Text(pr.Name, Theme.Fs, Theme.TextDim);
                nl.style.whiteSpace = WhiteSpace.NoWrap; nl.style.flexShrink = 0;
                name.Add(nl);
                var ml = Kit.Text(meta, Theme.FsSmall, col);
                ml.style.whiteSpace = WhiteSpace.NoWrap; ml.style.overflow = Overflow.Hidden; ml.style.textOverflow = TextOverflow.Ellipsis; ml.style.flexShrink = 1;
                name.Add(ml);
                row.Add(name);
            }
            else
            {
                var name = Kit.Col(0);
                name.style.width = 300;
                name.Add(me ? Kit.Strong(pr.Name, Theme.Fs, Theme.Text) : Kit.Text(pr.Name, Theme.Fs, Theme.TextDim));
                name.Add(Kit.Text(meta, Theme.FsTiny, col));
                row.Add(name);
            }
            var bar = new Kit.Bar(col, me ? (compact ? 14 : 18) : (compact ? 10 : 12), Theme.Raised);
            bar.style.flexGrow = 1;
            row.Add(bar);
            var v = Kit.Display(Game.Units(u), Theme.Fs, me ? Theme.Text : Theme.TextDim, true);
            v.style.width = compact ? 64 : 90; v.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(v);
            float target = (float)u / max;
            if (instant) bar.SetValue(target);
            else Tween.To(0.6f, k => bar.SetValue(target * k), Tween.OutCubic, null, 0.25f + 0.07f * i, bar);
            var prod = pr; long units = u;
            Kit.Tip(row, () => prod.Name + " (" + g.OwnerName(prod.Owner) + "): " + Game.Units(units) + " units in " + rep.Year + ", " + Game.Units(prod.Units) + " since launch. Rated " + (prod.Review != null ? prod.Review.R.ToString("0.0") : "—") + ".");
            return row;
        }

        /// <summary>Compact "+N more": every product's units this year in a sheet over the report.</summary>
        private static void AllUnits(SetPieceStage stage, Game g, YearReport rep)
        {
            var rows = UnitRows(g, rep);
            var body = Kit.Col(6);
            long max = rows.Count > 0 ? rows[0].Value : 1;
            for (int i = 0; i < rows.Count; i++) body.Add(UnitRow(g, rep, rows[i].Key, rows[i].Value, max, true, i, true));
            VisualElement card = null;
            card = stage.Shell.OpenSheet("Who sold what in " + rep.Year, body, 720, true, new SheetAction("Done", () => stage.Shell.CloseModal(card), Kit.BtnKind.Primary));
        }

        private static VisualElement PageRatings(Game g, YearReport rep, bool instant, bool compact, int maxRows)
        {
            var p = Kit.Col(20);
            var launched = new List<Product>();
            var rivals = new List<Product>();
            var byBand = new List<double>[3] { new List<double>(), new List<double>(), new List<double>() };
            foreach (var pr in g.S.Products)
            {
                if (pr.Review == null || pr.LaunchWeek < 0 || Market.YearOf(pr.LaunchWeek) != rep.Year) continue;
                byBand[Mathf.Clamp(pr.Band, 0, 2)].Add(pr.Review.R);
                (pr.Owner < 0 ? launched : rivals).Add(pr);
            }
            rivals.Sort((a, b) => b.Review.R.CompareTo(a.Review.R));
            p.Add(PageTitle("Page 3 · ratings", "Against the field", launched.Count == 0 ? "You launched nothing in " + rep.Year + ". The field moved on without you." : "Each launch against the median rating of every handset launched in its band this year.", compact));
            var list = Kit.Col(compact ? 6 : 14);
            // the player's launches first, then the rivals' by rating, so the page shows the field it talks about
            int mineCount = launched.Count;
            var all = new List<Product>(launched);
            foreach (var q in rivals) if (compact || all.Count < maxRows) all.Add(q);
            int i = 0;
            foreach (var pr in all)
            {
                bool me = pr.Owner < 0;
                var ownerCol = Theme.OwnerColor(pr.Owner, g.S.CompanyColor);
                if (i == mineCount && mineCount > 0) 
                {
                    var rl = Kit.Caps("The rivals' launches", Theme.TextDim);
                    rl.style.paddingTop = compact ? 2 : 14;
                    list.Add(rl);
                }
                int band = Mathf.Clamp(pr.Band, 0, 2);
                double med = byBand[band].Count > 0 ? Market.Median(byBand[band]) : pr.Review.R;
                double r = pr.Review.R;
                var row = Kit.Row(16);
                row.style.height = compact ? 32 : 44; row.style.flexShrink = 0;
                if (compact)
                {
                    var nm = Kit.Row(8);
                    nm.style.width = 260; nm.style.flexShrink = 1; nm.style.overflow = Overflow.Hidden;
                    var nl = me ? Kit.Strong(pr.Name, Theme.Fs) : Kit.Text(pr.Name, Theme.Fs, Theme.TextDim); nl.style.whiteSpace = WhiteSpace.NoWrap; nl.style.flexShrink = 0;
                    nm.Add(nl);
                    var ml = Kit.Text((me ? "" : g.OwnerName(pr.Owner) + " · ") + Defs.BandNames[band] + (me ? " · " + Game.DateString(pr.LaunchWeek) : ""), Theme.FsSmall, me ? Theme.TextDim : ownerCol);
                    ml.style.whiteSpace = WhiteSpace.NoWrap; ml.style.overflow = Overflow.Hidden; ml.style.textOverflow = TextOverflow.Ellipsis; ml.style.flexShrink = 1;
                    nm.Add(ml);
                    row.Add(nm);
                }
                else
                {
                    var nm = Kit.Col(0);
                    nm.style.width = Layout.Wide ? 340 : 320; nm.style.flexShrink = 0;
                    nm.Add(me ? Kit.Strong(pr.Name, Theme.Fs) : Kit.Text(pr.Name, Theme.Fs, Theme.TextDim));
                    var sub = Kit.Text((me ? "" : g.OwnerName(pr.Owner) + " · ") + Defs.BandNames[band] + " · launched " + Game.DateString(pr.LaunchWeek), Theme.FsTiny, me ? Theme.TextDim : ownerCol);
                    sub.style.whiteSpace = WhiteSpace.NoWrap; sub.style.overflow = Overflow.Hidden; sub.style.textOverflow = TextOverflow.Ellipsis;
                    nm.Add(sub);
                    row.Add(nm);
                }
                var bar = new Kit.Bar(me ? Theme.RatingColor(r) : ownerCol, me ? (compact ? 12 : 16) : 8, Theme.Raised);
                bar.style.flexGrow = 1;
                bar.SetMarker((float)(med / 10));
                row.Add(bar);
                var rv = Kit.Display(r.ToString("0.0"), Theme.FsBig, Theme.RatingColor(r), true);
                rv.style.width = compact ? 44 : 60; rv.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(rv);
                double d = r - med;
                bool level = Math.Abs(d) < 0.05;   // it would read "+0.0"
                var dl = Kit.Display(level ? "at the median" : (d >= 0 ? "+" : "−") + Math.Abs(d).ToString("0.0") + " vs median", Theme.FsSmall, level ? Theme.TextDim : d >= 0 ? Theme.Lime : Theme.Red);
                dl.style.width = compact ? 116 : 150;
                row.Add(dl);
                float target = (float)(r / 10);
                if (instant) bar.SetValue(target);
                else Tween.To(0.7f, k => bar.SetValue(target * k), Tween.OutCubic, null, 0.3f + 0.07f * Mathf.Min(i, 8), bar);
                int cnt = byBand[band].Count;
                Kit.Tip(row, () => pr.Name + " rated " + r.ToString("0.0") + ". The white line is the " + Defs.BandNames[band] + " median, " + med.ToString("0.0") + ", across " + cnt + " launches in " + rep.Year + ".");
                list.Add(row);
                i++;
            }
            if (!compact && all.Count > 0) list.Add(Kit.Dim("The white line on each bar is the median rating of its band in " + rep.Year + ".", Theme.FsSmall));
            if (compact)
            {
                // more launches than the page holds scroll (rare: one company rarely ships more than 6 in a year)
                var sc = Kit.Scroll();
                sc.style.flexShrink = 1;
                sc.Add(list);
                p.Add(sc);
            }
            else p.Add(list);
            return p;
        }

        private static VisualElement PageNextYear(Game g, YearReport rep, int index, bool compact)
        {
            var p = Kit.Col(20);
            p.Add(PageTitle("Page 4 · next year", (rep.Year + 1) + " ahead", "What changes when the calendar turns.", compact));
            var row = Kit.Row(Theme.Gap, Align.Stretch);

            var card = Kit.Card(24);
            card.style.flexGrow = 1; card.style.flexBasis = 0;
            card.style.borderTopWidth = 3; card.style.borderTopColor = Theme.Amber;
            card.Add(Kit.Caps("Next year", Theme.Amber));
            card.Add(Kit.Fixed(-1, Theme.Sp(10)));
            if (rep.Notes.Count == 0) card.Add(Kit.Text("No new must-haves and no research tiers open next year. A year to polish what you have.", Theme.Fs, Theme.TextDim));
            int k = 0;
            foreach (var n in rep.Notes)
            {
                var line = Kit.Row(12);
                line.style.marginBottom = Theme.Sp(10);
                bool must = n.StartsWith("From ");
                line.Add(new Icon(must ? IconKind.Warn : IconKind.Flask, Theme.T.Icon, must ? Theme.Warn : Theme.Teal));
                var t = Kit.Text(n, Theme.Fs);
                t.style.flexShrink = 1;
                line.Add(t);
                Kit.Tip(line, () => must ? "A must-have: devices in those bands without it lose rating points from then on." : "A research tier whose date gate opens. Start it from the Research screen.");
                card.Add(line);
                Tween.SlideIn(line, 30, 0.3f, 0.2f + 0.08f * k++);
            }
            row.Add(card);

            var side = Kit.Col(Theme.Gap);
            if (compact) { side.style.flexGrow = 1; side.style.flexBasis = 0; }
            else side.style.width = 520;
            var aw = Kit.Card(20);
            aw.Add(Kit.Caps("Awards"));
            aw.Add(Kit.Fixed(-1, Theme.Sp(8)));
            if (rep.Awards.Count == 0) aw.Add(Kit.Text("No trophies this year.", Theme.Fs, Theme.TextDim));
            foreach (var a in rep.Awards)
            {
                var l = Kit.Row(10);
                l.Add(new Icon(IconKind.Trophy, Theme.T.Icon, Theme.Amber));
                var at = Kit.Text(a, Theme.Fs);
                at.style.flexShrink = 1;
                l.Add(at);
                aw.Add(l);
            }
            side.Add(aw);
            var rv = Kit.Card(20);
            rv.Add(Kit.Caps("Rivals to watch"));
            rv.Add(Kit.Fixed(-1, Theme.Sp(8)));
            for (int i = 0; i < g.S.Rivals.Count && i < Defs.Rivals.Length; i++)
            {
                var rs = g.S.Rivals[i];
                if (rs.Bankrupt) continue;
                var l = Kit.Row(10);
                l.style.marginBottom = Theme.Sp(6);
                l.Add(Kit.Dot(Theme.OwnerColor(i, 0), 10));
                l.Add(Kit.Strong(Defs.Rivals[i].Name, Theme.FsSmall));
                l.Add(Kit.Spacer());
                l.Add(Kit.Dim(rs.NextRelease > g.S.Week ? "next model " + Season(rs.NextRelease) : "a model is due any week", Theme.FsSmall));
                var def = Defs.Rivals[i];
                Kit.Tip(l, () => def.Name + ", " + def.Personality.ToLowerInvariant() + ". " + def.Reaction + ".");
                rv.Add(l);
            }
            side.Add(rv);
            row.Add(side);
            if (compact)
            {
                // two columns that scroll together when the notes run long
                var sc = Kit.Scroll();
                sc.style.flexShrink = 1;
                sc.Add(row);
                p.Add(sc);
            }
            else
            {
                p.Add(row);
                var lu = LineUp(g, rep);
                if (lu != null) p.Add(lu);
            }
            return p;
        }

        /// <summary>Tablet and desktop, page 4: the player's best sellers of the year, as studio renders. Null when nothing sold.</summary>
        private static VisualElement LineUp(Game g, YearReport rep)
        {
            var mine = UnitRows(g, rep).FindAll(kv => kv.Key.Owner < 0 && kv.Key.Design != null);
            if (mine.Count == 0 || SetPiece.Preview == null) return null;
            var card = Kit.Card(20);
            card.style.flexGrow = 1; card.style.flexShrink = 1; card.style.flexBasis = 0; card.style.minHeight = 0; card.style.maxHeight = 340;
            // it only takes what the page has left: a sliver is worse than nothing
            card.RegisterCallback<GeometryChangedEvent>(e => card.style.visibility = e.newRect.height < 150 ? Visibility.Hidden : Visibility.Visible);
            card.style.overflow = Overflow.Hidden;
            card.Add(Kit.Caps(mine.Count > 1 ? "The devices that got you here" : "The device that got you here", Theme.TextDim));
            var row = Kit.Row(24);
            row.style.flexGrow = 1; row.style.flexShrink = 1; row.style.minHeight = 0;
            row.style.justifyContent = Justify.Center;
            for (int i = 0; i < Mathf.Min(3, mine.Count); i++)
            {
                var pr = mine[i].Key;
                var tile = Kit.Row(16);
                tile.style.alignSelf = Align.Stretch; tile.style.flexShrink = 1;
                var img = new VisualElement();
                float size = Layout.Wide ? 260 : mine.Count > 2 ? 160 : 220;
                img.style.width = size; img.style.alignSelf = Align.Stretch;
                img.style.backgroundImage = new StyleBackground(SetPiece.Preview.Thumbnail(pr.Design, SetPiece.ShellColor(pr.Design), 512));
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                img.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                img.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center);
                img.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                tile.Add(img);
                var col = Kit.Col(4);
                col.Add(Kit.Display(pr.Name, Theme.FsBig, Theme.Text, true));
                col.Add(Kit.Text(Game.Units(mine[i].Value) + " sold in " + rep.Year, Theme.FsSmall, Theme.TextDim));
                if (pr.Review != null) col.Add(Kit.Display("Rated " + pr.Review.R.ToString("0.0"), Theme.FsSmall, Theme.RatingColor(pr.Review.R)));
                tile.Add(col);
                row.Add(tile);
            }
            card.Add(row);
            return card;
        }

        private static string Season(int week)
        {
            int w = Market.WeekOfYear(week);
            string s = w <= 13 ? "early" : w <= 26 ? "in spring" : w <= 39 ? "in summer" : "late";
            return s + " " + Market.YearOf(week);
        }
    }
}
