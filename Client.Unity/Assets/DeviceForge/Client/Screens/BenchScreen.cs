using System;
using System.Collections.Generic;
using System.Diagnostics;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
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
    /// The Bench (docs/VISUAL.md §3.2, docs/LAYOUT.md §4.2): the phone lying open as pictures, a shelf of part tiles, six
    /// gauges, and pages for the body and its shape, the spec sheet, what is left to fix and the other models. Every edit re-evaluates the
    /// design through Core.Bench at once and pushes the result to every gauge (timed: see <see cref="LastEditMs"/>).
    /// Session.SelectedDesignId is the design on the bench.
    ///
    /// Three frames, chosen in Build from the instrument area (Layout.UseCompactFrame) and re-checked on every resize:
    /// - Compact: header, gauges, the board on its side, and a panel with five picture tabs (Parts, Body, Specs, Check, Models).
    /// - Regular: the board and the pages side by side, the parts shelf along the bottom.
    /// - Wide: the same, with the models in their own column.
    ///
    /// Files: Bench/BenchFrames.cs (frames, header, pages), Bench/BenchSpecs.cs (the spec sheet), Bench/BenchLine.cs (one line:
    /// its generations and upgrades; the extras), Bench/BenchShapes.cs (keypad, touch, fold), Bench/BenchSheets.cs (a part's sheet,
    /// the gauges' "why" pages), Bench/BenchBuild.cs (who builds it), Bench/BenchFirst.cs (the first phone: the missing part and the two-way choice), Bench/BenchUndo.cs
    /// (Undo, Before, the battery flood), Bench/BenchOpen.cs (ways in from other screens).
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
        private bool _rebuildQueued;
        private VisualElement _hookedRoot;
        private Vector2 _builtSize;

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
            StopPeek();
            DropFlood();
            _float?.RemoveFromHierarchy();
            _board?.CancelDrag();
            ForgetWidgets();

            var cs = Shell != null ? Shell.ContentSize : new Vector2(Layout.Safe.width, Layout.Safe.height);
            _frame = FrameFor(cs);
            _builtSize = cs;
            root.style.flexDirection = FlexDirection.Column;
            _page = new VisualElement { name = "bench-page" };
            _page.style.flexGrow = 1;
            _page.style.minHeight = 0;
            root.Add(_page);
            if (_frame == Frame.Compact) BuildCompact(root, _page); else BuildLarge(_page);

            _float = new VisualElement { name = "bench-float", pickingMode = PickingMode.Ignore };
            _float.style.position = Position.Absolute;
            _floatPic = Kit.Pic(null, FloatSize);
            _float.Add(_floatPic);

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

        /// <summary>Rebuilds into the same root when a resize within the size class flips the frame or changes the width a lot.</summary>
        private void CheckFrame()
        {
            if (Root == null || Root.panel == null || Shell == null || _rebuildQueued) return;
            var cs = Shell.ContentSize;
            bool resized = Mathf.Abs(cs.x - _builtSize.x) > 80;   // the panels' widths come from the area
            if (FrameFor(cs) == _frame && !resized) return;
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

        // ================================================================ refresh

        public override void OnShow() { _previewDirty = true; }

        public override void OnHide()
        {
            StopPeek();
            DropFlood();
            _board?.CancelDrag();
            ShowFloat(Vector2.zero, null, false, false);
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) { pv.XRay = false; pv.Spin = true; }
        }

        public override void Refresh()
        {
            if (G == null) return;
            bool held = StopPeek() && _g == G;   // a week can pass while Before is held
            if (_g != G) { _g = G; _d = null; }
            ResolveDesign();
            bool has = _d != null;
            _empty.style.display = has ? DisplayStyle.None : DisplayStyle.Flex;
            _board.style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
            if (!has) { SetEnabledAll(false); RebuildList(); ShowChoice(false); return; }
            if (_tabFor >= 0 && _tabFor != _d.Id && _compactTabs != null) SelectTab(TabParts);   // another phone: start with its parts
            _tabFor = _d.Id;
            RebuildList();
            Reevaluate();
            if (held) BeginPeek();
            ShowHint();
            if (_note != null) ShowNote();
            ShowChoice(WantsChoice());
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
            foreach (var p in new[] { _bodyControls, _shapeRow, _priceRow }) p?.SetEnabled(on && !_locked);
            Kit.BenchEnable(_btnAuto, on && !_locked);
            _btnBuild.SetEnabled(on);
            _star.style.visibility = on ? new StyleEnum<Visibility>(StyleKeyword.Null) : new StyleEnum<Visibility>(Visibility.Hidden);   // never Visible: it would show through a full-screen sheet, which hides the shell
            _name.SetEnabled(on);
            Kit.BenchEnable(_btnMore, on);
            Kit.BenchEnable(_btnCopy, on);
            Kit.BenchEnable(_btnDelete, on && !_locked);
            if (!on) { Kit.BenchEnable(_btnUndo, false); Kit.BenchEnable(_btnBefore, false); }
        }

        /// <summary>Evaluates the design and pushes the result to every panel, timed (the budget is 16 ms).</summary>
        private void Reevaluate()
        {
            if (_d == null || G == null) return;
            Watch.Restart();
            _locked = _d.Locked;
            _board.MiniPicks = G.S.MiniPicks;
            _board.EasySocket = FirstMissing;
            _s = BenchModel.Snap(G, _d);
            double snapMs = Watch.Elapsed.TotalMilliseconds;
            _board.SetResult(_d, _s.B, _locked);
            RefreshBinOnly();
            _gauges.Set(_s);
            RefreshHeader();
            RefreshControls();
            RefreshCheck();
            _specsDirty = true;
            RefreshSpecs();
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
            if (WantsChoice() && _choice == null) Root.schedule.Execute(() => ShowChoice(WantsChoice())).StartingIn(900);   // the radio lands first
        }

        /// <summary>The shelf. On phones it is worked out only while it is open: every tile asks what its part would cost.</summary>
        private void RefreshBinOnly()
        {
            if (_s == null || _d == null) return;
            if (_frame == Frame.Compact && _tab != TabParts && _bin.Filled) return;
            _bin.Set(Shelf(), _locked);
        }

        private List<BenchTile> Shelf()
        {
            var l = new List<BenchTile>();
            bool glass = Bench.Glass(_d.Input);
            l.Add(PartTile(PartKind.Soc));
            l.Add(PartTile(PartKind.Radio));
            l.Add(new BenchTile
            {
                Id = BenchBin.Battery, Name = "Battery", Key = BenchArt.LineKey(LineId.Battery, _d.CellsTier), Accent = ArtKeys.CellsC, Price = _s.B.Hours.ToString("0.0") + " h",
                On = _s.B.BatteryCells > 0, Must = _s.B.BatteryCells < Defs.MinBatteryCells, Star = Better(LineId.Battery), Holding = _board.BatteryTool, Tip = "Battery: tap to change it or move it.",
            });
            if (G.BestGen(LineId.Camera) > 0) l.Add(PartTile(PartKind.Camera));
            if (_d.MemoryTier >= 2) l.Add(PartTile(PartKind.Memory));
            if (_d.StorageTier >= 2) l.Add(PartTile(PartKind.Storage));
            l.Add(PartTile(PartKind.Audio));
            l.Add(PartTile(PartKind.Vibration));
            if (!glass || Bench.Has(_d, PartKind.IrPort)) l.Add(PartTile(PartKind.IrPort));
            foreach (var x in Lines.Extras)
            {
                bool mine = G.S.Tech.Extras.Contains(x.Id);
                if (x.Cells == 0)
                {
                    if (!mine) continue;
                    bool on = x.Id == Lines.FlashId ? _d.Flash : _d.Seal;
                    if (x.Id == Lines.FlashId && !on && !Bench.Has(_d, PartKind.Camera)) continue;
                    l.Add(new BenchTile { Id = x.Id == Lines.FlashId ? BenchBin.Flash : BenchBin.Seal, Name = x.Name, Key = BenchArt.ExtraKey(x.Id), Accent = ArtKeys.Extras, On = on, Price = (on ? "$" : "+$") + ExtraCost(x).ToString("0"), Tip = x.Effect });
                    continue;
                }
                bool placed = Bench.Has(_d, x.Kind);
                if (placed || mine && Bench.PartRule(x.Kind, _d) == null) l.Add(PartTile(x.Kind));
            }
            // a look ahead: the next extra whose month has come
            if (!_locked && !G.TutorialOn)
                foreach (var u in G.ExtraOffers(null))
                {
                    if (u.OpensWeek > G.S.Week) break;
                    if (Lines.Extra(u.Extra).TouchOnly && !glass) continue;
                    l.Add(new BenchTile { Id = BenchBin.More, Name = u.Title, Key = BenchArt.ExtraKey(u.Extra), Accent = ArtKeys.Research, Ahead = !u.CanBuy, Star = u.CanBuy, Price = u.Rp.ToString("0"), PriceKey = "icons/rp", Tip = u.Title + ": " + (u.CanBuy ? "you can learn it now." : u.Why + ".") });
                    break;
                }
            return l;
        }

        /// <summary>Dollars an extra without a cell adds to every phone.</summary>
        private double ExtraCost(ExtraDef x) { return x.Cost * Defs.Deflation(G.Year - x.Year) * Defs.ContractMarkup; }

        private BenchTile PartTile(PartKind k)
        {
            int i = (int)k;
            var bp = _s.Part(i);
            var line = BenchModel.LineOf(k);
            return new BenchTile
            {
                Id = i, Name = BenchModel.PartName[i], Key = BenchArt.PartKey(k, _d), Accent = BenchArt.PartAccent(k), On = bp.Placed, Drag = !bp.Placed && !_locked,
                Must = !bp.Placed && (k == PartKind.Soc || k == PartKind.Radio), Holding = _board.ArmedKind == i,
                // a second chip is the line's own: its better version is chosen on the Specs page
                Star = bp.Placed && line.HasValue && k != PartKind.Memory && k != PartKind.Storage && Better(line.Value),
                Price = (bp.Placed ? "$" : "+$") + bp.Cost.ToString("0"), Tip = BenchModel.PartName[i] + ": " + BenchModel.PartBlurb[i] + "\n" + BenchModel.PartRule(k) + ".",
            };
        }

        /// <summary>A better version of a line has been invented than the one in the phone. A camera counts once it is on the board.</summary>
        private bool Better(LineId line)
        {
            if (_d == null || G == null) return false;
            int g = Game.UsedGen(_d, line);
            return g > 0 && g < G.BestGen(line);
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
            _nameBtnLabel.text = _d.Name;
            string pic;
            BenchModel.Status(G, _d, out pic);
            _statePic.Key = pic;
            _statePic.style.display = pic == null ? DisplayStyle.None : DisplayStyle.Flex;

            _btnAuto.style.display = _locked ? DisplayStyle.None : DisplayStyle.Flex;
            bool ready = !_locked && _s.B.Legal;
            string price = "";
            if (_locked) Kit.SetAction(_btnBuild, "Copy it", "");
            else if (ready && BuildingWait() > 0) { price = ""; Kit.SetAction(_btnBuild, "Wait " + BuildingWait() + " wk", ""); }
            else if (!ready)
            {
                int n = 0;
                foreach (var i in _s.B.Issues) if (i.Severity == Severity.Hard) n++;
                Kit.SetAction(_btnBuild, "Fix " + n, "");   // a greyed button would say nothing on touch: it opens the list instead
            }
            else { price = "$" + (_s.Tooling / 1000).ToString("0") + "k"; Kit.SetAction(_btnBuild, "Build it", price); }
            var pl = _btnBuild.Q<Label>("price");
            if (pl != null) pl.style.color = ready && !_s.CanAffordTooling ? new StyleColor(Theme.Hex(0xB01810)) : new StyleColor(StyleKeyword.Null);
            bool wait = ready && BuildingWait() > 0;
            _btnBuildState.Key = _locked ? "icons/act_copy" : wait ? "icons/stat_time" : "icons/state_bad";
            _btnBuildState.style.display = ready && !wait ? DisplayStyle.None : DisplayStyle.Flex;
            var clock = ready && !wait && _buildClock ? DisplayStyle.Flex : DisplayStyle.None;
            _buildClockPic.style.display = clock;
            _buildWeeks.style.display = clock;
            _buildWeeks.text = _s.ProtoWeeks.ToString();
            RefreshEstimate();
        }

        /// <summary>The stars testers would give, as a range ("4-7"); a phone that cannot be built has none yet.</summary>
        private string StarRange()
        {
            if (_s == null || (!_s.B.Legal && !_locked)) return "?";
            int lo = Mathf.Clamp(Mathf.RoundToInt((float)(_s.EstMid - _s.EstWidth)), 1, 10), hi = Mathf.Clamp(Mathf.RoundToInt((float)(_s.EstMid + _s.EstWidth)), 1, 10);
            return lo == hi ? lo.ToString() : lo + "-" + hi;
        }

        private void RefreshEstimate()
        {
            _star.Set(StarRange());
            _star.SetColor(_s.B.Legal ? Theme.RatingColor(_s.EstMid) : Theme.TextDim);
        }

        private static bool Focused(VisualElement e)
        {
            var f = e?.panel?.focusController?.focusedElement as VisualElement;
            return f != null && (f == e || e.Contains(f));
        }

        private bool CanUpgrade()
        {
            for (int i = 0; i < Lines.Count; i++) if (Better((LineId)i)) return true;
            return false;
        }

        private void RefreshControls()
        {
            double wMin, wMax, hMin, hMax, tMin, tMax;
            Bench.BodyLimits(_d.BodyTier, Bench.Strong(_d, LineId.Body), _d.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            SetStepper(_stW, (float)Math.Min(wMin, _d.W), (float)Math.Max(wMax, _d.W), (float)_d.W);
            SetStepper(_stH, (float)Math.Min(hMin, _d.H), (float)Math.Max(hMax, _d.H), (float)_d.H);
            SetStepper(_stT, (float)Math.Min(tMin, _d.T), (float)Math.Max(tMax, _d.T), (float)_d.T);
            SetStepper(_stPrice, 19, 2999, (float)_d.PlannedPrice);

            RefreshShapes();

            _bandPic.Key = ArtKeys.Band((int)_s.Band);
            int col = Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1);
            for (int i = 0; i < _swatches.Count; i++) _swatches[i].SetSelected(i == col);
        }

        private static void SetStepper(Kit.Stepper s, float lo, float hi, float v)
        {
            if (s == null) return;
            s.Min = lo;
            s.Max = Mathf.Max(lo, hi);
            s.SetValueWithoutNotify(v);
        }

        // ================================================================ the Check page

        private void RefreshCheck()
        {
            if (_issues == null) return;
            string pose;
            _pipText.text = PipLine(out pose);
            _pipPic.Key = "people/" + pose;

            _issues.Clear();
            var list = new List<Issue>(_s.B.Issues);
            list.Sort((a, b) => a.Severity.CompareTo(b.Severity));
            int hard = 0, soft = 0;
            foreach (var i in list) { if (i.Severity == Severity.Hard) hard++; else if (i.Severity == Severity.Soft) soft++; }
            _tabs?.SetBadge(Array.IndexOf(_tabPages, TabCheck), hard > 0 ? "icons/state_bad" : soft > 0 ? "icons/state_warn" : null);
            foreach (var issue in list) { var row = IssueRow(issue); row.name = "issue-" + _issues.childCount; _issues.Add(row); }

            _must.Clear();
            foreach (var m in Rating.MustHaves)
                if (m.Bands[(int)_s.Band] && m.Year <= G.Year + 1) _must.Add(MustChip(m));
        }

        /// <summary>One thing to know: how bad (picture), what (picture), a few words. A tap goes to where it can be fixed; the full rule is in its tip.</summary>
        private VisualElement IssueRow(Issue it)
        {
            string pic;
            BenchModel.FixAt fix;
            string words = BenchModel.IssueWords(it, _d, out pic, out fix);
            if (_locked) fix = it.Part >= 0 ? BenchModel.FixAt.Part : BenchModel.FixAt.Nothing;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 48;
            row.style.marginBottom = 6;
            row.style.paddingLeft = 6; row.style.paddingRight = 10;
            row.style.backgroundColor = Theme.Raised;
            Kit.Radius(row, Theme.T.RadiusCtl);
            if (it.Severity == Severity.Hard) Kit.Border(row, Theme.Red, 2);
            row.Add(Kit.Pic(it.Severity == Severity.Hard ? "icons/state_bad" : it.Severity == Severity.Soft ? "icons/state_warn" : it.Severity == Severity.Bonus ? "icons/state_ok" : "icons/fx_nothing", 28));
            var p = Kit.Pic(pic, 40);
            p.style.marginLeft = 4;
            row.Add(p);
            var t = Kit.Text(words, Theme.FsSmall, Theme.Text);
            t.pickingMode = PickingMode.Ignore;
            t.style.marginLeft = 8;
            t.style.flexGrow = 1; t.style.flexShrink = 1;
            row.Add(t);
            string full = it.Text.Replace(": x1", ": ×1").Replace("SoC", "chip") + (it.Severity == Severity.Hard ? ".\nThe phone cannot be built like this." : it.Severity == Severity.Soft ? ".\nIt costs a little, but you can build it." : ".");
            if (fix == BenchModel.FixAt.Nothing) { Kit.BenchTapTip(row, () => full); return row; }
            var go = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 20, Theme.TextDim);
            go.style.rotate = new Rotate(-90);
            row.Add(go);
            Kit.Click(row, () => GoFix(it, fix));
            Kit.BenchTip(row, () => full);
            return row;
        }

        private void GoFix(Issue it, BenchModel.FixAt fix)
        {
            switch (fix)
            {
                case BenchModel.FixAt.Part: _board.FlashPart(it.Part); break;
                case BenchModel.FixAt.Parts: SelectTab(TabParts); Kit.BenchGlow(_bin.TileOf(it.Text.StartsWith("No SoC") ? (int)PartKind.Soc : (int)PartKind.Radio)); break;
                case BenchModel.FixAt.Battery: SelectTab(TabParts); Kit.BenchGlow(_bin.TileOf(BenchBin.Battery)); break;
                case BenchModel.FixAt.Body: SelectTab(TabBody); break;
                case BenchModel.FixAt.Shape: SelectTab(TabBody); OpenShapes(); break;
                case BenchModel.FixAt.Screen: OpenLineSheet(LineId.Screen); break;
                case BenchModel.FixAt.Chip: OpenLineSheet(LineId.Chip); break;
                case BenchModel.FixAt.Memory: OpenLineSheet(LineId.Memory); break;
                case BenchModel.FixAt.Storage: OpenLineSheet(LineId.Storage); break;
                case BenchModel.FixAt.Software: OpenLineSheet(LineId.Software); break;
                case BenchModel.FixAt.Extras: OpenExtras(); break;
            }
        }

        /// <summary>What buyers at this price expect: a picture, and whether the phone has it (or the year it starts to matter).</summary>
        private VisualElement MustChip(Rating.MustHave m)
        {
            bool met = m.Met(_d, _s.B), live = G.Year >= m.Year;
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = Align.Center;
            e.style.height = 44;
            e.style.paddingLeft = 6; e.style.paddingRight = 8;
            e.style.marginRight = 6; e.style.marginTop = 6;
            e.style.backgroundColor = Theme.Well;
            Kit.Radius(e, Theme.T.RadiusCtl);
            e.Add(Kit.Pic(MustPicture(m), 32));
            e.Add(Kit.Pic(met ? "icons/state_ok" : live ? "icons/state_bad" : "icons/calendar", 22));
            if (!live)
            {
                var y = Kit.Display(m.Year.ToString(), Theme.FsTiny, met ? Theme.Lime : Theme.Warn);
                y.style.marginLeft = 4;
                y.pickingMode = PickingMode.Ignore;
                e.Add(y);
            }
            Kit.BenchTapTip(e, () => (live ? "Buyers at this price expect: " : "From " + m.Year + ", buyers at this price will expect: ") + m.Name + ". "
                + (met ? "Your phone has it." : live ? "Without it, testers take off 0.6." : "Your phone does not have it yet."));
            return e;
        }

        private static string MustPicture(Rating.MustHave m)
        {
            if (m.Extra > 0) return BenchArt.ExtraKey(m.Extra);
            if (m.Name == "Touch") return BenchModel.InputPic[(int)InputKind.Touch];
            return m.Line.HasValue && m.Gen > 0 ? BenchArt.LineKey(m.Line.Value, m.Gen) : "icons/axis_stamina";
        }

        // ================================================================ the models

        private void RebuildList()
        {
            if (_list == null || G == null) return;
            if (_frame != Frame.Wide && _tab != TabModels) return;   // built when its page opens
            _list.Clear();
            foreach (var d in G.S.Designs)
            {
                if (d.Owner >= 0) continue;
                var dd = d;
                var c = new VisualElement { name = "model-" + d.Id };
                c.AddToClassList("df-card");
                c.EnableInClassList("df-card--selected", _d == d);
                if (_d != d) { c.style.backgroundColor = Theme.Raised2; Kit.Border(c, Theme.Raised2, 3); }
                c.style.width = Length.Percent(_frame == Frame.Wide ? 47 : 31);
                c.style.marginRight = Length.Percent(2);
                c.style.marginBottom = 8;
                Kit.Pad(c, 3);
                c.style.alignItems = Align.Center;
                c.style.scale = new Scale(Vector3.one);   // the outline is enough in a tight grid
                c.Add(BenchArt.Phone(d, Theme.T.CardPic - 8));
                var n = Kit.Display(d.Name, Theme.FsSmall, Theme.Text, true);
                n.style.maxWidth = Length.Percent(100);
                n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden; n.style.textOverflow = TextOverflow.Ellipsis;
                n.AddToClassList("df-ellipsis");
                n.pickingMode = PickingMode.Ignore;
                c.Add(n);
                var score = new Kit.StatPill("icons/stat_score", ScoreOf(d), null, true, 18, Theme.FsTiny);
                score.name = "score";
                score.pickingMode = PickingMode.Ignore;
                c.Add(score);
                string pic;
                string st = BenchModel.Status(G, d, out pic);
                Kit.BenchCorner(c, "state", pic, 24, false);
                c.userData = d.Id;
                Kit.Click(c, () => Select(dd));
                Kit.BenchTip(c, () => d.Name + ": " + st);
                _list.Add(c);
            }
        }

        private string ScoreOf(Design d)
        {
            var b = G.Evaluate(d);
            var shelf = G.ShelfAt(d.PlannedPrice);
            return (100 * Rating.Qx(b.Axis, shelf.Medians, shelf.Omega)).ToString("0");
        }

        private void UpdateListRow()
        {
            if (_list == null || _d == null) return;
            foreach (var row in _list.Children())
                if (row.userData is int && (int)row.userData == _d.Id) row.Q<Kit.StatPill>("score")?.Set(_s.Score.ToString("0"));
        }

        private void Select(Design d)
        {
            if (d == _d) { if (_compactTabs != null) SelectTab(TabParts); return; }
            Session.SelectedDesignId = d.Id;
            Refresh();
            Tween.FadeIn(_boardHost, 0.18f);
        }

        // ================================================================ edits

        private void OnBoardEdited(string reason)
        {
            var pre = _boardPre;
            _boardPre = null;
            bool removed = reason == "remove" && _board.LastRemoved != null;
            int kind = removed ? _board.LastRemoved.Kind : _board.Selection >= 0 && _board.Selection < _d.Parts.Count ? _d.Parts[_board.Selection].Kind : -1;
            string part = kind >= 0 ? BenchModel.PartName[kind] : "Part";
            string label = reason == "battery" ? "battery spot" : removed ? part + " taken out" : reason == "place" ? part + " put in" : reason == "rotate" ? part + " turned" : part + " moved";
            if (removed && kind == (int)PartKind.Camera) _d.Flash = false;   // it sat beside the lens
            Finish(pre ?? _d.Clone(), label);
            if (reason == "place" && kind == (int)PartKind.Camera) Intro.Show("i_camera");
            if (!removed) return;
            int id = _d.Id;
            var step = _hist.Newest;   // the toast takes back this change or none
            Shell.Toast(part + " is out. " + (Layout.Touch ? "Tap" : "Click") + " to undo.", Theme.Warn, BenchArt.PartKey((PartKind)kind, _d), () =>
            {
                if (Shell.Current == ScreenId.Bench && _d != null && _d.Id == id && step != null && _hist.Newest == step && !_locked) Undo();
                else Shell.Toast("Too late to undo that here", Theme.Warn, "icons/state_warn");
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

        /// <summary>
        /// A change of the body: parts that lost their place slide to the nearest one that fits. The screen shrinks to fit; on a
        /// touch phone, where it is the whole front, it grows along too.
        /// </summary>
        private void Chassis(string label, Action change)
        {
            if (_d == null || _locked) return;
            double oldMax = Bench.MaxDiagonal(_d, _d.DisplayTier);
            bool fitted = _d.Diagonal <= oldMax + 1e-9, full = Bench.Glass(_d.Input) && _d.Diagonal > oldMax - 0.11;
            var before = _d.Clone();
            change();
            BenchModel.ClampIntoBoard(_d);
            double max = Bench.MaxDiagonal(_d, _d.DisplayTier);
            if (fitted && (_d.Diagonal > max || full)) _d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Floor(max * 10 + 1e-6) / 10.0);
            Finish(before, label);
        }

        /// <summary>Puts an owned generation of a line into the phone. False (with a word to the player) when it cannot be.</summary>
        private bool SetGen(LineId line, int gen)
        {
            if (_d == null || _locked) return false;
            var before = _d.Clone();
            double w = _d.W, h = _d.H;
            string error;
            if (!G.SetGen(_d, line, gen, out error))
            {
                BenchHistory.Restore(before, _d);
                Sfx.Error();
                Shell.Toast(Words.Short(error ?? "Not possible", 7), Theme.Warn, "icons/state_warn");
                return false;
            }
            if (w != _d.W || h != _d.H || line == LineId.Camera) BenchModel.ClampIntoBoard(_d); else BenchModel.KeepBattery(_d);
            Finish(before, "other " + Lines.Line(line).Name.ToLowerInvariant());
            Sfx.Tick(1f + 0.06f * gen);
            return true;
        }

        /// <summary>A tap on a tile with a star: the best version goes straight in, and the picture says so.</summary>
        private bool PutBestIn(LineId line, VisualElement at)
        {
            double hours = _s.B.Hours;
            if (!SetGen(line, G.BestGen(line))) return false;
            Sfx.Place();
            Kit.Haptic();
            double gain = _s.B.Hours - hours;
            Reward.Pop(at, BenchArt.LineKey(line, G.BestGen(line)), line == LineId.Battery && gain > 0.05 ? "+" + gain.ToString("0.0") + " h" : BenchWords.Short(Game.PhoneNumber(line, _d, _s.B)), Theme.Lime);
            return true;
        }

        /// <summary>One tap puts a part in: where it leaves the most battery, moving nothing. Only when there is no such place the board is packed again.</summary>
        private bool PutIn(PartKind k)
        {
            if (_d == null || _locked || _peeking) return false;
            string rule = Bench.PartRule(k, _d);
            if (rule != null) { Sfx.Error(); Shell.Toast(Words.Short(rule, 7), Theme.Warn, BenchArt.PartKey(k, _d)); return false; }
            var before = _d.Clone();
            bool snug = Bench.AddPart(_d, G.Tech(), k);
            if (!snug && !Bench.FitPart(_d, G.Tech(), k))
            {
                BenchHistory.Restore(before, _d);
                Sfx.Error();
                Shell.Toast("No room. Take a part out first.", Theme.Warn, "icons/stat_space");
                return false;
            }
            _board.Disarm();
            Finish(before, BenchModel.PartName[(int)k] + " put in");
            FlyIn(k);
            if (!snug) Shell.Toast("Moved the parts to make room", Theme.TextDim, "icons/act_auto");
            if (k == PartKind.Camera) Intro.Show("i_camera");
            return true;
        }

        /// <summary>Flash and Splash seal take no cell: they are on or off.</summary>
        private bool FitZero(int extra, bool on)
        {
            if (_d == null || _locked || _peeking) return false;
            var before = _d.Clone();
            string error;
            if (!G.FitExtra(_d, extra, on, out error)) { Sfx.Error(); Shell.Toast(Words.Short(error, 7), Theme.Warn, BenchArt.ExtraKey(extra)); return false; }
            Finish(before, Lines.Extra(extra).Name + (on ? " put in" : " taken out"));
            if (on) Sfx.Place(); else Sfx.Whoosh();
            Kit.Haptic();
            return true;
        }

        private bool TakeOut(PartKind k)
        {
            for (int i = 0; i < _d.Parts.Count; i++)
                if (_d.Parts[i].Kind == (int)k) { _board.FlashPart(i); _board.RemoveSelected(); return true; }
            return false;
        }

        private void TapTile(int id)
        {
            if (_d == null || _s == null || _peeking) return;
            switch (id)
            {
                case BenchBin.Battery:
                    if (_locked) OpenLineSheet(LineId.Battery);
                    else if (_board.BatteryTool) { _board.ToggleBatteryTool(); RefreshBinOnly(); }
                    else if (Better(LineId.Battery)) PutBestIn(LineId.Battery, _bin.TileOf(id));
                    else if (_s.B.BatW == 0) { _board.ToggleBatteryTool(); RefreshBinOnly(); }
                    else OpenLineSheet(LineId.Battery);
                    return;
                case BenchBin.Flash: FitZero(Lines.FlashId, !_d.Flash); return;
                case BenchBin.Seal: FitZero(Lines.SealId, !_d.Seal); return;
                case BenchBin.More: LearnExtras(); return;
            }
            var kind = (PartKind)id;
            if (!Bench.Has(_d, kind))
            {
                if (_locked) { OpenPart(id); return; }
                if (kind == PartKind.Radio && PlaceMissing()) return;
                if (_board.ArmedKind == id) { _board.Disarm(); return; }
                PutIn(kind);
                return;
            }
            var line = BenchModel.LineOf(kind);
            bool chip = kind == PartKind.Memory || kind == PartKind.Storage;
            if (!_locked && line.HasValue && !chip && Better(line.Value)) { PutBestIn(line.Value, _bin.TileOf(id)); return; }
            for (int k = 0; k < _d.Parts.Count; k++) if (_d.Parts[k].Kind == id) { _board.FlashPart(k); break; }
            OpenPart(id);
        }

        private void SetColour(int i)
        {
            if (_d == null || _locked) return;
            Edit("colour", () => _d.ShellColor = i);
            PaintChoice();
            RebuildList();
        }

        private void AutoArrange()
        {
            if (_d == null || _locked) return;
            double before = _s != null ? _s.B.Hours : 0;
            var was = _d.Clone();
            bool ok = Bench.AutoArrange(_d, G.Tech());
            _board.Selection = -1;
            _board.Disarm();
            Finish(was, "tidy up");
            Sfx.Place();
            double gain = _s.B.Hours - before;
            if (!ok) Shell.Toast("Not enough room for every part", Theme.Warn, "icons/state_warn");
            else Reward.Pop(_btnAuto, "icons/act_auto", Math.Abs(gain) < 0.05 ? "Tidy" : (gain > 0 ? "+" : "−") + Math.Abs(gain).ToString("0.0") + " h", gain < -0.05 ? Theme.Warn : Theme.Lime);
        }

        private void Upgrade()
        {
            if (_d == null || _locked) return;
            if (!CanUpgrade()) { Shell.Toast("It has your best parts already", Theme.Lime, "icons/state_ok"); return; }
            var was = _d.Clone();
            G.UpgradeToCurrent(_d);
            BenchModel.ClampIntoBoard(_d);
            Finish(was, "best parts");
            Sfx.Place();
            if (_s.B.Legal) Shell.Toast("Your best parts are in", Theme.Lime, "icons/state_ok");
            else { Shell.Toast("Best parts in. Something needs fixing.", Theme.Warn, "icons/state_warn"); SelectTab(TabCheck); }
        }

        private void Duplicate()
        {
            if (_d == null) return;
            var copy = G.Duplicate(_d.Id);
            if (copy == null) return;
            BenchModel.KeepBattery(copy);
            Session.SelectedDesignId = copy.Id;
            Sfx.Whoosh();
            Session.Changed();
            Shell.Toast(copy.Name + ": a copy to change", Theme.Amber, "icons/act_copy");
        }

        private void NewFromPreset(int i)
        {
            if (G == null) return;
            var template = BenchModel.Preset(G, i);
            BenchModel.ToTouch(G, template, i);
            var d = G.NewDesign(template);
            G.UpgradeToCurrent(d);
            BenchModel.ClampIntoBoard(d);
            Session.SelectedDesignId = d.Id;
            Sfx.Place();
            Session.Changed();
            Shell.Toast("New phone: " + d.Name, Theme.Amber, BenchModel.PresetPicture(G, i));
        }

        private void DeleteAsk()
        {
            if (_d == null || _locked) return;
            var d = _d;
            Shell.Alert("Delete " + d.Name + "?", "It has not been built yet. This cannot be undone.", "Delete", () =>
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
            if (_d == null || _s == null) return;
            if (_locked) { Duplicate(); return; }
            if (!_s.B.Legal)
            {
                Sfx.Error();
                if (_tabs != null) SelectTab(TabCheck);
                return;
            }
            if (!_s.CanAffordTooling) { Sfx.Error(); Shell.Toast("Not enough money to build it", Theme.Red, "icons/cash"); return; }
            if (BuildingWait() > 0)
            {
                Sfx.Error();
                Shell.Toast(G.PhoneCap == 1 ? "One phone at a time in here" : "Only " + G.PhoneCap + " phones at a time here", Theme.Warn, "icons/stat_time", () => Shell.Show(ScreenId.Products));
                return;
            }
            if (Lesson.Active) BuildNow(null); else OpenBuild();   // the first lesson: one tap, no second question
        }

        /// <summary>Weeks until there is a free place to build another phone; 0 = now.</summary>
        private int BuildingWait()
        {
            int busy = 0, first = int.MaxValue;
            foreach (var p in G.S.Products)
                if (p.Owner < 0 && p.Stage == (int)ProductStage.Prototyping) { busy++; first = Math.Min(first, p.ReadyWeek); }
            return busy < G.PhoneCap ? 0 : Math.Max(1, first - G.S.Week);
        }

        private void BuildNow(List<int> team)
        {
            string err;
            var p = G.StartPrototype(_d.Id, team, out err);
            if (p == null) { Sfx.Error(); Shell.Toast(Words.Short(err ?? "It could not start", 7), Theme.Red, "icons/state_warn"); return; }
            Sfx.Stamp();
            Session.SelectedProductId = p.Id;
            int weeks = p.ReadyWeek - G.S.Week;
            Reward.Pop(_btnBuild, "icons/nav_bench", weeks + " wk", Theme.Amber);
            Session.Changed();
            if (Lesson.Active) return;   // it says what comes next
            Shell.Toast(p.Name + " is ready in " + weeks + " weeks", Theme.Lime, "icons/stat_time", () => Shell.Show(ScreenId.Products));
            Shell.Show(ScreenId.Products);
        }

        private void ToggleXray()
        {
            _xray = !_xray;
            var pv = GameApp.I != null ? GameApp.I.Preview : null;
            if (pv != null) pv.XRay = _xray;
            if (_btnXray != null) _btnXray.style.backgroundColor = _xray ? Theme.AmberDeep : Theme.Raised2;
        }

        // ================================================================ Back (LAYOUT §5.6)

        /// <summary>Back steps 1-2: cancel a drag, or disarm the armed part / battery tool.</summary>
        public override bool CancelGesture()
        {
            if (_board == null) return false;
            if (_board.Dragging) { _board.CancelDrag(); return true; }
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
            FollowLesson();
            bool leaving = GameApp.I != null && GameApp.I.Preview != null && GameApp.I.Preview.Leaving;   // the keys are just leaving the phone: let that move end
            if (_previewDirty && _d != null && !leaving)
            {
                var pv = GameApp.I != null ? GameApp.I.Preview : null;
                if (pv != null)
                {
                    pv.ShowDesign(_d, Theme.Shells[Mathf.Clamp(_d.ShellColor, 0, Theme.Shells.Length - 1)]);
                    pv.XRay = _xray;
                }
                _previewDirty = false;
            }
            // the phone looks at the player; a drag turns it (a dark back that turns by itself says nothing)
            var turn = GameApp.I != null ? GameApp.I.Preview : null;
            if (turn != null && turn.Spin && Shell != null && !Shell.ModalOpen) turn.FaceFront(0.5f, true);
            HandleKeys();
        }

        private void HandleKeys()
        {
            var kb = Keyboard.current;
            if (kb == null || Root == null || Root.panel == null || Shell == null || Shell.ModalOpen || Lesson.Locked || _choice != null) return;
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

        private const float FloatSize = 72;
        private VisualElement _float;
        private Picture _floatPic;

        /// <summary>The part's picture under the finger while it is not over the board; off: letting go takes it out.</summary>
        private void ShowFloat(Vector2 world, string key, bool off, bool visible)
        {
            if (_float == null) return;
            if (!visible) { _float.RemoveFromHierarchy(); return; }
            var root = Root?.panel?.visualTree;
            if (root == null) return;
            if (_float.parent != root) root.Add(_float);
            _floatPic.Key = key;
            Kit.BenchCorner(_float, "off", off ? "icons/act_remove" : null, 30, false);
            // under a finger it rides above it, like the ghost on the board
            _float.style.left = world.x - FloatSize / 2;
            _float.style.top = world.y - (Layout.Touch ? BenchBoard.FingerLift + FloatSize : FloatSize / 2);
        }

        // ================================================================ dev hooks (the smoke runner may call these)

        /// <summary>
        /// Puts the Bench in a state for a screenshot: "tab:parts|body|specs|check|models" (the old names shell, screen, issues and
        /// designs still work), "line:battery" .. "line:extras" (a line's sheet), "shape:0" .. "shape:4", "select" (the first part), "arm" (the first part kind not on the board), "battery" (battery tool),
        /// "edited" (Undo on, marks at the old values), "undo", "before" (Before held), "flood" (the battery grows), "suggest"
        /// (a suggestion's glow and notches), "part", "why:0".."why:4", "star", "build" (sheets), "choice" (the two-way choice),
        /// "clear". Returns false if not applicable.
        /// </summary>
        public bool DevState(string state)
        {
            if (_board == null || _d == null) return false;
            state = (state ?? "").ToLowerInvariant();
            if (state.StartsWith("tab:"))
            {
                if (_tabs == null) return false;
                string[] names = { "parts", "body", "specs", "check", "models" }, old = { "parts", "shell", "screen", "issues", "designs" };
                int i = Mathf.Max(Array.IndexOf(names, state.Substring(4)), Array.IndexOf(old, state.Substring(4)));
                if (i < 0 || Array.IndexOf(_tabPages, i) < 0) return false;
                SelectTab(i);
                return true;
            }
            if (state.StartsWith("line:"))
            {
                for (int i = 0; i < Lines.Count; i++) if (((LineId)i).ToString().ToLowerInvariant() == state.Substring(5)) { OpenLineSheet((LineId)i); return true; }
                if (state != "line:extras") return false;
                OpenExtras();
                return true;
            }
            if (state.StartsWith("shape:")) return PickShape(state[6] - '0', false);
            if (state.StartsWith("why:")) { OpenWhy(Mathf.Clamp(state[4] - '0', 0, 4)); return true; }
            switch (state)
            {
                case "edited": case "undo": case "before": case "flood": case "suggest": case "remove":
                    return DevHistoryState(state);
                case "part": OpenPart((int)PartKind.Audio); return true;
                case "star": OpenStar(); return true;
                case "build": if (_locked || !_s.B.Legal) return false; OpenBuild(); return true;
                case "choice": if (_locked) return false; ShowChoice(true); return true;
                case "select":
                    if (_d.Parts.Count == 0) return false;
                    _board.FlashPart(0);
                    return true;
                case "arm":
                    for (int k = 0; k < 5; k++)
                    {
                        bool on = Bench.PartRule((PartKind)k, _d) != null;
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
                    if (_choice != null) ShowChoice(WantsChoice());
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

        /// <summary>What Pip says on the Check page: at most 12 words, and his face.</summary>
        private string PipLine(out string pose)
        {
            pose = "pip_think";
            if (_d == null) return "";
            if (_peeking) return "This is how it was when you opened it.";
            var b = _s.B;
            var hint = LiveHint();
            if (hint != null && !string.IsNullOrEmpty(hint.Label)) { pose = "pip_point"; return "Try this: " + hint.Label + "."; }
            if (_locked) { pose = "pip_happy"; return "This one is built. Copy it to make the next."; }
            foreach (var i in b.Issues)
            {
                if (i.Severity != Severity.Hard) continue;
                pose = "pip_worried";
                return "The red ones first. Tap one and I'll take you there.";
            }
            if (b.Heat > b.Cooling) { pose = "pip_worried"; return "It runs hot. Slow the chip, or make the body thicker."; }
            if (b.HotSpots > 0) { pose = "pip_worried"; return "The chip cooks its neighbour. Give it some space."; }
            if (b.DeadCells > 0) return "Wasted spots! Move a part, or tap the magic tidy button.";
            int weak = -1;
            for (int k = 0; k < 5; k++)
                if (_s.Omega[k] >= 0.14 && (weak < 0 || _s.R[k] < _s.R[weak])) weak = k;
            if (weak < 0) weak = 0;
            if (_s.R[weak] >= 1) { pose = "pip_cheer"; return "As good as the others in everything. Build it!"; }
            string[] say =
            {
                "Others are faster. A better chip would help.", "Others have a nicer screen. Make yours bigger?", "Others talk longer. More battery would help.",
                "Others feel lighter. Try a thinner body.", "Others can do more. Add a part, or a better radio.",
            };
            return say[weak];
        }

        private string ToolingWhy()
        {
            if (_s == null || _locked) return "";
            return "Building the first one costs ($15k + $2k for each of its " + _s.B.PartCount + " parts), 2% more every year = " + Game.Money(_s.Tooling) + ".\n" +
                   "It takes 3 weeks, 1 more for each part version you never sold before, and 2 more for your very first phone = " + _s.ProtoWeeks + " weeks." +
                   (_s.CanAffordTooling ? "" : "\n\nYou do not have the money right now.");
        }

        private string PrimaryWhy()
        {
            if (_d == null || _s == null) return "";
            if (_locked) return "Makes a copy of this phone that you can change.";
            if (!_s.B.Legal) return "Something must be fixed before it can be built.";
            return ToolingWhy();
        }

        private string DiagWhy()
        {
            if (_d == null) return "";
            double max = Bench.MaxDiagonal(_d, _d.DisplayTier);
            return "The screen, corner to corner. The biggest that fits here is " + max.ToString("0.0") + "\": the body needs room around it (" + (Bench.Glass(_d.Input) ? Defs.GlassSide[Mathf.Clamp(_d.BodyTier, 6, 9)] : Defs.DisplayBezel(_d.DisplayTier)).ToString("0.0") +
                   " mm at each side)" + (Bench.Glass(_d.Input) ? "" : " and above the keys") + ", and this kind of screen goes up to " + Defs.DisplayMaxDiagonal(_d.DisplayTier).ToString("0.0") + "\".\nA bigger screen is nicer, but costs more and uses more battery.";
        }

        private string EstimateWhy()
        {
            if (_s == null) return "";
            return "A guess at the average score if it came out today at $" + _d.PlannedPrice.ToString("0") + ": " + _s.EstMid.ToString("0.0") + " ± " + _s.EstWidth.ToString("0.0") + ".\n" +
                   "Testers look at quality against other phones at this price, value for money, its weakest side, things buyers expect, and what is new. A test group before the launch makes the guess sharper.";
        }

        private string PriceWhy()
        {
            if (_s == null) return "";
            var band = _s.Band;
            double hi = Market.Hi(band, G.Year);
            return "The price you have in mind. Buyers compare your phone with others at about this price. " + Defs.BandNames[(int)band] + " phones cost $" + Market.Lo(band, G.Year).ToString("0") +
                   (double.IsInfinity(hi) ? " and more" : " to $" + Math.Ceiling(hi).ToString("0")) + ", $" + Market.Ref(band, G.Year).ToString("0") + " on average.\nYou set the real price when you launch it.";
        }
    }
}
