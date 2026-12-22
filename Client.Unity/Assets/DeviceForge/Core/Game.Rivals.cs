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
            var rs = S.Rivals[rival];
            int lagWeeks = (int)(def.LagYears * 52);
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

            // ---- tech and target
            var tc = RivalTech(rival, week);
            int st = Frontier(TrackId.Silicon, week - lagWeeks), rt = Frontier(TrackId.Radio, week - lagWeeks);
            int dt = Frontier(TrackId.Display, week - lagWeeks), ct = Frontier(TrackId.Cells, week - lagWeeks);
            if (rival == 2 && cloneOf == null) { } // Echoline: nothing special unless cloning
        retry:
            var med = starting ? MedFallback(band, y) : Medians(band);
            var omega = Market.Omega(band, Market.FracYear(Math.Max(0, week)));
            if (def.AmbitionAxis.HasValue)
            {
                omega = (double[])omega.Clone();
                omega[(int)def.AmbitionAxis.Value] += def.AxisBoost;
                double sum = 0; foreach (var w in omega) sum += w;
                for (int k = 0; k < 5; k++) omega[k] /= sum;
            }
            double target = (def.Ambition + rs.AmbitionBoost) * Math.Max(0.8, _rng.Normal(1, 0.06));
            if (cloneOf != null) target = Rating.Qx(cloneOf.Axis, med, omega) * _rng.Range(0.95, 1.0);

            // ---- sampled search
            // The designer stops buying points once qx reaches the target (§7.5 step 3): a sample on
            // target (within +10%) beats one far over it, which beats one under it.
            Design bestD = null; BenchResult bestB = null; double bestCost = double.MaxValue, bestQx = -1; bool bestHits = false; int bestRank = -1;
            double refPrice = Market.Ref(band, y);
            for (int it = 0; it < 90; it++)
            {
                var d = new Design { Owner = rival, SocTier = st, RadioTier = rt, DisplayTier = dt, CellsTier = ct };
                d.W = Math.Round(_rng.Range(Defs.WMin(tc.AssemblyTier), 58));
                d.H = Math.Round(_rng.Range(100, Math.Min(135, Defs.HMaxCap(tc.AssemblyTier))));
                d.T = Math.Round(_rng.Range(Defs.TMin(tc.AssemblyTier), 25) * 2) / 2;
                d.Input = tc.AssemblyTier >= 3 && _rng.Chance(0.5) ? (int)InputKind.CompactKeypad : (int)InputKind.FullKeypad;
                d.Clock = Math.Round(_rng.Range(0.6, 1.0) * 20) / 20;
                d.PlannedPrice = refPrice;
                d.Parts.Add(new Placement { Kind = (int)PartKind.Radio, W = 2, H = 2 });
                d.Parts.Add(new Placement { Kind = (int)PartKind.Soc, W = 2, H = 2 });
                double ex = _rng.Next();
                if (ex > 0.15) d.Parts.Add(new Placement { Kind = (int)PartKind.Audio, W = 1, H = 2 });
                if (ex > 0.45) d.Parts.Add(new Placement { Kind = (int)PartKind.Vibration, W = 1, H = 1 });
                if (ex > 0.7) d.Parts.Add(new Placement { Kind = (int)PartKind.IrPort, W = 1, H = 1 });
                if (!Bench.AutoArrange(d, tc)) continue;
                double maxD = Bench.MaxDiagonal(d, dt);
                if (maxD < Defs.MinDiagonal) continue;
                d.Diagonal = Math.Round(_rng.Range(Defs.MinDiagonal, maxD) * 10) / 10;
                if (d.Diagonal > maxD) d.Diagonal = Math.Floor(maxD * 10) / 10;
                var b = Bench.Evaluate(d, tc);
                if (!b.Legal) continue;
                double qx = BuyerQx(b, med, omega, band);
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
                for (int it = 0; it < 24 && bestQx > target * 1.10; it++)
                {
                    var d = bestD.Clone();
                    switch (_rng.Int(0, 5))
                    {
                        case 0: d.Clock = Math.Max(Defs.MinClock, d.Clock - 0.05); break;
                        case 1: d.Diagonal = Math.Max(Defs.MinDiagonal, d.Diagonal - 0.1); break;
                        case 2: d.T = Math.Max(Defs.TMin(tc.AssemblyTier), d.T - 1); break;
                        case 3: d.H = Math.Max(Defs.HMin, d.H - 4); break;
                        default:
                            int extra = d.Parts.FindLastIndex(pl => pl.Kind >= (int)PartKind.Audio);
                            if (extra >= 0) d.Parts.RemoveAt(extra);
                            break;
                    }
                    if (!Bench.AutoArrange(d, tc)) continue;
                    if (d.Diagonal > Bench.MaxDiagonal(d, dt)) continue;
                    var b = Bench.Evaluate(d, tc);
                    if (!b.Legal || b.UnitCost > bestCost) continue;
                    double qx = BuyerQx(b, med, omega, band);
                    if (qx < target) continue;
                    bestD = d; bestB = b; bestCost = b.UnitCost; bestQx = qx;
                }
            }

            // A band the rival cannot build for (its best try is far below the band's medians) is
            // skipped for the next-best band it sells in: a premium house does not ship a 0.7 Flagship.
            if ((bestD == null || !bestHits && bestQx < RivalMinQx) && cloneOf == null)
            {
                bandScore[(int)band] = -1;
                int next = -1;
                for (int b = 0; b < 3; b++) if (bandScore[b] > 0 && (next < 0 || bandScore[b] > bandScore[next])) next = b;
                if (next >= 0) { band = (Band)next; goto retry; }
            }
            if (bestD == null) return null;
            if (cloneOf != null && bestQx < RivalMinQx) return null;

            // ---- price
            double price = bestB.UnitCost * def.Markup;
            double lo = Market.Lo(band, y), hi = Market.Hi(band, y);
            if (double.IsInfinity(hi)) hi = 2 * Market.Ref(Band.Flagship, y);
            price = Math.Max(lo, Math.Min(hi, price));
            double x = ValueAt(bestB, price);
            double ceiling = band == Band.Flagship ? Math.Max(RivalFlagshipCeiling, def.ValueCeiling) : def.ValueCeiling;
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
                Stage = (int)ProductStage.OnSale, CreatedWeek = week, ReadyWeek = week, LaunchWeek = week, Venue = starting ? 1 : 1, Stock = int.MaxValue,
                CloneOf = cloneOf != null ? cloneOf.Id : 0,
            };
            prod.Band = (int)Market.BandOf(price, y);
            Array.Copy(bestB.Axis, prod.Axis, 5);
            if (starting)
            {
                var shelfNow = ShelfAt(price);
                var inp = new RatingInput
                {
                    Price = price, Band = shelfNow.Band, FracYear = Market.FracYear(0), CompanyLaunchIndex = 99, Medians = shelfNow.Medians, Omega = shelfNow.Omega,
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
                MarkWorldShipped(bestD, false);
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

        /// <summary>
        /// The quality index a rival's designer works to: the bench index, less what reviewers take off for a body too
        /// big for a pocket (a rating point is worth 1 / 1.5 doublings of the index, §8.1).
        /// </summary>
        private static double BuyerQx(BenchResult b, double[] med, double[] omega, Band band)
        {
            return Rating.Qx(b.Axis, med, omega) * Math.Pow(2, Rating.BulkPenalty(b.Volume, Defs.PocketCm3[(int)band]) / 1.5);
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
            if (rival != 0 || rival >= S.Rivals.Count || S.Rivals[rival].Bankrupt || !HasTrait("Ex-Kobbel")) return -1;
            int due = S.Rivals[rival].NextRelease;
            return due - S.Week <= ExKobbelWarning && due >= S.Week ? due : -1;
        }

        /// <summary>A rival only builds for a band if its designer can reach this quality index there (§7.5 builder call, tuned in M1).</summary>
        public const double RivalMinQx = 0.80;

        private static double[] MedFallback(Band b, int year)
        {
            var m = new double[5];
            for (int k = 0; k < 5; k++) m[k] = Market.FallbackMedian(b, k, year);
            return m;
        }

        private void MarkWorldShipped(Design d, bool player)
        {
            var used = TiersUsed(d, player);
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
            {
                int key = (int)t * 16 + used[(int)t];
                if (!S.WorldShipped.Contains(key)) S.WorldShipped.Add(key);
            }
        }

        private void RivalReleases()
        {
            for (int i = 0; i < S.Rivals.Count; i++)
            {
                var rs = S.Rivals[i];
                if (rs.Bankrupt) continue;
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
                if (i == 0 && rs.NextRelease - S.Week <= ExKobbelWarning && rs.NextRelease > S.Week && rs.Telegraphed != rs.NextRelease && HasTrait("Ex-Kobbel"))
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
                }
            }
        }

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
                if (rs.Bankrupt) continue;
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
                if (rs.Cash < 0) { if (++rs.WeeksNegative >= 26) RivalBankrupt(i); }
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
                if (rs.Bankrupt) continue;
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
