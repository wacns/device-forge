using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public enum EventKind
    {
        PrototypeReady, BatchDelivered, Launched, RivalLaunched, RivalReaction, OfferNew, OfferClosed,
        DilemmaNew, ResearchDone, TierUnlocked, YearEnd, ExpoInvite, ExpoAwards, LowStock, SoldOut,
        OverdraftWarning, Insolvency, Bankrupt, FacilityUnlocked, CandidatesRefreshed, Info,
        /// <summary>A rival's copy of a player product went on sale (sent instead of RivalLaunched). ProductId is the copy, Id the player product it copies.</summary>
        RivalClone,
        /// <summary>A past choice on an event card comes back. Id is the DilemmaType.</summary>
        CardFollowUp,
        /// <summary>The story years are over (after YearEnd of 2002): show the ending. See Game.EraEndDue.</summary>
        EraEnd,
        // 0.3.0. Id is a person id for the first five
        PersonTired, PersonLevelUp, TalentDue, DoorKnock, PersonLeft,
        ChapterOpens, MustHaveSoon, RivalEnters, PhoneDropped,
    }

    /// <summary>Transient notification for the client (not saved). The client turns these into toasts, set pieces and auto-pauses.</summary>
    public sealed class GameEvent
    {
        public EventKind Kind;
        public int ProductId = -1;
        public int Rival = -1;
        public int Id = -1;
        public string Text = "";
        public GameEvent(EventKind k, string text, int productId = -1) { Kind = k; Text = text; ProductId = productId; }
    }

    /// <summary>What buyers at one price compare a phone with (see <see cref="Game.ShelfAt"/>).</summary>
    public sealed class Shelf
    {
        public Band Band;
        public int OtherBand;            // the neighbour band that also counts; equal to Band when OtherShare is 0
        public double OtherShare;        // its part, 0 to about 0.55
        public double[] Medians, Omega;
        public double ValueMedian;       // median score per dollar
        public double PocketCm3;         // body volume a pocket takes at this price
    }

    /// <summary>
    /// The running game: a GameState plus the rules that advance it one week at a time (Tick) and
    /// the player's verbs. Deterministic for a given seed and sequence of verbs.
    /// </summary>
    public sealed partial class Game
    {
        public readonly GameState S;
        private Rng _rng;
        public readonly List<GameEvent> Events = new List<GameEvent>();

        private Game(GameState s)
        {
            S = s;
            _rng = Rng.FromState(s.RngState, s.RngInc);
            Migrate();
            RebuildLastAwards();
            KeepEraResult();   // a save from before the verdict was kept
        }

        /// <summary>
        /// Brings a loaded save up to the current shape. Fields added after the M1 slice may be missing
        /// (null, or zero where the class default is -1) in older saves; every one is normalised here.
        /// </summary>
        private void Migrate()
        {
            if (S.ShelvedRp == null) S.ShelvedRp = new List<ShelvedResearch>();
            if (S.AwardLog == null) S.AwardLog = new List<AwardRecord>();
            if (S.ShareWeeks == null) S.ShareWeeks = new List<ShareWeek>();
            if (S.Deals == null) S.Deals = new List<DealRecord>();
            bool old = S.SaveVersion < 2;
            if (S.Offers != null)
                foreach (var o in S.Offers)
                {
                    if (o.History == null) o.History = new List<OfferRound>();
                    if (old) o.ClosedWeek = o.Accepted ? o.CreatedWeek : -1;   // the real week was not kept
                }
            foreach (var a in S.AwardLog) if (a.Nominees == null) a.Nominees = new int[0];
            for (int i = S.ShareWeeks.Count - 1; i >= 0; i--)
            {
                var w = S.ShareWeeks[i];
                if (w == null || w.Units == null || w.Owners <= 0 || w.Units.Length != 3 * w.Owners) { S.ShareWeeks.RemoveAt(i); continue; }
                if (w.Demand == null || w.Demand.Length != 3) w.Demand = new double[3];
            }
            if (S.Products != null) foreach (var p in S.Products) p.FocusLevel = Math.Max(0, Math.Min(3, p.FocusLevel));
            if (old) S.SaveVersion = 2;
            if (S.Chime == null) S.Chime = new int[0];
            if (S.SaveVersion < 3) S.SaveVersion = 3;   // clone source and boot chime: zero and empty already mean "none"
            if (S.RunId == null) S.RunId = "";
            if (S.Seen == null) S.Seen = new List<string>();
            if (S.Goals == null) S.Goals = new List<string>();
            if (S.CardLog == null) S.CardLog = new List<CardRecord>();
            if (S.DilemmasSeen == null) S.DilemmasSeen = new List<int>();
            if (S.Products != null)
                foreach (var p in S.Products)
                {
                    // Unity's serializer has no null: a phone that is not launched comes back with a review full of zeros
                    if (p.Owner < 0 && p.LaunchWeek < 0) p.Review = null;
                    if (p.Review != null && p.Review.Omega == null) p.Review.Omega = new double[0];
                }
            if (S.SaveVersion < 4)
            {
                // cards seen were packed as product * 8 + type, and year * 8 + 2 for exam season
                foreach (int key in S.DilemmasSeen)
                {
                    if (key < 0) continue;
                    int type = key % 8, id = key / 8;
                    if (type == (int)DilemmaType.ExamPromo) S.CardLog.Add(new CardRecord { Type = type, Week = Math.Max(0, (id - Defs.StartYear) * Defs.WeeksPerYear + 31) });
                    else S.CardLog.Add(new CardRecord { Type = type, ProductId = id, Week = Math.Max(0, S.LastDilemmaWeek) });
                }
                S.DilemmasSeen.Clear();
                // a company already past an ending is not interrupted by it
                if (S.Week >= (FirstEraEnd + 1 - Defs.StartYear) * Defs.WeeksPerYear) S.EraEnd = EraEndState.KeptPlaying;
                S.SaveVersion = 4;
            }
            if (S.SaveVersion < 5)
            {
                // nothing in here comes from an older save, whatever the serializer made of the missing fields
                S.People = new PeopleState(); S.Tech = new TechState();
                if (S.Dilemmas != null) foreach (var d in S.Dilemmas) d.PersonId = -1;
                SplitInvestments();
            }
            S.BuildingTold = Math.Max(1, S.BuildingTold);
            foreach (var l in new[] { S.Week0, S.LastWeek, S.Year0, S.Life }) if (l != null) l.Offers = Math.Min(l.Offers, l.Revenue);
            CountDown();
            RepairPeople();
            RepairTech();
            if (S.SaveVersion < 5)
            {
                MigrateTech();
                MigratePeople();
                S.SaveVersion = 5;
            }
        }

        /// <summary>Until save 5 an investor's money stood under Offers, which is a part of Revenue; it has a line of its own now.</summary>
        private void SplitInvestments()
        {
            foreach (var deal in S.Deals)
            {
                if (deal == null || deal.Type != (int)OfferType.BridgeInvestor || deal.Outcome != (int)DealOutcome.Agreed) continue;
                if (deal.ClosedWeek >= S.Week) { MoveInvestment(S.Week0, deal.AgreedPrice); continue; }   // signed since the last week was closed: not in the sums yet
                MoveInvestment(S.Life, deal.AgreedPrice);
                if (Market.YearOf(deal.ClosedWeek) == Year) MoveInvestment(S.Year0, deal.AgreedPrice);
                if (deal.ClosedWeek == S.Week - 1) MoveInvestment(S.LastWeek, deal.AgreedPrice);
            }
        }

        private static void MoveInvestment(Ledger l, double amount)
        {
            if (l == null) return;
            double moved = Math.Min(amount, Math.Max(0, l.Offers));
            l.Offers -= moved; l.Invested += moved;
        }

        public static Game FromState(GameState s) { return new Game(s); }

        /// <summary>A normal game: no lesson, and a finished first phone on the bench.</summary>
        public static Game NewGame(ulong seed, string companyName = "Pip & Co.", int color = 0)
        {
            return NewGame(new NewGameOptions { Seed = seed, CompanyName = companyName, Color = color, Tutorial = false });
        }

        public static Game NewGame(NewGameOptions o)
        {
            ulong seed = o.Seed;
            var s = new GameState { Seed = seed, CompanyName = CleanName(o.CompanyName) ?? "Pip & Co.", CompanyColor = o.Color, RunId = o.RunId ?? "" };
            var later = StartOf(o.StartYear);
            if (later != null) { s.StartYear = later.Year; s.Week = (later.Year - Defs.StartYear) * Defs.WeeksPerYear; }
            else if (o.Tutorial) s.TutorialMode = (int)TutorialModes.On;
            var rng = new Rng(seed);
            rng.Save(out s.RngState, out s.RngInc);
            var g = new Game(s);
            g.Setup();
            return g;
        }

        private void SaveRng() { _rng.Save(out S.RngState, out S.RngInc); }

        public int Year { get { return Market.YearOf(S.Week); } }
        public int WeekOfYear { get { return Market.WeekOfYear(S.Week); } }
        public double FracYear { get { return Market.FracYear(S.Week); } }
        public string DateLabel { get { return DateString(S.Week); } }

        private static readonly string[] Months = { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };
        public static string DateString(int week)
        {
            // rivals sold phones before the story starts: count down from January 2000, not up
            int years = (int)Math.Floor(week / (double)Defs.WeeksPerYear), w = week - years * Defs.WeeksPerYear + 1;
            int month = Math.Min(11, (int)((w - 1) / (52.0 / 12)));
            return "Wk " + w + " · " + Months[month] + " " + (Defs.StartYear + years);
        }

        private void Setup()
        {
            for (int i = 0; i < Defs.Rivals.Length; i++)
            {
                if (Defs.Rivals[i].EntersYear > Defs.StartYear && Defs.Rivals[i].EntersYear >= S.StartYear) break;   // they enter later (Game.Rivals)
                var rs = new RivalState { Def = i, Cash = Defs.Rivals[i].StartCash, NextRelease = S.Week + _rng.Int(6, Defs.Rivals[i].CadenceWeeks + 6) };
                S.Rivals.Add(rs);
                // two starting products, launched over the 26 weeks before the start (§7.5 builder call)
                for (int k = 0; k < 2; k++)
                {
                    int week = S.Week - _rng.Int(1, 27);
                    var p = RivalDesign(i, week, true);
                    if (p != null)
                    {
                        p.A = _rng.Range(0.35, 0.55);
                        rs.Brand[p.Band] = Math.Max(rs.Brand[p.Band], p.A);
                    }
                }
            }
            S.Counterparties.Add(new Counterparty { Name = "Brightway Electronics" });
            S.Counterparties.Add(new Counterparty { Name = "Metro Mobile" });
            S.Counterparties.Add(new Counterparty { Name = "Pocketmart" });
            S.Counterparties.Add(new Counterparty { Name = "Cellar & Co." });
            S.Counterparties.Add(new Counterparty { Name = "Clearline Surplus" });
            S.Counterparties.Add(new Counterparty { Name = "Lastcall Trading" });
            S.Counterparties.Add(new Counterparty { Name = "Northgate Ventures" });
            SetupPeople();
            S.People.NextDoor = S.CandidatesRefresh = S.Week + Defs.DoorWeeks;
            S.People.Rp = Defs.StartRp;
            var later = StartOf(S.StartYear);
            if (later != null) { SetupLaterStart(later); SetupStartPhone(); SaveRng(); return; }
            var pip = TutorialOn ? Bench.Pip1Unfinished() : Bench.Pip1();
            pip.Id = S.NextId++;
            S.Designs.Add(pip);
            SaveRng();
        }

        // ---------------------------------------------------------------- queries

        public FacilityDef Facility { get { return Defs.Facilities[S.Facility - 1]; } }

        public Product ProductById(int id)
        {
            foreach (var p in S.Products) if (p.Id == id) return p;
            return null;
        }

        public Design DesignById(int id)
        {
            foreach (var d in S.Designs) if (d.Id == id) return d;
            return null;
        }

        public bool OnSale(Product p) { return p.Stage == (int)ProductStage.OnSale || p.Stage == (int)ProductStage.Clearance; }

        public string OwnerName(int owner) { return owner < 0 ? S.CompanyName : Defs.Rivals[owner].Name; }

        // ---------------------------------------------------------------- helpers

        private void Ticker(string text, int kind = 0, int rival = -1)
        {
            S.Ticker.Add(new TickerItem { Week = S.Week, Text = text, Kind = kind, Rival = rival });
            if (S.Ticker.Count > 200) S.Ticker.RemoveAt(0);
        }

        private void Emit(EventKind k, string text, int productId = -1, int id = -1, int rival = -1)
        {
            Events.Add(new GameEvent(k, text, productId) { Id = id, Rival = rival });
        }

        public static string Money(double v)
        {
            double a = Math.Abs(v);
            string s;
            if (a >= 1e9) s = (a / 1e9).ToString("0.00") + "B";
            else if (a >= 1e6) s = (a / 1e6).ToString("0.00") + "M";
            else if (a >= 1e4) s = (a / 1e3).ToString("0") + "k";
            else if (a >= 1e3) s = (a / 1e3).ToString("0.0") + "k";
            else s = a.ToString("0");
            return (v < 0 ? "-$" : "$") + s;
        }

        public static string Units(double v)
        {
            if (v >= 1e6) return (v / 1e6).ToString("0.00") + "M";
            if (v >= 1e4) return (v / 1e3).ToString("0") + "k";
            if (v >= 1e3) return (v / 1e3).ToString("0.0") + "k";
            return v.ToString("0");
        }
    }
}
