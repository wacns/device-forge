using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Client-side mirrors of the market formulas the Products screen, the Launch modal and the Order
    /// modal draw (GAME_DESIGN §7.3, §7.4, §9). Core keeps the share utility private, so the pieces
    /// needed for curves and the "Where did my sales go?" breakdown are re-derived here from public
    /// data. They follow the Core formulas term for term; where they approximate, the UI says so.
    /// </summary>
    public static class ProductsMath
    {
        // ---------------------------------------------------------------- awareness (§7.4)

        /// <summary>p_mkt = 0.04 × (1 − e^(−M / (0.30 × D))): weekly reach bought by marketing.</summary>
        public static double PMkt(double weekly, double demand)
        {
            if (demand <= 0) return 0;
            return 0.04 * (1 - Math.Exp(-Math.Max(0, weekly) / (0.30 * demand)));
        }

        /// <summary>Extra weekly reach (p) from the next $1k a week of marketing.</summary>
        public static double NextThousand(double weekly, double demand) { return PMkt(weekly + 1000, demand) - PMkt(weekly, demand); }

        /// <summary>Spend that buys 95% of the reachable p_mkt: past it, money is mostly wasted.</summary>
        public static double SaturationSpend(double demand) { return 0.30 * demand * 3.0; }

        public static double Fresh(int age) { return -1.0 * Rating.Clamp((age - 13) / 52.0, 0, 1); }

        public static double Demand(int band, int week) { return Market.Demand((Band)band, week); }

        // ---------------------------------------------------------------- share model (§7.3)

        /// <summary>Utility of a product listed in band b at a week (mirrors Game.Utility).</summary>
        public static double Utility(Game g, Product p, int b, int week) { return Utility(g, p, b, week, p.Price, p.Reff); }

        /// <summary>The same utility with the price and shelf appeal swapped (what-if previews).</summary>
        public static double Utility(Game g, Product p, int b, int week, double price, double reff)
        {
            double e = Defs.Segments[b].Elasticity;
            double refP = Market.Ref((Band)b, Market.YearOf(week));
            double loyalty = p.Owner < 0 ? g.S.Loyalty[b] : g.S.Rivals[p.Owner].Loyalty[b];
            int age = week - p.LaunchWeek;
            double handicap = g.BandHandicap(p, b, price);
            return 0.9 * (reff - 5.5) - e * Math.Log(Math.Max(1, price) / refP) + loyalty + Fresh(age) + p.Bundle - handicap;
        }

        /// <summary>
        /// Weekly units the share model would give a product on sale at another price, staying listed in
        /// its launch band, with shelf appeal re-judged at that price (V moves with price).
        /// </summary>
        public static double UnitsAtPrice(Game g, Product p, double price)
        {
            return g.UnitsAtPrice(p, price);
        }

        /// <summary>
        /// The focus group's estimate at any price without the price-seeded noise jumping dollar to dollar:
        /// the true rating at that price plus the group's error measured once at an anchor price. The error
        /// scales with the width bought, as Core's noise N(0, w/3) does for the same seed.
        /// </summary>
        public static KeyValuePair<double, double> SteadyFocus(Game g, Design d, double price, double anchor, int level)
        {
            var at = g.FocusGroup(d, anchor, level);
            double offset = at.Key - g.RateNow(d, anchor).R;
            return new KeyValuePair<double, double>(Rating.Clamp(g.RateNow(d, price).R + offset, 1, 10), at.Value);
        }

        /// <summary>The focus group's error (estimate minus truth) at the anchor price, to add to a true rating.</summary>
        public static double FocusOffset(Game g, Design d, double anchor, int level)
        {
            return g.FocusGroup(d, anchor, level).Key - g.RateNow(d, anchor).R;
        }

        public static double Weight(Game g, Product p, int b, int week) { return Math.Max(0.0001, p.A) * Math.Exp(Utility(g, p, b, week)); }

        /// <summary>The weight of buying nothing or from an unnamed small maker (Market.Outside, as Sales uses it), plus every other product.</summary>
        public static double Rest(Game g, Product own, int b, int week)
        {
            double rest = Math.Exp(Market.Outside(week));
            foreach (var p in g.S.Products)
            {
                if (p == own || !g.OnSale(p) || p.LaunchWeek > week) continue;
                rest += Weight(g, p, b, week);
            }
            return rest;
        }

        /// <summary>Units the model wants for a product this week across its own and adjacent bands (before stock limits).</summary>
        public static double Wanted(Game g, Product p, int week)
        {
            double total = 0;
            for (int b = 0; b < 3; b++)
            {
                double w = Weight(g, p, b, week);
                total += Demand(b, week) * w / (w + Rest(g, p, b, week));
            }
            return total;
        }

        /// <summary>Weekly units lost to one rival product: the share model re-run without it (own band only).</summary>
        public static double LostTo(Game g, Product own, Product rival, int week)
        {
            int b = own.Band;
            double a = Weight(g, own, b, week);
            double rest = Rest(g, own, b, week);
            double wj = Weight(g, rival, b, week);
            double d = Demand(b, week);
            return Math.Max(0, d * a / (a + rest - wj) - d * a / (a + rest));
        }

        /// <summary>The live shelf-appeal parts that move week to week (Q, V, M), as Rating.ShelfAppeal computes them.</summary>
        public static void ShelfTerms(Game g, Product p, out double q, out double v, out double m)
        {
            // judged as Sales does: by the buyers at its price, held inside the band it was launched in
            var own = (Band)p.Band;
            var shelf = g.ShelfAt(Math.Max(Market.Lo(own, g.Year), Math.Min(Market.Hi(own, g.Year), p.Price)));
            double qx = Rating.Qx(p.Axis, shelf.Medians, shelf.Omega);
            q = Rating.Clamp(1.5 * Math.Log(Math.Max(1e-6, qx), 2), -2, 1.5);
            double x = shelf.ValueMedian > 0 && p.Price > 0 ? (qx / p.Price) / shelf.ValueMedian : 1;
            v = Rating.Clamp(2 * Math.Tanh(1.5 * (x - 1)), -2, 2);
            var b = g.Evaluate(p.Design);
            double missing = Rating.MissingMustHaves(p.Design, b, shelf.Band, g.Year, null);
            if (shelf.OtherShare > 0) missing += shelf.OtherShare * (Rating.MissingMustHaves(p.Design, b, (Band)shelf.OtherBand, g.Year, null) - missing);
            m = Math.Max(-1.8, -0.6 * missing);
        }

        // ---------------------------------------------------------------- forecasts

        /// <summary>
        /// Weekly units for the next <paramref name="weeks"/> weeks: awareness grows by the Bass rule
        /// (§7.4) with the venue push for 4 weeks, Fresh fades the product after 13 weeks, and demand
        /// follows the season. Units come from Game.ForecastUnits against today's rival shelf.
        /// </summary>
        public static double[] Weekly(Game g, Design d, BenchResult b, double price, double a0, double shelf, int venue, double marketing, int startAge, int startWeek, int weeks)
        {
            var res = new double[weeks];
            int band = (int)Market.BandOf(price, g.Year);
            double dNow = Math.Max(1, Demand(band, g.S.Week));
            double a = a0;
            double vp = Defs.Venues[Math.Max(0, Math.Min(Defs.Venues.Length - 1, venue))].P;
            for (int t = 0; t < weeks; t++)
            {
                int age = startAge + t;
                int wk = startWeek + t;
                double dT = Demand(band, wk);
                double r = shelf + Fresh(age) / 0.9;          // Fresh enters U as 0.9 × rating points
                res[t] = Math.Max(0, g.ForecastUnits(d, b, price, a, r) * dT / dNow);
                double p = (age < 4 ? vp : 0) + PMkt(marketing, dT) + 0.005;
                double q = 0.02 * Math.Max(0, shelf - 4);
                double delta = age > 26 ? (marketing > 0 ? 0.0075 : 0.015) : 0;
                a = Rating.Clamp(a + (p + q * a) * (1 - a) - delta * a, 0, 1);
            }
            return res;
        }

        public static double[] Cumulative(double[] weekly)
        {
            var c = new double[weekly.Length];
            double s = 0;
            for (int i = 0; i < weekly.Length; i++) { s += weekly[i]; c[i] = s; }
            return c;
        }

        /// <summary>The rating a focus-group range implies at the 10th / 90th percentile: noise is N(0, w/3) (§8.5).</summary>
        public static double Percentile(double mid, double width, double z) { return Rating.Clamp(mid + z * width / 3.0, 1, 10); }

        /// <summary>The share model's R_eff leaves out the brand term that Loyalty already adds (§7.3).</summary>
        public static double ShelfFromRating(Game g, double rating, int band) { return rating - Rating.Clamp(g.S.Loyalty[band], 0, 0.5); }

        public static string Pct(double v, string fmt = "0.0") { return (v * 100).ToString(fmt) + "%"; }

        public static string Signed(double v, string fmt = "0") { return (v >= 0 ? "+" : "−") + Math.Abs(v).ToString(fmt); }

        public static string SignedUnits(double v) { return (v >= 0 ? "+" : "−") + Game.Units(Math.Abs(Math.Round(v))); }

        // ---------------------------------------------------------------- focus-group purchases

        /// <summary>The focus-group level bought for a product (0 free .. 3), saved on the product by Core.</summary>
        public static int Focus(Game g, int productId) { return g.FocusLevel(productId); }

        /// <summary>The price the focus group's error is measured at: the design's planned price.</summary>
        public static double Anchor(Product p) { return Math.Max(1, Math.Round(p.Design.PlannedPrice > 0 ? p.Design.PlannedPrice : p.Price)); }

        /// <summary>The rating estimate for a product at a price: the stored commit estimate, or the focus group now.</summary>
        public static KeyValuePair<double, double> Estimate(Game g, Product p, double price)
        {
            if (SellUi.Reviewed(p)) return new KeyValuePair<double, double>(p.Review.R, 0);
            if (p.LaunchCommitted) return new KeyValuePair<double, double>(p.EstMid, p.EstWidth);
            return SteadyFocus(g, p.Design, price, Anchor(p), Focus(g, p.Id));
        }
    }

    /// <summary>
    /// What advertising costs in a market of a size. A flyer campaign that reached half of the first garage's buyers is a drop in
    /// the ocean twenty years later, so the three campaigns grow with the number of buyers; in the first years they are the sums of 0.2.0.
    /// </summary>
    public static class SellAds
    {
        private static readonly double[] First = { 0, 4000, 12000, 24000 }, Reach = { 0, 0.2, 0.6, 1.2 };   // dollars a week; dollars a buyer

        private static double Round(double v)
        {
            double step = v < 20_000 ? 500 : v < 100_000 ? 1000 : 5000;
            return Math.Round(v / step) * step;
        }

        /// <summary>What a campaign costs a week: 0 none, 1 flyers, 2 posters, 3 billboards.</summary>
        public static double Cost(int campaign, int band, int week)
        {
            int i = Math.Max(0, Math.Min(3, campaign));
            // the buyers of a normal week, so that a price does not jump with the season
            double buyers = Market.Demand((Band)band, week) / Market.Season(Market.WeekOfYear(week));
            return Math.Max(First[i], Round(Reach[i] * buyers));
        }

        /// <summary>Which campaign a weekly sum is.</summary>
        public static int Campaign(double perWeek, int band, int week)
        {
            if (perWeek <= 0) return 0;
            return perWeek <= Cost(1, band, week) * 1.25 ? 1 : perWeek <= Cost(2, band, week) * 1.67 ? 2 : 3;
        }

        /// <summary>The sum past which nothing more is gained.</summary>
        public static double Most(int band, int week) { return Math.Max(100_000, Cost(3, band, week) * 2.5); }
    }

    /// <summary>
    /// Batch sizes for a company of a size: 2,000 boxes in the garage, hundreds of thousands on the campus. Steps are round
    /// numbers about a twentieth of the usual order.
    /// </summary>
    public static class SellBatch
    {
        public static int Step(double usual)
        {
            int[] steps = { 1000, 2000, 5000, 10_000, 20_000, 50_000 };
            foreach (int s in steps) if (usual <= s * 24) return s;
            return 100_000;
        }

        public static int Most(Game g, double usual) { return (int)Math.Max(60_000, Math.Max(g.Facility.FreeCapacity * 8.0, usual * 4)); }

        public static int Snap(double units, int step, int most)
        {
            return (int)Math.Max(Defs.MinBatch, Math.Min(most, Math.Round(units / step) * step));
        }
    }

    /// <summary>One week of a player product as the share model saw it, recorded after each tick.</summary>
    public sealed class SalesSnap
    {
        public int Week;            // the sales week
        public double D, AUsed, AAfter, Reff, Q, V, M, Price, Loyalty, Fresh, Rest, Own, Wanted;
        public int Units, Stock;
        public bool StockOut;
    }

    /// <summary>
    /// Records each player product's market terms every week (Session.OnWeek), so "Where did my sales
    /// go?" can compare last week with the peak week term by term. History starts when the session
    /// starts: weeks before a load are reconstructed where the formulas allow and flagged otherwise.
    /// </summary>
    public static class SalesTracker
    {
        private static readonly Dictionary<int, List<SalesSnap>> History = new Dictionary<int, List<SalesSnap>>();
        private static Game _game;
        public static int FirstWeek = -1;

        private static void Bind(Game g)
        {
            if (_game == g) return;
            _game = g;
            History.Clear();
            FirstWeek = g != null ? g.S.Week : -1;
        }

        public static void Record(Game g)
        {
            if (g == null) return;
            Bind(g);
            int week = g.S.Week - 1;   // Tick has advanced the clock; the sales just booked were for this week
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || p.LaunchWeek < 0 || p.Weekly.Count == 0) continue;
                if (p.LaunchWeek + p.Weekly.Count - 1 != week) continue;   // did not sell this week
                List<SalesSnap> list;
                if (!History.TryGetValue(p.Id, out list)) { list = new List<SalesSnap>(); History[p.Id] = list; }
                var prev = list.Count > 0 ? list[list.Count - 1] : null;
                double q, v, m;
                ProductsMath.ShelfTerms(g, p, out q, out v, out m);
                var s = new SalesSnap
                {
                    Week = week,
                    D = ProductsMath.Demand(p.Band, week),
                    AAfter = p.A,
                    AUsed = prev != null && prev.Week == week - 1 ? prev.AAfter : p.A,
                    Reff = p.Reff, Q = q, V = v, M = m,
                    Price = p.Price,
                    Loyalty = g.S.Loyalty[p.Band],
                    Fresh = ProductsMath.Fresh(week - p.LaunchWeek),
                    Units = p.Weekly[p.Weekly.Count - 1],
                    Stock = p.Stock,
                    StockOut = p.StockOutWeeks >= 4 || (p.Stock <= p.BulkReserved && p.Weekly[p.Weekly.Count - 1] > 0),
                };
                s.Rest = ProductsMath.Rest(g, p, p.Band, week);
                s.Own = Math.Max(0.0001, s.AUsed) * Math.Exp(ProductsMath.Utility(g, p, p.Band, week));
                s.Wanted = ProductsMath.Wanted(g, p, week);
                list.Add(s);
                if (list.Count > 400) list.RemoveAt(0);
            }
        }

        public static SalesSnap At(Game g, int productId, int week)
        {
            Bind(g);
            List<SalesSnap> list;
            if (!History.TryGetValue(productId, out list)) return null;
            for (int i = list.Count - 1; i >= 0; i--) if (list[i].Week == week) return list[i];
            return null;
        }

        [AppInit(50)]
        private static void Install(Shell shell)
        {
            Session.OnWeek += _ => Record(Session.G);
        }
    }

    /// <summary>One named term of the sales breakdown, in weekly units (negative = lost).</summary>
    public struct SalesTerm
    {
        public string Name, Why;
        public double Units;
        public int Rival;           // owner index for rival rows, -1 otherwise
        public bool Estimated;
    }

    /// <summary>"Where did my sales go?" (§7.6): last week against the peak week, one named term at a time.</summary>
    public sealed class SalesBreakdown
    {
        public int PeakWeek, LastWeek;
        public double PeakUnits, LastUnits;
        public readonly List<SalesTerm> Terms = new List<SalesTerm>();
        public bool AtPeak, Partial;

        public static SalesBreakdown Compute(Game g, Product p)
        {
            var r = new SalesBreakdown();
            if (p.LaunchWeek < 0 || p.Weekly.Count == 0) return null;
            r.LastWeek = p.LaunchWeek + p.Weekly.Count - 1;
            r.LastUnits = p.Weekly[p.Weekly.Count - 1];
            r.PeakWeek = p.PeakWeek >= 0 ? p.PeakWeek : r.LastWeek;
            r.PeakUnits = p.PeakUnits;
            if (r.PeakWeek >= r.LastWeek || r.LastUnits >= r.PeakUnits) { r.AtPeak = true; return r; }

            var peak = SalesTracker.At(g, p.Id, r.PeakWeek);
            var last = SalesTracker.At(g, p.Id, r.LastWeek) ?? Live(g, p, r.LastWeek);
            r.Partial = peak == null;
            int band = p.Band;
            double e = Defs.Segments[band].Elasticity;

            // stock-outs: what the shelf wanted minus what we had
            double stockLoss = 0;
            if (last.StockOut || p.Stock <= 0) stockLoss = Math.Min(0, r.LastUnits - last.Wanted);
            double unconstrained = r.LastUnits - stockLoss;
            double change = unconstrained - r.PeakUnits;

            // log terms of share_i = A e^U / (A e^U + Rest): d ln s ≈ (1 − s) d ln(A e^U) − (1 − s) d ln Rest
            var logs = new List<KeyValuePair<SalesTerm, double>>();
            double dPeak = peak != null ? peak.D : ProductsMath.Demand(band, r.PeakWeek);
            logs.Add(Term("Segment demand", Math.Log(last.D / Math.Max(1, dPeak)),
                "Potential buyers in " + Defs.BandNames[band] + ": " + Game.Units(dPeak) + " a week at the peak, " + Game.Units(last.D) + " last week (season and adoption)."));
            double sPeak = peak != null ? peak.Own / (peak.Own + peak.Rest) : 0;
            double sLast = last.Own / (last.Own + last.Rest);
            double k = 1 - 0.5 * (sPeak + sLast);
            double freshPeak = ProductsMath.Fresh(r.PeakWeek - p.LaunchWeek);
            logs.Add(Term("Freshness", k * (last.Fresh - freshPeak),
                "Buyers prefer new models after one quarter: −1.0 utility over the year after week 13. The " + p.Name + " is " + (r.LastWeek - p.LaunchWeek) + " weeks old."));

            if (peak != null)
            {
                logs.Add(Term("Awareness", k * Math.Log(Math.Max(0.0001, last.AUsed) / Math.Max(0.0001, peak.AUsed)),
                    "Share of buyers who know it: " + ProductsMath.Pct(peak.AUsed, "0") + " at the peak, " + ProductsMath.Pct(last.AUsed, "0") + " last week."));
                logs.Add(Term("Shelf appeal: quality (Q)", k * 0.9 * (last.Q - peak.Q),
                    "Score against the band medians: " + ProductFmt.S2(peak.Q) + " at the peak, " + ProductFmt.S2(last.Q) + " now. Newer rivals raise the medians."));
                logs.Add(Term("Shelf appeal: value (V)", k * 0.9 * (last.V - peak.V),
                    "Score per dollar against the band: " + ProductFmt.S2(peak.V) + " at the peak, " + ProductFmt.S2(last.V) + " now."));
                logs.Add(Term("Shelf appeal: must-haves (M)", k * 0.9 * (last.M - peak.M),
                    "Missing must-haves: " + ProductFmt.S2(peak.M) + " at the peak, " + ProductFmt.S2(last.M) + " now."));
                logs.Add(Term("Price", k * -e * Math.Log(last.Price / Math.Max(1, peak.Price)),
                    Game.Money(peak.Price) + " at the peak, " + Game.Money(last.Price) + " now. " + Defs.BandNames[band] + " buyers have price sensitivity " + e.ToString("0.0") + "."));
                logs.Add(Term("Brand loyalty", k * (last.Loyalty - peak.Loyalty),
                    "Loyalty in " + Defs.BandNames[band] + ": " + peak.Loyalty.ToString("0.00") + " at the peak, " + last.Loyalty.ToString("0.00") + " now. It decays 5% a year."));
                logs.Add(Term("Rivals and the rest of the shelf", -k * Math.Log(last.Rest / Math.Max(0.0001, peak.Rest)), ""));
            }
            double lnSum = 0;
            foreach (var kv in logs) lnSum += kv.Value;
            double lnTotal = Math.Log(Math.Max(1, unconstrained) / Math.Max(1, r.PeakUnits));
            double L = Math.Abs(lnTotal) > 1e-6 ? change / lnTotal : unconstrained;   // log-mean weight
            double assigned = 0;
            SalesTerm shelfTerm = default(SalesTerm);
            double shelfUnits = 0;
            foreach (var kv in logs)
            {
                var t = kv.Key;
                t.Units = L * kv.Value;
                assigned += t.Units;
                if (t.Name.StartsWith("Rivals")) { shelfTerm = t; shelfUnits = t.Units; continue; }
                r.Terms.Add(t);
            }

            // named rival products launched in or next to the band since the peak
            double named = 0;
            var rivals = new List<SalesTerm>();
            foreach (var rp in g.S.Products)
            {
                if (rp.Owner < 0 || !g.OnSale(rp) || rp.LaunchWeek <= r.PeakWeek) continue;
                double lost = ProductsMath.LostTo(g, p, rp, r.LastWeek);
                if (lost < 1) continue;
                rivals.Add(new SalesTerm
                {
                    Name = Defs.Rivals[rp.Owner].Name + " " + rp.Name, Units = -lost, Rival = rp.Owner,
                    Why = "Launched " + SellUi.When(rp.LaunchWeek) + " at " + Game.Money(rp.Price) + " (" + Defs.BandNames[rp.Band] + ", shelf appeal " + rp.Reff.ToString("0.0") + ").",
                });
                named += lost;
            }
            rivals.Sort((a, b) => a.Units.CompareTo(b.Units));
            if (peak != null)
            {
                // named rivals sit inside the shelf term; scale them if the shelf moved less than they explain
                double shelfLoss = -Math.Min(0, shelfUnits);
                double scale = named > 0 && shelfLoss > 0 && named > shelfLoss ? shelfLoss / named : 1;
                if (shelfLoss <= 0) scale = 0.0;
                double used = 0;
                foreach (var rv in rivals)
                {
                    var t = rv; t.Units *= scale; used += t.Units;
                    t.Why += " Taking it off the shelf gives back about " + Game.Units(-t.Units) + " units a week" + (scale < 0.999 ? " (scaled so the rivals together match how much the shelf moved)." : ".");
                    if (Math.Abs(t.Units) >= 1) r.Terms.Add(t);
                }
                shelfTerm.Units = shelfUnits - used;
                shelfTerm.Name = rivals.Count > 0 ? "Rest of the shelf" : "Rival shelf";
                shelfTerm.Why = "Every other product near " + Defs.BandNames[band] + ", and the price cuts, awareness and ageing of those already there.";
                r.Terms.Add(shelfTerm);
            }
            else
            {
                foreach (var rv in rivals) { var t = rv; t.Why += " Taking it off the shelf gives back about " + Game.Units(-t.Units) + " units a week."; r.Terms.Add(t); assigned += t.Units; }
            }
            if (stockLoss < -0.5)
                r.Terms.Add(new SalesTerm { Name = "Stock-outs", Units = stockLoss, Rival = -1, Why = "Buyers wanted about " + Game.Units(last.Wanted) + " last week but only " + Game.Units(r.LastUnits) + " were on the shelf. Unmet demand is lost." });
            double rest = change - assigned;
            if (Math.Abs(rest) >= 1)
                r.Terms.Add(new SalesTerm
                {
                    Name = r.Partial ? "Not recorded" : "Other", Units = rest, Rival = -1, Estimated = true,
                    Why = r.Partial
                        ? "The peak week was before this session started (" + Game.DateString(Math.Max(0, SalesTracker.FirstWeek)) + "), so awareness, shelf appeal, price and the shelf at the peak are not known. Keep playing and the next breakdown is complete."
                        : "What the one-term-at-a-time swap does not explain: spillover from the next band and terms moving together.",
                });
            return r;
        }

        private static KeyValuePair<SalesTerm, double> Term(string name, double ln, string why)
        {
            return new KeyValuePair<SalesTerm, double>(new SalesTerm { Name = name, Why = why, Rival = -1 }, double.IsNaN(ln) || double.IsInfinity(ln) ? 0 : ln);
        }

        private static SalesSnap Live(Game g, Product p, int week)
        {
            double q, v, m;
            ProductsMath.ShelfTerms(g, p, out q, out v, out m);
            var s = new SalesSnap
            {
                Week = week, D = ProductsMath.Demand(p.Band, week), AUsed = p.A, AAfter = p.A, Reff = p.Reff, Q = q, V = v, M = m,
                Price = p.Price, Loyalty = g.S.Loyalty[p.Band], Fresh = ProductsMath.Fresh(week - p.LaunchWeek),
                Units = p.Weekly[p.Weekly.Count - 1], Stock = p.Stock, StockOut = p.StockOutWeeks > 0,
            };
            s.Rest = ProductsMath.Rest(g, p, p.Band, week);
            s.Own = Math.Max(0.0001, p.A) * Math.Exp(ProductsMath.Utility(g, p, p.Band, week));
            s.Wanted = ProductsMath.Wanted(g, p, week);
            return s;
        }

        /// <summary>The headline: "−410 units a week since the peak (Wk 30): Echoline E5 took 260; Freshness took 150."</summary>
        public string Headline()
        {
            if (AtPeak) return "Last week was the best week yet.";
            var losers = new List<SalesTerm>(Terms);
            losers.Sort((a, b) => a.Units.CompareTo(b.Units));
            string s = ProductsMath.SignedUnits(LastUnits - PeakUnits) + " units a week since the peak (" + Game.DateString(PeakWeek) + ")";
            var parts = new List<string>();
            foreach (var t in losers)
            {
                if (t.Units > -1 || parts.Count >= 2) break;
                parts.Add(t.Name + " took " + Game.Units(-t.Units));
            }
            return parts.Count > 0 ? s + ": " + string.Join("; ", parts) + "." : s + ".";
        }
    }

    internal static class ProductFmt
    {
        public static string S2(double v) { return (v >= 0 ? "+" : "−") + Math.Abs(v).ToString("0.00"); }
    }
}
