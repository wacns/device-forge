using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        // ---------------------------------------------------------------- staff

        public bool SetEngineers(int n)
        {
            n = Math.Max(0, Math.Min(Facility.StaffCap, n));
            if (n > S.Engineers && BelowFloor) return false;   // no hiring below the overdraft floor (§11.3); letting people go is allowed
            if (n < S.Engineers)
            {
                double sev = (S.Engineers - n) * 4 * Defs.EngineerSalary;
                S.Cash -= sev; S.Week0.Payroll += sev;
            }
            else if (n > S.Engineers)
            {
                double newSkill = Math.Min(10, 4 + 0.1 * (Year - Defs.StartYear));
                S.Skill = (S.Skill * (S.Engineers + 1) + newSkill * (n - S.Engineers)) / (n + 1);
            }
            S.Engineers = n;
            return true;
        }

        public bool HireLead(int candidateIndex, out string error)
        {
            error = null;
            if (candidateIndex < 0 || candidateIndex >= S.Candidates.Count) { error = "No such candidate"; return false; }
            if (!CanHire(out error)) return false;
            var c = S.Candidates[candidateIndex];
            if (c.Seat >= Defs.LeadSeats.Length) { error = "That seat opens later"; return false; }
            var existing = LeadIn(c.Seat);
            if (existing != null) S.Leads.Remove(existing);
            c.HiredWeek = S.Week;
            S.Leads.Add(c);
            S.Candidates.RemoveAt(candidateIndex);
            Ticker(c.Name + " joins as " + Defs.LeadSeats[c.Seat] + " (" + c.Trait + ")", 2);
            return true;
        }

        /// <summary>Hiring (leads or more engineers) is voluntary spending: blocked below the overdraft floor (§11.3).</summary>
        public bool CanHire(out string why)
        {
            why = null;
            if (BelowFloor) { why = "Hiring is frozen while cash is below the overdraft floor (" + Money(OverdraftFloor) + ")"; return false; }
            return true;
        }

        /// <summary>The part family a Frugal lead makes 4% cheaper (fixed per lead, from the lead's seed).</summary>
        public static TrackId FrugalFamily(Lead l)
        {
            var fam = new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells };
            return fam[(l != null ? l.Portrait & 0x7fffffff : 0) % 4];
        }

        // ---------------------------------------------------------------- buildings and lab

        public bool CanUpgradeFacility(out string why)
        {
            why = null;
            if (S.Facility >= 2) { why = "The next facility opens after the slice"; return false; }
            var next = Defs.Facilities[S.Facility];
            if (S.Facility == 1 && S.Life.Revenue < 1_000_000) { why = "Needs " + Money(1_000_000) + " lifetime revenue (" + Money(S.Life.Revenue) + ")"; return false; }
            if (!CanSpend(next.Cost)) { why = "Costs " + Money(next.Cost); return false; }
            return true;
        }

        public bool UpgradeFacility(out string error)
        {
            if (!CanUpgradeFacility(out error)) return false;
            var next = Defs.Facilities[S.Facility];
            S.Cash -= next.Cost; S.Week0.Facilities += next.Cost;
            S.Facility++;
            while (S.Bays.Count < next.Bays) S.Bays.Add(new Bay());
            Ticker("Moved into the " + next.Name + "! " + next.Bays + " research bays, room for " + next.StaffCap + " engineers", 2);
            return true;
        }

        public bool BuyLabLevel(out string error)
        {
            error = null;
            int cap = 2 * S.Facility + 2;
            if (S.LabLevel >= cap) { error = "Lab is at its cap for this facility"; return false; }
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
            S.Engineers = Math.Min(S.Engineers, Facility.StaffCap);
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
    }
}
