using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    public enum BotKind { Greedy, Cautious, Careless, Focused, Random, AcceptAll, JudgeEach }

    public enum ResearchRule { CheapestFirst, Focused, None, Random }

    public enum OfferRule { Sensible, AcceptAll, JudgeEach, Random }

    /// <summary>The knobs that make one §16 bot.</summary>
    public sealed class BotPolicy
    {
        public BotKind Kind;
        public PriceRule Price = PriceRule.ValueX;
        public double XTarget = 1.1;
        public DesignGoal Goal = DesignGoal.Profit;
        public bool AllBands = true;              // search every band, or Mainstream only
        public double BatchWeeks = 8;             // a batch covers this many weeks of forecast sales
        public double OrderMult = 1;              // careless: 2.5
        public ResearchRule Research = ResearchRule.CheapestFirst;
        public TrackId[] FocusTracks = { TrackId.Cells, TrackId.Radio };
        public int ResearchUntilYear = 9999;      // careless: no research after 2001
        public OfferRule Offers = OfferRule.Sensible;
        public double Reserve = 250_000;          // cash kept back from research and upgrades
        public int Cadence = 30;                  // weeks between launches in the same line
        public double Marketing = 4000;
        public bool ExpoStand = true;
        public bool Restock = true;
        public bool WaitFirstResearch = true;

        public static BotPolicy For(BotKind k)
        {
            var p = new BotPolicy { Kind = k };
            switch (k)
            {
                case BotKind.Cautious:
                    p.Price = PriceRule.Ref; p.AllBands = false; p.BatchWeeks = 6; p.Reserve = 600_000; p.ExpoStand = false; break;
                case BotKind.Careless:
                    p.WaitFirstResearch = false; p.Price = PriceRule.RefPlus20; p.AllBands = false; p.Goal = DesignGoal.Quality; p.OrderMult = 2.5;
                    p.ResearchUntilYear = 2001; p.Reserve = 0; p.Cadence = 26; break;
                case BotKind.Focused:
                    p.Research = ResearchRule.Focused; break;
                case BotKind.Random:
                    p.WaitFirstResearch = false; p.Price = PriceRule.Random; p.Goal = DesignGoal.Random; p.Research = ResearchRule.Random; p.Offers = OfferRule.Random; p.Reserve = 0; break;
                case BotKind.AcceptAll:
                    p.Offers = OfferRule.AcceptAll; break;
                case BotKind.JudgeEach:
                    p.Offers = OfferRule.JudgeEach; break;
            }
            return p;
        }
    }

    /// <summary>
    /// A bot playing one game through the public Game verbs only. Call <see cref="Week"/> once per
    /// week before <see cref="Game.Tick"/>.
    /// </summary>
    public sealed class Bot
    {
        public readonly Game G;
        public readonly BotPolicy P;
        private readonly Rng _rng;
        public int OffersSeen, OffersAccepted, Asks, Walks;
        public double OfferCash;

        public Bot(Game g, BotPolicy p, ulong seed)
        {
            G = g; P = p;
            _rng = new Rng(seed * 2654435761UL + 17, 99);
        }

        private GameState S { get { return G.S; } }
        private bool Rand(double p) { return _rng.Chance(p); }

        public void Week()
        {
            if (S.Bankrupt) return;
            Offers();
            Dilemmas();
            Research();
            Company();
            Products();
        }

        // ------------------------------------------------------------ offers (§10)

        private void Offers()
        {
            foreach (var o in S.Offers.ToList())
            {
                if (o.Accepted) continue;
                var p = G.ProductById(o.ProductId);
                switch (P.Offers)
                {
                    case OfferRule.AcceptAll: Accept(o); break;
                    case OfferRule.Random:
                        if (Rand(0.5)) Accept(o); else if (Rand(0.5)) G.DeclineOffer(o.Id);
                        break;
                    case OfferRule.JudgeEach:
                        if (Wanted(o, p)) Haggle(o); else G.DeclineOffer(o.Id);
                        break;
                    default:
                        if (Wanted(o, p)) Accept(o); else G.DeclineOffer(o.Id);
                        break;
                }
            }
        }

        /// <summary>A sensible judgement of an offer: bulk orders we can fill, liquidators only for real overstock, investors only in trouble.</summary>
        private bool Wanted(Offer o, Product p)
        {
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder:
                    return p != null && p.Stage == (int)ProductStage.OnSale && o.Opening > p.UnitCost * 1.1;
                case OfferType.Liquidator:
                    if (p == null) return false;
                    if (p.Stage == (int)ProductStage.Clearance) return G.WeeksOfStock(p) > 10;
                    if (P.Kind == BotKind.Careless) return false;   // "it will sell"
                    return G.WeeksOfStock(p) > 30;
                default:
                    return G.BelowFloor;
            }
        }

        /// <summary>A bulk order is filled from a batch ordered for it, so the shelves stay stocked (careless and random just take it).</summary>
        private void CoverBulk(Offer o)
        {
            if (o.Type != (int)OfferType.BulkOrder || P.Kind == BotKind.Careless || P.Kind == BotKind.Random) return;
            var p = G.ProductById(o.ProductId);
            if (p == null) return;
            int units = Math.Max(Defs.MinBatch, (int)Math.Ceiling(o.Units / 1000.0) * 1000);
            string err;
            G.OrderBatch(p.Id, units, false, out err);
        }

        private void Accept(Offer o)
        {
            CoverBulk(o);
            OffersAccepted++;
            double units = o.Type == (int)OfferType.BridgeInvestor ? 1 : o.Units;
            OfferCash += units * o.LastCounter;
            G.AcceptOffer(o.Id);
        }

        /// <summary>Judge-each haggling: open 12% over, then step toward the counter by the tone band (§10.2).</summary>
        private void Haggle(Offer o)
        {
            double ask = o.Round == 0 ? o.Opening * 1.12 : 0;
            if (o.Round > 0)
            {
                if (o.Tone.StartsWith("We're close")) { Accept(o); return; }
                double last = o.LastCounter;
                ask = o.Tone.StartsWith("Well above") ? last * 1.04 : last * 1.02;
            }
            if (o.Round >= 3) { Accept(o); return; }
            Asks++;
            double units = o.Type == (int)OfferType.BridgeInvestor ? 1 : o.Units;
            var r = G.Ask(o.Id, ask);
            if (r == AskResult.Accepted) { OffersAccepted++; OfferCash += units * ask; CoverBulk(o); }
            else if (r == AskResult.Walked) Walks++;
        }

        // ------------------------------------------------------------ dilemmas

        private void Dilemmas()
        {
            foreach (var d in S.Dilemmas.ToList())
            {
                int n = G.DilemmaOptions(d).Count;
                int pick;
                if (P.Kind == BotKind.Random) pick = _rng.Int(0, n);
                else if (P.Kind == BotKind.Careless) pick = n - 1;
                else if (d.Type == (int)DilemmaType.DefectStory) pick = 0;
                else if (d.Type == (int)DilemmaType.CrunchRequest) pick = 1;
                else pick = 0;
                if (!G.ChooseDilemma(d.Id, pick)) G.ChooseDilemma(d.Id, n - 1);   // cannot pay: the last option is free
            }
        }

        // ------------------------------------------------------------ research

        private void Research()
        {
            if (G.Year > P.ResearchUntilYear) return;
            if (!S.Bays.Any(b => b.Track < 0)) return;
            var avail = new List<TrackId>();
            for (int t = 0; t < Defs.TrackCount; t++) { string why; if (G.NextTierAvailable((TrackId)t, out why)) avail.Add((TrackId)t); }
            if (P.Research == ResearchRule.Focused) avail = avail.Where(t => P.FocusTracks.Contains(t)).ToList();
            if (avail.Count == 0) return;
            TrackId pick;
            if (P.Research == ResearchRule.Random) { if (!Rand(0.1)) return; pick = avail[_rng.Int(0, avail.Count)]; }
            else pick = avail.OrderBy(t => G.ResearchCash(t, S.Tiers[(int)t] + 1)).First();
            double cost = G.ResearchCash(pick, S.Tiers[(int)pick] + 1);
            if (P.Kind == BotKind.Random && S.Cash < cost) return;
            if (S.Cash - cost < P.Reserve + CommittedSpend() + StockNeed()) return;
            string err;
            G.StartResearch(pick, out err);
        }

        /// <summary>Cash a sensible bot keeps for its next restock: 10 weeks of the current product at its selling rate.</summary>
        private double StockNeed()
        {
            if (P.Kind == BotKind.Careless || P.Kind == BotKind.Random) return 0;
            double need = 0;
            foreach (var p in S.Products)
                if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale) need = Math.Max(need, 10 * SellingRate(p) * p.UnitCost);
            return need;
        }

        /// <summary>Money already promised: the 70% of batches in flight.</summary>
        private double CommittedSpend()
        {
            double c = 0;
            foreach (var p in S.Products) if (p.Owner < 0) foreach (var b in p.Batches) c += b.Remaining;
            return c;
        }

        // ------------------------------------------------------------ company

        private void Company()
        {
            string err;
            double buffer = P.Kind == BotKind.Cautious ? 1_500_000 : 900_000;
            if (P.Kind == BotKind.Random) { if (Rand(0.05)) G.UpgradeFacility(out err); }
            else if (S.Cash > Defs.Facilities[Math.Min(S.Facility, Defs.Facilities.Length - 1)].Cost + buffer + CommittedSpend() + StockNeed()) G.UpgradeFacility(out err);
            if (S.ExpoInviteOpen)
            {
                bool want = P.Kind == BotKind.Random ? Rand(0.3) : P.ExpoStand && S.Cash > 2_000_000 + CommittedSpend() && S.Products.Any(p => p.Owner < 0 && G.OnSale(p));
                if (want) G.BuyExpoStand(0, out err); else if (P.Kind != BotKind.Random) G.SkipExpo();
            }
        }

        // ------------------------------------------------------------ products

        private Product Newest()
        {
            Product n = null;
            foreach (var p in S.Products) if (p.Owner < 0 && p.Stage <= (int)ProductStage.OnSale) n = p;
            return n;
        }

        private void Products()
        {
            string err;
            var mine = S.Products.Where(p => p.Owner < 0).ToList();
            var pending = mine.FirstOrDefault(p => p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready);

            // the newest launched product retires the older ones still on sale
            var onSale = mine.Where(p => p.Stage == (int)ProductStage.OnSale).ToList();
            if (onSale.Count > 1)
                for (int i = 0; i < onSale.Count - 1; i++) G.Discontinue(onSale[i].Id);

            if (pending != null)
            {
                // first batch timed to land when the prototype is ready
                if (pending.Batches.Count == 0 && pending.Stock == 0 && pending.ReadyWeek - S.Week <= G.LeadTime(10000, false))
                {
                    int units = FirstBatch(pending);
                    if (P.Kind != BotKind.Careless && P.Kind != BotKind.Random)
                    {
                        double room = S.Cash - CommittedSpend() + OverdraftUse;
                        double unitCost = G.BatchCost(1000, pending.UnitCost, false) / 1000;
                        units = Math.Max(Defs.MinBatch, Math.Min(units, (int)(room / Math.Max(1, unitCost) / 1000) * 1000));
                    }
                    if (!G.OrderBatch(pending.Id, units, false, out err))
                        G.OrderBatch(pending.Id, Defs.MinBatch, false, out err);
                }
                if (pending.Stage == (int)ProductStage.Ready && !pending.LaunchCommitted)
                {
                    int venue = S.Facility >= 2 && S.Cash > 1_500_000 && P.Kind != BotKind.Cautious ? 2 : 1;
                    double mkt = P.Kind == BotKind.Random ? _rng.Range(0, 10000) : P.Marketing;
                    if (!G.CommitLaunch(pending.Id, pending.Price, venue, mkt, out err))
                        G.CommitLaunch(pending.Id, pending.Price, 0, 0, out err);
                }
            }

            // restock the newest on sale (unless a successor is coming): stock plus batches in flight
            // must cover the lead time and a safety margin at the current selling rate
            var cur = onSale.LastOrDefault();
            int untilNext = pending != null ? Math.Max(0, pending.ReadyWeek - S.Week) + 1 : 999;
            if (cur != null && P.Restock && untilNext > G.LeadTime(10000, false) + 1)
            {
                int lead = G.LeadTime(10000, false);
                double rate = SellingRate(cur);
                if (P.Kind == BotKind.Careless) rate = Math.Max(rate, _launchForecast.TryGetValue(cur.Id, out var lf) ? lf : 0);
                int inFlight = cur.Batches.Sum(b => b.Units);
                double cover = rate > 0 ? (cur.Stock - cur.BulkReserved + inFlight) / rate : 99;
                double trigger = P.Kind == BotKind.Cautious ? lead + 2 : lead + 3;
                if (P.Kind == BotKind.Random) trigger = _rng.Range(0, lead + 4);
                bool allowed = P.Kind == BotKind.Careless || cur.Batches.Count == 0 || P.Kind != BotKind.Cautious && cover < lead;
                if (allowed && cover < trigger && rate > 50)
                {
                    double weeks = P.Kind == BotKind.Random ? _rng.Range(2, 16) : P.BatchWeeks;
                    if (pending != null) weeks = Math.Min(weeks, untilNext + 2);
                    int units = (int)(Math.Round(rate * weeks * P.OrderMult / 1000) * 1000);
                    units = Math.Max(Defs.MinBatch, Math.Min(80000, units));
                    if (P.Kind != BotKind.Careless && P.Kind != BotKind.Random)
                    {
                        // a sensible bot only orders what it can pay for when it lands, allowing for what it has already promised
                        double room = S.Cash - CommittedSpend() + OverdraftUse;
                        double unitCost = G.BatchCost(1000, cur.UnitCost, false) / 1000;
                        units = Math.Min(units, (int)(room / Math.Max(1, unitCost) / 1000) * 1000);
                    }
                    if (units >= Defs.MinBatch) G.OrderBatch(cur.Id, units, false, out err);
                }
            }

            // a new design
            if (pending == null)
            {
                var newest = Newest();
                int age = newest != null && newest.LaunchWeek >= 0 ? S.Week - newest.LaunchWeek : 999;
                bool due = newest == null || age >= P.Cadence;
                // the first device waits for the first research project (the guided opening's Li-ion)
                if (newest == null && P.WaitFirstResearch && S.Week < 12 && S.Bays.Any(b => b.Track >= 0)) due = false;
                if (P.Kind == BotKind.Random) due = newest == null || age >= _rng.Int(20, 60) && Rand(0.2);
                if (due && S.Week < 150 && S.Cash > 200_000 + CommittedSpend()) NewProduct();
            }
        }

        private readonly Dictionary<int, double> _launchForecast = new Dictionary<int, double>();

        /// <summary>Units a week the product would sell with stock: the best of the 4-week average and last week, up 30% after a stock-out.</summary>
        private double SellingRate(Product p)
        {
            double rate = Math.Max(G.AvgUnits(p, 4), p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0);
            // an empty shelf hides demand: remember the best recent week, or the launch forecast
            for (int i = Math.Max(0, p.Weekly.Count - 8); i < p.Weekly.Count; i++) rate = Math.Max(rate, 0.9 * p.Weekly[i]);
            if (rate <= 0 && _launchForecast.TryGetValue(p.Id, out var lf)) rate = lf;
            if (p.Stock - p.BulkReserved <= 0) rate *= 1.3;
            return rate;
        }

        private int FirstBatch(Product p)
        {
            double fc = G.ForecastUnits(p.Design, G.Evaluate(p.Design), p.Price, 0.35, G.RateNow(p.Design, p.Price, p.Id).R);
            _launchForecast[p.Id] = fc;
            double weeks = P.Kind == BotKind.Random ? _rng.Range(2, 20) : P.BatchWeeks;
            int units = (int)(Math.Round(fc * weeks * P.OrderMult / 1000) * 1000);
            return Math.Max(Defs.MinBatch, Math.Min(60000, units));
        }

        /// <summary>How far into the overdraft a sensible bot lets its batch bills take it (the floor is -$750k).</summary>
        private const double OverdraftUse = 400_000;

        public readonly List<Candidate> Designs = new List<Candidate>();

        private void NewProduct()
        {
            Candidate best = null;
            var bands = P.AllBands ? new[] { Band.Value, Band.Mainstream, Band.Flagship } : new[] { Band.Mainstream };
            if (P.Kind == BotKind.Random) bands = new[] { (Band)_rng.Int(0, 3) };
            foreach (var band in bands)
            {
                var c = Designer.Search(G, band, P.Price, P.XTarget, P.Goal, _rng, P.AllBands ? 120 : 200, 120);
                if (c != null && (best == null || c.Score > best.Score)) best = c;
            }
            if (best == null) return;
            var d = G.NewDesign(best.D);
            d.PlannedPrice = best.Price;
            string err;
            var prod = G.StartPrototype(d.Id, out err);
            if (prod == null) { G.DeleteDesign(d.Id); return; }
            Designs.Add(best);
        }
    }
}
