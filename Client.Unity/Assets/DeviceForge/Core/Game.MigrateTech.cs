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
            if (t.Notices == null) t.Notices = new List<ShopNotice>();
            t.Notices.RemoveAll(n => n == null);
            foreach (var d in S.Designs) d.Repair();
            foreach (var p in S.Products) if (p.Design != null) p.Design.Repair();
            if (S.SaveVersion >= 5) CopyTiers();
        }

        /// <summary>
        /// Save 4 to 5, technology side (docs/DEPTH.md 8.6). The old fields are read and left as they are.
        /// A running project goes on with the same share done. It has nobody on it: MigratePeople, which comes next, gives it one.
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
                for (int c = 1; c < 16; c++) t.Units[TechKey(line, g)] += S.TierUnits[(int)TrackId.Silicon * 16 + c];   // the company knows them as well as the chip
            }
            t.Gen[(int)LineId.Software] = Lines.Frontier(LineId.Software, S.Week - 52);
            // the Process track is gone: each tier made the chip leaner, and its points come back
            int process = S.Tiers[(int)TrackId.Process];
            t.Lean[TechKey(LineId.Chip, t.Gen[(int)LineId.Chip])] = Math.Min(2, Math.Max(0, process - 1));
            for (int p = 2; p <= process; p++) S.People.Rp += ProcessPoints(p);

            int assembly = S.Tiers[(int)TrackId.Assembly];
            foreach (var d in S.Designs) { MigrateDesign(d, S.Week, assembly); Refresh(d); }
            foreach (var p in S.Products)
            {
                if (p.Design == null) continue;
                int week = p.LaunchWeek >= 0 || p.CreatedWeek < 0 ? p.LaunchWeek : S.Week;
                int lag = p.Owner >= 0 ? (int)(Defs.Rivals[p.Owner].LagYears * 52) : 0;
                MigrateDesign(p.Design, week, p.Owner < 0 ? assembly : Lines.Frontier(LineId.Body, week - lag));
            }

            foreach (var b in S.Bays)
            {
                if (b.Track < 0) continue;
                var line = Defs.LineOf((TrackId)b.Track);
                if (line == null || Lines.Gen(line.Value, b.Tier) == null || b.Tier != BestGen(line.Value) + 1)
                {
                    S.People.Rp += b.RpDone; S.Cash += b.CashPaid;
                }
                else
                {
                    double work = Lines.BigWork(line.Value, b.Tier), done = Math.Min(1, b.RpDone / OldPoints((TrackId)b.Track, b.Tier));
                    t.Projects.Add(new Project { Id = S.NextId++, Line = (int)line.Value, Gen = b.Tier, StartWeek = S.Week, Work = work, Done = done * work, RpPaid = b.RpDone, CashPaid = b.CashPaid });
                }
                b.Track = -1; b.RpDone = 0; b.CashPaid = 0; b.WeekRp = 0;
            }
            CopyTiers();
        }

        /// <summary>What a tier cost in points in 0.2.0.</summary>
        private static double OldPoints(TrackId t, int tier)
        {
            double[] era = { 1, 2.4, 3, 4.2, 5 };
            double p = tier <= 2 ? 40 : tier == 3 ? 60 : 60 + (t == TrackId.Assembly ? 25 : 40) * (tier - 3);
            var line = Defs.LineOf(t);
            var g = line == null ? null : Lines.Gen(line.Value, tier);
            return p * (g == null ? 1 : era[Defs.EraOfYear(g.Year) - 1]);
        }

        /// <summary>What a tier of the old Process track cost.</summary>
        private static double ProcessPoints(int tier)
        {
            double[] rp = { 0, 0, 40, 60, 100, 336, 540, 924, 1500 };
            return rp[Math.Max(0, Math.Min(rp.Length - 1, tier))];
        }

        /// <summary>The generation of memory or storage an old chip tier stood for: the newest of that week, at most the tier itself.</summary>
        private static int InsideChip(LineId line, int chip, int week) { return Math.Max(1, Math.Min(chip, Lines.Frontier(line, week))); }

        /// <summary>An old design in the new lines. A phone already built gets no Leaner chip: the old Process never made it cheaper.</summary>
        private static void MigrateDesign(Design d, int week, int assembly)
        {
            d.BodyTier = Math.Max(1, Math.Min(Lines.Line(LineId.Body).Gens, assembly));
            d.SocTier = Math.Min(d.SocTier, Lines.Line(LineId.Chip).Gens); d.RadioTier = Math.Min(d.RadioTier, Lines.Line(LineId.Network).Gens);
            d.DisplayTier = Math.Min(d.DisplayTier, Lines.Line(LineId.Screen).Gens); d.CellsTier = Math.Min(d.CellsTier, Lines.Line(LineId.Battery).Gens);
            d.Repair();
            d.MemoryTier = InsideChip(LineId.Memory, d.SocTier, week);
            d.StorageTier = InsideChip(LineId.Storage, d.SocTier, week);
            if (d.SocTier > d.MemoryTier) d.Strong[(int)LineId.Memory] = 2;
            if (d.SocTier > d.StorageTier) d.Strong[(int)LineId.Storage] = 2;
            d.SoftwareTier = Lines.Frontier(LineId.Software, week - 52);
        }
    }
}
