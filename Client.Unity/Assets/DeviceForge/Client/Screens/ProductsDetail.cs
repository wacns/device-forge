using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Everything about one phone behind the card's "?" (docs/VISUAL.md §3.5): its numbers with a picture each, the sales
    /// history, "Where did my sales go?" (§7.6) and the phones it stands next to in the shop.
    /// </summary>
    public static class ProductDetail
    {
        public const int TabNumbers = 0, TabSales = 1, TabShop = 2, TabInside = 3;

        /// <summary>The whole sheet: numbers, sales, the shop and the inside, each behind a picture tab and made when it is first opened.</summary>
        public static VisualElement Body(Shell shell, Game g, Product p, int tab, Action<int> tabbed = null)
        {
            var root = new VisualElement();
            var panes = new SellPanes(new[]
            {
                new PicTab("icons/stat_score", "Numbers"), new PicTab("icons/stat_sales", "Sales"), new PicTab("icons/nav_market", "Shop"), new PicTab("icons/act_compare", "Specs"),
            }, tab);
            panes.Bar.style.marginBottom = Theme.T.Gap;
            root.Add(panes.Bar);
            root.Add(panes.Host);
            for (int i = 0; i < 4; i++) panes.Add(new VisualElement());
            void Fill(int i)
            {
                var pane = panes.Host[i];
                if (pane.childCount > 0) return;
                using (Theme.Use(World.Products))
                {
                    if (i == TabNumbers) pane.Add(Front(g, p));
                    else if (i == TabSales) pane.Add(p.LaunchWeek >= 0 ? History(g, p, true) : SellUi.Verdict("icons/wait", "Not on sale yet"));
                    else if (i == TabShop) pane.Add(Shelf(g, p));
                    else pane.Add(Inside(shell, g, p, SellUi.BodyWidth(shell, SellUi.CardW(960))));
                }
            }
            panes.Changed = i => { tabbed?.Invoke(i); Fill(i); };
            Fill(tab);
            return root;
        }

        /// <summary>Its nine lines and extras beside a rival's, and the people who signed it.</summary>
        public static VisualElement Inside(Shell shell, Game g, Product p, float width)
        {
            var c = new VisualElement();
            c.Add(new PhoneCompareView(shell, g, PhoneSide.Of(g, p), PhoneCompareView.OthersFor(g, p), width, "phone-spec"));
            var last = SellUi.Flex(true, Align.Center);
            last.style.flexWrap = Wrap.Wrap;
            last.style.marginTop = Theme.T.Gap;
            if (Game.UsedGen(p.Design, LineId.Camera) > 0 && SetPieces.TestPhoto.Has(p))
            {
                // what its camera sees: the makers, sharper with every generation
                var photo = SetPieces.TestPhoto.Of(g, p, Layout.Compact ? 150 : 220);
                photo.style.marginRight = Theme.T.Gap * 2;
                last.Add(photo);
            }
            var makers = Makers(shell, g, p);
            if (makers != null) last.Add(makers);
            if (last.childCount > 0) c.Add(last);
            return c;
        }

        /// <summary>The faces of the people who built it, as signed inside the shell; null for a phone nobody signed.</summary>
        private static VisualElement Makers(Shell shell, Game g, Product p)
        {
            if (p.Design.Signed == null) return null;
            var r = SellUi.Flex();
            r.name = "product-makers";
            r.style.flexWrap = Wrap.Wrap;
            r.Add(Kit.Pic("icons/sign", 32));
            foreach (int id in p.Design.Signed)
            {
                var who = g.PersonById(id);
                if (who == null) continue;
                var one = SellUi.Flex();
                one.name = "maker-" + id;
                one.style.marginLeft = Theme.T.Gap; one.style.minHeight = 44;
                one.Add(Kit.Portrait(who.Face, 44));
                var n = Kit.Display(Game.FirstName(who), Theme.FsSmall, Theme.Text, true);
                n.style.marginLeft = 6;
                one.Add(n);
                int person = id;
                if (Flows.OpenPerson != null) Kit.Click(one, () => Flows.OpenPerson(shell, person));
                r.Add(one);
            }
            return r.childCount > 1 ? r : null;
        }

        private static VisualElement Front(Game g, Product p)
        {
            var c = new VisualElement();
            c.Add(Numbers(g, p));
            var d = p.Design;
            var specs = Kit.Dim(d.Diagonal.ToString("0.0") + "\" " + (d.DisplayTier >= 3 ? "colour" : "mono") + " screen · " + Defs.InputNames[Mathf.Clamp(d.Input, 0, Defs.InputNames.Length - 1)] + " · " + d.W.ToString("0") + " × " + d.H.ToString("0") + " × " + d.T.ToString("0") + " mm · "
                + Theme.ShellNames[Mathf.Clamp(d.ShellColor, 0, Theme.ShellNames.Length - 1)] + " · " + ProductsMath.Pct(p.DefectRate, "0.0") + " come back broken", Theme.FsSmall);
            specs.style.marginTop = Theme.T.Gap;
            c.Add(specs);
            return c;
        }

        /// <summary>The sales line and where the sales went, side by side when there is room (tablet and desktop show it under the card).</summary>
        public static VisualElement History(Game g, Product p, bool animate)
        {
            var row = SellUi.Flex(true, Align.Stretch);
            bool narrow = Layout.Safe.width < 700;
            if (narrow) row.style.flexDirection = FlexDirection.Column;
            row.style.marginTop = Theme.T.Gap;
            var a = SalesChart(g, p, animate);
            var b = Breakdown(g, p);
            foreach (var x in new[] { a, b }) if (!narrow) { x.style.flexGrow = 1; x.style.flexShrink = 1; x.style.flexBasis = 0; x.style.minWidth = 0; }
            if (narrow) b.style.marginTop = Theme.T.Gap; else b.style.marginLeft = Theme.T.Gap;
            row.Add(a); row.Add(b);
            return row;
        }

        private static VisualElement Numbers(Game g, Product p)
        {
            var grid = SellUi.Flex(true, Align.Stretch);
            grid.style.flexWrap = Wrap.Wrap;
            float w = Layout.Safe.width < 700 ? 24f : 15.6f;
            void Cell(string key, string value, string label, Color col, Func<string> tip)
            {
                var c = Kit.Well(6);
                c.style.width = Length.Percent(w);
                c.style.marginRight = Length.Percent(1f); c.style.marginBottom = Theme.T.GapS + 2;
                c.style.alignItems = Align.Center;
                c.Add(Kit.Pic(key, Theme.T.StatPic + 4));
                var v = Kit.Display(value, Theme.FsBig, col, true);
                v.style.whiteSpace = WhiteSpace.NoWrap;
                c.Add(v);
                var l = Kit.Dim(label, Theme.FsTiny);
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(l);
                Kit.Tip(c, tip);
                grid.Add(c);
            }
            if (SellUi.Reviewed(p))
            {
                Cell("icons/star", p.Review.R.ToString("0.0"), "Review", Theme.RatingColor(p.Review.R), () => "Written in launch week; it never changes." + (p.Review.EstWidth > 0 ? " The test group had said " + SellUi.Range(p.Review.EstMid, p.Review.EstWidth) + "." : ""));
                double q, v, m;
                ProductsMath.ShelfTerms(g, p, out q, out v, out m);
                var rv = p.Review;
                Cell("icons/stat_appeal", p.Reff.ToString("0.0"), "Liked now", Theme.RatingColor(p.Reff), () => "The review, judged again against this week's phones. Quality " + ProductFmt.S2(q) + " (was " + ProductFmt.S2(rv.Q) + "), value " + ProductFmt.S2(v) + " (was " + ProductFmt.S2(rv.V) + "), must-haves " + ProductFmt.S2(m) + " (was " + ProductFmt.S2(rv.M) + ").");
            }
            else
            {
                var est = ProductsMath.Estimate(g, p, p.Price);
                Cell("icons/star", SellUi.Range(est.Key, est.Value), "Expected", Theme.RatingColor(est.Key), () => "What the test group expects at " + Game.Money(p.Price) + ".");
            }
            if (p.LaunchWeek >= 0)
            {
                Cell("icons/stat_reach", ProductsMath.Pct(p.A, "0"), "Know it", Theme.Company(g.S.CompanyColor), () => KnownWhy(g, p));
                Cell("icons/stat_sales", Game.Units(p.Units), "Sold", Theme.Text, () => "Since " + SellUi.When(p.LaunchWeek) + ". Best week: " + Game.Units(p.PeakUnits) + ".");
                Cell("icons/cash", Game.Money(p.Revenue), "Came in", Theme.Text, () => "Phones sold × price × 75%: the shop keeps a quarter.");
                double gross = p.Revenue - p.Units * p.UnitCost * (1 + p.DefectRate);
                Cell("icons/stat_profit", Game.Money(gross), "Earned", gross < 0 ? Theme.Red : Theme.Lime, () => "What came in, less the cost of the phones sold and of the ones that came back broken. Tools, ads and storage are not in it.");
            }
            else
            {
                double each = p.Price * (1 - Defs.ChannelCut) - p.UnitCost;
                Cell("icons/stat_price", Game.Money(p.Price), "Price", Theme.Text, () => "You get 75% of it.");
                Cell("icons/stat_cost", Game.Money(p.UnitCost), "Costs", Theme.Text, () => "What one phone costs to make.");
                Cell("icons/stat_profit", Game.Money(each), "Each", each < 0 ? Theme.Red : Theme.Lime, () => "What you keep of each phone sold.");
            }
            return grid;
        }

        private static string KnownWhy(Game g, Product p)
        {
            double pl = g.S.Week - p.LaunchWeek < 4 ? Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].P : 0;
            return "Of the " + Defs.BandNames[p.Band] + " buyers. New people each week: launch " + ProductsMath.Pct(pl, "0.0") + ", ads " + ProductsMath.Pct(ProductsMath.PMkt(p.Marketing, ProductsMath.Demand(p.Band, g.S.Week)), "0.0")
                + ", the shop 0.5%, and friends telling friends: more when it is liked" + (p.StockOutWeeks > 0 ? " (30% less, because it was sold out)" : "") + "." + (g.S.Week - p.LaunchWeek > 26 ? " After half a year people also start to forget it; ads halve that." : "");
        }

        private static VisualElement Head(string key, string words)
        {
            var h = SellUi.Flex();
            h.Add(Kit.Pic(key, Theme.T.StatPic));
            var l = Kit.Display(words, Theme.Fs, Theme.Text, true);
            l.style.marginLeft = 6; l.style.flexShrink = 1;
            h.Add(l);
            h.Add(Kit.Spacer());
            return h;
        }

        private static VisualElement SalesChart(Game g, Product p, bool animate)
        {
            var c = Kit.Well(Theme.T.Gap);
            var h = Head("icons/stat_sales", "Sold each week");
            h.Add(Kit.Dim("best " + Game.Units(p.PeakUnits), Theme.FsSmall));
            c.Add(h);
            var chart = new LineChart { Color = Theme.Company(g.S.CompanyColor), Min = 0, LineWidth = 2.5f };
            chart.style.minHeight = Layout.Compact ? 110 : 150;
            chart.style.flexGrow = 1;   // as tall as the reasons beside it
            chart.style.marginTop = Theme.T.GapS;
            var vals = new List<float>();
            foreach (var u in p.Weekly) vals.Add(u);
            if (vals.Count == 1) vals.Insert(0, 0);
            if (p.PeakUnits > 0 && p.Weekly.Count >= 8) { chart.RefLine = p.PeakUnits * 0.05f; chart.RefColor = Theme.TextDim; }
            if (vals.Count >= 2) { chart.Set(vals); if (animate) chart.Animate(); }
            Kit.Tip(chart, () => "Phones sold each week since launch. The dashed line is 5% of the best week: six weeks under it, and it is time to sell it off.");
            c.Add(chart);
            return c;
        }

        private static readonly KeyValuePair<string, string>[] TermPics =
        {
            new KeyValuePair<string, string>("Segment demand", "icons/stat_buyers|Fewer or more buyers"),
            new KeyValuePair<string, string>("Freshness", "icons/stat_time|Getting old"),
            new KeyValuePair<string, string>("Awareness", "icons/stat_reach|Known by"),
            new KeyValuePair<string, string>("Shelf appeal: quality", "icons/stat_score|Quality"),
            new KeyValuePair<string, string>("Shelf appeal: value", "icons/stat_price|Value"),
            new KeyValuePair<string, string>("Shelf appeal: must-haves", "icons/goal|Must-haves"),
            new KeyValuePair<string, string>("Price", "icons/stat_price|Price"),
            new KeyValuePair<string, string>("Brand loyalty", "icons/fx_loyalty|Fans"),
            new KeyValuePair<string, string>("Stock-outs", "icons/state_soldout|Empty shelf"),
            new KeyValuePair<string, string>("Rest of the shelf", "icons/nav_market|Other phones"),
            new KeyValuePair<string, string>("Rival shelf", "icons/nav_market|Other phones"),
        };

        private static VisualElement Breakdown(Game g, Product p)
        {
            var c = Kit.Well(Theme.T.Gap);
            var h = Head("icons/act_ask", "Where did sales go?");
            h.Add(Kit.Why("Last week against the best week. Each reason is put back to how it was then, one at a time; then each rival phone that came since is taken away. Small amounts are approximate."));
            c.Add(h);
            var bd = SalesBreakdown.Compute(g, p);
            if (bd == null) { c.Add(SellUi.Verdict("icons/wait", "No sales yet")); return c; }
            if (bd.AtPeak) { c.Add(SellUi.Verdict("icons/state_ok", "Last week was the best!")); return c; }
            var sum = SellUi.Verdict("icons/stat_sales", ProductsMath.SignedUnits(bd.LastUnits - bd.PeakUnits) + " a week since the best");
            Kit.Tip(sum, () => bd.Headline());
            c.Add(sum);
            var terms = new List<SalesTerm>(bd.Terms);
            terms.RemoveAll(t => Math.Abs(t.Units) < 0.5);
            terms.Sort((a, b) => Math.Abs(b.Units).CompareTo(Math.Abs(a.Units)));
            double max = 1;
            foreach (var t in terms) max = Math.Max(max, Math.Abs(t.Units));
            for (int i = 0; i < terms.Count && i < 7; i++) c.Add(TermRow(terms[i], max, i));
            if (bd.Partial) c.Add(Kit.Dim("The best week was before this session, so some reasons are missing.", Theme.FsTiny));
            return c;
        }

        private static VisualElement TermRow(SalesTerm t, double max, int index)
        {
            string key = t.Rival >= 0 ? SellUi.Boss(t.Rival) : "icons/act_ask", words = t.Rival >= 0 ? t.Name : t.Name;
            foreach (var kv in TermPics) if (t.Rival < 0 && t.Name.StartsWith(kv.Key, StringComparison.Ordinal)) { var x = kv.Value.Split('|'); key = x[0]; words = x[1]; break; }
            var row = SellUi.Flex();
            row.style.minHeight = Layout.Touch ? 44 : 34;
            row.Add(Kit.Pic(key, Theme.T.StatPic + 4));
            var name = Kit.Text(words, Theme.FsSmall);
            name.style.width = Layout.Compact ? 96 : 150; name.style.flexShrink = 0; name.style.marginLeft = 6;
            row.Add(name);
            var area = new VisualElement();
            area.style.flexGrow = 1; area.style.height = 14;
            var bar = new VisualElement();
            bar.style.position = Position.Absolute; bar.style.top = 1; bar.style.bottom = 1; bar.style.left = 0;
            Kit.Radius(bar, 5);
            bool neg = t.Units < 0;
            bar.style.backgroundColor = t.Estimated ? Theme.TextDim : neg ? Theme.Red : Theme.Lime;
            float frac = (float)(Math.Abs(t.Units) / max) * 100f;
            area.Add(bar);
            Tween.To(0.5f, k => bar.style.width = Length.Percent(frac * k), Tween.OutCubic, null, 0.05f * index, bar);
            row.Add(area);
            var v = Kit.Display(ProductsMath.SignedUnits(t.Units), Theme.FsSmall, neg ? Theme.Red : Theme.Lime, true);
            v.style.width = 58; v.style.flexShrink = 0; v.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(v);
            string why = t.Why ?? "";
            Kit.Tip(row, () => t.Name + ": " + ProductsMath.SignedUnits(t.Units) + " a week. " + why);
            return row;
        }

        /// <summary>The phones it shares a shelf with, by share.</summary>
        private static VisualElement Shelf(Game g, Product p)
        {
            var c = Kit.Well(Theme.T.Gap);
            c.style.marginTop = Theme.T.Gap;
            int band = p.LaunchWeek >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
            c.Add(Head(ArtKeys.Band(band), "Next to it in the shop"));
            var list = new List<Product>();
            foreach (var x in g.S.Products) if (g.OnSale(x) && x.Band == band && x.LaunchWeek <= g.S.Week) list.Add(x);
            list.Sort((a, b) => b.LastShare.CompareTo(a.LastShare));
            if (list.Count == 0) { c.Add(SellUi.Verdict("icons/state_ok", "Nobody else here")); return c; }
            for (int i = 0; i < list.Count && i < 8; i++)
            {
                var x = list[i];
                var r = SellUi.Flex();
                r.style.minHeight = Layout.Touch ? 44 : 36;
                r.Add(SellUi.PhoneOf(x, 34));
                r.Add(Kit.Pic(x.Owner < 0 ? "icons/star" : SellUi.Emblem(x.Owner), Theme.T.ChipPic));
                var n = Kit.Display(x.Name, Theme.Fs, x.Id == p.Id ? Theme.Amber : Theme.Text, x.Id == p.Id);
                n.style.marginLeft = 6; n.style.flexGrow = 1; n.style.flexBasis = 0; n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden;
                r.Add(n);
                void Fig(string key, string v, Color col, float w)
                {
                    var f = new Kit.StatPill(key, v, null, false, Theme.T.ChipPic, Theme.FsSmall);
                    f.SetColor(col);
                    f.style.width = w;
                    r.Add(f);
                }
                Fig("icons/stat_price", Game.Money(x.Price), Theme.Text, 78);
                Fig("icons/stat_appeal", x.Reff.ToString("0.0"), Theme.RatingColor(x.Reff), 62);
                if (Layout.Safe.width >= 700) Fig("icons/stat_reach", ProductsMath.Pct(x.A, "0"), Theme.Text, 70);
                Fig("icons/stat_share", ProductsMath.Pct(x.LastShare, "0"), Theme.Text, 70);
                Kit.Tip(r, () => g.OwnerName(x.Owner) + " " + x.Name + ": on sale since " + SellUi.When(x.LaunchWeek) + ", review " + (x.Review != null ? x.Review.R.ToString("0.0") : "none") + ", liked now " + x.Reff.ToString("0.0") + ", known by " + ProductsMath.Pct(x.A, "0")
                    + ", " + Game.Units(x.Weekly.Count > 0 ? x.Weekly[x.Weekly.Count - 1] : 0) + " sold last week, " + ProductsMath.Pct(x.LastShare, "0") + " of this shelf" + (x.Bundle > 0 ? ", special edition on" : "") + ".");
                c.Add(r);
            }
            return c;
        }
    }
}
