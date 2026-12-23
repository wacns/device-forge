using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Board (§5.2, §5.5): the device lying open, made of pictures (docs/VISUAL.md §3.2): the green board with its aerial at
    /// the top end and the keys at the other, every part as its picture, the battery as a wall of cells, wasted cells and hot
    /// spots. Parts are dragged in from the shelf or moved on the board; a ghost shows where they will land. The board edits the
    /// Design in place and raises Edited; the owner re-evaluates and calls SetResult.
    ///
    /// Layers, bottom to top: the body (drawn), board pictures, cells and part plates (drawn), part pictures, marks (drawn:
    /// outlines, ghosts, armed cells), notes. The cell grid has a touchable pitch, not a true scale (docs/LAYOUT.md §4.2). On
    /// Compact the board lies on its side (the device's top on the left); elsewhere it turns when that gives a bigger pitch.
    /// Below a 36 u pitch it enters zoom mode: 1.5x or more, one-finger pan on empty cells, pinch, [+]/[-] and a minimap.
    /// Every cell-to-screen conversion goes through <see cref="CellRect"/>, <see cref="CellPt"/> and <see cref="ToCell"/>,
    /// so the rotation, pitch, zoom and pan live in one place; the Design stays in device coordinates.
    ///
    /// Touch (§5.3): a dragged part rides 24 u above the finger; a tap on a part selects it; tap-to-place for an armed
    /// part or the battery tool; a second finger rotates the part being dragged; a part dragged off the board is removed.
    /// </summary>
    public sealed class BenchBoard : Drawn
    {
        public Design D;
        public BenchResult B;
        public bool ReadOnly;
        public List<int> MiniPicks;
        public Func<Design, BenchResult> Eval;

        public int Selection = -1;
        public bool BatteryTool;
        /// <summary>The part kind armed from the bin (tap-to-place), or -1.</summary>
        public int ArmedKind { get; private set; } = -1;

        /// <summary>0 = portrait, 1 = on its side (top on the left), 2 = whichever gives the bigger pitch.</summary>
        public int Orient;
        public bool Sideways { get; private set; }
        /// <summary>True while the fitted pitch is under 36 u: the board is magnified and pans.</summary>
        public bool ZoomMode { get; private set; }
        /// <summary>The drawn cell pitch in u (after zoom).</summary>
        public float Pitch { get { return _cell; } }
        /// <summary>The pitch that fits the view without zoom.</summary>
        public float FitPitch { get { return _fitCell; } }
        /// <summary>The last part taken off the board.</summary>
        public Placement LastRemoved { get; private set; }

        /// <summary>Raised just before the board writes to the design (the owner keeps the state for Undo).</summary>
        public event Action BeforeEdit;
        /// <summary>Raised after any change to the design: "place", "move", "rotate", "remove", "battery".</summary>
        public event Action<string> Edited;
        /// <summary>Raised when the selection, the armed part or a tool changes (no re-evaluation needed).</summary>
        public event Action SelectionChanged;
        /// <summary>The part riding the finger outside the board: world position, picture, "letting go takes it off", visible.</summary>
        public Action<Vector2, string, bool, bool> Float;
        /// <summary>The first lesson: a missing part snaps into its socket from 60 u away, and a drop that misses asks <see cref="Missed"/>.</summary>
        public bool EasySocket;
        public Func<PartKind, bool> Missed;
        /// <summary>A part that is not on the board was pressed on the shelf and let go without moving: the same as a tap on its tile.</summary>
        public Action<PartKind> Tapped;

        public const float FingerLift = 24;

        // layout (local u)
        private Rect _body, _grid, _keypad, _content;
        private float _cell, _fitCell;
        private int _cols, _rows;
        private float _zoom = 1;
        private Vector2 _pan;

        // hover (mouse)
        private int _hx = -1, _hy = -1;
        private Vector2 _pointer;

        // press and drag
        private enum DragKind { None, NewPart, MovePart, Battery }
        private enum Press { None, Part, Empty, Pinch }
        private DragKind _drag;
        private Press _press;
        private int _pressId = -1;
        private int _dragIndex = -1;
        private PartKind _dragKind;
        private int _dw, _dh;
        private Vector2 _grab;              // grab offset in cells from the footprint's top-left (mouse)
        private int _gx = int.MinValue, _gy = int.MinValue;
        private bool _ghostOn, _ghostFits, _ghostLegal, _moved, _touchPtr;
        private string _ghostWhy;
        private int _pointerId = -1;
        private Vector2 _downLocal, _lastLocal;
        private BenchResult _previewB;
        // pinch
        private int _pinchB = -1;
        private Vector2 _pinchPosA, _pinchPosB;
        private float _pinchDist, _pinchZoom;

        // armed placement: the cells some legal placement of the armed part would cover
        private bool[] _armCells;
        private bool[] _dragCells;         // the same for the part in the hand

        // animation
        private float _time, _idle;        // _idle: how long something is held while no finger is down
        private int _flash = -1;
        private float _flashUntil;
        private string _msg;
        private Color _msgColor;
        private float _msgUntil;

        // layers and children
        private readonly VisualElement _baseLayer, _socketLayer, _cellLayer, _wasteLayer, _partLayer, _hotLayer;
        private readonly Layer _plates, _over;
        private readonly Picture _basePic, _antenna, _keys, _hinge, _lock, _ghostPic;
        private readonly Picture[] _sockets = new Picture[2];       // the radio's and the chip's
        private readonly Rect[] _socketRect = new Rect[2];
        private readonly Placement[] _socketAt = new Placement[2];
        private readonly List<Picture> _cellPics = new List<Picture>(), _wastePics = new List<Picture>(), _partPics = new List<Picture>(), _hotPics = new List<Picture>();
        private int _hideKind = -1;
        private float _hideUntil;
        private readonly VisualElement _captionBox;
        private readonly Label _caption, _floodLabel;
        private readonly VisualElement _noteBox;
        private readonly Label _noteLabel;
        private float _noteUntil;
        private readonly VisualElement _zoomBox;
        private readonly MiniMap _mini;

        /// <summary>A drawn layer that never takes taps.</summary>
        private sealed class Layer : Drawn
        {
            private readonly Action<Painter2D> _draw;
            public Layer(Action<Painter2D> draw) { _draw = draw; pickingMode = PickingMode.Ignore; Fill(this); }
            protected override void Draw(Painter2D p, Rect r) { _draw(p); }
        }

        private static void Fill(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = e.style.right = e.style.top = e.style.bottom = 0;
        }

        private VisualElement PicLayer()
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            Fill(e);
            Add(e);
            return e;
        }

        /// <summary>The marks change every frame while something pulses; the board and its plates only on a new layout.</summary>
        private new void Redraw() { _over?.Redraw(); }

        public BenchBoard()
        {
            name = "bench-board";
            focusable = false;
            style.flexGrow = 1;
            _baseLayer = PicLayer();
            _basePic = On(_baseLayer, "parts/board_base");
            _basePic.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            _keys = On(_baseLayer, "parts/board_keys");
            _keys.Fit = PictureFit.Cover;
            _antenna = On(_baseLayer, "parts/board_antenna");
            _hinge = On(_baseLayer, "parts/board_hinge");
            _hinge.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            _hinge.style.display = DisplayStyle.None;
            _plates = new Layer(DrawPlates);
            Add(_plates);
            _cellLayer = PicLayer();
            _wasteLayer = PicLayer();
            _socketLayer = PicLayer();
            for (int i = 0; i < 2; i++)
            {
                _sockets[i] = On(_socketLayer, "parts/board_socket");
                _sockets[i].name = i == 0 ? "board-socket" : "board-socket-chip";
                _sockets[i].style.display = DisplayStyle.None;
            }
            _partLayer = PicLayer();
            _hotLayer = PicLayer();
            _over = new Layer(DrawMarks);
            Add(_over);
            _ghostPic = new Picture(null, 10, 10);
            _ghostPic.style.position = Position.Absolute;
            _ghostPic.style.opacity = 0.9f;
            _ghostPic.style.display = DisplayStyle.None;
            Add(_ghostPic);
            _lock = new Picture("icons/state_lock", 36, 36);
            _lock.style.position = Position.Absolute;
            _lock.style.right = 8; _lock.style.bottom = 8;
            _lock.style.display = DisplayStyle.None;
            Add(_lock);

            _floodLabel = Kit.Display("", Theme.FsSmall, Theme.Lime, true);
            _floodLabel.pickingMode = PickingMode.Ignore;
            _floodLabel.AddToClassList("df-overlap-ok");
            _floodLabel.style.position = Position.Absolute;
            _floodLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _floodLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _floodLabel.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.9f);
            _floodLabel.style.display = DisplayStyle.None;
            Kit.Radius(_floodLabel, 12);
            Add(_floodLabel);

            // one short line over the board, only while there is something to say
            _caption = Kit.Display("", Theme.FsSmall, Theme.Text);
            _caption.pickingMode = PickingMode.Ignore;
            _caption.AddToClassList("df-overlap-ok");
            _caption.AddToClassList("df-ellipsis");
            _caption.style.height = 26;
            _caption.style.maxWidth = Length.Percent(100);
            _caption.style.paddingLeft = _caption.style.paddingRight = 14;
            _caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            _caption.style.whiteSpace = WhiteSpace.NoWrap;
            _caption.style.overflow = Overflow.Hidden;
            _caption.style.textOverflow = TextOverflow.Ellipsis;
            _caption.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.92f);
            Kit.Radius(_caption, 13);
            // a pill as wide as its words, so that it hides as little of the board as it can
            _captionBox = new VisualElement { pickingMode = PickingMode.Ignore };
            _captionBox.style.position = Position.Absolute;
            _captionBox.style.left = 6;
            _captionBox.style.alignItems = Align.Center;
            _captionBox.style.display = DisplayStyle.None;
            _captionBox.Add(_caption);
            Add(_captionBox);

            // zoom mode: [+] [-] and the minimap
            _zoomBox = new VisualElement();
            _zoomBox.style.position = Position.Absolute;
            _zoomBox.style.right = 6; _zoomBox.style.top = ZoomTop;
            _zoomBox.AddToClassList("df-seg");
            var zin = Kit.BenchToolButton(Kit.BenchGlyph.Plus, "", () => ZoomBy(1.25f), Kit.BtnKind.Normal, true);
            var zout = Kit.BenchToolButton(Kit.BenchGlyph.Minus, "", () => ZoomBy(0.8f), Kit.BtnKind.Normal, true);
            zin.name = "bench-zoom-in"; zout.name = "bench-zoom-out";
            zout.style.marginTop = 4;
            Kit.Tip(zin, () => "Zoom in. Pinch works too; drag an empty spot to move around.");
            _zoomBox.Add(zin); _zoomBox.Add(zout);
            _zoomBox.style.display = DisplayStyle.None;
            Add(_zoomBox);
            _mini = new MiniMap(this);
            _mini.style.position = Position.Absolute;
            _mini.style.right = 6; _mini.style.bottom = 6;
            _mini.style.width = 64; _mini.style.height = 64;
            _mini.style.display = DisplayStyle.None;
            Add(_mini);

            // a longer note in the lower part of the board (what a suggestion did): the header and the gauges stay readable
            _noteBox = new VisualElement { name = "bench-note", pickingMode = PickingMode.Ignore };
            _noteBox.style.position = Position.Absolute;
            _noteBox.style.left = 6; _noteBox.style.alignItems = Align.Center;
            _noteBox.style.display = DisplayStyle.None;
            _noteLabel = Kit.Text("", Theme.FsSmall, Theme.Text);
            _noteLabel.pickingMode = PickingMode.Ignore;
            _noteLabel.style.maxWidth = 460;
            _noteLabel.style.paddingLeft = _noteLabel.style.paddingRight = 12;
            _noteLabel.style.paddingTop = _noteLabel.style.paddingBottom = 6;
            _noteLabel.style.backgroundColor = Theme.Well;
            Kit.Radius(_noteLabel, 12);
            Kit.Border(_noteLabel, Theme.Amber, 2);
            _noteBox.Add(_noteLabel);
            Add(_noteBox);

            RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerLeaveEvent>(e => { if (_drag == DragKind.None && e.pointerType == UnityEngine.UIElements.PointerType.mouse) { _hx = _hy = -1; Redraw(); } });
            RegisterCallback<PointerCaptureOutEvent>(e =>
            {
                if (_drag != DragKind.None && e.pointerId == _pointerId) CancelDrag();
                if (_press != Press.None && e.pointerId == _pressId) _press = Press.None;
            });
            RegisterCallback<PointerCancelEvent>(e => { if (e.pointerId == _pointerId || e.pointerId == _pressId || e.pointerId == _pinchB) LetGo(); });
        }

        private static Picture On(VisualElement layer, string key)
        {
            var p = new Picture(key);
            p.style.position = Position.Absolute;
            layer.Add(p);
            return p;
        }

        // ---------------------------------------------------------------- state from the owner

        public void SetResult(Design d, BenchResult b, bool readOnly)
        {
            bool newDesign = D != d;
            D = d; B = b; ReadOnly = readOnly;
            if (newDesign) { Selection = -1; BatteryTool = false; ArmedKind = -1; _zoom = 1; _pan = Vector2.zero; ZoomMode = false; if (_drag != DragKind.None) CancelDrag(); EndFlood(); }
            if (readOnly) { ArmedKind = -1; BatteryTool = false; }
            if (Selection >= (D != null ? D.Parts.Count : 0)) Selection = -1;
            Relayout();
            ComputeArmCells();
            if (ArmedKind >= 0) UpdateCaption();
            Redraw();
        }

        /// <summary>Briefly pulses a part (an issue row was tapped) and selects it.</summary>
        public void FlashPart(int index)
        {
            if (_peeking || D == null || index < 0 || index >= D.Parts.Count) return;
            _flash = index;
            _flashUntil = _time + 1.2f;
            Selection = index;
            ArmedKind = -1; BatteryTool = false; _armCells = null;   // picking a part ends tap-to-place
            if (ZoomMode) CentreOn(index);
            UpdateCaption();
            SelectionChanged?.Invoke();
            Redraw();
        }

        /// <summary>Per-frame: animates pulses and glows, auto-pans in zoom mode while dragging near an edge.</summary>
        public void Tick(float dt)
        {
            _time += dt;
            if (_msg != null && _time > _msgUntil) { _msg = null; UpdateCaption(); }
            if (_drag != DragKind.None || _press != Press.None)
            {
                // the system can take a finger away without a word (a call, a gesture): nothing stays in a hand that is gone
                _idle = Kit.BenchPressing() ? 0 : _idle + dt;
                if (_idle > 0.4f) { _idle = 0; LetGo(); }
            }
            if (_drag != DragKind.None && _moved && ZoomMode) AutoPan(dt);
            StepFlood();
            if (_noteUntil > 0 && _time > _noteUntil) Note(null, 0);
            bool animate = _flash >= 0 || _flood != null || BatteryTool || ArmedKind >= 0 || _drag != DragKind.None || (B != null && (B.HotSpots > 0 || MissingRequired()));
            if (_flash >= 0 && _time > _flashUntil) _flash = -1;
            if (_hideKind >= 0 && _time > _hideUntil) Land();
            if (!animate) return;
            Redraw();
            float beat = Tween.ReduceMotion ? 1 : 0.8f + 0.2f * Mathf.Sin(_time * 4);
            foreach (var h in _hotPics) h.style.opacity = beat;
            foreach (var k in _sockets) k.style.opacity = beat;
        }

        private bool MissingRequired()
        {
            if (D == null || ReadOnly) return false;
            bool soc = false, radio = false;
            foreach (var p in D.Parts) { if (p.Kind == (int)PartKind.Soc) soc = true; if (p.Kind == (int)PartKind.Radio) radio = true; }
            return !soc || !radio || B.BatW == 0;
        }

        // ---------------------------------------------------------------- mapping (the only place that knows rotation, pitch, zoom and pan)

        /// <summary>Screen rect (local u) of a device cell rect (x across, y along the device; y = 0 is the top).</summary>
        private Rect CellRect(int x, int y, int w, int h)
        {
            if (!Sideways) return new Rect(_grid.x + x * _cell, _grid.y + y * _cell, w * _cell, h * _cell);
            // a true 90° turn: the device's top on the left, its right side up
            return new Rect(_grid.x + y * _cell, _grid.y + (_cols - x - w) * _cell, h * _cell, w * _cell);
        }

        /// <summary>Screen point (local u) of a device point in cell units.</summary>
        private Vector2 CellPt(float fx, float fy)
        {
            if (!Sideways) return new Vector2(_grid.x + fx * _cell, _grid.y + fy * _cell);
            return new Vector2(_grid.x + fy * _cell, _grid.y + (_cols - fx) * _cell);
        }

        /// <summary>Device point in cell units of a screen point (local u).</summary>
        private Vector2 ToCell(Vector2 local)
        {
            if (_cell <= 0) return new Vector2(-999, -999);
            if (!Sideways) return new Vector2((local.x - _grid.x) / _cell, (local.y - _grid.y) / _cell);
            return new Vector2(_cols - (local.y - _grid.y) / _cell, (local.x - _grid.x) / _cell);
        }

        /// <summary>Screen rect of a device rect given in cell units (may lie outside the grid).</summary>
        private Rect UnitsRect(float fx, float fy, float fw, float fh)
        {
            var a = CellPt(fx, fy);
            var b = CellPt(fx + fw, fy + fh);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>Screen rect of a rect on the device face in mm (origin: the device's top-left corner).</summary>
        private Rect MmRect(double xmm, double ymm, double wmm, double hmm)
        {
            float c = (float)Bench.CellMm(D.Input);
            double gx0 = (D.W - _cols * c) / 2.0, gy0 = 5;
            return UnitsRect((float)(xmm - gx0) / c, (float)(ymm - gy0) / c, (float)wmm / c, (float)hmm / c);
        }

        private bool CellAt(Vector2 local, out int cx, out int cy)
        {
            var f = ToCell(local);
            cx = Mathf.FloorToInt(f.x);
            cy = Mathf.FloorToInt(f.y);
            return _cell > 0 && cx >= 0 && cy >= 0 && cx < _cols && cy < _rows;
        }

        // ---------------------------------------------------------------- layout

        private void Relayout()
        {
            var r = contentRect;
            if (D == null || r.width < 10 || r.height < 10) return;
            _cols = Bench.Cols(D); _rows = Bench.Rows(D);
            _glass = Bench.Glass(D.Input);
            LayoutGrid(r);
            PlacePictures();
            bool zoom = ZoomMode;
            _zoomBox.style.display = zoom ? DisplayStyle.Flex : DisplayStyle.None;
            _mini.style.display = zoom ? DisplayStyle.Flex : DisplayStyle.None;
            _lock.style.display = ReadOnly && !_peeking ? DisplayStyle.Flex : DisplayStyle.None;
            _lock.style.right = zoom ? 78 : 8;
            if (zoom) _mini.Redraw();
            UpdateCaption();
            base.Redraw();
            _plates.Redraw();
            Redraw();
        }

        private const float ZoomTop = 6;

        // around the cells (u): the view's margin, the body's sides, the aerial's stub, the top edge, then the keys and the end
        private const float SPad = 4, SSide = 7, STop = 7, SBottom = 7, SAcross = 2 * SSide;
        // a touch or folding phone has no keys and no aerial: their room goes to the cells
        private bool _glass;
        private float SAerial { get { return _glass ? 0 : 20; } }
        private float SBandGap { get { return _glass ? 0 : 4; } }
        private float SBandMin { get { return _glass ? 0 : 26; } }
        private float SAlong { get { return SAerial + STop + SBandGap + SBandMin + SBottom; } }
        public const float MinPitch = 36;
        private static float MaxPitch { get { return Layout.Compact ? 56 : Layout.Wide ? 76 : 66; } }

        private void LayoutGrid(Rect r)
        {
            float pP = Mathf.Min((r.width - SAcross - 2 * SPad) / _cols, (r.height - SAlong - 2 * SPad) / _rows, MaxPitch);
            float pS = Mathf.Min((r.width - SAlong - 2 * SPad) / _rows, (r.height - SAcross - 2 * SPad) / _cols, MaxPitch);
            Sideways = Orient == 1 || (Orient == 2 && pS > pP);
            float fit = Mathf.Max(8, Sideways ? pS : pP);
            _fitCell = fit;
            bool zoom = fit < MinPitch;
            if (zoom && !ZoomMode)
            {
                _zoom = Mathf.Clamp(Mathf.Max(1.5f, 40f / fit), 1f, 3f);
                _pan = new Vector2(9999, 9999);   // open on the device's top, where the parts are (clamped below), not on the battery
            }
            if (zoom) _zoom = Mathf.Clamp(_zoom, Mathf.Max(1f, MinPitch / fit), Mathf.Max(3f, MinPitch / fit));   // the body may have grown since
            if (!zoom) { _zoom = 1; _pan = Vector2.zero; }
            ZoomMode = zoom;
            _cell = fit * (zoom ? _zoom : 1);

            // the keys take the room that is left over, up to their own proportions
            float left = (Sideways ? r.width : r.height) - 2 * SPad - SAlong - _rows * _cell;
            float full = _glass ? 0 : 0.5f * _cols * _cell, band = Mathf.Clamp(SBandMin + left, SBandMin, Mathf.Max(SBandMin, full));
            if (band < full * 0.95f) band = Mathf.Max(SBandMin, Mathf.Min(band, full * 0.335f));   // no room for all three rows of keys: one whole row, not slices
            float along = SAlong - SBandMin + band;
            var size = Sideways ? new Vector2(_rows * _cell + along, _cols * _cell + SAcross) : new Vector2(_cols * _cell + SAcross, _rows * _cell + along);
            var centred = r.center - size / 2;
            var origin = centred + (zoom ? _pan : Vector2.zero);
            if (zoom)
            {
                origin.x = size.x + 2 * SPad > r.width ? Mathf.Clamp(origin.x, r.xMax - size.x - SPad, r.x + SPad) : centred.x;
                origin.y = size.y + 2 * SPad > r.height ? Mathf.Clamp(origin.y, r.yMax - size.y - SPad, r.y + SPad) : centred.y;
                _pan = origin - centred;
            }
            _content = new Rect(origin, size);
            _grid = Sideways ? new Rect(origin.x + SAerial + STop, origin.y + SSide, _rows * _cell, _cols * _cell)
                             : new Rect(origin.x + SSide, origin.y + SAerial + STop, _cols * _cell, _rows * _cell);
            float sc = SSide / _cell, tc = STop / _cell;
            _body = UnitsRect(-sc, -tc, _cols + 2 * sc, _rows + (STop + SBandGap + band + SBottom) / _cell);
            _keypad = UnitsRect(0, _rows + SBandGap / _cell, _cols, band / _cell);
        }

        /// <summary>Puts an element over a rect; turned: a picture drawn for a board on its side, on a board that stands up.</summary>
        private static void Put(VisualElement e, Rect r, bool turned = false)
        {
            if (turned) r = new Rect(r.center.x - r.height / 2, r.center.y - r.width / 2, r.height, r.width);
            e.style.left = r.x; e.style.top = r.y; e.style.width = r.width; e.style.height = r.height;
            e.style.rotate = new Rotate(turned ? 90 : 0);
        }

        private static Rect Around(Vector2 c, float s) { return new Rect(c.x - s / 2, c.y - s / 2, s, s); }

        private static Picture Take(List<Picture> pool, VisualElement layer, ref int n, string key)
        {
            if (n == pool.Count) pool.Add(On(layer, key));
            var p = pool[n++];
            p.Key = key;
            p.style.display = DisplayStyle.Flex;
            return p;
        }

        private static void Rest(List<Picture> pool, int n) { for (int i = n; i < pool.Count; i++) pool[i].style.display = DisplayStyle.None; }

        /// <summary>The side of a part's picture: the parts are drawn at an angle, so they stand a little over their cells.</summary>
        private static float PicSide(Rect r) { return Mathf.Min(r.width, r.height) * (Mathf.Abs(r.width - r.height) < 1 ? 1.06f : 1.3f); }

        private string KeyOf(PartKind k) { return BenchArt.PartKey(k, D); }

        /// <summary>
        /// Puts a part's picture over its cells. A row of lenses and the charging coil have long pictures of their own, turned to
        /// lie along their cells; every other picture is square and stands a little over them.
        /// </summary>
        private void PutPart(Picture p, PartKind k, Rect r, float scale = 1)
        {
            float shorter = Mathf.Min(r.width, r.height), longer = Mathf.Max(r.width, r.height);
            int n = shorter > 1 ? Mathf.RoundToInt(longer / shorter) : 1;
            string wide = k == PartKind.Camera && (n == 2 || n == 3) ? "parts/board_camera_" + n : k == PartKind.AirCharge && n == 2 ? "parts/board_air" : null;
            if (wide == null) { p.Key = KeyOf(k); Put(p, Around(r.center, PicSide(r) * scale)); return; }
            p.Key = wide;
            bool drawnUpright = k == PartKind.Camera, upright = r.height > r.width;
            Put(p, new Rect(r.center.x - r.width * scale / 2, r.center.y - r.height * scale / 2, r.width * scale, r.height * scale), drawnUpright != upright);
        }

        private void PlacePictures()
        {
            const float rim = 4;
            Put(_basePic, Shrink(_body, rim), !Sideways);
            Put(_keys, _keypad, !Sideways);
            _keys.style.display = _antenna.style.display = _glass ? DisplayStyle.None : DisplayStyle.Flex;
            int hinge = Bench.HingeRow(D);
            _hinge.style.display = hinge >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (hinge >= 0) Put(_hinge, Shrink(CellRect(0, hinge, _cols, 1), 1), Sideways);
            // the aerial sits over the radio when the radio is at the top, as on a real phone
            float ax = _cols / 2f;
            foreach (var pl in D.Parts) if (pl.Kind == (int)PartKind.Radio && pl.Y == 0) ax = pl.X + pl.W / 2f;
            float stub = SAerial + STop + rim + 4;
            var tip = CellPt(ax, 0);
            Put(_antenna, Sideways ? new Rect(_content.x, tip.y - stub / 2, stub, stub) : new Rect(tip.x - stub / 2, _content.y, stub, stub), !Sideways);

            int n = 0;
            if (B != null && B.BatW > 0)
            {
                var tint = BenchArt.CellTint(D.CellsTier);
                foreach (var bat in Batteries(B))
                for (int y = bat.yMin; y < bat.yMax; y++)
                    for (int x = bat.xMin; x < bat.xMax; x++)
                    {
                        var p = Take(_cellPics, _cellLayer, ref n, "parts/cell_tile");
                        p.Tint = tint;
                        Put(p, Shrink(CellRect(x, y, 1, 1), 1));
                    }
            }
            Rest(_cellPics, n);

            n = 0;
            if (B != null)
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                    {
                        int i = y * _cols + x;
                        if (i >= B.Grid.Length || B.Grid[i] != -1) continue;
                        var p = Take(_wastePics, _wasteLayer, ref n, "parts/board_waste");
                        p.style.opacity = 0.8f;
                        Put(p, Shrink(CellRect(x, y, 1, 1), _cell * 0.14f));
                    }

            FindSockets();
            // an empty socket is not wasted room: no waste marks under it
            for (int i = 0; i < n; i++)
                for (int k = 0; k < 2; k++)
                    if (_socketAt[k] != null && _socketRect[k].Contains(new Vector2(_wastePics[i].style.left.value.value + _cell * 0.36f, _wastePics[i].style.top.value.value + _cell * 0.36f)))
                        _wastePics[i].style.display = DisplayStyle.None;
            Rest(_wastePics, n);

            n = 0;
            for (int i = 0; i < D.Parts.Count; i++)
            {
                var pl = D.Parts[i];
                var r = CellRect(pl.X, pl.Y, pl.W, pl.H);
                var p = Take(_partPics, _partLayer, ref n, KeyOf((PartKind)pl.Kind));
                PutPart(p, (PartKind)pl.Kind, r);
                p.style.opacity = pl.Kind == _hideKind ? 0 : _drag == DragKind.MovePart && i == _dragIndex ? 0.3f : 1f;
            }
            Rest(_partPics, n);

            n = 0;
            PlaceHot(ref n, PartKind.Radio);
            PlaceHot(ref n, null);
            Rest(_hotPics, n);
        }

        /// <summary>One flame between the chip and the radio, one between the chip and the battery (null).</summary>
        private void PlaceHot(ref int n, PartKind? other)
        {
            if (B == null || B.HotSpots == 0) return;
            var sum = Vector2.zero;
            int hits = 0;
            foreach (var pl in D.Parts)
            {
                if (pl.Kind != (int)PartKind.Soc) continue;
                for (int y = pl.Y; y < pl.Y + pl.H; y++)
                    for (int x = pl.X; x < pl.X + pl.W; x++)
                        for (int k = 0; k < 4; k++)
                        {
                            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (nx < 0 || ny < 0 || nx >= _cols || ny >= _rows || ny * _cols + nx >= B.Grid.Length) continue;
                            int g = B.Grid[ny * _cols + nx];
                            bool hot = other.HasValue ? g >= 0 && g < D.Parts.Count && D.Parts[g].Kind == (int)other.Value : g == -2;
                            if (!hot) continue;
                            sum += CellPt((x + nx) / 2f + 0.5f, (y + ny) / 2f + 0.5f);
                            hits++;
                        }
            }
            if (hits == 0) return;
            Put(Take(_hotPics, _hotLayer, ref n, "parts/board_hotspot"), Around(sum / hits, Mathf.Clamp(_cell * 0.95f, 28, 56)));
        }

        /// <summary>Where a missing radio or chip goes: an empty socket, big and yellow.</summary>
        private void FindSockets()
        {
            for (int i = 0; i < 2; i++)
            {
                var kind = i == 0 ? PartKind.Radio : PartKind.Soc;
                _socketAt[i] = ReadOnly || HasPart(kind) ? null : SocketFor(kind);
                bool on = _socketAt[i] != null;
                _sockets[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var pl = _socketAt[i];
                _socketRect[i] = CellRect(pl.X, pl.Y, pl.W, pl.H);
                Put(_sockets[i], _socketRect[i]);
            }
        }

        private bool HasPart(PartKind k)
        {
            foreach (var p in D.Parts) if (p.Kind == (int)k) return true;
            return false;
        }

        private Placement SocketFor(PartKind k)
        {
            int w, h;
            string why;
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            Bench.Footprint(k, D, MiniPicks, out w, out h);
            var first = Bench.FirstSocket;
            if (k == PartKind.Radio && !_glass && first.W == w && first.H == h && BenchModel.Fits(grid, _cols, _rows, first.X, first.Y, w, h, out why)) return first;
            for (int y = 0; y + h <= _rows; y++)
                for (int x = 0; x + w <= _cols; x++)
                    if (BenchModel.Fits(grid, _cols, _rows, x, y, w, h, out why) && Bench.SpotOk(k, D, x, y, w, h, _cols, _rows))
                        return new Placement { Kind = (int)k, X = x, Y = y, W = w, H = h };
            return null;
        }

        /// <summary>The middle of a part on the board in panel coordinates (null when it is not there).</summary>
        public Vector2? PartCentre(PartKind k)
        {
            if (D == null || _cell <= 0) return null;
            foreach (var pl in D.Parts) if (pl.Kind == (int)k) return this.LocalToWorld(CellRect(pl.X, pl.Y, pl.W, pl.H).center);
            return null;
        }

        /// <summary>Keeps a part's picture back while it is still flying in, then lets it land with a small pop.</summary>
        public void HideUntilLanded(PartKind k, float seconds)
        {
            _hideKind = (int)k;
            _hideUntil = _time + seconds;
            Relayout();
        }

        private void Land()
        {
            int k = _hideKind;
            _hideKind = -1;
            Relayout();
            for (int i = 0; i < D.Parts.Count && i < _partPics.Count; i++) if (D.Parts[i].Kind == k) Tween.Pulse(_partPics[i], 0.35f, 0.3f);
        }

        private static void Place(Label l, Vector2 centre, string text, float width)
        {
            l.text = text;
            l.style.width = width;
            l.style.height = 24;
            l.style.left = centre.x - width / 2;
            l.style.top = centre.y - 12;
        }

        private Rect DisplayRect()
        {
            double sw = Bench.ScreenWidthMm(D), sh = Bench.ScreenHeightMm(D);
            return MmRect(D.W / 2 - sw / 2, Bench.Glass(D.Input) ? D.H / 2 - sh / 2 : 7, sw, sh);
        }

        // ---------------------------------------------------------------- zoom and pan

        public void ZoomBy(float f)
        {
            if (!ZoomMode) return;
            ZoomTo(_zoom * f, contentRect.center);
        }

        private void ZoomTo(float z, Vector2 aroundLocal)
        {
            z = Mathf.Clamp(z, Mathf.Max(1f, MinPitch / Mathf.Max(1, _fitCell)), 3f);
            if (Mathf.Approximately(z, _zoom)) return;
            // keep the device point under aroundLocal where it is
            var f = ToCell(aroundLocal);
            _zoom = z;
            Relayout();
            var now = CellPt(f.x, f.y);
            _pan += aroundLocal - now;
            Relayout();
            Redraw();
        }

        private void PanBy(Vector2 d)
        {
            _pan += d;
            Relayout();
            Redraw();
        }

        private void CentreOn(int part)
        {
            var pl = D.Parts[part];
            var pr = CellRect(pl.X, pl.Y, pl.W, pl.H);
            PanBy(contentRect.center - pr.center);
        }

        private void AutoPan(float dt)
        {
            var r = contentRect;
            var l = (Vector2)this.WorldToLocal(_pointer);
            if (!r.Contains(l)) return;
            const float edge = 32, speed = 600;
            var v = Vector2.zero;
            if (l.x < r.x + edge) v.x = 1; else if (l.x > r.xMax - edge) v.x = -1;
            if (l.y < r.y + edge) v.y = 1; else if (l.y > r.yMax - edge) v.y = -1;
            if (v == Vector2.zero) return;
            var before = _pan;
            _pan += v * speed * dt;
            Relayout();
            if (_pan != before) { _gx = _gy = int.MinValue; UpdateDrag(_pointer); }
        }

        // ---------------------------------------------------------------- drawing

        protected override void Draw(Painter2D p, Rect r)
        {
            if (D == null || _cell <= 0) return;
            // the body it lies in, in the phone's own colour
            float rad = Mathf.Min(_body.width, _body.height) * 0.09f;
            var shell = Theme.Shells[Mathf.Clamp(D.ShellColor, 0, Theme.Shells.Length - 1)];
            Drawn.FillRoundRect(p, new Rect(_body.x + 2, _body.y + 6, _body.width, _body.height), rad, new Color(0, 0, 0, 0.35f));
            Drawn.FillRoundRect(p, _body, rad, shell);
            Drawn.StrokeRoundRect(p, Shrink(_body, 1), rad, new Color(1, 1, 1, 0.28f), 2);
        }

        /// <summary>Over the board picture, under the parts: the cells, the battery's bay and a plate under every part.</summary>
        private void DrawPlates(Painter2D p)
        {
            if (D == null || _cell <= 0) return;
            for (int y = 0; y < _rows; y++)
                for (int x = 0; x < _cols; x++)
                    Drawn.FillRoundRect(p, Shrink(CellRect(x, y, 1, 1), 1.5f), 5, new Color(0.05f, 0.14f, 0.12f, 0.28f));
            if (B != null && B.BatW > 0)
            {
                foreach (var bat in Batteries(B))
                {
                    var br = CellRect(bat.x, bat.y, bat.width, bat.height);
                    Drawn.FillRoundRect(p, br, 8, BenchArt.Bay);
                    Drawn.StrokeRoundRect(p, Shrink(br, 1), 8, BenchArt.A(BenchArt.CellTint(D.CellsTier), 0.9f), 2);
                }
            }
            for (int i = 0; i < D.Parts.Count; i++)
            {
                var pl = D.Parts[i];
                bool lifted = _drag == DragKind.MovePart && i == _dragIndex;
                var c = BenchArt.PartAccent((PartKind)pl.Kind);
                var pr = Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), 2);
                Drawn.FillRoundRect(p, pr, 8, BenchArt.A(Color.Lerp(c, Theme.Well, 0.55f), lifted ? 0.3f : 0.95f));
                Drawn.StrokeRoundRect(p, Shrink(pr, 1), 8, BenchArt.A(c, lifted ? 0.3f : 0.9f), 2);
            }
        }

        /// <summary>Over the parts: everything that marks, pulses or moves.</summary>
        private void DrawMarks(Painter2D p)
        {
            if (D == null || _cell <= 0) return;
            DrawFlood(p);
            DrawParts(p);
            DrawDisplayOutline(p);
            DrawMissing(p);
            DrawArmed(p);
            DrawHover(p);
            DrawGhost(p);
        }

        private static Rect Shrink(Rect r, float d) { return new Rect(r.x + d, r.y + d, r.width - 2 * d, r.height - 2 * d); }

        private HashSet<int> IllegalParts()
        {
            var set = new HashSet<int>();
            if (B == null) return set;
            foreach (var i in B.Issues) if (i.Severity == Severity.Hard && i.Part >= 0) set.Add(i.Part);
            return set;
        }

        private void DrawParts(Painter2D p)
        {
            var bad = IllegalParts();
            for (int i = 0; i < D.Parts.Count; i++)
            {
                var pl = D.Parts[i];
                bool lifted = _drag == DragKind.MovePart && i == _dragIndex;
                var pr = Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), 2);
                if (bad.Contains(i))
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(_time * 5);
                    Drawn.StrokeRoundRect(p, pr, 8, BenchArt.A(Theme.Red, pulse), 4);
                }
                if (i == Selection && !lifted) Drawn.StrokeRoundRect(p, Shrink(pr, -2), 9, Theme.Amber, 4);
                if (i == _flash)
                {
                    float k = Mathf.Clamp01((_flashUntil - _time) / 1.2f);
                    Drawn.StrokeRoundRect(p, Shrink(pr, -2 - 10 * (1 - k)), 10, BenchArt.A(Theme.Amber, k), 3);
                }
            }
        }

        private void DrawDisplayOutline(Painter2D p)
        {
            bool fits = B == null || D.Diagonal <= B.MaxFitDiagonal + 1e-9;
            if (fits) return;
            var dr = DisplayRect();
            var c = fits ? Theme.Teal : Theme.Red;
            Drawn.FillRoundRect(p, dr, 6, BenchArt.A(c, 0.14f));
            BenchArt.DashedRect(p, dr, BenchArt.A(c, 0.95f), 3, 8, 5);
        }

        private void DrawMissing(Painter2D p)
        {
            if (D == null || ReadOnly || B == null) return;
            float pulse = Tween.ReduceMotion ? 1 : 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(_time * 4));
            for (int i = 0; i < 2; i++)
                if (_socketAt[i] != null) Drawn.StrokeRoundRect(p, Shrink(_socketRect[i], 1), 8, BenchArt.A(Theme.Amber, pulse), 3);
            if (B.BatW != 0 || ArmedKind >= 0) return;
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            int best = 0; Rect br = default;
            for (int y = 0; y < _rows; y++)
                for (int x = 0; x < _cols; x++)
                {
                    if (grid[y * _cols + x] != -1) continue;
                    int rx, ry, rw, rh;
                    Bench.LargestRect(grid, _cols, _rows, x, y, out rx, out ry, out rw, out rh);
                    if (rw * rh > best) { best = rw * rh; br = CellRect(rx, ry, rw, rh); }
                }
            if (best > 0) BenchArt.DashedRect(p, Shrink(br, 3), BenchArt.A(Theme.Blue, pulse), 3, 8, 5);
        }

        /// <summary>Armed part or battery tool: the cells a tap would fill pulse.</summary>
        private void DrawArmed(Painter2D p)
        {
            if (_drag != DragKind.None)
            {
                // parts with a rule (camera, radio, edge parts) show their cells while they are held
                if (_dragCells == null || !_moved) return;
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                        if (y * _cols + x < _dragCells.Length && _dragCells[y * _cols + x])
                            Drawn.StrokeRoundRect(p, Shrink(CellRect(x, y, 1, 1), 3), 4, BenchArt.A(Theme.Lime, 0.7f), 2);
                return;
            }
            float pulse = Tween.ReduceMotion ? 0.3f : 0.18f + 0.22f * (0.5f + 0.5f * Mathf.Sin(_time * 5));
            if (ArmedKind >= 0 && _armCells != null)
            {
                // amber = "do this": it stands out on a green battery and on a blue one
                var c = Theme.Amber;
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                    {
                        if (y * _cols + x >= _armCells.Length || !_armCells[y * _cols + x]) continue;
                        var ar = Shrink(CellRect(x, y, 1, 1), 3);
                        Drawn.FillRoundRect(p, ar, 4, BenchArt.A(c, pulse));
                        Drawn.StrokeRoundRect(p, ar, 4, BenchArt.A(c, 0.95f), 2.5f);
                    }
            }
            else if (BatteryTool)
            {
                var grid = BenchModel.PartGrid(D, _cols, _rows);
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                    {
                        if (grid[y * _cols + x] != -1) continue;
                        var br = Shrink(CellRect(x, y, 1, 1), 3);
                        Drawn.FillRoundRect(p, br, 4, BenchArt.A(Theme.Amber, pulse));
                        Drawn.StrokeRoundRect(p, br, 4, BenchArt.A(Theme.Amber, 0.95f), 2.5f);
                    }
            }
        }

        private void DrawHover(Painter2D p)
        {
            if (_hx < 0 || _hy < 0 || ReadOnly) return;
            if (_drag != DragKind.None) return;
            var cr = CellRect(_hx, _hy, 1, 1);
            Drawn.FillRoundRect(p, Shrink(cr, 2), 4, new Color(1, 1, 1, 0.07f));
            if (BatteryTool && B != null)
            {
                var grid = BenchModel.PartGrid(D, _cols, _rows);
                if (grid[_hy * _cols + _hx] == -1)
                {
                    int rx, ry, rw, rh;
                    Bench.LargestRect(grid, _cols, _rows, _hx, _hy, out rx, out ry, out rw, out rh);
                    BenchArt.DashedRect(p, Shrink(CellRect(rx, ry, rw, rh), 3), BenchArt.A(Theme.Blue, 0.9f), 2, 8, 5);
                }
                return;
            }
            int idx = PartAtCell(_hx, _hy);
            if (idx >= 0 && idx != Selection)
            {
                var pl = D.Parts[idx];
                Drawn.StrokeRoundRect(p, Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), 1), 8, BenchArt.A(Theme.Text, 0.35f), 1.5f);
            }
        }

        private void DrawGhost(Painter2D p)
        {
            if (_drag == DragKind.None || !_ghostOn) return;
            if (_drag == DragKind.Battery)
            {
                if (_previewB != null && _previewB.BatW > 0)
                {
                    foreach (var bat in Batteries(_previewB))
                    {
                        var br = CellRect(bat.x, bat.y, bat.width, bat.height);
                        Drawn.FillRoundRect(p, Shrink(br, 2), 7, BenchArt.A(Theme.Blue, 0.18f));
                        BenchArt.DashedRect(p, Shrink(br, 2), Theme.Text, 3, 8, 5);
                    }
                }
                Drawn.StrokeRoundRect(p, Shrink(CellRect(_gx, _gy, 1, 1), 3), 5, _ghostFits ? Theme.Lime : Theme.Red, 4);
                return;
            }
            // the battery it would leave behind
            if (_previewB != null && _previewB.BatW > 0 && _ghostFits)
                foreach (var bat in Batteries(_previewB)) BenchArt.DashedRect(p, Shrink(CellRect(bat.x, bat.y, bat.width, bat.height), 2), BenchArt.A(Theme.Text, 0.85f), 2, 6, 4);
            var gr = Shrink(CellRect(_gx, _gy, _dw, _dh), 2);
            var c = _ghostLegal ? Theme.Lime : Theme.Red;
            Drawn.FillRoundRect(p, gr, 8, BenchArt.A(c, 0.4f));
            Drawn.StrokeRoundRect(p, gr, 8, c, 4);
        }

        /// <summary>The picture that rides over the target cells while a part is dragged.</summary>
        private void PlaceGhostPicture()
        {
            bool on = _drag != DragKind.None && _ghostOn;
            _ghostPic.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) return;
            bool bat = _drag == DragKind.Battery;
            var r = bat ? CellRect(_gx, _gy, 1, 1) : CellRect(_gx, _gy, _dw, _dh);
            if (bat) { _ghostPic.Key = BenchArt.LineKey(LineId.Battery, D.CellsTier); Put(_ghostPic, Around(r.center, PicSide(r) * 1.12f)); }
            else PutPart(_ghostPic, _dragKind, r, 1.12f);
        }

        // ---------------------------------------------------------------- hit tests

        private int PartAtCell(int x, int y)
        {
            for (int i = D.Parts.Count - 1; i >= 0; i--)
            {
                var pl = D.Parts[i];
                if (x >= pl.X && x < pl.X + pl.W && y >= pl.Y && y < pl.Y + pl.H) return i;
            }
            return -1;
        }

        /// <summary>
        /// The part under a point: the footprint that contains it wins; otherwise a footprint grown by 4 u on each side
        /// (a 1x1 part at 40 u pitch is a 48 u target, LAYOUT §4.2 rule 4).
        /// </summary>
        private int PartAtLocal(Vector2 local)
        {
            int cx, cy;
            if (CellAt(local, out cx, out cy)) { int i = PartAtCell(cx, cy); if (i >= 0) return i; }
            int best = -1; float bd = float.MaxValue;
            for (int i = D.Parts.Count - 1; i >= 0; i--)
            {
                var pl = D.Parts[i];
                var r = CellRect(pl.X, pl.Y, pl.W, pl.H);
                r = Shrink(r, -Reach(r));
                if (!r.Contains(local)) continue;
                float d = (r.center - local).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        private bool BatteryAtCell(int x, int y)
        {
            return InBattery(B, x, y);
        }

        /// <summary>The battery's rectangles: one, or one in each half of a folding phone.</summary>
        private static IEnumerable<RectInt> Batteries(BenchResult b)
        {
            if (b == null) yield break;
            if (b.BatW > 0) yield return new RectInt(b.BatX, b.BatY, b.BatW, b.BatH);
            if (b.Bat2W > 0) yield return new RectInt(b.Bat2X, b.Bat2Y, b.Bat2W, b.Bat2H);
        }

        private static bool InBattery(BenchResult b, int x, int y)
        {
            foreach (var r in Batteries(b)) if (x >= r.xMin && x < r.xMax && y >= r.yMin && y < r.yMax) return true;
            return false;
        }

        /// <summary>How far a part's touch area reaches past its cells: 4 u, more when the part alone is smaller than a finger.</summary>
        private static float Reach(Rect r) { return Mathf.Max(4, (44 - Mathf.Min(r.width, r.height)) / 2); }

        /// <summary>Every placed part's hit rect in panel units (world), for the layout runner's R7 check.</summary>
        public List<Rect> PartHitRects()
        {
            var list = new List<Rect>();
            if (D == null || _cell <= 0) return list;
            foreach (var pl in D.Parts)
            {
                var r = CellRect(pl.X, pl.Y, pl.W, pl.H);
                r = Shrink(r, -Reach(r));
                var a = this.LocalToWorld(r.min);
                var b = this.LocalToWorld(r.max);
                list.Add(Rect.MinMaxRect(a.x, a.y, b.x, b.y));
            }
            return list;
        }

        // ---------------------------------------------------------------- pointer

        private static bool IsTouch(IPointerEvent e) { return Layout.Touch || e.pointerType != UnityEngine.UIElements.PointerType.mouse; }

        private void OnDown(PointerDownEvent e)
        {
            if (D == null || _peeking) return;
            if (e.target != this) return;   // zoom buttons
            Note(null, 0);
            var local = (Vector2)this.WorldToLocal(e.position);
            _pointer = e.position;
            // a second finger while dragging a part: rotate it
            if (_drag != DragKind.None && e.pointerId != _pointerId)
            {
                if (_drag == DragKind.NewPart || _drag == DragKind.MovePart) RotateDrag();
                e.StopPropagation();
                return;
            }
            // a second finger while panning in zoom mode: pinch
            if (ZoomMode && _press == Press.Empty && e.pointerId != _pressId && _pinchB < 0)
            {
                _pinchB = e.pointerId;
                _pinchPosB = local;
                _pinchPosA = _lastLocal;
                _pinchDist = Mathf.Max(10, (_pinchPosA - _pinchPosB).magnitude);
                _pinchZoom = _zoom;
                _press = Press.Pinch;
                this.CapturePointer(e.pointerId);
                e.StopPropagation();
                return;
            }
            if (e.button == 1)
            {
                if (ReadOnly) return;
                int rx, ry;
                if (_drag != DragKind.None) { RotateDrag(); e.StopPropagation(); return; }
                if (CellAt(local, out rx, out ry)) { int idx = PartAtCell(rx, ry); if (idx >= 0) { Select(idx); RotatePart(idx); } }
                e.StopPropagation();
                return;
            }
            if (e.button != 0) return;
            int cx, cy;
            bool inside = CellAt(local, out cx, out cy);
            _downLocal = local; _lastLocal = local;
            _moved = false;
            _touchPtr = IsTouch(e);
            _pressId = e.pointerId;
            e.StopPropagation();
            if (ReadOnly || ArmedKind >= 0 || BatteryTool)
            {
                // tap places (armed / battery tool) or does nothing; a drag pans in zoom mode
                _press = Press.Empty;
                this.CapturePointer(e.pointerId);
                return;
            }
            int hit = PartAtLocal(local);
            if (hit >= 0)
            {
                Select(hit);
                var pl = D.Parts[hit];
                _press = Press.Part;
                var f = ToCell(local);
                StartDrag(DragKind.MovePart, e.pointerId, (PartKind)pl.Kind, pl.W, pl.H, hit, new Vector2(f.x - pl.X, f.y - pl.Y));
                _gx = pl.X; _gy = pl.Y; _ghostOn = false;
            }
            else if (inside && BatteryAtCell(cx, cy) && !(ZoomMode && _touchPtr))   // zoomed in, a finger on the battery pans: it covers most of a big board
            {
                _press = Press.Part;
                StartDrag(DragKind.Battery, e.pointerId, PartKind.Soc, 1, 1, -1, new Vector2(0.5f, 0.5f));
                _gx = D.BatteryX; _gy = D.BatteryY; _ghostOn = false;
            }
            else
            {
                _press = Press.Empty;
                this.CapturePointer(e.pointerId);
            }
        }

        private void Select(int idx)
        {
            if (Selection == idx) return;
            Selection = idx;
            SelectionChanged?.Invoke();
            Redraw();
        }

        private void StartDrag(DragKind kind, int pointerId, PartKind pk, int w, int h, int index, Vector2 grab)
        {
            _drag = kind; _dragKind = pk; _dw = w; _dh = h; _dragIndex = index; _grab = grab;
            _pointerId = pointerId;
            _gx = _gy = int.MinValue;
            _previewB = null;
            _dragCells = kind == DragKind.Battery || Defs.Part(pk).Edge == EdgeRule.None && pk != PartKind.Camera ? null : CellsFor(pk, index);
            _idle = 0;
            this.CapturePointer(pointerId);
        }

        /// <summary>
        /// Starts dragging a new part in from the parts bin. moved: the finger already travelled (a touch drag decided
        /// by the bin), so the part follows at once; otherwise a release without movement arms the part instead.
        /// </summary>
        public void BeginExternalDrag(PartKind k, int pointerId, Vector2 world, bool touch, bool moved)
        {
            if (ReadOnly || D == null) return;
            int w, h;
            Bench.Footprint(k, D, MiniPicks, out w, out h);
            BatteryTool = false;
            if (ArmedKind >= 0) { ArmedKind = -1; _armCells = null; }
            _touchPtr = touch;
            _moved = moved;
            _downLocal = this.WorldToLocal(world);
            StartDrag(DragKind.NewPart, pointerId, k, w, h, -1, new Vector2(w / 2f, h / 2f));
            if (moved) { Kit.Haptic(); UpdateDrag(world); }
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (D == null) return;
            var local = (Vector2)this.WorldToLocal(e.position);
            if (_press == Press.Pinch)
            {
                if (e.pointerId == _pinchB) _pinchPosB = local;
                else if (e.pointerId == _pressId) _pinchPosA = local;
                else return;
                float d = Mathf.Max(10, (_pinchPosA - _pinchPosB).magnitude);
                ZoomTo(_pinchZoom * d / _pinchDist, (_pinchPosA + _pinchPosB) / 2);
                return;
            }
            if (_drag != DragKind.None && e.pointerId == _pointerId && this.HasPointerCapture(e.pointerId))
            {
                _pointer = e.position;
                float thr = _touchPtr ? 6 : 4;
                if (!_moved && (local - _downLocal).sqrMagnitude < thr * thr) return;
                if (!_moved && _touchPtr) Kit.Haptic();
                _moved = true;
                UpdateDrag(e.position);
                return;
            }
            if (_press == Press.Empty && e.pointerId == _pressId && this.HasPointerCapture(e.pointerId))
            {
                if (!_moved && (local - _downLocal).sqrMagnitude < 64) return;
                _moved = true;
                if (ZoomMode) PanBy(local - _lastLocal);
                _lastLocal = local;
                return;
            }
            if (e.pointerType != UnityEngine.UIElements.PointerType.mouse || Layout.Touch) return;
            _pointer = e.position;
            int cx, cy;
            if (CellAt(local, out cx, out cy)) { if (cx != _hx || cy != _hy) { _hx = cx; _hy = cy; Redraw(); } }
            else if (_hx >= 0) { _hx = _hy = -1; Redraw(); }
        }

        private void UpdateDrag(Vector2 world)
        {
            _pointer = world;
            var local = (Vector2)this.WorldToLocal(world);
            bool overBoard = contentRect.Contains(local);
            int tx, ty;
            if (_touchPtr)
            {
                // the ghost rides with its bottom edge 24 u above the finger, centred on it; its centre is the snap anchor
                float gh = _drag == DragKind.Battery ? _cell : (Sideways ? _dw : _dh) * _cell;
                var f = ToCell(local + new Vector2(0, -(FingerLift + gh / 2)));
                if (_drag == DragKind.Battery) { tx = Mathf.FloorToInt(f.x); ty = Mathf.FloorToInt(f.y); }
                else { tx = Mathf.RoundToInt(f.x - _dw / 2f); ty = Mathf.RoundToInt(f.y - _dh / 2f); }
            }
            else
            {
                var f = ToCell(local);
                if (_drag == DragKind.Battery) { tx = Mathf.FloorToInt(f.x); ty = Mathf.FloorToInt(f.y); }
                else { tx = Mathf.RoundToInt(f.x - _grab.x); ty = Mathf.RoundToInt(f.y - _grab.y); }
            }
            int si = _drag == DragKind.NewPart && EasySocket ? (_dragKind == PartKind.Radio ? 0 : _dragKind == PartKind.Soc ? 1 : -1) : -1;
            if (si >= 0 && _socketAt[si] != null && overBoard)
            {
                // the first lesson: near enough is good enough
                var k = _socketRect[si];
                float gx = Mathf.Max(0, Mathf.Max(k.xMin - local.x, local.x - k.xMax)), gy = Mathf.Max(0, Mathf.Max(k.yMin - local.y, local.y - k.yMax));
                if (gx * gx + gy * gy < 60 * 60) { tx = _socketAt[si].X; ty = _socketAt[si].Y; _dw = _socketAt[si].W; _dh = _socketAt[si].H; }
            }
            // a ghost shows while the footprint still touches the grid
            bool near = overBoard && tx + _dw > 0 && ty + _dh > 0 && tx < _cols && ty < _rows;
            _ghostOn = near;
            Float?.Invoke(world, _drag == DragKind.Battery ? BenchArt.LineKey(LineId.Battery, D.CellsTier) : KeyOf(_dragKind), _drag == DragKind.MovePart && !overBoard, !near);
            if (!near) { _gx = _gy = int.MinValue; _previewB = null; PlaceGhostPicture(); UpdateCaption(); Redraw(); return; }
            if (tx == _gx && ty == _gy) return;
            _gx = tx; _gy = ty;
            ComputeGhost();
            Sfx.Tick(1.4f);
            Relayout();
            PlaceGhostPicture();
        }

        private void ComputeGhost()
        {
            var grid = BenchModel.PartGrid(D, _cols, _rows, _drag == DragKind.MovePart ? _dragIndex : -1);
            if (_drag == DragKind.Battery)
            {
                _ghostFits = _gx >= 0 && _gy >= 0 && _gx < _cols && _gy < _rows && grid[_gy * _cols + _gx] == -1;
                _ghostLegal = _ghostFits;
                _ghostWhy = _ghostFits ? null : "The battery needs a free cell";
                _previewB = null;
                if (_ghostFits && Eval != null)
                {
                    var t = D.Clone();
                    t.BatteryX = _gx; t.BatteryY = _gy;
                    _previewB = Eval(t);
                }
                return;
            }
            _ghostFits = BenchModel.Fits(grid, _cols, _rows, _gx, _gy, _dw, _dh, out _ghostWhy);
            string spot = _ghostFits ? BenchModel.SpotProblem(_dragKind, D, _cols, _rows, _gx, _gy, _dw, _dh, Sideways) : null;
            _ghostLegal = _ghostFits && spot == null;
            if (spot != null) _ghostWhy = spot;
            _previewB = null;
            if (_ghostFits && Eval != null)
            {
                var t = Hypothetical();
                _previewB = Eval(t);
            }
        }

        /// <summary>The design as it would be after the current drop.</summary>
        private Design Hypothetical()
        {
            var t = D.Clone();
            if (_drag == DragKind.MovePart)
            {
                var pl = t.Parts[_dragIndex];
                pl.X = _gx; pl.Y = _gy; pl.W = _dw; pl.H = _dh;
            }
            else if (_drag == DragKind.NewPart) t.Parts.Add(new Placement { Kind = (int)_dragKind, X = _gx, Y = _gy, W = _dw, H = _dh });
            BenchModel.KeepBattery(t);
            return t;
        }

        private void OnUp(PointerUpEvent e)
        {
            if (_press == Press.Pinch)
            {
                if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
                if (e.pointerId == _pinchB) { _pinchB = -1; _press = Press.Empty; _moved = true; _lastLocal = _pinchPosA; }
                else if (e.pointerId == _pressId) { _press = Press.None; if (_pinchB >= 0 && this.HasPointerCapture(_pinchB)) this.ReleasePointer(_pinchB); _pinchB = -1; }
                return;
            }
            if (_drag != DragKind.None && e.pointerId == _pointerId && this.HasPointerCapture(e.pointerId))
            {
                if (e.button != 0) return;
                _press = Press.None;
                try { Drop(e.position); }
                finally { if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId); }
                return;
            }
            if (_press == Press.Empty && e.pointerId == _pressId)
            {
                if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId);
                _press = Press.None;
                if (!_moved) Tap((Vector2)this.WorldToLocal(e.position));
            }
        }

        /// <summary>A tap that hit no part: place the armed part or the battery, or deselect.</summary>
        private void Tap(Vector2 local)
        {
            if (ReadOnly)
            {
                // frozen: a part can still be picked to read its figures
                int part = PartAtLocal(local);
                if (part >= 0) { Sfx.Click(); Select(part); } else Deselect();
                return;
            }
            int cx, cy;
            bool inside = CellAt(local, out cx, out cy);
            if (BatteryTool)
            {
                if (!inside) { BatteryTool = false; SelectionChanged?.Invoke(); UpdateCaption(); Redraw(); return; }
                PlaceBatteryNear(cx, cy);
                return;
            }
            if (ArmedKind >= 0)
            {
                if (!inside) { Disarm(); return; }
                PlaceArmedNear(cx, cy);
                return;
            }
            Deselect();
        }

        /// <summary>Clears the selection (the toolbar's [Done], Back).</summary>
        public void Deselect()
        {
            if (Selection < 0) return;
            Selection = -1;
            SelectionChanged?.Invoke();
            Redraw();
        }

        private void Drop(Vector2 world)
        {
            var kind = _drag;
            var pk = _dragKind;
            Float?.Invoke(world, "", true, false);
            if (!_moved)
            {
                EndDrag();
                // a click or tap on a bin drawer without moving arms that part instead
                if (kind == DragKind.NewPart) { if (Tapped != null) Tapped(pk); else Arm((int)pk); }
                else if (kind == DragKind.Battery) Deselect();
                Relayout();
                Redraw();
                return;
            }
            var local = (Vector2)this.WorldToLocal(world);
            if (kind == DragKind.MovePart && !contentRect.Contains(local))
            {
                // dragged off the board, onto the panel: take it off (the screen offers Undo)
                var pl = D.Parts[_dragIndex];
                BeforeEdit?.Invoke();
                LastRemoved = pl.Clone();
                D.Parts.RemoveAt(_dragIndex);
                Selection = -1;
                EndDrag();
                BenchModel.KeepBattery(D);
                Sfx.Whoosh();
                Kit.Haptic();
                Edited?.Invoke("remove");
                SelectionChanged?.Invoke();
                return;
            }
            bool drop = _ghostOn && _ghostFits;
            if (!drop)
            {
                bool wasOn = _ghostOn;
                EndDrag();
                if (kind == DragKind.NewPart && EasySocket && Missed != null && Missed(pk)) return;
                if (wasOn) { Sfx.Error(); Tween.Shake(this, 6, 0.25f); }
                Relayout();
                Redraw();
                return;
            }
            BeforeEdit?.Invoke();
            if (kind == DragKind.Battery) { D.BatteryX = _gx; D.BatteryY = _gy; }
            else if (kind == DragKind.MovePart)
            {
                var pl = D.Parts[_dragIndex];
                bool same = pl.X == _gx && pl.Y == _gy && pl.W == _dw && pl.H == _dh;
                pl.X = _gx; pl.Y = _gy; pl.W = _dw; pl.H = _dh;
                BenchModel.KeepBattery(D);
                if (same) { EndDrag(); Relayout(); Redraw(); return; }
            }
            else
            {
                D.Parts.Add(new Placement { Kind = (int)_dragKind, X = _gx, Y = _gy, W = _dw, H = _dh });
                Selection = D.Parts.Count - 1;
                BenchModel.KeepBattery(D);
            }
            EndDrag();
            Sfx.Place();
            Kit.Haptic();
            Edited?.Invoke(kind == DragKind.Battery ? "battery" : kind == DragKind.NewPart ? "place" : "move");
            if (kind == DragKind.NewPart) SelectionChanged?.Invoke();
        }

        private void EndDrag()
        {
            _drag = DragKind.None;
            _dragIndex = -1;
            _ghostOn = false;
            _previewB = null;
            _gx = _gy = int.MinValue;
            PlaceGhostPicture();
            UpdateCaption();
        }

        public void CancelDrag()
        {
            if (_drag == DragKind.None) return;
            if (_pointerId >= 0 && this.HasPointerCapture(_pointerId)) this.ReleasePointer(_pointerId);
            Float?.Invoke(Vector2.zero, "", true, false);
            EndDrag();
            Relayout();
            Redraw();
        }

        /// <summary>Drops whatever a lost finger was doing: the part goes back, no tap happens.</summary>
        private void LetGo()
        {
            CancelDrag();
            foreach (int id in new[] { _pressId, _pinchB }) if (id >= 0 && this.HasPointerCapture(id)) this.ReleasePointer(id);
            _press = Press.None;
            _pinchB = -1;
        }

        public bool Dragging { get { return _drag != DragKind.None; } }

        // ---------------------------------------------------------------- tap-to-place (armed part, battery tool)

        /// <summary>Arms a part kind from the bin (or disarms it when it is already armed).</summary>
        public void Arm(int kind)
        {
            if (ReadOnly || D == null) return;
            if (ArmedKind == kind) { Disarm(); return; }
            ArmedKind = kind;
            BatteryTool = false;
            _msg = null;   // the placing hint replaces any older note
            Selection = -1;
            ComputeArmCells();
            Sfx.Click();
            Kit.Haptic();
            SelectionChanged?.Invoke();
            UpdateCaption();
            Redraw();
        }

        /// <summary>Disarms the armed part and the battery tool. Returns true if either was on.</summary>
        public bool Disarm()
        {
            bool was = ArmedKind >= 0 || BatteryTool;
            ArmedKind = -1;
            BatteryTool = false;
            _armCells = null;
            if (was) { SelectionChanged?.Invoke(); UpdateCaption(); Redraw(); }
            return was;
        }

        private void ComputeArmCells()
        {
            if (ArmedKind < 0 || D == null || _cols <= 0) { _armCells = null; return; }
            _armCells = CellsFor((PartKind)ArmedKind, -1);
        }

        /// <summary>Every cell that some legal place of a part would cover. ignore: a placement that is in the hand.</summary>
        private bool[] CellsFor(PartKind k, int ignore)
        {
            var cells = new bool[_cols * _rows];
            int w, h;
            Bench.Footprint(k, D, MiniPicks, out w, out h);
            var grid = BenchModel.PartGrid(D, _cols, _rows, ignore);
            for (int o = 0; o < (w == h ? 1 : 2); o++)
            {
                int fw = o == 0 ? w : h, fh = o == 0 ? h : w;
                for (int y = 0; y + fh <= _rows; y++)
                    for (int x = 0; x + fw <= _cols; x++)
                    {
                        string why;
                        if (!BenchModel.Fits(grid, _cols, _rows, x, y, fw, fh, out why)) continue;
                        if (!Bench.SpotOk(k, D, x, y, fw, fh, _cols, _rows)) continue;
                        for (int yy = y; yy < y + fh; yy++) for (int xx = x; xx < x + fw; xx++) cells[yy * _cols + xx] = true;
                    }
            }
            return cells;
        }

        /// <summary>Places the armed part at the legal spot nearest the tapped cell (one that covers it first).</summary>
        private void PlaceArmedNear(int cx, int cy)
        {
            var k = (PartKind)ArmedKind;
            int w, h;
            Bench.Footprint(k, D, MiniPicks, out w, out h);
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            int bx = -1, by = -1, bw = w, bh = h;
            float best = float.MaxValue;
            for (int o = 0; o < (w == h ? 1 : 2); o++)
            {
                int fw = o == 0 ? w : h, fh = o == 0 ? h : w;
                for (int y = 0; y + fh <= _rows; y++)
                    for (int x = 0; x + fw <= _cols; x++)
                    {
                        string why;
                        if (!BenchModel.Fits(grid, _cols, _rows, x, y, fw, fh, out why)) continue;
                        if (!Bench.SpotOk(k, D, x, y, fw, fh, _cols, _rows)) continue;
                        bool covers = cx >= x && cx < x + fw && cy >= y && cy < y + fh;
                        float dx = x + fw / 2f - (cx + 0.5f), dy = y + fh / 2f - (cy + 0.5f);
                        float score = (covers ? 0 : 1000) + dx * dx + dy * dy + o * 0.01f;
                        if (score < best) { best = score; bx = x; by = y; bw = fw; bh = fh; }
                    }
            }
            if (bx < 0)
            {
                Sfx.Error();
                Tween.Shake(this, 6, 0.25f);
                Message("No room for it here", Theme.Red);
                return;
            }
            BeforeEdit?.Invoke();
            D.Parts.Add(new Placement { Kind = (int)k, X = bx, Y = by, W = bw, H = bh });
            Selection = D.Parts.Count - 1;
            BenchModel.KeepBattery(D);
            ArmedKind = -1;
            _armCells = null;
            Sfx.Place();
            Kit.Haptic();
            Edited?.Invoke("place");
            SelectionChanged?.Invoke();
        }

        /// <summary>Battery tool: anchors the battery on the free cell nearest the tapped one.</summary>
        private void PlaceBatteryNear(int cx, int cy)
        {
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            int bx = -1, by = -1;
            float best = float.MaxValue;
            for (int y = 0; y < _rows; y++)
                for (int x = 0; x < _cols; x++)
                {
                    if (grid[y * _cols + x] != -1) continue;
                    float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                    if (d < best) { best = d; bx = x; by = y; }
                }
            if (bx < 0) { Sfx.Error(); Message("No free cell left", Theme.Red); return; }
            BeforeEdit?.Invoke();
            D.BatteryX = bx; D.BatteryY = by;
            BatteryTool = false;
            Sfx.Place();
            Kit.Haptic();
            Edited?.Invoke("battery");
            SelectionChanged?.Invoke();
        }

        // ---------------------------------------------------------------- verbs (keys and buttons)

        /// <summary>R / right-click: rotates the part being dragged, or the selected (or hovered) part.</summary>
        public void RotateKey()
        {
            if (ReadOnly || D == null) return;
            if (_drag == DragKind.NewPart || _drag == DragKind.MovePart) { RotateDrag(); return; }
            int idx = Selection >= 0 ? Selection : (_hx >= 0 ? PartAtCell(_hx, _hy) : -1);
            if (idx >= 0) RotatePart(idx);
        }

        private void RotateDrag()
        {
            if (_dw == _dh) { Sfx.Tick(0.8f); return; }
            int t = _dw; _dw = _dh; _dh = t;
            _grab = new Vector2(_grab.y, _grab.x);
            _gx = _gy = int.MinValue;
            Sfx.Click();
            Kit.Haptic();
            UpdateDrag(_pointer);
        }

        public void RotatePart(int idx)
        {
            if (ReadOnly || idx < 0 || idx >= D.Parts.Count) return;
            var pl = D.Parts[idx];
            if (pl.W == pl.H) { Sfx.Tick(0.8f); Message("It is square: turning changes nothing", Theme.TextDim); return; }
            int nw = pl.H, nh = pl.W;
            int nx = Mathf.Clamp(pl.X, 0, Mathf.Max(0, _cols - nw)), ny = Mathf.Clamp(pl.Y, 0, Mathf.Max(0, _rows - nh));
            var grid = BenchModel.PartGrid(D, _cols, _rows, idx);
            string why;
            if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why))
            {
                // try the other anchor: keep the bottom-right corner
                nx = Mathf.Clamp(pl.X + pl.W - nw, 0, Mathf.Max(0, _cols - nw)); ny = Mathf.Clamp(pl.Y + pl.H - nh, 0, Mathf.Max(0, _rows - nh));
                if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why)) { Sfx.Error(); Message("No room to turn it here", Theme.Red); return; }
            }
            BeforeEdit?.Invoke();
            pl.X = nx; pl.Y = ny; pl.W = nw; pl.H = nh;
            BenchModel.KeepBattery(D);
            Sfx.Place();
            Edited?.Invoke("rotate");
        }

        /// <summary>Rotates the selected part (the selection toolbar's [Rotate]).</summary>
        public void RotateSelected() { if (Selection >= 0) RotatePart(Selection); }

        /// <summary>Delete / [Remove]: takes the selected part off the board (LastRemoved keeps it for the toast).</summary>
        public void RemoveSelected()
        {
            if (ReadOnly || D == null || Selection < 0 || Selection >= D.Parts.Count) return;
            BeforeEdit?.Invoke();
            LastRemoved = D.Parts[Selection].Clone();
            D.Parts.RemoveAt(Selection);
            Selection = -1;
            BenchModel.KeepBattery(D);
            Sfx.Whoosh();
            Edited?.Invoke("remove");
            SelectionChanged?.Invoke();
        }

        public void ToggleBatteryTool()
        {
            if (ReadOnly) return;
            BatteryTool = !BatteryTool;
            _msg = null;
            if (BatteryTool) { Selection = -1; ArmedKind = -1; _armCells = null; }
            SelectionChanged?.Invoke();
            UpdateCaption();
            Redraw();
        }

        // ---------------------------------------------------------------- the line over the board

        private void Message(string text, Color c, float seconds = 2.5f)
        {
            _msg = text;
            _msgColor = c;
            _msgUntil = _time + seconds;
            UpdateCaption();
        }

        /// <summary>Shows a one-line note in the caption / rule strip for a few seconds.</summary>
        public void Say(string text, Color c, float seconds = 2.5f) { Message(text, c, seconds); }

        /// <summary>
        /// Shows a note of one or two sentences in the lower part of the board. It takes no taps and goes after its time, with
        /// the next press on the board, or with null.
        /// </summary>
        public void Note(string text, float seconds)
        {
            bool on = !string.IsNullOrEmpty(text) && seconds > 0;
            bool was = _noteUntil > 0;
            _noteUntil = on ? _time + seconds : 0;
            if (!on && !was) return;
            _noteLabel.text = text ?? "";
            _noteBox.style.right = ZoomMode ? 78 : 6;   // left of the minimap
            _noteBox.style.bottom = 6;
            _noteBox.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on && !was) Tween.FadeIn(_noteBox, 0.2f);
            if (!on) Relayout();
        }

        /// <summary>Before was only tapped: the strip says how to keep it up.</summary>
        public void PeekTapped() { if (_peeking) { _peekTapped = true; UpdateCaption(); } }

        /// <summary>Takes a note back early, if it is still the one showing.</summary>
        public void Unsay(string text) { if (text != null && _msg == text) { _msg = null; UpdateCaption(); } }

        private void UpdateCaption()
        {
            if (D == null) return;
            Color color;
            string text = CaptionText(out color);
            bool show = !string.IsNullOrEmpty(text);
            _captionBox.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            _caption.text = text;
            _caption.style.color = color;
            _captionBox.style.right = ZoomMode ? 56 : 6;
            // never over the place the part is about to land on
            bool low = _drag != DragKind.None && _ghostOn && CellRect(_gx, _gy, _dw, _dh).yMin < contentRect.yMin + 36;
            _captionBox.style.top = low ? new StyleLength(StyleKeyword.Auto) : new StyleLength(4f);
            _captionBox.style.bottom = low ? new StyleLength(4f) : new StyleLength(StyleKeyword.Auto);
        }

        /// <summary>The one short line over the board, or null: the pictures say the rest.</summary>
        private string CaptionText(out Color color)
        {
            color = Theme.Text;
            if (_drag != DragKind.None && _ghostOn)
            {
                if (!_ghostFits || !_ghostLegal) { color = Theme.Red; return _ghostWhy; }
                if (_previewB == null || B == null) return null;
                double dh = _previewB.Hours - B.Hours;
                if (Math.Abs(dh) < 0.05) return null;
                color = dh < 0 ? Theme.Warn : Theme.Lime;
                return "Battery " + B.Hours.ToString("0.0") + " to " + _previewB.Hours.ToString("0.0") + " h";
            }
            if (_drag == DragKind.MovePart && _moved && !_ghostOn) { color = Theme.Warn; return "Let go to take it off"; }
            if (_peeking) { color = Theme.Amber; return _peekTapped ? "Before: hold to keep looking" : "Before: as you opened it"; }
            if (_msg != null) { color = _msgColor; return _msg; }
            if (ReadOnly) return null;   // the padlock says it
            if (BatteryTool) return "Tap where the battery goes";
            if (ArmedKind < 0) return null;
            if (_armCells != null && Array.IndexOf(_armCells, true) < 0) { color = Theme.Red; return "No room: make space first"; }
            return "Tap a glowing spot";
        }

        // ---------------------------------------------------------------- Before (a read-only look at an earlier state)

        private bool _peeking, _peekTapped;
        private Design _peekD;
        private BenchResult _peekB;
        private bool _peekRead, _peekZoomOn;
        private int _peekSel, _peekArmed;
        private bool _peekTool;
        private float _peekZoom;
        private Vector2 _peekPan;

        /// <summary>Shows another state of the design until <see cref="Unpeek"/>; selection, tools, zoom and pan wait.</summary>
        public void Peek(Design d, BenchResult b)
        {
            if (_peeking || D == null || d == null) return;
            CancelDrag();
            _peekD = D; _peekB = B; _peekRead = ReadOnly;
            _peekSel = Selection; _peekArmed = ArmedKind; _peekTool = BatteryTool;
            _peekZoom = _zoom; _peekPan = _pan; _peekZoomOn = ZoomMode;
            _peeking = true;
            _peekTapped = false;
            D = d; B = b; ReadOnly = true;
            Selection = -1; ArmedKind = -1; BatteryTool = false; _armCells = null;
            _hx = _hy = -1;
            Relayout();
            Redraw();
        }

        public void Unpeek()
        {
            if (!_peeking) return;
            _peeking = false;
            D = _peekD; B = _peekB; ReadOnly = _peekRead;
            Selection = _peekSel; ArmedKind = _peekArmed; BatteryTool = _peekTool;
            _zoom = _peekZoom; _pan = _peekPan; ZoomMode = _peekZoomOn;
            _peekD = null; _peekB = null;
            Relayout();
            ComputeArmCells();
            Redraw();
        }

        // ---------------------------------------------------------------- battery flood

        private sealed class FloodRun
        {
            public readonly List<Vector2Int> Cells = new List<Vector2Int>();
            public bool Gain, Clean, Told;
            public float Start, Delay;
            public int Lit;              // cells already started
            public string Text;
        }

        private const float FloodFade = 0.07f, FloodSpan = 0.32f, FloodStep = 0.04f;
        private const int FloodSounds = 8;
        private FloodRun _flood;
        private float _floodLabelUntil;

        /// <summary>
        /// Plays the battery's change since an earlier result, once an edit is finished: gained cells light in order with a
        /// rising tick, lost cells dim together with one low note, and the board glows when no cell is wasted any more. Under
        /// 400 ms in all; nothing plays when the cell count is the same. Reduce motion: only the figure and one tick.
        /// </summary>
        public void Flood(BenchResult from)
        {
            EndFlood();
            if (from == null || B == null || _peeking || from.BatteryCells == B.BatteryCells || from.Cols != B.Cols && from.Rows != B.Rows) return;   // another shape: another board
            bool gain = B.BatteryCells > from.BatteryCells;
            var f = new FloodRun { Gain = gain, Clean = B.DeadCells == 0 && from.DeadCells > 0, Start = _time };
            var has = gain ? B : from;
            var other = gain ? from : B;
            foreach (var bat in Batteries(has))
            for (int y = bat.yMin; y < bat.yMax; y++)
                for (int x = bat.xMin; x < bat.xMax; x++)
                {
                    if (x < 0 || y < 0 || x >= _cols || y >= _rows) continue;
                    if (InBattery(other, x, y)) continue;
                    f.Cells.Add(new Vector2Int(x, y));
                }
            // outward from the battery that was there (or from the anchor of a new one)
            var o = other.BatW > 0 ? new RectInt(other.BatX, other.BatY, other.BatW, other.BatH) : new RectInt(Mathf.Max(0, D.BatteryX), Mathf.Max(0, D.BatteryY), 1, 1);
            int Far(Vector2Int c)
            {
                int dx = c.x < o.xMin ? o.xMin - c.x : c.x >= o.xMax ? c.x - o.xMax + 1 : 0;
                int dy = c.y < o.yMin ? o.yMin - c.y : c.y >= o.yMax ? c.y - o.yMax + 1 : 0;
                return (dx + dy) * 10000 + c.y * 100 + c.x;
            }
            f.Cells.Sort((a, b) => Far(a).CompareTo(Far(b)));
            int n = Mathf.Max(1, f.Cells.Count);
            f.Delay = gain ? Mathf.Min(FloodStep, FloodSpan / n) : 0;
            int cells = B.BatteryCells - from.BatteryCells;
            double hours = B.Hours - from.Hours;
            f.Text = Math.Abs(hours) < 0.05 ? Signed(cells, "0") + (Math.Abs(cells) == 1 ? " cell" : " cells") : Signed(hours, "0.0") + " h";
            if (Tween.ReduceMotion)
            {
                Sfx.Tick(gain ? 1.3f : 0.5f);
                TellFlood(f);
                return;
            }
            _flood = f;
            if (!gain) { Sfx.Tick(0.5f); TellFlood(f); }
            StepFlood();
            Redraw();
        }

        private static string Signed(double v, string fmt) { return (v < 0 ? "−" : "+") + Math.Abs(v).ToString(fmt); }

        /// <summary>Jumps to the end state (a new touch, another edit).</summary>
        public void EndFlood()
        {
            bool was = _flood != null || _floodLabelUntil > 0;
            _flood = null;
            _floodLabelUntil = 0;
            if (!was) return;
            _floodLabel.style.display = DisplayStyle.None;
            Redraw();
        }

        private void StepFlood()
        {
            if (_floodLabelUntil > 0 && _time > _floodLabelUntil) { _floodLabelUntil = 0; _floodLabel.style.display = DisplayStyle.None; }
            var f = _flood;
            if (f == null) return;
            float t = _time - f.Start;
            int n = f.Cells.Count;
            if (f.Gain && f.Lit < n)
            {
                int lit = Mathf.Min(n, 1 + Mathf.FloorToInt(t / Mathf.Max(0.0001f, f.Delay)));
                // at most 8 ticks for the whole flood, and one a frame
                int before = f.Lit == 0 ? -1 : FloodSlot(f.Lit - 1, n), now = FloodSlot(lit - 1, n);
                if (now > before) Sfx.Tick(1f + 0.08f * now);
                f.Lit = lit;
                if (lit == n) TellFlood(f);
            }
            if (t > (n > 0 ? (n - 1) * f.Delay : 0) + FloodFade && t > (f.Clean ? FloodSpan + FloodFade : f.Gain ? 0 : 0.2f)) _flood = null;
            Redraw();
        }

        private static int FloodSlot(int i, int n) { return n <= FloodSounds ? i : i * FloodSounds / n; }

        private void TellFlood(FloodRun f)
        {
            if (f.Told) return;
            f.Told = true;
            Kit.Haptic(HapticKind.Detent);
            var at = B.BatW > 0 ? CellRect(B.BatX, B.BatY, B.BatW, B.BatH) : _grid;
            const float w = 84, h = 24;
            var r = contentRect;
            float right = r.xMax - (ZoomMode ? 74 : 4);   // zoomed, the buttons and the minimap hold the right edge
            float x = Mathf.Clamp(at.center.x, r.xMin + w / 2 + 4, Mathf.Max(r.xMin + w / 2 + 4, right - w / 2));
            float y = Mathf.Clamp(at.center.y, r.yMin + h / 2 + 30, Mathf.Max(r.yMin + h / 2 + 30, r.yMax - h / 2 - 2));
            Place(_floodLabel, new Vector2(x, y), f.Text, w);
            _floodLabel.style.color = f.Gain ? Theme.Lime : Theme.Warn;
            _floodLabel.style.display = DisplayStyle.Flex;
            Tween.PopIn(_floodLabel, 0.2f);
            _floodLabelUntil = _time + 1.6f;
        }

        private float CleanGlow()
        {
            if (_flood == null || !_flood.Clean) return 0;
            float k = (_time - _flood.Start) / (FloodSpan + FloodFade);
            return k <= 0 || k >= 1 ? 0 : Mathf.Sin(k * Mathf.PI);
        }

        private void DrawFlood(Painter2D p)
        {
            var f = _flood;
            if (f == null) return;
            float t = _time - f.Start;
            for (int i = 0; i < f.Cells.Count; i++)
            {
                var c = f.Cells[i];
                if (c.x >= _cols || c.y >= _rows) continue;
                if (f.Gain) BenchArt.FloodCell(p, Shrink(CellRect(c.x, c.y, 1, 1), 4), Mathf.Clamp01((t - i * f.Delay) / FloodFade));
                else Drawn.FillRoundRect(p, Shrink(CellRect(c.x, c.y, 1, 1), 4), 4, BenchArt.A(Theme.Blue, 0.5f * (1 - Mathf.Clamp01(t / 0.2f))));
            }
            float glow = CleanGlow();
            if (glow > 0) Drawn.StrokeRoundRect(p, _grid, 8, BenchArt.A(Theme.Lime, glow), 5);
        }

        // ---------------------------------------------------------------- minimap (zoom mode)

        /// <summary>A 64 u overview in the corner: the whole board and the part of it in view.</summary>
        private sealed class MiniMap : Drawn
        {
            private readonly BenchBoard _b;
            public MiniMap(BenchBoard b) { _b = b; pickingMode = PickingMode.Ignore; }

            protected override void Draw(Painter2D p, Rect r)
            {
                var c = _b._content;
                var view = _b.contentRect;
                if (c.width < 1 || c.height < 1) return;
                FillRoundRect(p, r, 6, new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.9f));
                StrokeRoundRect(p, r, 6, Theme.Hairline, 1);
                float s = Mathf.Min((r.width - 8) / c.width, (r.height - 8) / c.height);
                var o = new Vector2(r.center.x - c.width * s / 2, r.center.y - c.height * s / 2);
                Rect M(Rect x) { return new Rect(o.x + (x.x - c.x) * s, o.y + (x.y - c.y) * s, x.width * s, x.height * s); }
                FillRoundRect(p, M(_b._body), 2, BenchArt.A(Theme.BoardGreenLight, 0.9f));
                if (_b.D != null)
                    foreach (var pl in _b.D.Parts) FillRoundRect(p, M(_b.CellRect(pl.X, pl.Y, pl.W, pl.H)), 1, BenchArt.A(BenchArt.PartAccent((PartKind)pl.Kind), 0.9f));
                var v = M(view);
                v = Rect.MinMaxRect(Mathf.Max(v.xMin, r.xMin + 2), Mathf.Max(v.yMin, r.yMin + 2), Mathf.Min(v.xMax, r.xMax - 2), Mathf.Min(v.yMax, r.yMax - 2));
                StrokeRoundRect(p, v, 2, Theme.Amber, 1.5f);
            }
        }
    }
}
