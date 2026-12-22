using System;

namespace DeviceForge.Core
{
    /// <summary>The steps of the lesson; saved as bits, so new ones come after Done. Their order is Game.TutorialOrder. Each step is a real action, and most are read from the game itself.</summary>
    public enum TutorialStep { FillSocket = 0, PickBody = 1, BuildIt = 2, StartResearch = 3, PowerOn = 4, PlanLaunch = 5, FirstSales = 6, ReadReview = 7, Restock = 8, NextPhone = 9, Done = 10, SpendPoints = 11, FirstHire = 12 }

    public enum TutorialModes { Off = 0, On = 1, Finished = 2, Skipped = 3 }

    /// <summary>Where the player is in the lesson, worked out from the game: nothing to keep in step with.</summary>
    public sealed class TutorialStatus
    {
        public bool Active;
        public TutorialStep Step;
        public int Index, Count;           // step number from 0, and how many there are
        public bool Wait;                  // nothing to tap: let the weeks run
        public string Screen = "Home";     // Bench, Lab, Products, Review or Home
        public int DesignId = -1, ProductId = -1;
        public int Part = -1;              // PartKind to place
        public Placement Socket;           // and where
        public int Track = -1;             // TrackId to research (the 0.2.0 name of Upgrade)
        public int Upgrade = -1;           // LineId to invent or to improve
        public int Person = -1;            // who should do it
        public string Line = "";           // one short sentence
    }

    public sealed partial class Game
    {
        /// <summary>The order the steps are taught in, without Done.</summary>
        public static readonly TutorialStep[] TutorialOrder =
        {
            TutorialStep.FillSocket, TutorialStep.PickBody, TutorialStep.BuildIt, TutorialStep.StartResearch, TutorialStep.PowerOn,
            TutorialStep.PlanLaunch, TutorialStep.FirstSales, TutorialStep.ReadReview, TutorialStep.SpendPoints, TutorialStep.Restock,
            TutorialStep.FirstHire, TutorialStep.NextPhone,
        };

        public bool TutorialOn { get { return S.TutorialMode == (int)TutorialModes.On; } }

        /// <summary>Tells the lesson about a step the rules cannot see (the power-on watched, the review read) or one that was passed on (nothing bought, nobody hired).</summary>
        public void MarkTutorial(TutorialStep s) { if (s != TutorialStep.Done) S.TutorialMarks |= 1 << (int)s; }

        private bool Marked(TutorialStep s) { return (S.TutorialMarks & (1 << (int)s)) != 0; }

        /// <summary>Ends the lesson at once. The first phone gets its missing part, so nothing is left broken.</summary>
        public void SkipTutorial()
        {
            if (!TutorialOn) return;
            var d = LessonDesign();
            if (d != null) AddRadio(d);
            S.TutorialMode = (int)TutorialModes.Skipped;
        }

        public void FinishTutorial() { if (TutorialOn) S.TutorialMode = (int)TutorialModes.Finished; }

        /// <summary>Turns the lesson on again. Steps already done stay done.</summary>
        public void RestartTutorial() { S.TutorialMode = (int)TutorialModes.On; }

        private void TutorialTick()
        {
            if (!TutorialOn) return;
            var step = Tutorial().Step;
            if (step == TutorialStep.Done) FinishTutorial();
            else if (step == TutorialStep.FirstHire) OpenLessonDoor();   // when the screens did not
        }

        private Product FirstPlayerProduct()
        {
            foreach (var p in S.Products) if (p.Owner < 0) return p;
            return null;
        }

        private Design LessonDesign()
        {
            foreach (var d in S.Designs) if (d.Owner < 0 && !d.Locked) return d;
            return null;
        }

        private int PlayerProducts()
        {
            int n = 0;
            foreach (var p in S.Products) if (p.Owner < 0) n++;
            return n;
        }

        /// <summary>Whether a step is behind the player, however they got there. Steps can be done out of order.</summary>
        public bool TutorialStepDone(TutorialStep s)
        {
            var p = FirstPlayerProduct();
            switch (s)
            {
                case TutorialStep.FillSocket: { if (p != null) return true; var d = LessonDesign(); return d == null || Has(d, PartKind.Radio); }
                case TutorialStep.PickBody: return p != null || Marked(s);
                case TutorialStep.BuildIt: return p != null;
                case TutorialStep.StartResearch:
                {
                    if (S.ResearchLog.Count > 0 || S.Tech.Projects.Count > 0 || Marked(s)) return true;
                    foreach (var b in S.Bays) if (b.Track >= 0) return true;
                    foreach (int t in S.Tiers) if (t > 1) return true;
                    return false;
                }
                case TutorialStep.PowerOn: return p != null && (Marked(s) || p.LaunchCommitted || p.LaunchWeek >= 0);
                case TutorialStep.PlanLaunch: return p != null && (p.LaunchWeek >= 0 || p.LaunchCommitted && (p.Stock > 0 || p.Batches.Count > 0));
                case TutorialStep.FirstSales: return p != null && p.Units > 0;
                case TutorialStep.ReadReview: return p != null && p.LaunchWeek >= 0 && (Marked(s) || PlayerProducts() > 1);
                case TutorialStep.Restock: return Marked(s) || PlayerProducts() > 1 || p != null && p.Stage >= (int)ProductStage.Clearance;
                case TutorialStep.NextPhone: return PlayerProducts() > 1;
                case TutorialStep.SpendPoints: return Marked(s) || PlayerProducts() > 1 || BoughtAnything;
                case TutorialStep.FirstHire: return Marked(s) || PlayerProducts() > 1 || HiredAnybody;
                default:
                    foreach (var o in TutorialOrder) if (!TutorialStepDone(o)) return false;
                    return true;
            }
        }

