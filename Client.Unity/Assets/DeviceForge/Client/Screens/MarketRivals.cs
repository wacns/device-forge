using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Market's rivals (§7.5): the three bosses with one trait, their share and when they launch next, a sheet with the
    /// rest behind each; and "Soon", the coming year as pictures on a line.
    /// </summary>
    public sealed partial class MarketScreen
    {
        private struct Trait { public string Pic, Words, Says; }

        /// <summary>How each rival fights, in a picture and a few words, and what their boss says (original text).</summary>
        private static readonly Trait[] Traits =
        {
            new Trait { Pic = "icons/stat_price", Words = "Cuts prices", Says = "Bright shells, prices that sting. Undercut me and I start a price war." },
            new Trait { Pic = "icons/axis_build", Words = "Fine and dear", Says = "I launch rarely, and I never cut a price. A special edition will do." },
            new Trait { Pic = "icons/act_copy", Words = "Copies the best", Says = "Lovely phone you have there. Mine will look familiar, and cost less." },
        };

        private static Trait TraitOf(int i) { return Traits[Mathf.Clamp(i, 0, Traits.Length - 1)]; }
        private static string ShortName(int i) { return Defs.Rivals[i].Name.Split(' ')[0]; }

        // ================================================================ the three bosses

        private double BandShare(int rival, out int phones)
        {
            double s = 0; phones = 0;
            foreach (var p in _onShelf) if (p.Owner == rival) { s += p.LastShare; phones++; }
            return s;
        }

        /// <summary>About how many weeks until the rival's next launch, as far as anyone outside can tell (±8 weeks).</summary>
        private int NextLaunch(int i)
        {
            var rs = G.S.Rivals[i];
            int left = rs.NextRelease - G.S.Week;
            return left <= 0 ? 0 : Math.Max(1, left + Jitter(i, rs.NextRelease));
        }

        private bool Fighting(int i) { var rs = G.S.Rivals[i]; return rs.PriceWarUntil >= G.S.Week || (rs.CloneDue >= 0 && G.ProductById(rs.CloneTarget) != null); }

        private void RefreshRivals(Band band)
        {
            int n = Math.Min(Defs.Rivals.Length, G.S.Rivals.Count);
            var sb = new System.Text.StringBuilder().Append(_band);
            for (int i = 0; i < n; i++)
            {
                int ph;
                sb.Append('|').Append((int)Math.Round(BandShare(i, out ph) * 100)).Append(',').Append(NextLaunch(i)).Append(',').Append(G.S.Rivals[i].Bankrupt).Append(',').Append(Fighting(i));
            }
            string sig = sb.ToString();
            if (sig == _rivalsSig) return;
            _rivalsSig = sig;
            _rivals.Clear();
            var row = HRow(Align.Stretch);
            _rivals.Add(row);
            for (int i = 0; i < n; i++)
            {
                var c = RivalCard(i);
                if (i > 0) c.style.marginLeft = Theme.Gap;
                row.Add(c);
                if (_animate) Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
            }
        }

        private VisualElement RivalCard(int i)
        {
            var t = Theme.T;
            var rs = G.S.Rivals[i];
            var tr = TraitOf(i);
            var col = Theme.OwnerColor(i, 0);
            var card = Kit.Card(18);
            card.name = "rival-" + i;
            card.AddToClassList("df-card--hover");
            card.style.flexGrow = 1; card.style.flexShrink = 1; card.style.flexBasis = 0; card.style.minWidth = 0;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.SpaceBetween;
            if (Layout.Compact) card.style.minHeight = Mathf.Clamp(Shell.ContentSize.y - 92, 190, 280);
            else if (Roomy) card.style.minHeight = Mathf.Min(460, Shell.ContentSize.y * 0.55f);
            Kit.Click(card, () => OpenRival(i));

            card.Add(Kit.Portrait(ArtKeys.Boss(i, Fighting(i)), Layout.Compact ? Mathf.Clamp(Shell.ContentSize.y - 218, 84, 118) : Roomy ? 220 : 150, col, ArtKeys.Emblem(i)));
            var name = Kit.Display(ShortName(i), Theme.FsBig, Theme.Text, true);
            name.style.marginTop = 4;
            name.pickingMode = PickingMode.Ignore;
            card.Add(name);
            if (rs.Bankrupt)
            {
                card.style.opacity = 0.7f;
                card.Add(SellUi.Verdict("icons/state_bad", "Closed down"));
                return card;
            }
            bool war = rs.PriceWarUntil >= G.S.Week;
            var v = war ? SellUi.Verdict("icons/state_warn", "Price war!") : Fighting(i) ? SellUi.Verdict("icons/state_warn", "Copying you!") : SellUi.Verdict(tr.Pic, tr.Words, Theme.FsSmall);
            card.Add(v);
            var figs = HRow();
            figs.style.flexWrap = Wrap.Wrap; figs.style.justifyContent = Justify.Center;
            figs.style.marginTop = t.GapS;
            int phones;
            double share = BandShare(i, out phones);
            int next = NextLaunch(i);
            var a = Kit.Chip("icons/stat_share", phones > 0 ? (share * 100).ToString("0") + "%" : "0%");
            var b = Kit.Chip("icons/calendar", next <= 0 ? "any week" : "~" + next + " wk");
            a.style.marginRight = 4;
            figs.Add(a); figs.Add(b);
            card.Add(figs);
            return card;
        }

        // ================================================================ one rival

        private void OpenRival(int i)
        {
            if (G == null || i >= G.S.Rivals.Count) return;
            using (Theme.Use(World.Market))
            {
                var t = Theme.T;
                var def = Defs.Rivals[i];
                var rs = G.S.Rivals[i];
                var col = Theme.OwnerColor(i, 0);
                var row = HRow(Align.FlexStart);

                // ---- the boss, and what they say
                var left = new VisualElement();
                left.style.width = Layout.Compact ? 176 : 260; left.style.flexShrink = 0;
                left.style.alignItems = Align.Center;
                left.Add(Kit.Portrait(ArtKeys.Boss(i, Fighting(i)), t.Hero * 0.9f, col, ArtKeys.Emblem(i)));
                var says = Kit.Well(10);
                says.style.marginTop = t.Gap;
                says.Add(Kit.Text("“" + TraitOf(i).Says + "”", Theme.FsSmall));
                left.Add(says);
                row.Add(left);

                var right = new VisualElement();
                right.style.marginLeft = t.Gap * 2; right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
                row.Add(right);

                if (rs.Bankrupt) right.Add(SellUi.Verdict("icons/state_bad", "They have left the market", Theme.FsBig));
                else
                {
                    var figs = HRow();
                    figs.style.flexWrap = Wrap.Wrap;
                    void Fig(string key, string v, Color c, Func<string> tip)
                    {
                        var s = new Kit.StatPill(key, v, tip, true);
                        s.SetColor(c);
                        s.style.minHeight = 44; s.style.marginRight = t.Gap; s.style.marginBottom = t.GapS;
                        figs.Add(s);
                    }
                    int next = NextLaunch(i);
                    Fig("icons/calendar", next <= 0 ? "any week" : "~" + next + " weeks", Theme.Text, () => "Their next phone, give or take 8 weeks: nobody outside knows for sure. They launch about every " + def.CadenceWeeks + " weeks." + (rs.Cash < def.LaunchCost ? " They may be too short of money to do it on time." : ""));
                    Fig("icons/cash", CashBracket(rs.Cash), rs.Cash < 0 ? Theme.Red : Theme.Text, () => "A guess from gossip, not their books. A rival closes after half a year in the red." + (rs.WeeksNegative > 0 ? " They have been in the red for " + SellUi.Weeks(rs.WeeksNegative) + "." : ""));
                    figs.Add(Kit.Why(() => "How they fight: " + LowerFirst(def.Reaction) + ". Rivals answer when one of their phones sells much less because of you, for 4 weeks in a row, and at most every 8 weeks. A launch of yours that beats their best by a full point also makes them hurry."));
                    right.Add(figs);
                    if (rs.PriceWarUntil >= G.S.Week) right.Add(SellUi.Verdict("icons/state_warn", "Price war for " + SellUi.Weeks(Math.Max(1, rs.PriceWarUntil - G.S.Week)), Theme.FsSmall));
                    var target = rs.CloneDue >= 0 ? G.ProductById(rs.CloneTarget) : null;
                    if (target != null) right.Add(SellUi.Verdict("icons/act_copy", "Copying your " + target.Name, Theme.FsSmall));

                    // ---- how well they are known in each band
                    var bands = Kit.Well(t.GapS + 2);
                    bands.style.flexDirection = FlexDirection.Row;
                    bands.style.marginTop = t.GapS;
                    for (int b = 0; b < 3; b++)
                    {
                        int bb = b;
                        var bc = new Kit.PicProgress(ArtKeys.Band(b), col, (rs.Brand[b] * 100).ToString("0") + "%");
                        bc.Set((float)rs.Brand[b]);
                        bc.style.flexGrow = 1; bc.style.flexBasis = 0; bc.style.minWidth = 0; bc.style.minHeight = 40;
                        if (b > 0) bc.style.marginLeft = t.Gap;
                        Kit.Tip(bc, () => (rs.Brand[bb] * 100).ToString("0") + "% of the " + BandWord[bb].ToLowerInvariant() + "-price buyers know them; a new phone of theirs starts at half of that. Fans: " + rs.Loyalty[bb].ToString("0.00") + " of 0.50.");
                        bands.Add(bc);
                    }
                    right.Add(bands);

                    // ---- their phones
                    var mine = new List<Product>();
                    foreach (var p in G.S.Products) if (p.Owner == i && G.OnSale(p) && p.Review != null) mine.Add(p);
                    mine.Sort((x, y) => x.Price.CompareTo(y.Price));
                    foreach (var p in mine)
                    {
                        var pp = p;
                        var r = Kit.Well(4);
                        r.style.flexDirection = FlexDirection.Row; r.style.alignItems = Align.Center;
                        r.style.marginTop = t.GapS; r.style.minHeight = 44;
                        r.Add(Kit.Pic(ArtKeys.RivalPhone(i), 38));
                        var n = Kit.Display(p.Name, Theme.Fs, Theme.Text, true);
                        n.style.marginLeft = 6; n.style.flexGrow = 1; n.style.flexBasis = 0; n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden;
                        r.Add(n);
                        void F2(string key, string v, Color c, float w)
                        {
                            var s = new Kit.StatPill(key, v, null, false, t.ChipPic, Theme.FsSmall);
                            s.SetColor(c); s.style.width = w;
                            r.Add(s);
                        }
                        F2("icons/stat_price", Game.Money(p.Price), Theme.Text, 78);
                        F2("icons/star", p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R), 60);
                        F2("icons/stat_sales", Game.Units(LastUnits(p)), Theme.Text, 74);
                        Kit.Click(r, () => OpenPhone(pp));
                        right.Add(r);
                    }
                    if (mine.Count == 0) right.Add(SellUi.Verdict("icons/fx_nothing", "Nothing on sale", Theme.FsSmall));
                }

                // ---- what they did last
                int shown = 0;
                for (int k = G.S.Ticker.Count - 1; k >= 0 && shown < 3; k--)
                {
                    var it = G.S.Ticker[k];
                    if (it.Rival != i) continue;
                    var r = HRow(Align.FlexStart);
                    r.style.marginTop = shown == 0 ? t.Gap : t.GapS;
                    r.Add(Kit.Pic("icons/news", t.ChipPic));
                    var tx = Kit.Text(it.Text, Theme.FsSmall, Theme.TextDim);
                    tx.style.marginLeft = 6; tx.style.flexShrink = 1;
                    r.Add(tx);
                    right.Add(r);
                    shown++;
                }
                Shell.OpenSheet(def.Name, row, 760, true);
            }
        }

        /// <summary>A stable offset in [−8, +8] weeks so the shown window is not centred on the true date (§7.5: ±8 weeks without Market Insight).</summary>
        private int Jitter(int rival, int nextRelease)
        {
            unchecked
            {
                ulong z = G.S.Seed + 0x9E3779B97F4A7C15UL * (ulong)(rival + 1) + 0xBF58476D1CE4E5B9UL * (ulong)(uint)nextRelease;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return (int)(z % 17) - 8;
            }
        }

        private static string CashBracket(double cash)
        {
            if (cash < 0) return "In the red";
            if (cash < 500_000) return "Under $0.5M";
            if (cash < 1_000_000) return "$0.5–1M";
            if (cash < 2_500_000) return "$1–2.5M";
            if (cash < 5_000_000) return "$2.5–5M";
            if (cash < 10_000_000) return "$5–10M";
            if (cash < 25_000_000) return "$10–25M";
            return "Over $25M";
        }

        private static string LowerFirst(string s) { return string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1); }

        // ================================================================ soon

        private struct SoonItem { public int Weeks; public string Pic, Title, Line, Why; public bool Bad; }

        private static int WeeksUntilYear(int year, int week) { return (year - Defs.StartYear) * Defs.WeeksPerYear - week; }

        private static string MustPic(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("colour") ? "parts/display_t3" : n.Contains("stamina") ? "icons/axis_stamina" : "icons/axis_features";
        }

        private static string MustWord(string name) { return name.Contains("stamina") ? "8 hours of battery" : name; }

        private void RefreshSoon(Band band)
        {
            int y = G.Year, wk = G.S.Week, woy = G.WeekOfYear;
            var list = new List<SoonItem>();
            // what everyone will expect within a year, in this band
            foreach (var m in Rating.MustHaves)
            {
                if (!m.Bands[(int)band] || m.Year <= y || m.Year > y + 1) continue;
                var lacking = new List<string>();
                foreach (var p in G.S.Products)
                {
                    if (p.Owner >= 0 || p.Stage > (int)ProductStage.Clearance) continue;
                    int pb = p.LaunchCommitted || p.Stage >= (int)ProductStage.OnSale ? p.Band : (int)Market.BandOf(p.Design.PlannedPrice, y);
                    if (pb == (int)band && !m.Met(p.Design, G.Evaluate(p.Design))) lacking.Add(p.Name);
                }
                list.Add(new SoonItem
                {
                    Weeks = WeeksUntilYear(m.Year, wk), Pic = MustPic(m.Name), Title = MustWord(m.Name), Bad = lacking.Count > 0,
                    Line = lacking.Count > 0 ? lacking[0] + " lacks it" : "Everyone will expect it",
                    Why = "From January " + m.Year + " these buyers expect it. A phone without it loses 0.6 of its score, also one that is on sale already." + (lacking.Count > 0 ? " Missing on: " + string.Join(", ", lacking.ToArray()) + "." : ""),
                });
            }
            // new parts that open for research within a year
            foreach (var tr in Defs.Tracks)
                foreach (var td in Defs.TiersOf(tr.Id))
                    if (td.Year == y + 1)
                        list.Add(new SoonItem
                        {
                            Weeks = WeeksUntilYear(td.Year, wk), Pic = ArtKeys.Tier(tr.Id, td.Tier), Title = ResearchModel.PlainName(tr.Id, td.Tier), Line = "New to research",
                            Why = tr.Name + " step " + td.Tier + ", " + td.Name + ": " + td.Effect + ". Open to research from January " + td.Year + ". Rivals follow half a year to a year and a half later.",
                        });
            // the season
            if (woy < 40) list.Add(new SoonItem { Weeks = 40 - woy, Pic = "icons/stat_buyers", Title = "Holidays", Line = "Many more buyers", Why = "Weeks 40 to 50: 35% more buyers everywhere. Have boxes ready: they take about " + Defs.ContractLeadWeeks + " weeks." });
            else if (woy <= 50) list.Add(new SoonItem { Weeks = 0, Pic = "icons/stat_buyers", Title = "Holidays", Line = "Many more buyers", Why = "35% more buyers for " + SellUi.Weeks(51 - woy) + " more. Then it gets quiet until week 8." });
            if (woy > 50 || woy <= 8) list.Add(new SoonItem { Weeks = woy <= 8 ? 0 : 53 - woy, Pic = "icons/fx_nothing", Title = "Quiet weeks", Line = "Fewer buyers", Why = "Weeks 1 to 8 of a year: 15% fewer buyers everywhere." });
            list.Sort((a, b) => a.Weeks.CompareTo(b.Weeks));

            var need = new List<string>();
            foreach (var m in Rating.MustHaves) if (m.Bands[(int)band] && m.Year <= y) need.Add(m.Name);

            var sb = new System.Text.StringBuilder().Append(_band);
            foreach (var x in list) sb.Append('|').Append(x.Weeks).Append(x.Title).Append(x.Bad).Append(x.Line);
            sb.Append(need.Count);
            string sig = sb.ToString();
            if (sig == _soonSig) return;
            _soonSig = sig;
            FillSoon(_soon, list, need, false);
            if (_soon2 != null) FillSoon(_soon2, list, need, true);
        }

        private void FillSoon(VisualElement host, List<SoonItem> list, List<string> need, bool under)
        {
            var t = Theme.T;
            host.Clear();
            var sc = new ScrollView(ScrollViewMode.Horizontal);
            sc.AddToClassList("df-scroll");
            sc.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            sc.style.flexShrink = 0;
            var row = sc.contentContainer;
            row.style.flexDirection = FlexDirection.Row;
            row.style.minWidth = Length.Percent(100);
            host.Add(sc);
            // the whole width when it fits, a row to swipe when it does not
            var area = Shell.ContentSize;
            bool large = !under && Roomy;
            float w = Mathf.Clamp((area.x - 2 * t.Pad - 8) / Mathf.Max(1, list.Count), Layout.Compact ? 132 : 190, Layout.Compact ? 200 : 300);
            float pic = Layout.Compact ? Mathf.Clamp(area.y - 224 - (need.Count > 0 ? 44 : 0), 64, 112) : large ? 160 : t.CardPic;
            for (int i = 0; i < list.Count; i++)
            {
                var x = list[i];
                var c = new VisualElement();
                c.style.width = w; c.style.flexShrink = 0;
                c.style.alignItems = Align.Center;
                var when = Kit.Chip(x.Weeks <= 0 ? "icons/state_ok" : "icons/calendar", x.Weeks <= 0 ? "now" : SellUi.Weeks(x.Weeks));
                c.Add(when);
                // the line that joins them: the calendar of the coming year
                var line = new VisualElement();
                line.pickingMode = PickingMode.Ignore;
                line.style.alignSelf = Align.Stretch;
                line.style.height = 20; line.style.justifyContent = Justify.Center; line.style.alignItems = Align.Center;
                var bar = new VisualElement();
                bar.style.position = Position.Absolute;
                bar.style.top = 7; bar.style.height = 6; bar.style.left = i == 0 ? w / 2 : 0; bar.style.right = i == list.Count - 1 ? w / 2 : 0;
                bar.style.backgroundColor = Theme.W.Line;
                line.Add(bar);
                line.Add(Kit.Dot(x.Bad ? Theme.Red : Theme.Accent, 16));
                c.Add(line);
                var card = new Kit.PicCard(x.Pic, x.Title, x.Line, null, false, pic);
                card.style.justifyContent = Justify.Center;
                card.style.alignSelf = Align.Stretch;
                card.style.flexGrow = 1;
                card.style.marginLeft = card.style.marginRight = t.GapS;
                if (x.Bad)
                {
                    var bad = Kit.Pic("icons/state_bad", 24);
                    bad.style.position = Position.Absolute; bad.style.right = 6; bad.style.top = 6;
                    card.Add(bad);
                }
                string why = x.Why;
                Kit.Tip(card, () => why);
                c.Add(card);
                row.Add(c);
                if (_animate) Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
            }
            if (need.Count == 0) return;
            var now = HRow();
            now.style.flexWrap = Wrap.Wrap;
            now.style.marginTop = t.Gap;
            now.Add(Kit.Pic("icons/goal", t.StatPic));
            var lab = Kit.Display("Needed now", Theme.Fs, Theme.Text, true);
            lab.style.marginLeft = 6; lab.style.marginRight = t.Gap;
            now.Add(lab);
            foreach (var n in need) { var ch = Kit.Chip(MustPic(n), MustWord(n)); ch.style.marginRight = 6; now.Add(ch); }
            Kit.Tip(now, () => "These buyers expect it already. Every one that is missing costs 0.6 of the score.");
            host.Add(now);
        }
    }
}
