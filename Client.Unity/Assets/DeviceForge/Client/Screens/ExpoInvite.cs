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
    /// The Pocket Expo invitation (docs/VISUAL.md §3.6): three pictures to choose from (no stand, a small one, a large one) with
    /// price, how many more people will know you, and whether a trophy is possible. Arrives in week 36, answer by week 39.
    /// Opens on EventKind.ExpoInvite, from the Lab and from Deals.
    /// </summary>
    public static class ExpoInvite
    {
        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.ExpoInvite] = (sh, e) => Flows.WhenClear(sh, () => { if (Session.G != null && Session.G.S.ExpoInviteOpen) Open(sh); });
        }

        /// <summary>The last week the invitation can be answered (Core closes it in the week-40 tick).</summary>
        public static int DeadlineWeek(Game g) { return g.S.Week - g.S.Week % Defs.WeeksPerYear + 38; }

        private static readonly string[] Names = { "Stay home", "Small stand", "Large stand" };
        private static readonly double[] Boost = { 0, 0.03, 0.08 };

        public static void Open(Shell shell)
        {
            var g = Session.G;
            if (g == null) return;
            if (!g.S.ExpoInviteOpen)
            {
                shell.Toast(g.S.ExpoStand >= 0 ? "Your stand is booked" : "The Expo list is closed", Theme.TextDim, "icons/trophy_device");
                return;
            }
            using (Theme.Use(World.Deals)) Build(shell, g);
            Sfx.Chime();
        }

        private static void Build(Shell shell, Game g)
        {
            VisualElement sheet = null;
            int choice = g.CanSpend(g.ExpoStandCost(0)) ? 1 : 0;
            var col = Kit.Col(0);
            Action fill = () => Fill(shell, g, col, () => sheet, () => choice, v => choice = v);
            fill();
            sheet = shell.OpenSheet("Pocket Expo " + g.Year, col, 860);
            shell.OnResize(sheet, fill);
        }

        private static void Fill(Shell shell, Game g, VisualElement col, Func<VisualElement> sheet, Func<int> choice, Action<int> choose)
        {
            var t = Theme.T;
            col.Clear();
            int deadline = DeadlineWeek(g);

            if (!Layout.Compact)
            {
                var art = Kit.SceneHeader("scenes/ev_expo", "Show your phones to everybody!", Layout.Wide ? 260 : 200);
                art.style.marginBottom = t.Gap;
                col.Add(art);
            }

            // ---- the three choices
            var cards = new List<Kit.PicCard>();
            var row = Kit.Row(0, Align.Stretch);
            col.Add(row);
            Action refresh = null;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                double cost = i == 0 ? 0 : g.ExpoStandCost(i - 1);
                bool afford = i == 0 || g.CanSpend(cost);
                Kit.PicCard c = null;
                c = new Kit.PicCard(ArtKeys.Expo(i), Names[i], null, () =>
                {
                    if (!afford) { Sfx.Error(); Tween.Shake(c, 4, 0.25f); shell.Toast("Not enough money", Theme.Red, "icons/cash"); return; }
                    choose(idx);
                    refresh();
                }, false, Layout.Compact ? 104 : 150);
                c.name = "expo-" + i;
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                if (i > 0) c.style.marginLeft = t.Gap;
                if (!afford) c.SetLock("icons/cash", Game.Money(cost));
                var chips = Kit.Row(0);
                chips.style.flexWrap = Wrap.Wrap;
                chips.style.justifyContent = Justify.Center;
                Action<string, string, Color> chip = (key, text, color) =>
                {
                    var e = Kit.Chip(key, text, color);
                    e.pickingMode = PickingMode.Ignore;
                    e.style.marginLeft = e.style.marginRight = 2; e.style.marginTop = 4;
                    chips.Add(e);
                };
                if (afford) chip("icons/cash", i == 0 ? "$0" : Game.Money(cost), Theme.Text);
                chip("icons/stat_reach", "+" + (Boost[i] * 100).ToString("0") + "%", i == 0 ? Theme.TextDim : Theme.Lime);
                c.Body.Add(chips);
                // the trophy: bright when it can be won, dark and crossed out when not
                var cup = new VisualElement { pickingMode = PickingMode.Ignore };
                cup.style.marginTop = 6;
                var tp = Kit.Pic("icons/trophy_device", Layout.Compact ? 46 : 60);
                tp.style.opacity = i == 0 ? 0.35f : 1;
                cup.Add(tp);
                var mark = Kit.Pic(i == 0 ? "icons/state_bad" : "icons/state_ok", 20);
                mark.style.position = Position.Absolute; mark.style.right = -8; mark.style.bottom = -2;
                cup.Add(mark);
                c.Body.Add(cup);
                Kit.Tip(c, () => idx == 0
                    ? "Costs nothing. Rivals still show their phones and become better known. You cannot win a trophy this year."
                    : "Every phone you have on sale in week 40 becomes known to " + (Boost[idx] * 100).ToString("0") + "% more people, and this year's phones can win a trophy in week 51."
                      + (afford ? " Cash after it: " + Game.Money(g.S.Cash - cost) + "." : " You cannot go below " + Game.Money(g.OverdraftFloor) + "."));
                cards.Add(c);
                row.Add(c);
                Tween.PopIn(c, 0.32f, 0.08f * i);
            }

            // ---- who is in the race for the trophies: your phones of this year against the best rival
            var foot = Kit.Row(0);
            foot.style.marginTop = t.Gap;
            foot.style.flexShrink = 0;
            var race = Race(g);
            race.style.flexShrink = 1;
            foot.Add(race);
            foot.Add(Kit.Spacer());
            var fuse = new FusePill(Layout.Compact ? 70 : 110, () => "Answer by " + Game.DateString(deadline) + ". No answer means no stand.");
            fuse.Set(deadline - 3, deadline, g.S.Week);
            fuse.style.marginRight = t.Gap;
            foot.Add(fuse);
            var go = Kit.ActionButton("Book it", "icons/state_ok", () => Commit(shell, sheet(), choice()), Kit.BtnKind.Primary, "$0");
            go.name = "expo-go";
            go.style.flexShrink = 0;
            foot.Add(go);
            col.Add(foot);

            refresh = () =>
            {
                for (int i = 0; i < cards.Count; i++) cards[i].Selected = i == choice();
                Kit.SetAction(go, choice() == 0 ? "Stay home" : "Book it", choice() == 0 ? "" : Game.Money(g.ExpoStandCost(choice() - 1)));
            };
            refresh();
        }

        private static VisualElement Race(Game g)
        {
            Product mine = null, rival = null;
            int n = 0;
            foreach (var p in g.S.Products)
            {
                if (p.Review == null || p.LaunchWeek < 0 || Market.YearOf(p.LaunchWeek) != g.Year) continue;
                if (p.Owner < 0) { n++; if (mine == null || p.Review.R > mine.Review.R) mine = p; }
                else if (rival == null || p.Review.R > rival.Review.R) rival = p;
            }
            var w = Kit.Well(4);
            w.style.flexDirection = FlexDirection.Row;
            w.style.alignItems = Align.Center;
            w.style.minHeight = Theme.T.MinTarget;
            w.style.paddingRight = 10;
            if (mine != null) w.Add(ProductThumb.Make(mine.Design, 52, 52)); else w.Add(Kit.Pic("parts/phone_unfinished", 36));
            w.Add(Score(mine != null ? mine.Review.R.ToString("0.0") : "?"));
            if (rival != null)
            {
                var vs = Kit.Pic(ArtKeys.Boss(rival.Owner), 44);
                vs.style.marginLeft = 14;
                w.Add(vs);
                w.Add(Score(rival.Review.R.ToString("0.0")));
            }
            Kit.Tip(w, () => (mine == null ? "You have no new phone this year, and only this year's phones can win. A stand still makes you better known."
                    : "Your best phone of this year is the " + mine.Name + (n > 1 ? " (one of " + n + ")" : "") + ".")
                + (rival != null ? " The best rival so far: " + g.OwnerName(rival.Owner) + " " + rival.Name + "." : ""));
            return w;
        }

        private static VisualElement Score(string s)
        {
            var e = new Kit.StatPill("icons/star", s, null, false, 22) { pickingMode = PickingMode.Ignore };
            e.style.marginLeft = 4;
            return e;
        }

        private static void Commit(Shell shell, VisualElement sheet, int choice)
        {
            var g = Session.G;
            if (g == null || !g.S.ExpoInviteOpen) { shell.CloseModal(sheet); return; }
            if (choice == 0)
            {
                g.SkipExpo();
                shell.CloseModal(sheet);
                shell.Toast("No Expo this year", Theme.TextDim, ArtKeys.Expo(0));
                Session.Changed();
                return;
            }
            string err;
            if (!g.BuyExpoStand(choice - 1, out err))
            {
                Sfx.Error();
                Tween.Shake(sheet, 5, 0.3f);
                shell.Toast(err, Theme.Red, "icons/state_warn");
                return;
            }
            Sfx.Stamp();
            shell.CloseModal(sheet);
            shell.Toast("Stand booked. See you in week 40!", Theme.Amber, ArtKeys.Expo(choice));
            Reward.Confetti();
            Session.Changed();
        }
    }
}
