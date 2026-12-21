using System;
using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;
using Axis = DeviceForge.Core.Axis;

namespace DeviceForge.Client.Screens
{
    /// <summary>Everything the bench shows for one design, evaluated once per edit.</summary>
    public sealed class BenchSnap
    {
        public Design D;
        public BenchResult B;
        public Band Band;
        public int Year;
        public double[] Med = new double[5];
        public double[] Omega = new double[5];
        public double[] R = new double[5];
        public double Qx;
        public double EstMid, EstWidth;
        public double Tooling;
        public int ProtoWeeks;
        public double Comfort;
        public bool CanAffordTooling;
        public BenchPart[] Parts = new BenchPart[5];   // marginal effect of each part kind (by PartKind)
        public double Score { get { return 100 * Qx; } }
        public double MedianHours { get { return Med[(int)Axis.Stamina] / 4.0; } }
    }

    /// <summary>What one part adds to the device, everything else equal (no hot spots, same battery).</summary>
    public struct BenchPart
    {
        public bool Placed;
        public int Tier;
        public string TierName;
        public double Cost, Heat, Draw, Hours;
        public double[] Axis;
        public int W, H;
    }

    /// <summary>
    /// Bench editing rules on top of Core.Bench: placement checks, keeping the battery anchored after a
    /// move, presets (§5.7) and the marginal cost of each part. Client-side only; Core stays the judge.
    /// </summary>
    public static class BenchModel
    {
        public static readonly string[] PartShort = { "SoC", "Radio", "Audio", "Vib.", "IR" };

        public static readonly string[] PartRule =
        {
            "Anywhere. Keep it off the radio and battery",
            "Must touch the top or bottom edge",
            "Must touch an edge (needs a grille)",
            "Anywhere",
            "Must touch an edge (needs a window)",
        };

        public static readonly string[] PartBlurb =
        {
            "The brain: core and on-package memory. Feeds PERF; the clock trades points for heat.",
            "The voice link. Feeds FEATURES and some PERF. Runs warm.",
            "Speaker and mic. Cheap FEATURES.",
            "Silent alert motor. Very cheap FEATURES.",
            "Infrared link for contacts and remotes. Cheap FEATURES.",
        };

        /// <summary>The track that sets a part's tier, or null for fixed parts.</summary>
        public static TrackId? TrackOf(PartKind k)
        {
            return k == PartKind.Soc ? TrackId.Silicon : k == PartKind.Radio ? (TrackId?)TrackId.Radio : null;
        }

        /// <summary>Main axis colour index of a part (data colour).</summary>
        public static int AxisOf(PartKind k) { return k == PartKind.Soc ? (int)Axis.Perf : (int)Axis.Feat; }

        // ---------------------------------------------------------------- evaluation

        public static BenchSnap Snap(Game g, Design d)
        {
            var s = new BenchSnap { D = d, Year = g.Year };
            s.B = g.Evaluate(d);
            s.Band = Market.BandOf(d.PlannedPrice, g.Year);
            s.Med = g.Medians(s.Band);
            s.Omega = Market.Omega(s.Band, g.FracYear);
            s.Qx = Rating.Qx(s.B.Axis, s.Med, s.Omega, s.R);
            // the centre is today's rating (§8.5); the free focus group sets the width (±1.5)
            s.EstMid = g.RateNow(d, d.PlannedPrice).R;
            s.EstWidth = g.FocusGroup(d, d.PlannedPrice, 0).Value;
            s.Tooling = g.ToolingCost(s.B.PartCount);
            s.ProtoWeeks = g.PrototypeWeeks(d);
            s.CanAffordTooling = g.CanSpend(s.Tooling);
            s.Comfort = Defs.Segments[(int)s.Band].MassComfort2000 - 2 * (g.Year - Defs.StartYear);
            for (int k = 0; k < 5; k++) s.Parts[k] = Marginal(g, d, (PartKind)k, s.B);
            return s;
        }

