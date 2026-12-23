using System;
using System.Collections.Generic;

namespace DeviceForge.Core
{
    public sealed partial class Game
    {
        private struct Entry
        {
            public Product P;
            public double Handicap;
            public double U;
        }

        /// <summary>Utility of a product in a band (§7.3), spillover handicap included.</summary>
        private double Utility(Product p, Band b, double handicap)
        {
            double e = Defs.Segments[(int)b].Elasticity;
            double refP = Market.Ref(b, Year);
            double loyalty = p.Owner < 0 ? S.Loyalty[(int)b] : S.Rivals[p.Owner].Loyalty[(int)b];
            double age = S.Week - p.LaunchWeek;
            double fresh = -1.0 * Rating.Clamp((age - 13) / 52.0, 0, 1);
            return 0.9 * (p.Reff - 5.5) - e * Math.Log(Math.Max(1, p.Price) / refP) + loyalty + fresh + p.Bundle - handicap;
        }

        private static double U0(int week) { return Market.Outside(week); }

        /// <summary>
        /// One week of sales in every band. Every product on sale is seen by the bands its price is near:
        /// in full at a band's reference price, up to a −1.2 handicap by the next one (Market.Handicap). Units = D × share, limited by the player's stock.
        /// Also runs the same model without the player's products, for rivals' share-loss reactions.
        /// </summary>
        private void Sales()
        {
            // next half year's usual phones, one band a week ahead of time, so that no single week is slow (it changes no result)
            int left = 26 - S.Week % 26;
            if (left <= 3 && Market.YearOf(S.Week + left) >= TypicalFrom) Drafting.Typical((Band)(left - 1), S.Week + left);

            var live = new List<Product>();
            foreach (var p in S.Products) if (OnSale(p) && p.LaunchWeek <= S.Week) live.Add(p);

            // live shelf appeal, once per product per week
            var bands = Bands(-1);
            foreach (var p in live)
            {
                p.Reff = p.Review == null ? 5.5 : Appeal(p, p.Price, ShelfIn(bands, BandPrice(p, p.Price)));
            }

            ShopsDrop(live);

            var want = new Dictionary<int, double>();
            var forecastNoPlayer = new Dictionary<int, double>();
            var bandUnits = new double[3];
            var topByBand = new int[3][];
            for (int b = 0; b < 3; b++)
            {
                double D = Market.Demand((Band)b, S.Week);
                var entries = new List<Entry>();
                foreach (var p in live)
                {
                    var en = new Entry { P = p, Handicap = Market.Handicap(BandPrice(p, p.Price), (Band)b, Year) };
                    en.U = Utility(p, (Band)b, en.Handicap);
                    entries.Add(en);
                }
                double denom = Math.Exp(U0(S.Week)), denomNoPlayer = denom;
                foreach (var en in entries)
                {
                    double w = Math.Max(0.0001, en.P.A) * Math.Exp(en.U);
                    denom += w;
                    if (en.P.Owner >= 0) denomNoPlayer += w;
                }
                foreach (var en in entries)
                {
                    double w = Math.Max(0.0001, en.P.A) * Math.Exp(en.U);
                    double units = D * w / denom;
                    double cur; want.TryGetValue(en.P.Id, out cur); want[en.P.Id] = cur + units;
                    if (en.P.Owner >= 0)
                    {
                        double f; forecastNoPlayer.TryGetValue(en.P.Id, out f); forecastNoPlayer[en.P.Id] = f + D * w / denomNoPlayer;
                    }
                }
            }

            // settle units per product
            var sold = new Dictionary<int, int>();
            foreach (var p in live)
            {
                double w; want.TryGetValue(p.Id, out w);
                int units = (int)Math.Floor(w + 0.5);
                if (p.Owner < 0)
                {
                    units = Math.Max(units, WindowUnits(p));
                    int available = Math.Max(0, p.Stock - p.BulkReserved);
                    if (units >= available && units > 0)
                    {
                        if (available > 0 && !p.SoldOutOnce && p.Stage == (int)ProductStage.OnSale)
                        {
                            p.SoldOutOnce = true;
                            Ticker("SOLD OUT: the " + p.Name + " is gone from every shelf", 2);
                            Emit(EventKind.SoldOut, "The " + p.Name + " sold out", p.Id);
                        }
                        if (units > available) p.StockOutWeeks = 4;
                        units = available;
                    }
                    p.Stock -= units;
                }
                sold[p.Id] = units;
                bandUnits[p.Band] += units;
            }

            RecordShares(live, sold);

            // book the week
            foreach (var p in live)
            {
                int units = sold[p.Id];
                double revenue = units * p.Price * (1 - Defs.ChannelCut);
                p.Weekly.Add(units);
                p.Units += units;
                p.Revenue += revenue;
                p.LastShare = bandUnits[p.Band] > 0 ? units / bandUnits[p.Band] : 0;
                if (units > p.PeakUnits) { p.PeakUnits = units; p.PeakWeek = S.Week; }
                if (p.Owner < 0)
                {
                    S.Cash += revenue;
                    S.Week0.Revenue += revenue;
                    S.Week0.Cogs += units * p.UnitCost;   // accounting only: stock was paid for at the batch
                    double returns = units * p.DefectRate * (p.UnitCost + Defs.ReturnExtraCost);
                    S.Cash -= returns;
                    S.Week0.Other += returns;
                    CountShipped(p.Design, units);
                }
                else
                {
                    var rs = S.Rivals[p.Owner];
                    double mkt = Defs.Rivals[p.Owner].MarketingShare * revenue * (p.Owner == 3 && S.Week < rs.LastReaction + LoudWeeks ? 2 : 1);
                    p.Marketing = rs.Cash > 8 * RivalBurn(p.Owner) ? mkt : 0;
                    rs.Cash += revenue - units * p.UnitCost * (Year >= 2003 ? Defs.RivalScale : 1) - p.Marketing;
                    rs.Revenue52 = rs.Revenue52 * 51.0 / 52.0 + revenue;
                    double f; forecastNoPlayer.TryGetValue(p.Id, out f);
                    p.LastForecast = f; p.LastUnits = units;
                    if (f > 20 && units < 0.60 * f) p.LossWeeks++; else p.LossWeeks = 0;
                }
            }

            // top-2 tracking for Echoline's clone trigger
            for (int b = 0; b < 3; b++)
            {
                var inBand = new List<Product>();
                foreach (var p in live) if (p.Band == b) inBand.Add(p);
                inBand.Sort((x, y) => sold[y.Id].CompareTo(sold[x.Id]));
                for (int i = 0; i < inBand.Count; i++)
                {
                    var p = inBand[i];
                    if (p.Owner >= 0) continue;
                    if (i < 2 && sold[p.Id] > 0) p.TopTwoWeeks++; else p.TopTwoWeeks = 0;
                }
            }

            // awareness (§7.4)
            foreach (var p in live)
            {
                int age = S.Week - p.LaunchWeek;
                double D = Market.Demand((Band)p.Band, S.Week);
                double pLaunch = age < 4 ? Defs.Venues[Math.Max(0, Math.Min(Defs.Venues.Length - 1, p.Venue))].P + (p.Owner < 0 && HasTalent("Showman") ? 0.02 : 0) : 0;
                double pMkt = 0.04 * (1 - Math.Exp(-p.Marketing / (0.30 * D)));
                double pp = pLaunch + pMkt + 0.005;
                double q = 0.02 * Math.Max(0, p.Reff - 4) * (p.StockOutWeeks > 0 ? 0.7 : 1);
                double delta = age > 26 ? (p.Marketing > 0 ? 0.0075 : 0.015) : 0;
                p.A = Rating.Clamp(p.A + (pp + q * p.A) * (1 - p.A) - delta * p.A, 0, 1);
                if (p.StockOutWeeks > 0) p.StockOutWeeks--;
            }

            // brand awareness drifts toward each company's best product in the band
            for (int b = 0; b < 3; b++)
            {
                double best = -1;
                foreach (var p in live) if (p.Owner < 0 && p.Band == b) best = Math.Max(best, p.A);
                if (best >= 0) S.Brand[b] += 0.02 * (best - S.Brand[b]);
                for (int i = 0; i < S.Rivals.Count; i++)
                {
                    double rb = -1;
                    foreach (var p in live) if (p.Owner == i && p.Band == b) rb = Math.Max(rb, p.A);
                    if (rb >= 0) S.Rivals[i].Brand[b] += 0.02 * (rb - S.Rivals[i].Brand[b]);
                }
                S.Loyalty[b] *= Math.Pow(0.95, 1.0 / 52);
            }

            // marketing spend and holding cost for the player's products
            foreach (var p in S.Products)
            {
                if (p.Owner >= 0) continue;
                if (OnSale(p) && p.Marketing > 0)
                {
                    S.Cash -= p.Marketing;
                    S.Week0.Marketing += p.Marketing;
                }
                if (p.Stock > 0 && p.Stock < int.MaxValue)
                {
                    double hold = p.Stock * p.UnitCost * Defs.HoldingPerWeek;
                    S.Cash -= hold;
                    S.Week0.Other += hold;
                }
                if (OnSale(p) && p.Stage == (int)ProductStage.OnSale && p.Stock > 0)
                {
                    double wos = WeeksOfStock(p);
                    if (wos < 2 && p.Batches.Count == 0 && (p.Flags & 1) == 0)
                    {
                        p.Flags |= 1;
                        Emit(EventKind.LowStock, "The " + p.Name + " has under 2 weeks of stock left. Reorder takes " + LeadTime(10000, false) + " weeks.", p.Id);
                    }
                    if (wos >= 4) p.Flags &= ~1;
                }
                if (p.Stage == (int)ProductStage.Clearance && p.Stock <= 0 && p.Batches.Count == 0)
                {
                    p.Stage = (int)ProductStage.Discontinued;
                    Ticker("The " + p.Name + " is sold out and retired", 0);
                }
            }
        }

