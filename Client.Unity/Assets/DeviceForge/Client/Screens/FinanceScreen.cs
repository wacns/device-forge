using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Finance (GAME_DESIGN §11.3, §13.2, docs/LAYOUT.md §4.8): a stat strip; the P&amp;L table (13 weeks, 52 weeks or by
    /// year) and revenue by product on the left; the cash chart with the overdraft floor and a 12-week forecast, the loan
    /// cards, and the insolvency clock with restructuring on the right.
    /// Frames: Wide = today; Regular = the same two scrolling columns at tablet sizes; Compact (and small Regular areas)
    /// = the stat strip (scrolls sideways at the floor) over tabs [P&amp;L] [Cash] [Loans] [By product].
    /// </summary>
    public sealed class FinanceScreen : Instrument
    {
        public override string Title { get { return "Finance"; } }
        private enum Frame { Compact, Regular, Wide }

        private Frame _frame;
        private int _tab = 2;   // P&L period: 0: 13 weeks, 1: 52 weeks, 2: by year
        private int _pane;      // Compact tab: 0 P&L, 1 Cash, 2 Loans, 3 By product
        private VisualElement _table, _products, _loans, _clock, _paneTabs, _periodBar;
        private readonly List<VisualElement> _panes = new List<VisualElement>();
        private Label _cash, _floor, _burn, _rev52, _worth, _forecastLine, _chartHi, _chartLo, _tableNote;
        private CashChart _chart;
        private string _tableSig, _prodSig, _loanSig, _clockSig;
        private double _shownCash = double.NaN, _shownWorth = double.NaN;
        private bool _animateNext;
        private float _labelW = 200;

        private Frame PickFrame()
        {
            if (Layout.Wide) return Frame.Wide;
            return Layout.UseCompactFrame(Shell.ContentSize) ? Frame.Compact : Frame.Regular;
        }

        public override void Build(VisualElement root)
        {
            _frame = PickFrame();
            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometry);   // the same method registers once
            _panes.Clear();
            _paneTabs = null; _periodBar = null;
            _tableSig = _prodSig = _loanSig = _clockSig = null;
            _shownCash = _shownWorth = double.NaN;
            _labelW = _frame == Frame.Wide ? 200 : _frame == Frame.Regular ? 170 : Mathf.Clamp((Shell.ContentSize.x - 2 * Theme.T.Pad) * 0.2f, 120, 160);
            root.style.flexDirection = FlexDirection.Column;
            root.Add(BuildStrip());
            if (_frame == Frame.Compact) { BuildCompact(root); return; }

            var main = Kit.Row(16, Align.Stretch);
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            main.style.marginTop = Theme.Gap;
            root.Add(main);

            // left: P&L and revenue by product (7 columns)
            var left = Kit.Scroll();
            left.style.flexGrow = 7; left.style.flexBasis = 0;
            main.Add(left);
            left.Add(BuildPnl());
            var prod = BuildProductsCard();
            prod.style.marginTop = Theme.Gap;
            left.Add(prod);

            // right: cash, loans, clock (5 columns)
            var right = Kit.Scroll();
            right.style.flexGrow = 5; right.style.flexBasis = 0;
            main.Add(right);
            right.Add(BuildCash());
            var lc = BuildLoansCard();
            lc.style.marginTop = Theme.Gap;
            right.Add(lc);
            _clock = Kit.Card(18);
            _clock.style.marginTop = Theme.Gap;
            right.Add(_clock);
        }

        private void BuildCompact(VisualElement root)
        {
            var t = Theme.T;
            _paneTabs = Kit.Tabs(new[] { "P&L", "Cash", "Loans", "By product" }, _pane, SelectTab);
            _paneTabs.name = "finance-tabs";
            _paneTabs.style.flexShrink = 0;
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.flexShrink = 0;
            bar.style.marginTop = t.Gap;
            bar.Add(_paneTabs);
            if (Shell.ContentSize.x >= 700)
            {
                // a landscape phone has the width but not the height: the P&L periods sit beside the tabs, and the table
                // gets the header row's height
                bar.Add(Kit.Spacer());
                _periodBar = new VisualElement();
                _periodBar.name = "finance-periods";
                _periodBar.style.flexDirection = FlexDirection.Row;
                _periodBar.style.alignItems = Align.Center;
                _periodBar.style.flexShrink = 0;
                bar.Add(_periodBar);
            }
            root.Add(bar);
            var host = new VisualElement();
            host.style.flexGrow = 1;
            host.style.minHeight = 0;
            host.style.marginTop = t.Gap;
            root.Add(host);

            var pnl = Kit.Scroll();
            pnl.Add(BuildPnl());
            AddPane(host, pnl);

            var cash = Kit.Scroll();
            var cashCard = BuildCash();
            cash.Add(cashCard);
            // the whole chart, its floor and the forecast line fit the pane; the clock is one scroll below
            EventCallback<GeometryChangedEvent> fit = _ =>
            {
                float pane = cash.layout.height, card = cashCard.layout.height, box = _cashBox.layout.height;
                if (!(pane > 1) || !(card > 1) || !(box > 1)) return;   // hidden, or not laid out yet
                float h = Mathf.Clamp(pane - (card - box), 96, 260);
                if (Mathf.Abs(h - box) > 1) _cashBox.style.height = h;
            };
            cash.RegisterCallback(fit);
            cashCard.RegisterCallback(fit);   // the forecast line can wrap later
            _clock = Kit.Card(18);
            _clock.style.marginTop = t.Gap;
            cash.Add(_clock);
            AddPane(host, cash);

            var loans = Kit.Scroll();
            loans.Add(BuildLoansCard());
            AddPane(host, loans);

            var prod = Kit.Scroll();
            prod.Add(BuildProductsCard());
            AddPane(host, prod);
            ShowPane();
        }

        private void AddPane(VisualElement host, VisualElement pane)
        {
            pane.style.position = Position.Absolute;
            pane.style.left = 0; pane.style.right = 0; pane.style.top = 0; pane.style.bottom = 0;
            _panes.Add(pane);
            host.Add(pane);
        }

        /// <summary>Selects a Compact tab (0 P&amp;L, 1 Cash, 2 Loans, 3 By product). The smoke runner may call it.</summary>
        public void SelectTab(int i)
        {
            _pane = Mathf.Clamp(i, 0, 3);
            ShowPane();
            if (_paneTabs != null)
            {
                int k = 0;
                foreach (var c in _paneTabs.Children()) { c.EnableInClassList("df-tab--active", k == _pane); k++; }
            }
            if (_pane == 1) _chart?.Animate();
        }

        private void ShowPane()
        {
            for (int i = 0; i < _panes.Count; i++) _panes[i].style.display = i == _pane ? DisplayStyle.Flex : DisplayStyle.None;
            if (_periodBar != null) _periodBar.style.display = _pane == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_pane < _panes.Count) Tween.FadeIn(_panes[_pane], 0.14f);
        }

        /// <summary>
        /// Shell.ContentSize still holds the previous layout while Layout.Changed fires, so the frame is checked again
        /// once the new size has really been laid out (a window resize, an iPad split view, a rotation).
        /// </summary>
        private void OnRootGeometry(GeometryChangedEvent e)
        {
            if (Root != null && e.oldRect.size != e.newRect.size) Root.schedule.Execute(() => { if (Root != null && Root.panel != null) OnLayout(); });
        }

        public override void OnLayout()
        {
            if (Root == null || PickFrame() == _frame) return;
            Root.Clear();
            Build(Root);
            OnShow();
            Refresh();
        }

        private VisualElement BuildPnl()
        {
            bool compact = _frame == Frame.Compact;
            var pnl = Kit.Card(18);
            var ph = Kit.Row(12);
            ph.style.marginBottom = Theme.Sp(12);
            ph.style.flexWrap = Wrap.Wrap;
            ph.Add(Kit.Caps("Profit and loss"));
            ph.Add(Kit.Spacer());
            _tableNote = Kit.Dim("", Theme.FsTiny);
            _tableNote.style.flexShrink = 1;
            ph.Add(_tableNote);
            ph.Add(Kit.Fixed(10));
            if (Layout.Touch)
            {
                // touch: one explanation for the whole table instead of per-row tips (LAYOUT §5.2)
                var why = Kit.LinkButton("Why these numbers?", OpenPnlWhy, Theme.Amber);
                why.name = "pnl-why";
                ph.Add(why);
            }
            var tabs = Kit.Tabs(new[] { "13 weeks", "52 weeks", "By year" }, _tab, i => { _tab = i; _tableSig = null; _animateNext = true; Refresh(); });
            if (compact && _periodBar != null)
            {
                // beside the pane tabs (BuildCompact); the note (which year is shown) goes
                var why = ph.Q("pnl-why");
                if (why != null) { why.style.marginRight = Theme.T.Gap; _periodBar.Add(why); }
                _periodBar.Add(tabs);
                pnl.style.paddingTop = 4;
            }
            else if (compact)
            {
                pnl.Add(ph);
                tabs.style.marginBottom = Theme.T.Gap;
                pnl.Add(tabs);
            }
            else
            {
                // a tablet's column fits the title, the link and the tabs, not the note as well
                if (_frame == Frame.Regular) _tableNote.style.display = DisplayStyle.None;
                ph.Add(tabs);
                pnl.Add(ph);
            }
            _table = Kit.Col(0);
            pnl.Add(_table);
            return pnl;
        }

        private VisualElement BuildProductsCard()
        {
            var prod = Kit.Card(18);
            var prh = DeskUi.Header("Revenue by product", "Lifetime, after the retail cut");
            prod.Add(prh);
            _products = Kit.Col(8);
            prod.Add(_products);
            return prod;
        }

        private VisualElement BuildLoansCard()
        {
            var lc = Kit.Card(18);
            var lh = DeskUi.Header("Loans", "Early repayment is free");
            Kit.Tip(lh, () => "Loans pay out at once and are repaid in equal weekly instalments of interest and principal. Repaying early costs nothing extra.");
            lc.Add(lh);
            _loans = Kit.Col(10);
            lc.Add(_loans);
            return lc;
        }

        private void OpenPnlWhy()
        {
            var body = Kit.Col(0);
            string[,] lines =
            {
                { "Revenue", "What your products earned after the retailers' 25% cut, plus bulk orders." },
                { "Units sold (cost)", "The unit cost of the devices sold. Stock is paid for when a batch is ordered (30%) and delivered (70%); it shows here when it sells." },
                { "Gross margin", "Revenue minus the cost of the units sold." },
                { "Payroll", "You, your engineers and your leads, plus any severance." },
                { "Research", "Cash paid up front to start research projects." },
                { "Marketing", "Weekly marketing, launch events, focus groups and Expo stands." },
                { "Other", "Rent or upkeep, lab levels, tooling, interest, returns, holding and recalls." },
                { "Profit", "What is left after every cost. There is no corporate tax." },
            };
            for (int i = 0; i < lines.GetLength(0); i++)
            {
                var r = Kit.Col(2);
                r.style.paddingTop = r.style.paddingBottom = 6;
                r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
                r.Add(Kit.Strong(lines[i, 0], Theme.Fs));
                r.Add(Kit.Text(lines[i, 1], Theme.FsSmall, Theme.TextDim));
                body.Add(r);
            }
            var note = Kit.Dim("The 13- and 52-week views fill in as weeks pass while you play; By year has every closed year and this year so far. The last column is each line as a share of revenue.", Theme.FsSmall);
            note.style.marginTop = Theme.T.Gap;
            body.Add(note);
            Shell.OpenSheet("Profit and loss, line by line", body, 620);
        }

        public override void OnShow()
        {
            _tableSig = _prodSig = _loanSig = _clockSig = null;
            _animateNext = true;
            _chart?.Animate();
        }

        public override void Refresh()
        {
            if (G == null || _table == null) return;
            RefreshStrip();
            RefreshCash();
            string ts = _tab + "|" + G.S.Week + "|" + G.S.Years.Count;
            if (ts != _tableSig) { _tableSig = ts; RebuildTable(); }
            string ps = G.S.Week + "|" + G.S.Products.Count;
            if (ps != _prodSig) { _prodSig = ps; RebuildProducts(); }
            string ls = LoanSig();
            if (ls != _loanSig) { _loanSig = ls; RebuildLoans(); }
            string cs = G.S.Week + "|" + G.BelowFloor + "|" + G.S.Facility + "|" + G.S.InsolvencyStart + "|" + Math.Round(G.S.Cash / 1000);
            if (cs != _clockSig) { _clockSig = cs; RebuildClock(); }
            _animateNext = false;
        }

        // ---------------------------------------------------------------- stat strip

        private VisualElement BuildStrip()
        {
            var strip = Kit.Card(16);
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.FlexEnd;   // the bigger Cash figure shares the others' baseline
            strip.style.flexShrink = 0;
            VisualElement host = strip;
            float minW = 0;
            if (_frame == Frame.Compact)
            {
                // 5 stats of at least 150 u; below that (the floor) the strip scrolls sideways with Cash first
                strip.style.paddingTop = strip.style.paddingBottom = 6;
                minW = 150;
                var sc = new ScrollView(ScrollViewMode.Horizontal);
                sc.AddToClassList("df-scroll");
                sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                sc.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                sc.style.flexGrow = 1;
                sc.contentContainer.style.flexDirection = FlexDirection.Row;
                sc.contentContainer.style.flexGrow = 1;
                strip.Add(sc);
                host = sc.contentContainer;
            }
            Action<VisualElement> add = e =>
            {
                e.style.flexGrow = 1; e.style.flexBasis = 0;
                if (minW > 0) { e.style.minWidth = minW; e.style.minHeight = Theme.T.MinTarget; }
                host.Add(e);
            };
            add(DeskUi.Stat("Cash", () => G == null ? "" : "Cash in the bank. It turns amber below zero (you are in the overdraft, at 18% a year) and red below the floor.", out _cash, Theme.FsTitle));
            add(DeskUi.Stat("Overdraft floor", () => G == null ? "" : "You can borrow down to " + Game.Money(G.OverdraftFloor) + ": the larger of " + Game.Money(Defs.OverdraftFloorMin) + " and 12 weeks of expenses (" + Game.Money(G.S.ExpenseAvg) + " a week now). Below it, spending freezes and an 8-week clock starts.", out _floor, Theme.FsBig, Theme.TextDim));
            add(DeskUi.Stat("Weekly expenses", () => G == null ? "" : "Trailing 12-week average of payroll, rent or upkeep, marketing, holding and interest. Payroll alone is " + Game.Money(G.WeeklyPayroll()) + " a week.", out _burn));
            add(DeskUi.Stat("Revenue, 52 weeks", () => G == null ? "" : "Revenue over the last 52 weeks. It decides which loans you can take and when bigger facilities open.", out _rev52, Theme.FsBig, Theme.Teal));
            add(DeskUi.Stat("Net worth", () => G == null ? "" : NetWorthTip(), out _worth));
            return strip;
        }

        private string NetWorthTip()
        {
            double loans = 0, stock = 0, fac = 0;
            foreach (var l in G.S.Loans) loans += l.Principal;
            foreach (var p in G.S.Products) if (p.Owner < 0 && p.Stock > 0) stock += p.Stock * p.UnitCost;
            for (int i = 1; i < G.S.Facility; i++) fac += 0.5 * Defs.Facilities[i].Cost;
            return "Cash " + Game.Money(G.S.Cash) + " − loans " + Game.Money(loans) + " + stock at unit cost " + Game.Money(stock) + " + half of what your facilities cost " + Game.Money(fac) + " = " + Game.Money(G.NetWorth()) + ".";
        }

        private void RefreshStrip()
        {
            double cash = G.S.Cash, worth = G.NetWorth();
            if (double.IsNaN(_shownCash)) _cash.text = Game.Money(cash);
            else if (Math.Abs(_shownCash - cash) > 0.5) Tween.Count(_cash, _shownCash, cash, v => Game.Money(v), _cash);
            _shownCash = cash;
            _cash.style.color = G.BelowFloor ? Theme.Red : cash < 0 ? Theme.Warn : Theme.Text;
            _floor.text = Game.Money(G.OverdraftFloor);
            _burn.text = Game.Money(G.S.ExpenseAvg) + "/wk";
            _rev52.text = Game.Money(G.TrailingRevenue());
            if (double.IsNaN(_shownWorth)) _worth.text = Game.Money(worth);
            else if (Math.Abs(_shownWorth - worth) > 0.5) Tween.Count(_worth, _shownWorth, worth, v => Game.Money(v), _worth);
            _shownWorth = worth;
        }

        // ---------------------------------------------------------------- P&L table

        private struct Col
        {
            public string Name, Tip;
            public double Revenue, Cogs, Payroll, Research, Marketing, Other;
            public string OtherTip;
            public bool Partial;
            public double Profit { get { return Revenue - Cogs - Payroll - Research - Marketing - Other; } }
        }

        /// <summary>A window of recorded weeks; n is the number of weeks it actually covers.</summary>
        private Col WindowCol(int weeks, out int n)
        {
            var rows = FinanceLedger.Last(weeks);
            n = rows.Count;
            int have = Math.Min(weeks, G.S.Week);
            var c = new Col { Name = rows.Count < have ? "Last " + rows.Count + (rows.Count == 1 ? " week" : " weeks") : "Last " + weeks + " weeks" };
            double fac = 0, tool = 0, intr = 0, oth = 0;
            foreach (var r in rows) { c.Revenue += r.Revenue; c.Cogs += r.Cogs; c.Payroll += r.Payroll; c.Research += r.Research; c.Marketing += r.Marketing; fac += r.Facilities; tool += r.Tooling; intr += r.Interest; oth += r.Other; }
            c.Other = fac + tool + intr + oth;
            c.OtherTip = "Rent or upkeep and lab levels " + Game.Money(fac) + ", tooling " + Game.Money(tool) + ", interest " + Game.Money(intr) + ", returns, holding and recalls " + Game.Money(oth) + ".";
            c.Partial = rows.Count < have;
            c.Tip = c.Partial ? "Weeks are recorded as they pass while the game runs: " + rows.Count + " of the last " + have + " so far. Earlier weeks are in the By year view." : "The last " + weeks + " weeks.";
            return c;
        }

        private static Col YearCol(YearReport y)
        {
            return new Col
            {
                Name = y.Year.ToString(), Revenue = y.Revenue, Cogs = y.Cogs, Payroll = y.Payroll, Research = y.Research, Marketing = y.Marketing, Other = y.Other,
                OtherTip = "Rent or upkeep, lab levels, tooling, interest, returns, holding and recalls.", Tip = "The " + y.Year + " year-end report. Cash at the close: " + Game.Money(y.CashEnd) + ".",
            };
        }

        private Col YtdCol()
        {
            var y = G.S.Year0;
            return new Col
            {
                Name = G.Year + " so far", Revenue = y.Revenue, Cogs = y.Cogs, Payroll = y.Payroll, Research = y.Research, Marketing = y.Marketing,
                Other = y.Facilities + y.Tooling + y.Interest + y.Other,
                OtherTip = "Rent or upkeep and lab levels " + Game.Money(y.Facilities) + ", tooling " + Game.Money(y.Tooling) + ", interest " + Game.Money(y.Interest) + ", returns, holding and recalls " + Game.Money(y.Other) + ".",
                Tip = "This calendar year to date: " + G.WeekOfYear + " weeks.",
            };
        }

        private void RebuildTable()
        {
            _table.Clear();
            var cols = new List<Col>();
            if (_tab == 0 || _tab == 1)
            {
                int weeks = _tab == 0 ? 13 : 52;
                int n;
                var c = WindowCol(weeks, out n);
                if (n == 0)
                {
                    double rev = 0;
                    var rw = G.S.RevenueWeeks;
                    for (int i = Math.Max(0, rw.Count - weeks); i < rw.Count; i++) rev += rw[i];
                    _tableNote.text = "";
                    var msg = Kit.Col(8);
                    msg.style.paddingTop = 12; msg.style.paddingBottom = 12;
                    msg.Add(Kit.Text("Revenue in the last " + weeks + " weeks: " + Game.Money(rev) + ".", Theme.Fs));
                    msg.Add(Kit.Dim("The full weekly breakdown is recorded as weeks pass while you play; it fills in from the next week. The By year view has everything so far."));
                    _table.Add(msg);
                    return;
                }
                cols.Add(c);
                var per = c;
                per.Name = "Per week";
                per.Revenue /= n; per.Cogs /= n; per.Payroll /= n; per.Research /= n; per.Marketing /= n; per.Other /= n;
                per.Tip = "The column on the left divided by " + n + " weeks.";
                cols.Add(per);
                _tableNote.text = c.Partial ? "Recorded while playing: " + n + " of " + weeks + " weeks" : "";
            }
            else
            {
                int start = Math.Max(0, G.S.Years.Count - 3);
                for (int i = start; i < G.S.Years.Count; i++) cols.Add(YearCol(G.S.Years[i]));
                cols.Add(YtdCol());
                _tableNote.text = G.S.Years.Count == 0 ? "The first full year closes in week 52" : "";
            }

            // header
            var head = TableRow(true);
            head.Add(Cell("", _labelW, Theme.TextDim, false, true));
            foreach (var c in cols)
            {
                var col = c;
                var h = Cell(c.Name.ToUpperInvariant(), 0, Theme.TextDim, false, true);
                if (!Layout.Touch) Kit.Tip(h, () => col.Tip);
                head.Add(h);
            }
            float mw = MarginW();
            if (_tab == 2) head.Add(Cell("MARGIN", mw, Theme.TextDim, false, true));
            else head.Add(Cell(_frame == Frame.Compact ? "OF REV." : "OF REVENUE", mw, Theme.TextDim, false, true));
            _table.Add(head);

            var last = cols[cols.Count - 1];
            var basis = _tab == 2 ? last : cols[0];
            AddLine("Revenue", cols, c => c.Revenue, basis, false, "What your products earned after the retailers' 25% cut, plus bulk orders.", Theme.Teal);
            AddLine("Units sold (cost)", cols, c => -c.Cogs, basis, false, "The unit cost of the devices sold. Stock is paid for when a batch is ordered (30%) and delivered (70%); it shows here when it sells.");
            AddLine("Gross margin", cols, c => c.Revenue - c.Cogs, basis, true, "Revenue minus the cost of the units sold.");
            AddLine("Payroll", cols, c => -c.Payroll, basis, false, "You, your engineers and your leads, plus any severance.");
            AddLine("Research", cols, c => -c.Research, basis, false, "Cash paid up front to start research projects.");
            AddLine("Marketing", cols, c => -c.Marketing, basis, false, "Weekly marketing, launch events, focus groups and Expo stands.");
            AddLine("Other", cols, c => -c.Other, basis, false, null, null, cols);
            AddLine("Profit", cols, c => c.Profit, basis, true, "What is left after every cost. There is no corporate tax.");
            if (_tab == 2 && G.S.Years.Count > 0 && Flows.OpenYearEnd != null)
            {
                var r = Kit.Row(10);
                r.style.marginTop = 12;
                r.Add(Kit.Spacer());
                r.Add(Kit.Button("Replay the " + G.S.Years[G.S.Years.Count - 1].Year + " year-end report", () => Flows.OpenYearEnd(Shell), Kit.BtnKind.Ghost, true));
                _table.Add(r);
            }
            if (_animateNext) Tween.FadeIn(_table, 0.25f);
        }

        private float MarginW() { return _frame == Frame.Wide ? 110 : _frame == Frame.Regular ? 96 : 72; }

        /// <summary>A read-only table row: 38 on Wide, 36 on Regular, 30 on Compact (LAYOUT §4.8; not a tap target).</summary>
        private VisualElement TableRow(bool header)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.height = header ? 30 : _frame == Frame.Wide ? 38 : _frame == Frame.Regular ? 36 : 30;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
            r.style.paddingLeft = r.style.paddingRight = 8;
            return r;
        }

        private static Label Cell(string text, float width, Color c, bool strong, bool caps = false)
        {
            var l = caps ? Kit.Caps(text, c) : Kit.Display(text, Theme.Fs, c, strong);
            if (width > 0) { l.style.width = width; l.style.flexShrink = 0; }
            else { l.style.flexGrow = 1; l.style.flexBasis = 0; l.style.unityTextAlign = TextAnchor.MiddleRight; }
            if (width > 0 && width < 115) l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        private void AddLine(string name, List<Col> cols, Func<Col, double> f, Col basis, bool total, string tip, Color? color = null, List<Col> otherCols = null)
        {
            var r = TableRow(false);
            bool touch = Layout.Touch;
            if (!touch) r.AddToClassList("df-row");
            r.style.paddingTop = r.style.paddingBottom = 0;   // the class's 10 u would push the labels off the numbers' line
            // hover highlight for the per-row tips; on touch the rows are read-only
            if (total) r.style.backgroundColor = new Color(1, 1, 1, 0.025f);
            var nl = total ? Kit.Strong(name, Theme.Fs) : Kit.Text(name, Theme.Fs, Theme.TextDim);
            nl.style.width = _labelW; nl.style.flexShrink = 0;
            nl.style.whiteSpace = WhiteSpace.NoWrap;
            r.Add(nl);
            foreach (var c in cols)
            {
                double v = f(c);
                var col = color ?? (total ? (v >= 0 ? Theme.Lime : Theme.Red) : (v < 0 ? Theme.Text : Theme.Text));
                string s = v < 0 ? "−" + Game.Money(-v) : Game.Money(v);
                if (Math.Abs(v) < 0.5) { s = "—"; col = Theme.TextFaint; }
                var cell = Cell(s, 0, col, total);
                if (otherCols != null && !touch) { var cc = c; Kit.Tip(cell, () => cc.OtherTip); }
                r.Add(cell);
            }
            double bv = f(basis);
            string share = basis.Revenue > 0.5 ? (bv < 0 && Math.Round(-bv / basis.Revenue * 100) >= 1 ? "−" : "") + (Math.Abs(bv) / basis.Revenue * 100).ToString("0") + "%" : "—";
            r.Add(Cell(share, MarginW(), Theme.TextDim, false));
            string t = tip ?? (otherCols != null && otherCols.Count > 0 ? otherCols[otherCols.Count - 1].OtherTip : "");
            if (!string.IsNullOrEmpty(t) && !touch) Kit.Tip(nl, () => t);
            _table.Add(r);
        }

        // ---------------------------------------------------------------- revenue by product

        private void RebuildProducts()
        {
            _products.Clear();
            var list = new List<Product>();
            foreach (var p in G.S.Products) if (p.Owner < 0 && (p.Revenue > 0 || G.OnSale(p))) list.Add(p);
            list.Sort((a, b) => b.Revenue.CompareTo(a.Revenue));
            if (list.Count == 0) { _products.Add(Kit.Dim("Nothing on sale yet. Revenue arrives the week your first batch lands and the launch is committed.")); return; }
            double max = Math.Max(1, list[0].Revenue), total = 0;
            foreach (var p in list) total += p.Revenue;
            var cc = Theme.Company(G.S.CompanyColor);
            int i = 0;
            foreach (var p in list)
            {
                var row = Kit.Row(12);
                row.style.height = _frame == Frame.Wide ? 34 : 48;
                var nm = Kit.Col(0);
                nm.style.width = _labelW;
                nm.style.flexShrink = 0;
                nm.Add(Kit.Strong(p.Name, Theme.FsSmall));
                nm.Add(Kit.Dim(StageName(p) + " · " + Game.Money(p.Price), Theme.FsTiny));
                row.Add(nm);
                var bar = new Kit.Bar(cc, 10, Theme.Raised);
                bar.style.flexGrow = 1;
                float target = (float)(p.Revenue / max);
                if (_animateNext) Tween.To(0.6f, k => bar.SetValue(target * k), Tween.OutCubic, null, 0.05f * i, bar); else bar.SetValue(target);
                row.Add(bar);
                var v = Kit.Display(Game.Money(p.Revenue), Theme.FsSmall, Theme.Text, true);
                v.style.width = 90; v.style.unityTextAlign = TextAnchor.MiddleRight;
                v.style.flexShrink = 0;
                row.Add(v);
                var sh = Kit.Dim((p.Revenue / Math.Max(1, total) * 100).ToString("0") + "%", Theme.FsTiny);
                sh.style.width = 44; sh.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(sh);
                var prod = p;
                Kit.Tip(row, () =>
                {
                    long u13 = 0;
                    for (int k = Math.Max(0, prod.Weekly.Count - 13); k < prod.Weekly.Count; k++) u13 += prod.Weekly[k];
                    return prod.Name + ": " + Game.Units(prod.Units) + " units since launch for " + Game.Money(prod.Revenue) + " (" + Game.Money(prod.Price * (1 - Defs.ChannelCut)) + " each after the 25% retail cut). " + Game.Units(u13) + " sold in the last 13 weeks; " + Game.Units(prod.Stock) + " in stock.";
                });
                Kit.Click(row, () => { if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, prod.Id); else Shell.Show(ScreenId.Products); });
                _products.Add(row);
                i++;
            }
            DeskUi.ApplyGap(_products, 8, false);
        }

        private static string StageName(Product p)
        {
            switch ((ProductStage)p.Stage)
            {
                case ProductStage.Prototyping: return "Prototype";
                case ProductStage.Ready: return "Ready";
                case ProductStage.OnSale: return "On sale";
                case ProductStage.Clearance: return "Clearance";
                default: return "Retired";
            }
        }

        // ---------------------------------------------------------------- cash chart and forecast

        private VisualElement BuildCash()
        {
            var card = Kit.Card(18);
            var h = Kit.Row(12);
            h.style.marginBottom = Theme.Sp(10);
            h.style.flexWrap = Wrap.Wrap;
            h.Add(Kit.Caps("Cash"));
            h.Add(Kit.Spacer());
            _cashSwatch = Legend(Theme.Lime, "Cash", false);   // recoloured to the company colour with the series
            h.Add(_cashSwatch);
            h.Add(Legend(Theme.Amber, "12-week forecast", true));
            h.Add(Legend(Theme.Red, "Overdraft floor", true));
            card.Add(h);
            var box = _cashBox = new VisualElement();
            box.style.height = _frame == Frame.Wide ? 260 : _frame == Frame.Regular ? 240 : 180;
            _chart = new CashChart();
            _chart.style.flexGrow = 1;
            _chart.style.marginLeft = 64;
            box.Add(_chart);
            _chartHi = Kit.Dim("", Theme.FsTiny);
            _chartHi.style.position = Position.Absolute; _chartHi.style.left = 0; _chartHi.style.top = 0;
            box.Add(_chartHi);
            _chartLo = Kit.Dim("", Theme.FsTiny);
            _chartLo.style.position = Position.Absolute; _chartLo.style.left = 0; _chartLo.style.bottom = 0;
            box.Add(_chartLo);
            Kit.Tip(box, () => G == null ? "" : "Cash at the end of each week (up to two years back), the overdraft floor at " + Game.Money(G.OverdraftFloor) + " and a 12-week forecast. " + ForecastTip());
            card.Add(box);
            _forecastLine = Kit.Text("", Theme.FsSmall, Theme.Text);
            _forecastLine.style.marginTop = Theme.Sp(10);
            card.Add(_forecastLine);
            return card;
        }

        private VisualElement _cashSwatch, _cashBox;

        private VisualElement Legend(Color c, string text, bool dashed)
        {
            var r = Kit.Row(6);
            var sw = new VisualElement();
            sw.style.width = 14; sw.style.height = dashed ? 2 : 3;
            sw.style.backgroundColor = c;
            r.Add(sw);
            r.Add(Kit.Dim(text, Theme.FsTiny));
            r.style.marginLeft = 12;
            return r;
        }

        private string ForecastTip()
        {
            var f = CashForecast.Run(G);
            return "The forecast assumes revenue holds at the 8-week average (" + Game.Money(f.Revenue) + " a week) against payroll " + Game.Money(f.Payroll) + ", rent " + Game.Money(f.Upkeep) + ", marketing " + Game.Money(f.Marketing) + (f.Loans > 0 ? " and loan payments " + Game.Money(f.Loans) : "") + " a week" + (f.Batches > 0 ? ", plus " + Game.Money(f.Batches) + " of batch balances due on delivery" : "") + ". New orders, research and launches are not in it.";
        }

        private void RefreshCash()
        {
            var hist = G.S.CashHistory;
            var vals = new List<float>();
            for (int i = Math.Max(0, hist.Count - 104); i < hist.Count; i++) vals.Add((float)hist[i]);
            if (vals.Count == 0) vals.Add((float)G.S.Cash);
            if (vals.Count == 1) vals.Insert(0, vals[0]);
            var f = CashForecast.Run(G);
            _chart.Color = Theme.Company(G.S.CompanyColor);
            if (_cashSwatch != null && _cashSwatch.childCount > 0) _cashSwatch[0].style.backgroundColor = _chart.Color;
            _chart.Set(vals, f.Cash, (float)G.OverdraftFloor);
            _chartHi.text = Game.Money(_chart.Hi);
            _chartLo.text = Game.Money(_chart.Lo);
            double end = f.Cash[f.Cash.Count - 1];
            double net = f.Revenue - f.Burn;
            string trend = net >= 0 ? "gaining about " + Game.Money(net) + " a week" : "burning about " + Game.Money(-net) + " a week";
            if (f.FloorWeek > 0)
            {
                _forecastLine.text = "At this pace cash crosses the overdraft floor in " + f.FloorWeek + (f.FloorWeek == 1 ? " week" : " weeks") + ". Cut costs, raise sales or borrow.";
                _forecastLine.style.color = Theme.Red;
            }
            else
            {
                _forecastLine.text = "In 12 weeks: about " + Game.Money(end) + " (" + trend + (f.Batches > 0 ? ", with " + Game.Money(f.Batches) + " of batches to pay on delivery" : "") + ").";
                _forecastLine.style.color = end < 0 ? Theme.Warn : Theme.Text;
            }
        }

        // ---------------------------------------------------------------- loans

        private static double Payment(LoanDef d)
        {
            int weeks = d.Years * 52;
            double r = d.Rate / 52;
            return d.Amount * r / (1 - Math.Pow(1 + r, -weeks));
        }

        private string LoanSig()
        {
            var s = "";
            foreach (var l in G.S.Loans) s += l.Def + ":" + l.WeeksLeft + ":" + (G.S.Cash >= l.Principal) + ";";
            double tr = G.TrailingRevenue();
            foreach (var d in Defs.Loans) s += (tr >= d.MinRevenue ? "1" : "0");
            return s + (G.S.Week / 4);
        }

        private void RebuildLoans()
        {
            _loans.Clear();
            var row = Kit.Row(10, Align.Stretch);
            double tr = G.TrailingRevenue();
            for (int i = 0; i < Defs.Loans.Length; i++)
            {
                var d = Defs.Loans[i];
                int idx = i;
                bool held = false;
                foreach (var l in G.S.Loans) if (l.Def == i) held = true;
                bool eligible = tr >= d.MinRevenue;
                double pay = Payment(d);
                double interest = pay * d.Years * 52 - d.Amount;
                var c = Kit.Card(14);
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.backgroundColor = Theme.Raised;
                if (!eligible) c.style.opacity = 0.6f;
                c.Add(Kit.Caps(d.Name + " loan", eligible ? Theme.Amber : Theme.TextFaint));
                c.Add(Kit.Display(Game.Money(d.Amount), Theme.FsBig, Theme.Text, true));
                c.Add(Kit.Dim((d.Rate * 100).ToString("0") + "% · " + d.Years + " years", Theme.FsSmall));
                c.Add(Kit.Text(Game.Money(pay) + " a week", Theme.FsSmall, Theme.Text));
                if (!eligible)
                {
                    var pr = new Kit.Bar(Theme.Amber, 4);
                    pr.style.marginTop = 6;
                    pr.SetValue((float)(tr / d.MinRevenue));
                    c.Add(pr);
                    c.Add(Kit.Dim("Needs " + Game.Money(d.MinRevenue) + " revenue a year", Theme.FsTiny));
                }
                c.Add(Kit.Spacer());
                var b = Kit.Button(held ? "Taken" : "Borrow", () => ConfirmLoan(idx), Kit.BtnKind.Normal, true);
                b.style.marginTop = 8;
                b.SetEnabled(eligible && !held);
                c.Add(b);
                Kit.Tip(c, () => d.Name + " loan: " + Game.Money(d.Amount) + " now at " + (d.Rate * 100).ToString("0") + "% a year, repaid as " + Game.Money(pay) + " a week for " + (d.Years * 52) + " weeks: " + Game.Money(interest) + " of interest in all if you keep it to the end. " + (eligible ? "" : "You need " + Game.Money(d.MinRevenue) + " of revenue in the last 52 weeks; you have " + Game.Money(tr) + "."));
                row.Add(c);
            }
            _loans.Add(row);

            if (G.S.Loans.Count == 0) { _loans.Add(Kit.Dim("No loans outstanding.", Theme.FsSmall)); DeskUi.ApplyGap(_loans, 10, false); return; }
            for (int i = 0; i < G.S.Loans.Count; i++)
            {
                var l = G.S.Loans[i];
                var d = Defs.Loans[l.Def];
                int idx = i;
                var r = Kit.Row(12);
                r.AddToClassList("df-row");
                var cl = Kit.Col(0);
                cl.style.flexShrink = 1;
                cl.Add(Kit.Strong(d.Name + " loan: " + Game.Money(l.Principal) + " left", Theme.FsSmall));
                cl.Add(Kit.Dim(Game.Money(l.Payment) + " a week · " + l.WeeksLeft + " weeks to go (to " + Game.DateString(G.S.Week + l.WeeksLeft) + ")", Theme.FsTiny));
                r.Add(cl);
                r.Add(Kit.Spacer());
                var total = new Kit.Bar(Theme.Teal, 6);
                total.style.width = _frame == Frame.Compact ? 72 : 120;
                total.SetValue((float)(1 - l.Principal / d.Amount));
                r.Add(total);
                bool can = G.S.Cash >= l.Principal;
                var b = Kit.Button("Repay", () => { G.RepayLoan(idx); Sfx.Coin(); Shell.Toast("Repaid the " + d.Name.ToLowerInvariant() + " loan.", Theme.Lime, IconKind.Cash); Session.Changed(); }, Kit.BtnKind.Ghost, true);
                b.SetEnabled(can);
                r.Add(DeskUi.Wrap(b, () => can ? "Pay off the " + Game.Money(l.Principal) + " left in one go. No penalty; it saves the interest still to come." : "You need " + Game.Money(l.Principal) + " in cash to repay it."));
                Kit.Tip(cl, () => "Repaid " + (100 * (1 - l.Principal / d.Amount)).ToString("0") + "% of " + Game.Money(d.Amount) + ". This week's interest is about " + Game.Money(l.Principal * d.Rate / 52) + ".");
                _loans.Add(r);
            }
            DeskUi.ApplyGap(_loans, 10, false);
        }

        private void ConfirmLoan(int def)
        {
            var d = Defs.Loans[def];
            double pay = Payment(d);
            int weeks = d.Years * 52;
            // a confirm: an Alert on every class (LAYOUT §4.9)
            Shell.Alert("Borrow " + Game.Money(d.Amount) + "?",
                (d.Rate * 100).ToString("0") + "% a year: " + Game.Money(pay) + " a week for " + weeks + " weeks, " + Game.Money(pay * weeks - d.Amount) + " of interest in all. The cash arrives now; payments start next week and run to " + Game.DateString(G.S.Week + weeks) + ". You can repay early at any time for free.",
                "Borrow " + Game.Money(d.Amount), () =>
                {
                    string err;
                    if (G.TakeLoan(def, out err)) { Sfx.Coin(); Shell.Toast("Borrowed " + Game.Money(d.Amount) + " at " + (d.Rate * 100).ToString("0") + "%: " + Game.Money(pay) + " a week.", Theme.Lime, IconKind.Cash); Session.Changed(); }
                    else { Sfx.Error(); Shell.Toast(err, Theme.Red, IconKind.Warn); }
                }, "Not now");
        }

        // ---------------------------------------------------------------- insolvency clock and restructuring

        private void RebuildClock()
        {
            _clock.Clear();
            bool below = G.BelowFloor;
            bool running = G.S.InsolvencyStart >= 0;
            _clock.style.borderLeftWidth = below ? 4 : 1;
            _clock.style.borderLeftColor = below ? Theme.Red : new Color(0.157f, 0.184f, 0.224f);
            var h = Kit.Row(10);
            h.style.marginBottom = 10;
            h.Add(Kit.Caps("Insolvency clock", below ? Theme.Red : Theme.TextDim));
            h.Add(Kit.Spacer());
            h.Add(Kit.Chip(below ? "Running" : "Stopped", below ? Theme.Red : Theme.Lime, below));
            _clock.Add(h);

            if (!below)
            {
                double head = G.S.Cash - G.OverdraftFloor;
                var meter = new Headroom { Floor = (float)G.OverdraftFloor, Cash = (float)G.S.Cash, Top = (float)Math.Max(G.S.Cash, Math.Max(Defs.StartCash, -G.OverdraftFloor)) };
                meter.style.height = 10;
                _clock.Add(meter);
                var l = Kit.Text(Game.Money(head) + " of headroom above the floor." + (G.S.Cash < 0 ? " You are in the overdraft, paying 18% a year on " + Game.Money(-G.S.Cash) + "." : ""), Theme.FsSmall, G.S.Cash < 0 ? Theme.Warn : Theme.TextDim);
                l.style.marginTop = 8;
                _clock.Add(l);
                Kit.Tip(meter, () => "Left end: the overdraft floor (" + Game.Money(G.OverdraftFloor) + "). White line: zero. Below the floor, spending freezes and you have 8 weeks to recover before the creditors take the lab.");
                return;
            }

            int used = running ? G.S.Week - G.S.InsolvencyStart : 0;
            int left = Math.Max(0, Defs.InsolvencyWeeks - used);
            var pips = new Pips(Defs.InsolvencyWeeks, 320, 14) { Filled = used, On = Theme.Red };
            _clock.Add(pips);
            var big = Kit.Display(left + (left == 1 ? " week left" : " weeks left"), Theme.FsTitle, Theme.Red, true);
            big.style.marginTop = 8;
            _clock.Add(big);
            _clock.Add(Kit.Text("Cash is " + Game.Money(G.OverdraftFloor - G.S.Cash) + " below the floor. Get back above " + Game.Money(G.OverdraftFloor) + " by " + Game.DateString((running ? G.S.InsolvencyStart : G.S.Week) + Defs.InsolvencyWeeks) + ", or the company goes bankrupt. New orders, research, hires and facilities are frozen.", Theme.FsSmall, Theme.Text));
            Tween.Pulse(big, 0.04f, 0.5f);

            _clock.Add(Kit.Divider());
            _clock.Add(Kit.Caps("Restructuring", Theme.Amber));
            // sell a facility tier
            var r1 = Kit.Row(12);
            r1.style.marginTop = 8;
            var c1 = Kit.Col(0); c1.style.flexShrink = 1;
            if (G.S.Facility > 1)
            {
                c1.Add(Kit.Strong("Sell the " + G.Facility.Name + "  +" + Game.Money(G.FacilitySaleValue()), Theme.FsSmall));
                c1.Add(Kit.Dim("Move back to the " + Defs.Facilities[G.S.Facility - 2].Name + " at half what you paid. Staff above its cap of " + Defs.Facilities[G.S.Facility - 2].StaffCap + " leave, and the extra research bays close.", Theme.FsTiny));
            }
            else
            {
                c1.Add(Kit.Strong("Sell a facility", Theme.FsSmall, Theme.TextFaint));
                c1.Add(Kit.Dim("The garage is all you have; there is nothing to sell.", Theme.FsTiny));
            }
            r1.Add(c1);
            r1.Add(Kit.Spacer());
            var sell = Kit.Button("Sell", ConfirmSell, Kit.BtnKind.Danger, true);
            sell.SetEnabled(G.S.Facility > 1);
            r1.Add(sell);
            _clock.Add(r1);
            // bridge investor (an offer on the deal desk)
            var r2 = Kit.Row(12);
            r2.style.marginTop = 10;
            var c2 = Kit.Col(0); c2.style.flexShrink = 1;
            bool offer = false;
            foreach (var o in G.S.Offers) if (o.Type == (int)OfferType.BridgeInvestor && !o.Accepted) offer = true;
            c2.Add(Kit.Strong("Take a bridge investor", Theme.FsSmall));
            c2.Add(Kit.Dim(offer ? "An investor is on the deal desk: cash now for a share of the company." : "No investor is offering right now.", Theme.FsTiny));
            r2.Add(c2);
            r2.Add(Kit.Spacer());
            var go = Kit.Button("Deal desk", () => Shell.Show(ScreenId.Offers), Kit.BtnKind.Normal, true);
            go.SetEnabled(offer);
            r2.Add(go);
            _clock.Add(r2);
            // borrow
            bool small = true;
            foreach (var l in G.S.Loans) if (l.Def == 0) small = false;
            var r3 = Kit.Row(12);
            r3.style.marginTop = 10;
            var c3 = Kit.Col(0); c3.style.flexShrink = 1;
            c3.Add(Kit.Strong("Borrow", Theme.FsSmall));
            c3.Add(Kit.Dim(small ? "The small loan is open to everyone: " + Game.Money(Defs.Loans[0].Amount) + " now." : "You already hold the small loan.", Theme.FsTiny));
            r3.Add(c3);
            r3.Add(Kit.Spacer());
            var bl = Kit.Button("Borrow", () => ConfirmLoan(0), Kit.BtnKind.Normal, true);
            bl.SetEnabled(small);
            r3.Add(bl);
            _clock.Add(r3);
        }

        private void ConfirmSell()
        {
            if (G.S.Facility <= 1) return;
            var back = Defs.Facilities[G.S.Facility - 2];
            Shell.Alert("Sell the " + G.Facility.Name + "?",
                "You get " + Game.Money(G.FacilitySaleValue()) + " now and move back to the " + back.Name + ": room for " + back.StaffCap + " engineers and " + back.Bays + (back.Bays == 1 ? " research bay" : " research bays") + ". Projects in the closed bays stop.",
                "Sell", () =>
                {
                    double v = G.FacilitySaleValue();
                    if (G.SellFacility()) { Sfx.Thump(); Shell.Toast("Sold for " + Game.Money(v) + ". Back in the " + G.Facility.Name + ".", Theme.Warn, IconKind.Home); Session.Changed(); }
                }, "Keep it", true);
        }
    }
}
