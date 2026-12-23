using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>What the shops' usual phone of a band looks like now: technology one year old, the band's price (docs/DEPTH.md 6). A copy, new every January and July.</summary>
        public Design TypicalPhone(Band b) { return Drafting.Typical(b, S.Week).Design.Clone(); }

        /// <summary>
        /// A new design on the bench with a phone's board and parts one generation older, planned one price step lower.
        /// It follows no phone: it stands beside its sister. Null when the phone does not exist.
        /// </summary>
        public Design CheaperSister(int productId)
        {
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0 || p.Design == null) return null;
            var d = NewDesign(p.Design);
            d.PredecessorId = -1;
            string error;
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                int least = line == LineId.Body ? Design.BodyFor(d.Input) : line == LineId.Screen ? Bench.ScreenFor(d.Input) : 1;
                if (d.Gen(line) - 1 >= least) SetGen(d, line, d.Gen(line) - 1, out error);
            }
            d.Parts.RemoveAll(x => Bench.PartRule((PartKind)x.Kind, d) != null);   // a second chip the older memory cannot have
            d.PlannedPrice = Math.Max(19, Math.Round(p.Price * 0.7 / 10) * 10 - 1);   // never a gift, however low the first one was cut
            return d;
        }

        /// <summary>The generations that open in a year, in order of date.</summary>
        public static List<GenDef> Dawning(int year)
        {
            var l = new List<GenDef>();
            for (int i = 0; i < Lines.Count; i++)
                for (int g = i == (int)LineId.Camera ? 1 : 2; g <= Lines.All[i].Gens; g++)
                    if (Lines.Gen((LineId)i, g).Year == year) l.Add(Lines.Gen((LineId)i, g));
            l.Sort((a, b) => a.Month != b.Month ? a.Month.CompareTo(b.Month) : a.Line.CompareTo(b.Line));
            return l;
        }

        // ---------------------------------------------------------------- what buyers compare with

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

        /// <summary>From this year the usual phone, not a growth curve, says what a band expects.</summary>
        public const int TypicalFrom = 2003;

        public double[] Medians(Band b, int excludeId = -1) { return MediansOf(b, Counted(b, excludeId)); }

        private double[] MediansOf(Band b, List<Product> counted)
        {
            var med = new double[5];
            var xs = new List<double>(counted.Count + 3);
            if (Year >= TypicalFrom)
            {
                // too few launches: the shops' usual phone stands in for the missing ones, and holds the rest within reason
                var usual = Drafting.Typical(b, S.Week).Axis;
                for (int k = 0; k < 5; k++)
                {
                    xs.Clear();
                    foreach (var p in counted) xs.Add(p.Axis[k]);
                    while (xs.Count < 3) xs.Add(usual[k]);
                    med[k] = Rating.Clamp(Market.Median(xs), 0.8 * usual[k], 1.25 * usual[k]);
                }
                return med;
            }
            for (int k = 0; k < 5; k++)
            {
                if (counted.Count < 3) med[k] = Market.FallbackMedian(b, k, Year);
                else
                {
                    xs.Clear();
                    foreach (var p in counted) xs.Add(p.Axis[k]);
                    med[k] = Market.Median(xs);
                }
            }
            return med;
        }

        public double ValueMedian(Band b, int excludeId = -1) { return ValueMedianOf(b, Counted(b, excludeId)); }

        private double ValueMedianOf(Band b, List<Product> counted)
        {
            if (counted.Count < 3 && Year < TypicalFrom) return 1.0 / Market.Ref(b, Year);
            var xs = new List<double>(counted.Count + 3);
            for (int i = counted.Count; i < 3; i++) xs.Add(1);   // the usual phone at the band's price
            // each phone's index was measured against buyers at its own price, so its price is weighed against theirs too
            foreach (var p in counted) xs.Add(p.Review.Qx * Market.RefAt(p.Price, Year) / Math.Max(1, p.Price));
            double v = Market.Median(xs);
            if (Year >= TypicalFrom) v = Rating.Clamp(v, 0.9, 1.10);   // held near the usual phone at the usual price, or a price war would redefine the shelf
            return v / Market.Ref(b, Year);
        }

        /// <summary>
        /// What buyers at a price compare a phone with today: the band's figures, sliding into the neighbour band's
        /// between the two reference prices (see <see cref="Market.Between"/>). Judge one phone with this, not with
        /// Medians(band) and ValueMedian(band), which describe a whole band.
        /// </summary>
        public Shelf ShelfAt(double price, int excludeId = -1) { return ShelfIn(Bands(excludeId), price); }

        /// <summary>Today's shelf held still, to ask it about many prices quickly. Good until something is launched, a price moves or a week passes.</summary>
        public Func<double, Shelf> ShelfNow() { var t = Bands(-1); return price => ShelfIn(t, price); }

        /// <summary>What each band expects this week, put in order: see <see cref="Bands"/>.</summary>
        private sealed class BandShelf { public double[][] Medians; public double[] ValueMedian; }

        /// <summary>
        /// The live figures of the three bands. Buyers of a dearer band never expect less than those of a cheaper one, on
        /// any axis or in quality for its price; without that a few odd launches could make a cheaper phone look worse.
        /// </summary>
        private BandShelf Bands(int excludeId)
        {
            if (excludeId >= 0) return WorkOutBands(excludeId);
            long mark = BandsMark();
            if (_bands == null || mark != _bandsMark) { _bands = WorkOutBands(-1); _bandsMark = mark; }
            return _bands;
        }

        // The figures of the whole shelf are asked for many times a week (price curves, designers) and change with a launch, a
        // price or the week. They are kept until one of those moves. Nobody may write into them.
        private BandShelf _bands;
        private long _bandsMark;

        private long BandsMark()
        {
            unchecked
            {
                long h = 17 + S.Week;
                foreach (var p in S.Products)
                {
                    if (p.LaunchWeek < 0 || S.Week - p.LaunchWeek > 52 || p.Review == null) continue;
                    h = h * 1000003 + p.Id;
                    h = h * 1000003 + p.LaunchWeek * 4 + p.Band;
                    h = h * 1000003 + BitConverter.DoubleToInt64Bits(p.Price);
                }
                return h;
            }
        }

        private BandShelf WorkOutBands(int excludeId)
        {
            var t = new BandShelf { Medians = new double[3][], ValueMedian = new double[3] };
            for (int b = 0; b < 3; b++)
            {
                var counted = Counted((Band)b, excludeId);
                t.Medians[b] = MediansOf((Band)b, counted);
                t.ValueMedian[b] = ValueMedianOf((Band)b, counted);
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
            inp.Volume = b.Volume; inp.PocketCm3 = shelf.PocketCm3 * (d.Input == (int)InputKind.Fold ? Defs.FoldPocket : 1);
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
            foreach (var line in PartLines)
            {
                int g = UsedGen(d, line);
                if (g > (line == LineId.Camera ? 0 : 1) && !S.Tech.Shipped.Contains(TechKey(line, g))) inp.FirstEverTiers++;
            }
            inp.ObsoleteParts = ObsoleteParts(d, S.Week);
            if (predecessor != null)
            {
                for (int i = 0; i < Lines.Count; i++) if (UsedGen(d, (LineId)i) > UsedGen(predecessor.Design, (LineId)i)) inp.NewTierInLine = true;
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
            if (owner < 0)
            {
                Dominated(inp, d, b, band, other, part);
                Product newest = null;
                foreach (var p in S.Products) if (p.Owner < 0 && p.Review != null && p.Id != excludeId) newest = p;
                inp.DefectReputation = newest != null && newest.DefectRate > 0.06;
                inp.Scandal = (S.Flags & FlagScandal) != 0;
            }
            var loyalty = owner < 0 ? S.Loyalty : S.Rivals[owner].Loyalty;
            inp.Brand = loyalty[(int)band] + part * (loyalty[(int)other] - loyalty[(int)band]);
            return inp;
        }

        /// <summary>
        /// Nobody better may score worse (docs/DEPTH.md 6): collects the rival phones this one beats or equals on every axis for
        /// no more money. The claim fades in as the price comes down to the rival's and as the last axis catches up, so
        /// neither a dollar nor a point ever flips a score.
        /// </summary>
        private void Dominated(RatingInput inp, Design d, BenchResult b, Band band, Band other, double part)
        {
            double bulk = Rating.BulkPenalty(inp.Volume, inp.PocketCm3);
            foreach (var q in S.Products)
            {
                if (q.Owner < 0 || !OnSale(q) || q.Review == null || q.LaunchWeek > S.Week) continue;
                double w = Rating.Clamp((1.10 * q.Price - inp.Price) / (0.10 * q.Price), 0, 1);
                for (int k = 0; k < 5 && w > 0; k++) w = Math.Min(w, Rating.Clamp((b.Axis[k] / Math.Max(1e-6, q.Axis[k]) - 0.95) / 0.05, 0, 1));
                w = Math.Min(w, Rating.Clamp(1 - 5 * (q.Review.Bulk - bulk), 0, 1));   // not when it is bigger for a pocket
                if (w <= 0) continue;
                if (inp.MissingMustHaves > 0) w = Math.Min(w, Rating.Clamp(1 - 3 * (inp.MissingMustHaves - Missing(q.Design, Evaluate(q.Design), band, other, part, null)), 0, 1));
                inp.Beaten.Add(new KeyValuePair<double, double>(q.Reff, w));
            }
        }

        /// <summary>Parts reviewers call old: a generation at least 4 years old with two newer ones in the world.</summary>
        public static int ObsoleteParts(Design d, int week)
        {
            int n = 0;
            foreach (var line in PartLines)
            {
                int g = UsedGen(d, line);
                if (g > 0 && Market.YearOf(week) - Lines.Gen(line, g).Year >= 4 && Lines.Frontier(line, week) >= g + 2) n++;
            }
            return n;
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
    }
}
