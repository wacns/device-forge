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
    /// One player product on the Products screen (§13.2 PRODUCTS): thumbnail, stage, price and band,
    /// frozen review against live shelf appeal, weekly sparkline, stock runway with incoming batches,
    /// revenue and awareness, and the actions. Built once; numbers update in place each refresh so an
    /// open price or marketing drawer survives the weekly tick.
    /// </summary>
    public sealed class ProductCard
    {
        public readonly int Id;
        public readonly VisualElement Root;
        private readonly Shell _shell;
        private string _sig = "";
        private int _drawer;            // 0 none, 1 price, 2 marketing
        private bool _built;

        // live parts
        private Label _price, _priceBand, _review, _shelf, _lastWeek, _peak, _revenue, _units, _aware, _wos, _stockLine, _protoLine, _hint;
        private LineChart _spark;
        private ProductStockRunway _runway;
        private Kit.Bar _awareBar, _protoBar;
        private VisualElement _incoming, _drawerHost;
        private double _shownRevenue = -1;
        private long _shownUnits = -1;
        private float _shownA;

        private static Game G { get { return Session.G; } }

        public ProductCard(int id, Shell shell)
        {
            Id = id;
            _shell = shell;
            Root = Kit.Card(16);
            Root.AddToClassList("df-card--hover");
            Root.style.backgroundColor = Theme.Panel;
            Root.RegisterCallback<ClickEvent>(e =>
            {
                if (Session.SelectedProductId == Id) return;
                Session.SelectedProductId = Id;
                Sfx.Click();
                ProductsScreen.Current?.SelectionChanged();
            });
        }

        public Product P { get { return G?.ProductById(Id); } }

        private string Signature(Product p)
        {
            return p.Stage + "|" + p.LaunchCommitted + "|" + p.Batches.Count + "|" + (p.Review != null) + "|" + _drawer;
        }

        public void SetSelected(bool on) { Root.EnableInClassList("df-card--selected", on); }

        /// <summary>Rebuilds when the stage or structure changed, else updates the numbers in place.</summary>
        public void Sync()
        {
            var p = P;
            if (p == null) return;
            string sig = Signature(p);
            if (!_built || sig != _sig) { _sig = sig; Build(p); _built = true; }
            Update(p);
        }

        // ---------------------------------------------------------------- build

        private void Build(Product p)
        {
            Root.Clear();
            _price = _priceBand = _review = _shelf = _lastWeek = _peak = _revenue = _units = _aware = _wos = _stockLine = _protoLine = _hint = null;
            _spark = null; _runway = null; _awareBar = null; _protoBar = null; _incoming = null; _drawerHost = null;
            _shownRevenue = -1; _shownUnits = -1; _shownA = 0;
            var stage = (ProductStage)p.Stage;
            if (stage == ProductStage.Discontinued) { BuildRetired(p); return; }

            var top = Kit.Row(16, Align.FlexStart);
            top.Add(ProductThumb.Make(p.Design, 92, 128));
            var info = Kit.Col(6);
            info.style.flexGrow = 1; info.style.flexShrink = 1;

            var head = Kit.Row(10);
            head.Add(Kit.Display(p.Name, Theme.FsBig, Theme.Text, true));
            head.Add(Kit.Chip(ProductsUi.StageName(p.Stage), ProductsUi.StageColor(p.Stage)));
            head.Add(Kit.Spacer());
            _price = ProductsUi.Num("", Theme.FsBig);
            Kit.Tip(_price, () => PriceTip(P));
            head.Add(_price);
            info.Add(head);

            var sub = Kit.Row(8);
            _priceBand = Kit.Dim("");
            sub.Add(_priceBand);
            info.Add(sub);

            var rate = Kit.Row(14);
            _review = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _shelf = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            rate.Add(_review);
            rate.Add(_shelf);
            Kit.Tip(_review, () => ReviewTip(P));
            Kit.Tip(_shelf, () => ShelfTip(P));
            info.Add(rate);

            if (stage == ProductStage.OnSale || stage == ProductStage.Clearance)
            {
                var sales = Kit.Row(14);
                _spark = new LineChart { Color = Theme.Company(G.S.CompanyColor), LineWidth = 2, Min = 0 };
                _spark.style.width = 200; _spark.style.height = 40;
                Kit.Tip(_spark, () => SparkTip(P));
                sales.Add(_spark);
                var sc = Kit.Col(0);
                _lastWeek = ProductsUi.Num("", Theme.Fs);
                _peak = Kit.Dim("", Theme.FsTiny);
                sc.Add(_lastWeek); sc.Add(_peak);
                Kit.Tip(sc, () => SparkTip(P));
                sales.Add(sc);
                info.Add(sales);
            }
            top.Add(info);
            Root.Add(top);

            if (stage == ProductStage.Prototyping)
            {
                var pr = Kit.Col(6);
                pr.style.marginTop = 12;
                _protoLine = Kit.Text("", Theme.FsSmall, Theme.TextDim);
                pr.Add(_protoLine);
                _protoBar = new Kit.Bar(Theme.Blue, 6);
                pr.Add(_protoBar);
                Kit.Tip(pr, () => ProtoTip(P));
                Root.Add(pr);
            }

            if (stage == ProductStage.OnSale || stage == ProductStage.Clearance)
            {
                var stats = Kit.Row(22);
                stats.style.marginTop = 14;
                _revenue = ProductsUi.Num("", Theme.Fs);
                stats.Add(ProductsUi.KV("Revenue to date", _revenue, () => RevenueTip(P)));
                _units = ProductsUi.Num("", Theme.Fs);
                stats.Add(ProductsUi.KV("Units sold", _units, () => UnitsTip(P)));
                var aw = Kit.Col(4);
                aw.Add(Kit.Caps("Awareness"));
                var awRow = Kit.Row(8);
                _aware = ProductsUi.Num("", Theme.Fs);
                _aware.style.minWidth = 48;
                _awareBar = new Kit.Bar(Theme.Company(G.S.CompanyColor), 6);
                _awareBar.style.width = 90;
                awRow.Add(_aware); awRow.Add(_awareBar);
                aw.Add(awRow);
                Kit.Tip(aw, () => AwareTip(P));
                stats.Add(aw);
                Root.Add(stats);
            }

            // stock and incoming
            if (stage != ProductStage.Prototyping || p.Batches.Count > 0)
            {
                var st = Kit.Col(6);
                st.style.marginTop = 14;
                var sl = Kit.Row(10);
                sl.Add(Kit.Caps("Stock"));
                _stockLine = Kit.Text("", Theme.FsSmall);
                sl.Add(_stockLine);
                sl.Add(Kit.Spacer());
                _wos = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                sl.Add(_wos);
                Kit.Tip(sl, () => StockTip(P));
                st.Add(sl);
                if (stage == ProductStage.OnSale || stage == ProductStage.Clearance)
                {
                    _runway = new ProductStockRunway();
                    Kit.Tip(_runway, () => RunwayTip(P));
                    st.Add(_runway);
                    _runway.Animate();
                }
                _incoming = Kit.Col(2);
                st.Add(_incoming);
                Root.Add(st);
            }

            _hint = Kit.Text("", Theme.FsSmall, Theme.Warn);
            _hint.style.marginTop = 10;
            _hint.style.display = DisplayStyle.None;
            Root.Add(_hint);

            Root.Add(Actions(p));
            _drawerHost = new VisualElement();
            Root.Add(_drawerHost);
            if (_drawer == 1) _drawerHost.Add(PriceDrawer(p));
            if (_drawer == 2) _drawerHost.Add(MarketingDrawer(p));
        }

        private void BuildRetired(Product p)
        {
            var row = Kit.Row(14);
            row.Add(ProductThumb.Make(p.Design, 40, 56));
            var c = Kit.Col(2);
            var h = Kit.Row(10);
            h.Add(Kit.Display(p.Name, Theme.Fs, Theme.TextDim, true));
            h.Add(Kit.Chip("Discontinued", Theme.TextFaint));
            c.Add(h);
            string when = p.LaunchWeek >= 0 ? "Launched " + Game.DateString(p.LaunchWeek) + " · " + p.Weekly.Count + " weeks on sale" : "Never went on sale";
            c.Add(Kit.Dim(when, Theme.FsTiny));
            row.Add(c);
            row.Add(Kit.Spacer());
            var u = ProductsUi.Num(Game.Units(p.Units) + " units", Theme.FsSmall, Theme.TextDim);
            row.Add(u);
            var rv = ProductsUi.Num(Game.Money(p.Revenue), Theme.FsSmall, Theme.TextDim);
            Kit.Tip(rv, () => "Lifetime revenue after the 25% retail cut.");
            row.Add(rv);
            if (p.Review != null)
            {
                var r = ProductsUi.Num(p.Review.R.ToString("0.0"), Theme.Fs, Theme.RatingColor(p.Review.R));
                Kit.Tip(r, () => "Launch review " + p.Review.R.ToString("0.0") + ". Open the reviews for the full breakdown.");
                r.RegisterCallback<ClickEvent>(_ => Flows.OpenReview?.Invoke(_shell, p.Id));
                row.Add(r);
            }
            Root.Add(row);
        }

        private VisualElement Actions(Product p)
        {
            var stage = (ProductStage)p.Stage;
            var row = Kit.Row(8);
            row.style.marginTop = 14;
            row.style.flexWrap = Wrap.Wrap;
            if (stage == ProductStage.Ready && !p.LaunchCommitted)
            {
                var big = Kit.Button("Plan the launch", () => Flows.OpenLaunch?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                big.style.flexGrow = 1; big.style.height = 48; big.style.fontSize = 20;
                row.Add(big);
                row.Add(Kit.Button(p.Batches.Count == 0 ? "Order first batch" : "Order more", () => Flows.OpenOrder?.Invoke(_shell, Id)));
                Pulse(big);
                return row;
            }
            if (stage == ProductStage.Prototyping || stage == ProductStage.Ready)
            {
                if (!p.LaunchCommitted)
                {
                    var plan = Kit.Button("Plan the launch early", () => Flows.OpenLaunch?.Invoke(_shell, Id));
                    Kit.Tip(plan, () => "You can commit price, venue and marketing now. The product goes on sale the week the prototype is done and its first batch has landed.");
                    row.Add(plan);
                }
                else
                {
                    var set = Kit.Chip("Launch committed · " + Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].Name, Theme.Lime);
                    Kit.Tip(set, () => "The venue is booked and paid. Price and marketing can be changed once it is on sale.");
                    row.Add(set);
                }
                var order = Kit.Button(p.Batches.Count == 0 ? "Order first batch" : "Order more", () => Flows.OpenOrder?.Invoke(_shell, Id), p.Batches.Count == 0 && p.LaunchCommitted ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
                row.Add(order);
                row.Add(Kit.Spacer());
                row.Add(Kit.Button("Details", () => Select(), Kit.BtnKind.Ghost, true));
                return row;
            }
            // on sale or clearance
            if (stage == ProductStage.OnSale)
            {
                var restock = Kit.Button("Restock", () => Flows.OpenOrder?.Invoke(_shell, Id), Kit.BtnKind.Normal, true);
                Kit.Tip(restock, () => "Order another batch: " + G.LeadTime(10000, false) + " weeks to arrive at 10k units. Count backwards from the weeks of stock left.");
                row.Add(restock);
            }
            row.Add(DrawerButton("Change price", 1));
            if (stage == ProductStage.OnSale) row.Add(DrawerButton("Marketing", 2));
            var rev = Kit.Button("Reviews", () => Flows.OpenReview?.Invoke(_shell, Id), Kit.BtnKind.Normal, true);
            rev.SetEnabled(Flows.OpenReview != null && p.Review != null);
            row.Add(rev);
            row.Add(Kit.Spacer());
            if (stage == ProductStage.OnSale)
            {
                var retire = Kit.Button("Clear out", () => ConfirmRetire(), Kit.BtnKind.Danger, true);
                Kit.Tip(retire, () => "Move it to clearance (or retire it at once if no stock is left). No more restocks; it retires when the last unit sells.");
                row.Add(retire);
            }
            return row;
        }

        private Button DrawerButton(string text, int which)
        {
            Button b = null;
            b = Kit.Button(text, () =>
            {
                _drawer = _drawer == which ? 0 : which;
                Sync();
            }, Kit.BtnKind.Normal, true);
            if (_drawer == which) b.AddToClassList("df-btn--selected");
            return b;
        }

        private void Select()
        {
            Session.SelectedProductId = Id;
            ProductsScreen.Current?.SelectionChanged();
        }

        private static void Pulse(VisualElement e)
        {
            e.schedule.Execute(() => { if (e.panel != null) Tween.Pulse(e, 0.03f, 0.6f); }).Every(4000);
        }

        // ---------------------------------------------------------------- update

        private void Update(Product p)
        {
            var g = G;
            var stage = (ProductStage)p.Stage;
            if (stage == ProductStage.Discontinued) return;
            if (_price != null) _price.text = Game.Money(p.Price);
            if (_priceBand != null)
            {
                var band = p.LaunchWeek >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
                double margin = p.Price * (1 - Defs.ChannelCut) - p.UnitCost;
                _priceBand.text = Defs.BandNames[band] + (p.LaunchWeek >= 0 ? "" : " (planned)") + " · unit cost " + Game.Money(p.UnitCost) + " · margin " + Game.Money(margin) + " a unit";
                _priceBand.style.color = margin < 0 ? Theme.Red : Theme.TextDim;
            }
            if (p.Review != null)
            {
                _review.text = "Review " + p.Review.R.ToString("0.0") + " (frozen)";
                _review.style.color = Theme.RatingColor(p.Review.R);
                _shelf.text = "· Shelf appeal " + p.Reff.ToString("0.0") + " (live)";
                _shelf.style.color = Theme.RatingColor(p.Reff);
            }
            else if (_review != null)
            {
                var est = ProductsMath.Estimate(g, p, p.Price);
                double mid = p.LaunchCommitted ? p.EstMid : est.Key, w = p.LaunchCommitted ? p.EstWidth : est.Value;
                _review.text = "Focus group " + (mid - w).ToString("0.0") + "–" + (mid + w).ToString("0.0");
                _review.style.color = Theme.RatingColor(mid);
                _shelf.text = p.LaunchCommitted ? "· Launch committed" : "· Not launched";
                _shelf.style.color = p.LaunchCommitted ? Theme.Lime : Theme.TextDim;
            }

            if (_spark != null)
            {
                var vals = new List<float>();
                for (int i = Math.Max(0, p.Weekly.Count - 26); i < p.Weekly.Count; i++) vals.Add(p.Weekly[i]);
                if (vals.Count == 1) vals.Insert(0, 0);
                if (vals.Count >= 2) _spark.Set(vals);
                int last = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                _lastWeek.text = Game.Units(last) + " last week";
                _peak.text = p.PeakUnits > 0 ? "peak " + Game.Units(p.PeakUnits) + " · " + Game.DateString(p.PeakWeek) : "first week on sale";
            }
            if (_revenue != null)
            {
                if (Math.Abs(_shownRevenue - p.Revenue) > 0.5)
                {
                    double from = _shownRevenue < 0 ? 0 : _shownRevenue;
                    _shownRevenue = p.Revenue;
                    Tween.Count(_revenue, from, p.Revenue, v => Game.Money(v), _revenue);
                }
                if (_shownUnits != p.Units)
                {
                    double from = _shownUnits < 0 ? 0 : _shownUnits;
                    _shownUnits = p.Units;
                    Tween.Count(_units, from, p.Units, v => Game.Units(v), _units);
                }
                _aware.text = ProductsMath.Pct(p.A, "0");
                float to = (float)p.A, fromA = _shownA;
                if (Mathf.Abs(to - fromA) > 0.0005f)
                {
                    _shownA = to;
                    var bar = _awareBar;
                    Tween.To(0.5f, k => bar.SetValue(Mathf.Lerp(fromA, to, k)), Tween.OutCubic, null, 0, bar);
                }
            }
            if (_protoBar != null)
            {
                int total = Math.Max(1, p.ReadyWeek - p.CreatedWeek);
                int left = Math.Max(0, p.ReadyWeek - g.S.Week);
                _protoBar.SetValue(1f - left / (float)total);
                _protoLine.text = left > 0
                    ? "Prototype powers on in " + left + (left == 1 ? " week" : " weeks") + " (" + Game.DateString(p.ReadyWeek) + ")"
                    : "Prototype powers on this week";
            }
            if (_stockLine != null)
            {
                double wos = g.WeeksOfStock(p);
                bool selling = stage == ProductStage.OnSale || stage == ProductStage.Clearance;
                _stockLine.text = Game.Units(p.Stock) + " units" + (p.BulkReserved > 0 ? " (" + Game.Units(p.BulkReserved) + " promised to a bulk order)" : "");
                if (!selling) { _wos.text = p.Stock > 0 ? "waiting for launch" : "nothing landed yet"; _wos.style.color = Theme.TextDim; }
                else if (p.Stock <= 0) { _wos.text = "SOLD OUT"; _wos.style.color = Theme.Red; }
                else if (wos >= 99) { _wos.text = "no sales yet"; _wos.style.color = Theme.TextDim; }
                else { _wos.text = wos.ToString("0.0") + " weeks of stock"; _wos.style.color = wos < 2 ? Theme.Red : wos < 4 ? Theme.Warn : Theme.Text; }
                if (_runway != null)
                {
                    _runway.Stock = Math.Max(0, p.Stock - p.BulkReserved);
                    _runway.WeeklyRate = Math.Max(1, g.AvgUnits(p, 4));
                    _runway.Incoming.Clear();
                    foreach (var b in p.Batches) _runway.Incoming.Add(new KeyValuePair<double, int>(Math.Max(0, b.ArrivalWeek - g.S.Week), b.Units));
                    _runway.Redraw();
                }
                _incoming.Clear();
                var bs = new List<Batch>(p.Batches);
                bs.Sort((a, b) => a.ArrivalWeek.CompareTo(b.ArrivalWeek));
                foreach (var b in bs)
                {
                    int inW = Math.Max(0, b.ArrivalWeek - g.S.Week);
                    var r = Kit.Row(8);
                    r.Add(Kit.Dot(Theme.Amber, 7));
                    var l = Kit.Text(Game.Units(b.Units) + (b.Rush ? " (rush)" : "") + " arriving " + Game.DateString(b.ArrivalWeek) + (inW > 0 ? ", in " + inW + (inW == 1 ? " week" : " weeks") : ", this week"), Theme.FsSmall, Theme.TextDim);
                    r.Add(l);
                    var batch = b;
                    Kit.Tip(r, () => "Ordered " + Game.DateString(batch.OrderWeek) + " at " + Game.Money(batch.UnitCost) + " a unit. " + Game.Money(batch.Remaining) + " (70%) is paid when it lands.");
                    _incoming.Add(r);
                }
            }
            if (_hint != null)
            {
                string h = Hint(g, p);
                _hint.text = h ?? "";
                _hint.style.display = h != null ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>The one thing that most needs the player on this card, if anything.</summary>
        private static string Hint(Game g, Product p)
        {
            var stage = (ProductStage)p.Stage;
            if ((stage == ProductStage.Prototyping || stage == ProductStage.Ready) && p.LaunchCommitted && p.Batches.Count == 0 && p.Stock == 0)
                return "Launch is committed but no batch is ordered: it only goes on sale when stock lands.";
            if (stage == ProductStage.OnSale)
            {
                double wos = g.WeeksOfStock(p);
                int lead = g.LeadTime(10000, false);
                if (p.Batches.Count == 0 && wos < lead && wos < 99)
                    return "Stock runs out in " + wos.ToString("0.0") + " weeks and a new batch takes " + lead + ". Reorder now or the shelf goes empty.";
                if (SuggestRetire(p)) return "Sales have stayed under 5% of the peak for 6 weeks. Consider clearing it out.";
            }
            return null;
        }

        public static bool SuggestRetire(Product p)
        {
            if (p.PeakUnits <= 0 || p.Weekly.Count < 8) return false;
            for (int i = p.Weekly.Count - 6; i < p.Weekly.Count; i++) if (p.Weekly[i] >= 0.05 * p.PeakUnits) return false;
            return true;
        }

        // ---------------------------------------------------------------- drawers

        private VisualElement DrawerFrame(string title)
        {
            var d = Kit.Col(10);
            d.style.marginTop = 12;
            d.style.backgroundColor = Theme.Raised;
            Kit.Radius(d, 10);
            Kit.Pad(d, 14);
            d.Add(Kit.Caps(title, Theme.Amber));
            Tween.FadeIn(d, 0.2f);
            return d;
        }

        private VisualElement PriceDrawer(Product p)
        {
            var g = G;
            var d = DrawerFrame("Change price");
            var row = Kit.Row(10);
            row.Add(Kit.Display("$", Theme.FsBig, Theme.TextDim));
            var field = new TextField { value = p.Price.ToString("0") };
            field.AddToClassList("df-field");
            field.style.width = 120;
            row.Add(field);
            double[] steps = { -0.10, -0.05, 0.05, 0.10 };
            foreach (var s in steps)
            {
                double st = s;
                row.Add(Kit.Button((st > 0 ? "+" : "−") + Math.Abs(st * 100).ToString("0") + "%", () =>
                {
                    double v; if (!double.TryParse(field.value, out v)) v = p.Price;
                    field.value = Math.Max(1, Math.Round(v * (1 + st))).ToString("0");
                }, Kit.BtnKind.Ghost, true));
            }
            d.Add(row);
            var effect = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            var warn = Kit.Text("", Theme.FsSmall, Theme.Warn);
            d.Add(effect);
            d.Add(warn);
            void Preview()
            {
                double v;
                if (!double.TryParse(field.value, out v) || v <= 0) { effect.text = "Type a price in dollars."; warn.text = ""; return; }
                double now = ProductsMath.UnitsAtPrice(g, p, p.Price);
                double then = ProductsMath.UnitsAtPrice(g, p, v);
                double du = now > 0 ? then / now - 1 : 0;
                double margin = v * (1 - Defs.ChannelCut) - p.UnitCost;
                double profitNow = now * (p.Price * (1 - Defs.ChannelCut) - p.UnitCost), profitThen = then * margin;
                effect.text = "About " + ProductsMath.Signed(du * 100, "0") + "% units a week (" + Game.Units(then) + "), margin " + Game.Money(margin) + " a unit, gross profit " + Game.Money(profitThen) + " a week (now " + Game.Money(profitNow) + ").";
                bool penalty = g.OnSale(p) && p.Stage != (int)ProductStage.Clearance && v < p.Price * 0.8 && g.S.Week - p.LastCutWeek < 8;
                if (p.Stage == (int)ProductStage.Clearance) warn.text = "Clearance: price cuts carry no loyalty penalty.";
                else if (penalty) warn.text = "A cut of more than 20% within 8 weeks of the last cut costs brand loyalty in " + Defs.BandNames[p.Band] + " (−0.03). Buyers who paid full price notice.";
                else if (v < p.Price * 0.8) warn.text = "A cut of more than 20% is safe now, but another cut within 8 weeks would cost loyalty (−0.03).";
                else if (margin < 0) warn.text = "Below cost: every unit sold loses " + Game.Money(-margin) + ".";
                else warn.text = "";
                warn.style.color = penalty || margin < 0 ? Theme.Red : Theme.Warn;
            }
            field.RegisterValueChangedCallback(_ => Preview());
            Preview();
            var btns = Kit.Row(10);
            btns.Add(Kit.Dim("Price changes apply from next week. The band stays " + Defs.BandNames[p.Band] + " (set at launch).", Theme.FsTiny));
            btns.Add(Kit.Spacer());
            btns.Add(Kit.Button("Cancel", () => { _drawer = 0; Sync(); }, Kit.BtnKind.Ghost, true));
            btns.Add(Kit.Button("Set price", () =>
            {
                double v;
                if (!double.TryParse(field.value, out v) || v <= 0) { Sfx.Error(); Tween.Shake(field); return; }
                v = Math.Round(v);
                double old = p.Price;
                g.SetPrice(Id, v);
                Sfx.Thump();
                _drawer = 0;
                Session.Changed();
                _shell.Toast("The " + p.Name + " now sells at " + Game.Money(v) + " (was " + Game.Money(old) + ")", Theme.Amber, IconKind.Products);
            }, Kit.BtnKind.Primary, true));
            d.Add(btns);
            return d;
        }

        private VisualElement MarketingDrawer(Product p)
        {
            var g = G;
            var d = DrawerFrame("Marketing per week");
            double demand = ProductsMath.Demand(p.Band, g.S.Week);
            double max = Math.Max(20000, Math.Ceiling(ProductsMath.SaturationSpend(demand) / 5000) * 5000);
            var top = Kit.Row(12);
            var spend = ProductsUi.Num(Game.Money(p.Marketing) + " a week", Theme.FsBig, Theme.Amber);
            top.Add(spend);
            top.Add(Kit.Spacer());
            var reach = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            top.Add(reach);
            d.Add(top);
            var curve = new ProductMarketingCurve { Demand = demand, Spend = p.Marketing, Max = max };
            Kit.Tip(curve, () => "Reach a week from marketing: p = 4% × (1 − e^(−M / (0.30 × D))), with D = " + Game.Units(demand) + " " + Defs.BandNames[p.Band] + " buyers a week. It saturates: the dashed line is the 4% ceiling.");
            d.Add(curve);
            var next = Kit.Text("", Theme.FsSmall, Theme.Text);
            void Paint(double m)
            {
                spend.text = Game.Money(m) + " a week";
                curve.Spend = m; curve.Redraw();
                double pm = ProductsMath.PMkt(m, demand);
                reach.text = "+" + ProductsMath.Pct(pm, "0.00") + " reach a week (ceiling 4%)";
                double nk = ProductsMath.NextThousand(m, demand);
                next.text = "Next $1k a week buys +" + ProductsMath.Pct(nk, "0.00") + " reach a week." + (nk < 0.0005 ? " Little left to gain here." : "");
            }
            var slider = Kit.Slider(0, (float)max, (float)p.Marketing, v =>
            {
                double m = Math.Round(v / 500) * 500;
                g.SetMarketing(Id, m);
                Paint(m);
            });
            slider.RegisterCallback<PointerUpEvent>(_ => Session.Changed(), TrickleDown.TrickleDown);
            d.Add(slider);
            d.Add(next);
            d.Add(Kit.Dim("Marketing is paid every week the product is on sale. After 26 weeks on sale any spend also halves awareness decay.", Theme.FsTiny));
            Paint(p.Marketing);
            var btns = Kit.Row(10);
            btns.Add(Kit.Spacer());
            btns.Add(Kit.Button("Done", () => { _drawer = 0; Session.Changed(); Sync(); }, Kit.BtnKind.Primary, true));
            d.Add(btns);
            return d;
        }

        private void ConfirmRetire()
        {
            var p = P;
            if (p == null) return;
            double deposits = 0; int units = 0;
            foreach (var b in p.Batches) { deposits += b.UnitCost * b.Units - b.Remaining; units += b.Units; }
            string body = p.Stock > 0
                ? "The " + p.Name + " moves to clearance: no more restocks, marketing stops, and price cuts carry no loyalty penalty. It retires when the last of its " + Game.Units(p.Stock) + " units sells."
                : "The " + p.Name + " has no stock left, so it retires at once.";
            if (p.Batches.Count > 0) body += " The " + Game.Units(units) + " units on order are cancelled and their deposits (" + Game.Money(deposits) + ") are lost.";
            body += " This cannot be undone.";
            ProductsUi.Confirm(_shell, "Clear out the " + p.Name + "?", body, p.Stock > 0 ? "Move to clearance" : "Retire it", () =>
            {
                G.Discontinue(Id);
                Sfx.Stamp();
                _drawer = 0;
                Session.Changed();
            });
        }

        // ---------------------------------------------------------------- tips

        private static string PriceTip(Product p)
        {
            if (p == null) return "";
            var g = G;
            int band = p.LaunchWeek >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
            double lo = Market.Lo((Band)band, g.Year), hi = Market.Hi((Band)band, g.Year);
            string range = double.IsInfinity(hi) ? Game.Money(lo) + " and up" : Game.Money(lo) + "–" + Game.Money(Math.Floor(hi));
            return "Shelf price " + Game.Money(p.Price) + ". " + Defs.BandNames[band] + " is " + range + " this year; reference price " + Game.Money(Market.Ref((Band)band, g.Year)) + ". You keep 75% after the retail cut: " + Game.Money(p.Price * 0.75) + " a unit.";
        }

        private static string ReviewTip(Product p)
        {
            if (p == null) return "";
            if (p.Review == null)
            {
                return p.LaunchCommitted
                    ? "The focus group's range at the committed price. The real review is written the week it goes on sale."
                    : "What a free focus group expects at the planned price. Narrow it in the launch plan.";
            }
            var r = p.Review;
            return "The launch review, frozen: 5.5 " + ProductFmt.S2(r.Q) + " quality " + ProductFmt.S2(r.V) + " value " + ProductFmt.S2(r.F) + " dealbreakers " + ProductFmt.S2(r.M) + " must-haves " + ProductFmt.S2(r.I) + " innovation " + ProductFmt.S2(r.C) + " context = " + r.R.ToString("0.0") + ".";
        }

        private static string ShelfTip(Product p)
        {
            if (p == null || p.Review == null) return "";
            double q, v, m;
            ProductsMath.ShelfTerms(G, p, out q, out v, out m);
            return "What buyers see this week. Quality, value and must-haves are re-judged against today's " + Defs.BandNames[p.Band] + " shelf (Q " + ProductFmt.S2(q) + " was " + ProductFmt.S2(p.Review.Q) + ", V " + ProductFmt.S2(v) + " was " + ProductFmt.S2(p.Review.V) + ", M " + ProductFmt.S2(m) + " was " + ProductFmt.S2(p.Review.M) + "); the rest stays as reviewed, without brand loyalty, which counts separately.";
        }

        private static string SparkTip(Product p)
        {
            if (p == null) return "";
            return "Units sold each week, last " + Math.Min(26, p.Weekly.Count) + " weeks. Average of the last 4: " + Game.Units(G.AvgUnits(p, 4)) + " a week. Units = segment demand × share, limited by stock.";
        }

        private static string RevenueTip(Product p) { return p == null ? "" : "Units × price × 0.75 (the shop keeps 25%). " + Game.Units(p.Units) + " units since " + Game.DateString(Math.Max(0, p.LaunchWeek)) + "."; }

        private static string UnitsTip(Product p) { return p == null ? "" : "Units sold since launch. Peak week " + Game.Units(p.PeakUnits) + "."; }

        private static string AwareTip(Product p)
        {
            if (p == null) return "";
            var g = G;
            double D = ProductsMath.Demand(p.Band, g.S.Week);
            int age = g.S.Week - p.LaunchWeek;
            double pl = age < 4 ? Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].P : 0;
            double pm = ProductsMath.PMkt(p.Marketing, D);
            double q = 0.02 * Math.Max(0, p.Reff - 4);
            return "The share of " + Defs.BandNames[p.Band] + " buyers who know the " + p.Name + ". Each week it gains (push + word of mouth × A) × (1 − A): launch push " + ProductsMath.Pct(pl, "0.0") + ", marketing " + ProductsMath.Pct(pm, "0.00") + ", base 0.5%, word of mouth q = 0.02 × (shelf appeal − 4) = " + q.ToString("0.000") + (p.StockOutWeeks > 0 ? " (cut 30% by a stock-out)" : "") + "." + (age > 26 ? " After 26 weeks it also fades " + (p.Marketing > 0 ? "0.75%" : "1.5%") + " a week." : "");
        }

        private static string StockTip(Product p)
        {
            if (p == null) return "";
            return "Weeks of stock = stock ÷ the average of the last 4 weeks of sales. Holding costs 0.5% of the stock's value a week (" + Game.Money(p.Stock * p.UnitCost * Defs.HoldingPerWeek) + "). A new 10k batch takes " + G.LeadTime(10000, false) + " weeks.";
        }

        private static string RunwayTip(Product p)
        {
            if (p == null) return "";
            return "The stock runway over the next 16 weeks at the current sales rate. Diamonds are batches landing; red hatching is an empty shelf. Ticks every 4 weeks.";
        }

        private static string ProtoTip(Product p)
        {
            if (p == null) return "";
            return "Prototype time: 3 weeks, +1 for each part tier the company has never shipped, +2 for the company's first prototype. A batch ordered now lands when the prototype is done at the earliest.";
        }
    }
}
