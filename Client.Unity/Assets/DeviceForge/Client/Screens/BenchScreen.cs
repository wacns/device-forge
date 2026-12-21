using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Bench (GAME_DESIGN §5, §13.2): design list on the left; the Board with its parts bin and
    /// issue list in the centre; the 3D Shell and chassis controls on the right; the five live gauges,
    /// the must-have checklist and the free estimate along the bottom. Every edit re-evaluates the
    /// design through Core.Bench at once. Session.SelectedDesignId is the design on the bench.
    /// </summary>
    public sealed class BenchScreen : Instrument
    {
        public override string Title { get { return "Bench"; } }

        private Game _g;
        private Design _d;
        private BenchSnap _s;
        private bool _locked;
        private bool _previewDirty = true;
        private bool _xray;

        // header
        private TextField _name;
        private VisualElement _chips;
        private Label _toolingLine;
        private Button _btnAuto, _btnUpgrade, _btnDup, _btnPrimary;
        // left
        private VisualElement _list;
        private Button _btnDelete;
        // centre
        private BenchBin _bin;
        private BenchBoard _board;
        private VisualElement _boardHost, _banner, _empty;
        private Label _bannerText;
        private VisualElement _issues;
        private Label _issuesCount;
        // right
        private VisualElement _controls;
        private VisualElement _viewHost;
        private Button _btnXray;
        private Label _specDims, _specMass, _specColour;
        private readonly List<Kit.BenchSwatch> _swatches = new List<Kit.BenchSwatch>();
        private Slider _sW, _sH, _sT, _sDiag, _sClock;
        private Label _vW, _vH, _vT, _vDiag, _vClock;
        private Kit.BenchSeg _input;
        private readonly Kit.BenchStepper[] _tiers = new Kit.BenchStepper[4];
        private static readonly TrackId[] TierTracks = { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells };
        private static readonly string[] TierLabels = { "SoC", "Radio", "Display", "Cells" };
        private TextField _price;
        private Label _priceBand;
        // bottom
        private BenchGauges _gauges;
        private VisualElement _must;
        private Label _estValue, _estSub, _pipText;
        // drag chip
        private VisualElement _float;
        private Label _floatLabel;

        // ================================================================ build

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Column;
            root.Add(BuildHeader());

            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.marginTop = 14;
            main.style.minHeight = 0;
            main.Add(BuildList());
            main.Add(BuildCentre());
            main.Add(BuildRight());
            root.Add(main);

            _gauges = new BenchGauges();
            _gauges.style.marginTop = 14;
            root.Add(_gauges);
            root.Add(BuildBottom());

            _float = Kit.Chip("", Theme.Amber, true);
            _float.style.position = Position.Absolute;
            _float.pickingMode = PickingMode.Ignore;
            _floatLabel = (Label)_float[0];
        }

        private VisualElement BuildHeader()
        {
            var h = Kit.Row(12);
            h.style.height = 52;
            h.style.flexShrink = 0;
            var icon = new Icon(IconKind.Bench, 28, Theme.Amber);
            h.Add(icon);
            _name = new TextField { isDelayed = true, maxLength = 24 };
            _name.AddToClassList("df-field");
            _name.style.width = 260;
            _name.style.marginLeft = _name.style.marginRight = 0;
            bool styled = false;
            _name.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (styled) return;
                var input = _name.Q("unity-text-input");
                if (input == null) return;
                styled = true;
                input.style.fontSize = 24;
                Fonts.ApplyDisplayBold(input);
                input.style.backgroundColor = new Color(0, 0, 0, 0);
                Kit.Border(input, new Color(0, 0, 0, 0));
            });
            _name.RegisterCallback<FocusInEvent>(_ => { var i = _name.Q("unity-text-input"); if (i != null && !_locked) { i.style.backgroundColor = Theme.Ink; Kit.Border(i, Theme.AmberDeep); } });
            _name.RegisterCallback<FocusOutEvent>(_ => { var i = _name.Q("unity-text-input"); if (i != null) { i.style.backgroundColor = new Color(0, 0, 0, 0); Kit.Border(i, new Color(0, 0, 0, 0)); } });
            _name.RegisterValueChangedCallback(e =>
            {
                if (_d == null || _locked) return;
                string n = (e.newValue ?? "").Trim();
                if (n.Length == 0) { _name.SetValueWithoutNotify(_d.Name); return; }
                _d.Name = n;
                RebuildList();
            });
            Kit.BenchTip(_name, () => _locked ? "Shipped designs keep their name." : "The model name. Click to rename.");
            h.Add(_name);
            _chips = Kit.Row(8);
            h.Add(_chips);
            h.Add(Kit.Spacer());
            _toolingLine = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _toolingLine.style.marginRight = 6;
            Kit.BenchTip(_toolingLine, ToolingWhy);
            h.Add(_toolingLine);
            _btnAuto = Kit.Button("Auto-arrange", AutoArrange, Kit.BtnKind.Normal, true);
            Kit.BenchTip(_btnAuto, () => "A: packs the parts along the top edges and fills the rest with battery. Good, not optimal: a careful hand usually wins two to five cells.");
            h.Add(_btnAuto);
            _btnUpgrade = Kit.Button("Upgrade to current", Upgrade, Kit.BtnKind.Normal, true);
            Kit.BenchTip(_btnUpgrade, UpgradeWhy);
            h.Add(_btnUpgrade);
            _btnDup = Kit.Button("Duplicate", Duplicate, Kit.BtnKind.Normal, true);
            Kit.BenchTip(_btnDup, () => "Ctrl+D: copies this design into a new draft. The copy is marked as its successor.");
            h.Add(_btnDup);
            _btnPrimary = Kit.Button("Start prototype", Primary, Kit.BtnKind.Primary);
            _btnPrimary.style.minWidth = 190;
            Kit.BenchTip(_btnPrimary, PrimaryWhy);
            h.Add(_btnPrimary);
            return h;
        }

        private VisualElement BuildList()
        {
            var card = Kit.Card(12);
            card.style.width = 214;
            card.style.flexShrink = 0;
            card.style.marginRight = 14;
            var head = Kit.Row(6);
            head.Add(Kit.Caps("Designs"));
            head.Add(Kit.Spacer());
            card.Add(head);
            var scroll = Kit.Scroll();
            scroll.style.marginTop = 8;
            _list = scroll.contentContainer;
            card.Add(scroll);

            card.Add(Kit.Divider());
            card.Add(Kit.Caps("New from preset"));
            var presets = Kit.Col(6);
            presets.style.marginTop = 8;
            for (int i = 0; i < BenchModel.PresetNames.Length; i++)
            {
                int idx = i;
                var b = Kit.Button(BenchModel.PresetNames[i], () => NewFromPreset(idx), Kit.BtnKind.Normal, true);
                b.style.justifyContent = Justify.FlexStart;
                var plus = new Icon(IconKind.Plus, 16, Theme.Amber);
                plus.style.marginRight = 8;
                b.Insert(0, plus);
                Kit.BenchTip(b, () => BenchModel.PresetBlurbs[idx] + "\nStarts a new draft with your best researched parts.");
                presets.Add(b);
            }
            card.Add(presets);
            var row = Kit.Row(6);
            row.style.marginTop = 10;
            var dup = Kit.Button("Duplicate", Duplicate, Kit.BtnKind.Ghost, true);
            dup.style.flexGrow = 1;
            row.Add(dup);
            _btnDelete = Kit.Button("Delete", DeleteAsk, Kit.BtnKind.Danger, true);
            _btnDelete.style.flexGrow = 1;
            Kit.BenchTip(_btnDelete, () => _locked ? "Shipped designs cannot be deleted." : "Deletes this draft. Shipped designs stay.");
            row.Add(_btnDelete);
            card.Add(row);
            return card;
        }

        private VisualElement BuildCentre()
        {
            var card = Kit.Card(14);
            card.style.flexGrow = 1;
            card.style.flexDirection = FlexDirection.Row;
            card.style.marginRight = 14;
            card.style.minWidth = 0;

            _bin = new BenchBin();
            _bin.BeginDrag = (k, e) => { _board.BeginExternalDrag(k, e.pointerId, e.position); };
            _bin.BatteryTool = () => { _board.ToggleBatteryTool(); RefreshBinOnly(); };
            card.Add(_bin);

            _boardHost = new VisualElement();
            _boardHost.style.flexGrow = 1;
            _boardHost.style.marginLeft = 12; _boardHost.style.marginRight = 12;
            _boardHost.style.backgroundColor = Theme.Hex(0x14181D);
            Kit.Radius(_boardHost, 10);
            _boardHost.style.overflow = Overflow.Hidden;
            var boardHead = Kit.Row(8);
            boardHead.style.position = Position.Absolute;
            boardHead.style.left = 12; boardHead.style.top = 10;
            boardHead.Add(Kit.Caps("Board"));
            boardHead.Add(Kit.Text("top view, true scale", 11, Theme.TextFaint));
            _board = new BenchBoard();
            _board.MiniPicks = new List<int>();
            _board.Eval = d => G.Evaluate(d);
            _board.Edited += OnBoardEdited;
            _board.SelectionChanged += RefreshBinOnly;
            _board.Float = ShowFloat;
            _boardHost.Add(_board);
            _boardHost.Add(boardHead);

            _banner = Kit.Row(12);
            _banner.style.position = Position.Absolute;
            _banner.style.left = 12; _banner.style.right = 12; _banner.style.bottom = 30;
            _banner.style.backgroundColor = new Color(0.137f, 0.161f, 0.2f, 0.94f);
            Kit.Radius(_banner, 10);
            Kit.Border(_banner, Theme.Hairline);
            Kit.Pad(_banner, 10);
            _banner.Add(new Icon(IconKind.Check, 20, Theme.Lime));
            _bannerText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _bannerText.style.flexShrink = 1;
            _bannerText.style.flexGrow = 1;
            _banner.Add(_bannerText);
            _banner.Add(Kit.Button("Duplicate to edit", Duplicate, Kit.BtnKind.Primary, true));
            _banner.style.display = DisplayStyle.None;
            _boardHost.Add(_banner);

            _empty = Kit.Col(10);
            _empty.style.position = Position.Absolute;
            _empty.style.left = 0; _empty.style.right = 0; _empty.style.top = 0; _empty.style.bottom = 0;
            _empty.style.alignItems = Align.Center; _empty.style.justifyContent = Justify.Center;
            _empty.Add(Kit.Display("No designs on the bench", Theme.FsBig, Theme.TextDim));
            _empty.Add(Kit.Text("Start one from a preset on the left.", Theme.FsSmall, Theme.TextFaint));
            _empty.style.display = DisplayStyle.None;
            _boardHost.Add(_empty);
            card.Add(_boardHost);

            var issues = new VisualElement();
            issues.style.width = 236;
            issues.style.flexShrink = 0;
            var ih = Kit.Row(8);
            ih.Add(Kit.Caps("Issues"));
            ih.Add(Kit.Spacer());
            _issuesCount = Kit.Display("", 11, Theme.TextDim);
            ih.Add(_issuesCount);
            ih.style.marginBottom = 8;
            issues.Add(ih);
            var iscroll = Kit.Scroll();
            _issues = iscroll.contentContainer;
            issues.Add(iscroll);
            card.Add(issues);
            return card;
        }

        private VisualElement BuildRight()
        {
            var card = Kit.Card(14);
            card.style.width = 444;
            card.style.flexShrink = 0;

            var head = Kit.Row(8);
            head.Add(Kit.Caps("Shell"));
            head.Add(Kit.Text("the outside, turning", 11, Theme.TextFaint));
            head.Add(Kit.Spacer());
            _btnXray = Kit.Button("X-ray", ToggleXray, Kit.BtnKind.Normal, true);
            Kit.BenchTip(_btnXray, () => "X: fades the shell to 15% so you can see the board inside.");
            head.Add(_btnXray);
            card.Add(head);

            var top = Kit.Row(14, Align.FlexStart);
            top.style.marginTop = 8;
            top.style.flexShrink = 0;   // the controls below scroll; the turntable keeps its full height
            _viewHost = new VisualElement();
            _viewHost.style.width = 224; _viewHost.style.height = 224;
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
            _viewHost.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                lastX = e.position.x;
                _viewHost.CapturePointer(e.pointerId);
                if (e.clickCount == 2 && GameApp.I != null && GameApp.I.Preview != null) GameApp.I.Preview.FaceFront();
            });
            _viewHost.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!_viewHost.HasPointerCapture(e.pointerId)) return;
                var pv = GameApp.I != null ? GameApp.I.Preview : null;
                if (pv != null) pv.AddYaw((e.position.x - lastX) * 0.6f);
                lastX = e.position.x;
            });
            _viewHost.RegisterCallback<PointerUpEvent>(e => { if (_viewHost.HasPointerCapture(e.pointerId)) _viewHost.ReleasePointer(e.pointerId); });
            Kit.BenchTip(_viewHost, () => "Drag to turn it. Double-click to face it front on. X for x-ray.");
            top.Add(_viewHost);

            var spec = new VisualElement();
            spec.style.flexGrow = 1;
            spec.Add(Kit.Caps("Body"));
            _specDims = Kit.Display("", Theme.Fs, Theme.Text, true);
            _specDims.style.marginTop = 2;
            spec.Add(_specDims);
            _specMass = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            spec.Add(_specMass);
            var colourHead = Kit.Row(6);
            colourHead.style.marginTop = 14;
            colourHead.Add(Kit.Caps("Colour"));
            _specColour = Kit.Display("", Theme.FsTiny, Theme.Text);
            colourHead.Add(_specColour);
            spec.Add(colourHead);
            var sw = new VisualElement();
            sw.style.flexDirection = FlexDirection.Row;
            sw.style.flexWrap = Wrap.Wrap;
            sw.style.marginTop = 6;
            for (int i = 0; i < Theme.Shells.Length; i++)
            {
                int idx = i;
                var s = new Kit.BenchSwatch(Theme.Shells[i], 22, () => SetColour(idx));
                Kit.BenchTip(s, () => Theme.ShellNames[idx] + " (cosmetic)");
                _swatches.Add(s);
                sw.Add(s);
            }
            spec.Add(sw);
            top.Add(spec);
            card.Add(top);

            var scroll = Kit.Scroll();
            scroll.style.marginTop = 10;
            _controls = scroll.contentContainer;
            BuildControls(_controls);
            card.Add(scroll);
            return card;
        }

        private void BuildControls(VisualElement c)
        {
            c.Add(Kit.Caps("Planned price"));
            var pr = Kit.Row(8);
            pr.style.marginTop = 6;
            var minus = Kit.Button("−", () => NudgePrice(-1), Kit.BtnKind.Normal, true);
            minus.style.width = 36;
            pr.Add(minus);
            _price = new TextField { isDelayed = true, maxLength = 6 };
            _price.AddToClassList("df-field");
            _price.style.width = 90;
            _price.style.marginLeft = _price.style.marginRight = 0;
            _price.RegisterValueChangedCallback(e =>
            {
                if (_d == null || _locked) return;
                double v;
                string t = (e.newValue ?? "").Replace("$", "").Trim();
                if (!double.TryParse(t, out v)) { _price.SetValueWithoutNotify("$" + _d.PlannedPrice.ToString("0")); return; }
                Edit(() => _d.PlannedPrice = Math.Max(19, Math.Min(2999, Math.Round(v))));
                _price.SetValueWithoutNotify("$" + _d.PlannedPrice.ToString("0"));
            });
            pr.Add(_price);
            var plus = Kit.Button("+", () => NudgePrice(+1), Kit.BtnKind.Normal, true);
            plus.style.width = 36;
            pr.Add(plus);
            _priceBand = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _priceBand.style.flexShrink = 1;
            pr.Add(_priceBand);
            Kit.BenchTip(pr, () => _s == null ? "" : "The bench scores the design against the band its price falls in. " + Defs.BandNames[(int)_s.Band] + " buyers weight the axes their own way and compare you with that band's medians. The Launch screen sets the final price.");
            c.Add(pr);
            c.Add(Kit.Fixed(-1, 12));
            c.Add(Kit.Caps("Chassis"));
            c.Add(SliderRow("Width", out _sW, out _vW, v => Chassis(() => _d.W = Mathf.Round(v)), () => "Width " + _d.W.ToString("0") + " mm. Board columns = floor((W − 6) ÷ 8) = " + Bench.Cols(_d) + ". Wider means more cells and more cooling surface, but more mass and shell cost. Assembly research lowers the minimum by 2 mm a tier."));
            c.Add(SliderRow("Height", out _sH, out _vH, v => Chassis(() => _d.H = Mathf.Round(v)), () => "Height " + _d.H.ToString("0") + " mm. Board rows = floor((H − 10 − keypad) ÷ 8) = " + Bench.Rows(_d) + ". Assembly research raises the maximum by 5 mm a tier."));
            c.Add(SliderRow("Thick", out _sT, out _vT, v => Chassis(() => _d.T = Mathf.Round(v * 2) / 2f), () => "Thickness " + _d.T.ToString("0.0") + " mm. The battery is T − 5 mm deep, and a thicker body cools better, but BUILD drops 4% per mm over the " + Defs.TRef(G.Year).ToString("0") + " mm reference."));
            var inputRow = Kit.Row(10);
            inputRow.style.marginTop = 8;
            var il = Kit.Caps("Input");
            il.style.width = 64;
            inputRow.Add(il);
            _input = new Kit.BenchSeg(Defs.InputNames, i => Chassis(() => _d.Input = i));
            _input.style.flexGrow = 1;
            for (int i = 0; i < Defs.InputNames.Length; i++)
            {
                int idx = i;
                Kit.BenchTip(_input.Item(i), () => Defs.InputNames[idx] + ": a " + Defs.InputZoneMm[idx].ToString("0") + " mm zone at the bottom of the front. " +
                    (Defs.InputAssemblyTier[idx] > G.S.Tiers[(int)TrackId.Assembly] ? "Needs Assembly tier " + Defs.InputAssemblyTier[idx] + " (" + Defs.Tier(TrackId.Assembly, Defs.InputAssemblyTier[idx]).Name + ")." : "A smaller zone leaves more rows for the board."));
            }
            inputRow.Add(_input);
            c.Add(inputRow);

            var gap = Kit.Fixed(-1, 12);
            c.Add(gap);
            c.Add(Kit.Caps("Screen and silicon"));
            c.Add(SliderRow("Screen", out _sDiag, out _vDiag, v => Chassis(() => _d.Diagonal = Math.Round(v * 10) / 10.0), DiagWhy));
            c.Add(SliderRow("Clock", out _sClock, out _vClock, v => Edit(() => _d.Clock = Math.Round(v) / 100.0), () => "SoC clock " + (_d.Clock * 100).ToString("0") + "% of its rating. Core PERF scales with the clock, heat with its square and draw with its power 1.5. Cost does not change."));

            var gap2 = Kit.Fixed(-1, 12);
            c.Add(gap2);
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
                l.style.fontSize = 11;
                l.style.marginBottom = 3;
                cell.Add(l);
                _tiers[i] = new Kit.BenchStepper(() => StepTier(idx, -1), () => StepTier(idx, +1));
                Kit.BenchTip(_tiers[i], () => TierWhy(idx));
                cell.Add(_tiers[i]);
                grid.Add(cell);
            }
            c.Add(grid);

        }

        private VisualElement SliderRow(string label, out Slider slider, out Label value, Action<float> onChange, Func<string> tip)
        {
            var row = Kit.Row(10);
            row.style.height = 32;
            var l = Kit.Caps(label);
            l.style.width = 64;
            row.Add(l);
            var s = Kit.Slider(0, 1, 0, null);
            Label v = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            v.style.width = 66;
            v.style.unityTextAlign = TextAnchor.MiddleRight;
            s.RegisterValueChangedCallback(e =>
            {
                if (_d == null || _locked) return;
                int before = DesignHash();
                onChange(e.newValue);
                if (DesignHash() != before) Sfx.Tick(0.8f + 0.6f * Mathf.InverseLerp(s.lowValue, s.highValue, e.newValue));
            });
            row.Add(s);
            row.Add(v);
            Kit.BenchTip(row, () => _d == null ? "" : tip());
            slider = s; value = v;
            return row;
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

        private VisualElement BuildBottom()
        {
            var row = Kit.Row(14);
            row.style.height = 50;
            row.style.marginTop = 12;
            row.style.flexShrink = 0;

            var must = Kit.Card(10);
            must.style.flexDirection = FlexDirection.Row;
            must.style.alignItems = Align.Center;
            must.style.flexShrink = 0;
            must.style.paddingLeft = 14;
            _must = must;
            row.Add(must);

            var pip = Kit.Card(10);
            pip.style.flexDirection = FlexDirection.Row;
            pip.style.alignItems = Align.Center;
            pip.style.flexGrow = 1;
            pip.style.minWidth = 0;
            pip.Add(new BenchArt.PipGlyph(26));
            _pipText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _pipText.style.marginLeft = 10;
            _pipText.style.flexShrink = 1;
            _pipText.style.whiteSpace = WhiteSpace.NoWrap;
            _pipText.style.overflow = Overflow.Hidden;
            _pipText.style.textOverflow = TextOverflow.Ellipsis;
            pip.Add(_pipText);
            Kit.BenchTip(pip, () => "Pip, the founder's old multimeter, says what it sees on the bench.\n\n" + _pipText.text);
            row.Add(pip);

            var est = Kit.Card(10);
            est.style.flexDirection = FlexDirection.Row;
            est.style.alignItems = Align.Center;
            est.style.flexShrink = 0;
            est.style.paddingLeft = 14;
            est.Add(Kit.Caps("Estimate"));
            _estValue = Kit.Display("", 22, Theme.Text, true);
            _estValue.style.marginLeft = 12;
            est.Add(_estValue);
            _estSub = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _estSub.style.marginLeft = 10;
            _estSub.style.flexShrink = 1;
            est.Add(_estSub);
            Kit.BenchTip(est, EstimateWhy);
            row.Add(est);
            return row;
        }

        // ================================================================ refresh

        public override void OnShow()
        {
            _previewDirty = true;
        }

        public override void OnHide()
        {
            _board?.CancelDrag();
            ShowFloat(Vector2.zero, "", true, false);
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) pv.XRay = false;
        }

        public override void Refresh()
        {
            if (G == null) return;
            if (_g != G) { _g = G; _d = null; }
            ResolveDesign();
            RebuildList();
            bool has = _d != null;
            _empty.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            _board.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            if (!has) { SetEnabledAll(false); return; }
            Reevaluate();
        }

        private void ResolveDesign()
        {
            Design d = Session.SelectedDesignId >= 0 ? G.DesignById(Session.SelectedDesignId) : null;
            if (d == null || d.Owner >= 0)
            {
                d = null;
                foreach (var x in G.S.Designs) if (x.Owner < 0) { d = x; break; }
            }
            if (d != _d) { _d = d; _previewDirty = true; }
            Session.SelectedDesignId = d != null ? d.Id : -1;
            _locked = d != null && d.Locked;
        }

        private void SetEnabledAll(bool on)
        {
            _controls.SetEnabled(on);
            _btnAuto.SetEnabled(on); _btnUpgrade.SetEnabled(on); _btnDup.SetEnabled(on); _btnPrimary.SetEnabled(on);
            _name.SetEnabled(on);
        }

        /// <summary>Evaluates the design and pushes the result to every panel (well under a frame).</summary>
        private void Reevaluate()
        {
            if (_d == null || G == null) return;
            _locked = _d.Locked;
            _board.MiniPicks = G.S.MiniPicks;
            _s = BenchModel.Snap(G, _d);
            _board.SetResult(_d, _s.B, _locked);
            RefreshBinOnly();
            _gauges.Set(_s);
            RefreshHeader();
            RefreshControls();
            RefreshIssues();
            RefreshBottom();
            UpdateListRow();
            _previewDirty = true;
        }

        private void RefreshBinOnly()
        {
            if (_s == null) return;
            _bin.Set(_s, _locked, _board.BatteryTool);
        }

        private void RefreshHeader()
        {
            SetEnabledAll(true);
            if (!Focused(_name)) _name.SetValueWithoutNotify(_d.Name);
            _name.isReadOnly = _locked;
            _chips.Clear();
            Color sc;
            string status = BenchModel.Status(G, _d, out sc);
            _chips.Add(Kit.Chip(status.ToUpperInvariant(), sc));
            var band = Kit.Chip(Defs.BandNames[(int)_s.Band].ToUpperInvariant() + "  ·  $" + _d.PlannedPrice.ToString("0"), Theme.TextDim);
            Kit.BenchTip(band, () => "Scored against the " + Defs.BandNames[(int)_s.Band] + " band because the planned price is $" + _d.PlannedPrice.ToString("0") + ".");
            _chips.Add(band);
            if (_s.B.Legal) _chips.Add(Kit.Chip("LEGAL", Theme.Lime));
            else
            {
                int hard = 0;
                foreach (var i in _s.B.Issues) if (i.Severity == Severity.Hard) hard++;
                _chips.Add(Kit.Chip(hard + (hard == 1 ? " BLOCKER" : " BLOCKERS"), Theme.Red));
            }

            _btnAuto.SetEnabled(!_locked);
            _btnUpgrade.SetEnabled(!_locked && CanUpgrade());
            _btnDup.SetEnabled(true);
            _btnDelete.SetEnabled(!_locked);
            if (_locked)
            {
                _btnPrimary.text = "Duplicate to edit";
                _btnPrimary.SetEnabled(true);
                _toolingLine.text = "";
                var p = BenchModel.ProductOf(G, _d);
                string lst = BenchModel.Status(G, _d, out sc);
                _bannerText.text = lst == "Prototype" || lst == "Ready"
                    ? "The " + _d.Name + " is " + (lst == "Prototype" ? "in prototyping" : "tooled and ready") + ", so this bench is frozen. Duplicate it to try changes."
                    : "The " + _d.Name + " has shipped" + (p != null ? " (" + lst.ToLowerInvariant() + ")" : "") + ", so this bench is frozen. Duplicate it to start the next model.";
                _banner.style.display = DisplayStyle.Flex;
            }
            else
            {
                _btnPrimary.text = "Start prototype";
                _btnPrimary.SetEnabled(_s.B.Legal && _s.CanAffordTooling);
                _toolingLine.text = "Tooling " + Game.Money(_s.Tooling) + "  ·  " + _s.ProtoWeeks + " weeks";
                _toolingLine.style.color = _s.CanAffordTooling ? Theme.TextDim : Theme.Red;
                _banner.style.display = DisplayStyle.None;
            }
            _btnXray.EnableInClassList("df-btn--selected", _xray);
        }

        private static bool Focused(VisualElement e)
        {
            var f = e.panel?.focusController?.focusedElement as VisualElement;
            return f != null && (f == e || e.Contains(f));
        }

        private bool CanUpgrade()
        {
            return _d.SocTier < G.S.Tiers[(int)TrackId.Silicon] || _d.RadioTier < G.S.Tiers[(int)TrackId.Radio] ||
                   _d.DisplayTier < G.S.Tiers[(int)TrackId.Display] || _d.CellsTier < G.S.Tiers[(int)TrackId.Cells];
        }

        private void RefreshControls()
        {
            _controls.SetEnabled(!_locked);
            int asm = G.S.Tiers[(int)TrackId.Assembly];
            SetSlider(_sW, (float)Math.Min(Defs.WMin(asm), _d.W), (float)Math.Max(Defs.WMax, _d.W), (float)_d.W);
            SetSlider(_sH, (float)Math.Min(Defs.HMin, _d.H), (float)Math.Max(Defs.HMaxCap(asm), _d.H), (float)_d.H);
            SetSlider(_sT, (float)Math.Min(Defs.TMin(asm), _d.T), (float)Math.Max(Defs.TMax, _d.T), (float)_d.T);
            _vW.text = _d.W.ToString("0") + " mm";
            _vH.text = _d.H.ToString("0") + " mm";
            _vT.text = _d.T.ToString("0.0") + " mm";
            double maxD = Bench.MaxDiagonal(_d, _d.DisplayTier);
            SetSlider(_sDiag, (float)Defs.MinDiagonal, (float)Math.Max(Defs.MinDiagonal + 0.1, Math.Max(maxD, _d.Diagonal)), (float)_d.Diagonal);
            _vDiag.text = _d.Diagonal.ToString("0.0") + "\"";
            _vDiag.style.color = _d.Diagonal > maxD + 1e-9 ? Theme.Red : Theme.Text;
            SetSlider(_sClock, (float)(Defs.MinClock * 100), (float)(Defs.MaxClock * 100), (float)(_d.Clock * 100));
            _vClock.text = (_d.Clock * 100).ToString("0") + "%";
            _vClock.style.color = _s.B.ThrottleFactor < 1 ? Theme.Warn : Theme.Text;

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

            if (!Focused(_price)) _price.SetValueWithoutNotify("$" + _d.PlannedPrice.ToString("0"));
            var band = _s.Band;
            double lo = Market.Lo(band, G.Year), hi = Market.Hi(band, G.Year), rf = Market.Ref(band, G.Year);
            _priceBand.text = Defs.BandNames[(int)band] + "  " + (double.IsInfinity(hi) ? "$" + lo.ToString("0") + "+" : "$" + lo.ToString("0") + "–" + Math.Ceiling(hi).ToString("0")) + "  ·  ref $" + rf.ToString("0");

            _specDims.text = _d.W.ToString("0") + " × " + _d.H.ToString("0") + " × " + _d.T.ToString("0.#") + " mm";
            _specMass.text = _s.B.Mass.ToString("0") + " g  ·  " + _s.B.Surface.ToString("0") + " cm² of shell";
            int col = Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1);
            _specColour.text = Theme.ShellNames[col];
            for (int i = 0; i < _swatches.Count; i++) { _swatches[i].SetSelected(i == col); _swatches[i].SetEnabled(!_locked); }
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
            _issuesCount.text = hard > 0 ? hard + " TO FIX" : soft > 0 ? soft + " TO WATCH" : "ALL CLEAR";
            _issuesCount.style.color = hard > 0 ? Theme.Red : soft > 0 ? Theme.Warn : Theme.Lime;
            if (list.Count == 0)
            {
                var ok = Kit.Text("Nothing to fix. Every rule passes.", Theme.FsSmall, Theme.TextDim);
                _issues.Add(ok);
                return;
            }
            foreach (var issue in list)
            {
                var it = issue;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.alignItems = Align.FlexStart;
                row.style.paddingLeft = row.style.paddingRight = 8;
                row.style.paddingTop = row.style.paddingBottom = 7;
                row.style.marginBottom = 4;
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
                ic.style.marginTop = 2;
                row.Add(ic);
                var t = Kit.Text(it.Text, Theme.FsTiny, it.Severity == Severity.Info ? Theme.TextDim : Theme.Text);
                t.style.marginLeft = 8; t.style.flexShrink = 1;
                row.Add(t);
                string sev = it.Severity == Severity.Hard ? "Must fix: the design cannot ship like this." : it.Severity == Severity.Soft ? "A penalty, not a blocker." : it.Severity == Severity.Bonus ? "A bonus you are earning." : "For information.";
                Kit.BenchTip(row, () => sev + (it.Part >= 0 ? " Click to find the part." : ""));
                if (it.Part >= 0) row.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); _board.FlashPart(it.Part); RefreshBinOnly(); });
                _issues.Add(row);
            }
        }

        private void RefreshBottom()
        {
            // must-haves (§4.2): dated checklist for the band
            _must.Clear();
            var cap = Kit.Caps("Must-haves  ·  " + Defs.BandNames[(int)_s.Band]);
            cap.style.marginRight = 12;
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
                    chip = Kit.Chip(m.Name + "  from " + m.Year, soon ? Theme.Warn : Theme.TextFaint);
                    var mm = m;
                    Kit.BenchTip(chip, () => "From " + mm.Year + ", " + Defs.BandNames[(int)_s.Band] + " buyers will expect: " + mm.Name + ". Without it, reviews take 0.6 off." + (mm.Met(_d, _s.B) ? " This design already has it." : ""));
                }
                chip.style.marginRight = 8;
                _must.Add(chip);
                shown++;
            }
            if (shown == 0) _must.Add(Kit.Text("None expected in this band yet.", Theme.FsSmall, Theme.TextDim));
            var upcoming = Rating.Upcoming(_s.Band, G.Year);
            if (upcoming.Count > 0)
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
                row.style.paddingLeft = 10; row.style.paddingRight = 8; row.style.paddingTop = 8; row.style.paddingBottom = 8;
                row.style.marginBottom = 4;
                row.style.borderLeftWidth = 3;
                row.style.borderLeftColor = sel ? Theme.Amber : new Color(0, 0, 0, 0);
                if (sel) row.style.backgroundColor = Theme.Raised;
                var top = Kit.Row(8);
                top.Add(Kit.Dot(Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)], 10));
                var n = Kit.Display(d.Name, Theme.FsSmall, sel ? Theme.Text : Theme.TextDim, sel);
                n.style.flexGrow = 1; n.style.flexShrink = 1;
                n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden; n.style.textOverflow = TextOverflow.Ellipsis;
                top.Add(n);
                Color sc;
                string st = BenchModel.Status(G, d, out sc);
                var stl = Kit.Display(st.ToUpperInvariant(), 10, sc);
                top.Add(stl);
                row.Add(top);
                var sub = Kit.Display(ListSub(d, meds), 11, Theme.TextFaint);
                sub.name = "sub";
                sub.style.marginTop = 3;
                sub.style.marginLeft = 18;
                row.Add(sub);
                row.userData = d.Id;
                row.RegisterCallback<ClickEvent>(_ => Select(dd));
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
            Sfx.Click();
            Session.SelectedDesignId = d.Id;
            _d = null;
            Refresh();
            Tween.FadeIn(_boardHost, 0.18f);
        }

        // ================================================================ edits

        private void OnBoardEdited(string reason)
        {
            Reevaluate();
        }

        private void Edit(Action change)
        {
            if (_d == null || _locked) return;
            change();
            Reevaluate();
        }

        /// <summary>A chassis change: parts that now hang off the board slide back where they fit, and the screen shrinks to fit.</summary>
        private void Chassis(Action change)
        {
            if (_d == null || _locked) return;
            double oldMax = Bench.MaxDiagonal(_d, _d.DisplayTier);
            bool fitted = _d.Diagonal <= oldMax + 1e-9;
            change();
            BenchModel.ClampIntoBoard(_d);
            double max = Bench.MaxDiagonal(_d, _d.DisplayTier);
            if (fitted && _d.Diagonal > max) _d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Floor(max * 10) / 10.0);
            Reevaluate();
        }

        private void StepTier(int i, int dir)
        {
            if (_d == null || _locked) return;
            var t = TierTracks[i];
            int v = Mathf.Clamp(TierOf(i) + dir, 1, G.S.Tiers[(int)t]);
            Chassis(() =>
            {
                switch (i) { case 0: _d.SocTier = v; break; case 1: _d.RadioTier = v; break; case 2: _d.DisplayTier = v; break; default: _d.CellsTier = v; break; }
            });
            Sfx.Tick(1f + 0.1f * v);
        }

        private void SetColour(int i)
        {
            if (_d == null || _locked) return;
            _d.ShellColor = i;
            Reevaluate();
            RebuildList();
        }

        private void NudgePrice(int dir)
        {
            if (_d == null || _locked) return;
            double step = _d.PlannedPrice >= 300 ? 10 : 5;
            Edit(() => _d.PlannedPrice = Math.Max(19, Math.Min(2999, Math.Round((_d.PlannedPrice + dir * step) / step) * step)));
        }

        private void AutoArrange()
        {
            if (_d == null || _locked) return;
            int before = _s != null ? _s.B.BatteryCells : 0;
            bool ok = Bench.AutoArrange(_d, G.Tech());
            _board.Selection = -1;
            Reevaluate();
            Sfx.Place();
            int after = _s.B.BatteryCells;
            if (!ok) Shell.Toast("Auto-arrange could not fit every part on this board. Make the body bigger or take a part off.", Theme.Warn, IconKind.Warn);
            else Shell.Toast("Auto-arranged: battery " + before + " to " + after + " cells, " + _s.B.DeadCells + " dead.", Theme.Teal, IconKind.Bench);
        }

        private void Upgrade()
        {
            if (_d == null || _locked) return;
            if (!CanUpgrade()) { Shell.Toast("Already on the best parts you have researched.", Theme.TextDim, IconKind.Check); return; }
            var notes = G.UpgradeToCurrent(_d);
            BenchModel.ClampIntoBoard(_d);
            Reevaluate();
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
            Session.Changed();
            Shell.Toast("New " + BenchModel.PresetNames[i] + " draft: the " + d.Name + "." + (notes.Count > 0 ? " Check: " + string.Join("; ", notes) + "." : ""), Theme.Amber, IconKind.Plus);
        }

        private void DeleteAsk()
        {
            if (_d == null || _locked) return;
            var d = _d;
            var col = Kit.Col(14);
            col.Add(Kit.Title("Delete the " + d.Name + "?"));
            col.Add(Kit.Text("This draft has not been built, so nothing else is lost. It cannot be undone.", Theme.Fs, Theme.TextDim));
            var row = Kit.Row(10);
            row.style.justifyContent = Justify.FlexEnd;
            VisualElement card = null;
            row.Add(Kit.Button("Keep it", () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Button("Delete draft", () =>
            {
                Shell.CloseModal(card);
                G.DeleteDesign(d.Id);
                Session.SelectedDesignId = -1;
                _d = null;
                Sfx.Whoosh();
                Session.Changed();
            }, Kit.BtnKind.Danger));
            col.Add(row);
            card = Shell.OpenModal(col, 520);
        }

        private void Primary()
        {
            if (_d == null) return;
            if (_locked) { Duplicate(); return; }
            ConfirmPrototype();
        }

        private void ConfirmPrototype()
        {
            if (!_s.B.Legal) { Sfx.Error(); Tween.Shake(_btnPrimary); return; }
            var d = _d;
            var s = _s;
            var col = Kit.Col(12);
            col.Add(Kit.Caps("Prototype", Theme.Amber));
            col.Add(Kit.Title("Build the " + d.Name + "?"));
            col.Add(Kit.Text("The design locks and the contract maker tools up. You can still set the final price at launch.", Theme.Fs, Theme.TextDim));
            var grid = Kit.Row(28, Align.FlexStart);
            grid.style.marginTop = 6;
            grid.Add(Kit.Stat("Tooling now", Game.Money(s.Tooling), Theme.Amber));
            grid.Add(Kit.Stat("Ready in", s.ProtoWeeks + " weeks"));
            grid.Add(Kit.Stat("Unit cost", Kit.BenchMoney(s.B.UnitCost)));
            grid.Add(Kit.Stat("Score index", s.Score.ToString("0")));
            grid.Add(Kit.Stat("Estimate", s.EstMid.ToString("0.0") + " ± " + s.EstWidth.ToString("0.0"), Theme.RatingColor(s.EstMid)));
            col.Add(grid);
            col.Add(Kit.Text("Ready around " + Game.DateString(G.S.Week + s.ProtoWeeks) + ". Tooling is $15k plus $2k for each of its " + s.B.PartCount + " parts.", Theme.FsSmall, Theme.TextFaint));
            var row = Kit.Row(10);
            row.style.justifyContent = Justify.FlexEnd;
            row.style.marginTop = 8;
            VisualElement card = null;
            row.Add(Kit.Button("Not yet", () => Shell.CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Button("Start prototype", () =>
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
            col.Add(row);
            card = Shell.OpenModal(col, 760);
        }

        private void ToggleXray()
        {
            _xray = !_xray;
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) pv.XRay = _xray;
            _btnXray.EnableInClassList("df-btn--selected", _xray);
        }

        // ================================================================ frame

        public override void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _gauges?.Step(dt);
            _board?.Tick(dt);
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
            if (Focused(_name) || Focused(_price) || Root.panel.focusController?.focusedElement is TextField) return;
            bool ctrl = kb.ctrlKey.isPressed;
            if (ctrl && kb.dKey.wasPressedThisFrame) { Duplicate(); return; }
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
            _float.style.left = world.x + 14;
            _float.style.top = world.y + 10;
        }

        // ================================================================ words

        private string PipLine()
        {
            if (_d == null) return "";
            var b = _s.B;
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
            if (!soc) return "No SoC, no brain. Drag one in from the bin.";
            if (b.BatW == 0 || b.BatteryCells < Defs.MinBatteryCells) return "No room for a battery. Press B, then click a free cell.";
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
            if (!CanUpgrade()) return "U: every part is already at your best researched tier.";
            var parts = new List<string>();
            if (_d.SocTier < G.S.Tiers[(int)TrackId.Silicon]) parts.Add("SoC to " + Defs.Tier(TrackId.Silicon, G.S.Tiers[(int)TrackId.Silicon]).Name);
            if (_d.RadioTier < G.S.Tiers[(int)TrackId.Radio]) parts.Add("radio to " + Defs.Tier(TrackId.Radio, G.S.Tiers[(int)TrackId.Radio]).Name);
            if (_d.DisplayTier < G.S.Tiers[(int)TrackId.Display]) parts.Add("display to " + Defs.Tier(TrackId.Display, G.S.Tiers[(int)TrackId.Display]).Name);
            if (_d.CellsTier < G.S.Tiers[(int)TrackId.Cells]) parts.Add("cells to " + Defs.ChemistryName(G.S.Tiers[(int)TrackId.Cells]));
            return "U: moves the " + string.Join(", ", parts) + ". It reports what breaks (heat, fit) instead of fixing it for you.";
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
