using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>Base for Painter2D-drawn elements: subclasses implement Draw(painter, rect).</summary>
    public abstract class Drawn : VisualElement
    {
        protected Drawn()
        {
            generateVisualContent += ctx =>
            {
                var r = contentRect;
                if (r.width <= 1 || r.height <= 1) return;
                Draw(ctx.painter2D, r);
            };
        }

        public void Redraw() { MarkDirtyRepaint(); }

        protected abstract void Draw(Painter2D p, Rect r);

        protected static void RoundRect(Painter2D p, Rect r, float rad)
        {
            rad = Mathf.Min(rad, Mathf.Min(r.width, r.height) / 2);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin + rad, r.yMin));
            p.LineTo(new Vector2(r.xMax - rad, r.yMin));
            p.ArcTo(new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMin + rad), rad);
            p.LineTo(new Vector2(r.xMax, r.yMax - rad));
            p.ArcTo(new Vector2(r.xMax, r.yMax), new Vector2(r.xMax - rad, r.yMax), rad);
            p.LineTo(new Vector2(r.xMin + rad, r.yMax));
            p.ArcTo(new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMax - rad), rad);
            p.LineTo(new Vector2(r.xMin, r.yMin + rad));
            p.ArcTo(new Vector2(r.xMin, r.yMin), new Vector2(r.xMin + rad, r.yMin), rad);
            p.ClosePath();
        }

        public static void FillRoundRect(Painter2D p, Rect r, float rad, Color c)
        {
            p.fillColor = c;
            RoundRect(p, r, rad);
            p.Fill();
        }

        public static void StrokeRoundRect(Painter2D p, Rect r, float rad, Color c, float w)
        {
            p.strokeColor = c; p.lineWidth = w;
            RoundRect(p, r, rad);
            p.Stroke();
        }

        public static void Line(Painter2D p, Vector2 a, Vector2 b, Color c, float w)
        {
            p.strokeColor = c; p.lineWidth = w;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke();
        }

        public static void Circle(Painter2D p, Vector2 c, float r, Color col)
        {
            p.fillColor = col;
            p.BeginPath(); p.Arc(c, r, 0, 360); p.Fill();
        }
    }

    /// <summary>A line chart (sparkline when small) with optional filled area, reference line and draw-in animation.</summary>
    public sealed class LineChart : Drawn
    {
        public readonly List<float> Values = new List<float>();
        public readonly List<float> Values2 = new List<float>();
        public Color Color = Theme.Amber, Color2 = Theme.TextDim;
        public bool Area = true;
        public float? RefLine;            // drawn dashed
        public Color RefColor = Theme.Red;
        public float Min = float.NaN, Max = float.NaN;
        public float Reveal = 1;          // 0..1 draw-in
        public bool Dots;
        public float LineWidth = 2.5f;

        public void Set(IList<float> values, IList<float> values2 = null)
        {
            Values.Clear(); Values.AddRange(values);
            Values2.Clear(); if (values2 != null) Values2.AddRange(values2);
            Redraw();
        }

        public void Animate()
        {
            Tween.To(0.7f, k => { Reveal = k; Redraw(); }, Tween.InOutCubic, null, 0, this);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Values.Count < 2) return;
            float lo = Min, hi = Max;
            if (float.IsNaN(lo) || float.IsNaN(hi))
            {
                float a = float.MaxValue, b = float.MinValue;
                foreach (var v in Values) { a = Mathf.Min(a, v); b = Mathf.Max(b, v); }
                foreach (var v in Values2) { a = Mathf.Min(a, v); b = Mathf.Max(b, v); }
                if (RefLine.HasValue) { a = Mathf.Min(a, RefLine.Value); b = Mathf.Max(b, RefLine.Value); }
                if (float.IsNaN(lo)) lo = a;
                if (float.IsNaN(hi)) hi = b;
            }
            if (hi - lo < 1e-6f) { hi += 1; lo -= 1; }
            float pad = 3;
            Func<int, float, int, Vector2> pt = (i, v, n) => new Vector2(r.xMin + pad + (r.width - 2 * pad) * i / (n - 1), r.yMax - pad - (r.height - 2 * pad) * (v - lo) / (hi - lo));
            int shown = Mathf.Max(2, Mathf.CeilToInt(Values.Count * Reveal));

            if (RefLine.HasValue && RefLine.Value >= lo && RefLine.Value <= hi)
            {
                float y = pt(0, RefLine.Value, 2).y;
                for (float x = r.xMin; x < r.xMax; x += 10) Line(p, new Vector2(x, y), new Vector2(Mathf.Min(x + 5, r.xMax), y), RefColor, 1.5f);
            }
            if (Values2.Count >= 2) DrawSeries(p, r, Values2, Color2, false, lo, hi, pad, Mathf.Max(2, Mathf.CeilToInt(Values2.Count * Reveal)));
            DrawSeries(p, r, Values, Color, Area, lo, hi, pad, shown);
        }

        private void DrawSeries(Painter2D p, Rect r, List<float> vals, Color c, bool area, float lo, float hi, float pad, int shown)
        {
            int n = vals.Count;
            Vector2 P(int i) { return new Vector2(r.xMin + pad + (r.width - 2 * pad) * i / (n - 1), r.yMax - pad - (r.height - 2 * pad) * (vals[i] - lo) / (hi - lo)); }
            if (area)
            {
                p.fillColor = new Color(c.r, c.g, c.b, 0.14f);
                p.BeginPath();
                p.MoveTo(new Vector2(P(0).x, r.yMax));
                for (int i = 0; i < shown; i++) p.LineTo(P(i));
                p.LineTo(new Vector2(P(shown - 1).x, r.yMax));
                p.ClosePath();
                p.Fill();
            }
            p.strokeColor = c; p.lineWidth = LineWidth; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(0));
            for (int i = 1; i < shown; i++) p.LineTo(P(i));
            p.Stroke();
            if (Dots) for (int i = 0; i < shown; i++) Circle(p, P(i), 3, c);
            Circle(p, P(shown - 1), 4, c);
        }
    }

    /// <summary>Vertical bars with per-bar colours (units by product, P&L, histograms).</summary>
    public sealed class BarChart : Drawn
    {
        public readonly List<float> Values = new List<float>();
        public readonly List<Color> Colors = new List<Color>();
        public float Reveal = 1;
        public float Max = float.NaN;

        public void Set(IList<float> v, IList<Color> c = null)
        {
            Values.Clear(); Values.AddRange(v);
            Colors.Clear(); if (c != null) Colors.AddRange(c);
            Redraw();
        }

        public void Animate() { Tween.To(0.7f, k => { Reveal = k; Redraw(); }, Tween.OutCubic, null, 0, this); }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Values.Count == 0) return;
            float hi = Max;
            if (float.IsNaN(hi)) { hi = 0.0001f; foreach (var v in Values) hi = Mathf.Max(hi, Mathf.Abs(v)); }
            float bw = r.width / Values.Count;
            for (int i = 0; i < Values.Count; i++)
            {
                float h = r.height * Mathf.Clamp01(Mathf.Abs(Values[i]) / hi) * Reveal;
                var c = i < Colors.Count ? Colors[i] : Theme.Amber;
                FillRoundRect(p, new Rect(r.xMin + i * bw + bw * 0.15f, r.yMax - h, bw * 0.7f, Mathf.Max(1, h)), 3, c);
            }
        }
    }

    /// <summary>A ring gauge (rating ring, share donut) with a value 0..1.</summary>
    public sealed class Ring : Drawn
    {
        public float Value;
        public Color Color = Theme.Amber;
        public Color Track = Theme.Hairline;
        public float Width = 10;
        public bool GoldRim;

        protected override void Draw(Painter2D p, Rect r)
        {
            var c = r.center;
            float rad = Mathf.Min(r.width, r.height) / 2 - Width / 2 - 1;
            p.lineWidth = Width; p.lineCap = LineCap.Round;
            p.strokeColor = Track;
            p.BeginPath(); p.Arc(c, rad, 0, 360); p.Stroke();
            if (Value > 0.001f)
            {
                p.strokeColor = Color;
                p.BeginPath(); p.Arc(c, rad, -90, -90 + 360 * Mathf.Clamp01(Value)); p.Stroke();
            }
            if (GoldRim)
            {
                p.lineWidth = 2; p.strokeColor = new Color(1f, 0.84f, 0.4f, 0.9f);
                p.BeginPath(); p.Arc(c, rad + Width / 2 + 3, 0, 360); p.Stroke();
            }
        }
    }

    /// <summary>Score-per-price scatter with named dots and the band's median value line (§8.3 shelf view).</summary>
    public sealed class Scatter : Drawn
    {
        public struct Pt { public float X, Y; public Color C; public string Label; public bool Ring; }
        public readonly List<Pt> Points = new List<Pt>();
        public float XMin, XMax, YMin, YMax;
        public float? Slope;   // the median value line: y = Slope * x

        protected override void Draw(Painter2D p, Rect r)
        {
            // grid
            for (int i = 1; i < 4; i++)
            {
                float y = r.yMin + r.height * i / 4, x = r.xMin + r.width * i / 4;
                Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), Theme.Hairline, 1);
                Line(p, new Vector2(x, r.yMin), new Vector2(x, r.yMax), Theme.Hairline, 1);
            }
            Vector2 Map(float x, float y) { return new Vector2(r.xMin + r.width * (x - XMin) / Mathf.Max(1e-6f, XMax - XMin), r.yMax - r.height * (y - YMin) / Mathf.Max(1e-6f, YMax - YMin)); }
            if (Slope.HasValue)
            {
                var a = Map(XMin, Slope.Value * XMin); var b = Map(XMax, Slope.Value * XMax);
                for (float t = 0; t < 1; t += 0.03f) Line(p, Vector2.Lerp(a, b, t), Vector2.Lerp(a, b, Mathf.Min(1, t + 0.015f)), Theme.TextDim, 1.5f);
            }
            foreach (var pt in Points)
            {
                var c = Map(pt.X, pt.Y);
                if (c.x < r.xMin - 4 || c.x > r.xMax + 4 || c.y < r.yMin - 4 || c.y > r.yMax + 4) continue;
                Circle(p, c, pt.Ring ? 8 : 6, pt.C);
                if (pt.Ring) { p.strokeColor = Theme.Text; p.lineWidth = 2; p.BeginPath(); p.Arc(c, 11, 0, 360); p.Stroke(); }
            }
        }
    }

    /// <summary>A stacked horizontal bar of the five axes (the Score index axis stack).</summary>
    public sealed class AxisStack : Drawn
    {
        public readonly float[] Parts = new float[5];
        public float Total = 1;

        protected override void Draw(Painter2D p, Rect r)
        {
            FillRoundRect(p, r, r.height / 2, Theme.Hairline);
            float x = r.xMin;
            for (int k = 0; k < 5; k++)
            {
                float w = r.width * Mathf.Clamp01(Parts[k] / Mathf.Max(0.0001f, Total));
                if (w < 0.5f) continue;
                p.fillColor = Theme.Axis[k];
                p.BeginPath();
                p.MoveTo(new Vector2(x, r.yMin)); p.LineTo(new Vector2(Mathf.Min(r.xMax, x + w), r.yMin));
                p.LineTo(new Vector2(Mathf.Min(r.xMax, x + w), r.yMax)); p.LineTo(new Vector2(x, r.yMax)); p.ClosePath();
                p.Fill();
                x += w;
            }
        }
    }
}
