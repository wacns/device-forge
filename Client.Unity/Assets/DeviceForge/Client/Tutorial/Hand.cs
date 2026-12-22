using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    public enum Gesture { None, Tap, Drag, Hold }

    /// <summary>
    /// The hand that shows the gesture: a tap (or a tap on each of several things in turn), a hold, or a drag with a dotted
    /// trail. It hides while the player's own finger is down. With Reduce motion it stands still at the goal. With a mouse
    /// on a big screen only the pointer ring shows.
    /// </summary>
    internal sealed class Hand : VisualElement
    {
        private const float Period = 2.5f, TipX = 0.30f, TipY = 0.12f;   // where the fingertip is in the picture
        private readonly Picture _pic;
        private readonly VisualElement _ring;
        private readonly List<VisualElement> _dots = new List<VisualElement>();
        private readonly List<Rect> _spots = new List<Rect>();
        private Gesture _kind;
        private float _since;
        private bool _finger;
        private string _key;

        public Hand()
        {
            name = "lesson-hand";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            for (int i = 0; i < 9; i++)
            {
                var d = new VisualElement { pickingMode = PickingMode.Ignore };
                d.style.position = Position.Absolute;
                d.style.width = d.style.height = 8;
                Kit.Radius(d, 4);
                d.style.backgroundColor = Theme.Hex(0xFFF1DC);
                _dots.Add(d);
                Add(d);
            }
            _ring = new VisualElement { pickingMode = PickingMode.Ignore };
            _ring.style.position = Position.Absolute;
            Add(_ring);
            _pic = Kit.Pic("people/hand_tap", Layout.Compact ? 72 : 88);
            _pic.style.position = Position.Absolute;
            _pic.style.transformOrigin = new TransformOrigin(Length.Percent(TipX * 100), Length.Percent(TipY * 100), 0);
            Add(_pic);
            Hide();
        }

        public void Hide()
        {
            _kind = Gesture.None;
            _key = null;
            Show(false);
        }

        /// <summary>The finger went down or up: the hand gets out of the way, and starts over a moment later.</summary>
        public void Finger(bool down)
        {
            _finger = down;
            if (!down) _since = Time.unscaledTime;
        }

        public void Again() { _since = Time.unscaledTime - 0.6f; }

        /// <summary>Points at these spots. The same key keeps the animation running while the targets move.</summary>
        public void Point(string key, Gesture kind, List<Rect> spots, float delay = 0.6f)
        {
            if (kind == Gesture.None || spots.Count == 0) { Hide(); return; }
            _spots.Clear(); _spots.AddRange(spots);
            if (_key == key && _kind == kind) return;
            _key = key; _kind = kind;
            _since = Time.unscaledTime + Mathf.Max(0, delay - 0.6f);
            _pic.Key = kind == Gesture.Drag ? "people/hand_drag" : "people/hand_tap";
        }

        private void Show(bool on)
        {
            _pic.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            _ring.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (!on) foreach (var d in _dots) d.style.display = DisplayStyle.None;
        }

        public void Tick()
        {
            if (_kind == Gesture.None) return;
            float t = Time.unscaledTime - _since - 0.6f;
            if (_finger || t < 0) { Show(false); return; }
            Show(true);
            bool mouse = Layout.Wide && !Layout.Touch;
            if (mouse) _pic.style.display = DisplayStyle.None;
            bool drag = _kind == Gesture.Drag && _spots.Count > 1;
            if (Tween.ReduceMotion)
            {
                var at = Spot(drag ? 1 : 0);
                Place(drag ? Spot(0) : at, 1, 1);
                Ring(at, 26, 0.9f);
                Trail(drag, Spot(0), Spot(1), 1);
                return;
            }
            float u = t % Period;
            if (drag)
            {
                Vector2 a = Spot(0), b = Spot(1);
                float k = Tween.InOutCubic(Mathf.Clamp01((u - 0.35f) / 0.9f));
                var p = Vector2.Lerp(a, b, k);
                float fade = Mathf.Clamp01(u / 0.2f) * Mathf.Clamp01((1.75f - u) / 0.25f);
                Place(p, u > 0.2f && u < 1.3f ? 0.92f : 1, fade);
                Ring(b, 14 + 26 * Mathf.Clamp01((u - 1.25f) / 0.45f), u < 1.25f ? 0 : Mathf.Clamp01((1.75f - u) / 0.45f));
                Trail(true, a, p, fade);
                return;
            }
            int which = Mathf.FloorToInt(t / Period) % _spots.Count;
            var s = Spot(which);
            Trail(false, s, s, 0);
            float hold = _kind == Gesture.Hold ? 0.9f : 0;
            float near = Tween.OutCubic(Mathf.Clamp01(u / 0.45f)) * (1 - Tween.InOutCubic(Mathf.Clamp01((u - 1.1f - hold) / 0.5f)));
            bool press = u > 0.45f && u < 0.8f + hold;
            Place(s + new Vector2(18, 26) * (1 - near), press ? 0.9f : 1, Mathf.Clamp01(u / 0.15f + (which > 0 || t >= Period ? 1 : 0)));
            float spread = Mathf.Clamp01((u - 0.5f) / (0.55f + hold));
            Ring(s, 10 + 30 * spread, u < 0.5f ? 0 : 1 - spread);
        }

        private Vector2 Spot(int i) { return _spots[Mathf.Clamp(i, 0, _spots.Count - 1)].center; }

        private void Place(Vector2 tip, float scale, float opacity)
        {
            float w = _pic.resolvedStyle.width, h = _pic.resolvedStyle.height;
            if (float.IsNaN(w) || w < 1) w = h = Layout.Compact ? 72 : 88;
            bool low = tip.y + h * 0.8f > Layout.Safe.yMax;   // near the bottom edge the hand comes in from the side
            bool mirror = tip.x + w * (low ? 1.05f : 1 - TipX) > layout.width - 4;   // the palm would leave the screen: use the other hand
            _pic.style.rotate = new Rotate(new Angle(low ? (mirror ? 65 : -65) : 0));
            _pic.style.left = tip.x - w * TipX;
            _pic.style.top = tip.y - h * TipY;
            _pic.style.scale = new Scale(new Vector3(mirror ? -scale : scale, scale, 1));   // around the fingertip
            _pic.style.opacity = opacity;
        }

        private void Ring(Vector2 c, float r, float opacity)
        {
            _ring.style.left = c.x - r; _ring.style.top = c.y - r;
            _ring.style.width = _ring.style.height = 2 * r;
            Kit.Radius(_ring, r);
            Kit.Border(_ring, Theme.Hex(0xFFF1DC), 4);
            _ring.style.opacity = opacity;
        }

        private void Trail(bool on, Vector2 a, Vector2 b, float opacity)
        {
            float len = Vector2.Distance(a, b);
            for (int i = 0; i < _dots.Count; i++)
            {
                float k = (i + 0.5f) / _dots.Count;
                var d = _dots[i];
                d.style.display = on && len > 24 ? DisplayStyle.Flex : DisplayStyle.None;
                var p = Vector2.Lerp(a, b, k);
                d.style.left = p.x - 4; d.style.top = p.y - 4;
                d.style.opacity = opacity * 0.8f;
            }
        }
    }
}
