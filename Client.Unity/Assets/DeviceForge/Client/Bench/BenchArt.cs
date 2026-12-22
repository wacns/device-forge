using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Painter2D pieces shared by the board, the parts bin and the gauges (§14.4).</summary>
    public static class BenchArt
    {
        public static readonly Color Package = Theme.Hex(0x16191E);
        public static readonly Color PackageTop = Theme.Hex(0x22272F);
        public static readonly Color Pin = Theme.Hex(0xB9C0C8);
        public static readonly Color Substrate = Theme.BoardGreen;
        public static readonly Color SubstrateDark = Theme.Hex(0x183024);
        public static readonly Color CellLine = Theme.Hex(0x2F5A45);

        /// <summary>A part's colour: the same as its block in the 3D x-ray, so the two views read as one object.</summary>
        public static Color PartAccent(PartKind k) { return DeviceRig.PartColor((int)k); }

        public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        public static void Rect(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        public static void Dashed(Painter2D p, Vector2 a, Vector2 b, Color c, float w, float dash = 6, float gap = 4)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.5f) return;
            Vector2 dir = (b - a) / len;
            p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Butt;
            for (float t = 0; t < len; t += dash + gap)
            {
                p.BeginPath();
                p.MoveTo(a + dir * t);
                p.LineTo(a + dir * Mathf.Min(len, t + dash));
                p.Stroke();
            }
        }

        public static void DashedRect(Painter2D p, Rect r, Color c, float w, float dash = 6, float gap = 4)
        {
            Dashed(p, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), c, w, dash, gap);
            Dashed(p, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), c, w, dash, gap);
        }

        /// <summary>Diagonal hatching inside a square-ish cell (dead space, §5.5 rule 11).</summary>
        public static void Hatch(Painter2D p, Rect r, Color c, float step = 7, float w = 1.2f)
        {
            p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Butt;
            float sw = r.width, sh = r.height;
            for (float k = step; k < sw + sh; k += step)
            {
                float u0 = Mathf.Max(0, k - sh), u1 = Mathf.Min(sw, k);
                if (u1 <= u0) continue;
                p.BeginPath();
                p.MoveTo(new Vector2(r.xMin + u0, r.yMax - (k - u0)));
                p.LineTo(new Vector2(r.xMin + u1, r.yMax - (k - u1)));
                p.Stroke();
            }
        }

        /// <summary>A soft glow line: three strokes, wide and faint to thin and bright.</summary>
        public static void Glow(Painter2D p, Vector2 a, Vector2 b, Color c, float strength = 1)
        {
            p.lineCap = LineCap.Round;
            float[] widths = { 14, 8, 3 };
            float[] alphas = { 0.12f, 0.28f, 0.95f };
            for (int i = 0; i < 3; i++)
            {
                p.strokeColor = A(c, alphas[i] * strength);
                p.lineWidth = widths[i];
                p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
            }
        }

        /// <summary>A chip package: dark body, lit top edge, silver pins on its long sides, an accent rule.</summary>
        public static void PartPackage(Painter2D p, Rect r, PartKind k, float alpha = 1)
        {
            float rad = Mathf.Min(6, r.width * 0.12f);
            var accent = PartAccent(k);
            // pins
            float pinLen = Mathf.Clamp(r.width * 0.06f, 2, 4);
            bool horizontalPins = r.width >= r.height;
            p.fillColor = A(Pin, 0.55f * alpha);
            if (horizontalPins)
            {
                for (float x = r.xMin + 8; x < r.xMax - 6; x += 7)
                {
                    Rect(p, new Rect(x, r.yMin - pinLen + 1, 3, pinLen), A(Pin, 0.55f * alpha));
                    Rect(p, new Rect(x, r.yMax - 1, 3, pinLen), A(Pin, 0.55f * alpha));
                }
            }
            else
            {
                for (float y = r.yMin + 8; y < r.yMax - 6; y += 7)
                {
                    Rect(p, new Rect(r.xMin - pinLen + 1, y, pinLen, 3), A(Pin, 0.55f * alpha));
                    Rect(p, new Rect(r.xMax - 1, y, pinLen, 3), A(Pin, 0.55f * alpha));
                }
            }
            // drop shadow
            Drawn.FillRoundRect(p, new Rect(r.x + 2, r.y + 3, r.width, r.height), rad, new Color(0, 0, 0, 0.35f * alpha));
            Drawn.FillRoundRect(p, r, rad, A(Package, alpha));
            // key light from the upper left
            Drawn.FillRoundRect(p, new Rect(r.x + 1, r.y + 1, r.width - 2, r.height * 0.42f), rad, A(PackageTop, alpha));
            Drawn.FillRoundRect(p, new Rect(r.x + 1, r.y + r.height * 0.30f, r.width - 2, r.height * 0.70f - 1), rad, A(Package, alpha));
            Drawn.StrokeRoundRect(p, r, rad, A(Theme.Hex(0x3A424E), alpha), 1);
            // accent rule along the top and pin-1 dot
            p.strokeColor = A(accent, 0.9f * alpha); p.lineWidth = 2; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(new Vector2(r.xMin + rad, r.yMin + 1.5f)); p.LineTo(new Vector2(r.xMax - rad, r.yMin + 1.5f)); p.Stroke();
            Drawn.Circle(p, new Vector2(r.xMin + 7, r.yMax - 7), 2, A(Theme.TextFaint, alpha));
        }

        /// <summary>Each part's glyph, drawn in a square inside r.</summary>
        public static void Glyph(Painter2D p, PartKind k, Rect r, Color c)
        {
            float s = Mathf.Min(r.width, r.height);
            var o = new Vector2(r.center.x - s / 2, r.center.y - s / 2);
            float u = s / 24f;
            Vector2 P(float x, float y) { return o + new Vector2(x * u, y * u); }
            p.strokeColor = c; p.fillColor = c; p.lineWidth = Mathf.Max(1.2f, 1.6f * u); p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            switch (k)
            {
                case PartKind.Soc:
                    p.BeginPath(); p.MoveTo(P(6, 6)); p.LineTo(P(18, 6)); p.LineTo(P(18, 18)); p.LineTo(P(6, 18)); p.ClosePath(); p.Stroke();
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) Drawn.Circle(p, P(9 + 3 * i, 9 + 3 * j), 0.9f * u, c);
                    break;
                case PartKind.Radio:
                    p.BeginPath(); p.MoveTo(P(12, 20)); p.LineTo(P(12, 9)); p.Stroke();
                    Drawn.Circle(p, P(12, 8), 1.6f * u, c);
                    p.BeginPath(); p.Arc(P(12, 8), 5 * u, -150, -30); p.Stroke();
                    p.BeginPath(); p.Arc(P(12, 8), 9 * u, -150, -30); p.Stroke();
                    break;
                case PartKind.Audio:
                    p.BeginPath(); p.Arc(P(12, 12), 7.5f * u, 0, 360); p.Stroke();
                    p.BeginPath(); p.Arc(P(12, 12), 3.5f * u, 0, 360); p.Stroke();
                    Drawn.Circle(p, P(12, 12), 1.1f * u, c);
                    break;
                case PartKind.Vibration:
                    p.BeginPath(); p.Arc(P(12, 12), 5.5f * u, 0, 360); p.Stroke();
                    p.BeginPath(); p.Arc(P(12, 12), 5.5f * u, 200, 340); p.ClosePath(); p.Fill();
                    p.BeginPath(); p.Arc(P(12, 12), 9.5f * u, 30, 70); p.Stroke();
                    p.BeginPath(); p.Arc(P(12, 12), 9.5f * u, 210, 250); p.Stroke();
                    break;
                case PartKind.IrPort:
                    p.BeginPath(); p.Arc(P(12, 15), 5 * u, 180, 360); p.ClosePath(); p.Fill();
                    p.BeginPath(); p.MoveTo(P(12, 7.5f)); p.LineTo(P(12, 4)); p.Stroke();
                    p.BeginPath(); p.MoveTo(P(6.5f, 9)); p.LineTo(P(4.5f, 7)); p.Stroke();
                    p.BeginPath(); p.MoveTo(P(17.5f, 9)); p.LineTo(P(19.5f, 7)); p.Stroke();
                    p.BeginPath(); p.MoveTo(P(5, 18)); p.LineTo(P(19, 18)); p.Stroke();
                    break;
            }
        }

        /// <summary>A battery block: cells with a charge fill, a terminal nub, a blue outline.</summary>
        public static void Battery(Painter2D p, Rect r, int cw, int ch, float cell, float alpha = 1)
        {
            var blue = Theme.Blue;
            Drawn.FillRoundRect(p, new Rect(r.x + 2, r.y + 3, r.width, r.height), 7, new Color(0, 0, 0, 0.3f * alpha));
            Drawn.FillRoundRect(p, r, 7, A(Theme.Hex(0x14243A), alpha));
            for (int y = 0; y < ch; y++)
                for (int x = 0; x < cw; x++)
                {
                    var c = new Rect(r.x + x * cell + 4, r.y + y * cell + 4, cell - 8, cell - 8);
                    Drawn.FillRoundRect(p, c, 4, A(blue, 0.16f * alpha));
                    float fill = c.height * 0.72f;
                    Drawn.FillRoundRect(p, new Rect(c.x + 2, c.yMax - fill - 2, c.width - 4, fill), 3, A(blue, 0.42f * alpha));
                    Drawn.FillRoundRect(p, new Rect(c.x + 2, c.yMax - fill - 2, c.width - 4, 2), 1, A(Theme.Hex(0x9FC8FF), 0.7f * alpha));
                }
            Drawn.StrokeRoundRect(p, r, 7, A(blue, 0.95f * alpha), 2);
            // terminal nub
            float nw = Mathf.Min(cell * 0.8f, r.width * 0.3f);
            Drawn.FillRoundRect(p, new Rect(r.center.x - nw / 2, r.yMin - 4, nw, 5), 2, A(blue, 0.9f * alpha));
        }

        /// <summary>A battery cell coming alive over the drawn battery: 0 = still dark, flashing as it lights, 1 = as drawn.</summary>
        public static void FloodCell(Painter2D p, Rect r, float k)
        {
            if (k >= 1) return;
            if (k <= 0) { Drawn.FillRoundRect(p, r, 4, Theme.Hex(0x14243A)); return; }
            Drawn.FillRoundRect(p, r, 4, A(Theme.Hex(0xCFE2FF), 0.85f * (1 - k)));
        }

        /// <summary>Pip the multimeter, a tiny mascot glyph for guidance captions (§12.3).</summary>
        public sealed class PipGlyph : Drawn
        {
            public PipGlyph(float size = 28)
            {
                style.width = size; style.height = size; style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
            }

            protected override void Draw(Painter2D p, Rect r)
            {
                float s = Mathf.Min(r.width, r.height) / 24f;
                var o = r.min;
                Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }
                FillRoundRect(p, new Rect(P(4, 2), new Vector2(16 * s, 20 * s)), 3 * s, Theme.Amber);
                FillRoundRect(p, new Rect(P(6.5f, 4.5f), new Vector2(11 * s, 6.5f * s)), 1.5f * s, Theme.Hex(0x2A3A2C));
                // needle display
                Line(p, P(12, 10), P(15, 6.2f), Theme.Lime, 1.2f * s);
                Circle(p, P(12, 16), 2.6f * s, Theme.PaperInk);
                Circle(p, P(12, 16), 1.0f * s, Theme.Amber);
                Circle(p, P(8, 20), 0.9f * s, Theme.PaperInk);
                Circle(p, P(16, 20), 0.9f * s, Theme.Red);
            }
        }

        /// <summary>A part glyph as an element (parts bin, issue rows).</summary>
        public sealed class PartIcon : Drawn
        {
            public PartKind Kind;
            public Color Color;

            public PartIcon(PartKind k, float size, Color c)
            {
                Kind = k; Color = c;
                style.width = size; style.height = size; style.flexShrink = 0;
                pickingMode = PickingMode.Ignore;
            }

            protected override void Draw(Painter2D p, Rect r) { Glyph(p, Kind, r, Color); }
        }
    }
}
