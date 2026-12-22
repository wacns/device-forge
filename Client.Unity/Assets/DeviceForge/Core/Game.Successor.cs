using System;

namespace DeviceForge.Core
{
    /// <summary>An ageing best seller with nothing following it yet (see <see cref="Game.SuccessorDue"/>).</summary>
    public sealed class SuccessorHint
    {
        public Product Product;       // the player's best-selling phone on sale
        public Design OnBench;        // an unlocked design that already succeeds it, or null
        public int WeeksOnSale;
        public double RecentAverage;  // units a week over the last 4 weeks
        public bool PastPeak;         // sales are well under their best week (false: it is simply getting old)
    }

    /// <summary>
    /// What a follow-up phone would score on today's shelf, launched now and launched once the
    /// "second phone in the same band" markdown has run out. Both use today's competitors, so they are
    /// estimates: say "about", give the date, and say "at today's shelf".
    /// </summary>
    public sealed class SuccessorEstimate
    {
        public double Now;            // rating if it launched this week (RateNow of the copy)
        public double Later;          // the same phone from LaterWeek on
        public int LaterWeek;         // first week without the markdown (the current week when there is none)
        public int EarliestWeek;      // first week it could really be on sale: prototype and first batch, started today
        public Band Band;
        public bool Legal;            // the changed board passes every hard rule
        public Review NowReview, LaterReview;

        /// <summary>Whether waiting changes the score, so the date has to be shown.</summary>
        public bool Waits { get { return Later - Now >= 0.05; } }
    }

    public sealed partial class Game
    {
        /// <summary>Weeks after a launch during which another phone in the same band is marked down (§8.1).</summary>
        public const int SameBandWeeks = 26;

        public const int SuccessorAgeWeeks = 16, SuccessorSlumpWeeks = 8;
        public const double SuccessorSlumpShare = 0.6;

        /// <summary>
        /// The one phone that needs a follow-up now, or null. Holds when the best-selling player phone on
        /// sale is old (16 weeks) or slumping (after 8 weeks, its 4-week average is under 60% of its best
        /// week and the shelf is not empty), nothing is being prototyped or waiting to launch, and no
        /// phone on sale already succeeds it. A pure query.
        /// </summary>
        public SuccessorHint SuccessorDue()
        {
            Product best = null; double bestAvg = -1;
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0) continue;
                if (p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready) return null;
                if (p.Stage != (int)ProductStage.OnSale || p.LaunchWeek < 0) continue;
                double avg = AvgUnits(p, 4);
                if (avg > bestAvg) { bestAvg = avg; best = p; }
            }
            if (best == null) return null;
            foreach (var p in S.Products)
                if (p.Owner < 0 && OnSale(p) && p.Design != null && Succeeds(p.Design, best)) return null;

