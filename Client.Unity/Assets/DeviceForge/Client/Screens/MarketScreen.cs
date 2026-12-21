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
    /// MARKET BOARD (GAME_DESIGN §7, §8.2–8.3, §13.2). Three columns at the 1800 × 948 instrument area:
    ///  - left: the band's numbers: potential buyers (now and the next 52 weeks), the price band, what
    ///    buyers weigh (ω and its trend), the per-axis medians and the median value;
    ///  - centre: the shelf scatter of every product on sale in the band and a sortable table of them;
    ///  - right: what is coming (must-haves a year ahead, new tiers, the season), the rival cards and the
    ///    Wire history (MarketRivals.cs).
    /// The band is Session.MarketBand, so other screens can open the board on a band.
    /// </summary>
    public sealed partial class MarketScreen : Instrument
    {
        public override string Title { get { return "Market"; } }

        /// <summary>Opens the Market board on a band (0 Value, 1 Mainstream, 2 Flagship).</summary>
        public static void Open(Shell shell, int band)
        {
            Session.MarketBand = Mathf.Clamp(band, 0, 2);
            shell.Show(ScreenId.Market);
        }

        // header
        private VisualElement _tabsHost;
        private Label _subtitle;
        // left column
        private Label _demandNum, _demandSeason, _demandReadout, _demandYear;
        private MarketDemandChart _demandChart;
        private VisualElement _priceBody, _omegaBody, _medBody, _medChipHost;
        private Label _priceRange;
        private MarketPriceRuler _ruler;
        // centre column
        private MarketShelfChart _shelf;
        private VisualElement _shelfTip, _legend, _yTabsHost, _shelfEmpty, _tableHead, _tableRows;
        private Label _shelfSub, _tableTitle;
        // right column (MarketRivals.cs)
        private VisualElement _comingBody, _rivalsHost, _wireBody;
        private Label _wireCountLabel;

        private int _band = -1, _yMode, _sortCol = 6, _lastMode = -1, _wireSeen = -1, _hoverRow = -1;
        private bool _sortDesc = true, _animate = true;
        private double _shownDemand = -1;
        private Game _lastGame;
        private List<Product> _onShelf = new List<Product>();
        private readonly Dictionary<int, MarketShelfChart.Dot> _dots = new Dictionary<int, MarketShelfChart.Dot>();
        private readonly Dictionary<int, Vector2> _lastNorm = new Dictionary<int, Vector2>();
        private readonly Dictionary<int, double> _lastPrice = new Dictionary<int, double>();
        private readonly Dictionary<int, VisualElement> _rows = new Dictionary<int, VisualElement>();

        private static readonly string[] YModes = { "Score", "PERF", "SCREEN", "STAMINA", "BUILD", "FEATURES" };
        private const float LeftW = 372, RightW = 432;

        // ================================================================ build

        // frame (LAYOUT §4.4): Wide = today's three columns; Regular = left 320 | band + Shelf/Rivals/Coming tabs;
        // Compact = band row + Shelf/On sale/Buyers/Rivals/Coming tabs
        private enum Frame { Wide, Regular, Compact }
        private Frame _frame;
        private bool _floor;                 // Compact at the floor (under 620 u across): fewer table columns, V/M/F bands
        private VisualElement _root;
        private ProductsUi.Panes _panes;

        /// <summary>Selects a pane of the current frame's tab bar (Compact: Shelf..Coming; Regular: Shelf, Rivals, Coming). For the smoke runner.</summary>
        public void SelectTab(int i) { _panes?.SelectTab(i); SyncAxisBtn(); }
        private VisualElement _axisBtnHost, _wireBtn;
        private Label _axisBtnLabel;
        private int _expanded = -1;          // touch: the table row opened in place
        /// <summary>The pane shown on Compact (0 Shelf, 1 On sale, 2 Buyers, 3 Rivals, 4 Coming) and Regular (0 Shelf, 1 Rivals, 2 Coming).</summary>
        public static int CompactTab, RegularTab;

        public override void Build(VisualElement root)
        {
            _root = root;
            // Build runs again on a class change: forget everything tied to the old elements
            _rightTabShown = -1; _cols = null; _dots.Clear(); _rows.Clear(); _lastNorm.Clear(); _lastPrice.Clear();
            _axisBtnHost = null; _axisBtnLabel = null; _wireBtn = null;
            _shownDemand = -1; _band = -1; _wireSeen = -1; _animate = true; _hoverRow = -1; _lastMode = -1; _expanded = -1;
            _rightTabsHost = null; _wireCard = null; _panes = null; _axisBtnHost = null; _axisBtnLabel = null;
            var area = Shell.ContentSize;
            _frame = Layout.Wide ? Frame.Wide : Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
            _floor = _frame == Frame.Compact && area.x < 620;
            root.style.flexDirection = FlexDirection.Column;
            _subtitle = Kit.Dim("", Theme.Fs);
            if (_frame == Frame.Wide) BuildWide(root);
            else if (_frame == Frame.Regular) BuildRegular(root, area);
            else BuildCompact(root, area);
        }

        public override void OnLayout()
        {
            // the 1000 x 600 frame rule and the floor rule can flip inside one size class
            if (_root == null || Layout.Wide) return;
            var area = Shell.ContentSize;
            var f = Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
            bool floor = f == Frame.Compact && area.x < 620;
            if (f == _frame && floor == _floor) return;
            _root.Clear();
            Build(_root);
            Refresh();
        }

        public override bool CancelGesture()
        {
            // Back step 2: close the shelf callout
            if (_shelfTip != null && _shelfTip.style.display == DisplayStyle.Flex && Layout.Touch)
            {
                _shelfTip.style.display = DisplayStyle.None;
                if (_shelf != null) { _shelf.HoverId = -1; _shelf.Redraw(); }
                return true;
            }
            return false;
        }

        private void BuildWide(VisualElement root)
        {
            var head = HRow();
            head.style.marginBottom = 14;
            head.style.flexShrink = 0;
            var title = Kit.Title("Market board");
            head.Add(title);
            _subtitle.style.marginLeft = 16; _subtitle.style.marginTop = 8;
            head.Add(_subtitle);
            head.Add(Kit.Spacer());
            _tabsHost = new VisualElement();
            head.Add(_tabsHost);
            root.Add(head);

            var body = HRow(Align.Stretch);
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            root.Add(body);

            var left = Kit.Scroll();
            left.style.width = LeftW; left.style.flexGrow = 0; left.style.flexShrink = 0;
            body.Add(left);
            var centre = Kit.Scroll();
            centre.style.marginLeft = Theme.Gap; centre.style.marginRight = Theme.Gap;
            body.Add(centre);
            var right = Kit.Scroll();
            right.style.width = RightW; right.style.flexGrow = 0; right.style.flexShrink = 0;
            body.Add(right);

            BuildLeft(left.contentContainer);
            BuildCentre(centre.contentContainer);
            BuildRight(right.contentContainer);
        }

        private void BuildRegular(VisualElement root, Vector2 area)
        {
            var t = Theme.T;
            var body = HRow(Align.Stretch);
            body.style.flexGrow = 1;
            body.style.minHeight = 0;
            root.Add(body);

            var left = Kit.Scroll();
            left.style.width = area.x < 1100 ? 300 : 320; left.style.flexGrow = 0; left.style.flexShrink = 0;
            left.style.marginRight = t.Gap;
            body.Add(left);
            BuildLeft(left.contentContainer);

            var right = new VisualElement();
            right.style.flexGrow = 1; right.style.flexShrink = 1; right.style.minWidth = 0;
            body.Add(right);
            var head = HRow();
            head.style.flexShrink = 0;
            head.style.marginBottom = t.Gap;
            _tabsHost = new VisualElement();
            head.Add(_tabsHost);
            head.Add(Kit.Spacer());
            _panes = new ProductsUi.Panes(new[] { "Shelf", "Rivals", "Coming" }, Mathf.Clamp(RegularTab, 0, 2));
            _panes.Bar.style.marginBottom = 0;
            head.Add(_panes.Bar);
            right.Add(head);
            _panes.Host.style.minHeight = 0;
            right.Add(_panes.Host);

            var shelfPane = Kit.Scroll();
            shelfPane.style.flexGrow = 1;
            float chartH = area.y < 700 ? 300 : Mathf.Min(380, area.y - 300);
            BuildShelf(shelfPane.contentContainer, chartH, false);
            BuildTable(shelfPane.contentContainer);
            _panes.Add(shelfPane);

            var rivalsPane = Kit.Scroll();
            rivalsPane.style.flexGrow = 1;
            BuildRivalsWire(rivalsPane.contentContainer);
            _rivalsHost.style.flexDirection = FlexDirection.Row;
            _rivalsHost.style.flexWrap = Wrap.Wrap;
            _rivalsHost.style.justifyContent = Justify.SpaceBetween;
            _panes.Add(rivalsPane);

            var comingPane = Kit.Scroll();
            comingPane.style.flexGrow = 1;
            BuildComing(comingPane.contentContainer);
            _panes.Add(comingPane);
            HookPanes(i => RegularTab = i);
        }

        private void BuildCompact(VisualElement root, Vector2 area)
        {
            var t = Theme.T;
            // band segments and, on the Shelf tab, the axis picker
            var head = HRow();
            head.style.flexShrink = 0;
            head.style.marginBottom = t.GapS + 2;
            _tabsHost = new VisualElement();
            head.Add(_tabsHost);
            head.Add(Kit.Spacer());
            _axisBtnHost = new VisualElement();
            var axisBtn = Kit.Row(6);
            axisBtn.AddToClassList("df-btn");
            axisBtn.style.height = t.CtlH; axisBtn.style.paddingLeft = axisBtn.style.paddingRight = 12;
            _axisBtnLabel = Kit.Display(YModes[_yMode] + " ▾", Theme.FsSmall, Theme.Text, true);
            _axisBtnLabel.pickingMode = PickingMode.Ignore;
            axisBtn.Add(_axisBtnLabel);
            Kit.Click(axisBtn, PickAxis);
            Kit.Tip(axisBtn, () => "What the shelf plots upward: the score index, or one axis in points.");
            _axisBtnHost.Add(axisBtn);
            head.Add(_axisBtnHost);
            _wireBtn = Kit.Button("Wire", () => Shell.OpenWire(i => i.Kind == 1), Kit.BtnKind.Normal);   // Rivals tab: takes the axis picker's place
            head.Add(_wireBtn);
            root.Add(head);

            _panes = new ProductsUi.Panes(new[] { "Shelf", "On sale", "Buyers", "Rivals", "Coming" }, Mathf.Clamp(CompactTab, 0, 4));
            if (area.x >= 720)
            {
                // a landscape phone is short, not narrow: bands and panes share one 44 u row, the pane gets the height
                _panes.Bar.style.marginBottom = 0;
                _panes.Bar.style.marginLeft = t.Gap;
                _panes.Bar.style.flexShrink = 1;
                _panes.Bar.style.minWidth = 0;
                head.Insert(1, _panes.Bar);
            }
            else
            {
                _panes.Bar.style.marginBottom = t.GapS + 2;
                root.Add(_panes.Bar);
            }
            _panes.Host.style.minHeight = 0;
            root.Add(_panes.Host);

            // SHELF: the scatter fills the pane
            var shelfPane = new VisualElement();
            shelfPane.style.flexGrow = 1; shelfPane.style.minHeight = 0;
            BuildShelf(shelfPane, -1, true);
            _panes.Add(shelfPane);

            // ON SALE: the table, rows 44, tap a row to open it in place
            var salePane = Kit.Scroll();
            salePane.style.flexGrow = 1;
            BuildTable(salePane.contentContainer);
            _panes.Add(salePane);

            // BUYERS: two columns
            var buyersPane = Kit.Scroll();
            buyersPane.style.flexGrow = 1;
            var two = HRow(Align.FlexStart);
            var c1 = new VisualElement(); c1.style.flexGrow = 1; c1.style.flexBasis = 0; c1.style.marginRight = t.Gap; c1.style.minWidth = 0;
            var c2 = new VisualElement(); c2.style.flexGrow = 1; c2.style.flexBasis = 0; c2.style.minWidth = 0;
            two.Add(c1); two.Add(c2);
            if (_floor) { two.style.flexDirection = FlexDirection.Column; two.style.alignItems = Align.Stretch; c1.style.marginRight = 0; }
            BuildDemand(c1); BuildPriceBand(c1); BuildOmega(c2); BuildMedians(c2);
            buyersPane.Add(two);
            _panes.Add(buyersPane);

            // RIVALS: cards 300 wide in a horizontal scroll, a [Wire] button opens the Wire sheet
            // vertical page scroll around a horizontal card strip (different axes, LAYOUT §5.4)
            var rivalsPane = Kit.Scroll();
            rivalsPane.style.flexGrow = 1;
            var hs = new ScrollView(ScrollViewMode.Horizontal);
            hs.AddToClassList("df-scroll");
            hs.style.flexShrink = 0;
            hs.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _rivalsHost = new VisualElement();
            _rivalsHost.style.flexDirection = FlexDirection.Row;
            _rivalsHost.style.alignItems = Align.Stretch;
            hs.Add(_rivalsHost);
            rivalsPane.Add(hs);
            // the Wire card exists (RefreshWire fills it) but lives in the shell's Wire sheet on Compact
            _wireCard = new VisualElement();
            _wireCountLabel = Kit.Dim("", Theme.FsTiny);
            _wireBody = new VisualElement();
            _panes.Add(rivalsPane);

            // COMING
            var comingPane = Kit.Scroll();
            comingPane.style.flexGrow = 1;
            BuildComing(comingPane.contentContainer);
            _panes.Add(comingPane);
            HookPanes(i => CompactTab = i);
        }

        /// <summary>Remembers the pane and shows the axis picker only with the shelf.</summary>
        private void HookPanes(Action<int> remember)
        {
            var tabs = _panes.TabsRow;
            if (tabs == null) return;
            for (int i = 0; i < tabs.childCount; i++)
            {
                int idx = i;
                tabs[i].RegisterCallback<ClickEvent>(_ => { remember(_panes.Current); SyncAxisBtn(); });
            }
            SyncAxisBtn();
        }

        private void SyncAxisBtn()
        {
            if (_axisBtnHost != null) _axisBtnHost.style.display = _panes != null && _panes.Current == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_wireBtn != null) _wireBtn.style.display = _frame == Frame.Compact && _panes != null && _panes.Current == 3 ? DisplayStyle.Flex : DisplayStyle.None;
            if (_axisBtnLabel != null) _axisBtnLabel.text = YModes[_yMode] + " ▾";
        }

        /// <summary>Compact: the shelf's y-axis as a short list sheet.</summary>
        private void PickAxis()
        {
            var col = Kit.Col(8);
            VisualElement card = null;
            for (int i = 0; i < YModes.Length; i++)
            {
                int idx = i;
                var b = Kit.Button(i == 0 ? "Score index" : Defs.AxisNames[i - 1] + " points", () =>
                {
                    Shell.CloseModal(card);
                    _yMode = idx;
                    SyncAxisBtn();
                    if (G != null) RefreshShelf((Band)_band, false);
                }, i == _yMode ? Kit.BtnKind.Primary : Kit.BtnKind.Normal);
                col.Add(b);
            }
            card = Shell.OpenSheet("Shelf: plot upward", col, 400, true);
        }

        private void BuildLeft(VisualElement col)
        {
            BuildDemand(col);
            BuildPriceBand(col);
            BuildOmega(col);
            BuildMedians(col);
        }

        private void BuildDemand(VisualElement col)
        {
            // ---- potential buyers
            VisualElement h;
            var demand = Section("Potential buyers", DemandTip, out h);
            var big = HRow(Align.FlexEnd);
            big.style.marginTop = 8;
            _demandNum = Kit.Display("0", Theme.FsTitle + 4, Theme.Text, true);
            big.Add(_demandNum);
            var per = Kit.Dim("a week", Theme.FsSmall);
            per.style.marginLeft = 8; per.style.marginBottom = 7;
            big.Add(per);
            big.Add(Kit.Spacer());
            _demandSeason = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            _demandSeason.style.marginBottom = 8;
            big.Add(_demandSeason);
            Kit.Tip(big, DemandTip);
            demand.Add(big);
            _demandChart = new MarketDemandChart();
            _demandChart.style.height = 66; _demandChart.style.marginTop = 10;
            _demandChart.HoverChanged = DemandHover;
            demand.Add(_demandChart);
            _demandReadout = Kit.Dim("", Theme.FsTiny);
            _demandReadout.style.marginTop = 6;
            demand.Add(_demandReadout);
            _demandYear = Kit.Text("", Theme.FsSmall, Theme.TextDim);
            _demandYear.style.marginTop = 8;
            Kit.Tip(_demandYear, () => G == null ? "" : "Same week next year. Handset adoption keeps climbing until about " + (int)Defs.HandsetYMid + ", and the band's slice of buyers drifts slowly. Season and shocks are not part of this comparison.");
            demand.Add(_demandYear);
            col.Add(demand);
        }

        private void BuildPriceBand(VisualElement col)
        {
            // ---- price band
            VisualElement h;
            var price = Section("Price band", () => G == null ? "" : "Every product is listed in the band its price falls in, and also in the neighbouring band with a −1.2 appeal handicap. Band edges and the reference price inflate 2% a year.", out h);
            _priceRange = Kit.Display("", Theme.FsBig + 4, Theme.Text, true);
            _priceRange.style.marginTop = 8;
            price.Add(_priceRange);
            _ruler = new MarketPriceRuler();
            _ruler.style.height = 34; _ruler.style.marginTop = 4;
            Kit.Tip(_ruler, () => "Amber: the band. White mark: the reference price. Dots: every product on this shelf at its current price.");
            price.Add(_ruler);
            _priceBody = new VisualElement();
            _priceBody.style.marginTop = 10;
            price.Add(_priceBody);
            col.Add(price);
        }

        private void BuildOmega(VisualElement col)
        {
            // ---- what buyers weigh
            VisualElement h;
            var omega = Section("What buyers weigh", () => "The segment's ideal weights: how much each axis counts toward a product's score index here. They sum to 100% and drift over the years. The thin mark on each bar is where the weight is heading.", out h);
            _omegaBody = new VisualElement();
            _omegaBody.style.marginTop = 10;
            omega.Add(_omegaBody);
            col.Add(omega);
        }

        private void BuildMedians(VisualElement col)
        {
            // ---- medians
            VisualElement h;
            var med = Section("Shelf medians", () => "Every product is scored against these medians: an axis at the median scores 1.0 on that axis, double the median caps at 2.0. They are the medians of launches in this band over the last 52 weeks. Until 3 launches count, a formula stands in (the fallback), which grows each axis a fixed % a year.", out h);
            _medChipHost = new VisualElement();
            h.Add(_medChipHost);
            _medBody = new VisualElement();
            _medBody.style.marginTop = 10;
            med.Add(_medBody);
            col.Add(med);
        }

        private void BuildCentre(VisualElement col)
        {
            BuildShelf(col, 452, false);
            BuildTable(col);
        }

        /// <summary>The shelf scatter. height &lt; 0: the card and the chart fill the parent (Compact pane).</summary>
        private void BuildShelf(VisualElement col, float height, bool compact)
        {
            // ---- the shelf
            VisualElement h;
            var shelf = Section("The shelf", () => "Every handset on sale in this band, by price and score. Up and to the left is better value. Products above the dashed median value line give more score per dollar than the band's median, which lifts their value term (V) in the rating.", out h);
            shelf.style.flexShrink = 0;
            if (height < 0) { shelf.style.flexGrow = 1; shelf.style.flexShrink = 1; shelf.style.minHeight = 0; shelf.style.marginBottom = 0; }
            if (_floor) { h.style.display = DisplayStyle.None; Kit.Pad(shelf, 6); }   // floor size: the chart takes the whole card
            _shelfSub = Kit.Dim("", Theme.FsSmall);
            _shelfSub.style.marginLeft = 12;
            h.Insert(1, _shelfSub);
            _yTabsHost = new VisualElement();
            if (!compact)
            {
                h.Add(_yTabsHost);
                _yTabsHost.Add(Kit.Tabs(YModes, _yMode, i => { _yMode = i; if (G != null) RefreshShelf((Band)_band, false); }));
            }
            if (!Layout.Wide) { h.style.flexWrap = Wrap.Wrap; }

            var host = new VisualElement();
            if (height < 0) { host.style.flexGrow = 1; host.style.minHeight = _floor ? 100 : 140; host.style.marginTop = _floor ? 0 : 6; }
            else { host.style.height = height; host.style.marginTop = 10; }
            _shelf = new MarketShelfChart();
            _shelf.Sparse = !Layout.Wide;
            _shelf.style.position = Position.Absolute;
            _shelf.style.left = 0; _shelf.style.right = 0; _shelf.style.top = 0; _shelf.style.bottom = 0;
            _shelf.HoverChanged = ShelfHover;
            _shelf.Clicked = ShelfClick;
            if (Layout.Touch) _shelf.Tapped = ShelfTap;
            host.Add(_shelf);
            _shelfEmpty = new VisualElement();
            _shelfEmpty.style.position = Position.Absolute;
            _shelfEmpty.style.left = 0; _shelfEmpty.style.right = 0; _shelfEmpty.style.top = 0; _shelfEmpty.style.bottom = 0;
            _shelfEmpty.style.alignItems = Align.Center; _shelfEmpty.style.justifyContent = Justify.Center;
            _shelfEmpty.pickingMode = PickingMode.Ignore;
            host.Add(_shelfEmpty);
            _shelfTip = new VisualElement();
            _shelfTip.AddToClassList("df-tip");
            _shelfTip.name = "shelf-callout";
            _shelfTip.style.width = Layout.Touch ? 260 : 286;
            _shelfTip.pickingMode = Layout.Touch ? PickingMode.Position : PickingMode.Ignore;
            _shelfTip.style.display = DisplayStyle.None;
            host.Add(_shelfTip);
            shelf.Add(host);

            _legend = HRow();
            _legend.style.marginTop = compact ? 6 : 10;
            if (_floor) { }   // the floor drops the legend (the dots carry their names; a tap names the maker)
            else if (compact)
            {
                // one line that scrolls sideways
                var ls = new ScrollView(ScrollViewMode.Horizontal);
                ls.AddToClassList("df-scroll");
                ls.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
                ls.style.flexShrink = 0;
                ls.Add(_legend);
                shelf.Add(ls);
            }
            else
            {
                _legend.style.flexWrap = Wrap.Wrap;
                shelf.Add(_legend);
            }
            col.Add(shelf);
        }

        private void BuildTable(VisualElement col)
        {
            // ---- the table
            VisualElement h;
            var table = Section("On sale", () => Layout.Touch ? "Tap a column title to sort. Tap a row to see its appeal, awareness and weeks on sale." : "Click a column title to sort. Hover a row to find its dot on the shelf.", out h);
            table.style.flexShrink = 0;
            _tableTitle = (Label)h[0];
            if (_frame == Frame.Compact) h.style.display = DisplayStyle.None;   // the tabs above already say it: one more row fits
            _tableHead = HRow();
            _tableHead.style.marginTop = _frame == Frame.Compact ? 0 : 10;
            _tableHead.style.paddingLeft = 12; _tableHead.style.paddingRight = 12; _tableHead.style.paddingBottom = Layout.Wide ? 6 : 0;
            _tableHead.style.borderBottomWidth = 1; _tableHead.style.borderBottomColor = Theme.Hairline;
            table.Add(_tableHead);
            _tableRows = new VisualElement();
            table.Add(_tableRows);
            col.Add(table);
        }

        // ================================================================ lifecycle

        public override void OnShow()
        {
            _animate = true;
            _band = -1;   // rebuild the tabs: another screen may have picked the band
            // elements removed while hovered get no PointerLeave: clear any hover left over
            if (_shelf != null) { _shelf.HoverId = -1; _shelf.HighlightId = -1; }
            if (_shelfTip != null) _shelfTip.style.display = DisplayStyle.None;
            _hoverRow = -1;
            if (_rightTabsHost != null) ShowRightTab(RightTab, false);
        }

        public override void Refresh()
        {
            if (G == null) return;
            if (!ReferenceEquals(G, _lastGame))
            {
                _lastGame = G;
                _lastNorm.Clear(); _lastPrice.Clear(); _dots.Clear();
                _shownDemand = -1; _wireSeen = -1; _animate = true;
            }
            if (_band != Session.MarketBand)
            {
                _band = Mathf.Clamp(Session.MarketBand, 0, 2);
                _animate = true;
                _tabsHost.Clear();
                var bandTabs = Kit.Tabs(_floor ? new[] { "V", "M", "F" } : Defs.BandNames, _band, i => { Session.MarketBand = i; Refresh(); });
                if (_floor)
                {
                    bandTabs.Query<Label>(null, "df-tab").ForEach(t => { t.style.minWidth = Theme.T.MinTarget; t.style.unityTextAlign = TextAnchor.MiddleCenter; });
                    Kit.Tip(bandTabs, () => "V Value · M Mainstream · F Flagship");
                }
                _tabsHost.Add(bandTabs);
            }
            var band = (Band)_band;
            _subtitle.text = "Handsets · " + Defs.BandNames[_band] + " · " + G.DateLabel;
            _onShelf = ShelfProducts(band);

            RefreshDemand(band);
            RefreshPrice(band);
            RefreshOmega(band);
            RefreshMedians(band);
            RefreshShelf(band, _animate);
            RefreshTable(band);
            if (_frame == Frame.Compact && _panes != null) _panes.Rename(1, "On sale " + _onShelf.Count);
            RefreshComing(band);
            RefreshRivals(band);
            RefreshWire();
            _animate = false;
        }

        private List<Product> ShelfProducts(Band band)
        {
            var list = new List<Product>();
            foreach (var p in G.S.Products)
                if (G.OnSale(p) && p.Band == (int)band && p.LaunchWeek <= G.S.Week && p.Review != null) list.Add(p);
            return list;
        }

        // ================================================================ left: demand

        private string DemandTip()
        {
            if (G == null) return "";
            var band = (Band)_band;
            double fy = G.FracYear;
            double adopt = Market.Adopt(fy), mix = Market.Mix(band, fy), season = Market.Season(G.WeekOfYear);
            return "People shopping for a " + Defs.BandNames[_band] + " handset this week:\n"
                + Defs.HandsetD0.ToString("N0") + " base × adoption " + adopt.ToString("0.00") + " × " + Defs.BandNames[_band] + " slice " + (mix * 100).ToString("0") + "% × season " + season.ToString("0.00")
                + " = " + Market.Demand(band, G.S.Week).ToString("N0") + ".\n"
                + "Not all of them buy: they compare every product here against buying nothing. No market shocks are running.";
        }

        private void RefreshDemand(Band band)
        {
            int w = G.S.Week;
            double d = Market.Demand(band, w);
            if (_shownDemand < 0 || _animate) Tween.Count(_demandNum, _animate ? 0 : _shownDemand, d, v => v.ToString("N0"), _demandNum);
            else if (Math.Abs(d - _shownDemand) > 0.5) Tween.Count(_demandNum, _shownDemand, d, v => v.ToString("N0"), _demandNum);
            _shownDemand = d;

            double s = Market.Season(G.WeekOfYear);
            _demandSeason.text = s > 1 ? "HOLIDAY ×1.35" : s < 1 ? "NEW-YEAR LULL ×0.85" : "NORMAL SEASON";
            _demandSeason.style.color = s > 1 ? Theme.Warn : s < 1 ? Theme.Blue : Theme.TextFaint;

            var vals = new List<float>();
            for (int i = 0; i < 52; i++) vals.Add((float)Market.Demand(band, w + i));
            _demandChart.Set(vals, w);
            if (_animate) _demandChart.Animate();
            DemandHover(-1);

            double d52 = Market.Demand(band, w + 52);
            double ch = d > 0 ? d52 / d - 1 : 0;
            _demandYear.text = "A year from now: " + d52.ToString("N0") + " a week (" + Pct(ch, true) + ")";
            _demandYear.style.color = ch >= 0 ? Theme.Teal : Theme.Red;
        }

        private void DemandHover(int i)
        {
            if (G == null || _demandChart.Values.Count == 0) return;
            if (i < 0)
            {
                int peakI = 0;
                for (int k = 1; k < _demandChart.Values.Count; k++) if (_demandChart.Values[k] > _demandChart.Values[peakI]) peakI = k;
                _demandReadout.text = "NEXT 52 WEEKS · PEAK " + _demandChart.Values[peakI].ToString("N0") + " IN " + Game.DateString(G.S.Week + peakI).ToUpperInvariant();
                _demandReadout.style.color = Theme.TextFaint;
                return;
            }
            int wk = G.S.Week + i;
            double s = Market.Season(Market.WeekOfYear(wk));
            _demandReadout.text = Game.DateString(wk).ToUpperInvariant() + " · " + _demandChart.Values[i].ToString("N0") + " BUYERS" + (s > 1 ? " · HOLIDAY ×1.35" : s < 1 ? " · LULL ×0.85" : "") + (i == 0 ? " · THIS WEEK" : " · IN " + i + " WK");
            _demandReadout.style.color = Theme.Text;
        }

        // ================================================================ left: price band

        private void RefreshPrice(Band band)
        {
            int y = G.Year;
            double lo = Market.Lo(band, y), hi = Market.Hi(band, y), rf = Market.Ref(band, y);
            bool open = double.IsInfinity(hi);
            _priceRange.text = band == Band.Value ? "Up to " + Game.Money(Math.Floor(hi))
                : open ? Game.Money(Math.Ceiling(lo)) + " and up"
                : Game.Money(Math.Ceiling(lo)) + " – " + Game.Money(Math.Floor(hi));

            _ruler.Min = band == Band.Value ? 0 : (float)(lo * 0.75);
            _ruler.Max = open ? (float)(rf * 2.2) : (float)(hi * 1.18);
            _ruler.Lo = band == Band.Value ? _ruler.Min : (float)lo;
            _ruler.Hi = open ? float.NaN : (float)hi;
            _ruler.Ref = (float)rf;
            _ruler.Ticks.Clear();
            foreach (var p in _onShelf)
            {
                _ruler.Ticks.Add(new KeyValuePair<float, Color>((float)p.Price, OwnerColor(p.Owner)));
                _ruler.Max = Mathf.Max(_ruler.Max, (float)p.Price * 1.05f);
                _ruler.Min = Mathf.Min(_ruler.Min, (float)p.Price * 0.95f);
            }
            if (_animate) Tween.To(0.6f, k => { _ruler.Reveal = k; _ruler.Redraw(); }, Tween.OutCubic, null, 0.1f, _ruler);
            else _ruler.Redraw();

            _priceBody.Clear();
            double e = Defs.Segments[(int)band].Elasticity;
            double pen20 = e * Math.Log(1.2);
            PriceLine("Reference price", Game.Money(rf), Theme.Text, () => "A product priced at the reference takes no price penalty. Above it, buyers mark it down; below it, they mark it up. A median product at this price has a neutral value term (V = 0).");
            PriceLine("Price pull", e.ToString("0.0"), Theme.Text, () => "How hard " + Defs.BandNames[_band] + " buyers react to price: appeal falls by " + e.ToString("0.0") + " × ln(price ÷ reference). 20% over the reference costs " + pen20.ToString("0.00") + " appeal, about the same as " + (pen20 / 0.9).ToString("0.0") + " rating points. Value buyers react hardest, Flagship buyers least.");
            var prices = new List<double>();
            foreach (var p in _onShelf) prices.Add(p.Price);
            int n = prices.Count;
            PriceLine("Shelf median price", n > 0 ? Game.Money(Market.Median(prices)) : "none on sale", n > 0 ? Theme.Text : Theme.TextFaint,
                () => n == 0 ? "Nothing is on sale in this band yet." : "The middle price of the " + n + " product" + (n == 1 ? "" : "s") + " on this shelf right now.");
        }

        private void PriceLine(string label, string value, Color c, Func<string> tip)
        {
            var r = HRow();
            r.style.marginTop = _priceBody.childCount == 0 ? 0 : 6;
            var l = Kit.Text(label, Theme.FsSmall, Theme.TextDim);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            r.Add(l);
            r.Add(Kit.Spacer());
            r.Add(Kit.Display(value, Theme.Fs, c, true));
            Kit.Tip(r, tip);
            _priceBody.Add(r);
        }

        // ================================================================ left: what buyers weigh

        private void RefreshOmega(Band band)
        {
            _omegaBody.Clear();
            double fy = G.FracYear;
            var now = Market.Omega(band, fy);
            var next = Market.Omega(band, fy + 1);
            int key = fy < 2010 ? 2010 : fy < 2020 ? 2020 : -1;
            var target = key > 0 ? Market.Omega(band, key) : now;

            int bigK = -1; double bigD = 0;
            for (int k = 0; k < 5; k++)
            {
                double dk = target[k] - now[k];
                if (Math.Abs(dk) > Math.Abs(bigD) + 1e-9) { bigD = dk; bigK = k; }
                var row = HRow();
                row.style.marginTop = k == 0 ? 0 : 9;
                var name = Kit.Caps(Defs.AxisNames[k], Theme.Axis[k]);
                name.style.width = 86; name.style.whiteSpace = WhiteSpace.NoWrap; name.style.flexShrink = 0;
                row.Add(name);
                var bar = new Kit.Bar(Theme.Axis[k], 8);
                bar.style.flexGrow = 1;
                if (key > 0) bar.SetMarker((float)(target[k] / 0.4));
                float v = (float)(now[k] / 0.4);
                if (_animate) { int kk = k; bar.SetValue(0); Tween.To(0.6f, t => bar.SetValue(v * t), Tween.OutCubic, null, 0.05f * kk, bar); }
                else bar.SetValue(v);
                row.Add(bar);
                var pct = Kit.Display((now[k] * 100).ToString("0") + "%", Theme.FsSmall, Theme.Text, true);
                pct.style.width = 44; pct.style.whiteSpace = WhiteSpace.NoWrap; pct.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(pct);
                double pts = (target[k] - now[k]) * 100;
                var trend = Kit.Display(key < 0 || Math.Abs(pts) < 0.5 ? "steady" : Kit.Signed(pts, "0") + " by " + key, Theme.FsTiny, key < 0 || Math.Abs(pts) < 0.5 ? Theme.TextFaint : pts > 0 ? Theme.Teal : Theme.Red);
                trend.style.width = 84; trend.style.whiteSpace = WhiteSpace.NoWrap; trend.style.unityTextAlign = TextAnchor.MiddleRight;
                row.Add(trend);
                int kx = k;
                Kit.Tip(row, () => Defs.AxisNames[kx] + " counts for " + (now[kx] * 100).ToString("0.0") + "% of the score index here today, "
                    + (next[kx] * 100).ToString("0.0") + "% a year from now"
                    + (key > 0 ? " and " + (target[kx] * 100).ToString("0") + "% in " + key + "." : ".")
                    + " A device strong where the weight is rising scores better every year it stays on sale.");
                _omegaBody.Add(row);
            }
            string headline = key < 0 || bigK < 0 || Math.Abs(bigD) < 0.005
                ? "Buyers' priorities are settled: no more shifts are expected."
                : Defs.AxisNames[bigK] + " weight " + Kit.Signed(bigD * 100, "0") + " points by " + key + ".";
            var hl = Kit.Text(headline, Theme.FsSmall, Theme.TextDim);
            hl.style.marginTop = 12;
            _omegaBody.Add(hl);
        }

        // ================================================================ left: medians

        /// <summary>Launches counting toward the band's live medians (§7.2).</summary>
        private int CountedLaunches(Band b) { return G.CountedLaunches(b); }

        private void RefreshMedians(Band band)
        {
            _medBody.Clear();
            _medChipHost.Clear();
            var med = G.Medians(band);
            int counted = CountedLaunches(band);
            bool live = counted >= 3;
            var chip = Kit.Chip(live ? "LIVE · " + counted + " LAUNCHES" : "FALLBACK · " + counted + " OF 3", live ? Theme.Teal : Theme.TextDim);
            Kit.Tip(chip, () => live
                ? counted + " launches in this band over the last 52 weeks set these medians."
                : "Only " + counted + " launch" + (counted == 1 ? "" : "es") + " in this band in the last 52 weeks count (products that were already on sale when the game began do not). At 3, the medians switch from the formula to real launches.");
            _medChipHost.Add(chip);

            // the player's newest product on this shelf, for comparison
            Product mine = null;
            foreach (var p in _onShelf) if (p.Owner < 0 && (mine == null || p.LaunchWeek > mine.LaunchWeek)) mine = p;

            // column titles
            var heads = HRow();
            heads.style.marginBottom = 8;
            heads.Add(Fixed(86));
            heads.Add(ColCap("Median", 52));
            heads.Add(ColCap(live ? "Formula" : "Growth", 62));
            if (mine != null) { var yc = ColCap("Your " + mine.Name, 0); yc.style.flexGrow = 1; yc.style.unityTextAlign = TextAnchor.MiddleRight; yc.style.color = OwnerColor(-1); heads.Add(yc); }
            _medBody.Add(heads);

            double fy = G.FracYear;
            for (int k = 0; k < 5; k++)
            {
                double fb = Market.FallbackMedian(band, k, fy);
                var row = HRow();
                row.style.marginTop = k == 0 ? 0 : 8;
                var name = Kit.Caps(Defs.AxisNames[k], Theme.Axis[k]);
                name.style.width = 86; name.style.whiteSpace = WhiteSpace.NoWrap; name.style.flexShrink = 0;
                row.Add(name);
                var val = Kit.Display(med[k].ToString("0.0"), Theme.Fs, Theme.Text, true);
                val.style.width = 52; val.style.flexShrink = 0; val.style.whiteSpace = WhiteSpace.NoWrap;
                row.Add(val);
                string fText = live ? fb.ToString("0.0") + " " + Pct(med[k] / fb - 1, true) : "+" + ((Defs.AxisGrowth[k] - 1) * 100).ToString("0") + "%/yr";
                var fcol = Kit.Display(fText, Theme.FsTiny, Theme.TextFaint);
                fcol.style.width = 62; fcol.style.flexShrink = 0; fcol.style.whiteSpace = WhiteSpace.NoWrap;
                row.Add(fcol);
                if (mine != null)
                {
                    double ratio = med[k] > 0 ? mine.Axis[k] / med[k] : 1;
                    var bar = new Kit.Bar(OwnerColor(-1), 6);
                    bar.style.flexGrow = 1; bar.style.marginLeft = 6;
                    bar.SetMarker(0.5f);
                    float v = (float)Math.Min(1, ratio / 2);
                    if (_animate) { int kk = k; bar.SetValue(0); Tween.To(0.6f, t => bar.SetValue(v * t), Tween.OutCubic, null, 0.05f * kk, bar); }
                    else bar.SetValue(v);
                    row.Add(bar);
                    var you = Kit.Display(mine.Axis[k].ToString("0.0"), Theme.FsSmall, ratio >= 1 ? Theme.Teal : Theme.Red);
                    you.style.width = 44; you.style.flexShrink = 0; you.style.unityTextAlign = TextAnchor.MiddleRight;
                    row.Add(you);
                }
                int kx = k;
                double mk = med[k];
                Kit.Tip(row, () =>
                {
                    string t = "Median " + Defs.AxisNames[kx] + " in " + Defs.BandNames[_band] + ": " + mk.ToString("0.0") + " points. "
                        + (live ? "The formula alone would say " + fb.ToString("0.0") + "." : "From the formula: start-of-game median × " + Defs.AxisGrowth[kx].ToString("0.00") + " a year.");
                    if (mine != null)
                    {
                        double r = mk > 0 ? mine.Axis[kx] / mk : 1;
                        t += "\nYour " + mine.Name + " has " + mine.Axis[kx].ToString("0.0") + " (" + (r * 100).ToString("0") + "% of the median)." + (r < 1 ? " Below the median, the shortfall also counts against it as a dealbreaker (F)." : "");
                    }
                    return t;
                });
                _medBody.Add(row);
            }

            // median value
            double vm = G.ValueMedian(band);
            double priceFor100 = vm > 0 ? 1.0 / vm : 0;
            var vrow = HRow();
            vrow.style.marginTop = 14; vrow.style.paddingTop = 10;
            vrow.style.borderTopWidth = 1; vrow.style.borderTopColor = Theme.Hairline;
            vrow.Add(Kit.Caps("Median value"));
            vrow.Add(Kit.Spacer());
            vrow.Add(Kit.Display("score 100 for " + Game.Money(priceFor100), Theme.Fs, Theme.Text, true));
            Kit.Tip(vrow, () => "The median score per dollar in this band" + (live ? ", from the last 52 weeks of launches" : ": a median product at the reference price") + ". A product with a score index of 100 priced at " + Game.Money(priceFor100) + " is exactly median value (V = 0). It is the dashed line on the shelf: more score for the money means a better value term, up to +2 rating.");
            _medBody.Add(vrow);
        }

        // ================================================================ centre: the shelf

        private void RefreshShelf(Band band, bool animate)
        {
            int y = G.Year;
            double lo = Market.Lo(band, y), hiB = Market.Hi(band, y), rf = Market.Ref(band, y);
            double hiF = double.IsInfinity(hiB) ? 2 * Market.Ref(Band.Flagship, y) : hiB;
            int mode = _yMode;

            float xmin = band == Band.Value ? (float)(rf * 0.35) : (float)(lo * 0.82);
            float xmax = (float)(hiF * 1.08);
            float ymin, ymax;
            double[] med = mode > 0 ? G.Medians(band) : null;
            if (mode == 0) { ymin = 50; ymax = 150; }
            else { ymin = (float)(med[mode - 1] * 0.4); ymax = (float)(med[mode - 1] * 1.7); }
            foreach (var p in _onShelf)
            {
                float yv = YOf(p, mode);
                xmin = Mathf.Min(xmin, (float)p.Price * 0.9f); xmax = Mathf.Max(xmax, (float)p.Price * 1.08f);
                ymin = Mathf.Min(ymin, yv * 0.88f); ymax = Mathf.Max(ymax, yv * 1.1f);
            }
            _shelf.XMin = Mathf.Max(0, xmin); _shelf.XMax = xmax;
            _shelf.YMin = Mathf.Max(0, ymin); _shelf.YMax = ymax;
            _shelf.BandLo = band == Band.Value ? float.NaN : (float)lo;
            _shelf.BandHi = double.IsInfinity(hiB) ? float.NaN : (float)hiB;
            _shelf.RefPrice = (float)rf;
            _shelf.Slope = mode == 0 ? (float?)(float)(G.ValueMedian(band) * 100) : null;
            _shelf.HLine = mode > 0 ? (float?)(float)med[mode - 1] : null;
            _shelf.HLineLabel = mode > 0 ? "MEDIAN " + Defs.AxisNames[mode - 1] : "";
            _shelf.YTitle = mode == 0 ? "SCORE INDEX AT LAUNCH" : Defs.AxisNames[mode - 1] + " POINTS";

            bool changed = animate;
            _shelfTip.userData = null;
            _shelf.Dots.Clear();
            var seen = new HashSet<int>();
            foreach (var p in _onShelf)
            {
                seen.Add(p.Id);
                MarketShelfChart.Dot d;
                if (!_dots.TryGetValue(p.Id, out d)) { d = new MarketShelfChart.Dot { Id = p.Id }; _dots[p.Id] = d; }
                d.X = (float)p.Price; d.Y = YOf(p, mode);
                d.C = OwnerColor(p.Owner);
                d.Player = p.Owner < 0;
                d.Name = p.Name;
                Vector2 from;
                d.HasFrom = _lastNorm.TryGetValue(p.Id, out from);
                d.From = from;
                double lastP;
                d.Trail = d.HasFrom && _lastMode == mode && _lastPrice.TryGetValue(p.Id, out lastP) && Math.Abs(lastP - p.Price) > 0.5;
                _shelf.Dots.Add(d);
            }
            // order the dots so later launches draw over earlier ones
            _shelf.Dots.Sort((a, b) => a.Id.CompareTo(b.Id));
            foreach (var d in _shelf.Dots)
            {
                var target = _shelf.Norm(d.X, d.Y);
                if (!d.HasFrom || (d.From - target).sqrMagnitude > 1e-6f) changed = true;
            }
            var stale = new List<int>();
            foreach (var id in _dots.Keys) if (!seen.Contains(id)) stale.Add(id);
            foreach (var id in stale) _dots.Remove(id);
            if (_lastMode != mode && _lastMode >= 0) changed = true;

            _shelf.Commit(changed);
            _lastNorm.Clear();
            foreach (var d in _shelf.Dots) _lastNorm[d.Id] = _shelf.Norm(d.X, d.Y);
            foreach (var p in _onShelf) _lastPrice[p.Id] = p.Price;
            _lastMode = mode;
            if (_shelf.HoverId >= 0 && !seen.Contains(_shelf.HoverId)) { _shelf.HoverId = -1; _shelfTip.style.display = DisplayStyle.None; }

            // sub-title, empty state, legend
            _shelfSub.text = _onShelf.Count == 1 ? "1 product on sale" : _onShelf.Count + " products on sale";
            _shelfEmpty.Clear();
            if (_onShelf.Count == 0)
            {
                var c = Kit.Col(4);
                c.style.alignItems = Align.Center;
                var t1 = Kit.Strong("Nothing on this shelf yet", Theme.Fs, Theme.TextDim);
                t1.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(t1);
                var t2 = Kit.Dim("The first product launched in " + Defs.BandNames[_band] + " meets no competition here, only buyers who may buy nothing.", Theme.FsSmall);
                t2.style.unityTextAlign = TextAnchor.MiddleCenter; t2.style.maxWidth = 420; t2.style.marginTop = 6;
                c.Add(t2);
                _shelfEmpty.Add(c);
            }

            _legend.Clear();
            AddLegend(-1);
            for (int i = 0; i < Defs.Rivals.Length; i++) AddLegend(i);
            var line = HRow();
            line.style.marginLeft = 22;
            var dash = new VisualElement();
            dash.style.width = 22; dash.style.height = 0; dash.style.borderTopWidth = 2; dash.style.borderTopColor = new Color(1, 1, 1, 0.5f);
            line.Add(dash);
            var lt = Kit.Dim(mode == 0 ? (Layout.Compact ? "median value" : "median value: above it, more score per dollar") : "median " + Defs.AxisNames[mode - 1] + " in this band", Theme.FsTiny);
            lt.style.marginLeft = 6;
            line.Add(lt);
            _legend.Add(line);
        }

        private void AddLegend(int owner)
        {
            int n = 0; double share = 0;
            foreach (var p in _onShelf) if (p.Owner == owner) { n++; share += p.LastShare; }
            var r = HRow();
            r.style.marginRight = 18;
            r.Add(Kit.Dot(OwnerColor(owner), 9));
            var name = Kit.Display(OwnerName(owner), Theme.FsTiny, n > 0 ? Theme.Text : Theme.TextFaint);
            name.style.marginLeft = 6;
            r.Add(name);
            var cnt = Kit.Display(n > 0 ? n + " · " + (share * 100).ToString("0") + "%" : "none", Theme.FsTiny, Theme.TextFaint);
            cnt.style.marginLeft = 5;   // labels drop leading spaces
            r.Add(cnt);
            int nn = n; double sh = share;
            Kit.Tip(r, () => OwnerName(owner) + ": " + (nn == 0 ? "nothing on sale in this band." : nn + " product" + (nn == 1 ? "" : "s") + " on this shelf, " + (sh * 100).ToString("0") + "% of the units sold in it last week."));
            _legend.Add(r);
        }

        private static float YOf(Product p, int mode)
        {
            return mode == 0 ? (float)(p.Review.Qx * 100) : (float)p.Axis[mode - 1];
        }

        private void ShelfHover(int id, Vector2 at)
        {
            SetHoverRow(id);
            if (id < 0 || G == null) { _shelfTip.style.display = DisplayStyle.None; return; }
            var p = G.ProductById(id);
            if (p == null) { _shelfTip.style.display = DisplayStyle.None; return; }
            if (_shelfTip.userData as Product != p || _shelfTip.childCount == 0) FillProductTip(_shelfTip, p);
            _shelfTip.userData = p;
            _shelfTip.style.display = DisplayStyle.Flex;
            var host = _shelfTip.parent;
            float w = host != null ? host.resolvedStyle.width : 800, h = host != null ? host.resolvedStyle.height : 450;
            float left = at.x + 22;
            if (left + 296 > w) left = at.x - 22 - 290;
            float top = Mathf.Clamp(at.y - 40, 4, Mathf.Max(4, h - 250));
            _shelfTip.style.left = left; _shelfTip.style.top = top;
        }

        /// <summary>Touch: a tap on the shelf opens a callout for the dot (or the cluster of dots) under the finger.</summary>
        private void ShelfTap(List<int> ids, Vector2 at)
        {
            if (G == null || ids == null || ids.Count == 0) { _shelfTip.style.display = DisplayStyle.None; SetHoverRow(-1); _shelf.HighlightId = -1; _shelf.Redraw(); return; }
            Sfx.Click();
            var p = G.ProductById(ids[0]);
            if (p == null) { _shelfTip.style.display = DisplayStyle.None; return; }
            SetHoverRow(p.Id);
            _shelf.HighlightId = p.Id; _shelf.Redraw();   // show which dot the callout is about
            _shelfTip.Clear();
            if (ids.Count == 1)
            {
                // the short form (LAYOUT §4.4): name and maker, one line of figures
                var head = HRow();
                head.Add(Kit.Dot(OwnerColor(p.Owner), 10));
                var nm0 = Kit.Display(p.Name, Theme.Fs, OwnerColor(p.Owner), true);
                nm0.style.marginLeft = 8;
                head.Add(nm0);
                head.Add(Kit.Spacer());
                head.Add(Kit.Display(OwnerName(p.Owner), Theme.FsTiny, Theme.TextDim));
                _shelfTip.Add(head);
                var line = Kit.Text(Game.Money(p.Price) + " · review " + p.Review.R.ToString("0.0") + " · appeal " + p.Reff.ToString("0.0") + "\n" + LastUnits(p).ToString("N0") + " a week · " + (p.LastShare * 100).ToString("0.0") + "% share", Theme.FsSmall, Theme.Text);
                line.style.marginTop = 4;
                _shelfTip.Add(line);
            }
            else
            {
                _shelfTip.Add(Kit.Caps(ids.Count + " products here"));
                foreach (var id in ids)
                {
                    var q = G.ProductById(id);
                    if (q == null) continue;
                    var r = HRow();
                    r.style.marginTop = 6;
                    r.Add(Kit.Dot(OwnerColor(q.Owner), 9));
                    var nm = Kit.Display(q.Name, Theme.FsSmall, OwnerColor(q.Owner), true);
                    nm.style.marginLeft = 6;
                    r.Add(nm);
                    r.Add(Kit.Spacer());
                    r.Add(Kit.Display(Game.Money(q.Price) + " · " + q.Review.R.ToString("0.0") + " · " + LastUnits(q).ToString("N0") + "/wk", Theme.FsTiny, Theme.TextDim));
                    _shelfTip.Add(r);
                }
            }
            // the player's own products: an [Open] button (the callout itself is not a link on touch)
            var mine = new List<int>();
            foreach (var id in ids) { var q = G.ProductById(id); if (q != null && q.Owner < 0) mine.Add(id); }
            if (mine.Count > 0 && Flows.OpenProduct != null)
            {
                var row = HRow();
                row.style.marginTop = 8;
                row.Add(Kit.Spacer());
                int openId = mine[0];
                row.Add(Kit.Button("Open " + G.ProductById(openId).Name, () => { _shelfTip.style.display = DisplayStyle.None; Flows.OpenProduct(Shell, openId); }, Kit.BtnKind.Normal, true));
                _shelfTip.Add(row);
            }
            _shelfTip.userData = p;
            _shelfTip.style.display = DisplayStyle.Flex;
            PlaceCallout(at);
            Tween.FadeIn(_shelfTip, 0.12f);
            // re-place once its real height is known
            _shelfTip.schedule.Execute(() => PlaceCallout(at)).StartingIn(0);
        }

        private void PlaceCallout(Vector2 at)
        {
            var host = _shelfTip.parent;
            float w = host != null ? host.resolvedStyle.width : 600, h = host != null ? host.resolvedStyle.height : 300;
            float tw = 260, th = _shelfTip.resolvedStyle.height;
            if (float.IsNaN(th) || th < 1) th = 120;
            float left = at.x + 22;
            if (left + tw > w) left = at.x - 22 - tw;
            left = Mathf.Clamp(left, 0, Mathf.Max(0, w - tw));
            float top = Mathf.Clamp(at.y - th / 2, 0, Mathf.Max(0, h - th));
            _shelfTip.style.left = left; _shelfTip.style.top = top;
        }

        private void ShelfClick(int id)
        {
            var p = G != null ? G.ProductById(id) : null;
            if (p == null) return;
            if (p.Owner < 0 && Flows.OpenProduct != null) { Sfx.Click(); Flows.OpenProduct(Shell, id); }
        }

        /// <summary>The rich hover card for a product on the shelf.</summary>
        private void FillProductTip(VisualElement tip, Product p)
        {
            tip.Clear();
            var c = OwnerColor(p.Owner);
            var head = HRow();
            head.Add(Kit.Dot(c, 10));
            var nm = Kit.Display(p.Name, Theme.Fs, c, true);
            nm.style.marginLeft = 8;
            head.Add(nm);
            head.Add(Kit.Spacer());
            head.Add(Kit.Display(OwnerName(p.Owner), Theme.FsTiny, Theme.TextDim));
            tip.Add(head);
            int units = LastUnits(p);
            TipLine(tip, "Price", Game.Money(p.Price) + "  (ref " + Game.Money(Market.Ref((Band)p.Band, G.Year)) + ")", Theme.Text);
            TipLine(tip, "Review (at launch)", p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R));
            TipLine(tip, "Shelf appeal (live)", p.Reff.ToString("0.0") + "  " + Kit.Signed(p.Reff - p.Review.R, "0.0"), Theme.RatingColor(p.Reff));
            TipLine(tip, "Awareness", (p.A * 100).ToString("0") + "%", Theme.Text);
            TipLine(tip, "Units last week", units.ToString("N0"), Theme.Text);
            TipLine(tip, "Share of the band", (p.LastShare * 100).ToString("0.0") + "%", Theme.Text);
            TipLine(tip, _yMode == 0 ? "Score index (launch)" : Defs.AxisNames[_yMode - 1], YOf(p, _yMode).ToString("0"), Theme.Text);
            if (p.Bundle > 0) TipLine(tip, "Special edition", "+" + p.Bundle.ToString("0.0") + " appeal, " + p.BundleWeeks + " wk left", Theme.Warn);
            var foot = Kit.Dim(p.Owner < 0 && Flows.OpenProduct != null ? (Layout.Touch ? "Yours: open it below." : "Click to open the product.") : "Shelf appeal re-judges quality, value and must-haves against today's shelf; the review stays as printed.", Theme.FsTiny);
            foot.style.marginTop = 8;
            tip.Add(foot);
        }

        private static void TipLine(VisualElement tip, string label, string value, Color c)
        {
            var r = HRow();
            r.style.marginTop = 5;
            r.Add(Kit.Dim(label, Theme.FsTiny));
            r.Add(Kit.Spacer());
            r.Add(Kit.Display(value, Theme.FsSmall, c, true));
            tip.Add(r);
        }

        // ================================================================ centre: the table

        private sealed class Col
        {
            public string Name; public float W; public bool Right; public string Tip;
            public Func<Product, IComparable> Key;
        }

        private Col[] _cols;

        private Col[] Cols()
        {
            if (_cols != null) return _cols;
            _cols = new[]
            {
                new Col { Name = "Product", W = 168, Tip = "Model name, in its maker's colour.", Key = p => p.Name },
                new Col { Name = "Maker", W = 150, Tip = "Who sells it.", Key = p => OwnerName(p.Owner) },
                new Col { Name = "Price", W = 78, Right = true, Tip = "Shelf price today.", Key = p => p.Price },
                new Col { Name = "Review", W = 70, Right = true, Tip = "The launch review (R), frozen once printed.", Key = p => p.Review.R },
                new Col { Name = "Appeal", W = 70, Right = true, Tip = "Shelf appeal (R eff): the review with quality, value and must-haves re-judged weekly against today's shelf. This is what buyers compare.", Key = p => p.Reff },
                new Col { Name = "Aware", W = 66, Right = true, Tip = "Awareness (A): the share of buyers who know it exists. Only aware buyers consider it.", Key = p => p.A },
                new Col { Name = "Units/wk", W = 86, Right = true, Tip = "Units sold last week, in every band it sells in.", Key = p => LastUnits(p) },
                new Col { Name = "Share", W = 92, Right = true, Tip = "Its share of all units sold in this band last week.", Key = p => p.LastShare },
                new Col { Name = "Weeks", W = 62, Right = true, Tip = "Weeks on sale. Buyers start to prefer newer models after 13 weeks.", Key = p => -p.LaunchWeek },
            };
            return _cols;
        }

        /// <summary>The columns this frame shows: Wide all nine; Regular drops Maker; Compact Product, Price, Review, Units, Share (no Share at the floor).</summary>
        private int[] VisibleCols()
        {
            if (_frame == Frame.Wide) return new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
            if (_frame == Frame.Regular) return new[] { 0, 2, 3, 4, 5, 6, 7, 8 };
            return _floor ? new[] { 0, 2, 3, 6 } : new[] { 0, 2, 3, 6, 7 };
        }

        private float ColW(int i)
        {
            if (_frame != Frame.Compact) return Cols()[i].W;
            switch (i) { case 0: return 150; case 2: return 72; case 3: return 64; case 6: return 88; case 7: return 72; default: return Cols()[i].W; }
        }

        private void RefreshTable(Band band)
        {
            var cols = Cols();
            var vis = VisibleCols();
            bool touch = Layout.Touch;
            _tableTitle.text = ("On sale in " + Defs.BandNames[_band]).ToUpperInvariant();

            _tableHead.Clear();
            foreach (int i in vis)
            {
                int ci = i;
                var c = cols[i];
                var cell = HRow();
                cell.style.width = ColW(i); cell.style.flexShrink = 0;
                if (i == 0 && _frame == Frame.Compact) cell.style.flexGrow = 1;
                cell.style.minHeight = Layout.Wide ? Layout.MinTarget : Theme.T.MinTarget;
                cell.style.justifyContent = c.Right ? Justify.FlexEnd : Justify.FlexStart;
                bool active = _sortCol == i;
                if (active && c.Right) { var a = new MarketSortArrow { Down = _sortDesc }; a.style.marginRight = 5; cell.Add(a); }
                cell.Add(Kit.Caps(c.Name, active ? Theme.Amber : Theme.TextDim));
                if (active && !c.Right) { var a = new MarketSortArrow { Down = _sortDesc }; a.style.marginLeft = 5; cell.Add(a); }
                Kit.Click(cell, () =>
                {
                    if (_sortCol == ci) _sortDesc = !_sortDesc; else { _sortCol = ci; _sortDesc = cols[ci].Right; }
                    if (G != null) RefreshTable((Band)_band);
                });
                Kit.Tip(cell, () => c.Tip);
                _tableHead.Add(cell);
            }
            if (touch && _frame == Frame.Compact) _tableHead.Add(Fixed(20));   // over the rows' › column

            _tableRows.Clear();
            _rows.Clear();
            var list = new List<Product>(_onShelf);
            var key = cols[Mathf.Clamp(_sortCol, 0, cols.Length - 1)].Key;
            list.Sort((a, b) =>
            {
                int r = key(a).CompareTo(key(b));
                if (r == 0) r = a.Id.CompareTo(b.Id);
                return _sortDesc ? -r : r;
            });
            if (list.Count == 0)
            {
                var e = Kit.Dim("No handsets on sale in " + Defs.BandNames[_band] + ".", Theme.FsSmall);
                e.style.marginTop = 12; e.style.marginLeft = 12;
                _tableRows.Add(e);
                return;
            }
            double topUnits = 0.0001;
            foreach (var p in list) topUnits = Math.Max(topUnits, p.LastShare);
            var visSet = new HashSet<int>(vis);
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var wrap = new VisualElement();
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.paddingTop = 7; row.style.paddingBottom = 7;
                if (!Layout.Wide) row.style.minHeight = Theme.T.MinTarget;
                if (p.Owner < 0) { row.style.borderLeftWidth = 3; row.style.borderLeftColor = OwnerColor(-1); }
                var oc = OwnerColor(p.Owner);

                var nameCell = HRow();
                nameCell.style.width = ColW(0); nameCell.style.flexShrink = 0;
                if (_frame == Frame.Compact) { nameCell.style.flexGrow = 1; nameCell.style.flexShrink = 1; nameCell.style.overflow = Overflow.Hidden; }
                nameCell.Add(Kit.Dot(oc, 8));
                var nm = Kit.Display(p.Name, Theme.FsSmall, p.Owner < 0 ? Theme.Text : oc, p.Owner < 0);
                nm.style.marginLeft = 8;
                nameCell.Add(nm);
                if (_frame == Frame.Compact && !_floor)
                {
                    var mk = Kit.Dim(OwnerName(p.Owner), Theme.FsSmall);
                    mk.style.marginLeft = 10; mk.style.whiteSpace = WhiteSpace.NoWrap;
                    nameCell.Add(mk);
                }
                if (p.Bundle > 0) { var se = Kit.Display("SE", Theme.FsTiny, Theme.Warn, true); se.style.marginLeft = 6; nameCell.Add(se); if (!touch) Kit.Tip(se, () => "Special edition: +0.2 appeal while it runs."); }
                if (p.Stage == (int)ProductStage.Clearance) { var cl = Kit.Display("CLR", Theme.FsTiny, Theme.TextDim, true); cl.style.marginLeft = 6; nameCell.Add(cl); if (!touch) Kit.Tip(cl, () => "In clearance: selling off the last stock."); }
                row.Add(nameCell);
                if (visSet.Contains(1)) row.Add(Cell(OwnerName(p.Owner), cols[1], Theme.TextDim, false));
                double rf = Market.Ref((Band)p.Band, G.Year);
                if (visSet.Contains(2))
                {
                    var price = Cell(Game.Money(p.Price), cols[2], Theme.Text, true, ColW(2));
                    if (!touch) Kit.Tip(price, () => Game.Money(p.Price) + " is " + Pct(p.Price / rf - 1, true) + " against the " + Game.Money(rf) + " reference.");
                    row.Add(price);
                }
                if (visSet.Contains(3))
                {
                    var rev = Cell(p.Review.R.ToString("0.0"), cols[3], Theme.RatingColor(p.Review.R), true, ColW(3));
                    if (!touch) Kit.Tip(rev, () => "Reviewed " + p.Review.R.ToString("0.0") + " at launch: quality " + Kit.Signed(p.Review.Q) + ", value " + Kit.Signed(p.Review.V) + ", dealbreakers " + Kit.Signed(p.Review.F) + ", must-haves " + Kit.Signed(p.Review.M) + ", innovation " + Kit.Signed(p.Review.I) + ", context " + Kit.Signed(p.Review.C) + ".");
                    row.Add(rev);
                }
                if (visSet.Contains(4))
                {
                    var app = Cell(p.Reff.ToString("0.0"), cols[4], Theme.RatingColor(p.Reff), true);
                    if (!touch) Kit.Tip(app, () => "Shelf appeal " + p.Reff.ToString("0.0") + " today against a review of " + p.Review.R.ToString("0.0") + " (" + Kit.Signed(p.Reff - p.Review.R, "0.0") + "). It moves as the medians rise, prices change and must-haves arrive.");
                    row.Add(app);
                }
                if (visSet.Contains(5))
                {
                    var aw = Cell((p.A * 100).ToString("0") + "%", cols[5], Theme.Text, true);
                    if (!touch) Kit.Tip(aw, () => (p.A * 100).ToString("0") + "% of buyers know the " + p.Name + ". Marketing, launch events and good reviews raise it; after 26 weeks it fades unless marketed.");
                    row.Add(aw);
                }
                int units = LastUnits(p);
                if (visSet.Contains(6)) row.Add(Cell(units.ToString("N0"), cols[6], Theme.Text, true, ColW(6)));

                if (visSet.Contains(7))
                {
                    var shareCell = HRow();
                    shareCell.style.width = ColW(7); shareCell.style.flexShrink = 0; shareCell.style.justifyContent = Justify.FlexEnd;
                    if (_frame != Frame.Compact)
                    {
                        var sb = new Kit.Bar(oc, 4);
                        sb.style.width = 34; sb.style.marginRight = 8;
                        sb.SetValue((float)(p.LastShare / topUnits));
                        shareCell.Add(sb);
                    }
                    shareCell.Add(Kit.Display((p.LastShare * 100).ToString("0.0") + "%", Theme.FsSmall, Theme.Text));
                    if (!touch) Kit.Tip(shareCell, () => (p.LastShare * 100).ToString("0.0") + "% of the units sold in " + Defs.BandNames[p.Band] + " last week.");
                    row.Add(shareCell);
                }
                int weeks = G.S.Week - p.LaunchWeek;
                if (visSet.Contains(8))
                {
                    var wk = Cell(weeks.ToString(), cols[8], weeks > 13 ? Theme.TextDim : Theme.Text, true);
                    if (!touch) Kit.Tip(wk, () => weeks + " weeks on sale." + (weeks > 13 ? " Buyers already mark it down for age: " + Kit.Signed(-Math.Min(1, (weeks - 13) / 52.0)) + " appeal." : " Still fresh: buyers mark products down for age after 13 weeks."));
                    row.Add(wk);
                }

                int id = p.Id;
                wrap.Add(row);
                if (touch)
                {
                    // touch: a tap opens the row in place (appeal, awareness, weeks, share; Open for your own)
                    if (_frame == Frame.Compact) { var chev = Kit.Display(_expanded == id ? "▾" : "›", Theme.Fs, Theme.TextDim); chev.style.width = 20; chev.style.unityTextAlign = TextAnchor.MiddleRight; row.Add(chev); }
                    Kit.Click(row, () =>
                    {
                        _expanded = _expanded == id ? -1 : id;
                        _shelf.HighlightId = _expanded; _shelf.Redraw();
                        if (G != null) RefreshTable((Band)_band);
                    });
                    if (_expanded == id) wrap.Add(RowDetail(p, rf, weeks));
                }
                else
                {
                    row.RegisterCallback<PointerEnterEvent>(_ => { _shelf.HighlightId = id; _shelf.Redraw(); });
                    row.RegisterCallback<PointerLeaveEvent>(_ => { if (_shelf.HighlightId == id) { _shelf.HighlightId = -1; _shelf.Redraw(); } });
                    if (p.Owner < 0) Kit.Click(row, () => { if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, id); });
                }
                _rows[id] = row;
                _tableRows.Add(wrap);
                if (_animate) Tween.FadeIn(wrap, 0.25f, 0.03f * i);
            }
            SetHoverRow(_hoverRow);
        }

        /// <summary>The in-place detail of a table row on touch: the numbers the narrow table leaves out, as full sentences.</summary>
        private VisualElement RowDetail(Product p, double rf, int weeks)
        {
            var d = new VisualElement();
            d.style.backgroundColor = Theme.Raised;
            Kit.Radius(d, 8);
            Kit.Pad(d, 10);
            d.style.marginBottom = 6;
            void Line(string text) { var l = Kit.Text(text, Theme.FsSmall, Theme.TextDim); l.style.marginTop = d.childCount == 0 ? 0 : 4; d.Add(l); }
            Line(OwnerName(p.Owner) + " · " + Game.Money(p.Price) + " (" + Pct(p.Price / rf - 1, true) + " against the " + Game.Money(rf) + " reference)");
            Line("Shelf appeal " + p.Reff.ToString("0.0") + " against a review of " + p.Review.R.ToString("0.0") + " (" + Kit.Signed(p.Reff - p.Review.R, "0.0") + ")");
            Line((p.A * 100).ToString("0") + "% of buyers know it · " + (p.LastShare * 100).ToString("0.0") + "% of the band's units last week");
            Line(weeks + " weeks on sale" + (weeks > 13 ? ": buyers mark it down for age (" + Kit.Signed(-Math.Min(1, (weeks - 13) / 52.0)) + " appeal)" : ": still fresh"));
            if (p.Bundle > 0) Line("Special edition on: +" + p.Bundle.ToString("0.0") + " appeal, " + p.BundleWeeks + " weeks left");
            if (p.Owner < 0 && Flows.OpenProduct != null)
            {
                int id = p.Id;
                var b = Kit.Button("Open " + p.Name, () => Flows.OpenProduct(Shell, id), Kit.BtnKind.Normal, true);
                b.style.alignSelf = Align.FlexStart; b.style.marginTop = 6;
                d.Add(b);
            }
            Tween.FadeIn(d, 0.15f);
            return d;
        }

        private static Label Cell(string text, Col c, Color color, bool num, float w = -1)
        {
            var l = num ? Kit.Display(text, Theme.FsSmall, color) : Kit.Text(text, Theme.FsSmall, color);
            l.style.width = w > 0 ? w : c.W; l.style.flexShrink = 0;
            l.style.whiteSpace = WhiteSpace.NoWrap; l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.unityTextAlign = c.Right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
            return l;
        }

        private void SetHoverRow(int id)
        {
            VisualElement r;
            if (_hoverRow >= 0 && _rows.TryGetValue(_hoverRow, out r)) r.style.backgroundColor = StyleKeyword.Null;
            _hoverRow = id;
            if (id >= 0 && _rows.TryGetValue(id, out r)) r.style.backgroundColor = Theme.Raised;
        }

        // ================================================================ helpers

        private Color OwnerColor(int owner) { return Theme.OwnerColor(owner, G != null ? G.S.CompanyColor : 0); }

        private string OwnerName(int owner) { return G == null ? "" : G.OwnerName(owner); }

        private static int LastUnits(Product p) { return p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0; }

        private static string Pct(double v, bool signed)
        {
            string s = Math.Abs(v * 100).ToString(Math.Abs(v) < 0.1 ? "0.0" : "0") + "%";
            return signed ? (v >= 0 ? "+" : "−") + s : s;
        }

        private static VisualElement Fixed(float w)
        {
            var e = new VisualElement();
            e.style.width = w; e.style.flexShrink = 0;
            return e;
        }

        private static Label ColCap(string text, float w)
        {
            var l = Kit.Caps(text, Theme.TextFaint);
            if (w > 0) { l.style.width = w; l.style.flexShrink = 0; }
            l.style.whiteSpace = WhiteSpace.NoWrap;
            return l;
        }

        private static VisualElement HRow(Align align = Align.Center)
        {
            var e = new VisualElement();
            e.style.flexDirection = FlexDirection.Row;
            e.style.alignItems = align;
            return e;
        }

        /// <summary>A card with a small-caps header (tip on the header) that stacks with a bottom margin.</summary>
        private static VisualElement Section(string caps, Func<string> tip, out VisualElement head)
        {
            var card = Kit.Card(Layout.Wide ? 16 : 18);
            card.style.marginBottom = Theme.Gap;
            card.style.flexShrink = 0;
            head = HRow();
            var c = Kit.Caps(caps, Theme.TextDim);
            head.Add(c);
            if (tip != null) Kit.Tip(c, tip);
            head.Add(Kit.Spacer());
            card.Add(head);
            return card;
        }
    }
}
