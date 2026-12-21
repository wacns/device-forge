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
    /// The detail panel beside the product cards: the selected product's full sales history,
    /// key numbers, "Where did my sales go?" (§7.6) and the shelf it competes on.
    /// </summary>
    public sealed class ProductDetail
    {
        private readonly VisualElement _host;
        private readonly Shell _shell;
        private string _key = "";

        private static Game G { get { return Session.G; } }

        /// <summary>Set at the floor size (list only): the detail was pushed over the list and shows a ‹ Products button.</summary>
        public Action OnBackToList;

        private static bool Cf { get { return ProductsScreen.CompactFrame; } }

        public ProductDetail(VisualElement host, Shell shell) { _host = host; _shell = shell; }

        public void Invalidate() { _key = ""; }

        public void Show(Product p, bool animate = false)
        {
            var g = G;
            string key = p == null ? "none" : p.Id + "|" + g.S.Week + "|" + p.Stage + "|" + p.Price + "|" + p.Marketing + "|" + p.Batches.Count + "|" + p.LaunchCommitted + "|" + p.Stock;
            if (key == _key) return;
            bool changedProduct = _key.Split('|')[0] != key.Split('|')[0];
            _key = key;
            _host.Clear();
            if (p == null)
            {
                var e = Kit.Col(8);
                e.Add(Kit.Caps("Product detail"));
                e.Add(Kit.Dim("Select a product to see its sales and where they went."));
                _host.Add(e);
                return;
            }
            var scroll = Kit.Scroll();
            var c = scroll.contentContainer;
            _host.Add(scroll);
            if (OnBackToList != null)
            {
                var back = Kit.LinkButton("‹ Products", () => OnBackToList?.Invoke(), Theme.Amber);
                back.style.alignSelf = Align.FlexStart;
                back.name = "detail-back";
                c.Add(back);
            }
            c.Add(Header(g, p));
            if (p.LaunchWeek >= 0)
            {
                c.Add(Numbers(g, p));
                c.Add(SalesChart(g, p, animate || changedProduct));
                c.Add(Breakdown(g, p));
            }
            else c.Add(PreLaunch(g, p));
            c.Add(Shelf(g, p));
            if (animate || changedProduct) Tween.SlideIn(scroll, 24, 0.26f);
        }

        // ---------------------------------------------------------------- sections

        private VisualElement Header(Game g, Product p)
        {
            var row = Kit.Row(18, Align.FlexStart);
            row.Add(Cf ? ProductThumb.Make(p.Design, 56, 78) : ProductThumb.Make(p.Design, 112, 156));
            var c = Kit.Col(6);
            c.style.flexGrow = 1; c.style.flexShrink = 1;
            var price = ProductsUi.Num(Game.Money(p.Price), Theme.FsTitle, Theme.Amber);
            Kit.Tip(price, () => "Shelf price. You keep 75% (" + Game.Money(p.Price * 0.75) + "); unit cost " + Game.Money(p.UnitCost) + ".");
            var name = Kit.Title(p.Name);
            name.style.flexShrink = 1;
            var tr = Kit.Row(10);
            tr.Add(name);
            tr.Add(Kit.Spacer());
            if (!Layout.Wide) tr.Add(price);
            c.Add(tr);
            var chips = ProductsUi.Flow(8);
            chips.Add(Kit.Chip(ProductsUi.StageName(p.Stage), ProductsUi.StageColor(p.Stage)));
            int band = p.LaunchWeek >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
            chips.Add(Kit.Chip(Defs.BandNames[band], Theme.TextDim));
            chips.Add(Kit.Chip(Theme.ShellNames[Mathf.Clamp(p.Design.ShellColor, 0, Theme.ShellNames.Length - 1)], Theme.TextDim));
            c.Add(chips);
            string when;
            if (p.LaunchWeek >= 0) when = "On sale since " + Game.DateString(p.LaunchWeek) + " · " + (g.S.Week - p.LaunchWeek) + " weeks · " + Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].Name;
            else if (p.Stage == (int)ProductStage.Prototyping) when = "Prototype since " + Game.DateString(p.CreatedWeek) + ", ready " + Game.DateString(p.ReadyWeek);
            else when = "Prototype ready since " + Game.DateString(p.ReadyWeek);
            c.Add(Kit.Dim(when));
            var specs = Kit.Dim(p.Design.Diagonal.ToString("0.0") + "\" " + (p.Design.DisplayTier >= 3 ? "colour" : "mono") + " display · " + Defs.InputNames[Mathf.Clamp(p.Design.Input, 0, 2)] + " · " + p.Design.W.ToString("0") + " × " + p.Design.H.ToString("0") + " × " + p.Design.T.ToString("0") + " mm · defects " + ProductsMath.Pct(p.DefectRate, "0.0"), Theme.FsTiny);
            Kit.Tip(specs, () => "Defect rate: returned units cost unit cost + $5 each. Above 6% the press notices.");
            c.Add(specs);
            if (Layout.Wide) c.Add(price);
            row.Add(c);
            return row;
        }

        private VisualElement Numbers(Game g, Product p)
        {
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.marginTop = Cf ? 10 : 18;
            void Cell(string label, string value, Color col, Func<string> tip)
            {
                var cell = Kit.Col(2);
                cell.style.width = Length.Percent(33.3f);
                cell.style.marginBottom = 12;
                cell.Add(Kit.Caps(label));
                cell.Add(ProductsUi.Num(value, Theme.FsBig, col));
                Kit.Tip(cell, tip);
                grid.Add(cell);
            }
            if (p.Review != null)
            {
                Cell("Review (frozen)", p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R), () => "Written the week it went on sale and never changes. The focus group had said " + (p.Review.EstMid - p.Review.EstWidth).ToString("0.0") + "–" + (p.Review.EstMid + p.Review.EstWidth).ToString("0.0") + ".");
                Cell("Shelf appeal (live)", p.Reff.ToString("0.0"), Theme.RatingColor(p.Reff), () => "The review with quality, value and must-haves re-judged against this week's shelf, without brand loyalty (counted separately). Buyers choose on this.");
            }
            Cell("Awareness", ProductsMath.Pct(p.A, "0"), Theme.Company(g.S.CompanyColor), () => "The share of " + Defs.BandNames[p.Band] + " buyers who know it. It enters the share model as a consideration weight only.");
            double wos = g.WeeksOfStock(p);
            Cell("Weeks of stock", p.Stock <= 0 ? "0" : wos >= 99 ? "—" : wos.ToString("0.0"), p.Stock <= 0 || wos < 2 ? Theme.Red : wos < 4 ? Theme.Warn : Theme.Text, () => Game.Units(p.Stock) + " units ÷ " + Game.Units(g.AvgUnits(p, 4)) + " a week (last 4 weeks).");
            Cell("Revenue to date", Game.Money(p.Revenue), Theme.Text, () => "Units × price × 0.75, since launch.");
            double gross = p.Revenue - p.Units * p.UnitCost * (1 + p.DefectRate);
            Cell("Gross profit", Game.Money(gross), gross < 0 ? Theme.Red : Theme.Lime, () => "Revenue minus the cost of the units sold (at today's unit cost) and returns at the defect rate. Tooling, marketing and warehousing are not included.");
            return grid;
        }

        private VisualElement SalesChart(Game g, Product p, bool animate)
        {
            var c = Kit.Col(6);
            c.style.marginTop = 8;
            var h = Kit.Row(8);
            h.Add(Kit.Caps("Units a week since launch"));
            h.Add(Kit.Spacer());
            h.Add(Kit.Dim("peak " + Game.Units(p.PeakUnits) + (p.PeakWeek >= 0 ? " · " + Game.DateString(p.PeakWeek) : ""), Theme.FsTiny));
            c.Add(h);
            var chart = new LineChart { Color = Theme.Company(g.S.CompanyColor), Min = 0, LineWidth = 2.5f };
            chart.style.height = Cf ? 120 : 130;
            var vals = new List<float>();
            foreach (var u in p.Weekly) vals.Add(u);
            if (vals.Count == 1) vals.Insert(0, 0);
            if (p.PeakUnits > 0 && p.Weekly.Count >= 8) { chart.RefLine = p.PeakUnits * 0.05f; chart.RefColor = Theme.TextFaint; }
            if (vals.Count >= 2) { chart.Set(vals); if (animate) chart.Animate(); }
            Kit.Tip(chart, () => "Weekly units. The dashed line is 5% of the peak: six weeks under it and it is time to clear the product out.");
            c.Add(chart);
            return c;
        }

        private VisualElement Breakdown(Game g, Product p)
        {
            var c = Kit.Col(8);
            c.style.marginTop = 18;
            var h = Kit.Row(8);
            h.Add(Kit.Caps("Where did my sales go?", Theme.Amber));
            h.Add(Kit.Spacer());
            Func<string> whyText = () => "Last week against the peak week. Each term is swapped back to its peak value one at a time (demand, awareness, shelf appeal, price, freshness, loyalty), then each rival product launched since the peak is taken off the shelf. Computed on the client from the same share formula, in its own band only, so small amounts are approximate.";
            if (Layout.Wide && !Layout.Touch)
            {
                var info = new Icon(IconKind.Warn, 16, Theme.TextFaint);
                h.Add(info);
                Kit.Tip(h, whyText);
            }
            else
            {
                // touch: one explicit [Why?] at the section head (the rows below are read-only)
                VisualElement why = null;
                why = Kit.LinkButton("Why?", () => Kit.OpenTip(why), Theme.TextDim);
                Kit.Tip(why, whyText);
                h.Add(why);
            }
            c.Add(h);
            var bd = SalesBreakdown.Compute(g, p);
            if (bd == null) { c.Add(Kit.Dim("No sales yet.")); return c; }
            var head = Kit.Strong(bd.Headline(), Theme.Fs, bd.AtPeak ? Theme.Lime : Theme.Text);
            c.Add(head);
            if (bd.AtPeak)
            {
                c.Add(Kit.Dim("Nothing to explain yet: the breakdown appears once a week falls below the best one.", Theme.FsSmall));
                return c;
            }
            double max = 1;
            foreach (var t in bd.Terms) max = Math.Max(max, Math.Abs(t.Units));
            int i = 0;
            foreach (var t in bd.Terms)
            {
                if (Math.Abs(t.Units) < 0.5) continue;
                c.Add(TermRow(t, max, i++));
            }
            if (bd.Partial) c.Add(Kit.Dim("The peak came before this session started, so only demand, freshness and rivals can be named.", Theme.FsTiny));
            return c;
        }

        private static VisualElement TermRow(SalesTerm t, double max, int index)
        {
            var row = Kit.Row(10);
            if (!Layout.Touch) row.AddToClassList("df-row");   // read-only: on touch a tap opens the tip
            row.style.paddingTop = row.style.paddingBottom = 5;
            var name = Kit.Row(6);
            name.style.width = Cf ? 140 : 230; name.style.flexShrink = 0;
            if (t.Rival >= 0) name.Add(Kit.Dot(Theme.OwnerColor(t.Rival, 0), 8));
            name.Add(Kit.Text(t.Name, Theme.FsSmall, t.Estimated ? Theme.TextDim : Theme.Text));
            row.Add(name);
            var area = new VisualElement();
            area.style.flexGrow = 1; area.style.height = 14;
            var mid = new VisualElement();
            mid.style.position = Position.Absolute; mid.style.left = Length.Percent(50); mid.style.top = -3; mid.style.bottom = -3; mid.style.width = 1;
            mid.style.backgroundColor = Theme.Hairline;
            area.Add(mid);
            var bar = new VisualElement();
            bar.style.position = Position.Absolute; bar.style.top = 2; bar.style.bottom = 2;
            Kit.Radius(bar, 3);
            bool neg = t.Units < 0;
            var col = t.Rival >= 0 ? Theme.OwnerColor(t.Rival, 0) : neg ? Theme.Red : Theme.Lime;
            if (t.Estimated) col = Theme.TextFaint;
            bar.style.backgroundColor = col;
            float frac = (float)(Math.Abs(t.Units) / max) * 50f;
            if (neg) bar.style.right = Length.Percent(50); else bar.style.left = Length.Percent(50);
            area.Add(bar);
            Tween.To(0.5f, k => bar.style.width = Length.Percent(frac * k), Tween.OutCubic, null, 0.05f * index, bar);
            row.Add(area);
            var v = Kit.Display(ProductsMath.SignedUnits(t.Units), Theme.FsSmall, neg ? Theme.Red : Theme.Lime, true);
            v.style.width = 64; v.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(v);
            string why = t.Why ?? "";
            Kit.Tip(row, () => t.Name + ": " + ProductsMath.SignedUnits(t.Units) + " units a week. " + why);
            return row;
        }

        private VisualElement PreLaunch(Game g, Product p)
        {
            var c = Kit.Col(10);
            c.style.marginTop = 18;
            c.Add(Kit.Caps("Launch plan", Theme.Amber));
            var est = ProductsMath.Estimate(g, p, p.Price);
            double mid = p.LaunchCommitted ? p.EstMid : est.Key, w = p.LaunchCommitted ? p.EstWidth : est.Value;
            var glow = new ProductFocusGlow();
            glow.Set(mid, w, false);
            Kit.Tip(glow, () => "The focus group expects " + (mid - w).ToString("0.0") + "–" + (mid + w).ToString("0.0") + " at " + Game.Money(p.Price) + ". The dashed gold line is the Expo hit line (8.0).");
            c.Add(glow);
            string status;
            if (p.LaunchCommitted)
            {
                status = "Committed at " + Game.Money(p.Price) + " with the " + Defs.Venues[Mathf.Clamp(p.Venue, 0, Defs.Venues.Length - 1)].Name + " and " + Game.Money(p.Marketing) + " a week of marketing.";
                int arrive = int.MaxValue;
                foreach (var b in p.Batches) arrive = Math.Min(arrive, b.ArrivalWeek);
                status += arrive < int.MaxValue ? " On sale " + Game.DateString(Math.Max(arrive, p.ReadyWeek)) + ", when the first batch lands." : " No batch is ordered, so it cannot go on sale yet.";
            }
            else status = "Not committed. Planned price " + Game.Money(p.Price) + ". Set the price, venue and marketing in the launch plan.";
            c.Add(Kit.Text(status, Theme.FsSmall, Theme.TextDim));
            var row = Kit.Row(10);
            if (!p.LaunchCommitted) row.Add(Kit.Button("Plan the launch", () => Flows.OpenLaunch?.Invoke(_shell, p.Id), Kit.BtnKind.Primary));
            row.Add(Kit.Button(p.Batches.Count == 0 ? "Order first batch" : "Order more", () => Flows.OpenOrder?.Invoke(_shell, p.Id)));
            c.Add(row);
            return c;
        }

        /// <summary>The products it shares a shelf with: its band, with shelf appeal, price, awareness and last week's share.</summary>
        private VisualElement Shelf(Game g, Product p)
        {
            var c = Kit.Col(4);
            c.style.marginTop = 18;
            int band = p.LaunchWeek >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
            c.Add(Kit.Caps("The " + Defs.BandNames[band] + " shelf"));
            var list = new List<Product>();
            foreach (var x in g.S.Products) if (g.OnSale(x) && x.Band == band && x.LaunchWeek <= g.S.Week) list.Add(x);
            list.Sort((a, b) => b.LastShare.CompareTo(a.LastShare));
            if (list.Count == 0) { c.Add(Kit.Dim("Nothing on sale in this band.")); return c; }
            var hdr = Kit.Row();   // no gap and the rows' own padding, so each title stands over its column
            hdr.style.marginTop = 4;
            hdr.style.paddingLeft = hdr.style.paddingRight = Layout.Touch ? 8 : 12;
            float pw = Cf ? 140 : 190;
            Col(hdr, "", 18); Col(hdr, "Product", pw); Col(hdr, "Price", 70); Col(hdr, "Appeal", 64); if (!Cf) Col(hdr, "Aware", 60); Col(hdr, "Share", 60);
            c.Add(hdr);
            int n = 0;
            foreach (var x in list)
            {
                if (n++ >= 8) break;
                var r = new VisualElement();
                ReviewKit.ReadOnlyRow(r);
                r.style.paddingTop = r.style.paddingBottom = 4;
                var col = Theme.OwnerColor(x.Owner, g.S.CompanyColor);
                var dot = Kit.Dot(col, 9); dot.style.width = 9; dot.style.marginRight = 9;
                r.Add(dot);
                Cell(r, (x.Owner < 0 ? "" : Defs.Rivals[x.Owner].Name + " ") + x.Name, pw, x.Id == p.Id ? Theme.Amber : Theme.Text, false);
                Cell(r, Game.Money(x.Price), 70, Theme.Text, true);
                Cell(r, x.Reff.ToString("0.0"), 64, Theme.RatingColor(x.Reff), true);
                if (!Cf) Cell(r, ProductsMath.Pct(x.A, "0"), 60, Theme.TextDim, true);
                Cell(r, ProductsMath.Pct(x.LastShare, "0"), 60, Theme.Text, true);
                var px = x;
                Kit.Tip(r, () => (px.Owner < 0 ? g.S.CompanyName : Defs.Rivals[px.Owner].Name) + " " + px.Name + ": launched " + Game.DateString(px.LaunchWeek) + ", review " + (px.Review != null ? px.Review.R.ToString("0.0") : "—") + ", " + Game.Units(px.Weekly.Count > 0 ? px.Weekly[px.Weekly.Count - 1] : 0) + " units last week" + (px.Bundle > 0 ? ", special edition on" : "") + ".");
                c.Add(r);
            }
            return c;
        }

        private static void Col(VisualElement row, string t, float w)
        {
            var l = Kit.Caps(t);
            l.style.width = w; l.style.flexShrink = 0;
            row.Add(l);
        }

        private static void Cell(VisualElement row, string t, float w, Color c, bool num)
        {
            var l = num ? Kit.Display(t, Theme.FsSmall, c) : Kit.Text(t, Theme.FsSmall, c);
            l.style.width = w;
            l.style.overflow = Overflow.Hidden;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.flexShrink = 0;
            row.Add(l);
        }
    }
}
