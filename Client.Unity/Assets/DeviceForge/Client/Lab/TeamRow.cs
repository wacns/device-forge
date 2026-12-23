using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Lab
{
    /// <summary>
    /// The team at their desks along the bottom of the Lab, the founder first: one row while everybody fits with a good size,
    /// else two. Free places stand at the end with a plus. Desks move and change in place; none is made again while its person
    /// is here.
    /// </summary>
    public sealed class TeamRow : VisualElement
    {
        private const float Edge = 6;           // free at both sides
        private const float Smallest = 44;      // a finger's width

        private readonly Dictionary<int, Desk> _desks = new Dictionary<int, Desk>();
        private readonly List<Desk> _free = new List<Desk>();
        private readonly Action<int> _open;
        private readonly Action _door;
        private readonly VisualElement _more;
        private readonly Label _moreText;
        private readonly List<int> _team = new List<int>();
        private int _places;                    // free places of the building
        private float _w, _h, _room;
        private string _shape;

        /// <summary>Top of the heads, from the top of this view.</summary>
        public float Top { get; private set; }

        /// <param name="open">a person was tapped (their id)</param>
        /// <param name="door">a free place was tapped</param>
        /// <param name="all">"+3" was tapped</param>
        public TeamRow(Action<int> open, Action door, Action all)
        {
            name = "team-row";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            _open = open; _door = door;
            _more = new VisualElement { name = "desk-more" };
            _more.style.position = Position.Absolute;
            _more.style.alignItems = Align.Center; _more.style.justifyContent = Justify.Center;
            _more.style.backgroundColor = Theme.Well;
            Kit.Radius(_more, 14);
            _more.Add(_moreText = Kit.Display("", Theme.Fs, Theme.Text, true));
            _moreText.pickingMode = PickingMode.Ignore;
            Kit.Click(_more, all);
        }

        public Desk Of(int personId) { Desk d; return _desks.TryGetValue(personId, out d) && d.panel != null ? d : null; }

        public void Sync(Game g)
        {
            var team = g.Team();
            _team.Clear();
            foreach (var p in team)
            {
                _team.Add(p.Id);
                Desk d;
                if (!_desks.TryGetValue(p.Id, out d)) { int id = p.Id; _desks[id] = d = new Desk(id, () => _open(id)); }
                d.Sync(g, p);
            }
            // whoever left takes the desk along
            List<int> gone = null;
            foreach (int id in _desks.Keys) if (!_team.Contains(id)) (gone = gone ?? new List<int>()).Add(id);
            if (gone != null) foreach (int id in gone) { _desks[id].RemoveFromHierarchy(); _desks.Remove(id); }
            _places = Math.Max(0, g.TeamCap - g.TeamSize);
            Arrange();
        }

        /// <summary>Another company: nobody of the last one stays.</summary>
        public void Forget() { _desks.Clear(); _team.Clear(); _shape = null; Clear(); }

        /// <summary>The size of the room view, and how tall the uncropped room picture is in it.</summary>
        public void Fit(float width, float height, float room)
        {
            _w = width; _h = height; _room = room;
            Arrange();
        }

        private void Arrange()
        {
            int people = _team.Count;
            if (people == 0 || _w < Smallest * 2 || _h < 10) return;
            float across = _w - 2 * Edge;
            float good = _room * 0.19f, large = _room * 0.232f, small = Mathf.Max(Smallest, _room * 0.165f);
            int free = Mathf.Min(_places, 2);
            while (free > 1 && across / (people + free) < Mathf.Min(good, 60)) free--;
            int perRow = Mathf.FloorToInt(across / Smallest), shown = people, rest = 0;
            bool two = across / (people + free) < Mathf.Min(good, 52);
            if (two)
            {
                free = Mathf.Min(free, 1);
                if (people + free > 2 * perRow) free = 0;
                if (people > 2 * perRow) { shown = 2 * perRow - 1; rest = people - shown; }
            }
            int items = shown + free + (rest > 0 ? 1 : 0);
            int front = two ? (items + 1) / 2 : items;
            float w = Mathf.Max(Smallest, Mathf.Min(two ? small : large, across / front));
            float tall = w * Desk.Tall, lift = two ? tall * 0.93f : 0, floor = _h - 4;
            Top = floor - tall - lift;

            string shape = string.Join(",", _team.ConvertAll(i => i.ToString()).ToArray()) + "|" + shown + "|" + free + "|" + front;
            if (shape != _shape)
            {
                _shape = shape;
                while (_free.Count < free) _free.Add(new Desk(-1, _door));
                // the back row first, so that the front one is drawn over it. Nothing that stays is taken off the panel
                var wanted = new List<VisualElement>();
                for (int i = front; i < items; i++) wanted.Add(Item(i, shown, free));
                for (int i = 0; i < front; i++) wanted.Add(Item(i, shown, free));
                for (int i = childCount - 1; i >= 0; i--) if (!wanted.Contains(this[i])) RemoveAt(i);
                for (int i = 0; i < wanted.Count; i++) if (wanted[i].parent != this) Insert(Mathf.Min(i, childCount), wanted[i]);
            }
            for (int i = 0; i < items; i++)
            {
                bool back = i >= front;
                int n = back ? items - front : front, at = back ? i - front : i;
                float x = (_w - n * w) / 2 + at * w, bottom = back ? floor - lift : floor;
                var e = Item(i, shown, free);
                var d = e as Desk;
                if (d != null) { d.Place(x, bottom, w); continue; }
                _moreText.text = "+" + rest;
                float s = Mathf.Max(Smallest, w * 0.8f);
                e.style.width = e.style.height = s; e.style.left = x + (w - s) / 2; e.style.top = bottom - s - 2;
            }
        }

        private VisualElement Item(int i, int shown, int free)
        {
            if (i < shown) return _desks[_team[i]];
            return i < shown + free ? (VisualElement)_free[i - shown] : _more;
        }

        public void Beat(int beat, bool cheer) { foreach (int id in _team) _desks[id].Beat(beat, cheer); }
    }
}
