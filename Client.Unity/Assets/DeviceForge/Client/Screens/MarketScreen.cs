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
    /// MARKET (docs/VISUAL.md §3.4): three price bands and four picture tabs. Shelf: the phones on sale, standing in price
    /// order with their sales. Buyers: what people want, as pictures that are larger for what matters more. Rivals: the
    /// bosses. Soon: what is coming, on a line. The figures (chart, table, medians) are one tap behind (MarketNumbers.cs).
    /// The band is Session.MarketBand, so other screens can open the market on a band.
    /// </summary>
    public sealed partial class MarketScreen : Instrument
    {
        public override string Title { get { return "Market"; } }

        private static readonly string[] BandWord = { "Low", "Middle", "High" };
        private const int PaneShelf = 0, PaneBuyers = 1, PaneRivals = 2, PaneSoon = 3, PaneChart = 4;

        /// <summary>Set to 1 before showing the Market: it opens on the rivals (a news item about one of them).</summary>
        public static int RightTab;
        /// <summary>The pane shown last.</summary>
        public static int LastTab;

        /// <summary>Opens the Market on a band (0 Low, 1 Middle, 2 High).</summary>
        public static void Open(Shell shell, int band)
        {
            Session.MarketBand = Mathf.Clamp(band, 0, 2);
            shell.Show(ScreenId.Market);
        }

        private enum Frame { Wide, Regular, Compact }
        private Frame _frame;
        private bool _floor;                 // Compact at the floor (under 620 u across): fewer table columns
        private VisualElement _root, _bands, _shelfRow, _shelfEmptyPic, _buyers, _buyers2, _soon, _soon2, _rivals, _chartBtn;
        private SellPanes _panes;
        private ScrollView _shelfScroll;
        private int _band = -1;
        private bool _animate = true;
        private Game _lastGame;
        private List<Product> _onShelf = new List<Product>();
        private readonly Dictionary<int, ShelfItem> _items = new Dictionary<int, ShelfItem>();
        private string _shelfSig, _buyersSig, _rivalsSig, _soonSig;

        /// <summary>Shows a pane: 0 Shelf, 1 Buyers, 2 Rivals, 3 Soon, 4 Chart. For the smoke runner.</summary>
        public void SelectTab(int i) { _panes?.Select(Mathf.Clamp(i, 0, PaneChart)); }

        private static bool Roomy { get { return !Layout.Compact && Layout.Safe.height >= 700; } }

        // ================================================================ build

        public override void Build(VisualElement root)
        {
            _root = root;
            // Build runs again on a class change: forget everything tied to the old elements
            ForgetNumbers();
            _items.Clear();
            _shelfSig = _buyersSig = _rivalsSig = _soonSig = null;
            _band = -1; _animate = true;
            var t = Theme.T;
            var area = Shell.ContentSize;
            _frame = Layout.Wide ? Frame.Wide : Layout.UseCompactFrame(area) ? Frame.Compact : Frame.Regular;
            _floor = _frame == Frame.Compact && area.x < 620;
            root.style.flexDirection = FlexDirection.Column;

            var head = HRow();
            head.style.flexShrink = 0;
            head.style.marginBottom = t.Gap;
            _bands = new VisualElement();
            head.Add(_bands);
            _panes = new SellPanes(new[]
            {
                new PicTab("icons/nav_products", "Shelf"), new PicTab("icons/stat_buyers", "Buyers"), new PicTab(SellUi.Boss(0), "Rivals"), new PicTab("icons/calendar", "Soon"),
            }, Mathf.Clamp(LastTab, 0, PaneChart));
            _panes.Bar.style.marginLeft = t.Gap;
            head.Add(_panes.Bar);
            head.Add(Kit.Spacer());
            _chartBtn = SellUi.RoundButton("icons/stat_profit", () => SelectTab(_panes.Current == PaneChart ? PaneShelf : PaneChart), "Chart and list of every phone here");
            _chartBtn.name = "market-chart";
            head.Add(_chartBtn);
            var news = SellUi.RoundButton("icons/news", () => Shell.OpenWire(i => i.Kind == 1), "News about the rivals");
            news.name = "market-news";
            news.style.marginLeft = t.GapS;
            head.Add(news);
            root.Add(head);
            root.Add(_panes.Host);

            // ---- the shelf
            var shelfPane = Kit.Scroll();
            shelfPane.style.flexGrow = 1;
            _shelfScroll = new ScrollView(ScrollViewMode.Horizontal);
            _shelfScroll.AddToClassList("df-scroll");
            _shelfScroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _shelfScroll.style.flexShrink = 0;
            _shelfRow = _shelfScroll.contentContainer;
            _shelfRow.style.flexDirection = FlexDirection.Row;
            _shelfRow.style.alignItems = Align.FlexEnd;
            _shelfRow.style.minWidth = Length.Percent(100);
            shelfPane.Add(_shelfScroll);
            _shelfEmptyPic = new VisualElement();
            shelfPane.Add(_shelfEmptyPic);
            _buyers2 = _soon2 = null;
            if (Roomy)
            {
                // tablets and desktops have room for the buyers and the calendar under the shelf
                _buyers2 = new VisualElement();
                _buyers2.style.marginTop = t.Gap;
                shelfPane.Add(_buyers2);
                _soon2 = new VisualElement();
                _soon2.style.marginTop = t.Gap;
                shelfPane.Add(_soon2);
            }
            _panes.Add(shelfPane);

            _buyers = Pane();
            _rivals = Pane();
            _soon = Pane();

            // ---- the chart and the table
            var chartPane = Kit.Scroll();
            chartPane.style.flexGrow = 1;
            BuildShelf(chartPane.contentContainer, _frame == Frame.Compact ? Mathf.Clamp(area.y - 150, 150, 260) : Mathf.Clamp(area.y - 420, 300, 460), false);
            BuildShares(chartPane.contentContainer);
            BuildTable(chartPane.contentContainer);
            _panes.Add(chartPane);
            _panes.Changed = i =>
            {
                LastTab = i;
                if (i == PaneChart && G != null && _band >= 0) RefreshChart((Band)_band, true);
            };
        }

        private VisualElement Pane()
        {
            var s = Kit.Scroll();
            s.style.flexGrow = 1;
            _panes.Add(s);
            return s.contentContainer;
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
            // Back step 2: close the chart's callout
            if (_shelfTip != null && _shelfTip.style.display == DisplayStyle.Flex && Layout.Touch)
            {
                _shelfTip.style.display = DisplayStyle.None;
                if (_shelf != null) { _shelf.HoverId = -1; _shelf.Redraw(); }
                return true;
            }
            return false;
        }

        public override bool OnBack()
        {
            if (_panes == null || _panes.Current != PaneChart) return false;
            _panes.Select(PaneShelf);
            return true;
        }

        // ================================================================ lifecycle

        public override void OnShow()
        {
            _animate = true;
            _band = -1;   // another screen may have picked the band
            // elements removed while hovered get no PointerLeave: clear any hover left over
            if (_shelf != null) { _shelf.HoverId = -1; _shelf.HighlightId = -1; }
            if (_shelfTip != null) _shelfTip.style.display = DisplayStyle.None;
            _hoverRow = -1;
            if (RightTab == 1) { RightTab = 0; _panes?.Select(PaneRivals); }
        }

        public override void Refresh()
        {
            if (G == null || _panes == null) return;
            if (!ReferenceEquals(G, _lastGame))
            {
                _lastGame = G;
                ForgetNumbers();
                _items.Clear();
                _shelfSig = _buyersSig = _rivalsSig = _soonSig = null;
                _animate = true;
            }
            if (_band != Session.MarketBand)
            {
                _band = Mathf.Clamp(Session.MarketBand, 0, 2);
                _animate = true;
                _bands.Clear();
                var tabs = Kit.PicTabs(new[] { new PicTab(ArtKeys.Band(0), BandWord[0]), new PicTab(ArtKeys.Band(1), BandWord[1]), new PicTab(ArtKeys.Band(2), BandWord[2]) }, _band, i => { Session.MarketBand = i; Refresh(); });
                tabs.name = "market-bands";
                _bands.Add(tabs);
            }
            // a week passes under a pressing finger: rebuilding now would take the button away before it is let go
            if (!_animate && Finger.IsDown) { _root.schedule.Execute(() => { if (_root.panel != null) Refresh(); }).StartingIn(300); return; }
            var band = (Band)_band;
            _onShelf = ShelfProducts(band);
            RefreshRow();
            RefreshBuyers(band);
            RefreshRivals(band);
            RefreshSoon(band);
            if (_panes.Current == PaneChart) RefreshChart(band, _animate);
            if (_demandNum != null && _demandNum.panel != null) RefreshNumbers(band);   // its sheet is open
            _animate = false;
        }

        private List<Product> ShelfProducts(Band band)
        {
            var list = new List<Product>();
            foreach (var p in G.S.Products)
                if (G.OnSale(p) && p.Band == (int)band && p.LaunchWeek <= G.S.Week && p.Review != null) list.Add(p);
            return list;
        }

        // ================================================================ the shelf

        /// <summary>One phone standing on the shelf: the phone with its maker's emblem, the plank, the price, a bar and the sales.</summary>
        private sealed class ShelfItem : VisualElement
        {
            private readonly Label _price, _units;
            private readonly Kit.Bar _bar;
            private readonly Picture _mark;
            private readonly VisualElement _sales;

            public ShelfItem(Product p, float phoneH, float topH, float minW, Color owner, Action tap)
            {
                bool mine = p.Owner < 0;
                name = "shelf-" + p.Id;
                style.flexGrow = 1; style.flexShrink = 0;
                style.minWidth = minW;
                style.alignItems = Align.Center;
                var top = new VisualElement();
                top.pickingMode = PickingMode.Ignore;
                top.style.height = topH;
                top.style.alignSelf = Align.Stretch;
                top.style.alignItems = Align.Center;
                top.style.justifyContent = Justify.FlexEnd;
                var label = Kit.Display(p.Name, Theme.FsSmall, mine ? Theme.Amber : Theme.Text, mine);
                label.style.whiteSpace = WhiteSpace.NoWrap;
                label.style.marginBottom = mine ? 10 : 0;   // clear of the aerial
                label.pickingMode = PickingMode.Ignore;
                top.Add(label);
                var stand = new VisualElement();
                stand.pickingMode = PickingMode.Ignore;
                stand.style.alignItems = Align.Center;
                stand.Add(SellUi.PhoneOf(p, phoneH));
                _mark = Kit.Pic(mine ? "icons/star" : SellUi.Emblem(p.Owner), Mathf.Clamp(phoneH * 0.3f, 22, 40));
                _mark.style.position = Position.Absolute;
                _mark.style.left = -8; _mark.style.bottom = 0;
                stand.Add(_mark);
                top.Add(stand);
                if (mine)
                {
                    var foot = new VisualElement();
                    foot.pickingMode = PickingMode.Ignore;
                    foot.style.width = phoneH * 0.8f; foot.style.height = 8;
                    foot.style.backgroundColor = Theme.Amber;
                    foot.style.borderTopLeftRadius = foot.style.borderTopRightRadius = 8;
                    top.Add(foot);
                }
                Add(top);
                // the plank: every item brings its own piece, side by side they make one shelf
                var plank = new VisualElement();
                plank.pickingMode = PickingMode.Ignore;
                plank.style.alignSelf = Align.Stretch;
                plank.style.height = 12;
                plank.style.backgroundColor = Theme.Hex(0xD99A5B);
                plank.style.borderBottomWidth = 4; plank.style.borderBottomColor = Theme.Hex(0x9A6535);
                Add(plank);
                _price = Kit.Display("", mine ? Theme.FsBig : Theme.Fs, Theme.Text, true);
                _price.style.marginTop = 3;
                _price.pickingMode = PickingMode.Ignore;
                Add(_price);
                var sales = _sales = Kit.Well(4);
                sales.pickingMode = PickingMode.Ignore;
                sales.style.width = Length.Percent(88); sales.style.maxWidth = 170;
                sales.style.marginTop = 2;
                sales.style.alignItems = Align.Stretch;
                _bar = new Kit.Bar(owner, 10, new Color(1, 1, 1, 0.08f));
                sales.Add(_bar);
                _units = Kit.Display("", Theme.FsSmall, Theme.Text, mine);
                _units.style.unityTextAlign = TextAnchor.MiddleCenter;
                _units.style.marginTop = 2;
                _units.pickingMode = PickingMode.Ignore;
                sales.Add(_units);
                Add(sales);
                Kit.Click(this, tap);
            }

            public void Sync(Product p, int units, int top)
            {
                _price.text = Game.Money(p.Price);
                _units.text = Game.Units(units);
                SellUi.Show(_sales, top > 1);   // before the first week nobody has sold anything: no row of zeros
                _bar.SetValue(top > 0 ? units / (float)top : 0);
            }
        }

        private void RefreshRow()
        {
            var list = new List<Product>(_onShelf);
            list.Sort((a, b) => a.Price != b.Price ? a.Price.CompareTo(b.Price) : a.Id.CompareTo(b.Id));
            var sb = new System.Text.StringBuilder().Append(_band).Append(':').Append(G.S.CompanyName).Append(G.S.CompanyColor).Append(':');
            foreach (var p in list) sb.Append(p.Id).Append(',');
            string sig = sb.ToString();
            var area = Shell.ContentSize;
            if (sig != _shelfSig)
            {
                _shelfSig = sig;
                _shelfRow.Clear();
                _items.Clear();
                _shelfEmptyPic.Clear();
                _shelfScroll.style.display = list.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                if (list.Count == 0) _shelfEmptyPic.Add(Kit.Empty("scenes/empty_sales", "Nobody sells here yet", "Build one", () => Shell.Show(ScreenId.Bench), "icons/nav_bench"));
                // under the phones: plank, price, bar and units, about 76 u; over them the name
                float room = Roomy ? Mathf.Min(260, area.y * 0.34f) : area.y - 20 - 48 - Theme.T.Gap - 84;
                float mineH = Mathf.Clamp(room - 40, 84, 240);
                bool own = list.Exists(x => x.Owner < 0);
                float rivalH = mineH * (own ? 0.8f : 1f);
                float minW = Layout.Compact ? 76 : 112;
                for (int i = 0; i < list.Count; i++)
                {
                    var p = list[i];
                    int id = p.Id;
                    var it = new ShelfItem(p, p.Owner < 0 ? mineH : rivalH, mineH + 40, p.Owner < 0 ? minW * 1.35f : minW, OwnerColor(p.Owner), () => TapPhone(id));
                    _items[id] = it;
                    _shelfRow.Add(it);
                    if (_animate) Tween.SlideIn(it, 30, 0.3f, Mathf.Min(0.4f, i * 0.04f));
                }
            }
            int top = 1;
            foreach (var p in list) top = Math.Max(top, LastUnits(p));
            foreach (var p in list) { ShelfItem it; if (_items.TryGetValue(p.Id, out it)) it.Sync(p, LastUnits(p), top); }
        }

        /// <summary>Your own phone opens on Products; a rival's opens a sheet with its figures.</summary>
        private void TapPhone(int id)
        {
            var p = G?.ProductById(id);
            if (p == null) return;
            if (p.Owner < 0) Flows.OpenProduct?.Invoke(Shell, id); else OpenPhone(p);
        }

        /// <summary>A rival's phone: what it costs and sells on the left, and line by line beside the player's own on the right.</summary>
        private void OpenPhone(Product p)
        {
            var host = new VisualElement();
            void Fill()
            {
                host.Clear();
                var t = Theme.T;
                float width = SellUi.CardW(980), body = SellUi.BodyWidth(Shell, width);
                bool narrow = body < 560;
                float leftW = narrow ? body : Layout.Compact ? 206 : 260;
                var row = HRow(Align.FlexStart);
                if (narrow) { row.style.flexDirection = FlexDirection.Column; row.style.alignItems = Align.Stretch; }
                var left = new VisualElement();
                left.style.width = leftW; left.style.flexShrink = 0;
                row.Add(left);
                var tile = new VisualElement();
                tile.style.alignItems = Align.Center; tile.style.justifyContent = Justify.Center;
                float tall = Layout.Compact ? 132 : 220;
                tile.style.height = tall; tile.style.flexShrink = 0;
                tile.style.marginBottom = t.Gap;
                var oc = OwnerColor(p.Owner);
                Kit.Radius(tile, t.Radius);
                Kit.PaintGradient(tile, Color.Lerp(oc, Theme.Well, 0.15f), Color.Lerp(oc, Theme.Well, 0.6f));
                tile.Add(SellUi.PhoneOf(p, tall * 0.92f));
                var boss = Kit.Portrait(SellUi.Boss(p.Owner), tall * 0.4f, oc, SellUi.Emblem(p.Owner));
                boss.style.position = Position.Absolute; boss.style.right = 4; boss.style.bottom = 4;
                tile.Add(boss);
                left.Add(tile);
                var grid = HRow(Align.FlexStart);
                grid.style.flexWrap = Wrap.Wrap;
                left.Add(grid);
                void Fig(string key, string v, Color c, Func<string> tip)
                {
                    var s = new Kit.StatPill(key, v, tip, true);
                    s.SetColor(c);
                    s.style.width = Length.Percent(48); s.style.marginRight = Length.Percent(2); s.style.marginBottom = 4;
                    s.style.minHeight = 44;
                    grid.Add(s);
                }
                double rf = Market.Ref((Band)p.Band, G.Year);
                int weeks = Math.Max(0, G.S.Week - p.LaunchWeek);
                Fig("icons/stat_price", Game.Money(p.Price), Theme.Text, () => "Its price: " + Pct(p.Price / rf - 1, true) + " against the usual " + Game.Money(rf) + " here.");
                Fig("icons/star", p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R), () => "The review at its launch.");
                Fig("icons/stat_sales", Game.Units(LastUnits(p)), Theme.Text, () => "Sold last week: " + (p.LastShare * 100).ToString("0") + "% of everything sold in this band.");
                Fig("icons/stat_appeal", p.Reff.ToString("0.0"), Theme.RatingColor(p.Reff), () => "How much buyers like it now, against today's phones.");
                Fig("icons/stat_reach", (p.A * 100).ToString("0") + "%", Theme.Text, () => "So many buyers know it.");
                Fig("icons/stat_time", weeks + " wk", Theme.Text, () => "On sale since " + SellUi.When(p.LaunchWeek) + "." + (weeks > 13 ? " Buyers start to find it old." : " Still fresh."));
                if (p.Bundle > 0) Fig("icons/fx_reputation", p.BundleWeeks + " wk", Theme.Warn, () => "Special edition: buyers like it a little more while it lasts.");

                if (p.Design != null)
                {
                    // the player's phone nearest in price stands on the left of the comparison; without one, the usual phone on the right
                    Product mine = null;
                    foreach (var q in G.S.Products)
                        if (q.Owner < 0 && q.Design != null && G.OnSale(q) && (mine == null || Math.Abs(q.Price - p.Price) < Math.Abs(mine.Price - p.Price))) mine = q;
                    if (mine == null) mine = Newest();
                    var them = PhoneSide.Of(G, p);
                    float room = narrow ? body : body - leftW - t.Gap * 2;
                    var cmp = mine != null ? PhoneCompare.Grid(Shell, G, PhoneSide.Of(G, mine), them, room, "phone-spec") : PhoneCompare.Grid(Shell, G, them, PhoneSide.Usual(G, p.Band), room, "phone-spec");
                    if (narrow) cmp.style.marginTop = t.Gap;
                    else { cmp.style.marginLeft = t.Gap * 2; cmp.style.flexGrow = 1; cmp.style.flexShrink = 1; cmp.style.flexBasis = 0; cmp.style.minWidth = 0; }
                    row.Add(cmp);
                }
                host.Add(row);
            }
            using (Theme.Use(World.Market))
            {
                Fill();
                Shell.OnResize(Shell.OpenSheet(p.Name, host, SellUi.CardW(980), true), Fill);
            }
        }

        // ================================================================ buyers

        private void RefreshBuyers(Band band)
        {
            double fy = G.FracYear;
            double d = Market.Demand(band, G.S.Week), season = Market.Season(G.WeekOfYear);
            string sig = _band + "|" + Game.Units(d) + "|" + season + "|" + G.Year + "|" + (int)(fy * 4);
            if (sig == _buyersSig) return;
            _buyersSig = sig;
            FillBuyers(_buyers, band, false);
            if (_buyers2 != null) FillBuyers(_buyers2, band, true);
        }

        private void FillBuyers(VisualElement host, Band band, bool under)
        {
            host.Clear();
            var t = Theme.T;
            double fy = G.FracYear, demand = Market.Demand(band, G.S.Week), season = Market.Season(G.WeekOfYear);
            double peak = 1;
            for (int i = 0; i < 52; i++) peak = Math.Max(peak, Market.Demand(band, G.S.Week + i));
            var row = HRow(Align.Stretch);
            host.Add(row);
            bool large = !under && Roomy;   // the tab has the whole screen to itself
            if (large) row.style.minHeight = Mathf.Min(460, Shell.ContentSize.y * 0.55f);

            // ---- how many, and what they pay
            var a = Kit.Card(18);
            a.style.flexShrink = 0;
            a.style.justifyContent = Justify.SpaceBetween;
            float w = Layout.Compact ? Mathf.Clamp(Shell.ContentSize.x * 0.36f, 196, 270) : 360;
            a.style.width = w;
            var crowd = new SellCrowd(8, Mathf.Clamp((w - 26) / 6.4f, 26, 56));
            crowd.Set(Mathf.Max(1, Mathf.RoundToInt((float)(demand / peak * 8))));
            Kit.Tip(a, () => "People who look for a " + BandWord[_band].ToLowerInvariant() + "-price phone this week. They compare everything on the shelf, and may buy nothing. A full crowd is the best week of the coming year.");
            a.Add(crowd);
            a.Add(new Kit.StatPill("icons/stat_buyers", Game.Units(demand) + " a week", null, false, -1, Theme.FsBig));
            double lo = Market.Lo(band, G.Year), hi = Market.Hi(band, G.Year);
            a.Add(new Kit.StatPill("icons/stat_price", band == Band.Value ? "up to " + Game.Money(Math.Floor(hi)) : double.IsInfinity(hi) ? "over " + Game.Money(Math.Ceiling(lo) - 1) : Game.Money(Math.Ceiling(lo)) + "–" + Game.Money(Math.Floor(hi))));
            if (season > 1) a.Add(SellUi.Verdict("icons/fx_morale", "Holiday rush!"));
            else if (season < 1) a.Add(SellUi.Verdict("icons/fx_nothing", "Quiet weeks"));
            row.Add(a);

            // ---- what they want: the bigger the picture, the more it counts
            var b = Kit.Card(18);
            b.style.marginLeft = t.Gap;
            b.style.flexGrow = 1; b.style.flexShrink = 1; b.style.flexBasis = 0; b.style.minWidth = 0;
            var head = HRow();
            head.Add(Kit.Display("They want", Theme.FsBig, Theme.Text, true));
            head.Add(Kit.Spacer());
            var num = SellUi.RoundButton("icons/stat_profit", OpenNumbers, "All the numbers");
            num.name = under ? "buyers-numbers-under" : "buyers-numbers";
            head.Add(num);
            b.Add(head);
            var now = Market.Omega(band, fy);
            var later = Market.Omega(band, fy + 5);
            double big = 0;
            foreach (var x in now) big = Math.Max(big, x);
            float max = Layout.Compact ? Mathf.Min(Mathf.Clamp(Shell.ContentSize.y - 224, 48, 110), (Shell.ContentSize.x - w - 90) / 5) : large ? 170 : 104;
            var axes = HRow(Align.FlexEnd);
            axes.style.justifyContent = Justify.SpaceAround;
            axes.style.flexGrow = 1;
            for (int k = 0; k < 5; k++)
            {
                int kx = k;
                double share = now[k], trend = later[k] - now[k];
                var c = new VisualElement();
                c.style.alignItems = Align.Center;
                c.style.minWidth = 44;
                c.Add(Kit.Pic(ArtKeys.Axis(k), Mathf.Lerp(26, max, Mathf.Sqrt((float)(share / big)))));
                var chip = Kit.Well(3);
                chip.style.flexDirection = FlexDirection.Row; chip.style.alignItems = Align.Center;
                chip.style.paddingLeft = chip.style.paddingRight = 6;
                chip.style.marginTop = 4;
                chip.Add(Kit.Display((share * 100).ToString("0") + "%", Theme.Fs, Theme.Axis[k], true));
                if (Math.Abs(trend) >= 0.01)
                {
                    var ar = new Icon(IconKind.Arrow, 12, trend > 0 ? Theme.Lime : Theme.Red);
                    ar.style.rotate = new Rotate(new Angle(trend > 0 ? -90 : 90));
                    ar.style.marginLeft = 3;
                    chip.Add(ar);
                }
                c.Add(chip);
                var word = Kit.Dim(AxisWord[k], Theme.FsTiny);
                word.style.marginTop = 2;
                c.Add(word);
                Kit.Tip(c, () => AxisWord[kx] + " is " + (share * 100).ToString("0") + "% of what counts for these buyers." + (Math.Abs(trend) >= 0.01 ? " In five years: " + ((share + trend) * 100).ToString("0") + "%." : ""));
                axes.Add(c);
            }
            b.Add(axes);
            row.Add(b);
        }
    }
}
