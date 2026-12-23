using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        // ---------------------------------------------------------------- the 0.2.0 staff verbs (docs/DEPTH.md 8.5): hiring is in Game.Door.cs

        /// <summary>Gone: people are hired one by one. Always false.</summary>
        public bool SetEngineers(int n) { return false; }

        /// <summary>Gone: leads are people with a badge. Always false.</summary>
        public bool HireLead(int candidateIndex, out string error) { error = "People knock at the door now"; return false; }

        /// <summary>The part family a Frugal lead of an old save made 4% cheaper (fixed per lead, from the lead's seed).</summary>
        public static TrackId FrugalFamily(Lead l)
        {
            var fam = new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells };
            return fam[(l != null ? l.Portrait & 0x7fffffff : 0) % 4];
        }

        /// <summary>The person with a badge, as the 0.2.0 screens knew leads; null when nobody wears it.</summary>
        public Lead LeadIn(int seat)
        {
            var p = Badge(seat);
            if (p == null) return null;
            return new Lead { Name = p.Name, Seat = seat, Skill = BestValue(p), Trait = p.Talent >= 0 ? Defs.Talents[p.Talent].Name : "", Portrait = p.Id, HiredWeek = p.HiredWeek };
        }

        /// <summary>Who wears the Chief (0) or Supply (1) badge, or null.</summary>
        public Person Badge(int badge)
        {
            foreach (var p in S.People.All) if (p.Here && p.Badge == badge) return p;
            return null;
        }

        // ---------------------------------------------------------------- buildings and lab

        public bool CanUpgradeFacility(out string why)
        {
            why = null;
            if (S.Facility >= Defs.Facilities.Length) { why = "This is the biggest building"; return false; }
            var next = Defs.Facilities[S.Facility];
            if (S.Life.Revenue < next.OpensAt) { why = "Needs " + Money(next.OpensAt) + " lifetime revenue (" + Money(S.Life.Revenue) + ")"; return false; }
            if (!CanSpend(next.Cost)) { why = "Costs " + Money(next.Cost); return false; }
            return true;
        }

        public bool UpgradeFacility(out string error)
        {
            if (!CanUpgradeFacility(out error)) return false;
            var next = Defs.Facilities[S.Facility];
            S.Cash -= next.Cost; S.Week0.Facilities += next.Cost;
            S.Facility++;
            S.BuildingTold = Math.Max(S.BuildingTold, S.Facility);
            while (S.Bays.Count < next.Bays) S.Bays.Add(new Bay());
            Ticker("Moved into the " + next.Name + "! " + next.People + " desks beside yours, " + next.Projects + " breakthroughs at once", 2);
            return true;
        }

        /// <summary>Says once when the next building can be bought.</summary>
        private void TellOfBuilding()
        {
            if (S.Facility >= Defs.Facilities.Length) return;
            var next = Defs.Facilities[S.Facility];
            if (S.BuildingTold >= next.Tier || S.Life.Revenue < next.OpensAt) return;
            S.BuildingTold = next.Tier;
            if (next.Tier == 2 && (S.Flags & FlagWorkshopTold) != 0) return;   // an old save that has heard it
            S.Flags |= FlagWorkshopTold;
            Emit(EventKind.FacilityUnlocked, "You can move into a " + next.Name + ": " + next.People + " desks beside yours, " + next.Projects + " breakthroughs and " + next.Phones + " phones at once.");
        }

        /// <summary>The highest lab level this building has room for.</summary>
        public int LabCap { get { return 2 * S.Facility + 2; } }

        public bool BuyLabLevel(out string error)
        {
            error = null;
            if (S.LabLevel >= LabCap) { error = "Lab is at its cap for this facility"; return false; }
            double c = Defs.LabCost(S.LabLevel);
            if (!CanSpend(c)) { error = "Costs " + Money(c); return false; }
            S.Cash -= c; S.Week0.Facilities += c;
            S.LabLevel++;
            return true;
        }

        // ---------------------------------------------------------------- loans

        public bool TakeLoan(int def, out string error)
        {
            error = null;
            var ld = Defs.Loans[def];
            if (TrailingRevenue() < ld.MinRevenue) { error = "Needs " + Money(ld.MinRevenue) + " revenue in the last year"; return false; }
            foreach (var l in S.Loans) if (l.Def == def) { error = "You already have this loan"; return false; }
            int weeks = ld.Years * 52;
            double r = ld.Rate / 52;
            double payment = ld.Amount * r / (1 - Math.Pow(1 + r, -weeks));
            S.Loans.Add(new Loan { Def = def, Principal = ld.Amount, Payment = payment, WeeksLeft = weeks });
            S.Cash += ld.Amount;
            Ticker("Loan: " + Money(ld.Amount) + " at " + (ld.Rate * 100).ToString("0") + "% for " + ld.Years + " years (" + Money(payment) + " a week)", 0);
            return true;
        }

        public void RepayLoan(int index)
        {
            if (index < 0 || index >= S.Loans.Count) return;
            var l = S.Loans[index];
            if (S.Cash < l.Principal) return;
            S.Cash -= l.Principal;
            S.Loans.RemoveAt(index);
        }

        // ---------------------------------------------------------------- the Expo stand

        /// <summary>What BuyExpoStand charges for a stand this year (0 = small, 1 = large).</summary>
        public double ExpoStandCost(int size) { return (size == 0 ? 150_000 : 1_000_000) * Math.Pow(1.02, Year - Defs.StartYear); }

        public bool BuyExpoStand(int size, out string error)
        {
            error = null;
            if (!S.ExpoInviteOpen) { error = "No Expo invitation open"; return false; }
            double cost = ExpoStandCost(size);
            if (!CanSpend(cost)) { error = "Costs " + Money(cost); return false; }
            S.Cash -= cost; S.Week0.Marketing += cost;
            S.ExpoStand = size;
            S.ExpoInviteOpen = false;
            return true;
        }

        public void SkipExpo() { S.ExpoInviteOpen = false; S.ExpoStand = -1; }

        // ---------------------------------------------------------------- restructuring

        public double FacilitySaleValue() { return S.Facility > 1 ? Defs.Facilities[S.Facility - 1].Cost * 0.5 : 0; }
        public bool SellFacility()
        {
            if (S.Facility <= 1) return false;
            S.Cash += FacilitySaleValue();
            S.Facility--;
            while (S.Bays.Count > Facility.Bays) S.Bays.RemoveAt(S.Bays.Count - 1);
            Ticker("Restructuring: you moved back to the " + Facility.Name, 3);
            return true;
        }

        /// <summary>Net worth for the harness and UI (§11.3 builder call).</summary>
        public double NetWorth()
        {
            double loans = 0;
            foreach (var l in S.Loans) loans += l.Principal;
            double stock = 0;
            foreach (var p in S.Products) if (p.Owner < 0 && p.Stock > 0 && p.Stock < int.MaxValue) stock += p.Stock * p.UnitCost;
            double fac = 0;
            for (int i = 1; i < S.Facility; i++) fac += 0.5 * Defs.Facilities[i].Cost;
            return S.Cash - loans + stock + fac;
        }

        // ---------------------------------------------------------------- the weekly bills

        public double WeeklyPayroll()
        {
            double sum = 0;
            foreach (var p in S.People.All) if (p.Here) sum += WeeklyPay(p);
            return sum;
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
    }
}
