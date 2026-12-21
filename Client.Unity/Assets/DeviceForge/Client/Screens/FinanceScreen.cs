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
    /// Finance (GAME_DESIGN §11.3, §13.2): a stat strip; the P&amp;L table (13 weeks, 52 weeks or by year)
    /// and revenue by product on the left; the cash chart with the overdraft floor and a 12-week
    /// forecast, the loan cards, and the insolvency clock with restructuring on the right.
    /// </summary>
    public sealed class FinanceScreen : Instrument
    {
        public override string Title { get { return "Finance"; } }

        private int _tab = 2;   // 0: 13 weeks, 1: 52 weeks, 2: by year
        private VisualElement _table, _products, _loans, _clock;
        private Label _cash, _floor, _burn, _rev52, _worth, _forecastLine, _chartHi, _chartLo, _tableNote;
        private CashChart _chart;
        private string _tableSig, _prodSig, _loanSig, _clockSig;
        private double _shownCash = double.NaN, _shownWorth = double.NaN;
        private bool _animateNext;

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Column;
            root.Add(BuildStrip());

            var main = Kit.Row(Theme.Gap, Align.Stretch);
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            main.style.marginTop = Theme.Gap;
            root.Add(main);

            // left: P&L and revenue by product (7 columns)
            var left = Kit.Scroll();
            left.style.flexGrow = 7; left.style.flexBasis = 0;
            main.Add(left);

            var pnl = Kit.Card(18);
            var ph = Kit.Row(12);
            ph.style.marginBottom = 12;
            ph.Add(Kit.Caps("Profit and loss"));
            ph.Add(Kit.Spacer());
            _tableNote = Kit.Dim("", Theme.FsTiny);
            ph.Add(_tableNote);
            ph.Add(Kit.Fixed(10));
            ph.Add(Kit.Tabs(new[] { "13 weeks", "52 weeks", "By year" }, _tab, i => { _tab = i; _tableSig = null; _animateNext = true; Refresh(); }));
            pnl.Add(ph);
            _table = Kit.Col(0);
            pnl.Add(_table);
            left.Add(pnl);

            var prod = Kit.Card(18);
            prod.style.marginTop = Theme.Gap;
            var prh = DeskUi.Header("Revenue by product", "Lifetime, after the retail cut");
            prod.Add(prh);
            _products = Kit.Col(8);
            prod.Add(_products);
            left.Add(prod);

            // right: cash, loans, clock (5 columns)
            var right = Kit.Scroll();
            right.style.flexGrow = 5; right.style.flexBasis = 0;
            main.Add(right);
            right.Add(BuildCash());

            var lc = Kit.Card(18);
            lc.style.marginTop = Theme.Gap;
            var lh = DeskUi.Header("Loans", "Early repayment is free");
            Kit.Tip(lh, () => "Loans pay out at once and are repaid in equal weekly instalments of interest and principal. Repaying early costs nothing extra.");
            lc.Add(lh);
            _loans = Kit.Col(10);
            lc.Add(_loans);
            right.Add(lc);

            _clock = Kit.Card(18);
            _clock.style.marginTop = Theme.Gap;
            right.Add(_clock);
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
            strip.style.alignItems = Align.Center;
            strip.style.flexShrink = 0;
            Action<VisualElement> add = e => { e.style.flexGrow = 1; e.style.flexBasis = 0; strip.Add(e); };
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
            head.Add(Cell("", 200, Theme.TextDim, false, true));
            foreach (var c in cols)
            {
                var col = c;
                var h = Cell(c.Name.ToUpperInvariant(), 0, Theme.TextDim, false, true);
                Kit.Tip(h, () => col.Tip);
                head.Add(h);
            }
            if (_tab == 2) head.Add(Cell("MARGIN", 110, Theme.TextDim, false, true));
            else head.Add(Cell("OF REVENUE", 110, Theme.TextDim, false, true));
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

        private VisualElement TableRow(bool header)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            r.style.height = header ? 30 : 38;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
            r.style.paddingLeft = r.style.paddingRight = 8;
            return r;
        }

        private static Label Cell(string text, float width, Color c, bool strong, bool caps = false)
        {
            var l = caps ? Kit.Caps(text, c) : Kit.Display(text, Theme.Fs, c, strong);
            if (width > 0) { l.style.width = width; l.style.flexShrink = 0; }
            else { l.style.flexGrow = 1; l.style.flexBasis = 0; l.style.unityTextAlign = TextAnchor.MiddleRight; }
            if (width > 0 && width < 150) l.style.unityTextAlign = TextAnchor.MiddleRight;
            return l;
        }

        private void AddLine(string name, List<Col> cols, Func<Col, double> f, Col basis, bool total, string tip, Color? color = null, List<Col> otherCols = null)
        {
            var r = TableRow(false);
            r.AddToClassList("df-row");
            if (total) r.style.backgroundColor = new Color(1, 1, 1, 0.025f);
            var nl = total ? Kit.Strong(name, Theme.Fs) : Kit.Text(name, Theme.Fs, Theme.TextDim);
            nl.style.width = 200; nl.style.flexShrink = 0;
            r.Add(nl);
            foreach (var c in cols)
            {
                double v = f(c);
                var col = color ?? (total ? (v >= 0 ? Theme.Lime : Theme.Red) : (v < 0 ? Theme.Text : Theme.Text));
                string s = v < 0 ? "−" + Game.Money(-v) : Game.Money(v);
                if (Math.Abs(v) < 0.5) { s = "—"; col = Theme.TextFaint; }
                var cell = Cell(s, 0, col, total);
                if (otherCols != null) { var cc = c; Kit.Tip(cell, () => cc.OtherTip); }
                r.Add(cell);
            }
            double bv = f(basis);
            string share = basis.Revenue > 0.5 ? (bv / basis.Revenue * 100).ToString("0") + "%" : "—";
            r.Add(Cell(share, 110, Theme.TextDim, false));
            string t = tip ?? (otherCols != null && otherCols.Count > 0 ? otherCols[otherCols.Count - 1].OtherTip : "");
            if (!string.IsNullOrEmpty(t)) Kit.Tip(nl, () => t);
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
                row.style.height = 34;
                var nm = Kit.Col(0);
                nm.style.width = 200;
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
                row.RegisterCallback<ClickEvent>(_ => { if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, prod.Id); });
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
            h.style.marginBottom = 10;
            h.Add(Kit.Caps("Cash"));
            h.Add(Kit.Spacer());
            _cashSwatch = Legend(Theme.Lime, "Cash", false);   // recoloured to the company colour with the series
            h.Add(_cashSwatch);
            h.Add(Legend(Theme.Amber, "12-week forecast", true));
            h.Add(Legend(Theme.Red, "Overdraft floor", true));
            card.Add(h);
            var box = new VisualElement();
            box.style.height = 260;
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
            _forecastLine.style.marginTop = 10;
            card.Add(_forecastLine);
            return card;
        }

        private VisualElement _cashSwatch;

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
                c.style.flexGrow = 1; c.style.flexBasis = 0;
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
                cl.Add(Kit.Strong(d.Name + " loan: " + Game.Money(l.Principal) + " left", Theme.FsSmall));
                cl.Add(Kit.Dim(Game.Money(l.Payment) + " a week · " + l.WeeksLeft + " weeks to go (to " + Game.DateString(G.S.Week + l.WeeksLeft) + ")", Theme.FsTiny));
                r.Add(cl);
                r.Add(Kit.Spacer());
                var total = new Kit.Bar(Theme.Teal, 6);
                total.style.width = 120;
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
            var col = Kit.Col(14);
            col.Add(Kit.Title("Borrow " + Game.Money(d.Amount) + "?"));
            var grid = Kit.Row(36);
            grid.Add(Kit.Stat("Rate", (d.Rate * 100).ToString("0") + "% a year"));
            grid.Add(Kit.Stat("Weekly payment", Game.Money(pay)));
            grid.Add(Kit.Stat("For", weeks + " weeks"));
            grid.Add(Kit.Stat("Interest in all", Game.Money(pay * weeks - d.Amount), Theme.Warn));
            col.Add(grid);
            col.Add(Kit.Dim("The cash arrives now. Payments start next week and run to " + Game.DateString(G.S.Week + weeks) + ". You can repay early at any time for free."));
            VisualElement card = null;
            var row = Kit.Row(10);
            row.Add(Kit.Button("Not now", () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("Borrow " + Game.Money(d.Amount), () =>
            {
                string err;
                Shell.CloseModal(card);
                if (G.TakeLoan(def, out err)) { Sfx.Coin(); Shell.Toast("Borrowed " + Game.Money(d.Amount) + " at " + (d.Rate * 100).ToString("0") + "%: " + Game.Money(pay) + " a week.", Theme.Lime, IconKind.Cash); Session.Changed(); }
                else { Sfx.Error(); Shell.Toast(err, Theme.Red, IconKind.Warn); }
            }, Kit.BtnKind.Primary));
            col.Add(row);
            card = Shell.OpenModal(col, 720);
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
            var col = Kit.Col(14);
            col.Add(Kit.Title("Sell the " + G.Facility.Name + "?"));
            col.Add(Kit.Text("You get " + Game.Money(G.FacilitySaleValue()) + " now and move back to the " + back.Name + ": room for " + back.StaffCap + " engineers and " + back.Bays + (back.Bays == 1 ? " research bay" : " research bays") + ". Projects in the closed bays stop."));
            VisualElement card = null;
            var row = Kit.Row(10);
            row.Add(Kit.Button("Keep it", () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Spacer());
            row.Add(Kit.Button("Sell", () =>
            {
                Shell.CloseModal(card);
                double v = G.FacilitySaleValue();
                if (G.SellFacility()) { Sfx.Thump(); Shell.Toast("Sold for " + Game.Money(v) + ". Back in the " + G.Facility.Name + ".", Theme.Warn, IconKind.Home); Session.Changed(); }
            }, Kit.BtnKind.Danger));
            col.Add(row);
            card = Shell.OpenModal(col, 720);
        }
    }
}
