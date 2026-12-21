using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Confetti: a capped list of paper flecks drawn with Painter2D (cap 200). Burst() throws a handful
    /// from a point; the element animates itself while any are alive.
    /// </summary>
    public sealed class Confetti : Drawn
    {
        public const int Cap = 200;

        private struct P { public Vector2 Pos, Vel; public float Rot, Spin, Life, Max, W, H; public Color C; }
        private readonly List<P> _ps = new List<P>();
        private IVisualElementScheduledItem _tick;
        private float _last;
        private readonly System.Random _rng = new System.Random(4242);
        /// <summary>Size of the throw and the flecks (1 = a 1080 u tall stage; about 0.5 on a phone).</summary>
        public float Scale = 1;

        public Confetti()
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.right = 0; style.top = 0; style.bottom = 0;
        }

        private float R(float a, float b) { return a + (float)_rng.NextDouble() * (b - a); }

        public void Burst(Vector2 at, IList<Color> colors, int count = 90)
        {
            for (int i = 0; i < count && _ps.Count < Cap; i++)
            {
                float ang = R(-160, -20) * Mathf.Deg2Rad;
                float sp = R(260, 720) * Scale;
                _ps.Add(new P
                {
                    Pos = at + new Vector2(R(-20, 20), R(-10, 10)),
                    Vel = new Vector2(Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp),
                    Rot = R(0, 360), Spin = R(-540, 540),
                    Life = 0, Max = R(1.6f, 2.6f),
                    W = R(6, 12) * Mathf.Max(0.6f, Scale), H = R(3, 6) * Mathf.Max(0.6f, Scale),
                    C = colors[_rng.Next(colors.Count)],
                });
            }
            _last = Time.unscaledTime;
            if (_tick == null) _tick = schedule.Execute(Step).Every(16);
            else _tick.Resume();
        }

        private void Step()
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - _last, 0, 0.05f);
            _last = now;
            for (int i = _ps.Count - 1; i >= 0; i--)
            {
                var p = _ps[i];
                p.Life += dt;
                if (p.Life >= p.Max) { _ps.RemoveAt(i); continue; }
                p.Vel.y += 900 * Scale * dt;      // gravity
                p.Vel *= Mathf.Pow(0.35f, dt);     // air drag
                p.Vel.x += Mathf.Sin(p.Life * 7 + p.Rot) * 40 * Scale * dt;   // flutter
                p.Pos += p.Vel * dt;
                p.Rot += p.Spin * dt;
                _ps[i] = p;
            }
            MarkDirtyRepaint();
            if (_ps.Count == 0) _tick.Pause();
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            foreach (var q in _ps)
            {
                float a = 1 - Mathf.Clamp01((q.Life - q.Max * 0.7f) / (q.Max * 0.3f));
                float flip = Mathf.Abs(Mathf.Cos(q.Life * 9 + q.Rot));   // the paper turning over
                float rad = q.Rot * Mathf.Deg2Rad;
                var ax = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * q.W * 0.5f;
                var ay = new Vector2(-Mathf.Sin(rad), Mathf.Cos(rad)) * q.H * 0.5f * Mathf.Max(0.15f, flip);
                p.fillColor = new Color(q.C.r, q.C.g, q.C.b, q.C.a * a);
                p.BeginPath();
                p.MoveTo(q.Pos - ax - ay); p.LineTo(q.Pos + ax - ay); p.LineTo(q.Pos + ax + ay); p.LineTo(q.Pos - ax + ay);
                p.ClosePath(); p.Fill();
            }
        }
    }

    /// <summary>A plinth with a light shaft from above, lit in its owner's colour (drawn behind the device).</summary>
    public sealed class Plinth : Drawn
    {
        public Color Owner = Theme.Amber;
        public float Shaft;      // 0..1 the winner's light
        public float Dim;        // 0..1 losers fade back
        public float PlinthTop = 0.72f;   // fraction of height where the plinth top sits

        public Plinth() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            float cx = r.center.x;
            float top = r.yMin + r.height * PlinthTop;
            float w = r.width * 0.62f;
            // light shaft: stacked translucent trapezoids, widest and faintest outside
            if (Shaft > 0.001f)
            {
                for (int i = 0; i < 6; i++)
                {
                    float k = i / 5f;
                    float tw = Mathf.Lerp(r.width * 0.10f, r.width * 0.28f, k);
                    float bw = Mathf.Lerp(w * 0.55f, w * 0.95f, k);
                    p.fillColor = new Color(1f, 0.95f, 0.82f, Shaft * 0.05f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx - tw / 2, r.yMin)); p.LineTo(new Vector2(cx + tw / 2, r.yMin));
                    p.LineTo(new Vector2(cx + bw / 2, top)); p.LineTo(new Vector2(cx - bw / 2, top));
                    p.ClosePath(); p.Fill();
                }
                // pool of light on the plinth top
                for (int i = 4; i >= 1; i--) Ellipse(p, new Vector2(cx, top), w * 0.5f * (0.6f + 0.12f * i), 14 + 4 * i, new Color(1f, 0.92f, 0.75f, Shaft * 0.06f));
            }
            float fade = 1 - 0.55f * Dim;
            // floor shadow
            Ellipse(p, new Vector2(cx, r.yMax - 6), w * 0.62f, 10, new Color(0, 0, 0, 0.45f * fade));
            // plinth body
            var body = new Rect(cx - w / 2, top, w, r.yMax - 10 - top);
            p.fillColor = Mul(Theme.Hex(0x2A303A), fade);
            p.BeginPath();
            p.MoveTo(new Vector2(body.xMin, body.yMin)); p.LineTo(new Vector2(body.xMax, body.yMin));
            p.LineTo(new Vector2(body.xMax - 8, body.yMax)); p.LineTo(new Vector2(body.xMin + 8, body.yMax));
            p.ClosePath(); p.Fill();
            // lit left face, shaded right face (key light from the top left)
            p.fillColor = new Color(1, 1, 1, 0.05f * fade);
            p.BeginPath();
            p.MoveTo(new Vector2(body.xMin, body.yMin)); p.LineTo(new Vector2(body.xMin + w * 0.3f, body.yMin));
            p.LineTo(new Vector2(body.xMin + w * 0.3f, body.yMax)); p.LineTo(new Vector2(body.xMin + 8, body.yMax));
            p.ClosePath(); p.Fill();
            p.fillColor = new Color(0, 0, 0, 0.2f);
            p.BeginPath();
            p.MoveTo(new Vector2(body.xMax - w * 0.25f, body.yMin)); p.LineTo(new Vector2(body.xMax, body.yMin));
            p.LineTo(new Vector2(body.xMax - 8, body.yMax)); p.LineTo(new Vector2(body.xMax - w * 0.25f, body.yMax));
            p.ClosePath(); p.Fill();
            // top face and the owner's light strip
            Ellipse(p, new Vector2(cx, top), w / 2, 12, Mul(Theme.Hex(0x3A424F), fade));
            p.fillColor = new Color(Owner.r, Owner.g, Owner.b, 0.85f * fade);
            p.BeginPath();
            float sy = top + (body.height) * 0.28f;
            p.MoveTo(new Vector2(body.xMin + 4, sy)); p.LineTo(new Vector2(body.xMax - 4, sy));
            p.LineTo(new Vector2(body.xMax - 5, sy + 4)); p.LineTo(new Vector2(body.xMin + 5, sy + 4));
            p.ClosePath(); p.Fill();
            Ellipse(p, new Vector2(cx, sy + 2), w * 0.5f, 10, new Color(Owner.r, Owner.g, Owner.b, 0.12f * fade));
        }

        private static Color Mul(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, c.a); }

        private static void Ellipse(Painter2D p, Vector2 c, float rx, float ry, Color col)
        {
            const float k = 0.5523f;
            p.fillColor = col;
            p.BeginPath();
            p.MoveTo(c + new Vector2(rx, 0));
            p.BezierCurveTo(c + new Vector2(rx, ry * k), c + new Vector2(rx * k, ry), c + new Vector2(0, ry));
            p.BezierCurveTo(c + new Vector2(-rx * k, ry), c + new Vector2(-rx, ry * k), c + new Vector2(-rx, 0));
            p.BezierCurveTo(c + new Vector2(-rx, -ry * k), c + new Vector2(-rx * k, -ry), c + new Vector2(0, -ry));
            p.BezierCurveTo(c + new Vector2(rx * k, -ry), c + new Vector2(rx, -ry * k), c + new Vector2(rx, 0));
            p.ClosePath(); p.Fill();
        }
    }

    /// <summary>The envelope for the 0.8 s beat: a paper envelope whose flap opens (Open 0..1).</summary>
    public sealed class Envelope : Drawn
    {
        public float Open;
        public Envelope() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            var b = new Rect(r.xMin + 4, r.yMin + r.height * 0.3f, r.width - 8, r.height * 0.66f);
            FillRoundRect(p, new Rect(b.x + 4, b.y + 8, b.width, b.height), 6, new Color(0, 0, 0, 0.35f));
            FillRoundRect(p, b, 6, Theme.Paper);
            // card peeking out as it opens
            if (Open > 0.3f)
            {
                float k = Mathf.Clamp01((Open - 0.3f) / 0.7f);
                FillRoundRect(p, new Rect(b.x + 14, b.y - b.height * 0.45f * k, b.width - 28, b.height * 0.7f), 4, Color.white);
                FillRoundRect(p, new Rect(b.x + 30, b.y - b.height * 0.45f * k + 14, b.width - 60, 6), 3, Theme.Amber);
            }
            // folds
            Line(p, new Vector2(b.xMin, b.yMax), new Vector2(b.center.x, b.center.y + 6), Theme.Hex(0xD8D1C3), 2);
            Line(p, new Vector2(b.xMax, b.yMax), new Vector2(b.center.x, b.center.y + 6), Theme.Hex(0xD8D1C3), 2);
            // flap: folds up and over as it opens
            float tip = Mathf.Lerp(b.center.y + 8, b.yMin - b.height * 0.55f, Open);
            p.fillColor = Open < 0.5f ? Theme.Hex(0xE9E2D4) : Theme.Hex(0xDCD4C4);
            p.BeginPath();
            p.MoveTo(new Vector2(b.xMin, b.yMin)); p.LineTo(new Vector2(b.xMax, b.yMin)); p.LineTo(new Vector2(b.center.x, tip));
            p.ClosePath(); p.Fill();
            // wax seal
            if (Open < 0.4f) Circle(p, new Vector2(b.center.x, Mathf.Lerp(b.center.y + 4, b.yMin, Open * 2.5f)), 12, Theme.Red);
        }
    }

    /// <summary>
    /// Expo night (§11.4, §13.3 moment 6): the year's revenue chart draws, then for each award in
    /// G.LastAwards three nominees on plinths, an envelope beat and the winner lifting into a light
    /// shaft with one confetti burst; the "why" line if you lost. A click finishes the current award,
    /// a second click moves on; Esc ends the night.
    /// </summary>
    public static class ExpoNight
    {
        private static readonly string[] Criteria =
        {
            "Highest review score among this year's launches",
            "The strongest value for money",
            "The best build against its band, rated 7 or more",
            "The most first-ever technology",
        };

        [AppInit]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.ExpoAwards] = (sh, e) =>
            {
                var g = Session.G;
                if (g == null || g.LastAwards.Count == 0 || !Play(sh))
                    sh.Toast(e.Text, Theme.Amber, IconKind.Trophy);
            };
        }

        /// <summary>Plays the awards in G.LastAwards. Returns false if there are none or set pieces are off.</summary>
        public static bool Play(Shell shell)
        {
            var g = Session.G;
            if (g == null || g.LastAwards.Count == 0) return false;
            var awards = new List<Game.AwardResult>(g.LastAwards);
            int year = g.Year;
            return SetPiece.Run(shell, stage => Build(stage, g, awards, year));
        }

        private sealed class Night
        {
            public SetPieceStage Stage;
            public Game G;
            public List<Game.AwardResult> Awards;
            public int Year;
            public bool Short;
            public VisualElement Content;
            public Confetti Confetti;
            public VisualElement Hint;
            public int Index = -1;
            public bool AwardEnded;
            public float EndedAt;
            public int Wins;
            public bool Finale;
        }

        /// <summary>The composition for the current safe size (LAYOUT §4.10): today's on a full 1920 x 1080, else from tokens.</summary>
        private struct Geo
        {
            public bool Full, Compact;
            public Vector2 O;            // the 1920 x 1080 frame's origin in Safe (Full only)
            public float TitleTop, TitleFs, RowBottom, WhyBottom, WhySide, ColW, ColMargin, StageH, DevView, Env;
        }

        private static Geo Measure(SetPieceStage st)
        {
            float W = st.W, H = st.H;
            var g = new Geo();
            g.Full = st.Wide && W >= 1900 && H >= 1040;
            g.Compact = st.Compact || H < 560 || W < 760;
            if (g.Full)
            {
                g.O = new Vector2((W - 1920) / 2, (H - 1080) / 2);
                g.TitleTop = g.O.y + 84; g.TitleFs = 60; g.RowBottom = H - (g.O.y + 930); g.WhyBottom = H - (g.O.y + 1000); g.WhySide = g.O.x + 200;
                g.ColW = 360; g.ColMargin = 30; g.StageH = 470; g.DevView = 280; g.Env = 1;
                return g;
            }
            g.TitleFs = Theme.FsGiant;   // 48 Compact, 72 Regular (never below 32: it wraps instead)
            float titleBlock, captions;
            if (g.Compact)
            {
                g.TitleTop = Theme.T.FsTiny * 1.3f + 4; g.RowBottom = 40;   // under the caps line (they would touch at 640 u) g.WhyBottom = 0; g.WhySide = 0;
                g.ColMargin = 6;
                g.ColW = Mathf.Min(240, (W - 6 * g.ColMargin) / 3);
                titleBlock = Theme.T.FsTiny * 1.3f + Theme.T.FsGiant * 1.15f + Theme.T.Fs * 1.3f + 8;
                captions = Theme.T.FsBig * 1.2f + 2 * Theme.T.FsSmall * 1.3f + 8;
                g.Env = 0.6f;
            }
            else
            {
                g.TitleTop = 16; g.RowBottom = 84; g.WhyBottom = 16; g.WhySide = 80;
                g.ColMargin = 20;
                g.ColW = Mathf.Min(320, (W - 6 * g.ColMargin) / 3);
                titleBlock = Theme.T.FsTiny * 1.3f + Theme.T.FsGiant * 1.15f + Theme.T.Fs * 1.3f + 16;
                captions = Theme.T.FsBig * 1.2f + 2 * Theme.T.FsSmall * 1.3f + 12;
                g.Env = 0.85f;
            }
            g.StageH = Mathf.Clamp(H - g.RowBottom - captions - g.TitleTop - titleBlock - 8, 110, 470);
            g.DevView = Mathf.Min(g.ColW * 0.95f, g.StageH * 0.78f, 280);
            return g;
        }

        private static void Build(SetPieceStage stage, Game g, List<Game.AwardResult> awards, int year)
        {
            stage.BeginPhase("expo", 3);
            var n = new Night { Stage = stage, G = g, Awards = awards, Year = year, Short = stage.Short || stage.Reduced };
            BuildBase(n);

            // a tap moves on once an award has ended (the first tap of an award ends it: the stage's own skip)
            stage.Root.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is Button || stage.Guarded || SetPiece.FromTip(e.target as VisualElement, stage.Root)) return;
                if (n.AwardEnded && Tween.Now - n.EndedAt > 0.25f) NextAward(n);
            });

            if (n.Short) { stage.Done(); NextAward(n); return; }

            // intro: the year's revenue draws
            var geo = Measure(stage);
            var intro = Kit.Col(14);
            intro.style.position = Position.Absolute;
            if (geo.Full) { intro.style.left = geo.O.x + 200; intro.style.right = stage.W - (geo.O.x + 1720); intro.style.top = geo.O.y + 150; }
            else
            {
                intro.style.left = geo.Compact ? 0 : 80; intro.style.right = geo.Compact ? 0 : 80;
                intro.style.top = geo.Compact ? 24 : 48; intro.style.bottom = geo.Compact ? 0 : 32;
            }
            intro.pickingMode = PickingMode.Ignore;
            intro.Add(SetPiece.Headline("AWARDS NIGHT", SetPiece.Fs(72, Theme.FsGiant)));
            double rev = 0;
            var vals = new List<float>();
            foreach (var w in g.S.RevenueWeeks) { rev += w; vals.Add((float)w); }
            var sub = Kit.Text("Your year: " + Game.Money(rev) + " in revenue across the last 52 weeks. " + awards.Count + (awards.Count == 1 ? " award" : " awards") + " tonight.", Theme.Fs, Theme.TextDim);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            intro.Add(sub);
            var chart = new LineChart { Color = Theme.Company(g.S.CompanyColor), Area = true, LineWidth = geo.Compact ? 2 : 3 };
            if (geo.Full) chart.style.height = 300;
            else { chart.style.flexGrow = 1; chart.style.maxHeight = 420; chart.style.minHeight = 80; }
            chart.style.marginTop = Theme.Sp(30);
            if (vals.Count >= 2) chart.Set(vals);
            intro.Add(chart);
            n.Content.Add(intro);
            Tween.FadeIn(intro, 0.4f);
            if (vals.Count >= 2) chart.Animate();
            Sfx.Whoosh();
            stage.OnSkip = () => { n.AwardEnded = true; n.EndedAt = Tween.Now - 1; NextAward(n); };
            stage.Relayout = () => { BuildBase(n); NextAward(n); };
            stage.At(2.6f, () => { stage.Done(); NextAward(n); });
        }

        /// <summary>The night's frame: the hall glow (bleeds), the caps line, the content layer, confetti and the skip control.</summary>
        private static void BuildBase(Night n)
        {
            var stage = n.Stage;
            var geo = Measure(stage);
            var glow = new SetPiece.Glow { Color = Theme.Amber, Strength = 0.6f };
            glow.style.position = Position.Absolute;
            glow.style.left = Length.Percent(10); glow.style.right = Length.Percent(10); glow.style.top = Length.Percent(-30); glow.style.bottom = Length.Percent(30);
            stage.Back.Add(glow);
            var caps = Kit.Caps("Pocket Expo " + n.Year + " · awards night", Theme.Amber);
            caps.style.position = Position.Absolute;
            caps.style.left = geo.Full ? geo.O.x + 80 : 0; caps.style.top = geo.Full ? geo.O.y + 36 : 0;
            stage.Safe.Add(caps);

            n.Content = SetPiece.Fill();
            n.Content.pickingMode = PickingMode.Ignore;
            stage.Safe.Add(n.Content);
            n.Confetti = new Confetti { Scale = Mathf.Clamp(stage.H / 1000f, 0.45f, 1f) };
            stage.Safe.Add(n.Confetti);
            n.Hint = stage.SkipControl();
            if (n.Finale) n.Hint.style.display = DisplayStyle.None;
        }

        private static void NextAward(Night n)
        {
            if (!n.Stage.Alive) return;
            n.Index++;
            n.Content.Clear();
            n.AwardEnded = false;
            if (n.Index >= n.Awards.Count) { Finale(n); return; }
            var a = n.Awards[n.Index];
            n.Stage.BeginPhase("expo.award", int.MaxValue);
            ShowAward(n, a, Criteria[Mathf.Clamp(AwardIndex(a.Award), 0, Criteria.Length - 1)]);
        }

        private static int AwardIndex(string award)
        {
            switch (award)
            {
                case "Device of the Year": return 0;
                case "Best Value": return 1;
                case "Design": return 2;
                case "Innovator": return 3;
                default: return 0;
            }
        }

        private static string Metric(string award, Product p)
        {
            if (p.Review == null) return "";
            switch (AwardIndex(award))
            {
                case 1: return "Value " + Kit.Signed(p.Review.V, "0.00");
                case 2: return "Build ×" + p.Review.R_k[(int)Axis.Build].ToString("0.00");
                case 3: return "Firsts " + Kit.Signed(p.Review.FirstEver + p.Review.NewTier, "0.00");
                default: return "Rated " + p.Review.R.ToString("0.0");
            }
        }

        private static string WhyLine(Night n, Game.AwardResult a)
        {
            if (a.Winner.Owner < 0) return "";
            Product mine = null;
            foreach (var p in a.Nominees) if (p.Owner < 0) { mine = p; break; }
            string winner = n.G.OwnerName(a.Winner.Owner) + "'s " + a.Winner.Name;
            if (mine != null) return winner + " won at " + Metric(a.Award, a.Winner).ToLowerInvariant() + "; your " + mine.Name + " had " + Metric(a.Award, mine).ToLowerInvariant() + " at " + Game.Money(mine.Price) + ".";
            if (!string.IsNullOrEmpty(a.Why)) return "Your best entry missed the top three. " + a.Why;
            bool launched = false;
            foreach (var p in n.G.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && Market.YearOf(p.LaunchWeek) == n.Year) launched = true;
            if (launched && n.G.S.ExpoStand < 0) return "Only devices on a stand could enter. Take a stand when the invitation arrives in week 36.";
            return "";
        }

        private static void ShowAward(Night n, Game.AwardResult a, string criterion)
        {
            var stage = n.Stage;
            var g = n.G;
            bool relay = stage.Relaying;
            bool mineWon = a.Winner.Owner < 0;
            var host = n.Content;
            var geo = Measure(stage);
            stage.Relayout = () => { BuildBase(n); ShowAward(n, a, criterion); };
            stage.OnAdvance = () => { if (n.AwardEnded) NextAward(n); };

            var title = Kit.Col(4);
            title.style.position = Position.Absolute;
            title.style.left = 0; title.style.right = 0; title.style.top = geo.TitleTop;
            title.style.alignItems = Align.Center;
            title.pickingMode = PickingMode.Ignore;
            title.Add(Kit.Caps("Award " + (n.Index + 1) + " of " + n.Awards.Count, Theme.TextDim));
            var head = SetPiece.Headline(a.Award.ToUpperInvariant(), (int)geo.TitleFs);
            head.style.whiteSpace = WhiteSpace.Normal;
            if (!geo.Full) head.style.maxWidth = stage.W - 2 * stage.SkipReserve;
            title.Add(head);
            var crit = Kit.Text(criterion, Theme.Fs, Theme.TextDim);
            crit.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.Add(crit);
            host.Add(title);

            // nominees: winner in the middle when shown alone (short), otherwise in Core's order
            var noms = new List<Product>(a.Nominees);
            if (n.Short) noms = new List<Product> { a.Winner };
            var row = new VisualElement();
            row.style.position = Position.Absolute;
            row.style.left = 0; row.style.right = 0; row.style.bottom = geo.RowBottom;
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.FlexEnd;
            row.pickingMode = PickingMode.Ignore;
            host.Add(row);

            float sw = geo.ColW, sh = geo.StageH, dv = geo.DevView;
            float lift = 46 * dv / 280f;
            var cols = new List<VisualElement>();
            var plinths = new List<Plinth>();
            var devices = new List<VisualElement>();
            var winChips = new List<VisualElement>();
            int winIdx = 0;
            for (int i = 0; i < noms.Count; i++)
            {
                var p = noms[i];
                if (p == a.Winner) winIdx = i;
                var oc = Theme.OwnerColor(p.Owner, g.S.CompanyColor);
                var col = new VisualElement();
                col.style.width = sw; col.style.marginLeft = col.style.marginRight = geo.ColMargin;
                col.style.alignItems = Align.Center;
                col.pickingMode = PickingMode.Ignore;
                var stageBox = new VisualElement();
                stageBox.style.width = sw; stageBox.style.height = sh;
                stageBox.pickingMode = PickingMode.Ignore;
                var pl = new Plinth { Owner = oc };
                pl.style.position = Position.Absolute; pl.style.left = 0; pl.style.right = 0; pl.style.top = 0; pl.style.bottom = 0;
                stageBox.Add(pl);
                var dev = new SetPieceDeviceFront { Design = p.Design };
                dev.style.position = Position.Absolute;
                dev.style.width = dv; dev.style.height = dv;
                dev.style.left = (sw - dv) / 2;
                dev.style.top = sh * pl.PlinthTop + 4 - (p.Design != null ? SetPiece.BodyRect(p.Design, dv).yMax : dv * 0.93f);
                dev.pickingMode = PickingMode.Ignore;
                stageBox.Add(dev);
                var chip = Kit.Chip("WINNER", Theme.Amber, true);
                chip.style.position = Position.Absolute; chip.style.top = geo.Compact ? 0 : 30;
                var chipWrap = new VisualElement();
                chipWrap.style.position = Position.Absolute; chipWrap.style.left = 0; chipWrap.style.right = 0; chipWrap.style.top = geo.Compact ? 0 : 30;
                chipWrap.style.alignItems = Align.Center;
                chipWrap.pickingMode = PickingMode.Ignore;
                chip.style.position = Position.Relative; chip.style.top = 0;
                chipWrap.Add(chip);
                chipWrap.style.opacity = 0;
                stageBox.Add(chipWrap);
                col.Add(stageBox);
                var nm = Kit.Display(p.Name, Theme.FsBig, Theme.Text, true);
                nm.style.marginTop = Theme.Sp(8);
                col.Add(nm);
                col.Add(Kit.Display(g.OwnerName(p.Owner), Theme.FsSmall, oc));
                var met = Kit.Display(Metric(a.Award, p) + " · " + Game.Money(p.Price), Theme.FsSmall, Theme.TextDim);
                met.style.unityTextAlign = TextAnchor.MiddleCenter;
                col.Add(met);
                row.Add(col);
                cols.Add(col); plinths.Add(pl); devices.Add(dev); winChips.Add(chipWrap);
            }

            float ew = 180 * geo.Env, eh = 150 * geo.Env;
            float envTop = geo.Full ? geo.O.y + 240 : geo.TitleTop + Theme.T.FsTiny * 1.3f + Theme.T.FsGiant * 1.15f + Theme.T.Fs * 1.3f + 12;
            var env = new Envelope();
            env.style.position = Position.Absolute;
            env.style.width = ew; env.style.height = eh;
            env.style.left = Length.Percent(50); env.style.top = envTop;
            env.style.translate = new Translate(-ew / 2, 0);
            env.style.opacity = 0;
            host.Add(env);
            var envLine = Kit.Text("And the award goes to…", Theme.Fs, Theme.TextDim);
            envLine.style.opacity = 0;
            host.Add(SetPiece.Centered(envLine, envTop + eh + 10));

            var why = Kit.Text("", Theme.Fs, Theme.Warn);
            why.style.position = Position.Absolute; why.style.left = geo.WhySide; why.style.right = geo.WhySide; why.style.bottom = geo.WhyBottom;
            why.style.unityTextAlign = TextAnchor.MiddleCenter;
            host.Add(why);
            string whyText = WhyLine(n, a);

            bool lifted = false;
            Action lift_ = () =>
            {
                if (lifted) return;
                lifted = true;
                env.style.opacity = 0; envLine.style.opacity = 0;
                for (int i = 0; i < plinths.Count; i++)
                {
                    var pl = plinths[i]; var dev = devices[i];
                    if (i == winIdx)
                    {
                        if (relay) { dev.style.translate = new Translate(0, -lift); pl.Shaft = 1; pl.Redraw(); winChips[i].style.opacity = 1; }
                        else
                        {
                            Tween.To(0.7f, k => { dev.style.translate = new Translate(0, -lift * k); pl.Shaft = Mathf.Clamp01(k * 1.4f); pl.Redraw(); }, Tween.OutBack, null, 0, pl);
                            winChips[i].style.opacity = 1;
                            Tween.PopIn(winChips[i], 0.35f, 0.25f);
                        }
                    }
                    else
                    {
                        var c = cols[i];
                        if (relay) { pl.Dim = 1; pl.Redraw(); c.style.opacity = 0.45f; }
                        else Tween.To(0.5f, k => { pl.Dim = k; pl.Redraw(); c.style.opacity = 1 - 0.55f * k; }, Tween.OutCubic, null, 0, pl);
                    }
                }
                if (relay) return;
                n.Stage.Root.schedule.Execute(() =>
                {
                    if (!n.Stage.Alive || winIdx >= devices.Count) return;
                    var d = devices[winIdx].worldBound;
                    var origin = n.Confetti.worldBound.position;
                    var at = new Vector2(d.center.x, d.yMin + d.height * 0.35f) - origin;
                    var oc = Theme.OwnerColor(a.Winner.Owner, g.S.CompanyColor);
                    n.Confetti.Burst(at, new[] { oc, Theme.Amber, Theme.Paper, Theme.Hex(0xFFD166) }, mineWon ? 120 : 70);
                }).StartingIn(120);
                if (mineWon) { Sfx.Fanfare(); n.Wins++; } else Sfx.Thump();
            };
            Action showWhy = () =>
            {
                if (string.IsNullOrEmpty(whyText) || why.text == whyText) return;
                SetPiece.Type(why, whyText, 70);
            };
            Action end = () =>
            {
                if (n.AwardEnded) return;
                foreach (var c in cols) { Tween.Cancel(c); c.style.opacity = c == cols[winIdx] ? 1 : 0.45f; c.style.translate = new Translate(0, 0); }
                lift_();
                Tween.Cancel(why);
                if (!string.IsNullOrEmpty(whyText)) { why.text = whyText; why.style.opacity = 1; }
                n.AwardEnded = true;
                n.EndedAt = Tween.Now;
                stage.Done();
                // move on by itself after a pause, unless the player already tapped on
                int idx = n.Index;
                stage.Root.schedule.Execute(() => { if (stage.Alive && n.Index == idx) NextAward(n); }).StartingIn(n.Short ? 1400 : 2600);
            };
            stage.OnSkip = end;

            if (relay) { n.AwardEnded = false; end(); return; }

            if (n.Short)
            {
                Tween.FadeIn(title, 0.2f);
                Tween.FadeIn(cols[0], 0.25f);
                stage.At(0.3f, lift_);
                stage.At(0.6f, showWhy);
                stage.At(1.5f, end);
                return;
            }

            Tween.PopIn(title, 0.4f);
            Sfx.Whoosh();
            for (int i = 0; i < cols.Count; i++)
            {
                var c = cols[i];
                c.style.opacity = 0;
                float rise = 60 * (geo.Compact ? 0.5f : 1f);
                Tween.To(0.55f, k => { c.style.opacity = k; c.style.translate = new Translate(0, rise * (1 - k)); }, Tween.OutQuint, null, 0.3f + 0.14f * i, c);
            }
            stage.At(1.4f, () =>
            {
                env.style.opacity = 1; envLine.style.opacity = 1;
                Tween.PopIn(env, 0.25f);
                Tween.To(0.8f, k => { env.Open = Mathf.Clamp01((k - 0.25f) / 0.75f); env.Redraw(); }, Tween.InOutCubic, null, 0, env);
            });
            stage.At(1.95f, () => Sfx.Stamp());
            stage.At(2.3f, lift_);
            stage.At(3.1f, showWhy);
            stage.At(string.IsNullOrEmpty(whyText) ? 3.4f : 4.6f, end);
        }

        private static void Finale(Night n)
        {
            var stage = n.Stage;
            if (!stage.Relaying) stage.BeginPhase("expo.finale", int.MaxValue);
            n.Finale = true;
            stage.Done();
            stage.Relayout = () => { BuildBase(n); Finale(n); };
            stage.OnAdvance = stage.Close;
            if (n.Hint != null) n.Hint.style.display = DisplayStyle.None;
            bool compact = stage.Compact || stage.H < 560;
            var c = Kit.Col(16);
            c.style.position = Position.Absolute;
            c.style.left = 0; c.style.right = 0; c.style.top = 0; c.style.bottom = 0;
            c.style.justifyContent = Justify.Center;
            c.style.alignItems = Align.Center;
            c.Add(Kit.Caps("Pocket Expo " + n.Year, Theme.Amber));
            var hl = SetPiece.Headline(n.Wins == 0 ? "NO TROPHIES THIS YEAR" : n.Wins == 1 ? "ONE TROPHY FOR THE SHELF" : n.Wins + " TROPHIES FOR THE SHELF", SetPiece.Fs(56, Theme.FsHuge), n.Wins > 0 ? Theme.Amber : Theme.Text);
            hl.style.whiteSpace = WhiteSpace.Normal;
            hl.style.maxWidth = stage.W - 2 * stage.SkipReserve;
            c.Add(hl);
            string sub = n.Wins > 0
                ? "Each win adds 5 points of brand awareness and 3 of loyalty in its band, and a trophy on the lab shelf."
                : "Rivals took every award. A device rated 8 or more, on a stand, is how you get on a plinth next year.";
            var sl = Kit.Text(sub, Theme.Fs, Theme.TextDim);
            sl.style.maxWidth = Mathf.Min(900, stage.W - 32); sl.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(sl);
            foreach (var a in n.Awards)
            {
                var r = Kit.Row(10);
                bool mine = a.Winner.Owner < 0;
                r.Add(new Icon(IconKind.Trophy, Theme.T.Icon, mine ? Theme.Amber : Theme.TextDim));
                r.Add(Kit.Text(a.Award + ": ", Theme.Fs, Theme.TextDim));
                r.Add(Kit.Strong(n.G.OwnerName(a.Winner.Owner) + " " + a.Winner.Name, Theme.Fs, Theme.OwnerColor(a.Winner.Owner, n.G.S.CompanyColor)));
                c.Add(r);
            }
            var b = Kit.Button("Back to the lab", () => stage.Close(), Kit.BtnKind.Primary);
            b.style.marginTop = Theme.Sp(20); if (!compact) b.style.minWidth = 240;
            c.Add(b);
            n.Content.pickingMode = PickingMode.Position;
            n.Content.Add(c);
            if (!stage.Relaying) Tween.FadeIn(c, 0.4f);
            n.AwardEnded = false;
        }
    }
}
