using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Core;
using Xunit;

namespace DeviceForge.Core.Tests
{
    /// <summary>The examples the screens were given (docs/DEPTH.md 8), compiled and run, so that they cannot go stale.</summary>
    public class ApiExamples
    {
        private static Game Later(int year = 2007) { return Game.NewGame(new NewGameOptions { Seed = 4, Tutorial = false, StartYear = year }); }

        [Fact]
        public void TopBar()
        {
            var g = Game.NewGame(new NewGameOptions { Seed = 1, Tutorial = false });
            // every frame or after a tick
            double total = g.Rp, rate = g.RpPerWeek();               // 40, 6.6
            int canBuy = g.CanBuyCount();                            // the amber count
            var goal = g.NextGoal();                                 // pinned, or the cheapest; null when nothing is left
            double ring = goal == null ? 1 : Math.Min(1, total / goal.Rp);
            // after g.Tick(): one drop a head
            g.Tick();
            foreach (var drop in g.Drops)                            // Person -1: from the company (a launch, a card), not from a desk
                Assert.True(drop.Amount > 0 && drop.Person >= 0 && drop.Source == RpSource.Desk);

            Assert.Equal(40, total); Assert.Equal(6.6, rate, 2); Assert.True(canBuy > 0 && ring > 0);
            Assert.Equal(g.Rp - total, g.Drops.Sum(d => d.Amount), 9);
        }

        [Fact]
        public void Desks()
        {
            var g = Later();
            string error;
            foreach (var p in g.Team())                              // the founder first
            {
                string first = Game.FirstName(p), face = p.Face;     // "Nell", "people/engineer_1"
                Skill best = Game.BestSkill(p); int value = Game.BestValue(p);
                double energy = p.Energy / 100, perWeek = g.IdeasPerWeek(p);   // 0 while they do something else
                double weeksToNext = Game.PracticeLeft(p, best);
                Assert.True(first.Length > 0 && face.StartsWith("people/") && value >= 1 && energy <= 1 && perWeek >= 0 && weeksToNext >= 0);
            }
            var who = g.Team()[1]; who.Energy = 55;
            // the four job buttons say what they do before the tap
            JobPreview rest = g.PreviewJob(who.Id, Job.Rest, -1), school = g.PreviewJob(who.Id, Job.Course, (int)Skill.Code);
            Assert.True(rest.RpAfter < rest.RpBefore && rest.Line.Length > 0 && school.WeeksAfter == Defs.CourseWeeks);
            Assert.True(g.SetJob(who.Id, Job.Rest, -1, out error), error);         // false and a reason when it cannot be done
            Assert.True(g.SetJob(who.Id, Job.Ideas, -1, out error), error);
            Assert.True(g.SendToCourse(who.Id, Skill.Code, out error), error);     // back by themselves in 4 weeks
            Assert.Equal(4, g.HeldWeeks(who));                                     // this long nobody can move them
        }

        [Fact]
        public void TheDoor()
        {
            var g = Later();
            string why, error;
            while (g.AtTheDoor().Count == 0) g.Tick();               // or wait for EventKind.DoorKnock
            var three = g.AtTheDoor();
            foreach (var p in three) Assert.True(g.WeeklyPay(p) > 0 && g.HireFee(p) == 4 * g.WeeklyPay(p));
            if (g.CanHire(out why)) Assert.True(g.Hire(three[0].Id, out error), error);
            Assert.Equal("Needs", g.CanUpgradeFacility(out why) ? "Needs" : why.Substring(0, 5));   // "Needs $650.00M lifetime revenue (...)"
        }

