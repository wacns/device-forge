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
            new FacilityDef { Tier = 3, Name = "Studio Lab", Cost = 2_500_000, StaffCap = 25, Bays = 3, Unlock = "3 devices rated 7 or more", WeeklyCost = 5_000,
                People = 8, Projects = 3, Phones = 2, FreeCapacity = 75_000, PointsX = 1.25, OpensAt = 60_000_000 },
            new FacilityDef { Tier = 4, Name = "Tech Building", Cost = 25_000_000, StaffCap = 60, Bays = 4, Unlock = "$40M revenue a year", WeeklyCost = 50_000,
                People = 10, Projects = 3, Phones = 3, FreeCapacity = 180_000, PointsX = 1.5, OpensAt = 300_000_000 },
            new FacilityDef { Tier = 5, Name = "Campus", Cost = 250_000_000, StaffCap = 150, Bays = 5, Unlock = "$400M revenue a year", WeeklyCost = 500_000,
                People = 12, Projects = 4, Phones = 3, FreeCapacity = 450_000, PointsX = 1.75, OpensAt = 1_500_000_000 },
        };

        // Leads (§11.1).
        public static readonly string[] LeadSeats = { "Chief Engineer", "Ops Lead" };
        public const double LeadSalaryBase = 1500, LeadSalaryPerSkill = 250;

        // STUB: the two who are there from the start. The other 28 and the talents' icons come with the people work.
        public static readonly CastDef[] Cast =
        {
            new CastDef { Name = "Nell Baptiste", Face = "people/engineer_1", Circuit = 4, Craft = 2, Code = 1, Talent = "Teacher", FromYear = 2000, Line = "I'll show you how." },
            new CastDef { Name = "Otto Lind", Face = "people/engineer_2", Circuit = 2, Craft = 4, Code = 1, Talent = "Long Breath", FromYear = 2000, Line = "Slow is smooth." },
        };

        /// <summary>Saved as indexes: append, never reorder.</summary>
        public static readonly TalentDef[] Talents =
        {
            new TalentDef { Name = "Night Owl", Effect = "Crunch hurts half as much" },
            new TalentDef { Name = "Thermal Whisperer", Effect = "Cooling +8%" },
            new TalentDef { Name = "Packer", Effect = "Auto-arrange finds 1-2 more cells" },
            new TalentDef { Name = "Frugal", Effect = "One part family 4% cheaper" },
            new TalentDef { Name = "Perfectionist", Effect = "Defects -20%" },
            new TalentDef { Name = "Showman", Effect = "Launch reach +2 points" },
            new TalentDef { Name = "Steady Hands", Effect = "New parts add half the defects" },
            new TalentDef { Name = "Ex-Kobbel", Effect = "Kobbel's launches known 4 weeks early" },
            new TalentDef { Name = "Battery Heart", Effect = "Battery research -15% points" },
            new TalentDef { Name = "Pixel Eye", Effect = "Screen and Camera research -15% points" },
            new TalentDef { Name = "Tidy Coder", Effect = "Software research -15% points" },
            new TalentDef { Name = "Long Breath", Effect = "This person tires 30% slower" },
            new TalentDef { Name = "Spark", Effect = "Every sixth week on Ideas counts double" },
            new TalentDef { Name = "Teacher", Effect = "Others on the same job practise 25% faster" },
            new TalentDef { Name = "Finisher", Effect = "A breakthrough they work on needs 10% less work" },
        };

        public static int TalentIndex(string name)
        {
            for (int i = 0; i < Talents.Length; i++) if (Talents[i].Name == name) return i;
            return -1;
        }

        public const double StartRp = 40;
    }
}
