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
    /// ORDER (GAME_DESIGN §9; docs/VISUAL.md §3.5): how many boxes to make. Three crates with how long each lasts, a stepper
    /// for exact numbers, a rush switch, a bar from safe to risky, and the 26-week forecast behind the chart button.
    /// In the lesson only the crates show. Entry point: Flows.OpenOrder(shell, productId).
    /// </summary>
    public static class OrderModal
    {
        public const int MinUnits = Defs.MinBatch;
        private const int Weeks = 26;
        private const double Z90 = 1.2816;
        private static float SheetWidth { get { return SellUi.CardW(960); } }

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
                shell.Toast(p.Name + " is leaving the shops", Theme.Warn, "icons/state_warn");
                return;
            }
            using (Theme.Use(World.Products)) new OrderView(shell, g, p).Show();
        }

        private sealed class OrderView
        {
            private readonly Shell _shell;
            private readonly Game _g;
            private readonly Product _p;
            private readonly BenchResult _bench;
            private VisualElement _card;
            private int _units, _step = 1000, _most = 60000;
            private bool _rush, _simple;
            private int _fanOffset = -1;
            private double[] _w10, _w50, _w90;

            private readonly int[] _sizes = new int[3];
            private readonly Kit.PicCard[] _crates = new Kit.PicCard[3];
            private readonly Label[] _crateWeeks = new Label[3];
            private Kit.Stepper _stepper;
            private RiskBar _risk;
            private VisualElement _verdict, _cratesPane, _chartPane;
            private Kit.StatPill _lead, _payNow, _payLater;
            private ProductFanChart _fan;
            private Button _order;

            public OrderView(Shell shell, Game g, Product p)
            {
                _shell = shell; _g = g; _p = p;
                _bench = g.Evaluate(p.Design);
            }

            private bool Selling { get { return _g.OnSale(_p) && _p.LaunchWeek >= 0; } }
            private double UnitCost { get { return _bench.UnitCost; } }

            public void Show()
            {
                _simple = Lesson.Active;
                if (_simple)
                {
                    var c = Lesson.Crates(_g, _p.Id);
                    for (int i = 0; i < 3; i++) _sizes[i] = c[i];
                }
                else
                {
                    int mid = DefaultUnits();
                    _sizes[0] = Snap(mid * 0.5); _sizes[1] = mid; _sizes[2] = Snap(mid * 1.5);
                    if (_sizes[0] >= mid) { _sizes[1] = Snap(_sizes[0] + _step); _sizes[2] = Snap(_sizes[1] + _step); }
                    if (_sizes[2] <= _sizes[1]) _sizes[2] = Snap(_sizes[1] + _step);
                    _units = _sizes[1];
                }
                if (_units <= 0) _units = _sizes[1];

                var root = new VisualElement();
                Fill(root);
                var go = new SheetAction("Order", Commit, Kit.BtnKind.Primary);
                _card = _shell.OpenSheet("How many?", root, SheetWidth, true, go);
                _order = go.Button;
                SellUi.Name(go, "order-commit");
                _shell.OnResize(_card, () => { Fill(root); Update(); });
                Update();
            }

            /// <summary>The crates, the exact numbers and what is paid when. Filled again when the screen changes its size; the choices stay.</summary>
            private void Fill(VisualElement root)
            {
                var t = Theme.T;
                root.Clear();
                var top = SellUi.Flex(true, Align.Stretch);
                root.Add(top);
                _cratesPane = SellUi.Flex(true, Align.Stretch);
                _cratesPane.style.flexGrow = 1; _cratesPane.style.flexShrink = 1; _cratesPane.style.flexBasis = 0; _cratesPane.style.minWidth = 0;
                top.Add(_cratesPane);
                float pic = _simple ? (Layout.Compact ? Mathf.Clamp(Layout.Safe.height - t.SheetHeader - 2 * t.Pad - 180, 64, 104) : 190) : Layout.Compact ? Mathf.Clamp(Layout.Safe.height - t.SheetHeader - 2 * t.Pad - 190, 64, 108) : 130;
                for (int i = 0; i < 3; i++)
                {
                    int idx = i;
                    var c = new Kit.PicCard(ArtKeys.Batch(i), Game.Units(_sizes[i]), null, () => Pick(idx), false, pic);
                    c.name = "batch-" + i;
                    c.Title.style.fontSize = t.FsTitle;
                    c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                    if (i > 0) c.style.marginLeft = t.Gap;
                    var chip = Kit.Chip("icons/calendar", "");
                    _crateWeeks[i] = chip.Q<Label>("text");
                    chip.style.marginTop = 2;
                    c.Body.Add(chip);
                    if (i == 1)
                    {
                        // the one Pip would take
                        var pip = Kit.Portrait("people/pip_happy", Layout.Compact ? 34 : 44, Theme.Lime);
                        pip.style.position = Position.Absolute; pip.style.right = 4; pip.style.top = 4;
                        c.Add(pip);
                    }
                    if (_simple && Lesson.ChosenBatch == _sizes[i]) c.Selected = true;
                    _crates[i] = c;
                    _cratesPane.Add(c);
                }

                if (!_simple)
                {
                    BuildChart(top);
                    top.Add(Side());
                    root.Add(RiskRow());
                }
                else
                {
                    // both payments, so that the second one is no surprise; on a phone Pip stands on the left below the crates
                    var pay = SellUi.Flex();
                    pay.name = "order-pay";
                    pay.style.marginTop = t.Gap;
                    pay.style.justifyContent = Layout.Compact ? Justify.FlexEnd : Justify.Center;
                    AddPay(pay, true);
                    root.Add(pay);
                }
            }

            private int Snap(double u) { return SellBatch.Snap(u, _step, _most); }

            private void Pick(int i)
            {
                _units = _sizes[i];
                if (_simple) Lesson.ChosenBatch = _units;
                _stepper?.SetValueWithoutNotify(_units);
                Sfx.Tick(0.8f + 0.2f * i);
                for (int k = 0; k < 3; k++) _crates[k].Selected = k == i;
                Tween.Pulse(_crates[i].Pic, 0.1f, 0.25f);
                Update();
            }

            private void SetUnits(int u)
            {
                u = Math.Max(MinUnits, Math.Min(_most, u));
                if (u == _units) return;
                _units = u;
                Update();
            }

            // ---------------------------------------------------------------- the right column and the risk bar

            private VisualElement Side()
            {
                var t = Theme.T;
                var c = SellUi.Flex(false, Align.Stretch);
                c.style.flexShrink = 0;
                c.style.marginLeft = t.Gap;
                c.style.justifyContent = Justify.SpaceBetween;
                _lead = new Kit.StatPill("icons/stat_delivery", "", LeadTip, true);
                c.Add(_lead);
                var rush = new VisualElement();
                rush.style.flexDirection = FlexDirection.Row; rush.style.alignItems = Align.Center;
                var sw = new Kit.Switch(_rush, v => { _rush = v; Update(); });
                sw.name = "order-rush";
                rush.Add(sw);
                var rl = Kit.Display("Rush +15%", Theme.FsSmall, Theme.Text);
                rl.style.marginLeft = 8;
                rush.Add(rl);
                rush.Add(Kit.Why("Rush costs 15% more for the whole order and halves the wait. Worth it when the shelf is about to go empty."));
                c.Add(rush);
                _stepper = new Kit.Stepper(_units, MinUnits, _most, _step, v => Game.Units(v), v => SetUnits((int)v), 0, Layout.Compact ? 72 : 96);
                _stepper.name = "order-stepper";
                _stepper.style.alignSelf = Align.FlexStart;
                c.Add(_stepper);
                return c;
            }

            private VisualElement RiskRow()
            {
                var t = Theme.T;
                var well = Kit.Well(t.GapS + 2);
                well.style.marginTop = t.Gap;
                var r = SellUi.Flex();
                well.Add(r);
                r.Add(Kit.Pic("icons/state_ok", t.StatPic));
                _risk = new RiskBar();
                _risk.style.flexGrow = 1; _risk.style.marginLeft = 6; _risk.style.marginRight = 6;
                r.Add(_risk);
                r.Add(Kit.Pic("icons/state_warn", t.StatPic));
                var chart = SellUi.RoundButton("icons/stat_profit", ToggleChart, "Chart: what the next half year may bring.");
                chart.name = "order-chart";
                chart.style.marginLeft = t.Gap;
                r.Add(chart);
                r.Add(Kit.Why(() => SellUi.OpenWhy(_shell, "Boxes", ArtKeys.Batch(1), WhyText())));

                var r2 = SellUi.Flex();
                r2.style.flexWrap = Wrap.Wrap;
                _verdict = SellUi.Verdict("icons/state_ok", "");
                _verdict.style.flexGrow = 1;
                r2.Add(_verdict);
                AddPay(r2, false);
                well.Add(r2);
                return well;
            }

            /// <summary>What leaves the account today, and what follows when the boxes arrive.</summary>
            private void AddPay(VisualElement row, bool boxed)
            {
                _payNow = new Kit.StatPill("icons/cash", "", () => "30% is paid today. It is lost if you sell the phone off before the boxes arrive. Money left after it: " + Game.Money(_g.S.Cash - Deposit) + ".", boxed);
                _payLater = new Kit.StatPill("icons/stat_delivery", "", () => "70% is paid by itself in the week the boxes arrive.", boxed);
                _payLater.style.marginLeft = Theme.T.Gap;
                row.Add(_payNow); row.Add(_payLater);
            }

            private void BuildChart(VisualElement top)
            {
                var t = Theme.T;
                _chartPane = Kit.Well(t.Gap);
                _chartPane.style.display = DisplayStyle.None;
                _chartPane.style.flexGrow = 1; _chartPane.style.flexShrink = 1; _chartPane.style.flexBasis = 0; _chartPane.style.minWidth = 0;
                var keys = SellUi.Flex();
                keys.style.flexWrap = Wrap.Wrap;
                foreach (var k in new[] { ProductsUi.Key(Theme.Teal, "sold (likely)"), ProductsUi.Key(Theme.Amber, "your boxes"), ProductsUi.Key(Theme.Red, "paid back") }) { k.style.marginRight = 12; keys.Add(k); }
                _chartPane.Add(keys);
                _fan = new ProductFanChart();
                _fan.style.height = Layout.Compact ? Mathf.Clamp(Layout.Safe.height - 250, 90, 180) : 260;
                _fan.style.marginTop = t.FsTiny + 6; _fan.style.marginBottom = 20;
                Kit.Tip(_fan, FanTip);
                _chartPane.Add(_fan);
                top.Add(_chartPane);
            }

            private void ToggleChart()
            {
                bool chart = _chartPane.style.display == DisplayStyle.None;
                _chartPane.style.display = chart ? DisplayStyle.Flex : DisplayStyle.None;
                _cratesPane.style.display = chart ? DisplayStyle.None : DisplayStyle.Flex;
                if (chart) _fan.Animate();
            }

            private string LeadTip()
            {
                int arrival = Arrival(_units, _rush);
                return "Arrives " + Game.DateString(arrival) + ". Boxes take " + Defs.ContractLeadWeeks + " weeks; more than " + Game.Units(_g.Facility.FreeCapacity) + " at once take longer. A bigger building can take more" + (SupplyName != null ? ", and " + SupplyName + " saves a week" : "") + (_rush ? "; rush halves it" : "") + "."
                    + (_p.Stage == (int)ProductStage.Prototyping ? " They cannot arrive before the phone itself is ready (" + Game.DateString(_p.ReadyWeek) + ")." : "");
            }

            /// <summary>Who wears the Supply badge, or null.</summary>
            private string SupplyName { get { var p = _g.Badge(1); return p != null ? Game.FirstName(p) : null; } }

            private string FanTip()
            {
                return Selling ? "Phones sold from today, most likely (line) and between a weak and a strong case (band). Sales above your amber line are lost."
                    : "Phones sold from launch, most likely (line) and between a weak and a strong case (band), from the test group's guess. The shaded part is before the boxes arrive.";
            }

            // ---------------------------------------------------------------- numbers

            private KeyValuePair<double, double> Estimate()
            {
                if (_p.LaunchCommitted && !SellUi.Reviewed(_p)) return new KeyValuePair<double, double>(_p.EstMid, Math.Max(0.3, _p.EstWidth));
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
                    double price = _simple && Lesson.ChosenPrice > 0 && !_p.LaunchCommitted ? Lesson.ChosenPrice : _p.Price;
                    int band = (int)Market.BandOf(price, _g.Year);
                    double a0 = LaunchAwareness();
                    int venue = _p.LaunchCommitted ? _p.Venue : 1;
                    double mkt = _p.LaunchCommitted ? _p.Marketing : _simple ? 4000 : SellAds.Cost(1, band, _g.S.Week);   // most launches have flyers
                    int start = _g.S.Week + offset;
                    lo = ProductsMath.Weekly(_g, _p.Design, _bench, price, a0, ProductsMath.ShelfFromRating(_g, ProductsMath.Percentile(est.Key, est.Value, -Z90), band), venue, mkt, 0, start, n);
                    mid = ProductsMath.Weekly(_g, _p.Design, _bench, price, a0, ProductsMath.ShelfFromRating(_g, est.Key, band), venue, mkt, 0, start, n);
                    hi = ProductsMath.Weekly(_g, _p.Design, _bench, price, a0, ProductsMath.ShelfFromRating(_g, ProductsMath.Percentile(est.Key, est.Value, Z90), band), venue, mkt, 0, start, n);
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
                ComputeFan(SalesStart(Arrival(10000, false)));
                // the median's sales over the 10 weeks after it lands, less what is already coming
                int off = Math.Min(Weeks - 1, _fanOffset);
                double sold10 = _w50[Math.Min(Weeks - 1, off + 9)] - (off > 0 ? _w50[off - 1] : 0);
                double want = Math.Max(0, sold10 - (Selling ? Before() : 0));
                if (want < 500) want = Math.Max(10000, sold10 * 0.4);
                _step = SellBatch.Step(want);
                _most = SellBatch.Most(_g, sold10);
                int u = Snap(want);
                // never suggest an order the cash cannot start
                while (u > MinUnits && !_g.CanSpend(_g.BatchCost(u, UnitCost, false) * Defs.DepositShare)) u = Math.Max(MinUnits, u - _step);
                return u;
            }

            private double Before()
            {
                double s = Math.Max(0, _p.Stock - _p.BulkReserved);
                foreach (var b in _p.Batches) s += b.Units;
                return s;
            }

            private double Cost { get { return _g.BatchCost(_units, UnitCost, _rush); } }
            private double Deposit { get { return Cost * Defs.DepositShare; } }

            /// <summary>Weeks of sales (after the first sale) that a stock covers in the likely case; Weeks + 1 when it is not sold by then.</summary>
            private int LastsWeeks(double stock, int offset)
            {
                int i = Cross(_w50, stock);
                return i < 0 ? Weeks + 1 : Math.Max(1, i + 1 - offset);
            }

            private static string WeeksText(int w) { return w > Weeks ? Weeks + "+ weeks" : SellUi.Weeks(w); }

            private void Update()
            {
                int lead = _g.LeadTime(_units, _rush);
                int offset = SalesStart(Arrival(_units, _rush));
                ComputeFan(offset);
                double before = Before(), stock = before + _units, cost = Cost, deposit = Deposit;
                for (int i = 0; i < 3; i++)
                {
                    _crateWeeks[i].text = WeeksText(LastsWeeks(before + _sizes[i], offset));
                    if (!_simple) _crates[i].Selected = _sizes[i] == _units;
                }
                _payNow.Set(Game.Money(deposit) + " now");
                _payLater.Set(Game.Money(cost - deposit) + " later");
                if (!_simple)
                {
                    double back = _p.Price * (1 - Defs.ChannelCut);
                    _fan.SetData(_w10, _w50, _w90, stock, before + (back > 0 ? cost / back : 0), before, offset);
                    _lead.Set(SellUi.Weeks(lead));

                    int lasts = LastsWeeks(stock, offset);
                    double left10 = Math.Max(0, stock - _w10[Weeks - 1]);
                    int restock = _g.LeadTime(10000, false);
                    // safe: gone within a season; risky: half of it may still be here in six months
                    float risk = Mathf.Clamp01(lasts / (float)(Weeks + 1) * 0.7f + (float)(left10 / Math.Max(1, _units)) * 0.3f);
                    _risk.Set(risk);
                    if (_p.Price <= 0 || Cross(_w50, before + cost / Math.Max(1, back)) < 0) SellUi.SetVerdict(_verdict, "icons/state_bad", "May not pay back");
                    else if (lasts <= restock + 1) SellUi.SetVerdict(_verdict, "icons/state_soldout", "Gone fast");
                    else if (lasts > Weeks || left10 > _units * 0.5) SellUi.SetVerdict(_verdict, "icons/state_warn", "A lot of boxes");
                    else SellUi.SetVerdict(_verdict, "icons/state_ok", "Good size");
                }
                bool can = _g.CanSpend(deposit);
                _order.text = (_simple ? "Order · " : "Order " + Game.Units(_units) + " · ") + Game.Money(deposit);
                _order.SetEnabled(can);
                if (!can && _verdict != null) SellUi.SetVerdict(_verdict, "research/overdraft", "Not enough money");
            }

            private string[] WhyText()
            {
                int offset = SalesStart(Arrival(_units, _rush));
                double cost = Cost, stock = Before() + _units, back = _p.Price * (1 - Defs.ChannelCut);
                int sellOut = Cross(_w50, stock), be = Cross(_w50, Before() + (back > 0 ? cost / back : 0)), low = Cross(_w10, stock);
                double left10 = Math.Max(0, stock - _w10[Weeks - 1]);
                return new[]
                {
                    "Too many is worse than too few. Boxes that wait cost 0.5% of their value every week and slowly go out of fashion. With too few you simply order again sooner.",
                    "This order costs " + Game.Money(cost) + ", or $" + (cost / _units).ToString("0.00") + " a phone. Bigger orders are cheaper per phone, down to 80%.",
                    (sellOut >= 0 ? "Most likely all sold in " + SellUi.Weeks(Math.Max(1, sellOut + 1 - offset)) + " of sales." : "Most likely " + Game.Units(stock - _w50[Weeks - 1]) + " still unsold after half a year.")
                        + (be >= 0 ? " It has paid for itself in week " + (be + 1) + "." : " It does not pay for itself within half a year.")
                        + (low >= 0 ? " Even a weak start sells them all." : " With a weak start " + Game.Units(left10) + " are left, costing about " + Game.Money(left10 * UnitCost * Defs.HoldingPerWeek) + " a week to store."),
                };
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
                    _shell.Toast(err, Theme.Red, "icons/state_bad");
                    if (_order != null) Tween.Shake(_order);
                    return;
                }
                Sfx.Stamp();
                int arrival = _p.Batches.Count > 0 ? _p.Batches[_p.Batches.Count - 1].ArrivalWeek : Arrival(_units, _rush);
                _shell.CloseModal(_card);
                Session.Changed();
                _shell.Toast(Game.Units(_units) + " boxes in " + SellUi.Weeks(Math.Max(1, arrival - _g.S.Week)), Theme.Amber, "icons/stat_delivery",
                    () => Flows.OpenProduct?.Invoke(_shell, _p.Id));
            }
        }

        /// <summary>A bar from green to red with a knob on it.</summary>
        private sealed class RiskBar : Drawn
        {
            private float _v, _to = -1;

            public RiskBar()
            {
                style.height = 26;
                pickingMode = PickingMode.Ignore;
            }

            public void Set(float v)
            {
                if (_to < 0) { _to = _v = v; Redraw(); return; }
                float from = _v;
                _to = v;
                Tween.To(0.25f, k => { _v = Mathf.Lerp(from, v, k); Redraw(); }, Tween.OutCubic, null, 0, this);
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                var track = new Rect(r.xMin, r.center.y - 6, r.width, 12);
                const int n = 40;
                for (int i = 0; i < n; i++)
                {
                    float a = i / (float)n;
                    var c = a < 0.5f ? Color.Lerp(Theme.Lime, Theme.Warn, a * 2) : Color.Lerp(Theme.Warn, Theme.Red, a * 2 - 1);
                    var seg = new Rect(track.xMin + track.width * a, track.yMin, track.width / n + 0.6f, track.height);
                    FillRoundRect(p, seg, i == 0 || i == n - 1 ? 4 : 0.1f, c);
                }
                var k = new Vector2(Mathf.Lerp(track.xMin + 11, track.xMax - 11, _v), r.center.y);
                Circle(p, k, 12, Theme.Well);
                Circle(p, k, 10, Theme.Text);
            }
        }
    }
}
