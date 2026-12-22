using System;
using System.Collections.Generic;
using System.Linq;
using DeviceForge.Core;

namespace DeviceForge.Core.Tests.Harness
{
    public enum BotKind
    {
        Greedy, Cautious, Careless, Focused, Random, AcceptAll, JudgeEach,          // the first three years
        Sensible, AllIdeas, AllPhone, Stronger, Leaner, NoResearch, Slow,          // all the way to 2026 (docs/DEPTH.md 11)
        OnlyStronger, OnlyLeaner,                                                  // never buy the other kind at all
        From2007, From2016,                                                        // sensible, in a company that opens later
    }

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
        public LineId[] FocusLines = { LineId.Battery, LineId.Network };
        public int ResearchUntilYear = 9999;      // careless: no research after 2001
        public StepKind? FirstStep;               // Stronger and Leaner buy this kind before anything else that is small
        public bool OnlyStep;                     // and never the other kind
        public int PhonePeople = 1;               // people on each phone
        public double Hires = 1;                  // part of the building it fills with people
        public int StartYear = 2000;
        public bool Long;                         // several lines of phones, ads and orders that grow with the market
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
            if (k >= BotKind.Sensible) { p.Long = true; p.Offers = OfferRule.JudgeEach; p.Cadence = 40; }
            switch (k)
            {
                case BotKind.AllIdeas: p.PhonePeople = 0; break;
                case BotKind.AllPhone: p.PhonePeople = 3; break;
                case BotKind.Stronger: p.FirstStep = StepKind.Stronger; break;
                case BotKind.Leaner: p.FirstStep = StepKind.Leaner; break;
                case BotKind.OnlyStronger: p.FirstStep = StepKind.Stronger; p.OnlyStep = true; break;
                case BotKind.OnlyLeaner: p.FirstStep = StepKind.Leaner; p.OnlyStep = true; break;
                case BotKind.From2007: p.StartYear = 2007; break;
                case BotKind.From2016: p.StartYear = 2016; break;
                case BotKind.NoResearch: p.ResearchUntilYear = 2006; break;
                case BotKind.Slow: p.Hires = 0.6; p.Cadence = 60; break;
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
        /// <summary>What was bought with points: "week key price". And the most weeks in a row with nothing affordable.</summary>
        public readonly List<string> Buys = new List<string>();
        public int Broke, LongestBroke, Extras, Courses;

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
            if (G.EraEndDue) G.AnswerEraEnd(true);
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
            Staff();
            if (G.CanBuyCount() == 0) LongestBroke = Math.Max(LongestBroke, ++Broke); else Broke = 0;
            if (G.Year > P.ResearchUntilYear) return;
            if (P.Research == ResearchRule.Random && !Rand(0.3)) return;
            for (int guard = 0; guard < 12 && (P.Long ? BuyBest() : BuyOne()); guard++) { }
        }

        // ---- the long games: what the cards say about the newest phone decides

        /// <summary>
        /// Buys what gives this company's newest phone most for its points, as the cards show it: stars and dollars, and more when the
        /// shops wait for it. Saves up to six weeks for something better. False when nothing was bought.
        /// </summary>
        private bool BuyBest()
        {
            Upgrade best = null, now = null, goal = null;
            double top = 0, topNow = 0;
            bool lead = S.Tech.Projects.Count < G.ProjectCap && HasLead();
            foreach (var u in Choices())
            {
                if (u.OpensWeek >= 0 || u.Big && (!lead || u.Cash > Spare)) continue;
                double w = WorthOf(u);
                if (w <= 0) continue;
                if (u.Big && Wanted(u) == 0 && w * 3 * Margin * Math.Max(10e6, G.TrailingRevenue()) < u.Cash) continue;      // it has to earn its money back in three years
                double score = w / u.Rp;
                if (P.FirstStep.HasValue && !u.Big && u.Extra < 0 && u.Kind == P.FirstStep.Value) score *= 1000;
                if (u.Key == _goal) goal = u;
                if (score > top) { top = score; best = u; }
                if (u.CanBuy && score > topNow) { topNow = score; now = u; }
            }
            if (goal != null && goal.WeeksAway < 6) best = goal;       // what it has been saving for
            _goal = "";
            if (best == null) return false;
            if (best.CanBuy) return Buy(best);
            if (best.WeeksAway < 6) { _goal = best.Key; return false; }
            return now != null && Buy(now);
        }

