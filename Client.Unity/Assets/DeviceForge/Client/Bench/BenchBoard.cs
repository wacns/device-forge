using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Board (§5.2, §5.5): a top-down Painter2D view of the device's insides.
    /// Board-green substrate with copper traces, 8 mm cells, the keypad zone, the battery rectangle, hatched dead
    /// cells, hot-spot glows and red outlines on illegal parts. Parts are dragged in from the bin or moved on the
    /// board; a ghost shows where they will land. The board edits the Design in place and raises Edited; the owner
    /// re-evaluates and calls SetResult.
    ///
    /// Two drawings (docs/LAYOUT.md §4.2):
    /// - True scale (Wide): the device outline at real proportions with dimension lines and the keypad zone.
    /// - Schematic (Compact, Regular): the cell grid at a touchable pitch (at most 56 u), the input zone as a 28 u band
    ///   with a break mark, and mm as text. On Compact the board lies on its side (the device's top on the left), and
    ///   Regular turns it when that gives a bigger pitch. Below a 36 u pitch the board enters zoom mode: 1.5x or more,
    ///   one-finger pan on empty cells, pinch, [+]/[−] buttons and a minimap.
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

        /// <summary>Schematic drawing at a touchable pitch (Compact and Regular); false = true scale (Wide).</summary>
        public bool Schematic;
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
        /// <summary>Floating drag chip outside the board: world position, text, legal, visible.</summary>
        public Action<Vector2, string, bool, bool> Float;

        public const float FingerLift = 24;

        // layout (local u)
        private Rect _body, _grid, _keypad, _content;
        private float _px, _cell, _fitCell;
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

        // animation
        private float _time;
        private int _flash = -1;
        private float _flashUntil;
        private string _msg;
        private Color _msgColor;
        private float _msgUntil;

        // labels and children
        private readonly Label _wDim, _hDim, _keypadLabel, _batteryLabel, _displayLabel, _caption, _cellsLabel, _floodLabel;
        private readonly List<Rect> _labelsAt = new List<Rect>();   // where the battery, part and display labels sit
        private Rect _batteryAt;            // the battery label, empty when it is off
        private readonly VisualElement _noteBox;
        private readonly Label _noteLabel;
        private float _noteUntil;
        private readonly List<Label> _partLabels = new List<Label>();
        private readonly List<Vector4> _traces = new List<Vector4>();
        private readonly List<Vector2> _vias = new List<Vector2>();
        private int _traceCols = -1, _traceRows = -1;
        private readonly VisualElement _zoomBox;
        private readonly MiniMap _mini;

        public BenchBoard()
        {
            focusable = false;
            style.flexGrow = 1;
            _wDim = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _hDim = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _keypadLabel = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _batteryLabel = MakeLabel(Theme.FsTiny, Theme.Hex(0xCFE2FF));
            _displayLabel = MakeLabel(Theme.FsTiny, Theme.Teal);
            // both sit on busy artwork: a dark plate keeps them readable
            _floodLabel = MakeLabel(Theme.FsSmall, Theme.Lime);
            _floodLabel.style.display = DisplayStyle.None;
            foreach (var l in new[] { _batteryLabel, _displayLabel, _floodLabel })
            {
                l.style.backgroundColor = new Color(0.05f, 0.08f, 0.12f, 0.82f);
                Kit.Radius(l, 5);
            }
            _cellsLabel = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _caption = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _caption.pickingMode = PickingMode.Ignore;
            _caption.style.position = Position.Absolute;
            _caption.style.left = 0; _caption.style.right = 0; _caption.style.bottom = 2;
            _caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            _caption.style.whiteSpace = WhiteSpace.NoWrap;
            _caption.style.overflow = Overflow.Hidden;
            _caption.style.textOverflow = TextOverflow.Ellipsis;
            _caption.AddToClassList("df-ellipsis");
            Add(_caption);
            _floodLabel.BringToFront();

            // zoom mode: [+] [−] and the minimap
            _zoomBox = new VisualElement();
            _zoomBox.style.position = Position.Absolute;
            _zoomBox.style.right = 6; _zoomBox.style.top = ZoomTop;
            _zoomBox.AddToClassList("df-seg");
            var zin = Kit.BenchToolButton(Kit.BenchGlyph.Plus, "", () => ZoomBy(1.25f), Kit.BtnKind.Normal, true);
            var zout = Kit.BenchToolButton(Kit.BenchGlyph.Minus, "", () => ZoomBy(0.8f), Kit.BtnKind.Normal, true);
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
            _noteLabel.style.whiteSpace = WhiteSpace.Normal;
            _noteLabel.style.maxWidth = 460;
            _noteLabel.style.paddingLeft = 10; _noteLabel.style.paddingRight = 8;
            _noteLabel.style.paddingTop = _noteLabel.style.paddingBottom = 6;
            _noteLabel.style.backgroundColor = new Color(Theme.Raised.r, Theme.Raised.g, Theme.Raised.b, 1f);
            Kit.Radius(_noteLabel, 6);
            Kit.Border(_noteLabel, Theme.Hairline);
            _noteLabel.style.borderLeftWidth = 3; _noteLabel.style.borderLeftColor = Theme.Amber;
            _noteBox.Add(_noteLabel);
            Add(_noteBox);
            _noteBox.RegisterCallback<GeometryChangedEvent>(_ => Relayout());   // the battery label makes room

            RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerLeaveEvent>(e => { if (_drag == DragKind.None && e.pointerType == UnityEngine.UIElements.PointerType.mouse) { _hx = _hy = -1; UpdateCaption(); Redraw(); } });
            RegisterCallback<PointerCaptureOutEvent>(e =>
            {
                if (_drag != DragKind.None && e.pointerId == _pointerId) CancelDrag();
                if (_press != Press.None && e.pointerId == _pressId) _press = Press.None;
            });
            RegisterCallback<PointerCancelEvent>(e => { if (_drag != DragKind.None && e.pointerId == _pointerId) CancelDrag(); _press = Press.None; });
        }

        private Label MakeLabel(int size, Color c)
        {
            var l = Kit.Display("", size, c);
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.overflow = Overflow.Hidden;
            l.AddToClassList("df-ellipsis");
            l.style.textOverflow = TextOverflow.Ellipsis;
            Add(l);
            return l;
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
            if (_drag != DragKind.None && _moved && ZoomMode) AutoPan(dt);
            StepFlood();
            if (_noteUntil > 0 && _time > _noteUntil) Note(null, 0);
            bool animate = _flash >= 0 || _flood != null || BatteryTool || ArmedKind >= 0 || _drag != DragKind.None || (B != null && (B.HotSpots > 0 || MissingRequired()));
            if (_flash >= 0 && _time > _flashUntil) _flash = -1;
            if (animate) Redraw();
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
            double gx0 = (D.W - _cols * Defs.CellMm) / 2.0, gy0 = 5;
            float c = (float)Defs.CellMm;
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
            int input = Mathf.Clamp(D.Input, 0, 2);
            double zone = Defs.InputZoneMm[input];
            if (!Schematic) LayoutTrueScale(r, zone);
            else LayoutSchematic(r);

            if (_traceCols != _cols || _traceRows != _rows) BuildTraces();

            if (!Schematic)
            {
                Place(_wDim, new Vector2(_body.center.x, _body.yMin - 26), D.W.ToString("0") + " mm", 120);
                Place(_hDim, new Vector2(_body.xMax + 46, _body.center.y), D.H.ToString("0") + " mm", 80);
                Place(_cellsLabel, new Vector2(_body.xMax + 46, _body.center.y + 22), _cols + " × " + _rows, 80);
                _cellsLabel.style.display = DisplayStyle.Flex;
                _keypadLabel.style.rotate = new Rotate(0);
                Place(_keypadLabel, new Vector2(_keypad.center.x, _keypad.yMax - 9), Defs.InputNames[input].ToUpperInvariant() + "  ·  " + zone.ToString("0") + " MM", _keypad.width);
                _wDim.style.unityTextAlign = TextAnchor.MiddleCenter;
                _hDim.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            else
            {
                // one label line above the board: "TOP" by the device's top, the size on the right
                float lineY = _content.y + 10;
                _wDim.style.unityTextAlign = TextAnchor.MiddleLeft;
                _hDim.style.unityTextAlign = TextAnchor.MiddleRight;
                float lw = Mathf.Max(60, _content.width * 0.5f - 12);
                if (Sideways)
                {
                    Place(_wDim, new Vector2(_content.x + 16 + lw / 2, lineY), "TOP", lw);
                    Place(_hDim, new Vector2(_content.xMax - lw / 2, lineY), D.H.ToString("0") + " × " + D.W.ToString("0") + " mm  ·  " + _rows + " × " + _cols, lw);
                }
                else
                {
                    Place(_wDim, new Vector2(_content.x + 16 + lw / 2, lineY), "TOP  ·  " + D.W.ToString("0") + " mm across", lw);
                    Place(_hDim, new Vector2(_content.xMax - lw / 2, lineY), D.H.ToString("0") + " mm  ·  " + _cols + " × " + _rows, lw);
                }
                _cellsLabel.style.display = DisplayStyle.None;
                string kl = Defs.InputNames[input].ToUpperInvariant() + "  ·  " + zone.ToString("0") + " MM";
                if (Sideways)
                {
                    Place(_keypadLabel, _keypad.center, kl, _keypad.height - 8);
                    _keypadLabel.style.rotate = new Rotate(-90);
                }
                else
                {
                    Place(_keypadLabel, _keypad.center, kl, _keypad.width - 8);
                    _keypadLabel.style.rotate = new Rotate(0);
                }
            }

            var taken = new List<Rect>();
            _labelsAt.Clear();

            // zoomed, the buttons, the minimap and the board's edge hide what is under them: labels look for a clear spot in view
            var view = new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4);
            bool noteOn = _noteUntil > 0 && _noteBox.layout.height > 1;
            if (ZoomMode) { taken.Add(new Rect(r.xMax - 54, r.y + ZoomTop - 4, 54, 100)); taken.Add(new Rect(r.xMax - 74, r.yMax - 74, 74, 74)); }
            if (Schematic) taken.Add(new Rect(r.x, Mathf.Max(0, _content.y), r.width, SLabel));   // the message strip
            if (noteOn) taken.Add(_noteBox.layout);

            // battery label
            _batteryAt = Rect.zero;
            if (B != null && B.BatW > 0)
            {
                var br = CellRect(B.BatX, B.BatY, B.BatW, B.BatH);
                var room = new Rect(br.x + 4, br.y + 1, br.width - 8, br.height - 2);
                if (ZoomMode || noteOn) room = Overlap(room, view);
                // the long label, or only the figure where that fits and the long one does not
                bool on = false;
                foreach (float lw2 in new[] { Mathf.Min(room.width, 116), Mathf.Min(room.width, 58) })
                {
                    Vector2 at;
                    if (lw2 < 40 || !ClearSpot(room, lw2, 16, taken, out at)) continue;
                    Place(_batteryLabel, at, lw2 >= 96 ? B.Wh.ToString("0.0") + " Wh · " + Defs.ChemistryName(D.CellsTier) : B.Wh.ToString("0.0") + " Wh", lw2);
                    _batteryAt = new Rect(at.x - lw2 / 2, at.y - 8, lw2, 16);
                    on = true;
                    break;
                }
                _batteryLabel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (on) { taken.Add(_batteryAt); _labelsAt.Add(_batteryAt); }
                if (D.BatteryX >= 0)
                {
                    var ac = CellRect(D.BatteryX, D.BatteryY, 1, 1).center;
                    taken.Add(new Rect(ac.x - 9, ac.y - 9, 18, 18));
                }
            }
            else _batteryLabel.style.display = DisplayStyle.None;

            // part labels (parts of two cells or more)
            while (_partLabels.Count < D.Parts.Count) _partLabels.Add(MakeLabel(Theme.FsTiny, Theme.Text));
            for (int i = 0; i < _partLabels.Count; i++)
            {
                var l = _partLabels[i];
                if (i >= D.Parts.Count) { l.style.display = DisplayStyle.None; continue; }
                var p = D.Parts[i];
                var pr = CellRect(p.X, p.Y, p.W, p.H);
                bool big = p.W * p.H >= 2 && pr.width >= 44;
                l.style.display = big ? DisplayStyle.Flex : DisplayStyle.None;
                Place(l, new Vector2(pr.center.x, pr.yMax - 13), BenchModel.PartShort[p.Kind], pr.width);
                if (big) _labelsAt.Add(new Rect(pr.x, pr.yMax - 21, pr.width, 16));
                l.style.opacity = _drag == DragKind.MovePart && i == _dragIndex ? 0.3f : 1f;
                taken.Add(Shrink(pr, 3));   // the display label never covers a part
            }

            // display outline on the front face: its label only where it covers no other label
            var dr = DisplayRect();
            if (ZoomMode) dr = Overlap(dr, view);
            float dw = Schematic ? 82 : 92;
            bool free = false;
            if (dr.width >= dw && dr.height > 20)
            {
                // the first free spot inside the outline: bottom, top, then the rows between; centre, right, left
                for (int row = 0; row < 5 && !free; row++)
                {
                    float cy = row == 0 ? dr.yMax - 11 : row == 1 ? dr.yMin + 11 : Mathf.Lerp(dr.yMin + 11, dr.yMax - 11, row == 2 ? 0.75f : row == 3 ? 0.25f : 0.5f);
                    for (int side = 0; side < 3 && !free; side++)
                    {
                        float cx = side == 0 ? dr.center.x : side == 1 ? dr.xMax - dw / 2 - 2 : dr.xMin + dw / 2 + 2;
                        var dl = new Rect(cx - dw / 2, cy - 8, dw, 16);
                        bool hit = false;
                        foreach (var t in taken) if (t.Overlaps(dl)) { hit = true; break; }
                        if (hit) continue;
                        free = true;
                        _labelsAt.Add(dl);
                        Place(_displayLabel, new Vector2(cx, cy), D.Diagonal.ToString("0.0") + "\" DISPLAY", dw);
                    }
                }
            }
            _displayLabel.style.display = free ? DisplayStyle.Flex : DisplayStyle.None;

            _zoomBox.style.display = ZoomMode ? DisplayStyle.Flex : DisplayStyle.None;
            _mini.style.display = ZoomMode ? DisplayStyle.Flex : DisplayStyle.None;
            if (ZoomMode) _mini.Redraw();
            UpdateCaption();
        }

        private const float ZoomTop = 26;   // just under the message strip

        private static Rect Overlap(Rect a, Rect b)
        {
            float x = Mathf.Max(a.xMin, b.xMin), y = Mathf.Max(a.yMin, b.yMin);
            return new Rect(x, y, Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - x), Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - y));
        }

        /// <summary>The centre of a w × h box inside an area, clear of the taken rects and as near the area's middle as it gets.</summary>
        private static bool ClearSpot(Rect area, float w, float h, List<Rect> taken, out Vector2 centre)
        {
            centre = area.center;
            if (area.width < w || area.height < h) return false;
            foreach (float ky in new[] { 0.5f, 0.3f, 0.7f, 0.1f, 0.9f, 0f, 1f })
                foreach (float kx in new[] { 0.5f, 0.25f, 0.75f, 0f, 1f })
                {
                    var box = new Rect(area.x + kx * (area.width - w), area.y + ky * (area.height - h), w, h);
                    if (taken.Exists(t => t.Overlaps(box))) continue;
                    centre = box.center;
                    return true;
                }
            return false;
        }

        private void LayoutTrueScale(Rect r, double zone)
        {
            Sideways = false;
            ZoomMode = false;
            _zoom = 1; _pan = Vector2.zero;
            float padL = 34, padR = 78, padT = 46, padB = 34;
            _px = Mathf.Min((r.width - padL - padR) / (float)D.W, (r.height - padT - padB) / (float)D.H);
            _px = Mathf.Max(0.5f, _px);
            float bw = (float)D.W * _px, bh = (float)D.H * _px;
            float bx = r.x + padL + (r.width - padL - padR - bw) / 2;
            float by = r.y + padT + (r.height - padT - padB - bh) / 2;
            _body = new Rect(bx, by, bw, bh);
            _content = _body;
            _cell = (float)Defs.CellMm * _px;
            _fitCell = _cell;
            float gw = _cols * _cell, gh = _rows * _cell;
            _grid = new Rect(bx + (bw - gw) / 2, by + 5 * _px, gw, gh);
            _keypad = new Rect(bx + 3 * _px, by + bh - (float)(5 + zone) * _px, bw - 6 * _px, (float)zone * _px);
        }

        // schematic metrics (u)
        private const float SPad = 6, SLabel = 20, SSide = 8, STop = 8, SBandGap = 4, SBand = 28, SBottom = 6;
        private const float SAlong = STop + SBandGap + SBand + SBottom, SAcross = 2 * SSide;
        public const float MinPitch = 36, MaxPitch = 56;

        private void LayoutSchematic(Rect r)
        {
            float pP = Mathf.Min((r.width - SAcross - 2 * SPad) / _cols, (r.height - SLabel - SAlong - 2 * SPad) / _rows, MaxPitch);
            float pS = Mathf.Min((r.width - SAlong - 2 * SPad) / _rows, (r.height - SLabel - SAcross - 2 * SPad) / _cols, MaxPitch);
            Sideways = Orient == 1 || (Orient == 2 && pS > pP + 2 && pP < 44);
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
            _px = _cell / (float)Defs.CellMm;

            var size = Sideways ? new Vector2(_rows * _cell + SAlong, SLabel + _cols * _cell + SAcross)
                                : new Vector2(_cols * _cell + SAcross, SLabel + _rows * _cell + SAlong);
            var centred = r.center - size / 2;
            var origin = centred + (zoom ? _pan : Vector2.zero);
            if (zoom)
            {
                origin.x = size.x + 2 * SPad > r.width ? Mathf.Clamp(origin.x, r.xMax - size.x - SPad, r.x + SPad) : centred.x;
                origin.y = size.y + 2 * SPad > r.height ? Mathf.Clamp(origin.y, r.yMax - size.y - SPad, r.y + SPad) : centred.y;
                _pan = origin - centred;
            }
            _content = new Rect(origin, size);
            _grid = Sideways ? new Rect(origin.x + STop, origin.y + SLabel + SSide, _rows * _cell, _cols * _cell)
                             : new Rect(origin.x + SSide, origin.y + SLabel + STop, _cols * _cell, _rows * _cell);
            float sc = SSide / _cell, tc = STop / _cell;
            _body = UnitsRect(-sc, -tc, _cols + 2 * sc, _rows + (STop + SBandGap + SBand + SBottom) / _cell);
            _keypad = UnitsRect(0, _rows + SBandGap / _cell, _cols, SBand / _cell);
        }

        private static void Place(Label l, Vector2 centre, string text, float width)
        {
            l.text = text;
            l.style.width = width;
            l.style.height = 16;
            l.style.left = centre.x - width / 2;
            l.style.top = centre.y - 8;
        }

        private Rect DisplayRect()
        {
            double diag = Math.Max(Defs.MinDiagonal, D.Diagonal);
            double sw = Bench.ScreenWidthMm(diag), sh = Bench.ScreenHeightMm(diag);
            return MmRect(D.W / 2 - sw / 2, 7, sw, sh);
        }

        private void BuildTraces()
        {
            _traceCols = _cols; _traceRows = _rows;
            _traces.Clear(); _vias.Clear();
            uint seed = (uint)(_cols * 73856093 ^ _rows * 19349663) | 1u;
            float Rnd() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed & 0xFFFFFF) / (float)0x1000000; }
            int n = 6 + _cols * _rows / 3;
            for (int i = 0; i < n; i++)
            {
                // traces in cell units, on quarter lines so they read as copper between pads
                float x = Mathf.Floor(Rnd() * _cols * 4) / 4f, y = Mathf.Floor(Rnd() * _rows * 4) / 4f;
                int segs = 2 + (int)(Rnd() * 3);
                _vias.Add(new Vector2(x, y));
                for (int s = 0; s < segs; s++)
                {
                    float len = 0.5f + Mathf.Floor(Rnd() * 6) / 4f;
                    int dir = (int)(Rnd() * 6);
                    float nx = x, ny = y;
                    if (dir <= 1) nx += dir == 0 ? len : -len;
                    else if (dir <= 3) ny += dir == 2 ? len : -len;
                    else { nx += len * 0.7f * (dir == 4 ? 1 : -1); ny += len * 0.7f; }
                    nx = Mathf.Clamp(nx, 0.1f, _cols - 0.1f); ny = Mathf.Clamp(ny, 0.1f, _rows - 0.1f);
                    _traces.Add(new Vector4(x, y, nx, ny));
                    x = nx; y = ny;
                }
                _vias.Add(new Vector2(x, y));
            }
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
            DrawBlueprint(p, r);
            if (!Schematic) DrawDimensions(p);
            else DrawTopMark(p);

            // body: shell rim, then the board substrate
            float rad = Mathf.Min(_body.width, _body.height) * (Schematic ? 0.08f : 0.14f);
            Drawn.FillRoundRect(p, new Rect(_body.x + 3, _body.y + 6, _body.width, _body.height), rad, new Color(0, 0, 0, 0.35f));
            Drawn.FillRoundRect(p, _body, rad, Theme.Shells[Mathf.Clamp(D.ShellColor, 0, Theme.Shells.Length - 1)] * new Color(0.55f, 0.55f, 0.55f, 1));
            float rim = Schematic ? 4 : 1.5f * _px;
            var inner = new Rect(_body.x + rim, _body.y + rim, _body.width - 2 * rim, _body.height - 2 * rim);
            Drawn.FillRoundRect(p, inner, Mathf.Max(2, rad - rim), BenchArt.SubstrateDark);
            // the substrate margin stays inside the rim (at a big pitch a quarter cell is wider than the schematic's side margin)
            float sm = Schematic ? Mathf.Min(0.25f * _cell, SSide - rim) : 0.25f * _cell;
            Drawn.FillRoundRect(p, new Rect(_grid.x - sm, _grid.y - sm, _grid.width + 2 * sm, _grid.height + 2 * sm), 6, BenchArt.Substrate);
            Drawn.StrokeRoundRect(p, _body, rad, BenchArt.A(Theme.Text, 0.25f), 1.2f);

            DrawTraces(p);
            DrawCells(p);
            DrawKeypad(p);
            if (B != null && B.BatW > 0)
            {
                var br = CellRect(B.BatX, B.BatY, B.BatW, B.BatH);
                BenchArt.Battery(p, Shrink(br, 2), Sideways ? B.BatH : B.BatW, Sideways ? B.BatW : B.BatH, _cell);
                if (D.BatteryX >= 0)
                {
                    var ac = CellRect(D.BatteryX, D.BatteryY, 1, 1).center;
                    Drawn.Circle(p, ac, 4, Theme.Hex(0xCFE2FF));
                    p.strokeColor = BenchArt.A(Theme.Blue, 0.9f); p.lineWidth = 1.5f;
                    p.BeginPath(); p.Arc(ac, 8, 0, 360); p.Stroke();
                }
            }
            DrawFlood(p);
            DrawParts(p);
            DrawHotSpots(p);
            DrawDisplayOutline(p);
            DrawMissing(p);
            DrawArmed(p);
            DrawHover(p);
            DrawGhost(p);
        }

        private static Rect Shrink(Rect r, float d) { return new Rect(r.x + d, r.y + d, r.width - 2 * d, r.height - 2 * d); }

        private void DrawBlueprint(Painter2D p, Rect r)
        {
            var c = BenchArt.A(Theme.Hairline, 0.35f);
            float step = 24;
            for (float x = r.xMin + (r.width % step) / 2; x < r.xMax; x += step) Drawn.Line(p, new Vector2(x, r.yMin), new Vector2(x, r.yMax), c, 1);
            for (float y = r.yMin + (r.height % step) / 2; y < r.yMax; y += step) Drawn.Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), c, 1);
        }

        private void DrawDimensions(Painter2D p)
        {
            var c = BenchArt.A(Theme.TextDim, 0.8f);
            // width, above the body
            float y = _body.yMin - 18;
            Drawn.Line(p, new Vector2(_body.xMin, y), new Vector2(_body.xMax, y), c, 1);
            Drawn.Line(p, new Vector2(_body.xMin, y - 6), new Vector2(_body.xMin, _body.yMin - 4), c, 1);
            Drawn.Line(p, new Vector2(_body.xMax, y - 6), new Vector2(_body.xMax, _body.yMin - 4), c, 1);
            Arrow(p, new Vector2(_body.xMin, y), new Vector2(1, 0), c);
            Arrow(p, new Vector2(_body.xMax, y), new Vector2(-1, 0), c);
            // height, right of the body
            float x = _body.xMax + 18;
            Drawn.Line(p, new Vector2(x, _body.yMin), new Vector2(x, _body.yMax), c, 1);
            Drawn.Line(p, new Vector2(_body.xMax + 4, _body.yMin), new Vector2(x + 6, _body.yMin), c, 1);
            Drawn.Line(p, new Vector2(_body.xMax + 4, _body.yMax), new Vector2(x + 6, _body.yMax), c, 1);
            Arrow(p, new Vector2(x, _body.yMin), new Vector2(0, 1), c);
            Arrow(p, new Vector2(x, _body.yMax), new Vector2(0, -1), c);
            // the cell scale bar, left of the grid
            float sx = _body.xMin - 16;
            Drawn.Line(p, new Vector2(sx, _grid.yMin), new Vector2(sx, _grid.yMin + _cell), BenchArt.A(Theme.Copper, 0.9f), 2);
            Drawn.Line(p, new Vector2(sx - 4, _grid.yMin), new Vector2(sx + 4, _grid.yMin), BenchArt.A(Theme.Copper, 0.9f), 1);
            Drawn.Line(p, new Vector2(sx - 4, _grid.yMin + _cell), new Vector2(sx + 4, _grid.yMin + _cell), BenchArt.A(Theme.Copper, 0.9f), 1);
        }

        /// <summary>Schematic: an amber triangle before the "TOP" label pointing at the device's top edge.</summary>
        private void DrawTopMark(Painter2D p)
        {
            if (_caption.style.display == DisplayStyle.Flex && Schematic) return;   // the rule strip covers the label line
            var c = new Vector2(_content.x + 7, _content.y + 10);
            p.fillColor = Theme.Amber;
            p.BeginPath();
            if (Sideways) { p.MoveTo(c + new Vector2(-5, 0)); p.LineTo(c + new Vector2(4, -5)); p.LineTo(c + new Vector2(4, 5)); }
            else { p.MoveTo(c + new Vector2(0, -5)); p.LineTo(c + new Vector2(5, 4)); p.LineTo(c + new Vector2(-5, 4)); }
            p.ClosePath(); p.Fill();
        }

        private static void Arrow(Painter2D p, Vector2 tip, Vector2 dir, Color c)
        {
            var n = new Vector2(-dir.y, dir.x);
            p.fillColor = c;
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip + dir * 7 + n * 3); p.LineTo(tip + dir * 7 - n * 3); p.ClosePath(); p.Fill();
        }

        private void DrawTraces(Painter2D p)
        {
            float glow = TraceGlow();
            var c = BenchArt.A(Color.Lerp(Theme.Copper, Theme.Amber, glow), 0.30f + 0.65f * glow);
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            foreach (var t in _traces)
                Drawn.Line(p, CellPt(t.x, t.y), CellPt(t.z, t.w), c, Mathf.Max(1.2f, _cell * 0.045f) * (1 + 0.8f * glow));
            foreach (var v in _vias)
            {
                var pos = CellPt(v.x, v.y);
                Drawn.Circle(p, pos, Mathf.Max(2, _cell * 0.07f), BenchArt.A(Theme.Copper, 0.55f));
                Drawn.Circle(p, pos, Mathf.Max(1, _cell * 0.03f), BenchArt.SubstrateDark);
            }
        }

        private void DrawCells(Painter2D p)
        {
            var line = BenchArt.CellLine;
            int sc = Sideways ? _rows : _cols, sr = Sideways ? _cols : _rows;
            for (int x = 0; x <= sc; x++) Drawn.Line(p, new Vector2(_grid.x + x * _cell, _grid.y), new Vector2(_grid.x + x * _cell, _grid.yMax), line, 1);
            for (int y = 0; y <= sr; y++) Drawn.Line(p, new Vector2(_grid.x, _grid.y + y * _cell), new Vector2(_grid.xMax, _grid.y + y * _cell), line, 1);
            // corner pads on each cell crossing
            for (int x = 0; x <= sc; x++)
                for (int y = 0; y <= sr; y++)
                    Drawn.Circle(p, new Vector2(_grid.x + x * _cell, _grid.y + y * _cell), 1.6f, BenchArt.A(Theme.Copper, 0.45f));
            if (B == null) return;
            // dead cells: free and outside the battery
            for (int y = 0; y < _rows; y++)
                for (int x = 0; x < _cols; x++)
                {
                    int i = y * _cols + x;
                    if (i >= B.Grid.Length || B.Grid[i] != -1) continue;
                    var cr = Shrink(CellRect(x, y, 1, 1), 3);
                    Drawn.FillRoundRect(p, cr, 3, new Color(0, 0, 0, 0.22f));
                    BenchArt.Hatch(p, cr, BenchArt.A(Theme.Warn, 0.28f), Mathf.Max(5, _cell / 6), 1.2f);
                }
        }

        private void DrawKeypad(Painter2D p)
        {
            var k = _keypad;
            Drawn.FillRoundRect(p, k, 6, Theme.Hex(0x15191F));
            Drawn.StrokeRoundRect(p, k, 6, BenchArt.A(Theme.Text, 0.12f), 1);
            int input = Mathf.Clamp(D.Input, 0, 2);
            if (Schematic)
            {
                // a band, not to scale: two break marks (≈) at its ends
                var c = BenchArt.A(Theme.TextDim, 0.7f);
                for (int end = 0; end < 2; end++)
                {
                    if (Sideways)
                    {
                        float y = end == 0 ? k.yMin + 6 : k.yMax - 10;
                        for (int i = 0; i < 2; i++) Wave(p, new Vector2(k.xMin + 5, y + i * 4), new Vector2(k.xMax - 5, y + i * 4), c);
                    }
                    else
                    {
                        float x = end == 0 ? k.xMin + 6 : k.xMax - 10;
                        for (int i = 0; i < 2; i++) Wave(p, new Vector2(x + i * 4, k.yMin + 5), new Vector2(x + i * 4, k.yMax - 5), c);
                    }
                }
                return;
            }
            float labelH = 16;
            var area = new Rect(k.x + 6, k.y + 6, k.width - 12, k.height - 12 - labelH);
            if (area.height < 6) return;
            var keyC = Theme.Hex(0x2B323E);
            if (input == 2)
            {
                // slider rail
                Drawn.FillRoundRect(p, new Rect(area.x + area.width * 0.1f, area.center.y - 2, area.width * 0.8f, 4), 2, keyC);
                Drawn.FillRoundRect(p, new Rect(area.x + area.width * 0.1f, area.center.y - 7, 22, 14), 4, Theme.Hex(0x3A4350));
                return;
            }
            int colsK = 3, rowsK = input == 0 ? 5 : 4;
            float kw = area.width / colsK, kh = area.height / rowsK;
            for (int y = 0; y < rowsK; y++)
                for (int x = 0; x < colsK; x++)
                    Drawn.FillRoundRect(p, new Rect(area.x + x * kw + 2, area.y + y * kh + 1.5f, kw - 4, kh - 3), Mathf.Min(4, kh / 3), keyC);
        }

        private static void Wave(Painter2D p, Vector2 a, Vector2 b, Color c)
        {
            var d = b - a;
            var n = new Vector2(-d.y, d.x).normalized * 2f;
            p.strokeColor = c; p.lineWidth = 1.2f;
            p.BeginPath(); p.MoveTo(a); p.BezierCurveTo(a + d * 0.33f + n, a + d * 0.66f - n, b); p.Stroke();
        }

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
                var kind = (PartKind)pl.Kind;
                bool lifted = _drag == DragKind.MovePart && i == _dragIndex;
                var pr = Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), Mathf.Max(3, _cell * 0.09f));
                BenchArt.PartPackage(p, pr, kind, lifted ? 0.3f : 1f);
                bool labelled = pl.W * pl.H >= 2 && pr.width >= 40;
                float gs = Mathf.Min(pr.width, pr.height) * (labelled ? 0.5f : 0.62f);
                var gr = new Rect(pr.center.x - gs / 2, pr.center.y - gs / 2 - (labelled ? 6 : 0), gs, gs);
                BenchArt.Glyph(p, kind, gr, BenchArt.A(BenchArt.PartAccent(kind), lifted ? 0.3f : 0.95f));
                if (bad.Contains(i))
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(_time * 5);
                    Drawn.StrokeRoundRect(p, Shrink(pr, -3), 7, BenchArt.A(Theme.Red, pulse), 2.5f);
                }
                if (i == Selection && !lifted) Drawn.StrokeRoundRect(p, Shrink(pr, -4), 8, Theme.Amber, Schematic ? 3 : 2);
                if (i == _flash)
                {
                    float k = Mathf.Clamp01((_flashUntil - _time) / 1.2f);
                    Drawn.StrokeRoundRect(p, Shrink(pr, -4 - 8 * (1 - k)), 10, BenchArt.A(Theme.Amber, k), 2);
                }
            }
        }

        private void DrawHotSpots(Painter2D p)
        {
            if (B == null || B.HotSpots == 0) return;
            float strength = 0.75f + 0.25f * Mathf.Sin(_time * 3.2f);
            for (int pi = 0; pi < D.Parts.Count; pi++)
            {
                var pl = D.Parts[pi];
                if (pl.Kind != (int)PartKind.Soc) continue;
                for (int y = pl.Y; y < pl.Y + pl.H; y++)
                    for (int x = pl.X; x < pl.X + pl.W; x++)
                    {
                        if (x < 0 || y < 0 || x >= _cols || y >= _rows) continue;
                        HotEdge(p, x, y, x + 1, y, strength);
                        HotEdge(p, x, y, x - 1, y, strength);
                        HotEdge(p, x, y, x, y + 1, strength);
                        HotEdge(p, x, y, x, y - 1, strength);
                    }
            }
        }

        private void HotEdge(Painter2D p, int x, int y, int nx, int ny, float strength)
        {
            if (nx < 0 || ny < 0 || nx >= _cols || ny >= _rows || ny * _cols + nx >= B.Grid.Length) return;
            int g = B.Grid[ny * _cols + nx];
            bool hot = g == -2 || (g >= 0 && g < D.Parts.Count && D.Parts[g].Kind == (int)PartKind.Radio);
            if (!hot) return;
            // the shared edge of the two cells, in screen space (works on its side too)
            var a = CellRect(x, y, 1, 1);
            var b = CellRect(nx, ny, 1, 1);
            Vector2 e0, e1;
            if (Mathf.Abs(a.center.x - b.center.x) > 0.5f)
            {
                float ex = (a.center.x + b.center.x) / 2;
                e0 = new Vector2(ex, a.yMin + 3); e1 = new Vector2(ex, a.yMax - 3);
            }
            else
            {
                float ey = (a.center.y + b.center.y) / 2;
                e0 = new Vector2(a.xMin + 3, ey); e1 = new Vector2(a.xMax - 3, ey);
            }
            BenchArt.Glow(p, e0, e1, Theme.Red, strength);
        }

        private void DrawDisplayOutline(Painter2D p)
        {
            var dr = DisplayRect();
            bool fits = B == null || D.Diagonal <= B.MaxFitDiagonal + 1e-9;
            BenchArt.DashedRect(p, dr, BenchArt.A(fits ? Theme.Teal : Theme.Red, 0.5f), 1.2f, 5, 4);
        }

        private void DrawMissing(Painter2D p)
        {
            if (D == null || ReadOnly || B == null || ArmedKind >= 0) return;
            float pulse = 0.4f + 0.6f * (0.5f + 0.5f * Mathf.Sin(_time * 4));
            bool soc = false, radio = false;
            foreach (var pl in D.Parts) { if (pl.Kind == (int)PartKind.Soc) soc = true; if (pl.Kind == (int)PartKind.Radio) radio = true; }
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            if (!radio) PulseGap(p, grid, PartKind.Radio, pulse);
            if (!soc) PulseGap(p, grid, PartKind.Soc, pulse);
            if (B.BatW == 0)
            {
                int best = 0; Rect br = default;
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                    {
                        if (grid[y * _cols + x] != -1) continue;
                        int rx, ry, rw, rh;
                        Bench.LargestRect(grid, _cols, _rows, x, y, out rx, out ry, out rw, out rh);
                        if (rw * rh > best) { best = rw * rh; br = CellRect(rx, ry, rw, rh); }
                    }
                if (best > 0) BenchArt.DashedRect(p, Shrink(br, 3), BenchArt.A(Theme.Blue, pulse), 2, 8, 5);
            }
        }

        private void PulseGap(Painter2D p, int[] grid, PartKind k, float pulse)
        {
            int w, h;
            Bench.Footprint(k, MiniPicks, out w, out h);
            for (int y = 0; y + h <= _rows; y++)
                for (int x = 0; x + w <= _cols; x++)
                {
                    string why;
                    if (!BenchModel.Fits(grid, _cols, _rows, x, y, w, h, out why)) continue;
                    if (BenchModel.EdgeProblem(k, _cols, _rows, x, y, w, h) != null) continue;
                    BenchArt.DashedRect(p, Shrink(CellRect(x, y, w, h), 3), BenchArt.A(BenchArt.PartAccent(k), pulse), 2, 8, 5);
                    return;
                }
        }

        /// <summary>Armed part or battery tool: the cells a tap would fill pulse.</summary>
        private void DrawArmed(Painter2D p)
        {
            if (_drag != DragKind.None) return;
            float pulse = 0.10f + 0.10f * (0.5f + 0.5f * Mathf.Sin(_time * 5));
            if (ArmedKind >= 0 && _armCells != null)
            {
                // lime = legal, as on the drag ghost; the outline keeps it readable over the blue battery
                var c = Theme.Lime;
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                    {
                        if (y * _cols + x >= _armCells.Length || !_armCells[y * _cols + x]) continue;
                        var ar = Shrink(CellRect(x, y, 1, 1), 3);
                        Drawn.FillRoundRect(p, ar, 4, BenchArt.A(c, pulse));
                        Drawn.StrokeRoundRect(p, ar, 4, BenchArt.A(c, 0.45f + 2 * pulse), 1.5f);
                    }
            }
            else if (BatteryTool && Schematic)
            {
                var grid = BenchModel.PartGrid(D, _cols, _rows);
                for (int y = 0; y < _rows; y++)
                    for (int x = 0; x < _cols; x++)
                        if (grid[y * _cols + x] == -1) Drawn.FillRoundRect(p, Shrink(CellRect(x, y, 1, 1), 3), 4, BenchArt.A(Theme.Blue, pulse + 0.06f));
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
                    var br = CellRect(_previewB.BatX, _previewB.BatY, _previewB.BatW, _previewB.BatH);
                    Drawn.FillRoundRect(p, Shrink(br, 2), 7, BenchArt.A(Theme.Blue, 0.18f));
                    BenchArt.DashedRect(p, Shrink(br, 2), Theme.Blue, 2, 8, 5);
                }
                var ac = CellRect(_gx, _gy, 1, 1);
                Drawn.StrokeRoundRect(p, Shrink(ac, 3), 5, _ghostFits ? Theme.Lime : Theme.Red, 2);
                return;
            }
            // the battery it would leave behind
            if (_previewB != null && _previewB.BatW > 0 && _ghostFits)
                BenchArt.DashedRect(p, Shrink(CellRect(_previewB.BatX, _previewB.BatY, _previewB.BatW, _previewB.BatH), 2), BenchArt.A(Theme.Blue, 0.85f), 1.5f, 6, 4);
            var gr = Shrink(CellRect(_gx, _gy, _dw, _dh), 3);
            var c = _ghostLegal ? Theme.Lime : Theme.Red;
            // target cells outlined lime (legal) or red (not)
            for (int y = _gy; y < _gy + _dh; y++)
                for (int x = _gx; x < _gx + _dw; x++)
                    if (x >= 0 && y >= 0 && x < _cols && y < _rows) Drawn.StrokeRoundRect(p, Shrink(CellRect(x, y, 1, 1), 2), 4, BenchArt.A(c, 0.55f), 1.2f);
            BenchArt.PartPackage(p, gr, _dragKind, 0.75f);
            Drawn.FillRoundRect(p, gr, 6, BenchArt.A(c, 0.16f));
            Drawn.StrokeRoundRect(p, Shrink(gr, -2), 7, c, 2);
            float gs = Mathf.Min(gr.width, gr.height) * 0.5f;
            BenchArt.Glyph(p, _dragKind, new Rect(gr.center.x - gs / 2, gr.center.y - gs / 2, gs, gs), BenchArt.A(BenchArt.PartAccent(_dragKind), 0.9f));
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
                var r = Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), -4);
                if (!r.Contains(local)) continue;
                float d = (r.center - local).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        private bool BatteryAtCell(int x, int y)
        {
            return B != null && B.BatW > 0 && x >= B.BatX && x < B.BatX + B.BatW && y >= B.BatY && y < B.BatY + B.BatH;
        }

        /// <summary>Every placed part's hit rect in panel units (world), for the layout runner's R7 check.</summary>
        public List<Rect> PartHitRects()
        {
            var list = new List<Rect>();
            if (D == null || _cell <= 0) return list;
            foreach (var pl in D.Parts)
            {
                var r = Shrink(CellRect(pl.X, pl.Y, pl.W, pl.H), -4);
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
            Bench.Footprint(k, MiniPicks, out w, out h);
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
            if (CellAt(local, out cx, out cy)) { if (cx != _hx || cy != _hy) { _hx = cx; _hy = cy; UpdateCaption(); Redraw(); } }
            else if (_hx >= 0) { _hx = _hy = -1; UpdateCaption(); Redraw(); }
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
            // a ghost shows while the footprint still touches the grid
            bool near = overBoard && tx + _dw > 0 && ty + _dh > 0 && tx < _cols && ty < _rows;
            _ghostOn = near;
            Float?.Invoke(world, _drag == DragKind.Battery ? "Battery" : _drag == DragKind.MovePart ? "Remove " + Defs.Part(_dragKind).Name : Defs.Part(_dragKind).Name, true, !overBoard);
            if (!near) { _gx = _gy = int.MinValue; _previewB = null; UpdateCaption(); Redraw(); return; }
            if (tx == _gx && ty == _gy) return;
            _gx = tx; _gy = ty;
            ComputeGhost();
            Sfx.Tick(1.4f);
            UpdateCaption();
            Relayout();
            Redraw();
        }

        private void ComputeGhost()
        {
            var grid = BenchModel.PartGrid(D, _cols, _rows, _drag == DragKind.MovePart ? _dragIndex : -1);
            if (_drag == DragKind.Battery)
            {
                _ghostFits = _gx >= 0 && _gy >= 0 && _gx < _cols && _gy < _rows && grid[_gy * _cols + _gx] == -1;
                _ghostLegal = _ghostFits;
                _ghostWhy = _ghostFits ? null : "Drop the battery on a free cell";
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
            string edge = _ghostFits ? BenchModel.EdgeProblem(_dragKind, _cols, _rows, _gx, _gy, _dw, _dh) : null;
            _ghostLegal = _ghostFits && edge == null;
            if (edge != null) _ghostWhy = edge;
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
                if (kind == DragKind.NewPart) Arm((int)pk);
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
                if (_ghostOn) { Sfx.Error(); Tween.Shake(this, 6, 0.25f); }
                EndDrag();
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
            _armCells = new bool[_cols * _rows];
            var k = (PartKind)ArmedKind;
            int w, h;
            Bench.Footprint(k, MiniPicks, out w, out h);
            var grid = BenchModel.PartGrid(D, _cols, _rows);
            for (int o = 0; o < (w == h ? 1 : 2); o++)
            {
                int fw = o == 0 ? w : h, fh = o == 0 ? h : w;
                for (int y = 0; y + fh <= _rows; y++)
                    for (int x = 0; x + fw <= _cols; x++)
                    {
                        string why;
                        if (!BenchModel.Fits(grid, _cols, _rows, x, y, fw, fh, out why)) continue;
                        if (BenchModel.EdgeProblem(k, _cols, _rows, x, y, fw, fh) != null) continue;
                        for (int yy = y; yy < y + fh; yy++) for (int xx = x; xx < x + fw; xx++) _armCells[yy * _cols + xx] = true;
                    }
            }
        }

        /// <summary>Places the armed part at the legal spot nearest the tapped cell (one that covers it first).</summary>
        private void PlaceArmedNear(int cx, int cy)
        {
            var k = (PartKind)ArmedKind;
            int w, h;
            Bench.Footprint(k, MiniPicks, out w, out h);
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
                        if (BenchModel.EdgeProblem(k, _cols, _rows, x, y, fw, fh) != null) continue;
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
                Message("No legal spot for the " + Defs.Part(k).Name + ". Make room or a bigger body.", Theme.Red);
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
            if (bx < 0) { Sfx.Error(); Message("No free cell for the battery. Take a part off or grow the body.", Theme.Red); return; }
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
            if (pl.W == pl.H) { Sfx.Tick(0.8f); Message("A square part looks the same turned.", Theme.TextDim); return; }
            int nw = pl.H, nh = pl.W;
            int nx = Mathf.Clamp(pl.X, 0, Mathf.Max(0, _cols - nw)), ny = Mathf.Clamp(pl.Y, 0, Mathf.Max(0, _rows - nh));
            var grid = BenchModel.PartGrid(D, _cols, _rows, idx);
            string why;
            if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why))
            {
                // try the other anchor: keep the bottom-right corner
                nx = Mathf.Clamp(pl.X + pl.W - nw, 0, Mathf.Max(0, _cols - nw)); ny = Mathf.Clamp(pl.Y + pl.H - nh, 0, Mathf.Max(0, _rows - nh));
                if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why)) { Sfx.Error(); Message("No room to turn the " + Defs.Part((PartKind)pl.Kind).Name + " here", Theme.Red); return; }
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

        // ---------------------------------------------------------------- caption (Wide) / rule strip (Compact, Regular)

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
            if (on) _noteBox.BringToFront();   // part labels are added as parts come
            _noteBox.style.right = ZoomMode ? 78 : 6;   // left of the minimap
            _noteBox.style.bottom = Schematic ? 6 : 30;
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
            bool important;
            string text = CaptionText(out var color, out important);
            _caption.text = text ?? "";
            _caption.style.color = color;
            if (!Schematic)
            {
                // Wide: the caption line under the board, as before
                _caption.style.top = StyleKeyword.Auto; _caption.style.bottom = 2;
                _caption.style.backgroundColor = new Color(0, 0, 0, 0);
                _caption.style.display = DisplayStyle.Flex;
                _caption.style.height = StyleKeyword.Auto;
                return;
            }
            // schematic: a one-line strip over the board's label line, only while it has something to say
            bool show = important && !string.IsNullOrEmpty(text);
            _caption.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            _caption.style.top = Mathf.Max(0, _content.y);
            _caption.style.bottom = StyleKeyword.Auto;
            _caption.style.height = SLabel - 1;   // never over the body's top edge
            _caption.style.left = 4; _caption.style.right = 4;   // the zoom buttons start under it
            _caption.style.backgroundColor = new Color(0.08f, 0.094f, 0.114f, 0.94f);
            Kit.Radius(_caption, 6);
            _wDim.style.visibility = show ? Visibility.Hidden : Visibility.Visible;
            _hDim.style.visibility = show || ZoomMode ? Visibility.Hidden : Visibility.Visible;   // zoomed, it would sit under [+]
        }

        private string CaptionText(out Color color, out bool important)
        {
            color = Theme.TextDim;
            important = true;
            if (_drag != DragKind.None && _ghostOn)
            {
                if (!_ghostFits || !_ghostLegal)
                {
                    color = Theme.Red;
                    // on its side the device's top and bottom are the view's left and right ends
                    return Sideways ? (_ghostWhy ?? "").Replace("the top or bottom edge", "the left or right end here") : _ghostWhy ?? "";
                }
                if (_previewB != null && B != null)
                {
                    int dc = _previewB.BatteryCells - B.BatteryCells;
                    color = dc < 0 ? Theme.Warn : dc > 0 ? Theme.Lime : Theme.TextDim;
                    return "Battery " + B.BatteryCells + " to " + _previewB.BatteryCells + " cells   ·   stamina " + B.Hours.ToString("0.0") + " to " + _previewB.Hours.ToString("0.0") + " h";
                }
                return "Drop to place";
            }
            if (_drag == DragKind.MovePart && _moved && !_ghostOn) { color = Theme.Warn; return "Let go off the board to take the " + Defs.Part(_dragKind).Name + " off"; }
            if (_peeking) { color = Theme.Amber; return _peekTapped ? "Before: hold to keep looking" : "Before: as you opened it"; }
            if (_msg != null) { color = _msgColor; return _msg; }
            if (ReadOnly)
            {
                color = Theme.TextDim;
                return "Frozen: duplicate this design to edit it";
            }
            bool touch = Layout.Touch;
            if (BatteryTool) { color = Theme.Blue; return touch ? "Tap a free cell: the battery fills the space around it" : "Battery tool: click a free cell. The battery fills the largest free rectangle around it."; }
            if (ArmedKind >= 0)
            {
                color = Theme.Amber;
                if (_armCells != null && Array.IndexOf(_armCells, true) < 0)
                {
                    color = Theme.Red;
                    return "No legal spot for the " + Defs.Part((PartKind)ArmedKind).Name + ": make room or grow the body";
                }
                if (touch) return "Tap a glowing cell for the " + Defs.Part((PartKind)ArmedKind).Name;
                return "Click the board to place the " + Defs.Part((PartKind)ArmedKind).Name + ". " + BenchModel.PartRule[ArmedKind] + ".";
            }
            important = false;
            if (_hx >= 0)
            {
                int idx = PartAtCell(_hx, _hy);
                if (idx >= 0)
                {
                    var pl = D.Parts[idx];
                    return Defs.Part((PartKind)pl.Kind).Name + "   ·   drag to move   ·   right-click or R to turn   ·   Del to remove";
                }
                if (BatteryAtCell(_hx, _hy)) return "Battery " + B.BatW + " × " + B.BatH + " cells   ·   drag to re-anchor it";
                if (B != null && _hy * _cols + _hx < B.Grid.Length && B.Grid[_hy * _cols + _hx] == -1) return "Dead cell: free, but outside the battery rectangle";
            }
            return _cols + " × " + _rows + " cells of 8 mm   ·   drag parts in from the bin, or click one to arm it";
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
        /// rising tick, lost cells dim together with one low note, and the traces glow when no cell is dead any more. Under
        /// 400 ms in all; nothing plays when the cell count is the same. Reduce motion: only the figure and one tick.
        /// </summary>
        public void Flood(BenchResult from)
        {
            EndFlood();
            if (from == null || B == null || _peeking || from.BatteryCells == B.BatteryCells) return;
            bool gain = B.BatteryCells > from.BatteryCells;
            var f = new FloodRun { Gain = gain, Clean = B.DeadCells == 0 && from.DeadCells > 0, Start = _time };
            var has = gain ? B : from;
            var other = gain ? from : B;
            for (int y = has.BatY; y < has.BatY + has.BatH; y++)
                for (int x = has.BatX; x < has.BatX + has.BatW; x++)
                {
                    if (x < 0 || y < 0 || x >= _cols || y >= _rows) continue;
                    if (other.BatW > 0 && x >= other.BatX && x < other.BatX + other.BatW && y >= other.BatY && y < other.BatY + other.BatH) continue;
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
            f.Text = Signed(cells, "0") + (Math.Abs(cells) == 1 ? " cell, " : " cells, ") + Signed(hours, "0.0") + " h";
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
            var at = _batteryAt.width > 0 ? _batteryAt : B.BatW > 0 ? CellRect(B.BatX, B.BatY, B.BatW, B.BatH) : _grid;
            const float w = 112, h = 20;
            var r = contentRect;
            float right = r.xMax - (ZoomMode ? 74 : 4);   // zoomed, the buttons and the minimap hold the right edge
            float x = Mathf.Clamp(at.center.x, r.xMin + w / 2 + 4, Mathf.Max(r.xMin + w / 2 + 4, right - w / 2));
            // above the Wh label in the middle, or the nearest row that is clear of the other labels too
            float y = 0;
            foreach (float dy in new[] { -21f, 21f, -42f, 42f })
            {
                y = Mathf.Clamp(at.center.y + dy, r.yMin + h / 2 + 2, Mathf.Max(r.yMin + h / 2 + 2, r.yMax - h / 2 - 2));
                var at2 = new Rect(x - w / 2, y - h / 2, w, h);
                if (!_labelsAt.Exists(l => l.Overlaps(at2))) break;
            }
            Place(_floodLabel, new Vector2(x, y), f.Text, w);
            _floodLabel.style.height = h;
            _floodLabel.style.top = y - h / 2;
            _floodLabel.style.color = f.Gain ? Theme.Lime : Theme.Warn;
            _floodLabel.style.display = DisplayStyle.Flex;
            _floodLabelUntil = _time + 1.6f;
        }

        private float TraceGlow()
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
                FillRoundRect(p, r, 6, new Color(0.06f, 0.07f, 0.09f, 0.88f));
                StrokeRoundRect(p, r, 6, Theme.Hairline, 1);
                float s = Mathf.Min((r.width - 8) / c.width, (r.height - 8) / c.height);
                var o = new Vector2(r.center.x - c.width * s / 2, r.center.y - c.height * s / 2);
                Rect M(Rect x) { return new Rect(o.x + (x.x - c.x) * s, o.y + (x.y - c.y) * s, x.width * s, x.height * s); }
                FillRoundRect(p, M(_b._body), 2, BenchArt.A(BenchArt.Substrate, 0.9f));
                if (_b.D != null)
                    foreach (var pl in _b.D.Parts) FillRoundRect(p, M(_b.CellRect(pl.X, pl.Y, pl.W, pl.H)), 1, BenchArt.A(BenchArt.PartAccent((PartKind)pl.Kind), 0.9f));
                var v = M(view);
                v = Rect.MinMaxRect(Mathf.Max(v.xMin, r.xMin + 2), Mathf.Max(v.yMin, r.yMin + 2), Mathf.Min(v.xMax, r.xMax - 2), Mathf.Min(v.yMax, r.yMax - 2));
                StrokeRoundRect(p, v, 2, Theme.Amber, 1.5f);
            }
        }
    }
}
