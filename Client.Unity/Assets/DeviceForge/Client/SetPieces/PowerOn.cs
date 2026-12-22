using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moment 1, Power-on (GAME_DESIGN §13.3; 3 s, short 1.2 s). 0.0 the board dims and traces light out
    /// from the battery; 0.6 cut to the shell turning to face front while the lab dims; 1.0 the screen
    /// glows (flickers on mono panels); 1.4 the company mark draws itself; 1.8 the chime and the keypad
    /// backlight ripple; 2.6 a small shake, "Powered on" and the spec card. Ends on "Plan the launch".
    /// </summary>
    public static class PowerOn
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.PrototypeReady] = (s, e) =>
            {
                if (!Play(s, e.ProductId))
                    s.Toast(e.Text + ". Commit its launch.", Theme.Lime, IconKind.Bench, () => s.Show(ScreenId.Products));
            };
        }

        /// <summary>Plays the power-on for a player's prototype. False when it cannot (no product, smoke run).</summary>
        public static bool Play(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g != null ? g.ProductById(productId) : null;
            if (p == null || p.Owner >= 0 || p.Design == null) return false;
            var chime = new ChimeDraft();
            return SetPiece.Run(shell, st => Build(st, g, p, chime));
        }

        /// <summary>The company's first phone to power on, and its chime is still the standard one: the only time the offer is made.</summary>
        private static bool OffersChime(Game g, Product p)
        {
            if (g.S.Chime != null && g.S.Chime.Length > 0) return false;
            foreach (var q in g.S.Products) if (q.Owner < 0 && q.Id < p.Id) return false;
            return true;
        }

        private static void Build(SetPieceStage st, Game g, Product p, ChimeDraft chime)
        {
            bool relay = st.Relaying;
            st.BeginPhase("poweron", 3);
            st.Relayout = () => Build(st, g, p, chime);
            var d = p.Design;
            var b = g.Evaluate(d);
            var company = Theme.Company(g.S.CompanyColor);
            var root = st.Root;
            var back = st.Back;
            var safe = st.Safe;
            var lab = Theme.Hex(0x1A1E24);
            var dimmed = Theme.Hex(0x0B0D10);
            root.style.backgroundColor = lab;
            var prev = SetPiece.Preview;

            // ---- geometry (LAYOUT §4.10): device stage on the left, the title and spec card on the right.
            // Compact: stage 45%, column 420. Regular: column 520 + margin. Wide: today's 1920 x 1080 split, from the real size.
            float W = st.W, H = st.H;
            float colX, colW, stageW, view, vx, vy;
            if (st.Wide)
            {
                colX = Mathf.Round(W * 0.54f);
                colW = Mathf.Min(640, W - colX - Theme.Sp(80));
                view = Mathf.Min(640, H * 0.6f, W * 0.34f);
                vx = W * 0.323f - view / 2;
                vy = H / 2 - view / 2 - 20;
            }
            else
            {
                float gap = st.Compact ? 16 : 32;
                colW = st.Compact ? Mathf.Min(420, W * 0.55f) : Mathf.Min(560, W * 0.46f);
                stageW = W - colW - gap;
                colX = W - colW;
                view = Mathf.Min(stageW, H) * (st.Compact ? 0.94f : 0.82f);
                vx = stageW / 2 - view / 2;
                vy = H / 2 - view / 2;
            }
            float k = view / 640f;

            // a pool of light in the company colour behind the device (bleeds under the insets)
            var vr = st.ToRoot(new Vector2(vx, vy));
            var glow = new SetPiece.Glow { Color = company, Strength = 0 };
            var glowBox = SetPiece.Abs(vr.x - 260 * k, vr.y - 260 * k, view + 520 * k, view + 520 * k);
            glowBox.Add(glow);
            glow.style.flexGrow = 1;
            back.Add(glowBox);

            // the board, traces lighting out from the battery
            var board = new PowerOnBoard { Result = b, Glow = company };
            var boardBox = SetPiece.Abs(vx, vy, view, view);
            boardBox.Add(board);
            board.style.flexGrow = 1;
            safe.Add(boardBox);

            // the device: the 3D turntable plays its own screen, mark, keypad and shake beats (DevicePreview.PowerOn);
            // without it, a drawn front view with the same beats as overlays
            var devBox = SetPiece.Abs(vx, vy, view, view);
            var device = SetPiece.DeviceView(d, view, -150, false);
            devBox.Add(device);
            bool mono = d.DisplayTier <= 2;
            VisualElement cover = null;
            PowerOnScreen light = null;
            PowerOnKeys keys = null;
            if (prev != null) { if (!relay) prev.ScreenPower = 0; }
            else
            {
                var face = SetPiece.Abs(0, 0, view, view);
                var body = SetPiece.BodyRect(d, view);
                var scr = SetPiece.ScreenRect(d, view);
                cover = SetPiece.Abs(scr.x - 1, scr.y - 1, scr.width + 2, scr.height + 2);
                cover.style.backgroundColor = Theme.Hex(0x07080A);
                Kit.Radius(cover, 3);
                face.Add(cover);
                light = new PowerOnScreen { Mono = mono, Mark = company, Seed = Hash(g.S.CompanyName) };
                var lightBox = SetPiece.Abs(scr.x, scr.y, scr.width, scr.height);
                lightBox.Add(light);
                light.style.flexGrow = 1;
                face.Add(lightBox);
                float zone = (float)Defs.InputZoneMm[Mathf.Clamp(d.Input, 0, 2)] / (float)d.H * body.height;
                keys = new PowerOnKeys { Tint = mono ? Theme.Hex(0x9BD9A0) : Theme.Hex(0xA8D4FF) };
                var keysBox = SetPiece.Abs(body.x + body.width * 0.12f, body.yMax - zone, body.width * 0.76f, zone * 0.92f);
                keysBox.Add(keys);
                keys.style.flexGrow = 1;
                face.Add(keysBox);
                devBox.Add(face);
            }
            safe.Add(devBox);

            // the right column: title, spec card, actions; centred in the safe height
            var right = SetPiece.Abs(colX, 0, colW, -1);
            right.style.bottom = 0;
            right.style.justifyContent = Justify.Center;
            right.pickingMode = PickingMode.Ignore;
            bool tight = st.Compact && H < 380;   // the 640 x 360 floor: the name joins the caps line
            var kicker = Kit.Caps("Prototype · " + g.DateLabel + (tight ? " · " + p.Name : ""), Theme.Amber);
            kicker.style.marginBottom = 4;
            right.Add(kicker);
            var title = Kit.Display("POWERED ON", SetPiece.Fs(72, Theme.FsGiant), Theme.Text, true);
            title.style.letterSpacing = st.Compact ? 1.5f : 3;
            right.Add(title);
            var sub = Kit.Display(p.Name, Theme.FsBig, company, true);
            sub.style.marginTop = 4;
            if (tight) sub.style.display = DisplayStyle.None;
            right.Add(sub);
            right.Add(Kit.Fixed(-1, Theme.Sp(20)));
            var spec = SpecCard(st, g, p, b);
            right.Add(spec);
            right.Add(Kit.Fixed(-1, Theme.Sp(20)));
            var actions = Kit.Row(12);
            Button plan = Kit.Button("Plan the launch", () =>
            {
                int id = p.Id;
                var shell = st.Shell;
                st.Done();
                st.Close();
                if (Flows.OpenLaunch != null) Flows.OpenLaunch(shell, id);
                else shell.Show(ScreenId.Products);
            }, Kit.BtnKind.Primary);
            if (st.Wide) plan.style.minWidth = 220;
            actions.Add(plan);
            actions.Add(Kit.Button("Back to the lab", () => { st.Done(); st.Close(); }, Kit.BtnKind.Ghost));
            right.Add(actions);
            safe.Add(right);
            var hint = st.SkipControl();

            // the first Power-on only: a small button beside the phone, after the reveal. It opens eight keys in the right
            // column; whatever way the player leaves, the tune stays as it was unless they tap Keep.
            VisualElement offer = null, panel = null;
            Action<bool> showKeys = null;
            if (OffersChime(g, p))
            {
                offer = Kit.Col(4);
                offer.name = "chime-offer";
                offer.style.position = Position.Absolute;
                if (st.Wide)
                {
                    // under the phone
                    offer.style.left = vx; offer.style.width = view; offer.style.top = Mathf.Min(vy + view + 8, H - 90);
                    offer.style.alignItems = Align.Center;
                }
                else
                {
                    offer.style.left = 0; offer.style.bottom = 0;
                    offer.style.alignItems = Align.FlexStart;
                }
                offer.style.display = DisplayStyle.None;
                offer.pickingMode = PickingMode.Ignore;
                var cap = Kit.Caps("Boot chime", Theme.TextDim);
                offer.Add(cap);
                var mine = Kit.Button("Make it yours", () => showKeys(true), Kit.BtnKind.Normal, true);
                mine.name = "chime-make";
                mine.style.minHeight = Theme.T.MinTarget;
                offer.Add(mine);
                safe.Add(offer);

                panel = Kit.Card(st.Compact ? 14 : 22);
                panel.name = "chime-panel";
                panel.style.backgroundColor = Theme.Panel;
                panel.style.borderTopWidth = 3; panel.style.borderTopColor = Theme.Amber;
                panel.style.display = DisplayStyle.None;
                panel.Add(Kit.Display("Your boot chime", Theme.FsBig, Theme.Text, true));
                panel.Add(Kit.Fixed(-1, 4));
                showKeys = on =>
                {
                    chime.Open = on;
                    var rest = on ? DisplayStyle.None : DisplayStyle.Flex;
                    foreach (var e in right.Children()) if (e != panel) e.style.display = rest;
                    if (tight) sub.style.display = DisplayStyle.None;
                    offer.style.display = rest;
                    panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                    if (on) Tween.FadeIn(panel, 0.2f);
                };
                panel.Add(new ChimeKeys(chime, steps =>
                {
                    Session.SetChime(steps);
                    showKeys(false);
                    offer.style.display = DisplayStyle.None;   // done: Settings has it from here on
                }, () => showKeys(false)));
                right.Add(panel);
            }
            Action showOffer = () =>
            {
                if (offer == null) return;
                offer.style.display = DisplayStyle.Flex;
                Tween.FadeIn(offer, 0.3f, 0.2f);
                if (chime.Open) showKeys(true);
            };
            kicker.style.opacity = title.style.opacity = sub.style.opacity = spec.style.opacity = actions.style.opacity = 0;
            actions.style.display = DisplayStyle.None;   // not clickable while invisible

            bool revealed = false;
            Action reveal = () =>
            {
                if (revealed) return;
                revealed = true;
                hint.style.display = DisplayStyle.None;   // the title takes the top of the column (the Skip button sat there)
                Tween.Shake(devBox, 2, 0.3f);
                Tween.FadeIn(kicker, 0.25f);
                Tween.PopIn(title, 0.35f);
                Tween.FadeIn(sub, 0.3f, 0.1f);
                Tween.SlideIn(spec, 80 * (st.Compact ? 0.5f : 1f), 0.32f, 0.15f);
                actions.style.display = DisplayStyle.Flex;
                Tween.FadeIn(actions, 0.3f, 0.35f);
            };
            Action finish = () => { hint.style.display = DisplayStyle.None; st.Done(); showOffer(); };

            if (!relay)
            {
                // the turntable's own beats drive the sound and the reveal
                Action<string> onBeat = null;
                if (prev != null)
                {
                    onBeat = beat =>
                    {
                        if (!st.Alive) return;
                        if (beat == "chime") { Sfx.Chime(); Kit.Haptic(HapticKind.Power); }
                        else if (beat == "shake") reveal();
                    };
                    prev.PowerBeat += onBeat;
                }
                st.OnClosed = () =>
                {
                    if (prev != null && onBeat != null) prev.PowerBeat -= onBeat;
                    SetPiece.RestorePreview();
                };
            }

            Action endState = () =>
            {
                Tween.Cancel(board); Tween.Cancel(boardBox); Tween.Cancel(devBox); Tween.Cancel(root);
                boardBox.style.display = DisplayStyle.None;
                devBox.style.opacity = 1;
                if (prev != null) { if (prev.PoweringOn) prev.SkipPowerOn(); else prev.ScreenPower = 1; prev.FaceFront(0.2f); }
                else
                {
                    cover.style.opacity = 0;
                    light.Level = 1; light.Draw01 = 1; light.Redraw();
                    keys.Ripple = 2; keys.Redraw();
                }
                glow.Strength = 0.8f; glow.Redraw();
                root.style.backgroundColor = dimmed;
                revealed = true;
                kicker.style.opacity = title.style.opacity = sub.style.opacity = spec.style.opacity = actions.style.opacity = 1;
                actions.style.display = DisplayStyle.Flex;
                finish();
            };
            st.OnSkip = endState;

            if (relay) { endState(); return; }

            if (st.Reduced)
            {
                endState();
                SetPiece.Fade(root, 0, 1, 1f);
                Sfx.Chime();
                return;
            }

            if (st.Short)
            {
                // 1.2 s: screen glow, chime, "Powered on"
                boardBox.style.display = DisplayStyle.None;
                root.style.backgroundColor = dimmed;
                glow.Strength = 0.5f;
                if (prev != null) { prev.FaceFront(0.01f); prev.PowerOn(null, true); }
                else
                {
                    st.At(0.05f, () => ScreenOn(light, cover, glow, false));
                    st.At(0.4f, () => { Sfx.Chime(); light.Draw01 = 1; light.Redraw(); Ripple(keys); });
                }
                st.At(0.6f, reveal);
                st.At(1.2f, finish);
                return;
            }

            // full: 3 s
            devBox.style.opacity = 0;
            Tween.To(0.6f, t => { board.Progress = t; board.Redraw(); }, Tween.Linear, null, 0, board);
            st.At(0.6f, () =>
            {
                Tween.To(0.25f, t => boardBox.style.opacity = 1 - t, Tween.OutCubic, () => boardBox.style.display = DisplayStyle.None, 0, boardBox);
                Tween.To(0.3f, t => devBox.style.opacity = t, Tween.OutCubic, null, 0, devBox);
                Tween.To(0.5f, t => root.style.backgroundColor = Color.Lerp(lab, dimmed, t), Tween.OutCubic, null, 0, root);
                Tween.To(0.9f, t => { glow.Strength = 0.35f * t; glow.Redraw(); }, Tween.OutCubic, null, 0, glow);
                Sfx.Whoosh();
                if (prev != null) prev.PowerOn(null, false);
            });
            if (prev == null)
            {
                st.At(1.0f, () => ScreenOn(light, cover, glow, mono));
                st.At(1.4f, () => Tween.To(0.5f, t => { light.Draw01 = t; light.Redraw(); }, Tween.InOutCubic, null, 0, "poweron-mark"));
                st.At(1.8f, () => { Sfx.Chime(); Ripple(keys); });
                st.At(2.6f, reveal);
            }
            else
            {
                st.At(1.0f, () => Tween.To(0.8f, t => { glow.Strength = 0.35f + 0.45f * t; glow.Redraw(); }, Tween.OutCubic, null, 0, glow));
                st.At(2.9f, reveal);   // in case the turntable's shake beat never comes
            }
            st.At(3.1f, finish);
        }

        private static void ScreenOn(PowerOnScreen light, VisualElement cover, SetPiece.Glow glow, bool flicker)
        {
            cover.style.opacity = 0;
            if (flicker)
                Tween.To(0.4f, k =>
                {
                    float f = k < 0.15f ? 0.8f : k < 0.25f ? 0.15f : k < 0.4f ? 0.9f : k < 0.5f ? 0.35f : k;
                    light.Level = f; light.Redraw();
                }, Tween.Linear, null, 0, light);
            else Tween.To(0.3f, k => { light.Level = k; light.Redraw(); }, Tween.OutCubic, null, 0, light);
            Tween.To(0.8f, k => { glow.Strength = 0.8f * k; glow.Redraw(); }, Tween.OutCubic, null, 0, glow);
        }

        private static void Ripple(PowerOnKeys keys)
        {
            Tween.To(0.6f, k => { keys.Ripple = k * 2; keys.Redraw(); }, Tween.Linear, null, 0, keys);
        }

        private static int Hash(string s)
        {
            int h = 17;
            foreach (var c in s ?? "") h = h * 31 + c;
            return Math.Abs(h);
        }

        // ---------------------------------------------------------------- the spec card

        private static VisualElement SpecCard(SetPieceStage st, Game g, Product p, BenchResult b)
        {
            var d = p.Design;
            bool compact = st.Compact;
            double price = p.Price > 0 ? p.Price : d.PlannedPrice;
            var band = Market.BandOf(price, g.Year);
            var med = g.Medians(band);
            var om = Market.Omega(band, g.FracYear);
            var r = new double[5];
            double qx = Rating.Qx(b.Axis, med, om, r);

            // Compact: 4 stats in a row at FsBig 18, 5 axis bars on 20 u rows, the focus-group row (LAYOUT §4.10)
            int statFs = st.Wide ? Theme.FsTitle : Theme.FsBig;
            var c = Kit.Card(22);
            c.style.backgroundColor = Theme.Panel;
            c.style.borderTopWidth = 3; c.style.borderTopColor = Theme.Lime;
            var stats = Kit.Row(28);
            Func<string, string, Color, Func<string>, VisualElement> stat = (label, value, col, tip) =>
            {
                var s = Kit.Stat(label, value, col, statFs);
                s.style.flexGrow = 1; s.style.flexBasis = 0;
                Kit.Tip(s, tip);
                stats.Add(s);
                return s;
            };
            stat(compact ? "Index" : "Score index", (qx * 100).ToString("0"), qx >= 1 ? Theme.Lime : Theme.Warn,
                () => "Against today's " + Defs.BandNames[(int)band] + " medians at " + Game.Money(price) + ": 100 × \u03a3 weight × (axis / median). 100 is the median device.");
            stat("Stamina", b.Hours.ToString("0") + " h", Theme.Blue, () => b.Wh.ToString("0.0") + " Wh battery over a " + b.Draw.ToString("0.00") + " W draw.");
            stat("Mass", b.Mass.ToString("0") + " g", Theme.Text, () => "Shell, parts and battery. Heavier than the band's comfort mass costs BUILD.");
            stat("Unit cost", ReviewMoney(b.UnitCost), Theme.Text, () => "Parts " + ReviewMoney(b.PartsCost) + " and assembly " + ReviewMoney(b.AssemblyCost) + ", at the contract maker.");
            c.Add(stats);
            c.Add(Kit.Divider());
            for (int k = 0; k < 5; k++)
            {
                int kk = k;
                var row = Kit.Row(10);
                row.style.marginTop = compact ? 0 : 4;
                if (compact) row.style.height = 20;
                var n = Kit.Caps(Defs.AxisNames[k], Theme.Axis[k]);
                n.style.width = compact ? 66 : 90;
                row.Add(n);
                var bar = new Kit.Bar(Theme.Axis[k], compact ? 6 : 7);
                bar.style.flexGrow = 1;
                bar.SetMarker(0.5f);
                row.Add(bar);
                float target = (float)(r[k] / 2.0);
                if (st.Relaying) bar.SetValue(target);
                else Tween.To(0.6f, t => bar.SetValue(target * t), Tween.OutCubic, null, 0.25f + 0.06f * k, bar);
                var v = Kit.Display(b.Axis[k].ToString("0"), Theme.FsSmall, Theme.Text, true);
                v.style.width = compact ? 36 : 44; v.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(v);
                Kit.Tip(row, () => Defs.AxisNames[kk] + " " + b.Axis[kk].ToString("0") + " points: " + Math.Round(r[kk] * 100) + "% of the " + Defs.BandNames[(int)band] + " median (" + med[kk].ToString("0") + "). The tick is the median.");
                c.Add(row);
            }
            c.Add(Kit.Divider());
            var fg = g.FocusGroup(d, price, 0);
            var est = Kit.Row(10);
            est.Add(Kit.Caps("Free focus group"));
            est.Add(Kit.Spacer());
            est.Add(Kit.Display((fg.Key - fg.Value).ToString("0.0") + " – " + (fg.Key + fg.Value).ToString("0.0"), Theme.FsBig, Theme.RatingColor(fg.Key), true));
            Kit.Tip(est, () => "A rough read from a free panel at " + Game.Money(price) + " (±" + fg.Value.ToString("0.0") + "). Paid panels on the Launch screen narrow it. Rival launches before yours can move the bar.");
            c.Add(est);
            return c;
        }

        private static string ReviewMoney(double v) { return Math.Abs(v) < 100 ? "$" + v.ToString("0.00") : Game.Money(v); }
    }

    /// <summary>The bench board seen from above, its cells lighting outward from the battery (power-on beat 0.0).</summary>
    public sealed class PowerOnBoard : Drawn
    {
        public BenchResult Result;
        public float Progress;
        public Color Glow = Theme.Amber;
        public Color Battery = Theme.Copper;

        public PowerOnBoard() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            var b = Result;
            if (b == null || b.Cols <= 0 || b.Rows <= 0) return;
            float cell = Mathf.Min(r.width * 0.8f / b.Cols, r.height * 0.86f / b.Rows);
            float w = cell * b.Cols, h = cell * b.Rows;
            var o = new Vector2(r.center.x - w / 2, r.center.y - h / 2);
            FillRoundRect(p, new Rect(o.x - 14, o.y - 14, w + 28, h + 28), 14, Theme.BoardGreen);
            StrokeRoundRect(p, new Rect(o.x - 14, o.y - 14, w + 28, h + 28), 14, Theme.BoardGreenLight, 2);
            float bx = b.BatW > 0 ? b.BatX + b.BatW / 2f : b.Cols / 2f, by = b.BatW > 0 ? b.BatY + b.BatH / 2f : b.Rows / 2f;
            float maxD = 0;
            for (int y = 0; y < b.Rows; y++) for (int x = 0; x < b.Cols; x++) maxD = Mathf.Max(maxD, Mathf.Abs(x + 0.5f - bx) + Mathf.Abs(y + 0.5f - by));
            float front = Progress * (maxD + 1.5f);
            for (int y = 0; y < b.Rows; y++)
                for (int x = 0; x < b.Cols; x++)
                {
                    int v = b.Grid[y * b.Cols + x];
                    float dist = Mathf.Abs(x + 0.5f - bx) + Mathf.Abs(y + 0.5f - by);
                    float lit = Mathf.Clamp01((front - dist) / 1.5f);
                    var cr = new Rect(o.x + x * cell + 1.5f, o.y + y * cell + 1.5f, cell - 3, cell - 3);
                    Color baseC = v == -2 ? Theme.Hex(0x3C4A3A) : v >= 0 ? Theme.Hex(0x2C3A44) : Theme.Hex(0x23402F);
                    FillRoundRect(p, cr, 3, baseC);
                    if (lit > 0)
                    {
                        Color litC = v == -2 ? Battery : v >= 0 ? Glow : Theme.Hex(0x3E7A55);
                        FillRoundRect(p, cr, 3, new Color(litC.r, litC.g, litC.b, lit * (v == -1 ? 0.45f : 0.85f)));
                    }
                }
            // traces between lit cells: a copper line along each row front
            for (int y = 0; y < b.Rows; y++)
            {
                float cy = o.y + (y + 0.5f) * cell;
                for (int x = 0; x < b.Cols - 1; x++)
                {
                    float d0 = Mathf.Abs(x + 0.5f - bx) + Mathf.Abs(y + 0.5f - by);
                    if (front - d0 < 0.5f) continue;
                    Line(p, new Vector2(o.x + (x + 0.5f) * cell, cy), new Vector2(o.x + (x + 1.5f) * cell, cy), new Color(Theme.Copper.r, Theme.Copper.g, Theme.Copper.b, 0.35f), 1.5f);
                }
            }
        }
    }

    /// <summary>The device's own screen as it wakes: a glow (green-grey on mono panels) and the company mark drawn stroke by stroke.</summary>
    public sealed class PowerOnScreen : Drawn
    {
        public float Level;       // 0..1 screen brightness
        public float Draw01;      // 0..1 mark drawn
        public bool Mono;
        public Color Mark = Theme.Amber;
        public int Seed;

        public PowerOnScreen() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Level <= 0.001f) return;
            Color bg = Mono ? Theme.Hex(0x9DB59A) : Theme.Hex(0x1E3A66);
            Color bg2 = Mono ? Theme.Hex(0x7E9A7C) : Theme.Hex(0x0E1A33);
            FillRoundRect(p, r, 3, new Color(bg2.r, bg2.g, bg2.b, Level));
            FillRoundRect(p, new Rect(r.x + 2, r.y + 2, r.width - 4, r.height * 0.6f), 3, new Color(bg.r, bg.g, bg.b, Level * 0.8f));
            if (Draw01 <= 0) return;
            Color ink = Mono ? Theme.Hex(0x1F2A1E) : Mark;
            ink.a = Level;
            var c = new Vector2(r.center.x, r.y + r.height * 0.42f);
            float rad = Mathf.Min(r.width, r.height) * 0.26f;
            p.strokeColor = ink; p.lineWidth = Mathf.Max(2, rad * 0.14f); p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            float ring = Mathf.Clamp01(Draw01 * 2);
            if (ring > 0) { p.BeginPath(); p.Arc(c, rad, -90, -90 + 360 * ring); p.Stroke(); }
            float glyph = Mathf.Clamp01(Draw01 * 2 - 1);
            if (glyph <= 0) return;
            // a solder-trace glyph: three segments and a pad, chosen by the company name
            Vector2[] pts;
            switch (Seed % 3)
            {
                case 0: pts = new[] { new Vector2(-0.55f, 0.35f), new Vector2(-0.1f, 0.35f), new Vector2(0.15f, -0.35f), new Vector2(0.55f, -0.35f) }; break;
                case 1: pts = new[] { new Vector2(-0.5f, -0.4f), new Vector2(0f, 0.4f), new Vector2(0.5f, -0.4f), new Vector2(0.5f, 0.1f) }; break;
                default: pts = new[] { new Vector2(-0.5f, 0f), new Vector2(-0.15f, -0.4f), new Vector2(0.15f, 0.4f), new Vector2(0.5f, 0f) }; break;
            }
            int segs = pts.Length - 1;
            float drawn = glyph * segs;
            p.BeginPath();
            p.MoveTo(c + pts[0] * rad);
            for (int i = 0; i < segs; i++)
            {
                float t = Mathf.Clamp01(drawn - i);
                if (t <= 0) break;
                p.LineTo(c + Vector2.Lerp(pts[i], pts[i + 1], t) * rad);
            }
            p.Stroke();
            if (glyph >= 1) Circle(p, c + pts[segs] * rad, p.lineWidth * 0.9f, ink);
        }
    }

    /// <summary>The keypad backlight rippling key by key (power-on beat 1.8, in time with the chime).</summary>
    public sealed class PowerOnKeys : Drawn
    {
        public float Ripple;     // 0..2: the wave passes at 0..1 and the keys settle at a low glow
        public Color Tint = Theme.Hex(0xA8D4FF);

        public PowerOnKeys() { pickingMode = PickingMode.Ignore; }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Ripple <= 0) return;
            const int cols = 3, rows = 4;
            float kw = r.width / cols * 0.62f, kh = r.height / rows * 0.42f;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    float order = (y * cols + x) / (float)(cols * rows);
                    float wave = Mathf.Clamp01(1 - Mathf.Abs(Ripple - order) * 4);
                    float settled = Ripple > order ? 0.22f : 0;
                    float a = Mathf.Max(wave, settled);
                    if (a <= 0) continue;
                    var cx = r.x + (x + 0.5f) * r.width / cols;
                    var cy = r.y + (y + 0.5f) * r.height / rows;
                    var kr = new Rect(cx - kw / 2, cy - kh / 2, kw, kh);
                    FillRoundRect(p, new Rect(kr.x - 3, kr.y - 3, kr.width + 6, kr.height + 6), kh, new Color(Tint.r, Tint.g, Tint.b, a * 0.25f));
                    FillRoundRect(p, kr, kh / 2, new Color(Tint.r, Tint.g, Tint.b, a * 0.7f));
                }
        }
    }
}
