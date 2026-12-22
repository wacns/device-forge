using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>
    /// Market formulas that do not need the whole game: price bands over time, segment weights,
    /// fallback medians and potential demand (§7.1, §7.2). The share model lives in Sim.
    /// </summary>
    public static class Market
    {
        public static int YearOf(int week) { return Defs.StartYear + week / Defs.WeeksPerYear; }
        public static int WeekOfYear(int week) { return week % Defs.WeeksPerYear + 1; }
        public static double FracYear(int week) { return Defs.StartYear + week / (double)Defs.WeeksPerYear; }

        private static readonly double[] Lo2013 = { 0, 200, 500 };
        private static readonly double[] Hi2013 = { 199.999, 499.999, double.PositiveInfinity };
        private static readonly double[] Ref2013 = { 149, 329, 649 };

        /// <summary>Inflation and the Glass shift (§7.1 builder call) for a 2000 value v2000 and a 2013 value v2013.</summary>
        private static double Shift(double v2000, double v2013, int year)
        {
            if (double.IsInfinity(v2000)) return v2000;
            if (year <= 2007) return v2000 * Math.Pow(1.02, year - 2000);
            double at2007 = v2000 * Math.Pow(1.02, 7);
            if (year <= 2013) return at2007 + (v2013 - at2007) * (year - 2007) / 6.0;
            return v2013 * Math.Pow(1.02, year - 2013);
        }

        public static double Ref(Band b, int year) { return Shift(Defs.Segments[(int)b].Ref2000, Ref2013[(int)b], year); }
        public static double Lo(Band b, int year) { return b == Band.Value ? 0 : Shift(Defs.Segments[(int)b].Lo2000, Lo2013[(int)b], year); }
        public static double Hi(Band b, int year) { return b == Band.Flagship ? double.PositiveInfinity : Lo((Band)((int)b + 1), year) - 0.001; }

        public static Band BandOf(double price, int year)
        {
            if (price >= Lo(Band.Flagship, year)) return Band.Flagship;
            if (price >= Lo(Band.Mainstream, year)) return Band.Mainstream;
            return Band.Value;
        }

        /// <summary>
        /// How far a price sits between two bands. Buyers do not change at a dollar line: between the reference
        /// prices of two neighbouring bands, a phone is judged partly by each. <paramref name="other"/> is the
        /// neighbour (equal to the band when it does not count) and <paramref name="share"/> its part, 0 to about 0.55.
        /// The position runs on a log scale from one reference price to the next, so it has no step at a band edge.
        /// </summary>
        public static void Between(double price, int year, out Band band, out Band other, out double share)
        {
            band = BandOf(price, year); other = band; share = 0;
            if (price <= 0) return;
            for (int lo = 0; lo < 2; lo++)
            {
                double a = Ref((Band)lo, year), b = Ref((Band)(lo + 1), year);
                if (price <= a || price >= b) continue;
                double t = Math.Log(price / a) / Math.Log(b / a);
                if ((int)band == lo) { other = (Band)(lo + 1); share = t; }
                else { other = (Band)lo; share = 1 - t; }
                return;
            }
        }

        /// <summary>The price a buyer at this price has in mind: the price itself between the outer reference prices, else the nearest of them.</summary>
        public static double RefAt(double price, int year) { return Math.Max(Ref(Band.Value, year), Math.Min(Ref(Band.Flagship, year), price)); }

        /// <summary>Where a price sits on the scale of bands: 0 at the Value reference price, 1 at Mainstream's, 2 at Flagship's, sliding on a log scale between.</summary>
        public static double Position(double price, int year)
        {
            for (int lo = 0; lo < 2; lo++)
            {
                double a = Ref((Band)lo, year), b = Ref((Band)(lo + 1), year);
                if (price <= a) return lo;
                if (price < b) return lo + Math.Log(price / a) / Math.Log(b / a);
            }
            return 2;
        }

        /// <summary>
        /// How much a phone at this price is held back in a band's shop window (utility points, §7.3): nothing near the
        /// band's own reference price, the full spillover handicap by the next one, and out of sight beyond. A slide, not
        /// a step, so moving a price by a dollar never moves a phone to another set of buyers at once.
        /// </summary>
        public static double Handicap(double price, Band b, int year)
        {
            double d = Math.Abs(Position(price, year) - (int)b);
            double h = Defs.SpilloverHandicap * Rating.Clamp((d - 0.3) / 0.4, 0, 1);
            return d > 1 ? h + 12 * (d - 1) : h;
        }

        /// <summary>A per-band figure read at a price, with no step at a band edge.</summary>
        public static double AtPrice(double price, int year, Func<Band, double> f)
        {
            Band b, o; double w;
            Between(price, year, out b, out o, out w);
            return w <= 0 ? f(b) : f(b) * (1 - w) + f(o) * w;
        }

        /// <summary>ω_k,s: linear between the 2000, 2010 and 2020 keyframes, flat after 2020.</summary>
        public static double[] Omega(Band b, double fy)
        {
            var s = Defs.Segments[(int)b];
            var w = new double[5];
            for (int k = 0; k < 5; k++)
            {
                if (fy <= 2000) w[k] = s.Omega2000[k];
                else if (fy <= 2010) w[k] = s.Omega2000[k] + (s.Omega2010[k] - s.Omega2000[k]) * (fy - 2000) / 10;
                else if (fy <= 2020) w[k] = s.Omega2010[k] + (s.Omega2020[k] - s.Omega2010[k]) * (fy - 2010) / 10;
                else w[k] = s.Omega2020[k];
            }
            return w;
        }

        /// <summary>Fallback median Med0 × g^(y − 2000) (§7.2), used while fewer than 3 products count.</summary>
        public static double FallbackMedian(Band b, int axis, double fy)
        {
            return Defs.Segments[(int)b].Med0[axis] * Math.Pow(Defs.AxisGrowth[axis], Math.Max(0, fy - 2000));
        }

        public static double Mix(Band b, double fy)
        {
            var s = Defs.Segments[(int)b];
            if (fy <= 2000) return s.Mix2000;
            if (fy <= 2012) return s.Mix2000 + (s.Mix2012 - s.Mix2000) * (fy - 2000) / 12;
            if (fy <= 2024) return s.Mix2012 + (s.Mix2024 - s.Mix2012) * (fy - 2012) / 12;
            return s.Mix2024;
        }

        public static double Adopt(double fy)
        {
            double f(double y) { return 1 + (Defs.HandsetG - 1) / (1 + Math.Exp(-Defs.HandsetK * (y - Defs.HandsetYMid))); }
            return f(fy) / f(2000);
        }

        /// <summary>Weight of not buying any named phone this week (see Defs.OthersYear), as the logarithm the share model uses.</summary>
        public static double Outside(int week)
        {
            double fy = FracYear(week), f = Defs.OthersWeight[0];
            for (int i = 1; i < Defs.OthersYear.Length; i++)
            {
                if (fy <= Defs.OthersYear[i - 1]) break;
                double t = Math.Min(1, (fy - Defs.OthersYear[i - 1]) / (Defs.OthersYear[i] - Defs.OthersYear[i - 1]));
                f = Defs.OthersWeight[i - 1] + (Defs.OthersWeight[i] - Defs.OthersWeight[i - 1]) * t;
            }
            return Defs.U0Mature + Math.Log(f);
        }

        public static double Season(int weekOfYear)
        {
            if (weekOfYear >= 40 && weekOfYear <= 50) return 1.35;
            if (weekOfYear <= 8) return 0.85;
            return 1.0;
        }

        /// <summary>Potential buyers a week in band b (§7.1).</summary>
        public static double Demand(Band b, int week)
        {
            double fy = FracYear(week);
            return Defs.HandsetD0 * Adopt(fy) * Mix(b, fy) * Season(WeekOfYear(week));
        }

        public static double Median(List<double> xs)
        {
            if (xs.Count == 0) return 0;
            xs.Sort();
            int n = xs.Count;
            return n % 2 == 1 ? xs[n / 2] : 0.5 * (xs[n / 2 - 1] + xs[n / 2]);
        }
    }
}
