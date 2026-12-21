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

        private static void Build(SetPieceStage st, Game g, Product p)
        {
            bool relay = st.Relaying;
            int venue = Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1);
            st.BeginPhase("launch.v" + venue, 1);
            bool reviewsReached = false;
            st.OnClosed = () =>
            {
                SetPiece.RestorePreview();
                if (!reviewsReached && p.Review != null)
                    st.Shell.Toast("Reviews are in: the " + p.Name + " scores " + p.Review.R.ToString("0.0") + ". " + (Layout.Touch ? "Tap" : "Click") + " for the breakdown.", Theme.RatingColor(p.Review.R), IconKind.Products,
                        () => { if (Flows.OpenReview != null) Flows.OpenReview(st.Shell, p.Id); });
            };
            Action toReviews = () => { reviewsReached = true; ReviewReveal.Begin(st, g, p); };
            // a resize mid-show jumps on to the reviews, laid out for the new size
            st.Relayout = toReviews;
            if (relay) { toReviews(); return; }

            var d = p.Design;
            var b = g.Evaluate(d);
            var root = st.Root;
            var safe = st.Safe;
            root.style.backgroundColor = Theme.Hex(0x08090B);

            // ---- geometry (LAYOUT §4.10). Wide / Regular: today's 1920 x 1080 composition fitted into the safe area
            // (S = scale of the stage picture; text keeps its class tokens). Compact: device 60% of the safe height,
            // two callouts at most 220 wide, the price under the device, the name at the bottom.
            float W = st.W, H = st.H;
            bool compact = st.Compact || W < 760 || H < 480;
            float S, cx, vy, view, pedTop;
            // the device stands on the pedestal: its base is at this fraction of the square view
            float stand = SetPiece.Preview != null ? SetPiece.BaseFraction(d) : SetPiece.BodyRect(d, 1).yMax;
            var o = Vector2.zero;   // the 1920 x 1080 frame's origin in Safe (Wide / Regular)
            if (compact)
            {
                view = Mathf.Round(H * 0.64f);
                S = view / 560f;
                cx = W / 2;
                vy = Mathf.Max(Theme.T.FsTiny + Theme.T.FsHuge * 1.15f + 6, H * 0.13f);
                pedTop = vy + view * stand - 4 * S;
            }
            else
            {
                S = Mathf.Min(W / 1920f, H / 1080f);
                o = new Vector2((W - 1920 * S) / 2, (H - 1080 * S) / 2);
                view = 560 * S;
                cx = o.x + 960 * S;
                pedTop = o.y + 760 * S;
                vy = pedTop - view * stand + 4 * S;
            }
            Func<float, float, Vector2> F = (x, y) => new Vector2(o.x + x * S, o.y + y * S);

            var scene = new LaunchGarage { Lights = 1, Spot = 0, S = S, Ped = st.ToRoot(new Vector2(cx, pedTop)) };
            scene.style.position = Position.Absolute;
            scene.style.left = 0; scene.style.right = 0; scene.style.top = 0; scene.style.bottom = 0;
            st.Back.Add(scene);
            // the pool of light on the floor (a smooth glow, no rings)
            var poolC = st.ToRoot(new Vector2(cx, pedTop + 40 * S));
            var pool = new SetPiece.Glow { Color = Theme.Hex(0xFFE6B3), Strength = 0 };
            var poolBox = SetPiece.Abs(poolC.x - 380 * S, poolC.y - 70 * S, 760 * S, 140 * S);
            pool.style.flexGrow = 1;
            poolBox.Add(pool);
            st.Back.Add(poolBox);
            Action<float> spot = v => { scene.Spot = v; scene.Redraw(); pool.Strength = 0.42f * v; };

            // the device above the pedestal
            var devBox = SetPiece.Abs(cx - view / 2, vy, view, view);
            var device = SetPiece.DeviceView(d, view, -24, false);
            devBox.Add(device);
            safe.Add(devBox);

            // callouts to the best parts: three on Wide / Regular, two on Compact (one each side)
            int count = compact ? 2 : 3;
            var best = BestAxes(p, count);
            var leaders = new LaunchLeaders { Elbow = Mathf.Max(24, 60 * S) };
            leaders.style.position = Position.Absolute;
            leaders.style.left = 0; leaders.style.right = 0; leaders.style.top = 0; leaders.style.bottom = 0;
            safe.Add(leaders);
            var body = SetPiece.BodyRect(d, view);
            var callouts = new List<VisualElement>();
            Vector2[] ends;
            float calloutW;
            if (compact)
            {
                float side = view * 0.42f + Mathf.Max(24, view * 0.12f);
                ends = new[] { new Vector2(cx - side, vy + view * 0.34f), new Vector2(cx + side, vy + view * 0.62f) };
                calloutW = Mathf.Min(220, cx - side - 8);
            }
            else
            {
                ends = new[] { F(500, 300), F(1420, 360), F(520, 600) };
                calloutW = st.Wide ? 520 : 280;
            }
            var anchors = new Vector2[best.Length];
            for (int i = 0; i < best.Length; i++) anchors[i] = new Vector2(cx - view / 2, vy) + Anchor(best[i], body, d, view);
            // give each part the callout slot its leader can reach without crossing another:
            // the right-most part goes right, the higher of the other two top-left, the lower bottom-left
            var slotOf = new int[best.Length];
            if (best.Length == 3)
            {
                int right = 0;
                for (int i = 1; i < 3; i++) if (anchors[i].x > anchors[right].x) right = i;
                int a = right == 0 ? 1 : 0, c2 = 3 - right - a;
                if (anchors[c2].y < anchors[a].y) { int t = a; a = c2; c2 = t; }
                slotOf[a] = 0; slotOf[right] = 1; slotOf[c2] = 2;
            }
            else if (best.Length == 2)
            {
                bool firstRight = anchors[0].x > anchors[1].x;
                slotOf[0] = firstRight ? 1 : 0; slotOf[1] = firstRight ? 0 : 1;
            }
            else for (int i = 0; i < best.Length; i++) slotOf[i] = i;
            for (int bi = 0; bi < best.Length; bi++)
            {
                int k = best[bi];
                int i = slotOf[bi];
                var anchor = anchors[bi];
                bool leftSide = ends[i].x < cx;
                leaders.Add(anchor, ends[i]);
                var c = Callout(g, p, b, k, st.Wide, compact);
                c.style.position = Position.Absolute;
                c.style.top = ends[i].y - (compact ? 22 : 34);
                c.style.maxWidth = calloutW;
                if (leftSide) c.style.right = W - ends[i].x + 8; else c.style.left = ends[i].x + 8;
                c.style.opacity = 0;
                safe.Add(c);
                callouts.Add(c);
            }

            // the price counter (FsHuge under the device; today's 112 on Wide)
            var priceBox = new VisualElement();
            priceBox.style.position = Position.Absolute;
            priceBox.style.left = 0; priceBox.style.right = 0;
            priceBox.style.top = pedTop + (LaunchGarage.PedH + 26) * S + (compact ? 2 : 6 * S);   // under the pedestal, never on it
            priceBox.style.alignItems = Align.Center;
            priceBox.pickingMode = PickingMode.Ignore;
            var priceCaps = Kit.Caps("Launch price · " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)], Theme.TextDim);
            priceBox.Add(priceCaps);
            var price = Kit.Display(Game.Money(p.Price), SetPiece.Fs(112, Theme.FsHuge), Theme.Text, true);
            price.style.unityTextAlign = TextAnchor.MiddleCenter;
            price.style.letterSpacing = st.Wide ? 2 : 1;
            priceBox.Add(price);
            priceBox.style.opacity = 0;
            safe.Add(priceBox);
            double startPrice = BandTop(p, g);

            // the hype meter: bottom right of the frame (Wide / Regular), bottom left on Compact
            var v = Defs.Venues[venue];
            var hype = new VisualElement();
            hype.style.position = Position.Absolute;
            float hypeW;
            if (compact)
            {
                hypeW = Mathf.Min(200, W / 2 - 80);
                hype.style.left = 0; hype.style.bottom = 0;
            }
            else
            {
                float rightEdge = o.x + 1780 * S;
                hypeW = Mathf.Min(440, rightEdge - (cx + 120));
                hype.style.left = rightEdge - hypeW; hype.style.top = o.y + 820 * S;
            }
            hype.style.width = hypeW;
            hype.Add(Kit.Caps(v.Name + (venue > 0 ? " · opening reach" : ""), Theme.Amber));
            var hbar = new Kit.Bar(Theme.Amber, compact ? 8 : 10);
            hbar.style.marginTop = Theme.Sp(10); hbar.style.marginBottom = Theme.Sp(8);
            hype.Add(hbar);
            var htext = Kit.Dim(venue > 0 ? "+" + (v.P * 100).ToString("0") + "% of buyers reached a week for the first 4 weeks" : "No launch event: word of mouth does the work", Theme.FsSmall);
            if (compact) htext.style.display = DisplayStyle.None;   // the tip carries it
            hype.Add(htext);
            hype.pickingMode = PickingMode.Position;
            Kit.Tip(hype, () => "Launch reach (p_launch " + v.P.ToString("0.00") + ") adds to marketing for 4 weeks" + (venue > 0 ? ": +" + (v.P * 100).ToString("0") + "% of buyers reached a week for the first 4 weeks" : "") + ". Awareness starts at " + (p.A * 100).ToString("0") + "% of " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)] + " buyers. Bigger venues open with the Workshop and later facilities.");
            hype.style.opacity = 0;
            safe.Add(hype);
            float hypeFill = Mathf.Clamp01((float)(v.P / 0.10));

            // the caps line, On sale now, and the name
            float reserve = st.SkipReserve;
            var kicker = Kit.Caps(g.S.CompanyName + " presents", Theme.Text);   // it sits in the spotlight: dim grey would vanish
            safe.Add(SetPiece.Centered(kicker, compact ? 0 : o.y + 60 * S, reserve));
            var onSale = SetPiece.Headline("ON SALE NOW", SetPiece.Fs(84, compact ? Theme.FsHuge : Theme.FsGiant), Theme.Amber);
            onSale.style.rotate = new Rotate(new Angle(-3));
            onSale.AddToClassList("df-overlap-ok");   // tilted: only its bounding box reaches the line above
            onSale.style.opacity = 0;
            safe.Add(SetPiece.Centered(onSale, compact ? Theme.T.FsTiny + 4 : o.y + 96 * S, reserve));
            var name = SetPiece.Headline(p.Name.ToUpperInvariant(), SetPiece.Fs(44, Theme.FsTitle), Theme.Text);
            name.style.opacity = 0;
            if (compact)
            {
                var nw = SetPiece.Centered(name, 0, hypeW + 12);
                nw.style.top = StyleKeyword.Auto; nw.style.bottom = 0;
                safe.Add(nw);
            }
            else safe.Add(SetPiece.Centered(name, Mathf.Min(o.y + 1000 * S, H - Theme.T.FsTitle * 1.3f - 4), reserve));
            var hint = st.SkipControl();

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
                scene.Lights = 0; spot(1);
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
                scene.Lights = 0; spot(1);
                devBox.style.opacity = 1;
                name.style.opacity = 1;
                Tween.FadeIn(root, 0.25f);
                st.At(0.35f, rollPrice);
                st.At(1.3f, () => { onSale.style.opacity = 1; Tween.PopIn(onSale, 0.3f); Sfx.Coin(); });
                st.At(2.5f, () => { st.Done(); toReviews(); });
                return;
            }

            // full: 8 s
            float rise = 160 * Mathf.Max(S, 0.5f);
            devBox.style.opacity = 0;
            devBox.style.translate = new Translate(0, rise);
            Tween.To(0.9f, k => { scene.Lights = 1 - k; scene.Redraw(); }, Tween.InOutCubic, null, 0, scene);
            st.At(0.6f, () => { Sfx.Thump(); Tween.To(0.5f, k => spot(k), Tween.OutCubic, null, 0, "launch-spot"); });
            st.At(1.0f, () =>
            {
                Sfx.Whoosh();
                Tween.To(1.3f, k => { devBox.style.opacity = Mathf.Clamp01(k * 2); devBox.style.translate = new Translate(0, rise * (1 - k)); }, Tween.OutCubic, null, 0, devBox);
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

        /// <summary>The axes (three, or two on Compact) where the device beats the launch median by the most.</summary>
        private static int[] BestAxes(Product p, int count = 3)
        {
            var idx = new List<int> { 0, 1, 2, 3, 4 };
            var r = p.Review != null ? p.Review.R_k : new double[] { 1, 1, 1, 1, 1 };
            idx.Sort((a, b) => r[b].CompareTo(r[a]));
            return idx.GetRange(0, Mathf.Clamp(count, 1, 5)).ToArray();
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

        private static VisualElement Callout(Game g, Product p, BenchResult b, int k, bool wide, bool compact)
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
            c.style.paddingLeft = Theme.Sp(12);
            c.Add(Kit.Caps(Defs.AxisNames[k] + " · " + Math.Round(ratio * 100) + (compact ? "% of median" : "% of the median"), Theme.Axis[k]));
            c.Add(Kit.Display(head, wide ? 30 : Theme.FsBig, Theme.Text, true));   // Compact 18, Regular 22
            c.Add(Kit.Dim(sub, Theme.FsSmall));
            c.pickingMode = PickingMode.Ignore;
            return c;
        }
    }

    /// <summary>
    /// The garage stage: a roll-up door, a concrete floor, a spotlight cone and a pedestal (all Painter2D).
    /// Composed around the pedestal: Ped is the pedestal top's centre (local u) and S the picture scale (1 = the
    /// 1920 x 1080 frame), so the walls and floor fill any screen shape without stretching the props.
    /// The light pool on the floor is a separate SetPiece.Glow (smooth, no rings).
    /// </summary>
    public sealed class LaunchGarage : Drawn
    {
        /// <summary>Height of the pedestal's side (picture units); its front edge reaches 26 lower.</summary>
        public const float PedH = 40;
        public float Lights = 1;   // 1 work lights on, 0 lights down
        public float Spot;         // spotlight 0..1
        public Vector2 Ped = new Vector2(960, 760);
        public float S = 1;

        public LaunchGarage() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            float s = S;
            var ped = Ped;
            Vector2 P(float x, float y) { return new Vector2(ped.x + (x - 960) * s, ped.y + (y - 760) * s); }
            float horizon = P(0, 720).y;
            float amb = 0.25f + 0.75f * Lights;
            Color wall = Color.Lerp(Theme.Hex(0x0B0C0E), Theme.Hex(0x23262B), amb);
            Color floor = Color.Lerp(Theme.Hex(0x09090A), Theme.Hex(0x1A1B1E), amb);
            // wall and roll-up door slats
            Quad(p, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, horizon), new Vector2(r.xMin, horizon), wall);
            var door = Color.Lerp(wall, Color.white, 0.04f);
            Quad(p, P(420, 80), P(1500, 80), P(1500, 720), P(420, 720), door);
            for (float y = 120; y < 720; y += 44) Line(p, P(420, y), P(1500, y), Color.Lerp(wall, Color.black, 0.35f), Mathf.Max(1, 2 * s));
            Line(p, P(420, 80), P(420, 720), Color.Lerp(wall, Color.black, 0.5f), Mathf.Max(1.5f, 6 * s));
            Line(p, P(1500, 80), P(1500, 720), Color.Lerp(wall, Color.black, 0.5f), Mathf.Max(1.5f, 6 * s));
            // pegboard and shelf hints on the side walls
            for (float x = 90; x < 340; x += 26) for (float y = 210; y < 470; y += 26) Circle(p, P(x, y), Mathf.Max(0.8f, 2 * s), Color.Lerp(wall, Color.black, 0.4f));
            FillRoundRect(p, new Rect(P(1590, 190), new Vector2(260 * s, 10 * s)), 2, Color.Lerp(wall, Theme.Copper, 0.25f));
            FillRoundRect(p, new Rect(P(1590, 262), new Vector2(260 * s, 10 * s)), 2, Color.Lerp(wall, Theme.Copper, 0.25f));
            // floor, with perspective joints running to the bottom edge
            Quad(p, new Vector2(r.xMin, horizon), new Vector2(r.xMax, horizon), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), floor);
            Line(p, new Vector2(r.xMin, horizon), new Vector2(r.xMax, horizon), Color.Lerp(floor, Color.white, 0.08f), Mathf.Max(1, 2 * s));
            for (int i = -9; i <= 9; i++)
            {
                var a = P(960 + i * 90, 720);
                var b = P(960 + i * 420, 1080);
                float t = (r.yMax - a.y) / Mathf.Max(1, b.y - a.y);
                Line(p, a, Vector2.LerpUnclamped(a, b, Mathf.Max(1, t)), Color.Lerp(floor, Color.black, 0.3f), 1);
            }

            if (Spot > 0.001f)
            {
                // the cone, built from layered translucent trapezoids, from the top edge to the floor
                // many thin layers with rounded feet, so neither the sides nor the floor edge show steps
                const int n = 28;
                for (int i = 0; i < n; i++)
                {
                    float k = i / (float)(n - 1);
                    float top = Mathf.Lerp(76, 30, k) * s, bot = Mathf.Lerp(310, 120, k) * s;
                    float y = P(960, Mathf.Lerp(782, 762, k)).y, dip = Mathf.Lerp(70, 34, k) * s;
                    p.fillColor = new Color(1f, 0.93f, 0.78f, 0.0088f * Spot);
                    p.BeginPath();
                    p.MoveTo(new Vector2(ped.x - top, r.yMin)); p.LineTo(new Vector2(ped.x + top, r.yMin));
                    p.LineTo(new Vector2(ped.x + bot, y));
                    p.BezierCurveTo(new Vector2(ped.x + bot * 0.8f, y + dip), new Vector2(ped.x - bot * 0.8f, y + dip), new Vector2(ped.x - bot, y));
                    p.ClosePath(); p.Fill();
                }
            }
            // the pedestal
            float lit = 0.3f + 0.7f * Mathf.Max(Spot, Lights * 0.5f);
            var side = Color.Lerp(Theme.Hex(0x15171B), Theme.Hex(0x3A3F48), lit);
            var top2 = Color.Lerp(Theme.Hex(0x1C1F24), Theme.Hex(0x5A616D), lit);
            Quad(p, P(800, 760), P(1120, 760), P(1120, 760 + PedH), P(800, 760 + PedH), side);
            p.fillColor = side; Ellipse(p, P(960, 760 + PedH), 160 * s, 26 * s);
            p.fillColor = top2; Ellipse(p, P(960, 760), 160 * s, 26 * s);
            Line(p, P(800, 760), P(800, 760 + PedH), new Color(0, 0, 0, 0.3f), Mathf.Max(1, 2 * s));
            Line(p, P(1120, 760), P(1120, 760 + PedH), new Color(1, 1, 1, 0.08f * lit), Mathf.Max(1, 2 * s));
        }

        private static void Quad(Painter2D p, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
        {
            p.fillColor = col;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.LineTo(c); p.LineTo(d); p.ClosePath(); p.Fill();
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

    /// <summary>Leader lines from the device's parts to their callouts (local u), drawn in with a dot at each end.</summary>
    public sealed class LaunchLeaders : Drawn
    {
        private readonly List<Vector2> _a = new List<Vector2>(), _b = new List<Vector2>();
        public float Progress;
        /// <summary>Length of the horizontal run into each callout.</summary>
        public float Elbow = 60;

        public LaunchLeaders() { pickingMode = PickingMode.Ignore; }

        public void Add(Vector2 anchor, Vector2 end) { _a.Add(anchor); _b.Add(end); }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Progress <= 0) return;
            for (int i = 0; i < _a.Count; i++)
            {
                float k = Mathf.Clamp01(Progress * 1.6f - i * 0.3f);
                if (k <= 0) continue;
                var a = r.position + _a[i];
                var e = r.position + _b[i];
                var elbow = new Vector2(e.x + (a.x < e.x ? -Elbow : Elbow), e.y);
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
