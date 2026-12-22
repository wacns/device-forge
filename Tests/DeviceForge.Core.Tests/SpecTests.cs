using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The phone itself: lines, shapes, cameras, extras, builders (docs/DEPTH.md 3 and 5).</summary>
    public class SpecTests
    {
        private readonly ITestOutputHelper _out;
        public SpecTests(ITestOutputHelper o) { _out = o; }

        /// <summary>A company that owns everything of a year, small upgrades included.</summary>
        internal static Game Modern(int year, ulong seed = 5)
        {
            var g = Game.NewGame(seed);
            g.S.Week = (year - 2000) * 52; g.S.Cash = 5e9; g.S.People.Rp = 1e6;
            for (int i = 0; i < Lines.Count; i++)
            {
                int gen = g.S.Tech.Gen[i] = Lines.Frontier((LineId)i, g.S.Week);
                if (gen > 0) g.S.Tech.Strong[i * 16 + gen] = g.S.Tech.Lean[i * 16 + gen] = 2;
            }
            foreach (var x in Lines.Extras) if (x.Week <= g.S.Week) g.S.Tech.Extras.Add(x.Id);
            string err;
            g.S.Designs[0].PlannedPrice = Math.Round(Market.Ref(Band.Mainstream, year));
            g.UpgradeToCurrent(g.S.Designs[0]);
            g.SetGen(g.S.Designs[0], LineId.Body, g.BestGen(LineId.Body), out err);
            return g;
        }

        private static string Red(BenchResult b) { return string.Join("; ", b.Issues.Where(i => i.Severity == Severity.Hard).Select(i => i.Text)); }

        [Fact]
        public void EveryShapeHasALegalBoardWithEightHoursAtEveryDate()
        {
            string err;
            for (int y = 2000; y <= 2026; y++)
                foreach (InputKind shape in Enum.GetValues(typeof(InputKind)))
                {
                    var g = Modern(y);
                    var d = g.S.Designs[0];
                    bool can = g.BestGen(LineId.Body) >= Design.BodyFor((int)shape) && g.BestGen(LineId.Screen) >= Bench.ScreenFor((int)shape);
                    Assert.Equal(can, g.SetShape(d, shape, out err));
                    if (!can) { Assert.StartsWith("Needs ", err); continue; }
                    if ((int)shape < 3 && d.CameraTier > 8) d.CameraTier = 8;                 // three lenses are wider than a keypad board
                    if (g.BestGen(LineId.Camera) > 0) d.Parts.Add(new Placement { Kind = (int)PartKind.Camera });
                    d.Clock = 0.8;
                    Assert.True(Bench.AutoArrange(d, g.Tech()), y + " " + shape + " does not pack");
                    var b = g.Evaluate(d);
                    Assert.True(b.Legal, y + " " + shape + ": " + Red(b));
                    Assert.True(b.Hours >= 8, y + " " + shape + ": " + b.Hours.ToString("0.0") + " h");
                    if (y % 5 == 1) _out.WriteLine(y + " " + shape + ": " + b.Cols + "x" + b.Rows + ", " + b.Hours.ToString("0.0") + " h, $" + b.UnitCost.ToString("0") + ", heat " + b.HeatRatio.ToString("0.00"));
                }
        }

        [Fact]
        public void OnATouchPhoneTheKeysLeaveAndTheirCellsAreYours()
        {
            var g = Modern(2008);
            var d = g.S.Designs[0];
            string err;
            Assert.True(g.SetShape(d, InputKind.Slider, out err), err);
            Assert.True(Bench.Has(d, PartKind.IrPort));
            int left = d.Parts.Count(p => p.Kind != (int)PartKind.IrPort);
            Assert.True(g.SetShape(d, InputKind.Touch, out err), err);
            Assert.Equal(14, Bench.CellMm(d.Input)); Assert.Equal(0, Bench.ZoneMm(d.Input));
            Assert.Equal(4, Bench.Cols(d));
            Assert.InRange(Bench.Cols(d) * Bench.Rows(d), 28, 40);
            Assert.False(Bench.Has(d, PartKind.IrPort));                       // no light port on glass
            Assert.Equal(left, d.Parts.Count);
            Assert.True(g.Evaluate(d).Legal, Red(g.Evaluate(d)));
            Assert.True(Bench.ScreenWidthMm(d) < d.W && Bench.ScreenHeightMm(d) < d.H);
            Assert.True(d.Diagonal >= 3);
            Assert.False(g.SetGen(d, LineId.Body, 5, out err));
            Assert.False(g.SetGen(d, LineId.Screen, 5, out err));
            Assert.True(g.SetShape(d, InputKind.FullKeypad, out err), err);    // and back
            Assert.True(g.Evaluate(d).Legal, Red(g.Evaluate(d)));
            Assert.InRange(d.Diagonal, 1.4, 2.8);
        }

        [Fact]
        public void NothingCrossesTheHingeAndBothHalvesCarryABattery()
        {
            var g = Modern(2022);
            var d = g.S.Designs[0];
            string err;
            Assert.True(g.SetShape(d, InputKind.Fold, out err), err);
            int hinge = Bench.HingeRow(d);
            var b = g.Evaluate(d);
            Assert.True(b.Legal, Red(b));
            Assert.True(b.BatW > 0 && b.Bat2W > 0);
            Assert.True(b.BatY < hinge != b.Bat2Y < hinge);
            Assert.Equal(b.BatteryCells, b.BatW * b.BatH + b.Bat2W * b.Bat2H);
            for (int x = 0; x < b.Cols; x++) Assert.Equal(-3, b.Grid[hinge * b.Cols + x]);
            var chip = d.Parts.First(p => p.Kind == (int)PartKind.Soc);
            chip.Y = hinge - 1; chip.X = 0; chip.W = chip.H = 2;
            Assert.Contains(g.Evaluate(d).Issues, i => i.Severity == Severity.Hard && i.Text.Contains("hinge"));
            Assert.Equal(1.4, b.DefectMultiplier / (b.ThrottleFactor < 1 ? 1.5 : 1), 9);
        }

        [Fact]
        public void ACameraGrowsWithItsLensesAndStaysAtTheTop()
        {
            var g = Modern(2021);
            var d = g.S.Designs[0];
            string err;
            Assert.True(g.SetShape(d, InputKind.Touch, out err), err);
            Assert.True(g.SetGen(d, LineId.Camera, 6, out err), err);
            Assert.True(Bench.FitPart(d, g.Tech(), PartKind.Camera));
            var c = d.Parts.First(p => p.Kind == (int)PartKind.Camera);
            Assert.Equal(1, c.W * c.H);
            foreach (var x in new[] { new[] { 7, 2 }, new[] { 9, 3 }, new[] { 6, 1 } })
            {
                Assert.True(g.SetGen(d, LineId.Camera, x[0], out err), err);
                Assert.Equal(x[1], d.Parts.Where(p => p.Kind == (int)PartKind.Camera).Sum(p => p.W * p.H));
                Assert.True(Bench.AutoArrange(d, g.Tech()));
                c = d.Parts.First(p => p.Kind == (int)PartKind.Camera);
                Assert.Equal(x[1], c.W * c.H);
                Assert.True(g.Evaluate(d).Legal, Red(g.Evaluate(d)));
                Assert.True(c.Y + c.H <= 2);
                Assert.Equal(x[1], g.Evaluate(d).Lenses);
            }
            c.Y = 4;
            Assert.Contains(g.Evaluate(d).Issues, i => i.Severity == Severity.Hard && i.Text.StartsWith("The camera must look out"));
            Assert.True(g.SetGen(d, LineId.Camera, 0, out err), err);
            Assert.False(Bench.Has(d, PartKind.Camera));

            // behind keys a lens is 2x2
            var k = Modern(2004); var e = k.S.Designs[0];
            Assert.True(Bench.FitPart(e, k.Tech(), PartKind.Camera));
            var lens = e.Parts.First(p => p.Kind == (int)PartKind.Camera);
            Assert.Equal(4, lens.W * lens.H);
            Assert.True(k.Evaluate(e).Legal, Red(k.Evaluate(e)));
        }

        [Fact]
        public void EveryExtraFitsCountsAndFollowsItsRule()
        {
            var g = Modern(2026);
            g.S.Week += 40;
            string err;
            foreach (var x in Lines.Extras)
            {
                if (!g.S.Tech.Extras.Contains(x.Id)) Assert.True(g.BuyExtra(x.Id, out err), err);
                var d = g.S.Designs[0].Clone(); d.Id = 900 + x.Id;
                Assert.True(g.SetShape(d, InputKind.Touch, out err), err);
                Bench.FitPart(d, g.Tech(), PartKind.Camera);
                if (x.Kind == PartKind.FaceKey)
                {
                    Assert.NotNull(Bench.PartRule(x.Kind, d));                 // needs the front camera
                    Assert.True(Bench.FitPart(d, g.Tech(), PartKind.FrontCamera));
                }
                var a = g.Evaluate(d);
                if (x.Cells == 0) { Assert.True(g.FitExtra(d, x.Id, true, out err), err); }
                else { Assert.False(g.FitExtra(d, x.Id, true, out err)); Assert.True(Bench.FitPart(d, g.Tech(), x.Kind), x.Name); }
                var b = g.Evaluate(d);
                Assert.True(b.Legal, x.Name + ": " + Red(b));
                Assert.Equal(a.ExtraCount + 1, b.ExtraCount);
                Assert.True(b.Axis[(int)Axis.Feat] > a.Axis[(int)Axis.Feat] * 1.02, x.Name);
                Assert.True(b.ExtrasCost > a.ExtrasCost);
            }
            var pip = g.S.Designs[0].Clone(); pip.Input = 0;
            Assert.NotNull(Bench.PartRule(PartKind.FrontCamera, pip));         // touch only
            pip.StorageTier = 1;
            Assert.NotNull(Bench.PartRule(PartKind.Music, pip));
            Assert.NotNull(Bench.PartRule(PartKind.Storage, pip));
        }

        [Fact]
        public void TheLinesPullOnEachOther()
        {
            var g = Modern(2010);
            var d = g.S.Designs[0];
            string err;
            Assert.True(g.SetShape(d, InputKind.Touch, out err), err);
            double fast = g.Evaluate(d).Axis[0];
            int mem = d.MemoryTier; d.MemoryTier = 2;
            var b = g.Evaluate(d);
            Assert.True(b.WantsMemory && b.Legal && b.Axis[0] < fast * 0.95);
            d.MemoryTier = mem;
            double cool = g.Evaluate(d).Cooling;
            d.Seal = true;
            Assert.Equal(cool * 0.85, g.Evaluate(d).Cooling, 9);
            d.Seal = false;
            Assert.True(g.SetGen(d, LineId.Software, 4, out err), err);
            Assert.Contains(g.Evaluate(d).Issues, i => i.Severity == Severity.Soft && i.Text.Contains("made for keys"));
            double perf = g.Evaluate(d).Axis[0], cost = g.Evaluate(d).UnitCost;
            Assert.True(Bench.FitPart(d, g.Tech(), PartKind.Memory));
            Assert.True(g.Evaluate(d).Axis[0] > perf && g.Evaluate(d).UnitCost > cost);
        }

        [Fact]
        public void OldPartsStayChoosableWithTheUpgradesTheyHad()
        {
            var g = Modern(2004);
            var d = g.S.Designs[0];
            string err;
            g.S.Tech.Strong[Game.TechKey(LineId.Chip, 2)] = 1;
            double hot = g.Evaluate(d).LineHeat[0], dear = g.Evaluate(d).LineCost[0];
            Assert.True(g.SetGen(d, LineId.Chip, 2, out err), err);
            Assert.Equal(1, d.Strong[0]); Assert.Equal(0, d.Lean[0]);
            Assert.True(g.Evaluate(d).LineCost[0] < dear);
            Assert.False(g.SetGen(d, LineId.Chip, 9, out err));
            Assert.True(hot > 0);
        }

        [Fact]
        public void APhoneOnSaleNeverChanges()
        {
            var g = Modern(2004);
            string err;
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            Assert.True(p != null, err);
            string before = System.Text.Json.JsonSerializer.Serialize(p.Design, CoreFeatureTests.JsonFields);
            double cost = g.Evaluate(p.Design).UnitCost;
            g.S.Tech.Gen[0] = 3;
            for (int i = 0; i < Lines.Count; i++) foreach (StepKind k in Enum.GetValues(typeof(StepKind))) g.BuyStep((LineId)i, k, out err);
            Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(p.Design, CoreFeatureTests.JsonFields));
            Assert.Equal(cost, g.Evaluate(p.Design).UnitCost, 9);
            Assert.False(g.SetGen(p.Design, LineId.Chip, 1, out err));
            Assert.False(g.SetShape(p.Design, InputKind.Slider, out err));
            Assert.False(g.FitExtra(p.Design, Lines.SealId, true, out err));
            Assert.Null(g.StartPrototype(g.S.Designs[0].Id, out err));         // built once
        }

        [Fact]
        public void TheSpecSheetShowsNineLinesBeforeAndAfter()
        {
            var g = Modern(2006);
            string err;
            var was = Bench.Pip1();
            var d = g.S.Designs[0];
            Assert.True(Bench.FitPart(d, g.Tech(), PartKind.Camera));
            var rows = g.SpecSheet(d, was);
            Assert.Equal(9, rows.Count);
            foreach (var r in rows)
            {
                Assert.False(string.IsNullOrEmpty(r.Now), r.Name);
                Assert.True(r.Change > 0 || r.Line == LineId.Body, r.Name + " " + r.Before + " -> " + r.Now);
                if (r.Line != LineId.Software) Assert.True(r.Cost > 0, r.Name);
            }
            Assert.Equal("", rows[(int)LineId.Camera].Before);
            Assert.EndsWith(" h", rows[(int)LineId.Battery].Now);
            Assert.Contains("\"", rows[(int)LineId.Screen].Now);
            Assert.Equal("18.0 mm", rows[(int)LineId.Body].Now);
            // the parts add up to the bill
            var b = g.Evaluate(d);
            Assert.Equal(b.PartsCost, b.LineCost.Sum() + b.ExtrasCost + b.AssemblyCost, 9);
            Assert.Equal(b.PartsCost, b.CostLines.Sum(x => x.Value), 9);
            // an older chip points at the newer one
            Assert.True(g.SetGen(d, LineId.Chip, 1, out err), err);
            var chip = g.SpecSheet(d, was)[0];
            Assert.Equal("194 MHz", chip.Next);
            Assert.Equal(5, chip.BestGen);
            // what shops expect hangs on its line
            d.Parts.RemoveAll(p => p.Kind == (int)PartKind.Camera);
            d.PlannedPrice = 179;
            var cam = g.SpecSheet(d, was)[(int)LineId.Camera];
            Assert.True(cam.Expected && cam.Missing);
        }

        [Fact]
        public void BuildersSaveTimePolishTheirLinesAndSign()
        {
            var g = Modern(2004);
            string err;
            var team = g.Team().Select(p => p.Id).ToList();
            var a = g.NewDesign(g.S.Designs[0]); var b = g.NewDesign(g.S.Designs[0]);
            var look = g.PreviewBuild(a, team);
            Assert.True(look.WeeksAfter < look.WeeksBefore && look.RpAfter < look.RpBefore);
            Assert.StartsWith("Chip +", look.Line);
            g.S.Facility = 2;
            double plainDefects = g.DefectRate(a, g.Evaluate(a));
            var made = g.StartPrototype(a.Id, team, out err);
            Assert.True(made != null, err);
            Assert.Equal(look.WeeksAfter, made.ReadyWeek - g.S.Week);
            Assert.Equal(team, made.Design.Signed);
            Assert.Equal(plainDefects * 0.9 * 0.9 * 0.9, made.DefectRate, 9);
            Assert.All(g.Team(), p => Assert.Equal((int)Job.Phone, p.Job));
            Assert.Null(g.StartPrototype(b.Id, team, out err));                // they are busy
            var alone = g.StartPrototype(b.Id, out err);
            Assert.True(alone != null, err);
            Assert.Equal(3, alone.Design.Signed.Count);                        // everybody signs
            Assert.Equal(0, alone.Design.Team.Sum());
            var x = g.Evaluate(made.Design); var y = g.Evaluate(alone.Design);
            for (int k = 0; k < 5; k++) Assert.InRange(x.Axis[k] / y.Axis[k], 1.005, 1 + Defs.PolishMax + 0.001);
            Assert.Null(g.StartPrototype(g.NewDesign(a).Id, out err));         // two at a time in the workshop
            while (g.S.Week < made.ReadyWeek + 1) g.Tick();
            Assert.All(g.Team(), p => Assert.NotEqual((int)Job.Phone, p.Job));
        }

        [Fact]
        public void APhoneNeedsWhatTheCompanyKnows()
        {
            var g = Game.NewGame(1);
            string err;
            var d = g.S.Designs[0];
            Assert.True(Bench.FitPart(d, g.Tech(), PartKind.Torch));
            Assert.Null(g.StartPrototype(d.Id, out err));
            Assert.Equal("Torch is not invented yet", err);
            d.Parts.RemoveAt(d.Parts.Count - 1);
            d.CellsTier = 2;
            Assert.Null(g.StartPrototype(d.Id, out err));
            Assert.Equal("Lithium is not invented yet", err);
            d.CellsTier = 1;
            Assert.True(g.StartPrototype(d.Id, out err) != null, err);
        }

        [Fact]
        public void EveryStrongerIsBetterAndEveryLeanerSavesOnEveryGeneration()
        {
            foreach (int y in new[] { 2002, 2007, 2013, 2021, 2026 })
            {
                var g = Modern(y);
                var d = g.S.Designs[0];
                string err;
                if (y >= 2007) Assert.True(g.SetShape(d, InputKind.Touch, out err), err);
                if (g.BestGen(LineId.Camera) > 0) Assert.True(Bench.FitPart(d, g.Tech(), PartKind.Camera));
                d.Clock = 0.7;
                Array.Clear(d.Strong, 0, 9); Array.Clear(d.Lean, 0, 9);
                int[] axis = { 0, 0, 4, 1, 4, 2, 4, 4, 3 };
                for (int i = 0; i < 9; i++)
                {
                    if (i == (int)LineId.Camera && !Bench.Has(d, PartKind.Camera)) continue;
                    var a = g.Evaluate(d);
                    var s = d.Clone(); s.Strong[i] = 1;
                    Assert.True(g.Evaluate(s).Axis[axis[i]] > a.Axis[axis[i]], y + " Stronger " + (LineId)i);
                    var l = d.Clone(); l.Lean[i] = 1;
                    var b = g.Evaluate(l);
                    Assert.True(b.UnitCost < a.UnitCost - 1e-9 || b.Hours > a.Hours + 1e-9, y + " Leaner " + (LineId)i);
                    for (int k = 0; k < 5; k++) Assert.True(b.Axis[k] >= a.Axis[k] - 1e-9, y + " Leaner " + (LineId)i + " costs points");
                }
            }
        }
    }
}
