using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    public enum TileState { Owned, InProgress, Available, BaysFull, GateDate, GateMastery, Locked }

    /// <summary>Tile metrics per frame (docs/LAYOUT.md §4.3): Wide 120 to 144 x 72, Regular 128 x 64, Compact 112 x 48 (104 x 44 at the floor).</summary>
    public struct TileSize
    {
        public float W, H, Gap;
        /// <summary>Two-line tile (tier · RP, then the name): the state shows by fill, the rest is in the drawer.</summary>
        public bool Compact;

        public static TileSize For(bool compactFrame, bool floor)
        {
            if (compactFrame) return floor ? new TileSize { W = 104, H = 44, Gap = 4, Compact = true } : new TileSize { W = 112, H = 48, Gap = 4, Compact = true };
            if (Layout.Wide) return new TileSize { W = 120, H = 70, Gap = 6 };   // six rows fit a 1080p window
            return new TileSize { W = 128, H = 64, Gap = 6 };
        }
    }

    /// <summary>
    /// One research tier tile (GAME_DESIGN §13.2): tier number, RP and cash on top, the name, then a state line
    /// (owned, progress, start, date gate or the mastery bar). On Compact it has two lines ("T2 · 40 RP", the name) and
    /// shows its state by fill. Built once, updated in place. A df-hit: tap selects it on touch, click starts it with a mouse.
    /// </summary>
    public sealed class ResearchTile : VisualElement
    {
        /// <summary>Wide sizes (kept for other code); per-frame sizes come from <see cref="TileSize"/>.</summary>
        public const float W = 120, H = 72, GapX = 6;
        public readonly TileSize Size;
        private bool _selected;
        private Game _lastGame;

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

        public ResearchTile(TrackId track, int tier) : this(track, tier, new TileSize { W = W, H = H, Gap = GapX }) { }

        public ResearchTile(TrackId track, int tier, TileSize size)
        {
            Track = track;
            Tier = tier;
            Size = size;
            Def = Defs.Tier(track, tier);
            AddToClassList("df-hit");
            style.width = size.W; style.height = size.H;
            style.flexShrink = 0;
            style.marginRight = size.Gap;
            style.paddingLeft = style.paddingRight = 7;
            style.paddingTop = style.paddingBottom = size.Compact ? 4 : size.H < 70 ? 5 : 7;
            Kit.Radius(this, size.Compact ? 8 : 10);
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
            _tag = Kit.Display("T" + tier, 12, Theme.TextFaint, true);
            _tag.style.letterSpacing = 1;
            _tag.style.marginRight = 4;
            top.Add(_tag);
            // "T12 2.3k RP · $306M" does not fit: the column header already names the tier
            if (!size.Compact && tier >= 10) _tag.style.display = DisplayStyle.None;
            if (!size.Compact) top.Add(Kit.Spacer());
            _cost = Kit.Display("", 12, Theme.TextDim);
            _cost.style.whiteSpace = WhiteSpace.NoWrap;
            top.Add(_cost);
            _check = new Icon(IconKind.Check, 14, Theme.Ink);
            _check.style.marginLeft = 4;
            if (size.Compact) top.Add(Kit.Spacer());
            top.Add(_check);
            Add(top);

            _name = Kit.Display(Def != null ? Def.Name : "", 14, Theme.Text, true);
            // raw size (not Kit-mapped): 14 on every class, 13 for long names on Wide / Regular
            _name.style.fontSize = size.Compact ? Theme.T.Fs : Def != null && Def.Name.Length > 12 ? 13 : 14;
            _name.AddToClassList("df-ellipsis");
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
            _meta = Kit.Display("", 12, Theme.TextDim);
            _meta.style.whiteSpace = WhiteSpace.NoWrap;
            _meta.style.overflow = Overflow.Hidden;
            _meta.style.flexShrink = 1;
            metaRow.Add(_meta);
            metaRow.Add(Kit.Spacer());
            _right = Kit.Display("", 12, Theme.Warn, true);
            _right.style.whiteSpace = WhiteSpace.NoWrap;
            metaRow.Add(_right);
            bottom.Add(metaRow);
            Add(bottom);
            if (size.Compact)
            {
                // two lines: the state line goes (fill shows it); the bar rides along the tile's bottom edge
                metaRow.style.display = DisplayStyle.None;
                bottom.style.position = Position.Absolute;
                bottom.style.left = 0; bottom.style.right = 0; bottom.style.bottom = 0;
                _bar.style.marginBottom = 0;
                Kit.Radius(_bar, 0);
                _check.style.width = 12; _check.style.height = 12;
            }

            foreach (var c in Children()) c.pickingMode = PickingMode.Ignore;
        }

        public bool Clickable { get { return State == TileState.Available || State == TileState.BaysFull; } }

        /// <summary>The touch selection: an amber ring (the drawer / preview shows this tile).</summary>
        public bool Selected
        {
            get { return _selected; }
            set
            {
                if (_selected == value) return;
                _selected = value;
                if (!value && _lastGame != null) Restyle(_lastGame); else ApplySelection();
            }
        }

        private void ApplySelection()
        {
            if (!_selected) return;
            Kit.Border(this, Theme.Amber, 2);
            PadFor(2);
        }

        /// <summary>The padding gives back what a thicker border takes, so the text never shifts or overlaps.</summary>
        private void PadFor(int border)
        {
            float v = Size.Compact ? 4 : Size.H < 70 ? 5 : 7;
            style.paddingTop = style.paddingBottom = v + 1 - border;
            style.paddingLeft = style.paddingRight = 8 - border;
        }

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
            _lastGame = g;
            var tc = ResearchModel.TrackColor(Track);
            _check.style.display = DisplayStyle.None;
            _bar.style.display = DisplayStyle.None;
            _right.text = "";
            RemoveFromClassList("df-card--hover");
            style.borderLeftWidth = style.borderRightWidth = style.borderTopWidth = style.borderBottomWidth = 1;
            PadFor(State == TileState.InProgress ? 2 : 1);
            string rp = Def.Rp >= 1000 ? (Def.Rp / 1000.0).ToString("0.#") + "k" : Def.Rp.ToString();
            // 4-digit RP would run into the tier tag; on Compact the cash moves to the drawer
            if (Size.Compact) _cost.text = Def.Rp > 0 ? "· " + rp + " RP" : "· start";
            else _cost.text = Def.Rp > 0 ? rp + " RP · " + ResearchModel.CompactMoney(Cash) : "Starting tech";
            if (Size.Compact) { _cost.style.flexShrink = 1; _cost.style.overflow = Overflow.Hidden; }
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
                    _meta.text = Layout.Touch ? "Ready to start" : "Click to start";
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
            ApplySelection();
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
