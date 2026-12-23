using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.App
{
    /// <summary>
    /// Cross-screen flows: turning game events into toasts and cards, and entering a game. The menu, saves, settings and
    /// a new company are in Flows.Menu.cs. Set pieces and the specialised sheets register themselves through the hooks
    /// below so this file stays small.
    /// </summary>
    public static partial class Flows
    {
        /// <summary>Optional handlers screens install for richer presentation (review reveal, dilemma modal, ...).</summary>
        public static readonly Dictionary<EventKind, Action<Shell, GameEvent>> Handlers = new Dictionary<EventKind, Action<Shell, GameEvent>>();

        // Cross-screen entry points, installed by the file that owns each dialog (via [AppInit]).
        // Callers must null-check: the owner may not be built yet.
        public static Action<Shell, int> OpenLaunch;    // product id: price, venue, marketing, focus group, commit (Screens/LaunchModal.cs)
        public static Action<Shell, int> OpenOrder;     // product id: batch size, rush, forecast fan (Screens/OrderModal.cs)
        public static Action<Shell, int> OpenReview;    // product id: reviews, rating waterfall, counterfactuals, shelf view (Screens/Review*.cs)
        public static Action<Shell, int> OpenProduct;   // product id: product detail (Screens/Products*.cs)
        public static Action<Shell, int> OpenDilemma;   // dilemma id (Screens/DilemmaModal.cs)
        public static Action<Shell> OpenMiniPick;       // the Assembly miniaturise pick (Screens/Research*.cs)
        public static Action<Shell, int> OpenClone;     // the copy's product id: your phone and a rival's copy side by side (Screens/CloneCard.cs)
        public static Action<Shell> OpenYearEnd;        // last year's report (SetPieces/YearEnd.cs)
        public static Action<Shell, LineId> OpenLine;   // the drawer of one line of the spec sheet (Screens/SpecDrawer.cs)
        public static Action<Shell> OpenExtras;         // the drawer of the extras (Screens/SpecDrawer.cs)
        public static Action<Shell, int> OpenPerson;    // person id: the person card
        public static Action<Shell> OpenDoor;           // the people at the door (hiring)
        public static Action<Shell> OpenRest;           // the one question about rest
        public static Action<Shell, int> OpenTalent;    // person id: pick one of two talents

        // Hooks for the lesson (Client/Tutorial).
        /// <summary>A game is on screen: after the first launch, New company, Load, or Continue on the title.</summary>
        public static event Action<Shell> GameEntered;
        /// <summary>While true: no toasts (errors still show), no news strip, no waiting cards.</summary>
        public static Func<bool> Quiet;
        public static bool IsQuiet { get { return Quiet != null && Quiet(); } }
        /// <summary>Asked before anything else on Back; returns true when it handled it.</summary>
        public static Func<bool> BackFirst;
        public static Action<Shell> StartPractice;      // Settings, "Play the lesson again"
        public static Action ResetIntros;               // Settings, "Show Pip's cards again"

        /// <summary>"New company" may offer the later doors (2007, 2016): once the lesson was finished or skipped on this device.</summary>
        public static bool StartsOpen
        {
            get
            {
                if (Tutorial.LessonStore.Device("finished") || Tutorial.LessonStore.Device("skipped")) return true;
                var g = Session.G;
                if (g == null || g.TutorialOn || Session.InPractice) return false;
                Tutorial.LessonStore.MarkDevice("skipped");   // a company without a running lesson: it was skipped, or is older than the lesson
                return true;
            }
        }

        // ---------------------------------------------------------------- entering a game

        /// <summary>
        /// Shows the running game: takes the title away, goes back to where the player was (resume) or to the Lab (the bench
        /// while the lesson runs), and tells the lesson. A bankrupt company opens on its last page.
        /// </summary>
        public static void Enter(Shell shell, bool resume = false)
        {
            if (TitleScreen.IsOpen) TitleScreen.Close(shell);
            shell.CloseAll();   // whatever was open belongs to the company before
            if (Session.G == null) { shell.Show(ScreenId.Home); return; }
            if (!resume || !ResumeState.Apply(shell)) shell.Show(Session.G.TutorialOn ? ScreenId.Bench : ScreenId.Home);
            shell.RefreshAll();
            if (Session.G.S.Bankrupt) { OpenBankrupt(shell); return; }
            GameEntered?.Invoke(shell);
        }

        // ---------------------------------------------------------------- cards that wait their turn

        private static readonly Queue<KeyValuePair<Game, Action>> Cards = new Queue<KeyValuePair<Game, Action>>();

        /// <summary>
        /// Opens a card now, or, while another card, sheet or set piece is open or the lesson runs, as soon as nothing is in
        /// the way (in order). A card still waiting when another game is loaded is dropped.
        /// </summary>
        public static void WhenClear(Shell shell, Action open)
        {
            if (Cards.Count == 0 && !shell.ModalOpen && !IsQuiet) { open(); return; }
            Cards.Enqueue(new KeyValuePair<Game, Action>(Session.G, open));
        }

        private static float _clearSince = -1;

        /// <summary>Called every frame: opens the next waiting card once nothing covers the game.</summary>
        public static void PumpCards(Shell shell)
        {
            if (Cards.Count == 0 || shell.ModalOpen || IsQuiet) { _clearSince = -1; return; }
            if (_clearSince < 0) _clearSince = Time.unscaledTime;
            if (Time.unscaledTime - _clearSince < 0.4f) return;   // a set piece queued behind the last one opens first
            var c = Cards.Dequeue();
            _clearSince = -1;
            if (c.Key == Session.G) c.Value();
        }

        /// <summary>Drops the waiting cards (scripted runs).</summary>
        public static void ClearCards() { Cards.Clear(); }

        public static int CardsWaiting { get { return Cards.Count; } }

        // ---------------------------------------------------------------- events

        public static void HandleEvents(Shell shell, List<GameEvent> evs)
        {
            foreach (var e in evs)
            {
                Action<Shell, GameEvent> h;
                if (Handlers.TryGetValue(e.Kind, out h)) { h(shell, e); continue; }
                if (e.Kind == EventKind.Bankrupt) { OpenBankrupt(shell); continue; }
                if (e.Kind == EventKind.RivalClone && OpenClone != null)
                {
                    int copy = e.ProductId;
                    WhenClear(shell, () => OpenClone(shell, copy));
                    continue;
                }
                string words = Words.Event(Session.G, e);
                if (string.IsNullOrEmpty(words)) continue;
                var to = ScreenFor(e.Kind);
                shell.Toast(words, ColorFor(e), ArtKeys.Event(e.Kind, e.Rival), to.HasValue ? () => shell.Show(to.Value) : (Action)null);
            }
        }

        private static ScreenId? ScreenFor(EventKind k)
        {
            switch (k)
            {
                case EventKind.OfferNew: case EventKind.OfferClosed: return ScreenId.Offers;
                case EventKind.ResearchDone: case EventKind.TierUnlocked: return ScreenId.Research;
                case EventKind.PrototypeReady: case EventKind.BatchDelivered: case EventKind.Launched: case EventKind.LowStock: case EventKind.SoldOut: return ScreenId.Products;
                case EventKind.RivalLaunched: case EventKind.RivalReaction: case EventKind.RivalClone: return ScreenId.Market;
                case EventKind.OverdraftWarning: case EventKind.Insolvency: case EventKind.YearEnd: return ScreenId.Finance;
                case EventKind.DilemmaNew: case EventKind.ExpoInvite: return ScreenId.Home;
                case EventKind.FacilityUnlocked: case EventKind.CandidatesRefreshed: case EventKind.DoorKnock: case EventKind.PersonLeft: return ScreenId.Company;
                case EventKind.RivalEnters: case EventKind.MustHaveSoon: return ScreenId.Market;
                case EventKind.PhoneDropped: return ScreenId.Products;
                default: return null;
            }
        }

        private static Color ColorFor(GameEvent e)
        {
            switch (e.Kind)
            {
                case EventKind.Insolvency: case EventKind.OverdraftWarning: return Theme.Red;
                case EventKind.PrototypeReady: case EventKind.Launched: case EventKind.BatchDelivered: case EventKind.FacilityUnlocked: case EventKind.ResearchDone: return Theme.Lime;
                case EventKind.RivalLaunched: case EventKind.RivalReaction: case EventKind.RivalClone: return Theme.OwnerColor(Mathf.Max(0, e.Rival), 0);
                default: return Theme.Amber;
            }
        }
    }
}
