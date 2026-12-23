using System;
using System.Collections;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// The scripted run's parts for 0.3.0, each with its own -only word, so that they run beside the old ones: "eras" (a company
    /// of 2007 and one of 2016 on every screen, drawers, team, door, person card, chapter pages, all five endings, test photos)
    /// and "gallery" (the 33 sample phones of Device/DeviceGallery.cs, to look at one by one).
    /// Other owners' screens are found by element name only.
    /// </summary>
    public sealed partial class SmokeRunner
    {
        private const string Art3 =
            "icons/energy icons/job_big icons/job_course icons/job_ideas icons/job_phone icons/job_rest icons/line_camera icons/line_extras icons/line_memory icons/line_software icons/line_storage icons/pin icons/sign "
            + "icons/skill_circuit icons/skill_code icons/skill_craft icons/step_lean icons/step_refine icons/step_strong icons/tal_battery icons/tal_breath icons/tal_code icons/tal_cool icons/tal_finish icons/tal_frugal "
            + "icons/tal_kobbel icons/tal_owl icons/tal_packer icons/tal_perfect icons/tal_pixel icons/tal_show icons/tal_spark icons/tal_steady icons/tal_teacher parts/board_hinge parts/input_fold parts/input_touch "
            + "parts/phone_corvane parts/phone_zhurav people/boss_corvane people/boss_corvane_angry people/boss_zhurav people/boss_zhurav_angry people/emblem_corvane people/emblem_zhurav "
            + "scenes/book_photos scenes/desk_circuit scenes/desk_code scenes/desk_craft scenes/desk_empty scenes/ev_dropped scenes/hire_door scenes/scene_testphoto";

        /// <summary>The pictures of 0.3.0: a list, and everything Core names (lines, extras, people, cards, chapters).</summary>
        private void CheckArt3()
        {
            var keys = new HashSet<string>(Art3.Split(' '));
            for (int i = 0; i < Lines.Count; i++) for (int g = 1; g <= Lines.Line((LineId)i).Gens; g++) keys.Add(Lines.Gen((LineId)i, g).Picture);
            foreach (var x in Lines.Extras) keys.Add(x.Picture);
            foreach (var c in Defs.Cast) keys.Add(c.Face);
            foreach (var c in Defs.Chapters) keys.Add(c.Picture);
            foreach (var t in Defs.Talents) keys.Add(t.Icon);
            var gone = new List<string>();
            foreach (var k in keys) if (Art.Tex(k) == null) gone.Add(k);
            Check(gone.Count == 0, "art of 0.3: " + (keys.Count - gone.Count) + " of " + keys.Count + " pictures are in the build" + (gone.Count > 0 ? ", missing " + string.Join(", ", gone.ToArray()) : ""));
        }

        private static VisualElement Named(Shell shell, string names)
        {
            foreach (var n in names.Split('|')) { var e = (shell.TopModal ?? shell.Root).Q(n); if (e != null && e.panel != null && e.worldBound.width > 1) return e; }
            return null;
        }

        /// <summary>Presses a control by name and shoots what comes; a control that is not there fails the run.</summary>
        private IEnumerator Tour(Shell shell, string names, string shot, float wait = 0.7f)
        {
            bool ok = Press(Named(shell, names));
            Check(ok, shot + ": \"" + names + "\" is there");
            if (!ok) yield break;
            yield return Wait(wait);
            yield return Shot(shot);
        }

        private IEnumerator ErasPart(Shell shell)
        {
            CheckArt3();
            foreach (int year in new[] { 2007, 2016 })
            {
                CloseAll(shell);
                Session.NewGame(new NewGameOptions { Seed = 5, StartYear = year, Tutorial = false, CompanyName = "Fern & Wire", RunId = "smoke-" + year });
                Session.G.S.Seen.Add("first.sale");
                Tutorial.Intro.MarkAll();
                shell.Show(ScreenId.Home);
                shell.RefreshAll();
                yield return Wait(0.5f);
                string tag = "y" + year;
                yield return AllScreens(shell, tag, null);
                CloseAll(shell);

                shell.Show(ScreenId.Research);
                yield return Wait(0.8f);
                CloseAll(shell);   // the shrink question of a later start
                yield return Wait(0.4f);
                yield return Shot(tag + "_research_tiles");
                foreach (var line in new[] { "Battery", "Screen", "Camera", "Extras" })
                {
                    yield return Tour(shell, "spec-" + line, tag + "_drawer_" + line.ToLowerInvariant());
                    CloseAll(shell);
                }
                yield return Tour(shell, "spec-Chip", tag + "_drawer_chip");
                var big = Named(shell, "big-start");
                if (big != null && big.enabledInHierarchy) yield return Tour(shell, "big-start", tag + "_leads");   // nobody can start one when none is open this year
                CloseAll(shell);
                yield return Tour(shell, "research-map", tag + "_map");
                CloseAll(shell);

                shell.Show(ScreenId.Company);
                yield return Wait(0.5f);
                foreach (var tab in new[] { "team", "door", "building" }) yield return Tour(shell, "company-tab-" + tab, tag + "_company_" + tab);
                CloseAll(shell);
                shell.Show(ScreenId.Home);
                yield return Wait(0.5f);
                yield return Tour(shell, "desk-1", tag + "_person");
                yield return Tour(shell, "person-more", tag + "_person_more");
                CloseAll(shell);
                Session.G.S.People.All[1].Skill[0] = 8;
                foreach (var who in Session.G.TalentsWaiting())
                {
                    if (Flows.OpenTalent == null) break;
                    Flows.OpenTalent(shell, who.Id);
                    yield return Wait(0.6f);
                    yield return Shot(tag + "_talent");
                    break;
                }
                CloseAll(shell);

                shell.Show(ScreenId.Bench);
                yield return Wait(0.6f);
                foreach (var tab in new[] { "specs", "body", "check", "models", "parts" }) yield return Tour(shell, "bench-tab-" + tab, tag + "_bench_" + tab);
                CloseAll(shell);

                int chapter = Session.G.Chapter;
                yield return Piece(shell, "chapter" + chapter, tag + "_chapter", () => ChapterOpen.Play(shell, chapter), 1.4f, false, 0, 3f);
            }
            for (int c = 2; c <= 5; c++) { int n = c; yield return Piece(shell, "chapterpage" + n, "chapter_" + n, () => ChapterOpen.Play(shell, n), 1.2f, true); }

            // a company that lived through all of it, played by the rules alone, for the endings and the photos
            Session.NewGame(new NewGameOptions { Seed = 9, StartYear = 2016, Tutorial = false, CompanyName = "Copper Kite", RunId = "smoke-late" });
            var g = Session.G;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (g.Year < 2026 && !g.S.Bankrupt)
            {
                TouchDriver.AutoWeek(g);
                g.Tick();
                if (clock.ElapsedMilliseconds > 40) { yield return null; clock.Restart(); }
            }
            Check(!g.S.Bankrupt, "a company of 2016 reaches 2026 by the rules alone");
            CloseAll(shell);
            Session.Changed();
            shell.RefreshAll();
            yield return AllScreens(shell, "y2026", null);
            Product camera = null;
            foreach (var p in g.S.Products) if (p.Owner < 0 && TestPhoto.Has(p)) camera = p;
            Check(camera != null, "a phone of these years has a camera");
            if (camera != null) yield return Piece(shell, "poweron3", "y2026_poweron", () => PowerOn.Play(shell, camera.Id), 0.9f, true);
            foreach (int c in new[] { 4, 5 }) { int n = c; yield return Piece(shell, "ending_ch" + n, "ending_chapter" + n, () => Ending.Play(shell, null, n), 1.0f, true); }
            if (g.S.Years.Count > 0) yield return Piece(shell, "yearend3", "y2026_yearend_p1", () => YearEnd.Open(shell, g.S.Years.Count - 1), 2.0f, false, 3);
            yield return PhotoSheet(shell);
        }

        /// <summary>The same photo by all ten cameras, side by side.</summary>
        private IEnumerator PhotoSheet(Shell shell)
        {
            CloseAll(shell);
            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexWrap = Wrap.Wrap;
            var g = Session.G;
            var team = new List<int>();
            foreach (var p in g.Team()) if (team.Count < 3) team.Add(p.Id);
            for (int cam = 1; cam <= 10; cam++)
            {
                var d = new Design { CameraTier = cam, Signed = team };
                d.Parts.Add(new Placement { Kind = (int)PartKind.Camera });
                var photo = TestPhoto.Of(g, new Product { Design = d }, Layout.Compact ? 140 : 220);
                photo.style.marginRight = photo.style.marginBottom = 8;
                body.Add(photo);
            }
            shell.OpenSheet("Test photos", body, 900, true);
            yield return Wait(0.6f);
            yield return Shot("photos_all_cameras");
            CloseAll(shell);
        }

        private IEnumerator GalleryPart(Shell shell)
        {
            var prev = GameApp.I.Preview;
            if (prev == null) { Check(false, "gallery: there is a 3D phone"); yield break; }
            CloseAll(shell);
            var view = DevicePreview.View(prev.Target);
            float side = Mathf.Min(Layout.Safe.width, Layout.Safe.height);
            view.name = "gallery";
            view.style.position = Position.Absolute;
            view.style.left = Layout.Safe.center.x - side / 2; view.style.top = Layout.Safe.yMin;
            view.style.width = view.style.height = side;
            view.style.backgroundColor = World.Bench.Bottom;
            shell.Root.Add(view);
            for (int i = 0; i < DeviceGallery.All.Length; i++)
            {
                prev.ShowSample(i);
                yield return Wait(0.45f);
                view.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(prev.Target));   // it may have grown
                yield return Shot("phone_" + DeviceGallery.All[i].Name);
            }
            view.RemoveFromHierarchy();
            Check(true, "gallery: " + DeviceGallery.All.Length + " phones");
        }
    }
}
