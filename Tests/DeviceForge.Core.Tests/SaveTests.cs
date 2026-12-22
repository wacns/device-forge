using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>
    /// Real saves of 0.1.1 and 0.2.0 (Data/save_*.json.gz, played by those versions) opened by this one: nobody is lost, the
    /// company is not poorer, and it plays on (docs/DEPTH.md 8.6).
    /// </summary>
    public class SaveTests
    {
        private readonly ITestOutputHelper _out;
        public SaveTests(ITestOutputHelper o) { _out = o; }

        public static IEnumerable<object[]> Old()
        {
            foreach (var v in new[] { "011", "020" }) foreach (int w in new[] { 0, 5, 30, 100, 157, 300 }) yield return new object[] { v, w };
        }

        private static GameState Read(string version, int week, [CallerFilePath] string here = "")
        {
            string path = Path.Combine(Path.GetDirectoryName(here), "Data", "save_" + version + "_" + week + ".json.gz");
            using (var f = File.OpenRead(path)) using (var z = new GZipStream(f, CompressionMode.Decompress)) using (var r = new StreamReader(z))
                return JsonSerializer.Deserialize<GameState>(r.ReadToEnd(), CoreFeatureTests.JsonFields);
        }

        private static double OldRate(GameState s, bool chief) { return Defs.RpPerWeek(s.Engineers + 1, s.Skill, s.Morale - (s.CrunchWeeks > 0 ? 0.1 : 0), s.LabLevel, chief); }

        [Theory]
        [MemberData(nameof(Old))]
        public void ARealOldSaveOpensAndPlaysOn(string version, int week)
        {
            var s = Read(version, week);
            Assert.True(s.SaveVersion < 5); Assert.Equal(week, s.Week); Assert.Empty(s.People.All);
            int people = s.Engineers + s.Leads.Count, waiting = s.Candidates.Count, phones = s.Products.Count(p => p.Owner < 0);
            double cash = s.Cash, rate = OldRate(s, s.Leads.Any(l => l.Seat == 0)), kept = s.RpBank + s.RpPool + s.ShelvedRp.Sum(x => x.Rp);
            var g = Game.FromState(s);
            _out.WriteLine("points a week " + rate.ToString("0.00") + " -> " + g.RpPerWeek().ToString("0.00") + ", bank " + g.Rp.ToString("0") + ", " + g.TeamSize + " beside, " + g.S.Tech.Projects.Count + " breakthroughs");
            Assert.Equal(5, g.S.SaveVersion);
            Assert.Equal(people, g.TeamSize); Assert.Equal(people, g.S.Engineers);
            Assert.Equal(waiting, g.AtTheDoor().Count);
            Assert.True(g.Rp >= kept - 1e-6); Assert.True(g.S.Cash >= cash - 1e-6);
            if (week == 0) Assert.Equal(Defs.StartRp, g.Rp);
            // with everybody on Ideas the team is never weaker than before
            Assert.True(g.Team().Sum(p => g.IdeasIf(p)) >= rate - 1e-6);
            Assert.Equal(phones, g.S.Products.Count(p => p.Owner < 0));
            Assert.All(g.S.Tech.Projects, p => Assert.Single(p.People));
            Assert.Equal(g.S.Tech.Projects.Count, g.Team().Count(p => p.Job == (int)Job.Breakthrough));
            Assert.Equal(week / 52 > 2 ? 1 + (week / 52 > 6 ? 1 : 0) : 0, g.S.ChaptersEnded);
            string err;
            for (int w = 0; w < 52; w++)
            {
                g.Tick();
                if (g.EraEndDue) g.AnswerEraEnd(true);
                foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, g.DefaultOption(d));
                if (w == 20 && g.AtTheDoor().Count > 0) g.Hire(g.AtTheDoor()[0].Id, out err);
            }
            Assert.Equal(week + 52, g.S.Week);
            var again = Game.FromState(CoreFeatureTests.RoundTrip(g.S));
            Assert.Equal(g.Rp, again.Rp); Assert.Equal(g.S.People.All.Count, again.S.People.All.Count);
            Assert.Equal(JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields), JsonSerializer.Serialize(again.S, CoreFeatureTests.JsonFields));
            again.Tick();
        }

        private static GameState WithPeople(int engineers, double skill)
        {
            var s = Read("020", 100);
            s.Engineers = engineers; s.Skill = skill;
            s.Leads.Clear();
            s.Leads.Add(new Lead { Name = "Lena Ivers", Seat = 0, Skill = 7, Trait = "Frugal", Portrait = 3, HiredWeek = 40 });
            s.Leads.Add(new Lead { Name = "Freya Quinn", Seat = 1, Skill = 3, Trait = "Packer", Portrait = 1, HiredWeek = 60 });
            s.Candidates.Clear();
            s.Candidates.Add(new Lead { Name = "Ada Osei", Seat = 1, Skill = 8, Trait = "Showman", Portrait = 9 });
            s.Candidates.Add(new Lead { Name = "Nia Sato", Seat = 0, Skill = 4, Trait = "Night Owl", Portrait = 9 });
            return s;
        }

        [Fact]
        public void LeadsAndCandidatesKeepNameFaceTalentAndBadge()
        {
            var s = WithPeople(3, 4.2);
            double rate = OldRate(s, true);
            var g = Game.FromState(s);
            Assert.Equal(5, g.TeamSize);                                  // three engineers and two leads
            var lena = g.Badge(0); var freya = g.Badge(1);
            Assert.Equal("Lena Ivers", lena.Name); Assert.Equal(new[] { 7, 5, 5 }, lena.Skill); Assert.Equal("people/lead_05", lena.Face);
            Assert.Equal("Freya Quinn", freya.Name); Assert.Equal(new[] { 1, 3, 1 }, freya.Skill);
            Assert.Equal("people/lead_07", freya.Face);                   // Lena has her face: the next one of the same group
            Assert.Equal(new[] { "Ada Osei", "Nia Sato" }, g.AtTheDoor().Select(p => p.Name));
            Assert.Equal(new[] { 6, 8, 6 }, g.AtTheDoor()[0].Skill); Assert.Equal("people/lead_01", g.AtTheDoor()[0].Face); Assert.Equal("people/lead_03", g.AtTheDoor()[1].Face);
            Assert.True(g.HasTalent("Packer")); Assert.False(g.HasTalent("Showman"));
            Assert.Equal(LineId.Battery, g.FrugalLine);                   // portrait 3 was Cells
            Assert.Equal("Lena Ivers", g.LeadIn(0).Name);
            Assert.Empty(g.S.Leads); Assert.Empty(g.S.Candidates);
            Assert.Equal(g.S.People.All.Count, g.S.People.All.Select(p => p.Face).Distinct().Count());
            // Nell, Otto and the next one of the cast whose face is free, as good as the old pool
            var rest = g.Team().Where(p => p.Id != 0 && p.Badge < 0).ToList();
            Assert.Equal(new[] { "Nell Baptiste", "Otto Lind", "Karim Vale" }, rest.Select(p => p.Name));
            Assert.All(rest, p => Assert.Equal(5, Game.BestValue(p)));
            Assert.True(g.Team().Sum(p => g.IdeasIf(p)) >= rate);
            // nobody in the cast with a face that is taken ever knocks
            for (int w = 0; w < 400; w++) { g.S.Cash = 1e8; g.Tick(); if (g.EraEndDue) g.AnswerEraEnd(true); Assert.DoesNotContain(g.AtTheDoor(), p => p.Cast >= 0 && new[] { 1, 3, 5, 7 }.Any(f => p.Face == "people/lead_0" + f)); }
        }

        [Fact]
        public void EveryTeamSizeIsKept()
        {
            for (int n = 0; n <= 10; n++)
                foreach (double skill in new[] { 4, 4.3, 5.1, 6 })
                {
                    var s = Read("020", 30);
                    s.Leads.Clear();
                    s.Engineers = n; s.Skill = skill; s.LabLevel = 2;
                    double rate = OldRate(s, false);
                    var g = Game.FromState(s);
                    Assert.Equal(n, g.TeamSize);
                    Assert.True(g.Team().Sum(p => g.IdeasIf(p)) >= rate - 1e-6, n + " at " + skill);
                    if (n > g.TeamCap) { string why; Assert.False(g.CanHire(out why)); }
                }
        }

        [Fact]
        public void TheEndingAndItsVerdictMoveToTheFirstChapter()
        {
            var s = Read("020", 157);
            Assert.NotEqual(EraEndState.NotYet, s.EraEnd);
            string grade = s.EraResult.Grade; int points = s.EraResult.Points;
            var g = Game.FromState(s);
            Assert.Equal(grade, g.ResultOf(1).Grade); Assert.Equal(points, g.Summary(2002).Points);
            Assert.Null(g.ResultOf(2));
            if (g.EraEndDue) g.AnswerEraEnd(true);
            Assert.Equal(EraEndState.NotYet, g.S.EraEnd); Assert.Equal(1, g.S.ChaptersEnded);
            g.Tick(); g.Tick();
            Assert.DoesNotContain(g.Events, e => e.Kind == EventKind.EraEnd);
        }

        [Fact]
        public void ADamagedSaveIsRepaired()
        {
            var s = CoreFeatureTests.RoundTrip(Game.NewGame(1).S);
            s.People.All[1].Skill = null; s.People.All[2].Practice = new double[1]; s.People.All.Add(null); s.People.All.RemoveAt(0);
            s.People.Door = null; s.People.LastDoor = null; s.People.Pin = null; s.EraResults = null;
            var g = Game.FromState(s);
            Assert.Equal(0, g.Founder.Id); Assert.Equal(3, g.Team().Count);
            for (int w = 0; w < 30; w++) g.Tick();
            s = CoreFeatureTests.RoundTrip(Game.NewGame(1).S); s.People = null;
            Assert.Equal(3, Game.FromState(s).Team().Count);
        }
    }
}
