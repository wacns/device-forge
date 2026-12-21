using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Board (§5.2, §5.5): a top-down Painter2D view of the device's insides at true proportions.
    /// Board-green substrate with copper traces, 8 mm cells, dimension lines, the keypad zone, the
    /// battery rectangle, hatched dead cells, hot-spot glows and red outlines on illegal parts.
    /// Parts are dragged in from the bin or moved on the board; a ghost shows where they will land.
    /// The board edits the Design in place and raises Edited; the owner re-evaluates and calls SetResult.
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

        /// <summary>Raised after any change to the design: "place", "move", "rotate", "remove", "battery".</summary>
        public event Action<string> Edited;
        /// <summary>Raised when the selection or a tool changes (no re-evaluation needed).</summary>
        public event Action SelectionChanged;
        /// <summary>Floating drag chip outside the board: world position, text, legal, visible.</summary>
        public Action<Vector2, string, bool, bool> Float;

        // layout (local px)
        private Rect _body, _grid, _keypad;
        private float _px, _cell;
        private int _cols, _rows;

        // hover
        private int _hx = -1, _hy = -1;
        private Vector2 _pointer;

        // drag
        private enum DragKind { None, NewPart, MovePart, Battery }
        private DragKind _drag;
        private int _dragIndex = -1;
        private PartKind _dragKind;
        private int _dw, _dh;
        private Vector2 _grab;              // grab offset in cells from the footprint's top-left
        private int _gx = int.MinValue, _gy = int.MinValue;
        private bool _ghostOn, _ghostFits, _ghostLegal, _moved;
        private string _ghostWhy;
        private int _pointerId = -1;
        private Vector2 _downLocal;
        private BenchResult _previewB;

        // animation
        private float _time;
        private int _flash = -1;
        private float _flashUntil;

        // labels
        private readonly Label _wDim, _hDim, _keypadLabel, _batteryLabel, _displayLabel, _caption, _cellsLabel;
        private readonly List<Label> _partLabels = new List<Label>();
        private readonly List<Vector4> _traces = new List<Vector4>();
        private readonly List<Vector2> _vias = new List<Vector2>();
        private int _traceCols = -1, _traceRows = -1;

        public BenchBoard()
        {
            focusable = false;
            style.flexGrow = 1;
            _wDim = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _hDim = MakeLabel(Theme.FsTiny, Theme.TextDim);
            _keypadLabel = MakeLabel(11, Theme.TextFaint);
            _batteryLabel = MakeLabel(Theme.FsTiny, Theme.Hex(0xCFE2FF));
            _displayLabel = MakeLabel(11, BenchArt.A(Theme.Teal, 0.8f));
            _cellsLabel = MakeLabel(11, Theme.TextFaint);
            _caption = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _caption.pickingMode = PickingMode.Ignore;
            _caption.style.position = Position.Absolute;
            _caption.style.left = 0; _caption.style.right = 0; _caption.style.bottom = 2;
            _caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            _caption.style.whiteSpace = WhiteSpace.NoWrap;
            Add(_caption);

            RegisterCallback<GeometryChangedEvent>(_ => Relayout());
            RegisterCallback<PointerDownEvent>(OnDown);
            RegisterCallback<PointerMoveEvent>(OnMove);
            RegisterCallback<PointerUpEvent>(OnUp);
            RegisterCallback<PointerLeaveEvent>(_ => { if (_drag == DragKind.None) { _hx = _hy = -1; UpdateCaption(); Redraw(); } });
            RegisterCallback<PointerCaptureOutEvent>(_ => { if (_drag != DragKind.None) CancelDrag(); });
        }

        private Label MakeLabel(int size, Color c)
        {
            var l = Kit.Display("", size, c);
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            Add(l);
            return l;
        }

        // ---------------------------------------------------------------- state from the owner

        public void SetResult(Design d, BenchResult b, bool readOnly)
        {
            bool newDesign = D != d;
            D = d; B = b; ReadOnly = readOnly;
            if (newDesign) { Selection = -1; BatteryTool = false; if (_drag != DragKind.None) CancelDrag(); }
            if (Selection >= (D != null ? D.Parts.Count : 0)) Selection = -1;
            Relayout();
            Redraw();
        }

        /// <summary>Briefly pulses a part (an issue row was clicked).</summary>
        public void FlashPart(int index)
        {
            _flash = index;
            _flashUntil = _time + 1.2f;
            Selection = index;
            Redraw();
        }

        /// <summary>Per-frame: animates pulses and glows. Returns nothing; redraws only when needed.</summary>
        public void Tick(float dt)
        {
            _time += dt;
            bool animate = _flash >= 0 || BatteryTool || _drag != DragKind.None || (B != null && (B.HotSpots > 0 || MissingRequired()));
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

        // ---------------------------------------------------------------- layout

        private void Relayout()
        {
            var r = contentRect;
            if (D == null || r.width < 10 || r.height < 10) return;
            _cols = Bench.Cols(D); _rows = Bench.Rows(D);
            float padL = 34, padR = 78, padT = 46, padB = 34;
            _px = Mathf.Min((r.width - padL - padR) / (float)D.W, (r.height - padT - padB) / (float)D.H);
            _px = Mathf.Max(0.5f, _px);
            float bw = (float)D.W * _px, bh = (float)D.H * _px;
            float bx = r.x + padL + (r.width - padL - padR - bw) / 2;
            float by = r.y + padT + (r.height - padT - padB - bh) / 2;
            _body = new Rect(bx, by, bw, bh);
            _cell = (float)Defs.CellMm * _px;
            float gw = _cols * _cell, gh = _rows * _cell;
            _grid = new Rect(bx + (bw - gw) / 2, by + 5 * _px, gw, gh);
            double zone = Defs.InputZoneMm[Mathf.Clamp(D.Input, 0, 2)];
            _keypad = new Rect(bx + 3 * _px, by + bh - (float)(5 + zone) * _px, bw - 6 * _px, (float)zone * _px);

            if (_traceCols != _cols || _traceRows != _rows) BuildTraces();

            // dimension labels
            Place(_wDim, new Vector2(_body.center.x, _body.yMin - 26), D.W.ToString("0") + " mm", 120);
            Place(_hDim, new Vector2(_body.xMax + 46, _body.center.y), D.H.ToString("0") + " mm", 80);
            Place(_keypadLabel, new Vector2(_keypad.center.x, _keypad.yMax - 9), Defs.InputNames[Mathf.Clamp(D.Input, 0, 2)].ToUpperInvariant() + "  ·  " + zone.ToString("0") + " MM", _keypad.width);
            Place(_cellsLabel, new Vector2(_body.xMax + 46, _body.center.y + 22), _cols + " × " + _rows, 80);

            // display outline on the front face
            var dr = DisplayRect();
            Place(_displayLabel, new Vector2(dr.center.x, dr.yMax - 9), D.Diagonal.ToString("0.0") + "\" DISPLAY (FRONT)", Mathf.Max(dr.width, 140));
            _displayLabel.style.display = dr.width > 4 ? DisplayStyle.Flex : DisplayStyle.None;

            // battery label
            if (B != null && B.BatW > 0)
            {
                var br = CellRect(B.BatX, B.BatY, B.BatW, B.BatH);
                Place(_batteryLabel, br.center, B.Wh.ToString("0.0") + " Wh  ·  " + Defs.ChemistryName(D.CellsTier), br.width);
                _batteryLabel.style.display = DisplayStyle.Flex;
            }
            else _batteryLabel.style.display = DisplayStyle.None;

            // part labels
            while (_partLabels.Count < D.Parts.Count) _partLabels.Add(MakeLabel(Theme.FsTiny, Theme.Text));
            for (int i = 0; i < _partLabels.Count; i++)
            {
                var l = _partLabels[i];
                if (i >= D.Parts.Count) { l.style.display = DisplayStyle.None; continue; }
                var p = D.Parts[i];
                var pr = CellRect(p.X, p.Y, p.W, p.H);
                bool big = p.W * p.H >= 2;
                l.style.display = big ? DisplayStyle.Flex : DisplayStyle.None;
                Place(l, new Vector2(pr.center.x, pr.yMax - 13), BenchModel.PartShort[p.Kind], pr.width);
                l.style.opacity = _drag == DragKind.MovePart && i == _dragIndex ? 0.3f : 1f;
            }
            UpdateCaption();
        }

        private static void Place(Label l, Vector2 centre, string text, float width)
        {
            l.text = text;
            l.style.width = width;
            l.style.height = 16;
            l.style.left = centre.x - width / 2;
            l.style.top = centre.y - 8;
        }

        private Rect CellRect(int x, int y, int w, int h)
        {
            return new Rect(_grid.x + x * _cell, _grid.y + y * _cell, w * _cell, h * _cell);
        }

        private Rect DisplayRect()
        {
            double diag = Math.Max(Defs.MinDiagonal, D.Diagonal);
            float sw = (float)Bench.ScreenWidthMm(diag) * _px, sh = (float)Bench.ScreenHeightMm(diag) * _px;
            return new Rect(_body.center.x - sw / 2, _body.y + 7 * _px, sw, sh);
        }

        private bool CellAt(Vector2 local, out int cx, out int cy)
        {
            cx = Mathf.FloorToInt((local.x - _grid.x) / _cell);
            cy = Mathf.FloorToInt((local.y - _grid.y) / _cell);
            return _cell > 0 && cx >= 0 && cy >= 0 && cx < _cols && cy < _rows;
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

        // ---------------------------------------------------------------- drawing

        protected override void Draw(Painter2D p, Rect r)
        {
            if (D == null || _cell <= 0) return;
            DrawBlueprint(p, r);
            DrawDimensions(p);

            // body: shell rim, then the board substrate
            float rad = Mathf.Min(_body.width, _body.height) * 0.14f;
            Drawn.FillRoundRect(p, new Rect(_body.x + 3, _body.y + 6, _body.width, _body.height), rad, new Color(0, 0, 0, 0.35f));
            Drawn.FillRoundRect(p, _body, rad, Theme.Shells[Mathf.Clamp(D.ShellColor, 0, Theme.Shells.Length - 1)] * new Color(0.55f, 0.55f, 0.55f, 1));
            var inner = new Rect(_body.x + 1.5f * _px, _body.y + 1.5f * _px, _body.width - 3 * _px, _body.height - 3 * _px);
            Drawn.FillRoundRect(p, inner, Mathf.Max(2, rad - 1.5f * _px), BenchArt.SubstrateDark);
            Drawn.FillRoundRect(p, new Rect(_grid.x - 0.25f * _cell, _grid.y - 0.25f * _cell, _grid.width + 0.5f * _cell, _grid.height + 0.5f * _cell), 6, BenchArt.Substrate);
            Drawn.StrokeRoundRect(p, _body, rad, BenchArt.A(Theme.Text, 0.25f), 1.2f);

            DrawTraces(p);
            DrawCells(p);
            DrawKeypad(p);
            if (B != null && B.BatW > 0)
            {
                var br = CellRect(B.BatX, B.BatY, B.BatW, B.BatH);
                BenchArt.Battery(p, Shrink(br, 2), B.BatW, B.BatH, _cell);
                if (D.BatteryX >= 0)
                {
                    var ac = CellRect(D.BatteryX, D.BatteryY, 1, 1).center;
                    Drawn.Circle(p, ac, 4, Theme.Hex(0xCFE2FF));
                    p.strokeColor = BenchArt.A(Theme.Blue, 0.9f); p.lineWidth = 1.5f;
                    p.BeginPath(); p.Arc(ac, 8, 0, 360); p.Stroke();
                }
            }
            DrawParts(p);
            DrawHotSpots(p);
            DrawDisplayOutline(p);
            DrawMissing(p);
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

        private static void Arrow(Painter2D p, Vector2 tip, Vector2 dir, Color c)
        {
            var n = new Vector2(-dir.y, dir.x);
            p.fillColor = c;
            p.BeginPath(); p.MoveTo(tip); p.LineTo(tip + dir * 7 + n * 3); p.LineTo(tip + dir * 7 - n * 3); p.ClosePath(); p.Fill();
        }

        private void DrawTraces(Painter2D p)
        {
            var c = BenchArt.A(Theme.Copper, 0.30f);
            p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            foreach (var t in _traces)
                Drawn.Line(p, new Vector2(_grid.x + t.x * _cell, _grid.y + t.y * _cell), new Vector2(_grid.x + t.z * _cell, _grid.y + t.w * _cell), c, Mathf.Max(1.2f, _cell * 0.045f));
            foreach (var v in _vias)
            {
                var pos = new Vector2(_grid.x + v.x * _cell, _grid.y + v.y * _cell);
                Drawn.Circle(p, pos, Mathf.Max(2, _cell * 0.07f), BenchArt.A(Theme.Copper, 0.55f));
                Drawn.Circle(p, pos, Mathf.Max(1, _cell * 0.03f), BenchArt.SubstrateDark);
            }
        }

        private void DrawCells(Painter2D p)
        {
            var line = BenchArt.CellLine;
            for (int x = 0; x <= _cols; x++) Drawn.Line(p, new Vector2(_grid.x + x * _cell, _grid.y), new Vector2(_grid.x + x * _cell, _grid.yMax), line, 1);
            for (int y = 0; y <= _rows; y++) Drawn.Line(p, new Vector2(_grid.x, _grid.y + y * _cell), new Vector2(_grid.xMax, _grid.y + y * _cell), line, 1);
            // corner pads on each cell crossing
            for (int x = 0; x <= _cols; x++)
                for (int y = 0; y <= _rows; y++)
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
                float gs = Mathf.Min(pr.width, pr.height) * (pl.W * pl.H >= 2 ? 0.5f : 0.62f);
                var gr = new Rect(pr.center.x - gs / 2, pr.center.y - gs / 2 - (pl.W * pl.H >= 2 ? 6 : 0), gs, gs);
                BenchArt.Glyph(p, kind, gr, BenchArt.A(BenchArt.PartAccent(kind), lifted ? 0.3f : 0.95f));
                if (bad.Contains(i))
                {
                    float pulse = 0.65f + 0.35f * Mathf.Sin(_time * 5);
                    Drawn.StrokeRoundRect(p, Shrink(pr, -3), 7, BenchArt.A(Theme.Red, pulse), 2.5f);
                }
                if (i == Selection && !lifted) Drawn.StrokeRoundRect(p, Shrink(pr, -4), 8, Theme.Amber, 2);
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
            Vector2 a, b;
            if (nx != x)
            {
                float ex = _grid.x + Mathf.Max(x, nx) * _cell;
                a = new Vector2(ex, _grid.y + y * _cell + 3); b = new Vector2(ex, _grid.y + (y + 1) * _cell - 3);
            }
            else
            {
                float ey = _grid.y + Mathf.Max(y, ny) * _cell;
                a = new Vector2(_grid.x + x * _cell + 3, ey); b = new Vector2(_grid.x + (x + 1) * _cell - 3, ey);
            }
            BenchArt.Glow(p, a, b, Theme.Red, strength);
        }

        private void DrawDisplayOutline(Painter2D p)
        {
            var dr = DisplayRect();
            bool fits = B == null || D.Diagonal <= B.MaxFitDiagonal + 1e-9;
            BenchArt.DashedRect(p, dr, BenchArt.A(fits ? Theme.Teal : Theme.Red, 0.5f), 1.2f, 5, 4);
        }

        private void DrawMissing(Painter2D p)
        {
            if (D == null || ReadOnly || B == null) return;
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

        private bool BatteryAtCell(int x, int y)
        {
            return B != null && B.BatW > 0 && x >= B.BatX && x < B.BatX + B.BatW && y >= B.BatY && y < B.BatY + B.BatH;
        }

        // ---------------------------------------------------------------- pointer

        private void OnDown(PointerDownEvent e)
        {
            if (D == null) return;
            var local = (Vector2)this.WorldToLocal(e.position);
            int cx, cy;
            bool inside = CellAt(local, out cx, out cy);
            if (ReadOnly) return;
            if (e.button == 1)
            {
                if (_drag != DragKind.None) { RotateDrag(); e.StopPropagation(); return; }
                if (inside) { int idx = PartAtCell(cx, cy); if (idx >= 0) { Select(idx); RotatePart(idx); } }
                e.StopPropagation();
                return;
            }
            if (e.button != 0) return;
            if (!inside) { if (Selection >= 0 || BatteryTool) { Selection = -1; BatteryTool = false; SelectionChanged?.Invoke(); Redraw(); } return; }
            if (BatteryTool)
            {
                var grid = BenchModel.PartGrid(D, _cols, _rows);
                if (grid[cy * _cols + cx] == -1)
                {
                    D.BatteryX = cx; D.BatteryY = cy;
                    BatteryTool = false;
                    Sfx.Place();
                    Edited?.Invoke("battery");
                    SelectionChanged?.Invoke();
                }
                else Sfx.Error();
                return;
            }
            int hit = PartAtCell(cx, cy);
            _downLocal = local;
            _moved = false;
            if (hit >= 0)
            {
                Select(hit);
                var pl = D.Parts[hit];
                StartDrag(DragKind.MovePart, e.pointerId, (PartKind)pl.Kind, pl.W, pl.H, hit,
                    new Vector2((local.x - _grid.x) / _cell - pl.X, (local.y - _grid.y) / _cell - pl.Y));
                _gx = pl.X; _gy = pl.Y; _ghostOn = false;
            }
            else if (BatteryAtCell(cx, cy))
            {
                StartDrag(DragKind.Battery, e.pointerId, PartKind.Soc, 1, 1, -1, new Vector2(0.5f, 0.5f));
                _gx = D.BatteryX; _gy = D.BatteryY; _ghostOn = false;
            }
            else if (Selection >= 0) { Selection = -1; SelectionChanged?.Invoke(); Redraw(); }
            e.StopPropagation();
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

        /// <summary>Starts dragging a new part in from the parts bin.</summary>
        public void BeginExternalDrag(PartKind k, int pointerId, Vector2 world)
        {
            if (ReadOnly || D == null) return;
            int w, h;
            Bench.Footprint(k, MiniPicks, out w, out h);
            BatteryTool = false;
            _moved = true;
            StartDrag(DragKind.NewPart, pointerId, k, w, h, -1, new Vector2(w / 2f, h / 2f));
            UpdateDrag(world);
        }

        /// <summary>Starts dragging the battery anchor in from the parts bin.</summary>
        public void BeginBatteryDrag(int pointerId, Vector2 world)
        {
            if (ReadOnly || D == null) return;
            BatteryTool = false;
            _moved = true;
            StartDrag(DragKind.Battery, pointerId, PartKind.Soc, 1, 1, -1, new Vector2(0.5f, 0.5f));
            UpdateDrag(world);
        }

        private void OnMove(PointerMoveEvent e)
        {
            if (D == null) return;
            var local = (Vector2)this.WorldToLocal(e.position);
            _pointer = e.position;
            if (_drag != DragKind.None && this.HasPointerCapture(e.pointerId))
            {
                if (!_moved && (local - _downLocal).sqrMagnitude < 16) return;
                _moved = true;
                UpdateDrag(e.position);
                return;
            }
            int cx, cy;
            if (CellAt(local, out cx, out cy)) { if (cx != _hx || cy != _hy) { _hx = cx; _hy = cy; UpdateCaption(); Redraw(); } }
            else if (_hx >= 0) { _hx = _hy = -1; UpdateCaption(); Redraw(); }
        }

        private void UpdateDrag(Vector2 world)
        {
            _pointer = world;
            var local = (Vector2)this.WorldToLocal(world);
            bool overBoard = contentRect.Contains(local);
            int tx = Mathf.RoundToInt((local.x - _grid.x) / _cell - _grab.x);
            int ty = Mathf.RoundToInt((local.y - _grid.y) / _cell - _grab.y);
            if (_drag == DragKind.Battery)
            {
                tx = Mathf.FloorToInt((local.x - _grid.x) / _cell);
                ty = Mathf.FloorToInt((local.y - _grid.y) / _cell);
            }
            // a ghost shows while the footprint still touches the grid
            bool near = overBoard && tx + _dw > 0 && ty + _dh > 0 && tx < _cols && ty < _rows;
            _ghostOn = near;
            Float?.Invoke(world, _drag == DragKind.Battery ? "Battery" : Defs.Part(_dragKind).Name, true, !overBoard);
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
            if (_drag == DragKind.None || !this.HasPointerCapture(e.pointerId)) return;
            if (e.button != 0) return;
            try { Drop(e.position); }
            finally { if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId); }
        }

        private void Drop(Vector2 world)
        {
            var kind = _drag;
            Float?.Invoke(world, "", true, false);
            if (!_moved) { EndDrag(); Redraw(); return; }
            bool drop = _ghostOn && _ghostFits;
            if (!drop)
            {
                if (_ghostOn) Sfx.Error();
                EndDrag();
                Relayout();
                Redraw();
                return;
            }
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
            Edited?.Invoke(kind == DragKind.Battery ? "battery" : kind == DragKind.NewPart ? "place" : "move");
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
            UpdateDrag(_pointer);
        }

        public void RotatePart(int idx)
        {
            if (ReadOnly || idx < 0 || idx >= D.Parts.Count) return;
            var pl = D.Parts[idx];
            if (pl.W == pl.H) { Sfx.Tick(0.8f); return; }
            int nw = pl.H, nh = pl.W;
            int nx = Mathf.Clamp(pl.X, 0, Mathf.Max(0, _cols - nw)), ny = Mathf.Clamp(pl.Y, 0, Mathf.Max(0, _rows - nh));
            var grid = BenchModel.PartGrid(D, _cols, _rows, idx);
            string why;
            if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why))
            {
                // try the other anchor: keep the bottom-right corner
                nx = Mathf.Clamp(pl.X + pl.W - nw, 0, Mathf.Max(0, _cols - nw)); ny = Mathf.Clamp(pl.Y + pl.H - nh, 0, Mathf.Max(0, _rows - nh));
                if (!BenchModel.Fits(grid, _cols, _rows, nx, ny, nw, nh, out why)) { Sfx.Error(); _caption.text = "No room to turn the " + Defs.Part((PartKind)pl.Kind).Name + " here"; _caption.style.color = Theme.Red; return; }
            }
            pl.X = nx; pl.Y = ny; pl.W = nw; pl.H = nh;
            BenchModel.KeepBattery(D);
            Sfx.Place();
            Edited?.Invoke("rotate");
        }

        /// <summary>Delete: takes the selected part off the board.</summary>
        public void RemoveSelected()
        {
            if (ReadOnly || Selection < 0 || Selection >= D.Parts.Count) return;
            D.Parts.RemoveAt(Selection);
            Selection = -1;
            Sfx.Whoosh();
            Edited?.Invoke("remove");
        }

        public void ToggleBatteryTool()
        {
            if (ReadOnly) return;
            BatteryTool = !BatteryTool;
            if (BatteryTool) Selection = -1;
            SelectionChanged?.Invoke();
            UpdateCaption();
            Redraw();
        }

        // ---------------------------------------------------------------- caption

        private void UpdateCaption()
        {
            if (D == null) return;
            _caption.style.color = Theme.TextDim;
            if (_drag != DragKind.None && _ghostOn)
            {
                if (!_ghostFits || !_ghostLegal) { _caption.text = _ghostWhy ?? ""; _caption.style.color = Theme.Red; return; }
                if (_previewB != null && B != null)
                {
                    int dc = _previewB.BatteryCells - B.BatteryCells;
                    double dh = _previewB.Hours - B.Hours;
                    _caption.text = "Battery " + B.BatteryCells + " to " + _previewB.BatteryCells + " cells   ·   stamina " + B.Hours.ToString("0.0") + " to " + _previewB.Hours.ToString("0.0") + " h";
                    _caption.style.color = dc < 0 ? Theme.Warn : dc > 0 ? Theme.Lime : Theme.TextDim;
                    return;
                }
                _caption.text = "Drop to place";
                return;
            }
            if (ReadOnly) { _caption.text = "Read-only: this design has shipped"; return; }
            if (BatteryTool) { _caption.text = "Battery tool: click a free cell. The battery fills the largest free rectangle around it."; _caption.style.color = Theme.Blue; return; }
            if (_hx >= 0)
            {
                int idx = PartAtCell(_hx, _hy);
                if (idx >= 0)
                {
                    var pl = D.Parts[idx];
                    _caption.text = Defs.Part((PartKind)pl.Kind).Name + "   ·   drag to move   ·   right-click or R to turn   ·   Del to remove";
                    return;
                }
                if (BatteryAtCell(_hx, _hy)) { _caption.text = "Battery " + B.BatW + " × " + B.BatH + " cells   ·   drag to re-anchor it"; return; }
                if (B != null && _hy * _cols + _hx < B.Grid.Length && B.Grid[_hy * _cols + _hx] == -1) { _caption.text = "Dead cell: free, but outside the battery rectangle"; return; }
            }
            _caption.text = _cols + " × " + _rows + " cells of 8 mm   ·   drag parts in from the bin";
        }
    }
}
