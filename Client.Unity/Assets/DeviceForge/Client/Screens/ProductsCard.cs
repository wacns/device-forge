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
    /// The large card of one of the player's phones (docs/VISUAL.md §3.5): the phone in 3D, its star, sales, and the stock as
    /// a pile of boxes, with Restock, Price and More. Before the launch it shows the three steps to the shop instead: built,
    /// boxes, show. Built once per state; the numbers update in place, so a button never changes under the finger.
    /// </summary>
    public sealed class ProductCard
    {
        public readonly int Id;
        public readonly VisualElement Root;
        private readonly Shell _shell;
        private string _sig;

        private const int Boxes = 8;
        private Kit.StatPill _star, _price, _heart, _known;
        private Label _units, _weeks;
        private LineChart _spark;
        private SellRow _boxes;
        private Picture _stockPic;
        private VisualElement _van;
        private Label _vanText;
        private Kit.PicProgress _build;

        private static Game G { get { return Session.G; } }
        public Product P { get { return G?.ProductById(Id); } }

        public ProductCard(int id, Shell shell)
        {
            Id = id;
            _shell = shell;
            Root = Kit.Card(16);
            Root.name = "product-card";
            Root.style.flexDirection = FlexDirection.Row;
        }

        public static int FirstArrival(Product p)
        {
            int a = int.MaxValue;
            foreach (var b in p.Batches) a = Math.Min(a, b.ArrivalWeek);
            return a == int.MaxValue ? a : Math.Max(a, p.ReadyWeek);
        }

        public void Sync()
        {
            var p = P;
            if (p == null) return;
            string sig = p.Stage + "|" + p.LaunchCommitted + "|" + (p.Batches.Count > 0) + "|" + (p.Stock > 0) + "|" + (p.Review != null) + "|" + p.Name + "|" + G.S.CompanyName + "|" + G.S.CompanyColor;
            if (sig != _sig) { _sig = sig; using (Theme.Use(World.Products)) Build(p); }
            Update(p);
        }

        // ---------------------------------------------------------------- build

        private void Build(Product p)
        {
            Root.Clear();
            _star = _price = _heart = _known = null; _units = _weeks = null; _spark = null; _boxes = null; _stockPic = null; _van = null; _vanText = null; _build = null;
            var t = Theme.T;
            bool cf = ProductsScreen.CompactFrame;
            var stage = (ProductStage)p.Stage;
            bool selling = stage == ProductStage.OnSale || stage == ProductStage.Clearance;

            float tileW = Layout.Compact ? Mathf.Clamp((_shell.ContentSize.x - 170) * 0.26f, 92, 150) : cf ? 180 : Layout.Wide ? 250 : 210;
            var tile = SellUi.PhoneTile(p.Design, tileW, 100, Theme.Company(G.S.CompanyColor));
            tile.name = "product-phone";
            tile.style.height = StyleKeyword.Auto;
            tile.style.alignSelf = Align.Stretch;
            tile.style.minHeight = Layout.Compact ? 150 : 240;
            // the phone fills the tile, whatever height the card gets
            tile.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float h = Mathf.Min(e.newRect.height * 0.86f, tileW * 1.6f);
                if (h < 20 || (tile.userData is float && Mathf.Abs((float)tile.userData - h) < 6)) return;
                tile.userData = h;
                tile.Clear();
                var phone = SellUi.Phone(p.Design, h);
                tile.Add(phone);
                Kit.Bob(phone);
            });
            Root.Add(tile);

            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.flexBasis = 0; col.style.minWidth = 0;
            col.style.marginLeft = t.Gap + 2;
            col.style.justifyContent = Justify.SpaceBetween;
            Root.Add(col);

            // ---- name, star, "?"
            var head = SellUi.Flex();
            var name = Kit.Display(p.Name, Theme.FsTitle, Theme.Text, true);
            name.style.flexShrink = 1; name.style.overflow = Overflow.Hidden; name.style.textOverflow = TextOverflow.Ellipsis; name.style.whiteSpace = WhiteSpace.NoWrap;
            name.AddToClassList("df-ellipsis");
            head.Add(name);
            head.Add(Kit.Spacer());
            _star = new Kit.StatPill("icons/star", "", null, true, -1, Theme.FsBig);
            _star.name = "product-star";
            if (p.Review != null) Kit.Click(_star, () => Flows.OpenReview?.Invoke(_shell, Id));
            Kit.Tip(_star, () => StarTip(P));
            _star.style.minHeight = t.MinTarget;
            head.Add(_star);
            var why = Kit.Why(OpenDetail);
            why.name = "product-why";
            head.Add(why);
            col.Add(head);

            if (selling)
            {
                col.Add(Sales());
                col.Add(Pills());
                col.Add(Stock(p));
            }
            else if (stage == ProductStage.Discontinued) col.Add(Retired(p));
            else col.Add(Steps(p));

            _van = SellUi.Flex();
            _van.Add(Kit.Pic("icons/stat_delivery", t.StatPic));
            _vanText = Kit.Display("", Theme.FsSmall, Theme.Text);
            _vanText.style.marginLeft = 6;
            _van.Add(_vanText);
            Kit.Tip(_van, () => VanTip(P));
            if (selling) col.Add(_van);

            col.Add(Actions(p));
        }

        private VisualElement Sales()
        {
            var t = Theme.T;
            var well = Kit.Well(4);
            well.style.flexDirection = FlexDirection.Row;
            well.style.alignItems = Align.Center;
            well.style.paddingLeft = 6;
            well.Add(Kit.Pic("icons/stat_sales", t.StatPic));
            _units = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _units.style.marginLeft = 6; _units.style.whiteSpace = WhiteSpace.NoWrap;
            well.Add(_units);
            var w = Kit.Dim("a week", Theme.FsTiny);
            w.style.marginLeft = 5; w.style.whiteSpace = WhiteSpace.NoWrap;
            well.Add(w);
            _spark = new LineChart { Color = Theme.Company(G.S.CompanyColor), LineWidth = 2.5f, Min = 0 };
            _spark.style.flexGrow = 1; _spark.style.minWidth = 40; _spark.style.height = Layout.Compact ? 34 : 56; _spark.style.marginLeft = t.Gap;
            well.Add(_spark);
            Kit.Tip(well, () => SalesTip(P));
            return well;
        }

        private VisualElement Pills()
        {
            var r = SellUi.Flex();
            r.style.flexWrap = Wrap.Wrap;
            _price = new Kit.StatPill("icons/stat_price", "", () => PriceTip(P));
            _heart = new Kit.StatPill("icons/stat_appeal", "", () => HeartTip(P));
            _known = new Kit.StatPill("icons/stat_reach", "", () => KnownTip(P));
            foreach (var x in new[] { _price, _heart, _known }) { x.style.marginRight = Theme.T.Gap * 2; r.Add(x); }
            return r;
        }

        private VisualElement Stock(Product p)
        {
            var r = SellUi.Flex();
            r.name = "product-stock";
            float size = Layout.Compact ? Mathf.Clamp((_shell.ContentSize.x - 420) * 0.11f, 20, 28) : 36;
            if (p.Stock > 0)
            {
                _boxes = new SellRow("icons/stat_stock", Boxes, size, -2);
                r.Add(_boxes);
            }
            else { _stockPic = Kit.Pic("icons/state_soldout", size + 6); r.Add(_stockPic); }
            _weeks = Kit.Display("", Theme.Fs, Theme.Text, true);
            _weeks.style.marginLeft = 8; _weeks.style.whiteSpace = WhiteSpace.NoWrap;
            r.Add(_weeks);
            Kit.Tip(r, () => StockTip(P));
            return r;
        }

        private VisualElement Retired(Product p)
        {
            var r = SellUi.Flex();
            r.style.flexWrap = Wrap.Wrap;
            Kit.StatPill Add(string key, string v, Func<string> tip)
            {
                var s = new Kit.StatPill(key, v, tip, true, -1, Theme.FsBig);
                s.style.marginRight = Theme.T.Gap; s.style.marginBottom = Theme.T.Gap;
                r.Add(s);
                return s;
            }
            Add("icons/stat_sales", Game.Units(p.Units), () => "Sold in its whole life" + (p.LaunchWeek >= 0 ? ", from " + Game.DateString(p.LaunchWeek) + ", in " + p.Weekly.Count + " weeks." : ": it never went on sale."));
            Add("icons/cash", Game.Money(p.Revenue), () => "What it brought in, after the shop's 25%.");
            return r;
        }

        /// <summary>The way to the shop as three pictures: the phone is built, boxes are made, the show is booked.</summary>
        private VisualElement Steps(Product p)
        {
            var t = Theme.T;
            var r = SellUi.Flex(true, Align.Stretch);
            bool built = p.Stage == (int)ProductStage.Ready, boxes = p.Batches.Count > 0 || p.Stock > 0;
            Kit.PicCard Step(string key, string title, bool done, Action tap)
            {
                var c = new Kit.PicCard(key, title, null, tap, false, Layout.Compact ? 56 : 96);
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.backgroundColor = Theme.W.CardLight;
                if (r.childCount > 0) c.style.marginLeft = t.Gap;
                c.SetTick(done);
                r.Add(c);
                return c;
            }
            var a = Step(built ? "parts/phone_back" : "people/pip_work", built ? "Built" : "Building", built, null);
            a.name = "step-build";
            if (!built)
            {
                _build = new Kit.PicProgress("icons/stat_time", Theme.Blue, "", 10, 18);
                _build.style.alignSelf = Align.Stretch;
                a.Body.style.alignItems = Align.Stretch;
                a.Body.Add(_build);
            }
            Kit.Tip(a, () => BuildTip(P));
            var b = Step("icons/stat_stock", "Boxes", boxes, () => Flows.OpenOrder?.Invoke(_shell, Id));
            b.name = "step-boxes";
            if (boxes) b.Body.Add(Kit.Chip(p.Stock > 0 ? "icons/state_ok" : "icons/stat_delivery", p.Stock > 0 ? Game.Units(p.Stock) : ArrivalText(p)));
            var show = Step(p.LaunchCommitted ? ArtKeys.Venue(p.Venue) : "research/venue_garage", "Launch", p.LaunchCommitted, () =>
            {
                if (!P.LaunchCommitted) Flows.OpenLaunch?.Invoke(_shell, Id);
            });
            show.name = "step-launch";
            if (p.LaunchCommitted) { show.Body.Add(Kit.Chip("icons/stat_price", Game.Money(p.Price))); Kit.Tip(show, () => CommittedTip(P)); }
            return r;
        }

        private static string ArrivalText(Product p)
        {
            int n = 0;
            foreach (var b in p.Batches) n += b.Units;
            return Game.Units(n) + " · " + Math.Max(1, FirstArrival(p) - G.S.Week) + " wk";
        }

        // ---------------------------------------------------------------- actions

        private VisualElement Actions(Product p)
        {
            var t = Theme.T;
            var row = SellUi.Flex();
            row.name = "product-actions";
            var stage = (ProductStage)p.Stage;
            void Add(VisualElement e, bool grow = false)
            {
                if (row.childCount > 0) e.style.marginLeft = t.Gap;
                if (grow) e.style.flexGrow = 1;
                e.style.flexShrink = grow ? 1 : 0;
                row.Add(e);
            }
            if (stage == ProductStage.Prototyping || stage == ProductStage.Ready)
            {
                bool boxes = p.Batches.Count > 0 || p.Stock > 0;
                // one amber button: the next thing on the way to the shop
                if (!p.LaunchCommitted && (stage == ProductStage.Ready || boxes))
                {
                    var b = Kit.ActionButton("Launch it", "icons/nav_products", () => Flows.OpenLaunch?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                    b.name = "product-launch";
                    Add(b, true);
                    if (stage == ProductStage.Ready) Nudge(b);
                }
                else if (!boxes)
                {
                    var b = Kit.ActionButton("Make boxes", "icons/act_restock", () => Flows.OpenOrder?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                    b.name = "product-order";
                    Add(b, true);
                }
                else
                {
                    int w = Math.Max(1, FirstArrival(p) - G.S.Week);
                    var v = SellUi.Verdict("icons/wait", "On sale in " + SellUi.Weeks(p.Batches.Count > 0 ? w : Math.Max(1, p.ReadyWeek - G.S.Week)));
                    v.style.minHeight = t.MinTarget;
                    Kit.Tip(v, () => CommittedTip(P));
                    Add(v, true);
                }
                return row;
            }
            if (stage == ProductStage.Discontinued)
            {
                var rv = Kit.ActionButton("Reviews", ArtKeys.Persona(1), () => Flows.OpenReview?.Invoke(_shell, Id));
                rv.SetEnabled(p.Review != null);
                Add(rv);
                Add(NextPhone());
                return row;
            }
            if (stage == ProductStage.OnSale)
            {
                var rs = Kit.ActionButton("Restock", "icons/act_restock", () => Flows.OpenOrder?.Invoke(_shell, Id), Kit.BtnKind.Primary);
                rs.name = "product-restock";
                Kit.Tip(rs, () => "Order more boxes: about " + G.LeadTime(10000, false) + " weeks to arrive.");
                Add(rs, true);
            }
            var pr = Kit.ActionButton("Price", "icons/stat_price", OpenPrice, stage == ProductStage.OnSale ? Kit.BtnKind.Normal : Kit.BtnKind.Primary);
            pr.name = "product-price";
            Add(pr, true);
            var more = Kit.IconButton(IconKind.More, OpenMore, () => "Ads, reviews, sell off", Theme.Text);
            more.AddToClassList("df-btn");
            more.name = "card-more";
            Add(more);
            return row;
        }

        private Button NextPhone()
        {
            var b = Kit.ActionButton("Next phone", "parts/phone_unfinished", () => SuccessorFlow.Start(Id));
            b.name = "product-next";
            return b;
        }

        private static void Nudge(VisualElement e)
        {
            e.schedule.Execute(() => { if (e.panel != null) Tween.Pulse(e, 0.03f, 0.6f); }).Every(4000);
        }

        /// <summary>Ads, reviews, the next phone and selling off, as four picture cards.</summary>
        private void OpenMore()
        {
            var p = P;
            if (p == null) return;
            VisualElement card = null;
            Action close = () => _shell.CloseModal(card);
            using (Theme.Use(World.Products))
            {
                var row = SellUi.Flex(true, Align.Stretch);
                Kit.PicCard Tile(string id, string key, string title, string line, Action tap)
                {
                    var c = new Kit.PicCard(key, title, line, () => { close(); tap(); }, false, Layout.Compact ? Mathf.Clamp(Layout.Safe.height - 210, 88, 140) : 112);
                    c.name = id;
                    c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                    if (row.childCount > 0) c.style.marginLeft = Theme.T.Gap;
                    row.Add(c);
                    return c;
                }
                if (p.Stage == (int)ProductStage.OnSale) Tile("more-ads", ArtKeys.Ads(p.Marketing), "Ads", p.Marketing > 0 ? Game.Money(p.Marketing) + " a week" : "None", OpenAds);
                if (p.Review != null) Tile("more-reviews", ArtKeys.Persona(1, p.Review.R), "Reviews", p.Review.R.ToString("0.0"), () => Flows.OpenReview?.Invoke(_shell, Id));
                Tile("more-next", "parts/phone_unfinished", "Next phone", "A better one", () => SuccessorFlow.Start(Id));
                if (p.Stage == (int)ProductStage.OnSale) Tile("more-selloff", "icons/state_soldout", "Sell off", Game.Units(p.Stock) + " left", ConfirmRetire);
                card = _shell.OpenSheet(p.Name, row, 760, true);
            }
        }

        private void OpenAds()
        {
            var p = P;
            if (p == null) return;
            VisualElement card = null;
            using (Theme.Use(World.Products))
            {
                var board = new SellAdsBoard(p.Marketing, p.Band, G.S.Week, m => G.SetMarketing(Id, m));
                card = _shell.OpenSheet("Ads", board, 760, true, new SheetAction("Done", () => _shell.CloseModal(card), Kit.BtnKind.Primary));
            }
            card.RegisterCallback<DetachFromPanelEvent>(_ => Session.Changed());
        }

        private void OpenPrice()
        {
            var p = P;
            var g = G;
            if (p == null) return;
            VisualElement card = null;
            using (Theme.Use(World.Products))
            {
                var t = Theme.T;
                double min = Math.Max(5, Math.Floor(p.Price * 0.5 / 5) * 5), max = Math.Max(20, Math.Ceiling(p.Price * 1.6 / 5) * 5);
                float bodyW = SellUi.BodyWidth(_shell, SellUi.CardW(900));
                float tileW = Mathf.Clamp(bodyW * 0.26f, 130, 230);
                float h = Layout.Compact ? Layout.Safe.height - t.SheetHeader - 2 * t.Pad : 320;
                var body = SellUi.Flex(true, Align.Stretch);
                body.Add(SellUi.PhoneTile(p.Design, tileW, h, Theme.Company(g.S.CompanyColor)));
                var right = new VisualElement();
                right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
                right.style.marginLeft = t.Gap;
                body.Add(right);
                var board = new SellPriceBoard(Math.Max(1, Math.Round(p.Price)), min, max, p.UnitCost, bodyW - tileW - t.Gap, p.Price, null,
                    () => "How many would buy each week at a price, against today's phones. You get 75% of the price; each phone costs " + Game.Money(p.UnitCost) + ". A new price starts next week. It stays with the " + Defs.BandNames[p.Band] + " phones.");
                board.style.flexGrow = 1;
                right.Add(board);
                var note = SellUi.Verdict("icons/state_ok", "", Theme.FsSmall);
                note.style.marginTop = t.Gap;
                note.name = "price-note";
                right.Add(note);
                const int n = 40;
                var xs = new double[n]; var ys = new double[n];
                for (int i = 0; i < n; i++) { xs[i] = min + (max - min) * i / (n - 1); ys[i] = ProductsMath.UnitsAtPrice(g, p, xs[i]); }
                board.Curve.Pins.Add(new ProductPriceCurve.Pin { Price = p.Price, Color = Theme.Company(g.S.CompanyColor), Name = "Now" });
                board.OnPrice = v => PriceNote(note, p, v);
                board.SetDemand(xs, ys);
                PriceNote(note, p, p.Price);
                var set = new SheetAction("Set price", () =>
                {
                    double v = board.Price;
                    _shell.CloseModal(card);
                    if (Math.Abs(v - p.Price) < 0.5) return;
                    g.SetPrice(Id, v);
                    Sfx.Thump();
                    Session.Changed();
                    _shell.Toast(p.Name + " now costs " + Game.Money(v), Theme.Amber, "icons/stat_price");
                }, Kit.BtnKind.Primary);
                card = _shell.OpenSheet("Price", body, SellUi.CardW(900), true, set);
                SellUi.Name(set, "price-set");
            }
        }

        /// <summary>What a price change does besides moving buyers: angry owners, or a loss on every phone.</summary>
        private static void PriceNote(VisualElement note, Product p, double v)
        {
            var g = G;
            double each = v * (1 - Defs.ChannelCut) - p.UnitCost;
            bool soon = g.S.Week - p.LastCutWeek < 8, big = v < p.Price * 0.8, off = p.Stage == (int)ProductStage.Clearance;
            string key = null, text = "";
            if (each < 0) { key = "icons/state_bad"; text = "You lose money on every phone"; }
            else if (big && !off && soon) { key = "icons/fx_loyalty"; text = "Too big a cut again: fans get angry"; }
            else if (big && !off) { key = "icons/state_warn"; text = "Big cut: wait 8 weeks before another"; }
            SellUi.Show(note, key != null);
            if (key != null) SellUi.SetVerdict(note, key, text);
        }

        private void ConfirmRetire()
        {
            var p = P;
            if (p == null) return;
            double deposits = 0; int units = 0;
            foreach (var b in p.Batches) { deposits += b.UnitCost * b.Units - b.Remaining; units += b.Units; }
            string body = p.Stock > 0
                ? "No new boxes and no ads any more. It leaves the shops when the last " + Game.Units(p.Stock) + " are sold."
                : "No boxes are left, so it leaves the shops at once.";
            if (p.Batches.Count > 0) body += " The " + Game.Units(units) + " on the way are cancelled and the " + Game.Money(deposits) + " paid for them is lost.";
            body += " You cannot take this back.";
            ProductsUi.Confirm(_shell, "Sell off " + p.Name + "?", body, "Sell off", () =>
            {
                G.Discontinue(Id);
                Sfx.Stamp();
                Session.Changed();
            });
        }

        private void OpenDetail()
        {
            var p = P;
            if (p == null) return;
            using (Theme.Use(World.Products)) _shell.OpenSheet(p.Name, ProductDetail.Body(G, p), 900, true);
            Tutorial.Intro.Show("i_why");
        }

        // ---------------------------------------------------------------- update

        private void Update(Product p)
        {
            var g = G;
            if (p.Review != null)
            {
                _star.Set(p.Review.R.ToString("0.0"));
                _star.SetColor(Theme.RatingColor(p.Review.R));
            }
            else
            {
                var est = ProductsMath.Estimate(g, p, p.Price);
                _star.Set(SellUi.Range(est.Key, est.Value));
                _star.SetColor(Theme.RatingColor(est.Key));
                _star.style.display = est.Key > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (_units != null)
            {
                int last = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                string u = Game.Units(last);
                if (_units.text != u) { bool first = _units.text.Length == 0; _units.text = u; if (!first) Tween.Pulse(_units, 0.08f, 0.25f); }
                var vals = new List<float>();
                for (int i = Math.Max(0, p.Weekly.Count - 26); i < p.Weekly.Count; i++) vals.Add(p.Weekly[i]);
                if (vals.Count == 1) vals.Insert(0, 0);
                if (vals.Count >= 2) _spark.Set(vals);
                _price.Set(Game.Money(p.Price));
                _heart.Set(p.Reff.ToString("0.0"));
                _known.Set(ProductsMath.Pct(p.A, "0"));
            }
            if (_weeks != null)
            {
                double wos = g.WeeksOfStock(p);
                bool empty = p.Stock - p.BulkReserved <= 0;
                _boxes?.Set(empty ? 0 : wos >= 99 ? Boxes : Math.Max(0.5, wos));   // one box is one week of sales
                _weeks.text = empty ? "Sold out!" : wos >= 99 ? Game.Units(p.Stock) : wos.ToString(wos < 10 ? "0.#" : "0") + " weeks";
                bool low = !empty && wos < 3;
                _weeks.style.color = empty || low ? Theme.Warn : Theme.Text;
            }
            if (_van != null)
            {
                _van.style.display = p.Batches.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (p.Batches.Count > 0)
                {
                    Batch next = null;
                    foreach (var b in p.Batches) if (next == null || b.ArrivalWeek < next.ArrivalWeek) next = b;
                    int w = Math.Max(0, next.ArrivalWeek - g.S.Week);
                    _vanText.text = Game.Units(next.Units) + (w <= 0 ? " this week" : " in " + SellUi.Weeks(w)) + (p.Batches.Count > 1 ? ", then " + (p.Batches.Count - 1) + " more" : "");
                }
            }
            if (_build != null)
            {
                int total = Math.Max(1, p.ReadyWeek - p.CreatedWeek), left = Math.Max(0, p.ReadyWeek - g.S.Week);
                _build.Set(1f - left / (float)total, left + " wk");
            }
        }

        public static bool SuggestRetire(Product p)
        {
            if (p.PeakUnits <= 0 || p.Weekly.Count < 8) return false;
            for (int i = p.Weekly.Count - 6; i < p.Weekly.Count; i++) if (p.Weekly[i] >= 0.05 * p.PeakUnits) return false;
            return true;
        }

        // ---------------------------------------------------------------- tips: what each figure means

        private static string StarTip(Product p)
        {
            if (p == null) return "";
            if (p.Review == null) return "The score people expect. The real one comes in the week it goes on sale.";
            return "The score the reviewers gave it at launch: " + p.Review.R.ToString("0.0") + " out of 10. It never changes.";
        }

        private static string PriceTip(Product p)
        {
            if (p == null) return "";
            double each = p.Price * (1 - Defs.ChannelCut) - p.UnitCost;
            return "Price in the shop. You get 75% (" + Game.Money(p.Price * 0.75) + "), it costs " + Game.Money(p.UnitCost) + " to make: " + Game.Money(each) + " for you on each phone.";
        }

        private static string HeartTip(Product p)
        {
            return p == null ? "" : "How much buyers like it now, out of 10. It starts at the review score and slides as rivals bring newer phones, or as the price changes.";
        }

        private static string KnownTip(Product p)
        {
            return p == null ? "" : ProductsMath.Pct(p.A, "0") + " of the buyers know it. Ads, a big launch and happy owners raise it" + (p.StockOutWeeks > 0 ? "; empty shelves slow that down" : "") + ".";
        }

        private static string SalesTip(Product p)
        {
            return p == null ? "" : "Phones sold last week, and the last " + Math.Min(26, p.Weekly.Count) + " weeks. Best week: " + Game.Units(p.PeakUnits) + "." + (SuggestRetire(p) ? " It hardly sells any more: time to sell it off." : "");
        }

        private static string StockTip(Product p)
        {
            if (p == null) return "";
            return Game.Units(p.Stock) + " phones in boxes" + (p.BulkReserved > 0 ? ", " + Game.Units(p.BulkReserved) + " of them promised to a deal" : "") + ". One box here is one week of sales. New ones take about " + G.LeadTime(10000, false) + " weeks. Storing them costs " + Game.Money(p.Stock * p.UnitCost * Defs.HoldingPerWeek) + " a week.";
        }

        private static string VanTip(Product p)
        {
            if (p == null) return "";
            var parts = new List<string>();
            foreach (var b in p.Batches) parts.Add(Game.Units(b.Units) + (b.Rush ? " (rush)" : "") + " on " + Game.DateString(b.ArrivalWeek) + ", " + Game.Money(b.Remaining) + " to pay then");
            return parts.Count == 0 ? "" : "On the way: " + string.Join("; ", parts) + ".";
        }

        private static string BuildTip(Product p)
        {
            if (p == null) return "";
            return p.Stage == (int)ProductStage.Prototyping ? "The first phone is ready " + Game.DateString(p.ReadyWeek) + ". New parts take longer. Boxes ordered now arrive with it at the earliest." : "The phone works. It was ready " + Game.DateString(p.ReadyWeek) + ".";
        }

        private static string CommittedTip(Product p)
        {
            if (p == null) return "";
            string s = "Launch: " + Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].Name + ", " + Game.Money(p.Price) + ", ads " + Game.Money(p.Marketing) + " a week.";
            int a = FirstArrival(p);
            return s + (p.Stock > 0 ? " The boxes are here." : a < int.MaxValue ? " On sale " + Game.DateString(a) + ", when the boxes arrive." : " Order boxes: nothing can be sold yet.");
        }
    }
}
