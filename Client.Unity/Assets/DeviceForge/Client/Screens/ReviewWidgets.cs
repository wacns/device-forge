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
        private const float AxisW = 30, LabelH = 46;
        private static readonly string[] TermPics = { "icons/stat_score", "icons/stat_price", "icons/state_warn", "icons/goal", "icons/state_new", "icons/calendar", "icons/stat_reach" };

        public int Count { get { return _cols.Count; } }

        public ReviewWaterfall(ReviewFacts f, float height = 300)
        {
            style.height = height;
            style.flexShrink = 0;
            style.backgroundColor = Theme.Well;
            Kit.Radius(this, 8);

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
                var l = Kit.Display(v.ToString(), Theme.FsTiny, v == 5 ? Theme.TextDim : Theme.TextDim);
                l.style.position = Position.Absolute;
                l.style.right = 8;
                l.style.top = Length.Percent((float)((_hi - v) / (_hi - _lo) * 100));
                l.style.translate = new Translate(0, Length.Percent(v >= _hi - 0.01 ? 0 : -50));   // the top figure stays inside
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

            AddCol("5.5", "Start", "icons/star", 0, Defs.RatingBase, Theme.TextDim, "Every phone starts at 5.5, the middle of the market. The terms move it from there.");
            run = Defs.RatingBase;
            for (int t = 0; t < steps.Count; t++)
            {
                double v = steps[t].Value;
                var c = Math.Abs(v) < 0.005 ? Theme.TextDim : v > 0 ? Theme.Lime : Theme.Red;
                int term = t;
                AddCol(Math.Abs(v) < 0.005 ? "0" : ReviewFacts.Sg(v), steps[t].Key, TermPics[t], run, run + v, c, null, () => f.TermTip(term));
                run += v;
            }
            if (Math.Abs(clamp) > 0.005)
            {
                AddCol(ReviewFacts.Sg(clamp), "Limit", "icons/state_lock", run, rv.R, Theme.TextDim, "Ratings are held between 1.0 and 10.0: " + f.Raw.ToString("0.00") + " shows as " + rv.R.ToString("0.0") + ".");
            }
            AddCol(rv.R.ToString("0.0"), "Score", "icons/star", 0, rv.R, Theme.RatingColor(rv.R), "The launch review: " + rv.R.ToString("0.0") + ". It is frozen; shelf appeal (Q, V and M against today's market) moves weekly.");
            Reveal(_cols.Count, false);
        }

        private void AddCol(string value, string name, string pic, double from, double to, Color color, string tip, Func<string> tipFn = null)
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
            var lab = SellUi.Flex(false);
            lab.style.height = LabelH;
            lab.pickingMode = PickingMode.Ignore;
            lab.Add(Kit.Pic(pic, Theme.T.StatPic));
            var word = Kit.Display(name, Theme.FsTiny, Theme.TextDim);
            word.style.whiteSpace = WhiteSpace.NoWrap;
            word.pickingMode = PickingMode.Ignore;
            lab.Add(word);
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
                SellUi.Show(c.Root, on);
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
                    Color c = new Color(1, 1, 1, v == 5 ? 0.22f : 0.08f);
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
                    for (float x = x0; x < x1; x += 6) Line(p, new Vector2(x, y), new Vector2(Mathf.Min(x + 3, x1), y), Theme.TextDim, 1);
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

        public ReviewRing(float size, string caption = "")
        {
            style.width = size; style.height = size;
            style.flexShrink = 0;
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            Ring = new Ring { Width = Mathf.Max(8, size * 0.075f), Track = Theme.Well };
            Ring.style.position = Position.Absolute;
            Ring.style.left = 0; Ring.style.right = 0; Ring.style.top = 0; Ring.style.bottom = 0;
            Ring.pickingMode = PickingMode.Ignore;
            Add(Ring);
            Number = Kit.Display("", Mathf.RoundToInt(size * 0.3f), Theme.Text, true);
            Number.style.unityTextAlign = TextAnchor.MiddleCenter;
            Number.pickingMode = PickingMode.Ignore;
            Add(Number);
            // a star says what the number is; the caption is for places that want the word too
            var star = Kit.Pic("icons/star", Mathf.Round(size * 0.2f));
            Insert(1, star);
            Caption = Kit.Display(caption, Theme.FsTiny, Theme.TextDim);
            Caption.style.display = string.IsNullOrEmpty(caption) ? DisplayStyle.None : DisplayStyle.Flex;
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
            Ring.Color = Theme.TextDim;
            Number.style.color = Theme.TextDim;
            Ring.Redraw();
        }
    }

    /// <summary>
    /// A reviewer's card: a portrait whose face shows the verdict, a star with the score, and the good and the bad point as a
    /// picture and a few words. On paper, the one light surface. It can start face down and Flip() over in the reveal.
    /// The full three lines are in <see cref="Lines"/> (the Reviews sheet shows them on a tap).
    /// </summary>
    public sealed class ReviewPersonaCard : VisualElement
    {
        public readonly VisualElement Face, Back;
        /// <summary>Quote: the good point. ButLine: the bad one. Closer: the verdict in one line, for tall cards only.</summary>
        public readonly Label Score, Quote, ButLine, Closer;
        public readonly VisualElement Stamp;
        public readonly VisualElement Portrait;
        public readonly ReviewLines.Lines Lines;
        public readonly double Value;
        public bool FaceUp { get; private set; }

        private static readonly Color PaperDim = Theme.Hex(0x5A5346);
        private static readonly Color PaperLine = Theme.Hex(0xD8D0C0);
        private static readonly Color[] Tiles = { Theme.Hex(0x4C6FD8), Theme.Hex(0xD98A2B), Theme.Hex(0x4B9A4E) };

        public ReviewPersonaCard(ReviewFacts f, int persona, float width, bool faceUp = true)
        {
            var pd = Defs.Personas[persona];
            Lines = ReviewLines.For(f, persona);
            Value = Math.Max(1, Math.Min(10, Lines.Score));
            style.width = width;
            style.flexShrink = 0;

            Face = new VisualElement();
            Face.style.flexGrow = 1;
            Face.style.backgroundColor = Theme.Paper;
            Kit.Radius(Face, 16);
            Kit.Pad(Face, Layout.Compact ? 8 : 12);
            Add(Face);

            Portrait = PortraitTile(ArtKeys.Persona(persona, Value), persona);
            Face.Add(Portrait);
            // the star stamp sits on the portrait's corner
            Stamp = new VisualElement();
            float stamp = Layout.Compact ? 48 : 64;
            Stamp.style.position = Position.Absolute;
            Stamp.style.right = -2; Stamp.style.bottom = -8;
            Stamp.style.width = stamp; Stamp.style.height = stamp;
            Stamp.style.backgroundColor = Theme.Well;
            Kit.Radius(Stamp, stamp / 2);
            Kit.Border(Stamp, Theme.RatingColor(Value), 3);
            Stamp.style.alignItems = Align.Center; Stamp.style.justifyContent = Justify.Center;
            Stamp.style.rotate = new Rotate(new Angle(-6));
            Score = Kit.Display(Value.ToString("0.0"), Layout.Compact ? Theme.FsBig : 26, Theme.RatingColor(Value), true);
            Stamp.Add(Score);
            Portrait.Add(Stamp);

            var outlet = Kit.Display(pd.Name, Theme.Fs, Theme.PaperInk, true);
            outlet.style.marginTop = 6;
            outlet.style.whiteSpace = WhiteSpace.NoWrap; outlet.style.overflow = Overflow.Hidden;
            Face.Add(outlet);
            Quote = Point(Lines.GoodPic, Lines.Good, "icons/state_ok");
            ButLine = Point(Lines.BadPic, Lines.Bad, Lines.NoBad ? "icons/state_ok" : "icons/state_bad");
            Closer = Kit.Text(Lines.Closer, Theme.FsSmall, PaperDim);
            Closer.style.marginTop = Theme.Sp(10);
            Closer.style.display = Layout.Compact ? DisplayStyle.None : DisplayStyle.Flex;
            Face.Add(Closer);

            Back = new VisualElement();
            Back.style.position = Position.Absolute;
            Back.style.left = 0; Back.style.right = 0; Back.style.top = 0; Back.style.bottom = 0;
            Kit.PaintGradient(Back, Color.Lerp(Tiles[persona % Tiles.Length], Color.white, 0.1f), Color.Lerp(Tiles[persona % Tiles.Length], Theme.Well, 0.35f));
            Back.style.backgroundColor = Tiles[persona % Tiles.Length];
            Kit.Radius(Back, 16);
            Back.style.alignItems = Align.Center; Back.style.justifyContent = Justify.Center;
            var hatch = new BackPattern();
            hatch.style.position = Position.Absolute;
            hatch.style.left = 10; hatch.style.right = 10; hatch.style.top = 10; hatch.style.bottom = 10;
            Back.Add(hatch);
            float size = Mathf.Clamp(width * 0.5f, 72, 150);
            Back.Add(Kit.Portrait(ArtKeys.Persona(persona), size, Theme.Paper, "icons/act_ask"));
            Back.pickingMode = PickingMode.Ignore;
            Add(Back);
            SetFace(faceUp);
        }

        /// <summary>A reviewer on a tile in their own colour, standing on its bottom edge.</summary>
        public static VisualElement PortraitTile(string key, int persona)
        {
            var c = Tiles[persona % Tiles.Length];
            var outer = new VisualElement();
            outer.pickingMode = PickingMode.Ignore;
            outer.style.flexGrow = 1; outer.style.flexShrink = 1;
            outer.style.minHeight = 56;
            var tile = new VisualElement();
            tile.pickingMode = PickingMode.Ignore;
            tile.style.position = Position.Absolute;
            tile.style.left = 0; tile.style.right = 0; tile.style.top = 0; tile.style.bottom = 0;
            tile.style.overflow = Overflow.Hidden;
            Kit.Radius(tile, 12);
            Kit.PaintGradient(tile, Color.Lerp(c, Color.white, 0.12f), Color.Lerp(c, Theme.Well, 0.3f));
            var p = new Picture(key);
            p.style.position = Position.Absolute;
            p.style.left = 0; p.style.right = 0; p.style.top = 4; p.style.bottom = 0;
            p.Anchor(BackgroundPositionKeyword.Center, BackgroundPositionKeyword.Bottom);
            tile.Add(p);
            outer.Add(tile);
            return outer;
        }

        private Label Point(string key, string words, string mark)
        {
            var r = SellUi.Flex();
            r.pickingMode = PickingMode.Ignore;
            r.style.marginTop = 4;
            var pic = Kit.Pic(key, Theme.T.StatPic);
            r.Add(pic);
            if (mark != key)
            {
                var m = Kit.Pic(mark, 14);
                m.style.position = Position.Absolute; m.style.left = Theme.T.StatPic - 10; m.style.bottom = -2;
                r.Add(m);
            }
            var l = Kit.Text(words, Theme.FsSmall, Theme.PaperInk);
            Fonts.ApplyBodySemi(l);
            l.style.marginLeft = 8; l.style.flexShrink = 1;
            r.Add(l);
            Face.Add(r);
            return l;
        }

        /// <summary>How a score of 5.5 became this reviewer's: each term times what the outlet cares about.</summary>
        public static string Sum(ReviewFacts f, int persona)
        {
            var sb = new System.Text.StringBuilder("From 5.5: ");
            bool any = false;
            for (int t = 0; t < ReviewFacts.Terms.Length; t++)
            {
                double c = ReviewFacts.Weight(persona, t) * f.Term(t);
                if (Math.Abs(c) < 0.005) continue;
                if (any) sb.Append(", ");
                sb.Append(ReviewFacts.TermNames[t].ToLowerInvariant()).Append(' ').Append(ReviewFacts.Sg(c));
                any = true;
            }
            return sb.Append(". Each outlet cares more about some things; the three scores together make the review.").ToString();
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

            protected override void Draw(Painter2D p, Rect r) { StrokeRoundRect(p, r, 10, new Color(1, 1, 1, 0.35f), 2); }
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
                var l = Kit.Display(Game.Money(v), Theme.FsTiny, Theme.TextDim);
                l.style.position = Position.Absolute;
                l.style.left = Length.Percent(i * 25f);
                l.style.bottom = -26;
                l.style.translate = new Translate(Length.Percent(i == 0 ? 0 : i == 4 ? -100 : -50), 0);
                plot.Add(l);
                double yv = yLo + (yHi - yLo) * i / 4;
                var ly = Kit.Display(yv.ToString("0"), Theme.FsTiny, Theme.TextDim);
                ly.style.position = Position.Absolute;
                ly.style.left = -40; ly.style.width = 32;
                ly.style.unityTextAlign = TextAnchor.MiddleRight;
                ly.style.top = Length.Percent(100 - i * 25f);
                ly.style.translate = new Translate(0, Length.Percent(-50));
                plot.Add(ly);
            }
            var xl = Kit.Dim("Price", Theme.FsTiny);
            xl.style.position = Position.Absolute; xl.style.right = 6; xl.style.bottom = 3;
            plot.Add(xl);
            var yl = Kit.Dim("Quality", Theme.FsTiny);
            yl.style.position = Position.Absolute; yl.style.left = 6; yl.style.top = 4;
            plot.Add(yl);

            // the median value line label at its right end
            double yAtHi = slope * hi;
            if (slope > 0)
            {
                var vl = Kit.Dim("fair price line", Theme.FsTiny);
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
                var col = SellUi.OwnerColor(q.Owner, companyColor);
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
                name.style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.8f);   // the panel colour: lines pass behind the name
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
        /// <summary>One suggestion on a line: its picture, two or three words, and the score this phone would have had.</summary>
        public static VisualElement CounterfactualRow(ReviewFacts.Counterfactual c)
        {
            var row = SellUi.Flex();
            row.style.minHeight = 44;
            row.Add(Kit.Pic(c.Picture ?? "icons/stat_score", 40));
            var l = Kit.Display(c.Short ?? c.Label, Theme.Fs, Theme.Text, true);
            l.style.marginLeft = 8; l.style.flexGrow = 1; l.style.flexShrink = 1;
            row.Add(l);
            row.Add(ScoreTo(c.NewR - c.Delta, c.NewR));
            Kit.Tip(row, () => c.Label + ": " + c.Detail + ". " + c.Why);
            return row;
        }

        /// <summary>"5.9 → 6.8" on a dark pill.</summary>
        public static VisualElement ScoreTo(double from, double to)
        {
            var w = Kit.Well(4);
            w.style.flexDirection = FlexDirection.Row; w.style.alignItems = Align.Center;
            w.style.paddingLeft = 6; w.style.paddingRight = 8;
            w.style.flexShrink = 0;
            w.Add(Kit.Pic("icons/star", Theme.T.ChipPic));
            var a = Kit.Display(from.ToString("0.0"), Theme.FsSmall, Theme.TextDim);
            a.style.marginLeft = 4;
            w.Add(a);
            var arrow = new Icon(IconKind.Arrow, 14, Theme.Lime);
            arrow.style.marginLeft = 4; arrow.style.marginRight = 4;
            w.Add(arrow);
            w.Add(Kit.Display(to.ToString("0.0"), Theme.Fs, Theme.RatingColor(to), true));
            return w;
        }

        /// <summary>
        /// A fix as a picture card: what to change, the score this phone would have had, what the next phone would get with
        /// it, and a button that opens it on the bench when it can be made today. Only the tap creates a design.
        /// </summary>
        public static VisualElement TryCard(Shell shell, ReviewFacts f, ReviewFacts.Counterfactual c, Action close, bool lead, float pic = -1)
        {
            var p = f.P;
            var card = new Kit.PicCard(c.Picture ?? "icons/stat_score", c.Short ?? c.Label, null, null, false, pic);
            card.style.justifyContent = Justify.Center;
            card.name = lead ? "cf-card" : "cf-card-more";
            var to = ScoreTo(f.Rv.R, c.NewR);
            to.style.marginTop = 4;
            card.Body.Add(to);
            var draft = SuccessorFlow.Draft(f.G, p);
            string whyNext = "";
            if (c.OnBench)
            {
                BenchScreen.DraftFix fit;
                var est = SuccessorFlow.Estimate(f.G, p, c, out fit);
                string who = draft != null ? draft.Name : "Your next phone";
                string price = Game.Money(draft != null ? draft.PlannedPrice : p.Design.PlannedPrice);
                whyNext = fit == BenchScreen.DraftFix.Has ? who + " has this already: about " + est.Now.ToString("0.0") + "."
                    : fit == BenchScreen.DraftFix.NoGain ? "It would not lift " + who + " as it is now."
                    : who + " with it, at " + price + ": about " + est.Now.ToString("0.0") + (est.Waits ? " now, " + est.Later.ToString("0.0") + " from " + SuccessorFlow.Month(est.LaterWeek) + ", when buyers are ready for another one" : "") + ", against today's phones.";
                whyNext += NextTip(est);
                var next = Kit.Chip("parts/phone_unfinished", "≈ " + est.Now.ToString("0.0"));
                next.name = "cf-next";
                next.style.marginTop = 4;
                card.Body.Add(next);
                if (lead || fit == BenchScreen.DraftFix.Marked)
                {
                    int id = p.Id;
                    var b = Kit.ActionButton(draft != null ? "Open it" : "Try it", "icons/nav_bench", () => { close?.Invoke(); SuccessorFlow.Start(id, c); }, lead ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
                    b.name = lead ? "cf-try" : "cf-try-more";
                    b.style.marginTop = Theme.T.GapS + 2;
                    card.Body.Add(b);
                }
            }
            else if (c.NeedsResearch)
            {
                // the way to it, with its price in points: two taps from a bad review to a better part
                Upgrade big = null;
                if (c.Extra >= 0) big = f.G.ExtraOffers(null).Find(u => u.Extra == c.Extra);
                else if (c.Line.HasValue) big = f.G.Upgrades(c.Line.Value, null).Find(u => u.Big);
                var line = c.Line; int extra = c.Extra;
                var inv = Kit.ActionButton("Invent it", null, () => { if (extra >= 0) SellUi.OpenExtras(shell); else if (line.HasValue) SellUi.OpenLine(shell, line.Value); }, Kit.BtnKind.Normal,
                    big != null ? big.Rp.ToString("0") : null, "icons/rp");
                inv.name = "cf-invent";
                inv.style.marginTop = Theme.T.GapS + 2;
                card.Body.Add(inv);
            }
            else if (c.ByHand)
            {
                int id = p.Id;
                var nb = Kit.ActionButton(draft != null ? "Open it" : "Next phone", "icons/nav_bench", () => { close?.Invoke(); SuccessorFlow.Start(id); });
                nb.name = "cf-byhand";
                nb.style.marginTop = Theme.T.GapS + 2;
                card.Body.Add(nb);
            }
            var why = Kit.Why(() => SellUi.OpenWhy(shell, c.Short ?? c.Label, c.Picture, c.Label + ": " + c.Detail + ". " + c.Why, "This phone would have scored " + c.NewR.ToString("0.0") + " instead of " + f.Rv.R.ToString("0.0") + ", in the shops as they were at its launch.", whyNext));
            why.style.position = Position.Absolute;
            why.style.right = 0; why.style.top = 0;
            card.Add(why);
            return card;
        }

        /// <summary>Why the next phone scores differently from the one already launched.</summary>
        private static string NextTip(SuccessorEstimate e)
        {
            var sb = new System.Text.StringBuilder(" It counts");
            var r = e.NowReview;
            var parts = new List<string>();
            if (r.Newcomer > 0) parts.Add("the newcomer bonus " + ReviewFacts.Sg(r.Newcomer));
            if (r.NoUpgrade < 0) parts.Add("too little better than the last one " + ReviewFacts.Sg(r.NoUpgrade));
            if (r.Cooldown < 0) parts.Add("so soon after your last phone " + ReviewFacts.Sg(r.Cooldown) + ", gone by " + Game.DateString(e.LaterWeek));
            if (parts.Count == 0) return "";
            return sb.Append(' ').Append(string.Join(", ", parts)).Append('.').ToString();
        }

        /// <summary>One of the five things buyers look at: its picture, a bar with the usual level marked, and the percentage.</summary>
        public static VisualElement AxisRow(ReviewFacts f, int k)
        {
            var rv = f.Rv;
            var row = new VisualElement();
            ReadOnlyRow(row);
            row.style.paddingTop = 4; row.style.paddingBottom = 4;
            row.Add(Kit.Pic(ArtKeys.Axis(k), Theme.T.StatPic + 4));
            var bar = new Kit.Bar(Theme.Axis[k], 12, new Color(1, 1, 1, 0.10f));
            bar.style.flexGrow = 1; bar.style.marginLeft = 8;
            bar.SetValue((float)(rv.R_k[k] / 2.0));
            bar.SetMarker(0.5f);
            row.Add(bar);
            var pct = Kit.Display(ReviewFacts.Pct(rv.R_k[k]), Theme.Fs, rv.R_k[k] < 1 ? Theme.Warn : Theme.Text, true);
            pct.style.width = 54; pct.style.flexShrink = 0; pct.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(pct);
            Kit.Tip(row, () => char.ToUpperInvariant(ReviewFacts.AxisWords[k][0]) + ReviewFacts.AxisWords[k].Substring(1) + ": " + f.P.Axis[k].ToString("0") + " points, where " + rv.Med[k].ToString("0") + " was usual at this price (the white mark). It counts for " + ReviewFacts.Pct(f.Omega[k]) + " of the quality.");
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

        public static VisualElement Panel(string title, float pad = 20)
        {
            var c = Kit.Card(pad);
            c.Add(Kit.Display(title, Theme.Fs, Theme.Text, true));
            c.Add(Kit.Fixed(-1, 8));
            return c;
        }
    }
}
