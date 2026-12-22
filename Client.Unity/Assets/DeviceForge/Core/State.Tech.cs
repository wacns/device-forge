using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // What the company can build (docs/DEPTH.md 3 and 4). Saved with the game: public fields and lists only.

    /// <summary>The nine lines of the spec sheet. Saved: append, never renumber.</summary>
    public enum LineId { Chip = 0, Memory = 1, Storage = 2, Screen = 3, Camera = 4, Battery = 5, Network = 6, Software = 7, Body = 8 }

    public enum StepKind { Stronger = 0, Leaner = 1, Refine = 2 }

    /// <summary>A breakthrough people are working on.</summary>
    [Serializable]
    public sealed class Project
    {
        public int Id, Line, Gen, StartWeek;
        public double Work, Done, RpPaid, CashPaid;     // Work and Done in skill-weeks
        public List<int> People = new List<int>();
    }

    /// <summary>A phone the shops are about to drop (docs/DEPTH.md 6).</summary>
    [Serializable]
    public sealed class ShopNotice
    {
        public int ProductId;
        public int DropWeek;       // sell-off starts in this week unless its appeal recovers
    }

    [Serializable]
    public sealed class TechState
    {
        public int[] Gen = { 1, 1, 1, 1, 0, 1, 1, 1, 1 };       // best generation owned, by LineId; camera 0 = none
        public int[] Strong = new int[9 * 16], Lean = new int[9 * 16], Refine = new int[9 * 16];   // [line * 16 + gen]
        public List<int> Extras = new List<int>();               // ExtraDef ids owned
        public List<Project> Projects = new List<Project>();
        public long[] Units = new long[9 * 16];                  // phones shipped, [line * 16 + gen]
        public List<int> Shipped = new List<int>();              // line * 16 + gen that anybody has sold
        public List<ShopNotice> Notices = new List<ShopNotice>();
    }
}
