using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The unfinished first phone, the two-way choice, the lesson read from the game, and the gentle first weeks.</summary>
    public class LessonTests
    {
        private readonly ITestOutputHelper _out;
        public LessonTests(ITestOutputHelper o) { _out = o; }

        private static Game New(ulong seed) { return Game.NewGame(new NewGameOptions { Seed = seed }); }
        private static Product Mine(Game g) { return g.S.Products.FirstOrDefault(p => p.Owner < 0); }

        [Fact]
        public void ANewCompanyStartsWithOneMissingPartAndNoForm()
        {
            var g = New(1);
            Assert.Equal("Pip & Co.", g.S.CompanyName);
            var d = g.S.Designs[0];
            Assert.DoesNotContain(d.Parts, p => p.Kind == (int)PartKind.Radio);
            var issue = Assert.Single(g.Evaluate(d).Issues, i => i.Severity == Severity.Hard);
            Assert.Contains("radio", issue.Text, StringComparison.OrdinalIgnoreCase);
            var t = g.Tutorial();
            Assert.True(t.Active);
            Assert.Equal(TutorialStep.FillSocket, t.Step);
            Assert.Equal(d.Id, t.DesignId);
            Assert.Equal((int)PartKind.Radio, t.Part);
            Assert.True(g.PlaceFirstPart(d.Id));
            Assert.False(g.PlaceFirstPart(d.Id));
            Assert.True(g.Evaluate(d).Legal);
            // the finished board is the starter phone, part for part
            var pip = Bench.Pip1();
            Assert.Equal(pip.Parts.Select(p => p.Kind + ":" + p.X + "," + p.Y), d.Parts.Select(p => p.Kind + ":" + p.X + "," + p.Y));
            Assert.Equal(g.RateNow(pip, 149).R, g.RateNow(d, 149).R, 12);
        }

        [Fact]
        public void ANormalGameHasNoLessonAndTheSameWorld()
        {
            var a = Game.NewGame(9);
            var b = New(9);
            Assert.False(a.TutorialOn); Assert.False(a.Tutorial().Active); Assert.False(a.GentleStart);
            Assert.True(a.Evaluate(a.S.Designs[0]).Legal);
            Assert.Equal(a.S.Products.Select(p => p.Name + p.Price), b.S.Products.Select(p => p.Name + p.Price));
        }

        [Fact]
        public void TheRadioFindsAnotherSpotWhenItsSocketIsTaken()
        {
            var g = New(1);
            var d = g.S.Designs[0];
            var soc = d.Parts.First(p => p.Kind == (int)PartKind.Soc);
            soc.X = 0; soc.Y = 0;
            Assert.True(g.PlaceFirstPart(d.Id));
            Assert.True(g.Evaluate(d).Legal, string.Join("; ", g.Evaluate(d).Issues.Select(i => i.Text)));
        }

        [Fact]
        public void BothFirstPhonesAreGoodAndScoreTheSame()
        {
            var g = New(3);
            string before = JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields);
            var c = g.FirstPhoneChoices(g.S.Designs[0].Id);
            Assert.Equal(before, JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields));
            Assert.Equal(2, c.Count);
            foreach (var x in c)
            {
                _out.WriteLine(x.Title + ": " + x.Rating.ToString("0.00") + ", " + x.Hours.ToString("0.0") + " h, $" + x.UnitCost.ToString("0.00") + ", personas " + string.Join("/", x.Review.Persona.Select(v => v.ToString("0.00"))));
                Assert.True(x.Bench.Legal);
                Assert.InRange(x.Rating, 5.85, 6.1);
            }
            Assert.InRange(Math.Abs(c[0].Rating - c[1].Rating), 0, 0.1);
            Assert.True(c[1].Hours > c[0].Hours + 2);
            Assert.True(c[0].Diagonal > c[1].Diagonal);
            Assert.True(g.ChooseFirstPhone(g.S.Designs[0].Id, 1));
            Assert.Equal(c[1].Rating, g.RateNow(g.S.Designs[0], 149).R, 12);
            Assert.Equal(TutorialStep.BuildIt, g.Tutorial().Step);
        }

        /// <summary>The whole lesson by its own words: do what Tutorial() asks, let the weeks run when it says Wait.</summary>
        private static Game PlayLesson(ulong seed, int choice, double priceTimes, double batchTimes, int weeks, List<TutorialStep> seen = null, bool research = true)
        {
            var g = New(seed);
            string err;
            for (int guard = 0; guard < 600 && g.S.Week < weeks; guard++)
            {
                var t = g.Tutorial();
                if (seen != null && (seen.Count == 0 || seen[seen.Count - 1] != t.Step)) seen.Add(t.Step);
                var p = Mine(g);
                if (t.Active && !t.Wait)
                {
                    switch (t.Step)
                    {
                        case TutorialStep.FillSocket: Assert.True(g.PlaceFirstPart(t.DesignId)); continue;
                        case TutorialStep.PickBody: Assert.True(g.ChooseFirstPhone(t.DesignId, choice)); continue;
                        case TutorialStep.BuildIt: Assert.True(g.StartPrototype(t.DesignId, out err) != null, err); continue;
                        case TutorialStep.StartResearch: if (research) Assert.True(g.StartResearch((TrackId)t.Track, out err), err); else g.MarkTutorial(t.Step); continue;
                        case TutorialStep.PowerOn: g.MarkTutorial(t.Step); continue;
                        case TutorialStep.PlanLaunch:
                        {
                            var a = g.FirstLaunchAdvice(p.Id);
                            Assert.True(g.OrderBatch(p.Id, Math.Max(Defs.MinBatch, (int)(a.Batch * batchTimes)), false, out err), err);
                            Assert.True(g.CommitLaunch(p.Id, Math.Round(a.Price * priceTimes / 10) * 10 - 1, a.Venue, a.Marketing, out err), err);
                            continue;
                        }
                        case TutorialStep.ReadReview: g.MarkTutorial(t.Step); continue;
                        case TutorialStep.SpendPoints:
                            Assert.InRange(t.Upgrade, 0, Lines.Count - 1);
                            if (!g.BuyStep((LineId)t.Upgrade, StepKind.Stronger, out err)) g.MarkTutorial(t.Step);
                            continue;
                        case TutorialStep.FirstHire:
                        {
                            Assert.True(g.OpenLessonDoor());
                            Assert.Equal(new[] { "Ines Okoro", "Karim Vale", "Suki Marsh" }, g.AtTheDoor().Select(x => x.Name));
                            Assert.True(g.Hire(g.AtTheDoor()[choice].Id, out err), err);
                            Assert.False(g.OpenLessonDoor());
                            continue;
                        }
                        case TutorialStep.Restock: Assert.True(g.OrderBatch(p.Id, 10000, false, out err), err); g.OpenLessonDeal(p.Id); continue;
                        case TutorialStep.NextPhone:
                        {
                            bool existed;
                            var next = g.StartSuccessor(p, out existed);
                            next.CellsTier = g.S.Tiers[(int)TrackId.Cells];
                            if (g.StartPrototype(next.Id, out err) == null) break;
                            continue;
                        }
                    }
                }
                foreach (var o in g.S.Offers.ToList()) if (!o.Accepted) g.AcceptOffer(o.Id);
                foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, g.DilemmaOptions(d).Count - 1);
                if (p != null && g.OnSale(p) && !t.Active && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                g.Tick();
                if (g.S.Bankrupt) break;
            }
            return g;
        }

        [Fact]
        public void TheLessonRunsFromStartToFinish()
        {
            var all = Game.TutorialOrder.Concat(new[] { TutorialStep.Done }).ToList();
            for (int choice = 0; choice < 2; choice++)
            {
                var seen = new List<TutorialStep>();
                var g = PlayLesson(5, choice, 1, 1, 60, seen);
                _out.WriteLine(string.Join(" > ", seen) + " done in week " + g.S.Week);
                Assert.Equal(all, seen);
                Assert.Equal((int)TutorialModes.Finished, g.S.TutorialMode);
                Assert.False(g.S.Bankrupt);
                Assert.Contains(g.S.Deals, x => x.Outcome == (int)DealOutcome.Delivered);
            }
        }

        [Fact]
        public void NothingBadHappensBeforeTheFirstSalesEvenIfThePlayerDawdles()
        {
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var g = New(seed);
                int rivals = g.S.Products.Count;
                double fair = 0;
                for (int w = 0; w < 30; w++)
                {
                    g.Tick();
                    Assert.Empty(g.S.Dilemmas); Assert.Empty(g.S.Offers);
                    Assert.True(g.GentleStart);
                    Assert.DoesNotContain(g.Events, e => e.Kind == EventKind.RivalLaunched || e.Kind == EventKind.RivalReaction || e.Kind == EventKind.Insolvency || e.Kind == EventKind.OverdraftWarning);
                }
                Assert.Equal(rivals, g.S.Products.Count);
                fair = g.FirstPhoneChoices(g.S.Designs[0].Id)[0].Rating;
                Assert.InRange(fair, 5.85, 6.1);   // the score has not slipped away while the player learned
            }
        }

        [Fact]
        public void TheFirstPhoneIsAlwaysAModestSuccess()
        {
            var firstYear = new List<double>[] { new List<double>(), new List<double>() };
            for (ulong seed = 1; seed <= 20; seed++)
                for (int choice = 0; choice < 2; choice++)
                {
                    var g = PlayLesson(seed, choice, 1, 1, 24);
                    var p = Mine(g);
                    Assert.True(p.Weekly.Count >= 8);
                    if (seed <= 2) _out.WriteLine("$" + p.Price + " R " + p.Review.R.ToString("0.0") + ": " + string.Join(",", p.Weekly) + ", sold out " + p.SoldOutOnce);
                    Assert.True(p.Weekly.Take(8).Sum() >= 8 * 550, "only " + p.Weekly.Take(8).Sum());
                    Assert.True(p.Review.R >= 5.8, "R " + p.Review.R);
                    firstYear[choice].Add(PlayLesson(seed, choice, 1, 1, 53).S.Cash);
                }
            double a = Harness.Runner.Median(firstYear[0]), b = Harness.Runner.Median(firstYear[1]);
            _out.WriteLine("week 53 cash: big screen " + Game.Money(a) + ", long talk " + Game.Money(b));
            Assert.True(a > 1_500_000 && b > 1_500_000);
            Assert.InRange(a / b, 0.85, 1.18);          // neither choice is a trap
        }

        [Fact]
        public void EveryLessonPriceAndCrateSurvivesTheFirstYear()
        {
            foreach (double price in new[] { 0.85, 1, 1.2 })
                foreach (double batch in new[] { 0.5, 1, 1.5 })
                    for (ulong seed = 1; seed <= 4; seed++)
                    {
                        var g = PlayLesson(seed, 0, price, batch, 53);
                        Assert.False(g.S.Bankrupt);
                        Assert.True(g.S.Cash > 500_000, "price x" + price + ", batch x" + batch + ": " + g.S.Cash);
                    }
        }

        [Fact]
        public void TheAdviceIsSound()
        {
            var g = New(2);
            string err;
            g.ChooseFirstPhone(g.S.Designs[0].Id, 0);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            var a = g.FirstLaunchAdvice(p.Id);
            _out.WriteLine("$" + a.Price + ", " + a.Batch + " units, venue " + a.Venue + ", " + a.ExpectedWeekly.ToString("0") + " a week, break even at " + a.BreakEvenUnits);
            Assert.InRange(a.Price, 129, 169);
            Assert.InRange(a.Batch, 8000, 12000);
            Assert.True(a.BreakEvenUnits < a.Batch);
            g.S.Cash = 300_000;
            Assert.True(g.FirstLaunchAdvice(p.Id).Batch < 5000);
        }

        [Fact]
        public void SkippingLeavesNothingBroken()
        {
            var g = New(4);
            g.SkipTutorial();
            Assert.False(g.TutorialOn); Assert.False(g.GentleStart);
            Assert.True(g.Evaluate(g.S.Designs[0]).Legal);
            Assert.False(g.Tutorial().Active);
            g.RestartTutorial();
            Assert.Equal(TutorialStep.PickBody, g.Tutorial().Step);
        }

        [Fact]
        public void TheLessonSurvivesASaveAtEveryStep()
        {
            var g = New(6);
            string err;
            Action same = () =>
            {
                var a = g.Tutorial(); var b = Game.FromState(CoreFeatureTests.RoundTrip(g.S)).Tutorial();
                Assert.Equal(a.Step, b.Step); Assert.Equal(a.Wait, b.Wait); Assert.Equal(a.ProductId, b.ProductId);
            };
            same();
            g.PlaceFirstPart(g.S.Designs[0].Id); same();
            g.ChooseFirstPhone(g.S.Designs[0].Id, 1); same();
            g.StartPrototype(g.S.Designs[0].Id, out err); same();
            for (int w = 0; w < 6; w++) { g.Tick(); same(); }
        }

        [Fact]
        public void TheCompanyCanBeRenamedAnyTime()
        {
            var g = New(1);
            g.RenameCompany("  Solder Sisters ");
            g.SetCompanyColor(3);
            Assert.Equal("Solder Sisters", g.S.CompanyName); Assert.Equal(3, g.S.CompanyColor);
            g.RenameCompany("   "); g.SetCompanyColor(99);
            Assert.Equal("Solder Sisters", g.S.CompanyName); Assert.Equal(3, g.S.CompanyColor);
            g.RenameCompany(new string('x', 60));
            Assert.Equal(Game.CompanyNameMax, g.S.CompanyName.Length);
        }

        [Fact]
        public void AVersionThreeSaveOpensWithoutALesson()
        {
            var g = OpeningTests.PlayGuided(3, 45);
            var node = JsonNode.Parse(JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields)).AsObject();
            node["SaveVersion"] = 3;
            var pip = Mine(g);
            node["DilemmasSeen"] = new JsonArray(-1, pip.Id * 8 + 1, 2000 * 8 + 2);
            foreach (var f in new[] { "RunId", "TutorialMode", "TutorialMarks", "Seen", "Goals", "EraEnd", "CardLog", "PartsFactor", "PartsUntil", "RpBank" }) node.Remove(f);
            foreach (var p in node["Products"].AsArray())
            {
                p.AsObject().Remove("WindowUntil");
                if (p["Review"] != null) foreach (var f in new[] { "Bulk", "Volume", "Omega", "OtherBand", "OtherShare" }) p["Review"].AsObject().Remove(f);
            }
            var g2 = Game.FromState(JsonSerializer.Deserialize<GameState>(node.ToJsonString(), CoreFeatureTests.JsonFields));
            Assert.Equal(5, g2.S.SaveVersion);
            Assert.False(g2.TutorialOn); Assert.False(g2.GentleStart);
            Assert.Empty(g2.S.DilemmasSeen);
            Assert.Equal(2, g2.S.CardLog.Count);
            Assert.Null(g2.LastCard(DilemmaType.ExamPromo));          // the answer was not kept in old saves
            Assert.Equal(1, g2.PartsFactorNow);
            Assert.All(g2.S.Products.Where(p => p.Review != null), p => Assert.Empty(p.Review.Omega));
            Assert.Equal(Mine(g).Review.R, Mine(g2).Review.R);        // old reviews stay as they were
            for (int w = 0; w < 120; w++) { foreach (var d in g2.S.Dilemmas.ToList()) g2.ChooseDilemma(d.Id, 0); g2.Tick(); }
        }
    }
}