        /// <summary>
        /// The part's own effect: the design with the part parked off the board minus the design without it.
        /// Off-board parts still count for cost, heat, draw and points, but take no cells, so the battery
        /// and hot spots stay out of the difference.
        /// </summary>
        public static BenchPart Marginal(Game g, Design d, PartKind k, BenchResult current)
        {
            var bp = new BenchPart { Axis = new double[5] };
            int fw, fh;
            Bench.Footprint(k, g.S.MiniPicks, out fw, out fh);
            bp.W = fw; bp.H = fh;
            var without = d.Clone();
            without.Parts.RemoveAll(p => p.Kind == (int)k);
            bp.Placed = without.Parts.Count != d.Parts.Count;
            var with = without.Clone();
            with.Parts.Add(new Placement { Kind = (int)k, X = -99, Y = -99, W = fw, H = fh });
            // keep the battery where the real design has it
            if (current != null && current.BatW > 0) { without.BatteryX = with.BatteryX = current.BatX; without.BatteryY = with.BatteryY = current.BatY; }
            var a = g.Evaluate(with);
            var b = g.Evaluate(without);
            bp.Cost = a.UnitCost - b.UnitCost;
            bp.Heat = a.Heat - b.Heat;
            bp.Draw = a.Draw - b.Draw;
            bp.Hours = a.Hours - b.Hours;
            for (int i = 0; i < 5; i++) bp.Axis[i] = a.Axis[i] - b.Axis[i];
            var tr = TrackOf(k);
            bp.Tier = k == PartKind.Soc ? d.SocTier : k == PartKind.Radio ? d.RadioTier : 1;
            bp.TierName = tr.HasValue ? Defs.Tier(tr.Value, bp.Tier)?.Name ?? ("t" + bp.Tier) : "Standard";
            return bp;
        }

        // ---------------------------------------------------------------- grid helpers

        /// <summary>A grid of placement indices (−1 free) from the parts alone, skipping one index.</summary>
        public static int[] PartGrid(Design d, int cols, int rows, int ignore = -1)
        {
            var grid = new int[cols * rows];
            for (int i = 0; i < grid.Length; i++) grid[i] = -1;
            for (int pi = 0; pi < d.Parts.Count; pi++)
            {
                if (pi == ignore) continue;
                var p = d.Parts[pi];
                for (int y = p.Y; y < p.Y + p.H; y++)
                    for (int x = p.X; x < p.X + p.W; x++)
                        if (x >= 0 && y >= 0 && x < cols && y < rows && grid[y * cols + x] == -1) grid[y * cols + x] = pi;
            }
            return grid;
        }

        /// <summary>Whether a footprint can be dropped: inside the board and over no other part.</summary>
        public static bool Fits(int[] grid, int cols, int rows, int x, int y, int w, int h, out string why)
        {
            why = null;
            if (x < 0 || y < 0 || x + w > cols || y + h > rows) { why = "Off the board"; return false; }
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++)
                    if (grid[yy * cols + xx] >= 0) { why = "Overlaps another part"; return false; }
            return true;
        }

        /// <summary>The placement rule a footprint would break there, or null (§5.5 rules 2 and 4).</summary>
        public static string EdgeProblem(PartKind k, int cols, int rows, int x, int y, int w, int h)
        {
            var def = Defs.Part(k);
            bool top = y == 0, bottom = y + h == rows, left = x == 0, right = x + w == cols;
            if (def.Edge == EdgeRule.TopOrBottom && !(top || bottom)) return "No signal path: radios need the top or bottom edge";
            if (def.Edge == EdgeRule.AnyEdge && !(top || bottom || left || right)) return def.Name + " needs an opening: put it on an edge";
            return null;
        }

