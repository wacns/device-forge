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
    public enum PartKind { Soc = 0, Radio = 1, Audio = 2, Vibration = 3, IrPort = 4 }

    public enum InputKind { FullKeypad = 0, CompactKeypad = 1, Slider = 2 }

    /// <summary>Which edge rule a part follows (§5.5 rules 2 and 4).</summary>
    public enum EdgeRule { None = 0, TopOrBottom = 1, AnyEdge = 2 }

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

    public sealed class FacilityDef
    {
        public int Tier;
        public string Name;
        public double Cost;
        public int StaffCap;
        public int Bays;
        public string Unlock;          // shown condition
        public double WeeklyCost;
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

    public static class Defs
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
            new PartDef { Kind = PartKind.Soc, Name = "SoC", FootW = 2, FootH = 2, Edge = EdgeRule.None, Cost1 = 11, Heat1 = 0.55, Draw1 = 0.14, Mass = 2, Track = TrackId.Silicon, HeatPerTier = 1.25, DrawPerTier = 1.15 },
            new PartDef { Kind = PartKind.Radio, Name = "Radio", FootW = 2, FootH = 2, Edge = EdgeRule.TopOrBottom, Cost1 = 10, Heat1 = 0.30, Draw1 = 0.10, Mass = 4, Track = TrackId.Radio, HeatPerTier = 1.15, DrawPerTier = 1.10 },
            new PartDef { Kind = PartKind.Audio, Name = "Audio", FootW = 1, FootH = 2, Edge = EdgeRule.AnyEdge, Cost1 = 2, Heat1 = 0, Draw1 = 0.01, Mass = 2 },
            new PartDef { Kind = PartKind.Vibration, Name = "Vibration", FootW = 1, FootH = 1, Edge = EdgeRule.None, Cost1 = 1, Heat1 = 0.02, Draw1 = 0.01, Mass = 2 },
            new PartDef { Kind = PartKind.IrPort, Name = "IR port", FootW = 1, FootH = 1, Edge = EdgeRule.AnyEdge, Cost1 = 2, Heat1 = 0.01, Draw1 = 0.01, Mass = 1 },
        };

        public static PartDef Part(PartKind k) { return Parts[(int)k]; }

        // SoC split (§5.3): core $8 at r 2.0 → PERF scaled by clock; memory $3 at r 2.0 → 60% PERF / 40% FEAT.
        public const double SocCoreCost = 8, SocMemCost = 3;
        public const double SocRatio = 2.0;
        public const double RadioPoints1 = 20, RadioPerfShare = 0.30;
        public const double AudioFeat = 4, VibrationFeat = 3, IrFeat = 6;     // r 2.0, 3.0, 3.0
        public const double MinClock = 0.60, MaxClock = 1.00;

        // Display (§5.3): area A = 0.48 d² (d in cm); tech cost 3 + 0.55 A, density 0.15 A; SCREEN = 1.8 tech + 2.2 density.
        public const double DisplayBase = 3, DisplayTechPerCm2 = 0.55, DisplayDensityPerCm2 = 0.15;
        public const double DisplayTechRatio = 1.8, DisplayDensityRatio = 2.2;
        public const double DisplayHeatPerCm2 = 0.006, DisplayDrawPerCm2 = 0.008, DisplayMassPerCm2 = 0.4;
        public const double DisplayAspectW = 0.6, DisplayAspectH = 0.8;      // 3:4 portrait
        public const double MinDiagonal = 1.4;

        // Battery chemistries by Cells tier (§5.4, §6.3; Li-ion at $1.60/Wh per open question 2).
        public static double CellDensity(int tier) { return tier <= 1 ? 0.15 : 0.25 * Math.Pow(1.18, tier - 2); }
        public static double CellCostPerWh(int tier) { return tier <= 1 ? 1.10 : 1.60 * Math.Pow(0.95, tier - 2); }
        public static double CellMassPerWh(int tier) { return tier <= 1 ? 18 : 7 * Math.Pow(0.92, tier - 2); }
        public static string ChemistryName(int tier)
        {
            switch (tier) { case 1: return "NiMH"; case 2: return "Li-ion"; case 3: return "Li-ion II"; case 4: return "Li-poly"; default: return "Cells t" + tier; }
        }
        public const int MinBatteryCells = 6;

        // Shell (§5.3, §5.4): ABS.
        public const double ShellCostPerCm2 = 0.035, ShellRatio = 2.0, ShellDissipation = 0.8, ShellMassPerCm2 = 0.20;
        public const double CoolingPerCm2 = 0.010;
        public const double BaseDraw = 0.03;
        public const double HotSpotHeat = 0.15, HotSpotStaminaLoss = 0.05;

        // Input (§5.3).
        public static readonly string[] InputNames = { "Full keypad", "Compact keypad", "Slider" };
        public static readonly double[] InputZoneMm = { 40, 28, 20 };
        public static readonly double[] InputMass = { 6, 5, 8 };
        public static readonly int[] InputAssemblyTier = { 1, 3, 5 };
        public const double InputCost = 3, InputFeat = 3;

        // Assembly (§5.2): caps at tier 1 and the step per tier from t2 on.
        public const double WMin1 = 42, WMax = 62, HMin = 95, HMax1 = 140, TMin1 = 16, TMax = 26;
        public static double WMin(int asm) { return WMin1 - 2 * Math.Max(0, asm - 1); }
        public static double HMaxCap(int asm) { return HMax1 + 5 * Math.Max(0, asm - 1); }
        public static double TMin(int asm) { return TMin1 - 1.5 * Math.Max(0, asm - 1); }

        // Assembly cost and the contract maker (§5.4).
        public const double AssemblyBase = 3, AssemblyPerPart = 0.60, ContractMarkup = 1.12;
        public static double Deflation(int age) { return Math.Max(0.35, Math.Pow(0.86, Math.Max(0, age))); }

        // BUILD thinness reference (§5.4).
        public static double TRef(int year) { return year <= 2006 ? 20 : Math.Max(7, 20 - (year - 2006)); }

        // ---------------------------------------------------------------- research (§6)
        public static readonly TrackDef[] Tracks =
        {
            new TrackDef { Id = TrackId.Silicon, Name = "Silicon", Short = "SIL", Drp = 40, K = 1500, LastYear = 2031, Tiers = 12 },
            new TrackDef { Id = TrackId.Process, Name = "Process", Short = "PRC", Drp = 40, K = 1500, LastYear = 2030, Tiers = 8 },
            new TrackDef { Id = TrackId.Radio, Name = "Radio", Short = "RAD", Drp = 40, K = 1500, LastYear = 2029, Tiers = 9 },
            new TrackDef { Id = TrackId.Display, Name = "Display", Short = "DSP", Drp = 40, K = 2500, LastYear = 2031, Tiers = 12 },
            new TrackDef { Id = TrackId.Cells, Name = "Cells", Short = "CEL", Drp = 40, K = 1200, LastYear = 2030, Tiers = 10 },
            new TrackDef { Id = TrackId.Assembly, Name = "Assembly", Short = "ASM", Drp = 25, K = 1200, LastYear = 2029, Tiers = 10 },
        };
        public static TrackDef Track(TrackId t) { return Tracks[(int)t]; }
        public static int TrackCount { get { return Tracks.Length; } }

        // Hand-set Era 1 tier names and dates (§6.3); later tiers are generated (§6.3 formula, re-anchored per open question 4).
        private static readonly string[][] TierNames =
        {
            new[] { "Mote", "Mote II", "Quill", "Quill II", "Arc", "Arc II" },
            new[] { "N-350", "N-250", "N-180", "N-130" },
            new[] { "Link-1", "Link-2", "Link-3", "Link-4", "Link-5" },
            new[] { "Mono", "4-Grey", "Colour Passive", "Colour Active", "Fine Active" },
            new[] { "NiMH", "Li-ion", "Li-ion II", "Li-poly" },
            new[] { "Hand line", "Fine pitch", "Compact keys", "Tight build", "Slider" },
        };
        private static readonly int[][] TierYears =
        {
            new[] { 2000, 2000, 2001, 2002, 2004, 2006 },
            new[] { 2000, 2001, 2003, 2005 },
            new[] { 2000, 2000, 2002, 2004, 2006 },
            new[] { 2000, 2000, 2001, 2003, 2005 },
            new[] { 2000, 2000, 2002, 2004 },
            new[] { 2000, 2000, 2001, 2002, 2004 },
        };
        private static readonly string[][] TierEffects =
        {
            new[] { "SoC: core $8, memory $3, 0.55 W", "SoC points x1.40, cost x1.10, heat x1.25", "SoC points x1.40; +storage variant", "SoC points x1.40", "SoC points x1.40", "SoC points x1.40" },
            new[] { "Baseline process", "SoC heat and draw x0.80", "SoC heat and draw x0.80", "SoC heat and draw x0.80" },
            new[] { "Voice radio, $10, 0.30 W", "Voice + text data: points x1.40", "Packet data: points x1.40", "Fast packet: points x1.40", "Broadband: points x1.40" },
            new[] { "Mono panel, max 2.0\"", "4-grey: points x1.40, max 2.2\"", "Colour passive, max 2.4\"", "Colour active, max 2.6\"", "Fine active, max 2.8\"" },
            new[] { "NiMH: 0.15 Wh/cm3, $1.10/Wh", "Li-ion: 0.25 Wh/cm3, 7 g/Wh", "Density x1.18, $/Wh x0.95", "Li-poly: density x1.18" },
            new[] { "W 42-62, H 95-140, T 16-26", "Smaller and thinner; miniaturise pick #1", "Compact keypad (28 mm zone)", "Tight build; miniaturise pick #2", "Slider input (20 mm zone)" },
        };

        public static readonly double[] EraRpMultiplier = { 1.0, 2.4, 3.0, 4.2, 5.0 };
        public static int EraOfYear(int y) { return y <= 2006 ? 1 : y <= 2013 ? 2 : y <= 2019 ? 3 : y <= 2025 ? 4 : 5; }

        private static TierDef[][] _tiers;

        public static TierDef Tier(TrackId t, int tier)
        {
            var list = TiersOf(t);
            return tier >= 1 && tier <= list.Length ? list[tier - 1] : null;
        }

        public static TierDef[] TiersOf(TrackId t)
        {
            if (_tiers == null) BuildTiers();
            return _tiers[(int)t];
        }

        private static void BuildTiers()
        {
            _tiers = new TierDef[Tracks.Length][];
            for (int ti = 0; ti < Tracks.Length; ti++)
            {
                var def = Tracks[ti];
                var arr = new TierDef[def.Tiers];
                int handSet = TierYears[ti].Length;
                for (int L = 1; L <= def.Tiers; L++)
                {
                    int year;
                    string name;
                    string effect;
                    if (L <= handSet)
                    {
                        year = TierYears[ti][L - 1];
                        name = TierNames[ti][L - 1];
                        effect = TierEffects[ti][L - 1];
                    }
                    else
                    {
                        int dh = TierYears[ti][handSet - 1];
                        double f = Math.Pow((double)(L - handSet) / (def.Tiers - handSet), 1.3);
                        year = (int)Math.Round(dh + (def.LastYear - dh) * f);
                        name = def.Name + " " + L;
                        effect = "Next generation";
                    }
                    int rp = 0;
                    double cash = 0;
                    if (L >= 2)
                    {
                        double baseRp = L == 2 ? 40 : L == 3 ? 60 : 60 + def.Drp * (L - 3);
                        if (L == def.Tiers) baseRp += def.Drp;
                        double h = EraRpMultiplier[EraOfYear(year) - 1];
                        rp = (int)Math.Round(baseRp * h);
                        cash = Math.Round(def.K * Math.Pow(rp, 1.5) * Math.Pow(1.02, year - StartYear) / 1000.0) * 1000.0;
                    }
                    long mastery = L >= 4 ? (long)Math.Round(20000 * Math.Pow(1.6, L - 4)) : 0;
                    arr[L - 1] = new TierDef { Track = def.Id, Tier = L, Name = name, Year = year, Rp = rp, Cash = cash, MasteryUnits = mastery, Effect = effect };
                }
                _tiers[ti] = arr;
            }
        }

        public static double DisplayMaxDiagonal(int tier) { return 2.0 + 0.2 * (tier - 1); }
        public static double DisplayBezel(int tier) { return Math.Max(1.0, 4.0 - 0.5 * (tier - 1)); }

        // RP generation (§6.4).
        public const double FounderSkill = 4;
        public const double EngineerSalary = 900, FounderSalary = 600;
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

        // Facilities (§11.2).
        public static readonly FacilityDef[] Facilities =
        {
            new FacilityDef { Tier = 1, Name = "Garage", Cost = 0, StaffCap = 4, Bays = 1, Unlock = "Start", WeeklyCost = 300 },
            new FacilityDef { Tier = 2, Name = "Workshop", Cost = 250_000, StaffCap = 10, Bays = 2, Unlock = "$1M lifetime revenue", WeeklyCost = 500 },
            new FacilityDef { Tier = 3, Name = "Studio Lab", Cost = 2_500_000, StaffCap = 25, Bays = 3, Unlock = "3 devices rated 7 or more", WeeklyCost = 5_000 },
            new FacilityDef { Tier = 4, Name = "Tech Building", Cost = 25_000_000, StaffCap = 60, Bays = 4, Unlock = "$40M revenue a year", WeeklyCost = 50_000 },
            new FacilityDef { Tier = 5, Name = "Campus", Cost = 250_000_000, StaffCap = 150, Bays = 5, Unlock = "$400M revenue a year", WeeklyCost = 500_000 },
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

        // Leads (§11.1).
        public static readonly string[] LeadSeats = { "Chief Engineer", "Ops Lead" };
        public const double LeadSalaryBase = 1500, LeadSalaryPerSkill = 250;

        public static readonly string[] CompanyColors = { "#FF6B9A", "#E8E8E8", "#00C2A8", "#6C7BFF", "#F28C28", "#C77DFF", "#3DDC97", "#FF4FD8", "#8FD3FF", "#B8F35C", "#FF8F70", "#7FE0D8" };
    }
}
