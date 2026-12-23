using System;
using System.Collections.Generic;
using System.Globalization;

namespace DeviceForge.Core
{
    // The nine lines, their 89 generations and the 15 extras (docs/DEPTH.md 3 and 4). Pure data and price rules.

    public sealed class LineDef
    {
        public LineId Id;
        public string Name, Icon;
        public Skill Skill;
        public double Weight, CashK;      // price factors in points and in cash
        public int Gens;
        public string StrongerText, LeanerText;
    }

    public sealed class GenDef
    {
        public LineId Line;
        public int Gen, Year, Month;      // first = 1; the month it opens
        public string Name, Number, News, Picture;   // News: what is new, "" when it is only more of the same
        /// <summary>The number of the line in its base unit: MHz, MB, nits, MP, Wh/cm3, kb/s, things or apps, mm.</summary>
        public double Value;
        public int Week { get { return (Year - Defs.StartYear) * 52 + ((Month - 1) * 52 + 11) / 12; } }
    }

    public sealed class ExtraDef
    {
        public int Id;
        public PartKind Kind;
        public string Name, Picture, Effect;
        public int Year, Month;
        public double Cost, Draw, FeatureShare;
        public int Cells;                 // 0: no place on the board
        public EdgeRule Edge;
        public bool TouchOnly;
        public int Week { get { return (Year - Defs.StartYear) * 52 + ((Month - 1) * 52 + 11) / 12; } }
    }

    public static class Lines
    {
        public const int Count = 9;
        /// <summary>Year whose price the small upgrades of a line's last generation use.</summary>
        public const int AfterLastYear = 2027;

        public static readonly LineDef[] All =
        {
            L(LineId.Chip, "Chip", Skill.Circuit, 1, 1500, 12, "+10% speed", "Cooler, cheaper"),
            L(LineId.Memory, "Memory", Skill.Circuit, 0.6, 1500, 8, "+25% memory", "Cheaper"),
            L(LineId.Storage, "Storage", Skill.Code, 0.6, 1500, 9, "+25% room", "Cheaper"),
            L(LineId.Screen, "Screen", Skill.Craft, 1, 2500, 12, "+10% brightness", "Less power, cheaper"),
            L(LineId.Camera, "Camera", Skill.Craft, 1, 2500, 10, "+10% megapixels", "Cheaper, cooler"),
            L(LineId.Battery, "Battery", Skill.Circuit, 1, 1200, 10, "+5% energy", "Cheaper, lighter"),
            L(LineId.Network, "Network", Skill.Circuit, 1, 1500, 9, "+10% speed", "Cooler, cheaper"),
            L(LineId.Software, "Software", Skill.Code, 1, 1500, 10, "+10% to do", "Whole phone draws 2% less"),
            L(LineId.Body, "Body", Skill.Craft, 0.8, 1200, 9, "0.3 mm thinner", "Lighter, cooler"),
        };

        private static LineDef L(LineId id, string name, Skill skill, double weight, double k, int gens, string strong, string lean)
        {
            return new LineDef { Id = id, Name = name, Icon = IconOf(id), Skill = skill, Weight = weight, CashK = k, Gens = gens, StrongerText = strong, LeanerText = lean };
        }

        /// <summary>The small sign of a line: five of them are the signs of the old tracks.</summary>
        private static string IconOf(LineId id)
        {
            switch (id)
            {
                case LineId.Chip: return "research/track_silicon";
                case LineId.Screen: return "research/track_display";
                case LineId.Battery: return "research/track_cells";
                case LineId.Network: return "research/track_radio";
                case LineId.Body: return "research/track_assembly";
                default: return "icons/line_" + id.ToString().ToLowerInvariant();
            }
        }

        // the drawn pictures of the extras, by id
        private static readonly string[] ExtraKeys = { "torch", "music", "loud", "card", "flash", "way", "front", "finger", "pay", "seal", "air", "face", "big", "sky", "magnet" };

