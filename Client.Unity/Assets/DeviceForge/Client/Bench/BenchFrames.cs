using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Bench's three frames (docs/LAYOUT.md §4.2). Each frame builds every widget the refresh code touches; only
    /// where they are parented differs. See BenchScreen.cs for the shared pieces, refresh and edits.
    /// </summary>
    public sealed partial class BenchScreen
    {
        private const int TabParts = 0, TabShell = 1, TabSpecs = 2, TabIssues = 3, TabDesigns = 4;

        // Compact
        private Kit.BenchTabs _compactTabs;
        private VisualElement[] _pages;
        private ScrollView _specsScroll;
        private VisualElement _headMid, _nameBtn;
        private Label _nameBtnLabel, _estChip;
        private Button _moreBtn;
        private readonly HashSet<int> _issuesOpened = new HashSet<int>();
        // Regular
        private VisualElement _issueStrip, _issuePop, _designsPane, _designsSheet;
        private Label _issueStripLabel;
        private Icon _issueStripIcon;

        private enum PaneMode { Column, Tab, Sheet }

        // ================================================================ Wide (today's desktop layout, plus the selection toolbar and steppers)

        private void BuildWide(VisualElement root)
        {
            MakeHeaderParts();
            var h = Kit.Row(12);
            h.style.height = 52;
            h.style.flexShrink = 0;
            h.Add(new Icon(IconKind.Bench, 28, Theme.Amber));
            _name.style.width = 260;
            StyleBigName(24);
            h.Add(_name);
            h.Add(_chips);
            h.Add(Kit.Spacer());
            _toolingLine.style.marginRight = 6;
            h.Add(_toolingLine);
            h.Add(_btnAuto);
            h.Add(_btnUpgrade);
            h.Add(_btnDup);
            _btnPrimary.style.minWidth = 190;
            h.Add(_btnPrimary);
            root.Add(h);

            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.marginTop = 14;
            main.style.minHeight = 0;

            // designs
            var list = Kit.Card(12);
            list.style.width = 214;
            list.style.flexShrink = 0;
            list.style.marginRight = 14;
            var head = Kit.Row(6);
            head.Add(Kit.Caps("Designs"));
            list.Add(head);
            list.Add(BuildDesignsPane(PaneMode.Column));
            main.Add(list);

            // centre: bin, board (+ selection toolbar), issues
            var centre = Kit.Card(14);
            centre.style.flexGrow = 1;
            centre.style.flexDirection = FlexDirection.Row;
            centre.style.marginRight = 14;
            centre.style.minWidth = 0;
            MakeBin(Layout.Touch, 1);
            if (_bin.Rows) _bin.style.width = 260;
            centre.Add(_bin);
            var boardCol = new VisualElement();
            boardCol.style.flexGrow = 1;
            boardCol.style.minWidth = 0;
            boardCol.style.marginLeft = 12; boardCol.style.marginRight = 12;
            boardCol.Add(BuildBoardHost(true));
            var sel = BuildSelBar(false);
            sel.style.marginTop = 8;
            sel.style.flexShrink = 0;
            boardCol.Add(sel);
            centre.Add(boardCol);
            var issues = new VisualElement();
            issues.style.width = 236;
            issues.style.flexShrink = 0;
            var ih = Kit.Row(8);
            ih.Add(Kit.Caps("Issues"));
            ih.Add(Kit.Spacer());
            _issuesCount = Kit.Display("", 12, Theme.TextDim);
            ih.Add(_issuesCount);
            ih.style.marginBottom = 8;
            issues.Add(ih);
            var iscroll = Kit.Scroll();
            _issues = iscroll.contentContainer;
            issues.Add(iscroll);
            centre.Add(issues);
            main.Add(centre);

            // shell
            var card = Kit.Card(14);
            card.style.width = 444;
            card.style.flexShrink = 0;
            var sh = Kit.Row(8);
            sh.Add(Kit.Caps("Shell"));
            sh.Add(Kit.Text("the outside, turning", 12, Theme.TextDim));
            sh.Add(Kit.Spacer());
            sh.Add(MakeFrontButton());
            sh.Add(MakeXrayButton());
            sh.style.flexShrink = 0;   // 44 u buttons: the header row must not be squeezed by the scroll below
            card.Add(sh);
            var top = Kit.Row(14, Align.FlexStart);
            top.style.marginTop = 8;
            top.style.flexShrink = 0;   // the controls below scroll; the turntable keeps its full height
            top.Add(BuildTurntable(224));
            var spec = BuildSpecBlock(false);
            var colours = BuildColours(22);
            colours.style.marginTop = 14;
            spec.Add(colours);
            top.Add(spec);
            card.Add(top);
            var scroll = Kit.Scroll();
            scroll.style.marginTop = 10;
            _controls = scroll.contentContainer;
            BuildControls(_controls);
            card.Add(scroll);
            main.Add(card);
            root.Add(main);

            _gauges = new BenchGauges(BenchGauges.Look.Strip);
            _gauges.style.marginTop = 14;
            root.Add(_gauges);
            root.Add(BuildBottom());
        }

        /// <summary>The model name as a borderless title that turns into a field on focus (Wide, Regular).</summary>
        private void StyleBigName(int size)
        {
            bool styled = false;
            _name.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (styled) return;
                var input = _name.Q("unity-text-input");
                if (input == null) return;
                styled = true;
                input.style.fontSize = size;
                Fonts.ApplyDisplayBold(input);
                input.style.backgroundColor = new Color(0, 0, 0, 0);
                Kit.Border(input, new Color(0, 0, 0, 0));
            });
            _name.RegisterCallback<FocusInEvent>(_ => { var i = _name.Q("unity-text-input"); if (i != null && !_locked) { i.style.backgroundColor = Theme.Ink; Kit.Border(i, Theme.AmberDeep); } });
            _name.RegisterCallback<FocusOutEvent>(_ => { var i = _name.Q("unity-text-input"); if (i != null) { i.style.backgroundColor = new Color(0, 0, 0, 0); Kit.Border(i, new Color(0, 0, 0, 0)); } });
        }

        // ================================================================ Regular (tablets, laptops at 150-200%)

        private void BuildRegular(VisualElement root)
        {
            MakeHeaderParts();
            var t = Theme.T;
            var cs = Shell.ContentSize;
            var h = Kit.Row(10);
            h.style.height = 56;
            h.style.flexShrink = 0;
            h.Add(new Icon(IconKind.Bench, 24, Theme.Amber));
            _name.style.width = 200;
            _name.style.flexShrink = 1;
            StyleBigName(t.FsBig);
            h.Add(_name);
            var designs = Kit.BenchToolButton(Kit.BenchGlyph.Caret, "", OpenDesignsSheet);
            Kit.BenchTip(designs, () => "Your designs: switch, start one from a preset, duplicate or delete.");
            h.Add(designs);
            h.Add(_chips);
            h.Add(Kit.Spacer());
            if (cs.x >= 1100) h.Add(_toolingLine);
            h.Add(_btnAuto);
            h.Add(_btnUpgrade);
            if (cs.x >= 1060) h.Add(_btnDup);
            h.Add(_btnPrimary);
            root.Add(h);

            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.marginTop = t.Gap;
            main.style.minHeight = 0;

            // parts bin
            var binCard = Kit.Card(12);
            binCard.style.width = cs.x >= 1100 ? 288 : 256;
            binCard.style.flexShrink = 0;
            binCard.style.marginRight = t.Gap;
            var bh = Kit.Row(8);
            bh.Add(Kit.Caps("Parts"));
            bh.Style(s => s.marginBottom = 6);
            binCard.Add(bh);
            MakeBin(true, 1);
            binCard.Add(_bin);
            main.Add(binCard);

            // board: issues strip, the board, the selection toolbar
            var boardCard = Kit.Card(12);
            boardCard.style.flexGrow = 1;
            boardCard.style.minWidth = 0;
            boardCard.style.marginRight = t.Gap;
            var strip = Kit.Row(6);
            strip.style.flexShrink = 0;
            strip.Add(BuildHistoryButtons(cs.x >= 1100));
            var issueStrip = BuildIssueStrip();
            issueStrip.style.flexGrow = 1; issueStrip.style.flexShrink = 1; issueStrip.style.flexBasis = 0; issueStrip.style.minWidth = 0;
            strip.Add(issueStrip);
            boardCard.Add(strip);
            var hostWrap = new VisualElement();
            hostWrap.style.flexGrow = 1;
            hostWrap.style.minHeight = 0;
            hostWrap.style.marginTop = 6;
            hostWrap.Add(BuildBoardHost(false));
            _issuePop = BuildIssuePop();
            hostWrap.Add(_issuePop);
            boardCard.Add(hostWrap);
            var sel = BuildSelBar(false);
            sel.style.marginTop = 6;
            sel.style.flexShrink = 0;
            sel.style.minHeight = t.MinTarget;
            boardCard.Add(sel);
            main.Add(boardCard);

            // shell panel
            var card = Kit.Card(12);
            card.style.width = Mathf.Clamp(cs.x * 0.335f, 316, 457);
            card.style.flexShrink = 0;
            var sh = Kit.Row(8);
            sh.Add(Kit.Caps("Shell"));
            sh.Add(Kit.Spacer());
            sh.Add(MakeFrontButton());
            sh.Add(MakeXrayButton());
            sh.style.flexShrink = 0;   // 44 u buttons: the header row must not be squeezed by the scroll below
            card.Add(sh);
            var scroll = Kit.Scroll();
            scroll.style.marginTop = 8;
            var top = Kit.Row(12, Align.FlexStart);
            top.Add(BuildTurntable(cs.y < 700 ? 132 : 156));
            top.Add(BuildSpecBlock(false));
            scroll.Add(top);
            var colours = BuildColours(28);
            colours.style.marginTop = 10;
            scroll.Add(colours);
            var controls = new VisualElement();
            controls.style.marginTop = 2;   // the 44 u price caption brings its own air
            _controls = controls;
            BuildControls(controls);
            scroll.Add(controls);
            card.Add(scroll);
            main.Add(card);
            root.Add(main);

            _gauges = new BenchGauges(_dense ? BenchGauges.Look.Dense : BenchGauges.Look.Strip);
            _gauges.style.marginTop = t.Gap;
            root.Add(_gauges);
            root.Add(BuildBottom());

            // the designs pane lives in a sheet (▾), built now so the refresh code always has its widgets
            _designsPane = BuildDesignsPane(PaneMode.Sheet);
        }

        private VisualElement BuildIssueStrip()
        {
            var s = new VisualElement();
            s.style.flexDirection = FlexDirection.Row;
            s.style.alignItems = Align.Center;
            s.style.minHeight = Theme.T.MinTarget;
            s.style.flexShrink = 0;
            s.style.paddingLeft = 10; s.style.paddingRight = 6;
            s.style.backgroundColor = Theme.Raised;
            Kit.Radius(s, Theme.T.RadiusCtl);
            _issueStripIcon = new Icon(IconKind.Check, 18, Theme.Lime);
            _issueStripIcon.pickingMode = PickingMode.Ignore;
            s.Add(_issueStripIcon);
            var cap = Kit.Caps("Issues");
            cap.style.marginLeft = 8;
            cap.pickingMode = PickingMode.Ignore;
            s.Add(cap);
            _issueStripLabel = Kit.Text("", Theme.FsSmall, Theme.Text);
            _issueStripLabel.style.marginLeft = 10;
            _issueStripLabel.style.flexGrow = 1;
            _issueStripLabel.style.flexShrink = 1;
            _issueStripLabel.style.minWidth = 0;
            _issueStripLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _issueStripLabel.style.overflow = Overflow.Hidden;
            _issueStripLabel.style.textOverflow = TextOverflow.Ellipsis;
            _issueStripLabel.AddToClassList("df-ellipsis");
            _issueStripLabel.pickingMode = PickingMode.Ignore;
            s.Add(_issueStripLabel);
            var caret = new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 20, Theme.TextDim);
            s.Add(caret);
            Kit.Click(s, ToggleIssuePop);
            _issueStrip = s;
            return s;
        }

        private VisualElement BuildIssuePop()
        {
            var pop = Kit.Card(10);
            pop.style.position = Position.Absolute;
            pop.style.left = 0; pop.style.right = 0; pop.style.top = 0;
            pop.style.maxHeight = Length.Percent(80);
            pop.style.backgroundColor = Theme.Raised2;
            Kit.Border(pop, Theme.Hairline);
            var head = Kit.Row(8);
            head.Add(Kit.Caps("Issues"));
            head.Add(Kit.Spacer());
            _issuesCount = Kit.Display("", 12, Theme.TextDim);
            head.Add(_issuesCount);
            head.Add(Kit.BenchToolButton(Kit.BenchGlyph.Remove, "", () => CloseIssuePop(), Kit.BtnKind.Ghost));
            pop.Add(head);
            var sc = Kit.Scroll();
            sc.style.marginTop = 6;
            sc.style.flexShrink = 1;
            _issues = sc.contentContainer;
            pop.Add(sc);
            pop.style.display = DisplayStyle.None;
            return pop;
        }

        private void ToggleIssuePop()
        {
            if (_issuePop == null) return;
            bool open = _issuePop.style.display != DisplayStyle.Flex;
            _issuePop.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            if (open) Tween.FadeIn(_issuePop, 0.14f);
        }

        /// <summary>Closes the Regular issues popover. True if it was open.</summary>
        private bool CloseIssuePop()
        {
            if (_issuePop == null || _issuePop.style.display != DisplayStyle.Flex) return false;
            _issuePop.style.display = DisplayStyle.None;
            return true;
        }

        private void OpenDesignsSheet()
        {
            if (_designsPane == null) { SelectTab(TabDesigns); return; }
            RebuildList();
            _designsSheet = Shell.OpenSheet("Designs", _designsPane, 560, true);
        }

        // ================================================================ Compact (phones: Stage+Panel)

        private void BuildCompact(VisualElement root)
        {
            MakeHeaderParts();
            var t = Theme.T;
            var cs = Shell.ContentSize;
            bool narrow = cs.x < 700;
            root.style.paddingTop = 6;
            root.style.paddingBottom = 6;
            const float gap = 6;

            // header (44): name ▾, status, [estimate, tooling, Auto, ⋯] or the selection toolbar, primary
            var h = Kit.Row(8);
            h.style.height = t.MinTarget;
            h.style.flexShrink = 0;
            var nb = new VisualElement();
            nb.AddToClassList("df-btn");
            nb.AddToClassList("df-btn--ghost");
            nb.style.flexDirection = FlexDirection.Row;
            nb.style.alignItems = Align.Center;
            nb.style.height = t.MinTarget;
            nb.style.minWidth = t.MinTarget;
            nb.style.maxWidth = narrow ? 130 : 180;
            nb.style.flexShrink = 1;
            nb.style.paddingLeft = 6; nb.style.paddingRight = 2;
            _nameBtnLabel = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _nameBtnLabel.style.whiteSpace = WhiteSpace.NoWrap;
            _nameBtnLabel.style.overflow = Overflow.Hidden;
            _nameBtnLabel.style.textOverflow = TextOverflow.Ellipsis;
            _nameBtnLabel.style.flexShrink = 1;
            _nameBtnLabel.style.minWidth = 0;
            _nameBtnLabel.AddToClassList("df-ellipsis");
            _nameBtnLabel.pickingMode = PickingMode.Ignore;
            nb.Add(_nameBtnLabel);
            nb.Add(new Kit.BenchGlyphIcon(Kit.BenchGlyph.Caret, 18, Theme.TextDim));
            Kit.Click(nb, () => SelectTab(TabDesigns));
            Kit.Tip(nb, () => "Your designs: rename this one, switch, start from a preset, duplicate or delete.");
            _nameBtn = nb;
            h.Add(nb);
            h.Add(_chips);

            _headMid = Kit.Row(8);
            _headMid.style.flexGrow = 1;
            _headMid.style.flexShrink = 1;
            _headMid.style.minWidth = 0;
            _estChip = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _estChip.style.whiteSpace = WhiteSpace.NoWrap;
            _estChip.style.flexShrink = 0;
            _estChip.style.minHeight = t.MinTarget;
            _estChip.style.unityTextAlign = TextAnchor.MiddleLeft;
            Kit.BenchTapTip(_estChip, EstimateWhy);
            if (!narrow) _headMid.Add(_estChip);
            _headMid.Add(Kit.Spacer());
            if (!narrow) _headMid.Add(_toolingLine);
            _headMid.Add(_btnAuto);
            _moreBtn = Kit.BenchToolButton(Kit.BenchGlyph.More, "", OpenMore);
            Kit.BenchTip(_moreBtn, () => "More: upgrade to current parts, duplicate, delete.");
            _headMid.Add(_moreBtn);
            h.Add(_headMid);
            var sel = BuildSelBar(true);
            sel.style.flexGrow = 1;
            sel.style.display = DisplayStyle.None;
            h.Add(sel);
            h.Add(_btnPrimary);
            root.Add(h);

            // gauge chips (44): always visible, so every edit shows its effect; a tap opens Specs (or Issues)
            _gauges = new BenchGauges(BenchGauges.Look.Stack);
            var chips = _gauges.BuildChips(narrow, i =>
            {
                if (i >= 5) { SelectTab(TabIssues); return; }
                SelectTab(TabSpecs);
                var target = _gauges.CardAt(i);
                _specsScroll?.schedule.Execute(() => _specsScroll.ScrollTo(target)).StartingIn(30);
            });
            // Undo and Before sit with the gauges, not in the header: they stay in reach while a part is selected
            chips.style.flexGrow = 1; chips.style.flexShrink = 1; chips.style.flexBasis = 0; chips.style.minWidth = 0;
            var gaugeRow = Kit.Row(6);
            gaugeRow.style.height = t.MinTarget;
            gaugeRow.style.flexShrink = 0;
            gaugeRow.style.marginTop = gap;
            gaugeRow.Add(BuildHistoryButtons(!narrow));
            gaugeRow.Add(chips);
            root.Add(gaugeRow);

            // stage (board) + panel (tabs)
            var main = new VisualElement();
            main.style.flexDirection = FlexDirection.Row;
            main.style.flexGrow = 1;
            main.style.minHeight = 0;
            main.style.marginTop = gap;
            main.Add(BuildBoardHost(false));

            float panelW = Mathf.Clamp(cs.x * 0.44f, 260, 360);
            var panel = new VisualElement();
            panel.style.width = panelW;
            panel.style.flexShrink = 0;
            panel.style.marginLeft = 8;
            panel.style.minHeight = 0;
            bool tight = panelW < 320;
            string[] names = { "Parts", "Shell", "Specs", "Issues", tight ? "List" : "Designs" };
            _compactTabs = new Kit.BenchTabs(names, TabParts, i => ShowPage(i));
            if (tight) for (int i = 0; i < names.Length; i++) _compactTabs.Item(i).style.paddingLeft = _compactTabs.Item(i).style.paddingRight = 3;
            panel.Add(_compactTabs);
            var pages = new VisualElement();
            pages.style.flexGrow = 1;
            pages.style.minHeight = 0;
            pages.style.marginTop = gap;
            panel.Add(pages);
            main.Add(panel);
            root.Add(main);

            _pages = new VisualElement[5];
            // Parts
            MakeBin(true, -1);
            _pages[TabParts] = _bin;
            // Shell
            var shellScroll = Kit.Scroll();
            var top = Kit.Row(10, Align.FlexStart);
            top.Add(BuildTurntable(Mathf.Min(118, panelW * 0.4f)));
            top.Add(BuildSpecBlock(true));
            shellScroll.Add(top);
            var colours = BuildColours(26);
            colours.style.marginTop = 10;
            shellScroll.Add(colours);
            var controls = new VisualElement();
            controls.style.marginTop = 2;
            controls.style.paddingBottom = 8;
            _controls = controls;
            BuildControls(controls);
            shellScroll.Add(controls);
            _pages[TabShell] = shellScroll;
            // Specs
            _specsScroll = Kit.Scroll();
            var pip = Kit.Row(8, Align.FlexStart);
            pip.Add(new BenchArt.PipGlyph(22));
            _pipText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _pipText.style.flexShrink = 1;
            pip.Add(_pipText);
            pip.style.marginBottom = 8;
            _specsScroll.Add(pip);
            _specsScroll.Add(_gauges);
            var must = Kit.Card(12);
            must.style.marginTop = t.Gap;
            must.style.flexDirection = FlexDirection.Row;
            must.style.flexWrap = Wrap.Wrap;
            must.style.alignItems = Align.Center;
            _must = must;
            _specsScroll.Add(must);
            var est = BuildEstimate(true);
            est.style.marginTop = t.Gap;
            est.style.marginBottom = 8;
            _specsScroll.Add(est);
            _pages[TabSpecs] = _specsScroll;
            // Issues
            var iscroll = Kit.Scroll();
            _issues = iscroll.contentContainer;
            _pages[TabIssues] = iscroll;
            // Designs
            _pages[TabDesigns] = BuildDesignsPane(PaneMode.Tab);

            foreach (var p in _pages)
            {
                p.style.flexGrow = 1;
                p.style.minHeight = 0;
                pages.Add(p);
            }
            _compactTabs.Select(_tab, false);
            ShowPage(_tab);
        }

        private int _tab;   // the open Compact tab; a rebuild (rotation, resize) comes back to it

        private void ShowPage(int i)
        {
            _tab = i;
            if (_pages == null) return;
            for (int k = 0; k < _pages.Length; k++) _pages[k].style.display = k == i ? DisplayStyle.Flex : DisplayStyle.None;
            if (i == TabDesigns) RebuildList();
        }

        /// <summary>Selects a panel tab from code (Compact). Other frames: Designs opens the sheet, Issues the popover.</summary>
        private void SelectTab(int i)
        {
            if (_compactTabs == null)
            {
                if (i == TabDesigns) OpenDesignsSheet();
                else if (i == TabIssues && _issuePop != null && _issuePop.style.display != DisplayStyle.Flex) ToggleIssuePop();
                return;
            }
            _compactTabs.Select(i, false);
            ShowPage(i);
        }

        /// <summary>The ⋯ menu (Compact): the header actions that do not fit.</summary>
        private void OpenMore()
        {
            if (_d == null) return;
            var col = Kit.Col(8);
            VisualElement card = null;
            void Item(string text, Action a, bool enabled, Func<string> why, Kit.BtnKind kind = Kit.BtnKind.Normal)
            {
                var b = Kit.Button(text, () => { Shell.CloseModal(card); a(); }, kind);
                b.style.alignSelf = Align.Stretch;
                b.SetEnabled(enabled);
                col.Add(b);
                string w = why != null ? why() : null;
                if (!string.IsNullOrEmpty(w))
                {
                    var l = Kit.Text(w, Theme.FsSmall, Theme.TextDim);
                    l.style.marginBottom = 6;
                    col.Add(l);
                }
            }
            Item("Upgrade to current parts", Upgrade, !_locked && CanUpgrade(), UpgradeWhy);
            Item("Duplicate", Duplicate, true, () => "Copies this design into a new draft, marked as its successor.");
            Item("Designs and presets", () => SelectTab(TabDesigns), true, null);
            Item("Delete draft", DeleteAsk, !_locked, () => _locked ? "Shipped designs cannot be deleted." : null, Kit.BtnKind.Danger);
            card = Shell.OpenSheet(_d.Name, col, 480, true);
        }

        // ================================================================ designs pane (Wide column, Compact tab, Regular sheet)

        private VisualElement BuildDesignsPane(PaneMode mode)
        {
            var col = new VisualElement();
            col.style.flexGrow = mode == PaneMode.Sheet ? 0 : 1;
            col.style.minHeight = 0;
            VisualElement body = col;
            if (mode == PaneMode.Tab)
            {
                var scroll = Kit.Scroll();
                col.Add(scroll);
                body = scroll.contentContainer;
                var nameRow = Kit.Row(8);
                nameRow.style.marginBottom = 8;
                var nl = Kit.Caps("Name");
                nl.style.width = 48;
                nl.style.flexShrink = 0;
                nameRow.Add(nl);
                _name.style.flexGrow = 1;
                _name.style.flexShrink = 1;
                nameRow.Add(_name);
                body.Add(nameRow);
            }
            if (mode == PaneMode.Column)
            {
                var scroll = Kit.Scroll();
                scroll.style.marginTop = 8;
                _list = scroll.contentContainer;
                col.Add(scroll);
            }
            else
            {
                _list = new VisualElement();
                body.Add(_list);
            }
            body.Add(Kit.Divider());
            body.Add(Kit.Caps("New from preset"));
            body.Add(PresetButtons(mode != PaneMode.Column));
            var row = Kit.Row(mode == PaneMode.Column ? 6 : 8);
            row.style.marginTop = 10;
            row.style.flexShrink = 0;
            var dup = Kit.Button("Duplicate", Duplicate, mode == PaneMode.Column ? Kit.BtnKind.Ghost : Kit.BtnKind.Normal, true);
            dup.style.flexGrow = 1;
            row.Add(dup);
            _btnDelete = Kit.Button("Delete", DeleteAsk, Kit.BtnKind.Danger, true);
            _btnDelete.style.flexGrow = 1;
            Kit.BenchTip(_btnDelete, () => _locked ? "Shipped designs cannot be deleted." : "Deletes this draft. Shipped designs stay.");
            row.Add(_btnDelete);
            body.Add(row);
            return col;
        }

        // ================================================================ selection and issues summary

        private void RefreshSelection()
        {
            if (_selBar == null || _board == null) return;
            int i = _board.Selection;
            bool sel = _d != null && i >= 0 && i < _d.Parts.Count;
            if (sel)
            {
                var pl = _d.Parts[i];
                _selName.text = Defs.Part((PartKind)pl.Kind).Name + "  " + pl.W + "×" + pl.H;
                _selName.style.color = Theme.Amber;
            }
            else
            {
                _selName.text = _board.ArmedKind >= 0 ? "Placing the " + Defs.Part((PartKind)_board.ArmedKind).Name
                    : _locked ? (Layout.Touch ? "Tap a part for its figures" : "Select a part for its figures")
                    : Layout.Touch ? "Tap a part to turn or remove it" : "Select a part to turn or remove it";
                _selName.style.color = _board.ArmedKind >= 0 ? Theme.Amber : Theme.TextDim;
            }
            _btnRotate.SetEnabled(sel && !_locked);
            _btnRemove.SetEnabled(sel && !_locked);
            _btnInfo.SetEnabled(sel);
            _btnDone.SetEnabled(sel);
            if (_frame == Frame.Regular)
            {
                // the row under the board is about 380 u: the hint and the tools take turns (the row keeps its height)
                foreach (var b in new[] { _btnInfo, _btnDone }) b.style.display = sel ? DisplayStyle.Flex : DisplayStyle.None;
            }
            // a frozen design's parts can be read, not turned or taken off
            if (_frame != Frame.Wide) _btnRotate.style.display = _btnRemove.style.display = sel && !_locked ? DisplayStyle.Flex : DisplayStyle.None;
            if (_frame == Frame.Compact)
            {
                _selBar.style.display = sel ? DisplayStyle.Flex : DisplayStyle.None;
                if (_headMid != null) _headMid.style.display = sel ? DisplayStyle.None : DisplayStyle.Flex;
                _chips.style.display = sel ? DisplayStyle.None : DisplayStyle.Flex;
                // with a part selected the primary hides on narrow phones so the four tools fit
                bool narrow = Shell != null && Shell.ContentSize.x < 620;
                _btnPrimary.style.display = sel && narrow ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        /// <summary>The Regular issues strip text and the Compact Issues tab badge (which opens itself once on a red issue).</summary>
        private void IssuesSummary(List<Issue> list, int hard, int soft, Color color)
        {
            string head = hard > 0 ? hard + " to fix" : soft > 0 ? soft + " to watch" : "All clear";
            if (_issueStripLabel != null)
            {
                _issueStripLabel.text = head + (list.Count > 0 ? "  ·  " + list[0].Text : "  ·  every rule passes");
                _issueStripLabel.style.color = hard > 0 ? Theme.Red : Theme.Text;
                _issueStripIcon.Kind = hard > 0 ? IconKind.Close : soft > 0 ? IconKind.Warn : IconKind.Check;
                _issueStripIcon.SetColor(color);
                if (_issueStrip != null) Kit.Border(_issueStrip, hard > 0 ? BenchArt.A(Theme.Red, 0.6f) : new Color(0, 0, 0, 0));
            }
            if (_compactTabs != null)
            {
                int n = hard + soft;
                _compactTabs.SetBadge(TabIssues, n > 0 ? n.ToString() : null, hard > 0 ? Theme.Red : soft > 0 ? (Color?)Theme.Warn : null);
                if (hard > 0 && _d != null && !_locked && !_issuesOpened.Contains(_d.Id) && !_board.Dragging)
                {
                    _issuesOpened.Add(_d.Id);
                    SelectTab(TabIssues);
                }
            }
        }
    }

    internal static class BenchStyleExt
    {
        /// <summary>Inline style helper for one-off tweaks: e.Style(s => s.marginBottom = 6).</summary>
        public static VisualElement Style(this VisualElement e, Action<IStyle> set) { set(e.style); return e; }
    }
}
