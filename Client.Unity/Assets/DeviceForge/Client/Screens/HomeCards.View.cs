using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.Tutorial;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// The card column of the Lab (docs/VISUAL.md §3.1): the goal, pictures of what waits for an answer (a card, the Expo,
    /// money trouble), the player's best-selling phone, the other phones, and what is on its way. Each part rebuilds only when
    /// its structure changes; its numbers and bars move in place.
    /// </summary>
    public sealed class HomeCardsView
    {
        private readonly List<HomeCard> _cards = new List<HomeCard>();
        private Game _game;
        private bool _first = true;

        public HomeCardsView(Shell shell)
        {
            _cards.Add(new WaitingCards());
            _cards.Add(new PhoneCard());
            _cards.Add(new OtherPhones());
            _cards.Add(new Timers());
            foreach (var c in _cards) c.Shell = shell;
        }

        public void Mount(VisualElement host)
        {
            var goal = Goals.BuildCard();   // hides and refreshes itself
            _first = true;
            if (HomeScreen.Strip)
            {
                // side by side: the goal over what is on its way, the phone, what waits for an answer, the other phones
                var left = new VisualElement();
                left.style.flexShrink = 0; left.style.flexGrow = 1; left.style.flexBasis = Layout.Wide ? 340 : 260;
                goal.style.marginBottom = Theme.T.Gap;
                left.Add(goal);
                left.Add(_cards[3].Root);
                host.Add(left);
                Side(host, _cards[1].Root, Layout.Wide ? 480 : 350);
                Side(host, _cards[0].Root, -1);   // as wide as its pictures
                Side(host, _cards[2].Root, 3 * (Theme.T.TilePic + 6) + 4);
                _cards[2].Root.style.flexGrow = 0;
                return;
            }
            goal.style.marginBottom = Theme.T.Gap;
            host.Add(goal);
            foreach (var c in _cards) host.Add(c.Root);
        }

        private static void Side(VisualElement host, VisualElement card, float basis)
        {
            card.style.flexGrow = 1; card.style.flexBasis = basis < 0 ? new StyleLength(StyleKeyword.Auto) : basis;
            card.style.marginLeft = Theme.T.Gap;
            host.Add(card);
        }

        public void Refresh(Game g)
        {
            if (g == null) return;
            if (!ReferenceEquals(g, _game))
            {
                _game = g;   // a new or loaded game: no row may hold the old one
                foreach (var c in _cards) c.Reset();
                _first = true;
            }
            int shown = 0;
            foreach (var c in _cards)
            {
                bool rebuilt = c.Refresh(g);
                if (!c.Visible(g)) continue;
                if (_first) Tween.SlideIn(c.Root, 30, 0.34f, 0.05f * shown);
                else if (rebuilt) Tween.FadeIn(c.Root, 0.25f);
                shown++;
            }
            _first = false;
        }

        /// <summary>Replays the entrance (when the Lab is shown again).</summary>
        public void Replay() { _first = true; }
    }

    /// <summary>One part of the column: Fill builds it and registers updaters; Sig says when to rebuild.</summary>
    public abstract class HomeCard
    {
        public Shell Shell;
        public readonly VisualElement Root = new VisualElement();
        protected readonly List<Action<Game>> Up = new List<Action<Game>>();
        private string _sig;

        protected HomeCard() { Root.style.flexShrink = 0; }

        public virtual bool Visible(Game g) { return true; }
        protected abstract string Sig(Game g);
        protected abstract void Fill(VisualElement host, Game g);

        /// <summary>Forces a rebuild on the next refresh.</summary>
        public void Reset() { _sig = null; Root.Clear(); Up.Clear(); }

        /// <summary>Returns true when the part was rebuilt (not on the first build).</summary>
        public bool Refresh(Game g)
        {
            bool vis = Visible(g);
            Root.style.display = vis ? DisplayStyle.Flex : DisplayStyle.None;
            if (!vis) { _sig = null; return false; }
            string sig = Sig(g);
            bool rebuilt = false;
            if (sig != _sig)
            {
                rebuilt = _sig != null;
                _sig = sig;
                Root.Clear();
                Up.Clear();
                Fill(Root, g);
            }
            foreach (var u in Up) u(g);
            return rebuilt;
        }

        protected void Open(int productId)
        {
            Session.SelectedProductId = productId;
            if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, productId); else Shell.Show(ScreenId.Products);
        }
    }

    // ==================================================================== what waits for an answer

    /// <summary>Wide pictures to tap: money trouble, an event card, the Expo invitation. Each with its time left.</summary>
    internal sealed class WaitingCards : HomeCard
    {
        public override bool Visible(Game g) { return g.S.Dilemmas.Count > 0 || g.S.ExpoInviteOpen || g.S.Cash < 0; }

        protected override string Sig(Game g)
        {
            string s = (g.S.Cash < 0 ? g.BelowFloor ? "f" : "o" : "") + (g.S.ExpoInviteOpen ? "e" : "");
            foreach (var d in g.S.Dilemmas) s += "," + d.Id;
            return s;
        }

        protected override void Fill(VisualElement host, Game g)
        {
            if (HomeScreen.Strip) host.style.flexDirection = FlexDirection.Row;
            if (g.S.Cash < 0)
            {
                var c = Scene(host, "home-money", "scenes/ev_moneylow", "In the red", () => Shell.Show(ScreenId.Finance), "icons/cash", gg => Game.Money(gg.S.Cash), gg => gg.BelowFloor);
                Kit.Tip(c, () =>
                {
                    var n = Session.G;
                    return n.BelowFloor
                        ? "You are under the lowest amount the bank allows (" + Game.Money(n.OverdraftFloor) + "). " + HomeCards.Plural(HomeCards.WeeksToRescue(n), "week") + " left to get out of it: sell stock or borrow."
                        : "The bank lends you this for " + (Defs.OverdraftRate * 100).ToString("0") + "% a year, down to " + Game.Money(n.OverdraftFloor) + ". Sell stock or borrow.";
                });
                host.Add(c);
            }
            foreach (var d in g.S.Dilemmas)
            {
                var card = d;
                var def = Cards.Of((DilemmaType)d.Type);
                var c = Scene(host, "home-card", ArtKeys.Choice(def.Picture), def.Title, () => DilemmaModal.Open(Shell, card.Id), "icons/stat_time",
                    gg => HomeCards.Weeks(Math.Max(0, card.Deadline + 1 - gg.S.Week)), gg => card.Deadline <= gg.S.Week);
                Kit.Tip(c, () => card.Text + " Answer by " + Game.DateString(card.Deadline) + ", or this happens by itself: " + DilemmaModal.Unanswered(Session.G, card) + ".");
                host.Add(c);
            }
            if (g.S.ExpoInviteOpen)
            {
                int deadline = ExpoInvite.DeadlineWeek(g);
                var c = Scene(host, "home-expo", "scenes/ev_expo", "Expo " + g.Year, () => ExpoInvite.Open(Shell), "icons/stat_time",
                    gg => HomeCards.Weeks(Math.Max(0, deadline + 1 - gg.S.Week)), gg => deadline <= gg.S.Week);
                Kit.Tip(c, () => "The Pocket Expo wants an answer by " + Game.DateString(deadline) + ": a stand, or none this year.");
                host.Add(c);
            }
        }

        private VisualElement Scene(VisualElement host, string name, string picture, string title, Action open, string key, Func<Game, string> value, Func<Game, bool> urgent)
        {
            var h = Kit.SceneHeader(picture, title, Layout.Compact ? 60 : Layout.Regular ? 130 : 160);   // on a phone the Restock button must stay in view under it
            h.name = name;
            h.style.marginBottom = Theme.T.Gap;
            if (HomeScreen.Strip)
            {
                h.style.height = StyleKeyword.Auto; h.style.marginBottom = 0;
                h.style.flexGrow = 1; h.style.width = Layout.Wide ? 260 : 190; h.style.minWidth = Layout.Wide ? 260 : 190;
                if (host.childCount > 0) h.style.marginLeft = Theme.T.Gap;
            }
            Kit.Border(h, Theme.Amber, 3);
            var strip = h.Q("strip");
            strip.style.flexDirection = FlexDirection.Row;
            strip.style.alignItems = Align.Center;
            strip.style.paddingTop = strip.style.paddingBottom = 2;
            strip.style.paddingLeft = strip.style.paddingRight = 8;
            var tl = strip[0];
            tl.style.fontSize = Theme.T.Fs;
            tl.style.flexGrow = 1; tl.style.flexShrink = 1;
            var pill = new Kit.StatPill(key, "", null, false, 20, Theme.FsSmall);
            strip.Add(pill);
            Up.Add(g => { pill.Set(value(g)); pill.SetColor(urgent(g) ? Theme.Red : Theme.Text); });
            Kit.Click(h, open);
            return h;
        }
    }

    // ==================================================================== the player's phone

    /// <summary>
    /// The best-selling phone: its picture, weekly sales, boxes left, price. Before the first sale: the phone on its way there,
    /// with the one button that comes next.
    /// </summary>
    internal sealed class PhoneCard : HomeCard
    {
        /// <summary>The phone the card is about: the best seller, else the one closest to the shop; null before the first.</summary>
        internal static Product Pick(Game g)
        {
            Product best = null; double most = -1;
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0) continue;
                double v = g.OnSale(p) ? 1000 + g.AvgUnits(p, 4) : p.Stage == (int)ProductStage.Ready ? 100 : p.Stage == (int)ProductStage.Prototyping ? 10 : -1;
                if (v > most) { most = v; best = p; }
            }
            return best;
        }

        protected override string Sig(Game g)
        {
            var p = Pick(g);
            return p == null ? "none" : p.Id + ":" + p.Name + ":" + p.Stage + ":" + g.OnSale(p) + ":" + p.LaunchCommitted + ":" + (p.Batches.Count > 0) + ":" + (p.Stock > 0) + ":" + Low(g, p) + ":" + p.Price + ":" + g.S.CompanyName + ":" + g.S.CompanyColor;   // the picture carries the name and colour
        }

        /// <summary>0 fine, 1 time to order, 2 it will run out before new boxes arrive.</summary>
        private static int Low(Game g, Product p)
        {
            if (!g.OnSale(p) || p.Batches.Count > 0 || p.Stage != (int)ProductStage.OnSale) return 0;
            if (p.Stock <= 0) return 2;
            if (p.Weekly.Count == 0) return 0;
            double wos = g.WeeksOfStock(p);
            int lead = g.LeadTime(10000, false);
            return wos < lead ? 2 : wos < lead + 2 ? 1 : 0;
        }

        protected override void Fill(VisualElement host, Game g)
        {
            var t = Theme.T;
            var card = Kit.Card(Layout.Compact ? 8 : 12);
            card.name = "home-phone";
            card.style.marginBottom = HomeScreen.Strip ? 0 : t.Gap;
            if (HomeScreen.Strip) { card.style.flexGrow = 1; card.style.justifyContent = Justify.Center; }
            host.Add(card);
            var p = Pick(g);
            if (p == null)
            {
                card.style.alignItems = Align.Center;
                var pic = Kit.Pic("parts/phone_unfinished", Layout.Compact || HomeScreen.Strip ? 120 : 180);
                Kit.Bob(pic);
                card.Add(pic);
                var b = Kit.ActionButton("Finish it", "icons/nav_bench", () => Shell.Show(ScreenId.Bench), Kit.BtnKind.Primary);
                b.name = "home-start";
                b.style.alignSelf = Align.Stretch;
                b.style.marginTop = t.GapS;
                card.Add(b);
                return;
            }
            int id = p.Id;
            bool sale = g.OnSale(p);
            float ph = Layout.Compact ? 84 : Layout.Regular ? 150 : 180;
            var top = Kit.Row(0);
            top.name = "home-phone-open";
            top.style.minHeight = t.MinTarget;
            // the phone on a bright tile: a dark phone would vanish on the dark card
            float pw = Mathf.Round(ph * 0.72f);
            var tile = new VisualElement { pickingMode = PickingMode.Ignore };
            tile.style.width = pw; tile.style.height = ph;
            tile.style.flexShrink = 0;
            tile.style.marginRight = Layout.Compact ? 10 : 16;
            tile.style.overflow = Overflow.Hidden;
            Kit.Radius(tile, 14);
            Kit.PaintGradient(tile, Theme.Hex(0xFF9F5A), Theme.Hex(0xC4487A));
            var thumb = ProductThumb.Make(p.Design, ph, ph);
            thumb.style.position = Position.Absolute;
            thumb.style.left = (pw - ph) / 2; thumb.style.top = 0;
            tile.Add(thumb);
            top.Add(tile);
            var col = new VisualElement { pickingMode = PickingMode.Ignore };
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            var name = Kit.Display(p.Name, Layout.Compact ? Theme.Fs : Theme.FsBig, Theme.Text, true);
            name.pickingMode = PickingMode.Ignore;
            name.AddToClassList("df-ellipsis");
            name.style.whiteSpace = WhiteSpace.NoWrap; name.style.overflow = Overflow.Hidden; name.style.textOverflow = TextOverflow.Ellipsis;
            col.Add(name);
            var pills = Kit.Row(0);
            pills.pickingMode = PickingMode.Ignore;
            pills.style.flexWrap = Wrap.Wrap;
            col.Add(pills);
            top.Add(col);
            card.Add(top);
            if (HomeScreen.Strip)
            {
                // a wide card: the picture on the left, everything else beside it
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                top.style.flexShrink = 0;
                var side = new VisualElement();
                side.style.flexGrow = 1; side.style.flexShrink = 1; side.style.flexBasis = 0; side.style.minWidth = 0;
                side.Add(col);
                card.Add(side);
                card = side;
            }
            Kit.Click(top, () => Open(id));
            Func<string, string, Kit.StatPill> pill = (key, v) =>
            {
                var s = new Kit.StatPill(key, v) { pickingMode = PickingMode.Ignore };
                s.style.marginRight = 10; s.style.marginTop = 2;
                pills.Add(s);
                return s;
            };
            if (sale) FillOnSale(card, top, pill, g, p);
            else FillOnItsWay(card, top, g, p);
        }

        private void FillOnSale(VisualElement card, VisualElement top, Func<string, string, Kit.StatPill> pill, Game g, Product p)
        {
            var t = Theme.T;
            int id = p.Id;
            Kit.Tip(top, () => Tip(Session.G, p));
            var units = pill("icons/stat_sales", "0");
            pill("icons/stat_price", Game.Money(p.Price));
            if (p.Review != null) pill("icons/star", p.Review.R.ToString("0.0"));
            int shown = -1;
            Up.Add(gg =>
            {
                int last = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                if (last == shown) return;
                if (shown < 0) units.Set(Game.Units(last) + "/wk");
                else { Tween.Count(units.Value, shown, last, v => Game.Units(Math.Round(v)) + "/wk", units.Value); units.Bump(); }
                shown = last;
            });

            // the boxes: how many weeks they last, and a van when more are coming
            var stock = Kit.Well(6);
            stock.name = "home-stock";
            stock.style.flexDirection = FlexDirection.Row;
            stock.style.alignItems = Align.Center;
            stock.style.marginTop = t.GapS;
            stock.style.minHeight = t.MinTarget;
            var bar = new Kit.PicProgress("icons/stat_stock", Theme.Lime, " ") { pickingMode = PickingMode.Ignore };
            bar.style.flexGrow = 1; bar.style.flexShrink = 1;
            stock.Add(bar);
            var van = new Kit.StatPill("icons/stat_delivery", "", null, false, t.StatPic, Theme.FsSmall) { pickingMode = PickingMode.Ignore };
            van.style.marginLeft = 8;
            stock.Add(van);
            Kit.Tip(stock, () => StockTip(Session.G, p));
            Kit.Click(stock, () => Open(id));
            card.Add(stock);
            Up.Add(gg =>
            {
                double wos = gg.WeeksOfStock(p);
                bool known = p.Weekly.Count > 0 && wos < 90;
                int low = p.Stock <= 0 ? 2 : Low(gg, p);
                bar.SetColor(low == 2 ? Theme.Red : low == 1 ? Theme.Warn : Theme.Lime);
                bar.Set(p.Stock <= 0 ? 0 : known ? (float)(wos / 12) : 1, p.Stock <= 0 ? "0" : known ? wos.ToString("0") + " wk" : Game.Units(p.Stock));
                bar.Picture.Key = p.Stock <= 0 ? "icons/state_soldout" : "icons/stat_stock";
                int next = Next(p);
                van.style.display = next < int.MaxValue ? DisplayStyle.Flex : DisplayStyle.None;
                if (next < int.MaxValue) van.Set(HomeCards.Weeks(Math.Max(0, next - gg.S.Week)));
            });

            bool selling = p.Stage == (int)ProductStage.OnSale;   // a phone being sold off gets no new boxes
            var act = selling
                ? Kit.ActionButton("Restock", "icons/act_restock", () => HomeCards.OpenOrder(Shell, id), Low(g, p) > 0 ? Kit.BtnKind.Primary : Kit.BtnKind.Normal)
                : Kit.ActionButton("Open", "icons/nav_products", () => Open(id));
            act.name = selling ? "home-restock" : "home-open";
            act.style.marginTop = t.GapS + 2;
            card.Add(act);
        }

        private void FillOnItsWay(VisualElement card, VisualElement top, Game g, Product p)
        {
            var t = Theme.T;
            int id = p.Id;
            Kit.Tip(top, () => Status(Session.G, p));
            bool coming = p.Batches.Count > 0;
            if (p.Stage == (int)ProductStage.Prototyping || coming)
            {
                var prog = Kit.Well(6);
                prog.style.marginTop = t.GapS;
                var way = new Kit.PicProgress(p.Stage == (int)ProductStage.Prototyping ? "icons/nav_bench" : "icons/stat_delivery", Theme.Amber, " ");
                prog.Add(way);
                card.Add(prog);
                Up.Add(gg =>
                {
                    int to = p.ReadyWeek, from = p.CreatedWeek;
                    if (p.Stage != (int)ProductStage.Prototyping)
                    {
                        to = Next(p);
                        if (to == int.MaxValue) return;
                        from = to;
                        foreach (var b in p.Batches) if (b.ArrivalWeek == to) from = b.OrderWeek;
                    }
                    int left = Math.Max(0, to - gg.S.Week);
                    way.Set(1 - (float)left / Math.Max(1, to - from), HomeCards.Weeks(left));
                });
            }
            Button act = null;
            if (p.Stage == (int)ProductStage.Ready && !p.LaunchCommitted)
                act = Kit.ActionButton("Launch", "icons/nav_products", () => { if (Flows.OpenLaunch != null) Flows.OpenLaunch(Shell, id); else Open(id); }, Kit.BtnKind.Primary);
            else if (!coming && p.Stock <= 0)
                act = Kit.ActionButton("Order boxes", "icons/stat_delivery", () => HomeCards.OpenOrder(Shell, id), Kit.BtnKind.Primary);
            if (act == null) return;
            act.name = "home-next";
            act.style.marginTop = t.GapS + 2;
            card.Add(act);
        }

        private static int Next(Product p)
        {
            int next = int.MaxValue;
            foreach (var b in p.Batches) next = Math.Min(next, b.ArrivalWeek);
            return next;
        }

        private static string Status(Game g, Product p)
        {
            if (p.Stage == (int)ProductStage.Prototyping) return "The " + p.Name + " is being built. It is ready " + Game.DateString(p.ReadyWeek) + ".";
            int next = Next(p);
            return next == int.MaxValue ? "The " + p.Name + " is ready. It needs boxes and a launch before it can be sold."
                : "The " + p.Name + (p.LaunchCommitted ? " goes on sale when its boxes land, " : " waits for its launch. Boxes land ") + Game.DateString(next) + ".";
        }

        private static string Tip(Game g, Product p)
        {
            string t = p.Name + ": " + Game.Units(p.Units) + " sold for " + Game.Money(p.Revenue) + " in all, " + Game.Units(g.AvgUnits(p, 4)) + " a week lately.";
            if (p.PeakWeek >= 0) t += " Best week " + Game.Units(p.PeakUnits) + ".";
            t += " Each one costs " + Game.Money(p.UnitCost) + "; after the shop's cut you keep about " + Game.Money(p.Price * (1 - Defs.ChannelCut) - p.UnitCost) + ".";
            if (p.Review != null) t += " Scored " + p.Review.R.ToString("0.0") + " at launch, worth " + p.Reff.ToString("0.0") + " today.";
            return t;
        }

        private static string StockTip(Game g, Product p)
        {
            double wos = g.WeeksOfStock(p);
            string t = Game.Units(p.Stock) + " boxes left";
            if (p.Weekly.Count > 0 && wos < 90) t += ", about " + wos.ToString("0.0") + " weeks of sales";
            t += ". New boxes take about " + HomeCards.Plural(g.LeadTime(10000, false), "week") + ".";
            foreach (var b in p.Batches) t += " " + Game.Units(b.Units) + " arrive " + Game.DateString(b.ArrivalWeek) + ".";
            if (p.BulkReserved > 0) t += " " + Game.Units(p.BulkReserved) + " are promised to a buyer.";
            return t;
        }
    }

    /// <summary>The other phones on sale or on their way: small pictures that open them.</summary>
    internal sealed class OtherPhones : HomeCard
    {
        private static List<Product> Rest(Game g)
        {
            var first = PhoneCard.Pick(g);
            var l = new List<Product>();
            foreach (var p in g.S.Products) if (p.Owner < 0 && p != first && p.Stage != (int)ProductStage.Discontinued) l.Add(p);
            l.Reverse();   // the newest first
            if (l.Count > 6) l.RemoveRange(6, l.Count - 6);
            return l;
        }

        private static bool SoldOut(Product p) { return p.Stage == (int)ProductStage.OnSale && p.Stock <= 0; }

        public override bool Visible(Game g) { return Rest(g).Count > 0; }
        protected override string Sig(Game g) { string s = g.S.CompanyName + ":" + g.S.CompanyColor + ":"; foreach (var p in Rest(g)) s += p.Id + (SoldOut(p) ? "!" : "") + ","; return s; }

        protected override void Fill(VisualElement host, Game g)
        {
            var row = Kit.Row(0);
            row.style.flexWrap = Wrap.Wrap;
            row.style.marginBottom = Theme.T.Gap - 4;
            foreach (var p in Rest(g))
            {
                var q = p;
                float s = Theme.T.TilePic;
                var b = new VisualElement { name = "home-other-" + p.Id };
                b.style.width = b.style.height = s;
                b.style.marginRight = 6; b.style.marginBottom = 4;
                b.style.backgroundColor = Theme.W.Card;
                Kit.Radius(b, 12);
                b.Add(ProductThumb.Make(p.Design, s, s));
                if (SoldOut(p))
                {
                    var w = Kit.Pic("icons/state_soldout", 22);
                    w.style.position = Position.Absolute; w.style.right = 0; w.style.bottom = 0;
                    b.Add(w);
                }
                Kit.Click(b, () => Open(q.Id));
                Kit.Tip(b, () => q.Name + (Session.G.OnSale(q) ? ": " + Game.Units(q.Weekly.Count > 0 ? q.Weekly[q.Weekly.Count - 1] : 0) + " sold last week at " + Game.Money(q.Price) + ", " + Game.Units(q.Stock) + " boxes left." : "."));
                row.Add(b);
            }
            host.Add(row);
        }
    }

    // ==================================================================== what is on its way

    /// <summary>Picture and weeks: boxes on the road, phones being built, research running, orders to deliver.</summary>
    internal sealed class Timers : HomeCard
    {
        private struct Item { public string Key, Picture; public int Left; public string Tip; public Action<Shell> Open; }

        private static List<Item> Items(Game g)
        {
            var l = new List<Item>();
            var s = g.S;
            var main = PhoneCard.Pick(g);
            foreach (var p in s.Products)
            {
                if (p.Owner >= 0 || p == main) continue;   // the main phone's own card shows them
                int pid = p.Id;
                Action<Shell> open = sh => { Session.SelectedProductId = pid; sh.Show(ScreenId.Products); };
                if (p.Stage == (int)ProductStage.Prototyping)
                    l.Add(new Item { Key = "p" + pid, Picture = "icons/nav_bench", Left = p.ReadyWeek - s.Week, Tip = "The " + p.Name + " is ready " + Game.DateString(p.ReadyWeek) + ".", Open = open });
                foreach (var b in p.Batches)
                    l.Add(new Item { Key = "b" + pid + "_" + b.ArrivalWeek + "_" + b.Units, Picture = "icons/stat_delivery", Left = b.ArrivalWeek - s.Week,
                        Tip = Game.Units(b.Units) + " " + p.Name + " arrive " + Game.DateString(b.ArrivalWeek) + ". " + Game.Money(b.Remaining) + " is due then.", Open = open });
            }
            foreach (var pr in s.Tech.Projects)
            {
                var gen = Lines.Gen((LineId)pr.Line, pr.Gen);
                if (gen == null) continue;
                var line = (LineId)pr.Line;
                string who = "";
                foreach (int id in pr.People) { var p = g.PersonById(id); if (p != null) who += (who.Length > 0 ? ", " : "") + (p.Id == 0 ? "You" : Game.FirstName(p)); }
                l.Add(new Item { Key = "r" + pr.Id, Picture = gen.Picture, Left = pr.People.Count == 0 ? 99 : g.WeeksLeft(pr),
                    Tip = gen.Name + ": " + gen.Number + (gen.News.Length > 0 ? ", " + gen.News : "") + ". " + (who.Length > 0 ? "In work: " + who + "." : "It waits for somebody."), Open = sh => Lab.LabLinks.Line(sh, line) });
            }
            foreach (var p in g.Team())
            {
                if (p.Job != (int)Job.Course) continue;
                int id = p.Id;
                l.Add(new Item { Key = "c" + id, Picture = "icons/job_course", Left = g.HeldWeeks(p), Tip = Game.FirstName(p) + " is at school: " + Defs.SkillNames[Mathf.Clamp(p.CourseSkill, 0, 2)] + ".", Open = sh => Lab.LabLinks.Person(sh, id) });
            }
            foreach (var o in s.Offers)
            {
                if (!o.Accepted) continue;
                int oid = o.Id;
                l.Add(new Item { Key = "o" + oid, Picture = ArtKeys.Counterparty(o.Counterparty), Left = o.DeliverBy - s.Week,
                    Tip = o.Counterparty + " waits for " + Game.Units(o.Units) + " phones, by " + Game.DateString(o.DeliverBy) + ".", Open = sh => OffersScreen.Focus(sh, oid) });
            }
            l.Sort((a, b) => a.Left.CompareTo(b.Left));
            if (l.Count > 4) l.RemoveRange(4, l.Count - 4);
            return l;
        }

        public override bool Visible(Game g) { return Items(g).Count > 0; }
        protected override string Sig(Game g) { string s = ""; foreach (var i in Items(g)) s += i.Key + ","; return s; }

        protected override void Fill(VisualElement host, Game g)
        {
            var row = Kit.Row(0);
            row.name = "home-timers";
            row.style.flexWrap = Wrap.Wrap;
            foreach (var item in Items(g))
            {
                var it = item;
                var c = new Kit.StatPill(it.Picture, "", null, true, 28, Theme.FsSmall);
                c.name = "timer-" + it.Key;
                c.style.minHeight = Theme.T.MinTarget;
                c.style.marginRight = 6; c.style.marginBottom = 6;
                Kit.Radius(c, 12);
                Kit.Tip(c, () => { foreach (var n in Items(Session.G)) if (n.Key == it.Key) return n.Tip; return it.Tip; });
                Kit.Click(c, () => it.Open(Shell));
                row.Add(c);
                Up.Add(gg => { foreach (var n in Items(gg)) if (n.Key == it.Key) c.Set(n.Left >= 99 ? "?" : HomeCards.Weeks(Math.Max(0, n.Left))); });
            }
            host.Add(row);
        }
    }
}
