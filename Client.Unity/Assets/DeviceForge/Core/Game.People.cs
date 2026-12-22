using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>Points that just rose from somebody's head (not saved). Person -1: from the company, not a desk.</summary>
    public struct RpDrop { public int Person; public double Amount; public RpSource Source; }

    /// <summary>What changing a job would do, before it is done.</summary>
    public sealed class JobPreview { public double RpBefore, RpAfter; public int WeeksBefore, WeeksAfter; public string Line = ""; }

    // STUBS (docs/DEPTH.md 8.2). The bank, the founder, Team, PersonById, TeamCap and the chapter queries are real.
    // Everything else answers with fixed values or refuses with NotYet, throws nothing, rolls no dice and leaves
    // the 0.2.0 rules alone.
    public sealed partial class Game
    {
        private const string NotYet = "Not ready yet";
        private const double StubSkill = 4;

        /// <summary>The first three people of a new company. Rolls no dice.</summary>
        private void SetupPeople()
        {
            if (S.People.All.Count > 0) return;
            S.People.All.Add(new Person { Id = 0, Name = "You", Face = "people/founder", Skill = new[] { 4, 4, 4 }, Practice = new double[] { 56, 56, 56 }, Here = true, HiredWeek = 0 });
            for (int i = 0; i < 2; i++)
            {
                var c = Defs.Cast[i];
                S.People.All.Add(new Person
                {
                    Id = i + 1, Cast = i, Name = c.Name, Face = c.Face, Skill = new[] { c.Circuit, c.Craft, c.Code }, Practice = new double[] { 56, 56, 56 },
                    Talent = Defs.TalentIndex(c.Talent), Energy = i == 0 ? 80 : 100, Here = true, HiredWeek = 0,
                });
            }
        }

        /// <summary>The people's week: energy, practice, and ideas into the bank. STUB: only clears the drops.</summary>
        private void PeopleWeek() { Drops.Clear(); }

        public Person Founder { get { return S.People.All[0]; } }

        /// <summary>Everybody who works here, the founder first.</summary>
        public List<Person> Team()
        {
            var l = new List<Person>();
            foreach (var p in S.People.All) if (p.Here) l.Add(p);
            return l;
        }

        public Person PersonById(int id)
        {
            foreach (var p in S.People.All) if (p.Id == id) return p;
            return null;
        }

        /// <summary>How many can work here beside the founder.</summary>
        public int TeamCap { get { return Facility.People; } }

        /// <summary>The points earned by the last tick, one entry a head.</summary>
        public readonly List<RpDrop> Drops = new List<RpDrop>();

        public double IdeasPerWeek(Person p) { return p != null && p.Here && p.Job == (int)Job.Ideas ? 0.55 * StubSkill : 0; }
        public double WeeklyPay(Person p) { return p == null ? 0 : p.Id == 0 ? Defs.FounderSalary : Defs.EngineerSalary; }
        public double HireFee(Person p) { return 4 * WeeklyPay(p); }
        public double CourseCost(Person p, Skill s) { return 8000 * StubSkill * StubSkill; }
        public double EnergyFactor(Person p) { return 1; }

        /// <summary>Whether anybody on the team has this talent. STUB: the old leads only.</summary>
        public bool HasTalent(string name) { return HasTrait(name); }

        public List<Person> AtTheDoor()
        {
            var l = new List<Person>();
            foreach (int id in S.People.Door) { var p = PersonById(id); if (p != null) l.Add(p); }
            return l;
        }

        public bool Hire(int personId, out string error) { error = NotYet; return false; }
        public bool LetGo(int personId, out string error) { error = NotYet; return false; }
        public bool SetJob(int personId, Job job, int target, out string error) { error = NotYet; return false; }
        public JobPreview PreviewJob(int personId, Job job, int target) { return new JobPreview(); }
        public bool SendToCourse(int personId, Skill skill, out string error) { error = NotYet; return false; }
        public void SetAutoRest(int personId, bool on) { }
        public void AnswerFirstRest(bool rest) { }
        public int[] TalentChoices(int personId) { return new int[0]; }
        public bool PickTalent(int personId, int talent) { return false; }
        public void SetBadge(int personId, int badge) { }

        // ---------------------------------------------------------------- the bank: the only way in and out for research points

        public double Rp { get { return S.People.Rp; } }

        public void GainRp(double amount, RpSource source, int personId = -1)
        {
            if (!(amount > 0)) return;
            S.People.Rp += amount; S.People.RpEarned += amount;
            Drops.Add(new RpDrop { Person = personId, Amount = amount, Source = source });
        }

        /// <summary>Pays points. False, and nothing is taken, when the bank holds too few.</summary>
        public bool SpendRp(double amount)
        {
            if (!(amount >= 0) || S.People.Rp + 1e-9 < amount) return false;
            S.People.Rp = Math.Max(0, S.People.Rp - amount); S.People.RpSpent += amount;
            return true;
        }

        /// <summary>Weeks until the bank holds this much at today's rate; 0 = now, 999 = never.</summary>
        public double WeeksUntilRp(double amount)
        {
            if (Rp >= amount) return 0;
            double rate = 0;
            foreach (var p in Team()) rate += IdeasPerWeek(p);
            return rate > 0 ? Math.Min(999, (amount - Rp) / rate) : 999;
        }

        // ---------------------------------------------------------------- used by the technology side

        /// <summary>Who should do this work, best first. STUB: the first ones on the team.</summary>
        public List<int> SuggestTeam(LineId line, int count)
        {
            var l = new List<int>();
            foreach (var p in Team()) if (l.Count < count) l.Add(p.Id);
            return l;
        }

        /// <summary>Skill-weeks of work these people do in a week on a line. STUB: 4 each.</summary>
        public double WorkPerWeek(List<int> people, LineId line) { return people == null ? 0 : StubSkill * people.Count; }

        /// <summary>The team's skills added up, by Skill. STUB: 4 each.</summary>
        public double[] TeamPoints(List<int> people)
        {
            double s = people == null ? 0 : StubSkill * people.Count;
            return new[] { s, s, s };
        }

        internal void Occupy(List<int> people, Job job, int target) { }
        internal void Release(Job job, int target) { }

        // ---------------------------------------------------------------- chapters

        /// <summary>Last year of each chapter.</summary>
        public static readonly int[] ChapterEnds = { 2002, 2006, 2012, 2018, 2026 };

        /// <summary>The chapter of this year, 1 to 5; stays 5 in free play after 2026.</summary>
        public int Chapter
        {
            get
            {
                for (int i = 0; i < ChapterEnds.Length; i++) if (Year <= ChapterEnds[i]) return i + 1;
                return ChapterEnds.Length;
            }
        }

        public bool LastChapter { get { return Chapter == ChapterEnds.Length; } }

        // ---------------------------------------------------------------- the 0.2.0 staff

        /// <summary>The morale crunch takes off research while it lasts (§6.4), halved with a Night Owl lead.</summary>
        public double CrunchRpMorale { get { return HasTrait("Night Owl") ? 0.05 : 0.1; } }

        public double RpPerWeek()
        {
            int heads = S.Engineers + 1;
            return Defs.RpPerWeek(heads, S.Skill, S.Morale - (S.CrunchWeeks > 0 ? CrunchRpMorale : 0), S.LabLevel, LeadIn(0) != null);
        }

        private static readonly string[] FirstNames = { "Ada", "Ravi", "Mina", "Tomas", "Lena", "Kofi", "Yuki", "Iris", "Omar", "Sana", "Pavel", "Nia", "Ezra", "Leila", "Hugo", "Asha", "Bruno", "Mei", "Dario", "Freya" };
        private static readonly string[] LastNames = { "Okafor", "Lindqvist", "Haddad", "Moreau", "Tanaka", "Ivers", "Castellano", "Brandt", "Nakamura", "Osei", "Varga", "Quinn", "Duarte", "Sato", "Kowal", "Ferreira" };
        public static readonly string[] Traits = { "Thermal Whisperer", "Packer", "Showman", "Perfectionist", "Frugal", "Steady Hands", "Night Owl", "Ex-Kobbel" };
        private void RefreshCandidates()
        {
            S.Candidates.Clear();
            for (int i = 0; i < 3; i++)
            {
                var l = new Lead
                {
                    Name = FirstNames[_rng.Int(0, FirstNames.Length)] + " " + LastNames[_rng.Int(0, LastNames.Length)],
                    Seat = i % 2, Skill = _rng.Int(3, 9), Trait = Traits[_rng.Int(0, Traits.Length)], Portrait = _rng.Int(0, 1 << 20),
                };
                S.Candidates.Add(l);
            }
        }

        // ---------------------------------------------------------------- talents of the 0.2.0 leads

        /// <summary>Whether any hired lead has this trait (§11.1).</summary>
        public bool HasTrait(string t)
        {
            foreach (var l in S.Leads) if (l.Trait == t) return true;
            return false;
        }
    }
}
