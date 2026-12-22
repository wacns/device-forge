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
            if (s.Pin == null) s.Pin = "";
            foreach (var p in s.All)
            {
                if (p.Skill == null || p.Skill.Length != 3) p.Skill = new[] { 1, 1, 1 };
                if (p.Practice == null || p.Practice.Length != 3) p.Practice = new double[3];
                if (p.Name == null) p.Name = "";
                if (p.Face == null) p.Face = "";
            }
            if (S.EraResults == null) S.EraResults = new List<EraRecord>();
            if (S.StartYear <= 0) S.StartYear = Defs.StartYear;
        }

        /// <summary>
        /// Save 4 to 5, people side (docs/DEPTH.md 8.6). The old fields are read and left as they are.
        /// STUB: the points and the first verdict move over, but the team is always the founder, Nell and Otto.
        /// To do: engineers, leads and candidates become people, and a running project gets its people.
        /// </summary>
        private void MigratePeople()
        {
            SetupPeople();
            double rp = S.RpBank + S.RpPool;
            foreach (var sh in S.ShelvedRp) rp += sh.Rp;
            S.People.Rp += rp;
            for (int i = 0; i < ChapterEnds.Length; i++) if (Year > ChapterEnds[i]) S.ChaptersEnded = i + 1;
            if (S.EraEnd != EraEndState.NotYet && HasEraRecord && S.EraResults.Count == 0) S.EraResults.Add(S.EraResult);
        }
    }
}
