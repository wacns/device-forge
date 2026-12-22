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

        // ---------------------------------------------------------------- the 0.2.0 research verbs

        public int OpenTracks()
        {
            int n = 0;
            for (int t = 0; t < Defs.TrackCount; t++) if (NextTierAvailable((TrackId)t, out _)) n++;
            return Math.Max(1, n);
        }

        public double Surcharge(TrackId t)
        {
            double total = 0, mine = 0;
            foreach (var e in S.ResearchLog) if (S.Week - e.Week < 52) { total += e.Cash; if (e.Track == (int)t) mine += e.Cash; }
            if (total <= 0) return 1;
            return 1 + Math.Max(0, mine / total - 1.0 / OpenTracks());
        }

        public double ResearchCash(TrackId t, int tier)
        {
            var td = Defs.Tier(t, tier);
            return td == null ? 0 : td.Cash * Surcharge(t);
        }

        public bool InProgress(TrackId t)
        {
            foreach (var b in S.Bays) if (b.Track == (int)t) return true;
            return false;
        }

        /// <summary>Whether the next tier of a track can be started now, and if not, why.</summary>
        public bool NextTierAvailable(TrackId t, out string why)
        {
            why = null;
            int next = S.Tiers[(int)t] + 1;
            var td = Defs.Tier(t, next);
            if (td == null) { why = "Fully researched"; return false; }
            if (InProgress(t)) { why = "In progress"; return false; }
            if (td.Year > Year) { why = "Available " + td.Year; return false; }
            if (td.MasteryUnits > 0 && UnitsWithTier(t, next - 1) < td.MasteryUnits)
            { why = "Ship " + Units(td.MasteryUnits) + " units with " + Defs.Tier(t, next - 1).Name + " (" + Units(UnitsWithTier(t, next - 1)) + " so far)"; return false; }
            return true;
        }

        public bool StartResearch(TrackId t, out string error)
        {
            error = null;
            string why;
            if (!NextTierAvailable(t, out why)) { error = why; return false; }
            Bay free = null;
            foreach (var b in S.Bays) if (b.Track < 0) { free = b; break; }
            if (free == null) { error = "Every research bay is busy"; return false; }
            int next = S.Tiers[(int)t] + 1;
            double cash = ResearchCash(t, next);
            if (!CanSpend(cash)) { error = "Not enough cash (" + Money(cash) + ")"; return false; }
            S.Cash -= cash; S.Week0.Research += cash;
            S.ResearchLog.Add(new SpendEntry { Week = S.Week, Track = (int)t, Cash = cash });
            if (S.ResearchLog.Count > 200) S.ResearchLog.RemoveAt(0);
            free.Track = (int)t; free.Tier = next; free.RpDone = 0; free.CashPaid = cash; free.Priority = 1; free.WeekRp = 0;
            // RP kept from a cancelled project on this tier carries over (§6.2)
            for (int i = S.ShelvedRp.Count - 1; i >= 0; i--)
            {
                var sh = S.ShelvedRp[i];
                if (sh.Track != (int)t) continue;
                if (sh.Tier == next) free.RpDone = Math.Min(sh.Rp, Defs.Tier(t, next).Rp);
                S.ShelvedRp.RemoveAt(i);
            }
            return true;
        }

        /// <summary>
        /// Cancels a bay's project (§6.2): refunds 50% of its cash and keeps the RP earned, which a
        /// later restart of the same tier resumes from (see <see cref="ShelvedRp"/>).
        /// </summary>
        public void CancelResearch(int bayIndex)
        {
            if (bayIndex < 0 || bayIndex >= S.Bays.Count) return;
            var b = S.Bays[bayIndex];
            if (b.Track < 0) return;
            double refund = b.CashPaid * 0.5;
            S.Cash += refund; S.Week0.Research -= refund;
            if (b.RpDone > 0)
            {
                S.ShelvedRp.RemoveAll(x => x.Track == b.Track);
                S.ShelvedRp.Add(new ShelvedResearch { Track = b.Track, Tier = b.Tier, Rp = b.RpDone });
                Ticker("Research paused: " + Defs.Track((TrackId)b.Track).Name + " " + Defs.Tier((TrackId)b.Track, b.Tier).Name + " (" + b.RpDone.ToString("0") + " RP kept, " + Money(refund) + " refunded)", 0);
            }
            b.Track = -1; b.RpDone = 0; b.CashPaid = 0; b.WeekRp = 0;
        }

        /// <summary>RP kept from a cancelled project on this tier (0 if none). A restart resumes from it.</summary>
        public double ShelvedRp(TrackId t, int tier)
        {
            foreach (var sh in S.ShelvedRp) if (sh.Track == (int)t && sh.Tier == tier) return sh.Rp;
            return 0;
        }

        /// <summary>What cancelling a bay's project refunds now (50% of the cash paid).</summary>
        public double CancelRefund(int bayIndex)
        {
            return bayIndex >= 0 && bayIndex < S.Bays.Count && S.Bays[bayIndex].Track >= 0 ? S.Bays[bayIndex].CashPaid * 0.5 : 0;
        }

        public void SetBayPriority(int bayIndex, int priority)
        {
            if (bayIndex >= 0 && bayIndex < S.Bays.Count) S.Bays[bayIndex].Priority = Math.Max(0, Math.Min(2, priority));
        }

        // ---------------------------------------------------------------- shrinking a part

        public void PickMiniaturise(PartKind k)
        {
            if ((S.Flags & FlagMiniPickDue) == 0 || S.MiniPicks.Contains((int)k)) return;
            S.MiniPicks.Add((int)k);
            S.Flags &= ~FlagMiniPickDue;
            // every unlocked design on the bench takes the smaller part where it sits; shipped boards keep theirs
            int resized = 0;
            foreach (var d in S.Designs) if (d.Owner < 0 && !d.Locked && Bench.Miniaturise(d, k)) resized++;
            Ticker("Miniaturised: the " + Defs.Part(k).Name + " now takes less board space" + (resized > 0 ? " (" + resized + (resized == 1 ? " design" : " designs") + " on the bench updated)" : ""), 2);
        }

        /// <summary>Whether a miniaturise pick is waiting (Assembly t2 and t4, §6.3), and which parts can still be picked.</summary>
        public bool MiniPickDue { get { return (S.Flags & FlagMiniPickDue) != 0; } }

        public List<PartKind> MiniPickOptions()
        {
            var l = new List<PartKind>();
            foreach (var k in new[] { PartKind.Soc, PartKind.Radio, PartKind.Audio }) if (!S.MiniPicks.Contains((int)k)) l.Add(k);
            return l;
        }

        // ---------------------------------------------------------------- the 0.2.0 research week

        private void Research()
        {
            double pool = RpPerWeek() + S.RpPool;
            S.RpPool = 0;
            var active = new List<Bay>();
            foreach (var b in S.Bays) if (b.Track >= 0) active.Add(b);
            if (active.Count == 0) return;   // RP with no active bay is lost
            // gifts of research (cards) go straight into the first project, and wait when there is none
            if (S.RpBank > 0)
            {
                double room = Defs.Tier((TrackId)active[0].Track, active[0].Tier).Rp - active[0].RpDone, give = Math.Min(S.RpBank, Math.Max(0, room));
                active[0].RpDone += give; S.RpBank -= give;
            }
            double[] weights = { 0.2, 0.3, 0.5 };
            // up to three passes so excess from capped bays spills to the others
            for (int pass = 0; pass < 3 && pool > 1e-9; pass++)
            {
                double wsum = 0;
                var open = new List<Bay>();
                foreach (var b in active)
                {
                    var td = Defs.Tier((TrackId)b.Track, b.Tier);
                    double cap = td.Rp / 3.0;
                    if (b.RpDone < td.Rp && b.WeekRp < cap) { open.Add(b); wsum += weights[b.Priority]; }
                }
                if (open.Count == 0) break;
                double spent = 0;
                foreach (var b in open)
                {
                    var td = Defs.Tier((TrackId)b.Track, b.Tier);
                    double share = pool * weights[b.Priority] / wsum;
                    double room = Math.Min(td.Rp / 3.0 - b.WeekRp, td.Rp - b.RpDone);
                    double take = Math.Min(share, room);
                    b.RpDone += take; b.WeekRp += take; spent += take;
                }
                pool -= spent;
            }
            foreach (var b in active)
            {
                b.WeekRp = 0;
                var td = Defs.Tier((TrackId)b.Track, b.Tier);
                if (b.RpDone >= td.Rp - 1e-6) CompleteResearch(b);
            }
        }

        private void CompleteResearch(Bay b)
        {
            var t = (TrackId)b.Track;
            var td = Defs.Tier(t, b.Tier);
            S.Tiers[(int)t] = Math.Max(S.Tiers[(int)t], b.Tier);
            b.Track = -1; b.RpDone = 0; b.CashPaid = 0;
            Ticker("Research done: " + Defs.Track(t).Name + " " + td.Name + ". " + td.Effect, 2);
            Emit(EventKind.ResearchDone, Defs.Track(t).Name + " " + td.Name + " is ready: " + td.Effect, -1, (int)t * 16 + td.Tier);
            if (t == TrackId.Assembly && (td.Tier == 2 || td.Tier == 4)) S.Flags |= FlagMiniPickDue;
        }

        public const int FlagMiniPickDue = 1 << 0;
    }
}
