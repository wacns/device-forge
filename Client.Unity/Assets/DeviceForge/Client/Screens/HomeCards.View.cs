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
    public static partial class HomeCards
    {
        /// <summary>Builds the Home column into <paramref name="host"/> once (a fresh view each call).</summary>
        public static void Build(VisualElement host, Game g, Shell shell)
        {
            var v = new HomeCardsView(shell);
            v.Mount(host);
            v.Refresh(g);
        }

        // ---------------------------------------------------------------- shared bits

        internal static VisualElement Header(string title, Color accent, Shell shell, ScreenId? open, string openText = "Open")
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginBottom = Theme.Sp(10);
            row.style.minHeight = 22;
            var bar = new VisualElement();
            bar.style.width = 3; bar.style.height = 14; bar.style.backgroundColor = accent; bar.style.marginRight = 8;
            Kit.Radius(bar, 1.5f);
            row.Add(bar);
            row.Add(Kit.Caps(title, accent));
            row.Add(Kit.Spacer());
            if (open.HasValue)
            {
                var id = open.Value;
                var link = new VisualElement();
                link.style.flexDirection = FlexDirection.Row;
                link.style.alignItems = Align.Center;
                link.AddToClassList("df-row");
                link.style.paddingTop = 2; link.style.paddingBottom = 2; link.style.paddingLeft = 8; link.style.paddingRight = 6;
                // a 44 u hit on touch classes: the header row grows to it and gives up its bottom margin
                if (!Layout.Wide || Layout.Touch)
                {
                    link.style.minHeight = Theme.T.MinTarget; link.style.minWidth = Theme.T.MinTarget;
                    link.style.marginRight = -6;
                    row.style.marginBottom = 0;
                    row.style.marginTop = -6;
                }
                else link.style.minHeight = Layout.MinTarget;   // mouse on Wide: the 24 u floor
                link.Add(Kit.Display(openText, Theme.FsTiny, Theme.TextDim));
                var ic = new Icon(IconKind.Arrow, 14, Theme.TextDim);
                ic.style.marginLeft = 4;
                link.Add(ic);
                Kit.Click(link, () => shell.Show(id));
                row.Add(link);
            }
            return row;
        }

        /// <summary>A small rounded square with an icon, tinted by its colour: the leading mark of a row.</summary>
        internal static VisualElement Badge(IconKind icon, Color c, float size = 30)
        {
            var b = new VisualElement();
            b.style.width = size; b.style.height = size; b.style.flexShrink = 0;
            b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
            b.style.backgroundColor = new Color(c.r, c.g, c.b, 0.13f);
            Kit.Border(b, new Color(c.r, c.g, c.b, 0.30f));
            Kit.Radius(b, 8);
            b.Add(new Icon(icon, size * 0.6f, c));
            return b;
        }

        /// <summary>A fuse: a thin bar that burns down to the deadline, amber, then red in the last week.</summary>
        internal static Kit.Bar Fuse(int weeksLeft, int total)
        {
            var bar = new Kit.Bar(weeksLeft <= 1 ? Theme.Red : Theme.Amber, 4);
            bar.SetValue(total <= 0 ? 0 : Mathf.Clamp01((float)weeksLeft / total));
            return bar;
        }

        internal static string Weeks(int n) { return n == 1 ? "1 wk" : n + " wks"; }

        internal static Label Gap(Label l, float left) { l.style.marginLeft = left; return l; }
    }

    /// <summary>
    /// The right column of Home: cards that build once and update in place. A card rebuilds only when
    /// its structure changes (a product appears, an offer closes); otherwise its numbers roll.
    /// </summary>
    public sealed class HomeCardsView
    {
        private readonly Shell _shell;
        private readonly List<HomeCard> _cards = new List<HomeCard>();
        private bool _first = true;
        private Game _game;

        public HomeCardsView(Shell shell)
        {
            _shell = shell;
            _cards.Add(new StepsCard());
            _cards.Add(new DilemmaCard());
            _cards.Add(new ExpoCard());
            _cards.Add(new OnSaleCard());
            _cards.Add(new ResearchCard());
            _cards.Add(new OffersCard());
            _cards.Add(new CompanyCard());
            foreach (var c in _cards) c.Shell = shell;
        }

        public void Mount(VisualElement host)
        {
            foreach (var c in _cards)
            {
                c.Root.style.marginBottom = Theme.T.Gap;
                host.Add(c.Root);
            }
            _first = true;
        }

        public void Refresh(Game g)
        {
            if (g == null) return;
            if (!ReferenceEquals(g, _game))
            {
                // a new or loaded game: every card rebuilds from it (no rows may hold the old one)
                _game = g;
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

        /// <summary>Replays the entrance (when Home is shown again).</summary>
        public void Replay() { _first = true; }
    }

    /// <summary>A Home card: Fill builds its rows and registers updaters; Sig says when to rebuild.</summary>
    public abstract class HomeCard
    {
        public Shell Shell;
        public readonly VisualElement Root;
        protected readonly List<Action<Game>> Up = new List<Action<Game>>();
        private string _sig;

        protected HomeCard()
        {
            Root = Kit.Card(16);
            Root.style.flexShrink = 0;
        }

        public virtual bool Visible(Game g) { return true; }

        /// <summary>Forces a rebuild on the next refresh.</summary>
        public void Reset() { _sig = null; Root.Clear(); Up.Clear(); }
        protected abstract string Sig(Game g);
        protected abstract void Fill(VisualElement card, Game g);

        /// <summary>Returns true when the card was rebuilt (not on the first build).</summary>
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

        protected static VisualElement Row(float gap = 10)
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        protected static T Ml<T>(T e, float m) where T : VisualElement { e.style.marginLeft = m; return e; }
        protected static T Mt<T>(T e, float m) where T : VisualElement { e.style.marginTop = m; return e; }
    }

    // ==================================================================== What now

    internal sealed class StepsCard : HomeCard
    {
        private List<HomeStep> _steps;

        protected override string Sig(Game g)
        {
            _steps = HomeCards.Steps(g);
            var parts = new List<string>();
            foreach (var s in _steps) parts.Add(s.Id ?? s.Text);
            return string.Join("|", parts.ToArray());
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-steps";
            card.Add(HomeCards.Header("What now", Theme.Amber, Shell, null));
            for (int i = 0; i < _steps.Count; i++)
            {
                var s = _steps[i];
                var r = new VisualElement();
                r.AddToClassList("df-row");
                r.style.paddingLeft = 6; r.style.paddingRight = 6; r.style.paddingTop = Layout.Compact ? 4 : 7; r.style.paddingBottom = Layout.Compact ? 4 : 7;
                r.style.marginLeft = -6; r.style.marginRight = -6;
                r.Add(HomeCards.Badge(s.Icon, s.Color, 28));
                var l = Kit.Text(s.Text, Theme.FsSmall, i == 0 ? Theme.Text : Theme.Hex(0xC9D0D8));
                l.style.marginLeft = Theme.Sp(12) + 2; l.style.flexShrink = 1; l.style.flexGrow = 1;
                r.Add(l);
                var go = new Icon(IconKind.Arrow, 16, Theme.TextFaint);
                go.style.marginLeft = 8;
                r.Add(go);
                int idx = i;
                Up.Add(gg => { if (idx < _steps.Count) l.text = _steps[idx].Text; });
                var step = s;
                r.RegisterCallback<PointerEnterEvent>(_ => go.SetColor(Theme.Amber));
                r.RegisterCallback<PointerLeaveEvent>(_ => go.SetColor(Theme.TextFaint));
                Kit.Click(r, () =>
                {
                    if (step.Action != null) step.Action(Shell); else Shell.Show(step.Screen);
                });
                Kit.Tip(r, () => idx < _steps.Count ? _steps[idx].Tip : null);
                card.Add(r);
            }
        }
    }

    // ==================================================================== Dilemmas

    internal sealed class DilemmaCard : HomeCard
    {
        public override bool Visible(Game g) { return g.S.Dilemmas.Count > 0; }

        protected override string Sig(Game g)
        {
            var parts = new List<string>();
            foreach (var d in g.S.Dilemmas) parts.Add(d.Id.ToString());
            return string.Join(",", parts.ToArray());
        }

        private static string TypeName(int t)
        {
            switch ((DilemmaType)t)
            {
                case DilemmaType.DefectStory: return "Defect story";
                case DilemmaType.CrunchRequest: return "Crunch request";
                case DilemmaType.ExamPromo: return "Exam-season promo";
                default: return "A decision";
            }
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-dilemmas";
            card.style.borderLeftWidth = 3; card.style.borderLeftColor = Theme.Warn;
            card.Add(HomeCards.Header(g.S.Dilemmas.Count == 1 ? "A decision is waiting" : g.S.Dilemmas.Count + " decisions are waiting", Theme.Warn, Shell, null));
            bool firstRow = true;
            foreach (var d in g.S.Dilemmas)
            {
                int id = d.Id;
                int left = Math.Max(0, d.Deadline - g.S.Week);
                int total = Math.Max(1, d.Deadline - d.CreatedWeek);
                var box = new VisualElement();
                if (!firstRow) { box.style.marginTop = 12; box.style.paddingTop = 12; box.style.borderTopWidth = 1; box.style.borderTopColor = Theme.Hairline; }
                firstRow = false;
                var top = Row();
                top.Add(HomeCards.Badge(IconKind.Warn, Theme.Warn, 28));
                var title = Kit.Strong(TypeName(d.Type), Theme.Fs);
                title.style.marginLeft = 12;
                title.style.flexShrink = 1; title.style.minWidth = 0;   // the fuse keeps its width; a long name wraps
                title.style.flexGrow = 1; title.style.whiteSpace = WhiteSpace.Normal;
                top.Add(title);
                var fuseCol = new VisualElement();
                fuseCol.style.width = 92;
                fuseCol.style.marginLeft = 8;
                fuseCol.style.flexShrink = 0;
                var fl = Kit.Display("", Theme.FsTiny, Theme.TextDim);
                fl.style.unityTextAlign = TextAnchor.MiddleRight;
                fuseCol.Add(fl);
                var fuse = Mt(HomeCards.Fuse(left, total), 4);
                fuseCol.Add(fuse);
                var dd = d;
                Up.Add(gg =>
                {
                    int n = Math.Max(0, dd.Deadline - gg.S.Week);
                    fl.text = n == 0 ? "this week" : HomeCards.Weeks(n) + " left";
                    fl.style.color = n <= 1 ? Theme.Red : Theme.TextDim;
                    fuse.SetValue((float)n / total);
                    fuse.SetColor(n <= 1 ? Theme.Red : Theme.Amber);
                });
                Kit.Tip(fuseCol, () => "Decide by " + Game.DateString(d.Deadline) + ". If you do not, the last option is chosen for you.");
                top.Add(fuseCol);
                box.Add(top);
                var text = Kit.Text(d.Text, Theme.FsSmall, Theme.Hex(0xC9D0D8));
                text.style.marginTop = 8; text.style.marginLeft = Layout.Compact ? 0 : 40;
                box.Add(text);
                var opts = g.DilemmaOptions(d);
                var bottom = Row();
                bottom.style.marginTop = 10; bottom.style.marginLeft = Layout.Compact ? 0 : 40;
                var names = new List<string>();
                foreach (var o in opts) names.Add(o.Label);
                var ol = Kit.Dim(string.Join("  ·  ", names.ToArray()), Theme.FsTiny);
                ol.style.flexShrink = 1;
                bottom.Add(ol);
                bottom.Add(Kit.Spacer());
                var btn = Kit.Button("Decide", () => OpenDilemma(Shell, id), Kit.BtnKind.Primary, true);
                btn.style.marginLeft = 10;
                bottom.Add(btn);
                box.Add(bottom);
                card.Add(box);
            }
        }

        /// <summary>The dilemma desk's own modal when it exists; otherwise a plain list of the options.</summary>
        internal static void OpenDilemma(Shell shell, int id)
        {
            if (Flows.OpenDilemma != null) { Flows.OpenDilemma(shell, id); return; }
            var g = Session.G;
            if (g == null) return;
            Dilemma d = null;
            foreach (var x in g.S.Dilemmas) if (x.Id == id) d = x;
            if (d == null) return;
            var col = Kit.Col(12);
            col.Add(Kit.Caps(TypeName(d.Type), Theme.Warn));
            col.Add(Kit.Text(d.Text));
            VisualElement modal = null;
            var opts = g.DilemmaOptions(d);
            for (int i = 0; i < opts.Count; i++)
            {
                int idx = i;
                var o = opts[i];
                var r = new VisualElement();
                r.AddToClassList("df-row");
                Kit.Border(r, Theme.Hairline);
                r.style.marginTop = 8;
                var c = Kit.Col(2);
                c.style.flexShrink = 1;
                c.Add(Kit.Strong(o.Label));
                c.Add(Kit.Dim(o.Detail, Theme.FsSmall));
                r.Add(c);
                r.Add(Kit.Spacer());
                if (o.Cost > 0) r.Add(Kit.Chip(Game.Money(o.Cost), Theme.Amber));
                if (o.Odds < 1) r.Add(Ml(Kit.Chip((o.Odds * 100).ToString("0") + "%", Theme.Warn), 6));
                Kit.Hit(r);
                r.RegisterCallback<ClickEvent>(_ =>
                {
                    if (Kit.ConsumeSwallow(r)) return;
                    Sfx.Stamp();
                    g.ChooseDilemma(id, idx);
                    shell.CloseModal(modal);
                    Session.Changed();
                });
                col.Add(r);
            }
            modal = shell.OpenModal(col, 720);
        }
    }

    // ==================================================================== Expo

    internal sealed class ExpoCard : HomeCard
    {
        public override bool Visible(Game g) { return g.S.ExpoInviteOpen; }
        protected override string Sig(Game g) { return g.Year + ":" + g.CanSpend(StandCost(g, 0)) + ":" + g.CanSpend(StandCost(g, 1)); }

        /// <summary>What Game.BuyExpoStand charges.</summary>
        internal static double StandCost(Game g, int size) { return g.ExpoStandCost(size); }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-expo";
            card.style.borderLeftWidth = 3; card.style.borderLeftColor = Theme.Amber;
            var head = HomeCards.Header("Pocket Expo " + g.Year, Theme.Amber, Shell, null);
            var due = Kit.Display("", Theme.FsTiny, Theme.TextDim);
            head.Add(due);
            Up.Add(gg =>
            {
                int n = Math.Max(0, 39 - gg.WeekOfYear);
                due.text = n == 0 ? "decide this week" : "decide by wk 39 · " + HomeCards.Weeks(n);
                due.style.color = n <= 1 ? Theme.Red : Theme.TextDim;
            });
            card.Add(head);
            card.Add(Kit.Text("A stand puts everything you have on sale in front of buyers in week 40. Only stand holders can win the jury awards in week 51.", Theme.FsSmall, Theme.Hex(0xC9D0D8)));
            var tiles = Row();
            tiles.style.marginTop = 12;
            tiles.style.alignItems = Align.Stretch;
            tiles.Add(Tile(g, 0, "Small stand", 3));
            tiles.Add(Ml(Tile(g, 1, "Large stand", 8), Theme.T.Gap));
            card.Add(tiles);
            var skip = Kit.Button("Skip this year", () =>
            {
                g.SkipExpo();
                Shell.Toast("No stand at the Pocket Expo this year.", Theme.TextDim, IconKind.Trophy);
                Session.Changed();
            }, Kit.BtnKind.Ghost, true);
            skip.style.alignSelf = Align.FlexEnd;
            skip.style.marginTop = 8;
            card.Add(skip);
        }

        private VisualElement Tile(Game g, int size, string name, int awareness)
        {
            double cost = StandCost(g, size);
            bool can = g.CanSpend(cost);
            var t = new VisualElement();
            t.AddToClassList("df-card");
            t.AddToClassList("df-card--hover");
            t.style.flexGrow = 1; t.style.flexBasis = 0;
            Kit.Pad(t, Layout.Compact ? 10 : 12);
            t.style.backgroundColor = Theme.Raised;
            t.Add(Kit.Caps(name));
            var price = Kit.Display(Game.Money(cost), Theme.FsBig, can ? Theme.Text : Theme.TextFaint, true);
            price.style.marginTop = 4;
            t.Add(price);
            var eff = Row();
            eff.style.marginTop = 6;
            eff.Add(Kit.Chip("+" + awareness + " awareness", Theme.Lime));
            t.Add(eff);
            Kit.Tip(t, () => can
                ? "Every product on sale gains " + awareness + " points of awareness in week 40, and your devices launched this year become eligible for the awards."
                : "Not enough cash: this would take you past the overdraft floor (" + Game.Money(g.OverdraftFloor) + ").");
            Kit.Hit(t);
            t.RegisterCallback<ClickEvent>(_ =>
            {
                if (Kit.ConsumeSwallow(t)) return;
                string err;
                if (g.BuyExpoStand(size, out err))
                {
                    Sfx.Stamp();
                    Shell.Toast("Booked a " + name.ToLowerInvariant() + " at the Pocket Expo " + g.Year + " (" + Game.Money(cost) + ").", Theme.Amber, IconKind.Trophy);
                    Session.Changed();
                }
                else { Sfx.Error(); Tween.Shake(t); Shell.Toast(err, Theme.Red, IconKind.Warn); }
            });
            return t;
        }
    }

    // ==================================================================== On sale

    internal sealed class OnSaleCard : HomeCard
    {
        private static List<Product> Lines(Game g)
        {
            var list = new List<Product>();
            foreach (var p in g.S.Products) if (p.Owner < 0 && g.OnSale(p)) list.Add(p);
            return list;
        }

        protected override string Sig(Game g)
        {
            var parts = new List<string>();
            foreach (var p in Lines(g)) parts.Add(p.Id + ":" + p.Stage);
            return "s" + string.Join(",", parts.ToArray());
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-onsale";
            var lines = Lines(g);
            card.Add(HomeCards.Header(lines.Count == 0 ? "On sale" : "On sale · " + lines.Count, Theme.Lime, Shell, ScreenId.Products, "Products"));
            if (lines.Count == 0)
            {
                bool any = false;
                foreach (var p in g.S.Products) if (p.Owner < 0) any = true;
                card.Add(Kit.Dim(any ? "Nothing on sale yet. A launched device goes on sale the week its first batch lands."
                                     : "Nothing on sale yet. Your first device starts on the Bench.", Theme.FsSmall));
                return;
            }
            bool first = true;
            foreach (var p in lines)
            {
                var row = ProductRow(g, p);
                if (!first) { row.style.marginTop = 8; row.style.paddingTop = 10; row.style.borderTopWidth = 1; row.style.borderTopColor = Theme.Hairline; }
                first = false;
                card.Add(row);
            }
        }

        private VisualElement ProductRow(Game g, Product p)
        {
            int pid = p.Id;
            var box = new VisualElement();
            box.AddToClassList("df-row");
            box.style.flexDirection = FlexDirection.Column;
            box.style.alignItems = Align.Stretch;
            box.style.marginLeft = -8; box.style.marginRight = -8; box.style.paddingLeft = 8; box.style.paddingRight = 8;
            box.style.paddingTop = 6; box.style.paddingBottom = 8;
            Kit.Click(box, () =>
            {
                Session.SelectedProductId = pid;
                if (Flows.OpenProduct != null) Flows.OpenProduct(Shell, pid); else Shell.Show(ScreenId.Products);
            });
            // On touch a tap opens the product, so the per-figure tips fold into one row tip (long-press). LAYOUT §5.2
            bool touch = Layout.Touch;
            if (touch) Kit.Tip(box, () => RowTip(g, p));

            // line 1: shell colour, name, review, units a week
            var top = Row();
            var shell = Theme.Shells[Mathf.Clamp(p.Design != null ? p.Design.ShellColor : 0, 0, Theme.Shells.Length - 1)];
            var swatch = new VisualElement();
            swatch.style.width = 10; swatch.style.height = 22; swatch.style.backgroundColor = shell;
            Kit.Radius(swatch, 3);
            Kit.Border(swatch, new Color(1, 1, 1, 0.18f));
            top.Add(swatch);
            top.Add(Ml(Kit.Strong(p.Name, Theme.Fs), 10));
            if (p.Review != null)
            {
                var rc = Kit.Chip(p.Review.R.ToString("0.0"), Theme.RatingColor(p.Review.R));
                rc.style.marginLeft = 10;
                if (!touch) Kit.Tip(rc, () => "Launch review " + p.Review.R.ToString("0.0") + ". Shelf appeal now " + p.Reff.ToString("0.0") + ": it slides as newer devices raise the bar in its band.");
                top.Add(rc);
            }
            if (p.Stage == (int)ProductStage.Clearance) top.Add(Ml(Kit.Chip("Clearance", Theme.Warn), 6));
            top.Add(Kit.Spacer());
            var units = Kit.Display("0", 22, Theme.Text, true);
            top.Add(units);
            top.Add(Ml(Kit.Dim("/wk", Theme.FsTiny), 4));
            if (!touch) Kit.Tip(units, () => UnitsTip(g, p));
            box.Add(top);

            // line 2: sparkline, stock gauge and price
            var mid = Row();
            mid.style.marginTop = 8;
            var spark = new LineChart { Color = Theme.Company(g.S.CompanyColor), Area = true, LineWidth = 2, Min = 0 };
            spark.style.width = Layout.Compact ? 84 : Layout.Regular ? 110 : 150; spark.style.height = 34; spark.style.flexShrink = 0;
            if (!touch) Kit.Tip(spark, () => "Weekly units for the last " + Math.Min(12, p.Weekly.Count) + " weeks.");
            mid.Add(spark);
            var stockCol = new VisualElement();
            stockCol.style.flexGrow = 1; stockCol.style.flexShrink = 1; stockCol.style.marginLeft = Theme.Sp(16) + 2;
            var stockText = Kit.Text("", Theme.FsSmall, Theme.Text);
            stockCol.Add(stockText);
            var stockBar = new Kit.Bar(Theme.Lime, 5);
            stockBar.style.marginTop = 5;
            stockCol.Add(stockBar);
            if (!touch) Kit.Tip(stockCol, () => StockTip(g, p));
            mid.Add(stockCol);
            var price = Kit.Display(Game.Money(p.Price), Theme.Fs, Theme.TextDim);
            price.style.marginLeft = Theme.Sp(14);
            price.style.flexShrink = 0;
            if (!touch) Kit.Tip(price, () => PriceTip(p));
            mid.Add(price);
            box.Add(mid);

            int shownUnits = -1;
            int sparkCount = -1;
            Up.Add(gg =>
            {
                int last = p.Weekly.Count > 0 ? p.Weekly[p.Weekly.Count - 1] : 0;
                if (shownUnits < 0) units.text = Game.Units(last);
                else if (last != shownUnits) Tween.Count(units, shownUnits, last, v => Game.Units(Math.Round(v)), units);
                shownUnits = last;

                var vals = new List<float>();
                for (int i = Math.Max(0, p.Weekly.Count - 12); i < p.Weekly.Count; i++) vals.Add(p.Weekly[i]);
                if (vals.Count == 1) vals.Insert(0, 0);
                if (vals.Count >= 2 && p.Weekly.Count != sparkCount)
                {
                    spark.Set(vals);
                    if (sparkCount < 0) spark.Animate();
                    sparkCount = p.Weekly.Count;
                }

                double wos = gg.WeeksOfStock(p);
                bool incoming = p.Batches.Count > 0;
                int lead = gg.LeadTime(10000, false);
                bool known = p.Weekly.Count > 0 && wos < 90;
                Color c = Theme.Lime;
                if (p.Stock <= 0) c = Theme.Red;
                else if (known && wos < lead && !incoming) c = Theme.Red;
                else if (known && wos < lead + 2 && !incoming) c = Theme.Warn;
                string txt = p.Stock <= 0 ? "Sold out" : Game.Units(p.Stock) + " in stock";
                if (p.Stock > 0 && known) txt += " · " + wos.ToString(wos < 10 ? "0.0" : "0") + " wks";
                if (incoming)
                {
                    int next = int.MaxValue;
                    foreach (var b in p.Batches) next = Math.Min(next, b.ArrivalWeek);
                    txt += " · batch in " + HomeCards.Weeks(Math.Max(0, next - gg.S.Week));
                }
                stockText.text = txt;
                stockText.style.color = c == Theme.Lime ? Theme.Text : c;
                stockBar.SetColor(c);
                stockBar.SetValue(p.Stock <= 0 ? 0 : known ? (float)(wos / 12.0) : 1f);
            });
            return box;
        }
        private static string UnitsTip(Game g, Product p)
        {
            string t = "Units sold last week. Average over 4 weeks: " + Game.Units(g.AvgUnits(p, 4)) + ".";
            if (p.PeakWeek >= 0) t += " Best week: " + Game.Units(p.PeakUnits) + " (" + Game.DateString(p.PeakWeek) + ").";
            t += " " + Game.Units(p.Units) + " sold in all for " + Game.Money(p.Revenue) + ".";
            return t;
        }

        private static string StockTip(Game g, Product p)
        {
            double wos = g.WeeksOfStock(p);
            string t = Game.Units(p.Stock) + " units on hand";
            if (p.Weekly.Count > 0 && wos < 90) t += ", about " + wos.ToString("0.0") + " weeks at the current rate";
            t += ". A restock of 10k takes " + HomeCards.Plural(g.LeadTime(10000, false), "week") + ".";
            foreach (var b in p.Batches) t += " " + Game.Units(b.Units) + " arrive " + Game.DateString(b.ArrivalWeek) + ".";
            if (p.BulkReserved > 0) t += " " + Game.Units(p.BulkReserved) + " are promised to a bulk order.";
            return t;
        }

        private static string PriceTip(Product p)
        {
            return "Shelf price " + Game.Money(p.Price) + ". Unit cost " + Game.Money(p.UnitCost) + ", so about " + Game.Money(p.Price * (1 - Defs.ChannelCut) - p.UnitCost) + " margin a unit after the retailer's cut.";
        }

        /// <summary>Touch: everything the per-figure hover tips say, in one long-press tip on the row.</summary>
        private static string RowTip(Game g, Product p)
        {
            string t = p.Name + ". ";
            if (p.Review != null) t += "Launch review " + p.Review.R.ToString("0.0") + "; shelf appeal now " + p.Reff.ToString("0.0") + ". ";
            return t + UnitsTip(g, p) + " " + StockTip(g, p) + " " + PriceTip(p) + " Tap to open it.";
        }
    }

    // ==================================================================== Research bays

    internal sealed class ResearchCard : HomeCard
    {
        protected override string Sig(Game g)
        {
            var parts = new List<string>();
            foreach (var b in g.S.Bays) parts.Add(b.Track + ":" + b.Tier);
            return string.Join(",", parts.ToArray());
        }

        /// <summary>Weeks left on a bay at this week's rate (shares by priority, capped at a third of the tier a week).</summary>
        internal static int Eta(Game g, Bay bay)
        {
            var td = Defs.Tier((TrackId)bay.Track, bay.Tier);
            if (td == null) return 0;
            double[] w = { 0.2, 0.3, 0.5 };
            double sum = 0;
            foreach (var b in g.S.Bays) if (b.Track >= 0) sum += w[Mathf.Clamp(b.Priority, 0, 2)];
            double rate = Math.Min(td.Rp / 3.0, g.RpPerWeek() * w[Mathf.Clamp(bay.Priority, 0, 2)] / Math.Max(0.01, sum));
            if (rate <= 0.01) return 99;
            return (int)Math.Ceiling(Math.Max(0, td.Rp - bay.RpDone) / rate);
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-research";
            var head = HomeCards.Header("Research bays", Theme.Teal, Shell, ScreenId.Research, "Research");
            var rp = Kit.Display("", Theme.FsSmall, Theme.Teal);
            rp.style.marginRight = 6; rp.style.marginLeft = 8;
            rp.style.whiteSpace = WhiteSpace.NoWrap;
            var rpLabel = rp;   // the smallest phones have no room for it beside the title (the top bar shows it too)
            head.RegisterCallback<GeometryChangedEvent>(e => rpLabel.style.display = e.newRect.width < 280 ? DisplayStyle.None : DisplayStyle.Flex);
            Kit.Tip(rp, () => "Research points a week: founder and " + g.S.Engineers + " engineers at skill " + g.S.Skill.ToString("0") + ", morale " + (g.S.Morale * 100).ToString("0") + "%.");
            head.Insert(3, rp);
            Up.Add(gg => rp.text = gg.RpPerWeek().ToString("0.0") + " RP/wk");
            card.Add(head);
            for (int i = 0; i < g.S.Bays.Count; i++)
            {
                var bay = g.S.Bays[i];
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.marginLeft = -8; row.style.marginRight = -8; row.style.paddingLeft = 8; row.style.paddingRight = 8;
                Kit.Click(row, () => { if (Shell.Current != ScreenId.Research) Shell.Show(ScreenId.Research); });
                if (i > 0) row.style.marginTop = 2;
                if (bay.Track < 0)
                {
                    row.Add(HomeCards.Badge(IconKind.Warn, Theme.Warn, 28));
                    var c = Kit.Col(2);
                    c.style.marginLeft = Theme.Sp(12) + 2; c.style.flexGrow = 1; c.style.flexShrink = 1;
                    c.Add(Kit.Strong("Bay " + (i + 1) + " is idle", Theme.FsSmall, Theme.Warn));
                    c.Add(Kit.Dim("Research points are lost until it has a project.", Theme.FsTiny));
                    row.Add(c);
                    // the whole row opens Research; the button is the visible affordance (its click bubbles to the row)
                    var choose = Kit.Button("Choose", () => { if (Shell.Current != ScreenId.Research) Shell.Show(ScreenId.Research); }, Kit.BtnKind.Normal, true);
                    choose.style.flexShrink = 0;
                    row.Add(choose);
                    card.Add(row);
                    continue;
                }
                var td = Defs.Tier((TrackId)bay.Track, bay.Tier);
                var track = Defs.Track((TrackId)bay.Track);
                row.Add(HomeCards.Badge(IconKind.Flask, Theme.Teal, 28));
                var col = new VisualElement();
                col.style.marginLeft = Theme.Sp(12) + 2; col.style.flexGrow = 1; col.style.flexShrink = 1;
                var line = Row();
                line.Add(Kit.Strong(td != null ? td.Name : track.Name, Theme.FsSmall));
                line.Add(Ml(Kit.Dim(Layout.Compact ? "T" + bay.Tier : track.Name + " · tier " + bay.Tier, Theme.FsTiny), 8));
                line.Add(Kit.Spacer());
                var pct = Kit.Display("", Theme.FsSmall, Theme.Teal, true);
                line.Add(pct);
                col.Add(line);
                var bar = new Kit.Bar(Theme.Teal, 6);
                bar.style.marginTop = 6;
                col.Add(bar);
                var sub = Row();
                sub.style.marginTop = 4;
                var rpText = Kit.Dim("", Theme.FsTiny);
                sub.Add(rpText);
                sub.Add(Kit.Spacer());
                var eta = Kit.Dim("", Theme.FsTiny);
                sub.Add(eta);
                col.Add(sub);
                row.Add(col);
                var b = bay;
                Kit.Tip(row, () => (td != null ? td.Name + ": " + td.Effect + ". " : "") + "Priority " + new[] { "low", "normal", "high" }[Mathf.Clamp(b.Priority, 0, 2)] + "; a bay takes at most a third of a tier's RP a week.");
                float shown = -1;
                Up.Add(gg =>
                {
                    float v = td != null && td.Rp > 0 ? Mathf.Clamp01((float)(b.RpDone / td.Rp)) : 0;
                    pct.text = (v * 100).ToString("0") + "%";
                    rpText.text = b.RpDone.ToString("0") + " / " + (td != null ? td.Rp : 0) + " RP";
                    int e = Eta(gg, b);
                    eta.text = e >= 99 ? "stalled" : "about " + HomeCards.Weeks(e);
                    if (shown < 0) bar.SetValue(v);
                    else if (Mathf.Abs(v - shown) > 0.001f) { float from = shown; Tween.To(0.5f, k => bar.SetValue(Mathf.Lerp(from, v, k)), Tween.OutCubic, null, 0, bar); }
                    shown = v;
                });
                card.Add(row);
            }
        }
    }

    // ==================================================================== Offers

    internal sealed class OffersCard : HomeCard
    {
        public override bool Visible(Game g) { return g.S.Offers.Count > 0; }

        protected override string Sig(Game g)
        {
            var parts = new List<string>();
            foreach (var o in g.S.Offers) parts.Add(o.Id + (o.Accepted ? "a" : "o"));
            return string.Join(",", parts.ToArray());
        }

        private static string Describe(Game g, Offer o)
        {
            var p = o.ProductId >= 0 ? g.ProductById(o.ProductId) : null;
            string name = p != null ? p.Name : "stock";
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder: return "Bulk order: " + Game.Units(o.Units) + " " + name + " at " + Game.Money(o.LastCounter) + " each";
                case OfferType.Liquidator: return "Liquidator: all " + Game.Units(o.Units) + " " + name + " at " + Game.Money(o.LastCounter) + " each";
                case OfferType.BridgeInvestor: return "Investor: " + Game.Money(o.LastCounter) + " for " + o.Units + "% of the company";
                default: return o.Counterparty;
            }
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-offers";
            int open = g.OpenOffers();
            card.Add(HomeCards.Header(open > 0 ? "Deal desk · " + open + " open" : "Deal desk", Theme.Amber, Shell, ScreenId.Offers, "Deal desk"));
            bool first = true;
            foreach (var o in g.S.Offers)
            {
                var offer = o;
                var row = new VisualElement();
                row.AddToClassList("df-row");
                row.style.marginLeft = -8; row.style.marginRight = -8; row.style.paddingLeft = 8; row.style.paddingRight = 8;
                if (!first) row.style.marginTop = 2;
                first = false;
                Kit.Click(row, () => Shell.Show(ScreenId.Offers));
                row.Add(HomeCards.Badge(o.Type == (int)OfferType.BridgeInvestor ? IconKind.Cash : IconKind.Offers, o.Accepted ? Theme.Lime : Theme.Amber, 28));
                var col = new VisualElement();
                col.style.marginLeft = Theme.Sp(12) + 2; col.style.flexGrow = 1; col.style.flexShrink = 1;
                var line = Row();
                line.Add(Kit.Strong(o.Counterparty, Theme.FsSmall));
                if (!o.Accepted) line.Add(Ml(Kit.Dim(Game.TemperamentNames[Mathf.Clamp(o.Temperament, 0, 2)], Theme.FsTiny), 8));
                line.Add(Kit.Spacer());
                if (o.Accepted)
                {
                    line.Add(Kit.Display(o.DeliverBy >= 0 ? "due " + Game.DateString(o.DeliverBy) : "agreed", Theme.FsTiny, Theme.Lime));
                }
                else
                {
                    var left = Kit.Display("", Theme.FsTiny, Theme.TextDim);
                    line.Add(left);
                    Up.Add(gg =>
                    {
                        int n = Math.Max(0, offer.Deadline - gg.S.Week);
                        left.text = n == 0 ? "expires this week" : HomeCards.Weeks(n) + " left";
                        left.style.color = n <= 1 ? Theme.Red : Theme.TextDim;
                    });
                }
                col.Add(line);
                var desc = Kit.Dim(o.Accepted ? "Delivering " + Game.Units(o.Units) + " units at " + Game.Money(o.AgreedPrice) + " each" : Describe(g, o), Theme.FsTiny);
                desc.style.marginTop = 2;
                col.Add(desc);
                if (!o.Accepted)
                {
                    var fuse = HomeCards.Fuse(Math.Max(0, o.Deadline - g.S.Week), Math.Max(1, o.Deadline - o.CreatedWeek));
                    fuse.style.marginTop = 6;
                    col.Add(fuse);
                    Up.Add(gg =>
                    {
                        int n = Math.Max(0, offer.Deadline - gg.S.Week);
                        fuse.SetValue((float)n / Math.Max(1, offer.Deadline - offer.CreatedWeek));
                        fuse.SetColor(n <= 1 ? Theme.Red : Theme.Amber);
                    });
                }
                row.Add(col);
                Kit.Tip(row, () => string.IsNullOrEmpty(offer.Why) ? Describe(Session.G, offer) : offer.Why);
                card.Add(row);
            }
        }
    }

    // ==================================================================== Company snapshot

    internal sealed class CompanyCard : HomeCard
    {
        protected override string Sig(Game g)
        {
            string why;
            return g.S.Facility + ":" + g.CanUpgradeFacility(out why) + ":" + Pip.Enabled + ":" + Layout.Class;
        }

        protected override void Fill(VisualElement card, Game g)
        {
            card.name = "home-company";
            card.Add(HomeCards.Header("Company", Theme.TextDim, Shell, ScreenId.Company, "Company"));

            // cash with its 26-week trend
            var top = Row();
            top.style.alignItems = Align.FlexEnd;
            var cashCol = Kit.Col(2);
            cashCol.Add(Kit.Caps("Cash"));
            var cash = Kit.Display("", 26, Theme.Text, true);
            cashCol.Add(cash);
            Kit.Tip(cashCol, () => "Cash " + Game.Money(Session.G.S.Cash) + ". Burn about " + Game.Money(Session.G.S.ExpenseAvg) + " a week. Overdraft floor " + Game.Money(Session.G.OverdraftFloor) + ".");
            top.Add(cashCol);
            var chart = new LineChart { Color = Theme.Lime, Area = true, LineWidth = 2, RefLine = 0, RefColor = Theme.Red };
            chart.style.flexGrow = 1; chart.style.height = 46; chart.style.marginLeft = Theme.Sp(18) + 4;
            Kit.Tip(chart, () => "Cash at the end of each of the last 26 weeks. The dashed line is zero.");
            top.Add(chart);
            card.Add(top);

            // three small figures (cut on Compact: they live on Company and Finance, LAYOUT §4.1)
            bool compact = Layout.Compact;
            Label rev = null, rp = null, team = null;
            if (!compact)
            {
                var stats = Row();
                stats.style.marginTop = 14;
                stats.style.alignItems = Align.FlexStart;
                rev = Figure(stats, Layout.Wide ? "Revenue, 52 wks" : "Revenue, yr", Theme.Text, () => "Revenue over the last 52 weeks. Lifetime: " + Game.Money(Session.G.S.Life.Revenue) + ".");
                rp = Figure(stats, "Research", Theme.Teal, () => "Research points a week from the founder and " + Session.G.S.Engineers + " engineers.");
                team = Figure(stats, "Engineers", Theme.Text, () => Session.G.S.Engineers + " engineers beside the founder, and " + HomeCards.Plural(Session.G.S.Leads.Count, "lead") + ". The " + Session.G.Facility.Name + " has room for " + Session.G.Facility.StaffCap + " engineers. Payroll " + Game.Money(Session.G.WeeklyPayroll()) + " a week.");
                card.Add(stats);
            }

            // the next facility
            var fac = g.Facility;
            var facRow = new VisualElement();
            facRow.style.marginTop = Theme.Sp(14) + 2; facRow.style.paddingTop = Theme.Sp(12) + 2;
            facRow.style.borderTopWidth = 1; facRow.style.borderTopColor = Theme.Hairline;
            var fl = Row();
            fl.Add(new Icon(IconKind.Home, 18, Theme.TextDim));
            fl.Add(Ml(Kit.Strong(fac.Name, Theme.FsSmall), 8));
            var fd = Ml(Kit.Dim(fac.Bays + (fac.Bays == 1 ? " bay" : " bays") + " · upkeep " + Game.Money(fac.WeeklyCost) + "/wk", Theme.FsTiny), 8);
            fd.style.flexShrink = 1;
            fl.Add(fd);
            fl.Add(Kit.Spacer());
            facRow.Add(fl);
            string why;
            bool canMove = g.CanUpgradeFacility(out why);
            if (g.S.Facility < Defs.Facilities.Length && g.S.Facility == 1)
            {
                var next = Defs.Facilities[g.S.Facility];
                if (canMove)
                {
                    var b = Kit.Button("Move to the " + next.Name, () => Shell.Show(ScreenId.Company), Kit.BtnKind.Primary, true);
                    if (!Layout.Wide)
                    {
                        // the column is 300 to 380 u wide: the button takes its own line
                        b.style.marginTop = 8;
                        b.style.alignSelf = Align.Stretch;
                        facRow.Add(b);
                    }
                    else fl.Add(b);
                }
                var prog = Row();
                prog.style.marginTop = 8;
                var pl = Kit.Dim("", Theme.FsTiny);
                if (compact) { pl.style.flexShrink = 1; pl.style.flexGrow = 0; }
                else { pl.style.flexShrink = 0; pl.style.whiteSpace = WhiteSpace.NoWrap; }
                prog.Add(pl);
                var bar = new Kit.Bar(Theme.Lime, 5);
                bar.style.flexGrow = 1; bar.style.marginLeft = 10;
                if (compact) bar.style.minWidth = 60;
                prog.Add(bar);
                facRow.Add(prog);
                Kit.Tip(prog, () => "The " + next.Name + " opens at " + Game.Money(1_000_000) + " lifetime revenue and costs " + Game.Money(next.Cost) + ": " + next.Bays + " research bays, Expo booth launches, room for " + next.StaffCap + ".");
                Up.Add(gg =>
                {
                    double life = gg.S.Life.Revenue;
                    pl.text = compact ? Game.Money(Math.Min(life, 1_000_000)) + " of " + Game.Money(1_000_000)
                                      : next.Name + ": " + Game.Money(Math.Min(life, 1_000_000)) + " of " + Game.Money(1_000_000) + " revenue";
                    bar.SetValue((float)(life / 1_000_000));
                });
            }
            card.Add(facRow);

            // Pip, on or off (on Compact the switch lives in Settings only, LAYOUT §4.1)
            if (!compact)
            {
                var pip = new VisualElement();
                pip.AddToClassList("df-row");
                pip.style.marginTop = 8; pip.style.marginLeft = -8; pip.style.marginRight = -8;
                pip.Add(new PipFace(22));
                pip.Add(Ml(Kit.Text("Pip's tips", Theme.FsSmall, Theme.TextDim), 10));
                pip.Add(Kit.Spacer());
                bool on = Pip.Enabled;
                pip.Add(Kit.Chip(on ? "On" : "Off", on ? Theme.Lime : Theme.TextDim, on));
                Kit.Tip(pip, () => "Pip, the founder's battered multimeter, points at the next thing to try. " + (Layout.Touch ? "Tap" : "Click") + " to turn it " + (Pip.Enabled ? "off" : "on") + ". Also in Settings.");
                Kit.Click(pip, () => { Pip.Enabled = !Pip.Enabled; Session.Changed(); });
                card.Add(pip);
            }

            double shownCash = double.NaN;
            int histCount = -1;
            Up.Add(gg =>
            {
                double c = gg.S.Cash;
                if (double.IsNaN(shownCash)) cash.text = Game.Money(c);
                else if (Math.Abs(c - shownCash) > 0.5) Tween.Count(cash, shownCash, c, v => Game.Money(v), cash);
                shownCash = c;
                cash.style.color = c < 0 ? (gg.BelowFloor ? Theme.Red : Theme.Warn) : Theme.Text;
                var hist = gg.S.CashHistory;
                if (hist.Count != histCount)
                {
                    var vals = new List<float>();
                    for (int i = Math.Max(0, hist.Count - 26); i < hist.Count; i++) vals.Add((float)hist[i]);
                    if (vals.Count == 1) vals.Insert(0, vals[0]);
                    if (vals.Count >= 2)
                    {
                        float lo = float.MaxValue, hi = float.MinValue;
                        foreach (var v in vals) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
                        chart.RefLine = lo < 0 ? 0f : (float?)null;
                        chart.Color = vals[vals.Count - 1] >= vals[0] ? Theme.Lime : Theme.Warn;
                        chart.Set(vals);
                        if (histCount < 0) chart.Animate();
                    }
                    histCount = hist.Count;
                }
                if (rev != null) rev.text = Game.Money(gg.TrailingRevenue());
                if (rp != null) rp.text = gg.RpPerWeek().ToString("0.0") + " RP/wk";
                if (team != null) team.text = gg.S.Engineers + " / " + gg.Facility.StaffCap;
            });
        }

        private static Label Figure(VisualElement host, string caps, Color c, Func<string> tip)
        {
            var col = Kit.Col(2);
            col.style.flexGrow = 1; col.style.flexBasis = 0;
            col.Add(Kit.Caps(caps));
            var v = Kit.Display("", Theme.Fs, c, true);
            col.Add(v);
            Kit.Tip(col, tip);
            host.Add(col);
            return v;
        }
    }
}
