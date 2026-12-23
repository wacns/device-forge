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
    /// The pictures shared by everything that sells a phone (docs/VISUAL.md §3.4, §3.5): the phone itself, scores as stars,
    /// a crowd that grows and shrinks, takings as coins, stock as boxes, and panes behind picture tabs.
    /// </summary>
    public static class SellUi
    {
        /// <summary>The design as a 3D still, h u tall as the eye sees it (the studio leaves about a fifth of the frame empty).</summary>
        public static VisualElement Phone(Design d, float h)
        {
            var host = new VisualElement();
            host.pickingMode = PickingMode.Ignore;
            host.style.width = Mathf.Round(h * 0.6f); host.style.height = h;
            host.style.flexShrink = 0;
            host.style.alignItems = Align.Center; host.style.justifyContent = Justify.Center;
            if (d == null) { host.Add(Kit.Pic("parts/phone_unfinished", h)); return host; }
            float side = Mathf.Round(h / 0.78f);
            host.Add(ProductThumb.Make(d, side, side));
            return host;
        }

        // ---- makers. Pictures and colours come from Core's list of rivals, so a new one never borrows another's face

        private static string Maker(int rival) { return Defs.Rivals[Mathf.Clamp(rival, 0, Defs.Rivals.Length - 1)].Name.Split(' ')[0].ToLowerInvariant(); }

        /// <summary>A rival's boss, cross when they fight.</summary>
        public static string Boss(int rival, bool angry = false) { return "people/boss_" + Maker(rival) + (angry ? "_angry" : ""); }
        public static string Emblem(int rival) { return "people/emblem_" + Maker(rival); }

        /// <summary>The player's colour or a rival's, light enough to read as text on a well.</summary>
        public static Color OwnerColor(int owner, int companyColor)
        {
            if (owner < 0) return Theme.Company(companyColor);
            var c = Theme.Hex(Defs.Rivals[Mathf.Clamp(owner, 0, Defs.Rivals.Length - 1)].Color);
            float light = 0.30f * c.r + 0.59f * c.g + 0.11f * c.b;
            return light < 0.45f ? Color.Lerp(c, Color.white, 0.32f) : c;
        }

        /// <summary>A date a player can read. The first rival phones went on sale before the game's calendar begins.</summary>
        public static string When(int week) { return week < 0 ? "before " + Defs.StartYear : Game.DateString(week); }

        /// <summary>The drawer of a line (Stronger, Leaner, breakthrough) over whatever is open. The game waits behind it.</summary>
        public static void OpenLine(Shell shell, LineId line) { if (Flows.OpenLine != null) Flows.OpenLine(shell, line); else { while (shell.ModalOpen) shell.CloseTopModal(); shell.Go(ScreenId.Research); } }

        public static void OpenExtras(Shell shell) { if (Flows.OpenExtras != null) Flows.OpenExtras(shell); else { while (shell.ModalOpen) shell.CloseTopModal(); shell.Go(ScreenId.Research); } }

        /// <summary>A review that counts. Files of 0.2.0 kept an empty one on phones that were not launched yet.</summary>
        public static bool Reviewed(Product p) { return p != null && p.Review != null && (p.Owner >= 0 || p.LaunchWeek >= 0); }

        /// <summary>A generation as a buyer would say it: "Quill chip", "Peep 1 camera".</summary>
        public static string GenName(LineId line, int gen)
        {
            var d = Lines.Gen(line, gen);
            if (d == null) return "";
            switch (line)
            {
                case LineId.Chip: return d.Name + " chip";
                case LineId.Memory: case LineId.Storage: return d.Number + " " + Lines.Line(line).Name.ToLowerInvariant();
                case LineId.Screen: return d.Name.EndsWith("Glass", StringComparison.Ordinal) ? d.Name : d.Name + " screen";
                case LineId.Camera: return d.Name + " camera";
                case LineId.Battery: return d.Name + " battery";
                case LineId.Network: return d.Name + " radio";
                default: return d.Name;
            }
        }

        // rival phones drawn before, and when the next new one may be drawn
        private static readonly HashSet<string> Drawn = new HashSet<string>();
        private static float _nextDrawing;

        /// <summary>A rival's phone. A shelf of twelve new ones would stop a phone for a second, so new ones are drawn one after the other.</summary>
        private static VisualElement RivalPhone(Design d, float h)
        {
            string key = d.Id + "|" + Mathf.RoundToInt(h) + "|" + (Session.G != null ? Session.G.S.Seed : 0);
            if (Drawn.Contains(key)) return Phone(d, h);
            var host = new VisualElement();
            host.pickingMode = PickingMode.Ignore;
            host.style.width = Mathf.Round(h * 0.6f); host.style.height = h;
            host.style.flexShrink = 0;
            float now = Time.unscaledTime;
            _nextDrawing = Mathf.Max(now, _nextDrawing) + 0.04f;
            host.schedule.Execute(() =>
            {
                if (host.childCount > 0) return;
                Drawn.Add(key);
                var phone = Phone(d, h);
                host.Add(phone);
                Tween.FadeIn(phone, 0.12f);
            }).StartingIn((long)((_nextDrawing - now) * 1000));
            return host;
        }

        /// <summary>Any phone on sale, as it was really built: a rival's touch phone looks like one. Its maker's toy phone stands in when there is no design.</summary>
        public static VisualElement PhoneOf(Product p, float h)
        {
            if (p.Design != null) return p.Owner < 0 ? Phone(p.Design, h) : RivalPhone(p.Design, h);
            // a square picture with empty sides: let them hang over, so the phone is really h tall and stands on the ground
            var pic = Kit.Pic("parts/phone_" + Maker(p.Owner), h);
            pic.style.marginLeft = pic.style.marginRight = -Mathf.Round(h * 0.16f);
            return pic;
        }

        /// <summary>The width to ask a sheet for: on a tablet it stays a centred card that fits its content, instead of a mostly empty page.</summary>
        public static float CardW(float width) { return Layout.Compact ? width : Mathf.Min(width, Layout.Safe.width - 64); }

        /// <summary>The width a sheet of this spec width leaves for its body: a full page on phones, a centred card elsewhere.</summary>
        public static float BodyWidth(Shell shell, float width)
        {
            var t = Theme.T;
            if (shell.IsSheet(width)) return Layout.Safe.width - (Layout.Compact ? 0 : 48) - 2 * t.Pad;
            return Mathf.Min(width, Layout.Safe.width - (Layout.Wide ? 48 : 32)) - 2 * Theme.Sp(28) - 2;
        }

        /// <summary>Shows or hides an element but keeps its room. "Shown" follows the parent: an explicit Visible would shine through a hidden page.</summary>
        public static void Show(VisualElement e, bool on)
        {
            e.style.visibility = on ? new StyleEnum<Visibility>(StyleKeyword.Null) : new StyleEnum<Visibility>(Visibility.Hidden);
        }

        /// <summary>The phone standing on a tile in a colour (the company's), as the hero of a card.</summary>
        public static VisualElement PhoneTile(Design d, float w, float h, Color c, bool bob = true)
        {
            var tile = new VisualElement();
            tile.pickingMode = PickingMode.Ignore;
            tile.style.width = w; tile.style.height = h;
            tile.style.flexShrink = 0;
            tile.style.overflow = Overflow.Hidden;
            tile.style.alignItems = Align.Center; tile.style.justifyContent = Justify.Center;
            Kit.Radius(tile, Theme.T.Radius);
            Kit.PaintGradient(tile, Color.Lerp(c, Theme.Well, 0.15f), Color.Lerp(c, Theme.Well, 0.62f));
            var phone = Phone(d, Mathf.Min(h * 0.88f, w * 1.6f));
            tile.Add(phone);
            if (bob) Kit.Bob(phone);
            return tile;
        }

        /// <summary>A star and a score on a dark pill, the number in the rating's colour.</summary>
        public static Kit.StatPill Score(double r, Func<string> tip = null, int fontSize = Theme.FsBig)
        {
            var s = new Kit.StatPill("icons/star", r.ToString("0.0"), tip, true, -1, fontSize);
            s.SetColor(Theme.RatingColor(r));
            return s;
        }

        /// <summary>A guess at a score: "4–7" while it is wide, "5.6–6.2" when a big test made it narrow.</summary>
        public static string Range(double mid, double w)
        {
            double lo = Math.Max(1, mid - w), hi = Math.Min(10, mid + w);
            return w >= 1 ? Math.Round(lo).ToString("0") + "–" + Math.Round(hi).ToString("0") : lo.ToString("0.0") + "–" + hi.ToString("0.0");
        }

        public static string Weeks(int n) { return n == 1 ? "1 week" : n + " weeks"; }

        public static VisualElement Flex(bool row = true, Align align = Align.Center)
        {
            var e = new VisualElement();
            e.style.flexDirection = row ? FlexDirection.Row : FlexDirection.Column;
            e.style.alignItems = align;
            return e;
        }

        /// <summary>A round picture button on the card colour: Price, More, Chart.</summary>
        public static VisualElement RoundButton(string key, Action onClick, string tip)
        {
            var b = Kit.PicButton(key, null, onClick, tip);
            b.AddToClassList("df-btn");
            b.style.paddingLeft = b.style.paddingRight = 8;
            return b;
        }

        /// <summary>Words that carry a warning or good news: a state picture and at most a few words.</summary>
        public static VisualElement Verdict(string key, string words, int size = Theme.Fs)
        {
            var r = Flex();
            var p = Kit.Pic(key, Theme.T.StatPic);
            p.name = "verdict-pic";
            r.Add(p);
            var l = Kit.Display(words, size, Theme.Text, true);
            l.name = "verdict";
            l.style.marginLeft = 6; l.style.flexShrink = 1;
            r.Add(l);
            return r;
        }

        public static void SetVerdict(VisualElement v, string key, string words)
        {
            v.Q<Picture>("verdict-pic").Key = key;
            v.Q<Label>("verdict").text = words;
        }

        /// <summary>A longer explanation behind a "?": a picture and some paragraphs, on a sheet.</summary>
        public static void OpenWhy(Shell shell, string title, string picture, params string[] paragraphs)
        {
            var row = Flex(true, Align.FlexStart);
            if (picture != null) { var p = Kit.Pic(picture, Theme.T.CardPic); p.style.marginRight = Theme.T.Gap; row.Add(p); }
            var c = new VisualElement();
            c.style.flexShrink = 1; c.style.flexGrow = 1; c.style.minWidth = 0;
            foreach (var s in paragraphs)
            {
                if (string.IsNullOrEmpty(s)) continue;
                var l = Kit.Text(s, Theme.Fs);
                if (c.childCount > 0) l.style.marginTop = Theme.T.Gap;
                c.Add(l);
            }
            row.Add(c);
            shell.OpenSheet(title, row, 620, true);
            Tutorial.Intro.Show("i_why");
        }

        /// <summary>The name of a sheet's action button, for the lesson and the smoke run.</summary>
        public static void Name(SheetAction a, string name) { if (a.Button != null) a.Button.name = name; }
    }

    /// <summary>A crowd of small people; the bright ones are buying. Grows and shrinks with a little pop.</summary>
    public sealed class SellCrowd : VisualElement
    {
        private readonly List<Picture> _people = new List<Picture>();
        private int _shown = -1;
        private static readonly int[] Cast = { 5, 2, 8, 6, 3, 11, 12, 9, 1, 4, 10, 7 };

        public SellCrowd(int count, float size)
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.FlexEnd;
            style.flexShrink = 0;
            for (int i = 0; i < count; i++)
            {
                var p = Kit.Pic("people/lead_" + Cast[i % Cast.Length].ToString("00"), size);
                p.Anchor(BackgroundPositionKeyword.Center, BackgroundPositionKeyword.Bottom);
                if (i > 0) p.style.marginLeft = -Mathf.Round(size * 0.24f);
                _people.Add(p);
                Add(p);
            }
        }

        public int Count { get { return _people.Count; } }

        /// <summary>How many of them buy.</summary>
        public void Set(int n)
        {
            n = Mathf.Clamp(n, 0, _people.Count);
            if (n == _shown) return;
            for (int i = 0; i < _people.Count; i++)
            {
                bool on = i < n;
                var p = _people[i];
                p.style.opacity = on ? 1f : 0.16f;
                if (_shown >= 0 && on && i >= _shown) Tween.Pulse(p, 0.25f, 0.25f);
            }
            _shown = n;
        }
    }

    /// <summary>A row of the same picture where the first n are bright (boxes of stock, coins of profit).</summary>
    public sealed class SellRow : VisualElement
    {
        private readonly List<Picture> _all = new List<Picture>();

        public SellRow(string key, int count, float size, float gap = 0)
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            for (int i = 0; i < count; i++)
            {
                var p = Kit.Pic(key, size);
                if (i > 0) p.style.marginLeft = gap;
                _all.Add(p);
                Add(p);
            }
        }

        public void Set(double n)
        {
            for (int i = 0; i < _all.Count; i++) { double left = n - i; _all[i].style.opacity = left >= 0.75 ? 1f : left >= 0.25 ? 0.6f : 0.16f; }
        }
    }

    /// <summary>Picture tabs with one pane shown at a time.</summary>
    public sealed class SellPanes
    {
        public readonly VisualElement Bar, Host;
        private readonly List<VisualElement> _panes = new List<VisualElement>();
        public int Current { get; private set; }
        public Action<int> Changed;

        public SellPanes(IList<PicTab> tabs, int selected = 0)
        {
            Current = selected;
            Bar = Kit.PicTabs(tabs, selected, Select);
            Host = new VisualElement();
            Host.style.flexGrow = 1; Host.style.minHeight = 0;
        }

        public T Add<T>(T pane) where T : VisualElement
        {
            pane.style.display = _panes.Count == Current ? DisplayStyle.Flex : DisplayStyle.None;
            _panes.Add(pane);
            Host.Add(pane);
            return pane;
        }

        public int Count { get { return _panes.Count; } }

        /// <summary>Shows a pane; one without a tab of its own (the chart) leaves every tab dark.</summary>
        public void Select(int i)
        {
            if (_panes.Count == 0) return;
            Current = Mathf.Clamp(i, 0, _panes.Count - 1);
            for (int k = 0; k < _panes.Count; k++) _panes[k].style.display = k == Current ? DisplayStyle.Flex : DisplayStyle.None;
            Kit.SelectTab(Bar, Current);
            Tween.FadeIn(_panes[Current], 0.16f);
            Changed?.Invoke(Current);
        }
    }

    /// <summary>
    /// Setting a price by watching people: a big stepper (or three price tags), the crowd that buys, the coins it brings
    /// in, and the demand curve behind the chart button. Used by the launch sheet and the price sheet.
    /// </summary>
    public sealed class SellPriceBoard : VisualElement
    {
        public double Price { get; private set; }
        public Action<double> OnPrice;
        public readonly ProductPriceCurve Curve;
        private readonly double _min, _max, _unitCost, _now;
        private double[] _prices = new double[0], _units = new double[0];
        private double _perHead = 1, _bestProfit = 1;
        private readonly Kit.Stepper _stepper;
        private readonly List<Kit.PicCard> _tags = new List<Kit.PicCard>();
        private readonly SellCrowd _crowd, _crowdNow;
        private readonly SellRow _coins;
        private readonly Label _unitsL, _unitsNowL, _eachL, _totalL;
        private readonly Picture _lossPic;
        private readonly VisualElement _people, _chart;
        private const int Coins = 8;

        /// <param name="now">Today's price when the phone is on sale already (a second, quieter crowd shows it); -1 for a launch.</param>
        /// <param name="tags">Three prices to choose from instead of the stepper (the lesson); null: the stepper.</param>
        public SellPriceBoard(double price, double min, double max, double unitCost, float width, double now = -1, double[] tags = null, Func<string> why = null)
        {
            _min = min; _max = max; _unitCost = unitCost; _now = now;
            Price = price;
            var t = Theme.T;
            style.flexShrink = 0;

            var head = SellUi.Flex();
            Add(head);
            if (tags == null)
            {
                _stepper = new Kit.Stepper((float)price, (float)min, (float)max, 1, v => "$" + v.ToString("0"), v => Set(v), 10, Layout.Compact ? 84 : 110);
                _stepper.name = "price-stepper";
                head.Add(_stepper);
                head.Add(Kit.Spacer());
                var chart = SellUi.RoundButton("icons/stat_profit", ToggleChart, "Chart: buyers at every price.");
                chart.name = "price-chart";
                head.Add(chart);
                if (why != null) head.Add(Kit.Why(why));
            }
            else
            {
                string[] names = { "price-low", "price-mid", "price-high" };
                for (int i = 0; i < tags.Length; i++)
                {
                    int idx = i;
                    var c = new Kit.PicCard("icons/stat_price", Game.Money(tags[i]), null, () => { for (int k = 0; k < _tags.Count; k++) _tags[k].Selected = k == idx; Set(tags[idx]); }, false, Layout.Compact ? 48 : 72);
                    c.name = names[Mathf.Min(i, 2)];
                    c.Title.style.fontSize = t.FsBig;
                    c.Pic.style.scale = new Scale(Vector3.one * (i == 0 ? 0.72f : i == 1 ? 0.95f : 1.2f));   // a small, a middle and a big price
                    c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                    if (i > 0) c.style.marginLeft = t.Gap;
                    _tags.Add(c);
                    head.Add(c);
                }
            }

            var well = Kit.Well(t.Gap);
            well.name = "price-crowd";   // the lesson lights it
            well.style.marginTop = t.Gap;
            well.style.flexGrow = 1;
            Add(well);
            _people = new VisualElement();
            _people.style.flexGrow = 1;
            _people.style.justifyContent = Justify.SpaceAround;
            well.Add(_people);
            // ten heads and the number behind them fill the width
            float size = Mathf.Clamp((width - 2 * t.Gap - (Layout.Compact ? 92 : 130)) / 7.84f, 22, Layout.Compact ? (now >= 0 ? 46 : tags != null ? 44 : 58) : 64);
            if (now >= 0)
            {
                var r0 = Row(_people, 0);
                _crowdNow = new SellCrowd(10, size);
                _crowdNow.style.opacity = 0.7f;
                r0.Add(_crowdNow);
                _unitsNowL = Num(r0, Theme.FsSmall, Theme.TextDim);
            }
            var r1 = Row(_people, now >= 0 ? t.GapS : 0);
            _crowd = new SellCrowd(10, size);
            r1.Add(_crowd);
            _unitsL = Num(r1, Theme.Fs, Theme.Text);
            var r2 = Row(_people, t.GapS);
            float coin = Mathf.Clamp(size * 0.7f, 20, 36);
            _coins = new SellRow("icons/cash", Coins, coin);
            r2.Add(_coins);
            _lossPic = Kit.Pic("icons/state_bad", coin);
            r2.Add(_lossPic);
            var money = new VisualElement();
            money.style.marginLeft = t.Gap;
            _totalL = Kit.Display("", Theme.Fs, Theme.Lime, true);
            _totalL.style.whiteSpace = WhiteSpace.NoWrap;
            _eachL = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            _eachL.style.whiteSpace = WhiteSpace.NoWrap;
            money.Add(_totalL); money.Add(_eachL);
            r2.Add(money);

            _chart = new VisualElement();
            _chart.style.display = DisplayStyle.None;
            _chart.style.paddingTop = t.FsTiny + 6;   // the top unit label is drawn above the plot
            _chart.style.paddingBottom = 20;
            Curve = new ProductPriceCurve { PMin = min, PMax = max, UnitCost = unitCost, Price = price };
            Curve.style.height = Layout.Compact ? Mathf.Clamp(Layout.Safe.height - 260, 84, 160) : 240;
            Curve.OnPrice = v => Set(v);
            Kit.Hit(Curve);
            _chart.Add(Curve);
            well.Add(_chart);
        }

        private static VisualElement Row(VisualElement host, float top)
        {
            var r = SellUi.Flex();
            r.style.marginTop = top;
            host.Add(r);
            return r;
        }

        private static Label Num(VisualElement row, int size, Color c)
        {
            var l = Kit.Display("", size, c, true);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginLeft = Theme.T.Gap;
            row.Add(l);
            return l;
        }

        /// <summary>Shows which of the price tags is chosen (after the sheet was filled again).</summary>
        public void MarkTag(double price)
        {
            foreach (var t in _tags) t.Selected = t.Title.text == Game.Money(price);
        }

        public void ToggleChart()
        {
            bool chart = _chart.style.display == DisplayStyle.None;
            _chart.style.display = chart ? DisplayStyle.Flex : DisplayStyle.None;
            _people.style.display = chart ? DisplayStyle.None : DisplayStyle.Flex;
            Tween.FadeIn(chart ? _chart : _people, 0.16f);
        }

        /// <summary>Units a week at each price; also: a second, dimmer line (the first week).</summary>
        public void SetDemand(double[] prices, double[] units, double[] also = null)
        {
            _prices = prices; _units = units;
            Curve.SetData(prices, units, also ?? new double[0]);
            // a full crowd is what a price just above cost would bring; a full row of coins is the best this phone can earn
            double floor = _unitCost / (1 - Defs.ChannelCut) * 1.1, top = 1, best = 1;
            for (int i = 0; i < prices.Length; i++)
            {
                if (prices[i] >= floor) top = Math.Max(top, units[i]);
                best = Math.Max(best, units[i] * Each(prices[i]));
            }
            _perHead = Math.Max(1, top / _crowd.Count);
            _bestProfit = best;
            Paint();
        }

        private double Each(double price) { return price * (1 - Defs.ChannelCut) - _unitCost; }

        public double UnitsAt(double price) { return _prices.Length == 0 ? 0 : Curve.Interp(_units, price); }

        private int Heads(double u) { return u <= 0 ? 0 : Math.Max(1, (int)Math.Round(u / _perHead)); }

        /// <summary>A new price from any of the controls.</summary>
        public void Set(double v)
        {
            v = Math.Max(_min, Math.Min(_max, Math.Round(v)));
            bool same = Math.Abs(v - Price) < 0.5;
            Price = v;
            if (!same) Sfx.Tick(0.9f + 0.3f * (float)((v - _min) / Math.Max(1, _max - _min)));
            Paint();
            OnPrice?.Invoke(v);
        }

        private void Paint()
        {
            _stepper?.SetValueWithoutNotify((float)Price);
            Curve.Price = Price;
            Curve.Redraw();
            double u = UnitsAt(Price), each = Each(Price), total = u * each;
            _crowd.Set(Heads(u));
            _unitsL.text = Game.Units(u) + " a week";
            if (_crowdNow != null)
            {
                double un = UnitsAt(_now);
                _crowdNow.Set(Heads(un));
                _unitsNowL.text = "now " + Game.Units(un);
            }
            bool loss = each < 0;
            _lossPic.style.display = loss ? DisplayStyle.Flex : DisplayStyle.None;
            _coins.style.display = loss ? DisplayStyle.None : DisplayStyle.Flex;
            _coins.Set(Coins * Math.Max(0, total) / _bestProfit);
            _totalL.text = Game.Money(total) + " a week";
            _totalL.style.color = loss ? Theme.Red : Theme.Lime;
            _eachL.text = Game.Money(each) + " each";
        }
    }

    /// <summary>Advertising as four pictures (none, flyers, posters, billboards), a stepper for exact sums and the reach it buys.</summary>
    public sealed class SellAdsBoard : VisualElement
    {
        private static readonly double[] Pictures = { 0, 4000, 12000, 24000 };   // the sums ArtKeys.Ads knows
        private static readonly string[] Names = { "None", "Flyers", "Posters", "Billboards" };
        private readonly List<Kit.PicCard> _cards = new List<Kit.PicCard>();
        private readonly Kit.Stepper _stepper;
        private readonly Kit.PicProgress _reach;
        private readonly double _demand;
        private readonly Action<double> _set;
        private readonly int _band, _week;
        private double _v;

        /// <summary>The picture of a weekly sum in a band: a mouse, flyers, posters or a billboard.</summary>
        public static string Pic(double perWeek, int band, int week) { return ArtKeys.Ads(Pictures[SellAds.Campaign(perWeek, band, week)]); }

        public SellAdsBoard(double perWeek, int band, int week, Action<double> set)
        {
            _v = perWeek; _set = set; _band = band; _week = week;
            _demand = ProductsMath.Demand(band, week);
            var t = Theme.T;
            var row = SellUi.Flex(true, Align.Stretch);
            for (int i = 0; i < Names.Length; i++)
            {
                double s = SellAds.Cost(i, band, week);
                var c = new Kit.PicCard(ArtKeys.Ads(Pictures[i]), Names[i], s > 0 ? Game.Money(s) + " a week" : "Free", () => Set(s));
                c.name = "ads-" + i;
                c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                if (i > 0) c.style.marginLeft = t.Gap;
                _cards.Add(c);
                row.Add(c);
            }
            Add(row);
            var well = Kit.Well(t.Gap);
            well.style.marginTop = t.Gap;
            well.style.flexDirection = FlexDirection.Row;
            well.style.alignItems = Align.Center;
            float most = (float)SellAds.Most(band, week), step = most > 100_000 ? 5000 : 500;
            _stepper = new Kit.Stepper((float)perWeek, 0, Mathf.Max(most, (float)perWeek), step, v => Game.Money(v), v => Set(Math.Round(v / 500) * 500), 0, Layout.Compact ? 80 : 100);
            _stepper.name = "ads-stepper";
            well.Add(_stepper);
            _reach = new Kit.PicProgress("icons/stat_reach", Theme.Teal, "");
            _reach.style.flexGrow = 1; _reach.style.marginLeft = t.Gap;
            well.Add(_reach);
            well.Add(Kit.Why(() => "New people who hear about it each week because of the ads. Every extra dollar brings a little less: the bar ends at 4% a week. The next $1k would add "
                + ProductsMath.Pct(ProductsMath.NextThousand(_v, _demand), "0.00") + ". You pay every week it is on sale. After half a year, ads also keep people from forgetting it."));
            Add(well);
            Paint();
            Tutorial.Intro.Show("i_ads");
        }

        private void Set(double v)
        {
            if (Math.Abs(v - _v) < 1) return;
            _v = v;
            Paint();
            _set(v);
        }

        private void Paint()
        {
            _stepper.SetValueWithoutNotify((float)_v);
            for (int i = 0; i < _cards.Count; i++) _cards[i].Selected = i == SellAds.Campaign(_v, _band, _week);
            double p = ProductsMath.PMkt(_v, _demand);
            _reach.Set((float)(p / 0.04), "+" + ProductsMath.Pct(p, "0.0") + " a week");
        }
    }
}
