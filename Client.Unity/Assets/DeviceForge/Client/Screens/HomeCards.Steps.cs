using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client.Screens
{
    /// <summary>One line of "What now": what to do, why, and where it takes you.</summary>
    public sealed class HomeStep
    {
        public string Id;                     // stable while the situation lasts (the text may change week to week)
        public string Text;
        public ScreenId Screen;
        public IconKind Icon = IconKind.Arrow;
        public Color Color = Theme.Amber;
        public int Priority;                  // higher first
        public Action<Shell> Action;          // optional: opens a dialog instead of a screen
        public string Tip;
    }

    public static partial class HomeCards
    {
        /// <summary>The "What now" lines as text and target screen (kept for callers of the first version).</summary>
        public static List<KeyValuePair<string, ScreenId>> NextSteps(Game g)
        {
            var list = new List<KeyValuePair<string, ScreenId>>();
            foreach (var s in Steps(g)) list.Add(new KeyValuePair<string, ScreenId>(s.Text, s.Screen));
            return list;
        }

        /// <summary>
        /// What needs the player now, most urgent first: money trouble, a prototype or batch to act on,
        /// idle research, stock running out, offers, the next facility. Each line names its cause.
        /// </summary>
        public static List<HomeStep> Steps(Game g, int max = 5)
        {
            var list = new List<HomeStep>();
            if (g == null) return list;
            var s = g.S;

            // money
            if (g.BelowFloor)
            {
                int left = Math.Max(0, Defs.InsolvencyWeeks - s.WeeksBelowFloor);
                list.Add(new HomeStep { Id = "floor", Priority = 100, Screen = ScreenId.Finance, Icon = IconKind.Warn, Color = Theme.Red,
                    Text = "Cash is below the overdraft floor (" + Game.Money(g.OverdraftFloor) + "). " + Plural(left, "week") + " before the creditors take the lab.",
                    Tip = "Raise cash: cut a price to clear stock, take a loan or an investor's offer, or pause research. Burn is about " + Game.Money(s.ExpenseAvg) + " a week." });
            }
            else if (s.Cash < 0)
            {
                list.Add(new HomeStep { Id = "overdraft", Priority = 70, Screen = ScreenId.Finance, Icon = IconKind.Cash, Color = Theme.Warn,
                    Text = "You are in overdraft: " + (Defs.OverdraftRate * 100).ToString("0") + "% a year on " + Game.Money(-s.Cash) + ".",
                    Tip = "The floor is " + Game.Money(g.OverdraftFloor) + ". Eight weeks below it and the company is bankrupt." });
            }

            if ((s.Flags & Game.FlagMiniPickDue) != 0)
            {
                list.Add(new HomeStep { Id = "minipick", Priority = 80, Screen = ScreenId.Research, Icon = IconKind.Research, Color = Theme.Teal,
                    Text = "Assembly research is done: pick one part to make smaller.",
                    Action = sh => { if (Flows.OpenMiniPick != null) Flows.OpenMiniPick(sh); else sh.Show(ScreenId.Research); } });
            }

            // products
            bool anyPlayerProduct = false;
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0) continue;
                anyPlayerProduct = true;
                int pid = p.Id;
                bool incoming = p.Batches.Count > 0;
                int nextArrival = int.MaxValue;
                foreach (var b in p.Batches) nextArrival = Math.Min(nextArrival, b.ArrivalWeek);

                if (p.Stage == (int)ProductStage.Prototyping)
                {
                    int left = Math.Max(0, p.ReadyWeek - s.Week);
                    if (!incoming)
                        list.Add(new HomeStep { Id = "order" + pid, Priority = 60, Screen = ScreenId.Products, Icon = IconKind.Products,
                            Text = "Order a first batch of the " + p.Name + " now: it takes about " + Plural(g.LeadTime(10000, false), "week") + " to arrive.",
                            Tip = "The " + p.Name + " powers on in " + Plural(left, "week") + ". Ordering now means stock lands close to then. 30% is paid now, 70% on delivery.",
                            Action = sh => OpenOrder(sh, pid) });
                }
                else if (p.Stage == (int)ProductStage.Ready)
                {
                    if (!p.LaunchCommitted)
                        list.Add(new HomeStep { Id = "launch" + pid, Priority = 75, Screen = ScreenId.Products, Icon = IconKind.Play, Color = Theme.Lime,
                            Text = "The " + p.Name + " powers on. Set its price and commit the launch.",
                            Tip = "It goes on sale the week its first batch lands.",
                            Action = sh => { if (Flows.OpenLaunch != null) Flows.OpenLaunch(sh, pid); else { Session.SelectedProductId = pid; sh.Show(ScreenId.Products); } } });
                    if (!incoming && p.Stock <= 0)
                        list.Add(new HomeStep { Id = "nobatch" + pid, Priority = 72, Screen = ScreenId.Products, Icon = IconKind.Products,
                            Text = "The " + p.Name + " has no batch on order: it cannot go on sale without stock.",
                            Action = sh => OpenOrder(sh, pid) });
                    else if (p.LaunchCommitted && incoming && p.Stock <= 0)
                        list.Add(new HomeStep { Id = "waiting" + pid, Priority = 20, Screen = ScreenId.Products, Icon = IconKind.Products, Color = Theme.TextDim,
                            Text = "The " + p.Name + " launches when its batch lands in " + Plural(Math.Max(0, nextArrival - s.Week), "week") + "." });
                }
                else if (g.OnSale(p) && p.Stage == (int)ProductStage.OnSale && p.Weekly.Count > 0)
                {
                    double wos = g.WeeksOfStock(p);
                    int lead = g.LeadTime(10000, false);
                    if (!incoming && wos < lead + 2)
                        list.Add(new HomeStep { Id = "restock" + pid + (wos < lead ? "!" : ""), Priority = wos < lead ? 85 : 65, Screen = ScreenId.Products, Icon = IconKind.Warn, Color = wos < lead ? Theme.Red : Theme.Warn,
                            Text = "The " + p.Name + " has about " + Plural((int)Math.Floor(wos), "week") + " of stock left and a restock takes " + Plural(lead, "week") + ". Reorder now.",
                            Tip = Game.Units(p.Stock) + " units on hand, selling about " + Game.Units(g.AvgUnits(p, 4)) + " a week. Running dry costs sales and shelf appeal.",
                            Action = sh => OpenOrder(sh, pid) });
                }
            }
            if (!anyPlayerProduct)
            {
                list.Add(new HomeStep { Id = "bench", Priority = 90, Screen = ScreenId.Bench, Icon = IconKind.Bench,
                    Text = "Open the Bench: the Pip 1 sketch is waiting. Clear any red issues, then start its prototype.",
                    Tip = "Prototyping pays for tooling now and takes a few weeks. Then you price it, order a batch and launch." });
            }

            // research
            int idle = 0;
            foreach (var b in s.Bays) if (b.Track < 0) idle++;
            if (idle > 0)
                list.Add(new HomeStep { Id = "idle" + idle, Priority = 55, Screen = ScreenId.Research, Icon = IconKind.Research, Color = Theme.Teal,
                    Text = (idle == 1 ? "A research bay is idle" : idle + " research bays are idle") + ": " + g.RpPerWeek().ToString("0.0") + " RP a week is going to waste.",
                    Tip = "Research points only count while a bay has a project. Newer tiers raise what your next device can do." });

            // offers and the Expo
            int offers = g.OpenOffers();
            if (offers > 0)
            {
                int soonest = int.MaxValue;
                foreach (var o in s.Offers) if (!o.Accepted) soonest = Math.Min(soonest, o.Deadline - s.Week);
                list.Add(new HomeStep { Id = "offers" + offers + (soonest <= 1 ? "!" : ""), Priority = soonest <= 1 ? 68 : 50, Screen = ScreenId.Offers, Icon = IconKind.Offers,
                    Text = Plural(offers, "offer") + " on the deal desk; the first expires in " + Plural(Math.Max(0, soonest), "week") + "." });
            }
            if (s.ExpoInviteOpen)
                list.Add(new HomeStep { Id = "expo", Priority = 45, Screen = ScreenId.Home, Icon = IconKind.Trophy,
                    Text = "The Pocket Expo wants an answer by week 39: a stand, or skip it this year." });

            // the next facility
            string why;
            if (g.CanUpgradeFacility(out why) && s.Facility < Defs.Facilities.Length)
            {
                var next = Defs.Facilities[s.Facility];
                list.Add(new HomeStep { Id = "facility", Priority = 40, Screen = ScreenId.Company, Icon = IconKind.Home, Color = Theme.Lime,
                    Text = "You can move into the " + next.Name + " (" + Game.Money(next.Cost) + "): " + next.Bays + " research bays, room for " + next.StaffCap + ".",
                    Tip = "Upkeep is " + Game.Money(next.WeeklyCost) + " a week. Expo booth launches unlock there." });
            }

            // the best seller is ageing and nothing follows it (one line at most; g.SuccessorDue is a pure query)
            var due = g.SuccessorDue();
            if (due != null)
            {
                int pid = due.Product.Id;
                string name = due.Product.Name;
                bool drafted = due.OnBench != null;
                var band = (Band)Mathf.Clamp(due.Product.Band, 0, 2);
                int clear = g.CooldownEnds(due.Product.Price);
                list.Add(new HomeStep { Id = (drafted ? "successor_draft" : "successor") + pid, Priority = 35, Screen = ScreenId.Bench, Icon = IconKind.Bench,
                    Text = drafted ? due.OnBench.Name + " is on the bench. Finish it."
                         : (due.PastPeak ? "The " + name + " is past its peak." : "The " + name + " has been on sale for " + Plural(due.WeeksOnSale, "week") + ".") + " Start its successor.",
                    Tip = "A second phone in the same band within " + Game.SameBandWeeks + " weeks of the last is marked down."
                        + (clear > s.Week ? " In " + Defs.BandNames[(int)band] + " that ends " + Game.DateString(clear) + "." : " That time is already over for " + Defs.BandNames[(int)band] + "."),
                    Action = sh => SuccessorFlow.Start(pid) });
            }

            if (list.Count == 0)
                list.Add(new HomeStep { Id = "quiet", Priority = 0, Screen = ScreenId.Home, Icon = IconKind.Play, Color = Theme.TextDim,
                    Text = Layout.Touch ? "All quiet. Tap to let the weeks run." : "All quiet. Press 2 or 3 to let the weeks run.", Action = sh => Session.SetSpeed(2) });

            list.Sort((a, b) => b.Priority.CompareTo(a.Priority));
            if (list.Count > max) list.RemoveRange(max, list.Count - max);
            return list;
        }

        internal static void OpenOrder(Shell sh, int productId)
        {
            Session.SelectedProductId = productId;
            if (Flows.OpenOrder != null) Flows.OpenOrder(sh, productId);
            else sh.Show(ScreenId.Products);
        }

        internal static string Plural(int n, string one, string many = null) { return n + " " + (n == 1 ? one : (many ?? one + "s")); }
    }
}
