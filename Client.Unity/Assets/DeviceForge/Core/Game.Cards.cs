using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    // Event cards (§10.3): which card comes, what each option does, and how a choice comes back.
    public sealed partial class Game
    {
        public sealed class DilemmaOption
        {
            public string Label;                 // on the button
            public string Short;                 // one to three words
            public string Detail;                // one sentence behind a tap
            public string Picture = "";          // opt_<key>
            public double Cost;
            public double Odds = 1;              // under 1: the chance that the maybes below happen
            public List<CardEffect> Effects = new List<CardEffect>();
            public bool Available = true;
            public string WhyNot = "";
            // outcome lines, and the weeks until the choice comes back
            internal string Then = "", IfLuck = "";
            internal bool LuckIsGood;
            internal int Follow;
        }

        /// <summary>A phone with more defects than this makes the papers after a few weeks on sale.</summary>
        public const double DefectStoryRate = 0.05;
        public const int DefectStoryWeeks = 5;

        /// <summary>What the last ChooseDilemma led to (null before the first).</summary>
        public CardOutcome LastCardOutcome { get; private set; }

        /// <summary>The newest answer the player gave to a card of this type, or null. Its Option is never -1.</summary>
        public CardRecord LastCard(DilemmaType t)
        {
            for (int i = S.CardLog.Count - 1; i >= 0; i--) if (S.CardLog[i].Type == (int)t && S.CardLog[i].Option >= 0) return S.CardLog[i];
            return null;
        }

        private int TimesSeen(DilemmaType t, int productId = -1, int year = -1)
        {
            int n = 0;
            foreach (var r in S.CardLog)
                if (r.Type == (int)t && (productId < 0 || r.ProductId == productId) && (year < 0 || Market.YearOf(r.Week) == year)) n++;
            return n;
        }

        /// <summary>The player phone that sells the most now, or null.</summary>
        private Product Seller()
        {
            Product best = null; double most = -1;
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0 || p.Stage != (int)ProductStage.OnSale) continue;
                double u = AvgUnits(p, 4);
                if (u > most) { most = u; best = p; }
            }
            return best;
        }

        // ---------------------------------------------------------------- which card

        private struct Drawn { public DilemmaType Type; public int ProductId; public double Weight; }

        /// <summary>Every card that could come this week, with its weight: base, how well it fits, and how new it is to this company.</summary>
        private List<Drawn> CardsNow()
        {
            var list = new List<Drawn>();
            int year = Year, woy = WeekOfYear;
            Action<DilemmaType, int, double> add = (t, product, fit) =>
            {
                var def = Cards.Of(t);
                if (fit <= 0 || !Cards.Fits(def, year)) return;
                bool perProduct = t == DilemmaType.DefectStory || t == DilemmaType.CrunchRequest;
                if (perProduct ? TimesSeen(t, product) > 0 : TimesSeen(t, -1, year) > 0) return;
                if (def.Once && TimesSeen(t) > 0) return;
                double novelty = perProduct || t == DilemmaType.ExamPromo ? 1 : 1.0 / (1 + 3 * TimesSeen(t));
                list.Add(new Drawn { Type = t, ProductId = product, Weight = def.Weight * fit * novelty });
            };
            Product launched = null;                      // the company's first phone
            Product flying = null;                        // one with a batch on the way
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0) continue;
                if (launched == null && p.LaunchWeek >= 0) launched = p;
                if (p.Stage == (int)ProductStage.OnSale && p.Batches.Count > 0) flying = p;
                if (OnSale(p) && p.DefectRate > DefectStoryRate && S.Week - p.LaunchWeek >= DefectStoryWeeks) add(DilemmaType.DefectStory, p.Id, 1);
                if (p.Stage == (int)ProductStage.Prototyping && p.ReadyWeek - S.Week <= 3 && p.ReadyWeek - S.Week >= 1 && RivalDueInBand(p)) add(DilemmaType.CrunchRequest, p.Id, 1);
            }
            var top = Seller();
            if (top == null) return list;
            int weeksOn = S.Week - top.LaunchWeek;
            bool stocked = top.Stock > top.BulkReserved;
            if (top.Band <= 1 && woy >= 30 && woy <= 34) add(DilemmaType.ExamPromo, top.Id, 1);

            add(DilemmaType.RadioJingle, top.Id, 1);
            add(DilemmaType.LostPhone, top.Id, top.Units >= 2000 ? 1 : 0);
            add(DilemmaType.CellSale, top.Id, 1);
            add(DilemmaType.PocketGame, top.Id, 1);

            add(DilemmaType.OlderHands, top.Id, top.Band <= 1 ? 1 : 0.5);
            add(DilemmaType.FilmCrew, top.Id, 1);
            add(DilemmaType.JobOffer, -1, Wanted(0) != null ? 1 : 0);
            add(DilemmaType.TuneCraze, top.Id, top.Units >= 5000 ? 1 : 0);
            if (flying != null) add(DilemmaType.PartsJam, flying.Id, 1);

            add(DilemmaType.ColdTest, top.Id, stocked ? (woy <= 12 || woy >= 40 ? 2 : 0.6) : 0);
            add(DilemmaType.ColourTalk, top.Id, woy <= 24 ? 1.2 : 0);   // early enough for the promise to come due in the story
            add(DilemmaType.MuseumShelf, launched.Id, S.Week - launched.LaunchWeek >= 52 ? 1.2 : 0);
            add(DilemmaType.TakeBack, top.Id, 1);
            add(DilemmaType.BadChargers, top.Id, weeksOn >= 8 ? 1 : 0);

            add(DilemmaType.PictureCraze, top.Id, UsedGen(top.Design, LineId.Camera) > 0 ? 1 : 0);   // on the board, not only invented
            add(DilemmaType.QuietTrain, top.Id, 1);
            add(DilemmaType.AppKid, top.Id, top.Design.SoftwareTier >= 6 ? 1 : 0);
            add(DilemmaType.FlatBattery, top.Id, woy >= 20 && woy <= 38 ? 2 : 0);
            add(DilemmaType.BentPhone, top.Id, top.Design.T < 10 ? 1 : 0);
            add(DilemmaType.OldSlow, top.Id, S.Week - launched.LaunchWeek >= 104 ? 1 : 0);
            add(DilemmaType.HomeYear, top.Id, TeamSize > 0 ? 1 : 0);
            add(DilemmaType.RepairDay, top.Id, 1);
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
            foreach (var r in S.CardLog) if (r.FollowWeek > 0 && S.Week >= r.FollowWeek) { r.FollowWeek = 0; FollowUp(r); }
            for (int i = S.Dilemmas.Count - 1; i >= 0; i--)
                if (S.Week > S.Dilemmas[i].Deadline) Resolve(S.Dilemmas[i], DefaultOption(S.Dilemmas[i]));
            if (S.Week < 20 || GentleStart) return;
            if (S.Week - S.LastDilemmaWeek < 8 || S.Dilemmas.Count > 0) return;
            var cards = CardsNow();
            if (cards.Count == 0) return;
            bool first = S.CardLog.Count == 0;
            if (!first && !_rng.Chance(0.25)) return;
            double total = 0;
            foreach (var c in cards) total += c.Weight;
            double pick = _rng.Next() * total;
            var drawn = cards[cards.Count - 1];
            foreach (var c in cards) { pick -= c.Weight; if (pick < 0) { drawn = c; break; } }
            Spawn(drawn.Type, drawn.ProductId);
        }

        /// <summary>What happens to a card nobody answers: the free way out. A job offer is matched, so nobody is lost by waiting.</summary>
        public int DefaultOption(Dilemma d) { return d.Type == (int)DilemmaType.JobOffer ? 0 : DilemmaOptions(d).Count - 1; }

        /// <summary>Whom a rival would call: somebody beside the founder who is not tied up. The same one for the same number.</summary>
        private Person Wanted(int number)
        {
            var l = new List<Person>();
            foreach (var p in S.People.All) if (p.Here && p.Id != 0 && HeldWeeks(p) == 0) l.Add(p);
            return l.Count == 0 ? null : l[SideDice(4, number).Int(0, l.Count)];
        }

        /// <summary>The person a job offer is about; null when they are gone.</summary>
        public Person OfferedTo(Dilemma d)
        {
            var p = d.PersonId >= 0 ? PersonById(d.PersonId) : Wanted(d.Id);   // an old card named nobody
            return p != null && p.Here && p.Id != 0 ? p : null;   // nobody calls the founder away
        }

        private bool RivalDueInBand(Product p)
        {
            foreach (var rs in S.Rivals) if (!rs.Bankrupt && rs.NextRelease - S.Week <= 8 && rs.NextRelease >= S.Week) return true;
            return false;
        }

        private void Spawn(DilemmaType t, int productId)
        {
            var p = ProductById(productId);
            var d = new Dilemma
            {
                Id = S.NextId++, Type = (int)t, ProductId = productId, CreatedWeek = S.Week, Deadline = S.Week + 2,
                // a bigger company faces bigger bills: x1 up to $6M a year, x5 at the most in the first chapter
                Scale = Math.Round(Rating.Clamp(TrailingRevenue() / 6_000_000, 1, Year <= FirstEraEnd ? 5 : 60), 1),
                Variant = t == DilemmaType.ExamPromo ? Math.Min(2, TimesSeen(t)) : 0,
            };
            if (t == DilemmaType.JobOffer) { var who = Wanted(d.Id); if (who != null) d.PersonId = who.Id; }
            d.Text = CardText(d, p);
            S.Dilemmas.Add(d);
            S.LastDilemmaWeek = S.Week;
            Emit(EventKind.DilemmaNew, d.Text, productId, d.Id);
        }

        /// <summary>
        /// For the test finger only: puts one kind of card on the table now, about the best seller, so that every choice of every card can
        /// be touched. False when it makes no sense in this company or a card is waiting. Rolls none of the game's dice.
        /// </summary>
        public bool OpenCard(DilemmaType t)
        {
            if (S.Dilemmas.Count > 0 || (int)t < 0 || (int)t > (int)DilemmaType.RepairDay) return false;
            var p = Seller();
            if (t == DilemmaType.CrunchRequest) p = S.Products.Find(x => x.Owner < 0 && x.Stage == (int)ProductStage.Prototyping);
            else if (t == DilemmaType.PartsJam) p = S.Products.Find(x => x.Owner < 0 && x.Stage == (int)ProductStage.OnSale && x.Batches.Count > 0);
            else if (t == DilemmaType.PictureCraze && p != null && UsedGen(p.Design, LineId.Camera) == 0) p = null;
            if (t == DilemmaType.JobOffer ? Wanted(0) == null : p == null) return false;
            Spawn(t, t == DilemmaType.JobOffer ? -1 : p.Id);
            return true;
        }

        private string CardText(Dilemma d, Product p)
        {
            string name = p != null ? p.Name : "phone";
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory: return "A paper found that " + (p != null ? (p.DefectRate * 100).ToString("0") : "?") + "% of " + name + " phones fail in a month. What now?";
                case DilemmaType.CrunchRequest: return "The team can finish the " + name + " two weeks early by working weekends. A rival launches soon.";
                case DilemmaType.ExamPromo:
                {
                    if (d.Variant == 0) return "Students want a first phone. Will the " + name + " be cheaper for them?";
                    var last = LastCard(DilemmaType.ExamPromo);
                    string then = last == null ? "" : last.Option == 0 ? " Last time you gave a discount." : last.Text.Contains("schools") ? " Last time you helped the schools." : " Last time you said no.";
                    return (d.Variant == 1 ? "Exams again." : "Exams, and teachers complain about ringing.") + then + " What about the " + name + "?";
                }
                case DilemmaType.RadioJingle: return "A night DJ loves the tune the " + name + " plays when it wakes. He wants it for his show.";
                case DilemmaType.LostPhone: return "A driver found a lost " + name + " on his bus. It rang for three days until he found the owner.";
                case DilemmaType.CellSale: return "A trader is closing down. He sells good batteries for half the price, today only.";
                case DilemmaType.PocketGame: return "Your engineers hid a tiny maze game in the " + name + ". The whole garage is playing it.";
                case DilemmaType.OlderHands: return "A shop says its older customers love the " + name + ", but the keys are too small for them.";
                case DilemmaType.FilmCrew: return "A TV crew wants to film how the " + name + " is made. All of it.";
                case DilemmaType.JobOffer:
                {
                    var who = OfferedTo(d);
                    return "A rival offers " + (who != null ? who.Name : "one of your people") + " a big desk and more pay.";
                }
                case DilemmaType.PictureCraze: return "Everybody sends pictures now. A phone network wants the " + name + " in its big advert.";
                case DilemmaType.QuietTrain: return "One loud " + name + ", and the whole train hears the call. Travellers complain.";
                case DilemmaType.AppKid: return "A schoolgirl wrote a little game for the " + name + ". Half the country plays it.";
                case DilemmaType.FlatBattery: return "At the festival everybody queues for one socket. Many of them hold a " + name + ".";
                case DilemmaType.BentPhone: return "In a video a " + name + " bends in a tight pocket. Millions have watched it.";
                case DilemmaType.OldSlow: return "\"Do they slow my old phone, so I buy a new one?\" People ask it everywhere.";
                case DilemmaType.HomeYear: return "Everybody works from home this year. The lab is dark, and your team misses its tools.";
                case DilemmaType.RepairDay: return "A repair club mends old phones for free. It asks you for spare parts.";
                case DilemmaType.TuneCraze: return "Kids hum the " + name + " tune at every bus stop. They want more tunes.";
                case DilemmaType.PartsJam: return "The port is full. Your " + name + " boxes sit on a ship and cannot land.";
                case DilemmaType.ColdTest: return "A magazine freezes phones in ice to see which one still rings. Is the " + name + " in?";
                case DilemmaType.ColourTalk: return "Everybody talks about colour screens. A reporter asks when yours is coming.";
                case DilemmaType.MuseumShelf: return "The city museum wants the very first " + name + " for its new hall.";
                case DilemmaType.TakeBack: return "Old phones fill the drawers of the town. People ask what you will do about it.";
                case DilemmaType.BadChargers: return "Cheap copies of your charger start to smoke. Owners blame the " + name + ".";
            }
            return "";
        }

        // ---------------------------------------------------------------- what the options do

        private static string Signed(double v, string text) { return (v < 0 ? "\u2212" : "+") + text; }

        private static CardEffect Fx(EffectKind k, double amount, double odds = 1)
        {
            double a = Math.Abs(amount);
            string text; bool good = amount >= 0;
            switch (k)
            {
                case EffectKind.Cash: text = Signed(amount, Money(a)); break;
                case EffectKind.Research: text = Signed(amount, a.ToString("0") + " RP"); break;
                case EffectKind.Time: text = Signed(amount, a.ToString("0") + " wk"); good = amount < 0; break;
                case EffectKind.Skill: text = Signed(amount, a.ToString("0.#")); break;
                case EffectKind.Pay: text = Signed(amount, (a * 100).ToString("0") + "%"); good = amount < 0; break;
                case EffectKind.Leaves: text = Signed(-a, "1"); good = false; break;
                case EffectKind.Reputation: text = Signed(amount, a.ToString("0.0")); break;
                case EffectKind.Nothing: text = ""; good = true; break;
                case EffectKind.UnitCost: text = Signed(amount, (a * 100).ToString("0") + "%"); good = amount < 0; break;
                default: text = Signed(amount, (a * 100).ToString("0") + "%"); break;
            }
            return new CardEffect { Kind = k, Amount = amount, Odds = odds, Text = text, Good = good };
        }

        private DilemmaOption Opt(string key, string label, string brief, string detail, params CardEffect[] fx)
        {
            var o = new DilemmaOption { Label = label, Short = brief, Detail = detail, Picture = "opt_" + key };
            foreach (var f in fx)
            {
                o.Effects.Add(f);
                if (f.Odds < 1) o.Odds = f.Odds; else if (f.Kind == EffectKind.Cash && f.Amount < 0) o.Cost -= f.Amount;
            }
            if (o.Effects.Count == 0) o.Effects.Add(Fx(EffectKind.Nothing, 0));
            return o;
        }

        private static DilemmaOption Says(DilemmaOption o, string then, string luck = "", bool luckIsGood = false, int follow = 0)
        {
            o.Then = then; o.IfLuck = luck; o.LuckIsGood = luckIsGood; o.Follow = follow;
            return o;
        }

        private static double YearPoints(int year) { double t = year - Defs.StartYear; return 40 + 18 * t + 1.6 * t * t; }

        /// <summary>The hours the ice test needs: a phone at this or better always passes.</summary>
        public const double ColdTestHours = 11;

        /// <summary>
        /// The options of a card, a free way out last. Every cost and every chance is on the option; an option the
        /// company cannot pay for is listed but not Available.
        /// </summary>
        public List<DilemmaOption> DilemmaOptions(Dilemma d)
        {
            var l = new List<DilemmaOption>();
            var p = ProductById(d.ProductId);
            string name = p != null ? p.Name : "phone";
            double scale = d.Scale > 0 ? d.Scale : 1;
            Func<double, CardEffect> pay = v => Fx(EffectKind.Cash, -Math.Round(v * scale / 1000) * 1000);
            // research grows dearer after 2002, so what a card teaches grows with it
            Func<double, CardEffect> learn = v => Fx(EffectKind.Research, Math.Round(v * Math.Max(1, YearPoints(Year) / YearPoints(FirstEraEnd))));
            switch ((DilemmaType)d.Type)
            {
                case DilemmaType.DefectStory:
                {
                    double recall = p != null ? p.Units * 0.25 * p.UnitCost : 0;
                    l.Add(Says(Opt("recall", "Recall", "Recall", "Everybody with a bad phone gets a new one. Buyers remember that.", Fx(EffectKind.Cash, -recall), Fx(EffectKind.Loyalty, 0.02)), "You took the bad phones back. The papers call you honest."));
                    l.Add(Says(Opt("repair", "Repair programme", "Repair", "Half the price. It may look half-hearted.", Fx(EffectKind.Cash, -recall / 2), Fx(EffectKind.Loyalty, -0.1, 0.5)), "The repairs went well.", "Owners call the repairs half-hearted."));
                    l.Add(Says(Opt("deny", "Deny", "Deny it", "Free, unless the truth comes out. Then your next launch feels it.", Fx(EffectKind.Loyalty, -0.1, 0.4), Fx(EffectKind.Reputation, -0.5, 0.4)), "The story went away.", "The truth came out. Your next launch will feel it."));
                    break;
                }
                case DilemmaType.CrunchRequest:
                    l.Add(Says(Opt("crunch", "Crunch", "Work late", "Ready sooner, but the team is tired for 12 weeks." + (HasTrait("Night Owl") ? " Your Night Owl halves it." : ""), Fx(EffectKind.Time, -2), Fx(EffectKind.Morale, -CrunchRpMorale)), "The lights stay on all weekend."));
                    l.Add(Says(Opt("rest", "Hold", "Keep calm", "Keep the plan."), "The team went home on Friday."));
                    break;
                case DilemmaType.ExamPromo:
                    l.Add(Says(Opt("discount", "Student discount", "Discount", "10% off for six weeks. More young people get to know you.", Fx(EffectKind.Price, -0.10), Fx(EffectKind.Awareness, 0.04)), "Students queue for the " + name + "."));
                    if (d.Variant == 1) l.Add(Says(Opt("school", "Phones for schools", "Help schools", "Give a box of phones to the schools in town.", pay(20_000), Fx(EffectKind.Loyalty, 0.03)), "The schools say thank you. So do the parents."));
                    if (d.Variant >= 2) l.Add(Says(Opt("quiet", "A quiet mode", "Quiet mode", "One key makes the phone silent. Teachers will love you.", pay(25_000), Fx(EffectKind.Loyalty, 0.04)), "One key, and it is silent. Teachers tell everybody."));
                    l.Add(Says(Opt("skip", "Skip", "Not this time", "Nothing changes."), "The students bought something else."));
                    break;

                case DilemmaType.RadioJingle:
                    l.Add(Says(Opt("gift", "Give it to him", "Free tune", "The whole town hears it every night.", Fx(EffectKind.Awareness, 0.05)), "Every night at ten the town hears your tune."));
                    l.Add(Says(Opt("sell", "Ask for money", "Sell it", "Quick cash. He plays it a little less.", Fx(EffectKind.Cash, 15_000), Fx(EffectKind.Awareness, 0.01)), "He paid, and plays it on Sundays."));
                    l.Add(Says(Opt("skip", "Keep it", "No, thanks", "Nothing changes."), "The tune stays yours alone."));
                    break;
                case DilemmaType.LostPhone:
                    l.Add(Says(Opt("newspaper", "Tell the papers", "Tell everyone", "Three days on one battery is a good story.", pay(10_000), Fx(EffectKind.Awareness, 0.05)), "THREE DAYS ON A BUS, says the headline."));
                    l.Add(Says(Opt("gift", "Thank the driver", "A gift", "Send him a new phone. No cameras.", pay(1_000), Fx(EffectKind.Loyalty, 0.02)), "He opened the box and laughed.", "", false, 10));
                    l.Add(Says(Opt("skip", "Let it be", "Do nothing", "Nothing changes."), "The owner is happy. That is enough."));
                    break;
                case DilemmaType.CellSale:
                    l.Add(Says(Opt("buy", "Buy them all", "Buy all", "Every box you order in the next 26 weeks is cheaper.", pay(40_000), Fx(EffectKind.UnitCost, -0.07)), "The garage is full of batteries. New boxes cost less."));
                    l.Add(Says(Opt("test", "Buy a few to test", "Take a few", "Your lab learns from them.", pay(6_000), learn(6)), "The lab took them apart and learned something."));
                    l.Add(Says(Opt("skip", "Walk away", "No, thanks", "Nothing changes."), "Somebody else got the batteries."));
                    break;
                case DilemmaType.PocketGame:
                    l.Add(Says(Opt("game", "Tell everybody", "Show it off", "Buyers will want to play. The team is proud.", Fx(EffectKind.Awareness, 0.04), Fx(EffectKind.Morale, 0.05)), "The maze is all over the school yards."));
                    l.Add(Says(Opt("polish", "Make it better", "Polish it", "Pay for a real artist. Owners will love it.", pay(20_000), Fx(EffectKind.Loyalty, 0.04)), "Owners play it on every bus."));
                    l.Add(Says(Opt("work", "Back to work", "Work first", "The lab gets its evenings back. The team sulks.", learn(8), Fx(EffectKind.Morale, -0.05)), "The game is gone. The lab is quiet."));
                    break;

                case DilemmaType.OlderHands:
                    l.Add(Says(Opt("bigkeys", "Make big keys", "Big keys", "A small run with big keys. The shop pays when it has sold them.", pay(30_000), Fx(EffectKind.Loyalty, 0.03)), "The first box of big-key phones is on its way.", "", false, 12));
                    l.Add(Says(Opt("lesson", "Teach a class", "Free class", "An engineer spends Saturdays in the shop.", Fx(EffectKind.Awareness, 0.03), Fx(EffectKind.Morale, -0.03)), "Saturday class: how to send a message."));
                    l.Add(Says(Opt("skip", "Say sorry", "Not now", "Nothing changes."), "The shop understands."));
                    break;
                case DilemmaType.FilmCrew:
                    l.Add(Says(Opt("open", "Open every door", "Show all", "A great film, if the garage looks good on camera.", Fx(EffectKind.Awareness, 0.07), Fx(EffectKind.Loyalty, -0.04, 0.35)), "Everybody saw your garage. Everybody liked it.", "Everybody saw your garage, and the mess in it."));
                    l.Add(Says(Opt("script", "Plan every scene", "Rehearse", "Safe, tidy and a little dull.", pay(25_000), Fx(EffectKind.Awareness, 0.04)), "A tidy film about a tidy garage."));
                    l.Add(Says(Opt("skip", "No cameras", "No filming", "Nothing changes."), "The crew filmed the bakery next door."));
                    break;
                case DilemmaType.JobOffer:
                {
                    var who = OfferedTo(d);
                    string first = who != null ? FirstName(who) : "They";
                    var skill = CourseFor(who);
                    l.Add(Says(Opt("raise", "Match the offer", "More pay", first + " stays, for a fifth more pay from now on.", Fx(EffectKind.Pay, Defs.MatchedPay - 1)), first + " stays, and brings cake."));
                    var course = Opt("teach", "Offer a course", "Learning", "Four weeks at school, and one more point of " + Defs.SkillNames[(int)skill] + ".", Fx(EffectKind.Cash, -CourseCost(who, skill)), Fx(EffectKind.Skill, 1));
                    if (who != null && HeldWeeks(who) > 0) { course.Available = false; course.WhyNot = first + " is busy now"; }
                    else if (who != null && who.Skill[(int)skill] >= Defs.SkillMax) { course.Available = false; course.WhyNot = first + " knows it all"; }
                    l.Add(Says(course, first + " packs a pencil case, and stays."));
                    l.Add(Says(Opt("handshake", "Wish them well", "Good luck", "One desk gets empty. People like how you say goodbye.", Fx(EffectKind.Leaves, 1), Fx(EffectKind.Loyalty, 0.02)), first + " waves from the door. Everybody waves back."));
                    break;
                }
                case DilemmaType.TuneCraze:
                    l.Add(Says(Opt("free", "Let them make tunes", "Free tunes", "Owners write their own and share them.", pay(30_000), Fx(EffectKind.Loyalty, 0.05)), "Every phone sings something else now."));
                    l.Add(Says(Opt("sell", "Sell tunes", "Sell them", "Good money. Some owners grumble.", Fx(EffectKind.Cash, p != null ? Math.Round(Math.Min(400_000, p.Units * 0.8) / 1000) * 1000 : 10_000), Fx(EffectKind.Loyalty, -0.03)), "The tune shop is open. The coins roll in."));
                    l.Add(Says(Opt("skip", "It will pass", "Ignore", "Nothing changes."), "It passed."));
                    break;
                case DilemmaType.PartsJam:
                    l.Add(Says(Opt("plane", "Send a plane", "By plane", "Expensive, but the boxes come on time.", pay(35_000)), "The boxes flew over the queue."));
                    l.Add(Says(Opt("truck", "Fetch them yourself", "By van", "The team drives all night. One week late.", Fx(EffectKind.Time, 1), Fx(EffectKind.Morale, -0.04)), "Sandwiches, a van, and a very long night."));
                    l.Add(Says(Opt("wait", "Wait", "Wait", "Free, and three weeks late.", Fx(EffectKind.Time, 3)), "The ship waits. So do your buyers."));
                    break;

                case DilemmaType.ColdTest:
                {
                    double hours = p != null ? Evaluate(p.Design).Hours : 0;
                    bool sure = hours >= ColdTestHours;
                    double win = sure ? 1 : Rating.Clamp(0.15 + 0.07 * hours, 0.2, 0.9);
                    string detail = "Your battery lasts " + hours.ToString("0") + " hours. " + (sure ? "It will make it." : ColdTestHours.ToString("0") + " would be safe.");
                    var enter = Opt("ice", "Freeze it", "Take the test", detail, Fx(EffectKind.Awareness, 0.08, win));
                    l.Add(Says(enter, sure ? "It rang inside the ice! The photo is everywhere." : "It died in the ice. Nobody laughed. Much.", "It rang inside the ice! The photo is everywhere.", true));
                    l.Add(Says(Opt("coat", "Give it a coat", "Warm coat", "Sell a little wool coat for phones. Funny, and it works.", pay(20_000), Fx(EffectKind.Awareness, 0.04)), "A phone in a woolly coat. People smile."));
                    l.Add(Says(Opt("skip", "Stay warm", "No test", "Nothing changes."), "Others froze. You stayed in."));
                    break;
                }
                case DilemmaType.ColourTalk:
                    l.Add(Says(Opt("promise", "Promise one", "Promise", "Everybody listens. You have " + ColourPromiseWeeks + " weeks to sell a colour phone.", Fx(EffectKind.Awareness, 0.06)), "You said it on the record. The clock is ticking.", "", false, ColourPromiseWeeks));
                    l.Add(Says(Opt("lab", "Pay the lab", "Research it", "Say nothing, and learn faster.", pay(40_000), learn(15)), "The lab lights are colourful tonight."));
                    l.Add(Says(Opt("grey", "Grey is fine", "Stay grey", "Fans of long battery life agree.", Fx(EffectKind.Loyalty, 0.01)), "Grey never runs empty, you said."));
                    break;
                case DilemmaType.MuseumShelf:
                    l.Add(Says(Opt("museum", "Give them number one", "Give it", "The first one ever, behind glass.", Fx(EffectKind.Loyalty, 0.04), Fx(EffectKind.Morale, 0.05)), "Number one sits on a red cushion now."));
                    l.Add(Says(Opt("reissue", "Make a birthday edition", "Special run", "Numbered boxes for the fans.", Fx(EffectKind.Cash, Math.Round(45_000 * scale / 1000) * 1000), Fx(EffectKind.Loyalty, -0.01)), "Two thousand numbered boxes, gone in a day."));
                    l.Add(Says(Opt("skip", "Keep it", "It stays here", "Nothing changes."), "It stays on your own shelf."));
                    break;
                case DilemmaType.TakeBack:
                    l.Add(Says(Opt("recycle", "Take them all back", "Take back", "A green box in every shop.", pay(40_000), Fx(EffectKind.Loyalty, 0.05)), "Green boxes everywhere, with your name on them."));
                    l.Add(Says(Opt("reuse", "Learn from them", "Open them up", "Take the rivals' old phones apart.", pay(10_000), learn(10)), "So that is how they did it!"));
                    l.Add(Says(Opt("skip", "Not our job", "Say no", "Free. Some people will mind.", Fx(EffectKind.Loyalty, -0.02, 0.5)), "Nobody asked again.", "The town minded."));
                    break;
                case DilemmaType.BadChargers:
                    l.Add(Says(Opt("swap", "Swap them for real ones", "Swap free", "Bring a bad one, get a good one.", pay(45_000), Fx(EffectKind.Loyalty, 0.05)), "Long queues, and a lot of thank-yous."));
                    l.Add(Says(Opt("warn", "Warn everybody", "Warn them", "A poster in every shop.", pay(12_000), Fx(EffectKind.Loyalty, 0.01)), "The poster shows a sad, smoky socket."));
                    l.Add(Says(Opt("skip", "They are not ours", "Look away", "Free. Owners may blame you.", Fx(EffectKind.Loyalty, -0.05, 0.4)), "The story burned out by itself.", "Owners blame you anyway."));
                    break;

                case DilemmaType.PictureCraze:
                    l.Add(Says(Opt("newspaper", "Share the advert", "Be in it", "Your phone on every wall in the country.", pay(60_000), Fx(EffectKind.Awareness, 0.08)), "Your phone smiles from every wall."));
                    l.Add(Says(Opt("discount", "Cheaper for its customers", "Small discount", "10% off for six weeks, and a small place in the advert.", Fx(EffectKind.Price, -0.10), Fx(EffectKind.Awareness, 0.05)), "Pictures fly, and so do the boxes."));
                    l.Add(Says(Opt("skip", "No, thanks", "Not now", "Nothing changes."), "Another phone got the wall."));
                    break;
                case DilemmaType.QuietTrain:
                    l.Add(Says(Opt("quiet", "Teach the quiet key", "Quiet key", "A little course at every station.", pay(50_000), Fx(EffectKind.Loyalty, 0.04)), "One key, and you can hear the wheels again."));
                    l.Add(Says(Opt("warn", "Hang a funny poster", "Funny poster", "A snoring phone. People laugh and remember it.", pay(15_000), Fx(EffectKind.Awareness, 0.03)), "The snoring phone gets fan mail."));
                    l.Add(Says(Opt("skip", "Not our train", "Ignore", "Nothing changes."), "The train rolls on, loudly."));
                    break;
                case DilemmaType.AppKid:
                    l.Add(Says(Opt("lab", "Hire her for the summer", "Summer job", "She shows your lab how she did it.", pay(20_000), learn(20)), "She taught the lab more than the lab taught her."));
                    l.Add(Says(Opt("game", "Show it to everybody", "Show it off", "Her game on the first page of your shop.", Fx(EffectKind.Awareness, 0.05)), "Her game is number one, on your phone."));
                    l.Add(Says(Opt("skip", "Let her play", "Do nothing", "Nothing changes."), "She is already making the next one."));
                    break;
                case DilemmaType.FlatBattery:
                    l.Add(Says(Opt("gift", "A free charging tent", "Free power", "A hundred sockets and lemonade.", pay(80_000), Fx(EffectKind.Loyalty, 0.05)), "The best tent of the festival had no band in it."));
                    l.Add(Says(Opt("sell", "Sell spare chargers", "Sell power", "Good money. Some people grumble.", Fx(EffectKind.Cash, Math.Round(60_000 * scale / 1000) * 1000), Fx(EffectKind.Loyalty, -0.02)), "Sold out before the first song."));
                    l.Add(Says(Opt("skip", "Stay at home", "Not there", "Nothing changes."), "They found one more socket behind the stage."));
                    break;
                case DilemmaType.BentPhone:
                    l.Add(Says(Opt("swap", "Swap the bent ones", "Swap free", "Bring a bent one, get a straight one.", pay(150_000), Fx(EffectKind.Loyalty, 0.04)), "Few came, and everybody heard you would."));
                    l.Add(Says(Opt("open", "Show the test lab", "Show the lab", "Film the machine that bends phones all day.", Fx(EffectKind.Awareness, 0.05), Fx(EffectKind.Loyalty, -0.04, 0.35)), "The bending machine has more viewers than the video.", "The machine bent one too, in front of everybody."));
                    l.Add(Says(Opt("deny", "Say pockets are too tight", "Deny it", "Free, unless people get angry.", Fx(EffectKind.Loyalty, -0.06, 0.5)), "People went back to cat videos.", "Now there is a song about it."));
                    break;
                case DilemmaType.OldSlow:
                    l.Add(Says(Opt("promise", "Promise updates", "Promise", "Three more years of care for every phone you sold.", pay(120_000), Fx(EffectKind.Loyalty, 0.05)), "Old phones woke up fresh this morning."));
                    l.Add(Says(Opt("recycle", "Cheap new batteries", "New batteries", "An old phone with a new battery feels young.", pay(40_000), Fx(EffectKind.Loyalty, 0.03)), "Grandmothers show off their old phones."));
                    l.Add(Says(Opt("skip", "Say nothing", "Ignore", "Free. Some people will believe it.", Fx(EffectKind.Loyalty, -0.03, 0.4)), "The question got old by itself.", "Silence sounded like yes."));
                    break;
                case DilemmaType.HomeYear:
                    l.Add(Says(Opt("truck", "Send the desks home", "Desks home", "Lamp, tools and chair to every kitchen.", pay(60_000), Fx(EffectKind.Morale, 0.08)), "A lamp in every kitchen, and ideas again."));
                    l.Add(Says(Opt("school", "Phones for pupils", "Help schools", "Lessons on a small screen are better than none.", pay(90_000), Fx(EffectKind.Loyalty, 0.05)), "A whole class waves from your phones."));
                    l.Add(Says(Opt("skip", "Carry on", "Carry on", "Nothing changes."), "It works. It is just very quiet."));
                    break;
                case DilemmaType.RepairDay:
                    l.Add(Says(Opt("gift", "Give them parts", "Give parts", "A van full of screens and cells.", pay(70_000), Fx(EffectKind.Loyalty, 0.05)), "Four hundred old phones ring again."));
                    l.Add(Says(Opt("repair", "Sell a repair kit", "Sell a kit", "A fair price. The club would have liked a gift.", Fx(EffectKind.Cash, Math.Round(50_000 * scale / 1000) * 1000), Fx(EffectKind.Loyalty, -0.01)), "Kits on every kitchen table."));
                    l.Add(Says(Opt("skip", "No, sorry", "Not now", "Nothing changes."), "They fixed them anyway, with sticky tape."));
                    break;
            }
            foreach (var o in l)
                if (o.Cost > 0 && !CanSpend(o.Cost)) { o.Available = false; o.WhyNot = "Costs " + Money(o.Cost); }
            return l;
        }

        /// <summary>
        /// Answers a card. False, and nothing happens, when there is no such card or option or the company cannot pay for it.
        /// <see cref="LastCardOutcome"/> then says what happened.
        /// </summary>
        public bool ChooseDilemma(int dilemmaId, int option)
        {
            foreach (var d in S.Dilemmas)
            {
                if (d.Id != dilemmaId) continue;
                var opts = DilemmaOptions(d);
                if (option < 0 || option >= opts.Count || !opts[option].Available) return false;
                Resolve(d, option);
                SaveRng();
                return true;
            }
            return false;
        }

        private void Resolve(Dilemma d, int option)
        {
            var opts = DilemmaOptions(d);
            S.Dilemmas.Remove(d);
            if (opts.Count == 0) return;   // a card type this version does not know
            option = Math.Max(0, Math.Min(opts.Count - 1, option));
            var o = opts[option];
            var type = (DilemmaType)d.Type;
            var p = ProductById(d.ProductId);
            bool luck = o.Odds < 1 && _rng.Chance(o.Odds);
            var res = new CardOutcome { Type = type, Option = option, ProductId = d.ProductId, Week = S.Week, Text = luck ? o.IfLuck : o.Then };
            foreach (var fx in o.Effects)
            {
                if (fx.Kind == EffectKind.Nothing || fx.Odds < 1 && !luck) continue;
                Apply(fx, d, p);
                res.Effects.Add(fx);
            }
            if (type == DilemmaType.DefectStory && p != null && option < 2) p.DefectRate *= option == 0 ? 0.3 : 0.6;
            int good = 0, bad = 0;
            foreach (var fx in res.Effects) if (fx.Kind != EffectKind.Cash || fx.Amount > 0) { if (fx.Good) good++; else bad++; }
            if (type == DilemmaType.JobOffer) res.Good = option < 2;   // they stay
            else if (o.Odds < 1) res.Good = luck == o.LuckIsGood;
            else { res.Good = good > 0 || bad == 0 && res.Effects.Count > 0; res.Neutral = res.Effects.Count == 0; }
            LastCardOutcome = res;
            S.CardLog.Add(new CardRecord { Type = d.Type, Option = option, Week = S.Week, ProductId = d.ProductId, Good = res.Good, Text = res.Text, FollowWeek = o.Follow > 0 ? S.Week + o.Follow : 0 });
            if (res.Text.Length > 0) Ticker(res.Text, res.Neutral ? 0 : res.Good ? 2 : 3);
        }

        private void Apply(CardEffect fx, Dilemma d, Product p)
        {
            var type = (DilemmaType)d.Type;
            double a = fx.Amount;
            switch (fx.Kind)
            {
                case EffectKind.Cash:
                    S.Cash += a;
                    if (a < 0) S.Week0.Other -= a; else { S.Week0.Revenue += a; S.Week0.Offers += a; }
                    break;
                case EffectKind.Awareness:
                    if (p != null) p.A = Rating.Clamp(p.A + a, 0, 1);
                    break;
                case EffectKind.Loyalty:
                    for (int b = 0; b < 3; b++) if (p == null || p.Band == b) S.Loyalty[b] = Rating.Clamp(S.Loyalty[b] + a, 0, 0.5);
                    break;
                case EffectKind.Morale:
                    S.Morale = a < 0 ? Math.Min(S.Morale, Math.Max(0.7, S.Morale + a)) : Math.Max(S.Morale, Math.Min(1.15, S.Morale + a));
                    if (type == DilemmaType.CrunchRequest) S.CrunchWeeks = 12;
                    break;
                case EffectKind.Skill: { var who = OfferedTo(d); if (who != null && HeldWeeks(who) == 0) StartCourse(who, CourseFor(who)); break; }
                case EffectKind.Pay: { var who = OfferedTo(d); if (who != null) who.PayFactor *= 1 + a; break; }
                case EffectKind.Leaves: { var who = OfferedTo(d); if (who != null) Leave(who); break; }
                case EffectKind.Research: GainRp(a, RpSource.Card); break;
                case EffectKind.UnitCost: S.PartsFactor = 1 + a; S.PartsUntil = S.Week + PartsDealWeeks; break;
                case EffectKind.Price:
                    if (p == null) break;
                    if (p.PromoUntil < 0) p.PromoFromPrice = p.Price;
                    p.Price = Math.Round(p.Price * (1 + a)) - 0.01;
                    p.PromoPrice = p.Price;
                    p.PromoUntil = S.Week + 6;
                    break;
                case EffectKind.Time:
                    if (p == null) break;
                    if (type == DilemmaType.CrunchRequest) p.ReadyWeek = Math.Max(S.Week + 1, p.ReadyWeek + (int)a);
                    else foreach (var b in p.Batches) b.ArrivalWeek += (int)a;
                    break;
                case EffectKind.Reputation: S.Flags |= FlagScandal; break;
            }
        }

        public const int PartsDealWeeks = 26, ColourPromiseWeeks = 26;

        /// <summary>What a new batch costs now against its usual price: under 1 while a parts bargain lasts.</summary>
        public double PartsFactorNow { get { return S.PartsFactor > 0 && S.Week < S.PartsUntil ? S.PartsFactor : 1; } }

        /// <summary>The best skill of a person that school can still raise.</summary>
        private static Skill CourseFor(Person p)
        {
            if (p == null) return Skill.Circuit;
            int s = -1;
            for (int i = 0; i < SkillCount; i++) if (p.Skill[i] < Defs.SkillMax && (s < 0 || p.Skill[i] > p.Skill[s])) s = i;
            return (Skill)Math.Max(0, s);
        }

        /// <summary>A past choice comes back.</summary>
        private void FollowUp(CardRecord r)
        {
            var p = ProductById(r.ProductId);
            int band = p != null ? p.Band : 1;
            string text = null; bool good = true;
            switch ((DilemmaType)r.Type)
            {
                case DilemmaType.LostPhone:
                    foreach (var q in S.Products) if (q.Owner < 0 && OnSale(q)) q.A = Math.Min(1, q.A + 0.03);
                    text = "The bus driver you thanked put your name on his bus.";
                    break;
                case DilemmaType.OlderHands:
                {
                    double cash = 60_000;
                    S.Cash += cash; S.Week0.Revenue += cash; S.Week0.Offers += cash;
                    text = "The corner shop sold every big-key phone and paid you " + Money(cash) + ".";
                    break;
                }
                case DilemmaType.ColourTalk:
                {
                    bool kept = false;
                    foreach (var q in S.Products) if (q.Owner < 0 && q.LaunchWeek >= 0 && q.Design.DisplayTier >= 3) kept = true;
                    S.Loyalty[band] = Rating.Clamp(S.Loyalty[band] + (kept ? 0.06 : -0.06), 0, 0.5);
                    good = kept;
                    text = kept ? "You promised colour, and you sell it. People trust you." : "You promised a colour phone. People are still waiting.";
                    break;
                }
            }
            if (text == null) return;
            Ticker(text, good ? 2 : 3);
            Emit(EventKind.CardFollowUp, text, r.ProductId, r.Type);
        }

        public const int FlagScandal = 1 << 3;
    }
}
