using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// A small tween scheduler on unscaled time (GAME_DESIGN §14.5). Call <see cref="Update"/> once a
    /// frame (GameApp does). Reduce motion turns every tween into a short fade/snap.
    /// </summary>
    public static class Tween
    {
        public static bool ReduceMotion;

        private sealed class Job
        {
            public float Start, Duration, Delay;
            public Func<float, float> Ease;
            public Action<float> Step;
            public Action Done;
            public object Owner;
        }

        private static readonly List<Job> Active = new List<Job>();
        private static readonly List<Job> Finished = new List<Job>();

        public static float Now { get { return Time.unscaledTime; } }

        public static void To(float duration, Action<float> step, Func<float, float> ease = null, Action done = null, float delay = 0, object owner = null)
        {
            if (owner != null) Cancel(owner);
            if (ReduceMotion) { duration = Mathf.Min(duration, 0.12f); delay = 0; }
            Active.Add(new Job { Start = Now, Duration = Mathf.Max(0.0001f, duration), Delay = delay, Ease = ease ?? OutCubic, Step = step, Done = done, Owner = owner });
            step(0);
        }

        public static void Cancel(object owner)
        {
            for (int i = Active.Count - 1; i >= 0; i--) if (Active[i].Owner == owner) Active.RemoveAt(i);
        }

        public static void Update()
        {
            float now = Now;
            Finished.Clear();
            for (int i = 0; i < Active.Count; i++)
            {
                var t = Active[i];
                float k = Mathf.Clamp01((now - t.Start - t.Delay) / t.Duration);
                if (now - t.Start < t.Delay) continue;
                try { t.Step(t.Ease(k)); } catch (Exception e) { Debug.LogException(e); k = 1; }
                if (k >= 1) Finished.Add(t);
            }
            foreach (var t in Finished)
            {
                Active.Remove(t);
                try { t.Done?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
            }
        }

        public static void Clear() { Active.Clear(); }

        // ---- easings
        public static float Linear(float t) { return t; }
        public static float OutCubic(float t) { float u = 1 - t; return 1 - u * u * u; }
        public static float OutQuint(float t) { float u = 1 - t; return 1 - u * u * u * u * u; }
        public static float OutExpo(float t) { return t >= 1 ? 1 : 1 - Mathf.Pow(2, -10 * t); }
        public static float InOutCubic(float t) { return t < 0.5f ? 4 * t * t * t : 1 - Mathf.Pow(-2 * t + 2, 3) / 2; }
        public static float OutBack(float t) { const float c1 = 1.4f, c3 = c1 + 1; return 1 + c3 * Mathf.Pow(t - 1, 3) + c1 * Mathf.Pow(t - 1, 2); }
        public static float Spring(float t) { return 1 - Mathf.Exp(-6.5f * t) * Mathf.Cos(9f * t); }

        // ---- common animations

        public static void FadeIn(VisualElement e, float duration = 0.22f, float delay = 0)
        {
            e.style.opacity = 0;
            To(duration, k => e.style.opacity = k, OutCubic, null, delay, e);
        }

        public static void SlideIn(VisualElement e, float dx = 60, float duration = 0.32f, float delay = 0)
        {
            if (ReduceMotion) { FadeIn(e, duration, delay); return; }
            e.style.opacity = 0;
            To(duration, k => { e.style.opacity = k; e.style.translate = new Translate(dx * (1 - k), 0); }, OutQuint, null, delay, e);
        }

        /// <summary>Slides up from dy below while fading in (full-screen sheets on Compact). A plain fade under reduce motion.</summary>
        public static void SlideUp(VisualElement e, float dy = 40, float duration = 0.24f, float delay = 0)
        {
            if (ReduceMotion) { FadeIn(e, duration, delay); return; }
            e.style.opacity = 0;
            To(duration, k => { e.style.opacity = Mathf.Clamp01(k * 1.5f); e.style.translate = new Translate(0, dy * (1 - k)); }, OutCubic, () => e.style.translate = new Translate(0, 0), delay, e);
        }

        public static void PopIn(VisualElement e, float duration = 0.35f, float delay = 0)
        {
            if (ReduceMotion) { FadeIn(e, duration, delay); return; }
            e.style.opacity = 0;
            To(duration, k => { e.style.opacity = Mathf.Clamp01(k * 2); float s = Mathf.LerpUnclamped(0.8f, 1f, k); e.style.scale = new Scale(new Vector3(s, s, 1)); }, OutBack, null, delay, e);
        }

        public static void Pulse(VisualElement e, float amount = 0.06f, float duration = 0.35f)
        {
            if (ReduceMotion) return;
            To(duration, k => { float s = 1 + amount * Mathf.Sin(k * Mathf.PI); e.style.scale = new Scale(new Vector3(s, s, 1)); }, Linear, () => e.style.scale = new Scale(Vector3.one), 0, e);
        }

        public static void Shake(VisualElement e, float px = 3, float duration = 0.3f)
        {
            if (ReduceMotion) return;
            To(duration, k => e.style.translate = new Translate(px * Mathf.Sin(k * 40) * (1 - k), 0), Linear, () => e.style.translate = new Translate(0, 0), 0, e);
        }

        /// <summary>Counter roll: 400-900 ms scaled by the log of the change, ease-out expo.</summary>
        public static void Count(Label l, double from, double to, Func<double, string> fmt, object owner = null)
        {
            double change = Math.Abs(to - from);
            float dur = Mathf.Clamp(0.4f + 0.08f * Mathf.Log10((float)change + 1), 0.4f, 0.9f);
            To(dur, k => l.text = fmt(from + (to - from) * k), OutExpo, () => l.text = fmt(to), 0, owner ?? l);
        }
    }
}
