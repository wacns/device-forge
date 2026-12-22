using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using DeviceForge.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>Shops, rivals and old saves over the whole period (docs/DEPTH.md 5.2, 6 and 8.6).</summary>
    public class MarketTests
    {
        private readonly ITestOutputHelper _out;
        public MarketTests(ITestOutputHelper o) { _out = o; }

        [Fact]
        public void TheTypicalPhoneIsSensibleEveryYearAndTheSameInEveryGame()
        {
            var g = Game.NewGame(1); var h = Game.NewGame(2);
            for (int y = 2000; y <= 2027; y++)
            {
                g.S.Week = h.S.Week = (y - 2000) * 52 + 3;
                foreach (Band b in Enum.GetValues(typeof(Band)))
                {
                    var d = g.TypicalPhone(b);
                    Assert.Equal(JsonSerializer.Serialize(d, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(h.TypicalPhone(b), CoreFeatureTests.JsonFields));
                    var r = Bench.Evaluate(d, TechContext.Basic(y));
                    Assert.True(r.Legal, y + " " + b);
                    Assert.Equal(Math.Round(Market.Ref(b, y)), d.PlannedPrice);
                    Assert.True(y < Game.TypicalFrom || r.UnitCost < 0.65 * d.PlannedPrice, y + " " + b + " costs " + r.UnitCost);
                    if (y >= 2003) Assert.Equal(0, Rating.MissingMustHaves(d, r, b, y, null));
                    for (int i = 0; i < Lines.Count; i++) Assert.True(Game.UsedGen(d, (LineId)i) <= Lines.Frontier((LineId)i, g.S.Week - 52 + 3), y + " " + b + " " + (LineId)i);
                    Assert.Equal(y >= (b == Band.Value ? 2011 : b == Band.Mainstream ? 2009 : 2008), Bench.Glass(d.Input));
                }
            }
        }

        [Fact]
        public void ShopsExpectOnlyWhatCouldBeInventedAYearEarlier()
        {
            foreach (var m in Rating.MustHaves)
            {
                int opens = m.Extra >= 0 ? Lines.Extra(m.Extra).Week : m.Line.HasValue && m.Gen > 0 ? Lines.Gen(m.Line.Value, m.Gen).Week : 0;
                Assert.True((m.Year - 2000) * 52 - opens >= 52, m.Name + " " + m.Year);
            }
            Assert.Equal(new[] { "Touch (from 2009)" }, Rating.Upcoming(Band.Mainstream, 2008));
        }

        [Fact]
        public void NobodyBetterScoresWorse()
        {
            int checks = 0, lifted = 0;
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var g = Game.NewGame(seed);
                var bot = new Bot(g, BotPolicy.For(BotKind.Sensible), seed);
                for (int w = 0; w < 12 * 52; w++)
                {
                    bot.Week(); g.Tick();
                    if (w % 40 != 39) continue;
                    foreach (var q in g.S.Products.Where(p => p.Owner >= 0 && g.OnSale(p)).ToList())
                    {
                        // the rival's own phone with a little more of everything, for its price, from the player
                        var d = q.Design.Clone(); d.Owner = -1; d.PlannedPrice = q.Price;
                        var b = Bench.Evaluate(d, g.RivalTech(q.Owner, g.S.Week));
                        for (int k = 0; k < 5; k++) b.Axis[k] = q.Axis[k] * 1.001;
                        var inp = g.RatingInputFor(d, b, q.Price, -1, -1);
                        double r = Rating.Compute(inp).R;
                        Assert.True(r >= Math.Min(10, q.Reff) - 1e-6, "seed " + seed + " week " + g.S.Week + " " + q.Name + ": " + r + " under " + q.Reff);
                        inp.Beaten.Clear();
                        if (Rating.Compute(inp).R < r - 1e-6) lifted++;
                        checks++;
                    }
                }
            }
            _out.WriteLine(checks + " checks, " + lifted + " lifted");
            Assert.True(checks > 200);
        }

        [Fact]
        public void ADollarNeverMovesALaterPhoneMuch()
        {
            double worst = 0; string where = "";
            for (ulong seed = 1000; seed < 1003; seed++)
            {
                var g = Game.NewGame(seed);
                var bot = new Bot(g, BotPolicy.For(BotKind.Sensible), seed);
                for (int w = 0; w < 20 * 52; w++)
                {
                    bot.Week(); g.Tick();
                    if (w % 104 != 60 || w < 156) continue;
                    var d = g.PreviewSuccessor(g.S.Products.Last(p => p.Owner < 0 && p.Review != null).Design);
                    Review before = null;
                    for (int price = 1100; price >= 60; price -= price > 400 ? 3 : 1)
                    {
                        d.PlannedPrice = price;
                        var r = g.RateNow(d, price);
                        if (before != null)
                        {
                            if (Math.Abs(before.R - r.R) > worst) { worst = Math.Abs(before.R - r.R); where = "$" + price + ", seed " + seed + ", week " + g.S.Week; }
                            Assert.True(r.R >= before.R - 0.03, "a cheaper phone scored less at $" + price + ", seed " + seed + ", week " + g.S.Week + ": " + before.R + " to " + r.R);
                        }
                        before = r;
                    }
                }
            }
            _out.WriteLine("largest move " + worst.ToString("0.000") + " at " + where);
            Assert.True(worst <= 0.2, worst + " at " + where);
        }

        [Fact]
        public void ShopsDropAPhoneNobodyWants()
        {
            var g = OpeningTests.PlayGuided(42, 14);
            var p = g.S.Products.First(x => x.Owner < 0);
            for (int k = 0; k < 5; k++) p.Axis[k] *= 0.2;
            p.Review.I = 0; p.Review.F = -1.5;
            g.Tick();
            Assert.True(p.Reff < Game.ShopDropAppeal);
            Assert.Contains(g.Events, e => e.Kind == EventKind.PhoneDropped && e.ProductId == p.Id && e.Id == Game.ShopDropWeeks);
            int due = g.DropWeek(p.Id);
            Assert.Equal(g.S.Week - 1 + Game.ShopDropWeeks, due);
            while (g.S.Week < due) { g.Tick(); Assert.Equal((int)ProductStage.OnSale, p.Stage); }
            g.Tick();
            Assert.Contains(g.Events, e => e.Kind == EventKind.PhoneDropped && e.Id == 0);
            Assert.NotEqual((int)ProductStage.OnSale, p.Stage);
            Assert.Equal(-1, g.DropWeek(p.Id));
        }

        [Fact]
        public void ACheaperSisterIsAnOlderCheaperPhone()
        {
            var g = SpecTests.Modern(2006);
            string err;
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Assert.True(p != null, err);
            var s = g.CheaperSister(p.Id);
            Assert.True(g.Evaluate(s).Legal);
            Assert.True(g.Evaluate(s).UnitCost < g.Evaluate(p.Design).UnitCost);
            Assert.True(s.PlannedPrice < p.Price && s.SocTier == p.Design.SocTier - 1 && s.PredecessorId == -1);
            Assert.False(s.Locked);
            Assert.Null(g.CheaperSister(-5));
        }

        [Fact]
        public void TheRivalsWalkThroughTheYears()
        {
            var first = new Dictionary<string, int>();
            var top = new List<bool>(); var low = new List<bool>();
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var g = Game.NewGame(seed);
                Assert.True(g.S.Rivals.Count(r => g.RivalHere(r.Def)) == 3);
                int enters = 0;
                for (int w = 0; w < 27 * 52; w++)
                {
                    g.S.Cash = 1e6;                                            // the player only watches
                    g.Tick();
                    enters += g.Events.Count(e => e.Kind == EventKind.RivalEnters);
                    Assert.Equal(3 + (g.S.Week > 364 ? 1 : 0) + (g.S.Week > 832 ? 1 : 0), Enumerable.Range(0, g.S.Rivals.Count).Count(i => g.RivalHere(i) && g.S.Week - 1 >= (Defs.Rivals[i].EntersYear - 2000) * 52));
                }
                Assert.Equal(2, enters);
                Assert.Equal(5, g.S.Rivals.Count);
                foreach (var p in g.S.Products.Where(x => x.Owner >= 0 && x.CreatedWeek >= 0))
                {
                    int y = Market.YearOf(p.LaunchWeek);
                    Action<string> mark = k => { int v; if (!first.TryGetValue(k, out v) || y < v) first[k] = y; };
                    if (p.Design.Input == (int)InputKind.Touch) mark("touch");
                    if (p.Design.Input == (int)InputKind.Fold) { mark("fold"); Assert.Equal(1, p.Owner); }
                    if (Bench.Has(p.Design, PartKind.Camera)) mark("camera");
                    if (p.Owner == 3) mark("Corvane"); if (p.Owner == 4) mark("Zhurav");
                    if (Market.YearOf(p.LaunchWeek) >= 2013 && !Bench.Glass(p.Design.Input)) _out.WriteLine(p.Name + " " + y + " band " + p.Band + " input " + p.Design.Input + " $" + p.Price);
                    if (p.Band == 2 && y >= 2012) top.Add(Bench.Glass(p.Design.Input));
                    if (p.Band == 0 && y >= 2013) low.Add(Bench.Glass(p.Design.Input));
                    Assert.True(p.Price >= p.UnitCost * Defs.RivalPriceFloor - 0.51 || p.LaunchWeek < 0, p.Name);
                }
                Assert.DoesNotContain(g.S.Rivals, r => r.Bankrupt && r.Def >= 3);
            }
            Assert.Equal(2007, first["touch"]); Assert.Equal(2007, first["Corvane"]); Assert.Equal(2016, first["Zhurav"]);
            Assert.InRange(first["camera"], 2003, 2004);
            Assert.InRange(first["fold"], 2022, 2026);
            Assert.True(top.All(x => x) && low.All(x => x));
        }

        [Fact]
        public void TheCrowdOfSmallMakersIsNotThereInTheFirstYear()
        {
            for (int w = 0; w <= 52; w++) Assert.Equal(Defs.U0Mature, Market.Outside(w));
            for (int w = 53; w < 27 * 52; w++) Assert.InRange(Market.Outside(w) - Market.Outside(w - 1), -0.06, 0.06);
        }

        // ------------------------------------------------------------ saves of released versions (Data/)

        internal static GameState Load(string name)
        {
            using (var f = File.OpenRead(BenchTests.DataFile(name)))
            using (var z = new GZipStream(f, CompressionMode.Decompress))
                return JsonSerializer.Deserialize<GameState>(z, CoreFeatureTests.JsonFields);
        }

        public static IEnumerable<object[]> OldSaves()
        {
            foreach (var v in new[] { "011", "020" }) foreach (int w in new[] { 0, 5, 30, 100, 157, 300 }) yield return new object[] { "save_" + v + "_" + w + ".json.gz" };
        }

        /// <summary>What v0.2.0 itself asked for one more of the phone on sale in each save ("save|product|dollars").</summary>
        private const string RestockThen = @"
