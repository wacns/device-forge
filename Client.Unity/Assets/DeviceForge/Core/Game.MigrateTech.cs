using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>Fills what a save may miss, on every load: technology and every design.</summary>
        private void RepairTech()
        {
            if (S.Tech == null) S.Tech = new TechState();
            var t = S.Tech;
            int n = Lines.Count * 16;
            if (t.Gen == null || t.Gen.Length != Lines.Count) t.Gen = new TechState().Gen;
            if (t.Strong == null) t.Strong = new int[n]; else if (t.Strong.Length != n) Array.Resize(ref t.Strong, n);
            if (t.Lean == null) t.Lean = new int[n]; else if (t.Lean.Length != n) Array.Resize(ref t.Lean, n);
            if (t.Refine == null) t.Refine = new int[n]; else if (t.Refine.Length != n) Array.Resize(ref t.Refine, n);
            if (t.Units == null) t.Units = new long[n]; else if (t.Units.Length != n) Array.Resize(ref t.Units, n);
            if (t.Extras == null) t.Extras = new List<int>();
            if (t.Projects == null) t.Projects = new List<Project>();
            t.Projects.RemoveAll(p => p == null);
            foreach (var p in t.Projects) if (p.People == null) p.People = new List<int>();
            if (t.Shipped == null) t.Shipped = new List<int>();
            foreach (var d in S.Designs) d.Repair();
            foreach (var p in S.Products) if (p.Design != null) p.Design.Repair();
        }

        /// <summary>
        /// Save 4 to 5, technology side (docs/DEPTH.md 8.6). The old fields are read and left as they are.
        /// To do with the real rules: a running project becomes a Project (until then its bay goes on).
        /// </summary>
        private void MigrateTech()
        {
            var t = S.Tech;
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                var track = TrackOf(line);
                if (track == null) continue;
                int from = (int)track.Value;
                t.Gen[i] = Math.Max(1, Math.Min(Lines.Line(line).Gens, S.Tiers[from]));
                for (int g = 1; g <= Lines.Line(line).Gens && g < 16; g++)
                {
                    t.Units[TechKey(line, g)] = S.TierUnits[from * 16 + g];
                    if (S.WorldShipped.Contains(from * 16 + g) && !t.Shipped.Contains(TechKey(line, g))) t.Shipped.Add(TechKey(line, g));
                }
            }
            // what was inside the old chip
            int chip = S.Tiers[(int)TrackId.Silicon];
            foreach (var line in new[] { LineId.Memory, LineId.Storage })
            {
                int g = InsideChip(line, chip, S.Week);
                t.Gen[(int)line] = g;
                if (chip > g) t.Strong[TechKey(line, g)] = 2;
            }
            t.Gen[(int)LineId.Software] = Lines.Frontier(LineId.Software, S.Week - 52);
            // the Process track is gone: each tier made the chip leaner, and its points come back
            int process = S.Tiers[(int)TrackId.Process];
            t.Lean[TechKey(LineId.Chip, t.Gen[(int)LineId.Chip])] = Math.Min(2, Math.Max(0, process - 1));
            for (int p = 2; p <= process; p++) { var td = Defs.Tier(TrackId.Process, p); if (td != null) S.People.Rp += td.Rp; }

            foreach (var d in S.Designs) { MigrateDesign(d, S.Week); Refresh(d); }
            foreach (var p in S.Products) if (p.Design != null) MigrateDesign(p.Design, p.LaunchWeek >= 0 || p.CreatedWeek < 0 ? p.LaunchWeek : S.Week);
        }

        /// <summary>The generation of memory or storage an old chip tier stood for: the newest of that week, at most the tier itself.</summary>
        private static int InsideChip(LineId line, int chip, int week) { return Math.Max(1, Math.Min(chip, Lines.Frontier(line, week))); }

        private static void MigrateDesign(Design d, int week)
        {
            d.MemoryTier = InsideChip(LineId.Memory, d.SocTier, week);
            d.StorageTier = InsideChip(LineId.Storage, d.SocTier, week);
            if (d.SocTier > d.MemoryTier) d.Strong[(int)LineId.Memory] = 2;
            if (d.SocTier > d.StorageTier) d.Strong[(int)LineId.Storage] = 2;
            d.SoftwareTier = Lines.Frontier(LineId.Software, week - 52);
            d.Repair();
        }
    }
}
