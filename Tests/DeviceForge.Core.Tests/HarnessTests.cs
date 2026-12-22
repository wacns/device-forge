using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using DeviceForge.Core.Tests.Harness;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>
    /// The balance harness (§16). <see cref="BalanceReport"/> prints every gate target; set
    /// HARNESS_SEEDS (default 200) for more seeds per bot and HARNESS_OUT to also write the report to a file.
    /// Run it alone with: dotnet test Tests/DeviceForge.Core.Tests --filter BalanceReport --logger "console;verbosity=detailed"
    /// </summary>
    public class HarnessTests
    {
        private readonly ITestOutputHelper _out;
        public HarnessTests(ITestOutputHelper o) { _out = o; }

        private static int Seeds()
        {
            int n;
            return int.TryParse(Environment.GetEnvironmentVariable("HARNESS_SEEDS"), out n) && n > 0 ? n : 200;
        }

        [Fact]
        public void BalanceReport()
        {
            var sw = Stopwatch.StartNew();
            var rep = Report.Build(Seeds());
            rep.Text.AppendLine();
            rep.Text.AppendLine("total " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
            _out.WriteLine(rep.Text.ToString());
            var path = Environment.GetEnvironmentVariable("HARNESS_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, rep.Text.ToString());
            // the report itself never fails: targets are tuning goals. The hard gates have their own tests below.
            Assert.NotEmpty(rep.Lines);
        }

        /// <summary>
        /// The whole story, 2000 to 2026 (docs/DEPTH.md 11). LONG_SEEDS sets the seeds a bot (default 2, a smoke test; 200 to
        /// tune, 1,000 to pass), LONG_BOTS picks bots by name, LONG_OUT also writes the report to a file.
        /// </summary>
        [Fact]
        public void LongGames()
        {
            int n;
            if (!int.TryParse(Environment.GetEnvironmentVariable("LONG_SEEDS"), out n) || n <= 0) n = 2;
            var names = Environment.GetEnvironmentVariable("LONG_BOTS");
            var bots = string.IsNullOrEmpty(names) ? null : names.Split(',').Select(x => (BotKind)Enum.Parse(typeof(BotKind), x)).ToArray();
            var sw = Stopwatch.StartNew();
            var rep = LongReport.Build(n, bots);
            rep.Text.AppendLine("total " + sw.Elapsed.TotalSeconds.ToString("0.0") + " s");
            _out.WriteLine(rep.Text.ToString());
            var path = Environment.GetEnvironmentVariable("LONG_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, rep.Text.ToString());
            Assert.NotEmpty(rep.Lines);
        }

        [Fact]
        public void EveryBotPlaysTheSlice()
        {
            foreach (BotKind k in Enum.GetValues(typeof(BotKind)))
            {
                var rs = Runner.PlayMany(k, 4, 77);
                Assert.All(rs, r => Assert.True(r.Launches >= 1 || r.Bankrupt, k + " never launched"));
            }
        }

        [Fact]
        public void JunkRatesBelowThree()   // T2
        {
            for (int y = 2000; y <= 2002; y++)
                for (int b = 0; b < 3; b++)
                    Assert.True(Calibration.Junk((DeviceForge.Core.Band)b, y).R < 3.0);
        }

        [Fact]
        public void Pip1InsideTheT4Band()   // T4
        {
            var p = Calibration.Pip1(149);
            Assert.InRange(p.R, 5.5, 6.5);
            Assert.InRange(p.Cost, 60, 70);
        }

        [Fact]
        public void RatingAndCostAreMonotonic()   // T9
        {
            var m = Calibration.Monotonicity(10000, 7);
            _out.WriteLine(m.Checked + " checks; " + m.FirstFailure);
            Assert.True(m.Points == 0 && m.Price == 0 && m.Parts == 0, m.FirstFailure);
        }

        [Fact]
        public void SimulationIsDeterministic()
        {
            var a = Runner.Play(BotKind.Greedy, 5);
            var b = Runner.Play(BotKind.Greedy, 5);
            Assert.Equal(a.NetWorth, b.NetWorth);
            Assert.Equal(a.Launch.Count, b.Launch.Count);
        }
    }
}