        /// <summary>
        /// After an edit, keeps the battery anchor on a free cell. If a part now covers it (or it fell off
        /// the board), the anchor moves to the free cell with the largest rectangle, nearest the old one.
        /// </summary>
        public static void KeepBattery(Design d)
        {
            int cols = Bench.Cols(d), rows = Bench.Rows(d);
            var grid = PartGrid(d, cols, rows);
            int ax = d.BatteryX, ay = d.BatteryY;
            if (ax >= 0 && ay >= 0 && ax < cols && ay < rows && grid[ay * cols + ax] == -1) return;
            int best = 0, bx = -1, by = -1;
            float bestDist = float.MaxValue;
            int ox = Mathf.Clamp(ax, 0, cols - 1), oy = Mathf.Clamp(ay, 0, rows - 1);
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    if (grid[y * cols + x] != -1) continue;
                    int rx, ry, rw, rh;
                    Bench.LargestRect(grid, cols, rows, x, y, out rx, out ry, out rw, out rh);
                    int a = rw * rh;
                    float dist = (x - ox) * (x - ox) + (y - oy) * (y - oy);
                    if (a > best || (a == best && dist < bestDist)) { best = a; bx = x; by = y; bestDist = dist; }
                }
            d.BatteryX = bx; d.BatteryY = by;
        }

        /// <summary>After a chassis change: nudges parts back inside the board where they fit, then re-anchors the battery.</summary>
        public static void ClampIntoBoard(Design d)
        {
            int cols = Bench.Cols(d), rows = Bench.Rows(d);
            foreach (var p in d.Parts)
            {
                if (p.W <= cols) p.X = Mathf.Clamp(p.X, 0, cols - p.W);
                if (p.H <= rows) p.Y = Mathf.Clamp(p.Y, 0, rows - p.H);
            }
            if (d.BatteryX >= cols) d.BatteryX = cols - 1;
            if (d.BatteryY >= rows) d.BatteryY = rows - 1;
            KeepBattery(d);
        }

        // ---------------------------------------------------------------- presets (§5.7 builder call)

        public static readonly string[] PresetNames = { "Brick", "Everyday", "Slim" };

        public static readonly string[] PresetBlurbs =
        {
            "Big and cheap with a long-life battery. Aimed at Value.",
            "The Pip 1 layout: balanced, aimed at Mainstream.",
            "Thin and light, shorter stamina. Aimed at Mainstream.",
        };

        /// <summary>A starter template (not yet added to the game); call Game.NewDesign on it.</summary>
        public static Design Preset(Game g, int i)
        {
            if (i == 1) return Bench.Pip1();
            Design d;
            if (i == 0)
            {
                d = new Design { W = 54, H = 125, T = 24, Input = (int)InputKind.FullKeypad, Diagonal = 1.6, Clock = 0.7, PlannedPrice = Math.Round(Market.Ref(Band.Value, g.Year)) };
                Add(g, d, PartKind.Soc, PartKind.Radio, PartKind.Audio, PartKind.Vibration);
            }
            else
            {
                d = new Design { W = 46, H = 110, T = 16, Input = (int)InputKind.FullKeypad, Diagonal = 2.0, Clock = 1.0, PlannedPrice = Math.Round(Market.Ref(Band.Mainstream, g.Year)) };
                Add(g, d, PartKind.Soc, PartKind.Radio, PartKind.Audio);
            }
            Bench.AutoArrange(d, g.Tech());
            return d;
        }

        private static void Add(Game g, Design d, params PartKind[] kinds)
        {
            foreach (var k in kinds)
            {
                int w, h;
                Bench.Footprint(k, g.S.MiniPicks, out w, out h);
                d.Parts.Add(new Placement { Kind = (int)k, X = 0, Y = 0, W = w, H = h });
            }
        }

        // ---------------------------------------------------------------- status

        /// <summary>The product made from a design, if any.</summary>
        public static Product ProductOf(Game g, Design d)
        {
            Product found = null;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Design != null && p.Design.Id == d.Id) found = p;
            return found;
        }

        public static string Status(Game g, Design d, out Color c)
        {
            var p = ProductOf(g, d);
            c = UI.Theme.TextDim;
            if (p == null) { if (d.Locked) return "Shipped"; c = UI.Theme.Amber; return "Draft"; }
            switch ((ProductStage)p.Stage)
            {
                case ProductStage.Prototyping: c = UI.Theme.Teal; return "Prototype";
                case ProductStage.Ready: c = UI.Theme.Lime; return "Ready";
                case ProductStage.OnSale: c = UI.Theme.Lime; return "On sale";
                case ProductStage.Clearance: c = UI.Theme.Warn; return "Clearance";
                default: return "Retired";
            }
        }
    }
}
