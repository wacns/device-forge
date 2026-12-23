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
        public string Picture = "icons/state_warn";   // what it is about, for the bubble in the room
        public string Short = "";             // one or two words under the bubble
        public bool Urgent;                   // a warning sign on the bubble
    }

    public static partial class HomeCards
    {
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
                int left = WeeksToRescue(g);
                list.Add(new HomeStep { Id = "floor", Picture = "icons/nav_money", Short = "Help!", Urgent = true, Priority = 100, Screen = ScreenId.Finance, Icon = IconKind.Warn, Color = Theme.Red,
                    Text = "Cash is below the overdraft floor (" + Game.Money(g.OverdraftFloor) + "). " + Plural(left, "week") + " before the creditors take the lab.",
                    Tip = "Raise cash: cut a price to clear stock, take a loan or an investor's offer, or pause research. Burn is about " + Game.Money(s.ExpenseAvg) + " a week." });
            }
            else if (s.Cash < 0)
            {
                list.Add(new HomeStep { Id = "overdraft", Picture = "icons/nav_money", Short = "In the red", Urgent = true, Priority = 70, Screen = ScreenId.Finance, Icon = IconKind.Cash, Color = Theme.Warn,
                    Text = "You are in overdraft: " + (Defs.OverdraftRate * 100).ToString("0") + "% a year on " + Game.Money(-s.Cash) + ".",
                    Tip = "The floor is " + Game.Money(g.OverdraftFloor) + ". Eight weeks below it and the company is bankrupt." });
            }

            if (g.MiniPickDue)
            {
                list.Add(new HomeStep { Id = "minipick", Picture = "research/assembly_t2", Short = "Shrink", Priority = 80, Screen = ScreenId.Research, Icon = IconKind.Research, Color = Theme.Teal,
                    Text = "The new body has room to spare: pick one part to make smaller.",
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
                        list.Add(new HomeStep { Id = "order" + pid, Picture = "icons/stat_delivery", Short = "Order", Priority = 60, Screen = ScreenId.Products, Icon = IconKind.Products,
                            Text = "Order a first batch of the " + p.Name + " now: it takes about " + Plural(g.LeadTime(10000, false), "week") + " to arrive.",
                            Tip = "The " + p.Name + " powers on in " + Plural(left, "week") + ". Ordering now means stock lands close to then. 30% is paid now, 70% on delivery.",
                            Action = sh => OpenOrder(sh, pid) });
                }
                else if (p.Stage == (int)ProductStage.Ready)
                {
                    if (!p.LaunchCommitted)
                        list.Add(new HomeStep { Id = "launch" + pid, Picture = "icons/state_new", Short = "Launch", Priority = 75, Screen = ScreenId.Products, Icon = IconKind.Play, Color = Theme.Lime,
                            Text = "The " + p.Name + " powers on. Set its price and commit the launch.",
                            Tip = "It goes on sale the week its first batch lands.",
                            Action = sh => { if (Flows.OpenLaunch != null) Flows.OpenLaunch(sh, pid); else { Session.SelectedProductId = pid; sh.Show(ScreenId.Products); } } });
                    if (!incoming && p.Stock <= 0)
                        list.Add(new HomeStep { Id = "nobatch" + pid, Picture = "icons/stat_delivery", Short = "Order", Urgent = true, Priority = 72, Screen = ScreenId.Products, Icon = IconKind.Products,
                            Text = "The " + p.Name + " has no batch on order: it cannot go on sale without stock.",
                            Action = sh => OpenOrder(sh, pid) });
                    else if (p.LaunchCommitted && incoming && p.Stock <= 0)
                        list.Add(new HomeStep { Id = "waiting" + pid, Picture = "icons/stat_delivery", Priority = 20, Screen = ScreenId.Products, Icon = IconKind.Products, Color = Theme.TextDim,
                            Text = "The " + p.Name + " launches when its batch lands in " + Plural(Math.Max(0, nextArrival - s.Week), "week") + "." });
                }
                else if (g.OnSale(p) && p.Stage == (int)ProductStage.OnSale && p.Weekly.Count > 0)
                {
                    double wos = g.WeeksOfStock(p);
                    int lead = g.LeadTime(10000, false);
                    if (!incoming && wos < lead + 2)
                        list.Add(new HomeStep { Id = "restock" + pid + (wos < lead ? "!" : ""), Picture = "icons/act_restock", Short = "Restock", Urgent = wos < lead, Priority = wos < lead ? 85 : 65, Screen = ScreenId.Products, Icon = IconKind.Warn, Color = wos < lead ? Theme.Red : Theme.Warn,
                            Text = "The " + p.Name + " has about " + Plural((int)Math.Floor(wos), "week") + " of stock left and a restock takes " + Plural(lead, "week") + ". Reorder now.",
                            Tip = Game.Units(p.Stock) + " units on hand, selling about " + Game.Units(g.AvgUnits(p, 4)) + " a week. Running dry costs sales and shelf appeal.",
                            Action = sh => OpenOrder(sh, pid) });
                }
            }
            if (!anyPlayerProduct)
            {
                list.Add(new HomeStep { Id = "bench", Picture = "parts/phone_unfinished", Short = "Finish it", Priority = 90, Screen = ScreenId.Bench, Icon = IconKind.Bench,
                    Text = "Open the Bench: the Pip 1 sketch is waiting. Clear any red issues, then start its prototype.",
                    Tip = "Prototyping pays for tooling now and takes a few weeks. Then you price it, order a batch and launch." });
            }

            // the points: something to invent while nobody does, else the best thing they buy today
            var idea = Affordable(g);
            if (idea != null)
                list.Add(new HomeStep { Id = "idea" + idea.Key, Picture = idea.Picture, Short = idea.Big ? "Invent!" : "Upgrade", Priority = idea.Big ? 55 : 42, Screen = ScreenId.Research, Icon = IconKind.Research, Color = Theme.Teal,
                    Text = (idea.Big ? "You can start a breakthrough: " : "Your points buy ") + idea.Title + ".",
                    Action = sh => { if (idea.Extra >= 0) Lab.LabLinks.Extras(sh); else Lab.LabLinks.Line(sh, idea.Line); } });

            // shops lose patience with a phone
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0) continue;
                int drop = g.DropWeek(p.Id);
                if (drop < 0) continue;
                int pid = p.Id;
                list.Add(new HomeStep { Id = "drop" + pid, Picture = "icons/state_soldout", Short = "Last weeks", Priority = 52, Screen = ScreenId.Products, Icon = IconKind.Warn, Color = Theme.Warn,
                    Text = "Shops stop selling the " + p.Name + " in " + Plural(Math.Max(0, drop - s.Week), "week") + ". Make it cheaper, or follow it with a better one.",
                    Action = sh => { Session.SelectedProductId = pid; if (Flows.OpenProduct != null) Flows.OpenProduct(sh, pid); else sh.Show(ScreenId.Products); } });
            }

            // people at the door, and a desk for one of them
            string whyNot;
            var door = g.AtTheDoor();
            if (door.Count > 0 && g.CanHire(out whyNot))
                list.Add(new HomeStep { Id = "door" + door[0].Id, Picture = door[0].Face, Short = door.Count == 1 ? "Knock!" : door.Count + " people", Priority = 38, Screen = ScreenId.Company, Icon = IconKind.Company, Color = Theme.Lime,
                    Text = Plural(door.Count, "person", "people") + " would like to work with you.",
                    Action = Lab.LabLinks.Door });

            // offers and the Expo
            int offers = g.OpenOffers();
            if (offers > 0)
            {
                int soonest = int.MaxValue;
                string caller = "";
                foreach (var o in s.Offers) if (!o.Accepted && o.Deadline - s.Week < soonest) { soonest = o.Deadline - s.Week; caller = o.Counterparty; }
                list.Add(new HomeStep { Id = "offers" + offers + (soonest <= 1 ? "!" : ""), Picture = ArtKeys.Counterparty(caller), Short = "Deal", Urgent = soonest <= 1, Priority = soonest <= 1 ? 68 : 50, Screen = ScreenId.Offers, Icon = IconKind.Offers,
                    Text = Plural(offers, "offer") + " waiting; the first ends in " + Plural(Math.Max(0, soonest), "week") + "." });
            }
            if (s.ExpoInviteOpen)
                list.Add(new HomeStep { Id = "expo", Picture = "icons/trophy_device", Short = "Expo", Priority = 45, Screen = ScreenId.Home, Icon = IconKind.Trophy,
                    Text = "The Pocket Expo wants an answer by week 39: a stand, or skip it this year." });

            // the next facility
            string why;
            if (g.CanUpgradeFacility(out why) && s.Facility < Defs.Facilities.Length)
            {
                var next = Defs.Facilities[s.Facility];
                list.Add(new HomeStep { Id = "facility", Picture = ArtKeys.Facility(next.Tier), Short = "Move house", Priority = 40, Screen = ScreenId.Company, Icon = IconKind.Home, Color = Theme.Lime,
                    Text = "You can move into the " + next.Name + " (" + Game.Money(next.Cost) + "): " + next.People + " desks, " + Plural(next.Projects, "breakthrough") + " at once.",
                    Tip = "It costs " + Game.Money(next.WeeklyCost) + " a week. More helpers there make every idea worth more.", Action = Lab.LabLinks.Building });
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
                list.Add(new HomeStep { Id = (drafted ? "successor_draft" : "successor") + pid, Picture = "parts/preset_everyday", Short = drafted ? "Finish it" : "Next phone", Priority = 35, Screen = ScreenId.Bench, Icon = IconKind.Bench,
                    Text = drafted ? due.OnBench.Name + " is on the bench. Finish it."
                         : (due.PastPeak ? "The " + name + " is past its peak." : "The " + name + " has been on sale for " + Plural(due.WeeksOnSale, "week") + ".") + " Start its successor.",
                    Tip = "A second phone in the same band within " + Game.SameBandWeeks + " weeks of the last is marked down."
                        + (clear > s.Week ? " In " + Defs.BandNames[(int)band] + " that ends " + Game.DateString(clear) + "." : " That time is already over for " + Defs.BandNames[(int)band] + "."),
                    Action = sh => SuccessorFlow.Start(pid) });
            }

            if (list.Count == 0)
                list.Add(new HomeStep { Id = "quiet", Picture = "icons/state_ok", Priority = 0, Screen = ScreenId.Home, Icon = IconKind.Play, Color = Theme.TextDim,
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

        /// <summary>Weeks until the creditors close a company that stays below the lowest allowed cash.</summary>
        public static int WeeksToRescue(Game g)
        {
            int start = g.S.InsolvencyStart >= 0 ? g.S.InsolvencyStart : g.S.Week;
            return Math.Max(0, Defs.InsolvencyWeeks - (g.S.Week - start));
        }

        private static Game _ideaOf;
        private static string _ideaSig;
        private static Upgrade _idea;

        /// <summary>
        /// What to buy with the points now, or null: a breakthrough while a place for one is free, else a small upgrade. Worked
        /// out again only when the week, the points or the work changed, because it evaluates the whole board.
        /// </summary>
        private static Upgrade Affordable(Game g)
        {
            string sig = g.S.Week + "|" + g.Rp.ToString("0.0") + "|" + g.S.Tech.Projects.Count + "|" + g.S.Designs.Count + "|" + (int)(g.S.Cash / 1000);
            if (ReferenceEquals(g, _ideaOf) && sig == _ideaSig) return _idea;
            _ideaOf = g; _ideaSig = sig; _idea = null;
            var all = g.ExtraOffers(null);
            foreach (var line in (LineId[])Enum.GetValues(typeof(LineId))) all.AddRange(g.Upgrades(line, null));
            foreach (var u in all)
                if (u.CanBuy && (_idea == null || u.Big && !_idea.Big || u.Big == _idea.Big && u.Rp < _idea.Rp)) _idea = u;
            return _idea;
        }

        internal static string Weeks(int n) { return n + " wk"; }

        internal static string Plural(int n, string one, string many = null) { return n + " " + (n == 1 ? one : (many ?? one + "s")); }
    }
}
