using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>Longer play for the test finger: the lesson, event cards and shows, whole weeks, and random touches.</summary>
    public sealed partial class TouchDriver
    {
        /// <summary>
        /// Plays the lesson by finger from the step that is up to its end. how: clean; sloppy (off the middle, slow, sliding 9 u);
        /// hostile (first taps outside, two fingers, a double tap and a cancelled touch); pause (leaves the app in every step);
        /// kill (the app is killed in every step); fast (does not wait for anything to settle); taps (no drag).
        /// Then what to choose instead of what the hand points at: to=step, body=0..1, price=0..2, batch=0..2, order=0..2 (the
        /// restock), deal=accept|ask|decline, hire=0..2|later, spend=strong|lean, more=n. It looks at what the lesson lights.
        /// </summary>
        private IEnumerator PlayLesson(string[] a)
        {
            string how = a.Length > 1 ? a[1] : "clean", stopAt = null;
            var want = new Dictionary<string, string>();
            for (int i = 2; i < a.Length; i++)
            {
                int eq = a[i].IndexOf('=');
                if (eq < 0) stopAt = a[i]; else if (a[i].StartsWith("to=", StringComparison.Ordinal)) stopAt = a[i].Substring(3); else want[a[i].Substring(0, eq)] = a[i].Substring(eq + 1);
            }
            string step = "", killedIn = null;
            var killed = new HashSet<string>();
            if (how == "kill" && File.Exists(File_("killed.txt"))) foreach (var l in File.ReadAllLines(File_("killed.txt"))) { killed.Add(l); killedIn = l; }
            int tries = 0, steps = 0, sheets = 0;
            float since = Time.unscaledTime, from = since, acted = -10, soldAt = -1;
            bool fromStart = Session.G.S.Week == 0 && Lesson.Active;
            var reported = new HashSet<string>();
            var been = new List<string>();
            VisualElement sheet = null;
            while (Lesson.Active && Time.unscaledTime - from < 500)
            {
                yield return null;
                float now = Time.unscaledTime;
                if (soldAt < 0 && Mine(p => p.Units > 0) != null) { soldAt = now - from; Log("the first phone is sold after " + soldAt.ToString("0") + " s"); if (fromStart && how == "clean") Check(soldAt <= 240, "first sale within 240 s"); }
                if (Lesson.StepId != step)
                {
                    if (step.Length > 0) Log("step " + step + " took " + (now - since).ToString("0.0") + " s, " + tries + " touches");
                    step = Lesson.StepId; since = now; tries = 0; acted = -10; sheets = 0; sheet = null;
                    if (step.Length > 0)
                    {
                        steps++;
                        if (been.Contains(step)) { Fail("the lesson is at \"" + step + "\" again, after " + string.Join(", ", been.ToArray())); yield return Shot("again_" + step); }
                        been.Add(step);
                        // "buy more, or carry on" is only there while its sheet is open: a new start may go on with the next step
                        if (killedIn != null) { Check(step == killedIn || killedIn == "spend_more", "killed in " + killedIn + ", started again in " + step); killedIn = null; }
                        if (step == stopAt) yield break;
                    }
                }
                if (step.Length == 0) continue;
                // a sheet that closes and comes back while the step stays the same (the price loop of 0.2.0)
                var top = GameApp.I.Shell.TopModal;
                if (top != sheet) { sheet = top; if (top != null && ++sheets == 4) { Fail("lesson " + step + ": a sheet opened four times in this step. " + State()); yield return Shot("loop_" + step); } }
                if (now - since > 60) { Fail("lesson " + step + ": stuck for 60 s. " + State()); yield return Shot("stuck_" + step); yield break; }
                if (now - since > 20 && tries > 0 && Lesson.Step != null && Lesson.Step.Targets != null && Lesson.Step.Leave.Length == 0 && reported.Add(step + "slow")) { Fail("lesson " + step + ": " + tries + " touches in 20 s and still the same step"); yield return Shot("slow_" + step); }
                if (Lesson.Resting) { if (now - since > 2.5f && now - acted > 1.5f) { acted = now; Log("the lesson rests: " + State()); yield return LeaveTop(); } continue; }
                bool rush = how == "fast";
                // a stray tap opened a sheet over the step's own button, and Pip waits: a player closes it
                if (!Lesson.Showing && !Lesson.Resting && Lesson.Step != null && !Lesson.Step.Lock && GameApp.I.Shell.ModalOpen && now - since > 6 && now - acted > 2) { acted = now; Log("closing a sheet that hides the step"); yield return LeaveTop(); continue; }
                if (!Lesson.Showing || (!rush && now - since < 0.8f) || now - acted < (rush ? 0.15f : 0.9f)) continue;
                var s = Lesson.Step;
                if (s == null) continue;
                acted = now;
                if (reported.Add(step))
                {
                    if (!rush && how != "kill") yield return Shot("lesson_" + step);
                    if (how == "kill" && !killed.Contains(step))
                    {
                        File.AppendAllText(File_("killed.txt"), step + "\n");
                        yield return Die(_line, true);
                    }
                    if (how == "pause") { yield return Do("simpause 0.4"); yield return Wait(0.6f); if (Lesson.StepId != step) { Log("the pause ended the step"); continue; } }
                    if (how == "hostile")
                    {
                        yield return Outside();
                        if (Lesson.StepId != step && s.Lock) Fail("lesson " + step + ": a tap outside its target ended the step");
                        if (Lesson.StepId != step) continue;
                    }
                }
                if (s.On == LessonPlace.Card) { tries++; if (tries == 1) yield return PressIt("name-color-3"); yield return TapOn("name-ok"); continue; }
                if (s.Targets == null || s.Clock == LessonClock.Runs || step == "done") continue;
                if (Lesson.Hits.Count == 0)
                {
                    // a stray tap opened a sheet over the step's own button: a player closes it
                    if (!s.Lock && GameApp.I.Shell.ModalOpen && now - since > 5) { Log("closing a sheet that hides the step"); yield return LeaveTop(); }
                    continue;
                }
                var c = Lesson.Context;
                string mine = Wish(step, want, tries);
                LessonTargets.Hit hit = default(LessonTargets.Hit);
                bool found = mine != null && LessonTargets.Find(GameApp.I.Shell, mine, out hit);
                if (!found && s.Leave.Length > 0) { tries++; yield return TapOn("lesson-help"); continue; }
                if (!found)
                {
                    var hands = s.Hands != null ? s.Hands(c) : s.Targets(c);
                    if (hands.Length == 0 || !LessonTargets.Find(GameApp.I.Shell, hands[Mathf.Min(hands.Length - 1, hands.Length == 3 ? 1 : 0)], out hit)) hit = Lesson.Hits[0];
                    // a face and "Start": the face is chosen already
                    LessonTargets.Hit go;
                    if (step == "pick_research" && tries % 2 == 1 && LessonTargets.Find(GameApp.I.Shell, "res-start", out go)) hit = go;
                }
                tries++;
                if (s.Gesture == Tutorial.Gesture.Drag && Lesson.Hits.Count > 1 && how != "taps" && tries <= 3)
                {
                    var a1 = Lesson.Hits[0].World.center; var b1 = Lesson.Hits[1].World.center;
                    Log("drag " + Lesson.Hits[0].Name + " " + a1 + " to " + Lesson.Hits[1].Name + " " + b1);
                    yield return Drag(a1, b1, how == "sloppy" ? 45 : rush ? 5 : 20, 0.1f, how == "sloppy" ? 0.15f : 0);
                    yield return Wait(0.4f);
                    Check(Lesson.StepId != step || Lesson.Step != s, "lesson " + step + ": drag " + tries);
                    continue;
                }
                var r = hit.World;
                var at = r.center;
                float hold = 0.08f, drift = 0;
                if (how == "sloppy") { at += new Vector2(r.width * 0.32f, r.height * 0.3f) * (tries % 2 == 0 ? -1 : 1); hold = 0.55f; drift = 9; }
                if (how == "hostile" && tries == 1)
                {
                    string before = Mark(Session.G);
                    _expectNothing = true;
                    yield return Tap(at, 0.1f, 0, true);
                    _expectNothing = false;
                    Seen x;
                    if (Find("click", out x) || Lesson.StepId != step || before != Mark(Session.G)) Fail("lesson " + step + ": a cancelled touch pressed");
                    if (Lesson.StepId != step) continue;
                }
                bool first = Lesson.StepId == step;
                yield return Tap(at, hold, drift);
                if (first && hit.Element != null) { string bad = Verdict(hit.Element); Check(bad == null, "lesson " + step + ": tap " + hit.Name + (bad != null ? ": " + bad : "")); }
                if (how == "hostile") yield return Tap(at, 0.03f);   // and once more at the same place, whatever is there now
            }
            foreach (var p in Lesson.Problems) Fail("the lesson had to offer help: " + p);
            Check(!Lesson.Active, "lesson (" + string.Join(" ", a, 1, a.Length - 1) + "): " + steps + " steps in " + (Time.unscaledTime - from).ToString("0") + " s, week " + Session.G.S.Week + ", " + State());
        }

        /// <summary>What this player wants to touch in a step instead of what the hand points at; null: what the hand says.</summary>
        private static string Wish(string step, Dictionary<string, string> want, int tries)
        {
            Func<string, string> get = k => { string v; return want.TryGetValue(k, out v) ? v : null; };
            string w;
            switch (step)
            {
                case "pick_body": return (w = get("body")) != null ? "choice-" + w : null;
                case "set_price":
                    if ((w = get("price")) == null || Lesson.ChosenPrice > 0) return null;
                    return new[] { "price-low|price-tag-0", "price-mid|price-tag-1", "price-high|price-tag-2" }[Mathf.Clamp(int.Parse(w), 0, 2)];
                case "order_stock": return (w = get("batch")) != null && Lesson.ChosenBatch <= 0 ? "batch-" + w : null;
                case "restock": return (w = get("order")) != null && Lesson.ChosenBatch <= 0 ? "batch-" + w : null;
                case "spend_points": return (w = get("spend")) != null ? "step-" + w : null;
                case "spend_more": return (w = get("more")) != null && tries < int.Parse(w) ? tries % 2 == 0 ? "step-lean" : "step-strong" : null;
                case "first_hire": return (w = get("hire")) == null ? null : w == "later" ? "door-later|sheet-close" : "hire-" + w;
                case "answer_deal":
                    w = get("deal");
                    if (w == "ask") return tries < 4 ? "deal-send|deal-ask" : "deal-back|deal-accept";
                    return w == "decline" ? "deal-decline" : w == "accept" ? "deal-accept" : null;
                default: return null;
            }
        }

        /// <summary>Touches where the lesson lights nothing: a few taps, a swipe, two fingers.</summary>
        private IEnumerator Outside()
        {
            _expectNothing = true;
            var safe = Layout.Safe;
            for (int x = 1; x < 4; x++)
                for (int y = 1; y < 4; y++)
                {
                    var at = new Vector2(safe.xMin + safe.width * x / 4f, safe.yMin + safe.height * y / 4f);
                    if (Dark(at)) yield return Tap(at, 0.03f);
                }
            var p = new Vector2(safe.xMin + 60, safe.yMax - 30);
            if (Dark(p)) yield return Drag(p, p + new Vector2(0, -140), 8, 0);
            _expectNothing = false;
        }

        private static bool Dark(Vector2 at)
        {
            foreach (var h in Lesson.Hits) if (h.World.Contains(at)) return false;
            for (var e = Panel.Pick(at); e != null; e = e.hierarchy.parent) if (e.name == "lesson-skip" || e.name == "lesson-name" || e.name == "lesson-confirm" || e.name == "lesson-help") return false;
            return true;
        }

        // what to touch on a sheet, card or show to get on with the game, the first one that is there
        private static readonly string[] WayOn =
        {
            "ending-next", "ending-keep", "chapter-go", "year-next", "tierup-done", "card-ok", "card-decide", "rest-yes", "talent-0", "intro-ok", "news-ok", "expo-go", "expo-done", "clone-leave", "lesson-stay",
        };
        private int _choice;

        /// <summary>One touch towards leaving the show, card or sheet on top, as a player who wants to go on: the button that goes on, its ✕, its amber button, any button, its middle.</summary>
        private IEnumerator LeaveTop()
        {
            var top = GameApp.I.Shell.TopModal;
            if (top == null) yield break;
            VisualElement pick = null;
            foreach (var n in WayOn)
            {
                var e = top.Q(n);
                if (e != null && e.enabledInHierarchy && Visible(e).width > 10 && Same(e, Panel.Pick(Visible(e).center))) { pick = e; break; }
            }
            if (pick == null)
            {
                // an event card: another choice each time
                var choices = new List<VisualElement>();
                top.Query<VisualElement>().ForEach(e => { if (e.name != null && e.name.StartsWith("card-choice-", StringComparison.Ordinal) && Visible(e).width > 10) choices.Add(e); });
                if (choices.Count > 0) pick = choices[_choice++ % choices.Count];
            }
            if (pick == null && SetPiece.IsOpen && !SetPiece.Current.Finished) { var e = top.Q("setpiece-skip"); if (e != null && Visible(e).width > 10) pick = e; }
            foreach (var n in new[] { "sheet-close", "piece-close" }) { var x = top.Q(n); if (pick == null && x != null && Visible(x).width > 0) pick = x; }
            foreach (var q in new[] { "df-btn--primary", "df-btn" })
            {
                if (pick != null) break;
                top.Query(className: q).ForEach(e => { if (e.enabledInHierarchy && Visible(e).width > 10 && Same(e, Panel.Pick(Visible(e).center))) pick = e; });
            }
            if (pick == null) top.Query(className: "df-hit").ForEach(e => { if (pick == null && Visible(e).width > 10 && Same(e, Panel.Pick(Visible(e).center))) pick = e; });
            var at = pick != null ? Visible(pick).center : Layout.Safe.center;
            Log("leave: " + (pick != null ? LayoutAudit.Path(pick) : "the middle"));
            yield return Tap(at);
            if (pick != null && pick.panel != null) { string bad = Verdict(pick); if (bad != null) Fail("leave " + LayoutAudit.Path(pick) + ": " + bad); }
        }

        private readonly HashSet<string> _shots = new HashSet<string>();   // one picture of each kind of card

        /// <summary>Taps until nothing lies over the screen.</summary>
        private IEnumerator ClearStage(float seconds)
        {
            float from = Time.unscaledTime;
            var shell = GameApp.I.Shell;
            VisualElement last = null; int n = 0;
            while (shell.ModalOpen && Time.unscaledTime - from < seconds)
            {
                if (shell.TopModal != last) { last = shell.TopModal; n = 0; yield return Wait(0.6f); string kind = Title(last); if (_shots.Add(kind)) yield return Shot("card_" + kind); Log("card: " + State()); }
                else if (++n > 25) { Fail("this sheet can not be left: " + State()); yield return Shot("no_way_out"); yield break; }
                yield return LeaveTop();
                yield return Wait(0.5f);
            }
            if (shell.ModalOpen) Fail("something still lies over the screen after " + (Time.unscaledTime - from).ToString("0.0") + " s: " + State());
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
                // the smallest screens have no skip button in the bar: the play button does it, slower
                if (Session.Speed == 0) { int at = Session.G.S.Week; yield return TapOn(Look(play, false) != null ? play : "speed-play"); yield return Wait(0.3f); if (Session.Speed == 0 && !shell.ModalOpen && Session.G.S.Week == at) Fail("the play button did not start time: " + State()); }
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
