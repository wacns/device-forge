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
            _ticking = true;
            OpenChapter();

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
            _ticking = false;

            S.Week++;
            CountDown();
            KeepEraResult();
            SaveRng();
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
            if (S.CashHistory.Count > CashWeeksKept) S.CashHistory.RemoveAt(0);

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

        /// <summary>Weeks of cash kept for the chart: the whole story, 2000 to 2026, and some free play.</summary>
        public const int CashWeeksKept = 30 * Defs.WeeksPerYear;

        public const int FlagOverdraftWarned = 1 << 1;

        /// <summary>Weeks the player still has to get back above the overdraft floor: 8 when it starts, 1 = the next week decides, 0 = bankrupt, -1 = no danger.</summary>
        public int WeeksToBankruptcy { get { return S.Bankrupt ? 0 : S.InsolvencyStart < 0 ? -1 : Math.Max(0, Defs.InsolvencyWeeks - S.WeeksBelowFloor); } }

        /// <summary>Between two weeks: how many of the countdown's weeks are used up.</summary>
        private void CountDown() { S.WeeksBelowFloor = S.InsolvencyStart < 0 ? 0 : Math.Max(0, S.Week - 1 - S.InsolvencyStart); }

        private static void Add(Ledger a, Ledger w)
        {
            a.Revenue += w.Revenue; a.Cogs += w.Cogs; a.Payroll += w.Payroll; a.Research += w.Research; a.Marketing += w.Marketing;
            a.Facilities += w.Facilities; a.Tooling += w.Tooling; a.Interest += w.Interest; a.Offers += w.Offers; a.Other += w.Other; a.Invested += w.Invested;
        }

        public double TrailingRevenue()
        {
            double s = 0;
            foreach (var r in S.RevenueWeeks) s += r;
            return s;
        }

        // ---------------------------------------------------------------- calendar: Expo, awards, year end, the door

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
                EndChapter();
            }
            DoorWeek();
            TellOfBuilding();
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
            foreach (var gd in Dawning(Year + 1)) if (gd.Gen > BestGen(gd.Line)) rep.Notes.Add(Lines.Line(gd.Line).Name + ": " + gd.Name + " opens in " + Months[gd.Month - 1] + ".");
            foreach (var p in Team()) rep.Team.Add(p.Id);
            rep.Facility = S.Facility;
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
    }
}
