using System;
using System.Collections.Generic;
using System.Text;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The three-line reviews (GAME_DESIGN §8.4). For each persona: a headline from its largest weighted
    /// positive term, a "but" from its largest weighted negative term, and a closer by score bucket.
    /// Lines are keyed by term and sign, so a line never contradicts the sign of the term it explains.
    /// Tokens in braces are filled from the review; a line whose token cannot be filled truthfully (no
    /// rival on sale, a comparison that goes the wrong way) is skipped for the next variant.
    /// Personas: 0 The Benchmark (spec sheets, charts), 1 Pocket Money (value), 2 Field Notes (daily use).
    /// </summary>
    public static class ReviewLines
    {
        /// <summary>One persona's review: headline, the "but", and the closer.</summary>
        public sealed class Lines
        {
            public string Headline, But, Closer;
            public int HeadTerm = -1, ButTerm = -1;   // index into ReviewFacts.Terms, -1 for the fallback lines
            public double Score;                      // the persona's unclamped score
            public string Good, Bad;                  // the same two points in at most five words
            public string GoodPic, BadPic;            // and as pictures
            public bool NoBad;                        // there is no bad point: Bad is one more kind word
        }

        // ---------------------------------------------------------------- the lines (about 120)
        // Key -> per persona -> variants. Keys: Q+ Q- V+ V- F+ F- M- Inew+ Ifirst+ C+ Ccool- Cexp- Cobs-
        // Cthr- Cdef- Cnoup- Hy- none+ none- and close0..close4 (≤ 3.9, 4–5.4, 5.5–6.9, 7–8.4, ≥ 8.5).

        private static readonly Dictionary<string, string[][]> T = new Dictionary<string, string[][]>
        {
            ["Q+"] = new[]
            {
                new[] { "Score index {idx} against a {band} median of 100. Its {best} tests at {bestover}.",
                        "{rivalbest} on our bench, and the overall index of {idx} backs it up.",
                        "Our {best} chart needed a new top line: {bestover}." },
                new[] { "You get more phone than this shelf usually offers: its {best} sits at {bestover}.",
                        "Put it next to the {rival} and it simply has {rivalbestshort}." },
                new[] { "A week in, the {best} is what we kept noticing: {bestover}.",
                        "Day to day it feels a class up, and the {best} is the reason." },
            },
            ["Q-"] = new[]
            {
                new[] { "But the Score index is {idx}, and the {band} median is 100.",
                        "But {rivalworse}, and the totals agree: index {idx}." },
                new[] { "But under the hood it trails the {band} median, with a Score index of {idx}." },
                new[] { "But it feels a step behind its shelf mates, and the index of {idx} says the same.",
                        "But {rivalworse}, and you notice it in a week of use." },
            },
            ["V+"] = new[]
            {
                new[] { "{valuepct} more score per dollar than the {band} median. It sits high on our per-dollar table.",
                        "Per dollar it out-scores the {rivalworsevalue} by a clear margin at {price}." },
                new[] { "At {price} this is {valuepct} more phone per dollar than the {band} median. That is the review.",
                        "{rivalbestcheaper}. Easy maths." },
                new[] { "At {price}, nobody in our group felt short-changed.",
                        "It costs {price} and lives like something dearer." },
            },
            ["V-"] = new[]
            {
                new[] { "But per dollar it scores {valuepct} below the {band} median.",
                        "But at {price} it sits low on our per-dollar table." },
                new[] { "But {price} buys {valuepct} less phone than the median {band} handset.",
                        "But the {rivalbettervalue} gives you more for your money at {rivalprice}." },
                new[] { "But at {price} we expected more from it every day.",
                        "But for {price} the daily experience should be richer." },
            },
            ["F+"] = new[]
            {
                new[] { "No axis sits under the {band} median. A clean sweep on our charts.",
                        "Every one of our five charts puts it at or above the {band} median." },
                new[] { "No corner was cut that you will notice: every axis meets the median.",
                        "Nothing was skimped to hit the price." },
                new[] { "No weak spot turned up all week: every axis clears the {band} median.",
                        "Screen, battery, keys, signal: nothing let us down." },
            },
            ["F-"] = new[]
            {
                new[] { "But {worst} tests at {worstpct} of the {band} median, and buyers here weight it {worstw}.",
                        "But its {worst} result, {worstpct} of the median, drags the whole chart down." },
                new[] { "But the {worst} is where the money was saved: {worstpct} of the median.",
                        "But you pay for it in {worst}, at {worstpct} of what this shelf expects." },
                new[] { "But by Thursday the {worst} was all we talked about, at {worstpct} of the median.",
                        "But {rivalworse}, and you feel it every day." },
            },
            ["M-"] = new[]
            {
                new[] { "But it ships without {missing}, which every {band} spec sheet now lists.",
                        "But there is no {missing} on the spec sheet, and that costs it marks." },
                new[] { "But no {missingbare}. At this price, that is hard to forgive.",
                        "But you would be paying {price} in {year} for a phone with no {missingbare}." },
                new[] { "But living without {missing} in {year} is a daily chore.",
                        "But we missed {missing} within an hour." },
            },
            ["Inew+"] = new[]
            {
                new[] { "The {nth} handset from {company}, and the numbers deserve a close look.",
                        "A newcomer worth charting: {company}'s {nth} device." },
                new[] { "A new name on the shelf: {company}'s {nth} handset is worth your attention." },
                new[] { "{company} is still new to handsets, and this one shows real care.",
                        "You can tell {company} sweated the details on its {nth} device." },
            },
            ["Ifirst+"] = new[]
            {
                new[] { "The first {tier} on sale anywhere. That alone earns it a place on our chart.",
                        "No one else ships a {tier} yet. Our test rig had to catch up." },
                new[] { "The first {tier} you can buy. Early adopters, take note.",
                        "You cannot buy a {tier} anywhere else yet." },
                new[] { "The first {tier} on sale, and you notice it within a day.",
                        "Friends kept asking about the {tier}. Nobody else has one yet." },
            },
            ["C+"] = new[]
            {
                new[] { "{company} has earned trust in {band}, and this model keeps it.",
                        "{company}'s {band} record gives this one a head start." },
                new[] { "Buyers know the {company} name now, and that counts when you sell it on.",
                        "A {company} badge still means something in the {band} aisle." },
                new[] { "It feels like a {company} phone, in the good sense.",
                        "Owners of the last {company} will feel at home from the first call." },
            },
            ["Ccool-"] = new[]
            {
                new[] { "But it lands {weeks} weeks after {company}'s last {band} model. Too soon for a real step." },
                new[] { "But {company} sold you a {band} phone {weeks} weeks ago. Why pay again?" },
                new[] { "But it arrives {weeks} weeks after its sibling and feels like a rerun." },
            },
            ["Cexp-"] = new[]
            {
                new[] { "But {company}'s recent average of {avg} set a high bar, and this does not clear it." },
                new[] { "But after models rated {avg} on average, we expected more from {company}." },
                new[] { "But we know what {company} can do, and this is not its best." },
            },
            ["Cobs-"] = new[]
            {
                new[] { "But it carries parts that are years behind what is on sale." },
                new[] { "But some parts inside are four years old. You are paying for history." },
                new[] { "But the old parts show: it feels like last era's phone." },
            },
            ["Cthr-"] = new[]
            {
                new[] { "But it runs hot and throttles: our PERF runs dropped mid-test." },
                new[] { "But it runs warm, and warm phones do not age well." },
                new[] { "But it got warm in the pocket and slowed down by lunchtime." },
            },
            ["Cdef-"] = new[]
            {
                new[] { "But {company}'s last model came back too often, and we cannot ignore that." },
                new[] { "But {company}'s return rate makes us nervous about this one." },
                new[] { "But after the last model's faults, we are waiting to see how this one holds up." },
            },
            ["Cbulk-"] = new[]
            {
                new[] { "But it is a brick: far more volume than its rivals need." },
                new[] { "But you will need bigger pockets, and those cost extra." },
                new[] { "But it never left the bag: too big for a pocket." },
            },
            ["Cnoup-"] = new[]
            {
                new[] { "But it is under 10% better than its predecessor on our charts." },
                new[] { "But owners of the last model have no reason to upgrade." },
                new[] { "But side by side with the last model, we struggled to tell them apart." },
            },
            ["Hy-"] = new[]
            {
                new[] { "But the launch promised more than our bench measured.",
                        "But the announcement set a bar the numbers do not reach." },
                new[] { "But the hype was louder than the phone.",
                        "But you are paying a little for the show." },
                new[] { "But after that launch show, daily life with it felt ordinary.",
                        "But it never quite lived up to the stage lights." },
            },
            ["none+"] = new[]
            {
                new[] { "Nothing on our charts rises above the {band} field." },
                new[] { "It is hard to find a reason to choose it at {price}." },
                new[] { "It does the job, and not much more." },
            },
            ["none-"] = new[]
            {
                new[] { "We could not find a weak number." },
                new[] { "We looked hard for a catch. There is none." },
                new[] { "Nothing annoyed us all week." },
            },
            ["close0"] = new[]
            {
                new[] { "Avoid. The numbers do not add up.", "Bottom of our tables." },
                new[] { "Keep your money in your pocket.", "Not at any price we can think of." },
                new[] { "We were glad to hand it back.", "Back in the box by Wednesday." },
            },
            ["close1"] = new[]
            {
                new[] { "Below the line on our tables. Wait for the next one.", "A lower-half result." },
                new[] { "Only if it is on sale.", "Wait for a price cut." },
                new[] { "It gets you through the day, just.", "Fine as a spare. Not as your only phone." },
            },
            ["close2"] = new[]
            {
                new[] { "A solid mid-table result.", "Respectable numbers, no records." },
                new[] { "Fair value. Buy it if it fits your hand.", "A sensible buy, not an exciting one." },
                new[] { "A dependable daily phone.", "It earns its place in a pocket." },
            },
            ["close3"] = new[]
            {
                new[] { "Near the top of our charts this season.", "One of the strongest results we have logged." },
                new[] { "Money well spent.", "Easy to recommend at this price." },
                new[] { "We did not want to give it back.", "The one we kept reaching for." },
            },
            ["close4"] = new[]
            {
                new[] { "The new reference device. Every chart starts here.", "The best numbers we have recorded." },
                new[] { "The best money you can spend on a phone this year.", "Buy it. Then tell a friend." },
                new[] { "This one stays in our pocket.", "A phone you build a routine around." },
            },
        };

        /// <summary>Number of review lines in the table (for the credits of the design doc's "about 120").</summary>
        public static int Count
        {
            get { int n = 0; foreach (var kv in T) foreach (var arr in kv.Value) n += arr.Length; return n; }
        }

        // ---------------------------------------------------------------- generation

        public static Lines For(ReviewFacts f, int persona)
        {
            var res = new Lines();
            if (f == null) return res;
            res.Score = f.PersonaScore(persona);
            int seed = f.P.Id * 31 + persona * 7;

            // weighted contributions per term
            int head = -1, but = -1;
            double headV = 0, butV = 0;
            for (int t = 0; t < ReviewFacts.Terms.Length; t++)
            {
                double c = ReviewFacts.Weight(persona, t) * f.Term(t);
                if (c > 1e-6 && Eligible(f, t, true) && c > headV) { headV = c; head = t; }
                if (c < -1e-6 && Eligible(f, t, false) && c < butV) { butV = c; but = t; }
            }
            res.HeadTerm = head;
            res.ButTerm = but;
            res.Headline = Pick(f, persona, head >= 0 ? KeyFor(f, head, true) : "none+", seed) ?? Pick(f, persona, "none+", seed);
            // with no negative term, an axis still under the median is a fair "but" (a fact, not a term's sign)
            string butKey = but >= 0 ? KeyFor(f, but, false) : f.WorstK >= 0 && f.WorstR < 0.98 ? "F-" : "none-";
            if (but < 0 && butKey == "F-") res.ButTerm = 2;
            res.But = Pick(f, persona, butKey, seed + 3) ?? Pick(f, persona, "none-", seed);
            double shown = Math.Max(1, Math.Min(10, res.Score));
            int bucket = shown < 3.95 ? 0 : shown < 5.45 ? 1 : shown < 6.95 ? 2 : shown < 8.45 ? 3 : 4;
            res.Closer = Pick(f, persona, "close" + bucket, seed + 5);
            Brief(f, res, head >= 0 ? KeyFor(f, head, true) : "none+", butKey);
            return res;
        }

        private static readonly string[] AxisNice = { "Fast!", "Lovely screen!", "Lasts for days!", "Feels great!", "So many extras!" };
        private static readonly string[] AxisPoor = { "Too slow.", "Poor screen.", "Weak battery.", "Feels cheap.", "Few extras." };

        /// <summary>The good and the bad point for a card that is read at a glance: a picture and a few words each.</summary>
        private static void Brief(ReviewFacts f, Lines l, string good, string bad)
        {
            string best = f.BestK >= 0 ? DeviceForge.Client.UI.ArtKeys.Axis(f.BestK) : "icons/stat_score", worst = f.WorstK >= 0 ? DeviceForge.Client.UI.ArtKeys.Axis(f.WorstK) : "icons/stat_score";
            switch (good)
            {
                case "Q+": l.Good = f.BestK >= 0 ? AxisNice[f.BestK] : "Better than most."; l.GoodPic = best; break;
                case "V+": l.Good = "Good for the price!"; l.GoodPic = "icons/stat_price"; break;
                case "F+": l.Good = "No weak spots!"; l.GoodPic = "icons/state_ok"; break;
                case "Inew+": l.Good = "A promising newcomer."; l.GoodPic = "icons/state_new"; break;
                case "Ifirst+": l.Good = "First of its kind!"; l.GoodPic = "icons/trophy_innovator"; break;
                case "C+": l.Good = "A name we trust."; l.GoodPic = "icons/fx_loyalty"; break;
                default: l.Good = "It works."; l.GoodPic = "icons/fx_nothing"; break;
            }
            switch (bad)
            {
                case "Q-": case "F-": l.Bad = f.WorstK >= 0 && f.WorstR < 1 ? AxisPoor[f.WorstK] : "Others do more."; l.BadPic = worst; break;
                case "V-": l.Bad = "Too expensive."; l.BadPic = "icons/stat_price"; break;
                case "M-": l.Bad = f.Missing.Count > 0 ? "No " + f.Missing[0].ToLowerInvariant() + "?" : "Something is missing."; l.BadPic = "icons/goal"; break;
                case "Ccool-": l.Bad = "Again, so soon?"; l.BadPic = "icons/stat_time"; break;
                case "Cexp-": l.Bad = "We expected more."; l.BadPic = "icons/fx_reputation"; break;
                case "Cobs-": l.Bad = "Old parts inside."; l.BadPic = "icons/stat_time"; break;
                case "Cthr-": l.Bad = "It gets hot."; l.BadPic = "icons/stat_heat"; break;
                case "Cdef-": l.Bad = "Will it break?"; l.BadPic = "icons/fx_reputation"; break;
                case "Cbulk-": l.Bad = "Too big for pockets."; l.BadPic = "icons/stat_weight"; break;
                case "Cnoup-": l.Bad = "Same as the last."; l.BadPic = "icons/act_copy"; break;
                case "Hy-": l.Bad = "Too much show."; l.BadPic = "icons/stat_reach"; break;
                default: l.Bad = "Nothing to complain about."; l.BadPic = "icons/state_ok"; break;
            }
            l.NoBad = bad == "none-";
        }

        /// <summary>The short pull quote for a card: the headline.</summary>
        public static string PullQuote(ReviewFacts f, int persona) { return For(f, persona).Headline; }

        /// <summary>Whether a term's lines can be used with this sign (some positive values carry a caveat).</summary>
        private static bool Eligible(ReviewFacts f, int t, bool positive)
        {
            var rv = f.Rv;
            switch (t)
            {
                case 0: return positive ? rv.Qx > 1.02 && f.BestR > 1.0 : rv.Qx < 0.98;
                case 1: return positive ? rv.ValueX > 1.02 : rv.ValueX < 0.98;
                case 2: return positive ? rv.F >= 0.2499 : f.WorstK >= 0 && rv.R_k[f.WorstK] < 1.0;
                case 3: return !positive && f.Missing.Count > 0;
                case 4: return positive && (rv.FirstEver > 0 && f.FirstTier != null || rv.Newcomer > 0);
                case 5:
                    if (positive) return rv.Brand > 0;
                    return rv.Cooldown < 0 || rv.Expectation < 0 || rv.Obsolete < 0 || rv.Throttle < 0 || rv.DefectRep < 0 || rv.NoUpgrade < 0 || rv.Bulk < 0;
                default: return !positive;
            }
        }

        private static string KeyFor(ReviewFacts f, int t, bool positive)
        {
            var rv = f.Rv;
            switch (t)
            {
                case 0: return positive ? "Q+" : "Q-";
                case 1: return positive ? "V+" : "V-";
                case 2: return positive ? "F+" : "F-";
                case 3: return "M-";
                case 4: return rv.FirstEver > 0 && f.FirstTier != null ? "Ifirst+" : "Inew+";
                case 5:
                {
                    if (positive) return "C+";
                    // the largest negative sub-term
                    var subs = new[] { rv.Cooldown, rv.Expectation, rv.Obsolete, rv.Throttle, rv.DefectRep, rv.NoUpgrade, rv.Bulk };
                    string[] keys = { "Ccool-", "Cexp-", "Cobs-", "Cthr-", "Cdef-", "Cnoup-", "Cbulk-" };
                    int bi = 0;
                    for (int i = 1; i < subs.Length; i++) if (subs[i] < subs[bi]) bi = i;
                    return keys[bi];
                }
                default: return "Hy-";
            }
        }

        private static string Pick(ReviewFacts f, int persona, string key, int seed)
        {
            string[][] byPersona;
            if (!T.TryGetValue(key, out byPersona)) return null;
            var vars = byPersona[Math.Max(0, Math.Min(byPersona.Length - 1, persona))];
            int start = Math.Abs(seed) % vars.Length;
            for (int i = 0; i < vars.Length; i++)
            {
                string s = Fill(f, vars[(start + i) % vars.Length]);
                if (s != null) return s;
            }
            return null;
        }

        // ---------------------------------------------------------------- tokens

        private static string Fill(ReviewFacts f, string template)
        {
            var sb = new StringBuilder();
            int i = 0;
            while (i < template.Length)
            {
                char c = template[i];
                if (c != '{') { sb.Append(c); i++; continue; }
                int j = template.IndexOf('}', i);
                if (j < 0) { sb.Append(template, i, template.Length - i); break; }
                string v = Token(f, template.Substring(i + 1, j - i - 1));
                if (v == null) return null;
                sb.Append(v);
                i = j + 1;
            }
            string s = sb.ToString();
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        private static string Token(ReviewFacts f, string tok)
        {
            var rv = f.Rv;
            var p = f.P;
            var rival = f.Rival;
            switch (tok)
            {
                case "name": return p.Name;
                case "company": return f.OwnerName;
                case "band": return f.BandName;
                case "year": return f.Year.ToString();
                case "price": return Game.Money(p.Price);
                case "idx": return (rv.Qx * 100).ToString("0");
                case "best": return f.BestK >= 0 ? ReviewFacts.AxisWords[f.BestK] : null;
                case "bestpct": return f.BestK >= 0 && f.BestR > 1.005 && f.BestR < 1.995 ? ((f.BestR - 1) * 100).ToString("0") + "%" : null;
                case "bestover":
                    if (f.BestK < 0 || f.BestR <= 1.005) return null;
                    return f.BestR >= 1.995 ? "double the " + f.BandName + " median or more" : ((f.BestR - 1) * 100).ToString("0") + "% over the " + f.BandName + " median";
                case "worst": return f.WorstK >= 0 ? ReviewFacts.AxisWords[f.WorstK] : null;
                case "worstpct": return f.WorstK >= 0 && f.WorstR < 0.995 ? ReviewFacts.Pct(f.WorstR) : null;
                case "worstw": return f.WorstK >= 0 ? ReviewFacts.Pct(f.Omega[f.WorstK]) : null;
                case "valuepct":
                {
                    double d = Math.Abs(rv.ValueX - 1) * 100;
                    return d >= 1 ? d.ToString("0") + "%" : null;
                }
                case "missing": return f.Missing.Count > 0 ? Article(f.Missing[0].ToLowerInvariant()) : null;
                case "missingbare": return f.Missing.Count > 0 ? f.Missing[0].ToLowerInvariant() : null;
                case "rivalbettervalue":
                case "rivalworsevalue":
                {
                    if (rival == null || rival.Price <= 0 || p.Price <= 0) return null;
                    double mine = rv.Qx / p.Price;
                    double theirs = Rating.Qx(rival.Axis, rv.Med, f.Omega) / rival.Price;
                    bool better = theirs > mine * 1.03, worse = theirs < mine / 1.03;
                    if (tok == "rivalbettervalue" ? !better : !worse) return null;
                    return RivalName(f, rival);
                }
                case "tier": return f.FirstTier;
                case "nth":
                {
                    int n = f.NewcomerIndex;
                    string[] w = { null, "first", "second", "third", "fourth" };
                    return n >= 1 && n <= 4 ? w[n] : null;
                }
                case "weeks": return f.WeeksSinceSameBand > 0 ? f.WeeksSinceSameBand.ToString("0") : null;
                case "avg": return f.AvgLastRatings > 0 ? f.AvgLastRatings.ToString("0.0") : null;
                case "rival": return rival != null ? RivalName(f, rival) : null;
                case "rivalprice": return rival != null ? Game.Money(rival.Price) : null;
                case "rivalbest":
                case "rivalbestshort":
                case "rivalbestcheaper":
                {
                    if (rival == null || f.BestK < 0) return null;
                    double a = p.Axis[f.BestK], b = rival.Axis[f.BestK];
                    if (b <= 0 || a < b * 1.08) return null;
                    string more = ((a / b - 1) * 100).ToString("0") + "% more " + ReviewFacts.AxisWords[f.BestK];
                    if (tok == "rivalbestshort") return more;
                    if (tok == "rivalbest") return more + " than the " + RivalName(f, rival);
                    double gap = rival.Price - p.Price;
                    if (gap < 1) return null;
                    return more + " than the " + RivalName(f, rival) + " for " + Game.Money(gap) + " less";
                }
                case "rivalworse":
                {
                    if (rival == null || f.WorstK < 0) return null;
                    double a = p.Axis[f.WorstK], b = rival.Axis[f.WorstK];
                    if (a <= 0 || b < a * 1.08) return null;
                    return "the " + RivalName(f, rival) + " has " + ((b / a - 1) * 100).ToString("0") + "% more " + ReviewFacts.AxisWords[f.WorstK];
                }
                default: return null;
            }
        }

        private static string RivalName(ReviewFacts f, Product q)
        {
            string owner = f.G.OwnerName(q.Owner);
            return q.Name.StartsWith(owner, StringComparison.OrdinalIgnoreCase) ? q.Name : owner + " " + q.Name;
        }

        private static string Article(string noun)
        {
            if (noun.Length == 0) return noun;
            if (char.IsDigit(noun[0])) return noun;
            return ("aeiou".IndexOf(noun[0]) >= 0 ? "an " : "a ") + noun;
        }
    }
}
