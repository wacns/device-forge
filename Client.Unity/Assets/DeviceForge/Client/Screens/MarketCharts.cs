using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Small drawing helpers shared by the Market board charts.</summary>
    internal static class MarketDraw
    {
        public static void Dashed(Painter2D p, Vector2 a, Vector2 b, Color c, float w, float dash = 6, float gap = 5)
        {
            float len = Vector2.Distance(a, b);
            if (len < 0.5f) return;
            var dir = (b - a) / len;
            for (float t = 0; t < len; t += dash + gap)
                Drawn.Line(p, a + dir * t, a + dir * Mathf.Min(len, t + dash), c, w);
        }

        public static void FillRect(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        public static void Ring(Painter2D p, Vector2 c, float r, Color col, float w)
        {
            p.strokeColor = col; p.lineWidth = w;
            p.BeginPath(); p.Arc(c, r, 0, 360); p.Stroke();
        }

        /// <summary>About <paramref name="count"/> round tick values covering [lo, hi].</summary>
        public static List<float> NiceTicks(float lo, float hi, int count)
        {
            var list = new List<float>();
            float range = hi - lo;
            if (range <= 0) return list;
            float raw = range / Mathf.Max(1, count);
            float mag = Mathf.Pow(10, Mathf.Floor(Mathf.Log10(raw)));
            float n = raw / mag;
            float step = (n < 1.5f ? 1 : n < 2.25f ? 2 : n < 3.5f ? 2.5f : n < 7.5f ? 5 : 10) * mag;
            for (float v = Mathf.Ceil(lo / step) * step; v <= hi + step * 0.001f; v += step) list.Add(v);
            return list;
        }

        public static Label TinyLabel(Color c, int size = Theme.FsTiny)
        {
            var l = Kit.Display("", size, c);
            l.style.position = Position.Absolute;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }
    }

    /// <summary>
    /// The shelf (§8.3): every product on sale in a band, price across, score up. Dots in owner colours,
    /// the player's ringed, the dashed median value line, the band's price zone and reference price.
    /// Dots slide (with a dashed trail on a price change) and new ones pop in. Hover and click report
    /// the product id; the screen draws the readout.
    /// </summary>
    public sealed class MarketShelfChart : Drawn
    {
        public sealed class Dot
        {
            public int Id;
            public float X, Y;          // data space
            public Vector2 From;        // normalised start (0..1) when HasFrom
            public bool HasFrom, Trail;
            public Color C;
            public bool Player;
            public string Name;
            public Label Tag;
            public int PopIndex;
        }

        public const float PadL = 56, PadR = 22, PadT = 14, PadB = 34;
        public readonly List<Dot> Dots = new List<Dot>();
        public float XMin = 0, XMax = 1, YMin = 0, YMax = 1;
        public float? Slope;            // median value line y = Slope * x (score mode)
        public float? HLine;            // per-axis median (axis mode)
        public string HLineLabel = "";
        public float BandLo = float.NaN, BandHi = float.NaN, RefPrice = float.NaN;
        public string XTitle = "Price", YTitle = "Score";
        public int HoverId = -1, HighlightId = -1;
        public Action<int, Vector2> HoverChanged;
        public Action<int> Clicked;
        /// <summary>
        /// Touch (LAYOUT §4.4): a tap reports every dot within 22 u of the finger (a 44 u hit; dots that close form one
        /// cluster), nearest first, with the nearest dot's position; an empty list means the tap missed (close the callout).
        /// Hover and Clicked are not used then.
        /// </summary>
        public Action<List<int>, Vector2> Tapped;
        /// <summary>Fewer axis ticks on a narrow plot (phones): about one per 110 u across and one per 60 u up.</summary>
        public bool Sparse;

        private float _move = 1, _pop = 99;
        private readonly VisualElement _overlay;
        private readonly List<Label> _xLabels = new List<Label>(), _yLabels = new List<Label>();
        private List<float> _xt = new List<float>(), _yt = new List<float>();
        private readonly Label _xTitle, _yTitle, _lineTag, _refTag;

        public MarketShelfChart()
        {
            style.overflow = Overflow.Hidden;
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0; _overlay.style.right = 0; _overlay.style.top = 0; _overlay.style.bottom = 0;
            _overlay.pickingMode = PickingMode.Ignore;
            Add(_overlay);
            _xTitle = MarketDraw.TinyLabel(Theme.TextDim);
            _yTitle = MarketDraw.TinyLabel(Theme.TextDim);
            _lineTag = MarketDraw.TinyLabel(Theme.TextDim);
            _refTag = MarketDraw.TinyLabel(Theme.TextDim);
            _xTitle.style.letterSpacing = 1.5f; _yTitle.style.letterSpacing = 1.5f;
            _overlay.Add(_xTitle); _overlay.Add(_yTitle); _overlay.Add(_lineTag); _overlay.Add(_refTag);

            RegisterCallback<GeometryChangedEvent>(_ => { if (Sparse) Ticks(); LayoutLabels(); Redraw(); });
            RegisterCallback<PointerMoveEvent>(e => { if (Tapped == null || !Layout.Touch) PointerAt(e.localPosition); });
            RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (Tapped != null && Layout.Touch) return;
                if (HoverId != -1) { HoverId = -1; Redraw(); }
                HoverChanged?.Invoke(-1, Vector2.zero);
            });
            RegisterCallback<PointerDownEvent>(e =>
            {
                if (Tapped != null && Layout.Touch) return;
                if (HoverId >= 0) Clicked?.Invoke(HoverId);
            });
            // touch: a tap (a click, so a scroll that starts on the chart does not open anything)
            RegisterCallback<ClickEvent>(e => { if (Tapped != null && Layout.Touch && Finger.Tap(e)) TapAt(e.localPosition); });
        }

        public Rect Plot()
        {
            var r = contentRect;
            return new Rect(PadL, PadT, Mathf.Max(1, r.width - PadL - PadR), Mathf.Max(1, r.height - PadT - PadB));
        }

        public Vector2 Norm(float x, float y)
        {
            return new Vector2((x - XMin) / Mathf.Max(1e-6f, XMax - XMin), (y - YMin) / Mathf.Max(1e-6f, YMax - YMin));
        }

        private static Vector2 Px(Vector2 n, Rect pr) { return new Vector2(pr.xMin + n.x * pr.width, pr.yMax - n.y * pr.height); }

        private Vector2 DataPx(float x, float y, Rect pr) { return Px(Norm(x, y), pr); }

        /// <summary>The dot's current position in local pixels (mid-slide while animating).</summary>
        public Vector2 DotPx(Dot d)
        {
            var n = Norm(d.X, d.Y);
            if (d.HasFrom) n = Vector2.Lerp(d.From, n, _move);
            return Px(n, Plot());
        }

        private float PopScale(Dot d)
        {
            if (d.HasFrom) return 1;
            float t = Mathf.Clamp01((_pop - d.PopIndex * 0.03f) / 0.35f);
            return t <= 0 ? 0 : Tween.OutBack(t);
        }

        /// <summary>Call after filling Dots and the ranges. Animate slides moved dots and pops new ones.</summary>
        public void Commit(bool animate)
        {
            Ticks();
            _xTitle.text = XTitle; _yTitle.text = YTitle;
            _lineTag.text = Slope.HasValue ? "Fair price" : HLine.HasValue ? HLineLabel : "";
            _refTag.text = float.IsNaN(RefPrice) ? "" : "usual $" + RefPrice.ToString("0");

            // name tags
            var keep = new HashSet<Label>();
            int newIdx = 0;
            foreach (var d in Dots)
            {
                if (!d.HasFrom) d.PopIndex = newIdx++;
                if (d.Tag == null)
                {
                    d.Tag = MarketDraw.TinyLabel(d.C);
                    d.Tag.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.8f);   // readable over the median line
                    Kit.Radius(d.Tag, 3);
                    if (d.Player) Fonts.ApplyDisplayBold(d.Tag);
                }
                d.Tag.text = d.Name;
                d.Tag.style.color = d.C;
                keep.Add(d.Tag);
                if (d.Tag.parent != _overlay) _overlay.Add(d.Tag);
            }
            for (int i = _overlay.childCount - 1; i >= 0; i--)
            {
                var l = _overlay[i] as Label;
                if (l != null && l.userData as string == "tag" && !keep.Contains(l)) l.RemoveFromHierarchy();
            }
            foreach (var l in keep) l.userData = "tag";

            if (animate)
            {
                float total = 0.55f + 0.03f * newIdx;
                Tween.To(total, k => { _move = Tween.OutCubic(Mathf.Clamp01(k * total / 0.55f)); _pop = k * total; LayoutLabels(); Redraw(); }, Tween.Linear, null, 0, this);
            }
            else { _move = 1; _pop = 99; LayoutLabels(); Redraw(); }
        }

        private void Ticks()
        {
            var pr0 = Plot();
            bool known = contentRect.width > 10;
            int nx = Sparse && known ? Mathf.Clamp(Mathf.FloorToInt(pr0.width / 110), 3, 6) : 6;
            int ny = Sparse && known ? Mathf.Clamp(Mathf.FloorToInt(pr0.height / 60), 2, 5) : 5;
            _xt = MarketDraw.NiceTicks(XMin, XMax, nx);
            _yt = MarketDraw.NiceTicks(YMin, YMax, ny);
            Sync(_xLabels, _xt.Count, Theme.TextDim);
            Sync(_yLabels, _yt.Count, Theme.TextDim);
            for (int i = 0; i < _xt.Count; i++) _xLabels[i].text = "$" + _xt[i].ToString("0");
            for (int i = 0; i < _yt.Count; i++) _yLabels[i].text = _yt[i].ToString("0");
        }

        private void Sync(List<Label> list, int n, Color c)
        {
            while (list.Count < n) { var l = MarketDraw.TinyLabel(c); _overlay.Add(l); list.Add(l); }
            for (int i = 0; i < list.Count; i++) list[i].style.display = i < n ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void LayoutLabels()
        {
            var pr = Plot();
            if (pr.width < 10) return;
            for (int i = 0; i < _xt.Count && i < _xLabels.Count; i++)
            {
                var px = DataPx(_xt[i], YMin, pr);
                _xLabels[i].style.left = px.x - 16; _xLabels[i].style.top = pr.yMax + 8;
            }
            for (int i = 0; i < _yt.Count && i < _yLabels.Count; i++)
            {
                var px = DataPx(XMin, _yt[i], pr);
                _yLabels[i].style.left = 8; _yLabels[i].style.top = px.y - 9;
            }
            _xTitle.style.left = pr.xMax - 60; _xTitle.style.top = pr.yMax - 22;
            _yTitle.style.left = pr.xMin + 10; _yTitle.style.top = pr.yMin + 6;
            if (Slope.HasValue)
            {
                // the line's label sits where it leaves the plot (right edge or top edge)
                float xEnd = XMax, yEnd = Slope.Value * XMax;
                if (yEnd > YMax) { xEnd = YMax / Mathf.Max(1e-6f, Slope.Value); yEnd = YMax; }
                var px = DataPx(xEnd, yEnd, pr);
                // to the left of the line and above it, so the dashes never run through the words
                float tagW = _lineTag.resolvedStyle.width;
                if (float.IsNaN(tagW) || tagW < 1) tagW = 100;
                float tagTop = Mathf.Max(pr.yMin + 4, px.y - 20);
                var p0 = DataPx(XMin, Slope.Value * XMin, pr);
                float rise = (p0.y - px.y) / Mathf.Max(1, px.x - p0.x);   // px up per px across
                float xAtBottom = px.x - Mathf.Max(0, tagTop + 18 - px.y) / Mathf.Max(0.05f, rise);
                _lineTag.style.left = Mathf.Max(pr.xMin + 10, Mathf.Min(xAtBottom - 8, pr.xMax - 4) - tagW); _lineTag.style.top = tagTop;
            }
            else if (HLine.HasValue)
            {
                var px = DataPx(XMax, HLine.Value, pr);
                _lineTag.style.left = pr.xMax - 150; _lineTag.style.top = px.y - 20;
            }
            if (!float.IsNaN(RefPrice))
            {
                var px = DataPx(RefPrice, YMax, pr);
                _refTag.style.left = px.x + 6; _refTag.style.top = pr.yMin + 24;
            }
            // name tags: beside each dot, nudged down past any tag already placed on the same spot
            // (two products at nearly the same price and score would otherwise print on top of each other)
            var placed = new List<Rect>();
            foreach (var d in Dots)
            {
                if (d.Tag == null) continue;
                var c = DotPx(d);
                bool flip = c.x > pr.xMax - 90;
                float tw = d.Tag.resolvedStyle.width;
                if (float.IsNaN(tw) || tw < 1) tw = 7 * d.Name.Length;
                float x = flip ? c.x - 14 - tw : c.x + 13, y = c.y - 9;
                for (int guard = 0; guard < 6; guard++)
                {
                    var me = new Rect(x, y, tw, 15);
                    bool hit = false;
                    foreach (var r in placed) if (r.Overlaps(me)) { hit = true; y = r.yMax + 1; break; }
                    if (!hit) break;
                }
                placed.Add(new Rect(x, y, tw, 15));
                d.Tag.style.left = x;
                d.Tag.style.top = y;
                d.Tag.style.opacity = PopScale(d) > 0.2f ? 1 : 0;
            }
        }

        private void TapAt(Vector2 lp)
        {
            var hits = new List<KeyValuePair<float, Dot>>();
            foreach (var d in Dots)
            {
                float dd = (DotPx(d) - lp).sqrMagnitude;
                if (dd <= 22 * 22) hits.Add(new KeyValuePair<float, Dot>(dd, d));
            }
            hits.Sort((a, b) => a.Key.CompareTo(b.Key));
            var ids = new List<int>();
            Vector2 at = lp;
            if (hits.Count > 0)
            {
                // the cluster: the nearest dot and every dot within 44 u of it
                var c = DotPx(hits[0].Value);
                at = c;
                foreach (var d in Dots) if ((DotPx(d) - c).sqrMagnitude <= 44 * 44) ids.Add(d.Id);
                ids.Remove(hits[0].Value.Id);
                ids.Insert(0, hits[0].Value.Id);
            }
            int best = ids.Count > 0 ? ids[0] : -1;
            if (best != HoverId) { HoverId = best; Redraw(); }
            Tapped?.Invoke(ids, at);
        }

        private void PointerAt(Vector2 lp)
        {
            int best = -1; float bestD = 16 * 16;
            foreach (var d in Dots)
            {
                float dd = (DotPx(d) - lp).sqrMagnitude;
                if (dd < bestD) { bestD = dd; best = d.Id; }
            }
            if (best != HoverId) { HoverId = best; Redraw(); }
            if (best >= 0)
            {
                foreach (var d in Dots) if (d.Id == best) { HoverChanged?.Invoke(best, DotPx(d)); break; }
            }
            else HoverChanged?.Invoke(-1, lp);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var pr = Plot();
            if (pr.width < 20 || pr.height < 20) return;
            FillRoundRect(p, pr, 6, new Color(0, 0, 0, 0.16f));

            // the band's price zone
            if (!float.IsNaN(BandLo) || !float.IsNaN(BandHi))
            {
                float x0 = float.IsNaN(BandLo) ? pr.xMin : Mathf.Clamp(DataPx(BandLo, 0, pr).x, pr.xMin, pr.xMax);
                float x1 = float.IsNaN(BandHi) ? pr.xMax : Mathf.Clamp(DataPx(BandHi, 0, pr).x, pr.xMin, pr.xMax);
                if (x1 > x0) MarketDraw.FillRect(p, new Rect(x0, pr.yMin, x1 - x0, pr.height), new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.035f));
                var edge = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.28f);
                if (!float.IsNaN(BandLo) && x0 > pr.xMin + 1) MarketDraw.Dashed(p, new Vector2(x0, pr.yMin), new Vector2(x0, pr.yMax), edge, 1, 3, 4);
                if (!float.IsNaN(BandHi) && x1 < pr.xMax - 1) MarketDraw.Dashed(p, new Vector2(x1, pr.yMin), new Vector2(x1, pr.yMax), edge, 1, 3, 4);
            }

            // grid
            foreach (var x in _xt) { float px = DataPx(x, 0, pr).x; Line(p, new Vector2(px, pr.yMin), new Vector2(px, pr.yMax), new Color(1, 1, 1, 0.04f), 1); }
            foreach (var y in _yt) { float py = DataPx(0, y, pr).y; Line(p, new Vector2(pr.xMin, py), new Vector2(pr.xMax, py), new Color(1, 1, 1, 0.04f), 1); }
            Line(p, new Vector2(pr.xMin, pr.yMax), new Vector2(pr.xMax, pr.yMax), Theme.Hairline, 1);
            Line(p, new Vector2(pr.xMin, pr.yMin), new Vector2(pr.xMin, pr.yMax), Theme.Hairline, 1);

            // reference price
            if (!float.IsNaN(RefPrice))
            {
                float px = DataPx(RefPrice, 0, pr).x;
                if (px > pr.xMin && px < pr.xMax) MarketDraw.Dashed(p, new Vector2(px, pr.yMin), new Vector2(px, pr.yMax), new Color(1, 1, 1, 0.16f), 1, 2, 4);
            }

            // median value line (clipped to the plot by sampling)
            if (Slope.HasValue)
            {
                var col = new Color(Theme.Text.r, Theme.Text.g, Theme.Text.b, 0.55f);
                int n = 90;
                for (int i = 0; i < n; i += 2)
                {
                    float xa = Mathf.Lerp(XMin, XMax, i / (float)n), xb = Mathf.Lerp(XMin, XMax, (i + 1) / (float)n);
                    var a = DataPx(xa, Slope.Value * xa, pr); var b = DataPx(xb, Slope.Value * xb, pr);
                    if (a.y < pr.yMin || b.y < pr.yMin || a.y > pr.yMax || b.y > pr.yMax) continue;
                    Line(p, a, b, col, 1.5f);
                }
            }
            if (HLine.HasValue)
            {
                float py = DataPx(0, HLine.Value, pr).y;
                if (py > pr.yMin && py < pr.yMax) MarketDraw.Dashed(p, new Vector2(pr.xMin, py), new Vector2(pr.xMax, py), new Color(Theme.Text.r, Theme.Text.g, Theme.Text.b, 0.55f), 1.5f);
            }

            // trails of moved dots (a price change)
            foreach (var d in Dots)
            {
                if (!d.HasFrom || !d.Trail) continue;
                var a = Px(d.From, pr);
                var b = DotPx(d);
                MarketDraw.Dashed(p, a, b, new Color(d.C.r, d.C.g, d.C.b, 0.6f), 1.5f, 4, 4);
                MarketDraw.Ring(p, a, 4, new Color(d.C.r, d.C.g, d.C.b, 0.5f), 1);
            }

            // dots: rivals first, the player's on top, the hovered last
            for (int pass = 0; pass < 2; pass++)
                foreach (var d in Dots)
                {
                    if (d.Player != (pass == 1)) continue;
                    if (d.Id == HoverId || d.Id == HighlightId) continue;
                    DrawDot(p, d, false);
                }
            foreach (var d in Dots) if (d.Id == HoverId || d.Id == HighlightId) DrawDot(p, d, true);
        }

        private void DrawDot(Painter2D p, Dot d, bool hot)
        {
            float s = PopScale(d);
            if (s <= 0.01f) return;
            var c = DotPx(d);
            float rad = (d.Player ? 7.5f : 6f) * s;
            if (hot) Circle(p, c, 17 * s, new Color(d.C.r, d.C.g, d.C.b, 0.20f));
            Circle(p, c, rad + 2, Theme.Well);
            Circle(p, c, rad, d.C);
            if (d.Player) MarketDraw.Ring(p, c, rad + 4.5f, Theme.Text, 2);
            if (hot) MarketDraw.Ring(p, c, rad + (d.Player ? 8 : 4), d.C, 1.5f);
        }
    }

    /// <summary>
    /// Potential buyers per week for the next 52 weeks (§7.1): a line over tinted season strips
    /// (holiday weeks 40–50 warm, the new-year lull cool) with year boundaries and a hover cursor.
    /// </summary>
    public sealed class MarketDemandChart : Drawn
    {
        public readonly List<float> Values = new List<float>();
        public int StartWeek;
        public float Reveal = 1;
        public int HoverIndex = -1;
        public Action<int> HoverChanged;
        private readonly Label _peakTag;
        private readonly List<Label> _years = new List<Label>();

        public MarketDemandChart()
        {
            _peakTag = MarketDraw.TinyLabel(Theme.Warn);
            Add(_peakTag);
            // mouse: hover reads a week. Touch: a tap or a drag reads it and the readout stays until the next tap
            // (a second tap on the same week clears it); LAYOUT §5.1 "chart point details: tap".
            pickingMode = PickingMode.Position;
            RegisterCallback<PointerMoveEvent>(e =>
            {
                if (Layout.Touch && e.pressedButtons == 0) return;
                At(e.localPosition.x, false);
            });
            RegisterCallback<PointerDownEvent>(e => { if (!Layout.Touch) At(e.localPosition.x, false); });
            // touch: a tap (not a scroll) reads a week; a second tap on it clears the readout
            RegisterCallback<ClickEvent>(e => { if (Layout.Touch && Finger.Tap(e)) At(e.localPosition.x, true); });
            RegisterCallback<PointerLeaveEvent>(_ => { if (Layout.Touch) return; HoverIndex = -1; Redraw(); HoverChanged?.Invoke(-1); });
            RegisterCallback<GeometryChangedEvent>(_ => PlaceTags());
        }

        private void At(float x, bool toggle)
        {
            var r = contentRect;
            if (Values.Count < 2 || r.width < 2) return;
            int i = Mathf.Clamp(Mathf.RoundToInt((x - 3) / Mathf.Max(1, r.width - 6) * (Values.Count - 1)), 0, Values.Count - 1);
            if (toggle && i == HoverIndex) i = -1;
            if (i != HoverIndex) { HoverIndex = i; Redraw(); HoverChanged?.Invoke(i); }
        }

        public void Set(IList<float> v, int startWeek)
        {
            Values.Clear(); Values.AddRange(v);
            StartWeek = startWeek;
            PlaceTags();
            Redraw();
        }

        public void Animate() { Tween.To(0.7f, k => { Reveal = k; Redraw(); }, Tween.InOutCubic, null, 0, this); }

        private float Hi()
        {
            float hi = 1;
            foreach (var x in Values) hi = Mathf.Max(hi, x);
            return hi * 1.12f;
        }

        private Vector2 P(int i, Rect r, float hi)
        {
            return new Vector2(r.xMin + 3 + (r.width - 6) * i / Mathf.Max(1, Values.Count - 1), r.yMax - 2 - (r.height - 4) * Values[i] / hi);
        }

        private void PlaceTags()
        {
            var r = contentRect;
            if (Values.Count < 2 || r.width < 2) return;
            // year boundary labels
            int yi = 0;
            for (int i = 1; i < Values.Count; i++)
            {
                if (Market.WeekOfYear(StartWeek + i) != 1) continue;
                if (yi >= _years.Count) { var l = MarketDraw.TinyLabel(Theme.TextDim); Add(l); _years.Add(l); }
                var lab = _years[yi++];
                lab.text = Market.YearOf(StartWeek + i).ToString();
                lab.style.display = DisplayStyle.Flex;
                lab.style.left = P(i, r, Hi()).x + 3; lab.style.top = 0;
            }
            for (int i = yi; i < _years.Count; i++) _years[i].style.display = DisplayStyle.None;
            // holiday tag over the first holiday strip
            _peakTag.style.display = DisplayStyle.None;
            for (int i = 0; i < Values.Count; i++)
            {
                int w = Market.WeekOfYear(StartWeek + i);
                if (w >= 40 && w <= 50)
                {
                    _peakTag.text = "HOLIDAY";
                    _peakTag.style.display = DisplayStyle.Flex;
                    _peakTag.style.left = P(i, r, Hi()).x + 3;
                    _peakTag.style.top = r.height - 16;
                    break;
                }
            }
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Values.Count < 2) return;
            float hi = Hi();
            float colW = (r.width - 6) / Mathf.Max(1, Values.Count - 1);
            for (int i = 0; i < Values.Count; i++)
            {
                int w = Market.WeekOfYear(StartWeek + i);
                float x = P(i, r, hi).x;
                if (w >= 40 && w <= 50) MarketDraw.FillRect(p, new Rect(x - colW / 2, r.yMin, colW, r.height), new Color(Theme.Warn.r, Theme.Warn.g, Theme.Warn.b, 0.10f));
                else if (w <= 8) MarketDraw.FillRect(p, new Rect(x - colW / 2, r.yMin, colW, r.height), new Color(Theme.Blue.r, Theme.Blue.g, Theme.Blue.b, 0.06f));
                if (w == 1 && i > 0) MarketDraw.Dashed(p, new Vector2(x, r.yMin), new Vector2(x, r.yMax), Theme.Hairline, 1, 2, 3);
            }
            int shown = Mathf.Max(2, Mathf.CeilToInt(Values.Count * Reveal));
            var lineC = new Color(Theme.Text.r, Theme.Text.g, Theme.Text.b, 0.85f);
            p.fillColor = new Color(Theme.Text.r, Theme.Text.g, Theme.Text.b, 0.07f);
            p.BeginPath();
            p.MoveTo(new Vector2(P(0, r, hi).x, r.yMax));
            for (int i = 0; i < shown; i++) p.LineTo(P(i, r, hi));
            p.LineTo(new Vector2(P(shown - 1, r, hi).x, r.yMax));
            p.ClosePath();
            p.Fill();
            p.strokeColor = lineC; p.lineWidth = 2; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            p.BeginPath();
            p.MoveTo(P(0, r, hi));
            for (int i = 1; i < shown; i++) p.LineTo(P(i, r, hi));
            p.Stroke();
            Circle(p, P(0, r, hi), 4, Theme.Amber);   // this week
            if (HoverIndex >= 0 && HoverIndex < Values.Count)
            {
                var c = P(HoverIndex, r, hi);
                Line(p, new Vector2(c.x, r.yMin), new Vector2(c.x, r.yMax), new Color(1, 1, 1, 0.25f), 1);
                Circle(p, c, 4.5f, Theme.Text);
            }
        }
    }

    /// <summary>A price ruler: the band's span, the reference price and a tick per product on the shelf.</summary>
    public sealed class MarketPriceRuler : Drawn
    {
        public float Min, Max, Lo, Hi = float.NaN, Ref;
        public readonly List<KeyValuePair<float, Color>> Ticks = new List<KeyValuePair<float, Color>>();
        public float Reveal = 1;

        private float X(float v, Rect r) { return r.xMin + 6 + (r.width - 12) * Mathf.Clamp01((v - Min) / Mathf.Max(1e-6f, Max - Min)); }

        protected override void Draw(Painter2D p, Rect r)
        {
            float y = r.yMin + r.height * 0.62f;
            Line(p, new Vector2(r.xMin + 6, y), new Vector2(r.xMax - 6, y), Theme.Hairline, 2);
            float x0 = X(Lo, r), x1 = float.IsNaN(Hi) ? r.xMax - 6 : X(Hi, r);
            p.strokeColor = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.55f); p.lineWidth = 6; p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(new Vector2(x0, y)); p.LineTo(new Vector2(Mathf.Lerp(x0, x1, Reveal), y)); p.Stroke();
            float xr = X(Ref, r);
            Line(p, new Vector2(xr, y - 12), new Vector2(xr, y + 12), Theme.Text, 2);
            int i = 0;
            foreach (var t in Ticks)
            {
                float k = Mathf.Clamp01(Reveal * 1.5f - i * 0.05f);
                i++;
                if (k <= 0) continue;
                var c = new Vector2(X(t.Key, r), y - 13);
                Circle(p, c, 4.5f * Tween.OutBack(k) + 1.5f, Theme.Well);
                Circle(p, c, 4.5f * Tween.OutBack(k), t.Value);
            }
        }
    }

    /// <summary>The little sort-direction triangle in a table header.</summary>
    public sealed class MarketSortArrow : Drawn
    {
        public bool Down = true;
        public Color Color = Theme.Amber;

        public MarketSortArrow()
        {
            style.width = 10; style.height = 10; style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            p.fillColor = Color;
            p.BeginPath();
            if (Down) { p.MoveTo(new Vector2(r.xMin, r.yMin + 2)); p.LineTo(new Vector2(r.xMax, r.yMin + 2)); p.LineTo(new Vector2(r.center.x, r.yMax - 1)); }
            else { p.MoveTo(new Vector2(r.xMin, r.yMax - 2)); p.LineTo(new Vector2(r.xMax, r.yMax - 2)); p.LineTo(new Vector2(r.center.x, r.yMin + 1)); }
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>
    /// Who sold how much of a band, week by week, as stacked colours: the player at the bottom, the rivals above in their own
    /// colours. Up to eight years; long stretches are averaged so that it stays quick to draw.
    /// </summary>
    public sealed class MarketShareChart : Drawn
    {
        private const int MaxPoints = 104;
        private readonly List<float[]> _points = new List<float[]>();   // share of each owner, 0..1; all 0 = nobody sold anything
        private readonly List<Color> _colors = new List<Color>();
        private readonly VisualElement _years;
        public float Reveal = 1;

        public MarketShareChart()
        {
            pickingMode = PickingMode.Position;
            _years = new VisualElement { pickingMode = PickingMode.Ignore };
            _years.style.position = Position.Absolute;
            _years.style.left = 0; _years.style.right = 0; _years.style.bottom = 0; _years.style.height = 18;
            Add(_years);
        }

        public bool Any { get { return _points.Count > 1; } }

        public void Set(List<ShareWeek> weeks, int band, IList<Color> colors)
        {
            _points.Clear(); _colors.Clear(); _colors.AddRange(colors);
            _years.Clear();
            int n = weeks.Count, step = Math.Max(1, (n + MaxPoints - 1) / MaxPoints);
            for (int i = 0; i < n; i += step)
            {
                var sum = new double[_colors.Count];
                double all = 0;
                for (int k = i; k < Math.Min(n, i + step); k++)
                {
                    var w = weeks[k];
                    for (int o = 0; o < w.Owners && o < sum.Length; o++)
                    {
                        int at = band * w.Owners + o;
                        if (w.Units == null || at >= w.Units.Length) continue;
                        sum[o] += w.Units[at]; all += w.Units[at];
                    }
                }
                var p = new float[sum.Length];
                if (all > 0) for (int o = 0; o < p.Length; o++) p[o] = (float)(sum[o] / all);
                _points.Add(p);
            }
            if (n > 1)
            {
                int y0 = Market.YearOf(weeks[0].Week), y1 = Market.YearOf(weeks[n - 1].Week), every = y1 - y0 > 5 ? 2 : 1;
                for (int y = y0 + (Market.WeekOfYear(weeks[0].Week) > 4 ? 1 : 0); y <= y1; y += every)
                {
                    float x = ((y - Defs.StartYear) * Defs.WeeksPerYear - weeks[0].Week) / (float)(n - 1);
                    if (x < 0 || x > 0.97f) continue;
                    var l = MarketDraw.TinyLabel(Theme.TextDim);
                    l.text = y.ToString();
                    l.style.position = Position.Absolute;
                    l.style.left = Length.Percent(x * 100); l.style.bottom = 0;
                    _years.Add(l);
                }
            }
            Redraw();
        }

        public void Animate() { Tween.To(0.6f, k => { Reveal = k; Redraw(); }, Tween.OutCubic, null, 0, this); }

        protected override void Draw(Painter2D p, Rect r)
        {
            int n = _points.Count;
            if (n < 2) return;
            var plot = new Rect(r.xMin, r.yMin, r.width, r.height - 20);
            var foot = new float[n];
            for (int o = 0; o < _colors.Count; o++)
            {
                bool any = false;
                for (int i = 0; i < n && !any; i++) any = _points[i][o] > 0;
                if (!any) continue;
                p.fillColor = _colors[o];
                p.BeginPath();
                for (int i = 0; i < n; i++)
                {
                    float x = plot.xMin + plot.width * i / (n - 1), y = plot.yMax - plot.height * (foot[i] + _points[i][o]) * Reveal;
                    if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
                }
                for (int i = n - 1; i >= 0; i--) p.LineTo(new Vector2(plot.xMin + plot.width * i / (n - 1), plot.yMax - plot.height * foot[i] * Reveal));
                p.ClosePath();
                p.Fill();
                for (int i = 0; i < n; i++) foot[i] += _points[i][o];
            }
            // half the market
            for (float x = plot.xMin; x < plot.xMax; x += 11) Line(p, new Vector2(x, plot.center.y), new Vector2(Mathf.Min(x + 6, plot.xMax), plot.center.y), new Color(1, 1, 1, 0.35f), 1);
        }
    }
}
