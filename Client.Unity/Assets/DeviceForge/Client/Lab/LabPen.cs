using System;
using UnityEngine;

namespace DeviceForge.Client.Lab
{
    /// <summary>
    /// The drawing surface the lab art is written against, in scene units (a 1200 x 900 canvas).
    /// The Unity side maps it onto Painter2D (<see cref="PainterPen"/>); keeping the art behind this
    /// interface lets it be previewed outside Unity.
    /// </summary>
    public interface ILabPen
    {
        void Begin();
        void MoveTo(float x, float y);
        void LineTo(float x, float y);
        void CurveTo(float c1x, float c1y, float c2x, float c2y, float x, float y);
        void QuadTo(float cx, float cy, float x, float y);
        void Close();
        void Fill(Color c, bool evenOdd = false);
        void Stroke(Color c, float width, bool round = true);
    }

    /// <summary>
    /// Sketch helpers on top of a pen: polygons, rounded rects, ellipses, banded gradients and soft
    /// glows. Gradients are built from bands and rings of plain fills so they look the same on every
    /// renderer (no gradient textures, nothing to leak between fills).
    /// </summary>
    public sealed class Sk
    {
        public ILabPen P;
        public Sk(ILabPen p) { P = p; }

        // ---------------------------------------------------------------- colour

        public static Color Hex(uint rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }
        public static Color Mix(Color a, Color b, float t) { return Color.Lerp(a, b, Mathf.Clamp01(t)); }
        public static Color Shade(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }
        public static Color Lift(Color c, float t) { return Color.Lerp(c, new Color(1, 1, 1, c.a), t); }

        // ---------------------------------------------------------------- paths

        public void Poly(Color c, params float[] xy)
        {
            if (xy.Length < 6) return;
            P.Begin();
            P.MoveTo(xy[0], xy[1]);
            for (int i = 2; i + 1 < xy.Length; i += 2) P.LineTo(xy[i], xy[i + 1]);
            P.Close();
            P.Fill(c);
        }

        public void PolyStroke(Color c, float w, bool closed, params float[] xy)
        {
            if (xy.Length < 4) return;
            P.Begin();
            P.MoveTo(xy[0], xy[1]);
            for (int i = 2; i + 1 < xy.Length; i += 2) P.LineTo(xy[i], xy[i + 1]);
            if (closed) P.Close();
            P.Stroke(c, w);
        }

        public void Line(float x1, float y1, float x2, float y2, Color c, float w, bool round = true)
        {
            P.Begin(); P.MoveTo(x1, y1); P.LineTo(x2, y2); P.Stroke(c, w, round);
        }

        public void Curve(float x1, float y1, float c1x, float c1y, float c2x, float c2y, float x2, float y2, Color c, float w)
        {
            P.Begin(); P.MoveTo(x1, y1); P.CurveTo(c1x, c1y, c2x, c2y, x2, y2); P.Stroke(c, w);
        }

        public void Rect(float x, float y, float w, float h, Color c)
        {
            if (w <= 0 || h <= 0) return;
            Poly(c, x, y, x + w, y, x + w, y + h, x, y + h);
        }

        private void RRPath(float x, float y, float w, float h, float r)
        {
            r = Mathf.Max(0, Mathf.Min(r, Mathf.Min(w, h) / 2));
            const float k = 0.5523f;
            P.Begin();
            P.MoveTo(x + r, y);
            P.LineTo(x + w - r, y);
            P.CurveTo(x + w - r + r * k, y, x + w, y + r - r * k, x + w, y + r);
            P.LineTo(x + w, y + h - r);
            P.CurveTo(x + w, y + h - r + r * k, x + w - r + r * k, y + h, x + w - r, y + h);
            P.LineTo(x + r, y + h);
            P.CurveTo(x + r - r * k, y + h, x, y + h - r + r * k, x, y + h - r);
            P.LineTo(x, y + r);
            P.CurveTo(x, y + r - r * k, x + r - r * k, y, x + r, y);
            P.Close();
        }

        public void RRect(float x, float y, float w, float h, float r, Color c)
        {
            if (w <= 0 || h <= 0) return;
            RRPath(x, y, w, h, r);
            P.Fill(c);
        }

        public void RRectStroke(float x, float y, float w, float h, float r, Color c, float lw)
        {
            if (w <= 0 || h <= 0) return;
            RRPath(x, y, w, h, r);
            P.Stroke(c, lw);
        }

        private void EllPath(float cx, float cy, float rx, float ry)
        {
            const float k = 0.5523f;
            P.Begin();
            P.MoveTo(cx + rx, cy);
            P.CurveTo(cx + rx, cy + ry * k, cx + rx * k, cy + ry, cx, cy + ry);
            P.CurveTo(cx - rx * k, cy + ry, cx - rx, cy + ry * k, cx - rx, cy);
            P.CurveTo(cx - rx, cy - ry * k, cx - rx * k, cy - ry, cx, cy - ry);
            P.CurveTo(cx + rx * k, cy - ry, cx + rx, cy - ry * k, cx + rx, cy);
            P.Close();
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color c)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            EllPath(cx, cy, rx, ry);
            P.Fill(c);
        }