        private static readonly GenDef[] Table =
        {
            // Chip
            G(LineId.Chip, 1, 2000, 1, "Mote", 26, "", "parts/soc_t1"),
            G(LineId.Chip, 2, 2000, 1, "Mote II", 52, "", "parts/soc_t2"),
            G(LineId.Chip, 3, 2001, 1, "Quill", 78, "", "parts/soc_t3"),
            G(LineId.Chip, 4, 2002, 1, "Quill II", 104, "", "parts/soc_t4"),
            G(LineId.Chip, 5, 2004, 1, "Arc", 160, "", "parts/soc_t5"),
            G(LineId.Chip, 6, 2006, 2, "Arc II", 260, "", "parts/soc_t6"),
            G(LineId.Chip, 7, 2009, 1, "Tern", 600, "first chip made for apps", "parts/soc_t7"),
            G(LineId.Chip, 8, 2012, 1, "Tern Duo", 1200, "two cores", "parts/soc_t8"),
            G(LineId.Chip, 9, 2015, 1, "Kestrel", 1600, "four cores", "parts/soc_t9"),
            G(LineId.Chip, 10, 2018, 5, "Kestrel Max", 2100, "eight cores", "parts/soc_t10"),
            G(LineId.Chip, 11, 2021, 1, "Merlin", 2700, "thinks about pictures", "parts/soc_t11"),
            G(LineId.Chip, 12, 2024, 2, "Merlin Max", 3500, "runs the Helper by itself", "parts/soc_t12"),
            // Memory
            G(LineId.Memory, 1, 2000, 1, "Slip", 2, "", "parts/memory_t1"),
            G(LineId.Memory, 2, 2002, 6, "Slip 8", 8, "second chip can go on the board", "parts/memory_t1"),
            G(LineId.Memory, 3, 2005, 3, "Slip 32", 32, "", "parts/memory_t2"),
            G(LineId.Memory, 4, 2007, 8, "Sheaf", 128, "", "parts/memory_t2"),
            G(LineId.Memory, 5, 2010, 2, "Sheaf 512", 512, "", "parts/memory_t3"),
            G(LineId.Memory, 6, 2013, 6, "Ream", 2048, "", "parts/memory_t3"),
            G(LineId.Memory, 7, 2018, 9, "Ream 6", 6144, "", "parts/memory_t4"),
            G(LineId.Memory, 8, 2023, 3, "Ream 12", 12288, "", "parts/memory_t4"),
            // Storage
            G(LineId.Storage, 1, 2000, 1, "Drawer", 1, "", "parts/storage_t1"),
            G(LineId.Storage, 2, 2002, 4, "Drawer 16", 16, "holds songs; second chip can go on the board", "parts/storage_t1"),
            G(LineId.Storage, 3, 2004, 8, "Drawer 128", 128, "", "parts/storage_t2"),
            G(LineId.Storage, 4, 2006, 9, "Cabinet", 1024, "", "parts/storage_t2"),
            G(LineId.Storage, 5, 2010, 9, "Cabinet 8", 8192, "", "parts/storage_t3"),
            G(LineId.Storage, 6, 2014, 4, "Attic", 32768, "", "parts/storage_t3"),
            G(LineId.Storage, 7, 2018, 1, "Attic 128", 131072, "", "parts/storage_t4"),
            G(LineId.Storage, 8, 2022, 4, "Loft", 524288, "", "parts/storage_t4"),
            G(LineId.Storage, 9, 2026, 3, "Loft Wide", 2097152, "", "parts/storage_t4"),
            // Screen
            G(LineId.Screen, 1, 2000, 1, "Mono", 30, "", "parts/display_t1"),
            G(LineId.Screen, 2, 2000, 1, "4-Grey", 40, "four greys", "parts/display_t2"),
            G(LineId.Screen, 3, 2001, 1, "Colour Passive", 60, "first colour", "parts/display_t3"),
            G(LineId.Screen, 4, 2003, 1, "Colour Active", 90, "no smear", "parts/display_t4"),
            G(LineId.Screen, 5, 2005, 6, "Fine Active", 130, "fine dots", "parts/display_t5"),
            G(LineId.Screen, 6, 2007, 1, "Touch Glass", 200, "a finger works it", "parts/display_t6"),
            G(LineId.Screen, 7, 2010, 5, "Sharp Touch", 300, "dots too small to see", "parts/display_t7"),
            G(LineId.Screen, 8, 2013, 1, "Deep Black", 420, "black is truly black", "parts/display_t8"),
            G(LineId.Screen, 9, 2016, 3, "Tall Glass", 600, "tall, thin edges", "parts/display_t9"),
            G(LineId.Screen, 10, 2018, 2, "Smooth Glass", 850, "moves twice as smoothly", "parts/display_t10"),
            G(LineId.Screen, 11, 2022, 1, "Sun Glass", 1300, "readable in full sun", "parts/display_t11"),
            G(LineId.Screen, 12, 2025, 2, "Living Glass", 2000, "slows down to save power", "parts/display_t12"),
            // Camera
            G(LineId.Camera, 1, 2002, 9, "Peep", 0.3, "first camera", "parts/camera_t1"),
            G(LineId.Camera, 2, 2004, 4, "Peep 1", 1.3, "", "parts/camera_t2"),
            G(LineId.Camera, 3, 2006, 5, "Iris", 3, "sharp focus", "parts/camera_t3"),
            G(LineId.Camera, 4, 2009, 6, "Iris 5", 5, "films", "parts/camera_t4"),
            G(LineId.Camera, 5, 2011, 5, "Iris 8", 8, "", "parts/camera_t5"),
            G(LineId.Camera, 6, 2013, 9, "Steady", 12, "no shaky pictures", "parts/camera_t6"),
            G(LineId.Camera, 7, 2015, 5, "Twin", 16, "two lenses: soft backgrounds", "parts/camera_t7"),
            G(LineId.Camera, 8, 2018, 10, "Night", 24, "sees in the dark", "parts/camera_t8"),
            G(LineId.Camera, 9, 2020, 3, "Trio", 48, "three lenses: far zoom", "parts/camera_t9"),
            G(LineId.Camera, 10, 2023, 9, "Trio Pro", 100, "", "parts/camera_t10"),
            // Battery
            G(LineId.Battery, 1, 2000, 1, "Nickel", 0.15, "", "parts/cells_t1"),
            G(LineId.Battery, 2, 2000, 1, "Lithium", 0.25, "much lighter", "parts/cells_t2"),
            G(LineId.Battery, 3, 2002, 1, "Lithium II", 0.3, "", "parts/cells_t3"),
            G(LineId.Battery, 4, 2004, 11, "Slim lithium", 0.35, "flat pouch", "parts/cells_t4"),
            G(LineId.Battery, 5, 2007, 5, "Slim II", 0.41, "", "parts/cells_t5"),
            G(LineId.Battery, 6, 2011, 8, "Dense", 0.48, "", "parts/cells_t5"),
            G(LineId.Battery, 7, 2014, 9, "Dense II", 0.57, "", "parts/cells_t6"),
            G(LineId.Battery, 8, 2017, 5, "Layered", 0.67, "", "parts/cells_t6"),
            G(LineId.Battery, 9, 2020, 10, "Layered II", 0.8, "", "parts/cells_t7"),
            G(LineId.Battery, 10, 2024, 9, "Silicon", 0.94, "", "parts/cells_t8"),
            // Network
            G(LineId.Network, 1, 2000, 1, "Link-1", 10, "voice", "parts/radio_t1"),
            G(LineId.Network, 2, 2000, 1, "Link-2", 40, "text", "parts/radio_t2"),
            G(LineId.Network, 3, 2002, 1, "Link-3", 120, "small web", "parts/radio_t3"),
            G(LineId.Network, 4, 2004, 6, "Link-4", 400, "mail", "parts/radio_t4"),
            G(LineId.Network, 5, 2006, 11, "Link-5", 2000, "video calls", "parts/radio_t5"),
            G(LineId.Network, 6, 2011, 2, "Link-6", 20000, "maps and video anywhere", "parts/radio_t6"),
            G(LineId.Network, 7, 2015, 9, "Link-7", 150000, "", "parts/radio_t7"),
            G(LineId.Network, 8, 2019, 2, "Link-8", 1000000, "", "parts/radio_t8"),
            G(LineId.Network, 9, 2025, 9, "Link-9", 4000000, "no dead corners", "parts/radio_t9"),
            // Software
            G(LineId.Software, 1, 2000, 1, "Menu", 4, "names, clock", "parts/software_t1"),
            G(LineId.Software, 2, 2001, 8, "Menu Plus", 8, "games and tunes", "parts/software_t2"),
            G(LineId.Software, 3, 2003, 6, "Colour Menu", 14, "pictures, themes", "parts/software_t3"),
            G(LineId.Software, 4, 2005, 9, "Pocket Mail", 22, "mail and web", "parts/software_t4"),
            G(LineId.Software, 5, 2007, 1, "Touch One", 36, "made for fingers", "parts/software_t5"),
            G(LineId.Software, 6, 2008, 6, "App Shop", 2000, "other people write programs for it", "parts/software_t6"),
            G(LineId.Software, 7, 2012, 7, "Cloud Keep", 50000, "nothing gets lost", "parts/software_t7"),
            G(LineId.Software, 8, 2016, 8, "Voice", 400000, "it answers", "parts/software_t8"),
            G(LineId.Software, 9, 2019, 9, "Private Mode", 1000000, "keeps secrets", "parts/software_t9"),
            G(LineId.Software, 10, 2024, 5, "Helper", 2000000, "does errands for you", "parts/software_t10"),
            // Body
            G(LineId.Body, 1, 2000, 1, "Hand line", 16, "", "research/assembly_t1"),
            G(LineId.Body, 2, 2000, 1, "Fine pitch", 14.5, "shrink one part", "research/assembly_t2"),
            G(LineId.Body, 3, 2001, 1, "Compact keys", 13, "short keypad", "research/assembly_t3"),
            G(LineId.Body, 4, 2002, 1, "Tight build", 11.5, "shrink one part", "research/assembly_t4"),
            G(LineId.Body, 5, 2004, 9, "Slider", 10, "keys slide away", "research/assembly_t5"),
            G(LineId.Body, 6, 2007, 1, "Glass slab", 9, "no keys at all", "parts/body_t6"),
            G(LineId.Body, 7, 2011, 10, "Metal frame", 8.2, "cools better; shrink one part", "parts/body_t7"),
            G(LineId.Body, 8, 2016, 3, "Edge to edge", 7.4, "big screens", "parts/body_t8"),
            G(LineId.Body, 9, 2021, 6, "Fold", 6.7, "folds in half", "parts/body_t9"),
        };

