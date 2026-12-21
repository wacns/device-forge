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
    /// The Pocket Expo invitation (GAME_DESIGN §11.4): arrives in week 36, decide by week 39.
    /// None, a small stand or a large stand; only stand holders' devices can win the jury awards.
    /// Opens on EventKind.ExpoInvite and from the deal desk's "Decisions waiting" list.
    /// </summary>
    public static class ExpoInvite
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.ExpoInvite] = (sh, e) => Open(sh);
        }

        /// <summary>The last week the invitation can be answered (Core closes it in the week-40 tick).</summary>
        public static int DeadlineWeek(Game g)
        {
            return g.S.Week - g.S.Week % Defs.WeeksPerYear + 38;
        }

        /// <summary>Stand price, inflating 2% a year. Mirrors Game.BuyExpoStand (Core has no public query for it).</summary>
        public static double StandCost(Game g, int size)
        {
            return g.ExpoStandCost(size);
        }

        private static readonly string[] Names = { "No stand", "Small stand", "Large stand" };
        private static readonly double[] Boost = { 0, 0.03, 0.08 };

        public static void Open(Shell shell)
        {
            var g = Session.G;
            if (g == null) return;
            if (!g.S.ExpoInviteOpen)
            {
                shell.Toast(g.S.ExpoStand >= 0 ? "Your " + Names[g.S.ExpoStand + 1].ToLowerInvariant() + " at the Pocket Expo is booked." : "The Pocket Expo invitation is closed.", Theme.TextDim, IconKind.Trophy);
                return;
            }
            VisualElement card = null;
            int choice = 1;
            var col = Kit.Col(0);
            // Compact (and narrow Regular): a full-screen sheet with the booking in the header; the booth strip is 64 tall
            // and is cut at the floor size (LAYOUT §4.6)
            bool sheet = shell.IsSheet(720);
            bool art0 = !sheet || Layout.Safe.height >= 380;

            // ---- header art
            var head = new VisualElement();
            head.style.height = sheet ? 64 : 150;
            if (!sheet) head.style.marginLeft = head.style.marginRight = head.style.marginTop = -28;
            else Kit.Radius(head, Theme.T.Radius);
            if (!art0) head.style.display = DisplayStyle.None;
            head.style.borderTopLeftRadius = head.style.borderTopRightRadius = Theme.Radius;
            head.style.overflow = Overflow.Hidden;
            head.style.flexShrink = 0;
            var art = new ExpoVignette(Theme.Company(g.S.CompanyColor));
            art.style.position = Position.Absolute;
            art.style.left = 0; art.style.right = 0; art.style.top = 0; art.style.bottom = 0;
            head.Add(art);
            int deadline = DeadlineWeek(g);
            int left = DealText.WeeksLeft(deadline, g.S.Week);
            var badge = new VisualElement();
            badge.style.position = Position.Absolute;
            badge.style.right = sheet ? 8 : 16; badge.style.top = sheet ? 8 : 16;
            badge.style.flexDirection = FlexDirection.Row;
            badge.style.alignItems = Align.Center;
            badge.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.8f);
            Kit.Radius(badge, 10);
            badge.style.paddingLeft = 10; badge.style.paddingRight = 12; badge.style.paddingTop = 6; badge.style.paddingBottom = 6;
            var fuse = new DealFuse(120, 20);
            fuse.Set(DealText.FuseFraction(deadline - 3, deadline, g.S.Week), left <= 0);
            badge.Add(fuse);
            var fl = Kit.Display(DealText.LeftLabel(left), Theme.FsSmall, left <= 0 ? Theme.Red : Theme.Text, true);
            fl.style.marginLeft = 8;
            badge.Add(fl);
            Kit.Tip(badge, () => "Answer by " + Game.DateString(deadline) + ". No answer means no stand.");
            head.Add(badge);
            col.Add(head);

            if (!sheet)
            {
                var tr = Kit.Col(4);
                tr.style.marginTop = 22;
                tr.Add(Kit.Caps("Invitation", Theme.Amber));
                tr.Add(Kit.Display("Pocket Expo " + g.Year, Theme.FsTitle, Theme.Text, true));
                col.Add(tr);
            }
            else if (!art0)
            {
                var lt = Kit.Display(DealText.LeftLabel(left), Theme.FsSmall, left <= 0 ? Theme.Red : Theme.TextDim, true);
                col.Add(lt);
            }
            var intro = Kit.Text("The show opens in week 40 and the jury hands out its awards in week 51. Every rival will be there with a stand. A stand lifts awareness of everything you sell, and only devices shown at a stand can win an award.", Theme.Fs);
            intro.style.marginTop = 6;
            col.Add(intro);

            // ---- the three choices
            var mine = new List<Product>();
            foreach (var p in g.S.Products) if (p.Owner < 0 && g.OnSale(p)) mine.Add(p);
            var cards = new List<VisualElement>();
            var choices = Kit.Row(sheet ? 16 : 12, Align.Stretch);
            choices.style.marginTop = sheet ? Theme.T.Gap : 18;
            Button confirm = null;
            Label note = null;
            Action refresh = null;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                double cost = i == 0 ? 0 : StandCost(g, i - 1);
                bool afford = i == 0 || g.CanSpend(cost);
                var c = Kit.Card(sheet ? 18 : 16);
                c.AddToClassList("df-card--hover");
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                c.style.backgroundColor = Theme.Raised;
                c.Add(Kit.Caps(Names[i], i == 0 ? Theme.TextDim : Theme.Amber));
                var price = Kit.Display(i == 0 ? "Free" : Game.Money(cost), 28, afford ? Theme.Text : Theme.Red, true);
                price.style.marginTop = 6;
                c.Add(price);
                Func<string> priceTip = () => idx == 0 ? "Nothing to pay." : "Stand prices rise 2% a year from $150k (small) and $1M (large) in 2000." + (afford ? "" : " You cannot spend this without going below the overdraft floor (" + Game.Money(g.OverdraftFloor) + ").");
                if (!Layout.Touch) Kit.Tip(price, priceTip);
                c.Add(Kit.Fixed(-1, sheet ? 6 : 10));
                var aw = Kit.Row(8);
                aw.Add(Kit.Dot(i == 0 ? Theme.TextFaint : Theme.Lime, 8));
                aw.Add(Kit.Text(i == 0 ? "No awareness boost" : "+" + (Boost[i] * 100).ToString("0") + "% awareness", Theme.FsSmall, i == 0 ? Theme.TextDim : Theme.Text));
                Func<string> awTip = () => idx == 0 ? "Rivals' devices get +3% awareness from the show either way." : "Every device you have on sale in week 40 gains +" + (Boost[idx] * 100).ToString("0") + " points of awareness (" + mine.Count + " on sale now).";
                if (!Layout.Touch) Kit.Tip(aw, awTip);
                else Kit.Tip(c, () => priceTip() + " " + awTip());   // touch: one tip on the whole card (long-press)
                c.Add(aw);
                var el = Kit.Row(8);
                el.style.marginTop = 6;
                el.Add(Kit.Dot(i == 0 ? Theme.Red : Theme.Lime, 8));
                el.Add(Kit.Text(i == 0 ? "Not eligible for awards" : "Eligible for awards", Theme.FsSmall, i == 0 ? Theme.TextDim : Theme.Text));
                c.Add(el);
                if (!afford)
                {
                    var na = Kit.Text("Not enough cash", Theme.FsTiny, Theme.Red);
                    na.style.marginTop = 8;
                    c.Add(na);
                }
                Kit.Hit(c);
                c.RegisterCallback<ClickEvent>(_ => { if (Kit.ConsumeSwallow(c)) return; if (!afford) { Sfx.Error(); Tween.Shake(c, 4, 0.25f); return; } Sfx.Click(); choice = idx; refresh(); });
                cards.Add(c);
                choices.Add(c);
            }
            col.Add(choices);

            // ---- what the awards would see
            var elig = DealKit.Panel(sheet ? 12 : 16);
            elig.style.marginTop = sheet ? Theme.T.Gap : 16;
            elig.Add(Kit.Caps("Award eligibility"));
            var yours = new List<Product>();
            Product bestRival = null;
            foreach (var p in g.S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0 || Market.YearOf(p.LaunchWeek) != g.Year) continue;
                if (p.Owner < 0) yours.Add(p);
                else if (bestRival == null || p.Review.R > bestRival.Review.R) bestRival = p;
            }
            var er = Kit.Row(8);
            er.style.marginTop = 8;
            er.style.flexWrap = Wrap.Wrap;
            if (yours.Count == 0) er.Add(Kit.Text("None of your devices went on sale this year yet. Only this year's launches can win; a stand would still lift awareness.", Theme.FsSmall, Theme.TextDim));
            foreach (var p in yours)
            {
                var chip = Kit.Chip(p.Name + "  " + p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R));
                var pp = p;
                Kit.Tip(chip, () => pp.Name + ": launched " + Game.DateString(pp.LaunchWeek) + ", rated " + pp.Review.R.ToString("0.0") + ". Awards go to this year's launches.");
                er.Add(chip);
            }
            elig.Add(er);
            if (bestRival != null)
            {
                var br = Kit.Text("Best rival launch so far: " + g.OwnerName(bestRival.Owner) + " " + bestRival.Name + " at " + bestRival.Review.R.ToString("0.0") + ".", Theme.FsSmall, Theme.TextDim);
                br.style.marginTop = 8;
                elig.Add(br);
            }
            col.Add(elig);

            // ---- footer
            var foot = Kit.Row(10);
            foot.style.marginTop = sheet ? Theme.T.Gap : 18;
            note = Kit.Dim("", Theme.FsSmall);
            note.style.flexShrink = 1;
            foot.Add(note);
            foot.Add(Kit.Spacer());
            if (!sheet)
            {
                foot.Add(Kit.Button("Decide later", () => shell.CloseModal(card), Kit.BtnKind.Ghost, true));
                confirm = Kit.Button("", () => Commit(shell, card, choice), Kit.BtnKind.Primary);
                foot.Add(confirm);
            }
            col.Add(foot);

            refresh = () =>
            {
                for (int i = 0; i < cards.Count; i++) cards[i].EnableInClassList("df-card--selected", i == choice);
                if (confirm != null)
                    confirm.text = choice == 0 ? "Skip the Expo" : sheet ? "Book " + (choice == 1 ? "small" : "large") + " · " + Game.Money(StandCost(g, choice - 1)) : "Book the " + Names[choice].ToLowerInvariant() + " · " + Game.Money(StandCost(g, choice - 1));
                note.text = choice == 0 ? "Your devices will sit out the awards this year." : "Paid now, from marketing. Cash after: " + Game.Money(g.S.Cash - StandCost(g, choice - 1)) + ".";
            };
            if (!g.CanSpend(StandCost(g, 0))) choice = 0;
            if (sheet)
            {
                card = shell.OpenSheet("Pocket Expo " + g.Year + " · invitation", col, 720, true,
                    new SheetAction("Decide later", () => shell.CloseModal(card), Kit.BtnKind.Ghost),
                    new SheetAction("Book", () => Commit(shell, card, choice), Kit.BtnKind.Primary));
                confirm = ProductsUi.SheetButton(card, "Book");
                refresh();
            }
            else
            {
                refresh();
                card = shell.OpenModal(col, 720);
                card.style.overflow = Overflow.Hidden;
            }
            for (int i = 0; i < cards.Count; i++) Tween.PopIn(cards[i], 0.32f, 0.1f + 0.07f * i);
            Sfx.Chime();
        }

        private static void Commit(Shell shell, VisualElement card, int choice)
        {
            var g = Session.G;
            if (g == null || !g.S.ExpoInviteOpen) { shell.CloseModal(card); return; }
            if (choice == 0)
            {
                g.SkipExpo();
                shell.CloseModal(card);
                shell.Toast("You skip the Pocket Expo " + g.Year + ". Your devices cannot win an award this year.", Theme.TextDim, IconKind.Trophy);
                Session.Changed();
                return;
            }
            string err;
            if (!g.BuyExpoStand(choice - 1, out err))
            {
                Sfx.Error();
                Tween.Shake(card, 5, 0.3f);
                shell.Toast("Could not book the stand: " + err + ".", Theme.Red, IconKind.Warn);
                return;
            }
            Sfx.Stamp();
            shell.CloseModal(card);
            shell.Toast("Stand booked at the Pocket Expo " + g.Year + ". +" + (Boost[choice] * 100).ToString("0") + "% awareness in week 40, and your devices are in the running for the awards.", Theme.Amber, IconKind.Trophy);
            Session.Changed();
        }
    }

    /// <summary>The Expo hall at night: a row of lit stands, the player's in the company colour.</summary>
    public sealed class ExpoVignette : Drawn
    {
        private readonly Color _mine;

        public ExpoVignette(Color mine)
        {
            _mine = mine;
            pickingMode = PickingMode.Ignore;
            schedule.Execute(() => { if (panel != null && !Tween.ReduceMotion) MarkDirtyRepaint(); }).Every(80);
        }

        private static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        private static void Quad(Painter2D p, Color c, Vector2 a, Vector2 b, Vector2 cc, Vector2 d)
        {
            p.fillColor = c;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.LineTo(cc); p.LineTo(d); p.ClosePath(); p.Fill();
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            FillRoundRect(p, r, 0, Theme.Hex(0x12151A));
            float floor = r.yMin + r.height * 0.78f;
            // ceiling truss
            Line(p, new Vector2(r.xMin, r.yMin + 14), new Vector2(r.xMax, r.yMin + 14), Theme.Hairline, 2);
            for (float x = r.xMin; x < r.xMax; x += 24) Line(p, new Vector2(x, r.yMin + 14), new Vector2(x + 12, r.yMin + 4), Theme.Hairline, 1);
            Quad(p, Theme.Hex(0x1B1F26), new Vector2(r.xMin, floor), new Vector2(r.xMax, floor), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax));
            Line(p, new Vector2(r.xMin, floor), new Vector2(r.xMax, floor), Theme.Hairline, 1.5f);

            // stands: rivals in their colours, the player's in the middle in the company colour
            int n = 5;
            float w = r.width / (n + 0.5f);
            float t = Tween.ReduceMotion ? 0 : Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                bool mine = i == 2;
                Color c = mine ? _mine : Theme.Rival[(i < 2 ? i : i - 1) % Theme.Rival.Length];
                float cx = r.xMin + w * (i + 0.75f);
                float sw = mine ? w * 0.78f : w * 0.62f;
                float top = floor - (mine ? 78 : 62);
                // spotlight cone
                float flick = mine ? 0.13f + 0.03f * Mathf.Sin(t * 2.2f) : 0.06f;
                Quad(p, A(mine ? Theme.Warn : c, flick), new Vector2(cx - 6, r.yMin + 16), new Vector2(cx + 6, r.yMin + 16), new Vector2(cx + sw * 0.62f, floor + 8), new Vector2(cx - sw * 0.62f, floor + 8));
                Circle(p, new Vector2(cx, r.yMin + 16), 4, mine ? Theme.Warn : A(c, 0.6f));
                // back wall and banner
                FillRoundRect(p, new Rect(cx - sw / 2, top, sw, floor - top), 4, Theme.Raised);
                FillRoundRect(p, new Rect(cx - sw / 2, top, sw, 14), 3, c);
                // counter and a device on a plinth
                FillRoundRect(p, new Rect(cx - sw * 0.3f, floor - 24, sw * 0.6f, 24), 3, Theme.Raised2);
                FillRoundRect(p, new Rect(cx - 5, floor - 44, 10, 20), 2, mine ? _mine : A(c, 0.7f));
                if (mine)
                {
                    // the player's stand gets a glow on the floor
                    for (int k = 3; k >= 1; k--) Circle(p, new Vector2(cx, floor + 6), 18 + k * 12, A(Theme.Warn, 0.04f));
                }
            }
        }
    }
}
