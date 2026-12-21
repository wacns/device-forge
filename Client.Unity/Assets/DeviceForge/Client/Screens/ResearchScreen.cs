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
    /// RESEARCH (GAME_DESIGN §6, §13.2, docs/LAYOUT.md §4.3): research bays with progress rings, priority and cancel;
    /// the RP generation breakdown; the focus surcharge meter; the track x tier grid with date and mastery gates; and a
    /// preview of any tier on the current bench design.
    /// Frames: Wide = today (hover preview, click a bright tile for a confirm popover); Regular = the same structure
    /// at tablet sizes; Compact (and small Regular areas) = a 44 u status strip whose buttons open the bays, RP and
    /// surcharge sheets, the tile grid with a sticky track column and tier header, and a preview drawer.
    /// Touch on any frame: a tap selects a tile and previews it; only Start (drawer or panel) commits.
    /// </summary>
    public sealed class ResearchScreen : Instrument
    {
        public override string Title { get { return "Research"; } }
        private enum Frame { Compact, Regular, Wide }

        private Frame _frame;
        private TileSize _ts;
        private bool _built;
        private VisualElement _baysRow;
        private readonly List<ResearchBayCard> _bayCards = new List<ResearchBayCard>();
        private ResearchRpCard _rpCard;
        private ResearchFocusCard _focusCard;
        private ResearchPreviewPanel _preview;
        private ResearchDrawer _drawer;
        private readonly List<ResearchTile> _tiles = new List<ResearchTile>();
        private readonly Label[] _trackSub = new Label[6];
        private readonly VisualElement[][] _pips = new VisualElement[6][];
        private readonly Label[] _trackSur = new Label[6];
        private Label _subtitle, _summary;
        private VisualElement _miniBanner;
        private VisualElement _popover;
        private ResearchTile _hovered, _selected;
        private Game _builtFor;
        private ResearchModel.BaySim _sim;
        private readonly List<int> _pendingCelebrate = new List<int>();
        private ScrollView _gridScroll;
        private VisualElement _gridPad;
        private bool _scrolledToFront;

        // Compact status strip and its sheets
        private Button _stripBay, _stripRp, _stripSur, _stripMini;
        private Label _stripCount;
        private readonly List<ResearchBayCard> _sheetBays = new List<ResearchBayCard>();
        private ResearchRpCard _sheetRp;
        private ResearchFocusCard _sheetFocus;

        /// <summary>Opens the Research screen with a tier highlighted (other screens may call this).</summary>
        public static void Focus(Shell shell, TrackId track)
        {
            shell.Show(ScreenId.Research);
            var s = shell.CurrentScreen as ResearchScreen;
            if (s == null) return;
            foreach (var t in s._tiles)
                if (t.Track == track && t.Tier == Session.G.S.Tiers[(int)track] + 1)
                {
                    if (s._drawer != null || Layout.Touch) s.Select(t);
                    else s._preview?.Show(track, t.Tier);
                    t.Celebrate(0.2f);
                }
        }

        private Frame PickFrame()
        {
            if (Layout.Wide) return Frame.Wide;
            return Layout.UseCompactFrame(Shell.ContentSize) ? Frame.Compact : Frame.Regular;
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            // a rebuild (class change or frame flip) starts from nothing
            _tiles.Clear(); _bayCards.Clear(); _sheetBays.Clear();
            _sheetRp = null; _sheetFocus = null;
            _hovered = _selected = null; _builtFor = null;
            ClosePopover();
            _preview = null; _drawer = null; _baysRow = null; _rpCard = null; _focusCard = null; _subtitle = _summary = null; _miniBanner = null;
            _stripBay = _stripRp = _stripSur = _stripMini = null; _stripCount = null;
            _scrolledToFront = false;

            _frame = PickFrame();
            root.RegisterCallback<GeometryChangedEvent>(OnRootGeometry);   // the same method registers once
            var area = Shell.ContentSize;
            _ts = TileSize.For(_frame == Frame.Compact, area.x < 640 || area.y < 320);
            // Wide: the 12 columns share the grid card's width, so the RP and cash line is not cut off
            if (_frame == Frame.Wide) _ts.W = Mathf.Clamp(Mathf.Floor((area.x - 2 * Theme.T.Pad - 32 - 188) / MaxTiers()) - _ts.Gap, 120, 144);
            root.style.flexDirection = FlexDirection.Column;
            if (_frame == Frame.Compact) BuildCompact(root);
            else BuildFull(root);
            _built = true;
        }

        /// <summary>
        /// Shell.ContentSize still holds the previous layout while Layout.Changed fires, so the frame is checked again
        /// once the new size has really been laid out (a window resize, an iPad split view, a rotation).
        /// </summary>
        private void OnRootGeometry(GeometryChangedEvent e)
        {
            if (Root != null && e.oldRect.size != e.newRect.size) Root.schedule.Execute(() => { if (Root != null && Root.panel != null) OnLayout(); });
        }

        public override void OnLayout()
        {
            if (Root == null) return;
            if (PickFrame() == _frame) return;
            Root.Clear();
            Build(Root);
            OnShow();
            Refresh();
        }

        /// <summary>Wide and Regular: header, the top strip (bays, RP card, focus meter), the grid, the preview panel.</summary>
        private void BuildFull(VisualElement root)
        {
            bool wide = _frame == Frame.Wide;
            var t = Theme.T;

            // header
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.flexShrink = 0;
            var titles = new VisualElement();
            titles.style.flexShrink = 1;
            titles.Add(Kit.Title("Research"));
            _subtitle = Kit.Dim("");
            titles.Add(_subtitle);
            head.Add(titles);
            head.Add(Kit.Spacer());
            _miniBanner = BuildMiniBanner();
            head.Add(_miniBanner);
            _summary = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _summary.style.marginLeft = 16;
            _summary.style.marginBottom = 4;
            _summary.style.flexShrink = 0;
            Kit.Tip(_summary, () => G == null ? "" : "Each track has tiers 1 to " + MaxTiers() + ". Tier 1 is known from the start. Research raises the caps; the Bench builds to them.");
            head.Add(_summary);
            root.Add(head);

            // top strip: bays, RP card, focus meter
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.marginTop = wide ? 14 : t.Gap;
            if (wide) top.style.height = 160;
            top.style.flexShrink = 0;
            _baysRow = new VisualElement();
            _baysRow.style.flexDirection = FlexDirection.Row;
            _baysRow.style.flexGrow = 1.6f;
            _baysRow.style.flexBasis = 0;
            _baysRow.style.minWidth = 0;
            top.Add(_baysRow);
            _rpCard = new ResearchRpCard();
            top.Add(_rpCard);
            _focusCard = new ResearchFocusCard();
            top.Add(_focusCard);
            root.Add(top);

            // grid
            var grid = Kit.Card(14);
            grid.style.marginTop = wide ? 14 : t.Gap;
            grid.style.flexGrow = 1;
            grid.style.flexShrink = 1;
            grid.style.minHeight = 0;
            grid.Add(BuildGrid(wide ? 188 : 150));
            grid.RegisterCallback<PointerLeaveEvent>(_ => HoverOff(null));
            root.Add(grid);

            // preview
            _preview = new ResearchPreviewPanel();
            _preview.style.marginTop = wide ? 14 : t.Gap;
            _preview.OnStart = (tr, tier) => StartTier(tr, tier);
            root.Add(_preview);
        }

        /// <summary>Compact: the 44 u status strip, the grid with a sticky track column, and the preview drawer.</summary>
        private void BuildCompact(VisualElement root)
        {
            var t = Theme.T;
            var area = Shell.ContentSize;
            bool floor = area.x < 640;

            var strip = new VisualElement();
            strip.name = "research-strip";
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.flexShrink = 0;
            strip.style.minHeight = t.MinTarget;
            _stripBay = Kit.Button("Bay", OpenBaysSheet, Kit.BtnKind.Normal, true);
            _stripBay.name = "research-bays";
            _stripBay.style.flexShrink = 1;
            _stripBay.style.minWidth = 0;
            _stripBay.style.overflow = Overflow.Hidden;
            strip.Add(_stripBay);
            _stripRp = Kit.Button("RP", OpenRpSheet, Kit.BtnKind.Ghost, true);
            _stripRp.name = "research-rp";
            _stripRp.style.marginLeft = t.GapS;
            _stripRp.style.flexShrink = 0;
            _stripRp.style.color = Theme.Teal;
            strip.Add(_stripRp);
            _stripCount = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _stripCount.style.marginLeft = t.Gap;
            _stripCount.style.flexShrink = 1;
            _stripCount.style.whiteSpace = WhiteSpace.NoWrap;
            _stripCount.style.overflow = Overflow.Hidden;
            _stripCount.style.textOverflow = TextOverflow.Ellipsis;
            _stripCount.AddToClassList("df-ellipsis");
            if (floor) _stripCount.style.display = DisplayStyle.None;
            strip.Add(_stripCount);
            strip.Add(Kit.Spacer());
            _stripMini = Kit.Button("Shrink a part", () => ResearchMiniPick.Open(Shell), Kit.BtnKind.Primary, true);
            _stripMini.style.flexShrink = 0;
            _stripMini.style.marginRight = t.GapS;
            _stripMini.style.display = DisplayStyle.None;
            strip.Add(_stripMini);
            _stripSur = Kit.Button("Surcharge", OpenFocusSheet, Kit.BtnKind.Ghost, true);
            _stripSur.name = "research-surcharge";
            _stripSur.style.flexShrink = 0;
            strip.Add(_stripSur);
            root.Add(strip);

            var gridArea = new VisualElement();
            gridArea.name = "research-grid";
            gridArea.style.flexGrow = 1;
            gridArea.style.flexShrink = 1;
            gridArea.style.minHeight = 0;
            gridArea.style.marginTop = t.GapS;
            gridArea.Add(BuildGrid(floor ? 88 : 104));
            root.Add(gridArea);

            float drawerH = Mathf.Min(148, Mathf.Max(120, (area.y - 10 - t.MinTarget) * 0.6f));
            _drawer = new ResearchDrawer(drawerH);
            _drawer.OnClose = Deselect;
            _drawer.OnStart = (tr, tier) => StartTier(tr, tier);
            gridArea.Add(_drawer);
        }

        private int MaxTiers()
        {
            int n = 0;
            foreach (var t in Defs.Tracks) n = Math.Max(n, t.Tiers);
            return n;
        }

        /// <summary>
        /// The track x tier grid: one ScrollView (both axes) for the tiles, a track column that follows its vertical
        /// scroll and a tier header that follows its horizontal scroll, so both stay in view (ScrollView has no sticky).
        /// </summary>
        private VisualElement BuildGrid(float labelW)
        {
            bool compact = _ts.Compact;
            float rowGap = compact ? 4 : 6;
            float headerH = 20;

            var box = new VisualElement();
            box.style.flexGrow = 1;
            box.style.flexDirection = FlexDirection.Row;
            box.style.minHeight = 0;

            // left: the corner and the track column (clipped, translated by the vertical scroll)
            var leftCol = new VisualElement();
            leftCol.style.width = labelW;
            leftCol.style.flexShrink = 0;
            var corner = Kit.Caps("Track");
            corner.style.height = headerH;
            corner.style.unityTextAlign = TextAnchor.MiddleLeft;
            corner.style.flexShrink = 0;
            leftCol.Add(corner);
            var trackClip = new VisualElement();
            trackClip.style.flexGrow = 1;
            trackClip.style.overflow = Overflow.Hidden;
            var trackContent = new VisualElement();
            trackContent.style.position = Position.Absolute;
            trackContent.style.left = 0; trackContent.style.right = 0; trackContent.style.top = 0;
            trackClip.Add(trackContent);
            leftCol.Add(trackClip);
            box.Add(leftCol);

            // right: the tier header (clipped, translated by the horizontal scroll) over the tiles
            var rightCol = new VisualElement();
            rightCol.style.flexGrow = 1;
            rightCol.style.flexShrink = 1;
            rightCol.style.minWidth = 0;
            var headClip = new VisualElement();
            headClip.style.height = headerH;
            headClip.style.flexShrink = 0;
            headClip.style.overflow = Overflow.Hidden;
            var headContent = new VisualElement();
            headContent.style.position = Position.Absolute;
            headContent.style.left = 0; headContent.style.top = 0; headContent.style.bottom = 0;
            headContent.style.flexDirection = FlexDirection.Row;
            headContent.style.alignItems = Align.Center;
            for (int L = 1; L <= MaxTiers(); L++)
            {
                var h = Kit.Caps(compact ? "T" + L : "Tier " + L, Theme.TextFaint);
                h.style.width = _ts.W;
                h.style.marginRight = _ts.Gap;
                h.style.unityTextAlign = TextAnchor.MiddleCenter;
                headContent.Add(h);
            }
            headClip.Add(headContent);
            rightCol.Add(headClip);

            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            scroll.AddToClassList("df-scroll");
            scroll.style.flexGrow = 1;
            scroll.horizontalScrollerVisibility = Layout.Touch ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
            scroll.verticalScrollerVisibility = Layout.Touch ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
            rightCol.Add(scroll);
            box.Add(rightCol);
            _gridScroll = scroll;
            scroll.verticalScroller.valueChanged += v => trackContent.style.translate = new Translate(0, -v);
            scroll.horizontalScroller.valueChanged += v => headContent.style.translate = new Translate(-v, 0);
            scroll.RegisterCallback<GeometryChangedEvent>(_ => ScrollToFront());

            for (int ti = 0; ti < Defs.TrackCount; ti++)
            {
                var tr = (TrackId)ti;
                var def = Defs.Track(tr);
                var tc = ResearchModel.TrackColor(tr);

                // the track label, one row tall
                var label = new VisualElement();
                label.style.height = _ts.H;
                label.style.marginTop = ti == 0 ? 0 : rowGap;
                label.style.paddingRight = compact ? 6 : 12;
                label.style.justifyContent = Justify.Center;
                label.style.overflow = Overflow.Hidden;
                var nameRow = new VisualElement();
                nameRow.style.flexDirection = FlexDirection.Row;
                nameRow.style.alignItems = Align.Center;
                var swatch = new VisualElement();
                swatch.style.width = 4; swatch.style.height = compact ? 14 : 18;
                swatch.style.flexShrink = 0;
                Kit.Radius(swatch, 2);
                swatch.style.backgroundColor = tc;
                swatch.style.marginRight = compact ? 6 : 8;
                nameRow.Add(swatch);
                var nm = Kit.Display(def.Name, 18, Theme.Text, true);
                nm.style.whiteSpace = WhiteSpace.NoWrap;
                nm.style.flexShrink = 1;
                nameRow.Add(nm);
                nameRow.Add(Kit.Spacer());
                _trackSur[ti] = Kit.Display("", 12, Theme.Warn, true);
                if (!Layout.Touch) Kit.Tip(_trackSur[ti], () => G == null ? "" : ResearchModel.SurchargeLine(G, tr));
                nameRow.Add(_trackSur[ti]);
                label.Add(nameRow);
                _trackSub[ti] = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                _trackSub[ti].style.marginTop = compact ? 0 : 2;
                _trackSub[ti].style.marginLeft = compact ? 10 : 12;
                _trackSub[ti].style.whiteSpace = WhiteSpace.NoWrap;
                if (labelW < 100) _trackSub[ti].style.display = DisplayStyle.None;   // the floor: name only, counts in the tip
                label.Add(_trackSub[ti]);
                var pips = new VisualElement();
                pips.style.flexDirection = FlexDirection.Row;
                pips.style.alignItems = Align.Center;
                pips.style.marginTop = compact ? 2 : 5;
                pips.style.marginLeft = compact ? 10 : 12;
                _pips[ti] = new VisualElement[5];
                for (int k = 0; k < 5; k++)
                {
                    var p = new VisualElement();
                    p.style.width = compact ? 8 : 14; p.style.height = compact ? 4 : 5;
                    Kit.Radius(p, 2);
                    p.style.marginRight = 3;
                    _pips[ti][k] = p;
                    pips.Add(p);
                }
                if (!compact)
                {
                    var ml = Kit.Text("mastery", 12, Theme.TextFaint);
                    ml.style.marginLeft = 4;
                    pips.Add(ml);
                }
                if (compact) pips.style.display = DisplayStyle.None;   // two lines fit 48 u: name, "1 of 12"; mastery is in the tip
                if (!Layout.Touch) Kit.Tip(pips, () => MasteryTip(tr));
                label.Add(pips);
                // touch: the whole label is the tip target (name, counts, mastery and surcharge)
                if (Layout.Touch) Kit.Tip(label, () => TrackTip(tr));
                trackContent.Add(label);

                // the tiles
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginTop = ti == 0 ? 0 : rowGap;
                foreach (var td in Defs.TiersOf(tr))
                {
                    var tile = new ResearchTile(tr, td.Tier, _ts);
                    tile.RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && !Layout.Touch) HoverOn(tile); });
                    tile.RegisterCallback<PointerLeaveEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse && !Layout.Touch) HoverOff(tile); });
                    tile.RegisterCallback<ClickEvent>(_ => TileClicked(tile));
                    _tiles.Add(tile);
                    row.Add(tile);
                }
                scroll.contentContainer.Add(row);
            }
            // room under the last row so a tile can scroll clear of the drawer
            _gridPad = new VisualElement();
            _gridPad.style.height = 0;
            _gridPad.style.flexShrink = 0;
            scroll.contentContainer.Add(_gridPad);
            return box;
        }

        /// <summary>Opens the grid scrolled so the first not-yet-owned tier is the second visible column.</summary>
        private void ScrollToFront()
        {
            if (_scrolledToFront || G == null || _gridScroll == null) return;
            if (_gridScroll.contentViewport.layout.width < 2) return;
            _scrolledToFront = true;
            int first = int.MaxValue;
            for (int ti = 0; ti < 6; ti++) first = Math.Min(first, G.S.Tiers[ti] + 1);
            float x = Math.Max(0, first - 2) * (_ts.W + _ts.Gap);
            if (x > 0) _gridScroll.scrollOffset = new Vector2(x, _gridScroll.scrollOffset.y);
        }

        private string TrackTip(TrackId t)
        {
            if (G == null) return "";
            int owned = G.S.Tiers[(int)t];
            var td = Defs.Tier(t, owned);
            return Defs.Track(t).Name + ": " + td.Name + ", tier " + owned + " of " + Defs.Track(t).Tiers + ". " + MasteryTip(t) + " " + ResearchModel.SurchargeLine(G, t);
        }

        private string MasteryTip(TrackId t)
        {
            if (G == null) return "";
            int lvl = G.MasteryLevel(t);
            int top = G.S.Tiers[(int)t];
            long units = G.UnitsWithTier(t, top) + (top > 1 ? G.UnitsWithTier(t, top - 1) : 0);
            long[] th = { 20_000, 80_000, 250_000, 750_000, 2_000_000 };
            string s = Defs.Track(t).Name + " mastery " + lvl + " of 5: −" + (2 * lvl) + "% unit cost and −" + (15 * lvl) + "% defects on its parts. "
                + Game.Units(units) + " units shipped with your top tier or one below.";
            if (lvl < 5) s += " Next level at " + Game.Units(th[lvl]) + ".";
            return s;
        }

        // ---------------------------------------------------------------- refresh

        public override void OnShow()
        {
            ResearchMiniPick.Unsnooze();
        }

        public override void OnHide()
        {
            ClosePopover();
            _hovered = null;
        }

        public override void Refresh()
        {
            if (G == null || !_built) return;
            if (_builtFor != G)
            {
                _builtFor = G;
                _bayCards.Clear(); _baysRow?.Clear();
                _hovered = null; ClosePopover(); Deselect();
            }
            _sim = ResearchModel.Simulate(G);

            // bays (Wide / Regular strip)
            if (_baysRow != null && _bayCards.Count != G.S.Bays.Count)
            {
                _baysRow.Clear();
                _bayCards.Clear();
                for (int i = 0; i < G.S.Bays.Count; i++)
                {
                    var c = new ResearchBayCard(i, Shell);
                    _bayCards.Add(c);
                    _baysRow.Add(c);
                    Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
                }
            }
            for (int i = 0; i < _bayCards.Count; i++) _bayCards[i].Apply(_sim);
            _rpCard?.Apply(_sim);
            _focusCard?.Apply();
            // the Compact sheets, while open
            for (int i = 0; i < _sheetBays.Count; i++) if (_sheetBays[i].panel != null) _sheetBays[i].Apply(_sim);
            if (_sheetRp != null && _sheetRp.panel != null) _sheetRp.Apply(_sim);
            if (_sheetFocus != null && _sheetFocus.panel != null) _sheetFocus.Apply();

            // tracks and tiles
            for (int ti = 0; ti < 6; ti++)
            {
                var t = (TrackId)ti;
                int owned = G.S.Tiers[ti];
                var td = Defs.Tier(t, owned);
                _trackSub[ti].text = _ts.Compact ? owned + " of " + Defs.Track(t).Tiers : td.Name + " · " + owned + " of " + Defs.Track(t).Tiers;
                int lvl = G.MasteryLevel(t);
                var tc = ResearchModel.TrackColor(t);
                for (int k = 0; k < 5; k++) _pips[ti][k].style.backgroundColor = k < lvl ? tc : Theme.Hairline;
                double sur = G.Surcharge(t) - 1;
                _trackSur[ti].text = sur > 0.0005 ? "+" + (sur * 100).ToString("0") + "%" : "";
            }
            foreach (var tile in _tiles) tile.Apply(G, _sim);

            // header lines
            int ownedTotal = 0, totalTiers = 0, ready = 0;
            for (int ti = 0; ti < 6; ti++) { ownedTotal += G.S.Tiers[ti]; totalTiers += Defs.Tracks[ti].Tiers; }
            foreach (var tile in _tiles) if (tile.State == TileState.Available || tile.State == TileState.BaysFull) ready++;
            int busy = 0;
            foreach (var b in G.S.Bays) if (b.Track >= 0) busy++;
            if (_subtitle != null) _subtitle.text = busy + " of " + G.S.Bays.Count + (G.S.Bays.Count == 1 ? " bay" : " bays") + " busy · " + ready + (ready == 1 ? " tier" : " tiers") + " ready to start · " + G.RpPerWeek().ToString("0.0") + " RP a week";
            if (_summary != null) _summary.text = ownedTotal + " of " + totalTiers + " tiers known";
            if (_stripBay != null) RefreshStrip(busy, ownedTotal, totalTiers);

            // mini pick
            bool due = (G.S.Flags & Game.FlagMiniPickDue) != 0;
            if (_miniBanner != null) _miniBanner.style.display = due ? DisplayStyle.Flex : DisplayStyle.None;
            if (_stripMini != null) _stripMini.style.display = due ? DisplayStyle.Flex : DisplayStyle.None;
            if (due) ResearchMiniPick.AutoOpen(Shell);

            // preview
            if (_preview != null)
            {
                if (_hovered != null) _preview.Show(_hovered.Track, _hovered.Tier);
                else if (_selected != null) _preview.Show(_selected.Track, _selected.Tier);
                else if (_popover == null) _preview.Show(null, 0);
                else _preview.Refresh();
            }
            if (_drawer != null && _drawer.IsOpen) _drawer.Refresh();

            // completion beats
            if (_pendingCelebrate.Count > 0 && Root != null && Root.panel != null)
            {
                float delay = 0.25f;
                foreach (var key in _pendingCelebrate)
                    foreach (var tile in _tiles)
                        if ((int)tile.Track * 16 + tile.Tier == key) { tile.Celebrate(delay); delay += 0.15f; }
                _pendingCelebrate.Clear();
                Sfx.Chime();
            }
        }

        public override void OnWeek(List<GameEvent> events)
        {
            foreach (var e in events)
                if (e.Kind == EventKind.ResearchDone && e.Id >= 0) _pendingCelebrate.Add(e.Id);
            if (_pendingCelebrate.Count > 6) _pendingCelebrate.RemoveRange(0, _pendingCelebrate.Count - 6);
        }

        // ---------------------------------------------------------------- Compact status strip and sheets

        private void RefreshStrip(int busy, int ownedTotal, int totalTiers)
        {
            var bays = G.S.Bays;
            string bayText;
            bool idle = busy < bays.Count;
            if (bays.Count == 1)
            {
                var b = bays[0];
                if (b.Track < 0) bayText = "Bay 1 · Idle: RP lost";
                else
                {
                    var td = Defs.Tier((TrackId)b.Track, b.Tier);
                    float v = td != null && td.Rp > 0 ? Mathf.Clamp01((float)(b.RpDone / td.Rp)) : 0;
                    bayText = "Bay 1 · " + (td != null ? td.Name : "") + " " + (v * 100).ToString("0") + "%";
                }
            }
            else bayText = bays.Count + " bays · " + (idle ? (bays.Count - busy) + " idle" : "all busy");
            _stripBay.text = bayText;
            _stripBay.style.color = idle ? Theme.Warn : Theme.Text;
            _stripBay.EnableInClassList("df-btn--danger", false);
            _stripRp.text = "RP " + G.RpPerWeek().ToString("0.0") + "/wk";
            _stripCount.text = ownedTotal + " of " + totalTiers + " tiers";
            double maxSur = 0;
            for (int ti = 0; ti < 6; ti++) maxSur = Math.Max(maxSur, G.Surcharge((TrackId)ti) - 1);
            _stripSur.text = maxSur > 0.0005 ? "Surcharge +" + (maxSur * 100).ToString("0") + "%" : "Surcharge";
            _stripSur.style.color = maxSur > 0.0005 ? Theme.Warn : Theme.TextDim;
        }

        private void OpenBaysSheet()
        {
            if (G == null) return;
            _sheetBays.Clear();
            var body = Kit.Col(0);
            for (int i = 0; i < G.S.Bays.Count; i++)
            {
                var c = new ResearchBayCard(i, Shell, true);
                c.style.marginRight = 0;
                c.style.flexShrink = 0;
                c.style.flexGrow = 0;
                c.style.flexBasis = StyleKeyword.Auto;
                if (i > 0) c.style.marginTop = Theme.T.Gap;
                c.Apply(_sim ?? ResearchModel.Simulate(G));
                _sheetBays.Add(c);
                body.Add(c);
            }
            // an idle bay: one tap back to the grid with the first tier that can start already open in the drawer
            ResearchTile first = null;
            if (ResearchModel.FreeBay(G) >= 0)
                foreach (var x in _tiles) if (x.State == TileState.Available) { first = x; break; }
            VisualElement sheet = null;
            if (first != null)
            {
                var pick = Kit.Button("Choose a project", () =>
                {
                    Shell.CloseModal(sheet);
                    if (_selected != first) Select(first);
                }, Kit.BtnKind.Primary);
                pick.name = "bays-choose";
                pick.style.marginTop = Theme.T.Gap;
                pick.style.alignSelf = Align.FlexStart;
                pick.style.flexShrink = 0;
                body.Add(pick);
            }
            sheet = Shell.OpenSheet(G.S.Bays.Count == 1 ? "Research bay" : "Research bays", body, 560);
        }

        private void OpenRpSheet()
        {
            if (G == null) return;
            _sheetRp = new ResearchRpCard(true);
            _sheetRp.Apply(_sim ?? ResearchModel.Simulate(G));
            Shell.OpenSheet("Research points a week", _sheetRp, 560);
        }

        private void OpenFocusSheet()
        {
            if (G == null) return;
            _sheetFocus = new ResearchFocusCard(true);
            _sheetFocus.Apply();
            var body = Kit.Col(0);
            body.Add(_sheetFocus);
            var why = Kit.Dim("Research cash costs more on a track that takes more than its fair share of the last 52 weeks' research cash. The white tick marks the fair share. RP is never surcharged.", Theme.FsSmall);
            why.style.marginTop = Theme.T.Gap;
            body.Add(why);
            Shell.OpenSheet("Focus surcharge", body, 560);
        }

        // ---------------------------------------------------------------- hover (mouse) and selection (touch)

        private void HoverOn(ResearchTile tile)
        {
            if (_preview == null) return;
            _hovered = tile;
            _preview.Show(tile.Track, tile.Tier);
        }

        private void HoverOff(ResearchTile tile)
        {
            if (_preview == null) return;
            if (tile != null && _hovered != tile) return;
            var was = _hovered;
            _hovered = null;
            // short grace so moving between tiles does not flash the idle summary
            _preview.schedule.Execute(() =>
            {
                if (_hovered != null || was == null || _popover != null || _preview == null) return;
                if (_selected != null) _preview.Show(_selected.Track, _selected.Tier); else _preview.Show(null, 0);
            }).StartingIn(140);
        }

        /// <summary>Touch (and the Compact frame): select a tile and preview it; a second tap on it closes the preview.</summary>
        private void Select(ResearchTile tile)
        {
            if (_selected == tile) { Deselect(); return; }
            if (_selected != null) _selected.Selected = false;
            _selected = tile;
            tile.Selected = true;
            Sfx.Tick(1.2f);
            if (_drawer != null)
            {
                _drawer.Open(tile.Track, tile.Tier);
                _gridPad.style.height = _drawer.Height;
                KeepAboveDrawer(tile);
            }
            else _preview?.Show(tile.Track, tile.Tier);
        }

        private void Deselect()
        {
            if (_selected != null) _selected.Selected = false;
            _selected = null;
            if (_drawer != null) { _drawer.Close(); if (_gridPad != null) _gridPad.style.height = 0; }
            if (_preview != null && _hovered == null) _preview.Show(null, 0);
        }

        /// <summary>Scrolls the grid so the selected tile sits fully above the drawer (LAYOUT §4.3).</summary>
        private void KeepAboveDrawer(ResearchTile tile)
        {
            if (_gridScroll == null) return;
            _gridScroll.schedule.Execute(() =>
            {
                if (tile.panel == null || _drawer == null || !_drawer.IsOpen) return;
                var view = _gridScroll.contentViewport.worldBound;
                float visibleBottom = _drawer.worldBound.yMin - 6;
                var tb = tile.worldBound;
                float off = _gridScroll.scrollOffset.y;
                if (tb.yMax > visibleBottom) off += tb.yMax - visibleBottom;
                else if (tb.yMin < view.yMin) off -= view.yMin - tb.yMin;
                float x = _gridScroll.scrollOffset.x;
                if (tb.xMin < view.xMin) x -= view.xMin - tb.xMin + _ts.Gap;
                else if (tb.xMax > view.xMax) x += tb.xMax - view.xMax + _ts.Gap;
                _gridScroll.scrollOffset = new Vector2(Mathf.Max(0, x), Mathf.Max(0, off));
            }).StartingIn(30);
        }

        public override bool CancelGesture()
        {
            if (_popover == null) return false;
            ClosePopover();
            return true;
        }

        public override bool OnBack()
        {
            if (_selected == null) return false;
            Deselect();
            return true;
        }

        // ---------------------------------------------------------------- start research

        private void TileClicked(ResearchTile tile)
        {
            if (G == null) return;
            if (Kit.ConsumeSwallow(tile)) return;
            // touch or the Compact frame: a tap selects and previews; it never starts research (LAYOUT §4.3)
            if (Layout.Touch || _drawer != null) { Select(tile); return; }
            if (tile.State == TileState.BaysFull)
            {
                Sfx.Error();
                tile.Nudge();
                Shell.Toast("Every research bay is busy. Cancel a project or wait for one to finish.", Theme.Warn, IconKind.Flask);
                return;
            }
            if (tile.State == TileState.InProgress)
            {
                int bay = ResearchModel.BayOf(G, tile.Track);
                if (bay >= 0 && bay < _bayCards.Count) Tween.Pulse(_bayCards[bay], 0.03f, 0.35f);
                return;
            }
            if (tile.State != TileState.Available)
            {
                Sfx.Error();
                tile.Nudge();
                return;
            }
            OpenPopover(tile);
        }

        private void OpenPopover(ResearchTile tile)
        {
            ClosePopover();
            var t = tile.Track;
            var td = tile.Def;
            double cash = G.ResearchCash(t, tile.Tier);
            double sur = G.Surcharge(t) - 1;
            int bay = ResearchModel.FreeBay(G);
            var sim = ResearchModel.Simulate(G, (int)t, tile.Tier);
            int eta = sim.Eta[sim.Eta.Length - 1];
            bool afford = G.CanSpend(cash);

            var root = Shell.Root;
            var catcher = new VisualElement();
            catcher.style.position = Position.Absolute;
            catcher.style.left = 0; catcher.style.right = 0; catcher.style.top = 0; catcher.style.bottom = 0;
            catcher.RegisterCallback<ClickEvent>(e => { if (e.target == catcher) ClosePopover(); });

            var card = Kit.Card(18);
            card.style.position = Position.Absolute;
            card.style.width = 360;
            card.style.backgroundColor = Theme.Raised;
            Kit.Border(card, ResearchModel.A(Theme.Amber, 0.6f));
            var tc = ResearchModel.TrackColor(t);

            card.Add(Kit.Caps("Start research · Bay " + (bay + 1), tc));
            var name = Kit.Display(Defs.Track(t).Name + " " + td.Name, 22, Theme.Text, true);
            name.style.marginTop = 2;
            card.Add(name);
            var eff = Kit.Text(td.Effect, Theme.FsSmall, Theme.TextDim);
            eff.style.marginTop = 2;
            card.Add(eff);

            var stats = new VisualElement();
            stats.style.flexDirection = FlexDirection.Row;
            stats.style.marginTop = 12;
            var sCash = Kit.Stat("Cash now", Game.Money(cash), afford ? Theme.Amber : Theme.Red, 22);
            sCash.style.flexGrow = 1;
            Kit.Tip(sCash, () => "Paid in full now. Base " + Game.Money(td.Cash) + (sur > 0.0005 ? ", +" + (sur * 100).ToString("0") + "% focus surcharge." : ", no focus surcharge.") + " Cancelling later refunds half.");
            stats.Add(sCash);
            var sRp = Kit.Stat("Research", td.Rp + " RP", Theme.Teal, 22);
            sRp.style.flexGrow = 1;
            Kit.Tip(sRp, () => "RP comes from your engineers each week, split across busy bays by priority.");
            stats.Add(sRp);
            var sEta = Kit.Stat("Done in", eta > 0 ? "~" + ResearchModel.Weeks(eta) : "never", Theme.Text, 22);
            sEta.style.flexGrow = 1;
            Kit.Tip(sEta, () => eta > 0 ? "At Normal priority and today's " + G.RpPerWeek().ToString("0.0") + " RP a week: done about " + Game.DateString(G.S.Week + eta) + ". Never under 3 weeks." : "No RP is being made: hire engineers on the Company screen.");
            stats.Add(sEta);
            card.Add(stats);

            var after = Kit.Text(afford ? "Leaves " + Game.Money(G.S.Cash - cash) + " in cash." : "Not enough cash: spending is blocked below the overdraft floor (" + Game.Money(G.OverdraftFloor) + ").", Theme.FsTiny, afford ? Theme.TextDim : Theme.Red);
            after.style.marginTop = 10;
            card.Add(after);

            var d = ResearchModel.PreviewDesign(G);
            if (d != null)
            {
                var p = ResearchModel.Compute(G, d, t, tile.Tier);
                var line = Kit.Text("On the " + d.Name + ": " + ResearchModel.Summary(p), Theme.FsTiny, Theme.Text);
                line.style.marginTop = 4;
                card.Add(line);
            }

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 14;
            row.Add(Kit.Button("Not now", ClosePopover, Kit.BtnKind.Ghost, true));
            row.Add(Kit.Spacer());
            var go = Kit.Button("Start · " + Game.Money(cash), () => Start(tile), Kit.BtnKind.Primary, true);
            go.SetEnabled(afford);
            row.Add(go);
            card.Add(row);
            catcher.Add(card);
            root.Add(catcher);
            _popover = catcher;

            // place under (or over) the tile, kept on screen
            var wb = tile.worldBound;
            var rb = root.worldBound;
            float x = Mathf.Clamp(wb.xMin - rb.xMin - 8, 12, rb.width - 372);
            float below = wb.yMax - rb.yMin + 8;
            card.style.left = x;
            if (below + 300 > rb.height) card.style.bottom = rb.height - (wb.yMin - rb.yMin) + 8;
            else card.style.top = below;
            Tween.PopIn(card, 0.22f);
            _preview?.Show(t, tile.Tier);
        }

        private void ClosePopover()
        {
            _popover?.RemoveFromHierarchy();
            _popover = null;
        }

        private void Start(ResearchTile tile) { StartTier(tile.Track, tile.Tier); }

        /// <summary>Starts a tier (popover, preview panel or drawer). Only the next tier of a track can start.</summary>
        private void StartTier(TrackId track, int tier)
        {
            ClosePopover();
            ResearchTile tile = null;
            foreach (var x in _tiles) if (x.Track == track && x.Tier == tier) tile = x;
            string err;
            if (G == null || !ResearchModel.Startable(G, track, tier))
            {
                Sfx.Error();
                tile?.Nudge();
                return;
            }
            if (!G.StartResearch(track, out err))
            {
                Sfx.Error();
                tile?.Nudge();
                Shell.Toast(err ?? "Could not start that project", Theme.Red, IconKind.Warn);
                return;
            }
            Sfx.Coin();
            Deselect();
            Session.Changed();
            int bay = ResearchModel.BayOf(G, track);
            if (bay >= 0 && bay < _bayCards.Count) Tween.Pulse(_bayCards[bay], 0.03f, 0.4f);
            if (_stripBay != null) Tween.Pulse(_stripBay, 0.05f, 0.4f);
            tile?.Celebrate();
            if (_drawer != null) Shell.Toast("Started " + Defs.Track(track).Name + " " + Defs.Tier(track, tier).Name + ".", Theme.Teal, IconKind.Flask, OpenBaysSheet);
        }

        // ---------------------------------------------------------------- miniaturise banner

        private VisualElement BuildMiniBanner()
        {
            var b = new VisualElement();
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.paddingLeft = 14; b.style.paddingRight = 6;
            b.style.height = 44;
            Kit.Radius(b, 10);
            b.style.backgroundColor = ResearchModel.A(Theme.Violet, 0.14f);
            Kit.Border(b, ResearchModel.A(Theme.Violet, 0.5f));
            b.Add(new Icon(IconKind.Bench, 20, Theme.Violet));
            var l = Kit.Text("Assembly lets you shrink one part family.", Theme.FsSmall, Theme.Text);
            l.style.marginLeft = 10; l.style.marginRight = 12;
            b.Add(l);
            b.Add(Kit.Button("Choose", () => ResearchMiniPick.Open(Shell), Kit.BtnKind.Primary, true));
            b.style.display = DisplayStyle.None;
            return b;
        }
    }
}
