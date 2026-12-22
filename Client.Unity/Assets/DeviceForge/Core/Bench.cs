using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    /// <summary>
    /// What stands around a design when it is evaluated: the year, how well the company knows its parts and who works there.
    /// Everything about the phone itself, its generations and small upgrades too, is read from the design.
    /// </summary>
    public struct TechContext
    {
        public int Year;
        public int ProcessTier;           // 0.2.0; not read any more
        public int AssemblyTier;          // at least this Body generation, whatever the design says
        public int[] Mastery;             // by LineId, 0..5
        public List<int> MiniPicks;       // PartKind values miniaturised
        public double FactoryFactor;      // 1.12 contract maker
        public double AxisBonus;
        // talents (docs/DEPTH.md 1.8); the zero value means "no effect", so default(TechContext) and rivals are unchanged
        public double CoolingBonus;       // Thermal Whisperer: cooling +8% (0.08)
        public bool Packer;               // Packer: auto-arrange tries more layouts
        public TrackId? FrugalTrack;      // Frugal: unit cost -4% on this part family

        public static TechContext Basic(int year)
        {
            return new TechContext { Year = year, ProcessTier = 1, AssemblyTier = 1, Mastery = new int[Lines.Count], MiniPicks = new List<int>(), FactoryFactor = Defs.ContractMarkup, AxisBonus = 0 };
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
        public int[] Grid;                    // cols*rows: placement index, -2 battery, -1 free, -3 the hinge of a folding phone
        public int BatX, BatY, BatW, BatH;    // battery rectangle (BatW = 0: none)
        public int Bat2X, Bat2Y, Bat2W, Bat2H;   // the battery in the other half of a folding phone (Bat2W = 0: none)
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
        public double DefectMultiplier = 1;   // x1.5 when throttling, x1.4 when it folds
        public int PartCount;                 // distinct parts for tooling and assembly
        public int Lenses;                    // on a camera that is on the board
        public int ExtraCount;                // new extras fitted
        /// <summary>By LineId: dollars before assembly and the maker's markup, watts of heat, watts drawn (second chips included).</summary>
        public double[] LineCost = new double[Lines.Count], LineHeat = new double[Lines.Count], LineDraw = new double[Lines.Count];
        public double ExtrasCost, ExtrasHeat, ExtrasDraw;
        public bool WantsMemory;              // the software asks for more memory than there is
        public List<Issue> Issues = new List<Issue>();
        public List<KeyValuePair<string, double>> CostLines = new List<KeyValuePair<string, double>>(24);
        public bool Legal { get { foreach (var i in Issues) if (i.Severity == Severity.Hard) return false; return true; } }
        public double HeatRatio { get { return Cooling > 0 ? Heat / Cooling : 99; } }
    }

    /// <summary>
    /// The bench model (§5): board geometry, battery fill, fit rules, power, heat, mass, unit cost
    /// and axis points. Deterministic and allocation-light; rivals' designers call it too.
    /// </summary>
    public static class Bench
    {
        public static bool Glass(int input) { return input >= (int)InputKind.Touch; }

        public static int Cols(Design d) { return Math.Max(1, (int)Math.Floor((d.W - 6) / CellMm(d.Input))); }
        public static int Rows(Design d) { return Math.Max(1, (int)Math.Floor((d.H - 10 - ZoneMm(d.Input)) / CellMm(d.Input))); }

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

        /// <summary>The footprint of a part in a design: the camera grows with its lenses, and is smaller on a touch board.</summary>
        public static void Footprint(PartKind k, Design d, List<int> miniPicks, out int w, out int h)
        {
            Footprint(k, miniPicks, out w, out h);
            if (k != PartKind.Camera) return;
            int side = Glass(d.Input) ? 1 : 2;
            w = Math.Max(1, Defs.Lenses(d.CameraTier)) * side; h = side;
        }

        /// <summary>Side of a board cell for an InputKind: 8 mm behind keypads, 14 mm for touch and fold.</summary>
        public static double CellMm(int input) { return Glass(input) ? 14 : Defs.CellMm; }

        /// <summary>Height the keys take from the board; none on touch and fold.</summary>
        public static double ZoneMm(int input) { return Glass(input) ? 0 : Defs.InputZoneMm[Math.Max(0, input)]; }

        /// <summary>The board row nothing may cross on a folding phone, or -1.</summary>
        public static int HingeRow(Design d) { return d.Input == (int)InputKind.Fold ? Rows(d) / 2 : -1; }

        /// <summary>Rows from the top a camera may use: 3 on a keypad board, 2 on a touch board.</summary>
        public static int CameraRows(int input) { return Glass(input) ? 2 : 3; }

        /// <summary>Whether a part of a kind may lie here: its edge, the camera's rows and the hinge.</summary>
        public static bool SpotOk(PartKind k, Design d, int x, int y, int w, int h, int cols, int rows)
        {
            int hinge = HingeRow(d);
            if (hinge >= 0 && y <= hinge && y + h > hinge) return false;
            if (k == PartKind.Camera && y + h > CameraRows(d.Input)) return false;
            switch (Defs.Part(k).Edge)
            {
                case EdgeRule.TopOrBottom: return y == 0 || y + h == rows;
                case EdgeRule.AnyEdge: return y == 0 || y + h == rows || x == 0 || x + w == cols;
                case EdgeRule.TopRow: return y == 0;
                default: return true;
            }
        }

        // ---------------------------------------------------------------- the picture

        /// <summary>Width and height of the picture as parts of its diagonal: 3:4 with keys, then 2:3, 9:16 and 9:19.5 by the body.</summary>
        public static void Aspect(Design d, out double w, out double h)
        {
            if (!Glass(d.Input)) { w = Defs.DisplayAspectW; h = Defs.DisplayAspectH; return; }
            double a = d.BodyTier >= 7 ? 9 : 2, b = d.BodyTier >= 8 ? 19.5 : d.BodyTier == 7 ? 16 : 3, c = Math.Sqrt(a * a + b * b);
            w = a / c; h = b / c;
        }

        /// <summary>A 3:4 picture; for a design use the overload with the design.</summary>
        public static double ScreenWidthMm(double diag) { return diag * 25.4 * Defs.DisplayAspectW; }
        public static double ScreenHeightMm(double diag) { return diag * 25.4 * Defs.DisplayAspectH; }
        public static double ScreenAreaCm2(double diag) { double dcm = diag * 2.54; return 0.48 * dcm * dcm; }

        public static double ScreenWidthMm(Design d) { double w, h; Aspect(d, out w, out h); return Math.Max(Defs.MinDiagonal, d.Diagonal) * 25.4 * w; }
        public static double ScreenHeightMm(Design d) { double w, h; Aspect(d, out w, out h); return Math.Max(Defs.MinDiagonal, d.Diagonal) * 25.4 * h; }

        /// <summary>The largest diagonal that fits the shell and the screen generation (§5.5 rule 5).</summary>
        public static double MaxDiagonal(Design d, int displayTier)
        {
            double aw, ah;
            Aspect(d, out aw, out ah);
            if (Glass(d.Input))
            {
                int body = Math.Max(6, Math.Min(9, d.BodyTier));
                double gw = (d.W - 2 * Defs.GlassSide[body]) / (25.4 * aw), gh = (d.H - Defs.GlassEnds[body]) / (25.4 * ah);
                return Math.Max(0, Math.Min(Defs.DisplayMaxDiagonal(displayTier), Math.Min(gw, gh)));
            }
            double bezel = Defs.DisplayBezel(displayTier);
            double byW = (d.W - 2 * bezel) / (25.4 * aw);
            double byH = (d.H - ZoneMm(d.Input) - 14) / (25.4 * ah);
            return Math.Max(0, Math.Min(Math.Min(Defs.KeypadMaxDiagonal, Defs.DisplayMaxDiagonal(displayTier)), Math.Min(byW, byH)));
        }

        // ---------------------------------------------------------------- the body

        /// <summary>The sizes a body generation can be built in, for a shape. strong: small upgrades that make it thinner.</summary>
        public static void BodyLimits(int body, int strong, int input, out double wMin, out double wMax, out double hMin, out double hMax, out double tMin, out double tMax)
        {
            body = Math.Max(1, Math.Min(9, body));
            if (Glass(input))
            {
                bool fold = input == (int)InputKind.Fold;
                wMin = Defs.GlassWMin; wMax = Defs.GlassWMax;
                hMin = fold ? Defs.FoldHMin : Defs.GlassHMin; hMax = Defs.GlassHMax[Math.Max(6, body)];
                tMin = fold ? Defs.FoldTMin : Defs.GlassTMin[Math.Max(6, body)]; tMax = Defs.GlassTMax;
            }
            else
            {
                int key = Math.Min(5, body);
                wMin = Defs.WMin(key); wMax = Defs.WMax; hMin = Defs.HMin; hMax = Defs.HMaxCap(key); tMin = Defs.TMin(key); tMax = Defs.TMax;
            }
            tMin -= Defs.ThinnerPerStrong * strong;
        }

        private static int Step(int[] steps, LineId line, int most) { return steps == null || steps.Length <= (int)line ? 0 : Math.Max(0, Math.Min(most, steps[(int)line])); }
        public static int Strong(Design d, LineId line) { return Step(d.Strong, line, 2); }
        public static int Lean(Design d, LineId line) { return Step(d.Lean, line, 2); }
        public static int Refined(Design d, LineId line) { return Step(d.Refine, line, 4); }

        /// <summary>Points factor of a line in a design: its generation and its Stronger upgrades.</summary>
        private static double Points(Design d, LineId line, int gen) { return Math.Pow(Defs.PointsPerGen, gen - 1) * Math.Pow(Defs.StrongPoints[(int)line], Strong(d, line)); }

        /// <summary>Cost factor of the small upgrades of a line.</summary>
        private static double StepCost(Design d, LineId line)
        {
            return Math.Pow(Defs.StrongCost, Strong(d, line)) * Math.Pow(Defs.LeanCost[(int)line], Lean(d, line)) * Math.Pow(Defs.RefineCost, Refined(d, line));
        }

        /// <summary>What the makers add to the lines a skill serves, as a factor (docs/DEPTH.md 1.3).</summary>
        public static double Polish(Design d, Skill skill)
        {
            double s = d.Team == null || d.Team.Length <= (int)skill ? 0 : d.Team[(int)skill];
            return 1 + Math.Min(Defs.PolishMax, Defs.PolishPerSkill * Math.Max(0, s));
        }

        /// <summary>Whether a design has a part on its board.</summary>
        public static bool Has(Design d, PartKind k)
        {
            foreach (var p in d.Parts) if (p.Kind == (int)k) return true;
            return false;
        }

        public static BenchResult Evaluate(Design d, TechContext tc)
        {
            var r = new BenchResult();
            int cols = Cols(d), rows = Rows(d);
            r.Cols = cols; r.Rows = rows;
            r.Grid = new int[cols * rows];
            for (int i = 0; i < r.Grid.Length; i++) r.Grid[i] = -1;
            int hinge = HingeRow(d);
            if (hinge >= 0) for (int x = 0; x < cols; x++) r.Grid[hinge * cols + x] = -3;

            int input = Math.Max(0, Math.Min((int)InputKind.Fold, d.Input));
            bool glass = Glass(input), fold = input == (int)InputKind.Fold;
            int body = Math.Max(1, Math.Min(9, Math.Max(d.BodyTier, tc.AssemblyTier)));
            // ---- generations
            int st = Math.Max(1, d.SocTier), rt = Math.Max(1, d.RadioTier), dt = Math.Max(1, d.DisplayTier), ct = Math.Max(1, d.CellsTier);
            int mt = Math.Max(1, d.MemoryTier), gt = Math.Max(1, d.StorageTier), fw = Math.Max(1, d.SoftwareTier), cam = Math.Max(0, d.CameraTier);

            // ---- what the body can be built in (§5.2) and the shape it can carry (§5.3)
            double wMin, wMax, hMin, hMax, tMin, tMax;
            BodyLimits(body, Strong(d, LineId.Body), input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
            if (d.W < wMin - 1e-9 || d.W > wMax + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Width " + d.W.ToString("0") + " mm is outside what your assembly line builds (" + wMin.ToString("0") + "-" + wMax.ToString("0") + " mm)"));
            if (d.H < hMin - 1e-9 || d.H > hMax + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Height " + d.H.ToString("0") + " mm is outside what your assembly line builds (" + hMin.ToString("0") + "-" + hMax.ToString("0") + " mm)"));
            if (d.T < tMin - 1e-9 || d.T > tMax + 1e-9)
                r.Issues.Add(new Issue(Severity.Hard, "Thickness " + d.T.ToString("0.0") + " mm is outside what your assembly line builds (" + tMin.ToString("0.0") + "-" + tMax.ToString("0") + " mm)"));
            if (Design.BodyFor(input) > body)
                r.Issues.Add(new Issue(Severity.Hard, "The " + Defs.InputNames[input].ToLowerInvariant() + " needs the " + Lines.Gen(LineId.Body, Design.BodyFor(input)).Name + " body"));
            int glassFor = ScreenFor(input);
            if (dt < glassFor) r.Issues.Add(new Issue(Severity.Hard, Defs.InputNames[input] + " needs the " + Lines.Gen(LineId.Screen, glassFor).Name + " screen"));

            // ---- placement: bounds, overlap, footprint and edge rules (rules 1-4)
            int socCount = 0, radioCount = 0;
            var seenKinds = new bool[Defs.Parts.Length];
            for (int pi = 0; pi < d.Parts.Count; pi++)
            {
                var p = d.Parts[pi];
                if (p.Kind < 0 || p.Kind >= Defs.Parts.Length) { r.Issues.Add(new Issue(Severity.Hard, "An unknown part", pi)); continue; }
                var kind = (PartKind)p.Kind;
                var def = Defs.Part(kind);
                int fpw, fph;
                Footprint(kind, d, tc.MiniPicks, out fpw, out fph);
                // a part placed before a miniaturise pick keeps its catalogue size and stays legal
                bool footOk = (p.W == fpw && p.H == fph) || (p.W == fph && p.H == fpw) || kind != PartKind.Camera && ((p.W == def.FootW && p.H == def.FootH) || (p.W == def.FootH && p.H == def.FootW));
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
                bool overlap = false, crosses = false;
                for (int y = p.Y; y < p.Y + p.H; y++)
                    for (int x = p.X; x < p.X + p.W; x++)
                    {
                        int c = y * cols + x;
                        if (r.Grid[c] == -3) crosses = true; else if (r.Grid[c] >= 0) overlap = true; else r.Grid[c] = pi;
                    }
                if (crosses) r.Issues.Add(new Issue(Severity.Hard, def.Name + " lies across the hinge", pi));
                if (overlap) r.Issues.Add(new Issue(Severity.Hard, def.Name + " overlaps another part", pi));
                if (!crosses && !SpotOk(kind, d, p.X, p.Y, p.W, p.H, cols, rows))
                    r.Issues.Add(new Issue(Severity.Hard,
                        kind == PartKind.Camera ? "The camera must look out at the top: keep it in the first " + CameraRows(input) + " rows"
                        : def.Edge == EdgeRule.TopOrBottom ? "No signal path: the radio must touch the top or bottom edge"
                        : def.Edge == EdgeRule.TopRow ? def.Name + " must sit in the top row, above the screen"
                        : def.Name + " needs an opening in the shell: put it on an edge", pi));
                string why = PartRule(kind, d);
                if (why != null) r.Issues.Add(new Issue(Severity.Hard, why, pi));
            }
            if (socCount != 1) r.Issues.Add(new Issue(Severity.Hard, socCount == 0 ? "No SoC: the device has no brain" : "Only one SoC per device"));
            if (radioCount != 1) r.Issues.Add(new Issue(Severity.Hard, radioCount == 0 ? "No radio: a handset needs one" : "Only one radio per device"));
            bool hasCamera = seenKinds[(int)PartKind.Camera] && cam > 0;
            if (d.Flash && !hasCamera) r.Issues.Add(new Issue(Severity.Hard, "The flash needs a camera"));
            r.Lenses = hasCamera ? Defs.Lenses(cam) : 0;

            // ---- battery: the largest free rectangle containing the anchor (rule 6), and on a folding phone the largest in the other half
            if (d.BatteryX >= 0 && d.BatteryY >= 0 && d.BatteryX < cols && d.BatteryY < rows && r.Grid[d.BatteryY * cols + d.BatteryX] == -1)
            {
                LargestRect(r.Grid, cols, rows, d.BatteryX, d.BatteryY, out r.BatX, out r.BatY, out r.BatW, out r.BatH);
                Fill(r.Grid, cols, r.BatX, r.BatY, r.BatW, r.BatH);
                if (hinge >= 0)
                {
                    bool upper = d.BatteryY < hinge;
                    LargestFree(r.Grid, cols, rows, upper ? hinge + 1 : 0, upper ? rows : hinge, out r.Bat2X, out r.Bat2Y, out r.Bat2W, out r.Bat2H);
                    Fill(r.Grid, cols, r.Bat2X, r.Bat2Y, r.Bat2W, r.Bat2H);
                }
            }
            r.BatteryCells = r.BatW * r.BatH + r.Bat2W * r.Bat2H;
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
            r.MaxFitDiagonal = MaxDiagonal(d, dt);
            double diag = Math.Max(Defs.MinDiagonal, d.Diagonal);
            if (diag > r.MaxFitDiagonal + 1e-9) r.Issues.Add(new Issue(Severity.Hard, "The screen does not fit: largest diagonal here is " + r.MaxFitDiagonal.ToString("0.0") + "\""));
            double aw, ah;
            Aspect(d, out aw, out ah);
            double area = glass ? diag * 2.54 * aw * diag * 2.54 * ah : ScreenAreaCm2(diag);
            r.ScreenAreaCm2 = area;

            bool hasSoc = socCount >= 1, hasRadio = radioCount >= 1;
            bool hasAudio = seenKinds[(int)PartKind.Audio], hasVib = seenKinds[(int)PartKind.Vibration], hasIr = seenKinds[(int)PartKind.IrPort];
            bool memory2 = seenKinds[(int)PartKind.Memory], storage2 = seenKinds[(int)PartKind.Storage];
            double clock = Math.Max(Defs.MinClock, Math.Min(Defs.MaxClock, d.Clock));

            // ---- surface, cooling, battery
            double Wc = d.W / 10.0, Hc = d.H / 10.0, Tc = d.T / 10.0;
            r.Surface = 2 * (Wc * Hc + Wc * Tc + Hc * Tc);
            r.Volume = Wc * Hc * Tc;
            r.Cooling = Defs.CoolingPerCm2 * r.Surface * Defs.BodyCooling[body] * Math.Pow(Defs.BodyLeanCooling, Lean(d, LineId.Body)) * (d.Seal ? Defs.SealCooling : 1) * (1 + tc.CoolingBonus);
            double cellCm = CellMm(input) / 10.0;
            r.Wh = r.BatteryCells * cellCm * cellCm * Math.Max(0, (d.T - (glass ? 3.5 : 5)) / 10.0) * Defs.CellDensity(ct) * Math.Pow(Defs.StrongPoints[(int)LineId.Battery], Strong(d, LineId.Battery));

            // ---- power and heat, line by line
            var lh = r.LineHeat; var ld = r.LineDraw;
            if (hasSoc)
            {
                lh[(int)LineId.Chip] = Defs.Part(PartKind.Soc).Heat1 * Math.Pow(Defs.Part(PartKind.Soc).HeatPerTier, st - 1) * Math.Pow(Defs.LeanHeat[(int)LineId.Chip], Lean(d, LineId.Chip)) * clock * clock;
                ld[(int)LineId.Chip] = Defs.Part(PartKind.Soc).Draw1 * Math.Pow(Defs.Part(PartKind.Soc).DrawPerTier, st - 1) * Math.Pow(clock, 1.5);
            }
            if (hasRadio)
            {
                lh[(int)LineId.Network] = Defs.Part(PartKind.Radio).Heat1 * Math.Pow(Defs.Part(PartKind.Radio).HeatPerTier, rt - 1) * Math.Pow(Defs.LeanHeat[(int)LineId.Network], Lean(d, LineId.Network));
                ld[(int)LineId.Network] = Defs.Part(PartKind.Radio).Draw1 * Math.Pow(Defs.Part(PartKind.Radio).DrawPerTier, rt - 1);
            }
            lh[(int)LineId.Screen] = area * (glass ? Defs.GlassHeatPerCm2 : Defs.DisplayHeatPerCm2);
            ld[(int)LineId.Screen] = area * (glass ? Defs.GlassDrawPerCm2 : Defs.DisplayDrawPerCm2) * Math.Pow(Defs.LeanDraw[(int)LineId.Screen], Lean(d, LineId.Screen));
            if (hasCamera)
            {
                lh[(int)LineId.Camera] = Defs.CameraWattsPerLens * r.Lenses * Math.Pow(Defs.LeanHeat[(int)LineId.Camera], Lean(d, LineId.Camera));
                ld[(int)LineId.Camera] = Defs.CameraWattsPerLens * r.Lenses;
            }
            ld[(int)LineId.Software] = Defs.SoftwareWattsFrom5 * Math.Max(0, fw - 4);
            if (hasAudio) r.ExtrasDraw += Defs.Part(PartKind.Audio).Draw1;
            if (hasVib) { r.ExtrasDraw += 0.01; r.ExtrasHeat += 0.02; }
            if (hasIr) { r.ExtrasDraw += 0.01; r.ExtrasHeat += 0.01; }
            double extraShare = 0;
            for (int k = (int)PartKind.Torch; k < seenKinds.Length; k++)
                if (seenKinds[k]) { r.ExtrasDraw += Defs.Parts[k].Draw1; r.ExtrasHeat += Defs.Parts[k].Heat1; r.ExtraCount++; extraShare += Lines.ExtraOf((PartKind)k).FeatureShare; }
            if (d.Flash && hasCamera) { r.ExtraCount++; extraShare += Lines.Extra(Lines.FlashId).FeatureShare; }
            if (d.Seal) { r.ExtraCount++; extraShare += Lines.Extra(Lines.SealId).FeatureShare; }
            double draw = Defs.BaseDraw + r.ExtrasDraw, heat = r.ExtrasHeat + Defs.HotSpotHeat * r.HotSpots;
            for (int i = 0; i < Lines.Count; i++) { draw += ld[i]; heat += lh[i]; }
            double saves = (1 - 0.02 * fw) * Math.Pow(0.98, Lean(d, LineId.Software)) * Math.Pow(0.99, Refined(d, LineId.Software));
            draw *= saves;
            r.ExtrasDraw *= saves;
            for (int i = 0; i < Lines.Count; i++) ld[i] *= saves;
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
            if (fold) r.DefectMultiplier *= Defs.FoldDefects;
            r.WantsMemory = mt < Defs.SoftwareWants[Math.Min(fw, Defs.SoftwareWants.Length - 1)];
            if (r.WantsMemory) r.Issues.Add(new Issue(Severity.Soft, Lines.Gen(LineId.Software, fw).Name + " wants " + Lines.Gen(LineId.Memory, Defs.SoftwareWants[fw]).Number + " of memory: speed -10%"));
            if (glass && fw < 5) r.Issues.Add(new Issue(Severity.Soft, "The software is made for keys: features -15%"));

            // ---- mass
            double partsMass = Defs.InputMass[input] + area * Defs.DisplayMassPerCm2;
            for (int k = 0; k < seenKinds.Length; k++) if (seenKinds[k]) partsMass += Defs.Parts[k].Mass * (k == (int)PartKind.Camera ? r.Lenses : 1);
            r.Mass = Defs.ShellMassPerCm2 * r.Surface * Math.Pow(Defs.BodyLeanMass, Lean(d, LineId.Body)) + partsMass + r.Wh * Defs.CellMassPerWh(ct) * Math.Pow(0.92, Lean(d, LineId.Battery));

            // ---- unit cost (deflation and mastery per part)
            int year = tc.Year;
            double Aged(int from) { return Defs.Deflation(year - from); }
            // a line's part: its base price at this generation, the small upgrades, its age, how well the company knows it
            double Price(LineId line, int gen, double atGen)
            {
                double mast = tc.Mastery != null && tc.Mastery.Length > (int)line ? 1 - 0.02 * tc.Mastery[(int)line] : 1;
                double frugal = tc.FrugalTrack.HasValue && Defs.LineOf(tc.FrugalTrack.Value) == line ? 0.96 : 1;
                return atGen * StepCost(d, line) * Aged(Lines.Gen(line, Math.Min(gen, Lines.Line(line).Gens)).Year) * mast * frugal;
            }
            double ByGrowth(LineId line, int gen) { return Price(line, gen, Defs.LineCost[(int)line] * Math.Pow(Defs.LineCostGrowth[(int)line], gen - 1)); }
            double parts = 0;
            void Bill(string name, LineId? line, double cost)
            {
                parts += cost;
                r.CostLines.Add(new KeyValuePair<string, double>(name, cost));
                if (line.HasValue) r.LineCost[(int)line.Value] += cost;
            }
            int count = 0;
            if (hasSoc)
            {
                // chip, memory and storage come in one package: one part to assemble
                Bill("SoC", LineId.Chip, ByGrowth(LineId.Chip, st));
                Bill("Memory", LineId.Memory, ByGrowth(LineId.Memory, mt) * (memory2 ? 2 : 1));
                Bill("Storage", LineId.Storage, ByGrowth(LineId.Storage, gt) * (storage2 ? 2 : 1));
                count++;
                if (memory2) count++;
                if (storage2) count++;
            }
            if (hasRadio) { Bill("Radio", LineId.Network, ByGrowth(LineId.Network, rt)); count++; }
            Bill("Display", LineId.Screen, Price(LineId.Screen, dt, (Defs.DisplayBase + (Defs.DisplayTechPerCm2 + Defs.DisplayDensityPerCm2) * area) * Math.Pow(Defs.LineCostGrowth[(int)LineId.Screen], dt - 1))); count++;
            if (hasCamera) { Bill("Camera", LineId.Camera, Price(LineId.Camera, cam, Defs.CameraCost[Math.Min(cam, Defs.CameraCost.Length - 1)])); count++; }
            void Extra(string name, double cost, int from, bool part) { double c = cost * Aged(from); Bill(name, null, c); r.ExtrasCost += c; if (part) count++; }
            if (hasAudio) Extra("Audio", 2, Defs.StartYear, true);
            if (hasVib) Extra("Vibration", 1, Defs.StartYear, true);
            if (hasIr) Extra("IR port", 2, Defs.StartYear, true);
            for (int k = (int)PartKind.Torch; k < seenKinds.Length; k++)
                if (seenKinds[k]) { var x = Lines.ExtraOf((PartKind)k); Extra(x.Name, x.Cost, x.Year, true); }
            if (d.Flash && hasCamera) Extra("Flash", Lines.Extra(Lines.FlashId).Cost, Lines.Extra(Lines.FlashId).Year, false);
            if (d.Seal) Extra("Splash seal", Lines.Extra(Lines.SealId).Cost, Lines.Extra(Lines.SealId).Year, false);
            if (r.BatteryCells > 0) { Bill("Battery", LineId.Battery, Price(LineId.Battery, ct, r.Wh * Defs.CellCostPerWh(ct))); count++; }
            Bill("Shell", LineId.Body, Defs.ShellCostPerCm2 * r.Surface * StepCost(d, LineId.Body) * Aged(Defs.StartYear)); count++;
            Bill("Input", LineId.Body, Defs.InputCost * Aged(Defs.StartYear)); count++;
            if (fold) Bill("Hinge", LineId.Body, Defs.FoldCost * Aged(Lines.Gen(LineId.Body, 9).Year));
            count++; // the software counts as a placed part (§5.4 builder call)
            r.PartCount = count;
            r.AssemblyCost = Defs.AssemblyBase + Defs.AssemblyPerPart * count;
            r.CostLines.Add(new KeyValuePair<string, double>("Assembly", r.AssemblyCost));
            r.PartsCost = parts + r.AssemblyCost;
            r.UnitCost = r.PartsCost * tc.FactoryFactor;

            // ---- axis points (§5.1, §5.3; docs/DEPTH.md 3 and 4.3)
            double circuit = Polish(d, Skill.Circuit), craft = Polish(d, Skill.Craft), code = Polish(d, Skill.Code);
            double perf = 0, feat = Defs.InputFeat;
            if (hasSoc)
            {
                perf += Defs.LinePoints[(int)LineId.Chip] * Points(d, LineId.Chip, st) * clock * circuit;
                perf += Defs.LinePoints[(int)LineId.Memory] * Points(d, LineId.Memory, mt) * (memory2 ? 1 + Defs.SecondChipShare : 1) * circuit;
                feat += Defs.LinePoints[(int)LineId.Storage] * Points(d, LineId.Storage, gt) * (storage2 ? 1 + Defs.SecondChipShare : 1) * code;
            }
            if (hasRadio)
            {
                double rp = Defs.LinePoints[(int)LineId.Network] * Points(d, LineId.Network, rt) * circuit;
                perf += Defs.RadioPerfShare * rp;
                feat += (1 - Defs.RadioPerfShare) * rp;
            }
            if (r.WantsMemory) perf *= Defs.HungrySoftware;
            if (hasCamera) feat += Defs.LinePoints[(int)LineId.Camera] * Points(d, LineId.Camera, cam) * craft;
            feat += Defs.LinePoints[(int)LineId.Software] * Points(d, LineId.Software, fw) * code;
            double extras = 0;
            if (hasAudio) extras += Math.Max(Defs.AudioFeat, Defs.AudioShare * feat);
            if (hasVib) extras += Math.Max(Defs.VibrationFeat, Defs.VibrationShare * feat);
            if (hasIr) extras += Math.Max(Defs.IrFeat, Defs.IrShare * feat);
            extras += extraShare * feat;
            feat += extras * code;
            if (glass && fw < 5) feat *= Defs.KeySoftwareOnTouch;

            double tech = (Defs.DisplayBase + Defs.DisplayTechPerCm2 * area) * Defs.DisplayTechRatio;
            double dens = Defs.DisplayDensityPerCm2 * area * Defs.DisplayDensityRatio;
            double screen = (tech + dens) * Points(d, LineId.Screen, dt) * (fold ? Defs.FoldScreen : 1) * craft;
            double stamina = 4 * r.Hours * (r.BatteryHotSpot ? 1 - Defs.HotSpotStaminaLoss : 1) * circuit;

            double shellPts = Defs.ShellCostPerCm2 * r.Surface * Defs.ShellRatio * Defs.BodyBuild[body] * Math.Pow(Defs.StrongPoints[(int)LineId.Body], Strong(d, LineId.Body));
            double thin = 1 + 0.04 * (Defs.TRef(year) - d.T);
            double comfort = Market.AtPrice(d.PlannedPrice, year, b => Defs.Segments[(int)b].MassComfort2000) - 2 * (year - Defs.StartYear);
            double massFactor = Math.Max(0.5, 1 - 0.002 * Math.Max(0, r.Mass - comfort));
            double build = shellPts * thin * massFactor * craft;

            double all = (1 + 0.02 * fw) * (r.CoolQuiet ? 1.03 : 1.0) * (1 + tc.AxisBonus);
            r.Axis[(int)Axis.Perf] = perf * all * r.ThrottleFactor;
            r.Axis[(int)Axis.Screen] = screen * all;
            r.Axis[(int)Axis.Stamina] = stamina * all;
            r.Axis[(int)Axis.Build] = build * all;
            r.Axis[(int)Axis.Feat] = feat * all;
            return r;
        }

        /// <summary>The first Screen generation that can carry an InputKind.</summary>
        public static int ScreenFor(int input) { return input == (int)InputKind.Fold ? 9 : input == (int)InputKind.Touch ? 6 : 1; }

        /// <summary>Why a part cannot go into this phone at all (docs/DEPTH.md 3.6), or null.</summary>
        public static string PartRule(PartKind k, Design d)
        {
            switch (k)
            {
                case PartKind.Memory: return d.MemoryTier < 2 ? "A second memory chip needs " + Lines.Gen(LineId.Memory, 2).Name : null;
                case PartKind.Storage: return d.StorageTier < 2 ? "A second storage chip needs " + Lines.Gen(LineId.Storage, 2).Name : null;
                case PartKind.Camera: return d.CameraTier < 1 ? "No camera chosen" : null;
                case PartKind.Music: return d.StorageTier < 2 ? "Songs need " + Lines.Gen(LineId.Storage, 2).Name : null;
                case PartKind.IrPort: return Glass(d.Input) ? "The light port does not go into a touch phone" : null;
                case PartKind.FaceKey: return !Has(d, PartKind.FrontCamera) ? "The face key needs the front camera" : null;
                default:
                    if (k < PartKind.Torch) return null;
                    var x = Lines.ExtraOf(k);
                    return x.TouchOnly && !Glass(d.Input) ? x.Name + " needs a touch phone" : null;
            }
        }

        private static void Fill(int[] grid, int cols, int bx, int by, int bw, int bh)
        {
            for (int y = by; y < by + bh; y++)
                for (int x = bx; x < bx + bw; x++) grid[y * cols + x] = -2;
        }

        /// <summary>The largest free rectangle in the rows from..to (to not included); the first found in reading order wins a tie.</summary>
        private static void LargestFree(int[] grid, int cols, int rows, int from, int to, out int bx, out int by, out int bw, out int bh)
        {
            bx = by = bw = bh = 0;
            for (int y = from; y < to; y++)
                for (int x = 0; x < cols; x++)
                {
                    if (grid[y * cols + x] != -1) continue;
                    int x2, y2, w, h;
                    LargestRect(grid, cols, rows, x, y, out x2, out y2, out w, out h);
                    if (w * h > bw * bh) { bx = x2; by = y2; bw = w; bh = h; }
                }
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

        /// <summary>
        /// Puts one more part on a board without moving the others: the legal spot, free or taken from the battery, that leaves
        /// the most battery. False when there is none. The battery keeps its place or moves to the largest room left.
        /// </summary>
        public static bool AddPart(Design d, TechContext tc, PartKind k)
        {
            int cols = Cols(d), rows = Rows(d), fw, fh, hinge = HingeRow(d);
            Footprint(k, d, tc.MiniPicks, out fw, out fh);
            var grid = new int[cols * rows];
            for (int i = 0; i < grid.Length; i++) grid[i] = hinge >= 0 && i / cols == hinge ? -3 : -1;
            for (int i = 0; i < d.Parts.Count; i++)
            {
                var p = d.Parts[i];
                for (int y = Math.Max(0, p.Y); y < Math.Min(rows, p.Y + p.H); y++)
                    for (int x = Math.Max(0, p.X); x < Math.Min(cols, p.X + p.W); x++) grid[y * cols + x] = i;
            }
            Placement best = null;
            int most = -1, ax = -1, ay = -1;
            for (int rot = 0; rot < (fw == fh ? 1 : 2); rot++)
            {
                int w = rot == 0 ? fw : fh, h = rot == 0 ? fh : fw;
                for (int y = 0; y + h <= rows; y++)
                    for (int x = 0; x + w <= cols; x++)
                    {
                        if (!Free(grid, cols, x, y, w, h) || !SpotOk(k, d, x, y, w, h, cols, rows)) continue;
                        for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) grid[yy * cols + xx] = 999;
                        int bx, by, bw, bh, cx, cy, cw, ch;
                        LargestFree(grid, cols, rows, 0, hinge >= 0 ? hinge : rows, out bx, out by, out bw, out bh);
                        cx = cy = cw = ch = 0;
                        if (hinge >= 0) LargestFree(grid, cols, rows, hinge + 1, rows, out cx, out cy, out cw, out ch);
                        for (int yy = y; yy < y + h; yy++) for (int xx = x; xx < x + w; xx++) grid[yy * cols + xx] = -1;
                        if (bw * bh + cw * ch <= most) continue;
                        most = bw * bh + cw * ch;
                        best = new Placement { Kind = (int)k, X = x, Y = y, W = w, H = h };
                        ax = bw > 0 ? bx : cx; ay = bw > 0 ? by : cy;
                    }
            }
            if (best == null) return false;
            d.Parts.Add(best);
            d.BatteryX = ax; d.BatteryY = ay;
            return true;
        }

        /// <summary>AddPart, or a new arrangement of the whole board when there is no spot. False, and nothing changes, when it does not fit at all.</summary>
        public static bool FitPart(Design d, TechContext tc, PartKind k)
        {
            if (AddPart(d, tc, k)) return true;
            var all = d.Clone();
            all.Parts.Add(new Placement { Kind = (int)k });
            tc.Packer = false;
            if (!AutoArrange(all, tc)) return false;
            d.Parts = all.Parts; d.BatteryX = all.BatteryX; d.BatteryY = all.BatteryY;
            return true;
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
            kinds.Sort((a, b) => Order(a, d).CompareTo(Order(b, d)));
            bool radioLow = Glass(d.Input);   // on a touch board the top rows belong to the cameras: the radio goes to the bottom
            var grid = new int[cols * rows];
            for (int i = 0; i < grid.Length; i++) grid[i] = -1;
            int hinge = HingeRow(d);
            if (hinge >= 0) for (int x = 0; x < cols; x++) grid[hinge * cols + x] = -3;
            placed = new List<Placement>();
            bool ok = true;
            foreach (var k in kinds)
            {
                int fw, fh;
                Footprint(k, d, tc.MiniPicks, out fw, out fh);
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
                            if (!SpotOk(k, d, x, y, w, h, cols, rows)) continue;
                            // prefer top rows (keep the bottom free for the battery), then left; SoC away from the radio
                            int yy = bottom != (radioLow && k == PartKind.Radio) ? rows - y - h : y, xx = mirror ? cols - x - w : x;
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
                    if (hinge >= 0)
                    {
                        // both halves carry a battery
                        int ox, oy, ow, oh;
                        bool upper = y < hinge;
                        LargestFree(grid, cols, rows, upper ? hinge + 1 : 0, upper ? rows : hinge, out ox, out oy, out ow, out oh);
                        a += ow * oh;
                    }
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

        /// <summary>The parts with the fewest places go first.</summary>
        private static int Order(PartKind k, Design d)
        {
            switch (k)
            {
                case PartKind.FrontCamera: return -4;
                case PartKind.FaceKey: return -3;
                case PartKind.Camera: return Glass(d.Input) ? -2 : d.CameraTier >= 7 ? -1 : 1;   // two lenses behind keys need a whole row
                case PartKind.Radio: return 0;
                case PartKind.Soc: return 2;
                case PartKind.Audio: return 3;
                case PartKind.IrPort: return 4;
                default: return 5 + (Defs.Part(k).Edge == EdgeRule.None ? 100 : 0) + (int)k;
            }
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
