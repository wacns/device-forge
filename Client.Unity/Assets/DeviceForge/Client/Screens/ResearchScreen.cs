using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// RESEARCH (GAME_DESIGN §6, docs/VISUAL.md §3.3), picture first: the desks on top, then six big cards (the next step of
    /// each track), and the full map of all steps: behind [Map] on a phone, under the cards where there is room. A tap on a
    /// card or map tile opens the drawer with what the step does and Start; nothing else spends money. Points, balance and
    /// all figures are in sheets.
    /// </summary>
    public sealed class ResearchScreen : Instrument
    {
        public override string Title { get { return "Research"; } }

        private bool _both, _mapOn, _built;      // both: cards and map on one page
        private bool _narrow;                    // the smallest phones
        private Vector2 _builtArea;
        private float _bodyH, _tileW, _tileH, _tileGap;
        private Game _builtFor;
        private ResearchModel.BaySim _sim;
        private VisualElement _desks, _cardRow, _map, _sur, _rpNote;
        private Kit.StatPill _rp;
        private Button _mini;
        private VisualElement _mapBtn;
        private Picture _mapPic;
        private Label _mapLabel;
        private ScrollView _scroll;
        private ResearchDrawer _drawer;
        private bool _scrolledToFront;
        private readonly List<ResearchDesk> _deskCards = new List<ResearchDesk>();
        private readonly List<ResearchTile> _tiles = new List<ResearchTile>();   // the six cards first, then the map
        private readonly List<int> _done = new List<int>();
        private readonly List<ResearchBayCard> _sheetBays = new List<ResearchBayCard>();
        private ResearchRpCard _sheetRp;
        private ResearchFocusCard _sheetFocus;

        /// <summary>Opens the Research screen with the next step of a track selected (other screens may call this).</summary>
        public static void Focus(Shell shell, TrackId track)
        {
            shell.Show(ScreenId.Research);
            var s = shell.CurrentScreen as ResearchScreen;
            if (s == null || Session.G == null) return;
            int tier = Math.Min(Session.G.S.Tiers[(int)track] + 1, Defs.Track(track).Tiers);
            s.Select(track, tier);
            foreach (var t in s._tiles) if (t.Track == track && t.Tier == tier) t.Celebrate(0.2f);
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            _tiles.Clear(); _deskCards.Clear(); _sheetBays.Clear();
            _sheetRp = null; _sheetFocus = null; _builtFor = null; _scrolledToFront = false;
            var t = Theme.T;
            var area = _builtArea = Shell.ContentSize;
            _both = area.y >= 560 && area.x >= 700;
            _narrow = area.x < 660;
            root.style.flexDirection = FlexDirection.Column;

            float stripH = Layout.Compact ? 56 : 68;
            float inner = area.y - (Layout.Wide ? 40 : Layout.Regular ? 32 : 20);
            _bodyH = inner - stripH - t.Gap;
            root.Add(BuildStrip(stripH));

            // six cards
            float cardW = (area.x - 2 * t.Pad - 5 * t.Gap) / 6;
            float pic = Mathf.Min(t.CardPic, Mathf.Floor(cardW - 18));
            if (Layout.Compact && _bodyH > 240 && cardW > 110) pic = Mathf.Min(Mathf.Clamp(_bodyH - 152, 88, 104), Mathf.Floor(cardW - 18));   // still fits when the drawer is open
            _cardRow = new VisualElement();
            _cardRow.name = "research-cards";
            _cardRow.style.flexDirection = FlexDirection.Row;
            _cardRow.style.alignItems = Align.Stretch;
            _cardRow.style.marginTop = t.Gap;
            _cardRow.style.minHeight = 0;
            if (_both) { _cardRow.style.height = pic + (Layout.Wide ? 158 : 142); _cardRow.style.flexShrink = 0; }
            else { _cardRow.style.flexGrow = 1; _cardRow.style.flexShrink = 1; _cardRow.style.maxHeight = 262; }
            for (int i = 0; i < Defs.TrackCount; i++)
            {
                var c = new ResearchTile((TrackId)i, 1, true, pic);
                c.name = "res-" + (TrackId)i;
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0;
                c.style.marginRight = i < Defs.TrackCount - 1 ? t.Gap : 0;
                Wire(c);
                _cardRow.Add(c);
            }
            root.Add(_cardRow);

            _map = BuildMap();
            _map.style.marginTop = t.Gap;
            root.Add(_map);

            _drawer = new ResearchDrawer(_narrow);
            _drawer.OnClose = Deselect;
            _drawer.OnStart = StartTier;
            _drawer.OnWhy = (tr, tier) => ResearchTierSheet.Open(Shell, tr, tier);
            _drawer.OnDesk = OpenDesks;
            root.Add(_drawer);
            ShowView();
            _built = true;
        }

        private void Wire(ResearchTile tile)
        {
            tile.RegisterCallback<ClickEvent>(_ =>
            {
                if (Kit.ConsumeSwallow(tile)) return;
                if (_drawer.IsOpen && _drawer.Track == tile.Track && _drawer.Tier == tile.Tier) Deselect();
                else Select(tile.Track, tile.Tier);
            });
            _tiles.Add(tile);
        }

        /// <summary>Desks on the left; points, balance (only when something costs extra), shrink, map and "?" on the right.</summary>
        private VisualElement BuildStrip(float height)
        {
            var t = Theme.T;
            var strip = new VisualElement();
            strip.name = "research-strip";
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.flexShrink = 0;
            strip.style.height = height;
            _desks = new VisualElement();
            _desks.style.flexDirection = FlexDirection.Row;
            _desks.style.flexGrow = 1; _desks.style.flexShrink = 1; _desks.style.flexBasis = 0;
            _desks.style.minWidth = 0;
            strip.Add(_desks);

            _mini = Kit.ActionButton(_narrow ? "" : "Shrink", "research/assembly_t2", () => ResearchMiniPick.Open(Shell), Kit.BtnKind.Primary);
            _mini.name = "research-shrink";
            _mini.style.flexShrink = 0;
            _mini.style.marginRight = t.Gap;
            strip.Add(_mini);

            _sur = Kit.PicButton("research/surcharge", "+0%", OpenBalance);
            _sur.name = "research-surcharge";
            _sur.style.marginRight = 6;
            _sur.style.backgroundColor = Theme.Well;
            strip.Add(_sur);

            _rp = new Kit.StatPill("icons/rp", "", null, true, Layout.Compact ? 28 : 34);
            _rp.name = "research-rp";
            _rp.style.minHeight = t.MinTarget;
            _rp.style.minWidth = t.MinTarget;
            Kit.Click(_rp, OpenPoints);
            _rpNote = Kit.Dim("a week", Theme.FsTiny);
            _rpNote.style.marginLeft = 5;
            _rpNote.style.display = _narrow ? DisplayStyle.None : DisplayStyle.Flex;
            _rp.Add(_rpNote);
            strip.Add(_rp);

            _mapBtn = Kit.PicButton("research/future_silicon", "Map", ToggleMap);
            _mapBtn.name = "research-map";
            _mapBtn.style.marginLeft = 6;
            _mapBtn.style.backgroundColor = Theme.Well;
            _mapBtn.style.display = _both ? DisplayStyle.None : DisplayStyle.Flex;
            _mapPic = _mapBtn.Q<Picture>();
            _mapLabel = _mapBtn.Q<Label>("label");
            strip.Add(_mapBtn);
            var why = Kit.Why(OpenHelp);
            why.name = "research-why";
            strip.Add(why);
            return strip;
        }

        private static int MaxTiers()
        {
            int n = 0;
            foreach (var t in Defs.Tracks) n = Math.Max(n, t.Tiers);
            return n;
        }

        /// <summary>All steps of all tracks: a column of track pictures that stays, and the steps scrolling beside it.</summary>
        private VisualElement BuildMap()
        {
            var t = Theme.T;
            float pic = Layout.Compact ? 46 : Layout.Regular ? 54 : 60;
            _tileGap = 6;
            _tileH = pic + 28;
            _tileW = pic + 28;
            float headW = Layout.Compact ? 66 : Layout.Regular ? 84 : 140;
            if (Layout.Wide) _tileW = Mathf.Clamp(Mathf.Floor((_builtArea.x - 2 * t.Pad - headW - 16) / MaxTiers()) - _tileGap, _tileW, 140);

            var box = new VisualElement();
            box.name = "research-grid";
            box.style.flexDirection = FlexDirection.Row;
            box.style.flexGrow = 1; box.style.flexShrink = 1; box.style.flexBasis = 0;
            box.style.minHeight = 0;

            var clip = new VisualElement();
            clip.style.width = headW;
            clip.style.flexShrink = 0;
            clip.style.overflow = Overflow.Hidden;
            var heads = new VisualElement();
            heads.style.position = Position.Absolute;
            heads.style.left = heads.style.right = heads.style.top = 0;
            clip.Add(heads);
            box.Add(clip);

            _scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            _scroll.AddToClassList("df-scroll");
            _scroll.style.flexGrow = 1; _scroll.style.flexShrink = 1; _scroll.style.minWidth = 0;
            _scroll.horizontalScrollerVisibility = _scroll.verticalScrollerVisibility = Layout.Touch ? ScrollerVisibility.Hidden : ScrollerVisibility.Auto;
            Slim(_scroll.horizontalScroller);
            _scroll.verticalScroller.valueChanged += v => heads.style.translate = new Translate(0, -v);
            _scroll.RegisterCallback<GeometryChangedEvent>(_ => ScrollToFront());
            box.Add(_scroll);

            for (int i = 0; i < Defs.TrackCount; i++)
            {
                var tr = (TrackId)i;
                var head = new VisualElement();
                head.style.height = _tileH;
                head.style.marginBottom = _tileGap;
                head.style.flexDirection = Layout.Wide ? FlexDirection.Row : FlexDirection.Column;
                head.style.alignItems = Align.Center;
                head.style.justifyContent = Layout.Wide ? Justify.FlexStart : Justify.Center;
                head.style.paddingRight = 4;
                head.Add(Kit.Pic(ArtKeys.Track(tr), pic - (Layout.Wide ? 0 : 2)));
                var n = Kit.Display(ResearchModel.PlainTrack(tr), Theme.FsTiny, Theme.Text, true);
                n.style.whiteSpace = WhiteSpace.NoWrap;
                if (Layout.Wide) n.style.marginLeft = 8;
                head.Add(n);
                Kit.Tip(head, () => G == null ? "" : ResearchModel.PlainTrack(tr) + ": step " + G.S.Tiers[(int)tr] + " of " + Defs.Track(tr).Tiers + ". " + ResearchModel.MasteryLine(G, tr) + " " + ResearchModel.SurchargeLine(G, tr));
                heads.Add(head);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.marginBottom = _tileGap;
                foreach (var td in Defs.TiersOf(tr))
                {
                    var tile = new ResearchTile(tr, td.Tier, false, pic);
                    tile.style.width = _tileW; tile.style.height = _tileH;
                    tile.style.flexShrink = 0;
                    tile.style.justifyContent = Justify.Center;
                    tile.style.marginRight = _tileGap;
                    Wire(tile);
                    row.Add(tile);
                }
                _scroll.contentContainer.Add(row);
            }
            return box;
        }

        /// <summary>The style sheet only slims vertical scrollers; this one would be a thick white bar.</summary>
        private static void Slim(Scroller s)
        {
            s.style.height = 8;
            s.style.backgroundColor = Color.clear;
            Kit.Border(s, Color.clear, 0);
            var track = s.Q(null, "unity-base-slider__tracker");
            if (track != null) { track.style.backgroundColor = Color.clear; Kit.Border(track, Color.clear, 0); }
            var drag = s.Q(null, "unity-base-slider__dragger");
            if (drag == null) return;
            drag.style.height = 6;
            drag.style.backgroundColor = ResearchModel.A(Theme.Text, 0.35f);
            Kit.Border(drag, Color.clear, 0);
            Kit.Radius(drag, 3);
        }

        /// <summary>The map opens at the steps that can start, with one invented step before them.</summary>
        private void ScrollToFront()
        {
            if (_scrolledToFront || G == null || !(_scroll.contentViewport.layout.width > 2)) return;
            _scrolledToFront = true;
            int first = int.MaxValue;
            for (int i = 0; i < Defs.TrackCount; i++) first = Math.Min(first, G.S.Tiers[i] + 1);
            float x = Math.Max(0, first - 2) * (_tileW + _tileGap);
            if (x > 0) _scroll.scrollOffset = new Vector2(x, _scroll.scrollOffset.y);
        }

        private void ToggleMap()
        {
            _mapOn = !_mapOn;
            ShowView();
            Tween.FadeIn(_mapOn ? _map : _cardRow, 0.16f);
            if (_mapOn) Intro.Show("i_map");
        }

        private void ShowView()
        {
            bool map = _both || _mapOn, cards = _both || !_mapOn;
            _cardRow.style.display = cards ? DisplayStyle.Flex : DisplayStyle.None;
            _map.style.display = map ? DisplayStyle.Flex : DisplayStyle.None;
            _mapPic.Key = _mapOn ? "icons/nav_research" : "research/future_silicon";
            _mapLabel.text = _mapOn ? "Next" : "Map";
        }

        // ---------------------------------------------------------------- life

        public override void OnLayout()
        {
            if (Root == null || (Shell.ContentSize - _builtArea).sqrMagnitude < 1) return;
            var open = _drawer != null && _drawer.IsOpen;
            var tr = open ? _drawer.Track : TrackId.Cells;
            int tier = open ? _drawer.Tier : 0;
            Root.Clear();
            Build(Root);
            Refresh();
            if (open) Select(tr, tier);
        }

        public override void OnShow()
        {
            ResearchMiniPick.Unsnooze();
            if (Lesson.Active && _mapOn) { _mapOn = false; ShowView(); }   // the lesson points at a card
            if (_both) Intro.Show("i_map");
        }

        public override void Refresh()
        {
            if (G == null || !_built) return;
            if (_builtFor != G)
            {
                _builtFor = G;
                _deskCards.Clear();
                Deselect();
            }
            _sim = ResearchModel.Simulate(G);
            TrackId first; int firstTier;
            bool any = ResearchModel.FirstChoice(G, out first, out firstTier);

            if (_deskCards.Count != G.S.Bays.Count)
            {
                _desks.Clear();
                _deskCards.Clear();
                for (int i = 0; i < G.S.Bays.Count; i++)
                {
                    var d = new ResearchDesk(i, _desks.parent.style.height.value.value, PickFirst, OpenDesks);
                    d.Quiet(_drawer.IsOpen);
                    _deskCards.Add(d);
                    _desks.Add(d);
                }
            }
            if (_done.Count > 0) foreach (var d in _deskCards) d.MarkDone();
            foreach (var d in _deskCards) d.Apply(_sim, any);
            foreach (var b in _sheetBays) if (b.panel != null) b.Apply(_sim);
            if (_sheetRp != null && _sheetRp.panel != null) _sheetRp.Apply(_sim);
            if (_sheetFocus != null && _sheetFocus.panel != null) _sheetFocus.Apply();

            foreach (var tile in _tiles) tile.Apply(G, _sim);
            _rp.Set(G.RpPerWeek().ToString("0.0"));
            double sur = 0;
            for (int i = 0; i < Defs.TrackCount; i++) sur = Math.Max(sur, G.Surcharge((TrackId)i) - 1);
            _sur.style.display = sur > 0.0005 ? DisplayStyle.Flex : DisplayStyle.None;
            _sur.Q<Label>("label").text = "+" + (sur * 100).ToString("0") + "%";

            bool due = ResearchMiniPick.Due;
            _mini.style.display = due ? DisplayStyle.Flex : DisplayStyle.None;
            if (due) ResearchMiniPick.AutoOpen(Shell);
            _drawer.Refresh();
            Fold();

            if (_done.Count > 0 && Root != null && Root.panel != null)
            {
                float delay = 0.25f;
                foreach (var key in _done)
                    foreach (var tile in _tiles)
                        if ((int)tile.Track == key / 16 && (tile.Card || tile.Tier == key % 16)) { tile.Celebrate(delay); delay += 0.1f; }
                int last = _done[_done.Count - 1];
                // over the middle of that track's card, and only once the page has its layout
                var over = _cardRow[last / 16].Q<Picture>() ?? (VisualElement)_cardRow;
                Root.schedule.Execute(() =>
                {
                    if (over.panel == null) return;
                    bool seen = over.worldBound.width > 1 && over.worldBound.height > 1;
                    Reward.Pop(seen ? over : _deskCards.Count > 0 ? _deskCards[0] : (VisualElement)_map, ArtKeys.Tier(last / 16, last % 16), "Invented!", Theme.Lime);
                }).StartingIn(80);
                _done.Clear();
                Sfx.Chime();
            }
        }

        public override void OnWeek(List<GameEvent> events)
        {
            foreach (var e in events) if (e.Kind == EventKind.ResearchDone && e.Id >= 0) _done.Add(e.Id);
            if (_done.Count > 6) _done.RemoveRange(0, _done.Count - 6);
        }

        public override bool OnBack()
        {
            if (_drawer != null && _drawer.IsOpen) { Deselect(); return true; }
            if (_mapOn && !_both) { ToggleMap(); return true; }
            return false;
        }

        // ---------------------------------------------------------------- choosing and starting

        private void Select(TrackId track, int tier)
        {
            Sfx.Tick(1.2f);
            _drawer.Open(track, tier);
            foreach (var x in _tiles) x.Selected = x.Track == track && x.Tier == tier;
            foreach (var d in _deskCards) d.Quiet(true);
            Fold();
            if (!_both && !_mapOn) return;
            ResearchTile tile = null;
            foreach (var x in _tiles) if (!x.Card && x.Track == track && x.Tier == tier) tile = x;
            // after the drawer has taken its room
            if (tile != null) _scroll.schedule.Execute(() => { if (tile.panel != null && _drawer.IsOpen) _scroll.ScrollTo(tile); }).StartingIn(40);
        }

        private void Deselect()
        {
            _drawer?.Close();
            foreach (var x in _tiles) x.Selected = false;
            foreach (var d in _deskCards) d.Quiet(false);
            Fold();
        }

        /// <summary>On a phone the cards give the open drawer its room: they keep the picture, and the name if it fits.</summary>
        private void Fold()
        {
            bool fold = _drawer != null && _drawer.IsOpen && !_both;
            foreach (var x in _tiles) x.Fold(fold, _bodyH > 238);
        }

        /// <summary>A free desk: selects the step to begin with. The lesson's battery comes first.</summary>
        private void PickFirst()
        {
            TrackId tr; int tier;
            if (G == null) return;
            if (!ResearchModel.FirstChoice(G, out tr, out tier)) { Shell.Toast("Nothing to start yet", Theme.Warn, "icons/state_lock"); return; }
            if (Lesson.Active && ResearchModel.Startable(G, TrackId.Cells, G.S.Tiers[(int)TrackId.Cells] + 1)) { tr = TrackId.Cells; tier = G.S.Tiers[(int)tr] + 1; }
            Select(tr, tier);
        }

        private void StartTier(TrackId track, int tier)
        {
            string err = null;
            ResearchTile tile = null;
            foreach (var x in _tiles) if (tile == null && x.Track == track && x.Tier == tier && x.worldBound.width > 1) tile = x;
            if (G == null || !ResearchModel.Startable(G, track, tier) || !G.StartResearch(track, out err))
            {
                Sfx.Error();
                tile?.Nudge();
                if (err != null) Shell.Toast(Words.Short(err), Theme.Red, "icons/state_warn");
                return;
            }
            Deselect();
            Session.Changed();
            int bay = ResearchModel.BayOf(G, track);
            var desk = bay >= 0 && bay < _deskCards.Count ? _deskCards[bay] : null;
            if (desk != null) { Reward.Fly("icons/cash", Shell.CashTarget, desk, 5); Tween.Pulse(desk, 0.05f, 0.4f); }
            else Sfx.Coin();
            tile?.Celebrate();
        }

        // ---------------------------------------------------------------- sheets

        private void OpenDesks()
        {
            if (G == null) return;
            _sheetBays.Clear();
            var body = new VisualElement();
            VisualElement sheet = null;
            for (int i = 0; i < G.S.Bays.Count; i++)
            {
                var c = new ResearchBayCard(i, Shell);
                if (i > 0) c.style.marginTop = Theme.T.Gap;
                c.Apply(_sim ?? ResearchModel.Simulate(G));
                _sheetBays.Add(c);
                body.Add(c);
            }
            TrackId tr; int tier;
            if (ResearchModel.FirstChoice(G, out tr, out tier))
            {
                var pick = Kit.ActionButton("Pick", "icons/nav_research", () => { Shell.CloseModal(sheet); PickFirst(); }, Kit.BtnKind.Primary);
                pick.name = "bays-choose";
                pick.style.marginTop = Theme.T.Gap;
                pick.style.alignSelf = Align.FlexStart;
                body.Add(pick);
            }
            sheet = Shell.OpenSheet(G.S.Bays.Count == 1 ? "Your desk" : "Your desks", body, 640);
        }

        private void OpenPoints()
        {
            if (G == null) return;
            _sheetRp = new ResearchRpCard();
            _sheetRp.Apply(_sim ?? ResearchModel.Simulate(G));
            Shell.OpenSheet("Research points", _sheetRp, 640);
        }

        private void OpenBalance()
        {
            if (G == null) return;
            _sheetFocus = new ResearchFocusCard();
            _sheetFocus.Apply();
            var body = new VisualElement();
            body.Add(Kit.Text("Spend more than a fair share on one road and it gets dearer. The white mark is the fair share.", Theme.Fs));
            _sheetFocus.style.marginTop = Theme.T.Gap;
            body.Add(_sheetFocus);
            Shell.OpenSheet("Too much of one", body, 640);
        }

        /// <summary>"?": how research works in three pictures, and the way to the points and the balance.</summary>
        private void OpenHelp()
        {
            if (G == null) return;
            var body = new VisualElement();
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            var t = Theme.T;
            string[,] steps = { { "icons/cash", "Pay once" }, { "icons/rp", "Points fill it" }, { "icons/nav_products", "Better phones" } };
            for (int i = 0; i < 3; i++)
            {
                var c = new Kit.PicCard(steps[i, 0], steps[i, 1]);
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.marginRight = i < 2 ? t.Gap : 0;
                row.Add(c);
            }
            body.Add(row);
            var line = Kit.Text("A free desk wastes its points. Some steps wait for a year, or for enough phones sold with the step before.", Theme.Fs);
            line.style.marginTop = t.Gap;
            body.Add(line);
            var more = new VisualElement();
            more.style.flexDirection = FlexDirection.Row;
            more.style.flexWrap = Wrap.Wrap;
            more.style.marginTop = t.Gap;
            foreach (var b in new[] { Kit.ActionButton("Points", "icons/rp", OpenPoints), Kit.ActionButton("Balance", "research/surcharge", OpenBalance), Kit.ActionButton("Desks", "research/bay_busy", OpenDesks) })
            {
                b.style.marginRight = t.Gap; b.style.marginBottom = t.Gap;
                more.Add(b);
            }
            body.Add(more);
            Shell.OpenSheet("Research", body, 640);
        }
    }
}