        /// <summary>Below this appeal shops give notice; so many weeks later the phone goes to sell-off by itself.</summary>
        public const double ShopDropAppeal = 3.0;
        public const int ShopDropWeeks = 8;

        /// <summary>The week a phone leaves the shops if nothing changes, or -1.</summary>
        public int DropWeek(int productId)
        {
            foreach (var n in S.Tech.Notices) if (n.ProductId == productId) return n.DropWeek;
            return -1;
        }

        /// <summary>Shops drop phones nobody wants. PhoneDropped events carry the weeks left in Id: 8 for the notice, 0 when it happens.</summary>
        private void ShopsDrop(List<Product> live)
        {
            foreach (var p in live)
            {
                if (p.Owner >= 0 || p.Stage != (int)ProductStage.OnSale) continue;
                int at = S.Tech.Notices.FindIndex(n => n.ProductId == p.Id);
                if (p.Reff >= ShopDropAppeal) { if (at >= 0) S.Tech.Notices.RemoveAt(at); continue; }
                if (at < 0)
                {
                    S.Tech.Notices.Add(new ShopNotice { ProductId = p.Id, DropWeek = S.Week + ShopDropWeeks });
                    Ticker("Shops want to stop selling the " + p.Name + " in " + ShopDropWeeks + " weeks: nobody asks for it", 3);
                    Emit(EventKind.PhoneDropped, "Shops want to stop selling the " + p.Name, p.Id, ShopDropWeeks);
                }
                else if (S.Week >= S.Tech.Notices[at].DropWeek)
                {
                    Discontinue(p.Id);
                    Ticker("Shops sell off the last of the " + p.Name, 3);
                    Emit(EventKind.PhoneDropped, "Shops stopped selling the " + p.Name, p.Id, 0);
                }
            }
            S.Tech.Notices.RemoveAll(n => { var p = ProductById(n.ProductId); return p == null || p.Stage != (int)ProductStage.OnSale; });
        }

