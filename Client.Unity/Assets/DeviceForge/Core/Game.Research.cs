using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // STUBS (docs/DEPTH.md 8.3): the lists show real names, dates and prices; buying refuses with NotYet, and the
    // effects on a design (D fields, After of Leaner) are still 0 or "". The 0.2.0 research below still runs the game.
    public sealed partial class Game
    {
        /// <summary>The technology side's week: breakthroughs under way. STUB: the 0.2.0 bays.</summary>
        private void ResearchWeek()
        {
            Research();
            for (int i = 0; i < Lines.Count; i++) S.Tech.Gen[i] = BestGen((LineId)i);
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

        /// <summary>The best generation the company owns; 0 = no camera yet. STUB: also follows S.Tiers.</summary>
        public int BestGen(LineId line)
        {
            var t = TrackOf(line);
            int g = S.Tech.Gen[(int)line];
            return t == null ? g : Math.Min(Lines.Line(line).Gens, Math.Max(g, S.Tiers[(int)t.Value]));
        }

        private static int TechKey(LineId line, int gen) { return (int)line * 16 + gen; }

        /// <summary>What the line offers now: Stronger, Leaner (Refine when both are full) and the next breakthrough.</summary>
        public List<Upgrade> Upgrades(LineId line, Design on)
        {
            var l = new List<Upgrade>();
            foreach (var u in new[] { Small(line, StepKind.Stronger, on), Small(line, StepKind.Leaner, on), Small(line, StepKind.Refine, on), Big(line, on) }) if (u != null) l.Add(u);
            return l;
        }

        /// <summary>The next small upgrade of a kind, or null when there is none to buy.</summary>
        public Upgrade Small(LineId line, StepKind kind, Design on)
        {
            int gen = BestGen(line);
            if (gen < 1) return null;
            int key = TechKey(line, gen), strong = S.Tech.Strong[key], lean = S.Tech.Lean[key], refine = S.Tech.Refine[key];
            bool full = strong >= 2 && lean >= 2;
            if (kind == StepKind.Stronger && strong >= 2 || kind == StepKind.Leaner && lean >= 2) return null;
            if (kind == StepKind.Refine && (!full || refine >= 4 || gen < Lines.Line(line).Gens && Lines.Gen(line, gen + 1).Week <= S.Week)) return null;
            var u = new Upgrade { Key = "step:" + line + ":" + (int)kind, Line = line, Kind = kind, Title = kind.ToString(), Picture = Lines.Gen(line, gen).Picture };
            u.Before = Lines.Number(line, gen, strong);
            if (kind == StepKind.Stronger) u.After = Lines.Number(line, gen, strong + 1);
            u.Rp = Lines.SmallRp(line, gen, strong + lean + refine, S.Week);
            return Offered(u);
        }

        /// <summary>The next breakthrough of a line, also while its date is ahead; null after the last one.</summary>
        public Upgrade Big(LineId line, Design on)
        {
            int gen = BestGen(line);
            var g = Lines.Gen(line, gen + 1);
            if (g == null) return null;
            int key = TechKey(line, gen);
            var u = new Upgrade { Key = "big:" + line, Line = line, Big = true, Title = g.Name, Picture = g.Picture, After = g.Number };
            if (gen > 0) { u.Before = Lines.Number(line, gen, S.Tech.Strong[key]); u.Replaces = S.Tech.Strong[key] + S.Tech.Lean[key]; }
            u.Rp = Lines.BigRp(line, gen + 1, S.Week); u.Cash = Lines.BigCash(line, gen + 1, S.Week); u.Work = Lines.BigWork(line, gen + 1);
            if (g.Week > S.Week) u.OpensWeek = g.Week;
            return Offered(u);
        }

        /// <summary>Every extra still to be learned, in order of date.</summary>
        public List<Upgrade> ExtraOffers(Design on)
        {
            var l = new List<Upgrade>();
            foreach (var x in Lines.Extras)
            {
                if (S.Tech.Extras.Contains(x.Id)) continue;
                var u = new Upgrade { Key = "extra:" + x.Id, Line = LineId.Software, Extra = x.Id, Title = x.Name, Picture = x.Picture, After = x.Effect, Rp = Lines.ExtraRp(x.Id) };
                if (x.Week > S.Week) u.OpensWeek = x.Week;
                l.Add(Offered(u));
            }
            l.Sort((a, b) => Lines.Extra(a.Extra).Week.CompareTo(Lines.Extra(b.Extra).Week));
            return l;
        }

        private Upgrade Offered(Upgrade u)
        {
            u.WeeksAway = Math.Max(WeeksUntilRp(u.Rp), u.OpensWeek > S.Week ? u.OpensWeek - S.Week : 0);
            u.Why = u.OpensWeek > S.Week ? "Opens " + DateString(u.OpensWeek) : NotYet;   // STUB: nothing can be bought yet
            return u;
        }

        /// <summary>The pinned goal, or the cheapest thing whose date has come; null when nothing is left.</summary>
        public Upgrade NextGoal()
        {
            Upgrade best = null;
            var all = ExtraOffers(null);
            for (int i = 0; i < Lines.Count; i++) all.AddRange(Upgrades((LineId)i, null));
            foreach (var u in all)
            {
                if (S.People.Pin.Length > 0 && u.Key == S.People.Pin) return u;
                if (u.OpensWeek < 0 && (best == null || u.Rp < best.Rp)) best = u;
            }
            return best;
        }

        /// <summary>Keeps one goal in view; "" or null goes back to the cheapest.</summary>
        public void PinGoal(string key) { S.People.Pin = key ?? ""; }

        public int CanBuyCount() { return 0; }

        public bool BuyStep(LineId line, StepKind kind, out string error) { error = NotYet; return false; }
        public bool BuyExtra(int extraId, out string error) { error = NotYet; return false; }
        public bool StartBreakthrough(LineId line, List<int> people, out string error) { error = NotYet; return false; }
        public bool CancelBreakthrough(int projectId) { return false; }
        public bool SetProjectTeam(int projectId, List<int> people, out string error) { error = NotYet; return false; }

        /// <summary>Weeks a project still needs with the people on it; 999 with nobody.</summary>
        public int WeeksLeft(Project p) { return p == null ? 0 : WeeksOf(p.Work - p.Done, WorkPerWeek(p.People, (LineId)p.Line), 1); }

        /// <summary>Weeks the line's next breakthrough would take these people, at least 3; 0 when there is none.</summary>
        public int WeeksFor(LineId line, List<int> people)
        {
            int next = BestGen(line) + 1;
            return Lines.Gen(line, next) == null ? 0 : WeeksOf(Lines.BigWork(line, next), WorkPerWeek(people, line), 3);
        }

        private static int WeeksOf(double work, double perWeek, int least)
        {
            return perWeek <= 0 ? 999 : Math.Min(999, Math.Max(least, (int)Math.Ceiling(work / perWeek - 1e-9)));
        }

        /// <summary>Breakthroughs at once, by building.</summary>
        public int ProjectCap { get { return Facility.Projects; } }

        /// <summary>Phones being built at once, by building. STUB: StartPrototype does not enforce it yet.</summary>
        public int PhoneCap { get { return Facility.Phones; } }
    }
}
