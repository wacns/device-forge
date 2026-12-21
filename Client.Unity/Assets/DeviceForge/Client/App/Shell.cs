using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.App
{
    public enum ScreenId { Home, Bench, Research, Market, Products, Offers, Company, Finance }

    /// <summary>A full-area instrument (GAME_DESIGN §13.1). Screens build once and refresh on change.</summary>
    public abstract class Instrument
    {
        public Shell Shell;
        public VisualElement Root;
        protected Game G { get { return Session.G; } }
        public abstract string Title { get; }
        public abstract void Build(VisualElement root);
        public virtual void Refresh() { }
        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual void OnWeek(List<GameEvent> events) { }
        public virtual void Update() { }
    }

    /// <summary>
    /// The frame around every screen: left rail, top bar (date, speed, cash, RP), the instrument area,
    /// the bottom ticker, and the modal and toast layers. Owns the router.
    /// </summary>
    public sealed class Shell
    {
        public readonly VisualElement Root;
        public readonly VisualElement Content;
        public readonly VisualElement ModalLayer;
        public readonly VisualElement ToastLayer;
        private readonly Dictionary<ScreenId, Instrument> _screens = new Dictionary<ScreenId, Instrument>();
        private readonly Dictionary<ScreenId, VisualElement> _railButtons = new Dictionary<ScreenId, VisualElement>();
        private readonly Dictionary<ScreenId, Label> _badges = new Dictionary<ScreenId, Label>();
        public ScreenId Current { get; private set; }
        public Instrument CurrentScreen { get { Instrument s; _screens.TryGetValue(Current, out s); return s; } }
        private readonly List<VisualElement> _modals = new List<VisualElement>();

        // top bar parts
        private Label _date, _cash, _rp, _company;
        private LineChart _cashSpark;
        private readonly VisualElement[] _speedBtns = new VisualElement[5];
        private double _shownCash;
        private Label _tickerText;
        private int _tickerCount;

        public Shell(VisualElement root)
        {
            Root = root;
            root.AddToClassList("df-root");
            root.style.flexDirection = FlexDirection.Row;
            root.style.backgroundColor = Theme.Ink;

            root.Add(BuildRail());
            var main = new VisualElement();
            main.style.flexGrow = 1;
            main.style.flexDirection = FlexDirection.Column;
            main.style.minWidth = 0;
            main.style.flexShrink = 1;
            main.style.flexBasis = 0;
            var top = BuildTopBar();
            top.style.flexShrink = 0;   // a tall screen must not squeeze the top bar or ticker
            main.Add(top);
            Content = new VisualElement();
            Content.style.flexGrow = 1;
            Content.style.flexShrink = 1;
            Content.style.flexBasis = 0;
            Content.style.minHeight = 0;
            Content.style.overflow = Overflow.Hidden;
            main.Add(Content);
            var ticker = BuildTicker();
            ticker.style.flexShrink = 0;
            main.Add(ticker);
            root.Add(main);

            ModalLayer = new VisualElement();
            ModalLayer.style.position = Position.Absolute;
            ModalLayer.style.left = 0; ModalLayer.style.right = 0; ModalLayer.style.top = 0; ModalLayer.style.bottom = 0;
            ModalLayer.pickingMode = PickingMode.Ignore;
            root.Add(ModalLayer);
            ToastLayer = new VisualElement();
            ToastLayer.style.position = Position.Absolute;
            ToastLayer.style.right = 24; ToastLayer.style.bottom = Theme.TickerH + 16;
            ToastLayer.style.width = 420;
            ToastLayer.style.flexDirection = FlexDirection.ColumnReverse;
            ToastLayer.pickingMode = PickingMode.Ignore;
            root.Add(ToastLayer);
        }

        // ---------------------------------------------------------------- rail

        private static readonly IconKind[] RailIcons = { IconKind.Home, IconKind.Bench, IconKind.Research, IconKind.Market, IconKind.Products, IconKind.Offers, IconKind.Company, IconKind.Finance };
        public static readonly string[] RailNames = { "Lab", "Bench", "Research", "Market", "Products", "Deal desk", "Company", "Finance" };

        private VisualElement BuildRail()
        {
            var rail = new VisualElement();
            rail.style.width = Theme.Rail;
            rail.style.flexShrink = 0;   // a wide screen must not squeeze the rail
            rail.style.backgroundColor = Theme.Hex(0x0C0E12);
            rail.style.borderRightWidth = 1; rail.style.borderRightColor = Theme.Hairline;
            rail.style.alignItems = Align.Center;
            rail.style.paddingTop = 12;
            // wordmark glyph
            var mark = new Label("S");
            mark.style.fontSize = 30; mark.style.color = Theme.Amber; mark.style.marginBottom = 18; mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            Fonts.ApplyDisplayBold(mark);
            rail.Add(mark);
            for (int i = 0; i < RailIcons.Length; i++)
            {
                var id = (ScreenId)i;
                var b = new VisualElement();
                b.AddToClassList("df-rail-btn");
                var icon = new Icon(RailIcons[i], 26);
                b.Add(icon);
                var badge = Kit.Display("", 11, Theme.Ink, true);
                badge.style.position = Position.Absolute; badge.style.right = 4; badge.style.top = 4;
                badge.style.backgroundColor = Theme.Amber; badge.style.minWidth = 18; badge.style.height = 18;
                Kit.Radius(badge, 9); badge.style.unityTextAlign = TextAnchor.MiddleCenter; badge.style.display = DisplayStyle.None;
                b.Add(badge);
                b.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); Show(id); });
                Kit.Tip(b, () => RailNames[(int)id] + "  (F" + ((int)id + 2) + ")");
                _railButtons[id] = b;
                _badges[id] = badge;
                rail.Add(b);
            }
            rail.Add(Kit.Spacer());
            var gear = new VisualElement();
            gear.AddToClassList("df-rail-btn");
            gear.Add(new Icon(IconKind.Gear, 24));
            gear.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); MenuRequested?.Invoke(); });
            Kit.Tip(gear, () => "Menu: save, load, settings  (Esc)");
            gear.style.marginBottom = 14;
            rail.Add(gear);
            return rail;
        }

        public event Action MenuRequested;

        public void SetBadge(ScreenId id, int n)
        {
            var b = _badges[id];
            b.text = n > 9 ? "9+" : n.ToString();
            b.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------------------------------------------------------------- top bar

        private VisualElement BuildTopBar()
        {
            var bar = new VisualElement();
            bar.style.height = Theme.TopBar;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = 24; bar.style.paddingRight = 24;
            bar.style.borderBottomWidth = 1; bar.style.borderBottomColor = Theme.Hairline;
            bar.style.backgroundColor = Theme.Hex(0x13161B);

            var dot = Kit.Dot(Theme.Amber, 14);
            dot.name = "company-dot";
            bar.Add(dot);
            _company = Kit.Display("", 20, Theme.Text, true);
            _company.style.marginLeft = 10;
            bar.Add(_company);
            bar.Add(Kit.Fixed(28));
            _date = Kit.Display("", 20, Theme.Text);
            _date.style.minWidth = 190;
            bar.Add(_date);

            var speeds = new VisualElement();
            speeds.style.flexDirection = FlexDirection.Row;
            speeds.style.backgroundColor = Theme.Panel;
            Kit.Radius(speeds, 10);
            Kit.Pad(speeds, 3);
            IconKind[] ic = { IconKind.Pause, IconKind.Play, IconKind.Fast, IconKind.Faster, IconKind.Skip };
            string[] tips = { "Pause (Space)", "1x: 12 s a week (1)", "2x: 6 s a week (2)", "3x: 2.5 s a week (3)", "Skip to the next event (4)" };
            for (int i = 0; i < 5; i++)
            {
                int s = i;
                var b = new VisualElement();
                b.style.width = 40; b.style.height = 34; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
                Kit.Radius(b, 8);
                b.Add(new Icon(ic[i], 18));
                b.RegisterCallback<ClickEvent>(_ => { Sfx.Click(); Session.SetSpeed(s); });
                Kit.Tip(b, () => tips[s]);
                _speedBtns[i] = b;
                speeds.Add(b);
            }
            bar.Add(speeds);
            bar.Add(Kit.Spacer());

            _rp = Kit.Display("", 18, Theme.Teal);
            var rpRow = Kit.Row(8);
            rpRow.Add(new Icon(IconKind.Flask, 20, Theme.Teal));
            rpRow.Add(_rp);
            Kit.Tip(rpRow, () => G == null ? "" : "Research points a week: " + G.RpPerWeek().ToString("0.0") + ". RP with no active bay is lost.");
            bar.Add(rpRow);
            bar.Add(Kit.Fixed(32));

            _cashSpark = new LineChart { Area = true, Color = Theme.Lime, LineWidth = 2 };
            _cashSpark.style.width = 110; _cashSpark.style.height = 32;
            bar.Add(_cashSpark);
            bar.Add(Kit.Fixed(10));
            _cash = Kit.Display("", 26, Theme.Text, true);
            _cash.style.minWidth = 150;
            _cash.style.unityTextAlign = TextAnchor.MiddleRight;
            Kit.Tip(_cash, () => G == null ? "" : "Cash " + Game.Money(G.S.Cash) + ". Overdraft floor " + Game.Money(G.OverdraftFloor) + ". Burn about " + Game.Money(G.S.ExpenseAvg) + " a week.");
            bar.Add(_cash);
            return bar;
        }

        private static Game G { get { return Session.G; } }

        public void RefreshTopBar()
        {
            if (G == null) return;
            _company.text = G.S.CompanyName;
            Root.Q("company-dot").style.backgroundColor = Theme.Company(G.S.CompanyColor);
            _date.text = G.DateLabel;
            _rp.text = G.RpPerWeek().ToString("0.0") + " RP/wk";
            for (int i = 0; i < 5; i++)
            {
                bool on = Session.Speed == i;
                _speedBtns[i].style.backgroundColor = on ? (i == 0 ? Theme.Raised2 : Theme.Amber) : new Color(0, 0, 0, 0);
                ((Icon)_speedBtns[i][0]).SetColor(on ? (i == 0 ? Theme.Text : Theme.Ink) : Theme.TextDim);
            }
            if (Math.Abs(_shownCash - G.S.Cash) > 0.5)
            {
                double from = _shownCash;
                _shownCash = G.S.Cash;
                Tween.Count(_cash, from, G.S.Cash, v => Game.Money(v), _cash);
            }
            _cash.style.color = G.S.Cash < 0 ? (G.BelowFloor ? Theme.Red : Theme.Warn) : Theme.Text;
            var hist = G.S.CashHistory;
            var vals = new List<float>();
            for (int i = Math.Max(0, hist.Count - 26); i < hist.Count; i++) vals.Add((float)hist[i]);
            if (vals.Count >= 2) _cashSpark.Set(vals);
        }

        // ---------------------------------------------------------------- ticker

        private VisualElement BuildTicker()
        {
            var t = new VisualElement();
            t.style.height = Theme.TickerH;
            t.style.flexDirection = FlexDirection.Row;
            t.style.alignItems = Align.Center;
            t.style.paddingLeft = 24;
            t.style.borderTopWidth = 1; t.style.borderTopColor = Theme.Hairline;
            t.style.backgroundColor = Theme.Hex(0x0C0E12);
            t.style.overflow = Overflow.Hidden;
            var tag = Kit.Caps("Wire", Theme.Amber);
            tag.style.marginRight = 14;
            t.Add(tag);
            _tickerText = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _tickerText.style.whiteSpace = WhiteSpace.NoWrap;
            t.Add(_tickerText);
            t.RegisterCallback<ClickEvent>(_ => { DeviceForge.Client.Screens.MarketScreen.RightTab = 1; Show(ScreenId.Market); });   // the ticker opens the Wire
            return t;
        }

        public void RefreshTicker()
        {
            if (G == null || G.S.Ticker.Count == 0) return;
            if (G.S.Ticker.Count == _tickerCount && _tickerText.text.Length > 0) return;
            _tickerCount = G.S.Ticker.Count;
            var item = G.S.Ticker[G.S.Ticker.Count - 1];
            _tickerText.text = Game.DateString(item.Week) + "   " + item.Text;
            _tickerText.style.color = item.Kind == 1 ? Theme.OwnerColor(item.Rival, 0) : item.Kind == 2 ? Theme.Lime : item.Kind == 3 ? Theme.Red : Theme.TextDim;
            Tween.SlideIn(_tickerText, 40, 0.3f);
        }

        // ---------------------------------------------------------------- router

        public void Register(ScreenId id, Instrument s)
        {
            s.Shell = this;
            _screens[id] = s;
        }

        public void Show(ScreenId id)
        {
            var old = CurrentScreen;
            if (old != null && old.Root != null) { old.OnHide(); old.Root.RemoveFromHierarchy(); }
            Current = id;
            foreach (var kv in _railButtons) kv.Value.EnableInClassList("df-rail-btn--active", kv.Key == id);
            foreach (var kv in _railButtons) ((Icon)kv.Value[0]).SetColor(kv.Key == id ? Theme.Amber : Theme.TextDim);
            var s = CurrentScreen;
            if (s == null) return;
            if (s.Root == null)
            {
                s.Root = new VisualElement();
                s.Root.style.flexGrow = 1;
                s.Root.style.paddingLeft = s.Root.style.paddingRight = Theme.Pad;
                s.Root.style.paddingTop = s.Root.style.paddingBottom = 20;
                s.Build(s.Root);
            }
            Content.Add(s.Root);
            s.OnShow();
            s.Refresh();
            Tween.SlideIn(s.Root, 40, 0.32f);
        }

        public void RefreshAll()
        {
            RefreshTopBar();
            RefreshTicker();
            var cs = CurrentScreen;
            if (cs != null && cs.Root != null && cs.Root.panel != null) cs.Refresh();
        }

        public void OnWeek(List<GameEvent> evs)
        {
            foreach (var s in _screens.Values) if (s.Root != null) s.OnWeek(evs);
        }

        // ---------------------------------------------------------------- modals and toasts

        public bool ModalOpen { get { return _modals.Count > 0; } }

        /// <summary>Opens a modal card over a 70% ink overlay. Returns the card; call CloseModal(card) to close.</summary>
        public VisualElement OpenModal(VisualElement content, float width = 720, bool dismissable = true)
        {
            var overlay = new VisualElement();
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0; overlay.style.right = 0; overlay.style.top = 0; overlay.style.bottom = 0;
            overlay.style.backgroundColor = Theme.Overlay;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            var card = Kit.Card(28);
            card.style.width = width;
            card.style.maxHeight = Length.Percent(92);
            card.style.backgroundColor = Theme.Panel;
            card.Add(content);
            overlay.Add(card);
            if (dismissable) overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) CloseModal(card); });
            card.userData = overlay;
            ModalLayer.Add(overlay);
            ModalLayer.pickingMode = PickingMode.Position;
            _modals.Add(card);
            Tween.FadeIn(overlay, 0.18f);
            Tween.PopIn(card, 0.3f);
            return card;
        }

        public void CloseModal(VisualElement card)
        {
            if (card == null || !_modals.Contains(card)) return;
            _modals.Remove(card);
            (card.userData as VisualElement)?.RemoveFromHierarchy();
            if (_modals.Count == 0) ModalLayer.pickingMode = PickingMode.Ignore;
        }

        public void CloseTopModal()
        {
            if (_modals.Count > 0) CloseModal(_modals[_modals.Count - 1]);
        }

        public void Toast(string text, Color accent, IconKind icon = IconKind.Bell, Action onClick = null)
        {
            var t = Kit.Card(14);
            t.style.flexDirection = FlexDirection.Row;
            t.style.alignItems = Align.Center;
            t.style.marginTop = 10;
            t.style.backgroundColor = Theme.Raised;
            t.style.borderLeftWidth = 4; t.style.borderLeftColor = accent;
            t.Add(new Icon(icon, 22, accent));
            var l = Kit.Text(text, Theme.FsSmall);
            l.style.marginLeft = 12; l.style.flexShrink = 1;
            t.Add(l);
            t.pickingMode = PickingMode.Position;
            t.RegisterCallback<ClickEvent>(_ => { onClick?.Invoke(); t.RemoveFromHierarchy(); });
            ToastLayer.Add(t);
            while (ToastLayer.childCount > 3) ToastLayer.RemoveAt(0);
            Tween.SlideIn(t, 80, 0.22f);
            Sfx.Toast();
            t.schedule.Execute(() =>
            {
                Tween.To(0.18f, k => t.style.opacity = 1 - k, Tween.Linear, () => t.RemoveFromHierarchy(), 0, t);
            }).StartingIn(5000);
        }
    }
}