        private static GenDef G(LineId line, int gen, int year, int month, string name, double value, string news, string picture)
        {
            return new GenDef { Line = line, Gen = gen, Year = year, Month = month, Name = name, Value = value, News = news, Picture = picture, Number = Text(line, value) };
        }

        public static readonly ExtraDef[] Extras =
        {
            X(1, PartKind.Torch, "Torch", 2001, 6, 1, 1, EdgeRule.AnyEdge),
            X(2, PartKind.Music, "Music player", 2002, 5, 3, 1, EdgeRule.None),
            X(3, PartKind.LoudSpeaker, "Loudspeaker", 2003, 9, 2, 1, EdgeRule.AnyEdge),
            X(4, PartKind.CardSlot, "Card slot", 2004, 2, 2, 1, EdgeRule.AnyEdge),
            X(5, Flash, "Flash", 2006, 6, 1, 0, EdgeRule.None),
            X(6, PartKind.WayFinder, "Way finder", 2008, 2, 4, 1, EdgeRule.None, 0.03, share: 0.08),
            X(7, PartKind.FrontCamera, "Front camera", 2010, 10, 4, 1, EdgeRule.TopRow, 0, true, share: 0.08),
            X(8, PartKind.FingerKey, "Finger key", 2013, 11, 5, 1, EdgeRule.AnyEdge),
            X(9, PartKind.TapPay, "Tap to pay", 2014, 12, 2, 1, EdgeRule.None),
            X(10, Seal, "Splash seal", 2016, 10, 3, 0, EdgeRule.None),
            X(11, PartKind.AirCharge, "Air charging", 2017, 10, 4, 2, EdgeRule.None, share: 0.09),
            X(12, PartKind.FaceKey, "Face key", 2019, 6, 6, 1, EdgeRule.TopRow, share: 0.12),
            X(13, PartKind.BigSound, "Big sound", 2021, 10, 3, 1, EdgeRule.AnyEdge, share: 0.07),
            X(14, PartKind.SkyText, "Sky text", 2022, 10, 6, 1, EdgeRule.AnyEdge, share: 0.08),
            X(15, PartKind.MagnetBack, "Magnet back", 2026, 6, 3, 1, EdgeRule.None, share: 0.07),
        };

