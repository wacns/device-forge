namespace DeviceForge.Core
{
    // Every number the player sees about a line (docs/DEPTH.md 3 and 8.3). Not saved.

    public sealed class SpecRow
    {
        public LineId Line;
        public string Name = "", Picture = "", Icon = "";
        public int Gen, BestGen;                 // in this design, and owned
        public string Before = "", Now = "", Next = "";   // "8.6 h", "14 h", "14.7 h"; "" when there is none
        public int Change;                       // -1 worse, 0 same, +1 better than Before
        public double Cost, Heat, Draw;          // of this line in this design
        public Upgrade Best;                     // the step to suggest, or null
        public bool Expected, Missing;           // a must-have hangs on it
    }

    /// <summary>One thing research points can buy, with its price and its effect on a design.</summary>
    public sealed class Upgrade
    {
        public string Key = "";                  // "step:Battery:0", "big:Battery", "extra:7"
        public LineId Line; public int Extra = -1; public bool Big; public StepKind Kind;
        public string Title = "", Picture = "", Before = "", After = "";
        public double Rp, Cash;
        public bool Owned, CanBuy; public string Why = "";
        public int OpensWeek = -1;               // date gate still ahead
        public double WeeksAway;                 // at today's ideas a week; 0 = now
        public double DCost, DHeat, DHours, DStars;   // on the design passed in
        public double Work; public int Replaces; // big: skill-weeks, and small upgrades it swallows
    }
}
