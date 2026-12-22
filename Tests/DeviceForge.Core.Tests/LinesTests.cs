using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Core;
using Xunit;

namespace DeviceForge.Core.Tests
{
    /// <summary>The nine lines match the tables of docs/DEPTH.md 4.3, and the save 5 fields hold.</summary>
    public class LinesTests
    {
        // line | generation | points | cash | number shown | with 2 Stronger (-1: owned from the start)
        private const string Table = @"
Chip|1|-1|-1|26 MHz|31.5 MHz
Chip|2|40|379000|52 MHz|62.9 MHz
Chip|3|60|711000|78 MHz|94.4 MHz
Chip|4|82|1200000|104 MHz|126 MHz
Chip|5|138|2600000|160 MHz|194 MHz
Chip|6|206|5000000|260 MHz|315 MHz
Chip|7|332|10800000|600 MHz|726 MHz
Chip|8|486|20400000|1.2 GHz|1.45 GHz
Chip|9|670|37100000|1.6 GHz|1.94 GHz
Chip|10|882|69600000|2.1 GHz|2.54 GHz
Chip|11|1124|121700000|2.7 GHz|3.27 GHz
Chip|12|1394|200900000|3.5 GHz|4.24 GHz
Memory|1|-1|-1|2 MB|3 MB
Memory|2|49|535000|8 MB|12 MB
Memory|3|102|1700000|32 MB|48 MB
Memory|4|147|3100000|128 MB|192 MB
Memory|5|228|6300000|512 MB|768 MB
Memory|6|327|11500000|2 GB|3 GB
Memory|7|529|32300000|6 GB|9 GB
Memory|8|780|79400000|12 GB|18 GB
Storage|1|-1|-1|1 MB|1.5 MB
Storage|2|49|535000|16 MB|24 MB
Storage|3|83|1200000|128 MB|192 MB
Storage|4|123|2300000|1 GB|1.5 GB
Storage|5|228|6300000|8 GB|12 GB
Storage|6|363|13700000|32 GB|48 GB
Storage|7|529|32300000|128 GB|192 GB
Storage|8|726|67100000|512 GB|768 GB
Storage|9|954|127200000|2 TB|3 TB
Screen|1|-1|-1|30 nits|36.3 nits
Screen|2|40|632000|40 nits|48.4 nits
Screen|3|60|1200000|60 nits|72.6 nits
Screen|4|108|3000000|90 nits|109 nits
Screen|5|170|6100000|130 nits|157 nits
Screen|6|244|10900000|200 nits|242 nits
Screen|7|380|22600000|300 nits|363 nits
Screen|8|544|41000000|420 nits|508 nits
Screen|9|738|77100000|600 nits|726 nits
Screen|10|882|116000000|850 nits|1,029 nits
Screen|11|1210|240800000|1300 nits|1,573 nits
Screen|12|1490|391600000|2000 nits|2,420 nits
Camera|1|82|1900000|0.3 MP|0.36 MP
Camera|2|138|4400000|1.3 MP|1.6 MP
Camera|3|206|8300000|3 MP|3.6 MP
Camera|4|332|18100000|5 MP|6.1 MP
Camera|5|432|27900000|8 MP|9.7 MP
Camera|6|544|41000000|12 MP|15 MP
Camera|7|670|61900000|16 MP|19 MP
Camera|8|882|116000000|24 MP|29 MP
Camera|9|1040|169400000|48 MP|58 MP
Camera|10|1300|284600000|100 MP|121 MP
Battery|1|-1|-1|0.15 Wh/cm3|0.17 Wh/cm3
Battery|2|40|304000|0.25 Wh/cm3|0.28 Wh/cm3
Battery|3|82|927000|0.30 Wh/cm3|0.33 Wh/cm3
Battery|4|138|2100000|0.35 Wh/cm3|0.39 Wh/cm3
Battery|5|244|5300000|0.41 Wh/cm3|0.45 Wh/cm3
Battery|6|432|13400000|0.48 Wh/cm3|0.53 Wh/cm3
Battery|7|606|23600000|0.57 Wh/cm3|0.63 Wh/cm3
Battery|8|808|45500000|0.67 Wh/cm3|0.74 Wh/cm3
Battery|9|1040|81300000|0.80 Wh/cm3|0.88 Wh/cm3
Battery|10|1394|160700000|0.94 Wh/cm3|1.04 Wh/cm3
Network|1|-1|-1|10 kb/s|12.1 kb/s
Network|2|40|379000|40 kb/s|48.4 kb/s
Network|3|82|1200000|120 kb/s|145 kb/s
Network|4|138|2600000|400 kb/s|484 kb/s
Network|5|206|5000000|2 Mb/s|2.42 Mb/s
Network|6|432|16700000|20 Mb/s|24.2 Mb/s
Network|7|670|37100000|150 Mb/s|182 Mb/s
Network|8|960|84500000|1 Gb/s|1.21 Gb/s
Network|9|1490|235000000|4 Gb/s|4.84 Gb/s
Software|1|-1|-1|4 things to do|6 things to do
Software|2|60|711000|8 things to do|10 things to do
Software|3|108|1800000|14 things to do|17 things to do
Software|4|170|3700000|22 things to do|27 things to do
Software|5|244|6600000|36 things to do|44 things to do
Software|6|286|8500000|2,000 apps|2,400 apps
Software|7|486|20400000|50,000 apps|60,500 apps
Software|8|738|46200000|400,000 apps|484,000 apps
Software|9|960|84500000|1 million apps|1.21 million apps
Software|10|1394|200900000|2 million apps|2.42 million apps
Body|1|-1|-1|16.0 mm|15.4 mm
Body|2|32|217000|14.5 mm|13.9 mm
Body|3|48|407000|13.0 mm|12.4 mm
Body|4|66|669000|11.5 mm|10.9 mm
Body|5|110|1500000|10.0 mm|9.4 mm
Body|6|196|3800000|9.0 mm|8.4 mm
Body|7|345|9600000|8.2 mm|7.6 mm
Body|8|590|26400000|7.4 mm|6.8 mm
Body|9|899|69600000|6.7 mm|6.1 mm";

