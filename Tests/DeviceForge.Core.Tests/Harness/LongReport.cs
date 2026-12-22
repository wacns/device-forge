using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>One game from 2000 to the end of 2026.</summary>
    public sealed class LongRun
    {
        public BotKind Bot;
        public ulong Seed;
        public bool Bankrupt;
        public int EndWeek;
        public double[] Sales = new double[27], Cash = new double[27], NetWorth = new double[27], Research = new double[27], Profit = new double[27];
        public int[] Facility = new int[27], Phones = new int[27];
        public double[] Points = new double[27];           // earned in the year
        public int Bigs, Steps, Extras, LongestWait, WaitAt, LongestBroke, Dropped;
        public double MeanWait;
        public int SaveBytes;
        public readonly List<LaunchRecord> Launch = new List<LaunchRecord>();
        public readonly List<int> RivalsGone = new List<int>();
    }

    /// <summary>The gates of docs/DEPTH.md 11 that need whole games.</summary>
    public sealed class LongReport
    {
        public static readonly BotKind[] Bots = { BotKind.Sensible, BotKind.AllIdeas, BotKind.AllPhone, BotKind.Stronger, BotKind.Leaner, BotKind.NoResearch, BotKind.Slow };
        public const int Weeks = 27 * 52;

        public readonly List<TargetLine> Lines = new List<TargetLine>();
        public readonly StringBuilder Text = new StringBuilder();
        public readonly Dictionary<BotKind, List<LongRun>> Runs = new Dictionary<BotKind, List<LongRun>>();

        public static LongRun Play(BotKind kind, ulong seed, int weeks = Weeks, Action<Game> each = null)
        {
            var g = Game.NewGame(seed);
            var bot = new Bot(g, BotPolicy.For(kind), seed);
            var r = new LongRun { Bot = kind, Seed = seed };
            double earned = 0;
            for (int w = 0; w < weeks; w++)
            {
                int y = w / 52;
                bot.Week();
                g.Tick();
                each?.Invoke(g);
                r.Dropped += g.Events.Count(e => e.Kind == EventKind.PhoneDropped && e.Id == 0);
                if (g.S.Bankrupt) { r.Bankrupt = true; r.EndWeek = w; break; }
                if (g.S.Week % 52 != 0) continue;
                var rep = g.S.Years.Last();
                r.Sales[y] = rep.Revenue; r.Cash[y] = g.S.Cash; r.NetWorth[y] = g.NetWorth(); r.Research[y] = rep.Research; r.Profit[y] = rep.Profit;
                r.Facility[y] = g.S.Facility; r.Points[y] = g.S.People.RpEarned - earned; earned = g.S.People.RpEarned;
                r.Phones[y] = g.S.Products.Count(p => p.Owner < 0 && p.LaunchWeek >= w - 51);
            }
            r.Bigs = bot.Bigs; r.Steps = bot.Steps; r.Extras = bot.Extras; r.LongestBroke = bot.LongestBroke;
            var at = bot.Bought.Distinct().ToList();
            for (int i = 1; i < at.Count; i++) if (at[i] - at[i - 1] > r.LongestWait) { r.LongestWait = at[i] - at[i - 1]; r.WaitAt = at[i - 1]; }
            r.MeanWait = at.Count > 1 ? (at[at.Count - 1] - at[0]) / (double)bot.Bought.Count : 999;
            r.SaveBytes = JsonSerializer.SerializeToUtf8Bytes(g.S, new JsonSerializerOptions { IncludeFields = true }).Length;
            for (int i = 0; i < g.S.Rivals.Count; i++) if (g.S.Rivals[i].Bankrupt) r.RivalsGone.Add(i);
            foreach (var p in g.S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0 || p.Owner >= 0 && p.CreatedWeek < 0) continue;
                r.Launch.Add(new LaunchRecord
                {
                    Owner = p.Owner, Band = p.Band, Year = Market.YearOf(p.LaunchWeek), R = p.Review.R, Price = p.Price, Cost = p.UnitCost, Lived = p.Weekly.Count,
                    Q = p.Review.Q, V = p.Review.V, F = p.Review.F, I = p.Review.I, C = p.Review.C, M = p.Review.M, Qx = p.Review.Qx, X = p.Review.ValueX, Input = p.Design.Input, Units = p.Units,
                });
            }
            return r;
        }

        private static string M(double v) { return Game.Money(v); }
        private static double Med(IEnumerable<double> x) { return Runner.Median(x); }
        private static string P(double f) { return (f * 100).ToString("0") + "%"; }

        private void Add(string id, string what, string measured, string wanted, bool pass) { Lines.Add(new TargetLine { Id = id, What = what, Measured = measured, Wanted = wanted, Pass = pass }); }

        public static LongReport Build(int seeds, BotKind[] bots = null)
        {
            var rep = new LongReport();
            // LONG_OPENS tries other lifetime revenues (in millions) for the Studio, the Tech Building and the Campus: "110,650,2500"
            var opens = (Environment.GetEnvironmentVariable("LONG_OPENS") ?? "").Split(',');
            for (int i = 0; i < 3 && opens.Length == 3; i++) Defs.Facilities[i + 2].OpensAt = 1e6 * double.Parse(opens[i], System.Globalization.CultureInfo.InvariantCulture);
            foreach (var k in bots ?? Bots)
            {
                var res = new LongRun[seeds];
                Parallel.For(0, seeds, i => { res[i] = Play(k, 5000 + (ulong)i); });
                rep.Runs[k] = res.ToList();
            }
            rep.Judge(seeds);
            return rep;
        }

        private void Judge(int seeds)
        {
            Func<BotKind, List<LongRun>> of = k => Runs.ContainsKey(k) ? Runs[k] : new List<LongRun>();
            Func<List<LongRun>, Func<LongRun, double>, double> med = (l, f) => Med(l.Select(f));
            var s = of(BotKind.Sensible);
            if (s.Count > 0)
            {
                var want = new[] { new { y = 2002, lo = 15e6, hi = 40e6 }, new { y = 2006, lo = 60e6, hi = 120e6 }, new { y = 2013, lo = 250e6, hi = 450e6 }, new { y = 2026, lo = 500e6, hi = 1000e6 } };
                foreach (var w in want) { double v = med(s, r => r.Sales[w.y - 2000]); Add("L-sales", "Sensible: sales in " + w.y, M(v), M(w.lo) + " to " + M(w.hi), v >= w.lo && v <= w.hi); }
                var moves = new[] { new { f = 2, a = 2000, b = 2001 }, new { f = 3, a = 2003, b = 2004 }, new { f = 4, a = 2007, b = 2009 }, new { f = 5, a = 2014, b = 2017 } };
                foreach (var m in moves)
                {
                    double v = med(s, r => { int i = Array.FindIndex(r.Facility, x => x >= m.f); return i < 0 ? 2099 : 2000 + i; });
                    Add("L-house", "Sensible: moves into the " + Defs.Facilities[m.f - 1].Name, v.ToString("0"), m.a + " to " + m.b, v >= m.a && v <= m.b);
                }
                double worst = Enumerable.Range(7, 20).Max(y => med(s, r => r.Cash[y] / Math.Max(1, r.Sales[y])));
                Add("L-cash", "Sensible: cash at year end / that year's sales, worst year after 2006 (median)", worst.ToString("0.00"), "<= 1.5", worst <= 1.5);
                double shock = med(s, r => Math.Min(r.Sales[7], Math.Min(r.Sales[8], r.Sales[9])) / Math.Max(1, r.Sales[6]));
                Add("L-touch", "Sensible: worst year of 2007-2009 / 2006", P(shock), "> 60%", shock > 0.6);
                double save = s.Max(r => r.SaveBytes) / 1e6;
                Add("L-save", "Save after 27 years (largest)", save.ToString("0.00") + " MB", "< 4 MB", save < 4);
            }
            foreach (var k in new[] { BotKind.Sensible, BotKind.AllPhone, BotKind.Slow })
            {
                var l = of(k);
                if (l.Count == 0) continue;
                double wait = med(l, r => r.LongestWait), broke = l.Max(r => r.LongestBroke);
                Add("L-wait", k + ": longest wait between two purchases (median, worst seed), mean", wait.ToString("0") + ", " + l.Max(r => r.LongestWait) + " weeks, mean " + med(l, r => r.MeanWait).ToString("0.0") + ", mostly in " + Market.YearOf((int)med(l, r => r.WaitAt)), "<= 8", wait <= 8);
                Add("L-broke", k + ": longest time with nothing affordable (worst seed)", broke.ToString("0") + " weeks", "< 13", broke < 13);
                double share = med(l, r => r.Bigs / 81.0);
                if (k != BotKind.AllPhone) Add("L-bigs", k + ": breakthroughs bought by 2026", P(share) + " (small " + med(l, r => r.Steps).ToString("0") + ", extras " + med(l, r => r.Extras).ToString("0") + ")", k == BotKind.Slow ? ">= 60%" : "75% to 95%", k == BotKind.Slow ? share >= 0.6 : share >= 0.75 && share <= 0.95);
            }
            var rival = Runs.Values.SelectMany(l => l).SelectMany(r => r.Launch.Where(x => x.Owner >= 0)).ToList();
            var ends = Game.ChapterEnds;
            for (int c = 0; c < ends.Length; c++)
            {
                int from = c == 0 ? 2000 : ends[c - 1] + 1;
                var parts = new List<string>(); bool ok = true;
                for (int b = 0; b < 3; b++)
                {
                    var x = rival.Where(l => l.Band == b && l.Year >= from && l.Year <= ends[c]).Select(l => l.R).ToList();
                    double v = Med(x);
                    parts.Add(v.ToString("0.00") + " (" + x.Count / Math.Max(1, seeds * Runs.Count) + ")");
                    if (!(Math.Abs(v - 5.5) <= 0.3)) ok = false;
                }
                Add("L-rival", "Rival ratings " + from + "-" + ends[c] + ", low / middle / top (launches a game)", string.Join(" / ", parts), "5.5 +/- 0.3 each", ok);
            }
            var no = of(BotKind.NoResearch);
            if (no.Count > 0)
            {
                double losing = no.Count(r => r.Bankrupt || Enumerable.Range(7, 4).Any(y => r.Profit[y] < 0)) / (double)no.Count;
                Add("L-stop", "Stops research after 2006: loses money by 2010", P(losing) + " of games, bankrupt " + P(no.Count(r => r.Bankrupt) / (double)no.Count), "> 50%", losing > 0.5);
            }
            foreach (int y in new[] { 2012, 2026 })
            {
                var kinds = new[] { BotKind.Sensible, BotKind.AllIdeas, BotKind.AllPhone, BotKind.Stronger, BotKind.Leaner }.Where(k => of(k).Count > 0).ToList();
                if (kinds.Count < 2) continue;
                var nw = kinds.Select(k => med(of(k), r => r.NetWorth[y - 2000])).ToList();
                double ratio = nw.Min() > 0 ? nw.Max() / nw.Min() : 99;
                Add("L-best", "Net worth " + y + ", best / worst of five characters", ratio.ToString("0.00") + ": " + string.Join(", ", kinds.Select((k, i) => k + " " + M(nw[i]))), "<= 1.5", ratio <= 1.5);
            }

            var sb = Text;
            sb.AppendLine("SOLDERLINE long games: " + seeds + " seeds a bot, 2000-2026. ");
            foreach (var l in Lines) sb.AppendLine(l.ToString());
            sb.AppendLine("RIVALS by chapter and band (launches a game, medians: R Q V F M C, x, price, cost, touch)");
            for (int i = 0; i < Defs.Rivals.Length; i++)
                for (int c = 0; c < ends.Length; c++)
                    for (int b = 0; b < 3; b++)
                    {
                        var l = rival.Where(x => x.Owner == i && x.Band == b && x.Year <= ends[c] && x.Year > (c == 0 ? 0 : ends[c - 1])).ToList();
                        if (l.Count == 0) continue;
                        Func<Func<LaunchRecord, double>, string> f = g => Med(l.Select(g)).ToString("0.00").PadLeft(5);
                        sb.AppendLine(string.Format("  {0,-16} {1} {2} n {3,4:0.0} R {4} Q {5} V {6} F {7} M {8} C {9} x {10} ${11,4:0} cost {12,4:0} {13}", Defs.Rivals[i].Name, ends[c], Defs.BandNames[b].Substring(0, 4), l.Count / (double)(seeds * Runs.Count), f(x => x.R), f(x => x.Q), f(x => x.V), f(x => x.F), f(x => x.M), f(x => x.C), f(x => x.X),
                            Med(l.Select(x => x.Price)), Med(l.Select(x => x.Cost)), P(l.Count(x => x.Input >= 3) / (double)l.Count)));
                    }
            foreach (var kv in Runs)
            {
                sb.AppendLine();
                sb.AppendLine(kv.Key + ": bankrupt " + kv.Value.Count(r => r.Bankrupt) + ", dropped phones " + med(kv.Value, r => r.Dropped) + ", rivals gone " + string.Join(" ", kv.Value.SelectMany(r => r.RivalsGone).GroupBy(i => i).OrderBy(g => g.Key).Select(g => Defs.Rivals[g.Key].Name + " " + g.Count())));
                sb.AppendLine("  year   sales      profit     cash       research   points house phones R(me)  Q     V     F     M     I     C     price touch | rivals R  Q     V     F     M     C");
                for (int y = 0; y < 27; y++)
                {
                    var alive = kv.Value.Where(r => r.Sales[y] > 0).ToList();
                    if (alive.Count == 0) continue;
                    var me = alive.SelectMany(r => r.Launch.Where(l => l.Owner < 0 && l.Year == 2000 + y)).ToList();
                    var he = alive.SelectMany(r => r.Launch.Where(l => l.Owner >= 0 && l.Year == 2000 + y)).ToList();
                    Func<List<LaunchRecord>, Func<LaunchRecord, double>, string> f = (l, g) => l.Count == 0 ? "  -  " : Med(l.Select(g)).ToString("0.00").PadLeft(5);
                    sb.AppendLine(string.Format("  {0} {1,-10} {2,-10} {3,-10} {4,-10} {5,-6:0} {6,-5:0.0} {7,-6:0.0} {8} {9} {10} {11} {12} {13} {14} {15,5} {16,4} | {17} {18} {19} {20} {21} {22}", 2000 + y, M(med(alive, r => r.Sales[y])), M(med(alive, r => r.Profit[y])), M(med(alive, r => r.Cash[y])), M(med(alive, r => r.Research[y])),
                        med(alive, r => r.Points[y]), alive.Average(r => r.Facility[y]), alive.Average(r => r.Phones[y]), f(me, l => l.R), f(me, l => l.Q), f(me, l => l.V), f(me, l => l.F), f(me, l => l.M), f(me, l => l.I), f(me, l => l.C),
                        me.Count > 0 ? Med(me.Select(l => l.Price)).ToString("0") : "-", me.Count > 0 ? P(me.Count(l => l.Input >= 3) / (double)me.Count) : "-", f(he, l => l.R), f(he, l => l.Q), f(he, l => l.V), f(he, l => l.F), f(he, l => l.M), f(he, l => l.C)));
                }
            }
        }
    }
}
