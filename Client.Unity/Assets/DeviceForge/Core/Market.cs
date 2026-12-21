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
