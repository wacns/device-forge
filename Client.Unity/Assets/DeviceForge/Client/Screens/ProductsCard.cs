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
            Kit.Hit(Root);
            Root.RegisterCallback<ClickEvent>(e =>
            {
                if (Kit.ConsumeSwallow(Root)) return;
                if (ProductsScreen.CompactFrame) for (var t = e.target as VisualElement; t != null && t != Root; t = t.parent) if (t is Button || t.ClassListContains("df-hit")) return;   // a button inside the card
                if (Session.SelectedProductId == Id) { if (ProductsScreen.CompactFrame) ProductsScreen.Current?.SelectionChanged(); return; }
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

            bool cf = ProductsScreen.CompactFrame;
            var top = Kit.Row(16, Align.FlexStart);
            top.Add(cf ? ProductThumb.Make(p.Design, 44, 62) : ProductThumb.Make(p.Design, 92, 128));
            var info = Kit.Col(6);
            info.style.flexGrow = 1; info.style.flexShrink = 1;

            var head = Kit.Row(10);
            var nameL = Kit.Display(p.Name, Theme.FsBig, Theme.Text, true);
            nameL.style.flexShrink = 1; nameL.style.overflow = Overflow.Hidden; nameL.style.textOverflow = TextOverflow.Ellipsis; nameL.style.whiteSpace = WhiteSpace.NoWrap;
            head.Add(nameL);
            if (!cf) head.Add(Kit.Chip(ProductsUi.StageName(p.Stage), ProductsUi.StageColor(p.Stage)));
            head.Add(Kit.Spacer());
            _price = ProductsUi.Num("", Theme.FsBig);
            CardTip(_price, () => PriceTip(P));
            head.Add(_price);
            info.Add(head);

            var sub = Kit.Row(8);
            _priceBand = Kit.Dim("");
            _priceBand.style.flexShrink = 1;
            sub.Add(_priceBand);
            info.Add(sub);

            var rate = Kit.Row(14);
            rate.style.flexWrap = Wrap.Wrap;
            _review = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _shelf = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            rate.Add(_review);
            rate.Add(_shelf);
            CardTip(_review, () => ReviewTip(P));
            CardTip(_shelf, () => ShelfTip(P));
            info.Add(rate);

            if (stage == ProductStage.OnSale || stage == ProductStage.Clearance)
            {
                var sales = Kit.Row(14);
                _spark = new LineChart { Color = Theme.Company(G.S.CompanyColor), LineWidth = 2, Min = 0 };
                if (cf) { _spark.style.flexGrow = 1; _spark.style.minWidth = 80; _spark.style.height = 32; }
                else { _spark.style.width = 200; _spark.style.height = 40; }
                CardTip(_spark, () => SparkTip(P));
                sales.Add(_spark);
                var sc = Kit.Col(0);
                _lastWeek = ProductsUi.Num("", Theme.Fs);
                _peak = Kit.Dim("", Theme.FsTiny);
                sc.Add(_lastWeek); sc.Add(_peak);
                CardTip(sc, () => SparkTip(P));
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
                CardTip(pr, () => ProtoTip(P));
                Root.Add(pr);
            }

            // phone: revenue, units and awareness live in the detail beside the list, so Restock stays on the screen
            if (!cf && (stage == ProductStage.OnSale || stage == ProductStage.Clearance))
            {
                var stats = ProductsUi.Flow(22);
                stats.style.marginTop = 14;
                _revenue = ProductsUi.Num("", Theme.Fs);
                stats.Add(ProductsUi.KV("Revenue to date", _revenue, Layout.Touch ? null : (Func<string>)(() => RevenueTip(P))));
                _units = ProductsUi.Num("", Theme.Fs);
                stats.Add(ProductsUi.KV("Units sold", _units, Layout.Touch ? null : (Func<string>)(() => UnitsTip(P))));
                var aw = Kit.Col(4);
                aw.Add(Kit.Caps("Awareness"));
                var awRow = Kit.Row(8);
                _aware = ProductsUi.Num("", Theme.Fs);
                _aware.style.minWidth = 48;
                _awareBar = new Kit.Bar(Theme.Company(G.S.CompanyColor), 6);
                _awareBar.style.width = 90;
                awRow.Add(_aware); awRow.Add(_awareBar);
                aw.Add(awRow);
                CardTip(aw, () => AwareTip(P));
                stats.Add(aw);
                Root.Add(stats);
            }

            // stock and incoming
            if (stage != ProductStage.Prototyping || p.Batches.Count > 0)
            {
                var st = Kit.Col(6);
                st.style.marginTop = cf ? 8 : 14;
                var sl = Kit.Row(10);
                sl.Add(Kit.Caps("Stock"));
                _stockLine = Kit.Text("", Theme.FsSmall);
                sl.Add(_stockLine);
                sl.Add(Kit.Spacer());
                _wos = Kit.Display("", Theme.FsSmall, Theme.Text, true);
                sl.Add(_wos);
                CardTip(sl, () => StockTip(P));
                st.Add(sl);
                if (stage == ProductStage.OnSale || stage == ProductStage.Clearance)
                {
                    _runway = new ProductStockRunway();
                    CardTip(_runway, () => RunwayTip(P));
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
            CardTip(rv, () => "Lifetime revenue after the 25% retail cut.");
            row.Add(rv);
            if (p.Review != null)
            {
                var r = ProductsUi.Num(p.Review.R.ToString("0.0"), Theme.Fs, Theme.RatingColor(p.Review.R));
                Kit.Tip(r, () => "Launch review " + p.Review.R.ToString("0.0") + ". Open the reviews for the full breakdown.");
                Kit.Click(r, () => Flows.OpenReview?.Invoke(_shell, p.Id));
                row.Add(r);
            }
            Root.Add(row);
        }

        private VisualElement Actions(Product p)
        {
            var stage = (ProductStage)p.Stage;
            var row = Kit.Row(8);
            row.style.marginTop = ProductsScreen.CompactFrame ? 8 : 14;
            row.style.flexWrap = Wrap.Wrap;
            if (stage == ProductStage.Ready && !p.LaunchCommitted)
            {
                var big = Kit.Button("Plan the launch", () => Flows.OpenLaunch?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                big.style.flexGrow = 1; big.style.height = Mathf.Max(48, Theme.T.CtlHPrimary); big.style.fontSize = Theme.Size(20);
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
                    CardTip(set, () => "The venue is booked and paid. Price and marketing can be changed once it is on sale.");
                    row.Add(set);
                }
                var order = Kit.Button(p.Batches.Count == 0 ? "Order first batch" : "Order more", () => Flows.OpenOrder?.Invoke(_shell, Id), p.Batches.Count == 0 && p.LaunchCommitted ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
                row.Add(order);
                row.Add(Kit.Spacer());
                if (!ProductsScreen.CompactFrame) row.Add(Kit.Button("Details", () => Select(), Kit.BtnKind.Ghost, true));
                return row;
            }
            // on sale or clearance
            if (ProductsScreen.CompactFrame)
            {
                // Compact (LAYOUT §4.5): [[Restock]] [Price] [⋯]; ⋯ holds Marketing, Reviews and Clear out
                if (stage == ProductStage.OnSale)
                {
                    var rs = Kit.Button("Restock", () => Flows.OpenOrder?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                    Kit.Tip(rs, () => "Order another batch: " + G.LeadTime(10000, false) + " weeks to arrive at 10k units. Count backwards from the weeks of stock left.");
                    row.Add(rs);
                }
                row.Add(Kit.Button("Price", () => OpenDrawerSheet(1)));
                row.Add(Kit.Spacer());
                var more = Kit.IconButton(IconKind.More, () => MoreSheet(), () => "More: marketing, reviews, clear out.");
                more.name = "card-more";
                row.Add(more);
                return row;
            }
            if (!Layout.Wide && stage == ProductStage.OnSale) return RegularActions(p);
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

        /// <summary>Tablet: two tidy rows of 44 u buttons (LAYOUT §4.5); Clear out sits apart at the right of the second.</summary>
        private VisualElement RegularActions(Product p)
        {
            var col = Kit.Col(8);
            col.style.marginTop = 14;
            var a = Kit.Row(8);
            var restock = Kit.Button("Restock", () => Flows.OpenOrder?.Invoke(_shell, Id));
            Kit.Tip(restock, () => "Order another batch: " + G.LeadTime(10000, false) + " weeks to arrive at 10k units. Count backwards from the weeks of stock left.");
            var price = DrawerButton("Change price", 1);
            var mkt = DrawerButton("Marketing", 2);
            foreach (var b in new[] { restock, price, mkt }) { b.style.flexGrow = 1; a.Add(b); }
            var c = Kit.Row(8);
            var rev = Kit.Button("Reviews", () => Flows.OpenReview?.Invoke(_shell, Id), Kit.BtnKind.Normal, true);
            rev.SetEnabled(Flows.OpenReview != null && p.Review != null);
            c.Add(rev);
            c.Add(Kit.Spacer());
            var retire = Kit.Button("Clear out", () => ConfirmRetire(), Kit.BtnKind.Danger, true);
            Kit.Tip(retire, () => "Move it to clearance (or retire it at once if no stock is left). No more restocks; it retires when the last unit sells.");
            c.Add(retire);
            col.Add(a); col.Add(c);
            return col;
        }

        /// <summary>The card's ⋯ on Compact: a sheet of the secondary actions (Clear out sits apart, danger, with a confirm).</summary>
        private void MoreSheet()
        {
            var p = P;
            if (p == null) return;
            var row = Kit.Row(16, Align.Stretch);
            VisualElement card = null;
            Action close = () => _shell.CloseModal(card);
            // one tile per action: its figure, what it does, and the button at the foot
            void Tile(string caps, string figure, Color fc, string text, Button b)
            {
                var t = Kit.Card(18);
                t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.flexBasis = 0; t.style.minWidth = 0;
                t.style.minHeight = 180;
                t.Add(Kit.Caps(caps));
                var fig = ProductsUi.Num(figure, Theme.FsBig, fc);
                fig.style.marginTop = 4;
                t.Add(fig);
                var d = Kit.Dim(text, Theme.FsSmall);
                d.style.marginTop = 6; d.style.marginBottom = 12;
                t.Add(d);
                t.Add(Kit.Spacer());
                t.Add(b);
                row.Add(t);
            }
            if (p.Stage == (int)ProductStage.OnSale)
                Tile("Marketing", Game.Money(p.Marketing) + " a week", Theme.Amber, "Buys awareness every week it is on sale. " + ProductsMath.Pct(p.A, "0") + " of buyers know it now.",
                    Kit.Button("Set marketing", () => { close(); OpenDrawerSheet(2); }));
            var rv = Kit.Button("Read reviews", () => { close(); Flows.OpenReview?.Invoke(_shell, Id); });
            rv.SetEnabled(Flows.OpenReview != null && p.Review != null);
            Tile("Reviews", p.Review != null ? p.Review.R.ToString("0.0") : "—", p.Review != null ? Theme.RatingColor(p.Review.R) : Theme.TextDim,
                "What the three outlets said, why it scored that, and what would have moved it.", rv);
            if (p.Stage == (int)ProductStage.OnSale)
                Tile("Clear out", Game.Units(p.Stock) + " left", Theme.Text, "Moves it to clearance: no more restocks; it retires when the last unit sells.",
                    Kit.Button("Clear out", () => { close(); ConfirmRetire(); }, Kit.BtnKind.Danger));
            card = _shell.OpenSheet(p.Name, row, 760, true);
        }

        /// <summary>Change price (1) or marketing (2) as a sheet: Compact and Regular use this instead of the inline drawer.</summary>
        private void OpenDrawerSheet(int which)
        {
            var p = P;
            if (p == null) return;
            VisualElement card = null;
            Action close = () => { _shell.CloseModal(card); Session.Changed(); };
            if (which == 1)
            {
                Func<bool> commit;
                var body = PriceBody(p, out commit);
                card = _shell.OpenSheet("Change price · " + p.Name, body, ProductsScreen.CompactFrame ? 760 : 560, true,
                    new SheetAction("Cancel", () => _shell.CloseModal(card), Kit.BtnKind.Ghost),
                    new SheetAction("Set price", () => { if (commit()) close(); }, Kit.BtnKind.Primary));
            }
            else
            {
                var body = MarketingBody(p);
                card = _shell.OpenSheet("Marketing · " + p.Name, body, 560, true,
                    new SheetAction("Done", close, Kit.BtnKind.Primary));
            }
        }

        private Button DrawerButton(string text, int which)
        {
            Button b = null;
            b = Kit.Button(text, () =>
            {
                if (!Layout.Wide) { OpenDrawerSheet(which); return; }
                _drawer = _drawer == which ? 0 : which;
                Sync();
            }, Kit.BtnKind.Normal, true);
            if (_drawer == which) b.AddToClassList("df-btn--selected");
            return b;
        }

        /// <summary>
        /// A figure's tip inside the card. Mouse: hover. Touch: none, because a tap on the card selects it (and pushes the
        /// detail at the floor size); the detail pane explains each figure instead (LAYOUT §5.2 tip granularity).
        /// </summary>
        private static void CardTip(VisualElement e, Func<string> f)
        {
            if (!Layout.Touch) Kit.Tip(e, f);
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
                _priceBand.text = ProductsScreen.CompactFrame
                    ? ProductsUi.StageName(p.Stage) + " · " + Defs.BandNames[band] + " · margin " + Game.Money(margin)
                    : Defs.BandNames[band] + (p.LaunchWeek >= 0 ? "" : " (planned)") + " · unit cost " + Game.Money(p.UnitCost) + " · margin " + Game.Money(margin) + (Layout.Wide ? " a unit" : "");
                _priceBand.style.color = margin < 0 ? Theme.Red : Theme.TextDim;
            }
            if (p.Review != null)
            {
                bool cf = ProductsScreen.CompactFrame;
                _review.text = "Review " + p.Review.R.ToString("0.0") + (cf ? "" : " (frozen)");
                _review.style.color = Theme.RatingColor(p.Review.R);
                _shelf.text = cf ? "· Appeal " + p.Reff.ToString("0.0") : "· Shelf appeal " + p.Reff.ToString("0.0") + " (live)";
                _shelf.style.color = Theme.RatingColor(p.Reff);
            }
            else if (_review != null)
            {
                var est = ProductsMath.Estimate(g, p, p.Price);
                double mid = p.LaunchCommitted ? p.EstMid : est.Key, w = p.LaunchCommitted ? p.EstWidth : est.Value;
                _review.text = (ProductsScreen.CompactFrame ? "Focus " : "Focus group ") + (mid - w).ToString("0.0") + "–" + (mid + w).ToString("0.0");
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
                _lastWeek.text = Game.Units(last) + (ProductsScreen.CompactFrame ? " last wk" : " last week");
                _peak.text = p.PeakUnits > 0 ? "peak " + Game.Units(p.PeakUnits) + (ProductsScreen.CompactFrame ? "" : " · " + Game.DateString(p.PeakWeek)) : "first week on sale";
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
                    ? "Prototype powers on in " + left + (left == 1 ? " week" : " weeks") + (ProductsScreen.CompactFrame ? "" : " (" + Game.DateString(p.ReadyWeek) + ")")
                    : "Prototype powers on this week";
            }
            if (_stockLine != null)
            {
                double wos = g.WeeksOfStock(p);
                bool selling = stage == ProductStage.OnSale || stage == ProductStage.Clearance;
                _stockLine.text = Game.Units(p.Stock) + " units" + (p.BulkReserved > 0 ? (ProductsScreen.CompactFrame ? " (" + Game.Units(p.BulkReserved) + " promised)" : " (" + Game.Units(p.BulkReserved) + " promised to a bulk order)") : "");
                if (!selling) { _wos.text = p.Stock > 0 ? "waiting for launch" : "nothing landed yet"; _wos.style.color = Theme.TextDim; }
                else if (p.Stock <= 0) { _wos.text = "SOLD OUT"; _wos.style.color = Theme.Red; }
                else if (wos >= 99) { _wos.text = "no sales yet"; _wos.style.color = Theme.TextDim; }
                else { _wos.text = wos.ToString("0.0") + (ProductsScreen.CompactFrame ? " wk" : " weeks of stock"); _wos.style.color = wos < 2 ? Theme.Red : wos < 4 ? Theme.Warn : Theme.Text; }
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
                    var l = Kit.Text(ProductsScreen.CompactFrame
                        ? Game.Units(b.Units) + (b.Rush ? " rush" : "") + " arriving " + (inW > 0 ? "in " + inW + " wk" : "this week")
                        : Game.Units(b.Units) + (b.Rush ? " (rush)" : "") + " arriving " + Game.DateString(b.ArrivalWeek) + (inW > 0 ? ", in " + inW + (inW == 1 ? " week" : " weeks") : ", this week"), Theme.FsSmall, Theme.TextDim);
                    l.style.flexShrink = 1;
                    r.Add(l);
                    var batch = b;
                    CardTip(r, () => "Ordered " + Game.DateString(batch.OrderWeek) + " at " + Game.Money(batch.UnitCost) + " a unit. " + Game.Money(batch.Remaining) + " (70%) is paid when it lands.");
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
            var d = DrawerFrame("Change price");
            Func<bool> commit;
            d.Add(PriceBody(p, out commit));
            var btns = Kit.Row(10);
            btns.Add(Kit.Spacer());
            btns.Add(Kit.Button("Cancel", () => { _drawer = 0; Sync(); }, Kit.BtnKind.Ghost, true));
            btns.Add(Kit.Button("Set price", () => { if (commit()) { _drawer = 0; Session.Changed(); } }, Kit.BtnKind.Primary, true));
            d.Add(btns);
            return d;
        }

        /// <summary>
        /// The price editor: a big value, a stepper ($1, big step $10; tap the value to type it), ±5/10% shortcuts where
        /// there is room, and a one-line effect. commit applies the price and returns false if it is invalid.
        /// </summary>
        private VisualElement PriceBody(Product p, out Func<bool> commit)
        {
            var g = G;
            var d = Kit.Col(10);
            double v = Math.Max(1, Math.Round(p.Price));
            var big = ProductsUi.Num(Game.Money(v), Theme.FsHuge, Theme.Amber);
            var effect = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            var warn = Kit.Text("", Theme.FsSmall, Theme.Warn);
            Kit.Stepper stepper = null;
            // sheets (phone, tablet): the demand curve with today's price marked, and the figures before and after
            bool sheet = !Layout.Wide;
            ProductPriceCurve curve = null;
            Label nU = null, nM = null, nG = null, dU = null, dM = null, dG = null;
            if (sheet)
            {
                curve = new ProductPriceCurve { PMin = Math.Max(5, Math.Floor(p.Price * 0.5 / 5) * 5), PMax = Math.Max(20, Math.Ceiling(p.Price * 1.6 / 5) * 5), UnitCost = p.UnitCost };
                const int samples = 40;
                var xs = new double[samples]; var ys = new double[samples];
                for (int i = 0; i < samples; i++)
                {
                    xs[i] = curve.PMin + (curve.PMax - curve.PMin) * i / (samples - 1);
                    ys[i] = ProductsMath.UnitsAtPrice(g, p, xs[i]);
                }
                curve.Pins.Add(new ProductPriceCurve.Pin { Price = p.Price, Color = Theme.Company(g.S.CompanyColor), Name = "Now" });
                curve.SetData(xs, ys, new double[0]);
                curve.style.height = ProductsScreen.CompactFrame ? Mathf.Clamp(Layout.Safe.height - 225, 120, 240) : 150;
                curve.style.marginBottom = 22;
                curve.OnPrice = x => { v = Math.Max(1, Math.Round(x)); stepper?.SetValueWithoutNotify((float)v); Preview(); };
                Kit.Hit(curve);
                Kit.Tip(curve, () => "Units a week the share model expects at each price, against today's rivals. The pin marks today's price; the red area is below cost after the shop's 25%.");
            }
            void Preview()
            {
                big.text = Game.Money(v);
                if (curve != null) { curve.Price = v; curve.Redraw(); }
                double now = ProductsMath.UnitsAtPrice(g, p, p.Price);
                double then = ProductsMath.UnitsAtPrice(g, p, v);
                double du = now > 0 ? then / now - 1 : 0;
                double margin = v * (1 - Defs.ChannelCut) - p.UnitCost;
                double profitNow = now * (p.Price * (1 - Defs.ChannelCut) - p.UnitCost), profitThen = then * margin;
                effect.text = "About " + ProductsMath.Signed(du * 100, "0") + "% units a week (" + Game.Units(then) + "), margin " + Game.Money(margin) + " a unit, gross profit " + Game.Money(profitThen) + " a week (now " + Game.Money(profitNow) + ").";
                if (nU != null)
                {
                    bool same = Math.Abs(v - p.Price) < 0.5;
                    double marginNow = p.Price * (1 - Defs.ChannelCut) - p.UnitCost;
                    nU.text = Game.Units(then); nM.text = Game.Money(margin); nG.text = Game.Money(profitThen);
                    dU.text = same ? "as now" : ProductsMath.Signed(du * 100, "0") + "%, now " + Game.Units(now);
                    dM.text = same ? "as now" : "now " + Game.Money(marginNow);
                    dG.text = same ? "as now" : "now " + Game.Money(profitNow);
                    nM.style.color = margin < 0 ? Theme.Red : Theme.Text;
                    nG.style.color = same ? Theme.Text : profitThen >= profitNow ? Theme.Lime : Theme.Red;
                }
                bool penalty = g.OnSale(p) && p.Stage != (int)ProductStage.Clearance && v < p.Price * 0.8 && g.S.Week - p.LastCutWeek < 8;
                if (p.Stage == (int)ProductStage.Clearance) warn.text = "Clearance: price cuts carry no loyalty penalty.";
                else if (penalty) warn.text = "A cut of more than 20% within 8 weeks of the last cut costs brand loyalty in " + Defs.BandNames[p.Band] + " (−0.03). Buyers who paid full price notice.";
                else if (v < p.Price * 0.8) warn.text = "A cut of more than 20% is safe now, but another cut within 8 weeks would cost loyalty (−0.03).";
                else if (margin < 0) warn.text = "Below cost: every unit sold loses " + Game.Money(-margin) + ".";
                else warn.text = "";
                warn.style.display = warn.text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                warn.style.color = penalty || margin < 0 ? Theme.Red : Theme.Warn;
            }
            var row = ProductsScreen.CompactFrame ? Kit.Col(6) : Kit.Row(10);
            if (ProductsScreen.CompactFrame) row.style.alignItems = Align.FlexStart; else row.style.flexWrap = Wrap.Wrap;
            row.Add(big);
            stepper = new Kit.Stepper((float)v, 1, 99999, 1, x => "$" + x.ToString("0"), x => { v = Math.Round(x); Preview(); }, 10);
            row.Add(stepper);
            var pct = ProductsUi.Flow(8);
            if (!ProductsScreen.CompactFrame)
            {
                double[] steps = { -0.10, -0.05, 0.05, 0.10 };
                foreach (var s in steps)
                {
                    double st = s;
                    pct.Add(Kit.Button((st > 0 ? "+" : "−") + Math.Abs(st * 100).ToString("0") + "%", () =>
                    {
                        v = Math.Max(1, Math.Round(v * (1 + st)));
                        stepper.SetValueWithoutNotify((float)v);
                        Preview();
                    }, Kit.BtnKind.Normal, true));
                }
            }
            if (!sheet) { d.Add(row); d.Add(pct); d.Add(effect); }
            else
            {
                VisualElement Fig(string label, out Label n, out Label was)
                {
                    n = ProductsUi.Num("", Theme.FsBig);
                    was = Kit.Dim("", Theme.FsTiny);
                    var kv = ProductsUi.KV(label, n);
                    kv.Add(was);
                    return kv;
                }
                var figs = ProductsUi.Flow(24, 8);
                figs.Add(Fig("Units a week", out nU, out dU));
                figs.Add(Fig("Margin a unit", out nM, out dM));
                figs.Add(Fig("Gross a week", out nG, out dG));
                var plot = new VisualElement();   // room for the top unit label, drawn above the plot
                plot.style.paddingTop = Theme.T.FsTiny + 6;
                plot.Add(curve);
                var key = Kit.Dim("Units a week. Tap or drag to set.", Theme.FsTiny);
                key.style.position = Position.Absolute; key.style.left = 0; key.style.top = 0;
                key.pickingMode = PickingMode.Ignore;
                plot.Add(key);
                if (ProductsScreen.CompactFrame)
                {
                    var two = Kit.Row(24, Align.FlexStart);
                    var left = Kit.Col(12);
                    left.style.width = 280; left.style.flexShrink = 0;
                    left.Add(row); left.Add(figs);
                    plot.style.flexGrow = 1; plot.style.flexShrink = 1; plot.style.minWidth = 0;
                    two.Add(left); two.Add(plot);
                    d.Add(two);
                }
                else { d.Add(row); d.Add(pct); d.Add(figs); d.Add(plot); }
            }
            d.Add(warn);
            d.Add(Kit.Dim("Price changes apply from next week. The band stays " + Defs.BandNames[p.Band] + " (set at launch).", Theme.FsTiny));
            Preview();
            commit = () =>
            {
                if (v <= 0) { Sfx.Error(); Tween.Shake(stepper); return false; }
                double old = p.Price;
                g.SetPrice(Id, v);
                Sfx.Thump();
                _shell.Toast("The " + p.Name + " now sells at " + Game.Money(v) + " (was " + Game.Money(old) + ")", Theme.Amber, IconKind.Products);
                return true;
            };
            return d;
        }

        private VisualElement MarketingDrawer(Product p)
        {
            var d = DrawerFrame("Marketing per week");
            d.Add(MarketingBody(p));
            var btns = Kit.Row(10);
            btns.Add(Kit.Spacer());
            btns.Add(Kit.Button("Done", () => { _drawer = 0; Session.Changed(); Sync(); }, Kit.BtnKind.Primary, true));
            d.Add(btns);
            return d;
        }

        /// <summary>Marketing a week: the reach curve, a stepper ($500, big step $1k) and, on Wide, the coarse slider too.</summary>
        private VisualElement MarketingBody(Product p)
        {
            var g = G;
            var d = Kit.Col(10);
            double demand = ProductsMath.Demand(p.Band, g.S.Week);
            double max = Math.Max(20000, Math.Ceiling(ProductsMath.SaturationSpend(demand) / 5000) * 5000);
            var top = Kit.Row(12);
            top.style.flexWrap = Wrap.Wrap;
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
            Slider slider = null;
            Kit.Stepper stepper = null;
            void Paint(double m)
            {
                spend.text = Game.Money(m) + " a week";
                curve.Spend = m; curve.Redraw();
                double pm = ProductsMath.PMkt(m, demand);
                reach.text = "+" + ProductsMath.Pct(pm, "0.00") + " reach a week (ceiling 4%)";
                double nk = ProductsMath.NextThousand(m, demand);
                next.text = "Next $1k a week buys +" + ProductsMath.Pct(nk, "0.00") + " reach a week." + (nk < 0.0005 ? " Little left to gain here." : "");
            }
            void SetM(double m, bool fromSlider)
            {
                m = Math.Max(0, Math.Round(m / 500) * 500);
                g.SetMarketing(Id, m);
                Paint(m);
                if (fromSlider) stepper?.SetValueWithoutNotify((float)m);
                else slider?.SetValueWithoutNotify((float)m);
            }
            stepper = new Kit.Stepper((float)p.Marketing, 0, (float)max * 2, 500, x => Game.Money(x), x => SetM(x, false), 1000, ProductsScreen.CompactFrame ? 80 : 96);
            var srow = Kit.Row(10);
            srow.Add(stepper);
            if (Layout.Wide)
            {
                slider = Kit.Slider(0, (float)max, (float)p.Marketing, x => SetM(x, true));
                slider.RegisterCallback<PointerUpEvent>(_ => Session.Changed(), TrickleDown.TrickleDown);
                srow.Add(slider);
            }
            d.Add(srow);
            d.Add(next);
            d.Add(Kit.Dim("Marketing is paid every week the product is on sale. After 26 weeks on sale any spend also halves awareness decay.", Theme.FsTiny));
            Paint(p.Marketing);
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
