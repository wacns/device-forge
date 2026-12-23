using System;
using System.Collections;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// Plays the whole lesson the way a player would, for the smoke runner: it looks at what the lesson lights, checks that
    /// this place can really be touched and that the rest can not, and taps (or drags) it. Usage:
    /// <code>
    /// LessonDriver.NewGame(7);
    /// yield return LessonDriver.Play(LessonDriver.How.Tap, _checks.Add, id => Shot("lesson_" + id));
    /// </code>
    /// Every line it reports starts with PASS or FAIL. SetPiece.SmokeAllow is on while it runs.
    /// </summary>
    public static class LessonDriver
    {
        public enum How { Tap, Drag }

        /// <summary>Starts a company with the lesson, as the very first launch does.</summary>
        public static void NewGame(ulong seed)
        {
            Session.G = Game.NewGame(new NewGameOptions { Seed = seed, Tutorial = true, RunId = "smoke-" + seed });
            Session.SelectedDesignId = Session.G.S.Designs[0].Id;
            Session.SelectedProductId = -1;
            Session.SetSpeed(0);
        }

        /// <summary>
        /// Plays the running lesson to its end. onStep runs once for each step, when it is up and still untouched (take the
        /// screenshot there). stopAt: returns when that step is up (for a save, kill and resume test).
        /// </summary>
        public static IEnumerator Play(How how, Action<string> report, Func<string, IEnumerator> onStep = null, float timeout = 240, string stopAt = null)
        {
            bool allow = SetPiece.SmokeAllow;
            SetPiece.SmokeAllow = true;
            Lesson.Problems.Clear();
            float from = Time.unscaledTime;
            var shell = GameApp.I.Shell;
            for (int i = 0; i < 20 && !Lesson.Active; i++) yield return null;
            if (!Lesson.Active) report("FAIL lesson: did not start");

            string step = "";
            int tries = 0, helped = 0, steps = 0;
            float upSince = 0, actedAt = -10, restSince = 0;
            var seen = new HashSet<string>();
            while (Lesson.Active && Time.unscaledTime - from < timeout)
            {
                yield return null;
                float now = Time.unscaledTime;
                if (Lesson.StepId != step) { step = Lesson.StepId; tries = 0; upSince = now; actedAt = -10; restSince = 0; if (step.Length > 0) steps++; }
                if (step.Length == 0) continue;
                if (Lesson.Resting)
                {
                    // a show between two steps: let it play for a moment, then leave it like an impatient player
                    if (restSince <= 0) restSince = now;
                    if (now - restSince > 2.5f)
                    {
                        restSince = now;
                        var piece = SetPiece.Current;
                        if (piece == null) shell.CloseTopModal(); else if (!piece.Finished) piece.Skip(); else piece.Close();
                    }
                    continue;
                }
                restSince = 0;
                if (!Lesson.Showing || now - upSince < 0.7f) { if (now - upSince > 30 && tries++ == 0) report("FAIL lesson " + step + ": nothing to do for 30 s"); if (now - upSince > 45) { Lesson.DoIt(); helped++; } continue; }
                if (seen.Add(step))
                {
                    if (onStep != null) yield return onStep(step);
                    if (stopAt == step) break;
                    if (Lesson.StepId != step) continue;
                }
                if (now - actedAt < 0.8f) continue;
                var s = Lesson.Step;
                if (s == null) continue;
                if (s.On == LessonPlace.Card)
                {
                    actedAt = now;
                    if (!Press(shell.Root.Q("name-ok"))) report("FAIL lesson " + step + ": no OK button");
                    continue;
                }
                if (s.Targets == null || s.Clock == LessonClock.Runs || step == "done") continue;   // a wait
                if (Lesson.Hits.Count == 0) continue;
                if (s.Leave.Length > 0)
                {
                    // a step that asks for nothing more: its own button goes on
                    actedAt = now;
                    if (!Press(Lesson.Ui.Layer.Q("lesson-help")) && tries++ > 6) { report("FAIL lesson " + step + ": no way on"); Lesson.DoIt(); }
                    continue;
                }

                actedAt = now;
                if (tries++ >= 6)
                {
                    report("FAIL lesson " + step + ": six taps changed nothing, helped along");
                    helped++;
                    Lesson.DoIt();
                    continue;
                }
                var c = Lesson.Context;
                var hands = s.Hands != null ? s.Hands(c) : s.Targets(c);
                LessonTargets.Hit hit;
                if (hands.Length == 0 || !LessonTargets.Find(shell, hands[Mathf.Min(hands.Length - 1, hands.Length == 3 ? 1 : 0)], out hit)) hit = Lesson.Hits[0];
                LessonTargets.Hit go;   // a face and "Start": the face is chosen already
                if (step == "pick_research" && tries % 2 == 0 && LessonTargets.Find(shell, "res-start", out go)) hit = go;
                if (tries == 1)
                {
                    if (!Reachable(shell, hit)) report("FAIL lesson " + step + ": \"" + hit.Name + "\" is covered");
                    if (s.Lock && !Blocked(shell)) report("FAIL lesson " + step + ": the rest of the screen takes taps");
                }
                if (how == How.Drag && s.Gesture == Gesture.Drag && Lesson.Hits.Count > 1 && tries <= 2)
                {
                    yield return Drag(shell, Lesson.Hits[0].World.center, Lesson.Hits[1].World.center);
                    yield return Wait(0.5f);
                    if (Lesson.StepId == step && Lesson.Step == s) { if (tries == 2) report("FAIL lesson " + step + ": the drag did not place it"); }
                    else report("PASS lesson " + step + ": placed by a drag");
                    continue;
                }
                if (hit.Element != null && hit.Name != "body-thicker") Press(hit.Element);   // a stepper listens to the finger, not to a click
                else yield return Drag(shell, hit.World.center, hit.World.center);
            }
            SetPiece.SmokeAllow = allow;
            if (stopAt != null && Lesson.Active) yield break;
            foreach (var p in Lesson.Problems) report("FAIL lesson " + p);
            float took = Time.unscaledTime - from;
            var g = Session.G;
            int built = 0;
            foreach (var p in g.S.Products) if (p.Owner < 0) built++;
            report((!Lesson.Active && built >= 2 ? "PASS" : "FAIL") + " lesson by " + (how == How.Tap ? "taps" : "drags") + ": " + steps + " steps in " + took.ToString("0")
                + " s, helped " + helped + "x, " + built + " phones, week " + g.S.Week + (Lesson.Active ? ", stuck at " + Lesson.StepId : ""));
        }

        private static IEnumerator Wait(float s)
        {
            float t = Time.unscaledTime + s;
            while (Time.unscaledTime < t) yield return null;
        }

        /// <summary>A touch at the middle of the target lands in it, not on the lesson or on something over it.</summary>
        private static bool Reachable(Shell shell, LessonTargets.Hit hit)
        {
            var p = shell.Root.panel.Pick(hit.World.center);
            if (p == null) return false;
            return hit.Element == null ? !Lesson.Ui.Layer.Contains(p) : p == hit.Element || hit.Element.Contains(p) || p.Contains(hit.Element);
        }

        /// <summary>A few places away from the lit things must belong to the lesson.</summary>
        private static bool Blocked(Shell shell)
        {
            var safe = Layout.Safe;
            for (int x = 1; x < 6; x++)
                for (int y = 1; y < 4; y++)
                {
                    var at = new Vector2(safe.xMin + safe.width * x / 6f, safe.yMin + safe.height * y / 4f);
                    bool lit = false;
                    foreach (var h in Lesson.Hits) lit |= h.World.Contains(shell.Root.LocalToWorld(at));
                    if (lit) continue;
                    var p = shell.Root.panel.Pick(shell.Root.LocalToWorld(at));
                    if (p != null && !Lesson.Ui.Layer.Contains(p)) return false;
                }
            return true;
        }

        /// <summary>A tap: a Button through its submit path, anything else with a click.</summary>
        private static bool Press(VisualElement e)
        {
            if (e == null || e.panel == null) return false;
            if (e is Button) { using (var ev = NavigationSubmitEvent.GetPooled()) { ev.target = e; e.SendEvent(ev); } }
            else using (var ev = ClickEvent.GetPooled()) { ev.target = e; e.SendEvent(ev); }
            return true;
        }

        /// <summary>A finger that goes down, moves over ten frames and goes up.</summary>
        private static IEnumerator Drag(Shell shell, Vector2 from, Vector2 to)
        {
            Send(shell, EventType.MouseDown, from, Vector2.zero);
            yield return null;
            var last = from;
            for (int i = 1; i <= 10 && from != to; i++)
            {
                var p = Vector2.Lerp(from, to, i / 10f);
                Send(shell, EventType.MouseDrag, p, p - last);
                last = p;
                yield return null;
            }
            Send(shell, EventType.MouseUp, to, Vector2.zero);
            yield return null;
        }

        private static void Send(Shell shell, EventType type, Vector2 at, Vector2 delta)
        {
            var panel = shell.Root.panel;
            var target = (panel.GetCapturingElement(PointerId.mousePointerId) as VisualElement) ?? panel.Pick(at);
            if (target == null) return;
            var e = new Event { type = type, mousePosition = at, delta = delta, button = 0, clickCount = 1 };
            if (type == EventType.MouseDown) using (var ev = PointerDownEvent.GetPooled(e)) { ev.target = target; target.SendEvent(ev); }
            else if (type == EventType.MouseUp) using (var ev = PointerUpEvent.GetPooled(e)) { ev.target = target; target.SendEvent(ev); }
            else using (var ev = PointerMoveEvent.GetPooled(e)) { ev.target = target; target.SendEvent(ev); }
        }
    }
}
