using System;
using DeviceForge.Client.Screens;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Lab
{
    /// <summary>
    /// One place of the team row (docs/DEPTH.md 7.1): the portrait behind a desk in the colour of the best skill, the name with
    /// the energy bar under it, and over the head what the person does when it is not having ideas. The element lives as long as
    /// the person works here, so a week that passes under a finger never takes the tap away.
    /// </summary>
    public sealed class Desk : VisualElement
    {
        /// <summary>Height of a desk with its person, for a width of 1.</summary>
        public const float Tall = 1 + 0.42f * DeskTall;
        private const float DeskTall = 0.75f;   // the desk picture is 4:3

        public readonly int PersonId;           // -1: a free place
        private readonly Picture _face, _desk;
        private readonly VisualElement _plate, _track, _fill, _badge;
        private readonly Label _name, _weeks;
        private readonly Picture _badgePic, _plus;
        private string _key;                    // the portrait without a mood
        private bool _away, _tired, _busy, _calls;
        private float _w;
        private int _beat;
        private bool _cheer;

        /// <summary>Where drops rise from.</summary>
        public VisualElement Head { get { return _face != null && !_away ? (VisualElement)_face : this; } }

        public Desk(int personId, Action onClick)
        {
            PersonId = personId;
            name = personId < 0 ? "desk-empty" : "desk-" + personId;
            style.position = Position.Absolute;
            if (personId >= 0) Add(_face = Absolute(new Picture(null)));
            Add(_desk = Absolute(new Picture("scenes/desk_empty")));
            if (personId < 0)
            {
                _plus = Absolute(new Picture("icons/nav_company"));
                Add(_plus);
                var plus = new VisualElement { name = "plus", pickingMode = PickingMode.Ignore };
                plus.style.position = Position.Absolute;
                plus.style.alignItems = Align.Center; plus.style.justifyContent = Justify.Center;
                plus.style.width = plus.style.height = 24;
                plus.style.backgroundColor = Theme.Amber;
                Kit.Radius(plus, 12);
                plus.Add(new Icon(IconKind.Plus, 16, Theme.OnAmber));
                Add(plus);
            }
            else
            {
                _plate = new VisualElement { pickingMode = PickingMode.Ignore };
                _plate.style.position = Position.Absolute;
                _plate.style.bottom = 2;
                _plate.style.left = Length.Percent(8); _plate.style.right = Length.Percent(8);
                _plate.style.paddingLeft = _plate.style.paddingRight = 4; _plate.style.paddingBottom = 4;
                _plate.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.9f);
                Kit.Radius(_plate, 6);
                _name = Kit.Display("", Theme.FsTiny, Theme.Text, true);
                _name.pickingMode = PickingMode.Ignore;
                _name.style.whiteSpace = WhiteSpace.NoWrap; _name.style.overflow = Overflow.Hidden;
                _name.style.unityTextAlign = TextAnchor.MiddleCenter;
                _name.style.marginTop = _name.style.marginBottom = 0; _name.style.paddingTop = _name.style.paddingBottom = 0;
                _plate.Add(_name);
                _track = new VisualElement { name = "energy", pickingMode = PickingMode.Ignore };
                _track.style.height = 5;
                _track.style.backgroundColor = Theme.Hex(0x4A4590);
                _track.style.overflow = Overflow.Hidden;
                Kit.Radius(_track, 2.5f);
                _fill = new VisualElement { pickingMode = PickingMode.Ignore };
                _fill.style.height = 5;
                _track.Add(_fill);
                _plate.Add(_track);
                Add(_plate);

                _badge = new VisualElement { name = "job", pickingMode = PickingMode.Ignore };
                _badge.style.position = Position.Absolute;
                _badge.style.right = 0; _badge.style.top = -4;
                _badge.style.flexDirection = FlexDirection.Row; _badge.style.alignItems = Align.Center;
                _badge.style.paddingLeft = _badge.style.paddingRight = 3; _badge.style.height = 26;
                Kit.Radius(_badge, 13);
                _badgePic = Kit.Pic(null, 22);
                _badge.Add(_badgePic);
                _weeks = Kit.Display("", Theme.FsTiny, Theme.Text, true);
                _weeks.pickingMode = PickingMode.Ignore;
                _weeks.style.whiteSpace = WhiteSpace.NoWrap; _weeks.style.marginLeft = 2; _weeks.style.marginRight = 3;
                _badge.Add(_weeks);
                Add(_badge);
            }
            Kit.Click(this, onClick);
        }

        private static Picture Absolute(Picture p) { p.style.position = Position.Absolute; return p; }

        /// <summary>Puts the desk's bottom left corner at (x, bottom of the row) with this width.</summary>
        public void Place(float x, float bottom, float w)
        {
            style.left = x; style.top = bottom - w * Tall;
            if (Mathf.Abs(w - _w) < 0.1f) return;
            _w = w;
            style.width = w; style.height = w * Tall;
            _face?.SetSize(w);
            _desk.style.width = w; _desk.style.height = w * DeskTall;
            _desk.style.left = 0; _desk.style.bottom = 0;
            if (_plus == null) return;
            float s = w * 0.42f;
            _plus.SetSize(s);
            _plus.style.left = (w - s) / 2; _plus.style.bottom = w * DeskTall * 0.7f;
            _plus.style.opacity = 0.55f;
            var plus = this.Q("plus");
            plus.style.left = (w - 24) / 2; plus.style.bottom = w * DeskTall * 0.18f;
        }

        /// <summary>The founder's walking figure is seen from behind; at a desk there is a front view.</summary>
        public static string FaceOf(Person p) { return p == null || p.Face == "people/founder" || string.IsNullOrEmpty(p.Face) ? "people/founder_desk" : p.Face; }

        private static string Mood(string face, string mood)
        {
            string k = face + "_" + mood;
            return Art.Has(k) ? k : face;
        }

        public void Sync(Game g, Person p)
        {
            _key = FaceOf(p);
            _desk.Key = "scenes/desk_" + Game.BestSkill(p).ToString().ToLowerInvariant();
            _name.text = p.Id == 0 ? "You" : Game.FirstName(p);
            _fill.style.width = Length.Percent(Mathf.Clamp((float)p.Energy, 3, 100));
            _fill.style.backgroundColor = p.Energy < Defs.TiredAt ? Theme.Red : p.Energy < Defs.FullAbove ? Theme.Warn : Theme.Lime;
            var job = (Job)p.Job;
            _away = job == Job.Course;
            _tired = job == Job.Rest || p.Energy <= Defs.TiredAt;
            _busy = job != Job.Rest && !_away;
            _face.style.display = _away ? DisplayStyle.None : DisplayStyle.Flex;

            string pic = null, weeks = "";
            _calls = false;
            var asks = g.RestQuestion;
            if (g.TalentChoices(p.Id).Length > 0) { pic = "icons/star"; _calls = true; }
            else if (asks != null && asks.Id == p.Id) { pic = "icons/job_rest"; weeks = "?"; _calls = true; }
            else switch (job)
            {
                case Job.Course: pic = "icons/job_course"; weeks = g.HeldWeeks(p).ToString(); break;
                case Job.Rest: pic = "icons/job_rest"; weeks = Math.Max(1, p.Until - g.S.Week).ToString(); break;
                case Job.Phone: pic = "icons/job_phone"; weeks = g.HeldWeeks(p).ToString(); break;
                case Job.Breakthrough:
                    pic = "icons/job_big";
                    foreach (var pr in g.S.Tech.Projects)
                    {
                        if (pr.Id != p.Target) continue;
                        var gen = Lines.Gen((LineId)pr.Line, pr.Gen);
                        if (gen != null) pic = gen.Picture;
                        weeks = g.WeeksLeft(pr).ToString();
                    }
                    break;
            }
            _badge.style.display = pic == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (pic != null) _badgePic.Key = pic;
            _badge.style.backgroundColor = _calls ? Theme.Amber : Theme.Well;
            _weeks.text = weeks;
            _weeks.style.display = weeks.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _weeks.style.color = _calls ? Theme.OnAmber : Theme.Text;
            Beat(_beat, _cheer);
        }

        /// <summary>What the face does now: works with a look up now and then, yawns, or laughs.</summary>
        public void Beat(int beat, bool cheer)
        {
            _beat = beat; _cheer = cheer;
            if (_face == null || _key == null) return;
            bool still = Tween.ReduceMotion;
            bool happy = cheer && !_away;
            int own = (beat + PersonId * 3) % 13;   // everybody at a pace of their own
            _face.Key = happy ? Mood(_key, "happy") : _tired ? Mood(_key, "tired") : _busy && own < 9 ? Mood(_key, "work") : _key;
            float hop = still ? 0 : happy ? (own % 2 == 0 ? -_w * 0.06f : 0) : _tired ? 0 : _busy && own < 9 && own % 2 == 1 ? _w * 0.012f : 0;
            _face.style.translate = new Translate(0, hop);
            float call = _calls && !still && beat % 4 == 0 ? 1.18f : 1;
            _badge.style.scale = new Scale(new Vector3(call, call, 1));
        }
    }
}