        // ---------------------------------------------------------------- share history (saved; for the Market and Products charts)

        /// <summary>Weeks of share history kept in the save: the longest chapter, 2019 to 2026, whose ending judges the rivals on all of it.</summary>
        public const int ShareWeeksKept = 416;

        private void RecordShares(List<Product> live, Dictionary<int, int> sold)
        {
            if (S.ShareWeeks == null) S.ShareWeeks = new List<ShareWeek>();
            int owners = 1 + S.Rivals.Count;
            var sw = new ShareWeek { Week = S.Week, Owners = owners, Units = new int[3 * owners] };
            foreach (var p in live)
            {
                int o = p.Owner + 1;
                if (o < 0 || o >= owners || p.Band < 0 || p.Band > 2) continue;
                sw.Units[p.Band * owners + o] += sold[p.Id];
            }
            for (int b = 0; b < 3; b++) sw.Demand[b] = Market.Demand((Band)b, S.Week);
            S.ShareWeeks.Add(sw);
            while (S.ShareWeeks.Count > ShareWeeksKept) S.ShareWeeks.RemoveAt(0);
        }

        /// <summary>The share snapshot of a sales week (week -1: the latest recorded), or null if none was kept.</summary>
        public ShareWeek ShareAt(int week = -1)
        {
            var l = S.ShareWeeks;
            if (l == null || l.Count == 0) return null;
            if (week < 0) return l[l.Count - 1];
            int i = l.Count - 1 - (l[l.Count - 1].Week - week);   // weeks are consecutive, so try the direct index first
            if (i >= 0 && i < l.Count && l[i].Week == week) return l[i];
            foreach (var w in l) if (w.Week == week) return w;
            return null;
        }

