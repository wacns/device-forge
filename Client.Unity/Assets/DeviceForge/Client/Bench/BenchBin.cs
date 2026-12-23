using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>One tile of the parts shelf, as the owner wants it shown.</summary>
    public sealed class BenchTile
    {
        /// <summary>A PartKind, or one of BenchBin.Battery, Flash, Seal, More.</summary>
        public int Id;
        public string Name, Key, Price, PriceKey;
        public Color Accent;
        /// <summary>In the phone; needed and missing; a better one is there; in the hand; only a look ahead.</summary>
        public bool On, Must, Star, Holding, Ahead;
        /// <summary>It can be dragged onto the board.</summary>
        public bool Drag;
        public string Tip;
    }

    /// <summary>
    /// The parts shelf (docs/VISUAL.md §3.2, docs/DEPTH.md 7.3): a picture tile for every part the company owns and this
    /// shape can carry, needed ones first, then a look at the next extra. A tile shows the part, its plain name, what it costs,
    /// a tick when it is in the phone and a star when a better one is there.
    ///
    /// Drag a tile onto the board, or tap it: the owner decides what a tap does. Two looks: a grid, three across (the phone's
    /// panel, scrolls down) and one row (under the board on tablets and desktops, scrolls sideways). A drag is told from a
    /// scroll (LAYOUT §5.3): a move toward the board, or a 300 ms press, is a drag; when there is nothing to scroll every move
    /// is. Tiles are named part-chip, part-radio, part-battery, part-camera ... (BenchModel.PartId).
    /// </summary>
    public sealed class BenchBin : VisualElement
    {
        // tiles that are not a PartKind
        public const int Battery = 100, Flash = 101, Seal = 102, More = 103;

        /// <summary>kind, pointer id, world position, touch, moved (the finger already travelled).</summary>
        public Action<PartKind, int, Vector2, bool, bool> BeginDrag;
        /// <summary>A tap on a tile.</summary>
        public Action<int> Tapped;
        /// <summary>+1 when the board is to the right of the shelf, -1 to the left, 0 above it.</summary>
        public int TowardBoard = -1;

        private readonly bool _row;
        private readonly List<Tile> _tiles = new List<Tile>();
        private readonly ScrollView _scroll;
        private bool _readOnly;

        // drag-vs-scroll for a pressed tile
        private int _pending = -1, _pendingId = -1;
        private bool _pendingTouch;
        private Vector2 _p0, _pLast;
        private IVisualElementScheduledItem _longPress;
        private VisualElement _watched;      // the panel's root: it hears the finger wherever it goes, also over the lesson's shade

        private sealed class Tile
        {
            public BenchTile T;
            public VisualElement Root, Art, Words;
            public Picture Pic, PricePic;
            public Label Name, Price;
        }

        public static string NameOf(int id)
        {
            return "part-" + (id == Battery ? "battery" : id == Flash ? "flash" : id == Seal ? "seal" : id == More ? "more" : BenchModel.PartId[id]);
        }

        public BenchBin(bool row)
        {
            _row = row;
            name = "bench-parts";
            style.minHeight = 0;
            style.flexShrink = row ? 0 : 1;
            if (!row) style.flexGrow = 1;
            _scroll = row ? new ScrollView(ScrollViewMode.Horizontal) : Kit.Scroll();
            if (row)
            {
                _scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                _scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                _scroll.touchScrollBehavior = ScrollView.TouchScrollBehavior.Clamped;
                _scroll.style.flexGrow = 1;
            }
            else
            {
                _scroll.contentContainer.style.flexWrap = Wrap.Wrap;
            }
            _scroll.contentContainer.style.flexDirection = FlexDirection.Row;
            Add(_scroll);
            RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.size));
            RegisterCallback<DetachFromPanelEvent>(_ => ClearPending());
        }

        public bool Filled { get { return _tiles.Count > 0; } }

        /// <summary>The tile of a part, or the shelf itself when it is not there.</summary>
        public VisualElement TileOf(int id)
        {
            foreach (var t in _tiles) if (t.T.Id == id) return t.Root;
            return this;
        }

        private Tile Build(BenchTile d)
        {
            var t = new Tile { T = d };
            var root = new VisualElement { name = NameOf(d.Id) };
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundColor = Theme.Well;
            root.style.flexShrink = 0;
            Kit.Radius(root, Theme.T.RadiusCtl);
            Kit.Border(root, Theme.Raised2, 3);

            t.Art = new VisualElement { pickingMode = PickingMode.Ignore };
            t.Art.style.flexGrow = 1;
            t.Art.style.alignItems = Align.Center;
            t.Art.style.justifyContent = Justify.Center;
            var c = d.Accent;
            Kit.PaintGradient(t.Art, c, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f));
            t.Pic = Kit.Pic(d.Key, _row ? (Layout.Wide ? 92 : 78) : 52);
            t.Art.Add(t.Pic);
            root.Add(t.Art);

            t.Words = new VisualElement { pickingMode = PickingMode.Ignore };
            t.Words.style.flexShrink = 0;
            t.Words.style.flexDirection = _row ? FlexDirection.Row : FlexDirection.Column;
            t.Words.style.alignItems = Align.Center;
            t.Words.style.justifyContent = _row ? Justify.SpaceBetween : Justify.Center;
            t.Words.style.paddingLeft = t.Words.style.paddingRight = _row ? 8 : 2;
            t.Words.style.height = _row ? 26 : 34;
            t.Name = Kit.Display("", _row ? Theme.FsSmall : Theme.FsTiny, Theme.Text, true);
            t.Name.style.overflow = Overflow.Hidden;
            t.Name.style.textOverflow = TextOverflow.Ellipsis;
            t.Name.style.maxWidth = Length.Percent(100);
            t.Name.style.flexShrink = 1;
            t.Name.AddToClassList("df-ellipsis");
            t.Words.Add(t.Name);
            var price = new VisualElement { pickingMode = PickingMode.Ignore };
            price.style.flexDirection = FlexDirection.Row;
            price.style.alignItems = Align.Center;
            price.style.flexShrink = 0;
            t.PricePic = Kit.Pic(null, 14);
            t.PricePic.style.marginRight = 2;
            price.Add(t.PricePic);
            t.Price = Kit.Display("", _row ? Theme.FsSmall : Theme.FsTiny, Theme.TextDim);
            price.Add(t.Price);
            t.Words.Add(price);
            foreach (var l in new[] { t.Name, t.Price }) { l.pickingMode = PickingMode.Ignore; l.style.whiteSpace = WhiteSpace.NoWrap; }
            root.Add(t.Words);

            root.RegisterCallback<PointerDownEvent>(e => OnPress(e, t));
            Kit.Click(root, () => { ClearPending(); Tapped?.Invoke(t.T.Id); });
            if (!Layout.Touch) Kit.BenchTip(root, () => t.T.Tip);
            t.Root = root;
            return t;
        }

        /// <summary>
        /// Phones: three tiles across; two rows fill the panel, and when there are more the third one peeks out, so that it is
        /// plain that the shelf goes on. Tablets and desktops: one row that fills the width or scrolls sideways.
        /// </summary>
        private void Fit(Vector2 size)
        {
            if (size.x < 20 || size.y < 20 || _tiles.Count == 0) return;
            int n = _tiles.Count;
            if (_row)
            {
                float gapR = Theme.T.GapS + 2, wr = Mathf.Max(96, Mathf.Floor((size.x - (n - 1) * gapR) / n));
                for (int i = 0; i < n; i++)
                {
                    var r = _tiles[i].Root.style;
                    r.width = wr; r.height = size.y;
                    r.marginLeft = i > 0 ? gapR : 0;
                }
                return;
            }
            const float gap = 6;
            bool more = n > 6;
            float w = Mathf.Floor((size.x - 2 * gap - (more ? 10 : Layout.Compact ? 4 : 8)) / 3);
            float h = Mathf.Clamp(Mathf.Floor(more ? (size.y - 2 * gap - 22) / 2 : (size.y - gap - 1) / 2), 74, 132);
            float pic = Mathf.Clamp(Mathf.Min(h - 34 - 6, w - 10), 30, 84);
            for (int i = 0; i < n; i++)
            {
                var t = _tiles[i];
                t.Root.style.width = w; t.Root.style.height = h;
                t.Root.style.marginRight = i % 3 < 2 ? gap : 0;
                t.Root.style.marginBottom = i / 3 < (n - 1) / 3 ? gap : 0;
                t.Pic.SetSize(pic);
            }
        }

        // ---------------------------------------------------------------- press: tap, drag or scroll

        private void OnPress(PointerDownEvent e, Tile t)
        {
            if (e.button != 0) return;
            ClearPending();
            if (!t.T.Drag || _readOnly) return;   // taps only
            _pending = t.T.Id;
            _pendingId = e.pointerId;
            _pendingTouch = Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse;
            _p0 = _pLast = e.position;
            Watch(true);
            if (!_pendingTouch) return;
            int id = e.pointerId, kind = _pending;
            _longPress = schedule.Execute(() =>
            {
                if (_pending != kind || _pendingId != id) return;
                ClearPending();
                if (Finger.Down(id)) BeginDrag?.Invoke((PartKind)kind, id, _pLast, true, false);   // held still: lifted, but letting go now is a tap
            }).StartingIn(300);
        }

        /// <summary>While a press is undecided the whole panel is watched: a quick flick leaves the tile before the tile hears of it.</summary>
        private void Watch(bool on)
        {
            if (_watched != null)
            {
                _watched.UnregisterCallback<PointerMoveEvent>(OnPendingMove, TrickleDown.TrickleDown);
                _watched.UnregisterCallback<PointerUpEvent>(OnPendingUp, TrickleDown.TrickleDown);
                _watched.UnregisterCallback<PointerCancelEvent>(OnPendingCancel, TrickleDown.TrickleDown);
                _watched = null;
            }
            if (!on || panel == null) return;
            _watched = panel.visualTree;
            _watched.RegisterCallback<PointerMoveEvent>(OnPendingMove, TrickleDown.TrickleDown);
            _watched.RegisterCallback<PointerUpEvent>(OnPendingUp, TrickleDown.TrickleDown);
            _watched.RegisterCallback<PointerCancelEvent>(OnPendingCancel, TrickleDown.TrickleDown);
        }

        private void OnPendingUp(PointerUpEvent e) { if (e.pointerId == _pendingId) ClearPending(); }
        private void OnPendingCancel(PointerCancelEvent e) { if (e.pointerId == _pendingId) ClearPending(); }

        private bool CanScroll
        {
            get
            {
                var c = _scroll.contentContainer.layout; var v = _scroll.contentViewport.layout;
                return _row ? c.width > v.width + 2 : c.height > v.height + 2;
            }
        }

        private void OnPendingMove(PointerMoveEvent e)
        {
            if (_pending < 0 || e.pointerId != _pendingId) return;
            _pLast = e.position;
            var d = (Vector2)e.position - _p0;
            if (d.sqrMagnitude < 64) return;
            int k = _pending, id = _pendingId;
            bool touch = _pendingTouch;
            ClearPending();
            bool toBoard = TowardBoard == 0 ? -d.y > Mathf.Abs(d.x) * 0.6f : Mathf.Abs(d.x) > Mathf.Abs(d.y) && Mathf.Sign(d.x) == Mathf.Sign(TowardBoard);
            if (touch && CanScroll && !toBoard) return;   // the scroll view scrolls
            BeginDrag?.Invoke((PartKind)k, id, e.position, touch, true);
            e.StopPropagation();
        }

        private void ClearPending()
        {
            _pending = -1;
            _pendingId = -1;
            _longPress?.Pause();
            Watch(false);
        }

        // ---------------------------------------------------------------- data in

        public void Set(List<BenchTile> tiles, bool readOnly)
        {
            _readOnly = readOnly;
            bool same = tiles.Count == _tiles.Count;
            for (int i = 0; same && i < tiles.Count; i++) same = tiles[i].Id == _tiles[i].T.Id;
            if (!same)
            {
                ClearPending();
                _scroll.contentContainer.Clear();
                _tiles.Clear();
                foreach (var d in tiles)
                {
                    var t = Build(d);
                    _tiles.Add(t);
                    _scroll.Add(t.Root);
                }
                Fit(layout.size);
            }
            for (int i = 0; i < _tiles.Count; i++)
            {
                var t = _tiles[i];
                var d = t.T = tiles[i];
                t.Pic.Key = d.Key;
                t.Name.text = d.Name;
                t.Price.text = d.Price;
                t.PricePic.Key = d.PriceKey;
                t.PricePic.style.display = d.PriceKey == null ? DisplayStyle.None : DisplayStyle.Flex;
                bool star = d.Star && !readOnly;
                Kit.Border(t.Root, d.Holding || (d.Must && !readOnly) ? Theme.Amber : Theme.Raised2, 3);
                Kit.BenchCorner(t.Art, "in", d.On && !d.Must ? "icons/state_ok" : null, 20, false);
                Kit.BenchCorner(t.Art, "new", star ? "icons/state_new" : null, 24, true);
                // on the shelf it is bright, in the phone it steps back a little, what is still ahead is a shadow
                t.Pic.style.opacity = d.Ahead ? 0.45f : d.On && !star ? 0.8f : 1f;
                t.Root.style.opacity = readOnly ? 0.75f : 1f;
            }
        }
    }
}
