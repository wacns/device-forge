using System;
using System.Collections.Generic;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>One candidate design with its price, review and score.</summary>
    public sealed class Candidate
    {
        public Design D;
        public BenchResult B;
        public Band Band;
        public double Price;
        public Review Rv;
        public double Forecast;
        public double Score = double.MinValue;
    }

    /// <summary>How a bot prices a design.</summary>
    public enum PriceRule { ValueX, Ref, RefPlus20, Random }

    /// <summary>What a bot's designer maximises.</summary>
    public enum DesignGoal { Profit, Quality, Random }

    /// <summary>
    /// The bots' designer. It samples legal boards on the player's bench model (the same Bench the
    /// player and the rivals use), prices each one by the bot's rule, rates it with the real rating
    /// function against today's market and keeps the best by the bot's goal. Then it hill-climbs.
    /// It only reads the Game (Tech, Medians, RateNow, ForecastUnits): it never changes it.
    /// </summary>
    public static class Designer
    {
        public static double PriceFor(Game g, BenchResult b, Band band, PriceRule rule, double xTarget, Rng rng)
        {
            int y = g.Year;
            double refP = Market.Ref(band, y);
            double lo = Math.Max(Market.Lo(band, y), 19), hi = Market.Hi(band, y);
            if (double.IsInfinity(hi)) hi = 2 * Market.Ref(Band.Flagship, y);
            double p;
            switch (rule)
            {
                case PriceRule.Ref: p = refP; break;
                case PriceRule.RefPlus20: p = refP * 1.2; break;
                case PriceRule.Random: p = rng.Range(lo, Math.Min(hi, refP * 1.6)); break;
                default:
                {
                    // the dearest price in the band that still gives x: score per dollar against the shelf at that price
                    double a = lo, z = hi;
                    for (int i = 0; i < 20; i++)
                    {
                        double mid = Math.Sqrt(a * z);
                        var shelf = g.ShelfAt(mid);
                        if (Rating.Qx(b.Axis, shelf.Medians, shelf.Omega) / mid / shelf.ValueMedian > xTarget) a = mid; else z = mid;
                    }
                    p = a;
                    break;
                }
            }
            p = Math.Max(lo, Math.Min(hi, p));
            p = Math.Max(p, b.UnitCost * 1.25);
            p = Math.Round(p) - 0.01;
            if (Market.BandOf(p, y) != band) p = Math.Max(lo, Math.Min(hi - 0.01, p));
            return p;
        }

        public static Design RandomDesign(Game g, Rng rng)
        {
            var tc = g.Tech();
            var S = g.S;
            var d = new Design
            {
                Owner = -1,
                SocTier = S.Tiers[(int)TrackId.Silicon], RadioTier = S.Tiers[(int)TrackId.Radio],
                DisplayTier = S.Tiers[(int)TrackId.Display], CellsTier = S.Tiers[(int)TrackId.Cells],
            };
            d.W = Math.Round(rng.Range(Defs.WMin(tc.AssemblyTier), Defs.WMax));
            d.H = Math.Round(rng.Range(Defs.HMin, Defs.HMaxCap(tc.AssemblyTier)));
            d.T = Math.Round(rng.Range(Defs.TMin(tc.AssemblyTier), Defs.TMax) * 2) / 2;
            d.Input = tc.AssemblyTier >= 3 && rng.Chance(0.5) ? (int)InputKind.CompactKeypad : (int)InputKind.FullKeypad;
            d.Clock = Math.Round(rng.Range(0.6, 1.0) * 20) / 20;
            d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, W = 2, H = 2 });
            d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, W = 2, H = 2 });
            if (rng.Chance(0.75)) d.Parts.Add(new Placement { Kind = (int)PartKind.Audio, W = 1, H = 2 });
            if (rng.Chance(0.6)) d.Parts.Add(new Placement { Kind = (int)PartKind.Vibration, W = 1, H = 1 });
            if (rng.Chance(0.5)) d.Parts.Add(new Placement { Kind = (int)PartKind.IrPort, W = 1, H = 1 });
            d.Diagonal = 1.4 + rng.Next();
            return d;
        }

        /// <summary>Re-arranges, fits the screen and evaluates. Returns null if the design is not legal.</summary>
        public static BenchResult Finish(Game g, Design d, double diagonalFrac)
        {
            var tc = g.Tech();
            if (!Bench.AutoArrange(d, tc)) return null;
            double maxD = Bench.MaxDiagonal(d, d.DisplayTier);
            if (maxD < Defs.MinDiagonal) return null;
            d.Diagonal = Math.Floor((Defs.MinDiagonal + (maxD - Defs.MinDiagonal) * diagonalFrac) * 10) / 10;
            if (d.Diagonal < Defs.MinDiagonal) d.Diagonal = Defs.MinDiagonal;
            var b = Bench.Evaluate(d, tc);
            return b.Legal ? b : null;
        }

        public static Candidate Score(Game g, Design d, BenchResult b, Band band, PriceRule rule, double xTarget, DesignGoal goal, Rng rng)
        {
            double price = PriceFor(g, b, band, rule, xTarget, rng);
            d.PlannedPrice = price;
            b = g.Evaluate(d);          // mass comfort depends on the band
            if (!b.Legal) return null;
            var rv = g.RateNow(d, price);
            var c = new Candidate { D = d, B = b, Band = band, Price = price, Rv = rv };
            c.Forecast = g.ForecastUnits(d, b, price, 0.35, rv.R);
            switch (goal)
            {
                case DesignGoal.Quality: c.Score = rv.R; break;
                case DesignGoal.Random: c.Score = rng.Next(); break;
                default: c.Score = c.Forecast * (price * (1 - Defs.ChannelCut) - b.UnitCost); break;
            }
            return c;
        }

        /// <summary>Samples, then hill-climbs the best candidate in one band.</summary>
        public static Candidate Search(Game g, Band band, PriceRule rule, double xTarget, DesignGoal goal, Rng rng, int samples, int climbs)
        {
            Candidate best = null;
            for (int i = 0; i < samples; i++)
            {
                var d = RandomDesign(g, rng);
                var b = Finish(g, d, rng.Range(0.5, 1.0));
                if (b == null) continue;
                var c = Score(g, d, b, band, rule, xTarget, goal, rng);
                if (c != null && (best == null || c.Score > best.Score)) best = c;
            }
            if (best == null || goal == DesignGoal.Random) return best;
            for (int i = 0; i < climbs; i++)
            {
                var d = Mutate(best.D, rng, g);
                double frac = rng.Chance(0.5) ? 1.0 : rng.Range(0.6, 1.0);
                var b = Finish(g, d, frac);
                if (b == null) continue;
                var c = Score(g, d, b, band, rule, xTarget, goal, rng);
                if (c != null && c.Score > best.Score) best = c;
            }
            return best;
        }

        private static Design Mutate(Design src, Rng rng, Game g)
        {
            var tc = g.Tech();
            var d = src.Clone();
            int what = rng.Int(0, 6);
            switch (what)
            {
                case 0: d.W = Clamp(d.W + rng.Int(-1, 2) * 2, Defs.WMin(tc.AssemblyTier), Defs.WMax); break;
                case 1: d.H = Clamp(d.H + rng.Int(-1, 2) * 4, Defs.HMin, Defs.HMaxCap(tc.AssemblyTier)); break;
                case 2: d.T = Clamp(d.T + rng.Int(-1, 2), Defs.TMin(tc.AssemblyTier), Defs.TMax); break;
                case 3: d.Clock = Clamp(Math.Round((d.Clock + rng.Int(-1, 2) * 0.05) * 20) / 20, 0.6, 1.0); break;
                default:
                {
                    var k = (PartKind)rng.Int(2, 5);
                    int idx = d.Parts.FindIndex(p => p.Kind == (int)k);
                    if (idx >= 0) d.Parts.RemoveAt(idx);
                    else
                    {
                        int fw, fh; Bench.Footprint(k, tc.MiniPicks, out fw, out fh);
                        d.Parts.Add(new Placement { Kind = (int)k, W = fw, H = fh });
                    }
                    break;
                }
            }
            return d;
        }

        private static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }
    }
}
