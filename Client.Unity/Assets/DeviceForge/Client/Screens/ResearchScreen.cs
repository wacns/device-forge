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
    /// RESEARCH (GAME_DESIGN §6, §13.2): research bays with progress rings, priority and cancel; the
    /// RP generation breakdown; the focus surcharge meter; the track x tier grid of 120 x 72 tiles
    /// with date and mastery gates; and a hover preview of any tier on the current bench design.
    /// Clicking a bright tile opens a short confirm popover and starts the project.
    /// </summary>
    public sealed class ResearchScreen : Instrument
    {
        public override string Title { get { return "Research"; } }

        private VisualElement _baysRow;
        private readonly List<ResearchBayCard> _bayCards = new List<ResearchBayCard>();
        private ResearchRpCard _rpCard;
        private ResearchFocusCard _focusCard;
        private ResearchPreviewPanel _preview;
        private readonly List<ResearchTile> _tiles = new List<ResearchTile>();
        private readonly Label[] _trackSub = new Label[6];
        private readonly VisualElement[][] _pips = new VisualElement[6][];
        private readonly Label[] _trackSur = new Label[6];
        private Label _subtitle, _summary;
        private VisualElement _miniBanner;
        private VisualElement _popover;
        private ResearchTile _hovered;
        private Game _builtFor;
        private ResearchModel.BaySim _sim;
        private readonly List<int> _pendingCelebrate = new List<int>();

        /// <summary>Opens the Research screen with a tier highlighted (other screens may call this).</summary>
        public static void Focus(Shell shell, TrackId track)
        {
            shell.Show(ScreenId.Research);
            var s = shell.CurrentScreen as ResearchScreen;
            if (s == null) return;
            foreach (var t in s._tiles)
                if (t.Track == track && t.Tier == Session.G.S.Tiers[(int)track] + 1) { s._preview.Show(track, t.Tier); t.Celebrate(0.2f); }
        }

        // ---------------------------------------------------------------- build

        public override void Build(VisualElement root)
        {
            root.style.flexDirection = FlexDirection.Column;

            // header
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.flexShrink = 0;
            var titles = new VisualElement();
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
            Kit.Tip(_summary, () => G == null ? "" : "Each track has tiers 1 to " + MaxTiers() + ". Tier 1 is known from the start. Research raises the caps; the Bench builds to them.");
            head.Add(_summary);
            root.Add(head);

            // top strip: bays, RP card, focus meter
            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.marginTop = 14;
            top.style.height = 160;
            top.style.flexShrink = 0;
            _baysRow = new VisualElement();
            _baysRow.style.flexDirection = FlexDirection.Row;
            _baysRow.style.flexGrow = 1.6f;
            _baysRow.style.flexBasis = 0;
            top.Add(_baysRow);
            _rpCard = new ResearchRpCard();
            top.Add(_rpCard);
            _focusCard = new ResearchFocusCard();
            top.Add(_focusCard);
            root.Add(top);

            // grid
            var grid = Kit.Card(14);
            grid.style.marginTop = 14;
            grid.style.flexGrow = 1;
            grid.style.flexShrink = 1;
            var scroll = new ScrollView(ScrollViewMode.VerticalAndHorizontal);
            scroll.AddToClassList("df-scroll");
            scroll.style.flexGrow = 1;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Auto;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Auto;
            grid.Add(scroll);
            BuildGrid(scroll.contentContainer);
            grid.RegisterCallback<PointerLeaveEvent>(_ => HoverOff(null));
            root.Add(grid);

            // hover preview
            _preview = new ResearchPreviewPanel();
            _preview.style.marginTop = 14;
            root.Add(_preview);
        }

        private int MaxTiers()
        {
            int n = 0;
            foreach (var t in Defs.Tracks) n = Math.Max(n, t.Tiers);
            return n;
        }

        private void BuildGrid(VisualElement host)
        {
            const float labelW = 188;
            var header = new VisualElement();
            header.style.flexDirection = FlexDirection.Row;
            header.style.height = 20;
            header.style.alignItems = Align.Center;
            var tl = Kit.Caps("Track");
            tl.style.width = labelW;
            header.Add(tl);
            for (int L = 1; L <= MaxTiers(); L++)
            {
                var h = Kit.Caps("Tier " + L, Theme.TextFaint);
                h.style.width = ResearchTile.W;
                h.style.marginRight = ResearchTile.GapX;
                h.style.unityTextAlign = TextAnchor.MiddleCenter;
                header.Add(h);
            }
            host.Add(header);

            for (int ti = 0; ti < Defs.TrackCount; ti++)
            {
                var t = (TrackId)ti;
                var def = Defs.Track(t);
                var tc = ResearchModel.TrackColor(t);
                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.marginTop = 6;

                var label = new VisualElement();
                label.style.width = labelW;
                label.style.flexShrink = 0;
                label.style.paddingRight = 12;
                var nameRow = new VisualElement();
                nameRow.style.flexDirection = FlexDirection.Row;
                nameRow.style.alignItems = Align.Center;
                var swatch = new VisualElement();
                swatch.style.width = 4; swatch.style.height = 18;
                Kit.Radius(swatch, 2);
                swatch.style.backgroundColor = tc;
                swatch.style.marginRight = 8;
                nameRow.Add(swatch);
                nameRow.Add(Kit.Display(def.Name, 18, Theme.Text, true));
                nameRow.Add(Kit.Spacer());
                _trackSur[ti] = Kit.Display("", 12, Theme.Warn, true);
                Kit.Tip(_trackSur[ti], () => G == null ? "" : ResearchModel.SurchargeLine(G, t));
                nameRow.Add(_trackSur[ti]);
                label.Add(nameRow);
                _trackSub[ti] = Kit.Text("", Theme.FsTiny, Theme.TextDim);
                _trackSub[ti].style.marginTop = 2;
                _trackSub[ti].style.marginLeft = 12;
                label.Add(_trackSub[ti]);
                var pips = new VisualElement();
                pips.style.flexDirection = FlexDirection.Row;
                pips.style.alignItems = Align.Center;
                pips.style.marginTop = 5;
                pips.style.marginLeft = 12;
                _pips[ti] = new VisualElement[5];
                for (int k = 0; k < 5; k++)
                {
                    var p = new VisualElement();
                    p.style.width = 14; p.style.height = 5;
                    Kit.Radius(p, 2);
                    p.style.marginRight = 3;
                    _pips[ti][k] = p;
                    pips.Add(p);
                }
                var ml = Kit.Text("mastery", 11, Theme.TextFaint);
                ml.style.marginLeft = 4;
                pips.Add(ml);
                Kit.Tip(pips, () => MasteryTip(t));
                label.Add(pips);
                row.Add(label);

                foreach (var td in Defs.TiersOf(t))
                {
                    var tile = new ResearchTile(t, td.Tier);
                    tile.RegisterCallback<PointerEnterEvent>(_ => HoverOn(tile));
                    tile.RegisterCallback<PointerLeaveEvent>(_ => HoverOff(tile));
                    tile.RegisterCallback<ClickEvent>(_ => TileClicked(tile));
                    _tiles.Add(tile);
                    row.Add(tile);
                }
                host.Add(row);
            }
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
            if (G == null || _preview == null) return;
            if (_builtFor != G) { _builtFor = G; _bayCards.Clear(); _baysRow.Clear(); _hovered = null; ClosePopover(); }
            _sim = ResearchModel.Simulate(G);

            // bays
            if (_bayCards.Count != G.S.Bays.Count)
            {
                _baysRow.Clear();
                _bayCards.Clear();
                for (int i = 0; i < G.S.Bays.Count; i++)
                {
                    var c = new ResearchBayCard(i, Shell);
                    if (i == G.S.Bays.Count - 1) c.style.marginRight = 12;
                    _bayCards.Add(c);
                    _baysRow.Add(c);
                    Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
                }
            }
            for (int i = 0; i < _bayCards.Count; i++) _bayCards[i].Apply(_sim);
            _rpCard.Apply(_sim);
            _focusCard.Apply();

            // tracks and tiles
            for (int ti = 0; ti < 6; ti++)
            {
                var t = (TrackId)ti;
                int owned = G.S.Tiers[ti];
                var td = Defs.Tier(t, owned);
                _trackSub[ti].text = td.Name + " · " + owned + " of " + Defs.Track(t).Tiers;
                int lvl = G.MasteryLevel(t);
                var tc = ResearchModel.TrackColor(t);
                for (int k = 0; k < 5; k++) _pips[ti][k].style.backgroundColor = k < lvl ? tc : Theme.Hairline;
                double sur = G.Surcharge(t) - 1;
                _trackSur[ti].text = sur > 0.0005 ? "+" + (sur * 100).ToString("0") + "%" : "";
            }
            foreach (var tile in _tiles) tile.Apply(G, _sim);

            // header lines
            int ownedTotal = 0, totalTiers = 0, ready = 0;
            for (int ti = 0; ti < 6; ti++) { ownedTotal += G.S.Tiers[ti] - 1; totalTiers += Defs.Tracks[ti].Tiers - 1; }
            foreach (var tile in _tiles) if (tile.State == TileState.Available || tile.State == TileState.BaysFull) ready++;
            int busy = 0;
            foreach (var b in G.S.Bays) if (b.Track >= 0) busy++;
            _subtitle.text = busy + " of " + G.S.Bays.Count + (G.S.Bays.Count == 1 ? " bay" : " bays") + " busy · " + ready + (ready == 1 ? " tier" : " tiers") + " ready to start · " + G.RpPerWeek().ToString("0.0") + " RP a week";
            _summary.text = ownedTotal + " of " + totalTiers + " tiers researched";

            // mini pick
            bool due = (G.S.Flags & Game.FlagMiniPickDue) != 0;
            _miniBanner.style.display = due ? DisplayStyle.Flex : DisplayStyle.None;
            if (due) ResearchMiniPick.AutoOpen(Shell);

            // preview
            if (_hovered != null) _preview.Show(_hovered.Track, _hovered.Tier);
            else if (_popover == null) _preview.Show(null, 0);
            else _preview.Refresh();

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

        // ---------------------------------------------------------------- hover

        private void HoverOn(ResearchTile tile)
        {
            _hovered = tile;
            _preview.Show(tile.Track, tile.Tier);
        }

        private void HoverOff(ResearchTile tile)
        {
            if (tile != null && _hovered != tile) return;
            var was = _hovered;
            _hovered = null;
            // short grace so moving between tiles does not flash the idle summary
            _preview.schedule.Execute(() => { if (_hovered == null && was != null && _popover == null) _preview.Show(null, 0); }).StartingIn(140);
        }

        // ---------------------------------------------------------------- start research

        private void TileClicked(ResearchTile tile)
        {
            if (G == null) return;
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
            _preview.Show(t, tile.Tier);
        }

        private void ClosePopover()
        {
            _popover?.RemoveFromHierarchy();
            _popover = null;
        }

        private void Start(ResearchTile tile)
        {
            ClosePopover();
            string err;
            if (!G.StartResearch(tile.Track, out err))
            {
                Sfx.Error();
                tile.Nudge();
                Shell.Toast(err ?? "Could not start that project", Theme.Red, IconKind.Warn);
                return;
            }
            Sfx.Coin();
            Session.Changed();
            int bay = ResearchModel.BayOf(G, tile.Track);
            if (bay >= 0 && bay < _bayCards.Count) Tween.Pulse(_bayCards[bay], 0.03f, 0.4f);
            tile.Celebrate();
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
