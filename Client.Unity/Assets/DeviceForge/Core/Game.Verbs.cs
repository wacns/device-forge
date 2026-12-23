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
            return units * unitCost * scale * PartsFactorNow * (rush ? 1 + Defs.RushCost : 1);
        }

        public int LeadTime(int units, bool rush)
        {
            // the makers grow with the company: a bigger building takes more before an order needs longer
            double free = Facility.FreeCapacity;
            int lead = Defs.ContractLeadWeeks + Math.Max(0, (int)Math.Ceiling((units - free) / (free * 2 / 3)));
            if (LeadIn(1) != null) lead = Math.Max(1, lead - 1);
            if (rush) lead = Math.Max(1, (int)Math.Ceiling(lead * 0.5));
            return lead;
        }

        /// <summary>Prototype weeks with nobody on it: 3 + 1 per part never shipped (at most 4), +2 for the company's first ever (§7.6).</summary>
        public int PrototypeWeeks(Design d)
        {
            int weeks = 3 + Math.Min(4, NewParts(d));
            bool any = false;
            foreach (var p in S.Products) if (p.Owner < 0) { any = true; break; }
            if (!any) weeks += 2;
            return weeks;
        }

        /// <summary>The same with these builders: their best skills added up save a week at 8 and two at 16, a Night Owl one more, never under 2 weeks.</summary>
        public int PrototypeWeeks(Design d, List<int> team)
        {
            return Math.Max(2, PrototypeWeeks(d) - BuildWeeksSaved(team));
        }

        /// <summary>Defect rate for a new product (§9).</summary>
        public double DefectRate(Design d, BenchResult b)
        {
            double mastery = 0;
            int lines = 0;
            foreach (var line in PartLines) if (UsedGen(d, line) > 0) { mastery += MasteryLevel(line); lines++; }
            // Steady Hands (builder call): a never-shipped part adds +12.5% defects instead of +25%
            double rate = Defs.BaseDefectRate * Math.Pow(HasTalent("Steady Hands") ? 1.125 : 1.25, NewParts(d)) * (1 - 0.15 * mastery / lines) * b.DefectMultiplier;
            if (LeadIn(1) != null) rate *= 0.9;
            if (HasTalent("Perfectionist")) rate *= 0.8;
            return rate;
        }

        /// <summary>Voluntary spending is blocked below the overdraft floor (§11.3).</summary>
        public bool CanSpend(double amount) { return !BelowFloor && S.Cash - amount >= OverdraftFloor; }

        // ---------------------------------------------------------------- designs

        public Design NewDesign(Design template = null)
        {
            var d = FreshCopy(template ?? Bench.Pip1());
            d.Id = S.NextId++;
            S.Designs.Add(d);
            return d;
        }

        /// <summary>An unlocked player copy of a design with the parts the company has today; not added to the game (Id 0).</summary>
        private Design FreshCopy(Design template)
        {
            var d = template.Clone();
            d.Id = 0;
            d.Owner = -1;
            d.Locked = false;
            d.Name = NextModelName();
            d.Team = new double[3];
            d.Signed = new List<int>();
            // the generations of the phone it follows, as far as the company owns them, with today's small upgrades
            for (int i = 0; i < Lines.Count; i++) SetTier(d, (LineId)i, Math.Min(d.Gen((LineId)i), BestGen((LineId)i)));
            d.Repair();
            Refresh(d);
            foreach (var k in S.MiniPicks) Bench.Miniaturise(d, (PartKind)k);   // an old board takes the smaller parts it now can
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

        /// <summary>[Newest]: every line to its best generation; reports what broke.</summary>
        public List<string> UpgradeToCurrent(Design d)
        {
            var before = Evaluate(d);
            string error;
            for (int i = 0; i < Lines.Count; i++) if (BestGen((LineId)i) > 0) SetGen(d, (LineId)i, BestGen((LineId)i), out error);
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
            while (NameTaken("Pip " + n)) n++;   // a deleted design leaves a gap in the count
            return "Pip " + n;
        }

        private bool NameTaken(string name)
        {
            foreach (var d in S.Designs) if (d.Owner < 0 && string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            foreach (var p in S.Products) if (p.Owner < 0 && string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public void DeleteDesign(int id)
        {
            var d = DesignById(id);
            if (d == null || d.Locked) return;
            if (TutorialOn && FirstPlayerProduct() == null && PlayerDesigns() == 1) return;   // the lesson's phone
            S.Designs.Remove(d);
        }

        private int PlayerDesigns()
        {
            int n = 0;
            foreach (var d in S.Designs) if (d.Owner < 0) n++;
            return n;
        }

        // ---------------------------------------------------------------- prototype, production, launch

        /// <summary>Starts a prototype that nobody in particular builds: the usual time, no polish, and the whole team signs it.</summary>
        public Product StartPrototype(int designId, out string error) { return StartPrototype(designId, null, out error); }

        /// <summary>
        /// Locks a legal design and starts its prototype; pays tooling (§9). Up to three people can build it: they work faster,
        /// polish the lines their skills serve, make fewer mistakes, sign it, and stay on it until it is ready.
        /// </summary>
        public Product StartPrototype(int designId, List<int> team, out string error)
        {
            error = null;
            var d = DesignById(designId);
            if (d == null || d.Owner >= 0) { error = "No such design"; return null; }
            if (d.Locked) { error = "This phone is already built"; return null; }
            int building = 0;
            foreach (var x in S.Products) if (x.Owner < 0 && x.Stage == (int)ProductStage.Prototyping) building++;
            if (building >= PhoneCap) { error = PhoneCap == 1 ? "One phone at a time in here" : "Only " + PhoneCap + " phones at a time in here"; return null; }
            if (team != null && team.Count > 0 && !CanWork(team, 1, -1, out error)) return null;
            error = NotOwned(d);
            if (error != null) return null;
            Refresh(d);
            var b = Evaluate(d);
            if (!b.Legal) { error = "Fix the red issues on the bench first"; return null; }
            double tooling = ToolingCost(b.PartCount);
            if (!CanSpend(tooling)) { error = "Not enough cash for tooling (" + Money(tooling) + ")"; return null; }
            S.Cash -= tooling; S.Week0.Tooling += tooling;
            bool made = team != null && team.Count > 0;
            d.Team = made ? TeamPoints(team) : new double[3];
            d.Signed = made ? new List<int>(team) : new List<int>();
            if (!made) foreach (var who in Team()) d.Signed.Add(who.Id);
            int weeks = PrototypeWeeks(d, made ? team : null);
            double defects = DefectRate(d, b) * (made ? Math.Pow(0.9, team.Count) : 1);
            d.Locked = true;
            var p = new Product
            {
                Id = S.NextId++, Owner = -1, Name = d.Name, Design = d.Clone(), Price = d.PlannedPrice, UnitCost = b.UnitCost,
                Stage = (int)ProductStage.Prototyping, CreatedWeek = S.Week, ReadyWeek = S.Week + weeks,
                DefectRate = defects, Band = (int)Market.BandOf(d.PlannedPrice, Year),
            };
            S.Products.Add(p);
            if (made) Occupy(team, Job.Phone, p.Id);
            Ticker("Prototype started: the " + p.Name + " (" + (p.ReadyWeek - S.Week) + " weeks, tooling " + Money(tooling) + ")", 0);
            return p;
        }

        /// <summary>What these builders would change: weeks, points a week meanwhile, and the lines they polish.</summary>
        public JobPreview PreviewBuild(Design d, List<int> team)
        {
            var j = new JobPreview();
            if (d == null) return j;
            j.WeeksBefore = PrototypeWeeks(d); j.WeeksAfter = PrototypeWeeks(d, team);
            foreach (var p in Team())
            {
                double ideas = IdeasPerWeek(p);
                j.RpBefore += ideas;
                if (team == null || !team.Contains(p.Id)) j.RpAfter += ideas;
            }
            if (team == null || team.Count == 0) return j;
            var with = d.Clone();
            with.Team = TeamPoints(team);
            var l = new List<string>();
            foreach (var pair in new[] { new KeyValuePair<string, Skill>("Chip", Skill.Circuit), new KeyValuePair<string, Skill>("Screen", Skill.Craft), new KeyValuePair<string, Skill>("Software", Skill.Code) })
                l.Add(pair.Key + " +" + Num((Bench.Polish(with, pair.Value) - 1) * 100, "0.#") + "%");
            j.Line = string.Join(", ", l);
            return j;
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
            if (OnSale(p)) S.TutorialMarks |= 1 << (int)TutorialStep.Restock;
            Ticker("Ordered " + Units(units) + " " + p.Name + " (" + Money(cost) + ", arrives " + DateString(arrival) + ")", 0);
            return true;
        }

        /// <summary>
        /// Commits the launch (§7.6): the product goes on sale in the week its first batch arrives. Until then the plan can be
        /// changed: a second call pays, or gets back, only the difference between the two venues.
        /// </summary>
        public bool CommitLaunch(int productId, double price, int venue, double marketing, out string error)
        {
            error = null;
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) { error = "No such product"; return false; }
            if (p.Stage != (int)ProductStage.Ready && p.Stage != (int)ProductStage.Prototyping) { error = "Already launched"; return false; }
            venue = Math.Max(0, Math.Min(Defs.Venues.Length - 1, venue));
            var v = Defs.Venues[venue];
            if (v.MinFacility > S.Facility) { error = v.Name + " needs a bigger facility"; return false; }
            if (!(price > 0) || double.IsInfinity(price)) { error = "Pick a price"; return false; }
            double due = v.Cost - (p.LaunchCommitted ? Defs.Venues[Math.Max(0, Math.Min(Defs.Venues.Length - 1, p.Venue))].Cost : 0);
            if (due > 0 && !CanSpend(due)) { error = "Not enough cash for the " + v.Name; return false; }
            S.Cash -= due; S.Week0.Marketing += due;
            p.Price = price;
            p.Design.PlannedPrice = price;
            p.Band = (int)Market.BandOf(price, Year);
            p.Venue = venue;
            p.Marketing = Math.Max(0, marketing);
            p.LaunchCommitted = true;
            var est = FocusGroup(p.Design, price, p.FocusLevel);
            p.EstMid = est.Key; p.EstWidth = est.Value;
            if (p.Stage == (int)ProductStage.Ready && p.Stock > 0) GoOnSale(p);
            return true;
        }

        /// <summary>Range half-widths of the focus group by spend level (§8.5): free, $20k, $60k, $150k.</summary>
        public static readonly double[] FocusGroupWidth = { 1.5, 1.0, 0.6, 0.3 };

        /// <summary>
        /// The focus group's estimate (§8.5): the true rating today plus seeded noise N(0, w/3), with a
        /// width that narrows with spend. The noise is one standard draw per design, scaled by the width:
        /// it does not depend on the price (so the range slides smoothly with the price slider), the week
        /// (waiting does not re-roll it) or the level (a paid group narrows around the same reading).
        /// </summary>
        public KeyValuePair<double, double> FocusGroup(Design d, double price, int spendLevel)
        {
            double w = FocusGroupWidth[Math.Max(0, Math.Min(3, spendLevel))];
            var rv = RateNow(d, price);
            double mid = rv.R + FocusNoise(d) * w / 3;
            return new KeyValuePair<double, double>(Rating.Clamp(mid, 1, 10), w);
        }

        /// <summary>The focus group for a product at a price, at the level bought for it.</summary>
        public KeyValuePair<double, double> FocusGroupFor(int productId, double price)
        {
            var p = ProductById(productId);
            if (p == null) return new KeyValuePair<double, double>(0, FocusGroupWidth[0]);
            return FocusGroup(p.Design, price, p.FocusLevel);
        }

        /// <summary>The focus-group level bought for a product (0 = the free group).</summary>
        public int FocusLevel(int productId)
        {
            var p = ProductById(productId);
            return p != null ? p.FocusLevel : 0;
        }

        /// <summary>The focus group's standard error draw for a design (deterministic per game and design).</summary>
        private double FocusNoise(Design d)
        {
            var noise = new Rng(((ulong)(uint)d.Id * 0x9E3779B97F4A7C15UL) ^ S.Seed ^ 0xF0C05UL);
            return noise.Normal(0, 1);
        }

        public static readonly double[] FocusGroupCost = { 0, 20_000, 60_000, 150_000 };

        /// <summary>Pays for a focus group without recording it on a product (kept for old callers).</summary>
        public bool BuyFocusGroup(int level)
        {
            double c = FocusGroupCost[Math.Max(0, Math.Min(3, level))];
            if (!CanSpend(c)) return false;
            S.Cash -= c; S.Week0.Marketing += c;
            return true;
        }

        /// <summary>
        /// Buys a focus group for a product and keeps the level on it (saved), so the narrower range
        /// survives a reload and is the one frozen at commit. Buying a level at or below the current one does nothing.
        /// </summary>
        public bool BuyFocusGroup(int productId, int level, out string error)
        {
            error = null;
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) { error = "No such product"; return false; }
            if (p.Review != null || p.LaunchCommitted) { error = "The launch is already committed"; return false; }
            level = Math.Max(0, Math.Min(3, level));
            if (level <= p.FocusLevel) return true;
            if (!BuyFocusGroup(level)) { error = "Not enough cash (" + Money(FocusGroupCost[level]) + ")"; return false; }
            p.FocusLevel = level;
            return true;
        }

        public void SetPrice(int productId, double price)
        {
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0 || !(price > 0) || double.IsInfinity(price)) return;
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

        /// <summary>Takes a phone off the market and sells off the boxes. Boxes on the way are called off, except those a signed bulk order still waits for.</summary>
        public void Discontinue(int productId)
        {
            var p = ProductById(productId);
            if (p == null || p.Owner >= 0) return;
            p.Batches.Sort((a, b) => a.ArrivalWeek.CompareTo(b.ArrivalWeek));
            int owed = p.BulkReserved - p.Stock, keep = 0;
            while (keep < p.Batches.Count && owed > 0) owed -= p.Batches[keep++].Units;
            p.Batches.RemoveRange(keep, p.Batches.Count - keep);
            p.Stage = p.Stock > 0 || keep > 0 ? (int)ProductStage.Clearance : (int)ProductStage.Discontinued;
            p.Marketing = 0;
        }

        // ---------------------------------------------------------------- prototypes and deliveries, each week

        private void Prototypes()
        {
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.Stage != (int)ProductStage.Prototyping) continue;
                if (S.Week >= p.ReadyWeek)
                {
                    p.Stage = (int)ProductStage.Ready;
                    Release(Job.Phone, p.Id);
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
            MarkWorldShipped(p.Design);
            GainRp(10 + 1.5 * (Year - Defs.StartYear), RpSource.Launch);   // what the first buyers teach
            Ticker("LAUNCH: the " + p.Name + " is on sale at " + Money(p.Price) + ". Reviews: " + p.Review.R.ToString("0.0"), 2);
            Emit(EventKind.Launched, "The " + p.Name + " is on sale", p.Id);
            AnswerLaunch(p);
            OpenWindow(p);
        }
    }
}