        /// <summary>What it could buy this week and what it thinks of it, for looking into one game.</summary>
        public string Explain()
        {
            return string.Join("\n", Choices().Where(u => u.OpensWeek < 0).Select(u => new { u, w = WorthOf(u) }).OrderByDescending(x => x.w / x.u.Rp).Select(x =>
                "   " + x.u.Key.PadRight(16) + " rp " + x.u.Rp.ToString("0") + " cash " + Game.Money(x.u.Cash) + " worth " + x.w.ToString("0.000") + " in " + x.u.WeeksAway.ToString("0.0") + " wk" + (x.u.CanBuy ? " CAN" : "") + (x.u.Cash > Spare ? " no cash" : "") + (x.u.Key == _goal ? " GOAL" : "")));
        }

        private string _goal = "";
        private const double Margin = 0.25;       // of sales, before research

        private IEnumerable<Upgrade> Choices()
        {
            for (int i = 0; i < DeviceForge.Core.Lines.Count; i++)
            {
                var line = (LineId)i;
                var b = G.Big(line, null);
                if (b != null && !S.Tech.Projects.Any(p => p.Line == (int)line)) yield return b;
                foreach (var k in new[] { StepKind.Stronger, StepKind.Leaner, StepKind.Refine })
                {
                    if (P.OnlyStep && k != StepKind.Refine && k != P.FirstStep.Value) continue;
                    var u = G.Small(line, k, null);
                    if (u != null) yield return u;
                }
            }
            foreach (var x in G.ExtraOffers(null)) yield return x;
        }

        private readonly Dictionary<string, KeyValuePair<int, double>> _worth = new Dictionary<string, KeyValuePair<int, double>>();

        /// <summary>More weekly profit as a share, read off the card (kept for eight weeks).</summary>
        private double WorthOf(Upgrade u)
        {
            string key = u.Key + ":" + G.BestGen(u.Line);
            KeyValuePair<int, double> known;
            if (_worth.TryGetValue(key, out known) && S.Week - known.Key < 8) return known.Value;
            var on = Newest() != null ? Newest().Design : S.Designs[0];
            var card = u.Extra >= 0 ? G.ExtraOffers(on).First(x => x.Extra == u.Extra) : u.Big ? G.Big(u.Line, on) : G.Small(u.Line, u.Kind, on);
            var bench = G.Evaluate(on);
            double profit = Math.Max(0.1 * on.PlannedPrice, on.PlannedPrice * (1 - Defs.ChannelCut) - bench.UnitCost);
            double w = 0.9 * card.DStars - card.DCost / profit;
            if (u.Big) w += 0.05;                         // and everything behind it
            if (Wanted(u) > 0) w = Math.Max(w, 0) + 0.5;
            _worth[key] = new KeyValuePair<int, double>(S.Week, w);
            return w;
        }

        // ---- the first three years: cheapest first

        private double Spare { get { return S.Cash - (P.Kind == BotKind.Random ? 0 : P.Reserve + CommittedSpend() + StockNeed()); } }

        /// <summary>
        /// Buys one thing. Breakthroughs first, the ones shops wait for before the cheapest; it saves for one that is under six
        /// weeks away and spends on small upgrades and extras otherwise.
        /// </summary>
        private bool BuyOne()
        {
            var bigs = new List<Upgrade>(); var small = new List<Upgrade>();
            for (int i = 0; i < DeviceForge.Core.Lines.Count; i++)
            {
                var line = (LineId)i;
                if (P.Research == ResearchRule.Focused && !P.FocusLines.Contains(line)) continue;
                var b = G.Big(line, null);
                if (b != null && b.OpensWeek < 0 && !S.Tech.Projects.Any(p => p.Line == i) && b.Cash <= Spare) bigs.Add(b);
                foreach (var k in new[] { StepKind.Stronger, StepKind.Leaner, StepKind.Refine })
                {
                    var u = G.Small(line, k, null);
                    if (u != null) small.Add(u);
                }
            }
            if (P.Research != ResearchRule.Focused) small.AddRange(G.ExtraOffers(null).Where(x => x.OpensWeek < 0));
            if (P.Research == ResearchRule.Random) { small = small.Where(u => u.CanBuy).ToList(); return small.Count > 0 && Buy(small[_rng.Int(0, small.Count)]) || bigs.Count > 0 && Buy(bigs[_rng.Int(0, bigs.Count)]); }

            var want = bigs.OrderByDescending(Wanted).ThenBy(b => b.Rp).FirstOrDefault();
            if (want != null && S.Tech.Projects.Count < G.ProjectCap && HasLead())
            {
                if (want.CanBuy) return Buy(want);
                if (want.WeeksAway < 6) return false;     // save for it
            }
            var next = small.Where(u => u.CanBuy).OrderByDescending(Wanted).ThenBy(u => u.Rp).FirstOrDefault();
            return next != null && Buy(next);
        }

