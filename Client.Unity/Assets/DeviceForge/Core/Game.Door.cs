using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // Who knocks, who joins and who leaves (docs/DEPTH.md 1.6). The dice of the door come from the game's seed and the week,
    // not from the game's own stream: who knocks never changes what the market does.
    public sealed partial class Game
    {
        public List<Person> AtTheDoor()
        {
            var l = new List<Person>();
            foreach (int id in S.People.Door) { var p = PersonById(id); if (p != null && !p.Here) l.Add(p); }
            return l;
        }

        /// <summary>Dice beside the game's own stream: the same for the same game, use and number, however the numbers follow each other.</summary>
        private Rng SideDice(int use, int number)
        {
            ulong z = unchecked(S.Seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)use * 0xD1B54A32D192ED03UL + (ulong)(uint)number * 0x8CB92BA72F3D8DD7UL);
            z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL);
            z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL);
            return new Rng(z ^ (z >> 31));
        }

        private void DoorWeek()
        {
            if (LessonDoorWaits) return;
            if (S.Week >= S.People.NextDoor) Knock(null);
        }

        /// <summary>The skill the team has least of, all added up.</summary>
        public Skill WeakestSkill
        {
            get
            {
                var ids = new List<int>();
                foreach (var p in Team()) ids.Add(p.Id);
                var sum = TeamPoints(ids);
                int weak = 0;
                for (int s = 1; s < SkillCount; s++) if (sum[s] < sum[weak]) weak = s;
                return (Skill)weak;
            }
        }

        /// <summary>Three people come to the door for 13 weeks. faces: exactly these people of the cast (the lesson), or null for a draw.</summary>
        private void Knock(int[] cast)
        {
            var s = S.People;
            s.LastDoor = new List<int>(s.Door);
            s.Door.Clear();
            s.NextDoor = S.Week + Defs.DoorWeeks;
            S.CandidatesRefresh = s.NextDoor;
            var dice = SideDice(1, S.Week);

            // everybody of the cast who could come this year joins the list of people the first time they are looked at
            for (int i = 0; i < Defs.Cast.Length; i++)
                if (Defs.Cast[i].FromYear <= Year && !Known(i)) FromCast(i);
            var pool = new List<Person>();
            foreach (var p in s.All)
                if (p.Id != 0 && !p.Here && (p.LeftWeek < 0 || S.Week - p.LeftWeek >= Defs.AwayWeeks)) { LearnOutside(p); pool.Add(p); }

            var chosen = new List<Person>();
            if (cast != null) foreach (int row in cast) { var p = pool.Find(x => x.Cast == row); if (p != null) chosen.Add(p); }
            if (chosen.Count == 0)
            {
                // one who is good at what the team lacks
                Skill weak = WeakestSkill;
                var fit = Fresh(pool.FindAll(p => BestSkill(p) == weak));
                if (fit.Count == 0)
                {
                    int most = 0;
                    foreach (var p in pool) most = Math.Max(most, p.Skill[(int)weak]);
                    fit = pool.FindAll(p => p.Skill[(int)weak] == most);
                }
                if (fit.Count > 0) chosen.Add(fit[dice.Int(0, fit.Count)]);
            }
            while (chosen.Count < 3)
            {
                var rest = pool.FindAll(p => !chosen.Contains(p));
                if (rest.Count == 0) break;
                rest = Fresh(rest);
                chosen.Add(rest[dice.Int(0, rest.Count)]);
            }
            if (cast == null) for (int i = chosen.Count - 1; i > 0; i--) { int j = dice.Int(0, i + 1); var t = chosen[i]; chosen[i] = chosen[j]; chosen[j] = t; }
            foreach (var p in chosen) s.Door.Add(p.Id);
            if (chosen.Count == 0 || TeamSize >= TeamCap) return;   // no desk free: they can be looked at, but nobody is called to the door
            string text = chosen.Count == 1 ? FirstName(chosen[0]) + " is at the door" : (chosen.Count == 2 ? "Two" : "Three") + " people are at the door";
            Ticker(text, 0);
            Emit(EventKind.DoorKnock, text, -1, chosen[0].Id);
        }

        /// <summary>Faces that were not here last time, when there are any.</summary>
        private List<Person> Fresh(List<Person> l)
        {
            var fresh = l.FindAll(p => !S.People.LastDoor.Contains(p.Id));
            return fresh.Count > 0 ? fresh : l;
        }

        /// <summary>Whether a row of the cast is already a person, or its face belongs to somebody from an old save.</summary>
        private bool Known(int row)
        {
            foreach (var p in S.People.All) if (p.Cast == row || p.Face == Defs.Cast[row].Face) return true;
            return false;
        }

        /// <summary>People outside learn too: the best skill rises by one for every four years, up to 8.</summary>
        private void LearnOutside(Person p)
        {
            if (p.AwayWeek < 0) { p.AwayWeek = S.Week; return; }
            while (S.Week - p.AwayWeek >= Defs.WaitWeeksPerSkill)
            {
                p.AwayWeek += Defs.WaitWeeksPerSkill;
                int best = (int)BestSkill(p);
                if (p.Skill[best] < Defs.WaitSkillMax) p.Skill[best]++;
            }
        }

        // ---------------------------------------------------------------- hiring and goodbye

        public double HireFee(Person p) { return Defs.FeeWeeks * WeeklyPay(p); }

        /// <summary>Hiring is voluntary spending: blocked below the overdraft floor.</summary>
        public bool CanHire(out string why)
        {
            why = null;
            if (BelowFloor) { why = "Hiring is frozen while cash is below the overdraft floor (" + Money(OverdraftFloor) + ")"; return false; }
            if (TeamSize >= TeamCap) { why = S.Facility < Defs.Facilities.Length ? "No free desk. A bigger building has more" : "No free desk"; return false; }
            return true;
        }

        /// <summary>Hires somebody at the door. They start on Ideas at once; the fee is four weeks' pay.</summary>
        public bool Hire(int personId, out string error)
        {
            var p = PersonById(personId);
            if (p == null || p.Here || !S.People.Door.Contains(personId)) { error = "Not at the door"; return false; }
            if (!CanHire(out error)) return false;
            double fee = HireFee(p);
            if (!CanSpend(fee)) { error = "Costs " + Money(fee); return false; }
            S.Cash -= fee; S.Week0.Payroll += fee;
            S.People.Door.Remove(personId);
            Join(p);
            string says = LineOf(p);
            Ticker(p.Name + " joins!" + (says.Length > 0 ? " \"" + says + "\"" : ""), 2);
            return true;
        }

        private void Join(Person p)
        {
            p.Here = true; p.HiredWeek = S.Week;
            p.Job = (int)Job.Ideas; p.Target = -1; p.Until = -1; p.Back = -1; p.Badge = -1; p.PayFactor = 1;
            p.Energy = 100; p.PushOn = false; p.AutoRest = true;
            // nobody starts from nothing: half the way to the next point of what they do best
            int best = (int)BestSkill(p);
            p.Practice[best] = Math.Max(p.Practice[best], Defs.PracticeWeeks * p.Skill[best] / 2);
            MirrorTeam();
        }

        /// <summary>Goodbye with four weeks' pay. They can knock again after a year or more.</summary>
        public bool LetGo(int personId, out string error)
        {
            Person p;
            if (personId == 0) { error = "This is your company"; return false; }
            if (!Free(personId, out p, out error)) return false;
            double fee = HireFee(p);
            S.Cash -= fee; S.Week0.Payroll += fee;
            Leave(p);
            Ticker(p.Name + " says goodbye", 0);
            return true;
        }

        private void Leave(Person p)
        {
            LeaveWork(p, true);
            p.Here = false; p.Badge = -1; p.PayFactor = 1; p.CourseSkill = -1; p.Back = -1;
            p.LeftWeek = p.AwayWeek = S.Week;
            MirrorTeam();
            Emit(EventKind.PersonLeft, FirstName(p) + " left the company", -1, p.Id);
        }
    }
}