        /// <summary>
        /// Retail units an owner sold in a band in a sales week (owner -1 = the player, 0.. = rival index;
        /// band -1 = every band; week -1 = the latest recorded week). Bulk-order deliveries are not retail and are not counted.
        /// </summary>
        public int UnitsSold(int owner, int band = -1, int week = -1)
        {
            var w = ShareAt(week);
            if (w == null) return 0;
            int o = owner + 1;
            if (o < 0 || o >= w.Owners) return 0;
            int n = 0;
            for (int b = 0; b < 3; b++) if (band < 0 || band == b) n += w.Units[b * w.Owners + o];
            return n;
        }

        /// <summary>Retail units sold by everyone in a band (band -1 = every band) in a sales week.</summary>
        public int BandUnitsSold(int band = -1, int week = -1)
        {
            var w = ShareAt(week);
            if (w == null) return 0;
            int n = 0;
            for (int b = 0; b < 3; b++)
                if (band < 0 || band == b)
                    for (int o = 0; o < w.Owners; o++) n += w.Units[b * w.Owners + o];
            return n;
        }

        /// <summary>
        /// An owner's share (0..1) of the retail units sold in a band in a sales week (owner -1 = the player;
        /// band -1 = the whole market; week -1 = the latest). In a band it equals the sum of LastShare over
        /// that owner's products. 0 when nothing sold or the week was not kept.
        /// </summary>
        public double Share(int owner, int band = -1, int week = -1)
        {
            int all = BandUnitsSold(band, week);
            return all > 0 ? UnitsSold(owner, band, week) / (double)all : 0;
        }

        /// <summary>
        /// The owner's share over the last <paramref name="weeks"/> recorded sales weeks, oldest first
        /// (fewer if the game is younger). Use <see cref="ShareSeriesWeeks"/> for the matching week numbers.
        /// </summary>
        public List<double> ShareSeries(int owner, int band = -1, int weeks = 52)
        {
            var res = new List<double>();
            var l = S.ShareWeeks;
            if (l == null) return res;
            for (int i = Math.Max(0, l.Count - weeks); i < l.Count; i++) res.Add(Share(owner, band, l[i].Week));
            return res;
        }

        /// <summary>The sales weeks <see cref="ShareSeries"/> covers, oldest first.</summary>
        public List<int> ShareSeriesWeeks(int weeks = 52)
        {
            var res = new List<int>();
            var l = S.ShareWeeks;
            if (l == null) return res;
            for (int i = Math.Max(0, l.Count - weeks); i < l.Count; i++) res.Add(l[i].Week);
            return res;
        }

