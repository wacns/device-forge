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
    /// The Bench's frames, header and pages. Every frame builds every page and widget the refresh code touches; only where
    /// they are parented differs. See BenchScreen.cs for refresh and edits.
    /// </summary>
    public sealed partial class BenchScreen
    {
        // page ids; on phones they are also the tab numbers (App/BenchResume.cs keeps the open one)
        private const int TabParts = 0, TabBody = 1, TabScreen = 2, TabCheck = 3, TabModels = 4;
        private const int TabDesigns = TabModels;   // the last tab, as App/BenchResume.cs calls it
        private static readonly PicTab[] PageTabs =
        {
            new PicTab("parts/soc_t2", "Parts"), new PicTab("parts/size_thick", "Body"), new PicTab("parts/size_screen", "Screen"),
            new PicTab("icons/state_ok", "Check"), new PicTab("parts/phone_back", "Models"),
        };

        private VisualElement _page;
        /// <summary>The page tabs, and which page each one shows.</summary>
        private Kit.BenchTabs _tabs;
        private int[] _tabPages;
        /// <summary>The same tabs, on phones only.</summary>
        private Kit.BenchTabs _compactTabs;
        private VisualElement[] _pages;
        private int _tab;            // the open page; a rebuild (rotation, resize) comes back to it
        private int _tabFor = -1;    // the design it was opened for

        // header
        private VisualElement _nameBtn, _btnAuto, _btnMore, _headTools, _selBar;
        private Label _nameBtnLabel, _selName, _buildWeeks;
        private Picture _statePic, _selPic, _btnBuildState, _buildClockPic;
        private Kit.StatPill _star;
        private Button _btnBuild;
        private bool _buildClock;
        private VisualElement _btnRotate, _btnRemove, _btnInfo, _btnDone;
        private BenchGauges _gauges;
        // board and shelf
        private BenchBin _bin;
        private BenchBoard _board;
        private VisualElement _boardHost, _empty;
        // body
        private VisualElement _viewHost, _btnXray, _bodyControls;
        private Kit.Stepper _stW, _stH, _stT;
        private VisualElement _sizes, _paints, _btnPaint;   // phones: the colours take the place of the sizes
        private readonly List<Kit.BenchSwatch> _swatches = new List<Kit.BenchSwatch>();
        // screen
        private VisualElement _screenControls, _displayTile, _inputRow;
        private Picture _displayPic;
        private Kit.Stepper _stDiag;
        private readonly Kit.PicCard[] _inputs = new Kit.PicCard[3];
        private readonly bool[] _inputLocked = new bool[3];
        // check
        private Picture _pipPic, _bandPic;
        private Label _pipText;
        private VisualElement _issues, _must, _priceRow;
        private Kit.Stepper _stPrice;
        // models
        private VisualElement _list, _btnCopy, _btnDelete;
        private TextField _name;

        private void ForgetWidgets()
        {
            _swatches.Clear();
            _btnUndo = _btnBefore = null;
            _tabs = _compactTabs = null;
            _pages = null;
            _choice = null;
            _sizes = _paints = _btnPaint = null;
            for (int i = 0; i < 3; i++) _inputLocked[i] = false;
        }

        // ================================================================ frames

        /// <summary>Phones: header, gauges, the board on its side, and a panel of five pages.</summary>
        private void BuildCompact(VisualElement root, VisualElement page)
        {
            root.style.paddingLeft = root.style.paddingRight = 8;
            root.style.paddingTop = 4;
            root.style.paddingBottom = 6;
            float w = Shell.ContentSize.x - 16;
            bool narrow = w < 680;
            const float gap = 6;
            page.Add(BuildHeader(narrow));
            _gauges = new BenchGauges(false, narrow, OpenGauge);
            _gauges.style.marginTop = gap;
            page.Add(_gauges);

            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            main.style.marginTop = gap;
            main.Add(BuildBoardHost(1));
            float panelW = Mathf.Clamp(w * 0.44f, 246, 360);
            var panel = BuildPanel(new[] { TabParts, TabBody, TabScreen, TabCheck, TabModels }, panelW, gap);
            panel.style.marginLeft = 8;
            main.Add(panel);
            page.Add(main);
            _compactTabs = _tabs;
            ShowPage(_tab);
        }

        /// <summary>Tablets and desktops: the board and the pages side by side, the parts shelf below; on Wide the models have a column.</summary>
        private void BuildLarge(VisualElement page)
        {
            var t = Theme.T;
            bool wide = _frame == Frame.Wide;
            float w = Shell.ContentSize.x - 2 * t.Pad;
            page.Add(BuildHeader(false));
            _gauges = new BenchGauges(true, false, OpenGauge);
            _gauges.style.marginTop = t.Gap;
            page.Add(_gauges);

            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            main.style.marginTop = t.Gap;
            float panelW = Mathf.Clamp(w * (wide ? 0.3f : 0.4f), 390, 520);
            var panel = BuildPanel(wide ? new[] { TabBody, TabScreen, TabCheck } : new[] { TabBody, TabScreen, TabCheck, TabModels }, panelW, 8);
            panel.style.marginLeft = t.Gap;
            if (wide)
            {
                var models = Kit.Card(12);
                models.style.width = 256;
                models.style.flexShrink = 0;
                models.style.marginRight = t.Gap;
                models.Add(_pages[TabModels]);
                main.Add(models);
            }
            main.Add(BuildBoardHost(2));
            main.Add(panel);
            page.Add(main);

            _bin.style.height = wide ? 128 : 112;
            _bin.style.marginTop = t.Gap;
            page.Add(_bin);
            ShowPage(_tab == TabParts || (wide && _tab == TabModels) ? TabBody : _tab);
        }

        /// <summary>Builds every page, and the tabbed panel with the ones that are asked for.</summary>
        private VisualElement BuildPanel(int[] ids, float width, float gap)
        {
            var panel = new VisualElement();
            panel.style.width = width;
            panel.style.flexShrink = 0;
            panel.style.minHeight = 0;
            _tabPages = ids;
            var tabs = new PicTab[ids.Length];
            for (int i = 0; i < ids.Length; i++) tabs[i] = PageTabs[ids[i]];
            _tabs = new Kit.BenchTabs(tabs, 0, i => ShowPage(_tabPages[i]));
            panel.Add(_tabs);
            var host = new VisualElement();
            host.style.flexGrow = 1;
            host.style.minHeight = 0;
            host.style.marginTop = gap;
            panel.Add(host);

            _pages = new VisualElement[5];
            MakeBin();
            _pages[TabParts] = _bin;
            float pad = Layout.Compact ? 4 : 8;
            _pages[TabBody] = BuildBodyPage(width - 2 * pad);
            _pages[TabScreen] = BuildScreenPage(width - 2 * pad);
            _pages[TabCheck] = BuildCheckPage(width - 2 * pad);
            _pages[TabModels] = BuildModelsPage();
            foreach (int id in ids)
            {
                _pages[id].style.flexGrow = 1;
                _pages[id].style.minHeight = 0;
                if (id != TabParts)
                {
                    // a quiet dark plate, so that the room behind does not show between the controls
                    _pages[id].style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.55f);
                    Kit.Radius(_pages[id], Theme.T.RadiusCtl);
                    Kit.Pad(_pages[id], pad);
                }
                host.Add(_pages[id]);
            }
            return panel;
        }

        private void ShowPage(int page)
        {
            _tab = page;
            if (page == TabBody) ShowPaints(false);
            int at = Array.IndexOf(_tabPages, page);
            if (at < 0) return;
            _tabs.Select(at, false);
            foreach (int id in _tabPages) _pages[id].style.display = id == page ? DisplayStyle.Flex : DisplayStyle.None;
            _board.ShowDisplay = page == TabScreen;
            if (page == TabModels) RebuildList();
        }

        /// <summary>Opens a page from code; one that is always on screen in this frame (the shelf, Wide's models) needs nothing.</summary>
        private void SelectTab(int page) { if (_tabs != null && Array.IndexOf(_tabPages, page) >= 0) ShowPage(page); }

        // ================================================================ header

        private VisualElement BuildHeader(bool narrow)
        {
            var h = new VisualElement();
            h.style.flexDirection = FlexDirection.Row;
            h.style.alignItems = Align.Center;
            h.style.height = Mathf.Max(44, Theme.T.CtlHPrimary);
            h.style.flexShrink = 0;

            // the model: its name opens the Models page (rename, copy, others)
            _nameBtn = new VisualElement { name = "bench-name" };
            _nameBtn.style.flexDirection = FlexDirection.Row;
            _nameBtn.style.alignItems = Align.Center;
            _nameBtn.style.height = 44;
            _nameBtn.style.minWidth = 44;
            _nameBtn.style.maxWidth = narrow ? 116 : Layout.Compact ? 180 : 320;
            _nameBtn.style.flexShrink = 1;
            _nameBtnLabel = Kit.Display("", Theme.FsBig, Theme.Text, true);
            Ellipsis(_nameBtnLabel);
            _nameBtn.Add(_nameBtnLabel);
            _statePic = Kit.Pic(null, 22);
            _statePic.style.marginLeft = 4;
            _nameBtn.Add(_statePic);
            if (_frame != Frame.Wide) _nameBtn.Add(new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 18, Theme.TextDim));
            Kit.Click(_nameBtn, () => { if (_frame == Frame.Wide) _name.Focus(); else SelectTab(TabModels); });
            Kit.BenchTip(_nameBtn, () =>
            {
                string pic;
                return _d == null ? "" : _d.Name + ": " + BenchModel.Status(G, _d, out pic).ToLowerInvariant() + ". Your other phones are on the Models page.";
            });
            h.Add(_nameBtn);

            _star = new Kit.StatPill("icons/star", "", null, true) { name = "bench-star" };
            _star.style.height = 44;
            _star.style.marginLeft = 6;
            Kit.Radius(_star, Theme.T.RadiusCtl);
            Kit.Click(_star, OpenStar);
            h.Add(_star);

            // the tools, or the part in hand
            _headTools = Bar();
            _headTools.style.justifyContent = Justify.FlexEnd;
            _btnAuto = Kit.BenchTool("icons/act_auto", AutoArrange, () => "Tidy up" + (Layout.Touch ? "" : " (A)") + ": packs the parts so that more battery fits. A careful hand can still beat it.");
            MakeHistoryButtons();
            _btnMore = Kit.BenchTool(Kit.BenchGlyph.More, OpenMore, () => "More: best parts, copy, delete.");
            _headTools.Add(_btnAuto);
            _headTools.Add(_btnBefore);
            _headTools.Add(_btnMore);
            h.Add(_headTools);
            BuildSelBar(narrow);
            h.Add(_selBar);
            _btnUndo.style.marginLeft = 6;
            h.Add(_btnUndo);

            // [Build it  coin $35k  clock 5]
            _buildClock = !narrow;
            _btnBuild = Kit.ActionButton("Build it", null, Primary, Kit.BtnKind.Primary, "");
            _btnBuild.name = "bench-build";
            _btnBuild.style.flexShrink = 0;
            _btnBuild.style.marginLeft = 6;
            _btnBuildState = Kit.Pic("icons/state_bad", 24);
            _btnBuildState.style.marginRight = 6;
            _btnBuildState.style.display = DisplayStyle.None;
            _btnBuild.Insert(0, _btnBuildState);
            _buildClockPic = Kit.Pic("icons/stat_time", 20);
            _buildClockPic.style.marginLeft = 8;
            _btnBuild.Add(_buildClockPic);
            _buildWeeks = Kit.Display("", Theme.Fs);
            _buildWeeks.style.color = StyleKeyword.Null;
            _buildWeeks.style.fontSize = StyleKeyword.Null;
            _buildWeeks.style.marginLeft = 3;
            _buildWeeks.pickingMode = PickingMode.Ignore;
            _btnBuild.Add(_buildWeeks);
            Kit.BenchTip(_btnBuild, PrimaryWhy);
            h.Add(_btnBuild);
            return h;
        }

        private static VisualElement Bar()
        {
            var bar = new VisualElement();
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.flexGrow = 1; bar.style.flexShrink = 1; bar.style.flexBasis = 0;
            bar.style.minWidth = 0;
            bar.RegisterCallback<GeometryChangedEvent>(_ => { foreach (var c in bar.Children()) if (c.ClassListContains("df-picbtn")) c.style.marginLeft = 6; });
            return bar;
        }

        /// <summary>The part in hand: its picture and name, then turn, take out, about, done.</summary>
        private void BuildSelBar(bool narrow)
        {
            _selBar = Bar();
            _selBar.style.marginLeft = 8;
            _selPic = Kit.Pic(null, narrow ? 28 : 40);
            _selBar.Add(_selPic);
            _selName = Kit.Display("", Theme.Fs, Theme.Text, true);
            Ellipsis(_selName);
            _selName.style.marginLeft = 4;
            _selName.style.flexGrow = 1;
            _selBar.Add(_selName);
            _btnRotate = Kit.BenchTool("icons/act_rotate", () => _board.RotateSelected(), () => Layout.Touch ? "Turn it. While you drag a part, a second finger turns it too." : "Turn it (R, or right-click).");
            _btnRemove = Kit.BenchTool("icons/act_remove", () => _board.RemoveSelected(), () => "Take it out" + (Layout.Touch ? "" : " (Del)") + ". Dragging it off the board does the same.");
            _btnInfo = Kit.BenchTool(Kit.BenchGlyph.Info, () =>
            {
                int k = _board.ArmedKind >= 0 ? _board.ArmedKind : _board.BatteryTool ? SlotBattery : _board.Selection >= 0 && _board.Selection < _d.Parts.Count ? _d.Parts[_board.Selection].Kind : -1;
                if (k >= 0) OpenPart(k);
            }, () => "About this part.");
            _btnDone = Kit.BenchTool(Kit.BenchGlyph.Done, () => { if (!_board.Disarm()) _board.Deselect(); }, () => "Done.", Theme.Lime);
            _selBar.Add(_btnRotate); _selBar.Add(_btnRemove); _selBar.Add(_btnInfo); _selBar.Add(_btnDone);
            _selBar.style.display = DisplayStyle.None;
        }

        private static void Ellipsis(Label l)
        {
            l.style.flexShrink = 1;
            l.style.minWidth = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.overflow = Overflow.Hidden;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.AddToClassList("df-ellipsis");
            l.pickingMode = PickingMode.Ignore;
        }

        /// <summary>The header shows the tools, or the part that is selected or being placed.</summary>
        private void RefreshSelection()
        {
            if (_selBar == null || _board == null || _d == null) return;
            int i = _board.Selection;
            bool sel = i >= 0 && i < _d.Parts.Count, armed = _board.ArmedKind >= 0, battery = _board.BatteryTool;
            bool on = sel || armed || battery;
            _selBar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _headTools.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            if (!on) return;
            int kind = armed ? _board.ArmedKind : sel ? _d.Parts[i].Kind : -1;
            _selPic.Key = kind < 0 ? ArtKeys.Cells(_d.CellsTier) : PartKey(kind);
            _selName.text = kind < 0 ? "Battery" : BenchModel.PartName[kind];
            bool square = !sel || _d.Parts[i].W == _d.Parts[i].H;
            _btnRotate.style.display = sel && !_locked && !square ? DisplayStyle.Flex : DisplayStyle.None;
            _btnRemove.style.display = sel && !_locked ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private string PartKey(int kind) { return ArtKeys.Part((PartKind)kind, kind == (int)PartKind.Soc ? _d.SocTier : kind == (int)PartKind.Radio ? _d.RadioTier : 1); }

        /// <summary>The three dots: the actions that are not needed every minute.</summary>
        private void OpenMore()
        {
            if (_d == null) return;
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            row.style.justifyContent = Justify.Center;
            VisualElement card = null;
            void Item(string key, string title, string line, bool on, Action a)
            {
                var c = new Kit.PicCard(key, title, line, () => { if (!on) return; Shell.CloseModal(card); a(); });
                c.style.width = 150;
                c.style.marginRight = 8; c.style.marginBottom = 8;
                if (!on) c.style.opacity = 0.5f;
                row.Add(c);
            }
            bool better = !_locked && CanUpgrade();
            Item("icons/state_new", "Best parts", better ? "All your newest ones" : "It has them already", better, Upgrade);
            Item("icons/act_copy", "Copy", "A new one to change", true, Duplicate);
            Item("parts/phone_back", "Models", "Your other phones", true, () => SelectTab(TabModels));
            Item("icons/act_remove", "Delete", _locked ? "Built phones stay" : "Throw this one away", !_locked, DeleteAsk);
            card = Shell.OpenSheet(_d.Name, row, 700, true);
        }

        // ================================================================ board and shelf

        private VisualElement BuildBoardHost(int orient)
        {
            _boardHost = new VisualElement();
            _boardHost.style.flexGrow = 1;
            _boardHost.style.minWidth = 0;
            _boardHost.style.minHeight = 0;
            _boardHost.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.35f);
            Kit.Radius(_boardHost, Theme.T.Radius);
            _boardHost.style.overflow = Overflow.Hidden;
            _board = new BenchBoard();
            _board.Orient = orient;
            _board.MiniPicks = new List<int>();
            _board.Eval = d => G.Evaluate(d);
            _board.BeforeEdit += () => _boardPre = _d != null ? _d.Clone() : null;
            _board.Edited += OnBoardEdited;
            _board.SelectionChanged += OnSelectionChanged;
            _board.Float = ShowFloat;
            _board.Missed = k => k == PartKind.Radio && PlaceMissing();
            _boardHost.Add(_board);
            _empty = Kit.Empty("parts/phone_unfinished", "No phone here yet", "New phone", () => { if (_frame == Frame.Wide) NewFromPreset(1); else SelectTab(TabModels); });
            _empty.style.position = Position.Absolute;
            _empty.style.left = _empty.style.right = _empty.style.top = _empty.style.bottom = 4;
            _empty.style.display = DisplayStyle.None;
            _boardHost.Add(_empty);
            return _boardHost;
        }

        private void MakeBin()
        {
            bool row = _frame != Frame.Compact;
            _bin = new BenchBin(row) { TowardBoard = row ? 0 : -1 };
            _bin.BeginDrag = (k, id, pos, touch, moved) => _board.BeginExternalDrag(k, id, pos, touch, moved);
            _bin.Tapped = TapTile;
        }

        // ================================================================ the Body page

        /// <summary>The phone in 3D, large, beside its three sizes and twelve colours.</summary>
        private VisualElement BuildBodyPage(float width)
        {
            bool compact = Layout.Compact;
            float figure = compact ? 50 : 80;
            float steps = 48 + 2 * Theme.T.Stepper + figure + (compact ? 6 : 10);
            bool side = width - steps - 6 >= 88;
            var page = new VisualElement();
            var view = BuildTurntable();
            var scroll = Kit.Scroll();
            if (side)
            {
                page.style.flexDirection = FlexDirection.Row;
                view.style.flexGrow = 1;
                view.style.flexBasis = 0;
                view.style.marginRight = 6;
                scroll.style.width = steps;
                scroll.style.flexGrow = 0;
                scroll.style.flexShrink = 0;
                page.Add(view);
                page.Add(scroll);
            }
            else
            {
                view.style.height = 130;
                scroll.Add(view);
                page.Add(scroll);
            }
            var all = new VisualElement();
            _bodyControls = all;
            var c = _sizes = new VisualElement();
            all.Add(c);
            _stW = SizeRow(c, "parts/size_width", new Kit.Stepper(0, 0, 1, 1, v => v.ToString("0"), v => Chassis("width", () => _d.W = Math.Round(v)), 0, figure),
                () => "Width: " + _d.W.ToString("0") + " mm. A wider phone has room for more battery and stays cooler, but it is heavier and costs more. " + Bench.Cols(_d) + " cells fit across.");
            _stH = SizeRow(c, "parts/size_height", new Kit.Stepper(0, 0, 1, 1, v => v.ToString("0"), v => Chassis("height", () => _d.H = Math.Round(v)), 0, figure),
                () => "Height: " + _d.H.ToString("0") + " mm. A taller phone has room for more battery. " + Bench.Rows(_d) + " cells fit along it. Better ways of building allow taller ones.");
            _stT = SizeRow(c, "parts/size_thick", new Kit.Stepper(0, 0, 1, 0.5f, v => v.ToString("0.#"), v => Chassis("thickness", () => _d.T = Math.Round(v * 2) / 2.0), 0, figure),
                () => "Thickness: " + _d.T.ToString("0.0") + " mm. Thicker holds more battery and stays cooler. Every millimetre over " + Defs.TRef(G.Year).ToString("0") + " makes it feel clumsier (4% off its build).");
            _stT[_stT.childCount - 1].name = "body-thicker";
            _paints = BuildColours(null, 32);
            all.Add(_paints);
            scroll.Add(all);
            if (compact && side)
            {
                // no room for both beside the phone: one button swaps the sizes for the twelve colours
                _stT.parent.style.marginBottom = 0;
                _btnPaint = Kit.BenchTool("parts/size_width", () => ShowPaints(_paints.style.display == DisplayStyle.None), () => "Its colour, or its size.");
                var dots = new VisualElement { name = "paint-dots", pickingMode = PickingMode.Ignore };
                dots.style.flexDirection = FlexDirection.Row;
                dots.style.flexWrap = Wrap.Wrap;
                dots.style.width = 30; dots.style.height = 30;
                foreach (int i in new[] { FirstColours[0], FirstColours[1], FirstColours[2], FirstColours[5] })
                {
                    var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                    dot.style.width = dot.style.height = 13;
                    dot.style.marginLeft = dot.style.marginTop = dot.style.marginRight = dot.style.marginBottom = 1;
                    dot.style.backgroundColor = Theme.Shells[i];
                    Kit.Radius(dot, 6.5f);
                    dots.Add(dot);
                }
                _btnPaint.Add(dots);
                _btnPaint.style.position = Position.Absolute;
                _btnPaint.style.left = 0; _btnPaint.style.bottom = 0;
                view.Q("bench-front").style.display = DisplayStyle.None;   // it faces front by itself, and a double tap does it too
                _btnXray.style.right = 0; _btnXray.style.bottom = 0;
                view.Add(_btnPaint);
                ShowPaints(false);
            }
            return page;
        }

        /// <summary>Phones: the colours or the sizes beside the phone. Elsewhere both are there.</summary>
        private void ShowPaints(bool on)
        {
            if (_btnPaint == null) return;
            _paints.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _sizes.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
            _btnPaint.Q<Picture>().style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _btnPaint.Q("paint-dots").style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private Kit.Stepper SizeRow(VisualElement c, string pic, Kit.Stepper st, Func<string> tip)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 6;
            var p = new VisualElement();
            p.style.width = 44; p.style.height = 44;
            p.style.marginRight = 4;
            p.style.flexShrink = 0;
            p.Add(Kit.Pic(pic, 44));
            Kit.BenchTapTip(p, () => _d == null ? "" : tip());
            row.Add(p);
            row.Add(st);
            c.Add(row);
            return st;
        }

        /// <summary>The colour dots; which: only some of them (the first phone's row).</summary>
        private VisualElement BuildColours(int[] which, float dot)
        {
            var sw = new VisualElement();
            sw.style.flexDirection = FlexDirection.Row;
            sw.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < (which != null ? which.Length : Theme.Shells.Length); i++)
            {
                int idx = which != null ? which[i] : i;
                var s = new Kit.BenchSwatch(Theme.Shells[idx], dot, () => { SetColour(idx); });
                Kit.BenchTip(s, () => Theme.ShellNames[idx]);
                if (which == null) _swatches.Add(s);
                s.userData = idx;
                sw.Add(s);
            }
            return sw;
        }

        /// <summary>The turntable: a drag turns it; the corner buttons face it front and look inside.</summary>
        private VisualElement BuildTurntable()
        {
            _viewHost = new VisualElement { name = "bench-view" };
            _viewHost.style.overflow = Overflow.Hidden;
            _viewHost.style.minWidth = 0;
            Kit.Radius(_viewHost, Theme.T.Radius);
            var w = Theme.W;
            Kit.PaintGradient(_viewHost, w.CardLight, w.Bottom);
            var app = GameApp.I;
            // the studio's picture is square and a phone is tall: the square fills the height and its empty sides are cut
            VisualElement view = app != null && app.Preview != null && app.Preview.Target != null ? DevicePreview.View(app.Preview.Target) : new BenchShellSketch(() => _d);
            view.style.position = Position.Absolute;
            view.pickingMode = PickingMode.Ignore;
            _viewHost.Add(view);
            _viewHost.RegisterCallback<GeometryChangedEvent>(e =>
            {
                float s = Mathf.Max(e.newRect.width, Mathf.Min(e.newRect.height, e.newRect.width * 1.9f));
                s = Mathf.Min(s, e.newRect.height);
                view.style.width = s; view.style.height = s;
                view.style.left = (e.newRect.width - s) / 2;
                view.style.top = (e.newRect.height - s) / 2;
            });
            float lastX = 0;
            Kit.Hit(_viewHost);
            _viewHost.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || (e.target != _viewHost)) return;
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

            var front = Kit.BenchTool(Kit.BenchGlyph.Front, () => { var pv = GameApp.I != null ? GameApp.I.Preview : null; if (pv != null) pv.FaceFront(0.6f, true); }, () => "Face it front. Drag the phone to turn it.");
            _btnXray = Kit.BenchTool("parts/phone_exploded", ToggleXray, () => "Look inside" + (Layout.Touch ? "." : " (X)."), 34);
            front.name = "bench-front";
            front.style.position = Position.Absolute; front.style.left = 4; front.style.bottom = 4;
            _btnXray.style.position = Position.Absolute; _btnXray.style.right = 4; _btnXray.style.bottom = 4;
            _btnXray.style.backgroundColor = _xray ? Theme.AmberDeep : Theme.Raised2;
            _viewHost.Add(front);
            _viewHost.Add(_btnXray);
            return _viewHost;
        }

        // ================================================================ the Screen page

        /// <summary>The kind of screen and its size, then the three kinds of keys.</summary>
        private VisualElement BuildScreenPage(float width)
        {
            var scroll = Kit.Scroll();
            var c = new VisualElement();
            _screenControls = c;
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            _displayTile = new VisualElement { name = "part-screen" };
            float tile = Layout.Compact ? 64 : 84;
            var pic = Kit.PicTile(ArtKeys.Display(1), tile, ArtKeys.DisplayC);
            _displayPic = pic.Q<Picture>();
            _displayTile.Add(pic);
            _displayTile.style.width = tile; _displayTile.style.height = tile;
            _displayTile.style.flexShrink = 0;
            _displayTile.style.marginRight = 8;
            Kit.Click(_displayTile, () => { if (!_locked && Better(TierDisplay)) PutBestIn(TierDisplay, _displayTile); else OpenPart(SlotDisplay); });
            if (!Layout.Touch) Kit.BenchTip(_displayTile, () => "The kind of screen. Click for others.");
            top.Add(_displayTile);
            var size = new VisualElement();
            _stDiag = SizeRow(size, "parts/size_screen", new Kit.Stepper(0, 0, 1, 0.1f, v => v.ToString("0.0") + "\"", v => Chassis("screen size", () => _d.Diagonal = Math.Round(v * 10) / 10.0)), DiagWhy);
            if (width < 64 + 8 + 48 + 152) size[0][0].style.display = DisplayStyle.None;   // the smallest phones: no room for the picture beside the buttons
            size[0].style.marginBottom = 0;
            top.Add(size);
            c.Add(top);

            _inputRow = new VisualElement();
            _inputRow.style.flexDirection = FlexDirection.Row;
            _inputRow.style.marginTop = 8;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var card = new Kit.PicCard(BenchModel.InputPic[i], BenchModel.InputName[i], null, () => PickInput(idx), false, Layout.Compact ? 48 : 72);
                card.style.flexGrow = 1; card.style.flexBasis = 0; card.style.minWidth = 0;
                card.Title.style.fontSize = Theme.T.FsTiny;
                if (i > 0) card.style.marginLeft = 6;
                if (!Layout.Touch) Kit.BenchTip(card, () => InputWhy(idx));
                _inputs[i] = card;
                _inputRow.Add(card);
            }
            c.Add(_inputRow);
            scroll.Add(c);
            return scroll;
        }

        private string InputWhy(int i)
        {
            string s = BenchModel.InputName[i] + ": takes " + Defs.InputZoneMm[i].ToString("0") + " mm of the front. Smaller keys leave more room inside.";
            return Defs.InputAssemblyTier[i] > G.S.Tiers[(int)TrackId.Assembly] ? s + "\nInvent \"" + Defs.Tier(TrackId.Assembly, Defs.InputAssemblyTier[i]).Name + "\" first (Building " + Defs.InputAssemblyTier[i] + ")." : s;
        }

        private void PickInput(int i)
        {
            if (_d == null || _locked || _d.Input == i) return;
            if (Defs.InputAssemblyTier[i] > G.S.Tiers[(int)TrackId.Assembly])
            {
                Sfx.Error();
                Shell.Toast("Invent better building first", Theme.Warn, ArtKeys.Tier(TrackId.Assembly, Defs.InputAssemblyTier[i]), () => Shell.Show(ScreenId.Research));
                return;
            }
            Chassis("keys", () => _d.Input = i);
        }

        // ================================================================ the Check page

        /// <summary>Pip's advice, what to fix, who would buy it at which price, and what those buyers expect.</summary>
        private VisualElement BuildCheckPage(float width)
        {
            var scroll = Kit.Scroll();
            var pip = new VisualElement();
            pip.style.flexDirection = FlexDirection.Row;
            pip.style.alignItems = Align.Center;
            pip.style.marginBottom = 6;
            _pipPic = Kit.Pic("people/pip_think", 56);
            pip.Add(_pipPic);
            _pipText = Kit.Text("", Theme.FsSmall, Theme.OnAmber);
            _pipText.style.flexGrow = 1; _pipText.style.flexShrink = 1; _pipText.style.flexBasis = 0;
            _pipText.style.backgroundColor = Theme.Text;
            _pipText.style.marginLeft = 6;
            _pipText.style.paddingLeft = _pipText.style.paddingRight = 10;
            _pipText.style.paddingTop = _pipText.style.paddingBottom = 6;
            Kit.Radius(_pipText, 12);
            pip.Add(_pipText);
            scroll.Add(pip);

            _issues = new VisualElement();
            scroll.Add(_issues);

            _priceRow = new VisualElement();
            _priceRow.style.flexDirection = FlexDirection.Row;
            _priceRow.style.alignItems = Align.Center;
            var band = new VisualElement();
            band.style.width = 56; band.style.height = 56;
            band.style.flexShrink = 0;
            band.style.marginRight = 6;
            _bandPic = Kit.Pic(ArtKeys.Band(1), 56);
            band.Add(_bandPic);
            Kit.BenchTapTip(band, PriceWhy);
            _priceRow.Add(band);
            bool roomy = width >= 62 + 4 * Theme.T.Stepper + 90;
            _stPrice = new Kit.Stepper(149, 19, 2999, 1, v => "$" + v.ToString("0"), v => Edit("price", () => _d.PlannedPrice = Math.Round(v)), roomy ? 10 : 0);
            _priceRow.Add(_stPrice);
            scroll.Add(_priceRow);

            _must = new VisualElement();
            _must.style.flexDirection = FlexDirection.Row;
            _must.style.flexWrap = Wrap.Wrap;
            scroll.Add(_must);
            return scroll;
        }

        // ================================================================ the Models page

        /// <summary>Your phones as pictures, three starting shapes, the name, and copy / delete.</summary>
        private VisualElement BuildModelsPage()
        {
            var scroll = Kit.Scroll();
            _list = new VisualElement();
            _list.style.flexDirection = FlexDirection.Row;
            _list.style.flexWrap = Wrap.Wrap;
            scroll.Add(_list);

            var tools = new VisualElement();
            tools.style.flexDirection = FlexDirection.Row;
            tools.style.alignItems = Align.Center;
            _name = new TextField { isDelayed = true, maxLength = 24 };
            _name.AddToClassList("df-field");
            _name.style.flexGrow = 1; _name.style.flexShrink = 1; _name.style.minWidth = 0;
            _name.style.marginLeft = _name.style.marginRight = 0;
            _name.RegisterValueChangedCallback(e =>
            {
                if (_d == null || _locked) return;
                string n = (e.newValue ?? "").Trim();
                if (n.Length == 0) { _name.SetValueWithoutNotify(_d.Name); return; }
                _d.Name = n;
                _nameBtnLabel.text = n;
                RebuildList();
            });
            tools.Add(_name);
            _btnCopy = Kit.BenchTool("icons/act_copy", Duplicate, () => "Copy" + (Layout.Touch ? "" : " (Ctrl+D)") + ": a new phone that starts like this one.");
            _btnDelete = Kit.BenchTool("icons/act_remove", DeleteAsk, () => _locked ? "Built phones cannot be deleted." : "Delete this one.");
            _btnCopy.style.marginLeft = 6; _btnDelete.style.marginLeft = 6;
            tools.Add(_btnCopy);
            tools.Add(_btnDelete);
            scroll.Add(tools);

            // a new phone from a shape
            var presets = new VisualElement();
            presets.style.flexDirection = FlexDirection.Row;
            presets.style.marginTop = 8;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var card = new Kit.PicCard(BenchModel.PresetPic[i], BenchModel.PresetNames[i], null, () => NewFromPreset(idx), false, 56);
                card.name = "preset-" + i;
                card.style.flexGrow = 1; card.style.flexBasis = 0; card.style.minWidth = 0;
                Kit.Pad(card, 2);
                card.style.backgroundColor = Theme.Raised2;
                Kit.Border(card, Theme.Raised2, 2);
                card.Title.style.fontSize = Theme.T.FsTiny;
                card.Title.style.whiteSpace = WhiteSpace.NoWrap;
                if (i > 0) card.style.marginLeft = 4;
                var plus = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Plus, 22, Theme.Amber);
                plus.style.position = Position.Absolute; plus.style.right = 2; plus.style.top = 2;
                card.Add(plus);
                Kit.BenchTip(card, () => "New phone, " + BenchModel.PresetNames[idx].ToLowerInvariant() + ": " + BenchModel.PresetBlurbs[idx]);
                presets.Add(card);
            }
            scroll.Add(presets);
            return scroll;
        }
    }
}
