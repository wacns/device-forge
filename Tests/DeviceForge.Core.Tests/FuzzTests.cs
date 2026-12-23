using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace DeviceForge.Core.Tests
{
    /// <summary>
    /// Companies run by a careless thumb: any verb at any time, with good and bad arguments. Whatever is tapped, the company stays
    /// in one piece, what a card promised is what happens, and a game that was saved and opened goes on exactly like one that was not.
    /// SOLDERLINE_FUZZ=200 plays more games.
    /// </summary>
    public class FuzzTests
    {
        private readonly ITestOutputHelper _out;
        public FuzzTests(ITestOutputHelper o) { _out = o; }

        private static int Games { get { int n; return int.TryParse(Environment.GetEnvironmentVariable("SOLDERLINE_FUZZ"), out n) ? n : 4; } }
        private static string Json(Game g) { return JsonSerializer.Serialize(g.S, CoreFeatureTests.JsonFields); }

        [Theory]
        [InlineData(2000, false)]
        [InlineData(2000, true)]
        [InlineData(2007, false)]
        [InlineData(2016, false)]
        public void AnyTapAtAnyTimeKeepsTheCompanyWhole(int start, bool lesson)
        {
            var done = new Dictionary<string, int>();
            for (int n = 0; n < Games; n++)
            {
                int seed = 1000 + n;
                var log = new List<string>();
                try { Play(start, lesson, seed, Games > 4 && n % 5 == 0 ? 1000 : 260, log); }
                catch (Exception e) { throw new Exception("start " + start + " seed " + seed + "\n" + string.Join("\n", log.Skip(Math.Max(0, log.Count - 25))) + "\n" + e.Message, e); }
                foreach (var l in log) { string k = l.Contains(": ") ? l.Substring(l.IndexOf(": ") + 2).Split(' ')[0] + (l.Contains(" True") ? " True" : "") : l; int c; done.TryGetValue(k, out c); done[k] = c + 1; }
            }
            _out.WriteLine(string.Join(", ", done.OrderByDescending(x => x.Value).Select(x => x.Key + " " + x.Value)));
        }

        private void Play(int start, bool lesson, int seed, int weeks, List<string> log)
        {
            var r = new Random(seed);
            var g = Game.NewGame(new NewGameOptions { Seed = (ulong)seed, Tutorial = lesson, StartYear = start });
            if (r.Next(2) == 0) g.S.Cash += 2e8;                   // a rich one sees more of the game
            for (int w = 0; w < weeks; w++)
            {
                int taps = r.Next(6);
                for (int i = 0; i < taps; i++) { log.Add(g.S.Week + ": " + Tap(g, r)); Whole(g); }
                if (r.Next(12) == 0)
                {
                    log.Add("save and open");
                    var h = RepairTests.Reload(g, r.Next(2) == 0);
                    Assert.Equal(Json(g), Json(h));
                    g.Tick(); h.Tick();
                    Assert.Equal(Json(g), Json(h));
                    g = h;
                }
                else g.Tick();
                Whole(g);
                if (g.S.Bankrupt) return;
                if (g.EraEndDue && r.Next(3) == 0) g.AnswerEraEnd(true);
            }
        }

        private static T Any<T>(Random r, IList<T> l) { return l.Count == 0 ? default(T) : l[r.Next(l.Count)]; }

        private static List<int> Hands(Game g, Random r)
        {
            var l = new List<int>();
            for (int i = r.Next(5); i > 0; i--) l.Add(r.Next(15) == 0 ? 99 : Any(r, g.Team()).Id);
            return r.Next(4) == 0 ? l : l.Distinct().ToList();
        }

        private string Tap(Game g, Random r)
        {
            string e = null, what;
            var line = (LineId)r.Next(9);
            var p = Any(r, r.Next(10) == 0 ? g.S.People.All : g.Team());
            var open = g.S.Designs.Where(d => !d.Locked).ToList();
            var mine = g.S.Products.Where(x => x.Owner < 0).ToList();
            var design = Any(r, open); var phone = Any(r, mine);
            switch (r.Next(30))
            {
                case 0: case 1: case 2:
                {
                    var job = (Job)r.Next(5);
                    int target = job == Job.Course ? r.Next(-1, 4) : -1;
                    var v = g.PreviewJob(p.Id, job, target);
                    bool here = p.Here, ok = g.SetJob(p.Id, job, target, out e);
                    what = p.Name + " to " + job + " " + ok + " " + e;
                    if (ok && here && job != Job.Course) Near(v.RpAfter, g.RpPerWeek());
                    if (ok && job == Job.Rest) Assert.Equal(v.WeeksAfter, p.Until - g.S.Week);
                    if (ok && job == Job.Breakthrough) Assert.Equal(v.WeeksAfter, g.WeeksLeft(g.S.Tech.Projects.Single(x => x.People.Contains(p.Id))));
                    if (!ok) Assert.False(string.IsNullOrEmpty(e));
                    break;
                }
                case 3: case 4: case 5:
                {
                    var u = Any(r, g.Upgrades(line, r.Next(2) == 0 ? design : null).Where(x => !x.Big).ToList());
                    if (u == null) { what = "nothing small on " + line; break; }
                    double rp = g.Rp;
                    bool ok = g.BuyStep(line, u.Kind, out e);
                    what = u.Key + " " + ok + " " + e;
                    Assert.Equal(u.CanBuy, ok); Near(ok ? rp - u.Rp : rp, g.Rp);
                    break;
                }
                case 6: case 7:
                {
                    var hands = r.Next(3) == 0 ? Hands(g, r) : g.SuggestTeam(line, 1 + r.Next(3));
                    int weeks = g.WeeksFor(line, hands); var u = g.Big(line, null); double rp = g.Rp, cash = g.S.Cash;
                    bool ok = g.StartBreakthrough(line, hands, out e);
                    what = "invent " + line + " " + ok + " " + e;
                    if (ok) { Assert.Equal(weeks, g.WeeksLeft(g.S.Tech.Projects.Last())); Near(rp - u.Rp, g.Rp); Near(cash - u.Cash, g.S.Cash); }
                    else { Assert.Equal(rp, g.Rp); Assert.Equal(cash, g.S.Cash); }
                    break;
                }
                case 8:
                {
                    var pr = Any(r, g.S.Tech.Projects);
                    if (pr == null) { what = "no project"; break; }
                    if (r.Next(3) == 0) { g.CancelBreakthrough(pr.Id); what = "cancel"; } else what = "team " + g.SetProjectTeam(pr.Id, Hands(g, r), out e) + " " + e;
                    break;
                }
                case 9: { var x = Any(r, g.ExtraOffers(design)); what = x == null ? "no extra" : x.Key + " " + g.BuyExtra(x.Extra, out e) + " " + e; break; }
                case 10: { var at = Any(r, g.AtTheDoor()); what = at == null ? "nobody" : "hire " + at.Name + " " + g.Hire(at.Id, out e) + " " + e; break; }
                case 11: what = r.Next(4) == 0 ? "goodbye " + p.Name + " " + g.LetGo(p.Id, out e) + " " + e : "badge " + Badge(g, p, r.Next(-1, 2)); break;
                case 12: { var t = Any(r, g.TalentsWaiting()); what = t == null ? "no talent" : "talent " + g.PickTalent(t.Id, Any(r, g.TalentChoices(t.Id))); break; }
                case 13: what = "rest " + (g.RestQuestion == null); g.AnswerFirstRest(r.Next(2) == 0); g.SetAutoRest(p.Id, r.Next(3) > 0); break;
                case 14: case 15:
                {
                    if (design == null) { g.NewDesign(); what = "new design"; break; }
                    var hands = r.Next(2) == 0 ? g.SuggestBuilders() : Hands(g, r);
                    var v = g.PreviewBuild(design, hands);
                    var made = g.StartPrototype(design.Id, hands, out e);
                    what = "build " + design.Name + " " + (made != null) + " " + e;
                    if (made != null) { Assert.Equal(v.WeeksAfter, made.ReadyWeek - g.S.Week); Near(v.RpAfter, g.RpPerWeek()); Assert.Null(made.Review); }
                    break;
                }
                case 16: { if (design == null) { what = "-"; break; } int gen = r.Next(-1, g.BestGen(line) + 2); what = "gen " + line + gen + " " + g.SetGen(design, line, gen, out e) + " " + e; break; }
                case 17:
                {
                    if (design == null) { what = "-"; break; }
                    var s = (InputKind)r.Next(5); bool ok = g.SetShape(design, s, out e);
                    what = "shape " + s + " " + ok + " " + e;
                    break;
                }
                case 18: if (design != null) g.UpgradeToCurrent(design); what = "newest"; break;
                case 19:
                {
                    if (design == null) { what = "-"; break; }
                    var k = (PartKind)r.Next(5, Defs.Parts.Length);
                    what = "part " + k + " " + (Bench.PartRule(k, design) == null && !Bench.Has(design, k) && Bench.FitPart(design, g.Tech(), k)) + " " + g.FitExtra(design, r.Next(2) == 0 ? 5 : 10, r.Next(2) == 0, out e);
                    break;
                }
                case 20: case 21: what = phone == null ? "-" : "order " + g.OrderBatch(phone.Id, 1000 * r.Next(0, 60), r.Next(4) == 0, out e) + " " + e; break;
                case 22: case 23: what = phone == null ? "-" : "launch " + g.CommitLaunch(phone.Id, r.Next(0, 700), r.Next(-1, 6), r.Next(0, 20000), out e) + " " + e; break;
                case 24: if (phone != null) { if (r.Next(4) == 0) g.Discontinue(phone.Id); else g.SetPrice(phone.Id, r.Next(-5, 700)); } what = "price or stop"; break;
                case 25:
                {
                    var o = Any(r, g.S.Offers); if (o == null) { what = "no offer"; break; }
                    if (r.Next(3) == 0) g.DeclineOffer(o.Id); else if (r.Next(2) == 0) g.AcceptOffer(o.Id); else g.Ask(o.Id, o.Opening * (0.9 + r.NextDouble()));
                    what = "deal"; break;
                }
                case 26: { var d = Any(r, g.S.Dilemmas); what = d == null ? "no card" : "card " + (DilemmaType)d.Type + " " + g.ChooseDilemma(d.Id, r.Next(-1, 4)); break; }
                case 27: what = "building " + (r.Next(5) == 0 ? g.SellFacility() : g.UpgradeFacility(out e)) + " lab " + g.BuyLabLevel(out e); break;
                case 28:
                    if (r.Next(3) == 0 && design != null) { g.DeleteDesign(design.Id); what = "delete"; }
                    else if (phone != null) { bool was; if (r.Next(2) == 0) g.CheaperSister(phone.Id); else g.StartSuccessor(phone, out was); what = "follow"; }
                    else what = "-";
                    break;
                default:
                    if (g.MiniPickDue) g.PickMiniaturise(Any(r, g.MiniPickOptions()));
                    if (r.Next(4) == 0) g.TakeLoan(r.Next(Defs.Loans.Length), out e); else g.RepayLoan(0);
                    g.PinGoal(Any(r, new[] { "", null, "step:Battery:0", "big:Chip", "extra:3", "nonsense" }));
                    what = "money and pins";
                    break;
            }
            return what;
        }

        private static string Badge(Game g, Person p, int badge) { g.SetBadge(p.Id, badge); return p.Name + " " + badge; }

        private static void Whole(Game g)
        {
            var s = g.S;
            Assert.True(Finite(s.Cash) && Finite(g.Rp) && g.Rp >= 0 && Finite(g.NetWorth()));
            // ---- people: one job each, and both sides of a job agree
            Assert.Equal(0, g.Founder.Id); Assert.True(g.Founder.Here);
            Assert.Equal(s.People.All.Count, s.People.All.Select(p => p.Id).Distinct().Count());
            foreach (var p in s.People.All)
            {
                Assert.InRange(p.Energy, 0, 100); Assert.All(p.Skill, k => Assert.InRange(k, 1, 10));
                var on = s.Tech.Projects.Where(x => x.People.Contains(p.Id)).ToList();
                if (!p.Here) { Assert.Empty(on); Assert.Equal(-1, p.Badge); continue; }
                if (p.Job == (int)Job.Breakthrough) Assert.Equal(p.Target, Assert.Single(on).Id); else Assert.Empty(on);
                if (p.Job == (int)Job.Rest || p.Job == (int)Job.Course) Assert.True(p.Until >= s.Week, p.Name + " should be back");
                Assert.True(p.PayFactor >= 1);
            }
            Assert.All(s.Tech.Projects, x => { Assert.InRange(x.People.Count, 0, 3); Assert.Equal(x.People.Count, x.People.Distinct().Count()); Assert.Equal(g.BestGen((LineId)x.Line) + 1, x.Gen); });
            Assert.Equal(s.Tech.Projects.Count, s.Tech.Projects.Select(x => x.Line).Distinct().Count());
            Assert.True(s.People.All.Count(p => p.Here && p.Badge == 0) <= 1 && s.People.All.Count(p => p.Here && p.Badge == 1) <= 1);
            Assert.All(g.TalentsWaiting(), p => { var two = g.TalentChoices(p.Id); Assert.Equal(2, two.Distinct().Count()); });
            // ---- technology
            for (int i = 0; i < Lines.Count; i++) Assert.InRange(s.Tech.Gen[i], i == (int)LineId.Camera ? 0 : 1, Lines.All[i].Gens);
            Assert.All(s.Tech.Strong, k => Assert.InRange(k, 0, 2)); Assert.All(s.Tech.Lean, k => Assert.InRange(k, 0, 2)); Assert.All(s.Tech.Refine, k => Assert.InRange(k, 0, 4));
            // ---- phones
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0) continue;
                Assert.True(p.Stock >= 0 && p.BulkReserved >= 0 && p.Price > 0 && Finite(p.Reff) && Finite(p.A), p.Name);
                Assert.Equal(p.LaunchWeek >= 0, p.Review != null);
                if (p.Review != null) Assert.InRange(p.Review.R, 1, 10);
                if (p.Stage == (int)ProductStage.Discontinued) { Assert.Equal(0, p.Stock); Assert.Empty(p.Batches); }
            }
            foreach (var d in s.Designs.Where(x => !x.Locked))
            {
                foreach (var row in g.SpecSheet(d, g.BeforeOf(d))) { Assert.False(row.Name.Length == 0 || row.Picture == null); Assert.True(Finite(row.Cost) && Finite(row.Heat)); }
                break;
            }
            Assert.True(s.Life.Offers <= s.Life.Revenue + 1e-3);
            g.NextGoal(); g.CanBuyCount(); g.Summary(); g.SuccessorDue(); g.Tutorial();
        }

        private static void Near(double a, double b) { Assert.True(Math.Abs(a - b) <= 1e-9 * Math.Max(1000, Math.Abs(a)), a + " is not " + b); }
        private static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
    }
}
