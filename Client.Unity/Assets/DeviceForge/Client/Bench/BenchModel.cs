using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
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
        public Game G;
        private readonly BenchPart[] _parts = new BenchPart[Defs.Parts.Length];
        private readonly bool[] _known = new bool[Defs.Parts.Length];
        /// <summary>What a part kind adds to this phone. Worked out when it is first asked for: there are more than twenty kinds.</summary>
        public BenchPart Part(int kind)
        {
            if (!_known[kind]) { _parts[kind] = BenchModel.Marginal(G, D, (PartKind)kind, B); _known[kind] = true; }
            return _parts[kind];
        }
        public double Score { get { return 100 * Qx; } }
        public double MedianHours { get { return Med[(int)Axis.Stamina] / 4.0; } }
    }

    /// <summary>What one part adds to the device, everything else equal (no hot spots, same battery).</summary>
    public struct BenchPart
    {
        public bool Placed;
        public int Tier;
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
        /// <summary>The parts in plain words (docs/VISUAL.md §1.4), by PartKind.</summary>
        public static readonly string[] PartName =
        {
            "Chip", "Radio", "Sound", "Buzz", "Infrared", "Memory", "Storage", "Camera", "Torch", "Music", "Loudspeaker", "Card slot", "Way finder",
            "Front camera", "Finger key", "Tap to pay", "Air charging", "Face key", "Big sound", "Sky text", "Magnet back",
        };

        /// <summary>The endings of the element names: "part-chip" on the shelf, "fit-torch" in the extras sheet.</summary>
        public static readonly string[] PartId =
        {
            "chip", "radio", "sound", "buzz", "infrared", "memory", "storage", "camera", "torch", "music", "loud", "card", "way",
            "front", "finger", "pay", "air", "face", "big", "sky", "magnet",
        };

        /// <summary>Where a part may lie, in one short sentence.</summary>
        public static string PartRule(PartKind k)
        {
            if (k == PartKind.Soc) return "It fits anywhere. Keep it away from the radio and the battery: it gets hot";
            if (k == PartKind.Radio) return "It must touch the top or bottom end";
            if (k == PartKind.Camera) return "It looks out near the top";
            switch (Defs.Part(k).Edge)
            {
                case EdgeRule.AnyEdge: return "It must touch an edge";
                case EdgeRule.TopRow: return "It sits in the top row, above the screen";
                default: return "It fits anywhere";
            }
        }

        public static readonly string[] PartBlurb =
        {
            "The brain. A better one is faster, and warmer.",
            "It makes the calls. It gets a little warm.",
            "Speaker and microphone in one.",
            "It shakes for silent alerts.",
            "Sends contacts through the air to another phone.",
            "A second memory chip. Everything runs smoother.",
            "A second storage chip. More room for songs and pictures.",
            "It takes pictures. It wants the battery's best place.",
            "A little light for dark stairs.",
            "Plays your songs.",
            "Loud enough for the whole room.",
            "Room for a memory card.",
            "Always knows where you are.",
            "Looks at you: for video calls.",
            "Opens the phone with a finger.",
            "Pay by touching the till.",
            "Charges without a cable.",
            "Opens the phone when it sees you.",
            "Two speakers, like a small stage.",
            "Sends a message where no network is.",
            "Things click onto its back.",
        };

        /// <summary>The battery's chemistry in plain words.</summary>
        public static string CellName(int tier) { var g = Lines.Gen(LineId.Battery, Mathf.Max(1, tier)); return g != null ? g.Name : "Battery " + tier; }

        public static readonly string[] InputName = { "Keypad", "Compact", "Slider", "Touch", "Fold" };
        public static readonly string[] InputPic = { "parts/input_full", "parts/input_compact", "parts/input_slider", "parts/input_touch", "parts/input_fold" };
        public static int Shape(Design d) { return Mathf.Clamp(d.Input, 0, InputPic.Length - 1); }

        /// <summary>The line a board part belongs to (its generations are chosen there), or null for the plain parts.</summary>
        public static LineId? LineOf(PartKind k)
        {
            switch (k)
            {
                case PartKind.Soc: return LineId.Chip;
                case PartKind.Radio: return LineId.Network;
                case PartKind.Memory: return LineId.Memory;
                case PartKind.Storage: return LineId.Storage;
                case PartKind.Camera: return LineId.Camera;
                default: return null;
            }
        }

        /// <summary>A cost line of Core.Bench as a picture and a plain word.</summary>
        public static string CostLine(string name, Design d, out string picture)
        {
            switch (name)
            {
                case "SoC": picture = BenchArt.LineKey(LineId.Chip, d.SocTier); return "Chip";
                case "Memory": picture = BenchArt.LineKey(LineId.Memory, d.MemoryTier); return "Memory";
                case "Storage": picture = BenchArt.LineKey(LineId.Storage, d.StorageTier); return "Storage";
                case "Camera": picture = BenchArt.LineKey(LineId.Camera, d.CameraTier); return "Camera";
                case "Hinge": picture = "parts/input_fold"; return "Hinge";
                case "Radio": picture = BenchArt.LineKey(LineId.Network, d.RadioTier); return "Radio";
                case "Display": picture = BenchArt.LineKey(LineId.Screen, d.DisplayTier); return "Screen";
                case "Audio": picture = "parts/audio"; return "Sound";
                case "Vibration": picture = "parts/vibration"; return "Buzz";
                case "IR port": picture = "parts/ir"; return "Infrared";
                case "Battery": picture = BenchArt.LineKey(LineId.Battery, d.CellsTier); return "Battery";
                case "Shell": picture = "parts/size_thick"; return "Body";
                case "Input": picture = InputPic[Shape(d)]; return Bench.Glass(d.Input) ? "Buttons" : "Keys";
                case "Assembly": picture = "research/track_assembly"; return "Putting together";
                default:
                    picture = "icons/stat_cost";
                    foreach (var x in Lines.Extras) if (x.Name == name) picture = BenchArt.ExtraKey(x.Id);
                    return name;
            }
        }

        /// <summary>Where the player can do something about an issue.</summary>
        public enum FixAt { Nothing, Part, Parts, Body, Screen, Chip, Battery, Memory, Storage, Software, Shape, Extras }

        /// <summary>An issue in a few plain words, with the picture of what it is about and where to fix it. Core's full text stays in the tip.</summary>
        public static string IssueWords(Issue i, Design d, out string picture, out FixAt fix)
        {
            string t = i.Text ?? "";
            bool part = i.Part >= 0 && i.Part < d.Parts.Count;
            var kind = part ? (PartKind)d.Parts[i.Part].Kind : PartKind.Soc;
            picture = part ? BenchArt.PartKey(kind, d) : "icons/state_warn";
            fix = part ? FixAt.Part : FixAt.Nothing;
            bool Is(string start) { return t.StartsWith(start, StringComparison.Ordinal); }
            if (Is("Width")) { picture = "parts/size_width"; fix = FixAt.Body; return "Change the width"; }
            if (Is("Height")) { picture = "parts/size_height"; fix = FixAt.Body; return "Change the height"; }
            if (Is("Thickness")) { picture = "parts/size_thick"; fix = FixAt.Body; return "Change the thickness"; }
            if (!part && t.Contains(" needs the ") && t.EndsWith(" body")) { picture = InputPic[Shape(d)]; fix = FixAt.Shape; return "This shape needs a newer body"; }
            if (!part && t.Contains(" needs the ") && t.EndsWith(" screen")) { picture = BenchArt.LineKey(LineId.Screen, d.DisplayTier); fix = FixAt.Screen; return "This shape needs a newer screen"; }
            if (Is("The flash needs")) { picture = BenchArt.ExtraKey(Lines.FlashId); fix = FixAt.Extras; return "The flash needs a camera"; }
            if (t.Contains("of memory: speed")) { picture = BenchArt.LineKey(LineId.Memory, d.MemoryTier); fix = FixAt.Memory; return "It wants more memory"; }
            if (Is("The software is made for keys")) { picture = BenchArt.LineKey(LineId.Software, d.SoftwareTier); fix = FixAt.Software; return "Its software is made for keys"; }
            if (t.Contains("across the hinge")) return PartName[(int)kind] + " lies on the hinge";
            if (t.Contains("must look out")) return "The camera goes near the top";
            if (t.Contains("top row")) return PartName[(int)kind] + " goes in the top row";
            if (Is("A second memory chip needs")) { fix = FixAt.Memory; return "Second chip needs newer memory"; }
            if (Is("A second storage chip needs")) { fix = FixAt.Storage; return "Second chip needs newer storage"; }
            if (Is("Songs need")) { fix = FixAt.Storage; return "Songs need more storage"; }
            if (Is("The face key needs")) return "Face key needs the front camera";
            if (part && t.Contains("needs a touch phone")) return PartName[(int)kind] + " needs a touch phone";
            if (Is("The light port")) return "No infrared in a touch phone";
            if (t.Contains("has the wrong size")) return PartName[(int)kind] + " must be put in again";
            if (Is("No SoC")) { picture = BenchArt.LineKey(LineId.Chip, d.SocTier); fix = FixAt.Parts; return "Put a chip in"; }
            if (Is("No radio")) { picture = BenchArt.LineKey(LineId.Network, d.RadioTier); fix = FixAt.Parts; return "Put a radio in"; }
            if (Is("Only one")) return "One is enough";
            if (Is("No signal path")) return "The radio goes at an end";
            if (t.Contains("needs an opening")) return PartName[(int)kind] + " goes at an edge";
            if (t.Contains("sticks out")) return PartName[(int)kind] + " sticks out";
            if (t.Contains("overlaps")) return "Two parts on one spot";
            if (Is("No room for a battery")) { picture = BenchArt.LineKey(LineId.Battery, d.CellsTier); fix = FixAt.Battery; return "Make room for the battery"; }
            if (t.Contains("wasted")) { picture = "parts/board_waste"; fix = FixAt.Nothing; return t.Substring(0, t.IndexOf(' ')) + " wasted spots"; }
            if (Is("Hot spot")) { picture = "parts/board_hotspot"; return t.Contains("battery") ? "Chip heats the battery" : "Chip heats the radio"; }
            if (Is("The screen does not fit")) { picture = "parts/size_screen"; fix = FixAt.Screen; return "Screen too big"; }
            if (Is("Fails heat")) { picture = "parts/clock_fast"; fix = FixAt.Chip; return "Much too hot"; }
            if (Is("Runs hot")) { picture = "parts/clock_fast"; fix = FixAt.Chip; return "Too hot: the chip slows"; }
            if (Is("Cool and quiet")) { picture = "icons/stat_heat"; return "Stays cool: a bonus"; }
            return Client.App.Words.Short(t, 6);
        }

        // ---------------------------------------------------------------- evaluation

        public static BenchSnap Snap(Game g, Design d)
        {
            var s = new BenchSnap { G = g, D = d, Year = g.Year };
            s.B = g.Evaluate(d);
            s.Band = Market.BandOf(d.PlannedPrice, g.Year);
            var shelf = g.ShelfAt(d.PlannedPrice);   // what buyers at this price compare it with
            s.Med = shelf.Medians;
            s.Omega = shelf.Omega;
            s.Qx = Rating.Qx(s.B.Axis, s.Med, s.Omega, s.R);
            // the centre is today's rating (§8.5); the free focus group sets the width (±1.5)
            s.EstMid = g.RateNow(d, d.PlannedPrice).R;
            s.EstWidth = g.FocusGroup(d, d.PlannedPrice, 0).Value;
            s.Tooling = g.ToolingCost(s.B.PartCount);
            s.ProtoWeeks = g.PrototypeWeeks(d);
            s.CanAffordTooling = g.CanSpend(s.Tooling);
            s.Comfort = Defs.Segments[(int)s.Band].MassComfort2000 - 2 * (g.Year - Defs.StartYear);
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
            Bench.Footprint(k, d, g.S.MiniPicks, out fw, out fh);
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
            var line = LineOf(k);
            bp.Tier = line.HasValue ? d.Gen(line.Value) : 1;
            return bp;
        }

        // ---------------------------------------------------------------- grid helpers

        /// <summary>A grid of placement indices (-1 free, -3 the hinge of a folding phone) from the parts alone, skipping one index.</summary>
        public static int[] PartGrid(Design d, int cols, int rows, int ignore = -1)
        {
            var grid = new int[cols * rows];
            for (int i = 0; i < grid.Length; i++) grid[i] = -1;
            int hinge = Bench.HingeRow(d);
            if (hinge >= 0 && hinge < rows) for (int x = 0; x < cols; x++) grid[hinge * cols + x] = -3;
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
                {
                    int c = grid[yy * cols + xx];
                    if (c == -3) { why = "Not across the hinge"; return false; }
                    if (c >= 0) { why = "There is a part already"; return false; }
                }
            return true;
        }

        /// <summary>The placement rule a footprint would break there, in a few words, or null. Core judges; sideways: the phone's top is on the left.</summary>
        public static string SpotProblem(PartKind k, Design d, int cols, int rows, int x, int y, int w, int h, bool sideways)
        {
            if (Bench.SpotOk(k, d, x, y, w, h, cols, rows)) return null;
            int hinge = Bench.HingeRow(d);
            if (hinge >= 0 && y <= hinge && y + h > hinge) return "Not across the hinge";
            if (k == PartKind.Camera) return sideways ? "The camera goes near the left end" : "The camera goes near the top";
            switch (Defs.Part(k).Edge)
            {
                case EdgeRule.TopOrBottom: return sideways ? "The radio goes at the left or right end" : "The radio goes at the top or bottom";
                case EdgeRule.TopRow: return sideways ? "This one goes at the left end" : "This one goes in the top row";
                default: return "This one goes at an edge";
            }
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
            BenchWords.Settle(d);
            if (d.BatteryX >= cols) d.BatteryX = cols - 1;
            if (d.BatteryY >= rows) d.BatteryY = rows - 1;
            KeepBattery(d);
        }

        // ---------------------------------------------------------------- presets (§5.7 builder call)

        public static readonly string[] PresetNames = { "Brick", "Everyday", "Slim" };

        public static readonly string[] PresetBlurbs =
        {
            "Big, cheap and it talks for days.",
            "A bit of everything. A safe start.",
            "Thin and light. A smaller battery.",
        };
        public static readonly string[] PresetPic = { "parts/preset_brick", "parts/preset_everyday", "parts/preset_slim" };

        /// <summary>The company can build touch phones: new phones start as one.</summary>
        public static bool TouchEra(Game g) { return g.BestGen(LineId.Body) >= 6 && g.BestGen(LineId.Screen) >= 6; }

        public static string PresetPicture(Game g, int i) { return TouchEra(g) ? BenchArt.LineKey(LineId.Body, i == 0 ? 6 : i == 1 ? g.BestGen(LineId.Body) : Mathf.Min(8, g.BestGen(LineId.Body))) : PresetPic[i]; }

        /// <summary>Turns a new, unlocked template into a glass phone of the same character: thick, everyday or thin.</summary>
        public static void ToTouch(Game g, Design d, int i)
        {
            string error;
            if (!TouchEra(g) || !g.SetShape(d, InputKind.Touch, out error)) return;
            double wMin, wMax, hMin, hMax, tMin, tMax;
            Bench.BodyLimits(d.BodyTier, Bench.Strong(d, LineId.Body), d.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            if (i == 0) { d.W = wMax; d.T = Math.Min(tMax, Math.Ceiling(tMin + 4)); }
            else if (i == 2) { d.W = wMin + 2; d.T = Math.Ceiling(tMin * 2) / 2; }
            d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Floor(Bench.MaxDiagonal(d, d.DisplayTier) * 10) / 10);
            Bench.AutoArrange(d, g.Tech());
        }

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
                Bench.Footprint(k, d, g.S.MiniPicks, out w, out h);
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

        /// <summary>What became of a design, with its picture (null for a draft).</summary>
        public static string Status(Game g, Design d, out string picture)
        {
            var p = ProductOf(g, d);
            picture = null;
            if (p == null) { if (d.Locked) { picture = "icons/state_lock"; return "Built"; } return "Draft"; }
            switch ((ProductStage)p.Stage)
            {
                case ProductStage.Prototyping: picture = "icons/stat_time"; return "Being built";
                case ProductStage.Ready: picture = "icons/state_ok"; return "Ready";
                case ProductStage.OnSale: picture = "icons/stat_sales"; return "On sale";
                case ProductStage.Clearance: picture = "icons/stat_price"; return "Selling off";
                default: picture = "icons/state_lock"; return "Retired";
            }
        }
    }
}
