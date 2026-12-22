using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>What the company knows and owns that changes how a design evaluates (§5.4).</summary>
    public struct TechContext
    {
        public int Year;
        public int FirmwareTier;          // 1 in the slice
        public int ProcessTier;
        public int AssemblyTier;
        public int[] Mastery;             // per track, 0..5
        public List<int> MiniPicks;       // PartKind values miniaturised
        public double FactoryFactor;      // 1.12 contract maker
        public double AxisBonus;          // Chief Engineer: +1% per 2 skill
        // lead traits (§11.1); the zero value means "no effect", so default(TechContext) and rivals are unchanged
        public double CoolingBonus;       // Thermal Whisperer: cooling +8% (0.08)
        public bool Packer;               // Packer: auto-arrange tries more layouts
        public TrackId? FrugalTrack;      // Frugal: unit cost -4% on this part family

        public static TechContext Basic(int year)
        {
            return new TechContext { Year = year, FirmwareTier = 1, ProcessTier = 1, AssemblyTier = 1, Mastery = new int[6], MiniPicks = new List<int>(), FactoryFactor = Defs.ContractMarkup, AxisBonus = 0 };
        }
    }

    public enum Severity { Hard = 0, Soft = 1, Info = 2, Bonus = 3 }

    public struct Issue
    {
        public Severity Severity;
        public string Text;
        public int Part;          // placement index, -1 none
        public Issue(Severity s, string text, int part = -1) { Severity = s; Text = text; Part = part; }
    }

    /// <summary>Everything the bench gauges show for one design (§5.4). Pure output of <see cref="Bench.Evaluate"/>.</summary>
    public sealed class BenchResult
    {
        public int Cols, Rows;
        public int[] Grid;                    // cols*rows: placement index, -2 battery, -1 free
        public int BatX, BatY, BatW, BatH;    // battery rectangle (BatW = 0: none)
        public int BatteryCells, DeadCells, PartCells;
        public double Wh, Draw, Hours, Heat, Cooling, Mass, Surface;
        public double ScreenAreaCm2, MaxFitDiagonal;
        public double Volume;                 // cm3, the whole body: what a pocket has to hold
        public double UnitCost, PartsCost, AssemblyCost;
        public double[] Axis = new double[5];
        public double ThrottleFactor = 1;     // PERF multiplier
        public bool CoolQuiet;
        public double ThrottleContext;        // 0, -0.25 or -0.5 (rating C term)
        public int HotSpots;
        public bool BatteryHotSpot;
        public double DefectMultiplier = 1;   // x1.5 when throttling
        public int PartCount;                 // distinct parts for tooling and assembly
        public List<Issue> Issues = new List<Issue>();
        public List<KeyValuePair<string, double>> CostLines = new List<KeyValuePair<string, double>>();
        public bool Legal { get { foreach (var i in Issues) if (i.Severity == Severity.Hard) return false; return true; } }
        public double HeatRatio { get { return Cooling > 0 ? Heat / Cooling : 99; } }
    }

    /// <summary>
    /// The bench model (§5): board geometry, battery fill, fit rules, power, heat, mass, unit cost
    /// and axis points. Deterministic and allocation-light; rivals' designers call it too.
    /// </summary>
    public static class Bench
    {
        public static int Cols(Design d) { return Math.Max(1, (int)Math.Floor((d.W - 6) / Defs.CellMm)); }

        public static int Rows(Design d)
        {
            double zone = Defs.InputZoneMm[Math.Max(0, Math.Min(2, d.Input))];
            return Math.Max(1, (int)Math.Floor((d.H - 10 - zone) / Defs.CellMm));
        }

        /// <summary>The footprint of a part kind, after the company's miniaturise picks (§6.3).</summary>
        public static void Footprint(PartKind k, List<int> miniPicks, out int w, out int h)
        {
            var def = Defs.Part(k);
            w = def.FootW; h = def.FootH;
            if (miniPicks != null && miniPicks.Contains((int)k))
            {
                if (k == PartKind.Soc) { w = 2; h = 1; }
                else if (k == PartKind.Radio) { w = 1; h = 2; }
                else if (k == PartKind.Audio) { w = 1; h = 1; }
            }
        }

        /// <summary>Side of a board cell for an InputKind: 8 mm behind keypads, 14 mm for touch and fold.</summary>
        public static double CellMm(int input) { return input >= (int)InputKind.Touch ? 14 : Defs.CellMm; }

        /// <summary>Height the keys take from the board; none on touch and fold.</summary>
        public static double ZoneMm(int input) { return input >= (int)InputKind.Touch ? 0 : Defs.InputZoneMm[Math.Max(0, input)]; }

        /// <summary>The board row nothing may cross on a folding phone, or -1. STUB: Evaluate does not know touch and fold yet.</summary>
        public static int HingeRow(Design d) { return d.Input == (int)InputKind.Fold ? (int)Math.Floor((d.H - 10) / CellMm(d.Input)) / 2 : -1; }

        /// <summary>The footprint of a part in a design: the camera grows with its lenses, and is smaller on a touch board.</summary>
        public static void Footprint(PartKind k, Design d, List<int> miniPicks, out int w, out int h)
        {
            w = 1; h = 1;
            if ((int)k < Defs.Parts.Length) Footprint(k, miniPicks, out w, out h);
            else if (k == PartKind.AirCharge) w = 2;
            else if (k == PartKind.Camera)
            {
                int lenses = d.CameraTier >= 9 ? 3 : d.CameraTier >= 7 ? 2 : 1, side = d.Input >= (int)InputKind.Touch ? 1 : 2;
                w = lenses * side; h = side;
            }
        }

        public static double ScreenWidthMm(double diag) { return diag * 25.4 * Defs.DisplayAspectW; }
        public static double ScreenHeightMm(double diag) { return diag * 25.4 * Defs.DisplayAspectH; }
        public static double ScreenAreaCm2(double diag) { double dcm = diag * 2.54; return 0.48 * dcm * dcm; }

        /// <summary>The largest diagonal that fits the shell and the display tier (§5.5 rule 5).</summary>
        public static double MaxDiagonal(Design d, int displayTier)
        {
            double bezel = Defs.DisplayBezel(displayTier);
            double zone = Defs.InputZoneMm[Math.Max(0, Math.Min(2, d.Input))];
            double byW = (d.W - 2 * bezel) / (25.4 * Defs.DisplayAspectW);
            double byH = (d.H - zone - 14) / (25.4 * Defs.DisplayAspectH);
            return Math.Max(0, Math.Min(Defs.DisplayMaxDiagonal(displayTier), Math.Min(byW, byH)));
        }

        public static BenchResult Evaluate(Design d, TechContext tc)
        {
            var r = new BenchResult();
            int cols = Cols(d), rows = Rows(d);
            r.Cols = cols; r.Rows = rows;
            r.Grid = new int[cols * rows];
            for (int i = 0; i < r.Grid.Length; i++) r.Grid[i] = -1;

            // ---- chassis limits of the assembly line (§5.2) and the keypad it can fit (§5.3)
            int asm = Math.Max(1, tc.AssemblyTier);
            if (d.W < Defs.WMin(asm) - 1e-9 || d.W > Defs.WMax + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Width " + d.W.ToString("0") + " mm is outside what your assembly line builds (" + Defs.WMin(asm).ToString("0") + "-" + Defs.WMax.ToString("0") + " mm)"));
            if (d.H < Defs.HMin - 1e-9 || d.H > Defs.HMaxCap(asm) + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Height " + d.H.ToString("0") + " mm is outside what your assembly line builds (" + Defs.HMin.ToString("0") + "-" + Defs.HMaxCap(asm).ToString("0") + " mm)"));
            if (d.T < Defs.TMin(asm) - 1e-9 || d.T > Defs.TMax + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Thickness " + d.T.ToString("0.0") + " mm is outside what your assembly line builds (" + Defs.TMin(asm).ToString("0.0") + "-" + Defs.TMax.ToString("0") + " mm)"));
            int input = Math.Max(0, Math.Min(2, d.Input));
            if (Defs.InputAssemblyTier[input] > asm)
                r.Issues.Add(new Issue(Severity.Hard, "The " + Defs.InputNames[input].ToLowerInvariant() + " needs Assembly t" + Defs.InputAssemblyTier[input] + " (" + Defs.Tier(TrackId.Assembly, Defs.InputAssemblyTier[input]).Name + ")"));

            // ---- placement: bounds, overlap, footprint and edge rules (rules 1-4)
            int socCount = 0, radioCount = 0;
            var seenKinds = new bool[Defs.Parts.Length];
            for (int pi = 0; pi < d.Parts.Count; pi++)
            {
                var p = d.Parts[pi];
                var kind = (PartKind)p.Kind;
                var def = Defs.Part(kind);
                int fw, fh;
                Footprint(kind, tc.MiniPicks, out fw, out fh);
                // a part placed before a miniaturise pick keeps its catalogue size and stays legal
                bool footOk = (p.W == fw && p.H == fh) || (p.W == fh && p.H == fw) || (p.W == def.FootW && p.H == def.FootH) || (p.W == def.FootH && p.H == def.FootW);
                if (!footOk) { r.Issues.Add(new Issue(Severity.Hard, def.Name + " has the wrong size", pi)); continue; }
                if (seenKinds[p.Kind] && kind != PartKind.Soc && kind != PartKind.Radio)
                    r.Issues.Add(new Issue(Severity.Hard, "Only one " + def.Name + " per device", pi));
                seenKinds[p.Kind] = true;
                if (kind == PartKind.Soc) socCount++;
                if (kind == PartKind.Radio) radioCount++;
                if (p.X < 0 || p.Y < 0 || p.X + p.W > cols || p.Y + p.H > rows)
                {
                    r.Issues.Add(new Issue(Severity.Hard, def.Name + " sticks out of the board", pi));
                    continue;
                }
                bool overlap = false;
                for (int y = p.Y; y < p.Y + p.H; y++)
                    for (int x = p.X; x < p.X + p.W; x++)
                    {
                        int c = y * cols + x;
                        if (r.Grid[c] >= 0) overlap = true; else r.Grid[c] = pi;
                    }
                if (overlap) r.Issues.Add(new Issue(Severity.Hard, def.Name + " overlaps another part", pi));
                bool top = p.Y == 0, bottom = p.Y + p.H == rows, left = p.X == 0, right = p.X + p.W == cols;
                if (def.Edge == EdgeRule.TopOrBottom && !(top || bottom))
                    r.Issues.Add(new Issue(Severity.Hard, "No signal path: the radio must touch the top or bottom edge", pi));
                if (def.Edge == EdgeRule.AnyEdge && !(top || bottom || left || right))
                    r.Issues.Add(new Issue(Severity.Hard, def.Name + " needs an opening in the shell: put it on an edge", pi));
            }
            if (socCount != 1) r.Issues.Add(new Issue(Severity.Hard, socCount == 0 ? "No SoC: the device has no brain" : "Only one SoC per device"));
            if (radioCount != 1) r.Issues.Add(new Issue(Severity.Hard, radioCount == 0 ? "No radio: a handset needs one" : "Only one radio per device"));

            // ---- battery: the largest free rectangle containing the anchor (rule 6)
            if (d.BatteryX >= 0 && d.BatteryY >= 0 && d.BatteryX < cols && d.BatteryY < rows && r.Grid[d.BatteryY * cols + d.BatteryX] == -1)
            {
                LargestRect(r.Grid, cols, rows, d.BatteryX, d.BatteryY, out r.BatX, out r.BatY, out r.BatW, out r.BatH);
                for (int y = r.BatY; y < r.BatY + r.BatH; y++)
                    for (int x = r.BatX; x < r.BatX + r.BatW; x++) r.Grid[y * cols + x] = -2;
            }
            r.BatteryCells = r.BatW * r.BatH;
            if (r.BatteryCells < Defs.MinBatteryCells) r.Issues.Add(new Issue(Severity.Hard, "No room for a battery: it needs a rectangle of 6 or more free cells"));
            for (int i = 0; i < r.Grid.Length; i++)
            {
                if (r.Grid[i] == -1) r.DeadCells++;
                else if (r.Grid[i] >= 0) r.PartCells++;
            }
            if (r.DeadCells > 0) r.Issues.Add(new Issue(Severity.Info, r.DeadCells + (r.DeadCells == 1 ? " cell wasted" : " cells wasted")));

            // ---- hot spots (rule 9): SoC orthogonally adjacent to the radio or the battery
            for (int pi = 0; pi < d.Parts.Count; pi++)
            {
                if (d.Parts[pi].Kind != (int)PartKind.Soc) continue;
                bool nearRadio = false, nearBattery = false;
                var p = d.Parts[pi];
                for (int y = p.Y; y < p.Y + p.H; y++)
                    for (int x = p.X; x < p.X + p.W; x++)
                    {
                        CheckNeighbour(r, d, x + 1, y, ref nearRadio, ref nearBattery);
                        CheckNeighbour(r, d, x - 1, y, ref nearRadio, ref nearBattery);
                        CheckNeighbour(r, d, x, y + 1, ref nearRadio, ref nearBattery);
                        CheckNeighbour(r, d, x, y - 1, ref nearRadio, ref nearBattery);
                    }
                if (nearRadio) { r.HotSpots++; r.Issues.Add(new Issue(Severity.Soft, "Hot spot: SoC next to the radio (+0.15 W)", pi)); }
                if (nearBattery) { r.HotSpots++; r.BatteryHotSpot = true; r.Issues.Add(new Issue(Severity.Soft, "Hot spot: SoC next to the battery (+0.15 W, stamina -5%)", pi)); }
            }

            // ---- display fit (rule 5)
            r.MaxFitDiagonal = MaxDiagonal(d, d.DisplayTier);
            double diag = Math.Max(Defs.MinDiagonal, d.Diagonal);
            if (diag > r.MaxFitDiagonal + 1e-9) r.Issues.Add(new Issue(Severity.Hard, "The screen does not fit: largest diagonal here is " + r.MaxFitDiagonal.ToString("0.0") + "\""));
            double area = ScreenAreaCm2(diag);
            r.ScreenAreaCm2 = area;

            // ---- tier scalings
            int st = Math.Max(1, d.SocTier), rt = Math.Max(1, d.RadioTier), dt = Math.Max(1, d.DisplayTier), ct = Math.Max(1, d.CellsTier);
            double clock = Math.Max(Defs.MinClock, Math.Min(Defs.MaxClock, d.Clock));
            double socPts = Math.Pow(1.40, st - 1), socCost = Math.Pow(1.10, st - 1);
            double proc = Math.Pow(0.80, Math.Max(1, tc.ProcessTier) - 1);
            double socHeat = 0.55 * Math.Pow(1.25, st - 1) * proc * clock * clock;
            double socDraw = 0.14 * Math.Pow(1.15, st - 1) * proc * Math.Pow(clock, 1.5);
            double radPts = Math.Pow(1.40, rt - 1), radCost = Math.Pow(1.10, rt - 1);
            double radHeat = 0.30 * Math.Pow(1.15, rt - 1), radDraw = 0.10 * Math.Pow(1.10, rt - 1);
            double dspPts = Math.Pow(1.40, dt - 1), dspCost = Math.Pow(1.10, dt - 1);

            bool hasSoc = socCount >= 1, hasRadio = radioCount >= 1;
            bool hasAudio = seenKinds[(int)PartKind.Audio], hasVib = seenKinds[(int)PartKind.Vibration], hasIr = seenKinds[(int)PartKind.IrPort];

            // ---- surface, cooling, battery
            double Wc = d.W / 10.0, Hc = d.H / 10.0, Tc = d.T / 10.0;
            r.Surface = 2 * (Wc * Hc + Wc * Tc + Hc * Tc);
            r.Volume = Wc * Hc * Tc;
            r.Cooling = Defs.CoolingPerCm2 * r.Surface * Defs.ShellDissipation * (1 + tc.CoolingBonus);
            r.Wh = r.BatteryCells * 0.64 * Math.Max(0, (d.T - 5) / 10.0) * Defs.CellDensity(ct);

            // ---- power and heat
            double draw = Defs.BaseDraw;
            double heat = 0;
            if (hasSoc) { draw += socDraw; heat += socHeat; }
            if (hasRadio) { draw += radDraw; heat += radHeat; }
            draw += area * Defs.DisplayDrawPerCm2; heat += area * Defs.DisplayHeatPerCm2;
            if (hasAudio) draw += Defs.Part(PartKind.Audio).Draw1;
            if (hasVib) { draw += 0.01; heat += 0.02; }
            if (hasIr) { draw += 0.01; heat += 0.01; }
            heat += Defs.HotSpotHeat * r.HotSpots;
            int fwt = Math.Max(1, tc.FirmwareTier);
            draw *= (1 - 0.02 * fwt);
            r.Draw = draw; r.Heat = heat;
            r.Hours = draw > 0 ? r.Wh / draw : 0;

            // heat rules 7, 8, 10
            if (r.Heat > 1.4 * r.Cooling) r.Issues.Add(new Issue(Severity.Hard, "Fails heat certification: heat is over 140% of cooling"));
            else if (r.Heat > r.Cooling)
            {
                r.ThrottleFactor = Math.Pow(r.Cooling / r.Heat, 1.5);
                r.ThrottleContext = r.Heat > 1.2 * r.Cooling ? -0.5 : -0.25;
                r.DefectMultiplier = 1.5;
                r.Issues.Add(new Issue(Severity.Soft, "Runs hot: throttles to " + (r.ThrottleFactor * 100).ToString("0") + "%"));
            }
            if (r.Cooling >= 1.25 * r.Heat) { r.CoolQuiet = true; r.Issues.Add(new Issue(Severity.Bonus, "Cool and quiet: x1.03 on every axis")); }

            // ---- mass
            double shellMass = Defs.ShellMassPerCm2 * r.Surface;
            double partsMass = Defs.InputMass[Math.Max(0, Math.Min(2, d.Input))] + area * Defs.DisplayMassPerCm2;
            if (hasSoc) partsMass += 2;
            if (hasRadio) partsMass += 4;
            if (hasAudio) partsMass += 2;
            if (hasVib) partsMass += 2;
            if (hasIr) partsMass += 1;
            r.Mass = shellMass + partsMass + r.Wh * Defs.CellMassPerWh(ct);

            // ---- unit cost (deflation and mastery per part)
            int year = tc.Year;
            double Def(TrackId? t, int tier)
            {
                int intro = t.HasValue ? Defs.Tier(t.Value, tier).Year : Defs.StartYear;
                double defl = Defs.Deflation(year - intro);
                double mast = t.HasValue && tc.Mastery != null ? 1 - 0.02 * tc.Mastery[(int)t.Value] : 1;
                double frugal = t.HasValue && tc.FrugalTrack.HasValue && tc.FrugalTrack.Value == t.Value ? 0.96 : 1;
                return defl * mast * frugal;
            }
            double parts = 0;
            void Line(string name, double cost) { parts += cost; r.CostLines.Add(new KeyValuePair<string, double>(name, cost)); }
            int count = 0;
            if (hasSoc) { Line("SoC", Defs.Part(PartKind.Soc).Cost1 * socCost * Def(TrackId.Silicon, st)); count++; }
            if (hasRadio) { Line("Radio", 10 * radCost * Def(TrackId.Radio, rt)); count++; }
            double dspCostVal = (Defs.DisplayBase + (Defs.DisplayTechPerCm2 + Defs.DisplayDensityPerCm2) * area) * dspCost;
            Line("Display", dspCostVal * Def(TrackId.Display, dt)); count++;
            if (hasAudio) { Line("Audio", 2 * Def(null, 1)); count++; }
            if (hasVib) { Line("Vibration", 1 * Def(null, 1)); count++; }
            if (hasIr) { Line("IR port", 2 * Def(null, 1)); count++; }
            if (r.BatteryCells > 0) { Line("Battery", r.Wh * Defs.CellCostPerWh(ct) * Def(TrackId.Cells, ct)); count++; }
            Line("Shell", Defs.ShellCostPerCm2 * r.Surface * Def(null, 1)); count++;
            Line("Input", Defs.InputCost * Def(null, 1)); count++;
            count++; // firmware counts as a placed part (§5.4 builder call)
            r.PartCount = count;
            r.AssemblyCost = Defs.AssemblyBase + Defs.AssemblyPerPart * count;
            r.CostLines.Add(new KeyValuePair<string, double>("Assembly", r.AssemblyCost));
            r.PartsCost = parts + r.AssemblyCost;
            r.UnitCost = r.PartsCost * tc.FactoryFactor;

            // ---- axis points (§5.1, §5.3)
            double perf = 0, screen = 0, build = 0, feat = 0;
            if (hasSoc)
            {
                double core = Defs.SocCoreCost * Defs.SocRatio * socPts * clock;
                double mem = Defs.SocMemCost * Defs.SocRatio * socPts;
                perf += core + 0.6 * mem;
                feat += 0.4 * mem;
            }
            if (hasRadio)
            {
                double rp = Defs.RadioPoints1 * radPts;
                perf += Defs.RadioPerfShare * rp;
                feat += (1 - Defs.RadioPerfShare) * rp;
            }
            double tech = (Defs.DisplayBase + Defs.DisplayTechPerCm2 * area) * Defs.DisplayTechRatio;
            double dens = Defs.DisplayDensityPerCm2 * area * Defs.DisplayDensityRatio;
            screen += (tech + dens) * dspPts;
            if (hasAudio) feat += Defs.AudioFeat;
            if (hasVib) feat += Defs.VibrationFeat;
            if (hasIr) feat += Defs.IrFeat;
            feat += Defs.InputFeat;
            feat += 4 * fwt;   // firmware
            double stamina = 4 * r.Hours * (r.BatteryHotSpot ? 1 - Defs.HotSpotStaminaLoss : 1);

            double shellPts = Defs.ShellCostPerCm2 * r.Surface * Defs.ShellRatio;
            double thin = 1 + 0.04 * (Defs.TRef(year) - d.T);
            double comfort = Market.AtPrice(d.PlannedPrice, year, b => Defs.Segments[(int)b].MassComfort2000) - 2 * (year - Defs.StartYear);
            double massFactor = Math.Max(0.5, 1 - 0.002 * Math.Max(0, r.Mass - comfort));
            build = shellPts * thin * massFactor;

            double all = (1 + 0.02 * fwt) * (r.CoolQuiet ? 1.03 : 1.0) * (1 + tc.AxisBonus);
            r.Axis[(int)Axis.Perf] = perf * all * r.ThrottleFactor;
            r.Axis[(int)Axis.Screen] = screen * all;
            r.Axis[(int)Axis.Stamina] = stamina * all;
            r.Axis[(int)Axis.Build] = build * all;
            r.Axis[(int)Axis.Feat] = feat * all;
            return r;
        }

        private static void CheckNeighbour(BenchResult r, Design d, int x, int y, ref bool radio, ref bool battery)
        {
            if (x < 0 || y < 0 || x >= r.Cols || y >= r.Rows) return;
            int g = r.Grid[y * r.Cols + x];
            if (g == -2) battery = true;
            else if (g >= 0 && d.Parts[g].Kind == (int)PartKind.Radio) radio = true;
        }

        /// <summary>
        /// The largest all-free rectangle containing (ax, ay). Ties go to the larger height, then the
        /// topmost, then the leftmost origin (§5.5 builder call).
        /// </summary>
        public static void LargestRect(int[] grid, int cols, int rows, int ax, int ay, out int bx, out int by, out int bw, out int bh)
        {
            bx = by = bw = bh = 0;
            int best = 0;
            // prefix sum of occupied cells
            var ps = new int[(cols + 1) * (rows + 1)];
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int occ = grid[y * cols + x] == -1 ? 0 : 1;
                    ps[(y + 1) * (cols + 1) + x + 1] = occ + ps[y * (cols + 1) + x + 1] + ps[(y + 1) * (cols + 1) + x] - ps[y * (cols + 1) + x];
                }
            for (int y0 = 0; y0 <= ay; y0++)
                for (int x0 = 0; x0 <= ax; x0++)
                    for (int y1 = ay; y1 < rows; y1++)
                        for (int x1 = ax; x1 < cols; x1++)
                        {
                            int occ = ps[(y1 + 1) * (cols + 1) + x1 + 1] - ps[y0 * (cols + 1) + x1 + 1] - ps[(y1 + 1) * (cols + 1) + x0] + ps[y0 * (cols + 1) + x0];
                            if (occ != 0) break;   // growing x1 further only adds cells
                            int w = x1 - x0 + 1, h = y1 - y0 + 1, a = w * h;
                            bool better = a > best || (a == best && (h > bh || (h == bh && (y0 < by || (y0 == by && x0 < bx)))));
                            if (better) { best = a; bx = x0; by = y0; bw = w; bh = h; }
                        }
        }

        /// <summary>
        /// Deterministic greedy packer (key A, §5.5): radio on the top edge, then SoC, audio and the
        /// extras along the top rows and edges, battery anchored at the bottom. Good, not optimal.
        /// With a Packer lead (tc.Packer) it also tries mirrored, bottom-first and column-first layouts
        /// and seeded random restarts, and keeps the one with the biggest battery (§11.1: 1-2 cells on
        /// boards where the plain packer leaves room). Deterministic. Returns false if some part could not be placed.
        /// </summary>
        public static bool AutoArrange(Design d, TechContext tc)
        {
            List<Placement> placed; int ax, ay, score;
            bool ok = Arrange(d, tc, 0, null, out placed, out ax, out ay, out score);
            if (tc.Packer)
            {
                ulong seed = (ulong)Cols(d) * 1000003UL + (ulong)Rows(d) * 7919UL;
                foreach (var p in d.Parts) seed = seed * 31UL + (ulong)(p.Kind + 1);
                var rng = new Rng(seed, 7);
                for (int v = 1; v < PackerVariants + PackerRestarts; v++)
                {
                    List<Placement> p2; int ax2, ay2, s2;
                    bool ok2 = Arrange(d, tc, v, v >= PackerVariants ? rng : null, out p2, out ax2, out ay2, out s2);
                    if (ok2 && (!ok || s2 > score)) { ok = true; placed = p2; ax = ax2; ay = ay2; score = s2; }
                }
            }
            d.Parts = placed;
            d.BatteryX = ax; d.BatteryY = ay;
            return ok;
        }

        private const int PackerVariants = 16, PackerRestarts = 200;

        /// <summary>
        /// One greedy packing. Variant 0 is the standard packer; 1-15 combine a mirrored column
        /// preference (bit 0), bottom-first rows (bit 1), upright-first rotation (bit 2) and column-first
        /// filling (bit 3). With an rng, each part instead takes a random legal spot (a random restart).
        /// Score: battery cells, less 2 when the battery touches the SoC (a hot spot).
        /// </summary>
        private static bool Arrange(Design d, TechContext tc, int variant, Rng rng, out List<Placement> placed, out int bestAx, out int bestAy, out int bestA)
        {
            int cols = Cols(d), rows = Rows(d);
            bool mirror = (variant & 1) != 0, bottom = (variant & 2) != 0, upright = (variant & 4) != 0, columns = (variant & 8) != 0;
            var kinds = new List<PartKind>();
            foreach (var p in d.Parts) kinds.Add((PartKind)p.Kind);
            // order: big and constrained first
            kinds.Sort((a, b) => Order(a).CompareTo(Order(b)));
            var grid = new int[cols * rows];
            for (int i = 0; i < grid.Length; i++) grid[i] = -1;
            placed = new List<Placement>();
            bool ok = true;
            foreach (var k in kinds)
            {
                int fw, fh;
                Footprint(k, tc.MiniPicks, out fw, out fh);
                var def = Defs.Part(k);
                Placement best = null;
                double bestScore = double.MaxValue;
                for (int rot = 0; rot < 2; rot++)
                {
                    int w = rot == 0 ? fw : fh, h = rot == 0 ? fh : fw;
                    if (rot == 1 && fw == fh) break;
                    for (int y = 0; y + h <= rows; y++)
                        for (int x = 0; x + w <= cols; x++)
                        {
                            if (!Free(grid, cols, x, y, w, h)) continue;
                            bool top = y == 0, bot = y + h == rows, left = x == 0, right = x + w == cols;
                            if (def.Edge == EdgeRule.TopOrBottom && !(top || bot)) continue;
                            if (def.Edge == EdgeRule.AnyEdge && !(top || bot || left || right)) continue;
                            // prefer top rows (keep the bottom free for the battery), then left; SoC away from the radio
                            int yy = bottom ? rows - y - h : y, xx = mirror ? cols - x - w : x;
                            double score = (columns ? xx * 100 + yy : yy * 100 + xx) + (upright ? (w > h ? 0.5 : 0) : (h > w ? 0.5 : 0));
                            if (rng != null) score = rng.Next();
                            if (k == PartKind.Soc && TouchesKind(grid, cols, rows, x, y, w, h, placed, PartKind.Radio)) score += 50;
                            if (score < bestScore) { bestScore = score; best = new Placement { Kind = (int)k, X = x, Y = y, W = w, H = h }; }
                        }
                }
                if (best == null) { ok = false; continue; }
                placed.Add(best);
                for (int y = best.Y; y < best.Y + best.H; y++)
                    for (int x = best.X; x < best.X + best.W; x++) grid[y * cols + x] = placed.Count - 1;
            }
            // battery: try every free cell as the anchor, keep the biggest rectangle that does not touch the SoC
            bestA = -1; bestAx = -1; bestAy = -1;
            for (int y = rows - 1; y >= 0; y--)
                for (int x = 0; x < cols; x++)
                {
                    if (grid[y * cols + x] != -1) continue;
                    int bx, by, bw, bh;
                    LargestRect(grid, cols, rows, x, y, out bx, out by, out bw, out bh);
                    int a = bw * bh;
                    if (RectTouchesKind(grid, cols, rows, bx, by, bw, bh, placed, PartKind.Soc)) a -= 2;   // hot spot penalty
                    if (a > bestA) { bestA = a; bestAx = x; bestAy = y; }
                }
            return ok;
        }

        /// <summary>
        /// Shrinks every catalogue-size part of a kind on a design to its miniaturised footprint (§6.3),
        /// inside the cells it already took, keeping its edge contact. Returns true if anything changed.
        /// Other parts and the battery anchor stay put, so the battery can only grow.
        /// </summary>
        public static bool Miniaturise(Design d, PartKind k)
        {
            var def = Defs.Part(k);
            int nw, nh;
            Footprint(k, new List<int> { (int)k }, out nw, out nh);
            if (nw == def.FootW && nh == def.FootH) return false;
            int cols = Cols(d), rows = Rows(d);
            bool any = false;
            foreach (var p in d.Parts)
            {
                if (p.Kind != (int)k) continue;
                bool catalogue = (p.W == def.FootW && p.H == def.FootH) || (p.W == def.FootH && p.H == def.FootW);
                if (!catalogue) continue;
                bool rotated = def.FootW != def.FootH && p.W == def.FootH && p.H == def.FootW;
                var orients = rotated ? new[] { nh, nw, nw, nh } : new[] { nw, nh, nh, nw };
                int bx = -1, by = -1, bw = 0, bh = 0, fx = -1, fy = -1, fw = 0, fh = 0;
                for (int o = 0; o < 2 && bx < 0; o++)
                {
                    int w = orients[o * 2], h = orients[o * 2 + 1];
                    if (w > p.W || h > p.H) continue;
                    for (int oy = 0; oy + h <= p.H && bx < 0; oy++)
                        for (int ox = 0; ox + w <= p.W && bx < 0; ox++)
                        {
                            int x = p.X + ox, y = p.Y + oy;
                            bool top = y == 0, bot = y + h == rows, left = x == 0, right = x + w == cols;
                            bool edge = def.Edge == EdgeRule.None || def.Edge == EdgeRule.TopOrBottom && (top || bot) || def.Edge == EdgeRule.AnyEdge && (top || bot || left || right);
                            if (edge) { bx = x; by = y; bw = w; bh = h; }
                            else if (fx < 0) { fx = x; fy = y; fw = w; fh = h; }
                        }
                }
                if (bx < 0) { if (fx < 0) continue; bx = fx; by = fy; bw = fw; bh = fh; }
                p.X = bx; p.Y = by; p.W = bw; p.H = bh;
                any = true;
            }
            return any;
        }

        private static int Order(PartKind k)
        {
            switch (k) { case PartKind.Radio: return 0; case PartKind.Soc: return 1; case PartKind.Audio: return 2; case PartKind.IrPort: return 3; default: return 4; }
        }

        private static bool Free(int[] grid, int cols, int x, int y, int w, int h)
        {
            for (int yy = y; yy < y + h; yy++)
                for (int xx = x; xx < x + w; xx++) if (grid[yy * cols + xx] != -1) return false;
            return true;
        }

        private static bool TouchesKind(int[] grid, int cols, int rows, int x, int y, int w, int h, List<Placement> placed, PartKind kind)
        {
            for (int yy = y - 1; yy <= y + h; yy++)
                for (int xx = x - 1; xx <= x + w; xx++)
                {
                    bool edgeCell = (yy == y - 1 || yy == y + h) ^ (xx == x - 1 || xx == x + w);
                    if (!edgeCell || xx < 0 || yy < 0 || xx >= cols || yy >= rows) continue;
                    int g = grid[yy * cols + xx];
                    if (g >= 0 && placed[g].Kind == (int)kind) return true;
                }
            return false;
        }

        private static bool RectTouchesKind(int[] grid, int cols, int rows, int x, int y, int w, int h, List<Placement> placed, PartKind kind)
        {
            return TouchesKind(grid, cols, rows, x, y, w, h, placed, kind);
        }

        /// <summary>The socket the lesson's first phone waits with: its radio goes here.</summary>
        public static Placement FirstSocket { get { return new Placement { Kind = (int)PartKind.Radio, X = 0, Y = 0, W = 2, H = 2 }; } }

        /// <summary>Pip 1 with its radio still to put in: the first thing a new player does.</summary>
        public static Design Pip1Unfinished()
        {
            var d = Pip1();
            d.Parts.RemoveAll(p => p.Kind == (int)PartKind.Radio);
            return d;
        }

        /// <summary>The guided starter "Pip 1" (§5.6): legal at Assembly t1, all tier-1 parts.</summary>
        public static Design Pip1()
        {
            var d = new Design { Name = "Pip 1", W = 50, H = 115, T = 18, Input = (int)InputKind.FullKeypad, Diagonal = 1.9, Clock = 0.9, PlannedPrice = 149 };
            d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, X = 0, Y = 0, W = 2, H = 2 });
            d.Parts.Add(new Placement { Kind = (int)PartKind.Audio, X = 2, Y = 0, W = 1, H = 2 });
            d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, X = 3, Y = 0, W = 2, H = 2 });
            d.Parts.Add(new Placement { Kind = (int)PartKind.Vibration, X = 1, Y = 2, W = 1, H = 1 });
            d.Parts.Add(new Placement { Kind = (int)PartKind.IrPort, X = 0, Y = 2, W = 1, H = 1 });
            d.BatteryX = 0; d.BatteryY = 4;
            return d;
        }
    }
}