        /// <summary>Something shops expect, now or next year, that this brings nearer.</summary>
        private int Wanted(Upgrade u)
        {
            foreach (var m in Rating.MustHaves)
            {
                if (m.Year > G.Year + 1) continue;
                if (u.Extra >= 0 ? m.Extra == u.Extra : u.Big && m.Line == u.Line && m.Gen > G.BestGen(u.Line)) return 1;
                if (u.Big && m.Name == "Touch" && u.Line == LineId.Body && G.BestGen(LineId.Body) < 6) return 1;
            }
            return 0;
        }

        /// <summary>Every character of the long games opens alike, so that they differ by what they do later and not by a week.</summary>
        private int PhonePeople { get { return P.Long && P.PhonePeople > 1 && !S.Products.Any(p => p.Owner < 0 && p.LaunchWeek >= 0) ? 1 : P.PhonePeople; } }

        private bool HasLead() { return G.SuggestTeam(LineId.Chip, 99).Count > PhonePeople; }

        private bool Buy(Upgrade u)
        {
            string err;
            bool ok;
            if (u.Extra >= 0) { ok = G.BuyExtra(u.Extra, out err); if (ok) Extras++; }
            else if (!u.Big) ok = G.BuyStep(u.Line, u.Kind, out err);
            else
            {
                int n = Math.Max(1, Math.Min(3, (G.SuggestTeam(u.Line, 99).Count - PhonePeople) / Math.Max(1, G.ProjectCap - S.Tech.Projects.Count)));
                ok = G.StartBreakthrough(u.Line, G.SuggestTeam(u.Line, n), out err) || G.StartBreakthrough(u.Line, G.SuggestTeam(u.Line, 1), out err);
            }
            if (ok) Buys.Add(S.Week + " " + (u.Extra >= 0 ? "extra:" + u.Extra : (u.Big ? "big:" : u.Kind + ":") + u.Line + ":" + (u.Big ? G.BestGen(u.Line) + 1 : G.BestGen(u.Line))) + " " + u.Rp.ToString("0"));
            return ok;
        }

        /// <summary>Somebody new when there is room, badges, talents the lab, and in the long games one course at a time when it is small change.</summary>
        private void Staff()
        {
            string err;
            foreach (var p in G.AtTheDoor().OrderByDescending(x => Game.BestValue(x)))
                if (G.TeamSize < G.TeamCap * P.Hires && S.Cash - G.HireFee(p) > P.Reserve + CommittedSpend()) G.Hire(p.Id, out err);
            if (G.Badge(0) == null && S.Cash > 1_000_000) G.SetBadge(G.Team().OrderByDescending(x => x.Skill[0]).First().Id, 0);
            if (G.Badge(1) == null && S.Cash > 1_000_000) G.SetBadge(G.Team().Where(x => x.Badge < 0).OrderByDescending(x => x.Skill[1]).First().Id, 1);
            if (S.Cash - Defs.LabCost(S.LabLevel) > 2 * (P.Reserve + CommittedSpend() + 0.5 * StockNeed())) G.BuyLabLevel(out err);
            foreach (var p in G.Team()) { var c = G.TalentChoices(p.Id); if (c.Length > 0) G.PickTalent(p.Id, c[0]); }
            if (!P.Long || G.Team().Any(p => p.Job == (int)Job.Course)) return;
            foreach (var p in G.Team().Where(p => p.Job == (int)Job.Ideas && p.LastCourseYear != G.Year && Game.BestValue(p) < Defs.SkillMax).OrderByDescending(Game.BestValue))
                if (40 * G.CourseCost(p, Game.BestSkill(p)) < Spare && G.SendToCourse(p.Id, Game.BestSkill(p), out err)) { Courses++; break; }
        }

        /// <summary>Who builds the next phone.</summary>
        private List<int> Builders()
        {
            return PhonePeople == 0 ? null : G.SuggestBuilders().Take(PhonePeople).ToList();
        }

