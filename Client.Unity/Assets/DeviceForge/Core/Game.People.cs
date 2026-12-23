using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>Points that just rose from somebody's head (not saved). Person -1: from the company, not a desk.</summary>
    public struct RpDrop { public int Person; public double Amount; public RpSource Source; }

    /// <summary>What changing a job would do, before it is done.</summary>
    public sealed class JobPreview { public double RpBefore, RpAfter; public int WeeksBefore, WeeksAfter; public string Line = ""; }

    // The people of the company (docs/DEPTH.md 1 and 2): what they earn, their energy, their practice and their jobs.
    // Who knocks and who leaves is in Game.Door.cs. Everybody goes back to Ideas alone, so nothing here waits for the player.
    public sealed partial class Game
    {
        private const int SkillCount = 3;

        /// <summary>The first three people of a new company. Rolls no dice.</summary>
        private void SetupPeople()
        {
            if (S.People.All.Count > 0) return;
            AddFounder();
            for (int i = 0; i < 2; i++)
            {
                var p = FromCast(i);
                p.Practice = new double[] { 56, 56, 56 };
                p.Energy = i == 0 ? 80 : 100;
                p.Here = true; p.HiredWeek = S.Week;
            }
            MirrorTeam();
        }

        private Person AddFounder()
        {
            var p = new Person { Id = 0, Name = "You", Face = "people/founder", Skill = new[] { 4, 4, 4 }, Practice = new double[] { 56, 56, 56 }, Here = true, HiredWeek = S.Week };
            S.People.All.Insert(0, p);
            return p;
        }

        /// <summary>Puts a person of the cast on the list of people, outside the company, with the skills of the year they first can knock.</summary>
        private Person FromCast(int row)
        {
            var c = Defs.Cast[row];
            var p = new Person
            {
                Id = NextPersonId(), Cast = row, Name = c.Name, Face = c.Face, Skill = new[] { c.Circuit, c.Craft, c.Code },
                Talent = Defs.TalentIndex(c.Talent), AwayWeek = (c.FromYear - Defs.StartYear) * Defs.WeeksPerYear,
            };
            if (c.Talent == "Frugal") p.Frugal = (int)(p.Skill[0] >= 6 ? LineId.Chip : LineId.Screen);   // Ravi: Chip, Rosa: Screen
            S.People.All.Add(p);
            return p;
        }

        private int NextPersonId()
        {
            int id = 0;
            foreach (var p in S.People.All) id = Math.Max(id, p.Id + 1);
            return id;
        }

        // ---------------------------------------------------------------- who is here

        public Person Founder { get { return S.People.All[0]; } }

        /// <summary>Everybody who works here, the founder first.</summary>
        public List<Person> Team()
        {
            var l = new List<Person>();
            foreach (var p in S.People.All) if (p.Here) l.Add(p);
            return l;
        }

        /// <summary>People on the team beside the founder.</summary>
        public int TeamSize { get { int n = -1; foreach (var p in S.People.All) if (p.Here) n++; return n; } }

        public Person PersonById(int id)
        {
            foreach (var p in S.People.All) if (p.Id == id) return p;
            return null;
        }

        /// <summary>How many can work here beside the founder. An old company may already have more: nobody has to leave.</summary>
        public int TeamCap { get { return Facility.People; } }

        /// <summary>"Nell" of "Nell Baptiste".</summary>
        public static string FirstName(Person p)
        {
            if (p == null) return "";
            int space = p.Name.IndexOf(' ');
            return space > 0 ? p.Name.Substring(0, space) : p.Name;
        }

        /// <summary>The best skill; between equals Circuit, then Craft, then Code.</summary>
        public static Skill BestSkill(Person p)
        {
            int best = 0;
            for (int i = 1; i < SkillCount; i++) if (p.Skill[i] > p.Skill[best]) best = i;
            return (Skill)best;
        }

        public static int BestValue(Person p) { return p.Skill[(int)BestSkill(p)]; }

        /// <summary>The line this person says when hired, when they learn something and at goodbye; "" for people from old saves.</summary>
        public static string LineOf(Person p) { return p != null && p.Cast >= 0 && p.Cast < Defs.Cast.Length ? Defs.Cast[p.Cast].Line : ""; }

        // ---------------------------------------------------------------- talents

        private static bool Has(Person p, int talent) { return talent >= 0 && (p.Talent == talent || p.Talent2 == talent); }

        /// <summary>Whether anybody on the team has this talent, whatever their job. Two of a kind do not add up.</summary>
        public bool HasTalent(string name)
        {
            int t = Defs.TalentIndex(name);
            foreach (var p in S.People.All) if (p.Here && Has(p, t)) return true;
            return false;
        }

        /// <summary>The 0.2.0 name of <see cref="HasTalent"/>.</summary>
        public bool HasTrait(string t) { return HasTalent(t); }

        /// <summary>The line whose part a Frugal on the team makes 4% cheaper, or null.</summary>
        public LineId? FrugalLine
        {
            get
            {
                int t = Defs.TalentIndex("Frugal");
                foreach (var p in S.People.All) if (p.Here && p.Frugal >= 0 && Has(p, t)) return (LineId)p.Frugal;
                return null;
            }
        }

        // a talent nobody learns later: one is a past, the other one belongs to a fixed part
        private static bool CanLearn(string talent) { return talent != "Ex-Kobbel" && talent != "Frugal"; }

        /// <summary>
        /// The two talents a person can pick from now; empty when no pick is due. The founder picks the first one at skill 5,
        /// everybody a second one at skill 8. The same two until one is picked, also after a load.
        /// </summary>
        public int[] TalentChoices(int personId)
        {
            var p = PersonById(personId);
            if (p == null || !p.Here || !TalentIsDue(p)) return new int[0];
            var dice = SideDice(p.Talent < 0 ? 2 : 3, p.Id);
            var pool = new List<int>();
            for (int i = 0; i < Defs.Talents.Length; i++) if (CanLearn(Defs.Talents[i].Name) && !Has(p, i)) pool.Add(i);
            int a = pool[dice.Int(0, pool.Count)];
            pool.Remove(a);
            return new[] { a, pool[dice.Int(0, pool.Count)] };
        }

        private static bool TalentIsDue(Person p)
        {
            int best = BestValue(p);
            return p.Talent < 0 ? best >= Defs.TalentSkill : p.Talent2 < 0 && best >= Defs.SecondTalentSkill;
        }

        /// <summary>Who waits for their talent to be picked. The event comes once; this stays until it is done.</summary>
        public List<Person> TalentsWaiting()
        {
            var l = new List<Person>();
            foreach (var p in S.People.All) if (p.Here && TalentIsDue(p)) l.Add(p);
            return l;
        }

        public bool PickTalent(int personId, int talent)
        {
            if (Array.IndexOf(TalentChoices(personId), talent) < 0) return false;
            var p = PersonById(personId);
            if (p.Talent < 0) p.Talent = talent; else p.Talent2 = talent;
            Ticker(FirstName(p) + ": " + Defs.Talents[talent].Name + ". " + Defs.Talents[talent].Effect, 2);
            return true;
        }

        /// <summary>Gives a person the Chief (0) or Supply (1) badge, taking it from whoever had it; -1 takes theirs away.</summary>
        public void SetBadge(int personId, int badge)
        {
            var p = PersonById(personId);
            if (p == null || !p.Here || badge < -1 || badge >= Defs.BadgeNames.Length) return;
            if (badge >= 0) foreach (var q in S.People.All) if (q.Badge == badge) q.Badge = -1;
            p.Badge = badge;
        }

        // ---------------------------------------------------------------- what somebody earns and costs

        /// <summary>1 above 40 energy, falling evenly to a half at 0.</summary>
        public double EnergyFactor(Person p)
        {
            return p == null ? 0 : p.Energy >= Defs.FullAbove ? 1 : 0.5 + 0.5 * Math.Max(0, p.Energy) / Defs.FullAbove;
        }

        /// <summary>Points this person makes a week now; 0 when they do something else.</summary>
        public double IdeasPerWeek(Person p) { return p != null && p.Here && p.Job == (int)Job.Ideas ? IdeasIf(p) : 0; }

        /// <summary>Points this person would make a week on Ideas, also somebody at the door.</summary>
        public double IdeasIf(Person p)
        {
            if (p == null) return 0;
            double morale = S.Morale - (S.CrunchWeeks > 0 ? CrunchRpMorale : 0);
            return Defs.IdeasPerSkill * BestValue(p) * EnergyFactor(p) * morale * (1 + 0.05 * S.LabLevel) * Facility.PointsX;
        }

        /// <summary>The team's points a week.</summary>
        public double RpPerWeek()
        {
            double sum = 0;
            foreach (var p in S.People.All) sum += IdeasPerWeek(p);
            return sum;
        }

        /// <summary>The morale crunch takes off ideas while it lasts, halved with a Night Owl.</summary>
        public double CrunchRpMorale { get { return HasTalent("Night Owl") ? 0.05 : 0.1; } }

        public double WeeklyPay(Person p)
        {
            if (p == null) return 0;
            double badge = p.Here && p.Badge >= 0 ? Defs.BadgePay : 1;
            if (p.Id == 0) return Defs.FounderSalary * badge;
            return Defs.EngineerSalary * Math.Pow(Defs.PayPerSkill, BestValue(p) - 4) * Math.Pow(Defs.PayInflation, Year - Defs.StartYear) * p.PayFactor * badge;
        }

        public double CourseCost(Person p, Skill s)
        {
            if (p == null) return 0;
            int v = p.Skill[(int)s];
            return Math.Round(Defs.CourseBase * v * v * Math.Pow(Defs.CourseInflation, Year - Defs.StartYear) / 100) * 100;
        }

        /// <summary>Weeks of practice a skill still needs for its next point, at the usual pace; 0 at 10.</summary>
        public static double PracticeLeft(Person p, Skill s)
        {
            int v = p.Skill[(int)s];
            return v >= Defs.SkillMax ? 0 : Math.Max(0, Defs.PracticeWeeks * v - p.Practice[(int)s]);
        }

        // ---------------------------------------------------------------- the week

        /// <summary>The people's week: rest when tired, work, practice, and ideas into the bank.</summary>
        private void PeopleWeek()
        {
            Drops.Clear();
            CreditMakers();
            BackFromNothing();
            AskFirstRest();
            if (S.People.RestAsked) RestTheTired();
            var team = Team();
            var learn = new double[team.Count];
            for (int i = 0; i < team.Count; i++) learn[i] = Taught(team[i], team) ? 1.25 : 1;
            for (int i = 0; i < team.Count; i++) PersonWeek(team[i], learn[i]);
            MirrorTeam();
        }

        private void PersonWeek(Person p, double learn)
        {
            double before = p.Energy, tires = Has(p, Defs.TalentIndex("Long Breath")) ? 0 : 1;
            switch ((Job)p.Job)
            {
                case Job.Ideas:
                {
                    double points = IdeasPerWeek(p);
                    p.IdeasWeeks++;
                    bool spark = p.IdeasWeeks % 6 == 0 && Has(p, Defs.TalentIndex("Spark"));
                    if (spark) points *= 2;
                    p.IdeasMade += points;
                    GainRp(points, spark ? RpSource.Spark : RpSource.Desk, p.Id);
                    p.Energy = Math.Max(0, p.Energy - tires);
                    Practise(p, null, learn);
                    if (!p.AutoRest && before > Defs.TiredAt && p.Energy <= Defs.TiredAt) Emit(EventKind.PersonTired, FirstName(p) + " is tired", -1, p.Id);
                    break;
                }
                case Job.Breakthrough:
                {
                    p.Energy = Math.Max(0, p.Energy - 2 * tires);
                    var pr = ProjectNo(p.Target);
                    Practise(p, pr != null ? Lines.SkillOf((LineId)pr.Line) : (Skill?)null, learn);
                    break;
                }
                case Job.Phone:
                    p.Energy = Math.Max(0, p.Energy - 2 * tires);
                    Practise(p, null, learn);
                    break;
                case Job.Rest:
                    p.Energy = Math.Min(100, p.Energy + Defs.RestPerWeek);
                    if (p.Energy >= 100 - 1e-9) GoBack(p);
                    break;
                case Job.Course:
                    if (S.Week + 1 < p.Until) break;
                    int skill = p.CourseSkill;
                    p.CourseSkill = -1;
                    GoBack(p);
                    if (skill >= 0 && skill < SkillCount) LevelUp(p, skill);
                    break;
            }
        }

        private static bool Taught(Person p, List<Person> team)
        {
            int teacher = Defs.TalentIndex("Teacher");
            foreach (var q in team) if (q != p && q.Job == p.Job && q.Target == p.Target && Has(q, teacher)) return true;
            return false;
        }

        /// <summary>A week of use for one skill: the one the work asks for, or the best one that can still grow.</summary>
        private void Practise(Person p, Skill? used, double weeks)
        {
            int s = -1;
            if (used.HasValue) s = (int)used.Value;
            else for (int i = 0; i < SkillCount; i++) if (p.Skill[i] < Defs.SkillMax && (s < 0 || p.Skill[i] > p.Skill[s])) s = i;
            if (s < 0 || p.Skill[s] >= Defs.SkillMax) return;
            p.Practice[s] += weeks;
            double need = Defs.PracticeWeeks * p.Skill[s];
            if (p.Practice[s] < need - 1e-9) return;
            p.Practice[s] -= need;
            LevelUp(p, s);
        }

        private void LevelUp(Person p, int skill)
        {
            if (p.Skill[skill] >= Defs.SkillMax) return;
            bool due = TalentIsDue(p);
            p.Skill[skill]++;
            string text = FirstName(p) + ": " + Defs.SkillNames[skill] + " " + p.Skill[skill];
            Ticker(text, 2);
            Emit(EventKind.PersonLevelUp, text, -1, p.Id);
            if (!due && TalentIsDue(p)) Emit(EventKind.TalentDue, FirstName(p) + " can learn a talent", -1, p.Id);
        }

        // ---------------------------------------------------------------- rest

        private static double RestLine(Person p) { return p.PushOn ? Defs.PushOnTo : Defs.TiredAt; }

        /// <summary>Sends tired people on Ideas to rest, the most tired first. At most a quarter of the team, and at least one person, rests at once.</summary>
        private void RestTheTired()
        {
            var team = Team();
            int resting = 0, most = Math.Max(1, team.Count / 4);
            foreach (var p in team) if (p.Job == (int)Job.Rest) resting++;
            for (; resting < most; resting++)
            {
                Person tired = null;
                foreach (var p in team)
                    if (p.AutoRest && p.Job == (int)Job.Ideas && p.Energy <= RestLine(p) && (tired == null || p.Energy < tired.Energy)) tired = p;
                if (tired == null) return;
                StartRest(tired);
            }
        }

        private void StartRest(Person p)
        {
            LeaveWork(p, true);
            p.Job = (int)Job.Rest;
            p.PushOn = false;
            p.Until = S.Week + RestWeeks(p);
        }

        private static int RestWeeks(Person p) { return Math.Max(1, (int)Math.Ceiling((100 - p.Energy) / Defs.RestPerWeek - 1e-9)); }

        /// <summary>Weeks a first rest question may stay without an answer; then the answer is Rest.</summary>
        public const int RestAnswerWeeks = 2;

        private void AskFirstRest()
        {
            var s = S.People;
            if (s.RestAsked) return;
            if (s.AskedWeek < 0)
            {
                var p = FirstTired;
                if (p == null) return;
                s.AskedWeek = S.Week;
                Emit(EventKind.PersonTired, FirstName(p) + " is tired. A rest?", -1, p.Id);
            }
            else if (S.Week - s.AskedWeek >= RestAnswerWeeks) AnswerFirstRest(true);
        }

        private Person FirstTired
        {
            get
            {
                Person tired = null;
                foreach (var p in S.People.All)
                    if (p.Here && p.Job == (int)Job.Ideas && p.Energy <= Defs.TiredAt && (tired == null || p.Energy < tired.Energy)) tired = p;
                return tired;
            }
        }

        /// <summary>Whom the first rest question is about while it waits for an answer, or null.</summary>
        public Person RestQuestion { get { return S.People.RestAsked || S.People.AskedWeek < 0 ? null : FirstTired; } }

        /// <summary>
        /// Answers the one question about rest: rest now, or push on this once (until 10 energy). From then on tired people on
        /// Ideas rest by themselves, except those whose switch is off.
        /// </summary>
        public void AnswerFirstRest(bool rest)
        {
            if (S.People.RestAsked) return;
            S.People.RestAsked = true;
            var asked = FirstTired;
            if (rest) { if (asked != null) StartRest(asked); RestTheTired(); return; }   // the one the question was about, whatever their switch says
            foreach (var p in S.People.All) if (p.Here && p.Job == (int)Job.Ideas && p.Energy <= Defs.TiredAt) p.PushOn = true;
        }

        public void SetAutoRest(int personId, bool on) { var p = PersonById(personId); if (p != null) p.AutoRest = on; }

        // ---------------------------------------------------------------- jobs

        /// <summary>Weeks until this person can do something else: the phone they build, or their course. 0: free now.</summary>
        public int HeldWeeks(Person p)
        {
            if (p == null || !p.Here) return 0;
            if (p.Job == (int)Job.Course) return Math.Max(1, p.Until - S.Week);
            if (p.Job != (int)Job.Phone) return 0;
            var phone = ProductById(p.Target);
            return phone == null || phone.Stage != (int)ProductStage.Prototyping ? 0 : Math.Max(1, phone.ReadyWeek - S.Week);
        }

        private bool Free(int personId, out Person p, out string error)
        {
            error = null;
            p = PersonById(personId);
            if (p == null || !p.Here) { error = "Not on your team"; return false; }
            int held = HeldWeeks(p);
            if (held == 0) return true;
            error = FirstName(p) + (p.Job == (int)Job.Course ? " is at school" : " is building a phone") + " for " + Weeks(held);
            return false;
        }

        private static string Weeks(int n) { return n + (n == 1 ? " week" : " weeks"); }

        /// <summary>
        /// Changes what somebody does, from the next week on. target: the breakthrough to join (-1: the first with a free place),
        /// or the Skill of a course. Builders are picked when a phone is started, and stay until it is ready.
        /// </summary>
        public bool SetJob(int personId, Job job, int target, out string error)
        {
            Person p;
            if (!Free(personId, out p, out error)) return false;
            switch (job)
            {
                case Job.Ideas:
                    LeaveWork(p, false);
                    return true;
                case Job.Rest:
                    if (p.Job == (int)Job.Rest) return true;
                    if (p.Energy >= 100 - 1e-9) { error = FirstName(p) + " is wide awake"; return false; }
                    StartRest(p);
                    return true;
                case Job.Course:
                    if (target < 0 || target >= SkillCount) { error = "Pick a skill"; return false; }
                    return SendToCourse(personId, (Skill)target, out error);
                case Job.Breakthrough:
                {
                    var pr = target >= 0 ? ProjectNo(target) : OpenProject(p);
                    if (pr == null) { error = S.Tech.Projects.Count > 0 ? "No free place" : "Start a breakthrough first"; return false; }
                    if (pr.People.Contains(p.Id)) return true;
                    if (pr.People.Count >= MostOnAJob) { error = "Three people at most"; return false; }
                    LeaveWork(p, false);
                    return SetProjectTeam(pr.Id, new List<int>(pr.People) { p.Id }, out error);
                }
                default:
                    error = "Pick the builders when you start a phone";
                    return false;
            }
        }

        /// <summary>Most people on one breakthrough or phone.</summary>
        public const int MostOnAJob = 3;

        private Project ProjectNo(int id)
        {
            foreach (var pr in S.Tech.Projects) if (pr.Id == id) return pr;
            return null;
        }

        private Project OpenProject(Person p)
        {
            foreach (var pr in S.Tech.Projects) if (pr.People.Contains(p.Id)) return pr;
            foreach (var pr in S.Tech.Projects) if (pr.People.Count < MostOnAJob) return pr;
            return null;
        }

        /// <summary>A breakthrough nobody works on, or null: it stands still and keeps its place until somebody joins.</summary>
        public Project WaitingProject { get { foreach (var pr in S.Tech.Projects) if (pr.People.Count == 0) return pr; return null; } }

        /// <summary>
        /// Takes somebody off what they do and puts them on Ideas. When that leaves a breakthrough with nobody and they are only
        /// away for a while, the next best free person takes over; if there is none, it waits for them.
        /// </summary>
        private void LeaveWork(Person p, bool cover)
        {
            var left = p.Job == (int)Job.Breakthrough ? ProjectNo(p.Target) : null;
            p.Job = (int)Job.Ideas; p.Target = -1; p.Until = -1; p.Back = -1;
            foreach (var pr in S.Tech.Projects) pr.People.Remove(p.Id);
            if (!cover || left == null || left.People.Count > 0) return;
            var next = Suggested(left, p.Id);
            string err;
            if (next != null && SetProjectTeam(left.Id, new List<int> { next.Id }, out err)) Ticker(FirstName(next) + " takes over the " + Lines.Gen((LineId)left.Line, left.Gen).Name, 0);
            else p.Back = left.Id;
        }

        /// <summary>Who would take over the breakthrough this person is alone on when they go to rest or to school; null when nobody has to or can.</summary>
        private Person Cover(Person p)
        {
            var pr = p.Here && p.Job == (int)Job.Breakthrough ? ProjectNo(p.Target) : null;
            return pr == null || pr.People.Count != 1 ? null : Suggested(pr, p.Id);
        }

        private Person Suggested(Project pr, int notId)
        {
            foreach (int id in SuggestTeam((LineId)pr.Line, 99)) if (id != notId) { var p = PersonById(id); if (p.Job == (int)Job.Ideas) return p; }
            return null;
        }

        /// <summary>After a rest or a course: back to the breakthrough that waited, or to Ideas.</summary>
        private void GoBack(Person p)
        {
            int back = p.Back;
            LeaveWork(p, false);
            var pr = back >= 0 ? ProjectNo(back) : null;
            string err;
            if (pr != null && pr.People.Count == 0) SetProjectTeam(pr.Id, new List<int> { p.Id }, out err);
        }

        /// <summary>Whoever works on something that is over or gone goes back to Ideas.</summary>
        private void BackFromNothing()
        {
            foreach (var p in S.People.All)
            {
                if (!p.Here) continue;
                var phone = p.Job == (int)Job.Phone ? ProductById(p.Target) : null;
                if (p.Job == (int)Job.Phone && (phone == null || phone.Stage != (int)ProductStage.Prototyping) || p.Job == (int)Job.Breakthrough && ProjectNo(p.Target) == null) LeaveWork(p, false);
            }
        }

        public bool SendToCourse(int personId, Skill skill, out string error)
        {
            Person p;
            if (!Free(personId, out p, out error)) return false;
            if (p.Skill[(int)skill] >= Defs.SkillMax) { error = FirstName(p) + " knows it all"; return false; }
            if (p.LastCourseYear == Year) { error = "One course a year"; return false; }
            double cost = CourseCost(p, skill);
            if (!CanSpend(cost)) { error = "Costs " + Money(cost); return false; }
            S.Cash -= cost; S.Week0.Payroll += cost;
            StartCourse(p, skill);
            return true;
        }

        private void StartCourse(Person p, Skill skill)
        {
            LeaveWork(p, true);
            p.Job = (int)Job.Course; p.CourseSkill = (int)skill; p.Until = S.Week + Defs.CourseWeeks; p.LastCourseYear = Year;
            Ticker(FirstName(p) + " goes to school: " + Defs.SkillNames[(int)skill], 0);
        }

        /// <summary>What a job would change, before the tap. target as in <see cref="SetJob"/>; for Phone the design, or -1.</summary>
        public JobPreview PreviewJob(int personId, Job job, int target)
        {
            var v = new JobPreview();
            var p = PersonById(personId);
            v.RpBefore = v.RpAfter = RpPerWeek();
            if (p == null) return v;
            double mine = IdeasPerWeek(p);
            v.RpAfter = v.RpBefore - mine + (job == Job.Ideas ? IdeasIf(p) : 0);
            string err;
            Person q;
            if (p.Here && !Free(personId, out q, out err)) { v.RpAfter = v.RpBefore; v.WeeksBefore = v.WeeksAfter = HeldWeeks(p); v.Line = err; return v; }
            if (job == Job.Rest || job == Job.Course)
            {
                var stand = Cover(p);   // somebody leaves their desk for it
                if (stand != null) v.RpAfter -= IdeasPerWeek(stand);
            }
            switch (job)
            {
                case Job.Ideas:
                {
                    v.Line = "+" + Num(IdeasIf(p), "0.0") + " points a week";
                    var alone = p.Job == (int)Job.Breakthrough ? ProjectNo(p.Target) : null;
                    if (alone != null && alone.People.Count == 1) v.Line += ". " + Lines.Gen((LineId)alone.Line, alone.Gen).Name + " waits";
                    break;
                }
                case Job.Rest: v.WeeksAfter = p.Energy >= 100 - 1e-9 ? 0 : RestWeeks(p); v.Line = v.WeeksAfter == 0 ? "Wide awake" : "Full of energy in " + Weeks(v.WeeksAfter); break;
                case Job.Course: v.WeeksAfter = Defs.CourseWeeks; v.Line = "+1 in " + Weeks(Defs.CourseWeeks); break;
                case Job.Phone:
                {
                    var d = DesignById(target);
                    if (d != null) { var b = PreviewBuild(d, new List<int> { personId }); v.WeeksBefore = b.WeeksBefore; v.WeeksAfter = b.WeeksAfter; }
                    else { v.WeeksBefore = BuildWeeksSaved(new List<int> { personId }); v.WeeksAfter = 0; }
                    int saves = v.WeeksBefore - v.WeeksAfter;
                    v.Line = saves > 0 ? Weeks(saves) + " sooner, and better" : "A better phone";
                    break;
                }
                default:
                {
                    var pr = target >= 0 ? ProjectNo(target) : OpenProject(p);
                    if (pr == null) { v.Line = S.Tech.Projects.Count > 0 ? "No free place" : "Start a breakthrough first"; break; }
                    var with = new Project { Id = pr.Id, Line = pr.Line, Gen = pr.Gen, StartWeek = pr.StartWeek, Work = pr.Work, Done = pr.Done, People = new List<int>(pr.People) };
                    v.WeeksBefore = WeeksLeft(with);
                    if (!with.People.Contains(p.Id) && with.People.Count < MostOnAJob) with.People.Add(p.Id);
                    v.WeeksAfter = WeeksLeft(with);
                    v.Line = "Ready in " + Weeks(v.WeeksAfter);
                    break;
                }
            }
            return v;
        }

        // ---------------------------------------------------------------- the bank: the only way in and out for research points

        /// <summary>The points earned by the last tick and since, one entry a head.</summary>
        public readonly List<RpDrop> Drops = new List<RpDrop>();

        public double Rp { get { return S.People.Rp; } }

        public void GainRp(double amount, RpSource source, int personId = -1)
        {
            if (!(amount > 0)) return;
            S.People.Rp += amount;
            if (source == RpSource.Refund) S.People.RpSpent -= amount; else S.People.RpEarned += amount;   // given back, not thought up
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
            double rate = RpPerWeek();
            return rate > 0 ? Math.Min(999, (amount - Rp) / rate) : 999;
        }

        // ---------------------------------------------------------------- used by the technology side

        /// <summary>
        /// Who should do this work, best first: people on Ideas, then those who rest. Nobody who builds, learns or invents
        /// already. Between equals the founder comes last.
        /// </summary>
        public List<int> SuggestTeam(LineId line, int count)
        {
            int skill = (int)Lines.SkillOf(line);
            return Pick(count, p => p.Skill[skill]);
        }

        /// <summary>Who could build the next phone: the makers of the last one who are free, or the best free person of each skill.</summary>
        public List<int> SuggestBuilders()
        {
            for (int i = S.Products.Count - 1; i >= 0; i--)
            {
                var d = S.Products[i].Design;
                if (S.Products[i].Owner >= 0 || d == null || d.Team == null || d.Team[0] + d.Team[1] + d.Team[2] <= 0) continue;
                var same = new List<int>();
                foreach (int id in d.Signed) { var p = PersonById(id); if (p != null && p.Here && same.Count < MostOnAJob && (p.Job == (int)Job.Ideas || p.Job == (int)Job.Rest)) same.Add(id); }
                if (same.Count > 0) return same;
                break;
            }
            var l = new List<int>();
            for (int s = 0; s < SkillCount; s++)
                foreach (int id in Pick(99, p => p.Skill[s])) if (!l.Contains(id)) { l.Add(id); break; }
            return l;
        }

        private List<int> Pick(int count, Func<Person, double> worth)
        {
            var all = new List<Person>();
            foreach (var p in S.People.All) if (p.Here && (p.Job == (int)Job.Ideas || p.Job == (int)Job.Rest)) all.Add(p);
            all.Sort((a, b) =>
            {
                if (a.Job != b.Job) return a.Job == (int)Job.Ideas ? -1 : 1;
                double x = worth(a) * EnergyFactor(a), y = worth(b) * EnergyFactor(b);
                if (x != y) return y.CompareTo(x);
                if (a.Id == 0 || b.Id == 0) return a.Id == b.Id ? 0 : a.Id == 0 ? 1 : -1;
                return a.Id.CompareTo(b.Id);
            });
            var l = new List<int>();
            foreach (var p in all) if (l.Count < count) l.Add(p.Id);
            return l;
        }

        /// <summary>Skill-weeks these people do in a week on a line: the matching skill, less when tired. Badges and talents are the technology side's.</summary>
        public double WorkPerWeek(List<int> people, LineId line)
        {
            double sum = 0;
            int skill = (int)Lines.SkillOf(line);
            if (people != null) foreach (int id in people) { var p = PersonById(id); if (p != null && p.Here) sum += p.Skill[skill] * EnergyFactor(p); }
            return sum;
        }

        /// <summary>The team's skills added up, by Skill.</summary>
        public double[] TeamPoints(List<int> people)
        {
            var sum = new double[SkillCount];
            if (people != null) foreach (int id in people) { var p = PersonById(id); if (p != null) for (int s = 0; s < SkillCount; s++) sum[s] += p.Skill[s]; }
            return sum;
        }

        /// <summary>Weeks a build gets shorter: 1 when the builders' best skills add up to 8, 2 at 16, and 1 more with a Night Owl among them.</summary>
        public int BuildWeeksSaved(List<int> people)
        {
            int sum = 0, owl = 0;
            if (people != null) foreach (int id in people) { var p = PersonById(id); if (p != null) { sum += BestValue(p); if (Has(p, Defs.TalentIndex("Night Owl"))) owl = 1; } }
            return (sum >= 16 ? 2 : sum >= 8 ? 1 : 0) + owl;
        }

        /// <summary>
        /// Puts people on a breakthrough or a phone. The caller has checked them; whoever is not here, or tied up elsewhere, is
        /// passed over. target: the project or product.
        /// </summary>
        internal void Occupy(List<int> people, Job job, int target)
        {
            if (people == null || job != Job.Breakthrough && job != Job.Phone) return;
            foreach (int id in new List<int>(people))
            {
                var p = PersonById(id);
                if (p == null || !p.Here || HeldWeeks(p) > 0) continue;
                foreach (var pr in S.Tech.Projects) if (job != Job.Breakthrough || pr.Id != target) pr.People.Remove(id);
                p.Job = (int)job; p.Target = target; p.Until = -1; p.Back = -1;
            }
        }

        /// <summary>The work is over, or its people change: everybody on it goes back to Ideas.</summary>
        internal void Release(Job job, int target)
        {
            // a breakthrough that ends in the week's work was finished; one that ends by a tap was stopped
            bool done = _ticking && job == Job.Breakthrough && ProjectNo(target) == null;
            foreach (var p in S.People.All)
            {
                if (!p.Here || p.Job != (int)job || p.Target != target) continue;
                if (done) p.Breakthroughs++;
                p.Job = (int)Job.Ideas; p.Target = -1; p.Until = -1;
            }
        }

        private bool _ticking;

        /// <summary>Product.Flags: its makers have it in their history.</summary>
        public const int FlagCredited = 1 << 4;

        /// <summary>A phone that went on sale goes into the history of everybody who signed it.</summary>
        private void CreditMakers()
        {
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.LaunchWeek < 0 || p.Review == null || (p.Flags & FlagCredited) != 0) continue;
                p.Flags |= FlagCredited;
                if (p.Design.Signed == null) continue;
                foreach (int id in p.Design.Signed)
                {
                    var who = PersonById(id);
                    if (who == null) continue;
                    who.PhonesMade++;
                    var best = ProductById(who.BestProductId);
                    if (best == null || best.Review == null || p.Review.R > best.Review.R) who.BestProductId = p.Id;
                }
            }
        }

        // ---------------------------------------------------------------- the 0.2.0 names (docs/DEPTH.md 8.5)

        /// <summary>S.Engineers and S.Skill are read-only copies for screens that still read them.</summary>
        private void MirrorTeam()
        {
            int n = 0; double best = 0;
            foreach (var p in S.People.All) if (p.Here) { n++; best += BestValue(p); }
            S.Engineers = Math.Max(0, n - 1);
            if (n > 0) S.Skill = best / n;
        }

        // ---------------------------------------------------------------- chapters

        /// <summary>Last year of each chapter.</summary>
        public static readonly int[] ChapterEnds = { 2002, 2006, 2012, 2018, 2026 };

        /// <summary>The chapter of this year, 1 to 5; stays 5 in free play after 2026.</summary>
        public int Chapter { get { return ChapterOf(Year); } }

        public static int ChapterOf(int year)
        {
            for (int i = 0; i < ChapterEnds.Length; i++) if (year <= ChapterEnds[i]) return i + 1;
            return ChapterEnds.Length;
        }

        public bool LastChapter { get { return Chapter == ChapterEnds.Length; } }
    }
}