        /// <summary>The step the player is on now. A pure query; Active is false when the lesson is off, skipped or finished.</summary>
        public TutorialStatus Tutorial()
        {
            var t = new TutorialStatus { Active = TutorialOn, Count = TutorialOrder.Length, Step = TutorialStep.Done };
            if (TutorialOn)
                foreach (var o in TutorialOrder) if (!TutorialStepDone(o)) { t.Step = o; break; }
            t.Index = t.Step == TutorialStep.Done ? TutorialOrder.Length : Array.IndexOf(TutorialOrder, t.Step);
            var p = FirstPlayerProduct();
            var d = p == null ? LessonDesign() : null;
            if (d != null) t.DesignId = d.Id;
            if (p != null) { t.ProductId = p.Id; t.DesignId = p.Design.Id; }
            switch (t.Step)
            {
                case TutorialStep.FillSocket:
                    t.Screen = "Bench"; t.Part = (int)PartKind.Radio; t.Socket = Bench.FirstSocket; t.Line = "This phone needs a radio. Drag it in."; break;
                case TutorialStep.PickBody: t.Screen = "Bench"; t.Line = "Big screen, or longer talk? You choose."; break;
                case TutorialStep.BuildIt: t.Screen = "Bench"; t.Line = "Looks good! Now let's build it."; break;
                case TutorialStep.StartResearch:
                {
                    t.Screen = "Lab"; t.Track = (int)TrackId.Cells; t.Upgrade = (int)LineId.Battery;
                    var lead = SuggestTeam(LineId.Battery, 1);
                    if (lead.Count > 0) t.Person = lead[0];
                    t.Line = "Points buy ideas. " + (t.Person > 0 ? FirstName(PersonById(t.Person)) : "You") + " will build this one!"; break;
                }
                case TutorialStep.PowerOn:
                    t.Screen = "Products"; t.Wait = p.Stage == (int)ProductStage.Prototyping;
                    t.Line = t.Wait ? "They're building it. Let the weeks run." : "Moment of truth. Switch it on."; break;
                case TutorialStep.PlanLaunch: t.Screen = "Products"; t.Line = "Pick a price, and how many to make."; break;
                case TutorialStep.FirstSales: t.Wait = true; t.Line = "Press play. Time sells your phones."; break;
                case TutorialStep.ReadReview: t.Screen = "Review"; t.Line = "The critics tried it. What do they say?"; break;
                case TutorialStep.SpendPoints: t.Screen = "Lab"; t.Upgrade = (int)WeakestLine(p); t.Line = "Full of ideas! Make something stronger."; break;
                case TutorialStep.FirstHire: t.Screen = "Home"; t.Line = "Somebody wants to work with us. Pick one!"; break;
                case TutorialStep.Restock:
                    t.Screen = "Products"; t.Wait = !RunningLow(p);
                    t.Line = t.Wait ? "Your boxes are selling. Keep an eye on them." : "New boxes need four weeks. Order early."; break;
                case TutorialStep.NextPhone:
                {
                    var next = SuccessorOnBench(p.Design.Id);
                    if (next != null) t.DesignId = next.Id;
                    t.Screen = "Bench"; t.Upgrade = (int)LineId.Battery;
                    t.Line = BestGen(LineId.Battery) > p.Design.CellsTier ? "Put in your new battery. See it jump." : "Time for phone two. Let's beat the first!"; break;
                }
            }
            return t;
        }

        /// <summary>Time to restock in the lesson: a new phone sells more every week, so the last week counts, with a little growth on top.</summary>
        private bool RunningLow(Product p)
        {
            if (p.Weekly.Count == 0) return false;
            double rate = 1.25 * Math.Max(1, Math.Max(p.Weekly[p.Weekly.Count - 1], AvgUnits(p, 4)));
            return (p.Stock - p.BulkReserved) / rate <= LeadTime(10_000, false) + 3.5;
        }

