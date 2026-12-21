using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Pure read-only helpers for the Research screen: track colours, the weekly RP split replayed
    /// forward (ETA), the RP breakdown, the focus share and the bench preview of a tier (§6).
    /// Nothing here changes the game.
    /// </summary>
    public static class ResearchModel
    {
        // ---------------------------------------------------------------- colours and formats

        /// <summary>Each track takes the colour of the axis it mostly feeds; Process (heat) is copper.</summary>
        public static Color TrackColor(TrackId t)
        {
            switch (t)
            {
                case TrackId.Silicon: return Theme.Amber;
                case TrackId.Process: return Theme.Copper;
                case TrackId.Radio: return Theme.Lime;
                case TrackId.Display: return Theme.Teal;
                case TrackId.Cells: return Theme.Blue;
                default: return Theme.Violet;
            }
        }

        public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        /// <summary>Short money for 120 px tiles: $0.38M, $4.1M, $306M, $1.2B.</summary>
        public static string CompactMoney(double v)
        {
            double a = Math.Abs(v);
            if (a >= 1e9) return "$" + (a / 1e9).ToString("0.0") + "B";
            if (a >= 1e8) return "$" + (a / 1e6).ToString("0") + "M";
            if (a >= 1e7) return "$" + (a / 1e6).ToString("0.0") + "M";
            if (a >= 1e6) return "$" + (a / 1e6).ToString("0.00") + "M";
            if (a >= 1e3) return "$" + (a / 1e3).ToString("0") + "k";
            return "$" + a.ToString("0");
        }

        public static readonly string[] PriorityNames = { "Low", "Normal", "High" };
        public static readonly double[] PriorityWeights = { 0.2, 0.3, 0.5 };   // mirrors Game.Research (§6.2)

        public static string Weeks(int w) { return w == 1 ? "1 week" : w + " weeks"; }

        // ---------------------------------------------------------------- the RP split, replayed

        public sealed class BaySim
        {
            public double[] FirstWeek;   // RP each bay takes next week
            public int[] Eta;            // weeks until done (-1: never at this rate; 0: idle)
            public double Pool;          // RP next week (generation + field data)
            public double Lost;          // RP next week that no bay can take
        }

        private sealed class SimBay
        {
            public double Done, Rp, WeekRp;
            public int Priority;
            public bool Active;
        }

        /// <summary>
        /// Replays the weekly split of Game.Research (priority weights, a cap of rp/3 a bay, spill to
        /// the others) forward at the current RP a week. Optionally adds a hypothetical new project
        /// (extraTrack/extraTier at Normal priority) as the last entry.
        /// </summary>
        public static BaySim Simulate(Game g, int extraTrack = -1, int extraTier = 0)
        {
            var bays = new List<SimBay>();
            foreach (var b in g.S.Bays)
            {
                var sb = new SimBay { Priority = b.Priority, Active = b.Track >= 0 };
                if (sb.Active) { var td = Defs.Tier((TrackId)b.Track, b.Tier); sb.Rp = td != null ? td.Rp : 0; sb.Done = b.RpDone; if (td == null) sb.Active = false; }
                bays.Add(sb);
            }
            if (extraTrack >= 0)
            {
                var td = Defs.Tier((TrackId)extraTrack, extraTier);
                bays.Add(new SimBay { Priority = 1, Active = td != null, Rp = td != null ? td.Rp : 0 });
            }
            var sim = new BaySim { FirstWeek = new double[bays.Count], Eta = new int[bays.Count] };
            double rpw = g.RpPerWeek();
            sim.Pool = rpw + g.S.RpPool;
            for (int i = 0; i < bays.Count; i++) sim.Eta[i] = bays[i].Active ? -1 : 0;
            for (int week = 1; week <= 600; week++)
            {
                double pool = rpw + (week == 1 ? g.S.RpPool : 0);
                bool any = false;
                foreach (var b in bays) { b.WeekRp = 0; any |= b.Active; }
                if (!any) { if (week == 1) sim.Lost = pool; break; }
                for (int pass = 0; pass < 3 && pool > 1e-9; pass++)
                {
                    double wsum = 0;
                    var open = new List<SimBay>();
                    foreach (var b in bays)
                        if (b.Active && b.Done < b.Rp && b.WeekRp < b.Rp / 3.0) { open.Add(b); wsum += PriorityWeights[b.Priority]; }
                    if (open.Count == 0) break;
                    double spent = 0;
                    foreach (var b in open)
                    {
                        double share = pool * PriorityWeights[b.Priority] / wsum;
                        double room = Math.Min(b.Rp / 3.0 - b.WeekRp, b.Rp - b.Done);
                        double take = Math.Min(share, room);
                        b.Done += take; b.WeekRp += take; spent += take;
                    }
                    pool -= spent;
                }
                if (week == 1)
                {
                    for (int i = 0; i < bays.Count; i++) sim.FirstWeek[i] = bays[i].WeekRp;
                    sim.Lost = Math.Max(0, pool);
                }
                for (int i = 0; i < bays.Count; i++)
                    if (bays[i].Active && bays[i].Done >= bays[i].Rp - 1e-6) { bays[i].Active = false; sim.Eta[i] = week; }
                if (rpw <= 1e-9 && week > 1) break;
            }
            return sim;
        }

        public static int FreeBay(Game g)
        {
            for (int i = 0; i < g.S.Bays.Count; i++) if (g.S.Bays[i].Track < 0) return i;
            return -1;
        }

        /// <summary>True when this tier can be started right now (next tier, gates met, a bay free). Cash is checked separately.</summary>
        public static bool Startable(Game g, TrackId t, int tier)
        {
            if (g == null) return false;
            if (tier != g.S.Tiers[(int)t] + 1 || g.InProgress(t) || FreeBay(g) < 0) return false;
            string why;
            return g.NextTierAvailable(t, out why);
        }

        public static int BayOf(Game g, TrackId t)
        {
            for (int i = 0; i < g.S.Bays.Count; i++) if (g.S.Bays[i].Track == (int)t) return i;
            return -1;
        }

        // ---------------------------------------------------------------- RP generation (§6.4)

        public struct RpParts
        {
            public int Heads;
            public double Base, SkillF, Morale, LabF, ChiefF, Total, NextEngineer;
            public bool Crunch, Chief, AtCap;
        }

        public static RpParts Breakdown(Game g)
        {
            var s = g.S;
            var r = new RpParts();
            r.Heads = s.Engineers + 1;
            r.Base = 4 * Math.Pow(Math.Max(1, r.Heads), 0.55);
            r.SkillF = 0.5 + 0.1 * s.Skill;
            r.Crunch = s.CrunchWeeks > 0;
            r.Morale = s.Morale - (r.Crunch ? 0.1 : 0);
            r.LabF = 1 + 0.05 * s.LabLevel;
            r.Chief = g.LeadIn(0) != null;
            r.ChiefF = r.Chief ? 1.10 : 1.0;
            r.Total = g.RpPerWeek();
            r.AtCap = s.Engineers >= g.Facility.StaffCap;
            double newSkill = Math.Min(10, 4 + 0.1 * (g.Year - Defs.StartYear));
            double skill2 = (s.Skill * (s.Engineers + 1) + newSkill) / (s.Engineers + 2);
            r.NextEngineer = Defs.RpPerWeek(r.Heads + 1, skill2, r.Morale, s.LabLevel, r.Chief) - r.Total;
            return r;
        }

        // ---------------------------------------------------------------- focus (§6.5)

        /// <summary>Share of research cash over the last 52 weeks that went to a track, and the total.</summary>
        public static double FocusShare(Game g, TrackId t, out double total)
        {
            total = 0;
            double mine = 0;
            foreach (var e in g.S.ResearchLog)
                if (g.S.Week - e.Week < 52) { total += e.Cash; if (e.Track == (int)t) mine += e.Cash; }
            return total > 0 ? mine / total : 0;
        }

        public static string SurchargeLine(Game g, TrackId t)
        {
            double total;
            double share = FocusShare(g, t, out total);
            double sur = g.Surcharge(t) - 1;
            int open = g.OpenTracks();
            string name = Defs.Track(t).Name;
            if (total <= 0) return "No research cash spent in the last 52 weeks, so no focus surcharge yet.";
            string head = sur > 0.0005
                ? "+" + (sur * 100).ToString("0") + "% focus surcharge on " + name + " cash: "
                : "No focus surcharge on " + name + ": ";
            return head + (share * 100).ToString("0") + "% of the last 52 weeks' research cash (" + Game.Money(total) + ") went to " + name
                + ". The fair share is " + (100.0 / open).ToString("0") + "% (" + open + " tracks have a tier open). Surcharge = share above the fair share, on cash only.";
        }

        // ---------------------------------------------------------------- the design used for previews

        /// <summary>The design the Bench has selected, else the newest unlocked player design, else the newest player design.</summary>
        public static Design PreviewDesign(Game g)
        {
            var d = g.DesignById(Session.SelectedDesignId);
            if (d != null && d.Owner < 0) return d;
            Design unlocked = null, any = null;
            foreach (var x in g.S.Designs)
            {
                if (x.Owner >= 0) continue;
                any = x;
                if (!x.Locked) unlocked = x;
            }
            return unlocked ?? any;
        }

        // ---------------------------------------------------------------- preview of a tier on a design

        public sealed class Preview
        {
            public Design Design;
            public BenchResult Before, After;
            public double ScoreBefore, ScoreAfter;
            public bool NoBoardEffect;     // Assembly: changes caps, not this design
            public string FromName;        // the tier the design uses today on that track
            public Band Band;
        }

        public static double Score(Game g, Design d, BenchResult b, out Band band)
        {
            band = Market.BandOf(d.PlannedPrice, g.Year);
            var med = g.Medians(band);
            var omega = Market.Omega(band, g.FracYear);
            return 100 * Rating.Qx(b.Axis, med, omega);
        }

        public static Preview Compute(Game g, Design d, TrackId t, int tier)
        {
            if (d == null) return null;
            var tc = g.Tech();
            var p = new Preview { Design = d };
            p.Before = Bench.Evaluate(d, tc);
            var d2 = d.Clone();
            var tc2 = tc;
            int from = 1;
            switch (t)
            {
                case TrackId.Silicon: from = d.SocTier; d2.SocTier = tier; break;
                case TrackId.Radio: from = d.RadioTier; d2.RadioTier = tier; break;
                case TrackId.Display: from = d.DisplayTier; d2.DisplayTier = tier; break;
                case TrackId.Cells: from = d.CellsTier; d2.CellsTier = tier; break;
                case TrackId.Process: from = tc.ProcessTier; tc2.ProcessTier = tier; break;
                case TrackId.Assembly: from = tc.AssemblyTier; tc2.AssemblyTier = tier; p.NoBoardEffect = true; break;
            }
            var fd = Defs.Tier(t, from);
            p.FromName = fd != null ? fd.Name : "t" + from;
            p.After = Bench.Evaluate(d2, tc2);
            Band band;
            p.ScoreBefore = Score(g, d, p.Before, out band);
            p.ScoreAfter = Score(g, d2, p.After, out band);
            p.Band = band;
            return p;
        }

        /// <summary>"+4.1 Score index, +$2.10 unit cost, +0.06 W": the one-line summary of a preview.</summary>
        public static string Summary(Preview p)
        {
            if (p == null) return "";
            var parts = new List<string>();
            double ds = p.ScoreAfter - p.ScoreBefore, dc = p.After.UnitCost - p.Before.UnitCost, dh = p.After.Heat - p.Before.Heat;
            double dt = p.After.Hours - p.Before.Hours;
            int dcell = p.After.BatteryCells - p.Before.BatteryCells;
            if (Math.Abs(ds) >= 0.05) parts.Add(Kit.Signed(ds, "0.0") + " Score index");
            if (Math.Abs(dc) >= 0.005) parts.Add((dc >= 0 ? "+$" : "−$") + Math.Abs(dc).ToString("0.00") + " unit cost");
            if (Math.Abs(dh) >= 0.005) parts.Add(Kit.Signed(dh, "0.00") + " W");
            if (Math.Abs(dt) >= 0.05) parts.Add(Kit.Signed(dt, "0.0") + " h stamina");
            if (dcell != 0) parts.Add((dcell > 0 ? "+" : "−") + Math.Abs(dcell) + " cells");
            return parts.Count == 0 ? "No change to this design as it stands" : string.Join(", ", parts);
        }
    }
}
