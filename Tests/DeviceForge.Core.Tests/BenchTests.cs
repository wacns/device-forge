using System;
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

        [Fact]
        public void TiersAreGenerated()
        {
            var t = Defs.Tier(TrackId.Silicon, 2);
            Assert.Equal(40, t.Rp);
            Assert.InRange(t.Cash, 370_000, 390_000);
            Assert.Equal(2002, Defs.Tier(TrackId.Silicon, 4).Year);
            Assert.Equal(20000, Defs.Tier(TrackId.Silicon, 4).MasteryUnits);
            Assert.Equal(12, Defs.TiersOf(TrackId.Silicon).Length);
        }
    }
}
