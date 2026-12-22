using System;
using System.Collections.Generic;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Everything the Reviews view, the review lines and the reveal need to explain one frozen launch
    /// review (GAME_DESIGN §8): the facts behind each term, the cause lines, the counterfactuals and the
    /// shelf. Pure reads from the Game; nothing here changes state.
    /// </summary>
    public sealed class ReviewFacts
    {
        public static readonly string[] Terms = { "Q", "V", "F", "M", "I", "C", "Hy" };
        /// <summary>One short word per term, for the bars of the waterfall.</summary>
        public static readonly string[] TermShort = { "Quality", "Value", "Breakers", "Musts", "New", "Context", "Hype" };
        public static readonly string[] TermNames = { "Quality", "Value", "Dealbreakers", "Must-haves", "Innovation", "Context", "Hype check" };
        /// <summary>Plain words for the axes in prose (the caps names are for labels).</summary>
        public static readonly string[] AxisWords = { "speed", "screen", "battery life", "build", "features" };

        public Game G;
        public Product P;
        public Review Rv;
        public Band Band;
        public string BandName;
        public int Year;
        public double[] Omega;
        public BenchResult BenchR;
        public int BestK = -1, WorstK = -1;
        public double BestR, WorstR;
        public Product Rival;                 // the rival on sale in the band nearest in price
        public Product MedianProduct;         // the product whose score per dollar is nearest the band median
        public readonly List<string> Missing = new List<string>();
        public readonly List<int> MissingSince = new List<int>();
        public string FirstTier;              // e.g. "Link-2 radio"
        public double WeeksSinceSameBand = -1;
        public double AvgLastRatings;
        public string OwnerName;

        public static ReviewFacts For(Game g, Product p)
        {
            if (g == null || p == null || p.Review == null) return null;
            var f = new ReviewFacts { G = g, P = p, Rv = p.Review };
            var rv = p.Review;
            f.Band = (Band)Math.Max(0, Math.Min(2, p.Band));
            f.BandName = Defs.BandNames[(int)f.Band];
            f.Year = Market.YearOf(rv.Week);
            // the weights of the buyers at its price; reviews from older saves did not keep them
            f.Omega = rv.Omega != null && rv.Omega.Length == 5 ? rv.Omega : Market.Omega(f.Band, Market.FracYear(rv.Week));
            f.OwnerName = g.OwnerName(p.Owner);
            try { f.BenchR = g.Evaluate(p.Design); } catch { f.BenchR = null; }

            double best = double.MinValue, worst = double.MaxValue;
            for (int k = 0; k < 5; k++)
            {
                double r = rv.R_k[k];
                if (f.Omega[k] >= 0.1 && r > best) { best = r; f.BestK = k; }
                if (r < worst) { worst = r; f.WorstK = k; }
            }
            f.BestR = best; f.WorstR = worst;

            // must-haves at launch (Review stores only the count)
            if (rv.M < 0 && f.BenchR != null)
            {
                foreach (var m in Rating.MustHaves)
                {
                    if (f.Year < m.Year || !m.Bands[(int)f.Band]) continue;
                    if (!m.Met(p.Design, f.BenchR) && !f.Missing.Contains(m.Name)) { f.Missing.Add(m.Name); f.MissingSince.Add(m.Year); }
                }
            }

            // the rival nearest in price, on sale in the same band
            double bestGap = double.MaxValue;
            foreach (var q in g.S.Products)
            {
                if (q.Owner < 0 || q.Id == p.Id || q.Owner == p.Owner || !g.OnSale(q) || q.Band != p.Band) continue;
                double gap = Math.Abs(q.Price - p.Price);
                if (gap < bestGap) { bestGap = gap; f.Rival = q; }
            }

            // the product nearest the band's median score per dollar
            double vm = f.ValueMedianAtLaunch;
            double vGap = double.MaxValue;
            foreach (var q in g.S.Products)
            {
                if (q.Id == p.Id || q.Review == null || q.Band != p.Band || q.LaunchWeek < 0) continue;
                if (Math.Abs(q.LaunchWeek - rv.Week) > 52 || q.LaunchWeek > rv.Week) continue;
                double x = q.Review.Qx / Math.Max(1, q.Price);
                double gap = Math.Abs(x - vm);
                if (gap < vGap) { vGap = gap; f.MedianProduct = q; }
            }

            // the newest tier the design uses (for innovation lines)
            int bestTier = 1;
            foreach (var t in new[] { TrackId.Silicon, TrackId.Radio, TrackId.Display, TrackId.Cells })
            {
                int tier = t == TrackId.Silicon ? p.Design.SocTier : t == TrackId.Radio ? p.Design.RadioTier : t == TrackId.Display ? p.Design.DisplayTier : p.Design.CellsTier;
                var td = Defs.Tier(t, tier);
                if (td != null && tier > 1 && tier >= bestTier) { bestTier = tier; f.FirstTier = t == TrackId.Silicon ? td.Name + " chip" : ResearchModel.PlainName(t, tier).ToLowerInvariant() + (t == TrackId.Cells && tier > 2 ? " battery" : ""); }
            }

            if (rv.Cooldown < 0) f.WeeksSinceSameBand = Math.Round(26 * (1 + rv.Cooldown / 0.75));
            if (rv.Expectation < 0) f.AvgLastRatings = 7 - rv.Expectation / 0.25;
            return f;
        }

        /// <summary>median(qx / P) of the band at launch, recovered from x = (qx / P) / median.</summary>
        public double ValueMedianAtLaunch
        {
            get { return Rv.ValueX > 0 && P.Price > 0 ? (Rv.Qx / P.Price) / Rv.ValueX : 1.0 / Market.Ref(Band, Year); }
        }

        public double Term(int t)
        {
            switch (t)
            {
                case 0: return Rv.Q;
                case 1: return Rv.V;
                case 2: return Rv.F;
                case 3: return Rv.M;
                case 4: return Rv.I;
                case 5: return Rv.C;
                default: return Rv.Hy;
            }
        }

        /// <summary>The persona's weight on a term (Hy is weight 1 for everyone, §8.4).</summary>
        public static double Weight(int persona, int t)
        {
            var pd = Defs.Personas[Math.Max(0, Math.Min(Defs.Personas.Length - 1, persona))];
            switch (t)
            {
                case 0: return pd.Q;
                case 1: return pd.V;
                case 2: return pd.F;
                case 3: return pd.M;
                case 4: return pd.I;
                case 5: return pd.C;
                default: return 1;
            }
        }

        public double PersonaScore(int persona)
        {
            return persona >= 0 && persona < Rv.Persona.Length ? Rv.Persona[persona] : Rv.R;
        }

        /// <summary>The sum of the terms before the 1–10 clamp; the waterfall shows the difference as its own bar.</summary>
        public double Raw { get { return Defs.RatingBase + Rv.Q + Rv.V + Rv.F + Rv.M + Rv.I + Rv.C + Rv.Hy; } }

        public static string Pct(double ratio) { return Math.Round(ratio * 100).ToString("0") + "%"; }
        public static string Sg(double v) { return (v >= 0 ? "+" : "\u2212") + Math.Abs(v).ToString("0.00"); }
        public static string Ordinal(int n) { return n == 1 ? "1st" : n == 2 ? "2nd" : n == 3 ? "3rd" : n + "th"; }

        // ---------------------------------------------------------------- cause lines (§8.1 "cause line shown")

        /// <summary>The headline cause line for a term, as the waterfall labels it on hover.</summary>
        public string CauseLine(int t)
        {
            var rv = Rv;
            switch (t)
            {
                case 0:
                    return "Score index " + (rv.Qx * 100).ToString("0") + " vs the " + BandName + " median 100: " + Sg(rv.Q);
                case 1:
                {
                    double pct = (rv.ValueX - 1) * 100;
                    string s = Math.Abs(pct) < 0.5 ? "Score per dollar right at the band median" : Math.Abs(pct).ToString("0") + "% " + (pct > 0 ? "more" : "less") + " score per dollar than the band median";
                    if (MedianProduct != null) s += " (" + G.OwnerName(MedianProduct.Owner) + " " + MedianProduct.Name + " is the median)";
                    return s + ": " + Sg(rv.V);
                }
                case 2:
                {
                    if (rv.F >= 0.2499) return "No axis below the " + BandName + " median: " + Sg(rv.F);
                    int k = WorstK;
                    double w = Omega[k];
                    return Defs.AxisNames[k] + " at " + Pct(rv.R_k[k]) + " of the median, and " + BandName + " buyers weight it " + Pct(w) + ": " + Sg(-4.0 * w * Math.Max(0, 1 - rv.R_k[k])) + " off the +0.25 start";
                }
                case 3:
                    if (rv.M >= 0) return "Every " + BandName + " must-have for " + Year + " is there: 0.0";
                    if (Missing.Count > 0) return "No " + Missing[0].ToLowerInvariant() + " (expected in " + BandName + " since " + MissingSince[0] + "): \u22120.6" + (Missing.Count > 1 ? ", and " + (Missing.Count - 1) + " more" : "");
                    return "Missing must-haves: " + Sg(rv.M);
                case 4:
                    if (rv.FirstEver > 0) return "First " + (FirstTier ?? "new tier") + " on sale anywhere: +0.5";
                    if (rv.Newcomer > 0) return "Newcomer bonus, " + OwnerName + "'s " + Ordinal(NewcomerIndex) + " handset: " + Sg(rv.Newcomer);
                    if (rv.NewTier > 0) return "A newer tier than its predecessor: +0.25";
                    return "Nothing new to the market or the line: 0.0";
                case 5:
                {
                    var subs = ContextLines();
                    if (subs.Count == 0) return "No context effects: 0.0";
                    subs.Sort((a, b) => Math.Abs(b.Value).CompareTo(Math.Abs(a.Value)));
                    return subs[0].Key + ": " + Sg(subs[0].Value) + (subs.Count > 1 ? " (" + (subs.Count - 1) + " more)" : "");
                }
                default:
                    return rv.Hy < 0 ? "The launch promised more than the device delivers: " + Sg(rv.Hy) : "Not oversold at launch: 0.0";
            }
        }

        public int NewcomerIndex
        {
            get
            {
                double n = Rv.Newcomer;
                return n >= 0.45 ? 1 : n >= 0.3 ? 2 : n >= 0.15 ? 3 : n > 0 ? 4 : 0;
            }
        }

        /// <summary>The C sub-terms with their own cause lines (§8.1: "each sub-term on its own row").</summary>
        public List<KeyValuePair<string, double>> ContextLines()
        {
            var rv = Rv;
            var l = new List<KeyValuePair<string, double>>();
            if (rv.Cooldown < 0) l.Add(new KeyValuePair<string, double>("Cooldown: " + OwnerName + "'s last " + BandName + " launch was " + WeeksSinceSameBand.ToString("0") + " weeks earlier (fades over 26)", rv.Cooldown));
            if (rv.Expectation < 0) l.Add(new KeyValuePair<string, double>("Expectation: the last ratings in this line averaged " + AvgLastRatings.ToString("0.0") + ", so reviewers expect more", rv.Expectation));
            if (rv.Obsolete < 0) l.Add(new KeyValuePair<string, double>("Obsolete parts: " + Math.Round(-rv.Obsolete / 0.25).ToString("0") + " part(s) 4+ years old with two newer tiers on sale", rv.Obsolete));
            if (rv.Throttle < 0) l.Add(new KeyValuePair<string, double>("Throttling: it runs hotter than it can cool" + (rv.Throttle <= -0.5 ? ", well past the limit" : ""), rv.Throttle));
            if (rv.DefectRep < 0)
            {
                double scandal = rv.DefectRep <= -0.79 ? -0.5 : rv.DefectRep >= -0.51 && rv.DefectRep <= -0.49 ? -0.5 : 0;
                double defect = rv.DefectRep - scandal;
                if (defect < 0) l.Add(new KeyValuePair<string, double>("Defect reputation: the last product's defect rate was above 6%", defect));
                if (scandal < 0) l.Add(new KeyValuePair<string, double>("Scandal: a denied defect story came out before this launch", scandal));
            }
            if (rv.NoUpgrade < 0) l.Add(new KeyValuePair<string, double>("No real upgrade: under 10% better than its predecessor", rv.NoUpgrade));
            if (rv.Bulk < 0) l.Add(new KeyValuePair<string, double>("Too big for a pocket: " + rv.Volume.ToString("0") + " cm³", rv.Bulk));
            if (rv.Brand > 0) l.Add(new KeyValuePair<string, double>("Brand and loyalty in " + BandName, rv.Brand));
            return l;
        }

        /// <summary>The full hover text for a waterfall bar: the cause line, then each sub-term.</summary>
        public string TermTip(int t)
        {
            var rv = Rv;
            var sb = new System.Text.StringBuilder();
            sb.Append(TermNames[t]).Append(" (").Append(Terms[t]).Append(")  ").Append(Sg(Term(t))).Append('\n');
            sb.Append(CauseLine(t));
            switch (t)
            {
                case 0:
                    sb.Append("\n1.5 \u00d7 log2(qx), qx = \u03a3 weight \u00d7 min(2, axis / median).");
                    for (int k = 0; k < 5; k++)
                        sb.Append("\n").Append(Defs.AxisNames[k]).Append("  ").Append(Pct(rv.R_k[k])).Append(" of median (").Append(P.Axis[k].ToString("0")).Append(" vs ").Append(rv.Med[k].ToString("0")).Append("), weight ").Append(Pct(Omega[k]));
                    break;
                case 1:
                    sb.Append("\nPrice ").Append(Game.Money(P.Price)).Append(". 2 \u00d7 tanh(1.5 \u00d7 (x \u2212 1)) with x = ").Append(rv.ValueX.ToString("0.00")).Append('.');
                    sb.Append("\nBand median: ").Append((ValueMedianAtLaunch * 100).ToString("0.000")).Append(" Score index points per dollar.");
                    break;
                case 2:
                    sb.Append("\n0.25 \u2212 4 \u00d7 \u03a3 weight \u00d7 shortfall below the median.");
                    for (int k = 0; k < 5; k++)
                        if (rv.R_k[k] < 1) sb.Append("\n").Append(Defs.AxisNames[k]).Append(" at ").Append(Pct(rv.R_k[k])).Append(", weight ").Append(Pct(Omega[k])).Append(": ").Append(Sg(-4.0 * Omega[k] * (1 - rv.R_k[k])));
                    break;
                case 3:
                    for (int i = 0; i < Missing.Count; i++) sb.Append("\nNo ").Append(Missing[i].ToLowerInvariant()).Append(" (").Append(BandName).Append(" since ").Append(MissingSince[i]).Append("): \u22120.6");
                    sb.Append("\n\u22120.6 for each missing must-have, at most \u22121.8.");
                    break;
                case 4:
                    if (rv.Newcomer > 0) sb.Append("\nNewcomer (").Append(Ordinal(NewcomerIndex)).Append(" device): ").Append(Sg(rv.Newcomer));
                    if (rv.FirstEver > 0) sb.Append("\nFirst-ever tier on sale: +0.50");
                    if (rv.NewTier > 0) sb.Append("\nNewer tier than its predecessor: +0.25");
                    sb.Append("\nCapped at +1.0.");
                    break;
                case 5:
                    foreach (var kv in ContextLines()) sb.Append("\n").Append(kv.Key).Append(": ").Append(Sg(kv.Value));
                    sb.Append("\nThe sum is held between \u22122.0 and +0.9.");
                    break;
                default:
                    sb.Append("\nOnly announced devices are checked against their hype.");
                    break;
            }
            return sb.ToString();
        }

        // ---------------------------------------------------------------- counterfactuals (§8.3)

        public sealed class Counterfactual
        {
            public string Label;      // "At $129", "Display 4-Grey", "Launched 6 weeks later"
            public string Short;      // the same in two or three words, for a picture card
            public string Picture;    // art key
            public string Detail;     // "+0.4 for +$1.80 a unit"
            public string Why;        // hover text
            public double NewR, Delta, Dollars;
            public double Score;      // rank: rating gain per dollar
            public bool NeedsResearch;        // a tier the company has not researched yet
            /// <summary>Makes this change on a copy of the phone (null for price and timing rows, which are not bench changes).</summary>
            public Action<Design> Apply;
            internal string Family;           // rows of one family are steps of the same idea: only the best is listed
            /// <summary>A change the player can make on the bench today, whatever it gains.</summary>
            public bool OnBench { get { return Apply != null && !NeedsResearch; } }
            /// <summary>A change the player can make on the bench today, big enough to show in the score.</summary>
            public bool Free { get { return OnBench && Delta >= FreeGain; } }
        }

        /// <summary>The least rating a free fix must gain to be listed first.</summary>
        public const double FreeGain = 0.1;

        /// <summary>
        /// The top counterfactuals: the pure rating function re-run with one change each. Fixes that need no research
        /// and gain 0.1 or more come first; each group is ranked by rating gain per dollar (unit cost added, or
        /// revenue given up per unit for a price cut). The baseline is
        /// re-run the same way, so each delta isolates its one change; the result is shown on the launch R.
        /// </summary>
        public List<Counterfactual> Counterfactuals(int max = 3)
        {
            var list = new List<Counterfactual>();
            if (P.Owner >= 0 || P.Design == null) return list;
            BenchResult b0;
            try { b0 = G.Evaluate(P.Design); } catch { return list; }
            double baseR = RateRaw(P.Design, b0, P.Price, null);

            // 1. lower prices
            double reff = Market.Ref(Band, Year);
            var prices = new List<double>();
            foreach (double cut in new[] { 10.0, 20.0, 30.0, 50.0 })
            {
                double np = Math.Round((P.Price - cut) / 10.0) * 10 - 1;
                if (np >= 19 && np < P.Price - 4 && !prices.Contains(np)) prices.Add(np);
            }
            if (reff < P.Price - 4 && !prices.Contains(Math.Round(reff))) prices.Add(Math.Round(reff));
            foreach (var np in prices)
            {
                if (Market.BandOf(np, Year) != Band) continue;   // the score jumps at a band edge: never send the player over it
                double r = RateRaw(P.Design, b0, np, null);
                double gain = r - baseR;
                if (gain < 0.05) continue;
                double dollars = (P.Price - np) * (1 - Defs.ChannelCut);
                list.Add(new Counterfactual
                {
                    Label = "At " + Game.Money(np), Short = "Price " + Game.Money(np), Picture = "icons/stat_price",
                    Delta = gain, NewR = Rating.Clamp(Rv.R + gain, 1, 10), Dollars = dollars,
                    Detail = Kit_Signed(gain) + ", giving up " + Money2(dollars) + " a unit",
                    Why = "Same device priced at " + Game.Money(np) + ". Value rises; you keep " + Money2(dollars) + " less per unit after the shop's cut.",
                });
            }

            // 2. one tier up on a part track (only tiers that exist and are dated by now)
            AddTier(list, b0, baseR, TrackId.Display, d => d.DisplayTier, (d, v) => d.DisplayTier = v);
            AddTier(list, b0, baseR, TrackId.Silicon, d => d.SocTier, (d, v) => d.SocTier = v);
            AddTier(list, b0, baseR, TrackId.Radio, d => d.RadioTier, (d, v) => d.RadioTier = v);
            AddTier(list, b0, baseR, TrackId.Cells, d => d.CellsTier, (d, v) => d.CellsTier = v);

            // 3. full clock speed
            if (P.Design.Clock < Defs.MaxClock - 0.01) AddDesign(list, b0, baseR, d => d.Clock = Defs.MaxClock, "Clock at 100%", "The chip run at full clock: more speed, more heat and power use.", "clock", false, "Full speed", "parts/clock_fast");

            // 4. the largest screen that fits
            double maxDiag = DeviceForge.Core.Bench.MaxDiagonal(P.Design, P.Design.DisplayTier);
            double nd = Math.Floor(maxDiag * 10) / 10.0;
            bool bigger = maxDiag > P.Design.Diagonal + 0.09;
            if (bigger)
            {
                AddDesign(list, b0, baseR, d => d.Diagonal = nd, "Screen " + nd.ToString("0.0") + "\"", "The largest display that fits this shell at this tier, up from " + P.Design.Diagonal.ToString("0.0") + "\".", "screen", false, "Bigger screen", "parts/size_screen");
            }

            // 5. a slightly bigger body: small steps only, so it never teaches "stretch to the maximum"
            string from = P.Design.T.ToString("0.#") + " mm";
            foreach (double step in new[] { 2.0, 4.0 })
            {
                double nt = P.Design.T + step;
                AddDesign(list, b0, baseR, d => d.T = nt, nt.ToString("0.#") + " mm thick", "A deeper battery behind the same board, up from " + from + ". More battery life; it feels less slim.", "thick", false, "Thicker body", "parts/size_thick");
            }
            if (bigger)
            {
                double nt = P.Design.T + 4;
                AddDesign(list, b0, baseR, d => { d.Diagonal = nd; d.T = nt; }, "Screen " + nd.ToString("0.0") + "\" and " + nt.ToString("0.#") + " mm thick",
                    "The largest display that fits (up from " + P.Design.Diagonal.ToString("0.0") + "\"), with a deeper battery to feed it (up from " + from + ").", "thick", false, "Bigger all round", "parts/size_screen");
            }
            {
                double nw = P.Design.W + 4;
                AddDesign(list, b0, baseR, d => { d.W = nw; DeviceForge.Core.Bench.AutoArrange(d, G.Tech()); }, nw.ToString("0.#") + " mm wide, auto-arranged",
                    "A wider board with the parts packed again, up from " + P.Design.W.ToString("0.#") + " mm. The room goes to the battery.", "wide", false, "Wider body", "parts/size_width");
            }

            // 6. timing: launched once the cooldown has run out
            if (Rv.Cooldown < -0.01)
            {
                double gain = -Rv.Cooldown;
                double weeks = Math.Max(1, 26 - WeeksSinceSameBand);
                list.Add(new Counterfactual
                {
                    Label = "Launched " + weeks.ToString("0") + " weeks later", Short = "Wait longer", Picture = "icons/stat_time",
                    Delta = gain, NewR = Rating.Clamp(Rv.R + gain, 1, 10), Dollars = 0,
                    Detail = Kit_Signed(gain) + " (no cooldown)",
                    Why = "Reviewers mark down a second " + BandName + " model within 26 weeks of the last one. Waiting would have cleared it (other things equal).",
                });
            }

            foreach (var c in list) c.Score = c.Delta / Math.Max(1.0, c.Dollars);
            list.Sort((a, b) => a.Free != b.Free ? (a.Free ? -1 : 1) : b.Score.CompareTo(a.Score));
            for (int i = 0; i < list.Count; i++)
                if (list[i].Family != null)
                    for (int k = list.Count - 1; k > i; k--) if (list[k].Family == list[i].Family) list.RemoveAt(k);
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        private void AddTier(List<Counterfactual> list, BenchResult b0, double baseR, TrackId track, Func<Design, int> get, Action<Design, int> set)
        {
            int cur = get(P.Design);
            var td = Defs.Tier(track, cur + 1);
            if (td == null || td.Year > G.Year) return;
            bool researched = G.S.Tiers[(int)track] >= cur + 1;
            string plain = ResearchModel.PlainName(track, cur + 1);
            string label = plain + (researched ? "" : " (needs research)");
            AddDesign(list, b0, baseR, d => set(d, cur + 1), label, "The next " + ResearchModel.PlainTrack(track).ToLowerInvariant() + ", " + td.Name + ": " + td.Effect + "." + (researched ? "" : " Not researched yet."), null, !researched, plain, DeviceForge.Client.UI.ArtKeys.Tier(track, cur + 1));
        }

        private void AddDesign(List<Counterfactual> list, BenchResult b0, double baseR, Action<Design> change, string label, string why, string family = null, bool needsResearch = false, string brief = null, string picture = null)
        {
            var d = P.Design.Clone();
            change(d);
            if (d.Parts.Count != P.Design.Parts.Count) return;   // auto-arrange had to leave a part off
            BenchResult b;
            try { b = G.Evaluate(d); } catch { return; }
            if (b == null || !b.Legal) return;
            double r = RateRaw(d, b, P.Price, null);
            double gain = r - baseR;
            if (gain < 0.05) return;
            double dollars = Math.Max(0, b.UnitCost - b0.UnitCost);
            list.Add(new Counterfactual
            {
                Label = label, Short = brief ?? label, Picture = picture, Delta = gain, NewR = Rating.Clamp(Rv.R + gain, 1, 10), Dollars = dollars,
                Detail = Kit_Signed(gain) + (dollars >= 0.01 ? " for +" + Money2(dollars) + " a unit" : " at no extra cost"),
                Why = why + " Unit cost " + Money2(b0.UnitCost) + " \u2192 " + Money2(b.UnitCost) + ".",
                Apply = change, Family = family, NeedsResearch = needsResearch,
            });
        }

        /// <summary>
        /// The rating of a variant against the market as it stood at launch: G.RatingInputFor, with the
        /// launch medians, value median, loyalty and innovation facts put back where they are frozen.
        /// </summary>
        private double RateRaw(Design d, BenchResult b, double price, Action<RatingInput> tweak)
        {
            var inp = G.RatingInputFor(d, b, price, P.Id, P.Owner);
            var rv = Rv;
            if (inp.Band == Band)
            {
                bool moved = Math.Abs(price - P.Price) > 0.5;
                var here = moved ? G.ShelfAt(P.Price, P.Id) : null;
                var there = moved ? G.ShelfAt(price, P.Id) : null;
                for (int k = 0; k < 5; k++) inp.Medians[k] = moved && here.Medians[k] > 0 ? rv.Med[k] * there.Medians[k] / here.Medians[k] : rv.Med[k];
                inp.ValueMedian = ValueMedianAtLaunch * (moved && here.ValueMedian > 0 ? there.ValueMedian / here.ValueMedian : 1);
                if (!moved) inp.Omega = Omega;
                inp.Brand = rv.Brand;
            }
            inp.FracYear = Market.FracYear(rv.Week);
            int idx = NewcomerIndex;
            inp.CompanyLaunchIndex = idx > 0 ? idx : 99;
            if (rv.FirstEver > 0) inp.FirstEverTiers = Math.Max(1, inp.FirstEverTiers);
            if (rv.NewTier > 0) inp.NewTierInLine = true;
            inp.WeeksSinceSameBand = rv.Cooldown < 0 ? WeeksSinceSameBand : 999;
            inp.AvgLastRatings = AvgLastRatings;
            inp.DefectReputation = rv.DefectRep < -0.01 && Math.Abs(rv.DefectRep + 0.5) > 0.01;
            inp.Scandal = rv.DefectRep <= -0.49 && Math.Abs(rv.DefectRep + 0.3) > 0.01;
            tweak?.Invoke(inp);
            return Rating.Compute(inp).R;
        }

        private static string Kit_Signed(double v) { return (v >= 0 ? "+" : "\u2212") + Math.Abs(v).ToString("0.0"); }
        public static string Money2(double v) { return Math.Abs(v) < 100 ? "$" + v.ToString("0.00") : Game.Money(v); }

        // ---------------------------------------------------------------- the shelf (§8.3)

        public struct ShelfDot
        {
            public Product Product;
            public double Price, Index;   // x: price, y: Score index today
            public bool Player, Subject;
        }

        /// <summary>The band's products on sale today with their live Score index, and the median value slope (index per dollar).</summary>
        public List<ShelfDot> Shelf(out double slope)
        {
            var med = G.Medians(Band);
            var om = Market.Omega(Band, G.FracYear);
            slope = G.ValueMedian(Band) * 100;
            var list = new List<ShelfDot>();
            foreach (var q in G.S.Products)
            {
                if (q.Band != P.Band) continue;
                bool subject = q.Id == P.Id;
                if (!subject && !G.OnSale(q)) continue;
                double qx = Rating.Qx(q.Axis, med, om);
                list.Add(new ShelfDot { Product = q, Price = q.Price, Index = qx * 100, Player = q.Owner < 0, Subject = subject });
            }
            return list;
        }
    }
}
