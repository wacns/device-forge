using System;
using System.Collections.Generic;
using System.Diagnostics;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;
using Debug = UnityEngine.Debug;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Bench (GAME_DESIGN §5, §13.2; docs/LAYOUT.md §4.2 and §5.3). Every edit re-evaluates the design through
    /// Core.Bench at once and pushes the result to every gauge (timed: see <see cref="LastEditMs"/>).
    /// Session.SelectedDesignId is the design on the bench.
    ///
    /// Three frames, chosen in Build from the instrument area (Layout.UseCompactFrame) and re-checked on every resize:
    /// - Wide: designs column, parts bin + true-scale board + issues, the shell panel, the gauge strip, must-haves/Pip/estimate.
    /// - Regular: bin rows | schematic board (issues strip above, selection toolbar below) | shell panel; gauge strip; bottom row.
    ///   Designs open from ▾ as a sheet.
    /// - Compact (Stage+Panel): a 44 u header (the selection toolbar swaps into it), always-visible gauge chips, the board
    ///   on its side as the hero, and a tabbed panel: Parts, Shell, Specs, Issues, Designs.
    /// Builders live in this file (shared pieces) and in Bench/BenchFrames.cs (the three frames).
    /// Undo, Before and the battery flood: Bench/BenchUndo.cs. Ways in from other screens (Open, OpenSuccessor, TryOnBench): Bench/BenchOpen.cs.
    /// </summary>
    public sealed partial class BenchScreen : Instrument
    {
        public override string Title { get { return "Bench"; } }

        private enum Frame { Wide, Regular, Compact }

        private Game _g;
        private Design _d;
        private BenchSnap _s;
        private bool _locked;
        private bool _previewDirty = true;
        private bool _xray;
        private Frame _frame;
        private bool _dense;
        private bool _rebuildQueued;
        private VisualElement _hookedRoot;
        private Vector2 _builtSize;

        // header
        private TextField _name;
        private VisualElement _chips;
        private Label _toolingLine;
        private Button _btnAuto, _btnUpgrade, _btnDup, _btnPrimary;
        // designs
        private VisualElement _list;
        private Button _btnDelete;
        // board
        private BenchBin _bin;
        private BenchBoard _board;
        private VisualElement _boardHost, _empty;
        private VisualElement _issues;
        private Label _issuesCount;
        // selection toolbar
        private VisualElement _selBar;
        private Label _selName;
        private Button _btnRotate, _btnRemove, _btnInfo, _btnDone;
        // shell panel
        private VisualElement _controls;
        private VisualElement _viewHost;
        private Button _btnXray;
        private Label _specDims, _specMass, _specColour;
        private readonly List<Kit.BenchSwatch> _swatches = new List<Kit.BenchSwatch>();
        private Slider _sW, _sH, _sT, _sDiag, _sClock;
        private Kit.Stepper _stW, _stH, _stT, _stDiag, _stClock, _stPrice;
        private Label _aW, _aH, _aT, _aDiag, _aClock;
        private Kit.BenchSeg _input;
        private readonly Kit.BenchStepper[] _tiers = new Kit.BenchStepper[4];
        private static readonly TrackId[] TierTracks = { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells };
        private static readonly string[] TierLabels = { "SoC", "Radio", "Display", "Cells" };
        private Label _priceBand;
        // bottom
        private BenchGauges _gauges;
        private VisualElement _must;
        private Label _estValue, _estSub, _pipText;
        // drag chip
        private VisualElement _float;
        private Label _floatLabel;

        // ================================================================ timing (a full board edit must update every gauge in under 16 ms)

        /// <summary>C# time of the last full re-evaluation (Core evaluation plus every panel's refresh), in ms. UI Toolkit layout and paint are not included.</summary>
        public static double LastEditMs { get; private set; }
        /// <summary>The slowest re-evaluation since start-up, in ms.</summary>
        public static double MaxEditMs { get; private set; }
        private static readonly Stopwatch Watch = new Stopwatch();
        private static int _logged;
        private static bool? _perfLog;
        private static bool PerfLog
        {
            get
            {
                if (_perfLog == null)
                {
                    bool flag = false;
                    foreach (var a in Environment.GetCommandLineArgs()) if (a == "-benchperf" || a == "-smoke") flag = true;
                    _perfLog = Debug.isDebugBuild || Application.isEditor || flag;
                }
                return _perfLog.Value;
            }
        }

        // ================================================================ build

        public override void Build(VisualElement root)
        {
            // re-entrant: a resize may flip the frame (Regular vs its Compact frame) and rebuild into the same root
            _swatches.Clear();
            StopPeek();
            DropFlood();
            _btnUndo = _btnBefore = null; _histRow = null;
            _float?.RemoveFromHierarchy();
            _board?.CancelDrag();
            _sW = _sH = _sT = _sDiag = _sClock = null;
            _selBar = null; _compactTabs = null; _issuePop = null; _issueStrip = null; _nameBtn = null; _headMid = null;
            _pages = null; _specsScroll = null; _designsPane = null; _designsSheet = null; _issueStripLabel = null; _issueStripIcon = null;
            _estChip = null; _moreBtn = null; _nameBtnLabel = null; _issuesCount = null; _controls = null; _btnXray = null;

            var cs = Shell != null ? Shell.ContentSize : new Vector2(Layout.Safe.width, Layout.Safe.height);
            _frame = FrameFor(cs);
            _builtSize = cs;
            _dense = _frame == Frame.Regular && cs.y < 700;
            root.style.flexDirection = FlexDirection.Column;

            if (_frame == Frame.Compact) BuildCompact(root);
            else if (_frame == Frame.Regular) BuildRegular(root);
            else BuildWide(root);

            _float = Kit.Chip("", Theme.Amber, true);
            _float.style.position = Position.Absolute;
            _float.pickingMode = PickingMode.Ignore;
            _floatLabel = (Label)_float[0];

            if (_hookedRoot != root)
            {
                _hookedRoot = root;
                root.RegisterCallback<GeometryChangedEvent>(_ => CheckFrame());
                root.RegisterCallback<PointerDownEvent>(OnRootDown, TrickleDown.TrickleDown);
            }
        }

        private static Frame FrameFor(Vector2 area)
        {
            if (Layout.Wide) return Frame.Wide;
            return Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
        }

        public override void OnLayout() { CheckFrame(); }

        /// <summary>Rebuilds into the same root when a resize within the size class flips the frame (or the dense gauge strip).</summary>
        private void CheckFrame()
        {
            if (Root == null || Root.panel == null || Shell == null || _rebuildQueued) return;
            var cs = Shell.ContentSize;
            var f = FrameFor(cs);
            bool dense = f == Frame.Regular && cs.y < 700;
            // a frame flip, the dense strip, or (Compact / Regular) a big width change: their column widths come from the area
            bool resized = f != Frame.Wide && Mathf.Abs(cs.x - _builtSize.x) > 80;
            if (f == _frame && dense == _dense && !resized) return;
            _rebuildQueued = true;
            Root.schedule.Execute(() =>
            {
                _rebuildQueued = false;
                if (Root == null || Root.panel == null) return;
                OnHide();
                Root.Clear();
                Build(Root);
                _d = null;
                Refresh();
            });
        }

        // ---------------------------------------------------------------- shared pieces

        private Button HeaderButton(string text, Action a, Func<string> tip, Kit.BtnKind kind = Kit.BtnKind.Normal)
        {
            var b = Kit.Button(text, a, kind, true);
            if (tip != null) Kit.BenchTip(b, tip);
            return b;
        }

        /// <summary>The header buttons and labels every frame refreshes (a frame may leave some unparented).</summary>
        private void MakeHeaderParts()
        {
            _name = new TextField { isDelayed = true, maxLength = 24 };
            _name.AddToClassList("df-field");
            _name.style.marginLeft = _name.style.marginRight = 0;
            _name.RegisterValueChangedCallback(e =>
            {
                if (_d == null || _locked) return;
                string n = (e.newValue ?? "").Trim();
                if (n.Length == 0) { _name.SetValueWithoutNotify(_d.Name); return; }
                _d.Name = n;
                RebuildList();
                if (_nameBtnLabel != null) _nameBtnLabel.text = n;
            });
            if (!Kit.BenchBig) Kit.BenchTip(_name, () => _locked ? "Shipped designs keep their name." : Layout.Touch ? "The model name. Tap to rename." : "The model name. Click to rename.");
            _chips = Kit.Row(8);
            _chips.style.flexShrink = 1;
            _chips.style.overflow = Overflow.Hidden;
            _toolingLine = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _toolingLine.style.whiteSpace = WhiteSpace.NoWrap;
            _toolingLine.style.flexShrink = 1;
            _toolingLine.style.overflow = Overflow.Hidden;
            _toolingLine.style.textOverflow = TextOverflow.Ellipsis;
            _toolingLine.AddToClassList("df-ellipsis");
            Kit.BenchTapTip(_toolingLine, ToolingWhy);
            _toolingLine.style.unityTextAlign = TextAnchor.MiddleLeft;
            _btnAuto = HeaderButton(Layout.Wide ? "Auto-arrange" : "Auto", AutoArrange, () => (Layout.Touch ? "" : "A: ") + "packs the parts along the top edges and fills the rest with battery. Good, not optimal: a careful hand usually wins two to five cells.");
            _btnUpgrade = HeaderButton(Layout.Wide ? "Upgrade to current" : "Upgrade", Upgrade, UpgradeWhy);
            _btnDup = HeaderButton("Duplicate", Duplicate, () => (Layout.Touch ? "" : "Ctrl+D: ") + "copies this design into a new draft. The copy is marked as its successor.");
            _btnPrimary = Kit.Button("Start prototype", Primary, Kit.BtnKind.Primary);
            _btnPrimary.style.flexShrink = 0;
            Kit.BenchTip(_btnPrimary, PrimaryWhy);
        }

        private VisualElement PresetButtons(bool row)
        {
            var presets = row ? Kit.Row(6) : Kit.Col(6);
            presets.style.marginTop = 8;
            presets.style.flexShrink = 0;
            for (int i = 0; i < BenchModel.PresetNames.Length; i++)
            {
                int idx = i;
                var b = Kit.Button(BenchModel.PresetNames[i], () => NewFromPreset(idx), Kit.BtnKind.Normal, true);
                b.style.justifyContent = row ? Justify.Center : Justify.FlexStart;
                b.style.flexDirection = FlexDirection.Row;
                b.style.alignItems = Align.Center;
                if (row) { b.style.flexGrow = 1; b.style.flexBasis = 0; }
                var plus = new Icon(IconKind.Plus, 16, Theme.Amber);
                plus.style.marginRight = 8;
                b.Insert(0, plus);
                if (row)
                {
                    // centred: the button's own text would be drawn under the + glyph, so the words move into a child label
                    b.text = "";
                    var l = new Label(BenchModel.PresetNames[i]);
                    l.pickingMode = PickingMode.Ignore;
                    l.style.marginLeft = l.style.marginRight = l.style.marginTop = l.style.marginBottom = 0;
                    l.style.paddingLeft = l.style.paddingRight = l.style.paddingTop = l.style.paddingBottom = 0;
                    b.Add(l);
                }
                Kit.BenchTip(b, () => BenchModel.PresetBlurbs[idx] + "\nStarts a new draft with your best researched parts.");
                presets.Add(b);
            }
            return presets;
        }

        /// <summary>The board, and the empty state, in a dark host that clips the board.</summary>
        private VisualElement BuildBoardHost(bool caption)
        {
            _boardHost = new VisualElement();
            _boardHost.style.flexGrow = 1;
            _boardHost.style.minWidth = 0;
            _boardHost.style.minHeight = 0;
            _boardHost.style.backgroundColor = Theme.Hex(0x14181D);
            Kit.Radius(_boardHost, 10);
            _boardHost.style.overflow = Overflow.Hidden;
            _board = new BenchBoard();
            _board.Schematic = _frame != Frame.Wide;
            _board.Orient = _frame == Frame.Compact ? 1 : _frame == Frame.Regular ? 2 : 0;
            _board.MiniPicks = new List<int>();
            _board.Eval = d => G.Evaluate(d);
            _board.BeforeEdit += () => _boardPre = _d != null ? _d.Clone() : null;
            _board.Edited += OnBoardEdited;
            _board.SelectionChanged += OnSelectionChanged;
            _board.Float = ShowFloat;
            _boardHost.Add(_board);
            if (caption)
            {
                var boardHead = Kit.Row(8);
                boardHead.pickingMode = PickingMode.Ignore;
                boardHead.style.position = Position.Absolute;
                boardHead.style.left = 12; boardHead.style.top = 10;
                boardHead.Add(Kit.Caps("Board"));
                boardHead.Add(Kit.Text("true scale", 12, Theme.TextFaint));
                _boardHost.Add(boardHead);
                // the free corner over the board: always there, whatever the header has room for
                var hist = BuildHistoryButtons(true);
                hist.style.position = Position.Absolute;
                hist.style.right = 8; hist.style.top = 6;
                _boardHost.Add(hist);
            }

            _empty = Kit.Col(10);
            _empty.style.position = Position.Absolute;
            _empty.style.left = 0; _empty.style.right = 0; _empty.style.top = 0; _empty.style.bottom = 0;
            _empty.style.alignItems = Align.Center; _empty.style.justifyContent = Justify.Center;
            _empty.Add(Kit.Display("No designs on the bench", Theme.FsBig, Theme.TextDim));
            _empty.Add(Kit.Text(_frame == Frame.Wide ? "Start one from a preset on the left." : "Start one from a preset in Designs.", Theme.FsSmall, Theme.TextDim));
            if (_frame != Frame.Wide)
            {
                var b = Kit.Button("New design", () => { if (_compactTabs != null) SelectTab(TabDesigns); else OpenDesignsSheet(); }, Kit.BtnKind.Primary);
                _empty.Add(b);
            }
            _empty.style.display = DisplayStyle.None;
            _boardHost.Add(_empty);
            return _boardHost;
        }

        private void MakeBin(bool rows, int towardBoard)
        {
            _bin = new BenchBin(rows);
            _bin.TowardBoard = towardBoard;
            _bin.BeginDrag = (k, id, pos, touch, moved) => _board.BeginExternalDrag(k, id, pos, touch, moved);
            _bin.Arm = k => _board.Arm((int)k);
            _bin.PlacedTap = k =>
            {
                if (_d == null) return;
                for (int i = 0; i < _d.Parts.Count; i++) if (_d.Parts[i].Kind == (int)k) { _board.FlashPart(i); break; }
            };
            _bin.BatteryTool = () => { _board.ToggleBatteryTool(); RefreshBinOnly(); };
        }

        /// <summary>The selection toolbar: [Rotate] [Remove] [ⓘ] [Done] for the selected part (LAYOUT §5.3).</summary>
        private VisualElement BuildSelBar(bool header)
        {
            var bar = Kit.Row(6);
            bar.style.flexShrink = 1;
            bar.style.minWidth = 0;
            bool iconsOnly = header && (Shell != null ? Shell.ContentSize.x : 800) < 700;
            _selName = Kit.Display("", Theme.FsSmall, Theme.Amber, true);
            _selName.style.flexShrink = 1;
            _selName.style.minWidth = 0;
            _selName.style.whiteSpace = WhiteSpace.NoWrap;
            _selName.style.overflow = Overflow.Hidden;
            _selName.style.textOverflow = TextOverflow.Ellipsis;
            _selName.AddToClassList("df-ellipsis");
            if (_frame == Frame.Regular) _selName.style.flexGrow = 1;
            bar.Add(_selName);
            _btnRotate = Kit.BenchToolButton(Kit.BenchGlyph.Rotate, iconsOnly ? "" : "Rotate", () => _board.RotateSelected());
            Kit.BenchTip(_btnRotate, () => Layout.Touch ? "Turns the part a quarter. While dragging, a tap with a second finger turns it too." : "R or right-click: turns the part a quarter.");
            _btnRemove = Kit.BenchToolButton(Kit.BenchGlyph.Remove, iconsOnly ? "" : "Remove", () => _board.RemoveSelected(), Kit.BtnKind.Danger, true, Theme.Hex(0xFF786C));
            Kit.BenchTip(_btnRemove, () => (Layout.Touch ? "" : "Del: ") + "takes the part off the board. You can also drag it off the board. Undo brings it back.");
            _btnInfo = Kit.BenchToolButton(Kit.BenchGlyph.Info, "", () => Kit.OpenTip(_btnInfo));
            Kit.Tip(_btnInfo, SelectedWhy);
            _btnDone = Kit.BenchToolButton(Kit.BenchGlyph.Done, header || _frame == Frame.Regular ? "" : "Done", () => _board.Deselect());
            Kit.BenchTip(_btnDone, () => "Deselects the part.");
            bar.Add(_btnRotate); bar.Add(_btnRemove); bar.Add(_btnInfo); bar.Add(_btnDone);
            _selBar = bar;
            return bar;
        }

        // ---------------------------------------------------------------- shell panel pieces

        /// <summary>The turntable: one-finger drag orbits; [Front] faces it front (it replaces double-click).</summary>
        private VisualElement BuildTurntable(float size)
        {
            _viewHost = new VisualElement();
            _viewHost.style.width = size; _viewHost.style.height = size;
            _viewHost.style.flexShrink = 0;
            Kit.Radius(_viewHost, 10);
            _viewHost.style.overflow = Overflow.Hidden;
            _viewHost.style.backgroundColor = Theme.Ink;
            var spot = new BenchSpot();
            spot.style.position = Position.Absolute;
            spot.style.left = 0; spot.style.right = 0; spot.style.top = 0; spot.style.bottom = 0;
            _viewHost.Add(spot);
            var app = GameApp.I;
            if (app != null && app.Preview != null && app.Preview.Target != null)
            {
                var view = DevicePreview.View(app.Preview.Target);
                view.style.position = Position.Absolute;
                view.style.left = 0; view.style.right = 0; view.style.top = 0; view.style.bottom = 0;
                view.pickingMode = PickingMode.Ignore;
                _viewHost.Add(view);
            }
            else
            {
                var sketch = new BenchShellSketch(() => _d);
                sketch.style.position = Position.Absolute;
                sketch.style.left = 0; sketch.style.right = 0; sketch.style.top = 0; sketch.style.bottom = 0;
                _viewHost.Add(sketch);
            }
            float lastX = 0;
            Kit.Hit(_viewHost);
            _viewHost.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                lastX = e.position.x;
                _viewHost.CapturePointer(e.pointerId);
                if (e.clickCount == 2 && e.pointerType == UnityEngine.UIElements.PointerType.mouse && GameApp.I != null && GameApp.I.Preview != null) GameApp.I.Preview.FaceFront();
            });
            _viewHost.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_viewHost.HasPointerCapture(e.pointerId)) return;
                var pv = GameApp.I != null ? GameApp.I.Preview : null;
                if (pv != null) pv.AddYaw((e.position.x - lastX) * 0.6f);
                lastX = e.position.x;
            });
            _viewHost.RegisterCallback<PointerUpEvent>(e => { if (_viewHost.HasPointerCapture(e.pointerId)) _viewHost.ReleasePointer(e.pointerId); });
            Kit.BenchTip(_viewHost, () => Layout.Touch ? "Drag to turn it. Front faces it front on; X-ray shows the board inside." : "Drag to turn it. Double-click (or Front) to face it front on. X for x-ray.");
            return _viewHost;
        }

        private Button MakeXrayButton()
        {
            _btnXray = Kit.Button("X-ray", ToggleXray, Kit.BtnKind.Normal, true);
            Kit.BenchTip(_btnXray, () => (Layout.Touch ? "" : "X: ") + "fades the shell to 15% so you can see the board inside.");
            return _btnXray;
        }

        private Button MakeFrontButton()
        {
            var b = Kit.BenchToolButton(Kit.BenchGlyph.Front, "Front", () => { var pv = GameApp.I != null ? GameApp.I.Preview : null; if (pv != null) pv.FaceFront(); });
            Kit.BenchTip(b, () => "Turns the shell to face you.");
            return b;
        }

        private VisualElement BuildSpecBlock(bool front)
        {
            var spec = new VisualElement();
            spec.style.flexGrow = 1;
            spec.style.flexShrink = 1;
            spec.style.minWidth = 0;
            spec.Add(Kit.Caps("Body"));
            _specDims = Kit.Display("", Theme.Fs, Theme.Text, true);
            _specDims.style.marginTop = 2;
            spec.Add(_specDims);
            _specMass = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            spec.Add(_specMass);
            if (front)
            {
                // Compact: side by side under the figures, so the colours start above the fold
                var pair = Kit.Row(6);
                pair.style.marginTop = 10;
                var x = MakeXrayButton();
                var f = Kit.Button("Front", () => { var pv = GameApp.I != null ? GameApp.I.Preview : null; if (pv != null) pv.FaceFront(); }, Kit.BtnKind.Normal, true);
                Kit.BenchTip(f, () => "Turns the shell to face you.");
                foreach (var b in new[] { f, x })
                {
                    b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.minWidth = 0;
                    b.style.paddingLeft = b.style.paddingRight = 4;
                    pair.Add(b);
                }
                spec.Add(pair);
            }
            return spec;
        }

        private VisualElement BuildColours(float swatch)
        {
            var c = new VisualElement();
            var colourHead = Kit.Row(6);
            colourHead.Add(Kit.Caps("Colour"));
            _specColour = Kit.Display("", Theme.FsTiny, Theme.Text);
            colourHead.Add(_specColour);
            c.Add(colourHead);
            var sw = new VisualElement();
            sw.style.flexDirection = FlexDirection.Row;
            sw.style.flexWrap = Wrap.Wrap;
            sw.style.marginTop = 4;
            for (int i = 0; i < Theme.Shells.Length; i++)
            {
                int idx = i;
                var s = new Kit.BenchSwatch(Theme.Shells[i], swatch, () => SetColour(idx));
                Kit.BenchTip(s, () => Theme.ShellNames[idx] + " (cosmetic)");
                _swatches.Add(s);
                sw.Add(s);
            }
            c.Add(sw);
            return c;
        }

        /// <summary>Price, chassis, input, screen and clock, part tiers. Wide keeps coarse sliders beside 32 u steppers.</summary>
        private void BuildControls(VisualElement c)
        {
            bool wide = _frame == Frame.Wide;
            var priceCap = Kit.Caps("Planned price");
            c.Add(priceCap);
            var pr = Kit.Row(8);
            pr.style.marginTop = Kit.BenchBig ? 0 : 6;
            pr.style.flexWrap = Wrap.Wrap;
            _stPrice = new Kit.Stepper(149, 19, 2999, 1, v => "$" + v.ToString("0"), v => Edit("price", () => _d.PlannedPrice = Math.Round(v)), 10, wide ? 72 : -1);
            if (Kit.BenchBig) { Kit.BenchTapTip(priceCap, PriceWhy); priceCap.style.unityTextAlign = TextAnchor.MiddleLeft; priceCap.style.alignSelf = Align.FlexStart; }
            else Kit.BenchTip(_stPrice, PriceWhy);
            pr.Add(_stPrice);
            _priceBand = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _priceBand.style.flexShrink = 1;
            _priceBand.style.minWidth = 0;
            pr.Add(_priceBand);
            c.Add(pr);
            c.Add(Kit.Fixed(-1, 12));
            c.Add(Kit.Caps("Chassis"));
            _stW = ValueRow(c, "Width", out _sW, out _aW, 1, v => v.ToString("0") + " mm", v => Chassis("width", () => _d.W = Math.Round(v)), () => "Width " + _d.W.ToString("0") + " mm. Board columns = floor((W − 6) ÷ 8) = " + Bench.Cols(_d) + ". Wider means more cells and more cooling surface, but more mass and shell cost. Assembly research lowers the minimum by 2 mm a tier.");
            _stH = ValueRow(c, "Height", out _sH, out _aH, 1, v => v.ToString("0") + " mm", v => Chassis("height", () => _d.H = Math.Round(v)), () => "Height " + _d.H.ToString("0") + " mm. Board rows = floor((H − 10 − keypad) ÷ 8) = " + Bench.Rows(_d) + ". Assembly research raises the maximum by 5 mm a tier.");
            _stT = ValueRow(c, "Thick", out _sT, out _aT, 0.5f, v => v.ToString("0.0") + " mm", v => Chassis("thickness", () => _d.T = Math.Round(v * 2) / 2.0), () => "Thickness " + _d.T.ToString("0.0") + " mm. The battery is T − 5 mm deep, and a thicker body cools better, but BUILD drops 4% per mm over the " + Defs.TRef(G.Year).ToString("0") + " mm reference.");
            var inputRow = Kit.Row(10);
            inputRow.style.marginTop = 8;
            var il = Kit.Caps("Input");
            il.style.width = 56;
            il.style.flexShrink = 0;
            inputRow.Add(il);
            _input = new Kit.BenchSeg(wide ? Defs.InputNames : new[] { "Full", "Compact", "Slider" }, i => Chassis("input", () => _d.Input = i));
            _input.style.flexGrow = 1;
            _input.style.flexShrink = 1;
            for (int i = 0; i < Defs.InputNames.Length; i++)
            {
                int idx = i;
                Kit.BenchTip(_input.Item(i), () => Defs.InputNames[idx] + ": a " + Defs.InputZoneMm[idx].ToString("0") + " mm zone at the bottom of the front. " +
                    (Defs.InputAssemblyTier[idx] > G.S.Tiers[(int)TrackId.Assembly] ? "Needs Assembly tier " + Defs.InputAssemblyTier[idx] + " (" + Defs.Tier(TrackId.Assembly, Defs.InputAssemblyTier[idx]).Name + ")." : "A smaller zone leaves more rows for the board."));
            }
            inputRow.Add(_input);
            c.Add(inputRow);

            c.Add(Kit.Fixed(-1, 12));
            c.Add(Kit.Caps("Screen and silicon"));
            _stDiag = ValueRow(c, "Screen", out _sDiag, out _aDiag, 0.1f, v => v.ToString("0.0") + "\"", v => Chassis("screen size", () => _d.Diagonal = Math.Round(v * 10) / 10.0), DiagWhy);
            _stClock = ValueRow(c, "Clock", out _sClock, out _aClock, 5, v => v.ToString("0") + "%", v => Edit("clock", () => _d.Clock = Math.Round(v) / 100.0), () => "SoC clock " + (_d.Clock * 100).ToString("0") + "% of its rating. Core PERF scales with the clock, heat with its square and draw with its power 1.5. Cost does not change.");

            c.Add(Kit.Fixed(-1, 12));
            c.Add(Kit.Caps("Part tiers"));
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.marginTop = 6;
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var cell = new VisualElement();
                cell.style.width = Length.Percent(50);
                cell.style.paddingRight = idx % 2 == 0 ? 6 : 0;
                cell.style.paddingLeft = idx % 2 == 1 ? 6 : 0;
                cell.style.marginBottom = 8;
                var l = Kit.Caps(TierLabels[i]);
                l.style.marginBottom = 3;
                cell.Add(l);
                _tiers[i] = new Kit.BenchStepper(() => StepTier(idx, -1), () => StepTier(idx, +1));
                if (Kit.BenchBig) { Kit.BenchTapTip(l, () => TierWhy(idx)); l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.alignSelf = Align.FlexStart; }
                else Kit.BenchTip(_tiers[i], () => TierWhy(idx));
                cell.Add(_tiers[i]);
                grid.Add(cell);
            }
            c.Add(grid);
        }

        /// <summary>
        /// One precise value (§5.5): a stepper (32 u on Wide with a mouse, 44/48 elsewhere). Wide also keeps a coarse slider;
        /// Compact and Regular show a one-line aside (columns, rows, fit) instead.
        /// </summary>
        private Kit.Stepper ValueRow(VisualElement c, string label, out Slider slider, out Label aside, float step, Func<float, string> format, Action<float> onChange, Func<string> tip)
        {
            bool wide = _frame == Frame.Wide;
            var row = Kit.Row(wide ? 10 : 8);
            row.style.minHeight = wide ? 34 : Theme.T.MinTarget;
            row.style.marginTop = 4;
            var l = Kit.Caps(label);
            l.style.width = 56;
            l.style.flexShrink = 0;
            row.Add(l);
            Slider s = null;
            if (wide)
            {
                s = Kit.Slider(0, 1, 0, null);
                s.style.flexShrink = 1;
                s.style.minWidth = 60;
                s.RegisterValueChangedCallback(e =>
                {
                    if (_d == null || _locked) return;
                    int before = DesignHash();
                    onChange(e.newValue);
                    if (DesignHash() != before) Sfx.Tick(0.8f + 0.6f * Mathf.InverseLerp(s.lowValue, s.highValue, e.newValue));
                });
                row.Add(s);
            }
            var st = new Kit.Stepper(0, 0, 1, step, format, v => { if (_d == null || _locked) return; onChange(v); }, 0, wide ? 82 : 76);   // one width for "115 mm" and "18.0 mm", so the steppers line up
            row.Add(st);
            Label a = null;
            if (!wide)
            {
                a = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                a.style.flexShrink = 1;
                a.style.minWidth = 0;
                a.style.whiteSpace = WhiteSpace.NoWrap;
                a.style.overflow = Overflow.Hidden;
                a.style.textOverflow = TextOverflow.Ellipsis;
                a.AddToClassList("df-ellipsis");
                row.Add(a);
            }
            if (Kit.BenchBig) { Kit.BenchTapTip(l, () => _d == null ? "" : tip()); l.style.unityTextAlign = TextAnchor.MiddleLeft; }
            else Kit.BenchTip(row, () => _d == null ? "" : tip());
            c.Add(row);
            slider = s;
            aside = a;
            return st;
        }

        /// <summary>The chassis and silicon values a slider can change, to click only on a real step.</summary>
        private int DesignHash()
        {
            if (_d == null) return 0;
            unchecked
            {
                int h = (int)(_d.W * 2) * 31 + (int)(_d.H * 2);
                h = h * 31 + (int)(_d.T * 2);
                h = h * 31 + (int)Math.Round(_d.Diagonal * 10);
                h = h * 31 + (int)Math.Round(_d.Clock * 100);
                return h;
            }
        }

        /// <summary>Must-haves, the Pip line and the estimate as one 44-50 u row (Wide, Regular).</summary>
        private VisualElement BuildBottom()
        {
            var row = Kit.Row(14);
            row.style.height = _frame == Frame.Wide ? 50 : 48;
            row.style.marginTop = _frame == Frame.Wide ? 12 : Theme.T.Gap;
            row.style.flexShrink = 0;

            var must = Kit.Card(10);
            must.style.flexDirection = FlexDirection.Row;
            must.style.alignItems = Align.Center;
            must.style.flexShrink = 1;
            must.style.minWidth = 0;
            must.style.overflow = Overflow.Hidden;
            must.style.paddingLeft = 14;
            _must = must;
            bool regular = _frame == Frame.Regular;
            if (regular)
            {
                // the 44 u chip hits must not push the card past the 48 u row; chips that do not fit scroll sideways
                must.style.height = 48;
                must.style.paddingTop = must.style.paddingBottom = 0;
                must.style.flexGrow = 1.65f;
                must.style.flexBasis = 0;
                var sv = new ScrollView(ScrollViewMode.Horizontal);
                sv.AddToClassList("df-scroll");
                sv.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                sv.style.flexGrow = 1;
                sv.style.flexShrink = 1;
                sv.style.minWidth = 0;
                sv.contentContainer.style.flexDirection = FlexDirection.Row;
                sv.contentContainer.style.alignItems = Align.Center;
                must.Add(sv);
                _must = sv.contentContainer;
            }
            row.Add(must);

            var pip = Kit.Card(10);
            pip.style.flexDirection = FlexDirection.Row;
            pip.style.alignItems = Align.Center;
            pip.style.flexGrow = 1;
            pip.style.flexShrink = 1;
            pip.style.minWidth = 0;
            pip.Add(new BenchArt.PipGlyph(26));
            _pipText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _pipText.style.marginLeft = 10;
            _pipText.style.flexShrink = 1;
            _pipText.style.whiteSpace = WhiteSpace.NoWrap;
            _pipText.style.overflow = Overflow.Hidden;
            _pipText.style.textOverflow = TextOverflow.Ellipsis;
            _pipText.AddToClassList("df-ellipsis");
            if (regular)
            {
                // two small lines instead of one cut one
                pip.style.flexBasis = 0;
                pip.style.height = 48;
                pip.style.paddingTop = pip.style.paddingBottom = 2;
                _pipText.style.fontSize = Theme.FsTiny;
                _pipText.style.whiteSpace = WhiteSpace.Normal;
                _pipText.style.maxHeight = 40;
            }
            pip.Add(_pipText);
            Kit.BenchTapTip(pip, () => "Pip, the founder's old multimeter, says what it sees on the bench.\n\n" + _pipText.text);
            row.Add(pip);

            row.Add(BuildEstimate(false));
            return row;
        }

        private VisualElement BuildEstimate(bool block)
        {
            var est = Kit.Card(10);
            est.style.flexDirection = FlexDirection.Row;
            est.style.alignItems = Align.Center;
            est.style.flexShrink = 0;
            est.style.paddingLeft = 14;
            est.Add(Kit.Caps("Estimate"));
            _estValue = Kit.Display("", 22, Theme.Text, true);
            _estValue.style.marginLeft = 12;
            _estValue.style.whiteSpace = WhiteSpace.NoWrap;
            est.Add(_estValue);
            _estSub = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _estSub.style.marginLeft = 10;
            _estSub.style.flexShrink = 1;
            est.Add(_estSub);
            if (block)
            {
                est.Add(Kit.Spacer());
                est.Add(Kit.BenchWhy(EstimateWhy));
            }
            else
            {
                Kit.BenchTapTip(est, EstimateWhy);
            }
            return est;
        }

        // ================================================================ refresh

        private static bool _saidSideways;

        public override void OnShow()
        {
            _previewDirty = true;
            if (_frame == Frame.Compact && !_saidSideways && _board != null)
            {
                _saidSideways = true;
                _board.Say("On its side: the top is on the left.", Theme.Amber, 5f);
            }
        }

        public override void OnHide()
        {
            StopPeek();
            DropFlood();
            _board?.CancelDrag();
            ShowFloat(Vector2.zero, "", true, false);
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) pv.XRay = false;
        }

        public override void Refresh()
        {
            if (G == null) return;
            bool held = StopPeek() && _g == G;   // a week can pass while Before is held
            if (_g != G) { _g = G; _d = null; }
            ResolveDesign();
            RebuildList();
            bool has = _d != null;
            _empty.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            _board.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            if (!has) { SetEnabledAll(false); return; }
            Reevaluate();
            if (held) BeginPeek();
            ShowHint();
            if (_note != null) ShowNote();
        }

        private void ResolveDesign()
        {
            Design d = Session.SelectedDesignId >= 0 ? G.DesignById(Session.SelectedDesignId) : null;
            if (d == null || d.Owner >= 0)
            {
                d = null;
                foreach (var x in G.S.Designs) if (x.Owner < 0) { d = x; break; }
            }
            if (d != _d) { _d = d; _previewDirty = true; DropFlood(); }
            Session.SelectedDesignId = d != null ? d.Id : -1;
            _locked = d != null && d.Locked;
            SyncHistory();
        }

        private void SetEnabledAll(bool on)
        {
            _controls?.SetEnabled(on);
            _btnAuto.SetEnabled(on); _btnUpgrade.SetEnabled(on); _btnDup.SetEnabled(on); _btnPrimary.SetEnabled(on);
            _name.SetEnabled(on);
            _moreBtn?.SetEnabled(on);
            if (!on) { _btnUndo?.SetEnabled(false); _btnBefore?.SetEnabled(false); }
        }

        /// <summary>Evaluates the design and pushes the result to every panel, timed (the budget is 16 ms).</summary>
        private void Reevaluate()
        {
            if (_d == null || G == null) return;
            Watch.Restart();
            _locked = _d.Locked;
            _board.MiniPicks = G.S.MiniPicks;
            _s = BenchModel.Snap(G, _d);
            double snapMs = Watch.Elapsed.TotalMilliseconds;
            _board.SetResult(_d, _s.B, _locked);
            RefreshBinOnly();
            _gauges.Set(_s);
            RefreshHeader();
            RefreshControls();
            RefreshIssues();
            RefreshBottom();
            UpdateListRow();
            RefreshSelection();
            RefreshHistory();
            _previewDirty = true;
            Watch.Stop();
            LastEditMs = Watch.Elapsed.TotalMilliseconds;
            if (LastEditMs > MaxEditMs) MaxEditMs = LastEditMs;
            if (PerfLog && (_logged < 400 || LastEditMs > 16))
            {
                _logged++;
                Debug.Log("[DeviceForge] bench edit " + LastEditMs.ToString("0.00") + " ms (evaluate " + snapMs.ToString("0.00") + " ms, max " + MaxEditMs.ToString("0.00") + " ms, " + _frame + ")" + (LastEditMs > 16 ? "  OVER 16 ms" : ""));
            }
        }

        private void RefreshBinOnly()
        {
            if (_s == null) return;
            _bin.Set(_s, _locked, _board.BatteryTool, _board.ArmedKind);
        }

        private void OnSelectionChanged()
        {
            RefreshBinOnly();
            RefreshSelection();
        }

        private void RefreshHeader()
        {
            SetEnabledAll(true);
            if (!Focused(_name)) _name.SetValueWithoutNotify(_d.Name);
            _name.isReadOnly = _locked;
            if (_nameBtnLabel != null) _nameBtnLabel.text = _d.Name;
            _chips.Clear();
            Color sc;
            string status = BenchModel.Status(G, _d, out sc);
            _chips.Add(Kit.Chip(status.ToUpperInvariant(), sc));
            if (_frame == Frame.Wide)
            {
                var band = Kit.Chip(Defs.BandNames[(int)_s.Band].ToUpperInvariant() + "  ·  $" + _d.PlannedPrice.ToString("0"), Theme.TextDim);
                Kit.BenchTip(band, () => "Scored against the " + Defs.BandNames[(int)_s.Band] + " band because the planned price is $" + _d.PlannedPrice.ToString("0") + ".");
                _chips.Add(band);
            }
            if (_frame != Frame.Compact)
            {
                if (_s.B.Legal) _chips.Add(Kit.Chip("LEGAL", Theme.Lime));
                else
                {
                    int hard = 0;
                    foreach (var i in _s.B.Issues) if (i.Severity == Severity.Hard) hard++;
                    _chips.Add(Kit.Chip(hard + (hard == 1 ? " BLOCKER" : " BLOCKERS"), Theme.Red));
                }
            }

            _btnAuto.SetEnabled(!_locked);
            _btnUpgrade.SetEnabled(!_locked && CanUpgrade());
            _btnDup.SetEnabled(true);
            _btnDup.style.display = _locked ? DisplayStyle.None : DisplayStyle.Flex;   // a frozen design's primary is already Duplicate
            _btnDelete.SetEnabled(!_locked);
            bool narrow = _frame == Frame.Compact && Shell != null && Shell.ContentSize.x < 640;
            if (_locked)
            {
                _btnPrimary.text = narrow ? "Duplicate" : "Duplicate to edit";
                _btnPrimary.SetEnabled(true);
                _toolingLine.text = "";
            }
            else
            {
                _btnPrimary.text = narrow ? "Prototype" : "Start prototype";
                bool ready = _s.B.Legal && _s.CanAffordTooling;
                _btnPrimary.SetEnabled(ready || _frame != Frame.Wide);
                if (!_s.B.Legal && _frame != Frame.Wide)
                {
                    // a greyed button says nothing on touch (there is no hover): name the problem and open the list instead
                    int n = 0;
                    foreach (var i in _s.B.Issues) if (i.Severity == Severity.Hard) n++;
                    _btnPrimary.text = narrow ? "Fix " + n : "Fix " + n + (n == 1 ? " issue" : " issues");
                }
                _toolingLine.text = _frame == Frame.Compact ? "Tooling " + Game.Money(_s.Tooling) + " · " + _s.ProtoWeeks + " wk" : "Tooling " + Game.Money(_s.Tooling) + "  ·  " + _s.ProtoWeeks + " weeks";
                _toolingLine.style.color = _s.CanAffordTooling ? Theme.TextDim : Theme.Red;
            }
            RefreshEstChip();
            _btnXray?.EnableInClassList("df-btn--selected", _xray);
        }

        private void RefreshEstChip()
        {
            if (_estChip == null) return;
            _estChip.text = "est " + _s.EstMid.ToString("0.0") + " ±" + _s.EstWidth.ToString("0.0");
            _estChip.style.color = Theme.RatingColor(_s.EstMid);
        }

        private static bool Focused(VisualElement e)
        {
            var f = e?.panel?.focusController?.focusedElement as VisualElement;
            return f != null && (f == e || e.Contains(f));
        }

        private bool CanUpgrade()
        {
            return _d.SocTier < G.S.Tiers[(int)TrackId.Silicon] || _d.RadioTier < G.S.Tiers[(int)TrackId.Radio] ||
                   _d.DisplayTier < G.S.Tiers[(int)TrackId.Display] || _d.CellsTier < G.S.Tiers[(int)TrackId.Cells];
        }

        private void RefreshControls()
        {
            _controls?.SetEnabled(!_locked);
            int asm = G.S.Tiers[(int)TrackId.Assembly];
            float wLo = (float)Math.Min(Defs.WMin(asm), _d.W), wHi = (float)Math.Max(Defs.WMax, _d.W);
            float hLo = (float)Math.Min(Defs.HMin, _d.H), hHi = (float)Math.Max(Defs.HMaxCap(asm), _d.H);
            float tLo = (float)Math.Min(Defs.TMin(asm), _d.T), tHi = (float)Math.Max(Defs.TMax, _d.T);
            double maxD = Bench.MaxDiagonal(_d, _d.DisplayTier);
            float dLo = (float)Defs.MinDiagonal, dHi = (float)Math.Max(Defs.MinDiagonal + 0.1, Math.Max(maxD, _d.Diagonal));
            float cLo = (float)(Defs.MinClock * 100), cHi = (float)(Defs.MaxClock * 100);
            SetStepper(_stW, wLo, wHi, (float)_d.W);
            SetStepper(_stH, hLo, hHi, (float)_d.H);
            SetStepper(_stT, tLo, tHi, (float)_d.T);
            SetStepper(_stDiag, dLo, dHi, (float)_d.Diagonal);
            SetStepper(_stClock, cLo, cHi, (float)(_d.Clock * 100));
            SetStepper(_stPrice, 19, 2999, (float)_d.PlannedPrice);
            if (_sW != null)
            {
                SetSlider(_sW, wLo, wHi, (float)_d.W);
                SetSlider(_sH, hLo, hHi, (float)_d.H);
                SetSlider(_sT, tLo, tHi, (float)_d.T);
                SetSlider(_sDiag, dLo, dHi, (float)_d.Diagonal);
                SetSlider(_sClock, cLo, cHi, (float)(_d.Clock * 100));
            }
            if (_aW != null)
            {
                _aW.text = Bench.Cols(_d) + " columns";
                _aH.text = Bench.Rows(_d) + " rows";
                _aT.text = "cell " + Math.Max(0, _d.T - 5).ToString("0.0") + " mm deep";
                _aDiag.text = "fits up to " + maxD.ToString("0.0") + "\"";
                _aDiag.style.color = _d.Diagonal > maxD + 1e-9 ? Theme.Red : Theme.TextDim;
                _aClock.text = _s.B.ThrottleFactor < 1 ? "throttles to " + (_s.B.ThrottleFactor * 100).ToString("0") + "%" : "";
                _aClock.style.color = Theme.Warn;
            }

            for (int i = 0; i < Defs.InputNames.Length; i++) _input.SetOptionEnabled(i, Defs.InputAssemblyTier[i] <= asm || _d.Input == i);
            _input.Set(Mathf.Clamp(_d.Input, 0, 2));

            for (int i = 0; i < 4; i++)
            {
                var t = TierTracks[i];
                int cur = TierOf(i), max = G.S.Tiers[(int)t];
                var td = Defs.Tier(t, cur);
                string name = i == 3 ? Defs.ChemistryName(cur) : td != null ? td.Name : "t" + cur;
                _tiers[i].Set(name, "TIER " + cur + " OF " + max, cur > 1 && !_locked, cur < max && !_locked);
            }

            var band = _s.Band;
            double lo = Market.Lo(band, G.Year), hi = Market.Hi(band, G.Year), rf = Market.Ref(band, G.Year);
            _priceBand.text = Defs.BandNames[(int)band] + "  " + (double.IsInfinity(hi) ? "$" + lo.ToString("0") + "+" : "$" + lo.ToString("0") + "–" + Math.Ceiling(hi).ToString("0")) + "  ·  ref $" + rf.ToString("0");

            _specDims.text = _d.W.ToString("0") + " × " + _d.H.ToString("0") + " × " + _d.T.ToString("0.#") + " mm";
            _specMass.text = _s.B.Mass.ToString("0") + " g  ·  " + _s.B.Surface.ToString("0") + " cm² of shell";
            int col = Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1);
            _specColour.text = Theme.ShellNames[col];
            for (int i = 0; i < _swatches.Count; i++) { _swatches[i].SetSelected(i == col); _swatches[i].SetEnabled(!_locked); }
        }

        private static void SetStepper(Kit.Stepper s, float lo, float hi, float v)
        {
            if (s == null) return;
            s.Min = lo;
            s.Max = Mathf.Max(lo, hi);
            s.SetValueWithoutNotify(v);
        }

        /// <summary>
        /// Sets a slider's range and value without raising its change callback. The range is widened
        /// first so UI Toolkit never clamps (and notifies) the old value into the new range.
        /// </summary>
        private static void SetSlider(Slider s, float lo, float hi, float v)
        {
            hi = Mathf.Max(lo + 0.001f, hi);
            v = Mathf.Clamp(v, lo, hi);
            if (lo < s.lowValue) s.lowValue = lo;
            if (hi > s.highValue) s.highValue = hi;
            s.SetValueWithoutNotify(v);
            s.lowValue = lo;
            s.highValue = hi;
            if (!Mathf.Approximately(s.value, v)) s.SetValueWithoutNotify(v);
        }

        private int TierOf(int i)
        {
            switch (i) { case 0: return _d.SocTier; case 1: return _d.RadioTier; case 2: return _d.DisplayTier; default: return _d.CellsTier; }
        }

        private void RefreshIssues()
        {
            _issues.Clear();
            var list = new List<Issue>(_s.B.Issues);
            list.Sort((a, b) => a.Severity.CompareTo(b.Severity));
            int hard = 0, soft = 0;
            foreach (var i in list) { if (i.Severity == Severity.Hard) hard++; else if (i.Severity == Severity.Soft) soft++; }
            string count = hard > 0 ? hard + " TO FIX" : soft > 0 ? soft + " TO WATCH" : "ALL CLEAR";
            var countC = hard > 0 ? Theme.Red : soft > 0 ? Theme.Warn : Theme.Lime;
            if (_issuesCount != null)
            {
                _issuesCount.text = count;
                _issuesCount.style.color = countC;
            }
            IssuesSummary(list, hard, soft, countC);
            if (list.Count == 0)
            {
                var ok = Kit.Text("Nothing to fix. Every rule passes.", Theme.FsSmall, Theme.TextDim);
                _issues.Add(ok);
                return;
            }
            bool big = Kit.BenchBig;
            foreach (var issue in list)
            {
                var it = issue;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = big ? Align.Center : Align.FlexStart;
                row.style.paddingLeft = row.style.paddingRight = 8;
                row.style.paddingTop = row.style.paddingBottom = big ? 6 : 7;
                row.style.marginBottom = 4;
                if (big) row.style.minHeight = 48;
                Color c;
                IconKind icon;
                switch (it.Severity)
                {
                    case Severity.Hard: c = Theme.Red; icon = IconKind.Close; break;
                    case Severity.Soft: c = Theme.Hex(0xFF8A3D); icon = IconKind.Warn; break;
                    case Severity.Bonus: c = Theme.Lime; icon = IconKind.Check; break;
                    default: c = Theme.TextDim; icon = IconKind.Heat; break;
                }
                if (it.Severity == Severity.Info) icon = IconKind.Bench;
                row.style.backgroundColor = new Color(c.r, c.g, c.b, it.Severity == Severity.Info ? 0.04f : 0.08f);
                row.style.borderLeftWidth = 2; row.style.borderLeftColor = c;
                var ic = new Icon(icon, 16, c);
                ic.style.marginTop = big ? 0 : 2;
                ic.pickingMode = PickingMode.Ignore;
                row.Add(ic);
                var t = Kit.Text(it.Text.Replace(": x1", ": ×1"), big ? Theme.FsSmall : Theme.FsTiny, it.Severity == Severity.Info ? Theme.TextDim : Theme.Text);
                t.style.marginLeft = 8; t.style.flexShrink = 1;
                t.pickingMode = PickingMode.Ignore;
                row.Add(t);
                string sev = it.Severity == Severity.Hard ? "Must fix: the design cannot ship like this." : it.Severity == Severity.Soft ? "A penalty, not a blocker." : it.Severity == Severity.Bonus ? "A bonus you are earning." : "For information.";
                Func<string> why = () => sev + (it.Part >= 0 ? (Layout.Touch ? " Tap to find the part." : " Click to find the part.") : "");
                if (it.Part >= 0)
                {
                    Kit.BenchTip(row, why);
                    Kit.Click(row, () => { CloseIssuePop(); _board.FlashPart(it.Part); RefreshBinOnly(); });
                }
                else Kit.BenchTapTip(row, why);
                _issues.Add(row);
            }
        }

        private void RefreshBottom()
        {
            // must-haves (§4.2): dated checklist for the band
            _must.Clear();
            bool wrap = _frame == Frame.Compact;
            var cap = Kit.Caps((_frame == Frame.Regular ? "Must-haves" : "Must-haves  ·  " + Defs.BandNames[(int)_s.Band]));
            cap.style.marginRight = 12;
            cap.style.flexShrink = 0;
            if (wrap) { cap.style.width = Length.Percent(100); cap.style.marginBottom = 6; }
            _must.Add(cap);
            int shown = 0;
            foreach (var m in Rating.MustHaves)
            {
                if (!m.Bands[(int)_s.Band]) continue;
                if (shown >= 4) break;
                VisualElement chip;
                bool live = G.Year >= m.Year;
                if (live)
                {
                    bool met = m.Met(_d, _s.B);
                    chip = Kit.Chip(m.Name + (met ? "" : "  −0.6"), met ? Theme.Lime : Theme.Red);
                    var mark = new Icon(met ? IconKind.Check : IconKind.Close, 14, met ? Theme.Lime : Theme.Red);
                    mark.style.marginRight = 5;
                    chip.Insert(0, mark);
                    var mm = m;
                    Kit.BenchTip(chip, () => met ? "Buyers in this band expect: " + mm.Name + ". You have it." : "Buyers in this band expect: " + mm.Name + ". Missing it costs 0.6 rating.");
                }
                else
                {
                    bool soon = m.Year <= G.Year + 1;
                    chip = Kit.Chip(m.Name + (_frame == Frame.Regular ? "  '" + (m.Year % 100).ToString("00") : "  from " + m.Year), soon ? Theme.Warn : Theme.TextDim);
                    var mm = m;
                    Kit.BenchTip(chip, () => "From " + mm.Year + ", " + Defs.BandNames[(int)_s.Band] + " buyers will expect: " + mm.Name + ". Without it, reviews take 0.6 off." + (mm.Met(_d, _s.B) ? " This design already has it." : ""));
                }
                if (Kit.BenchBig)
                {
                    // a tap target of 44 u around the chip (LAYOUT §5.2: tips on touch attach to 44 u targets)
                    var hit = new VisualElement();
                    hit.style.minHeight = Theme.T.MinTarget;
                    hit.style.justifyContent = Justify.Center;
                    hit.style.flexShrink = 0;
                    hit.Add(chip);
                    Kit.Hit(hit);
                    var tipText = chip;   // the chip keeps the tip; the hit forwards a tap to it
                    Kit.Click(hit, () => Kit.OpenTip(tipText));
                    chip.pickingMode = PickingMode.Ignore;
                    hit.style.marginRight = 8;
                    _must.Add(hit);
                }
                else
                {
                    chip.style.marginRight = 8;
                    _must.Add(chip);
                }
                shown++;
            }
            if (shown == 0) _must.Add(Kit.Text("None expected in this band yet.", Theme.FsSmall, Theme.TextDim));
            var upcoming = Rating.Upcoming(_s.Band, G.Year);
            if (upcoming.Count > 0 && !Kit.BenchBig)
            {
                var soonIcon = new Icon(IconKind.Bell, 16, Theme.Warn);
                Kit.BenchTip(soonIcon, () => "Arriving within a year: " + string.Join(", ", upcoming));
                _must.Add(soonIcon);
            }

            // estimate (§8.5): the free focus group, width 1.5
            _estValue.text = "est " + _s.EstMid.ToString("0.0") + " ± " + _s.EstWidth.ToString("0.0");
            _estValue.style.color = Theme.RatingColor(_s.EstMid);
            _estSub.text = "at $" + _d.PlannedPrice.ToString("0") + (_s.B.Legal ? "" : ", once legal");

            _pipText.text = PipLine();
        }

        // ================================================================ design list

        private void RebuildList()
        {
            if (_list == null || G == null) return;
            _list.Clear();
            bool big = Kit.BenchBig;
            var meds = new Dictionary<Band, double[]>();
            foreach (var d in G.S.Designs)
            {
                if (d.Owner >= 0) continue;
                var dd = d;
                bool sel = _d == d;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.flexDirection = FlexDirection.Column;
                row.style.alignItems = Align.Stretch;
                row.style.justifyContent = Justify.Center;
                row.style.paddingLeft = 10; row.style.paddingRight = 8; row.style.paddingTop = 8; row.style.paddingBottom = 8;
                row.style.marginBottom = 4;
                if (big) row.style.minHeight = Theme.T.RowH2;
                row.style.borderLeftWidth = 3;
                row.style.borderLeftColor = sel ? Theme.Amber : new Color(0, 0, 0, 0);
                if (sel) row.style.backgroundColor = Theme.Raised;
                var top = Kit.Row(8);
                top.pickingMode = PickingMode.Ignore;
                top.Add(Kit.Dot(Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)], 10));
                var n = Kit.Display(d.Name, Theme.FsSmall, sel ? Theme.Text : Theme.TextDim, sel);
                n.style.flexGrow = 1; n.style.flexShrink = 1;
                n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden; n.style.textOverflow = TextOverflow.Ellipsis;
                n.AddToClassList("df-ellipsis");
                top.Add(n);
                Color sc;
                string st = BenchModel.Status(G, d, out sc);
                var stl = Kit.Display(st.ToUpperInvariant(), 12, sc);
                stl.style.flexShrink = 0;
                top.Add(stl);
                row.Add(top);
                var sub = Kit.Display(ListSub(d, meds), 12, Theme.TextDim);
                sub.name = "sub";
                sub.style.marginTop = 3;
                sub.style.marginLeft = 18;
                sub.pickingMode = PickingMode.Ignore;
                row.Add(sub);
                row.userData = d.Id;
                Kit.Click(row, () => Select(dd));
                _list.Add(row);
            }
        }

        private string ListSub(Design d, Dictionary<Band, double[]> meds)
        {
            var b = G.Evaluate(d);
            var band = Market.BandOf(d.PlannedPrice, G.Year);
            double[] med;
            if (meds == null || !meds.TryGetValue(band, out med)) { med = G.Medians(band); if (meds != null) meds[band] = med; }
            double qx = Rating.Qx(b.Axis, med, Market.Omega(band, G.FracYear));
            return "Score " + (100 * qx).ToString("0") + "  ·  " + Kit.BenchMoney(b.UnitCost) + (b.Legal ? "" : "  ·  !");
        }

        private void UpdateListRow()
        {
            if (_list == null || _d == null) return;
            foreach (var row in _list.Children())
            {
                if (!(row.userData is int) || (int)row.userData != _d.Id) continue;
                var sub = row.Q<Label>("sub");
                if (sub != null) sub.text = "Score " + _s.Score.ToString("0") + "  ·  " + Kit.BenchMoney(_s.B.UnitCost) + (_s.B.Legal ? "" : "  ·  !");
            }
        }

        private void Select(Design d)
        {
            if (d == _d) return;
            Session.SelectedDesignId = d.Id;
            _d = null;
            Refresh();
            Tween.FadeIn(_boardHost, 0.18f);
            if (_designsSheet != null) { Shell.CloseModal(_designsSheet); _designsSheet = null; }
        }

        // ================================================================ edits

        private void OnBoardEdited(string reason)
        {
            var pre = _boardPre;
            _boardPre = null;
            bool removed = reason == "remove" && _board.LastRemoved != null;
            string part = removed ? Defs.Part((PartKind)_board.LastRemoved.Kind).Name
                : _board.Selection >= 0 && _board.Selection < _d.Parts.Count ? Defs.Part((PartKind)_d.Parts[_board.Selection].Kind).Name : "part";
            string label = reason == "battery" ? "battery spot" : removed ? "took the " + part + " off" : reason == "place" ? "placed the " + part : reason == "rotate" ? "turned the " + part : "moved the " + part;
            Finish(pre ?? _d.Clone(), label);
            if (!removed) return;
            int id = _d.Id;
            var step = _hist.Newest;   // the toast takes back this change or none
            Shell.Toast("Took the " + part + " off. " + (Layout.Touch ? "Tap" : "Click") + " here to undo.", Theme.TextDim, IconKind.Close, () =>
            {
                if (Shell.Current == ScreenId.Bench && _d != null && _d.Id == id && step != null && _hist.Newest == step && !_locked) Undo();
                else Shell.Toast("That change can no longer be undone here.", Theme.Warn, IconKind.Warn);
            });
        }

        /// <summary>One edit: the change, an Undo step, every gauge.</summary>
        private void Edit(string label, Action change)
        {
            if (_d == null || _locked) return;
            var before = _d.Clone();
            change();
            Finish(before, label);
        }

        /// <summary>A chassis change: parts that now hang off the board slide back where they fit, and the screen shrinks to fit.</summary>
        private void Chassis(string label, Action change)
        {
            if (_d == null || _locked) return;
            double oldMax = Bench.MaxDiagonal(_d, _d.DisplayTier);
            bool fitted = _d.Diagonal <= oldMax + 1e-9;
            var before = _d.Clone();
            change();
            BenchModel.ClampIntoBoard(_d);
            double max = Bench.MaxDiagonal(_d, _d.DisplayTier);
            if (fitted && _d.Diagonal > max) _d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Floor(max * 10) / 10.0);
            Finish(before, label);
        }

        private void StepTier(int i, int dir)
        {
            if (_d == null || _locked) return;
            var t = TierTracks[i];
            int v = Mathf.Clamp(TierOf(i) + dir, 1, G.S.Tiers[(int)t]);
            Chassis(TierLabels[i] + " tier", () =>
            {
                switch (i) { case 0: _d.SocTier = v; break; case 1: _d.RadioTier = v; break; case 2: _d.DisplayTier = v; break; default: _d.CellsTier = v; break; }
            });
            Sfx.Tick(1f + 0.1f * v);
        }

        private void SetColour(int i)
        {
            if (_d == null || _locked) return;
            Edit("colour", () => _d.ShellColor = i);
            RebuildList();
        }

        private void AutoArrange()
        {
            if (_d == null || _locked) return;
            int before = _s != null ? _s.B.BatteryCells : 0;
            var was = _d.Clone();
            bool ok = Bench.AutoArrange(_d, G.Tech());
            _board.Selection = -1;
            _board.Disarm();
            Finish(was, "auto-arrange");
            Sfx.Place();
            int after = _s.B.BatteryCells;
            if (!ok) Shell.Toast("Auto-arrange could not fit every part on this board. Make the body bigger or take a part off.", Theme.Warn, IconKind.Warn);
            else Shell.Toast("Auto-arranged: battery " + before + " to " + after + " cells, " + _s.B.DeadCells + " dead.", Theme.Teal, IconKind.Bench);
        }

        private void Upgrade()
        {
            if (_d == null || _locked) return;
            if (!CanUpgrade()) { Shell.Toast("Already on the best parts you have researched.", Theme.TextDim, IconKind.Check); return; }
            var was = _d.Clone();
            var notes = G.UpgradeToCurrent(_d);
            BenchModel.ClampIntoBoard(_d);
            Finish(was, "upgrade");
            Sfx.Place();
            if (notes.Count == 0) Shell.Toast("Every part is now at its best researched tier. Nothing broke.", Theme.Lime, IconKind.Check);
            else Shell.Toast("Upgraded, but check the bench: " + string.Join("; ", notes) + ".", Theme.Warn, IconKind.Warn);
        }

        private void Duplicate()
        {
            if (_d == null) return;
            var copy = G.Duplicate(_d.Id);
            if (copy == null) return;
            BenchModel.KeepBattery(copy);
            Session.SelectedDesignId = copy.Id;
            _d = null;
            Sfx.Whoosh();
            Session.Changed();
            Shell.Toast("Duplicated to the " + copy.Name + ". The " + G.DesignById(copy.PredecessorId)?.Name + " stays as it was.", Theme.Amber, IconKind.Bench);
        }

        private void NewFromPreset(int i)
        {
            if (G == null) return;
            var d = G.NewDesign(BenchModel.Preset(G, i));
            var notes = G.UpgradeToCurrent(d);
            BenchModel.ClampIntoBoard(d);
            Session.SelectedDesignId = d.Id;
            _d = null;
            Sfx.Place();
            if (_designsSheet != null) { Shell.CloseModal(_designsSheet); _designsSheet = null; }
            Session.Changed();
            Shell.Toast("New " + BenchModel.PresetNames[i] + " draft: the " + d.Name + "." + (notes.Count > 0 ? " Check: " + string.Join("; ", notes) + "." : ""), Theme.Amber, IconKind.Plus);
        }

        private void DeleteAsk()
        {
            if (_d == null || _locked) return;
            var d = _d;
            if (_designsSheet != null) { Shell.CloseModal(_designsSheet); _designsSheet = null; }
            Shell.Alert("Delete the " + d.Name + "?", "This draft has not been built, so nothing else is lost. It cannot be undone.", "Delete draft", () =>
            {
                G.DeleteDesign(d.Id);
                Session.SelectedDesignId = -1;
                _d = null;
                Sfx.Whoosh();
                Session.Changed();
            }, "Keep it", true);
        }

        private void Primary()
        {
            if (_d == null) return;
            if (_locked) { Duplicate(); return; }
            ConfirmPrototype();
        }

        private void ConfirmPrototype()
        {
            if (!_s.B.Legal)
            {
                if (_frame == Frame.Wide) { Sfx.Error(); Tween.Shake(_btnPrimary); }
                else SelectTab(TabIssues);
                return;
            }
            if (!_s.CanAffordTooling) { Sfx.Error(); Shell.Toast(PrimaryWhy(), Theme.Red, IconKind.Warn); return; }
            var d = _d;
            var s = _s;
            var col = Kit.Col(12);
            col.Add(Kit.Caps("Prototype", Theme.Amber));
            col.Add(Kit.Text("The design locks and the contract maker tools up. You can still set the final price at launch.", Theme.Fs, Theme.TextDim));
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.marginTop = 6;
            void Stat(string l, string v, Color? c = null)
            {
                var st = Kit.Stat(l, v, c);
                st.style.marginRight = Layout.Wide ? 28 : 20;
                st.style.marginBottom = 8;
                grid.Add(st);
            }
            Stat("Tooling now", Game.Money(s.Tooling), Theme.Amber);
            Stat("Ready in", s.ProtoWeeks + " weeks");
            Stat("Unit cost", Kit.BenchMoney(s.B.UnitCost));
            Stat("Score index", s.Score.ToString("0"));
            Stat("Estimate", s.EstMid.ToString("0.0") + " ± " + s.EstWidth.ToString("0.0"), Theme.RatingColor(s.EstMid));
            col.Add(grid);
            col.Add(Kit.Text("Ready around " + Game.DateString(G.S.Week + s.ProtoWeeks) + ". Tooling is $15k plus $2k for each of its " + s.B.PartCount + " parts.", Theme.FsSmall, Theme.TextDim));
            VisualElement card = null;
            card = Shell.OpenSheet("Build the " + d.Name + "?", col, 760, true,
                new SheetAction("Not yet", () => Shell.CloseModal(card), Kit.BtnKind.Ghost),
                new SheetAction("Start prototype", () =>
                {
                    Shell.CloseModal(card);
                    string err;
                    var p = G.StartPrototype(d.Id, out err);
                    if (p == null) { Sfx.Error(); Shell.Toast(err ?? "The prototype could not start.", Theme.Red, IconKind.Warn); return; }
                    Sfx.Stamp();
                    Session.SelectedProductId = p.Id;
                    int weeks = p.ReadyWeek - G.S.Week;
                    Session.Changed();
                    Shell.Toast("Prototype started: the " + p.Name + " is ready in " + weeks + " weeks. Order its first batch now so stock lands in time.", Theme.Lime, IconKind.Bench, () => Shell.Show(ScreenId.Products));
                    Shell.Show(ScreenId.Products);
                }, Kit.BtnKind.Primary));
        }

        private void ToggleXray()
        {
            _xray = !_xray;
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) pv.XRay = _xray;
            _btnXray?.EnableInClassList("df-btn--selected", _xray);
        }

        // ================================================================ Back (LAYOUT §5.6)

        /// <summary>Back steps 1-2: cancel a drag, close the issues popover, or disarm the armed part / battery tool.</summary>
        public override bool CancelGesture()
        {
            if (_board == null) return false;
            if (_board.Dragging) { _board.CancelDrag(); return true; }
            if (CloseIssuePop()) return true;
            return _board.Disarm();
        }

        /// <summary>Back step 6: deselect the selected part.</summary>
        public override bool OnBack()
        {
            if (_board != null && _board.Selection >= 0) { _board.Deselect(); return true; }
            return false;
        }

        // ================================================================ frame

        public override void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _gauges?.Step(dt);
            _board?.Tick(dt);
            StepHistory();
            if (_previewDirty && _d != null)
            {
                var pv = GameApp.I != null ? GameApp.I.Preview : null;
                if (pv != null)
                {
                    pv.ShowDesign(_d, Theme.Shells[Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1)]);
                    pv.XRay = _xray;
                }
                _previewDirty = false;
            }
            HandleKeys();
        }

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Root == null || Root.panel == null || Shell == null || Shell.ModalOpen) return;
            if (Focused(_name) || Root.panel.focusController?.focusedElement is TextField) return;
            bool ctrl = kb.ctrlKey.isPressed;
            if (_peeking) return;
            if (ctrl && kb.dKey.wasPressedThisFrame) { Duplicate(); return; }
            if (ctrl && kb.zKey.wasPressedThisFrame) { Undo(); return; }
            if (ctrl) return;
            if (kb.xKey.wasPressedThisFrame) { Sfx.Click(); ToggleXray(); }
            if (_d == null || _locked) return;
            if (kb.rKey.wasPressedThisFrame) _board.RotateKey();
            if (kb.deleteKey.wasPressedThisFrame || kb.backspaceKey.wasPressedThisFrame) _board.RemoveSelected();
            if (kb.aKey.wasPressedThisFrame && !_board.Dragging) AutoArrange();
            if (kb.uKey.wasPressedThisFrame && !_board.Dragging) Upgrade();
            if (kb.bKey.wasPressedThisFrame && !_board.Dragging) { Sfx.Click(); _board.ToggleBatteryTool(); RefreshBinOnly(); }
        }

        private void ShowFloat(Vector2 world, string text, bool legal, bool visible)
        {
            if (_float == null) return;
            if (!visible) { _float.RemoveFromHierarchy(); return; }
            var root = Root?.panel?.visualTree;
            if (root == null) return;
            if (_float.parent != root) root.Add(_float);
            _floatLabel.text = text;
            bool touch = Layout.Touch;
            // under a finger the chip rides above it, like the ghost on the board
            _float.style.left = world.x + (touch ? -30 : 14);
            _float.style.top = world.y + (touch ? -BenchBoard.FingerLift - 30 : 10);
        }

        // ================================================================ dev hooks (the smoke runner may call these)

        /// <summary>
        /// Puts the Bench in a state for a screenshot: "tab:parts|shell|specs|issues|designs", "select" (the first part),
        /// "arm" (the first part kind not on the board), "battery" (battery tool), "edited" (Undo on, marks at the old values),
        /// "undo", "before" (Before held), "flood" (the battery grows), "suggest" (a suggestion's glow and notches), "clear". Returns false if not applicable.
        /// </summary>
        public bool DevState(string state)
        {
            if (_board == null || _d == null) return false;
            state = (state ?? "").ToLowerInvariant();
            if (state.StartsWith("tab:"))
            {
                if (_compactTabs == null) return false;
                string[] names = { "parts", "shell", "specs", "issues", "designs" };
                int i = Array.IndexOf(names, state.Substring(4));
                if (i < 0) return false;
                SelectTab(i);
                return true;
            }
            switch (state)
            {
                case "edited": case "undo": case "before": case "flood": case "suggest": case "remove":
                    return DevHistoryState(state);
                case "select":
                    if (_d.Parts.Count == 0) return false;
                    _board.FlashPart(0);
                    return true;
                case "arm":
                    for (int k = 0; k < 5; k++)
                    {
                        bool on = false;
                        foreach (var p in _d.Parts) if (p.Kind == k) on = true;
                        if (!on) { _board.Arm(k); return true; }
                    }
                    if (_d.Parts.Count == 0) return false;
                    // everything is placed: take the last part off (no toast) and arm it
                    int kind = _d.Parts[_d.Parts.Count - 1].Kind;
                    _d.Parts.RemoveAt(_d.Parts.Count - 1);
                    BenchModel.KeepBattery(_d);
                    Reevaluate();
                    _board.Arm(kind);
                    return true;
                case "battery":
                    if (!_board.BatteryTool) _board.ToggleBatteryTool();
                    return true;
                case "clear":
                    DevClearHistory();
                    _board.Disarm();
                    _board.Deselect();
                    if (_compactTabs != null) SelectTab(TabParts);
                    return true;
            }
            return false;
        }

        /// <summary>The board's pitch and placed-part hit rects (panel units) for the layout runner's R7 check.</summary>
        public bool BoardReport(out float pitch, out bool zoom, out List<Rect> partHits)
        {
            pitch = _board != null ? _board.Pitch : 0;
            zoom = _board != null && _board.ZoomMode;
            partHits = _board != null ? _board.PartHitRects() : new List<Rect>();
            return _board != null && _board.panel != null && _d != null;
        }

        // ================================================================ words

        private string PipLine()
        {
            if (_d == null) return "";
            if (_peeking) return "This is how it was when you opened it.";
            var b = _s.B;
            bool touch = Layout.Touch;
            var hint = LiveHint();
            if (hint != null && !string.IsNullOrEmpty(hint.Label)) return "Suggested: " + hint.Label + (hint.Before != null ? ". The white tick on each gauge is the old value." : ". The amber notch on each gauge is where it would land.");
            if (_locked)
            {
                Color lc; string ls = BenchModel.Status(G, _d, out lc);
                return ls == "Prototype" || ls == "Ready"
                    ? "Tooled designs are frozen. Duplicate this one to try changes."
                    : "Shipped designs are frozen. Duplicate this one to make its successor.";
            }
            bool soc = false, radio = false;
            foreach (var p in _d.Parts) { if (p.Kind == (int)PartKind.Soc) soc = true; if (p.Kind == (int)PartKind.Radio) radio = true; }
            if (!radio) return "No radio, no phone. Radios need an edge. Physics, not me.";
            if (!soc) return touch ? "No SoC, no brain. Drag one in from Parts, or tap it and tap the board." : "No SoC, no brain. Drag one in from the bin.";
            if (b.BatW == 0 || b.BatteryCells < Defs.MinBatteryCells) return touch ? "No room for a battery. Tap the battery tool, then a free cell." : "No room for a battery. Press B, then click a free cell.";
            foreach (var i in b.Issues)
            {
                if (i.Severity != Severity.Hard) continue;
                if (i.Text.StartsWith("No signal path")) return "Radios need an edge. Physics, not me.";
                if (i.Text.Contains("opening")) return "That part needs a hole in the shell. Slide it to an edge.";
                if (i.Text.StartsWith("Fails heat")) return "That will not pass certification. A lower clock or a thicker body cools it.";
                if (i.Text.StartsWith("The screen does not fit")) return "The screen is bigger than the face. Shrink it or grow the body.";
                return "Fix the red ones first: " + i.Text + ".";
            }
            if (b.Heat > b.Cooling) return "Runs hot, so PERF throttles. Drop the clock a little or add a millimetre of thickness.";
            if (b.HotSpots > 0) return "The SoC is cooking its neighbour. Give it a cell of space.";
            bool anyProduct = false;
            foreach (var p in G.S.Products) if (p.Owner < 0) { anyProduct = true; break; }
            if (b.DeadCells > 0) return "Every cell you take, the battery loses. " + b.DeadCells + (b.DeadCells == 1 ? " cell is" : " cells are") + " doing nothing.";
            if (!anyProduct) return "Sketch's done. Pick a shell colour, then start the prototype.";
            int weak = -1;
            for (int k = 0; k < 5; k++)
                if (_s.Omega[k] >= 0.14 && (weak < 0 || _s.R[k] < _s.R[weak])) weak = k;
            if (weak < 0) weak = 0;
            if (_s.R[weak] >= 1) return "At or above the median on every axis buyers here care about. Mind the price.";
            string[] lever = { "a newer SoC or a higher clock", "a bigger or better screen", "more battery cells or less draw", "a thinner, lighter body", "more extras or a newer radio" };
            return Defs.AxisNames[weak] + " is your weakest axis at " + (_s.R[weak] * 100).ToString("0") + "% of the median. Try " + lever[weak] + ".";
        }

        private string SelectedWhy()
        {
            if (_d == null || _board == null || _board.Selection < 0 || _board.Selection >= _d.Parts.Count) return "";
            var pl = _d.Parts[_board.Selection];
            var k = (PartKind)pl.Kind;
            string s = Defs.Part(k).Name + ", " + pl.W + " × " + pl.H + " cells.\n" + BenchModel.PartBlurb[pl.Kind] + "\nPlacement: " + BenchModel.PartRule[pl.Kind] + ".";
            if (_s != null)
            {
                var bp = _s.Parts[pl.Kind];
                s += "\n\nIt adds " + Kit.BenchMoney(bp.Cost) + ", " + bp.Heat.ToString("0.00") + " W of heat and " + bp.Draw.ToString("0.00") + " W of draw" + (bp.Hours < -0.05 ? ", and costs " + (-bp.Hours).ToString("0.0") + " h of stamina" : "") + ".";
            }
            if (_s != null) foreach (var i in _s.B.Issues) if (i.Part == _board.Selection) s += "\n• " + i.Text;
            return s;
        }

        private string PriceWhy()
        {
            if (_s == null) return "";
            return "The bench scores the design against the band its price falls in. " + Defs.BandNames[(int)_s.Band] + " buyers weight the axes their own way and compare you with that band's medians. The Launch screen sets the final price.\n" +
                   (Layout.Touch ? "Tap − or + for $1 (hold to repeat), the outer buttons for $10, or tap the price to type it." : "− and + step $1 (hold to repeat), the outer buttons $10; click the price to type it.");
        }

        private string ToolingWhy()
        {
            if (_s == null || _locked) return "";
            return "Tooling = ($15k + $2k × " + _s.B.PartCount + " parts) × 2% a year since 2000 = " + Game.Money(_s.Tooling) + ", paid when the prototype starts.\n" +
                   "Prototype time = 3 weeks + 1 for each part tier never shipped, + 2 for your very first device = " + _s.ProtoWeeks + " weeks." +
                   (_s.CanAffordTooling ? "" : "\n\nNot enough cash above the overdraft floor right now.");
        }

        private string PrimaryWhy()
        {
            if (_d == null) return "";
            if (_locked) return "Copies this shipped design into a new draft you can edit.";
            if (!_s.B.Legal)
            {
                var lines = new List<string>();
                foreach (var i in _s.B.Issues) if (i.Severity == Severity.Hard) lines.Add("• " + i.Text);
                return "Fix these before you can build it:\n" + string.Join("\n", lines);
            }
            if (!_s.CanAffordTooling) return "Tooling costs " + Game.Money(_s.Tooling) + ", more than you can spend above the overdraft floor.";
            return "Locks the design, pays " + Game.Money(_s.Tooling) + " tooling and builds the prototype in " + _s.ProtoWeeks + " weeks. Then set its price and order a batch on Products.";
        }

        private string UpgradeWhy()
        {
            if (_d == null) return "";
            if (_locked) return "";
            string key = Layout.Touch ? "" : "U: ";
            if (!CanUpgrade()) return key + "every part is already at your best researched tier.";
            var parts = new List<string>();
            if (_d.SocTier < G.S.Tiers[(int)TrackId.Silicon]) parts.Add("SoC to " + Defs.Tier(TrackId.Silicon, G.S.Tiers[(int)TrackId.Silicon]).Name);
            if (_d.RadioTier < G.S.Tiers[(int)TrackId.Radio]) parts.Add("radio to " + Defs.Tier(TrackId.Radio, G.S.Tiers[(int)TrackId.Radio]).Name);
            if (_d.DisplayTier < G.S.Tiers[(int)TrackId.Display]) parts.Add("display to " + Defs.Tier(TrackId.Display, G.S.Tiers[(int)TrackId.Display]).Name);
            if (_d.CellsTier < G.S.Tiers[(int)TrackId.Cells]) parts.Add("cells to " + Defs.ChemistryName(G.S.Tiers[(int)TrackId.Cells]));
            return key + "moves the " + string.Join(", ", parts) + ". It reports what breaks (heat, fit) instead of fixing it for you.";
        }

        private string DiagWhy()
        {
            double max = Bench.MaxDiagonal(_d, _d.DisplayTier);
            return "Screen " + _d.Diagonal.ToString("0.0") + "\" (3:4, " + Bench.ScreenAreaCm2(Math.Max(Defs.MinDiagonal, _d.Diagonal)).ToString("0.0") + " cm²). The largest that fits this face is " + max.ToString("0.0") +
                   "\": width within W − 2 × " + Defs.DisplayBezel(_d.DisplayTier).ToString("0.0") + " mm bezel, height within H − keypad − 14 mm, and at most " + Defs.DisplayMaxDiagonal(_d.DisplayTier).ToString("0.0") + "\" for this display tier.\n" +
                   "More screen means more SCREEN points, but more cost, heat and draw.";
        }

        private string TierWhy(int i)
        {
            if (_d == null) return "";
            var t = TierTracks[i];
            int cur = TierOf(i), max = G.S.Tiers[(int)t];
            var td = Defs.Tier(t, cur);
            string s = TierLabels[i] + ": " + (td != null ? td.Name + ", " + td.Effect : "tier " + cur) + ".";
            if (cur < max) s += "\nYou have researched up to tier " + max + " (" + Defs.Tier(t, max).Name + ").";
            else s += "\nThis is your best. Research " + Defs.Track(t).Name + " for the next tier.";
            s += "\nNewer tiers score more but cost more at first; parts get 14% cheaper each year after launch.";
            return s;
        }

        private string EstimateWhy()
        {
            if (_s == null) return "";
            return "A free focus group's read of the launch rating if it launched today at $" + _d.PlannedPrice.ToString("0") + ": somewhere in " +
                   (_s.EstMid - _s.EstWidth).ToString("0.0") + " to " + (_s.EstMid + _s.EstWidth).ToString("0.0") + ".\n" +
                   "Reviews weigh quality against the band medians, value for money, the weakest axis, missing must-haves and newness. A paid focus group at launch narrows the range.";
        }
    }

    /// <summary>A soft studio spotlight behind the turntable view.</summary>
    public sealed class BenchSpot : Drawn
    {
        public BenchSpot() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            var c = new Vector2(r.center.x, r.center.y - r.height * 0.05f);
            float rad = Mathf.Max(r.width, r.height) * 0.62f;
            for (int i = 0; i < 14; i++)
            {
                float k = 1 - i / 14f;
                Circle(p, c, rad * k, new Color(0.32f, 0.34f, 0.4f, 0.035f));
            }
            // floor line and contact shadow
            var fl = new Rect(r.xMin + r.width * 0.2f, r.yMax - r.height * 0.12f, r.width * 0.6f, 6);
            FillRoundRect(p, fl, 3, new Color(0, 0, 0, 0.35f));
        }
    }

    /// <summary>
    /// A flat front view of the design, used only when the 3D studio is not running (compile checks,
    /// headless tools). In the game the turntable RenderTexture takes its place.
    /// </summary>
    public sealed class BenchShellSketch : Drawn
    {
        private readonly Func<Design> _design;

        public BenchShellSketch(Func<Design> design)
        {
            _design = design;
            pickingMode = PickingMode.Ignore;
            schedule.Execute(Redraw).Every(250);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var d = _design();
            if (d == null) return;
            float s = Mathf.Min(r.width * 0.8f / (float)d.W, r.height * 0.84f / (float)d.H);
            float w = (float)d.W * s, h = (float)d.H * s;
            var body = new Rect(r.center.x - w / 2, r.center.y - h / 2, w, h);
            var shell = Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)];
            FillRoundRect(p, new Rect(body.x + 3, body.y + 5, w, h), w * 0.16f, new Color(0, 0, 0, 0.4f));
            FillRoundRect(p, body, w * 0.16f, shell);
            FillRoundRect(p, new Rect(body.x + 2, body.y + 2, w - 4, h * 0.4f), w * 0.15f, new Color(1, 1, 1, 0.06f));
            double diag = Math.Max(Defs.MinDiagonal, d.Diagonal);
            float sw = (float)Bench.ScreenWidthMm(diag) * s, sh = (float)Bench.ScreenHeightMm(diag) * s;
            var scr = new Rect(body.center.x - sw / 2, body.y + 7 * s, sw, sh);
            FillRoundRect(p, new Rect(scr.x - 3, scr.y - 3, sw + 6, sh + 6), 4, Theme.Hex(0x0B0D10));
            FillRoundRect(p, scr, 2, d.DisplayTier >= 3 ? Theme.Hex(0x23407A) : Theme.Hex(0x6E8F4E));
            float zone = (float)Defs.InputZoneMm[Mathf.Clamp(d.Input, 0, 2)] * s;
            var kp = new Rect(body.x + 4 * s, body.yMax - 5 * s - zone, w - 8 * s, zone);
            int rows = d.Input == 0 ? 5 : 4;
            for (int y = 0; y < rows && d.Input != 2; y++)
                for (int x = 0; x < 3; x++)
                    FillRoundRect(p, new Rect(kp.x + x * kp.width / 3 + 2, kp.y + y * kp.height / rows + 1.5f, kp.width / 3 - 4, kp.height / rows - 3), 3, new Color(0, 0, 0, 0.25f));
        }
    }
}
