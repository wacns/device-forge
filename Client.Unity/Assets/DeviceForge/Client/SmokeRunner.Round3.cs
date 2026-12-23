using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
    /// The scripted run's parts for the picture-first round: the whole lesson by taps with a shot of every step (and its first
    /// step by a drag), the title and the shelf, every card, the cards of a review turned one by one, a first trophy, and the
    /// ending in both pictures.
    /// </summary>
    public sealed partial class SmokeRunner
    {
        private static float RunLimit { get { return Application.isMobilePlatform ? 900 : 345; } }   // seconds: under six minutes here; the simulated phone draws much slower

        /// <summary>True when the run has used up its time: the rest of a long part is left out, and the run says so.</summary>
        private bool Late(string part)
        {
            if (Time.realtimeSinceStartup - _from < RunLimit) return false;
            Check(false, part + ": left out, the run took too long");
            return true;
        }

        /// <summary>Runs a part with everything it waits for. One that throws ends there, not the whole run (Unity drops a coroutine whose inner one threw).</summary>
        private static IEnumerator Guarded(IEnumerator run)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(run);
            while (stack.Count > 0)
            {
                bool more;
                try { more = stack.Peek().MoveNext(); }
                catch (Exception e) { Debug.LogException(e); yield break; }
                if (!more) { stack.Pop(); continue; }
                var inner = stack.Peek().Current as IEnumerator;
                if (inner != null && !(inner is CustomYieldInstruction)) stack.Push(inner);
                else yield return stack.Peek().Current;
            }
        }

        // ---------------------------------------------------------------- the lesson

        private IEnumerator LessonPart(Shell shell)
        {
            CloseAll(shell);
            LessonDriver.NewGame(7);
            shell.Show(ScreenId.Bench);
            shell.RefreshAll();
            Check(Session.G.TutorialOn && !shell.ModalOpen && shell.Current == ScreenId.Bench, "lesson: the first start is the bench, without a form");
            yield return LessonDriver.Play(LessonDriver.How.Tap, _checks.Add, id => Shot("lesson_" + id), 200);
            CloseAll(shell);
            yield return Wait(0.4f);
            yield return Shot("lesson_after");
            foreach (var need in new[] { TutorialStep.PowerOn, TutorialStep.ReadReview, TutorialStep.SpendPoints, TutorialStep.Restock, TutorialStep.FirstHire })
                Check(Session.G.TutorialStepDone(need), "lesson: " + need + " is done");

            // the first step again, by a drag (a first-time card may have opened meanwhile)
            for (int i = 0; i < 5 && shell.ModalOpen; i++) { CloseAll(shell); yield return Wait(0.3f); }
            LessonDriver.NewGame(8);
            shell.Show(ScreenId.Bench);
            shell.RefreshAll();
            yield return LessonDriver.Play(LessonDriver.How.Drag, _checks.Add, null, 25, "pick_body");
            Check(Session.G.TutorialStepDone(TutorialStep.FillSocket), "lesson: the first part goes in by a drag");
            Lesson.SkipNow();
            Check(!Session.G.TutorialOn, "lesson: Skip ends it");
            yield return Wait(0.4f);
            CloseAll(shell);
        }

        // ---------------------------------------------------------------- set pieces that wait for the player

        /// <summary>The dark phone is on screen: press its key, shoot the good news, then the tune.</summary>
        private IEnumerator PowerPart(Shell shell)
        {
            var st = SetPiece.Current;
            Check(st != null && Press(st.Root.Q("power-key")), "power-on: the key can be pressed");
            yield return Wait(3.4f);
            yield return Shot("setpiece_poweron");
            yield return ChimePart(shell);
        }

        /// <summary>The three cards lie face down: turn them, last one first.</summary>
        private IEnumerator CardsTurned(Shell shell)
        {
            var st = SetPiece.Current;
            if (st == null) { Check(false, "review: the cards are on screen"); yield break; }
            for (int i = 2; i >= 0; i--)
            {
                Check(Press(st.Root.Q("review-card-" + i)), "review: card " + i + " turns");
                yield return Wait(0.45f);
                if (i == 1) yield return Shot("setpiece_review_turning");
            }
            yield return Wait(3.6f);
            Check(st.Finished, "review: the ring and the tip came after the third card");
            yield return Shot("setpiece_review_reveal");
        }

        /// <summary>The same awards as if the player's phone had won the first one, and it was his first trophy.</summary>
        private IEnumerator FirstTrophyPart(Shell shell, Product p)
        {
            var g = Session.G;
            if (g.LastAwards.Count == 0) yield break;
            var a = g.LastAwards[0];
            var winner = a.Winner;
            var noms = new List<Product>(a.Nominees);
            var trophies = new List<string>(g.S.Trophies);
            a.Winner = p;
            if (!a.Nominees.Contains(p)) a.Nominees[a.Nominees.Count - 1] = p;
            foreach (var o in g.LastAwards) if (o != a && o.Winner.Owner < 0) o.Winner = winner;
            g.S.Trophies.Clear();
            g.S.Trophies.Add(a.Award);
            yield return Piece(shell, "firsttrophy", "setpiece_exponight_won", () => ExpoNight.Play(shell), 6.0f, false, 0, 0, () => ExpoRest("setpiece_first_trophy"));
            a.Winner = winner;
            a.Nominees.Clear(); a.Nominees.AddRange(noms);
            g.S.Trophies.Clear(); g.S.Trophies.AddRange(trophies);
        }

        // ---------------------------------------------------------------- every card

        private IEnumerator CardsPart(Shell shell, Product p)
        {
            var g = Session.G;
            var spawn = typeof(Game).GetMethod("Spawn", BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(DilemmaType), typeof(int) }, null);
            if (spawn == null || Flows.OpenDilemma == null) { Check(false, "cards: the game can deal one"); yield break; }
            var keep = new List<Dilemma>(g.S.Dilemmas);
            int last = g.S.LastDilemmaWeek, shown = 0;
            foreach (var c in Cards.All)
            {
                if (Late("cards")) break;
                CloseAll(shell);
                g.S.Dilemmas.Clear();
                spawn.Invoke(g, new object[] { c.Type, c.Type == DilemmaType.JobOffer ? -1 : p.Id });
                g.Events.Clear();
                if (g.S.Dilemmas.Count == 0) { Check(false, "card " + c.Type + ": dealt"); continue; }
                Flows.OpenDilemma(shell, g.S.Dilemmas[0].Id);
                yield return Wait(0.5f);
                bool open = shell.ModalOpen;
                if (open) shown++; else Check(false, "card " + c.Type + ": opened");
                yield return Shot("card_" + c.Type.ToString().ToLowerInvariant());
                if (!open || c.Type != DilemmaType.RadioJingle) continue;
                // one choice all the way: the last one is always free
                VisualElement choice = null;
                shell.TopModal.Query().ForEach(e => { if (e.name != null && e.name.StartsWith("card-choice-", StringComparison.Ordinal)) choice = e; });
                Press(choice);
                yield return Wait(0.35f);
                yield return Shot("card_chosen");
                Check(Press(choice?.Q("card-decide")), "cards: a choice can be made");
                yield return Wait(1.1f);
                Check(shell.TopModal?.Q("card-outcome") != null && g.S.Dilemmas.Count == 0, "cards: it says what came of it");
                yield return Shot("card_outcome");
            }
            CloseAll(shell);
            Flows.HandleEvents(shell, new List<GameEvent> { new GameEvent(EventKind.CardFollowUp, "The bus driver told everybody. Your phones are the talk of the town.", p.Id) { Id = (int)DilemmaType.LostPhone } });
            yield return Wait(0.9f);
            if (shell.ModalOpen) yield return Shot("card_followup"); else Check(false, "cards: a past choice comes back");
            CloseAll(shell);
            g.S.Dilemmas.Clear();
            g.S.Dilemmas.AddRange(keep);
            g.S.LastDilemmaWeek = last;
            Session.Changed();
            Check(shown == Cards.All.Length, "cards: " + shown + " of " + Cards.All.Length + " were shown");
        }

        // ---------------------------------------------------------------- the other rooms, a full Home, the asking table

        /// <summary>Home in every facility, Home with two events and the Expo waiting, Deals with "Ask more" open. The game is put back afterwards.</summary>
        private IEnumerator RoomsPart(Shell shell, Product p)
        {
            var g = Session.G;
            if (Late("rooms")) yield break;
            int facility = g.S.Facility, last = g.S.LastDilemmaWeek, nextId = g.S.NextId;
            bool expo = g.S.ExpoInviteOpen;
            var cards = new List<Dilemma>(g.S.Dilemmas);
            var offers = new List<Offer>(g.S.Offers);
            try
            {
                for (int f = 1; f <= Defs.Facilities.Length; f++)
                {
                    if (f == facility) continue;
                    CloseAll(shell);
                    g.S.Facility = f;
                    shell.Show(ScreenId.Bench);
                    shell.Show(ScreenId.Home);
                    shell.RefreshAll();
                    yield return Wait(0.9f);
                    yield return Shot("state_home_facility" + f);
                }
                g.S.Facility = facility;

                g.S.Dilemmas.Clear();
                foreach (var t in new[] { DilemmaType.RadioJingle, DilemmaType.CellSale })
                    g.S.Dilemmas.Add(new Dilemma { Id = g.S.NextId++, Type = (int)t, ProductId = p.Id, CreatedWeek = g.S.Week, Deadline = g.S.Week + 2, Scale = 1 });
                g.S.ExpoInviteOpen = true;
                shell.Show(ScreenId.Bench);
                shell.Show(ScreenId.Home);
                shell.RefreshAll();
                yield return Wait(0.9f);
                CloseAll(shell);
                yield return Shot("state_home_busy");

                g.S.Offers.Clear();
                var o = new Offer
                {
                    Id = g.S.NextId++, Type = (int)OfferType.BulkOrder, Counterparty = "Metro Mobile", ProductId = p.Id, Temperament = 1, CreatedWeek = g.S.Week, Units = 2000,
                    Opening = Math.Round(p.Price * 0.6), Deadline = g.S.Week + 6, Why = "Their shop heard about your " + p.Name + ".",
                };
                o.Reservation = o.Opening * 1.16;
                o.LastCounter = o.Opening;
                g.S.Offers.Add(o);
                Screens.OffersScreen.Focus(shell, o.Id);
                shell.RefreshAll();
                yield return Wait(0.8f);
                bool asked = Press(shell.Content.Q("deal-ask"));
                yield return Wait(0.6f);
                Check(asked && shell.Content.Q("deal-ask-panel") != null, "deals: Ask more opens its panel");
                yield return Shot("state_offers_ask");
            }
            finally
            {
                g.S.Facility = facility; g.S.ExpoInviteOpen = expo; g.S.LastDilemmaWeek = last; g.S.NextId = nextId;
                g.S.Dilemmas.Clear(); g.S.Dilemmas.AddRange(cards);
                g.S.Offers.Clear(); g.S.Offers.AddRange(offers);
            }
            CloseAll(shell);
            shell.Show(ScreenId.Home);
            shell.RefreshAll();
            yield return Wait(0.3f);
        }

        // ---------------------------------------------------------------- title and shelf

        private IEnumerator TitlePart(Shell shell)
        {
            ShelfStore.Put(Session.G);
            shell.Show(ScreenId.Home);
            TitleScreen.Open(shell, () => { });
            yield return Wait(0.8f);
            yield return Shot("title");
            var go = shell.TopModal?.Q("title-continue");
            Check(TitleScreen.IsOpen && go != null && go.worldBound.width > 1 && shell.TopModal.Q("title-new") != null, "title: Continue and New company are there");
            TitleScreen.OpenShelf(shell);
            yield return Wait(0.6f);
            yield return Shot("title_shelf");
            shell.CloseTopModal();
            if (go != null) Press(go);
            yield return Wait(0.3f);
            if (TitleScreen.IsOpen) { Check(false, "title: Continue closes it"); TitleScreen.Close(shell); }
        }

        // ---------------------------------------------------------------- the ending

        /// <summary>Plays the company on to the end of 2002 with a new phone every half year, then the ending: keep playing, the quiet picture, the story, a new company.</summary>
        private IEnumerator EndingPart(Shell shell)
        {
            var g = Session.G;
            shell.Show(ScreenId.Home);
            int guard = 0, lastStart = g.S.Week - 20;
            while (!g.EraEndDue && !g.S.Bankrupt && guard++ < 130)
            {
                PlayWeek(g, ref lastStart);
                Session.Step();
                CloseAll(shell);
                if (guard % 5 == 0) yield return null;
            }
            Check(g.EraEndDue, "ending: 2002 ends with it (week " + g.S.Week + ", " + g.Summary().Launches + " phones)");
            if (!g.EraEndDue) yield break;
            yield return Piece(shell, "ending", "ending_shelf", () => Ending.Play(shell, true), 2.6f, false, 0, 4.6f);
            Check(!g.EraEndDue && g.S.EraEnd == EraEndState.NotYet, "ending: leaving the page goes on to the next chapter");
            Check(ShelfStore.Load().Entries.Count > 0, "ending: the best phone is on the shelf");
            int week = g.S.Week;
            Session.Step();
            CloseAll(shell);
            Check(g.S.Week == week + 1, "ending: the game goes on in 2003");
            yield return Piece(shell, "ending2", "ending_quiet", () => Ending.Play(shell, false), 0.8f, true, 0, 0, () => EndingRest(shell));
        }

        private IEnumerator EndingRest(Shell shell)
        {
            var st = SetPiece.Current;
            if (st == null) yield break;
            Check(Press(st.Root.Q("ending-story")), "ending: Our story opens");
            yield return Wait(0.6f);
            yield return Shot("ending_story");
            shell.CloseTopModal();
            yield return Wait(0.2f);
            Check(Press(st.Root.Q("ending-new")), "ending: New company opens its form");
            yield return Wait(0.6f);
            Check(shell.TopModal != null && shell.TopModal.Q("company-form") != null, "ending: the form is over the page");
            shell.CloseTopModal();
            yield return Wait(0.2f);
        }

        /// <summary>One week of a careful company: money enough, shelves full, research busy, a better phone every 26 weeks.</summary>
        private static void PlayWeek(Game g, ref int lastStart)
        {
            string err;
            g.S.Cash = Math.Max(g.S.Cash, 4_000_000);
            Product newest = null;
            bool building = false;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0) continue;
                newest = p;
                if (p.LaunchWeek >= 0) { if (g.S.Week - p.LaunchWeek < 60) Restock(g, p); continue; }
                building = true;
                if (p.Stage != (int)ProductStage.Ready || p.LaunchCommitted) continue;
                var advice = g.FirstLaunchAdvice(p.Id);
                g.OrderBatch(p.Id, Math.Max(10000, advice.Batch), false, out err);
                g.CommitLaunch(p.Id, advice.Price, 1, 4000, out err);
            }
            foreach (var line in new[] { LineId.Battery, LineId.Screen, LineId.Chip, LineId.Network }) { var team = g.SuggestTeam(line, 1); if (team.Count > 0) g.StartBreakthrough(line, team, out err); }
            if (building || newest == null || newest.Design == null || g.S.Week - lastStart < 26) return;
            var d = g.Duplicate(newest.Design.Id);
            if (d == null) return;
            var keep = d.Clone();
            foreach (var line in new[] { LineId.Battery, LineId.Screen, LineId.Chip, LineId.Network }) if (g.BestGen(line) > d.Gen(line)) g.SetGen(d, line, g.BestGen(line), out err);
            if (!g.Evaluate(d).Legal) CopyDesign(keep, d);
            d.ShellColor = (newest.Design.ShellColor + 3) % 12;
            if (g.StartPrototype(d.Id, out err) != null) lastStart = g.S.Week; else lastStart = g.S.Week - 20;
        }
    }
}
