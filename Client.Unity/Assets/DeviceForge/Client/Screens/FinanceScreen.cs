using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// MONEY (GAME_DESIGN §11.3, docs/VISUAL.md §3.8), picture first: a piggy bank with pipes of coins in and out, as thick as
    /// the amounts; the money ahead as one line with the lowest allowed; loans as picture cards; and what each phone earned.
    /// On a phone these are five tabs (the fifth: every year of the story), where there is room one page. The table with every line, and what the words mean, is
    /// behind [Table]. When money is below the lowest allowed, the rescue card comes first.
    /// </summary>
    public sealed class FinanceScreen : Instrument
    {
        public override string Title { get { return "Money"; } }

        private bool _page, _narrow, _short;
        private Vector2 _builtArea;
        private int _tab;             // 0 Flow, 1 Ahead, 2 Loans, 3 Phones, 4 Years
        private int _period = 2;      // 0: 13 weeks, 1: 52 weeks, 2: this year
        private VisualElement _tabs, _periods, _loans, _phones, _rescue, _alarm;
        private readonly List<VisualElement> _panes = new List<VisualElement>();
        private MoneyFlow _flow;
        private MoneyYears _years;
        private bool _allTime, _allPhones;
        private VisualElement _range;
        private readonly Dictionary<int, PhoneRow> _phoneRows = new Dictionary<int, PhoneRow>();
        private CashChart _chart;
        private Label _hi, _now, _ahead, _floor;
        private VisualElement _aheadLine;
        private string _loanSig, _phoneSig, _rescueSig;
        // the table sheet
        private VisualElement _table, _tableSheet;
        private int _tablePeriod = 2;
        private string _tableSig;
        private int _tableBack;       // how many years the Years table has been turned back

        private static readonly string[] TabNames = { "money-tab-flow", "money-tab-ahead", "money-tab-loans", "money-tab-phones", "money-tab-years" };

        /// <summary>One phone's row; it stays while the order stays, so a week that passes never takes it from under a finger.</summary>
        private sealed class PhoneRow { public Kit.PicProgress Bar; public Label Sold; }

        private static void NameTabs(VisualElement tabs, string stem)
        {
            int i = 0;
            foreach (var c in tabs.Children()) c.name = stem + i++;
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            _panes.Clear();
            _tabs = null;
            _loanSig = _phoneSig = _rescueSig = null;
            _phoneRows.Clear();
            var t = Theme.T;
            var area = _builtArea = Shell.ContentSize;
            _page = area.x >= 880 && area.y >= 540;
            _narrow = area.x < 660;
            _short = area.y < 325;
            root.style.flexDirection = FlexDirection.Column;

            var top = Row();
            top.style.flexShrink = 0;
            if (!_page)
            {
                _tabs = Kit.PicTabs(new[] { new PicTab("icons/nav_money", "Flow"), new PicTab("icons/stat_profit", "Ahead"), new PicTab("research/loan_small", "Loans"), new PicTab("icons/nav_products", "Phones"), new PicTab("icons/calendar", "Years") }, _tab, SelectTab);
                _tabs.name = "finance-tabs";
                for (int i = 0; i < TabNames.Length; i++) _tabs[i].name = TabNames[i];
                top.Add(_tabs);
            }
            top.Add(Kit.Spacer());
            _periods = Kit.Tabs(new[] { "13 wk", "52 wk", _narrow ? "Year" : "This year" }, _period, i => { _period = i; Refresh(); });
            _periods.name = "finance-periods";
            NameTabs(_periods, "period-");
            top.Add(_periods);
            var table = Kit.PicButton("research/ledger", "Table", OpenTable);
            table.style.backgroundColor = Theme.Well;
            table.name = "finance-table";
            table.style.marginLeft = 6;
            top.Add(table);
            root.Add(top);

            _alarm = Kit.ActionButton("Out of money! Get help", "icons/state_bad", OpenRescue, Kit.BtnKind.Danger);
            _alarm.name = "finance-alarm";
            _alarm.style.marginTop = t.GapS + 2;
            _alarm.style.flexShrink = 0;
            root.Add(_alarm);

            _flow = new MoneyFlow(_narrow, _page, OpenPurse);
            _years = new MoneyYears(Shell, _narrow, _page ? 420 : area.y - 20 - 48 - t.Gap);
            var ahead = BuildAhead();
            _loans = new VisualElement();
            _phones = new VisualElement();
            _rescue = Kit.Card();
            _rescue.name = "finance-rescue";

            if (_page)
            {
                var main = Row();
                main.style.alignItems = Align.Stretch;
                main.style.flexGrow = 1;
                main.style.minHeight = 0;
                main.style.marginTop = t.Gap;
                root.Add(main);
                var left = Kit.Scroll();
                left.style.flexGrow = 6; left.style.flexBasis = 0;
                main.Add(left);
                var fc = Kit.Card();
                fc.style.flexGrow = 1; fc.style.flexShrink = 0;
                fc.style.maxHeight = 640;
                _flow.style.flexGrow = 1;
                fc.Add(_flow);
                left.contentContainer.style.flexGrow = 1;
                left.Add(fc);
                _phones.style.marginTop = t.Gap;
                left.Add(_phones);
                var right = Kit.Scroll();
                right.style.flexGrow = 5; right.style.flexBasis = 0;
                right.style.marginLeft = t.Gap;
                main.Add(right);
                _rescue.style.marginBottom = t.Gap;
                right.Add(_rescue);
                right.contentContainer.style.flexGrow = 1;
                ahead.style.flexGrow = 1; ahead.style.flexShrink = 0;
                ahead.style.maxHeight = Layout.Wide ? 520 : 460;
                right.Add(ahead);
                _loans.style.marginTop = t.Gap;
                right.Add(_loans);
                _years.style.marginTop = t.Gap;
                left.Add(_years);
                return;
            }
            var host = new VisualElement();
            host.style.flexGrow = 1;
            host.style.minHeight = 0;
            host.style.marginTop = t.Gap;
            root.Add(host);
            // a see-through card keeps the words readable over the coins
            var flowCard = Kit.Card();
            flowCard.style.paddingTop = flowCard.style.paddingBottom = 2;
            flowCard.style.backgroundColor = ResearchModel.A(Theme.W.Card, 0.78f);
            _flow.style.flexGrow = 1;
            flowCard.Add(_flow);
            AddPane(host, flowCard);
            var ap = new VisualElement();
            _rescue.style.marginBottom = t.Gap;
            ap.Add(_rescue);
            ahead.style.flexGrow = 1;
            ap.Add(ahead);
            AddPane(host, ap);
            AddPane(host, _loans);
            AddPane(host, _phones);
            AddPane(host, _years);
            ShowPane();
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        private void AddPane(VisualElement host, VisualElement content)
        {
            var pane = Kit.Scroll();
            pane.style.position = Position.Absolute;
            pane.style.left = pane.style.right = pane.style.top = pane.style.bottom = 0;
            pane.contentContainer.style.flexGrow = 1;
            content.style.flexGrow = 1;
            pane.Add(content);
            _panes.Add(pane);
            host.Add(pane);
        }

        /// <summary>Selects a tab (0 Flow, 1 Ahead, 2 Loans, 3 Phones, 4 Years); nothing where everything is on one page. The smoke runner may call it.</summary>
        public void SelectTab(int i)
        {
            _tab = Mathf.Clamp(i, 0, TabNames.Length - 1);
            if (_tabs == null) return;
            Kit.SelectTab(_tabs, _tab);
            ShowPane();
            if (_tab == 1) _chart.Animate();
            if (_tab == 2) Intro.Show("i_loan");
        }

        private void ShowPane()
        {
            for (int i = 0; i < _panes.Count; i++) _panes[i].style.display = i == _tab ? DisplayStyle.Flex : DisplayStyle.None;
            if (_tab < _panes.Count) Tween.FadeIn(_panes[_tab], 0.14f);
            _periods.style.display = _page || _tab == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public override void OnLayout()
        {
            if (Root == null || (Shell.ContentSize - _builtArea).sqrMagnitude < 1) return;
            Root.Clear();
            Build(Root);
            Refresh();
        }

        public override void OnShow()
        {
            _loanSig = _phoneSig = _rescueSig = null;
            _chart?.Animate();
        }

        public override void Refresh()
        {
            if (G == null || _flow == null) return;
            var s = G.S;
            int n;
            var c = _period == 2 ? YearSoFar() : Window(_period == 0 ? 13 : 52, out n);
            _flow.Set(c.Revenue - c.Offers, c.Offers, new[] { c.Cogs, c.Payroll, c.Research, c.Marketing, c.Other }, s.Cash, G.BelowFloor, c.Tip, c.OtherTip, BestPhone(), c.Invested);
            RefreshAhead();
            bool below = G.BelowFloor;
            _alarm.style.display = below && !_page && _tab != 1 ? DisplayStyle.Flex : DisplayStyle.None;

            string ls = (s.Week / 4) + "|";
            foreach (var l in s.Loans) ls += l.Def + ":" + l.WeeksLeft + ":" + (s.Cash >= l.Principal) + ";";
            foreach (var d in Defs.Loans) ls += G.TrailingRevenue() >= d.MinRevenue ? "1" : "0";
            // what is under a finger stays until the finger is up
            bool hold = _phoneSig != null && TeamKit.FingerHolds(Root, Refresh);
            if (ls != _loanSig && !hold) { _loanSig = ls; BuildLoans(); }
            if (!hold) { BuildPhones(); _years.Refresh(); }
            string rs = below + "|" + s.Facility + "|" + s.InsolvencyStart + "|" + (below ? s.Week + "|" + s.Offers.Count + "|" + s.Loans.Count : 0);
            if (rs != _rescueSig && !hold) { _rescueSig = rs; BuildRescue(_rescue, null); }
            _rescue.style.display = below ? DisplayStyle.Flex : DisplayStyle.None;
            if (_table != null && _table.panel != null) FillTable();
        }

        // ---------------------------------------------------------------- the figures

        private struct Col
        {
            public string Name, Tip, OtherTip;
            public double Revenue, Offers, Cogs, Payroll, Research, Marketing, Other, Invested;
            public double Profit { get { return Revenue - Cogs - Payroll - Research - Marketing - Other; } }
        }

        /// <summary>Recorded weeks. n is how many weeks it covers: they are recorded while the game is played.</summary>
        private Col Window(int weeks, out int n)
        {
            var rows = FinanceLedger.Last(weeks);
            n = rows.Count;
            int have = Math.Min(weeks, G.S.Week);
            var c = new Col { Name = "Last " + n + " wk" };
            double fac = 0, tool = 0, intr = 0, oth = 0;
            foreach (var r in rows) { c.Revenue += r.Revenue; c.Offers += r.Offers; c.Cogs += r.Cogs; c.Payroll += r.Payroll; c.Research += r.Research; c.Marketing += r.Marketing; fac += r.Facilities; tool += r.Tooling; intr += r.Interest; oth += r.Other; c.Invested += r.Invested; }
            c.Other = fac + tool + intr + oth;
            c.OtherTip = OtherText(fac, tool, intr, oth);
            c.Tip = n < have ? "Weeks are noted while you play: " + n + " of the last " + have + " so far. This year has everything." : "The last " + weeks + " weeks.";
            return c;
        }

        private static string OtherText(double fac, double tool, double intr, double oth)
        {
            return "House and lab " + Game.Money(fac) + ", tools for new phones " + Game.Money(tool) + ", interest " + Game.Money(intr) + ", returns and storage " + Game.Money(oth) + ".";
        }

        private Col YearSoFar()
        {
            var y = G.S.Year0;
            return new Col
            {
                Name = G.Year + " so far", Revenue = y.Revenue, Offers = y.Offers, Cogs = y.Cogs, Payroll = y.Payroll, Research = y.Research, Marketing = y.Marketing, Invested = y.Invested,
                Other = y.Facilities + y.Tooling + y.Interest + y.Other, OtherTip = OtherText(y.Facilities, y.Tooling, y.Interest, y.Other),
                Tip = G.Year + ", " + G.WeekOfYear + " weeks so far.",
            };
        }

        private static Col Year(YearReport y)
        {
            return new Col
            {
                Name = y.Year.ToString(), Revenue = y.Revenue, Cogs = y.Cogs, Payroll = y.Payroll, Research = y.Research, Marketing = y.Marketing, Other = y.Other,
                OtherTip = "House, lab, tools, interest, returns and storage.", Tip = y.Year + ". Money at the end: " + Game.Money(y.CashEnd) + ".",
            };
        }

        private Product BestPhone()
        {
            Product best = null;
            foreach (var p in G.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && (best == null || p.Revenue > best.Revenue)) best = p;
            return best;
        }

        /// <summary>The piggy's own sheet: money, the lowest allowed, weekly costs, a year's sales and what the company is worth.</summary>
        private void OpenPurse()
        {
            if (G == null) return;
            var body = new VisualElement();
            Label v;
            body.Add(DeskUi.PicLine("icons/cash", "Money now", out v, () => "Below zero the bank takes 18% a year."));
            v.text = Game.Money(G.S.Cash);
            body.Add(DeskUi.PicLine("research/overdraft", "Lowest allowed", out v, () => "The larger of " + Game.Money(Defs.OverdraftFloorMin) + " and 12 weeks of costs. Below it all spending stops, and after 8 weeks the company closes."));
            v.text = Game.Money(G.OverdraftFloor);
            body.Add(DeskUi.PicLine("icons/calendar", "Costs each week", out v, () => "The average of the last 12 weeks: pay, house, ads, storage and interest. Pay alone is " + Game.Money(G.WeeklyPayroll()) + "."));
            v.text = Game.Money(G.S.ExpenseAvg);
            body.Add(DeskUi.PicLine("icons/stat_sales", "Sales in 52 weeks", out v, () => "It decides which loans you can get."));
            v.text = Game.Money(G.TrailingRevenue());
            double loans = 0, stock = 0, house = 0;
            foreach (var l in G.S.Loans) loans += l.Principal;
            foreach (var p in G.S.Products) if (p.Owner < 0 && p.Stock > 0) stock += p.Stock * p.UnitCost;
            for (int i = 1; i < G.S.Facility; i++) house += 0.5 * Defs.Facilities[i].Cost;
            body.Add(DeskUi.PicLine("icons/trophy_value", "Company worth", out v, () => "Money " + Game.Money(G.S.Cash) + " − loans " + Game.Money(loans) + " + boxes at cost " + Game.Money(stock) + " + half the price of your houses " + Game.Money(house) + "."));
            v.text = Game.Money(G.NetWorth());
            if (G.Year <= Game.ChapterEnds[Game.ChapterEnds.Length - 1])
            {
                double goal = Defs.Chapters[G.Chapter - 1].NetWorthGoal;
                var bar = new Kit.PicProgress("icons/star", G.NetWorth() >= goal ? Theme.Lime : Theme.Amber, "goal " + ResearchModel.CompactMoney(goal));
                bar.Set((float)Math.Max(0, G.NetWorth() / goal));
                bar.style.marginTop = 6;
                body.Add(bar);
            }
            Shell.OpenSheet("Piggy bank", body, 560);
        }

        // ---------------------------------------------------------------- the money ahead

        private VisualElement BuildAhead()
        {
            var t = Theme.T;
            var card = Kit.Card();
            card.name = "finance-ahead";
            var well = Kit.Well(8);
            well.style.flexGrow = 1;
            well.style.minHeight = _page ? (Layout.Wide ? 280 : 210) : _short ? 110 : 130;
            _chart = new CashChart();
            _chart.style.flexGrow = 1;
            well.Add(_chart);
            _hi = Kit.Dim("", Theme.FsTiny);
            _hi.style.position = Position.Absolute;
            _hi.style.left = 10; _hi.style.top = 4;
            _hi.pickingMode = PickingMode.Ignore;
            well.Add(_hi);
            Kit.Tip(well, () => G == null ? "" : "Your money week by week, and the next 12 weeks if nothing changes. " + ForecastTip());
            card.Add(well);
            _range = Kit.Tabs(new[] { "2 years", "All" }, _allTime ? 1 : 0, i => { _allTime = i == 1; RefreshAhead(); _chart.Animate(); });
            _range.name = "money-range";
            NameTabs(_range, "money-range-");
            _range.style.position = Position.Absolute;
            _range.style.right = Theme.T.CardPad; _range.style.top = Theme.T.CardPad;
            card.Add(_range);   // not into the well: its tip would open with every tap

            _aheadLine = Row();
            _aheadLine.style.marginTop = t.GapS + 2;
            _aheadLine.style.justifyContent = Justify.SpaceBetween;
            _aheadLine.style.flexShrink = 0;
            _now = Point("icons/cash", "now", Theme.Text);
            _ahead = Point("icons/stat_time", "in 12 weeks", Theme.Amber);
            _floor = Point("research/overdraft", "lowest allowed", Theme.Red);
            card.Add(_aheadLine);
            return card;
        }

        /// <summary>A figure under the chart in the colour of its line.</summary>
        private Label Point(string key, string words, Color c)
        {
            var e = Row();
            var bar = new VisualElement();
            bar.style.width = 5; bar.style.height = 34;
            Kit.Radius(bar, 2);
            bar.style.backgroundColor = c;
            e.Add(bar);
            var p = Kit.Pic(key, _narrow ? 28 : 36);
            p.style.marginLeft = 5;
            e.Add(p);
            var col = new VisualElement();
            col.style.marginLeft = 5;
            var v = Kit.Display("", Theme.Fs, Theme.Text, true);
            v.style.whiteSpace = WhiteSpace.NoWrap;
            col.Add(v);
            col.Add(Kit.Dim(words, Theme.FsTiny));
            e.Add(col);
            e.style.minHeight = Theme.T.MinTarget;
            _aheadLine.Add(e);
            return v;
        }

        private string ForecastTip()
        {
            var f = CashForecast.Run(G);
            return "It takes sales of " + Game.Money(f.Revenue) + " a week (the 8-week average), pay " + Game.Money(f.Payroll) + ", house " + Game.Money(f.Upkeep) + ", ads " + Game.Money(f.Marketing) + (f.Loans > 0 ? ", loans " + Game.Money(f.Loans) : "")
                + (f.Batches > 0 ? ", and " + Game.Money(f.Batches) + " for boxes on the way" : "") + ". New orders and research are not in it.";
        }

        private void RefreshAhead()
        {
            var hist = G.S.CashHistory;
            var vals = new List<float>();
            _range.style.display = hist.Count > 120 ? DisplayStyle.Flex : DisplayStyle.None;
            bool all = _allTime && hist.Count > 120;
            int step = all ? Mathf.CeilToInt(hist.Count / 150f) : 1;   // a long story in at most 150 points, today always the last one
            int first = all ? (hist.Count - 1) % step : Math.Max(0, hist.Count - 104);
            for (int i = first; i < hist.Count; i += step) vals.Add((float)hist[i]);
            if (vals.Count == 0) vals.Add((float)G.S.Cash);
            if (vals.Count == 1) vals.Insert(0, vals[0]);
            var f = CashForecast.Run(G);
            _chart.Color = Theme.Company(G.S.CompanyColor);
            var next = new List<float>();
            for (int i = 0; i < f.Cash.Count; i += step) next.Add(f.Cash[i]);
            _chart.Set(vals, next, (float)G.OverdraftFloor);
            _hi.text = Game.Money(_chart.Hi);
            _now.text = Game.Money(G.S.Cash);
            _ahead.text = f.FloorWeek > 0 ? "Empty in " + f.FloorWeek + " wk" : Game.Money(f.Cash[f.Cash.Count - 1]);
            _floor.text = Game.Money(G.OverdraftFloor);
        }

        // ---------------------------------------------------------------- loans

        private static double Payment(LoanDef d)
        {
            int weeks = d.Years * 52;
            double r = d.Rate / 52;
            return d.Amount * r / (1 - Math.Pow(1 + r, -weeks));
        }

        private void BuildLoans()
        {
            _loans.Clear();
            var t = Theme.T;
            // money that is owed first
            for (int i = 0; i < G.S.Loans.Count; i++)
            {
                var l = G.S.Loans[i];
                var d = Defs.Loans[l.Def];
                var r = Kit.Card();
                r.style.flexDirection = FlexDirection.Row;
                r.style.alignItems = Align.Center;
                r.style.marginBottom = t.Gap;
                r.style.paddingTop = r.style.paddingBottom = 3;
                r.style.flexShrink = 0;
                var info = Row();
                info.style.flexGrow = 1; info.style.flexShrink = 1; info.style.minWidth = 0;
                info.style.minHeight = t.MinTarget;
                info.Add(Kit.Pic(ArtKeys.Loan(l.Def), 44));
                var bar = new Kit.PicProgress("icons/act_restock", Theme.Lime, Game.Money(l.Principal) + " left");
                bar.Picture.style.display = DisplayStyle.None;
                bar.style.flexGrow = 1;
                bar.Set((float)(1 - l.Principal / d.Amount));
                info.Add(bar);
                Kit.Tip(info, () => Game.Money(l.Payment) + " a week for " + l.WeeksLeft + " more weeks, until " + Game.DateString(G.S.Week + l.WeeksLeft) + ". This week's interest is about " + Game.Money(l.Principal * d.Rate / 52) + ".");
                r.Add(info);
                if (!_narrow) { var w = Kit.Chip("icons/stat_time", l.WeeksLeft + " wk"); w.style.marginLeft = 8; r.Add(w); }
                bool can = G.S.Cash >= l.Principal;
                var b = Kit.ActionButton("Pay back", null, () => { int at = G.S.Loans.IndexOf(l); if (at < 0) return; G.RepayLoan(at); Sfx.Coin(); Shell.Toast("Loan paid back!", Theme.Lime, "icons/state_ok"); Session.Changed(); });
                b.name = "payback-" + l.Def;
                b.SetEnabled(can);
                var wrap = DeskUi.Wrap(b, () => can ? "Pay the " + Game.Money(l.Principal) + " left now. It costs nothing extra and saves the interest." : "You need " + Game.Money(l.Principal) + ".");
                wrap.style.marginLeft = 8;
                r.Add(wrap);
                _loans.Add(r);
            }

            var row = Row();
            row.style.alignItems = Align.Stretch;
            row.style.flexGrow = 1;
            row.style.flexShrink = 0;
            double year = G.TrailingRevenue();
            for (int i = 0; i < Defs.Loans.Length; i++)
            {
                var d = Defs.Loans[i];
                int idx = i;
                bool held = false;
                foreach (var l in G.S.Loans) if (l.Def == i) held = true;
                bool open = year >= d.MinRevenue;
                double pay = Payment(d);
                var c = new Kit.PicCard(ArtKeys.Loan(i), Game.Money(d.Amount), null, null, false, _page ? -1 : _short ? 64 : 104);
                if (!_page) c.style.justifyContent = Justify.Center;
                c.name = "loan-" + i;
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.marginLeft = i == 0 ? 0 : t.Gap;
                c.Title.style.fontSize = Theme.T.FsBig;
                c.Body.pickingMode = PickingMode.Position;
                var chips = Kit.Chip("icons/cash", "−" + Game.Money(pay) + " / wk", Theme.Warn);
                chips.style.marginTop = 2;
                c.Body.Add(chips);
                Kit.Tip(c, () => (d.Rate * 100).ToString("0") + "% a year for " + d.Years + " years: " + Game.Money(pay) + " a week, " + Game.Money(pay * d.Years * 52 - d.Amount) + " of interest in all." + (open ? "" : " The bank wants to see " + Game.Money(d.MinRevenue) + " of sales in 52 weeks; you have " + Game.Money(year) + "."));
                if (!open)
                {
                    c.SetLock("icons/stat_sales", Game.Money(year) + " / " + Game.Money(d.MinRevenue));
                    row.Add(c);
                    continue;
                }
                if (held) c.SetTick(true);
                else
                {
                    var b = Kit.ActionButton("Borrow", null, () => ConfirmLoan(idx));
                    b.name = "borrow-" + i;
                    b.style.marginTop = 6;
                    if (!_narrow) b.style.minWidth = 116;
                    c.Body.Add(b);
                }
                row.Add(c);
            }
            _loans.Add(row);
        }

        private void ConfirmLoan(int def)
        {
            var d = Defs.Loans[def];
            double pay = Payment(d);
            int weeks = d.Years * 52;
            Shell.Alert("Borrow " + Game.Money(d.Amount) + "?",
                "You pay back " + Game.Money(pay) + " a week for " + d.Years + " years: " + Game.Money(pay * weeks - d.Amount) + " more than you borrow. You can pay it all back early for free.",
                "Borrow", () =>
                {
                    string err;
                    if (!G.TakeLoan(def, out err)) { Sfx.Error(); Shell.Toast(Words.Short(err), Theme.Red, "icons/state_warn"); return; }
                    Session.Changed();
                    Reward.Fly("icons/cash", _loans, Shell.CashTarget, 8);
                    Shell.Toast("Borrowed " + Game.Money(d.Amount), Theme.Lime, ArtKeys.Loan(def));
                }, "Not now");
        }

        // ---------------------------------------------------------------- what each phone earned

        private const int FirstPhones = 10;

        private void BuildPhones()
        {
            var t = Theme.T;
            var list = new List<Product>();
            foreach (var p in G.S.Products) if (p.Owner < 0 && (p.Revenue > 0 || G.OnSale(p))) list.Add(p);
            list.Sort((a, b) => b.Revenue != a.Revenue ? b.Revenue.CompareTo(a.Revenue) : a.Id.CompareTo(b.Id));
            int total = list.Count;
            double max = total > 0 ? Math.Max(1, list[0].Revenue) : 1;
            if (!_allPhones && total > FirstPhones + 2) list.RemoveRange(FirstPhones, total - FirstPhones);   // the best ones; the rest is one tap away
            string sig = G.S.RunId + G.S.Seed + "|" + (total > list.Count) + "|";
            foreach (var p in list) sig += p.Id + ",";
            if (sig == _phoneSig)
            {
                foreach (var p in list)
                {
                    PhoneRow r;
                    if (!_phoneRows.TryGetValue(p.Id, out r)) continue;
                    r.Bar.Set((float)(p.Revenue / max), Game.Money(p.Revenue));
                    if (r.Sold != null) r.Sold.text = Game.Units(p.Units) + " sold";
                }
                var more = _phones.Q("money-phones-all")?.Q<Label>("label");
                if (more != null) more.text = "All " + total;
                return;
            }
            _phoneSig = sig;
            _phones.Clear();
            _phoneRows.Clear();
            if (list.Count == 0)
            {
                if (!_page) _phones.Add(Kit.Empty("scenes/empty_sales", "No sales yet", "Your phones", () => Shell.Show(ScreenId.Products)));
                return;
            }
            bool big = list.Count <= 2 && !_narrow && !_short;   // the first phones get large rows
            foreach (var x in list)
            {
                var p = x;
                var row = new PhoneRow();
                var c = Kit.Card();
                c.name = "money-phone-" + p.Id;
                c.AddToClassList("df-card--hover");
                c.style.flexDirection = FlexDirection.Row;
                c.style.alignItems = Align.Center;
                c.style.paddingTop = c.style.paddingBottom = 2;
                c.style.marginBottom = t.GapS + 2;
                c.style.minHeight = big ? 112 : 64;
                c.style.flexShrink = 0;
                c.Add(ProductThumb.Make(p.Design, big ? 72 : 40, big ? 100 : 58));
                var nm = new VisualElement();
                nm.Add(big ? Kit.Display(p.Name, Theme.FsBig, Theme.Text, true) : Kit.Strong(p.Name));
                if (big)
                {
                    var sold = Kit.Chip("icons/stat_sales", Game.Units(p.Units) + " sold", Theme.Lime);
                    sold.style.marginTop = 4;
                    sold.style.alignSelf = Align.FlexStart;
                    row.Sold = sold.Q<Label>("text");
                    nm.Add(sold);
                }
                else if (p.LaunchWeek >= 0) nm.Add(Kit.Dim(ResearchModel.Month(p.LaunchWeek), Theme.FsTiny));
                nm.style.width = _narrow ? 90 : big ? 140 : 120;
                nm.style.flexShrink = 0;
                nm.style.marginLeft = 10;
                c.Add(nm);
                row.Bar = new Kit.PicProgress("icons/cash", Theme.Company(G.S.CompanyColor), Game.Money(p.Revenue), 16);
                row.Bar.style.flexGrow = 1;
                row.Bar.style.flexShrink = 1;
                row.Bar.Set((float)(p.Revenue / max));
                c.Add(row.Bar);
                var go = new Icon(IconKind.Arrow, 20, Theme.TextDim);
                go.style.marginLeft = 8;
                c.Add(go);
                Kit.Click(c, () => { if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, p.Id); else Shell.Show(ScreenId.Products); });
                _phoneRows[p.Id] = row;
                _phones.Add(c);
            }
            if (total <= list.Count) return;
            var b = Kit.ActionButton("All " + total, "icons/nav_products", () => { _allPhones = true; _phoneSig = null; Refresh(); });
            b.name = "money-phones-all";
            b.style.alignSelf = Align.Center;
            _phones.Add(b);
        }

        // ---------------------------------------------------------------- the table

        private void OpenTable()
        {
            if (G == null) return;
            var body = new VisualElement();
            var top = Row();
            var tabs = Kit.Tabs(new[] { "13 weeks", "52 weeks", "Years" }, _tablePeriod, i => { _tablePeriod = i; _tableBack = 0; _tableSig = null; FillTable(); });
            NameTabs(tabs, "table-period-");
            top.Add(tabs);
            top.Add(Kit.Spacer());
            var why = Kit.Why(OpenWords);
            why.name = "pnl-why";
            top.Add(why);
            body.Add(top);
            _table = Kit.Well(8);
            _table.style.marginTop = Theme.T.Gap;
            body.Add(_table);
            _tableSig = null;
            _tableBack = 0;
            FillTable();
            _tableSheet = Shell.OpenSheet("In and out", body, 1000);
        }

        private static readonly string[] LineKeys = { "icons/stat_sales", "research/batch_medium", "icons/stat_profit", "icons/nav_company", "icons/nav_research", "icons/stat_reach", "icons/nav_home", "icons/nav_money" };
        private static readonly string[] LineNames = { "Sales", "Phones made", "Left from sales", "Team", "Research", "Ads", "House and more", "Profit" };
        private static readonly string[] LineWords =
        {
            "What your phones brought in after the shops' 25%, plus deals.",
            "What the sold phones cost to build. You pay 30% when you order boxes and 70% when they come; it shows here when they sell.",
            "Sales minus what those phones cost.",
            "You and everybody beside you, new people's first pay, and school.",
            "The cash a breakthrough costs when it starts. Points are not money.",
            "Weekly ads, launch shows, test groups and the Expo.",
            "House, lab, tools for new phones, interest, returns, storage and recalls.",
            "What is left. There is no tax.",
        };

        private const int YearColumns = 4;

        private void FillTable()
        {
            string sig = _tablePeriod + "|" + _tableBack + "|" + G.S.Week + "|" + G.S.Years.Count + "|" + Math.Round(G.S.Cash);
            if (sig == _tableSig) return;
            _tableSig = sig;
            _table.Clear();
            var cols = new List<Col>();
            if (_tablePeriod < 2)
            {
                int n;
                var c = Window(_tablePeriod == 0 ? 13 : 52, out n);
                cols.Add(c);
                if (n > 0)
                {
                    var w = c;
                    w.Name = "Each week";
                    w.Revenue /= n; w.Offers /= n; w.Cogs /= n; w.Payroll /= n; w.Research /= n; w.Marketing /= n; w.Other /= n; w.Invested /= n;
                    cols.Add(w);
                }
            }
            else
            {
                // four columns: this year is the last one until the player turns back
                int n = G.S.Years.Count + 1, end = Math.Max(Math.Min(n, YearColumns), n - _tableBack);
                for (int i = Math.Max(0, end - YearColumns); i < end; i++) cols.Add(i < G.S.Years.Count ? Year(G.S.Years[i]) : YearSoFar());
            }
            var basis = _tablePeriod == 2 ? cols[cols.Count - 1] : cols[0];
            var head = Line(null, "", 30);
            foreach (var c in cols) { var cc = c; var h = Cell(c.Name, Theme.TextDim); Kit.Tip(h, () => cc.Tip); head.Add(h); }
            head.Add(Cell("%", Theme.TextDim, 48));
            _table.Add(head);
            for (int i = 0; i < LineNames.Length; i++)
            {
                bool total = i == 2 || i == 7;
                var r = Line(LineKeys[i], LineNames[i], Layout.Compact ? 34 : 40);
                if (total) r.style.backgroundColor = new Color(1, 1, 1, 0.07f);
                foreach (var c in cols)
                {
                    double v = Value(c, i);
                    string s = Math.Abs(v) < 0.5 ? "0" : v < 0 ? "−" + Game.Money(-v) : Game.Money(v);
                    r.Add(Cell(s, total ? (v >= 0 ? Theme.Lime : Theme.Red) : Theme.Text));
                }
                r.Add(Cell(basis.Revenue > 0.5 ? Math.Round(Math.Abs(Value(basis, i)) / basis.Revenue * 100).ToString("0") + "%" : "", Theme.TextDim, 48));
                _table.Add(r);
            }
            double put = 0;
            foreach (var c in cols) put += c.Invested;
            if (put > 0.5)
            {
                // money, but nobody bought anything: under the profit, not in it
                var r = Line("research/loan_investor", "Investor", Layout.Compact ? 34 : 40);
                foreach (var c in cols) r.Add(Cell(c.Invested < 0.5 ? "0" : Game.Money(c.Invested), Theme.TextDim));
                r.Add(Cell("", Theme.TextDim, 48));
                _table.Add(r);
            }
            var note = Kit.Dim(_tablePeriod < 2 ? basis.Tip + " " + basis.OtherTip : basis.OtherTip, Theme.FsTiny);
            note.style.marginTop = 6;
            _table.Add(note);
            if (_tablePeriod == 2 && G.S.Years.Count + 1 > YearColumns)
            {
                var turn = Row();
                turn.style.marginTop = 6;
                int most = G.S.Years.Count + 1 - YearColumns;
                var older = Kit.ActionButton("Earlier", null, () => { _tableBack = Math.Min(most, _tableBack + YearColumns - 1); FillTable(); });
                older.name = "table-older";
                older.SetEnabled(_tableBack < most);
                turn.Add(older);
                var newer = Kit.ActionButton("Later", null, () => { _tableBack = Math.Max(0, _tableBack - YearColumns + 1); FillTable(); });
                newer.name = "table-newer";
                newer.style.marginLeft = 8;
                newer.SetEnabled(_tableBack > 0);
                turn.Add(newer);
                _table.Add(turn);
            }
            if (_tablePeriod == 2 && G.S.Years.Count > 0 && Flows.OpenYearEnd != null)
            {
                var b = Kit.ActionButton("Watch " + G.S.Years[G.S.Years.Count - 1].Year + " again", "icons/calendar", () => { CloseTable(); Flows.OpenYearEnd(Shell); });
                b.name = "table-year-again";
                b.style.alignSelf = Align.FlexStart;
                b.style.marginTop = 8;
                _table.Add(b);
            }
            if (SetPieces.Ending.Available(G))
            {
                var b = Kit.ActionButton("Last chapter", "icons/star", () => { CloseTable(); SetPieces.Ending.Open(Shell); });   // nothing may stay open under the last page: a new company can start from it
                b.name = "finance-ending";
                b.style.alignSelf = Align.FlexStart;
                b.style.marginTop = 8;
                _table.Add(b);
            }
        }

        private void CloseTable() { if (_tableSheet != null) Shell.CloseModal(_tableSheet); _tableSheet = null; _table = null; }

        private static double Value(Col c, int line)
        {
            switch (line)
            {
                case 0: return c.Revenue;
                case 1: return -c.Cogs;
                case 2: return c.Revenue - c.Cogs;
                case 3: return -c.Payroll;
                case 4: return -c.Research;
                case 5: return -c.Marketing;
                case 6: return -c.Other;
                default: return c.Profit;
            }
        }

        private VisualElement Line(string key, string words, float h)
        {
            var r = Row();
            r.style.height = h;
            r.style.paddingRight = 6;
            Kit.Radius(r, 8);
            var head = Row();
            head.style.width = _narrow ? 124 : Layout.Compact ? 156 : 200;
            head.style.flexShrink = 0;
            if (key != null) head.Add(Kit.Pic(key, 26));
            var l = Kit.Text(words, Theme.FsSmall);
            l.style.marginLeft = 6;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            head.Add(l);
            r.Add(head);
            return r;
        }

        private static Label Cell(string text, Color c, float width = 0)
        {
            var l = Kit.Display(text, Theme.FsSmall, c, true);
            if (width > 0) { l.style.width = width; l.style.flexShrink = 0; }
            else { l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; }
            l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        /// <summary>What each line of the table means.</summary>
        private void OpenWords()
        {
            var body = new VisualElement();
            for (int i = 0; i < LineNames.Length; i++)
            {
                var r = Row();
                r.style.minHeight = 50;
                r.Add(Kit.Pic(LineKeys[i], 40));
                var col = new VisualElement();
                col.style.flexShrink = 1;
                col.style.marginLeft = 12;
                col.Add(Kit.Strong(LineNames[i]));
                col.Add(Kit.Dim(LineWords[i]));
                r.Add(col);
                body.Add(r);
            }
            body.Add(Kit.Dim("The last column is each line as a part of sales. The 13 and 52 week views fill up while you play."));
            Shell.OpenSheet("What it means", body, 620);
        }

        // ---------------------------------------------------------------- the rescue

        private void OpenRescue()
        {
            var body = Kit.Card();
            VisualElement sheet = null;
            BuildRescue(body, () => Shell.CloseModal(sheet));
            sheet = Shell.OpenSheet("Out of money", body, 640);
        }

        /// <summary>Below the lowest allowed: the weeks left, and three ways out (borrow, an investor, sell the house).</summary>
        private void BuildRescue(VisualElement host, Action close)
        {
            host.Clear();
            if (!G.BelowFloor) return;
            var t = Theme.T;
            int start = G.S.InsolvencyStart >= 0 ? G.S.InsolvencyStart : G.S.Week;
            int left = G.WeeksToBankruptcy < 0 ? Defs.InsolvencyWeeks : G.WeeksToBankruptcy;
            var top = Row();
            top.Add(Kit.Pic("research/overdraft", Layout.Compact ? 72 : 96));
            var col = new VisualElement();
            col.style.marginLeft = t.Gap; col.style.flexShrink = 1; col.style.flexGrow = 1;
            col.Add(Kit.Display(left + (left == 1 ? " week left" : " weeks left"), Theme.FsBig, Theme.Text, true));
            var well = Kit.Well(4);
            well.style.alignSelf = Align.FlexStart;
            well.Add(Kit.PicRow("icons/wait", left, Defs.InsolvencyWeeks, _narrow ? 18 : 24));
            col.Add(well);
            top.Add(col);
            var need = Kit.Chip("icons/cash", "+" + Game.Money(G.OverdraftFloor - G.S.Cash), Theme.Red);
            need.style.marginLeft = 8;
            top.Add(need);
            Kit.Tip(top, () => "You are " + Game.Money(G.OverdraftFloor - G.S.Cash) + " below the lowest allowed. Get back above " + Game.Money(G.OverdraftFloor) + " by " + Game.DateString(start + Defs.InsolvencyWeeks) + " or the company closes. Until then you cannot order, invent, hire or move.");
            host.Add(top);

            var row = Row();
            row.style.alignItems = Align.Stretch;
            row.style.marginTop = t.Gap;
            bool small = true;
            foreach (var l in G.S.Loans) if (l.Def == 0) small = false;
            bool investor = false;
            foreach (var o in G.S.Offers) if (o.Type == (int)OfferType.BridgeInvestor && !o.Accepted) investor = true;
            bool house = G.S.Facility > 1;
            Way(row, "research/loan_small", "Borrow", small ? "+" + Game.Money(Defs.Loans[0].Amount) : "Taken", small, small, () => { close?.Invoke(); ConfirmLoan(0); }, "The small loan is open to everyone, once.");
            Way(row, "research/loan_investor", "Investor", investor ? "Waiting" : "Nobody now", investor, investor && !small, () => { close?.Invoke(); Shell.Show(ScreenId.Offers); }, "An investor gives money now for a part of the company. The call comes in on the Deals screen.");
            Way(row, ArtKeys.Facility(G.S.Facility), "Sell house", house ? "+" + Game.Money(G.FacilitySaleValue()) : "Only a garage", house, false, () => { close?.Invoke(); ConfirmSell(); }, house ? "Half of what you paid. You move back to the " + Defs.Facilities[G.S.Facility - 2].Name + "." : "The garage is all you have.");
            host.Add(row);
        }

        private static void Way(VisualElement row, string key, string words, string figure, bool open, bool amber, Action go, string tip)
        {
            var c = new Kit.PicCard(key, null, null, null, false, Layout.Compact ? 56 : 80);
            c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
            c.style.backgroundColor = Theme.W.CardLight;
            c.style.marginLeft = row.childCount == 0 ? 0 : Theme.T.Gap;
            c.Body.pickingMode = PickingMode.Position;
            c.Body.Add(Kit.Chip("icons/cash", figure, open ? Theme.Lime : Theme.TextDim));
            var b = Kit.ActionButton(words, null, go, amber ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
            b.name = "rescue-" + words.Split(' ')[0].ToLowerInvariant();
            b.style.marginTop = 6;
            b.SetEnabled(open);
            c.Body.Add(b);
            if (!open) c.Pic.style.opacity = 0.45f;
            Kit.Tip(c, () => tip);
            row.Add(c);
        }

        private void ConfirmSell()
        {
            if (G.S.Facility <= 1) return;
            var back = Defs.Facilities[G.S.Facility - 2];
            Shell.Alert("Sell the " + G.Facility.Name + "?",
                "You get " + Game.Money(G.FacilitySaleValue()) + " now and move back to the " + back.Name + ": " + back.People + " desks beside yours and " + back.Projects + (back.Projects == 1 ? " breakthrough" : " breakthroughs") + " at once. Nobody has to leave.",
                "Sell", () =>
                {
                    if (!G.SellFacility()) return;
                    Sfx.Thump();
                    Shell.Toast("Back in the " + G.Facility.Name, Theme.Warn, ArtKeys.Facility(G.S.Facility));
                    Session.Changed();
                }, "Keep it", true);
        }
    }
}