        [Fact]
        public void EveryGenerationHasThePriceAndNumbersOfTheDesign()
        {
            var wrong = new List<string>();
            int n = 0;
            foreach (var row in Table.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0))
            {
                var c = row.Split('|');
                var line = (LineId)Enum.Parse(typeof(LineId), c[0]);
                int gen = int.Parse(c[1]);
                var g = Lines.Gen(line, gen);
                n++;
                double rp = Math.Max(0, double.Parse(c[2])), cash = Math.Max(0, double.Parse(c[3]));
                if (Lines.BigRp(line, gen, g.Week) != rp) wrong.Add(row + ": points " + Lines.BigRp(line, gen, g.Week));
                if (Math.Abs(Lines.BigCash(line, gen, g.Week) - cash) > (cash < 1e6 ? 0 : 51_000)) wrong.Add(row + ": cash " + Lines.BigCash(line, gen, g.Week));
                if (g.Number.Replace(",", "") != c[4].Replace(",", "")) wrong.Add(row + ": number " + g.Number);
                if (Lines.Number(line, gen, 2) != c[5]) wrong.Add(row + ": strong " + Lines.Number(line, gen, 2));
            }
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
            Assert.Equal(89, n);
            Assert.Equal(89, Lines.All.Sum(x => x.Gens));
        }

        [Fact]
        public void SmallUpgradesAndExtrasCostWhatTheDesignSays()
        {
            Assert.Equal(new double[] { 8, 10, 12, 14 }, Enumerable.Range(0, 4).Select(i => Lines.SmallRp(LineId.Battery, 1, i, 0)));
            Assert.Equal(new double[] { 21, 29, 38, 48, 72, 100, 133, 191, 212, 258, 283, 336, 393, 424, 556 }, Lines.Extras.Select(x => Lines.ExtraRp(x.Id)));
        }

        [Fact]
        public void AClonedDesignSharesNothingWithTheOriginal()
        {
            var a = Bench.Pip1();
            var b = a.Clone();
            b.Strong[0] = 2; b.Lean[0] = 1; b.Refine[0] = 1; b.Team[0] = 9; b.Signed.Add(1);
            Assert.True(a.Strong[0] == 0 && a.Lean[0] == 0 && a.Refine[0] == 0 && a.Team[0] == 0 && a.Signed.Count == 0);
        }

        [Fact]
        public void AVersion4CompanyKeepsItsTechnologyAndPoints()
        {
            var s = Game.NewGame(3).S;
            s.SaveVersion = 4; s.People = null; s.Tech = null; s.EraResults = null; s.StartYear = 0;
            s.Week = 130; s.RpBank = 12;
            s.Tiers = new[] { 3, 2, 2, 3, 2, 3 };
            s.ShelvedRp.Add(new ShelvedResearch { Track = 0, Tier = 4, Rp = 5 });
            s.TierUnits[(int)TrackId.Cells * 16 + 2] = 700;
            var d = s.Designs[0]; d.SocTier = 3; d.Strong = null; d.Signed = null; d.MemoryTier = 0; d.Input = 1; d.BodyTier = 0;
            var g = Game.FromState(s);
            Assert.Equal(5, g.S.SaveVersion);
            Assert.Equal(new[] { 3, 2, 2, 3, 0, 2, 2, 1, 3 }, g.S.Tech.Gen);
            Assert.Equal(2, g.S.Tech.Strong[(int)LineId.Memory * 16 + 2]);
            Assert.Equal(1, g.S.Tech.Lean[(int)LineId.Chip * 16 + 3]);
            Assert.Equal(700, g.S.Tech.Units[(int)LineId.Battery * 16 + 2]);
            Assert.Equal(12 + 5 + 40, g.Rp, 6);
            Assert.Equal(2, d.MemoryTier); Assert.Equal(3, d.BodyTier); Assert.Equal(2, d.Strong[(int)LineId.Memory]);
            Assert.Equal(2000, g.S.StartYear);
            double rp = g.Rp;
            Assert.Equal(rp, Game.FromState(g.S).Rp);   // once only
        }

        [Fact]
        public void TheContractAnswersWithoutThrowing()
        {
            var g = Game.NewGame(1);
            var d = g.S.Designs[0];
            Assert.Equal(40, g.Rp);
            Assert.Equal(3, g.Team().Count);
            Assert.Equal(9, g.SpecSheet(d, d).Count);
            Assert.Equal(1, g.Chapter);
            Assert.NotNull(g.NextGoal());
            for (int i = 0; i < 9; i++) Assert.NotEmpty(g.Upgrades((LineId)i, d));
            Assert.Equal(15, g.ExtraOffers(d).Count);
            Assert.False(g.SpendRp(41)); Assert.True(g.SpendRp(40)); Assert.Equal(0, g.Rp);
            Assert.Equal(81, Enumerable.Range(2000, 27).Sum(y => Game.Dawning(y).Count));
        }
    }
}
