using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>What the shops' usual phone of a band looks like now (docs/DEPTH.md 6). STUB: the first phone at the band's price.</summary>
        public Design TypicalPhone(Band b)
        {
            var d = Bench.Pip1();
            d.PlannedPrice = Math.Round(Market.Ref(b, Year));
            return d;
        }

        /// <summary>A new unlocked design with the product's board and older generations. STUB: null.</summary>
        public Design CheaperSister(int productId) { return null; }

        /// <summary>The generations that open in a year, in order of date.</summary>
        public static List<GenDef> Dawning(int year)
        {
            var l = new List<GenDef>();
            for (int i = 0; i < Lines.Count; i++)
                for (int g = i == (int)LineId.Camera ? 1 : 2; g <= Lines.All[i].Gens; g++)
                    if (Lines.Gen((LineId)i, g).Year == year) l.Add(Lines.Gen((LineId)i, g));
            l.Sort((a, b) => a.Month != b.Month ? a.Month.CompareTo(b.Month) : a.Line.CompareTo(b.Line));
            return l;
        }
    }
}