        /// <summary>Whether any small upgrade or extra was ever bought.</summary>
        private bool BoughtAnything
        {
            get
            {
                var t = S.Tech;
                for (int i = 0; i < t.Strong.Length; i++) if (t.Strong[i] > 0 || t.Lean[i] > 0 || t.Refine[i] > 0) return true;
                return t.Extras.Count > 0;
            }
        }

        private bool HiredAnybody { get { foreach (var p in S.People.All) if (p.Id != 0 && p.HiredWeek > 0) return true; return false; } }

        /// <summary>The line behind the weakest score of a review: what is worth making better next.</summary>
        public LineId WeakestLine(Product p)
        {
            if (p == null || p.Review == null || p.Review.R_k == null) return LineId.Battery;
            int weak = 0;
            for (int k = 1; k < p.Review.R_k.Length; k++) if (p.Review.R_k[k] < p.Review.R_k[weak]) weak = k;
            switch ((Axis)weak)
            {
                case Axis.Perf: return LineId.Chip;
                case Axis.Screen: return LineId.Screen;
                case Axis.Stamina: return LineId.Battery;
                case Axis.Build: return LineId.Body;
                default: return LineId.Network;
            }
        }

        /// <summary>Who knocks in the lesson: one for each skill.</summary>
        private static readonly int[] LessonDoor = { 2, 3, 4 };   // Ines, Karim, Suki

        // nobody knocks before the lesson is there, so the first door is a set piece
        private bool LessonDoorWaits { get { return TutorialOn && !TutorialStepDone(TutorialStep.FirstHire); } }

        /// <summary>The first knock, once: Ines, Karim and Suki. False when the lesson is off or somebody is at the door already.</summary>
        public bool OpenLessonDoor()
        {
            if (!TutorialOn || S.People.Door.Count > 0 || HiredAnybody) return false;
            Knock(LessonDoor);
            return true;
        }

        // ---------------------------------------------------------------- the gentle start

        /// <summary>Weeks after the first launch during which a lesson game still keeps trouble away.</summary>
        public const int GentleWeeks = 8;

        private int FirstLaunchWeek()
        {
            foreach (var p in S.Products) if (p.Owner < 0 && p.LaunchWeek >= 0) return p.LaunchWeek;
            return -1;
        }

        /// <summary>
        /// True while a lesson game keeps trouble away: before the first launch and for a few weeks after it there are no
        /// event cards, price wars, copies or bankruptcy. Always false in a normal game.
        /// </summary>
        public bool GentleStart
        {
            get
            {
                if (!TutorialOn) return false;
                int w = FirstLaunchWeek();
                return w < 0 || S.Week < w + GentleWeeks;
            }
        }

        /// <summary>Rivals hold their launches until the lesson's first phone is out (at most 40 weeks), so its score cannot slip away while the player learns.</summary>
        private bool RivalsWait { get { return TutorialOn && FirstLaunchWeek() < 0 && S.Week < 40; } }

        private const int LessonDealBit = 1 << 20;

        private bool HoldOffers { get { return TutorialOn && (S.TutorialMarks & LessonDealBit) == 0 && !TutorialStepDone(TutorialStep.NextPhone) && (FirstLaunchWeek() < 0 || S.Week < FirstLaunchWeek() + 26); } }

        /// <summary>
        /// The lesson's first deal, once: a fair shop asks for a small box of phones the company can surely deliver.
        /// False when the lesson is off, the phone is not on sale, an offer is open or the deal has been before.
        /// </summary>
        public bool OpenLessonDeal(int productId)
        {
            var p = ProductById(productId);
            if (!TutorialOn || p == null || p.Owner >= 0 || p.Stage != (int)ProductStage.OnSale || OpenOffers() > 0 || (S.TutorialMarks & LessonDealBit) != 0) return false;
            int coming = Math.Max(0, p.Stock - p.BulkReserved);
            foreach (var b in p.Batches) coming += b.Units;
            int units = Math.Min(2000, (int)(coming * 0.15) / 100 * 100);
            if (units < 100) return false;
            var o = new Offer
            {
                Id = S.NextId++, Type = (int)OfferType.BulkOrder, Counterparty = Retailers[0], ProductId = p.Id, Temperament = 1, CreatedWeek = S.Week,
                Units = units, Opening = Math.Round(p.Price * (1 - Defs.ChannelCut) * 0.92, 2), Deadline = S.Week + 6,
                Why = "Their shop heard about your " + p.Name + ".",
            };
            o.Reservation = o.Opening / (1 - 0.14);
            o.LastCounter = o.Opening;
            S.TutorialMarks |= LessonDealBit;
            AddOffer(o, Retailers[0] + " wants " + Units(units) + " " + p.Name + " units at " + Money(o.Opening) + " each");
            return true;
        }
    }
}
