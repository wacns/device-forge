using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The two unfair scores stay fixed: a dollar never moves a rating by much, and a huge body is a trade-off.</summary>
    public class FairScoreTests
    {
        private readonly ITestOutputHelper _out;
        public FairScoreTests(ITestOutputHelper o) { _out = o; }

        private static Design Body(double w, double h, double t, double price, bool arrange)
        {
            var d = Bench.Pip1();
            d.W = w; d.H = h; d.T = t; d.PlannedPrice = price;
            if (arrange) Bench.AutoArrange(d, TechContext.Basic(2000));
            return d;
        }

        [Fact]
        public void ADollarNeverMovesTheScoreMuch()
        {
            double worst = 0; string where = "";
            for (ulong seed = 1000; seed < 1006; seed++)
                foreach (int week in new[] { 0, 30, 70, 130 })
                {
                    // real shelves: live medians, a phone launched lately, loyalty, a predecessor
                    var g = Game.NewGame(seed);
                    var bot = new Harness.Bot(g, Harness.BotPolicy.For(Harness.BotKind.Greedy), seed);
                    for (int w = 0; w < week; w++) { bot.Week(); g.Tick(); }
                    var designs = new List<Design> { Body(50, 115, 18, 149, false), Body(62, 140, 18, 149, true) };
                    var mine = g.S.Products.LastOrDefault(p => p.Owner < 0 && p.Review != null);
                    if (mine != null) designs.Add(g.PreviewSuccessor(mine.Design));
                    foreach (var d in designs)
                    {
                        Review before = null;
                        for (int price = 450; price >= 40; price--)
                        {
                            d.PlannedPrice = price;
                            var r = g.RateNow(d, price);
                            if (before != null)
                            {
                                double jump = Math.Abs(before.R - r.R);
                                if (jump > worst) { worst = jump; where = "$" + (price + 1) + " to $" + price + ", seed " + seed + ", week " + week; }
                                Assert.True(r.V >= before.V - 0.005, "a cheaper phone lost value at $" + price + ", seed " + seed + ", week " + week);
                                Assert.True(r.R >= before.R - 0.02, "a cheaper phone scored less at $" + price + ", seed " + seed + ", week " + week + ": " + before.R + " to " + r.R);
                            }
                            before = r;
                        }
                    }
                }
            _out.WriteLine("largest move for $1: " + worst.ToString("0.000") + " at " + where);
            Assert.True(worst <= 0.15, worst + " at " + where);
        }

        [Fact]
        public void ADollarNeverMovesTheCrowdMuch()
        {
            var g = Game.NewGame(42);
            var d = Bench.Pip1();
            double before = -1;
            for (double price = 110; price >= 90; price--)
            {
                d.PlannedPrice = price;
                double units = g.ForecastUnits(d, g.Evaluate(d), price, 0.35, g.RateNow(d, price).R);
                if (before > 0) Assert.InRange(units / before, 1.0, 1.08);
                before = units;
            }
        }

        [Fact]
        public void TheBiggestBodyIsATradeOff()
        {
            var g = Game.NewGame(42);
            foreach (int tier in new[] { 1, 2 })
            {
                foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells }) g.S.Tiers[(int)t] = tier;
                double best = 0, bestVolume = 0, starter = 0;
                var big = new List<double>();
                for (double w = 42; w <= 62; w += 4)
                    for (double h = 95; h <= 140; h += 5)
                        for (double t = 16; t <= 26; t += 2)
                        {
                            var d = Body(w, h, t, 149, true);
                            d.SocTier = d.RadioTier = d.DisplayTier = d.CellsTier = tier;
                            d.Diagonal = Math.Floor(Bench.MaxDiagonal(d, tier) * 10 + 1e-6) / 10;
                            var b = g.Evaluate(d);
                            if (!b.Legal) continue;
                            double r = g.RateNow(d, 149).R;
                            if (r > best) { best = r; bestVolume = b.Volume; }
                            if (w == 62 && h == 140 && t >= 18) big.Add(r);
                            if (w == 50 && h == 115 && t == 18) starter = r;
                        }
                _out.WriteLine("tier " + tier + ": best " + best.ToString("0.00") + " at " + bestVolume.ToString("0") + " cm3, starter body " + starter.ToString("0.00") + ", biggest bodies " + string.Join(" ", big.Select(x => x.ToString("0.00"))));
                Assert.True(big.Count > 2);
                Assert.True(big.Max() < best - 0.5, "the biggest body is still the best plan");
                Assert.True(bestVolume < 135);
                Assert.True(big.Last() < starter - 0.5);   // the very biggest is worse than doing nothing
            }
        }

        [Fact]
        public void TheStarterStillReachesItsScore()
        {
            Assert.InRange(Game.NewGame(42).RateNow(Bench.Pip1(), 149).R, 5.8, 6.0);
        }

        [Fact]
        public void TheReviewExplainsWhatItUsed()
        {
            var g = Game.NewGame(42);
            var d = Bench.Pip1();
            foreach (double price in new[] { 69.0, 99, 120, 149, 200, 260, 349 })
            {
                d.PlannedPrice = price;
                var r = g.RateNow(d, price);
                var s = g.ShelfAt(price);
                double qx = 0;
                for (int k = 0; k < 5; k++) { qx += r.Omega[k] * r.R_k[k]; Assert.Equal(s.Medians[k], r.Med[k], 9); }
                Assert.Equal(r.Qx, qx, 9);
                Assert.Equal(1, r.Omega.Sum(), 9);
                Assert.InRange(r.OtherShare, 0, 0.6);
                Assert.Equal(r.R, Rating.Clamp(Defs.RatingBase + r.Q + r.V + r.F + r.M + r.I + r.C + r.Hy, 1, 10), 9);
            }
            Assert.Equal(0, g.RateNow(d, 349).OtherShare);
        }

        [Fact]
        public void LiveAppealIsWhatSalesUses()
        {
            var g = OpeningTests.PlayGuided(42, 30);
            var p = g.S.Products.First(x => x.Owner < 0);
            var copy = Game.FromState(CoreFeatureTests.RoundTrip(g.S));
            double said = copy.LiveAppeal(copy.ProductById(p.Id), p.Price);
            double units = g.UnitsAtPrice(p, p.Price);
            Assert.InRange(said, 1, 10);
            p.BulkReserved = 0; p.Stock = Math.Max(p.Stock, 50000);
            g.Tick();
            Assert.Equal(p.Reff, said, 1);           // a rival launch this week may move the shelf a little
            int sold = p.Weekly.Last();
            if (p.Stock - p.BulkReserved > 0) Assert.InRange(sold, units * 0.9, units * 1.1 + 1);
            // what Sales would sell never jumps either
            double before = -1;
            for (double price = 260; price >= 60; price--)
            {
                double u = g.UnitsAtPrice(p, price);
                if (before > 0) Assert.InRange(u / before, 0.99, 1.12);
                before = u;
            }
        }
    }
}
