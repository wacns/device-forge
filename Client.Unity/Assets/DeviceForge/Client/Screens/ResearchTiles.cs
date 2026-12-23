using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    public enum TileState { Available, Saving, Working, Locked, Complete }

    /// <summary>
    /// One line of the spec sheet as a tile (docs/DEPTH.md 7.2): the picture of the newest generation, its name, the number on
    /// the player's phone, the small upgrades as pips (lime Stronger, blue Leaner), and the cheapest price. Bright with an amber
    /// price: it can be bought now. A star: a breakthrough can start. A red dot: shops expect more. The tenth is Extras.
    /// </summary>
    public sealed class ResearchTile : VisualElement
    {
        /// <summary>The line, or -1 for Extras.</summary>
        public readonly int Index;
        public TileState State { get; private set; }

        private readonly Picture _pic, _star, _footPic;
        private readonly Label _name, _now, _price;
        private readonly VisualElement _pips, _foot, _dot, _art;
        private readonly Kit.Bar _bar;

        public ResearchTile(int index, float width, float height, Action onTap)
        {
            Index = index;
            var t = Theme.T;
            name = "spec-" + (index < 0 ? "Extras" : ((LineId)index).ToString());
            AddToClassList("df-card");
            AddToClassList("df-card--hover");
            float pad = Layout.Compact ? 5 : 10;
            Kit.Pad(this, pad);
            Kit.Radius(this, t.Radius);
            style.width = width; style.height = height;
            style.flexShrink = 0;
            style.flexDirection = FlexDirection.Column;
            Kit.Click(this, onTap);

            float inner = height - 2 * pad - 6;                       // the card's border is 3 u
            float numberH = Layout.Compact ? 20 : 30, footH = 26;
            bool tight = width < 140;
            float word = Layout.Compact ? (tight ? 58 : 66) : 92;     // room for "Software" beside the picture
            float pic = Mathf.Floor(Mathf.Clamp(inner - numberH - footH - 2, 28, Mathf.Min(150, width - 2 * pad - 6 - 4 - word)));

            // tablets have tall narrow tiles: the picture stands over the name there
            bool tall = height >= 170 && width < 240;
            if (tall) pic = Mathf.Floor(Mathf.Clamp(inner - numberH - footH - 26, 28, Mathf.Min(150, width - 2 * pad - 16)));
            var top = TeamKit.Row();
            if (tall) { top.style.flexDirection = FlexDirection.Column; top.style.justifyContent = Justify.Center; }
            top.style.flexGrow = 1;
            top.style.minHeight = 0;
            _art = Kit.PicTile("parts/part_unknown", pic, index < 0 ? ArtKeys.Extras : ResearchModel.LineColor((LineId)index));
            _pic = _art.Q<Picture>();
            top.Add(_art);
            _name = Kit.Display(index < 0 ? "Extras" : Lines.Line((LineId)index).Name, Layout.Compact ? (tight ? Theme.FsTiny : Theme.FsSmall) : Theme.Fs, Theme.Text, true);
            _name.style.marginLeft = tall ? 0 : 4;
            _name.style.flexShrink = 1;
            _name.style.whiteSpace = WhiteSpace.NoWrap;
            top.Add(_name);
            Add(top);

            _now = Kit.Display("", Theme.FsBig, Theme.Text, true);
            _now.style.fontSize = Layout.Compact ? 15 : Theme.T.FsBig;
            _now.style.height = numberH;
            _now.style.flexShrink = 0;
            _now.style.whiteSpace = WhiteSpace.NoWrap;
            _now.style.unityTextAlign = tall ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            Add(_now);

            _foot = TeamKit.Row();
            _foot.style.height = footH;
            _foot.style.flexShrink = 0;
            _foot.style.backgroundColor = Theme.Well;
            _foot.style.paddingLeft = 5; _foot.style.paddingRight = 6;
            Kit.Radius(_foot, 9);
            _pips = TeamKit.Row();
            _foot.Add(_pips);
            _bar = new Kit.Bar(Theme.Violet, 8);
            _bar.style.flexGrow = 1;
            _bar.style.marginRight = 6;
            _foot.Add(_bar);
            _foot.Add(Kit.Spacer());
            _footPic = Kit.Pic("icons/rp", 16);
            _foot.Add(_footPic);
            _price = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _price.style.marginLeft = 3;
            _price.style.whiteSpace = WhiteSpace.NoWrap;
            _foot.Add(_price);
            Add(_foot);

            _star = Kit.Pic("icons/star", 24);
            _star.style.position = Position.Absolute;
            _star.style.right = 1; _star.style.top = 1;
            Add(_star);
            _dot = new VisualElement();
            _dot.style.position = Position.Absolute;
            _dot.style.width = _dot.style.height = 14;
            _dot.style.left = 1; _dot.style.top = 1;
            _dot.style.backgroundColor = Theme.Red;
            Kit.Radius(_dot, 7);
            Kit.Border(_dot, Theme.Well, 2);
            Add(_dot);
            this.Query<VisualElement>().ForEach(e => { if (e != this) e.pickingMode = PickingMode.Ignore; });
        }

        public void Show(Game g, SpecRow row)
        {
            var line = (LineId)Index;
            int best = g.BestGen(line);
            _pic.Key = ResearchModel.LinePicture(g, line);
            _now.text = ResearchModel.Short(row != null && row.Now.Length > 0 ? row.Now : Lines.Number(line, best, best > 0 ? g.S.Tech.Strong[Game.TechKey(line, best)] : 0));

            Fit(_now);
            Upgrade cheap = null, big = null, ahead = null;
            foreach (var u in g.Upgrades(line, null))
            {
                if (u.Big) big = u;
                if (u.OpensWeek > g.S.Week) { ahead = u; continue; }
                if (u.Big && ResearchModel.ProjectOn(g, line) != null) continue;
                if (cheap == null || u.Rp < cheap.Rp || u.CanBuy && !cheap.CanBuy) cheap = u;
            }
            _pips.Clear();
            if (best > 0)
            {
                int key = Game.TechKey(line, best), strong = g.S.Tech.Strong[key], lean = g.S.Tech.Lean[key], refine = g.S.Tech.Refine[key];
                if (refine > 0) for (int i = 0; i < 4; i++) _pips.Add(Pip(i < refine, Theme.Violet));   // all four small ones are bought by then
                else for (int i = 0; i < 4; i++) _pips.Add(Pip(i < 2 ? i < strong : i - 2 < lean, i < 2 ? Theme.Lime : Theme.Blue));
            }
            var work = ResearchModel.ProjectOn(g, line);
            Foot(g, cheap, ahead, work);
            bool star = big != null && big.CanBuy;
            _star.style.display = star ? DisplayStyle.Flex : DisplayStyle.None;
            _dot.style.display = row != null && row.Missing ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void ShowExtras(Game g)
        {
            Upgrade cheap = null, ahead = null;
            foreach (var u in g.ExtraOffers(null))
            {
                if (u.OpensWeek > g.S.Week) { if (ahead == null) ahead = u; continue; }
                if (cheap == null || u.Rp < cheap.Rp) cheap = u;
            }
            var own = g.S.Tech.Extras;
            _pic.Key = cheap != null ? ResearchModel.ExtraPicture(cheap.Extra) : own.Count > 0 ? ResearchModel.ExtraPicture(own[own.Count - 1]) : "icons/line_extras";
            _now.text = (3 + own.Count) + " of " + (3 + Lines.Extras.Length);
            _pips.Clear();
            Foot(g, cheap, ahead, null);
            _star.style.display = DisplayStyle.None;
            _dot.style.display = MissingExtra(g) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>Shops of this year want an extra the company cannot make yet.</summary>
        private static bool MissingExtra(Game g)
        {
            foreach (var m in Rating.MustHaves)
            {
                if (m.Extra < 0 || g.Year < m.Year || g.S.Tech.Extras.Contains(m.Extra)) continue;
                if (m.Extra == 8 && g.S.Tech.Extras.Contains(12)) continue;   // a face key opens a phone as well as a finger key
                return true;
            }
            return false;
        }

        private void Foot(Game g, Upgrade cheap, Upgrade ahead, Project work)
        {
            bool now = cheap != null && cheap.CanBuy;
            _bar.style.display = work != null ? DisplayStyle.Flex : DisplayStyle.None;
            _pips.style.display = work != null || cheap == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (work != null) _bar.SetValue(ResearchModel.Share(work));
            State = now ? TileState.Available : work != null ? TileState.Working : cheap != null ? TileState.Saving : ahead != null ? TileState.Locked : TileState.Complete;
            if (cheap != null) { _footPic.Key = "icons/rp"; _price.text = ResearchModel.Points(cheap.Rp); }
            else if (ahead != null) { _footPic.Key = "icons/calendar"; _price.text = ResearchModel.Month(ahead.OpensWeek); }
            else { _footPic.Key = "icons/state_ok"; _price.text = "All"; }
            _foot.style.backgroundColor = now ? Theme.Amber : Theme.Well;
            _price.style.color = now ? Theme.OnAmber : Theme.Text;
            bool locked = State == TileState.Locked && (Index >= 0 && g.BestGen((LineId)Index) == 0);
            _art.style.opacity = locked ? 0.45f : now ? 1 : 0.8f;
        }

        /// <summary>Long figures get a smaller type rather than run out of the tile.</summary>
        private static void Fit(Label l)
        {
            if (!Layout.Compact) return;
            int n = l.text.Length;
            l.style.fontSize = n <= 11 ? 15 : n <= 14 ? 13 : 12;
        }

        private static VisualElement Pip(bool on, Color c)
        {
            var p = new VisualElement();
            p.style.width = p.style.height = 9;
            p.style.marginRight = 2;
            Kit.Radius(p, 5);
            Kit.Border(p, on ? Theme.Well : Theme.TextDim, 1.5f);
            p.style.backgroundColor = on ? c : Color.clear;
            return p;
        }

        /// <summary>The picture jumps: something new is on this line.</summary>
        public void Celebrate(float delay = 0)
        {
            if (panel == null) return;
            if (delay <= 0) { Tween.Pulse(this, 0.06f, 0.4f); return; }
            schedule.Execute(() => { if (panel != null) Tween.Pulse(this, 0.06f, 0.4f); }).StartingIn((long)(delay * 1000));
        }
    }
}