        [Fact]
        public void SpecSheetAndDrawer()
        {
            var g = Later();
            string error;
            var phone = g.S.Designs.Last(d => !d.Locked);            // the newest one the player can still change
            List<SpecRow> rows = g.SpecSheet(phone, g.BeforeOf(phone));   // nine rows, in the order of LineId
            foreach (var r in rows) Assert.True(r.Now.Length > 0 || r.Line == LineId.Camera, r.Name);
            Assert.Equal(9, rows.Count);

            // the drawer of a line: up to four cards, each with its price and its effect on this phone
            foreach (var u in g.Upgrades(LineId.Battery, phone))
            {
                string from = u.Before, to = u.After;                // "15.7 h", "16.4 h"
                bool locked = u.OpensWeek > g.S.Week;                // show the month (u.Why) and the picture outline
                Assert.True(to.Length > 0 && u.Rp > 0 && (u.CanBuy || u.Why.Length > 0) && (locked || u.Big || from.Length > 0));
            }
            // two taps
            g.GainRp(1000, RpSource.Card);
            string before = g.SpecSheet(phone, null)[(int)LineId.Battery].Now;
            Assert.True(g.BuyStep(LineId.Battery, StepKind.Stronger, out error), error);
            Assert.NotEqual(before, g.SpecSheet(phone, null)[(int)LineId.Battery].Now);   // unlocked designs change at once, phones on sale never
        }

        [Fact]
        public void ABreakthrough()
        {
            var g = Later();
            string error;
            g.GainRp(2000, RpSource.Card);
            g.S.Cash = 50_000_000;
            var line = Enumerable.Range(0, Lines.Count).Select(i => (LineId)i).First(l => g.Big(l, null) != null && g.Big(l, null).CanBuy);
            List<int> faces = g.SuggestTeam(line, 2);                // best first: prefill "Who leads?"
            int weeks = g.WeeksFor(line, faces);
            Assert.True(g.StartBreakthrough(line, faces, out error), error);
            var project = g.S.Tech.Projects.Single();
            Assert.Equal(weeks, g.WeeksLeft(project));
            Assert.True(g.SetProjectTeam(project.Id, g.SuggestTeam(line, 1), out error), error);   // the team may change at any time
            var done = new List<GameEvent>();
            while (g.S.Tech.Projects.Count > 0) { g.Tick(); done.AddRange(g.Events.Where(e => e.Kind == EventKind.ResearchDone)); }
            var made = Lines.Gen((LineId)(done.Last().Id / 16), done.Last().Id % 16);              // the id of ResearchDone and TierUnlocked
            Assert.Equal(line, made.Line); Assert.Equal(g.BestGen(line), made.Gen);
        }

        [Fact]
        public void BuildIt()
        {
            var g = Later();
            string error;
            var phone = g.S.Designs.Last(d => !d.Locked);
            var hands = g.SuggestBuilders().Take(3).ToList();
            JobPreview plan = g.PreviewBuild(phone, hands);          // WeeksBefore and WeeksAfter, points a week, "Chip +1.4%, Screen ..."
            Assert.True(plan.WeeksAfter <= plan.WeeksBefore && plan.Line.Length > 0);
            var made = g.StartPrototype(phone.Id, hands, out error);
            Assert.True(made != null, error);
            Assert.Equal(hands, made.Design.Signed);                 // who signs the inside of the shell
        }

        [Fact]
        public void TheEndOfAChapter()
        {
            var g = Game.NewGame(3);
            for (int w = 0; w < 156; w++) { g.S.Cash = 1e7; g.Tick(); }
            Assert.True(g.EraEndDue);                                // EventKind.EraEnd came with the last tick, Id = the chapter
            EraSummary page = g.Summary();                           // the chapter that waits
            Assert.Equal(1, page.Chapter); Assert.Equal(2002, page.EndYear);
            g.AnswerEraEnd(true);                                    // [[Next chapter]]; false closes the book
            Assert.Equal(EraEndState.NotYet, g.S.EraEnd);            // KeptPlaying only after 2026
            g.Tick();                                                // the next chapter opens with the next week
            Assert.Contains(g.Events, e => e.Kind == EventKind.ChapterOpens && e.Id == 2);
            Assert.Equal("Colour", Defs.Chapters[g.Chapter - 1].Name);
        }
    }
}