        /// <summary>Weekly buyers in a band (§7.1) as recorded for a sales week (band -1 = all bands), or 0 if not kept.</summary>
        public double DemandAt(int band = -1, int week = -1)
        {
            var w = ShareAt(week);
            if (w == null) return 0;
            double d = 0;
            for (int b = 0; b < 3; b++) if (band < 0 || band == b) d += w.Demand[b];
            return d;
        }

        /// <summary>Weeks of stock: stock ÷ trailing 4-week average units (§7.3 builder call).</summary>
        public double WeeksOfStock(Product p)
        {
            // units promised to an open bulk order are not on the shelf (§9: they go ahead of retail)
            if (p.Stock - p.BulkReserved <= 0) return 0;
            int n = Math.Min(4, p.Weekly.Count);
            if (n == 0) return 99;
            double sum = 0;
            for (int i = p.Weekly.Count - n; i < p.Weekly.Count; i++) sum += p.Weekly[i];
            double avg = sum / n;
            return avg > 0 ? (p.Stock - p.BulkReserved) / avg : 99;
        }

        public double AvgUnits(Product p, int weeks)
        {
            int n = Math.Min(weeks, p.Weekly.Count);
            if (n == 0) return 0;
            double sum = 0;
            for (int i = p.Weekly.Count - n; i < p.Weekly.Count; i++) sum += p.Weekly[i];
            return sum / n;
        }

        /// <summary>
        /// Expected weekly units for a hypothetical product at a price, using this week's market:
        /// the forecast the Launch screen draws (demand-vs-price curve and the batch fan).
        /// </summary>
        public double ForecastUnits(Design d, BenchResult b, double price, double awareness, double rating)
        {
            double total = 0;
            for (int bb = 0; bb < 3; bb++)
            {
                double D = Market.Demand((Band)bb, S.Week);
                double e = Defs.Segments[bb].Elasticity;
                double U = 0.9 * (rating - 5.5) - e * Math.Log(price / Market.Ref((Band)bb, Year)) + S.Loyalty[bb] - Market.Handicap(price, (Band)bb, Year);
                double w = Math.Max(0.0001, awareness) * Math.Exp(U);
                double denom = Math.Exp(U0(S.Week)) + w;
                foreach (var p in S.Products)
                {
                    if (!OnSale(p) || p.Owner < 0) continue;
                    denom += Math.Max(0.0001, p.A) * Math.Exp(Utility(p, (Band)bb, Market.Handicap(BandPrice(p, p.Price), (Band)bb, Year)));
                }
                total += D * w / denom;
            }
            return total;
        }

        /// <summary>What holds a phone on sale back in a band at a price (§7.3), as Sales uses it: 0 in its own crowd, more the further away (see <see cref="Market.Handicap"/>).</summary>
        public double BandHandicap(Product p, int band, double price) { return Market.Handicap(BandPrice(p, price), (Band)band, Year); }

        /// <summary>Weekly units the market would take of a phone on sale at another price, this week, before stock limits.</summary>
        public double UnitsAtPrice(Product p, double price)
        {
            double reff = LiveAppeal(p, price), total = 0;
            double fresh = -1.0 * Rating.Clamp((S.Week - p.LaunchWeek - 13) / 52.0, 0, 1);
            for (int b = 0; b < 3; b++)
            {
                double loyalty = p.Owner < 0 ? S.Loyalty[b] : S.Rivals[p.Owner].Loyalty[b];
                double u = 0.9 * (reff - 5.5) - Defs.Segments[b].Elasticity * Math.Log(Math.Max(1, price) / Market.Ref((Band)b, Year)) + loyalty + fresh + p.Bundle - BandHandicap(p, b, price);
                double w = Math.Max(0.0001, p.A) * Math.Exp(u), denom = Math.Exp(U0(S.Week)) + w;
                foreach (var q in S.Products)
                    if (q != p && OnSale(q)) denom += Math.Max(0.0001, q.A) * Math.Exp(Utility(q, (Band)b, BandHandicap(q, b, q.Price)));
                total += Market.Demand((Band)b, S.Week) * w / denom;
            }
            return total;
        }
    }
}
