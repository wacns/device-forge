using System;
using System.Collections;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>Longer play for the test finger: the lesson, event cards and shows, whole weeks, and random touches.</summary>
    public sealed partial class TouchDriver
    {
        /// <summary>
        /// Plays the lesson by finger from the step that is up to its end (or until stopAt). how: clean; sloppy (off the middle,
        /// slow, sliding 9 u); hostile (first a tap outside, two fingers, a double tap and a cancelled touch); pause (leaves the
        /// app in every step); fast (does not wait for anything to settle); taps (no drag). It looks at what the lesson lights, as a player does.
        /// </summary>
        private IEnumerator PlayLesson(string how, string stopAt)
        {
            string step = "";
            int tries = 0, steps = 0;
            float since = Time.unscaledTime, from = since, acted = -10;
            var reported = new HashSet<string>();
            while (Lesson.Active && Time.unscaledTime - from < 400)
            {
                yield return null;
                float now = Time.unscaledTime;
                if (Lesson.StepId != step)
                {
                    if (step.Length > 0) Log("step " + step + " took " + (now - since).ToString("0.0") + " s, " + tries + " touches");
                    step = Lesson.StepId; since = now; tries = 0; acted = -10;
                    if (step.Length > 0) steps++;
                    if (step.Length > 0 && step == stopAt) yield break;
                }
                if (step.Length == 0) continue;
                if (now - since > 45) { Fail("lesson " + step + ": stuck for 45 s. " + State()); yield return Shot("stuck_" + step); yield break; }
                if (now - since > 14 && tries > 0 && Lesson.Step != null && Lesson.Step.Targets != null && reported.Add(step + "slow")) { Fail("lesson " + step + ": " + tries + " touches in 14 s and still the same step"); yield return Shot("slow_" + step); }
                if (Lesson.Resting) { if (now - since > 2.5f && now - acted > 1.5f) { acted = now; Log("the lesson rests: " + State()); yield return LeaveTop(); } continue; }
                bool rush = how == "fast";
                if (!Lesson.Showing || (!rush && now - since < 0.8f) || now - acted < (rush ? 0.15f : 0.9f)) continue;
                var s = Lesson.Step;
                if (s == null) continue;
                acted = now;
                if (reported.Add(step))
                {
                    if (!rush) yield return Shot("lesson_" + step);
                    if (how == "pause") { yield return Do("simpause 0.4"); yield return Wait(0.6f); if (Lesson.StepId != step) { Log("the pause ended the step"); continue; } }
                    if (how == "hostile")
                    {
                        yield return Outside();
                        if (Lesson.StepId != step && s.Lock) Fail("lesson " + step + ": a tap outside its target ended the step");
                        if (Lesson.StepId != step) continue;
                    }
                }
                if (s.On == LessonPlace.Card) { tries++; yield return TapOn("name-ok"); continue; }
                if (s.Targets == null || s.Clock == LessonClock.Runs || step == "done" || Lesson.Hits.Count == 0) continue;
                var c = Lesson.Context;
                var hands = s.Hands != null ? s.Hands(c) : s.Targets(c);
                LessonTargets.Hit hit;
                if (hands.Length == 0 || !LessonTargets.Find(GameApp.I.Shell, hands[Mathf.Min(hands.Length - 1, hands.Length == 3 ? 1 : 0)], out hit)) hit = Lesson.Hits[0];
                tries++;
                if (s.Gesture == Tutorial.Gesture.Drag && Lesson.Hits.Count > 1 && how != "taps" && tries <= 3)
                {
                    var a = Lesson.Hits[0].World.center; var b = Lesson.Hits[1].World.center;
                    Log("drag " + Lesson.Hits[0].Name + " " + a + " to " + Lesson.Hits[1].Name + " " + b);
                    yield return Drag(a, b, how == "sloppy" ? 45 : rush ? 5 : 20, 0.1f, how == "sloppy" ? 0.15f : 0);
                    yield return Wait(0.4f);
                    Check(Lesson.StepId != step || Lesson.Step != s, "lesson " + step + ": drag " + tries);
                    continue;
                }
                var r = hit.World;
                var at = r.center;
                float hold = 0.08f, drift = 0;
                if (how == "sloppy") { at += new Vector2(r.width * 0.32f, r.height * 0.3f) * (tries % 2 == 0 ? -1 : 1); hold = 0.55f; drift = 9; }
                if (how == "hostile" && tries == 1) { yield return Tap(at, 0.1f, 0, true); Seen x; if (Find("click", out x)) Fail("lesson " + step + ": a cancelled touch pressed"); }
                bool first = Lesson.StepId == step;
                yield return Tap(at, hold, drift);
                if (first && hit.Element != null) { string bad = Verdict(hit.Element); Check(bad == null, "lesson " + step + ": tap " + hit.Name + (bad != null ? ": " + bad : "")); }
                if (how == "hostile") yield return Tap(at, 0.03f);   // and once more at the same place, whatever is there now
            }
            Check(!Lesson.Active, "lesson (" + how + "): " + steps + " steps in " + (Time.unscaledTime - from).ToString("0") + " s, week " + Session.G.S.Week + ", " + State());
        }

        /// <summary>Touches where the lesson lights nothing: a few taps, a swipe, two fingers.</summary>
        private IEnumerator Outside()
        {
            var safe = Layout.Safe;
            for (int x = 1; x < 4; x++)
                for (int y = 1; y < 4; y++)
                {
                    var at = new Vector2(safe.xMin + safe.width * x / 4f, safe.yMin + safe.height * y / 4f);
                    if (Dark(at)) yield return Tap(at, 0.03f);
                }
            var p = new Vector2(safe.xMin + 60, safe.yMax - 30);
            if (Dark(p)) yield return Drag(p, p + new Vector2(0, -140), 8, 0);
        }

        private static bool Dark(Vector2 at)
        {
            foreach (var h in Lesson.Hits) if (h.World.Contains(at)) return false;
            for (var e = Panel.Pick(at); e != null; e = e.hierarchy.parent) if (e.name == "lesson-skip" || e.name == "lesson-name" || e.name == "lesson-confirm" || e.name == "lesson-help") return false;
            return true;
        }

        /// <summary>One touch towards leaving the show, card or sheet on top, as a player who wants to go on: its amber button, its ✕, any button, its middle.</summary>
        private IEnumerator LeaveTop()
        {
            var top = GameApp.I.Shell.TopModal;
            if (top == null) yield break;
            VisualElement pick = null;
            foreach (var q in new[] { "df-btn--primary", "df-btn" })
            {
                if (pick != null) break;
                top.Query(className: q).ForEach(e => { if (e.enabledInHierarchy && Visible(e).width > 10 && Same(e, Panel.Pick(Visible(e).center))) pick = e; });
            }
            var x = top.Q("sheet-close");
            if (x != null && Visible(x).width > 0) pick = x;
            var keep = top.Q("ending-keep");   // the ending: go on, do not start over
            if (keep != null && Visible(keep).width > 0) pick = keep;
            if (pick == null) top.Query(className: "df-hit").ForEach(e => { if (pick == null && Visible(e).width > 10 && Same(e, Panel.Pick(Visible(e).center))) pick = e; });
            var at = pick != null ? Visible(pick).center : Layout.Safe.center;
            Log("leave: " + (pick != null ? LayoutAudit.Path(pick) : "the middle"));
            yield return Tap(at);
            if (pick != null) { string bad = Verdict(pick); if (bad != null) Fail("leave " + LayoutAudit.Path(pick) + ": " + bad); }
        }

        /// <summary>Taps until nothing lies over the screen.</summary>
        private IEnumerator ClearStage(float seconds)
        {
            float from = Time.unscaledTime;
            var shell = GameApp.I.Shell;
            VisualElement last = null; int n = 0;
            while (shell.ModalOpen && Time.unscaledTime - from < seconds)
            {
                if (shell.TopModal != last) { last = shell.TopModal; n = 0; yield return Wait(0.7f); yield return Shot("card"); Log("card: " + State()); }
                else n++;
                yield return LeaveTop();
                yield return Wait(0.7f);
            }
            Check(!shell.ModalOpen, "the stage is free again after " + (Time.unscaledTime - from).ToString("0.0") + " s");
        }

        /// <summary>Lets time run with the play button until some weeks have passed, and answers what comes up.</summary>
        private IEnumerator Weeks(int weeks, string play)
        {
            var shell = GameApp.I.Shell;
            int goal = Session.G.S.Week + weeks;
            float moved = Time.unscaledTime; int week = Session.G.S.Week;
            while (Session.G.S.Week < goal && !Session.G.S.Bankrupt)
            {
                if (Session.G.S.Week != week) { week = Session.G.S.Week; moved = Time.unscaledTime; }
                if (Time.unscaledTime - moved > 60) { Fail("time stands still at week " + week + ": " + State()); yield return Shot("timestop"); yield break; }
                if (shell.ModalOpen) { yield return ClearStage(45); continue; }
                if (Session.Speed == 0) { int at = Session.G.S.Week; yield return TapOn(play); yield return Wait(0.3f); if (Session.Speed == 0 && !shell.ModalOpen && Session.G.S.Week == at) Fail("the play button did not start time: " + State()); }
                yield return Wait(0.5f);
            }
            if (!shell.ModalOpen && Session.Speed > 0) yield return TapOn("speed-play");
            Log("weeks: " + State());
        }

        /// <summary>Random touches all over the screen for some seconds. Finds errors and screens without a way out.</summary>
        private IEnumerator Monkey(float seconds, int seed)
        {
            var rnd = new System.Random(seed);
            var c = Layout.Canvas;
            Func<Vector2> any = () => new Vector2((float)rnd.NextDouble() * c.x, (float)rnd.NextDouble() * c.y);
            bool quiet = _quiet;
            _quiet = true;
            float until = Time.unscaledTime + seconds;
            int n = 0, errors = _errors.Count;
            while (Time.unscaledTime < until)
            {
                n++;
                int k = rnd.Next(12);
                Vector2 a = any(), b = any();
                if (k < 5)
                {
                    var hits = new List<VisualElement>();
                    Panel.visualTree.Query<VisualElement>().ForEach(e => { if (LayoutAudit.IsHit(e) && e.name != "title-quit" && Visible(e).width > 8) hits.Add(e); });
                    if (hits.Count > 0) a = Visible(hits[rnd.Next(hits.Count)]).center;
                }
                bool quit = false;
                for (var e = Panel.Pick(a); e != null; e = e.hierarchy.parent) { quit |= e.name == "title-quit"; var t = e as TextElement; quit |= t != null && t.text != null && t.text.IndexOf("quit", StringComparison.OrdinalIgnoreCase) >= 0; }
                if (quit) continue;
                if (k < 8) yield return Tap(a, (float)rnd.NextDouble() * 0.15f, rnd.Next(10));
                else if (k == 8) yield return Tap(a, 0.6f);
                else if (k == 9) yield return Drag(a, b, rnd.Next(3, 20), 0, 0, rnd.Next(4) == 0);
                else if (k == 10) yield return Drag(a, a + (b - a) * 0.3f, 6, 0);
                else
                {
                    int i1 = _nextId++, i2 = _nextId++;
                    Touch(i1, UnityEngine.InputSystem.TouchPhase.Began, a); yield return null;
                    Touch(i2, UnityEngine.InputSystem.TouchPhase.Began, b); yield return null;
                    for (int i = 0; i < 6; i++) { a += new Vector2(rnd.Next(-12, 12), rnd.Next(-12, 12)); Touch(i1, UnityEngine.InputSystem.TouchPhase.Moved, a); yield return null; }
                    Touch(i1, UnityEngine.InputSystem.TouchPhase.Ended, a); yield return null;
                    Touch(i2, UnityEngine.InputSystem.TouchPhase.Ended, b); yield return null;
                }
                string held = Captured();
                if (held != "-") { yield return Wait(0.2f); held = Captured(); if (held != "-") Fail("no finger on the screen, but " + held + " still holds a pointer (seed " + seed + ", touch " + n + ")"); }
            }
            _quiet = quiet;
            Check(_errors.Count == errors, "monkey " + seed + ": " + n + " gestures, " + (_errors.Count - errors) + " errors; " + State());
        }
    }
}