        /// <summary>Kind of the extras that take no cell and are never placed: fit them with Game.FitExtra.</summary>
        public const PartKind NoPart = (PartKind)(-1);
        private const PartKind Flash = NoPart, Seal = NoPart;

        private static ExtraDef X(int id, PartKind kind, string name, int year, int month, double cost, int cells, EdgeRule edge, double draw = 0, bool touchOnly = false, double share = 0.05)
        {
            return new ExtraDef { Id = id, Kind = kind, Name = name, Picture = "parts/extra_" + ExtraKeys[id - 1], Effect = "Features +" + Math.Round(share * 100) + "%", Year = year, Month = month, Cost = cost, Draw = draw, FeatureShare = share, Cells = cells, Edge = edge, TouchOnly = touchOnly };
        }

        public static LineDef Line(LineId line) { return All[(int)line]; }

        /// <summary>One generation, or null when the line has none of that number (camera 0 too).</summary>
        public static GenDef Gen(LineId line, int gen)
        {
            return gen >= 1 && gen < 16 ? ByGen[(int)line * 16 + gen] : null;
        }

        private static readonly GenDef[] ByGen = Index();
        private static GenDef[] Index()
        {
            var a = new GenDef[Count * 16];
            foreach (var g in Table) a[(int)g.Line * 16 + g.Gen] = g;
            return a;
        }

