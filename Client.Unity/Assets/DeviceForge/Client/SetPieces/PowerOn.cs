using System;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// Moment 1, Power-on (docs/VISUAL.md §3.10): the finished prototype stands dark on the bench and the player presses its
    /// power key. The screen glows, the company mark draws itself, the chime plays, the keys ripple (DevicePreview.PowerOn),
    /// then "It works!" with the phone's figures as pictures and bars. After three viewings it starts by itself.
    /// In the lesson the figures stay away and the stage stays open: the lesson's name card comes over it.
    /// </summary>
    public static class PowerOn
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.PrototypeReady] = (s, e) =>
            {
                if (!Play(s, e.ProductId))
                    s.Toast("Your phone is built. Launch it!", Theme.Lime, "people/pip_cheer", () => s.Show(ScreenId.Products));
            };
        }

        /// <summary>The power key of the phone on screen has been pressed.</summary>
        public static bool Switched { get { return SetPiece.IsOpen && _now != null && _now.On; } }
        private static State _now;

        private sealed class State
        {
            public readonly ChimeDraft Chime = new ChimeDraft();
            public bool On;
            public float PressedAt = -10;
        }

        /// <summary>Plays the power-on for a player's prototype. False when it cannot (no product, smoke run).</summary>
        public static bool Play(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g != null ? g.ProductById(productId) : null;
            if (p == null || p.Owner >= 0 || p.Design == null) return false;
            var state = new State();
            return SetPiece.Run(shell, st => Build(st, g, p, state));
        }

        private static bool IsFirst(Game g, Product p)
        {
            foreach (var q in g.S.Products) if (q.Owner < 0 && q.Id < p.Id) return false;
            return true;
        }

        /// <summary>The company's first phone to power on, and its chime is still the standard one: the only time the offer is made.</summary>
        private static bool OffersChime(Game g, Product p) { return !Lesson.Active && (g.S.Chime == null || g.S.Chime.Length == 0) && IsFirst(g, p); }

        private static void Build(SetPieceStage st, Game g, Product p, State state)
        {
            bool relay = st.Relaying;
            _now = state;
            st.BeginPhase("poweron", 3);
            st.Relayout = () => Build(st, g, p, state);
            bool lesson = Lesson.Active, first = IsFirst(g, p);
            var d = p.Design;
            var b = g.Evaluate(d);
            var company = Theme.Company(g.S.CompanyColor);
            var root = st.Root;
            var back = st.Back;
            var safe = st.Safe;
            var prev = SetPiece.Preview;

            // ---- the phone on the left, the words and figures on the right
            float W = st.W, H = st.H;
            float gap = st.Compact ? 12 : 32;
            float colW = st.Wide ? Mathf.Min(620, W * 0.4f) : st.Compact ? Mathf.Min(430, W * 0.52f) : Mathf.Min(560, W * 0.46f);
            float colX = st.Wide ? W * 0.54f : W - colW;
            float stageW = colX - gap;
            float view = Mathf.Min(Mathf.Min(stageW, H) * (st.Compact ? 0.98f : 0.9f), 760);
            float vx = stageW / 2 - view / 2 + (st.Wide ? W * 0.04f : 0), vy = H / 2 - view / 2;
            float k = view / 640f;

            back.Add(Kit.Backdrop(World.Bench, null, 0.6f));
            var dark = SetPiece.Fill();
            dark.style.backgroundColor = World.Stage.Bottom;
            dark.style.opacity = state.On ? 0.1f : 0.5f;
            back.Add(dark);

            // a pool of light in the company colour behind the phone (bleeds under the insets)
            var vr = st.ToRoot(new Vector2(vx, vy));
            var glow = new SetPiece.Glow { Color = company, Strength = 0.15f };
            var glowBox = SetPiece.Abs(vr.x - 300 * k, vr.y - 300 * k, view + 600 * k, view + 600 * k);
            glowBox.Add(glow);
            glow.style.flexGrow = 1;
            back.Add(glowBox);

            var devBox = SetPiece.Abs(vx, vy, view, view);
            var device = SetPiece.DeviceView(d, view, 0, false);
            devBox.Add(device);
            if (prev != null) { if (prev.PoweringOn) prev.SkipPowerOn(); prev.ScreenPower = state.On ? 1 : 0; prev.FaceFront(0.01f); }
            else ((SetPieceDeviceFront)device).Lit = state.On ? 1 : 0;
            safe.Add(devBox);

            // ---- the power key: a big button over the real key
            const float keySize = 84;
            var key = new VisualElement { name = "power-key" };
            key.style.position = Position.Absolute;
            key.style.width = key.style.height = keySize;
            var mark = new PowerKeyMark();
            key.Add(mark);
            Action place = () =>
            {
                var at = prev != null ? prev.PowerKeyPoint() : new Vector2(0.42f, 0.1f);
                key.style.left = Mathf.Clamp(vx + at.x * view - keySize / 2, 0, W - keySize);
                key.style.top = Mathf.Clamp(vy + at.y * view - keySize / 2, 0, H - keySize);
            };
            place();
            key.schedule.Execute(place).Every(60);
            safe.Add(key);

            Picture hand = null;
            if (!lesson && !st.Short)
            {
                const float hs = 84;
                hand = Kit.Pic("people/hand_tap", hs);
                hand.style.position = Position.Absolute;
                hand.style.left = keySize / 2 - hs * 0.31f + 8; hand.style.top = keySize / 2 - hs * 0.12f + 10;
                key.Add(hand);
                Kit.Bob(hand, 5);
            }

            // ---- the right column. Before: the name and Pip holding his breath. After: the good news.
            var right = SetPiece.Abs(colX, 0, colW, -1);
            right.style.bottom = 0;
            right.style.justifyContent = Justify.Center;
            safe.Add(right);

            var before = new VisualElement { pickingMode = PickingMode.Ignore };
            before.style.alignItems = Align.Center;
            var bname = Kit.Display(p.Name, SetPiece.Fs(56, Theme.FsHuge), Theme.Text, true);
            bname.style.unityTextAlign = TextAnchor.MiddleCenter;
            before.Add(bname);
            if (!lesson) before.Add(Kit.Pic("people/pip_wow", Theme.T.Hero * (st.Compact ? 1.1f : 1f)));
            right.Add(before);

            var after = new VisualElement { pickingMode = PickingMode.Ignore };
            var title = Kit.Row(8);
            // a phone with a camera takes its test photo: Pip and the people who built it
            if (!lesson && TestPhoto.Has(p)) { var shot = TestPhoto.Of(g, p, st.Compact ? 118 : 220); shot.style.rotate = new Rotate(new Angle(-3)); shot.style.marginRight = 6; title.Add(shot); }
            else if (!lesson) title.Add(Kit.Pic("people/pip_cheer", st.Compact ? 64 : 104));
            var words = new VisualElement();
            var big = Kit.Display("It works!", SetPiece.Fs(64, st.Compact ? Theme.FsHuge : Theme.FsGiant), Theme.Amber, true);
            if (st.Regular) big.style.fontSize = 52;
            big.style.whiteSpace = WhiteSpace.NoWrap;
            words.Add(big);
            if (!lesson) words.Add(Kit.Display(p.Name, Theme.FsBig, Theme.Text, true));
            title.Add(words);
            if (lesson) { title.style.justifyContent = Justify.Center; }
            after.Add(title);

            VisualElement panel = null;
            var actions = Kit.Row(12);
            Action<bool> showKeys = null;
            if (!lesson)
            {
                var spec = SpecCard(st, g, p, b);
                spec.style.marginTop = st.Compact ? 6 : 16;
                after.Add(spec);
                actions.style.marginTop = st.Compact ? 8 : 18;
                var next = Kit.ActionButton("Launch it", "icons/nav_products", () =>
                {
                    int id = p.Id;
                    var shell = st.Shell;
                    st.Done();
                    st.Close();
                    if (Flows.OpenLaunch != null) Flows.OpenLaunch(shell, id);
                    else shell.Show(ScreenId.Products);
                }, Kit.BtnKind.Primary);
                next.name = "poweron-next";
                next.style.minWidth = st.Wide ? 220 : 150;
                actions.Add(next);
                if (OffersChime(g, p))
                {
                    var mine = Kit.ActionButton("Its tune", "icons/act_sound", () => showKeys(true));
                    mine.name = "chime-make";
                    actions.Add(mine);
                    panel = Kit.Card(st.Compact ? 14 : 22);
                    panel.name = "chime-panel";
                    panel.style.display = DisplayStyle.None;
                    showKeys = on =>
                    {
                        state.Chime.Open = on;
                        after.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
                        panel.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                        if (on) Tween.FadeIn(panel, 0.2f);
                    };
                    panel.Add(new ChimeKeys(state.Chime, steps =>
                    {
                        Session.SetChime(steps);
                        showKeys(false);
                        mine.style.display = DisplayStyle.None;   // done: Settings has it from here on
                    }, () => showKeys(false)));
                }
                after.Add(actions);
            }
            after.style.display = DisplayStyle.None;
            right.Add(after);
            if (panel != null) right.Add(panel);
            var hint = st.SkipControl();
            var close = StageKit.CloseX(st);   // back to the lab without a plan
            close.style.display = DisplayStyle.None;
            safe.Add(close);
            if (lesson) hint.style.display = DisplayStyle.None;   // the lesson has its own Skip

            // ---- after the press
            bool revealed = false;
            Action reveal = () =>
            {
                if (revealed) return;
                revealed = true;
                before.style.display = DisplayStyle.None;
                hint.style.display = DisplayStyle.None;
                after.style.display = DisplayStyle.Flex;
                if (!lesson) close.style.display = DisplayStyle.Flex;
                if (relay) return;
                Tween.PopIn(after, 0.35f);
                if (first) { Reward.Confetti(60, 1.8f); Sfx.Fanfare(); }
                else Reward.Confetti(24);
            };
            Action finish = () =>
            {
                st.Done();
                if (panel != null && state.Chime.Open) showKeys(true);
                if (lesson && !relay) { g.MarkTutorial(TutorialStep.PowerOn); }
            };
            Action lit = () =>
            {
                if (prev != null) { if (prev.PoweringOn) prev.SkipPowerOn(); else prev.ScreenPower = 1; prev.FaceFront(0.2f); }
                else { ((SetPieceDeviceFront)device).Lit = 1; ((SetPieceDeviceFront)device).Redraw(); }
                Tween.Cancel(dark); dark.style.opacity = 0.1f;
                Tween.Cancel(glow); glow.Strength = 0.85f;
                key.style.display = DisplayStyle.None;
            };
            Action endState = () => { state.On = true; lit(); reveal(); finish(); };

            if (!relay)
            {
                // the turntable's own beats drive the sound
                Action<string> onBeat = null;
                if (prev != null)
                {
                    onBeat = beat =>
                    {
                        if (!st.Alive) return;
                        if (beat == "chime") { Sfx.Chime(); Kit.Haptic(HapticKind.Power); }
                        else if (beat == "shake") Tween.Shake(devBox, 2, 0.3f);
                    };
                    prev.PowerBeat += onBeat;
                }
                st.OnClosed = () =>
                {
                    if (prev != null && onBeat != null) prev.PowerBeat -= onBeat;
                    SetPiece.RestorePreview();
                    if (_now == state) _now = null;
                };
            }
            st.OnSkip = endState;

            Action press = () =>
            {
                if (state.On) return;
                state.On = true;
                state.PressedAt = Time.unscaledTime;
                mark.Pressed = true;
                if (hand != null) hand.style.display = DisplayStyle.None;
                Kit.Haptic(HapticKind.Snap);
                Sfx.Thump();
                if (st.Reduced || relay || st.Relaying) { endState(); if (prev == null || !prev.PoweringOn) Sfx.Chime(); return; }
                bool quick = st.Short;
                Tween.Pulse(key, -0.12f, 0.2f);
                Tween.To(0.7f, t => { dark.style.opacity = Mathf.Lerp(0.5f, 0.1f, t); }, Tween.OutCubic, null, 0.1f, dark);
                Tween.To(1.1f, t => { glow.Strength = Mathf.Lerp(0.15f, 0.85f, t); }, Tween.OutCubic, null, 0.2f, glow);
                key.schedule.Execute(() => key.style.display = DisplayStyle.None).StartingIn(260);
                if (prev != null) prev.PowerOn(null, quick);
                else { ((SetPieceDeviceFront)device).Lit = 1; ((SetPieceDeviceFront)device).Redraw(); st.At(0.5f, () => Sfx.Chime()); }
                st.At(quick ? 0.75f : 2.0f, reveal);
                st.At(quick ? 1.2f : 2.5f, finish);
            };
            Kit.Click(key, press);
            // a tap beside the key presses it too; the tap that pressed it must not skip the show
            st.TapFirst = () =>
            {
                if (!state.On) { press(); return true; }
                return Time.unscaledTime - state.PressedAt < 0.4f;
            };

            if (relay) { if (state.On) endState(); return; }
            Tween.FadeIn(devBox, 0.4f);
            if (st.Short && !lesson) st.At(0.5f, press);
        }

        // ---------------------------------------------------------------- the figures

        private static VisualElement SpecCard(SetPieceStage st, Game g, Product p, BenchResult b)
        {
            var d = p.Design;
            bool compact = st.Compact;
            double price = p.Price > 0 ? p.Price : d.PlannedPrice;
            var shelf = g.ShelfAt(price, p.Id);
            var med = shelf.Medians;
            var r = new double[5];
            double qx = Rating.Qx(b.Axis, med, shelf.Omega, r);
            string band = Defs.BandNames[(int)shelf.Band];

            var c = StageKit.Panel(compact ? 10 : 18);
            var stats = Kit.Row(0);
            stats.style.justifyContent = Justify.SpaceBetween;
            stats.style.flexWrap = Wrap.Wrap;
            Action<string, string, Color, Func<string>> stat = (pic, value, col, tip) =>
            {
                var s = new Kit.StatPill(pic, value, tip, false, -1, Theme.Fs);
                s.style.minHeight = compact ? 30 : 44;
                s.SetColor(col);
                stats.Add(s);
            };
            var fg = g.FocusGroup(d, price, 0);
            stat("icons/star", Math.Max(1, fg.Key - fg.Value).ToString("0") + "-" + Math.Min(10, fg.Key + fg.Value).ToString("0"), Theme.RatingColor(fg.Key),
                () => "Our guess for the review score, from a free panel at " + Game.Money(price) + ": " + (fg.Key - fg.Value).ToString("0.0") + " to " + (fg.Key + fg.Value).ToString("0.0") + ". A paid panel guesses closer. Rival launches can still move it.");
            stat("icons/stat_score", (qx * 100).ToString("0"), qx >= 1 ? Theme.Lime : Theme.Warn,
                () => "Score index. 100 is the middle phone at " + Game.Money(price) + " today. Each bar below counts by how much " + band + " buyers care.");
            stat("icons/axis_stamina", b.Hours.ToString("0") + " h", Theme.Text, () => "Talk time: a " + b.Wh.ToString("0.0") + " Wh battery over a " + b.Draw.ToString("0.00") + " W draw.");
            stat("icons/stat_weight", b.Mass.ToString("0") + " g", Theme.Text, () => "Weight: shell, parts and battery. Too heavy costs build points.");
            stat("icons/stat_cost", ReviewMoney(b.UnitCost), Theme.Text, () => "Cost of one phone: parts " + ReviewMoney(b.PartsCost) + ", assembly " + ReviewMoney(b.AssemblyCost) + ".");
            c.Add(stats);
            float rowH = compact ? (st.H < 360 ? 21 : 25) : 34;
            for (int i = 0; i < 5; i++)
            {
                int kk = i;
                var row = new Kit.PicProgress(ArtKeys.Axis(i), Theme.Axis[i], b.Axis[i].ToString("0"), compact ? 11 : 14, compact ? 22 : 30);
                row.style.height = rowH;
                row.style.marginTop = i == 0 ? 4 : 0;
                row.Text.style.width = compact ? 32 : 44;
                row.Text.style.unityTextAlign = TextAnchor.MiddleRight;
                row.SetMarker(0.5f);
                float target = (float)(r[i] / 2.0);
                row.Set(st.Relaying ? target : 0);
                if (!st.Relaying) row.schedule.Execute(() => row.Set(target)).StartingIn(150 + 70 * i);
                Kit.Tip(row, () => Cap(Defs.AxisNames[kk]) + ": " + b.Axis[kk].ToString("0") + " points, " + Math.Round(r[kk] * 100) + "% of the middle " + band + " phone (" + med[kk].ToString("0") + "). The white line is the middle.");
                c.Add(row);
            }
            return c;
        }

        private static string Cap(string s) { return s.Length > 1 ? s.Substring(0, 1).ToUpperInvariant() + s.Substring(1).ToLowerInvariant() : s; }
        internal static string ReviewMoney(double v) { return Math.Abs(v) < 100 ? "$" + v.ToString("0.00") : Game.Money(v); }
    }
}
