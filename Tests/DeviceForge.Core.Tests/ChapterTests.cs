using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DeviceForge.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The five chapters to 2026, their endings, the later cards, and the companies that open in 2007 and 2016.</summary>
    public class ChapterTests
    {
        private readonly ITestOutputHelper _out;
        public ChapterTests(ITestOutputHelper o) { _out = o; }

        private static Game Start(int year, ulong seed = 1) { return Game.NewGame(new NewGameOptions { Seed = seed, StartYear = year }); }

        [Fact]
        public void EveryChapterHasItsPageOnceAndTheLastOneIsFreePlay()
        {
            var g = Game.NewGame(3);
            var ends = new List<string>(); var opens = new List<string>();
            for (int w = 0; w < 28 * 52; w++)
            {
                g.S.Cash = 1e8;
                g.Tick();
                foreach (var e in g.Events)
                {
                    if (e.Kind == EventKind.EraEnd) { ends.Add(e.Id + ":" + (g.S.Week - 1) / 52); Assert.Contains(g.Events, x => x.Kind == EventKind.YearEnd); Assert.True(g.EraEndDue); }
                    if (e.Kind == EventKind.ChapterOpens) opens.Add(e.Id + ":" + (g.S.Week - 1) / 52);
                }
                if (g.EraEndDue)
                {
                    int c = g.S.ChaptersEnded;
                    var page = g.Summary();
                    Assert.Equal(c, page.Chapter); Assert.Equal(Defs.Chapters[c - 1].FirstYear, page.FromYear); Assert.Equal(Game.ChapterEnds[c - 1], page.EndYear); Assert.True(page.Finished);
                    Assert.Equal(page.Grade, g.ResultOf(c).Grade);
                    if (c == 2) { g.AnswerEraEnd(false); int at = g.S.Week; g.Tick(); Assert.Equal(at, g.S.Week); }   // closed, and opened again
                    g.AnswerEraEnd(true);
                }
            }
            Assert.Equal(new[] { "1:2", "2:6", "3:12", "4:18", "5:26" }, ends);
            Assert.Equal(new[] { "2:3", "3:7", "4:13", "5:19" }, opens);
            Assert.Equal(EraEndState.KeptPlaying, g.S.EraEnd); Assert.True(g.LastChapter); Assert.Equal(5, g.S.EraResults.Count);
            Assert.Equal(28, g.S.Years.Count);
            Assert.All(g.S.Years, y => { Assert.Equal(0, y.Team[0]); Assert.True(y.Team.Count >= 3); Assert.Equal(1, y.Facility); });
            Assert.Contains(g.S.Years[0].Notes, n => n.Contains("Quill"));
        }

        [Fact]
        public void AnUnansweredPageDoesNotStopTheNextOne()
        {
            var g = Game.NewGame(3);
            int ends = 0;
            for (int w = 0; w < 13 * 52; w++) { g.S.Cash = 1e8; g.Tick(); ends += g.Events.Count(e => e.Kind == EventKind.EraEnd); }
            Assert.Equal(3, ends); Assert.Equal(new[] { 1, 2, 3 }, g.S.EraResults.Select(r => r.Chapter));
        }

        [Fact]
        public void TheRulesAreShortAndThePagesFit()
        {
            Assert.Equal(5, Defs.Chapters.Length);
            for (int i = 0; i < 5; i++)
            {
                var c = Defs.Chapters[i];
                Assert.InRange(c.Rule.Split(' ').Length, 3, 12);
                Assert.Equal(Game.ChapterEnds[i], c.LastYear);
                Assert.Equal(i == 0 ? 2000 : Game.ChapterEnds[i - 1] + 1, c.FirstYear);
                Assert.Equal(i + 1, Game.ChapterOf(c.FirstYear)); Assert.Equal(i + 1, Game.ChapterOf(c.LastYear));
            }
        }

        [Theory]
        [InlineData(2007)]
        [InlineData(2016)]
        public void ALaterStartIsAWholeCompany(int year)
        {
            var def = Game.StartOf(year);
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var g = Start(year, seed);
                Assert.Equal(year, g.Year); Assert.Equal(1, g.WeekOfYear); Assert.Equal(year, g.S.StartYear);
                Assert.False(g.TutorialOn);
                Assert.Equal(def.Facility, g.S.Facility); Assert.Equal(def.Cast.Length, g.TeamSize); Assert.True(g.TeamSize <= g.TeamCap);
                Assert.Equal(def.BestSkill, g.Team().Max(p => Game.BestValue(p)));
                Assert.All(def.Cast, i => Assert.True(Defs.Cast[i].FromYear <= year));
                Assert.Equal(def.Cash, g.S.Cash); Assert.Equal(def.Rp, g.Rp);
                Assert.Empty(g.Events); Assert.Empty(g.S.Ticker);
                for (int i = 0; i < Lines.Count; i++) Assert.Equal(Lines.Frontier((LineId)i, (year - 1 - 2000) * 52), g.BestGen((LineId)i));
                var phone = Assert.Single(g.S.Products, p => p.Owner < 0);
                Assert.True(g.OnSale(phone)); Assert.NotNull(phone.Review); Assert.True(phone.Stock > 0);
                var next = Assert.Single(g.S.Designs, d => !d.Locked);
                Assert.True(g.Evaluate(next).Legal, string.Join("; ", g.Evaluate(next).Issues.Select(i => i.Text)));
                Assert.Equal(year == 2007 ? 2 : 3, g.S.ChaptersEnded); Assert.Empty(g.S.EraResults);
                if (seed == 1) _out.WriteLine(year + ": " + phone.Name + " $" + phone.Price + " cost $" + phone.UnitCost.ToString("0") + " rated " + phone.Review.R.ToString("0.0") + ", input " + phone.Design.Input + ", pay " + Game.Money(g.WeeklyPayroll()) + ", points " + g.RpPerWeek().ToString("0.0") + " a week");
                g.Tick();
                Assert.Contains(g.Events, e => e.Kind == EventKind.ChapterOpens && e.Id == g.Chapter);
                int rivals = g.S.Rivals.Count;
                Assert.Equal(year == 2007 ? 4 : 5, rivals);
                for (int w = 1; w < 104; w++) g.Tick();
                Assert.False(g.S.Bankrupt);
                Assert.True(phone.Units > 0);
                Assert.Equal(year, g.ShelfEntry().FromYear);
                Assert.Equal(year, g.Summary().FromYear);
                var back = Game.FromState(CoreFeatureTests.RoundTrip(g.S));
                Assert.Equal(JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(back.S, CoreFeatureTests.JsonFields));
            }
        }

        [Fact]
        public void AnyOtherYearIsTheGarage()
        {
            var g = Game.NewGame(new NewGameOptions { Seed = 1, StartYear = 2010 });
            Assert.Equal(2000, g.Year); Assert.True(g.TutorialOn); Assert.Equal(2000, g.S.StartYear);
        }

        [Fact]
        public void TheLaterCardsComeInTheirYearsAndOnlyOnce()
        {
            var seen = new Dictionary<int, int>();
            int games = 0;
            foreach (int year in new[] { 2000, 2007, 2016 })
                for (ulong seed = 1; seed <= 12; seed++)
                {
                    var g = Start(year, seed);
                    if (g.TutorialOn) g.SkipTutorial();
                    string err;
                    games++;
                    if (year == 2000) g.StartPrototype(g.S.Designs[0].Id, out err);
                    var p = g.S.Products.First(x => x.Owner < 0);
                    for (int w = 0; w < 10 * 52; w++)
                    {
                        g.S.Cash = 1e8;
                        if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) g.CommitLaunch(p.Id, 149, 0, 0, out err);
                        p.Stage = p.LaunchWeek >= 0 ? (int)ProductStage.OnSale : p.Stage;
                        if (p.Stock < 5000 && p.Batches.Count == 0) g.OrderBatch(p.Id, 10000, false, out err);
                        foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, 0);
                        g.Tick();
                        if (g.EraEndDue) g.AnswerEraEnd(true);
                    }
                    foreach (var r in g.S.CardLog.Where(r => Cards.Of((DilemmaType)r.Type).Once))
                    {
                        var c = Cards.Of((DilemmaType)r.Type);
                        Assert.InRange(Market.YearOf(r.Week), c.FirstYear, c.LastYear + 1);
                        int n; seen.TryGetValue(r.Type, out n); seen[r.Type] = n + 1;
                    }
                    Assert.All(g.S.CardLog.Where(r => Cards.Of((DilemmaType)r.Type).Once).GroupBy(r => r.Type), x => Assert.Single(x));
                    Assert.True(g.S.CardLog.Count(r => r.Type == (int)DilemmaType.JobOffer) <= 10);
                    Assert.All(g.S.CardLog.Where(r => r.Type == (int)DilemmaType.JobOffer).GroupBy(r => Market.YearOf(r.Week)), x => Assert.Single(x));
                }
            foreach (var kv in seen.OrderBy(k => k.Key)) _out.WriteLine((DilemmaType)kv.Key + " " + kv.Value + " in " + games + " games");
            foreach (var t in new[] { DilemmaType.QuietTrain, DilemmaType.OldSlow, DilemmaType.HomeYear, DilemmaType.RepairDay }) Assert.True(seen.ContainsKey((int)t), t + " never came");
        }
    }
}