            int weeks = S.Week - best.LaunchWeek;
            // an empty shelf sells nothing whatever the demand: that is a stock problem, not an old phone
            bool starved = best.StockOutWeeks > 0 || best.Stock <= best.BulkReserved;
            bool slump = weeks >= SuccessorSlumpWeeks && !starved && bestAvg < SuccessorSlumpShare * best.PeakUnits;
            if (!slump && weeks < SuccessorAgeWeeks) return null;
            return new SuccessorHint { Product = best, OnBench = SuccessorOnBench(best.Design.Id), WeeksOnSale = weeks, RecentAverage = bestAvg, PastPeak = slump };
        }

        private static bool Succeeds(Design d, Product p)
        {
            return d.PredecessorId >= 0 && (d.PredecessorId == p.Id || d.PredecessorId == p.Design.Id);
        }

        /// <summary>The newest unlocked player design that succeeds this design (or the phone built from it), or null. Changes nothing.</summary>
        public Design SuccessorOnBench(int designId)
        {
            for (int i = S.Designs.Count - 1; i >= 0; i--)
            {
                var d = S.Designs[i];
                if (d.Owner >= 0 || d.Locked || d.PredecessorId < 0) continue;
                if (d.PredecessorId == designId) return d;
                foreach (var p in S.Products) if (p.Owner < 0 && p.Id == d.PredecessorId && p.Design.Id == designId) return d;
            }
            return null;
        }

        /// <summary>
        /// Opens the successor of a design: the unlocked copy already on the bench, or a new Duplicate.
        /// Never makes a second copy. Call it only from a player's tap.
        /// </summary>
        public Design StartSuccessor(int designId, out bool existed)
        {
            var d = SuccessorOnBench(designId);
            existed = d != null;
            return d ?? Duplicate(designId);
        }

        /// <summary>
        /// The successor of a phone. A new copy is planned at the price the phone was launched at (the locked design keeps the
        /// price from before the launch), so it scores what <see cref="EstimateSuccessor(Product, Action{Design})"/> said.
        /// </summary>
        public Design StartSuccessor(Product p, out bool existed)
        {
            var d = StartSuccessor(p.Design.Id, out existed);
            if (d != null && !existed) d.PlannedPrice = p.Design.PlannedPrice;
            return d;
        }

        /// <summary>The design Duplicate would make, without adding it to the game or using an id.</summary>
        public Design PreviewSuccessor(Design source)
        {
            var d = FreshCopy(source);
            d.PredecessorId = source.Id;
            return d;
        }

        /// <summary>The rating input for a design launched in a later week, against today's shelf: only the time since the last phone in its band moves.</summary>
        public RatingInput RatingInputAt(Design d, BenchResult b, double price, int week)
        {
            var inp = RatingInputFor(d, b, price, -1, d.Owner);
            if (inp.WeeksSinceSameBand < 999) inp.WeeksSinceSameBand += Math.Max(0, week - S.Week);
            return inp;
        }

        /// <summary>First week a new player phone at this price is not marked down for following another one in its band (the current week when nothing is).</summary>
        public int CooldownEnds(double price)
        {
            int band = (int)Market.BandOf(price, Year);
            for (int i = S.Products.Count - 1; i >= 0; i--)
            {
                var p = S.Products[i];
                if (p.Owner < 0 && p.Review != null && p.Band == band) return Math.Max(S.Week, p.LaunchWeek + SameBandWeeks);
            }
            return S.Week;
        }

        /// <summary>
        /// What the next phone would score: a copy of <paramref name="source"/> with <paramref name="change"/>
        /// applied (null for none), at a price, now and once the same-band markdown is over. Now equals RateNow
        /// for the design the player gets from StartSuccessor and the same change. A pure query: no design is created.
        /// </summary>
        public SuccessorEstimate EstimateSuccessor(Design source, Action<Design> change, double price)
        {
            var d = PreviewSuccessor(source);
            if (change != null) change(d);
            return EstimateLaunch(d, price);
        }

        /// <summary>The estimate for a phone's successor at the price the phone was launched at: the design StartSuccessor(phone) gives.</summary>
        public SuccessorEstimate EstimateSuccessor(Product p, Action<Design> change)
        {
            return EstimateSuccessor(p.Design, change, p.Design.PlannedPrice);
        }

        /// <summary>The same estimate for a design already on the bench.</summary>
        public SuccessorEstimate EstimateLaunch(Design d, double price)
        {
            var b = Evaluate(d);
            int later = CooldownEnds(price);
            var now = Rating.Compute(RatingInputAt(d, b, price, S.Week));
            var then = later > S.Week ? Rating.Compute(RatingInputAt(d, b, price, later)) : now;
            return new SuccessorEstimate
            {
                Now = now.R, Later = then.R, LaterWeek = later, Legal = b.Legal, Band = Market.BandOf(price, Year),
                EarliestWeek = S.Week + Math.Max(PrototypeWeeks(d), LeadTime(Defs.MinBatch, false)),
                NowReview = now, LaterReview = then,
            };
        }
    }
}
