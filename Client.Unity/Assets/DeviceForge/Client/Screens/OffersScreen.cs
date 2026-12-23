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
    /// Deals (docs/VISUAL.md §3.6): a table with the caller on one side and what they want as a picture sum on the other.
    /// Patience is five hearts, the deadline a burning fuse. The strip on top holds everybody who waits: callers, orders to
    /// deliver, event cards and the Expo. Numbers and rules are behind the "?".
    /// </summary>
    public sealed class OffersScreen : Instrument
    {
        public override string Title { get { return "Deals"; } }

        private static int _sel = -1;
        private readonly Dictionary<int, double> _ask = new Dictionary<int, double>();
        private VisualElement _root, _strip, _table, _people, _card;
        private string _stripSig, _sig, _peopleSig;
        private int _shown = int.MinValue;
        private bool _asking;               // the "ask for more" panel is open
        private bool _countered;            // play the "they countered" motion after the next rebuild
        private float _stampUntil;
        private bool _narrow;               // the floor phone: no words on the "no thanks" button

        // live parts of the open offer
        private FusePill _fuse;
        private Hearts _hearts;
        private Kit.StatPill _sumPrice, _sumTotal, _keep;
        private Label _warn;
        private Button _send;

        /// <summary>Opens the deals with an offer selected.</summary>
        public static void Focus(Shell shell, int offerId)
        {
            _sel = offerId;
            shell.Show(ScreenId.Offers);
        }

        /// <summary>Open offers, waiting cards and an open Expo invitation: the rail badge.</summary>
        public static int Waiting(Game g)
        {
            if (g == null) return 0;
            return g.OpenOffers() + g.S.Dilemmas.Count + (g.S.ExpoInviteOpen ? 1 : 0);
        }

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.OfferNew] = (sh, e) =>
            {
                var o = Session.G != null ? Session.G.OfferById(e.Id) : null;
                sh.Toast(o != null ? o.Counterparty + " is calling" : "The phone rings", Theme.Amber, o != null ? ArtKeys.Counterparty(o.Counterparty) : "icons/nav_deals", () => Focus(sh, e.Id));
            };
            Session.OnChanged += () => { if (Session.G != null) shell.SetBadge(ScreenId.Offers, Waiting(Session.G)); };
        }

        // ---------------------------------------------------------------- frame

        private bool Tight { get { return Shell.ContentSize.x < 620; } }

        public override void Build(VisualElement root)
        {
            _root = root;
            _sig = _stripSig = _peopleSig = null;
            _shown = int.MinValue;
            _narrow = Tight;
            var t = Theme.T;
            root.style.flexDirection = FlexDirection.Column;

            var top = Kit.Row(0);
            top.style.flexShrink = 0;
            top.style.marginBottom = t.Gap;
            top.style.minHeight = 52;
            var scroll = new ScrollView(ScrollViewMode.Horizontal) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, verticalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.flexGrow = 1; scroll.style.flexShrink = 1;
            _strip = scroll.contentContainer;
            _strip.style.flexDirection = FlexDirection.Row;
            _strip.style.alignItems = Align.Center;
            top.Add(scroll);
            if (Layout.Compact)
            {
                var p = Kit.PicButton("icons/stat_buyers", "People", OpenPeople);
                p.name = "deals-people";
                p.style.marginLeft = 6;
                top.Add(p);
            }
            var why = Kit.Why(OpenRules);
            why.name = "deals-why";
            Kit.Tip(why, () => "How deals work");
            top.Add(why);
            root.Add(top);

            var body = Kit.Row(0, Align.Stretch);
            body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.minHeight = 0;
            root.Add(body);
            var page = Kit.Scroll();
            page.style.flexGrow = 1; page.style.flexShrink = 1; page.style.flexBasis = 0; page.style.minWidth = 0; page.style.minHeight = 0;
            _table = page.contentContainer;
            _table.style.flexGrow = 1;
            if (!Layout.Compact) _table.style.justifyContent = Justify.Center;   // the table is lower than the screen
            body.Add(page);
            _people = null;
            if (!Layout.Compact)
            {
                var side = Kit.Scroll();
                side.style.width = Layout.Wide ? 340 : 270;
                side.style.flexGrow = 0; side.style.flexShrink = 0;
                side.style.marginLeft = t.Gap;
                _people = side.contentContainer;
                body.Add(side);
            }
        }

        public override void OnLayout()
        {
            if (_root == null || Tight == _narrow) return;
            _root.Clear();
            Build(_root);
            Refresh();
        }

        public override void OnShow() { _shown = int.MinValue; _sig = null; _asking = false; }

        public override bool OnBack()
        {
            if (!_asking) return false;
            SetAsking(false);
            return true;
        }

        public override void Refresh()
        {
            if (G == null || _table == null) return;
            if (G.OfferById(_sel) == null)
            {
                _sel = -1;
                foreach (var o in G.S.Offers) if (_sel < 0 || !o.Accepted && G.OfferById(_sel).Accepted) _sel = o.Id;
            }
            RefreshStrip();
            RefreshTable();
            RefreshPeople();
        }

        // ---------------------------------------------------------------- who is waiting

        private void RefreshStrip()
        {
            string sig = _sel + "|" + G.S.Week + "|" + (G.S.ExpoInviteOpen ? "e" : "") + "|";
            foreach (var o in G.S.Offers) sig += o.Id + (o.Accepted ? "a" : "o") + ",";
            foreach (var d in G.S.Dilemmas) sig += "d" + d.Id;
            if (sig == _stripSig) return;
            _stripSig = sig;
            _strip.Clear();
            foreach (var o in G.S.Offers)
            {
                int id = o.Id;
                var c = Chip(Kit.Portrait(ArtKeys.Counterparty(o.Counterparty), 40, null, o.Accepted ? "icons/stat_delivery" : null), o.Accepted ? o.DeliverBy : o.Deadline, () => Select(id), o.Id == _sel);
                c.name = "deal-chip-" + id;
                Kit.Tip(c, () => o.Counterparty + (o.Accepted ? ": waits for " + Game.Units(o.Units) + " phones, by " : ": answer by ") + Game.DateString(o.Accepted ? o.DeliverBy : o.Deadline) + ".");
            }
            foreach (var d in G.S.Dilemmas)
            {
                int id = d.Id;
                var def = Cards.Of((DilemmaType)d.Type);
                var c = Chip(Round(ArtKeys.Choice(def.Picture)), d.Deadline, () => DilemmaModal.Open(Shell, id), false);
                c.name = "deal-card-" + id;
                Kit.Tip(c, () => def.Title);
            }
            if (G.S.ExpoInviteOpen)
            {
                var c = Chip(Round("scenes/ev_expo"), ExpoInvite.DeadlineWeek(G), () => ExpoInvite.Open(Shell), false);
                c.name = "deal-expo";
                Kit.Tip(c, () => "The Pocket Expo invites you");
            }
        }

        private static VisualElement Round(string scene)
        {
            var p = Kit.Pic(scene, 40, 40, PictureFit.Cover);
            Kit.Radius(p, 20);
            return p;
        }

        private VisualElement Chip(VisualElement pic, int deadline, Action open, bool selected)
        {
            var c = Kit.Row(0);
            c.style.flexShrink = 0;
            c.style.height = 50;
            c.style.paddingLeft = 5; c.style.paddingRight = 12;
            c.style.marginRight = 8;
            c.style.backgroundColor = selected ? Theme.W.CardLight : Theme.W.Card;
            Kit.Radius(c, 25);
            Kit.Border(c, selected ? Theme.Amber : Theme.W.Card, 3);
            c.Add(pic);
            int left = Math.Max(0, DealText.WeeksLeft(deadline, G.S.Week));
            var l = Kit.Display(left + " wk", Theme.FsSmall, Theme.Text, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginLeft = 6;
            l.pickingMode = PickingMode.Ignore;
            c.Add(l);
            if (left <= 1) c.Add(Kit.Pic("icons/state_warn", 20));
            Kit.Click(c, open);
            _strip.Add(c);
            return c;
        }

        private void Select(int id)
        {
            if (_sel == id) return;
            _sel = id;
            _asking = false;
            Refresh();
        }

        // ---------------------------------------------------------------- the table

        private string Signature(Offer o)
        {
            if (o == null) return "none|" + G.S.Week + "|" + G.S.Dilemmas.Count + "|" + G.S.ExpoInviteOpen;
            var p = G.ProductById(o.ProductId);
            int need, ready;
            string s = o.Id + "|" + o.Accepted + "|" + o.Round + "|" + o.LastCounter.ToString("0.00") + "|" + DealText.DealUnits(o) + "|" + _asking;
            return o.Accepted ? s + "|" + G.S.Week + "|" + (p != null ? p.Stock + "|" + p.Batches.Count : "") : Short(o, p, out need, out ready) ? s + "|" + ready : s;
        }

        private void RefreshTable()
        {
            if (Tween.Now < _stampUntil) return;
            var o = G.OfferById(_sel);
            string sig = Signature(o);
            bool fresh = _shown != _sel;
            if (!fresh && sig == _sig)
            {
                if (o != null && _fuse != null) SetFuse(o);
                return;
            }
            _shown = _sel;
            _sig = sig;
            _table.Clear();
            _fuse = null; _hearts = null; _sumPrice = _sumTotal = _keep = null; _warn = null; _send = null;
            _card = o == null ? BuildQuiet() : o.Accepted ? BuildOrder(o) : BuildOffer(o);
            _card.style.flexGrow = 1;
            _table.Add(_card);
            if (fresh) Tween.FadeIn(_card, 0.2f);
            _countered = false;
        }

        private void SetFuse(Offer o)
        {
            if (o.Accepted) _fuse.Set(o.DeliverBy - 6, o.DeliverBy, G.S.Week);
            else _fuse.Set(o.CreatedWeek, o.Deadline, G.S.Week);
        }

        /// <summary>The caller's side of the table: the face in a mood ring, the shop's sign, the name, and the hearts.</summary>
        private VisualElement Caller(Offer o)
        {
            var t = Theme.T;
            var c = Kit.Card(12);
            c.name = "deal-caller";
            float face = Layout.Compact ? (_narrow ? 104 : 136) : t.Hero;
            c.style.width = face + (Layout.Compact ? 34 : 56);
            c.style.flexShrink = 0;
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            c.style.marginRight = t.Gap;
            var ring = o.Accepted ? Theme.Lime : DealText.MoodColor(o.Patience);
            var who = Kit.Portrait(ArtKeys.Counterparty(o.Counterparty), face, ring, ArtKeys.CounterpartyEmblem(o.Counterparty), Theme.W.Accent);
            c.Add(who);
            var n = Kit.Display(o.Counterparty, Layout.Compact ? Theme.Fs : Theme.FsBig, Theme.Text, true);
            n.style.marginTop = 6;
            n.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Add(n);
            var cp = G.CounterpartyNamed(o.Counterparty);
            if (!o.Accepted)
            {
                _hearts = new Hearts(Layout.Compact ? (_narrow ? 20 : 26) : 34);
                _hearts.name = "deal-hearts";
                _hearts.style.marginTop = 4;
                _hearts.Set((float)o.Patience, 0, Full(o));
                c.Add(_hearts);
                if (_countered) { Tween.Shake(who, 6, 0.45f); Tween.Pulse(_hearts, 0.15f, 0.5f); }
            }
            Kit.Tip(c, () => (o.Accepted ? "" : "The hearts are patience: " + Math.Max(0, o.Patience).ToString("0") + " points. When they are gone, the caller leaves. " + DealText.TemperTip(o.Temperament) + "\n") + DealText.RelationTip(cp));
            return c;
        }

        private float Full(Offer o) { return Mathf.Max(100, 100 + 10 * G.CounterpartyNamed(o.Counterparty).Relationship, (float)o.Patience); }

        private static VisualElement Table(VisualElement caller, out VisualElement right)
        {
            var row = Kit.Row(0, Align.Stretch);
            row.style.flexGrow = 1;
            if (!Layout.Compact) row.style.maxHeight = 520;
            row.Add(caller);
            right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.flexBasis = 0; right.style.minWidth = 0;
            right.style.justifyContent = Justify.Center;
            row.Add(right);
            return row;
        }

        private static VisualElement Bubble()
        {
            var b = new VisualElement { name = "deal-bubble" };
            b.style.backgroundColor = Theme.Text;
            Kit.Radius(b, Theme.T.Radius);
            b.style.borderBottomLeftRadius = 4;
            Kit.Pad(b, Layout.Wide ? 18 : 10);
            b.style.flexShrink = 0;
            return b;
        }

        private static Kit.StatPill Big(string key, string value)
        {
            var s = new Kit.StatPill(key, value, null, false, Layout.Compact ? 40 : Layout.Regular ? 42 : 60, Theme.FsBig);
            s.Value.style.color = Theme.OnAmber;
            s.pickingMode = PickingMode.Ignore;
            return s;
        }

        private static Label Sign(string s)
        {
            var l = Kit.Display(s, Theme.FsTitle, Theme.OnAmber, true);
            l.style.marginLeft = l.style.marginRight = Layout.Wide ? 14 : 5;
            l.pickingMode = PickingMode.Ignore;
            return l;
        }

        private VisualElement BuildOffer(Offer o)
        {
            var t = Theme.T;
            var p = G.ProductById(o.ProductId);
            VisualElement right;
            var root = Table(Caller(o), out right);

            // what they want, as a picture sum
            var bubble = Bubble();
            var sum = Kit.Row(0);
            sum.style.flexWrap = Wrap.Wrap;
            sum.style.justifyContent = Justify.Center;
            if (DealText.PerUnit(o))
            {
                sum.Add(Big("icons/stat_stock", Game.Units(DealText.DealUnits(o))));
                sum.Add(Sign("×"));
                sum.Add(_sumPrice = Big("icons/stat_price", DealText.Price(o, o.LastCounter)));
                sum.Add(Sign("="));
                sum.Add(_sumTotal = Big("icons/cash", Game.Money(DealText.Total(o, o.LastCounter))));
            }
            else
            {
                sum.Add(_sumTotal = Big("icons/cash", Game.Money(o.LastCounter)));
                sum.Add(Sign("="));
                sum.Add(Big("icons/stat_share", o.Units + "%"));
            }
            bubble.Add(sum);
            var line = Kit.Text("\u201C" + DealText.Line(o, p) + "\u201D", Theme.Fs, Theme.OnAmber);
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            line.style.marginTop = 2;
            bubble.Add(line);
            right.Add(bubble);
            if (_countered) Tween.PopIn(bubble, 0.35f, 0.15f);

            // what stays with you, how long there is, and the details
            var mid = Kit.Row(0);
            mid.style.marginTop = t.Gap;
            mid.style.flexShrink = 0;
            _keep = new Kit.StatPill("icons/stat_profit", "", () => KeepTip(o, p), true);
            _keep.name = "deal-keep";
            _keep.style.minHeight = t.MinTarget;
            mid.Add(_keep);
            int need, ready;
            if (Short(o, p, out need, out ready))
            {
                var boxes = new Kit.StatPill("icons/stat_stock", Game.Units(ready) + " / " + Game.Units(need), () => "They want " + Game.Units(need) + " phones. You have " + Game.Units(p.Stock)
                    + ", and " + Game.Units(ready) + " with the boxes due in 3 weeks. Delivery is 3 to 7 weeks after you accept, so order more or you may be late.", true);
                boxes.name = "deal-boxes";
                boxes.SetColor(Theme.Red);
                boxes.style.minHeight = t.MinTarget;
                boxes.style.marginLeft = 8;
                mid.Add(boxes);
            }
            mid.Add(Kit.Spacer());
            _fuse = new FusePill(_narrow ? 60 : Layout.Compact ? 110 : 160, () => "Answer by " + Game.DateString(o.Deadline) + ", or the caller hangs up.");
            SetFuse(o);
            mid.Add(_fuse);
            var why = Kit.Why(() => OpenAbout(o));
            why.name = "deal-about";
            mid.Add(why);
            right.Add(mid);

            if (_asking) right.Add(AskPanel(o)); else right.Add(Answers(o));
            Preview(o, _asking ? CurrentAsk(o) : o.LastCounter);
            return root;
        }

        /// <summary>A bulk order larger than the stock plus the boxes that land before the earliest delivery date.</summary>
        private bool Short(Offer o, Product p, out int need, out int ready)
        {
            need = DealText.DealUnits(o); ready = 0;
            if (o.Type != (int)OfferType.BulkOrder || p == null) return false;
            ready = p.Stock;
            foreach (var b in p.Batches) if (b.ArrivalWeek <= G.S.Week + 3) ready += b.Units;
            return ready < need;
        }

        private VisualElement Answers(Offer o)
        {
            int need, ready;
            bool isShort = Short(o, G.ProductById(o.ProductId), out need, out ready);
            var b = Kit.Row(0);
            b.style.marginTop = Theme.T.Gap;
            b.style.flexShrink = 0;
            var yes = Kit.ActionButton("Accept", "icons/state_ok", () => Accept(o.Id), isShort ? Kit.BtnKind.Normal : Kit.BtnKind.Primary);
            yes.name = "deal-accept";
            yes.style.flexGrow = 1.4f; yes.style.flexShrink = 1;
            b.Add(yes);
            var ask = Kit.ActionButton("Ask more", "icons/act_ask", () => SetAsking(true));
            ask.name = "deal-ask";
            ask.style.flexGrow = 1; ask.style.flexShrink = 1; ask.style.marginLeft = 8;
            b.Add(ask);
            VisualElement no;
            if (_narrow) no = Kit.PicButton("icons/state_bad", null, () => Decline(o.Id), "No, thanks");
            else
            {
                no = Kit.Button("No, thanks", () => Decline(o.Id), Kit.BtnKind.Ghost);
                no.style.backgroundColor = Theme.W.Card;   // readable over the backdrop
            }
            no.name = "deal-decline";
            no.style.marginLeft = 24;   // away from the other two
            no.style.flexShrink = 0;
            b.Add(no);
            return b;
        }

        // ---------------------------------------------------------------- asking for more

        private void SetAsking(bool on)
        {
            _asking = on;
            Refresh();
        }

        private double Cap(Offer o) { return Math.Max(1.5 * o.Opening, o.LastCounter + DealText.Step(o)); }

        private double CurrentAsk(Offer o)
        {
            double a;
            if (!_ask.TryGetValue(o.Id, out a)) a = DealText.Snap(o, Math.Min(Cap(o), o.LastCounter * 1.10));
            return Math.Max(o.LastCounter, Math.Min(Cap(o), a));
        }

        private VisualElement AskPanel(Offer o)
        {
            var t = Theme.T;
            var col = new VisualElement { name = "deal-ask-panel" };
            col.style.marginTop = t.Gap;
            col.style.flexShrink = 0;
            double st = DealText.Step(o);
            var row = Kit.Row(0);
            row.style.flexWrap = Wrap.Wrap;
            var step = new Kit.Stepper((float)CurrentAsk(o), (float)o.LastCounter, (float)Cap(o), (float)st, v => DealText.Price(o, v), v => { _ask[o.Id] = v; Preview(o, v); },
                _narrow ? 0 : (float)(st * 10), _narrow ? 70 : 90);
            step.name = "deal-stepper";
            row.Add(step);
            _warn = Kit.Text("", Theme.FsSmall, Theme.Text);
            _warn.style.marginLeft = 10; _warn.style.flexShrink = 1; _warn.style.flexGrow = 1; _warn.style.flexBasis = 90;
            row.Add(_warn);
            col.Add(row);
            var b = Kit.Row(0);
            b.style.marginTop = t.Gap;
            _send = Kit.ActionButton("Ask", "icons/act_ask", () => Send(o.Id), Kit.BtnKind.Primary);
            _send.name = "deal-send";
            _send.style.flexGrow = 1; _send.style.maxWidth = 280;
            b.Add(_send);
            var back = Kit.Button("Back", () => SetAsking(false), Kit.BtnKind.Ghost);
            back.name = "deal-back";
            back.style.marginLeft = 8;
            b.Add(back);
            col.Add(b);
            return col;
        }

        /// <summary>The sum, the hearts and what you keep, for a price: theirs, or the ask that is not sent yet.</summary>
        private void Preview(Offer o, double v)
        {
            if (G.OfferById(o.Id) == null || _sumTotal == null) return;
            v = Math.Max(o.LastCounter, Math.Min(Cap(o), DealText.Snap(o, v)));
            if (!_asking) v = o.LastCounter;
            bool theirs = AtTheirs(o, v);
            double cost = !_asking || theirs ? 0 : G.PatienceCost(o, v);
            bool walks = cost > 0 && o.Patience - cost <= 0;
            if (_sumPrice != null) _sumPrice.Set(DealText.Price(o, v));
            _sumTotal.Set(Game.Money(DealText.Total(o, v)));
            _hearts?.Set((float)o.Patience, (float)cost, Full(o));
            var p = G.ProductById(o.ProductId);
            if (o.Type == (int)OfferType.BridgeInvestor)
            {
                _keep.Picture.Key = "icons/stat_share";
                _keep.Set("You keep " + ((1 - G.S.EquitySold) * 100 - o.Units).ToString("0") + "%");
            }
            else
            {
                double each = v - (p != null ? p.UnitCost : 0);
                _keep.Set((each < 0 ? "\u2212" : "+") + DealText.UnitPrice(Math.Abs(each)) + " each");
                _keep.SetColor(each >= 0 ? Theme.Lime : Theme.Red);
            }
            if (_warn == null) return;
            _warn.text = theirs ? "Their own number" : cost <= 0 ? "They will say yes!" : walks ? "They would leave!" : "A no costs hearts";
            if (_send != null) Kit.SetAction(_send, theirs ? "Accept" : walks ? "Risk it" : "Ask");
        }

        private static string KeepTip(Offer o, Product p)
        {
            if (o.Type == (int)OfferType.BridgeInvestor) return "The part of the company that stays yours. This number makes the whole company worth " + Game.Money(o.LastCounter / Math.Max(0.01, o.Units / 100.0)) + ".";
            if (p == null) return "";
            return "What is left of each phone after the " + DealText.UnitPrice(p.UnitCost) + " it costs to make. A phone sold in the shops leaves " + DealText.UnitPrice(p.Price * (1 - Defs.ChannelCut) - p.UnitCost) + ".";
        }

        // ---------------------------------------------------------------- an order to deliver

        private VisualElement BuildOrder(Offer o)
        {
            var t = Theme.T;
            var p = G.ProductById(o.ProductId);
            int have = p != null ? Math.Min(p.Stock, o.Units) : 0, incoming = 0, inTime = 0, next = int.MaxValue;
            if (p != null)
                foreach (var b in p.Batches)
                {
                    incoming += b.Units;
                    if (b.ArrivalWeek <= o.DeliverBy) inTime += b.Units;
                    next = Math.Min(next, b.ArrivalWeek);
                }
            bool ready = have >= o.Units;
            VisualElement right;
            var root = Table(Caller(o), out right);

            var bubble = Bubble();
            var sum = Kit.Row(0);
            sum.style.justifyContent = Justify.Center;
            sum.style.flexWrap = Wrap.Wrap;
            sum.Add(Big("icons/stat_stock", Game.Units(o.Units)));
            sum.Add(Sign("="));
            sum.Add(Big("icons/cash", Game.Money(o.Units * o.AgreedPrice)));
            bubble.Add(sum);
            var line = Kit.Text(ready ? "\u201CGreat, I send my van!\u201D" : "\u201CI wait for my boxes.\u201D", Theme.Fs, Theme.OnAmber);
            line.style.unityTextAlign = TextAnchor.MiddleCenter;
            bubble.Add(line);
            right.Add(bubble);

            var well = Kit.Well(10);
            well.style.marginTop = t.Gap;
            var bar = new Kit.PicProgress("icons/stat_stock", ready ? Theme.Lime : Theme.Warn, Game.Units(have) + "/" + Game.Units(o.Units));
            bar.Set(o.Units > 0 ? have / (float)o.Units : 0);
            well.Add(bar);
            Kit.Tip(well, () => "Boxes ready for this order. The shops only sell what is left above it. " + (ready ? "It leaves at the end of this week." : Game.Units(o.Units - have) + " are missing."));
            right.Add(well);

            var mid = Kit.Row(0);
            mid.style.marginTop = t.Gap;
            if (next < int.MaxValue)
            {
                bool ok = have + inTime >= o.Units;
                var van = new Kit.StatPill("icons/stat_delivery", "+" + Game.Units(incoming) + ", " + HomeCards.Weeks(Math.Max(0, next - G.S.Week)), () => VanTip(o, p), true);
                van.SetColor(ok ? Theme.Lime : Theme.Red);
                van.style.minHeight = t.MinTarget;
                mid.Add(van);
            }
            mid.Add(Kit.Spacer());
            _fuse = new FusePill(_narrow ? 60 : Layout.Compact ? 110 : 160, () => "Deliver by " + Game.DateString(o.DeliverBy) + ". Late, they take what you have for 20% less.");
            SetFuse(o);
            mid.Add(_fuse);
            var why = Kit.Why(() => OpenAbout(o));
            why.name = "deal-about";
            mid.Add(why);
            right.Add(mid);

            var btns = Kit.Row(0);
            btns.style.marginTop = t.Gap;
            bool need = have + incoming < o.Units;
            var order = Kit.ActionButton("Order boxes", "icons/act_restock", () => HomeCards.OpenOrder(Shell, o.ProductId), need ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
            order.name = "deal-order";
            btns.Add(order);
            if (Flows.OpenProduct != null && !_narrow)
            {
                var open = Kit.ActionButton("Phone", "icons/nav_products", () => Flows.OpenProduct(Shell, o.ProductId), Kit.BtnKind.Ghost);
                open.name = "deal-open";
                open.style.marginLeft = 8;
                btns.Add(open);
            }
            right.Add(btns);
            return root;
        }

        private static string VanTip(Offer o, Product p)
        {
            string s = "";
            foreach (var b in p.Batches) s += Game.Units(b.Units) + " boxes arrive " + Game.DateString(b.ArrivalWeek) + (b.ArrivalWeek <= o.DeliverBy ? ", in time. " : ", too late. ");
            return s.Trim();
        }

        // ---------------------------------------------------------------- nobody calls

        private VisualElement BuildQuiet()
        {
            var col = new VisualElement();
            if (G.S.Dilemmas.Count > 0 || G.S.ExpoInviteOpen)
            {
                // no caller, but something else needs an answer: its picture, large
                var row = Kit.Row(0, Align.Stretch);
                row.style.flexGrow = 1;
                row.style.maxHeight = Layout.Compact ? 280 : 420;
                foreach (var d in G.S.Dilemmas)
                {
                    int id = d.Id;
                    var def = Cards.Of((DilemmaType)d.Type);
                    var scene = Scene(ArtKeys.Choice(def.Picture), def.Title, d.CreatedWeek, d.Deadline, () => DilemmaModal.Open(Shell, id));
                    scene.name = "deal-scene-" + id;
                    row.Add(scene);
                }
                int dl = ExpoInvite.DeadlineWeek(G);
                if (G.S.ExpoInviteOpen)
                {
                    var expo = Scene("scenes/ev_expo", "Pocket Expo", dl - 3, dl, () => ExpoInvite.Open(Shell));
                    expo.name = "deal-scene-expo";
                    row.Add(expo);
                }
                col.Add(row);
                return col;
            }
            var hints = Kit.Row(0);
            hints.style.marginTop = Theme.T.Gap;
            hints.style.flexShrink = 0;
            Product best = null;
            foreach (var p in G.S.Products) if (p.Owner < 0 && G.OnSale(p) && (best == null || G.BulkRate(p) > G.BulkRate(best))) best = p;
            double rate = best != null ? G.BulkRate(best) : 0;
            var e = Kit.Empty("scenes/empty_deals", rate >= 1000 ? "A shop will call soon" : "Sell more and shops call");
            e.style.flexShrink = 1;
            var well = Kit.Well(8);
            var bar = new Kit.PicProgress("icons/stat_sales", rate >= 1000 ? Theme.Lime : Theme.Warn, Math.Min(rate, 1000).ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + " / 1,000 a week");
            bar.style.width = Layout.Compact ? 270 : 340;
            bar.Set((float)(rate / 1000));
            well.Add(bar);
            Kit.Tip(well, () => ShopTip(best) + "\n" + ClearTip());
            hints.Add(well);
            if (rate < 1000)
            {
                bool has = best != null;
                var go = Kit.ActionButton(has ? "My phones" : "Make one", has ? "icons/nav_products" : "icons/nav_bench", () => Shell.Show(has ? ScreenId.Products : ScreenId.Bench), Kit.BtnKind.Primary);
                go.name = "deals-go";
                go.style.marginLeft = 10; go.style.flexShrink = 0;
                hints.Add(go);
            }
            e.Add(hints);
            col.Add(e);
            return col;
        }

        private static VisualElement Scene(string key, string title, int created, int deadline, Action open)
        {
            var h = Kit.SceneHeader(key, title, 100);
            h.style.height = StyleKeyword.Auto;
            h.style.flexGrow = 1; h.style.flexBasis = 0;
            h.style.marginRight = Theme.T.Gap;
            Kit.Border(h, Theme.Amber, 3);
            var f = new FusePill(90);
            f.Set(created, deadline, Session.G.S.Week);
            f.style.position = Position.Absolute;
            f.style.right = 8; f.style.top = 8;
            h.Add(f);
            Kit.Click(h, open);
            return h;
        }

        private static string ShopTip(Product best)
        {
            var g = Session.G;
            string t = "Shops call when a phone sells 1,000 a week, scores 6 or more, and came out 2 to 30 weeks ago.";
            if (best != null) t += " The " + best.Name + ": " + Game.Units(g.BulkRate(best)) + " a week, worth " + best.Reff.ToString("0.0") + " today, " + HomeCards.Plural(g.S.Week - best.LaunchWeek, "week") + " old.";
            int next = g.S.LastOfferWeek + (g.Year >= 2010 ? 3 : 5);
            if (g.S.LastOfferWeek > 0 && next > g.S.Week) t += " The next call can come from " + Game.DateString(next) + ".";
            return t;
        }

        private static string ClearTip()
        {
            var g = Session.G;
            string t = "Clear-out buyers call when boxes pile up: " + Game.LiquidatorWeeks.ToString("0") + " weeks of sales or more in stock.";
            foreach (var p in g.S.Products)
            {
                if (p.Owner >= 0 || !g.OnSale(p)) continue;
                double w = g.OverstockWeeks(p);
                t += " " + p.Name + ": " + (double.IsInfinity(w) || w > 99 ? "over 99" : w.ToString("0")) + " weeks.";
            }
            return t;
        }

        // ---------------------------------------------------------------- people and rules

        private void RefreshPeople()
        {
            if (_people == null) return;
            string sig = "" + G.S.Week;
            foreach (var c in G.S.Counterparties) sig += "|" + c.Relationship + "," + c.Walks + "," + c.BlockedUntil;
            if (sig == _peopleSig) return;
            _peopleSig = sig;
            _people.Clear();
            FillPeople(_people, 1);
        }

        private void OpenPeople()
        {
            using (Theme.Use(World.Deals))
            {
                var body = new VisualElement();
                body.style.flexDirection = FlexDirection.Row;
                body.style.flexWrap = Wrap.Wrap;
                FillPeople(body, 2);
                Shell.OpenSheet("People", body, 720);
            }
        }

        private static void FillPeople(VisualElement host, int columns)
        {
            var g = Session.G;
            foreach (var cp in g.S.Counterparties)
            {
                var c = cp;
                var r = Kit.Card(10);
                r.style.flexDirection = FlexDirection.Row;
                r.style.alignItems = Align.Center;
                r.style.flexShrink = 0;
                r.style.marginBottom = 6;
                if (columns > 1) { r.style.width = Length.Percent(48.5f); r.style.marginRight = Length.Percent(1.5f); }
                bool blocked = cp.BlockedUntil >= g.S.Week;
                var face = Kit.Portrait(ArtKeys.Counterparty(cp.Name), Layout.Compact ? 48 : 56, null, ArtKeys.CounterpartyEmblem(cp.Name), Theme.W.Accent);
                if (blocked) face.style.opacity = 0.45f;
                r.Add(face);
                var col = new VisualElement { pickingMode = PickingMode.Ignore };
                col.style.marginLeft = 10; col.style.flexGrow = 1; col.style.flexShrink = 1;
                var n = Kit.Strong(cp.Name, Theme.FsSmall);
                n.pickingMode = PickingMode.Ignore;
                col.Add(n);
                // three hearts: half full for a stranger
                col.Add(Kit.PicRow("icons/stat_appeal", (cp.Relationship + 3) / 2f, 3, 22));
                r.Add(col);
                if (blocked) r.Add(Kit.Chip("icons/state_bad", HomeCards.Weeks(cp.BlockedUntil - g.S.Week)));
                Kit.Tip(r, () => c.Name + ". " + DealText.RelationTip(c) + (blocked ? " They will not call before " + Game.DateString(c.BlockedUntil) + "." : ""));
                host.Add(r);
            }
        }

        private void OpenRules()
        {
            using (Theme.Use(World.Deals))
            {
                var b = Kit.Col(0);
                b.Add(DealKit.Row("icons/state_ok", "Under their secret limit they always say yes."));
                b.Add(DealKit.Row("icons/stat_appeal", "Over it you lose hearts: 20 points, and 2 more for every 1% too much."));
                b.Add(DealKit.Row("icons/act_ask", "Then they offer more, half the way to their limit each time."));
                b.Add(DealKit.Row("icons/state_bad", "No hearts left: they leave, and like you a little less."));
                b.Add(DealKit.Row("icons/stat_score", "\u201CWe're close\u201D is under 5% too much. \u201CWell above\u201D is over 15%."));
                Shell.OpenSheet("How deals work", b, 560);
            }
        }

        /// <summary>The "?" of a deal: why they call, the numbers behind the sum, and every round at the table.</summary>
        private void OpenAbout(Offer o)
        {
            var p = G.ProductById(o.ProductId);
            using (Theme.Use(World.Deals))
            {
                var b = Kit.Col(0);
                b.Add(DealKit.Row(ArtKeys.Counterparty(o.Counterparty), string.IsNullOrEmpty(o.Why) ? "They came to you." : o.Why));
                if (o.Accepted)
                {
                    int have = p != null ? Math.Min(p.Stock, o.Units) : 0;
                    b.Add(DealKit.Row("icons/state_ok", "On time: paid in full, more people know the phone, friendship +1.", Game.Money(o.Units * o.AgreedPrice), Theme.Lime));
                    b.Add(DealKit.Row("icons/state_bad", "Late: they take what you have for 20% less, friendship −2. Today that is", Game.Money(have * o.AgreedPrice * 0.8), Theme.Red));
                    b.Add(DealKit.Row("icons/stat_price", "Agreed for each phone", DealText.UnitPrice(o.AgreedPrice)));
                }
                if (p != null)
                {
                    b.Add(DealKit.Row("icons/stat_cost", "One " + p.Name + " costs you", DealText.UnitPrice(p.UnitCost)));
                    b.Add(DealKit.Row("icons/nav_market", "One sold in a shop brings you, after its cut", DealText.UnitPrice(p.Price * (1 - Defs.ChannelCut))));
                    double weekly = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                    if (o.Type == (int)OfferType.BulkOrder && weekly > 0) b.Add(DealKit.Row("icons/stat_sales", "That many phones are normal sales of", (o.Units / weekly).ToString("0.0") + " wk"));
                    if (o.Type == (int)OfferType.Liquidator && DealText.DealUnits(o) > 20_000) b.Add(DealKit.Row("icons/fx_reputation", "Selling this many off cheaply makes buyers trust your prices a little less."));
                }
                else if (o.Type == (int)OfferType.BridgeInvestor)
                    b.Add(DealKit.Row("icons/stat_share", "At this number the whole company is worth", Game.Money(o.LastCounter / Math.Max(0.01, o.Units / 100.0))));
                if (!o.Accepted) b.Add(DealKit.Row("icons/act_ask", DealText.TemperTip(o.Temperament) + " You can ask for at most 1.5 times it."));

                b.Add(DealKit.Row("icons/nav_deals", "First offer, " + Game.DateString(o.CreatedWeek), DealText.Price(o, o.Opening)));
                var log = G.OfferHistory(o.Id);
                if (log != null)
                    foreach (var r in log)
                    {
                        if (r.Result != (int)AskResult.Countered) continue;
                        b.Add(DealKit.Row("icons/act_ask", "You asked. It cost " + r.Cost.ToString("0") + " points of patience.", DealText.Price(o, r.Ask)));
                        b.Add(DealKit.Row("icons/nav_deals", "\u201C" + r.Tone + "\u201D", DealText.Price(o, r.Counter)));
                    }
                Shell.OpenSheet("About this deal", b, 620);
            }
        }

        // ---------------------------------------------------------------- answers

        /// <summary>An ask at their own number is just accepting it.</summary>
        private static bool AtTheirs(Offer o, double ask) { return ask <= o.LastCounter + DealText.Step(o) * 0.5; }

        private bool Stamping { get { return Tween.Now < _stampUntil; } }

        private void Send(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;
            double ask = DealText.Snap(o, CurrentAsk(o));
            if (AtTheirs(o, ask)) { Accept(id); return; }
            switch (G.Ask(id, ask))
            {
                case AskResult.Accepted:
                    Stamp(true);
                    break;
                case AskResult.Countered:
                    _ask.Remove(id);
                    _asking = false;       // their new number first; asking again is one tap away
                    _countered = true;
                    Sfx.Tick(0.8f);
                    Session.Changed();
                    break;
                case AskResult.Walked:
                    Sfx.Error();
                    Stamp(false);
                    Shell.Toast(o.Counterparty + " left the table", Theme.Red, ArtKeys.Counterparty(o.Counterparty));
                    break;
                default:
                    Sfx.Error();
                    break;
            }
        }

        private void Accept(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;
            bool now = o.Type != (int)OfferType.BulkOrder;   // an order pays when it is delivered
            var from = _sumTotal;
            G.AcceptOffer(id);
            if (now) Reward.Fly("icons/cash", from, Shell.CashTarget, 8);
            Stamp(true);
        }

        private void Decline(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;
            G.DeclineOffer(id);
            _sel = -1;
            _asking = false;
            Session.Changed();
        }

        private void Stamp(bool deal)
        {
            _asking = false;
            if (_card == null) { Session.Changed(); return; }
            _stampUntil = Tween.Now + 2.5f;   // the stamp's own end clears it
            if (deal) { Sfx.Coin(); Reward.Confetti(); }
            DealKit.Stamp(_card, deal ? "DEAL" : "GONE", deal ? Theme.Lime : Theme.Red, () =>
            {
                _stampUntil = 0;
                _sig = null;
                if (Root != null && Root.panel != null) Session.Changed();
            }, deal);
            Session.Changed();   // cash, strip and badge move with the thump; the table waits for the stamp
        }
    }
}
