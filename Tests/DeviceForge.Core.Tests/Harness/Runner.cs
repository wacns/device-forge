using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>A launch, the player's or a rival's, as the harness records it.</summary>
    public struct LaunchRecord
    {
        public int Owner;          // -1 player
        public int Band;
        public int Year;
        public double R;
        public double EstMid, EstWidth;
        public int PeakAge;        // weeks from launch to peak (-1 if it lived under 40 weeks)
        public int Lived;
        public double Price, Cost;
        public double Q, V, F, I, C, Qx, X;
    }

    /// <summary>Everything the report needs from one game.</summary>
    public sealed class RunResult
    {
        public BotKind Bot;
        public ulong Seed;
        public bool Bankrupt;
        public int BankruptWeek = -1;
        public double NetWorth, Cash, StockValue;
        public int SellWeeks, StockOutWeeks;   // product-weeks on sale, and of those with an empty shelf
        public int StockOutBulkWeeks;          // empty-shelf weeks while a bulk order holds stock back
        public double MinCash = double.MaxValue;
        public int Offers, OffersBulk, OffersLiq, OfferWeeks;
        public int OffersAccepted;
        public double OfferCash;
        public int Launches;
        public int Dilemmas;
        public readonly List<LaunchRecord> Launch = new List<LaunchRecord>();
        public double[] CashByYearEnd = new double[3];
    }

    public static class Runner
    {
        public const int SliceWeeks = 156;   // 2000-2002

        public static RunResult Play(BotKind kind, ulong seed, int weeks = SliceWeeks, Action<BotPolicy> change = null)
        {
            var g = Game.NewGame(seed);
            var policy = BotPolicy.For(kind);
            change?.Invoke(policy);
            var bot = new Bot(g, policy, seed);
            var r = new RunResult { Bot = kind, Seed = seed };
            for (int w = 0; w < weeks; w++)
            {
                bot.Week();
                bool selling = g.S.Products.Any(p => p.Owner < 0 && g.OnSale(p));
                g.Tick();
                if (selling) r.OfferWeeks++;
                foreach (var e in g.Events)
                {
                    if (e.Kind == EventKind.OfferNew)
                    {
                        r.Offers++;
                        var o = g.OfferById(e.Id);
                        if (o != null && o.Type == (int)OfferType.BulkOrder) r.OffersBulk++;
                        if (o != null && o.Type == (int)OfferType.Liquidator) r.OffersLiq++;
                    }
                    if (e.Kind == EventKind.DilemmaNew) r.Dilemmas++;
                }
                foreach (var p in g.S.Products)
                    if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale && p.LaunchWeek >= 0)
                    {
                        r.SellWeeks++;
                        if (p.Stock - p.BulkReserved <= 0) { r.StockOutWeeks++; if (p.BulkReserved > 0) r.StockOutBulkWeeks++; }
                    }
                r.MinCash = Math.Min(r.MinCash, g.S.Cash);
                if (g.S.Bankrupt) { r.Bankrupt = true; r.BankruptWeek = g.S.Week; break; }
                if (g.S.Week % 52 == 0 && g.S.Week / 52 - 1 < 3) r.CashByYearEnd[g.S.Week / 52 - 1] = g.S.Cash;
            }
            r.NetWorth = g.NetWorth();
            r.Cash = g.S.Cash;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Stock > 0) r.StockValue += p.Stock * p.UnitCost;
            r.OffersAccepted = bot.OffersAccepted;
            r.OfferCash = bot.OfferCash;
            foreach (var p in g.S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0) continue;
                if (p.Owner >= 0 && p.CreatedWeek < 0) continue;   // starting rival products
                var lr = new LaunchRecord
                {
                    Owner = p.Owner, Band = p.Band, Year = Market.YearOf(p.LaunchWeek), R = p.Review.R,
                    EstMid = p.Review.EstMid, EstWidth = p.Review.EstWidth, Lived = p.Weekly.Count,
                    PeakAge = p.Weekly.Count >= 40 ? p.PeakWeek - p.LaunchWeek : -1, Price = p.Price, Cost = p.UnitCost,
                    Q = p.Review.Q, V = p.Review.V, F = p.Review.F, I = p.Review.I, C = p.Review.C, Qx = p.Review.Qx, X = p.Review.ValueX,
                };
                r.Launch.Add(lr);
                if (p.Owner < 0) r.Launches++;
            }
            return r;
        }

        public static List<RunResult> PlayMany(BotKind kind, int seeds, ulong firstSeed = 1000, Action<BotPolicy> change = null)
        {
            Defs.TiersOf(TrackId.Silicon);   // build the lazy tier table before going parallel
            var res = new RunResult[seeds];
            Parallel.For(0, seeds, i => { res[i] = Play(kind, firstSeed + (ulong)i, SliceWeeks, change); });
            return res.ToList();
        }

        /// <summary>The guided opening of §12.2 (the same script as OpeningTests), summarised.</summary>
        public sealed class OpeningResult
        {
            public double Low; public int LowWeek; public int BackAbove = -1; public double Week53; public double PipR; public long PipUnits;
            public int Liquidators; public int FirstLiquidatorWeek = -1;
        }

        /// <summary>
        /// The §12.2 opening with the restock rule read as "stock plus units on order under 5 weeks":
        /// a second 10k batch may be in flight. Otherwise the same as OpeningTests.PlayGuided.
        /// </summary>
        public static Game PlayGuidedPipeline(ulong seed, int weeks, Action<Game, int> perWeek)
        {
            var g = Game.NewGame(seed);
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            for (int w = 0; w < weeks; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 10000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) g.CommitLaunch(p.Id, 149, 1, 4000, out err);
                if (g.OnSale(p))
                {
                    double rate = Math.Max(g.AvgUnits(p, 4), p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0);
                    int onOrder = p.Batches.Sum(b => b.Units);
                    if (rate > 0 && (p.Stock - p.BulkReserved + onOrder) / rate < 5) g.OrderBatch(p.Id, 10000, false, out err);
                }
                foreach (var o in g.S.Offers.ToList()) if (!o.Accepted) g.AcceptOffer(o.Id);
                foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, 1);
                g.Tick();
                perWeek?.Invoke(g, w);
            }
            return g;
        }

        public static OpeningResult Opening(ulong seed, bool pipeline = false)
        {
            var o = new OpeningResult { Low = double.MaxValue };
            Action<Game, int> each = (gg, w) =>
            {
                if (gg.S.Cash < o.Low) { o.Low = gg.S.Cash; o.LowWeek = w + 1; }
                if (o.BackAbove < 0 && w > 10 && gg.S.Cash > 1_500_000) o.BackAbove = w + 1;
                foreach (var e in gg.Events)
                    if (e.Kind == EventKind.OfferNew && gg.OfferById(e.Id) != null && gg.OfferById(e.Id).Type == (int)OfferType.Liquidator)
                    { o.Liquidators++; if (o.FirstLiquidatorWeek < 0) o.FirstLiquidatorWeek = w + 1; }
            };
            var g = pipeline ? PlayGuidedPipeline(seed, 53, each) : OpeningTests.PlayGuided(seed, 53, each);
            o.Week53 = g.S.Cash;
            var pip = g.S.Products.First(p => p.Owner < 0);
            o.PipR = pip.Review != null ? pip.Review.R : 0;
            o.PipUnits = pip.Units;
            return o;
        }

        /// <summary>§12.2's careless opening: Pip 1 at $179 with a 25k first batch; declines liquidators (to see survival) but records them.</summary>
        public sealed class CarelessOpening { public double Low; public int LowWeek; public bool Bankrupt; public int LiquidatorWeek = -1; public int SoldOutWeek = -1; public double Week53; }

        public static CarelessOpening Careless(ulong seed)
        {
            var r = new CarelessOpening { Low = double.MaxValue };
            var g = Game.NewGame(seed);
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            for (int w = 0; w < 53; w++)
            {
                if (w == 4) g.OrderBatch(p.Id, 25000, false, out err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) g.CommitLaunch(p.Id, 179, 1, 4000, out err);
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5 && p.Weekly.Count > 0) g.OrderBatch(p.Id, 10000, false, out err);
                foreach (var o in g.S.Offers.ToList())
                {
                    if (o.Accepted) continue;
                    if (o.Type == (int)OfferType.Liquidator) { if (r.LiquidatorWeek < 0) r.LiquidatorWeek = w + 1; g.DeclineOffer(o.Id); }
                    else g.AcceptOffer(o.Id);
                }
                foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, 1);
                g.Tick();
                if (g.S.Cash < r.Low) { r.Low = g.S.Cash; r.LowWeek = w + 1; }
                if (r.SoldOutWeek < 0 && g.OnSale(p) && p.Stock == 0 && p.Units > 20000) r.SoldOutWeek = w + 1;
                if (g.S.Bankrupt) { r.Bankrupt = true; break; }
            }
            r.Week53 = g.S.Cash;
            return r;
        }

        public static double Median(IEnumerable<double> xs)
        {
            var l = xs.OrderBy(x => x).ToList();
            if (l.Count == 0) return double.NaN;
            int n = l.Count;
            return n % 2 == 1 ? l[n / 2] : 0.5 * (l[n / 2 - 1] + l[n / 2]);
        }

        public static double Quantile(IEnumerable<double> xs, double q)
        {
            var l = xs.OrderBy(x => x).ToList();
            if (l.Count == 0) return double.NaN;
            double pos = q * (l.Count - 1);
            int i = (int)Math.Floor(pos);
            if (i >= l.Count - 1) return l[l.Count - 1];
            return l[i] + (l[i + 1] - l[i]) * (pos - i);
        }
    }
}
