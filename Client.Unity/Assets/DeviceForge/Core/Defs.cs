using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // Static rules data for Solderline (research/GAME_DESIGN.md). Every number here is a design
    // constant; the section of the design it comes from is named next to it. Pure data: no state.

    public enum Axis { Perf = 0, Screen = 1, Stamina = 2, Build = 3, Feat = 4 }

    public enum Band { Value = 0, Mainstream = 1, Flagship = 2 }

    public enum TrackId { Silicon = 0, Process = 1, Radio = 2, Display = 3, Cells = 4, Assembly = 5 }

    /// <summary>Parts that take cells on the board (§5.3). Display, shell, input and firmware take none.</summary>
    public enum PartKind
    {
        Soc = 0, Radio = 1, Audio = 2, Vibration = 3, IrPort = 4,
        Memory = 5, Storage = 6,   // second chips
        Camera = 7, Torch = 8, Music = 9, LoudSpeaker = 10, CardSlot = 11, WayFinder = 12, FrontCamera = 13, FingerKey = 14,
        TapPay = 15, AirCharge = 16, FaceKey = 17, BigSound = 18, SkyText = 19, MagnetBack = 20,
    }

    public enum InputKind { FullKeypad = 0, CompactKeypad = 1, Slider = 2, Touch = 3, Fold = 4 }

    /// <summary>Which edge rule a part follows (§5.5 rules 2 and 4).</summary>
    public enum EdgeRule { None = 0, TopOrBottom = 1, AnyEdge = 2, TopRow = 3 }

    public sealed class PartDef
    {
        public PartKind Kind;
        public string Name;
        public int FootW, FootH;          // cells, before any miniaturise pick
        public EdgeRule Edge;
        public double Cost1;               // USD at tier 1
        public double Heat1, Draw1;        // W at tier 1
        public double Mass;                // g
        public TrackId? Track;             // the track whose tier scales it (null: fixed part)
        public double PointsPerTier = 1.40, CostPerTier = 1.10, HeatPerTier = 1.0, DrawPerTier = 1.0;
    }

    public sealed class TierDef
    {
        public TrackId Track;
        public int Tier;             // 1-based
        public string Name;
        public int Year;             // date gate (available from week 1 of this year)
        public int Rp;               // research points (0 for tier 1)
        public double Cash;          // USD (0 for tier 1)
        public long MasteryUnits;    // units shipped with tier-1 below needed (0 = no gate)
        public string Effect;        // one line for the tile
    }

    public sealed class TrackDef
    {
        public TrackId Id;
        public string Name;
        public string Short;
        public int Drp;
        public double K;
        public int LastYear;
        public int Tiers;
    }

    public sealed class SegmentDef
    {
        public Band Band;
        public double[] Omega2000, Omega2010, Omega2020;   // per axis, sum 1
        public double[] Med0;                               // fallback medians in 2000 (axis points)
        public double Elasticity;                           // e_s
        public double Ref2000;                              // reference price in 2000
        public double Lo2000, Hi2000;                       // band bounds in 2000 (Hi = +inf for Flagship)
        public double MassComfort2000;
        public double Mix2000, Mix2012, Mix2024;
    }

    public sealed class RivalDef
    {
        public string Name;
        public string Short;          // model prefix, e.g. "K"
        public string Personality;
        public uint Color;            // 0xRRGGBB
        public double[] BandWeight;   // V, M, F
        public double Ambition;
        public Axis? AmbitionAxis;    // axis whose ω is raised by AxisBoost in its designer
        public double AxisBoost;
        public double Markup;
        public int CadenceWeeks;
        public double LagYears;
        public double ScreenLagYears = -1;   // its lag for screens (-1: the same)
        public int EntersYear = StartYearOfAll;
        public int Venue = 1;         // where it shows its phones
        private const int StartYearOfAll = 2000;
        public double ValueFloor;     // minimum x (value ratio) the rival prices to
        public double ValueCeiling = 99; // maximum x: above it the rival raises its price within the band (M1 tuning)
        public double StartCash;
        public double LaunchP;        // p_launch of its usual venue
        public double LaunchCost;
        public double MarketingShare; // weekly marketing as a share of product revenue
        public string Reaction;
    }

    public sealed class PersonaDef
    {
        public string Name;
        public string Voice;
        // weights for Q, V, F, M, I, C (Hy at 1)
        public double Q, V, F, M, I, C;
    }

    public sealed class LoanDef
    {
        public string Name;
        public double Amount, Rate;
        public int Years;
        public double MinRevenue;
    }

    public sealed class VenueDef
    {
        public string Name;
        public double P, Cost;
        public int Tier;       // hype venue tier 0..4
        public int MinFacility;
    }

    public static partial class Defs
    {
        public const int StartYear = 2000;
        public const int EndYear = 2032;
        public const int WeeksPerYear = 52;
        public const double StartCash = 1_500_000;
        public const double CellMm = 8.0;

        // ---------------------------------------------------------------- axes and colours (§5.1, §14.2)
        public static readonly string[] AxisNames = { "PERF", "SCREEN", "STAMINA", "BUILD", "FEATURES" };
        public static readonly uint[] AxisColors = { 0xFFB02E, 0x2EC4B6, 0x4C9BFF, 0xA47CFF, 0x9BD94C };
        public static readonly string[] BandNames = { "Value", "Mainstream", "Flagship" };

        // ---------------------------------------------------------------- parts (§5.3)
        public static readonly PartDef[] Parts =
        {
            new PartDef { Kind = PartKind.Soc, Name = "SoC", FootW = 2, FootH = 2, Edge = EdgeRule.None, Cost1 = 8, Heat1 = 0.55, Draw1 = 0.14, Mass = 2, Track = TrackId.Silicon, HeatPerTier = 1.12, DrawPerTier = 1.08 },
            new PartDef { Kind = PartKind.Radio, Name = "Radio", FootW = 2, FootH = 2, Edge = EdgeRule.TopOrBottom, Cost1 = 10, Heat1 = 0.30, Draw1 = 0.10, Mass = 4, Track = TrackId.Radio, HeatPerTier = 1.10, DrawPerTier = 1.07 },
            new PartDef { Kind = PartKind.Audio, Name = "Audio", FootW = 1, FootH = 2, Edge = EdgeRule.AnyEdge, Cost1 = 2, Heat1 = 0, Draw1 = 0.01, Mass = 2 },
            new PartDef { Kind = PartKind.Vibration, Name = "Vibration", FootW = 1, FootH = 1, Edge = EdgeRule.None, Cost1 = 1, Heat1 = 0.02, Draw1 = 0.01, Mass = 2 },
            new PartDef { Kind = PartKind.IrPort, Name = "IR port", FootW = 1, FootH = 1, Edge = EdgeRule.AnyEdge, Cost1 = 2, Heat1 = 0.01, Draw1 = 0.01, Mass = 1 },
            // second chips: the line's own cost and points are in LineStats
            new PartDef { Kind = PartKind.Memory, Name = "Memory chip", FootW = 1, FootH = 1, Edge = EdgeRule.None, Mass = 1 },
            new PartDef { Kind = PartKind.Storage, Name = "Storage chip", FootW = 1, FootH = 1, Edge = EdgeRule.None, Mass = 1 },
            // one camera; Bench.Footprint grows it with its lenses
            new PartDef { Kind = PartKind.Camera, Name = "Camera", FootW = 2, FootH = 2, Edge = EdgeRule.None, Mass = 2 },
            X(PartKind.Torch), X(PartKind.Music), X(PartKind.LoudSpeaker), X(PartKind.CardSlot), X(PartKind.WayFinder), X(PartKind.FrontCamera), X(PartKind.FingerKey),
            X(PartKind.TapPay), X(PartKind.AirCharge), X(PartKind.FaceKey), X(PartKind.BigSound), X(PartKind.SkyText), X(PartKind.MagnetBack),
        };

        /// <summary>The board part of an extra, from its row in Lines.Extras.</summary>
        private static PartDef X(PartKind k)
        {
            var x = Lines.ExtraOf(k);
            return new PartDef { Kind = k, Name = x.Name, FootW = x.Cells, FootH = 1, Edge = x.Edge, Cost1 = x.Cost, Draw1 = x.Draw, Heat1 = x.Draw, Mass = 1 };
        }

        public static PartDef Part(PartKind k) { return Parts[(int)k]; }

        // What one generation of each line gives and costs (docs/DEPTH.md 3 and 4.3), indexed by LineId.
        /// <summary>Points at generation 1; each further one is x1.40. Screen, Battery and Body have their own formulas.</summary>
        public static readonly double[] LinePoints = { 16, 3.6, 2.4, 0, 14, 0, 20, 4, 0 };
        /// <summary>Dollars at generation 1 and the growth a generation. The camera has its own table.</summary>
        public static readonly double[] LineCost = { 8, 1.8, 1.2, 0, 0, 0, 10, 0, 0 };
        public static readonly double[] LineCostGrowth = { 1.10, 1.12, 1.14, 1.10, 1, 1, 1.10, 1, 1 };
        /// <summary>Factor on the part's cost, heat and draw for each Leaner.</summary>
        public static readonly double[] LeanCost = { 0.84, 0.84, 0.84, 0.84, 0.84, 0.84, 0.84, 1, 0.84 };
        public static readonly double[] LeanHeat = { 0.90, 1, 1, 1, 0.90, 1, 0.88, 1, 1 };
        public static readonly double[] LeanDraw = { 1, 1, 1, 0.88, 1, 1, 1, 1, 1 };
        /// <summary>Factor on the line's points for each Stronger (battery: energy in the same cells; body: BUILD).</summary>
        public static readonly double[] StrongPoints = { 1.10, 1.10, 1.10, 1.10, 1.10, 1.05, 1.10, 1.10, 1.06 };
        public const double PointsPerGen = 1.40, StrongCost = 1.05, RefineCost = 0.95;
        /// <summary>A second memory or storage chip gives this part of the line's points again.</summary>
        public const double SecondChipShare = 0.60;
        public static readonly double[] CameraCost = { 0, 8, 9, 10, 11, 12, 13, 18, 20, 27, 30 };
        public const double CameraWattsPerLens = 0.02;
        public static int Lenses(int camera) { return camera >= 9 ? 3 : camera >= 7 ? 2 : camera >= 1 ? 1 : 0; }
        /// <summary>The memory generation each software generation wants; below it the phone feels slow.</summary>
        public static readonly int[] SoftwareWants = { 0, 0, 0, 0, 2, 3, 4, 5, 6, 7, 7 };
        public const double HungrySoftware = 0.90, KeySoftwareOnTouch = 0.85;
        public const double SoftwareWattsFrom5 = 0.03;
        /// <summary>The people who built it: +0.08% on a line for each point of the skill that serves it, at most +2%.</summary>
        public const double PolishPerSkill = 0.0008, PolishMax = 0.02;
        public const double SealCooling = 0.85;
        public const double FoldCost = 70, FoldScreen = 1.15, FoldDefects = 1.4, FoldPocket = 1.35;
        public const double RadioPerfShare = 0.30;
        public const double AudioFeat = 4, VibrationFeat = 3, IrFeat = 6;     // at least this, or a part of the phone's other features
        public const double AudioShare = 0.04, VibrationShare = 0.03, IrShare = 0.05;
        public const double MinClock = 0.60, MaxClock = 1.00;

        // Display (§5.3): area A = 0.48 d² (d in cm); tech cost 3 + 0.55 A, density 0.15 A; SCREEN = 1.8 tech + 2.2 density.
        public const double DisplayBase = 3, DisplayTechPerCm2 = 0.55, DisplayDensityPerCm2 = 0.15;
        public const double DisplayTechRatio = 1.8, DisplayDensityRatio = 2.2;
        public const double DisplayHeatPerCm2 = 0.006, DisplayDrawPerCm2 = 0.008, DisplayMassPerCm2 = 0.4;
        public const double GlassHeatPerCm2 = 0.0055, GlassDrawPerCm2 = 0.012;       // touch and fold
        public const double DisplayAspectW = 0.6, DisplayAspectH = 0.8;      // 3:4 portrait
        public const double MinDiagonal = 1.4;

        // Battery chemistries by Cells tier (§5.4, §6.3; Li-ion at $1.60/Wh per open question 2).
        public static double CellDensity(int tier) { var g = Lines.Gen(LineId.Battery, tier); return g != null ? g.Value : 0.15; }
        public static double CellCostPerWh(int tier) { return tier <= 1 ? 1.10 : 1.60 * Math.Pow(0.95, tier - 2); }
        public static double CellMassPerWh(int tier) { return tier <= 1 ? 18 : 7 * Math.Pow(0.92, tier - 2); }
        public static string ChemistryName(int tier)
        {
            var g = Lines.Gen(LineId.Battery, tier);
            return g != null ? g.Name : "";
        }
        public const int MinBatteryCells = 6;

        // Shell (§5.3, §5.4): ABS.
        public const double ShellCostPerCm2 = 0.035, ShellRatio = 2.0, ShellMassPerCm2 = 0.20;
        public const double CoolingPerCm2 = 0.010;
        public const double BaseDraw = 0.03;
        public const double HotSpotHeat = 0.15, HotSpotStaminaLoss = 0.05;

        // Input (§5.3).
        public static readonly string[] InputNames = { "Full keypad", "Compact keypad", "Slider", "Touch", "Fold" };
        public static readonly double[] InputZoneMm = { 40, 28, 20, 0, 0 };
        public static readonly double[] InputMass = { 6, 5, 8, 2, 12 };
        public static readonly int[] InputAssemblyTier = { 1, 3, 5, 6, 9 };
        public const double InputCost = 3, InputFeat = 3;

        // Assembly (§5.2): caps at tier 1 and the step per tier from t2 on.
        public const double WMin1 = 42, WMax = 62, HMin = 95, HMax1 = 140, TMin1 = 16, TMax = 26;
        public static double WMin(int asm) { return WMin1 - 2 * Math.Max(0, asm - 1); }
        public static double HMaxCap(int asm) { return HMax1 + 5 * Math.Max(0, asm - 1); }
        public static double TMin(int asm) { return TMin1 - 1.5 * Math.Max(0, asm - 1); }

        // Bodies (docs/DEPTH.md 5.1), by Body generation; index 0 unused. Keypad caps stop growing at 5.
        public static readonly double[] BodyBuild = { 1, 1, 1.04, 1.08, 1.12, 1.18, 1.9, 2.6, 3.6, 4.6 };
        public static readonly double[] BodyCooling = { 0.8, 0.8, 0.8, 0.8, 0.8, 0.8, 0.9, 1.2, 1.2, 1.2 };
        public const double GlassWMin = 62, GlassWMax = 75, GlassHMin = 108, FoldHMin = 145, FoldTMin = 7.5, GlassTMax = 16;
        public static readonly double[] GlassHMax = { 0, 0, 0, 0, 0, 0, 124, 144, 163, 163 };
        public static readonly double[] GlassTMin = { 0, 0, 0, 0, 0, 0, 9.0, 8.2, 7.4, 6.7 };
        /// <summary>Glass beside, and above and below, the picture on a touch phone.</summary>
        public static readonly double[] GlassSide = { 0, 0, 0, 0, 0, 0, 5, 3.5, 1.5, 1.5 };
        public static readonly double[] GlassEnds = { 0, 0, 0, 0, 0, 0, 36, 28, 8, 8 };
        public const double ThinnerPerStrong = 0.3, BodyLeanMass = 0.94, BodyLeanCooling = 1.05;
        // Assembly cost and the contract maker (§5.4).
        public const double AssemblyBase = 3, AssemblyPerPart = 0.60, ContractMarkup = 1.12;
        public static double Deflation(int age) { return Math.Max(0.35, Math.Pow(0.86, Math.Max(0, age))); }

        // BUILD thinness reference (§5.4).
        public static double TRef(int year) { return year <= 2006 ? 20 : Math.Max(7, 20 - (year - 2006)); }

        // ---------------------------------------------------------------- research (§6)
        public static readonly TrackDef[] Tracks =
        {
            new TrackDef { Id = TrackId.Silicon, Name = "Silicon", Short = "SIL", Drp = 40, K = 1500, LastYear = 2031, Tiers = 12 },
            new TrackDef { Id = TrackId.Process, Name = "Process", Short = "PRC", Drp = 40, K = 1500, LastYear = 2030, Tiers = 1 },
            new TrackDef { Id = TrackId.Radio, Name = "Radio", Short = "RAD", Drp = 40, K = 1500, LastYear = 2029, Tiers = 9 },
            new TrackDef { Id = TrackId.Display, Name = "Display", Short = "DSP", Drp = 40, K = 2500, LastYear = 2031, Tiers = 12 },
            new TrackDef { Id = TrackId.Cells, Name = "Cells", Short = "CEL", Drp = 40, K = 1200, LastYear = 2030, Tiers = 10 },
            new TrackDef { Id = TrackId.Assembly, Name = "Assembly", Short = "ASM", Drp = 25, K = 1200, LastYear = 2029, Tiers = 9 },
        };
        public static TrackDef Track(TrackId t) { return Tracks[(int)t]; }
        public static int TrackCount { get { return Tracks.Length; } }

        /// <summary>The line a 0.2.0 track became; null for Process, which is gone.</summary>
        public static LineId? LineOf(TrackId t)
        {
            switch (t)
            {
                case TrackId.Silicon: return LineId.Chip;
                case TrackId.Radio: return LineId.Network;
                case TrackId.Display: return LineId.Screen;
                case TrackId.Cells: return LineId.Battery;
                case TrackId.Assembly: return LineId.Body;
                default: return null;
            }
        }

        public static int EraOfYear(int y) { return y <= 2006 ? 1 : y <= 2013 ? 2 : y <= 2019 ? 3 : y <= 2025 ? 4 : 5; }

        private static readonly TierDef[][] TierTable = BuildTiers();

        /// <summary>A generation under its 0.2.0 name (docs/DEPTH.md 8.5); use Lines.Gen in new code.</summary>
        public static TierDef Tier(TrackId t, int tier)
        {
            var list = TiersOf(t);
            return tier >= 1 && tier <= list.Length ? list[tier - 1] : null;
        }

        public static TierDef[] TiersOf(TrackId t) { return TierTable[(int)t]; }

        private static TierDef[][] BuildTiers()
        {
            var all = new TierDef[6][];
            for (int ti = 0; ti < 6; ti++)
            {
                var line = LineOf((TrackId)ti);
                var arr = new TierDef[line == null ? 1 : Lines.Line(line.Value).Gens];
                for (int i = 0; i < arr.Length; i++)
                {
                    var td = new TierDef { Track = (TrackId)ti, Tier = i + 1, Year = StartYear, Name = "Process", Effect = "" };
                    if (line != null)
                    {
                        var g = Lines.Gen(line.Value, i + 1);
                        td.Name = g.Name; td.Year = g.Year; td.Effect = g.Number + (g.News.Length > 0 ? ", " + g.News : "");
                        td.Rp = (int)Lines.BigRp(line.Value, i + 1, g.Week); td.Cash = Lines.BigCash(line.Value, i + 1, g.Week);
                    }
                    arr[i] = td;
                }
                all[ti] = arr;
            }
            return all;
        }

        private static readonly double[] MaxDiagonals = { 0, 2.0, 2.2, 2.4, 2.6, 2.8, 3.5, 4.0, 4.8, 5.5, 6.3, 6.7, 7.0 };
        /// <summary>The largest picture behind keys, whatever the screen.</summary>
        public const double KeypadMaxDiagonal = 2.8;
        public static double DisplayMaxDiagonal(int tier) { return MaxDiagonals[Math.Max(0, Math.Min(12, tier))]; }
        public static double DisplayBezel(int tier) { return Math.Max(1.0, 4.0 - 0.5 * (tier - 1)); }

        // RP generation (§6.4).
        public static double RpPerWeek(int heads, double skill, double morale, int labLevel, bool chiefEngineer)
        {
            double rp = 4 * Math.Pow(Math.Max(1, heads), 0.55) * (0.5 + 0.1 * skill) * morale * (1 + 0.05 * labLevel);
            if (chiefEngineer) rp *= 1.10;
            return rp;
        }
        public static double LabCost(int level) { return 50_000 * Math.Pow(1.35, level); }

        // ---------------------------------------------------------------- market (§7)
        public static readonly SegmentDef[] Segments =
        {
            new SegmentDef { Band = Band.Value,
                Omega2000 = new[] { .12, .14, .30, .14, .30 }, Omega2010 = new[] { .12, .20, .28, .12, .28 }, Omega2020 = new[] { .14, .22, .26, .12, .26 },
                Med0 = new[] { 14.0, 15, 30, 14, 28 }, Elasticity = 2.5, Ref2000 = 69, Lo2000 = 0, Hi2000 = 99.999, MassComfort2000 = 140,
                Mix2000 = .45, Mix2012 = .35, Mix2024 = .33 },
            new SegmentDef { Band = Band.Mainstream,
                Omega2000 = new[] { .16, .18, .26, .14, .26 }, Omega2010 = new[] { .16, .24, .22, .16, .22 }, Omega2020 = new[] { .18, .24, .20, .16, .22 },
                Med0 = new[] { 24.0, 26, 36, 18, 38 }, Elasticity = 1.5, Ref2000 = 159, Lo2000 = 100, Hi2000 = 249.999, MassComfort2000 = 120,
                Mix2000 = .40, Mix2012 = .40, Mix2024 = .40 },
            new SegmentDef { Band = Band.Flagship,
                Omega2000 = new[] { .20, .22, .18, .20, .20 }, Omega2010 = new[] { .22, .24, .14, .20, .20 }, Omega2020 = new[] { .22, .24, .14, .18, .22 },
                Med0 = new[] { 40.0, 42, 42, 24, 48 }, Elasticity = 0.8, Ref2000 = 349, Lo2000 = 250, Hi2000 = double.PositiveInfinity, MassComfort2000 = 110,
                Mix2000 = .15, Mix2012 = .25, Mix2024 = .27 },
        };

        public static readonly double[] AxisGrowth = { 1.24, 1.18, 1.06, 1.08, 1.14 };
        public const double HandsetD0 = 38000, HandsetG = 6.0, HandsetK = 0.45, HandsetYMid = 2008;
        public const double SpilloverHandicap = 1.2;
        public const double ChannelCut = 0.25;
        /// <summary>The lowest a rival prices a phone, × its unit cost. Rivals keep 75% of the price, so they break even at 1 / 0.75 = 1.333.</summary>
        public const double RivalPriceFloor = 1.34;
        public static readonly double U0Mature = Math.Log(2);
        /// <summary>
        /// The many small makers nobody names: how much more they and "no phone this year" weigh against the named ones than
        /// in 2000 (year, factor; straight lines between). They crowd in when phones take off and thin out later.
        /// </summary>
        public static readonly double[] OthersYear = { 2001, 2002, 2003, 2006, 2013, 2018, 2021, 2023, 2026 }, OthersWeight = { 1, 5.0, 6.6, 8.4, 7.4, 5.6, 3.6, 2.0, 0.8 };
        /// <summary>What rivals pay for a phone, as a part of its unit cost: from 2003 they order by the million.</summary>
        public const double RivalScale = 0.88;
        /// <summary>From 2003: how hard rivals try in the low, middle and top band. The top one is judged beside cheaper phones with the same parts.</summary>
        public const double RivalTopLag = 0.4;    // their best phones get new parts first: part of their usual lag
        /// <summary>The rivals' lag, times this: colour takes them longer, up to 2006, and everybody slows down when parts are all good, from 2012 to 2020.</summary>
        public static double RivalSlower(int year) { return year >= 2003 && year <= 2006 ? 2.0 : 1 + 1.05 * Math.Max(0, Math.Min(1, (year - 2012) / 8.0)); }
        public static readonly double[] RivalEffort = { 0.81, 0.87, 1.30 };

        // Body size (§5.4, §8.1): what a pocket takes in each band, and how reviewers mark what sticks out.
        public static readonly double[] PocketCm3 = { 127, 120, 110 };
        public const double BulkPerCm3 = 0.025, BulkMax = 1.5;
        /// <summary>The most stamina can count, × the band's median.</summary>
        public const double StaminaCap = 1.5;

        // Rating (§8.1).
        public const double RatingBase = 5.5;
        public const double ExpoHitLine = 8.0;

        public static readonly PersonaDef[] Personas =
        {
            new PersonaDef { Name = "The Benchmark", Voice = "Spec sheets, charts and per-dollar tables", Q = 1.4, V = 0.6, F = 0.8, M = 1.0, I = 1.3, C = 1.0 },
            new PersonaDef { Name = "Pocket Money", Voice = "A value columnist with a budget", Q = 0.7, V = 1.6, F = 0.8, M = 0.8, I = 0.6, C = 1.0 },
            new PersonaDef { Name = "Field Notes", Voice = "A week of daily use", Q = 0.9, V = 0.8, F = 1.4, M = 1.2, I = 1.1, C = 1.0 },
        };

        // Rivals (§7.5): the slice has three.
        public static readonly RivalDef[] Rivals =
        {
            new RivalDef { Name = "Kobbel", Short = "K", Personality = "Budget brawler", Color = 0xE0603A, BandWeight = new[] { 0.7, 0.3, 0.0 },
                Ambition = 0.85, Markup = 1.35, CadenceWeeks = 20, LagYears = 1.5, ValueFloor = 1.1, ValueCeiling = 1.15, StartCash = 3_000_000, LaunchP = 0.02, LaunchCost = 25_000, MarketingShare = 0.04,
                Reaction = "Cuts price 12% on share loss; starts a price war when undercut" },
            new RivalDef { Name = "Vantine Atelier", Short = "Sola ", Personality = "Premium design house", Color = 0xD9C8A9, BandWeight = new[] { 0.0, 0.3, 0.7 },
                Ambition = 1.15, AmbitionAxis = Axis.Build, AxisBoost = 0.08, Markup = 2.2, CadenceWeeks = 52, LagYears = 0.5, ValueFloor = 0.85, ValueCeiling = 0.90, StartCash = 5_000_000, LaunchP = 0.04, LaunchCost = 150_000, MarketingShare = 0.08,
                Reaction = "Never cuts price; answers with a special edition" },
            new RivalDef { Name = "Echoline", Short = "E", Personality = "Fast follower", Color = 0x7A8CA3, BandWeight = new[] { 0.3, 0.5, 0.2 },
                Ambition = 0.95, Markup = 1.6, CadenceWeeks = 26, LagYears = 0.8, ValueFloor = 1.0, ValueCeiling = 1.00, StartCash = 3_000_000, LaunchP = 0.02, LaunchCost = 25_000, MarketingShare = 0.05,
                Reaction = "Clones your best seller 12-16 weeks later at 90% of your price" },
            // the later two (docs/DEPTH.md 6)
            new RivalDef { Name = "Corvane", Short = "C", Personality = "One phone, all glass", Color = 0x2B5FD9, BandWeight = new[] { 0.2, 0.4, 0.4 }, EntersYear = 2007,
                Ambition = 1.05, Markup = 1.6, CadenceWeeks = 44, LagYears = 0.5, ScreenLagYears = 0, ValueFloor = 0.95, ValueCeiling = 1.00, StartCash = 60_000_000, LaunchP = 0.07, LaunchCost = 1_200_000, MarketingShare = 0.07, Venue = 3,
                Reaction = "Doubles its advertising for 8 weeks when it loses share" },
            new RivalDef { Name = "Zhurav", Short = "Z", Personality = "Big, bright and everywhere", Color = 0x35C24A, BandWeight = new[] { 0.5, 0.4, 0.1 }, EntersYear = 2016,
                Ambition = 0.95, Markup = 1.35, CadenceWeeks = 16, LagYears = 0.8, ValueFloor = 1.05, ValueCeiling = 1.10, StartCash = 80_000_000, LaunchP = 0.04, LaunchCost = 400_000, MarketingShare = 0.05, Venue = 2,
                Reaction = "Answers a loss with two launches within 8 weeks" },
        };

        // Launch venues (§7.4).
        public static readonly VenueDef[] Venues =
        {
            new VenueDef { Name = "No event", P = 0, Cost = 0, Tier = 0, MinFacility = 1 },
            new VenueDef { Name = "Garage demo", P = 0.02, Cost = 25_000, Tier = 1, MinFacility = 1 },
            new VenueDef { Name = "Expo booth", P = 0.04, Cost = 150_000, Tier = 2, MinFacility = 2 },
            new VenueDef { Name = "Keynote hall", P = 0.07, Cost = 1_200_000, Tier = 3, MinFacility = 3 },
            new VenueDef { Name = "Arena", P = 0.10, Cost = 8_000_000, Tier = 4, MinFacility = 5 },
        };

        // Loans (§11.3).
        public static readonly LoanDef[] Loans =
        {
            new LoanDef { Name = "Small", Amount = 250_000, Rate = 0.06, Years = 2, MinRevenue = 0 },
            new LoanDef { Name = "Medium", Amount = 2_000_000, Rate = 0.09, Years = 3, MinRevenue = 4_000_000 },
            new LoanDef { Name = "Large", Amount = 15_000_000, Rate = 0.12, Years = 5, MinRevenue = 30_000_000 },
        };
        public const double OverdraftRate = 0.18;
        public const double OverdraftFloorMin = 750_000;
        public const int InsolvencyWeeks = 8;

        // Production (§9).
        public const int MinBatch = 2000;
        public const double DepositShare = 0.30;
        public const int ContractLeadWeeks = 4;
        public const int ContractCapacityPerWeek = 15_000;
        public const double RushCost = 0.15;
        public const double HoldingPerWeek = 0.005;
        public const double ToolingBase = 15_000, ToolingPerPart = 2_000;
        public const double BaseDefectRate = 0.03;
        public const double ReturnExtraCost = 5;

        public static readonly string[] CompanyColors = { "#FF6B9A", "#E8E8E8", "#00C2A8", "#6C7BFF", "#F28C28", "#C77DFF", "#3DDC97", "#FF4FD8", "#8FD3FF", "#B8F35C", "#FF8F70", "#7FE0D8" };
    }
}
