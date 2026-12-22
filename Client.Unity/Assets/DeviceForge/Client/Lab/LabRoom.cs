using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Lab
{
    /// <summary>A tappable place of the room.</summary>
    public enum RoomSpot { Board, Shelf, Bench, Phone, Crew }

    /// <summary>
    /// The Lab as a picture (docs/VISUAL.md §3.1): the room of the current facility with the player's own phones on its shelf,
    /// the people at work, and five places to tap: whiteboard (research), shelf (products), bench, telephone (deals) and the
    /// people (company). A place that needs the player shows a big bubble with a picture; the others only a small tag.
    /// All positions are fractions of the uncropped picture, so they stay right however it is cropped.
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
            public Vector2 Founder, Pip, Box;       // feet
            public Vector2[] Crew;                  // feet, back to front
            public Rect Board;                      // the whiteboard, for the goal stickers
        }

        private static Rect R(float x0, float y0, float x1, float y1) { return Rect.MinMaxRect(x0, y0, x1, y1); }
        private static Vector2 V(float x, float y) { return new Vector2(x, y); }
        private static Place P(float x0, float y0, float x1, float y1, float tx, float ty) { return new Place { Hit = R(x0, y0, x1, y1), Tag = V(tx, ty) }; }

        private static readonly Plan[] Plans =
        {
            // garage
            new Plan { X0 = 0.06f, X1 = 0.76f, ShelfL = V(0.238f, 0.21f), ShelfR = V(0.44f, 0.21f), Bench = V(0.40f, 0.60f), Founder = V(0.285f, 0.93f), Pip = V(0.115f, 0.97f), Box = V(0.535f, 0.99f),
                Board = R(0.075f, 0.24f, 0.222f, 0.47f), Crew = new[] { V(0.655f, 0.88f), V(0.715f, 0.94f), V(0.785f, 0.90f), V(0.845f, 0.96f) },
                Places = new[] { P(0.06f, 0.20f, 0.23f, 0.52f, 0.20f, 0.45f), P(0.235f, 0.02f, 0.475f, 0.44f, 0.405f, 0.33f), P(0.06f, 0.53f, 0.485f, 0.99f, 0.415f, 0.76f), P(0.49f, 0.44f, 0.605f, 0.99f, 0.548f, 0.74f), P(0.61f, 0.24f, 0.86f, 0.99f, 0.715f, 0.36f) } },
            // workshop
            new Plan { X0 = 0.08f, X1 = 0.79f, ShelfL = V(0.186f, 0.213f), ShelfR = V(0.40f, 0.213f), Bench = V(0.345f, 0.60f), Founder = V(0.235f, 0.94f), Pip = V(0.09f, 0.98f), Box = V(0.665f, 0.99f),
                Board = R(0.065f, 0.24f, 0.18f, 0.44f), Crew = new[] { V(0.475f, 0.90f), V(0.60f, 0.90f), V(0.535f, 0.95f), V(0.645f, 0.96f) },
                Places = new[] { P(0.05f, 0.20f, 0.185f, 0.50f, 0.155f, 0.44f), P(0.19f, 0.02f, 0.425f, 0.44f, 0.355f, 0.33f), P(0.03f, 0.51f, 0.425f, 0.99f, 0.36f, 0.78f), P(0.68f, 0.44f, 0.79f, 0.99f, 0.735f, 0.76f), P(0.43f, 0.31f, 0.675f, 0.99f, 0.55f, 0.40f) } },
            // studio
            new Plan { X0 = 0.06f, X1 = 0.77f, ShelfL = V(0.204f, 0.213f), ShelfR = V(0.40f, 0.213f), Bench = V(0.265f, 0.62f), Founder = V(0.36f, 0.94f), Pip = V(0.13f, 0.98f), Box = V(0.50f, 0.99f),
                Board = R(0.07f, 0.23f, 0.19f, 0.44f), Crew = new[] { V(0.655f, 0.92f), V(0.725f, 0.95f), V(0.79f, 0.91f), V(0.85f, 0.96f) },
                Places = new[] { P(0.05f, 0.18f, 0.195f, 0.48f, 0.165f, 0.43f), P(0.20f, 0.02f, 0.43f, 0.42f, 0.355f, 0.32f), P(0.08f, 0.49f, 0.435f, 0.99f, 0.285f, 0.78f), P(0.48f, 0.44f, 0.605f, 0.99f, 0.55f, 0.76f), P(0.61f, 0.31f, 0.88f, 0.99f, 0.77f, 0.42f) } },
            // tech
            new Plan { X0 = 0.03f, X1 = 0.77f, ShelfL = V(0.095f, 0.213f), ShelfR = V(0.275f, 0.213f), Bench = V(0.215f, 0.63f), Founder = V(0.10f, 0.95f), Pip = V(0.27f, 0.99f), Box = V(0.695f, 0.99f),
                Board = R(0.145f, 0.31f, 0.24f, 0.48f), Crew = new[] { V(0.35f, 0.96f), V(0.61f, 0.96f), V(0.44f, 0.99f), V(0.53f, 0.99f) },
                Places = new[] { P(0.12f, 0.275f, 0.275f, 0.52f, 0.215f, 0.46f), P(0.07f, 0.01f, 0.31f, 0.265f, 0.29f, 0.13f), P(0.02f, 0.53f, 0.285f, 0.99f, 0.19f, 0.80f), P(0.67f, 0.44f, 0.775f, 0.99f, 0.72f, 0.76f), P(0.29f, 0.31f, 0.665f, 0.99f, 0.48f, 0.42f) } },
            // campus
            new Plan { X0 = 0.02f, X1 = 0.72f, ShelfL = V(0.222f, 0.192f), ShelfR = V(0.43f, 0.192f), Bench = V(0.225f, 0.65f), Founder = V(0.10f, 0.97f), Pip = V(0.215f, 0.985f), Box = V(0.625f, 0.99f),
                Board = R(0.035f, 0.30f, 0.14f, 0.46f), Crew = new[] { V(0.39f, 0.97f), V(0.545f, 0.97f), V(0.335f, 0.93f), V(0.58f, 0.92f) },
                Places = new[] { P(0.01f, 0.25f, 0.155f, 0.50f, 0.12f, 0.45f), P(0.20f, 0.01f, 0.46f, 0.325f, 0.40f, 0.245f), P(0.01f, 0.51f, 0.265f, 0.99f, 0.16f, 0.80f), P(0.585f, 0.48f, 0.69f, 0.99f, 0.635f, 0.78f), P(0.27f, 0.33f, 0.58f, 0.99f, 0.455f, 0.44f) } },
        };

        private static readonly string[] SpotNames = { "lab-board", "lab-shelf", "lab-bench", "lab-phone", "lab-crew" };
        private static readonly string[] SpotPics = { "icons/nav_research", "icons/nav_products", "icons/nav_bench", "icons/nav_deals", "icons/nav_company" };
        private static readonly ScreenId[] SpotScreens = { ScreenId.Research, ScreenId.Products, ScreenId.Bench, ScreenId.Offers, ScreenId.Company };
        private static readonly string[] CrewNames = { "eng1", "eng2", "eng3", "eng4" };

        private readonly Shell _shell;
        private readonly Picture _room;
        private readonly VisualElement _things, _people, _spots;
        private readonly Spot[] _hot = new Spot[5];
        private readonly List<Worker> _workers = new List<Worker>();
        private Picture _pip;
        private int _facility = -1;
        private string _thingSig, _crewSig;
        private float _px, _py, _pw, _ph;           // the picture inside this view
        private bool _busy;
        private float _cheerUntil;

        private sealed class Spot
        {
            public VisualElement Area, Tag;
            public string Sig;
            public HomeStep Step;
        }

        private sealed class Worker
        {
            public VisualElement Root;
            public Picture Pic;
            public string Who;
            public Vector2 Feet;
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

        /// <summary>The element of the shelf (coins fly from it).</summary>
        public VisualElement Shelf { get { return _hot[(int)RoomSpot.Shelf].Tag; } }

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
                case ScreenId.Company: return RoomSpot.Crew;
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
            ArrangeSpot(i);
        }

        /// <summary>A tag knows its size only after layout: keep its centre on its point and all of it inside the view.</summary>
        private void CentreTag(GeometryChangedEvent e)
        {
            // moving a tag can change its size by a pixel (rounding), and that must not move it again: an endless layout loop
            if ((e.newRect.size - e.oldRect.size).sqrMagnitude < 4) return;
            for (int i = 0; i < _hot.Length; i++) if (_hot[i].Tag == e.target) ArrangeSpot(i);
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
        }

        // ---------------------------------------------------------------- reading the game

        public void Sync(Game g)
        {
            if (g == null) return;
            int f = Mathf.Clamp(g.S.Facility, 1, Plans.Length);
            if (f != _facility)
            {
                _facility = f;
                _thingSig = _crewSig = null;
                Art.Release("scenes/room_", ArtKeys.Room(f));
                _room.Key = ArtKeys.Room(f);
            }
            _busy = false;
            foreach (var b in g.S.Bays) if (b.Track >= 0) _busy = true;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stage == (int)ProductStage.Prototyping) _busy = true;
            SyncThings(g);
            SyncCrew(g);
            Arrange();
        }

        /// <summary>The people jump for joy for a moment.</summary>
        public void Cheer(float seconds = 3) { _cheerUntil = Time.unscaledTime + seconds; Beat(); }

        private readonly List<VisualElement> _shelf = new List<VisualElement>();
        private readonly List<Picture> _stickers = new List<Picture>();
        private VisualElement _proto;
        private Picture _box;

        private void SyncThings(Game g)
        {
            var shipped = new List<Product>();
            Product proto = null;
            long stock = 0;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0) continue;
                if (p.LaunchWeek >= 0) shipped.Add(p);
                if (p.Stage == (int)ProductStage.Prototyping) proto = p;
                if (p.Stage != (int)ProductStage.Discontinued) stock += Math.Max(0, p.Stock);
            }
            shipped.Sort((a, b) => a.LaunchWeek.CompareTo(b.LaunchWeek));
            if (shipped.Count > 4) shipped.RemoveRange(0, shipped.Count - 4);
            int box = stock <= 0 ? -1 : stock < 4000 ? 0 : stock < 20000 ? 1 : 2;
            var stick = Goals.Stickers();
            if (stick.Count > 6) stick.RemoveRange(0, stick.Count - 6);
            int cups = Mathf.Min(2, g.S.Trophies.Count);
            string sig = _facility + "|" + box + "|" + cups + "|" + (proto != null ? proto.Id : -1) + "|" + string.Join(",", stick.ToArray()) + "|" + (int)_ph + "|" + g.S.CompanyName + "|" + g.S.CompanyColor + "|";   // the phones carry the name and colour
            foreach (var p in shipped) sig += p.Id + (g.OnSale(p) ? "+" : "-");
            if (sig == _thingSig || _ph < 10) return;
            _thingSig = sig;
            _things.Clear(); _shelf.Clear(); _stickers.Clear();
            _proto = null; _box = null;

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
            for (int i = 0; i < cups; i++)
            {
                var c = Kit.Pic(i == 0 ? "icons/trophy_device" : "icons/trophy_value", Mathf.Round(h * 0.6f));
                c.style.position = Position.Absolute;
                _things.Add(c); _shelf.Add(c);
            }
            if (proto != null)
            {
                _proto = ProductThumb.Make(proto.Design, h, h);
                _proto.style.position = Position.Absolute;
                _things.Add(_proto);
            }
            if (box >= 0)
            {
                _box = Kit.Pic(ArtKeys.Batch(box), Mathf.Round(_ph * (0.17f + 0.03f * box)));
                _box.style.position = Position.Absolute;
                _things.Add(_box);
            }
        }

        private void SyncCrew(Game g)
        {
            int n = Mathf.Clamp(g.S.Engineers, 0, CrewNames.Length);
            bool pip = !Lesson.Active;
            string sig = _facility + "|" + n + "|" + pip;
            if (sig != _crewSig)
            {
                _crewSig = sig;
                _people.Clear(); _workers.Clear(); _pip = null;
                var plan = Now;
                for (int i = 0; i < n; i++) AddWorker(CrewNames[i], plan.Crew[i]);
                AddWorker("founder", plan.Founder);
                _workers.Sort((a, b) => a.Feet.y.CompareTo(b.Feet.y));   // nearer people in front
                foreach (var w in _workers) w.Root.BringToFront();
                if (pip)
                {
                    _pip = Kit.Pic("people/pip_happy", 10);
                    _pip.style.position = Position.Absolute;
                    _people.Add(_pip);
                }
            }
            if (_pip != null) _pip.Key = g.S.Cash < 0 ? "people/pip_worried" : !_busy ? "people/pip_sleep" : "people/pip_work";
        }

        private void AddWorker(string who, Vector2 feet)
        {
            var w = new Worker { Who = who, Feet = feet, Root = new VisualElement { pickingMode = PickingMode.Ignore } };
            w.Root.style.position = Position.Absolute;
            var shadow = new VisualElement { pickingMode = PickingMode.Ignore };
            shadow.style.position = Position.Absolute;
            shadow.style.left = Length.Percent(18); shadow.style.right = Length.Percent(12); shadow.style.bottom = Length.Percent(2); shadow.style.height = Length.Percent(7);
            shadow.style.backgroundColor = new Color(0.08f, 0.04f, 0.12f, 0.28f);
            shadow.style.borderTopLeftRadius = shadow.style.borderTopRightRadius = shadow.style.borderBottomLeftRadius = shadow.style.borderBottomRightRadius = Length.Percent(50);
            w.Root.Add(shadow);
            w.Pic = new Picture(Pose(w, 0));
            w.Pic.style.position = Position.Absolute;
            w.Pic.style.left = w.Pic.style.right = w.Pic.style.top = w.Pic.style.bottom = 0;
            w.Root.Add(w.Pic);
            _people.Add(w.Root);
            _workers.Add(w);
        }

        private string Pose(Worker w, int beat)
        {
            string pose = Time.unscaledTime < _cheerUntil ? "cheer" : !_busy ? "rest" : beat % 2 == 0 ? "work_a" : "work_b";
            return "lab/" + w.Who + "_" + pose;
        }

        private int _beat;

        private void Beat()
        {
            if (panel == null) return;
            bool still = Tween.ReduceMotion;
            if (!still) _beat++;
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                // each works at a pace of their own, with a pause now and then
                int b = still ? 0 : (_beat + i * 3) % 11 < 8 ? _beat + i : 0;
                w.Pic.Key = Pose(w, b);
                float hop = !still && Time.unscaledTime < _cheerUntil && (_beat + i) % 2 == 0 ? -_ph * 0.02f : 0;
                w.Pic.style.translate = new Translate(0, hop);
            }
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
            _px = Mathf.Clamp(r.width / 2 - (plan.X0 + plan.X1) / 2 * _pw, r.width - _pw, 0);
            _py = (r.height - ph) * 0.75f;   // a crop takes more of the ceiling than of the floor
            _room.style.left = _px; _room.style.top = _py; _room.style.width = _pw; _room.style.height = _ph;
            if (resized) { _thingSig = null; if (Session.G != null) SyncThings(Session.G); }

            // phones along the shelf, the newest at its right end
            float w = _ph * Thumb * 0.46f, left = _px + plan.ShelfL.x * _pw, right = _px + plan.ShelfR.x * _pw;
            float gap = _shelf.Count > 1 ? Mathf.Min(w * 1.12f, (right - left - w) / (_shelf.Count - 1)) : 0;
            for (int i = 0; i < _shelf.Count; i++) Stand(_shelf[i], left + w / 2 + gap * i, Y(plan.ShelfL.y), _shelf[i] is Picture ? 0.05f : ThumbFoot);
            if (_proto != null) Stand(_proto, X(plan.Bench.x), Y(plan.Bench.y) + _ph * 0.03f, ThumbFoot);
            if (_box != null) Stand(_box, X(plan.Box.x), Y(plan.Box.y), 0);
            for (int i = 0; i < _stickers.Count; i++)
            {
                var s = _stickers[i];
                float sw = s.style.width.value.value;
                s.style.left = X(plan.Board.x) + (i % 3) * Mathf.Min(sw + 2, plan.Board.width * _pw / 3);
                s.style.top = Y(plan.Board.y) + (i / 3) * (sw + 2);
            }
            float fh = _ph * 0.43f;
            foreach (var p in _workers)
            {
                p.Root.style.width = fh / 2; p.Root.style.height = fh;
                p.Root.style.left = X(p.Feet.x) - fh / 4; p.Root.style.top = Y(p.Feet.y) - fh * 0.96f;
            }
            if (_pip != null)
            {
                float s = _ph * 0.27f;
                _pip.SetSize(s);
                _pip.style.left = X(plan.Pip.x) - s / 2; _pip.style.top = Y(plan.Pip.y) - s * 0.94f;
            }
            for (int i = 0; i < _hot.Length; i++) ArrangeSpot(i);
        }

        private float X(float fx) { return _px + fx * _pw; }
        private float Y(float fy) { return _py + fy * _ph; }

        /// <summary>Puts an element's bottom centre at (x, y); sink: the empty part under the thing, as a share of its height.</summary>
        private static void Stand(VisualElement e, float x, float y, float sink)
        {
            float w = e.style.width.value.value, h = e.style.height.value.value;
            e.style.left = x - w / 2; e.style.top = y - h * (1 - sink);
        }

        /// <summary>The visible part of a place, at least one full target. True: cropped to a sliver, neither seen nor hit (the rail still leads there).</summary>
        private bool Span(int i, out float x0, out float x1, out float y0, out float y1)
        {
            var hit = Now.Places[i].Hit;
            var r = contentRect;
            x0 = Mathf.Max(0, X(hit.xMin)); x1 = Mathf.Min(r.width, X(hit.xMax)); y0 = Mathf.Max(0, Y(hit.yMin)); y1 = Mathf.Min(r.height, Y(hit.yMax));
            float min = Theme.T.MinTarget;
            bool gone = x1 - x0 < min * 0.6f && _hot[i].Step == null;
            if (x1 - x0 < min) { if (x0 <= 0) x1 = x0 + min; else x0 = x1 - min; }
            if (y1 - y0 < min) y1 = y0 + min;
            return gone;
        }

        private void ArrangeSpot(int i)
        {
            var r = contentRect;
            if (_facility < 1 || _pw < 2 || float.IsNaN(r.width)) return;
            var s = _hot[i];
            var pl = Now.Places[i];
            float x0, x1, y0, y1;
            float min = Theme.T.MinTarget;
            bool gone = Span(i, out x0, out x1, out y0, out y1);
            s.Area.style.display = gone ? DisplayStyle.None : DisplayStyle.Flex;
            // a neighbour at the cropped right edge was widened to a full target: give it that room
            for (int j = 0; j < _hot.Length; j++)
            {
                float a0, a1, b0, b1;
                if (j == i || Span(j, out a0, out a1, out b0, out b1) || b1 <= y0 || b0 >= y1) continue;
                if (a0 > x0 + min && a0 < x1 && a1 > x1) x1 = a0;
            }
            s.Area.style.left = x0; s.Area.style.top = y0; s.Area.style.width = x1 - x0; s.Area.style.height = y1 - y0;
            float w = s.Tag.layout.width, h = s.Tag.layout.height;
            if (float.IsNaN(w) || w < 1) { w = 44; h = 44; }
            float tx = Mathf.Clamp(X(pl.Tag.x) - w / 2, 8, Mathf.Max(8, r.width - w - 8)), ty = Mathf.Clamp(Y(pl.Tag.y) - h / 2, 6, Mathf.Max(6, r.height - h - 2));
            s.Tag.style.left = tx - x0; s.Tag.style.top = ty - y0;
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
                    int busy = 0;
                    foreach (var b in g.S.Bays) if (b.Track >= 0) busy++;
                    return "Research: " + busy + " of " + HomeCards.Plural(g.S.Bays.Count, "desk") + " busy, " + g.RpPerWeek().ToString("0.0") + " research points a week.";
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
                    return "Company: you and " + HomeCards.Plural(g.S.Engineers, "engineer") + " in the " + f.Name + ". It has room for " + f.StaffCap + " and costs " + Game.Money(f.WeeklyCost) + " a week.";
                }
            }
        }
    }
}
