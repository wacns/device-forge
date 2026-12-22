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
                    if (p.Review != null && p.Review.Omega == null) p.Review.Omega = new double[0];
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
                // a company already past the ending is not interrupted by it
                if (S.Week >= (FirstEraEnd + 1 - Defs.StartYear) * Defs.WeeksPerYear) S.EraEnd = EraEndState.KeptPlaying;
                S.SaveVersion = 4;
            }
            RepairPeople();
            RepairTech();
            if (S.SaveVersion < 5)
            {
                MigrateTech();
                MigratePeople();
                S.SaveVersion = 5;
            }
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
            if (o.Tutorial) s.TutorialMode = (int)TutorialModes.On;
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
            SetupPeople();
            S.People.Rp = Defs.StartRp;
            var pip = TutorialOn ? Bench.Pip1Unfinished() : Bench.Pip1();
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
            // each phone's index was measured against buyers at its own price, so its price is weighed against theirs too
            foreach (var p in counted) xs.Add(p.Review.Qx * Market.RefAt(p.Price, Year) / Math.Max(1, p.Price));
            return Market.Median(xs) / Market.Ref(b, Year);
        }

        /// <summary>
        /// What buyers at a price compare a phone with today: the band's figures, sliding into the neighbour band's
        /// between the two reference prices (see <see cref="Market.Between"/>). Judge one phone with this, not with
        /// Medians(band) and ValueMedian(band), which describe a whole band.
        /// </summary>
        public Shelf ShelfAt(double price, int excludeId = -1) { return ShelfIn(Bands(excludeId), price); }

        /// <summary>What each band expects this week, put in order: see <see cref="Bands"/>.</summary>
        private sealed class BandShelf { public double[][] Medians; public double[] ValueMedian; }

        /// <summary>
        /// The live figures of the three bands. Buyers of a dearer band never expect less than those of a cheaper one, on
        /// any axis or in quality for its price; without that a few odd launches could make a cheaper phone look worse.
        /// </summary>
        private BandShelf Bands(int excludeId)
        {
            var t = new BandShelf { Medians = new double[3][], ValueMedian = new double[3] };
            for (int b = 0; b < 3; b++)
            {
                t.Medians[b] = Medians((Band)b, excludeId);
                t.ValueMedian[b] = ValueMedian((Band)b, excludeId);
                if (b == 0) continue;
                for (int k = 0; k < 5; k++) t.Medians[b][k] = Math.Max(t.Medians[b][k], t.Medians[b - 1][k]);
                t.ValueMedian[b] = Math.Max(t.ValueMedian[b], t.ValueMedian[b - 1] * Market.Ref((Band)(b - 1), Year) / Market.Ref((Band)b, Year));
            }
            return t;
        }

        private Shelf ShelfIn(BandShelf t, double price)
        {
            Band b, o; double w;
            Market.Between(price, Year, out b, out o, out w);
            int i = (int)b, j = (int)o;
            var s = new Shelf { Band = b, OtherBand = j, OtherShare = w, Medians = (double[])t.Medians[i].Clone(), Omega = Market.Omega(b, FracYear), ValueMedian = t.ValueMedian[i], PocketCm3 = Defs.PocketCm3[i] };
            if (w <= 0) return s;
            var om = Market.Omega(o, FracYear);
            for (int k = 0; k < 5; k++)
            {
                s.Medians[k] = Slide(s.Medians[k], t.Medians[j][k], w);
                s.Omega[k] += w * (om[k] - s.Omega[k]);
            }
            s.ValueMedian = Slide(s.ValueMedian, t.ValueMedian[j], w);
            s.PocketCm3 += w * (Defs.PocketCm3[j] - s.PocketCm3);
            return s;
        }

        private static double Slide(double a, double b, double w) { return a <= 0 || b <= 0 ? a : Math.Exp(Math.Log(a) * (1 - w) + Math.Log(b) * w); }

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
            return RatingInputFor(d, b, price, excludeId, owner, S.Week);
        }

        /// <summary>The same for a launch in a later week against today's shelf: only the time since the last phone in its band moves.</summary>
        private RatingInput RatingInputFor(Design d, BenchResult b, double price, int excludeId, int owner, int atWeek)
        {
            var shelf = ShelfAt(price, excludeId);
            var band = shelf.Band;
            var other = (Band)shelf.OtherBand;
            double part = shelf.OtherShare;
            var inp = new RatingInput { Price = price, Band = band, FracYear = FracYear, OtherBand = shelf.OtherBand, OtherShare = part };
            Array.Copy(b.Axis, inp.Axis, 5);
            inp.Medians = shelf.Medians;
            inp.Omega = shelf.Omega;
            inp.ValueMedian = shelf.ValueMedian;
            inp.Volume = b.Volume; inp.PocketCm3 = shelf.PocketCm3;
            inp.MissingMustHaves = Missing(d, b, band, other, part, inp.MissingNames);
            inp.ThrottleContext = b.ThrottleContext;

            // innovation
            int launches = 0;
            Product predecessor = null;
            var last = new Product[3];
            var ratingSum = new double[3]; var ratingCount = new int[3];
            for (int i = S.Products.Count - 1; i >= 0; i--)
            {
                var p = S.Products[i];
                if (p.Owner != owner || p.Review == null || p.Id == excludeId) continue;
                launches++;
                if (d.PredecessorId >= 0 && (p.Id == d.PredecessorId || p.Design.Id == d.PredecessorId)) predecessor = p;
                if (last[p.Band] == null) last[p.Band] = p;
                if (ratingCount[p.Band] < 3) { ratingCount[p.Band]++; ratingSum[p.Band] += p.Review.R; }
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
                // both phones against today's shelf; the mark fades in between +10% and +5%, so a dollar never flips it
                double was = Rating.Qx(predecessor.Axis, inp.Medians, inp.Omega), now = Rating.Qx(b.Axis, inp.Medians, inp.Omega);
                double gain = was > 0 ? now / was - 1 : 1;
                inp.NoRealUpgrade = gain < 0.10;
                inp.NoUpgradeShare = Rating.Clamp((0.10 - gain) / 0.05, 0, 1);
            }
            // the last phone in this band marks the next one down for 26 weeks; between two bands, both count by their part
            double fresh = Math.Max(0, 1 - WeeksSince(last[(int)band], atWeek) / SameBandWeeks);
            if (part > 0) fresh += part * (Math.Max(0, 1 - WeeksSince(last[(int)other], atWeek) / SameBandWeeks) - fresh);
            inp.WeeksSinceSameBand = fresh > 0 ? SameBandWeeks * (1 - fresh) : 999;
            double over = Expect(ratingSum[(int)band], ratingCount[(int)band]);
            if (part > 0) over += part * (Expect(ratingSum[(int)other], ratingCount[(int)other]) - over);
            inp.AvgLastRatings = over > 0 ? 7 + over : 0;
            // obsolete parts: a tier at least 4 years old with 2+ newer tiers available in the world
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
            {
                var td = Defs.Tier(t, used[(int)t]);
                if (td != null && Year - td.Year >= 4 && Frontier(t, S.Week) >= td.Tier + 2) inp.ObsoleteParts++;
            }
            if (owner < 0)
            {
                Product newest = null;
                foreach (var p in S.Products) if (p.Owner < 0 && p.Review != null && p.Id != excludeId) newest = p;
                inp.DefectReputation = newest != null && newest.DefectRate > 0.06;
                inp.Scandal = (S.Flags & FlagScandal) != 0;
            }
            var loyalty = owner < 0 ? S.Loyalty : S.Rivals[owner].Loyalty;
            inp.Brand = loyalty[(int)band] + part * (loyalty[(int)other] - loyalty[(int)band]);
            return inp;
        }

        private static double WeeksSince(Product p, int week) { return p == null ? 999 : week - p.LaunchWeek; }
        private static double Expect(double sum, int n) { return n > 0 ? Math.Max(0, sum / n - 7) : 0; }

        private double Missing(Design d, BenchResult b, Band band, Band other, double part, List<string> names)
        {
            double m = Rating.MissingMustHaves(d, b, band, Year, names);
            if (part > 0) m += part * (Rating.MissingMustHaves(d, b, other, Year, null) - m);
            return m;
        }

        /// <summary>
        /// Live shelf appeal of a phone on sale at a price (§7.3), as Sales uses it: judged by the buyers of the band it
        /// was launched in, up to that band's edges; a cut below the edge is simply better value.
        /// </summary>
        public double LiveAppeal(Product p, double price)
        {
            if (p.Review == null) return 5.5;
            var s = ShelfAt(BandPrice(p, price));
            return Appeal(p, price, s);
        }

        private double Appeal(Product p, double price, Shelf s)
        {
            double missing = Missing(p.Design, Evaluate(p.Design), s.Band, (Band)s.OtherBand, s.OtherShare, null);
            return Rating.ShelfAppeal(p.Review, p.Axis, price, s.Band, FracYear, s.Medians, s.ValueMedian, missing, s.Omega);
        }

        /// <summary>A price held inside the band the phone was launched in.</summary>
        private double BandPrice(Product p, double price)
        {
            var b = (Band)p.Band;
            return Math.Max(Market.Lo(b, Year), Math.Min(Market.Hi(b, Year), price));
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
