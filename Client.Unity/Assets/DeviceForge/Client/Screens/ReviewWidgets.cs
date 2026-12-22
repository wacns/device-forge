using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The rating waterfall (§8.3): starts at 5.5, one bar per term (Q V F M I C Hy), a clamp bar when the
    /// 1–10 clamp bites, and the final R. Each column is its own element so every bar has a hover tip
    /// with the term's sub-terms and cause lines. Reveal(n) shows the first n columns (the reveal builds it).
    /// </summary>
    public sealed class ReviewWaterfall : VisualElement
    {
        private sealed class Col
        {
            public VisualElement Root, Bar;
            public Label Value;
            public double From, To;
        }

        private readonly List<Col> _cols = new List<Col>();
        private readonly VisualElement _plot;
        private readonly Lines _lines;
        private readonly VisualElement _axis;
        private double _lo, _hi;
        private int _shown;
        private const float AxisW = 40, LabelH = 44;

        public int Count { get { return _cols.Count; } }

        public ReviewWaterfall(ReviewFacts f, float height = 300)
        {
            style.height = height;
            style.flexShrink = 0;

            var rv = f.Rv;
            var steps = new List<KeyValuePair<string, double>>();
            for (int t = 0; t < ReviewFacts.Terms.Length; t++) steps.Add(new KeyValuePair<string, double>(ReviewFacts.TermShort[t], f.Term(t)));
            double clamp = rv.R - f.Raw;
            // domain
            double run = Defs.RatingBase, lo = Defs.RatingBase, hi = Defs.RatingBase;
            foreach (var s in steps) { run += s.Value; lo = Math.Min(lo, run); hi = Math.Max(hi, run); }
            lo = Math.Min(lo, rv.R); hi = Math.Max(hi, rv.R);
            _lo = Math.Max(0, Math.Floor(lo - 0.6));
            _hi = Math.Min(10, Math.Ceiling(hi + 0.6));
            if (_hi - _lo < 3) { _hi = Math.Min(10, _lo + 3); _lo = Math.Max(0, _hi - 3); }

            // axis labels
            _axis = new VisualElement();
            _axis.style.position = Position.Absolute;
            _axis.style.left = 0; _axis.style.top = 0; _axis.style.bottom = LabelH; _axis.style.width = AxisW;
            _axis.pickingMode = PickingMode.Ignore;
            Add(_axis);
            for (int v = (int)Math.Ceiling(_lo); v <= (int)Math.Floor(_hi); v++)
            {
                var l = Kit.Display(v.ToString(), Theme.FsTiny, v == 5 ? Theme.TextDim : Theme.TextFaint);
                l.style.position = Position.Absolute;
                l.style.right = 10;
                l.style.top = Length.Percent((float)((_hi - v) / (_hi - _lo) * 100));
                l.style.translate = new Translate(0, Length.Percent(-50));
                _axis.Add(l);
            }

            _lines = new Lines { Owner = this };
            _lines.style.position = Position.Absolute;
            _lines.style.left = AxisW; _lines.style.right = 0; _lines.style.top = 0; _lines.style.bottom = LabelH;
            _lines.pickingMode = PickingMode.Ignore;
            Add(_lines);

            _plot = new VisualElement();
            _plot.style.position = Position.Absolute;
            _plot.style.left = AxisW; _plot.style.right = 0; _plot.style.top = 0; _plot.style.bottom = 0;
            _plot.style.flexDirection = FlexDirection.Row;
            Add(_plot);

            AddCol("5.5", "START", 0, Defs.RatingBase, Theme.Raised2, "Every device starts at 5.5, the middle of the market. The terms move it from there.");
            run = Defs.RatingBase;
            for (int t = 0; t < steps.Count; t++)
            {
                double v = steps[t].Value;
                var c = Math.Abs(v) < 0.005 ? Theme.Hairline : v > 0 ? Theme.Teal : Theme.Red;
                int term = t;
                AddCol(ReviewFacts.Sg(v), steps[t].Key, run, run + v, c, null, () => f.TermTip(term));
                run += v;
            }
            if (Math.Abs(clamp) > 0.005)
            {
                AddCol(ReviewFacts.Sg(clamp), "CLAMP", run, rv.R, Theme.TextFaint, "Ratings are held between 1.0 and 10.0: " + f.Raw.ToString("0.00") + " shows as " + rv.R.ToString("0.0") + ".");
            }
            AddCol(rv.R.ToString("0.0"), "REVIEW", 0, rv.R, Theme.RatingColor(rv.R), "The launch review: " + rv.R.ToString("0.0") + ". It is frozen; shelf appeal (Q, V and M against today's market) moves weekly.");
            Reveal(_cols.Count, false);
        }

        private void AddCol(string value, string name, double from, double to, Color color, string tip, Func<string> tipFn = null)
        {
            var c = new Col { From = from, To = to };
            c.Root = new VisualElement();
            c.Root.style.flexGrow = 1;
            c.Root.style.flexBasis = 0;
            // mouse: a hover row with a hover tip; touch: no row action, so a tap opens the cause lines (LAYOUT §5.2)
            if (!Layout.Touch) c.Root.AddToClassList("df-row");
            Kit.Radius(c.Root, 8);
            c.Root.style.paddingLeft = c.Root.style.paddingRight = c.Root.style.paddingTop = c.Root.style.paddingBottom = 0;
            c.Root.style.flexDirection = FlexDirection.Column;
            c.Root.style.alignItems = Align.Stretch;
            var area = new VisualElement();
            area.style.flexGrow = 1;
            area.pickingMode = PickingMode.Ignore;
            c.Root.Add(area);
            c.Bar = new VisualElement();
            c.Bar.style.position = Position.Absolute;
            c.Bar.style.left = Length.Percent(18); c.Bar.style.right = Length.Percent(18);
            double base0 = from <= 0 ? _lo : from;
            double top = Math.Max(base0, to), bot = Math.Min(base0, to);
            c.Bar.style.top = Length.Percent((float)((_hi - top) / (_hi - _lo) * 100));
            c.Bar.style.height = Length.Percent(Mathf.Max(0.6f, (float)((top - bot) / (_hi - _lo) * 100)));
            c.Bar.style.backgroundColor = color;
            Kit.Radius(c.Bar, 3);
            c.Bar.pickingMode = PickingMode.Ignore;
            area.Add(c.Bar);
            c.Value = Kit.Display(value, Theme.FsSmall, Theme.Text, true);
            c.Value.style.position = Position.Absolute;
            c.Value.style.left = 0; c.Value.style.right = 0;
            c.Value.style.unityTextAlign = TextAnchor.MiddleCenter;
            bool down = to < from && from > 0;
            float yv = (float)((_hi - (down ? bot : top)) / (_hi - _lo) * 100);
            c.Value.style.top = Length.Percent(yv);
            c.Value.style.translate = new Translate(0, down ? 4 : -24);
            c.Value.pickingMode = PickingMode.Ignore;
            area.Add(c.Value);
            var lab = Kit.Caps(name);
            lab.style.height = LabelH;
            lab.style.unityTextAlign = TextAnchor.MiddleCenter;
            lab.style.whiteSpace = WhiteSpace.NoWrap;
            lab.style.letterSpacing = 0;   // the words fit bars of about 64 u

            lab.pickingMode = PickingMode.Ignore;
            c.Root.Add(lab);
            if (tipFn != null) Kit.Tip(c.Root, tipFn);
            else if (tip != null) Kit.Tip(c.Root, () => tip);
            _plot.Add(c.Root);
            _cols.Add(c);
        }

        /// <summary>Shows the first n columns (animated: each new bar grows from its start).</summary>
        public void Reveal(int n, bool animate = true)
        {
            n = Mathf.Clamp(n, 0, _cols.Count);
            for (int i = 0; i < _cols.Count; i++)
            {
                var c = _cols[i];
                bool on = i < n;
                c.Root.style.visibility = on ? Visibility.Visible : Visibility.Hidden;
                if (on && i >= _shown && animate)
                {
                    var bar = c.Bar;
                    bar.style.transformOrigin = new TransformOrigin(Length.Percent(50), c.To >= c.From || c.From <= 0 ? Length.Percent(100) : Length.Percent(0));
                    Tween.To(0.28f, k => bar.style.scale = new Scale(new Vector3(1, Mathf.Max(0.02f, k), 1)), Tween.OutBack, null, 0, bar);
                    Tween.FadeIn(c.Value, 0.2f, 0.12f);
                }
            }
            _shown = n;
            _lines.Shown = Math.Max(0, n - 1);
            _lines.MarkDirtyRepaint();
        }

        private sealed class Lines : Drawn
        {
            public ReviewWaterfall Owner;
            public int Shown;

            protected override void Draw(Painter2D p, Rect r)
            {
                var o = Owner;
                for (int v = (int)Math.Ceiling(o._lo); v <= (int)Math.Floor(o._hi); v++)
                {
                    float y = r.yMin + r.height * (float)((o._hi - v) / (o._hi - o._lo));
                    Color c = v == 5 ? Theme.Hex(0x3A4452) : Theme.Hex(0x252B35);
                    Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), c, 1);
                }
                int n = o._cols.Count;
                if (n == 0) return;
                for (int i = 0; i < Mathf.Min(Shown, n - 1); i++)
                {
                    var c = o._cols[i];
                    double end = c.To;
                    float y = r.yMin + r.height * (float)((o._hi - end) / (o._hi - o._lo));
                    float x0 = r.xMin + r.width * (i + 0.82f) / n, x1 = r.xMin + r.width * (i + 1.18f) / n;
                    for (float x = x0; x < x1; x += 6) Line(p, new Vector2(x, y), new Vector2(Mathf.Min(x + 3, x1), y), Theme.TextFaint, 1);
                }
            }
        }
    }

    /// <summary>The headline rating ring with its number in the middle (red → amber → green, gold rim at 8.5+).</summary>
    public sealed class ReviewRing : VisualElement
    {
        public readonly Ring Ring;
        public readonly Label Number;
        public readonly Label Caption;
        private double _value;

        public ReviewRing(float size, string caption = "REVIEW")
        {
            style.width = size; style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            Ring = new Ring { Width = Mathf.Max(8, size * 0.075f), Track = Theme.Hex(0x2A313C) };
            Ring.style.position = Position.Absolute;
            Ring.style.left = 0; Ring.style.right = 0; Ring.style.top = 0; Ring.style.bottom = 0;
            Ring.pickingMode = PickingMode.Ignore;
            Add(Ring);
            Number = Kit.Display("", Mathf.RoundToInt(size * 0.3f), Theme.Text, true);
            Number.style.unityTextAlign = TextAnchor.MiddleCenter;
            Number.pickingMode = PickingMode.Ignore;
            Add(Number);
            Caption = Kit.Caps(caption);
            Caption.style.unityTextAlign = TextAnchor.MiddleCenter;
            Caption.pickingMode = PickingMode.Ignore;
            Add(Caption);
        }

        /// <summary>Sets the ring to a rating at once.</summary>
        public void Set(double r)
        {
            _value = r;
            Ring.Value = (float)(r / 10.0);
            Ring.Color = Theme.RatingColor(r);
            Ring.GoldRim = r >= 8.5;
            Number.text = r.ToString("0.0");
            Number.style.color = Theme.Text;
            Ring.Redraw();
        }

        /// <summary>Fills from 0 to r, the colour sweeping red → amber → green as it climbs; pulses at the end.</summary>
        public void Fill(double r, float seconds, Action done = null)
        {
            Ring.GoldRim = false;
            Tween.To(seconds, k =>
            {
                double v = r * k;
                Ring.Value = (float)(v / 10.0);
                Ring.Color = Theme.RatingColor(v);
                Number.text = v.ToString("0.0");
                Ring.Redraw();
            }, Tween.InOutCubic, () =>
            {
                Set(r);
                Tween.Pulse(this, 0.06f, 0.35f);
                done?.Invoke();
            }, 0, Ring);
        }

        /// <summary>Under 4 the ring greys out (§13.3).</summary>
        public void Grey()
        {
            Ring.Color = Theme.TextFaint;
            Number.style.color = Theme.TextDim;
            Ring.Redraw();
        }
    }

    /// <summary>
    /// A reviewer's card on paper (#F3EEE4, the one light surface): outlet, voice, the score stamp and the
    /// three lines. It can start face down and Flip() over (350 ms, ease-out back) in the reveal.
    /// </summary>
    public sealed class ReviewPersonaCard : VisualElement
    {
        public readonly VisualElement Face, Back;
        public readonly Label Score, Quote, ButLine, Closer;
        public readonly VisualElement Stamp;
        public readonly ReviewLines.Lines Lines;
        public readonly double Value;
        public bool FaceUp { get; private set; }

        private static readonly Color PaperDim = Theme.Hex(0x6B665C);
        private static readonly Color PaperLine = Theme.Hex(0xD8D0C0);

        public ReviewPersonaCard(ReviewFacts f, int persona, float width, bool faceUp = true)
        {
            var pd = Defs.Personas[persona];
            Lines = ReviewLines.For(f, persona);
            Value = Math.Max(1, Math.Min(10, Lines.Score));
            style.width = width;
            style.flexShrink = 0;
            style.minHeight = Layout.Wide ? 300 : 0;

            Face = new VisualElement();
            Face.style.flexGrow = 1;
            Face.style.backgroundColor = Theme.Paper;
            Kit.Radius(Face, 10);
            Kit.Border(Face, PaperLine);
            Kit.Pad(Face, Theme.Sp(20));
            Add(Face);

            var top = Kit.Row(10, Align.FlexStart);
            var names = Kit.Col(3);
            names.style.flexShrink = 1; names.style.flexGrow = 1;
            var outlet = Kit.Display(pd.Name.ToUpperInvariant(), Theme.FsSmall, Theme.PaperInk, true);
            outlet.style.letterSpacing = 1.2f;
            names.Add(outlet);
            names.Add(Kit.Text(pd.Voice, Theme.FsTiny, PaperDim));
            top.Add(names);
            Stamp = new VisualElement();
            float stamp = Layout.Compact ? 48 : 70;
            Stamp.style.width = stamp; Stamp.style.height = stamp;
            Stamp.style.flexShrink = 0;
            Kit.Radius(Stamp, stamp / 2);
            var rc = Ink(Theme.RatingColor(Value));
            Kit.Border(Stamp, rc, 3);
            Stamp.style.alignItems = Align.Center; Stamp.style.justifyContent = Justify.Center;
            Stamp.style.rotate = new Rotate(new Angle(-8));
            Score = Kit.Display(Value.ToString("0.0"), 28, rc, true);
            Stamp.Add(Score);
            top.Add(Stamp);
            Face.Add(top);
            var rule = new VisualElement();
            rule.style.height = 1; rule.style.backgroundColor = PaperLine; rule.style.marginTop = Theme.Sp(12); rule.style.marginBottom = Theme.Sp(12);
            Face.Add(rule);

            Quote = Kit.Strong("\u201C" + Lines.Headline + "\u201D", 17, Theme.PaperInk);
            Face.Add(Quote);
            ButLine = Kit.Text(Lines.But, Theme.FsSmall, Theme.PaperInk);
            ButLine.style.marginTop = Theme.Sp(10);
            Face.Add(ButLine);
            Closer = Kit.Strong(Lines.Closer, Theme.FsSmall, PaperDim);
            Closer.style.marginTop = Theme.Sp(10);
            Face.Add(Closer);

            double exact = Lines.Score;
            Kit.Tip(Stamp, () =>
            {
                var sb = new System.Text.StringBuilder();
                sb.Append(pd.Name).Append(": 5.5");
                for (int t = 0; t < ReviewFacts.Terms.Length; t++)
                {
                    double w = ReviewFacts.Weight(persona, t), v = f.Term(t);
                    if (Math.Abs(v) < 0.005) continue;
                    sb.Append("\n").Append(ReviewFacts.Terms[t]).Append(" ").Append(ReviewFacts.Sg(v)).Append(" \u00d7 ").Append(w.ToString("0.0")).Append(" = ").Append(ReviewFacts.Sg(w * v));
                }
                sb.Append("\nScore ").Append(exact.ToString("0.00")).Append(exact < 1 || exact > 10 ? " (shown clamped)" : "");
                sb.Append("\nThe three outlets' weights average 1 per term, so their mean is the review.");
                return sb.ToString();
            });

            Back = new VisualElement();
            Back.style.position = Position.Absolute;
            Back.style.left = 0; Back.style.right = 0; Back.style.top = 0; Back.style.bottom = 0;
            Back.style.backgroundColor = Theme.Hex(0xE7DFCF);
            Kit.Radius(Back, 10);
            Kit.Border(Back, PaperLine);
            Back.style.alignItems = Align.Center; Back.style.justifyContent = Justify.Center;
            var hatch = new BackPattern();
            hatch.style.position = Position.Absolute;
            hatch.style.left = 10; hatch.style.right = 10; hatch.style.top = 10; hatch.style.bottom = 10;
            Back.Add(hatch);
            var mono = Kit.Display(pd.Name.ToUpperInvariant(), Theme.FsBig, Theme.PaperInk, true);
            mono.style.letterSpacing = 2;
            mono.style.backgroundColor = Theme.Hex(0xE7DFCF);
            mono.style.paddingLeft = mono.style.paddingRight = 14;
            Back.Add(mono);
            Back.pickingMode = PickingMode.Ignore;
            Add(Back);
            SetFace(faceUp);
        }

        /// <summary>A darker version of a data colour that reads on paper.</summary>
        public static Color Ink(Color c) { return Color.Lerp(c, Theme.PaperInk, 0.35f); }

        public void SetFace(bool up)
        {
            FaceUp = up;
            Back.style.display = up ? DisplayStyle.None : DisplayStyle.Flex;
            Face.style.opacity = up ? 1 : 0;
        }

        /// <summary>Turns the card over: squeeze to the edge, swap faces, open with an overshoot (§14.5 card flip).</summary>
        public void Flip(Action atFace = null)
        {
            Tween.To(0.12f, k => style.scale = new Scale(new Vector3(Mathf.Max(0.01f, 1 - k), 1, 1)), Tween.Linear, () =>
            {
                SetFace(true);
                atFace?.Invoke();
                Tween.To(0.35f, k => style.scale = new Scale(new Vector3(Mathf.Max(0.01f, k), 1, 1)), Tween.OutBack, () => style.scale = new Scale(Vector3.one), 0, this);
            }, 0, this);
        }

        private sealed class BackPattern : Drawn
        {
            public BackPattern() { pickingMode = PickingMode.Ignore; }

            protected override void Draw(Painter2D p, Rect r)
            {
                StrokeRoundRect(p, r, 6, Theme.Hex(0xC9BFAA), 1.5f);
                var c = Theme.Hex(0xD6CCB8);
                for (float x = r.xMin - r.height; x < r.xMax; x += 12)
                {
                    var a = new Vector2(Mathf.Max(r.xMin, x), x < r.xMin ? r.yMin + (r.xMin - x) : r.yMin);
                    float x2 = x + r.height;
                    var b = new Vector2(Mathf.Min(r.xMax, x2), x2 > r.xMax ? r.yMax - (x2 - r.xMax) : r.yMax);
                    if (b.x > a.x) Line(p, a, b, c, 1);
                }
            }
        }
    }

    /// <summary>
    /// The shelf view (§8.3): the band's products on sale today, Score index against price, rival dots in
    /// their fixed colours with names, the subject ringed, and the band's median value line.
    /// </summary>
    public sealed class ReviewShelf : VisualElement
    {
        public ReviewShelf(ReviewFacts f, int companyColor, float height = 320)
        {
            style.height = height;
            style.flexShrink = 0;
            double slope;
            var dots = f.Shelf(out slope);
            double xMin = double.MaxValue, xMax = 0, yMax = 0;
            foreach (var d in dots) { xMin = Math.Min(xMin, d.Price); xMax = Math.Max(xMax, d.Price); yMax = Math.Max(yMax, d.Index); }
            if (dots.Count == 0) { xMin = Market.Lo(f.Band, f.G.Year); xMax = xMin + 100; yMax = 120; }
            double lo = Math.Max(0, Math.Min(xMin, Market.Ref(f.Band, f.G.Year)) * 0.85);
            double hi = Math.Max(xMax, Market.Ref(f.Band, f.G.Year)) * 1.12;
            Nice(ref lo, ref hi);
            double yLo = 100;
            foreach (var d in dots) yLo = Math.Min(yLo, d.Index);
            yLo = Math.Max(0, yLo * 0.85);
            double yHi = Math.Max(120, yMax * 1.12);
            Nice(ref yLo, ref yHi);

            const float left = 48, bottom = 34;
            var plot = new VisualElement();
            plot.style.position = Position.Absolute;
            plot.style.left = left; plot.style.right = 12; plot.style.top = 8; plot.style.bottom = bottom;
            Add(plot);

            var sc = new Scatter { XMin = (float)lo, XMax = (float)hi, YMin = (float)yLo, YMax = (float)yHi, Slope = (float)slope };
            sc.style.overflow = Overflow.Hidden;   // the value line stops at the plot's edge
            sc.style.position = Position.Absolute;
            sc.style.left = 0; sc.style.right = 0; sc.style.top = 0; sc.style.bottom = 0;
            sc.pickingMode = PickingMode.Ignore;
            plot.Add(sc);

            // axes
            for (int i = 0; i <= 4; i++)
            {
                double v = lo + (hi - lo) * i / 4;
                var l = Kit.Display(Game.Money(v), Theme.FsTiny, Theme.TextFaint);
                l.style.position = Position.Absolute;
                l.style.left = Length.Percent(i * 25f);
                l.style.bottom = -26;
                l.style.translate = new Translate(Length.Percent(i == 0 ? 0 : i == 4 ? -100 : -50), 0);
                plot.Add(l);
                double yv = yLo + (yHi - yLo) * i / 4;
                var ly = Kit.Display(yv.ToString("0"), Theme.FsTiny, Theme.TextFaint);
                ly.style.position = Position.Absolute;
                ly.style.left = -40; ly.style.width = 32;
                ly.style.unityTextAlign = TextAnchor.MiddleRight;
                ly.style.top = Length.Percent(100 - i * 25f);
                ly.style.translate = new Translate(0, Length.Percent(-50));
                plot.Add(ly);
            }
            var xl = Kit.Caps("Price");
            xl.style.position = Position.Absolute; xl.style.right = 0; xl.style.bottom = -26 - 16;
            plot.Add(xl);
            var yl = Kit.Caps("Score index");
            yl.style.position = Position.Absolute; yl.style.left = 6; yl.style.top = 4;
            plot.Add(yl);

            // the median value line label at its right end
            double yAtHi = slope * hi;
            if (slope > 0)
            {
                var vl = Kit.Caps("Median value");
                vl.style.position = Position.Absolute;
                double yCap = yHi - (yHi - yLo) * 0.04;
                double yy = Math.Min(yAtHi, yCap);
                double xx = yAtHi > yHi ? yCap / slope : hi;
                vl.style.left = Length.Percent((float)((xx - lo) / (hi - lo) * 100));
                vl.style.top = Length.Percent((float)(100 - (yy - yLo) / (yHi - yLo) * 100));
                vl.style.translate = new Translate(Length.Percent(-105), Length.Percent(-140));
                vl.pickingMode = PickingMode.Ignore;
                plot.Add(vl);
            }

            var names = new List<KeyValuePair<Label, Vector2>>();   // each name with its dot (0..1 of the plot)
            foreach (var d in dots)
            {
                var q = d.Product;
                var col = Theme.OwnerColor(q.Owner, companyColor);
                sc.Points.Add(new Scatter.Pt { X = (float)d.Price, Y = (float)d.Index, C = col, Ring = d.Subject, Label = q.Name });
                float px = (float)((d.Price - lo) / (hi - lo) * 100), py = (float)(100 - (d.Index - yLo) / (yHi - yLo) * 100);
                var hit = new VisualElement();
                hit.style.position = Position.Absolute;
                hit.style.left = Length.Percent(px); hit.style.top = Length.Percent(py);
                float hs = Layout.Touch ? 44 : 26;
                hit.style.width = hs; hit.style.height = hs;
                hit.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
                Kit.Radius(hit, hs / 2);
                plot.Add(hit);
                string owner = f.G.OwnerName(q.Owner);
                string full = q.Name.StartsWith(owner, StringComparison.OrdinalIgnoreCase) ? q.Name : owner + " " + q.Name;
                double vx = slope > 0 && d.Price > 0 ? (d.Index / d.Price) / slope : 1;
                Kit.Tip(hit, () => full + "\n" + Game.Money(d.Price) + " · Score index " + d.Index.ToString("0") + " today"
                    + (q.Review != null ? " · review " + q.Review.R.ToString("0.0") : "")
                    + "\n" + (vx >= 1 ? ((vx - 1) * 100).ToString("0") + "% more" : ((1 - vx) * 100).ToString("0") + "% less") + " score per dollar than the band median"
                    + (d.Subject ? "\n(the device under review)" : ""));
                var name = Kit.Display(q.Name, Theme.FsTiny, d.Subject ? Theme.Text : col, d.Subject);
                name.style.position = Position.Absolute;
                name.style.left = Length.Percent(px); name.style.top = Length.Percent(py);
                name.style.translate = new Translate(d.Subject ? 16 : 11, -9);
                name.style.whiteSpace = WhiteSpace.NoWrap;
                name.style.backgroundColor = new Color(0.086f, 0.102f, 0.125f, 0.8f);   // the panel colour: lines pass behind the name
                name.pickingMode = PickingMode.Ignore;
                plot.Add(name);
                names.Add(new KeyValuePair<Label, Vector2>(name, new Vector2(px / 100f, py / 100f)));
            }
            plot.RegisterCallback<GeometryChangedEvent>(_ => PlaceNames(names, plot.layout.size));
            sc.Redraw();
        }

        /// <summary>Widens lo..hi to four round steps, so all five axis labels are round numbers.</summary>
        private static void Nice(ref double lo, ref double hi)
        {
            double[] steps = { 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000, 5000 };
            foreach (var s in steps)
            {
                double a = Math.Floor(lo / s) * s;
                if (a + 4 * s < hi && s < 5000) continue;
                lo = a; hi = a + 4 * s;
                return;
            }
        }

        /// <summary>Names sit right of their dot; one that would cover another name or a dot goes below, above or left.</summary>
        private static void PlaceNames(List<KeyValuePair<Label, Vector2>> names, Vector2 size)
        {
            if (float.IsNaN(size.x) || size.x < 10) return;
            var taken = new List<Rect>();
            foreach (var kv in names) taken.Add(new Rect(kv.Value.x * size.x - 7, kv.Value.y * size.y - 7, 14, 14));
            float h = Theme.T.FsTiny * 1.3f;
            foreach (var kv in names)
            {
                float w = kv.Key.text.Length * Theme.T.FsTiny * 0.62f + 4;
                var c = new Vector2(kv.Value.x * size.x, kv.Value.y * size.y);
                Vector2[] tries = { new Vector2(16, -h / 2), new Vector2(-w / 2, 13), new Vector2(-w / 2, -13 - h), new Vector2(-16 - w, -h / 2), new Vector2(-w / 2, 13 + h), new Vector2(-w / 2, -13 - 2 * h) };
                var at = tries[0];
                foreach (var t in tries)
                {
                    var r = new Rect(c + t, new Vector2(w, h));
                    bool hit = r.xMin < 0 || r.xMax > size.x;
                    foreach (var o in taken) if (o.Overlaps(r)) { hit = true; break; }
                    if (hit) continue;
                    at = t;
                    break;
                }
                kv.Key.style.translate = new Translate(at.x, at.y);
                taken.Add(new Rect(c + at, new Vector2(w, h)));
            }
        }
    }

    /// <summary>Small builders shared by the Reviews view and the reveal.</summary>
    public static class ReviewKit
    {
        /// <summary>One suggestion: what, what it costs, the score this phone would have had. extra: a second line; action: a button at the end.</summary>
        public static VisualElement CounterfactualRow(ReviewFacts.Counterfactual c, string extra = null, Button action = null)
        {
            var row = new VisualElement();
            ReadOnlyRow(row);
            row.style.paddingLeft = 12; row.style.paddingRight = 12;
            var ic = new Icon(IconKind.Arrow, 18, Theme.Teal);
            row.Add(ic);
            var col = Kit.Col(2);
            col.style.marginLeft = 12; col.style.flexGrow = 1; col.style.flexShrink = 1;
            col.Add(Kit.Strong(c.Label, Theme.FsSmall));
            col.Add(Kit.Dim(c.Detail, Theme.FsTiny));
            if (extra != null)
            {
                col.Add(Kit.Text(extra, Theme.FsTiny));
                row.style.paddingTop = row.style.paddingBottom = 6;
            }
            row.Add(col);
            var r = Kit.Display(c.NewR.ToString("0.0"), Theme.FsBig, Theme.RatingColor(c.NewR), true);
            r.style.marginLeft = 10;
            row.Add(r);
            if (action != null)
            {
                action.style.flexShrink = 0; action.style.marginLeft = 12;
                row.Add(action);
            }
            // beside a button only the words carry the tip: a tap on the button must not open it too
            Kit.Tip(action != null ? col : row, () => c.Why + "\nRe-run of the rating formula with only this change, against the market at launch.");
            return row;
        }

        /// <summary>
        /// Under the first fix, when the player can make it today: what this phone would have scored, what the same change would
        /// score as the next phone (now, and once the same-band markdown is over, with its date), and the button that starts it.
        /// Only the tap creates a design. beside: the button sits to the right of the text instead of under it.
        /// </summary>
        public static VisualElement TryRow(ReviewFacts f, ReviewFacts.Counterfactual c, Action close, bool beside)
        {
            var p = f.P;
            var box = new VisualElement();
            box.name = "cf-try-box";
            box.style.flexDirection = beside ? FlexDirection.Row : FlexDirection.Column;
            box.style.alignItems = beside ? Align.Center : Align.Stretch;
            box.style.paddingLeft = 42; box.style.paddingRight = 12;   // under the row's title, past its arrow
            box.style.paddingBottom = Theme.T.GapS; box.style.marginBottom = Theme.T.GapS;
            box.style.borderBottomWidth = 1; box.style.borderBottomColor = Theme.Hairline;

            var draft = SuccessorFlow.Draft(f.G, p);
            var text = Kit.Col(4);
            text.style.flexGrow = beside ? 1 : 0; text.style.flexShrink = 1; text.style.minWidth = 0;
            BenchScreen.DraftFix fit;
            var est = SuccessorFlow.Estimate(f.G, p, c, out fit);
            string price = Game.Money(draft != null ? draft.PlannedPrice : p.Design.PlannedPrice);
            string now = est.Now.ToString("0.0");
            string scores = est.Waits
                ? "about " + now + " now, " + est.Later.ToString("0.0") + " from " + SuccessorFlow.Month(est.LaterWeek) + ", when buyers are ready for another " + Defs.BandNames[(int)est.Band] + " phone. Both against today's rivals."
                : "about " + now + ", against today's rivals.";
            bool same = draft == null && !est.Waits && now == c.NewR.ToString("0.0");
            if (!same) text.Add(Kit.Text("This phone would have scored " + c.NewR.ToString("0.0") + ".", Theme.FsSmall));
            string next = same ? "Your next phone at " + price + " would score about " + now + " too, against today's rivals."
                : draft == null ? "As your next phone at " + price + ": " + scores
                : fit == BenchScreen.DraftFix.Has ? "Your " + draft.Name + " at " + price + " has this already: " + scores
                : fit == BenchScreen.DraftFix.NoGain ? "It would not lift your " + draft.Name + " at " + price + ": " + scores
                : "Your " + draft.Name + " at " + price + " with this change: " + scores;
            var nl = Kit.Text(next, Theme.FsSmall);
            nl.name = "cf-next";
            text.Add(nl);
            if (draft != null && fit == BenchScreen.DraftFix.Marked) text.Add(Kit.Dim("It opens as you left it. The change is only marked.", Theme.FsSmall));
            Kit.Tip(text, () => NextTip(est));
            box.Add(text);

            var b = TryButton(p, c, close, draft != null ? "Open " + draft.Name : "Try it on the bench", Kit.BtnKind.Primary);
            b.name = "cf-try";
            b.style.flexShrink = 0;
            if (beside) b.style.marginLeft = Theme.T.Gap;
            else { b.style.marginTop = Theme.T.GapS; b.style.alignSelf = Align.FlexStart; }
            box.Add(b);
            return box;
        }

        private static Button TryButton(Product p, ReviewFacts.Counterfactual c, Action close, string text, Kit.BtnKind kind)
        {
            int id = p.Id;
            return Kit.Button(text, () => { close?.Invoke(); SuccessorFlow.Start(id, c); }, kind);
        }

        /// <summary>A later fix the player can also make today: the same way onto the bench, with its two scores in one line.</summary>
        public static VisualElement TryRowShort(ReviewFacts f, ReviewFacts.Counterfactual c, Action close)
        {
            var draft = SuccessorFlow.Draft(f.G, f.P);
            BenchScreen.DraftFix fit;
            var est = SuccessorFlow.Estimate(f.G, f.P, c, out fit);
            if (fit != BenchScreen.DraftFix.Marked) return CounterfactualRow(c, fit == BenchScreen.DraftFix.Has ? draft.Name + " has this already." : "It would not lift " + draft.Name + " as it is now.");
            string line = (draft != null ? draft.Name + " with it" : "Your next phone") + ": about " + est.Now.ToString("0.0")
                + (est.Waits ? " now, " + est.Later.ToString("0.0") + " from " + SuccessorFlow.Month(est.LaterWeek) : "");
            var b = TryButton(f.P, c, close, draft != null ? "Open" : "Try it", Kit.BtnKind.Normal);
            b.name = "cf-try-more";
            return CounterfactualRow(c, line, b);
        }

        /// <summary>Why the next phone scores differently from the one already launched.</summary>
        private static string NextTip(SuccessorEstimate e)
        {
            var sb = new System.Text.StringBuilder("An estimate for a new phone with this change, against the phones on sale today. Rivals will have moved by the time it launches.");
            var r = e.NowReview;
            sb.Append("\nNewcomer bonus left: ").Append(ReviewFacts.Sg(r.Newcomer));
            if (r.NoUpgrade < 0) sb.Append("\nNo real upgrade, under 10% better than the last one: ").Append(ReviewFacts.Sg(r.NoUpgrade));
            if (r.Cooldown < 0) sb.Append("\nSoon after your last phone in this band: ").Append(ReviewFacts.Sg(r.Cooldown)).Append(" now, gone by ").Append(Game.DateString(e.LaterWeek));
            sb.Append("\nThe soonest it could be on sale is ").Append(Game.DateString(e.EarliestWeek)).Append('.');
            return sb.ToString();
        }

        public static VisualElement AxisRow(ReviewFacts f, int k)
        {
            var rv = f.Rv;
            var row = new VisualElement();
            ReadOnlyRow(row);
            row.style.paddingTop = 6; row.style.paddingBottom = 6;
            var name = Kit.Caps(Defs.AxisNames[k], Theme.Axis[k]);
            name.style.width = 92; name.style.flexShrink = 0;
            row.Add(name);
            var bar = new Kit.Bar(Theme.Axis[k], 8);
            bar.style.flexGrow = 1;
            bar.SetValue((float)(rv.R_k[k] / 2.0));
            bar.SetMarker(0.5f);
            row.Add(bar);
            var pct = Kit.Display(ReviewFacts.Pct(rv.R_k[k]), Theme.FsSmall, rv.R_k[k] < 1 ? Theme.Warn : Theme.Text, true);
            pct.style.width = 58; pct.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(pct);
            var w = Kit.Dim("weight " + ReviewFacts.Pct(f.Omega[k]), Theme.FsTiny);
            w.style.whiteSpace = WhiteSpace.NoWrap; w.style.flexShrink = 0;
            w.style.width = 80; w.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(w);
            Kit.Tip(row, () => Defs.AxisNames[k] + ": " + f.P.Axis[k].ToString("0") + " points against a " + f.BandName + " median of " + rv.Med[k].ToString("0") + " at launch (" + ReviewFacts.Pct(rv.R_k[k]) + ", capped at 200%).\n"
                + f.BandName + " buyers weight it " + ReviewFacts.Pct(f.Omega[k]) + " of the Score index. The white tick is the median.");
            return row;
        }

        /// <summary>
        /// A row that only explains (no action). Mouse: df-row (hover). Touch: a plain flex row, so a tap opens its tip
        /// instead of needing a long-press (Kit.Tip treats df-row as having its own action).
        /// </summary>
        public static void ReadOnlyRow(VisualElement row)
        {
            if (!Layout.Touch) { row.AddToClassList("df-row"); return; }
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = 44;
            row.style.paddingLeft = row.style.paddingRight = 8;
        }

        public static VisualElement Panel(string caps, float pad = 20)
        {
            var c = Kit.Card(pad);
            c.style.backgroundColor = Theme.Hex(0x161A20);
            c.Add(Kit.Caps(caps, Theme.Amber));
            c.Add(Kit.Fixed(-1, 12));
            return c;
        }
    }
}
