using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    /// <summary>One game from 2000 to the end of 2026, as it is kept between runs: plain fields only (a line of JSON).</summary>
    public sealed class LongRun
    {
        public string Bot;
        public ulong Seed;
        public bool Bankrupt;
        public int EndWeek, Start = 2000;
        // by year from 2000
        public double[] Sales = new double[27], Cash = new double[27], NetWorth = new double[27], Research = new double[27], Profit = new double[27], Points = new double[27], Bank = new double[27];
        public int[] Facility = new int[27], Phones = new int[27], People = new int[27], Bought = new int[27], OutOfStock = new int[27];
        public double[][] Share = new double[27][];          // of units: the player, then the rivals
        // what the points bought: "week key price", in order; and the weeks something could be bought that could not the week before
        public List<string> Buys = new List<string>();
        public int LongestBroke, Dropped, Extras, Courses;
        public int[] JobWeeks = new int[5];
        public Dictionary<string, int> Talents = new Dictionary<string, int>();
        public Dictionary<string, int> Fitted = new Dictionary<string, int>();   // extras on the player's phones
        public Dictionary<string, int> Could = new Dictionary<string, int>();    // phones launched since each extra opened
        public int[] Grades = new int[5];                    // points of each chapter's verdict
        public int SaveBytes;
        public List<LaunchRecord> Launch = new List<LaunchRecord>();
        public List<int> RivalsGone = new List<int>();
        public Dictionary<string, int> RivalRescues = new Dictionary<string, int>();

        private List<int> _weeks;
        /// <summary>Weeks in which something was bought.</summary>
        public List<int> Weeks { get { return _weeks ?? (_weeks = Buys.Select(b => int.Parse(b.Substring(0, b.IndexOf(' ')))).Distinct().ToList()); } }
        public int Count(string prefix, int before = 9999) { return Buys.Count(b => { var x = b.Split(' '); return int.Parse(x[0]) < before && x[1].StartsWith(prefix); }); }
        /// <summary>The longest time between two purchases up to a week, and when it began.</summary>
        public int LongestWait(out int at, int before = 9999)
        {
            int most = 0; at = 0;
            var w = Weeks.Where(x => x < before).ToList();
            for (int i = 1; i < w.Count; i++) if (w[i] - w[i - 1] > most) { most = w[i] - w[i - 1]; at = w[i - 1]; }
            return most;
        }
        public int Wait(int before = 9999) { int at; return LongestWait(out at, before); }
        public double MeanWait(int from, int to) { var w = Weeks.Where(x => x >= from && x < to).ToList(); return w.Count > 1 ? (w[w.Count - 1] - w[0]) / (double)(w.Count - 1) : to - from; }
    }

    /// <summary>The gates of docs/DEPTH.md 11 that need whole games.</summary>
    public sealed class LongReport
    {
        public static readonly BotKind[] Bots = { BotKind.Sensible, BotKind.AllIdeas, BotKind.AllPhone, BotKind.Stronger, BotKind.Leaner, BotKind.NoResearch, BotKind.Slow, BotKind.OnlyStronger, BotKind.OnlyLeaner, BotKind.From2007, BotKind.From2016 };
        public const int Weeks = 27 * 52;

        public readonly List<TargetLine> Lines = new List<TargetLine>();
        public readonly StringBuilder Text = new StringBuilder();
        public readonly Dictionary<BotKind, List<LongRun>> Runs = new Dictionary<BotKind, List<LongRun>>();

        public static LongRun Play(BotKind kind, ulong seed, int weeks = Weeks, Action<Game> each = null, Action<BotPolicy> change = null)
        {
            var policy = BotPolicy.For(kind);
            change?.Invoke(policy);
            var g = policy.StartYear > 2000 ? Game.NewGame(new NewGameOptions { Seed = seed, Tutorial = false, StartYear = policy.StartYear }) : Game.NewGame(seed);
            var bot = new Bot(g, policy, seed);
            var r = new LongRun { Bot = kind.ToString(), Seed = seed };
            double earned = 0;
            int seen = 0;
            r.Start = policy.StartYear;
            for (int w = g.S.Week; w < weeks; w++)
            {
                int y = w / 52;
                bot.Week();
                r.Bought[y] += bot.Buys.Count - seen; seen = bot.Buys.Count;
                g.Tick();
                each?.Invoke(g);
                r.Dropped += g.Events.Count(e => e.Kind == EventKind.PhoneDropped && e.Id == 0);
                foreach (var e in g.Events) if (e.Kind == EventKind.RivalReaction && e.Text.EndsWith("has a new owner")) { int n; r.RivalRescues.TryGetValue(e.Text.Split(' ')[0], out n); r.RivalRescues[e.Text.Split(' ')[0]] = n + 1; }
                foreach (var p in g.S.People.All) if (p.Here) r.JobWeeks[p.Job]++;
                var mine = g.S.Products.Where(p => p.Owner < 0 && p.Stage == (int)ProductStage.OnSale).ToList();
                if (mine.All(p => p.Stock - p.BulkReserved <= 0)) r.OutOfStock[y]++;
                if (g.S.Bankrupt) { r.Bankrupt = true; r.EndWeek = w; break; }
                if (g.S.Week % 52 != 0) continue;
                var rep = g.S.Years.Last();
                r.Sales[y] = rep.Revenue; r.Cash[y] = g.S.Cash; r.NetWorth[y] = g.NetWorth(); r.Research[y] = rep.Research; r.Profit[y] = rep.Profit;
                r.Facility[y] = g.S.Facility; r.Points[y] = g.S.People.RpEarned - earned; earned = g.S.People.RpEarned; r.Bank[y] = g.Rp;
                r.Phones[y] = g.S.Products.Count(p => p.Owner < 0 && p.LaunchWeek >= w - 51); r.People[y] = g.TeamSize + 1;
                var sold = new double[6];
                foreach (var x in g.S.ShareWeeks.Skip(Math.Max(0, g.S.ShareWeeks.Count - 52)))
                    for (int b = 0; b < 3; b++) for (int o = 0; o < x.Owners; o++) sold[o] += x.Units[b * x.Owners + o];
                double all = Math.Max(1, sold.Sum());
                r.Share[y] = sold.Select(x => x / all).ToArray();
            }
            r.Buys = bot.Buys; r.Extras = bot.Extras; r.LongestBroke = bot.LongestBroke; r.Courses = bot.Courses;
            foreach (var p in g.S.People.All)
                if (p.Here) foreach (int t in new[] { p.Talent, p.Talent2 }) if (t >= 0) { int n; r.Talents.TryGetValue(Defs.Talents[t].Name, out n); r.Talents[Defs.Talents[t].Name] = n + 1; }
            foreach (var e in g.S.EraResults) if (e.Chapter >= 1 && e.Chapter <= 5) r.Grades[e.Chapter - 1] = e.Points;
            r.SaveBytes = JsonSerializer.SerializeToUtf8Bytes(g.S, new JsonSerializerOptions { IncludeFields = true }).Length;
            for (int i = 0; i < g.S.Rivals.Count; i++) if (g.S.Rivals[i].Bankrupt) r.RivalsGone.Add(i);
            foreach (var p in g.S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0 || p.Owner >= 0 && p.CreatedWeek < 0) continue;
                if (p.Owner < 0)
                {
                    foreach (var x in DeviceForge.Core.Lines.Extras) if (x.Week <= p.LaunchWeek) { int n; r.Could.TryGetValue(x.Name, out n); r.Could[x.Name] = n + 1; }
                    foreach (var x in DeviceForge.Core.Lines.Extras)
                        if (x.Id == DeviceForge.Core.Lines.FlashId ? p.Design.Flash : x.Id == DeviceForge.Core.Lines.SealId ? p.Design.Seal : Bench.Has(p.Design, x.Kind)) { int n; r.Fitted.TryGetValue(x.Name, out n); r.Fitted[x.Name] = n + 1; }
                }
                r.Launch.Add(new LaunchRecord
                {
                    Owner = p.Owner, Band = p.Band, Year = Market.YearOf(p.LaunchWeek), R = p.Review.R, Price = p.Price, Cost = p.UnitCost, Lived = p.Weekly.Count,
                    Q = p.Review.Q, V = p.Review.V, F = p.Review.F, I = p.Review.I, C = p.Review.C, M = p.Review.M, Qx = p.Review.Qx, X = p.Review.ValueX, Input = p.Design.Input, Units = p.Units,
                });
            }
            return r;
        }

        /// <summary>The five characters that must come out alike.</summary>
        public static readonly BotKind[] Characters = { BotKind.Sensible, BotKind.AllIdeas, BotKind.AllPhone, BotKind.Stronger, BotKind.Leaner };

        private static bool BadPlay(LongRun r) { return (BotKind)Enum.Parse(typeof(BotKind), r.Bot) < BotKind.Sensible; }

        private static double SmallOf(LongRun r) { return r.Count("Stronger") + r.Count("Leaner"); }

        /// <summary>Real minutes at normal speed (2x: 6 seconds a week) and with the design's time for decisions (docs/DEPTH.md 5.4).</summary>
        private static string Minutes(double weeks, int year)
        {
            double perYear = year <= 2002 ? 25 : year <= 2006 ? 20 : year <= 2012 ? 18 : year <= 2018 ? 17 : 15;
            return (weeks * 6 / 60).ToString("0.0") + " min running, " + (weeks * perYear / 52).ToString("0.0") + " played";
        }

        private static double InARow(IEnumerable<bool> years) { int most = 0, now = 0; foreach (bool y in years) { now = y ? now + 1 : 0; most = Math.Max(most, now); } return most; }

        private static string M(double v) { return Game.Money(v); }
        private static double Med(IEnumerable<double> x) { return Runner.Median(x); }
        private static string P(double f) { return (f * 100).ToString("0") + "%"; }

        private void Add(string id, string what, string measured, string wanted, bool pass) { Lines.Add(new TargetLine { Id = id, What = what, Measured = measured, Wanted = wanted, Pass = pass }); }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true, IgnoreReadOnlyProperties = true, NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals };

        /// <summary>Plays the games of one part of a run (part 1 of 1: all of them) and keeps each as a line in a folder. The same games come out whatever the number of parts.</summary>
        public static void PlayPart(int seeds, BotKind[] bots, int part, int parts, string folder, int firstSeed = 5000)
        {
            Directory.CreateDirectory(folder);
            var games = new List<KeyValuePair<BotKind, ulong>>();
            for (int i = 0; i < seeds; i++) foreach (var k in bots ?? Bots) games.Add(new KeyValuePair<BotKind, ulong>(k, (ulong)(firstSeed + i)));
            games = games.Where((x, i) => i % parts == part - 1).ToList();
            var lines = new string[games.Count];
            Parallel.For(0, games.Count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, (Environment.ProcessorCount - 2) / parts) }, i => { lines[i] = JsonSerializer.Serialize(Play(games[i].Key, games[i].Value), Json); });
            File.WriteAllLines(Path.Combine(folder, "part-" + part + "-of-" + parts + ".jsonl"), lines);
        }

        /// <summary>The report of every game kept in a folder.</summary>
        public static LongReport FromFolder(string folder)
        {
            var rep = new LongReport();
            foreach (var f in Directory.GetFiles(folder, "part-*.jsonl"))
                foreach (var line in File.ReadLines(f))
                {
                    var r = JsonSerializer.Deserialize<LongRun>(line, Json);
                    var k = (BotKind)Enum.Parse(typeof(BotKind), r.Bot);
                    if (!rep.Runs.ContainsKey(k)) rep.Runs[k] = new List<LongRun>();
                    rep.Runs[k].Add(r);
                }
            foreach (var k in rep.Runs.Keys.ToList()) rep.Runs[k] = rep.Runs[k].OrderBy(r => r.Seed).ToList();
            rep.Judge(rep.Runs.Values.Max(l => l.Count));
            return rep;
        }

        public static LongReport Build(int seeds, BotKind[] bots = null)
        {
            var folder = Path.Combine(Path.GetTempPath(), "solderline-balance-" + Guid.NewGuid().ToString("N"));
            try { PlayPart(seeds, bots, 1, 1, folder); return FromFolder(folder); }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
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
            foreach (var k in new[] { BotKind.Sensible, BotKind.AllIdeas, BotKind.AllPhone, BotKind.Stronger, BotKind.Leaner, BotKind.Slow, BotKind.From2007, BotKind.From2016 })
            {
                var l = of(k);
                if (l.Count == 0) continue;
                foreach (int until in new[] { 2012, 2026 })
                {
                    if (l[0].Start > until) continue;
                    int w = (until + 1 - 2000) * 52, at;
                    double wait = med(l, r => r.Wait(w)), nine = Runner.Quantile(l.Select(r => (double)r.Wait(w)).ToList(), 0.9), over = l.Count(r => r.Wait(w) > 8) / (double)l.Count;
                    // judged on nine games in ten, not on the middle one: a rule for what a player will meet
                    Add("L-wait", k + ": longest wait between two purchases to " + until + ": middle / nine in ten / worst", wait.ToString("0") + " / " + nine.ToString("0") + " / " + l.Max(r => r.Wait(w)) + " weeks, over 8 in " + P(over) + " (" + Minutes(wait, until) + "), mostly in " + Market.YearOf((int)med(l, r => { r.LongestWait(out at, w); return at; })), "nine in ten <= 8", nine <= 8);
                }
                double broke = l.Max(r => r.LongestBroke);
                Add("L-broke", k + ": longest time with nothing affordable (worst seed)", broke.ToString("0") + " weeks", "< 13", broke < 13);
                double share = med(l, r => r.Count("big:") / 81.0);
                if ((k == BotKind.Sensible || k == BotKind.Slow) && l[0].Start == 2000) Add("L-bigs", k + ": breakthroughs bought by 2026", P(share) + " (small " + med(l, SmallOf).ToString("0") + " of 356, refine " + med(l, r => r.Count("Refine")).ToString("0") + ", extras " + med(l, r => r.Extras).ToString("0") + ")", k == BotKind.Slow ? ">= 60%" : "75% to 95%", k == BotKind.Slow ? share >= 0.6 : share >= 0.75 && share <= 0.95);
            }
            var story = Runs.Values.SelectMany(l => l).Where(r => r.Start == 2000 && !BadPlay(r)).ToList();
            var rival = story.SelectMany(r => r.Launch.Where(x => x.Owner >= 0)).ToList();
            var ends = Game.ChapterEnds;
            for (int c = 0; c < ends.Length && story.Count > 0; c++)
            {
                int from = c == 0 ? 2000 : ends[c - 1] + 1;
                var parts = new List<string>(); bool ok = true;
                for (int b = 0; b < 3; b++)
                {
                    var x = rival.Where(l => l.Band == b && l.Year >= from && l.Year <= ends[c]).Select(l => l.R).ToList();
                    double v = Med(x);
                    parts.Add(v.ToString("0.00") + " (" + x.Count / story.Count + ")");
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
                var kinds = Characters.Where(k => of(k).Count > 0).ToList();
                if (kinds.Count < 2) continue;
                var nw = kinds.Select(k => med(of(k), r => r.NetWorth[y - 2000])).ToList();
                double ratio = nw.Min() > 0 ? nw.Max() / nw.Min() : 99;
                Add("L-best", "Net worth " + y + ", best / worst of five characters", ratio.ToString("0.00") + ": " + string.Join(", ", kinds.Select((k, i) => k + " " + M(nw[i]))), "<= 1.5", ratio <= 1.5);
                var only = new[] { BotKind.OnlyStronger, BotKind.OnlyLeaner }.Where(k => of(k).Count > 0).ToList();
                if (s.Count > 0) foreach (var k in only) { double v = med(of(k), r => r.NetWorth[y - 2000]) / med(s, r => r.NetWorth[y - 2000]); Add("L-only", k + " (never buys the other kind): net worth " + y + " / sensible", v.ToString("0.00"), "(for information)", true); }
            }
            foreach (var k in Runs.Keys.OrderBy(k => k))
            {
                if (k == BotKind.NoResearch) continue;
                var l = of(k);
                double broke = l.Count(r => r.Bankrupt) / (double)l.Count;
                if (k < BotKind.Sensible) { Add("L-broken", k + " (plays badly on purpose): bankrupt by 2002, by 2026", P(l.Count(r => r.Bankrupt && r.EndWeek < 156) / (double)l.Count) + ", " + P(broke), "(for information)", true); continue; }
                Add("L-broken", k + ": bankrupt", P(broke), "< 3%", broke < 0.03);
                double red = med(l, r => Enumerable.Range(3, 24).Count(y => r.Profit[y] < 0));
                int row = (int)med(l, r => InARow(r.Profit.Skip(3).Select(v => v < 0)));
                Add("L-red", k + ": years with a loss after 2002, most in a row", red.ToString("0") + ", " + row, "at most 2 in a row", row <= 2);
                double dead = med(l, r => Enumerable.Range(r.Start - 2000, 2027 - r.Start).Count(y => r.Bought[y] < 6 || r.Phones[y] < 1));
                Add("L-dead", k + ": dead years (no phone launched, or under six things bought)", dead.ToString("0"), "0", dead == 0);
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
                        sb.AppendLine(string.Format("  {0,-16} {1} {2} n {3,4:0.0} R {4} Q {5} V {6} F {7} M {8} C {9} x {10} ${11,4:0} cost {12,4:0} {13}", Defs.Rivals[i].Name, ends[c], Defs.BandNames[b].Substring(0, 4), l.Count / (double)story.Count, f(x => x.R), f(x => x.Q), f(x => x.V), f(x => x.F), f(x => x.M), f(x => x.C), f(x => x.X),
                            Med(l.Select(x => x.Price)), Med(l.Select(x => x.Cost)), P(l.Count(x => x.Input >= 3) / (double)l.Count)));
                    }
            foreach (var kv in Runs)
            {
                sb.AppendLine();
                var v = kv.Value;
                sb.AppendLine(kv.Key + ": bankrupt " + v.Count(r => r.Bankrupt) + ", dropped phones " + med(v, r => r.Dropped) + ", rivals gone " + string.Join(" ", v.SelectMany(r => r.RivalsGone).GroupBy(i => i).OrderBy(g => g.Key).Select(g => Defs.Rivals[g.Key].Name + " " + g.Count())) + ", new owners a game " + string.Join(" ", v.SelectMany(r => r.RivalRescues).GroupBy(x => x.Key).Select(g => g.Key + " " + (g.Sum(x => x.Value) / (double)v.Count).ToString("0.0"))));
                sb.AppendLine("  weeks of work: " + string.Join(", ", Enumerable.Range(0, 5).Select(i => (Job)i + " " + P(v.Sum(r => (double)r.JobWeeks[i]) / v.Sum(r => (double)r.JobWeeks.Sum())))) + "; courses " + med(v, r => r.Courses) + "; chapter points " + string.Join(" / ", Enumerable.Range(0, 5).Select(i => med(v, r => r.Grades[i]).ToString("0"))));
                sb.AppendLine("  weeks between purchases by chapter: " + string.Join(", ", ends.Select((e, c) => { int from = Math.Max((c == 0 ? 0 : ends[c - 1] - 1999) * 52, (v[0].Start - 2000) * 52), to = (e - 1999) * 52; if (from >= to) return e + " -"; double m = med(v, r => r.MeanWait(from, to)); return e + " " + m.ToString("0.0") + " (" + Minutes(m, e) + ")"; })));
                sb.AppendLine("  small upgrades by line, of 2 a generation: " + string.Join(", ", Enumerable.Range(0, DeviceForge.Core.Lines.Count).Select(i => (LineId)i + " S" + (v.Average(r => r.Count("Stronger:" + (LineId)i)) / 2 / DeviceForge.Core.Lines.All[i].Gens * 100).ToString("0") + " L" + (v.Average(r => r.Count("Leaner:" + (LineId)i)) / 2 / DeviceForge.Core.Lines.All[i].Gens * 100).ToString("0") + " big " + (v.Average(r => r.Count("big:" + (LineId)i)) / (DeviceForge.Core.Lines.All[i].Gens - (i == (int)LineId.Camera ? 0 : 1)) * 100).ToString("0"))) + " (%)");
                sb.AppendLine("  phones that carry an extra, of those launched since it opened: " + string.Join(", ", DeviceForge.Core.Lines.Extras.Select(x => x.Name + " " + P(v.Sum(r => { int n; r.Fitted.TryGetValue(x.Name, out n); return (double)n; }) / Math.Max(1, v.Sum(r => { int n; r.Could.TryGetValue(x.Name, out n); return (double)n; }))))));
                sb.AppendLine("  year   sales      profit     cash       research   points bank  people house phones R(me)  Q     V     F     M     I     C     price touch | rivals R  Q     V     F     M     C   | share me, rivals");
                for (int y = 0; y < 27; y++)
                {
                    var alive = kv.Value.Where(r => r.Sales[y] > 0).ToList();
                    if (alive.Count == 0) continue;
                    var me = alive.SelectMany(r => r.Launch.Where(l => l.Owner < 0 && l.Year == 2000 + y)).ToList();
                    var he = alive.SelectMany(r => r.Launch.Where(l => l.Owner >= 0 && l.Year == 2000 + y)).ToList();
                    Func<List<LaunchRecord>, Func<LaunchRecord, double>, string> f = (l, g) => l.Count == 0 ? "  -  " : Med(l.Select(g)).ToString("0.00").PadLeft(5);
                    sb.AppendLine(string.Format("  {0} {1,-10} {2,-10} {3,-10} {4,-10} {5,-6:0} {23,-5:0} {24,-6:0.0} {6,-5:0.0} {7,-6:0.0} {8} {9} {10} {11} {12} {13} {14} {15,5} {16,4} | {17} {18} {19} {20} {21} {22} | {25}", 2000 + y, M(med(alive, r => r.Sales[y])), M(med(alive, r => r.Profit[y])), M(med(alive, r => r.Cash[y])), M(med(alive, r => r.Research[y])),
                        med(alive, r => r.Points[y]), alive.Average(r => r.Facility[y]), alive.Average(r => r.Phones[y]), f(me, l => l.R), f(me, l => l.Q), f(me, l => l.V), f(me, l => l.F), f(me, l => l.M), f(me, l => l.I), f(me, l => l.C),
                        me.Count > 0 ? Med(me.Select(l => l.Price)).ToString("0") : "-", me.Count > 0 ? P(me.Count(l => l.Input >= 3) / (double)me.Count) : "-", f(he, l => l.R), f(he, l => l.Q), f(he, l => l.V), f(he, l => l.F), f(he, l => l.M), f(he, l => l.C),
                        med(alive, r => r.Bank[y]), alive.Average(r => r.People[y]), string.Join(" ", Enumerable.Range(0, 6).Select(o => P(alive.Average(r => r.Share[y] != null ? r.Share[y][o] : 0))))));
                }
            }
        }
    }
}
