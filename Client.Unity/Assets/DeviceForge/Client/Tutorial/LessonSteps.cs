using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Screens;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>Where a step happens. Either = on its screen or on the sheet it opens. Card = the lesson's own card.</summary>
    internal enum LessonPlace { Screen, Sheet, Either, Piece, Card }

    /// <summary>Stopped, run by the lesson (WeekSeconds a week), or left to the player.</summary>
    internal enum LessonClock { Stopped, Runs, Free }

    /// <summary>What a step can see and use.</summary>
    internal sealed class LessonContext
    {
        public Shell Shell;
        public Game G;
        public TutorialStatus Now;
        /// <summary>The first phone: its design and (once built) its product. Next: the design that follows it.</summary>
        public Design D, Next;
        public Product P;
        /// <summary>Names of everything tapped since the step began, and the innermost name of the last tap.</summary>
        public readonly HashSet<string> Taps = new HashSet<string>();
        public string Last = "";
        /// <summary>Weeks the lesson ran in this step; N: a step's own small number (set piece seen, offers at the start).</summary>
        public int Weeks, N;
        public float Since, T, HopAt;
        /// <summary>Seconds since the last touch; and in a step that leaves the player free: he waits, or pressed play on a clock that stands. Say it again.</summary>
        public float Idle;
        public bool Nudge;

        public void Bind(Game g)
        {
            G = g;
            Now = g.Tutorial();
            D = null; P = null; Next = null;
            foreach (var d in g.S.Designs) if (d.Owner < 0) { D = d; break; }
            foreach (var p in g.S.Products) if (p.Owner < 0) { P = p; break; }
            if (P != null && P.Design != null) Next = g.SuccessorOnBench(P.Design.Id);
        }

        public void Fresh() { Taps.Clear(); Last = ""; Weeks = 0; N = 0; HopAt = 0; T = 0; }

        public bool Did(TutorialStep s) { return G.TutorialStepDone(s); }
        public bool Tapped(string name) { return Taps.Contains(name); }
        public bool TappedAny(params string[] names) { foreach (var n in names) if (Taps.Contains(n)) return true; return false; }
        public bool At(ScreenId s) { return Shell.Current == s; }
        public int Built { get { int n = 0; foreach (var p in G.S.Products) if (p.Owner < 0) n++; return n; } }
        public int Battery { get { return G.S.Tiers[(int)TrackId.Cells]; } }
    }

    /// <summary>One step as data. Every delegate reads the game fresh.</summary>
    internal sealed class LessonStep
    {
        public string Id;
        /// <summary>What Pip says (at most 12 words) and his pose; the Func versions win when set.</summary>
        public string Line = "", Pose = "pip_point";
        public Func<LessonContext, string> SayFor, PoseOf;
        public LessonPlace On = LessonPlace.Screen;
        public ScreenId? Screen;
        public LessonClock Clock = LessonClock.Stopped;
        public float WeekSeconds = 0.8f;
        public int MaxWeeks = 20;
        /// <summary>Lock: only the lit things take input. Dim: darken the rest. Quiet: no stamp at the end.</summary>
        public bool Lock = true, Dim = true, Quiet;
        public Gesture Gesture = Gesture.Tap;
        /// <summary>The hand shows only after this many seconds without a touch (0: at once).</summary>
        public float HandAfterIdle;
        /// <summary>For a step without Lock: where it is done. On any other screen its rail button is lit, with a short line.</summary>
        public ScreenId? Back;
        public string BackLine = "";
        /// <summary>Things to look at, not to touch: lit as well.</summary>
        public Func<LessonContext, string[]> Show;
        /// <summary>Where on a target the fingertip goes (0 to 1), so the hand does not cover its number. Null: the middle.</summary>
        public Func<string, Vector2> HandAt;
        /// <summary>False: the step does not apply now and is left out (it may come later).</summary>
        public Func<LessonContext, bool> When;
        public Func<LessonContext, bool> Done;
        /// <summary>Element names to light ("a|b" = the first one found). Null: a wait. Empty: the step is playing its own show.</summary>
        public Func<LessonContext, string[]> Targets;
        /// <summary>Where the hand goes, when not to every target.</summary>
        public Func<LessonContext, string[]> Hands;
        /// <summary>Ensure opens the sheet, set piece or card of the step when it is not there (also after a restart).</summary>
        public Action<LessonContext> Enter, Ensure, Exit;
        /// <summary>Called with every element name on the way up from a tapped element.</summary>
        public Action<LessonContext, string> Tapped;
        /// <summary>The step done with the game's own verb: for Pip's help button.</summary>
        public Action<LessonContext> Act;
        public string ActLabel = "Do it for me";

        public string LineFor(LessonContext c) { return SayFor != null ? SayFor(c) : Line; }
        public string PoseFor(LessonContext c) { return PoseOf != null ? PoseOf(c) : Pose; }
    }

    /// <summary>The lesson's script: docs/VISUAL.md §4.2, in order.</summary>
    internal static class LessonSteps
    {
        private static readonly string[] Tags = { "price-low", "price-mid", "price-high" };
        private static readonly string[] Crates = { "batch-0", "batch-1", "batch-2" };
        private static readonly string[] Cards = { "review-card-0", "review-card-1", "review-card-2" };
        private static readonly string[] Nothing = new string[0];

        private static string[] Names(params string[] n) { return n; }

        private static void Refused(string what, string why) { Debug.LogWarning("[Lesson] " + what + " refused: " + why); }

        private static double Price(LessonContext c)
        {
            return Lesson.ChosenPrice > 0 ? Lesson.ChosenPrice : c.G.FirstLaunchAdvice(c.P.Id).Price;
        }

        private static void Order(LessonContext c)
        {
            string why;
            int n = Lesson.ChosenBatch > 0 ? Lesson.ChosenBatch : Lesson.Crates(c.G, c.P.Id)[1];
            if (!c.G.OrderBatch(c.P.Id, n, false, out why) && !c.G.OrderBatch(c.P.Id, Defs.MinBatch, false, out why)) Refused("order", why);
        }

        private static void Launch(LessonContext c)
        {
            string why;
            var a = c.G.FirstLaunchAdvice(c.P.Id);
            if (!c.G.CommitLaunch(c.P.Id, Price(c), a.Venue, a.Marketing, out why) && !c.G.CommitLaunch(c.P.Id, Price(c), 0, 0, out why)) Refused("launch", why);
        }

        private static void Build(LessonContext c, Design d)
        {
            string why;
            if (d != null && c.G.StartPrototype(d.Id, out why) == null) Refused("build", why);
        }

        private static void TapPrice(LessonContext c, string name)
        {
            int i = Array.IndexOf(Tags, name);
            if (i >= 0) Lesson.ChosenPrice = Lesson.PriceTags(c.G, c.P.Id)[i];
        }

        private static void TapCrate(LessonContext c, string name)
        {
            int i = Array.IndexOf(Crates, name);
            if (i >= 0) Lesson.ChosenBatch = Lesson.Crates(c.G, c.P.Id)[i];
        }

        // first the tags or crates, then the button too (with the choice still open)
        private static string[] PriceTargets(LessonContext c) { return c.TappedAny(Tags) ? Names("price-ok", Tags[0], Tags[1], Tags[2]) : Tags; }
        private static string[] PriceHands(LessonContext c) { return c.TappedAny(Tags) ? Names("price-ok") : Tags; }
        private static string[] OrderTargets(LessonContext c) { return c.TappedAny(Crates) ? Names("order-commit", Crates[0], Crates[1], Crates[2], "order-pay") : Crates; }
        private static string[] OrderHands(LessonContext c) { return Names(c.TappedAny(Crates) ? "order-commit" : Crates[1]); }

        // a card's number is in the middle: tap beside it
        private static Vector2 BesideNumber(string name) { return name.StartsWith("batch-") || Array.IndexOf(Tags, name) >= 0 ? new Vector2(0.78f, 0.34f) : new Vector2(0.5f, 0.5f); }

        /// <summary>The crowd and its coins: the board's panel under the tags.</summary>
        private static string[] PriceShow(LessonContext c)
        {
            var root = c.Shell.TopModal;
            if (root == null) return Nothing;
            if (root.Q("price-crowd") == null)
            {
                var head = root.Q(Tags[0])?.parent;
                var board = head?.parent;
                int i = board != null ? board.IndexOf(head) + 1 : 0;
                if (i > 0 && i < board.childCount && string.IsNullOrEmpty(board[i].name)) board[i].name = "price-crowd";
            }
            return Names("price-crowd");
        }

        /// <summary>The shelf bar is amber or red by now (as on the Home card), so "low" is what the player sees.</summary>
        private static bool LooksLow(LessonContext c) { return c.P.Stock <= 0 || c.G.WeeksOfStock(c.P) < c.G.LeadTime(10000, false) + 2; }

        private static string RestockLine(LessonContext c)
        {
            if (LooksLow(c)) return "Boxes are running low! Go to Products.";
            return c.G.WeeksOfStock(c.P).ToString("0") + " weeks left. New boxes take " + c.G.LeadTime(10000, false) + ". Order early!";
        }

        private static bool LowOnBoxes(LessonContext c)
        {
            if (c.Did(TutorialStep.Restock)) return true;
            if (c.Now.Step == TutorialStep.Restock && !c.Now.Wait) return true;
            return c.P.Weekly.Count > 0 && c.P.Batches.Count == 0 && c.G.WeeksOfStock(c.P) < c.G.LeadTime(10000, false) + 2;
        }

        private static string[] ReviewTargets(LessonContext c)
        {
            c.N = 1;   // the piece is on screen: if it closes now, the step is over
            foreach (var card in Cards) if (!c.Tapped(card)) return Names(card);
            return Nothing;
        }

        private static string ReviewPose(LessonContext c)
        {
            foreach (var card in Cards) if (!c.Tapped(card)) return "pip_worried";
            double r = c.P.Review.R;
            return r >= 7 ? "pip_cheer" : r >= 5 ? "pip_happy" : "pip_sad";
        }

        public static LessonStep[] Build()
        {
            return new[]
            {
                new LessonStep
                {
                    Id = "place_radio", Screen = ScreenId.Bench, Gesture = Gesture.Drag, Line = "This phone needs a radio. Drag it in.", Pose = "pip_point",
                    When = c => c.P == null,
                    Done = c => c.Did(TutorialStep.FillSocket),
                    Enter = c => { if (c.D != null) Session.SelectedDesignId = c.D.Id; },
                    Targets = c => Names("part-radio", "board-socket|bench-board"),
                    Act = c => c.G.PlaceFirstPart(c.D.Id), ActLabel = "Put it in",
                },
                new LessonStep
                {
                    Id = "pick_body", Screen = ScreenId.Bench, Line = "Big screen, or longer talk? You choose.", Pose = "pip_think",
                    When = c => c.P == null,
                    Done = c => c.Did(TutorialStep.PickBody),
                    Targets = c => Names("choice-0", "choice-1", "choice-colors"),
                    Hands = c => Names("choice-0", "choice-1"),
                    Act = c => c.G.ChooseFirstPhone(c.D.Id, 0), ActLabel = "Big screen",
                },
                new LessonStep
                {
                    Id = "build_it", Screen = ScreenId.Bench, On = LessonPlace.Either, Line = "Looks good! Let's build it.", Pose = "pip_happy",
                    Done = c => c.P != null,
                    Targets = c => Names(c.Shell.ModalOpen ? "build-commit" : "bench-build"),
                    Act = c => Build(c, c.D), ActLabel = "Build it",
                },
                new LessonStep
                {
                    Id = "go_research", Line = "While they build, let's invent something.", Pose = "pip_point",
                    Done = c => c.Did(TutorialStep.StartResearch) || c.At(ScreenId.Research),
                    Targets = c => Names("rail-Research"),
                    Act = c => c.Shell.Show(ScreenId.Research), ActLabel = "Go there",
                },
                new LessonStep
                {
                    Id = "pick_research", Screen = ScreenId.Research, On = LessonPlace.Either, Line = "A better battery! Tap it, then Start.", Pose = "pip_wow",
                    Done = c => c.Did(TutorialStep.StartResearch),
                    Targets = c => Names(c.Tapped("res-Cells") ? "res-start|drawer-start|preview-start|res-Cells" : "res-Cells"),
                    Act = c => { string why; if (!c.G.StartResearch(TrackId.Cells, out why)) Refused("research", why); }, ActLabel = "Start it",
                },
                new LessonStep
                {
                    Id = "wait_proto", Screen = ScreenId.Home, Line = "They're building. Watch the calendar fly!", Pose = "pip_work",
                    When = c => c.P != null,
                    Done = c => c.P.Stage != (int)ProductStage.Prototyping,
                    Clock = LessonClock.Runs, WeekSeconds = 0.8f,
                },
                new LessonStep
                {
                    Id = "power_on", On = LessonPlace.Piece, Line = "Moment of truth. Press the power button.",
                    SayFor = c => c.Tapped("power-key") ? "" : "Moment of truth. Press the power button.",
                    PoseOf = c => c.Tapped("power-key") ? "" : "pip_wow",
                    When = c => c.P != null && c.P.LaunchWeek < 0,
                    Done = c => c.Did(TutorialStep.PowerOn) || (c.N > 0 && !SetPiece.IsOpen),
                    Ensure = c => { if (!PowerOn.Play(c.Shell, c.P.Id)) c.G.MarkTutorial(TutorialStep.PowerOn); },
                    Targets = c => { c.N = 1; return c.Tapped("power-key") ? Nothing : Names("power-key"); },
                    Exit = c => c.G.MarkTutorial(TutorialStep.PowerOn),
                    Act = c => c.G.MarkTutorial(TutorialStep.PowerOn), ActLabel = "Switch it on",
                },
                new LessonStep
                {
                    Id = "name_company", On = LessonPlace.Card, Line = "It works! What is our company called?", Pose = "pip_cheer", Gesture = Gesture.None,
                    Done = c => false,   // its button ends it
                    Ensure = c => Lesson.Ui.NameCard(c.G.S.CompanyName, c.G.S.CompanyColor, (name, color) =>
                    {
                        c.G.RenameCompany(name);
                        c.G.SetCompanyColor(color);
                        Session.Changed();
                        Lesson.Complete("name_company");
                    }),
                    Exit = c => { if (SetPiece.IsOpen) SetPiece.Current.Close(); },
                },
                new LessonStep
                {
                    Id = "set_price", On = LessonPlace.Sheet, Line = "Pick a price. Watch the crowd change.", Pose = "pip_think",
                    When = c => c.P != null,
                    Done = c => c.P.LaunchCommitted || c.P.LaunchWeek >= 0 || c.Tapped("price-ok"),
                    Ensure = c => Flows.OpenLaunch?.Invoke(c.Shell, c.P.Id),
                    Tapped = TapPrice, Targets = PriceTargets, Hands = PriceHands, Show = PriceShow, HandAt = BesideNumber,
                    Exit = c => { if (Lesson.ChosenPrice <= 0) Lesson.ChosenPrice = Price(c); },
                    ActLabel = "You pick", Act = c => Lesson.ChosenPrice = Price(c),
                },
                new LessonStep
                {
                    Id = "order_stock", On = LessonPlace.Sheet, Line = "How many shall we make? Medium is safe.", Pose = "pip_point",
                    When = c => c.P != null,
                    Done = c => c.P.Batches.Count > 0 || c.P.Stock > 0 || c.P.LaunchWeek >= 0,
                    Enter = c => Lesson.ChosenBatch = 0,
                    Ensure = c => Flows.OpenOrder?.Invoke(c.Shell, c.P.Id),
                    Tapped = TapCrate, Targets = OrderTargets, Hands = OrderHands, HandAt = BesideNumber,
                    Act = Order, ActLabel = "Order medium",
                },
                new LessonStep
                {
                    Id = "launch", On = LessonPlace.Sheet, Line = "Boxes are coming. Let's put on a show!", Pose = "pip_cheer",
                    When = c => c.P != null,
                    Done = c => c.P.LaunchCommitted || c.P.LaunchWeek >= 0,
                    Ensure = c => Flows.OpenLaunch?.Invoke(c.Shell, c.P.Id),
                    Targets = c => Names("launch-commit"),
                    Act = Launch, ActLabel = "Launch it",
                },
                new LessonStep
                {
                    Id = "wait_batch", Screen = ScreenId.Home, Line = "", Pose = "",
                    When = c => c.P != null && c.P.LaunchCommitted,
                    Done = c => c.P.LaunchWeek >= 0,
                    Clock = LessonClock.Runs, WeekSeconds = 0.75f,
                },
                new LessonStep
                {
                    Id = "press_play", Screen = ScreenId.Home, Line = "Press play. Time sells your phones.", Pose = "pip_point",
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = c => c.P.Weekly.Count >= 3 || Session.Speed > 0,
                    Enter = c => { if (Session.Speed != 0) Session.SetSpeed(0); },
                    Targets = c => Names("speed-play|speeds"),
                    Act = c => Session.SetSpeed(1), ActLabel = "Press it",
                },
                new LessonStep
                {
                    Id = "first_sales", Screen = ScreenId.Home, Line = "", Pose = "pip_happy",
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = c => c.P.Weekly.Count >= 3,
                    Clock = LessonClock.Runs, WeekSeconds = 1.5f, MaxWeeks = 5,
                },
                new LessonStep
                {
                    Id = "read_review", On = LessonPlace.Piece, Line = "The critics tried it. Turn the cards.", PoseOf = ReviewPose,
                    When = c => c.P != null && c.P.Review != null,
                    Done = c => c.Did(TutorialStep.ReadReview) || (c.N > 0 && !SetPiece.IsOpen),
                    Ensure = c => { if (!ReviewReveal.Play(c.Shell, c.P.Id)) c.G.MarkTutorial(TutorialStep.ReadReview); },
                    Targets = ReviewTargets,
                    Exit = c => c.G.MarkTutorial(TutorialStep.ReadReview),
                    Act = c => c.G.MarkTutorial(TutorialStep.ReadReview), ActLabel = "Next",
                },
                new LessonStep
                {
                    Id = "wait_low", Lock = false, Dim = false, Quiet = true, Gesture = Gesture.None,
                    SayFor = c => Lesson.PlayerPaused ? "Press play when you are ready." : c.T < 9 ? "Our boxes are selling. Keep an eye on them." : "",
                    PoseOf = c => Lesson.PlayerPaused || c.T < 9 ? "pip_happy" : "",
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = LowOnBoxes,
                    Targets = c => Names(Lesson.PlayerPaused ? "speed-play|speeds" : "home-stock"),
                    Clock = LessonClock.Runs, WeekSeconds = 1f, MaxWeeks = 26,
                },
                new LessonStep
                {
                    Id = "go_restock", Line = "New boxes take time. Order early!",
                    SayFor = RestockLine, PoseOf = c => LooksLow(c) ? "pip_worried" : "pip_point",
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = c => c.Did(TutorialStep.Restock) || c.P.Batches.Count > 0 || c.At(ScreenId.Products),
                    Targets = c => Names("rail-Products"),
                    Act = c => c.Shell.Show(ScreenId.Products), ActLabel = "Go there",
                },
                new LessonStep
                {
                    Id = "restock", Screen = ScreenId.Products, On = LessonPlace.Either, Line = "New boxes need four weeks. Order now.", Pose = "pip_point",
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = c => c.Did(TutorialStep.Restock) || c.P.Batches.Count > 0,
                    Enter = c => Lesson.ChosenBatch = 0,
                    Tapped = TapCrate, HandAt = BesideNumber,
                    Targets = c => c.Shell.ModalOpen ? OrderTargets(c) : Names("product-restock"),
                    Hands = c => c.Shell.ModalOpen ? OrderHands(c) : Names("product-restock"),
                    Act = Order, ActLabel = "Order medium",
                },
                new LessonStep
                {
                    Id = "wait_deal", Screen = ScreenId.Home, Line = "", Pose = "pip_happy", Quiet = true,
                    When = c => c.P != null && c.G.OnSale(c.P),
                    Done = c => c.G.OpenOffers() > 0 || c.G.S.Deals.Count > 0,
                    Enter = c => c.G.OpenLessonDeal(c.P.Id),
                    Clock = LessonClock.Runs, WeekSeconds = 0.8f, MaxWeeks = 6,
                },
                new LessonStep
                {
                    Id = "go_deal", Line = "The phone rings! Someone wants to buy lots.", Pose = "pip_wow",
                    When = c => c.G.OpenOffers() > 0,
                    Done = c => c.At(ScreenId.Offers),
                    Targets = c => Names("rail-Offers"),
                    Act = c => c.Shell.Show(ScreenId.Offers), ActLabel = "Pick up",
                },
                new LessonStep
                {
                    Id = "answer_deal", On = LessonPlace.Either, Lock = false, Line = "Accept, or ask a little more. Hearts show patience.", Pose = "pip_think",
                    Back = ScreenId.Offers, BackLine = "They are still on the phone. Go back!",
                    When = c => c.G.OpenOffers() > 0,
                    Enter = c => { c.N = c.G.OpenOffers(); if (!c.At(ScreenId.Offers)) c.Shell.Show(ScreenId.Offers); },
                    Done = c => c.N > 0 && c.G.OpenOffers() < c.N,
                    Targets = c => Names("deal-accept", "deal-ask"),
                    Hands = c => c.Taps.Count > 0 ? Nothing : Names("deal-accept", "deal-ask"),
                },
                new LessonStep
                {
                    Id = "wait_battery", Screen = ScreenId.Home, Line = "Our new battery is nearly ready.", Pose = "pip_work",
                    When = c => c.Built < 2 && c.G.InProgress(TrackId.Cells),
                    Done = c => c.Battery >= 2,
                    Clock = LessonClock.Runs, WeekSeconds = 0.8f, MaxWeeks = 4,
                },
                new LessonStep
                {
                    Id = "next_phone", Line = "Time for phone two. Let's beat the first!", Pose = "pip_happy",
                    When = c => c.P != null,
                    Done = c => c.Built >= 2 || c.At(ScreenId.Bench),
                    Targets = c => Names("rail-Bench"),
                    Exit = c => { if (c.Built < 2) SuccessorFlow.Start(c.P.Id); },
                    Act = c => c.Shell.Show(ScreenId.Bench), ActLabel = "Go there",
                },
                new LessonStep
                {
                    Id = "improve_it", Screen = ScreenId.Bench, Pose = "pip_wow",
                    SayFor = c => c.Battery >= 2 ? "Put in your new battery. See it jump." : "Make it a bit thicker. More battery fits.",
                    When = c => c.Built < 2 && c.Next != null,
                    Enter = c => Session.SelectedDesignId = c.Next.Id,
                    Done = c => c.Built >= 2 || c.Next == null || c.Next.CellsTier >= 2 || (c.Battery < 2 && c.Next.T > c.P.Design.T),
                    Targets = c => Names(c.Battery >= 2 ? "part-battery" : "body-thicker"),
                    Act = c => { if (c.Battery >= 2) c.Next.CellsTier = c.Battery; else c.Next.T += 1; }, ActLabel = "Put it in",
                },
                new LessonStep
                {
                    Id = "build_next", Lock = false, Dim = false, HandAfterIdle = 8,
                    Line = "Change anything you like. Then build it.", Back = ScreenId.Bench, BackLine = "Back to the bench. Build phone two!",
                    SayFor = c => c.T < 12 || c.Nudge ? "Change anything you like. Then build it." : "",
                    PoseOf = c => c.T < 12 || c.Nudge ? "pip_think" : "",
                    When = c => c.Next != null || c.Built >= 2,
                    Done = c => c.Built >= 2,
                    Targets = c => Names("bench-build"),
                    Act = c => Build(c, c.Next), ActLabel = "Build it",
                },
                new LessonStep
                {
                    Id = "done", Screen = ScreenId.Home, Lock = false, Dim = false, Quiet = true, Gesture = Gesture.None,
                    Line = "You know the trade. Now surprise me!", Pose = "pip_cheer",
                    Enter = c =>
                    {
                        if (!c.At(ScreenId.Home)) c.Shell.Show(ScreenId.Home);
                        Reward.Confetti();
                        Sfx.Fanfare();
                    },
                    Done = c => c.T > 4 || c.Taps.Count > 0,
                    Targets = c => Names("todo-card"),
                },
            };
        }
    }
}
