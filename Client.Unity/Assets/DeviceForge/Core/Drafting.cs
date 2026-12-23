using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>The best generation of every line a maker can use in a week, the small upgrades in it, and the extras it knows.</summary>
    public class DraftTech
    {
        public int Week;                                 // the week it builds in
        public int[] Lag = new int[Lines.Count];         // weeks behind the calendar, by line
        public int[] Gen = new int[Lines.Count];
        public List<int> Extras = new List<int>();

        /// <summary>One small upgrade for each half year since a generation opened to this maker, Stronger and Leaner in turn.</summary>
        public virtual void Steps(LineId line, int gen, out int strong, out int lean)
        {
            var g = Lines.Gen(line, gen);
            int n = g == null ? 0 : Math.Max(0, Math.Min(4, (Week - Lag[(int)line] - g.Week) / 26));
            strong = (n + 1) / 2; lean = n / 2;
        }

        public bool Glass { get { return Gen[(int)LineId.Body] >= 6 && Gen[(int)LineId.Screen] >= 6; } }
        public bool Fold { get { return Gen[(int)LineId.Body] >= 9 && Gen[(int)LineId.Screen] >= 9; } }
    }

    /// <summary>
    /// How everybody who is not the player designs a phone: random boards on the shared bench, then small changes. The rivals
    /// use it with the game's dice; the shops' typical phone uses a fixed seed, so it is the same in every game.
    /// </summary>
    public static class Drafting
    {
        public static DraftTech World(int week, double lagYears, double screenLagYears = -1)
        {
            var t = new DraftTech { Week = week };
            for (int i = 0; i < Lines.Count; i++)
            {
                t.Lag[i] = (int)((i == (int)LineId.Screen && screenLagYears >= 0 ? screenLagYears : lagYears) * 52);
                t.Gen[i] = Lines.Frontier((LineId)i, week - t.Lag[i]);
            }
            foreach (var x in Lines.Extras) if (x.Week <= week - t.Lag[(int)LineId.Software]) t.Extras.Add(x.Id);
            return t;
        }

        /// <summary>From this year designers also reach for older, cheaper parts.</summary>
        public const int OldPartsFrom = 2003;

        private static int LeastGen(LineId line, Band band, int year, int input)
        {
            int least = line == LineId.Body ? Design.BodyFor(input) : line == LineId.Screen ? Bench.ScreenFor(input) : 1;
            foreach (var m in Rating.MustHaves) if (m.Line == line && m.Gen > 0 && year >= m.Year && m.Bands[(int)band]) least = Math.Max(least, m.Gen);
            return least;
        }

        /// <summary>However cheap a phone is, no part of it is more than two generations behind what its maker can use.</summary>
        private static int Oldest(DraftTech t, LineId line) { return Math.Max(1, t.Gen[(int)line] - 2); }

        private static void Use(Design d, DraftTech t, LineId line, int gen)
        {
            switch (line)
            {
                case LineId.Chip: d.SocTier = gen; break;
                case LineId.Memory: d.MemoryTier = gen; break;
                case LineId.Storage: d.StorageTier = gen; break;
                case LineId.Screen: d.DisplayTier = gen; break;
                case LineId.Camera: d.CameraTier = gen; break;
                case LineId.Battery: d.CellsTier = gen; break;
                case LineId.Network: d.RadioTier = gen; break;
                case LineId.Software: d.SoftwareTier = gen; break;
                default: d.BodyTier = gen; break;
            }
            int strong, lean;
            t.Steps(line, gen, out strong, out lean);
            d.Strong[(int)line] = strong; d.Lean[(int)line] = lean;
        }

        private static void PickGen(Design d, DraftTech t, LineId line, Band band, int year, Rng rng)
        {
            int best = t.Gen[(int)line];
            if (year >= OldPartsFrom && best > 1)
            {
                // the cheaper the phone, the older its parts may be
                int back = band == Band.Value ? rng.Int(0, 4) : band == Band.Mainstream ? Math.Min(rng.Int(0, 3), rng.Int(0, 3)) : Math.Min(rng.Int(0, 2), rng.Int(0, 2));
                best = Math.Max(Oldest(t, line), Math.Max(best - back, Math.Min(best, LeastGen(line, band, year, d.Input))));
            }
            Use(d, t, line, best);
        }

        private static void Toggle(Design d, PartKind k)
        {
            if (d.Parts.RemoveAll(p => p.Kind == (int)k) == 0) d.Parts.Add(new Placement { Kind = (int)k });
        }

        private static bool Expected(int extra, Band band, int year)
        {
            foreach (var m in Rating.MustHaves) if (m.Extra == extra && year >= m.Year && m.Bands[(int)band]) return true;
            return false;
        }

        /// <summary>A random phone of a shape, arranged and with a screen that fits; null when the parts do not fit.</summary>
        public static Design Sample(DraftTech t, Band band, InputKind shape, double price, TechContext tc, Rng rng)
        {
            int year = tc.Year;
            var d = new Design { Input = (int)shape, PlannedPrice = price };
            bool glass = Bench.Glass(d.Input);
            for (int i = 0; i < Lines.Count; i++) if (i != (int)LineId.Camera) PickGen(d, t, (LineId)i, band, year, rng);
            double wMin, wMax, hMin, hMax, tMin, tMax;
            Bench.BodyLimits(d.BodyTier, d.Strong[(int)LineId.Body], d.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            if (glass)
            {
                d.W = Math.Round(rng.Range(wMin, wMax));
                d.H = Math.Round(rng.Range(hMin, hMax));
                d.T = Math.Max(tMin, Math.Round(rng.Range(tMin, tMin + 5) * 2) / 2);
            }
            else
            {
                d.W = Math.Round(rng.Range(wMin, 58));
                d.H = Math.Round(rng.Range(100, Math.Min(135, hMax)));
                d.T = Math.Max(tMin, Math.Round(rng.Range(tMin, 25) * 2) / 2);
                if (shape == InputKind.FullKeypad && d.BodyTier >= 3 && rng.Chance(0.5)) d.Input = (int)InputKind.CompactKeypad;
                if (shape == InputKind.FullKeypad && year >= OldPartsFrom && d.BodyTier >= 5 && rng.Chance(0.3)) d.Input = (int)InputKind.Slider;
            }
            d.Clock = Math.Round(rng.Range(0.6, 1.0) * 20) / 20;
            d.Parts.Add(new Placement { Kind = (int)PartKind.Radio });
            d.Parts.Add(new Placement { Kind = (int)PartKind.Soc });
            double ex = rng.Next();
            if (ex > 0.15) d.Parts.Add(new Placement { Kind = (int)PartKind.Audio });
            if (ex > 0.45) d.Parts.Add(new Placement { Kind = (int)PartKind.Vibration });
            if (ex > 0.7 && !glass) d.Parts.Add(new Placement { Kind = (int)PartKind.IrPort });
            if (t.Gen[(int)LineId.Camera] > 0)
            {
                bool want = LeastGen(LineId.Camera, band, year, 0) > 1 || year >= (band == Band.Flagship ? 2004 : band == Band.Mainstream ? 2005 : 9999);
                if (rng.Chance(want ? 0.97 : band == Band.Value ? 0.4 : 0.6)) { PickGen(d, t, LineId.Camera, band, year, rng); d.Parts.Add(new Placement { Kind = (int)PartKind.Camera }); }
            }
            if (d.MemoryTier >= 2 && rng.Chance(0.25)) d.Parts.Add(new Placement { Kind = (int)PartKind.Memory });
            if (d.StorageTier >= 2 && rng.Chance(0.25)) d.Parts.Add(new Placement { Kind = (int)PartKind.Storage });
            foreach (int id in t.Extras)
            {
                double p = Expected(id, band, year) ? 0.97 : band == Band.Value ? 0.25 : band == Band.Mainstream ? 0.4 : 0.55;
                if (!rng.Chance(p)) continue;
                var x = Lines.Extra(id);
                if (id == Lines.FlashId) d.Flash = Bench.Has(d, PartKind.Camera);
                else if (id == Lines.SealId) d.Seal = true;
                else if (Bench.PartRule(x.Kind, d) == null) d.Parts.Add(new Placement { Kind = (int)x.Kind });
            }
            if (!Bench.AutoArrange(d, tc)) return null;
            double max = Bench.MaxDiagonal(d, d.DisplayTier);
            if (max < Defs.MinDiagonal) return null;
            d.Diagonal = Math.Round(rng.Range(glass ? 0.8 * max : Defs.MinDiagonal, max) * 10) / 10;
            if (d.Diagonal > max) d.Diagonal = Math.Floor(max * 10) / 10;
            return d;
        }

        /// <summary>A copy with one thing changed, arranged again; null when that does not fit.</summary>
        public static Design Change(Design from, DraftTech t, Band band, TechContext tc, Rng rng)
        {
            var d = from.Clone();
            bool glass = Bench.Glass(d.Input), full = d.Diagonal > Bench.MaxDiagonal(d, d.DisplayTier) - 0.15;
            switch (rng.Int(0, 9))
            {
                case 0: d.Clock = Rating.Clamp(d.Clock + (rng.Chance(0.5) ? 0.05 : -0.05), Defs.MinClock, Defs.MaxClock); break;
                case 1: d.Diagonal += rng.Chance(0.5) ? 0.2 : -0.2; full = false; break;
                case 2: d.T += rng.Chance(0.5) ? 0.5 : -0.5; break;
                case 3: d.H += rng.Chance(0.5) ? 5 : -5; break;
                case 4: d.W += rng.Chance(0.5) ? 2 : -2; break;
                case 5:
                {
                    int k = rng.Int((int)PartKind.Audio, (int)PartKind.Camera);
                    if ((PartKind)k == PartKind.Vibration + 1 && glass) return null;
                    if (Bench.PartRule((PartKind)k, d) != null) return null;
                    Toggle(d, (PartKind)k);
                    break;
                }
                case 6:
                {
                    if (t.Extras.Count == 0) return null;
                    var x = Lines.Extra(t.Extras[rng.Int(0, t.Extras.Count)]);
                    if (x.Id == Lines.FlashId) d.Flash = !d.Flash && Bench.Has(d, PartKind.Camera);
                    else if (x.Id == Lines.SealId) d.Seal = !d.Seal;
                    else { if (Bench.PartRule(x.Kind, d) != null) return null; Toggle(d, x.Kind); }
                    if (x.Kind == PartKind.FrontCamera && !Bench.Has(d, PartKind.FrontCamera)) d.Parts.RemoveAll(p => p.Kind == (int)PartKind.FaceKey);
                    break;
                }
                default:
                {
                    var line = (LineId)rng.Int(0, Lines.Count);
                    int g = d.Gen(line) + (rng.Chance(0.5) ? 1 : -1);
                    if (line == LineId.Camera && !Bench.Has(d, PartKind.Camera))
                    {
                        if (t.Gen[(int)line] < 1) return null;
                        d.Parts.Add(new Placement { Kind = (int)PartKind.Camera });
                        g = t.Gen[(int)line];
                    }
                    if (tc.Year < OldPartsFrom || g < Math.Max(Oldest(t, line), LeastGen(line, band, tc.Year, d.Input)) || g > t.Gen[(int)line]) return null;
                    Use(d, t, line, g);
                    d.Parts.RemoveAll(p => Bench.PartRule((PartKind)p.Kind, d) != null);
                    break;
                }
            }
            double wMin, wMax, hMin, hMax, tMin, tMax;
            Bench.BodyLimits(d.BodyTier, d.Strong[(int)LineId.Body], d.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            d.W = Rating.Clamp(d.W, wMin, wMax); d.H = Rating.Clamp(d.H, hMin, hMax); d.T = Rating.Clamp(d.T, tMin, tMax);
            if (!Bench.AutoArrange(d, tc)) return null;
            double max = Math.Floor(Bench.MaxDiagonal(d, d.DisplayTier) * 10 + 1e-6) / 10;
            if (max < Defs.MinDiagonal) return null;
            d.Diagonal = full ? max : Rating.Clamp(d.Diagonal, Defs.MinDiagonal, max);
            return d;
        }

        /// <summary>
        /// The quality index a designer works to: the bench index, less what reviewers take off for a body too big for a
        /// pocket and for things the shops miss (a rating point is worth 1 / 1.5 doublings of the index, §8.1). From 2003 also
        /// for old parts and for being weak somewhere.
        /// </summary>
        public static double BuyerQx(Design d, BenchResult b, double[] med, double[] omega, Band band, int week)
        {
            int year = Market.YearOf(Math.Max(0, week));
            double pocket = Defs.PocketCm3[(int)band] * (d.Input == (int)InputKind.Fold ? Defs.FoldPocket : 1);
            double marks = Rating.BulkPenalty(b.Volume, pocket) - 0.6 * Rating.MissingMustHaves(d, b, band, year, null);
            if (year >= OldPartsFrom)
            {
                double weak = 0;
                for (int k = 0; k < 5; k++) weak += omega[k] * Math.Max(0, 1 - b.Axis[k] / med[k]);
                marks -= Math.Min(0.75, 0.25 * Game.ObsoleteParts(d, week)) + Math.Min(1.75, 4 * weak);
            }
            return Rating.Qx(b.Axis, med, omega) * Math.Pow(2, marks / 1.5);
        }

        // ---------------------------------------------------------------- the shops' typical phone

        public sealed class TypicalResult { public Design Design; public double[] Axis; public double UnitCost; }

        private static readonly ConcurrentDictionary<int, TypicalResult> Known = new ConcurrentDictionary<int, TypicalResult>();

        /// <summary>What a usual phone costs to make, as a part of its band's price.</summary>
        public static readonly double[] TypicalCost = { 0.56, 0.47, 0.42 };

        /// <summary>
        /// The typical phone of a band in the half year of a week: technology one year old, everything the shops expect, the most
        /// even quality its usual cost can buy. It depends on the date only, so it is worked out once.
        /// </summary>
        public static TypicalResult Typical(Band band, int week)
        {
            int half = Math.Max(0, week) / 26, key = half * 3 + (int)band;
            TypicalResult r;
            if (!Known.TryGetValue(key, out r)) { r = Find(band, half * 26); Known[key] = r; }   // two finders at once find the same phone
            return r;
        }

        private static TypicalResult Find(Band band, int week)
        {
            int year = Market.YearOf(week);
            var tc = TechContext.Basic(year);
            var t = World(week, 1);
            var rng = new Rng(0x50C4E7UL + (ulong)(week / 26 * 3 + (int)band), 11);
            double price = Math.Round(Market.Ref(band, year)), budget = price * TypicalCost[(int)band];
            var omega = Market.Omega(band, year);
            Func<Design, BenchResult, double> score = (d, b) =>
            {
                if (!b.Legal) return double.MinValue;
                double s = 0;
                for (int k = 0; k < 5; k++)
                {
                    // hours count in full up to what the band is used to, then less and less, as buyers see them
                    double a = k == (int)Axis.Stamina ? Rating.StaminaRatio(b.Axis[k] / Market.FallbackMedian(band, k, year)) : b.Axis[k];
                    s += omega[k] * Math.Log(Math.Max(1e-3, a));
                }
                s += Math.Log(2) / 1.5 * (Rating.BulkPenalty(b.Volume, Defs.PocketCm3[(int)band]) - 0.6 * Rating.MissingMustHaves(d, b, band, year, null) - Math.Min(0.75, 0.25 * Game.ObsoleteParts(d, week)));
                return s - 6 * Math.Max(0, b.UnitCost / budget - 1);
            };
            bool glass = t.Glass && year >= (band == Band.Flagship ? 2008 : band == Band.Mainstream ? 2009 : 2011);
            Design best = null; BenchResult bestB = null; double top = double.MinValue;
            for (int i = 0; i < 260; i++)
            {
                var d = Sample(t, band, glass ? InputKind.Touch : InputKind.FullKeypad, price, tc, rng);
                if (d == null) continue;
                var b = Bench.Evaluate(d, tc);
                double s = score(d, b);
                if (s > top) { top = s; best = d; bestB = b; }
            }
            for (int i = 0; i < 500 && best != null; i++)
            {
                var d = Change(best, t, band, tc, rng);
                if (d == null) continue;
                var b = Bench.Evaluate(d, tc);
                double s = score(d, b);
                if (s > top) { top = s; best = d; bestB = b; }
            }
            if (best == null) { best = Bench.Pip1(); bestB = Bench.Evaluate(best, tc); }
            best.Name = "Typical " + Defs.BandNames[(int)band];
            best.PlannedPrice = price;
            return new TypicalResult { Design = best, Axis = (double[])bestB.Axis.Clone(), UnitCost = bestB.UnitCost };
        }
    }
}
