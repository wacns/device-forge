using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public enum AskResult { Accepted, Countered, Walked, Invalid }

    public sealed partial class Game
    {
        private static readonly string[] Retailers = { "Brightway Electronics", "Metro Mobile", "Pocketmart", "Cellar & Co." };
        private static readonly string[] Liquidators = { "Clearline Surplus", "Lastcall Trading" };
        public static readonly string[] TemperamentNames = { "Tight", "Fair", "Generous" };

        public Counterparty CounterpartyNamed(string name)
        {
            foreach (var c in S.Counterparties) if (c.Name == name) return c;
            var n = new Counterparty { Name = name };
            S.Counterparties.Add(n);
            return n;
        }

        public int OpenOffers()
        {
            int n = 0;
            foreach (var o in S.Offers) if (!o.Accepted) n++;
            return n;
        }

        // ---------------------------------------------------------------- generation (§10.1)

        private void Offers()
        {
            // expiries
            for (int i = S.Offers.Count - 1; i >= 0; i--)
            {
                var o = S.Offers[i];
                if (!o.Accepted && S.Week > o.Deadline)
                {
                    LogDeal(o, DealOutcome.Expired, 0);
                    S.Offers.RemoveAt(i);
                    Emit(EventKind.OfferClosed, o.Counterparty + "'s offer expired", o.ProductId, o.Id);
                }
            }
            int minGap = Year >= 2010 ? 3 : 5;
            if (S.Week - S.LastOfferWeek < minGap || OpenOffers() >= 3) return;

            // triggers and weights
            var cands = new List<KeyValuePair<double, Action>>();
            double total = 0;
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || !OnSale(p)) continue;
                int age = S.Week - p.LaunchWeek;
                double weekly = BulkRate(p);
                if (age >= 2 && age <= 30 && p.Reff >= 6 && weekly >= 1000 && !HasOffer(OfferType.BulkOrder, p.Id))
                {
                    double strength = Rating.Clamp(weekly / 1000.0, 1, 2);
                    double w = 0.10 * strength * OfferWeightScale * RosterFactor(Retailers);
                    var prod = p;
                    cands.Add(new KeyValuePair<double, Action>(w, () => SpawnBulk(prod, weekly)));
                    total += w;
                }
                double wos = OverstockWeeks(p);
                bool discontinuedWithStock = p.Stage == (int)ProductStage.Clearance && p.Stock > 0;
                if ((age >= LiquidatorMinAge && wos >= LiquidatorWeeks && p.Stock > 500 || discontinuedWithStock) && !HasOffer(OfferType.Liquidator, p.Id))
                {
                    double strength = Rating.Clamp(wos / 12.0, 1, 2);
                    double w = 0.08 * strength * OfferWeightScale * RosterFactor(Liquidators);
                    var prod = p;
                    cands.Add(new KeyValuePair<double, Action>(w, () => SpawnLiquidator(prod)));
                    total += w;
                }
            }
            if (cands.Count == 0) return;
            if (!_rng.Chance(Math.Min(0.35, total))) return;
            double pick = _rng.Next() * total;
            foreach (var c in cands)
            {
                pick -= c.Key;
                if (pick <= 0) { c.Value(); break; }
            }
        }

        /// <summary>
        /// Slice scale on the §10.1 base weights. The 6-10 week frequency (T12) assumed every Era-1
        /// offer type; the slice has only the bulk order and the liquidator, so their weights carry it.
        /// </summary>
        public const double OfferWeightScale = 1.0;

        /// <summary>
        /// §10.2: relationship shifts an offer type's frequency by ±15% per point. The type's weight is
        /// scaled by 1 + 0.15 × the mean relationship of the counterparties on its roster who still deal with you.
        /// </summary>
        private double RosterFactor(string[] roster)
        {
            double sum = 0; int n = 0;
            foreach (var name in roster) { var c = CounterpartyNamed(name); if (c.BlockedUntil < S.Week) { sum += c.Relationship; n++; } }
            return n == 0 ? 0 : Math.Max(0.1, 1 + 0.15 * sum / n);
        }

        /// <summary>
        /// Weekly units the bulk-order trigger reads (§10.1 "≥ 1,000 units a week"): the better of last
        /// week and the 4-week average, so a week cut short by a stock-out is not read as a slump.
        /// </summary>
        public double BulkRate(Product p)
        {
            return Math.Max(p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0, AvgUnits(p, 4));
        }

        public const int LiquidatorMinAge = 4;
        public const double LiquidatorWeeks = 12;

        /// <summary>
        /// Weeks of stock for the liquidator trigger (§10.1): unsold stock (less units promised to bulk
        /// orders) over the product's selling rate, taken as the best of the trailing 4-week average,
        /// last week and 75% of its best week in the last 8. A launch ramp, or a restock landing after a
        /// stock-out (weeks of zero sales), no longer reads as overstock.
        /// </summary>
        public double OverstockWeeks(Product p)
        {
            int stock = p.Stock - p.BulkReserved;
            if (stock <= 0) return 0;
            double rate = Math.Max(AvgUnits(p, 4), p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0);
            for (int i = Math.Max(0, p.Weekly.Count - 8); i < p.Weekly.Count; i++) rate = Math.Max(rate, 0.75 * p.Weekly[i]);
            if (rate <= 0) rate = 0.5 * p.PeakUnits;
            return rate > 0 ? stock / rate : 99;
        }

        private bool HasOffer(OfferType t, int productId)
        {
            foreach (var o in S.Offers) if (o.Type == (int)t && o.ProductId == productId) return true;
            return false;
        }

        private Offer NewOffer(OfferType t, string counterparty, int productId)
        {
            var cp = CounterpartyNamed(counterparty);
            int temper = _rng.Int(0, 3);
            if (cp.Relationship > 0 && temper < 2 && _rng.Chance(0.3)) temper++;
            var o = new Offer { Id = S.NextId++, Type = (int)t, Counterparty = counterparty, ProductId = productId, Temperament = temper, CreatedWeek = S.Week };
            o.Patience = 100 + 10 * cp.Relationship + (LeadIn(1) != null && false ? 20 : 0);
            return o;
        }

        private static double Gap(int temper, Rng rng)
        {
            switch (temper)
            {
                case 0: return rng.Range(0.05, 0.10);
                case 1: return rng.Range(0.10, 0.18);
                default: return rng.Range(0.18, 0.25);
            }
        }

        private void SpawnBulk(Product p, double weekly)
        {
            string who = PickCounterparty(Retailers);
            if (who == null) return;
            bool first = S.LastOfferWeek < 0;
            var o = NewOffer(OfferType.BulkOrder, who, p.Id);
            if (first) o.Temperament = 1;   // §12.3 step 10: the first negotiation is with a Fair counterparty
            o.Units = (int)(Math.Round(weekly * _rng.Range(4, 10) / 100) * 100);
            o.Opening = Math.Round(p.Price * (1 - Defs.ChannelCut) * _rng.Range(0.85, 0.95), 2);
            double g = Math.Max(0.02, Gap(o.Temperament, _rng) + 0.03 * CounterpartyNamed(who).Relationship);
            o.Reservation = o.Opening / (1 - g);
            o.LastCounter = o.Opening;
            o.Deadline = S.Week + 3;
            o.DeliverBy = -1;
            o.Why = "Your " + p.Name + " sold " + Units(weekly) + " units last week" + (p.Review != null ? " and reviewers rated it " + p.Review.R.ToString("0.0") : "") + ".";
            AddOffer(o, who + " wants " + Units(o.Units) + " " + p.Name + " units at " + Money(o.Opening) + " each");
        }

        private void SpawnLiquidator(Product p)
        {
            string who = PickCounterparty(Liquidators);
            if (who == null) return;
            var o = NewOffer(OfferType.Liquidator, who, p.Id);
            o.Units = p.Stock;
            o.Opening = Math.Round(p.UnitCost * _rng.Range(0.35, 0.70), 2);
            double g = Gap(o.Temperament, _rng);
            o.Reservation = o.Opening / (1 - g);
            o.LastCounter = o.Opening;
            o.Deadline = S.Week + 2;
            o.Why = "You hold " + OverstockWeeks(p).ToString("0") + " weeks of " + p.Name + " stock (" + Units(p.Stock) + " units).";
            AddOffer(o, who + " will take all " + Units(o.Units) + " " + p.Name + " units at " + Money(o.Opening) + " each");
        }

        private void SpawnBridgeInvestor()
        {
            if (HasOffer(OfferType.BridgeInvestor, -1)) return;
            var o = NewOffer(OfferType.BridgeInvestor, "Northgate Ventures", -1);
            double burn = Math.Max(10_000, S.ExpenseAvg);
            o.Units = (int)Math.Round(_rng.Range(8, 20));    // equity percent
            o.Opening = Math.Round(26 * burn / 1000) * 1000;
            double g = Gap(o.Temperament, _rng);
            o.Reservation = o.Opening / (1 - g);
            o.LastCounter = o.Opening;
            o.Deadline = S.Week + 4;
            o.Why = "Your cash is below the overdraft floor.";
            AddOffer(o, "Northgate Ventures offers " + Money(o.Opening) + " for " + o.Units + "% of the company");
        }

        private string PickCounterparty(string[] roster)
        {
            var ok = new List<string>();
            foreach (var n in roster) { var c = CounterpartyNamed(n); if (c.BlockedUntil < S.Week) ok.Add(n); }
            return ok.Count == 0 ? null : ok[_rng.Int(0, ok.Count)];
        }

        private void AddOffer(Offer o, string text)
        {
            S.Offers.Add(o);
            S.LastOfferWeek = S.Week;
            Ticker("Offer: " + text, 0);
            Emit(EventKind.OfferNew, text, o.ProductId, o.Id);
        }

        public Offer OfferById(int id)
        {
            foreach (var o in S.Offers) if (o.Id == id) return o;
            return null;
        }

        // ---------------------------------------------------------------- negotiation (§10.2)

        /// <summary>The patience an ask would cost, shown before sending.</summary>
        public double PatienceCost(Offer o, double ask)
        {
            if (ask <= o.Reservation) return 0;
            return 20 + 200 * (ask / o.Reservation - 1);
        }

        /// <summary>The player asks for a price (per unit, or the cash raised for the investor).</summary>
        public AskResult Ask(int offerId, double ask)
        {
            var o = OfferById(offerId);
            if (o == null || o.Accepted) return AskResult.Invalid;
            ask = Math.Min(ask, 1.5 * o.Opening);
            if (o.History == null) o.History = new List<OfferRound>();
            if (ask <= o.Reservation + 1e-9)
            {
                o.History.Add(new OfferRound { Week = S.Week, Ask = ask, Cost = 0, PatienceAfter = o.Patience, Result = (int)AskResult.Accepted });
                Close(o, ask);
                return AskResult.Accepted;
            }
            double cost = PatienceCost(o, ask);
            o.Patience -= cost;
            if (o.Patience <= 0)
            {
                o.History.Add(new OfferRound { Week = S.Week, Ask = ask, Cost = cost, PatienceAfter = 0, Result = (int)AskResult.Walked });
                var cp = CounterpartyNamed(o.Counterparty);
                cp.Relationship = Math.Max(-3, cp.Relationship - 1);
                if (++cp.Walks >= 3) { cp.BlockedUntil = S.Week + 52; cp.Walks = 0; }
                LogDeal(o, DealOutcome.Walked, 0);
                S.Offers.Remove(o);
                Ticker(o.Counterparty + " walked away from the table", 3);
                Emit(EventKind.OfferClosed, o.Counterparty + " walked away", o.ProductId, o.Id);
                return AskResult.Walked;
            }
            o.Round++;
            o.LastCounter = Math.Round(o.Reservation - (o.Reservation - o.Opening) * Math.Pow(0.5, o.Round), 2);
            double ratio = ask / o.Reservation;
            o.Tone = ratio > 1.15 ? "Well above what we can do." : ratio < 1.05 ? "We're close." : "That's more than we planned.";
            o.History.Add(new OfferRound { Week = S.Week, Ask = ask, Counter = o.LastCounter, Cost = cost, PatienceAfter = o.Patience, Tone = o.Tone, Result = (int)AskResult.Countered });
            return AskResult.Countered;
        }

        /// <summary>Accept the counterparty's latest number.</summary>
        public void AcceptOffer(int offerId)
        {
            var o = OfferById(offerId);
            if (o == null || o.Accepted) return;
            if (o.History == null) o.History = new List<OfferRound>();
            o.History.Add(new OfferRound { Week = S.Week, Ask = o.LastCounter, Cost = 0, PatienceAfter = o.Patience, Result = (int)AskResult.Accepted });
            Close(o, o.LastCounter);
        }

        public void DeclineOffer(int offerId)
        {
            var o = OfferById(offerId);
            if (o == null || o.Accepted) return;   // an accepted bulk order is a contract, not an offer
            LogDeal(o, DealOutcome.Declined, 0);
            S.Offers.Remove(o);
            Emit(EventKind.OfferClosed, "You declined " + o.Counterparty + "'s offer", o.ProductId, o.Id);
        }

        private void Close(Offer o, double price)
        {
            o.AgreedPrice = price;
            o.ClosedWeek = S.Week;
            var cp = CounterpartyNamed(o.Counterparty);
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder:
                {
                    var p = ProductById(o.ProductId);
                    o.Accepted = true;
                    o.DeliverBy = S.Week + _rng.Int(3, 7);
                    if (p != null) p.BulkReserved += o.Units;
                    Ticker("Deal: " + o.Counterparty + " orders " + Units(o.Units) + " units at " + Money(price) + ", delivery by " + DateString(o.DeliverBy), 2);
                    break;
                }
                case OfferType.Liquidator:
                {
                    var p = ProductById(o.ProductId);
                    int units = p != null ? Math.Min(p.Stock, o.Units) : 0;
                    double cash = units * price;
                    S.Cash += cash; S.Week0.Offers += cash; S.Week0.Revenue += cash;
                    if (p != null)
                    {
                        p.Stock -= units;
                        if (units > 20_000) S.Loyalty[p.Band] = Math.Max(0, S.Loyalty[p.Band] - 0.02);
                        if (p.Stage == (int)ProductStage.Clearance && p.Stock <= 0) p.Stage = (int)ProductStage.Discontinued;
                    }
                    LogDeal(o, DealOutcome.Agreed, price);
                    S.Offers.Remove(o);
                    Ticker("Deal: " + o.Counterparty + " takes " + Units(units) + " units for " + Money(cash), 2);
                    break;
                }
                case OfferType.BridgeInvestor:
                {
                    S.Cash += price; S.Week0.Offers += price;
                    S.EquitySold += o.Units / 100.0;
                    LogDeal(o, DealOutcome.Agreed, price);
                    S.Offers.Remove(o);
                    Ticker("Deal: Northgate Ventures invests " + Money(price) + " for " + o.Units + "% of the company", 2);
                    break;
                }
            }
            cp.Relationship = Math.Min(3, cp.Relationship + 0);
            Emit(EventKind.OfferClosed, "Deal with " + o.Counterparty, o.ProductId, o.Id);
        }

        /// <summary>
        /// Keeps a closed, failed or delivered deal in <see cref="GameState.Deals"/> (last 60). An accepted
        /// bulk order is logged when it is delivered; ClosedWeek is the week it was agreed.
        /// </summary>
        private void LogDeal(Offer o, DealOutcome outcome, double price)
        {
            if (S.Deals == null) S.Deals = new List<DealRecord>();
            S.Deals.Add(new DealRecord
            {
                OfferId = o.Id, Type = o.Type, ProductId = o.ProductId, Counterparty = o.Counterparty, Units = o.Units, Opening = o.Opening,
                AgreedPrice = price, CreatedWeek = o.CreatedWeek, ClosedWeek = o.ClosedWeek >= 0 ? o.ClosedWeek : S.Week,
                Rounds = o.Round, Outcome = (int)outcome,
            });
            if (S.Deals.Count > 60) S.Deals.RemoveAt(0);
        }

        /// <summary>The rounds played at the table for an offer, oldest first (empty if none or unknown).</summary>
        public List<OfferRound> OfferHistory(int offerId)
        {
            var o = OfferById(offerId);
            return o != null && o.History != null ? o.History : new List<OfferRound>();
        }

        /// <summary>Accepted bulk orders take units out of stock ahead of retail and pay on full delivery (§9 builder call).</summary>
        private void BulkDeliveries()
        {
            for (int i = S.Offers.Count - 1; i >= 0; i--)
            {
                var o = S.Offers[i];
                if (!o.Accepted || o.Type != (int)OfferType.BulkOrder) continue;
                var p = ProductById(o.ProductId);
                var cp = CounterpartyNamed(o.Counterparty);
                int have = p != null ? Math.Min(p.Stock, o.Units) : 0;
                if (have >= o.Units)
                {
                    p.Stock -= o.Units; p.BulkReserved = Math.Max(0, p.BulkReserved - o.Units);
                    double cash = o.Units * o.AgreedPrice;
                    S.Cash += cash; S.Week0.Revenue += cash; S.Week0.Offers += cash;
                    p.Units += o.Units; p.Revenue += cash;
                    S.Week0.Cogs += o.Units * p.UnitCost;
                    var used = TiersUsed(p.Design, true);
                    for (int t = 0; t < 6; t++) S.TierUnits[t * 16 + Math.Min(15, used[t])] += o.Units;
                    p.A = Math.Min(1, p.A + 0.03);
                    cp.Relationship = Math.Min(3, cp.Relationship + 1);
                    LogDeal(o, DealOutcome.Delivered, o.AgreedPrice);
                    S.Offers.RemoveAt(i);
                    Ticker("Delivered: " + Units(o.Units) + " " + p.Name + " units to " + o.Counterparty + " for " + Money(cash), 2);
                }
                else if (S.Week > o.DeliverBy)
                {
                    double cash = have * o.AgreedPrice * 0.8;
                    if (p != null) { p.Stock -= have; p.BulkReserved = Math.Max(0, p.BulkReserved - o.Units); p.Units += have; p.Revenue += cash; S.Week0.Cogs += have * p.UnitCost; }
                    S.Cash += cash; S.Week0.Revenue += cash; S.Week0.Offers += cash;
                    cp.Relationship = Math.Max(-3, cp.Relationship - 2);
                    LogDeal(o, DealOutcome.DeliveredLate, o.AgreedPrice);
                    S.Offers.RemoveAt(i);
                    Ticker("Late delivery: " + o.Counterparty + " took " + Units(have) + " units at a 20% penalty and trusts you less", 3);
                }
            }
        }

        // ---------------------------------------------------------------- dilemmas (§10.3)

        public sealed class DilemmaOption
        {
            public string Label;
            public string Detail;
            public double Cost;
            public double Odds = 1;
        }

        public List<DilemmaOption> DilemmaOptions(Dilemma d)
        {
            var list = new List<DilemmaOption>();
            var p = ProductById(d.ProductId);
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory:
                {
                    double recall = p != null ? p.Units * 0.25 * p.UnitCost : 0;
                    list.Add(new DilemmaOption { Label = "Recall", Detail = "Costs " + Money(recall) + ". Loyalty +0.02: buyers remember honesty.", Cost = recall });
                    list.Add(new DilemmaOption { Label = "Repair programme", Detail = "Costs " + Money(recall / 2) + ". 50%: loyalty −0.1 if it looks half-hearted.", Cost = recall / 2, Odds = 0.5 });
                    list.Add(new DilemmaOption { Label = "Deny", Detail = "Free. 40%: a scandal, brand −0.1 and −0.5 on your next launch.", Cost = 0, Odds = 0.4 });
                    break;
                }
                case DilemmaType.CrunchRequest:
                    list.Add(new DilemmaOption { Label = "Crunch", Detail = "The prototype is ready 2 weeks sooner. Morale −" + CrunchRpMorale.ToString("0.0#") + " for 12 weeks." + (HasTrait("Night Owl") ? " Your Night Owl lead halves it." : "") });
                    list.Add(new DilemmaOption { Label = "Hold", Detail = "Keep the schedule." });
                    break;
                case DilemmaType.ExamPromo:
                    list.Add(new DilemmaOption { Label = "Student discount", Detail = "−10% price for 6 weeks, awareness +0.04." });
                    list.Add(new DilemmaOption { Label = "Skip", Detail = "Nothing changes." });
                    break;
            }
            return list;
        }

        private void Dilemmas()
        {
            // the student discount lasts 6 weeks, then the price goes back (unless you repriced in between)
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.PromoUntil < 0 || S.Week < p.PromoUntil) continue;
                if (OnSale(p) && Math.Abs(p.Price - p.PromoPrice) < 0.005)
                {
                    p.Price = p.PromoFromPrice;
                    Ticker("The student discount on the " + p.Name + " ends: back to " + Money(p.Price), 0);
                }
                p.PromoUntil = -1;
            }
            for (int i = S.Dilemmas.Count - 1; i >= 0; i--)
                if (S.Week > S.Dilemmas[i].Deadline) { Resolve(S.Dilemmas[i], DilemmaOptions(S.Dilemmas[i]).Count - 1); }
            if (S.Week < 20 && !(WeekOfYear >= 30)) return;
            if (S.Week - S.LastDilemmaWeek < 8 || S.Dilemmas.Count > 0) return;
            var triggers = new List<KeyValuePair<DilemmaType, int>>();
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0) continue;
                if (OnSale(p) && p.DefectRate > 0.06 && !S.DilemmasSeen.Contains(p.Id * 8 + 0)) triggers.Add(new KeyValuePair<DilemmaType, int>(DilemmaType.DefectStory, p.Id));
                if (p.Stage == (int)ProductStage.Prototyping && p.ReadyWeek - S.Week <= 3 && p.ReadyWeek - S.Week >= 1 && RivalDueInBand(p) && !S.DilemmasSeen.Contains(p.Id * 8 + 1))
                    triggers.Add(new KeyValuePair<DilemmaType, int>(DilemmaType.CrunchRequest, p.Id));
                if (OnSale(p) && p.Band <= 1 && WeekOfYear >= 30 && WeekOfYear <= 34 && !S.DilemmasSeen.Contains(Year * 8 + 2))
                    triggers.Add(new KeyValuePair<DilemmaType, int>(DilemmaType.ExamPromo, p.Id));
            }
            if (triggers.Count == 0) return;
            bool tutorial = !S.DilemmasSeen.Contains(-1);
            if (!tutorial && !_rng.Chance(0.25)) return;
            var t = triggers[_rng.Int(0, triggers.Count)];
            Spawn(t.Key, t.Value);
        }

        private bool RivalDueInBand(Product p)
        {
            foreach (var rs in S.Rivals) if (!rs.Bankrupt && rs.NextRelease - S.Week <= 8 && rs.NextRelease >= S.Week) return true;
            return false;
        }

        private void Spawn(DilemmaType t, int productId)
        {
            var p = ProductById(productId);
            string name = p != null ? p.Name : "";
            var d = new Dilemma { Id = S.NextId++, Type = (int)t, ProductId = productId, CreatedWeek = S.Week, Deadline = S.Week + 2 };
            switch (t)
            {
                case DilemmaType.DefectStory: d.Text = "A blog has found that " + (p != null ? (p.DefectRate * 100).ToString("0") : "?") + "% of " + name + " units fail in the first month. Readers want to know what you will do."; break;
                case DilemmaType.CrunchRequest: d.Text = "The " + name + " team says it could finish two weeks early if everyone works weekends. A rival launch is due soon."; break;
                case DilemmaType.ExamPromo: d.Text = "Exam season. Students are shopping for a first phone, and retailers ask whether the " + name + " will have a student discount."; break;
            }
            S.Dilemmas.Add(d);
            S.LastDilemmaWeek = S.Week;
            S.DilemmasSeen.Add(t == DilemmaType.ExamPromo ? Year * 8 + 2 : productId * 8 + (int)t);
            if (!S.DilemmasSeen.Contains(-1)) S.DilemmasSeen.Add(-1);
            Emit(EventKind.DilemmaNew, d.Text, productId, d.Id);
        }

        public void ChooseDilemma(int dilemmaId, int option)
        {
            foreach (var d in S.Dilemmas) if (d.Id == dilemmaId) { Resolve(d, option); return; }
        }

        private void Resolve(Dilemma d, int option)
        {
            S.Dilemmas.Remove(d);
            var p = ProductById(d.ProductId);
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory:
                {
                    double recall = p != null ? p.Units * 0.25 * p.UnitCost : 0;
                    int band = p != null ? p.Band : 1;
                    if (option == 0) { S.Cash -= recall; S.Week0.Other += recall; S.Loyalty[band] = Math.Min(0.5, S.Loyalty[band] + 0.02); if (p != null) p.DefectRate *= 0.3; Ticker("You recalled the " + (p != null ? p.Name : "device") + ". Field Notes calls you 'the honest brand'.", 2); }
                    else if (option == 1) { S.Cash -= recall / 2; S.Week0.Other += recall / 2; if (_rng.Chance(0.5)) { S.Loyalty[band] = Math.Max(0, S.Loyalty[band] - 0.1); Ticker("Owners call the repair programme half-hearted", 3); } if (p != null) p.DefectRate *= 0.6; }
                    else if (_rng.Chance(0.4)) { S.Loyalty[band] = Math.Max(0, S.Loyalty[band] - 0.1); S.Flags |= FlagScandal; Ticker("Scandal: the denial falls apart. Your next launch will feel it.", 3); }
                    break;
                }
                case DilemmaType.CrunchRequest:
                    if (option == 0 && p != null) { p.ReadyWeek = Math.Max(S.Week + 1, p.ReadyWeek - 2); S.CrunchWeeks = 12; S.Morale = Math.Max(0.7, S.Morale - CrunchRpMorale); Ticker("The team crunches on the " + p.Name, 0); }
                    break;
                case DilemmaType.ExamPromo:
                    if (option == 0 && p != null)
                    {
                        p.A = Math.Min(1, p.A + 0.04);
                        p.PromoFromPrice = p.Price;
                        p.Price = Math.Round(p.Price * 0.9) - 0.01;
                        p.PromoPrice = p.Price;
                        p.PromoUntil = S.Week + 6;
                        Ticker("Student discount on the " + p.Name + " (−10% for 6 weeks)", 0);
                    }
                    break;
            }
        }

        public const int FlagScandal = 1 << 3;
    }
}
