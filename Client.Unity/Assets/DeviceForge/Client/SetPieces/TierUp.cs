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
    /// A small vector lab for the Tier-up set piece: back wall, floor and the props the design lists
    /// for each facility (§11.2). Each prop has a drop value (0 = above, 1 = in place) so they can
    /// fall in on staggered springs. Shelved devices and trophies carry over between tiers.
    /// </summary>
    public sealed class TierUpLab : Drawn
    {
        public int Tier = 1;
        public float[] Drop = new float[8];
        public readonly List<Color> Devices = new List<Color>();
        public int Trophies;
        public float Glow = 1;

        public int PropCount { get { return Tier <= 1 ? 4 : 6; } }

        public void SetAll(float v) { for (int i = 0; i < Drop.Length; i++) Drop[i] = v; Redraw(); }

        protected override void Draw(Painter2D p, Rect r)
        {
            // scene space is 1600 x 800, letterboxed into r
            float s = Mathf.Min(r.width / 1600f, r.height / 800f);
            var o = new Vector2(r.center.x - 800 * s, r.center.y - 400 * s);
            Vector2 P(float x, float y) { return o + new Vector2(x * s, y * s); }
            Rect R(float x, float y, float w, float h) { return new Rect(o.x + x * s, o.y + y * s, w * s, h * s); }

            bool garage = Tier <= 1;
            var wall = garage ? Theme.Hex(0x1E2229) : Theme.Hex(0x232831);
            var floor = garage ? Theme.Hex(0x15181D) : Theme.Hex(0x1A1D22);
            FillRoundRect(p, R(0, 0, 1600, 800), 18 * s, wall);
            p.fillColor = floor;
            p.BeginPath(); p.MoveTo(P(0, 600)); p.LineTo(P(1600, 600)); p.LineTo(P(1600, 800)); p.LineTo(P(0, 800)); p.ClosePath(); p.Fill();
            Line(p, P(0, 600), P(1600, 600), Theme.Hairline, 2 * s);
            // (no lamp pool: Painter2D's translucent fills read as a flat disc or rug here, not as light)
            _ = Glow;

            for (int i = 0; i < PropCount; i++)
            {
                float d = Mathf.Clamp(Drop[i], -0.3f, 1.3f);
                if (d <= 0.001f) continue;
                float dy = (1 - d) * -160;
                if (garage) GarageProp(p, i, dy, s, P, R);
                else WorkshopProp(p, i, dy, s, P, R);
            }
        }

        private void GarageProp(Painter2D p, int i, float dy, float s, Func<float, float, Vector2> P, Func<float, float, float, float, Rect> R)
        {
            switch (i)
            {
                case 0: // roller door with a night street through the gap
                    FillRoundRect(p, R(80, 120 + dy, 520, 480), 6 * s, Theme.Hex(0x2A2F38));
                    for (int k = 0; k < 14; k++) Line(p, P(90, 140 + k * 30 + dy), P(590, 140 + k * 30 + dy), Theme.Hex(0x343A45), 3 * s);
                    FillRoundRect(p, R(80, 560 + dy, 520, 40), 2 * s, Theme.Hex(0x0E1420));
                    Circle(p, P(470, 580 + dy), 10 * s, new Color(1f, 0.8f, 0.4f, 0.8f));
                    break;
                case 1: // folding bench
                    FillRoundRect(p, R(660, 440 + dy, 520, 26), 4 * s, Theme.Copper);
                    Line(p, P(700, 466 + dy), P(760, 600 + dy), Theme.Hex(0x6B7380), 8 * s);
                    Line(p, P(760, 466 + dy), P(700, 600 + dy), Theme.Hex(0x6B7380), 8 * s);
                    Line(p, P(1080, 466 + dy), P(1140, 600 + dy), Theme.Hex(0x6B7380), 8 * s);
                    Line(p, P(1140, 466 + dy), P(1080, 600 + dy), Theme.Hex(0x6B7380), 8 * s);
                    FillRoundRect(p, R(760, 410 + dy, 120, 30), 4 * s, Theme.BoardGreen);
                    FillRoundRect(p, R(900, 420 + dy, 60, 20), 3 * s, Theme.Raised2);
                    break;
                case 2: // lamp
                    Line(p, P(1120, 440 + dy), P(1060, 300 + dy), Theme.Hex(0x8C96A3), 6 * s);
                    Line(p, P(1060, 300 + dy), P(960, 330 + dy), Theme.Hex(0x8C96A3), 6 * s);
                    p.fillColor = Theme.Amber;
                    p.BeginPath(); p.MoveTo(P(930, 320 + dy)); p.LineTo(P(990, 300 + dy)); p.LineTo(P(1000, 350 + dy)); p.LineTo(P(940, 370 + dy)); p.ClosePath(); p.Fill();
                    break;
                case 3: Shelf(p, 1260, 300, 260, dy, s, P, R); break;
            }
        }

        private void WorkshopProp(Painter2D p, int i, float dy, float s, Func<float, float, Vector2> P, Func<float, float, float, float, Rect> R)
        {
            switch (i)
            {
                case 0: // pegboard wall with tools
                    FillRoundRect(p, R(80, 110 + dy, 480, 300), 8 * s, Theme.Hex(0x6E5A40));
                    for (int x = 0; x < 15; x++) for (int y = 0; y < 9; y++) Circle(p, P(104 + x * 31, 132 + y * 31 + dy), 3 * s, Theme.Hex(0x4A3C2A));
                    Line(p, P(150, 160 + dy), P(150, 300 + dy), Theme.Hex(0xC9CED6), 8 * s);
                    Line(p, P(220, 160 + dy), P(250, 280 + dy), Theme.Amber, 8 * s);
                    Circle(p, P(330, 220 + dy), 34 * s, Theme.Hex(0x2E3440));
                    FillRoundRect(p, R(420, 160 + dy, 90, 140), 6 * s, Theme.Red);
                    break;
                case 1: // whiteboard of research
                    FillRoundRect(p, R(620, 120 + dy, 420, 250), 6 * s, Theme.Hex(0xE6E1D6));
                    StrokeRoundRect(p, R(620, 120 + dy, 420, 250), 6 * s, Theme.Hex(0x8A8F99), 4 * s);
                    for (int k = 0; k < 4; k++) Line(p, P(650, 160 + k * 46 + dy), P(650 + 120 + 60 * ((k * 7) % 4), 160 + k * 46 + dy), k % 2 == 0 ? Theme.Blue : Theme.Red, 4 * s);
                    p.strokeColor = Theme.Teal; p.lineWidth = 4 * s;
                    p.BeginPath(); p.MoveTo(P(860, 330 + dy)); p.LineTo(P(920, 280 + dy)); p.LineTo(P(960, 300 + dy)); p.LineTo(P(1010, 210 + dy)); p.Stroke();
                    break;
                case 2: // long bench
                    FillRoundRect(p, R(560, 440 + dy, 640, 30), 4 * s, Theme.Copper);
                    FillRoundRect(p, R(590, 470 + dy, 30, 130), 3 * s, Theme.Hex(0x4A3C2A));
                    FillRoundRect(p, R(1140, 470 + dy, 30, 130), 3 * s, Theme.Hex(0x4A3C2A));
                    FillRoundRect(p, R(660, 405 + dy, 140, 35), 4 * s, Theme.BoardGreen);
                    FillRoundRect(p, R(840, 395 + dy, 120, 45), 4 * s, Theme.Raised2);
                    FillRoundRect(p, R(850, 402 + dy, 100, 26), 3 * s, Theme.Hex(0x2EC4B6, 0.5f));
                    break;
                case 3: // lamp
                    Line(p, P(1160, 440 + dy), P(1100, 290 + dy), Theme.Hex(0x8C96A3), 6 * s);
                    Line(p, P(1100, 290 + dy), P(1000, 320 + dy), Theme.Hex(0x8C96A3), 6 * s);
                    p.fillColor = Theme.Amber;
                    p.BeginPath(); p.MoveTo(P(970, 310 + dy)); p.LineTo(P(1030, 290 + dy)); p.LineTo(P(1040, 340 + dy)); p.LineTo(P(980, 360 + dy)); p.ClosePath(); p.Fill();
                    break;
                case 4: Shelf(p, 1260, 180, 280, dy, s, P, R); Shelf(p, 1260, 330, 280, dy, s, P, R, true); break;
                case 5: // window on the street
                    FillRoundRect(p, R(1260, 430 + dy, 280, 150), 6 * s, Theme.Hex(0x0E1420));
                    StrokeRoundRect(p, R(1260, 430 + dy, 280, 150), 6 * s, Theme.Hex(0x3A4250), 6 * s);
                    Line(p, P(1400, 430 + dy), P(1400, 580 + dy), Theme.Hex(0x3A4250), 6 * s);
                    Circle(p, P(1320, 470 + dy), 6 * s, new Color(1f, 0.85f, 0.5f, 0.9f));
                    Circle(p, P(1480, 500 + dy), 4 * s, new Color(1f, 0.85f, 0.5f, 0.7f));
                    break;
            }
        }

        /// <summary>A shelf plank with your shipped devices (and trophies on the second shelf).</summary>
        private void Shelf(Painter2D p, float x, float y, float w, float dy, float s, Func<float, float, Vector2> P, Func<float, float, float, float, Rect> R, bool trophies = false)
        {
            FillRoundRect(p, R(x, y + dy, w, 14), 3 * s, Theme.Hex(0x5E4A35));
            if (!trophies)
            {
                int n = Mathf.Min(8, Devices.Count);
                for (int k = 0; k < n; k++)
                {
                    var c = Devices[k];
                    FillRoundRect(p, R(x + 14 + k * 32, y - 62 + dy, 24, 60), 5 * s, c);
                    FillRoundRect(p, R(x + 18 + k * 32, y - 56 + dy, 16, 20), 2 * s, Theme.Hex(0x9BD94C, 0.5f));
                }
            }
            else
            {
                int n = Mathf.Min(6, Trophies);
                for (int k = 0; k < n; k++)
                {
                    float cx = x + 30 + k * 42;
                    p.fillColor = Theme.Amber;
                    p.BeginPath(); p.MoveTo(P(cx - 14, y - 50 + dy)); p.LineTo(P(cx + 14, y - 50 + dy)); p.LineTo(P(cx + 8, y - 24 + dy)); p.LineTo(P(cx - 8, y - 24 + dy)); p.ClosePath(); p.Fill();
                    FillRoundRect(p, R(cx - 3, y - 26 + dy, 6, 14), 1, Theme.AmberDeep);
                    FillRoundRect(p, R(cx - 12, y - 12 + dy, 24, 10), 2, Theme.AmberDeep);
                }
            }
        }
    }

    /// <summary>
    /// Tier-up (§13.3 moment 5, 6 s; short 2 s): push in on the old lab, white-out, the new lab's props
    /// drop in on springs 40 ms apart, the facility name, then an unlock card listing what is new.
    /// </summary>
    public static class TierUp
    {
        /// <summary>
        /// Plays the move from one facility tier to another (call after G.UpgradeFacility). done runs when
        /// the piece closes, or at once when set pieces are off (smoke runs), in which case a toast shows.
        /// </summary>
        public static void Play(Shell shell, int fromTier, int toTier, Action done)
        {
            var g = Session.G;
            if (g == null || toTier < 1 || toTier > Defs.Facilities.Length) { done?.Invoke(); return; }
            var from = Defs.Facilities[Mathf.Clamp(fromTier, 1, Defs.Facilities.Length) - 1];
            var to = Defs.Facilities[toTier - 1];
            bool ran = SetPiece.Run(shell, stage => Build(stage, g, from, to, done));
            if (!ran)
            {
                shell.Toast("Moved into the " + to.Name + ": room for " + to.StaffCap + " engineers and " + to.Bays + " research bays.", Theme.Lime, IconKind.Home);
                done?.Invoke();
            }
        }

        private static void Build(SetPieceStage stage, Game g, FacilityDef from, FacilityDef to, Action done)
        {
            bool relay = stage.Relaying;
            stage.BeginPhase("tierup", 3);
            stage.OnClosed = () => done?.Invoke();
            stage.Relayout = () => Build(stage, g, from, to, done);
            stage.OnAdvance = stage.Close;
            var root = stage.Root;
            var safe = stage.Safe;

            // ---- geometry (LAYOUT §4.10). Wide: today's insets (80 / 70 / 150). Regular: giant 72, card 380.
            // Compact: the lab art fits the safe height (letterboxed on Ink), WORKSHOP 48 bottom left, a 300 u card
            // right-aligned under the Skip button, Continue under the card.
            bool compact = stage.Compact || stage.H < 560;
            float side = stage.Wide ? 80 : compact ? 0 : 40;
            float cardW = stage.Wide ? 520 : compact ? Mathf.Min(300, stage.W * 0.42f) : 380;
            float top = Layout.Touch ? Theme.T.CtlH + 8 : (stage.Wide ? 110 : compact ? 24 : 72);

            var sceneHost = SetPiece.Fill();
            if (compact) { sceneHost.style.left = 0; sceneHost.style.right = 0; sceneHost.style.top = 0; sceneHost.style.bottom = 0; }
            else { sceneHost.style.left = side; sceneHost.style.right = side; sceneHost.style.top = stage.Wide ? 70 : 40; sceneHost.style.bottom = stage.Wide ? 150 : 120; }
            safe.Add(sceneHost);
            var oldScene = MakeScene(g, from.Tier);
            var newScene = MakeScene(g, to.Tier);
            oldScene.SetAll(1);
            newScene.SetAll(0);
            newScene.style.opacity = 0;
            sceneHost.Add(oldScene);
            sceneHost.Add(newScene);

            var caps = Kit.Caps("Moving day · " + g.DateLabel, Theme.Amber);
            caps.style.position = Position.Absolute; caps.style.left = side; caps.style.top = stage.Wide ? 32 : compact ? 0 : 12;
            safe.Add(caps);

            var name = Kit.Col(4);
            name.style.position = Position.Absolute; name.style.left = side; name.style.bottom = stage.Wide ? 36 : compact ? 0 : 16;
            name.style.maxWidth = stage.W - side - cardW - 16;
            name.Add(Kit.Caps("Welcome to the", Theme.TextDim));
            var big = Kit.Display(to.Name.ToUpperInvariant(), Theme.FsGiant, Theme.Text, true);   // 48 / 72 / 96
            big.style.whiteSpace = WhiteSpace.Normal;
            name.Add(big);
            name.style.opacity = 0;
            name.pickingMode = PickingMode.Ignore;
            safe.Add(name);

            var card = UnlockCard(g, from, to, compact);
            card.style.position = Position.Absolute; card.style.right = side; card.style.top = top;
            card.style.width = cardW;
            card.style.opacity = 0;
            safe.Add(card);

            var white = SetPiece.Fill();
            white.style.backgroundColor = Color.white;
            white.style.opacity = 0;
            stage.Back.Add(white);
            // the white-out covers the content too: a second sheet above Safe
            var whiteTop = SetPiece.Fill();
            whiteTop.style.backgroundColor = Color.white;
            whiteTop.style.opacity = 0;

            bool ended = false;
            float endedAt = 0;
            var cont = Kit.Button("Continue", () => stage.Close(), Kit.BtnKind.Primary);
            cont.style.position = Position.Absolute; cont.style.right = side; cont.style.bottom = stage.Wide ? 40 : compact ? 0 : 16;
            if (!compact) cont.style.minWidth = 200;
            cont.style.display = DisplayStyle.None;
            safe.Add(cont);
            safe.Add(whiteTop);
            var hint = stage.SkipControl();

            Action end = () =>
            {
                if (ended) return;
                ended = true; endedAt = Tween.Now;
                Tween.Cancel(sceneHost); sceneHost.style.scale = new Scale(Vector3.one);
                for (int i = 0; i < newScene.Drop.Length; i++) Tween.Cancel("tierup-prop-" + i);
                newScene.SetAll(1); newScene.style.opacity = 1; oldScene.style.opacity = 0;
                Tween.Cancel(white); white.style.opacity = 0; whiteTop.style.opacity = 0;
                name.style.opacity = 1;
                card.style.opacity = 1; card.style.translate = new Translate(0, 0);
                cont.style.display = DisplayStyle.Flex;
                hint.style.display = DisplayStyle.None;
                stage.Done();
            };
            stage.OnSkip = end;
            if (!relay)
                root.RegisterCallback<ClickEvent>(e =>
                {
                    if (!stage.Finished || Tween.Now - endedAt < 0.3f || e.target is Button || stage.Guarded) return;
                    if (SetPiece.FromTip(e.target as VisualElement, root)) return;
                    stage.Close();
                });

            Action showCard = () => { card.style.opacity = 1; Tween.SlideIn(card, 80 * (compact ? 0.5f : 1f), 0.45f); Sfx.Whoosh(); };
            Action<float> flash = v => { white.style.opacity = v; whiteTop.style.opacity = v; };

            if (relay) { end(); return; }

            if (stage.Reduced)
            {
                // reduce motion: a 1 s crossfade to the end state
                newScene.SetAll(1);
                SetPiece.Fade(oldScene, 1, 0, 1f);
                SetPiece.Fade(newScene, 0, 1, 1f);
                SetPiece.Fade(name, 0, 1, 1f);
                SetPiece.Fade(card, 0, 1, 1f, stage.Guard(end));
            }
            else if (stage.Short)
            {
                // short version (2 s): crossfade, then the unlock card
                newScene.SetAll(1);
                stage.At(0.05f, () => Tween.To(0.8f, k => { oldScene.style.opacity = 1 - k; newScene.style.opacity = k; }, Tween.InOutCubic, null, 0, newScene));
                stage.At(0.6f, () => { name.style.opacity = 1; Tween.FadeIn(name, 0.4f); Sfx.Chime(); });
                stage.At(0.9f, showCard);
                stage.At(1.8f, end);
            }
            else
            {
                // the push-in stays inside the screen: Root clips
                stage.At(0.15f, () => { Sfx.Whoosh(); Tween.To(1.1f, k => { float sc = 1 + 0.35f * k; sceneHost.style.scale = new Scale(new Vector3(sc, sc, 1)); oldScene.Glow = 1 + 0.4f * k; oldScene.Redraw(); }, Tween.InOutCubic, null, 0, sceneHost); });
                stage.At(1.0f, () => Tween.To(0.3f, k => flash(k), Tween.OutCubic, null, 0, white));
                stage.At(1.35f, () =>
                {
                    Tween.Cancel(sceneHost);
                    sceneHost.style.scale = new Scale(Vector3.one);
                    oldScene.style.opacity = 0;
                    newScene.style.opacity = 1;
                    Tween.To(0.7f, k => flash(1 - k), Tween.OutCubic, null, 0, white);
                    for (int i = 0; i < newScene.PropCount; i++)
                    {
                        int idx = i;
                        Tween.To(0.7f, k => { newScene.Drop[idx] = k; newScene.Redraw(); }, Tween.Spring, null, 0.25f + 0.04f * i, "tierup-prop-" + i);
                        stage.At(0.45f + 0.04f * i, () => Sfx.Place());
                    }
                });
                stage.At(2.5f, () => { name.style.opacity = 1; Tween.PopIn(name, 0.45f); Sfx.Fanfare(); });
                stage.At(3.2f, showCard);
                stage.At(4.4f, end);
            }
        }

        private static TierUpLab MakeScene(Game g, int tier)
        {
            var s = new TierUpLab { Tier = tier, Trophies = g.S.Trophies.Count };
            s.style.position = Position.Absolute;
            s.style.left = 0; s.style.right = 0; s.style.top = 0; s.style.bottom = 0;
            s.pickingMode = PickingMode.Ignore;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && p.Design != null) s.Devices.Add(Theme.Shells[Mathf.Clamp(p.Design.ShellColor, 0, Theme.Shells.Length - 1)]);
            return s;
        }

        private static VisualElement UnlockCard(Game g, FacilityDef from, FacilityDef to, bool compact)
        {
            var c = Kit.Card(24);
            c.style.backgroundColor = Theme.Panel;
            c.style.borderTopWidth = 3; c.style.borderTopColor = Theme.Lime;
            c.Add(Kit.Caps("Unlocked", Theme.Lime));
            c.Add(Kit.Fixed(-1, Theme.Sp(10)));
            Line(c, compact, IconKind.Company, "Room for " + to.StaffCap + " engineers", "was " + from.StaffCap);
            Line(c, compact, IconKind.Flask, to.Bays + " research bays", "was " + from.Bays + ": run two projects at once");
            Line(c, compact, IconKind.Plus, "Lab levels up to " + (2 * to.Tier + 2), "was " + (2 * from.Tier + 2));
            foreach (var v in Defs.Venues)
                if (v.MinFacility == to.Tier) Line(c, compact, IconKind.Trophy, v.Name + " launches", "+" + (v.P * 100).ToString("0") + " points of launch reach for " + Game.Money(v.Cost));
            Line(c, compact, IconKind.Cash, "Upkeep " + Game.Money(to.WeeklyCost) + " a week", "rent was " + Game.Money(from.WeeklyCost));
            var n = Kit.Dim("Your shelf of devices" + (g.S.Trophies.Count > 0 ? " and your trophies" : "") + " came with you.", Theme.FsSmall);
            n.style.marginTop = Theme.Sp(8);
            c.Add(n);
            return c;
        }

        /// <summary>One unlock: icon, the line and what it was. Compact: one 14 u line, the "was" in its tip (LAYOUT §4.10).</summary>
        private static void Line(VisualElement host, bool compact, IconKind icon, string main, string sub)
        {
            var row = Kit.Row(12);
            row.style.marginBottom = Theme.Sp(10);
            row.Add(new Icon(icon, Theme.T.Icon, Theme.Amber));
            if (compact)
            {
                var t = Kit.Strong(main, Theme.Fs);
                t.style.flexShrink = 1;
                row.Add(t);
                Kit.Tip(row, () => main + ": " + sub + ".");
            }
            else
            {
                var col = Kit.Col(0);
                col.style.flexShrink = 1;
                col.Add(Kit.Strong(main, Theme.Fs));
                col.Add(Kit.Dim(sub, Theme.FsTiny));
                row.Add(col);
            }
            host.Add(row);
        }
    }
}
