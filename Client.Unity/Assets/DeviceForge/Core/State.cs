using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // The whole saved game. Plain [Serializable] classes with public fields and lists only (no
    // dictionaries, no properties), so Unity's JsonUtility and System.Text.Json (IncludeFields)
    // both round-trip it. Money is double USD; time is the integer week index from week 1 of 2000.

    [Serializable]
    public sealed class Placement
    {
        public int Kind;       // PartKind
        public int X, Y;       // top-left cell (column, row); row 0 is the top row
        public int W, H;       // footprint in cells as placed (rotation swaps them)

        public Placement Clone() { return (Placement)MemberwiseClone(); }
    }

    /// <summary>A device design on the bench (§5).</summary>
    [Serializable]
    public sealed class Design
    {
        public int Id;
        public string Name = "";
        public double W = 50, H = 115, T = 18;        // mm
        public int Input;                              // InputKind
        public List<Placement> Parts = new List<Placement>();
        public int BatteryX = -1, BatteryY = -1;       // anchor cell; -1 = no battery
        public double Diagonal = 1.9;                  // inches
        public double Clock = 0.9;                     // 0.6..1.0
        public int SocTier = 1, RadioTier = 1, DisplayTier = 1, CellsTier = 1;
        public int ShellColor;                         // index into the shell palette
        public double PlannedPrice = 149;
        public int PredecessorId = -1;                 // design or product this succeeds
        public int Owner = -1;                         // -1 player, else rival index
        public bool Locked;                            // shipped designs are frozen (Duplicate to edit)

        // added in save 5; SocTier, RadioTier, DisplayTier and CellsTier are the generations of Chip, Network, Screen and Battery
        public int MemoryTier = 1, StorageTier = 1, CameraTier = 0, SoftwareTier = 1, BodyTier = 1;
        public int[] Strong = new int[9], Lean = new int[9], Refine = new int[9];   // by LineId, for the generations used here
        public double[] Team = new double[3];          // sum of the makers' skills, by Skill
        public List<int> Signed = new List<int>();     // ids of the people who built it
        public bool Flash, Seal;                       // extras without a cell

        /// <summary>The generation of a line in this design; 0 = no camera.</summary>
        public int Gen(LineId line)
        {
            switch (line)
            {
                case LineId.Chip: return SocTier;
                case LineId.Memory: return MemoryTier;
                case LineId.Storage: return StorageTier;
                case LineId.Screen: return DisplayTier;
                case LineId.Camera: return CameraTier;
                case LineId.Battery: return CellsTier;
                case LineId.Network: return RadioTier;
                case LineId.Software: return SoftwareTier;
                default: return BodyTier;
            }
        }

        /// <summary>The first Body generation that can carry an InputKind.</summary>
        public static int BodyFor(int input) { return input <= 0 ? 1 : input == 1 ? 3 : input == 2 ? 5 : input == 3 ? 6 : 9; }

        /// <summary>Fills what an older file misses. Call it after loading a save or the shelf; it changes nothing on a whole design.</summary>
        public void Repair()
        {
            MemoryTier = Math.Max(1, MemoryTier); StorageTier = Math.Max(1, StorageTier); SoftwareTier = Math.Max(1, SoftwareTier);
            CameraTier = Math.Max(0, CameraTier);
            BodyTier = Math.Max(BodyTier, BodyFor(Input));
            if (Strong == null) Strong = new int[9]; else if (Strong.Length != 9) Array.Resize(ref Strong, 9);
            if (Lean == null) Lean = new int[9]; else if (Lean.Length != 9) Array.Resize(ref Lean, 9);
            if (Refine == null) Refine = new int[9]; else if (Refine.Length != 9) Array.Resize(ref Refine, 9);
            if (Team == null) Team = new double[3]; else if (Team.Length != 3) Array.Resize(ref Team, 3);
            if (Signed == null) Signed = new List<int>();
        }

        public Design Clone()
        {
            var d = (Design)MemberwiseClone();
            d.Parts = new List<Placement>(Parts.Count + 1);
            foreach (var p in Parts) d.Parts.Add(p.Clone());
            d.Repair();   // a design from an old file may miss its arrays
            d.Strong = (int[])d.Strong.Clone(); d.Lean = (int[])d.Lean.Clone(); d.Refine = (int[])d.Refine.Clone();
            d.Team = (double[])d.Team.Clone();
            d.Signed = new List<int>(d.Signed);
            return d;
        }
    }

    [Serializable]
    public sealed class Batch
    {
        public int Units;
        public int OrderWeek;
        public int ArrivalWeek;
        public double UnitCost;
        public double Remaining;   // the 70% still to pay on delivery
        public bool Rush;
    }

    /// <summary>The frozen launch review: each term, so the breakdown can be drawn at any time (§8.1).</summary>
    [Serializable]
    public sealed class Review
    {
        public double R;            // headline (clamped)
        public double Q, V, F, M, I, C, Hy;
        public double Qx;           // launch quality index
        public double[] R_k = new double[5];   // per-axis ratio to the median at launch
        public double[] Med = new double[5];   // medians used
        public double ValueX;       // x in the V term
        public double Cooldown, Expectation, Obsolete, Throttle, DefectRep, NoUpgrade, Brand;
        public double Bulk;         // too big for a pocket: 0 or less, part of C
        public double Volume;       // body volume in cm3
        public double Newcomer, FirstEver, NewTier;
        public double[] Omega = new double[0];   // axis weights used (empty in reviews from before save 4: use Market.Omega)
        public int OtherBand;       // the neighbour band that also judged it, when OtherShare is above 0
        public double OtherShare;   // its part of the verdict (0 = judged by its own band alone)
        public double[] Persona = new double[3];
        public int Week;
        public double EstMid, EstWidth;   // focus group shown before launch
    }

    public enum ProductStage { Prototyping = 0, Ready = 1, OnSale = 2, Clearance = 3, Discontinued = 4 }

    /// <summary>A product: a locked design with a price, stock and sales history.</summary>
    [Serializable]
    public sealed class Product
    {
        public int Id;
        public int Owner = -1;               // -1 player, else rival index
        public string Name = "";
        public Design Design;
        public int Band;                     // launch band
        public double Price;
        public double UnitCost;
        public int Stage;                    // ProductStage
        public int CreatedWeek;
        public int ReadyWeek;                // prototype done
        public int LaunchWeek = -1;          // first week on sale
        public bool LaunchCommitted;         // launch chosen; goes on sale when the first batch lands
        public int Venue;                    // launch venue index
        public double Marketing;             // weekly spend
        public int Stock;
        public List<Batch> Batches = new List<Batch>();
        public double A;                     // awareness 0..1
        public double[] Axis = new double[5];// axis points at launch (frozen)
        public Review Review;
        public double Reff;                  // live shelf appeal
        public List<int> Weekly = new List<int>();   // units sold per week since launch
        public long Units;
        public double Revenue;
        public int PeakUnits;
        public int PeakWeek = -1;
        public double DefectRate;
        public int StockOutWeeks;            // q penalty weeks left
        public double Bundle;                // rival special edition
        public int BundleWeeks;
        public bool SoldOutOnce;
        public int LastCutWeek = -1000;
        public double PriceAtLastCut;
        public bool Cloned;                  // Echoline already cloned it
        public int TopTwoWeeks;
        public int BulkReserved;             // units promised to an open bulk order
        public int LossWeeks;                // rival: weeks in a row below 60% of its forecast without the player
        public double LastForecast;
        public int LastUnits;
        public double LastShare;             // share of its band last week
        public int LostTo;                   // weekly units the player lost to rivals (diagnostic)
        public int Flags;                    // 1: low-stock warning shown
        public double EstMid, EstWidth;      // focus-group estimate shown at commit
        public int PromoUntil = -1;          // student discount: week the price goes back (-1 none)
        public double PromoFromPrice;        // the price before the discount
        public double PromoPrice;            // the discounted price (a manual reprice cancels the revert)
        public int FocusLevel;               // focus group bought for this product: 0 free, 1 panel, 2 study, 3 full trial (§8.5)
        public int WindowUntil;              // first phone of a lesson game: the shop next door sells at least Game.WindowUnits a week until then (0 = no)
        public int CloneOf;                  // rival copy: the player product it was cloned from (0 = not a clone; ids start at 1)
    }

    [Serializable]
    public sealed class SpendEntry
    {
        public int Week;
        public int Track;
        public double Cash;
    }

    [Serializable]
    public sealed class Bay
    {
        public int Track = -1;     // -1 idle
        public int Tier;
        public double RpDone;
        public int Priority = 1;   // 0 low, 1 normal, 2 high
        public double CashPaid;
        public double WeekRp;      // RP taken this week (cap rp/3)
    }

    [Serializable]
    public sealed class Lead
    {
        public string Name = "";
        public int Seat;           // index into Defs.LeadSeats
        public int Skill = 5;
        public string Trait = "";
        public int Portrait;       // seed for the vector face
        public int HiredWeek;
    }

    [Serializable]
    public sealed class RivalState
    {
        public int Def;
        public double Cash;
        public int NextRelease;
        public double AmbitionBoost;
        public int LastReaction = -1000;
        public int PriceWarUntil = -1;
        public int SerialNo = 1;
        public bool Bankrupt;
        public int WeeksNegative;
        public double[] Brand = new double[3];    // brand awareness per band
        public double[] Loyalty = new double[3];
        public int CloneTarget = -1;              // player product to clone
        public int CloneDue = -1;
        public double Revenue52;                  // trailing yearly revenue (exponential)
        public int Telegraphed;                   // release week already announced by an Ex-Kobbel lead (0 none)
    }

    [Serializable]
    public sealed class Offer
    {
        public int Id;
        public int Type;              // OfferType
        public int ProductId = -1;
        public string Counterparty = "";
        public int Temperament;       // 0 tight, 1 fair, 2 generous
        public double Reservation;    // hidden
        public double Opening;
        public double LastCounter;
        public int Round;
        public double Patience = 100;
        public int Units;
        public int Deadline;          // week the offer expires
        public int DeliverBy = -1;    // for accepted orders
        public bool Accepted;
        public double AgreedPrice;
        public string Why = "";
        public string Tone = "";
        public int CreatedWeek;
        public List<OfferRound> History = new List<OfferRound>();   // every ask and accept at the table, oldest first (§10.2)
        public int ClosedWeek = -1;   // week the deal was struck (-1 open); an accepted bulk order keeps it until delivery
    }

    /// <summary>One round at the negotiating table (§10.2): the player's ask and how it went.</summary>
    [Serializable]
    public sealed class OfferRound
    {
        public int Week;
        public double Ask;            // what the player asked (or the counter accepted)
        public double Counter;        // their counter after this ask (0 when the round closed the deal)
        public double Cost;           // patience the ask cost
        public double PatienceAfter;
        public string Tone = "";
        public int Result;            // AskResult
    }

    /// <summary>A deal that closed or fell through, kept for the Offers history (last 60).</summary>
    [Serializable]
    public sealed class DealRecord
    {
        public int OfferId;
        public int Type;              // OfferType
        public int ProductId = -1;
        public string Counterparty = "";
        public int Units;
        public double Opening;
        public double AgreedPrice;    // 0 when no deal
        public int CreatedWeek;
        public int ClosedWeek;        // week it was agreed (or ended)
        public int Rounds;
        public int Outcome;           // DealOutcome
    }

    public enum DealOutcome { Agreed = 0, Delivered = 1, DeliveredLate = 2, Walked = 3, Declined = 4, Expired = 5 }

    /// <summary>Research RP kept when a project is cancelled (§6.2): restarting the same tier resumes from it.</summary>
    [Serializable]
    public sealed class ShelvedResearch
    {
        public int Track;
        public int Tier;
        public double Rp;
    }

    /// <summary>One Pocket Expo award as saved (§11.4); Game.LastAwards rebuilds the live view from it.</summary>
    [Serializable]
    public sealed class AwardRecord
    {
        public int Year;
        public string Award = "";
        public int WinnerId = -1;
        public int[] Nominees = new int[0];   // product ids, best first (the winner is first)
        public string Why = "";
    }

    /// <summary>
    /// Units sold in one week, per band and owner (§7.3), for share charts. Units is flat:
    /// index band * Owners + (owner + 1), so owner -1 (the player) is column 0 and rival i is column i + 1.
    /// </summary>
    [Serializable]
    public sealed class ShareWeek
    {
        public int Week;
        public int Owners;            // 1 + rival count when recorded
        public int[] Units = new int[0];
        public double[] Demand = new double[3];   // buyers in the market that week, per band
    }

    public enum OfferType { BulkOrder = 0, Liquidator = 1, BridgeInvestor = 2 }

    [Serializable]
    public sealed class Dilemma
    {
        public int Id;
        public int Type;              // DilemmaType
        public int ProductId = -1;
        public int CreatedWeek;
        public int Deadline;
        public string Text = "";
        public int PersonId = -1;     // the job offer: who got it
        public double Scale;          // how big the bills are for this company (0 in old saves: 1)
        public int Variant;           // exam season: how many there were before (0, 1, 2)
    }

    public enum DilemmaType
    {
        DefectStory = 0, CrunchRequest = 1, ExamPromo = 2,
        RadioJingle = 3, LostPhone = 4, CellSale = 5, PocketGame = 6,                      // 2000
        OlderHands = 7, FilmCrew = 8, JobOffer = 9, TuneCraze = 10, PartsJam = 11,         // 2001
        ColdTest = 12, ColourTalk = 13, MuseumShelf = 14, TakeBack = 15, BadChargers = 16, // 2002
        PictureCraze = 17, QuietTrain = 18, AppKid = 19, FlatBattery = 20, BentPhone = 21, OldSlow = 22, HomeYear = 23, RepairDay = 24,   // 2004 to 2023, one a year at most
    }

    [Serializable]
    public sealed class Loan
    {
        public int Def;
        public double Principal;
        public double Payment;        // weekly instalment
        public int WeeksLeft;
    }

    [Serializable]
    public sealed class Counterparty
    {
        public string Name = "";
        public int Relationship;      // -3..+3
        public int Walks;
        public int BlockedUntil = -1;
    }

    [Serializable]
    public sealed class TickerItem
    {
        public int Week;
        public string Text = "";
        public int Kind;              // 0 info, 1 rival, 2 good, 3 bad
        public int Rival = -1;
    }

    [Serializable]
    public sealed class YearReport
    {
        public int Year;
        public double Revenue, Cogs, Payroll, Research, Marketing, Other, Profit;
        public double CashEnd;
        public long Units;
        public List<string> Awards = new List<string>();
        public List<string> Notes = new List<string>();
        public List<int> Team = new List<int>();      // the team photo: person ids, the founder first
        public int Facility = 1;                      // the building it was taken in
    }

    [Serializable]
    public sealed class Ledger
    {
        // Running totals for the current week, year and lifetime, by category.
        // Offers is always a part of Revenue. Invested is an investor's money: cash, but neither a sale nor a profit.
        public double Revenue, Cogs, Payroll, Research, Marketing, Facilities, Tooling, Interest, Offers, Other, Invested;
        public void Clear() { Revenue = Cogs = Payroll = Research = Marketing = Facilities = Tooling = Interest = Offers = Other = Invested = 0; }
        public double Expenses { get { return Cogs + Payroll + Research + Marketing + Facilities + Tooling + Interest + Other; } }
    }

    [Serializable]
    public sealed class GameState
    {
        public int SaveVersion = 5;                   // 2: focus level, offer history, shelved RP, award log, share weeks, deals. 3: clone source, boot chime. 4: lesson, cards, ending. 5: people, points, nine lines
        public ulong Seed;
        public ulong RngState, RngInc;
        public int Week;                       // 0 = week 1 of 2000
        public string CompanyName = "Pip & Co.";
        public int CompanyColor;
        public double Cash = Defs.StartCash;

        public int Engineers = 2;
        public double Skill = Defs.FounderSkill;
        public double Morale = 1.0;
        public int CrunchWeeks;
        public int LabLevel;
        public int Facility = 1;
        public List<Lead> Leads = new List<Lead>();
        public List<Lead> Candidates = new List<Lead>();
        public int CandidatesRefresh;

        public int[] Tiers = new int[6] { 1, 1, 1, 1, 1, 1 };   // best known tier per track
        public List<Bay> Bays = new List<Bay> { new Bay() };
        public double RpPool;                                  // unused this week (lost if no bay)
        public long[] TierUnits = new long[6 * 16];            // units shipped using tier L of track t: [t*16+L]
        public List<SpendEntry> ResearchLog = new List<SpendEntry>(); // research cash by week and track (52-week window)
        public List<int> WorldShipped = new List<int>();       // track*16+tier keys that any product has shipped
        public List<int> MiniPicks = new List<int>();          // PartKind per miniaturise pick

        public List<Design> Designs = new List<Design>();
        public List<Product> Products = new List<Product>();
        public List<RivalState> Rivals = new List<RivalState>();
        public double[] Brand = new double[3] { 0.06, 0.06, 0.06 };
        public double[] Loyalty = new double[3];
        public int Launches;                                   // player handsets launched (newcomer bonus)

        public List<Offer> Offers = new List<Offer>();
        public int LastOfferWeek = -100;
        public List<Counterparty> Counterparties = new List<Counterparty>();
        public List<Dilemma> Dilemmas = new List<Dilemma>();
        public int LastDilemmaWeek = -100;
        public List<int> DilemmasSeen = new List<int>();       // before save 4; Game.FromState moves it to CardLog

        public List<Loan> Loans = new List<Loan>();
        public int InsolvencyStart = -1;
        public bool Bankrupt;
        public double ExpenseAvg;                              // trailing 12-week average weekly expenses

        public Ledger Week0 = new Ledger();                    // this week so far (spending since the last tick)
        public Ledger LastWeek = new Ledger();                 // the week the last tick closed
        public Ledger Year0 = new Ledger();                    // this year so far
        public Ledger Life = new Ledger();
        public List<double> RevenueWeeks = new List<double>(); // last 52 weeks of revenue
        public List<double> CashHistory = new List<double>();  // cash at the end of each week
        public List<YearReport> Years = new List<YearReport>();
        public List<TickerItem> Ticker = new List<TickerItem>();
        public List<string> Trophies = new List<string>();
        public int ExpoStand = -1;                             // -1 none this year, 0 small, 1 large
        public bool ExpoInviteOpen;
        public double EquitySold;                              // share of the company sold to investors
        public int WeeksBelowFloor;                            // weeks of the countdown already used; see Game.WeeksToBankruptcy
        public int Flags;                                      // tutorial and one-shot flags

        // added after the M1 slice: empty in older saves (Game.FromState fills them)
        public List<ShelvedResearch> ShelvedRp = new List<ShelvedResearch>();
        public List<AwardRecord> AwardLog = new List<AwardRecord>();   // every Expo award ever given
        public List<ShareWeek> ShareWeeks = new List<ShareWeek>();      // last ShareWeeksKept weeks of sales by band and owner
        public List<DealRecord> Deals = new List<DealRecord>();        // closed or failed deals, newest last
        public int[] Chime = new int[0];                               // the player's boot chime as note indexes; empty = the standard tune

        // added in save 4: zero and empty mean "none"
        public string RunId = "";                              // tells companies apart on the shelf; empty: the seed does
        public int TutorialMode;                               // TutorialModes
        public int TutorialMarks;                              // steps the rules cannot see, one bit each (see Game.MarkTutorial)
        public List<string> Seen = new List<string>();         // client: introductions already shown
        public List<string> Goals = new List<string>();        // client: goals already stamped
        public EraEndState EraEnd;                             // the end of a chapter: none due, waiting, playing on after the last one, or closed
        public EraRecord EraResult = new EraRecord();          // its verdict, kept from the week it came; an empty grade: none
        public List<CardRecord> CardLog = new List<CardRecord>();   // every event card answered, oldest first
        public double PartsFactor;                             // batch price factor of a parts bargain, until PartsUntil
        public int PartsUntil;
        public double RpBank;                                  // research points waiting for a bay (gifts are never lost)

        // added in save 5
        public PeopleState People = new PeopleState();
        public TechState Tech = new TechState();
        public int ChaptersEnded, StartYear = 2000;
        public int ChapterShown = 1;                           // the last chapter that was opened
        public int BuildingTold = 1;                           // the biggest building the player was told about
        public List<EraRecord> EraResults = new List<EraRecord>();   // one verdict a chapter, oldest first

        public int NextId = 1;
    }
}
