using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        // ---------------------------------------------------------------- costs shown before committing

        public double ToolingCost(int distinctParts)
        {
            return (Defs.ToolingBase + Defs.ToolingPerPart * distinctParts) * Math.Pow(1.02, Year - Defs.StartYear);
        }

        public double BatchCost(int units, double unitCost, bool rush)
        {
            double scale = Math.Max(0.80, Math.Pow(units / 10000.0, -0.06));
            return units * unitCost * scale * (rush ? 1 + Defs.RushCost : 1);
        }

        public int LeadTime(int units, bool rush)
        {
            int lead = Defs.ContractLeadWeeks + Math.Max(0, (int)Math.Ceiling((units - Defs.ContractCapacityPerWeek) / 10000.0));
            if (LeadIn(1) != null) lead = Math.Max(1, lead - 1);
            if (rush) lead = Math.Max(1, (int)Math.Ceiling(lead * 0.5));
            return lead;
        }

        /// <summary>Prototype weeks: 3 + 1 per part tier never shipped (tier 1 counts as shipped), +2 for the company's first ever (§7.6).</summary>
        public int PrototypeWeeks(Design d)
        {
            int weeks = 3;
            var used = TiersUsed(d, true);
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
                if (used[(int)t] > 1 && UnitsWithTier(t, used[(int)t]) == 0) weeks++;
            bool any = false;
            foreach (var p in S.Products) if (p.Owner < 0) { any = true; break; }
            if (!any) weeks += 2;
            return weeks;
        }

        /// <summary>Defect rate for a new product (§9).</summary>
        public double DefectRate(Design d, BenchResult b)
        {
            var used = TiersUsed(d, true);
            int novel = 0;
            double mastery = 0;
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
            {
                if (used[(int)t] > 1 && UnitsWithTier(t, used[(int)t]) == 0) novel++;
                mastery += MasteryLevel(t);
            }
            double rate = Defs.BaseDefectRate * Math.Pow(1.25, novel) * (1 - 0.15 * mastery / 4) * b.DefectMultiplier;
            if (LeadIn(1) != null) rate *= 0.9;
            if (HasTrait("Perfectionist")) rate *= 0.8;
            return rate;
        }

        /// <summary>Voluntary spending is blocked below the overdraft floor (§11.3).</summary>
        public bool CanSpend(double amount) { return !BelowFloor && S.Cash - amount >= OverdraftFloor; }

        // ---------------------------------------------------------------- designs

        public Design NewDesign(Design template = null)
        {
            var d = template != null ? template.Clone() : Bench.Pip1();
            d.Id = S.NextId++;
            d.Owner = -1;
            d.Locked = false;
            d.Name = NextModelName();
            // bring parts up to the best researched tiers
            d.SocTier = Math.Min(d.SocTier, S.Tiers[(int)TrackId.Silicon]);
            d.RadioTier = Math.Min(d.RadioTier, S.Tiers[(int)TrackId.Radio]);
            d.DisplayTier = Math.Min(d.DisplayTier, S.Tiers[(int)TrackId.Display]);
            d.CellsTier = Math.Min(d.CellsTier, S.Tiers[(int)TrackId.Cells]);
            S.Designs.Add(d);
            return d;
        }

        public Design Duplicate(int designId)
        {
            var src = DesignById(designId);
            if (src == null) return null;
            var d = NewDesign(src);
            d.PredecessorId = src.Id;
            return d;
        }

        /// <summary>Upgrade to current (key U): every part to its best researched tier; reports what broke.</summary>
        public List<string> UpgradeToCurrent(Design d)
        {
            var before = Evaluate(d);
            d.SocTier = S.Tiers[(int)TrackId.Silicon];
            d.RadioTier = S.Tiers[(int)TrackId.Radio];
            d.DisplayTier = S.Tiers[(int)TrackId.Display];
            d.CellsTier = S.Tiers[(int)TrackId.Cells];
            var after = Evaluate(d);
            var notes = new List<string>();
            if (before.Legal && !after.Legal) foreach (var i in after.Issues) if (i.Severity == Severity.Hard) notes.Add(i.Text);
            if (after.ThrottleFactor < before.ThrottleFactor) notes.Add("Now runs hot: throttles to " + (after.ThrottleFactor * 100).ToString("0") + "%");
            return notes;
        }

        public string NextModelName()
        {
            int n = 1;
            foreach (var d in S.Designs) if (d.Owner < 0) n++;
            return "Pip " + n;
        }

        public void DeleteDesign(int id)
        {
            var d = DesignById(id);
            if (d != null && !d.Locked) S.Designs.Remove(d);
        }

        // ---------------------------------------------------------------- prototype, production, launch

        /// <summary>Locks a legal design and starts its prototype; pays tooling (§9).</summary>
        public Product StartPrototype(int designId, out string error)
        {
            error = null;
            var d = DesignById(designId);
            if (d == null) { error = "No such design"; return null; }
            var b = Evaluate(d);
            if (!b.Legal) { error = "Fix the red issues on the bench first"; return null; }
            double tooling = ToolingCost(b.PartCount);
            if (!CanSpend(tooling)) { error = "Not enough cash for tooling (" + Money(tooling) + ")"; return null; }
            S.Cash -= tooling; S.Week0.Tooling += tooling;
            d.Locked = true;
            var p = new Product
            {
                Id = S.NextId++, Owner = -1, Name = d.Name, Design = d.Clone(), Price = d.PlannedPrice, UnitCost = b.UnitCost,
                Stage = (int)ProductStage.Prototyping, CreatedWeek = S.Week, ReadyWeek = S.Week + PrototypeWeeks(d) - (LeadIn(1) != null ? 0 : 0),
                DefectRate = DefectRate(d, b), Band = (int)Market.BandOf(d.PlannedPrice, Year),
            };
            S.Products.Add(p);
            Ticker("Prototype started: the " + p.Name + " (" + (p.ReadyWeek - S.Week) + " weeks, tooling " + Money(tooling) + ")", 0);
            return p;
        }

        /// <summary>Orders a batch from the contract maker: 30% now, 70% on delivery (§9).</summary>
        public bool OrderBatch(int productId, int units, bool rush, out string error)
        {
            error = null;
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) { error = "No such product"; return false; }
            if (p.Stage == (int)ProductStage.Discontinued || p.Stage == (int)ProductStage.Clearance) { error = "This product is being retired"; return false; }
            if (units < Defs.MinBatch) { error = "The minimum batch is " + Defs.MinBatch + " units"; return false; }
            p.UnitCost = Evaluate(p.Design).UnitCost;   // restock at the current unit cost
            double cost = BatchCost(units, p.UnitCost, rush);
            double deposit = cost * Defs.DepositShare;
            if (!CanSpend(deposit)) { error = "Not enough cash for the deposit (" + Money(deposit) + ")"; return false; }
            S.Cash -= deposit;
            int lead = LeadTime(units, rush);
            int arrival = Math.Max(p.Stage == (int)ProductStage.Prototyping ? p.ReadyWeek : S.Week + 1, S.Week + lead);
            p.Batches.Add(new Batch { Units = units, OrderWeek = S.Week, ArrivalWeek = arrival, UnitCost = cost / units, Remaining = cost - deposit, Rush = rush });
            p.Flags &= ~1;
            Ticker("Ordered " + Units(units) + " " + p.Name + " (" + Money(cost) + ", arrives " + DateString(arrival) + ")", 0);
            return true;
        }

        /// <summary>Commits the launch (§7.6): the product goes on sale in the week its first batch arrives.</summary>
        public bool CommitLaunch(int productId, double price, int venue, double marketing, out string error)
        {
            error = null;
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) { error = "No such product"; return false; }
            if (p.Stage != (int)ProductStage.Ready && p.Stage != (int)ProductStage.Prototyping) { error = "Already launched"; return false; }
            venue = Math.Max(0, Math.Min(Defs.Venues.Length - 1, venue));
            var v = Defs.Venues[venue];
            if (v.MinFacility > S.Facility) { error = v.Name + " needs a bigger facility"; return false; }
            if (!CanSpend(v.Cost)) { error = "Not enough cash for the " + v.Name; return false; }
            S.Cash -= v.Cost; S.Week0.Marketing += v.Cost;
            p.Price = price;
            p.Design.PlannedPrice = price;
            p.Band = (int)Market.BandOf(price, Year);
            p.Venue = venue;
            p.Marketing = Math.Max(0, marketing);
            p.LaunchCommitted = true;
            var est = FocusGroup(p.Design, price, 0);
            p.EstMid = est.Key; p.EstWidth = est.Value;
            if (p.Stage == (int)ProductStage.Ready && p.Stock > 0) GoOnSale(p);
            return true;
        }

        /// <summary>The focus group's estimate (§8.5): the true rating today plus seeded noise, with a width that narrows with spend.</summary>
        public KeyValuePair<double, double> FocusGroup(Design d, double price, int spendLevel)
        {
            double[] widths = { 1.5, 1.0, 0.6, 0.3 };
            double w = widths[Math.Max(0, Math.Min(3, spendLevel))];
            var rv = RateNow(d, price);
            // deterministic noise from the design and the week, so re-opening the screen shows the same estimate
            var noise = new Rng((ulong)(d.Id * 7919 + S.Week * 104729 + (int)(price * 100)) ^ S.Seed);
            double mid = rv.R + noise.Normal(0, w / 3);
            return new KeyValuePair<double, double>(Rating.Clamp(mid, 1, 10), w);
        }

        public static readonly double[] FocusGroupCost = { 0, 20_000, 60_000, 150_000 };

        public bool BuyFocusGroup(int level)
        {
            double c = FocusGroupCost[Math.Max(0, Math.Min(3, level))];
            if (!CanSpend(c)) return false;
            S.Cash -= c; S.Week0.Marketing += c;
            return true;
        }

        public void SetPrice(int productId, double price)
        {
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0 || price <= 0) return;
            if (OnSale(p) && price < p.Price * 0.8 && S.Week - p.LastCutWeek < 8 && p.Stage != (int)ProductStage.Clearance)
                S.Loyalty[p.Band] = Math.Max(0, S.Loyalty[p.Band] - 0.03);
            if (price < p.Price) p.LastCutWeek = S.Week;
            p.Price = price;
        }

        public void SetMarketing(int productId, double weekly)
        {
            var p = ProductById(productId);
            if (p != null && p.Owner < 0) p.Marketing = Math.Max(0, weekly);
        }

        public void Discontinue(int productId)
        {
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) return;
            p.Stage = p.Stock > 0 ? (int)ProductStage.Clearance : (int)ProductStage.Discontinued;
            p.Marketing = 0;
            p.Batches.Clear();
        }

        // ---------------------------------------------------------------- research

        public int OpenTracks()
        {
            int n = 0;
            for (int t = 0; t < Defs.TrackCount; t++) if (NextTierAvailable((TrackId)t, out _)) n++;
            return Math.Max(1, n);
        }

        public double Surcharge(TrackId t)
        {
            double total = 0, mine = 0;
            foreach (var e in S.ResearchLog) if (S.Week - e.Week < 52) { total += e.Cash; if (e.Track == (int)t) mine += e.Cash; }
            if (total <= 0) return 1;
            return 1 + Math.Max(0, mine / total - 1.0 / OpenTracks());
        }

        public double ResearchCash(TrackId t, int tier)
        {
            var td = Defs.Tier(t, tier);
            return td == null ? 0 : td.Cash * Surcharge(t);
        }

        public bool InProgress(TrackId t)
        {
            foreach (var b in S.Bays) if (b.Track == (int)t) return true;
            return false;
        }

        /// <summary>Whether the next tier of a track can be started now, and if not, why.</summary>
        public bool NextTierAvailable(TrackId t, out string why)
        {
            why = null;
            int next = S.Tiers[(int)t] + 1;
            var td = Defs.Tier(t, next);
            if (td == null) { why = "Fully researched"; return false; }
            if (InProgress(t)) { why = "In progress"; return false; }
            if (td.Year > Year) { why = "Available " + td.Year; return false; }
            if (td.MasteryUnits > 0 && UnitsWithTier(t, next - 1) < td.MasteryUnits)
            { why = "Ship " + Units(td.MasteryUnits) + " units with " + Defs.Tier(t, next - 1).Name + " (" + Units(UnitsWithTier(t, next - 1)) + " so far)"; return false; }
            return true;
        }

        public bool StartResearch(TrackId t, out string error)
        {
            error = null;
            string why;
            if (!NextTierAvailable(t, out why)) { error = why; return false; }
            Bay free = null;
            foreach (var b in S.Bays) if (b.Track < 0) { free = b; break; }
            if (free == null) { error = "Every research bay is busy"; return false; }
            int next = S.Tiers[(int)t] + 1;
            double cash = ResearchCash(t, next);
            if (!CanSpend(cash)) { error = "Not enough cash (" + Money(cash) + ")"; return false; }
            S.Cash -= cash; S.Week0.Research += cash;
            S.ResearchLog.Add(new SpendEntry { Week = S.Week, Track = (int)t, Cash = cash });
            if (S.ResearchLog.Count > 200) S.ResearchLog.RemoveAt(0);
            free.Track = (int)t; free.Tier = next; free.RpDone = 0; free.CashPaid = cash; free.Priority = 1;
            return true;
        }

        public void CancelResearch(int bayIndex)
        {
            if (bayIndex < 0 || bayIndex >= S.Bays.Count) return;
            var b = S.Bays[bayIndex];
            if (b.Track < 0) return;
            S.Cash += b.CashPaid * 0.5;
            b.Track = -1; b.RpDone = 0; b.CashPaid = 0;
        }

        public void SetBayPriority(int bayIndex, int priority)
        {
            if (bayIndex >= 0 && bayIndex < S.Bays.Count) S.Bays[bayIndex].Priority = Math.Max(0, Math.Min(2, priority));
        }

        public void PickMiniaturise(PartKind k)
        {
            if ((S.Flags & FlagMiniPickDue) == 0 || S.MiniPicks.Contains((int)k)) return;
            S.MiniPicks.Add((int)k);
            S.Flags &= ~FlagMiniPickDue;
            Ticker("Miniaturised: the " + Defs.Part(k).Name + " now takes less board space", 2);
        }

        // ---------------------------------------------------------------- company

        public bool SetEngineers(int n)
        {
            n = Math.Max(0, Math.Min(Facility.StaffCap, n));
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

        // ---------------------------------------------------------------- restructuring (§11.3)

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
    }
}
