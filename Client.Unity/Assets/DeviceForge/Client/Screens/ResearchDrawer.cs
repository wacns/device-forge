using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The selected research step (docs/VISUAL.md §3.3): a big picture, its name, what it does to the player's own phone as a
    /// few before-and-after chips, and Start with the price. A step that cannot start shows what is missing as pictures.
    /// All figures and rules are behind "?". It sits under the cards or the map, in the flow, so it never covers them.
    /// </summary>
    public sealed class ResearchDrawer : VisualElement
    {
        public Action OnClose, OnDesk;
        public Action<TrackId, int> OnStart, OnWhy;
        public bool IsOpen { get; private set; }
        public TrackId Track { get; private set; }
        public int Tier { get; private set; }

        private readonly VisualElement _art, _chips, _gate;
        private readonly Label _title;
        public readonly Button Start;
        private readonly Button _desk;
        private readonly int _maxChips;
        private readonly bool _narrow;

        private static Game G { get { return Session.G; } }

        public ResearchDrawer(bool narrow)
        {
            var t = Theme.T;
            name = "research-drawer";
            _narrow = narrow;
            _maxChips = narrow ? 2 : Layout.Compact ? 3 : 4;
            AddToClassList("df-card");
            Kit.Pad(this, Mathf.Max(4, t.CardPad - 7));
            Kit.Radius(this, t.Radius);
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            style.marginTop = t.GapS + 2;
            style.display = DisplayStyle.None;

            _art = new VisualElement();
            _art.style.flexShrink = 0;
            Add(_art);
            var mid = new VisualElement();
            mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.flexBasis = 0; mid.style.minWidth = 0;
            mid.style.marginLeft = t.Gap;
            _title = Kit.Display("", Theme.FsBig, Theme.Text, true);
            mid.Add(_title);
            _chips = Wrapped();
            mid.Add(_chips);
            _gate = Wrapped();
            mid.Add(_gate);
            Add(mid);

            var why = Kit.Why(() => OnWhy?.Invoke(Track, Tier));
            why.name = "drawer-why";
            Add(why);
            _desk = Kit.ActionButton("Desk", "research/bay_busy", () => OnDesk?.Invoke());
            _desk.name = "drawer-desk";
            _desk.style.marginLeft = 4;
            _desk.style.flexShrink = 0;
            Add(_desk);
            Start = Kit.ActionButton("Start", null, () => { if (IsOpen) OnStart?.Invoke(Track, Tier); }, Kit.BtnKind.Primary, "$0");
            Start.name = "res-start";
            Start.style.marginLeft = 4;
            Start.style.flexShrink = 0;
            Add(Start);
            var close = Kit.IconButton(IconKind.Close, () => OnClose?.Invoke(), null, Theme.Text);
            close.name = "drawer-close";
            close.style.marginLeft = 4;
            Add(close);
        }

        private static VisualElement Wrapped()
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.flexWrap = Wrap.Wrap;
            return e;
        }

        private static void Put(VisualElement row, VisualElement chip)
        {
            chip.style.marginRight = 6; chip.style.marginTop = 3;
            row.Add(chip);
        }

        public void Open(TrackId t, int tier)
        {
            bool was = IsOpen;
            Track = t; Tier = tier;
            IsOpen = true;
            style.display = DisplayStyle.Flex;
            _art.Clear();
            var pic = Kit.PicTile(ArtKeys.Tier(t, tier), _narrow ? 64 : Layout.Compact ? 88 : Theme.T.CardPic, ArtKeys.TrackColor(t));
            _art.Add(pic);
            Refresh();
            if (!was) Tween.SlideUp(this, 40, 0.22f);
            Tween.PopIn(pic, 0.18f);
        }

        public void Close()
        {
            IsOpen = false;
            style.display = DisplayStyle.None;
        }

        public void Refresh()
        {
            var g = G;
            if (!IsOpen || g == null) return;
            var td = Defs.Tier(Track, Tier);
            if (td == null) { Close(); return; }
            _title.text = ResearchModel.PlainName(Track, Tier);
            int owned = g.S.Tiers[(int)Track], bay = ResearchModel.BayOf(g, Track);
            bool mine = Tier <= owned, busy = bay >= 0 && g.S.Bays[bay].Tier == Tier;
            bool can = ResearchModel.Startable(g, Track, Tier);
            double cash = g.ResearchCash(Track, Tier);

            _chips.Clear();
            if (!mine)
            {
                var d = ResearchModel.PreviewDesign(g);
                int n = 0;
                foreach (var x in ResearchModel.Gains(d == null ? null : ResearchModel.Compute(g, d, Track, Tier), Track, Tier))
                    if (n++ < _maxChips) Put(_chips, ResearchModel.GainChip(x));
            }

            _gate.Clear();
            if (mine) Put(_gate, Kit.Chip("icons/state_ok", "Yours", Theme.Lime));
            else if (busy)
            {
                var sim = ResearchModel.Simulate(g);
                Put(_gate, Kit.Chip("icons/rp", g.S.Bays[bay].RpDone.ToString("0") + "/" + td.Rp));
                Put(_gate, Kit.Chip("icons/stat_time", sim.Eta[bay] > 0 ? sim.Eta[bay] + " wk" : "stuck"));
            }
            else
            {
                if (Tier > owned + 1) Put(_gate, Kit.Chip(ArtKeys.Tier(Track, Tier - 1), "first", Theme.Warn));
                if (td.Year > g.Year) Put(_gate, Kit.Chip("icons/calendar", td.Year.ToString(), Theme.Warn));
                if (td.MasteryUnits > 0)
                {
                    long have = g.UnitsWithTier(Track, Tier - 1);
                    if (have < td.MasteryUnits) Put(_gate, Kit.Chip("icons/nav_products", Game.Units(have) + "/" + Game.Units(td.MasteryUnits), Theme.Warn));
                }
                if (can)
                {
                    var sim = ResearchModel.Simulate(g, (int)Track, Tier);
                    int eta = sim.Eta[sim.Eta.Length - 1];
                    Put(_gate, Kit.Chip("icons/stat_time", eta > 0 ? eta + " wk" : "no points", eta > 0 ? Theme.Text : Theme.Red));
                    if (!g.CanSpend(cash)) Put(_gate, Kit.Chip("icons/state_warn", "Too little money", Theme.Red));
                }
                else if (_gate.childCount == 0)
                {
                    int free = ResearchModel.NextFree(ResearchModel.Simulate(g));
                    Put(_gate, Kit.Chip("research/bay_busy", free > 0 ? "free in " + free + " wk" : "busy", Theme.Warn));
                }
                if (!can) Put(_gate, Kit.Chip("icons/cash", ResearchModel.CompactMoney(cash)));
                double sur = g.Surcharge(Track) - 1;
                if (sur > 0.0005 && !_narrow) Put(_gate, Kit.Chip("research/surcharge", "+" + (sur * 100).ToString("0") + "%", Theme.Warn));
            }

            Start.style.display = can ? DisplayStyle.Flex : DisplayStyle.None;
            Kit.SetAction(Start, null, ResearchModel.CompactMoney(cash));
            Start.SetEnabled(g.CanSpend(cash));
            _desk.style.display = busy ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
