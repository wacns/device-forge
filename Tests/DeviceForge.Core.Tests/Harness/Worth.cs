using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>What one thing that research points buy is worth, on the usual phone of its date.</summary>
    public sealed class StepWorth
    {
        public string Name; public LineId Line; public int Gen, Year; public string Kind;
        public double Rp, Gain, Stars, Dollars, Hours;   // Gain: more weekly profit, as a share
        public double PerPoint { get { return Rp > 0 ? 100 * Gain / Rp : 0; } }
    }

    /// <summary>
    /// The worth of every small upgrade, breakthrough and extra, one at a time and without playing: the usual phone of the month
    /// it opens is taken with and without it, clock, thickness and screen are set again for the best result both times, and the
    /// weekly profit is compared (sales move with e^(0.9 x stars), the share model's rule for a small maker).
    /// </summary>
    public static class Worth
    {
        private static double Sales(Design d, TechContext tc, Drafting.TypicalResult usual, Band band, int week, out double stars, out BenchResult bench)
        {
            stars = 0; bench = Bench.Evaluate(d, tc);
            if (!bench.Legal) return double.MinValue;
            int year = Market.YearOf(week);
            double price = Math.Round(Market.Ref(band, year));
            var inp = new RatingInput
            {
                Price = price, Band = band, FracYear = Market.FracYear(week), Medians = usual.Axis, ValueMedian = 1 / price, CompanyLaunchIndex = 99, Volume = bench.Volume,
                PocketCm3 = Defs.PocketCm3[(int)band], MissingMustHaves = Rating.MissingMustHaves(d, bench, band, year, null), ThrottleContext = bench.ThrottleContext, ObsoleteParts = Game.ObsoleteParts(d, week),
            };
            Array.Copy(bench.Axis, inp.Axis, 5);
            stars = Rating.Compute(inp).R;
            return Math.Exp(0.9 * (stars - 5.5)) * (price * (1 - Defs.ChannelCut) - bench.UnitCost);
        }

        private static double Best(Design from, TechContext tc, Drafting.TypicalResult usual, Band band, int week, out double stars, out BenchResult bench)
        {
            double top = double.MinValue; stars = 0; bench = null;
            double max = Math.Floor(Bench.MaxDiagonal(from, from.DisplayTier) * 10) / 10;
            foreach (double thin in new[] { 0, -0.5, -1, 0.5 })
                foreach (double small in new[] { 0, 0.1, 0.2, 0.4 })
                    for (double clock = 0.6; clock <= 1.001; clock += 0.05)
                    {
                        var d = from.Clone();
                        d.T += thin; d.Clock = clock; d.Diagonal = Math.Max(Defs.MinDiagonal, max - small);
                        double s; BenchResult b;
                        double v = Sales(d, tc, usual, band, week, out s, out b);
                        if (v > top) { top = v; stars = s; bench = b; }
                    }
            return top;
        }

        private static void Set(Design d, LineId line, int gen)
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
        }

        public static List<StepWorth> All(Band band)
        {
            var l = new List<StepWorth>();
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                for (int gen = 1; gen <= Lines.Line(line).Gens; gen++)
                {
                    int week = Math.Max(0, Lines.Gen(line, gen).Week) + 13;
                    var usual = Drafting.Typical(band, week);
                    var tc = TechContext.Basic(Market.YearOf(week));
                    // the phone of a company that has this generation, and one of each step on everything
                    var on = usual.Design.Clone();
                    for (int k = 0; k < 9; k++) { on.Strong[k] = 1; on.Lean[k] = 1; on.Refine[k] = 0; }
                    if (line == LineId.Camera && !Bench.Has(on, PartKind.Camera)) { on.CameraTier = gen; if (!Bench.FitPart(on, tc, PartKind.Camera)) continue; }
                    if (line == LineId.Body && gen < Design.BodyFor(on.Input)) continue;
                    if (line == LineId.Screen && gen < Bench.ScreenFor(on.Input)) continue;
                    var before = on.Clone(); int older = line == LineId.Camera ? gen - 1 : Math.Max(1, gen - 1);
                    Set(on, line, gen); on.Strong[i] = on.Lean[i] = 0;
                    if (!Bench.AutoArrange(on, tc)) continue;
                    double s0, s1; BenchResult b0, b1;
                    double now = Best(on, tc, usual, band, week, out s0, out b0);
                    if (now <= 0) continue;
                    foreach (var kind in new[] { StepKind.Stronger, StepKind.Leaner, StepKind.Refine })
                    {
                        var with = on.Clone(); var than = on.Clone();
                        if (kind == StepKind.Refine) { with.Strong[i] = than.Strong[i] = with.Lean[i] = than.Lean[i] = 2; }
                        (kind == StepKind.Stronger ? with.Strong : kind == StepKind.Leaner ? with.Lean : with.Refine)[i] = 1;
                        double a = kind == StepKind.Refine ? Best(than, tc, usual, band, week, out s0, out b0) : now, b = Best(with, tc, usual, band, week, out s1, out b1);
                        if (a <= 0 || b1 == null) continue;
                        l.Add(new StepWorth { Name = Lines.Gen(line, gen).Name, Line = line, Gen = gen, Year = Market.YearOf(week), Kind = kind.ToString(), Rp = Lines.SmallRp(line, gen, kind == StepKind.Refine ? 4 : 0, week), Gain = b / a - 1, Stars = s1 - s0, Dollars = b1.UnitCost - b0.UnitCost, Hours = b1.Hours - b0.Hours });
                        if (kind != StepKind.Refine) continue;
                        now = Best(on, tc, usual, band, week, out s0, out b0);
                    }
                    if (gen > (line == LineId.Camera ? 0 : 1) && older >= (line == LineId.Camera ? 0 : 1) && !(line == LineId.Body && older < Design.BodyFor(on.Input)) && !(line == LineId.Screen && older < Bench.ScreenFor(on.Input)))
                    {
                        // the breakthrough itself: against the generation before with two small upgrades
                        Set(before, line, older); before.Strong[i] = before.Lean[i] = 1;
                        if (line == LineId.Camera && older == 0) before.Parts.RemoveAll(p => p.Kind == (int)PartKind.Camera);
                        if (!Bench.AutoArrange(before, tc)) continue;
                        double a = Best(before, tc, usual, band, week, out s1, out b1);
                        if (a > 0) l.Add(new StepWorth { Name = Lines.Gen(line, gen).Name, Line = line, Gen = gen, Year = Market.YearOf(week), Kind = "Big", Rp = Lines.BigRp(line, gen, week), Gain = now / a - 1, Stars = s0 - s1, Dollars = b0.UnitCost - b1.UnitCost, Hours = b0.Hours - b1.Hours });
                    }
                }
            }
            foreach (var x in Lines.Extras)
            {
                int week = x.Week + 13;
                if (week >= LongReport.Weeks + 52) continue;
                var usual = Drafting.Typical(band, week);
                var tc = TechContext.Basic(Market.YearOf(week));
                var without = usual.Design.Clone();
                without.Parts.RemoveAll(p => p.Kind == (int)x.Kind); if (x.Id == Lines.FlashId) without.Flash = false; if (x.Id == Lines.SealId) without.Seal = false;
                var with = without.Clone();
                if (x.Id == Lines.FlashId) with.Flash = Bench.Has(with, PartKind.Camera); else if (x.Id == Lines.SealId) with.Seal = true;
                else if (Bench.PartRule(x.Kind, with) != null) continue;
                else with.Parts.Add(new Placement { Kind = (int)x.Kind });
                if (!Bench.AutoArrange(without, tc) || !Bench.AutoArrange(with, tc)) continue;
                double s0, s1; BenchResult b0, b1;
                double a = Best(without, tc, usual, band, week, out s0, out b0), b = Best(with, tc, usual, band, week, out s1, out b1);
                if (a <= 0 || b1 == null) continue;
                l.Add(new StepWorth { Name = x.Name, Line = LineId.Software, Gen = x.Id, Year = x.Year, Kind = "Extra", Rp = Lines.ExtraRp(x.Id), Gain = b / a - 1, Stars = s1 - s0, Dollars = b1.UnitCost - b0.UnitCost, Hours = b1.Hours - b0.Hours });
            }
            return l;
        }

        /// <summary>Below this much more profit a step is one nobody would miss.</summary>
        public const double Pointless = 0.003;

        public static string Table()
        {
            var sb = new StringBuilder();
            sb.AppendLine("WORTH OF ONE STEP on the usual phone of its date: more weekly profit (median over the generations), stars, dollars, points");
            foreach (var band in new[] { Band.Mainstream, Band.Flagship })
            {
                var all = All(band);
                foreach (var g in all.GroupBy(x => x.Kind == "Extra" ? "Extras" : x.Line + " " + x.Kind))
                    sb.AppendLine(string.Format("  {0,-10} {1,-18} gain {2,6} ({3} to {4}) stars {5,5} ${6,6} rp {7,5:0} | gain a 100 points {8}", Defs.BandNames[(int)band], g.Key, Pc(Runner.Median(g.Select(x => x.Gain))), Pc(g.Min(x => x.Gain)), Pc(g.Max(x => x.Gain)),
                        Runner.Median(g.Select(x => x.Stars)).ToString("0.00"), Runner.Median(g.Select(x => x.Dollars)).ToString("0.00"), Runner.Median(g.Select(x => x.Rp)), Pc(Runner.Median(g.Select(x => x.PerPoint)))));
                var none = all.Where(x => x.Gain < Pointless).ToList();
                sb.AppendLine("  " + Defs.BandNames[(int)band] + ": " + none.Count + " of " + all.Count + " gain under " + Pc(Pointless) + ": " + string.Join(", ", none.GroupBy(x => x.Line + " " + x.Kind).Select(g => g.Key + " " + string.Join("/", g.Select(x => x.Kind == "Extra" ? x.Name : x.Gen.ToString())))));
            }
            return sb.ToString();
        }

        private static string Pc(double v) { return (v * 100).ToString("0.0") + "%"; }
    }
}
