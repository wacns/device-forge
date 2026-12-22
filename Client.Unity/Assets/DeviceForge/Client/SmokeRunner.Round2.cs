using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// The scripted run's shots and checks for the second round of features: save fallback, resume, boot chime, successor
    /// line, "Try it on the bench", clone card and undo. It plays with the finished game (week 60) and ends on new games and loads, so it
    /// runs last.
    /// </summary>
    public sealed partial class SmokeRunner
    {
        private void Check(bool ok, string what) { _checks.Add((ok ? "PASS " : "FAIL ") + what.Replace("\"", "'")); }

        private IEnumerator Round2(Shell shell, int productId)
        {
            foreach (var part in new Func<IEnumerator>[]
            {
                () => SuccessorPart(shell, productId), () => TryPart(shell, productId), () => UndoPart(shell), () => ClonePart(shell, productId),
                () => ChimeSettingsPart(shell), () => ResumePart(shell, productId), () => MiniPickPart(shell), () => FallbackPart(shell),
            })
            {
                CloseAll(shell);
                // a part that throws must not end the run without its result file
                var run = part();
                while (true)
                {
                    bool more;
                    try { more = run.MoveNext(); }
                    catch (Exception e) { Debug.LogException(e); break; }
                    if (!more) break;
                    yield return run.Current;
                }
            }
            CloseAll(shell);
        }

        // ---------------------------------------------------------------- the boot chime

        /// <summary>On the first Power-on, after the reveal: the offer, four keys, the playback, Keep.</summary>
        private IEnumerator ChimePart(Shell shell)
        {
            var st = SetPieces.SetPiece.Current;
            var make = st != null ? st.Root.Q<Button>("chime-make") : null;
            bool offered = make != null && make.worldBound.width > 1;
            Check(offered, "chime: the first Power-on offers its tune");
            if (!offered) yield break;
            Press(make);
            yield return Wait(0.5f);
            var keys = st.Root.Q<ChimeKeys>();
            Check(keys != null && keys.worldBound.height > 1, "chime: eight keys open");
            if (keys == null) yield break;
            yield return Shot("setpiece_poweron_chime");
            foreach (int k in new[] { 7, 4, 2, 5 }) { keys.Tap(k); yield return Wait(0.2f); }
            Check(Session.G.S.Chime.Length == 0, "chime: nothing is saved before Keep");
            yield return Wait(0.75f);   // the playback has started: a key is lit
            yield return Shot("setpiece_poweron_chime_play");
            Press(st.Root.Q<Button>("chime-keep"));
            yield return Wait(0.4f);
            var c = Session.G.S.Chime;
            Check(c.Length == 4 && c[0] == 7 && c[3] == 5 && Synth.Chime[0] == 7, "chime: Keep stores the tune and the synth plays it");
            var next = st.Root.Q("poweron-next");
            Check(next != null && next.worldBound.width > 1, "chime: Launch it is back after Keep");
        }

        private IEnumerator ChimeSettingsPart(Shell shell)
        {
            Session.SetChime(new[] { 7, 4, 2, 5 });
            Flows.OpenChime(shell);
            yield return Wait(0.6f);
            var ck = shell.TopModal != null ? shell.TopModal.Q<ChimeKeys>() : null;
            yield return Shot("sheet_chime");
            ck?.TakeOut(1);
            yield return Wait(0.2f);
            yield return Shot("sheet_chime_edit");
            ck?.Tap(3);
            Check(ck != null && Session.G.S.Chime[1] == 4, "chime: Settings opens on the current tune and one note can be changed");
            CloseAll(shell);
            Session.Save("smoke_chime");
            Session.NewGame(7, "Second Shop", 3);
            bool std = Synth.Chime[0] == Synth.DefaultChime[0] && Synth.Chime[3] == Synth.DefaultChime[3];
            Session.Load("smoke_chime");
            Check(std && Session.G.S.Chime.Length == 4 && Synth.Chime[0] == 7, "chime: each company keeps its own through save and load");
        }

        // ---------------------------------------------------------------- the successor line on Home

        private static HomeStep SuccessorStep()
        {
            HomeStep found = null;
            foreach (var s in HomeCards.Steps(Session.G, 99)) if (s.Id.StartsWith("successor", StringComparison.Ordinal)) { if (found != null) return null; found = s; }
            return found;
        }

        private IEnumerator SuccessorPart(Shell shell, int productId)
        {
            var g = Session.G;
            var step = SuccessorStep();
            Check(step != null, "successor: Home has exactly one line for the ageing phone");
            if (step == null) yield break;
            shell.Show(ScreenId.Home);
            shell.RefreshAll();
            yield return Wait(0.8f);
            yield return Shot("state_home_successor");
            int before = Layout.UserScale;
            Layout.SetUserScale(150, false);
            shell.Show(ScreenId.Home);
            shell.RefreshAll();
            yield return Wait(0.8f);
            yield return Shot("state_home_successor_ui150");
            Layout.SetUserScale(before, false);
            yield return Wait(0.6f);

            int n = g.S.Designs.Count, source = g.ProductById(productId).Design.Id;
            step.Action(shell);
            yield return Wait(0.8f);
            var d = g.DesignById(Session.SelectedDesignId);
            Check(g.S.Designs.Count == n + 1 && d != null && !d.Locked && d.PredecessorId == source && shell.Current == ScreenId.Bench, "successor: the tap opens a new design that follows the phone");
            yield return Shot("state_bench_successor");
            shell.Show(ScreenId.Home);
            var again = SuccessorStep();
            again?.Action(shell);
            yield return Wait(0.4f);
            Check(again != null && g.S.Designs.Count == n + 1 && d != null && Session.SelectedDesignId == d.Id, "successor: a second visit opens the same design");
            if (d != null) g.DeleteDesign(d.Id);   // the next part starts from a phone without a draft
            Session.SelectedDesignId = -1;
            Session.Changed();
        }

        // ---------------------------------------------------------------- free fixes first

        private IEnumerator TryPart(Shell shell, int productId)
        {
            var g = Session.G;
            var p = g.ProductById(productId);
            var f = ReviewFacts.For(g, p);
            var cfs = f != null ? f.Counterfactuals(3) : new List<ReviewFacts.Counterfactual>();
            Check(cfs.Count > 0 && cfs[0].Free, "review: the first suggestion is one the player can make today");
            if (cfs.Count == 0 || !cfs[0].Free) yield break;
            var est = SuccessorFlow.Estimate(g, p, cfs[0], out _);
            int n = g.S.Designs.Count;
            Flows.OpenReview(shell, productId);
            yield return Wait(1.6f);
            var tryIt = shell.TopModal != null ? shell.TopModal.Q<Button>("cf-try") : null;
            if (tryIt != null && tryIt.worldBound.width < 1) yield return ShowTabOf(shell, tryIt);
            yield return Shot("state_review_try");
            Check(tryIt != null && g.S.Designs.Count == n, "review: Try it on the bench is there, and looking creates no design");
            if (tryIt == null) yield break;
            Press(tryIt);
            yield return Wait(1.1f);
            var d = g.DesignById(Session.SelectedDesignId);
            Check(shell.Current == ScreenId.Bench && !shell.ModalOpen && g.S.Designs.Count == n + 1 && BenchScreen.Hint != null, "review: the tap opens the change on the bench");
            if (d != null)
            {
                double now = g.RateNow(d, d.PlannedPrice).R;
                Check(Math.Abs(now - est.Now) < 1e-6, "review: the estimate equals the rating of that design today (" + now.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")");
            }
            var note = shell.Content.Q("bench-note");
            Check(note != null && note.worldBound.height > 1 && shell.ToastLayer.childCount == 0, "review: the result is told on the board, not over the header");
            yield return Shot("state_bench_try", true);

            // a second look while the draft waits on the bench: the score is the draft's, and nothing is added
            Flows.OpenReview(shell, productId);
            yield return Wait(1.6f);
            var open = shell.TopModal != null ? shell.TopModal.Q<Button>("cf-try") : null;
            if (open != null && open.worldBound.width < 1) yield return ShowTabOf(shell, open);
            yield return Shot("state_review_try_draft");
            BenchScreen.DraftFix fit;
            SuccessorFlow.Estimate(g, p, cfs[0], out fit);
            Check(open != null && fit == BenchScreen.DraftFix.Has, "review: it knows that the draft has the change");
            CloseAll(shell);
        }

        /// <summary>Presses the tabs of the open sheet until the element is on screen.</summary>
        private IEnumerator ShowTabOf(Shell shell, VisualElement e)
        {
            var bar = shell.TopModal?.Q(className: "df-tabs");
            for (int i = 1; bar != null && i < bar.childCount; i++)
            {
                Press(bar[i]);
                yield return Wait(0.45f);
                if (e.worldBound.width > 1) yield break;
            }
        }

        // ---------------------------------------------------------------- Undo, Before, the battery flood

        /// <summary>On the draft the review left on the bench (an unlocked design).</summary>
        private IEnumerator UndoPart(Shell shell)
        {
            var g = Session.G;
            Design d = null;
            foreach (var x in g.S.Designs) if (x.Owner < 0 && !x.Locked) d = x;
            if (d == null) { Check(false, "undo: an unlocked design to edit"); yield break; }
            Session.SelectedDesignId = d.Id;
            shell.Show(ScreenId.Bench);
            yield return Wait(0.6f);
            var bench = shell.CurrentScreen as BenchScreen;
            int guard = 0;
            bool suggested = BenchScreen.Hint != null;
            while (bench.UndoSteps > 0 && guard++ < 60) bench.Undo();   // the review's suggestion is the first step
            Check(suggested && BenchScreen.Hint == null, "undo: taking the suggestion back drops its marks");
            yield return Wait(0.3f);
            yield return Shot("state_bench_undone_all");
            var opened = d.Clone();
            int steps = bench.UndoSteps;
            for (int i = 0; i < 20; i++) bench.DevState("edited");
            bool changed = !BenchHistory.Same(opened, d) && bench.UndoSteps > steps;
            yield return Wait(0.4f);
            yield return Shot("state_bench_undo");
            bench.Undo();
            yield return Wait(0.3f);
            yield return Shot("state_bench_undone");
            guard = 0;
            while (bench.UndoSteps > steps && guard++ < 60) bench.Undo();
            Check(changed && BenchHistory.Same(opened, d), "undo: every step taken back gives the opened design");

            bool before = bench.DevState("before");
            yield return Wait(0.3f);
            Check(before, "before: the opened design shows while held");
            yield return Shot("state_bench_before");
            bench.DevState("clear");
            yield return Wait(0.2f);
            Check(BenchHistory.Same(opened, d), "before: letting go changes nothing");

            // the toast of a removal takes back that removal or nothing
            shell.ToastLayer.Clear();
            if (bench.DevState("remove"))
            {
                var toast = shell.ToastLayer.Q("toast");
                int parts = d.Parts.Count;
                bench.DevState("edited");
                var after = d.Clone();
                if (toast != null) using (var e = ClickEvent.GetPooled()) { e.target = toast; toast.SendEvent(e); }
                yield return Wait(0.2f);
                Check(toast != null && BenchHistory.Same(after, d), "undo: an old removal toast leaves a newer edit alone");
                bench.DevState("clear");
                shell.ToastLayer.Clear();
                bench.DevState("remove");
                toast = shell.ToastLayer.Q("toast");
                if (toast != null) using (var e = ClickEvent.GetPooled()) { e.target = toast; toast.SendEvent(e); }
                yield return Wait(0.3f);
                Check(d.Parts.Count == parts + 1 && BenchHistory.Same(opened, d), "undo: the removal toast brings the part back");
                bench.DevState("edited");
                bench.DevState("remove");
                shell.ToastLayer.Clear();
                bench.Undo();
                yield return Wait(0.3f);
                yield return Shot("state_bench_undone_part");   // the longest message
                bench.DevState("clear");
            }

            if (bench.DevState("flood"))
            {
                yield return Wait(0.1f);
                yield return Shot("state_bench_flood");
                yield return Wait(0.5f);
                yield return Shot("state_bench_flood_end");
            }
            bench.DevState("clear");
            _checks.Add("PASS slowest bench edit so far: " + BenchScreen.MaxEditMs.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ms");
        }

        // ---------------------------------------------------------------- the clone card

        private IEnumerator ClonePart(Shell shell, int productId)
        {
            var g = Session.G;
            Product copy = null;
            foreach (var q in g.S.Products) if (q.Owner >= 0 && q.Design != null && q.Stage == (int)ProductStage.OnSale && (copy == null || q.CloneOf == productId)) copy = q;
            Check(copy != null, "clone card: a rival phone to dress as a copy");
            if (copy == null) yield break;
            int was = copy.CloneOf;
            copy.CloneOf = productId;
            var ev = new List<GameEvent> { new GameEvent(EventKind.RivalClone, "A copy went on sale", copy.Id) { Rival = copy.Owner, Id = productId } };
            Flows.HandleEvents(shell, ev);
            yield return Wait(0.9f);
            Check(IsClone(shell.TopModal), "clone card: opens at once when nothing is in the way");
            yield return Shot("modal_clone");
            yield return TabShots(shell, "modal_clone");
            shell.Back();
            yield return Wait(0.2f);
            Check(!shell.ModalOpen, "clone card: Back leaves it");
            Flows.OpenMenu(shell);
            Flows.HandleEvents(shell, ev);
            yield return Wait(0.3f);
            Check(!IsClone(shell.TopModal) && Flows.CardsWaiting == 1, "clone card: waits behind an open sheet");
            shell.CloseTopModal();
            yield return Wait(0.9f);
            Check(IsClone(shell.TopModal) && Flows.CardsWaiting == 0, "clone card: opens when the sheet closes");
            CloseAll(shell);
            copy.CloneOf = was;
        }

        private static bool IsClone(VisualElement modal) { return modal != null && (modal.name == "clone-card" || modal.Q("clone-card") != null); }

        // ---------------------------------------------------------------- exact resume

        private IEnumerator ResumePart(Shell shell, int productId)
        {
            var g = Session.G;
            Design d = null;
            foreach (var x in g.S.Designs) if (x.Owner < 0) d = x;
            if (d == null) { Check(false, "resume: a design to work on"); yield break; }
            ResumeState.Watch();
            Session.SelectedDesignId = d.Id;
            Session.SelectedProductId = productId;
            shell.Show(ScreenId.Bench);
            yield return Wait(0.5f);
            var bench = shell.CurrentScreen as BenchScreen;
            bench.ResumeTab = 2;
            int tab = bench.ResumeTab;
            string name = d.Name;
            d.Name = name + "x"; ResumeState.Watch(); d.Name = name;   // an edit
            ResumeState.Write(shell);
            LeaveForHome(shell, bench);
            bool ok = ResumeState.Apply(shell);
            yield return Wait(0.6f);
            Check(ok && shell.Current == ScreenId.Bench && Session.SelectedDesignId == d.Id && Session.SelectedProductId == productId && bench.ResumeTab == tab, "resume: the same screen, design and tab");
            Check(shell.ResumeLineOpen, "resume: one line about the last action");
            yield return Shot("state_resume_line");
            using (var e = PointerDownEvent.GetPooled()) { e.target = shell.Content; shell.Content.SendEvent(e); }
            yield return null;
            Check(!shell.ResumeLineOpen, "resume: the first touch clears the line");

            // the price of a phone, from the Products screen
            var p = g.ProductById(productId);
            g.SetPrice(p.Id, p.Price - 1);
            Session.Changed();
            shell.Show(ScreenId.Products);
            ResumeState.Write(shell);
            var r = ResumeState.Read();
            Check(r != null && r.Line(g) == "You had just set the price of " + p.Name + ".", "resume: it names the price change");
            LeaveForHome(shell, bench);
            ResumeState.Apply(shell);
            yield return Wait(0.7f);
            Check(shell.Current == ScreenId.Products, "resume: back on Products");
            yield return Shot("state_resume_line_products");
            shell.HideResumeLine();

            // with a sheet open, only the screen under it comes back; a file that is broken or from another week is ignored
            Flows.OpenMenu(shell);
            ResumeState.Write(shell);
            CloseAll(shell);
            string file = Path.Combine(ResumeState.OverrideDir, "resume.json"), text = File.ReadAllText(file);
            shell.Show(ScreenId.Home);
            File.WriteAllText(file, text.Substring(0, text.Length / 2));
            bool broken = ResumeState.Apply(shell);
            File.WriteAllText(file, text);
            g.S.Week++;
            bool other = ResumeState.Apply(shell);
            g.S.Week--;
            Check(!broken && !other && shell.Current == ScreenId.Home, "resume: a broken file or another week opens Home");
            File.Delete(file);
        }

        private static void LeaveForHome(Shell shell, BenchScreen bench)
        {
            bench.ResumeTab = 0;
            Session.SelectedDesignId = Session.SelectedProductId = -1;
            shell.Show(ScreenId.Home);
        }

        // ---------------------------------------------------------------- a part made smaller while the bench has steps

        private IEnumerator MiniPickPart(Shell shell)
        {
            var g = Session.G;
            Design d = null;
            foreach (var x in g.S.Designs) if (x.Owner < 0 && !x.Locked) d = x;
            if (d == null || g.S.MiniPicks.Contains((int)PartKind.Soc)) yield break;
            Session.SelectedDesignId = d.Id;
            shell.Show(ScreenId.Bench);
            yield return Wait(0.4f);
            var bench = shell.CurrentScreen as BenchScreen;
            int guard = 0;
            while (bench.UndoSteps > 0 && guard++ < 60) bench.Undo();
            bench.DevState("edited");
            Func<int> cells = () => { foreach (var p in d.Parts) if (p.Kind == (int)PartKind.Soc) return p.W * p.H; return 0; };
            int full = cells();
            g.S.Flags |= Game.FlagMiniPickDue;
            g.PickMiniaturise(PartKind.Soc);
            Session.Changed();
            int small = cells();
            while (bench.UndoSteps > 0 && guard++ < 60) bench.Undo();
            Check(small < full && cells() == small, "undo: a part the company now builds smaller stays small");
        }

        // ---------------------------------------------------------------- save fallback

        private IEnumerator FallbackPart(Shell shell)
        {
            // left, back, a change, left again at once: the second save must hold the change
            Session.SaveOnSuspend("smoke_suspend");
            string name = Session.G.S.CompanyName;
            Session.G.S.CompanyName = "Changed";
            Session.Resumed();
            Session.SaveOnSuspend("smoke_suspend");
            Session.G.S.CompanyName = name;
            Check(File.ReadAllText(Path.Combine(Session.Dir, "smoke_suspend.json")).Contains("\"Changed\""), "save: leaving twice within three seconds keeps the last change");

            const string slot = "smoke_fallback";
            string path = Path.Combine(Session.Dir, slot + ".json"), bak = path + ".bak", tmp = path + ".tmp";
            Session.Save(slot);
            int older = Session.G.S.Week;
            Session.Step();
            CloseAll(shell);
            Session.Save(slot);
            int newer = Session.G.S.Week;
            string whole = File.ReadAllText(path);

            bool ok = Session.Load(slot);
            Check(ok && Session.G.S.Week == newer && !Session.LoadedFallback, "save fallback: a good save loads as itself");
            File.Delete(path);
            ok = Session.Load(slot);
            Check(ok && Session.G.S.Week == older && Session.LoadedFallback, "save fallback: main file missing");
            bool listed = false;
            foreach (var s in Session.Slots()) if (s.Slot == slot) listed = true;
            Check(listed, "save fallback: the save is still listed");
            File.WriteAllText(path, whole.Substring(0, whole.Length / 2));
            ok = Session.Load(slot);
            Check(ok && Session.G.S.Week == older && Session.LoadedFallback, "save fallback: main file cut in half");
            File.Delete(path);
            File.Delete(bak);
            File.WriteAllText(tmp, whole);
            ok = Session.Load(slot);
            Check(ok && Session.G.S.Week == newer && Session.LoadedFallback, "save fallback: only the finished temp file left");
            File.WriteAllText(tmp, whole.Substring(0, whole.Length / 2));
            var g = Session.G;
            ok = Session.Load(slot);
            Check(!ok && Session.G == g, "save fallback: nothing readable leaves the running game alone");
            File.Delete(tmp);
            foreach (var ext in new[] { ".json", ".json.bak", ".json.tmp" }) File.Delete(Path.Combine(Session.Dir, "auto_latest" + ext));   // the lesson saves too
            ok = Session.LoadLatest();
            Check(ok && Session.LoadedFallback, "save fallback: without the last save the newest autosave opens");
            shell.Show(ScreenId.Home);
            shell.RefreshAll();
            shell.ToastLayer.Clear();
            shell.Toast(Session.FallbackNote, Theme.Lime, IconKind.Save);
            yield return Wait(0.6f);
            yield return Shot("shell_restored", true);
        }
    }
}
