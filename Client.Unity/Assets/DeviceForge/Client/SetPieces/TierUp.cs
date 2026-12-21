using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Lab;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.SetPieces
{
    /// <summary>
    /// The lab illustration (Lab/LabScene, the art Home shows) for one facility, filling the whole screen: the bare
    /// room, then its furniture (<see cref="Drop"/>) and its lamps (<see cref="Lamps"/>). The layers paint once;
    /// the set piece only moves and fades them.
    /// </summary>
    public sealed class TierUpLab : VisualElement
    {
        private readonly VisualElement _props, _light;

        public TierUpLab(Game g, int tier)
        {
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = 0; style.right = 0; style.top = 0; style.bottom = 0;
            var m = Model(g, tier);
            Layer(pen => LabScene.Room(pen, m));
            Layer(pen => LabScene.RoomLive(pen, m));
            _props = Layer(pen => LabScene.Props(pen, m));
            _light = Layer(pen => LabScene.Light(pen, m));
            Layer(LabScene.Vignette);
            // a dark foot for the facility's name
            Layer(pen => new Sk(pen).RectGrad(-200, 600, LabScene.W + 400, LabScene.H - 560, new Color(0.03f, 0.035f, 0.045f, 0f), new Color(0.03f, 0.035f, 0.045f, 0.8f), 24));
        }

        private VisualElement Layer(Action<ILabPen> paint)
        {
            var e = new VisualElement();
            e.usageHints = UsageHints.DynamicTransform;
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            e.style.left = -LabView.Over; e.style.top = -LabView.Over; e.style.right = -LabView.Over; e.style.bottom = -LabView.Over;
            e.Add(new SceneCanvas(paint));
            Add(e);
            return e;
        }

        /// <summary>The benches and what is on them: 0 = up out of the way and invisible, 1 = in place (may overshoot).</summary>
        public void Drop(float k)
        {
            _props.style.opacity = Mathf.Clamp01(k * 3);
            _props.style.translate = new Translate(0, -90 * (1 - k));
        }

        /// <summary>The lamps, 0..1.</summary>
        public void Lamps(float k) { _light.style.opacity = Mathf.Clamp01(k); }

        public void SetAll(float k) { Drop(k); Lamps(k); }

        private static LabModel Model(Game g, int tier)
        {
            var s = g.S;
            var m = new LabModel { Facility = Mathf.Max(1, tier), Era = Defs.EraOfYear(g.Year), Year = g.Year, Trophies = s.Trophies.Count, Company = Theme.Company(s.CompanyColor) };
            m.Month = Mathf.Clamp((int)((g.WeekOfYear - 1) / (52f / 12f)), 0, 11);
            for (int t = 0; t < 6 && t < s.Tiers.Length; t++) { m.Tiers[t] = s.Tiers[t]; m.MaxTiers[t] = Defs.Tracks[t].Tiers; m.TrackShort[t] = Defs.Tracks[t].Short; }
            var shipped = new List<Product>();
            foreach (var p in s.Products) if (p.Owner < 0 && p.LaunchWeek >= 0 && p.Design != null) shipped.Add(p);
            shipped.Sort((a, b) => a.LaunchWeek.CompareTo(b.LaunchWeek));
            for (int i = Mathf.Max(0, shipped.Count - LabScene.ShelfCapacity(m)); i < shipped.Count; i++)
            {
                var d = shipped[i].Design;
                m.Shelf.Add(new ShelfDevice { Shell = SetPiece.ShellColor(d), Aspect = d.W > 1 ? (float)(d.H / d.W) : 2.3f, OnSale = g.OnSale(shipped[i]) });
            }
            return m;
        }
    }

    /// <summary>
    /// Tier-up (§13.3 moment 5, 6 s; short 2 s): push in on the old lab, white-out, the new lab's
    /// furniture drops in on a spring and its lamps flicker on, the facility name, then an unlock card listing what is new.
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
            // The lab art fills the whole screen behind the text on every class. Compact: WORKSHOP 48 bottom left, a 300 u card
            // right-aligned under the Skip button, Continue under the card.
            bool compact = stage.Compact || stage.H < 560;
            float side = stage.Wide ? 80 : compact ? 0 : 40;
            float cardW = stage.Wide ? 400 : compact ? Mathf.Min(264, stage.W * 0.42f) : 340;   // narrow: the device shelf stays in view
            float top = Layout.Touch ? Theme.T.CtlH + 8 : (stage.Wide ? 110 : compact ? 24 : 72);

            var sceneHost = SetPiece.Fill();
            stage.Back.Add(sceneHost);
            var oldScene = new TierUpLab(g, from.Tier);
            var newScene = new TierUpLab(g, to.Tier);
            newScene.SetAll(0);
            newScene.style.opacity = 0;
            sceneHost.Add(oldScene);
            sceneHost.Add(newScene);

            var caps = Kit.Caps("Moving day · " + g.DateLabel, Theme.Amber);
            caps.style.position = Position.Absolute; caps.style.left = side; caps.style.top = stage.Wide ? 32 : compact ? 0 : 12;
            // a dark backing: the art behind it can be the lit pegboard
            caps.style.backgroundColor = new Color(0.03f, 0.035f, 0.045f, 0.72f);
            caps.style.paddingLeft = caps.style.paddingRight = 8; caps.style.paddingTop = caps.style.paddingBottom = 4;
            Kit.Radius(caps, 6);
            safe.Add(caps);

            var name = Kit.Col(4);
            name.style.position = Position.Absolute; name.style.left = side; name.style.bottom = stage.Wide ? 36 : compact ? 0 : 16;
            name.style.maxWidth = stage.W - side - cardW - 16;
            name.Add(Kit.Caps("Welcome to the", Theme.Text));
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
                Tween.Cancel("tierup-props"); Tween.Cancel("tierup-lamps"); Tween.Cancel(newScene);
                newScene.SetAll(1); newScene.style.opacity = 1; oldScene.style.display = DisplayStyle.None;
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
                stage.At(0.15f, () => { Sfx.Whoosh(); Tween.To(1.1f, k => { float sc = 1 + 0.35f * k; sceneHost.style.scale = new Scale(new Vector3(sc, sc, 1)); }, Tween.InOutCubic, null, 0, sceneHost); });
                stage.At(1.0f, () => Tween.To(0.3f, k => flash(k), Tween.OutCubic, null, 0, white));
                stage.At(1.35f, () =>
                {
                    Tween.Cancel(sceneHost);
                    sceneHost.style.scale = new Scale(Vector3.one);
                    oldScene.style.opacity = 0;
                    newScene.style.opacity = 1;
                    Tween.To(0.7f, k => flash(1 - k), Tween.OutCubic, null, 0, white);
                    // the furniture lands, then the lamps flicker on
                    Tween.To(0.7f, k => newScene.Drop(k), Tween.Spring, null, 0.25f, "tierup-props");
                    Tween.To(0.6f, k => newScene.Lamps(k < 0.2f ? 0.7f : k < 0.35f ? 0.15f : k < 0.5f ? 0.8f : k), Tween.Linear, null, 0.85f, "tierup-lamps");
                    stage.At(0.55f, () => Sfx.Place());
                    stage.At(0.9f, () => Sfx.Click());
                });
                stage.At(2.5f, () => { name.style.opacity = 1; Tween.PopIn(name, 0.45f); Sfx.Fanfare(); });
                stage.At(3.2f, showCard);
                stage.At(4.4f, end);
            }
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
