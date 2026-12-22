using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// Smooth shapes for the finer screens of 2007 and later: lines, rings, petals, and our own round
    /// stroke lettering (drawn from a handful of points a glyph, so it stays sharp at any size and weight).
    /// </summary>
    public sealed partial class PixelCanvas
    {
        public void Line(float x0, float y0, float x1, float y1, float width, Color c, float a = 1f)
        {
            float r = width * 0.5f;
            var p0 = new Vector2(x0, y0); var p1 = new Vector2(x1, y1);
            int ix0 = Mathf.FloorToInt(Mathf.Min(x0, x1) - r) - 1, ix1 = Mathf.CeilToInt(Mathf.Max(x0, x1) + r) + 1;
            int iy0 = Mathf.FloorToInt(Mathf.Min(y0, y1) - r) - 1, iy1 = Mathf.CeilToInt(Mathf.Max(y0, y1) + r) + 1;
            for (int j = Mathf.Max(0, iy0); j <= Mathf.Min(H - 1, iy1); j++)
                for (int i = Mathf.Max(0, ix0); i <= Mathf.Min(W - 1, ix1); i++)
                    Blend(i, j, c, Mathf.Clamp01(0.5f - (SegDist(new Vector2(i + 0.5f, j + 0.5f), p0, p1) - r)) * a);
        }

        public void RingLine(float cx, float cy, float rad, float width, Color c, float a = 1f, float from = 0f, float share = 1f)
        {
            for (int j = Mathf.Max(0, Mathf.FloorToInt(cy - rad - width)); j <= Mathf.Min(H - 1, Mathf.CeilToInt(cy + rad + width)); j++)
                for (int i = Mathf.Max(0, Mathf.FloorToInt(cx - rad - width)); i <= Mathf.Min(W - 1, Mathf.CeilToInt(cx + rad + width)); i++)
                {
                    float dx = i + 0.5f - cx, dy = j + 0.5f - cy;
                    float d = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - rad) - width * 0.5f;
                    if (d > 0.5f) continue;
                    if (share < 1f && Mathf.Repeat(Mathf.Atan2(dx, -dy) / (2 * Mathf.PI) - from, 1f) > share) continue;
                    Blend(i, j, c, Mathf.Clamp01(0.5f - d) * a);
                }
        }

        /// <summary>A soft petal: an ellipse at an angle (degrees), one colour at its foot running to another at its tip.</summary>
        public void Petal(float cx, float cy, float length, float width, float angle, Color foot, Color tip, float a = 1f)
        {
            float rad = angle * Mathf.Deg2Rad, ux = Mathf.Cos(rad), uy = Mathf.Sin(rad);
            float mx = cx + ux * length * 0.5f, my = cy + uy * length * 0.5f, reach = length * 0.5f + 2;
            for (int j = Mathf.Max(0, Mathf.FloorToInt(my - reach)); j <= Mathf.Min(H - 1, Mathf.CeilToInt(my + reach)); j++)
                for (int i = Mathf.Max(0, Mathf.FloorToInt(mx - reach)); i <= Mathf.Min(W - 1, Mathf.CeilToInt(mx + reach)); i++)
                {
                    float dx = i + 0.5f - cx, dy = j + 0.5f - cy;
                    float t = (dx * ux + dy * uy) / length, v = (dy * ux - dx * uy) / (width * 0.5f);
                    if (t <= 0 || t >= 1) continue;
                    float half = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f));
                    float edge = (half - Mathf.Abs(v)) * width * 0.5f;
                    if (edge <= 0) continue;
                    float shade = 0.82f + 0.18f * (1f - Mathf.Abs(v) / Mathf.Max(0.01f, half));
                    var c = Color.Lerp(foot, tip, t) * shade; c.a = 1;
                    Blend(i, j, c, Mathf.Clamp01(edge) * a);
                }
        }

        /// <summary>Fills everything under a wavy horizon with a vertical gradient.</summary>
        public void Hill(float baseY, float amp, float freq, float phase, Color top, Color bottom, float a = 1f)
        {
            for (int i = 0; i < W; i++)
            {
                float u = (float)i / W;
                float y0 = baseY - amp * (0.65f * Mathf.Sin(u * freq + phase) + 0.35f * Mathf.Sin(u * freq * 2.3f + phase * 1.7f));
                for (int j = Mathf.Max(0, Mathf.FloorToInt(y0)); j < H; j++)
                    Blend(i, j, Color.Lerp(top, bottom, (j - y0) / Mathf.Max(1f, H - y0)), Mathf.Clamp01(j + 1 - y0) * a);
            }
        }

        private static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            float dx = b.x - a.x, dy = b.y - a.y, len = dx * dx + dy * dy;
            float t = len < 1e-6f ? 0 : Mathf.Clamp01(((p.x - a.x) * dx + (p.y - a.y) * dy) / len);
            float ex = p.x - a.x - dx * t, ey = p.y - a.y - dy * t;
            return Mathf.Sqrt(ex * ex + ey * ey);
        }

        // ------------------------------------------------------------------ round stroke lettering

        // Points are "xy" on a grid 4 wide and 6 tall, strokes are parted by spaces; "~" rounds a stroke's corners.
        private static readonly Dictionary<char, string> StrokeSource = new Dictionary<char, string>
        {
            { '0', "~0040460600" }, { '1', "112026" }, { '2', "~010040430506 0646" }, { '3', "~00404323 ~23434606" }, { '4', "300444 3036" },
            { '5', "400002 ~02424606" }, { '6', "~400004 ~0343460603" }, { '7', "004016" }, { '8', "~0040430300 ~0343460603" }, { '9', "~0040430300 ~424606" },
            { 'A', "062046 1434" }, { 'B', "0600 ~00404303 ~03434606" }, { 'C', "~414000064645" }, { 'D', "0600 ~00404606" }, { 'E', "40000646 0333" },
            { 'F', "400006 0333" }, { 'G', "~414000064643 4323" }, { 'H', "0006 4046 0343" }, { 'I', "2026" }, { 'J', "~30360604" }, { 'K', "0006 400346" },
            { 'L', "000646" }, { 'M', "0600234046" }, { 'N', "06004640" }, { 'O', "~0040460600" }, { 'P', "0600 ~00404303" }, { 'Q', "~0040460600 3446" },
            { 'R', "0600 ~00404303 2346" }, { 'S', "~4140000343460605" }, { 'T', "0040 2026" }, { 'U', "~00064640" }, { 'V', "002640" },
            { 'W', "0016223640" }, { 'X', "0046 4006" }, { 'Y', "002340 2326" }, { 'Z', "00400646" },
            { ':', "2222 2525" }, { '.', "2626" }, { '-', "1333" }, { '/', "4006" }, { '!', "2024 2626" }, { '\'', "2021" }, { '&', "1333 2224" }, { '*', "2222" }, { '#', "1333" },
        };
        private static readonly Dictionary<char, List<Vector2[]>> Strokes = new Dictionary<char, List<Vector2[]>>();

        private static bool Narrow(char ch) { return ch == 'I' || ch == ':' || ch == '.' || ch == '!' || ch == '\''; }

        private static List<Vector2[]> StrokesOf(char ch)
        {
            List<Vector2[]> list;
            if (Strokes.TryGetValue(ch, out list)) return list;
            list = new List<Vector2[]>();
            string src;
            if (StrokeSource.TryGetValue(ch, out src))
                foreach (var part in src.Split(' '))
                {
                    bool round = part[0] == '~';
                    string t = round ? part.Substring(1) : part;
                    var pts = new List<Vector2>();
                    for (int i = 0; i + 1 < t.Length; i += 2) pts.Add(new Vector2(t[i] - '0', t[i + 1] - '0'));
                    if (round) for (int k = 0; k < 3; k++) pts = Rounded(pts);
                    list.Add(pts.ToArray());
                }
            Strokes[ch] = list;
            return list;
        }

        /// <summary>One pass of corner cutting; an open stroke keeps its two ends, a closed one stays closed.</summary>
        private static List<Vector2> Rounded(List<Vector2> p)
        {
            bool closed = (p[0] - p[p.Count - 1]).magnitude < 0.001f;
            var o = new List<Vector2>();
            if (!closed) o.Add(p[0]);
            for (int i = 0; i + 1 < p.Count; i++)
            {
                if (closed || i > 0) o.Add(Vector2.Lerp(p[i], p[i + 1], 0.25f));
                if (closed || i + 2 < p.Count) o.Add(Vector2.Lerp(p[i], p[i + 1], 0.75f));
            }
            o.Add(closed ? o[0] : p[p.Count - 1]);
            return o;
        }

        /// <summary>Width of a line in the stroke lettering, for a cap height of size pixels.</summary>
        public static float StrokeW(string s, float size)
        {
            float w = 0;
            foreach (char raw in s) { char ch = char.ToUpperInvariant(raw); w += ch == ' ' ? 3f : Narrow(ch) ? 2.2f : 5.6f; }
            return Mathf.Max(0, w - 1.6f) * size / 6f;
        }

        /// <summary>Writes a line: x is the left edge, y the top of the capitals, size the cap height, weight the pen width.</summary>
        public void Stroke(float x, float y, string s, float size, float weight, Color c, float a = 1f)
        {
            float u = size / 6f, r = weight * 0.5f;
            foreach (char raw in s)
            {
                char ch = char.ToUpperInvariant(raw);
                if (ch == ' ') { x += 3f * u; continue; }
                float ox = Narrow(ch) ? x - 1.7f * u : x;
                var strokes = StrokesOf(ch);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(ox - r) - 1), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(ox + 4 * u + r) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(y - r) - 1), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(y + size + r) + 1);
                for (int j = y0; j <= y1; j++)
                    for (int i = x0; i <= x1; i++)
                    {
                        var p = new Vector2((i + 0.5f - ox) / u, (j + 0.5f - y) / u);
                        float best = 99f;
                        for (int k = 0; k < strokes.Count; k++)
                        {
                            var q = strokes[k];
                            for (int m = 0; m + 1 < q.Length; m++) { float d = SegDist(p, q[m], q[m + 1]); if (d < best) best = d; }
                        }
                        Blend(i, j, c, Mathf.Clamp01(0.5f - (best * u - r)) * a);
                    }
                x += (Narrow(ch) ? 2.2f : 5.6f) * u;
            }
        }

        public void StrokeCentered(float cx, float y, string s, float size, float weight, Color c, float a = 1f)
        {
            Stroke(cx - StrokeW(s, size) * 0.5f, y, s, size, weight, c, a);
        }

        /// <summary>Cuts a name to the pixels it may use.</summary>
        public static string StrokeFit(string s, float size, float maxW)
        {
            while (s.Length > 0 && StrokeW(s, size) > maxW) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd();
        }
    }
}
