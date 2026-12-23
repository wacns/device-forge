using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        /// <summary>
        /// A rival designs and launches a product (§7.5): band by opportunity, tech at its lagged
        /// frontier, a sampled search on the shared bench model for the cheapest legal design that
        /// reaches its ambition, then price by markup clamped to the band and its value floor.
        /// </summary>
        private Product RivalDesign(int rival, int week, bool starting, Product cloneOf = null)
        {
            var def = Defs.Rivals[rival];
            if (week < EntersWeek(def)) return null;
            var rs = S.Rivals[rival];
            int y = Market.YearOf(Math.Max(0, week));

            // ---- band: ranked by weight x opportunity (§7.5 step 1)
            var bandScore = new double[] { -1, -1, -1 };
            Band band;
            if (cloneOf != null) band = (Band)cloneOf.Band;
            else
            {
                double best = -1; band = Band.Mainstream;
                for (int b = 0; b < 3; b++)
                {
                    if (def.BandWeight[b] <= 0) continue;
                    double own = 0, leader = 0, total = 0;
                    foreach (var p in S.Products)
                    {
                        if (!OnSale(p) || p.Band != b) continue;
                        int u = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                        total += u; leader = Math.Max(leader, u);
                        if (p.Owner == rival) own++;
                    }
                    double leaderShare = total > 0 ? leader / total : 0;
                    double opp = Market.Demand((Band)b, Math.Max(0, week)) * (1 - leaderShare) / (1 + own);
                    double score = def.BandWeight[b] * opp * _rng.Range(0.8, 1.2);
                    bandScore[b] = score;
                    if (score > best) { best = score; band = (Band)b; }
                }
            }

            // the first folding phone is a promise: Vantine makes it as soon as it can
            if (cloneOf == null && !starting && band != Band.Flagship && y >= 2022 && rival == 1 && !S.Products.Exists(p => p.Owner == rival && p.Design.Input == (int)InputKind.Fold)) band = Band.Flagship;

            // ---- tech and target
            var tc = RivalTech(rival, week);
        retry:
            double lag = band == Band.Flagship && y >= Drafting.OldPartsFrom ? Defs.RivalTopLag : 1;
            lag *= Defs.RivalSlower(y);
            var tech = Drafting.World(week, def.LagYears * lag, def.ScreenLagYears * lag);
            var shape = cloneOf != null && !(Bench.Glass(cloneOf.Design.Input) && !tech.Glass) && !(cloneOf.Design.Input == (int)InputKind.Fold && !tech.Fold)
                ? (Bench.Glass(cloneOf.Design.Input) ? (InputKind)cloneOf.Design.Input : InputKind.FullKeypad) : RivalShape(rival, band, week, tech);
            var med = starting && y < TypicalFrom ? MedFallback(band, y) : Medians(band);
            var omega = Market.Omega(band, Market.FracYear(Math.Max(0, week)));
            if (def.AmbitionAxis.HasValue)
            {
                omega = (double[])omega.Clone();
                omega[(int)def.AmbitionAxis.Value] += def.AxisBoost;
                double sum = 0; foreach (var w in omega) sum += w;
                for (int k = 0; k < 5; k++) omega[k] /= sum;
            }
            double target = (def.Ambition + rs.AmbitionBoost) * Math.Max(0.8, _rng.Normal(1, 0.06));
            if (y >= Drafting.OldPartsFrom) target *= Defs.RivalEffort[(int)band];
            if (cloneOf != null) target = Rating.Qx(cloneOf.Axis, med, omega) * _rng.Range(0.95, 1.0);

            // ---- sampled search
            // The designer stops buying points once qx reaches the target (§7.5 step 3): a sample on
            // target (within +10%) beats one far over it, which beats one under it.
            Design bestD = null; BenchResult bestB = null; double bestCost = double.MaxValue, bestQx = -1; bool bestHits = false; int bestRank = -1;
            double refPrice = Market.Ref(band, y);
            // more kinds of parts from 2003 on: after the samples, small changes to the best of them
            int samples = 90, changes = y >= Drafting.OldPartsFrom ? 160 : 0;
            for (int it = 0; it < samples + changes; it++)
            {
                if (it >= samples && bestD == null) break;
                var d = it < samples ? Drafting.Sample(tech, band, shape, refPrice, tc, _rng) : Drafting.Change(bestD, tech, band, tc, _rng);
                if (d == null) continue;
                d.Owner = rival;
                var b = Bench.Evaluate(d, tc);
                if (!b.Legal) continue;
                double qx = Drafting.BuyerQx(d, b, med, omega, band, week);
                int rank = qx < target ? 0 : qx <= target * 1.10 ? 2 : 1;
                bool better = rank != bestRank ? rank > bestRank
                    : rank == 2 ? b.UnitCost < bestCost
                    : rank == 1 ? qx < bestQx
                    : qx > bestQx;
                if (better) { bestD = d; bestB = b; bestCost = b.UnitCost; bestQx = qx; bestHits = rank > 0; bestRank = rank; }
            }
            // Far over target: take points back where they cost money (clock, screen, thickness, extras)
            // while qx stays at or above the target, so a budget brand ships a budget device.
            if (bestRank == 1)
            {
                double wMin, wMax, hMin, hMax, tMin, tMax;
                Bench.BodyLimits(bestD.BodyTier, bestD.Strong[(int)LineId.Body], bestD.Input, out wMin, out wMax, out hMin, out hMax, out tMin, out tMax);
                for (int it = 0; it < 24 && bestQx > target * 1.10; it++)
                {
                    var d = bestD.Clone();
                    switch (_rng.Int(0, 5))
                    {
                        case 0: d.Clock = Math.Max(Defs.MinClock, d.Clock - 0.05); break;
                        case 1: d.Diagonal = Math.Max(Defs.MinDiagonal, d.Diagonal - 0.1); break;
                        case 2: d.T = Math.Max(tMin, d.T - 1); break;
                        case 3: d.H = Math.Max(hMin, d.H - 4); break;
                        default:
                            int extra = d.Parts.FindLastIndex(pl => pl.Kind >= (int)PartKind.Audio);
                            if (extra >= 0) d.Parts.RemoveAt(extra);
                            break;
                    }
                    if (!Bench.AutoArrange(d, tc)) continue;
                    if (d.Diagonal > Bench.MaxDiagonal(d, d.DisplayTier)) continue;
                    var b = Bench.Evaluate(d, tc);
                    if (!b.Legal || b.UnitCost > bestCost) continue;
                    double qx = Drafting.BuyerQx(d, b, med, omega, band, week);
                    if (qx < target) continue;
                    bestD = d; bestB = b; bestCost = b.UnitCost; bestQx = qx;
                }
            }

            // A band the rival cannot build for (its best try is far below the band's medians) is
            // skipped for the next-best band it sells in: a premium house does not ship a 0.7 Flagship.
            // Nor one that would be poor value even at the lowest price of the top band, in the years when hardly anybody can build one.
            bool poorTop = bestD != null && !starting && band == Band.Flagship && y < Drafting.OldPartsFrom && ValueAt(bestB, Market.Lo(band, y)) < RivalMinTopValue;
            bool cannot = bestD == null || !bestHits && bestQx < RivalMinQx || poorTop;
            if (cannot && cloneOf == null)
            {
                bandScore[(int)band] = -1;
                int next = -1;
                for (int b = 0; b < 3; b++) if (bandScore[b] > 0 && (next < 0 || bandScore[b] > bandScore[next])) next = b;
                if (next >= 0) { band = (Band)next; goto retry; }
            }
            if (bestD == null) return null;
            if (cloneOf != null && (bestQx < RivalMinQx || poorTop)) return null;

            // ---- price
            double price = bestB.UnitCost * def.Markup;
            double lo = Market.Lo(band, y), hi = Market.Hi(band, y);
            if (double.IsInfinity(hi)) hi = 2 * Market.Ref(Band.Flagship, y);
            price = Math.Max(lo, Math.Min(hi, price));
            double x = ValueAt(bestB, price);
            double ceiling = band == Band.Flagship ? Math.Max(y < Drafting.OldPartsFrom ? 1 : RivalFlagshipCeiling, def.ValueCeiling) : def.ValueCeiling;
            if (x < def.ValueFloor) price = PriceForValue(bestB, def.ValueFloor, lo, price);
            else if (x > ceiling) price = PriceForValue(bestB, ceiling, price, hi);   // no rival leaves that much margin on the table
            if (cloneOf != null) price = Math.Min(price, cloneOf.Price * 0.9);
            price = Math.Max(lo, price);                       // the value floor never pushes it out of the band it was built for
            price = Math.Max(price, bestB.UnitCost * Defs.RivalPriceFloor);
            double shelf = Math.Round(price) - 0.01;           // a shelf price ($249.99), unless that drops it a band
            price = shelf >= lo ? shelf : Math.Ceiling(lo);
            if (price < 9) price = 9.99;

            int serial = rs.SerialNo++;
            bestD.Name = def.Short + serial;
            bestD.Id = S.NextId++;
            bestD.Locked = true;
            var prod = new Product
            {
                Id = S.NextId++, Owner = rival, Name = bestD.Name, Design = bestD, Price = price, UnitCost = bestB.UnitCost,
                Stage = (int)ProductStage.OnSale, CreatedWeek = week, ReadyWeek = week, LaunchWeek = week, Venue = def.Venue, Stock = int.MaxValue,
                CloneOf = cloneOf != null ? cloneOf.Id : 0,
            };
            prod.Band = (int)Market.BandOf(price, y);
            Array.Copy(bestB.Axis, prod.Axis, 5);
            if (starting)
            {
                var shelfNow = ShelfAt(price);
                var inp = new RatingInput
                {
                    Price = price, Band = shelfNow.Band, FracYear = Market.FracYear(Math.Max(0, week)), CompanyLaunchIndex = 99, Medians = shelfNow.Medians, Omega = shelfNow.Omega,
                    ValueMedian = shelfNow.ValueMedian, OtherBand = shelfNow.OtherBand, OtherShare = shelfNow.OtherShare, Volume = bestB.Volume, PocketCm3 = shelfNow.PocketCm3,
                };
                Array.Copy(bestB.Axis, inp.Axis, 5);
                prod.Review = Rating.Compute(inp);
            }
            else
            {
                prod.Review = Rating.Compute(RatingInputFor(bestD, bestB, price, prod.Id, rival));
                prod.A = 0.5 * rs.Brand[prod.Band];
                rs.Cash -= def.LaunchCost + ToolingCost(bestB.PartCount);
                MarkWorldShipped(bestD);
            }
            prod.Review.Week = week;
            prod.Reff = prod.Review.R;
            S.Products.Add(prod);
            if (!starting)
            {
                Ticker(def.Name + " launches the " + prod.Name + " at " + Money(price) + " (" + Defs.BandNames[prod.Band] + ", rated " + prod.Review.R.ToString("0.0") + ")" + (cloneOf != null ? ": a copy of your " + cloneOf.Name : ""), 1, rival);
                if (cloneOf != null) Emit(EventKind.RivalClone, def.Name + " launched the " + prod.Name + ", a copy of your " + cloneOf.Name, prod.Id, cloneOf.Id, rival);
                else Emit(EventKind.RivalLaunched, def.Name + " launched the " + prod.Name, prod.Id, -1, rival);
            }
            return prod;
        }

        /// <summary>A Flagship board of these years is a stretch for anybody, so rivals leave a little more value in it (T1).</summary>
        private const double RivalFlagshipCeiling = 0.95;

        /// <summary>Whether the next top phone of this rival should fold: Vantine from 2022, when its last top phone did not.</summary>
        private bool FoldDue(int rival, double year)
        {
            if (rival != 1 || year < 2022) return false;
            for (int i = S.Products.Count - 1; i >= 0; i--)
                if (S.Products[i].Owner == rival && S.Products[i].Band == (int)Band.Flagship) return S.Products[i].Design.Input != (int)InputKind.Fold;
            return true;
        }

        /// <summary>
        /// The shape a rival builds: touch when its technology allows, in the top band from the start and in the others with a
        /// chance that reaches certainty when the shops expect it. From 2022 every other top phone of Vantine folds.
        /// </summary>
        private InputKind RivalShape(int rival, Band band, int week, DraftTech tech)
        {
            if (!tech.Glass) return InputKind.FullKeypad;
            double year = Market.FracYear(Math.Max(0, week));
            if (band == Band.Flagship && FoldDue(rival, year) && tech.Fold) return InputKind.Fold;
            if (band == Band.Flagship) return InputKind.Touch;
            double sure = band == Band.Mainstream ? 2009 : 2011, chance = (year - 2007) / (sure - 2007);
            return chance >= 1 || _rng.Chance(chance) ? InputKind.Touch : InputKind.FullKeypad;
        }

        /// <summary>x of the value term at a price: score per dollar against the shelf there.</summary>
        private double ValueAt(BenchResult b, double price)
        {
            var s = ShelfAt(price);
            return Rating.Qx(b.Axis, s.Medians, s.Omega) / price / s.ValueMedian;
        }

        /// <summary>The price between two prices at which a board gives this value (the nearer end if it never does). A lower price always gives more.</summary>
        private double PriceForValue(BenchResult b, double x, double lo, double hi)
        {
            if (lo <= 0) lo = 1;
            if (hi <= lo) return lo;
            for (int i = 0; i < 24; i++)
            {
                double mid = Math.Sqrt(lo * hi);
                if (ValueAt(b, mid) > x) lo = mid; else hi = mid;
            }
            return Math.Sqrt(lo * hi);
        }

        public const int ExKobbelWarning = 4;

        /// <summary>
        /// The week a rival's next release is known to land, or -1 if the player cannot know it. With an
        /// Ex-Kobbel lead, Kobbel's (rival 0) release is known from 4 weeks before it.
        /// </summary>
        public int KnownNextRelease(int rival)
        {
            if (rival != 0 || rival >= S.Rivals.Count || S.Rivals[rival].Bankrupt || !HasTalent("Ex-Kobbel")) return -1;
            int due = S.Rivals[rival].NextRelease;
            return due - S.Week <= ExKobbelWarning && due >= S.Week ? due : -1;
        }

        /// <summary>A rival only builds for a band if its designer can reach this quality index there (§7.5 builder call, tuned in M1).</summary>
        public const double RivalMinQx = 0.80, RivalMinTopValue = 0.88;

        private static double[] MedFallback(Band b, int year)
        {
            var m = new double[5];
            for (int k = 0; k < 5; k++) m[k] = Market.FallbackMedian(b, k, year);
            return m;
        }

        private void MarkWorldShipped(Design d)
        {
            foreach (var line in PartLines)
            {
                int key = TechKey(line, UsedGen(d, line));
                if (!S.Tech.Shipped.Contains(key)) S.Tech.Shipped.Add(key);
            }
        }

        private static int EntersWeek(RivalDef def) { return def.EntersYear <= Defs.StartYear ? -1000 : (def.EntersYear - Defs.StartYear) * Defs.WeeksPerYear; }

        /// <summary>Whether a rival is in the market yet. Rivals of later years may already have an empty state.</summary>
        public bool RivalHere(int rival) { return rival >= 0 && rival < S.Rivals.Count && S.Week >= EntersWeek(Defs.Rivals[rival]); }

        /// <summary>A company that comes later than the first: it is not in the shops, the charts or the save before its year.</summary>
        private void RivalsEnter()
        {
            for (int i = 0; i < Defs.Rivals.Length; i++)
            {
                var def = Defs.Rivals[i];
                if (def.EntersYear <= Defs.StartYear || S.Week < EntersWeek(def) || S.Rivals.Count < i) continue;
                if (S.Week > EntersWeek(def) && S.Rivals.Count > i) continue;   // here already; an old save played on past that year has it come late
                if (S.Rivals.Count == i) S.Rivals.Add(new RivalState { Def = i });
                var rs = S.Rivals[i];
                rs.Cash = def.StartCash; rs.NextRelease = S.Week; rs.Bankrupt = false; rs.WeeksNegative = 0;
                for (int b = 0; b < 3; b++) rs.Brand[b] = def.BandWeight[b] > 0 ? 0.6 : 0;   // everybody has heard of it before its first phone
                Ticker(def.Name + " enters the market", 1, i);
                Emit(EventKind.RivalEnters, def.Name + " enters the market", -1, -1, i);
            }
        }

        private void RivalReleases()
        {
            RivalsEnter();
            for (int i = 0; i < S.Rivals.Count; i++)
            {
                var rs = S.Rivals[i];
                if (rs.Bankrupt || !RivalHere(i)) continue;
                var def = Defs.Rivals[i];
                if (RivalsWait)
                {
                    // the lesson's first phone meets the shelf it was planned for
                    rs.NextRelease = Math.Max(rs.NextRelease, S.Week + 2);
                    continue;
                }
                if (rs.CloneDue >= 0 && S.Week >= rs.CloneDue)
                {
                    var target = ProductById(rs.CloneTarget);
                    rs.CloneDue = -1;
                    if (target != null && OnSale(target))
                    {
                        // a clone it cannot build well (far under the band's medians) becomes an ordinary release
                        if (RivalDesign(i, S.Week, false, target) == null) RivalDesign(i, S.Week, false);
                        rs.NextRelease = S.Week + (int)(def.CadenceWeeks * _rng.Range(0.8, 1.2));
                        continue;
                    }
                }
                // Ex-Kobbel lead: Kobbel's next launch is telegraphed 4 weeks early (§11.1)
                if (i == 0 && rs.NextRelease - S.Week <= ExKobbelWarning && rs.NextRelease > S.Week && rs.Telegraphed != rs.NextRelease && HasTalent("Ex-Kobbel"))
                {
                    rs.Telegraphed = rs.NextRelease;
                    Ticker("Your Ex-Kobbel lead hears Kobbel will launch a new handset in about " + (rs.NextRelease - S.Week) + " weeks", 1, 0);
                    Emit(EventKind.RivalReaction, "Tip from your Ex-Kobbel lead: Kobbel launches in about " + (rs.NextRelease - S.Week) + " weeks", -1, -1, 0);
                }
                if (S.Week >= rs.NextRelease)
                {
                    if (rs.Cash > def.LaunchCost)
                    {
                        RivalDesign(i, S.Week, false);
                        RetireOld(i);
                    }
                    rs.NextRelease = S.Week + (int)(def.CadenceWeeks * _rng.Range(0.8, 1.2));
                    if (rs.CloneTarget == AnswerPair) { rs.CloneTarget = -1; rs.NextRelease = S.Week + 6; }
                }
            }
        }

        /// <summary>Weeks Corvane's advertising stays doubled.</summary>
        private const int LoudWeeks = 8;
        /// <summary>CloneTarget of a Zhurav that owes a second launch (only Echoline copies, so the field is free).</summary>
        private const int AnswerPair = -2;

        /// <summary>A rival keeps at most three products on sale; the oldest goes.</summary>
        private void RetireOld(int rival)
        {
            var mine = new List<Product>();
            foreach (var p in S.Products) if (p.Owner == rival && OnSale(p)) mine.Add(p);
            while (mine.Count > 3)
            {
                mine[0].Stage = (int)ProductStage.Discontinued;
                mine.RemoveAt(0);
            }
        }

        /// <summary>Rival reactions (§7.5), checked weekly after sales.</summary>
        private void RivalReactions()
        {
            for (int i = 0; i < S.Rivals.Count; i++)
            {
                var rs = S.Rivals[i];
                if (rs.Bankrupt || !RivalHere(i)) continue;
                var def = Defs.Rivals[i];
                bool cooled = S.Week - rs.LastReaction >= 8 && !GentleStart;

                foreach (var p in S.Products)
                {
                    if (p.Owner != i || !OnSale(p)) continue;
                    if (p.LossWeeks >= 4 && cooled)
                    {
                        if (i == 0)
                        {
                            double np = Math.Max(p.UnitCost * Defs.RivalPriceFloor, Math.Round(p.Price * 0.88) - 0.01);
                            if (np < p.Price - 0.5)
                            {
                                double lostShare = p.LastForecast > 0 ? 1 - p.LastUnits / p.LastForecast : 0;
                                Ticker("Kobbel cuts the " + p.Name + " by " + ((1 - np / p.Price) * 100).ToString("0") + "% to " + Money(np) + " after losing " + (lostShare * 100).ToString("0") + "% of its expected sales to you", 1, i);
                                Emit(EventKind.RivalReaction, "Kobbel cut the price of the " + p.Name, p.Id, -1, i);
                                p.Price = np;
                                rs.LastReaction = S.Week; cooled = false;
                            }
                        }
                        else if (i == 1 && p.BundleWeeks <= 0)
                        {
                            p.Bundle = 0.2; p.BundleWeeks = 13;
                            Ticker("Vantine Atelier answers with a " + p.Name + " special edition (+0.2 appeal for 13 weeks)", 1, i);
                            Emit(EventKind.RivalReaction, "Vantine launched a special edition of the " + p.Name, p.Id, -1, i);
                            rs.LastReaction = S.Week; cooled = false;
                        }
                        else if (i == 3)
                        {
                            Ticker("Corvane doubles its advertising for " + LoudWeeks + " weeks", 1, i);
                            Emit(EventKind.RivalReaction, "Corvane doubled its advertising", p.Id, -1, i);
                            rs.LastReaction = S.Week; cooled = false;
                        }
                        else if (i == 4 && rs.NextRelease > S.Week + 3)
                        {
                            // two launches within 8 weeks: one at once, and the next with it
                            Ticker("Zhurav answers: two new phones within 8 weeks", 1, i);
                            Emit(EventKind.RivalReaction, "Zhurav has two new phones coming", p.Id, -1, i);
                            rs.NextRelease = S.Week + 2; rs.CloneTarget = AnswerPair;
                            rs.LastReaction = S.Week; cooled = false;
                        }
                        p.LossWeeks = 0;
                    }
                    if (p.BundleWeeks > 0 && --p.BundleWeeks == 0) p.Bundle = 0;
                }

                // Kobbel's price war: a player Value product more than 15% under Kobbel's cheapest Value product
                if (i == 0 && rs.PriceWarUntil < S.Week && cooled)
                {
                    Product cheapest = null;
                    foreach (var p in S.Products) if (p.Owner == 0 && OnSale(p) && p.Band == 0 && (cheapest == null || p.Price < cheapest.Price)) cheapest = p;
                    if (cheapest != null)
                        foreach (var p in S.Products)
                            if (p.Owner < 0 && OnSale(p) && p.Band == 0 && p.Price < cheapest.Price * 0.85 && rs.Cash > 8 * RivalBurn(i))
                            {
                                double np = Math.Max(cheapest.UnitCost * Defs.RivalPriceFloor, Math.Round(p.Price * 0.97) - 0.01);
                                if (np > cheapest.Price - 0.5) break;   // already at his floor: no price war to announce
                                Ticker("Price war: Kobbel drops the " + cheapest.Name + " to " + Money(np) + " to match your " + p.Name, 1, 0);
                                Emit(EventKind.RivalReaction, "Kobbel started a price war", cheapest.Id, -1, 0);
                                cheapest.Price = np;
                                rs.PriceWarUntil = S.Week + 12;
                                rs.LastReaction = S.Week;
                                break;
                            }
                }

                // Echoline: clone a player product that sits in the top 2 of its band for 4 straight weeks
                if (i == 2 && rs.CloneDue < 0 && !GentleStart)
                    foreach (var p in S.Products)
                        if (p.Owner < 0 && OnSale(p) && !p.Cloned && p.TopTwoWeeks >= 4)
                        {
                            p.Cloned = true;
                            rs.CloneTarget = p.Id;
                            rs.CloneDue = S.Week + _rng.Int(12, 17);
                            Ticker("Echoline engineers were seen buying your " + p.Name + "s", 1, 2);
                            break;
                        }

                // rival finance (§7.5 builder call)
                double burn = RivalBurn(i);
                rs.Cash -= 8000 + 0.015 * rs.Revenue52 / 52;
                if (rs.Cash < 0) { if (++rs.WeeksNegative >= 26) { if (Chapter == 1) RivalBankrupt(i); else RivalRescued(i); } }
                else rs.WeeksNegative = 0;
                for (int b = 0; b < 3; b++) rs.Loyalty[b] *= Math.Pow(0.95, 1.0 / 52);
                _ = burn;
            }
        }

        private double RivalBurn(int i)
        {
            var rs = S.Rivals[i];
            return 8000 + 0.015 * rs.Revenue52 / 52 + Defs.Rivals[i].MarketingShare * rs.Revenue52 / 52;
        }

        /// <summary>After the garage years the named rivals stay: one that runs out of money finds a new owner.</summary>
        private void RivalRescued(int i)
        {
            var rs = S.Rivals[i];
            rs.WeeksNegative = 0;
            rs.Cash = Math.Max(Defs.Rivals[i].StartCash, 0.2 * rs.Revenue52);
            for (int b = 0; b < 3; b++) rs.Loyalty[b] *= 0.5;
            Ticker(Defs.Rivals[i].Name + " is saved by a new owner", 1, i);
            Emit(EventKind.RivalReaction, Defs.Rivals[i].Name + " has a new owner", -1, -1, i);
        }

        private void RivalBankrupt(int i)
        {
            var rs = S.Rivals[i];
            rs.Bankrupt = true;
            foreach (var p in S.Products) if (p.Owner == i && OnSale(p)) p.Stage = (int)ProductStage.Discontinued;
            Ticker(Defs.Rivals[i].Name + " has gone bankrupt and leaves the market", 2, i);
            Emit(EventKind.RivalReaction, Defs.Rivals[i].Name + " went bankrupt", -1, -1, i);
        }

        /// <summary>The answer-launch reaction: a strong player launch pulls rivals' next releases forward.</summary>
        private void AnswerLaunch(Product p)
        {
            for (int i = 0; i < S.Rivals.Count; i++)
            {
                var rs = S.Rivals[i];
                if (rs.Bankrupt || !RivalHere(i)) continue;
                double best = 0;
                foreach (var q in S.Products) if (q.Owner == i && OnSale(q) && q.Band == p.Band) best = Math.Max(best, q.Reff);
                if (best > 0 && p.Review.R >= best + 1.0)
                {
                    int remaining = rs.NextRelease - S.Week;
                    int pull = Math.Min(8, Math.Max(0, remaining / 2));
                    rs.NextRelease -= pull;
                    rs.AmbitionBoost = Math.Min(0.3, rs.AmbitionBoost + 0.1);
                    if (pull > 0) Ticker(Defs.Rivals[i].Name + " brings its next launch forward " + pull + " weeks after your " + p.Name, 1, i);
                }
            }
        }
    }
}