save_011_30|15|80.1529337
save_011_100|35|74.2627650
save_011_157|70|79.8141884
save_011_300|70|60.6338223
save_020_30|15|74.2862304
save_020_100|57|71.0840416
save_020_157|69|66.8761233
save_020_300|69|50.7758790";

        private static double Then(string file, int product)
        {
            foreach (var row in RestockThen.Split('\n'))
            {
                var c = row.Trim().Split('|');
                if (c.Length == 3 && file.StartsWith(c[0] + ".") && int.Parse(c[1]) == product) return double.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture);
            }
            throw new KeyNotFoundException(file + " " + product);
        }

        [Theory]
        [MemberData(nameof(OldSaves))]
        public void OldTechnologyComesAlong(string file)
        {
            var old = Load(file); var s = Load(file);
            var g = Game.FromState(s);
            foreach (var pair in new[] { new[] { 0, 0 }, new[] { 2, 6 }, new[] { 3, 3 }, new[] { 4, 5 }, new[] { 5, 8 } })
            {
                Assert.Equal(old.Tiers[pair[0]], g.BestGen((LineId)pair[1]));
                Assert.Equal(old.Tiers[pair[0]], g.S.Tiers[pair[0]]);
            }
            Assert.Equal(1, g.S.Tiers[(int)TrackId.Process]);
            // what was running goes on where it was, and the lost track pays back
            foreach (var b in old.Bays.Where(b => b.Track >= 0))
            {
                if (b.Track == (int)TrackId.Process) { Assert.True(g.S.Cash >= old.Cash + b.CashPaid - 1); continue; }
                var p = g.S.Tech.Projects.Single(x => x.Line == (int)Defs.LineOf((TrackId)b.Track));
                Assert.Equal(b.Tier, p.Gen);
                Assert.InRange(p.Done / p.Work, 0.001, 1);
                Assert.NotEmpty(p.People);
            }
            Assert.All(g.S.Bays, b => Assert.Equal(-1, b.Track));
            // phones on sale: rating and price as they were, and a restock costs the same
            foreach (var p in g.S.Products)
            {
                var was = old.Products.First(x => x.Id == p.Id);
                Assert.Equal(was.Price, p.Price);
                if (was.Review != null) Assert.Equal(was.Review.R, p.Review.R);
                if (p.Owner >= 0 || p.Stage != (int)ProductStage.OnSale) continue;
                Assert.InRange(g.Evaluate(p.Design).UnitCost / Then(file, p.Id), 0.98, 1.02);
                Assert.True(g.Evaluate(p.Design).Legal, string.Join("; ", g.Evaluate(p.Design).Issues.Select(i => i.Text)));
            }
            int projects = g.S.Tech.Projects.Count;
            for (int w = 0; w < 52; w++) g.Tick();
            Assert.True(projects == 0 || g.S.Tech.Projects.Count < projects);
            var again = Game.FromState(CoreFeatureTests.RoundTrip(g.S));
            Assert.Equal(g.S.Tech.Gen, again.S.Tech.Gen);
            again.Tick(); g.Tick();
            Assert.Equal(g.S.Cash, again.S.Cash, 6);
        }
    }
}
