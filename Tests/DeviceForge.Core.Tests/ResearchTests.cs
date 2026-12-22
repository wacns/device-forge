using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace DeviceForge.Core.Tests
{
    /// <summary>Points, small upgrades, extras and breakthroughs (docs/DEPTH.md 3.2 and 4).</summary>
    public class ResearchTests
    {
        private static Game Rich(ulong seed = 1, int week = 0)
        {
            var g = Game.NewGame(seed);
            g.S.Week = week; g.S.Cash = 5e9; g.S.People.Rp = 1e6;
            return g;
        }

        private static int Nell(Game g) { return g.S.People.All.First(p => p.Name.StartsWith("Nell")).Id; }

        [Fact]
        public void TheFirstPointsPayForLithiumAndNellFinishesItInSixWeeks()
        {
            var g = Game.NewGame(4);
            double cash = g.S.Cash;
            var u = g.Big(LineId.Battery, g.S.Designs[0]);
            Assert.True(u.CanBuy, u.Why);
            Assert.Equal(40, u.Rp); Assert.Equal(304_000, u.Cash);
            Assert.Equal(6, g.WeeksFor(LineId.Battery, new List<int> { Nell(g) }));
            string err;
            Assert.True(g.StartBreakthrough(LineId.Battery, new List<int> { Nell(g) }, out err), err);
            Assert.Equal(0, g.Rp, 9);
            Assert.Equal(cash - 304_000, g.S.Cash, 6);
            var p = Assert.Single(g.S.Tech.Projects);
            for (int w = 0; w < 6; w++) { Assert.Equal(6 - w, g.WeeksLeft(p)); Assert.Equal(1, g.BestGen(LineId.Battery)); g.Tick(); }
            Assert.Equal(2, g.BestGen(LineId.Battery));
            Assert.Equal(2, g.S.Tiers[(int)TrackId.Cells]);                    // the old name follows
            Assert.Contains(g.Events, e => e.Kind == EventKind.ResearchDone && e.Id == Game.TechKey(LineId.Battery, 2));
            Assert.Empty(g.S.Tech.Projects);
            Assert.Equal((int)Job.Ideas, g.PersonById(Nell(g)).Job);
        }

        [Fact]
        public void EverythingEverMadeCanBeBoughtOnceItsYearHasCome()
        {
            var g = Rich();
            string err;
            int bigs = 0, small = 0, extras = 0;
            g.S.Facility = 5;
            for (int week = 0; week < 27 * 52; week += 13)
            {
                g.S.Week = week;
                foreach (LineId line in Enum.GetValues(typeof(LineId)))
                {
                    foreach (var k in new[] { StepKind.Stronger, StepKind.Stronger, StepKind.Leaner, StepKind.Leaner }) if (g.BuyStep(line, k, out err)) small++;
                    while (g.StartBreakthrough(line, g.SuggestTeam(line, 1), out err))
                    {
                        var p = g.S.Tech.Projects[0];
                        Assert.True(Lines.Gen(line, p.Gen).Week <= week);
                        p.Done = p.Work; p.StartWeek = week - 9;
                        foreach (var who in g.Team()) who.Energy = 100;
                        g.Tick(); g.S.Week = week;
                        Assert.Equal(p.Gen, g.BestGen(line));
                        bigs++;
                        foreach (var k in new[] { StepKind.Stronger, StepKind.Stronger, StepKind.Leaner, StepKind.Leaner }) if (g.BuyStep(line, k, out err)) small++;
                    }
                }
                foreach (var x in Lines.Extras) if (g.BuyExtra(x.Id, out err)) extras++;
                g.S.People.Rp = 1e6; g.S.Cash = 5e9;
            }
            Assert.Equal(81, bigs);
            Assert.Equal(356, small);
            Assert.Equal(15, extras);
            foreach (LineId line in Enum.GetValues(typeof(LineId))) Assert.Null(g.Big(line, null));
            Assert.NotNull(g.NextGoal());                                      // Refine keeps the last years alive
            Assert.Equal(StepKind.Refine, g.NextGoal().Kind);
        }

        [Fact]
        public void NothingCanBeBoughtBeforeItsDateOrWithoutPoints()
        {
            var g = Rich();
            string err;
            var peep = g.Big(LineId.Camera, null);
            Assert.False(peep.CanBuy);
            Assert.Equal(Lines.Gen(LineId.Camera, 1).Week, peep.OpensWeek);
            Assert.Equal("Opens Sep 2002", peep.Why);
            Assert.False(g.StartBreakthrough(LineId.Camera, new List<int> { 0 }, out err));
            Assert.False(g.BuyExtra(1, out err));
            Assert.Null(g.Small(LineId.Camera, StepKind.Stronger, null));
            g.S.People.Rp = 7;
            Assert.False(g.BuyStep(LineId.Battery, StepKind.Stronger, out err));
            Assert.Equal("Needs 1 more points", err);
            Assert.Equal(7, g.Rp);
            Assert.Equal(0, g.CanBuyCount() - g.S.Tech.Extras.Count - Enumerable.Range(0, 9).SelectMany(i => g.Upgrades((LineId)i, null)).Count(u => u.CanBuy));
        }

        [Fact]
        public void SmallUpgradesGetDearerInAnyOrderAndABreakthroughStartsAFreshGeneration()
        {
            var g = Rich();
            string err;
            var paid = new List<double>();
            foreach (var k in new[] { StepKind.Leaner, StepKind.Stronger, StepKind.Leaner, StepKind.Stronger })
            {
                double rp = g.Rp;
                Assert.True(g.BuyStep(LineId.Battery, k, out err), err);
                paid.Add(rp - g.Rp);
            }
            Assert.Equal(new double[] { 8, 10, 12, 14 }, paid);
            Assert.False(g.BuyStep(LineId.Battery, StepKind.Stronger, out err));
            Assert.NotNull(g.Small(LineId.Battery, StepKind.Refine, null));    // refining goes on, also when the next generation is out
            var big = g.Big(LineId.Battery, null);
            Assert.Equal(4, big.Replaces);
            Assert.True(g.StartBreakthrough(LineId.Battery, new List<int> { 0 }, out err), err);
            for (int w = 0; w < 8; w++) g.Tick();
            Assert.Equal(2, g.BestGen(LineId.Battery));
            int key = Game.TechKey(LineId.Battery, 2);
            Assert.Equal(0, g.S.Tech.Strong[key] + g.S.Tech.Lean[key]);
            Assert.Equal(2, g.S.Tech.Strong[Game.TechKey(LineId.Battery, 1)]); // the old one keeps what it had
        }

        [Fact]
        public void RefineOpensWhenAllFourAreBoughtAlsoWhenTheNextGenerationIsOut()
        {
            var g = Rich(1, 5);
            string err;
            g.S.Tech.Gen[(int)LineId.Chip] = 2;
            foreach (var k in new[] { StepKind.Stronger, StepKind.Stronger, StepKind.Leaner }) Assert.True(g.BuyStep(LineId.Chip, k, out err), err);
            Assert.Null(g.Small(LineId.Chip, StepKind.Refine, null));
            Assert.True(g.BuyStep(LineId.Chip, StepKind.Leaner, out err), err);
            double cost = g.Evaluate(WithBest(g)).UnitCost;
            for (int i = 0; i < 4; i++) Assert.True(g.BuyStep(LineId.Chip, StepKind.Refine, out err), err);
            Assert.False(g.BuyStep(LineId.Chip, StepKind.Refine, out err));
            Assert.True(g.Evaluate(WithBest(g)).UnitCost < cost);
        }

        private static Design WithBest(Game g) { var d = g.S.Designs[0]; string err; for (int i = 0; i < 9; i++) if (g.BestGen((LineId)i) > 0) g.SetGen(d, (LineId)i, g.BestGen((LineId)i), out err); return d; }

        [Fact]
        public void AStoppedBreakthroughGivesAllPointsAndHalfTheCashBack()
        {
            var g = Game.NewGame(4);
            string err;
            double cash = g.S.Cash;
            Assert.True(g.StartResearch(TrackId.Cells, out err), err);         // the old verb still works
            Assert.True(g.InProgress(TrackId.Cells));
            Assert.Single(g.S.ResearchLog);
            var p = g.S.Tech.Projects[0];
            Assert.True(g.CancelBreakthrough(p.Id));
            Assert.Equal(40, g.Rp, 9);
            Assert.Equal(cash - 152_000, g.S.Cash, 6);
            Assert.All(g.Team(), x => Assert.Equal((int)Job.Ideas, x.Job));
            Assert.False(g.CancelBreakthrough(p.Id));
        }

        [Fact]
        public void OneProjectALineAndAsManyAsTheBuildingHolds()
        {
            var g = Rich();
            string err;
            var ids = g.Team().Select(p => p.Id).ToList();
            Assert.Equal(1, g.ProjectCap);
            Assert.True(g.StartBreakthrough(LineId.Battery, new List<int> { ids[1] }, out err), err);
            Assert.False(g.StartBreakthrough(LineId.Chip, new List<int> { ids[2] }, out err));
            g.S.Facility = 2;
            Assert.False(g.StartBreakthrough(LineId.Battery, new List<int> { ids[2] }, out err));
            Assert.False(g.StartBreakthrough(LineId.Chip, new List<int> { ids[1] }, out err));   // she is on the battery
            Assert.False(g.StartBreakthrough(LineId.Chip, new List<int>(), out err));
            Assert.False(g.StartBreakthrough(LineId.Chip, new List<int> { ids[2], ids[2] }, out err));
            Assert.True(g.StartBreakthrough(LineId.Chip, new List<int> { ids[2] }, out err), err);
            // more hands, fewer weeks
            int alone = g.WeeksLeft(g.S.Tech.Projects[0]);
            Assert.True(g.SetProjectTeam(g.S.Tech.Projects[0].Id, new List<int> { ids[0], ids[1] }, out err), err);
            Assert.True(g.WeeksLeft(g.S.Tech.Projects[0]) < alone);
        }

        [Fact]
        public void FallingBehindGetsCheaperEveryYear()
        {
            double rp = double.MaxValue, cash = double.MaxValue;
            var g = Lines.Gen(LineId.Chip, 5);
            for (int y = 0; y < 14; y++)
            {
                double r = Lines.BigRp(LineId.Chip, 5, g.Week + y * 52), c = Lines.BigCash(LineId.Chip, 5, g.Week + y * 52);
                Assert.True(r <= rp && c <= cash && r > 0 && c > 0);
                rp = r; cash = c;
            }
            Assert.True(rp <= 0.5 * Lines.BigRp(LineId.Chip, 5, g.Week));
            Assert.True(cash <= 0.1 * Lines.BigCash(LineId.Chip, 5, g.Week));
        }

        [Fact]
        public void TheGoalIsTheCheapestUntilOneIsPinned()
        {
            var g = Game.NewGame(3);
            var cheapest = g.NextGoal();
            Assert.Equal(Enumerable.Range(0, 9).SelectMany(i => g.Upgrades((LineId)i, null)).Where(u => u.OpensWeek < 0).Min(u => u.Rp), cheapest.Rp);
            g.PinGoal("big:Chip");
            Assert.Equal("big:Chip", g.NextGoal().Key);
            g.PinGoal(null);
            Assert.Equal(cheapest.Key, g.NextGoal().Key);
            Assert.True(g.CanBuyCount() > 5);
        }

        [Fact]
        public void EveryUpgradeSaysWhatItDoesOnThePhone()
        {
            var g = Rich(2);
            var d = g.S.Designs[0];
            for (int i = 0; i < 9; i++)
                foreach (var u in g.Upgrades((LineId)i, d))
                {
                    if (u.Line == LineId.Camera) continue;                    // none yet: its month is shown
                    Assert.False(string.IsNullOrEmpty(u.Before), u.Key);
                    Assert.NotEqual(u.Before, u.After);
                    if (!u.Big && u.Kind == StepKind.Stronger && u.Line != LineId.Body && u.Line != LineId.Software) Assert.True(u.DStars > 0, u.Key + " " + u.DStars);
                    if (!u.Big && u.Kind == StepKind.Leaner) Assert.True(u.DCost < 0 || u.DHeat < 0 || u.DHours > 0, u.Key);
                }
            var lithium = g.Big(LineId.Battery, d);
            Assert.EndsWith(" h", lithium.Before);
            Assert.True(lithium.DHours > 4);
            // the promise is kept: buying it gives the phone exactly these numbers
            var s = g.Small(LineId.Battery, StepKind.Stronger, d);
            double hours = g.Evaluate(d).Hours, cost = g.Evaluate(d).UnitCost, stars = g.RateNow(d, d.PlannedPrice).R;
            string err;
            Assert.True(g.BuyStep(LineId.Battery, StepKind.Stronger, out err), err);
            Assert.Equal(hours + s.DHours, g.Evaluate(d).Hours, 9);
            Assert.Equal(cost + s.DCost, g.Evaluate(d).UnitCost, 9);
            Assert.Equal(stars + s.DStars, g.RateNow(d, d.PlannedPrice).R, 9);
        }

        [Fact]
        public void AskingChangesNothing()
        {
            var g = Rich(2, 600);
            for (int i = 0; i < 9; i++) g.S.Tech.Gen[i] = Lines.Frontier((LineId)i, 400);
            string before = System.Text.Json.JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields);
            var d = g.S.Designs[0];
            for (int i = 0; i < 9; i++) g.Upgrades((LineId)i, d);
            g.ExtraOffers(d); g.NextGoal(); g.CanBuyCount(); g.SpecSheet(d, d); g.PreviewBuild(d, new List<int> { 0 }); g.TypicalPhone(Band.Flagship);
            Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields));
        }

        [Fact]
        public void TalentsMakeTheirLinesCheaperAndTheirWorkShorter()
        {
            var g = Rich(2);
            double rp = g.Big(LineId.Battery, null).Rp, chip = g.Big(LineId.Chip, null).Rp;
            var team = new List<int> { Nell(g) };
            int weeks = g.WeeksFor(LineId.Battery, team);
            g.PersonById(Nell(g)).Talent = Defs.TalentIndex("Battery Heart");
            Assert.Equal(Math.Round(rp * 0.85), g.Big(LineId.Battery, null).Rp);
            Assert.Equal(chip, g.Big(LineId.Chip, null).Rp);
            g.PersonById(Nell(g)).Talent = Defs.TalentIndex("Finisher");
            g.SetBadge(0, 0);
            Assert.Equal((int)Math.Ceiling(24 * 0.9 * 0.8 / 4 - 1e-9), g.WeeksFor(LineId.Battery, team));
            Assert.True(g.WeeksFor(LineId.Battery, team) < weeks);
        }

        [Fact]
        public void NewsComesWhenSomethingOpensAndAYearBeforeShopsExpectIt()
        {
            var g = Game.NewGame(9);
            var opened = new List<int>(); var soon = new List<string>();
            for (int w = 0; w < 3 * 52 + 2; w++)
            {
                g.Tick();
                opened.AddRange(g.Events.Where(e => e.Kind == EventKind.TierUnlocked).Select(e => e.Id));
                soon.AddRange(g.Events.Where(e => e.Kind == EventKind.MustHaveSoon).Select(e => Rating.MustHaves[e.Id].Year + " " + Rating.MustHaves[e.Id].Name + " in " + Market.YearOf(g.S.Week - 1)));
            }
            Assert.Contains(Game.TechKey(LineId.Camera, 1), opened);
            Assert.Contains(Game.TechKey(LineId.Software, 2), opened);
            Assert.DoesNotContain(Game.TechKey(LineId.Battery, 3), opened);    // Lithium comes first: no news about the one after it
            Assert.Equal(new[] { "2003 Colour display in 2002", "2004 Camera in 2003" }, soon);
        }

        [Fact]
        public void ABodyBreakthroughLetsThePlayerShrinkAPart()
        {
            var g = Rich();
            string err;
            foreach (int gen in new[] { 2, 3, 4 })
            {
                g.S.Week = Lines.Gen(LineId.Body, gen).Week;
                Assert.False(g.MiniPickDue);
                Assert.True(g.StartBreakthrough(LineId.Body, new List<int> { 0 }, out err), err);
                g.S.Tech.Projects[0].Done = 999; g.S.Tech.Projects[0].StartWeek = g.S.Week - 5;
                g.Tick();
                Assert.Equal(gen != 3, g.MiniPickDue);
                if (gen == 3) continue;
                g.PickMiniaturise(g.MiniPickOptions()[0]);
            }
            Assert.Equal(2, g.S.MiniPicks.Count);
        }
    }
}
