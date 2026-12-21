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
    /// Moment 2, Launch (GAME_DESIGN §13.3; 8 s the first time per venue, 2.5 s after). The slice's venue is
    /// the garage stage: lights down, a spotlight and a pedestal; the device rises; three callouts draw
    /// leader lines to its best parts; the price counter rolls down from the top of the band and locks with
    /// a thump; the hype meter fills; "On sale now". Then the Review reveal plays on the same stage.
    /// Only the player's launches get the show; rival launches stay toasts.
    /// </summary>
    public static class LaunchShow
    {
        private static readonly HashSet<int> Shown = new HashSet<int>();
        private static Game _shownFor;
        private static Shell _shell;

        [AppInit]
        private static void Init(Shell shell)
        {
            _shell = shell;
            Flows.Handlers[EventKind.Launched] = (s, e) =>
            {
                var g = Session.G;
                var p = g != null ? g.ProductById(e.ProductId) : null;
                if (p == null || p.Owner >= 0 || !Play(s, p.Id))
                    s.Toast(e.Text, p != null && p.Owner >= 0 ? Theme.OwnerColor(p.Owner, 0) : Theme.Lime, IconKind.Products, () => s.Show(ScreenId.Products));
            };
            // A launch committed when stock is already in goes on sale inside the verb, outside Tick, so its
            // Launched event never reaches Flows.HandleEvents. Catch it on the next state change instead.
            Session.OnChanged += CatchVerbLaunch;
        }

        private static void Sync(Game g)
        {
            if (_shownFor == g) return;
            _shownFor = g;
            Shown.Clear();
            if (g == null) return;
            foreach (var p in g.S.Products) if (p.LaunchWeek >= 0) Shown.Add(p.Id);
        }

        private static void CatchVerbLaunch()
        {
            var g = Session.G;
            if (g == null || _shell == null) return;
            if (_shownFor != g) { Sync(g); return; }
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || p.Review == null || p.LaunchWeek != g.S.Week || Shown.Contains(p.Id)) continue;
                int id = p.Id;
                Shown.Add(id);
                _shell.Root.schedule.Execute(() => { if (!PlayNow(_shell, id)) _shell.Toast("The " + p.Name + " is on sale", Theme.Lime, IconKind.Products, () => _shell.Show(ScreenId.Products)); }).StartingIn(50);
            }
        }

        /// <summary>Plays the launch show (then the review reveal) for a player's product, once per product.</summary>
        public static bool Play(Shell shell, int productId)
        {
            var g = Session.G;
            if (g == null) return false;
            if (_shownFor != g)
            {
                _shownFor = g;
                Shown.Clear();
                foreach (var q in g.S.Products) if (q.LaunchWeek >= 0 && q.Id != productId) Shown.Add(q.Id);
            }
            if (Shown.Contains(productId)) return true;
            Shown.Add(productId);
            return PlayNow(shell, productId);
        }

        /// <summary>Plays it regardless of whether it was shown before (for a replay button or the integrator's screenshots).</summary>
        public static bool PlayNow(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g != null ? g.ProductById(productId) : null;
            if (p == null || p.Owner >= 0 || p.Review == null) return false;
            return SetPiece.Run(shell, st => Build(st, g, p));
        }

        // ---------------------------------------------------------------- the show

        private const float View = 560;

        private static void Build(SetPieceStage st, Game g, Product p)
        {
            int venue = Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1);
            st.BeginPhase("launch.v" + venue, 1);
            bool reviewsReached = false;
            st.OnClosed = () =>
            {
                SetPiece.RestorePreview();
                if (!reviewsReached && p.Review != null)
                    st.Shell.Toast("Reviews are in: the " + p.Name + " scores " + p.Review.R.ToString("0.0") + ". Click for the breakdown.", Theme.RatingColor(p.Review.R), IconKind.Products,
                        () => { if (Flows.OpenReview != null) Flows.OpenReview(st.Shell, p.Id); });
            };
            Action toReviews = () => { reviewsReached = true; ReviewReveal.Begin(st, g, p); };

            var d = p.Design;
            var b = g.Evaluate(d);
            var root = st.Root;
            root.style.backgroundColor = Theme.Hex(0x08090B);

            var scene = new LaunchGarage { Lights = 1, Spot = 0 };
            scene.style.position = Position.Absolute;
            scene.style.left = 0; scene.style.right = 0; scene.style.top = 0; scene.style.bottom = 0;
            root.Add(scene);

            // the device above the pedestal (pedestal top at y 760 in the 1920 x 1080 frame)
            float cx = 960, vy = 760 - View + 40;
            var devBox = SetPiece.Abs(cx - View / 2, vy, View, View);
            var device = SetPiece.DeviceView(d, View, -24, false);
            devBox.Add(device);
            root.Add(devBox);

            // callouts to the three best parts
            var best = BestAxes(p);
            var leaders = new LaunchLeaders();
            leaders.style.position = Position.Absolute;
            leaders.style.left = 0; leaders.style.right = 0; leaders.style.top = 0; leaders.style.bottom = 0;
            root.Add(leaders);
            var body = SetPiece.BodyRect(d, View);
            var callouts = new List<VisualElement>();
            Vector2[] ends = { new Vector2(500, 300), new Vector2(1420, 360), new Vector2(520, 600) };
            // give each part the callout slot its leader can reach without crossing another:
            // the right-most part goes right, the higher of the other two top-left, the lower bottom-left
            var anchors = new Vector2[best.Length];
            for (int i = 0; i < best.Length; i++) anchors[i] = new Vector2(cx - View / 2, vy) + Anchor(best[i], body, d, View);
            var slotOf = new int[best.Length];
            if (best.Length == 3)
            {
                int right = 0;
                for (int i = 1; i < 3; i++) if (anchors[i].x > anchors[right].x) right = i;
                int a = right == 0 ? 1 : 0, c2 = 3 - right - a;
                if (anchors[c2].y < anchors[a].y) { int t = a; a = c2; c2 = t; }
                slotOf[a] = 0; slotOf[right] = 1; slotOf[c2] = 2;
            }
            else for (int i = 0; i < best.Length; i++) slotOf[i] = i;
            for (int bi = 0; bi < best.Length; bi++)
            {
                int k = best[bi];
                int i = slotOf[bi];
                var anchor = anchors[bi];
                bool leftSide = ends[i].x < cx;
                leaders.Add(anchor, ends[i]);
                var c = Callout(g, p, b, k);
                c.style.position = Position.Absolute;
                c.style.top = ends[i].y - 34;
                if (leftSide) c.style.right = 1920 - ends[i].x + 8; else c.style.left = ends[i].x + 8;
                c.style.opacity = 0;
                root.Add(c);
                callouts.Add(c);
            }

            // the price counter
            var priceBox = SetPiece.Abs(cx - 400, 830, 800, -1);
            priceBox.style.alignItems = Align.Center;
            var priceCaps = Kit.Caps("Launch price · " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)], Theme.TextDim);
            priceBox.Add(priceCaps);
            var price = Kit.Display(Game.Money(p.Price), 112, Theme.Text, true);
            price.style.unityTextAlign = TextAnchor.MiddleCenter;
            price.style.letterSpacing = 2;
            priceBox.Add(price);
            priceBox.style.opacity = 0;
            root.Add(priceBox);
            double startPrice = BandTop(p, g);

            // the hype meter
            var v = Defs.Venues[venue];
            var hype = SetPiece.Abs(1340, 820, 440, -1);
            hype.Add(Kit.Caps(v.Name + (venue > 0 ? " · opening reach" : ""), Theme.Amber));
            var hbar = new Kit.Bar(Theme.Amber, 10);
            hbar.style.marginTop = 10; hbar.style.marginBottom = 8;
            hype.Add(hbar);
            var htext = Kit.Dim(venue > 0 ? "+" + (v.P * 100).ToString("0") + "% of buyers reached a week for the first 4 weeks" : "No launch event: word of mouth does the work", Theme.FsSmall);
            hype.Add(htext);
            hype.pickingMode = PickingMode.Position;
            Kit.Tip(hype, () => "Launch reach (p_launch " + v.P.ToString("0.00") + ") adds to marketing for 4 weeks. Awareness starts at " + (p.A * 100).ToString("0") + "% of " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)] + " buyers. Bigger venues open with the Workshop and later facilities.");
            hype.style.opacity = 0;
            root.Add(hype);
            float hypeFill = Mathf.Clamp01((float)(v.P / 0.10));

            // On sale now
            var onSale = SetPiece.Headline("ON SALE NOW", 84, Theme.Amber);
            onSale.style.position = Position.Absolute;
            onSale.style.left = 0; onSale.style.right = 0; onSale.style.top = 96;
            onSale.style.rotate = new Rotate(new Angle(-3));
            onSale.style.opacity = 0;
            root.Add(onSale);
            var kicker = Kit.Caps(g.S.CompanyName + " presents", Theme.TextDim);
            kicker.style.position = Position.Absolute; kicker.style.left = 0; kicker.style.right = 0; kicker.style.top = 60;
            kicker.style.unityTextAlign = TextAnchor.MiddleCenter;
            root.Add(kicker);
            var name = SetPiece.Headline(p.Name.ToUpperInvariant(), 44, Theme.Text);
            name.style.position = Position.Absolute; name.style.left = 0; name.style.right = 0; name.style.top = 1000;
            name.style.opacity = 0;
            root.Add(name);
            var hint = SetPiece.SkipHint();
            root.Add(hint);

            Action lockPrice = () =>
            {
                Tween.Cancel(price);
                price.text = Game.Money(p.Price);
                Sfx.Thump();
                Tween.Shake(priceBox, 3, 0.25f);
                Tween.Pulse(price, 0.05f, 0.3f);
            };
            Action rollPrice = () =>
            {
                priceBox.style.opacity = 1;
                Tween.FadeIn(priceBox, 0.2f);
                float dur = st.Short ? 0.45f : 0.9f;
                int lastTick = -1;
                Tween.To(dur, k =>
                {
                    double val = startPrice + (p.Price - startPrice) * k;
                    price.text = Game.Money(Math.Round(val));
                    int tick = Mathf.FloorToInt(k * 12);
                    if (tick != lastTick) { lastTick = tick; Sfx.Tick(1.3f - 0.03f * tick); }
                }, Tween.OutExpo, st.Guard(lockPrice), 0, price);
            };
            Action endState = () =>
            {
                scene.Lights = 0; scene.Spot = 1; scene.Redraw();
                devBox.style.opacity = 1; devBox.style.translate = new Translate(0, 0);
                leaders.Progress = 1; leaders.Redraw();
                foreach (var c in callouts) c.style.opacity = 1;
                priceBox.style.opacity = 1; price.text = Game.Money(p.Price);
                hype.style.opacity = 1; hbar.SetValue(hypeFill);
                onSale.style.opacity = 1; name.style.opacity = 1;
            };
            st.OnSkip = toReviews;

            if (st.Reduced)
            {
                endState();
                SetPiece.Fade(root, 0, 1, 1f);
                Sfx.Thump();
                st.At(1.8f, () => { st.Done(); toReviews(); });
                return;
            }

            if (st.Short)
            {
                scene.Lights = 0; scene.Spot = 1;
                devBox.style.opacity = 1;
                name.style.opacity = 1;
                Tween.FadeIn(root, 0.25f);
                st.At(0.35f, rollPrice);
                st.At(1.3f, () => { onSale.style.opacity = 1; Tween.PopIn(onSale, 0.3f); Sfx.Coin(); });
                st.At(2.5f, () => { st.Done(); toReviews(); });
                return;
            }

            // full: 8 s
            devBox.style.opacity = 0;
            devBox.style.translate = new Translate(0, 160);
            Tween.To(0.9f, k => { scene.Lights = 1 - k; scene.Redraw(); }, Tween.InOutCubic, null, 0, scene);
            st.At(0.6f, () => { Sfx.Thump(); Tween.To(0.5f, k => { scene.Spot = k; scene.Redraw(); }, Tween.OutCubic, null, 0, "launch-spot"); });
            st.At(1.0f, () =>
            {
                Sfx.Whoosh();
                Tween.To(1.3f, k => { devBox.style.opacity = Mathf.Clamp01(k * 2); devBox.style.translate = new Translate(0, 160 * (1 - k)); }, Tween.OutCubic, null, 0, devBox);
                SetPiece.TurnPreview(-150, 2.4f, true);
                name.style.opacity = 1; Tween.FadeIn(name, 0.6f, 0.6f);
            });
            st.At(2.5f, () =>
            {
                Tween.To(0.9f, k => { leaders.Progress = k; leaders.Redraw(); }, Tween.InOutCubic, null, 0, leaders);
                for (int i = 0; i < callouts.Count; i++)
                {
                    var c = callouts[i];
                    int ii = i;
                    c.style.opacity = 1;
                    Tween.SlideIn(c, ends[slotOf[i]].x < cx ? -30 : 30, 0.35f, 0.3f + 0.3f * i);
                    c.schedule.Execute(st.Guard(() => Sfx.Click())).StartingIn((long)(300 + 300 * ii));
                }
            });
            st.At(5.5f, rollPrice);
            st.At(6.5f, () =>
            {
                hype.style.opacity = 1; Tween.FadeIn(hype, 0.25f);
                Tween.To(0.8f, k => hbar.SetValue(hypeFill * k), Tween.OutCubic, null, 0, hbar);
            });
            st.At(7.5f, () => { onSale.style.opacity = 1; Tween.PopIn(onSale, 0.35f); Sfx.Coin(); hint.style.display = DisplayStyle.None; });
            st.At(8.4f, () => { st.Done(); toReviews(); });
        }

        /// <summary>Where the price counter starts: the top of the launch band (the Flagship band has no top: 1.6 × its reference).</summary>
        private static double BandTop(Product p, Game g)
        {
            var band = (Band)Mathf.Clamp(p.Band, 0, 2);
            double hi = Market.Hi(band, g.Year);
            if (double.IsInfinity(hi) || hi <= p.Price) hi = Math.Max(p.Price * 1.4, Market.Ref(band, g.Year) * 1.6);
            return Math.Floor(hi);
        }

        /// <summary>The three axes where the device beats the launch median by the most.</summary>
        private static int[] BestAxes(Product p)
        {
            var idx = new List<int> { 0, 1, 2, 3, 4 };
            var r = p.Review != null ? p.Review.R_k : new double[] { 1, 1, 1, 1, 1 };
            idx.Sort((a, b) => r[b].CompareTo(r[a]));
            return new[] { idx[0], idx[1], idx[2] };
        }

        /// <summary>Where a part sits on the front view (relative to the device view): the chip mid-body, the screen, the battery low, the shell's edge, the radio at the top.</summary>
        private static Vector2 Anchor(int axis, Rect body, Design d, float size)
        {
            if (SetPiece.Preview != null)
            {
                // the turntable fits the device to the frame, three-quarter view: anchors as fractions of it
                Vector2[] f = { new Vector2(0.47f, 0.56f), new Vector2(0.52f, 0.34f), new Vector2(0.5f, 0.74f), new Vector2(0.6f, 0.5f), new Vector2(0.44f, 0.14f) };
                return f[Mathf.Clamp(axis, 0, 4)] * size;
            }
            var scr = SetPiece.ScreenRect(d, size);
            switch (axis)
            {
                case 0: return new Vector2(body.center.x - body.width * 0.1f, body.center.y + body.height * 0.08f);
                case 1: return new Vector2(scr.center.x + scr.width * 0.2f, scr.center.y - scr.height * 0.1f);
                case 2: return new Vector2(body.center.x + body.width * 0.15f, body.yMax - body.height * 0.18f);
                case 3: return new Vector2(body.xMax - 2, body.center.y + body.height * 0.2f);
                default: return new Vector2(body.center.x - body.width * 0.25f, body.yMin + body.height * 0.06f);
            }
        }

        private static VisualElement Callout(Game g, Product p, BenchResult b, int k)
        {
            var d = p.Design;
            string head, sub;
            switch (k)
            {
                case 0:
                {
                    var t = Defs.Tier(TrackId.Silicon, d.SocTier);
                    head = (t != null ? t.Name : "Tier " + d.SocTier) + " chip";
                    sub = "clocked at " + (d.Clock * 100).ToString("0") + "%";
                    break;
                }
                case 1:
                {
                    var t = Defs.Tier(TrackId.Display, d.DisplayTier);
                    head = d.Diagonal.ToString("0.0") + "\" " + (t != null ? t.Name : "display");
                    sub = "display";
                    break;
                }
                case 2:
                    head = b.Hours.ToString("0") + " hours";
                    sub = "on a " + Defs.ChemistryName(d.CellsTier) + " charge";
                    break;
                case 3:
                    head = d.T.ToString("0") + " mm thin";
                    sub = b.Mass.ToString("0") + " g in the hand";
                    break;
                default:
                {
                    var t = Defs.Tier(TrackId.Radio, d.RadioTier);
                    int extras = 0;
                    foreach (var pl in d.Parts) if (pl.Kind >= (int)PartKind.Audio) extras++;
                    head = (t != null ? t.Name : "Radio") + " radio";
                    sub = extras > 0 ? "plus " + extras + " extra" + (extras > 1 ? "s" : "") : Defs.InputNames[Mathf.Clamp(d.Input, 0, 2)].ToLowerInvariant();
                    break;
                }
            }
            double ratio = p.Review != null ? p.Review.R_k[k] : 1;
            var c = Kit.Col(2);
            c.style.borderLeftWidth = 3; c.style.borderLeftColor = Theme.Axis[k];
            c.style.paddingLeft = 12;
            c.Add(Kit.Caps(Defs.AxisNames[k] + " · " + Math.Round(ratio * 100) + "% of the median", Theme.Axis[k]));
            c.Add(Kit.Display(head, 30, Theme.Text, true));
            c.Add(Kit.Dim(sub, Theme.FsSmall));
            c.pickingMode = PickingMode.Ignore;
            return c;
        }
    }

    /// <summary>The garage stage: a roll-up door, a concrete floor, a spotlight cone and a pedestal (all Painter2D).</summary>
    public sealed class LaunchGarage : Drawn
    {
        public float Lights = 1;   // 1 work lights on, 0 lights down
        public float Spot;         // spotlight 0..1

        public LaunchGarage() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            float sx = r.width / 1920f, sy = r.height / 1080f;
            Vector2 P(float x, float y) { return new Vector2(r.xMin + x * sx, r.yMin + y * sy); }
            float amb = 0.25f + 0.75f * Lights;
            Color wall = Color.Lerp(Theme.Hex(0x0B0C0E), Theme.Hex(0x23262B), amb);
            Color floor = Color.Lerp(Theme.Hex(0x09090A), Theme.Hex(0x1A1B1E), amb);
            // wall and roll-up door slats
            p.fillColor = wall; p.BeginPath(); p.MoveTo(P(0, 0)); p.LineTo(P(1920, 0)); p.LineTo(P(1920, 720)); p.LineTo(P(0, 720)); p.ClosePath(); p.Fill();
            var door = Color.Lerp(wall, Color.white, 0.04f);
            p.fillColor = door; p.BeginPath(); p.MoveTo(P(420, 80)); p.LineTo(P(1500, 80)); p.LineTo(P(1500, 720)); p.LineTo(P(420, 720)); p.ClosePath(); p.Fill();
            for (float y = 120; y < 720; y += 44) Line(p, P(420, y), P(1500, y), Color.Lerp(wall, Color.black, 0.35f), 2);
            Line(p, P(420, 80), P(420, 720), Color.Lerp(wall, Color.black, 0.5f), 6);
            Line(p, P(1500, 80), P(1500, 720), Color.Lerp(wall, Color.black, 0.5f), 6);
            // pegboard and shelf hints on the side walls
            for (float x = 90; x < 340; x += 26) for (float y = 210; y < 470; y += 26) Circle(p, P(x, y), 2 * sx, Color.Lerp(wall, Color.black, 0.4f));
            FillRoundRect(p, new Rect(P(1590, 300), new Vector2(260 * sx, 10 * sy)), 2, Color.Lerp(wall, Theme.Copper, 0.25f));
            FillRoundRect(p, new Rect(P(1590, 430), new Vector2(260 * sx, 10 * sy)), 2, Color.Lerp(wall, Theme.Copper, 0.25f));
            // floor
            p.fillColor = floor; p.BeginPath(); p.MoveTo(P(0, 720)); p.LineTo(P(1920, 720)); p.LineTo(P(1920, 1080)); p.LineTo(P(0, 1080)); p.ClosePath(); p.Fill();
            Line(p, P(0, 720), P(1920, 720), Color.Lerp(floor, Color.white, 0.08f), 2);
            for (int i = -6; i <= 6; i++) Line(p, P(960 + i * 90, 720), P(960 + i * 420, 1080), Color.Lerp(floor, Color.black, 0.3f), 1);

            if (Spot > 0.001f)
            {
                // the cone, built from layered translucent trapezoids
                for (int i = 0; i < 10; i++)
                {
                    float k = i / 10f;
                    float top = 40 + 30 * k, bot = 300 - 18 * i;
                    p.fillColor = new Color(1f, 0.93f, 0.78f, 0.022f * Spot);
                    p.BeginPath(); p.MoveTo(P(960 - top, 0)); p.LineTo(P(960 + top, 0)); p.LineTo(P(960 + bot, 790)); p.LineTo(P(960 - bot, 790)); p.ClosePath(); p.Fill();
                }
                // the pool of light on the floor
                for (int i = 12; i >= 1; i--)
                {
                    float k = i / 12f;
                    p.fillColor = new Color(1f, 0.9f, 0.7f, 0.05f * Spot * (1 - k) * 1.6f);
                    Ellipse(p, P(960, 800), 360 * k * sx, 64 * k * sy);
                }
            }
            // the pedestal
            float lit = 0.3f + 0.7f * Mathf.Max(Spot, Lights * 0.5f);
            var side = Color.Lerp(Theme.Hex(0x15171B), Theme.Hex(0x3A3F48), lit);
            var top2 = Color.Lerp(Theme.Hex(0x1C1F24), Theme.Hex(0x5A616D), lit);
            p.fillColor = side;
            p.BeginPath(); p.MoveTo(P(800, 760)); p.LineTo(P(1120, 760)); p.LineTo(P(1120, 830)); p.LineTo(P(800, 830)); p.ClosePath(); p.Fill();
            p.fillColor = side; Ellipse(p, P(960, 830), 160 * sx, 26 * sy);
            p.fillColor = top2; Ellipse(p, P(960, 760), 160 * sx, 26 * sy);
            Line(p, P(800, 760), P(800, 830), new Color(0, 0, 0, 0.3f), 2);
            Line(p, P(1120, 760), P(1120, 830), new Color(1, 1, 1, 0.08f * lit), 2);
        }

        private static void Ellipse(Painter2D p, Vector2 c, float rx, float ry)
        {
            const int n = 40;
            p.BeginPath();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var v = new Vector2(c.x + rx * Mathf.Cos(a), c.y + ry * Mathf.Sin(a));
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>Leader lines from the device's parts to their callouts, drawn in with a dot at each end.</summary>
    public sealed class LaunchLeaders : Drawn
    {
        private readonly List<Vector2> _a = new List<Vector2>(), _b = new List<Vector2>();
        public float Progress;

        public LaunchLeaders() { pickingMode = PickingMode.Ignore; }

        public void Add(Vector2 anchor, Vector2 end) { _a.Add(anchor); _b.Add(end); }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Progress <= 0) return;
            float sx = r.width / 1920f, sy = r.height / 1080f;
            for (int i = 0; i < _a.Count; i++)
            {
                float k = Mathf.Clamp01(Progress * 1.6f - i * 0.3f);
                if (k <= 0) continue;
                var a = new Vector2(r.xMin + _a[i].x * sx, r.yMin + _a[i].y * sy);
                var e = new Vector2(r.xMin + _b[i].x * sx, r.yMin + _b[i].y * sy);
                var elbow = new Vector2(e.x + (a.x < e.x ? -60 : 60) * sx, e.y);
                Circle(p, a, 5, Theme.Text);
                Circle(p, a, 9, new Color(1, 1, 1, 0.15f));
                float l1 = Vector2.Distance(a, elbow), l2 = Vector2.Distance(elbow, e), total = l1 + l2;
                float d = total * k;
                p.strokeColor = new Color(1, 1, 1, 0.75f); p.lineWidth = 1.5f;
                p.BeginPath(); p.MoveTo(a);
                if (d <= l1) p.LineTo(Vector2.Lerp(a, elbow, d / Mathf.Max(1, l1)));
                else { p.LineTo(elbow); p.LineTo(Vector2.Lerp(elbow, e, (d - l1) / Mathf.Max(1, l2))); }
                p.Stroke();
                if (k >= 1) Circle(p, e, 3, Theme.Text);
            }
        }
    }
}
