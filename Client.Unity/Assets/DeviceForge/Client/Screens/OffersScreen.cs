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
    /// The deal desk (GAME_DESIGN §10, §13.2 OFFERS): an inbox of open offers with burning fuses,
    /// orders in delivery, waiting decisions and the counterparty roster on the left; the selected
    /// offer on the right with its terms, the patience gauge, the ask slider (cost shown before
    /// sending), the counter log and the DEAL stamp.
    /// </summary>
    public sealed class OffersScreen : Instrument
    {
        public override string Title { get { return "Deal desk"; } }

        private static int _sel = -1;
        private static bool _pushOnShow;
        private readonly Dictionary<int, double> _ask = new Dictionary<int, double>();
        private readonly HashSet<int> _seen = new HashSet<int>();
        private VisualElement _stats, _inbox, _detail, _detailCard;
        private string _sig;
        private int _shownSel = int.MinValue;
        private float _stampUntil;

        // what to animate after the next rebuild (a verb just changed the offer)
        private bool _fxCounter;
        private double _fxFrom;

        // live parts of the selected offer
        private DealFuse _dFuse;
        private Label _dFuseLabel;
        private PatienceGauge _gauge;
        private VisualElement _gaugeBox, _speech, _lastLogRow;
        private Label _gaugeNum, _gaugeAfter, _askLabel, _askDelta, _costLabel, _totalLabel, _totalDelta;
        private Slider _slider;
        private Kit.Stepper _askStep;
        private Button _send;
        private float _lastShake;
        private bool _building;
        private Label _pip;
        private bool _logOpen;
        private const string PipKey = "df.pip.firstdeal";
        private double _lastCost;

        /// <summary>Opens the deal desk with an offer selected.</summary>
        public static void Focus(Shell shell, int offerId)
        {
            _sel = offerId;
            _pushOnShow = true;
            shell.Show(ScreenId.Offers);
        }

        /// <summary>Open offers + waiting dilemmas + an open Expo invitation: the rail badge.</summary>
        public static int Waiting(Game g)
        {
            if (g == null) return 0;
            return g.OpenOffers() + g.S.Dilemmas.Count + (g.S.ExpoInviteOpen ? 1 : 0);
        }

        [AppInit]
        private static void Init(Shell shell)
        {
            Flows.Handlers[EventKind.OfferNew] = (sh, e) => sh.Toast(e.Text, Theme.Amber, IconKind.Offers, () => Focus(sh, e.Id));
            Session.OnChanged += () => { if (Session.G != null) shell.SetBadge(ScreenId.Offers, Waiting(Session.G)); };
        }

        // ---------------------------------------------------------------- build

        // frame (LAYOUT §4.6): Wide = today; Regular = summary line over list 360 | detail; Compact = Split, list 300 |
        // detail; at the floor (under 700 u across) the list alone, and a tap pushes the detail with ‹ Deal desk.
        private enum Frame { Wide, Regular, Compact }
        private Frame _frame;
        private bool _listOnly, _pushed;
        private VisualElement _root, _listPane, _detailPane;
        private Label _statsLine;
        private ScrollView _detailScroll;   // null on Wide
        private float _rightW = 380, _askW = 400;
        private VisualElement _actionBar;   // Compact: Send / Accept / Decline, pinned under the scrolling detail

        private bool Narrow { get { return _frame == Frame.Compact; } }

        public override void Build(VisualElement root)
        {
            _root = root;
            _sig = null; _shownSel = int.MinValue; _detailCard = null;
            var area = Shell.ContentSize;
            _frame = Layout.Wide ? Frame.Wide : Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
            _listOnly = _frame == Frame.Compact && area.x < 700;
            _pushed = false;
            _statsLine = null;
            _actionBar = null;
            _detailScroll = null;
            root.style.flexDirection = FlexDirection.Column;
            if (_frame == Frame.Wide) { BuildWide(root); return; }

            var t = Theme.T;
            float listW = _frame == Frame.Regular ? (area.x < 1100 ? 320 : 360) : Mathf.Clamp(area.x * 0.38f, 280, 320);
            float detailW = _listOnly ? area.x - 2 * t.Pad : area.x - listW - t.Gap - 2 * t.Pad;
            _rightW = _frame == Frame.Regular ? (detailW < 720 ? 248 : 300) : Mathf.Clamp(detailW * 0.32f, 140, 200);
            _askW = detailW - _rightW - t.Gap - 2 * t.CardPad - 24;   // inside the ask panel (Compact)

            var body = Kit.Row(0, Align.Stretch);
            body.style.flexGrow = 1; body.style.minHeight = 0;
            root.Add(body);

            _listPane = new VisualElement();
            _listPane.style.minHeight = 0;
            if (_listOnly) _listPane.style.flexGrow = 1;
            else { _listPane.style.width = listW; _listPane.style.flexShrink = 0; _listPane.style.marginRight = t.Gap; }
            var head = Kit.Row(8);
            head.style.flexShrink = 0;
            head.style.marginBottom = t.GapS + 2;
            _statsLine = Kit.Display("", Theme.Fs, Theme.Text, true);
            _statsLine.style.flexShrink = 1;
            head.Add(_statsLine);
            head.Add(Kit.Spacer());
            head.Add(Kit.LinkButton(_frame == Frame.Regular ? "How haggling works" : "Rules ?", () => RulesSheet(), Theme.TextDim));
            _statsLine.style.minHeight = Theme.T.MinTarget; _statsLine.style.unityTextAlign = TextAnchor.MiddleLeft;
            Kit.Tip(_statsLine, () => StatsTip());
            _listPane.Add(head);
            var scroll = Kit.Scroll();
            _inbox = scroll.contentContainer;
            _listPane.Add(scroll);
            body.Add(_listPane);

            // the detail scrolls as one page (its table log does not scroll on its own)
            var ds = Kit.Scroll();
            ds.style.flexGrow = 1; ds.style.flexShrink = 1; ds.style.minWidth = 0;
            ds.style.minHeight = 0;
            _detailPane = ds;
            _detailScroll = ds;
            _detail = ds.contentContainer;
            if (_frame == Frame.Compact)
            {
                var pane = new VisualElement();
                pane.style.flexGrow = 1; pane.style.flexShrink = 1; pane.style.flexBasis = 0; pane.style.minWidth = 0; pane.style.minHeight = 0;
                pane.Add(ds);
                _actionBar = new VisualElement();
                _actionBar.style.flexShrink = 0;
                pane.Add(_actionBar);
                _detailPane = pane;
            }
            if (_listOnly) _detailPane.style.display = DisplayStyle.None;
            body.Add(_detailPane);
            _stats = new VisualElement();   // the Wide figures are not shown; the summary line replaces them
        }

        private void BuildWide(VisualElement root)
        {
            var head = Kit.Row(18);
            head.style.marginBottom = 16;
            head.style.flexShrink = 0;
            var titles = Kit.Col(2);
            titles.Add(Kit.Title("Deal desk"));
            titles.Add(Kit.Dim("Buyers, liquidators and investors come to you. Read the tone, step down, close."));
            head.Add(titles);
            head.Add(Kit.Spacer());
            _stats = Kit.Row(28);
            head.Add(_stats);
            var rules = Kit.Chip("How haggling works", Theme.TextDim);
            rules.style.marginLeft = 28;
            Kit.Tip(rules, () => DealText.Rules);
            if (Layout.Touch) Kit.Click(rules, () => RulesSheet());
            head.Add(rules);
            root.Add(head);

            var body = new VisualElement();
            body.style.flexDirection = FlexDirection.Row;
            body.style.flexGrow = 1;
            body.style.minHeight = 0;

            var scroll = Kit.Scroll();
            scroll.style.width = 520;
            scroll.style.flexGrow = 0;
            scroll.style.flexShrink = 0;
            scroll.style.marginRight = Theme.Gap;
            _inbox = scroll.contentContainer;
            body.Add(scroll);

            _detail = new VisualElement();
            _detail.style.flexGrow = 1;
            _detail.style.minWidth = 0;
            body.Add(_detail);
            root.Add(body);
            _rightW = 380;
        }

        /// <summary>"How haggling works" as a sheet (touch, and the [?] on Compact / Regular).</summary>
        private void RulesSheet()
        {
            var t = Kit.Text(DealText.Rules, Theme.Fs, Theme.Text);
            t.style.whiteSpace = WhiteSpace.Normal;
            VisualElement card = null;
            card = Shell.OpenSheet("How haggling works", t, 560, true, new SheetAction("Got it", () => Shell.CloseModal(card), Kit.BtnKind.Primary));
        }

        private string StatsTip()
        {
            if (G == null) return "";
            int open = 0, orders = 0; long units = 0; double due = 0;
            foreach (var o in G.S.Offers)
            {
                if (!o.Accepted) { open++; continue; }
                orders++; units += o.Units; due += o.Units * o.AgreedPrice;
            }
            int decisions = G.S.Dilemmas.Count + (G.S.ExpoInviteOpen ? 1 : 0);
            return open + " open offer(s): at most 3 are open at once, and a new one needs 5 weeks since the last.\n"
                + (orders == 0 ? "No accepted orders waiting for stock." : orders + " order(s) in delivery, " + Game.Units(units) + " units, paying " + Game.Money(due) + " on time.") + "\n"
                + decisions + " decision(s) waiting.";
        }

        private void PushDetail()
        {
            if (!_listOnly || _listPane == null) return;
            _pushed = true;
            _listPane.style.display = DisplayStyle.None;
            _detailPane.style.display = DisplayStyle.Flex;
            Tween.FadeIn(_detailPane, 0.16f);
        }

        private void PopDetail()
        {
            if (!_pushed) return;
            _pushed = false;
            _detailPane.style.display = DisplayStyle.None;
            _listPane.style.display = DisplayStyle.Flex;
            Tween.FadeIn(_listPane, 0.16f);
        }

        public override bool OnBack()
        {
            if (_pushed) { PopDetail(); return true; }
            return false;
        }

        public override void OnLayout()
        {
            if (_root == null || Layout.Wide) return;
            var area = Shell.ContentSize;
            var f = Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
            bool lo = f == Frame.Compact && area.x < 700;
            if (f == _frame && lo == _listOnly) return;
            _root.Clear();
            Build(_root);
            Refresh();
        }

        /// <summary>A tap on a list row: select it (and, at the floor, push its detail).</summary>
        private void SelectRow(int id)
        {
            if (_sel != id) { _sel = id; Refresh(); }
            if (_listOnly) PushDetail();
        }

        public override void OnShow() { _shownSel = int.MinValue; _sig = null; }

        public override void Refresh()
        {
            if (G == null) return;
            FixSelection();
            RefreshStats();
            RefreshInbox();
            RefreshDetail();
            if (_pushOnShow) { _pushOnShow = false; if (_listOnly && G.OfferById(_sel) != null) PushDetail(); }
        }

        private void FixSelection()
        {
            if (G.OfferById(_sel) != null) return;
            _sel = -1;
            foreach (var o in G.S.Offers) if (!o.Accepted) { _sel = o.Id; return; }
            foreach (var o in G.S.Offers) { _sel = o.Id; return; }
        }

        // ---------------------------------------------------------------- header stats

        private void RefreshStats()
        {
            _stats.Clear();
            int open = 0, orders = 0; long units = 0; double due = 0;
            foreach (var o in G.S.Offers)
            {
                if (!o.Accepted) { open++; continue; }
                orders++; units += o.Units; due += o.Units * o.AgreedPrice;
            }
            int decisions = G.S.Dilemmas.Count + (G.S.ExpoInviteOpen ? 1 : 0);
            if (_statsLine != null)
            {
                _statsLine.text = open + " open · " + decisions + " decision" + (decisions == 1 ? "" : "s") + (orders > 0 ? " · " + orders + " in delivery" : "");
                return;
            }
            _stats.Add(DealKit.Figure("Open offers", open.ToString(), "Offers waiting for your answer. At most 3 are open at once, and a new one needs 5 weeks since the last.", open > 0 ? Theme.Amber : Theme.Text));
            _stats.Add(DealKit.Figure("In delivery", orders == 0 ? "—" : Game.Units(units) + " u", orders == 0 ? "No accepted orders waiting for stock." : orders + " accepted order(s) waiting for " + Game.Units(units) + " units in stock. Each pays in full the week you hold all its units."));
            _stats.Add(DealKit.Figure("Due on delivery", due > 0 ? Game.Money(due) : "—", "Cash the accepted orders pay when they are delivered on time. Late, they pay 20% less for what you have.", due > 0 ? Theme.Lime : Theme.Text));
            _stats.Add(DealKit.Figure("Decisions", decisions.ToString(), "Dilemmas and invitations that need an answer before their fuse burns out.", decisions > 0 ? Theme.Warn : Theme.Text));
        }

        // ---------------------------------------------------------------- inbox

        private void RefreshInbox()
        {
            _inbox.Clear();
            var open = new List<Offer>();
            var orders = new List<Offer>();
            foreach (var o in G.S.Offers) (o.Accepted ? orders : open).Add(o);

            _inbox.Add(Section("Open offers", open.Count));
            if (open.Count == 0)
            {
                var none = Kit.Dim("Nothing on the table. Offers arrive when a device sells well or stock piles up.");
                none.style.marginBottom = 14; none.style.marginLeft = 4;
                _inbox.Add(none);
            }
            foreach (var o in open) _inbox.Add(OfferRow(o));

            if (orders.Count > 0)
            {
                _inbox.Add(Section("Orders in delivery", orders.Count));
                foreach (var o in orders) _inbox.Add(OrderRow(o));
            }

            int decisions = G.S.Dilemmas.Count + (G.S.ExpoInviteOpen ? 1 : 0);
            if (decisions > 0)
            {
                _inbox.Add(Section("Decisions waiting", decisions));
                foreach (var d in G.S.Dilemmas) _inbox.Add(DilemmaRow(d));
                if (G.S.ExpoInviteOpen) _inbox.Add(ExpoRow());
            }

            _inbox.Add(Section("Counterparties", -1));
            _inbox.Add(Roster());
        }

        private static VisualElement Section(string name, int count)
        {
            var r = Kit.Row(8);
            r.style.marginTop = 6; r.style.marginBottom = 8; r.style.marginLeft = 4;
            r.Add(Kit.Caps(name, Theme.TextDim));
            if (count >= 0) r.Add(Kit.Caps(count.ToString(), count > 0 ? Theme.Amber : Theme.TextFaint));
            return r;
        }

        private VisualElement RowCard(bool selected)
        {
            var c = Kit.Card(Layout.Wide ? 14 : 18);
            c.AddToClassList("df-card--hover");
            if (selected) c.AddToClassList("df-card--selected");
            c.style.marginBottom = Layout.Wide ? 10 : Theme.T.GapS + 4;
            c.style.flexShrink = 0;
            return c;
        }

        private VisualElement OfferRow(Offer o)
        {
            var c = RowCard(o.Id == _sel);
            var row = Kit.Row(12);
            row.Add(DealKit.Monogram(o.Counterparty, Narrow ? 32 : 42));
            var mid = Kit.Col(4);
            mid.style.flexGrow = 1; mid.style.flexShrink = 1;
            mid.Add(Kit.Strong(o.Counterparty, Theme.Fs));
            bool tipsHere = !Layout.Touch;   // touch: no per-figure tips inside a tappable row (the detail explains them)
            var p = G.ProductById(o.ProductId);
            mid.Add(Kit.Dim((Layout.Wide ? DealText.TypeName(o) : DealText.ShortType(o)) + (p != null ? " · " + p.Name : "")));
            var tags = Kit.Row(8);
            var t = Kit.Chip(Game.TemperamentNames[Mathf.Clamp(o.Temperament, 0, 2)], DealText.TemperColor(o.Temperament));
            if (tipsHere) Kit.Tip(t, () => DealText.TemperTip(o.Temperament));
            tags.Add(t);
            var cp = G.CounterpartyNamed(o.Counterparty);
            var pips = DealKit.Pips(cp.Relationship);
            if (tipsHere) Kit.Tip(pips, () => DealText.RelationTip(cp));
            tags.Add(pips);
            if (o.Round > 0 && Layout.Wide) tags.Add(Kit.Chip("Round " + o.Round, Theme.TextDim));   // tablet: it ran under the fuse
            mid.Add(tags);
            row.Add(mid);

            var right = Kit.Col(6);
            right.style.alignItems = Align.FlexEnd;
            right.style.flexShrink = 0;
            var price = Kit.Display(DealText.Price(o, o.LastCounter) + (DealText.PerUnit(o) ? "/u" : ""), Theme.Fs, Theme.Text, true);
            if (tipsHere) Kit.Tip(price, () => (o.Round > 0 ? "Their latest counter" : "Their opening") + ": " + DealText.Price(o, o.LastCounter) + (DealText.PerUnit(o) ? " a unit for " + Game.Units(DealText.DealUnits(o)) + " units (" + Game.Money(DealText.Total(o, o.LastCounter)) + ")." : " for " + o.Units + "% of the company."));
            right.Add(price);
            int left = DealText.WeeksLeft(o.Deadline, G.S.Week);
            var fr = Kit.Row(6);
            var fuse = new DealFuse(Narrow ? 56 : 96, 18);
            // the pips stop before the fuse: beside a long tag they get narrower, and only go when that is not enough
            // (the open offer shows the relationship too)
            mid.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float over = tags.worldBound.xMin + t.layout.width + 8 + pips.layout.width - mid.worldBound.xMax;
                if (pips.style.display == DisplayStyle.None || pips.layout.width < 1 || over <= 0.5f) return;
                float w = pips[0].layout.width - (over + 4) / 6;
                if (w < 5) { pips.style.display = DisplayStyle.None; return; }
                for (int i = 0; i < pips.childCount; i++) if (i != 3) pips[i].style.width = w;   // 3: the centre tick
            });
            fuse.Set(DealText.FuseFraction(o.CreatedWeek, o.Deadline, G.S.Week), left <= 0);
            fr.Add(fuse);
            fr.Add(Kit.Display(DealText.ShortLeft(left), Theme.FsTiny, left <= 0 ? Theme.Red : Theme.TextDim));
            if (tipsHere) Kit.Tip(fr, () => "The offer lapses after " + Game.DateString(o.Deadline) + ". " + DealText.LeftLabel(left) + ".");
            right.Add(fr);
            row.Add(right);
            c.Add(row);

            int id = o.Id;
            Kit.Click(c, () => SelectRow(id));
            if (_seen.Add(o.Id)) Tween.SlideIn(c, 50, 0.32f);
            return c;
        }

        private VisualElement OrderRow(Offer o)
        {
            var c = RowCard(o.Id == _sel);
            var p = G.ProductById(o.ProductId);
            int have = p != null ? Math.Min(p.Stock, o.Units) : 0;
            var row = Kit.Row(12);
            row.Add(DealKit.Monogram(o.Counterparty, Narrow ? 32 : 42));
            var mid = Kit.Col(6);
            mid.style.flexGrow = 1; mid.style.flexShrink = 1;
            var top = Kit.Row(8);
            top.Add(Kit.Strong(o.Counterparty));
            top.Add(Kit.Spacer());
            int left = DealText.WeeksLeft(o.DeliverBy, G.S.Week);
            top.Add(Kit.Display("by " + Game.DateString(o.DeliverBy).Split('·')[0].Trim(), Theme.FsTiny, left <= 1 && have < o.Units ? Theme.Red : Theme.TextDim));
            mid.Add(top);
            var bar = new Kit.Bar(have >= o.Units ? Theme.Lime : Theme.Warn, 6);
            bar.SetValue(o.Units > 0 ? have / (float)o.Units : 0);
            mid.Add(bar);
            mid.Add(Kit.Dim((p != null ? p.Name + " · " : "") + Game.Units(have) + " of " + Game.Units(o.Units) + " in stock · pays " + Game.Money(o.Units * o.AgreedPrice), Theme.FsTiny));
            row.Add(mid);
            c.Add(row);
            Kit.Tip(c, () => "Accepted at " + DealText.UnitPrice(o.AgreedPrice) + " a unit. It ships the week you hold all " + Game.Units(o.Units) + " units; after " + Game.DateString(o.DeliverBy) + " it is late.");
            int id = o.Id;
            Kit.Click(c, () => SelectRow(id));
            return c;
        }

        private VisualElement DilemmaRow(Dilemma d)
        {
            var c = RowCard(false);
            c.style.borderLeftWidth = 3; c.style.borderLeftColor = Theme.Warn;
            var row = Kit.Row(12);
            row.Add(new Icon(IconKind.Warn, 26, Theme.Warn));
            var mid = Kit.Col(3);
            mid.style.flexGrow = 1; mid.style.flexShrink = 1;
            mid.Add(Kit.Strong(DilemmaModal.TitleOf(d)));
            var p = G.ProductById(d.ProductId);
            mid.Add(Kit.Dim(p != null ? p.Name + " · open it to decide" : "Open it to decide"));
            row.Add(mid);
            int left = DealText.WeeksLeft(d.Deadline, G.S.Week);
            var fuse = new DealFuse(Narrow ? 56 : 90, 18);
            fuse.Set(DealText.FuseFraction(d.CreatedWeek, d.Deadline, G.S.Week), left <= 0);
            row.Add(fuse);
            row.Add(Kit.Display(DealText.ShortLeft(left), Theme.FsTiny, left <= 0 ? Theme.Red : Theme.TextDim));
            c.Add(row);
            int id = d.Id;
            Kit.Click(c, () => { if (Flows.OpenDilemma != null) Flows.OpenDilemma(Shell, id); else DilemmaModal.Open(Shell, id); });
            return c;
        }

        private VisualElement ExpoRow()
        {
            var c = RowCard(false);
            c.style.borderLeftWidth = 3; c.style.borderLeftColor = Theme.Amber;
            var row = Kit.Row(12);
            row.Add(new Icon(IconKind.Trophy, 26, Theme.Amber));
            var mid = Kit.Col(3);
            mid.style.flexGrow = 1; mid.style.flexShrink = 1;
            mid.Add(Kit.Strong("Pocket Expo " + G.Year + " invitation"));
            mid.Add(Kit.Dim("Take a stand, or skip the show this year"));
            row.Add(mid);
            int deadline = ExpoInvite.DeadlineWeek(G);
            int left = DealText.WeeksLeft(deadline, G.S.Week);
            var fuse = new DealFuse(Narrow ? 56 : 90, 18);
            fuse.Set(DealText.FuseFraction(deadline - 3, deadline, G.S.Week), left <= 0);
            row.Add(fuse);
            row.Add(Kit.Display(DealText.ShortLeft(left), Theme.FsTiny, left <= 0 ? Theme.Red : Theme.TextDim));
            c.Add(row);
            Kit.Click(c, () => ExpoInvite.Open(Shell));
            return c;
        }

        private VisualElement Roster()
        {
            var card = Kit.Card(10);
            card.style.flexShrink = 0;
            card.style.marginBottom = 8;
            foreach (var cp in G.S.Counterparties)
            {
                var r = new VisualElement();
                ReviewKit.ReadOnlyRow(r);
                r.style.paddingTop = 6; r.style.paddingBottom = 6;
                if (!Layout.Wide) r.style.minHeight = Theme.T.RowH;
                r.Add(DealKit.Monogram(cp.Name, 32));   // 32: the initials stay at the 12 u text floor
                var n = Kit.Text(cp.Name, Theme.FsSmall);
                n.style.marginLeft = 10; n.style.flexGrow = 1; n.style.flexShrink = 1;
                r.Add(n);
                if (cp.BlockedUntil >= G.S.Week)
                {
                    var b = Kit.Chip("Not calling", Theme.Red);
                    b.style.marginRight = 10;
                    r.Add(b);
                }
                r.Add(DealKit.Pips(cp.Relationship));
                var c = cp;
                Kit.Tip(r, () => DealText.RelationTip(c) + (c.BlockedUntil >= Session.G.S.Week ? " They will not deal with you until " + Game.DateString(c.BlockedUntil) + "." : ""));
                card.Add(r);
            }
            return card;
        }

        // ---------------------------------------------------------------- detail

        private string Signature(Offer o)
        {
            if (o == null)
            {
                return "none|" + G.S.Week + "|" + G.S.Products.Count;
            }
            string s = o.Id + "|" + o.Accepted + "|" + o.Round + "|" + o.Patience.ToString("0.00") + "|" + o.LastCounter.ToString("0.00") + "|" + DealText.DealUnits(o);
            if (o.Accepted)
            {
                var p = G.ProductById(o.ProductId);
                s += "|" + G.S.Week + "|" + (p != null ? p.Stock + "|" + p.Batches.Count : "");
            }
            return s;
        }

        private void RefreshDetail()
        {
            if (Tween.Now < _stampUntil) return;
            var o = G.OfferById(_sel);
            string sig = Signature(o);
            bool animate = _shownSel != _sel;
            if (!animate && sig == _sig)
            {
                UpdateLive(o);
                return;
            }
            _shownSel = _sel;
            _sig = sig;
            _detail.Clear();
            _actionBar?.Clear();
            _dFuse = null; _gauge = null; _slider = null; _speech = null; _lastLogRow = null; _pip = null;
            _building = animate;
            if (o == null) _detailCard = BuildEmpty();
            else if (o.Accepted) _detailCard = BuildOrder(o);
            else _detailCard = BuildOffer(o);
            if (_listOnly)
            {
                var back = Kit.LinkButton("‹ Deal desk", () => PopDetail(), Theme.Amber);
                back.style.alignSelf = Align.FlexStart;
                back.name = "detail-back";
                var bar = Kit.Row(0);
                bar.Add(back);
                bar.Add(Kit.Spacer());
                if (o != null && !o.Accepted) bar.Add(Kit.LinkButton("Rules ?", () => RulesSheet()));   // up here, so the ask panel starts higher
                _detail.Add(bar);
            }
            _detail.Add(_detailCard);
            if (animate && _detailScroll != null) _detailScroll.scrollOffset = Vector2.zero;   // another offer: from its top
            if (animate) Tween.SlideIn(_detailCard, 36, 0.3f);
            if (_fxCounter && o != null && !o.Accepted) PlayCounterFx(o);
            _fxCounter = false;
        }

        private void UpdateLive(Offer o)
        {
            if (o == null || _dFuse == null) return;
            int deadline = o.Accepted ? o.DeliverBy : o.Deadline;
            int created = o.Accepted ? deadline - 6 : o.CreatedWeek;
            int left = DealText.WeeksLeft(deadline, G.S.Week);
            _dFuse.Set(DealText.FuseFraction(created, deadline, G.S.Week), left <= 0);
            if (_dFuseLabel != null) _dFuseLabel.text = DealText.LeftLabel(left);
        }

        /// <summary>Phone: monogram, name and tags on the left, the fuse on the right, in one 48 u band.</summary>
        private VisualElement NarrowHeader(Offer o, bool order)
        {
            var head = Kit.Row(10);
            head.style.marginBottom = Theme.T.GapS + 2;
            head.Add(DealKit.Monogram(o.Counterparty, 40));
            var col = Kit.Col(4);
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minWidth = 0;
            var name = Kit.Display(o.Counterparty, Theme.FsBig, Theme.Text, true);
            name.style.whiteSpace = WhiteSpace.NoWrap; name.style.overflow = Overflow.Hidden; name.style.textOverflow = TextOverflow.Ellipsis;
            col.Add(name);
            var tags = ProductsUi.Flow(6);
            tags.Add(Kit.Chip(DealText.ShortType(o), order ? Theme.Lime : Theme.Amber));
            var p = G.ProductById(o.ProductId);
            if (p != null) tags.Add(Kit.Chip(p.Name, Theme.TextDim));
            var cp = G.CounterpartyNamed(o.Counterparty);
            var t = Kit.Chip(Game.TemperamentNames[Mathf.Clamp(o.Temperament, 0, 2)], DealText.TemperColor(o.Temperament));
            Kit.Tip(t, () => DealText.TemperTip(o.Temperament) + "\n" + DealText.RelationTip(cp));
            tags.Add(t);
            col.Add(tags);
            head.Add(col);

            int deadline = order ? o.DeliverBy : o.Deadline;
            int created = order ? deadline - 6 : o.CreatedWeek;
            int left = DealText.WeeksLeft(deadline, G.S.Week);
            var fcol = Kit.Col(2);
            fcol.style.alignItems = Align.FlexEnd; fcol.style.flexShrink = 0;
            _dFuseLabel = Kit.Display(DealText.LeftLabel(left), Theme.FsSmall, left <= 0 ? Theme.Red : Theme.Text, true);
            fcol.Add(_dFuseLabel);
            _dFuse = new DealFuse(88, 18);
            _dFuse.Set(DealText.FuseFraction(created, deadline, G.S.Week), left <= 0);
            fcol.Add(_dFuse);
            Kit.Tip(fcol, () => order
                ? "Deliver by " + Game.DateString(o.DeliverBy) + ". The order ships the first week you hold all its units. Late, they take whatever you have at 20% off, and the relationship drops by 2."
                : "The offer lapses after " + Game.DateString(o.Deadline) + " if you neither close nor decline.");
            head.Add(fcol);
            return head;
        }

        private VisualElement DetailHeader(Offer o, bool order)
        {
            if (Narrow) return NarrowHeader(o, order);
            var head = Kit.Row(16);
            head.style.marginBottom = Layout.Wide ? 18 : Theme.T.Gap;
            head.style.flexWrap = Narrow ? Wrap.Wrap : Wrap.NoWrap;
            head.Add(DealKit.Monogram(o.Counterparty, Narrow ? 40 : Layout.Wide ? 60 : 48));
            var col = Kit.Col(6);
            col.style.flexShrink = 1;
            col.Add(Kit.Display(o.Counterparty, 30, Theme.Text, true));
            var tags = ProductsUi.Flow(8, Layout.Wide ? 0 : 4);
            tags.Add(Kit.Chip(Layout.Wide ? DealText.TypeName(o) : DealText.ShortType(o), order ? Theme.Lime : Theme.Amber));
            var p = G.ProductById(o.ProductId);
            if (p != null) tags.Add(Kit.Chip(p.Name, Theme.TextDim));
            var t = Kit.Chip(Game.TemperamentNames[Mathf.Clamp(o.Temperament, 0, 2)], DealText.TemperColor(o.Temperament));
            Kit.Tip(t, () => DealText.TemperTip(o.Temperament));
            tags.Add(t);
            var cp = G.CounterpartyNamed(o.Counterparty);
            var rel = Kit.Row(8);
            rel.Add(Kit.Caps("Relationship"));
            rel.Add(DealKit.Pips(cp.Relationship));
            Kit.Tip(rel, () => DealText.RelationTip(cp));
            tags.Add(rel);
            col.Add(tags);
            head.Add(col);
            head.Add(Kit.Spacer());

            int deadline = order ? o.DeliverBy : o.Deadline;
            int created = order ? deadline - 6 : o.CreatedWeek;
            int left = DealText.WeeksLeft(deadline, G.S.Week);
            var fcol = Kit.Col(6);
            fcol.style.alignItems = Align.FlexEnd;
            fcol.Add(Kit.Caps(order ? "Deliver by " + Game.DateString(deadline) : "Offer lapses after " + Game.DateString(deadline)));
            var fr = Kit.Row(10);
            _dFuse = new DealFuse(Layout.Wide ? 220 : Narrow ? 100 : 160, Narrow ? 18 : 26);
            _dFuse.Set(DealText.FuseFraction(created, deadline, G.S.Week), left <= 0);
            fr.Add(_dFuse);
            _dFuseLabel = Kit.Display(DealText.LeftLabel(left), Theme.Fs, left <= 0 ? Theme.Red : Theme.Text, true);
            _dFuseLabel.style.minWidth = Narrow ? 0 : 120;
            _dFuseLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            fr.Add(_dFuseLabel);
            fcol.Add(fr);
            Kit.Tip(fcol, () => order
                ? "The order ships the first week you hold all its units. After " + Game.DateString(o.DeliverBy) + " they take whatever you have at 20% off, and the relationship drops by 2."
                : "Offers do not wait. If you neither close nor decline by then, it simply lapses.");
            head.Add(fcol);
            return head;
        }

        // ---- open offer

        private VisualElement BuildOffer(Offer o)
        {
            var card = Kit.Card(Layout.Wide ? 24 : 18);
            card.style.flexGrow = 1;
            card.Add(DetailHeader(o, false));

            card.style.minHeight = 0;
            var body = Kit.Row(Layout.Wide ? 24 : 16, Align.Stretch);
            body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.minHeight = 0;
            var left = Kit.Col(16);
            left.style.flexGrow = 1; left.style.flexShrink = 1; left.style.minWidth = 0;
            var right = Kit.Col(Layout.Wide ? 14 : 16);
            right.style.width = _rightW; right.style.flexShrink = 0; right.style.minHeight = 0;
            body.Add(left);
            body.Add(right);
            card.Add(body);

            // Core quotes the live shelf appeal here, which is not the printed review the player knows
            string whyText = string.IsNullOrEmpty(o.Why) ? "They approached you." : o.Why;
            _speech = SpeechFor(o);
            _speech.style.flexShrink = 0;
            if (Narrow)
            {
                // phone: their answer (or, before the first ask, why they called) and the terms run full width above the
                // ask and the ring; the verbs are pinned below, so a whole round of haggling needs no scrolling
                var intro = Kit.Col(8);
                intro.style.marginBottom = Theme.T.Gap;
                if (o.Round > 0) intro.Add(_speech);
                else
                {
                    var why = Kit.Text(whyText, Theme.FsSmall, Theme.Text);
                    why.style.borderLeftWidth = 3; why.style.borderLeftColor = Theme.Amber; why.style.paddingLeft = 8;
                    intro.Add(why);
                }
                intro.Add(Terms(o));
                card.Insert(card.IndexOf(body), intro);
            }
            else
            {
                left.Add(DealKit.Note("Why you're getting this", whyText, Theme.Amber));
                left.Add(Terms(o));
            }
            left.Add(AskPanel(o));

            right.Add(PatiencePanel(o));
            if (!Narrow || o.Round == 0) right.Add(_speech);
            right.Add(CounterLog(o));

            UpdateAsk(o, CurrentAsk(o), false);
            return card;
        }

        private VisualElement Terms(Offer o)
        {
            var row = ProductsUi.Flow(Layout.Wide ? 36 : Narrow ? 28 : 16);
            // once they have countered, the live number is their counter: show that, and keep the opening in the tip
            bool moved = o.Round > 0;
            double their = moved ? o.LastCounter : o.Opening;
            string theirCap = moved ? "Their counter" : "Their opening", totalCap = moved ? "Counter total" : "Opening total";
            string opened = moved ? " They opened at " + DealText.Price(o, o.Opening) + "." : "";
            if (!Narrow) { row.style.paddingTop = 4; row.style.paddingBottom = 4; }
            var p = G.ProductById(o.ProductId);
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder:
                {
                    double weekly = p != null && p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                    row.Add(DealKit.Figure("Units", Game.Units(o.Units), "They want " + Game.Units(o.Units) + " units" + (weekly > 0 ? ", about " + (o.Units / weekly).ToString("0.0") + " weeks of your current retail sales." : ".") + " Retail keeps selling the stock above what you promise here."));
                    row.Add(DealKit.Figure(theirCap, DealText.UnitPrice(their), (p != null
                        ? "Their price a unit. Your shelf price is " + DealText.UnitPrice(p.Price) + "; after the retailer's 25% a normal sale brings you " + DealText.UnitPrice(p.Price * (1 - Defs.ChannelCut)) + "."
                        : "Their price a unit.") + opened));
                    row.Add(DealKit.Figure(totalCap, Game.Money(DealText.Total(o, their)), Game.Units(o.Units) + " units × " + DealText.UnitPrice(their) + ". Paid when the order is delivered."));
                    if (p != null)
                    {
                        double margin = o.LastCounter - p.UnitCost;
                        row.Add(DealKit.Figure("Margin a unit", DealText.UnitPrice(Math.Abs(margin)), "At their current number (" + DealText.UnitPrice(o.LastCounter) + ") against your unit cost of " + DealText.UnitPrice(p.UnitCost) + (margin >= 0 ? "." : ": you would sell below cost."), margin >= 0 ? Theme.Lime : Theme.Red));
                    }
                    break;
                }
                case OfferType.Liquidator:
                {
                    int units = p != null ? Math.Min(p.Stock, o.Units) : o.Units;
                    row.Add(DealKit.Figure("Units", Game.Units(units), "All the stock you hold. They take what is in the warehouse the day you close."));
                    row.Add(DealKit.Figure(theirCap, DealText.UnitPrice(their), (p != null
                        ? "Their price a unit, against your unit cost of " + DealText.UnitPrice(p.UnitCost) + ". You take a loss, but the cash comes now and the stock stops tying it up."
                        : "Their price a unit.") + opened));
                    row.Add(DealKit.Figure(totalCap, Game.Money(their * units), Game.Units(units) + " units × " + DealText.UnitPrice(their) + ", paid the day you close."));
                    if (units > 20_000) row.Add(DealKit.Figure("Brand", "−0.02", "Dumping more than 20k units on the cheap tells buyers in this band that your devices do not hold their value.", Theme.Red));
                    break;
                }
                case OfferType.BridgeInvestor:
                {
                    row.Add(DealKit.Figure("Stake", o.Units + "%", "The share of the company they want. It is fixed: you haggle over the cash, not the stake."));
                    row.Add(DealKit.Figure(theirCap, Game.Money(their), "Their opening is about 26 weeks of your current spending." + opened));
                    row.Add(DealKit.Figure("Implied value", Game.Money(their / Math.Max(0.01, o.Units / 100.0)), "What their number says the whole company is worth: " + Game.Money(their) + " for " + o.Units + "%."));
                    break;
                }
            }
            return row;
        }

        private double CurrentAsk(Offer o)
        {
            double lo = o.LastCounter, hi = 1.5 * o.Opening;
            double a;
            if (!_ask.TryGetValue(o.Id, out a)) a = DealText.Snap(o, Math.Min(hi, o.LastCounter * 1.10));
            return Math.Max(lo, Math.Min(hi, a));
        }

        private VisualElement AskPanel(Offer o)
        {
            var panel = DealKit.Panel(Narrow ? 12 : 18);
            var top = Kit.Row(10);
            top.Add(Kit.Caps("Your ask" + (DealText.PerUnit(o) ? ", a unit" : ", cash for " + o.Units + "%"), Theme.Amber));
            top.Add(Kit.Spacer());
            if (Layout.Wide && !Layout.Touch)
            {
                var how = Kit.Chip("?  The rules", Theme.TextDim);
                Kit.Tip(how, () => DealText.Rules);
                top.Add(how);
            }
            else if (Layout.Wide) top.Add(Kit.LinkButton("The rules", () => RulesSheet()));   // else the list header has it
            panel.Add(top);

            var nums = Kit.Row(14, Align.FlexEnd);
            nums.style.marginTop = 6;
            nums.style.flexWrap = Wrap.Wrap;
            _askLabel = Kit.Display("", 48, Theme.Amber, true);
            nums.Add(_askLabel);
            _askDelta = Kit.Dim("", Theme.FsSmall);
            _askDelta.style.marginBottom = 10;
            nums.Add(_askDelta);
            VisualElement tot;
            if (Layout.Wide)
            {
                nums.Add(Kit.Spacer());
                tot = Kit.Col(2);
                tot.style.alignItems = Align.FlexEnd;
            }
            else { tot = ProductsUi.Flow(8); tot.style.marginTop = Theme.T.GapS; }   // one line: total, then the gain
            if (!Narrow) tot.Add(Kit.Caps(DealText.PerUnit(o) ? "Projected total" : "Cash raised"));
            _totalLabel = Kit.Display("", Layout.Wide ? 30 : Theme.FsBig, Theme.Text, true);
            tot.Add(_totalLabel);
            _totalDelta = Kit.Dim("", Theme.FsSmall);
            tot.Add(_totalDelta);
            Kit.Tip(tot, () => DealText.PerUnit(o)
                ? "Your ask times " + Game.Units(DealText.DealUnits(o)) + " units, if they accept it. The line below compares it with taking their current number."
                : "The cash you raise for " + o.Units + "% of the company, if they accept.");
            if (Layout.Wide) { nums.Add(tot); panel.Add(nums); }
            else if (Narrow) { _askDelta.style.marginBottom = 0; top.Add(_askDelta); }   // the stepper shows the ask itself
            else { panel.Add(nums); panel.Add(tot); }

            double lo = o.LastCounter, hi = Math.Max(1.5 * o.Opening, o.LastCounter + DealText.Step(o));
            _askStep = null;
            if (!Layout.Wide)
            {
                // touch: [−$1][−10¢] value [+10¢][+$1] (LAYOUT §5.5); the slider stays as the coarse overview
                double st = DealText.Step(o);
                _askStep = new Kit.Stepper((float)CurrentAsk(o), (float)lo, (float)hi, (float)st, v => DealText.Price(o, v), v => UpdateAsk(o, v, true), Narrow && _askW < 252 ? 0 : (float)(st * 10), Narrow ? 64 : 96);
                _askStep.style.marginTop = Narrow ? 4 : 10;
                _askStep.style.alignSelf = Align.FlexStart;
                panel.Add(_askStep);
                if (Narrow) panel.Add(tot);
            }
            _slider = null;
            if (!Narrow)   // phone: the stepper (hold to run, tap the value to type) covers the range and saves the height
            {
                _slider = Kit.Slider((float)lo, (float)hi, (float)CurrentAsk(o), v => UpdateAsk(o, v, true));
                _slider.style.marginTop = Layout.Wide ? 12 : 4;
                panel.Add(_slider);
            }
            var scale = Kit.Row(0);
            scale.style.marginTop = 4;
            var l0 = Kit.Dim((o.Round > 0 ? "Their counter " : "Their opening ") + DealText.Price(o, lo), Theme.FsTiny);
            scale.Add(l0);
            scale.Add(Kit.Spacer());
            var l1 = Kit.Dim("Cap " + DealText.Price(o, hi), Theme.FsTiny);
            Kit.Tip(l1, () => "You cannot ask for more than 1.5 times their opening (" + DealText.Price(o, o.Opening) + ").");
            scale.Add(l1);
            if (!Narrow) panel.Add(scale);

            var cost = Kit.Row(10);
            cost.style.marginTop = Narrow ? 2 : Layout.Wide ? 14 : 8;
            cost.style.minHeight = Narrow ? 20 : 28;
            _costLabel = Kit.Strong("", Narrow ? Theme.FsSmall : Theme.Fs);
            _costLabel.style.flexShrink = 1;
            cost.Add(_costLabel);
            Kit.Tip(cost, () => "The patience this ask burns if they refuse it: 20, plus 2 for every 1% over the most they can pay. It is taken only if they refuse.");
            panel.Add(cost);

            if (PlayerPrefs.GetInt(PipKey, 0) == 0)
            {
                var pr = Kit.Row(10);
                pr.style.marginTop = Narrow ? 4 : 10;
                pr.Add(Kit.Caps("Pip", Theme.Amber));
                _pip = Kit.Text("", Theme.FsSmall, Theme.Text);
                _pip.style.flexShrink = 1;
                pr.Add(_pip);
                panel.Add(pr);
            }

            var btns = Kit.Row(10);
            btns.style.marginTop = 14;
            btns.style.flexWrap = Wrap.Wrap;
            _send = Kit.Button("Send ask", () => SendAsk(o.Id), Kit.BtnKind.Primary);
            btns.Add(_send);
            var accept = Kit.Button("Accept " + DealText.Price(o, o.LastCounter), () => AcceptTheirs(o.Id));
            Kit.Tip(accept, () => "Close now at their " + (o.Round > 0 ? "latest counter" : "opening") + ": " + Game.Money(DealText.Total(o, o.LastCounter)) + (DealText.PerUnit(o) ? " for " + Game.Units(DealText.DealUnits(o)) + " units." : " for " + o.Units + "% of the company."));
            btns.Add(accept);
            btns.Add(Kit.Spacer());
            if (!Layout.Wide) btns.Add(Kit.Fixed(24));   // Decline sits at least 24 u from the others (LAYOUT §4.6)
            var decline = Kit.Button("Decline", () => Decline(o.Id), Kit.BtnKind.Danger, true);
            Kit.Tip(decline, () => "Turn the offer down politely. The relationship does not change.");
            btns.Add(decline);
            if (!Layout.Wide && _actionBar == null)
            {
                // tablet: the three do not fit one line, and Decline wrapped alone to an indented second one
                btns.Clear();
                btns.style.flexWrap = Wrap.NoWrap;
                _send.style.flexGrow = 1; accept.style.flexGrow = 1;
                btns.Add(_send); btns.Add(accept);
                panel.Add(btns);
                var low = Kit.Row(0);
                low.style.marginTop = Theme.T.Gap;
                low.Add(Kit.Spacer());
                low.Add(decline);
                panel.Add(low);
            }
            else if (_actionBar != null) { btns.style.marginTop = Theme.T.GapS + 2; btns.style.flexWrap = Wrap.NoWrap; _actionBar.Add(btns); }
            else panel.Add(btns);
            return panel;
        }

        private VisualElement PatiencePanel(Offer o)
        {
            var panel = DealKit.Panel(Layout.Wide ? 16 : 10);
            panel.style.alignItems = Align.Center;
            var cap = Kit.Caps("Their patience");
            panel.Add(cap);
            float gs = Layout.Wide ? 200 : Narrow ? 104 : Mathf.Clamp(_rightW - 40, 96, 200);
            _gaugeBox = new VisualElement();
            _gaugeBox.style.width = gs; _gaugeBox.style.height = gs;
            _gaugeBox.style.marginTop = 4;
            var cp = G.CounterpartyNamed(o.Counterparty);
            _gauge = new PatienceGauge(gs) { Value = (float)o.Patience, Max = Mathf.Max(100, 100 + 10 * cp.Relationship, (float)o.Patience) };
            _gaugeBox.Add(_gauge);
            var center = new VisualElement();
            center.style.position = Position.Absolute;
            center.style.left = 0; center.style.right = 0; center.style.top = 0; center.style.bottom = 0;
            center.style.alignItems = Align.Center; center.style.justifyContent = Justify.Center;
            center.pickingMode = PickingMode.Ignore;
            _gaugeNum = Kit.Display(Math.Max(0, o.Patience).ToString("0"), gs < 150 ? 32 : 48, PatienceGauge.LevelColor((float)o.Patience), true);
            _gaugeNum.pickingMode = PickingMode.Ignore;
            center.Add(_gaugeNum);
            var of = Kit.Dim("of " + _gauge.Max.ToString("0"), Theme.FsTiny);
            of.pickingMode = PickingMode.Ignore;
            center.Add(of);
            _gaugeBox.Add(center);
            Kit.Tip(_gaugeBox, () => "Patience starts at 100, plus 10 for each relationship point (" + (cp.Relationship >= 0 ? "+" : "") + cp.Relationship + " here). A refused ask burns some, shown in red before you send. At zero they walk away.");
            panel.Add(_gaugeBox);
            _gaugeAfter = Kit.Dim("", Theme.FsSmall);
            _gaugeAfter.style.unityTextAlign = TextAnchor.MiddleCenter;
            panel.Add(_gaugeAfter);
            return panel;
        }

        private VisualElement SpeechFor(Offer o)
        {
            string line;
            if (o.Round > 0 && !string.IsNullOrEmpty(o.Tone))
                line = o.Tone + " We can do " + DealText.Price(o, o.LastCounter) + (DealText.PerUnit(o) ? " a unit." : ".");
            else if (o.Type == (int)OfferType.BridgeInvestor)
                line = "We can put in " + Game.Money(o.Opening) + " for " + o.Units + "% of the company.";
            else if (o.Type == (int)OfferType.Liquidator)
                line = "We'll clear the lot at " + DealText.UnitPrice(o.Opening) + " a unit. Cash this week.";
            else
                line = "We'd take " + Game.Units(DealText.DealUnits(o)) + " units at " + DealText.UnitPrice(o.Opening) + " each.";
            var accent = o.Round == 0 ? Theme.TextDim : o.Tone.StartsWith("We're close") ? Theme.Lime : o.Tone.StartsWith("Well above") ? Theme.Red : Theme.Warn;
            VisualElement s;
            if (Narrow && o.Round > 0)
            {
                // phone: the header already carries their monogram, so the reply is one ruled line, not a bubble
                var said = Kit.Text("\u201C" + line + "\u201D", Theme.FsSmall, Theme.Text);
                said.style.unityFontStyleAndWeight = FontStyle.Italic;
                said.style.borderLeftWidth = 3; said.style.borderLeftColor = accent; said.style.paddingLeft = 8;
                s = said;
            }
            else s = DealKit.Speech(o.Counterparty, line, accent);
            if (o.Round > 0)
                Kit.Tip(s, () => o.Tone.StartsWith("We're close") ? "\"We're close\": your last ask was under 5% above the most they can pay."
                    : o.Tone.StartsWith("Well above") ? "\"Well above what we can do\": your last ask was more than 15% above the most they can pay."
                    : "Your last ask was 5–15% above the most they can pay.");
            return s;
        }

        private VisualElement CounterLog(Offer o)
        {
            var col = Kit.Col(0);
            col.style.flexGrow = 1; col.style.flexShrink = 1; col.style.minHeight = 0;
            var head = Kit.Row(8);
            head.style.marginBottom = 4;
            head.Add(Kit.Caps("At the table"));
            head.Add(Kit.Spacer());
            head.Add(Kit.Caps(o.Round == 0 ? "No rounds yet" : "Round " + o.Round, Theme.TextFaint));
            col.Add(head);
            // newest first, in a bounded scroll so long haggles never spill off the card (Wide). Off Wide the detail
            // scrolls as one page, so the log is a plain list; on Compact it folds behind "Table log ▾".
            VisualElement scroll;
            if (Layout.Wide) { var sv = Kit.Scroll(); sv.style.minHeight = 0; scroll = sv.contentContainer; col.Add(sv); }
            else
            {
                scroll = new VisualElement();
                col.Add(scroll);
                if (Narrow)
                {
                    var list = scroll;
                    list.style.display = _logOpen ? DisplayStyle.Flex : DisplayStyle.None;
                    Label lbl = null;
                    var tg = Kit.LinkButton(_logOpen ? "Table log ▴" : "Table log ▾", () =>
                    {
                        _logOpen = !_logOpen;
                        list.style.display = _logOpen ? DisplayStyle.Flex : DisplayStyle.None;
                        if (lbl != null) lbl.text = _logOpen ? "Table log ▴" : "Table log ▾";
                    }, Theme.TextDim);
                    lbl = tg.Q<Label>();
                    tg.style.alignSelf = Align.FlexStart;
                    col.Insert(1, tg);
                }
            }
            var log = DealLog.For(G, o.Id);
            int earlier = Math.Max(0, o.Round - log.Count);
            for (int i = log.Count - 1; i >= 0; i--)
            {
                var r = log[i];
                if (r.Result != AskResult.Countered) continue;
                int round = earlier + i + 1;
                var counter = LogRow("They countered", DealText.Price(o, r.Counter), r.Tone, Theme.Text, "Round " + round);
                if (_lastLogRow == null) _lastLogRow = counter;
                scroll.Add(counter);
                scroll.Add(LogRow("You asked", DealText.Price(o, r.Ask), "−" + r.Cost.ToString("0") + " patience", Theme.Amber, ""));
            }
            if (earlier > 0)
                scroll.Add(LogRow("Earlier rounds", DealText.Price(o, o.LastCounter), "latest counter", Theme.TextDim, earlier + " before this session"));
            scroll.Add(LogRow("They opened", DealText.Price(o, o.Opening), "", Theme.TextDim, Game.DateString(o.CreatedWeek)));
            return col;
        }

        private static VisualElement LogRow(string who, string value, string note, Color color, string meta)
        {
            var r = Kit.Row(10);
            r.style.paddingTop = 6; r.style.paddingBottom = 6;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
            var w = Kit.Col(0);
            w.style.width = Layout.Wide ? 132 : 96; w.style.flexShrink = 0;
            w.Add(Kit.Text(who, Theme.FsSmall, Theme.TextDim));
            if (!string.IsNullOrEmpty(meta)) w.Add(Kit.Text(meta, Theme.FsTiny, Theme.TextFaint));
            r.Add(w);
            r.Add(Kit.Display(value, Theme.Fs, color, true));
            r.Add(Kit.Spacer());
            if (!string.IsNullOrEmpty(note))
            {
                var n = Kit.Text(note, Theme.FsTiny, note.StartsWith("−") ? Theme.Red : Theme.TextDim);
                n.style.flexShrink = 1; n.style.maxWidth = 150; n.style.unityTextAlign = TextAnchor.MiddleRight;
                r.Add(n);
            }
            return r;
        }

        private void UpdateAsk(Offer o, double v, bool fromUser)
        {
            if (G.OfferById(o.Id) == null || _askLabel == null) return;
            v = DealText.Snap(o, v);
            v = Math.Max(o.LastCounter, Math.Min(1.5 * o.Opening, v));
            _ask[o.Id] = v;
            if (_slider != null && Math.Abs(_slider.value - v) > 1e-4) _slider.SetValueWithoutNotify((float)v);
            _askStep?.SetValueWithoutNotify((float)v);

            double cost = AtTheirNumber(o, v) ? 0 : G.PatienceCost(o, v);
            double after = o.Patience - cost;
            bool walks = cost > 0 && after <= 0;
            _askLabel.text = DealText.Price(o, v);
            double pct = o.LastCounter > 0 ? (v / o.LastCounter - 1) * 100 : 0;
            _askDelta.text = pct < 0.5 ? "their number" : Narrow ? "+" + pct.ToString("0") + "%" : "+" + pct.ToString("0") + "% over their " + (o.Round > 0 ? "counter" : "opening");
            double total = DealText.Total(o, v), base0 = DealText.Total(o, o.LastCounter);
            _totalLabel.text = Game.Money(total) + (Narrow && DealText.PerUnit(o) ? " total" : "");
            _totalDelta.text = total - base0 >= 1 ? "+" + Game.Money(total - base0) + (Narrow ? "" : " over taking theirs") : Narrow ? "" : "same as taking theirs";

            if (cost <= 0)
            {
                _costLabel.text = "No patience cost";
                _costLabel.style.color = Theme.Lime;
            }
            else if (walks)
            {
                _costLabel.text = "−" + cost.ToString("0") + " patience: they would walk away (relationship −1)";
                _costLabel.style.color = Theme.Red;
            }
            else
            {
                _costLabel.text = "If they refuse: −" + cost.ToString("0") + " patience, " + Math.Max(0, after).ToString("0") + " left";
                _costLabel.style.color = after <= 30 ? Theme.Red : Theme.Warn;
            }
            if (_send != null) _send.text = walks ? "Send ask anyway" : "Send ask";
            if (_pip != null) _pip.text = PipLine(o, cost, walks);

            if (_gauge != null)
            {
                _gauge.Cost = (float)Math.Max(0, cost);
                _gauge.Redraw();
                _gaugeAfter.text = cost <= 0 ? "This ask costs nothing" : walks ? "This ask empties it" : "After a refusal: " + after.ToString("0");
                _gaugeAfter.style.color = cost <= 0 ? Theme.TextDim : walks ? Theme.Red : Theme.Warn;
                // the tremble: a costly ask makes the gauge shiver, harder the more it costs
                if (fromUser && cost > 0 && Tween.Now - _lastShake > 0.2f && Math.Abs(cost - _lastCost) >= 1.5)
                {
                    _lastShake = Tween.Now;
                    Tween.Shake(_gaugeBox, Mathf.Clamp(1.2f + (float)cost / 30f, 1.2f, walks ? 5f : 3.5f), 0.22f);
                }
            }
            _lastCost = cost;
        }

        /// <summary>The guided first negotiation (§12.3 step 10): one line from Pip, until the first deal closes.</summary>
        private static string PipLine(Offer o, double cost, bool walks)
        {
            if (walks) return "That ask empties their patience. They would walk, and remember it.";
            if (o.Round == 0)
                return cost > 0 ? "The red on the ring is what a refusal costs. Their tone will tell you how far off you are."
                                : "They opened low on purpose. Nudge your ask up and watch the ring.";
            if (o.Patience <= 40) return "Their patience is thin. Their counter is still on the table.";
            if (o.Tone.StartsWith("We're close")) return "They're close. Don't get greedy.";
            if (o.Tone.StartsWith("Well above")) return "Well above means more than 15% over. Step down a good way.";
            return "Warmer. Step down a little and try again.";
        }

        private void PlayCounterFx(Offer o)
        {
            if (_gauge == null) return;
            float from = (float)_fxFrom, to = (float)o.Patience;
            var gauge = _gauge; var num = _gaugeNum;
            Tween.To(0.7f, k =>
            {
                float v = Mathf.Lerp(from, to, k);
                gauge.Value = v;
                gauge.Redraw();
                num.text = Mathf.Max(0, v).ToString("0");
                num.style.color = PatienceGauge.LevelColor(v);
            }, Tween.OutCubic, null, 0.05f, gauge);
            Tween.Shake(_gaugeBox, 7, 0.45f);
            if (_speech != null) Tween.PopIn(_speech, 0.38f, 0.25f);
            if (_lastLogRow != null) Tween.SlideIn(_lastLogRow, 30, 0.3f, 0.35f);
            Sfx.Tick(0.8f);
        }

        // ---------------------------------------------------------------- verbs

        /// <summary>An ask at their own number is just accepting it (also guards Core's rare reservation-below-opening case).</summary>
        private static bool AtTheirNumber(Offer o, double ask) { return ask <= o.LastCounter + DealText.Step(o) * 0.5; }

        private bool Stamping { get { return Tween.Now < _stampUntil; } }

        private void SendAsk(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;
            double ask = CurrentAsk(o);
            if (AtTheirNumber(o, ask)) { AcceptTheirs(id); return; }
            double before = o.Patience;
            double cost = G.PatienceCost(o, ask);
            var res = G.Ask(id, ask);   // Core records the round in o.History (read back through DealLog)
            switch (res)
            {
                case AskResult.Accepted:
                    Stamp("DEAL", Theme.Company(G.S.CompanyColor), true);
                    break;
                case AskResult.Countered:
                    _fxCounter = true;
                    _fxFrom = before;
                    Session.Changed();
                    break;
                case AskResult.Walked:
                    Sfx.Error();
                    Stamp("WALKED", Theme.Red, false);
                    Shell.Toast(o.Counterparty + " walked away from the table. Relationship −1.", Theme.Red, IconKind.Warn);
                    break;
                default:
                    Sfx.Error();
                    break;
            }
        }

        private void AcceptTheirs(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;
            G.AcceptOffer(id);
            Stamp("DEAL", Theme.Company(G.S.CompanyColor), true);
        }

        private void Decline(int id)
        {
            if (Stamping) return;
            var o = G.OfferById(id);
            if (o == null || o.Accepted) return;   // Core's DeclineOffer would drop an accepted order
            G.DeclineOffer(id);
            _sel = -1;
            Session.Changed();
        }

        private void Stamp(string text, Color color, bool deal)
        {
            if (_detailCard == null) { Session.Changed(); return; }
            _detailCard.style.position = Position.Relative;
            _stampUntil = Tween.Now + 1.9f;
            if (deal) { Sfx.Coin(); PlayerPrefs.SetInt(PipKey, 1); }
            DealKit.Stamp(_detailCard, text, color, () =>
            {
                _stampUntil = 0;
                _sig = null;
                Session.Changed();
            }, deal);
            Session.Changed();   // cash, inbox and badge move with the thump; the detail pane waits for the stamp
        }

        // ---- accepted order in delivery

        private VisualElement BuildOrder(Offer o)
        {
            var card = Kit.Card(Layout.Wide ? 24 : 18);
            card.style.flexGrow = 1;
            card.Add(DetailHeader(o, true));
            var p = G.ProductById(o.ProductId);
            int stock = p != null ? p.Stock : 0;
            int have = Math.Min(stock, o.Units);
            double pay = o.Units * o.AgreedPrice;

            var body = Kit.Row(Layout.Wide ? 24 : 16, Align.FlexStart);
            if (Narrow) { body.style.flexDirection = FlexDirection.Column; body.style.alignItems = Align.Stretch; }
            var left = Kit.Col(16);
            left.style.flexGrow = 1; left.style.flexShrink = 1; left.style.minWidth = 0;
            var right = Kit.Col(Layout.Wide ? 14 : 16);
            if (Narrow) right.style.marginTop = Theme.T.Gap;
            else { right.style.width = Layout.Wide ? 380 : _rightW + 40; right.style.flexShrink = 0; }
            body.Add(left); body.Add(right);
            card.Add(body);

            left.Add(DealKit.Note("The deal", Game.Units(o.Units) + " units at " + DealText.UnitPrice(o.AgreedPrice) + " each, agreed. They pay " + Game.Money(pay) + " the first week you hold all " + Game.Units(o.Units) + " units.", Theme.Lime));

            var prog = DealKit.Panel(18);
            var pr = Kit.Row(12, Align.FlexEnd);
            var st = Kit.Col(2);
            st.Add(Kit.Caps("Units ready"));
            var big = Kit.Display(Game.Units(have) + " / " + Game.Units(o.Units), 44, have >= o.Units ? Theme.Lime : Theme.Text, true);
            st.Add(big);
            pr.Add(st);
            pr.Add(Kit.Spacer());
            int shortBy = o.Units - have;
            var sh = Kit.Strong(shortBy > 0 ? "Short by " + Game.Units(shortBy) : "Ships at the next week tick", Theme.Fs, shortBy > 0 ? Theme.Warn : Theme.Lime);
            sh.style.marginBottom = 8;
            pr.Add(sh);
            prog.Add(pr);
            var bar = new Kit.Bar(have >= o.Units ? Theme.Lime : Theme.Warn, 12);
            bar.style.marginTop = 10;
            prog.Add(bar);
            float target = o.Units > 0 ? have / (float)o.Units : 0;
            if (_building) Tween.To(0.6f, k => bar.SetValue(target * k), Tween.OutCubic, null, 0.1f, bar);
            else bar.SetValue(target);
            Kit.Tip(prog, () => "Units in stock against the order. Retail keeps selling only the stock above the " + Game.Units(o.Units) + " promised, so the order fills as batches land.");
            left.Add(prog);

            // batches on the way, and whether they land in time
            var inc = Kit.Col(0);
            inc.Add(Kit.Caps("Batches on the way"));
            int incoming = 0;
            if (p != null)
                foreach (var b in p.Batches)
                {
                    incoming += b.Units;
                    bool inTime = b.ArrivalWeek <= o.DeliverBy;
                    var r = Kit.Row(10);
                    r.style.paddingTop = 7; r.style.paddingBottom = 7;
                    r.style.borderBottomWidth = 1; r.style.borderBottomColor = Theme.Hairline;
                    r.Add(Kit.Display(Game.Units(b.Units) + " units", Theme.Fs, Theme.Text, true));
                    r.Add(Kit.Dim("land " + Game.DateString(b.ArrivalWeek)));
                    r.Add(Kit.Spacer());
                    r.Add(Kit.Chip(inTime ? "In time" : "Too late", inTime ? Theme.Lime : Theme.Red));
                    inc.Add(r);
                }
            if (incoming == 0)
            {
                var n = Kit.Dim(shortBy > 0 ? "None. Without a new batch this order will be late." : "None needed: you hold enough.");
                n.style.marginTop = 6;
                if (shortBy > 0) n.style.color = Theme.Warn;
                inc.Add(n);
            }
            left.Add(inc);

            var btns = Kit.Row(10);
            btns.style.flexWrap = Wrap.Wrap;
            btns.Add(Kit.Button("Order stock", () =>
            {
                if (Flows.OpenOrder != null) Flows.OpenOrder(Shell, o.ProductId);
                else Shell.Show(ScreenId.Products);
            }, shortBy > 0 && incoming < shortBy ? Kit.BtnKind.Primary : Kit.BtnKind.Normal));
            if (Flows.OpenProduct != null) btns.Add(Kit.Button("Open product", () => Flows.OpenProduct(Shell, o.ProductId), Kit.BtnKind.Ghost));
            left.Add(btns);

            var outcome = DealKit.Panel(18);
            outcome.Add(Kit.Caps("What happens"));
            outcome.Add(Kit.Fixed(-1, 10));
            outcome.Add(Outcome("On time", Game.Money(pay), "Paid in full. Awareness of the " + (p != null ? p.Name : "device") + " +3, relationship +1.", Theme.Lime));
            outcome.Add(Kit.Fixed(-1, 12));
            outcome.Add(Outcome("Late", Game.Money(have * o.AgreedPrice * 0.8), "After " + Game.DateString(o.DeliverBy) + " they take the " + Game.Units(have) + " units you hold today at 20% off, and the relationship drops by 2.", Theme.Red));
            right.Add(outcome);

            if (p != null)
            {
                double weekly = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                var info = DealKit.Panel(18);
                info.Add(Kit.Caps(p.Name));
                info.Add(Kit.Fixed(-1, 8));
                var r = Kit.Row(Layout.Wide ? 28 : 14);
                r.style.flexWrap = Wrap.Wrap;
                r.Add(DealKit.Figure("Stock", Game.Units(stock), "Units in the warehouse, including the ones promised to this order.", null, Theme.Fs + 4));
                r.Add(DealKit.Figure("Retail / wk", Game.Units(weekly), "Units sold in shops last week. They come out of the stock above what is promised.", null, Theme.Fs + 4));
                r.Add(DealKit.Figure("Unit cost", DealText.UnitPrice(p.UnitCost), "What one unit costs you to make. Agreed price " + DealText.UnitPrice(o.AgreedPrice) + ": " + DealText.UnitPrice(o.AgreedPrice - p.UnitCost) + " margin a unit.", null, Theme.Fs + 4));
                info.Add(r);
                right.Add(info);
            }
            return card;
        }

        private static VisualElement Outcome(string label, string value, string text, Color c)
        {
            var col = Kit.Col(2);
            var r = Kit.Row(10);
            r.Add(Kit.Dot(c, 8));
            r.Add(Kit.Strong(label, Theme.FsSmall));
            r.Add(Kit.Spacer());
            r.Add(Kit.Display(value, Theme.Fs, c, true));
            col.Add(r);
            var t = Kit.Dim(text, Theme.FsSmall);
            t.style.marginLeft = 18;
            col.Add(t);
            return col;
        }

        // ---- nothing selected: what brings offers

        private VisualElement BuildEmpty()
        {
            var card = Kit.Card(Layout.Wide ? 28 : 18);
            card.style.flexGrow = 1;
            var top = Kit.Row(18);
            top.Add(new Icon(IconKind.Offers, Layout.Wide ? 56 : 36, Theme.TextFaint));
            var tc = Kit.Col(4);
            tc.Add(Kit.Display("The phone is quiet", 30, Theme.Text, true));
            tc.Add(Kit.Dim("Nobody calls about a device they have not noticed. Here is what each kind of caller is waiting for."));
            top.Add(tc);
            card.Add(top);
            card.Add(Kit.Divider());

            var mine = new List<Product>();
            foreach (var p in G.S.Products) if (p.Owner < 0 && G.OnSale(p)) mine.Add(p);

            card.Add(Kit.Caps("Retail bulk orders", Theme.Amber));
            card.Add(Kit.Dim("Retailers call about a device launched 2 to 30 weeks ago that sells 1,000+ a week and rates 6 or more."));
            card.Add(Kit.Fixed(-1, 8));
            if (mine.Count == 0) card.Add(Kit.Text("You have no device on sale yet.", Theme.FsSmall, Theme.TextDim));
            foreach (var p in mine)
            {
                int age = G.S.Week - p.LaunchWeek;
                double weekly = G.BulkRate(p);
                var r = Kit.Row(10);
                r.style.marginBottom = 6;
                r.style.flexWrap = Wrap.Wrap;
                var n = Kit.Strong(p.Name, Theme.FsSmall);
                n.style.width = Narrow ? 96 : 150;
                r.Add(n);
                r.Add(Check(Game.Units(weekly) + " a week", weekly >= 1000, "Retail sales: last week or the 4-week average, whichever is higher (a stock-out week does not count against you). Retailers call at 1,000 a week."));
                r.Add(Check("rated " + p.Reff.ToString("0.0"), p.Reff >= 6, "Shelf appeal (the live rating). Retailers want 6 or more."));
                r.Add(Check("week " + age + " on sale", age >= 2 && age <= 30, "Weeks since launch. Retailers order between week 2 and week 30."));
                card.Add(r);
            }
            card.Add(Kit.Fixed(-1, 14));
            card.Add(Kit.Caps("Liquidators", Theme.Amber));
            card.Add(Kit.Dim("Liquidators call when stock piles up: 12+ weeks of sales in the warehouse (over 500 units), or stock left on a device in clearance."));
            card.Add(Kit.Fixed(-1, 8));
            foreach (var p in mine)
            {
                double wos = G.OverstockWeeks(p);
                int age2 = G.S.Week - p.LaunchWeek;
                var r = Kit.Row(10);
                r.style.marginBottom = 6;
                r.style.flexWrap = Wrap.Wrap;
                var n = Kit.Strong(p.Name, Theme.FsSmall);
                n.style.width = Narrow ? 96 : 150;
                r.Add(n);
                r.Add(Check((double.IsInfinity(wos) || wos > 999 ? "—" : wos.ToString("0")) + " weeks of stock", wos >= Game.LiquidatorWeeks && p.Stock > 500 && age2 >= Game.LiquidatorMinAge, "Unreserved stock divided by steady weekly sales. Liquidators call at " + Game.LiquidatorWeeks.ToString("0") + " weeks or more, once a device has been on sale " + Game.LiquidatorMinAge + " weeks."));
                r.Add(Check(Game.Units(p.Stock) + " units", p.Stock > 500, "Units in the warehouse."));
                card.Add(r);
            }
            card.Add(Kit.Fixed(-1, 14));
            int next = G.S.LastOfferWeek + (G.Year >= 2010 ? 3 : 5);
            var pace = Kit.Dim(G.S.LastOfferWeek > 0 && next > G.S.Week
                ? "The last offer came in " + Game.DateString(G.S.LastOfferWeek) + ". The next can come from " + Game.DateString(next) + "."
                : "When a trigger holds, an offer has up to a 35% chance of arriving each week.");
            card.Add(pace);
            return card;
        }

        private static VisualElement Check(string text, bool ok, string tip)
        {
            var c = Kit.Chip(text, ok ? Theme.Lime : Theme.TextDim, false);
            Kit.Tip(c, () => tip);
            return c;
        }
    }
}
