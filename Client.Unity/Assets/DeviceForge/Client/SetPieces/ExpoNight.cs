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
                float sp = R(260, 720);
                _ps.Add(new P
                {
                    Pos = at + new Vector2(R(-20, 20), R(-10, 10)),
                    Vel = new Vector2(Mathf.Cos(ang) * sp, Mathf.Sin(ang) * sp),
                    Rot = R(0, 360), Spin = R(-540, 540),
                    Life = 0, Max = R(1.6f, 2.6f),
                    W = R(6, 12), H = R(3, 6),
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
                p.Vel.y += 900 * dt;              // gravity
                p.Vel *= Mathf.Pow(0.35f, dt);     // air drag
                p.Vel.x += Mathf.Sin(p.Life * 7 + p.Rot) * 40 * dt;   // flutter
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
            public int Index = -1;
            public bool AwardEnded;
            public float EndedAt;
            public int Wins;
        }

        private static void Build(SetPieceStage stage, Game g, List<Game.AwardResult> awards, int year)
        {
            stage.BeginPhase("expo", 3);
            var n = new Night { Stage = stage, G = g, Awards = awards, Year = year, Short = stage.Short || stage.Reduced };
            var root = stage.Root;

            // backdrop: a warm hall glow, the night's caps line
            var glow = new SetPiece.Glow { Color = Theme.Amber, Strength = 0.6f };
            glow.style.position = Position.Absolute;
            glow.style.left = Length.Percent(10); glow.style.right = Length.Percent(10); glow.style.top = Length.Percent(-30); glow.style.bottom = Length.Percent(30);
            root.Add(glow);
            var caps = Kit.Caps("Pocket Expo " + year + " · awards night", Theme.Amber);
            caps.style.position = Position.Absolute; caps.style.left = 80; caps.style.top = 36;
            root.Add(caps);

            n.Content = SetPiece.Fill();
            n.Content.pickingMode = PickingMode.Ignore;
            root.Add(n.Content);
            n.Confetti = new Confetti();
            root.Add(n.Confetti);
            root.Add(SetPiece.SkipHint());

            root.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is Button) return;
                if (n.AwardEnded && Tween.Now - n.EndedAt > 0.25f) NextAward(n);
            });

            if (n.Short) { stage.Done(); NextAward(n); return; }

            // intro: the year's revenue draws
            var intro = Kit.Col(14);
            intro.style.position = Position.Absolute;
            intro.style.left = 200; intro.style.right = 200; intro.style.top = 150;
            intro.pickingMode = PickingMode.Ignore;
            intro.Add(SetPiece.Headline("AWARDS NIGHT", 72));
            double rev = 0;
            var vals = new List<float>();
            foreach (var w in g.S.RevenueWeeks) { rev += w; vals.Add((float)w); }
            var sub = Kit.Text("Your year: " + Game.Money(rev) + " in revenue across the last 52 weeks. " + awards.Count + (awards.Count == 1 ? " award" : " awards") + " tonight.", Theme.Fs, Theme.TextDim);
            sub.style.unityTextAlign = TextAnchor.MiddleCenter;
            intro.Add(sub);
            var chart = new LineChart { Color = Theme.Company(g.S.CompanyColor), Area = true, LineWidth = 3 };
            chart.style.height = 300;
            chart.style.marginTop = 30;
            if (vals.Count >= 2) chart.Set(vals);
            intro.Add(chart);
            n.Content.Add(intro);
            Tween.FadeIn(intro, 0.4f);
            if (vals.Count >= 2) chart.Animate();
            Sfx.Whoosh();
            stage.OnSkip = () => { n.AwardEnded = true; n.EndedAt = Tween.Now - 1; NextAward(n); };
            stage.At(2.6f, () => { stage.Done(); NextAward(n); });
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
            bool mineWon = a.Winner.Owner < 0;
            var host = n.Content;

            var title = Kit.Col(4);
            title.style.position = Position.Absolute;
            title.style.left = 0; title.style.right = 0; title.style.top = 84;
            title.style.alignItems = Align.Center;
            title.pickingMode = PickingMode.Ignore;
            title.Add(Kit.Caps("Award " + (n.Index + 1) + " of " + n.Awards.Count, Theme.TextDim));
            title.Add(SetPiece.Headline(a.Award.ToUpperInvariant(), 60));
            title.Add(Kit.Text(criterion, Theme.Fs, Theme.TextDim));
            host.Add(title);

            // nominees: winner in the middle when shown alone (short), otherwise in Core's order
            var noms = new List<Product>(a.Nominees);
            if (n.Short) noms = new List<Product> { a.Winner };
            var row = new VisualElement();
            row.style.position = Position.Absolute;
            row.style.left = 0; row.style.right = 0; row.style.bottom = 150;
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.alignItems = Align.FlexEnd;
            row.pickingMode = PickingMode.Ignore;
            host.Add(row);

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
                col.style.width = 360; col.style.marginLeft = col.style.marginRight = 30;
                col.style.alignItems = Align.Center;
                col.pickingMode = PickingMode.Ignore;
                var stageBox = new VisualElement();
                stageBox.style.width = 360; stageBox.style.height = 470;
                stageBox.pickingMode = PickingMode.Ignore;
                var pl = new Plinth { Owner = oc };
                pl.style.position = Position.Absolute; pl.style.left = 0; pl.style.right = 0; pl.style.top = 0; pl.style.bottom = 0;
                stageBox.Add(pl);
                var dev = new SetPieceDeviceFront { Design = p.Design };
                dev.style.position = Position.Absolute;
                dev.style.width = 280; dev.style.height = 280;
                dev.style.left = 40; dev.style.top = 470 * pl.PlinthTop + 4 - (p.Design != null ? SetPiece.BodyRect(p.Design, 280).yMax : 260);
                dev.pickingMode = PickingMode.Ignore;
                stageBox.Add(dev);
                var chip = Kit.Chip("WINNER", Theme.Amber, true);
                chip.style.position = Position.Absolute; chip.style.top = 30; chip.style.alignSelf = Align.Center;
                chip.style.left = 180 - 44;
                chip.style.opacity = 0;
                stageBox.Add(chip);
                col.Add(stageBox);
                var nm = Kit.Display(p.Name, Theme.FsBig, Theme.Text, true);
                nm.style.marginTop = 8;
                col.Add(nm);
                col.Add(Kit.Display(g.OwnerName(p.Owner), Theme.FsSmall, oc));
                col.Add(Kit.Display(Metric(a.Award, p) + " · " + Game.Money(p.Price), Theme.FsSmall, Theme.TextDim));
                row.Add(col);
                cols.Add(col); plinths.Add(pl); devices.Add(dev); winChips.Add(chip);
            }

            var env = new Envelope();
            env.style.position = Position.Absolute;
            env.style.width = 180; env.style.height = 150;
            env.style.left = Length.Percent(50); env.style.top = 240;
            env.style.translate = new Translate(-90, 0);
            env.style.opacity = 0;
            host.Add(env);
            var envLine = Kit.Text("And the award goes to…", Theme.Fs, Theme.TextDim);
            envLine.style.position = Position.Absolute; envLine.style.left = 0; envLine.style.right = 0; envLine.style.top = 400;
            envLine.style.unityTextAlign = TextAnchor.MiddleCenter;
            envLine.style.opacity = 0;
            host.Add(envLine);

            var why = Kit.Text("", Theme.Fs, Theme.Warn);
            why.style.position = Position.Absolute; why.style.left = 200; why.style.right = 200; why.style.bottom = 80;
            why.style.unityTextAlign = TextAnchor.MiddleCenter;
            host.Add(why);
            string whyText = WhyLine(n, a);

            bool lifted = false;
            Action lift = () =>
            {
                if (lifted) return;
                lifted = true;
                env.style.opacity = 0; envLine.style.opacity = 0;
                for (int i = 0; i < plinths.Count; i++)
                {
                    var pl = plinths[i]; var dev = devices[i];
                    if (i == winIdx)
                    {
                        Tween.To(0.7f, k => { dev.style.translate = new Translate(0, -46 * k); pl.Shaft = Mathf.Clamp01(k * 1.4f); pl.Redraw(); }, Tween.OutBack, null, 0, pl);
                        winChips[i].style.opacity = 1;
                        Tween.PopIn(winChips[i], 0.35f, 0.25f);
                    }
                    else
                    {
                        var c = cols[i];
                        Tween.To(0.5f, k => { pl.Dim = k; pl.Redraw(); c.style.opacity = 1 - 0.55f * k; }, Tween.OutCubic, null, 0, pl);
                    }
                }
                n.Stage.Root.schedule.Execute(() =>
                {
                    if (!n.Stage.Alive || winIdx >= devices.Count) return;
                    var d = devices[winIdx].worldBound;
                    var origin = n.Stage.Root.worldBound.position;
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
                lift();
                Tween.Cancel(why);
                if (!string.IsNullOrEmpty(whyText)) { why.text = whyText; why.style.opacity = 1; }
                n.AwardEnded = true;
                n.EndedAt = Tween.Now;
                stage.Done();
                // move on by itself after a pause, unless the player already clicked on
                int idx = n.Index;
                stage.Root.schedule.Execute(() => { if (stage.Alive && n.Index == idx) NextAward(n); }).StartingIn(n.Short ? 1400 : 2600);
            };
            stage.OnSkip = end;

            if (n.Short)
            {
                Tween.FadeIn(title, 0.2f);
                Tween.FadeIn(cols[0], 0.25f);
                stage.At(0.3f, lift);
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
                Tween.To(0.55f, k => { c.style.opacity = k; c.style.translate = new Translate(0, 60 * (1 - k)); }, Tween.OutQuint, null, 0.3f + 0.14f * i, c);
            }
            stage.At(1.4f, () =>
            {
                env.style.opacity = 1; envLine.style.opacity = 1;
                Tween.PopIn(env, 0.25f);
                Tween.To(0.8f, k => { env.Open = Mathf.Clamp01((k - 0.25f) / 0.75f); env.Redraw(); }, Tween.InOutCubic, null, 0, env);
            });
            stage.At(1.95f, () => Sfx.Stamp());
            stage.At(2.3f, lift);
            stage.At(3.1f, showWhy);
            stage.At(string.IsNullOrEmpty(whyText) ? 3.4f : 4.6f, end);
        }

        private static void Finale(Night n)
        {
            var stage = n.Stage;
            stage.BeginPhase("expo.finale", int.MaxValue);
            stage.Done();
            var c = Kit.Col(16);
            c.style.position = Position.Absolute;
            c.style.left = 0; c.style.right = 0; c.style.top = 200;
            c.style.alignItems = Align.Center;
            c.Add(Kit.Caps("Pocket Expo " + n.Year, Theme.Amber));
            c.Add(SetPiece.Headline(n.Wins == 0 ? "NO TROPHIES THIS YEAR" : n.Wins == 1 ? "ONE TROPHY FOR THE SHELF" : n.Wins + " TROPHIES FOR THE SHELF", 56, n.Wins > 0 ? Theme.Amber : Theme.Text));
            string sub = n.Wins > 0
                ? "Each win adds 5 points of brand awareness and 3 of loyalty in its band, and a trophy on the lab shelf."
                : "Rivals took every award. A device rated 8 or more, on a stand, is how you get on a plinth next year.";
            var sl = Kit.Text(sub, Theme.Fs, Theme.TextDim);
            sl.style.maxWidth = 900; sl.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(sl);
            foreach (var a in n.Awards)
            {
                var r = Kit.Row(10);
                bool mine = a.Winner.Owner < 0;
                r.Add(new Icon(IconKind.Trophy, 22, mine ? Theme.Amber : Theme.TextFaint));
                r.Add(Kit.Text(a.Award + ": ", Theme.Fs, Theme.TextDim));
                r.Add(Kit.Strong(n.G.OwnerName(a.Winner.Owner) + " " + a.Winner.Name, Theme.Fs, Theme.OwnerColor(a.Winner.Owner, n.G.S.CompanyColor)));
                c.Add(r);
            }
            var b = Kit.Button("Back to the lab", () => stage.Close(), Kit.BtnKind.Primary);
            b.style.marginTop = 20; b.style.minWidth = 240;
            c.Add(b);
            n.Content.pickingMode = PickingMode.Position;
            n.Content.Add(c);
            Tween.FadeIn(c, 0.4f);
            n.AwardEnded = false;
        }
    }
}
