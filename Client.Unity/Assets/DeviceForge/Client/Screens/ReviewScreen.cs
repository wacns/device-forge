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
    /// The Reviews sheet (GAME_DESIGN §8.3, §8.4; docs/VISUAL.md §3.5) behind five picture tabs. Faces: the three reviewers,
    /// their moods and the big star ring. Why: how 5.5 became the score, bar by bar, beside the five things buyers look at.
    /// Next: up to three fixes as picture cards. Shelf: the phones around it. Specs: line by line beside a rival. Opened with Flows.OpenReview(shell, productId).
    /// </summary>
    public static class ReviewView
    {
        private static float SheetWidth { get { return SellUi.CardW(960); } }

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
            Action close = () => shell.CloseModal(card);
            using (Theme.Use(World.Products))
            {
                var f = ReviewFacts.For(g, p);
                var body = new VisualElement();
                int tab = 0;
                Action fill = () => { body.Clear(); body.Add(f == null ? NotYet(g, p) : Build(shell, g, f, close, tab, i => tab = i)); };
                fill();
                card = shell.OpenSheet(p.Name, body, SheetWidth, true);
                shell.OnResize(card, fill);
            }
        }

        private static float BodyH { get { return Layout.Compact ? Layout.Safe.height - Theme.T.SheetHeader - 2 * Theme.T.Pad : Mathf.Clamp(Layout.Safe.height - 230, 300, 410); } }

        // ---------------------------------------------------------------- before the launch

        private static VisualElement NotYet(Game g, Product p)
        {
            var c = SellUi.Flex(false);
            var faces = SellUi.Flex(true, Align.FlexEnd);
            for (int i = 0; i < Defs.Personas.Length; i++)
            {
                var f = Kit.Portrait(ArtKeys.Persona(i), Theme.T.Hero * 0.7f, null, "icons/act_ask");
                if (i > 0) f.style.marginLeft = Theme.T.Gap;
                faces.Add(f);
            }
            c.Add(faces);
            var l = Kit.Display("They write in launch week", Theme.FsBig, Theme.Text, true);
            l.style.marginTop = Theme.T.Gap;
            c.Add(l);
            if (p.Owner < 0 && p.Design != null)
            {
                var est = ProductsMath.Estimate(g, p, p.Price > 0 ? p.Price : p.Design.PlannedPrice);
                var s = new Kit.StatPill("icons/star", SellUi.Range(est.Key, est.Value), () => "What the test group expects. A bigger test on the launch sheet guesses better. Rival launches before yours can still move it.", true, -1, Theme.FsBig);
                s.SetColor(Theme.RatingColor(est.Key));
                s.style.marginTop = Theme.T.Gap;
                c.Add(s);
            }
            return c;
        }

        // ---------------------------------------------------------------- the view

        private static VisualElement Build(Shell shell, Game g, ReviewFacts f, Action close, int tab, Action<int> tabbed)
        {
            var p = f.P;
            var outer = new VisualElement();
            var panes = new SellPanes(new[]
            {
                new PicTab(ArtKeys.Persona(1), "Faces"), new PicTab("icons/act_ask", "Why"), new PicTab("icons/act_auto", "Next"), new PicTab("icons/nav_market", "Shelf"), new PicTab("icons/act_compare", "Specs"),
            }, tab);
            var bar = SellUi.Flex();
            bar.style.marginBottom = Theme.T.Gap;
            bar.Add(panes.Bar);
            bar.Add(Kit.Spacer());
            if (p.Owner >= 0) { var em = Kit.Pic(SellUi.Emblem(p.Owner), 36); em.style.marginRight = Theme.T.Gap; bar.Add(em); }
            var price = new Kit.StatPill("icons/stat_price", Game.Money(p.Price), () => "Its price today, among the " + f.BandName + " phones. The reviewers judged the price at launch, " + SellUi.When(f.Rv.Week) + ".");
            bar.Add(price);
            if (Layout.Safe.width >= 700)
            {
                var liked = new Kit.StatPill("icons/stat_appeal", (p.Reff > 0 ? p.Reff : f.Rv.R).ToString("0.0"), () => "How much buyers like it now: the review, judged again each week against today's phones and price.");
                liked.style.marginLeft = Theme.T.Gap;
                bar.Add(liked);
            }
            outer.Add(bar);

            float h = BodyH - (Layout.Compact ? 60 : 50) - Theme.T.Gap;
            panes.Add(Faces(shell, f, h, () => panes.Select(2)));
            ReviewWaterfall wf;
            panes.Add(Why(f, h, out wf));
            panes.Add(Next(shell, f, h, close));
            panes.Add(Shelf(g, f, h));
            var specs = new VisualElement();
            panes.Add(specs);
            panes.Bar.Q("tab-4").name = "review-specs";
            outer.Add(panes.Host);

            // the bars build up when the tab is opened; the specs are worked out then too
            bool played = tab == 1;
            if (!played) wf.Reveal(0, false);
            void Specs()
            {
                if (specs.childCount > 0) return;
                using (Theme.Use(World.Products)) specs.Add(new PhoneCompareView(shell, g, PhoneSide.Of(g, p), PhoneCompareView.OthersFor(g, p), SellUi.BodyWidth(shell, SheetWidth), "review-spec"));
            }
            if (tab == 4) Specs();
            panes.Changed += i =>
            {
                tabbed(i);
                if (i == 4) Specs();
                if (i != 1 || played) return;
                played = true;
                for (int k = 1; k <= wf.Count; k++) { int n = k; wf.schedule.Execute(() => wf.Reveal(n)).StartingIn(70 * n); }
            };
            return outer;
        }

        // ---------------------------------------------------------------- Faces

        private static VisualElement Faces(Shell shell, ReviewFacts f, float h, Action next)
        {
            var t = Theme.T;
            var rv = f.Rv;
            var row = SellUi.Flex(true, Align.Stretch);
            float height = Mathf.Clamp(h, 178, 420);
            for (int i = 0; i < Defs.Personas.Length; i++)
            {
                int who = i;
                var c = new ReviewPersonaCard(f, i, 160);
                c.name = "review-face-" + i;
                c.style.width = StyleKeyword.Auto;
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.minHeight = height;
                if (i > 0) c.style.marginLeft = t.Gap;
                Kit.Click(c, () => OpenPersona(shell, f, who));
                row.Add(c);
                Tween.SlideIn(c, 30, 0.32f, 0.05f * i);
            }
            var side = SellUi.Flex(false);
            side.style.justifyContent = Justify.Center;
            side.style.marginLeft = t.Gap * 2; side.style.flexShrink = 0;
            var ring = new ReviewRing(Layout.Compact ? Mathf.Clamp(height - 70, 96, 130) : 190);
            ring.Fill(rv.R, 0.7f);
            Kit.Tip(ring, () => "The review: the three scores together. It never changes." + (rv.EstWidth > 0 ? " The test group had said " + SellUi.Range(rv.EstMid, rv.EstWidth) + (Math.Abs(rv.R - rv.EstMid) <= rv.EstWidth + 1e-6 ? "." : "; rivals moved the bar since.") : ""));
            side.Add(ring);
            if (f.P.Owner < 0)
            {
                var b = Kit.ActionButton("What helps?", "icons/act_auto", next, Kit.BtnKind.Primary);
                b.name = "review-next";
                b.style.marginTop = t.Gap;
                side.Add(b);
            }
            row.Add(side);
            return row;
        }

        /// <summary>One reviewer's whole text: the portrait, three lines and how the score came about.</summary>
        private static void OpenPersona(Shell shell, ReviewFacts f, int i)
        {
            using (Theme.Use(World.Products))
            {
                var t = Theme.T;
                var pd = Defs.Personas[i];
                var l = ReviewLines.For(f, i);
                double score = Math.Max(1, Math.Min(10, l.Score));
                var row = SellUi.Flex(true, Align.FlexStart);
                var pic = ReviewPersonaCard.PortraitTile(ArtKeys.Persona(i, score), i);
                pic.style.width = t.Hero; pic.style.height = t.Hero; pic.style.flexGrow = 0; pic.style.flexShrink = 0;
                row.Add(pic);
                var c = new VisualElement();
                c.style.marginLeft = t.Gap * 2; c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                var head = SellUi.Flex();
                head.Add(SellUi.Score(score));
                var voice = Kit.Dim(pd.Voice, Theme.FsSmall);
                voice.style.marginLeft = t.Gap; voice.style.flexShrink = 1;
                head.Add(voice);
                head.Add(Kit.Spacer());
                head.Add(Kit.Why(ReviewPersonaCard.Sum(f, i)));
                c.Add(head);
                foreach (var s in new[] { "“" + l.Headline + "”", l.But, l.Closer })
                {
                    var x = Kit.Text(s, Theme.Fs);
                    x.style.marginTop = t.Gap;
                    c.Add(x);
                }
                row.Add(c);
                shell.OpenSheet(pd.Name, row, 640, true);
            }
        }

        // ---------------------------------------------------------------- Why

        private static VisualElement Why(ReviewFacts f, float h, out ReviewWaterfall wf)
        {
            var t = Theme.T;
            bool narrow = Layout.Safe.width < 680;
            var row = SellUi.Flex(true, Align.Stretch);
            if (narrow) row.style.flexDirection = FlexDirection.Column;
            wf = new ReviewWaterfall(f, narrow ? 200 : Mathf.Clamp(h, 170, 420));
            if (!narrow) { wf.style.flexGrow = 1.7f; wf.style.flexShrink = 1; wf.style.flexBasis = 0; wf.style.minWidth = 0; }
            row.Add(wf);
            var well = Kit.Well(t.GapS + 2);
            well.style.justifyContent = Justify.SpaceAround;
            if (narrow) well.style.marginTop = t.Gap;
            else { well.style.marginLeft = t.Gap; well.style.flexGrow = 1; well.style.flexShrink = 1; well.style.flexBasis = 0; well.style.minWidth = 0; }
            for (int k = 0; k < 5; k++)
            {
                var a = ReviewKit.AxisRow(f, k);
                a.style.minHeight = Mathf.Min(44, (Mathf.Clamp(h, 170, 420) - 14) / 5);
                well.Add(a);
            }
            row.Add(well);
            return row;
        }

        // ---------------------------------------------------------------- Next

        private static VisualElement Next(Shell shell, ReviewFacts f, float h, Action close)
        {
            var row = SellUi.Flex(true, Align.Stretch);
            row.name = "review-moves";
            if (!Layout.Compact) row.style.minHeight = h;   // the card keeps its size from tab to tab
            var cfs = f.P.Owner < 0 ? f.Counterfactuals(3) : new List<ReviewFacts.Counterfactual>();
            if (cfs.Count == 0)
            {
                row.style.justifyContent = Justify.Center;
                row.Add(SellUi.Verdict(f.P.Owner < 0 ? "icons/state_ok" : "icons/state_lock", f.P.Owner < 0 ? "As good as it gets at this price" : "Only for your own phones", Theme.FsBig));
                return row;
            }
            for (int i = 0; i < cfs.Count; i++)
            {
                var c = ReviewKit.TryCard(shell, f, cfs[i], close, i == 0 && cfs[i].Free, Mathf.Clamp(h - 152, 64, 150));
                c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.maxWidth = 360;
                if (i > 0) c.style.marginLeft = Theme.T.Gap;
                row.Add(c);
                Tween.SlideIn(c, 30, 0.3f, 0.05f * i);
            }
            return row;
        }

        // ---------------------------------------------------------------- Shelf

        private static VisualElement Shelf(Game g, ReviewFacts f, float h)
        {
            var well = Kit.Well(Theme.T.GapS + 2);
            var legend = SellUi.Flex();
            legend.style.flexWrap = Wrap.Wrap;
            void Dot(string key, Color c, string name)
            {
                var r = SellUi.Flex();
                r.style.marginRight = 14;
                r.Add(Kit.Dot(c, 10));
                var pic = Kit.Pic(key, Theme.T.ChipPic);
                pic.style.marginLeft = 4;
                r.Add(pic);
                if (Layout.Safe.width >= 700) { var l = Kit.Dim(name, Theme.FsTiny); l.style.marginLeft = 4; r.Add(l); }
                legend.Add(r);
            }
            Dot("icons/star", Theme.Company(g.S.CompanyColor), g.S.CompanyName);
            for (int i = 0; i < Defs.Rivals.Length; i++) if (g.RivalHere(i)) Dot(SellUi.Emblem(i), SellUi.OwnerColor(i, 0), Defs.Rivals[i].Name);
            legend.Add(Kit.Spacer());
            legend.Add(Kit.Why("Every phone on this shelf today: further right costs more, higher up is better. Above the dashed line you get more for your money than usual."));
            well.Add(legend);
            well.Add(new ReviewShelf(f, g.S.CompanyColor, Mathf.Clamp(h - 60, 130, 420)));
            return well;
        }
    }
}
