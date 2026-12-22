using System;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    public class OpeningTests
    {
        private readonly ITestOutputHelper _out;
        public OpeningTests(ITestOutputHelper o) { _out = o; }

        /// <summary>The guided opening of §12.2: Pip 1 at $149, 10k batch, garage demo, $4k a week, Li-ion, restock under 5 weeks of stock.</summary>
        public static Game PlayGuided(ulong seed, int weeks, Action<Game, int> perWeek = null, bool hire = false)
        {
            var g = Game.NewGame(seed);
            string err;
            g.StartResearch(TrackId.Cells, out err);
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Assert.NotNull(p);
            for (int w = 0; w < weeks; w++)
            {
                if (w == 4) Assert.True(g.OrderBatch(p.Id, 10000, false, out err), err);
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted) Assert.True(g.CommitLaunch(p.Id, 149, 1, 4000, out err), err);
                if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 5) g.OrderBatch(p.Id, 10000, false, out err);
                foreach (var o in g.S.Offers.ToList()) if (!o.Accepted) g.AcceptOffer(o.Id);
                foreach (var d in g.S.Dilemmas.ToList()) g.ChooseDilemma(d.Id, 1);
                if (hire && g.TeamSize == 2 && g.AtTheDoor().Count > 0) Assert.True(g.Hire(g.AtTheDoor()[0].Id, out err), err);
                g.Tick();
                perWeek?.Invoke(g, w);
            }
            return g;
        }

        [Fact]
        public void GuidedOpeningCashCurve()
        {
            double low = double.MaxValue; int lowWeek = -1; int backAbove = -1;
            var g = PlayGuided(42, 53, (gg, w) =>
            {
                if (gg.S.Cash < low) { low = gg.S.Cash; lowWeek = w + 1; }
                if (backAbove < 0 && w > 10 && gg.S.Cash > 1_500_000) backAbove = w + 1;
            });
            var pip = g.S.Products.First(p => p.Owner < 0);
            _out.WriteLine($"Pip1 R {pip.Review?.R:0.00} launch wk {pip.LaunchWeek} units {pip.Units} peak {pip.PeakUnits}@{pip.PeakWeek}");
            _out.WriteLine("weekly: " + string.Join(",", pip.Weekly));
            _out.WriteLine($"low {low:0} at week {lowWeek}; back above 1.5M at {backAbove}; week-53 cash {g.S.Cash:0}");
            foreach (var t in g.S.Ticker.Take(60)) _out.WriteLine(Game.DateString(t.Week) + "  " + t.Text);
            foreach (var p in g.S.Products.Where(p => p.Owner >= 0)) _out.WriteLine($"{g.OwnerName(p.Owner)} {p.Name} band {p.Band} ${p.Price:0} R {p.Review.R:0.0} reff {p.Reff:0.0} A {p.A:0.00} units {p.Units}");
        }
    }
}
