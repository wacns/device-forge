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

        public Design Clone()
        {
            var d = (Design)MemberwiseClone();
            d.Parts = new List<Placement>();
            foreach (var p in Parts) d.Parts.Add(p.Clone());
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
        public double Newcomer, FirstEver, NewTier;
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
    }

    public enum DilemmaType { DefectStory = 0, CrunchRequest = 1, ExamPromo = 2 }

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
    }

    [Serializable]
    public sealed class Ledger
    {
        // Running totals for the current week, year and lifetime, by category.
        public double Revenue, Cogs, Payroll, Research, Marketing, Facilities, Tooling, Interest, Offers, Other;
        public void Clear() { Revenue = Cogs = Payroll = Research = Marketing = Facilities = Tooling = Interest = Offers = Other = 0; }
        public double Expenses { get { return Cogs + Payroll + Research + Marketing + Facilities + Tooling + Interest + Other; } }
    }

    [Serializable]
    public sealed class GameState
    {
        public int SaveVersion = 1;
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
        public List<int> DilemmasSeen = new List<int>();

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
        public int WeeksBelowFloor;
        public int Flags;                                      // tutorial and one-shot flags

        public int NextId = 1;
    }
}
