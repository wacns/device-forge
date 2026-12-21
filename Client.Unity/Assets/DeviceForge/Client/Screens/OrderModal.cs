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
    /// ORDER (GAME_DESIGN §9, §12.3 steps 5 and 9): the batch bet. Batch size and rush, the cost with
    /// its 30% deposit and 70% on delivery, lead time and arrival date, and a 26-week forecast fan
    /// (10/50/90%) against the stock line and the break-even line.
    /// Entry point: Flows.OpenOrder(shell, productId).
    /// </summary>
    public static class OrderModal
    {
        public const int MinUnits = 2000, MaxUnits = 60000;
        private const int Weeks = 26;
        private const double Z90 = 1.2816;

        [AppInit(10)]
        private static void Install(Shell shell)
        {
            Flows.OpenOrder = Open;
        }

        public static void Open(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g?.ProductById(productId);
            if (p == null || p.Owner >= 0) return;
            if (p.Stage == (int)ProductStage.Clearance || p.Stage == (int)ProductStage.Discontinued)
            {
                shell.Toast("The " + p.Name + " is being retired: no more batches.", Theme.Warn, IconKind.Warn);
                return;
            }
            new OrderView(shell, g, p).Show();
        }

        private sealed class OrderView
        {
            private readonly Shell _shell;
            private readonly Game _g;
            private readonly Product _p;
            private readonly BenchResult _bench;
            private VisualElement _card;
            private int _units;
            private bool _rush;
            private int _fanOffset = -1;
            private double[] _w10, _w50, _w90;

            private Label _unitsLabel, _total, _perUnit, _deposit, _delivery, _lead, _arrival, _cashAfter, _verdict, _sellThrough, _breakEvenLine, _lowCase;
            private ProductFanChart _fan;
            private Button _order;
            private Label _blocked;

            public OrderView(Shell shell, Game g, Product p)
            {
                _shell = shell; _g = g; _p = p;
                _bench = g.Evaluate(p.Design);
            }

            private bool Selling { get { return _g.OnSale(_p) && _p.LaunchWeek >= 0; } }
            private double UnitCost { get { return _bench.UnitCost; } }

            private bool _sheet, _cf;
            private Kit.Stepper _stepper;
            private Slider _slider;
            private const string GuideText = "Too many is worse than too few. Unsold units cost 0.5% of their value every week and lose appeal as rivals launch; a short batch only means reordering sooner. Order what the median case sells before a restock could land, and no more than the 90% case can clear.";

            /// <summary>
            /// Wide: today's 1240 card. Compact and Regular: a full-screen sheet with the commit in the header
            /// ("Order 5.0k · $102k"); controls 300 (Compact) / 420 beside the fan chart (LAYOUT §4.5, §4.11).
            /// </summary>
            public void Show()
            {
                _sheet = _shell.IsSheet(1240);
                _cf = ProductsUi.TabbedSheet(_shell, 1240);
                var root = Kit.Col(_sheet ? 16 : 18);
                string title = Selling ? "Restock the " + _p.Name : "Order a batch of the " + _p.Name;
                const string sub = "Contract maker: 4 weeks, plus 1 week for every 10k over its 15k-a-week capacity. You pay 30% now and 70% when the batch lands.";

                if (!_sheet)
                {
                    var head = Kit.Row(14);
                    head.Add(ProductThumb.Make(_p.Design, 44, 60));
                    var ht = Kit.Col(2);
                    ht.Add(Kit.Title(title));
                    ht.Add(Kit.Dim(sub));
                    ht.style.flexShrink = 1;
                    head.Add(ht);
                    root.Add(head);
                }
                else if (!_cf) root.Add(Kit.Dim(sub));

                _blocked = Kit.Text("", Theme.FsSmall, Theme.Red);
                if (_sheet) root.Add(_blocked);   // top of the sheet: visible without scrolling
                var body = Kit.Row(_sheet ? 24 : 28, Align.FlexStart);
                body.Add(Controls());
                body.Add(Forecast());
                root.Add(body);

                if (!_cf)
                {
                    var guide = Kit.Row(12);
                    guide.style.backgroundColor = Theme.Raised;
                    Kit.Radius(guide, 10); Kit.Pad(guide, 12);
                    guide.Add(new Icon(IconKind.Warn, 20, Theme.Amber));
                    var gt = Kit.Text(GuideText, Theme.FsSmall, Theme.TextDim);
                    gt.style.flexShrink = 1;
                    guide.Add(gt);
                    root.Add(guide);
                }

                _units = DefaultUnits();
                if (!_sheet)
                {
                    var foot = Kit.Row(12);
                    foot.Add(_blocked);
                    foot.Add(Kit.Spacer());
                    foot.Add(Kit.Button("Cancel", () => _shell.CloseModal(_card), Kit.BtnKind.Ghost));
                    _order = Kit.Button("Order", Commit, Kit.BtnKind.Primary);
                    _order.style.minWidth = 260;
                    foot.Add(_order);
                    root.Add(foot);
                    _card = _shell.OpenModal(root, 1240);
                }
                else
                {
                    _card = _shell.OpenSheet(Selling ? "Restock · " + _p.Name : "Order a batch · " + _p.Name, root, 1240, true,
                        new SheetAction("Cancel", () => _shell.CloseModal(_card), Kit.BtnKind.Ghost),
                        new SheetAction("Order", Commit, Kit.BtnKind.Primary));
                    _order = ProductsUi.SheetButton(_card, "Order");
                    if (_order != null) { _order.style.maxWidth = StyleKeyword.None; _order.style.flexShrink = 0; }
                }
                Update(true);
            }

            private void SetUnits(int u, bool fromSlider)
            {
                u = Math.Max(MinUnits, Math.Min(MaxUnits, u));
                if (u == _units) return;
                _units = u;
                Sfx.Tick(0.8f + 0.4f * (u - MinUnits) / (float)(MaxUnits - MinUnits));
                if (fromSlider) _stepper?.SetValueWithoutNotify(u);
                else _slider?.SetValueWithoutNotify(u);
                Update(false);
            }

            // ---------------------------------------------------------------- left: size, rush, money

            private VisualElement Controls()
            {
                var c = Kit.Col(_cf ? 8 : 14);
                c.style.width = _cf ? 300 : 420; c.style.flexShrink = 0;

                var sizeRow = Kit.Row(8);
                sizeRow.Add(Kit.Caps("Batch size"));
                c.Add(sizeRow);
                var big = Kit.Row(10, Align.FlexEnd);
                _unitsLabel = Kit.Display("", Theme.FsHuge, Theme.Amber, true);
                big.Add(_unitsLabel);
                big.Add(Kit.Dim("units", Theme.Fs));
                if (!_cf) c.Add(big);   // phone: the stepper right below shows the same number, and the costs must fit the screen
                if (!Layout.Wide)
                {
                    // touch: a stepper (1k, big step 5k; tap the value to type it) above the coarse slider (LAYOUT §5.5)
                    _stepper = new Kit.Stepper(DefaultUnits(), MinUnits, MaxUnits, 1000, v => Game.Units(v), v => SetUnits((int)v, false), 5000, _cf ? 56 : 72);
                    _stepper.style.alignSelf = Align.FlexStart;
                    c.Add(_stepper);
                }
                _slider = Kit.Slider(MinUnits, MaxUnits, DefaultUnits(), v => SetUnits((int)(Math.Round(v / 1000.0) * 1000), true));
                c.Add(_slider);
                var scale = Kit.Row(0);
                scale.Add(Kit.Dim("2k", Theme.FsTiny)); scale.Add(Kit.Spacer()); scale.Add(Kit.Dim("15k a week capacity", Theme.FsTiny)); scale.Add(Kit.Spacer()); scale.Add(Kit.Dim("60k", Theme.FsTiny));
                if (!_cf) c.Add(scale);

                c.Add(ProductsUi.Toggle(_cf ? "Rush (+15%, half lead time)" : "Rush: +15% cost, half the lead time", false, v => { _rush = v; Update(false); },
                    () => "Rush production costs 15% more on the whole batch and halves the lead time (rounded up). Worth it when the shelf is about to go empty."));

                var money = Kit.Col(_cf ? 6 : 8);
                money.style.backgroundColor = Theme.Raised;
                Kit.Radius(money, 10); Kit.Pad(money, _cf ? 10 : 14);
                _total = Line(money, "Batch cost", () => "Units × unit cost × volume factor max(0.80, (units ÷ 10k)^−0.06)" + (_rush ? " × 1.15 rush" : "") + ". Bigger batches are cheaper per unit, down to 80%.", true);
                _perUnit = Line(money, "Per unit", () => "Unit cost today " + Game.Money(UnitCost) + " (parts, assembly and the contract maker's 12%), after the volume factor" + (_rush ? " and the rush premium" : "") + ".");
                money.Add(Kit.Divider());
                _deposit = Line(money, "Deposit now (30%)", () => "Paid today. Cash after: shown below. Lost if you cancel by clearing the product out.", true);
                _delivery = Line(money, "On delivery (70%)", () => "Paid automatically the week the batch lands.");
                _cashAfter = Line(money, "Cash after deposit", () => "Cash now " + Game.Money(_g.S.Cash) + ". Spending stops at the overdraft floor (" + Game.Money(_g.OverdraftFloor) + ").");
                c.Add(money);

                var time = Kit.Row(24);
                _lead = ProductsUi.Num("", Theme.FsBig);
                Func<string> leadTip = () => "4 weeks + 1 per 10k units over 15k" + (_g.LeadIn(1) != null ? ", −1 week from your Ops Lead" : "") + (_rush ? ", halved by rush" : "") + ".";
                time.Add(ProductsUi.KV("Lead time", _lead, leadTip));
                _arrival = ProductsUi.Num("", Theme.FsBig);
                time.Add(ProductsUi.KV("Arrives", _arrival, () => _p.Stage == (int)ProductStage.Prototyping
                    ? "A batch ordered during prototyping lands when the prototype is done (" + Game.DateString(_p.ReadyWeek) + ") at the earliest."
                    : "Order week + lead time."));
                if (!_cf) c.Add(time);
                else
                {
                    // phone: the lead time sits above the stepper (it was below the fold); the money block has the date
                    _lead = Kit.Strong("", Theme.FsSmall);
                    sizeRow.Add(Kit.Spacer());
                    sizeRow.Add(_lead);
                    Kit.Tip(sizeRow, leadTip);
                }
                return c;
            }

            private static Label Line(VisualElement host, string label, Func<string> tip, bool strong = false)
            {
                var r = Kit.Row(8);
                r.Add(Kit.Text(label, Theme.FsSmall, Theme.TextDim));
                r.Add(Kit.Spacer());
                var v = ProductsUi.Num("", strong ? Theme.Fs : Theme.FsSmall, Theme.Text);
                r.Add(v);
                Kit.Tip(r, tip);
                host.Add(r);
                return v;
            }

            // ---------------------------------------------------------------- right: the fan

            private VisualElement Forecast()
            {
                var c = Kit.Col(10);
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.minWidth = 0;
                var h = Kit.Row(10);
                h.style.flexWrap = Wrap.Wrap;
                h.Add(Kit.Caps(_cf ? "Units sold, next 26 weeks" : "Units sold over the next 26 weeks"));
                h.Add(Kit.Spacer());
                h.Add(Legend(Theme.Teal, _cf ? "likely range" : "median and 10–90% range"));
                h.Add(Legend(Theme.Amber, "your stock"));
                h.Add(Legend(Theme.Red, "break-even"));
                c.Add(h);
                _fan = new ProductFanChart();
                _fan.style.marginLeft = 0; _fan.style.marginBottom = 20;
                if (_cf) _fan.style.height = Mathf.Clamp(Layout.Safe.height - 215, 130, 240);
                else if (_sheet) _fan.style.height = Mathf.Clamp(Layout.Safe.height - 465, 300, 600);   // fill the sheet
                Kit.Tip(_fan, FanTip);
                // the top unit label is drawn above the plot: pad it off the (wrapping) legend. A wrapper, because
                // Kit.Col's gap rewrites its children's top margins
                var fanBox = new VisualElement();
                fanBox.style.paddingTop = Theme.T.FsTiny + 6;
                fanBox.Add(_fan);
                c.Add(fanBox);
                var reads = Kit.Col(4);
                _sellThrough = Kit.Strong("", Theme.Fs);
                _breakEvenLine = Kit.Text("", Theme.FsSmall, Theme.TextDim);
                _lowCase = Kit.Text("", Theme.FsSmall, Theme.TextDim);
                _verdict = Kit.Strong("", Theme.FsSmall, Theme.Warn);
                reads.Add(_sellThrough); reads.Add(_breakEvenLine); reads.Add(_lowCase); reads.Add(_verdict);
                if (_cf)
                {
                    // the "too many / too few" guidance moves into a tip
                    VisualElement why = null;
                    why = Kit.LinkButton("Why this size?", () => Kit.OpenTip(why), Theme.Amber);
                    why.style.alignSelf = Align.FlexStart;
                    Kit.Tip(why, () => GuideText);
                    reads.Add(why);
                }
                c.Add(reads);
                return c;
            }

            private static VisualElement Legend(Color c, string t)
            {
                var r = Kit.Row(6);
                var sw = new VisualElement();
                sw.style.width = 14; sw.style.height = 3; sw.style.backgroundColor = c;
                r.Add(sw);
                r.Add(Kit.Dim(t, Theme.FsTiny));
                return r;
            }

            private string FanTip()
            {
                if (Selling) return "Cumulative units the share model expects from today, using the " + _p.Name + "'s awareness, shelf appeal and age, the season and today's rivals. The band is shelf appeal ±0.4 for rival moves you cannot see yet. Sales past your stock line are lost.";
                var est = Estimate();
                return "Cumulative units from launch (shaded: before the batch lands), with launch awareness " + ProductsMath.Pct(LaunchAwareness(), "0") + ", the venue push and marketing, the season and today's rivals. The 10% and 90% curves use the focus group's range: rating " + ProductsMath.Percentile(est.Key, est.Value, -Z90).ToString("0.0") + " and " + ProductsMath.Percentile(est.Key, est.Value, Z90).ToString("0.0") + ".";
            }

            // ---------------------------------------------------------------- numbers

            private KeyValuePair<double, double> Estimate()
            {
                if (_p.LaunchCommitted && _p.Review == null) return new KeyValuePair<double, double>(_p.EstMid, Math.Max(0.3, _p.EstWidth));
                return ProductsMath.Estimate(_g, _p, _p.Price);
            }

            private double LaunchAwareness()
            {
                int band = (int)Market.BandOf(_p.Price, _g.Year);
                return Math.Max(_p.A, 0.5 * _g.S.Brand[band]);
            }

            private int Arrival(int units, bool rush)
            {
                int lead = _g.LeadTime(units, rush);
                return Math.Max(_p.Stage == (int)ProductStage.Prototyping ? _p.ReadyWeek : _g.S.Week + 1, _g.S.Week + lead);
            }

            /// <summary>Weeks from now until the product's first sale (0 when on sale).</summary>
            private int SalesStart(int arrival)
            {
                if (Selling) return 0;
                int first = arrival;
                foreach (var b in _p.Batches) first = Math.Min(first, b.ArrivalWeek);
                if (_p.Stock > 0) first = Math.Min(first, _g.S.Week);
                return Math.Max(0, Math.Max(first, _p.ReadyWeek) - _g.S.Week);
            }

            private void ComputeFan(int offset)
            {
                if (offset == _fanOffset && _w50 != null) return;
                _fanOffset = offset;
                int n = Math.Max(1, Weeks - offset);
                double[] lo, mid, hi;
                if (Selling)
                {
                    int age = _g.S.Week - _p.LaunchWeek;
                    double a = Math.Max(0.0001, _p.A);
                    lo = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a, _p.Reff - 0.4, _p.Venue, _p.Marketing, age, _g.S.Week, n);
                    mid = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a, _p.Reff, _p.Venue, _p.Marketing, age, _g.S.Week, n);
                    hi = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a, _p.Reff + 0.4, _p.Venue, _p.Marketing, age, _g.S.Week, n);
                }
                else
                {
                    var est = Estimate();
                    int band = (int)Market.BandOf(_p.Price, _g.Year);
                    double a0 = LaunchAwareness();
                    int venue = _p.LaunchCommitted ? _p.Venue : 1;
                    double mkt = _p.LaunchCommitted ? _p.Marketing : 0;
                    int start = _g.S.Week + offset;
                    lo = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a0, ProductsMath.ShelfFromRating(_g, ProductsMath.Percentile(est.Key, est.Value, -Z90), band), venue, mkt, 0, start, n);
                    mid = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a0, ProductsMath.ShelfFromRating(_g, est.Key, band), venue, mkt, 0, start, n);
                    hi = ProductsMath.Weekly(_g, _p.Design, _bench, _p.Price, a0, ProductsMath.ShelfFromRating(_g, ProductsMath.Percentile(est.Key, est.Value, Z90), band), venue, mkt, 0, start, n);
                }
                _w10 = Pad(lo, offset); _w50 = Pad(mid, offset); _w90 = Pad(hi, offset);
            }

            private static double[] Pad(double[] w, int offset)
            {
                var r = new double[Weeks];
                for (int i = 0; i < Weeks; i++) r[i] = i >= offset && i - offset < w.Length ? w[i - offset] : 0;
                return ProductsMath.Cumulative(r);
            }

            private int DefaultUnits()
            {
                int arrival = Arrival(10000, false);
                ComputeFan(SalesStart(arrival));
                // the median's sales over the 10 weeks after it lands, less what is already coming
                double before = Before();
                int off = Math.Min(Weeks - 1, _fanOffset);
                double sold10 = _w50[Math.Min(Weeks - 1, off + 9)] - (off > 0 ? _w50[off - 1] : 0);
                int u = (int)(Math.Round(Math.Max(0, sold10 - (Selling ? before : 0)) / 1000.0) * 1000);
                return Math.Max(MinUnits, Math.Min(MaxUnits, u <= 0 ? 10000 : u));
            }

            private double Before()
            {
                double s = Math.Max(0, _p.Stock - _p.BulkReserved);
                foreach (var b in _p.Batches) s += b.Units;
                return s;
            }

            private void Update(bool first)
            {
                double cost = _g.BatchCost(_units, UnitCost, _rush);
                double deposit = cost * Defs.DepositShare;
                int lead = _g.LeadTime(_units, _rush);
                int arrival = Arrival(_units, _rush);
                double scale = Math.Max(0.80, Math.Pow(_units / 10000.0, -0.06));

                _unitsLabel.text = Game.Units(_units);
                _total.text = Game.Money(cost);
                _perUnit.text = "$" + (cost / _units).ToString("0.00") + (scale < 0.999 ? "  (−" + ((1 - scale) * 100).ToString("0") + "% volume)" : scale > 1.001 ? "  (+" + ((scale - 1) * 100).ToString("0") + "% small run)" : "");
                _deposit.text = Game.Money(deposit);
                _delivery.text = Game.Money(cost - deposit) + " on " + Game.DateString(arrival);
                double after = _g.S.Cash - deposit;
                _cashAfter.text = Game.Money(after);
                _cashAfter.style.color = after < 0 ? Theme.Warn : Theme.Text;
                _lead.text = (_cf ? "Lands in " : "") + lead + (lead == 1 ? " week" : " weeks");
                _arrival.text = Game.DateString(arrival);

                int offset = SalesStart(arrival);
                ComputeFan(offset);
                double before = Before();
                double stock = before + _units;
                double price = _p.Price * (1 - Defs.ChannelCut);
                double breakEven = before + (price > 0 ? cost / price : 0);
                _fan.SetData(_w10, _w50, _w90, stock, breakEven, before, offset);
                if (first) _fan.Animate();

                int sellOut = Cross(_w50, stock), beWeek = Cross(_w50, breakEven), lowOut = Cross(_w10, stock);
                double left50 = Math.Max(0, stock - _w50[Weeks - 1]), left10 = Math.Max(0, stock - _w10[Weeks - 1]);
                _sellThrough.text = sellOut >= 0
                    ? "Median case: sold out in " + (sellOut + 1) + " weeks (" + Game.DateString(_g.S.Week + sellOut) + ")."
                    : "Median case: " + Game.Units(left50) + " units still unsold after 26 weeks.";
                _sellThrough.style.color = sellOut >= 0 ? Theme.Text : Theme.Warn;
                _breakEvenLine.text = price <= 0 ? "" : beWeek >= 0
                    ? "This batch pays for itself after " + Game.Units(cost / price) + " of its units sell: week " + (beWeek + 1) + " in the median case."
                    : "This batch needs " + Game.Units(cost / price) + " of its units sold to pay for itself; the median case does not get there in 26 weeks.";
                _breakEvenLine.style.color = beWeek >= 0 ? Theme.TextDim : Theme.Red;
                _lowCase.text = lowOut >= 0
                    ? "Even the weak (10%) case sells it all in " + (lowOut + 1) + " weeks."
                    : "Weak (10%) case: " + Game.Units(left10) + " unsold after 26 weeks, costing about " + Game.Money(left10 * UnitCost * Defs.HoldingPerWeek) + " a week to store.";

                // verdict
                int restockLands = _g.LeadTime(10000, false);
                string verdict = "";
                if (sellOut >= 0 && sellOut < offset + restockLands + 1 && Cross(_w90, stock) >= 0)
                    verdict = "Short: the median case sells out before a follow-up order could land. Order more, or plan a restock right away.";
                else if (left50 > 0 && left10 > _units * 0.5)
                    verdict = "Heavy: half of this batch could still be in the warehouse in six months if the launch is weak.";
                else if (sellOut >= 0) verdict = "";
                _verdict.text = verdict;
                _verdict.style.display = verdict.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;

                bool canSpend = _g.CanSpend(deposit);
                if (_order != null)
                {
                    _order.text = "Order " + Game.Units(_units) + " · " + Game.Money(deposit) + (_cf ? "" : " now");
                    _order.SetEnabled(canSpend);
                }
                _blocked.text = canSpend ? "" : "Not enough cash for the deposit: it would take you past the overdraft floor.";
            }

            private static int Cross(double[] cum, double level)
            {
                for (int i = 0; i < cum.Length; i++) if (cum[i] >= level) return i;
                return -1;
            }

            private void Commit()
            {
                string err;
                if (!_g.OrderBatch(_p.Id, _units, _rush, out err))
                {
                    Sfx.Error();
                    _blocked.text = err;
                    if (_sheet) _shell.Toast(err, Theme.Red, IconKind.Warn);   // the line sits below the fold on a phone
                    if (_order != null) Tween.Shake(_order);
                    return;
                }
                Sfx.Stamp();
                int arrival = _p.Batches.Count > 0 ? _p.Batches[_p.Batches.Count - 1].ArrivalWeek : Arrival(_units, _rush);
                _shell.CloseModal(_card);
                Session.Changed();
                string tail = !_p.LaunchCommitted && !Selling ? " Plan the launch so it goes on sale when it lands." : "";
                _shell.Toast("Ordered " + Game.Units(_units) + " " + _p.Name + ". Lands " + Game.DateString(arrival) + "." + tail, Theme.Amber, IconKind.Products,
                    () => Flows.OpenProduct?.Invoke(_shell, _p.Id));
            }
        }
    }
}
