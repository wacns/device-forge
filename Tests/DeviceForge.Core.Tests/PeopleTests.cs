using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>People: what they earn, energy, practice, jobs, courses, talents, badges, the door, pay and goodbye.</summary>
    public class PeopleTests
    {
        private readonly ITestOutputHelper _out;
        public PeopleTests(ITestOutputHelper o) { _out = o; }

        private static Person P(Game g, int id) { return g.PersonById(id); }
        private static void Rich(Game g) { g.S.Cash = 50_000_000; }
        private static void Week(Game g, int n = 1) { for (int i = 0; i < n; i++) g.Tick(); }

        /// <summary>A lithium breakthrough with these people; the bank and the cash are filled first.</summary>
        private static Project Lithium(Game g, params int[] people)
        {
            string err;
            Rich(g); g.GainRp(1000, RpSource.Card);
            Assert.True(g.StartBreakthrough(LineId.Battery, people.ToList(), out err), err);
            return g.S.Tech.Projects.Last();
        }

        private static Product Build(Game g, params int[] people)
        {
            string err;
            var p = g.StartPrototype(g.S.Designs.First(d => !d.Locked).Id, people.ToList(), out err);
            Assert.True(p != null, err);
            return p;
        }

        // ------------------------------------------------------------ day one

        [Fact]
        public void TheFirstDayIsTheOldGarage()
        {
            var g = Game.NewGame(1);
            Assert.Equal(new[] { "You", "Nell Baptiste", "Otto Lind" }, g.Team().Select(p => p.Name));
            Assert.Same(g.Founder, g.Team()[0]);
            Assert.Equal(6.6, g.RpPerWeek(), 9);
            Assert.Equal(2400, g.WeeklyPayroll(), 9);
            Assert.Equal(40, g.Rp);
            Assert.Equal(80, P(g, 1).Energy);
            Assert.Equal(2, g.S.Engineers); Assert.Equal(4, g.S.Skill); Assert.Equal(2, g.TeamSize); Assert.Equal(4, g.TeamCap);
            Assert.True(g.HasTalent("Teacher")); Assert.True(g.HasTalent("Long Breath")); Assert.False(g.HasTalent("Spark"));
            g.Tick();
            Assert.Equal(46.6, g.Rp, 6);
            Assert.Equal(new[] { 0, 1, 2 }, g.Drops.Select(d => d.Person));
            Assert.All(g.Drops, d => { Assert.Equal(2.2, d.Amount, 6); Assert.Equal(RpSource.Desk, d.Source); });
            Assert.Equal(79, P(g, 1).Energy, 9); Assert.Equal(100, P(g, 2).Energy, 9);
        }

        [Fact]
        public void TheCastIsWhatTheDesignSays()
        {
            Assert.Equal(30, Defs.Cast.Length);
            Assert.Equal(30, Defs.Cast.Select(c => c.Name).Distinct().Count());
            Assert.Equal(30, Defs.Cast.Select(c => c.Face).Distinct().Count());
            Assert.All(Defs.Cast, c => { Assert.True(Defs.TalentIndex(c.Talent) >= 0, c.Talent); Assert.InRange(c.Line.Length, 5, 32); Assert.InRange(c.Circuit * c.Craft * c.Code, 1, 200); });
            Assert.Equal(15, Defs.Talents.Length);
            Assert.All(Defs.Talents, t => { Assert.StartsWith("icons/tal_", t.Icon); Assert.NotEmpty(t.Effect); });
            Assert.True(Defs.Cast.Count(c => c.FromYear == 2000) >= 8);
        }

        // ------------------------------------------------------------ points

        [Fact]
        public void EnergyMoraleLabAndBuildingChangeWhatSomebodyMakes()
        {
            var g = Game.NewGame(1);
            var nell = P(g, 1);
            nell.Energy = 40; Assert.Equal(2.2, g.IdeasPerWeek(nell), 9);
            nell.Energy = 20; Assert.Equal(2.2 * 0.75, g.IdeasPerWeek(nell), 9);
            nell.Energy = 0; Assert.Equal(1.1, g.IdeasPerWeek(nell), 9);
            nell.Energy = 100;
            g.S.LabLevel = 2; Assert.Equal(2.2 * 1.1, g.IdeasPerWeek(nell), 9);
            g.S.Facility = 3; Assert.Equal(2.2 * 1.1 * 1.2, g.IdeasPerWeek(nell), 9);
            g.S.CrunchWeeks = 3; Assert.Equal(2.2 * 1.1 * 1.2 * 0.9, g.IdeasPerWeek(nell), 9);
            nell.Skill[2] = 9; Assert.Equal(0.55 * 9 * 1.1 * 1.2 * 0.9, g.IdeasPerWeek(nell), 9);   // the best skill counts
        }

        [Fact]
        public void TheSparkDoublesEverySixthWeek()
        {
            var g = Game.NewGame(1);
            P(g, 1).Talent = Defs.TalentIndex("Spark");
            var made = new List<double>();
            for (int w = 1; w <= 12; w++)
            {
                g.Tick();
                var d = g.Drops.Single(x => x.Person == 1);
                Assert.Equal(w % 6 == 0 ? RpSource.Spark : RpSource.Desk, d.Source);
                Assert.Equal(w % 6 == 0 ? 4.4 : 2.2, d.Amount, 2);
            }
        }

        [Fact]
        public void ThePointsAreABankAndNeverLost()
        {
            var g = Game.NewGame(1);
            Week(g, 30);
            Assert.True(g.Rp > 40 + 29 * 6);
            Assert.Equal(g.S.People.RpEarned - g.S.People.RpSpent + 40, g.Rp, 6);
            Assert.False(g.SpendRp(-5)); Assert.False(g.SpendRp(double.NaN)); g.GainRp(double.NaN, RpSource.Card); g.GainRp(-3, RpSource.Card);
            Assert.Equal(g.S.People.RpEarned - g.S.People.RpSpent + 40, g.Rp, 6);
            Assert.InRange(g.WeeksUntilRp(g.Rp + g.RpPerWeek() * 3), 2.99, 3.01);
            Assert.Equal(0, g.WeeksUntilRp(5));
        }

        // ------------------------------------------------------------ growing

        [Fact]
        public void PracticeRaisesTheBestSkillAndATeacherHelps()
        {
            var g = Game.NewGame(1);
            var up = new Dictionary<int, int>();
            for (int w = 1; w <= 30; w++)
            {
                g.Tick();
                foreach (var e in g.Events.Where(e => e.Kind == EventKind.PersonLevelUp)) up[e.Id] = w;
            }
            Assert.Equal(24, up[1]);                 // Nell teaches, nobody teaches her
            Assert.Equal(20, up[0]); Assert.Equal(20, up[2]);
            Assert.Equal(5, P(g, 0).Skill[0]); Assert.Equal(5, P(g, 1).Skill[0]); Assert.Equal(5, P(g, 2).Skill[1]);
            Assert.InRange(Game.PracticeLeft(P(g, 1), Skill.Circuit), 93, 95);
        }

        [Fact]
        public void AStarterIsAMasterAroundTwentyFifteen()
        {
            var g = Game.NewGame(1);
            var p = P(g, 1);
            g.PersonById(2).Here = false;
            int week = 0;
            for (; p.Skill[0] < 10 && week < 1400; week++) { Rich(g); g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); }
            _out.WriteLine("Circuit 10 in " + g.Year);
            Assert.InRange(g.Year, 2013, 2016);
            int craft = p.Skill[1];
            for (int w = 0; w < 200; w++) { Rich(g); g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); }
            Assert.Equal(10, p.Skill[0]); Assert.True(p.Skill[1] > craft);   // then the next best one grows
        }

        [Fact]
        public void ACourseTakesFourWeeksAndCostsMoreEachTime()
        {
            var g = Game.NewGame(1);
            string err;
            Assert.Equal(128_000, g.CourseCost(P(g, 1), Skill.Circuit)); Assert.Equal(8_000, g.CourseCost(P(g, 1), Skill.Code));
            double cash = g.S.Cash;
            Assert.True(g.SendToCourse(1, Skill.Craft, out err), err);
            Assert.Equal(cash - 32_000, g.S.Cash, 6);
            for (int w = 0; w < 3; w++) { g.Tick(); Assert.Equal((int)Job.Course, P(g, 1).Job); Assert.DoesNotContain(g.Drops, d => d.Person == 1); Assert.Equal(80, P(g, 1).Energy); }
            Assert.False(g.SetJob(1, Job.Ideas, -1, out err)); Assert.Contains("1 week", err);
            g.Tick();
            Assert.Equal((int)Job.Ideas, P(g, 1).Job); Assert.Equal(3, P(g, 1).Skill[1]);
            Assert.Contains(g.Events, e => e.Kind == EventKind.PersonLevelUp && e.Id == 1);
            Assert.False(g.SendToCourse(1, Skill.Code, out err));            // one a year
            Week(g, 52);
            Assert.True(g.SendToCourse(1, Skill.Code, out err), err);
            g.S.Cash = g.OverdraftFloor;
            Assert.False(g.SendToCourse(2, Skill.Code, out err)); Assert.NotEmpty(err);
            P(g, 2).Skill[1] = 10; Rich(g);
            Assert.False(g.SendToCourse(2, Skill.Craft, out err));
        }

        [Fact]
        public void TalentsComeAtFiveForTheFounderAndAtEightForAll()
        {
            var g = Game.NewGame(5);
            Assert.Empty(g.TalentChoices(0)); Assert.Empty(g.TalentChoices(1)); Assert.Empty(g.TalentChoices(77));
            bool due = false;
            for (int w = 0; w < 24; w++) { g.Tick(); due |= g.Events.Any(e => e.Kind == EventKind.TalentDue && e.Id == 0); }
            Assert.True(due);
            var two = g.TalentChoices(0);
            Assert.Same(g.Founder, Assert.Single(g.TalentsWaiting()));
            Assert.Equal(2, two.Distinct().Count());
            Assert.Equal(two, Game.FromState(CoreFeatureTests.RoundTrip(g.S)).TalentChoices(0));
            Assert.False(g.PickTalent(0, Enumerable.Range(0, 15).First(i => !two.Contains(i))));
            Assert.True(g.PickTalent(0, two[1]));
            Assert.True(g.HasTalent(Defs.Talents[two[1]].Name)); Assert.Empty(g.TalentsWaiting());
            Assert.Empty(g.TalentChoices(0)); Assert.False(g.PickTalent(0, two[0]));
            P(g, 1).Skill[0] = 8;
            var second = g.TalentChoices(1);
            Assert.Equal(2, second.Length); Assert.DoesNotContain(P(g, 1).Talent, second);
            Assert.True(g.PickTalent(1, second[0]));
            Assert.Equal(second[0], P(g, 1).Talent2); Assert.True(g.HasTalent("Teacher"));
            for (ulong s = 0; s < 60; s++)
            {
                var h = Game.NewGame(s); P(h, 0).Skill[0] = 5;
                Assert.DoesNotContain(h.TalentChoices(0), t => Defs.Talents[t].Name == "Ex-Kobbel" || Defs.Talents[t].Name == "Frugal");
            }
        }

        // ------------------------------------------------------------ rest

        [Fact]
        public void TheFirstTiredHeadAsksOnceAndThenRestIsAutomatic()
        {
            var g = Game.NewGame(1);
            int asked = 0;
            Func<bool> ask = () => { if (!g.Events.Any(e => e.Kind == EventKind.PersonTired)) return false; asked++; return true; };
            while (!ask() && g.S.Week < 80) g.Tick();
            Assert.Equal(1, asked); Assert.Equal(1, g.RestQuestion.Id);        // Nell started with 80
            Assert.InRange(g.S.Week, 50, 52);
            g.AnswerFirstRest(true);
            Assert.Null(g.RestQuestion);
            Assert.Equal((int)Job.Rest, P(g, 1).Job); Assert.Equal(3, P(g, 1).Until - g.S.Week);
            double without = g.RpPerWeek();
            Week(g, 3);
            Assert.Equal(100, P(g, 1).Energy); Assert.Equal((int)Job.Ideas, P(g, 1).Job);
            Assert.True(g.RpPerWeek() > without);
            // the others follow by themselves, one at a time, and nobody asks again
            for (int w = 0; w < 104; w++)
            {
                g.Tick(); ask();
                Assert.True(g.Team().Count(p => p.Job == (int)Job.Rest) <= 1);
                Assert.All(g.Team(), p => Assert.True(p.Energy > 20, p.Name + " " + p.Energy));
            }
            Assert.Equal(1, asked);
        }

        [Fact]
        public void PushOnWaitsUntilTen()
        {
            var g = Game.NewGame(1);
            while (g.RestQuestion == null) g.Tick();
            g.AnswerFirstRest(false);
            Assert.Equal((int)Job.Ideas, P(g, 1).Job);
            while (P(g, 1).Job == (int)Job.Ideas) g.Tick();
            Assert.InRange(P(g, 1).Energy, 30, 40);     // rested from 10, one week of sleep already
            Assert.False(P(g, 1).PushOn);
        }

        [Fact]
        public void AQuestionNobodyAnswersIsARest()
        {
            var g = Game.NewGame(1);
            while (g.RestQuestion == null) g.Tick();
            Week(g, Game.RestAnswerWeeks + 1);
            Assert.True(g.S.People.RestAsked); Assert.Equal((int)Job.Rest, P(g, 1).Job);
        }

        [Fact]
        public void TheSwitchKeepsSomebodyAwakeAndTellsWhenTheyAreTired()
        {
            var g = Game.NewGame(1);
            g.AnswerFirstRest(true);
            g.SetAutoRest(1, false); g.SetAutoRest(99, false);
            P(g, 1).Energy = 31;
            g.Tick();
            Assert.Contains(g.Events, e => e.Kind == EventKind.PersonTired && e.Id == 1);
            Week(g, 40);
            Assert.Equal(0, P(g, 1).Energy); Assert.Equal((int)Job.Ideas, P(g, 1).Job);
            Assert.Equal(0.5, g.EnergyFactor(P(g, 1)), 9);
            string err;
            Assert.True(g.SetJob(1, Job.Rest, -1, out err), err);
            Week(g, 4);
            Assert.Equal((int)Job.Ideas, P(g, 1).Job);
            Assert.False(g.SetJob(2, Job.Rest, -1, out err) && P(g, 2).Energy >= 100);
        }

        [Fact]
        public void ThreeYearsWithoutATouchLeaveNobodyStuck()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var g = Game.NewGame(seed);
                double last = 0;
                for (int w = 0; w < 156; w++)
                {
                    Rich(g); g.Tick();
                    Assert.True(g.Rp > last); last = g.Rp;
                    Assert.All(g.Team(), p => Assert.True(p.Job == (int)Job.Ideas || p.Job == (int)Job.Rest));
                }
                double full = g.Team().Sum(p => 0.55 * Game.BestValue(p));
                Assert.True(g.S.People.RpEarned > 156 * 6.6 * 0.95);
                Assert.True(g.RpPerWeek() > full * 0.6);
            }
        }

        // ------------------------------------------------------------ jobs

        [Fact]
        public void ABreakthroughTakesPeopleAndGivesThemBack()
        {
            var g = Game.NewGame(1);
            string err;
            Assert.Equal(new[] { 1, 0, 2 }, g.SuggestTeam(LineId.Battery, 3));     // Nell leads, then you, then Otto
            Assert.Equal(new[] { 2, 0, 1 }, g.SuggestTeam(LineId.Screen, 3));
            Assert.False(g.SetJob(0, Job.Breakthrough, -1, out err)); Assert.Equal("Start a breakthrough first", err);
            var pr = Lithium(g, 1);
            Assert.Equal((int)Job.Breakthrough, P(g, 1).Job); Assert.Equal(pr.Id, P(g, 1).Target);
            Assert.Equal(6, g.WeeksLeft(pr));
            Assert.Equal(4.4, g.RpPerWeek(), 9);
            Assert.DoesNotContain(1, g.SuggestTeam(LineId.Battery, 9));
            // the card says what a tap will do
            var v = g.PreviewJob(0, Job.Breakthrough, pr.Id);
            Assert.Equal(6, v.WeeksBefore); Assert.Equal(3, v.WeeksAfter); Assert.Equal(4.4, v.RpBefore, 9); Assert.Equal(2.2, v.RpAfter, 9);
            Assert.True(g.SetJob(0, Job.Breakthrough, pr.Id, out err), err);
            Assert.Equal(new[] { 1, 0 }, pr.People); Assert.Equal(v.WeeksAfter, g.WeeksLeft(pr)); Assert.Equal(v.RpAfter, g.RpPerWeek(), 9);
            Assert.True(g.SetJob(0, Job.Ideas, -1, out err), err);
            Assert.Equal(new[] { 1 }, pr.People); Assert.Equal((int)Job.Ideas, P(g, 0).Job);
            double e = P(g, 1).Energy;
            Week(g, 5);
            Assert.Equal(e - 10, P(g, 1).Energy, 9);
            Assert.Equal((int)Job.Breakthrough, P(g, 1).Job);
            g.Tick();
            Assert.Equal((int)Job.Ideas, P(g, 1).Job); Assert.Equal(1, P(g, 1).Breakthroughs); Assert.Equal(0, P(g, 0).Breakthroughs);
            Assert.Equal(2, g.BestGen(LineId.Battery));
        }

        [Fact]
        public void AStoppedBreakthroughIsNoMedal()
        {
            var g = Game.NewGame(1);
            var pr = Lithium(g, 1, 0);
            Week(g, 1);
            Assert.True(g.CancelBreakthrough(pr.Id));
            Assert.All(g.Team(), p => { Assert.Equal((int)Job.Ideas, p.Job); Assert.Equal(0, p.Breakthroughs); });
        }

        [Fact]
        public void SomebodyTakesOverWhenTheOnlyLeadLeaves()
        {
            string err;
            foreach (var how in new[] { "rest", "course", "goodbye" })
            {
                var g = Game.NewGame(1);
                var pr = Lithium(g, 1);
                g.Tick();
                Assert.True(how == "rest" ? g.SetJob(1, Job.Rest, -1, out err) : how == "course" ? g.SetJob(1, Job.Course, 0, out err) : g.LetGo(1, out err), err);
                Assert.Equal(new[] { 0 }, pr.People); Assert.Equal(pr.Id, P(g, 0).Target);
                Assert.NotEqual((int)Job.Breakthrough, P(g, 1).Job);
            }
            // nobody is free: the work waits and the lead comes back to it
            var h = Game.NewGame(1);
            var q = Lithium(h, 1);
            Build(h, 0, 2);
            P(h, 1).Energy = 60;
            Assert.True(h.SetJob(1, Job.Rest, -1, out err), err);
            Assert.Empty(q.People);
            Week(h, 2);
            Assert.Equal(new[] { 1 }, q.People); Assert.Equal((int)Job.Breakthrough, P(h, 1).Job);
            // taken off by hand it may wait
            Assert.True(h.SetJob(1, Job.Ideas, -1, out err), err);
            Week(h, 1);
            Assert.Empty(q.People); Assert.Equal((int)Job.Ideas, P(h, 1).Job);
        }

        [Fact]
        public void BuildersStayUntilThePhoneIsReadyAndSignIt()
        {
            var g = Game.NewGame(1);
            string err;
            Rich(g);
            Assert.Equal(new[] { 1, 2, 0 }, g.SuggestBuilders());
            var phone = Build(g, 1, 2);
            Assert.Equal((int)Job.Phone, P(g, 1).Job); Assert.Equal(phone.Id, P(g, 2).Target);
            Assert.Equal(2.2, g.RpPerWeek(), 9);
            int weeks = phone.ReadyWeek - g.S.Week;
            Assert.Equal(weeks, g.HeldWeeks(P(g, 1)));
            foreach (var job in new[] { Job.Ideas, Job.Rest, Job.Course, Job.Breakthrough })
            {
                Assert.False(g.SetJob(1, job, 0, out err)); Assert.Contains(weeks + " week", err);
            }
            Assert.False(g.LetGo(1, out err)); Assert.False(g.SendToCourse(2, Skill.Code, out err));
            Assert.False(g.SetJob(0, Job.Phone, phone.Id, out err));       // builders are picked at the start
            Assert.Equal(weeks, g.PreviewJob(1, Job.Rest, -1).WeeksAfter);
            while (phone.Stage == (int)ProductStage.Prototyping) g.Tick();
            Assert.Equal((int)Job.Ideas, P(g, 1).Job); Assert.Equal((int)Job.Ideas, P(g, 2).Job);
            Assert.Equal(0, P(g, 1).PhonesMade);
            Assert.True(g.OrderBatch(phone.Id, 5000, false, out err), err);
            Assert.True(g.CommitLaunch(phone.Id, 149, 0, 0, out err), err);
            Week(g, 8);
            Assert.Equal(1, P(g, 1).PhonesMade); Assert.Equal(phone.Id, P(g, 2).BestProductId); Assert.Equal(0, P(g, 0).PhonesMade);
            Assert.Equal(new[] { 1, 2 }, g.SuggestBuilders());             // the last team again
            Assert.Equal(1, Game.FromState(CoreFeatureTests.RoundTrip(g.S)).PersonById(1).PhonesMade);
        }

        [Fact]
        public void PeopleOnSomethingThatIsGoneGoBackToIdeas()
        {
            var g = Game.NewGame(1);
            P(g, 1).Job = (int)Job.Phone; P(g, 1).Target = 12345;
            P(g, 2).Job = (int)Job.Breakthrough; P(g, 2).Target = 999;
            g.Tick();
            Assert.All(g.Team(), p => Assert.Equal((int)Job.Ideas, p.Job));
            Assert.Equal(3, g.Drops.Count);
        }

        [Fact]
        public void HelpersAddUp()
        {
            var g = Game.NewGame(1);
            var two = new List<int> { 1, 2 };
            Assert.Equal(6, g.WorkPerWeek(two, LineId.Chip)); Assert.Equal(6, g.WorkPerWeek(two, LineId.Body)); Assert.Equal(2, g.WorkPerWeek(two, LineId.Software));
            Assert.Equal(new double[] { 6, 6, 2 }, g.TeamPoints(two));
            P(g, 1).Energy = 0;
            Assert.Equal(4, g.WorkPerWeek(two, LineId.Chip));
            Assert.Equal(1, g.BuildWeeksSaved(two)); Assert.Equal(0, g.BuildWeeksSaved(new List<int> { 1 })); Assert.Equal(1, g.BuildWeeksSaved(new List<int> { 0, 1, 2 }));
            P(g, 0).Skill[2] = 8;
            Assert.Equal(2, g.BuildWeeksSaved(new List<int> { 0, 1, 2 }));
            P(g, 1).Talent = Defs.TalentIndex("Night Owl");
            Assert.Equal(3, g.BuildWeeksSaved(new List<int> { 0, 1, 2 })); Assert.Equal(1, g.BuildWeeksSaved(new List<int> { 1 }));
            Assert.Equal(0, g.WorkPerWeek(null, LineId.Chip)); Assert.Equal(new double[3], g.TeamPoints(null));
            Assert.Equal(0, g.PreviewJob(55, Job.Ideas, 0).WeeksAfter);
        }

        // ------------------------------------------------------------ badges and pay

        [Fact]
        public void ABadgeMovesWithATapAndCostsHalfMore()
        {
            var g = Game.NewGame(1);
            Assert.Null(g.LeadIn(0));
            g.SetBadge(1, 1);
            Assert.Equal("Nell Baptiste", g.LeadIn(1).Name);
            Assert.Equal(900 * 1.5, g.WeeklyPay(P(g, 1)), 9);
            g.SetBadge(2, 1);
            Assert.Equal(-1, P(g, 1).Badge); Assert.Equal(2, g.Badge(1).Id);
            g.SetBadge(2, 0);
            Assert.Null(g.LeadIn(1)); Assert.Equal(2, g.Badge(0).Id);
            g.SetBadge(2, -1); Assert.Null(g.LeadIn(0));
            g.SetBadge(2, 7); g.SetBadge(44, 0); Assert.Null(g.LeadIn(0));
            P(g, 1).Skill[0] = 6;
            Assert.Equal(900 * 1.44, g.WeeklyPay(P(g, 1)), 6);
            g.S.Week = 520; Assert.Equal(900 * 1.44 * Math.Pow(1.03, 10), g.WeeklyPay(P(g, 1)), 6); Assert.Equal(600, g.WeeklyPay(P(g, 0)));
        }

        // ------------------------------------------------------------ the door

        [Fact]
        public void ThreePeopleKnockEveryThirteenWeeks()
        {
            var g = Game.NewGame(1);
            var weeks = new List<int>();
            var doors = new List<int[]>();
            for (int w = 0; w < 40; w++)
            {
                g.Tick();
                if (!g.Events.Any(e => e.Kind == EventKind.DoorKnock)) continue;
                weeks.Add(g.S.Week - 1); doors.Add(g.AtTheDoor().Select(p => p.Id).ToArray());
                Assert.Equal(3, g.AtTheDoor().Count);
                Assert.Contains(g.AtTheDoor(), p => Game.BestSkill(p) == g.WeakestSkill);
                Assert.All(g.AtTheDoor(), p => Assert.True(Defs.Cast[p.Cast].FromYear <= g.Year && !p.Here));
            }
            Assert.Equal(new[] { 13, 26, 39 }, weeks);
            Assert.True(doors[0].Intersect(doors[1]).Count() <= 2);
            var again = Game.NewGame(1);
            Week(again, 14);
            Assert.Equal(doors[0], again.AtTheDoor().Select(p => p.Id));
        }

        [Fact]
        public void TheDoorNeverChangesTheMarket()
        {
            // one company hires, the other does not: the rivals roll the same dice
            string err;
            var a = Game.NewGame(3); var b = Game.NewGame(3);
            for (int w = 0; w < 60; w++)
            {
                a.Tick(); b.Tick();
                if (a.AtTheDoor().Count > 0) a.Hire(a.AtTheDoor()[0].Id, out err);
            }
            Assert.True(a.TeamSize > b.TeamSize);
            Assert.Equal(b.S.Products.Select(p => p.Name + p.Price), a.S.Products.Select(p => p.Name + p.Price));
        }

        [Fact]
        public void HiringCostsFourWeeksAndNeedsADesk()
        {
            var g = Game.NewGame(1);
            string err;
            Assert.False(g.Hire(5, out err)); Assert.False(g.Hire(1, out err));
            Week(g, 14);
            var p = g.AtTheDoor()[0];
            double fee = g.HireFee(p), cash = g.S.Cash, rate = g.RpPerWeek();
            Assert.Equal(4 * g.WeeklyPay(p), fee, 9);
            Assert.True(g.Hire(p.Id, out err), err);
            Assert.Equal(cash - fee, g.S.Cash, 6);
            Assert.Equal(rate + 0.55 * Game.BestValue(p) * g.S.Morale, g.RpPerWeek(), 6);
            Assert.Equal(3, g.TeamSize); Assert.Equal(3, g.S.Engineers);
            Assert.False(g.Hire(p.Id, out err));
            Assert.Contains(g.S.Ticker, t => t.Text.Contains(Game.LineOf(p)));
            Assert.True(g.Hire(g.AtTheDoor()[0].Id, out err), err);
            Assert.False(g.Hire(g.AtTheDoor()[0].Id, out err)); Assert.Contains("desk", err);
            // a full garage is not called to the door, but can look
            Week(g, 13);
            Assert.DoesNotContain(g.Events, e => e.Kind == EventKind.DoorKnock);
            Assert.Equal(3, g.AtTheDoor().Count);
        }

        [Fact]
        public void PeopleComeBackBetterAndTheListNeverRepeatsAFace()
        {
            var g = Game.NewGame(2);
            string err;
            var ines = new List<int>();
            var seen = new Dictionary<string, int>();
            for (int w = 0; w < 1300; w++)
            {
                Rich(g); g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true);
                if (g.Events.Any(e => e.Kind == EventKind.DoorKnock)) foreach (var p in g.AtTheDoor()) { int n; seen.TryGetValue(p.Name, out n); seen[p.Name] = n + 1; }
                foreach (var p in g.AtTheDoor()) if (p.Name.StartsWith("Ines")) ines.Add(p.Skill[0]);
                Assert.Equal(g.AtTheDoor().Count, g.AtTheDoor().Select(p => p.Id).Distinct().Count());
            }
            _out.WriteLine("Ines: " + string.Join(",", ines.Distinct()));
            _out.WriteLine(string.Join(", ", seen.Select(x => x.Key + " " + x.Value)));
            Assert.Equal(28, seen.Count);                                    // everybody knocks sooner or later
            Assert.True(ines.Count > 0 && ines.Max() == 8 && ines.SequenceEqual(ines.OrderBy(x => x)));
            Assert.Equal(31, g.S.People.All.Count);
            Assert.Equal(31, g.S.People.All.Select(p => p.Face).Distinct().Count());
            Assert.Equal(31, g.S.People.All.Select(p => p.Id).Distinct().Count());
            // goodbye, and back after a year at the earliest
            var nell = P(g, 1);
            int skill = nell.Skill[0];
            Assert.True(g.LetGo(1, out err), err);
            Assert.False(nell.Here); Assert.Null(g.LeadIn(0));
            for (int w = 0; w < 52; w++) { Rich(g); g.Tick(); Assert.DoesNotContain(nell, g.AtTheDoor()); }
            for (int w = 0; w < 400 && !g.AtTheDoor().Contains(nell); w++) { Rich(g); g.Tick(); }
            Assert.Contains(nell, g.AtTheDoor()); Assert.True(nell.Skill[0] >= skill);
            Assert.False(g.LetGo(0, out err));
        }

        [Fact]
        public void TheCastIsBigEnoughForEveryBuilding()
        {
            string err;
            for (ulong seed = 1; seed <= 5; seed++)
            {
                var g = Game.NewGame(seed);
                g.S.Facility = 5;
                for (int w = 0; w < 520; w++)
                {
                    Rich(g); g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true);
                    foreach (var p in g.AtTheDoor()) g.Hire(p.Id, out err);
                }
                Assert.Equal(12, g.TeamSize);
                Assert.True(g.S.Week == 520);
            }
        }

        // ------------------------------------------------------------ the job offer

        private static Dilemma Offer(Game g, int person)
        {
            var d = new Dilemma { Id = g.S.NextId++, Type = (int)DilemmaType.JobOffer, PersonId = person, CreatedWeek = g.S.Week, Deadline = g.S.Week + 2, Scale = 1 };
            g.S.Dilemmas.Add(d);
            return d;
        }

        [Fact]
        public void AJobOfferNamesThePersonAndKeepsItsWord()
        {
            var g = Game.NewGame(1);
            double pay = g.WeeklyPay(P(g, 2));
            Assert.True(g.ChooseDilemma(Offer(g, 2).Id, 0));
            Assert.Equal(pay * 1.2, g.WeeklyPay(P(g, 2)), 6); Assert.True(g.LastCardOutcome.Good);
            double cash = g.S.Cash;
            Assert.True(g.ChooseDilemma(Offer(g, 1).Id, 1));
            Assert.Equal(cash - 128_000, g.S.Cash, 6); Assert.Equal((int)Job.Course, P(g, 1).Job);
            Assert.False(g.DilemmaOptions(Offer(g, 1))[1].Available);            // already at school
            g.S.Dilemmas.Clear();
            double loyal = g.S.Loyalty[1];
            Assert.True(g.ChooseDilemma(Offer(g, 2).Id, 2));
            Assert.False(P(g, 2).Here); Assert.Equal(loyal + 0.02, g.S.Loyalty[1], 9);
            // nobody is lost by not answering
            var h = Game.NewGame(1);
            Offer(h, 1);
            Week(h, 4);
            Assert.Empty(h.S.Dilemmas); Assert.True(P(h, 1).Here); Assert.Equal(1.2, P(h, 1).PayFactor, 9);
        }

        // ------------------------------------------------------------ buildings

        [Fact]
        public void EveryBuildingOpensAtItsRevenueAndIsToldOnce()
        {
            var g = Game.NewGame(1);
            string err;
            var opens = new[] { 1e6, 125e6, 650e6, 2e9 };
            for (int i = 0; i < 4; i++)
            {
                g.S.Cash = 2e9;
                g.S.Life.Revenue = opens[i] - 1;
                Assert.False(g.UpgradeFacility(out err)); Assert.Contains("lifetime revenue", err);
                g.S.Life.Revenue = opens[i];
                int told = 0;
                for (int w = 0; w < 3; w++) { g.S.Cash = 2e9; g.Tick(); told += g.Events.Count(e => e.Kind == EventKind.FacilityUnlocked); }
                Assert.Equal(1, told);
                g.S.Cash = 2e9;
                Assert.True(g.UpgradeFacility(out err), err);
                Assert.Equal(new[] { 6, 8, 10, 12 }[i], g.TeamCap);
            }
            Assert.False(g.UpgradeFacility(out err));
            Assert.Equal(1.7 * 6.6, g.RpPerWeek() / g.S.Morale * 6.6 / (0.55 * g.Team().Sum(p => Game.BestValue(p) * g.EnergyFactor(p))), 6);
        }

        [Fact]
        public void MovingBackDismissesNobody()
        {
            var g = Game.NewGame(1);
            string err;
            g.S.Facility = 2;
            Week(g, 14);
            Rich(g);
            foreach (var p in g.AtTheDoor()) Assert.True(g.Hire(p.Id, out err), err);
            Assert.True(g.SellFacility());
            Assert.Equal(5, g.TeamSize); Assert.Equal(4, g.TeamCap);
            Week(g, 13);
            Assert.False(g.CanHire(out err));
            Assert.Equal(5, g.TeamSize);
        }

        [Fact]
        public void ASaveInTheMiddleGoesOnTheSame()
        {
            var a = Game.NewGame(9);
            string err;
            Rich(a);
            Lithium(a, 1); Build(a, 2);
            Week(a, 3);
            var b = Game.FromState(CoreFeatureTests.RoundTrip(a.S));
            for (int w = 0; w < 120; w++)
            {
                a.Tick(); b.Tick();
                if (w % 20 == 5) { foreach (var g in new[] { a, b }) if (g.AtTheDoor().Count > 0) g.Hire(g.AtTheDoor()[0].Id, out err); }
            }
            Assert.Equal(JsonSerializer.Serialize(a.S, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(b.S, CoreFeatureTests.JsonFields));
        }
    }
}
