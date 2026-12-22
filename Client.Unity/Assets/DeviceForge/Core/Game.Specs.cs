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
    }
}
