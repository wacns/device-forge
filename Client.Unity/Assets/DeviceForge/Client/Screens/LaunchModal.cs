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
    /// LAUNCH (GAME_DESIGN §13.2, §7.3–7.4, §8.5, §12.3 step 4): price on a live demand-vs-price curve
    /// with band boundaries and rival price pins, the focus group's rating range as a glow (buy a
    /// narrower one), the launch venue, weekly marketing on its saturating curve, and LAUNCH.
    /// The product goes on sale the week its first batch lands.
    /// Entry point: Flows.OpenLaunch(shell, productId).
    /// </summary>
    public static class LaunchModal
    {
        [AppInit(10)]
        private static void Install(Shell shell)
        {
            Flows.OpenLaunch = Open;
        }

        public static void Open(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g?.ProductById(productId);
            if (p == null || p.Owner >= 0) return;
            if (p.LaunchCommitted || p.LaunchWeek >= 0 || (p.Stage != (int)ProductStage.Ready && p.Stage != (int)ProductStage.Prototyping))
            {
                Flows.OpenProduct?.Invoke(shell, productId);
                return;
            }
            new LaunchView(shell, g, p).Show();
        }

        private sealed class LaunchView
        {
            private const int Samples = 72;
            private readonly Shell _shell;
            private readonly Game _g;
            private readonly Product _p;
            private readonly BenchResult _bench;
            private VisualElement _card, _root;
            private double _price;
            private int _venue;
            private double _mkt;
            private double _pMin, _pMax;

            private ProductPriceCurve _curve;
            private ProductFocusGlow _glow;
            private Label _priceLabel, _bandLabel, _uLaunch, _u13, _margin, _gross, _elastic, _glowText, _rivalsDue, _reach, _next, _mktLabel, _summary, _blocked;
            private VisualElement _focusBtns, _venueList;
            private ProductMarketingCurve _mktCurve;
            private Button _launch;
            private double[] _prices, _units, _units13, _ratings;
            private double _offset;   // the focus group's error at the anchor price (§8.5 noise)

            public LaunchView(Shell shell, Game g, Product p)
            {
                _shell = shell; _g = g; _p = p;
                _bench = g.Evaluate(p.Design);
                _price = Math.Round(p.Price > 0 ? p.Price : p.Design.PlannedPrice);
                _venue = Defs.Venues.Length > 1 && g.CanSpend(Defs.Venues[1].Cost) ? 1 : 0;
                _mkt = p.Marketing > 0 ? p.Marketing : 4000;   // the opening script's $4k a week; shown and adjustable
                _pMin = Math.Max(19, Math.Floor(Market.Ref(Band.Value, g.Year) * 0.45 / 10) * 10);
                _pMax = Math.Ceiling(Market.Ref(Band.Flagship, g.Year) * 1.45 / 50) * 50;
                _price = Math.Max(_pMin, Math.Min(_pMax, _price));
                _offset = ProductsMath.FocusOffset(g, p.Design, ProductsMath.Anchor(p), ProductsMath.Focus(g, p.Id));
            }

            private int CurBand { get { return (int)Market.BandOf(_price, _g.Year); } }
            private int Level { get { return ProductsMath.Focus(_g, _p.Id); } }

            private bool _sheet, _tabs;
            private ProductsUi.Panes _panes;
            private Kit.Stepper _priceStep, _mktStep;
            private Slider _mktSlider;

            /// <summary>
            /// Wide: today's 1400 card. Regular: a full-screen sheet with the two columns (left: price, curve, focus group;
            /// right 420: events, marketing). Compact (or a sheet shorter than 600): tabs Price | Event | Marketing | Focus
            /// group, the commit in the header (LAYOUT §4.5).
            /// </summary>
            public void Show()
            {
                _sheet = _shell.IsSheet(1400);
                _tabs = ProductsUi.TabbedSheet(_shell, 1400);
                _root = Kit.Col(_sheet ? 16 : 18);

                _summary = Kit.Text("", Theme.FsSmall, Theme.TextDim);
                _summary.style.flexShrink = 1;
                _blocked = Kit.Text("", Theme.FsSmall, Theme.Red);

                if (!_sheet)
                {
                    var head = Kit.Row(14);
                    head.Add(ProductThumb.Make(_p.Design, 44, 60));
                    var ht = Kit.Col(2);
                    ht.style.flexShrink = 1;
                    ht.Add(Kit.Title("Plan the launch of the " + _p.Name));
                    ht.Add(Kit.Dim(WhenLine()));
                    head.Add(ht);
                    _root.Add(head);
                }

                if (_tabs)
                {
                    _panes = new ProductsUi.Panes(new[] { "Price", "Event", "Marketing", "Focus group" });
                    _root.Add(_panes.Bar);
                    _panes.Add(PricePane());
                    _panes.Add(VenuePane());
                    _panes.Add(MarketingPane());
                    _panes.Add(FocusPane());
                    _root.Add(_panes.Host);
                    var foot = Kit.Col(2);
                    foot.style.marginTop = Theme.T.GapS;
                    foot.Add(_summary);
                    foot.Add(_blocked);
                    _root.Add(foot);
                }
                else
                {
                    if (_sheet) _root.Add(Kit.Dim(WhenLine()));
                    var body = Kit.Row(_sheet ? 24 : 28, Align.FlexStart);
                    body.Add(PriceColumn());
                    body.Add(RightColumn());
                    _root.Add(body);
                    var foot = Kit.Row(14);
                    foot.Add(_summary);
                    foot.Add(Kit.Spacer());
                    foot.Add(_blocked);
                    if (!_sheet)
                    {
                        foot.Add(Kit.Button("Cancel", () => _shell.CloseModal(_card), Kit.BtnKind.Ghost));
                        _launch = Kit.Button("LAUNCH", Commit, Kit.BtnKind.Primary);
                        _launch.style.minWidth = 220; _launch.style.height = 52; _launch.style.fontSize = 22;
                        foot.Add(_launch);
                    }
                    _root.Add(foot);
                }

                if (_sheet)
                {
                    _card = _shell.OpenSheet("Launch the " + _p.Name, _root, 1400, true,
                        new SheetAction("Cancel", () => _shell.CloseModal(_card), Kit.BtnKind.Ghost),
                        new SheetAction("LAUNCH", Commit, Kit.BtnKind.Primary));
                    _launch = ProductsUi.SheetButton(_card, "LAUNCH");
                }
                else _card = _shell.OpenModal(_root, 1400);
                Recompute();
                _curve.Reveal = 0;
                Tween.To(0.8f, k => { _curve.Reveal = k; _curve.Redraw(); }, Tween.InOutCubic, null, 0.1f, _curve);
                UpdatePrice(true);
            }

            private string WhenLine()
            {
                string when = _p.Stage == (int)ProductStage.Prototyping ? "The prototype is done " + Game.DateString(_p.ReadyWeek) + ". " : "";
                return when + "It goes on sale the week its first batch lands; the review is written that week.";
            }

            // ---------------------------------------------------------------- price

            /// <summary>The big price, its band, and the nudges (Wide) or a stepper with $10 big steps (touch classes).</summary>
            private VisualElement PriceBlock(bool wideRow)
            {
                var pc = Kit.Col(0);
                pc.Add(Kit.Caps("Price"));
                _priceLabel = Kit.Display("", Theme.FsHuge, Theme.Amber, true);
                pc.Add(_priceLabel);
                var fieldCol = Kit.Col(4);
                _bandLabel = Kit.Display("", Theme.Fs, Theme.Text, true);
                fieldCol.Add(_bandLabel);
                if (Layout.Wide)
                {
                    var nudge = Kit.Row(6);
                    foreach (var d in new[] { -10, -1, 1, 10 })
                    {
                        int dd = d;
                        nudge.Add(Kit.Button((dd > 0 ? "+" : "−") + "$" + Math.Abs(dd), () => SetPrice(_price + dd), Kit.BtnKind.Normal, true));
                    }
                    fieldCol.Add(nudge);
                }
                else
                {
                    _priceStep = new Kit.Stepper((float)_price, (float)_pMin, (float)_pMax, 1, v => "$" + v.ToString("0"), v => SetPrice(v), 10, 72);
                    _priceStep.style.alignSelf = Align.FlexStart;
                    fieldCol.Add(_priceStep);
                }
                if (!wideRow) { pc.Add(fieldCol); return pc; }
                var top = Kit.Row(18, Align.FlexEnd);
                top.Add(pc);
                top.Add(fieldCol);
                return top;
            }

            private void AddStats(VisualElement host)
            {
                _uLaunch = ProductsUi.Num("", Theme.FsBig);
                host.Add(Stat(ProductsUi.KV("Units, first week", _uLaunch, () => "Weekly units at launch awareness " + ProductsMath.Pct(LaunchA(), "0") + " (half your " + Defs.BandNames[CurBand] + " brand awareness), at the focus group's middle rating, against today's rivals.")));
                _u13 = ProductsUi.Num("", Theme.FsBig, Theme.TextDim);
                host.Add(Stat(ProductsUi.KV("Week 13", _u13, () => "After 13 weeks of the venue push, marketing and word of mouth: the dim curve.")));
                _margin = ProductsUi.Num("", Theme.FsBig);
                host.Add(Stat(ProductsUi.KV("Margin a unit", _margin, () => "Price × 0.75 (the shop keeps 25%) − unit cost " + Game.Money(_bench.UnitCost) + ".")));
                _gross = ProductsUi.Num("", Theme.FsBig);
                host.Add(Stat(ProductsUi.KV("Gross, week 13", _gross, () => "Week-13 units × margin a unit. Before marketing, warehousing and the batch timing.")));
            }

            private VisualElement Stat(VisualElement kv)
            {
                if (_tabs) { kv.style.width = Length.Percent(50); kv.style.marginBottom = Theme.T.GapS + 2; }
                return kv;
            }

            private VisualElement CurveBlock(float height)
            {
                var c = Kit.Col(8);
                _curve = new ProductPriceCurve { PMin = _pMin, PMax = _pMax, UnitCost = _bench.UnitCost };
                _curve.style.marginBottom = 22;
                _curve.style.height = height;
                _curve.BandLo = new[] { 0.0, Market.Lo(Core.Band.Mainstream, _g.Year), Market.Lo(Core.Band.Flagship, _g.Year) };
                foreach (var rp in _g.S.Products)
                {
                    if (rp.Owner < 0 || !_g.OnSale(rp)) continue;
                    _curve.Pins.Add(new ProductPriceCurve.Pin { Price = rp.Price, Color = Theme.OwnerColor(rp.Owner, 0), Name = rp.Name });
                }
                _curve.OnPrice = SetPrice;
                Kit.Hit(_curve);   // the curve has its own tap (set the price): its tip opens on a long-press, not on every tap
                Kit.Tip(_curve, CurveTip);
                var curveBox = new VisualElement();   // room for the top unit label, drawn above the plot (Kit.Col owns margins)
                curveBox.style.paddingTop = Theme.T.FsTiny + 6;
                curveBox.Add(_curve);
                var keys = Kit.Row(14);   // beside the top unit label, in the space already kept for it
                keys.style.position = Position.Absolute; keys.style.left = 0; keys.style.top = 0;
                keys.pickingMode = PickingMode.Ignore;
                keys.Add(ProductsUi.Key(Theme.Amber, "first week"));
                keys.Add(ProductsUi.Key(Theme.TextDim, "week 13"));
                keys.Add(Kit.Dim("units a week", Theme.FsTiny));
                curveBox.Add(keys);
                c.Add(curveBox);

                _elastic = Kit.Text("", Theme.FsSmall, Theme.Text);
                _elastic.style.flexShrink = 1;
                var pip = Kit.Row(10);
                pip.Add(new Icon(IconKind.Arrow, 16, Theme.Amber));
                pip.Add(_elastic);
                c.Add(pip);
                return c;
            }

            /// <summary>Compact Price tab: price, band, stepper and the four figures (280) beside the demand curve.</summary>
            private VisualElement PricePane()
            {
                var row = Kit.Row(24, Align.FlexStart);
                var left = Kit.Col(16);
                left.style.width = 280; left.style.flexShrink = 0;
                left.Add(PriceBlock(false));
                var stats = new VisualElement();
                stats.style.flexDirection = FlexDirection.Row;
                stats.style.flexWrap = Wrap.Wrap;
                stats.style.marginTop = Theme.T.GapS;
                AddStats(stats);
                left.Add(stats);
                row.Add(left);
                var right = CurveBlock(Mathf.Clamp(Layout.Safe.height - 238, 130, 300));
                right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.minWidth = 0;
                row.Add(right);
                return row;
            }

            private VisualElement FocusPane()
            {
                var c = Kit.Col(8);
                c.Add(FocusBlock());
                return c;
            }

            private VisualElement VenuePane()
            {
                var c = Kit.Col(8);
                _venueList = Kit.Col(8);
                c.Add(_venueList);
                BuildVenues();
                return c;
            }

            private VisualElement MarketingPane()
            {
                return MarketingBlock(Mathf.Clamp(Layout.Safe.height - 260, 110, 180));
            }

            private VisualElement PriceColumn()
            {
                var c = Kit.Col(12);
                c.style.flexGrow = 1; c.style.flexShrink = 1;

                var top = Kit.Row(18, Align.FlexEnd);
                top.style.flexWrap = Wrap.Wrap;
                top.Add(PriceBlock(true));
                if (Layout.Wide) { top.Add(Kit.Spacer()); AddStats(top); c.Add(top); }
                else
                {
                    // the figures get their own line: beside the stepper they wrapped into two ragged rows
                    c.Add(top);
                    var stats = ProductsUi.Flow(32);
                    AddStats(stats);
                    c.Add(stats);
                }
                c.Add(CurveBlock(_sheet ? Mathf.Clamp(Layout.Safe.height - 605, 250, 480) : 280));
                c.Add(FocusBlock());
                return c;
            }

            private VisualElement FocusBlock()
            {
                // focus group
                var fg = Kit.Col(8);
                fg.style.marginTop = 8;
                fg.style.backgroundColor = Theme.Raised;
                Kit.Radius(fg, 10); Kit.Pad(fg, Theme.T.CardPad - 2);
                var fh = Kit.Row(10);
                fh.Add(Kit.Caps("Focus group: expected review", Theme.Amber));
                fh.Add(Kit.Spacer());
                _glowText = Kit.Display("", Theme.Fs, Theme.Text, true);
                fh.Add(_glowText);
                fg.Add(fh);
                _glow = new ProductFocusGlow();
                Kit.Tip(_glow, GlowTip);
                fg.Add(_glow);
                var scale = Kit.Row(0);
                for (int v = 1; v <= 10; v++)
                {
                    var l = Kit.Display(v.ToString(), Theme.FsTiny, Theme.TextFaint);
                    l.style.width = Length.Percent(v == 10 ? 0 : 100f / 9);
                    l.style.whiteSpace = WhiteSpace.NoWrap;   // the last tick has no width: "10" must not wrap
                    if (v == 10) { l.style.overflow = Overflow.Visible; l.style.translate = new Translate(-12, 0); }
                    scale.Add(l);
                }
                fg.Add(scale);
                var fr = Kit.Row(8);
                fr.style.flexWrap = Wrap.Wrap;
                _focusBtns = Kit.Row(8);
                _focusBtns.style.flexWrap = Wrap.Wrap;
                fr.Add(_focusBtns);
                fr.Add(Kit.Spacer());
                _rivalsDue = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                _rivalsDue.style.flexShrink = 1;
                fr.Add(_rivalsDue);
                fg.Add(fr);
                BuildFocusButtons();
                _rivalsDue.text = RivalsDue();
                return fg;
            }

            private void SetPrice(double v)
            {
                v = Math.Max(_pMin, Math.Min(_pMax, Math.Round(v)));
                if (Math.Abs(v - _price) < 0.5) return;
                int oldBand = CurBand;
                _price = v;
                Sfx.Tick(0.9f + 0.3f * (float)((v - _pMin) / (_pMax - _pMin)));
                UpdatePrice(CurBand != oldBand);
            }

            private double LaunchA()
            {
                return Math.Max(_p.A, 0.5 * _g.S.Brand[CurBand]);
            }

            /// <summary>Samples the curve: the rating at each price (V and the band change with price), then units.</summary>
            private void Recompute()
            {
                _prices = new double[Samples]; _units = new double[Samples]; _units13 = new double[Samples]; _ratings = new double[Samples];
                for (int i = 0; i < Samples; i++)
                {
                    double pr = _pMin + (_pMax - _pMin) * i / (Samples - 1);
                    int band = (int)Market.BandOf(pr, _g.Year);
                    var rv = Rating.Compute(_g.RatingInputFor(_p.Design, _bench, pr, _p.Id, -1));
                    double est = Rating.Clamp(rv.R + _offset, 1, 10);   // what the focus group would say: never the hidden truth
                    double shelf = ProductsMath.ShelfFromRating(_g, est, band);
                    double a0 = Math.Max(_p.A, 0.5 * _g.S.Brand[band]);
                    _prices[i] = pr;
                    _ratings[i] = est;
                    _units[i] = _g.ForecastUnits(_p.Design, _bench, pr, a0, shelf);
                    var wk = ProductsMath.Weekly(_g, _p.Design, _bench, pr, a0, shelf, _venue, _mkt, 0, _g.S.Week, 13);
                    _units13[i] = wk[12];
                }
                _curve.SetData(_prices, _units, _units13);
            }

            private void UpdatePrice(bool bandChanged)
            {
                _curve.Price = _price;
                _curve.Redraw();
                _priceLabel.text = Game.Money(_price);
                _priceStep?.SetValueWithoutNotify((float)_price);
                int band = CurBand;
                double lo = Market.Lo((Core.Band)band, _g.Year), hi = Market.Hi((Core.Band)band, _g.Year);
                _bandLabel.text = Defs.BandNames[band] + " · " + (double.IsInfinity(hi) ? Game.Money(lo) + " and up" : Game.Money(lo) + "–" + Game.Money(Math.Floor(hi)));
                if (bandChanged) Tween.Pulse(_bandLabel, 0.08f, 0.3f);

                var est = Estimate();
                // read the stats off the same curve the dot sits on, so they move smoothly with it
                double u0 = _curve.Interp(_units, _price);
                double u13 = _curve.Interp(_units13, _price);
                double margin = _price * (1 - Defs.ChannelCut) - _bench.UnitCost;
                _uLaunch.text = Game.Units(u0);
                _u13.text = Game.Units(u13);
                _margin.text = Game.Money(margin);
                _margin.style.color = margin < 0 ? Theme.Red : Theme.Text;
                _gross.text = Game.Money(u13 * margin);
                _gross.style.color = margin < 0 ? Theme.Red : Theme.Lime;

                // "Mainstream buyers notice price: −10% ≈ +16% units."
                double down = _curve.Interp(_units13, _price * 0.9), here = _curve.Interp(_units13, _price);
                double du = here > 0 ? down / here - 1 : 0;
                if (_tabs) _elastic.text = "−10% price ≈ " + ProductsMath.Signed(du * 100, "0") + "% units. Drag the dot or tap the curve.";
                else _elastic.text = Defs.BandNames[band] + " buyers notice price (sensitivity " + Defs.Segments[band].Elasticity.ToString("0.0") + "): −10% ≈ " + ProductsMath.Signed(du * 100, "0") + "% units. " + (Layout.Touch ? "Drag the dot or tap the curve." : "Drag the dot on the curve.");

                _glow.Set(est.Key, est.Value, true);
                _glowText.text = (est.Key - est.Value).ToString("0.0") + " – " + (est.Key + est.Value).ToString("0.0");
                _glowText.style.color = Theme.RatingColor(est.Key);
                UpdateSummary();
            }

            private string CurveTip()
            {
                return "Weekly units against price, from the share model with today's rivals. Bright: the first week, at launch awareness. Dim: week 13, after the venue push, marketing and word of mouth. The rating is re-estimated at every price: cheaper means more score per dollar (V), and crossing a band boundary changes the shelf you are judged on. Pins: rival products on sale. Red area: priced below cost after the shop's 25%; demand there can run off the top of the chart.";
            }

            /// <summary>The focus group's range at the current price (steady: its error is measured once).</summary>
            private KeyValuePair<double, double> Estimate()
            {
                double[] widths = { 1.5, 1.0, 0.6, 0.3 };
                double mid = Rating.Clamp(_g.RateNow(_p.Design, _price).R + _offset, 1, 10);
                return new KeyValuePair<double, double>(mid, widths[Mathf.Clamp(Level, 0, 3)]);
            }

            private string GlowTip()
            {
                var est = Estimate();
                return "The focus group says " + (est.Key - est.Value).ToString("0.0") + "–" + (est.Key + est.Value).ToString("0.0") + " at " + Game.Money(_price) + ": the true review at today's market, plus their own error. A paid group narrows the range. The dashed gold line is the Expo hit line (8.0). Rival launches before yours can still move the bar.";
            }

            private void BuildFocusButtons()
            {
                _focusBtns.Clear();
                string[] names = { "Free", "Panel", "Study", "Full trial" };
                double[] widths = { 1.5, 1.0, 0.6, 0.3 };
                int level = Level;
                _focusBtns.Add(Kit.Dim("±" + widths[level].ToString("0.0") + " now", Theme.FsSmall));
                for (int l = level + 1; l < Game.FocusGroupCost.Length; l++)
                {
                    int lv = l;
                    double cost = Game.FocusGroupCost[l];
                    var b = Kit.Button(names[l] + " ±" + widths[l].ToString("0.0") + " · " + Game.Money(cost), () => BuyFocus(lv), Kit.BtnKind.Normal, true);
                    b.SetEnabled(_g.CanSpend(cost));
                    Kit.Tip(b, () => "Pay " + Game.Money(cost) + " for a " + names[lv].ToLowerInvariant() + ": the range narrows to ±" + widths[lv].ToString("0.0") + ". Paid now, whatever you decide.");
                    _focusBtns.Add(b);
                }
            }

            private void BuyFocus(int level)
            {
                string err;
                if (!_g.BuyFocusGroup(_p.Id, level, out err)) { Sfx.Error(); _shell.Toast(err ?? "Not enough cash for that focus group", Theme.Red, IconKind.Warn); return; }
                _offset = ProductsMath.FocusOffset(_g, _p.Design, ProductsMath.Anchor(_p), level);
                Sfx.Coin();
                Session.Changed();
                BuildFocusButtons();
                Recompute();
                UpdatePrice(false);
                Tween.Pulse(_glowText, 0.12f, 0.35f);
            }

            private string RivalsDue()
            {
                var parts = new List<string>();
                for (int i = 0; i < _g.S.Rivals.Count; i++)
                {
                    var rs = _g.S.Rivals[i];
                    if (rs.Bankrupt) continue;
                    int inW = rs.NextRelease - _g.S.Week;
                    if (inW >= -2 && inW <= 16) parts.Add(Defs.Rivals[rs.Def].Name + " due in about " + Math.Max(1, inW) + " weeks");
                }
                return parts.Count == 0 ? "No rival launch expected in the next 4 months." : string.Join(" · ", parts) + " (±8): the bar may move.";
            }

            // ---------------------------------------------------------------- venue and marketing

            private VisualElement RightColumn()
            {
                var c = Kit.Col(12);
                c.style.width = _sheet ? 420 : 470; c.style.flexShrink = 0;
                c.Add(Kit.Caps("Launch event"));
                _venueList = Kit.Col(8);
                c.Add(_venueList);
                BuildVenues();
                var m = MarketingBlock(-1);
                m.style.marginTop = 10;
                c.Add(m);
                return c;
            }

            /// <summary>Marketing a week: label, reach curve, the slider (Wide) or a $500 / $1k stepper (touch classes), readouts.</summary>
            private VisualElement MarketingBlock(float curveH)
            {
                var m = Kit.Col(8);
                var mh = Kit.Row(10);
                mh.Add(Kit.Caps("Marketing per week"));
                mh.Add(Kit.Spacer());
                _mktLabel = ProductsUi.Num("", Theme.FsBig, Theme.Amber);
                mh.Add(_mktLabel);
                m.Add(mh);
                double demand = ProductsMath.Demand(CurBand, _g.S.Week);
                double max = Math.Max(20000, Math.Ceiling(ProductsMath.SaturationSpend(demand) / 5000) * 5000);
                _mktCurve = new ProductMarketingCurve { Demand = demand, Spend = _mkt, Max = max };
                if (curveH > 0) _mktCurve.style.height = curveH;
                Kit.Tip(_mktCurve, () => "Weekly reach from marketing: 4% × (1 − e^(−M / (0.30 × D))), D = " + Game.Units(ProductsMath.Demand(CurBand, _g.S.Week)) + " " + Defs.BandNames[CurBand] + " buyers a week. It saturates toward the dashed 4% ceiling.");
                m.Add(_mktCurve);
                if (Layout.Wide)
                {
                    _mktSlider = Kit.Slider(0, (float)max, (float)_mkt, v =>
                    {
                        double nv = Math.Round(v / 500) * 500;
                        if (Math.Abs(nv - _mkt) < 1) return;
                        _mkt = nv;
                        PaintMarketing();
                    });
                    _mktSlider.RegisterCallback<PointerUpEvent>(_ => { Recompute(); UpdatePrice(false); }, TrickleDown.TrickleDown);
                    m.Add(_mktSlider);
                }
                else
                {
                    _mktStep = new Kit.Stepper((float)_mkt, 0, (float)max * 2, 500, v => Game.Money(v), v =>
                    {
                        _mkt = Math.Round(v / 500) * 500;
                        PaintMarketing();
                        Recompute();
                        UpdatePrice(false);
                    }, 1000, 88);
                    _mktStep.style.alignSelf = Align.FlexStart;
                    m.Add(_mktStep);
                }
                _reach = Kit.Text("", Theme.FsSmall, Theme.TextDim);
                _next = Kit.Text("", Theme.FsSmall, Theme.Text);
                m.Add(_reach); m.Add(_next);
                PaintMarketing();
                return m;
            }

            private void BuildVenues()
            {
                _venueList.Clear();
                for (int i = 0; i < Defs.Venues.Length; i++)
                {
                    int idx = i;
                    var v = Defs.Venues[i];
                    bool locked = v.MinFacility > _g.S.Facility;
                    bool afford = _g.CanSpend(v.Cost);
                    var card = new VisualElement();
                    card.AddToClassList("df-card");
                    if (!locked) card.AddToClassList("df-card--hover");
                    if (idx == _venue) card.AddToClassList("df-card--selected");
                    card.style.flexDirection = FlexDirection.Row;
                    card.style.alignItems = Align.Center;
                    Kit.Pad(card, 12);
                    card.style.opacity = locked ? 0.45f : 1;
                    card.style.backgroundColor = idx == _venue ? Theme.Hex(0x2A261E) : Theme.Raised;
                    var tc = Kit.Col(2);
                    tc.style.flexGrow = 1;
                    tc.Add(Kit.Strong(v.Name, Theme.Fs, locked ? Theme.TextDim : Theme.Text));
                    string sub = v.P > 0 ? "+" + ProductsMath.Pct(v.P, "0") + " reach a week for the first 4 weeks" : "No launch push: awareness starts slow";
                    if (locked) sub = "Needs the " + FacilityName(v.MinFacility);
                    tc.Add(Kit.Dim(sub, Theme.FsTiny));
                    card.Add(tc);
                    var cost = ProductsUi.Num(v.Cost > 0 ? Game.Money(v.Cost) : "Free", Theme.Fs, !afford && !locked ? Theme.Red : Theme.Text);
                    card.Add(cost);
                    Kit.Tip(card, () => locked
                        ? v.Name + " opens with the " + FacilityName(v.MinFacility) + "."
                        : v.Name + ": launch push p = " + v.P.ToString("0.00") + " for 4 weeks on top of marketing, then it ends. Paid when you press LAUNCH." + (!afford ? " Not affordable right now." : ""));
                    card.style.minHeight = Layout.Wide ? 0 : 56;
                    if (!locked && afford)
                    {
                        Kit.Hit(card);
                        card.RegisterCallback<ClickEvent>(_ =>
                        {
                            if (Kit.ConsumeSwallow(card)) return;
                            if (_venue == idx) return;
                            _venue = idx; Sfx.Click();
                            BuildVenues();
                            Recompute();
                            UpdatePrice(false);
                        });
                    }
                    _venueList.Add(card);
                }
            }

            private static string FacilityName(int tier)
            {
                return tier >= 1 && tier <= Defs.Facilities.Length ? Defs.Facilities[tier - 1].Name : "next facility";
            }

            private void PaintMarketing()
            {
                double demand = ProductsMath.Demand(CurBand, _g.S.Week);
                _mktCurve.Demand = demand;
                _mktCurve.Spend = _mkt;
                _mktCurve.Redraw();
                _mktLabel.text = Game.Money(_mkt) + " a week";
                double pm = ProductsMath.PMkt(_mkt, demand);
                _reach.text = _mkt > 0 ? "Buys +" + ProductsMath.Pct(pm, "0.00") + " reach a week (" + Game.Money(_mkt * 13) + " a quarter)." : "No marketing: awareness grows from the launch push and word of mouth only.";
                double nk = ProductsMath.NextThousand(_mkt, demand);
                _next.text = "Next $1k a week buys +" + ProductsMath.Pct(nk, "0.00") + " reach a week." + (nk < 0.0005 ? " Close to the ceiling." : "");
                UpdateSummary();
            }

            // ---------------------------------------------------------------- commit

            private void UpdateSummary()
            {
                if (_summary == null || _launch == null) return;
                var v = Defs.Venues[_venue];
                int arrive = int.MaxValue;
                foreach (var b in _p.Batches) arrive = Math.Min(arrive, b.ArrivalWeek);
                string when = _p.Stock > 0 && _p.Stage == (int)ProductStage.Ready ? "On sale next week: stock is already here."
                    : arrive < int.MaxValue ? "On sale " + Game.DateString(Math.Max(arrive, _p.ReadyWeek)) + ", when the first batch lands."
                    : "No batch ordered yet: it goes on sale only when one lands.";
                if (_panes != null)
                {
                    _panes.Rename(1, "Event: " + v.Name);
                    _panes.Rename(2, "Marketing: " + Game.Money(_mkt) + "/wk");
                }
                _summary.text = Game.Money(_price) + " in " + Defs.BandNames[CurBand] + " · " + v.Name + (v.Cost > 0 ? " (" + Game.Money(v.Cost) + " now)" : "") + " · " + Game.Money(_mkt) + " a week. " + when;
                bool ok = _g.CanSpend(v.Cost);
                _launch.SetEnabled(ok);
                _blocked.text = ok ? "" : "Not enough cash for the venue.";
            }

            private void Commit()
            {
                string err;
                var shown = Estimate();
                int seen = _g.Events.Count;   // events from the last tick were already handled
                if (!_g.CommitLaunch(_p.Id, _price, _venue, _mkt, out err))
                {
                    Sfx.Error();
                    _blocked.text = err;
                    if (_sheet) _shell.Toast(err, Theme.Red, IconKind.Warn);   // the line sits below the fold on a phone
                    if (_launch != null) Tween.Shake(_launch);
                    return;
                }
                // Core stores a free (±1.5) estimate drawn at the commit price; keep the range the player saw
                // and paid for, so the card, the order fan and the review reveal all quote the same one.
                if (_p.Review == null) { _p.EstMid = shown.Key; _p.EstWidth = shown.Value; }
                Sfx.Thump();
                Session.Changed();
                if (_p.LaunchWeek >= 0)
                {
                    // stock was already waiting, so it went on sale at once: hand its launch events to the
                    // usual handlers now (Tick would clear them unread)
                    _shell.CloseModal(_card);
                    var evs = _g.Events.GetRange(seen, _g.Events.Count - seen);
                    _g.Events.RemoveRange(seen, evs.Count);
                    Flows.HandleEvents(_shell, evs);
                    return;
                }
                if (_p.Batches.Count == 0 && _p.Stock == 0) { AskForBatch(); return; }
                int arrive = int.MaxValue;
                foreach (var b in _p.Batches) arrive = Math.Min(arrive, b.ArrivalWeek);
                _shell.CloseModal(_card);
                _shell.Toast("Launch set: the " + _p.Name + " goes on sale " + Game.DateString(Math.Max(arrive, _p.ReadyWeek)) + " at " + Game.Money(_price) + ".", Theme.Lime, IconKind.Products, () => Flows.OpenProduct?.Invoke(_shell, _p.Id));
            }

            /// <summary>The launch is committed but nothing is on order: offer the order modal.</summary>
            private void AskForBatch()
            {
                _root.Clear();
                if (_sheet)
                {
                    var cancel = ProductsUi.SheetButton(_card, "Cancel");
                    if (cancel != null) cancel.style.display = DisplayStyle.None;
                    if (_launch != null) _launch.style.display = DisplayStyle.None;
                }
                var c = Kit.Col(16);
                c.style.alignItems = Align.Center;
                c.style.paddingTop = 24; c.style.paddingBottom = 12;
                var stamp = Kit.Display("LAUNCH SET", Theme.FsTitle, Theme.Lime, true);
                c.Add(stamp);
                Tween.PopIn(stamp, 0.35f);
                var t = Kit.Text("The " + _p.Name + " launches at " + Game.Money(_price) + " with the " + Defs.Venues[_venue].Name + ". There is no batch on order, so nothing can reach the shelves yet. A 10k batch takes " + _g.LeadTime(10000, false) + " weeks" + (_p.Stage == (int)ProductStage.Prototyping ? " and lands no earlier than the prototype (" + Game.DateString(_p.ReadyWeek) + ")" : "") + ".", Theme.Fs, Theme.TextDim);
                t.style.maxWidth = 760; t.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(t);
                var row = Kit.Row(12);
                row.style.flexWrap = Wrap.Wrap; row.style.justifyContent = Justify.Center;
                row.Add(Kit.Button("Later", () => _shell.CloseModal(_card), Kit.BtnKind.Ghost));
                row.Add(Kit.Button("Order the first batch", () => { _shell.CloseModal(_card); Flows.OpenOrder?.Invoke(_shell, _p.Id); }, Kit.BtnKind.Primary));
                c.Add(row);
                _root.Add(c);
                Tween.FadeIn(c, 0.25f);
            }
        }
    }
}
