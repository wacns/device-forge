using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>Advances the game by one week. Events raised this week are in <see cref="Events"/> (cleared at the start).</summary>
        public void Tick()
        {
            Events.Clear();
            if (S.Bankrupt || S.EraEnd == EraEndState.Closed) return;
            // Week0 is not cleared here: spending booked by verbs since the last tick (research, tooling,
            // launches, lab levels, facility moves) belongs to this week's ledger. Finance() folds it in.
            _carry.Clear(); AddTo(_carry, S.Week0);

            WeeklyCosts();
            PeopleWeek();
            ResearchWeek();
            Prototypes();
            Deliveries();
            RivalReleases();
            Sales();
            RivalReactions();
            BulkDeliveries();
            Offers();
            Dilemmas();
            Calendar();
            Finance();
            TutorialTick();

            S.Week++;
            KeepEraResult();
            SaveRng();
        }

        // ---------------------------------------------------------------- costs

        public double WeeklyPayroll()
        {
            double infl = Math.Pow(1.03, Year - Defs.StartYear);
            double eng = S.Engineers * Defs.EngineerSalary * (1 + 0.12 * (S.Skill - 4)) * infl;
            double leads = 0;
            foreach (var l in S.Leads) leads += Defs.LeadSalaryBase + Defs.LeadSalaryPerSkill * l.Skill;
            return Defs.FounderSalary + eng + leads;
        }

        private void WeeklyCosts()
        {
            double pay = WeeklyPayroll();
            S.Cash -= pay; S.Week0.Payroll += pay;
            double fac = Facility.WeeklyCost;
            S.Cash -= fac; S.Week0.Facilities += fac;
            for (int i = S.Loans.Count - 1; i >= 0; i--)
            {
                var l = S.Loans[i];
                double interest = l.Principal * Defs.Loans[l.Def].Rate / 52;
                double principal = Math.Min(l.Principal, l.Payment - interest);
                S.Cash -= interest + principal;
                S.Week0.Interest += interest;
                l.Principal -= principal;
                if (--l.WeeksLeft <= 0 || l.Principal <= 0.5) S.Loans.RemoveAt(i);
            }
            if (S.Cash < 0)
            {
                double od = -S.Cash * Defs.OverdraftRate / 52;
                S.Cash -= od; S.Week0.Interest += od;
            }
            // morale drift and crunch
            if (S.CrunchWeeks > 0) S.CrunchWeeks--;
            S.Morale += 0.01 * (1.0 - S.Morale);
        }

        // ---------------------------------------------------------------- research (§6.2, §6.4)

        /// <summary>The morale crunch takes off research while it lasts (§6.4), halved with a Night Owl lead.</summary>
        public double CrunchRpMorale { get { return HasTrait("Night Owl") ? 0.05 : 0.1; } }

        public double RpPerWeek()
        {
            int heads = S.Engineers + 1;
            return Defs.RpPerWeek(heads, S.Skill, S.Morale - (S.CrunchWeeks > 0 ? CrunchRpMorale : 0), S.LabLevel, LeadIn(0) != null);
        }

        private void Research()
        {
            double pool = RpPerWeek() + S.RpPool;
            S.RpPool = 0;
            var active = new List<Bay>();
            foreach (var b in S.Bays) if (b.Track >= 0) active.Add(b);
            if (active.Count == 0) return;   // RP with no active bay is lost
            // gifts of research (cards) go straight into the first project, and wait when there is none
            if (S.RpBank > 0)
            {
                double room = Defs.Tier((TrackId)active[0].Track, active[0].Tier).Rp - active[0].RpDone, give = Math.Min(S.RpBank, Math.Max(0, room));
                active[0].RpDone += give; S.RpBank -= give;
            }
            double[] weights = { 0.2, 0.3, 0.5 };
            // up to three passes so excess from capped bays spills to the others
            for (int pass = 0; pass < 3 && pool > 1e-9; pass++)
            {
                double wsum = 0;
                var open = new List<Bay>();
                foreach (var b in active)
                {
                    var td = Defs.Tier((TrackId)b.Track, b.Tier);
                    double cap = td.Rp / 3.0;
                    if (b.RpDone < td.Rp && b.WeekRp < cap) { open.Add(b); wsum += weights[b.Priority]; }
                }
                if (open.Count == 0) break;
                double spent = 0;
                foreach (var b in open)
                {
                    var td = Defs.Tier((TrackId)b.Track, b.Tier);
                    double share = pool * weights[b.Priority] / wsum;
                    double room = Math.Min(td.Rp / 3.0 - b.WeekRp, td.Rp - b.RpDone);
                    double take = Math.Min(share, room);
                    b.RpDone += take; b.WeekRp += take; spent += take;
                }
                pool -= spent;
            }
            foreach (var b in active)
            {
                b.WeekRp = 0;
                var td = Defs.Tier((TrackId)b.Track, b.Tier);
                if (b.RpDone >= td.Rp - 1e-6) CompleteResearch(b);
            }
        }

        private void CompleteResearch(Bay b)
        {
            var t = (TrackId)b.Track;
            var td = Defs.Tier(t, b.Tier);
            S.Tiers[(int)t] = Math.Max(S.Tiers[(int)t], b.Tier);
            b.Track = -1; b.RpDone = 0; b.CashPaid = 0;
            Ticker("Research done: " + Defs.Track(t).Name + " " + td.Name + ". " + td.Effect, 2);
            Emit(EventKind.ResearchDone, Defs.Track(t).Name + " " + td.Name + " is ready: " + td.Effect, -1, (int)t * 16 + td.Tier);
            if (t == TrackId.Assembly && (td.Tier == 2 || td.Tier == 4)) S.Flags |= FlagMiniPickDue;
        }

        public const int FlagMiniPickDue = 1 << 0;

        // ---------------------------------------------------------------- prototypes and production

        private void Prototypes()
        {
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.Stage != (int)ProductStage.Prototyping) continue;
                if (S.Week >= p.ReadyWeek)
                {
                    p.Stage = (int)ProductStage.Ready;
                    Ticker("Prototype ready: the " + p.Name + " powers on", 2);
                    Emit(EventKind.PrototypeReady, "The " + p.Name + " prototype is ready", p.Id);
                }
            }
        }

        private void Deliveries()
        {
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0) continue;
                for (int i = p.Batches.Count - 1; i >= 0; i--)
                {
                    var b = p.Batches[i];
                    if (S.Week < b.ArrivalWeek) continue;
                    S.Cash -= b.Remaining;
                    S.Week0.Other += 0;   // inventory, not an expense: the full batch is on the ledger as COGS when sold
                    p.Stock += b.Units;
                    p.Batches.RemoveAt(i);
                    Emit(EventKind.BatchDelivered, Units(b.Units) + " " + p.Name + " units delivered", p.Id);
                }
                if (p.LaunchCommitted && p.Stage == (int)ProductStage.Ready && p.Stock > 0) GoOnSale(p);
            }
        }

        private void GoOnSale(Product p)
        {
            var b = Evaluate(p.Design);
            p.Review = Rating.Compute(RatingInputFor(p.Design, b, p.Price, p.Id, -1));
            S.Flags &= ~FlagScandal;
            p.Review.Week = S.Week;
            p.Review.EstMid = p.EstMid; p.Review.EstWidth = p.EstWidth;
            Array.Copy(b.Axis, p.Axis, 5);
            p.Band = (int)Market.BandOf(p.Price, Year);
            p.Stage = (int)ProductStage.OnSale;
            p.LaunchWeek = S.Week;
            p.Reff = p.Review.R;
            p.A = Math.Max(p.A, 0.5 * S.Brand[p.Band]);
            S.Launches++;
            S.Loyalty[p.Band] = Rating.Clamp(S.Loyalty[p.Band] + 0.02 * (p.Review.R - 6.5), 0, 0.5);
            MarkWorldShipped(p.Design, true);
            S.RpPool += 10;   // launch field data
            Ticker("LAUNCH: the " + p.Name + " is on sale at " + Money(p.Price) + ". Reviews: " + p.Review.R.ToString("0.0"), 2);
            Emit(EventKind.Launched, "The " + p.Name + " is on sale", p.Id);
            AnswerLaunch(p);
            OpenWindow(p);
        }

        // ---------------------------------------------------------------- finance (§11.3)

        public double OverdraftFloor { get { return -Math.Max(Defs.OverdraftFloorMin, 12 * S.ExpenseAvg); } }
        public bool BelowFloor { get { return S.Cash < OverdraftFloor; } }

        private readonly Ledger _carry = new Ledger();
        private static void AddTo(Ledger a, Ledger b) { Add(a, b); }

        private void Finance()
        {
            // running costs only: one-off spending booked between ticks does not move the overdraft floor
            var w = S.Week0;
            double exp = (w.Payroll - _carry.Payroll) + (w.Facilities - _carry.Facilities) + (w.Marketing - _carry.Marketing) + (w.Interest - _carry.Interest) + (w.Other - _carry.Other);
            S.ExpenseAvg = S.ExpenseAvg <= 0 ? exp : S.ExpenseAvg + (exp - S.ExpenseAvg) / 12.0;
            Add(S.Year0, S.Week0);
            Add(S.Life, S.Week0);
            S.RevenueWeeks.Add(S.Week0.Revenue);
            if (S.LastWeek == null) S.LastWeek = new Ledger();
            S.LastWeek.Clear(); AddTo(S.LastWeek, S.Week0);
            S.Week0.Clear();
            if (S.RevenueWeeks.Count > 52) S.RevenueWeeks.RemoveAt(0);
            S.CashHistory.Add(S.Cash);
            if (S.CashHistory.Count > 520) S.CashHistory.RemoveAt(0);

            if (BelowFloor && !GentleStart)
            {
                if (S.InsolvencyStart < 0)
                {
                    S.InsolvencyStart = S.Week;
                    Emit(EventKind.Insolvency, "Cash is below the overdraft floor. You have " + Defs.InsolvencyWeeks + " weeks to recover: restructure, borrow or take an investor.");
                    SpawnBridgeInvestor();
                }
                else if (S.Week - S.InsolvencyStart >= Defs.InsolvencyWeeks)
                {
                    S.Bankrupt = true;
                    Ticker(S.CompanyName + " has gone bankrupt", 3);
                    Emit(EventKind.Bankrupt, "Bankrupt. The creditors take the lab.");
                }
            }
            else
            {
                if (S.InsolvencyStart >= 0) Ticker("Back above the overdraft floor", 2);
                S.InsolvencyStart = -1;
                if (S.Cash < OverdraftFloor * 0.5 && (S.Flags & FlagOverdraftWarned) == 0)
                {
                    S.Flags |= FlagOverdraftWarned;
                    Emit(EventKind.OverdraftWarning, "Cash is past half the overdraft floor (" + Money(OverdraftFloor) + ").");
                }
                if (S.Cash > 0) S.Flags &= ~FlagOverdraftWarned;
            }
        }

        public const int FlagOverdraftWarned = 1 << 1;

        private static void Add(Ledger a, Ledger w)
        {
            a.Revenue += w.Revenue; a.Cogs += w.Cogs; a.Payroll += w.Payroll; a.Research += w.Research; a.Marketing += w.Marketing;
            a.Facilities += w.Facilities; a.Tooling += w.Tooling; a.Interest += w.Interest; a.Offers += w.Offers; a.Other += w.Other;
        }

        public double TrailingRevenue()
        {
            double s = 0;
            foreach (var r in S.RevenueWeeks) s += r;
            return s;
        }

        // ---------------------------------------------------------------- calendar: Expo, awards, year end, candidates

        private void Calendar()
        {
            int w = WeekOfYear;
            if (w == 36)
            {
                S.ExpoStand = -1;
                S.ExpoInviteOpen = true;
                Emit(EventKind.ExpoInvite, "The Pocket Expo " + Year + " invites you to take a stand (decide by week 39).");
            }
            if (w == 40)
            {
                S.ExpoInviteOpen = false;
                if (S.ExpoStand >= 0)
                {
                    double boost = S.ExpoStand == 0 ? 0.03 : 0.08;
                    foreach (var p in S.Products) if (p.Owner < 0 && OnSale(p)) p.A = Math.Min(1, p.A + boost);
                    Ticker("Your stand at the Pocket Expo draws a crowd (+" + (boost * 100).ToString("0") + " awareness)", 2);
                }
                foreach (var p in S.Products) if (p.Owner >= 0 && OnSale(p)) p.A = Math.Min(1, p.A + 0.03);
            }
            if (w == 51) Awards();
            if (w == 52)
            {
                YearEnd();
                if (Year == FirstEraEnd && S.EraEnd == EraEndState.NotYet)
                {
                    S.EraEnd = EraEndState.Due;
                    Emit(EventKind.EraEnd, "The garage years are over");
                }
            }
            if (S.Week >= S.CandidatesRefresh)
            {
                RefreshCandidates();
                S.CandidatesRefresh = S.Week + 13;
                Emit(EventKind.CandidatesRefreshed, "New lead candidates are available");
            }
            // facility unlocks
            if (S.Facility == 1 && S.Life.Revenue >= 1_000_000 && (S.Flags & FlagWorkshopTold) == 0)
            {
                S.Flags |= FlagWorkshopTold;
                Emit(EventKind.FacilityUnlocked, "You can move into a Workshop: 2 research bays, Expo booth launches and more staff.");
            }
        }

        public const int FlagWorkshopTold = 1 << 2;

        public sealed class AwardResult
        {
            public string Award;
            public Product Winner;
            public List<Product> Nominees = new List<Product>();
            public string Why = "";
        }

        public readonly List<AwardResult> LastAwards = new List<AwardResult>();

        private void Awards()
        {
            LastAwards.Clear();
            var pool = new List<Product>();
            foreach (var p in S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0 || Market.YearOf(p.LaunchWeek) != Year) continue;
                if (p.Owner < 0 && S.ExpoStand < 0) continue;   // only stand holders' devices are eligible
                pool.Add(p);
            }
            if (pool.Count == 0) return;
            AwardBy("Device of the Year", pool, p => p.Review.R, null);
            AwardBy("Best Value", pool, p => p.Review.V, null);
            AwardBy("Design", pool, p => p.Review.R_k[(int)Axis.Build], p => p.Review.R >= 7);
            AwardBy("Innovator", pool, p => p.Review.FirstEver + p.Review.NewTier + p.Review.R / 100, null);
            var report = new List<string>();
            foreach (var a in LastAwards)
            {
                bool mine = a.Winner.Owner < 0;
                report.Add(a.Award + ": " + OwnerName(a.Winner.Owner) + " " + a.Winner.Name);
                if (mine)
                {
                    S.Brand[a.Winner.Band] = Math.Min(1, S.Brand[a.Winner.Band] + 0.05);
                    S.Loyalty[a.Winner.Band] = Math.Min(0.5, S.Loyalty[a.Winner.Band] + 0.03);
                    S.Trophies.Add(a.Award + " " + Year + ": " + a.Winner.Name);
                    Ticker("TROPHY: your " + a.Winner.Name + " wins " + a.Award + " " + Year, 2);
                }
                else Ticker(OwnerName(a.Winner.Owner) + "'s " + a.Winner.Name + " wins " + a.Award + " " + Year + ". " + a.Why, 1, a.Winner.Owner);
            }
            Emit(EventKind.ExpoAwards, "Pocket Expo awards " + Year + ": " + string.Join("; ", report));
        }

        private void AwardBy(string name, List<Product> pool, Func<Product, double> score, Func<Product, bool> eligible)
        {
            var list = new List<Product>();
            foreach (var p in pool) if (eligible == null || eligible(p)) list.Add(p);
            if (list.Count == 0) return;
            list.Sort((a, b) => score(b).CompareTo(score(a)));
            var res = new AwardResult { Award = name, Winner = list[0] };
            for (int i = 0; i < Math.Min(3, list.Count); i++) res.Nominees.Add(list[i]);
            Product bestMine = null;
            foreach (var p in list) if (p.Owner < 0) { bestMine = p; break; }
            if (bestMine != null && bestMine != list[0])
                res.Why = "Your " + bestMine.Name + " was " + bestMine.Review.R.ToString("0.0") + " against " + list[0].Review.R.ToString("0.0") + ".";
            LastAwards.Add(res);
            var ids = new int[res.Nominees.Count];
            for (int i = 0; i < ids.Length; i++) ids[i] = res.Nominees[i].Id;
            S.AwardLog.Add(new AwardRecord { Year = Year, Award = name, WinnerId = res.Winner.Id, Nominees = ids, Why = res.Why });
        }

        /// <summary>
        /// Rebuilds <see cref="LastAwards"/> from the saved award log after a load: the awards of the
        /// most recent ceremony (week 51), until the next one replaces them.
        /// </summary>
        private void RebuildLastAwards()
        {
            LastAwards.Clear();
            int year = WeekOfYear > 51 ? Year : Year - 1;
            foreach (var a in AwardsOf(year)) LastAwards.Add(a);
        }

        /// <summary>The Pocket Expo awards given in a year (empty if none, or before that year's week 51).</summary>
        public List<AwardResult> AwardsOf(int year)
        {
            var list = new List<AwardResult>();
            foreach (var r in S.AwardLog)
            {
                if (r.Year != year) continue;
                var w = ProductById(r.WinnerId);
                if (w == null || w.Review == null) continue;
                var a = new AwardResult { Award = r.Award, Winner = w, Why = r.Why ?? "" };
                if (r.Nominees != null) foreach (var id in r.Nominees) { var p = ProductById(id); if (p != null && p.Review != null) a.Nominees.Add(p); }
                if (a.Nominees.Count == 0) a.Nominees.Add(w);
                list.Add(a);
            }
            return list;
        }

        private void YearEnd()
        {
            var y = S.Year0;
            var rep = new YearReport
            {
                Year = Year, Revenue = y.Revenue, Cogs = y.Cogs, Payroll = y.Payroll, Research = y.Research, Marketing = y.Marketing,
                Other = y.Facilities + y.Tooling + y.Interest + y.Other, CashEnd = S.Cash,
            };
            rep.Profit = rep.Revenue - rep.Cogs - rep.Payroll - rep.Research - rep.Marketing - rep.Other;
            foreach (var p in S.Products) if (p.Owner < 0) { long u = 0; int start = Math.Max(0, p.Weekly.Count - 52); for (int i = start; i < p.Weekly.Count; i++) u += p.Weekly[i]; rep.Units += u; }
            foreach (var a in LastAwards) if (a.Winner.Owner < 0) rep.Awards.Add(a.Award + ": " + a.Winner.Name);
            foreach (var m in Rating.MustHaves) if (m.Year == Year + 1) rep.Notes.Add("From " + m.Year + ", " + m.Name + " is expected in " + BandsText(m.Bands) + ".");
            foreach (var t in Defs.Tracks) foreach (var td in Defs.TiersOf(t.Id)) if (td.Year == Year + 1 && td.Tier > S.Tiers[(int)t.Id]) rep.Notes.Add(t.Name + " " + td.Name + " becomes available.");
            S.Years.Add(rep);
            S.Year0.Clear();
            Emit(EventKind.YearEnd, "Year-end report " + rep.Year + ": revenue " + Money(rep.Revenue) + ", profit " + Money(rep.Profit));
        }

        private static string BandsText(bool[] bands)
        {
            var l = new List<string>();
            for (int b = 0; b < 3; b++) if (bands[b]) l.Add(Defs.BandNames[b]);
            return l.Count == 3 ? "every band" : string.Join(" and ", l);
        }

        private static readonly string[] FirstNames = { "Ada", "Ravi", "Mina", "Tomas", "Lena", "Kofi", "Yuki", "Iris", "Omar", "Sana", "Pavel", "Nia", "Ezra", "Leila", "Hugo", "Asha", "Bruno", "Mei", "Dario", "Freya" };
        private static readonly string[] LastNames = { "Okafor", "Lindqvist", "Haddad", "Moreau", "Tanaka", "Ivers", "Castellano", "Brandt", "Nakamura", "Osei", "Varga", "Quinn", "Duarte", "Sato", "Kowal", "Ferreira" };
        public static readonly string[] Traits = { "Thermal Whisperer", "Packer", "Showman", "Perfectionist", "Frugal", "Steady Hands", "Night Owl", "Ex-Kobbel" };

        private void RefreshCandidates()
        {
            S.Candidates.Clear();
            for (int i = 0; i < 3; i++)
            {
                var l = new Lead
                {
                    Name = FirstNames[_rng.Int(0, FirstNames.Length)] + " " + LastNames[_rng.Int(0, LastNames.Length)],
                    Seat = i % 2, Skill = _rng.Int(3, 9), Trait = Traits[_rng.Int(0, Traits.Length)], Portrait = _rng.Int(0, 1 << 20),
                };
                S.Candidates.Add(l);
            }
        }
    }
}
