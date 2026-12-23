using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>
    /// Saves as Unity reads and writes them. Its JsonUtility has no null (a missing object comes back full of zeros), and fields an
    /// old file misses may be zero instead of their default. The rules must be right either way.
    /// </summary>
    public class RepairTests
    {
        private readonly ITestOutputHelper _out;
        public RepairTests(ITestOutputHelper o) { _out = o; }

        // ------------------------------------------------------------ reading like Unity

        private static readonly JsonSerializerOptions Zeros = new JsonSerializerOptions
        {
            IncludeFields = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { info => { if (info.Kind == JsonTypeInfoKind.Object) info.CreateObject = () => RuntimeHelpers.GetUninitializedObject(info.Type); } } },
        };

        /// <summary>No null anywhere: empty strings, empty arrays and lists, objects full of zeros.</summary>
        private static void NoNulls(object o)
        {
            foreach (var f in o.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var t = f.FieldType; var v = f.GetValue(o);
                if (t.IsPrimitive || t.IsEnum) continue;
                if (v == null)
                {
                    if (t == typeof(string)) v = "";
                    else if (t.IsArray) v = Array.CreateInstance(t.GetElementType(), 0);
                    else if (typeof(IList).IsAssignableFrom(t)) v = Activator.CreateInstance(t);
                    else v = RuntimeHelpers.GetUninitializedObject(t);
                    f.SetValue(o, v);
                }
                if (v is string) continue;
                if (v is IList l) { foreach (var x in l) if (x != null && !(x is string) && !x.GetType().IsPrimitive) NoNulls(x); }
                else NoNulls(v);
            }
        }

        internal static GameState LikeUnity(string json, bool zeros)
        {
            var s = JsonSerializer.Deserialize<GameState>(json, zeros ? Zeros : CoreFeatureTests.JsonFields);
            NoNulls(s);
            return s;
        }

        internal static Game Reload(Game g, bool zeros) { return Game.FromState(LikeUnity(JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields), zeros)); }

        private static string Text(string name, [CallerFilePath] string here = "")
        {
            using (var f = File.OpenRead(Path.Combine(Path.GetDirectoryName(here), "Data", name + ".json.gz"))) using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var r = new StreamReader(z)) return r.ReadToEnd();
        }

        public static IEnumerable<object[]> Old()
        {
            foreach (var v in new[] { "011", "020" }) foreach (int w in new[] { 0, 5, 30, 100, 157, 300 }) foreach (bool z in new[] { false, true }) yield return new object[] { "save_" + v + "_" + w, z };
            yield return new object[] { "unity_020_148", false }; yield return new object[] { "unity_020_148", true };
        }

        [Theory]
        [MemberData(nameof(Old))]
        public void OldSavesOpenAsUnityReadsThem(string file, bool zeros)
        {
            string json = Text(file);
            var g = Game.FromState(LikeUnity(json, zeros));
            var plain = Game.FromState(LikeUnity(json, false));
            Assert.Equal(JsonSerializer.Serialize(plain.S, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields));
            Assert.All(g.S.Products, p => Assert.True(p.Owner >= 0 || p.LaunchWeek >= 0 == (p.Review != null), p.Name));
            Assert.All(g.S.Dilemmas, d => Assert.Equal(-1, d.PersonId));
            Assert.All(g.S.Years, y => Assert.True(y.Facility >= 1));
            Assert.True(g.S.Life.Offers <= g.S.Life.Revenue + 1e-6);
            Assert.Equal(-1, g.S.People.AskedWeek);
            for (int w = 0; w < 60; w++) { g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, g.DefaultOption(d)); }
            Assert.True(g.Founder.Here);
        }

        [Fact]
        public void AnOldJobOfferNeverNamesTheFounder()
        {
            var s = LikeUnity(Text("save_020_100"), true);
            s.Dilemmas.Clear();
            s.Dilemmas.Add(new Dilemma { Id = 900, Type = (int)DilemmaType.JobOffer, CreatedWeek = 99, Deadline = 102, PersonId = 0 });
            var g = Game.FromState(s);
            Assert.NotEqual(0, g.OfferedTo(g.S.Dilemmas[0])?.Id ?? -1);
            g.S.Dilemmas[0].PersonId = 0;
            Assert.Null(g.OfferedTo(g.S.Dilemmas[0]));
            Assert.True(g.ChooseDilemma(900, 2));
            Assert.True(g.Founder.Here);
        }

        [Theory]
        [InlineData(400)]
        [InlineData(900)]
        [InlineData(1500)]
        public void AVeryOldCompanyMeetsTheLaterRivals(int week)
        {
            // 0.2.0 let a company play on for as long as it liked
            var s = LikeUnity(Text("save_020_300"), true);
            int on = week - s.Week;
            s.Week = week; s.LastDilemmaWeek += on; s.LastOfferWeek += on; s.CandidatesRefresh += on;
            var g = Game.FromState(s);
            g.Tick(); g.Tick();
            Assert.True(g.RivalHere(3)); Assert.Equal(week >= 832, g.RivalHere(4));
            Assert.Equal(week >= 832 ? 5 : 4, g.S.Rivals.Count);
            for (int w = 0; w < 60; w++) { g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); }
            Assert.Contains(g.S.Products, p => p.Owner == 3);
        }

        // ------------------------------------------------------------ a phone that is not launched

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void APhoneBeforeItsLaunchHasNoReviewAfterALoad(bool zeros)
        {
            string e;
            var g = Game.NewGame(3);
            var p = g.StartPrototype(g.S.Designs[0].Id, out e);
            void Same()
            {
                double before = g.RateNow(p.Design, 149).R;
                g = Reload(g, zeros); p = g.ProductById(p.Id);
                Assert.Null(p.Review); Assert.Equal(before, g.RateNow(p.Design, 149).R, 9);
            }
            Same();                                                          // being built
            while (p.Stage == (int)ProductStage.Prototyping) g.Tick();
            Same();                                                          // ready
            Assert.True(g.BuyFocusGroup(p.Id, 1, out e), e);
            Assert.True(g.OrderBatch(p.Id, 5000, false, out e), e); Assert.True(g.CommitLaunch(p.Id, 149, 0, 4000, out e), e);
            Same();                                                          // decided, the boxes are on the way
            while (p.LaunchWeek < 0) g.Tick();
            double r = p.Review.R;
            g = Reload(g, zeros);
            Assert.Equal(r, g.ProductById(p.Id).Review.R);
        }

        // ------------------------------------------------------------ in the red

        [Fact]
        public void TheCountdownReachesZeroInTheWeekOfTheBankruptcy()
        {
            var g = Game.NewGame(3);
            Assert.Equal(-1, g.WeeksToBankruptcy);
            g.S.Cash = -5e7;
            g.Tick();
            Assert.Contains(g.Events, x => x.Kind == EventKind.Insolvency);
            for (int left = Defs.InsolvencyWeeks; left > 0; left--)
            {
                Assert.False(g.S.Bankrupt); Assert.Equal(left, g.WeeksToBankruptcy); Assert.Equal(Defs.InsolvencyWeeks - left, g.S.WeeksBelowFloor);
                g = Reload(g, true);
                Assert.Equal(left, g.WeeksToBankruptcy);
                g.Tick();
            }
            Assert.True(g.S.Bankrupt); Assert.Equal(0, g.WeeksToBankruptcy);
            g = Game.NewGame(3);
            g.S.Cash = -5e7; g.Tick(); g.Tick(); g.S.Cash = 1e6; g.Tick();
            Assert.Equal(-1, g.WeeksToBankruptcy); Assert.Equal(0, g.S.WeeksBelowFloor);
        }

        [Fact]
        public void AnInvestorIsNeitherASaleNorADealAndNeverOwnsItAll()
        {
            var g = Game.NewGame(5);
            for (int n = 0; n < 12; n++)
            {
                g.S.Cash = -5e7; g.Tick();
                var o = g.S.Offers.Find(x => x.Type == (int)OfferType.BridgeInvestor);
                if (o == null) break;
                double cash = g.S.Cash, was = g.S.Week0.Invested;
                g.AcceptOffer(o.Id);
                double got = g.S.Cash - cash;
                Assert.True(got > 0); Assert.Equal(got, g.S.Week0.Invested - was, 6); Assert.Equal(0, g.S.Week0.Offers); Assert.Equal(0, g.S.Week0.Revenue);
                g.Tick();
                Assert.Equal(got, g.S.LastWeek.Invested, 6);
                g.S.Cash = 1e7; g.Tick();
            }
            Assert.Null(g.S.Offers.Find(x => x.Type == (int)OfferType.BridgeInvestor));
            Assert.InRange(g.S.EquitySold, 0.4, 0.6 + 1e-9);
            Assert.True(g.S.Life.Offers <= g.S.Life.Revenue);
        }

        [Fact]
        public void AnOldInvestmentLeavesTheDeals()
        {
            var s = LikeUnity(Text("save_020_100"), false);
            s.Deals.RemoveAll(d => d.Type == (int)OfferType.BridgeInvestor);   // this company had one
            s.Life.Offers += 1e6; s.Year0.Offers += 1e6;
            s.Deals.Add(new DealRecord { Type = (int)OfferType.BridgeInvestor, Outcome = (int)DealOutcome.Agreed, AgreedPrice = 1e6, ClosedWeek = 97 });
            double deals = s.Life.Offers - 1e6;
            var g = Game.FromState(s);
            Assert.Equal(1e6, g.S.Life.Invested); Assert.Equal(1e6, g.S.Year0.Invested); Assert.Equal(deals, g.S.Life.Offers, 6); Assert.Equal(0, g.S.LastWeek.Invested);
        }

        [Fact]
        public void AnOldInvestmentOfThisWeekIsCountedOnce()
        {
            var s = LikeUnity(Text("save_020_100"), false);
            s.Deals.RemoveAll(d => d.Type == (int)OfferType.BridgeInvestor);
            s.Life.Offers = 3e6; s.Life.Revenue = Math.Max(s.Life.Revenue, 3e6); s.Week0.Offers = 1e6; s.Week0.Revenue = 0;
            s.Deals.Add(new DealRecord { Type = (int)OfferType.BridgeInvestor, Outcome = (int)DealOutcome.Agreed, AgreedPrice = 1e6, ClosedWeek = s.Week });
            var g = Game.FromState(s);
            Assert.Equal(3e6, g.S.Life.Offers); Assert.Equal(0, g.S.Life.Invested); Assert.Equal(1e6, g.S.Week0.Invested); Assert.Equal(0, g.S.Week0.Offers);
            g.Tick();
            Assert.Equal(1e6, g.S.Life.Invested); Assert.Equal(1e6, g.S.LastWeek.Invested);
        }

        // ------------------------------------------------------------ an old lesson that could not be finished

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ALessonStuckAtThePriceIn020CanBeFinished(bool zeros)
        {
            string e;
            var s = LikeUnity(Text("save_020_0"), zeros);
            s.TutorialMode = (int)TutorialModes.On; s.TutorialMarks = 1 << (int)TutorialStep.PickBody;
            // as 0.2.0 left it: the first phone built, Lithium begun, no price yet
            s.Bays[0].Track = (int)TrackId.Cells; s.Bays[0].Tier = 2; s.Bays[0].RpDone = 30; s.Bays[0].CashPaid = 304000; s.Cash -= 304000;
            var first = s.Designs.First(d => d.Owner < 0); first.Locked = true;
            s.Products.Add(new Product { Id = s.NextId++, Name = first.Name, Design = first.Clone(), Price = 149, UnitCost = 65, Stage = (int)ProductStage.Ready, ReadyWeek = 6, DefectRate = 0.03, Band = 1 });
            s.Week = 6;
            var g = Game.FromState(LikeUnity(JsonSerializer.Serialize(s, CoreFeatureTests.JsonFields), zeros));
            var seen = new List<TutorialStep>();
            for (int w = 0; w < 80 && g.TutorialOn; w++)
            {
                for (int again = 0; again < 14 && g.TutorialOn; again++)
                {
                    var t = g.Tutorial();
                    if (seen.Count == 0 || seen[seen.Count - 1] != t.Step) { Assert.DoesNotContain(t.Step, seen); seen.Add(t.Step); }
                    if (t.Step == TutorialStep.Done || t.Wait) break;
                    var p = g.ProductById(t.ProductId);
                    switch (t.Step)
                    {
                        case TutorialStep.PowerOn: case TutorialStep.ReadReview: g.MarkTutorial(t.Step); break;
                        case TutorialStep.PlanLaunch: Assert.True(g.OrderBatch(p.Id, 5000, false, out e), e); Assert.True(g.CommitLaunch(p.Id, 149, 0, 4000, out e), e); break;
                        case TutorialStep.SpendPoints:
                            Assert.True(g.Upgrades((LineId)t.Upgrade, null).Count > 0);
                            if (!g.BuyStep((LineId)t.Upgrade, StepKind.Stronger, out e)) g.MarkTutorial(t.Step);
                            break;
                        case TutorialStep.FirstHire: g.OpenLessonDoor(); Assert.NotEmpty(g.AtTheDoor()); Assert.True(g.Hire(g.AtTheDoor()[0].Id, out e), e); g.MarkTutorial(t.Step); break;
                        case TutorialStep.Restock: Assert.True(g.OrderBatch(p.Id, 3000, false, out e), e); break;
                        case TutorialStep.NextPhone: { bool was; var d = g.StartSuccessor(p, out was); g.UpgradeToCurrent(d); if (!g.Evaluate(d).Legal) g.DeleteDesign(d.Id); d = g.DesignById(d.Id) ?? g.StartSuccessor(p, out was); Assert.NotNull(g.StartPrototype(d.Id, out e)); break; }
                        default: throw new Exception("back at " + t.Step);
                    }
                }
                g.Tick();
            }
            _out.WriteLine(string.Join(", ", seen));
            Assert.Equal((int)TutorialModes.Finished, g.S.TutorialMode);
        }

        // ------------------------------------------------------------ names and dates

        [Fact]
        public void ANewPhoneNeverTakesANameThatIsInUse()
        {
            var g = Game.NewGame(3);
            var two = g.NewDesign(); var three = g.NewDesign();
            Assert.Equal(new[] { "Pip 2", "Pip 3" }, new[] { two.Name, three.Name });
            g.DeleteDesign(two.Id);
            Assert.Equal("Pip 4", g.NewDesign().Name);
        }

        [Fact]
        public void DatesBeforeTheStoryCountBackwards()
        {
            Assert.Equal("Wk 52 · Dec 1999", Game.DateString(-1));
            Assert.Equal("Wk 1 · Jan 1999", Game.DateString(-52)); Assert.Equal("Wk 52 · Dec 1998", Game.DateString(-53));
            Assert.Equal("Wk 1 · Jan 2000", Game.DateString(0)); Assert.Equal("Wk 52 · Dec 2000", Game.DateString(51)); Assert.Equal("Wk 1 · Jan 2001", Game.DateString(52));
            for (int w = -200; w < 0; w++) Assert.StartsWith("Wk ", Game.DateString(w));
            foreach (ulong seed in new ulong[] { 1, 2, 3 }) foreach (var p in Game.NewGame(seed).S.Products) Assert.Contains("1999", Game.DateString(p.LaunchWeek));
        }

        // ------------------------------------------------------------ taps that come twice, and boxes that are owed

        [Fact]
        public void ChangingALaunchPlanPaysOnlyTheDifference()
        {
            string e;
            var g = Game.NewGame(3);
            var p = g.StartPrototype(g.S.Designs[0].Id, out e);
            double cash = g.S.Cash;
            Assert.False(g.CommitLaunch(p.Id, double.NaN, 1, 0, out e)); Assert.Equal(cash, g.S.Cash);
            Assert.True(g.CommitLaunch(p.Id, 149, 1, 0, out e)); Assert.True(g.CommitLaunch(p.Id, 149, 1, 0, out e));
            Assert.Equal(cash - Defs.Venues[1].Cost, g.S.Cash, 6);
            Assert.True(g.CommitLaunch(p.Id, 139, 0, 0, out e));
            Assert.Equal(cash - Defs.Venues[0].Cost, g.S.Cash, 6); Assert.Equal(139, p.Price);
        }

        [Fact]
        public void APhoneTakenOffTheMarketStillDeliversWhatWasSigned()
        {
            string e;
            var g = Game.NewGame(new NewGameOptions { Seed = 4, Tutorial = false, StartYear = 2007 });
            var p = g.S.Products.First(x => x.Owner < 0);
            Assert.True(g.OrderBatch(p.Id, 3000, false, out e), e); Assert.True(g.OrderBatch(p.Id, 4000, false, out e), e);
            p.Stock = 1000;
            g.S.Offers.Add(new Offer { Id = 900, Type = (int)OfferType.BulkOrder, ProductId = p.Id, Counterparty = "Metro Mobile", Units = 3500, Opening = 50, LastCounter = 50, Reservation = 55, Deadline = g.S.Week + 3 });
            g.AcceptOffer(900);
            g.OfferById(900).DeliverBy = g.S.Week + 6;
            g.Discontinue(p.Id);
            Assert.Equal((int)ProductStage.Clearance, p.Stage); Assert.Single(p.Batches);
            for (int w = 0; w < 8; w++) g.Tick();
            Assert.Contains(g.S.Deals, d => d.OfferId == 900 && d.Outcome == (int)DealOutcome.Delivered);
            Assert.Empty(p.Batches);
            for (int w = 0; w < 60 && p.Stock > 0; w++) g.Tick();
            Assert.True(p.Stock > 0 || p.Stage == (int)ProductStage.Discontinued);
        }

        // ------------------------------------------------------------ people

        [Fact]
        public void ANightOwlSavesAWeekOnARealPhone()
        {
            string e;
            var g = Game.NewGame(3);
            var hands = new List<int> { 1 };
            int plain = g.PreviewBuild(g.S.Designs[0], hands).WeeksAfter;
            g.PersonById(1).Talent = Defs.TalentIndex("Night Owl");
            Assert.Equal(plain - 1, g.PreviewBuild(g.S.Designs[0], hands).WeeksAfter);
            var p = g.StartPrototype(g.S.Designs[0].Id, hands, out e);
            Assert.Equal(plain - 1, p.ReadyWeek - g.S.Week);
        }

        [Fact]
        public void TheRestQuestionIsAlwaysAnswered()
        {
            var g = Game.NewGame(3);
            g.PersonById(1).Energy = 29; g.SetAutoRest(1, false);
            g.Tick();
            Assert.Equal(1, g.RestQuestion.Id);
            g.AnswerFirstRest(true);
            Assert.Equal((int)Job.Rest, g.PersonById(1).Job);
        }

        [Fact]
        public void ABreakthroughWithNobodyIsNamedAndSaidBeforeTheTap()
        {
            string e;
            var g = Game.NewGame(3);
            Assert.True(g.StartBreakthrough(LineId.Battery, new List<int> { 1 }, out e), e);
            Assert.Null(g.WaitingProject);
            Assert.EndsWith("Lithium waits", g.PreviewJob(1, Job.Ideas, -1).Line);
            Assert.True(g.SetJob(1, Job.Ideas, -1, out e));
            Assert.Equal((int)LineId.Battery, g.WaitingProject.Line);
            Assert.True(g.SetJob(2, Job.Breakthrough, -1, out e), e);
            Assert.Null(g.WaitingProject);
            double earned = g.S.People.RpEarned;
            Assert.True(g.CancelBreakthrough(g.S.Tech.Projects[0].Id));
            Assert.Equal(earned, g.S.People.RpEarned); Assert.Equal(0, g.S.People.RpSpent, 6);
        }

        [Fact]
        public void GoodbyeIsAnEvent()
        {
            string e;
            var g = Game.NewGame(3);
            Assert.True(g.LetGo(1, out e), e);
            Assert.Equal(1, Assert.Single(g.Events, x => x.Kind == EventKind.PersonLeft).Id);
        }

        [Theory]
        [InlineData(2007)]
        [InlineData(2016)]
        public void ALaterStartHasNoPileOfCards(int year)
        {
            var g = Game.NewGame(new NewGameOptions { Seed = 4, Tutorial = false, StartYear = year });
            _out.WriteLine(string.Join(", ", g.Team().Select(p => p.Name + " " + string.Join("/", p.Skill) + " " + p.Talent + " " + p.Talent2)));
            Assert.True(g.TalentsWaiting().Count <= 1, g.TalentsWaiting().Count + " wait");
            int most = 0;
            for (int w = 0; w < 52; w++) { g.Tick(); most = Math.Max(most, g.Events.Count(x => x.Kind == EventKind.TalentDue)); foreach (var p in g.TalentsWaiting()) g.PickTalent(p.Id, g.TalentChoices(p.Id)[0]); }
            Assert.True(most <= 1, most + " in one week");
        }

        // ------------------------------------------------------------ what the screens lean on

        [Fact]
        public void EveryPictureOfALineAnExtraAndAPersonIsDrawn()
        {
            string root = Path.Combine(Here(), "..", "..", "Client.Unity", "Assets", "DeviceForge"), art = Directory.GetDirectories(root, "DFArt", SearchOption.AllDirectories).Single();
            var keys = Lines.All.Select(l => l.Icon).Concat(Lines.Extras.Select(x => x.Picture)).Concat(Defs.Cast.Select(c => c.Face)).Concat(Defs.Talents.Select(t => t.Icon));
            for (int i = 0; i < Lines.Count; i++) for (int g = 1; g <= Lines.All[i].Gens; g++) keys = keys.Append(Lines.Gen((LineId)i, g).Picture);
            var missing = keys.Distinct().Where(k => !File.Exists(Path.Combine(art, k + ".png"))).ToList();
            Assert.True(missing.Count == 0, string.Join(", ", missing));
        }

        private static string Here([CallerFilePath] string here = "") { return Path.GetDirectoryName(here); }

        [Fact]
        public void EveryCardCanBePutOnTheTableAndEveryChoiceTaken()
        {
            string e;
            foreach (DilemmaType t in Enum.GetValues(typeof(DilemmaType)))
                for (int choice = 0; choice < 4; choice++)
                {
                    var g = Game.NewGame(new NewGameOptions { Seed = 4, Tutorial = false, StartYear = 2016 });
                    g.Tick();
                    Assert.Empty(g.S.Dilemmas);                       // no card in the first weeks
                    var phone = g.S.Products.Last(p => p.Owner < 0);
                    g.OrderBatch(phone.Id, 5000, false, out e);
                    Assert.NotNull(g.StartPrototype(g.S.Designs.Last(d => !d.Locked).Id, out e));
                    ulong dice = g.S.RngState;
                    Assert.True(g.OpenCard(t), t.ToString()); Assert.False(g.OpenCard(t)); Assert.Equal(dice, g.S.RngState);
                    var d0 = g.S.Dilemmas.Single();
                    Assert.False(string.IsNullOrWhiteSpace(d0.Text));
                    var options = g.DilemmaOptions(d0);
                    if (choice >= options.Count) continue;
                    Assert.Equal(options[choice].Available, g.ChooseDilemma(d0.Id, choice));
                    g.Tick();
                }
            Assert.False(Game.NewGame(3).OpenCard(DilemmaType.RadioJingle));
        }

        [Fact]
        public void NobodySellsAPhoneWithPartsFromAnotherAge()
        {
            foreach (int year in new[] { 2007, 2016 })
            {
                var g = Game.NewGame(new NewGameOptions { Seed = 9, Tutorial = false, StartYear = year });
                for (int w = 0; w < 200; w++) { g.S.Cash = 1e8; g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); }
                foreach (var p in g.S.Products.Where(x => x.Owner >= 0 && x.CreatedWeek > g.S.Week - 190))
                {
                    var r = Defs.Rivals[p.Owner];
                    for (int i = 0; i < Lines.Count; i++)
                    {
                        if (Game.UsedGen(p.Design, (LineId)i) == 0) continue;
                        int can = Lines.Frontier((LineId)i, p.CreatedWeek - (int)(Math.Max(r.LagYears, r.ScreenLagYears) * 2 * 52));   // more than their slowest years
                        Assert.True(p.Design.Gen((LineId)i) >= can - 2, p.Name + " " + (LineId)i);
                    }
                }
            }
        }

        [Fact]
        public void TheCompanyGoesOnLongAfterTheLastChapter()
        {
            var g = Game.NewGame(new NewGameOptions { Seed = 4, Tutorial = false, StartYear = 2016 });
            for (int w = 0; w < 30 * 52; w++) { g.S.Cash = 1e9; g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); }
            Assert.Equal(2046, g.Year); Assert.Equal(EraEndState.KeptPlaying, g.S.EraEnd);
            Assert.NotEmpty(g.SpecSheet(g.S.Designs[0], null)); Assert.NotNull(g.NextGoal()); Assert.NotNull(g.TypicalPhone(Band.Value));
        }
    }
}
