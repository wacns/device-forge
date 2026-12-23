using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>Pip in a corner with one short line, on the side where he covers none of the lit things.</summary>
    internal sealed class PipActor : VisualElement
    {
        private readonly Picture _pic;
        private readonly VisualElement _bubble, _box;
        private readonly Label _text;
        private readonly Button _help;
        private string _key, _pose;
        private int _corner = -1;
        private float _hopAt = -10, _side = 1;
        private Action _onHelp;

        public PipActor()
        {
            name = "lesson-pip";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;

            _box = new VisualElement { pickingMode = PickingMode.Ignore };
            _box.style.position = Position.Absolute;
            _box.style.flexDirection = FlexDirection.Row;
            _box.style.alignItems = Align.FlexEnd;
            float h = Layout.Compact ? 96 : Layout.Regular ? 160 : 180;
            _pic = Kit.Pic("people/pip_wave", h);
            _box.Add(_pic);

            _bubble = new VisualElement { name = "lesson-bubble", pickingMode = PickingMode.Ignore };
            _bubble.style.backgroundColor = Theme.Hex(0xFFF8EC);
            _bubble.style.paddingLeft = _bubble.style.paddingRight = 14;
            _bubble.style.paddingTop = _bubble.style.paddingBottom = 9;
            _bubble.style.maxWidth = Layout.Compact ? 290 : 420;
            _bubble.style.marginBottom = h * 0.34f;
            _bubble.style.alignItems = Align.FlexStart;
            Kit.Radius(_bubble, 16);
            _text = Kit.Strong("", Theme.Fs, Theme.OnAmber);
            _text.style.fontSize = Layout.Compact ? 16 : Layout.Regular ? 22 : 24;
            _text.pickingMode = PickingMode.Ignore;
            _bubble.Add(_text);
            _help = Kit.Button("Do it for me", () => _onHelp?.Invoke(), Kit.BtnKind.Primary);
            _help.name = "lesson-help";
            _help.style.marginTop = 6;
            _help.style.display = DisplayStyle.None;
            _bubble.Add(_help);
            _box.Add(_bubble);
            Add(_box);
            Hide();
        }

        public bool Shown { get { return _box.style.display == DisplayStyle.Flex; } }

        public void Hide() { _box.style.display = DisplayStyle.None; _key = null; _corner = -1; }

        public void Hop() { _hopAt = Time.unscaledTime; }

        public void Say(string key, string line, string pose)
        {
            if (string.IsNullOrEmpty(line) && string.IsNullOrEmpty(pose)) { Hide(); return; }
            if (_pose != pose) { _pose = pose; _pic.Key = "people/" + pose; }
            if (_key == key && _text.text == line) return;
            _key = key;
            _text.text = line ?? "";
            _bubble.style.display = string.IsNullOrEmpty(line) ? DisplayStyle.None : DisplayStyle.Flex;
            _box.style.display = DisplayStyle.Flex;
            _corner = -1;
            Help(null, null);
            Tween.PopIn(_box, 0.3f);
        }

        /// <summary>A button in the bubble that does the step for the player; null hides it.</summary>
        public void Help(string label, Action action)
        {
            _onHelp = action;
            _help.style.display = action != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (action != null) _help.text = label;
        }

        /// <summary>Takes the free corner (lower ones first, away from the target) and stays there while it is free.</summary>
        public void Place(IReadOnlyList<Rect> keepClear, Rect safe, Rect skip, bool near = false)
        {
            if (!Shown) return;
            float w = _box.layout.width, h = _box.layout.height;
            if (float.IsNaN(w) || w < 20) { w = Layout.Compact ? 360 : 560; h = Layout.Compact ? 110 : 180; }
            float tx = keepClear.Count > 0 ? keepClear[0].center.x : safe.xMax;
            bool left = tx > safe.center.x;
            // big screens: right beside the lit thing, where the eyes are; a corner is too far away there
            near &= keepClear.Count > 0;
            if (near)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var c in keepClear) { x0 = Mathf.Min(x0, c.xMin); y0 = Mathf.Min(y0, c.yMin); x1 = Mathf.Max(x1, c.xMax); y1 = Mathf.Max(y1, c.yMax); }
                _lit = Rect.MinMaxRect(x0, y0, x1, y1);
            }
            if (_corner >= Near && !near) _corner = -1;
            if (near && _corner < 0)
                for (int c = Near; c < Near + 4 && _corner < 0; c++) if (Fits(c, w, h, safe, keepClear, skip)) _corner = c;
            if (_corner >= Near && !Fits(_corner, w, h, safe, keepClear, skip)) _corner = -1;
            if (_corner < 0 || (_corner < Near && Cover(Corner(_corner, w, h, safe), keepClear, skip) > 1))
            {
                int best = 0; float least = float.MaxValue;
                foreach (int c in left ? new[] { 0, 1, 4, 2, 3 } : new[] { 1, 0, 4, 3, 2 })
                {
                    float cover = Cover(Corner(c, w, h, safe), keepClear, skip);
                    if (cover < least - 1) { least = cover; best = c; }
                }
                _corner = best;
            }
            var at = Corner(_corner, w, h, safe);
            Spot = at;
            bool right = _corner == 1 || _corner == 3 || _corner == Near + 3;
            _box.style.flexDirection = right ? FlexDirection.RowReverse : FlexDirection.Row;
            float hop = Mathf.Clamp01((Time.unscaledTime - _hopAt) / 0.5f);
            float up = Tween.ReduceMotion ? 0 : 14 * Mathf.Sin(hop * Mathf.PI);
            _box.style.left = at.x; _box.style.top = at.y - up;
            // the drawn arm points to the left: turn him round when the target is on his right
            float side = _pose == "pip_point" && keepClear.Count > 0 && tx > at.center.x ? -1 : 1;
            if (side != _side) { _side = side; _pic.style.scale = new Scale(new Vector3(side, 1, 1)); }
        }

        /// <summary>Where he and his bubble stand now.</summary>
        public Rect Spot { get; private set; }

        private const int Near = 5;   // 5 below, 6 above, 7 right, 8 left of the lit things
        private Rect _lit;

        private bool Fits(int c, float w, float h, Rect s, IReadOnlyList<Rect> clear, Rect skip)
        {
            var r = Corner(c, w, h, s);
            return r.xMin >= s.xMin && r.xMax <= s.xMax && r.yMin >= s.yMin + 8 && r.yMax <= s.yMax && Cover(r, clear, skip) <= 1;
        }

        private Rect Corner(int c, float w, float h, Rect s)
        {
            const float gap = 72;   // room for the ring and the hand
            if (c >= Near)
            {
                float cx = Mathf.Clamp(_lit.center.x - w / 2, s.xMin + 6, Mathf.Max(s.xMin + 6, s.xMax - w - 6));
                float cy = Mathf.Clamp(_lit.center.y - h / 2, s.yMin + 10, Mathf.Max(s.yMin + 10, s.yMax - h - 6));
                return c == Near ? new Rect(cx, _lit.yMax + gap, w, h) : c == Near + 1 ? new Rect(cx, _lit.yMin - gap / 2 - h, w, h)
                    : c == Near + 2 ? new Rect(_lit.xMax + gap, cy, w, h) : new Rect(_lit.xMin - gap / 2 - w, cy, w, h);
            }
            float x = c == 0 || c == 2 ? s.xMin + 6 : c == 4 ? s.center.x - w / 2 : s.xMax - w - 6;
            float y = c == 2 || c == 3 ? s.yMin + 10 : s.yMax - h - 4;
            return new Rect(x, y, w, h);
        }

        private static float Cover(Rect r, IReadOnlyList<Rect> clear, Rect skip)
        {
            float a = Area(r, skip);
            foreach (var c in clear) a += Area(r, c);
            return a;
        }

        internal static float Area(Rect a, Rect b)
        {
            float w = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin), h = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
            return w > 0 && h > 0 ? w * h : 0;
        }
    }

    /// <summary>
    /// Everything the lesson draws, on one layer above the whole game: the spotlight, Pip, the hand, the progress line, Skip,
    /// the company-name card, the "skip?" question, the tick stamp and the calendar leaves. It knows no rules.
    /// </summary>
    internal sealed class LessonUi
    {
        public const string ConfirmCard = "lesson-confirm";
        public readonly VisualElement Layer;
        public readonly Spotlight Light;
        public readonly PipActor Pip;
        public readonly Hand Hand;
        public readonly VisualElement Skip;
        private readonly VisualElement _bar, _fill, _cards;
        private readonly Shell _shell;
        private VisualElement _card;
        private readonly List<Rect> _clear = new List<Rect>();

        public LessonUi(Shell shell, Action skip)
        {
            _shell = shell;
            Layer = new VisualElement { name = "lesson-layer", pickingMode = PickingMode.Ignore };
            Layer.style.position = Position.Absolute;
            Layer.style.left = 0; Layer.style.top = 0; Layer.style.right = 0; Layer.style.bottom = 0;
            Light = new Spotlight();
            Layer.Add(Light);

            _bar = new VisualElement { name = "lesson-progress", pickingMode = PickingMode.Ignore };
            _bar.style.position = Position.Absolute;
            _bar.style.height = 4;
            _bar.style.backgroundColor = new Color(1, 1, 1, 0.18f);
            Kit.Radius(_bar, 2);
            _fill = new VisualElement { pickingMode = PickingMode.Ignore };
            _fill.style.height = 4;
            _fill.style.width = 0;
            _fill.style.backgroundColor = Theme.Lime;
            Kit.Radius(_fill, 2);
            _bar.Add(_fill);
            Layer.Add(_bar);

            Pip = new PipActor();
            Layer.Add(Pip);
            _cards = new VisualElement { pickingMode = PickingMode.Ignore };
            _cards.style.position = Position.Absolute;
            _cards.style.left = 0; _cards.style.top = 0; _cards.style.right = 0; _cards.style.bottom = 0;
            Layer.Add(_cards);
            Hand = new Hand();
            Layer.Add(Hand);

            Skip = new VisualElement { name = "lesson-skip" };
            Skip.style.position = Position.Absolute;
            Skip.style.height = 44; Skip.style.minWidth = 64;
            Skip.style.alignItems = Align.Center; Skip.style.justifyContent = Justify.Center;
            Skip.style.backgroundColor = Theme.Hex(0x4A4590);
            Skip.style.flexDirection = FlexDirection.Row;
            Skip.style.paddingLeft = 14; Skip.style.paddingRight = 10;
            Kit.Radius(Skip, 14);
            var l = Kit.Display("Skip", Theme.FsSmall, Theme.Text, true);
            l.style.fontSize = 14;
            l.pickingMode = PickingMode.Ignore;
            Skip.Add(l);
            var arrow = new Icon(IconKind.Skip, 18, Theme.Text) { pickingMode = PickingMode.Ignore };
            arrow.style.marginLeft = 6;
            Skip.Add(arrow);
            Kit.Click(Skip, skip);
            Layer.Add(Skip);
            shell.Root.Add(Layer);
        }

        public void Remove()
        {
            Layer.RemoveFromHierarchy();
        }

        public Rect Local(Rect world) { return Layer.WorldToLocal(world); }

        /// <summary>Nothing of the lesson on screen and nothing blocked (a set piece or another sheet has the stage).</summary>
        public void Rest()
        {
            Light.Blocking = false;
            Light.Dark(false);
            Pip.Hide();
            Hand.Hide();
            Skip.style.display = DisplayStyle.None;
            _bar.style.display = DisplayStyle.None;
        }

        public void Progress(int done, int count)
        {
            float w = Mathf.Clamp01(count > 0 ? done / (float)count : 0) * 100;
            _fill.style.width = Length.Percent(w);
        }

        public void Tick(float dt, bool locked)
        {
            if (Layer.parent != null && Layer.parent.IndexOf(Layer) != Layer.parent.childCount - 1) Layer.BringToFront();
            var safe = Layout.Safe;
            _bar.style.display = DisplayStyle.Flex;
            _bar.style.left = safe.xMin + safe.width * 0.3f; _bar.style.width = safe.width * 0.4f; _bar.style.top = safe.yMin + 2;
            Light.Tick(dt);

            // Skip: the free middle of the top bar and of a sheet's header (news, menu and the sheet's own button stay clear);
            // a set piece has its title there, so its top right corner
            Skip.style.display = _card != null && _card.name == ConfirmCard ? DisplayStyle.None : DisplayStyle.Flex;
            float w = Skip.layout.width; if (float.IsNaN(w) || w < 44) w = 64;
            bool stage = SetPieces.SetPiece.IsOpen || _card != null;
            float top = safe.yMin + 6;
            var mid = new Rect(safe.center.x - w / 2, top + 2, w, 44);
            var spots = new[]
            {
                stage ? new Rect(safe.xMax - w - 4, top, w, 44) : mid, new Rect(safe.xMax - w - 4, top, w, 44), new Rect(safe.xMax - w - 4, safe.yMin + Theme.T.TopBar + 8, w, 44),
                new Rect(mid.x - w - 8, mid.y, w, 44),   // still clear of the sheet's X and most of its title
                new Rect(safe.xMin + 4, top, w, 44), new Rect(safe.xMax - w - 4, safe.yMax - 48, w, 44),
            };
            var at = spots[0];
            foreach (var s in spots)
            {
                bool free = true;
                foreach (var h in Light.Holes) if (PipActor.Area(s, h) > 0) free = false;
                if (free) { at = s; break; }
            }
            Skip.style.left = at.x; Skip.style.top = at.y;

            _clear.Clear();
            _clear.AddRange(Light.Holes);
            if (_card != null && !float.IsNaN(_card.layout.width)) _clear.Add(Layer.WorldToLocal(_card.worldBound));
            var room = safe;
            if (!stage && !_shell.ModalOpen) { room.xMin += Theme.T.RailW; room.yMax -= Theme.T.Ticker; }   // not on the names in the rail
            // the price step is about the crowd under the price tags: Pip keeps to his corner there
            Pip.Place(_clear, room, at, locked && !Layout.Compact && _card == null && Lesson.StepId != "set_price");
            // a small phone may have no corner that is free of both: Skip gives way, so that his words can be read
            if (Pip.Shown && PipActor.Area(Pip.Spot, at) > 0)
                foreach (var s in new[] { spots[0], spots[1], spots[2], spots[3], new Rect(Pip.Spot.xMax + 8, top, w, 44), new Rect(Pip.Spot.xMin - w - 8, top, w, 44), spots[4] })
                {
                    bool free = PipActor.Area(s, Pip.Spot) <= 0 && s.xMin >= safe.xMin && s.xMax <= safe.xMax;
                    foreach (var h in Light.Holes) if (PipActor.Area(s, h) > 0) free = false;
                    if (!free) continue;
                    Skip.style.left = s.x; Skip.style.top = s.y;
                    break;
                }
            Hand.Tick();
        }

        // ---------------------------------------------------------------- cards of the lesson itself

        public bool CardOpen { get { return _card != null; } }
        public string CardName { get { return _card != null ? _card.name : null; } }

        /// <summary>The safe area is not the one the open card was built for.</summary>
        public bool CardStale
        {
            get
            {
                if (_card == null) return false;
                var s = Layout.Safe;
                return Mathf.Abs(s.x - _cardSafe.x) + Mathf.Abs(s.y - _cardSafe.y) + Mathf.Abs(s.width - _cardSafe.width) + Mathf.Abs(s.height - _cardSafe.height) > 2;
            }
        }
        private Rect _cardSafe;

        public void CloseCard()
        {
            _card?.parent?.RemoveFromHierarchy();
            _card = null;
        }

        private VisualElement OpenCard(string name, float width, bool low)
        {
            CloseCard();
            var host = new VisualElement { pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute;
            var s = _cardSafe = Layout.Safe;
            host.style.left = s.xMin; host.style.top = s.yMin; host.style.width = s.width; host.style.height = s.height;
            host.style.alignItems = Align.Center;
            host.style.justifyContent = low ? Justify.Center : Justify.FlexStart;
            host.style.paddingTop = low ? 0 : 14;
            var card = Kit.Card();
            card.name = name;
            card.pickingMode = PickingMode.Position;
            card.style.width = Mathf.Min(width, s.width - 24);
            host.Add(card);
            _cards.Add(host);
            _card = card;
            Tween.PopIn(card, 0.3f);
            return card;
        }

        /// <summary>"What is our company called?": a ready name, twelve colours, one button. Sits high, clear of the keyboard and of Pip.</summary>
        public void NameCard(string name, int color, Action<string, int> changed, Action<string, int> done)
        {
            bool wide = Layout.Safe.width >= 700;
            var card = OpenCard("lesson-name", wide ? 640 : 360, false);
            card.style.flexDirection = FlexDirection.Column;
            int picked = color;
            var row = Kit.Row(10);
            var field = new TextField { value = name, maxLength = 20 };
            field.name = "name-field";
            field.AddToClassList("df-field");
            field.style.marginLeft = field.style.marginRight = 0;
            field.style.flexGrow = 1; field.style.flexShrink = 1;
            field.style.minHeight = 48;
            Fonts.ApplyBody(field);
            field.style.borderBottomWidth = 4;
            field.style.borderBottomColor = Theme.Company(picked);
            field.RegisterValueChangedCallback(e => changed(e.newValue == null ? "" : e.newValue.Trim(), picked));
            row.Add(field);
            var ok = Kit.Button("That's us!", () =>
            {
                string n = field.value == null ? "" : field.value.Trim();
                done(n.Length > 0 ? n : name, picked);
            }, Kit.BtnKind.Primary);
            ok.name = "name-ok";
            ok.style.minHeight = 48;
            row.Add(ok);
            card.Add(row);
            var colors = new VisualElement();
            colors.style.flexDirection = FlexDirection.Row;
            colors.style.flexWrap = Wrap.Wrap;
            colors.style.justifyContent = Justify.Center;
            colors.style.marginTop = 10;
            var faces = new List<VisualElement>();
            Action paint = () =>
            {
                for (int i = 0; i < faces.Count; i++) Kit.Border(faces[i], i == picked ? Theme.Text : new Color(0, 0, 0, 0.25f), i == picked ? 4 : 1);
                field.style.borderBottomColor = Theme.Company(picked);
            };
            for (int i = 0; i < Theme.CompanyHex.Length; i++)
            {
                int c = i;
                var hit = new VisualElement { name = "name-color-" + i };
                hit.style.width = hit.style.height = 48;
                hit.style.alignItems = Align.Center; hit.style.justifyContent = Justify.Center;
                var face = new VisualElement { pickingMode = PickingMode.Ignore };
                face.style.width = face.style.height = 36;
                Kit.Radius(face, 18);
                face.style.backgroundColor = Theme.Company(i);
                hit.Add(face);
                faces.Add(face);
                Kit.Click(hit, () => { picked = c; paint(); changed(field.value == null ? "" : field.value.Trim(), picked); });
                colors.Add(hit);
            }
            paint();
            card.Add(colors);
        }

        /// <summary>A short question on top of everything, with a picture and two buttons; the amber one keeps things as they are.</summary>
        public void Ask(string picture, string title, string stay, Action onStay, string go, Action onGo)
        {
            var card = OpenCard(ConfirmCard, 380, true);
            card.style.alignItems = Align.Center;
            card.Add(Kit.Pic(picture, 88));
            var l = Kit.Display(title, Theme.FsBig, Theme.Text, true);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginTop = 4; l.style.marginBottom = 12;
            card.Add(l);
            var row = Kit.Row(20);
            row.style.justifyContent = Justify.Center;
            var a = Kit.Button(stay, () => { CloseCard(); onStay?.Invoke(); }, Kit.BtnKind.Primary);
            a.name = "lesson-stay";
            var b = Kit.Button(go, () => { CloseCard(); onGo?.Invoke(); });
            b.name = "lesson-go";
            row.Add(a); row.Add(b);
            card.Add(row);
        }

        // ---------------------------------------------------------------- little rewards

        /// <summary>A tick stamps in where the player just touched.</summary>
        public void Stamp(Vector2 at)
        {
            var p = Kit.Pic("icons/state_ok", 64);
            p.style.position = Position.Absolute;
            var s = Layout.Safe;
            p.style.left = Mathf.Clamp(at.x, s.xMin + 40, s.xMax - 40) - 32; p.style.top = Mathf.Clamp(at.y, s.yMin + 40, s.yMax - 40) - 32;
            Layer.Add(p);
            Tween.PopIn(p, 0.28f);
            p.schedule.Execute(() => Tween.To(0.25f, k => { p.style.opacity = 1 - k; if (!Tween.ReduceMotion) p.style.translate = new Translate(0, -24 * k); }, Tween.Linear, p.RemoveFromHierarchy, 0, p)).StartingIn(480);
        }

        /// <summary>One calendar leaf flies off: a week has passed.</summary>
        public void Leaf(string month, int index)
        {
            var s = Layout.Safe;
            foreach (var old in Layer.Query("lesson-leaf").ToList()) if (Tween.ReduceMotion) old.RemoveFromHierarchy();
            var leaf = new VisualElement { name = "lesson-leaf", pickingMode = PickingMode.Ignore };
            leaf.style.position = Position.Absolute;
            leaf.style.width = 72; leaf.style.height = 76;
            leaf.style.backgroundColor = Theme.Hex(0xFFF8EC);
            leaf.style.overflow = Overflow.Hidden;
            Kit.Radius(leaf, 12);
            var head = new VisualElement();
            head.pickingMode = PickingMode.Ignore;   // a flying leaf takes no touches, nor do its parts
            head.style.height = 20;
            head.style.backgroundColor = Theme.Red;
            leaf.Add(head);
            var l = Kit.Display(month, Theme.FsBig, Theme.OnAmber, true);
            l.style.fontSize = 22;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.flexGrow = 1;
            l.pickingMode = PickingMode.Ignore;
            leaf.Add(l);
            float x = s.center.x - 36, y = s.yMin + s.height * 0.3f;
            leaf.style.left = x; leaf.style.top = y;
            Layer.Insert(Layer.IndexOf(Pip), leaf);
            float spin = index % 2 == 0 ? 1 : -1;
            leaf.schedule.Execute(() => Tween.To(0.7f, k =>
            {
                leaf.style.opacity = 1 - k * k;
                if (Tween.ReduceMotion) return;
                leaf.style.translate = new Translate(spin * 130 * k, -90 * k + 60 * k * k);
                leaf.style.rotate = new Rotate(new Angle(spin * 50 * k));
            }, Tween.Linear, leaf.RemoveFromHierarchy, 0, leaf)).StartingIn(Tween.ReduceMotion ? 700 : 250);
        }

        /// <summary>A ring round a place for a few seconds (a tapped goal shows where to go). Blocks nothing.</summary>
        public static void RingOnce(Shell shell, string target, float seconds = 3.5f)
        {
            var ring = new VisualElement { name = "goal-ring", pickingMode = PickingMode.Ignore };
            ring.style.position = Position.Absolute;
            Kit.Border(ring, Theme.Amber, 4);
            Kit.Radius(ring, 16);
            ring.style.display = DisplayStyle.None;
            shell.Root.Add(ring);
            LessonTargets.Free = true;
            LessonTargets.ScrollAgain(target);
            float from = Time.unscaledTime;
            ring.schedule.Execute(() =>
            {
                float t = Time.unscaledTime - from;
                if (t > seconds) { ring.RemoveFromHierarchy(); return; }
                LessonTargets.Hit hit;
                bool on = LessonTargets.Find(shell, target, out hit);
                ring.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) return;
                var r = shell.Root.WorldToLocal(hit.World);
                float g = 4 + (Tween.ReduceMotion ? 0 : 4 * Mathf.Abs(Mathf.Sin(t * 3)));
                ring.style.left = r.x - g; ring.style.top = r.y - g; ring.style.width = r.width + 2 * g; ring.style.height = r.height + 2 * g;
            }).Every(16);
        }
    }
}
