using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>What shops expect (Rating.MustHaves) as a picture and plain words, and the way to the thing that provides it.</summary>
    public static class SellMust
    {
        public static Rating.MustHave Find(string name)
        {
            foreach (var m in Rating.MustHaves) if (m.Name == name) return m;
            return null;
        }

        public static string Pic(Rating.MustHave m)
        {
            if (m == null) return "icons/goal";
            if (m.Name == "Touch") return "parts/input_touch";
            if (m.Extra >= 0) { var x = Lines.Extra(m.Extra); if (x != null) return x.Picture; }
            var g = m.Line.HasValue ? Lines.Gen(m.Line.Value, m.Gen) : null;
            return g != null ? g.Picture : m.Line == LineId.Battery ? "icons/axis_stamina" : "icons/goal";
        }

        /// <summary>At most two words, for a chip.</summary>
        public static string Word(string name)
        {
            switch (name)
            {
                case "Colour display": return "Colour";
                case "8 h stamina": return "8 hours";
                case "Finger or face key": return "Finger key";
                case "Next network": return "New network";
                default: return name;
            }
        }

        /// <summary>For a sentence: "a touchscreen", or "touchscreen" after "no".</summary>
        public static string Say(string name, bool article)
        {
            switch (name)
            {
                case "Colour display": return article ? "a colour screen" : "colour screen";
                case "Camera": return article ? "a camera" : "camera";
                case "8 h stamina": return "8 hours of battery";
                case "Touch": return article ? "a touchscreen" : "touchscreen";
                case "Apps": return "apps";
                case "Fast network": return article ? "a fast network" : "fast network";
                case "Finger or face key": return article ? "a finger key" : "finger key";
                case "Two lenses": return article ? "a second lens" : "second lens";
                case "Splash seal": return article ? "a splash seal" : "splash seal";
                case "Smooth screen": return article ? "a smooth screen" : "smooth screen";
                case "Next network": return article ? "the new network" : "new network";
                case "Night photos": return "night photos";
                case "Helper": return article ? "a helper" : "helper";
                default: return name.ToLowerInvariant();
            }
        }

        /// <summary>Opens the drawer that sells what is missing.</summary>
        public static void Open(Shell shell, Rating.MustHave m)
        {
            if (m == null) return;
            if (m.Extra >= 0) { SellUi.OpenExtras(shell); return; }
            var line = m.Line ?? LineId.Software;
            // a touch phone needs the glass and the body: the one that is missing first
            if (m.Name == "Touch" && Session.G != null && Session.G.BestGen(LineId.Screen) >= 6) line = LineId.Body;
            SellUi.OpenLine(shell, line);
        }

        /// <summary>A chip with its picture; bad: with the red mark (it is missing), else with the tick.</summary>
        public static VisualElement Chip(Rating.MustHave m, bool bad)
        {
            var c = Kit.Chip(Pic(m), Word(m.Name));
            var mark = Kit.Pic(bad ? "icons/state_bad" : "icons/state_ok", 16);
            mark.style.marginLeft = 4;
            c.Add(mark);
            return c;
        }
    }

    /// <summary>One side of a comparison.</summary>
    public sealed class PhoneSide
    {
        public Design Design;
        public string Name, Badge;      // Badge: a picture beside the name (star, emblem, shop)
        public Color Color;

        public static PhoneSide Of(Game g, Product p)
        {
            return new PhoneSide { Design = p.Design, Name = p.Name, Badge = p.Owner < 0 ? "icons/star" : SellUi.Emblem(p.Owner), Color = SellUi.OwnerColor(p.Owner, g.S.CompanyColor) };
        }

        /// <summary>What the shops' usual phone of a band looks like now.</summary>
        public static PhoneSide Usual(Game g, int band)
        {
            return new PhoneSide { Design = g.TypicalPhone((Band)Mathf.Clamp(band, 0, 2)), Name = "Usual", Badge = ArtKeys.Band(band), Color = Theme.TextDim };
        }
    }

    /// <summary>
    /// Two phones line by line (docs/DEPTH.md 3): nine lines and the extras, each with its picture, both numbers in their
    /// maker's colour and a tick on the better one. Every number comes from Game.SpecSheet. A tap on a line opens its drawer,
    /// so from any comparison a spec is two taps from being stronger. Used by the review, a rival's phone, the copy card and
    /// a phone's own page.
    /// </summary>
    public static class PhoneCompare
    {
        /// <param name="mine">The left phone; the ticks and red marks are about it.</param>
        /// <param name="width">Room for the whole grid: two rows abreast from 560 u.</param>
        /// <param name="prefix">Rows are named prefix-Chip ... prefix-Body, prefix-Extras.</param>
        public static VisualElement Grid(Shell shell, Game g, PhoneSide mine, PhoneSide theirs, float width, string prefix, VisualElement middle = null)
        {
            var t = Theme.T;
            var root = new VisualElement();
            var head = SellUi.Flex();
            head.style.marginBottom = t.GapS;
            head.Add(Side(mine, false));
            head.Add(Kit.Spacer());
            head.Add(middle ?? Kit.Pic("icons/act_compare", t.StatPic + 4));
            head.Add(Kit.Spacer());
            head.Add(Side(theirs, true));
            root.Add(head);

            List<SpecRow> rows;
            try { rows = g.SpecSheet(mine.Design, theirs.Design); }
            catch (Exception e) { Debug.LogWarning("Comparison: " + e.Message); root.Add(SellUi.Verdict("icons/state_warn", "Nothing to compare")); return root; }

            bool two = width >= 560;
            var cols = SellUi.Flex(true, Align.FlexStart);
            root.Add(cols);
            var a = Column(cols);
            var b = two ? Column(cols) : a;
            if (two) b.style.marginLeft = t.Gap;
            for (int i = 0; i < rows.Count; i++) (two && i >= 5 ? b : a).Add(Line(shell, rows[i], mine, theirs, prefix));
            b.Add(ExtrasLine(shell, mine, theirs, prefix));
            return root;
        }

        private static VisualElement Column(VisualElement host)
        {
            var w = Kit.Well(4);
            w.style.flexGrow = 1; w.style.flexShrink = 1; w.style.flexBasis = 0; w.style.minWidth = 0;
            host.Add(w);
            return w;
        }

        private static VisualElement Side(PhoneSide s, bool right)
        {
            var r = SellUi.Flex();
            if (right) r.style.flexDirection = FlexDirection.RowReverse;
            r.style.flexShrink = 1; r.style.minWidth = 0;
            r.Add(SellUi.Phone(s.Design, 46));
            r.Add(Kit.Pic(s.Badge, Theme.T.StatPic));
            var n = Kit.Display(s.Name, Theme.Fs, s.Color, true);
            n.style.marginLeft = n.style.marginRight = 6;
            n.style.whiteSpace = WhiteSpace.NoWrap; n.style.overflow = Overflow.Hidden; n.style.textOverflow = TextOverflow.Ellipsis; n.style.flexShrink = 1;
            n.AddToClassList("df-ellipsis");
            // names are text: on the card, not in a pale colour that needs a well
            n.style.backgroundColor = Theme.Well; Kit.Radius(n, 6);
            n.style.paddingLeft = n.style.paddingRight = 6;
            r.Add(n);
            return r;
        }

        private static VisualElement Line(Shell shell, SpecRow s, PhoneSide mine, PhoneSide theirs, string prefix)
        {
            var row = Row(s.Icon, s.Name, prefix + "-" + s.Line);
            if (s.Missing || s.Expected)
            {
                // shops expect it now (red) or from next year (yellow), and this phone may not have it
                if (s.Missing) Corner(row, "icons/state_bad");
            }
            Values(row, Label(s.Now, mine.Color, s.Change > 0), s.Change, Label(s.Before, theirs.Color, s.Change < 0));
            var line = s.Line;
            Foot(row, s.Best != null && s.Best.CanBuy);
            Kit.Click(row, () => SellUi.OpenLine(shell, line));
            return row;
        }

        private static VisualElement ExtrasLine(Shell shell, PhoneSide mine, PhoneSide theirs, string prefix)
        {
            var row = Row("icons/line_extras", "Extras", prefix + "-Extras");
            var a = Extras(mine.Design); var b = Extras(theirs.Design);
            int better = Math.Sign(a.Count - b.Count);
            Values(row, Pictures(a, mine.Color, better > 0), better, Pictures(b, theirs.Color, better < 0));
            Foot(row, false);
            Kit.Click(row, () => SellUi.OpenExtras(shell));
            return row;
        }

        private static VisualElement Row(string pic, string name, string id)
        {
            var r = SellUi.Flex();
            r.name = id;
            r.style.minHeight = 44;
            r.style.paddingLeft = 4; r.style.paddingRight = 2;
            Kit.Radius(r, 8);
            var p = SellUi.Flex(false);
            p.pickingMode = PickingMode.Ignore;
            p.style.width = 58; p.style.flexShrink = 0;
            p.style.justifyContent = Justify.Center;
            p.Add(Kit.Pic(pic, 24));
            var l = Kit.Dim(name, Theme.FsTiny);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.pickingMode = PickingMode.Ignore;
            p.Add(l);
            r.Add(p);
            return r;
        }

        private static void Corner(VisualElement row, string key)
        {
            var m = Kit.Pic(key, 14);
            m.style.position = Position.Absolute; m.style.left = 42; m.style.top = 2;
            row.Add(m);
        }

        private static VisualElement Label(string text, Color c, bool better)
        {
            var l = Kit.Display(string.IsNullOrEmpty(text) ? "none" : text, better ? Theme.Fs : Theme.FsSmall, string.IsNullOrEmpty(text) ? Theme.TextDim : c, better);
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        private static VisualElement Pictures(List<KeyValuePair<string, string>> l, Color c, bool better)
        {
            var r = SellUi.Flex();
            r.style.justifyContent = Justify.Center;
            r.Add(Kit.Display(l.Count.ToString(), better ? Theme.Fs : Theme.FsSmall, c, better));
            for (int i = Math.Max(0, l.Count - 4); i < l.Count; i++) { var p = Kit.Pic(l[i].Key, 20); p.style.marginLeft = 2; r.Add(p); }
            return r;
        }

        /// <summary>Both values with the mark of the better one between them: an arrow head towards it is a tick on its side.</summary>
        private static void Values(VisualElement row, VisualElement a, int change, VisualElement b)
        {
            VisualElement Half(VisualElement v, bool tick)
            {
                var h = SellUi.Flex();
                h.pickingMode = PickingMode.Ignore;
                h.style.flexGrow = 1; h.style.flexShrink = 1; h.style.flexBasis = 0; h.style.minWidth = 0;
                h.style.justifyContent = Justify.Center;
                v.style.flexShrink = 1;
                v.pickingMode = PickingMode.Ignore;
                h.Add(v);
                if (tick) { var k = Kit.Pic("icons/state_ok", 16); k.style.marginLeft = 4; h.Add(k); }
                return h;
            }
            row.Add(Half(a, change > 0));
            var bar = new VisualElement();
            bar.pickingMode = PickingMode.Ignore;
            bar.style.width = 1; bar.style.height = 24; bar.style.flexShrink = 0;
            bar.style.backgroundColor = new Color(1, 1, 1, 0.18f);
            row.Add(bar);
            row.Add(Half(b, change < 0));
        }

        /// <summary>At the end of a row: a violet drop when points can make this line stronger right now, else the way on.</summary>
        private static void Foot(VisualElement row, bool canBuy)
        {
            var f = canBuy ? (VisualElement)Kit.Pic("icons/rp", 20) : new Icon(IconKind.Arrow, 14, Theme.TextDim);
            f.style.marginLeft = canBuy ? 2 : 5; f.style.marginRight = canBuy ? 0 : 3;
            row.Add(f);
        }

        /// <summary>The extras in a phone, oldest first: picture and name.</summary>
        public static List<KeyValuePair<string, string>> Extras(Design d)
        {
            var l = new List<KeyValuePair<string, string>>();
            if (d == null) return l;
            void Add(PartKind k, string name) { if (DeviceForge.Core.Bench.Has(d, k)) l.Add(new KeyValuePair<string, string>(ArtKeys.Part(k), name)); }
            Add(PartKind.Audio, "Speaker"); Add(PartKind.Vibration, "Buzz"); Add(PartKind.IrPort, "Light port");
            foreach (var x in Lines.Extras)
            {
                bool has = x.Id == Lines.FlashId ? d.Flash : x.Id == Lines.SealId ? d.Seal : DeviceForge.Core.Bench.Has(d, x.Kind);
                if (has) l.Add(new KeyValuePair<string, string>(x.Picture, x.Name));
            }
            return l;
        }
    }

    /// <summary>
    /// A phone beside one of up to three others: the usual phone of its shelf, the rival nearest in price, the one it
    /// follows. Picture buttons above the grid (compare-0 ...) choose which.
    /// </summary>
    public sealed class PhoneCompareView : VisualElement
    {
        private readonly VisualElement _host, _bar;   // the choice of phones stands between the two names where there is room: a row less above the numbers
        private readonly List<PhoneSide> _others;
        private readonly Shell _shell;
        private readonly Game _g;
        private readonly PhoneSide _mine;
        private readonly float _width;
        private readonly string _prefix;

        public PhoneCompareView(Shell shell, Game g, PhoneSide mine, List<PhoneSide> others, float width, string prefix)
        {
            _shell = shell; _g = g; _mine = mine; _others = others; _width = width; _prefix = prefix;
            if (others.Count > 1)
            {
                var bar = SellUi.Flex();
                bool between = width >= 560;
                if (!between) { bar.style.flexWrap = Wrap.Wrap; bar.style.marginBottom = Theme.T.GapS; }
                var all = new List<VisualElement>();
                for (int i = 0; i < others.Count; i++)
                {
                    int idx = i;
                    var b = Kit.Chip(others[i].Badge, others[i].Name);
                    b.name = "compare-" + i;
                    b.style.minHeight = 44; b.style.minWidth = 56; b.style.marginRight = Theme.T.Gap;
                    b.style.paddingLeft = b.style.paddingRight = 12;
                    Kit.Radius(b, 22);
                    void Paint() { for (int k = 0; k < all.Count; k++) Kit.Border(all[k], k == idx ? Theme.Amber : new Color(0, 0, 0, 0), 2); }
                    Kit.Click(b, () => { Paint(); Fill(idx); });
                    all.Add(b);
                    bar.Add(b);
                    if (i == 0) Kit.Border(b, Theme.Amber, 2);
                }
                if (between) _bar = bar; else Add(bar);
            }
            _host = new VisualElement();
            Add(_host);
            Fill(0);
        }

        private void Fill(int i)
        {
            _host.Clear();
            if (i < 0 || i >= _others.Count) { _host.Add(SellUi.Verdict("icons/state_ok", "Nobody to compare with")); return; }
            using (Theme.Use(World.Products)) _host.Add(PhoneCompare.Grid(_shell, _g, _mine, _others[i], _width, _prefix, _bar));
            Tween.FadeIn(_host, 0.15f);
        }

        /// <summary>Who a phone on sale can be compared with: the rival nearest in price first, then the usual phone, then the one it follows.</summary>
        public static List<PhoneSide> OthersFor(Game g, Product p)
        {
            var l = new List<PhoneSide>();
            int band = p.LaunchWeek >= 0 || p.Owner >= 0 ? p.Band : (int)Market.BandOf(p.Price, g.Year);
            Product near = null;
            foreach (var q in g.S.Products)
            {
                if (q.Id == p.Id || q.Owner == p.Owner || q.Design == null || !g.OnSale(q) || q.Band != band) continue;
                if (near == null || Math.Abs(q.Price - p.Price) < Math.Abs(near.Price - p.Price)) near = q;
            }
            if (near != null) l.Add(PhoneSide.Of(g, near));
            l.Add(PhoneSide.Usual(g, band));
            var before = p.Owner < 0 ? g.BeforeOf(p.Design) : null;
            if (before != null) l.Add(new PhoneSide { Design = before, Name = before.Name, Badge = "icons/star", Color = Theme.Company(g.S.CompanyColor) });
            return l;
        }
    }
}
