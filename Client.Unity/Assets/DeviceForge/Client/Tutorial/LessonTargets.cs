using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// Finds the thing a lesson step points at, by element name, wherever it is right now: it may be rebuilt, moved, resized
    /// or scrolled away at any time, so it is looked up again and again. "a|b|c" takes the first one on screen. Things that
    /// are not elements (a socket drawn on the board, a key on the 3D phone) give their rect through <see cref="Rects"/>.
    /// </summary>
    internal static class LessonTargets
    {
        internal struct Hit
        {
            public string Name;
            public VisualElement Element;   // null for a drawn thing
            public Rect World;              // the visible part, in panel coordinates
        }

        /// <summary>Panel rect of a drawn thing, or null while it is not on screen.</summary>
        public static readonly Dictionary<string, Func<Rect?>> Rects = new Dictionary<string, Func<Rect?>>();

        private static readonly Dictionary<string, VisualElement> Known = new Dictionary<string, VisualElement>();
        private static readonly Dictionary<string, float> Missed = new Dictionary<string, float>();
        private static readonly Dictionary<string, float> Scrolled = new Dictionary<string, float>();

        /// <summary>A finger is on the glass: nothing is scrolled under it.</summary>
        public static bool FingerDown;
        /// <summary>The player is free in this step: a target is scrolled to once, then the list is his.</summary>
        public static bool Free;

        /// <summary>Lets a target be scrolled to once more (a tapped goal).</summary>
        public static void ScrollAgain(string names) { foreach (var n in names.Split('|')) Scrolled.Remove(n); }

        public static void Clear() { Known.Clear(); Missed.Clear(); Scrolled.Clear(); }

        public static bool Find(Shell shell, string names, out Hit hit)
        {
            foreach (var n in names.Split('|')) if (FindOne(shell, n, out hit)) return true;
            hit = default(Hit);
            return false;
        }

        private static bool FindOne(Shell shell, string name, out Hit hit)
        {
            hit = new Hit { Name = name };
            var screen = shell.Root.worldBound;
            Func<Rect?> drawn;
            if (Rects.TryGetValue(name, out drawn))
            {
                Rect? r = null;
                try { r = drawn(); } catch (Exception e) { Debug.LogException(e); Rects.Remove(name); }
                if (r.HasValue && Clip(r.Value, screen, out hit.World)) return true;
            }

            VisualElement el;
            if (!Known.TryGetValue(name, out el) || !Usable(el) || !OnTop(shell, el))
            {
                Known.Remove(name);
                float at;
                float now = Time.unscaledTime;
                if (Missed.TryGetValue(name, out at) && now >= at && now - at < 0.08f) return false;   // the whole tree is not searched every frame
                el = null;
                shell.Root.Query(name).ForEach(e => { if (el == null && Usable(e) && OnTop(shell, e)) el = e; });
                if (el == null) { Missed[name] = now; return false; }
                Known[name] = el;
                Missed.Remove(name);
            }
            hit.Element = el;
            return Reveal(el, name, screen, out hit.World);
        }

        /// <summary>The visible part of an element; scrolls it into view when a list hides it.</summary>
        private static bool Reveal(VisualElement el, string name, Rect screen, out Rect world)
        {
            world = el.worldBound;
            for (var p = el.hierarchy.parent; p != null; p = p.hierarchy.parent)
            {
                var sv = p as ScrollView;
                if (sv == null || !sv.contentContainer.Contains(el)) continue;
                var view = sv.contentViewport.worldBound;
                var full = el.worldBound;
                bool inside = Inside(full.xMin, full.xMax, view.xMin, view.xMax) && Inside(full.yMin, full.yMax, view.yMin, view.yMax);
                float at;
                bool before = Scrolled.TryGetValue(name, out at);
                if (!inside && !FingerDown && (!before || (!Free && (Time.unscaledTime - at > 0.5f || Time.unscaledTime < at))))
                {
                    Scrolled[name] = Time.unscaledTime;
                    sv.ScrollTo(el);
                }
                if (!Clip(world, view, out world)) return false;
            }
            return Clip(world, screen, out world);
        }

        /// <summary>On one axis: all of it can be seen, or, when it is larger than the view, it fills the view.</summary>
        private static bool Inside(float a, float b, float from, float to)
        {
            return b - a <= to - from + 2 ? a >= from - 1 && b <= to + 1 : a <= from + 1 && b >= to - 1;
        }

        private static bool Clip(Rect r, Rect by, out Rect result)
        {
            result = Rect.MinMaxRect(Mathf.Max(r.xMin, by.xMin), Mathf.Max(r.yMin, by.yMin), Mathf.Min(r.xMax, by.xMax), Mathf.Min(r.yMax, by.yMax));
            return result.width >= 8 && result.height >= 8;
        }

        /// <summary>On a panel, shown, and with a size.</summary>
        public static bool Usable(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            var wb = e.worldBound;
            if (float.IsNaN(wb.width) || wb.width < 2 || wb.height < 2) return false;
            for (var p = e; p != null; p = p.hierarchy.parent)
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        /// <summary>False when a sheet or set piece covers the element.</summary>
        public static bool OnTop(Shell shell, VisualElement e)
        {
            var top = shell.TopModal;
            return top == null || top == e || top.Contains(e);
        }
    }
}
