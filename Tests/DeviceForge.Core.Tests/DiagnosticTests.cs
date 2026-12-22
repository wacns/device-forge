using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>
    /// Balance diagnostics: print-only, never fail, and skipped unless HARNESS_DIAG=1. Run them with
    /// HARNESS_DIAG=1 dotnet test Tests/DeviceForge.Core.Tests --filter Diagnostic --logger "console;verbosity=detailed"
    /// </summary>
    public class DiagnosticTests
    {
        private readonly ITestOutputHelper _out;
        public DiagnosticTests(ITestOutputHelper o) { _out = o; }

        private static bool On { get { return Environment.GetEnvironmentVariable("HARNESS_DIAG") == "1"; } }

        /// <summary>Why the §10.1 bulk-order trigger is false in a selling week (T12a), for the greedy bot.</summary>
        [Fact]
        public void DiagnosticOfferTriggers()
        {
            if (!On) return;
            int seeds = 60;
            long weeks = 0, trig = 0, gap = 0, age = 0, reff = 0, rate = 0, held = 0, open = 0, none = 0, offers = 0;
            foreach (var kind in new[] { BotKind.Greedy })
                for (ulong seed = 1000; seed < 1000 + (ulong)seeds; seed++)
                {
                    var g = Game.NewGame(seed);
                    var bot = new Bot(g, BotPolicy.For(kind), seed);
                    for (int w = 0; w < Runner.SliceWeeks && !g.S.Bankrupt; w++)
                    {
                        bot.Week();
                        g.Tick();
                        offers += g.Events.Count(e => e.Kind == EventKind.OfferNew);
                        var sell = g.S.Products.Where(p => p.Owner < 0 && g.OnSale(p) && p.LaunchWeek >= 0).ToList();
                        if (sell.Count == 0) continue;
                        weeks++;
                        if (g.S.Week - g.S.LastOfferWeek < 5) gap++;
                        bool any = false;
                        foreach (var p in sell)
                        {
                            int a = g.S.Week - p.LaunchWeek;
                            bool ok = a >= 2 && a <= 30 && p.Reff >= 6 && g.BulkRate(p) >= 1000 && !g.S.Offers.Any(o => o.Type == 0 && o.ProductId == p.Id);
                            any |= ok;
                        }
                        if (any) { trig++; continue; }
                        var n = sell.OrderByDescending(p => p.LaunchWeek).First();
                        int na = g.S.Week - n.LaunchWeek;
                        if (na < 2 || na > 30) age++;
                        else if (g.S.Offers.Any(o => o.Type == 0 && o.ProductId == n.Id && o.Accepted)) held++;
                        else if (g.S.Offers.Any(o => o.Type == 0 && o.ProductId == n.Id)) open++;
                        else if (n.Reff < 6) reff++;
                        else if (g.BulkRate(n) < 1000) rate++;
                        else none++;
                    }
                }
            Func<long, string> P = x => (100.0 * x / Math.Max(1, weeks)).ToString("0") + "%";
            _out.WriteLine("selling weeks " + weeks + ", offers " + offers + " (one per " + (weeks / (double)Math.Max(1, offers)).ToString("0.0") + " weeks)");
            _out.WriteLine("trigger true " + P(trig) + "; inside the 5-week gap " + P(gap));
            _out.WriteLine("false because: age " + P(age) + ", accepted order pending " + P(held) + ", open offer " + P(open) + ", R_eff < 6 " + P(reff) + ", < 1,000 a week " + P(rate) + ", other " + P(none));
        }

        /// <summary>T5 with one more digit and a 95% interval, for careless and random at HARNESS_SEEDS (default 1,000).</summary>
        [Fact]
        public void DiagnosticBankruptcy()
        {
            if (!On) return;
            int n;
            if (!int.TryParse(Environment.GetEnvironmentVariable("HARNESS_SEEDS"), out n) || n <= 0) n = 1000;
            foreach (var k in new[] { BotKind.Careless, BotKind.Random })
            {
                var rs = Runner.PlayMany(k, n);
                double f = rs.Count(r => r.Bankrupt) / (double)rs.Count, se = Math.Sqrt(f * (1 - f) / rs.Count);
                _out.WriteLine(k + ": " + (100 * f).ToString("0.0") + "% bankrupt (95% CI " + (100 * (f - 1.96 * se)).ToString("0.0") + "-" + (100 * (f + 1.96 * se)).ToString("0.0") + "%), median week " + Runner.Median(rs.Where(r => r.Bankrupt).Select(r => (double)r.BankruptWeek)).ToString("0"));
            }
        }

        /// <summary>Kobbel's price reactions (S2: is there room left above the floor?) and rival bankruptcies, per game, at HARNESS_SEEDS (default 200).</summary>
        [Fact]
        public void DiagnosticRivalReactions()
        {
            if (!On) return;
            int n;
            if (!int.TryParse(Environment.GetEnvironmentVariable("HARNESS_SEEDS"), out n) || n <= 0) n = 200;
            Defs.TiersOf(TrackId.Silicon);
            foreach (var kind in new[] { BotKind.Greedy, BotKind.Random })
            {
                int events = 0, cuts = 0, wars = 0, notCheaper = 0, games = 0; var gone = new int[3]; double cutShare = 0;
                var gate = new object();
                System.Threading.Tasks.Parallel.For(0, n, i =>
                {
                    ulong seed = 1000 + (ulong)i;
                    var g = Game.NewGame(seed);
                    var bot = new Bot(g, BotPolicy.For(kind), seed);
                    int ev = 0, cu = 0, wa = 0, up = 0; double sh = 0;
                    for (int w = 0; w < Runner.SliceWeeks && !g.S.Bankrupt; w++)
                    {
                        bot.Week();
                        var before = g.S.Products.Where(p => p.Owner == 0).ToDictionary(p => p.Id, p => p.Price);
                        g.Tick();
                        foreach (var e in g.Events)
                        {
                            if (e.Kind != EventKind.RivalReaction || e.Rival != 0) continue;
                            ev++;
                            double was;
                            if (e.ProductId < 0 || !before.TryGetValue(e.ProductId, out was)) continue;
                            if (e.Text.Contains("price war")) wa++; else cu++;
                            double now = g.ProductById(e.ProductId).Price;
                            sh += 1 - now / was;
                            if (now > was - 0.5) up++;
                        }
                    }
                    lock (gate) { events += ev; cuts += cu; wars += wa; notCheaper += up; cutShare += sh; if (ev > 0) games++; for (int r = 0; r < 3; r++) if (g.S.Rivals[r].Bankrupt) gone[r]++; }
                });
                _out.WriteLine(kind + ", " + n + " seeds: Kobbel reactions " + (events / (double)n).ToString("0.00") + " a game in " + games + " games (cuts " + (cuts / (double)n).ToString("0.00") + ", price wars " + (wars / (double)n).ToString("0.00") + "), average cut " + (100 * cutShare / Math.Max(1, cuts + wars)).ToString("0.0") + "%, not cheaper " + notCheaper + "; bankrupt K / V / E " + gone[0] + " / " + gone[1] + " / " + gone[2]);
            }
        }

        /// <summary>The shops' typical phone of every band by year, beside the growth curve it replaces from 2003.</summary>
        [Fact]
        public void DiagnosticTypicalPhones()
        {
            if (!On) return;
            for (int b = 0; b < 3; b++)
            {
                _out.WriteLine(Defs.BandNames[b]);
                for (int y = 2000; y <= 2026; y++)
                {
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var t = Drafting.Typical((Band)b, (y - 2000) * 52);
                    var d = t.Design;
                    var r = Bench.Evaluate(d, TechContext.Basic(y));
                    _out.WriteLine(string.Format("{0} {1} ref {2,4:0} cost {3,4:0} | {4} | curve {5} | {6,4:0.0} h {7,3:0} g {8}x{9}x{10} {11:0.0}in clock {12:0.00} heat {13:0.00} bat {14} dead {15} miss {16} gens {17} extras {18} {19} ms", y, ((InputKind)d.Input).ToString().Substring(0, 4),
                        Market.Ref((Band)b, y), t.UnitCost, string.Join(" ", t.Axis.Select(x => x.ToString("0").PadLeft(4))), string.Join(" ", Enumerable.Range(0, 5).Select(k => Market.FallbackMedian((Band)b, k, y).ToString("0").PadLeft(5))),
                        r.Hours, r.Mass, d.W, d.H, d.T, d.Diagonal, d.Clock, r.HeatRatio, r.BatteryCells, r.DeadCells, Rating.MissingMustHaves(d, r, (Band)b, y, null),
                        string.Join(",", Enumerable.Range(0, 9).Select(i => Game.UsedGen(d, (LineId)i) + "/" + Lines.Frontier((LineId)i, (y - 2000) * 52 - 52))), string.Join(",", d.Parts.Where(p => p.Kind >= 2).Select(p => (PartKind)p.Kind)) + (d.Seal ? ",Seal" : ""), sw.ElapsedMilliseconds));
                }
            }
        }

        /// <summary>The T3 ceiling: the best rating a quality-seeking design reaches at x = 1.1 and at ref, by year.</summary>
        [Fact]
        public void DiagnosticRatingCeiling()
        {
            if (!On) return;
            foreach (int weeks in new[] { 30, 60, 90, 120 })
            {
                var rs = new List<double>(); var rsRef = new List<double>();
                for (ulong seed = 1; seed <= 6; seed++)
                {
                    var g = Game.NewGame(seed);
                    var bot = new Bot(g, BotPolicy.For(BotKind.Greedy), seed);
                    for (int w = 0; w < weeks; w++) { bot.Week(); g.Tick(); }
                    var rng = new Rng(seed);
                    foreach (var band in new[] { Band.Mainstream, Band.Flagship, Band.Value })
                    {
                        var c = Designer.Search(g, band, PriceRule.ValueX, 1.1, DesignGoal.Quality, rng, 300, 300);
                        if (c != null) rs.Add(c.Rv.R);
                        var c2 = Designer.Search(g, band, PriceRule.Ref, 1.1, DesignGoal.Quality, rng, 300, 300);
                        if (c2 != null) rsRef.Add(c2.Rv.R);
                    }
                }
                _out.WriteLine("week " + weeks + ": best R at x=1.1 " + string.Join(" ", rs.Select(x => x.ToString("0.0"))) + " | at ref " + string.Join(" ", rsRef.Select(x => x.ToString("0.0"))));
            }
        }
    }
}
