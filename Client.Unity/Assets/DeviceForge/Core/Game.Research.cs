using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // Research (docs/DEPTH.md 3.2 and 4): small upgrades and extras for points, breakthroughs for points, cash and people.
    public sealed partial class Game
    {
        /// <summary>People one breakthrough can take, and the fewest weeks it lasts.</summary>
        public const int ProjectPeople = 3, ProjectMinWeeks = 3;

        /// <summary>The technology side's week: work on breakthroughs, and news of what opens.</summary>
        private void ResearchWeek()
        {
            foreach (var p in new List<Project>(S.Tech.Projects))
            {
                p.People.RemoveAll(id => { var who = PersonById(id); return who == null || !who.Here; });
                p.Done += Pace(p.People, (LineId)p.Line);
                if (p.Done >= p.Work - 1e-6 && S.Week - p.StartWeek + 1 >= ProjectMinWeeks) CompleteBreakthrough(p);
            }
            // what the calendar opened this week, only when it is the next thing this company can invent
            for (int i = 0; i < Lines.Count && S.Week > 0; i++)
            {
                var g = Lines.Gen((LineId)i, BestGen((LineId)i) + 1);
                if (g == null || g.Week != S.Week) continue;
                Ticker("New idea: " + g.Name + " (" + Lines.Line(g.Line).Name + ") can be invented now", 0);
                Emit(EventKind.TierUnlocked, g.Name + " can be invented now", -1, TechKey(g.Line, g.Gen));
            }
            if (S.Week % Defs.WeeksPerYear == 0)
                for (int i = 0; i < Rating.MustHaves.Length; i++)
                {
                    var m = Rating.MustHaves[i];
                    if (m.Year != Year + 1) continue;
                    string text = "From " + m.Year + " shops expect: " + m.Name + " (" + BandsText(m.Bands) + ")";
                    Ticker(text, 0);
                    Emit(EventKind.MustHaveSoon, text, -1, i);
                }
        }

        /// <summary>The 0.2.0 track of a line; null for the new lines.</summary>
        private static TrackId? TrackOf(LineId line)
        {
            switch (line)
            {
                case LineId.Chip: return TrackId.Silicon;
                case LineId.Screen: return TrackId.Display;
                case LineId.Battery: return TrackId.Cells;
                case LineId.Network: return TrackId.Radio;
                case LineId.Body: return TrackId.Assembly;
                default: return null;
            }
        }

        /// <summary>S.Tiers is a read-only copy of the lines for screens that still read it (docs/DEPTH.md 8.5).</summary>
        private void CopyTiers()
        {
            for (int t = 0; t < S.Tiers.Length; t++)
            {
                var line = Defs.LineOf((TrackId)t);
                S.Tiers[t] = line == null ? 1 : BestGen(line.Value);
            }
        }

        /// <summary>The best generation the company owns; 0 = no camera yet.</summary>
        public int BestGen(LineId line) { return S.Tech.Gen[(int)line]; }

        /// <summary>Index into the arrays of TechState, and the Id of ResearchDone and TierUnlocked events: line * 16 + generation.</summary>
        public static int TechKey(LineId line, int gen) { return (int)line * 16 + gen; }

        // ---------------------------------------------------------------- what can be bought

        /// <summary>What the line offers now: Stronger, Leaner (Refine when both are full) and the next breakthrough.</summary>
        public List<Upgrade> Upgrades(LineId line, Design on)
        {
            var l = new List<Upgrade>();
            foreach (var u in new[] { Small(line, StepKind.Stronger, on), Small(line, StepKind.Leaner, on), Small(line, StepKind.Refine, on), Big(line, on) }) if (u != null) l.Add(u);
            return l;
        }

        private int StepsOwned(LineId line, int gen, StepKind kind)
        {
            var a = kind == StepKind.Stronger ? S.Tech.Strong : kind == StepKind.Leaner ? S.Tech.Lean : S.Tech.Refine;
            return a[TechKey(line, gen)];
        }

        /// <summary>
        /// The next small upgrade of a kind on the newest generation, or null when there is none to buy. With a design the
        /// numbers are those of that phone with the newest generation in it; with null they are the line's own.
        /// </summary>
        public Upgrade Small(LineId line, StepKind kind, Design on)
        {
            int gen = BestGen(line);
            if (gen < 1) return null;
            int strong = StepsOwned(line, gen, StepKind.Stronger), lean = StepsOwned(line, gen, StepKind.Leaner), refine = StepsOwned(line, gen, StepKind.Refine);
            if (kind == StepKind.Stronger && strong >= 2 || kind == StepKind.Leaner && lean >= 2) return null;
            var next = Lines.Gen(line, gen + 1);
            if (kind == StepKind.Refine && (strong < 2 || lean < 2 || refine >= 4 || next != null && next.Week <= S.Week)) return null;
            var u = new Upgrade
            {
                Key = "step:" + line + ":" + (int)kind, Line = line, Kind = kind, Title = kind.ToString(), Picture = Lines.Gen(line, gen).Picture,
                Rp = Math.Max(1, Math.Round(Lines.SmallRp(line, gen, strong + lean + refine, S.Week) * TalentPrice(line))),
            };
            if (on == null)
            {
                if (kind == StepKind.Stronger) { u.Before = Lines.Number(line, gen, strong); u.After = Lines.Number(line, gen, strong + 1); }
                else u.After = Lines.Line(line).LeanerText;
            }
            else
            {
                var a = With(on, line, gen);
                var b = a.Clone();
                (kind == StepKind.Stronger ? b.Strong : kind == StepKind.Leaner ? b.Lean : b.Refine)[(int)line]++;
                var ba = Evaluate(a); var bb = Evaluate(b);
                if (kind == StepKind.Stronger && line == LineId.Body) { u.Before = Lines.Number(line, gen, strong); u.After = Lines.Number(line, gen, strong + 1); }
                else if (kind == StepKind.Stronger) { u.Before = PhoneNumber(line, a, ba); u.After = PhoneNumber(line, b, bb); }
                else { u.Before = SavingNumber(line, kind, ba); u.After = SavingNumber(line, kind, bb); }
                Differences(u, a, ba, b, bb);
            }
            return Offered(u);
        }

        /// <summary>The next breakthrough of a line, also while its date is ahead; null after the last one.</summary>
        public Upgrade Big(LineId line, Design on)
        {
            int gen = BestGen(line);
            var g = Lines.Gen(line, gen + 1);
            if (g == null) return null;
            var u = new Upgrade { Key = "big:" + line, Line = line, Big = true, Title = g.Name, Picture = g.Picture, After = g.Number };
            if (gen > 0) { u.Before = Lines.Number(line, gen, StepsOwned(line, gen, StepKind.Stronger)); u.Replaces = StepsOwned(line, gen, StepKind.Stronger) + StepsOwned(line, gen, StepKind.Leaner); }
            u.Rp = BigPrice(line, gen + 1); u.Cash = Lines.BigCash(line, gen + 1, S.Week); u.Work = Lines.BigWork(line, gen + 1);
            if (g.Week > S.Week) u.OpensWeek = g.Week;
            if (on != null)
            {
                var b = With(on, line, gen + 1);
                b.Strong[(int)line] = b.Lean[(int)line] = b.Refine[(int)line] = 0;
                var ba = Evaluate(on); var bb = Evaluate(b);
                if (line != LineId.Body) { u.Before = PhoneNumber(line, on, ba); u.After = PhoneNumber(line, b, bb); }
                Differences(u, on, ba, b, bb);
            }
            return Offered(u);
        }

        /// <summary>Every extra still to be learned, in order of date.</summary>
        public List<Upgrade> ExtraOffers(Design on)
        {
            var l = new List<Upgrade>();
            var ba = on != null ? Evaluate(on) : null;
            foreach (var x in Lines.Extras)
            {
                if (S.Tech.Extras.Contains(x.Id)) continue;
                var u = new Upgrade { Key = "extra:" + x.Id, Line = LineId.Software, Extra = x.Id, Title = x.Name, Picture = x.Picture, After = x.Effect, Rp = Lines.ExtraRp(x.Id) };
                if (x.Week > S.Week) u.OpensWeek = x.Week;
                else if (on != null)
                {
                    var d = on.Clone();
                    if (x.Id == Lines.FlashId) d.Flash = true;
                    else if (x.Id == Lines.SealId) d.Seal = true;
                    else { d.Parts.Add(new Placement { Kind = (int)x.Kind, W = x.Cells, H = 1 }); if (!Bench.AutoArrange(d, Tech())) d = null; }
                    if (d != null) { var bb = Evaluate(d); if (bb.Legal) Differences(u, on, ba, d, bb); }
                }
                l.Add(Offered(u));
            }
            l.Sort((a, b) => Lines.Extra(a.Extra).Week.CompareTo(Lines.Extra(b.Extra).Week));
            return l;
        }

        /// <summary>A copy of a design with one line at a generation; a camera that was not there finds a place if it can.</summary>
        private Design With(Design on, LineId line, int gen)
        {
            var d = on.Clone();
            SetTier(d, line, gen);
            int key = TechKey(line, gen);
            d.Strong[(int)line] = S.Tech.Strong[key]; d.Lean[(int)line] = S.Tech.Lean[key]; d.Refine[(int)line] = S.Tech.Refine[key];
            if (line == LineId.Camera)
            {
                if (!Bench.Has(d, PartKind.Camera))
                {
                    var packed = d.Clone();
                    packed.Parts.Add(new Placement { Kind = (int)PartKind.Camera });
                    if (Bench.AutoArrange(packed, Tech())) d = packed;
                }
                else RefitCamera(d);
            }
            return d;
        }

        private void Differences(Upgrade u, Design a, BenchResult ba, Design b, BenchResult bb)
        {
            u.DCost = bb.UnitCost - ba.UnitCost; u.DHeat = bb.Heat - ba.Heat; u.DHours = bb.Hours - ba.Hours;
            u.DStars = Rating.Compute(RatingInputFor(b, bb, a.PlannedPrice, -1, -1)).R - Rating.Compute(RatingInputFor(a, ba, a.PlannedPrice, -1, -1)).R;
        }

        /// <summary>Price, date, cash and room, checked in the order a player can do something about.</summary>
        private Upgrade Offered(Upgrade u)
        {
            bool early = u.OpensWeek > S.Week;
            u.WeeksAway = Math.Max(WeeksUntilRp(u.Rp), early ? u.OpensWeek - S.Week : 0);
            if (early) u.Why = "Opens " + MonthOf(u.OpensWeek);
            else if (u.Big && ProjectOn(u.Line) != null) { u.Owned = false; u.Why = "Being invented"; }
            else if (Rp + 1e-9 < u.Rp) u.Why = "Needs " + Math.Ceiling(u.Rp - Rp).ToString("0") + " more points";
            else if (u.Big && S.Tech.Projects.Count >= ProjectCap) u.Why = "Your team is busy inventing";
            else if (u.Big && !CanSpend(u.Cash)) u.Why = "Costs " + Money(u.Cash);
            else u.CanBuy = true;
            return u;
        }

        private static string MonthOf(int week) { string s = DateString(week); return s.Substring(s.LastIndexOf('\u00b7') + 1).Trim(); }

        /// <summary>Battery Heart, Pixel Eye and Tidy Coder: 15% fewer points on their lines.</summary>
        private double TalentPrice(LineId line)
        {
            string t = line == LineId.Battery ? "Battery Heart" : line == LineId.Screen || line == LineId.Camera ? "Pixel Eye" : line == LineId.Software ? "Tidy Coder" : null;
            return t != null && HasTalent(t) ? 0.85 : 1;
        }

        private double BigPrice(LineId line, int gen) { return Math.Round(Lines.BigRp(line, gen, S.Week) * TalentPrice(line)); }

        private List<Upgrade> Everything()
        {
            var all = ExtraOffers(null);
            for (int i = 0; i < Lines.Count; i++) all.AddRange(Upgrades((LineId)i, null));
            return all;
        }

        /// <summary>The pinned goal, or the cheapest thing whose date has come; null when nothing is left.</summary>
        public Upgrade NextGoal()
        {
            Upgrade best = null;
            foreach (var u in Everything())
            {
                if (S.People.Pin.Length > 0 && u.Key == S.People.Pin) return u;
                if (u.Big && ProjectOn(u.Line) != null) continue;
                if (u.OpensWeek < 0 && (best == null || u.Rp < best.Rp)) best = u;
            }
            return best;
        }

        /// <summary>Keeps one goal in view; "" or null goes back to the cheapest.</summary>
        public void PinGoal(string key) { S.People.Pin = key ?? ""; }

        /// <summary>How many different things could be bought right now, each on its own.</summary>
        public int CanBuyCount()
        {
            int n = 0;
            foreach (var u in Everything()) if (u.CanBuy) n++;
            return n;
        }

        // ---------------------------------------------------------------- buying

        /// <summary>Buys Stronger, Leaner or Refine on the newest generation of a line. Open designs get it at once; phones on sale never change.</summary>
        public bool BuyStep(LineId line, StepKind kind, out string error)
        {
            var u = Small(line, kind, null);
            if (u == null) { error = "Nothing left to improve here"; return false; }
            if (!Pay(u, out error)) return false;
            int key = TechKey(line, BestGen(line));
            (kind == StepKind.Stronger ? S.Tech.Strong : kind == StepKind.Leaner ? S.Tech.Lean : S.Tech.Refine)[key]++;
            RefreshAll();
            return true;
        }

        public bool BuyExtra(int extraId, out string error)
        {
            var x = Lines.Extra(extraId);
            if (x == null) { error = "No such extra"; return false; }
            if (S.Tech.Extras.Contains(extraId)) { error = "You know this one"; return false; }
            foreach (var u in ExtraOffers(null))
            {
                if (u.Extra != extraId) continue;
                if (!Pay(u, out error)) return false;
                S.Tech.Extras.Add(extraId);
                Ticker(x.Name + " is ready for your next phone", 2);
                return true;
            }
            error = "No such extra";
            return false;
        }

        private bool Pay(Upgrade u, out string error)
        {
            error = u.CanBuy ? null : u.Why;
            if (!u.CanBuy) return false;
            if (!SpendRp(u.Rp)) { error = "Not enough points"; return false; }
            if (S.People.Pin == u.Key) S.People.Pin = "";
            return true;
        }

        private Project ProjectOn(LineId line)
        {
            foreach (var p in S.Tech.Projects) if (p.Line == (int)line) return p;
            return null;
        }

        private Project ProjectById(int id)
        {
            foreach (var p in S.Tech.Projects) if (p.Id == id) return p;
            return null;
        }

        /// <summary>Whether these people can start work: 1 to most of them, all here and none tied up elsewhere. project: the one they may already be on.</summary>
        private bool CanWork(List<int> people, int least, int project, out string error)
        {
            error = null;
            int n = people == null ? 0 : people.Count;
            if (n < least) { error = "Somebody has to do it"; return false; }
            if (n > ProjectPeople) { error = "Three people at most"; return false; }
            for (int i = 0; i < n; i++)
            {
                var p = PersonById(people[i]);
                if (p == null || !p.Here || people.IndexOf(people[i]) != i) { error = "No such person"; return false; }
                if (p.Job == (int)Job.Phone) { error = p.Name + " is building a phone"; return false; }
                if (p.Job == (int)Job.Course) { error = p.Name + " is on a course"; return false; }
                if (p.Job == (int)Job.Breakthrough && p.Target != project) { error = p.Name + " is busy inventing"; return false; }
            }
            return true;
        }

        /// <summary>Starts the next breakthrough of a line with 1 to 3 people. Points and cash are paid now.</summary>
        public bool StartBreakthrough(LineId line, List<int> people, out string error)
        {
            var u = Big(line, null);
            if (u == null) { error = "Everything is invented here"; return false; }
            if (!u.CanBuy) { error = u.Why; return false; }
            if (!CanWork(people, 1, -1, out error)) return false;
            if (!Pay(u, out error)) return false;
            S.Cash -= u.Cash; S.Week0.Research += u.Cash;
            var track = TrackOf(line);
            S.ResearchLog.Add(new SpendEntry { Week = S.Week, Track = track.HasValue ? (int)track.Value : -1, Cash = u.Cash });
            if (S.ResearchLog.Count > 200) S.ResearchLog.RemoveAt(0);
            var p = new Project { Id = S.NextId++, Line = (int)line, Gen = BestGen(line) + 1, StartWeek = S.Week, Work = u.Work, RpPaid = u.Rp, CashPaid = u.Cash, People = new List<int>(people) };
            S.Tech.Projects.Add(p);
            Occupy(p.People, Job.Breakthrough, p.Id);
            Ticker("Started: " + u.Title + " (" + WeeksLeft(p) + " weeks)", 0);
            return true;
        }

        /// <summary>What cancelling gives back in cash: half. The points come back whole.</summary>
        public double CancelRefundOf(Project p) { return p == null ? 0 : p.CashPaid * 0.5; }

        public bool CancelBreakthrough(int projectId)
        {
            var p = ProjectById(projectId);
            if (p == null) return false;
            double cash = CancelRefundOf(p);
            S.Tech.Projects.Remove(p);
            S.Cash += cash; S.Week0.Research -= cash;
            GainRp(p.RpPaid, RpSource.Refund);
            Release(Job.Breakthrough, p.Id);
            Ticker("Stopped: " + Lines.Gen((LineId)p.Line, p.Gen).Name + " (" + p.RpPaid.ToString("0") + " points and " + Money(cash) + " back)", 0);
            return true;
        }

        /// <summary>
        /// Changes who works on a breakthrough, at any time; an empty list pauses it. The project's own list says who is on it:
        /// SetJob to and from a breakthrough must come through here.
        /// </summary>
        public bool SetProjectTeam(int projectId, List<int> people, out string error)
        {
            var p = ProjectById(projectId);
            if (p == null) { error = "No such breakthrough"; return false; }
            if (!CanWork(people, 0, projectId, out error)) return false;
            Release(Job.Breakthrough, p.Id);
            p.People = people == null ? new List<int>() : new List<int>(people);
            Occupy(p.People, Job.Breakthrough, p.Id);
            return true;
        }

        /// <summary>Skill-weeks done in a week: the people's work, and 10% less to do with a Chief and with a Finisher on it.</summary>
        private double Pace(List<int> people, LineId line)
        {
            double w = WorkPerWeek(people, line);
            if (LeadIn(0) != null) w /= 0.9;
            int finisher = Defs.TalentIndex("Finisher");
            if (people != null)
                foreach (int id in people)
                {
                    var p = PersonById(id);
                    if (p != null && (p.Talent == finisher || p.Talent2 == finisher)) { w /= 0.9; break; }
                }
            return w;
        }

        /// <summary>Weeks a project still needs with the people on it; 999 with nobody.</summary>
        public int WeeksLeft(Project p) { return p == null ? 0 : WeeksOf(p.Work - p.Done, Pace(p.People, (LineId)p.Line), Math.Max(1, ProjectMinWeeks - (S.Week - p.StartWeek))); }

        /// <summary>Weeks the line's next breakthrough would take these people, at least 3; 0 when there is none.</summary>
        public int WeeksFor(LineId line, List<int> people)
        {
            int next = BestGen(line) + 1;
            return Lines.Gen(line, next) == null ? 0 : WeeksOf(Lines.BigWork(line, next), Pace(people, line), ProjectMinWeeks);
        }

        private static int WeeksOf(double work, double perWeek, int least)
        {
            return perWeek <= 0 ? 999 : Math.Min(999, Math.Max(least, (int)Math.Ceiling(work / perWeek - 1e-9)));
        }

        /// <summary>Breakthroughs at once, by building.</summary>
        public int ProjectCap { get { return Facility.Projects; } }

        /// <summary>Phones being built at once, by building.</summary>
        public int PhoneCap { get { return Facility.Phones; } }

        private void CompleteBreakthrough(Project p)
        {
            var line = (LineId)p.Line;
            var g = Lines.Gen(line, p.Gen);
            S.Tech.Projects.Remove(p);
            S.Tech.Gen[p.Line] = Math.Max(S.Tech.Gen[p.Line], p.Gen);
            if (line == LineId.Body && p.Gen >= 2 && Array.IndexOf(ShrinkAt, p.Gen) >= 0 && MiniPickOptions().Count > 0) S.Flags |= FlagMiniPickDue;
            Release(Job.Breakthrough, p.Id);
            CopyTiers();
            RefreshAll();
            Ticker("Invented: " + g.Name + ". " + Lines.Line(line).Name + " " + g.Number + (g.News.Length > 0 ? ", " + g.News : ""), 2);
            Emit(EventKind.ResearchDone, g.Name + " is ready: " + g.Number, -1, TechKey(line, p.Gen));
        }

        // ---------------------------------------------------------------- the 0.2.0 names (docs/DEPTH.md 8.5)

        public double Surcharge(TrackId t) { return 1; }

        /// <summary>Old tracks with something to start now, at least 1.</summary>
        public int OpenTracks()
        {
            int n = 0;
            string why;
            for (int t = 0; t < Defs.TrackCount; t++) if (NextTierAvailable((TrackId)t, out why)) n++;
            return Math.Max(1, n);
        }

        /// <summary>Cash of a generation today.</summary>
        public double ResearchCash(TrackId t, int tier)
        {
            var line = Defs.LineOf(t);
            return line == null ? 0 : Lines.BigCash(line.Value, tier, S.Week);
        }

        public bool InProgress(TrackId t) { var line = Defs.LineOf(t); return line != null && ProjectOn(line.Value) != null; }

        /// <summary>Whether the next generation of a track's line can be started as far as dates go, and if not, why.</summary>
        public bool NextTierAvailable(TrackId t, out string why)
        {
            var line = Defs.LineOf(t);
            var g = line == null ? null : Lines.Gen(line.Value, BestGen(line.Value) + 1);
            why = g == null ? "Fully researched" : InProgress(t) ? "In progress" : g.Week > S.Week ? "Available " + MonthOf(g.Week) : null;
            return why == null;
        }

        /// <summary>StartBreakthrough with the best free person.</summary>
        public bool StartResearch(TrackId t, out string error)
        {
            var line = Defs.LineOf(t);
            if (line == null) { error = "Fully researched"; return false; }
            return StartBreakthrough(line.Value, SuggestTeam(line.Value, 1), out error);
        }

        /// <summary>Cancels the project shown in a bay's place.</summary>
        public void CancelResearch(int index) { if (index >= 0 && index < S.Tech.Projects.Count) CancelBreakthrough(S.Tech.Projects[index].Id); }
        public double CancelRefund(int index) { return index >= 0 && index < S.Tech.Projects.Count ? CancelRefundOf(S.Tech.Projects[index]) : 0; }
        /// <summary>Always 0: cancelled points go back to the bank.</summary>
        public double ShelvedRp(TrackId t, int tier) { return 0; }
        public void SetBayPriority(int bayIndex, int priority) { }

        // ---------------------------------------------------------------- shrinking a part

        private static readonly int[] ShrinkAt = { 2, 4, 7 };   // Body generations that make one part smaller

        public void PickMiniaturise(PartKind k)
        {
            if (!MiniPickDue || !MiniPickOptions().Contains(k)) return;
            S.MiniPicks.Add((int)k);
            S.Flags &= ~FlagMiniPickDue;
            // every unlocked design on the bench takes the smaller part where it sits; shipped boards keep theirs
            int resized = 0;
            foreach (var d in S.Designs) if (d.Owner < 0 && !d.Locked && Bench.Miniaturise(d, k)) resized++;
            Ticker("Miniaturised: the " + Defs.Part(k).Name + " now takes less board space" + (resized > 0 ? " (" + resized + (resized == 1 ? " design" : " designs") + " on the bench updated)" : ""), 2);
        }

        /// <summary>Whether the player may shrink a part now (one comes with Body 2, 4 and 7).</summary>
        public bool MiniPickDue
        {
            get
            {
                if ((S.Flags & FlagMiniPickDue) != 0) return true;
                int earned = 0;
                foreach (int g in ShrinkAt) if (BestGen(LineId.Body) >= g) earned++;
                return S.MiniPicks.Count < earned && MiniPickOptions().Count > 0;   // two could come before one was used
            }
        }

        public List<PartKind> MiniPickOptions()
        {
            var l = new List<PartKind>();
            foreach (var k in new[] { PartKind.Soc, PartKind.Radio, PartKind.Audio }) if (!S.MiniPicks.Contains((int)k)) l.Add(k);
            return l;
        }

        public const int FlagMiniPickDue = 1 << 0;
    }
}
