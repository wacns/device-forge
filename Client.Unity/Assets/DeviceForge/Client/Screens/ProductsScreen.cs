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
    /// PRODUCTS (GAME_DESIGN §13.2, §7.6): every product the company has made, grouped by stage
    /// (Prototyping, Ready, On sale, Clearance, Discontinued) as cards, with the selected product's
    /// detail panel and "Where did my sales go?" on the right.
    /// Entry points: Flows.OpenProduct(shell, id) selects a product and opens this screen.
    /// </summary>
    public sealed class ProductsScreen : Instrument
    {
        public override string Title { get { return "Products"; } }
        public static ProductsScreen Current { get; private set; }

        private VisualElement _list, _detailHost, _summary;
        private ScrollView _scroll;
        private readonly Dictionary<int, ProductCard> _cards = new Dictionary<int, ProductCard>();
        private readonly Dictionary<int, VisualElement> _groups = new Dictionary<int, VisualElement>();
        private string _layoutSig = null;   // null = not laid out yet (an empty list has the signature "")
        private Game _game;
        private ProductDetail _detail;
        private Label _sOnSale, _sUnits, _sRevenue, _sStock, _sMkt;
        private double _shownRev = -1;

        private static readonly ProductStage[] Order = { ProductStage.Prototyping, ProductStage.Ready, ProductStage.OnSale, ProductStage.Clearance, ProductStage.Discontinued };

        public ProductsScreen() { Current = this; }

        [AppInit(10)]
        private static void Install(Shell shell)
        {
            Flows.OpenProduct = (sh, id) =>
            {
                Session.SelectedProductId = id;
                if (sh.Current != ScreenId.Products) sh.Show(ScreenId.Products);
                else Current?.SelectionChanged();
                Current?.Reveal(id);
            };
        }

        public override void Build(VisualElement root)
        {
            Current = this;
            root.style.flexDirection = FlexDirection.Row;

            var left = Kit.Col(14);
            left.style.flexGrow = 1; left.style.flexShrink = 1;
            left.style.marginRight = Theme.Gap;

            var head = Kit.Row(24);
            head.Add(Kit.Title("Products"));
            head.Add(Kit.Spacer());
            _summary = Kit.Row(28);
            _sOnSale = ProductsUi.Num("", Theme.FsBig);
            _summary.Add(ProductsUi.KV("On sale", _sOnSale, () => "Products on the shelf now, clearance included."));
            _sUnits = ProductsUi.Num("", Theme.FsBig);
            _summary.Add(ProductsUi.KV("Units last week", _sUnits, () => UnitsTip()));
            _sRevenue = ProductsUi.Num("", Theme.FsBig);
            _summary.Add(ProductsUi.KV("Revenue to date", _sRevenue, () => "Lifetime sales revenue of every product, after the 25% retail cut."));
            _sStock = ProductsUi.Num("", Theme.FsBig);
            _summary.Add(ProductsUi.KV("Stock value", _sStock, () => StockTip()));
            _sMkt = ProductsUi.Num("", Theme.FsBig);
            _summary.Add(ProductsUi.KV("Marketing", _sMkt, () => "Weekly marketing across products on sale. Paid every week; set it per product."));
            head.Add(_summary);
            left.Add(head);

            _scroll = Kit.Scroll();
            _list = _scroll.contentContainer;
            left.Add(_scroll);
            root.Add(left);

            _detailHost = Kit.Card(20);
            _detailHost.style.width = 640;
            _detailHost.style.flexShrink = 0;
            _detailHost.style.backgroundColor = Theme.Panel;
            _detail = new ProductDetail(_detailHost, Shell);
            root.Add(_detailHost);
        }

        public override void OnShow()
        {
            Current = this;
            _layoutSig = null;   // re-run the entrance animation
        }

        public override void Refresh()
        {
            var g = G;
            if (g == null || _list == null) return;
            if (_game != g) { _game = g; _cards.Clear(); _groups.Clear(); _layoutSig = null; _shownRev = -1; }

            var mine = new List<Product>();
            foreach (var p in g.S.Products) if (p.Owner < 0) mine.Add(p);

            if (Session.SelectedProductId < 0 || g.ProductById(Session.SelectedProductId) == null || g.ProductById(Session.SelectedProductId).Owner >= 0)
                Session.SelectedProductId = PickDefault(mine);

            string sig = "";
            foreach (var st in Order) foreach (var p in mine) if (p.Stage == (int)st) sig += p.Id + ":" + p.Stage + ",";
            if (sig != _layoutSig)
            {
                bool first = _layoutSig == null;
                _layoutSig = sig;
                Layout(mine, first);
            }
            foreach (var c in _cards.Values) { c.Sync(); c.SetSelected(c.Id == Session.SelectedProductId); }
            RefreshSummary(g, mine);
            _detail.Show(g.ProductById(Session.SelectedProductId));
        }

        public override void OnWeek(List<GameEvent> events)
        {
            _detail?.Invalidate();
        }

        public void SelectionChanged()
        {
            foreach (var c in _cards.Values) c.SetSelected(c.Id == Session.SelectedProductId);
            if (G != null) _detail.Show(G.ProductById(Session.SelectedProductId), true);
        }

        /// <summary>Scrolls a card into view and pulses it.</summary>
        public void Reveal(int id)
        {
            ProductCard c;
            if (!_cards.TryGetValue(id, out c) || _scroll == null) return;
            _scroll.schedule.Execute(() => { if (c.Root.panel != null) _scroll.ScrollTo(c.Root); }).StartingIn(60);
            // pulse once the entrance slide has finished (a tween on the same element would cancel it)
            _scroll.schedule.Execute(() =>
            {
                if (c.Root.panel == null) return;
                c.Root.style.opacity = 1;
                c.Root.style.translate = new Translate(0, 0);
                Tween.Pulse(c.Root, 0.02f, 0.4f);
            }).StartingIn(800);
        }

        private static int PickDefault(List<Product> mine)
        {
            // the product that most needs attention: ready to launch, then the newest on sale, then anything
            foreach (var p in mine) if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) return p.Id;
            Product best = null;
            foreach (var p in mine) if (p.Stage == (int)ProductStage.OnSale && (best == null || p.LaunchWeek > best.LaunchWeek)) best = p;
            if (best != null) return best.Id;
            return mine.Count > 0 ? mine[mine.Count - 1].Id : -1;
        }

        private void Layout(List<Product> mine, bool animate)
        {
            _list.Clear();
            if (mine.Count == 0) { _list.Add(Empty()); return; }
            int idx = 0;
            foreach (var st in Order)
            {
                var inStage = new List<Product>();
                foreach (var p in mine) if (p.Stage == (int)st) inStage.Add(p);
                if (inStage.Count == 0) continue;
                if (st == ProductStage.OnSale) inStage.Sort((a, b) => b.LaunchWeek.CompareTo(a.LaunchWeek));

                var group = Kit.Col(10);
                group.style.marginBottom = 18;
                var gh = Kit.Row(10);
                gh.Add(Kit.Dot(ProductsUi.StageColor((int)st), 8));
                gh.Add(Kit.Caps(GroupTitle(st, inStage.Count), ProductsUi.StageColor((int)st)));
                gh.Add(Kit.Dim(GroupNote(st), Theme.FsTiny));
                group.Add(gh);
                var grid = new VisualElement();
                grid.style.flexDirection = FlexDirection.Row;
                grid.style.flexWrap = Wrap.Wrap;
                grid.style.justifyContent = Justify.SpaceBetween;
                foreach (var p in inStage)
                {
                    ProductCard card;
                    if (!_cards.TryGetValue(p.Id, out card)) { card = new ProductCard(p.Id, Shell); _cards[p.Id] = card; }
                    card.Root.style.width = Length.Percent(st == ProductStage.Discontinued ? 100 : 49.3f);
                    card.Root.style.marginBottom = 12;
                    grid.Add(card.Root);
                    if (animate) Tween.SlideIn(card.Root, 30, 0.3f, Mathf.Min(0.4f, idx++ * 0.05f));
                }
                if (inStage.Count % 2 == 1 && st != ProductStage.Discontinued)
                {
                    var filler = new VisualElement();
                    filler.style.width = Length.Percent(49.3f);
                    grid.Add(filler);
                }
                group.Add(grid);
                _list.Add(group);
            }
            // drop cards of products that no longer exist
            var gone = new List<int>();
            foreach (var id in _cards.Keys) if (G.ProductById(id) == null) gone.Add(id);
            foreach (var id in gone) _cards.Remove(id);
        }

        private static string GroupTitle(ProductStage st, int n)
        {
            switch (st)
            {
                case ProductStage.Prototyping: return "Prototyping · " + n;
                case ProductStage.Ready: return "Ready to launch · " + n;
                case ProductStage.OnSale: return "On sale · " + n;
                case ProductStage.Clearance: return "Clearance · " + n;
                default: return "Discontinued · " + n;
            }
        }

        private static string GroupNote(ProductStage st)
        {
            switch (st)
            {
                case ProductStage.Prototyping: return "Order the first batch now so stock lands when the prototype is done.";
                case ProductStage.Ready: return "Set the price, venue and marketing. It goes on sale when its first batch lands.";
                case ProductStage.OnSale: return "Watch the weeks of stock. A restock takes about a month.";
                case ProductStage.Clearance: return "No restocks. Retires when the last unit sells.";
                default: return "";
            }
        }

        private VisualElement Empty()
        {
            var c = Kit.Card(32);
            c.style.alignItems = Align.Center;
            c.style.marginTop = 40;
            c.Add(new Icon(IconKind.Products, 56, Theme.TextFaint));
            var t = Kit.Display("Nothing on the line yet", Theme.FsBig, Theme.Text, true);
            t.style.marginTop = 16;
            c.Add(t);
            var d = Kit.Text("Finish a design on the Bench and start its prototype. It appears here with its launch plan and first batch.", Theme.Fs, Theme.TextDim);
            d.style.marginTop = 8; d.style.maxWidth = 560; d.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(d);
            var b = Kit.Button("Open the Bench", () => Shell.Show(ScreenId.Bench), Kit.BtnKind.Primary);
            b.style.marginTop = 18;
            c.Add(b);
            Tween.FadeIn(c, 0.3f);
            return c;
        }

        private void RefreshSummary(Game g, List<Product> mine)
        {
            int onSale = 0, units = 0; double rev = 0, stock = 0, mkt = 0;
            foreach (var p in mine)
            {
                if (g.OnSale(p))
                {
                    onSale++;
                    if (p.Weekly.Count > 0 && p.LaunchWeek + p.Weekly.Count == g.S.Week) units += p.Weekly[p.Weekly.Count - 1];
                    if (p.Stage == (int)ProductStage.OnSale) mkt += p.Marketing;
                }
                rev += p.Revenue;
                stock += Math.Max(0, p.Stock) * p.UnitCost;
            }
            _sOnSale.text = onSale.ToString();
            _sUnits.text = Game.Units(units);
            if (Math.Abs(_shownRev - rev) > 0.5)
            {
                double from = _shownRev < 0 ? rev : _shownRev;
                _shownRev = rev;
                Tween.Count(_sRevenue, from, rev, v => Game.Money(v), _sRevenue);
            }
            _sStock.text = Game.Money(stock);
            _sMkt.text = Game.Money(mkt) + "/wk";
        }

        private string UnitsTip()
        {
            var g = G;
            if (g == null) return "";
            var parts = new List<string>();
            foreach (var p in g.S.Products)
                if (p.Owner < 0 && g.OnSale(p) && p.Weekly.Count > 0) parts.Add(p.Name + " " + Game.Units(p.Weekly[p.Weekly.Count - 1]));
            return parts.Count == 0 ? "Nothing sold last week." : "Units sold last week: " + string.Join(", ", parts) + ".";
        }

        private string StockTip()
        {
            var g = G;
            if (g == null) return "";
            double hold = 0;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stock > 0) hold += p.Stock * p.UnitCost * Defs.HoldingPerWeek;
            return "Unsold units at their unit cost. Warehousing costs 0.5% of this a week (" + Game.Money(hold) + "). Batches still on the way are not counted.";
        }
    }
}
