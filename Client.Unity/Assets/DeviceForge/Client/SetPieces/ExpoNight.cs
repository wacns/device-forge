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
    /// Expo night (docs/VISUAL.md §3.10): the awards stage. For each award in G.LastAwards the trophy, the nominees on the
    /// three plinths, an envelope, and the winner changes to the highest plinth with its maker beside it and confetti. A tap
    /// finishes the running award, the next one moves on. The last page has every trophy with the face of who won it; the
    /// company's very first trophy gets a moment of its own.
    /// </summary>
    public static class ExpoNight
    {
        private static readonly string[] Trophies = { "icons/trophy_device", "icons/trophy_value", "icons/axis_build", "icons/trophy_innovator" };
        private static readonly string[] Criteria =
        {
            "The highest review score among this year's launches.",
            "The strongest value for money.",
            "The best build on its shelf, with a score of 7 or more.",
            "The most first-ever technology.",
        };
        private static readonly string[] MetricPics = { "icons/star", "icons/stat_price", "icons/axis_build", "icons/state_new" };

        [AppInit]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.ExpoAwards] = (sh, e) =>
            {
                var g = Session.G;
                if (g == null || g.LastAwards.Count == 0 || !Play(sh))
                    sh.Toast("The Expo prizes are out", Theme.Amber, "icons/trophy_device");
            };
        }

        /// <summary>Plays the awards in G.LastAwards. Returns false if there are none or set pieces are off.</summary>
        public static bool Play(Shell shell)
        {
            var g = Session.G;
            if (g == null || g.LastAwards.Count == 0) return false;
            var awards = new List<Game.AwardResult>(g.LastAwards);
            // the awards' own year: a replay after the new year still belongs to the show it came from
            int year = g.S.AwardLog.Count > 0 ? g.S.AwardLog[g.S.AwardLog.Count - 1].Year : g.Year;
            int wins = 0;
            foreach (var a in awards) if (a.Winner.Owner < 0) wins++;
            var n = new Night { G = g, Awards = awards, Year = year, Wins = wins, FirstEver = wins > 0 && g.S.Trophies.Count <= wins };
            return SetPiece.Run(shell, stage => Build(stage, n));
        }

        private sealed class Night
        {
            public SetPieceStage Stage;
            public Game G;
            public List<Game.AwardResult> Awards;
            public int Year, Wins;
            public bool Short, FirstEver;
            public SceneArt Scene;
            public VisualElement Content, Actors, Hint;
            public int Index = -1;
            public bool AwardEnded;
            public float EndedAt;
        }

        private static int AwardIndex(string award)
        {
            string a = award ?? "";
            return a.StartsWith("Best Value", StringComparison.Ordinal) ? 1 : a.StartsWith("Design", StringComparison.Ordinal) ? 2 : a.StartsWith("Innovator", StringComparison.Ordinal) ? 3 : 0;
        }

        /// <summary>The trophy picture of an award ("Best Value", "Innovator 2001: Pip 1", ...).</summary>
        public static string TrophyFor(string award) { return Trophies[AwardIndex(award)]; }

        private static string Metric(int award, Product p)
        {
            if (p.Review == null) return "";
            switch (award)
            {
                case 1: return Kit.Signed(p.Review.V, "0.0");
                case 2: return Math.Round(p.Review.R_k[(int)Axis.Build] * 100).ToString("0") + "%";
                case 3: return Kit.Signed(p.Review.FirstEver + p.Review.NewTier, "0.00");
                default: return p.Review.R.ToString("0.0");
            }
        }

        private static string MetricWords(int award)
        {
            switch (award)
            {
                case 1: return "value points";
                case 2: return "of the middle build on its shelf";
                case 3: return "points for new technology";
                default: return "review score";
            }
        }

        private static void Build(SetPieceStage stage, Night n)
        {
            stage.BeginPhase("expo", 3);
            n.Stage = stage;
            n.Short = stage.Short || stage.Reduced;
            BuildBase(n);

            // a tap moves on once an award has ended (the first tap of an award ends it: the stage's own skip)
            stage.Root.RegisterCallback<ClickEvent>(e =>
            {
                if (e.target is Button || stage.Guarded || SetPiece.FromTip(e.target as VisualElement, stage.Root)) return;
                if (n.AwardEnded && Tween.Now - n.EndedAt > 0.25f) NextAward(n);
            });

            // the opening: tonight's trophies
            var intro = new VisualElement { pickingMode = PickingMode.Ignore };
            intro.style.position = Position.Absolute;
            intro.style.left = intro.style.right = 0; intro.style.top = 0;
            intro.style.alignItems = Align.Center;
            intro.Add(SetPiece.Headline("Awards night " + n.Year, Theme.FsHuge));
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = stage.H * (stage.Compact ? 0.08f : 0.2f);
            for (int i = 0; i < n.Awards.Count; i++)
            {
                var t = Kit.Pic(TrophyFor(n.Awards[i].Award), stage.Compact ? 92 : 170);
                t.style.marginLeft = t.style.marginRight = 6;
                row.Add(t);
                Tween.PopIn(t, 0.35f, 0.2f + 0.15f * i);
            }
            intro.Add(row);
            n.Content.Add(intro);
            Sfx.Whoosh();
            stage.OnSkip = () => { n.AwardEnded = true; n.EndedAt = Tween.Now - 1; NextAward(n); };
            stage.Relayout = () => { BuildBase(n); NextAward(n); };
            stage.At(n.Short ? 1.1f : 2.0f, () => { stage.Done(); NextAward(n); });
        }

        /// <summary>The night's frame: the stage picture, the layers and the skip control.</summary>
        private static void BuildBase(Night n)
        {
            var stage = n.Stage;
            n.Scene = new SceneArt(stage, "scenes/set_awards", 960, 432, 0.5f, 1f);
            stage.Back.Add(n.Scene);
            stage.Back.Add(StageKit.Shade(true, stage.Screen.y * 0.3f, 0.6f));
            n.Actors = SetPiece.Fill();   // phones and faces: Root coordinates, like the plinths under them
            stage.Back.Add(n.Actors);
            n.Content = SetPiece.Fill();
            stage.Safe.Add(n.Content);
            n.Hint = stage.SkipControl();
        }

        private static void NextAward(Night n)
        {
            if (!n.Stage.Alive) return;
            n.Index++;
            n.Content.Clear();
            n.Actors.Clear();
            n.AwardEnded = false;
            if (n.Index >= n.Awards.Count) { Finale(n); return; }
            n.Stage.BeginPhase("expo.award", int.MaxValue);
            ShowAward(n, n.Awards[n.Index]);
        }

        // the plinths' tops in the picture: first (the highest), second, third
        private static readonly Vector2[] Plinths = { new Vector2(0.5f, 0.538f), new Vector2(0.307f, 0.637f), new Vector2(0.692f, 0.699f) };

        private static void ShowAward(Night n, Game.AwardResult a)
        {
            var stage = n.Stage;
            var g = n.G;
            bool relay = stage.Relaying;
            bool mineWon = a.Winner.Owner < 0;
            int kind = AwardIndex(a.Award);
            stage.Relayout = () => { BuildBase(n); ShowAward(n, a); };
            stage.OnAdvance = () => { if (n.AwardEnded) NextAward(n); };

            // ---- the trophy and its name
            float pic = stage.Compact ? 48 : 96;
            var title = new VisualElement { pickingMode = PickingMode.Ignore };
            title.style.flexDirection = FlexDirection.Row;
            title.style.alignItems = Align.Center;
            title.Add(Kit.Pic(Trophies[kind], pic));
            var head = Kit.Display(a.Award, stage.Compact ? Theme.FsTitle : Theme.FsHuge, Theme.Text, true);
            head.style.whiteSpace = WhiteSpace.NoWrap;
            head.style.marginLeft = 8;
            title.Add(head);
            title.Add(Kit.Why(Criteria[kind]));
            var titleBox = SetPiece.Centered(title, 0, stage.SkipReserve);
            n.Content.Add(titleBox);

            // ---- the nominees: the winner starts on any plinth but takes the highest one at the end
            var noms = new List<Product>(a.Nominees);
            if (!noms.Contains(a.Winner)) noms.Insert(0, a.Winner);
            if (noms.Count > 3) noms.RemoveRange(3, noms.Count - 3);
            noms.Sort((x, y) => (x.Id * 31 % 17 != y.Id * 31 % 17) ? (x.Id * 31 % 17).CompareTo(y.Id * 31 % 17) : x.Id.CompareTo(y.Id));
            int winAt = noms.IndexOf(a.Winner);
            var topLeft = stage.ToRoot(Vector2.zero);
            float titleBottom = topLeft.y + pic + 2;
            float room = n.Scene.At(0, Plinths[0].y).y - titleBottom;
            float size = Mathf.Min(room * 1.12f, n.Scene.Width * 0.17f, 420);
            Func<int, float, Vector2> foot = (slot, s) => n.Scene.At(Plinths[slot].x, Plinths[slot].y) + new Vector2(0, s * 0.02f);
            var phones = new List<VisualElement>();
            var faces = new List<VisualElement>();
            var chips = new List<VisualElement>();
            float face = stage.Compact ? 46 : 84;
            for (int i = 0; i < noms.Count; i++)
            {
                var p = noms[i];
                var ph = StageKit.StandingStill(p.Design, size, foot(i, size));
                n.Actors.Add(ph);
                phones.Add(ph);
                // under the phone: who made it, its name, its figure
                var c = StageKit.Panel(4);
                c.style.flexDirection = FlexDirection.Row;
                c.style.alignItems = Align.Center;
                c.style.paddingRight = 10;
                var por = Kit.Portrait(p.Owner < 0 ? "people/founder" : ArtKeys.Boss(p.Owner), face, Theme.OwnerColor(p.Owner, g.S.CompanyColor));
                c.Add(por);
                var t = new VisualElement { pickingMode = PickingMode.Ignore };
                t.style.marginLeft = 6;
                var nl = Kit.Strong(p.Name, Theme.FsSmall);
                nl.style.whiteSpace = WhiteSpace.NoWrap;
                t.Add(nl);
                var m = new Kit.StatPill(MetricPics[kind], Metric(kind, p), null, false, stage.Compact ? 20 : 28, Theme.Fs);
                m.pickingMode = PickingMode.Ignore;
                t.Add(m);
                c.Add(t);
                var pp = p;
                Kit.Tip(c, () => g.OwnerName(pp.Owner) + " " + pp.Name + ", " + Game.Money(pp.Price) + ": " + Metric(kind, pp) + " " + MetricWords(kind) + ".");
                n.Content.Add(c);
                faces.Add(por);
                chips.Add(c);
                PutChip(n, c, i);
            }

            // ---- the envelope, over the middle
            float ew = stage.Compact ? 150 : 270;
            var env = Kit.Pic("scenes/set_envelope", ew, ew * 2 / 3);
            StageKit.Put(env, stage.W / 2 - ew / 2, stage.H * 0.42f);
            env.style.opacity = 0;
            n.Content.Add(env);
            var ribbon = StageKit.Ribbon(mineWon ? "We won!" : "Winner!", stage.Compact ? 24 : 44, -5, mineWon ? Theme.Amber : Theme.Warn);
            var ribbonBox = SetPiece.Centered(ribbon, stage.Compact ? pic + 4 : pic + 16);
            ribbonBox.style.right = StyleKeyword.Auto; ribbonBox.style.left = stage.W / 2 + size * 0.34f;
            ribbon.style.opacity = 0;
            n.Content.Add(ribbonBox);

            bool lifted = false;
            Action crown = () =>
            {
                if (lifted) return;
                lifted = true;
                Tween.Cancel(env);
                env.style.opacity = 0;
                ribbon.style.opacity = 1;
                for (int i = 0; i < phones.Count; i++)
                {
                    // the winner and whoever stands on the highest plinth change places
                    int to = i == winAt ? 0 : i == 0 ? winAt : i;
                    var e = phones[i];
                    float s = size;
                    float fy = StageKit.Foot(noms[i].Design);
                    var at = foot(to, s) - new Vector2(s / 2, s * fy);
                    PutChip(n, chips[i], to);
                    if (i != winAt) { e.style.unityBackgroundImageTintColor = new Color(0.62f, 0.62f, 0.68f, 1); chips[i].style.opacity = 0.75f; }
                    if (relay || stage.Reduced) { e.style.left = at.x; e.style.top = at.y; continue; }
                    var from = foot(i, s) - new Vector2(s / 2, s * fy);
                    float arc = i == winAt ? s * 0.25f : 0;
                    Tween.To(0.55f, k => { var q = Vector2.Lerp(from, at, k); e.style.left = q.x; e.style.top = q.y - arc * Mathf.Sin(k * Mathf.PI); }, Tween.InOutCubic, i == winAt ? stage.Guard(() => Tween.Pulse(e, 0.1f, 0.4f)) : null, 0, e);
                }
                if (!mineWon) SwapFace(faces, noms, winAt);
                if (relay) return;
                Reward.Stamp(ribbon);
                if (mineWon) { Reward.Confetti(90, 2.2f); Sfx.Fanfare(); Kit.Haptic(HapticKind.Stamp); }
                else { Reward.Confetti(24); Sfx.Thump(); }
            };
            Action end = () =>
            {
                if (n.AwardEnded) return;
                for (int i = 0; i < phones.Count; i++) { phones[i].style.opacity = 1; phones[i].style.scale = new Scale(Vector3.one); }
                crown();
                n.AwardEnded = true;
                n.EndedAt = Tween.Now;
                stage.Done();
                // move on by itself after a pause, unless the player already tapped on
                int idx = n.Index;
                stage.Root.schedule.Execute(() => { if (stage.Alive && n.Index == idx && !Kit.TipOpen) NextAward(n); }).StartingIn(n.Short ? 1800 : 2600);
            };
            stage.OnSkip = end;

            if (relay) { n.AwardEnded = false; end(); return; }
            for (int i = 0; i < phones.Count; i++) { Tween.PopIn(phones[i], 0.35f, (n.Short ? 0.05f : 0.2f) * i); Tween.FadeIn(chips[i], 0.3f, 0.1f * i); }
            Tween.PopIn(titleBox, 0.3f);
            Sfx.Whoosh();
            if (n.Short) { stage.At(0.7f, crown); stage.At(1.4f, end); return; }
            stage.At(1.3f, () => { Tween.PopIn(env, 0.3f); Sfx.Place(); });
            stage.At(2.1f, () => Tween.Shake(env, 4, 0.35f));
            stage.At(2.6f, crown);
            stage.At(3.3f, end);
        }

        private static void SwapFace(List<VisualElement> faces, List<Product> noms, int winAt)
        {
            for (int i = 0; i < noms.Count; i++)
                if (i != winAt && noms[i].Owner >= 0) { var p = faces[i].Q<Picture>(); if (p != null) p.Key = ArtKeys.Boss(noms[i].Owner, true); }
        }

        /// <summary>A name plate under a plinth: middle, left or right part of the bottom edge.</summary>
        private static void PutChip(Night n, VisualElement chip, int slot)
        {
            float w = n.Stage.W;
            float x = (n.Scene.At(Plinths[slot].x, 0).x - n.Stage.ToRoot(Vector2.zero).x);
            float third = w / 3;
            x = Mathf.Clamp(x, slot == 0 ? third : slot == 1 ? third / 2 : third * 2, slot == 0 ? third * 2 : slot == 1 ? third : w - third / 2);
            chip.style.position = Position.Absolute;
            chip.style.bottom = 0;
            chip.style.left = x;
            chip.style.translate = new Translate(Length.Percent(-50), 0);
        }

        private static void Finale(Night n)
        {
            var stage = n.Stage;
            if (!stage.Relaying) stage.BeginPhase("expo.finale", int.MaxValue);
            stage.Done();
            stage.Relayout = () => { BuildBase(n); Finale(n); };
            stage.OnAdvance = stage.Close;
            n.Hint.style.display = DisplayStyle.None;
            bool compact = stage.Compact || stage.H < 560;
            bool relay = stage.Relaying;
            n.Actors.Add(StageKit.Shade(false, stage.Screen.y, 0.8f));

            var c = new VisualElement();
            c.style.position = Position.Absolute;
            c.style.left = c.style.right = c.style.top = c.style.bottom = 0;
            c.style.justifyContent = Justify.Center;
            c.style.alignItems = Align.Center;
            string text = n.FirstEver ? "Our first trophy!" : n.Wins == 0 ? "Next year is ours" : n.Wins == 1 ? "One trophy for us!" : n.Wins + " trophies for us!";
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.Add(Kit.Pic(n.Wins > 0 ? "people/pip_cheer" : "people/pip_think", compact ? 84 : 150));
            head.Add(SetPiece.Headline(text, Theme.FsHuge, n.Wins > 0 ? Theme.Amber : Theme.Text));
            head.Add(Kit.Why(n.Wins > 0
                ? "Each trophy: 5% more people know our name and 3% more loyal buyers on its shelf. It stands in the lab from now on."
                : n.G.S.ExpoStand < 0 ? "Only phones on a stand can win. Take a stand when the invitation comes in week 36." : "A phone with a score of 8 or more wins most prizes."));
            c.Add(head);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginTop = compact ? 6 : 24;
            float size = compact ? 84 : 150;
            VisualElement mineFirst = null;
            for (int i = 0; i < n.Awards.Count; i++)
            {
                var a = n.Awards[i];
                bool mine = a.Winner.Owner < 0;
                var t = StageKit.Panel(compact ? 8 : 16);
                t.style.alignItems = Align.Center;
                t.style.marginLeft = t.style.marginRight = compact ? 5 : 10;
                Kit.Border(t, mine ? Theme.Amber : new Color(1, 1, 1, 0.12f), mine ? 3 : 1);
                var tp = Kit.Pic(Trophies[AwardIndex(a.Award)], size);
                if (mine && mineFirst == null) mineFirst = tp;
                t.Add(tp);
                var who = new VisualElement();
                who.style.flexDirection = FlexDirection.Row;
                who.style.alignItems = Align.Center;
                who.style.marginTop = 4;
                who.Add(Kit.Portrait(mine ? "people/founder" : ArtKeys.Boss(a.Winner.Owner), compact ? 36 : 56, Theme.OwnerColor(a.Winner.Owner, n.G.S.CompanyColor)));
                var nl = Kit.Strong(a.Winner.Name, Theme.FsSmall);
                nl.style.whiteSpace = WhiteSpace.NoWrap;
                nl.style.marginLeft = 6;
                who.Add(nl);
                t.Add(who);
                Kit.Tip(t, () => a.Award + ": " + n.G.OwnerName(a.Winner.Owner) + " " + a.Winner.Name + "." + (mine || string.IsNullOrEmpty(a.Why) ? "" : "\n" + a.Why));
                row.Add(t);
                if (!relay) Tween.PopIn(t, 0.3f, 0.15f + 0.12f * i);
            }
            c.Add(row);
            var b = Kit.Button("Take a bow", () => stage.Close(), Kit.BtnKind.Primary);
            if (n.Wins == 0) b.text = "Back to work";
            b.name = "expo-done";
            b.style.marginTop = compact ? 10 : 28;
            b.style.minWidth = 180;
            c.Add(b);
            n.Content.pickingMode = PickingMode.Position;
            n.Content.Add(c);
            n.AwardEnded = false;
            if (relay) return;
            Tween.FadeIn(c, 0.35f);
            if (n.FirstEver && mineFirst != null)
            {
                // the first one ever: it grows, the paper falls, and it falls again
                var t = mineFirst;
                stage.At(0.7f, () => { Tween.Pulse(t, 0.6f, 0.9f); Sfx.Fanfare(); Reward.Confetti(110, 2.6f); Kit.Haptic(HapticKind.Stamp); });
                stage.At(2.2f, () => Reward.Confetti(60, 2f));
            }
            else if (n.Wins > 0) stage.At(0.5f, () => Reward.Confetti(60, 1.8f));
        }
    }
}
