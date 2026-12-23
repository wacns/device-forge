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
    /// PRODUCTS (docs/VISUAL.md §3.5): one phone large, with its score, sales, boxes and three actions; the others as small
    /// tiles beside it. A tap on a tile makes that phone the large one. Tablet and desktop also show its sales history and
    /// where the sales went. Entry point: Flows.OpenProduct(shell, id) selects a phone and opens this screen.
    /// </summary>
    public sealed class ProductsScreen : Instrument
    {
        public override string Title { get { return "Products"; } }
        public static ProductsScreen Current { get; private set; }

        /// <summary>True while the screen uses its Compact frame (phones, and Regular below 1000 x 600).</summary>
        internal static bool CompactFrame { get; private set; }

        private VisualElement _root, _main, _side, _more, _specs, _empty, _new;
        private ScrollView _sideScroll;
        private readonly Dictionary<int, ProductTile> _tiles = new Dictionary<int, ProductTile>();
        private ProductCard _card;
        private string _order;
        private string _badge;
        private string _moreKey, _specsKey;
        private Game _game;

        // the side column's order: what needs the player first
        private static readonly ProductStage[] Order = { ProductStage.Ready, ProductStage.Prototyping, ProductStage.OnSale, ProductStage.Clearance, ProductStage.Discontinued };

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
            _root = root;
            _tiles.Clear(); _card = null; _order = null; _moreKey = null; _specsKey = null; _game = null;
            var area = Shell.ContentSize;
            CompactFrame = Layout.UseCompactFrame(area);
            var t = Theme.T;
            root.style.flexDirection = FlexDirection.Row;

            _empty = new VisualElement();
            _empty.style.flexGrow = 1;
            _empty.style.display = DisplayStyle.None;
            root.Add(_empty);

            var scroll = Kit.Scroll();
            scroll.style.flexGrow = 1; scroll.style.flexShrink = 1; scroll.style.flexBasis = 0; scroll.style.minWidth = 0;
            scroll.contentContainer.style.flexGrow = 1;
            _main = scroll;
            root.Add(scroll);
            _more = new VisualElement();
            _specs = new VisualElement();
            _specs.style.marginTop = t.Gap;

            _sideScroll = Kit.Scroll();
            _sideScroll.style.flexGrow = 0; _sideScroll.style.flexShrink = 0;
            _sideScroll.style.width = CompactFrame ? Mathf.Clamp(area.x * 0.23f, 122, 200) : Layout.Wide ? 320 : 240;
            _sideScroll.style.marginLeft = t.Gap;
            _side = _sideScroll.contentContainer;
            root.Add(_sideScroll);

            // the next phone starts here too
            _new = new Kit.PicCard("parts/phone_unfinished", "New phone", null, () => Shell.Show(ScreenId.Bench), true, 40);
            _new.name = "product-new";
        }

        public override void OnLayout()
        {
            if (_root == null || Layout.Wide) return;
            if (Layout.UseCompactFrame(Shell.ContentSize) == CompactFrame) return;
            _root.Clear();
            Build(_root);
            Refresh();
        }

        public override void OnShow()
        {
            Current = this;
            _order = null;   // run the entrance again
        }

        public override void OnHide()
        {
            // the launch sheet's stages are big; a set piece on screen may still be standing on one
            if (!SetPieces.SetPiece.IsOpen && !Shell.ModalOpen) Art.Release("scenes/set_");
        }

        public override void Refresh()
        {
            var g = G;
            if (g == null || _side == null) return;
            // a new game, name or colour: the phones carry the company's badge, so draw their tiles again
            string badge = g.S.CompanyName + "|" + g.S.CompanyColor;
            if (_game != g || _badge != badge) { _game = g; _badge = badge; _tiles.Clear(); _card = null; _order = null; }

            var mine = new List<Product>();
            foreach (var st in Order)
            {
                int from = mine.Count;
                foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stage == (int)st) mine.Add(p);
                mine.Sort(from, mine.Count - from, Comparer<Product>.Create((a, b) => b.Id.CompareTo(a.Id)));
            }
            bool none = mine.Count == 0;
            _empty.style.display = none ? DisplayStyle.Flex : DisplayStyle.None;
            _main.style.display = _sideScroll.style.display = none ? DisplayStyle.None : DisplayStyle.Flex;
            if (none)
            {
                if (_empty.childCount == 0) _empty.Add(Kit.Empty("scenes/empty_products", "No phones yet", "Build one", () => Shell.Show(ScreenId.Bench), "icons/nav_bench"));
                return;
            }
            var sel = g.ProductById(Session.SelectedProductId);
            if (sel == null || sel.Owner >= 0) Session.SelectedProductId = PickDefault(mine);

            string order = "";
            foreach (var p in mine) order += p.Id + ",";
            if (order != _order) { bool first = _order == null; _order = order; LayoutTiles(mine, first); }
            foreach (var x in _tiles.Values) { x.Sync(); x.Selected = x.Id == Session.SelectedProductId; }
            ShowMain(false);
        }

        private void ShowMain(bool animate)
        {
            var p = G.ProductById(Session.SelectedProductId);
            if (p == null) return;
            if (_card == null || _card.Id != p.Id || _card.Root.parent != _main)
            {
                _main.Clear();
                _card = new ProductCard(p.Id, Shell);
                _card.Root.style.flexGrow = CompactFrame ? 1 : 0;
                _main.Add(_card.Root);
                _more.Clear(); _moreKey = null;
                _main.Add(_more);
                _specs.Clear(); _specsKey = null;
                _main.Add(_specs);
                if (animate) Tween.PopIn(_card.Root, 0.18f);
            }
            _card.Sync();
            // room below the card: its history (on a phone it is behind the "?")
            if (CompactFrame) return;
            // the specs change with the shop, not with the week: once a quarter, so that a choice made there stays
            string specs = p.Id + "|" + G.S.Week / 13 + "|" + p.Stage;
            if (specs != _specsKey)
            {
                _specsKey = specs;
                _specs.Clear();
                var card = Kit.Card(16);
                card.Add(ProductDetail.Inside(Shell, G, p, Shell.ContentSize.x - _sideScroll.style.width.value.value - 2 * Theme.T.Pad - 32));
                _specs.Add(card);
            }
            string key = p.Id + "|" + G.S.Week + "|" + p.Stage + "|" + p.Price;
            if (key == _moreKey) return;
            bool first = _moreKey == null;
            _moreKey = key;
            _more.Clear();
            if (p.LaunchWeek >= 0) _more.Add(ProductDetail.History(G, p, first));
        }

        public void SelectionChanged()
        {
            foreach (var x in _tiles.Values) x.Selected = x.Id == Session.SelectedProductId;
            if (G != null && _main != null && _main.style.display != DisplayStyle.None) ShowMain(true);
        }

        /// <summary>Shows a phone's tile and pulses its card.</summary>
        public void Reveal(int id)
        {
            ProductTile x;
            if (_tiles.TryGetValue(id, out x)) _sideScroll.schedule.Execute(() => { if (x.panel != null) _sideScroll.ScrollTo(x); }).StartingIn(60);
            var card = _card;
            if (card != null && card.Id == id) _main.schedule.Execute(() => { if (card.Root.panel != null) Tween.Pulse(card.Root, 0.02f, 0.4f); }).StartingIn(400);
        }

        private static int PickDefault(List<Product> mine)
        {
            // what most needs attention: ready to launch, then the newest on sale, then anything
            foreach (var p in mine) if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) return p.Id;
            Product best = null;
            foreach (var p in mine) if (p.Stage == (int)ProductStage.OnSale && (best == null || p.LaunchWeek > best.LaunchWeek)) best = p;
            return best != null ? best.Id : mine[0].Id;
        }

        private void LayoutTiles(List<Product> mine, bool animate)
        {
            _side.Clear();
            var gone = new List<int>(_tiles.Keys);
            int idx = 0;
            foreach (var p in mine)
            {
                gone.Remove(p.Id);
                ProductTile x;
                if (!_tiles.TryGetValue(p.Id, out x)) { x = new ProductTile(p, id => { Session.SelectedProductId = id; SelectionChanged(); }); _tiles[p.Id] = x; }
                x.style.marginBottom = Theme.T.Gap;
                _side.Add(x);
                if (animate) Tween.SlideIn(x, 30, 0.3f, Mathf.Min(0.4f, idx++ * 0.05f));
            }
            foreach (int id in gone) _tiles.Remove(id);
            _side.Add(_new);
        }
    }

    /// <summary>A small tile for a phone in the side column: the phone, its name and one picture that says what it is doing.</summary>
    public sealed class ProductTile : VisualElement
    {
        public readonly int Id;
        private readonly Label _name, _text;
        private readonly Picture _state;

        public ProductTile(Product p, Action<int> tap)
        {
            Id = p.Id;
            name = "product-tile-" + p.Id;
            AddToClassList("df-card");
            AddToClassList("df-card--hover");
            Kit.Radius(this, Theme.T.Radius);
            Kit.Pad(this, 5);
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            float h = ProductsScreen.CompactFrame ? 50 : 76;
            style.minHeight = h + 10;
            Add(SellUi.Phone(p.Design, h));
            var c = new VisualElement();
            c.pickingMode = PickingMode.Ignore;
            c.style.marginLeft = 6; c.style.flexShrink = 1; c.style.flexGrow = 1; c.style.minWidth = 0;
            _name = Kit.Display(p.Name, Theme.Fs, Theme.Text, true);
            _name.style.whiteSpace = WhiteSpace.NoWrap; _name.style.overflow = Overflow.Hidden; _name.style.textOverflow = TextOverflow.Ellipsis;
            _name.AddToClassList("df-ellipsis");
            c.Add(_name);
            var r = SellUi.Flex();
            r.pickingMode = PickingMode.Ignore;
            _state = Kit.Pic("icons/stat_sales", Theme.T.ChipPic);
            r.Add(_state);
            _text = Kit.Display("", Theme.FsSmall, Theme.Text);
            _text.style.marginLeft = 4; _text.style.whiteSpace = WhiteSpace.NoWrap;
            r.Add(_text);
            c.Add(r);
            Add(c);
            Kit.Click(this, () => tap(Id));
        }

        public bool Selected { set { EnableInClassList("df-card--selected", value); } }

        public void Sync()
        {
            var g = Session.G;
            var p = g?.ProductById(Id);
            if (p == null) return;
            _name.text = p.Name;
            string key, text;
            switch ((ProductStage)p.Stage)
            {
                case ProductStage.Prototyping:
                    key = "people/pip_work"; text = Math.Max(1, p.ReadyWeek - g.S.Week) + " wk";
                    break;
                case ProductStage.Ready:
                    if (!p.LaunchCommitted) { key = "icons/state_new"; text = "Launch"; }
                    else if (p.Batches.Count > 0) { key = "icons/stat_delivery"; text = Math.Max(1, ProductCard.FirstArrival(p) - g.S.Week) + " wk"; }
                    else { key = "icons/state_warn"; text = "No boxes"; }
                    break;
                case ProductStage.OnSale:
                case ProductStage.Clearance:
                    bool empty = p.Stock - p.BulkReserved <= 0;
                    key = empty ? "icons/state_soldout" : p.Stage == (int)ProductStage.Clearance ? "icons/stat_price" : g.WeeksOfStock(p) < 3 ? "icons/state_warn" : "icons/stat_sales";
                    text = empty ? "Sold out" : Game.Units(p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0);
                    break;
                default:
                    key = "icons/state_ok"; text = Game.Units(p.Units);
                    break;
            }
            _state.Key = key;
            if (_text.text != text) _text.text = text;
            style.opacity = p.Stage == (int)ProductStage.Discontinued ? 0.75f : 1f;
        }
    }
}
