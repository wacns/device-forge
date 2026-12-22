using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The parts shelf (docs/VISUAL.md §3.2): six picture tiles, the five parts and the battery. A tile shows the part, its
    /// plain name, what it costs, a tick when it is in the phone and a star when a better one has been invented.
    ///
    /// Drag a tile onto the board, or tap it: the owner decides what a tap does (put it in, change to the better one, open
    /// the part). Two looks: a grid of three by two (the phone's panel) and one row (under the board on tablets and desktops).
    /// Inside the grid a drag is told from a scroll (LAYOUT §5.3): a mostly sideways move toward the board, or a 300 ms press,
    /// is a drag; when there is nothing to scroll every move is. Tiles are named part-chip, part-radio, part-sound, part-buzz,
    /// part-infrared and part-battery.
    /// </summary>
    public sealed class BenchBin : VisualElement
    {
        /// <summary>The battery's index after the five part kinds.</summary>
        public const int Battery = 5;
        private const int Count = 6;

        /// <summary>kind, pointer id, world position, touch, moved (the finger already travelled).</summary>
        public Action<PartKind, int, Vector2, bool, bool> BeginDrag;
        /// <summary>A tap on a tile: a part kind or <see cref="Battery"/>.</summary>
        public Action<int> Tapped;
        /// <summary>+1 when the board is to the right of the shelf, -1 to the left, 0 above it (every direction but down drags).</summary>
        public int TowardBoard = -1;

        private readonly bool _row;
        private readonly Tile[] _tiles = new Tile[Count];
        private readonly ScrollView _scroll;
        private bool _readOnly;

        // drag-vs-scroll for a pressed tile
        private int _pending = -1, _pendingId = -1;
        private bool _pendingTouch;
        private Vector2 _p0, _pLast;
        private IVisualElementScheduledItem _longPress;

        private sealed class Tile
        {
            public VisualElement Root, Art, Words;
            public Picture Pic;
            public Label Name, Price;
            public bool Placed;
        }

        private static readonly string[] Names = { "part-chip", "part-radio", "part-sound", "part-buzz", "part-infrared", "part-battery" };

        public BenchBin(bool row)
        {
            _row = row;
            style.minHeight = 0;
            VisualElement host = this;
            if (row)
            {
                style.flexDirection = FlexDirection.Row;
                style.flexShrink = 0;
            }
            else
            {
                style.flexGrow = 1;
                _scroll = Kit.Scroll();
                _scroll.contentContainer.style.flexDirection = FlexDirection.Row;
                _scroll.contentContainer.style.flexWrap = Wrap.Wrap;
                _scroll.contentContainer.style.justifyContent = Justify.SpaceBetween;
                Add(_scroll);
                host = _scroll.contentContainer;
                RegisterCallback<GeometryChangedEvent>(e => FitGrid(e.newRect.size));
            }
            for (int i = 0; i < Count; i++)
            {
                _tiles[i] = BuildTile(i);
                host.Add(_tiles[i].Root);
            }

            // watch the press from above the scroll view, which may capture the pointer to scroll
            RegisterCallback<PointerMoveEvent>(OnPendingMove, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => ClearPending(), TrickleDown.TrickleDown);
            RegisterCallback<PointerCancelEvent>(_ => ClearPending(), TrickleDown.TrickleDown);
        }

        /// <summary>The tile of a part kind, or of the battery.</summary>
        public VisualElement TileOf(int i) { return _tiles[Mathf.Clamp(i, 0, Count - 1)].Root; }

        private Tile BuildTile(int i)
        {
            var t = new Tile();
            var c = i == Battery ? ArtKeys.CellsC : BenchArt.PartAccent((PartKind)i);
            var root = new VisualElement { name = Names[i] };
            root.style.overflow = Overflow.Hidden;
            root.style.backgroundColor = Theme.Well;
            Kit.Radius(root, Theme.T.RadiusCtl);
            Kit.Border(root, Theme.Raised2, 3);
            if (_row)
            {
                root.style.flexGrow = 1; root.style.flexBasis = 0; root.style.minWidth = 0;
                if (i > 0) root.style.marginLeft = Theme.T.GapS + 2;
            }

            t.Art = new VisualElement { pickingMode = PickingMode.Ignore };
            t.Art.style.flexGrow = 1;
            t.Art.style.alignItems = Align.Center;
            t.Art.style.justifyContent = Justify.Center;
            Kit.PaintGradient(t.Art, c, new Color(c.r * 0.6f, c.g * 0.6f, c.b * 0.6f));
            t.Pic = Kit.Pic(i == Battery ? ArtKeys.Cells(1) : ArtKeys.Part((PartKind)i, 1), _row ? (Layout.Wide ? 92 : 78) : 52);
            t.Art.Add(t.Pic);
            root.Add(t.Art);

            t.Words = new VisualElement { pickingMode = PickingMode.Ignore };
            t.Words.style.flexShrink = 0;
            t.Words.style.flexDirection = _row ? FlexDirection.Row : FlexDirection.Column;
            t.Words.style.alignItems = Align.Center;
            t.Words.style.justifyContent = _row ? Justify.SpaceBetween : Justify.Center;
            t.Words.style.paddingLeft = t.Words.style.paddingRight = _row ? 8 : 2;
            t.Words.style.height = _row ? 26 : 32;
            t.Name = Kit.Display(i == Battery ? "Battery" : BenchModel.PartName[i], _row ? Theme.FsSmall : Theme.FsTiny, Theme.Text, true);
            t.Price = Kit.Display("", _row ? Theme.FsSmall : Theme.FsTiny, Theme.TextDim);
            foreach (var l in new[] { t.Name, t.Price })
            {
                l.pickingMode = PickingMode.Ignore;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                t.Words.Add(l);
            }
            root.Add(t.Words);

            root.RegisterCallback<PointerDownEvent>(e => OnPress(e, i));
            Kit.Click(root, () => { ClearPending(); Tapped?.Invoke(i); });
            if (!Layout.Touch) Kit.BenchTip(root, () => i == Battery ? "Battery: tap to change it or move it." : BenchModel.PartName[i] + ": " + BenchModel.PartBlurb[i] + "\n" + BenchModel.PartRule[i] + ".");
            t.Root = root;
            return t;
        }

        /// <summary>Three tiles across and two down, filling the panel; on the lowest phones they keep a size a finger can hit and scroll.</summary>
        private void FitGrid(Vector2 size)
        {
            if (size.x < 20 || size.y < 20) return;
            const float gap = 6;
            float w = Mathf.Floor((size.x - 2 * gap - (Layout.Compact ? 4 : 8)) / 3);
            float h = Mathf.Clamp(Mathf.Floor((size.y - gap - 1) / 2), 72, 132);
            float pic = Mathf.Clamp(Mathf.Min(h - 32 - 6, w - 10), 30, 84);
            for (int i = 0; i < Count; i++)
            {
                var t = _tiles[i];
                t.Root.style.width = w; t.Root.style.height = h;
                t.Root.style.marginBottom = i < 3 ? gap : 0;
                t.Pic.SetSize(pic);
            }
        }

        // ---------------------------------------------------------------- press: tap, drag or scroll

        private void OnPress(PointerDownEvent e, int i)
        {
            if (e.button != 0) return;
            ClearPending();
            if (i == Battery || _readOnly || _tiles[i].Placed) return;   // taps only
            _pending = i;
            _pendingId = e.pointerId;
            _pendingTouch = Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse;
            _p0 = _pLast = e.position;
            if (!_pendingTouch) return;
            _longPress = schedule.Execute(() =>
            {
                if (_pending != i || _pendingId < 0) return;
                int id = _pendingId;
                ClearPending();
                BeginDrag?.Invoke((PartKind)i, id, _pLast, true, true);
            }).StartingIn(300);
        }

        private bool CanScroll { get { return _scroll != null && _scroll.contentContainer.layout.height > _scroll.contentViewport.layout.height + 2; } }

        private void OnPendingMove(PointerMoveEvent e)
        {
            if (_pending < 0 || e.pointerId != _pendingId) return;
            _pLast = e.position;
            var d = (Vector2)e.position - _p0;
            if (d.sqrMagnitude < 64) return;
            int k = _pending, id = _pendingId;
            bool touch = _pendingTouch;
            ClearPending();
            bool toBoard = TowardBoard == 0 ? d.y < Mathf.Abs(d.x) : Mathf.Abs(d.x) > Mathf.Abs(d.y) && Mathf.Sign(d.x) == Mathf.Sign(TowardBoard);
            if (touch && CanScroll && !toBoard) return;   // the scroll view scrolls
            BeginDrag?.Invoke((PartKind)k, id, e.position, touch, true);
            e.StopPropagation();
        }

        private void ClearPending()
        {
            _pending = -1;
            _pendingId = -1;
            _longPress?.Pause();
        }

        // ---------------------------------------------------------------- data in

        /// <summary>better: which tiles have a better part to change to (the five kinds, then the battery).</summary>
        public void Set(BenchSnap s, bool readOnly, bool batteryTool, int armed, bool[] better)
        {
            _readOnly = readOnly;
            for (int i = 0; i < Count; i++)
            {
                var t = _tiles[i];
                bool must = false, on;
                if (i == Battery)
                {
                    on = s.B.BatW > 0;
                    must = s.B.BatteryCells < Defs.MinBatteryCells;
                    t.Pic.Key = ArtKeys.Cells(s.D.CellsTier);
                    t.Price.text = s.B.Hours.ToString("0.0") + " h";
                }
                else
                {
                    var bp = s.Parts[i];
                    on = bp.Placed;
                    must = !on && (i == (int)PartKind.Soc || i == (int)PartKind.Radio);
                    t.Pic.Key = ArtKeys.Part((PartKind)i, bp.Tier);
                    t.Price.text = (on ? "$" : "+$") + bp.Cost.ToString("0");
                }
                t.Placed = i != Battery && on;
                bool holding = i == Battery ? batteryTool : armed == i;
                bool star = better[i] && !readOnly;
                Kit.Border(t.Root, holding || (must && !readOnly) ? Theme.Amber : Theme.Raised2, 3);
                Kit.BenchCorner(t.Art, "in", on && !must ? "icons/state_ok" : null, 20, false);
                Kit.BenchCorner(t.Art, "new", star ? "icons/state_new" : null, 24, true);
                // on the shelf it is bright, in the phone it steps back a little
                t.Pic.style.opacity = on && !star ? 0.8f : 1f;
                t.Root.style.opacity = readOnly ? 0.75f : 1f;
            }
        }
    }
}
