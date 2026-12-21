using System;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>Static calibration cases of §8.2 and the T9 property checks, on the pure rating and bench functions.</summary>
    public static class Calibration
    {
        public struct PipResult { public double R, Cost; }

        public static PipResult Pip1(double price)
        {
            var d = Bench.Pip1();
            d.PlannedPrice = price;
            var b = Bench.Evaluate(d, TechContext.Basic(2000));
            var band = Market.BandOf(price, 2000);
            var inp = new RatingInput { Price = price, Band = band, FracYear = 2000, CompanyLaunchIndex = 1 };
            Array.Copy(b.Axis, inp.Axis, 5);
            for (int k = 0; k < 5; k++) inp.Medians[k] = Market.FallbackMedian(band, k, 2000);
            inp.ValueMedian = 1.0 / Market.Ref(band, 2000);
            return new PipResult { R = Rating.Compute(inp).R, Cost = b.UnitCost };
        }

        /// <summary>Junk (§8.2): every axis at 0.6 x the median, priced 20% over ref; given the first-device newcomer bonus to be strict.</summary>
        public static Review Junk(Band band, int year)
        {
            var inp = new RatingInput { Band = band, FracYear = year, CompanyLaunchIndex = 1, Price = Market.Ref(band, year) * 1.2 };
            for (int k = 0; k < 5; k++) { inp.Medians[k] = Market.FallbackMedian(band, k, year); inp.Axis[k] = 0.6 * inp.Medians[k]; }
            inp.ValueMedian = 1.0 / Market.Ref(band, year);
            return Rating.Compute(inp);
        }

        public sealed class MonoResult { public int Checked, Points, Price, Parts; public string FirstFailure = ""; }

        /// <summary>
        /// T9: on random legal designs, (a) more points at the same price never lower R, (b) a lower
        /// price in the same band never lowers V, (c) adding a part never lowers unit cost.
        /// </summary>
        public static MonoResult Monotonicity(int designs, ulong seed)
        {
            var rng = new Rng(seed, 5);
            var res = new MonoResult();
            int made = 0, tries = 0;
            while (made < designs && tries < designs * 20)
            {
                tries++;
                int year = 2000 + rng.Int(0, 3);
                var tc = TechContext.Basic(year);
                tc.AssemblyTier = rng.Int(1, 4); tc.ProcessTier = rng.Int(1, 3);
                var d = new Design { SocTier = rng.Int(1, 4), RadioTier = rng.Int(1, 4), DisplayTier = rng.Int(1, 4), CellsTier = rng.Int(1, 4) };
                d.W = Math.Round(rng.Range(Defs.WMin(tc.AssemblyTier), Defs.WMax));
                d.H = Math.Round(rng.Range(Defs.HMin, Defs.HMaxCap(tc.AssemblyTier)));
                d.T = Math.Round(rng.Range(Defs.TMin(tc.AssemblyTier), Defs.TMax) * 2) / 2;
                d.Clock = Math.Round(rng.Range(0.6, 1.0) * 20) / 20;
                d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, W = 2, H = 2 });
                d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, W = 2, H = 2 });
                var extras = new[] { PartKind.Audio, PartKind.Vibration, PartKind.IrPort };
                foreach (var k in extras) if (rng.Chance(0.5)) d.Parts.Add(new Placement { Kind = (int)k });
                if (!Bench.AutoArrange(d, tc)) continue;
                double maxD = Bench.MaxDiagonal(d, d.DisplayTier);
                if (maxD < Defs.MinDiagonal) continue;
                d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Floor(rng.Range(Defs.MinDiagonal, maxD) * 10) / 10);
                var band = (Band)rng.Int(0, 3);
                double lo = Math.Max(20, Market.Lo(band, year)), hi = Market.Hi(band, year);
                if (double.IsInfinity(hi)) hi = 2 * Market.Ref(Band.Flagship, year);
                double price = Math.Round(rng.Range(lo, hi));
                d.PlannedPrice = price;
                var b = Bench.Evaluate(d, tc);
                if (!b.Legal) continue;
                made++;

                // (a) more points, same price
                var inp = Input(b.Axis, band, year, price, rng);
                var r0 = Rating.Compute(inp);
                var inp2 = Clone(inp);
                int ax = rng.Int(0, 5);
                inp2.Axis[ax] += rng.Range(0.01, 10);
                var r1 = Rating.Compute(inp2);
                res.Checked++;
                if (r1.R < r0.R - 1e-9) { res.Points++; if (res.FirstFailure == "") res.FirstFailure = "points: axis " + ax + " R " + r0.R + " -> " + r1.R; }

                // (b) lower price in the same band, V never lower
                double p2 = Math.Min(price, Math.Max(lo, price * rng.Range(0.7, 1.0)));
                var inp3 = Clone(inp); inp3.Price = p2;
                var r2 = Rating.Compute(inp3);
                res.Checked++;
                if (r2.V < r0.V - 1e-9) { res.Price++; if (res.FirstFailure == "") res.FirstFailure = "price: V " + r0.V + " -> " + r2.V; }

                // (c) adding a part never lowers unit cost: the part goes into free (wasted) cells, the
                // rest of the board and the battery stay where they are (re-arranging the board is a
                // different design: it can trade battery cells for the part, see TUNING.md)
                foreach (var k in extras)
                {
                    if (d.Parts.Exists(p => p.Kind == (int)k)) continue;
                    var spot = FreeSpot(d, b, k, tc);
                    if (spot == null) continue;
                    var d2 = d.Clone();
                    d2.Parts.Add(spot);
                    var b2 = Bench.Evaluate(d2, tc);
                    if (!b2.Legal) continue;
                    res.Checked++;
                    if (b2.UnitCost < b.UnitCost - 1e-9) { res.Parts++; if (res.FirstFailure == "") res.FirstFailure = "parts: +" + k + " cost " + b.UnitCost + " -> " + b2.UnitCost; }
                }
            }
            return res;
        }

        private static Placement FreeSpot(Design d, BenchResult b, PartKind k, TechContext tc)
        {
            int fw, fh; Bench.Footprint(k, tc.MiniPicks, out fw, out fh);
            var def = Defs.Part(k);
            for (int rot = 0; rot < 2; rot++)
            {
                int w = rot == 0 ? fw : fh, h = rot == 0 ? fh : fw;
                for (int y = 0; y + h <= b.Rows; y++)
                    for (int x = 0; x + w <= b.Cols; x++)
                    {
                        bool free = true;
                        for (int yy = y; yy < y + h && free; yy++) for (int xx = x; xx < x + w; xx++) if (b.Grid[yy * b.Cols + xx] != -1) { free = false; break; }
                        if (!free) continue;
                        bool edge = y == 0 || x == 0 || y + h == b.Rows || x + w == b.Cols;
                        if (def.Edge == EdgeRule.AnyEdge && !edge) continue;
                        return new Placement { Kind = (int)k, X = x, Y = y, W = w, H = h };
                    }
            }
            return null;
        }

        private static RatingInput Input(double[] axis, Band band, int year, double price, Rng rng)
        {
            var inp = new RatingInput { Band = band, FracYear = year + rng.Next(), Price = price, CompanyLaunchIndex = rng.Int(1, 8) };
            Array.Copy(axis, inp.Axis, 5);
            for (int k = 0; k < 5; k++) inp.Medians[k] = Market.FallbackMedian(band, k, inp.FracYear) * rng.Range(0.8, 1.25);
            inp.ValueMedian = 1.0 / Market.Ref(band, year) * rng.Range(0.8, 1.25);
            inp.MissingMustHaves = rng.Int(0, 2);
            inp.FirstEverTiers = rng.Int(0, 2);
            inp.WeeksSinceSameBand = rng.Range(0, 60);
            inp.AvgLastRatings = rng.Range(0, 9);
            inp.Brand = rng.Range(0, 0.5);
            return inp;
        }

        private static RatingInput Clone(RatingInput a)
        {
            var b = (RatingInput)typeof(RatingInput).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(a, null);
            b.Axis = (double[])a.Axis.Clone();
            b.Medians = (double[])a.Medians.Clone();
            return b;
        }
    }
}
