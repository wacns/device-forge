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
        /// <summary>
        /// Builds the screen into root. Called again (into a fresh root) when the size class or input profile changes,
        /// so read Layout.Class / Theme.T here and pick the frame (docs/LAYOUT.md §4). Do not subscribe to static
        /// events from Build without unsubscribing in OnHide.
        /// </summary>
        public abstract void Build(VisualElement root);
        public virtual void Refresh() { }
        public virtual void OnShow() { }
        public virtual void OnHide() { }
        public virtual void OnWeek(List<GameEvent> events) { }
        public virtual void Update() { }
        /// <summary>The window, safe area or UI scale changed within the same size class (no rebuild). Re-measure if needed.</summary>
        public virtual void OnLayout() { }
        /// <summary>Back step 1-2 (LAYOUT §5.6): cancel a drag or disarm an armed part. Return true if something was cancelled.</summary>
        public virtual bool CancelGesture() { return false; }
        /// <summary>Back steps 5-6: close a drawer, pop a pushed detail, or deselect. Return true if handled.</summary>
        public virtual bool OnBack() { return false; }
    }

    /// <summary>An action button in a sheet header (Compact) or a card footer (Regular / Wide).</summary>
    public sealed class SheetAction
    {
        public string Text;
        public Action OnClick;
        public Kit.BtnKind Kind;
        /// <summary>The button, set once the sheet is built (relabel or disable it here).</summary>
        public Button Button;
        public SheetAction(string text, Action onClick, Kit.BtnKind kind = Kit.BtnKind.Normal) { Text = text; OnClick = onClick; Kind = kind; }
    }

    /// <summary>
    /// The frame around every screen (docs/LAYOUT.md §3): left rail, top bar (date, speed, cash, RP), the instrument area,
    /// the wire (ticker), and the modal, toast and sheet layers. Owns the router and Back.
    ///
    /// Two roots: the bleed (backgrounds to the screen edges, behind notches) and the safe root (inset by
    /// Layout.Insets) that holds every control and text. The frame is rebuilt when the size class changes:
    /// Compact = 44 top bar spanning the width (Lab ⌂ at its left over the rail) + 56 rail of 7 instruments, no standing
    /// ticker (a wire strip slides in instead); Regular = 72 rail, 56 top bar, 44 ticker; Wide = today's desktop shell.
    /// </summary>
    public sealed class Shell
    {
        /// <summary>The document root (full screen).</summary>
        public readonly VisualElement Root;
        /// <summary>Holds backgrounds only: fills behind the safe-area insets.</summary>
        public readonly VisualElement Bleed;
        /// <summary>Inset by the safe area: everything interactive lives in here.</summary>
        public readonly VisualElement SafeRoot;
        /// <summary>The instrument area (re-created when the frame is rebuilt).</summary>
        public VisualElement Content { get; private set; }
        public readonly VisualElement ModalLayer;
        public readonly VisualElement ToastLayer;
        private VisualElement _frame, _bleedRail, _bleedTop, _bleedTicker, _safeTint;

        private readonly Dictionary<ScreenId, Instrument> _screens = new Dictionary<ScreenId, Instrument>();
        private readonly Dictionary<ScreenId, VisualElement> _railButtons = new Dictionary<ScreenId, VisualElement>();
        private readonly Dictionary<ScreenId, Label> _badges = new Dictionary<ScreenId, Label>();
        private readonly Dictionary<ScreenId, int> _badgeCounts = new Dictionary<ScreenId, int>();
        public ScreenId Current { get; private set; }
        public Instrument CurrentScreen { get { Instrument s; _screens.TryGetValue(Current, out s); return s; } }
        private readonly List<VisualElement> _modals = new List<VisualElement>();
        private readonly HashSet<VisualElement> _undismissable = new HashSet<VisualElement>();
        private int _builtGeneration = -1;

        // top bar parts (some are null in some classes)
        private Label _date, _cash, _rp, _company, _speedCycle;
        private LineChart _cashSpark;
        private readonly List<VisualElement> _speedBtns = new List<VisualElement>();
        private VisualElement _playPause, _wireDot, _companyDot, _homeFace;
        private double _shownCash;
        private Label _tickerText;
        private int _tickerCount = -1;
        private TickerItem _tickerLast;
        private VisualElement _strip;
        private Label _stripText;
        private IVisualElementScheduledItem _stripHide;

        public Shell(VisualElement root)
        {
            Root = root;
            root.AddToClassList("df-root");
            root.style.backgroundColor = Theme.Ink;
            Layout.ApplyClasses(root);

            Bleed = Abs(new VisualElement());
            Bleed.name = "bleed";
            Bleed.pickingMode = PickingMode.Ignore;
            root.Add(Bleed);
            _bleedRail = Abs(new VisualElement()); _bleedRail.style.right = StyleKeyword.Auto;
            _bleedTop = Abs(new VisualElement()); _bleedTop.style.bottom = StyleKeyword.Auto;
            _bleedTicker = Abs(new VisualElement()); _bleedTicker.style.top = StyleKeyword.Auto;
            foreach (var b in new[] { _bleedRail, _bleedTop, _bleedTicker }) { b.pickingMode = PickingMode.Ignore; Bleed.Add(b); }

            SafeRoot = Abs(new VisualElement());
            SafeRoot.name = "safe-root";
            SafeRoot.pickingMode = PickingMode.Ignore;
            root.Add(SafeRoot);

            ModalLayer = Abs(new VisualElement());
            ModalLayer.name = "modal-layer";
            ModalLayer.pickingMode = PickingMode.Ignore;
            ToastLayer = new VisualElement();
            ToastLayer.name = "toast-layer";
            ToastLayer.style.position = Position.Absolute;
            ToastLayer.pickingMode = PickingMode.Ignore;

            if (Layout.SimulatedSafe)
            {
                // -safe: tint the simulated insets so screenshots show them (on top, never interactive)
                _safeTint = Abs(new VisualElement());
                _safeTint.name = "safe-debug";
                _safeTint.pickingMode = PickingMode.Ignore;
            }

            BuildFrame();
            SafeRoot.Add(ModalLayer);
            SafeRoot.Add(ToastLayer);   // above modals: an error raised by a sheet must be seen (the rest wait, see Toast)
            if (_safeTint != null) root.Add(_safeTint);
            ApplyInsets();
            Layout.Changed += OnLayoutChanged;
        }

        private static VisualElement Abs(VisualElement e)
        {
            e.style.position = Position.Absolute;
            e.style.left = 0; e.style.right = 0; e.style.top = 0; e.style.bottom = 0;
            return e;
        }

        // ---------------------------------------------------------------- layout changes

        private void OnLayoutChanged()
        {
            Layout.ApplyClasses(Root);
            ApplyInsets();
            if (_builtGeneration != Layout.Generation)
            {
                // a new size class or input profile: rebuild the frame and the instruments (they read the new tokens)
                var cur = Current;
                var cs = CurrentScreen;
                if (cs != null && cs.Root != null) { cs.OnHide(); cs.Root.RemoveFromHierarchy(); }
                foreach (var s in _screens.Values) s.Root = null;
                BuildFrame();
                Show(cur);
                RefreshAll();
            }
            else CurrentScreen?.OnLayout();
        }

        private void ApplyInsets()
        {
            var ins = Layout.Insets;
            SafeRoot.style.left = ins.x; SafeRoot.style.top = ins.y; SafeRoot.style.right = ins.z; SafeRoot.style.bottom = ins.w;
            var t = Theme.T;
            var railC = Theme.Hex(0x0C0E12);
            var topC = Theme.Hex(0x13161B);
            _bleedRail.style.backgroundColor = railC;
            _bleedTop.style.backgroundColor = topC;
            _bleedTicker.style.backgroundColor = railC;
            if (Layout.Compact)
            {
                _bleedTop.style.left = 0; _bleedTop.style.right = 0; _bleedTop.style.height = ins.y + t.TopBar + 1;
                _bleedRail.style.top = ins.y + t.TopBar + 1; _bleedRail.style.bottom = 0; _bleedRail.style.width = ins.x + t.RailW;
                _bleedTicker.style.display = DisplayStyle.None;
            }
            else
            {
                _bleedRail.style.top = 0; _bleedRail.style.bottom = 0; _bleedRail.style.width = ins.x + t.RailW;
                _bleedTop.style.left = ins.x + t.RailW; _bleedTop.style.right = 0; _bleedTop.style.height = ins.y + t.TopBar + 1;
                _bleedTicker.style.display = DisplayStyle.Flex;
                _bleedTicker.style.left = ins.x + t.RailW; _bleedTicker.style.right = 0; _bleedTicker.style.height = ins.w + t.Ticker + (Layout.Wide ? 0 : 1);
            }
            if (_safeTint != null)
            {
                _safeTint.Clear();
                var raw = Layout.RawInsets;
                var red = new Color(1f, 0.2f, 0.2f, 0.28f);
                AddTint(red, 0, 0, raw.x, -1, true);
                AddTint(red, -1, 0, raw.z, -1, false);
                var top = new VisualElement(); top.pickingMode = PickingMode.Ignore; top.style.position = Position.Absolute; top.style.left = 0; top.style.right = 0; top.style.top = 0; top.style.height = raw.y; top.style.backgroundColor = red; _safeTint.Add(top);
                var bot = new VisualElement(); bot.pickingMode = PickingMode.Ignore; bot.style.position = Position.Absolute; bot.style.left = 0; bot.style.right = 0; bot.style.bottom = 0; bot.style.height = raw.w; bot.style.backgroundColor = red; _safeTint.Add(bot);
            }
        }

        private void AddTint(Color c, float l, float t, float w, float h, bool left)
        {
            var e = new VisualElement();
            e.pickingMode = PickingMode.Ignore;
            e.style.position = Position.Absolute;
            if (left) e.style.left = 0; else e.style.right = 0;
            e.style.top = 0; e.style.bottom = 0; e.style.width = w;
            e.style.backgroundColor = c;
            _safeTint.Add(e);
        }

        /// <summary>Size of the instrument area in u (the space a screen builds into, before its own padding).</summary>
        public Vector2 ContentSize
        {
            get
            {
                if (Content != null && Content.panel != null && Content.layout.width > 1) return Content.layout.size;
                var t = Theme.T;
                var s = Layout.Safe;
                return Layout.Compact ? new Vector2(s.width - t.RailW, s.height - t.TopBar - 1) : new Vector2(s.width - t.RailW, s.height - t.TopBar - 1 - t.Ticker);
            }
        }

        private void BuildFrame()
        {
            _builtGeneration = Layout.Generation;
            _frame?.RemoveFromHierarchy();
            _railButtons.Clear(); _badges.Clear(); _speedBtns.Clear();
            _date = _cash = _rp = _company = _speedCycle = null; _cashSpark = null; _playPause = _wireDot = _companyDot = _homeFace = null;
            _tickerText = null; _wireLine = null; _wireLineText = null; _strip = null; _stripText = null; _tickerCount = -1; _shownCash = double.NaN;

            _frame = new VisualElement();
            _frame.name = "frame";
            _frame.style.position = Position.Absolute;
            _frame.style.left = 0; _frame.style.right = 0; _frame.style.top = 0; _frame.style.bottom = 0;
            Content = new VisualElement();
            Content.name = "content";
            Content.style.flexGrow = 1;
            Content.style.flexShrink = 1;
            Content.style.flexBasis = 0;
            Content.style.minHeight = 0;
            Content.style.minWidth = 0;
            Content.style.overflow = Overflow.Hidden;
            // Layout.Changed fires before the panel lays out again, so ContentSize is still the old one there: tell the
            // screen again once the area really has its new size (a window resize, iPad split view)
            var area = Content;
            area.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (area != Content || e.oldRect.width < 1 || (e.newRect.size - e.oldRect.size).sqrMagnitude < 1) return;
                area.schedule.Execute(() => { var cs = CurrentScreen; if (area == Content && cs != null && cs.Root != null && cs.Root.panel != null) cs.OnLayout(); });
            });

            if (Layout.Compact)
            {
                _frame.style.flexDirection = FlexDirection.Column;
                var top = BuildTopBarCompact();
                top.style.flexShrink = 0;
                _frame.Add(top);
                var body = new VisualElement();
                body.style.flexDirection = FlexDirection.Row;
                body.style.flexGrow = 1; body.style.flexShrink = 1; body.style.flexBasis = 0; body.style.minHeight = 0;
                body.Add(BuildRail());
                var main = new VisualElement();
                main.style.flexGrow = 1; main.style.flexShrink = 1; main.style.flexBasis = 0; main.style.minWidth = 0;
                main.Add(Content);
                main.Add(BuildStrip());
                body.Add(main);
                _frame.Add(body);
            }
            else
            {
                _frame.style.flexDirection = FlexDirection.Row;
                _frame.Add(BuildRail());
                var main = new VisualElement();
                main.style.flexGrow = 1;
                main.style.flexDirection = FlexDirection.Column;
                main.style.minWidth = 0;
                main.style.flexShrink = 1;
                main.style.flexBasis = 0;
                var top = BuildTopBar();
                top.style.flexShrink = 0;   // a tall screen must not squeeze the top bar or ticker
                main.Add(top);
                main.Add(Content);
                var ticker = BuildTicker();
                ticker.style.flexShrink = 0;
                main.Add(ticker);
                _frame.Add(main);
            }
            SafeRoot.Insert(0, _frame);
            foreach (var kv in new List<KeyValuePair<ScreenId, int>>(_badgeCounts)) SetBadge(kv.Key, kv.Value);
            PlaceToasts();
            ApplyInsets();
            UpdateBleedScrim();
        }

        // ---------------------------------------------------------------- rail

        private static readonly IconKind[] RailIcons = { IconKind.Home, IconKind.Bench, IconKind.Research, IconKind.Market, IconKind.Products, IconKind.Offers, IconKind.Company, IconKind.Finance };
        public static readonly string[] RailNames = { "Lab", "Bench", "Research", "Market", "Products", "Deal desk", "Company", "Finance" };

        /// <summary>One rail item (class df-rail-btn, name "rail-&lt;Screen&gt;"): icon, count badge, tip with its name.</summary>
        private VisualElement RailItem(ScreenId id, float w, float h)
        {
            var t = Theme.T;
            var b = new VisualElement();
            b.name = "rail-" + id;
            b.AddToClassList("df-rail-btn");
            b.style.width = w; b.style.height = h;
            b.style.marginBottom = 0;
            b.style.flexShrink = 0;
            Kit.Radius(b, Layout.Wide ? 12 : t.RadiusCtl);
            var icon = new Icon(RailIcons[(int)id], t.RailIcon);
            b.Add(icon);
            var badge = Kit.Display("", 11, Theme.Ink, true);
            badge.style.fontSize = 12;
            badge.style.position = Position.Absolute; badge.style.right = 2; badge.style.top = 2;
            badge.style.backgroundColor = Theme.Amber; badge.style.minWidth = t.Badge; badge.style.height = t.Badge;
            Kit.Radius(badge, t.Badge / 2); badge.style.unityTextAlign = TextAnchor.MiddleCenter; badge.style.display = DisplayStyle.None;
            badge.pickingMode = PickingMode.Ignore;
            b.Add(badge);
            Kit.Click(b, () => Show(id));
            Kit.Tip(b, () => RailNames[(int)id] + (Layout.Touch ? "" : "  (F" + ((int)id + 2) + ")"));
            _railButtons[id] = b;
            _badges[id] = badge;
            return b;
        }

        private VisualElement BuildRail()
        {
            var t = Theme.T;
            var rail = new VisualElement();
            rail.name = "rail";
            rail.AddToClassList("df-seg");
            rail.style.width = t.RailW;
            rail.style.flexShrink = 0;   // a wide screen must not squeeze the rail
            rail.style.backgroundColor = Theme.Hex(0x0C0E12);
            rail.style.borderRightWidth = 1; rail.style.borderRightColor = Theme.Hairline;
            rail.style.alignItems = Align.Center;

            if (Layout.Compact)
            {
                // seven instruments (the Lab is the ⌂ at the top bar's left), centred; gaps shrink to fit the height, and
                // when even 7 x 44 u does not fit (the floor phone with a gesture-bar inset, or a big UI size) the rail scrolls
                var scroll = new ScrollView(ScrollViewMode.Vertical);
                scroll.name = "rail-scroll";
                scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
                scroll.style.flexGrow = 1;
                scroll.style.alignSelf = Align.Stretch;
                scroll.contentContainer.style.alignItems = Align.Center;
                scroll.contentContainer.style.justifyContent = Justify.Center;
                var items = new List<VisualElement>();
                for (int i = 1; i < RailIcons.Length; i++)
                {
                    var b = RailItem((ScreenId)i, t.RailItemW, t.RailItemH);
                    items.Add(b);
                    scroll.Add(b);
                }
                rail.Add(scroll);
                rail.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    float h = rail.layout.height;
                    if (float.IsNaN(h)) return;
                    scroll.contentContainer.style.minHeight = h;
                    float gap = Mathf.Clamp((h - items.Count * t.RailItemH) / (items.Count + 1), 0, 4);
                    for (int i = 0; i < items.Count; i++) items[i].style.marginTop = i == 0 ? 0 : gap;
                });
                return rail;
            }

            rail.style.paddingTop = Layout.Wide ? 12 : 8;
            // wordmark glyph
            var mark = new Label("S");
            mark.name = "wordmark";
            mark.style.fontSize = Layout.Wide ? 30 : 26; mark.style.color = Theme.Amber; mark.style.marginBottom = Layout.Wide ? 18 : 8; mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.pickingMode = PickingMode.Ignore;
            Fonts.ApplyDisplayBold(mark);
            rail.Add(mark);
            float gapR = Layout.Wide ? 6 : 4;
            for (int i = 0; i < RailIcons.Length; i++)
            {
                var b = RailItem((ScreenId)i, t.RailItemW, t.RailItemH);
                b.style.marginBottom = gapR;
                rail.Add(b);
            }
            rail.Add(Kit.Spacer());
            var gear = new VisualElement();
            gear.name = "rail-menu";
            gear.AddToClassList("df-rail-btn");
            gear.style.width = t.RailItemW; gear.style.height = t.RailItemH;
            gear.Add(new Icon(IconKind.Gear, t.RailIcon - 2));
            Kit.Click(gear, () => MenuRequested?.Invoke());
            Kit.Tip(gear, () => Layout.Touch ? "Menu: save, load, settings" : "Menu: save, load, settings  (Esc)");
            gear.style.marginBottom = Layout.Wide ? 14 : 8;
            rail.Add(gear);
            return rail;
        }

        public event Action MenuRequested;

        public void SetBadge(ScreenId id, int n)
        {
            _badgeCounts[id] = n;
            Label b;
            if (!_badges.TryGetValue(id, out b)) return;
            b.text = n > 9 ? "9+" : n.ToString();
            b.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // ---------------------------------------------------------------- top bar

        private static readonly IconKind[] SpeedIcons = { IconKind.Pause, IconKind.Play, IconKind.Fast, IconKind.Faster, IconKind.Skip };
        private static readonly string[] SpeedTips = { "Pause (Space)", "1x: 12 s a week (1)", "2x: 6 s a week (2)", "3x: 2.5 s a week (3)", "Skip to the next event (4)" };

        private static VisualElement SpeedGroup()
        {
            var speeds = new VisualElement();
            speeds.name = "speeds";
            speeds.AddToClassList("df-seg");
            speeds.style.flexDirection = FlexDirection.Row;
            speeds.style.flexShrink = 0;
            if (!Layout.Compact) speeds.style.backgroundColor = Theme.Panel;
            Kit.Radius(speeds, Theme.T.RadiusCtl);
            Kit.Pad(speeds, Layout.Wide ? 3 : 0);
            return speeds;
        }

        private VisualElement SpeedButton(IconKind icon, float w, float h, Action onClick, Func<string> tip)
        {
            var b = new VisualElement();
            b.style.width = w; b.style.height = h; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.flexShrink = 0;
            Kit.Radius(b, Layout.Wide ? 8 : Theme.T.RadiusCtl);
            VisualElement host = b;
            if (Layout.Compact)
            {
                // the 44 u hit fills the phone's top bar: the visible tile is smaller so it does not touch the edges
                host = new VisualElement();
                host.name = "face";
                host.pickingMode = PickingMode.Ignore;
                host.style.width = w - 4; host.style.height = h - 8;
                host.style.alignItems = Align.Center; host.style.justifyContent = Justify.Center;
                Kit.Radius(host, Theme.T.RadiusCtl);
                b.Add(host);
            }
            host.Add(new Icon(icon, Layout.Wide ? 18 : Theme.T.Icon));
            Kit.Click(b, onClick);
            Kit.Tip(b, tip);
            return b;
        }

        private static void PaintSpeed(VisualElement b, Color fill, Color icon, IconKind? kind = null)
        {
            (b.Q("face") ?? b).style.backgroundColor = fill;
            var ic = b.Q<Icon>();
            if (kind.HasValue) ic.Kind = kind.Value;
            ic.SetColor(icon);
        }

        /// <summary>The menu button (≡): opens the menu sheet.</summary>
        private VisualElement MenuButton()
        {
            var m = Kit.IconButton(IconKind.Menu, () => MenuRequested?.Invoke(), () => "Menu: save, load, settings", Theme.TextDim);
            m.name = "topbar-menu";
            return m;
        }

        /// <summary>Regular and Wide (LAYOUT §3.3): company, date, 5 speed buttons, RP, cash sparkline, cash, menu.</summary>
        private VisualElement BuildTopBar()
        {
            var t = Theme.T;
            bool wide = Layout.Wide;
            var bar = new VisualElement();
            bar.name = "topbar";
            bar.style.height = t.TopBar + 1;   // + the hairline: 44 u controls fit inside
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.paddingLeft = wide ? 24 : 16; bar.style.paddingRight = wide ? 24 : 8;
            bar.style.borderBottomWidth = 1; bar.style.borderBottomColor = Theme.Hairline;
            bar.style.backgroundColor = Theme.Hex(0x13161B);

            _companyDot = Kit.Dot(Theme.Amber, wide ? 14 : 12);
            _companyDot.name = "company-dot";
            bar.Add(_companyDot);
            _company = Kit.Display("", 20, Theme.Text, true);
            _company.style.fontSize = wide ? 20 : 18;
            _company.style.marginLeft = wide ? 10 : 8;
            _company.style.whiteSpace = WhiteSpace.NoWrap;
            _company.style.overflow = Overflow.Hidden;
            _company.style.textOverflow = TextOverflow.Ellipsis;
            _company.style.maxWidth = wide ? 320 : 180;
            _company.style.flexShrink = 1;
            _company.AddToClassList("df-ellipsis");
            bar.Add(_company);
            bar.Add(Kit.Fixed(wide ? 28 : 16));
            _date = Kit.Display("", 20, Theme.Text);
            _date.style.fontSize = wide ? 20 : 17;
            _date.style.minWidth = wide ? 190 : 0;
            _date.style.whiteSpace = WhiteSpace.NoWrap;
            _date.style.flexShrink = 0;
            bar.Add(_date);
            if (!wide) bar.Add(Kit.Fixed(16));

            var speeds = SpeedGroup();
            float sw = wide ? 40 : t.MinTarget, sh = wide ? 34 : t.MinTarget;
            for (int i = 0; i < 5; i++)
            {
                int s = i;
                var b = SpeedButton(SpeedIcons[i], sw, sh, () => Session.SetSpeed(s), () => Layout.Touch ? SpeedTips[s].Substring(0, SpeedTips[s].LastIndexOf(" (")) : SpeedTips[s]);
                _speedBtns.Add(b);
                speeds.Add(b);
            }
            bar.Add(speeds);
            _topGap = Kit.Spacer();
            bar.Add(_topGap);

            _rp = Kit.Display("", 18, Theme.Teal);
            _rp.style.fontSize = wide ? 18 : 16;
            _rp.style.whiteSpace = WhiteSpace.NoWrap;
            var rpRow = Kit.Row(8);
            rpRow.name = "topbar-rp";
            rpRow.style.height = wide ? StyleKeyword.Auto : (StyleLength)t.MinTarget;
            rpRow.style.flexShrink = 0;
            rpRow.Add(new Icon(IconKind.Flask, 20, Theme.Teal));
            rpRow.Add(_rp);
            Kit.Click(rpRow, () => Show(ScreenId.Research));
            Kit.Tip(rpRow, RpTip);
            bar.Add(rpRow);
            bar.Add(Kit.Fixed(wide ? 32 : 16));

            _cashSpark = new LineChart { Area = true, Color = Theme.Lime, LineWidth = 2 };
            _cashSpark.style.width = wide ? 110 : 80; _cashSpark.style.height = wide ? 32 : 28;
            _cashSpark.style.flexShrink = 0;
            bar.Add(_cashSpark);
            bar.Add(Kit.Fixed(10));
            _cash = Kit.Display("", 26, Theme.Text, true);
            _cash.name = "topbar-cash";
            _cash.style.fontSize = wide ? 26 : t.FsBig;
            _cash.style.minWidth = wide ? 150 : 110;
            _cash.style.height = wide ? StyleKeyword.Auto : (StyleLength)t.MinTarget;
            _cash.style.unityTextAlign = TextAnchor.MiddleRight;
            _cash.style.flexShrink = 0;
            if (!wide) Kit.Click(_cash, () => Show(ScreenId.Finance));
            Kit.Tip(_cash, CashTip);
            bar.Add(_cash);
            bar.Add(Kit.Fixed(wide ? 16 : 8));
            bar.Add(MenuButton());
            if (!wide)
            {
                // a narrow Regular bar (small tablet window, big UI size) drops the sparkline, then the company name
                var spark = _cashSpark; var name = _company; var dot = _companyDot;
                bar.RegisterCallback<GeometryChangedEvent>(_ =>
                {
                    float w = bar.layout.width;
                    if (float.IsNaN(w)) return;
                    spark.style.display = w < 1000 ? DisplayStyle.None : DisplayStyle.Flex;
                    var d = w < 880 ? DisplayStyle.None : DisplayStyle.Flex;
                    name.style.display = d; dot.style.display = d;
                });
            }
            return bar;
        }

        /// <summary>
        /// Compact (LAYOUT §3.3): [⌂] date [pause/play][speed][skip] ... ⚗ RP  cash  [Wire] [≡], 44 tall. It spans the whole
        /// safe width; its first 56 u sit over the rail, so the Lab button reads as the rail's first item.
        /// </summary>
        private VisualElement BuildTopBarCompact()
        {
            var t = Theme.T;
            var bar = new VisualElement();
            bar.name = "topbar";
            bar.style.height = t.TopBar + 1;   // + the hairline: 44 u controls fit inside
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.paddingRight = 0;
            bar.style.borderBottomWidth = 1; bar.style.borderBottomColor = Theme.Hairline;
            bar.style.backgroundColor = Theme.Hex(0x13161B);

            var homeCell = new VisualElement();
            homeCell.style.width = t.RailW; homeCell.style.height = t.TopBar;
            homeCell.style.borderRightWidth = 1;
            homeCell.style.alignItems = Align.Center; homeCell.style.justifyContent = Justify.Center;
            homeCell.style.flexShrink = 0;
            homeCell.style.backgroundColor = Theme.Hex(0x0C0E12);
            homeCell.style.borderRightWidth = 1; homeCell.style.borderRightColor = Theme.Hairline;
            // the 44 u hit fills the bar's height: the visible tile is a smaller face behind it, clear of the screen edge
            _homeFace = Abs(new VisualElement());
            _homeFace.pickingMode = PickingMode.Ignore;
            _homeFace.style.left = (t.RailW - t.RailItemW) / 2 + 2; _homeFace.style.right = _homeFace.style.left;
            _homeFace.style.top = 4; _homeFace.style.bottom = 4;
            _homeFace.style.backgroundColor = Theme.Raised2;
            Kit.Radius(_homeFace, t.RadiusCtl);
            homeCell.Add(_homeFace);
            var home = RailItem(ScreenId.Home, t.RailItemW, t.RailItemH);
            home.style.backgroundColor = new Color(0, 0, 0, 0);
            homeCell.Add(home);
            bar.Add(homeCell);
            bar.Add(Kit.Fixed(8));

            _date = Kit.Display("", 15, Theme.Text);
            _date.style.fontSize = t.FsSmall;
            _date.style.whiteSpace = WhiteSpace.NoWrap;
            var dateBox = new VisualElement();
            dateBox.name = "topbar-date";
            dateBox.style.height = t.MinTarget; dateBox.style.justifyContent = Justify.Center; dateBox.style.flexShrink = 0;
            dateBox.style.minWidth = 44;
            dateBox.Add(_date);
            Kit.Tip(dateBox, () => G == null ? "" : G.DateLabel + ". " + SpeedLine());
            bar.Add(dateBox);
            bar.Add(Kit.Fixed(8));

            var speeds = SpeedGroup();
            _playPause = SpeedButton(IconKind.Pause, t.MinTarget, t.MinTarget, () => Session.TogglePause(), () => Session.Speed == 0 ? "Play" : "Pause");
            speeds.Add(_playPause);
            var cycle = new VisualElement();
            cycle.style.width = t.MinTarget; cycle.style.height = t.MinTarget; cycle.style.alignItems = Align.Center; cycle.style.justifyContent = Justify.Center;
            cycle.style.flexShrink = 0;
            _speedCycle = Kit.Display("2x", 15, Theme.TextDim, true);
            _speedCycle.style.fontSize = t.FsSmall;
            _speedCycle.pickingMode = PickingMode.Ignore;
            cycle.Add(_speedCycle);
            Kit.Click(cycle, () =>
            {
                int cur = Session.Speed >= 1 && Session.Speed <= 3 ? Session.Speed : Session.LastSpeed;
                Session.SetSpeed(cur >= 3 ? 1 : cur + 1);
            });
            Kit.Tip(cycle, () => "Speed: 1x 12 s a week, 2x 6 s, 3x 2.5 s. Tap to change.");
            speeds.Add(cycle);
            var skip = SpeedButton(IconKind.Skip, t.MinTarget, t.MinTarget, () => Session.SetSpeed(4), () => "Skip to the next event");
            _speedBtns.Add(skip);
            speeds.Add(skip);
            bar.Add(speeds);
            bar.Add(BuildWireLine());

            _rp = Kit.Display("", 15, Theme.Teal);
            _rp.style.fontSize = t.FsSmall;
            _rp.style.whiteSpace = WhiteSpace.NoWrap;
            var rpRow = Kit.Row(4);
            rpRow.name = "topbar-rp";
            rpRow.style.height = t.MinTarget; rpRow.style.flexShrink = 0;
            rpRow.style.paddingLeft = rpRow.style.paddingRight = 4;
            rpRow.Add(new Icon(IconKind.Flask, 16, Theme.Teal));
            rpRow.Add(_rp);
            Kit.Click(rpRow, () => Show(ScreenId.Research));
            Kit.Tip(rpRow, RpTip);
            bar.Add(rpRow);
            bar.Add(Kit.Fixed(4));

            _cash = Kit.Display("", 24, Theme.Text, true);
            _cash.name = "topbar-cash";
            _cash.style.fontSize = t.FsBig;
            _cash.style.height = t.MinTarget;
            _cash.style.minWidth = 72;
            _cash.style.unityTextAlign = TextAnchor.MiddleRight;
            _cash.style.flexShrink = 0;
            _cash.style.paddingLeft = _cash.style.paddingRight = 4;
            Kit.Click(_cash, () => Show(ScreenId.Finance));
            Kit.Tip(_cash, CashTip);
            bar.Add(_cash);
            bar.Add(Kit.Fixed(4));

            var wire = Kit.IconButton(IconKind.Wire, OpenWire, () => "The wire: the latest news", Theme.Amber);
            wire.name = "topbar-wire";
            _wireDot = Kit.Dot(Theme.Amber, 8);
            _wireDot.style.position = Position.Absolute; _wireDot.style.right = 8; _wireDot.style.top = 8;
            _wireDot.style.display = DisplayStyle.None;
            _wireDot.pickingMode = PickingMode.Ignore;
            wire.Add(_wireDot);
            bar.Add(wire);
            bar.Add(MenuButton());
            return bar;
        }

        /// <summary>
        /// Compact: the latest wire item in the top bar's spare width (two lines of 12 u). Where it does not fit (the floor
        /// phone) it stays empty and the strip slides in over the screen instead.
        /// </summary>
        private VisualElement BuildWireLine()
        {
            _topGap = _wireLine = new VisualElement();
            _wireLine.name = "topbar-news";
            _wireLine.style.flexGrow = 1; _wireLine.style.flexShrink = 1; _wireLine.style.flexBasis = 0; _wireLine.style.minWidth = 0;
            _wireLine.style.height = Theme.T.MinTarget;
            _wireLine.style.justifyContent = Justify.Center;
            _wireLine.style.paddingLeft = 12; _wireLine.style.paddingRight = 12;
            _wireLine.style.overflow = Overflow.Hidden;
            _wireLineText = Kit.Text("", Theme.FsTiny, Theme.TextDim);
            _wireLineText.style.whiteSpace = WhiteSpace.Normal;
            _wireLineText.pickingMode = PickingMode.Ignore;
            _wireLine.Add(_wireLineText);
            Kit.Click(_wireLine, () => { if (WireLineFits) OpenWire(); });
            _wireLine.RegisterCallback<GeometryChangedEvent>(_ => FillWireLine());
            return _wireLine;
        }

        private VisualElement _wireLine;
        private Label _wireLineText;
        private bool WireLineFits { get { return _wireLine != null && _wireLine.layout.width >= 150; } }

        private void FillWireLine()
        {
            if (_wireLine == null || _wireLineText == null) return;
            string s = "";
            _wireLine.pickingMode = WireLineFits ? PickingMode.Position : PickingMode.Ignore;
            if (WireLineFits && G != null && G.S.Ticker.Count > 0)
            {
                var item = G.S.Ticker[G.S.Ticker.Count - 1];
                s = item.Text;
                // UI Toolkit only ellipsizes single lines: cut at a word so that two lines always hold it
                int max = Mathf.FloorToInt((_wireLine.layout.width - 24) / 6.6f) * 2 - 6;
                if (s.Length > max)
                {
                    int cut = s.LastIndexOf(' ', Mathf.Clamp(max, 1, s.Length - 1));
                    s = s.Substring(0, cut > 8 ? cut : max) + "…";
                }
                _wireLineText.style.color = WireColor(item);
            }
            if (_wireLineText.text != s) _wireLineText.text = s;
        }

        private static string SpeedLine()
        {
            int s = Session.Speed;
            return s == 0 ? "Paused." : s == 4 ? "Skipping to the next event." : "Running at " + s + "x.";
        }

        private static string RpTip()
        {
            return G == null ? "" : "Research points a week: " + G.RpPerWeek().ToString("0.0") + ". RP with no active bay is lost." + (Layout.Touch ? " Tap to open Research." : "");
        }

        private static string CashTip()
        {
            return G == null ? "" : "Cash " + Game.Money(G.S.Cash) + ". Overdraft floor " + Game.Money(G.OverdraftFloor) + ". Burn about " + Game.Money(G.S.ExpenseAvg) + " a week.";
        }

        private static Game G { get { return Session.G; } }

        /// <summary>"Wk 9 · Feb 2001" → "W9 · Feb 01" (Compact).</summary>
        private static string ShortDate(string d)
        {
            if (string.IsNullOrEmpty(d)) return d;
            d = d.Replace("Wk ", "W");
            int sp = d.LastIndexOf(' ');
            if (sp > 0 && d.Length - sp - 1 == 4) d = d.Substring(0, sp + 1) + d.Substring(d.Length - 2);
            return d;
        }

        public void RefreshTopBar()
        {
            if (G == null) return;
            if (_company != null) _company.text = G.S.CompanyName;
            if (_companyDot != null) _companyDot.style.backgroundColor = Theme.Company(G.S.CompanyColor);
            if (_date != null) _date.text = Layout.Compact ? ShortDate(G.DateLabel) : G.DateLabel;
            if (_rp != null) _rp.text = G.RpPerWeek().ToString("0.0") + (Layout.Compact ? "" : " RP/wk");
            if (Layout.Compact)
            {
                bool running = Session.Speed > 0;
                if (_playPause != null)
                    PaintSpeed(_playPause, running ? new Color(0, 0, 0, 0) : Theme.Amber, running ? Theme.Text : Theme.Ink, running ? IconKind.Pause : IconKind.Play);
                if (_speedCycle != null)
                {
                    int s = Session.Speed >= 1 && Session.Speed <= 3 ? Session.Speed : Mathf.Clamp(Session.LastSpeed, 1, 3);
                    _speedCycle.text = s + "x";
                    _speedCycle.style.color = Session.Speed >= 1 && Session.Speed <= 3 ? Theme.Amber : Theme.TextDim;
                }
                if (_speedBtns.Count > 0)
                {
                    bool on = Session.Speed == 4;
                    PaintSpeed(_speedBtns[0], on ? Theme.Amber : new Color(0, 0, 0, 0), on ? Theme.Ink : Theme.TextDim);
                }
            }
            else
            {
                for (int i = 0; i < _speedBtns.Count; i++)
                {
                    bool on = Session.Speed == i;
                    _speedBtns[i].style.backgroundColor = on ? (i == 0 ? Theme.Raised2 : Theme.Amber) : new Color(0, 0, 0, 0);
                    ((Icon)_speedBtns[i][0]).SetColor(on ? (i == 0 ? Theme.Text : Theme.Ink) : Theme.TextDim);
                }
            }
            if (_cash != null)
            {
                if (double.IsNaN(_shownCash)) { _shownCash = G.S.Cash; _cash.text = Game.Money(G.S.Cash); }
                else if (Math.Abs(_shownCash - G.S.Cash) > 0.5)
                {
                    double from = _shownCash;
                    _shownCash = G.S.Cash;
                    Tween.Count(_cash, from, G.S.Cash, v => Game.Money(v), _cash);
                }
                _cash.style.color = G.S.Cash < 0 ? (G.BelowFloor ? Theme.Red : Theme.Warn) : Theme.Text;
            }
            if (_cashSpark != null)
            {
                var hist = G.S.CashHistory;
                var vals = new List<float>();
                for (int i = Math.Max(0, hist.Count - 26); i < hist.Count; i++) vals.Add((float)hist[i]);
                if (vals.Count >= 2) _cashSpark.Set(vals);
            }
        }

        // ---------------------------------------------------------------- the wire (ticker)

        private static Color WireColor(TickerItem item)
        {
            return item.Kind == 1 ? Theme.OwnerColor(item.Rival, 0) : item.Kind == 2 ? Theme.Lime : item.Kind == 3 ? Theme.Red : Theme.TextDim;
        }

        /// <summary>Opens the screen a wire item is about (the line starts with what happened, see Core's Ticker calls).</summary>
        private void OpenWireSource(TickerItem item)
        {
            var id = WireScreen(item);
            if (id != ScreenId.Market) { Show(id); return; }
            DeviceForge.Client.Screens.MarketScreen.RightTab = 1;   // the wire's source list lives on the Market
            Show(ScreenId.Market);
        }

        private static ScreenId WireScreen(TickerItem item)
        {
            if (item == null || item.Kind == 1 || item.Rival >= 0) return ScreenId.Market;
            string s = item.Text ?? "";
            Func<string[], bool> starts = a => { foreach (var x in a) if (s.StartsWith(x, StringComparison.Ordinal)) return true; return false; };
            if (starts(new[] { "Offer:", "Deal:", "Delivered:", "Late delivery:" }) || s.Contains(" walked away from the table")) return ScreenId.Offers;
            if (starts(new[] { "Research ", "Miniaturised:" })) return ScreenId.Research;
            if (starts(new[] { "Loan:", "Back above" })) return ScreenId.Finance;
            if (starts(new[] { "Moved into", "Restructuring:" }) || s.Contains(" joins as ")) return ScreenId.Company;
            if (starts(new[] { "Ordered ", "Prototype ", "LAUNCH:", "SOLD OUT:", "Student discount", "The student discount", "You recalled" }) || s.EndsWith("is sold out and retired", StringComparison.Ordinal)) return ScreenId.Products;
            return ScreenId.Market;
        }

        /// <summary>Regular / Wide: the standing bar. Tap the line to open its source; › opens the Wire sheet.</summary>
        private VisualElement BuildTicker()
        {
            var tk = Theme.T;
            var t = new VisualElement();
            t.name = "ticker";
            t.style.height = tk.Ticker + (Layout.Wide ? 0 : 1);   // + the hairline on touch classes: the line stays a 44 u target
            t.style.flexDirection = FlexDirection.Row;
            t.style.alignItems = Align.Center;
            t.style.borderTopWidth = 1; t.style.borderTopColor = Theme.Hairline;
            t.style.backgroundColor = Theme.Hex(0x0C0E12);
            t.style.overflow = Overflow.Hidden;
            var line = new VisualElement();
            line.name = "ticker-line";
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.flexGrow = 1; line.style.flexShrink = 1; line.style.minWidth = 0;
            line.style.alignSelf = Align.Stretch;
            line.style.paddingLeft = Layout.Wide ? 24 : 16;
            line.style.overflow = Overflow.Hidden;
            var tag = Kit.Caps("Wire", Theme.Amber);
            tag.style.marginRight = 14;
            tag.style.flexShrink = 0;
            line.Add(tag);
            _tickerText = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _tickerText.style.whiteSpace = WhiteSpace.NoWrap;
            _tickerText.style.overflow = Overflow.Hidden;
            _tickerText.style.textOverflow = TextOverflow.Ellipsis;
            _tickerText.style.flexShrink = 1;
            _tickerText.AddToClassList("df-ellipsis");
            line.Add(_tickerText);
            Kit.Click(line, () => OpenWireSource(_tickerLast));
            t.Add(line);
            var more = Kit.IconButton(IconKind.Arrow, OpenWire, () => "The wire: the last 30 items", Theme.TextDim, tk.Ticker);
            more.name = "ticker-more";
            more.style.width = Mathf.Max(tk.Ticker, Layout.Wide ? 40 : 56);
            t.Add(more);
            return t;
        }

        /// <summary>Compact: a one-line strip that slides in under the top bar for 3 s when a wire item arrives.</summary>
        private VisualElement BuildStrip()
        {
            var t = Theme.T;
            _strip = new VisualElement();
            _strip.name = "wire-strip";
            _strip.style.position = Position.Absolute;
            _strip.style.left = 0; _strip.style.right = 0; _strip.style.top = 0;
            _strip.style.height = t.MinTarget;
            _strip.style.flexDirection = FlexDirection.Row;
            _strip.style.alignItems = Align.Center;
            _strip.style.paddingLeft = t.Pad; _strip.style.paddingRight = t.Pad;
            _strip.style.backgroundColor = Theme.Raised;
            _strip.style.borderBottomWidth = 1; _strip.style.borderBottomColor = Theme.Hairline;
            _strip.style.display = DisplayStyle.None;
            var tag = Kit.Caps("Wire", Theme.Amber);
            tag.style.marginRight = 10; tag.style.flexShrink = 0;
            _strip.Add(tag);
            _stripText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _stripText.style.fontSize = t.Fs;
            _stripText.style.whiteSpace = WhiteSpace.NoWrap;
            _stripText.style.overflow = Overflow.Hidden;
            _stripText.style.textOverflow = TextOverflow.Ellipsis;
            _stripText.style.flexShrink = 1;
            _stripText.AddToClassList("df-ellipsis");
            _strip.Add(_stripText);
            // only the text is a target: a tap beside it still reaches the screen header under the strip
            _strip.pickingMode = PickingMode.Ignore;
            tag.pickingMode = PickingMode.Ignore;
            _stripText.style.height = t.MinTarget;
            _stripText.style.unityTextAlign = TextAnchor.MiddleLeft;
            Kit.Click(_stripText, () => { HideStrip(); OpenWireSource(_tickerLast); });
            return _strip;
        }

        private void ShowStrip(TickerItem item)
        {
            if (_strip == null) return;
            _stripText.text = item.Text;
            _stripText.style.color = item.Kind == 0 ? Theme.Text : WireColor(item);
            _strip.style.display = DisplayStyle.Flex;
            // opaque from the first frame (a see-through strip mixes its text with the header under it): it unrolls instead
            var s = _strip;
            s.style.opacity = 1;
            s.style.overflow = Overflow.Hidden;
            float h = Theme.T.MinTarget;
            Tween.Cancel(s);
            Tween.To(0.22f, k => s.style.height = h * k, Tween.OutCubic, null, 0, s);
            _stripHide?.Pause();
            _stripHide = _strip.schedule.Execute(HideStrip);
            _stripHide.ExecuteLater(3000);
        }

        private void HideStrip()
        {
            if (_strip == null) return;
            var s = _strip;
            float h = Theme.T.MinTarget;
            Tween.To(0.18f, k => s.style.height = h * (1 - k), Tween.Linear, () => s.style.display = DisplayStyle.None, 0, s);
        }

        public void RefreshTicker()
        {
            if (G == null) return;
            if (G.S.Ticker.Count == 0)
            {
                _tickerCount = 0;
                if (_tickerText != null) { _tickerText.text = "Quiet so far. Launches, orders and rival news run here."; _tickerText.style.color = Theme.TextDim; }
                FillWireLine();
                return;
            }
            int n = G.S.Ticker.Count;
            if (n == _tickerCount && ReferenceEquals(_tickerLast, G.S.Ticker[n - 1])) return;   // a loaded game can have as many
            _tickerLast = G.S.Ticker[n - 1];
            bool fresh = _tickerCount >= 0 && n > _tickerCount;
            _tickerCount = n;
            var item = G.S.Ticker[n - 1];
            if (_tickerText != null)
            {
                _tickerText.text = Game.DateString(item.Week) + ":  " + item.Text;
                _tickerText.style.color = WireColor(item);
                Tween.SlideIn(_tickerText, 40, 0.3f);
            }
            if (fresh && Layout.Compact)
            {
                if (_wireDot != null) _wireDot.style.display = DisplayStyle.Flex;
                if (!ModalOpen && !WireLineFits) ShowStrip(item);
            }
            FillWireLine();
            if (fresh && WireLineFits) Tween.FadeIn(_wireLineText, 0.3f);
        }

        /// <summary>The Wire sheet: the last 30 items, newest first; a tap opens the item's source.</summary>
        public void OpenWire() { OpenWire(null); }

        /// <summary>The Wire sheet with only the items that pass the filter (e.g. i => i.Kind == 1 for rivals).</summary>
        public void OpenWire(Func<TickerItem, bool> filter)
        {
            if (_wireDot != null) _wireDot.style.display = DisplayStyle.None;
            var col = Kit.Col(0);
            VisualElement card = null;
            if (G == null || G.S.Ticker.Count == 0) col.Add(Kit.Dim("Nothing on the wire yet."));
            else
            {
                var list = G.S.Ticker;
                for (int i = list.Count - 1, k = 0; i >= 0 && k < 30; i--)
                {
                    var item = list[i];
                    if (filter != null && !filter(item)) continue;
                    k++;
                    var row = new VisualElement();
                    row.AddToClassList("df-row");
                    row.style.minHeight = Theme.T.RowH;
                    var date = Kit.Display(Game.DateString(item.Week), Theme.FsTiny, Theme.TextDim);
                    date.style.width = Layout.Compact ? 116 : 140; date.style.flexShrink = 0;
                    date.style.whiteSpace = WhiteSpace.NoWrap;
                    row.Add(date);
                    var txt = Kit.Text(item.Text, Theme.FsSmall, item.Kind == 0 ? Theme.Text : WireColor(item));
                    txt.style.fontSize = Theme.T.Fs;
                    txt.style.flexShrink = 1;
                    row.Add(txt);
                    Kit.Click(row, () => { CloseModal(card); OpenWireSource(item); });
                    col.Add(row);
                }
            }
            if (col.childCount == 0) col.Add(Kit.Dim("Nothing on the wire yet."));
            card = OpenSheet("The wire", col, 760, true);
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
            if (_homeFace != null) _homeFace.style.display = id == ScreenId.Home ? DisplayStyle.Flex : DisplayStyle.None;
            var s = CurrentScreen;
            if (s == null) return;
            if (s.Root == null)
            {
                var t = Theme.T;
                s.Root = new VisualElement();
                s.Root.name = "screen-" + id;
                s.Root.style.flexGrow = 1;
                s.Root.style.paddingLeft = s.Root.style.paddingRight = t.Pad;
                s.Root.style.paddingTop = s.Root.style.paddingBottom = Layout.Wide ? 20 : Layout.Regular ? 16 : 10;
                try { s.Build(s.Root); }
                catch (Exception e) { Debug.LogException(e); }
            }
            Content.Add(s.Root);
            s.OnShow();
            s.Refresh();
            if (Layout.Compact) Tween.FadeIn(s.Root, 0.16f);
            else Tween.SlideIn(s.Root, 40, 0.32f);
        }

        /// <summary>A registered screen, open or not.</summary>
        public Instrument ScreenOf(ScreenId id) { Instrument s; _screens.TryGetValue(id, out s); return s; }

        private VisualElement _topGap;        // the free middle of the top bar
        private VisualElement _resumeLine;

        /// <summary>
        /// The one line shown when the app reopens where it was left: in the free middle of the top bar, so it covers no
        /// control, or right under the bar when it is too long for that. It takes no taps itself and goes away with the
        /// first touch or key anywhere, or after five seconds. Null or empty shows nothing.
        /// </summary>
        public void ShowResumeLine(string text)
        {
            HideResumeLine();
            if (string.IsNullOrEmpty(text)) return;
            var t = Theme.T;
            var line = new VisualElement();
            line.name = "resume-line";
            line.pickingMode = PickingMode.Ignore;
            line.style.position = Position.Absolute;
            line.style.left = t.RailW; line.style.right = 0; line.style.top = t.TopBar + 6;
            line.style.alignItems = Align.Center;
            line.style.justifyContent = Justify.Center;
            var pill = new VisualElement();
            pill.pickingMode = PickingMode.Ignore;
            pill.style.flexDirection = FlexDirection.Row;
            pill.style.alignItems = Align.Center;
            pill.style.maxWidth = Length.Percent(100);
            pill.style.minHeight = 36;
            pill.style.paddingLeft = pill.style.paddingRight = 10;
            pill.style.paddingTop = pill.style.paddingBottom = 1;
            pill.style.backgroundColor = Theme.Raised;
            Kit.Radius(pill, 12);
            Kit.Border(pill, Theme.Amber);
            var l = Kit.Text(text, Layout.Compact ? Theme.FsTiny : Theme.FsSmall, Theme.Text);
            float fs = Layout.Compact ? t.FsTiny : t.FsSmall;
            line.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                if (_topGap == null || _topGap.panel == null) return;
                var gap = SafeRoot.WorldToLocal(_topGap.worldBound);
                int perLine = Mathf.FloorToInt((gap.width - 30) / (fs * 0.53f));
                if (perLine < 12 || text.Length > 2 * perLine - 4) return;   // stays under the bar
                line.style.left = gap.x + 4; line.style.right = StyleKeyword.Auto; line.style.width = gap.width - 8;
                line.style.top = 2; line.style.height = t.TopBar - 4;
                line.style.backgroundColor = Theme.Hex(0x13161B);   // the bar's own colour, over the wire text
            });
            l.style.flexShrink = 1;
            l.pickingMode = PickingMode.Ignore;
            pill.Add(l);
            line.Add(pill);
            _resumeLine = line;
            SafeRoot.Insert(SafeRoot.IndexOf(ModalLayer), line);   // over the screen, under any sheet
            Tween.FadeIn(line, 0.25f);
            line.schedule.Execute(() => Tween.To(0.25f, k => line.style.opacity = 1 - k, Tween.Linear, () => { if (_resumeLine == line) HideResumeLine(); }, 0, line)).StartingIn(5000);
            Root.RegisterCallback<PointerDownEvent>(OnResumeTouch, TrickleDown.TrickleDown);
        }

        private void OnResumeTouch(PointerDownEvent e) { HideResumeLine(); }

        public bool ResumeLineOpen { get { return _resumeLine != null; } }

        public void HideResumeLine()
        {
            if (_resumeLine == null) return;
            Tween.Cancel(_resumeLine);
            _resumeLine.RemoveFromHierarchy();
            _resumeLine = null;
            Root.UnregisterCallback<PointerDownEvent>(OnResumeTouch, TrickleDown.TrickleDown);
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

        // ---------------------------------------------------------------- Back (LAYOUT §5.6)

        /// <summary>
        /// Android Back, Esc, and every on-screen ✕ / ‹ end up here. Does the first that applies: cancel a drag or disarm
        /// (screen), close a tip, skip or close a set piece, close the top modal (non-dismissable ones ignore Back), close a
        /// drawer or deselect (screen), go to the Lab, open the menu. Never exits the game.
        /// </summary>
        public void Back()
        {
            var cs = CurrentScreen;
            if (!ModalOpen && cs != null && cs.CancelGesture()) return;
            if (Kit.CloseTip()) return;
            var piece = DeviceForge.Client.SetPieces.SetPiece.Current;
            if (piece != null && _modals.Count > 0 && _modals[_modals.Count - 1] == TopPieceCard(piece))
            {
                if (!piece.Finished) piece.Skip(); else piece.Close();
                return;
            }
            if (ModalOpen) { BackModal(); return; }
            if (cs != null && cs.OnBack()) return;
            if (Current != ScreenId.Home) { Show(ScreenId.Home); return; }
            MenuRequested?.Invoke();
        }

        private VisualElement TopPieceCard(DeviceForge.Client.SetPieces.SetPieceStage piece)
        {
            // the stage's root sits inside the modal card that OpenModal returned
            for (var e = piece.Root; e != null; e = e.parent) if (_modals.Contains(e)) return e;
            return null;
        }

        /// <summary>Closes the top modal if it is dismissable. Returns true when a modal was open (even if it ignored Back).</summary>
        public bool BackModal()
        {
            if (_modals.Count == 0) return false;
            var top = _modals[_modals.Count - 1];
            if (!_undismissable.Contains(top)) CloseModal(top);
            return true;
        }

        // ---------------------------------------------------------------- modals, sheets and toasts

        public bool ModalOpen { get { return _modals.Count > 0; } }
        /// <summary>The top modal card or sheet, or null.</summary>
        public VisualElement TopModal { get { return _modals.Count > 0 ? _modals[_modals.Count - 1] : null; } }

        /// <summary>True when a modal of this spec width opens as a full-screen sheet in the current class (LAYOUT §3.6).</summary>
        public bool IsSheet(float width)
        {
            if (Layout.Compact) return true;
            return width >= 1000 || width > Layout.Safe.width - 64;
        }

        /// <summary>
        /// Opens a modal. Returns the card (or sheet); call CloseModal(card) to close it.
        /// - Content with position: absolute (a set-piece stage) gets today's full overlay; the caller styles the card.
        /// - Compact (any width), and Regular for widths of 1000 and up: a full-screen sheet with a ✕ header; the content
        ///   scrolls. Prefer OpenSheet for new code: it puts the title and the commit button in the header.
        /// - Otherwise a centred card of the given width (clamped to the safe area) over a 70% ink scrim.
        /// </summary>
        public VisualElement OpenModal(VisualElement content, float width = 720, bool dismissable = true)
        {
            bool stage = content.style.position.keyword == StyleKeyword.Undefined && content.style.position.value == Position.Absolute;
            if (!stage && IsSheet(width)) return OpenSheetFrame(null, content, width, dismissable, null);

            var overlay = Overlay(Theme.Overlay);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            var card = Kit.Card(28);
            card.AddToClassList("df-modal");
            if (!stage) card.style.width = Mathf.Min(width, Layout.Safe.width - (Layout.Wide ? 48 : 32));
            else card.style.width = width;
            card.style.maxHeight = Length.Percent(92);
            if (!stage) card.style.maxWidth = Length.Percent(97);
            if (stage && Layout.Compact) _opaque.Add(card);
            card.style.backgroundColor = Theme.Panel;
            card.Add(content);
            overlay.Add(card);
            if (dismissable) overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) CloseModal(card); });
            Push(card, overlay, dismissable);
            Tween.FadeIn(overlay, 0.18f);
            Tween.PopIn(card, 0.3f);
            return card;
        }

        /// <summary>
        /// Opens a titled sheet (docs/LAYOUT.md §3.6). On Compact (and for big widths on Regular) a full-screen sheet:
        /// header with ✕ (if dismissable), the title, and the actions on the right (the commit button lives here, so it is
        /// never under the soft keyboard); the body scrolls. On Regular / Wide a centred card of `width` with the title on
        /// top and the actions at the bottom right. Returns the card; close it with CloseModal(card).
        /// Example:
        ///   VisualElement card = null;
        ///   card = shell.OpenSheet("Save game", body, 520, true,
        ///       new SheetAction("Cancel", () => shell.CloseModal(card), Kit.BtnKind.Ghost),
        ///       new SheetAction("Save", () => { ...; shell.CloseModal(card); }, Kit.BtnKind.Primary));
        /// </summary>
        public VisualElement OpenSheet(string title, VisualElement body, float width = 720, bool dismissable = true, params SheetAction[] actions)
        {
            if (IsSheet(width)) return OpenSheetFrame(title, body, width, dismissable, actions);
            var t = Theme.T;
            var col = new VisualElement();
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.marginBottom = t.Gap;
            if (!string.IsNullOrEmpty(title))
            {
                var tl = Kit.Title(title);
                tl.style.flexShrink = 1;
                head.Add(tl);
            }
            head.Add(Kit.Spacer());
            VisualElement card = null;
            VisualElement x = null;
            if (dismissable)
            {
                x = Kit.IconButton(IconKind.Close, () => CloseModal(card), null, Theme.TextDim);
                x.name = "sheet-close";
            }
            bool titled = !string.IsNullOrEmpty(title);
            if (titled) { if (x != null) head.Add(x); col.Add(head); }
            var scroll = Kit.Scroll();
            scroll.style.flexShrink = 1;
            scroll.Add(body);
            col.Add(scroll);
            if (!titled && x != null)
            {
                // the body has its own heading: the ✕ sits in the corner beside it instead of on an empty line above
                x.style.position = Position.Absolute; x.style.right = 0; x.style.top = 0;
                col.Add(x);
            }
            if (actions != null && actions.Length > 0)
            {
                var row = Kit.Row(10);
                row.style.marginTop = t.Gap;
                row.Add(Kit.Spacer());
                foreach (var a in actions) { var act = a; act.Button = Kit.Button(act.Text, () => act.OnClick?.Invoke(), act.Kind); row.Add(act.Button); }
                col.Add(row);
            }
            col.style.flexShrink = 1;
            col.style.minHeight = 0;
            card = OpenModal(col, width, dismissable);
            card.style.maxHeight = Length.Percent(95);   // of the live safe area: the UI size can change while it is open
            return card;
        }

        private VisualElement OpenSheetFrame(string title, VisualElement body, float width, bool dismissable, SheetAction[] actions)
        {
            var t = Theme.T;
            bool full = Layout.Compact;
            var overlay = Overlay(full ? Theme.Ink : Theme.Overlay);
            if (!full) Kit.Pad(overlay, 24);
            var sheet = new VisualElement();
            sheet.name = "sheet";
            sheet.AddToClassList("df-sheet");
            sheet.style.flexGrow = 1;
            sheet.style.flexDirection = FlexDirection.Column;
            sheet.style.backgroundColor = full ? Theme.Ink : Theme.Panel;
            sheet.style.overflow = Overflow.Hidden;
            if (!full) { Kit.Radius(sheet, t.Radius); Kit.Border(sheet, Theme.Hairline); }

            var head = new VisualElement();
            head.name = "sheet-header";
            head.style.height = t.SheetHeader;
            head.style.flexShrink = 0;
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.paddingLeft = dismissable ? 4 : t.Pad; head.style.paddingRight = t.Pad / 2;
            head.style.borderBottomWidth = 1; head.style.borderBottomColor = Theme.Hairline;
            head.style.backgroundColor = Theme.Hex(0x13161B);
            if (dismissable)
            {
                var x = Kit.IconButton(IconKind.Close, () => CloseModal(sheet), null, Theme.Text);
                x.name = "sheet-close";
                head.Add(x);
                head.Add(Kit.Fixed(4));
            }
            if (!string.IsNullOrEmpty(title))
            {
                var tl = Kit.Display(title, Theme.FsTitle, Theme.Text, true);
                tl.style.whiteSpace = WhiteSpace.NoWrap;
                tl.style.overflow = Overflow.Hidden;
                tl.style.textOverflow = TextOverflow.Ellipsis;
                tl.style.flexShrink = 1;
                tl.AddToClassList("df-ellipsis");
                head.Add(tl);
            }
            head.Add(Kit.Spacer());
            if (actions != null)
            {
                foreach (var a in actions)
                {
                    var act = a;
                    var b = Kit.Button(act.Text, () => act.OnClick?.Invoke(), act.Kind);
                    act.Button = b;
                    b.style.marginLeft = 8;
                    b.style.flexShrink = 0;   // the title gives way (ellipsis), never the commit button
                    head.Add(b);
                }
            }
            sheet.Add(head);

            var scroll = Kit.Scroll();
            scroll.name = "sheet-body";
            scroll.style.flexGrow = 1;
            scroll.style.flexShrink = 1;
            scroll.contentContainer.style.paddingLeft = scroll.contentContainer.style.paddingRight = t.Pad;
            scroll.contentContainer.style.paddingTop = scroll.contentContainer.style.paddingBottom = t.Pad;
            if (full) scroll.verticalScroller.style.marginRight = 4;   // off the safe-area edge
            scroll.Add(body);
            sheet.Add(scroll);
            overlay.Add(sheet);
            if (full) _opaque.Add(sheet);
            Push(sheet, overlay, dismissable);
            if (full) Tween.SlideUp(sheet, 40, 0.24f); else { Tween.FadeIn(overlay, 0.18f); }
            return sheet;
        }

        /// <summary>
        /// A short confirm (LAYOUT §4.9): a centred card at most 400 u wide on every class, a title, one or two lines and
        /// two buttons. Back / ✕ / Cancel close it. danger styles the commit button red.
        /// </summary>
        public VisualElement Alert(string title, string text, string commit, Action onCommit, string cancel = "Cancel", bool danger = false)
        {
            var t = Theme.T;
            var overlay = Overlay(Theme.Overlay);
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;
            var card = Kit.Card(Layout.Wide ? 24 : 16);
            card.AddToClassList("df-alert");
            card.style.width = Mathf.Min(400, Layout.Safe.width - 32);
            card.style.backgroundColor = Theme.Panel;
            card.Add(Kit.Display(title, Theme.FsBig, Theme.Text, true));
            var body = Kit.Text(text, Theme.Fs, Theme.TextDim);
            body.style.marginTop = t.GapS;
            card.Add(body);
            var row = Kit.Row(8);
            row.style.marginTop = t.Gap + 4;
            row.style.justifyContent = Justify.FlexEnd;
            row.Add(Kit.Spacer());
            row.Add(Kit.Button(cancel, () => CloseModal(card), Kit.BtnKind.Ghost));
            row.Add(Kit.Button(commit, () => { CloseModal(card); onCommit?.Invoke(); }, danger ? Kit.BtnKind.Danger : Kit.BtnKind.Primary));
            card.Add(row);
            overlay.Add(card);
            overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay) CloseModal(card); });
            Push(card, overlay, true);
            Tween.FadeIn(overlay, 0.15f);
            Tween.PopIn(card, 0.25f);
            return card;
        }

        private VisualElement Overlay(Color c)
        {
            var overlay = Abs(new VisualElement());
            overlay.name = "modal-overlay";
            overlay.style.backgroundColor = c;
            return overlay;
        }

        private void Push(VisualElement card, VisualElement overlay, bool dismissable)
        {
            card.userData = overlay;
            ModalLayer.Add(overlay);
            ModalLayer.pickingMode = PickingMode.Position;
            _modals.Add(card);
            if (!dismissable) _undismissable.Add(card);
            Kit.CloseTip();
            UpdateBleedScrim();   // the safe insets around a modal get the scrim too
        }

        private VisualElement _bleedScrim;
        private readonly HashSet<VisualElement> _opaque = new HashSet<VisualElement>();   // open modals that cover the whole screen

        private void UpdateBleedScrim()
        {
            if (_bleedScrim == null)
            {
                _bleedScrim = Abs(new VisualElement());
                _bleedScrim.name = "bleed-scrim";
                _bleedScrim.pickingMode = PickingMode.Ignore;
                _bleedScrim.style.backgroundColor = Theme.Overlay;
                Bleed.Add(_bleedScrim);
            }
            _bleedScrim.style.display = _modals.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            // phones: a full-screen sheet or set piece covers everything, so do not draw the lab or the screen behind it.
            // Visibility, not display: the layout and the scroll positions stay as they were.
            if (_frame != null) _frame.style.visibility = _opaque.Count > 0 ? Visibility.Hidden : Visibility.Visible;
        }

        public void CloseModal(VisualElement card)
        {
            if (card == null || !_modals.Contains(card)) return;
            _modals.Remove(card);
            _undismissable.Remove(card);
            _opaque.Remove(card);
            (card.userData as VisualElement)?.RemoveFromHierarchy();
            if (_modals.Count == 0)
            {
                ModalLayer.pickingMode = PickingMode.Ignore;
                if (_waiting.Count > 0) SafeRoot.schedule.Execute(FlushToasts).StartingIn(120);
            }
            UpdateBleedScrim();
        }

        /// <summary>Closes the top modal whatever it is (scripts and the smoke runner). Back uses BackModal.</summary>
        public void CloseTopModal()
        {
            if (_modals.Count > 0) CloseModal(_modals[_modals.Count - 1]);
        }

        /// <summary>Compact: top centre under the top bar, at most 2. Regular / Wide: bottom right above the ticker, at most 3.</summary>
        private void PlaceToasts()
        {
            var t = Theme.T;
            ToastLayer.Clear();
            if (Layout.Compact)
            {
                ToastLayer.style.left = t.RailW; ToastLayer.style.right = 0;
                ToastLayer.style.top = t.TopBar + 9; ToastLayer.style.bottom = StyleKeyword.Auto;
                ToastLayer.style.width = StyleKeyword.Auto;
                ToastLayer.style.alignItems = Align.Center;
                ToastLayer.style.flexDirection = FlexDirection.Column;
            }
            else
            {
                ToastLayer.style.left = StyleKeyword.Auto; ToastLayer.style.top = StyleKeyword.Auto;
                ToastLayer.style.right = t.Pad; ToastLayer.style.bottom = t.Ticker + 17;
                ToastLayer.style.width = t.ToastW;
                ToastLayer.style.alignItems = Align.Stretch;
                ToastLayer.style.flexDirection = FlexDirection.ColumnReverse;
            }
        }

        private readonly List<Action> _waiting = new List<Action>();

        private void FlushToasts()
        {
            if (ModalOpen) return;   // another one opened: its close flushes
            var list = new List<Action>(_waiting);
            _waiting.Clear();
            foreach (var a in list) a();
        }

        /// <summary>
        /// Shows a toast. While a modal is open, news waits (the last 3) and shows when it closes: a phone sheet has no room
        /// for it, and its link would open a screen behind the modal. Errors (red) always show at once.
        /// </summary>
        public void Toast(string text, Color accent, IconKind icon = IconKind.Bell, Action onClick = null)
        {
            bool wait = ModalOpen && accent != Theme.Red && (Layout.Compact || onClick != null || DeviceForge.Client.SetPieces.SetPiece.IsOpen);
            if (!wait) { ShowToast(text, accent, icon, onClick); return; }
            _waiting.Add(() => ShowToast(text, accent, icon, onClick));
            if (_waiting.Count > 3) _waiting.RemoveAt(0);
        }

        private void ShowToast(string text, Color accent, IconKind icon, Action onClick)
        {
            var tk = Theme.T;
            bool compact = Layout.Compact;
            var t = Kit.Card(compact ? 10 : 14);
            t.name = "toast";
            t.AddToClassList("df-toast");
            Kit.Hit(t);
            t.style.flexDirection = FlexDirection.Row;
            t.style.alignItems = Align.Center;
            if (compact) t.style.minHeight = 48; else if (Layout.Regular) t.style.minHeight = 52;
            if (compact)
            {
                t.style.marginBottom = 8;
                t.style.width = Mathf.Min(tk.ToastW, Layout.Safe.width - tk.RailW - 2 * tk.Pad);
            }
            else t.style.marginTop = 10;
            t.style.backgroundColor = Theme.Raised;
            t.style.borderLeftWidth = 4; t.style.borderLeftColor = accent;
            t.Add(new Icon(icon, compact ? 20 : 22, accent));
            var l = Kit.Text(text, Theme.FsSmall);
            if (!Layout.Wide) l.style.fontSize = tk.Fs;
            l.style.marginLeft = compact ? 10 : 12; l.style.flexShrink = 1;
            t.Add(l);
            t.RegisterCallback<ClickEvent>(_ => { if (!ModalOpen) onClick?.Invoke(); t.RemoveFromHierarchy(); });
            ToastLayer.Add(t);
            while (ToastLayer.childCount > tk.ToastMax) ToastLayer.RemoveAt(0);
            if (compact) Tween.SlideUp(t, -24, 0.22f); else Tween.SlideIn(t, 80, 0.22f);
            Sfx.Toast();
            // a flick (up on a phone, right elsewhere) puts it away without opening what it links to
            Vector2 from = Vector2.zero; bool down = false;
            t.RegisterCallback<PointerDownEvent>(e => { from = e.position; down = true; });
            t.RegisterCallback<PointerUpEvent>(_ => down = false);
            t.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!down) return;
                var d = (Vector2)e.position - from;
                if (compact ? d.y < -14 : d.x > 32) { down = false; t.RemoveFromHierarchy(); }
            });
            // the hold doubles while a finger rests on it
            bool held = false;
            t.RegisterCallback<PointerDownEvent>(_ => held = true);
            t.RegisterCallback<PointerUpEvent>(_ => held = false);
            t.RegisterCallback<PointerLeaveEvent>(_ => held = false);
            Action fade = () => Tween.To(0.18f, k => t.style.opacity = 1 - k, Tween.Linear, () => t.RemoveFromHierarchy(), 0, t);
            t.schedule.Execute(() => { if (held) t.schedule.Execute(fade).StartingIn(4000); else fade(); }).StartingIn(5000);
        }
    }
}
