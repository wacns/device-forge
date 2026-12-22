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
        }

        public static Game FromState(GameState s) { return new Game(s); }

        public static Game NewGame(ulong seed, string companyName = "Pip & Co.", int color = 0)
        {
            var s = new GameState { Seed = seed, CompanyName = companyName, CompanyColor = color };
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
            int w = Market.WeekOfYear(week);
            int month = Math.Min(11, (int)((w - 1) / (52.0 / 12)));
            return "Wk " + w + " · " + Months[month] + " " + Market.YearOf(week);
        }

        private void Setup()
        {
            for (int i = 0; i < Defs.Rivals.Length; i++)
            {
                var rs = new RivalState { Def = i, Cash = Defs.Rivals[i].StartCash, NextRelease = _rng.Int(6, Defs.Rivals[i].CadenceWeeks + 6) };
                S.Rivals.Add(rs);
                // two starting products, launched over the 26 weeks before the start (§7.5 builder call)
                for (int k = 0; k < 2; k++)
                {
                    int week = -_rng.Int(1, 27);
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
            RefreshCandidates();
            S.CandidatesRefresh = 13;
            var pip = Bench.Pip1();
            pip.Id = S.NextId++;
            S.Designs.Add(pip);
            SaveRng();
        }

        // ---------------------------------------------------------------- queries

        public TechContext Tech()
        {
            var tc = TechContext.Basic(Year);
            tc.ProcessTier = S.Tiers[(int)TrackId.Process];
            tc.AssemblyTier = S.Tiers[(int)TrackId.Assembly];
            tc.Mastery = new int[6];
            for (int t = 0; t < 6; t++) tc.Mastery[t] = MasteryLevel((TrackId)t);
            tc.MiniPicks = S.MiniPicks;
            var ce = LeadIn(0);
            tc.AxisBonus = ce != null ? 0.01 * (ce.Skill / 2) : 0;
            // lead traits (§11.1)
            if (HasTrait("Thermal Whisperer")) tc.CoolingBonus = 0.08;
            tc.Packer = HasTrait("Packer");
            foreach (var l in S.Leads) if (l.Trait == "Frugal") { tc.FrugalTrack = FrugalFamily(l); break; }
            return tc;
        }

        /// <summary>A rival's tech: the world frontier at (now − lag), no mastery (§7.5).</summary>
        public TechContext RivalTech(int rival, int week)
        {
            var def = Defs.Rivals[rival];
            int y = Market.YearOf(Math.Max(0, week));
            var tc = TechContext.Basic(y);
            tc.ProcessTier = Frontier(TrackId.Process, week - (int)(def.LagYears * 52));
            tc.AssemblyTier = Frontier(TrackId.Assembly, week - (int)(def.LagYears * 52));
            return tc;
        }

        /// <summary>The highest tier whose date gate has passed at the given week.</summary>
        public static int Frontier(TrackId t, int week)
        {
            if (week < 0) return 1;   // before Jan 2000 only tier 1 exists (a lagged rival sees the world as it was)
            int y = Market.YearOf(week);
            int best = 1;
            foreach (var td in Defs.TiersOf(t)) if (td.Year <= y) best = Math.Max(best, td.Tier);
            return best;
        }

        public BenchResult Evaluate(Design d) { return Bench.Evaluate(d, d.Owner >= 0 ? RivalTech(d.Owner, S.Week) : Tech()); }

        public Lead LeadIn(int seat)
        {
            foreach (var l in S.Leads) if (l.Seat == seat) return l;
            return null;
        }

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

        /// <summary>
        /// Products that count toward the live medians of a band: launched after the game started,
        /// in the last 52 weeks, in that band (§7.2 builder call).
        /// </summary>
        /// <summary>How many launches feed the live shelf medians for a band (fewer than 3: formula fallback).</summary>
        public int CountedLaunches(Band b) { return Counted(b, -1).Count; }

        private List<Product> Counted(Band b, int excludeId)
        {
            var list = new List<Product>();
            foreach (var p in S.Products)
            {
                if (p.Id == excludeId || p.LaunchWeek < 0 || p.Review == null) continue;
                if (p.Band != (int)b) continue;
                if (p.LaunchWeek < 0 || S.Week - p.LaunchWeek > 52) continue;
                if (p.CreatedWeek < 0 && p.LaunchWeek <= 0) continue;   // starting rival products do not count
                list.Add(p);
            }
            return list;
        }

        public double[] Medians(Band b, int excludeId = -1)
        {
            var counted = Counted(b, excludeId);
            var med = new double[5];
            for (int k = 0; k < 5; k++)
            {
                if (counted.Count < 3) med[k] = Market.FallbackMedian(b, k, Year);
                else
                {
                    var xs = new List<double>();
                    foreach (var p in counted) xs.Add(p.Axis[k]);
                    med[k] = Market.Median(xs);
                }
            }
            return med;
        }

        public double ValueMedian(Band b, int excludeId = -1)
        {
            var counted = Counted(b, excludeId);
            if (counted.Count < 3) return 1.0 / Market.Ref(b, Year);
            var xs = new List<double>();
            foreach (var p in counted) xs.Add(p.Review.Qx / Math.Max(1, p.Price));
            return Market.Median(xs);
        }

        // ---------------------------------------------------------------- mastery and world firsts

        public long UnitsWithTier(TrackId t, int tier) { return tier >= 0 && tier < 16 ? S.TierUnits[(int)t * 16 + tier] : 0; }

        public int MasteryLevel(TrackId t)
        {
            int top = S.Tiers[(int)t];
            long units = UnitsWithTier(t, top) + (top > 1 ? UnitsWithTier(t, top - 1) : 0);
            long[] th = { 20_000, 80_000, 250_000, 750_000, 2_000_000 };
            int lvl = 0;
            foreach (var x in th) if (units >= x) lvl++;
            return lvl;
        }

        /// <summary>The tier of each track a design uses (part tracks from the design, company tracks from the company).</summary>
        public int[] TiersUsed(Design d, bool player)
        {
            var t = new int[6];
            t[(int)TrackId.Silicon] = d.SocTier;
            t[(int)TrackId.Radio] = d.RadioTier;
            t[(int)TrackId.Display] = d.DisplayTier;
            t[(int)TrackId.Cells] = d.CellsTier;
            if (player)
            {
                t[(int)TrackId.Process] = S.Tiers[(int)TrackId.Process];
                t[(int)TrackId.Assembly] = S.Tiers[(int)TrackId.Assembly];
            }
            else
            {
                t[(int)TrackId.Process] = Frontier(TrackId.Process, S.Week - (int)(Defs.Rivals[d.Owner].LagYears * 52));
                t[(int)TrackId.Assembly] = Frontier(TrackId.Assembly, S.Week - (int)(Defs.Rivals[d.Owner].LagYears * 52));
            }
            return t;
        }

        // ---------------------------------------------------------------- rating a design right now

        /// <summary>Builds the rating input for a design launched now at a price (used at launch, for the focus group and counterfactuals).</summary>
        public RatingInput RatingInputFor(Design d, BenchResult b, double price, int excludeId, int owner)
        {
            var band = Market.BandOf(price, Year);
            var inp = new RatingInput { Price = price, Band = band, FracYear = FracYear };
            Array.Copy(b.Axis, inp.Axis, 5);
            inp.Medians = Medians(band, excludeId);
            inp.ValueMedian = ValueMedian(band, excludeId);
            inp.MissingMustHaves = Rating.MissingMustHaves(d, b, band, Year, inp.MissingNames);
            inp.ThrottleContext = b.ThrottleContext;

            // innovation
            int launches = 0;
            Product predecessor = null, lastSameBand = null;
            var lastRatings = new List<double>();
            for (int i = S.Products.Count - 1; i >= 0; i--)
            {
                var p = S.Products[i];
                if (p.Owner != owner || p.Review == null || p.Id == excludeId) continue;
                launches++;
                if (d.PredecessorId >= 0 && (p.Id == d.PredecessorId || p.Design.Id == d.PredecessorId)) predecessor = p;
                if (p.Band == (int)band)
                {
                    if (lastSameBand == null) lastSameBand = p;
                    if (lastRatings.Count < 3) lastRatings.Add(p.Review.R);
                }
            }
            inp.CompanyLaunchIndex = owner < 0 ? launches + 1 : 99;
            var used = TiersUsed(d, owner < 0);
            int firsts = 0;
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
                if (used[(int)t] > 1 && !S.WorldShipped.Contains((int)t * 16 + used[(int)t])) firsts++;
            inp.FirstEverTiers = firsts;
            if (predecessor != null)
            {
                var pu = TiersUsed(predecessor.Design, owner < 0);
                for (int t = 0; t < 6; t++) if (used[t] > pu[t]) inp.NewTierInLine = true;
                inp.NoRealUpgrade = predecessor.Review != null && Rating.Qx(b.Axis, inp.Medians, Market.Omega(band, FracYear)) < predecessor.Review.Qx * 1.10;
            }
            if (lastSameBand != null) inp.WeeksSinceSameBand = S.Week - lastSameBand.LaunchWeek;
            if (lastRatings.Count > 0) { double sum = 0; foreach (var r in lastRatings) sum += r; inp.AvgLastRatings = sum / lastRatings.Count; }
            // obsolete parts: a tier at least 4 years old with 2+ newer tiers available in the world
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
            {
                var td = Defs.Tier(t, used[(int)t]);
                if (td != null && Year - td.Year >= 4 && Frontier(t, S.Week) >= td.Tier + 2) inp.ObsoleteParts++;
            }
            if (owner < 0)
            {
                Product last = null;
                foreach (var p in S.Products) if (p.Owner < 0 && p.Review != null && p.Id != excludeId) last = p;
                inp.DefectReputation = last != null && last.DefectRate > 0.06;
                inp.Scandal = (S.Flags & FlagScandal) != 0;
                inp.Brand = S.Loyalty[(int)band];
            }
            else inp.Brand = S.Rivals[owner].Loyalty[(int)band];
            return inp;
        }

        public Review RateNow(Design d, double price, int excludeId = -1)
        {
            var b = Evaluate(d);
            return Rating.Compute(RatingInputFor(d, b, price, excludeId, d.Owner));
        }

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