        public static ExtraDef Extra(int id) { return id >= 1 && id <= Extras.Length ? Extras[id - 1] : null; }

        /// <summary>The extra that is placed as this part, or null.</summary>
        public static ExtraDef ExtraOf(PartKind kind)
        {
            foreach (var x in Extras) if (x.Kind == kind && x.Cells > 0) return x;
            return null;
        }

        public const int FlashId = 5, SealId = 10;

        /// <summary>The newest generation the calendar allows in a week. Before 2000 only the first; camera 0 until its first.</summary>
        public static int Frontier(LineId line, int week)
        {
            int best = line == LineId.Camera ? 0 : 1;
            for (int g = best + 1; week >= 0 && Gen(line, g) != null && Gen(line, g).Week <= week; g++) best = g;
            return best;
        }

        private static double BasePoints(int year) { double t = year - Defs.StartYear; return 40 + 18 * t + 1.6 * t * t; }

        /// <summary>From one year after its date 15% less for each full year, down to 40%.</summary>
        private static double CatchUp(GenDef g, int week) { return 1 - 0.15 * Math.Max(0, Math.Min(4, (week - g.Week) / 52)); }

        /// <summary>
        /// Money for old news falls faster, 40% a full year down to a twentieth: a small company that fell behind has points to spare
        /// and no cash, and must be able to come back (tuned by the bots).
        /// </summary>
        private static double CatchUpCash(GenDef g, int week) { return Math.Max(0.05, Math.Pow(0.6, Math.Max(0, (week - g.Week) / 52))); }

        /// <summary>From 2015 a breakthrough costs this much more money for each year, so that a rich company still has to choose (tuned by the bots).</summary>
        private const double LateCash = 0.06;

        /// <summary>First price in points, before the catch-up discount; 0 for what the company starts with.</summary>
        private static double FullRp(LineId line, int gen)
        {
            var g = Gen(line, gen);
            return g == null || gen <= 1 && line != LineId.Camera ? 0 : Math.Round(BasePoints(g.Year) * Line(line).Weight);
        }

        public static double BigRp(LineId line, int gen, int week)
        {
            var g = Gen(line, gen);
            return g == null ? 0 : Math.Round(FullRp(line, gen) * CatchUp(g, week));
        }

        public static double BigCash(LineId line, int gen, int week)
        {
            var g = Gen(line, gen);
            if (g == null) return 0;
            double full = Line(line).CashK * Math.Pow(FullRp(line, gen), 1.5) * Math.Pow(1.02, g.Year - Defs.StartYear) * (1 + LateCash * Math.Max(0, g.Year - 2014));
            return Math.Round(full * CatchUpCash(g, week) / 1000) * 1000;
        }

        /// <summary>Skill-weeks of work.</summary>
        public static double BigWork(LineId line, int gen)
        {
            var g = Gen(line, gen);
            return g == null ? 0 : 24 + 4 * (g.Year - Defs.StartYear);
        }

        private static readonly double[] SmallShare = { 0.20, 0.25, 0.30, 0.35, 0.30, 0.35, 0.40, 0.45 };

        /// <summary>
        /// Small upgrades cost their plain share of the next breakthrough in 2000 and more of it later: most in the years when a team
        /// grows faster than the list of things to buy, less when the breakthroughs themselves are dear (tuned by the bots,
        /// docs/DEPTH.md 11). Straight lines between the years, by the year of the next breakthrough.
        /// </summary>
        private static readonly double[] GrowthYear = { 2000, 2002, 2005, 2011, 2016, 2021 }, Growth = { 1, 1.5, 2.6, 2.8, 2.3, 1.8 };

