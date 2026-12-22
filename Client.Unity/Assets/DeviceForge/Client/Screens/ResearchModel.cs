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

        /// <summary>The track's category colour (docs/VISUAL.md §1.2).</summary>
        public static Color TrackColor(TrackId t) { return ArtKeys.TrackColor(t); }

        // plain names (docs/VISUAL.md §1.4): what a step is, not what the lab calls it. The lab's name is in the "?" sheet.
        private static readonly string[] PlainTracks = { "Chip", "Cooling", "Radio", "Screen", "Battery", "Body" };
        private static readonly string[][] PlainTiers =
        {
            new[] { "First chip", "Faster chip", "Quick chip", "Smart chip", "Turbo chip", "Super chip" },
            new[] { "Warm chips", "Cool chips", "Cooler chips", "Coolest chips" },
            new[] { "Voice radio", "Text radio", "Data radio", "Fast radio", "Wide radio" },
            new[] { "Plain screen", "Grey screen", "Colour screen", "Bright screen", "Fine screen" },
            new[] { "Nickel battery", "Lithium battery", "Strong lithium", "Slim lithium" },
            new[] { "Hand built", "Slim body", "Short keys", "Tight body", "Slider body" },
        };

        public static string PlainTrack(TrackId t) { return PlainTracks[(int)t]; }
        public static string PlainName(TrackId t, int tier)
        {
            var n = PlainTiers[(int)t];
            return tier >= 1 && tier <= n.Length ? n[tier - 1] : PlainTracks[(int)t] + " " + tier;
        }

        /// <summary>What a step is good for, as one picture and one or two words.</summary>
        public static string GainPicture(TrackId t, int tier)
        {
            switch (t)
            {
                case TrackId.Silicon: return "icons/axis_perf";
                case TrackId.Process: return "icons/stat_heat";
                case TrackId.Radio: return "icons/axis_features";
                case TrackId.Display: return "icons/axis_screen";
                case TrackId.Cells: return "icons/axis_stamina";
                default: return tier == 3 ? "parts/input_compact" : tier == 5 ? "parts/input_slider" : tier == 2 || tier == 4 ? "parts/size_thick" : "icons/axis_build";
            }
        }
        public static string GainSign(TrackId t, int tier)
        {
            switch (t)
            {
                case TrackId.Silicon: return "faster";
                case TrackId.Process: return "cooler";
                case TrackId.Radio: return "does more";
                case TrackId.Display: return "nicer";
                case TrackId.Cells: return "longer";
                default: return tier == 2 || tier == 4 ? "thinner" : tier == 3 || tier == 5 ? "new" : "better";
            }
        }

        /// <summary>One before-and-after figure of a step on the player's own phone.</summary>
        public struct Gain
        {
            public string Key, Text;
            /// <summary>1 better, -1 worse, 0 neither.</summary>
            public int Good;
        }

        /// <summary>What a step does to the preview design, most important first.</summary>
        public static List<Gain> Gains(Preview p, TrackId t, int tier)
        {
            var list = new List<Gain>();
            var plain = new Gain { Key = GainPicture(t, tier), Text = GainSign(t, tier), Good = 1 };
            if (t == TrackId.Assembly)
            {
                list.Add(plain);
                if (tier == 2 || tier == 4) list.Add(new Gain { Key = "icons/stat_space", Text = "shrink a part", Good = 1 });
                return list;
            }
            if (p == null) { list.Add(plain); return list; }
            Action<string, double, double, string, string, string, double, bool> add = (key, was, now, pre, fmt, unit, eps, more) =>
            {
                double d = now - was;
                if (Math.Abs(d) < eps) return;
                list.Add(new Gain { Key = key, Text = pre + was.ToString(fmt) + "→" + pre + now.ToString(fmt) + unit, Good = (d > 0) == more ? 1 : -1 });
            };
            var a = p.Before; var b = p.After;
            if (t == TrackId.Process) add("icons/stat_heat", a.Heat, b.Heat, "", "0.00", " W", 0.005, false);
            if (t == TrackId.Cells) add("icons/axis_stamina", a.Hours, b.Hours, "", "0.0", " h", 0.05, true);
            for (int k = 0; k < 5; k++) if (k != 2) add(ArtKeys.Axis(k), a.Axis[k], b.Axis[k], "", "0", "", 0.5, true);
            if (t != TrackId.Cells) add("icons/axis_stamina", a.Hours, b.Hours, "", "0.0", " h", 0.05, true);
            add("icons/stat_cost", a.UnitCost, b.UnitCost, "$", "0", "", 0.5, false);
            if (t != TrackId.Process) add("icons/stat_heat", a.Heat, b.Heat, "", "0.00", " W", 0.005, false);
            if (list.Count == 0) list.Add(plain);
            return list;
        }

        /// <summary>A gain as a chip on its own dark well.</summary>
        public static UnityEngine.UIElements.VisualElement GainChip(Gain g)
        {
            return Kit.Chip(g.Key, g.Text, g.Good > 0 ? Theme.Lime : g.Good < 0 ? Theme.Red : Theme.Text);
        }

        /// <summary>Weeks until the next desk is free, or -1.</summary>
        public static int NextFree(BaySim sim)
        {
            int n = -1;
            if (sim != null) foreach (var e in sim.Eta) if (e > 0 && (n < 0 || e < n)) n = e;
            return n;
        }

        /// <summary>The cheapest step that can start now (affordable ones first); false when there is none.</summary>
        public static bool FirstChoice(Game g, out TrackId track, out int tier)
        {
            track = TrackId.Cells; tier = 0;
            double best = double.MaxValue;
            for (int i = 0; i < Defs.TrackCount; i++)
            {
                var t = (TrackId)i;
                int n = g.S.Tiers[i] + 1;
                if (!Startable(g, t, n)) continue;
                double c = g.ResearchCash(t, n);
                if (!g.CanSpend(c)) c += 1e12;
                if (c < best) { best = c; track = t; tier = n; }
            }
            return tier > 0;
        }

        /// <summary>Where a step stands, in one sentence.</summary>
        public static string GateLine(Game g, TrackId t, TierDef td)
        {
            int owned = g.S.Tiers[(int)t];
            if (td.Tier <= owned) return td.Tier == 1 ? "You knew this from day one." : "Done. Your phones can use it.";
            int bay = BayOf(g, t);
            if (bay >= 0 && g.S.Bays[bay].Tier == td.Tier)
                return "On desk " + (bay + 1) + ": " + g.S.Bays[bay].RpDone.ToString("0") + " of " + td.Rp + " research points.";
            var parts = new List<string>();
            if (td.Tier > owned + 1) parts.Add("first invent " + PlainName(t, td.Tier - 1));
            if (td.Year > g.Year) parts.Add("wait for " + td.Year);
            if (td.MasteryUnits > 0)
            {
                long have = g.UnitsWithTier(t, td.Tier - 1);
                if (have < td.MasteryUnits) parts.Add("sell " + Game.Units(td.MasteryUnits) + " phones with " + PlainName(t, td.Tier - 1) + " (" + Game.Units(have) + " so far)");
            }
            if (parts.Count == 0)
            {
                if (FreeBay(g) < 0) return "Ready, but every desk is busy.";
                return g.CanSpend(g.ResearchCash(t, td.Tier)) ? "Ready to start." : "Ready, but there is not enough money.";
            }
            string line = string.Join(", ", parts) + ".";
            return char.ToUpperInvariant(line[0]) + line.Substring(1);
        }

        public static string MasteryLine(Game g, TrackId t)
        {
            int lvl = g.MasteryLevel(t);
            int top = g.S.Tiers[(int)t];
            long units = g.UnitsWithTier(t, top) + (top > 1 ? g.UnitsWithTier(t, top - 1) : 0);
            long[] th = { 20_000, 80_000, 250_000, 750_000, 2_000_000 };
            string s = "Practice " + lvl + " of 5: −" + (2 * lvl) + "% unit cost and −" + (15 * lvl) + "% faults on these parts. "
                + Game.Units(units) + " phones sold with your best two steps.";
            if (lvl < 5) s += " Next star at " + Game.Units(th[lvl]) + ".";
            return s;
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
            string name = PlainTrack(t).ToLowerInvariant();
            if (total <= 0) return "No research money spent in the last 52 weeks, so nothing costs extra yet.";
            string head = sur > 0.0005
                ? "+" + (sur * 100).ToString("0") + "% extra on " + name + ": "
                : "Nothing extra on " + name + ": ";
            return head + (share * 100).ToString("0") + "% of the last 52 weeks' research money (" + Game.Money(total) + ") went there. "
                + "A fair share is " + (100.0 / open).ToString("0") + "% (" + open + " roads are open). What is above it is added to the price.";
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
            var shelf = g.ShelfAt(d.PlannedPrice);   // judged at its price, as buyers do
            band = shelf.Band;
            return 100 * Rating.Qx(b.Axis, shelf.Medians, shelf.Omega);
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
    }
}
