using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>One mechanical-check finding (docs/LAYOUT.md §6.2).</summary>
    public sealed class LayoutViolation
    {
        public string Shot, Rule, Path, Value, Limit;
        public Rect Rect;
    }

    /// <summary>
    /// Walks the visual tree of what is on screen and checks the mechanical layout rules (docs/LAYOUT.md §6):
    ///   R1 target size   every visible, enabled interactive element is at least Layout.MinTarget on both sides
    ///   R3 font size     every visible text is at least 12 u
    ///   R4 safe area     interactive elements and text lie inside Layout.Safe (insets plus the 8 u touch margins)
    ///   R5 off screen    the visible part (clipped by overflow-hidden ancestors and scroll viewports) of any drawn
    ///                    element lies inside the screen. The only rule that fails a smoke run.
    ///   R6 overlap       two interactive elements (neither containing the other) overlap by more than 1 u²;
    ///   R6t              two texts overlap by more than 4 u² (unless one has df-overlap-ok)
    ///   R8 squashed text a text with content whose box collapsed (under 60% of its font size tall): its container shrank
    ///                    to nothing, so the lines are drawn on top of each other and R6t cannot see it
    /// Interactive = class df-hit (Kit adds it), or Button / Slider / Toggle / TextField, or df-btn, df-tab, df-rail-btn,
    /// df-card--hover; df-hit--exempt opts out. Elements inside scroll bars and inside fields are not counted.
    /// </summary>
    public static class LayoutAudit
    {
        public const float Tol = 0.5f;

        private struct Item { public VisualElement E; public Rect Vis; }

        private static readonly HashSet<string> SkipNames = new HashSet<string> { "safe-debug", "bleed", "tip-catcher" };

        /// <summary>Checks the given scopes (subtrees). Returns the findings for one screenshot.</summary>
        public static List<LayoutViolation> Run(string shot, IEnumerable<VisualElement> scopes)
        {
            var hits = new List<Item>();
            var texts = new List<Item>();
            var drawn = new List<Item>();
            var squashed = new List<VisualElement>();
            var canvas = new Rect(0, 0, Layout.Canvas.x, Layout.Canvas.y);
            foreach (var s in scopes)
            {
                if (s == null || s.panel == null) continue;
                float op = 1;
                for (var p = s.hierarchy.parent; p != null; p = p.hierarchy.parent) op *= p.resolvedStyle.opacity;
                var clip = new Rect(-100000, -100000, 200000, 200000);   // the screen itself is not a clip: R5 looks past it
                Walk(s, clip, op, false, hits, texts, drawn, squashed);
            }

            var list = new List<LayoutViolation>();
            var seen = new HashSet<string>();
            Action<string, VisualElement, Rect, string, string> add = (rule, e, r, value, limit) =>
            {
                string path = Path(e);
                if (!seen.Add(rule + "|" + path + "|" + value)) return;
                list.Add(new LayoutViolation { Shot = shot, Rule = rule, Path = path, Rect = r, Value = value, Limit = limit });
            };

            float min = Layout.MinTarget;
            var safe = Layout.Safe;
            foreach (var h in hits)
            {
                var wb = h.E.worldBound;
                if (wb.width < min - Tol || wb.height < min - Tol)
                    add("R1", h.E, wb, F(wb.width) + "x" + F(wb.height), F(min) + "x" + F(min));
                if (!Inside(h.Vis, safe)) add("R4", h.E, h.Vis, RectStr(h.Vis), "safe " + RectStr(safe));
            }
            foreach (var t in texts)
            {
                float fs = t.E.resolvedStyle.fontSize;
                if (fs < 12 - 0.01f) add("R3", t.E, t.Vis, F(fs), "12");
                if (!Inside(t.Vis, safe)) add("R4", t.E, t.Vis, RectStr(t.Vis), "safe " + RectStr(safe));
            }
            foreach (var q in squashed) add("R8", q, q.worldBound, F(q.layout.height) + " tall", F(q.resolvedStyle.fontSize) + " font");
            foreach (var d in drawn)
                if (!Inside(d.Vis, canvas) && !InHand(d.E)) add("R5", d.E, d.Vis, RectStr(d.Vis), "screen " + RectStr(canvas));
            for (int i = 0; i < hits.Count; i++)
                for (int j = i + 1; j < hits.Count; j++)
                {
                    var a = hits[i]; var b = hits[j];
                    float area = Area(Intersect(a.Vis, b.Vis));
                    if (area <= 1f || Related(a.E, b.E) || Overlay(a.E) != Overlay(b.E)) continue;
                    add("R6", a.E, Intersect(a.Vis, b.Vis), F(area) + " u2 with " + Path(b.E), "1 u2");
                }
            for (int i = 0; i < texts.Count; i++)
                for (int j = i + 1; j < texts.Count; j++)
                {
                    var a = texts[i]; var b = texts[j];
                    if (a.E.ClassListContains("df-overlap-ok") || b.E.ClassListContains("df-overlap-ok")) continue;
                    float area = Area(Intersect(a.Vis, b.Vis));
                    if (area <= 4f || Related(a.E, b.E) || Overlay(a.E) != Overlay(b.E)) continue;
                    add("R6t", a.E, Intersect(a.Vis, b.Vis), F(area) + " u2 with " + Path(b.E), "4 u2");
                }
            return list;
        }

        private static void Walk(VisualElement e, Rect clip, float opacity, bool inside, List<Item> hits, List<Item> texts, List<Item> drawn, List<VisualElement> squashed)
        {
            var rs = e.resolvedStyle;
            if (rs.display == DisplayStyle.None) return;
            if (!string.IsNullOrEmpty(e.name) && SkipNames.Contains(e.name)) return;
            opacity *= rs.opacity;
            if (opacity <= 0.05f) return;
            var wb = e.worldBound;
            if (float.IsNaN(wb.width) || float.IsNaN(wb.x)) return;
            var vis = Intersect(wb, clip);
            bool shown = rs.visibility == Visibility.Visible && wb.width > 0.5f && wb.height > 0.5f && vis.width > 0.5f && vis.height > 0.5f;
            if (shown)
            {
                if (!inside && IsHit(e)) hits.Add(new Item { E = e, Vis = vis });
                var te = e as TextElement;
                bool text = te != null && !string.IsNullOrEmpty(te.text) && te.text.Trim().Length > 0;
                if (text) texts.Add(new Item { E = e, Vis = vis });
                if (text || IsHit(e) || rs.backgroundColor.a > 0.05f || e is Drawn || e is Image || rs.backgroundImage.texture != null)
                    drawn.Add(new Item { E = e, Vis = vis });
            }
            var lt = e as TextElement;
            if (!inside && lt != null && rs.visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(lt.text)
                && e.layout.width > 0.5f && e.layout.height < rs.fontSize * 0.6f && clip.Contains(wb.center)) squashed.Add(e);
            bool inner = inside || e is Scroller || e is BaseField<string> || e is BaseField<float> || e is BaseField<int> || e is BaseField<bool>;
            var childClip = rs.overflow == Overflow.Hidden ? Intersect(clip, wb) : clip;
            if (childClip.width <= 0 || childClip.height <= 0) return;
            for (int i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i], childClip, opacity, inner, hits, texts, drawn, squashed);
        }

        public static bool IsHit(VisualElement e)
        {
            if (e.ClassListContains("df-hit--exempt")) return false;
            if (!e.enabledInHierarchy || e.pickingMode == PickingMode.Ignore) return false;
            return e.ClassListContains("df-hit") || e is Button || e is Slider || e is SliderInt || e is Toggle || e is TextField
                || e.ClassListContains("df-btn") || e.ClassListContains("df-tab") || e.ClassListContains("df-rail-btn") || e.ClassListContains("df-card--hover");
        }

        private static readonly HashSet<string> OverlayNames = new HashSet<string> { "pip-layer", "tip", "toast-layer", "wire-strip", "resume-line", "bench-note", "research-drawer", "shelf-callout" };

        /// <summary>The floating layer an element belongs to (Pip, a tip, toasts, the wire strip), or null: layers float over content by design.</summary>
        private static VisualElement Overlay(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (!string.IsNullOrEmpty(p.name) && OverlayNames.Contains(p.name)) return p;
            return null;
        }

        /// <summary>The lesson's pointing hand: its fingertip is on the target, so near the bottom edge the wrist leaves the screen.</summary>
        private static bool InHand(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.name == "lesson-hand") return true;
            return false;
        }

        private static bool Related(VisualElement a, VisualElement b)
        {
            for (var p = a; p != null; p = p.hierarchy.parent) if (p == b) return true;
            for (var p = b; p != null; p = p.hierarchy.parent) if (p == a) return true;
            return false;
        }

        private static bool Inside(Rect r, Rect outer)
        {
            return r.xMin >= outer.xMin - Tol && r.yMin >= outer.yMin - Tol && r.xMax <= outer.xMax + Tol && r.yMax <= outer.yMax + Tol;
        }

        private static Rect Intersect(Rect a, Rect b)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), y0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), y1 = Mathf.Min(a.yMax, b.yMax);
            return x1 > x0 && y1 > y0 ? Rect.MinMaxRect(x0, y0, x1, y1) : new Rect(x0, y0, 0, 0);
        }

        private static float Area(Rect r) { return Mathf.Max(0, r.width) * Mathf.Max(0, r.height); }

        private static string F(float v) { return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); }

        public static string RectStr(Rect r) { return F(r.x) + "," + F(r.y) + " " + F(r.width) + "x" + F(r.height); }

        /// <summary>A short path: up to four ancestors by name or type and first df- class, plus the text of a text element.</summary>
        public static string Path(VisualElement e)
        {
            var parts = new List<string>();
            string anchor = null;
            int n = 0;
            for (var p = e; p != null; p = p.hierarchy.parent, n++)
            {
                bool named = !string.IsNullOrEmpty(p.name) && !p.name.StartsWith("unity-");
                if (named && IsAnchor(p.name)) { anchor = "#" + p.name; break; }
                if (n >= 4) continue;
                string seg;
                if (named) seg = "#" + p.name;
                else
                {
                    seg = p.GetType().Name;
                    foreach (var c in p.GetClasses()) if (c.StartsWith("df-")) { seg += "." + c; break; }
                }
                parts.Insert(0, seg);
            }
            if (n > 4 && anchor != null) parts.Insert(0, "…");
            if (anchor != null && (parts.Count == 0 || parts[0] != anchor)) parts.Insert(0, anchor);
            var sb = new StringBuilder(string.Join("/", parts.ToArray()));
            var te = e as TextElement;
            if (te != null && !string.IsNullOrEmpty(te.text))
            {
                string t = te.text.Replace("\n", " ");
                sb.Append(" \"").Append(t.Length > 28 ? t.Substring(0, 28) + "…" : t).Append('"');
            }
            return sb.ToString();
        }

        private static bool IsAnchor(string name)
        {
            return name.StartsWith("screen-") || name == "topbar" || name == "rail" || name == "sheet" || name == "ticker" || name == "modal-overlay"
                || name == "pip-layer" || name == "toast-layer" || name == "tip";
        }

        public static string Json(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder("\"");
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        public static string ToJson(LayoutViolation v)
        {
            return "{\"shot\": " + Json(v.Shot) + ", \"rule\": " + Json(v.Rule) + ", \"el\": " + Json(v.Path) + ", \"rect\": [" + F(v.Rect.x) + ", " + F(v.Rect.y) + ", " + F(v.Rect.width) + ", " + F(v.Rect.height)
                + "], \"value\": " + Json(v.Value) + ", \"limit\": " + Json(v.Limit) + "}";
        }

        /// <summary>The device the run simulated, as a JSON object.</summary>
        public static string LayoutJson()
        {
            var s = Layout.Safe;
            return "{\"px\": [" + Layout.ScreenPx.x + ", " + Layout.ScreenPx.y + "], \"dpi\": " + F(Layout.Dpi) + ", \"dpiSource\": " + Json(Layout.DpiSource)
                + ", \"form\": " + Json(Layout.Handheld ? "handheld" : "desktop") + ", \"uiScale\": " + Layout.UserScale + ", \"scale\": " + Layout.Scale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                + ", \"canvas\": [" + F(Layout.Canvas.x) + ", " + F(Layout.Canvas.y) + "], \"safe\": [" + F(s.x) + ", " + F(s.y) + ", " + F(s.width) + ", " + F(s.height)
                + "], \"class\": " + Json(Layout.Class.ToString()) + ", \"input\": " + Json(Layout.Touch ? "touch" : "mouse") + ", \"minTarget\": " + F(Layout.MinTarget) + "}";
        }
    }
}
