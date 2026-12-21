using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    public enum TileState { Owned, InProgress, Available, BaysFull, GateDate, GateMastery, Locked }

    /// <summary>
    /// One research tier tile, 120 x 72 (GAME_DESIGN §13.2): tier number, RP and cash on top, the name,
    /// then a state line (owned, progress, start, date gate or the mastery bar). Built once, updated in place.
    /// </summary>
    public sealed class ResearchTile : VisualElement
    {
        public const float W = 120, H = 72, GapX = 6;

        public readonly TrackId Track;
        public readonly int Tier;
        public readonly TierDef Def;
        public TileState State { get; private set; }
        public double Cash;            // with the focus surcharge
        public float Progress;         // in-progress fill
        public int Eta = -1;           // in-progress weeks left
        public long ShippedForGate;

        private readonly Label _tag, _cost, _name, _meta, _right;
        private readonly Kit.Bar _bar;
        private readonly VisualElement _glow;
        private readonly Icon _check;
        private float _shownProgress = -1;

        public ResearchTile(TrackId track, int tier)
        {
            Track = track;
            Tier = tier;
            Def = Defs.Tier(track, tier);
            style.width = W; style.height = H;
            style.flexShrink = 0;
            style.marginRight = GapX;
            style.paddingLeft = style.paddingRight = 8;
            style.paddingTop = 7; style.paddingBottom = 7;
            Kit.Radius(this, 10);
            Kit.Border(this, Theme.Hairline);
            style.overflow = Overflow.Hidden;
            style.justifyContent = Justify.SpaceBetween;

            _glow = new VisualElement();
            _glow.style.position = Position.Absolute;
            _glow.style.left = 0; _glow.style.right = 0; _glow.style.top = 0; _glow.style.bottom = 0;
            _glow.style.opacity = 0;
            _glow.pickingMode = PickingMode.Ignore;
            Add(_glow);

            var top = new VisualElement();
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.pickingMode = PickingMode.Ignore;
            _tag = Kit.Display("T" + tier, 11, Theme.TextFaint, true);
            _tag.style.letterSpacing = 1;
            _tag.style.marginRight = 4;
            top.Add(_tag);
            top.Add(Kit.Spacer());
            _cost = Kit.Display("", 11, Theme.TextDim);
            _cost.style.whiteSpace = WhiteSpace.NoWrap;
            top.Add(_cost);
            _check = new Icon(IconKind.Check, 14, Theme.Ink);
            _check.style.marginLeft = 4;
            top.Add(_check);
            Add(top);

            _name = Kit.Display(Def != null ? Def.Name : "", Def != null && Def.Name.Length > 12 ? 13 : 14, Theme.Text, true);
            _name.style.whiteSpace = WhiteSpace.NoWrap;
            _name.style.overflow = Overflow.Hidden;
            _name.style.textOverflow = TextOverflow.Ellipsis;
            _name.pickingMode = PickingMode.Ignore;
            Add(_name);

            var bottom = new VisualElement();
            bottom.pickingMode = PickingMode.Ignore;
            _bar = new Kit.Bar(Theme.Teal, 4);
            _bar.style.marginBottom = 3;
            _bar.pickingMode = PickingMode.Ignore;
            bottom.Add(_bar);
            var metaRow = new VisualElement();
            metaRow.style.flexDirection = FlexDirection.Row;
            metaRow.style.alignItems = Align.Center;
            _meta = Kit.Display("", 11, Theme.TextDim);
            _meta.style.whiteSpace = WhiteSpace.NoWrap;
            _meta.style.overflow = Overflow.Hidden;
            _meta.style.flexShrink = 1;
            metaRow.Add(_meta);
            metaRow.Add(Kit.Spacer());
            _right = Kit.Display("", 11, Theme.Warn, true);
            _right.style.whiteSpace = WhiteSpace.NoWrap;
            metaRow.Add(_right);
            bottom.Add(metaRow);
            Add(bottom);

            foreach (var c in Children()) c.pickingMode = PickingMode.Ignore;
        }

        public bool Clickable { get { return State == TileState.Available || State == TileState.BaysFull; } }

        /// <summary>Works out the tile's state from the game and restyles it.</summary>
        public void Apply(Game g, ResearchModel.BaySim sim)
        {
            if (Def == null) return;
            int owned = g.S.Tiers[(int)Track];
            int next = owned + 1;
            int bay = ResearchModel.BayOf(g, Track);
            Cash = g.ResearchCash(Track, Tier);
            ShippedForGate = Tier >= 2 ? g.UnitsWithTier(Track, Tier - 1) : 0;
            if (Tier <= owned) State = TileState.Owned;
            else if (Tier == next && bay >= 0 && g.S.Bays[bay].Tier == Tier)
            {
                State = TileState.InProgress;
                Progress = Def.Rp > 0 ? (float)(g.S.Bays[bay].RpDone / Def.Rp) : 1;
                Eta = sim != null && bay < sim.Eta.Length ? sim.Eta[bay] : -1;
            }
            else if (Tier == next)
            {
                string why;
                if (g.NextTierAvailable(Track, out why)) State = ResearchModel.FreeBay(g) >= 0 ? TileState.Available : TileState.BaysFull;
                else if (Def.Year > g.Year) State = TileState.GateDate;
                else if (Def.MasteryUnits > 0 && ShippedForGate < Def.MasteryUnits) State = TileState.GateMastery;
                else State = TileState.Locked;
            }
            else State = TileState.Locked;
            Restyle(g);
        }

        private void Restyle(Game g)
        {
            var tc = ResearchModel.TrackColor(Track);
            _check.style.display = DisplayStyle.None;
            _bar.style.display = DisplayStyle.None;
            _right.text = "";
            RemoveFromClassList("df-card--hover");
            style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = 1;
            _cost.text = Def.Rp > 0 ? (Def.Rp >= 1000 ? (Def.Rp / 1000.0).ToString("0.#") + "k" : Def.Rp.ToString()) + " RP · " + ResearchModel.CompactMoney(Cash) : "Starting tech";   // 4-digit RP would run into the tier tag
            _glow.style.backgroundColor = tc;
            double sur = g.Surcharge(Track) - 1;

            switch (State)
            {
                case TileState.Owned:
                    style.backgroundColor = ResearchModel.A(tc, 0.88f);
                    Kit.Border(this, tc);
                    _tag.style.color = ResearchModel.A(Theme.Ink, 0.65f);
                    _cost.text = "";
                    _check.style.display = DisplayStyle.Flex;
                    _name.style.color = Theme.Ink;
                    _meta.text = Tier == 1 ? "Starting tech" : "Researched";
                    _meta.style.color = ResearchModel.A(Theme.Ink, 0.7f);
                    _cost.style.color = Theme.Ink;
                    break;

                case TileState.InProgress:
                    style.backgroundColor = Theme.Raised;
                    Kit.Border(this, tc, 2);
                    _tag.style.color = tc;
                    _cost.style.color = Theme.TextDim;
                    _name.style.color = Theme.Text;
                    _bar.style.display = DisplayStyle.Flex;
                    _bar.SetColor(tc);
                    AnimateBar(Progress);
                    _meta.text = (Progress * 100).ToString("0") + "%" + (Eta > 0 ? " · " + Eta + " wk" : Eta < 0 ? " · stalled" : "");
                    _meta.style.color = Theme.Text;
                    break;

                case TileState.Available:
                    style.backgroundColor = Theme.Raised2;
                    Kit.Border(this, ResearchModel.A(Theme.Amber, 0.85f));
                    AddToClassList("df-card--hover");
                    _tag.style.color = Theme.Amber;
                    _cost.style.color = Theme.Text;
                    _name.style.color = Theme.Text;
                    _meta.text = "Click to start";
                    _meta.style.color = Theme.Amber;
                    if (sur > 0.0005) _right.text = "+" + (sur * 100).ToString("0") + "%";
                    break;

                case TileState.BaysFull:
                    style.backgroundColor = Theme.Raised;
                    Kit.Border(this, ResearchModel.A(Theme.Amber, 0.35f));
                    _tag.style.color = ResearchModel.A(Theme.Amber, 0.7f);
                    _cost.style.color = Theme.TextDim;
                    _name.style.color = Theme.Text;
                    _meta.text = "Ready · bays full";
                    _meta.style.color = Theme.TextDim;
                    if (sur > 0.0005) _right.text = "+" + (sur * 100).ToString("0") + "%";
                    break;

                case TileState.GateDate:
                    style.backgroundColor = Theme.Panel;
                    Kit.Border(this, Theme.Hairline);
                    _tag.style.color = Theme.TextFaint;
                    _cost.style.color = Theme.TextFaint;
                    _name.style.color = Theme.TextDim;
                    _meta.text = "Available " + Def.Year;
                    _meta.style.color = Theme.TextDim;
                    break;

                case TileState.GateMastery:
                    style.backgroundColor = Theme.Panel;
                    Kit.Border(this, Theme.Hairline);
                    _tag.style.color = Theme.TextFaint;
                    _cost.style.color = Theme.TextFaint;
                    _name.style.color = Theme.TextDim;
                    _bar.style.display = DisplayStyle.Flex;
                    _bar.SetColor(ResearchModel.A(tc, 0.8f));
                    AnimateBar(Def.MasteryUnits > 0 ? (float)ShippedForGate / Def.MasteryUnits : 0);
                    _meta.text = Game.Units(ShippedForGate) + " / " + Game.Units(Def.MasteryUnits) + " shipped";
                    _meta.style.color = Theme.TextDim;
                    break;

                default:
                    style.backgroundColor = ResearchModel.A(Theme.Panel, 0.6f);
                    Kit.Border(this, ResearchModel.A(Theme.Hairline, 0.6f));
                    _tag.style.color = Theme.TextFaint;
                    _cost.style.color = Theme.TextFaint;
                    _name.style.color = Theme.TextFaint;
                    _meta.text = Def.MasteryUnits > 0 ? Def.Year + " · ship " + Game.Units(Def.MasteryUnits) : "From " + Def.Year;
                    _meta.style.color = Theme.TextFaint;
                    break;
            }
        }

        private void AnimateBar(float to)
        {
            to = Mathf.Clamp01(to);
            if (_shownProgress < 0 || Mathf.Abs(_shownProgress - to) < 0.001f) { _shownProgress = to; _bar.SetValue(to); return; }
            float from = _shownProgress;
            _shownProgress = to;
            Tween.To(0.6f, k => _bar.SetValue(Mathf.Lerp(from, to, k)), Tween.OutCubic, null, 0, _bar);
        }

        /// <summary>The completion beat: a glow wash in the track colour and a pulse.</summary>
        public void Celebrate(float delay = 0)
        {
            var glow = _glow;
            Tween.To(1.4f, k => glow.style.opacity = 0.9f * (1 - k), Tween.OutCubic, null, delay, glow);
            Tween.To(0.55f, k =>
            {
                float s = 1 + 0.09f * Mathf.Sin(k * Mathf.PI);
                style.scale = new Scale(new Vector3(s, s, 1));
            }, Tween.Linear, () => style.scale = new Scale(Vector3.one), delay, this);
        }

        public void Nudge() { Tween.Shake(this, 4, 0.3f); }
    }
}
