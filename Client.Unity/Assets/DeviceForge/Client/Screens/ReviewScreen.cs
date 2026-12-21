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
            if (f == null) root.Add(NotYet(g, p, close));
            else root.Add(Build(g, f, close));
            card = shell.OpenModal(root, 1760);
            card.style.backgroundColor = Theme.Hex(0x13161B);
            card.style.paddingLeft = card.style.paddingRight = 28;
            card.style.paddingTop = 22; card.style.paddingBottom = 22;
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
            x.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); close(); });
            Kit.Tip(x, () => "Close (Esc)");
            head.Add(x);
            return head;
        }

        private static VisualElement NotYet(Game g, Product p, Action close)
        {
            var col = Kit.Col(14);
            col.Add(Header(g, p, close, "Reviews"));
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
            col.Add(Kit.Button("Close", close, Kit.BtnKind.Ghost));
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

        private static VisualElement LegendDot(Color c, string name)
        {
            var r = Kit.Row(6);
            r.Add(Kit.Dot(c, 10));
            r.Add(Kit.Dim(name, Theme.FsTiny));
            return r;
        }
    }
}
