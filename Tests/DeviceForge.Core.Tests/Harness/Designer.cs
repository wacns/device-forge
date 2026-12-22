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
                    var at = g.ShelfNow();
                    for (int i = 0; i < 20; i++)
                    {
                        double mid = Math.Sqrt(a * z);
                        var shelf = at(mid);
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

        /// <summary>What the player's company can draw with: its own generations, small upgrades and extras.</summary>
        private sealed class OwnTech : DraftTech
        {
            private readonly Game _g;
            public OwnTech(Game g)
            {
                _g = g; Week = g.S.Week;
                for (int i = 0; i < DeviceForge.Core.Lines.Count; i++) Gen[i] = g.BestGen((LineId)i);
                Extras.AddRange(g.S.Tech.Extras);
            }
            public override void Steps(LineId line, int gen, out int strong, out int lean)
            {
                int key = Game.TechKey(line, gen);
                strong = _g.S.Tech.Strong[key]; lean = _g.S.Tech.Lean[key];
            }
        }

        /// <summary>Keys or glass: whatever the technology allows, and glass only once the shops expect it.</summary>
        private static InputKind Shape(DraftTech t, Band band, int year, Rng rng)
        {
            if (!t.Glass) return InputKind.FullKeypad;
            if (t.Fold && band == Band.Flagship && rng.Chance(0.15)) return InputKind.Fold;
            return year >= (band == Band.Value ? 2011 : 2009) || rng.Chance(0.6) ? InputKind.Touch : InputKind.FullKeypad;
        }

        public static Candidate Score(Game g, Design d, BenchResult b, Band band, PriceRule rule, double xTarget, DesignGoal goal, Rng rng)
        {
            if (!b.Legal) return null;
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
            var tech = new OwnTech(g);
            var tc = g.Tech();
            tc.Packer = false;   // hundreds of boards: the plain packer is good enough
            double refPrice = Market.Ref(band, g.Year);
            Candidate best = null;
            for (int i = 0; i < samples; i++)
            {
                var d = Drafting.Sample(tech, band, Shape(tech, band, g.Year, rng), refPrice, tc, rng);
                var c = d == null ? null : Score(g, d, g.Evaluate(d), band, rule, xTarget, goal, rng);
                if (c != null && (best == null || c.Score > best.Score)) best = c;
            }
            if (best == null || goal == DesignGoal.Random) return best;
            for (int i = 0; i < climbs; i++)
            {
                var d = Drafting.Change(best.D, tech, band, tc, rng);
                var c = d == null ? null : Score(g, d, g.Evaluate(d), band, rule, xTarget, goal, rng);
                if (c != null && c.Score > best.Score) best = c;
            }
            return best;
        }
    }
}
