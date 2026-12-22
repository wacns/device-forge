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
    /// A burning fuse: the cord left is the time left. The spark flickers at the burning end; the cord turns red in the last
    /// week. Redraws itself while it is on screen.
    /// </summary>
    public sealed class DealFuse : Drawn
    {
        public float Fraction = 1;   // cord left, 0..1
        public bool Urgent;
        private readonly float _seed;

        public DealFuse(float width = 140, float height = 24)
        {
            if (width > 0) style.width = width;
            style.height = height;
            style.flexShrink = 0;
            pickingMode = PickingMode.Ignore;
            _seed = UnityEngine.Random.value * 10f;
            schedule.Execute(() => { if (panel != null && !Tween.ReduceMotion) MarkDirtyRepaint(); }).Every(70);
        }

        public void Set(float fraction, bool urgent)
        {
            Fraction = Mathf.Clamp01(fraction);
            Urgent = urgent;
            Redraw();
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            float mid = r.center.y;
            float x0 = r.xMin + 9, x1 = r.xMax - 11;   // room for the spark, so it never touches the label beside it
            float burn = Mathf.Lerp(x0, x1, Fraction);
            float t = Tween.ReduceMotion ? 0 : Time.unscaledTime + _seed;
            Func<float, float> Y = x => mid + Mathf.Sin(x * 0.11f) * 1.8f;

            // the charge the fuse runs into (the deadline end)
            Circle(p, new Vector2(r.xMin + 6, mid), 6, Theme.Red);
            Circle(p, new Vector2(r.xMin + 4.5f, mid - 1.8f), 1.8f, new Color(1, 1, 1, 0.55f));

            // burnt cord: faint ash dashes
            for (float x = burn + 3; x < x1; x += 7)
                Line(p, new Vector2(x, Y(x)), new Vector2(Mathf.Min(x + 3f, x1), Y(Mathf.Min(x + 3f, x1))), new Color(Theme.TextDim.r, Theme.TextDim.g, Theme.TextDim.b, 0.45f), 2f);

            // live cord with a twist every few px
            var cord = Urgent ? Theme.Red : Theme.Hex(0xE8B06A);
            if (burn > x0 + 1)
            {
                p.strokeColor = cord; p.lineWidth = 5f; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(new Vector2(x0, Y(x0)));
                for (float x = x0 + 3; x < burn; x += 3) p.LineTo(new Vector2(x, Y(x)));
                p.LineTo(new Vector2(burn, Y(burn)));
                p.Stroke();
                var twist = new Color(cord.r * 0.6f, cord.g * 0.6f, cord.b * 0.6f, 1);
                for (float x = x0 + 4; x < burn - 2; x += 7)
                    Line(p, new Vector2(x - 1.6f, Y(x) - 2f), new Vector2(x + 1.6f, Y(x) + 2f), twist, 1.6f);
            }

            // the spark
            var c = new Vector2(burn, Y(burn));
            float flick = 0.75f + 0.25f * Mathf.Sin(t * 23f) * Mathf.Sin(t * 7.3f);
            Circle(p, c, 11f * flick, new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, Urgent ? 0.36f : 0.26f));
            Circle(p, c, 6f * flick, new Color(Theme.Warn.r, Theme.Warn.g, Theme.Warn.b, 0.65f));
            for (int i = 0; i < 5; i++)
            {
                float a = (i * 72 + t * 260 + Mathf.Sin(t * 11 + i) * 30) * Mathf.Deg2Rad;
                float len = 6 + 4 * Mathf.Abs(Mathf.Sin(t * 17 + i * 1.7f));
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Line(p, c + d * 3, c + d * len, Theme.Warn, 1.5f);
            }
            Circle(p, c, 2.6f, Theme.Paper);
        }
    }

    /// <summary>A fuse with the weeks beside it on a dark pill: the time left of an offer, a card or an invitation.</summary>
    public sealed class FusePill : VisualElement
    {
        private readonly DealFuse _fuse;
        private readonly Label _text;

        public FusePill(float width, Func<string> tip = null)
        {
            name = "fuse";
            style.flexDirection = FlexDirection.Row;
            style.alignItems = Align.Center;
            style.flexShrink = 0;
            style.minHeight = tip != null ? Theme.T.MinTarget : 32;
            style.paddingLeft = 8; style.paddingRight = 10;
            style.backgroundColor = new Color(Theme.Well.r, Theme.Well.g, Theme.Well.b, 0.85f);
            Kit.Radius(this, 12);
            Add(_fuse = new DealFuse(width));
            _text = Kit.Display("", Theme.FsSmall, Theme.Text, true);
            _text.style.whiteSpace = WhiteSpace.NoWrap;
            _text.style.marginLeft = 6;
            _text.pickingMode = PickingMode.Ignore;
            Add(_text);
            if (tip != null) Kit.Tip(this, tip);
        }

        public void Set(int created, int deadline, int now)
        {
            int left = DealText.WeeksLeft(deadline, now);
            _fuse.Set(DealText.FuseFraction(created, deadline, now), left <= 1);
            _text.text = Math.Max(0, left) + " wk";
            _text.style.color = left <= 1 ? Theme.Red : Theme.Text;
        }
    }

    /// <summary>
    /// The caller's patience as five hearts. The hearts an ask would cost beat in red before it is sent, so nobody has to
    /// know the numbers.
    /// </summary>
    public sealed class Hearts : VisualElement
    {
        public const int Count = 5;
        private readonly Picture[] _h = new Picture[Count];
        private float _lost0 = 1, _lost1 = -1;

        public Hearts(float size)
        {
            pickingMode = PickingMode.Ignore;
            style.flexDirection = FlexDirection.Row;
            style.flexShrink = 0;
            for (int i = 0; i < Count; i++)
            {
                _h[i] = Kit.Pic("icons/stat_appeal", size);
                if (i > 0) _h[i].style.marginLeft = 2;
                Add(_h[i]);
            }
            schedule.Execute(() =>
            {
                float s = Tween.ReduceMotion ? 1 : 1 + 0.12f * Mathf.Sin(Time.unscaledTime * 9);
                for (int i = 0; i < Count; i++) _h[i].style.scale = new Scale(Vector3.one * (i + 0.5f >= _lost0 && i + 0.5f < _lost1 ? s : 1));
            }).Every(50);
        }

        /// <summary>value and cost in patience points; full: the points of five hearts.</summary>
        public void Set(float value, float cost, float full)
        {
            float now = Count * Mathf.Clamp01(value / full), after = Count * Mathf.Clamp01((value - cost) / full);
            _lost0 = after; _lost1 = cost > 0.01f ? now : -1;
            for (int i = 0; i < Count; i++)
            {
                float mid = i + 0.5f;
                bool kept = mid < after + 0.25f, going = !kept && mid < now + 0.25f;
                _h[i].style.opacity = kept ? 1 : going ? 0.75f : 0.2f;
                _h[i].Tint = going && cost > 0.01f ? Theme.Hex(0xB03A3A) : (Color?)null;
            }
        }
    }

    /// <summary>Small formatting and rule helpers shared by the deals, the event cards and the Expo card.</summary>
    public static class DealText
    {
        public static bool PerUnit(Offer o) { return o.Type != (int)OfferType.BridgeInvestor; }

        public static Color MoodColor(double patience) { return patience > 60 ? Theme.Lime : patience > 30 ? Theme.Warn : Theme.Red; }

        /// <summary>What the caller wants, in a word or two.</summary>
        public static string TypeName(Offer o)
        {
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder: return "Big order";
                case OfferType.Liquidator: return "Clear-out";
                case OfferType.BridgeInvestor: return "Investor";
            }
            return "Offer";
        }

        /// <summary>The caller's words: at most ten.</summary>
        public static string Line(Offer o, Product p)
        {
            if (o.Round > 0 && !string.IsNullOrEmpty(o.Tone)) return o.Tone;
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder: return "Your " + (p != null ? p.Name : "phone") + " sells well. A deal?";
                case OfferType.Liquidator: return "Too many boxes? I take them all.";
                case OfferType.BridgeInvestor: return "I believe in you. Sell me a share?";
            }
            return "A deal?";
        }

        public static string UnitPrice(double v) { return v >= 1000 ? Game.Money(v) : v >= 20 && Math.Abs(v - Math.Round(v)) < 0.005 ? "$" + v.ToString("0") : "$" + v.ToString("0.00"); }

        /// <summary>The ask or counter in its own unit: per phone for orders, cash for the investor.</summary>
        public static string Price(Offer o, double v) { return PerUnit(o) ? UnitPrice(v) : Game.Money(v); }

        /// <summary>Units the deal moves: a clear-out takes only what is in stock on the day you close.</summary>
        public static int DealUnits(Offer o)
        {
            if (o.Type != (int)OfferType.Liquidator) return o.Units;
            var p = Session.G != null ? Session.G.ProductById(o.ProductId) : null;
            return p != null ? Math.Min(p.Stock, o.Units) : o.Units;
        }

        public static double Total(Offer o, double price) { return PerUnit(o) ? price * DealUnits(o) : price; }

        public static double Step(Offer o)
        {
            if (!PerUnit(o)) return o.Opening >= 2_000_000 ? 10_000 : 1_000;
            if (o.Opening >= 200) return 1;
            if (o.Opening >= 40) return 0.5;
            return 0.1;
        }

        public static double Snap(Offer o, double v)
        {
            double s = Step(o);
            return Math.Round(v / s) * s;
        }

        /// <summary>Weeks of decision left: 0 means it lapses at the end of this week (Core expires when Week > deadline).</summary>
        public static int WeeksLeft(int deadline, int now) { return deadline + 1 - now; }

        public static float FuseFraction(int created, int deadline, int now)
        {
            int total = Math.Max(1, deadline - created);
            return Mathf.Clamp01((WeeksLeft(deadline, now) + 1f) / (total + 1f));
        }

        public static string TemperTip(int t)
        {
            switch (t)
            {
                case 0: return "Tight: the first number is only 5 to 10% under the most they can pay.";
                case 1: return "Fair: the first number is 10 to 18% under the most they can pay.";
                default: return "Generous: the first number is 18 to 25% under the most they can pay. Ask for more!";
            }
        }

        public static string RelationTip(Counterparty cp)
        {
            if (cp == null) return "";
            string s = "Friendship " + (cp.Relationship > 0 ? "+" : "") + cp.Relationship + " of 3. A friend starts with more patience and pays a little more. "
                + "Boxes on time +1, late −2, walking away −1.";
            if (cp.Walks > 0) s += " They walked away " + HomeCards.Plural(cp.Walks, "time") + "; after 3 they stop calling for a year.";
            return s;
        }
    }

    /// <summary>Builders shared by the deal files.</summary>
    public static class DealKit
    {
        /// <summary>A line of the "?" sheets: a picture, a few words, a value.</summary>
        public static VisualElement Row(string key, string text, string value = null, Color? color = null)
        {
            var r = Kit.Row(0);
            r.style.minHeight = 40;
            r.style.paddingTop = r.style.paddingBottom = 3;
            r.Add(Kit.Pic(key, 30));
            var l = Kit.Text(text, Theme.FsSmall, Theme.Text);
            l.style.marginLeft = 10; l.style.flexGrow = 1; l.style.flexShrink = 1;
            r.Add(l);
            if (value != null)
            {
                var v = Kit.Display(value, Theme.Fs, color ?? Theme.Text, true);
                v.style.marginLeft = 10; v.style.whiteSpace = WhiteSpace.NoWrap;
                if (color.HasValue) { v.style.backgroundColor = Theme.Well; v.style.paddingLeft = v.style.paddingRight = 8; Kit.Radius(v, 8); }
                r.Add(v);
            }
            return r;
        }

        /// <summary>
        /// Slams a tilted stamp ("DEAL") over a host element: it drops from twice its size with a thump and a small shake,
        /// holds, then fades.
        /// </summary>
        public static void Stamp(VisualElement host, string text, Color color, Action done = null, bool thump = true)
        {
            var layer = new VisualElement();
            layer.style.position = Position.Absolute;
            layer.style.left = 0; layer.style.right = 0; layer.style.top = 0; layer.style.bottom = 0;
            layer.style.alignItems = Align.Center;
            layer.style.justifyContent = Justify.Center;
            layer.pickingMode = PickingMode.Ignore;
            var box = new VisualElement();
            box.pickingMode = PickingMode.Ignore;
            Kit.Border(box, color, 5);
            Kit.Radius(box, 14);
            box.style.paddingLeft = box.style.paddingRight = Layout.Compact ? 22 : 34;
            box.style.paddingTop = 4; box.style.paddingBottom = 6;
            box.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.88f);
            box.style.rotate = new Rotate(new Angle(-9));
            var l = Kit.Display(text, 84, color, true);
            l.AddToClassList("df-overlap-ok");
            l.style.letterSpacing = 8;
            l.pickingMode = PickingMode.Ignore;
            box.Add(l);
            layer.Add(box);
            host.Add(layer);
            box.style.opacity = 0;
            Tween.To(0.2f, k =>
            {
                float s = Tween.ReduceMotion ? 1 : Mathf.Lerp(2.1f, 1f, k);
                box.style.scale = new Scale(new Vector3(s, s, 1));
                box.style.opacity = Mathf.Clamp01(k * 1.6f);
            }, Tween.OutQuint, () =>
            {
                if (thump) Sfx.Thump();
                Tween.Shake(host, 5, 0.28f);
                // a real wait, not a tween delay: Reduce motion has no delays and the word would be gone at once
                layer.schedule.Execute(() => Tween.To(0.3f, k => layer.style.opacity = 1 - k, Tween.Linear, () => { layer.RemoveFromHierarchy(); done?.Invoke(); }, 0, layer)).StartingIn(1100);
            }, 0, box);
        }
    }
}
