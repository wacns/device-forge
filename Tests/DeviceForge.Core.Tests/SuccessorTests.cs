using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace DeviceForge.Core.Tests
{
    /// <summary>The rival price floor, rival copies, the successor line and the next-phone estimate.</summary>
    public class SuccessorTests
    {
        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };
        private static string Dump(Game g) { return JsonSerializer.Serialize(g.S, Json); }
        private static Product Pip(Game g) { return g.S.Products.First(p => p.Owner < 0); }

        // ------------------------------------------------------------ rival price floor

        [Fact]
        public void NoRivalPhoneIsEverSoldUnderBreakEven()
        {
            int seen = 0;
            for (ulong seed = 1000; seed < 1020; seed++)
            {
                var g = Game.NewGame(seed);
                var bot = new Harness.Bot(g, Harness.BotPolicy.For(Harness.BotKind.Greedy), seed);
                for (int w = 0; w < 156 && !g.S.Bankrupt; w++)
                {
                    bot.Week();
                    g.Tick();
                    foreach (var p in g.S.Products)
                    {
                        if (p.Owner < 0 || p.CreatedWeek < 0) continue;
                        seen++;
                        // rounding to a shelf price (.99) can take off up to 51 cents
                        Assert.True(p.Price >= p.UnitCost * 1.34 - 0.51, p.Name + " at " + p.Price + " costs " + p.UnitCost + " (seed " + seed + ", week " + g.S.Week + ")");
                    }
                }
            }
            Assert.True(seen > 1000);
        }

        [Fact]
        public void KobbelCallsAPriceWarOnlyWhenHeCanCut()
        {
            foreach (bool room in new[] { true, false })
            {
                var g = OpeningTests.PlayGuided(42, 30);
                var k = g.S.Products.First(p => p.Owner == 0 && g.OnSale(p));
                foreach (var p in g.S.Products) if (p.Owner == 0 && p != k) p.Stage = (int)ProductStage.Discontinued;
                var mine = Pip(g);
                k.Band = 0; mine.Band = 0;
                k.Price = 80; mine.Price = 60;
                k.UnitCost = room ? 40 : 60;   // the floor is $53.60, then $80.40
                g.S.Rivals[0].Cash = 5_000_000; g.S.Rivals[0].NextRelease = g.S.Week + 50;
                g.S.Rivals[0].LastReaction = -1000; g.S.Rivals[0].PriceWarUntil = -1; k.LossWeeks = 0;
                g.Tick();
                Assert.Equal(room, g.Events.Any(e => e.Kind == EventKind.RivalReaction && e.Text.Contains("price war")));
                if (room) Assert.True(k.Price < 80); else Assert.Equal(80, k.Price);
            }
        }

        // ------------------------------------------------------------ rival copies

        [Fact]
        public void ACopyOfYourPhoneIsAnnouncedOnceWithItsSource()
        {
            int copies = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var g = OpeningTests.PlayGuided(seed, 14);
                var mine = Pip(g);
                mine.Cloned = false; mine.TopTwoWeeks = 4; g.S.Rivals[2].CloneDue = -1;
                int events = 0;
                for (int w = 0; w < 19; w++)
                {
                    g.Tick();
                    foreach (var e in g.Events.Where(e => e.Kind == EventKind.RivalClone))
                    {
                        events++;
                        Assert.Equal(2, e.Rival);
                        Assert.Equal(mine.Id, e.Id);
                        var copy = g.ProductById(e.ProductId);
                        Assert.Equal(mine.Id, copy.CloneOf);
                        Assert.Equal(2, copy.Owner);
                        Assert.True(g.OnSale(copy));
                        Assert.DoesNotContain(g.Events, o => o.Kind == EventKind.RivalLaunched && o.ProductId == copy.Id);
                        Assert.Contains(g.S.Ticker, t => t.Text.Contains("a copy of your " + mine.Name));
                    }
                }
                Assert.InRange(events, 0, 1);
                Assert.Equal(events, g.S.Products.Count(p => p.CloneOf != 0));   // everything else stays 0
                copies += events;
            }
            Assert.True(copies >= 8, copies + " of 12 games had a copy");
        }

        // ------------------------------------------------------------ save fields

        [Fact]
        public void CloneSourceAndChimeSurviveASave()
        {
            var g = OpeningTests.PlayGuided(3, 12);
            g.S.Chime = new[] { 0, 3, 5, 7 };
            g.S.Products[0].CloneOf = 99;
            var g2 = Game.FromState(JsonSerializer.Deserialize<GameState>(Dump(g), Json));
            Assert.Equal(new[] { 0, 3, 5, 7 }, g2.S.Chime);
            Assert.Equal(99, g2.S.Products[0].CloneOf);
        }

        [Fact]
        public void AVersionTwoSaveComesUpToDate()
        {
            var g = OpeningTests.PlayGuided(3, 20);
            var o = new Offer { Id = 9000, ClosedWeek = -1, CreatedWeek = 5, Accepted = true, Deadline = 90, DeliverBy = 90, ProductId = Pip(g).Id };
            g.S.Offers.Add(o);
            var node = JsonNode.Parse(Dump(g)).AsObject();
            node["SaveVersion"] = 2;
            node.Remove("Chime");
            foreach (var p in node["Products"].AsArray()) p.AsObject().Remove("CloneOf");
            var g2 = Game.FromState(JsonSerializer.Deserialize<GameState>(node.ToJsonString(), Json));
            Assert.Equal(5, g2.S.SaveVersion);
            Assert.Empty(g2.S.Chime);
            Assert.Equal(-1, g2.S.Offers.Last().ClosedWeek);   // the version 1 repair does not run again on a version 2 save
            g2.Tick();
        }

        // ------------------------------------------------------------ the successor line

        [Fact]
        public void TheSuccessorLineComesOnceAndNeverMakesASecondCopy()
        {
            int first = -1;
            var g = OpeningTests.PlayGuided(42, 40, (gg, w) =>
            {
                var h = gg.SuccessorDue();
                if (h == null) return;
                if (first < 0) first = gg.S.Week - h.Product.LaunchWeek;
                Assert.True(h.WeeksOnSale >= Game.SuccessorAgeWeeks || h.PastPeak && h.WeeksOnSale >= Game.SuccessorSlumpWeeks);
            });
            Assert.InRange(first, Game.SuccessorSlumpWeeks, Game.SuccessorAgeWeeks);
            string before = Dump(g);
            var hint = g.SuccessorDue();
            Assert.Same(Pip(g), hint.Product);
            Assert.Null(hint.OnBench);
            Assert.Equal(before, Dump(g));   // asking changes nothing

            bool existed;
            int n = g.S.Designs.Count;
            var d = g.StartSuccessor(hint.Product.Design.Id, out existed);
            Assert.False(existed);
            Assert.Equal(hint.Product.Design.Id, d.PredecessorId);
            Assert.Equal(n + 1, g.S.Designs.Count);
            Assert.Same(d, g.SuccessorDue().OnBench);
            Assert.Same(d, g.StartSuccessor(hint.Product.Design.Id, out existed));
            Assert.True(existed);
            Assert.Equal(n + 1, g.S.Designs.Count);

            string err;
            Assert.NotNull(g.StartPrototype(d.Id, out err));
            Assert.Null(g.SuccessorDue());      // something is on its way
            Assert.Null(g.SuccessorOnBench(hint.Product.Design.Id));   // a locked design is no longer "on the bench"
        }

        [Fact]
        public void TheSuccessorLineStaysQuietWhenItWouldBeWrong()
        {
            var g = OpeningTests.PlayGuided(42, 24);
            var p = Pip(g);
            p.LaunchWeek = g.S.Week - 10; p.PeakUnits = 100000; p.Stock = 50000; p.BulkReserved = 0; p.StockOutWeeks = 0;
            Assert.True(g.SuccessorDue().PastPeak);
            p.StockOutWeeks = 3;                 // sales fell because the shelf was empty
            Assert.Null(g.SuccessorDue());
            p.StockOutWeeks = 0; p.LaunchWeek = g.S.Week - 7;
            Assert.Null(g.SuccessorDue());       // too young
            p.LaunchWeek = g.S.Week - 16; p.PeakUnits = 1;
            Assert.False(g.SuccessorDue().PastPeak);   // old, but still at its best

            // a successor already on sale, even one that sells less
            var next = new Product { Id = g.S.NextId++, Design = g.PreviewSuccessor(p.Design), Stage = (int)ProductStage.OnSale, LaunchWeek = g.S.Week - 1, Weekly = new List<int> { 5 } };
            g.S.Products.Add(next);
            Assert.Null(g.SuccessorDue());
            next.Stage = (int)ProductStage.Discontinued;
            Assert.NotNull(g.SuccessorDue());
            Assert.Null(Game.NewGame(1).SuccessorDue());
        }

        // ------------------------------------------------------------ the next-phone estimate

        [Fact]
        public void TheEstimateMatchesTheRealCopyNowAndAfterTheMarkdown()
        {
            Action<Design> change = d => d.T = 22;
            for (ulong seed = 1000; seed < 1020; seed++)
            {
                var g = OpeningTests.PlayGuided(seed, 20);
                var p = Pip(g);
                string before = Dump(g);
                var e = g.EstimateSuccessor(p.Design, change, 149);
                Assert.Equal(before, Dump(g));                   // no design, no id, no random draw
                Assert.Equal(p.LaunchWeek + 26, e.LaterWeek);
                Assert.Equal(p.LaunchWeek + 26, g.CooldownEnds(149));
                Assert.True(e.Legal && e.Waits);
                Assert.True(e.EarliestWeek > g.S.Week);

                bool existed;
                var d = g.StartSuccessor(p.Design.Id, out existed);
                change(d);
                Assert.Equal(g.RateNow(d, 149).R, e.Now, 12);
                Assert.Equal(e.Now, g.EstimateLaunch(d, 149).Now, 12);

                // the only thing that differs later is the markdown
                Assert.Equal(0, e.LaterReview.Cooldown, 12);
                Assert.True(e.NowReview.Cooldown < 0);
                Assert.Equal(e.NowReview.Q, e.LaterReview.Q, 12);
                Assert.Equal(e.NowReview.I, e.LaterReview.I, 12);
                Assert.Equal(e.NowReview.V, e.LaterReview.V, 12);

                // buyers of cheap phones have no markdown: nothing to wait for
                var other = g.EstimateSuccessor(p.Design, change, 65);
                Assert.Equal(Band.Value, other.Band);
                Assert.Equal(g.S.Week, other.LaterWeek);
                Assert.Equal(other.Now, other.Later, 12);
                Assert.False(other.Waits);
            }
        }

        [Fact]
        public void TheEstimateHoldsWhenThePhoneWasLaunchedAtAnotherPriceThanPlanned()
        {
            foreach (double launch in new[] { 199.0, 119.0, 89.0 })   // the last one is in another band
            {
                var g = Game.NewGame(7);
                string error;
                var p = g.StartPrototype(g.S.Designs.First(x => x.Owner < 0).Id, out error);
                Assert.True(p != null, error);
                double planned = g.DesignById(p.Design.Id).PlannedPrice;
                Assert.NotEqual(launch, planned);
                Assert.True(g.CommitLaunch(p.Id, launch, 0, 0, out error), error);
                Assert.Equal(planned, g.DesignById(p.Design.Id).PlannedPrice);   // the locked design keeps the old plan

                Action<Design> change = x => x.T = 22;
                var e = g.EstimateSuccessor(p, change);
                bool existed;
                var next = g.StartSuccessor(p, out existed);
                Assert.False(existed);
                Assert.Equal(launch, next.PlannedPrice);
                change(next);
                Assert.Equal(g.RateNow(next, next.PlannedPrice).R, e.Now, 12);
                Assert.Equal(Market.BandOf(launch, g.Year), e.Band);

                // a draft the player already has keeps its own price
                next.PlannedPrice = 159;
                Assert.Same(next, g.StartSuccessor(p, out existed));
                Assert.True(existed);
                Assert.Equal(159, next.PlannedPrice);
            }
        }

        [Fact]
        public void TheEstimateIncludesTheSmallerPartsACopyWouldGet()
        {
            var g = OpeningTests.PlayGuided(5, 20);
            g.S.MiniPicks.Add((int)PartKind.Radio);
            var p = Pip(g);
            var e = g.EstimateSuccessor(p.Design, null, 149);
            bool existed;
            var d = g.StartSuccessor(p.Design.Id, out existed);
            Assert.Equal(g.RateNow(d, 149).R, e.Now, 12);
            Assert.Equal("Pip 2", d.Name);
        }
    }
}
