using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// A vector front view of a handset drawn from its design: proportions from W × H, the display
    /// from its diagonal and tier (mono green or colour), the keypad from the input kind, in the shell
    /// colour. Used whenever the 3D thumbnail is not available.
    /// </summary>
    public sealed class ProductSilhouette : Drawn
    {
        public Design Design;
        public Color Shell = Theme.Shells[0];
        public float Glow = 1;   // screen brightness 0..1 (power-on pulse)

        public ProductSilhouette(Design d, Color shell)
        {
            Design = d; Shell = shell;
            pickingMode = PickingMode.Ignore;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Design == null) return;
            float aspect = (float)(Design.W / Math.Max(1, Design.H));
            float h = r.height * 0.86f, w = h * aspect;
            if (w > r.width * 0.9f) { w = r.width * 0.9f; h = w / aspect; }
            var body = new Rect(r.center.x - w / 2, r.yMin + (r.height - h) / 2 - r.height * 0.02f, w, h);
            float mm = w / (float)Design.W;   // pixels per millimetre

            // shadow
            p.fillColor = new Color(0, 0, 0, 0.35f);
            p.BeginPath();
            p.Arc(new Vector2(body.center.x, body.yMax + h * 0.035f), w * 0.42f, 0, 360);
            p.Fill();
            // antenna stub for the first radios
            if (Design.RadioTier <= 1)
            {
                var ant = new Rect(body.xMax - w * 0.28f, body.yMin - h * 0.07f, w * 0.13f, h * 0.1f);
                FillRoundRect(p, ant, ant.width * 0.45f, Color.Lerp(Shell, Color.black, 0.45f));
            }
            // body with a lit edge
            FillRoundRect(p, body, w * 0.2f, Color.Lerp(Shell, Color.black, 0.35f));
            var inner = new Rect(body.xMin + 1.2f, body.yMin + 1.2f, body.width - 2.4f, body.height - 2.4f);
            FillRoundRect(p, inner, w * 0.19f, Shell);
            StrokeRoundRect(p, inner, w * 0.19f, new Color(1, 1, 1, 0.16f), 1);
            p.strokeColor = new Color(1, 1, 1, 0.22f); p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(inner.xMin + 2, inner.yMin + w * 0.22f));
            p.LineTo(new Vector2(inner.xMin + 2, inner.yMax - w * 0.3f));
            p.Stroke();

            // speaker slot
            float slotW = w * 0.28f;
            FillRoundRect(p, new Rect(body.center.x - slotW / 2, body.yMin + h * 0.055f, slotW, Mathf.Max(2, h * 0.012f)), 2, new Color(0, 0, 0, 0.45f));

            // display
            float sw = (float)Bench.ScreenWidthMm(Design.Diagonal) * mm;
            float sh = (float)Bench.ScreenHeightMm(Design.Diagonal) * mm;
            sw = Mathf.Min(sw, w * 0.82f); sh = Mathf.Min(sh, h * 0.5f);
            var bezel = new Rect(body.center.x - sw / 2 - w * 0.06f, body.yMin + h * 0.1f, sw + w * 0.12f, sh + h * 0.05f);
            FillRoundRect(p, bezel, w * 0.07f, new Color(0.04f, 0.05f, 0.06f, 1));
            var scr = new Rect(body.center.x - sw / 2, bezel.yMin + h * 0.025f, sw, sh);
            bool mono = Design.DisplayTier < 3;
            var lcd = mono ? Color.Lerp(Theme.Hex(0x2A3A24), Theme.Hex(0x9DB58A), 0.55f * Glow) : Color.Lerp(Theme.Hex(0x0D1630), Theme.Hex(0x3A6FD8), 0.75f * Glow);
            FillRoundRect(p, scr, 2, lcd);
            // a few LCD lines: signal bars, a clock, the company glyph
            var ink = mono ? new Color(0.08f, 0.12f, 0.07f, 0.75f) : new Color(1, 1, 1, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                float bh = sh * 0.05f * (i + 1);
                FillRoundRect(p, new Rect(scr.xMin + sw * (0.07f + i * 0.06f), scr.yMin + sh * 0.25f - bh, sw * 0.035f, bh), 0.5f, ink);
            }
            FillRoundRect(p, new Rect(scr.center.x - sw * 0.22f, scr.center.y - sh * 0.06f, sw * 0.44f, sh * 0.12f), 1, ink);
            FillRoundRect(p, new Rect(scr.center.x - sw * 0.14f, scr.center.y + sh * 0.16f, sw * 0.28f, sh * 0.04f), 1, new Color(ink.r, ink.g, ink.b, ink.a * 0.6f));

            // navigation pad and keys
            float keyTop = bezel.yMax + h * 0.035f;
            float navR = w * 0.12f;
            var navC = new Vector2(body.center.x, keyTop + navR);
            var key = Color.Lerp(Shell, Color.white, 0.18f);
            var keyEdge = new Color(0, 0, 0, 0.35f);
            Circle(p, navC, navR, keyEdge);
            Circle(p, navC, navR - 1.2f, key);
            Circle(p, navC, navR * 0.42f, Color.Lerp(Shell, Color.black, 0.15f));
            FillRoundRect(p, new Rect(body.xMin + w * 0.1f, navC.y - h * 0.012f, w * 0.18f, h * 0.03f), 2, key);
            FillRoundRect(p, new Rect(body.xMax - w * 0.28f, navC.y - h * 0.012f, w * 0.18f, h * 0.03f), 2, key);

            int rows = Design.Input == (int)InputKind.FullKeypad ? 4 : Design.Input == (int)InputKind.CompactKeypad ? 3 : 0;
            if (rows > 0)
            {
                float top = navC.y + navR + h * 0.03f;
                float avail = body.yMax - h * 0.06f - top;
                float kh = Mathf.Min(avail / rows * 0.72f, h * 0.05f);
                float kw = w * 0.2f;
                float gapY = rows > 1 ? (avail - kh * rows) / (rows - 1) : 0;
                gapY = Mathf.Min(gapY, kh * 0.7f);
                for (int rr = 0; rr < rows; rr++)
                    for (int c = 0; c < 3; c++)
                    {
                        float x = body.center.x + (c - 1) * w * 0.26f - kw / 2;
                        float y = top + rr * (kh + gapY);
                        FillRoundRect(p, new Rect(x, y, kw, kh), kh * 0.45f, key);
                    }
            }
            else
            {
                // slider: a seam where the keypad hides
                Line(p, new Vector2(body.xMin + w * 0.06f, navC.y + navR + h * 0.06f), new Vector2(body.xMax - w * 0.06f, navC.y + navR + h * 0.06f), new Color(0, 0, 0, 0.4f), 1.5f);
            }
        }
    }

    /// <summary>The product's 3D still when the renderer provides one, else the vector silhouette.</summary>
    public static class ProductThumb
    {
        public static VisualElement Make(Design d, float w, float h)
        {
            var host = new VisualElement();
            host.style.width = w; host.style.height = h; host.style.flexShrink = 0;
            host.pickingMode = PickingMode.Ignore;
            var shell = Theme.Shells[Mathf.Clamp(d.ShellColor, 0, Theme.Shells.Length - 1)];
            // DevicePreview keeps its own cache (and destroys old stills), so ask it every time
            Texture2D tex = null;
            try { tex = GameApp.I != null && GameApp.I.Preview != null ? GameApp.I.Preview.Thumbnail(d, shell, h > 100 ? 256 : 128) : null; }
            catch (Exception) { tex = null; }
            if (tex != null)
            {
                var img = new VisualElement();
                img.style.flexGrow = 1;
                img.style.backgroundImage = Background.FromTexture2D(tex);
                img.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
                host.Add(img);
            }
            else
            {
                var sil = new ProductSilhouette(d, shell);
                sil.style.flexGrow = 1;
                host.Add(sil);
            }
            return host;
        }
    }

    /// <summary>
    /// Stock runway: weeks of stock from now (solid), each incoming batch as a diamond at its arrival
    /// week extending the runway, and red gaps where the shelf will be empty.
    /// </summary>
    public sealed class ProductStockRunway : Drawn
    {
        public double Stock, WeeklyRate;
        public readonly List<KeyValuePair<double, int>> Incoming = new List<KeyValuePair<double, int>>(); // (weeks from now, units)
        public float Horizon = 16;
        public float Reveal = 1;

        public ProductStockRunway() { style.height = 22; pickingMode = PickingMode.Position; }

        public void Animate() { Tween.To(0.6f, k => { Reveal = k; Redraw(); }, Tween.OutCubic, null, 0, this); }

        /// <summary>Segments of shelf coverage: (start week, end week) and gap flags.</summary>
        public List<Vector3> Segments()
        {
            var segs = new List<Vector3>();   // x start, y end, z 1 = stock, 0 = gap
            double rate = Math.Max(1, WeeklyRate);
            double end = Stock / rate;
            if (end > 0) segs.Add(new Vector3(0, (float)end, 1));
            var inc = new List<KeyValuePair<double, int>>(Incoming);
            inc.Sort((a, b) => a.Key.CompareTo(b.Key));
            foreach (var b in inc)
            {
                double s = Math.Max(b.Key, end);
                if (b.Key > end + 0.05) segs.Add(new Vector3((float)end, (float)b.Key, 0));
                double e = s + b.Value / rate;
                segs.Add(new Vector3((float)s, (float)e, 1));
                end = e;
            }
            return segs;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var track = new Rect(r.xMin, r.center.y - 5, r.width, 10);
            FillRoundRect(p, track, 5, Theme.Hairline);
            float X(double wk) { return r.xMin + r.width * Mathf.Clamp01((float)(wk / Horizon)) * Reveal; }
            double rate = Math.Max(1, WeeklyRate);
            double wos = Stock / rate;
            var col = wos < 2 ? Theme.Red : wos < 4 ? Theme.Warn : Theme.Teal;
            foreach (var s in Segments())
            {
                float a = X(s.x), b = X(s.y);
                if (b - a < 1) continue;
                if (s.z > 0.5f) FillRoundRect(p, new Rect(a, track.yMin, b - a, track.height), 5, Stock > 0 && s.x < 0.01f ? col : new Color(Theme.Teal.r, Theme.Teal.g, Theme.Teal.b, 0.55f));
                else
                {
                    // the empty shelf: red hatching
                    for (float x = a; x < b; x += 5) Line(p, new Vector2(x, track.yMax), new Vector2(Mathf.Min(b, x + 4), track.yMin), new Color(Theme.Red.r, Theme.Red.g, Theme.Red.b, 0.8f), 1.5f);
                }
            }
            foreach (var b in Incoming)
            {
                float x = Mathf.Clamp(X(b.Key), r.xMin + 6, r.xMax - 6);
                p.fillColor = Theme.Amber;
                p.BeginPath();
                p.MoveTo(new Vector2(x, r.center.y - 9)); p.LineTo(new Vector2(x + 6, r.center.y)); p.LineTo(new Vector2(x, r.center.y + 9)); p.LineTo(new Vector2(x - 6, r.center.y));
                p.ClosePath(); p.Fill();
            }
            // lead-time tick: the week a reorder placed now would land
            for (int w = 4; w < Horizon; w += 4) Line(p, new Vector2(X(w), track.yMax + 3), new Vector2(X(w), track.yMax + 6), Theme.TextFaint, 1);
        }
    }

    /// <summary>The saturating marketing curve p_mkt(M) with the current spend marked (§7.4).</summary>
    public sealed class ProductMarketingCurve : Drawn
    {
        public double Demand = 10000, Spend, Max = 40000;

        public ProductMarketingCurve() { style.height = 64; pickingMode = PickingMode.Position; }

        protected override void Draw(Painter2D p, Rect r)
        {
            Line(p, new Vector2(r.xMin, r.yMax - 1), new Vector2(r.xMax, r.yMax - 1), Theme.Hairline, 1);
            Vector2 P(double m) { return new Vector2(r.xMin + r.width * (float)(m / Max), r.yMax - 2 - (r.height - 6) * (float)(ProductsMath.PMkt(m, Demand) / 0.04)); }
            // ceiling
            for (float x = r.xMin; x < r.xMax; x += 8) Line(p, new Vector2(x, r.yMin + 4), new Vector2(Mathf.Min(r.xMax, x + 4), r.yMin + 4), Theme.TextFaint, 1);
            p.fillColor = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.10f);
            p.BeginPath(); p.MoveTo(new Vector2(r.xMin, r.yMax - 1));
            for (int i = 0; i <= 48; i++) p.LineTo(P(Max * i / 48.0));
            p.LineTo(new Vector2(r.xMax, r.yMax - 1)); p.ClosePath(); p.Fill();
            p.strokeColor = Theme.Amber; p.lineWidth = 2; p.lineJoin = LineJoin.Round;
            p.BeginPath(); p.MoveTo(P(0));
            for (int i = 1; i <= 48; i++) p.LineTo(P(Max * i / 48.0));
            p.Stroke();
            var c = P(Math.Min(Spend, Max));
            Line(p, new Vector2(c.x, r.yMax - 1), c, new Color(1, 1, 1, 0.35f), 1);
            Circle(p, c, 5, Theme.Text);
            Circle(p, c, 3, Theme.Amber);
        }
    }

    /// <summary>
    /// The demand-vs-price curve (§13.2 LAUNCH): weekly units at the launch awareness, a dimmer curve
    /// after 13 weeks of word of mouth, band shading and boundaries, rival price pins and a draggable
    /// price dot. Labels are child elements placed in percent so they track the plot.
    /// </summary>
    public sealed class ProductPriceCurve : Drawn
    {
        public double PMin = 40, PMax = 500;
        public double[] Prices = new double[0], Units = new double[0], Units13 = new double[0];
        public double[] BandLo = new double[0];          // band boundaries in price
        public double Price;
        public double UnitCost;
        public struct Pin { public double Price; public Color Color; public string Name; }
        public readonly List<Pin> Pins = new List<Pin>();
        public Action<double> OnPrice;
        public float Reveal = 1;
        private double _yMax = 1;
        private readonly VisualElement _labels;
        private bool _drag;

        public ProductPriceCurve()
        {
            style.height = 240;
            _labels = new VisualElement { pickingMode = PickingMode.Ignore };
            _labels.style.position = Position.Absolute;
            _labels.style.left = 0; _labels.style.right = 0; _labels.style.top = 0; _labels.style.bottom = 0;
            Add(_labels);
            RegisterCallback<PointerDownEvent>(e => { _drag = true; this.CapturePointer(e.pointerId); Pick(e.localPosition.x); });
            RegisterCallback<PointerMoveEvent>(e => { if (_drag) Pick(e.localPosition.x); });
            RegisterCallback<PointerUpEvent>(e => { _drag = false; this.ReleasePointer(e.pointerId); });
        }

        private void Pick(float x)
        {
            double t = Mathf.Clamp01(x / Mathf.Max(1, contentRect.width));
            double price = PMin + (PMax - PMin) * t;
            price = Math.Round(price);
            if (price > 20) price = Math.Floor(price / 5) * 5 + 4;   // shelf prices end in 4 or 9
            OnPrice?.Invoke(Math.Max(PMin, Math.Min(PMax, price)));
        }

        public void SetData(double[] prices, double[] units, double[] units13)
        {
            Prices = prices; Units = units; Units13 = units13;
            // scale to the prices that make money: demand far below cost is huge and squashed the useful part flat
            double from = UnitCost > 0 ? UnitCost / (1 - Defs.ChannelCut) : 0;
            if (prices.Length > 0 && from > prices[prices.Length - 1] * 0.8) from = 0;
            _yMax = 1;
            for (int i = 0; i < prices.Length; i++)
            {
                if (prices[i] < from) continue;
                if (i < units13.Length) _yMax = Math.Max(_yMax, units13[i]);
                if (i < units.Length) _yMax = Math.Max(_yMax, units[i]);
            }
            _yMax = NiceCeil(_yMax * 1.1);
            BuildLabels();
            Redraw();
        }

        public static double NiceCeil(double v)
        {
            if (v <= 0) return 1;
            double mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
            double n = v / mag;
            double nice = n <= 1 ? 1 : n <= 1.5 ? 1.5 : n <= 2 ? 2 : n <= 2.5 ? 2.5 : n <= 3 ? 3 : n <= 4 ? 4 : n <= 5 ? 5 : n <= 6 ? 6 : n <= 8 ? 8 : 10;
            return nice * mag;
        }

        /// <summary>How many grid steps give round labels for a NiceCeil maximum (50k: five of 10k, not four of 12.5k).</summary>
        public static int Divisions(double max)
        {
            if (max <= 0) return 4;
            double n = max / Math.Pow(10, Math.Floor(Math.Log10(max) + 1e-9));
            return n < 1.2 ? 5 : n < 1.8 ? 3 : n < 2.2 ? 4 : n < 2.8 ? 5 : n < 3.5 ? 3 : n < 4.5 ? 4 : n < 5.5 ? 5 : n < 6.5 ? 3 : 4;
        }

        private float FX(double price) { return (float)((price - PMin) / (PMax - PMin)); }

        private void BuildLabels()
        {
            _labels.Clear();
            int dv = Divisions(_yMax);
            for (int i = 0; i <= dv; i++)
            {
                double u = _yMax * i / dv;
                var l = Kit.Display(Game.Units(u), Theme.FsTiny, Theme.TextFaint);
                l.style.position = Position.Absolute;
                l.style.right = 4; l.style.bottom = Length.Percent(100f * i / dv);   // right: demand is high at the cheap (left) end
                if (i == 0) continue;
                _labels.Add(l);
            }
            double span = PMax - PMin;
            double step = span > 400 ? 100 : span > 140 ? 50 : span > 60 ? 20 : 10;
            // narrow plots (phones): at least ~64 u between price labels
            float pw = contentRect.width > 10 ? contentRect.width : (Layout.Wide ? 900 : 520);
            while ((PMax - PMin) / step > Math.Max(2, pw / 64)) step *= 2;
            for (double pr = Math.Ceiling(PMin / step) * step; pr <= PMax; pr += step)
            {
                var l = Kit.Display("$" + pr.ToString("0"), Theme.FsTiny, Theme.TextFaint);
                l.style.position = Position.Absolute;
                l.style.left = Length.Percent(FX(pr) * 100); l.style.bottom = -18;
                l.style.translate = new Translate(Length.Percent(-50), 0);
                _labels.Add(l);
            }
            // rival names: pins closer than ~4% of the width stack upward instead of printing over each other
            var placedX = new List<float>();
            var placedLevel = new List<int>();
            var sorted = new List<Pin>(Pins);
            sorted.Sort((a, b) => a.Price.CompareTo(b.Price));
            foreach (var pin in sorted)
            {
                if (pin.Price < PMin || pin.Price > PMax) continue;
                float fx = FX(pin.Price);
                int level = 0;
                for (bool clash = true; clash && level < 4;)
                {
                    clash = false;
                    for (int i = 0; i < placedX.Count; i++)
                        if (placedLevel[i] == level && Mathf.Abs(placedX[i] - fx) < Mathf.Max(0.04f, 44f / pw)) { clash = true; level++; break; }
                }
                placedX.Add(fx); placedLevel.Add(level);
                var l = Kit.Display(pin.Name, Theme.FsTiny, pin.Color);
                l.style.position = Position.Absolute;
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.left = Length.Percent(fx * 100); l.style.bottom = 24 + (Theme.T.FsTiny + 5) * level;   // one text line per level
                l.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.75f);   // the curves pass behind the names
                l.style.paddingLeft = l.style.paddingRight = 2; Kit.Radius(l, 3);
                l.style.translate = new Translate(Length.Percent(-50), 0);
                _labels.Add(l);
            }
            for (int b = 0; b < BandLo.Length; b++)
            {
                double lo = b < BandLo.Length ? BandLo[b] : 0;
                double hi = b + 1 < BandLo.Length ? BandLo[b + 1] : PMax;
                double mid = (Math.Max(lo, PMin) + Math.Min(hi, PMax)) / 2;
                var l = Kit.Caps(Defs.BandNames[b], Theme.TextDim);
                l.style.position = Position.Absolute;
                l.style.left = Length.Percent(FX(mid) * 100); l.style.top = 6;
                l.style.translate = new Translate(Length.Percent(-50), 0);
                _labels.Add(l);
            }
            foreach (var c in _labels.Children()) c.pickingMode = PickingMode.Ignore;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            float X(double price) { return r.xMin + r.width * FX(price); }
            float Y(double u) { return r.yMax - r.height * (float)(u / _yMax); }
            // band shading
            for (int b = 0; b < BandLo.Length; b++)
            {
                double lo = b < BandLo.Length ? Math.Max(PMin, BandLo[b]) : PMin;
                double hi = b + 1 < BandLo.Length ? Math.Min(PMax, BandLo[b + 1]) : PMax;
                if (hi <= lo) continue;
                p.fillColor = b % 2 == 0 ? new Color(1, 1, 1, 0.025f) : new Color(1, 1, 1, 0.0f);
                p.BeginPath(); p.MoveTo(new Vector2(X(lo), r.yMin)); p.LineTo(new Vector2(X(hi), r.yMin)); p.LineTo(new Vector2(X(hi), r.yMax)); p.LineTo(new Vector2(X(lo), r.yMax)); p.ClosePath(); p.Fill();
                if (b > 0) for (float y = r.yMin; y < r.yMax; y += 8) Line(p, new Vector2(X(lo), y), new Vector2(X(lo), Mathf.Min(r.yMax, y + 4)), Theme.TextFaint, 1);
            }
            int dv = Divisions(_yMax);
            for (int i = 1; i <= dv; i++) Line(p, new Vector2(r.xMin, Y(_yMax * i / dv)), new Vector2(r.xMax, Y(_yMax * i / dv)), new Color(1, 1, 1, 0.04f), 1);
            Line(p, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), Theme.Hairline, 1);
            // below cost: every unit loses money
            if (UnitCost > 0)
            {
                double breakeven = UnitCost / (1 - Defs.ChannelCut);
                if (breakeven > PMin)
                {
                    float bx = X(Math.Min(PMax, breakeven));
                    p.fillColor = new Color(Theme.Red.r, Theme.Red.g, Theme.Red.b, 0.08f);
                    p.BeginPath(); p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(bx, r.yMin)); p.LineTo(new Vector2(bx, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax)); p.ClosePath(); p.Fill();
                }
            }
            int n = Mathf.Max(2, Mathf.CeilToInt(Prices.Length * Reveal));
            if (Prices.Length >= 2)
            {
                Series(p, Units13, Theme.TextDim, false, n, X, Y, 1.5f);
                Series(p, Units, Theme.Amber, true, n, X, Y, 2.5f);
            }
            // rival pins
            foreach (var pin in Pins)
            {
                if (pin.Price < PMin || pin.Price > PMax) continue;
                float x = X(pin.Price);
                Line(p, new Vector2(x, r.yMax), new Vector2(x, r.yMax - 14), pin.Color, 2);
                Circle(p, new Vector2(x, r.yMax - 16), 4, pin.Color);
            }
            // the price dot
            if (Prices.Length >= 2)
            {
                double u = Math.Min(_yMax, Interp(Units, Price));
                var c = new Vector2(X(Price), Y(u));
                for (float y = c.y; y < r.yMax; y += 6) Line(p, new Vector2(c.x, y), new Vector2(c.x, Mathf.Min(r.yMax, y + 3)), Theme.Amber, 1);
                Circle(p, c, 11, new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.22f));
                Circle(p, c, 7, Theme.Amber);
                Circle(p, c, 3, Theme.Ink);
            }
        }

        private void Series(Painter2D p, double[] ys, Color c, bool area, int n, Func<double, float> X, Func<double, float> Y, float w)
        {
            if (ys.Length < 2) return;
            n = Mathf.Min(n, ys.Length);
            if (area)
            {
                p.fillColor = new Color(c.r, c.g, c.b, 0.12f);
                p.BeginPath(); p.MoveTo(new Vector2(X(Prices[0]), Y(0)));
                for (int i = 0; i < n; i++)
                {
                    if (i > 0 && (ys[i - 1] > _yMax) != (ys[i] > _yMax)) p.LineTo(new Vector2(CrossX(ys, i, X), Y(_yMax)));
                    p.LineTo(new Vector2(X(Prices[i]), Y(Math.Min(_yMax, ys[i]))));
                }
                p.LineTo(new Vector2(X(Prices[n - 1]), Y(0))); p.ClosePath(); p.Fill();
            }
            p.strokeColor = c; p.lineWidth = w; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            // the line leaves through the top of the plot where demand is off the scale
            p.BeginPath();
            bool pen = ys[0] <= _yMax;
            if (pen) p.MoveTo(new Vector2(X(Prices[0]), Y(ys[0])));
            for (int i = 1; i < n; i++)
            {
                bool inside = ys[i] <= _yMax;
                if (inside)
                {
                    if (!pen) p.MoveTo(new Vector2(CrossX(ys, i, X), Y(_yMax)));
                    p.LineTo(new Vector2(X(Prices[i]), Y(ys[i])));
                }
                else if (pen) p.LineTo(new Vector2(CrossX(ys, i, X), Y(_yMax)));
                pen = inside;
            }
            p.Stroke();
        }

        /// <summary>Where the segment ending at sample i crosses the top of the scale.</summary>
        private float CrossX(double[] ys, int i, Func<double, float> X)
        {
            double t = (_yMax - ys[i - 1]) / (ys[i] - ys[i - 1]);
            return X(Prices[i - 1] + (Prices[i] - Prices[i - 1]) * t);
        }

        public double Interp(double[] ys, double price)
        {
            if (Prices.Length == 0) return 0;
            if (price <= Prices[0]) return ys[0];
            for (int i = 1; i < Prices.Length; i++)
                if (price <= Prices[i])
                {
                    double t = (price - Prices[i - 1]) / Math.Max(1e-6, Prices[i] - Prices[i - 1]);
                    return ys[i - 1] + (ys[i] - ys[i - 1]) * t;
                }
            return ys[ys.Length - 1];
        }
    }

    /// <summary>
    /// The batch bet as a forecast fan (§9): cumulative units over 26 weeks at the 10th, 50th and 90th
    /// percentile, the stock line (what you will have had to sell) and the break-even line.
    /// </summary>
    public sealed class ProductFanChart : Drawn
    {
        public double[] P10 = new double[0], P50 = new double[0], P90 = new double[0];
        public double StockLine, BreakEven, Before;   // Before: stock and batches already coming
        public int StartOffset;                         // weeks before the first sale (arrival)
        public float Reveal = 1;
        private double _yMax = 1;
        private readonly VisualElement _labels;

        public ProductFanChart()
        {
            style.height = 260;
            pickingMode = PickingMode.Position;
            _labels = new VisualElement { pickingMode = PickingMode.Ignore };
            _labels.style.position = Position.Absolute;
            _labels.style.left = 0; _labels.style.right = 0; _labels.style.top = 0; _labels.style.bottom = 0;
            Add(_labels);
        }

        public void Animate() { Tween.To(0.6f, k => { Reveal = k; Redraw(); }, Tween.OutCubic, null, 0, this); }

        public void SetData(double[] p10, double[] p50, double[] p90, double stock, double breakEven, double before, int startOffset)
        {
            P10 = p10; P50 = p50; P90 = p90; StockLine = stock; BreakEven = breakEven; Before = before; StartOffset = startOffset;
            double top = Math.Max(stock, breakEven);
            foreach (var v in p90) top = Math.Max(top, v);
            _yMax = ProductPriceCurve.NiceCeil(top * 1.08);
            _labels.Clear();
            int dv = ProductPriceCurve.Divisions(_yMax);
            for (int i = 1; i <= dv; i++)
            {
                var l = Kit.Display(Game.Units(_yMax * i / dv), Theme.FsTiny, Theme.TextFaint);
                l.style.position = Position.Absolute; l.style.left = 4; l.style.bottom = Length.Percent(100f * i / dv);
                _labels.Add(l);
            }
            int n = Math.Max(1, p50.Length);
            int wstep = Layout.Wide || contentRect.width > 520 ? 4 : 8;   // fewer week labels on a phone
            for (int w = 0; w <= n; w += wstep)
            {
                var l = Kit.Display(w == 0 ? "now" : "+" + w + " wk", Theme.FsTiny, Theme.TextFaint);
                l.style.position = Position.Absolute; l.style.left = Length.Percent(100f * w / n); l.style.bottom = -18;
                l.style.translate = new Translate(Length.Percent(w == 0 ? 0 : -50), 0);
                _labels.Add(l);
            }
            foreach (var c in _labels.Children()) c.pickingMode = PickingMode.Ignore;
            Redraw();
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            int n = P50.Length;
            if (n < 2) return;
            float X(int i) { return r.xMin + r.width * (i + 1) / n; }
            float Y(double u) { return r.yMax - r.height * (float)(u / _yMax); }
            int dv = ProductPriceCurve.Divisions(_yMax);
            for (int i = 1; i <= dv; i++) Line(p, new Vector2(r.xMin, Y(_yMax * i / dv)), new Vector2(r.xMax, Y(_yMax * i / dv)), new Color(1, 1, 1, 0.04f), 1);
            Line(p, new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), Theme.Hairline, 1);
            if (StartOffset > 0)
            {
                float ax = r.xMin + r.width * Mathf.Min(1, StartOffset / (float)n);
                p.fillColor = new Color(1, 1, 1, 0.03f);
                p.BeginPath(); p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(ax, r.yMin)); p.LineTo(new Vector2(ax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax)); p.ClosePath(); p.Fill();
            }
            int shown = Mathf.Clamp(Mathf.CeilToInt(n * Reveal), 2, n);
            // the fan: 10..90 band, then the median
            p.fillColor = new Color(Theme.Teal.r, Theme.Teal.g, Theme.Teal.b, 0.16f);
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, Y(0)));
            for (int i = 0; i < shown; i++) p.LineTo(new Vector2(X(i), Y(P90[i])));
            for (int i = shown - 1; i >= 0; i--) p.LineTo(new Vector2(X(i), Y(P10[i])));
            p.ClosePath(); p.Fill();
            Curve(p, P10, shown, X, Y, new Color(Theme.Teal.r, Theme.Teal.g, Theme.Teal.b, 0.5f), 1, r);
            Curve(p, P90, shown, X, Y, new Color(Theme.Teal.r, Theme.Teal.g, Theme.Teal.b, 0.5f), 1, r);
            Curve(p, P50, shown, X, Y, Theme.Teal, 2.5f, r);

            // break-even (dashed red) and stock (solid amber)
            if (BreakEven > 0 && BreakEven <= _yMax)
            {
                float y = Y(BreakEven);
                for (float x = r.xMin; x < r.xMax; x += 10) Line(p, new Vector2(x, y), new Vector2(Mathf.Min(r.xMax, x + 5), y), Theme.Red, 1.5f);
            }
            if (StockLine > 0 && StockLine <= _yMax)
            {
                float y = Y(StockLine);
                Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), Theme.Amber, 2);
                if (Before > 0 && Before <= _yMax)
                {
                    float yb = Y(Before);
                    for (float x = r.xMin; x < r.xMax; x += 6) Line(p, new Vector2(x, yb), new Vector2(Mathf.Min(r.xMax, x + 2), yb), new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.5f), 1);
                }
                // where the median sells through the stock
                for (int i = 0; i < shown; i++)
                    if (P50[i] >= StockLine) { Circle(p, new Vector2(X(i), y), 6, Theme.Amber); Circle(p, new Vector2(X(i), y), 3, Theme.Ink); break; }
            }
        }

        private static void Curve(Painter2D p, double[] ys, int n, Func<int, float> X, Func<double, float> Y, Color c, float w, Rect r)
        {
            p.strokeColor = c; p.lineWidth = w; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(new Vector2(r.xMin, Y(0)));
            for (int i = 0; i < n; i++) p.LineTo(new Vector2(X(i), Y(ys[i])));
            p.Stroke();
        }
    }

    /// <summary>
    /// The focus-group glow (§8.5): a 1–10 rating scale with the estimate as a soft glow of ±w, the
    /// rating colours underneath, and the Expo hit line at 8.0.
    /// </summary>
    public sealed class ProductFocusGlow : Drawn
    {
        public double Mid = 5.5, Width = 1.5;
        public float Shown = 1;   // tweened width multiplier

        public ProductFocusGlow() { style.height = 46; pickingMode = PickingMode.Position; }

        public void Set(double mid, double width, bool animate)
        {
            double fromMid = Mid, fromW = Width;
            if (!animate) { Mid = mid; Width = width; Redraw(); return; }
            Tween.To(0.5f, k => { Mid = fromMid + (mid - fromMid) * k; Width = fromW + (width - fromW) * k; Redraw(); }, Tween.OutCubic, null, 0, this);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            float X(double v) { return r.xMin + r.width * (float)((v - 1) / 9.0); }
            var track = new Rect(r.xMin, r.center.y - 4, r.width, 8);
            // colour ramp underneath
            for (int i = 0; i < 36; i++)
            {
                double v0 = 1 + 9.0 * i / 36, v1 = 1 + 9.0 * (i + 1) / 36;
                var c = Theme.RatingColor(v0);
                p.fillColor = new Color(c.r, c.g, c.b, 0.25f);
                p.BeginPath(); p.MoveTo(new Vector2(X(v0), track.yMin)); p.LineTo(new Vector2(X(v1) + 0.5f, track.yMin)); p.LineTo(new Vector2(X(v1) + 0.5f, track.yMax)); p.LineTo(new Vector2(X(v0), track.yMax)); p.ClosePath(); p.Fill();
            }
            for (int v = 1; v <= 10; v++) Line(p, new Vector2(X(v), track.yMax + 2), new Vector2(X(v), track.yMax + 6), Theme.TextFaint, 1);
            // the glow: stacked translucent capsules, widest faintest
            var gc = Theme.RatingColor(Mid);
            for (int i = 6; i >= 1; i--)
            {
                float f = i / 6f;
                double lo = Math.Max(1, Mid - Width * f), hi = Math.Min(10, Mid + Width * f);
                float h = 10 + 18 * (1 - f);
                var rr = new Rect(X(lo), r.center.y - h / 2, Mathf.Max(4, X(hi) - X(lo)), h);
                FillRoundRect(p, rr, h / 2, new Color(gc.r, gc.g, gc.b, 0.07f + 0.05f * (1 - f)));
            }
            float mx = X(Mid);
            Line(p, new Vector2(mx, r.yMin + 2), new Vector2(mx, r.yMax - 2), Theme.Text, 2);
            // Expo hit line
            float ex = X(Defs.ExpoHitLine);
            for (float y = r.yMin; y < r.yMax; y += 6) Line(p, new Vector2(ex, y), new Vector2(ex, Mathf.Min(r.yMax, y + 3)), new Color(1f, 0.84f, 0.4f, 0.7f), 1);
        }
    }

    /// <summary>Helpers shared by the product views.</summary>
    public static class ProductsUi
    {
        public static VisualElement KV(string label, Label value, Func<string> tip = null)
        {
            var c = Kit.Col(2);
            c.Add(Kit.Caps(label));
            c.Add(value);
            if (tip != null) Kit.Tip(c, tip);
            return c;
        }

        public static Label Num(string text, int size = Theme.Fs, Color? color = null) { return Kit.Display(text, size, color ?? Theme.Text, true); }

        /// <summary>A colour key for a chart line.</summary>
        public static VisualElement Key(Color c, string text)
        {
            var r = Kit.Row(6);
            var sw = new VisualElement();
            sw.style.width = 14; sw.style.height = 3; sw.style.backgroundColor = c;
            r.Add(sw);
            r.Add(Kit.Dim(text, Theme.FsTiny));
            r.pickingMode = PickingMode.Ignore;
            return r;
        }

        public static Color StageColor(int stage)
        {
            switch ((ProductStage)stage)
            {
                case ProductStage.Prototyping: return Theme.Blue;
                case ProductStage.Ready: return Theme.Amber;
                case ProductStage.OnSale: return Theme.Lime;
                case ProductStage.Clearance: return Theme.Warn;
                default: return Theme.TextFaint;
            }
        }

        public static string StageName(int stage)
        {
            switch ((ProductStage)stage)
            {
                case ProductStage.Prototyping: return "Prototyping";
                case ProductStage.Ready: return "Ready";
                case ProductStage.OnSale: return "On sale";
                case ProductStage.Clearance: return "Clearance";
                default: return "Discontinued";
            }
        }

        /// <summary>A toggle chip (rush, options) that calls back with its new state.</summary>
        public static VisualElement Toggle(string label, bool value, Action<bool> set, Func<string> tip = null)
        {
            var row = Kit.Row(10);
            row.AddToClassList("df-row");
            row.style.paddingLeft = row.style.paddingRight = 8;
            row.style.paddingTop = row.style.paddingBottom = 4;
            Kit.Hit(row);
            row.style.minHeight = Theme.T.MinTarget;
            bool v = value;
            var box = new VisualElement();
            box.style.width = 38; box.style.height = 22; Kit.Radius(box, 11);
            var knob = Kit.Dot(Theme.Text, 16);
            knob.style.position = Position.Absolute; knob.style.top = 3;
            box.Add(knob);
            void Paint(bool anim)
            {
                box.style.backgroundColor = v ? Theme.Amber : Theme.Hairline;
                float to = v ? 19 : 3;
                if (!anim) knob.style.left = to;
                else { float from = v ? 3 : 19; Tween.To(0.18f, k => knob.style.left = Mathf.Lerp(from, to, k), Tween.OutCubic, null, 0, knob); }
                knob.style.backgroundColor = v ? Theme.Ink : Theme.Text;
            }
            Paint(false);
            row.Add(box);
            row.Add(Kit.Text(label, Theme.FsSmall));
            row.RegisterCallback<ClickEvent>(_ => { if (Kit.ConsumeSwallow(row)) return; v = !v; Sfx.Click(); Kit.Haptic(); Paint(true); set(v); });
            if (tip != null) Kit.Tip(row, tip);
            return row;
        }

        public static void SetEnabled(Button b, bool on) { b.SetEnabled(on); }

        /// <summary>
        /// A wrapping row. Kit.Row puts its gap before every child but the first, so a wrapped line starts indented; here
        /// the gap trails each child (all but the last), and every line starts flush left.
        /// </summary>
        public static VisualElement Flow(float gap, float lineGap = 0)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.flexWrap = Wrap.Wrap;
            e.style.alignItems = Align.Center;
            float g = Theme.Sp(gap), lg = Theme.Sp(lineGap);
            e.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                for (int i = 0; i < e.childCount; i++)
                {
                    e[i].style.marginRight = i == e.childCount - 1 ? 0 : g;
                    if (lg > 0) e[i].style.marginBottom = lg;
                }
            });
            return e;
        }

        /// <summary>
        /// The action button Shell.OpenSheet made for `text` (in the Compact sheet header or the card's action row), so a
        /// sheet can relabel or disable its commit button. Null if there is none.
        /// </summary>
        public static Button SheetButton(VisualElement card, string text)
        {
            if (card == null) return null;
            Button found = null;
            card.Query<Button>().ForEach(b => { if (found == null && b.text == text) found = b; });
            return found;
        }

        /// <summary>True when a sheet opened now would be full screen and too short for its two-column layout (use tabs).</summary>
        public static bool TabbedSheet(App.Shell shell, float width)
        {
            if (!shell.IsSheet(width)) return false;
            if (Layout.Compact) return true;
            return Layout.Safe.height - 48 - Theme.T.SheetHeader < 600;
        }

        /// <summary>A pane switcher for tabbed sheets: a Kit.Tabs bar whose labels can be renamed, and panes shown one at a time.</summary>
        public sealed class Panes
        {
            public readonly VisualElement Bar;
            public readonly VisualElement Host;
            private readonly List<VisualElement> _panes = new List<VisualElement>();
            private readonly string[] _names;
            public int Current { get; private set; }

            public Panes(string[] names, int selected = 0)
            {
                _names = names;
                Current = selected;
                Bar = new VisualElement();
                Bar.style.flexShrink = 0;
                Bar.style.marginBottom = Theme.T.Gap;
                Host = new VisualElement();
                Host.style.flexGrow = 1;
                Rebuild();
            }

            private void Rebuild()
            {
                Bar.Clear();
                var tabs = Kit.Tabs(_names, Current, Select);
                tabs.name = "sheet-tabs";
                // a bar wider than the space (floor phones, long tab labels) scrolls sideways
                var sv = new ScrollView(ScrollViewMode.Horizontal);
                sv.AddToClassList("df-scroll");
                sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                sv.style.flexShrink = 1;
                sv.Add(tabs);
                Bar.Add(sv);
                _tabs = tabs;
            }

            private VisualElement _tabs;

            /// <summary>Selects a pane from code and moves the tab highlight with it.</summary>
            public void SelectTab(int i)
            {
                Select(i);
                if (_tabs == null) return;
                for (int k = 0; k < _tabs.childCount; k++) _tabs[k].EnableInClassList("df-tab--active", k == Current);
            }

            /// <summary>The Kit.Tabs row (its children are the tab labels).</summary>
            public VisualElement TabsRow { get { return _tabs; } }

            public VisualElement Add(VisualElement pane)
            {
                pane.style.display = _panes.Count == Current ? DisplayStyle.Flex : DisplayStyle.None;
                _panes.Add(pane);
                Host.Add(pane);
                return pane;
            }

            public void Select(int i)
            {
                Current = Mathf.Clamp(i, 0, _panes.Count - 1);
                for (int k = 0; k < _panes.Count; k++) _panes[k].style.display = k == Current ? DisplayStyle.Flex : DisplayStyle.None;
                if (Current < _panes.Count) Tween.FadeIn(_panes[Current], 0.16f);
            }

            /// <summary>Renames a tab (e.g. "Event: Garage demo"), keeping the selection.</summary>
            public void Rename(int i, string text)
            {
                if (i < 0 || i >= _names.Length || _names[i] == text) return;
                _names[i] = text;
                if (_tabs != null && i < _tabs.childCount && _tabs[i] is Label) ((Label)_tabs[i]).text = text;
            }
        }

        /// <summary>A small confirm dialog for irreversible product actions.</summary>
        public static void Confirm(App.Shell shell, string title, string body, string yes, Action onYes, bool danger = true)
        {
            // a short confirm on every class (LAYOUT §4.9): centred card, danger only as the commit
            shell.Alert(title, body, yes, onYes, "Cancel", danger);
        }
    }
}
