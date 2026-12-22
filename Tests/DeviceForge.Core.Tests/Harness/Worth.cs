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

        /// <summary>Small changes to a phone for a while, keeping one extra in or out.</summary>
        private static Design Redesign(Design d, ExtraDef x, TechContext tc, Drafting.TypicalResult usual, Band band, int week)
        {
            Func<Design, bool> has = y => x.Id == Lines.FlashId ? y.Flash : x.Id == Lines.SealId ? y.Seal : Bench.Has(y, x.Kind);
            bool keep = has(d);
            var t = Drafting.World(week, 0.5); var rng = new Rng(77, (ulong)x.Id);
            double s; BenchResult b; double top = Sales(d, tc, usual, band, week, out s, out b);
            for (int i = 0; i < 600; i++)
            {
                var c = Drafting.Change(d, t, band, tc, rng);
                if (c == null || has(c) != keep) continue;
                double v = Sales(c, tc, usual, band, week, out s, out b);
                if (v > top) { top = v; d = c; }
            }
            return d;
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
                without = Redesign(without, x, tc, usual, band, week); with = Redesign(with, x, tc, usual, band, week);   // each phone laid out for what is in it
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

        // ---------------------------------------------------------------- talents

        public sealed class TalentWorth { public string Name, What; public double Without, With; public double Profit, Points; public string Note = ""; }

        private static Game Company(int year, string talent, bool everybody = false)
        {
            var g = Game.NewGame(new NewGameOptions { Seed = 11, Tutorial = false, StartYear = year });
            foreach (var p in g.Team()) { p.Talent = -1; p.Talent2 = -1; p.Frugal = -1; p.Badge = -1; }
            var who = g.Team()[1];
            who.Talent = Defs.TalentIndex(talent);
            if (talent == "Frugal") who.Frugal = (int)LineId.Screen;
            return g;
        }

        /// <summary>
        /// One number each talent moves, in the same company with and without it, in a year. Profit: more weekly profit as a share;
        /// Points: more research points as a share of the team's. Both are estimates by the rules, not from whole games.
        /// </summary>
        public static List<TalentWorth> Talents(int year)
        {
            var l = new List<TalentWorth>();
            int week = (year - 2000) * 52;
            var usual = Drafting.Typical(Band.Mainstream, week);
            var none = Company(year, "");
            double team = none.RpPerWeek();
            foreach (var t in Defs.Talents)
            {
                var g = Company(year, t.Name);
                var w = new TalentWorth { Name = t.Name };
                var who = g.Team()[1]; double mine = g.IdeasIf(who) / team;
                var d = usual.Design.Clone(); var b0 = none.Evaluate(d); var b1 = g.Evaluate(d);
                double margin = d.PlannedPrice * (1 - Defs.ChannelCut) - b0.UnitCost;
                double s0, s1; BenchResult x0, x1;
                switch (t.Name)
                {
                    case "Night Owl":
                        w.What = "mood lost in a crunch"; w.Without = none.CrunchRpMorale; w.With = g.CrunchRpMorale; w.Points = (w.Without - w.With) * 12 / 52; w.Note = "a year with one crunch";
                        int saved = g.BuildWeeksSaved(new List<int> { who.Id }) - none.BuildWeeksSaved(new List<int> { none.Team()[1].Id });
                        if (saved > 0) { w.Note += "; a phone they build " + saved + " week sooner"; w.Profit = saved / 40.0; }
                        break;
                    case "Thermal Whisperer":
                    {
                        w.What = "cooling, watts"; w.Without = b0.Cooling; w.With = b1.Cooling;
                        double most = 0;
                        for (int h = 6; h < 54; h += 4) for (int band = 1; band < 3; band++)
                        {
                            var u = Drafting.Typical((Band)band, h * 26); var a = TechContext.Basic(2000 + h / 2); var c = a; c.CoolingBonus = 0.08;
                            double gain = Best(u.Design, c, u, (Band)band, h * 26, out s1, out x1) / Best(u.Design, a, u, (Band)band, h * 26, out s0, out x0) - 1;
                            w.Profit += gain / 24; most = Math.Max(most, gain);
                        }
                        w.Note = "middle and top phones 2003 to 2026, at most +" + Pc(most); break;
                    }
                    case "Packer":
                    {
                        w.What = "battery cells on the usual phones";
                        double p0 = 0, p1 = 0; int n = 0;
                        for (int h = 6; h < 54; h++) for (int band = 0; band < 3; band++)
                        {
                            var u = Drafting.Typical((Band)band, h * 26); var a = u.Design.Clone(); var c = u.Design.Clone(); var tc = TechContext.Basic(2000 + h / 2);
                            Bench.AutoArrange(a, tc); tc.Packer = true; Bench.AutoArrange(c, tc);
                            var ba = Bench.Evaluate(a, tc); var bc = Bench.Evaluate(c, tc);
                            w.Without += ba.BatteryCells / 144.0; w.With += bc.BatteryCells / 144.0; n++;
                            double q0; BenchResult y0; double v0 = Sales(a, tc, u, (Band)band, h * 26, out q0, out y0), v1 = Sales(c, tc, u, (Band)band, h * 26, out q0, out y0);
                            p0 += 1; p1 += v0 > 0 && v1 > 0 ? v1 / v0 : 1;
                        }
                        w.Profit = p1 / p0 - 1; w.Note = "for boards packed by the button"; break;
                    }
                    case "Frugal": w.What = "cost of a phone, $ (Screen)"; w.Without = b0.UnitCost; w.With = b1.UnitCost; w.Profit = (b0.UnitCost - b1.UnitCost) / margin; break;
                    case "Perfectionist":
                    case "Steady Hands":
                        // a phone with new parts, as most are
                        Array.Clear(g.S.Tech.Units, 0, g.S.Tech.Units.Length); Array.Clear(none.S.Tech.Units, 0, none.S.Tech.Units.Length);
                        w.What = "defects, all parts new, %"; w.Without = 100 * none.DefectRate(d, b0); w.With = 100 * g.DefectRate(d, b1);
                        w.Profit = (w.Without - w.With) / 100 * (b0.UnitCost + Defs.ReturnExtraCost) / margin; break;
                    case "Showman": w.What = "people reached a week at a booth, %"; w.Without = 100 * Defs.Venues[2].P; w.With = 100 * (Defs.Venues[2].P + 0.02); w.Profit = 0.02 * 4 * 0.5 / 2; w.Note = "first weeks of each phone"; break;
                    case "Ex-Kobbel": w.What = "weeks Kobbel's launch is known before"; w.With = Game.ExKobbelWarning; w.Note = "news only"; break;
                    case "Battery Heart": case "Pixel Eye": case "Tidy Coder":
                    {
                        var lines = t.Name == "Battery Heart" ? new[] { LineId.Battery } : t.Name == "Pixel Eye" ? new[] { LineId.Screen, LineId.Camera } : new[] { LineId.Software };
                        w.What = "points for one small upgrade";
                        w.Without = none.Small(lines[0], StepKind.Leaner, null).Rp; w.With = g.Small(lines[0], StepKind.Leaner, null).Rp;
                        w.Points = 0.15 * lines.Length / 9.0; w.Note = "if points go to all lines alike"; break;
                    }
                    case "Long Breath":
                        w.What = "weeks between two rests on Ideas"; w.Without = RestAfter(year, ""); w.With = RestAfter(year, t.Name);
                        w.Points = mine * (3 / (w.Without + 3) - (w.With >= 999 ? 0 : 3 / (w.With + 3))); break;
                    case "Spark": w.What = "points of this person in 6 weeks"; w.Without = 6 * none.IdeasIf(none.Team()[1]); w.With = 7 * g.IdeasIf(who); w.Points = mine / 6; break;
                    case "Teacher": w.What = "weeks the others need for skill 6 to 7"; w.Without = 120; w.With = 96; w.Points = 0.25 / 120 * 52 / 6; w.Note = "each year more, while people still learn"; break;
                    case "Finisher":
                    {
                        w.What = "weeks for a breakthrough, alone";
                        w.Without = Weeks(none); w.With = Weeks(g); w.Points = mine * (1 - w.With / Math.Max(1, w.Without)) * 0.2; w.Note = "and it comes sooner"; break;
                    }
                }
                l.Add(w);
            }
            return l;
        }

        private static double Weeks(Game g) { g.S.Cash = 1e9; g.GainRp(1e5, RpSource.Card); string err; var who = g.Team()[1].Id; for (int i = 0; i < Lines.Count && g.S.Tech.Projects.Count == 0; i++) g.StartBreakthrough((LineId)i, new List<int> { who }, out err); return g.S.Tech.Projects.Count > 0 ? g.WeeksLeft(g.S.Tech.Projects[0]) : 0; }

        private static double RestAfter(int year, string talent)
        {
            var g = Company(year, talent); var who = g.Team()[1]; who.Energy = 100;
            for (int w = 0; w < 400; w++) { if (who.Job == (int)Job.Rest) return w; foreach (var p in g.Team()) if (p != who) p.Energy = 100; g.Tick(); g.S.Cash = 1e8; }
            return 999;
        }

        public static string TalentTable(int year)
        {
            var sb = new StringBuilder();
            sb.AppendLine("WHAT EACH TALENT CHANGES in the company that starts in " + year + " (estimates by the rules)");
            foreach (var t in Talents(year))
                sb.AppendLine(string.Format("  {0,-18} {1,-40} {2,8:0.00} -> {3,8:0.00}   profit {4,6}  points {5,6}  {6}", t.Name, t.What, t.Without, t.With, "+" + Pc(t.Profit), "+" + Pc(t.Points), t.Note));
            return sb.ToString();
        }

        private static string Pc(double v) { return (v * 100).ToString("0.0") + "%"; }
    }
}
