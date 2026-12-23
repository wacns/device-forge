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
    /// The last page of a chapter (docs/VISUAL.md §3.10, docs/DEPTH.md §5.3): the chapter's phones walk in on the shelf, two
    /// pictures say what these years were about, three medals stamp in, the grade lands, and the toughest rival says his line.
    /// It is a chapter's end, not a stop: the amber button goes on. After 2026 two equal ways: keep playing, or a new company.
    /// The best phone goes on the shelf of all companies either way. Backing out keeps the company.
    /// </summary>
    public static class Ending
    {
        [AppInit(90)]
        private static void Register(Shell shell)
        {
            Flows.Handlers[EventKind.EraEnd] = (sh, e) =>
            {
                if (!Play(sh)) sh.Toast(Defs.Chapters[Mathf.Clamp(e.Id, 1, Defs.Chapters.Length) - 1].Over, Theme.Amber, "icons/star", () => Open(sh));
            };
            // the app was closed on this page (or the book was closed and no new company was opened): it comes back
            Flows.GameEntered += sh =>
            {
                var g = Session.G;
                if (g != null && !Session.InPractice && (g.S.EraEnd == EraEndState.Due || g.S.EraEnd == EraEndState.Closed)) Play(sh);
            };
        }

        /// <summary>A last page can be looked at: always once a chapter of this company is over.</summary>
        public static bool Available(Game g) { return g != null && !g.S.Bankrupt && (Waits(g) || LastJudged(g) > 0); }

        /// <summary>Opens the page of the last finished chapter again from a button (it asks nothing of a company that already plays on).</summary>
        public static void Open(Shell shell) { Play(shell); }

        private static bool Waits(Game g) { return g.S.EraEnd == EraEndState.Due || g.S.EraEnd == EraEndState.Closed; }

        private static int LastJudged(Game g)
        {
            for (int c = Game.ChapterEnds.Length; c > 0; c--) if (g.ResultOf(c) != null) return c;
            return 0;
        }

        /// <summary>Plays the page of a chapter (0: the one that waits for its answer, else the last finished one). great: which picture (null: by the grade; the smoke run shows both).</summary>
        public static bool Play(Shell shell, bool? great = null, int chapter = 0)
        {
            var g = Session.G;
            if (g == null || g.S.Bankrupt) return false;
            if (chapter <= 0 && !Waits(g)) chapter = LastJudged(g);
            int year = chapter > 0 ? Game.ChapterEnds[Mathf.Min(chapter, Game.ChapterEnds.Length) - 1] : 0;
            return SetPiece.Run(shell, st => { if (Session.G == g) Build(st, g, g.Summary(year), great); else st.Close(); });
        }

        // ---------------------------------------------------------------- what the years were about

        private static Product Find(EraSummary e, bool last, Func<Design, bool> f)
        {
            Product found = null;
            foreach (var p in e.Phones) if (f(p.Design)) { found = p; if (!last) break; }
            return found;
        }

        /// <summary>Two phones that tell the chapter: first and best; first colour and last; last keypad and first glass.</summary>
        private static void Pair(EraSummary e, out Product from, out Product to, out string words)
        {
            from = e.First; to = e.Best;
            words = from == null ? "" : "Our first phone of these years, the " + from.Name + ": " + from.Review.R.ToString("0.0") + ".\nOur best, the " + to.Name + ": " + to.Review.R.ToString("0.0") + ".";
            if (e.Chapter == 2)
            {
                var a = Find(e, false, d => d.DisplayTier >= 3); var b = e.Phones.Count > 0 ? e.Phones[e.Phones.Count - 1] : null;
                if (a != null && b != null && a != b) { from = a; to = b; words = "Our first colour phone of these years, the " + a.Name + ", and the last one, the " + b.Name + "."; }
            }
            else if (e.Chapter == 3)
            {
                var a = Find(e, true, d => d.Input < (int)InputKind.Touch); var b = Find(e, false, d => d.Input >= (int)InputKind.Touch);
                if (a != null && b != null) { from = a; to = b; words = "Our last phone with keys, the " + a.Name + ", and our first without, the " + b.Name + "."; }
            }
        }

        /// <summary>Up to four test photos of the chapter, from the first camera to the last.</summary>
        private static List<Product> Photos(EraSummary e)
        {
            var all = e.Phones.FindAll(TestPhoto.Has);
            var list = new List<Product>();
            int gen = 0;
            foreach (var p in all) if (p.Design.CameraTier > gen) { gen = p.Design.CameraTier; list.Add(p); }
            while (list.Count > 4) list.RemoveAt(list.Count / 2);
            return list;
        }

        /// <summary>Every year's team photo, garage to campus, in a sheet.</summary>
        private static void Album(Shell shell, Game g)
        {
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexWrap = Wrap.Wrap;
            body.style.justifyContent = Justify.Center;
            float w = Layout.Compact ? Mathf.Clamp((Layout.Safe.width - 90) / 3, 150, 250) : 300;
            foreach (var y in g.S.Years)
            {
                var c = new VisualElement { pickingMode = PickingMode.Ignore };
                c.style.marginLeft = c.style.marginRight = 6; c.style.marginBottom = 10;
                c.style.alignItems = Align.Center;
                c.Add(TeamPhoto.Of(g, y.Team, y.Facility, w));
                c.Add(Kit.Display(y.Year.ToString(), Theme.Fs, Theme.Text, true));
                body.Add(c);
            }
            using (Theme.Use(World.Stage)) shell.OpenSheet("The team, year by year", body, 1000, true);
        }

        private static readonly Dictionary<string, string> MarkPics = new Dictionary<string, string> { { "loved", "icons/stat_appeal" }, { "profit", "icons/stat_profit" }, { "outsold", "icons/goal" } };
        private static readonly Dictionary<string, string> MarkWords = new Dictionary<string, string> { { "loved", "Loved" }, { "profit", "Profit" }, { "outsold", "Outsold" } };

        private static Color GradeColor(string grade)
        {
            return grade.StartsWith("A", StringComparison.Ordinal) ? Theme.Amber : grade == "B" ? Theme.Lime : grade == "C" ? Theme.Blue : Theme.Violet;
        }

        private static void Build(SetPieceStage st, Game g, EraSummary e, bool? force)
        {
            bool relay = st.Relaying;
            st.BeginPhase("ending", int.MaxValue);
            st.Relayout = () => Build(st, g, e, force);
            bool great = force ?? e.Points >= 58;
            bool compact = st.Compact || st.H < 560;
            var safe = st.Safe;
            bool last = e.Chapter >= Game.ChapterEnds.Length, waits = Waits(g);
            string scene = great ? "scenes/end_great" : "scenes/end_quiet";
            var art = new SceneArt(st, scene, 1280, 576, 0.5f, great ? 0.2f : 1f);
            st.Back.Add(art);
            st.Back.Add(StageKit.Shade(false, st.Screen.y * 0.7f, 0.92f));
            st.Back.Add(StageKit.Shade(true, st.Screen.y * 0.2f, 0.55f));
            var actors = SetPiece.Fill();
            st.Back.Add(actors);

            // ---- the words on top: whose years, and a line about them
            var origin = st.ToRoot(Vector2.zero);
            var top = new VisualElement();
            top.style.position = Position.Absolute;
            top.style.left = 0; top.style.top = 0; top.style.right = st.SkipReserve;
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.Add(Kit.Dot(Theme.Company(g.S.CompanyColor), compact ? 16 : 28));
            var head = Kit.Display(e.Headline, compact ? Theme.FsTitle : Theme.FsHuge, Theme.Text, true);
            head.style.marginLeft = 8;
            head.style.flexShrink = 1;
            top.Add(head);
            safe.Add(top);

            // ---- the shelf with the phones, oldest first
            float shelfY, x0, x1;
            if (great) { shelfY = art.At(0, 0.271f).y; x0 = Mathf.Max(art.At(0.15f, 0).x, origin.x); x1 = Mathf.Min(art.At(0.85f, 0).x, origin.x + st.W); }
            else
            {
                shelfY = st.Screen.y * (compact ? 0.4f : 0.34f);
                x0 = origin.x; x1 = origin.x + st.W * (compact ? 0.62f : 0.66f);
                var plank = SetPiece.Abs(x0, shelfY - 2, x1 - x0, compact ? 10 : 18);
                Kit.PaintGradient(plank, Theme.Hex(0xF2B45A), Theme.Hex(0xA9661F));
                Kit.Radius(plank, 5);
                actors.Add(plank);
            }
            float headH = compact ? 30 : 64;
            var walkers = new List<VisualElement>();
            var spots = new List<Vector2>();
            int max = Mathf.Max(3, (int)((x1 - x0) / (compact ? 62 : 110)));
            var show = new List<Product>(e.Phones);
            // a full shelf keeps the first, the best and the latest ones
            while (show.Count > max) { int at = show.FindIndex(p => p != e.First && p != e.Best); if (at < 0) break; show.RemoveAt(at); }
            float phone = Mathf.Clamp(Mathf.Min((shelfY - origin.y - headH) * 1.12f, (x1 - x0) / Mathf.Max(3, show.Count) * 1.5f), compact ? 64 : 110, compact ? 130 : 260);
            for (int i = 0; i < show.Count; i++)
            {
                var p = show[i];
                float x = Mathf.Lerp(x0, x1, (i + 0.5f) / show.Count);
                var ph = StageKit.StandingStill(p.Design, phone, new Vector2(x, shelfY + 1));
                actors.Add(ph);
                walkers.Add(ph);
                spots.Add(new Vector2(ph.style.left.value.value, ph.style.top.value.value));
            }

            // ---- the panel: first and best, three medals, the rival, the grade
            var panel = StageKit.Panel(compact ? 8 : 20);
            panel.style.position = Position.Absolute;
            panel.style.left = 0; panel.style.right = 0; panel.style.bottom = Theme.T.CtlH + (compact ? 12 : 28);
            panel.style.flexDirection = FlexDirection.Row;
            panel.style.alignItems = Align.Center;
            panel.style.justifyContent = Justify.SpaceAround;
            safe.Add(panel);
            bool narrow = st.W < 720;
            float mini = narrow ? 54 : compact ? 74 : 130, medal = narrow ? 44 : compact ? 58 : 96;
            var parts = new List<VisualElement>();

            var pair = new VisualElement { pickingMode = PickingMode.Position };
            pair.style.flexDirection = FlexDirection.Row;
            pair.style.alignItems = Align.Center;
            Action<Product> one = p =>
            {
                var c = new VisualElement { pickingMode = PickingMode.Ignore };
                c.style.alignItems = Align.Center;
                c.Add(StageKit.Still(p.Design, mini));
                var s = new Kit.StatPill("icons/star", p.Review.R.ToString("0.0"), null, false, compact ? 20 : 28, Theme.Fs);
                s.pickingMode = PickingMode.Ignore;
                s.SetColor(Theme.RatingColor(p.Review.R));
                c.Add(s);
                pair.Add(c);
            };
            Product one1, one2; string about;
            Pair(e, out one1, out one2, out about);
            var photos = e.Chapter == 4 ? Photos(e) : new List<Product>();
            var firstYear = last && g.S.Years.Count > 1 ? g.S.Years[0] : null;
            if (photos.Count > 1)
            {
                // the camera years: what our cameras saw
                pair.name = "ending-photos";
                foreach (var p in photos) { var ph = TestPhoto.Of(g, p, narrow ? 62 : compact ? 78 : 150); ph.style.marginRight = 4; pair.Add(ph); }
                Kit.Tip(pair, () => { string s = "The same photo, taken by"; foreach (var p in photos) s += "\n" + p.Name + ": " + Lines.Number(LineId.Camera, p.Design.CameraTier, p.Design.Strong[(int)LineId.Camera]); return s; });
            }
            else if (firstYear != null)
            {
                // the whole story: the first team photo and the last one
                float pw = narrow ? 96 : compact ? 128 : 230;
                pair.Add(TeamPhoto.Of(g, firstYear.Team, firstYear.Facility, pw));
                pair.Add(new Icon(IconKind.Arrow, compact ? 22 : 36, Theme.Amber));
                var now = g.S.Years[g.S.Years.Count - 1];
                pair.Add(TeamPhoto.Of(g, now.Team, now.Facility, pw));
            }
            else if (one1 != null)
            {
                one(one1);
                if (one2 != one1) { pair.Add(new Icon(IconKind.Arrow, compact ? 22 : 36, Theme.Amber)); one(one2); }
                Kit.Tip(pair, () => about);
            }
            else pair.Add(Kit.Pic("parts/phone_unfinished", mini));
            panel.Add(pair); parts.Add(pair);

            var medals = new List<VisualElement>();
            foreach (var m in e.Marks)
            {
                var c = new VisualElement { pickingMode = PickingMode.Position };
                c.style.alignItems = Align.Center;
                c.style.width = medal + (compact ? 14 : 24);
                string pic; if (!MarkPics.TryGetValue(m.Key, out pic)) pic = "icons/goal";
                string word; if (!MarkWords.TryGetValue(m.Key, out word)) word = m.Title;
                var tile = Kit.PicTile(pic, medal, m.Done ? Theme.Hex(0xE8A21E) : Theme.Hex(0x3A3763));
                Kit.Radius(tile, medal / 2);
                if (!m.Done) tile.Q<Picture>().style.opacity = 0.35f;
                c.Add(tile);
                c.Add(Kit.Strong(word, Theme.FsSmall, m.Done ? Theme.Text : Theme.TextDim));
                if (m.Done)
                {
                    var ok = Kit.Pic("icons/state_ok", medal * 0.42f);
                    ok.style.position = Position.Absolute;
                    ok.style.right = 0; ok.style.top = medal * 0.6f;
                    c.Add(ok);
                }
                var mk = m;
                Kit.Tip(c, () => mk.Title + ": " + mk.Detail + ".");
                panel.Add(c);
                parts.Add(c);
                medals.Add(c);
            }

            if (e.Toughest != null)
            {
                bool beat = e.Marks.Exists(m => m.Key == "outsold" && m.Done);
                var r = new VisualElement { pickingMode = PickingMode.Position };
                r.style.flexDirection = FlexDirection.Row;
                r.style.alignItems = Align.Center;
                r.Add(Kit.Portrait(ArtKeys.Boss(e.Toughest.Rival, !beat && great), narrow ? 54 : compact ? 72 : 120, Theme.OwnerColor(e.Toughest.Rival, 0)));
                var say = new VisualElement { pickingMode = PickingMode.Ignore };
                say.style.backgroundColor = Theme.Text;
                Kit.Radius(say, 12); Kit.Pad(say, 7);
                say.style.marginLeft = 6;
                say.style.maxWidth = narrow ? 84 : compact ? 104 : 180;
                say.Add(Kit.Strong(beat ? "You got me." : e.Points >= 40 ? "Not bad, garage." : "Better luck next time.", Theme.FsSmall, Theme.OnAmber));
                r.Add(say);
                var foe = e.Toughest;
                Kit.Tip(r, () => foe.Name + ", our toughest rival: " + Game.Units(foe.Units) + " phones where we were selling, " + (foe.Share * 100).ToString("0") + "% of that shelf.");
                panel.Add(r);
                parts.Add(r);
            }

            var gradeBox = new VisualElement { name = "ending-grade" };
            float gs = narrow ? 70 : compact ? 88 : 150;
            gradeBox.style.width = gradeBox.style.height = gs;
            gradeBox.style.flexShrink = 0;
            gradeBox.style.alignItems = Align.Center; gradeBox.style.justifyContent = Justify.Center;
            Kit.Radius(gradeBox, gs / 2);
            var gc = GradeColor(e.Grade);
            Kit.PaintGradient(gradeBox, Color.Lerp(gc, Color.white, 0.15f), Color.Lerp(gc, Color.black, 0.25f));
            Kit.Border(gradeBox, Theme.Text, 4);
            var gl = Kit.Display(e.Grade, Theme.FsHuge, Theme.OnAmber, true);
            gl.style.fontSize = gs * 0.5f;
            gl.pickingMode = PickingMode.Ignore;
            gradeBox.Add(gl);
            Kit.Tip(gradeBox, () => "Grade " + e.Grade + ": " + e.Points + " of 100 points, for the best phone, the average score, a good last year, a beaten rival, the company's worth and trophies.");
            panel.Add(gradeBox);

            // ---- the way on, and everything else behind the smaller ones
            var row = new VisualElement();
            row.style.position = Position.Absolute;
            row.style.left = 0; row.style.right = 0; row.style.bottom = 0;
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            float bw = narrow ? 172 : compact ? 210 : 300;
            bool next = waits && !last;
            var keep = Kit.ActionButton(next ? "Next chapter" : "Keep playing", "parts/display_t4", () => { Keep(g); st.Done(); st.Close(); }, Kit.BtnKind.Primary);
            keep.name = next ? "ending-next" : "ending-keep";
            keep.style.width = bw;
            var fresh = Kit.ActionButton(next ? "Close the book" : "New company", next ? null : "icons/nav_home", () => Leave(st, g), next ? Kit.BtnKind.Normal : Kit.BtnKind.Primary);
            fresh.name = next ? "ending-close" : "ending-new";
            fresh.style.width = narrow ? 150 : bw; fresh.style.marginLeft = 12;
            var more = Kit.ActionButton("Our story", "icons/stat_sales", () => Story(st.Shell, g, e));
            more.name = "ending-story";
            more.style.marginLeft = 12;
            row.Add(keep); row.Add(fresh); row.Add(more);
            if (last && g.S.Years.Count > 1)
            {
                var album = Kit.PicButton("icons/nav_company", null, () => Album(st.Shell, g), tip: "Team photos");
                album.name = "ending-album";
                album.style.marginLeft = 12;
                row.Add(album);
            }
            safe.Add(row);
            var hint = st.SkipControl();

            if (!relay)
            {
                bool closed = false;
                st.OnClosed = () =>
                {
                    if (closed) return;
                    closed = true;
                    // backing out, or changing one's mind after "New company": the company goes on
                    if (Session.G == g) Keep(g);
                    Art.Release("scenes/end_");
                };
                // another company was opened from the form: this page belongs to the old one
                st.Root.schedule.Execute(() => { if (Session.G != g) st.Close(); }).Every(150).Until(() => !st.Alive);
                ShelfStore.Put(g);
            }

            // ---- beats
            panel.style.opacity = row.style.opacity = 0;
            row.style.display = DisplayStyle.None;
            foreach (var w in walkers) w.style.opacity = 0;
            Action ready = () =>
            {
                row.style.display = DisplayStyle.Flex;
                hint.style.display = DisplayStyle.None;
                st.Done();
            };
            Action end = () =>
            {
                for (int i = 0; i < walkers.Count; i++) { Tween.Cancel(walkers[i]); walkers[i].style.opacity = 1; walkers[i].style.left = spots[i].x; walkers[i].style.top = spots[i].y; }
                Tween.Cancel(panel); Tween.Cancel(row); Tween.Cancel(gradeBox);
                panel.style.opacity = row.style.opacity = gradeBox.style.opacity = 1;
                gradeBox.style.scale = new Scale(Vector3.one);
                foreach (var p in parts) { Tween.Cancel(p); p.style.opacity = 1; p.style.scale = new Scale(Vector3.one); }
                ready();
            };
            st.OnSkip = end;
            if (relay) { end(); return; }
            if (st.Reduced) { end(); SetPiece.Fade(st.Root, 0, 1, 1f); Sfx.Fanfare(); return; }

            Tween.FadeIn(st.Root, 0.6f);
            Tween.PopIn(top, 0.4f, 0.5f);
            Sfx.Chime();
            float t0 = 1.0f, stepT = Mathf.Min(0.35f, 2.4f / Mathf.Max(1, walkers.Count));
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                var to = spots[i];
                float from = x0 - origin.x - phone;
                int at = i;
                st.At(t0 + stepT * i, () =>
                {
                    Sfx.Tick(0.9f + 0.05f * at);
                    Tween.To(0.7f, k =>
                    {
                        w.style.opacity = Mathf.Clamp01(k * 4);
                        w.style.left = Mathf.Lerp(from, to.x, k);
                        w.style.top = to.y - 9 * Mathf.Abs(Mathf.Sin(k * Mathf.PI * 4));   // little hops: they walk
                    }, Tween.OutCubic, null, 0, w);
                });
            }
            float t = t0 + stepT * walkers.Count + 0.5f;
            foreach (var p in parts) p.style.opacity = 0;
            gradeBox.style.opacity = 0;
            st.At(t, () => { Tween.FadeIn(panel, 0.25f); Tween.PopIn(pair, 0.35f); Sfx.Whoosh(); });
            t += 0.6f;
            foreach (var m in medals) { var mm = m; st.At(t, () => Reward.Stamp(mm)); t += 0.4f; }
            if (parts.Count > 1 + medals.Count) { var r = parts[parts.Count - 1]; st.At(t, () => Tween.PopIn(r, 0.35f)); t += 0.5f; }
            st.At(t, () =>
            {
                Reward.Stamp(gradeBox);
                if (great) { Reward.Confetti(110, 2.8f); Sfx.Fanfare(); } else Reward.Confetti(30, 1.6f);
            });
            st.At(t + 0.7f, () => { ready(); Tween.PopIn(row, 0.3f); });
        }

        private static void Keep(Game g)
        {
            if (g.S.EraEnd == EraEndState.Due || g.S.EraEnd == EraEndState.Closed) g.AnswerEraEnd(true);
            ShelfStore.Put(g);
            Session.Save("auto_latest");
            Session.Changed();
        }

        /// <summary>Closes the book and opens the new company form over this page; closing the form leaves both ways open.</summary>
        private static void Leave(SetPieceStage st, Game g)
        {
            if (g.S.EraEnd == EraEndState.Due) g.AnswerEraEnd(false);
            ShelfStore.Put(g);
            Session.Save("auto_latest");
            // over this page: closing the form leaves both ways open; a new company closes the page and everything under it
            Flows.OpenNewGame(st.Shell, false);
        }

        /// <summary>All the numbers of the years, as pictures with a figure.</summary>
        private static void Story(Shell shell, Game g, EraSummary e)
        {
            var body = new VisualElement();
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.Center;
            body.Add(grid);
            Action<string, string, string, string> add = (pic, value, word, tip) =>
            {
                var c = new Kit.PicCard(pic, value, word, null, false, Layout.Compact ? 56 : 84);
                c.style.width = Layout.Compact ? Mathf.Clamp(Mathf.Floor((Layout.Safe.width - 2 * Theme.T.Pad - 12) / 6) - 10, 104, 140) : 170;   // six in a row: no lonely last card
                c.style.marginLeft = c.style.marginRight = 5; c.style.marginBottom = 10;
                Kit.Tip(c, () => tip);
                grid.Add(c);
            };
            add("icons/nav_products", e.Launches.ToString(), e.Launches == 1 ? "phone" : "phones", "Phones launched from " + e.FromYear + " to " + e.EndYear + ".");
            add("icons/stat_sales", Game.Units(e.Units), "sold", Game.Units(e.Units) + " phones sold" + (e.BestSeller != null ? ". Best seller: the " + e.BestSeller.Name : "") + ".");
            add("icons/cash", Game.Money(e.Revenue), "came in", "All the money that came in.");
            add("icons/stat_profit", Game.Money(e.Profit), "left over", "Profit of all years together.");
            add("icons/nav_money", Game.Money(e.Cash), "in the bank", "Cash at the end. The whole company is worth " + Game.Money(e.NetWorth) + ".");
            if (e.Launches > 0) add("icons/star", e.AverageRating.ToString("0.0"), "on average", "The average review score of our phones" + (e.Worst != null ? ", from " + e.Worst.Review.R.ToString("0.0") + " (" + e.Worst.Name + ") to " + e.Best.Review.R.ToString("0.0") + " (" + e.Best.Name + ")" : "") + ".");
            if (e.BestReview != null) add(ArtKeys.Persona(e.BestReview.Persona, 9), e.BestReview.Score.ToString("0.0"), "kindest", Defs.Personas[e.BestReview.Persona].Name + " on the " + e.BestReview.Product.Name + ".");
            if (e.WorstReview != null) add(ArtKeys.Persona(e.WorstReview.Persona, 1), e.WorstReview.Score.ToString("0.0"), "harshest", Defs.Personas[e.WorstReview.Persona].Name + " on the " + e.WorstReview.Product.Name + ".");
            foreach (var a in e.Awards)
            {
                var w = g.ProductById(a.WinnerId);
                add(ExpoNight.TrophyFor(a.Award), a.Year.ToString(), a.Award, a.Award + " " + a.Year + (w != null ? ": the " + w.Name : "") + ".");
            }
            foreach (var r in e.Rivals)
                add(ArtKeys.Boss(r.Rival), Game.Units(r.Units), r.Name, r.Name + " sold " + Game.Units(r.Units) + " phones where we were selling, " + (r.Share * 100).ToString("0") + "% of that shelf.");
            using (Theme.Use(World.Stage)) shell.OpenSheet("Our story", body, 860, true);
        }
    }
}
