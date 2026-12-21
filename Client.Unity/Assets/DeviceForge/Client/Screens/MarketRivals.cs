using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Market board's right column: the Coming strip (must-haves a year ahead, new tiers, the
    /// season), one card per rival (§7.5) and the Wire history of headlines.
    /// </summary>
    public sealed partial class MarketScreen
    {
        /// <summary>One flavour line per rival, under its personality (original text).</summary>
        private static readonly string[] RivalFlavour =
        {
            "Chunky, bright shells at prices that sting. Lives in Value and fights for every unit.",
            "Thin chamfered shells, priced like jewellery. Slow, careful launches aimed at Flagship.",
            "Watches what sells, then ships its own take a few months later for a little less.",
        };

        private void BuildRight(VisualElement col)
        {
            BuildComing(col);
            BuildRivalsWire(col);
        }

        private void BuildComing(VisualElement col)
        {
            VisualElement h;
            var coming = Section("Coming in the next 12 months", () => "Must-haves are announced a year before they apply. A product without one loses 0.6 rating for each, on the shelf as well as in new reviews.", out h);
            _comingBody = new VisualElement();
            _comingBody.style.marginTop = 8;
            coming.Add(_comingBody);
            col.Add(coming);
        }

        /// <summary>The Rivals / Wire tabs, the rival cards and the Wire history.</summary>
        private void BuildRivalsWire(VisualElement col)
        {
            VisualElement h;
            _rightTabsHost = new VisualElement();
            _rightTabsHost.style.marginBottom = 12;
            _rightTabsHost.style.flexShrink = 0;
            col.Add(_rightTabsHost);

            _rivalsHost = new VisualElement();
            _rivalsHost.style.flexShrink = 0;
            col.Add(_rivalsHost);

            _wireCard = Section("Wire", () => "The trade press: rival launches and moves, your sell-outs, scandals. Newest first. The strip along the bottom of the screen shows the latest line.", out h);
            _wireCountLabel = Kit.Dim("", Theme.FsTiny);
            h.Add(_wireCountLabel);
            _wireBody = new VisualElement();
            _wireBody.style.marginTop = 8;
            _wireCard.Add(_wireBody);
            col.Add(_wireCard);
            ShowRightTab(RightTab, false);
        }

        /// <summary>Which pane the right column shows below the Coming strip: 0 rivals, 1 the Wire.</summary>
        public static int RightTab;

        /// <summary>Opens the Market board with the Wire history in view (for the bottom ticker).</summary>
        public static void OpenWire(App.Shell shell)
        {
            if (Layout.Compact) { shell.OpenWire(); return; }   // no Wire column on Compact: the shell's Wire sheet
            RightTab = 1;
            RegularTab = 1;   // Regular: the Rivals pane holds the Rivals / Wire tabs
            shell.Show(App.ScreenId.Market);
        }

        private VisualElement _rightTabsHost, _wireCard;
        private int _rightTabShown = -1;

        private void ShowRightTab(int tab, bool animate)
        {
            RightTab = Mathf.Clamp(tab, 0, 1);
            if (_rightTabsHost == null || _wireCard == null) return;
            if (_rightTabShown != RightTab)
            {
                _rightTabsHost.Clear();
                _rightTabsHost.Add(Kit.Tabs(new[] { "Rivals", "Wire" }, RightTab, i => ShowRightTab(i, true)));
            }
            _rightTabShown = RightTab;
            _rivalsHost.style.display = RightTab == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _wireCard.style.display = RightTab == 1 ? DisplayStyle.Flex : DisplayStyle.None;
            if (animate) Tween.FadeIn(RightTab == 0 ? _rivalsHost : _wireCard, 0.2f);
        }

        private static int WeeksUntilYear(int year, int week) { return (year - Defs.StartYear) * Defs.WeeksPerYear - week; }

        // ================================================================ coming

        private void RefreshComing(Band band)
        {
            _comingBody.Clear();
            int y = G.Year, wk = G.S.Week;
            int n = 0;

            // must-haves arriving within a year, in this band
            foreach (var m in Rating.MustHaves)
            {
                if (!m.Bands[(int)band] || m.Year <= y || m.Year > y + 1) continue;
                int weeks = WeeksUntilYear(m.Year, wk);
                var lacking = new List<string>();
                foreach (var p in G.S.Products)
                {
                    if (p.Owner >= 0 || p.Stage > (int)ProductStage.Clearance) continue;
                    int pb = p.LaunchCommitted || p.Stage >= (int)ProductStage.OnSale ? p.Band : (int)Market.BandOf(p.Design.PlannedPrice, y);
                    if (pb != (int)band) continue;
                    if (!m.Met(p.Design, G.Evaluate(p.Design))) lacking.Add(p.Name);
                }
                string sub = "Expected in " + Defs.BandNames[(int)band] + " from Jan " + m.Year + ". Without it: −0.6 rating.";
                if (lacking.Count > 0) sub += " Missing on your " + string.Join(", ", lacking.ToArray()) + ".";
                ComingItem(IconKind.Warn, lacking.Count > 0 ? Theme.Red : Theme.Warn, "Must-have: " + m.Name, sub, "in " + weeks + " wk", n++, null);
            }

            // new tiers whose date gate opens within a year
            foreach (var tr in Defs.Tracks)
                foreach (var td in Defs.TiersOf(tr.Id))
                {
                    if (td.Year != y + 1) continue;
                    int weeks = WeeksUntilYear(td.Year, wk);
                    var tdx = td; var trx = tr;
                    ComingItem(IconKind.Flask, Theme.Teal, trx.Name + ": " + tdx.Name, null, "in " + weeks + " wk", n++,
                        () => "New " + trx.Name + " tier " + tdx.Tier + ", " + tdx.Name + ": " + tdx.Effect + ". Open to research from Jan " + tdx.Year + ". Rivals use new tiers only after their usual lag of half a year to a year and a half.");
                }

            // the season
            int woy = G.WeekOfYear;
            if (woy < 40)
                ComingItem(IconKind.Market, Theme.Warn, "Holiday season", null, "in " + (40 - woy) + " wk", n++, () => "Weeks 40 to 50: 35% more buyers in every band. Stock up before it starts: batches take " + Defs.ContractLeadWeeks + " weeks to arrive.");
            else if (woy <= 50)
                ComingItem(IconKind.Market, Theme.Warn, "Holiday season now", null, (51 - woy) + " wk left", n++, () => "35% more buyers until week 50, then the new-year lull (15% fewer) runs to week 8.");
            else
                ComingItem(IconKind.Market, Theme.Blue, "New-year lull", null, "in " + (53 - woy) + " wk", n++, () => "Weeks 1 to 8: 15% fewer buyers in every band.");

            // must-haves already in force here
            var inForce = new List<string>();
            foreach (var m in Rating.MustHaves) if (m.Bands[(int)band] && m.Year <= y) inForce.Add(m.Name + " (since " + m.Year + ")");
            var f = Kit.Text(inForce.Count > 0 ? "In force in " + Defs.BandNames[(int)band] + ": " + string.Join(", ", inForce.ToArray()) + "." : "No must-haves apply in " + Defs.BandNames[(int)band] + " yet.", Theme.FsTiny, Theme.TextFaint);
            f.style.marginTop = 8;
            _comingBody.Add(f);

            if (n == 1)
            {
                var none = Kit.Text("No must-haves or new tiers arrive in the next 12 months.", Theme.FsTiny, Theme.TextFaint);
                none.style.marginTop = 4;
                _comingBody.Add(none);
            }
        }

        private void ComingItem(IconKind icon, Color c, string title, string sub, string when, int index, Func<string> tip)
        {
            var row = HRow(Align.FlexStart);
            row.style.marginTop = index == 0 ? 0 : Layout.Touch ? 0 : 8;
            if (Layout.Touch) { row.style.minHeight = Theme.T.MinTarget; row.style.alignItems = Align.Center; }   // a tap opens the tip
            var ic = new Icon(icon, 18, c);
            if (!Layout.Touch) ic.style.marginTop = 2;
            row.Add(ic);
            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.marginLeft = 10;
            var top = HRow();
            var t = Kit.Strong(title, Theme.FsSmall, Theme.Text);
            t.style.flexShrink = 1;
            top.Add(t);
            top.Add(Kit.Spacer());
            var w = Kit.Display(when.ToUpperInvariant(), Theme.FsTiny, c);
            w.style.marginLeft = 8; w.style.whiteSpace = WhiteSpace.NoWrap; w.style.flexShrink = 0;
            top.Add(w);
            col.Add(top);
            if (!string.IsNullOrEmpty(sub))
            {
                var s = Kit.Text(sub, Theme.FsTiny, Theme.TextDim);
                s.style.marginTop = 2;
                col.Add(s);
            }
            row.Add(col);
            if (tip != null) Kit.Tip(row, tip);
            _comingBody.Add(row);
            if (_animate) Tween.FadeIn(row, 0.25f, 0.05f * index);
        }

        // ================================================================ rival cards

        private void RefreshRivals(Band band)
        {
            _rivalsHost.Clear();
            for (int i = 0; i < Defs.Rivals.Length && i < G.S.Rivals.Count; i++)
            {
                var card = RivalCard(i, band);
                _rivalsHost.Add(card);
                if (_animate) Tween.FadeIn(card, 0.3f, 0.06f * i);
            }
        }

        private VisualElement RivalCard(int i, Band band)
        {
            var def = Defs.Rivals[i];
            var rs = G.S.Rivals[i];
            var c = Theme.OwnerColor(i, 0);
            var card = Kit.Card(Layout.Wide ? 16 : 18);
            card.style.marginBottom = Theme.Gap;
            card.style.flexShrink = 0;
            card.style.borderLeftWidth = 3; card.style.borderLeftColor = c;
            if (_frame == Frame.Compact) { card.style.width = 300; card.style.marginRight = Theme.Gap; card.style.marginBottom = 0; }
            else if (_frame == Frame.Regular) card.style.width = Length.Percent(49);

            // ---- name, personality, status
            var head = HRow();
            head.Add(Kit.Dot(c, 12));
            var nm = Kit.Display(def.Name, Theme.FsBig, c, true);
            nm.style.marginLeft = 10;
            head.Add(nm);
            head.Add(Kit.Spacer());
            if (rs.Bankrupt) head.Add(Kit.Chip("BANKRUPT", Theme.Red));
            else if (rs.PriceWarUntil >= G.S.Week)
            {
                var pw = Kit.Chip("PRICE WAR · " + (rs.PriceWarUntil - G.S.Week) + " WK", Theme.Red);
                Kit.Tip(pw, () => "You undercut " + def.Name + " in Value by more than 15%. It answered by pricing its cheapest Value model 3% under yours, and holds that for 12 weeks.");
                head.Add(pw);
            }
            card.Add(head);
            var pers = Kit.Strong(def.Personality, Theme.FsSmall, Theme.Text);
            pers.style.marginTop = 6;
            card.Add(pers);
            if (i < RivalFlavour.Length)
            {
                var fl = Kit.Text(RivalFlavour[i], Theme.FsTiny, Theme.TextDim);
                fl.style.marginTop = 2;
                card.Add(fl);
            }
            var react = HRow(Align.FlexStart);
            react.style.marginTop = 8;
            react.style.backgroundColor = new Color(c.r, c.g, c.b, 0.08f);
            Kit.Radius(react, 6);
            Kit.Pad(react, 8);
            var rIcon = new Icon(IconKind.Warn, 16, c);
            react.Add(rIcon);
            var rt = Kit.Text("How it fights: " + LowerFirst(def.Reaction) + ".", Theme.FsTiny, Theme.Text);
            rt.style.marginLeft = 8; rt.style.flexShrink = 1;
            react.Add(rt);
            Kit.Tip(react, () => "Rivals answer when one of their products sells under 60% of what it would sell without you for 4 straight weeks, at most once every 8 weeks. Echoline instead copies a product of yours that stays in its band's top two for 4 weeks. A launch of yours rated a full point above a rival's best in a band also brings that rival's next launch forward.");
            card.Add(react);

            if (rs.Bankrupt)
            {
                var gone = Kit.Dim(def.Name + " has left the market.", Theme.FsSmall);
                gone.style.marginTop = 10;
                card.Add(gone);
                AddRivalTicker(card, i);
                return card;
            }

            // ---- stats: cash, next launch, share here
            var stats = HRow(Align.FlexStart);
            stats.style.marginTop = 12;
            stats.style.justifyContent = Justify.SpaceBetween;
            var cash = SmallStat("Cash", CashBracket(rs.Cash), rs.Cash < 0 ? Theme.Red : Theme.Text);
            Kit.Tip(cash, () => "A rough bracket from trade gossip, not their books. A rival pays about $8k a week plus 1.5% of its revenue in overheads, and goes under after 26 weeks below zero." + (rs.WeeksNegative > 0 ? " It has been in the red for " + rs.WeeksNegative + " weeks." : ""));
            stats.Add(cash);

            int left = rs.NextRelease - G.S.Week;
            int mid = Math.Max(0, left + Jitter(i, rs.NextRelease));
            int lo = Math.Max(0, mid - 8), hi = mid + 8;
            string nextText = left <= 0 ? "any week" : mid <= 1 ? "~1 wk" : "~" + mid + " wk";
            var next = SmallStat("Next launch", nextText, Theme.Text);
            bool shortCash = rs.Cash < def.LaunchCost;
            Kit.Tip(next, () => "Due in about " + mid + " weeks: somewhere between " + lo + " and " + hi + " weeks from now. Without inside sources, launch windows are only known to ±8 weeks. "
                + def.Name + " launches about every " + def.CadenceWeeks + " weeks." + (shortCash ? " It may be too short of cash to launch on time." : ""));
            stats.Add(next);

            double share = 0; int nHere = 0;
            foreach (var p in _onShelf) if (p.Owner == i) { share += p.LastShare; nHere++; }
            var sh = SmallStat("Band share", nHere > 0 ? (share * 100).ToString("0") + "%" : "—", nHere > 0 ? c : Theme.TextFaint);
            double shx = share; int nh = nHere;
            Kit.Tip(sh, () => nh == 0 ? def.Name + " sells nothing in " + Defs.BandNames[_band] + " right now." : def.Name + " took " + (shx * 100).ToString("0.0") + "% of the units sold in " + Defs.BandNames[_band] + " last week with " + nh + " product" + (nh == 1 ? "" : "s") + ".");
            stats.Add(sh);
            card.Add(stats);

            if (rs.CloneDue >= 0)
            {
                var target = G.ProductById(rs.CloneTarget);
                if (target != null)
                {
                    var cl = HRow();
                    cl.style.marginTop = 8;
                    cl.Add(new Icon(IconKind.Warn, 16, Theme.Warn));
                    var ct = Kit.Text("Working on a copy of your " + target.Name + ". Expect it at about 90% of your price.", Theme.FsTiny, Theme.Warn);
                    ct.style.marginLeft = 8; ct.style.flexShrink = 1;
                    cl.Add(ct);
                    card.Add(cl);
                }
            }

            // ---- brand awareness and loyalty per band
            var bands = HRow(Align.FlexStart);
            bands.style.marginTop = 12;
            for (int b = 0; b < 3; b++)
            {
                int bb = b;
                var bc = new VisualElement();
                bc.style.flexGrow = 1; bc.style.flexBasis = 0;
                if (b > 0) bc.style.marginLeft = 12;
                var cap = Kit.Caps(Defs.BandNames[b], b == (int)band ? Theme.Text : Theme.TextFaint);
                bc.Add(cap);
                var bar = new Kit.Bar(c, 5);
                bar.style.marginTop = 5;
                float v = (float)rs.Brand[b];
                if (_animate) { bar.SetValue(0); Tween.To(0.6f, t => bar.SetValue(v * t), Tween.OutCubic, null, 0.1f + 0.05f * b, bar); }
                else bar.SetValue(v);
                bc.Add(bar);
                var nums = Kit.Display((rs.Brand[b] * 100).ToString("0") + "% aware" + (rs.Loyalty[b] >= 0.005 ? "\n+" + rs.Loyalty[b].ToString("0.00") + " loyal" : ""), Theme.FsTiny, b == (int)band ? Theme.TextDim : Theme.TextFaint);
                nums.style.marginTop = 4;
                bc.Add(nums);
                Kit.Tip(bc, () => def.Name + " in " + Defs.BandNames[bb] + ": brand awareness " + (rs.Brand[bb] * 100).ToString("0") + "% (its new products start at half of it), loyalty " + rs.Loyalty[bb].ToString("0.00") + " of 0.5 (added straight to buyers' appeal for everything it sells there).");
                bands.Add(bc);
            }
            card.Add(bands);

            // ---- products on sale
            var mine = new List<Product>();
            foreach (var p in G.S.Products) if (p.Owner == i && G.OnSale(p) && p.Review != null) mine.Add(p);
            mine.Sort((a, b) => a.Band != b.Band ? a.Band.CompareTo(b.Band) : a.Price.CompareTo(b.Price));
            bool slim = _frame == Frame.Compact;   // a 300 u card: shelf appeal stays in the row's tip
            float wName = slim ? 72 : 82, wPrice = slim ? 52 : 60, wScore = 52;
            var ph = HRow();
            ph.style.marginTop = 14;
            void Head(string t, float w, bool title = false)
            {
                var l = Kit.Caps(t, title ? Theme.TextDim : Theme.TextFaint);
                l.style.whiteSpace = WhiteSpace.NoWrap;
                if (w > 0) { l.style.width = w; l.style.flexShrink = 0; }
                if (!title) { l.style.letterSpacing = 0; l.style.unityTextAlign = TextAnchor.MiddleRight; }
                ph.Add(l);
            }
            Head("On sale", wName + 16, true);
            if (mine.Count > 0)
            {
                Head("Price", wPrice); Head("Review", wScore);
                if (!slim) Head("Appeal", wScore);
                ph.Add(Kit.Spacer());
                Head("Units", 0);
            }
            card.Add(ph);
            if (mine.Count == 0)
            {
                var none = Kit.Dim("Nothing on sale.", Theme.FsTiny);
                none.style.marginTop = 4;
                card.Add(none);
            }
            foreach (var p in mine)
            {
                var r = HRow();
                r.style.marginTop = 5;
                bool here = p.Band == (int)band;
                var pn = Kit.Display(p.Name, Theme.FsSmall, here ? Theme.Text : Theme.TextDim, here);
                pn.style.width = wName;
                r.Add(pn);
                var bt = Kit.Display(Defs.BandNames[p.Band].Substring(0, 1), Theme.FsTiny, here ? c : Theme.TextFaint, true);
                bt.style.width = 16;
                r.Add(bt);
                var pr = Kit.Display(Game.Money(p.Price), Theme.FsSmall, Theme.Text);
                pr.style.width = wPrice; pr.style.unityTextAlign = TextAnchor.MiddleRight;
                r.Add(pr);
                var rv = Kit.Display(p.Review.R.ToString("0.0"), Theme.FsSmall, Theme.RatingColor(p.Review.R), true);
                rv.style.width = wScore; rv.style.unityTextAlign = TextAnchor.MiddleRight;
                r.Add(rv);
                var ra = Kit.Display(p.Reff.ToString("0.0"), Theme.FsTiny, Theme.RatingColor(p.Reff));
                ra.style.width = wScore; ra.style.unityTextAlign = TextAnchor.MiddleRight;
                if (!slim) r.Add(ra);
                r.Add(Kit.Spacer());
                var u = Kit.Display(LastUnits(p).ToString("N0") + "/wk", Theme.FsTiny, Theme.TextDim);
                r.Add(u);
                var pp = p;
                Kit.Tip(r, () => pp.Name + " (" + Defs.BandNames[pp.Band] + "): " + Game.Money(pp.Price) + ", reviewed " + pp.Review.R.ToString("0.0") + ", shelf appeal now " + pp.Reff.ToString("0.0") + ", " + (pp.A * 100).ToString("0") + "% aware, " + LastUnits(pp).ToString("N0") + " units last week, " + (G.S.Week - pp.LaunchWeek) + " weeks on sale.");
                card.Add(r);
            }

            AddRivalTicker(card, i);
            return card;
        }

        private void AddRivalTicker(VisualElement card, int i)
        {
            var lines = new List<TickerItem>();
            for (int k = G.S.Ticker.Count - 1; k >= 0 && lines.Count < 3; k--)
                if (G.S.Ticker[k].Rival == i) lines.Add(G.S.Ticker[k]);
            if (lines.Count == 0) return;
            var cap = Kit.Caps("Latest");
            cap.style.marginTop = 14;
            card.Add(cap);
            foreach (var t in lines)
            {
                var w = Kit.Display(Game.DateString(Math.Max(0, t.Week)).ToUpperInvariant(), 12, Theme.TextFaint);
                w.style.marginTop = 6; w.style.whiteSpace = WhiteSpace.NoWrap;
                card.Add(w);
                var tx = Kit.Text(t.Text, Theme.FsTiny, Theme.TextDim);
                tx.style.marginTop = 1;
                card.Add(tx);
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

        private static VisualElement SmallStat(string label, string value, Color c)
        {
            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexBasis = 0;
            var l = Kit.Caps(label);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            col.Add(l);
            var v = Kit.Display(value, Theme.Fs, c, true);
            v.style.marginTop = 2; v.style.whiteSpace = WhiteSpace.NoWrap;
            col.Add(v);
            return col;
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

        private static string LowerFirst(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        // ================================================================ wire

        private TickerItem _wireLast;

        private void RefreshWire()
        {
            var t = G.S.Ticker;
            var last = t.Count > 0 ? t[t.Count - 1] : null;
            if (_wireSeen >= 0 && ReferenceEquals(last, _wireLast) && _wireBody.childCount > 0) return;
            int fresh = 0;
            if (_wireSeen >= 0) { int at = _wireLast == null ? -1 : t.LastIndexOf(_wireLast); fresh = at < 0 ? Math.Min(3, t.Count) : t.Count - 1 - at; }
            _wireSeen = t.Count;
            _wireLast = last;
            _wireBody.Clear();
            int shown = Math.Min(30, t.Count);
            _wireCountLabel.text = t.Count == 0 ? "" : "LAST " + shown;
            if (t.Count == 0)
            {
                _wireBody.Add(Kit.Dim("No headlines yet. Rival launches and moves will show up here.", Theme.FsSmall));
                return;
            }
            for (int k = 0; k < shown; k++)
            {
                var item = t[t.Count - 1 - k];
                var c = WireColor(item);
                var row = HRow(Align.Stretch);
                row.style.marginTop = k == 0 ? 0 : 8;
                var bar = new VisualElement();
                bar.style.width = 3; bar.style.backgroundColor = c; bar.style.flexShrink = 0;
                Kit.Radius(bar, 1.5f);
                row.Add(bar);
                var col = new VisualElement();
                col.style.marginLeft = 10; col.style.flexShrink = 1; col.style.flexGrow = 1;
                var top = HRow();
                top.Add(Kit.Display(Game.DateString(Math.Max(0, item.Week)).ToUpperInvariant(), 12, Theme.TextFaint));
                if (item.Rival >= 0 && item.Rival < Defs.Rivals.Length)
                {
                    var who = Kit.Display(Defs.Rivals[item.Rival].Name.ToUpperInvariant(), Theme.FsTiny, c, true);
                    who.style.marginLeft = 8;
                    top.Add(who);
                }
                col.Add(top);
                var tx = Kit.Text(item.Text, Theme.FsTiny, item.Kind == 0 ? Theme.TextDim : Theme.Text);
                tx.style.marginTop = 2;
                col.Add(tx);
                row.Add(col);
                _wireBody.Add(row);
                if (k < fresh) Tween.SlideIn(row, 30, 0.3f, 0.05f * k);
            }
        }

        private Color WireColor(TickerItem item)
        {
            switch (item.Kind)
            {
                case 1: return item.Rival >= 0 ? Theme.OwnerColor(item.Rival, 0) : OwnerColor(-1);
                case 2: return Theme.Lime;
                case 3: return Theme.Red;
                default: return Theme.TextFaint;
            }
        }
    }
}
