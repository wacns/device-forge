using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moment 2, Launch (docs/VISUAL.md §3.10; about 6 s the first time per venue, 2.5 s after): the curtain opens on the
    /// venue's stage, the phone stands on its plinth, its best parts pop up as pictures, the price counts down and locks,
    /// "On sale!" and the audience jumps. Then the critics' cards on the same stage, except in the lesson, which shows them
    /// later. Only the player's launches get the show; rival launches stay toasts.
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
                {
                    bool rival = p != null && p.Owner >= 0;
                    s.Toast(Words.Event(g, e) ?? e.Text, rival ? Theme.OwnerColor(p.Owner, 0) : Theme.Lime, rival ? ArtKeys.Boss(p.Owner) : "icons/nav_products", () => s.Show(rival ? ScreenId.Market : ScreenId.Products));
                }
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
                _shell.Root.schedule.Execute(() => { if (!PlayNow(_shell, id)) _shell.Toast(p.Name + " is on sale!", Theme.Lime, "icons/nav_products", () => _shell.Show(ScreenId.Products)); }).StartingIn(50);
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
            bool relay = st.Relaying, lesson = Lesson.Active;
            int venue = Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1);
            st.BeginPhase("launch.v" + venue, 1);
            bool reviewsReached = lesson;
            st.OnClosed = () =>
            {
                SetPiece.RestorePreview();
                if (!reviewsReached && p.Review != null)
                    st.Shell.Toast("The critics gave it " + p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R), ArtKeys.Persona(1, p.Review.R),
                        () => { if (Flows.OpenReview != null) Flows.OpenReview(st.Shell, p.Id); });
            };
            Action onward = () =>
            {
                if (lesson) { st.Done(); st.Close(); return; }   // the lesson sells for a few weeks first, then turns the cards
                reviewsReached = true;
                ReviewReveal.Begin(st, g, p);
            };
            // a resize mid-show jumps on, laid out for the new size
            st.Relayout = onward;
            if (relay) { onward(); return; }

            bool first = true;
            foreach (var q in g.S.Products) if (q.Owner < 0 && q.LaunchWeek >= 0 && q.Id != p.Id) first = false;
            var d = p.Design;
            var b = g.Evaluate(d);
            var root = st.Root;
            var back = st.Back;
            var safe = st.Safe;
            var scr = st.Screen;

            // ---- the stage (Root coordinates: the pictures bleed under the insets)
            var scene = new SceneArt(st, ArtKeys.VenueStage(venue), 960, 432);
            back.Add(scene);
            back.Add(StageKit.Shade(true, scr.y * 0.26f, 0.6f));
            bool booth = venue == 2;
            var spot = scene.At(0.5f, booth ? 0.858f : venue <= 1 ? 0.864f : 0.852f);
            float plW = Mathf.Min(scr.x * 0.28f, scr.y * 0.56f), plH = plW / 2;
            float footY = spot.y;
            if (!booth)
            {
                float top = Mathf.Min(spot.y + plH * 0.06f, scr.y) - plH;
                back.Add(StageKit.Put(Kit.Pic("scenes/set_plinth", plW, plH), spot.x - plW / 2, top));
                footY = top + plH * 0.34f;
            }
            float insTop = st.ToRoot(Vector2.zero).y;
            float nameH = Theme.T.FsHuge * 1.25f;
            float stand = SetPiece.Preview != null ? SetPiece.BaseFraction(d) : SetPiece.BodyRect(d, 1).yMax;
            float view = Mathf.Min((footY - insTop - nameH) / (stand - 0.07f), scr.x * 0.46f);
            var devBox = SetPiece.Abs(spot.x - view / 2, footY - view * stand, view, view);
            devBox.Add(SetPiece.DeviceView(d, view, -24, false));
            var glow = new SetPiece.Glow { Color = Theme.Hex(0xFFE6B3), Strength = 0.5f };
            glow.style.position = Position.Absolute;
            glow.style.left = spot.x - view * 0.8f; glow.style.top = footY - view * 1.3f; glow.style.width = view * 1.6f; glow.style.height = view * 1.6f;
            back.Add(glow);
            back.Add(devBox);

            int[] crowds = { 5, 7, 9, 12, 14 };
            float head = Mathf.Clamp(scr.y * 0.24f, 80, 190);
            var crowd = new Crowd(scr.x, head, Mathf.Min(crowds[venue], Mathf.Max(5, (int)(scr.x / (head * 0.78f)))), p.Id);
            back.Add(crowd);

            // ---- the name on top
            var name = SetPiece.Headline(p.Name, Theme.FsHuge, Theme.Text);
            name.style.whiteSpace = WhiteSpace.NoWrap;
            VisualElement nameBox;
            if (st.Compact)
            {
                // low screens: the antenna reaches the middle of the top, so the name gets its own plate in the corner
                nameBox = StageKit.Panel(8);
                nameBox.pickingMode = PickingMode.Ignore;
                nameBox.Add(name);
                StageKit.Put(nameBox, 4, 8);
                nameBox.style.maxWidth = st.W * 0.3f;
                name.style.fontSize = Theme.FsTitle;
                name.style.overflow = Overflow.Hidden;
                name.style.textOverflow = TextOverflow.Ellipsis;
            }
            else nameBox = SetPiece.Centered(name, 0, st.SkipReserve);
            // whose hands made it: the faces of the people who signed the inside of the shell
            var makers = Makers(g, d, st.Compact ? 30 : 52);
            if (makers != null && !st.Compact) nameBox.Add(makers);
            else if (makers != null)
            {
                // low screens: the best parts begin right under the name, so the makers stand at the foot of the stage
                var plate = StageKit.Panel(5);
                plate.pickingMode = PickingMode.Ignore;
                plate.Add(makers);
                StageKit.Put(plate, 4, st.H - 44);
                safe.Add(plate);
            }
            safe.Add(nameBox);

            // ---- left: its best parts as pictures; right: the price and who hears of it
            float cx = spot.x - st.ToRoot(Vector2.zero).x;   // the phone's middle in Safe
            float bodyHalf = view * 0.3f;
            float sideW = Mathf.Max(120, Mathf.Min(cx - bodyHalf - 16, st.W * 0.3f));
            float sideTop = nameH + (st.H - nameH) * (st.Compact ? 0.02f : 0.16f);
            var left = new VisualElement { pickingMode = PickingMode.Ignore };
            StageKit.Put(left, Mathf.Max(0, cx - bodyHalf - sideW), sideTop);
            left.style.width = sideW;
            left.style.alignItems = Align.FlexEnd;
            safe.Add(left);
            var callouts = new List<VisualElement>();
            foreach (int k in BestAxes(p, st.Compact ? 2 : 3))
            {
                var c = Callout(p, b, k);
                c.style.marginBottom = st.Compact ? 8 : 16;
                c.style.opacity = 0;
                callouts.Add(c);
                left.Add(c);
            }

            var right = new VisualElement { pickingMode = PickingMode.Ignore };
            StageKit.Put(right, Mathf.Min(st.W - sideW, cx + bodyHalf), sideTop);
            right.style.width = sideW;
            right.style.alignItems = Align.FlexStart;
            safe.Add(right);
            var tag = StageKit.Panel(st.Compact ? 8 : 14);
            tag.style.flexDirection = FlexDirection.Row;
            tag.style.alignItems = Align.Center;
            tag.Add(Kit.Pic("icons/stat_price", st.Compact ? 44 : 72));
            var price = Kit.Display(Game.Money(p.Price), Theme.FsHuge, Theme.Text, true);
            price.style.marginLeft = 6;
            price.style.whiteSpace = WhiteSpace.NoWrap;
            tag.Add(price);
            tag.style.opacity = 0;
            Kit.Tip(tag, () => "Launch price, " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)] + " shelf.");
            right.Add(tag);
            var v = Defs.Venues[venue];
            var reach = StageKit.Panel(6);
            reach.style.marginTop = 8;
            reach.Add(new Kit.StatPill("icons/stat_reach", (p.A * 100).ToString("0") + "%", null, false, st.Compact ? 28 : 40, Theme.FsBig));
            reach.style.opacity = 0;
            Kit.Tip(reach, () => (p.A * 100).ToString("0") + "% of " + Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)] + " buyers know this phone today. "
                + (venue > 0 ? v.Name + ": +" + (v.P * 100).ToString("0") + "% of buyers hear of it every week for 4 weeks." : "No show this time: word of mouth does the work."));
            right.Add(reach);
            var onSale = StageKit.Ribbon("On sale!", st.Compact ? 30 : st.Regular ? 46 : 60);
            onSale.style.marginTop = st.Compact ? 12 : 24;
            onSale.style.opacity = 0;
            right.Add(onSale);

            Curtain curtain = null;
            if (!st.Short && !st.Reduced) { curtain = new Curtain(scr); back.Add(curtain); }
            var hint = st.SkipControl();
            st.OnSkip = onward;

            double startPrice = BandTop(p, g);
            Action lockPrice = () =>
            {
                Tween.Cancel(price);
                price.text = Game.Money(p.Price);
                Sfx.Thump();
                Kit.Haptic(HapticKind.Snap);
                Tween.Pulse(tag, 0.12f, 0.3f);
            };
            Action rollPrice = () =>
            {
                Tween.PopIn(tag, 0.25f);
                int lastTick = -1;
                Tween.To(st.Short ? 0.45f : 0.8f, k =>
                {
                    price.text = Game.Money(Math.Round(startPrice + (p.Price - startPrice) * k));
                    int tick = Mathf.FloorToInt(k * 12);
                    if (tick != lastTick) { lastTick = tick; Sfx.Tick(1.3f - 0.03f * tick); }
                }, Tween.OutExpo, st.Guard(lockPrice), 0, price);
            };
            Action sale = () =>
            {
                onSale.style.opacity = 1;
                Tween.PopIn(onSale, 0.35f);
                Tween.FadeIn(reach, 0.3f, 0.15f);
                crowd.Hop(first ? 5 : 3);
                Reward.Confetti(first ? 80 : 40, first ? 2.2f : 1.4f);
                if (first) Sfx.Fanfare(); else Sfx.Coin();
                Kit.Haptic(HapticKind.Stamp);
            };

            if (st.Reduced)
            {
                foreach (var c in callouts) c.style.opacity = 1;
                tag.style.opacity = reach.style.opacity = onSale.style.opacity = 1;
                SetPiece.Fade(root, 0, 1, 1f);
                Sfx.Thump();
                st.At(2.6f, () => { st.Done(); onward(); });
                return;
            }

            if (st.Short)
            {
                Tween.FadeIn(root, 0.25f);
                foreach (var c in callouts) c.style.opacity = 1;
                st.At(0.3f, rollPrice);
                st.At(1.2f, sale);
                st.At(2.6f, () => { st.Done(); onward(); });
                return;
            }

            // full: about 6 s
            var title = st.Compact ? nameBox : name;   // the plate comes with its words
            title.style.opacity = 0;
            curtain.Open(0);
            devBox.style.opacity = 0;
            Sfx.Thump();
            st.At(0.45f, () => { Sfx.Whoosh(); Tween.To(1.0f, k => curtain.Open(k), Tween.InOutCubic, null, 0, curtain); });
            st.At(1.05f, () =>
            {
                Tween.PopIn(devBox, 0.5f);
                SetPiece.TurnPreview(-170, 1.6f, true);
                Tween.PopIn(title, 0.4f, 0.2f);
                crowd.Hop(1);
                Sfx.Chime();
            });
            for (int i = 0; i < callouts.Count; i++)
            {
                var c = callouts[i];
                st.At(2.2f + 0.45f * i, () => { Tween.SlideIn(c, -30, 0.3f); Sfx.Place(); });
            }
            float t = 2.4f + 0.45f * callouts.Count;
            st.At(t, rollPrice);
            st.At(t + 1.0f, sale);
            st.At(t + 1.4f, () => hint.style.display = DisplayStyle.None);
            st.At(t + (first ? 3.2f : 2.6f), () => { st.Done(); onward(); });
        }

        /// <summary>Where the price counter starts: the top of the launch band (the Flagship band has no top: 1.6 × its reference).</summary>
        private static double BandTop(Product p, Game g)
        {
            var band = (Band)Mathf.Clamp(p.Band, 0, 2);
            double hi = Market.Hi(band, g.Year);
            if (double.IsInfinity(hi) || hi <= p.Price) hi = Math.Max(p.Price * 1.4, Market.Ref(band, g.Year) * 1.6);
            return Math.Floor(hi);
        }

        /// <summary>The axes (three, or two on Compact) where the phone beats the launch median by the most.</summary>
        private static int[] BestAxes(Product p, int count = 3)
        {
            var idx = new List<int> { 0, 1, 2, 3, 4 };
            var r = p.Review != null ? p.Review.R_k : new double[] { 1, 1, 1, 1, 1 };
            idx.Sort((a, b) => r[b].CompareTo(r[a]));
            return idx.GetRange(0, Mathf.Clamp(count, 1, 5)).ToArray();
        }

        private static VisualElement Makers(Game g, Design d, float size)
        {
            var row = new VisualElement { name = "launch-makers", pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            int n = 0;
            foreach (int id in d.Signed)
            {
                var face = TestPhoto.Smiling(g.PersonById(id));
                if (face == null || n >= 5) continue;
                if (n++ == 0) row.Add(Kit.Pic("icons/sign", size * 0.8f));
                var p = Kit.Portrait(face, size, Theme.Text);
                p.pickingMode = PickingMode.Ignore;
                p.style.marginLeft = 3;
                row.Add(p);
            }
            return n > 0 ? row : null;
        }

        /// <summary>One of its best parts: a big picture, one figure, one word. The comparison with the market is in the tip.</summary>
        private static VisualElement Callout(Product p, BenchResult b, int k)
        {
            var d = p.Design;
            string pic, big, word, more;
            switch (k)
            {
                case 0:
                    pic = Lines.Gen(LineId.Chip, d.Gen(LineId.Chip)).Picture; big = Game.PhoneNumber(LineId.Chip, d, b); word = "Speed";
                    more = Lines.Gen(LineId.Chip, d.Gen(LineId.Chip)).Name + " chip, clocked at " + (d.Clock * 100).ToString("0") + "%";
                    break;
                case 1:
                    pic = Lines.Gen(LineId.Screen, d.Gen(LineId.Screen)).Picture; big = d.Diagonal.ToString("0.0") + "\""; word = "Screen";
                    more = Lines.Gen(LineId.Screen, d.Gen(LineId.Screen)).Name + " screen";
                    break;
                case 2:
                    pic = Lines.Gen(LineId.Battery, d.Gen(LineId.Battery)).Picture; big = b.Hours.ToString("0") + " h"; word = "Battery";
                    more = Lines.Gen(LineId.Battery, d.Gen(LineId.Battery)).Name + " battery";
                    break;
                case 3:
                    pic = "parts/size_thick"; big = d.T.ToString("0") + " mm"; word = "Body";
                    more = b.Mass.ToString("0") + " g in the hand";
                    break;
                default:
                    if (TestPhoto.HasCamera(d))
                    {
                        pic = Lines.Gen(LineId.Camera, d.Gen(LineId.Camera)).Picture; big = Game.PhoneNumber(LineId.Camera, d, b); word = "Camera";
                        more = Lines.Gen(LineId.Camera, d.Gen(LineId.Camera)).Name + " camera" + (b.ExtraCount > 0 ? " and " + b.ExtraCount + (b.ExtraCount > 1 ? " extras" : " extra") : "");
                        break;
                    }
                    pic = Lines.Gen(LineId.Network, d.Gen(LineId.Network)).Picture; big = b.ExtraCount > 0 ? "+" + b.ExtraCount : Game.PhoneNumber(LineId.Network, d, b); word = b.ExtraCount > 0 ? "Extras" : "Network";
                    more = Lines.Gen(LineId.Network, d.Gen(LineId.Network)).Name + " network" + (b.ExtraCount > 0 ? " and " + b.ExtraCount + (b.ExtraCount > 1 ? " extras" : " extra") : "");
                    break;
            }
            double ratio = p.Review != null ? p.Review.R_k[k] : 1;
            var c = StageKit.Panel(Layout.Compact ? 5 : 10);
            c.style.flexDirection = FlexDirection.Row;
            c.style.alignItems = Align.Center;
            c.style.paddingRight = Layout.Compact ? 12 : 20;
            c.Add(Kit.PicTile(pic, Theme.T.TilePic, Theme.Axis[k]));
            var w = new VisualElement { pickingMode = PickingMode.Ignore };
            w.style.marginLeft = 8;
            var bl = Kit.Display(big, Theme.FsTitle, Theme.Text, true);
            bl.style.whiteSpace = WhiteSpace.NoWrap;
            w.Add(bl);
            w.Add(Kit.Dim(word, Theme.FsSmall));
            c.Add(w);
            Kit.Tip(c, () => more + ". " + Math.Round(ratio * 100) + "% of the middle phone on its shelf.");
            return c;
        }
    }
}
