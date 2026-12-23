using System;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// The research points in the top bar (docs/DEPTH.md 2.3): a drop with a ring that fills towards the next goal, the total
    /// the player owns as the largest number of the bar, the points a week under it, and an amber count of what can be
    /// bought now. The one violet thing in the bar; it never folds away. A tap goes to the goal.
    /// </summary>
    public sealed class PointsTile : VisualElement
    {
        public static readonly Color Violet = Theme.Hex(0xA47CFF);

        /// <summary>The drop picture: where drops land and where a price flies off.</summary>
        public readonly Picture Drop;
        private readonly Ring _ring;
        private readonly Label _total, _rate, _count;
        private readonly bool _small;
        private double _shown = double.NaN;      // where the number stands, or is rolling to
        private float _onScreen;
        private Game _game;
        private string _key;                     // what the goal and the count were worked out for
        private int _can = -1;
        private bool _full;

        public PointsTile(Action onClick)
        {
            _small = Layout.Compact;
            name = "rp-tile";
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            style.height = 44;
            style.minWidth = _small ? 92 : 108;
            style.paddingLeft = 4; style.paddingRight = 10;
            style.backgroundColor = Theme.Well;
            Kit.Radius(this, 14);
            Kit.Border(this, new Color(Violet.r, Violet.g, Violet.b, 0.55f), 2);

            var face = new VisualElement { pickingMode = PickingMode.Ignore };
            face.style.width = face.style.height = 38;
            face.style.flexShrink = 0;
            face.style.alignItems = Align.Center; face.style.justifyContent = Justify.Center;
            _ring = new Ring { Width = 3, Color = Violet, Track = new Color(Violet.r, Violet.g, Violet.b, 0.25f), pickingMode = PickingMode.Ignore };
            _ring.style.position = Position.Absolute;
            _ring.style.left = _ring.style.right = _ring.style.top = _ring.style.bottom = 0;
            face.Add(_ring);
            Drop = Kit.Pic("icons/rp", 26);
            Drop.name = "rp-drop";
            face.Add(Drop);
            Add(face);

            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.marginLeft = 9;   // clear of the amber count
            words.style.justifyContent = Justify.Center;
            _total = Kit.Display("0", 24, Theme.Text, true);
            _total.name = "rp-value";
            _total.style.fontSize = 22;
            _total.style.height = 24;
            _rate = Kit.Display("", 13, Theme.TextDim);
            _rate.name = "rp-rate";
            _rate.style.fontSize = 12;
            _rate.style.height = 14;
            _rate.style.marginTop = 1;
            foreach (var l in new[] { _total, _rate })
            {
                l.pickingMode = PickingMode.Ignore;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.unityTextAlign = TextAnchor.MiddleLeft;
                words.Add(l);
            }
            Add(words);

            _count = Kit.Display("", 12, Theme.OnAmber, true);
            _count.name = "rp-count";
            _count.pickingMode = PickingMode.Ignore;
            _count.style.fontSize = 12;
            _count.style.position = Position.Absolute;
            _count.style.left = 26; _count.style.top = 0;   // it swells when it grows: still inside a small screen
            _count.style.minWidth = _count.style.height = 18;
            _count.style.paddingLeft = _count.style.paddingRight = 4;
            _count.style.backgroundColor = Theme.Amber;
            _count.style.unityTextAlign = TextAnchor.MiddleCenter;
            _count.style.display = DisplayStyle.None;
            Kit.Radius(_count, 9);
            Add(_count);

            Kit.Click(this, onClick);
            Kit.Tip(this, Tip);
        }

        /// <summary>"40", "1,240", "12.4k": five figures and more would push the cash off a small phone.</summary>
        public static string Text(double points)
        {
            double p = Math.Floor(points + 1e-6);
            if (p < 10000) return p.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture);
            return (Math.Floor(p / 100) / 10).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "k";
        }

        private static string Tip()
        {
            var g = Session.G;
            if (g == null) return "";
            string s = "Your people think up " + g.RpPerWeek().ToString("0.0") + " points a week. Points make parts better.";
            var goal = g.NextGoal();
            if (goal == null) return s;
            double left = Math.Ceiling(goal.Rp - g.Rp);
            return s + "\nNext: " + Name(goal) + (left > 0 ? ", " + left.ToString("0") + " more points." : ", ready now.");
        }

        private static string Name(Upgrade u) { return u.Extra >= 0 || u.Big ? u.Title : u.Title + " " + u.Line; }

        /// <summary>
        /// Shows the state of the game. landing: seconds until flying drops reach the tile (the number waits for them).
        /// bump: this is a new week.
        /// </summary>
        public void Sync(Game g, float landing, bool bump)
        {
            if (g == null) return;
            double rate = g.RpPerWeek();
            string r = "+" + rate.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            if (_rate.text != r) _rate.text = r;
            bool same = _game == g && !double.IsNaN(_shown);
            _game = g;
            double to = g.Rp, from = _shown;
            _shown = to;
            if (!same || Math.Floor(from + 1e-6) == Math.Floor(to + 1e-6)) { if (!same) { Tween.Cancel(_total); _total.text = Text(to); } }
            else Roll(from, to, to > from ? landing : 0);
            if (bump && same && to > from && !Tween.ReduceMotion) Schedule(landing, () => Tween.Pulse(Drop, 0.18f, 0.3f));
            Goal(g);
        }

        private void Schedule(float after, Action a) { if (after <= 0) a(); else schedule.Execute(a).StartingIn((long)(after * 1000)); }

        private void Roll(double from, double to, float after)
        {
            Tween.Cancel(_total);
            // a roll that was cut short goes on from where the number stands
            double start = _onScreen > 0 && Math.Abs(_onScreen - from) < Math.Abs(to - from) + 200 ? _onScreen : from;
            Tween.To(0.35f, k =>
            {
                double v = start + (to - start) * k;
                _onScreen = (float)v;
                _total.text = Text(k >= 1 ? to : v);
            }, Tween.OutCubic, () => { _total.text = Text(to); _onScreen = (float)to; }, after, _total);
            if (to >= from) return;
            // spending is as visible as earning: the price drops out of the tile
            double cost = Math.Round(from - to);
            if (cost < 1 || Reward.Layer == null || Reward.Layer.panel == null || panel == null) return;
            var l = Kit.Display("\u2212" + Text(cost), 20, Violet, true);
            l.pickingMode = PickingMode.Ignore;
            l.style.position = Position.Absolute;
            l.style.backgroundColor = Theme.Well;
            l.style.paddingLeft = l.style.paddingRight = 8;
            Kit.Radius(l, 10);
            var at = Reward.Layer.WorldToLocal(new Vector2(worldBound.xMin + 40, worldBound.yMax + 2));
            l.style.left = at.x; l.style.top = at.y;
            Reward.Layer.Add(l);
            bool still = Tween.ReduceMotion;
            Tween.To(0.9f, k =>
            {
                l.style.opacity = Mathf.Clamp01((1 - k) * 3);
                if (!still) l.style.translate = new Translate(0, 14 * k);
            }, Tween.Linear, () => l.RemoveFromHierarchy(), 0, l);
        }

        /// <summary>The ring and the count. Working them out looks at every line, so only when something they depend on changed.</summary>
        private void Goal(Game g)
        {
            var t = g.S.Tech;
            string key = g.S.Week + "|" + Math.Floor(g.Rp) + "|" + Math.Floor(g.S.Cash / 1000) + "|" + t.Projects.Count + "|" + t.Extras.Count + "|" + g.S.People.Pin + "|" + (g.TutorialOn ? 1 : 0);
            if (key == _key) return;
            _key = key;
            Upgrade goal; int can;
            try { goal = g.NextGoal(); can = g.CanBuyCount(); }
            catch (Exception e) { Debug.LogException(e); return; }
            _ring.Value = goal == null ? 1 : Mathf.Clamp01((float)(g.Rp / Math.Max(1, goal.Rp)));
            _full = goal != null && _ring.Value >= 1;
            _ring.Color = _full ? Theme.Amber : Violet;
            _ring.MarkDirtyRepaint();
            Kit.Border(this, _full ? Theme.Amber : new Color(Violet.r, Violet.g, Violet.b, 0.55f), 2);
            if (can != _can)
            {
                bool more = can > _can && _can >= 0;
                _can = can;
                _count.text = can > 99 ? "99" : can.ToString();
                _count.style.display = can > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (more) Tween.Pulse(_count, 0.35f, 0.35f);
            }
        }
    }
}
