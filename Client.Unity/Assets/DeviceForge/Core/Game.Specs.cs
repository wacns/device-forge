using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeviceForge.Core
{
    // The spec sheet of a phone (docs/DEPTH.md 3) and what the company and the rivals bring to a bench.
    public sealed partial class Game
    {
        /// <summary>The generation of a line that is really in a phone: a camera counts only when it is on the board.</summary>
        public static int UsedGen(Design d, LineId line) { return line == LineId.Camera && !Bench.Has(d, PartKind.Camera) ? 0 : d.Gen(line); }

        private static string Num(double v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }
        private static string Hours(double h) { return Num(h, h < 100 ? "0.0" : "0") + " h"; }
        private static string Dollars(double v) { return "$" + Num(v, v < 5 ? "0.00" : v < 100 ? "0.0" : "0"); }

        /// <summary>The number of a line on this phone: hours for the battery, inches and brightness for the screen, mm for the body, else the line's own.</summary>
        public static string PhoneNumber(LineId line, Design d, BenchResult b)
        {
            int g = UsedGen(d, line);
            switch (line)
            {
                case LineId.Battery: return Hours(b.Hours);
                case LineId.Screen: return Num(d.Diagonal, "0.0") + "\" " + Lines.Number(line, g, Bench.Strong(d, line));
                case LineId.Body: return Num(d.T, "0.0") + " mm";
                default: return Lines.Number(line, g, Bench.Strong(d, line));
            }
        }

        /// <summary>The one number a Leaner or Refine makes better: watts, hours, grams or dollars.</summary>
        private string SavingNumber(LineId line, StepKind kind, BenchResult b)
        {
            if (line == LineId.Software || line == LineId.Screen && kind == StepKind.Leaner) return Hours(b.Hours);
            if (kind == StepKind.Leaner && line == LineId.Body) return Num(b.Mass, "0.0") + " g";
            if (kind == StepKind.Leaner && (line == LineId.Chip || line == LineId.Network)) return Num(b.LineHeat[(int)line], "0.00") + " W";
            return Dollars(b.LineCost[(int)line] * Defs.ContractMarkup);
        }

        /// <summary>One row a line for a phone, beside the phone it follows (null: none). Cost, heat and draw are the line's own part of this phone.</summary>
        public List<SpecRow> SpecSheet(Design d, Design before)
        {
            var rows = new List<SpecRow>();
            var b = Evaluate(d);
            var was = before != null ? Evaluate(before) : null;
            var band = Market.BandOf(d.PlannedPrice, Year);
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                int g = UsedGen(d, line), best = BestGen(line);
                var def = Lines.Gen(line, Math.Max(g, Math.Min(1, best))) ?? Lines.Gen(line, 1);
                var r = new SpecRow
                {
                    Line = line, Name = Lines.Line(line).Name, Icon = Lines.Line(line).Icon, Picture = def.Picture, Gen = g, BestGen = best, Now = PhoneNumber(line, d, b),
                    Cost = b.LineCost[i] * Defs.ContractMarkup, Heat = b.LineHeat[i], Draw = b.LineDraw[i],
                };
                if (before != null) { r.Before = PhoneNumber(line, before, was); r.Change = Better(line, d, b, before, was); }
                if (best > g)
                {
                    var next = With(d, line, best);
                    r.Next = line == LineId.Body ? Lines.Number(line, best, StepsOwned(line, best, StepKind.Stronger)) : PhoneNumber(line, next, Evaluate(next));
                }
                r.Best = Suggest(line, d);
                foreach (var m in Rating.MustHaves)
                {
                    if (m.Line != line || !m.Bands[(int)band] || Year + 1 < m.Year) continue;
                    r.Expected = true;
                    if (Year >= m.Year && !m.Met(d, b)) r.Missing = true;
                }
                rows.Add(r);
            }
            return rows;
        }

        /// <summary>-1, 0 or 1: whether a line got worse, stayed or got better for the person who buys the phone.</summary>
        private static int Better(LineId line, Design d, BenchResult b, Design old, BenchResult was)
        {
            double diff;
            switch (line)
            {
                case LineId.Battery: diff = Math.Round(b.Hours, 1) - Math.Round(was.Hours, 1); break;
                case LineId.Body: diff = old.T - d.T; break;
                case LineId.Screen:
                    diff = Value(line, d) - Value(line, old);
                    if (Math.Abs(diff) < 1e-9) diff = d.Diagonal - old.Diagonal;
                    break;
                default: diff = Value(line, d) - Value(line, old); break;
            }
            return Math.Abs(diff) < 1e-9 ? 0 : Math.Sign(diff);
        }

        private static double Value(LineId line, Design d)
        {
            var g = Lines.Gen(line, UsedGen(d, line));
            return g == null ? 0 : g.Value * (1 + 0.1 * Bench.Strong(d, line));
        }

        /// <summary>The step to show first on a line: the breakthrough when it can start now, else the cheaper small one, else what comes next.</summary>
        private Upgrade Suggest(LineId line, Design d)
        {
            var big = Big(line, d);
            if (big != null && big.CanBuy) return big;
            return Small(line, StepKind.Stronger, d) ?? Small(line, StepKind.Leaner, d) ?? big ?? Small(line, StepKind.Refine, d);
        }

        /// <summary>The phone a design follows, to compare with; null when it follows none.</summary>
        public Design BeforeOf(Design d)
        {
            if (d == null || d.PredecessorId < 0) return null;
            var p = ProductById(d.PredecessorId);
            return p != null ? p.Design : DesignById(d.PredecessorId);
        }

        // ---------------------------------------------------------------- changing a design

        private static void SetTier(Design d, LineId line, int gen)
        {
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
        }

        /// <summary>
        /// Puts an owned generation into an unlocked design, with the small upgrades it had. The camera grows on the board
        /// where it sits; the player still puts a first one in by hand.
        /// </summary>
        public bool SetGen(Design d, LineId line, int gen, out string error)
        {
            error = null;
            if (d == null || d.Locked) { error = "This phone is already built"; return false; }
            if (gen > BestGen(line) || gen < (line == LineId.Camera ? 0 : 1)) { error = "Not invented yet"; return false; }
            if (line == LineId.Body && gen < Design.BodyFor(d.Input)) { error = Defs.InputNames[d.Input] + " needs " + Lines.Gen(line, Design.BodyFor(d.Input)).Name; return false; }
            if (line == LineId.Screen && gen < Bench.ScreenFor(d.Input)) { error = Defs.InputNames[d.Input] + " needs " + Lines.Gen(line, Bench.ScreenFor(d.Input)).Name; return false; }
            SetTier(d, line, gen);
            if (line == LineId.Camera)
            {
                if (gen == 0) { d.Parts.RemoveAll(p => p.Kind == (int)PartKind.Camera); d.Flash = false; }
                else RefitCamera(d);
            }
            Refresh(d);
            if (line == LineId.Body || line == LineId.Screen) FitBody(d);
            return true;
        }

        /// <summary>Gives a camera on the board the size its lenses need: where it is, else the nearest free place, else where it is, for the player to sort out.</summary>
        private void RefitCamera(Design d)
        {
            var c = d.Parts.Find(p => p.Kind == (int)PartKind.Camera);
            if (c == null) return;
            int w, h, cols = Bench.Cols(d), rows = Bench.Rows(d);
            Bench.Footprint(PartKind.Camera, d, S.MiniPicks, out w, out h);
            if (c.W == w && c.H == h || c.W == h && c.H == w) return;
            Placement best = null;
            int far = int.MaxValue;
            for (int y = 0; y + h <= rows; y++)
                for (int x = 0; x + w <= cols; x++)
                {
                    if (!Bench.SpotOk(PartKind.Camera, d, x, y, w, h, cols, rows)) continue;
                    bool free = true;
                    foreach (var p in d.Parts) if (p != c && p.X < x + w && x < p.X + p.W && p.Y < y + h && y < p.Y + p.H) free = false;
                    int dist = Math.Abs(x - c.X) + Math.Abs(y - c.Y);
                    if (free && dist < far) { far = dist; best = new Placement { X = x, Y = y }; }
                }
            c.W = w; c.H = h;
            if (best != null) { c.X = best.X; c.Y = best.Y; }
            else { c.X = Math.Max(0, Math.Min(c.X, cols - w)); c.Y = Math.Max(0, Math.Min(c.Y, Bench.CameraRows(d.Input) - h)); }
        }

        /// <summary>Holds a body inside what it can be built in, and the picture inside the body.</summary>
        private static void FitBody(Design d)
        {
            double wMin, wMax, hMin, hMax, tMin, tMax;
            Bench.BodyLimits(d.BodyTier, Bench.Strong(d, LineId.Body), d.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            d.W = Rating.Clamp(d.W, wMin, wMax); d.H = Rating.Clamp(d.H, hMin, hMax); d.T = Rating.Clamp(d.T, tMin, tMax);
            d.Diagonal = Math.Max(Defs.MinDiagonal, Math.Min(d.Diagonal, Math.Floor(Bench.MaxDiagonal(d, d.DisplayTier) * 10 + 1e-6) / 10));
        }

        /// <summary>
        /// Changes the shape of an unlocked design. Between keypads the board stays; to touch or fold and back the keys leave
        /// or return: the body takes the new shape's sizes, parts that cannot come along go, and the rest is packed again.
        /// </summary>
        public bool SetShape(Design d, InputKind shape, out string error)
        {
            error = null;
            if (d == null || d.Locked) { error = "This phone is already built"; return false; }
            int s = (int)shape;
            if (s < 0 || s > (int)InputKind.Fold) { error = "No such shape"; return false; }
            int body = Design.BodyFor(s), screen = Bench.ScreenFor(s);
            if (BestGen(LineId.Body) < body) { error = "Needs " + Lines.Gen(LineId.Body, body).Name; return false; }
            if (BestGen(LineId.Screen) < screen) { error = "Needs " + Lines.Gen(LineId.Screen, screen).Name; return false; }
            bool moved = Bench.Glass(s) != Bench.Glass(d.Input) || s == (int)InputKind.Fold != (d.Input == (int)InputKind.Fold);
            d.Input = s;
            if (d.BodyTier < body) d.BodyTier = Bench.Glass(s) ? Math.Max(body, BestGen(LineId.Body)) : body;
            if (d.DisplayTier < screen) d.DisplayTier = BestGen(LineId.Screen);
            d.Repair();
            Refresh(d);
            if (moved)
            {
                double wMin, wMax, hMin, hMax, tMin, tMax;
                Bench.BodyLimits(d.BodyTier, Bench.Strong(d, LineId.Body), s, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
                bool glass = Bench.Glass(s);
                d.W = glass ? s == (int)InputKind.Fold ? 70 : 66 : 50;
                d.H = glass ? s == (int)InputKind.Fold ? 150 : Math.Min(140, hMax) : 115;
                d.T = glass ? Math.Ceiling((tMin + 2) * 2) / 2 : 18;
                d.Diagonal = 99;
                d.Parts.RemoveAll(p => Bench.PartRule((PartKind)p.Kind, d) != null);
                d.Parts.RemoveAll(p => Bench.PartRule((PartKind)p.Kind, d) != null);   // the face key goes with the front camera
            }
            FitBody(d);
            if (moved) Bench.AutoArrange(d, Tech());
            return true;
        }

        /// <summary>Copies today's small upgrades into an unlocked player design, and gets a camera ready to drag in. Phones already built never change.</summary>
        public void Refresh(Design d)
        {
            if (d == null || d.Locked || d.Owner >= 0) return;
            if (!Bench.Has(d, PartKind.Camera)) d.CameraTier = BestGen(LineId.Camera);
            for (int i = 0; i < Lines.Count; i++)
            {
                int key = TechKey((LineId)i, Math.Max(0, Math.Min(15, d.Gen((LineId)i))));
                d.Strong[i] = S.Tech.Strong[key]; d.Lean[i] = S.Tech.Lean[key]; d.Refine[i] = S.Tech.Refine[key];
            }
        }

        private void RefreshAll() { foreach (var d in S.Designs) Refresh(d); }

        /// <summary>Fits Flash (5) or Splash seal (10); the other extras are placed on the board.</summary>
        public bool FitExtra(Design d, int extraId, bool on, out string error)
        {
            error = null;
            if (d == null || d.Locked) { error = "This phone is already built"; return false; }
            if (extraId != Lines.FlashId && extraId != Lines.SealId) { error = "Drag it onto the board"; return false; }
            if (on && !S.Tech.Extras.Contains(extraId)) { error = "Not invented yet"; return false; }
            if (extraId == Lines.SealId) { d.Seal = on; return true; }
            if (on && !Bench.Has(d, PartKind.Camera)) { error = "The flash needs a camera"; return false; }
            d.Flash = on;
            return true;
        }

        /// <summary>Something in a design the company cannot make, or null.</summary>
        private string NotOwned(Design d)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (UsedGen(d, (LineId)i) > BestGen((LineId)i)) return Lines.Gen((LineId)i, d.Gen((LineId)i)).Name + " is not invented yet";
            foreach (var p in d.Parts)
            {
                var x = p.Kind >= 0 && p.Kind < Defs.Parts.Length ? Lines.ExtraOf((PartKind)p.Kind) : null;
                if (x != null && !S.Tech.Extras.Contains(x.Id)) return x.Name + " is not invented yet";
            }
            if (d.Flash && !S.Tech.Extras.Contains(Lines.FlashId) || d.Seal && !S.Tech.Extras.Contains(Lines.SealId)) return "One of the extras is not invented yet";
            return null;
        }

        // ---------------------------------------------------------------- what the company and the rivals bring to a bench

        public TechContext Tech()
        {
            var tc = TechContext.Basic(Year);
            for (int i = 0; i < Lines.Count; i++) tc.Mastery[i] = MasteryLevel((LineId)i);
            tc.MiniPicks = S.MiniPicks;
            if (HasTalent("Thermal Whisperer")) tc.CoolingBonus = 0.08;
            tc.Packer = HasTalent("Packer");
            tc.FrugalTrack = FrugalPart();
            return tc;
        }

        /// <summary>The part family that is 4% cheaper: an old lead's own, Ravi's chips, else the screen.</summary>
        private TrackId? FrugalPart()
        {
            if (!HasTalent("Frugal")) return null;
            foreach (var l in S.Leads) if (l.Trait == "Frugal") return FrugalFamily(l);
            int talent = Defs.TalentIndex("Frugal");
            foreach (var p in S.People.All)
                if (p.Here && p.Talent == talent) return p.Cast >= 0 && p.Cast < Defs.Cast.Length && Defs.Cast[p.Cast].Name.StartsWith("Ravi") ? TrackId.Silicon : TrackId.Display;
            return TrackId.Display;
        }

        /// <summary>What stands around a rival's design in a week: the year only. Its parts are in the design.</summary>
        public TechContext RivalTech(int rival, int week) { return TechContext.Basic(Market.YearOf(Math.Max(0, week))); }

        /// <summary>The highest tier whose date has passed at the given week (0.2.0 name of Lines.Frontier).</summary>
        public static int Frontier(TrackId t, int week) { var line = Defs.LineOf(t); return line == null ? 1 : Lines.Frontier(line.Value, week); }

        public BenchResult Evaluate(Design d) { return Bench.Evaluate(d, d.Owner >= 0 ? RivalTech(d.Owner, S.Week) : Tech()); }

        // ---------------------------------------------------------------- how well the company knows a part

        /// <summary>Phones the company shipped with a generation of a line.</summary>
        public long UnitsWith(LineId line, int gen) { return gen >= 0 && gen < 16 ? S.Tech.Units[TechKey(line, gen)] : 0; }

        private static readonly long[] MasteryAt = { 20_000, 80_000, 250_000, 750_000, 2_000_000 };

        /// <summary>0 to 5, from the units shipped with the newest generation and the one before it.</summary>
        public int MasteryLevel(LineId line)
        {
            int top = BestGen(line), lvl = 0;
            long units = UnitsWith(line, top) + (top > 1 ? UnitsWith(line, top - 1) : 0);
            foreach (var x in MasteryAt) if (units >= x) lvl++;
            return lvl;
        }

        /// <summary>Counts sold phones towards every line in them. Call it for every sale: shops and bulk orders.</summary>
        private void CountShipped(Design d, int units)
        {
            for (int i = 0; i < Lines.Count; i++)
            {
                int g = UsedGen(d, (LineId)i);
                if (g > 0 && g < 16) S.Tech.Units[TechKey((LineId)i, g)] += units;
            }
        }

        public long UnitsWithTier(TrackId t, int tier) { var line = Defs.LineOf(t); return line == null ? 0 : UnitsWith(line.Value, tier); }
        public int MasteryLevel(TrackId t) { var line = Defs.LineOf(t); return line == null ? 0 : MasteryLevel(line.Value); }

        /// <summary>The generations a design uses under the 0.2.0 track names.</summary>
        public int[] TiersUsed(Design d, bool player)
        {
            var t = new int[Defs.TrackCount];
            for (int i = 0; i < t.Length; i++) { var line = Defs.LineOf((TrackId)i); t[i] = line == null ? 1 : d.Gen(line.Value); }
            return t;
        }

        /// <summary>The parts whose first use anywhere, or in this company, counts: chip, screen, camera, battery and network.</summary>
        private static readonly LineId[] PartLines = { LineId.Chip, LineId.Screen, LineId.Camera, LineId.Battery, LineId.Network };

        /// <summary>Parts in a design that the company never shipped: they take longer and fail more. The starting parts do not count.</summary>
        private int NewParts(Design d)
        {
            int n = 0;
            foreach (var line in PartLines)
            {
                int g = UsedGen(d, line);
                if (g > (line == LineId.Camera ? 0 : 1) && UnitsWith(line, g) == 0) n++;
            }
            return n;
        }
    }
}
