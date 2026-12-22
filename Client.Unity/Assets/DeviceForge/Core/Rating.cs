using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>Everything the rating formula needs that is not on the bench (§8.1).</summary>
    public sealed class RatingInput
    {
        public double[] Axis = new double[5];    // device axis points
        public double Price;
        public Band Band;
        public double FracYear;
        public double[] Medians = new double[5]; // Med_k,s
        public double ValueMedian;               // median(qx / P) in the band
        public double[] Omega;                   // axis weights at this price; null: the band's own weights
        public int OtherBand;                    // the neighbour band that counts too (OtherShare 0: none)
        public double OtherShare;
        public double Volume, PocketCm3;         // body size and what a pocket takes at this price (0: not judged)
        public double MissingMustHaves;          // between two bands this can be a fraction
        public List<string> MissingNames = new List<string>();
        // Innovation parts
        public int CompanyLaunchIndex;           // 1 for the company's first device in the category
        public int FirstEverTiers;               // tiers on sale for the first time anywhere
        public bool NewTierInLine;               // first use of a newer tier vs the predecessor
        // Context parts
        public double WeeksSinceSameBand = 999;
        public double AvgLastRatings;            // of the last 3 in the line; 0 if none
        public int ObsoleteParts;
        public double ThrottleContext;           // 0, -0.25, -0.5
        public bool DefectReputation;
        public bool NoRealUpgrade;
        public double NoUpgradeShare = 1;        // 0..1: how much of the "no real upgrade" mark applies (it fades in under +10%)
        public double Brand;                     // loyalty in the segment (0..0.5)
        public double Hype;                      // 0 when not announced
        public bool Scandal;                     // a denied defect story blew up: -0.5 on the next launch
        /// <summary>Rival phones this one is at least as good as everywhere, for no more money: their appeal today, and how surely (0 to 1).</summary>
        public List<KeyValuePair<double, double>> Beaten = new List<KeyValuePair<double, double>>();
    }

    public static class Rating
    {
        public static double Clamp(double v, double lo, double hi) { return v < lo ? lo : v > hi ? hi : v; }

        /// <summary>
        /// How much a buyer values hours of stamina against the median: in full up to the median, then less and less
        /// (a phone that lasts three days is not three times as good as one that lasts a day).
        /// </summary>
        public static double StaminaRatio(double r)
        {
            if (r <= 1) return r;
            double c = Defs.StaminaCap - 1;
            return 1 + c * Math.Tanh((r - 1) / c);
        }

        /// <summary>The mark for a body too big for a pocket: 0 up to the pocket size, then down in a straight line.</summary>
        public static double BulkPenalty(double cm3, double pocketCm3)
        {
            if (pocketCm3 <= 0 || cm3 <= pocketCm3) return 0;
            return -Math.Min(Defs.BulkMax, Defs.BulkPerCm3 * (cm3 - pocketCm3));
        }

        /// <summary>qx = Σ ω_k × min(2, a_k / Med_k), with stamina levelling off above the median (§5.1).</summary>
        public static double Qx(double[] axis, double[] med, double[] omega, double[] rOut = null)
        {
            double qx = 0;
            for (int k = 0; k < 5; k++)
            {
                double r = med[k] > 0 ? Math.Min(2.0, axis[k] / med[k]) : 1;
                if (k == (int)Axis.Stamina) r = StaminaRatio(r);
                if (rOut != null) rOut[k] = r;
                qx += omega[k] * r;
            }
            return qx;
        }

        public static Review Compute(RatingInput inp)
        {
            var rv = new Review();
            var omega = inp.Omega ?? Market.Omega(inp.Band, inp.FracYear);
            rv.Omega = (double[])omega.Clone();
            rv.OtherBand = inp.OtherShare > 0 ? inp.OtherBand : (int)inp.Band;
            rv.OtherShare = inp.OtherShare;
            double qx = Qx(inp.Axis, inp.Medians, omega, rv.R_k);
            rv.Qx = qx;
            Array.Copy(inp.Medians, rv.Med, 5);

            rv.Q = Clamp(1.5 * Math.Log(Math.Max(1e-6, qx), 2), -2, 1.5);

            double x = inp.ValueMedian > 0 && inp.Price > 0 ? (qx / inp.Price) / inp.ValueMedian : 1;
            rv.ValueX = x;
            rv.V = Clamp(2 * Math.Tanh(1.5 * (x - 1)), -2, 2);

            double shortfall = 0;
            for (int k = 0; k < 5; k++) shortfall += omega[k] * Math.Max(0, 1 - rv.R_k[k]);
            rv.F = Clamp(0.25 - 4.0 * shortfall, -1.5, 0.25);

            rv.M = Math.Max(-1.8, -0.6 * inp.MissingMustHaves);

            double[] newcomer = { 0.5, 0.35, 0.2, 0.05 };
            rv.Newcomer = inp.CompanyLaunchIndex >= 1 && inp.CompanyLaunchIndex <= 4 ? newcomer[inp.CompanyLaunchIndex - 1] : 0;
            rv.FirstEver = inp.FirstEverTiers > 0 ? 0.5 : 0;
            rv.NewTier = inp.NewTierInLine ? 0.25 : 0;
            rv.I = Math.Min(1.0, rv.Newcomer + rv.FirstEver + rv.NewTier);

            rv.Cooldown = -0.75 * Math.Max(0, 1 - inp.WeeksSinceSameBand / 26.0);
            rv.Expectation = -0.25 * Math.Max(0, inp.AvgLastRatings - 7);
            rv.Obsolete = Math.Max(-0.75, -0.25 * inp.ObsoleteParts);
            rv.Throttle = inp.ThrottleContext;
            rv.DefectRep = inp.DefectReputation ? -0.3 : 0;
            rv.NoUpgrade = inp.NoRealUpgrade ? -0.3 * Clamp(inp.NoUpgradeShare, 0, 1) : 0;
            rv.Brand = Clamp(inp.Brand, 0, 0.5);
            if (inp.Scandal) rv.DefectRep -= 0.5;
            rv.Volume = inp.Volume;
            rv.Bulk = BulkPenalty(inp.Volume, inp.PocketCm3);
            rv.C = Context(rv);
            NoWorseThanBeaten(rv, inp);

            double pre = Defs.RatingBase + rv.Q + rv.V + rv.F + rv.M + rv.I + rv.C;
            rv.Hy = inp.Hype > 0 ? Clamp(-0.25 * Math.Max(0, inp.Hype - pre - 1), -0.5, 0) : 0;

            double raw = pre + rv.Hy;
            rv.R = Clamp(raw, 1.0, 10.0);

            for (int p = 0; p < Defs.Personas.Length; p++)
            {
                var pd = Defs.Personas[p];
                double s = Defs.RatingBase + pd.Q * rv.Q + pd.V * rv.V + pd.F * rv.F + pd.M * rv.M + pd.I * rv.I + pd.C * rv.C + rv.Hy;
                rv.Persona[p] = s;   // unclamped; the card clamps for display (§8.4)
            }
            return rv;
        }

        private static double Context(Review rv)
        {
            return Clamp(rv.Cooldown + rv.Expectation + rv.Obsolete + rv.Throttle + rv.DefectRep + rv.NoUpgrade + rv.Bulk + rv.Brand, -2, 0.9);
        }

        /// <summary>
        /// A phone never scores under a rival's that it beats everywhere. Reviewers first drop what they held against it for
        /// its maker's other phones and its age; whatever is still missing goes to quality.
        /// </summary>
        private static void NoWorseThanBeaten(Review rv, RatingInput inp)
        {
            if (inp.Beaten.Count == 0) return;
            Func<double> sum = () => Defs.RatingBase + rv.Q + rv.V + rv.F + rv.M + rv.I + rv.C;
            double now = sum(), want = now;
            foreach (var q in inp.Beaten) want = Math.Max(want, now + q.Value * (Math.Min(10, q.Key) - now));
            if (want - now < 1e-9) return;
            rv.Cooldown = Forgive(rv.Cooldown, ref want, now); rv.C = Context(rv); now = sum();
            rv.Expectation = Forgive(rv.Expectation, ref want, now); rv.C = Context(rv); now = sum();
            rv.NoUpgrade = Forgive(rv.NoUpgrade, ref want, now); rv.C = Context(rv); now = sum();
            rv.Obsolete = Forgive(rv.Obsolete, ref want, now); rv.C = Context(rv); now = sum();
            rv.Q += Math.Max(0, want - now);
        }

        private static double Forgive(double mark, ref double want, double now) { return Math.Min(0, mark + Math.Max(0, want - now)); }

        /// <summary>Live shelf appeal (§7.3): Q, V and M recomputed against today's market, everything else frozen; loyalty left out.</summary>
        public static double ShelfAppeal(Review launch, double[] axis, double price, Band band, double fy, double[] medians, double valueMedian, double missingMustHaves, double[] omega = null)
        {
            if (omega == null) omega = Market.Omega(band, fy);
            double qx = Qx(axis, medians, omega);
            double q = Clamp(1.5 * Math.Log(Math.Max(1e-6, qx), 2), -2, 1.5);
            double x = valueMedian > 0 && price > 0 ? (qx / price) / valueMedian : 1;
            double v = Clamp(2 * Math.Tanh(1.5 * (x - 1)), -2, 2);
            double m = Math.Max(-1.8, -0.6 * missingMustHaves);
            double cNoBrand = Clamp(launch.C - launch.Brand, -2, 0.9);
            return Clamp(Defs.RatingBase + q + v + launch.F + m + launch.I + cNoBrand + launch.Hy, 1, 10);
        }

        // ---------------------------------------------------------------- what shops expect (docs/DEPTH.md 5.2)

        public sealed class MustHave
        {
            public int Year;
            public bool[] Bands;
            public string Name;
            public LineId? Line;                 // the line it hangs on, or null: Extra
            public int Gen;                      // the generation that meets it (0: none does)
            public int Extra = -1;               // the extra that meets it
            public Func<Design, BenchResult, bool> Met;
        }

        public static readonly MustHave[] MustHaves =
        {
            Gen(2003, 0, 1, 1, "Colour display", LineId.Screen, 3),
            Gen(2004, 0, 0, 1, "Camera", LineId.Camera, 1),
            Gen(2005, 0, 1, 0, "Camera", LineId.Camera, 1),
            new MustHave { Year = 2006, Bands = new[] { true, true, true }, Name = "8 h stamina", Line = LineId.Battery, Met = (d, b) => b.Hours >= 8 },
            Touch(2009, 0, 1, 1),
            Touch(2011, 1, 0, 0),
            Gen(2011, 1, 0, 0, "Colour display", LineId.Screen, 3),
            Gen(2011, 0, 1, 1, "Apps", LineId.Software, 6),
            Gen(2013, 0, 1, 1, "Fast network", LineId.Network, 6),
            Fit(2015, 0, 0, 1, "Finger or face key", 8, (d, b) => Bench.Has(d, PartKind.FingerKey) || Bench.Has(d, PartKind.FaceKey)),
            Fit(2016, 0, 1, 0, "Finger or face key", 8, (d, b) => Bench.Has(d, PartKind.FingerKey) || Bench.Has(d, PartKind.FaceKey)),
            Gen(2017, 0, 0, 1, "Two lenses", LineId.Camera, 7),
            Fit(2018, 0, 0, 1, "Splash seal", Lines.SealId, (d, b) => d.Seal),
            Fit(2019, 0, 1, 0, "Splash seal", Lines.SealId, (d, b) => d.Seal),
            Gen(2020, 0, 0, 1, "Smooth screen", LineId.Screen, 10),
            Gen(2021, 0, 0, 1, "Next network", LineId.Network, 8),
            Gen(2022, 0, 1, 0, "Next network", LineId.Network, 8),
            Gen(2023, 0, 1, 1, "Night photos", LineId.Camera, 8),
            Gen(2026, 0, 0, 1, "Helper", LineId.Software, 10),
        };

        private static MustHave Gen(int year, int value, int middle, int top, string name, LineId line, int gen)
        {
            return new MustHave { Year = year, Bands = new[] { value > 0, middle > 0, top > 0 }, Name = name, Line = line, Gen = gen, Met = (d, b) => Game.UsedGen(d, line) >= gen };
        }

        private static MustHave Touch(int year, int value, int middle, int top)
        {
            return new MustHave { Year = year, Bands = new[] { value > 0, middle > 0, top > 0 }, Name = "Touch", Line = LineId.Screen, Gen = 6, Met = (d, b) => Bench.Glass(d.Input) };
        }

        private static MustHave Fit(int year, int value, int middle, int top, string name, int extra, Func<Design, BenchResult, bool> met)
        {
            return new MustHave { Year = year, Bands = new[] { value > 0, middle > 0, top > 0 }, Name = name, Extra = extra, Met = met };
        }

        public static int MissingMustHaves(Design d, BenchResult b, Band band, int year, List<string> names)
        {
            int n = 0;
            foreach (var m in MustHaves)
            {
                if (year < m.Year || !m.Bands[(int)band]) continue;
                if (!m.Met(d, b)) { n++; if (names != null) names.Add(m.Name); }
            }
            return Math.Min(3, n);
        }

        /// <summary>Must-haves arriving within the next year, for the bench checklist.</summary>
        public static List<string> Upcoming(Band band, int year)
        {
            var list = new List<string>();
            foreach (var m in MustHaves)
                if (m.Bands[(int)band] && m.Year > year && m.Year <= year + 1) list.Add(m.Name + " (from " + m.Year + ")");
            return list;
        }
    }
}
