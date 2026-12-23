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
    /// The frame around every screen (docs/VISUAL.md §3.0, docs/LAYOUT.md §3): rail, top bar, the instrument area, the news,
    /// and the modal, toast, effects and sheet layers. Owns the router, the screen's world (colours and backdrop) and Back.
    ///
    /// Two roots: the bleed (backgrounds to the screen edges, behind notches) and the safe root (inset by
    /// Layout.Insets) that holds every control and text. The frame is rebuilt when the size class changes. The rail takes the
    /// full height on every class; Compact has the Lab at the left end of the top bar and no standing ticker (the news sits in
    /// the bar, or a strip slides in where it does not fit); Regular and Wide have the Lab on the rail and a ticker.
    /// </summary>
    public sealed partial class Shell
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
        /// <summary>Flying coins, pops and confetti (Reward): above everything, takes no taps.</summary>
        public readonly VisualElement FxLayer;
        /// <summary>An empty box beside the cash: the goal flag goes here. It survives a frame rebuild.</summary>
        public readonly VisualElement TodoSlot;
        /// <summary>Where flying coins and research points land (null for a moment while the frame is rebuilt).</summary>
        public VisualElement CashTarget { get; private set; }
        public VisualElement RpTarget { get; private set; }
        private VisualElement _frame, _bleedBack, _bleedRail, _bleedTop, _bleedTicker, _safeTint;

        private readonly Dictionary<ScreenId, Instrument> _screens = new Dictionary<ScreenId, Instrument>();
        private readonly Dictionary<ScreenId, RailBtn> _railButtons = new Dictionary<ScreenId, RailBtn>();
        private readonly HashSet<ScreenId> _new = new HashSet<ScreenId>();   // rooms that got their first thing and were not opened since
        private readonly Dictionary<ScreenId, int> _badgeCounts = new Dictionary<ScreenId, int>();
        public ScreenId Current { get; private set; }
        public Instrument CurrentScreen { get { Instrument s; _screens.TryGetValue(Current, out s); return s; } }
        private readonly List<VisualElement> _modals = new List<VisualElement>();
        private readonly HashSet<VisualElement> _undismissable = new HashSet<VisualElement>();
        private readonly Dictionary<VisualElement, World> _modalWorld = new Dictionary<VisualElement, World>();
        private readonly Dictionary<VisualElement, string> _modalScene = new Dictionary<VisualElement, string>();   // OpenFull's full-bleed picture
        private int _builtGeneration = -1;

        // top bar parts (some are null in some classes)
        private Label _date, _cash, _company, _speedCycle;
        private LineChart _cashSpark;
        private readonly List<VisualElement> _speedBtns = new List<VisualElement>();
        private VisualElement _playPause, _wireDot, _companyDot;
        private double _shownCash;
        private Label _tickerText;
        private Picture _tickerPic, _stripPic, _wireLinePic, _calendar;
        private int _tickerCount = -1;
        private TickerItem _tickerLast;
        private VisualElement _strip;
        private Label _stripText;
        private IVisualElementScheduledItem _stripHide;

        public Shell(VisualElement root)
        {
            Root = root;
            root.AddToClassList("df-root");
            root.style.backgroundColor = Theme.Frame;
            Layout.ApplyClasses(root);

            Bleed = Abs(new VisualElement());
            Bleed.name = "bleed";
            Bleed.pickingMode = PickingMode.Ignore;
            root.Add(Bleed);
            _bleedBack = Abs(new VisualElement());
            _bleedBack.pickingMode = PickingMode.Ignore;
            Bleed.Add(_bleedBack);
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
            FxLayer = Abs(new VisualElement());
            FxLayer.name = "fx-layer";
            FxLayer.pickingMode = PickingMode.Ignore;
            Reward.Layer = FxLayer;
            TodoSlot = new VisualElement();
            TodoSlot.name = "todo-slot";
            TodoSlot.pickingMode = PickingMode.Ignore;
            TodoSlot.style.flexDirection = FlexDirection.Row;
            TodoSlot.style.alignItems = Align.Center;
            TodoSlot.style.flexShrink = 0;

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
            SafeRoot.Add(FxLayer);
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

        // ---------------------------------------------------------------- worlds (docs/VISUAL.md §1.2)

        private static readonly World[] Worlds = { World.Lab, World.Bench, World.Research, World.Market, World.Products, World.Deals, World.Company, World.Money };
        /// <summary>The colours of a screen.</summary>
        public static World WorldOf(ScreenId id) { return Worlds[(int)id]; }

        private World _shownWorld;

        /// <summary>The ambient world: the top modal's, else the screen's.</summary>
        private void SyncWorld()
        {
            World w = null;
            if (_modals.Count > 0) _modalWorld.TryGetValue(_modals[_modals.Count - 1], out w);
            Theme.SetAmbient(w ?? WorldOf(Current));
        }

        /// <summary>Runs code that builds parts of the current screen in the screen's own colours, also while a sheet is open over it.</summary>
        private void InScreen(Action a) { using (Theme.Use(WorldOf(Current))) a(); }

        /// <summary>The current screen's per-frame update (GameApp).</summary>
        public void UpdateScreen()
        {
            FollowKeyboard();
            var cs = CurrentScreen;
            if (cs == null) return;
            if (_modals.Count == 0) cs.Update(); else InScreen(cs.Update);
        }

        private void PaintBackdrop()
        {
            var w = WorldOf(Current);
            if (_shownWorld == w) return;
            _shownWorld = w;
            _bleedBack.Clear();
            _bleedBack.Add(Kit.Backdrop(w));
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
            else
            {
                PlaceToasts();
                if (CurrentScreen != null) InScreen(CurrentScreen.OnLayout);
            }
            ResizeSheets();
        }

        private void ApplyInsets()
        {
            var ins = Layout.Insets;
            SafeRoot.style.left = ins.x; SafeRoot.style.top = ins.y; SafeRoot.style.right = ins.z; SafeRoot.style.bottom = ins.w;
            var t = Theme.T;
            foreach (var b in new[] { _bleedRail, _bleedTop, _bleedTicker }) b.style.backgroundColor = Theme.Frame;
            _bleedRail.style.top = 0; _bleedRail.style.bottom = 0; _bleedRail.style.width = ins.x + t.RailW;
            _bleedTop.style.left = ins.x + t.RailW; _bleedTop.style.right = 0; _bleedTop.style.height = ins.y + t.TopBar + 1;
            _bleedTicker.style.display = Layout.Compact ? DisplayStyle.None : DisplayStyle.Flex;
            _bleedTicker.style.left = ins.x + t.RailW; _bleedTicker.style.right = 0; _bleedTicker.style.height = ins.w + t.Ticker + (Layout.Wide ? 0 : 1);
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
            _railButtons.Clear(); _speedBtns.Clear();
            TodoSlot.RemoveFromHierarchy();
            _date = _cash = _company = _speedCycle = null; _points = null; _cashSpark = null; _playPause = _wireDot = _companyDot = null;
            _tickerPic = _stripPic = _wireLinePic = _calendar = null; CashTarget = RpTarget = null;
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
                area.schedule.Execute(() => { var cs = CurrentScreen; if (area == Content && cs != null && cs.Root != null && cs.Root.panel != null) InScreen(cs.OnLayout); });
            });

            _frame.style.flexDirection = FlexDirection.Row;
            _frame.Add(BuildRail());
            var main = new VisualElement();
            main.style.flexGrow = 1; main.style.flexShrink = 1; main.style.flexBasis = 0; main.style.minWidth = 0;
            main.style.flexDirection = FlexDirection.Column;
            var top = Layout.Compact ? BuildTopBarCompact() : BuildTopBar();
            top.style.flexShrink = 0;   // a tall screen must not squeeze the top bar or ticker
            main.Add(top);
            var host = new VisualElement();
            host.style.flexGrow = 1; host.style.flexShrink = 1; host.style.flexBasis = 0; host.style.minHeight = 0;
            host.Add(Content);
            if (Layout.Compact) host.Add(BuildStrip());
            main.Add(host);
            if (!Layout.Compact)
            {
                var ticker = BuildTicker();
                ticker.style.flexShrink = 0;
                main.Add(ticker);
            }
            _frame.Add(main);
            SafeRoot.Insert(0, _frame);
            foreach (var kv in new List<KeyValuePair<ScreenId, int>>(_badgeCounts)) SetBadge(kv.Key, kv.Value);
            PaintRail();
            ToastLayer.Clear();
            PlaceToasts();
            ApplyInsets();
            UpdateBleedScrim();
        }

        // ---------------------------------------------------------------- rail

        private static readonly string[] RailPics = { "icons/nav_home", "icons/nav_bench", "icons/nav_research", "icons/nav_market", "icons/nav_products", "icons/nav_deals", "icons/nav_company", "icons/nav_money" };
        public static readonly string[] RailNames = { "Lab", "Bench", "Research", "Market", "Products", "Deals", "Company", "Money" };

        /// <summary>One rail item (class df-rail-btn, name "rail-&lt;Screen&gt;"): picture, name, badge. Long-press or hover: its name and key.</summary>
        private sealed class RailBtn : VisualElement
        {
            private readonly VisualElement _face, _bar;
            private readonly Picture _pic, _star;
            private readonly Label _label, _badge;
            private readonly World _world;

            public RailBtn(ScreenId id, bool label)
            {
                var t = Theme.T;
                _world = WorldOf(id);
                name = "rail-" + id;
                AddToClassList("df-rail-btn");
                style.flexShrink = 0;
                _face = Abs(new VisualElement());
                _face.pickingMode = PickingMode.Ignore;
                _face.style.left = _face.style.right = 3; _face.style.top = _face.style.bottom = 1;
                Kit.Radius(_face, 12);
                Add(_face);
                _bar = Abs(new VisualElement());
                _bar.pickingMode = PickingMode.Ignore;
                _bar.style.right = StyleKeyword.Auto; _bar.style.width = 4;
                _bar.style.top = _bar.style.bottom = Length.Percent(18);
                _bar.style.borderTopRightRadius = _bar.style.borderBottomRightRadius = 4;
                _bar.style.backgroundColor = _world.Accent;
                Add(_bar);
                _pic = Kit.Pic(RailPics[(int)id], t.RailIcon);
                Add(_pic);
                if (label)
                {
                    _label = Kit.Display(RailNames[(int)id], Theme.FsTiny, Theme.TextDim);
                    _label.style.whiteSpace = WhiteSpace.NoWrap;
                    _label.style.unityTextAlign = TextAnchor.MiddleCenter;
                    _label.pickingMode = PickingMode.Ignore;
                    Add(_label);
                }
                _badge = Kit.Display("", 12, Theme.OnAmber, true);
                _badge.style.fontSize = 12;
                _badge.style.position = Position.Absolute; _badge.style.right = 5; _badge.style.top = 2;
                _badge.style.backgroundColor = Theme.Amber; _badge.style.minWidth = t.Badge; _badge.style.height = t.Badge;
                Kit.Radius(_badge, t.Badge / 2); _badge.style.unityTextAlign = TextAnchor.MiddleCenter;
                _badge.style.display = DisplayStyle.None;
                _badge.pickingMode = PickingMode.Ignore;
                Add(_badge);
                _star = Kit.Pic("icons/state_new", 20);
                _star.style.position = Position.Absolute; _star.style.right = 4; _star.style.top = 1;
                _star.style.display = DisplayStyle.None;
                Add(_star);
            }

            /// <summary>Fits the item into the rail: a larger picture where there is room (§3.0).</summary>
            public void Fit(float w, float h)
            {
                style.width = w; style.height = h;
                float room = h - (_label != null ? Theme.T.FsTiny + 6 : 8);
                _pic.SetSize(Mathf.Clamp(Mathf.Floor(room), 24, Layout.Compact ? 32 : Theme.T.RailIcon));
            }

            public void Paint(bool active, bool empty, bool isNew)
            {
                EnableInClassList("df-rail-btn--active", active);
                _face.style.backgroundColor = active ? new Color(_world.Accent.r, _world.Accent.g, _world.Accent.b, 0.3f) : Color.clear;
                _bar.style.display = active ? DisplayStyle.Flex : DisplayStyle.None;
                if (_label != null) _label.style.color = active ? Color.white : Theme.TextDim;
                _pic.style.opacity = empty && !active ? 0.55f : 1f;
                _star.style.display = isNew && _badge.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None;
            }

            public void Badge(int n)
            {
                _badge.text = n > 9 ? "9+" : n.ToString();
                _badge.style.display = n > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private RailBtn RailItem(ScreenId id, bool label = true)
        {
            var b = new RailBtn(id, label);
            Kit.Click(b, () => Show(id));
            Kit.Tip(b, () => RailNames[(int)id] + (Layout.Touch ? "" : "  (F" + ((int)id + 2) + ")"));
            _railButtons[id] = b;
            return b;
        }

        /// <summary>The rail over the full height (§3.0): the items share it, and scroll only where even the smallest do not fit.</summary>
        private VisualElement BuildRail()
        {
            var t = Theme.T;
            var rail = new VisualElement();
            rail.name = "rail";
            rail.AddToClassList("df-seg");
            rail.style.width = t.RailW;
            rail.style.flexShrink = 0;   // a wide screen must not squeeze the rail
            rail.style.backgroundColor = Theme.Frame;
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.name = "rail-scroll";
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.style.flexGrow = 1;
            scroll.contentContainer.style.alignItems = Align.Center;
            scroll.contentContainer.style.justifyContent = Layout.Compact ? Justify.Center : Justify.FlexStart;
            var items = new List<RailBtn>();
            for (int i = Layout.Compact ? 1 : 0; i < RailPics.Length; i++)   // on a phone the Lab is at the left of the top bar
            {
                var b = RailItem((ScreenId)i);
                b.Fit(t.RailItemW, t.RailItemH);
                items.Add(b);
                scroll.Add(b);
            }
            rail.Add(scroll);
            float min = Layout.Compact ? 48 : 52, max = Layout.Compact ? 56 : t.RailItemH;
            if (!Layout.Compact) rail.style.paddingTop = 6;
            rail.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float h = scroll.layout.height;
                if (float.IsNaN(h) || h < 1) return;
                scroll.contentContainer.style.minHeight = h;
                float each = Mathf.Clamp(Mathf.Floor(h / items.Count), min, max);
                foreach (var b in items) b.Fit(t.RailItemW, each);
            });
            return rail;
        }

        /// <summary>True when a room has nothing in it yet: its picture is dimmed on the rail (it still opens).</summary>
        private static bool RoomEmpty(ScreenId id)
        {
            if (G == null) return false;
            if (id == ScreenId.Products) { foreach (var p in G.S.Products) if (p.Owner < 0) return false; return true; }
            if (id == ScreenId.Offers) return G.S.Offers.Count == 0 && G.S.Dilemmas.Count == 0;
            return false;
        }

        private readonly HashSet<ScreenId> _wasEmpty = new HashSet<ScreenId>();
        private Game _railGame;

        private void PaintRail()
        {
            bool other = _railGame != G;   // a loaded game: its rooms are not news
            _railGame = G;
            if (other) { _new.Clear(); _wasEmpty.Clear(); }
            foreach (var kv in _railButtons)
            {
                bool empty = RoomEmpty(kv.Key);
                if (empty) _wasEmpty.Add(kv.Key);
                else if (_wasEmpty.Remove(kv.Key) && kv.Key != Current) _new.Add(kv.Key);
                kv.Value.Paint(kv.Key == Current, empty, _new.Contains(kv.Key));
            }
        }

        /// <summary>Puts the "new" star on a rail item until the screen is opened.</summary>
        public void MarkNew(ScreenId id) { if (id != Current) { _new.Add(id); PaintRail(); } }

        public event Action MenuRequested;

        public void SetBadge(ScreenId id, int n)
        {
            _badgeCounts[id] = n;
            RailBtn b;
            if (!_railButtons.TryGetValue(id, out b)) return;
            b.Badge(n);
            b.Paint(id == Current, RoomEmpty(id), _new.Contains(id));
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
            if (!Layout.Compact) speeds.style.backgroundColor = Theme.Well;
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
            var m = Kit.IconButton(IconKind.Menu, () => MenuRequested?.Invoke(), () => "Menu", Theme.Text);
            m.name = "topbar-menu";
            return m;
        }

        /// <summary>A counter in the top bar: a picture and its number, one target.</summary>
        private static VisualElement Counter(string name, string key, Label value, Action onClick, Func<string> tip, out Picture pic)
        {
            var row = new VisualElement();
            row.name = name;
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            row.style.height = Layout.Compact ? 44 : Mathf.Max(44, Theme.T.MinTarget);
            row.style.minWidth = 44;
            row.style.paddingLeft = row.style.paddingRight = 4;
            pic = Kit.Pic(key, Theme.T.StatPic);
            row.Add(pic);
            value.style.marginLeft = 4;
            value.style.whiteSpace = WhiteSpace.NoWrap;
            value.pickingMode = PickingMode.Ignore;
            row.Add(value);
            Kit.Click(row, onClick);
            Kit.Tip(row, tip);
            return row;
        }

        private VisualElement CashCounter(int fontSize, float minWidth)
        {
            _cash = Kit.Display("", 24, Theme.Text, true);
            _cash.name = "cash-value";
            _cash.style.fontSize = fontSize;
            _cash.style.minWidth = minWidth;
            Picture pic;
            var row = Counter("topbar-cash", "icons/cash", _cash, () => Show(ScreenId.Finance), CashTip, out pic);
            CashTarget = pic;
            return row;
        }

        /// <summary>The calendar picture and the month; the week is in its tip.</summary>
        private VisualElement DateBox(int fontSize)
        {
            _date = Kit.Display("", 18, Theme.Text, true);
            _date.style.fontSize = fontSize;
            _date.style.whiteSpace = WhiteSpace.NoWrap;
            _date.pickingMode = PickingMode.Ignore;
            var box = new VisualElement();
            box.name = "topbar-date";
            box.style.flexDirection = FlexDirection.Row;
            box.style.alignItems = Align.Center;
            box.style.height = 44; box.style.minWidth = 44; box.style.flexShrink = 0;
            _calendar = Kit.Pic("icons/calendar", Theme.T.StatPic);
            _calendar.style.marginRight = 4;
            box.Add(_calendar);
            box.Add(_date);
            Kit.Tip(box, () => G == null ? "" : G.DateLabel + ". " + SpeedLine());
            return box;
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
            bar.style.backgroundColor = Theme.Frame;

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
            var date = DateBox(wide ? 20 : 17);
            if (wide) date.style.minWidth = 150;
            bar.Add(date);
            bar.Add(Kit.Fixed(wide ? 12 : 16));

            var speeds = SpeedGroup();
            float sw = wide ? 40 : t.MinTarget, sh = wide ? 34 : t.MinTarget;
            for (int i = 0; i < 5; i++)
            {
                int s = i;
                var b = SpeedButton(SpeedIcons[i], sw, sh, () => Session.SetSpeed(s), () => Layout.Touch ? SpeedTips[s].Substring(0, SpeedTips[s].LastIndexOf(" (")) : SpeedTips[s]);
                b.name = i == 0 ? "speed-pause" : i == 1 ? "speed-play" : i == 4 ? "speed-skip" : "speed-" + i;
                _speedBtns.Add(b);
                speeds.Add(b);
            }
            bar.Add(speeds);
            _topGap = Kit.Spacer();
            bar.Add(_topGap);

            bar.Add(TodoSlot);
            bar.Add(Kit.Fixed(8));
            bar.Add(PointsBox());
            bar.Add(Kit.Fixed(wide ? 24 : 12));

            _cashSpark = new LineChart { Area = true, Color = Theme.Lime, LineWidth = 2 };
            _cashSpark.style.width = wide ? 110 : 80; _cashSpark.style.height = wide ? 32 : 28;
            _cashSpark.style.flexShrink = 0;
            bar.Add(_cashSpark);
            bar.Add(Kit.Fixed(10));
            bar.Add(CashCounter(wide ? 26 : t.FsBig, wide ? 120 : 84));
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
        /// Compact (docs/VISUAL.md §3.0): Lab | calendar, month | play, speed, skip | news | goal | points | cash | news | menu.
        /// 48 tall, right of the rail. On the floor phone the news, the calendar picture and the skip button give way.
        /// </summary>
        private VisualElement BuildTopBarCompact()
        {
            var t = Theme.T;
            var bar = new VisualElement();
            bar.name = "topbar";
            bar.style.height = t.TopBar + 1;
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.backgroundColor = Theme.Frame;

            var home = RailItem(ScreenId.Home, false);
            home.Fit(48, t.TopBar);
            bar.Add(home);
            bar.Add(Kit.Fixed(4));
            bar.Add(DateBox(t.FsSmall));
            bar.Add(Kit.Fixed(6));

            var speeds = SpeedGroup();
            _playPause = SpeedButton(IconKind.Pause, t.MinTarget, t.MinTarget, () => Session.TogglePause(), () => Session.Speed == 0 ? "Play" : "Pause");
            _playPause.name = "speed-play";
            speeds.Add(_playPause);
            var cycle = new VisualElement();
            cycle.name = "speed-cycle";
            cycle.style.width = t.MinTarget; cycle.style.height = t.MinTarget; cycle.style.alignItems = Align.Center; cycle.style.justifyContent = Justify.Center;
            cycle.style.flexShrink = 0;
            _speedCycle = Kit.Display("2x", 15, Theme.TextDim, true);
            _speedCycle.style.fontSize = 15;
            _speedCycle.pickingMode = PickingMode.Ignore;
            cycle.Add(_speedCycle);
            Kit.Click(cycle, () =>
            {
                int cur = Session.Speed >= 1 && Session.Speed <= 3 ? Session.Speed : Session.LastSpeed;
                Session.SetSpeed(cur >= 3 ? 1 : cur + 1);
            });
            Kit.Tip(cycle, () => "How fast the weeks go by");
            speeds.Add(cycle);
            var skip = SpeedButton(IconKind.Skip, t.MinTarget, t.MinTarget, () => Session.SetSpeed(4), () => "Skip to the next event");
            skip.name = "speed-skip";
            _speedBtns.Add(skip);
            speeds.Add(skip);
            bar.Add(speeds);
            bar.Add(BuildWireLine());
            bar.Add(TodoSlot);
            bar.Add(PointsBox());
            bar.Add(CashCounter(t.FsBig, 56));

            var wire = Kit.PicButton("icons/news", null, OpenWire, "News", 26);
            wire.name = "topbar-wire";
            _wireDot = Kit.Dot(Theme.Amber, 10);
            _wireDot.style.position = Position.Absolute; _wireDot.style.right = 5; _wireDot.style.top = 5;
            _wireDot.style.display = DisplayStyle.None;
            _wireDot.pickingMode = PickingMode.Ignore;
            wire.Add(_wireDot);
            bar.Add(wire);
            bar.Add(MenuButton());
            var cal = _calendar;
            bar.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                float w = bar.layout.width;
                if (float.IsNaN(w)) return;
                cal.style.display = w < 680 ? DisplayStyle.None : DisplayStyle.Flex;
                // the points never fold away: on the floor phone the skip button does (docs/DEPTH.md 2.3)
                skip.style.display = w < 620 ? DisplayStyle.None : DisplayStyle.Flex;
                if (_date != null && G != null) _date.text = DateText();
            });
            return bar;
        }

        /// <summary>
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
            _wireLine.style.flexDirection = FlexDirection.Row;
            _wireLine.style.alignItems = Align.Center;
            _wireLine.style.justifyContent = Justify.FlexStart;
            _wireLine.style.paddingLeft = 8; _wireLine.style.paddingRight = 6;
            _wireLine.style.overflow = Overflow.Hidden;
            _wireLinePic = Kit.Pic(null, 28);
            _wireLine.Add(_wireLinePic);
            _wireLineText = Kit.Text("", Theme.FsTiny, Theme.Text);
            _wireLineText.style.marginLeft = 6;
            _wireLineText.style.flexShrink = 1;
            _wireLineText.pickingMode = PickingMode.Ignore;
            _wireLine.Add(_wireLineText);
            Kit.Click(_wireLine, () => { if (WireLineFits) OpenWire(); });
            _wireLine.RegisterCallback<GeometryChangedEvent>(_ => FillWireLine());
            return _wireLine;
        }

        private VisualElement _wireLine;
        private Label _wireLineText;
        private bool WireLineFits { get { return _wireLine != null && _wireLine.layout.width >= 130; } }

        private void FillWireLine()
        {
            if (_wireLine == null || _wireLineText == null) return;
            bool show = WireLineFits && G != null && G.S.Ticker.Count > 0 && !Flows.IsQuiet;
            _wireLine.pickingMode = show ? PickingMode.Position : PickingMode.Ignore;
            _wireLinePic.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            string s = "";
            if (show)
            {
                var item = G.S.Ticker[G.S.Ticker.Count - 1];
                _wireLinePic.Key = Words.TickerPicture(item);
                s = Words.Fit(item.Text, Mathf.FloorToInt((_wireLine.layout.width - 50) / 6.6f) * 2 - 6);
            }
            if (_wireLineText.text != s) _wireLineText.text = s;
        }

        private static string SpeedLine()
        {
            int s = Session.Speed;
            return s == 0 ? "Paused." : s == 4 ? "Skipping to the next event." : "Running at " + s + "x.";
        }

        private static string CashTip()
        {
            return G == null ? "" : "You have " + Game.Money(G.S.Cash) + " and spend about " + Game.Money(G.S.ExpenseAvg) + " a week. Lowest allowed: " + Game.Money(G.OverdraftFloor) + ".";
        }

        private static Game G { get { return Session.G; } }

        /// <summary>"Wk 9 · Feb 2001" as "Feb 2001", or "Feb 01" on the floor phone.</summary>
        private string DateText()
        {
            string d = G.DateLabel ?? "";
            int dot = d.IndexOf('·');
            if (dot >= 0) d = d.Substring(dot + 1).Trim();
            int sp = d.LastIndexOf(' ');
            if (_calendar != null && _calendar.style.display == DisplayStyle.None && sp > 0 && d.Length - sp - 1 == 4) d = d.Substring(0, sp + 1) + d.Substring(d.Length - 2);
            return d;
        }

        private static bool Shown(VisualElement e)
        {
            for (var p = e; p != null; p = p.hierarchy.parent) if (p.resolvedStyle.display == DisplayStyle.None) return false;
            return true;
        }

        /// <summary>One amber button at a time: while the screen has one of its own, a paused Play is drawn in the card colour.</summary>
        private bool ScreenHasAmber()
        {
            foreach (var b in Content.Query<Button>(className: "df-btn--primary").Build()) if (b.enabledSelf && Shown(b)) return true;
            return false;
        }

        private void PaintSpeeds()
        {
            bool amber = !ScreenHasAmber();
            var w = WorldOf(Current);
            Color playFill = amber ? Theme.Amber : w.CardLight, playIcon = amber ? Theme.OnAmber : Theme.Text;
            if (Layout.Compact)
            {
                bool running = Session.Speed > 0;
                if (_playPause != null) PaintSpeed(_playPause, running ? Color.clear : playFill, running ? Theme.Text : playIcon, running ? IconKind.Pause : IconKind.Play);
                if (_speedCycle != null)
                {
                    bool on = Session.Speed >= 1 && Session.Speed <= 3;
                    _speedCycle.text = (on ? Session.Speed : Mathf.Clamp(Session.LastSpeed, 1, 3)) + "x";
                    _speedCycle.style.color = on ? Theme.Amber : Theme.TextDim;
                }
                if (_speedBtns.Count > 0) PaintSpeed(_speedBtns[0], Session.Speed == 4 ? w.CardLight : Color.clear, Theme.Text);
                return;
            }
            for (int i = 0; i < _speedBtns.Count; i++)
            {
                bool on = Session.Speed == i;
                if (i == 1 && Session.Speed == 0) PaintSpeed(_speedBtns[i], playFill, playIcon);
                else PaintSpeed(_speedBtns[i], on ? w.CardLight : Color.clear, on ? Theme.Text : Theme.TextDim);
            }
        }

        public void RefreshTopBar()
        {
            if (G == null) return;
            if (_company != null) _company.text = G.S.CompanyName;
            if (_companyDot != null) _companyDot.style.backgroundColor = Theme.Company(G.S.CompanyColor);
            if (_date != null) _date.text = DateText();
            SyncPoints();
            PaintRail();
            PaintSpeeds();
            if (_cash != null)
            {
                if (double.IsNaN(_shownCash)) { _shownCash = G.S.Cash; _cash.text = Game.Money(G.S.Cash); }
                else if (Math.Abs(_shownCash - G.S.Cash) > 0.5)
                {
                    double from = _shownCash;
                    _shownCash = G.S.Cash;
                    if (G.S.Cash > from && CashTarget != null) Tween.Pulse(CashTarget, 0.3f, 0.3f);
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
            if (starts(new[] { "Research ", "Miniaturised:", "Invented:", "Started:", "Stopped:", "New idea:" }) || s.EndsWith(" is ready for your next phone", StringComparison.Ordinal)) return ScreenId.Research;
            if (starts(new[] { "Loan:", "Back above" })) return ScreenId.Finance;
            if (starts(new[] { "Moved into", "Restructuring:" })) return ScreenId.Company;
            if (G != null && item.Rival < 0) foreach (var p in G.S.People.All) if (!string.IsNullOrEmpty(p.Name) && (s.StartsWith(Game.FirstName(p) + " ", StringComparison.Ordinal) || s.StartsWith(Game.FirstName(p) + ":", StringComparison.Ordinal))) return ScreenId.Company;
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
            t.style.backgroundColor = Theme.Frame;
            t.style.overflow = Overflow.Hidden;
            var line = new VisualElement();
            line.name = "ticker-line";
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            line.style.flexGrow = 1; line.style.flexShrink = 1; line.style.minWidth = 0;
            line.style.alignSelf = Align.Stretch;
            line.style.paddingLeft = Layout.Wide ? 24 : 16;
            line.style.overflow = Overflow.Hidden;
            _tickerPic = Kit.Pic("icons/news", tk.Ticker >= 44 ? 32 : 26);
            _tickerPic.style.marginRight = 10;
            line.Add(_tickerPic);
            _tickerText = Kit.Text("", Theme.FsSmall, Theme.Text);
            _tickerText.style.whiteSpace = WhiteSpace.NoWrap;
            _tickerText.style.overflow = Overflow.Hidden;
            _tickerText.style.textOverflow = TextOverflow.Ellipsis;
            _tickerText.style.flexShrink = 1;
            _tickerText.AddToClassList("df-ellipsis");
            line.Add(_tickerText);
            Kit.Click(line, () => OpenWireSource(_tickerLast));
            t.Add(line);
            var more = Kit.IconButton(IconKind.Arrow, OpenWire, () => "All the news", Theme.TextDim, tk.Ticker);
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
            _strip.style.backgroundColor = Theme.Frame;
            _strip.style.display = DisplayStyle.None;
            _stripPic = Kit.Pic("icons/news", 32);
            _stripPic.style.marginRight = 10;
            _strip.Add(_stripPic);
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
            _stripText.style.height = t.MinTarget;
            _stripText.style.unityTextAlign = TextAnchor.MiddleLeft;
            Kit.Click(_stripText, () => { HideStrip(); OpenWireSource(_tickerLast); });
            return _strip;
        }

        private void ShowStrip(TickerItem item)
        {
            if (_strip == null) return;
            _stripPic.Key = Words.TickerPicture(item);
            _stripText.text = Words.Short(item.Text);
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
                if (_tickerText != null) { _tickerText.text = "No news yet"; }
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
                _tickerPic.Key = Words.TickerPicture(item);
                _tickerText.text = Words.Short(item.Text, 12);
                Tween.SlideIn(_tickerText, 40, 0.3f);
            }
            if (fresh && Layout.Compact)
            {
                if (_wireDot != null) _wireDot.style.display = DisplayStyle.Flex;
                if (!ModalOpen && !WireLineFits && !Flows.IsQuiet) ShowStrip(item);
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
            if (G == null || G.S.Ticker.Count == 0) col.Add(Kit.Dim("No news yet."));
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
                    row.name = "news-row";
                    var pic = Kit.PicTile(Words.TickerPicture(item), 40, item.Kind == 1 ? Theme.OwnerColor(item.Rival, 0) : item.Kind == 2 ? ArtKeys.Extras : item.Kind == 3 ? ArtKeys.RadioC : (Color?)null);
                    pic.style.marginRight = 12;
                    row.Add(pic);
                    var txt = Kit.Text(item.Text, Theme.FsSmall, Theme.Text);
                    txt.style.fontSize = Theme.T.Fs;
                    txt.style.flexShrink = 1;
                    row.Add(txt);
                    row.Add(Kit.Spacer());
                    var date = Kit.Display(Game.DateString(item.Week), Theme.FsTiny, Theme.TextDim);
                    date.style.flexShrink = 0;
                    date.style.marginLeft = 12;
                    date.style.whiteSpace = WhiteSpace.NoWrap;
                    row.Add(date);
                    Kit.Click(row, () => { CloseModal(card); OpenWireSource(item); });
                    col.Add(row);
                }
            }
            if (col.childCount == 0) col.Add(Kit.Dim("No news yet."));
            card = OpenSheet("News", col, 760, true);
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
            if (Current != id && Layout.Compact && (id == ScreenId.Bench || Current == ScreenId.Bench)) ToastLayer.Clear();   // toasts lie elsewhere there
            Current = id;
            PlaceToasts();
            _new.Remove(id);
            SyncWorld();
            PaintBackdrop();
            PaintRail();
            var s = CurrentScreen;
            if (s == null) return;
            if (s.Root == null)
            {
                var t = Theme.T;
                s.Root = new VisualElement();
                s.Root.name = "screen-" + id;
                WorldOf(id).ApplyTo(s.Root);
                s.Root.style.flexGrow = 1;
                s.Root.style.paddingLeft = s.Root.style.paddingRight = t.Pad;
                s.Root.style.paddingTop = s.Root.style.paddingBottom = Layout.Wide ? 20 : Layout.Regular ? 16 : 10;
                try { InScreen(() => s.Build(s.Root)); }
                catch (Exception e) { Debug.LogException(e); }
            }
            Content.Add(s.Root);
            InScreen(() => { s.OnShow(); s.Refresh(); });
            if (G != null) Content.schedule.Execute(PaintSpeeds);   // after layout: is there an amber button on this screen?
            if (Layout.Compact) Tween.FadeIn(s.Root, 0.16f);
            else Tween.SlideIn(s.Root, 40, 0.32f);
        }

        /// <summary>The same as Show, for callers that are not screens (the lesson, goals).</summary>
        public void Go(ScreenId id) { Show(id); }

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
                line.style.backgroundColor = Theme.Frame;   // the bar's own colour, over the news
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
            if (cs != null && cs.Root != null && cs.Root.panel != null) InScreen(cs.Refresh);
        }

        public void OnWeek(List<GameEvent> evs)
        {
            _newWeek = true;
            _drops = G != null ? new List<RpDrop>(G.Drops) : new List<RpDrop>();
            foreach (var kv in _screens) if (kv.Value.Root != null) using (Theme.Use(WorldOf(kv.Key))) kv.Value.OnWeek(evs);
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
            if (Flows.BackFirst != null && Flows.BackFirst()) return;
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
            if (!stage) { card.style.width = CardWidth(width); _wanted[card] = width; }
            else card.style.width = width;
            card.style.maxHeight = Length.Percent(92);
            if (!stage) card.style.maxWidth = Length.Percent(97);
            if (stage && Layout.Compact) _opaque.Add(card);
            if (stage) card.style.backgroundColor = Theme.W.Bottom; else Dress(card);
            card.Add(content);
            overlay.Add(card);
            if (dismissable) CloseOutside(overlay, card);
            Push(card, overlay, dismissable);
            Tween.FadeIn(overlay, 0.18f);
            Tween.PopIn(card, 0.3f);
            return card;
        }

        /// <summary>A modal card: the world's gradient, so that the cards inside it stand out.</summary>
        private static void Dress(VisualElement card)
        {
            var w = Theme.W;
            Kit.PaintGradient(card, w.Top, w.Bottom);
            card.style.backgroundColor = w.Bottom;
            Kit.Border(card, w.Line, 2);
        }

        /// <summary>
        /// A full-screen page without a header, on every size class: the title and the ending. scene fills the screen to its
        /// edges, behind notches; the content (its root grows to the safe area) lies on it. Close it with CloseModal.
        /// </summary>
        public VisualElement OpenFull(VisualElement content, World world, string scene = null, bool dismissable = false)
        {
            using (Theme.Use(world))
            {
                var overlay = Overlay(Color.clear);
                var page = Abs(new VisualElement());
                page.name = "full-page";
                content.style.flexGrow = 1;
                page.Add(content);
                overlay.Add(page);
                _opaque.Add(page);
                if (scene != null) _modalScene[page] = scene;
                Push(page, overlay, dismissable);
                Tween.FadeIn(page, 0.25f);
                return page;
            }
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
            var overlay = Overlay(full ? Color.clear : Theme.Overlay);   // full: the world is painted to the screen edges behind it
            if (!full) Kit.Pad(overlay, 24);
            var sheet = new VisualElement();
            sheet.name = "sheet";
            sheet.AddToClassList("df-sheet");
            sheet.style.flexGrow = 1;
            sheet.style.flexDirection = FlexDirection.Column;
            sheet.style.overflow = Overflow.Hidden;
            if (!full) { Dress(sheet); Kit.Radius(sheet, t.Radius); }

            var head = new VisualElement();
            head.name = "sheet-header";
            head.style.height = t.SheetHeader;
            head.style.flexShrink = 0;
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.paddingLeft = dismissable ? 4 : t.Pad; head.style.paddingRight = t.Pad / 2;
            head.style.backgroundColor = new Color(Theme.Frame.r, Theme.Frame.g, Theme.Frame.b, 0.6f);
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
            card.style.width = CardWidth(400);
            _wanted[card] = 400;
            Dress(card);
            card.Add(Kit.Display(title, Theme.FsBig, Theme.Text, true));
            var body = Kit.Text(text, Theme.Fs, Theme.Text);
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
            CloseOutside(overlay, card);
            Push(card, overlay, true);
            Tween.FadeIn(overlay, 0.15f);
            Tween.PopIn(card, 0.25f);
            return card;
        }

        /// <summary>
        /// A tap beside a card closes it, but not in its first half second: a card that comes up under a finger on its way
        /// somewhere else would be gone unread.
        /// </summary>
        private void CloseOutside(VisualElement overlay, VisualElement card)
        {
            float since = Time.unscaledTime;
            overlay.RegisterCallback<ClickEvent>(e => { if (e.target == overlay && Finger.Tap(e) && Time.unscaledTime - since > 0.5f) CloseModal(card); });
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
            _modalWorld[card] = Theme.W;
            Theme.W.ApplyTo(overlay);
            // a phone sheet fills the screen: a toast from before would lie over its header (errors raised in it still show)
            if (Layout.Compact) ToastLayer.Clear();
            if (!dismissable) _undismissable.Add(card);
            SyncWorld();
            Kit.CloseTip();
            UpdateBleedScrim();   // the safe insets around a modal get the scrim too
        }

        private VisualElement _bleedScrim, _scrimFor;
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
            // the topmost page that covers everything paints its world to the screen edges; pages under it are not drawn
            int cover = -1;
            for (int i = 0; i < _modals.Count; i++) if (_opaque.Contains(_modals[i])) cover = i;
            for (int i = 0; i < _modals.Count; i++)
            {
                var o = _modals[i].userData as VisualElement;
                if (o != null) Cover(o, i < cover);
            }
            var page = cover >= 0 ? _modals[cover] : null;
            if (page == null || page != _scrimFor)
            {
                _scrimFor = page;
                _bleedScrim.Clear();
                _bleedScrim.style.backgroundColor = page == null ? Theme.Overlay : Color.clear;
                if (page != null)
                {
                    string scene;
                    bool own = _modalScene.TryGetValue(page, out scene);
                    var w = _modalWorld[page];
                    _bleedScrim.Add(Kit.Backdrop(w, own ? scene : null, own ? 1f : 0.35f));
                }
            }
            // phones: a full-screen sheet or set piece covers everything, so do not draw the lab or the screen behind it.
            // Visibility, not display: the layout and the scroll positions stay as they were.
            if (_frame != null) Cover(_frame, _opaque.Count > 0);
        }

        /// <summary>Hides what a full page covers. The opacity too: a child that sets its own visibility would shine through.</summary>
        private static void Cover(VisualElement e, bool covered)
        {
            bool was = e.style.visibility == Visibility.Hidden;
            e.style.visibility = covered ? Visibility.Hidden : Visibility.Visible;
            if (covered) e.style.opacity = 0; else if (was) e.style.opacity = 1;
        }

        public void CloseModal(VisualElement card)
        {
            if (card == null || !_modals.Contains(card)) return;
            _modals.Remove(card);
            _undismissable.Remove(card);
            _opaque.Remove(card);
            _modalWorld.Remove(card);
            _modalScene.Remove(card);
            _resize.Remove(card);
            _wanted.Remove(card);
            Finger.Guard();
            SyncWorld();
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

        /// <summary>
        /// Compact: top centre under the top bar, at most 2; on the Bench at the bottom left, over the board: its tool buttons
        /// are at the top. Regular / Wide: bottom right above the ticker, at most 3.
        /// </summary>
        private void PlaceToasts()
        {
            var t = Theme.T;
            var st = ToastLayer.style;
            if (Layout.Compact)
            {
                bool low = Current == ScreenId.Bench && !ModalOpen;
                st.left = t.RailW + (low ? t.Pad : 0);
                st.right = low ? new StyleLength(StyleKeyword.Auto) : 0;
                st.top = low ? new StyleLength(StyleKeyword.Auto) : t.TopBar + 9;
                st.bottom = low ? 4 : new StyleLength(StyleKeyword.Auto);
                st.width = StyleKeyword.Auto;
                st.alignItems = low ? Align.FlexStart : Align.Center;
                st.flexDirection = FlexDirection.Column;
            }
            else
            {
                st.left = StyleKeyword.Auto; st.top = StyleKeyword.Auto;
                st.right = t.Pad; st.bottom = t.Ticker + 17;
                st.width = t.ToastW;
                st.alignItems = Align.Stretch;
                st.flexDirection = FlexDirection.ColumnReverse;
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
            Toast(text, accent, ArtKeys.Of(icon) ?? (icon == IconKind.Check ? "icons/state_ok" : "icons/news"), onClick);
        }

        /// <summary>
        /// The same with a picture ("icons/stat_delivery", a face). Keep the words to seven. While Flows.Quiet holds (the
        /// lesson runs) only errors show.
        /// </summary>
        public void Toast(string text, Color accent, string picture, Action onClick = null)
        {
            bool error = accent == Theme.Red;
            if (!error && Flows.IsQuiet) return;
            bool wait = ModalOpen && !error && (Layout.Compact || onClick != null || DeviceForge.Client.SetPieces.SetPiece.IsOpen);
            if (!wait) { ShowToast(text, accent, picture, onClick); return; }
            _waiting.Add(() => ShowToast(text, accent, picture, onClick));
            if (_waiting.Count > 3) _waiting.RemoveAt(0);
        }

        private void ShowToast(string text, Color accent, string picture, Action onClick)
        {
            var tk = Theme.T;
            bool compact = Layout.Compact;
            PlaceToasts();
            var t = new VisualElement();
            t.name = "toast";
            t.AddToClassList("df-toast");
            // news without a link takes no touches: what lies under it stays in reach
            if (onClick != null) Kit.Hit(t); else t.pickingMode = PickingMode.Ignore;
            t.style.flexDirection = FlexDirection.Row;
            t.style.alignItems = Align.Center;
            t.style.minHeight = 52;
            Kit.Pad(t, 5);
            t.style.paddingRight = 16;
            Kit.Radius(t, 16);
            t.style.backgroundColor = Theme.Frame;
            Kit.Border(t, new Color(accent.r, accent.g, accent.b, 0.8f), 2);
            if (compact) { t.style.marginBottom = 8; t.style.maxWidth = Mathf.Min(tk.ToastW, (Layout.Safe.width - tk.RailW) * (Current == ScreenId.Bench && !ModalOpen ? 0.46f : 1) - 2 * tk.Pad); }
            else t.style.marginTop = 10;
            var tile = Kit.PicTile(picture, 40);
            tile.pickingMode = PickingMode.Ignore;
            t.Add(tile);
            var l = Kit.Text(text, Theme.FsSmall);
            if (!Layout.Wide) l.style.fontSize = tk.Fs;
            l.style.marginLeft = 10; l.style.flexShrink = 1;
            l.pickingMode = PickingMode.Ignore;
            t.Add(l);
            t.RegisterCallback<ClickEvent>(e => { if (!Finger.Tap(e)) return; Finger.Fire(t); t.RemoveFromHierarchy(); if (!ModalOpen) onClick?.Invoke(); });
            ToastLayer.Add(t);
            while (ToastLayer.childCount > tk.ToastMax) ToastLayer.RemoveAt(0);
            if (compact) Tween.SlideUp(t, -24, 0.22f); else Tween.SlideIn(t, 80, 0.22f);
            Sfx.Toast();
            // a flick (up or sideways on a phone, right elsewhere) puts it away without opening what it links to
            Vector2 from = Vector2.zero; bool down = false;
            t.RegisterCallback<PointerDownEvent>(e => { from = e.position; down = true; });
            t.RegisterCallback<PointerUpEvent>(_ => down = false);
            t.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (!down) return;
                var d = (Vector2)e.position - from;
                if (compact ? d.y < -14 || Mathf.Abs(d.x) > 40 : d.x > 32) { down = false; t.RemoveFromHierarchy(); }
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
