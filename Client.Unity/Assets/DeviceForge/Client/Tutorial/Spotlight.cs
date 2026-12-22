using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// The dimmed screen with rounded holes over the lesson's targets. While <see cref="Blocking"/>, it takes every pointer
    /// that is not inside a target; inside one it is not there at all, so the real control gets the real touch.
    /// </summary>
    internal sealed class Spotlight : Drawn
    {
        private const float Grow = 8, Radius = 16, MoveTime = 0.28f;
        private static readonly Color Night = Theme.Hex(0x0E0C26);

        private readonly List<Rect> _targets = new List<Rect>();   // what may be touched
        private readonly List<Rect> _goal = new List<Rect>();      // where the holes go (grown, overlapping ones joined)
        private int _ringCount;                                    // the first holes are targets; the rest only show something
        private readonly List<Rect> _shown = new List<Rect>();     // where they are
        private readonly List<Rect> _from = new List<Rect>();
        private readonly List<VisualElement> _rings = new List<VisualElement>();
        private float _movedAt = -10, _dim, _dimGoal, _pulseAt = -10;
        private bool _ringOn;

        public bool Blocking;
        /// <summary>The rings swell more (the player has waited a while).</summary>
        public bool Eager;
        /// <summary>A touch outside the targets.</summary>
        public Action Missed;

        public Spotlight()
        {
            name = "lesson-spotlight";
            style.position = Position.Absolute;
            style.left = 0; style.top = 0; style.right = 0; style.bottom = 0;
            pickingMode = PickingMode.Position;
            RegisterCallback<PointerDownEvent>(e => { e.StopPropagation(); Missed?.Invoke(); });
            RegisterCallback<PointerUpEvent>(e => e.StopPropagation());
            RegisterCallback<ClickEvent>(e => e.StopPropagation());
            RegisterCallback<WheelEvent>(e => e.StopPropagation());
        }

        public IReadOnlyList<Rect> Holes { get { return _goal; } }
        public float Dim { get { return _dim; } }

        public override bool ContainsPoint(Vector2 p)
        {
            if (!Blocking) return false;
            foreach (var t in _targets) if (t.Contains(p)) return false;
            return base.ContainsPoint(p);
        }

        /// <summary>Lights these rects (own coordinates). fresh = a new step: the holes glide there; otherwise they stick to their targets. show = things to look at only: lit, without a ring and closed to touches.</summary>
        public void Light(List<Rect> targets, bool dim, bool ring, bool fresh, List<Rect> show = null)
        {
            _targets.Clear(); _targets.AddRange(targets);
            var next = new List<Rect>();
            foreach (var t in targets)
            {
                var r = new Rect(t.x - Grow, t.y - Grow, t.width + 2 * Grow, t.height + 2 * Grow);
                for (int i = 0; i < next.Count; i++)
                    if (next[i].Overlaps(r))
                    {
                        r = Rect.MinMaxRect(Mathf.Min(r.xMin, next[i].xMin), Mathf.Min(r.yMin, next[i].yMin), Mathf.Max(r.xMax, next[i].xMax), Mathf.Max(r.yMax, next[i].yMax));
                        next.RemoveAt(i);
                        i = -1;
                    }
                next.Add(r);
            }
            _ringCount = next.Count;
            if (show != null)
                foreach (var t in show)
                {
                    // holes must not overlap (they would cancel out): this one starts where the target above it ends
                    var r = t;
                    for (int i = 0; i < next.Count; i++)
                        if (next[i].Overlaps(r)) r = next[i].center.y < r.center.y ? Rect.MinMaxRect(r.xMin, next[i].yMax, r.xMax, r.yMax) : Rect.MinMaxRect(r.xMin, r.yMin, r.xMax, next[i].yMin);
                    if (r.width > 8 && r.height > 8) next.Add(r);
                }
            if (fresh || next.Count != _goal.Count)
            {
                _from.Clear();
                for (int i = 0; i < next.Count; i++)
                {
                    var r = next[i];
                    if (_shown.Count > 0) _from.Add(_shown[Mathf.Min(i, _shown.Count - 1)]);
                    else _from.Add(new Rect(r.x - 60, r.y - 60, r.width + 120, r.height + 120));   // closes in on its target
                }
                _movedAt = Time.unscaledTime;
            }
            _goal.Clear(); _goal.AddRange(next);
            _dimGoal = dim && next.Count > 0 ? 0.62f : 0;
            _ringOn = ring;
        }

        /// <summary>No holes. The screen may still be blocked (a wait) or dimmed (a card on top).</summary>
        public void Dark(bool dim)
        {
            _targets.Clear(); _goal.Clear();
            _dimGoal = dim ? 0.62f : 0;
        }

        public void Pulse() { _pulseAt = Time.unscaledTime; }

        public void Tick(float dt)
        {
            float now = Time.unscaledTime;
            float dim = Tween.ReduceMotion ? _dimGoal : Mathf.MoveTowards(_dim, _dimGoal, dt * 3f);
            bool dirty = !Mathf.Approximately(dim, _dim);
            _dim = dim;

            float k = Tween.ReduceMotion ? 1 : Mathf.Clamp01((now - _movedAt) / MoveTime);
            float e = Tween.OutCubic(k);
            if (_shown.Count != _goal.Count)
            {
                _shown.Clear();
                _shown.AddRange(_goal);
                dirty = true;
            }
            for (int i = 0; i < _goal.Count; i++)
            {
                var r = _goal[i];
                if (k < 1 && i < _from.Count)
                {
                    var f = _from[i];
                    r = new Rect(Mathf.Lerp(f.x, r.x, e), Mathf.Lerp(f.y, r.y, e), Mathf.Lerp(f.width, r.width, e), Mathf.Lerp(f.height, r.height, e));
                }
                if (Differs(r, _shown[i])) { _shown[i] = r; dirty = true; }
            }
            if (dirty) Redraw();
            Rings(now);
        }

        private static bool Differs(Rect a, Rect b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) + Mathf.Abs(a.width - b.width) + Mathf.Abs(a.height - b.height) > 0.2f;
        }

        // the rings are elements, so their breathing does not redraw the dimmed screen
        private void Rings(float now)
        {
            int n = _ringOn ? Mathf.Min(_ringCount, _shown.Count) : 0;
            while (_rings.Count < n)
            {
                var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                ring.style.position = Position.Absolute;
                Kit.Border(ring, Theme.Amber, 3);
                Kit.Radius(ring, Radius);
                _rings.Add(ring);
                Add(ring);
            }
            float breathe = Tween.ReduceMotion ? 0 : 0.5f + 0.5f * Mathf.Sin(now * 3.4f);
            float hit = Mathf.Clamp01(1 - (now - _pulseAt) / 0.35f);
            float grow = Tween.ReduceMotion ? 0 : breathe * (Eager ? 7 : 2) + 8 * Mathf.Sin(hit * Mathf.PI);
            for (int i = 0; i < _rings.Count; i++)
            {
                var ring = _rings[i];
                ring.style.display = i < n ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= n) continue;
                var r = _shown[i];
                ring.style.left = r.x - grow; ring.style.top = r.y - grow;
                ring.style.width = r.width + 2 * grow; ring.style.height = r.height + 2 * grow;
                ring.style.opacity = hit > 0 ? 1 : 0.75f + 0.25f * breathe;
            }
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (_dim <= 0.003f) return;
            p.fillColor = new Color(Night.r, Night.g, Night.b, _dim);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            foreach (var h in _shown) Hole(p, h);
            p.Fill(FillRule.OddEven);
        }

        private static void Hole(Painter2D p, Rect r)
        {
            float q = Mathf.Min(Radius, Mathf.Min(r.width, r.height) / 2);
            if (q <= 0) return;
            p.MoveTo(new Vector2(r.xMin + q, r.yMin));
            p.LineTo(new Vector2(r.xMax - q, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + q), q);
            p.LineTo(new Vector2(r.xMax, r.yMax - q));
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - q, r.yMax), q);
            p.LineTo(new Vector2(r.xMin + q, r.yMax));
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - q), q);
            p.LineTo(new Vector2(r.xMin, r.yMin + q));
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + q, r.yMin), q);
            p.ClosePath();
        }
    }
}
