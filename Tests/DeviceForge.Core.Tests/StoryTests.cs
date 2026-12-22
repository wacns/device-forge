using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DeviceForge.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The event cards of 2000 to 2002, the ending, and the shelf that outlives companies.</summary>
    public class StoryTests
    {
        private readonly ITestOutputHelper _out;
        public StoryTests(ITestOutputHelper o) { _out = o; }

        private static Game Play(BotKind kind, ulong seed, int weeks, Action<Game> each = null)
        {
            var g = Game.NewGame(seed);
            var bot = new Bot(g, BotPolicy.For(kind), seed);
            for (int w = 0; w < weeks && !g.S.Bankrupt; w++) { bot.Week(); g.Tick(); if (each != null) each(g); }
            return g;
        }

        private static Dilemma Hand(Game g, DilemmaType t, int variant = 0)
        {
            var p = g.S.Products.First(x => x.Owner < 0);
            var d = new Dilemma { Id = g.S.NextId++, Type = (int)t, ProductId = t == DilemmaType.JobOffer ? -1 : p.Id, CreatedWeek = g.S.Week, Deadline = g.S.Week + 2, Scale = 1, Variant = variant };
            g.S.Dilemmas.Clear();
            g.S.Dilemmas.Add(d);
            return d;
        }

        // ------------------------------------------------------------ cards

        [Fact]
        public void EveryCardIsAFairChoice()
        {
            Assert.True(Cards.All.Length >= 13);
            Assert.Equal(Enum.GetValues(typeof(DilemmaType)).Length, Cards.All.Select(c => c.Type).Distinct().Count());
            Assert.Equal(8, Cards.All.Count(c => c.Once && c.FirstYear > 2002));
            for (int y = 2000; y <= 2002; y++) Assert.True(Cards.All.Count(c => c.FirstYear == y && c.LastYear == y) >= 4);
            var g = OpeningTests.PlayGuided(42, 40);
            foreach (var def in Cards.All)
                for (int variant = 0; variant < (def.Type == DilemmaType.ExamPromo ? 3 : 1); variant++)
                {
                    var d = Hand(g, def.Type, variant);
                    var opts = g.DilemmaOptions(d);
                    Assert.InRange(opts.Count, 2, 3);
                    Assert.Equal("card_" + def.Type.ToString().ToLowerInvariant(), def.Picture);
                    Assert.True(def.Title.Length > 0 && def.Title.Length <= 24 && def.From.Length > 0, def.Type.ToString());
                    Assert.Equal(0, opts.Last().Cost);                       // there is always a free way out
                    Assert.True(opts.Last().Available);
                    Assert.Equal(opts.Count, opts.Select(o => o.Label).Distinct().Count());
                    foreach (var o in opts)
                    {
                        Assert.StartsWith("opt_", o.Picture);
                        Assert.InRange(o.Short.Split(' ').Length, 1, 3);
                        Assert.InRange(o.Detail.Length, 8, 110);
                        Assert.NotEmpty(o.Effects);
                        Assert.All(o.Effects, e => Assert.True(e.Kind == EffectKind.Nothing || e.Text.Length > 0));
                        Assert.All(o.Effects.Where(e => e.Odds < 1), e => Assert.Equal(o.Odds, e.Odds));
                    }
                    // no option is simply better: the first ones cost something or carry a rival merit
                    Assert.True(opts.Select(o => string.Join(",", o.Effects.Select(e => e.Kind + e.Text))).Distinct().Count() == opts.Count);
                }
        }

        [Fact]
        public void ChoicesDoWhatTheySay()
        {
            foreach (var def in Cards.All)
                for (int option = 0; option < 3; option++)
                {
                    var g = OpeningTests.PlayGuided(42, 40);
                    var p = g.S.Products.First(x => x.Owner < 0);
                    string err; g.OrderBatch(p.Id, 2000, false, out err);
                    var d = Hand(g, def.Type);
                    var opts = g.DilemmaOptions(d);
                    if (option >= opts.Count) continue;
                    var o = opts[option];
                    double cash = g.S.Cash, a = p.A, loyal = g.S.Loyalty[p.Band], morale = g.S.Morale, bank = g.Rp;
                    int log = g.S.CardLog.Count, arrives = p.Batches.Last().ArrivalWeek;
                    Assert.True(g.ChooseDilemma(d.Id, option));
                    var res = g.LastCardOutcome;
                    Assert.Equal(def.Type, res.Type); Assert.Equal(option, res.Option);
                    Assert.False(string.IsNullOrEmpty(res.Text));
                    Assert.Empty(g.S.Dilemmas);
                    Assert.Equal(log + 1, g.S.CardLog.Count);
                    Assert.Same(g.S.CardLog.Last(), g.LastCard(def.Type));
                    Assert.Equal(cash + res.Effects.Where(e => e.Kind == EffectKind.Cash).Sum(e => e.Amount), g.S.Cash, 6);
                    foreach (var e in res.Effects)
                    {
                        if (e.Kind == EffectKind.Awareness) Assert.Equal(Math.Min(1, a + e.Amount), p.A, 9);
                        if (e.Kind == EffectKind.Loyalty) Assert.Equal(Rating.Clamp(loyal + e.Amount, 0, 0.5), g.S.Loyalty[p.Band], 9);
                        if (e.Kind == EffectKind.Morale && e.Amount < 0) Assert.True(g.S.Morale < morale);
                        if (e.Kind == EffectKind.Research) Assert.Equal(bank + e.Amount, g.Rp, 9);
                        if (e.Kind == EffectKind.UnitCost) Assert.Equal(1 + e.Amount, g.PartsFactorNow, 9);
                        if (e.Kind == EffectKind.Time && def.Type == DilemmaType.PartsJam) Assert.Equal(arrives + (int)e.Amount, p.Batches.Last().ArrivalWeek);
                    }
                    Assert.True(res.Neutral == (res.Effects.Count == 0) || o.Odds < 1);
                }
        }

        [Fact]
        public void AnOptionTheCompanyCannotPayIsRefused()
        {
            var g = OpeningTests.PlayGuided(42, 40);
            var d = Hand(g, DilemmaType.BadChargers);
            g.S.Cash = g.OverdraftFloor + 1000;
            var o = g.DilemmaOptions(d);
            Assert.False(o[0].Available); Assert.NotEmpty(o[0].WhyNot);
            double cash = g.S.Cash;
            Assert.False(g.ChooseDilemma(d.Id, 0));
            Assert.Equal(cash, g.S.Cash); Assert.Single(g.S.Dilemmas);
            Assert.False(g.ChooseDilemma(d.Id, 7)); Assert.False(g.ChooseDilemma(-5, 0));
            Assert.True(g.ChooseDilemma(d.Id, 2));
        }

        [Fact]
        public void PastChoicesComeBack()
        {
            foreach (bool colour in new[] { true, false })
            {
                var g = OpeningTests.PlayGuided(42, 40);
                var p = g.S.Products.First(x => x.Owner < 0);
                var d = Hand(g, DilemmaType.ColourTalk);
                g.ChooseDilemma(d.Id, 0);
                if (colour) p.Design.DisplayTier = 3;
                double loyal = g.S.Loyalty[p.Band];
                bool told = false;
                for (int w = 0; w < Game.ColourPromiseWeeks + 1; w++)
                {
                    double before = g.S.Loyalty[p.Band];
                    g.Tick();
                    if (!g.Events.Any(e => e.Kind == EventKind.CardFollowUp && e.Id == (int)DilemmaType.ColourTalk)) continue;
                    told = true;
                    if (colour) Assert.True(g.S.Loyalty[p.Band] > before); else Assert.True(g.S.Loyalty[p.Band] <= before);
                }
                Assert.True(told);
                Assert.DoesNotContain(g.S.CardLog, r => r.FollowWeek > 0 && r.Type == (int)DilemmaType.ColourTalk);
            }
        }

        [Fact]
        public void TheExamCardRemembersLastYear()
        {
            var g = OpeningTests.PlayGuided(42, 40);
            g.S.CardLog.Clear();
            g.S.CardLog.Add(new CardRecord { Type = (int)DilemmaType.ExamPromo, Option = 0, Week = 31, ProductId = g.S.Products.First(p => p.Owner < 0).Id });
            // later cards show their year's own option
            Assert.Equal(new[] { "opt_discount", "opt_skip" }, g.DilemmaOptions(Hand(g, DilemmaType.ExamPromo, 0)).Select(o => o.Picture));
            Assert.Equal(new[] { "opt_discount", "opt_school", "opt_skip" }, g.DilemmaOptions(Hand(g, DilemmaType.ExamPromo, 1)).Select(o => o.Picture));
            Assert.Equal(new[] { "opt_discount", "opt_quiet", "opt_skip" }, g.DilemmaOptions(Hand(g, DilemmaType.ExamPromo, 2)).Select(o => o.Picture));
        }

        [Fact]
        public void EveryYearHasItsOwnCards()
        {
            const int seeds = 60;
            var fresh = new int[3];
            var seen = new Dictionary<int, int>();
            var perGame = new List<int>();
            for (ulong s = 0; s < seeds; s++)
            {
                var g = Play(BotKind.Greedy, 1000 + s, 156);
                var before = new HashSet<int>();
                for (int y = 0; y < 3; y++)
                {
                    var now = g.S.CardLog.Where(r => Market.YearOf(r.Week) == 2000 + y).Select(r => r.Type).ToList();
                    if (now.Any(t => !before.Contains(t))) fresh[y]++;
                    foreach (var t in now) { before.Add(t); int n; seen.TryGetValue(t, out n); seen[t] = n + 1; }
                }
                perGame.Add(g.S.CardLog.Count);
                Assert.All(g.S.CardLog, r => Assert.True(Cards.Fits(Cards.Of((DilemmaType)r.Type), Market.YearOf(r.Week)) || Cards.Fits(Cards.Of((DilemmaType)r.Type), Market.YearOf(r.Week - 3))));
            }
            _out.WriteLine("games with a new card in 2000 / 2001 / 2002: " + string.Join(" / ", fresh) + " of " + seeds + "; cards a game " + perGame.Average().ToString("0.0"));
            foreach (var kv in seen.OrderBy(k => k.Key)) _out.WriteLine("  " + (DilemmaType)kv.Key + " " + (kv.Value / (double)seeds).ToString("0.00") + " a game");
            for (int y = 0; y < 3; y++) Assert.True(fresh[y] >= seeds * 0.95, "year " + (2000 + y) + ": " + fresh[y]);
            foreach (var c in Cards.All.Where(c => c.FirstYear <= 2002 && c.LastYear < 2099)) Assert.True(seen.ContainsKey((int)c.Type), c.Type + " never came");
        }

        [Fact]
        public void TheSameSeedTellsTheSameStory()
        {
            Func<Game, string> story = g => string.Join(";", g.S.CardLog.Select(r => r.Week + ":" + r.Type + ":" + r.Option + ":" + r.Text));
            var a = Play(BotKind.Greedy, 77, 156);
            Assert.Equal(story(a), story(Play(BotKind.Greedy, 77, 156)));
            Assert.NotEqual(story(a), story(Play(BotKind.Greedy, 78, 156)));
            // a save right after an answer continues the same way
            var g = OpeningTests.PlayGuided(42, 40);
            g.ChooseDilemma(Hand(g, DilemmaType.FilmCrew).Id, 0);
            var h = Game.FromState(CoreFeatureTests.RoundTrip(g.S));
            for (int w = 0; w < 40; w++) { g.Tick(); h.Tick(); }
            Assert.Equal(JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(h.S, CoreFeatureTests.JsonFields));
        }

        // ------------------------------------------------------------ the ending

        [Fact]
        public void TheStoryEndsAfter2002AndCanGoOn()
        {
            int ends = 0;
            var g = Play(BotKind.Greedy, 5, 156, x => { if (x.Events.Any(e => e.Kind == EventKind.EraEnd)) { ends++; Assert.Contains(x.Events, e => e.Kind == EventKind.YearEnd); } });
            Assert.Equal(1, ends);
            Assert.True(g.EraEndDue);
            var e = g.Summary();
            Assert.True(e.Finished); Assert.False(e.Bankrupt);
            Assert.Equal(g.S.Products.Count(p => p.Owner < 0 && p.LaunchWeek >= 0), e.Launches);
            Assert.Equal(e.Phones.Max(p => p.Review.R), e.Best.Review.R);
            Assert.Equal(e.Phones.Min(p => p.Review.R), e.Worst.Review.R);
            Assert.True(e.BestReview.Score >= e.WorstReview.Score);
            Assert.Equal(e.Phones.Max(p => p.Units), e.BestSeller.Units);
            Assert.Equal(e.Phones.Sum(p => p.Units), e.Units);
            Assert.Equal(g.S.Years.Sum(y => y.Revenue), e.Revenue, 3);
            Assert.Equal(e.Rivals[0], e.Toughest);
            Assert.InRange(e.Rivals.Sum(r => r.Share), 0.01, 1);
            Assert.Equal(new[] { "loved", "profit", "outsold" }, e.Marks.Select(m => m.Key));
            string page = e.Launches + "|" + e.Units + "|" + e.Revenue + "|" + e.Best.Id;

            g.AnswerEraEnd(false);
            int week = g.S.Week;
            g.Tick();
            Assert.Equal(week, g.S.Week);                   // a closed company stands still
            Assert.Equal((int)ShelfEnding.Closed, g.ShelfEntry().Ending);
            g.AnswerEraEnd(true);
            for (int w = 0; w < 60; w++) { g.Tick(); Assert.DoesNotContain(g.Events, x => x.Kind == EventKind.EraEnd); }
            Assert.False(g.EraEndDue);
            Assert.Equal((int)ShelfEnding.Kept, g.ShelfEntry().Ending);
            var later = g.Summary(Game.FirstEraEnd);                         // the page still tells the same years
            Assert.Equal(page, later.Launches + "|" + later.Units + "|" + later.Revenue + "|" + later.Best.Id);
        }

        [Fact]
        public void TheVerdictOf2002NeverChanges()
        {
            Func<Game, string> page = x => { var e = x.Summary(Game.FirstEraEnd); return e.Points + "|" + e.Grade + "|" + e.Headline + "|" + e.Bankrupt + "|" + e.Cash + "|" + e.NetWorth + "|" + string.Join(",", e.Marks.Select(m => m.Key + m.Done + m.Detail)) + "|" + string.Join(",", e.Rivals.Select(r => r.Name + r.Units)); };
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var g = Game.NewGame(seed);
                var bot = new Bot(g, BotPolicy.For(BotKind.Greedy), seed);
                string then = null;
                for (int w = 0; w < 416 && !g.S.Bankrupt; w++)
                {
                    bot.Week(); g.Tick();
                    if (!g.EraEndDue) continue;
                    if (then == null) then = page(g);
                    g.AnswerEraEnd(true);
                }
                Assert.NotNull(then);
                Assert.True(g.S.Week > 157);
                Assert.Equal(then, page(g));
                g.S.Bankrupt = true;                              // going under years later is another story
                Assert.Equal(then, page(g));
                Assert.Equal(new[] { 1, 2 }, g.S.EraResults.Select(r => r.Chapter));   // 2002 and 2006
                Assert.Equal(g.S.EraResults[1].Grade, g.ShelfEntry().Grade);
                Assert.Equal(then, page(Game.FromState(CoreFeatureTests.RoundTrip(g.S))));
                // a save from before the verdict was kept gets one when it is loaded
                var s = CoreFeatureTests.RoundTrip(g.S); s.EraResults = null;
                var old = Game.FromState(s);
                Assert.False(old.Summary(2006).Bankrupt);
                Assert.Equal(old.Summary(2006).Grade, old.ResultOf(2).Grade);
            }
        }

        [Fact]
        public void OldCompaniesPastTheEndingAreNotInterrupted()
        {
            var g = Play(BotKind.Cautious, 8, 170);
            var s = CoreFeatureTests.RoundTrip(g.S);
            s.SaveVersion = 3; s.EraEnd = EraEndState.NotYet;
            var g2 = Game.FromState(s);
            Assert.Equal(EraEndState.NotYet, g2.S.EraEnd);            // the second chapter runs
            Assert.Equal(1, g2.S.ChaptersEnded); Assert.Equal(2, g2.S.ChapterShown);
            Assert.False(g2.EraEndDue);
            Assert.True(g2.Summary(Game.FirstEraEnd).Finished); Assert.False(g2.Summary().Finished);
        }

        [Fact]
        public void TheSummaryWorksForAnyCompany()
        {
            var empty = Game.NewGame(1);
            var e = empty.Summary();
            Assert.False(e.Finished); Assert.Null(e.Best); Assert.Null(e.Toughest); Assert.Equal(0, e.Units); Assert.Null(empty.ShelfEntry());
            Assert.Equal(3, e.Marks.Count); Assert.DoesNotContain(e.Marks, m => m.Done);
            empty.AnswerEraEnd(false);
            Assert.Equal(EraEndState.NotYet, empty.S.EraEnd);     // no ending to answer yet

            var grades = new Dictionary<string, int>();
            int marked = 0, n = 0;
            foreach (var kind in new[] { BotKind.Greedy, BotKind.Cautious, BotKind.Random })
                for (ulong seed = 1; seed <= 30; seed++)
                {
                    var g = Play(kind, seed, 156);
                    var x = g.Summary();
                    int c; grades.TryGetValue(kind + " " + x.Grade, out c); grades[kind + " " + x.Grade] = c + 1; if (seed <= 4) _out.WriteLine(kind + " " + x.Points + ": best " + (x.Best == null ? 0 : x.Best.Review.R).ToString("0.0") + ", average " + x.AverageRating.ToString("0.0") + ", awards " + x.Awards.Count + ", " + Game.Money(x.NetWorth) + ", marks " + x.Marks.Count(m => m.Done) + ", toughest " + (x.Toughest == null ? "-" : x.Toughest.Name));
                    if (kind != BotKind.Random) { n++; if (x.Marks.Any(m => m.Done)) marked++; }
                    if (g.S.Bankrupt) { Assert.True(x.Bankrupt); Assert.Equal("D", x.Grade); if (x.Launches > 0) Assert.Equal((int)ShelfEnding.Bankrupt, g.ShelfEntry().Ending); }
                }
            foreach (var kv in grades.OrderBy(k => k.Key)) _out.WriteLine(kv.Key + ": " + kv.Value);
            Assert.True(marked >= n * 0.9, marked + " of " + n + " had a mark");
        }

        // ------------------------------------------------------------ the shelf

        [Fact]
        public void TheShelfKeepsOnePhonePerCompany()
        {
            var a = Game.NewGame(new NewGameOptions { Seed = 7, CompanyName = "One", Tutorial = false, RunId = "a" });
            var b = Game.NewGame(new NewGameOptions { Seed = 7, CompanyName = "Two", Tutorial = false, RunId = "b" });
            var shelf = new CompanyShelf();
            Assert.False(shelf.Put(a.ShelfEntry()));
            foreach (var g in new[] { a, b })
            {
                string err;
                var p = g.StartPrototype(g.S.Designs[0].Id, out err);
                g.OrderBatch(p.Id, 5000, false, out err);
                g.CommitLaunch(p.Id, g == a ? 149 : 129, 1, 4000, out err);
                for (int w = 0; w < 12; w++) g.Tick();
                Assert.True(shelf.Put(g.ShelfEntry()));
                Assert.True(shelf.Put(g.ShelfEntry()));      // the same company again takes its own place
            }
            Assert.Equal(2, shelf.Entries.Count);
            Assert.Equal("Two", shelf.Best().Company);
            var back = JsonSerializer.Deserialize<CompanyShelf>(JsonSerializer.Serialize(shelf, CoreFeatureTests.JsonFields), CoreFeatureTests.JsonFields);
            back.Entries.Add(null); back.Entries.Add(new ShelfEntry { Key = "x" });
            back.Repair();
            Assert.Equal(2, back.Entries.Count);
            Assert.Equal(shelf.Best().Design.Parts.Count, back.Best().Design.Parts.Count);
            for (int i = 0; i < 60; i++) back.Put(new ShelfEntry { Key = "k" + i, Design = Bench.Pip1(), Rating = 3 });
            Assert.Equal(CompanyShelf.MaxEntries, back.Entries.Count);
            Assert.Equal("Two", back.Best().Company);          // the best one never leaves
        }
    }
}