        /// <summary>Cash a sensible bot keeps for its next restock: 10 weeks of the current product at its selling rate.</summary>
        private double StockNeed()
        {
            if (P.Kind == BotKind.Careless || P.Kind == BotKind.Random) return 0;
            double need = 0;
            foreach (var p in S.Products)
                if (p.Owner < 0 && p.Stage == (int)ProductStage.OnSale) need = P.Long ? need + 5 * SellingRate(p) * p.UnitCost : Math.Max(need, 10 * SellingRate(p) * p.UnitCost);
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
            else if (S.Facility < 5 && S.Cash > Defs.Facilities[Math.Min(S.Facility, Defs.Facilities.Length - 1)].Cost + buffer + CommittedSpend() + StockNeed()) G.UpgradeFacility(out err);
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

        /// <summary>Weekly ads: enough to reach a good part of a band's buyers, as the market grows.</summary>
        private double Ads(int band) { return P.Long ? Math.Max(P.Marketing, 0.25 * Market.Demand((Band)band, S.Week)) : P.Marketing; }

        private void Products()
        {
            string err;
            var mine = S.Products.Where(p => p.Owner < 0).ToList();
            var pending = mine.Where(p => p.Stage == (int)ProductStage.Prototyping || p.Stage == (int)ProductStage.Ready).ToList();

            // the newest launched product retires the older ones still on sale: in its band, for a bot with several lines
            var onSale = mine.Where(p => p.Stage == (int)ProductStage.OnSale).ToList();
            for (int i = 0; i < onSale.Count; i++)
                if (onSale.Skip(i + 1).Any(q => !P.Long || q.Band == onSale[i].Band)) G.Discontinue(onSale[i].Id);
            onSale = onSale.Where(p => p.Stage == (int)ProductStage.OnSale).ToList();

            foreach (var p in pending)
            {
                // first batch timed to land when the prototype is ready
                if (p.Batches.Count == 0 && p.Stock == 0 && p.ReadyWeek - S.Week <= G.LeadTime(10000, false))
                {
                    int units = FirstBatch(p);
                    if (P.Kind != BotKind.Careless && P.Kind != BotKind.Random) units = Math.Max(Defs.MinBatch, Math.Min(units, Affordable(p)));
                    if (!G.OrderBatch(p.Id, units, false, out err))
                        G.OrderBatch(p.Id, Defs.MinBatch, false, out err);
                }
                if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                {
                    int venue = S.Facility >= 2 && S.Cash > 1_500_000 && P.Kind != BotKind.Cautious ? 2 : 1;
                    if (P.Long) for (int v = Defs.Venues.Length - 1; v > venue; v--) if (Defs.Venues[v].MinFacility <= S.Facility && Defs.Venues[v].Cost < 0.03 * S.Cash) venue = v;
                    double mkt = P.Kind == BotKind.Random ? _rng.Range(0, 10000) : Ads(p.Band);
                    if (!G.CommitLaunch(p.Id, p.Price, venue, mkt, out err))
                        G.CommitLaunch(p.Id, p.Price, 0, 0, out err);
                }
            }

            // restock what is on sale (unless a successor is coming): stock plus batches in flight
            // must cover the lead time and a safety margin at the current selling rate
            foreach (var cur in P.Long ? onSale : onSale.Skip(Math.Max(0, onSale.Count - 1)).ToList())
            {
                var next = pending.FirstOrDefault(p => !P.Long || p.Band == cur.Band);
                int untilNext = next != null ? Math.Max(0, next.ReadyWeek - S.Week) + 1 : 999;
                if (!P.Restock || untilNext <= G.LeadTime(10000, false) + 1) continue;
                if (P.Long && S.Week - cur.LaunchWeek > 90) continue;                       // it has had its day
                double rate = SellingRate(cur);
                int lead = G.LeadTime(P.Long ? (int)(rate * P.BatchWeeks) : 10000, false);
                if (P.Kind == BotKind.Careless) rate = Math.Max(rate, _launchForecast.TryGetValue(cur.Id, out var lf) ? lf : 0);
                int inFlight = cur.Batches.Sum(b => b.Units);
                double cover = rate > 0 ? (cur.Stock - cur.BulkReserved + inFlight) / rate : 99;
                double trigger = P.Kind == BotKind.Cautious ? lead + 2 : lead + 3;
                if (P.Kind == BotKind.Random) trigger = _rng.Range(0, lead + 4);
                bool allowed = P.Kind == BotKind.Careless || cur.Batches.Count == 0 || P.Kind != BotKind.Cautious && cover < lead;
                if (!allowed || cover >= trigger || rate <= 50) continue;
                double weeks = P.Kind == BotKind.Random ? _rng.Range(2, 16) : P.BatchWeeks;
                if (next != null) weeks = Math.Min(weeks, untilNext + 2);
                int units = (int)(Math.Round(rate * weeks * P.OrderMult / 1000) * 1000);
                units = Math.Max(Defs.MinBatch, Math.Min(P.Long ? 5_000_000 : 80_000, units));
                // a sensible bot only orders what it can pay for when it lands, allowing for what it has already promised
                if (P.Kind != BotKind.Careless && P.Kind != BotKind.Random) units = Math.Min(units, Affordable(cur));
                if (units >= Defs.MinBatch) G.OrderBatch(cur.Id, units, false, out err);
            }

            // a new design
            if (pending.Count < (P.Long ? G.PhoneCap : 1))
            {
                var newest = Newest();
                int age = newest != null && newest.LaunchWeek >= 0 ? S.Week - newest.LaunchWeek : 999;
                bool due = newest == null || age >= P.Cadence;
                // the first device waits for the first research project (the guided opening's Li-ion)
                if (newest == null && P.WaitFirstResearch && S.Week < 12 && S.Tech.Projects.Count > 0) due = false;
                if (P.Kind == BotKind.Random) due = newest == null || age >= _rng.Int(20, 60) && Rand(0.2);
                var bands = P.AllBands ? new List<Band> { Band.Value, Band.Mainstream, Band.Flagship } : new List<Band> { Band.Mainstream };
                if (P.Kind == BotKind.Random) bands = new List<Band> { (Band)_rng.Int(0, 3) };
                if (P.Long && newest != null)
                {
                    // one line of phones in the garage, two in the workshop, one a band from the studio on
                    int lines = Math.Min(3, S.Facility);
                    var held = mine.Where(p => p.Stage <= (int)ProductStage.OnSale).Select(p => p.Band).Distinct().ToList();
                    bands = bands.Where(b =>
                    {
                        var last = mine.LastOrDefault(p => p.Band == (int)b && p.Stage <= (int)ProductStage.OnSale);
                        if (last == null) return held.Count < lines && age >= 6;
                        return last.LaunchWeek >= 0 && S.Week - last.LaunchWeek >= P.Cadence || last.LaunchWeek >= 0 && last.Reff < 4 && S.Week - last.LaunchWeek >= P.Cadence / 2;
                    }).ToList();
                    due = bands.Count > 0;
                    // the garage may change bands
                    if (due && lines == 1 && held.Count == 1) bands = new List<Band> { Band.Value, Band.Mainstream, Band.Flagship };
                }
                if (due && S.Cash > (P.Long ? 0.02 * G.TrailingRevenue() : 0) + 200_000 + CommittedSpend()) NewProduct(bands);
            }
        }

        private int Affordable(Product p)
        {
            double room = S.Cash - CommittedSpend() + OverdraftUse;
            double unitCost = G.BatchCost(1000, p.UnitCost, false) / 1000;
            return (int)(Math.Min(2e9, room / Math.Max(1, unitCost)) / 1000) * 1000;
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
            return Math.Max(Defs.MinBatch, Math.Min(P.Long ? 5_000_000 : 60_000, units));
        }

        /// <summary>How far into the overdraft a sensible bot lets its batch bills take it (the floor is -$750k).</summary>
        private const double OverdraftUse = 400_000;

        public readonly List<Candidate> Designs = new List<Candidate>();

        private void NewProduct(List<Band> bands)
        {
            Candidate best = null;
            foreach (var band in bands)
            {
                var c = Designer.Search(G, band, P.Price, P.XTarget, P.Goal, _rng, P.AllBands ? 120 : 200, P.Long && G.Year >= 2003 ? 300 : 120);
                if (c != null && (best == null || c.Score > best.Score)) best = c;
            }
            if (best == null) return;
            // the forecast says nobody would want it: not while something else is on sale
            if (P.Long && (best.Score <= 0 || best.Rv.R < 4.5) && S.Products.Any(p => p.Owner < 0 && p.Stage == (int)ProductStage.OnSale)) return;
            var d = G.NewDesign(best.D);
            d.PlannedPrice = best.Price;
            var last = S.Products.LastOrDefault(p => p.Owner < 0 && p.Band == (int)best.Band);
            if (P.Long && last != null) d.PredecessorId = last.Id;
            string err;
            var prod = P.Long ? G.StartPrototype(d.Id, Builders(), out err) : G.StartPrototype(d.Id, out err);
            if (prod == null) { G.DeleteDesign(d.Id); return; }
            Designs.Add(best);
        }
    }
}
