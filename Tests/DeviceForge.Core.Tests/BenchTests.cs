using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    public class BenchTests
    {
        private readonly ITestOutputHelper _out;
        public BenchTests(ITestOutputHelper o) { _out = o; }

        private static Review RatePip1(double price, out BenchResult b)
        {
            var d = Bench.Pip1();
            d.PlannedPrice = price;
            b = Bench.Evaluate(d, TechContext.Basic(2000));
            var band = Market.BandOf(price, 2000);
            var inp = new RatingInput { Price = price, Band = band, FracYear = 2000, CompanyLaunchIndex = 1 };
            Array.Copy(b.Axis, inp.Axis, 5);
            for (int k = 0; k < 5; k++) inp.Medians[k] = Market.FallbackMedian(band, k, 2000);
            inp.ValueMedian = 1.0 / Market.Ref(band, 2000);
            return Rating.Compute(inp);
        }

        [Fact]
        public void Pip1MatchesTheDesign()
        {
            BenchResult b;
            var rv = RatePip1(149, out b);
            _out.WriteLine($"cells {b.Cols}x{b.Rows} bat {b.BatteryCells} dead {b.DeadCells} Wh {b.Wh:0.00} draw {b.Draw:0.000} h {b.Hours:0.00} heat {b.Heat:0.000} cool {b.Cooling:0.000} mass {b.Mass:0.0} cost {b.UnitCost:0.00}");
            _out.WriteLine($"axes {string.Join(" / ", Array.ConvertAll(b.Axis, a => a.ToString("0.0")))} qx {rv.Qx:0.000} R {rv.R:0.00} Q {rv.Q:0.00} V {rv.V:0.00} F {rv.F:0.00} I {rv.I:0.00}");
            foreach (var i in b.Issues) _out.WriteLine(i.Severity + ": " + i.Text);
            Assert.True(b.Legal);
            Assert.Equal(5, b.Cols); Assert.Equal(8, b.Rows);
            Assert.Equal(25, b.BatteryCells);
            Assert.Equal(3, b.DeadCells);
            Assert.InRange(b.Wh, 3.05, 3.15);
            Assert.InRange(b.Draw, 0.355, 0.365);
            Assert.InRange(b.Heat, 0.83, 0.85);
            Assert.InRange(b.Cooling, 1.39, 1.41);
            Assert.True(b.CoolQuiet);
            Assert.InRange(b.Mass, 111, 114);
            Assert.InRange(b.UnitCost, 65.0, 65.6);          // design: $65.3 (T4 band $60-70)
            Assert.InRange(b.Axis[0], 24.9, 25.5);           // PERF 25.2
            Assert.InRange(b.Axis[1], 20.9, 21.5);           // SCREEN 21.2
            Assert.InRange(b.Axis[2], 35.8, 36.4);           // STAMINA 36.1
            Assert.InRange(b.Axis[3], 13.6, 14.0);           // BUILD 13.8
            Assert.InRange(b.Axis[4], 37.9, 38.5);           // FEAT 38.2
            Assert.InRange(rv.Qx, 0.94, 0.95);               // Score index 94
            Assert.InRange(rv.R, 5.8, 6.0);                  // 5.9
        }

        [Theory]
        [InlineData(139, 6.0, 6.2)]
        [InlineData(179, 5.3, 5.5)]
        public void Pip1PriceSensitivity(double price, double lo, double hi)
        {
            BenchResult b;
            var rv = RatePip1(price, out b);
            Assert.InRange(rv.R, lo, hi);
        }

        [Fact]
        public void AutoArrangeMakesALegalBoard()
        {
            var d = Bench.Pip1();
            var tc = TechContext.Basic(2000);
            Assert.True(Bench.AutoArrange(d, tc));
            var b = Bench.Evaluate(d, tc);
            foreach (var i in b.Issues) _out.WriteLine(i.Severity + ": " + i.Text);
            Assert.True(b.Legal);
            Assert.True(b.BatteryCells >= 22);
        }

        [Fact]
        public void RadioOffTheEdgeIsIllegal()
        {
            var d = Bench.Pip1();
            d.Parts[0].Y = 2; d.Parts[0].X = 2;   // middle of the board
            d.Parts[3].X = 3; d.Parts[3].Y = 6;
            var b = Bench.Evaluate(d, TechContext.Basic(2000));
            Assert.False(b.Legal);
        }

        /// <summary>A file of Data/, wherever the tests run.</summary>
        internal static string DataFile(string name, [CallerFilePath] string here = "") { return Path.Combine(Path.GetDirectoryName(here), "Data", name); }

        /// <summary>
        /// 240 phones with first-generation parts, as the bench of v0.2.0 worked them out (Data/bench_020.txt). The first year
        /// of the game stands on these numbers, so the nine lines must not move one of them.
        /// </summary>
        [Fact]
        public void TheFirstGenerationIsExactlyWhatItWas()
        {
            var c = CultureInfo.InvariantCulture;
            int n = 0;
            foreach (var row in File.ReadAllLines(DataFile("bench_020.txt")))
            {
                var f = row.Split('|');
                var tc = TechContext.Basic(int.Parse(f[0]));
                if (f[1].Length > 0) tc.MiniPicks.AddRange(f[1].Split(',').Select(int.Parse));
                var v = f[2].Split(' ').Select(x => double.Parse(x, c)).ToArray();
                var d = new Design { W = v[0], H = v[1], T = v[2], Clock = v[3], PlannedPrice = v[4], Diagonal = v[5], BatteryX = (int)v[6], BatteryY = (int)v[7] };
                foreach (var part in f[3].Split(';')) { var q = part.Split(' ').Select(int.Parse).ToArray(); d.Parts.Add(new Placement { Kind = q[0], X = q[1], Y = q[2], W = q[3], H = q[4] }); }
                var want = f[4].Split(' ').Select(x => double.Parse(x, c)).ToArray();
                var r = Bench.Evaluate(d, tc);
                var got = new double[] { r.Legal ? 1 : 0, r.BatteryCells, r.DeadCells, r.HotSpots, r.PartCount, r.Wh, r.Draw, r.Hours, r.Heat, r.Cooling, r.Mass, r.UnitCost, r.Axis[0], r.Axis[1], r.Axis[2], r.Axis[3], r.Axis[4] };
                for (int i = 0; i < want.Length; i++) Assert.True(Math.Abs(want[i] - got[i]) < 1e-9 * Math.Max(1, Math.Abs(want[i])), "phone " + n + ", value " + i + ": was " + want[i] + ", is " + got[i]);
                var again = d.Clone();
                Bench.AutoArrange(again, tc);
                if (n > 0) Assert.Equal(d.Parts.Select(x => x.Kind * 10000 + x.X * 1000 + x.Y * 10 + x.W).OrderBy(x => x), again.Parts.Select(x => x.Kind * 10000 + x.X * 1000 + x.Y * 10 + x.W).OrderBy(x => x));
                n++;
            }
            Assert.Equal(240, n);
        }

        [Fact]
        public void TheOldTrackNamesShowTheNewLines()
        {
            var t = Defs.Tier(TrackId.Silicon, 2);
            Assert.Equal(40, t.Rp);
            Assert.InRange(t.Cash, 370_000, 390_000);
            Assert.Equal(2002, Defs.Tier(TrackId.Silicon, 4).Year);
            Assert.Equal(12, Defs.TiersOf(TrackId.Silicon).Length);
            Assert.Single(Defs.TiersOf(TrackId.Process));
        }
    }
}