        public void EllipseStroke(float cx, float cy, float rx, float ry, Color c, float w)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            EllPath(cx, cy, rx, ry);
            P.Stroke(c, w);
        }

        public void Circle(float cx, float cy, float r, Color c) { Ellipse(cx, cy, r, r, c); }

        /// <summary>An ellipse rotated by <paramref name="angle"/> radians (rx along the rotated x axis).</summary>
        public void EllipseRot(float cx, float cy, float rx, float ry, float angle, Color c, bool stroke = false, float w = 1)
        {
            if (rx <= 0.05f || ry <= 0.05f) return;
            const float k = 0.5523f;
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            float[] lx = { rx, rx, rx * k, 0, -rx * k, -rx, -rx, -rx, -rx * k, 0, rx * k, rx, rx };
            float[] ly = { 0, ry * k, ry, ry, ry, ry * k, 0, -ry * k, -ry, -ry, -ry, -ry * k, 0 };
            float X(int i) { return cx + lx[i] * cs - ly[i] * sn; }
            float Y(int i) { return cy + lx[i] * sn + ly[i] * cs; }
            P.Begin();
            P.MoveTo(X(0), Y(0));
            for (int i = 1; i + 2 < 13; i += 3) P.CurveTo(X(i), Y(i), X(i + 1), Y(i + 1), X(i + 2), Y(i + 2));
            P.Close();
            if (stroke) P.Stroke(c, w); else P.Fill(c);
        }

        // ---------------------------------------------------------------- gradients

        /// <summary>
        /// A quad (TL, TR, BR, BL) filled with a gradient from c0 to c1, top to bottom (or left to right
        /// when <paramref name="horizontal"/>). Bands overlap by a hair so no seams show.
        /// </summary>
        public void QuadGrad(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy, Color c0, Color c1, int bands = 16, bool horizontal = false, float ease = 1f)
        {
            bands = Mathf.Max(1, bands);
            for (int i = 0; i < bands; i++)
            {
                float t0 = (float)i / bands, t1 = Mathf.Min(1f, (float)(i + 1) / bands + 0.6f / bands);
                float tm = (i + 0.5f) / bands;
                var col = Color.Lerp(c0, c1, ease == 1f ? tm : Mathf.Pow(tm, ease));
                if (!horizontal)
                {
                    // left edge a->d, right edge b->c
                    Poly(col,
                        Mathf.Lerp(ax, dx, t0), Mathf.Lerp(ay, dy, t0),
                        Mathf.Lerp(bx, cx, t0), Mathf.Lerp(by, cy, t0),
                        Mathf.Lerp(bx, cx, t1), Mathf.Lerp(by, cy, t1),
                        Mathf.Lerp(ax, dx, t1), Mathf.Lerp(ay, dy, t1));
                }
                else
                {
                    // top edge a->b, bottom edge d->c
                    Poly(col,
                        Mathf.Lerp(ax, bx, t0), Mathf.Lerp(ay, by, t0),
                        Mathf.Lerp(ax, bx, t1), Mathf.Lerp(ay, by, t1),
                        Mathf.Lerp(dx, cx, t1), Mathf.Lerp(dy, cy, t1),
                        Mathf.Lerp(dx, cx, t0), Mathf.Lerp(dy, cy, t0));
                }
            }
        }

        public void RectGrad(float x, float y, float w, float h, Color c0, Color c1, int bands = 16, bool horizontal = false, float ease = 1f)
        {
            if (w <= 0 || h <= 0) return;
            QuadGrad(x, y, x + w, y, x + w, y + h, x, y + h, c0, c1, bands, horizontal, ease);
        }

        /// <summary>A soft radial glow: stacked ellipses whose alpha sums to c.a at the centre and fades to 0 at the rim.</summary>
        public void Glow(float cx, float cy, float rx, float ry, Color c, int rings = 14, float falloff = 1.6f)
        {
            if (c.a <= 0.001f || rx <= 0.5f || ry <= 0.5f) return;
            rings = Mathf.Max(2, rings);
            float a = 1f - Mathf.Pow(1f - Mathf.Clamp01(c.a), 1f / rings);
            for (int i = 0; i < rings; i++)
            {
                float f = Mathf.Pow(1f - (float)i / rings, 1f / falloff);
                Ellipse(cx, cy, rx * f, ry * f, A(c, a));
            }
        }

        /// <summary>Darkens toward the edges of a rectangle: nested even-odd frames.</summary>
        public void Vignette(float x, float y, float w, float h, float depth, Color c, int rings = 12)
        {
            float a = 1f - Mathf.Pow(1f - Mathf.Clamp01(c.a), 1f / rings);
            for (int i = 0; i < rings; i++)
            {
                float d = depth * (i + 1) / rings;
                float r = d * 1.4f;
                P.Begin();
                P.MoveTo(x, y); P.LineTo(x + w, y); P.LineTo(x + w, y + h); P.LineTo(x, y + h); P.Close();
                // inner rounded rect (hole)
                float ix = x + d, iy = y + d, iw = w - 2 * d, ih = h - 2 * d;
                if (iw <= 2 || ih <= 2) break;
                r = Mathf.Min(r, Mathf.Min(iw, ih) / 2);
                const float k = 0.5523f;
                P.MoveTo(ix + r, iy);
                P.LineTo(ix + iw - r, iy);
                P.CurveTo(ix + iw - r + r * k, iy, ix + iw, iy + r - r * k, ix + iw, iy + r);
                P.LineTo(ix + iw, iy + ih - r);
                P.CurveTo(ix + iw, iy + ih - r + r * k, ix + iw - r + r * k, iy + ih, ix + iw - r, iy + ih);
                P.LineTo(ix + r, iy + ih);
                P.CurveTo(ix + r - r * k, iy + ih, ix, iy + ih - r + r * k, ix, iy + ih - r);
                P.LineTo(ix, iy + r);
                P.CurveTo(ix, iy + r - r * k, ix + r - r * k, iy, ix + r, iy);
                P.Close();
                P.Fill(A(c, a), true);
            }
        }

        // ---------------------------------------------------------------- deterministic noise

        public static float Hash(int n)
        {
            unchecked
            {
                uint x = (uint)n * 747796405u + 2891336453u;
                x = ((x >> (int)((x >> 28) + 4u)) ^ x) * 277803737u;
                x = (x >> 22) ^ x;
                return (x & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
