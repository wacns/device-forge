namespace DeviceForge.Core
{
    // Rules data about people, pay, buildings and chapters (docs/DEPTH.md 1 and 5.3).

    /// <summary>One authored person who can knock at the door. Skills are those of the year they first can.</summary>
    public sealed class CastDef
    {
        public string Name, Face, Line;
        public int Circuit, Craft, Code, FromYear;
        public string Talent;
    }

    /// <summary>One part of the story. Rule is its one lesson, at most 12 words.</summary>
    public sealed class ChapterDef { public string Name, Rule, Picture, Over; public int FirstYear, LastYear; public double NetWorthGoal; }

    public sealed class TalentDef { public string Name, Icon, Effect; }

    public sealed class FacilityDef
    {
        public int Tier;
        public string Name;
        public double Cost;
        public int StaffCap;
        public int Bays;
        public string Unlock;          // shown condition
        public double WeeklyCost;
        // 0.3.0 (docs/DEPTH.md 1.7)
        public int People, Projects, Phones;   // beside the founder; breakthroughs and phones at once
        public int FreeCapacity;       // units a week the contract maker takes without delay
        public double PointsX;         // factor on research points
        public double OpensAt;         // lifetime revenue
    }

    public static partial class Defs
    {
        public const double FounderSkill = 4;
        public const double EngineerSalary = 900, FounderSalary = 600;

        // Facilities (§11.2).
        public static readonly FacilityDef[] Facilities =
        {
            new FacilityDef { Tier = 1, Name = "Garage", Cost = 0, StaffCap = 4, Bays = 1, Unlock = "Start", WeeklyCost = 300,
                People = 4, Projects = 1, Phones = 1, FreeCapacity = 15_000, PointsX = 1, OpensAt = 0 },
            new FacilityDef { Tier = 2, Name = "Workshop", Cost = 250_000, StaffCap = 10, Bays = 2, Unlock = "$1M lifetime revenue", WeeklyCost = 500,
                People = 6, Projects = 2, Phones = 2, FreeCapacity = 30_000, PointsX = 1.1, OpensAt = 1_000_000 },
            new FacilityDef { Tier = 3, Name = "Studio", Cost = 2_500_000, StaffCap = 25, Bays = 3, Unlock = "$125M lifetime revenue", WeeklyCost = 5_000,
                People = 8, Projects = 3, Phones = 2, FreeCapacity = 75_000, PointsX = 1.2, OpensAt = 125_000_000 },
            new FacilityDef { Tier = 4, Name = "Tech Building", Cost = 50_000_000, StaffCap = 60, Bays = 4, Unlock = "$650M lifetime revenue", WeeklyCost = 50_000,
                People = 10, Projects = 3, Phones = 3, FreeCapacity = 180_000, PointsX = 1.4, OpensAt = 650_000_000 },
            new FacilityDef { Tier = 5, Name = "Campus", Cost = 550_000_000, StaffCap = 150, Bays = 5, Unlock = "$2B lifetime revenue", WeeklyCost = 500_000,
                People = 12, Projects = 4, Phones = 3, FreeCapacity = 450_000, PointsX = 1.7, OpensAt = 2_000_000_000 },
        };

        // The two seats of 0.2.0, now badges (docs/DEPTH.md 1.8).
        public static readonly string[] LeadSeats = { "Chief Engineer", "Ops Lead" };
        public const double LeadSalaryBase = 1500, LeadSalaryPerSkill = 250;

        /// <summary>The 30 people besides the founder (docs/DEPTH.md 1.9). Saved as indexes: append, never reorder. The first two are there from the start.</summary>
        public static readonly CastDef[] Cast =
        {
            new CastDef { Name = "Nell Baptiste", Face = "people/engineer_1", Circuit = 4, Craft = 2, Code = 1, Talent = "Teacher", FromYear = 2000, Line = "I'll show you how." },
            new CastDef { Name = "Otto Lind", Face = "people/engineer_2", Circuit = 2, Craft = 4, Code = 1, Talent = "Long Breath", FromYear = 2000, Line = "Slow is smooth." },
            new CastDef { Name = "Ines Okoro", Face = "people/lead_01", Circuit = 5, Craft = 2, Code = 2, Talent = "Steady Hands", FromYear = 2000, Line = "Measure it twice." },
            new CastDef { Name = "Karim Vale", Face = "people/lead_02", Circuit = 2, Craft = 5, Code = 2, Talent = "Packer", FromYear = 2000, Line = "There is always room." },
            new CastDef { Name = "Suki Marsh", Face = "people/lead_03", Circuit = 1, Craft = 3, Code = 4, Talent = "Spark", FromYear = 2000, Line = "What if it sang?" },
            new CastDef { Name = "Bertil Frost", Face = "people/lead_04", Circuit = 5, Craft = 1, Code = 2, Talent = "Battery Heart", FromYear = 2000, Line = "Batteries have moods." },
            new CastDef { Name = "Klara Vinter", Face = "people/lead_05", Circuit = 2, Craft = 4, Code = 3, Talent = "Showman", FromYear = 2000, Line = "Let them see it!" },
            new CastDef { Name = "Jude Mensah", Face = "people/lead_06", Circuit = 3, Craft = 2, Code = 4, Talent = "Tidy Coder", FromYear = 2000, Line = "Fewer lines, please." },
            new CastDef { Name = "Rosa Ferrani", Face = "people/lead_07", Circuit = 4, Craft = 3, Code = 2, Talent = "Frugal", FromYear = 2000, Line = "What does it cost?" },
            new CastDef { Name = "Leila Noor", Face = "people/lead_08", Circuit = 2, Craft = 3, Code = 5, Talent = "Finisher", FromYear = 2001, Line = "Nearly done is not done." },
            new CastDef { Name = "Teo Castell", Face = "people/lead_09", Circuit = 3, Craft = 1, Code = 5, Talent = "Night Owl", FromYear = 2001, Line = "Morning already?" },
            new CastDef { Name = "Asha Pillai", Face = "people/lead_10", Circuit = 5, Craft = 3, Code = 1, Talent = "Thermal Whisperer", FromYear = 2001, Line = "Listen, it is too warm." },
            new CastDef { Name = "Victor Salas", Face = "people/lead_11", Circuit = 3, Craft = 4, Code = 2, Talent = "Ex-Kobbel", FromYear = 2002, Line = "I know how he thinks." },
            new CastDef { Name = "Dot Penhale", Face = "people/lead_12", Circuit = 2, Craft = 5, Code = 1, Talent = "Perfectionist", FromYear = 2002, Line = "Once more, from the top." },
            new CastDef { Name = "Ama Darko", Face = "people/dev_01", Circuit = 2, Craft = 3, Code = 5, Talent = "Tidy Coder", FromYear = 2002, Line = "Names matter." },
            new CastDef { Name = "Finn Hollis", Face = "people/dev_02", Circuit = 5, Craft = 2, Code = 3, Talent = "Spark", FromYear = 2003, Line = "I dreamed a circuit." },
            new CastDef { Name = "Mirela Danu", Face = "people/dev_03", Circuit = 2, Craft = 5, Code = 3, Talent = "Pixel Eye", FromYear = 2003, Line = "One dot is wrong." },
            new CastDef { Name = "Hassan Tariq", Face = "people/dev_04", Circuit = 5, Craft = 3, Code = 2, Talent = "Battery Heart", FromYear = 2004, Line = "Give it an hour more." },
            new CastDef { Name = "Yun Seo", Face = "people/dev_05", Circuit = 1, Craft = 4, Code = 5, Talent = "Finisher", FromYear = 2005, Line = "Friday. I promise." },
            new CastDef { Name = "Pablo Reyes", Face = "people/dev_06", Circuit = 4, Craft = 4, Code = 2, Talent = "Steady Hands", FromYear = 2005, Line = "Hold this. Gently." },
            new CastDef { Name = "Greta Holm", Face = "people/dev_07", Circuit = 3, Craft = 6, Code = 1, Talent = "Perfectionist", FromYear = 2006, Line = "The edge is too sharp." },
            new CastDef { Name = "Malik Joseph", Face = "people/dev_08", Circuit = 3, Craft = 2, Code = 6, Talent = "Long Breath", FromYear = 2007, Line = "Coffee, then code." },
            new CastDef { Name = "Noor Aziz", Face = "people/dev_09", Circuit = 2, Craft = 6, Code = 3, Talent = "Pixel Eye", FromYear = 2007, Line = "Light first." },
            new CastDef { Name = "Ewan Pike", Face = "people/dev_10", Circuit = 6, Craft = 2, Code = 3, Talent = "Thermal Whisperer", FromYear = 2008, Line = "Cool heads, cool chips." },
            new CastDef { Name = "Tala Whitewater", Face = "people/dev_11", Circuit = 4, Craft = 2, Code = 6, Talent = "Teacher", FromYear = 2009, Line = "Ask me anything." },
            new CastDef { Name = "Ravi Menon", Face = "people/dev_12", Circuit = 6, Craft = 3, Code = 3, Talent = "Frugal", FromYear = 2010, Line = "Same thing, half the parts." },
            new CastDef { Name = "Celeste Morin", Face = "people/dev_13", Circuit = 2, Craft = 6, Code = 4, Talent = "Showman", FromYear = 2011, Line = "Curtain up!" },
            new CastDef { Name = "Dao Linh", Face = "people/dev_14", Circuit = 6, Craft = 2, Code = 4, Talent = "Finisher", FromYear = 2012, Line = "I like the last mile." },
            new CastDef { Name = "Bruno Achterberg", Face = "people/dev_15", Circuit = 3, Craft = 6, Code = 3, Talent = "Packer", FromYear = 2013, Line = "Turn it. It fits." },
            new CastDef { Name = "Zuri Kamau", Face = "people/dev_16", Circuit = 4, Craft = 3, Code = 7, Talent = "Spark", FromYear = 2014, Line = "It could learn that." },
        };

        /// <summary>Saved as indexes: append, never reorder.</summary>
        public static readonly TalentDef[] Talents =
        {
            new TalentDef { Name = "Night Owl", Icon = "icons/tal_owl", Effect = "A phone they build is ready 1 week sooner. Crunch hurts half as much" },
            new TalentDef { Name = "Thermal Whisperer", Icon = "icons/tal_cool", Effect = "Cooling +8%" },
            new TalentDef { Name = "Packer", Icon = "icons/tal_packer", Effect = "Auto-arrange finds 1-2 more cells" },
            new TalentDef { Name = "Frugal", Icon = "icons/tal_frugal", Effect = "One part family 4% cheaper" },
            new TalentDef { Name = "Perfectionist", Icon = "icons/tal_perfect", Effect = "Defects -20%" },
            new TalentDef { Name = "Showman", Icon = "icons/tal_show", Effect = "Launch reach +2 points" },
            new TalentDef { Name = "Steady Hands", Icon = "icons/tal_steady", Effect = "New parts add half the defects" },
            new TalentDef { Name = "Ex-Kobbel", Icon = "icons/tal_kobbel", Effect = "Kobbel's launches known 4 weeks early" },
            new TalentDef { Name = "Battery Heart", Icon = "icons/tal_battery", Effect = "Battery research -15% points" },
            new TalentDef { Name = "Pixel Eye", Icon = "icons/tal_pixel", Effect = "Screen and Camera research -15% points" },
            new TalentDef { Name = "Tidy Coder", Icon = "icons/tal_code", Effect = "Software research -15% points" },
            new TalentDef { Name = "Long Breath", Icon = "icons/tal_breath", Effect = "This person never has to rest" },
            new TalentDef { Name = "Spark", Icon = "icons/tal_spark", Effect = "Every sixth week on Ideas counts double" },
            new TalentDef { Name = "Teacher", Icon = "icons/tal_teacher", Effect = "Others on the same job practise 25% faster" },
            new TalentDef { Name = "Finisher", Icon = "icons/tal_finish", Effect = "A breakthrough they work on needs 20% less work" },
        };

        public static int TalentIndex(string name)
        {
            for (int i = 0; i < Talents.Length; i++) if (Talents[i].Name == name) return i;
            return -1;
        }

        public const double StartRp = 40;

        // People (docs/DEPTH.md 1).
        public const int SkillMax = 10, TalentSkill = 5, SecondTalentSkill = 8;
        public const double IdeasPerSkill = 0.55;          // points a week, for each point of the best skill
        public const double PracticeWeeks = 20;            // x the value: weeks to the next point
        public const double TiredAt = 30, PushOnTo = 10, FullAbove = 40;   // energy: rest, rest when asked to push on, full output
        public const double RestPerWeek = 25;
        public const double PayPerSkill = 1.2, PayInflation = 1.03, BadgePay = 1.5, MatchedPay = 1.2;
        public const int FeeWeeks = 4, DoorWeeks = 13, CourseWeeks = 4;
        public const double CourseBase = 8000, CourseInflation = 1.08;
        public const int WaitWeeksPerSkill = 4 * WeeksPerYear, WaitSkillMax = 8;   // people outside learn too
        public const int AwayWeeks = WeeksPerYear;         // somebody who left does not knock sooner
        public static readonly string[] SkillNames = { "Circuit", "Craft", "Code" };
        public static readonly string[] BadgeNames = { "Chief", "Supply" };

        /// <summary>The five parts of the story (docs/DEPTH.md 5.3).</summary>
        public static readonly ChapterDef[] Chapters =
        {
            new ChapterDef { Name = "Garage", FirstYear = 2000, LastYear = 2002, NetWorthGoal = 35_000_000, Picture = "scenes/room_garage",
                Rule = "Fit the parts. Keep it cool. Leave room for the battery.", Over = "The garage years are over" },
            new ChapterDef { Name = "Colour", FirstYear = 2003, LastYear = 2006, NetWorthGoal = 120_000_000, Picture = "scenes/chapter_colour",
                Rule = "Cameras are coming. They want the battery's best place.", Over = "The colour years are over" },
            new ChapterDef { Name = "Touch", FirstYear = 2007, LastYear = 2012, NetWorthGoal = 500_000_000, Picture = "scenes/chapter_touch",
                Rule = "The keys go. The whole board is yours.", Over = "The touch years are over" },
            new ChapterDef { Name = "Pocket cameras", FirstYear = 2013, LastYear = 2018, NetWorthGoal = 750_000_000, Picture = "scenes/chapter_camera",
                Rule = "More lenses, more heat. Seal it and it gets warmer.", Over = "The camera years are over" },
            new ChapterDef { Name = "Today", FirstYear = 2019, LastYear = 2026, NetWorthGoal = 1_300_000_000, Picture = "scenes/chapter_today",
                Rule = "Every phone is good now. Give yours a character.", Over = "The whole story is told" },
        };
    }
}