        private static double SmallGrowth(int year)
        {
            for (int i = 1; i < Growth.Length; i++)
                if (year <= GrowthYear[i]) return Growth[i - 1] + (Growth[i] - Growth[i - 1]) * Math.Max(0, year - GrowthYear[i - 1]) / (GrowthYear[i] - GrowthYear[i - 1]);
            return Growth[Growth.Length - 1];
        }

        /// <summary>
        /// Price of the next small upgrade of a generation. bought counts all owned in it: 0 to 3 are Stronger and Leaner,
        /// 4 to 7 Refine. 0 when there is nothing left to buy.
        /// </summary>
        public static double SmallRp(LineId line, int gen, int bought, int week)
        {
            if (Gen(line, gen) == null || bought < 0 || bought >= SmallShare.Length) return 0;
            bool last = gen >= Line(line).Gens;
            double next = last ? Math.Round(BasePoints(AfterLastYear) * Line(line).Weight) : BigRp(line, gen + 1, week);
            return Math.Max(1, Math.Round(next * SmallShare[bought] * SmallGrowth(last ? AfterLastYear : Gen(line, gen + 1).Year)));
        }

        public static double ExtraRp(int id)
        {
            var x = Extra(id);
            return x == null ? 0 : Math.Round(0.35 * BasePoints(x.Year));
        }

        public static Skill SkillOf(LineId line) { return Line(line).Skill; }

        /// <summary>The line's own number with 0 to 2 Stronger, as the player reads it: "57.2 MHz". "" for no camera.</summary>
        public static string Number(LineId line, int gen, int strong)
        {
            var g = Gen(line, gen);
            if (g == null) return "";
            if (strong <= 0) return g.Number;
            double v = g.Value;
            switch (line)
            {
                case LineId.Memory: case LineId.Storage: v *= 1 + 0.25 * strong; break;
                case LineId.Battery: v *= Math.Pow(1.05, strong); break;
                case LineId.Body: v -= 0.3 * strong; break;
                case LineId.Software:
                    v *= Math.Pow(1.1, strong);
                    if (g.Value < 1000) v = Math.Max(Math.Round(v), g.Value + strong);   // a whole thing more each time
                    break;
                default: v *= Math.Pow(1.1, strong); break;
            }
            return Text(line, v);
        }

        private static string F(double v, string format) { return v.ToString(format, CultureInfo.InvariantCulture); }

        /// <summary>Three figures: 31.5, 126, 1.45. Rounded half up.</summary>
        private static string Three(double v) { return F(Math.Round(v + 1e-9, v < 10 ? 2 : v < 100 ? 1 : 0, MidpointRounding.AwayFromZero), "0.##"); }

        private static string Text(LineId line, double v)
        {
            switch (line)
            {
                case LineId.Chip: return v < 1000 ? Three(v) + " MHz" : Three(v / 1000) + " GHz";
                case LineId.Memory:
                case LineId.Storage: return v < 1024 ? Three(v) + " MB" : v < 1024 * 1024 ? Three(v / 1024) + " GB" : Three(v / 1024 / 1024) + " TB";
                case LineId.Screen: return v < 1000 ? Three(v) + " nits" : F(Math.Round(v + 1e-9, MidpointRounding.AwayFromZero), "#,0") + " nits";
                case LineId.Camera: return F(Math.Round(v + 1e-9, v < 1 ? 2 : v < 10 ? 1 : 0, MidpointRounding.AwayFromZero), "0.##") + " MP";
                case LineId.Battery: return F(Math.Round(v + 1e-9, 2, MidpointRounding.AwayFromZero), "0.00") + " Wh/cm3";
                case LineId.Network: return v < 1000 ? Three(v) + " kb/s" : v < 1e6 ? Three(v / 1000) + " Mb/s" : Three(v / 1e6) + " Gb/s";
                case LineId.Software: return v < 1000 ? F(v, "0") + " things to do" : v < 1e6 ? F(v < 10000 ? Math.Floor(v / 100) * 100 : Math.Round(v / 100) * 100, "#,0") + " apps" : Three(v / 1e6) + " million apps";
                default: return F(v, "0.0") + " mm";
            }
        }
    }
}
