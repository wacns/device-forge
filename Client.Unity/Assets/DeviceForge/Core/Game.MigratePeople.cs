using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>Fills what a save may miss, on every load.</summary>
        private void RepairPeople()
        {
            if (S.People == null) S.People = new PeopleState();
            var s = S.People;
            if (s.All == null) s.All = new List<Person>();
            s.All.RemoveAll(p => p == null);
            if (s.Door == null) s.Door = new List<int>();
            if (s.LastDoor == null) s.LastDoor = new List<int>();
            if (s.Pin == null) s.Pin = "";
            foreach (var p in s.All)
            {
                if (p.Skill == null || p.Skill.Length != 3) p.Skill = new[] { 1, 1, 1 };
                for (int i = 0; i < 3; i++) p.Skill[i] = Math.Max(1, Math.Min(Defs.SkillMax, p.Skill[i]));
                if (p.Practice == null || p.Practice.Length != 3) p.Practice = new double[3];
                if (p.Name == null) p.Name = "";
                if (p.Face == null) p.Face = "";
                if (!(p.PayFactor > 0)) p.PayFactor = 1;
            }
            if (S.EraResults == null) S.EraResults = new List<EraRecord>();
            S.EraResults.RemoveAll(r => r == null || string.IsNullOrEmpty(r.Grade));
            foreach (var r in S.EraResults) { if (r.Marks == null) r.Marks = new List<EraMark>(); if (r.Rivals == null) r.Rivals = new List<RivalTally>(); }
            if (S.Years != null) foreach (var y in S.Years) if (y != null) { if (y.Team == null) y.Team = new List<int>(); y.Facility = Math.Max(1, y.Facility); }
            if (S.StartYear <= 0) S.StartYear = Defs.StartYear;
            if (S.SaveVersion >= 5 && s.All.Count > 0 && s.All[0].Id != 0) { s.All.RemoveAll(p => p.Id == 0); AddFounder(); }   // the founder is always first
            if (S.SaveVersion >= 5) { SetupPeople(); MirrorTeam(); }
        }

        /// <summary>
        /// Save 4 to 5, people side (docs/DEPTH.md 8.6). Engineers, leads and candidates become people with a face, nobody is
        /// dismissed, and the team never makes fewer points a week than before. Runs after MigrateTech.
        /// </summary>
        private void MigratePeople()
        {
            S.People.Rp += S.RpBank + S.RpPool;
            foreach (var sh in S.ShelvedRp) S.People.Rp += sh.Rp;
            S.RpBank = S.RpPool = 0; S.ShelvedRp.Clear();
            // a garage that has not invented anything yet can pay for its first idea, as a new one can
            if (S.ResearchLog.Count == 0 && S.Tech.Projects.Count == 0) S.People.Rp = Math.Max(S.People.Rp, Defs.StartRp);

            if (S.People.All.Count == 0) MigrateTeam();
            foreach (var pr in S.Tech.Projects)
                if (pr.People.Count == 0) { pr.People.AddRange(SuggestTeam((LineId)pr.Line, 1)); Occupy(pr.People, Job.Breakthrough, pr.Id); }
            MirrorTeam();

            // chapters: those already over are over, and the verdict on the first one is kept
            for (int i = 0; i < ChapterEnds.Length; i++) if (Year > ChapterEnds[i]) S.ChaptersEnded = i + 1;
            S.ChapterShown = Chapter;
            var first = S.EraResult;
            if (S.EraEnd != EraEndState.NotYet && first != null && !string.IsNullOrEmpty(first.Grade) && ResultOf(1) == null)
                S.EraResults.Insert(0, new EraRecord { Chapter = 1, Points = first.Points, Grade = first.Grade, Headline = first.Headline ?? "", Bankrupt = first.Bankrupt, Cash = first.Cash, NetWorth = first.NetWorth, Marks = first.Marks ?? new List<EraMark>(), Rivals = first.Rivals ?? new List<RivalTally>() });
            if (S.EraEnd == EraEndState.KeptPlaying && S.ChaptersEnded < ChapterEnds.Length) S.EraEnd = EraEndState.NotYet;   // the story goes on now
        }

        private void MigrateTeam()
        {
            var founder = AddFounder();
            var faces = new HashSet<string>();
            // the same people keep the same faces: hired leads first, then those who were waiting
            var leads = new List<Person>();
            foreach (var l in S.Leads) if (l != null) leads.Add(FromLead(l, faces));
            foreach (var p in leads) { p.Here = true; p.Badge = p.Badge >= 0 && Badge(p.Badge) == p ? p.Badge : -1; }
            S.People.Door.Clear();
            foreach (var l in S.Candidates) if (l != null) { var p = FromLead(l, faces); p.Badge = -1; p.HiredWeek = -1; S.People.Door.Add(p.Id); }
            S.People.NextDoor = Math.Max(S.Week + 1, S.CandidatesRefresh);

            // the engineers: Nell and Otto, then the cast of today, then the cast of tomorrow
            int best = Math.Max(1, Math.Min(Defs.SkillMax, (int)Math.Ceiling(S.Skill - 1e-6))), left = S.Engineers;
            foreach (bool later in new[] { false, true })
                for (int i = 0; i < Defs.Cast.Length && left > 0; i++)
                {
                    if (Defs.Cast[i].FromYear > Year != later || Known(i)) continue;
                    var p = FromCast(i);
                    int s = (int)BestSkill(p);
                    for (int k = 0; k < 3; k++) p.Skill[k] = k == s ? best : Math.Min(best, p.Skill[k]);
                    p.Here = true; p.HiredWeek = 0;
                    p.Energy = Math.Max(60, 100 - 5 * (S.Engineers - left));   // not all tired in the same week
                    left--;
                }

            // the old lab gave a small team a head start; the founder brings it along
            double before = Defs.RpPerWeek(S.Engineers + 1, S.Skill, S.Morale - (S.CrunchWeeks > 0 ? CrunchRpMorale : 0), S.LabLevel, LeadIn(0) != null);
            while (RpPerWeek() < before - 1e-9 && BestValue(founder) < Defs.SkillMax)
                for (int k = 0, v = BestValue(founder) + 1; k < 3; k++) founder.Skill[k] = v;
            S.Leads.Clear(); S.Candidates.Clear();
        }

        /// <summary>A lead of 0.2.0 as a person: Chief is good at Circuit, Supply at Craft, two points less in the rest.</summary>
        private Person FromLead(Lead l, HashSet<string> faces)
        {
            int s = Math.Max(1, Math.Min(Defs.SkillMax, l.Skill)), rest = Math.Max(1, s - 2);
            var p = new Person
            {
                Id = NextPersonId(), Name = l.Name ?? "", Face = LeadFace(l.Name, faces), Skill = l.Seat == 0 ? new[] { s, rest, rest } : new[] { rest, s, rest },
                Talent = Defs.TalentIndex(l.Trait), Badge = l.Seat < Defs.BadgeNames.Length ? l.Seat : -1, HiredWeek = l.HiredWeek, AwayWeek = S.Week,
            };
            if (l.Trait == "Frugal")
            {
                var t = FrugalFamily(l);
                p.Frugal = (int)(t == TrackId.Silicon ? LineId.Chip : t == TrackId.Radio ? LineId.Network : t == TrackId.Display ? LineId.Screen : LineId.Battery);
            }
            S.People.All.Add(p);
            return p;
        }

        // Which face a lead of 0.2.0 had: the rule of its screens, word for word, so nobody changes face.
        private static readonly Dictionary<string, int> LeadFaces = new Dictionary<string, int>
        {
            { "Ada", 1 }, { "Nia", 1 }, { "Ravi", 2 }, { "Omar", 2 }, { "Mina", 3 }, { "Yuki", 3 }, { "Tomas", 4 }, { "Pavel", 4 }, { "Lena", 5 }, { "Freya", 5 },
            { "Kofi", 6 }, { "Iris", 7 }, { "Sana", 8 }, { "Leila", 8 }, { "Ezra", 9 }, { "Hugo", 9 }, { "Asha", 10 }, { "Bruno", 11 }, { "Dario", 11 }, { "Mei", 12 },
        };
        private static readonly int[] GroupA = { 1, 3, 5, 7, 8, 10, 12 }, GroupB = { 2, 4, 6, 9, 11 };

        private static string LeadKey(int n) { return "people/lead_" + n.ToString("00"); }

        /// <summary>A lead's face from the name; when two share one, the second gets the next free one of the same group.</summary>
        public static string LeadFace(string name, HashSet<string> taken)
        {
            string first = (name ?? "").Split(' ')[0];
            int f;
            if (!LeadFaces.TryGetValue(first, out f)) { int h = 0; foreach (char c in first) h = (h * 31 + c) & 0xFFFF; f = 1 + h % 12; }
            if (taken == null || taken.Add(LeadKey(f))) return LeadKey(f);
            var group = Array.IndexOf(GroupA, f) >= 0 ? GroupA : GroupB;
            int at = Array.IndexOf(group, f);
            for (int i = 1; i < group.Length; i++)
            {
                string k = LeadKey(group[(at + i) % group.Length]);
                if (taken.Add(k)) return k;
            }
            return LeadKey(f);
        }
    }
}
