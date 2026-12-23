using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// The small moments when something is gained (docs/VISUAL.md §1.3): things fly to their counter, a picture pops over
    /// the place it belongs to, confetti falls. All of it lives on the shell's effects layer, takes no taps, and is skipped
    /// or shown in place with Reduce motion.
    /// </summary>
    public static class Reward
    {
        /// <summary>The layer effects are drawn on (above sheets and toasts). The shell sets it.</summary>
        public static VisualElement Layer;

        /// <summary>How long one flight takes.</summary>
        public const float FlySeconds = 0.35f;

        /// <summary>For what only flies by or cheers: no part of it takes a touch, so the buttons under it stay in reach.</summary>
        public static T Through<T>(T e) where T : VisualElement
        {
            e.Query<VisualElement>().ForEach(x => x.pickingMode = PickingMode.Ignore);
            return e;
        }

        /// <summary>
        /// The week's research points: a drop with its number rises from each head and flies into the tile, one after the
        /// other, each landing one note higher. More than one drop a head and four weeks at full speed look like one.
        /// Nothing flies with Reduce motion: the tile counts up by itself.
        /// </summary>
        public static void Drops(IList<KeyValuePair<VisualElement, double>> heads, VisualElement to)
        {
            if (Tween.ReduceMotion || Layer == null || Layer.panel == null || to == null || to.panel == null || heads == null) return;
            int n = 0;
            foreach (var h in heads)
            {
                var from = h.Key;
                if (from == null || from.panel == null || h.Value <= 0) continue;
                Vector2 a = Layer.WorldToLocal(new Vector2(from.worldBound.center.x, from.worldBound.yMin)), b = Layer.WorldToLocal(to.worldBound.center);
                if (float.IsNaN(a.x) || float.IsNaN(b.x)) continue;
                var bit = new VisualElement { pickingMode = PickingMode.Ignore };
                bit.AddToClassList("df-reward");
                bit.style.position = Position.Absolute;
                bit.style.flexDirection = FlexDirection.Row;
                bit.style.alignItems = Align.Center;
                bit.style.opacity = 0;
                bit.Add(Kit.Pic("icons/rp", 24));
                var l = Kit.Display("+" + h.Value.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), Theme.Fs, Theme.Text, true);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                bit.Add(l);
                Layer.Add(Through(bit));
                int step = n++;
                float delay = step * 0.045f;
                Vector2 up = a + new Vector2(0, -20), mid = Vector2.Lerp(up, b, 0.5f) + new Vector2(0, -26);
                Tween.To(0.22f, k => { bit.style.opacity = Mathf.Clamp01(k * 3); Put(bit, Vector2.Lerp(a, up, k), 24); }, Tween.OutCubic, () =>
                    Tween.To(FlySeconds, k =>
                    {
                        float u = 1 - k;
                        Put(bit, u * u * up + 2 * u * k * mid + k * k * b, 24);
                        l.style.opacity = Mathf.Clamp01(1.6f - 2 * k);
                    }, Tween.InOutCubic, () =>
                    {
                        bit.RemoveFromHierarchy();
                        if (to.panel == null) return;
                        Tween.Pulse(to, 0.2f, 0.2f);
                        Sfx.Tick(Mathf.Pow(1.0595f, Mathf.Min(step, 11) * 2));
                    }, 0, bit), delay, bit);
            }
        }

        /// <summary>
        /// n pictures fly from one element to another (350 ms each, a few frames apart); the target bumps as they land.
        /// Nothing flies when one of the two is not on screen.
        /// </summary>
        public static void Fly(string key, VisualElement from, VisualElement to, int n = 5, float size = 24)
        {
            if (to == null || to.panel == null) return;
            if (Tween.ReduceMotion || Layer == null || Layer.panel == null || from == null || from.panel == null) { Tween.Pulse(to, 0.2f, 0.3f); return; }
            Vector2 a = Layer.WorldToLocal(from.worldBound.center), b = Layer.WorldToLocal(to.worldBound.center);
            if (float.IsNaN(a.x) || float.IsNaN(b.x)) return;
            n = Mathf.Clamp(n, 1, 12);
            for (int i = 0; i < n; i++)
            {
                var p = Floating(key, size);
                bool last = i == n - 1;
                var start = a + new Vector2(Random.Range(-18f, 18f), Random.Range(-12f, 12f));
                var mid = Vector2.Lerp(start, b, 0.5f) + new Vector2(Random.Range(-20f, 20f), -Random.Range(30f, 70f));
                p.style.opacity = 0;
                Tween.To(0.35f, k =>
                {
                    float u = 1 - k;
                    Put(p, u * u * start + 2 * u * k * mid + k * k * b, size);
                    p.style.opacity = Mathf.Clamp01(k * 6);
                }, Tween.InOutCubic, () =>
                {
                    p.RemoveFromHierarchy();
                    Tween.Pulse(to, 0.18f, 0.2f);
                    if (last) Sfx.Coin();
                }, i * 0.05f, p);
            }
        }

        /// <summary>A picture with one or two words pops over an element, rises a little and fades. inside: just under its top edge instead of over it.</summary>
        public static void Pop(VisualElement anchor, string key, string text = null, Color? color = null, float size = 40, bool inside = false)
        {
            if (Layer == null || Layer.panel == null || anchor == null || anchor.panel == null) return;
            var pill = new VisualElement();
            pill.pickingMode = PickingMode.Ignore;
            pill.AddToClassList("df-reward");
            pill.style.position = Position.Absolute;
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.opacity = 0;
            pill.Add(Kit.Pic(key, size));
            if (!string.IsNullOrEmpty(text))
            {
                pill.style.backgroundColor = Theme.Well;
                pill.style.paddingLeft = 6; pill.style.paddingRight = 12;
                Kit.Radius(pill, size / 2 + 2);
                var l = Kit.Display(text, Theme.Fs, color ?? Theme.Text, true);
                l.style.marginLeft = 6;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                pill.Add(l);
            }
            Layer.Add(Through(pill));
            Vector2 at = Layer.WorldToLocal(new Vector2(anchor.worldBound.center.x, anchor.worldBound.yMin));
            bool placed = false;
            pill.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (placed) return;
                placed = true;
                float w = pill.layout.width, h = pill.layout.height, lw = Layer.layout.width, lh = Layer.layout.height;
                pill.style.left = Mathf.Clamp(at.x - w / 2, 4, Mathf.Max(4, lw - w - 4));
                pill.style.top = Mathf.Clamp(inside ? at.y + 24 : at.y - h * 0.6f, 4, Mathf.Max(4, lh - h - 4));
            });
            float life = 0.9f;
            bool still = Tween.ReduceMotion;
            Tween.To(0.18f, k =>
            {
                pill.style.opacity = Mathf.Clamp01(k * 2);
                if (!still) { float s = Mathf.LerpUnclamped(0.8f, 1f, k); pill.style.scale = new Scale(new Vector3(s, s, 1)); }
            }, Tween.OutBack, null, 0, pill);
            pill.schedule.Execute(() => Tween.To(0.25f, k =>
            {
                pill.style.opacity = 1 - k;
                if (!still) pill.style.translate = new Translate(0, -14 * k);
            }, Tween.OutCubic, () => pill.RemoveFromHierarchy(), 0, pill)).StartingIn((long)(life * 1000));
        }

        /// <summary>Stamps in an element that is already in the tree: from large and clear to its place, with the stamp sound.</summary>
        public static void Stamp(VisualElement e)
        {
            Sfx.Stamp();
            Kit.Haptic(HapticKind.Stamp);
            if (Tween.ReduceMotion) { Tween.FadeIn(e, 0.12f); return; }
            e.style.opacity = 0;
            Tween.To(0.22f, k => { e.style.opacity = Mathf.Clamp01(k * 2); float s = Mathf.LerpUnclamped(1.7f, 1f, k); e.style.scale = new Scale(new Vector3(s, s, 1)); }, Tween.OutBack, () => e.style.scale = new Scale(Vector3.one), 0, e);
        }

        private static readonly Color[] Paper = { Theme.Hex(0xFFB02E), Theme.Hex(0xFF6B9A), Theme.Hex(0x2EC4B6), Theme.Hex(0x9BD94C), Theme.Hex(0x4C9BFF), Theme.Hex(0xA47CFF) };

        /// <summary>A short burst of paper from the top of the screen. Nothing with Reduce motion.</summary>
        public static void Confetti(int pieces = 44, float seconds = 1.2f)
        {
            if (Tween.ReduceMotion || Layer == null || Layer.panel == null) return;
            float w = Layer.layout.width, h = Layer.layout.height;
            if (float.IsNaN(w) || w < 1) return;
            var host = new VisualElement();
            host.pickingMode = PickingMode.Ignore;
            host.style.position = Position.Absolute;
            host.style.left = host.style.right = host.style.top = host.style.bottom = 0;
            host.style.overflow = Overflow.Hidden;
            Layer.Add(host);
            var bits = new VisualElement[pieces];
            var from = new Vector2[pieces];
            var speed = new Vector2[pieces];
            var spin = new float[pieces];
            for (int i = 0; i < pieces; i++)
            {
                var b = new VisualElement();
                b.pickingMode = PickingMode.Ignore;
                b.style.position = Position.Absolute;
                b.style.width = Random.Range(6f, 11f); b.style.height = Random.Range(8f, 14f);
                b.style.backgroundColor = Paper[i % Paper.Length];
                Kit.Radius(b, 2);
                host.Add(b);
                bits[i] = b;
                from[i] = new Vector2(w * Random.Range(0.1f, 0.9f), -Random.Range(10f, 60f));
                speed[i] = new Vector2(Random.Range(-60f, 60f), h * Random.Range(0.7f, 1.15f));
                spin[i] = Random.Range(-540f, 540f);
            }
            Tween.To(seconds, k =>
            {
                for (int i = 0; i < pieces; i++)
                {
                    var p = from[i] + new Vector2(speed[i].x * k + 10 * Mathf.Sin(k * 9 + i), speed[i].y * (0.35f * k + 0.65f * k * k));
                    bits[i].style.translate = new Translate(p.x, p.y);
                    bits[i].style.rotate = new Rotate(spin[i] * k);
                }
                host.style.opacity = Mathf.Clamp01((1 - k) * 4);
            }, Tween.Linear, () => host.RemoveFromHierarchy(), 0, host);
        }

        private static Picture Floating(string key, float size)
        {
            var p = Kit.Pic(key, size);
            p.style.position = Position.Absolute;
            Layer.Add(Through(p));
            return p;
        }

        private static void Put(VisualElement e, Vector2 centre, float size) { e.style.left = centre.x - size / 2; e.style.top = centre.y - size / 2; }
    }
}
