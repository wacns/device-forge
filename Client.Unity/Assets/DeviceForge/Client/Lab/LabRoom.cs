using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Lab
{
    /// <summary>A tappable place of the room.</summary>
    public enum RoomSpot { Board, Shelf, Bench, Phone, Door }

    /// <summary>
    /// The Lab as a picture (docs/VISUAL.md 3.1, docs/DEPTH.md 7.1): the room of the current building with the player's own
    /// phones on its shelf, five places to tap: whiteboard (research), shelf (products), bench, telephone (deals) and door
    /// (hiring, moving house), and in front of it the real team at their desks. A place that needs the player shows a big bubble
    /// with a picture; the others only a small tag. All positions are fractions of the uncropped picture, so they stay right
    /// however it is cropped.
    /// </summary>
    public sealed class LabRoom : VisualElement
    {
        private const float Aspect = 1280f / 576f;
        private const float Thumb = 0.25f;      // a phone's square picture, as a share of the room's height
        private const float ThumbFoot = 0.18f;  // the empty part of that picture under the phone

        private sealed class Place
        {
            public Rect Hit;        // the tap area
            public Vector2 Tag;     // where its tag or bubble sits
        }

        private sealed class Plan
        {
            public float X0, X1;                    // the part that must stay in view when the sides are cropped
            public Place[] Places;                  // in RoomSpot order
            public Vector2 ShelfL, ShelfR, Bench;   // where phones stand
            public Vector2 Pip, Box;                // feet
            public Rect Board;                      // the whiteboard, for the goal stickers
        }

        private static Rect R(float x0, float y0, float x1, float y1) { return Rect.MinMaxRect(x0, y0, x1, y1); }
        private static Vector2 V(float x, float y) { return new Vector2(x, y); }
        private static Place P(float x0, float y0, float x1, float y1, float tx, float ty) { return new Place { Hit = R(x0, y0, x1, y1), Tag = V(tx, ty) }; }

        // the rooms with a free floor for the team (scenes/room_*_team)
        private static readonly Plan[] Plans =
        {
            // garage
            new Plan { X0 = 0.18f, X1 = 0.78f, ShelfL = V(0.31f, 0.215f), ShelfR = V(0.475f, 0.215f), Bench = V(0.44f, 0.505f), Pip = V(0.59f, 0.75f), Box = V(0.71f, 0.70f), Board = R(0.205f, 0.235f, 0.30f, 0.39f),
                Places = new[] { P(0.19f, 0.20f, 0.31f, 0.43f, 0.25f, 0.36f), P(0.31f, 0.02f, 0.50f, 0.40f, 0.395f, 0.30f), P(0.27f, 0.44f, 0.495f, 0.72f, 0.36f, 0.56f), P(0.50f, 0.40f, 0.58f, 0.72f, 0.538f, 0.55f), P(0.585f, 0.20f, 0.745f, 0.66f, 0.665f, 0.42f) } },
            // workshop
            new Plan { X0 = 0.16f, X1 = 0.84f, ShelfL = V(0.26f, 0.205f), ShelfR = V(0.445f, 0.205f), Bench = V(0.30f, 0.52f), Pip = V(0.57f, 0.75f), Box = V(0.80f, 0.70f), Board = R(0.18f, 0.215f, 0.27f, 0.365f),
                Places = new[] { P(0.165f, 0.19f, 0.265f, 0.42f, 0.22f, 0.34f), P(0.265f, 0.02f, 0.45f, 0.40f, 0.355f, 0.30f), P(0.235f, 0.44f, 0.44f, 0.72f, 0.31f, 0.57f), P(0.62f, 0.42f, 0.70f, 0.72f, 0.665f, 0.56f), P(0.70f, 0.24f, 0.815f, 0.66f, 0.757f, 0.42f) } },
            // studio
            new Plan { X0 = 0.16f, X1 = 0.80f, ShelfL = V(0.275f, 0.205f), ShelfR = V(0.44f, 0.205f), Bench = V(0.40f, 0.525f), Pip = V(0.61f, 0.75f), Box = V(0.80f, 0.71f), Board = R(0.185f, 0.21f, 0.28f, 0.37f),
                Places = new[] { P(0.17f, 0.19f, 0.285f, 0.42f, 0.232f, 0.33f), P(0.285f, 0.02f, 0.45f, 0.40f, 0.36f, 0.30f), P(0.24f, 0.44f, 0.455f, 0.72f, 0.30f, 0.58f), P(0.50f, 0.40f, 0.60f, 0.72f, 0.54f, 0.55f), P(0.65f, 0.25f, 0.765f, 0.66f, 0.708f, 0.42f) } },
            // tech
            new Plan { X0 = 0.17f, X1 = 0.82f, ShelfL = V(0.19f, 0.205f), ShelfR = V(0.35f, 0.205f), Bench = V(0.21f, 0.525f), Pip = V(0.57f, 0.75f), Box = V(0.83f, 0.71f), Board = R(0.24f, 0.265f, 0.31f, 0.39f),
                Places = new[] { P(0.225f, 0.235f, 0.33f, 0.45f, 0.275f, 0.38f), P(0.18f, 0.02f, 0.36f, 0.23f, 0.27f, 0.16f), P(0.16f, 0.46f, 0.35f, 0.72f, 0.24f, 0.60f), P(0.615f, 0.42f, 0.69f, 0.72f, 0.652f, 0.56f), P(0.695f, 0.24f, 0.81f, 0.66f, 0.75f, 0.42f) } },
            // campus
            new Plan { X0 = 0.14f, X1 = 0.82f, ShelfL = V(0.285f, 0.195f), ShelfR = V(0.47f, 0.195f), Bench = V(0.31f, 0.555f), Pip = V(0.655f, 0.75f), Box = V(0.835f, 0.72f), Board = R(0.165f, 0.265f, 0.24f, 0.39f),
                Places = new[] { P(0.15f, 0.235f, 0.265f, 0.45f, 0.20f, 0.38f), P(0.28f, 0.02f, 0.475f, 0.38f, 0.40f, 0.28f), P(0.145f, 0.48f, 0.345f, 0.74f, 0.22f, 0.62f), P(0.56f, 0.42f, 0.635f, 0.74f, 0.597f, 0.57f), P(0.695f, 0.24f, 0.81f, 0.68f, 0.752f, 0.44f) } },
        };

        /// <summary>The room picture with a free floor, or the one of 0.2.0 when it is missing.</summary>
        public static string RoomKey(int facility)
        {
            string team = ArtKeys.Room(facility) + "_team";
            return Art.Has(team) ? team : ArtKeys.Room(facility);
        }

        private static readonly string[] SpotNames = { "lab-board", "lab-shelf", "lab-bench", "lab-phone", "lab-door" };
        private static readonly string[] SpotPics = { "icons/nav_research", "icons/nav_products", "icons/nav_bench", "icons/nav_deals", "icons/nav_company" };
        private static readonly ScreenId[] SpotScreens = { ScreenId.Research, ScreenId.Products, ScreenId.Bench, ScreenId.Offers, ScreenId.Company };

        private readonly Shell _shell;
        private readonly Picture _room;
        private readonly VisualElement _things, _people, _spots;
        private readonly Spot[] _hot = new Spot[5];
        private readonly TeamRow _team;
        private Picture _pip;
        private int _facility = -1;
        private string _thingSig;
        private Game _game;
        private float _px, _py, _pw, _ph;           // the picture inside this view
        private bool _busy;
        private float _cheerUntil;

        private sealed class Spot
        {
            public VisualElement Area, Tag;
            public string Sig;
            public HomeStep Step;
        }

        public LabRoom(Shell shell)
        {
            _shell = shell;
            name = "lab-room";
            style.flexGrow = 1;
            style.overflow = Overflow.Hidden;
            _room = new Picture(null, -1, -1, PictureFit.Cover);
            _room.style.position = Position.Absolute;
            Add(_room);
            _things = Layer(); _people = Layer(); _spots = Layer();
            for (int i = 0; i < _hot.Length; i++) _hot[i] = MakeSpot(i);
            _team = new TeamRow(TapPerson, () => LabLinks.Door(_shell), () => LabLinks.Team(_shell));
            Add(_team);
            RegisterCallback<GeometryChangedEvent>(e => { if (e.oldRect.size != e.newRect.size) Arrange(); });
            schedule.Execute(Beat).Every(420);
        }

        private VisualElement Layer()
        {
            var l = new VisualElement { pickingMode = PickingMode.Ignore };
            l.style.position = Position.Absolute;
            l.style.left = l.style.right = l.style.top = l.style.bottom = 0;
            Add(l);
            return l;
        }

        private Plan Now { get { return Plans[Mathf.Clamp(_facility - 1, 0, Plans.Length - 1)]; } }

        /// <summary>The head of somebody at a desk, or null: their points rise from it.</summary>
        public VisualElement HeadOf(int personId) { var d = _team.Of(personId); return d != null ? d.Head : null; }

        /// <summary>The whiteboard.</summary>
        public VisualElement Board { get { return _hot[(int)RoomSpot.Board].Tag; } }

        /// <summary>The shelf (coins fly from it).</summary>
        public VisualElement Shelf { get { return _hot[(int)RoomSpot.Shelf].Tag; } }

        private void TapPerson(int id)
        {
            var d = _team.Of(id);
            if (d != null) Tween.Pulse(d, 0.06f, 0.2f);
            if (!Lesson.Active) LabLinks.Person(_shell, id);   // their card comes after the lesson
        }

        // ---------------------------------------------------------------- the places

        private Spot MakeSpot(int i)
        {
            var s = new Spot { Area = new VisualElement { name = SpotNames[i] } };
            s.Area.style.position = Position.Absolute;
            s.Tag = new VisualElement { pickingMode = PickingMode.Ignore };
            s.Tag.style.position = Position.Absolute;
            s.Tag.style.alignItems = Align.Center;
            s.Area.Add(s.Tag);
            var spot = s;
            int idx = i;
            Kit.Click(s.Area, () =>
            {
                Tween.Pulse(spot.Tag, 0.15f, 0.2f);
                var step = spot.Step;
                if (step != null && step.Action != null) step.Action(_shell);
                else if (step == null && idx == (int)RoomSpot.Door) LabLinks.Door(_shell);
                else _shell.Show(step != null && step.Screen != ScreenId.Home ? step.Screen : SpotScreens[idx]);
            });
            Kit.Tip(s.Area, () => spot.Step != null ? spot.Step.Text + (string.IsNullOrEmpty(spot.Step.Tip) ? "" : "\n" + spot.Step.Tip) : SpotTip((RoomSpot)idx));
            _spots.Add(s.Area);
            return s;
        }

        /// <summary>Where a step belongs in the room, or null (money trouble has no place).</summary>
        public static RoomSpot? SpotOf(HomeStep s)
        {
            switch (s.Screen)
            {
                case ScreenId.Research: return RoomSpot.Board;
                case ScreenId.Products: return RoomSpot.Shelf;
                case ScreenId.Bench: return RoomSpot.Bench;
                case ScreenId.Offers: return RoomSpot.Phone;
                case ScreenId.Company: return RoomSpot.Door;
                default: return null;
            }
        }

        private void FillSpot(int i, HomeStep step)
        {
            var s = _hot[i];
            s.Step = step;
            string sig = (step != null ? step.Id + "|" + step.Picture + "|" + step.Short : "") + "|" + Layout.Generation;
            if (sig == s.Sig) return;
            bool grew = step != null && s.Sig != null;
            s.Sig = sig;
            var t = s.Tag;
            t.Clear();
            bool big = step != null;
            float d = big ? (Layout.Compact ? 58 : 76) : (Layout.Compact ? 40 : 48);
            var disc = new VisualElement { pickingMode = PickingMode.Ignore };
            disc.style.width = disc.style.height = d;
            disc.style.alignItems = Align.Center; disc.style.justifyContent = Justify.Center;
            disc.style.overflow = Overflow.Hidden;
            Kit.Radius(disc, d / 2);
            disc.style.backgroundColor = big ? Theme.Text : new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.82f);
            Kit.Border(disc, big ? Theme.Amber : Theme.W.Line, big ? 4 : 2);
            float ps = Mathf.Round(d * (big ? 0.76f : 0.68f));
            var pic = Kit.Pic(big ? step.Picture : SpotPics[i], ps);
            disc.Add(pic);
            t.Add(disc);
            if (big)
            {
                if (step.Urgent)
                {
                    var warn = Kit.Pic("icons/state_warn", 24);
                    warn.style.position = Position.Absolute;
                    warn.style.right = 0; warn.style.top = -4;
                    t.Add(warn);
                }
                if (!string.IsNullOrEmpty(step.Short))
                {
                    var l = Kit.Display(step.Short, Theme.FsTiny, Theme.OnAmber, true);
                    l.pickingMode = PickingMode.Ignore;
                    l.style.whiteSpace = WhiteSpace.NoWrap;
                    l.style.backgroundColor = Theme.Amber;
                    l.style.paddingLeft = l.style.paddingRight = 7; l.style.paddingTop = l.style.paddingBottom = 1;
                    l.style.marginTop = -8;
                    Kit.Radius(l, 9);
                    t.Add(l);
                }
                if (grew) Tween.PopIn(t, 0.3f);
                Kit.Bob(disc);
            }
            t.RegisterCallback<GeometryChangedEvent>(CentreTag);
        }

        /// <summary>A tag knows its size only after layout: keep its centre on its point and all of it inside the view.</summary>
        private void CentreTag(GeometryChangedEvent e)
        {
            // moving a tag can change its size by a pixel (rounding), and that must not move it again: an endless layout loop
            if ((e.newRect.size - e.oldRect.size).sqrMagnitude < 4) return;
            ArrangeSpots();
        }

        /// <summary>What needs the player, most urgent first: at most three bubbles, one per place.</summary>
        public void SetSteps(List<HomeStep> steps)
        {
            var at = new HomeStep[_hot.Length];
            int n = 0;
            foreach (var s in steps)
            {
                if (n >= 3 || s.Priority < 30) break;
                var spot = SpotOf(s);
                if (!spot.HasValue || at[(int)spot.Value] != null) continue;
                at[(int)spot.Value] = s;
                n++;
            }
            for (int i = 0; i < _hot.Length; i++) FillSpot(i, at[i]);
            ArrangeSpots();
        }

        // ---------------------------------------------------------------- reading the game

        public void Sync(Game g)
        {
            if (g == null) return;
            bool other = !ReferenceEquals(g, _game);
            if (other) { _game = g; _team.Forget(); }
            int f = Mathf.Clamp(g.S.Facility, 1, Plans.Length);
            if (f != _facility)
            {
                bool moved = !other && _facility > 0 && f > _facility;
                _facility = f;
                _thingSig = null;
                string key = RoomKey(f);
                Art.Release("scenes/room_", key);
                _room.Key = key;
                if (moved) schedule.Execute(Welcome).StartingIn(350);
            }
            _busy = g.S.Tech.Projects.Count > 0;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stage == (int)ProductStage.Prototyping) _busy = true;
            SyncThings(g);
            _team.Sync(g);
            if (_pip == null)
            {
                _pip = Kit.Pic("people/pip_happy", 10);
                _pip.style.position = Position.Absolute;
                _people.Add(_pip);
            }
            _pip.style.display = Lesson.Active ? DisplayStyle.None : DisplayStyle.Flex;   // in the lesson he stands in the corner and talks
            _pip.Key = g.S.Cash < 0 ? "people/pip_worried" : _busy ? "people/pip_work" : "people/pip_happy";
            Arrange();
        }

        /// <summary>The first look at a new building: what it is, and the desks it adds.</summary>
        private void Welcome()
        {
            if (panel == null || _game == null) return;
            var now = Defs.Facilities[_facility - 1];
            Reward.Pop(this, ArtKeys.Facility(_facility), now.Name + "! " + now.People + " desks", Theme.Lime, 72, true);
            Reward.Confetti();
            Sfx.Fanfare();
            Cheer();
        }

        /// <summary>Somebody got better at something: said over their head.</summary>
        public void LevelUp(Person p, string text)
        {
            var d = p != null ? _team.Of(p.Id) : null;
            if (d == null) return;
            Reward.Pop(d.Head, "icons/skill_" + SkillIn(p, text), text, Theme.Lime, 34);
            Tween.Pulse(d, 0.1f, 0.4f);
            Sfx.Stamp();
        }

        /// <summary>The skill Core names in "Nell: Circuit 5".</summary>
        private static string SkillIn(Person p, string text)
        {
            foreach (var n in Defs.SkillNames) if (text != null && text.IndexOf(n, StringComparison.Ordinal) >= 0) return n.ToLowerInvariant();
            return Game.BestSkill(p).ToString().ToLowerInvariant();
        }

        /// <summary>The people jump for joy for a moment.</summary>
        public void Cheer(float seconds = 3) { _cheerUntil = Time.unscaledTime + seconds; Beat(); }

        private readonly List<VisualElement> _shelf = new List<VisualElement>();
        private readonly List<Picture> _stickers = new List<Picture>();
        private readonly List<VisualElement> _protos = new List<VisualElement>();   // phones being built
        private Picture _box;
        private VisualElement _photo;

        private void SyncThings(Game g)
        {
            var shipped = new List<Product>();
            var building = new List<Product>();
            long stock = 0;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0) continue;
                if (p.LaunchWeek >= 0) shipped.Add(p);
                if (p.Stage == (int)ProductStage.Prototyping) building.Add(p);
                if (p.Stage != (int)ProductStage.Discontinued) stock += Math.Max(0, p.Stock);
            }
            shipped.Sort((a, b) => a.LaunchWeek.CompareTo(b.LaunchWeek));
            if (shipped.Count > 4) shipped.RemoveRange(0, shipped.Count - 4);
            int box = stock <= 0 ? -1 : stock < 4000 ? 0 : stock < 20000 ? 1 : 2;
            var stick = Goals.Stickers();
            if (stick.Count > 6) stick.RemoveRange(0, stick.Count - 6);
            int cups = Mathf.Min(2, g.S.Trophies.Count);
            string sig = _facility + "|" + box + "|" + cups + "|" + string.Join(",", building.ConvertAll(p => p.Id.ToString()).ToArray()) + "|" + string.Join(",", stick.ToArray()) + "|" + (int)_ph + "|" + g.S.CompanyName + "|" + g.S.CompanyColor + "|";   // the phones carry the name and colour
            foreach (var p in shipped) sig += p.Id + (g.OnSale(p) ? "+" : "-");
            if (sig == _thingSig || _ph < 10) return;
            _thingSig = sig;
            _things.Clear(); _shelf.Clear(); _stickers.Clear();
            _protos.Clear(); _box = null; _photo = null;

            foreach (var key in stick)
            {
                var s = Kit.Pic(key, Mathf.Round(_ph * 0.075f));
                s.style.position = Position.Absolute;
                _things.Add(s); _stickers.Add(s);
            }
            float h = Mathf.Round(_ph * Thumb);
            foreach (var p in shipped)
            {
                var e = ProductThumb.Make(p.Design, h, h);
                e.style.position = Position.Absolute;
                e.style.opacity = g.OnSale(p) ? 1f : 0.7f;
                _things.Add(e); _shelf.Add(e);
            }
            // the test photo of the newest phone with a camera hangs under the shelf, at its left end
            for (int i = shipped.Count - 1; i >= 0 && _photo == null; i--)
                if (TestPhoto.Has(shipped[i]))
                {
                    _photo = TestPhoto.Of(g, shipped[i], Mathf.Round(_ph * 0.125f));
                    _photo.style.position = Position.Absolute;
                    _photo.style.rotate = new Rotate(new Angle(-3));
                    _things.Add(_photo);
                }
            for (int i = 0; i < cups; i++)
            {
                var c = Kit.Pic(i == 0 ? "icons/trophy_device" : "icons/trophy_value", Mathf.Round(h * 0.6f));
                c.style.position = Position.Absolute;
                _things.Add(c); _shelf.Add(c);
            }
            float bh = Mathf.Round(_ph * 0.2f);
            for (int i = 0; i < building.Count && i < 3; i++)
            {
                var e = ProductThumb.Make(building[i].Design, bh, bh);
                e.style.position = Position.Absolute;
                _things.Add(e); _protos.Add(e);
            }
            if (box >= 0)
            {
                _box = Kit.Pic(ArtKeys.Batch(box), Mathf.Round(_ph * (0.17f + 0.03f * box)));
                _box.style.position = Position.Absolute;
                _things.Add(_box);
            }
        }

        private int _beat;

        private void Beat()
        {
            if (panel == null) return;
            if (!Tween.ReduceMotion) _beat++;
            _team.Beat(_beat, Time.unscaledTime < _cheerUntil);
        }

        // ---------------------------------------------------------------- where everything goes

        private void Arrange()
        {
            var r = contentRect;
            if (_facility < 1 || float.IsNaN(r.width) || r.width < 2 || r.height < 2) return;
            var plan = Now;
            float ph = Mathf.Max(r.height, r.width / Aspect);
            bool resized = Mathf.Abs(ph - _ph) > 1;
            _ph = ph; _pw = ph * Aspect;
            _team.Fit(r.width, r.height, ph);
            _px = Mathf.Clamp(r.width / 2 - (plan.X0 + plan.X1) / 2 * _pw, r.width - _pw, 0);
            _py = (r.height - ph) * 0.75f;   // a crop takes more of the ceiling than of the floor
            _room.style.left = _px; _room.style.top = _py; _room.style.width = _pw; _room.style.height = _ph;
            if (resized) { _thingSig = null; if (Session.G != null) SyncThings(Session.G); }

            // phones along the shelf, the newest at its right end
            float w = _ph * Thumb * 0.46f, left = _px + plan.ShelfL.x * _pw, right = _px + plan.ShelfR.x * _pw;
            float gap = _shelf.Count > 1 ? Mathf.Min(w * 1.12f, (right - left - w) / (_shelf.Count - 1)) : 0;
            for (int i = 0; i < _shelf.Count; i++) Stand(_shelf[i], left + w / 2 + gap * i, Y(plan.ShelfL.y), _shelf[i] is Picture ? 0.05f : ThumbFoot);
            for (int i = 0; i < _protos.Count; i++) Stand(_protos[i], X(plan.Bench.x) - i * _ph * 0.1f, Y(plan.Bench.y) + _ph * 0.03f, ThumbFoot);
            if (_photo != null) { _photo.style.left = left; _photo.style.top = Y(plan.ShelfL.y) + _ph * 0.035f; }
            if (_box != null) Stand(_box, X(plan.Box.x), Y(plan.Box.y), 0);
            for (int i = 0; i < _stickers.Count; i++)
            {
                var s = _stickers[i];
                float sw = s.style.width.value.value;
                s.style.left = X(plan.Board.x) + (i % 3) * Mathf.Min(sw + 2, plan.Board.width * _pw / 3);
                s.style.top = Y(plan.Board.y) + (i / 3) * (sw + 2);
            }
            if (_pip != null)
            {
                float s = _ph * 0.2f;
                _pip.SetSize(s);
                _pip.style.left = X(plan.Pip.x) - s / 2; _pip.style.top = Mathf.Min(Y(plan.Pip.y), _team.Top + 14) - s * 0.94f;
            }
            ArrangeSpots();
        }

        private float X(float fx) { return _px + fx * _pw; }
        private float Y(float fy) { return _py + fy * _ph; }

        /// <summary>Puts an element's bottom centre at (x, y); sink: the empty part under the thing, as a share of its height.</summary>
        private static void Stand(VisualElement e, float x, float y, float sink)
        {
            float w = e.style.width.value.value, h = e.style.height.value.value;
            e.style.left = x - w / 2; e.style.top = y - h * (1 - sink);
        }

        private static Vector2 TagSize(Spot s)
        {
            float w = s.Tag.layout.width, h = s.Tag.layout.height;
            return float.IsNaN(w) || w < 1 ? new Vector2(44, 44) : new Vector2(w, h);
        }

        /// <summary>Where a tag starts: around its point, but never over the heads of the team.</summary>
        private float TagTop(int i)
        {
            float h = TagSize(_hot[i]).y, low = _team.Top > 0 ? _team.Top : contentRect.height;
            return Mathf.Clamp(Y(Now.Places[i].Tag.y) - h / 2, 6, Mathf.Max(6, low - h));
        }

        /// <summary>
        /// Gives every place its tap area: the visible part of it over the heads, at least one full target, with its bubble inside.
        /// Two areas never share a point: the one with more to spare gives way, and when none has, the one without news is left
        /// out (the rail still leads there). The same for a place that is cropped to a sliver.
        /// </summary>
        private void ArrangeSpots()
        {
            var r = contentRect;
            if (_facility < 1 || _pw < 2 || float.IsNaN(r.width) || r.width < 2) return;
            float min = Theme.T.MinTarget, low = _team.Top > 0 ? _team.Top : r.height;
            int n = _hot.Length;
            var at = new Rect[n];
            var on = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var hit = Now.Places[i].Hit;
                bool news = _hot[i].Step != null;
                float x0 = Mathf.Max(0, X(hit.xMin)), x1 = Mathf.Min(r.width, X(hit.xMax)), y0 = Mathf.Max(0, Y(hit.yMin)), y1 = Mathf.Min(low, Y(hit.yMax));
                on[i] = news || x1 - x0 >= min * 0.6f;
                if (x1 - x0 < min) { if (x0 <= 0) x1 = x0 + min; else x0 = x1 - min; }
                if (news) y0 = Mathf.Min(y0, TagTop(i));   // a bubble is tapped where it is seen
                if (y1 - y0 < min) y0 = Mathf.Max(0, y1 - min);
                if (y1 - y0 < min) y1 = y0 + min;
                at[i] = Rect.MinMaxRect(x0, y0, x1, y1);
            }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    if (!on[i] || !on[j] || !at[i].Overlaps(at[j])) continue;
                    bool upright = Mathf.Min(at[i].yMax, at[j].yMax) - Mathf.Max(at[i].yMin, at[j].yMin) < Mathf.Min(at[i].xMax, at[j].xMax) - Mathf.Max(at[i].xMin, at[j].xMin);
                    if (Part(ref at[i], ref at[j], upright, min) || Part(ref at[i], ref at[j], !upright, min)) continue;
                    on[_hot[i].Step == null ? i : j] = false;
                }
            for (int i = 0; i < n; i++)
            {
                var s = _hot[i];
                s.Area.style.display = on[i] ? DisplayStyle.Flex : DisplayStyle.None;
                s.Area.style.left = at[i].x; s.Area.style.top = at[i].y; s.Area.style.width = at[i].width; s.Area.style.height = at[i].height;
                float w = TagSize(s).x;
                s.Tag.style.left = Mathf.Clamp(X(Now.Places[i].Tag.x) - w / 2, 8, Mathf.Max(8, r.width - w - 8)) - at[i].x;
                s.Tag.style.top = TagTop(i) - at[i].y;
            }
        }

        /// <summary>Moves the border between two areas along one axis until they only touch. False when one would get too small.</summary>
        private static bool Part(ref Rect a, ref Rect b, bool upright, float min)
        {
            bool first = upright ? a.center.y <= b.center.y : a.center.x <= b.center.x;
            Rect p = first ? a : b, q = first ? b : a;   // p before q
            float from = upright ? p.yMin : p.xMin, pEnd = upright ? p.yMax : p.xMax, qStart = upright ? q.yMin : q.xMin, to = upright ? q.yMax : q.xMax;
            float least = from + min, most = to - min;
            if (least > most) return false;
            float cut = Mathf.Clamp((pEnd - from) > (to - qStart) ? qStart : pEnd, least, most);
            if (upright) { p.yMax = Mathf.Min(p.yMax, cut); q.yMin = Mathf.Max(q.yMin, cut); } else { p.xMax = Mathf.Min(p.xMax, cut); q.xMin = Mathf.Max(q.xMin, cut); }
            if (first) { a = p; b = q; } else { a = q; b = p; }
            return true;
        }

        // ---------------------------------------------------------------- tips (long press, or hover with a mouse)

        private static string SpotTip(RoomSpot s)
        {
            var g = Session.G;
            if (g == null) return "";
            switch (s)
            {
                case RoomSpot.Bench:
                {
                    foreach (var p in g.S.Products)
                        if (p.Owner < 0 && p.Stage == (int)ProductStage.Prototyping) return "Bench. The " + p.Name + " is ready in " + HomeCards.Plural(Math.Max(0, p.ReadyWeek - g.S.Week), "week") + ".";
                    return "Bench: design a phone and build it.";
                }
                case RoomSpot.Board:
                {
                    return "Research: " + g.S.Tech.Projects.Count + " of " + HomeCards.Plural(g.ProjectCap, "breakthrough") + " in work, " + g.RpPerWeek().ToString("0.0") + " research points a week.";
                }
                case RoomSpot.Phone:
                {
                    int n = g.OpenOffers();
                    return "Deals: " + (n == 0 ? "nobody is calling." : HomeCards.Plural(n, "offer") + " waiting.");
                }
                case RoomSpot.Shelf:
                {
                    long units = 0; int shipped = 0;
                    foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0) { shipped++; units += p.Units; }
                    string t = shipped == 0 ? "Products: your phones will stand here." : "Products: " + HomeCards.Plural(shipped, "phone") + " made, " + Game.Units(units) + " sold in all.";
                    if (g.S.Trophies.Count > 0) t += " Trophies: " + string.Join("; ", g.S.Trophies.ToArray()) + ".";
                    return t;
                }
                default:
                {
                    var f = g.Facility;
                    int n = g.AtTheDoor().Count;
                    return "Door: " + (n == 0 ? "nobody is waiting." : HomeCards.Plural(n, "person", "people") + " waiting.") + " The " + f.Name + " has " + HomeCards.Plural(f.People, "desk") + " beside yours.";
                }
            }
        }
    }
}
