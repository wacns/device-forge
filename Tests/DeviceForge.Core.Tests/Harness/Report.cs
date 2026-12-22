using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>One gate target with its measured value.</summary>
    public sealed class TargetLine
    {
        public string Id, What, Measured, Wanted;
        public bool Pass;
        public override string ToString() { return string.Format("{0,-6} {1,-4} {2,-58} {3,-44} want {4}", Id, Pass ? "PASS" : "MISS", What, Measured, Wanted); }
    }

    /// <summary>
    /// The balance harness (§16): plays every bot over many seeds on the slice horizon (2000-2002)
    /// and measures the M0 + M1 gate targets. <see cref="Build"/> runs everything and returns the
    /// lines and a printable report.
    /// </summary>
    public sealed class Report
    {
        public readonly List<TargetLine> Lines = new List<TargetLine>();
        public readonly StringBuilder Text = new StringBuilder();
        public readonly Dictionary<BotKind, List<RunResult>> Runs = new Dictionary<BotKind, List<RunResult>>();

        public TargetLine Line(string id) { return Lines.FirstOrDefault(l => l.Id == id); }

        private void Add(string id, string what, string measured, string wanted, bool pass)
        {
            Lines.Add(new TargetLine { Id = id, What = what, Measured = measured, Wanted = wanted, Pass = pass });
        }

        private static string M(double v) { return Game.Money(v); }

        /// <summary>The bots of the first three years.</summary>
        public static readonly BotKind[] ShortBots = { BotKind.Greedy, BotKind.Cautious, BotKind.Careless, BotKind.Focused, BotKind.Random, BotKind.AcceptAll, BotKind.JudgeEach };

        public static Report Build(int seeds, int openingSeeds = 100, int propertyDesigns = 10000)
        {
            var rep = new Report();
            var t0 = DateTime.UtcNow;
            foreach (BotKind k in ShortBots) rep.Runs[k] = Runner.PlayMany(k, seeds);
            double simSec = (DateTime.UtcNow - t0).TotalSeconds;

            var all = rep.Runs.Values.SelectMany(x => x).ToList();
            var sb = rep.Text;
            sb.AppendLine("SOLDERLINE balance harness: " + seeds + " seeds per bot, 2000-2002 (" + Runner.SliceWeeks + " weeks), " + simSec.ToString("0.0") + " s");
            sb.AppendLine();

            // ---- T1 rival launches by band
            var rival = all.SelectMany(r => r.Launch.Where(l => l.Owner >= 0)).ToList();
            bool t1 = true; var t1s = new List<string>();
            for (int b = 0; b < 3; b++)
            {
                var xs = rival.Where(l => l.Band == b).Select(l => l.R).ToList();
                double med = Runner.Median(xs);
                if (xs.Count < 30 || Math.Abs(med - 5.5) > 0.3) t1 = false;   // a band with almost no launches is not measured, so it does not pass
                t1s.Add(Defs.BandNames[b][0] + " " + (xs.Count > 0 ? med.ToString("0.00") : "-") + " (n " + xs.Count + ")");
            }
            rep.Add("T1", "Rival launch R, median per band", string.Join(", ", t1s), "5.5 +/- 0.3 each", t1);

            // ---- T2 junk
            double junkMax = 0;
            for (int y = 2000; y <= 2002; y++) for (int b = 0; b < 3; b++) junkMax = Math.Max(junkMax, Calibration.Junk((Band)b, y).R);
            rep.Add("T2", "Junk (0.6 x medians, +20% price), worst band/year", junkMax.ToString("0.00"), "< 3.0", junkMax < 3.0);

            // ---- T3 greedy launches
            var greedyR = rep.Runs[BotKind.Greedy].SelectMany(r => r.Launch.Where(l => l.Owner < 0).Select(l => l.R)).ToList();
            double gMed = Runner.Median(greedyR), gP90 = Runner.Quantile(greedyR, 0.9);
            rep.Add("T3", "Greedy launches: median / 90th percentile (max)", gMed.ToString("0.00") + " / " + gP90.ToString("0.00") + " (" + (greedyR.Count > 0 ? greedyR.Max() : 0).ToString("0.0") + ", n " + greedyR.Count + ")", "median 6.5-7.5, p90 >= 8.5", gMed >= 6.5 && gMed <= 7.5 && gP90 >= 8.5);

            // ---- T4 Pip 1
            var pip = Calibration.Pip1(149);
            rep.Add("T4", "Pip 1 at $149: R / unit cost", pip.R.ToString("0.00") + " / $" + pip.Cost.ToString("0.00"), "R 5.5-6.5, $60-70", pip.R >= 5.5 && pip.R <= 6.5 && pip.Cost >= 60 && pip.Cost <= 70);

            // ---- T5 bankruptcy
            Func<BotKind, double> bk = k => rep.Runs[k].Count(r => r.Bankrupt) / (double)rep.Runs[k].Count;
            double car = bk(BotKind.Careless), gr = bk(BotKind.Greedy), ca = bk(BotKind.Cautious), ra = bk(BotKind.Random);
            rep.Add("T5", "Bankrupt by end 2002: careless / greedy / cautious / random", P(car) + " / " + P(gr) + " / " + P(ca) + " / " + P(ra), "15-35% / <3% / <3% / <30%",
                car >= 0.15 && car <= 0.35 && gr < 0.03 && ca < 0.03 && ra < 0.30);

            // over-ordering has to hurt somewhere: the same bot, ordering more and more
            var over = new List<string>();
            foreach (double times in new[] { 3.0, 3.5, 4.0 })
                over.Add("x" + times.ToString("0.0") + " " + P(Runner.PlayMany(BotKind.Careless, Math.Min(200, seeds), 1000, p => p.OrderMult = times).Count(r => r.Bankrupt) / (double)Math.Min(200, seeds)));
            rep.Add("T5*", "Careless bot ordering 3 / 3.5 / 4 x its forecast: bankrupt", string.Join(" / ", over), "(diagnostic)", true);

            // ---- T6 focus group
            var player = all.SelectMany(r => r.Launch.Where(l => l.Owner < 0 && l.EstWidth > 0)).ToList();
            double inside = player.Count > 0 ? player.Count(l => Math.Abs(l.R - l.EstMid) <= l.EstWidth + 1e-9) / (double)player.Count : 0;
            rep.Add("T6", "Actual R inside the free focus-group range", P(inside) + " of " + player.Count, ">= 90%", inside >= 0.90);

            // ---- T7 guided opening
            var op = new List<Runner.OpeningResult>();
            for (int i = 0; i < openingSeeds; i++) op.Add(Runner.Opening(42 + (ulong)i));
            double lowMed = Runner.Median(op.Select(o => o.Low)), lowWk = Runner.Median(op.Select(o => (double)o.LowWeek));
            double backMed = Runner.Median(op.Select(o => o.BackAbove < 0 ? 99.0 : o.BackAbove)), w53 = Runner.Median(op.Select(o => o.Week53));
            double okFrac = op.Count(o => o.Low >= 350_000 && o.Low <= 650_000 && o.LowWeek >= 8 && o.LowWeek <= 10 && o.BackAbove >= 20 && o.BackAbove <= 32 && o.Week53 >= 3_500_000) / (double)op.Count;
            rep.Add("T7", "Guided opening: low @wk / back > $1.5M wk / wk-53 cash", M(lowMed) + " @" + lowWk.ToString("0") + " / " + backMed.ToString("0") + " / " + M(w53) + " (" + P(okFrac) + " seeds all ok)",
                "$0.35-0.65M @8-10 / 20-32 / >= $3.5M", lowMed >= 350_000 && lowMed <= 650_000 && lowWk >= 8 && lowWk <= 10 && backMed >= 20 && backMed <= 32 && w53 >= 3_500_000);

            var op2 = new List<Runner.OpeningResult>();
            for (int i = 0; i < openingSeeds; i++) op2.Add(Runner.Opening(42 + (ulong)i, true));
            {
                double l2 = Runner.Median(op2.Select(o => o.Low)), lw2 = Runner.Median(op2.Select(o => (double)o.LowWeek));
                double b2 = Runner.Median(op2.Select(o => o.BackAbove < 0 ? 99.0 : o.BackAbove)), c2 = Runner.Median(op2.Select(o => o.Week53));
                double ok2 = op2.Count(o => o.Low >= 350_000 && o.Low <= 650_000 && o.LowWeek >= 8 && o.LowWeek <= 10 && o.BackAbove >= 20 && o.BackAbove <= 32 && o.Week53 >= 3_500_000) / (double)op2.Count;
                {
                var cr = new List<Runner.CarelessOpening>();
                for (int i = 0; i < openingSeeds; i++) cr.Add(Runner.Careless(42 + (ulong)i));
                var liq = cr.Where(c => c.LiquidatorWeek > 0).Select(c => (double)c.LiquidatorWeek).ToList();
                rep.Add("12.2c", "Careless opening (25k Pip 1 at $179): low @wk / liquidator wk / bankrupt", M(Runner.Median(cr.Select(c => c.Low))) + " @" + Runner.Median(cr.Select(c => (double)c.LowWeek)).ToString("0") +
                    " / " + (liq.Count > 0 ? Runner.Median(liq).ToString("0") + " (" + P(liq.Count / (double)cr.Count) + ")" : "none") + " / " + P(cr.Count(c => c.Bankrupt) / (double)cr.Count) + ", wk-53 " + M(Runner.Median(cr.Select(c => c.Week53))),
                    "about -$0.41M @9 inside the floor / ~13 / survivable", Runner.Median(cr.Select(c => c.Low)) > Defs.OverdraftFloorMin * -1 && cr.Count(c => c.Bankrupt) == 0);
            }
            rep.Add("T7*", "Same, restock counting units on order (2 batches in flight)", M(l2) + " @" + lw2.ToString("0") + " / " + b2.ToString("0") + " / " + M(c2) + " (" + P(ok2) + " seeds all ok)",
                    "(diagnostic)", l2 >= 350_000 && l2 <= 650_000 && lw2 >= 8 && lw2 <= 10 && b2 >= 20 && b2 <= 32 && c2 >= 3_500_000);
            }

            // ---- the opening of docs/DEPTH.md 11: Lithium and the first person who knocks
            {
                var low = new double[openingSeeds]; var at = new int[openingSeeds]; var later = new double[openingSeeds];
                for (int i = 0; i < openingSeeds; i++)
                {
                    int k = i; low[k] = double.MaxValue;
                    var g = OpeningTests.PlayGuided(42 + (ulong)i, 32, (x, w) => { if (x.S.Cash < low[k]) { low[k] = x.S.Cash; at[k] = w + 1; } }, true);
                    later[k] = g.S.Cash;
                }
                double l = Runner.Median(low), w32 = Runner.Median(later), wk = Runner.Median(at.Select(x => (double)x));
                int good = Enumerable.Range(0, openingSeeds).Count(i => low[i] >= 350_000 && low[i] <= 650_000 && at[i] >= 8 && at[i] <= 10 && later[i] > 1_500_000);
                rep.Add("T7h", "Opening with Lithium and one hire: low @wk / cash in week 32", M(l) + " @" + wk.ToString("0") + " / " + M(w32) + " (" + P(good / (double)openingSeeds) + " seeds all ok)", "$0.35-0.65M @8-10 / > $1.5M", l >= 350_000 && l <= 650_000 && wk >= 8 && wk <= 10 && w32 > 1_500_000);
            }

            // ---- T9 monotonicity
            var mono = Calibration.Monotonicity(propertyDesigns, 7);
            rep.Add("T9", "Monotonicity violations (points / price / parts) in " + propertyDesigns + " designs", mono.Points + " / " + mono.Price + " / " + mono.Parts + " (" + mono.Checked + " checks)", "0 / 0 / 0",
                mono.Points == 0 && mono.Price == 0 && mono.Parts == 0);

            // ---- T10 peak week
            var peaksP = all.SelectMany(r => r.Launch.Where(l => l.Owner < 0 && l.PeakAge >= 0).Select(l => (double)l.PeakAge)).ToList();
            var peaksR = all.SelectMany(r => r.Launch.Where(l => l.Owner >= 0 && l.PeakAge >= 0).Select(l => (double)l.PeakAge)).ToList();
            var peaks = peaksP.Concat(peaksR).ToList();
            double pk = Runner.Median(peaks);
            rep.Add("T10", "Median weeks from launch to peak (all / player / rival)", pk.ToString("0") + " / " + Runner.Median(peaksP).ToString("0") + " / " + Runner.Median(peaksR).ToString("0"), "12-30", pk >= 12 && pk <= 30);

            // ---- T12 offers
            var sensible = new[] { BotKind.Greedy, BotKind.Focused, BotKind.JudgeEach, BotKind.AcceptAll, BotKind.Cautious }.SelectMany(k => rep.Runs[k]).ToList();
            double perWeek = sensible.Sum(r => r.Offers) / (double)Math.Max(1, sensible.Sum(r => r.OfferWeeks));
            double every = perWeek > 0 ? 1 / perWeek : 999;
            rep.Add("T12a", "Offer frequency while selling (weeks per offer)", every.ToString("0.0") + " (bulk " + sensible.Sum(r => r.OffersBulk) + ", liquidator " + sensible.Sum(r => r.OffersLiq) + ")", "6-10", every >= 6 && every <= 10);
            var aa = rep.Runs[BotKind.AcceptAll].OrderBy(r => r.Seed).ToList(); var je = rep.Runs[BotKind.JudgeEach].OrderBy(r => r.Seed).ToList();
            var diffs = aa.Zip(je, (a, j) => a.NetWorth - j.NetWorth).ToList();
            double mean = diffs.Average(), sd = Math.Sqrt(diffs.Sum(d => (d - mean) * (d - mean)) / Math.Max(1, diffs.Count - 1));
            double tStat = sd > 0 ? mean / (sd / Math.Sqrt(diffs.Count)) : 0;
            rep.Add("T12b", "Accept-all minus judge-each net worth (paired mean, t)", M(mean) + ", t " + tStat.ToString("0.0") + ", accept-all ahead in " + P(diffs.Count(d => d > 0) / (double)diffs.Count), "accept-all never significantly ahead", !(tStat > 1.65));

            // ---- T13 dominance
            var meds = rep.Runs.ToDictionary(kv => kv.Key, kv => Runner.Median(kv.Value.Select(r => r.NetWorth)));
            double medAll = Runner.Median(meds.Values);
            var top = meds.OrderByDescending(kv => kv.Value).First();
            double ratio = medAll > 0 ? top.Value / medAll : 99;
            rep.Add("T13", "Best bot median net worth / median of bot medians", top.Key + " " + M(top.Value) + " / " + M(medAll) + " = " + ratio.ToString("0.00"), "<= 1.5", ratio <= 1.5);

            // ---- print
            sb.AppendLine("TARGETS");
            foreach (var l in rep.Lines) sb.AppendLine(l.ToString());
            sb.AppendLine();
            sb.AppendLine("BOTS (median over seeds)");
            sb.AppendLine(string.Format("{0,-10} {1,12} {2,12} {3,12} {4,12} {5,8} {6,8} {7,8} {8,9} {9,7} {10,8} {11,8}", "bot", "net worth", "p10 NW", "p90 NW", "min cash", "bankr", "launch", "R med", "offers", "dilem", "stk-out", "stock%") + "  bulk-held");
            foreach (var kv in rep.Runs)
            {
                var rs = kv.Value;
                var rr = rs.SelectMany(r => r.Launch.Where(l => l.Owner < 0).Select(l => l.R)).ToList();
                sb.AppendLine(string.Format("{0,-10} {1,12} {2,12} {3,12} {4,12} {5,8} {6,8:0.0} {7,8:0.00} {8,9:0.0} {9,7:0.0} {10,8} {11,8}", kv.Key,
                    M(Runner.Median(rs.Select(r => r.NetWorth))), M(Runner.Quantile(rs.Select(r => r.NetWorth), 0.1)), M(Runner.Quantile(rs.Select(r => r.NetWorth), 0.9)),
                    M(Runner.Median(rs.Select(r => r.MinCash))), P(bk(kv.Key)), rs.Average(r => r.Launches), Runner.Median(rr), rs.Average(r => r.Offers), rs.Average(r => r.Dilemmas),
                    P(rs.Sum(r => r.StockOutWeeks) / (double)Math.Max(1, rs.Sum(r => r.SellWeeks))), P(rs.Sum(r => Math.Max(0, r.StockValue)) / Math.Max(1, rs.Sum(r => Math.Max(0, r.NetWorth))))) +
                    "  " + P(rs.Sum(r => r.StockOutBulkWeeks) / (double)Math.Max(1, rs.Sum(r => r.StockOutWeeks))));
            }
            sb.AppendLine();
            sb.AppendLine("PLAYER LAUNCH BANDS (share of launches V/M/F)");
            foreach (var kv in rep.Runs)
            {
                var ls = kv.Value.SelectMany(r => r.Launch.Where(l => l.Owner < 0)).ToList();
                if (ls.Count == 0) continue;
                sb.AppendLine(string.Format("{0,-10} {1}", kv.Key, string.Join(" / ", Enumerable.Range(0, 3).Select(b => P(ls.Count(l => l.Band == b) / (double)ls.Count)))) +
                    "   price med " + M(Runner.Median(ls.Select(l => l.Price))) + ", cost med " + M(Runner.Median(ls.Select(l => l.Cost))));
            }
            sb.AppendLine();
            sb.AppendLine("RIVAL LAUNCHES by year and band (median R, n)");
            for (int y = 2000; y <= 2002; y++)
                sb.AppendLine("  " + y + ": " + string.Join(", ", Enumerable.Range(0, 3).Select(b =>
                {
                    var xs = rival.Where(l => l.Year == y && l.Band == b).Select(l => l.R).ToList();
                    return Defs.BandNames[b] + " " + (xs.Count > 0 ? Runner.Median(xs).ToString("0.00") + " p10 " + Runner.Quantile(xs, 0.1).ToString("0.0") + " p90 " + Runner.Quantile(xs, 0.9).ToString("0.0") : "-") + " (" + xs.Count + ")";
                })));
            sb.AppendLine("RIVAL LAUNCH TERMS (medians: R, Q, V, F, C, qx, x, price, cost, share of launches V/M/F)");
            for (int i = 0; i < 3; i++)
            {
                var ls = rival.Where(l => l.Owner == i).ToList();
                if (ls.Count == 0) continue;
                Func<Func<LaunchRecord, double>, string> md = f => Runner.Median(ls.Select(f)).ToString("0.00");
                sb.AppendLine(string.Format("  {0,-16} R {1} Q {2} V {3} F {4} C {5} qx {6} x {7} ${8} cost ${9}  {10}", Defs.Rivals[i].Name, md(l => l.R), md(l => l.Q), md(l => l.V), md(l => l.F), md(l => l.C), md(l => l.Qx), md(l => l.X),
                    md(l => l.Price), md(l => l.Cost), string.Join("/", Enumerable.Range(0, 3).Select(b => P(ls.Count(l => l.Band == b) / (double)ls.Count)))));
            }
            {
                var ls = all.SelectMany(r => r.Launch.Where(l => l.Owner < 0)).ToList();
                Func<Func<LaunchRecord, double>, string> md = f => Runner.Median(ls.Select(f)).ToString("0.00");
                sb.AppendLine(string.Format("  {0,-16} R {1} Q {2} V {3} F {4} C {5} qx {6} x {7} I {8}", "(player, all)", md(l => l.R), md(l => l.Q), md(l => l.V), md(l => l.F), md(l => l.C), md(l => l.Qx), md(l => l.X), md(l => l.I)));
            }
            sb.AppendLine();
            sb.AppendLine("GUIDED OPENING (" + op.Count + " seeds): Pip 1 R median " + Runner.Median(op.Select(o => o.PipR)).ToString("0.00") + ", units in 53 weeks " + Runner.Median(op.Select(o => (double)o.PipUnits)).ToString("0") +
                ", low " + M(Runner.Quantile(op.Select(o => o.Low), 0.1)) + ".." + M(Runner.Quantile(op.Select(o => o.Low), 0.9)) + ", week-53 cash " + M(Runner.Quantile(op.Select(o => o.Week53), 0.1)) + ".." + M(Runner.Quantile(op.Select(o => o.Week53), 0.9)) +
                ", liquidator offers " + op.Sum(o => o.Liquidators) + " (first median wk " + Runner.Median(op.Where(o => o.FirstLiquidatorWeek > 0).Select(o => (double)o.FirstLiquidatorWeek)).ToString("0") + ")");
            sb.AppendLine("  with restock counting units on order: units " + Runner.Median(op2.Select(o => (double)o.PipUnits)).ToString("0") + ", week-53 cash " + M(Runner.Quantile(op2.Select(o => o.Week53), 0.1)) + ".." + M(Runner.Quantile(op2.Select(o => o.Week53), 0.9)));
            return rep;
        }

        private static string P(double f) { return (f * 100).ToString("0") + "%"; }
    }
}
