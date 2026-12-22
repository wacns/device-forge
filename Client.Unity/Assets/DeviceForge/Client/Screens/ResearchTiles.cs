using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    public enum TileState { Owned, InProgress, Available, BaysFull, GateDate, GateMastery, Locked }

    /// <summary>
    /// One research step as a picture (docs/VISUAL.md §3.3). A card (six on the screen, one per track, showing the step that
    /// is next) has the picture, a plain name, what it is good for and its price or lock. A map tile has the picture and one
    /// figure. A tap selects it; only Start in the drawer spends money.
    /// </summary>
    public sealed class ResearchTile : VisualElement
    {
        public readonly TrackId Track;
        public int Tier { get; private set; }
        public TierDef Def { get; private set; }
        public TileState State { get; private set; }
        public readonly bool Card;

        private readonly VisualElement _art, _gain, _foot, _glow;
        private readonly Picture _pic, _footPic, _corner;
        private readonly Label _name, _footText;
        private readonly Kit.Bar _bar;
        private bool _selected;
        private float _shown = -1;

        /// <param name="card">True: one of the six big cards. False: a tile of the map.</param>
        public ResearchTile(TrackId track, int tier, bool card, float pic)
        {
            Track = track;
            Card = card;
            var t = Theme.T;
            AddToClassList("df-card");
            AddToClassList("df-card--hover");
            Kit.Hit(this);
            Kit.Radius(this, card ? t.Radius : 12);
            Kit.Pad(this, card ? Mathf.Max(2, t.CardPad - 8) : 0);
            style.alignItems = Align.Center;
            style.overflow = Overflow.Hidden;
            style.minWidth = 0;

            _glow = new VisualElement();
            _glow.style.position = Position.Absolute;
            _glow.style.left = _glow.style.right = _glow.style.top = _glow.style.bottom = 0;
            _glow.style.opacity = 0;
            _glow.style.backgroundColor = Theme.Amber;
            Add(_glow);

            _art = new VisualElement();
            _art.style.flexShrink = 0;
            if (card)
            {
                var tile = Kit.PicTile(ArtKeys.Tier(track, tier), pic, ArtKeys.TrackColor(track));
                _pic = tile.Q<Picture>();
                _art.Add(tile);
            }
            else
            {
                _pic = Kit.Pic(ArtKeys.Tier(track, tier), pic);
                _art.Add(_pic);
            }
            _corner = Kit.Pic("icons/state_ok", card ? 26 : 20);
            _corner.style.position = Position.Absolute;
            _corner.style.right = -4; _corner.style.bottom = -2;
            _art.Add(_corner);
            Add(_art);

            _name = Kit.Display("", Theme.Fs, Theme.Text, true);
            _name.style.unityTextAlign = TextAnchor.MiddleCenter;
            _name.style.marginTop = 4;
            _name.style.flexShrink = 0;
            _gain = new VisualElement();
            _gain.style.marginTop = 4;
            _gain.style.flexShrink = 0;
            if (card) { Add(Kit.Spacer()); Add(_name); Add(_gain); Add(Kit.Spacer()); }

            _bar = new Kit.Bar(Theme.Teal, card ? 10 : 6);
            _bar.style.alignSelf = Align.Stretch;
            _bar.style.marginLeft = _bar.style.marginRight = 4;
            Add(_bar);
            _foot = new VisualElement();
            _foot.style.flexDirection = FlexDirection.Row;
            _foot.style.alignItems = Align.Center;
            _foot.style.justifyContent = Justify.Center;
            _foot.style.flexShrink = 0;
            if (card)
            {
                _foot.style.backgroundColor = Theme.Well;
                Kit.Radius(_foot, 12);
                _foot.style.height = 28;
                _foot.style.marginTop = 4;
                _foot.style.paddingLeft = 4; _foot.style.paddingRight = 8;
            }
            _footPic = Kit.Pic("icons/cash", card ? 22 : 16);
            _foot.Add(_footPic);
            _footText = Kit.Display("", card ? Theme.FsSmall : Theme.FsTiny, Theme.Text, true);
            _footText.style.whiteSpace = WhiteSpace.NoWrap;
            _footText.style.marginLeft = 3;
            _foot.Add(_footText);
            Add(_foot);
            SetTier(tier);
            this.Query<VisualElement>().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
        }

        private void SetTier(int tier)
        {
            if (Tier == tier) return;
            Tier = tier;
            Def = Defs.Tier(Track, tier);
            _shown = -1;
            _pic.Key = ArtKeys.Tier(Track, tier);
            if (!Card) return;
            _name.text = ResearchModel.PlainName(Track, tier);
            _gain.Clear();
            var chip = Kit.Chip(ResearchModel.GainPicture(Track, tier), ResearchModel.GainSign(Track, tier), Theme.Lime);
            chip.pickingMode = PickingMode.Ignore;
            _gain.Add(chip);
        }

        /// <summary>While the drawer is open a card keeps its picture, and its name where there is room.</summary>
        public void Fold(bool folded, bool name)
        {
            if (!Card) return;
            _gain.style.display = _foot.style.display = folded ? DisplayStyle.None : DisplayStyle.Flex;
            _name.style.display = folded && !name ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public bool Selected
        {
            get { return _selected; }
            set { _selected = value; EnableInClassList("df-card--selected", value); Edge(); }
        }

        /// <summary>Works out the state from the game. A card moves on to its track's next step by itself.</summary>
        public void Apply(Game g, ResearchModel.BaySim sim)
        {
            int owned = g.S.Tiers[(int)Track];
            if (Card) SetTier(Math.Min(owned + 1, Defs.Track(Track).Tiers));
            if (Def == null) return;
            int bay = ResearchModel.BayOf(g, Track);
            string why;
            if (Tier <= owned) State = TileState.Owned;
            else if (Tier > owned + 1) State = TileState.Locked;
            else if (bay >= 0 && g.S.Bays[bay].Tier == Tier) State = TileState.InProgress;
            else if (g.NextTierAvailable(Track, out why)) State = ResearchModel.FreeBay(g) >= 0 ? TileState.Available : TileState.BaysFull;
            else if (Def.Year > g.Year) State = TileState.GateDate;
            else if (Def.MasteryUnits > 0 && g.UnitsWithTier(Track, Tier - 1) < Def.MasteryUnits) State = TileState.GateMastery;
            else State = TileState.Locked;

            bool locked = State == TileState.GateDate || State == TileState.GateMastery || State == TileState.Locked;
            bool busy = State == TileState.InProgress;
            _art[0].style.opacity = locked ? 0.45f : 1;
            _corner.style.display = locked || State == TileState.Owned ? DisplayStyle.Flex : DisplayStyle.None;
            _corner.Key = locked ? "icons/state_lock" : "icons/state_ok";
            _bar.style.display = busy || State == TileState.GateMastery ? DisplayStyle.Flex : DisplayStyle.None;
            var ink = Theme.Text;
            double cash = g.ResearchCash(Track, Tier);
            switch (State)
            {
                case TileState.Owned:
                    Foot("icons/state_ok", Card ? "Done" : "");
                    break;
                case TileState.InProgress:
                    int eta = sim != null && bay < sim.Eta.Length ? sim.Eta[bay] : -1;
                    _bar.SetColor(Theme.Lime);
                    Fill(Def.Rp > 0 ? (float)(g.S.Bays[bay].RpDone / Def.Rp) : 1);
                    Foot("icons/stat_time", eta > 0 ? eta + " wk" : "stuck");
                    break;
                case TileState.Available:
                case TileState.BaysFull:
                    if (Card && !g.CanSpend(cash)) ink = Theme.Red;
                    Foot("icons/cash", ResearchModel.CompactMoney(cash));
                    break;
                case TileState.GateMastery:
                    long have = g.UnitsWithTier(Track, Tier - 1);
                    _bar.SetColor(Theme.Warn);
                    Fill((float)have / Def.MasteryUnits);
                    Foot("icons/nav_products", Game.Units(Def.MasteryUnits));
                    break;
                default:
                    Foot("icons/calendar", Def.Year.ToString());
                    break;
            }
            _footText.style.color = ink;
            if (!Card)
            {
                var c = ArtKeys.TrackColor(Track);
                if (State == TileState.Owned) Kit.PaintGradient(this, c, Color.Lerp(c, Color.black, 0.3f));
                else style.backgroundImage = StyleKeyword.None;
                style.backgroundColor = State == TileState.Owned ? c : locked ? ResearchModel.A(Theme.Well, 0.85f) : Theme.W.CardLight;
                _footPic.style.display = State == TileState.Owned ? DisplayStyle.None : DisplayStyle.Flex;
            }
            Edge();
        }

        /// <summary>Ready steps have a light edge, the selected one an amber one (Main.uss).</summary>
        private void Edge()
        {
            bool lit = !_selected && (State == TileState.Available || State == TileState.InProgress);
            var c = lit ? new StyleColor(Card || State == TileState.InProgress ? Theme.W.Accent : Theme.Amber) : new StyleColor(StyleKeyword.Null);
            style.borderLeftColor = style.borderRightColor = style.borderTopColor = style.borderBottomColor = c;
        }

        private void Foot(string key, string text)
        {
            _footPic.Key = key;
            _footText.text = text;
            _footText.style.display = text.Length == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        }

        private void Fill(float to)
        {
            to = Mathf.Clamp01(to);
            if (_shown < 0 || panel == null || Mathf.Abs(_shown - to) < 0.001f) { _shown = to; Tween.Cancel(_bar); _bar.SetValue(to); return; }
            float from = _shown;
            _shown = to;
            Tween.To(0.6f, k => _bar.SetValue(Mathf.Lerp(from, to, k)), Tween.OutCubic, null, 0, _bar);
        }

        /// <summary>The moment a step is invented (or started): a warm wash and a hop.</summary>
        public void Celebrate(float delay = 0)
        {
            Tween.To(1.2f, k => _glow.style.opacity = 0.7f * (1 - k), Tween.OutCubic, null, delay, _glow);
            Tween.Pulse(_art, 0.18f, 0.5f);
        }

        public void Nudge() { Tween.Shake(this, 4, 0.3f); }
    }
}
