using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DeviceForge.Client.App;
using DeviceForge.Client.SetPieces;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// Whole years by finger, every choice of every event card, a killed app at every step, and the few things a test may
    /// prepare without a finger (a start year, money, a faster calendar, one event card). Everything prepared is written in
    /// the log as "PREPARED"; everything else is touches.
    /// </summary>
    public sealed partial class TouchDriver
    {
        // ---------------------------------------------------------------- prepared, not touched

        private void Prepared(string what) { Log("PREPARED " + what); }

        private IEnumerator Prepare(string[] a)
        {
            var shell = GameApp.I.Shell;
            switch (a.Length > 1 ? a[1] : "")
            {
                case "start":   // a company that opens in 2000, 2007 or 2016, without the lesson
                {
                    int year = int.Parse(a[2]);
                    Session.NewGame(new NewGameOptions { Seed = (ulong)(a.Length > 3 ? int.Parse(a[3]) : 7), StartYear = year, Tutorial = false, CompanyName = "Test & Co.", RunId = "touch-" + year });
                    Flows.Enter(shell);
                    Prepared("a company of " + year);
                    break;
                }
                case "year":   // lets a simple company play on by the rules alone, without screens, until January of that year
                {
                    int year = int.Parse(a[2]);
                    var g = Session.G;
                    Session.SetSpeed(0);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    int from = g.S.Week;
                    while (g.Year < year && !g.S.Bankrupt)
                    {
                        AutoWeek(g);
                        g.Tick();
                        if (clock.ElapsedMilliseconds > 40) { yield return null; clock.Restart(); }
                    }
                    Flows.ClearCards();
                    Session.SelectedDesignId = Session.SelectedProductId = -1;
                    Session.Changed();
                    shell.Show(ScreenId.Home);
                    shell.RefreshAll();
                    Prepared("the rules alone played " + (g.S.Week - from) + " weeks to " + year + ": " + State());
                    if (g.S.Bankrupt) Fail("the prepared company went under");
                    break;
                }
                case "money": Session.G.S.Cash = Math.Max(Session.G.S.Cash, F(a[2]) * 1e6); Session.Changed(); Prepared("$" + a[2] + "M in the bank"); break;
                case "points": Session.G.GainRp(F(a[2]), RpSource.Card); Session.Changed(); Prepared(a[2] + " points"); break;
                case "tired": foreach (var p in Session.G.Team()) p.Energy = Math.Min(p.Energy, F(a[2])); Session.Changed(); Prepared("a team with " + a[2] + " energy"); break;
                case "clock":   // how many times faster the calendar runs (the skip button keeps its own speed)
                {
                    float k = F(a[2]);
                    float[] real = { 0, 12f, 6f, 2.5f };
                    for (int i = 1; i < 4; i++) Session.SecondsPerWeek[i] = real[i] / k;
                    Prepared("a calendar " + a[2] + " times as fast");
                    break;
                }
                default: if (!Situation(a[1], a.Length > 2 ? a[2] : null)) Fail("unknown or not possible now: " + string.Join(" ", a)); break;
            }
            yield return Wait(0.6f);
        }

        /// <summary>A plain company by the rules alone: keeps selling, buys what it can, moves on. Only to reach a later year quickly.</summary>
        internal static void AutoWeek(Game g)
        {
            string why;
            // it does not have to earn its way: money, ideas and doors as a good company of that year has them
            int t = g.Year - Defs.StartYear;
            g.S.Cash = Math.Max(g.S.Cash, 4e6 * Math.Pow(1.27, t));
            g.GainRp(2 + 0.9 * t, RpSource.Card);
            int[] opens = { 2001, 2004, 2008, 2015 };
            if (g.S.Facility < 5 && g.Year >= opens[g.S.Facility - 1]) g.S.Life.Revenue = Math.Max(g.S.Life.Revenue, Defs.Facilities[g.S.Facility].OpensAt);
            if (g.EraEndDue) g.AnswerEraEnd(true);
            foreach (var d in g.S.Dilemmas.ToArray()) g.ChooseDilemma(d.Id, g.DefaultOption(d));
            foreach (var o in g.S.Offers.ToArray()) if (!o.Accepted) g.DeclineOffer(o.Id);
            if (g.S.ExpoInviteOpen) g.SkipExpo();
            foreach (var who in g.TalentsWaiting()) { var two = g.TalentChoices(who.Id); if (two.Length > 0) g.PickTalent(who.Id, two[0]); }
            if (g.MiniPickDue) { var m = g.MiniPickOptions(); if (m.Count > 0) g.PickMiniaturise(m[0]); }
            if (g.S.Week % 4 != 0) return;
            foreach (var p in g.AtTheDoor()) if (g.TeamSize < g.TeamCap) g.Hire(p.Id, out why);
            g.UpgradeFacility(out why);
            for (int i = 0; i < Lines.Count; i++)
            {
                var line = (LineId)i;
                if (g.S.Tech.Projects.Count < g.ProjectCap) { var team = g.SuggestTeam(line, 1); if (team.Count > 0) g.StartBreakthrough(line, team, out why); }
                if (g.S.Week % 12 == 0 && g.BestGen(line) > 0) g.BuyStep(line, g.S.Week % 24 == 0 ? StepKind.Leaner : StepKind.Stronger, out why);
            }
            Product newest = null; bool building = false;
            foreach (var p in g.S.Products.ToArray())
            {
                if (p.Owner >= 0) continue;
                newest = p;
                building |= p.LaunchWeek < 0;
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                {
                    g.OrderBatch(p.Id, 10000, false, out why);
                    g.CommitLaunch(p.Id, p.Design.PlannedPrice, 0, 4000, out why);
                }
                else if (g.OnSale(p) && p.Batches.Count == 0 && g.WeeksOfStock(p) < 8) g.OrderBatch(p.Id, Math.Max(5000, (int)(g.AvgUnits(p, 4) * 10 / 1000) * 1000), false, out why);
            }
            if (building || newest != null && g.S.Week - newest.LaunchWeek < 40) return;
            // the usual phone of the year when it knows enough for it, else its own last one with everything newer that fits
            var usual = g.TypicalPhone(Band.Mainstream);
            if (usual != null)
            {
                var d = usual.Clone();
                d.Id = g.S.NextId++; d.Owner = -1; d.Locked = false; d.PredecessorId = -1; d.Name = g.NextModelName();
                for (int i = 0; i < Lines.Count; i++) if (d.Gen((LineId)i) > g.BestGen((LineId)i)) g.SetGen(d, (LineId)i, g.BestGen((LineId)i), out why);
                g.Refresh(d);
                g.S.Designs.Add(d);
                if (g.StartPrototype(d.Id, null, out why) != null) return;
                g.S.Designs.Remove(d);
            }
            if (newest == null) return;
            bool existed;
            var next = g.StartSuccessor(newest, out existed);
            if (next == null) return;
            if (next.Input < (int)InputKind.Touch) g.SetShape(next, InputKind.Touch, out why);
            for (int i = 0; i < Lines.Count; i++)
            {
                int had = next.Gen((LineId)i);
                if (g.BestGen((LineId)i) <= had) continue;
                g.SetGen(next, (LineId)i, g.BestGen((LineId)i), out why);
                if (!g.Evaluate(next).Legal) g.SetGen(next, (LineId)i, had, out why);
            }
            if (g.BestGen(LineId.Camera) > 0 && !Bench.Has(next, PartKind.Camera)) Bench.AddPart(next, g.Tech(), PartKind.Camera);
            if (g.StartPrototype(next.Id, null, out why) == null) next.T += 1;   // a little more room, and again next month
        }

        // ---------------------------------------------------------------- a killed app

        private int _line, _firstLine;

        private string File_(string name) { return Path.Combine(_dir, name); }

        /// <summary>
        /// Ends the process as the system does, with no goodbye. suspended: the player had left the app first, which is how a phone
        /// kills one. shot.ps1 sees resume.txt, starts the game again in the same folder, and the script goes on at that line.
        /// </summary>
        private IEnumerator Die(int line, bool suspended)
        {
            File.WriteAllText(File_("resume.txt"), line.ToString());
            SaveCover();
            if (suspended)
            {
                SendMessage("OnApplicationFocus", false); SendMessage("OnApplicationPause", true);
                yield return Wait(0.3f);
            }
            Log("KILLED " + (suspended ? "in the background " : "in the foreground ") + State());
            System.Diagnostics.Process.GetCurrentProcess().Kill();
            yield return Wait(5);
            Fail("the player did not die");
        }

        // ---------------------------------------------------------------- every choice of every event card

        private IEnumerator EveryCard(string only)
        {
            var shell = GameApp.I.Shell;
            Session.SetSpeed(0);
            yield return ClearStage(30);
            string keep = JsonUtility.ToJson(Session.G.S);
            int cards = 0, choices = 0;
            foreach (DilemmaType type in Enum.GetValues(typeof(DilemmaType)))
            {
                if (only != null && !string.Equals(only, type.ToString(), StringComparison.OrdinalIgnoreCase)) continue;
                int n = 1;
                for (int i = 0; i < n; i++)
                {
                    Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
                    Session.SelectedDesignId = Session.SelectedProductId = -1;
                    Flows.ClearCards();
                    var d = Raise(type);
                    if (d == null) { Log("no card " + type + " in this company"); break; }
                    Session.Changed();
                    n = Session.G.DilemmaOptions(d).Count;
                    if (i == 0) { cards++; Prepared("the card " + type + " (" + n + " choices)"); }
                    if (!shell.ModalOpen) Flows.OpenDilemma?.Invoke(shell, d.Id);
                    yield return Wait(0.9f);
                    if (i == 0) yield return Shot("card_" + type);
                    int id = d.Id;
                    string what = type + ", choice " + (i + 1) + " of " + n;
                    yield return PressIt("card-choice-" + i);
                    if (!_ok) { Fail(what + ": can not be touched. " + State()); continue; }
                    yield return Wait(0.5f);
                    if (Here("card-decide")) yield return PressIt("card-decide");
                    yield return Wait(0.8f);
                    bool gone = true;
                    foreach (var x in Session.G.S.Dilemmas) gone &= x.Id != id;
                    Check(gone, what + (gone ? ": decided" : ": still open. " + State()));
                    if (gone) choices++;
                    yield return ClearStage(20);
                }
            }
            Session.G = Game.FromState(JsonUtility.FromJson<GameState>(keep));
            Session.SelectedDesignId = Session.SelectedProductId = -1;
            Session.Changed();
            shell.RefreshAll();
            Log("cards: " + cards + " kinds, " + choices + " choices made by finger");
        }

        /// <summary>One given event card now. Core has a door for it (Game.OpenCard); older cores only the private one.</summary>
        private static Dilemma Raise(DilemmaType type)
        {
            var g = Session.G;
            int before = g.S.Dilemmas.Count;
            var open = typeof(Game).GetMethod("OpenCard", new[] { typeof(DilemmaType) });
            if (open != null) open.Invoke(g, new object[] { type });
            if (g.S.Dilemmas.Count == before)
            {
                Product about = null;
                foreach (var p in g.S.Products)
                    if (p.Owner < 0 && (type == DilemmaType.CrunchRequest ? p.Stage == (int)ProductStage.Prototyping : g.OnSale(p))) about = p;
                var spawn = typeof(Game).GetMethod("Spawn", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(DilemmaType), typeof(int) }, null);
                if (about == null || spawn == null) return null;
                spawn.Invoke(g, new object[] { type, about.Id });
            }
            return g.S.Dilemmas.Count > before ? g.S.Dilemmas[g.S.Dilemmas.Count - 1] : null;
        }

        // ---------------------------------------------------------------- whole years

        /// <summary>One thing a company has to do now and then: when it is due (read from the game), and the touches that do it.</summary>
        private sealed class Chore
        {
            public string Name;
            public Func<Game, bool> Due;
            public Func<IEnumerator> Do;
            public int Every = 1;            // weeks before it is looked at again
            public int Next, Done, Missed, Row;
        }

        private List<Chore> _chores;
        private int _deals, _steps, _persons;

        private static Product Mine(Func<Product, bool> f)
        {
            var l = Session.G.S.Products;
            for (int i = l.Count - 1; i >= 0; i--) if (l[i].Owner < 0 && f(l[i])) return l[i];
            return null;
        }

        private static bool Boxes(Product p) { return p.Batches.Count > 0 || p.Stock > 0; }
        private static Product ToLaunch() { return Mine(p => p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted); }
        private static Product ToFill() { return Mine(p => p.Stage <= (int)ProductStage.Ready && p.LaunchCommitted && !Boxes(p)); }
        private static Product ToRestock() { var g = Session.G; return Mine(p => g.OnSale(p) && p.Stage == (int)ProductStage.OnSale && p.Batches.Count == 0 && g.WeeksOfStock(p) < 7 && g.S.Week - p.LaunchWeek < 110); }

        private List<Chore> Chores()
        {
            return new List<Chore>
            {
                new Chore { Name = "launch", Due = g => ToLaunch() != null, Do = Launch },
                new Chore { Name = "first boxes", Due = g => ToFill() != null, Do = () => Order(ToFill(), "product-order") },
                new Chore { Name = "restock", Due = g => ToRestock() != null, Do = () => Order(ToRestock(), "product-restock") },
                new Chore { Name = "deal", Due = g => g.OpenOffers() > 0, Do = Deal },
                new Chore { Name = "hire", Due = g => g.AtTheDoor().Count > 0 && g.TeamSize < g.TeamCap, Do = HireOne, Every = 6 },
                new Chore { Name = "move", Due = g => { string why; return g.S.Facility < 5 && g.S.Cash > Defs.Facilities[g.S.Facility].Cost * 1.3 && g.CanUpgradeFacility(out why); }, Do = Move, Every = 6 },
                new Chore { Name = "breakthrough", Due = g => BestBig(g) != null, Do = Invent, Every = 5 },
                new Chore { Name = "upgrade", Due = g => g.CanBuyCount() > 0, Do = Upgrade, Every = 7 },
                new Chore { Name = "next phone", Due = NextDue, Do = NextPhone, Every = 2 },
                new Chore { Name = "price", Due = g => Mine(p => p.Stage == (int)ProductStage.OnSale && g.S.Week - p.LaunchWeek > 30) != null, Do = Price, Every = 60 },
                new Chore { Name = "rest", Due = g => g.TeamSize > 0, Do = () => Person("job-rest"), Every = 70 },
                new Chore { Name = "course", Due = g => g.TeamSize > 0 && g.S.Cash > 2e6, Do = () => Person("job-course"), Every = 80 },
                new Chore { Name = "badge", Due = g => g.TeamSize > 1 && g.Badge(0) == null, Do = () => Person("badge-chief"), Every = 90 },
                new Chore { Name = "lab", Due = g => g.S.Cash > 6 * Defs.LabCost(g.S.LabLevel) && g.S.LabLevel < 2 * g.S.Facility + 2, Do = Lab, Every = 40 },
            };
        }

        private static bool NextDue(Game g)
        {
            int building = 0;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.LaunchWeek < 0) building++;
            if (building >= 1) return false;
            var last = Mine(p => p.LaunchWeek >= 0);
            return last == null || g.S.Week - last.LaunchWeek > 34;
        }

        /// <summary>The dearest breakthrough that can be started now and leaves most of the money.</summary>
        private static Upgrade BestBig(Game g)
        {
            if (g.S.Tech.Projects.Count >= g.ProjectCap) return null;
            Upgrade best = null;
            for (int i = 0; i < Lines.Count; i++)
            {
                var u = g.Big((LineId)i, null);
                if (u != null && u.CanBuy && u.Cash < g.S.Cash * 0.45 && (best == null || u.Rp > best.Rp)) best = u;
            }
            return best;
        }

        private IEnumerator Go(ScreenId id)
        {
            var shell = GameApp.I.Shell;
            if (shell.ModalOpen) yield return ClearStage(20);
            if (shell.Current != id) { yield return PressIt("rail-" + id); yield return Wait(0.35f); }
        }

        private IEnumerator OnProduct(Product p)
        {
            yield return Go(ScreenId.Products);
            if (p != null && Session.SelectedProductId != p.Id) { yield return PressIt("product-tile-" + p.Id); yield return Wait(0.3f); }
        }

        private IEnumerator Launch()
        {
            var p = ToLaunch();
            yield return OnProduct(p);
            yield return PressIt("product-launch");
            yield return Wait(0.6f);
            yield return PressIt("launch-commit");
            yield return Wait(0.5f);
        }

        private IEnumerator Order(Product p, string button)
        {
            yield return OnProduct(p);
            yield return PressIt(button);
            yield return Wait(0.6f);
            yield return PressIt("batch-" + (Session.G.S.Week / 7 % 3));
            yield return Wait(0.2f);
            yield return PressIt("order-commit");
            yield return Wait(0.4f);
            if (p != null && p.Batches.Count == 0 && Here("batch-0")) { yield return PressIt("batch-0"); yield return PressIt("order-commit"); yield return Wait(0.4f); }   // too dear: the small one
        }

        private IEnumerator Deal()
        {
            yield return Go(ScreenId.Offers);
            int how = _deals++ % 3;
            if (how == 0) yield return PressIt("deal-accept");
            else if (how == 1)
            {
                yield return PressIt("deal-ask"); yield return Wait(0.4f);
                yield return PressIt("deal-send"); yield return Wait(0.9f);
                if (Session.G.OpenOffers() > 0) { if (Here("deal-back")) yield return PressIt("deal-back"); yield return Wait(0.3f); yield return PressIt("deal-accept"); }
            }
            else yield return PressIt("deal-decline");
            yield return Wait(0.8f);
        }

        private IEnumerator HireOne()
        {
            yield return Go(ScreenId.Company);
            yield return PressIt("company-tab-door"); yield return Wait(0.4f);
            yield return PressIt("hire-" + (Session.G.S.Week % 3) + "|hire-0"); yield return Wait(0.5f);
        }

        private IEnumerator Move()
        {
            yield return Go(ScreenId.Company);
            yield return PressIt("company-tab-building"); yield return Wait(0.4f);
            int at = Session.G.S.Facility;
            yield return PressIt("build-upgrade"); yield return Wait(0.8f);
            if (Session.G.S.Facility == at && GameApp.I.Shell.ModalOpen) { yield return LeaveTop(); yield return Wait(0.8f); }   // "Are you sure?"
        }

        private IEnumerator Lab()
        {
            yield return Go(ScreenId.Company);
            yield return PressIt("company-tab-building"); yield return Wait(0.4f);
            yield return PressIt("lab-upgrade"); yield return Wait(0.5f);
        }

        private IEnumerator Invent()
        {
            var u = BestBig(Session.G);
            yield return Go(ScreenId.Research);
            yield return ClearStage(20);   // a first-time card may come up with the screen, over its buttons
            yield return PressIt("spec-" + u.Line); yield return Wait(0.6f);
            yield return PressIt("big-start"); yield return Wait(0.6f);
            yield return PressIt("res-start"); yield return Wait(0.6f);
        }

        private IEnumerator Upgrade()
        {
            // the two taps the game promises: the points tile, then a step
            yield return ClearStage(20);
            yield return PressIt("rp-tile"); yield return Wait(0.6f);
            string[] kinds = { "step-strong", "step-lean", "step-refine" };
            for (int i = 0; i < 3; i++)
            {
                if (Here("extra-1|extra-2|extra-3|extra-4|extra-5|extra-6|extra-7|extra-8|extra-9|extra-10|extra-11|extra-12|extra-13|extra-14|extra-15")) { for (int x = 1; x <= Lines.Extras.Length; x++) if (!Session.G.S.Tech.Extras.Contains(x) && Here("extra-" + x)) { yield return PressIt("extra-" + x); break; } }
                else { int k = _steps++; yield return PressIt(kinds[k % 2] + "|" + kinds[(k + 1) % 2] + "|" + kinds[2]); }
                yield return Wait(0.35f);
                if (Session.G.CanBuyCount() == 0) break;
            }
        }

        private IEnumerator NextPhone()
        {
            var g = Session.G;
            var last = Mine(p => p.LaunchWeek >= 0);
            Design draft = null;
            foreach (var d in g.S.Designs) if (d.Owner < 0 && !d.Locked) draft = d;
            // the bench may still show the phone that was built last (locked): the product's own button opens the draft
            var shown = g.DesignById(Session.SelectedDesignId);
            if (draft == null || shown == null || shown.Locked || shown.Owner >= 0)
            {
                yield return OnProduct(last);
                if (Here("product-next")) yield return PressIt("product-next");
                else { yield return PressIt("card-more"); yield return Wait(0.5f); yield return PressIt("more-next"); }
                yield return Wait(0.8f);
            }
            else yield return Go(ScreenId.Bench);
            foreach (var d in g.S.Designs) if (d.Owner < 0 && !d.Locked) draft = d;
            if (draft == null) yield break;
            yield return Wait(1.2f);
            if (GameApp.I.Shell.ModalOpen) yield return ClearStage(10);   // a first-time card
            // the newest of everything, by the one button for it
            yield return PressIt("bench-tab-specs"); yield return Wait(0.5f);
            if (Here("specs-newest")) { yield return PressIt("specs-newest"); yield return Wait(0.6f); }
            // no more keys, as soon as the company can: and later, once, a phone that folds
            var on = g.DesignById(Session.SelectedDesignId) ?? draft;
            int want = g.BestGen(LineId.Body) >= 9 && g.BestGen(LineId.Screen) >= 9 && Mine(p => p.Design.Input == 4) == null ? 4 : g.BestGen(LineId.Body) >= 6 && g.BestGen(LineId.Screen) >= 6 ? 3 : on.Input;
            if (want > on.Input)
            {
                yield return PressIt("bench-tab-body"); yield return Wait(0.5f);
                if (Here("shape-open")) { yield return PressIt("shape-open"); yield return Wait(0.5f); }
                yield return PressIt("shape-" + want); yield return Wait(1.6f);
                if (GameApp.I.Shell.ModalOpen) yield return ClearStage(10);
                Check(on.Input == want, "the phone has shape " + want + " now");
                yield return Shot("shape_" + want);
            }
            for (int i = 0; i < 5; i++)
            {
                yield return PressIt("bench-build"); yield return Wait(0.6f);
                if (Here("build-commit")) { yield return PressIt("build-commit"); yield return Wait(0.6f); }
                if (Mine(p => p.LaunchWeek < 0) != null) yield break;
                // the board is not allowed yet: pack it again, then more room, then a slower chip
                if (GameApp.I.Shell.ModalOpen) yield return ClearStage(10);
                if (i == 0) Log("the board can not be built yet: " + string.Join("; ", g.Evaluate(on).Issues.ConvertAll(x => x.Severity + " " + x.Text)));
                if (Here("bench-auto")) { yield return PressIt("bench-auto"); yield return Wait(0.6f); }
                yield return PressIt("bench-tab-body"); yield return Wait(0.4f);
                for (int k = 0; k < 3; k++) { yield return PressIt("body-thicker"); yield return Wait(0.15f); }
            }
        }

        private IEnumerator Price()
        {
            yield return OnProduct(Mine(p => p.Stage == (int)ProductStage.OnSale));
            yield return PressIt("product-price"); yield return Wait(0.6f);
            for (int i = 0; i < 3; i++) { yield return PressIt("price-stepper", 0.08f); yield return Wait(0.1f); }
            yield return PressIt("price-set"); yield return Wait(0.5f);
        }

        /// <summary>Somebody's card in the Lab, and one thing on it.</summary>
        private IEnumerator Person(string what)
        {
            var team = Session.G.Team();
            Person who = null;
            for (int i = 0; i < team.Count && who == null; i++) { var p = team[(++_persons) % team.Count]; if (p.Id != 0 && Session.G.HeldWeeks(p) == 0 && (what != "job-rest" || p.Energy < 90)) who = p; }
            if (who == null) { _ok = true; yield break; }
            yield return Go(ScreenId.Home);
            yield return PressIt("desk-" + who.Id); yield return Wait(0.6f);
            // somebody has news of their own (a talent, a first-time card): that first, then the person
            if (GameApp.I.Shell.ModalOpen && !Here(what) && !Here("person-more")) { yield return ClearStage(10); yield return PressIt("desk-" + who.Id); yield return Wait(0.6f); }
            if (!Here(what) && Here("person-more")) { yield return PressIt("person-more"); yield return Wait(0.4f); }
            yield return PressIt(what); yield return Wait(0.4f);
            bool did = _ok;
            if (what == "job-course" && Here("course-0|course-1|course-2")) { yield return PressIt("course-0|course-1|course-2"); yield return Wait(0.4f); }
            if (Here("person-close")) yield return PressIt("person-close");
            _ok = did;
            yield return Wait(0.3f);
        }

        /// <summary>
        /// Plays until January of a year with touches only: starts the clock, answers what comes up, and does the chores of a
        /// company. "rich" tops the bank up when money gets short, so that a clumsy player still sees every year.
        /// </summary>
        private IEnumerator Years(int year, bool rich)
        {
            var g = Session.G;
            var shell = GameApp.I.Shell;
            if (_chores == null) _chores = Chores();
            var started = new Dictionary<string, int>();
            foreach (var c in _chores) { started[c.Name] = c.Done; c.Next = 0; }
            int week = g.S.Week, from = week, begun = g.Year, stops = 0;
            float moved = Time.unscaledTime, start = moved;
            while (g.Year < year)
            {
                if (g != Session.G) { Fail("another company is open now: " + State()); yield break; }
                if (g.S.Bankrupt) { Fail("the company went under in " + g.Year); yield return Shot("bankrupt"); yield break; }
                if (g.S.Week != week) { week = g.S.Week; moved = Time.unscaledTime; }
                if (Time.unscaledTime - moved > 90)
                {
                    Fail("time stands still in week " + week + ": " + State()); yield return Shot("timestop");
                    if (++stops > 3) yield break;
                    moved = Time.unscaledTime;
                    yield return PressIt("rail-Home");
                }
                if (shell.ModalOpen) { yield return ClearStage(40); continue; }
                if (rich && g.S.Cash < 2e6 * g.S.Facility * g.S.Facility) { g.S.Cash += 8e6 * g.S.Facility * g.S.Facility; Session.Changed(); Prepared("a little more money in week " + week); }
                Chore due = null;
                foreach (var c in _chores) if (g.S.Week >= c.Next && c.Due(g)) { due = c; break; }
                if (due != null)
                {
                    if (Session.Speed > 0) { yield return PressIt("speed-play"); yield return Wait(0.1f); }
                    due.Next = g.S.Week + due.Every;
                    string before = Mark(g);
                    yield return due.Do();
                    yield return ClearStage(30);
                    if (Mark(g) != before) { due.Done++; due.Row = 0; }
                    else
                    {
                        due.Missed++;
                        due.Next = Math.Max(due.Next, g.S.Week + 3);
                        Log("chore without effect: " + due.Name + ", " + State());
                        if (++due.Row == 3) { Fail("three times in a row the touches for \"" + due.Name + "\" changed nothing in the game"); yield return Shot("chore_" + due.Name.Replace(' ', '_')); due.Next = g.S.Week + 26; due.Row = 0; }
                    }
                    continue;
                }
                if (Session.Speed == 0)
                {
                    int at = g.S.Week;
                    yield return PressIt("speed-skip|speed-play");
                    yield return Wait(0.25f);
                    if (Session.Speed == 0 && !shell.ModalOpen && g.S.Week == at) { Log("(the clock did not start) " + State()); yield return Wait(0.5f); }
                }
                yield return Wait(0.15f);
            }
            if (!shell.ModalOpen && Session.Speed > 0) yield return PressIt("speed-play");
            string done = "";
            foreach (var c in _chores) done += (done.Length > 0 ? ", " : "") + c.Name + " " + (c.Done - started[c.Name]) + (c.Missed > 0 ? " (" + c.Missed + " missed)" : "");
            Check(true, begun + " to " + year + " by finger: " + (g.S.Week - from) + " weeks in " + (Time.unscaledTime - start).ToString("0") + " s. " + done);
            yield return Shot("year_" + year);
        }

        /// <summary>What a chore is meant to change.</summary>
        private static string Mark(Game g)
        {
            var s = g.S;
            int batches = 0, committed = 0, steps = 0, jobs = 0;
            double prices = 0;
            foreach (var p in s.Products) if (p.Owner < 0) { batches += p.Batches.Count; if (p.LaunchCommitted) committed++; prices += p.Price; }
            for (int i = 0; i < s.Tech.Strong.Length; i++) steps += s.Tech.Strong[i] + s.Tech.Lean[i] + s.Tech.Refine[i];
            foreach (var p in g.Team()) jobs = jobs * 7 + p.Job + 10 * p.Badge;
            return s.Products.Count + "," + batches + "," + committed + "," + prices.ToString("0") + "," + steps + "," + s.Tech.Extras.Count + "," + s.Tech.Projects.Count + "," + g.TeamSize + "," + jobs + "," + s.Facility + "," + s.LabLevel + "," + g.OpenOffers() + "," + s.Deals.Count;
        }

        /// <summary>Fails for every chore that never once worked in this run.</summary>
        private void CheckChores(string names)
        {
            foreach (var one in names.Split(','))
            {
                string n = one.Trim().Replace('_', ' ');
                var c = _chores != null ? _chores.Find(x => x.Name == n) : null;
                Check(c != null && c.Done > 0, "done by finger: " + n + (c != null ? " " + c.Done + " times" : ""));
            }
        }
    }
}
