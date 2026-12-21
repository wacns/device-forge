using System;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The Reviews view (GAME_DESIGN §8.3, §8.4): a large modal over any screen with the headline ring,
    /// the three outlets' cards, the waterfall from 5.5 with a hover tip per term, the top counterfactuals,
    /// the axis breakdown and the shelf view. Opened with Flows.OpenReview(shell, productId).
    /// </summary>
    public static class ReviewView
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.OpenReview = Open;
        }

        public static void Open(Shell shell, int productId)
        {
            var g = Session.G;
            if (shell == null || g == null) return;
            var p = g.ProductById(productId);
            if (p == null) return;
            Session.SelectedProductId = p.Id;
            VisualElement card = null;
            var root = Kit.Col();
            Action close = () => shell.CloseModal(card);
            var f = ReviewFacts.For(g, p);
            bool sheet = shell.IsSheet(1760);
            bool tabs = ProductsUi.TabbedSheet(shell, 1760);
            if (f == null) root.Add(NotYet(g, p, close, sheet));
            else if (sheet) root.Add(BuildSheet(g, f, tabs));
            else root.Add(Build(g, f, close));
            if (sheet)
            {
                // Compact and Regular: a full-screen sheet; ✕ / Back close it (LAYOUT §4.5)
                card = shell.OpenSheet(p.Name + " · Reviews", root, 1760, true);
                return;
            }
            card = shell.OpenModal(root, 1760);
            card.style.backgroundColor = Theme.Hex(0x13161B);
            card.style.paddingLeft = card.style.paddingRight = 28;
            card.style.paddingTop = 22; card.style.paddingBottom = 22;
        }

        /// <summary>The chips line under a sheet's title: maker, band, price, launch date.</summary>
        private static VisualElement Chips(Game g, Product p, string kicker)
        {
            var head = Kit.Row(8);
            head.style.flexWrap = Wrap.Wrap;
            head.style.marginBottom = Theme.T.Gap;
            head.Add(Kit.Chip(g.OwnerName(p.Owner), Theme.OwnerColor(p.Owner, g.S.CompanyColor)));
            head.Add(Kit.Chip(Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)], Theme.TextDim));
            var price = Kit.Chip(Game.Money(p.Price), Theme.TextDim);
            Kit.Tip(price, () => "Price today " + Game.Money(p.Price) + ". Reviews judged the launch price; shelf appeal uses today's.");
            head.Add(price);
            if (!string.IsNullOrEmpty(kicker)) head.Add(Kit.Caps(kicker, Theme.Amber));
            return head;
        }

        // ---------------------------------------------------------------- header

        private static VisualElement Header(Game g, Product p, Action close, string kicker)
        {
            var head = Kit.Row(14);
            head.style.marginBottom = 16;
            var dot = Kit.Dot(Theme.OwnerColor(p.Owner, g.S.CompanyColor), 14);
            head.Add(dot);
            var names = Kit.Col(2);
            names.Add(Kit.Caps(kicker, Theme.Amber));
            names.Add(Kit.Display(p.Name, Theme.FsTitle, Theme.Text, true));
            head.Add(names);
            head.Add(Kit.Fixed(8));
            head.Add(Kit.Chip(g.OwnerName(p.Owner), Theme.OwnerColor(p.Owner, g.S.CompanyColor)));
            head.Add(Kit.Chip(Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)], Theme.TextDim));
            var price = Kit.Chip(Game.Money(p.Price), Theme.TextDim);
            Kit.Tip(price, () => "Price today " + Game.Money(p.Price) + ". Reviews judged the launch price; shelf appeal uses today's.");
            head.Add(price);
            head.Add(Kit.Spacer());
            var x = new VisualElement();
            x.AddToClassList("df-rail-btn");
            x.style.width = 44; x.style.height = 44; x.style.marginBottom = 0;
            x.Add(new Icon(IconKind.Close, 22));
            Kit.Click(x, close);
            Kit.Tip(x, () => "Close (Esc)");
            head.Add(x);
            return head;
        }

        private static VisualElement NotYet(Game g, Product p, Action close, bool sheet)
        {
            var col = Kit.Col(14);
            col.Add(sheet ? Chips(g, p, "") : Header(g, p, close, "Reviews"));
            col.Add(Kit.Text("No reviews yet: the " + p.Name + " is reviewed the week it goes on sale."));
            if (p.Owner < 0 && p.Design != null)
            {
                double mid = p.LaunchCommitted ? p.EstMid : g.FocusGroup(p.Design, p.Price > 0 ? p.Price : p.Design.PlannedPrice, 0).Key;
                double w = p.LaunchCommitted ? p.EstWidth : 1.5;
                var est = Kit.Row(10);
                est.Add(Kit.Caps("Focus group"));
                var v = Kit.Display((mid - w).ToString("0.0") + " – " + (mid + w).ToString("0.0"), Theme.FsBig, Theme.RatingColor(mid), true);
                est.Add(v);
                Kit.Tip(est, () => "The focus group's range (§8.5): centred near the true rating against today's market, ±" + w.ToString("0.0") + ". It narrows with paid panels on the Launch screen. Rival launches before yours can move the bar.");
                col.Add(est);
            }
            if (!sheet) col.Add(Kit.Button("Close", close, Kit.BtnKind.Ghost));
            return col;
        }

        // ---------------------------------------------------------------- the view

        private static VisualElement Build(Game g, ReviewFacts f, Action close)
        {
            var p = f.P;
            var rv = f.Rv;
            var outer = Kit.Col();
            outer.Add(Header(g, p, close, "Reviews · launched " + Game.DateString(rv.Week)));

            var scroll = Kit.Scroll();
            scroll.style.maxHeight = 860;
            var body = scroll.contentContainer;
            outer.Add(scroll);

            // ---- row 1: the ring and the three cards
            var top = Kit.Row(Theme.Gap, Align.Stretch);
            var ringPanel = ReviewKit.Panel("Review");
            ringPanel.style.width = 330;
            ringPanel.style.alignItems = Align.Center;
            var ring = new ReviewRing(200);
            ring.Set(rv.R);
            Kit.Tip(ring, () => "The launch review: 5.5 plus the seven terms, held between 1 and 10. It is the mean of the three outlets' scores. Frozen at launch.");
            ringPanel.Add(ring);
            ringPanel.Add(Kit.Fixed(-1, 14));
            var stats = Kit.Row(22);
            var shelf = Kit.Stat("Shelf appeal", p.Reff > 0 ? p.Reff.ToString("0.0") : rv.R.ToString("0.0"), Theme.RatingColor(p.Reff > 0 ? p.Reff : rv.R), Theme.FsBig);
            Kit.Tip(shelf, () => "Shelf appeal (live): the launch rating with Quality, Value and Must-haves re-scored each week against today's market and price. Loyalty is left out (it counts directly in sales). This is what buyers weigh now.");
            stats.Add(shelf);
            var idx = Kit.Stat("Score index", (rv.Qx * 100).ToString("0"), Theme.Text, Theme.FsBig);
            Kit.Tip(idx, () => "Score index at launch: 100 × \u03a3 weight × (axis / " + f.BandName + " median), each axis capped at 2×. 100 is the median device.");
            stats.Add(idx);
            ringPanel.Add(stats);
            if (rv.EstWidth > 0)
            {
                bool inside = Math.Abs(rv.R - rv.EstMid) <= rv.EstWidth + 1e-6;
                var est = Kit.Dim("Focus group said " + (rv.EstMid - rv.EstWidth).ToString("0.0") + "–" + (rv.EstMid + rv.EstWidth).ToString("0.0") + (inside ? ": inside the range" : ": outside the range"), Theme.FsTiny);
                est.style.marginTop = 12;
                est.style.unityTextAlign = TextAnchor.MiddleCenter;
                Kit.Tip(est, () => "The estimate shown when the launch was committed (§8.5). Rival launches in between move the medians, so the true review can land outside it.");
                ringPanel.Add(est);
            }
            top.Add(ringPanel);
            var cards = Kit.Row(Theme.Gap, Align.Stretch);
            cards.style.flexGrow = 1;
            for (int i = 0; i < Defs.Personas.Length; i++)
            {
                var pc = new ReviewPersonaCard(f, i, 100);
                pc.style.width = StyleKeyword.Auto;
                pc.style.flexGrow = 1; pc.style.flexBasis = 0;
                cards.Add(pc);
                Tween.SlideIn(pc, 30, 0.32f, 0.05f * i);
            }
            top.Add(cards);
            body.Add(top);
            body.Add(Kit.Fixed(-1, Theme.Gap));

            // ---- row 2: waterfall, counterfactuals and axes
            var mid = Kit.Row(Theme.Gap, Align.Stretch);
            var wfPanel = ReviewKit.Panel("Why " + rv.R.ToString("0.0") + ": the rating from 5.5, term by term");
            wfPanel.style.flexGrow = 1;
            var wf = new ReviewWaterfall(f, 330);
            wfPanel.Add(wf);
            wfPanel.Add(Kit.Dim("Hover a bar for its cause lines. Teal raises the rating, red lowers it.", Theme.FsTiny));
            mid.Add(wfPanel);

            var side = Kit.Col(Theme.Gap);
            side.style.width = 520;
            var cfPanel = ReviewKit.Panel("What would have moved it");
            var cfs = p.Owner < 0 ? f.Counterfactuals(3) : new System.Collections.Generic.List<ReviewFacts.Counterfactual>();
            if (cfs.Count == 0)
                cfPanel.Add(Kit.Dim(p.Owner < 0 ? "No single change found that lifts it by 0.05 or more. The design is near its best for this price." : "Counterfactuals are worked out for your own devices.", Theme.FsSmall));
            foreach (var c in cfs) cfPanel.Add(ReviewKit.CounterfactualRow(c));
            if (cfs.Count > 0) cfPanel.Add(Kit.Dim("Ranked by rating gained per dollar of unit cost (or revenue per unit for price cuts).", Theme.FsTiny));
            side.Add(cfPanel);
            var axPanel = ReviewKit.Panel("Against the " + f.BandName + " median at launch");
            for (int k = 0; k < 5; k++) axPanel.Add(ReviewKit.AxisRow(f, k));
            side.Add(axPanel);
            mid.Add(side);
            body.Add(mid);
            body.Add(Kit.Fixed(-1, Theme.Gap));

            // ---- row 3: the shelf
            var shelfPanel = ReviewKit.Panel("The shelf today: " + f.BandName + ", Score index against price");
            var sv = new ReviewShelf(f, g.S.CompanyColor, 330);
            shelfPanel.Add(sv);
            var legend = Kit.Row(18);
            legend.style.marginTop = 30;
            legend.Add(LegendDot(Theme.Company(g.S.CompanyColor), g.S.CompanyName));
            for (int i = 0; i < Defs.Rivals.Length; i++) legend.Add(LegendDot(Theme.Rival[i], Defs.Rivals[i].Name));
            legend.Add(Kit.Dim("Dashed: the band's median score per dollar. Above it is better value.", Theme.FsTiny));
            shelfPanel.Add(legend);
            body.Add(shelfPanel);

            wf.Reveal(0, false);
            int n = wf.Count;
            for (int i = 1; i <= n; i++)
            {
                int k = i;
                wf.schedule.Execute(() => wf.Reveal(k)).StartingIn(250 + 70 * i);
            }
            return outer;
        }

        // ---------------------------------------------------------------- sheet (Compact and Regular)

        /// <summary>
        /// The Reviews sheet. Tabs (Compact, or a sheet under 600 tall): Reviews | Why x.x | What would move it | vs median |
        /// Shelf. Otherwise today's layout without the inner scroll (the sheet scrolls): ring 260 + 3 paper cards, then the
        /// waterfall beside the side lists, then the shelf.
        /// </summary>
        private static VisualElement BuildSheet(Game g, ReviewFacts f, bool tabs)
        {
            var p = f.P;
            var rv = f.Rv;
            var outer = Kit.Col();
            if (!tabs) outer.Add(Chips(g, p, "Launched " + Game.DateString(rv.Week)));
            const float gap = 16;   // a Wide value: Kit.Row / Col map it to the class
            ReviewWaterfall wf;
            if (tabs)
            {
                var panes = new ProductsUi.Panes(new[] { "Reviews", "Why " + rv.R.ToString("0.0"), "What would move it", "vs median", "Shelf" });
                // phone: price, band and launch week share the tab row, so the cards start a line higher
                var bar = Kit.Row(12, Align.FlexStart);
                panes.Bar.style.flexShrink = 1; panes.Bar.style.minWidth = 0;
                bar.Add(panes.Bar);
                bar.Add(Kit.Spacer());
                if (Layout.Safe.width >= 780)
                {
                    var facts = Kit.Dim(Defs.BandNames[Mathf.Clamp(p.Band, 0, 2)] + " · " + Game.Money(p.Price) + " · " + Game.DateString(rv.Week), Theme.FsSmall);
                    facts.style.flexShrink = 0; facts.style.whiteSpace = WhiteSpace.NoWrap;
                    facts.style.height = Theme.T.MinTarget; facts.style.unityTextAlign = TextAnchor.MiddleRight;
                    Kit.Tip(facts, () => "Band, today's price and launch week. Reviews judged the launch price; shelf appeal uses today's.");
                    bar.Add(facts);
                }
                outer.Add(bar);
                if (Layout.Safe.width >= 700)
                {
                    var top = Kit.Row(gap, Align.Stretch);
                    top.Add(RingPanel(g, f, 170, 100));
                    top.Add(Cards(f, gap));
                    panes.Add(top);
                }
                else
                {
                    // smallest phones: beside the ring the cards were so narrow that words broke in half
                    var top = Kit.Col(gap);
                    top.Add(Cards(f, gap));
                    var ring = RingPanel(g, f, 170, 100);
                    ring.style.width = StyleKeyword.Auto;
                    top.Add(ring);
                    panes.Add(top);
                }
                float h = Mathf.Clamp(Layout.Safe.height - 225, 130, 300);
                var wfp = WaterfallPanel(f, h, out wf);
                panes.Add(wfp);
                panes.Add(CounterfactualPanel(f));
                panes.Add(AxisPanel(f));
                panes.Add(ShelfPanel(g, f, Mathf.Clamp(Layout.Safe.height - 230, 160, 330)));
                outer.Add(panes.Host);
            }
            else
            {
                var top = Kit.Row(gap, Align.Stretch);
                top.Add(RingPanel(g, f, 260, 180));
                top.Add(Cards(f, gap));
                outer.Add(top);
                outer.Add(Kit.Fixed(-1, Theme.T.Gap));
                var mid = Kit.Row(gap, Align.Stretch);
                var wfp = WaterfallPanel(f, 300, out wf);
                wfp.style.flexGrow = 1; wfp.style.flexShrink = 1; wfp.style.minWidth = 0;
                mid.Add(wfp);
                var side = Kit.Col(gap);
                side.style.width = 420; side.style.flexShrink = 0;
                side.Add(CounterfactualPanel(f));
                side.Add(AxisPanel(f));
                mid.Add(side);
                outer.Add(mid);
                outer.Add(Kit.Fixed(-1, Theme.T.Gap));
                outer.Add(ShelfPanel(g, f, 300));
            }
            wf.Reveal(0, false);
            int n = wf.Count;
            for (int i = 1; i <= n; i++)
            {
                int k = i;
                wf.schedule.Execute(() => wf.Reveal(k)).StartingIn(250 + 70 * i);
            }
            return outer;
        }

        private static VisualElement RingPanel(Game g, ReviewFacts f, float width, float ringSize)
        {
            var p = f.P;
            var rv = f.Rv;
            var ringPanel = ReviewKit.Panel("Review", 16);
            ringPanel.style.width = width; ringPanel.style.flexShrink = 0;
            ringPanel.style.alignItems = Align.Center;
            var ring = new ReviewRing(ringSize);
            ring.Set(rv.R);
            Kit.Tip(ring, () => "The launch review: 5.5 plus the seven terms, held between 1 and 10. It is the mean of the three outlets' scores. Frozen at launch.");
            ringPanel.Add(ring);
            ringPanel.Add(Kit.Fixed(-1, 10));
            var stats = Kit.Row(14);
            stats.style.flexWrap = Wrap.Wrap; stats.style.justifyContent = Justify.Center;
            var shelf = Kit.Stat(width < 200 ? "Appeal" : "Shelf appeal", p.Reff > 0 ? p.Reff.ToString("0.0") : rv.R.ToString("0.0"), Theme.RatingColor(p.Reff > 0 ? p.Reff : rv.R), Theme.FsBig);
            Kit.Tip(shelf, () => "Shelf appeal (live): the launch rating with Quality, Value and Must-haves re-scored each week against today's market and price. Loyalty is left out (it counts directly in sales). This is what buyers weigh now.");
            stats.Add(shelf);
            var idx = Kit.Stat(width < 200 ? "Index" : "Score index", (rv.Qx * 100).ToString("0"), Theme.Text, Theme.FsBig);
            Kit.Tip(idx, () => "Score index at launch: 100 × \u03a3 weight × (axis / " + f.BandName + " median), each axis capped at 2×. 100 is the median device.");
            stats.Add(idx);
            ringPanel.Add(stats);
            if (rv.EstWidth > 0)
            {
                bool inside = Math.Abs(rv.R - rv.EstMid) <= rv.EstWidth + 1e-6;
                var est = Kit.Dim("Focus group said " + (rv.EstMid - rv.EstWidth).ToString("0.0") + "–" + (rv.EstMid + rv.EstWidth).ToString("0.0") + (inside ? ": inside the range" : ": outside the range"), Theme.FsTiny);
                est.style.marginTop = 10;
                est.style.unityTextAlign = TextAnchor.MiddleCenter;
                Kit.Tip(est, () => "The estimate shown when the launch was committed (§8.5). Rival launches in between move the medians, so the true review can land outside it.");
                ringPanel.Add(est);
            }
            return ringPanel;
        }

        private static VisualElement Cards(ReviewFacts f, float gap)
        {
            var cards = Kit.Row(gap, Align.Stretch);
            cards.style.flexGrow = 1; cards.style.flexShrink = 1; cards.style.minWidth = 0;
            for (int i = 0; i < Defs.Personas.Length; i++)
            {
                var pc = new ReviewPersonaCard(f, i, 100);
                pc.style.width = StyleKeyword.Auto;
                pc.style.flexGrow = 1; pc.style.flexBasis = 0; pc.style.flexShrink = 1; pc.style.minWidth = 0;
                cards.Add(pc);
                Tween.SlideIn(pc, 30, 0.32f, 0.05f * i);
            }
            return cards;
        }

        private static VisualElement WaterfallPanel(ReviewFacts f, float height, out ReviewWaterfall wf)
        {
            var wfPanel = ReviewKit.Panel("Why " + f.Rv.R.ToString("0.0") + ": the rating from 5.5, term by term", 16);
            wf = new ReviewWaterfall(f, height);
            wf.style.height = StyleKeyword.Auto; wf.style.minHeight = height; wf.style.flexGrow = 1;   // fill the panel beside a taller column
            wfPanel.Add(wf);
            wfPanel.Add(Kit.Dim((Layout.Touch ? "Tap a bar for its cause lines." : "Hover a bar for its cause lines.") + " Teal raises the rating, red lowers it.", Theme.FsTiny));
            return wfPanel;
        }

        private static VisualElement CounterfactualPanel(ReviewFacts f)
        {
            var p = f.P;
            var cfPanel = ReviewKit.Panel("What would have moved it", 16);
            var cfs = p.Owner < 0 ? f.Counterfactuals(3) : new System.Collections.Generic.List<ReviewFacts.Counterfactual>();
            if (cfs.Count == 0)
                cfPanel.Add(Kit.Dim(p.Owner < 0 ? "No single change found that lifts it by 0.05 or more. The design is near its best for this price." : "Counterfactuals are worked out for your own devices.", Theme.FsSmall));
            foreach (var c in cfs)
            {
                var row = ReviewKit.CounterfactualRow(c);
                row.style.minHeight = Layout.Wide ? 0 : 56;
                cfPanel.Add(row);
            }
            if (cfs.Count > 0) cfPanel.Add(Kit.Dim("Ranked by rating gained per dollar of unit cost (or revenue per unit for price cuts).", Theme.FsTiny));
            return cfPanel;
        }

        private static VisualElement AxisPanel(ReviewFacts f)
        {
            var axPanel = ReviewKit.Panel("Against the " + f.BandName + " median at launch", 16);
            for (int k = 0; k < 5; k++) axPanel.Add(ReviewKit.AxisRow(f, k));
            return axPanel;
        }

        private static VisualElement ShelfPanel(Game g, ReviewFacts f, float height)
        {
            var shelfPanel = ReviewKit.Panel("The shelf today: " + f.BandName + ", Score index against price", 16);
            var sv = new ReviewShelf(f, g.S.CompanyColor, height);
            shelfPanel.Add(sv);
            var legend = Kit.Row(14);
            legend.style.marginTop = 30;
            legend.style.flexWrap = Wrap.Wrap;
            legend.Add(LegendDot(Theme.Company(g.S.CompanyColor), g.S.CompanyName));
            for (int i = 0; i < Defs.Rivals.Length; i++) legend.Add(LegendDot(Theme.Rival[i], Defs.Rivals[i].Name));
            legend.Add(Kit.Dim("Dashed: the band's median score per dollar. Above it is better value.", Theme.FsTiny));
            shelfPanel.Add(legend);
            return shelfPanel;
        }

        private static VisualElement LegendDot(Color c, string name)
        {
            var r = Kit.Row(6);
            r.Add(Kit.Dot(c, 10));
            r.Add(Kit.Dim(name, Theme.FsTiny));
            return r;
        }
    }
}
