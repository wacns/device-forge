using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // STUBS (docs/DEPTH.md 8.3): a design can hold the new generations, but Bench.Evaluate does not read them yet.
    public sealed partial class Game
    {
        /// <summary>One row a line. STUB: the line's own number; cost, heat, power and must-haves are still 0 and false.</summary>
        public List<SpecRow> SpecSheet(Design d, Design before)
        {
            var rows = new List<SpecRow>();
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                int g = d.Gen(line), best = BestGen(line);
                var def = Lines.Gen(line, g);
                var r = new SpecRow { Line = line, Name = Lines.Line(line).Name, Icon = Lines.Line(line).Icon, Picture = def != null ? def.Picture : "", Gen = g, BestGen = best, Now = Lines.Number(line, g, d.Strong[i]) };
                if (before != null) { r.Before = Lines.Number(line, before.Gen(line), before.Strong[i]); r.Change = g.CompareTo(before.Gen(line)); }
                if (best > g) r.Next = Lines.Number(line, best, S.Tech.Strong[TechKey(line, best)]);
                r.Best = Small(line, StepKind.Stronger, d) ?? Small(line, StepKind.Leaner, d) ?? Big(line, d);
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>The phone a design follows, to compare with; null when it follows none.</summary>
        public Design BeforeOf(Design d)
        {
            if (d == null || d.PredecessorId < 0) return null;
            var p = ProductById(d.PredecessorId);
            return p != null ? p.Design : DesignById(d.PredecessorId);
        }

        /// <summary>Puts an owned generation into an unlocked design, with the small upgrades it had.</summary>
        public bool SetGen(Design d, LineId line, int gen, out string error)
        {
            error = null;
            if (d == null || d.Locked) { error = "This phone is already built"; return false; }
            if (gen > BestGen(line) || gen < (line == LineId.Camera ? 0 : 1)) { error = "Not invented yet"; return false; }
            switch (line)
            {
                case LineId.Chip: d.SocTier = gen; break;
                case LineId.Memory: d.MemoryTier = gen; break;
                case LineId.Storage: d.StorageTier = gen; break;
                case LineId.Screen: d.DisplayTier = gen; break;
                case LineId.Camera: d.CameraTier = gen; break;
                case LineId.Battery: d.CellsTier = gen; break;
                case LineId.Network: d.RadioTier = gen; break;
                case LineId.Software: d.SoftwareTier = gen; break;
                default: d.BodyTier = gen; break;
            }
            d.Repair();
            Refresh(d);
            return true;
        }

        /// <summary>Changes the input of an unlocked design. STUB: the three keypad shapes only.</summary>
        public bool SetShape(Design d, InputKind shape, out string error)
        {
            error = null;
            if (d == null || d.Locked) { error = "This phone is already built"; return false; }
            if ((int)shape > 2) { error = NotYet; return false; }
            if (BestGen(LineId.Body) < Design.BodyFor((int)shape)) { error = "Needs " + Lines.Gen(LineId.Body, Design.BodyFor((int)shape)).Name; return false; }
            d.Input = (int)shape;
            d.Repair();
            Refresh(d);
            return true;
        }

        /// <summary>Copies today's small upgrades into an unlocked player design. Phones already built never change.</summary>
        public void Refresh(Design d)
        {
            if (d == null || d.Locked || d.Owner >= 0) return;
            for (int i = 0; i < Lines.Count; i++)
            {
                int key = TechKey((LineId)i, Math.Max(0, Math.Min(15, d.Gen((LineId)i))));
                d.Strong[i] = S.Tech.Strong[key]; d.Lean[i] = S.Tech.Lean[key]; d.Refine[i] = S.Tech.Refine[key];
            }
        }

        /// <summary>Fits Flash (5) or Splash seal (10); the other extras are placed on the board. STUB: refuses.</summary>
        public bool FitExtra(Design d, int extraId, bool on, out string error) { error = NotYet; return false; }

        /// <summary>Starts a prototype with the people who build it. STUB: the team is not used.</summary>
        public Product StartPrototype(int designId, List<int> team, out string error) { return StartPrototype(designId, out error); }

        /// <summary>What these builders would change: weeks and points a week. STUB: the build time without anybody.</summary>
        public JobPreview PreviewBuild(Design d, List<int> team)
        {
            int weeks = d != null ? PrototypeWeeks(d) : 0;
            return new JobPreview { WeeksBefore = weeks, WeeksAfter = weeks };
        }

        // ---------------------------------------------------------------- what the company and the rivals can build

        public TechContext Tech()
        {
            var tc = TechContext.Basic(Year);
            tc.ProcessTier = S.Tiers[(int)TrackId.Process];
            tc.AssemblyTier = S.Tiers[(int)TrackId.Assembly];
            tc.Mastery = new int[6];
            for (int t = 0; t < 6; t++) tc.Mastery[t] = MasteryLevel((TrackId)t);
            tc.MiniPicks = S.MiniPicks;
            var ce = LeadIn(0);
            tc.AxisBonus = ce != null ? 0.01 * (ce.Skill / 2) : 0;
            // lead traits (§11.1)
            if (HasTrait("Thermal Whisperer")) tc.CoolingBonus = 0.08;
            tc.Packer = HasTrait("Packer");
            foreach (var l in S.Leads) if (l.Trait == "Frugal") { tc.FrugalTrack = FrugalFamily(l); break; }
            return tc;
        }

        /// <summary>A rival's tech: the world frontier at (now − lag), no mastery (§7.5).</summary>
        public TechContext RivalTech(int rival, int week)
        {
            var def = Defs.Rivals[rival];
            int y = Market.YearOf(Math.Max(0, week));
            var tc = TechContext.Basic(y);
            tc.ProcessTier = Frontier(TrackId.Process, week - (int)(def.LagYears * 52));
            tc.AssemblyTier = Frontier(TrackId.Assembly, week - (int)(def.LagYears * 52));
            return tc;
        }

        /// <summary>The highest tier whose date gate has passed at the given week.</summary>
        public static int Frontier(TrackId t, int week)
        {
            if (week < 0) return 1;   // before Jan 2000 only tier 1 exists (a lagged rival sees the world as it was)
            int y = Market.YearOf(week);
            int best = 1;
            foreach (var td in Defs.TiersOf(t)) if (td.Year <= y) best = Math.Max(best, td.Tier);
            return best;
        }

        public BenchResult Evaluate(Design d) { return Bench.Evaluate(d, d.Owner >= 0 ? RivalTech(d.Owner, S.Week) : Tech()); }

        // ---------------------------------------------------------------- mastery and tiers

        public long UnitsWithTier(TrackId t, int tier) { return tier >= 0 && tier < 16 ? S.TierUnits[(int)t * 16 + tier] : 0; }
        public int MasteryLevel(TrackId t)
        {
            int top = S.Tiers[(int)t];
            long units = UnitsWithTier(t, top) + (top > 1 ? UnitsWithTier(t, top - 1) : 0);
            long[] th = { 20_000, 80_000, 250_000, 750_000, 2_000_000 };
            int lvl = 0;
            foreach (var x in th) if (units >= x) lvl++;
            return lvl;
        }

        /// <summary>The tier of each track a design uses (part tracks from the design, company tracks from the company).</summary>
        public int[] TiersUsed(Design d, bool player)
        {
            var t = new int[6];
            t[(int)TrackId.Silicon] = d.SocTier;
            t[(int)TrackId.Radio] = d.RadioTier;
            t[(int)TrackId.Display] = d.DisplayTier;
            t[(int)TrackId.Cells] = d.CellsTier;
            if (player)
            {
                t[(int)TrackId.Process] = S.Tiers[(int)TrackId.Process];
                t[(int)TrackId.Assembly] = S.Tiers[(int)TrackId.Assembly];
            }
            else
            {
                t[(int)TrackId.Process] = Frontier(TrackId.Process, S.Week - (int)(Defs.Rivals[d.Owner].LagYears * 52));
                t[(int)TrackId.Assembly] = Frontier(TrackId.Assembly, S.Week - (int)(Defs.Rivals[d.Owner].LagYears * 52));
            }
            return t;
        }
    }
}
