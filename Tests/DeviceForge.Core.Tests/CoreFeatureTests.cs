using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>The Core rules added after the M1 slice build: miniaturise, assembly limits, research, saves, offers, traits, shares.</summary>
    public class CoreFeatureTests
    {
        private readonly ITestOutputHelper _out;
        public CoreFeatureTests(ITestOutputHelper o) { _out = o; }

        internal static readonly JsonSerializerOptions JsonFields = new JsonSerializerOptions { IncludeFields = true };
        private static readonly JsonSerializerOptions Json = JsonFields;

        internal static GameState RoundTrip(GameState s) { return JsonSerializer.Deserialize<GameState>(JsonSerializer.Serialize(s, Json), Json); }

        // ------------------------------------------------------------ miniaturise (§6.3)

        [Theory]
        [InlineData(PartKind.Soc)]
        [InlineData(PartKind.Radio)]
        [InlineData(PartKind.Audio)]
        public void MiniaturisePickResizesTheBenchAndKeepsShippedBoardsLegal(PartKind k)
        {
            var g = Game.NewGame(3);
            string err;
            var shipped = g.StartPrototype(g.S.Designs[0].Id, out err);   // Pip 1 is now locked, on a product
            Assert.NotNull(shipped);
            var bench = g.NewDesign(g.S.Designs[0]);
            var before = g.Evaluate(bench);
            Assert.True(before.Legal);

            g.S.Tiers[(int)TrackId.Assembly] = 2;
            g.S.Flags |= Game.FlagMiniPickDue;
            Assert.True(g.MiniPickDue);
            Assert.Contains(k, g.MiniPickOptions());
            g.PickMiniaturise(k);
            Assert.False(g.MiniPickDue);

            int fw, fh;
            Bench.Footprint(k, g.S.MiniPicks, out fw, out fh);
            var pl = bench.Parts.First(p => p.Kind == (int)k);
            Assert.Equal(fw * fh, pl.W * pl.H);
            var after = g.Evaluate(bench);
            foreach (var i in after.Issues) _out.WriteLine(i.Severity + ": " + i.Text);
            Assert.True(after.Legal);
            Assert.True(after.BatteryCells >= before.BatteryCells);

            // the shipped board keeps its catalogue-size part and still evaluates with its SoC and radio
            var sb = g.Evaluate(shipped.Design);
            Assert.True(sb.Legal);
            Assert.True(sb.Axis[(int)Axis.Perf] > 20);

            // a design copied from the shipped one takes the smaller part
            var copy = g.Duplicate(shipped.Design.Id);
            var cp = copy.Parts.First(p => p.Kind == (int)k);
            Assert.Equal(fw * fh, cp.W * cp.H);
            Assert.True(g.Evaluate(copy).Legal);
        }

        [Fact]
        public void EveryMiniaturisedPlacementOfRandomBoardsStaysLegal()
        {
            var rng = new Rng(11);
            int checkedBoards = 0;
            for (int n = 0; n < 400; n++)
            {
                var tc = TechContext.Basic(2000);
                var d = new Design { W = Math.Round(rng.Range(42, 62)), H = Math.Round(rng.Range(95, 140)), T = 18, Diagonal = 1.4 };
                d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, W = 2, H = 2 });
                d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, W = 2, H = 2 });
                d.Parts.Add(new Placement { Kind = (int)PartKind.Audio, W = 1, H = 2 });
                if (!Bench.AutoArrange(d, tc)) continue;
                // scatter: rotate some parts to exercise the rotated path
                var b0 = Bench.Evaluate(d, tc);
                if (!b0.Legal) continue;
                foreach (var k in new[] { PartKind.Soc, PartKind.Radio, PartKind.Audio })
                {
                    var d2 = d.Clone();
                    var tc2 = tc; tc2.MiniPicks = new List<int> { (int)k };
                    Bench.Miniaturise(d2, k);
                    var b2 = Bench.Evaluate(d2, tc2);
                    Assert.True(b2.Legal, k + " on " + d.W + "x" + d.H + ": " + string.Join("; ", b2.Issues.Where(i => i.Severity == Severity.Hard).Select(i => i.Text)));
                    Assert.True(b2.BatteryCells >= b0.BatteryCells);
                    checkedBoards++;
                }
            }
            Assert.True(checkedBoards > 500);
        }

        // ------------------------------------------------------------ assembly limits (§5.2)

        [Fact]
        public void EvaluateHonoursTheAssemblyTier()
        {
            var d = Bench.Pip1();
            Assert.True(Bench.Evaluate(d, TechContext.Basic(2000)).Legal);

            d.T = 15;   // under the hand line's 16 mm
            var t1 = TechContext.Basic(2000);
            Assert.False(Bench.Evaluate(d, t1).Legal);
            var t2 = t1; t2.AssemblyTier = 2;   // 14.5 mm
            Assert.True(Bench.Evaluate(d, t2).Legal);

            d = Bench.Pip1(); d.W = 41;
            Assert.False(Bench.Evaluate(d, t1).Legal);
            d = Bench.Pip1(); d.H = 142;
            Assert.False(Bench.Evaluate(d, t1).Legal);
            Assert.True(Bench.Evaluate(d, t2).Legal);   // 145 mm cap at t2

            d = Bench.Pip1(); d.Input = (int)InputKind.CompactKeypad;
            Assert.False(Bench.Evaluate(d, t2).Legal);
            var t3 = t1; t3.AssemblyTier = 3;
            var r3 = Bench.Evaluate(d, t3);
            Assert.DoesNotContain(r3.Issues, i => i.Severity == Severity.Hard && i.Text.Contains("keypad"));
        }

        // ------------------------------------------------------------ research (§6.2)

        [Fact]
        public void CancelledResearchKeepsItsRp()
        {
            var g = Game.NewGame(5);
            string err;
            Assert.True(g.StartResearch(TrackId.Cells, out err), err);
            double paid = g.S.Bays[0].CashPaid;
            g.Tick(); g.Tick();
            double rp = g.S.Bays[0].RpDone;
            Assert.True(rp > 0);
            double cash = g.S.Cash;
            Assert.Equal(paid * 0.5, g.CancelRefund(0), 6);
            g.CancelResearch(0);
            Assert.Equal(cash + paid * 0.5, g.S.Cash, 6);
            Assert.Equal(-1, g.S.Bays[0].Track);
            Assert.Equal(rp, g.ShelvedRp(TrackId.Cells, 2), 6);

            var s2 = RoundTrip(g.S);
            var g2 = Game.FromState(s2);
            Assert.Equal(rp, g2.ShelvedRp(TrackId.Cells, 2), 6);
            Assert.True(g2.StartResearch(TrackId.Cells, out err), err);
            Assert.Equal(rp, g2.S.Bays[0].RpDone, 6);
            Assert.Equal(0, g2.ShelvedRp(TrackId.Cells, 2));
        }

        // ------------------------------------------------------------ awards survive a save

        [Fact]
        public void LastAwardsSurviveASave()
        {
            var g = OpeningTests.PlayGuided(42, 51);   // saved between week 51's ceremony and week 52's year end
            Assert.Equal(52, g.WeekOfYear);
            Assert.NotEmpty(g.LastAwards);
            var g2 = Game.FromState(RoundTrip(g.S));
            Assert.Equal(g.LastAwards.Count, g2.LastAwards.Count);
            for (int i = 0; i < g.LastAwards.Count; i++)
            {
                Assert.Equal(g.LastAwards[i].Award, g2.LastAwards[i].Award);
                Assert.Equal(g.LastAwards[i].Winner.Id, g2.LastAwards[i].Winner.Id);
                Assert.Same(g2.ProductById(g.LastAwards[i].Winner.Id), g2.LastAwards[i].Winner);
                Assert.Equal(g.LastAwards[i].Nominees.Select(p => p.Id), g2.LastAwards[i].Nominees.Select(p => p.Id));
            }
            Assert.Equal(g.AwardsOf(2000).Count, g.LastAwards.Count);
            // the year-end report, which reads the awards at week 52, is the same either way
            g.Tick(); g2.Tick();
            Assert.Equal(g.S.Years.Last().Awards, g2.S.Years.Last().Awards);
        }

        // ------------------------------------------------------------ offers (§10.2)

        private static Offer TestOffer(Game g)
        {
            var o = new Offer { Id = g.S.NextId++, Type = (int)OfferType.Liquidator, Counterparty = "Clearline Surplus", ProductId = -1, Temperament = 1, Opening = 10, Reservation = 11, LastCounter = 10, Units = 1000, Deadline = g.S.Week + 2, CreatedWeek = g.S.Week };
            g.S.Offers.Add(o);
            return o;
        }

        [Fact]
        public void OfferRoundsAndTheCloseWeekAreSaved()
        {
            var g = Game.NewGame(9);
            for (int i = 0; i < 3; i++) g.Tick();
            var o = TestOffer(g);
            Assert.Equal(AskResult.Countered, g.Ask(o.Id, 12));
            Assert.Single(g.OfferHistory(o.Id));
            var r = g.OfferHistory(o.Id)[0];
            Assert.Equal(12, r.Ask);
            Assert.Equal(o.LastCounter, r.Counter);
            Assert.True(r.Cost > 0);
            Assert.Equal((int)AskResult.Countered, r.Result);
            Assert.False(string.IsNullOrEmpty(r.Tone));

            var g2 = Game.FromState(RoundTrip(g.S));
            Assert.Single(g2.OfferHistory(o.Id));
            Assert.Equal(-1, g2.OfferById(o.Id).ClosedWeek);
            g2.AcceptOffer(o.Id);
            var deal = g2.S.Deals.Last();
            Assert.Equal(o.Id, deal.OfferId);
            Assert.Equal((int)DealOutcome.Agreed, deal.Outcome);
            Assert.Equal(g2.S.Week, deal.ClosedWeek);
            Assert.Equal(1, deal.Rounds);
        }

        [Fact]
        public void AcceptedBulkOrderKeepsItsCloseWeek()
        {
            var g = Game.NewGame(9);
            g.Tick();
            var o = new Offer { Id = g.S.NextId++, Type = (int)OfferType.BulkOrder, Counterparty = "Metro Mobile", ProductId = -1, Opening = 80, Reservation = 90, LastCounter = 80, Units = 1000, Deadline = g.S.Week + 3, CreatedWeek = g.S.Week };
            g.S.Offers.Add(o);
            int week = g.S.Week;
            g.Tick();   // still open, a week later
            g.AcceptOffer(o.Id);
            Assert.True(o.Accepted);
            Assert.Equal(week + 1, o.ClosedWeek);
            Assert.Equal(week + 1, Game.FromState(RoundTrip(g.S)).OfferById(o.Id).ClosedWeek);
        }

        // ------------------------------------------------------------ hiring (§11.3)

        [Fact]
        public void NoHiringBelowTheOverdraftFloor()
        {
            var g = Game.NewGame(4);
            g.S.Cash = -5_000_000;
            Assert.True(g.BelowFloor);
            string err;
            Assert.False(g.CanHire(out err));
            Assert.False(g.HireLead(0, out err));
            Assert.False(string.IsNullOrEmpty(err));
            Assert.False(g.SetEngineers(g.S.Engineers + 1));
            Assert.True(g.SetEngineers(g.S.Engineers - 1));   // letting people go is allowed
            g.S.Cash = 1_000_000;
            Assert.True(g.HireLead(0, out err), err);
        }

        // ------------------------------------------------------------ focus group (§8.5)

        [Fact]
        public void FocusGroupNoiseIgnoresPriceAndWeekAndScalesWithLevel()
        {
            var g = Game.NewGame(21);
            var d = g.S.Designs[0];
            double off129 = g.FocusGroup(d, 129, 0).Key - g.RateNow(d, 129).R;
            double off169 = g.FocusGroup(d, 169, 0).Key - g.RateNow(d, 169).R;
            Assert.Equal(off129, off169, 9);
            g.Tick(); g.Tick();
            double offLater = g.FocusGroup(d, 149, 0).Key - g.RateNow(d, 149).R;
            Assert.Equal(off129, offLater, 9);
            double off2 = g.FocusGroup(d, 149, 2).Key - g.RateNow(d, 149).R;
            Assert.Equal(off129 * 0.6 / 1.5, off2, 9);
            Assert.Equal(0.6, g.FocusGroup(d, 149, 2).Value);
        }

        [Fact]
        public void BoughtFocusLevelIsSavedAndUsedAtCommit()
        {
            var g = Game.NewGame(21);
            string err;
            var p = g.StartPrototype(g.S.Designs[0].Id, out err);
            double cash = g.S.Cash;
            Assert.True(g.BuyFocusGroup(p.Id, 2, out err), err);
            Assert.Equal(cash - Game.FocusGroupCost[2], g.S.Cash, 6);
            Assert.Equal(2, g.FocusLevel(p.Id));
            Assert.True(g.BuyFocusGroup(p.Id, 1, out err));   // a lower level is a no-op
            Assert.Equal(cash - Game.FocusGroupCost[2], g.S.Cash, 6);
            var g2 = Game.FromState(RoundTrip(g.S));
            Assert.Equal(2, g2.FocusLevel(p.Id));
            Assert.Equal(0.6, g2.FocusGroupFor(p.Id, 149).Value);
            Assert.True(g2.CommitLaunch(p.Id, 149, 0, 0, out err), err);
            Assert.Equal(0.6, g2.ProductById(p.Id).EstWidth);
        }

        // ------------------------------------------------------------ traits (§11.1)

        private static Lead LeadWith(string trait, int seat = 1) { return new Lead { Name = "Test Lead", Seat = seat, Skill = 5, Trait = trait, Portrait = 2 }; }

        [Fact]
        public void TraitsChangeTheBenchOnlyWhenHired()
        {
            var g = Game.NewGame(8);
            var d = g.S.Designs[0];
            var b0 = g.Evaluate(d);
            g.S.Leads.Add(LeadWith("Thermal Whisperer"));
            Assert.Equal(b0.Cooling * 1.08, g.Evaluate(d).Cooling, 9);
            g.S.Leads.Clear();
            var frugal = LeadWith("Frugal");
            g.S.Leads.Add(frugal);
            var fam = Game.FrugalFamily(frugal);
            Assert.Equal(TrackId.Display, fam);   // Portrait 2
            var b1 = g.Evaluate(d);
            Assert.True(b1.UnitCost < b0.UnitCost);
            var line0 = b0.CostLines.First(l => l.Key == "Display").Value;
            var line1 = b1.CostLines.First(l => l.Key == "Display").Value;
            Assert.Equal(line0 * 0.96, line1, 9);
            // rivals never get the player's traits
            Assert.Null(g.RivalTech(0, g.S.Week).FrugalTrack);
            Assert.Equal(0, g.RivalTech(0, g.S.Week).CoolingBonus);
        }

        [Fact]
        public void PackerNeverPacksWorseAndPlainPackingIsUnchanged()
        {
            var rng = new Rng(77);
            int gained = 0, boards = 0;
            for (int n = 0; n < 300; n++)
            {
                var d = new Design { W = Math.Round(rng.Range(42, 62)), H = Math.Round(rng.Range(95, 140)), T = 18, Diagonal = 1.4 };
                d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, W = 2, H = 2 });
                d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, W = 2, H = 2 });
                if (rng.Chance(0.7)) d.Parts.Add(new Placement { Kind = (int)PartKind.Audio, W = 1, H = 2 });
                if (rng.Chance(0.6)) d.Parts.Add(new Placement { Kind = (int)PartKind.Vibration, W = 1, H = 1 });
                if (rng.Chance(0.5)) d.Parts.Add(new Placement { Kind = (int)PartKind.IrPort, W = 1, H = 1 });
                var plain = d.Clone(); var packed = d.Clone();
                var tc = TechContext.Basic(2000);
                bool ok = Bench.AutoArrange(plain, tc);
                var tp = tc; tp.Packer = true;
                bool ok2 = Bench.AutoArrange(packed, tp);
                if (!ok) continue;
                Assert.True(ok2);
                var a = Bench.Evaluate(plain, tc); var b = Bench.Evaluate(packed, tc);
                if (!a.Legal) continue;
                Assert.True(b.Legal);
                Assert.True(b.BatteryCells - (b.BatteryHotSpot ? 2 : 0) >= a.BatteryCells - (a.BatteryHotSpot ? 2 : 0));
                boards++;
                if (b.BatteryCells > a.BatteryCells) gained++;
                if (n < 5) _out.WriteLine(d.W + "x" + d.H + " plain " + a.BatteryCells + " packed " + b.BatteryCells);
            }
            _out.WriteLine("Packer gained cells on " + gained + " of " + boards + " boards");
            Assert.True(boards > 200);
            Assert.True(gained > 0);
            // the standard packer is the same as before: Pip 1's auto-arranged board
            var pip = Bench.Pip1();
            Bench.AutoArrange(pip, TechContext.Basic(2000));
            Assert.True(Bench.Evaluate(pip, TechContext.Basic(2000)).BatteryCells >= 22);
        }

        [Fact]
        public void NightOwlAndSteadyHandsSoftenTheirCosts()
        {
            var g = Game.NewGame(8);
            Assert.Equal(0.1, g.CrunchRpMorale);
            g.S.Leads.Add(LeadWith("Night Owl"));
            Assert.Equal(0.05, g.CrunchRpMorale);
            g.S.Leads.Clear();
            var d = g.S.Designs[0].Clone();
            d.CellsTier = 2; g.S.Tiers[(int)TrackId.Cells] = 2;   // a never-shipped tier
            var b = g.Evaluate(d);
            double plain = g.DefectRate(d, b);
            g.S.Leads.Add(LeadWith("Steady Hands", 0));
            Assert.Equal(plain * 1.125 / 1.25, g.DefectRate(d, b), 9);
        }

        [Fact]
        public void ExKobbelTelegraphsKobbelsNextRelease()
        {
            var g = Game.NewGame(12);
            g.S.Leads.Add(LeadWith("Ex-Kobbel"));
            bool told = false;
            for (int w = 0; w < 80 && !told; w++)
            {
                int due = g.S.Rivals[0].NextRelease;
                int known = g.KnownNextRelease(0);
                if (known >= 0) Assert.Equal(due, known);
                g.Tick();
                if (g.Events.Any(e => e.Kind == EventKind.RivalReaction && e.Rival == 0 && e.Text.Contains("Ex-Kobbel"))) told = true;
            }
            Assert.True(told);
            Assert.Equal(-1, g.KnownNextRelease(1));
        }

        // ------------------------------------------------------------ share history

        [Fact]
        public void ShareHistoryMatchesTheShelf()
        {
            var g = OpeningTests.PlayGuided(42, 30);
            Assert.Equal(30, g.S.ShareWeeks.Count);
            int week = g.S.Week - 1;
            Assert.Equal(week, g.ShareAt().Week);
            for (int b = 0; b < 3; b++)
            {
                double sum = 0;
                for (int o = -1; o < g.S.Rivals.Count; o++) sum += g.Share(o, b);
                if (g.BandUnitsSold(b) > 0) Assert.Equal(1.0, sum, 9);
                double mine = g.S.Products.Where(p => p.Owner < 0 && g.OnSale(p) && p.Band == b && p.LaunchWeek <= week).Sum(p => p.LastShare);
                Assert.Equal(mine, g.Share(-1, b), 9);
            }
            var series = g.ShareSeries(-1, -1, 12);
            Assert.Contains(series, x => x > 0);
            Assert.Equal(12, series.Count);
            Assert.Equal(g.ShareSeriesWeeks(12).Last(), week);
            Assert.Equal(g.Share(-1, -1), series.Last(), 9);
            Assert.True(g.DemandAt(1) > 0);
            var g2 = Game.FromState(RoundTrip(g.S));
            Assert.Equal(g.ShareSeries(0, 1, 30), g2.ShareSeries(0, 1, 30));
        }

        // ------------------------------------------------------------ save compatibility

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void OldSavesLoadAndPlayOn(bool asNull)
        {
            var g = OpeningTests.PlayGuided(42, 40);
            g.S.Offers.Add(new Offer { Id = g.S.NextId++, Type = (int)OfferType.Liquidator, Counterparty = "Clearline Surplus", ProductId = -1, Opening = 10, Reservation = 11, LastCounter = 10, Units = 100, Deadline = g.S.Week + 2, CreatedWeek = g.S.Week });
            var node = JsonNode.Parse(JsonSerializer.Serialize(g.S, Json)).AsObject();
            node["SaveVersion"] = 1;
            foreach (var f in new[] { "ShelvedRp", "AwardLog", "ShareWeeks", "Deals", "Chime", "RunId", "Seen", "Goals", "CardLog" })
                if (asNull) node[f] = null; else node.Remove(f);
            foreach (var o in node["Offers"].AsArray())
            {
                if (asNull) { o["History"] = null; o["ClosedWeek"] = 0; } else { o.AsObject().Remove("History"); o.AsObject().Remove("ClosedWeek"); }
            }
            foreach (var p in node["Products"].AsArray()) if (asNull) p["FocusLevel"] = 0; else p.AsObject().Remove("FocusLevel");
            foreach (var p in node["Products"].AsArray()) if (asNull) p["CloneOf"] = 0; else p.AsObject().Remove("CloneOf");
            foreach (var r in node["Rivals"].AsArray()) if (asNull) r["Telegraphed"] = 0; else r.AsObject().Remove("Telegraphed");
            var s = JsonSerializer.Deserialize<GameState>(node.ToJsonString(), Json);
            var g2 = Game.FromState(s);
            Assert.Equal(5, g2.S.SaveVersion);
            Assert.NotNull(g2.S.Chime); Assert.Empty(g2.S.Chime);
            Assert.All(g2.S.Products, p => Assert.Equal(0, p.CloneOf));
            Assert.NotNull(g2.S.ShelvedRp); Assert.NotNull(g2.S.AwardLog); Assert.NotNull(g2.S.ShareWeeks); Assert.NotNull(g2.S.Deals);
            Assert.All(g2.S.Offers, o => { Assert.NotNull(o.History); Assert.Equal(o.Accepted ? o.CreatedWeek : -1, o.ClosedWeek); });
            for (int w = 0; w < 60; w++)
            {
                foreach (var o in g2.S.Offers.ToList()) if (!o.Accepted) g2.AcceptOffer(o.Id);
                g2.Tick();
            }
            Assert.Equal(60, Math.Min(60, g2.S.ShareWeeks.Count));
            Assert.True(g2.S.Week >= 100);
        }

        [Fact]
        public void NewFieldsDoNotChangeTheSimulation()
        {
            // a save made mid-game and reloaded plays on exactly as the original
            var a = OpeningTests.PlayGuided(7, 30);
            var b = Game.FromState(RoundTrip(a.S));
            for (int w = 0; w < 40; w++) { a.Tick(); b.Tick(); }
            Assert.Equal(a.S.Cash, b.S.Cash, 6);
            Assert.Equal(a.S.Products.Count, b.S.Products.Count);
        }
    }
}
