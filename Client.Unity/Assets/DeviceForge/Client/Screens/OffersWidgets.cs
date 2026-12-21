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
    /// A burning fuse (GAME_DESIGN §10.1): the cord left is the time left. The spark flickers at the
    /// burning end; the cord turns red in the last week. Redraws itself while it is on screen.
    /// </summary>
    public sealed class DealFuse : Drawn
    {
        public float Fraction = 1;   // cord left, 0..1
        public bool Urgent;
        private readonly float _seed;

        public DealFuse(float width = 140, float height = 22)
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
            float x0 = r.xMin + 7, x1 = r.xMax - 10;   // room for the spark, so it never touches the label beside it
            float burn = Mathf.Lerp(x0, x1, Fraction);
            float t = Tween.ReduceMotion ? 0 : Time.unscaledTime + _seed;
            Func<float, float> Y = x => mid + Mathf.Sin(x * 0.11f) * 1.6f;

            // the charge the fuse runs into (the deadline end)
            p.strokeColor = Theme.TextFaint; p.lineWidth = 1.5f;
            p.BeginPath(); p.Arc(new Vector2(r.xMin + 4, mid), 4, 0, 360); p.Stroke();

            // burnt cord: faint ash dashes
            for (float x = burn + 3; x < x1; x += 6)
                Line(p, new Vector2(x, Y(x)), new Vector2(Mathf.Min(x + 2.5f, x1), Y(Mathf.Min(x + 2.5f, x1))), new Color(Theme.TextFaint.r, Theme.TextFaint.g, Theme.TextFaint.b, 0.55f), 1.5f);

            // live cord with a twist every few px
            var cord = Urgent ? Theme.Red : Theme.Copper;
            if (burn > x0 + 1)
            {
                p.strokeColor = cord; p.lineWidth = 3.2f; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(new Vector2(x0, Y(x0)));
                for (float x = x0 + 3; x < burn; x += 3) p.LineTo(new Vector2(x, Y(x)));
                p.LineTo(new Vector2(burn, Y(burn)));
                p.Stroke();
                var twist = new Color(cord.r * 0.55f, cord.g * 0.55f, cord.b * 0.55f, 1);
                for (float x = x0 + 4; x < burn - 2; x += 6)
                    Line(p, new Vector2(x - 1.2f, Y(x) - 1.4f), new Vector2(x + 1.2f, Y(x) + 1.4f), twist, 1.2f);
            }

            // the spark
            var c = new Vector2(burn, Y(burn));
            float flick = 0.75f + 0.25f * Mathf.Sin(t * 23f) * Mathf.Sin(t * 7.3f);
            Circle(p, c, 9f * flick, new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, Urgent ? 0.30f : 0.20f));
            Circle(p, c, 5f * flick, new Color(Theme.Warn.r, Theme.Warn.g, Theme.Warn.b, 0.55f));
            for (int i = 0; i < 5; i++)
            {
                float a = (i * 72 + t * 260 + Mathf.Sin(t * 11 + i) * 30) * Mathf.Deg2Rad;
                float len = 5 + 4 * Mathf.Abs(Mathf.Sin(t * 17 + i * 1.7f));
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Line(p, c + d * 3, c + d * len, Theme.Warn, 1.2f);
            }
            Circle(p, c, 2.2f, Theme.Paper);
        }
    }

    /// <summary>
    /// The counterparty's patience as a 270° gauge. The red ghost segment is what the current ask
    /// would burn if they refuse it; it throbs when the ask would make them walk.
    /// </summary>
    public sealed class PatienceGauge : Drawn
    {
        public float Value = 100;
        public float Cost;
        public float Max = 100;

        public PatienceGauge(float size = 190)
        {
            style.width = size; style.height = size;
            style.flexShrink = 0;
            schedule.Execute(() => { if (panel != null && Cost > 0 && !Tween.ReduceMotion) MarkDirtyRepaint(); }).Every(60);
        }

        public static Color LevelColor(float v)
        {
            if (v > 60) return Theme.Lime;
            if (v > 30) return Theme.Warn;
            return Theme.Red;
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            var c = r.center;
            float w = 13;
            float rad = Mathf.Min(r.width, r.height) / 2 - w / 2 - 8;
            const float a0 = 135, sweep = 270;
            float max = Mathf.Max(1, Max);
            Func<float, float> A = v => a0 + sweep * Mathf.Clamp01(v / max);

            // ticks every 10 points
            for (int i = 0; i <= (int)(max / 10); i++)
            {
                float ang = A(i * 10) * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                bool major = i % 5 == 0;
                Line(p, c + d * (rad + w / 2 + 3), c + d * (rad + w / 2 + (major ? 9 : 6)), major ? Theme.TextDim : Theme.Hairline, major ? 1.5f : 1);
            }

            p.lineWidth = w; p.lineCap = LineCap.Round;
            p.strokeColor = Theme.Hairline;
            p.BeginPath(); p.Arc(c, rad, a0, a0 + sweep); p.Stroke();

            float v = Mathf.Clamp(Value, 0, max);
            float after = Mathf.Max(0, v - Cost);
            bool walks = Cost > 0 && v - Cost <= 0;
            if (after > 0.3f)
            {
                p.strokeColor = LevelColor(v);
                p.BeginPath(); p.Arc(c, rad, a0, A(after)); p.Stroke();
            }
            if (Cost > 0 && v > 0.3f)
            {
                float throb = Tween.ReduceMotion ? 0.8f : 0.55f + 0.35f * Mathf.Sin(Time.unscaledTime * (walks ? 12f : 6f));
                p.strokeColor = new Color(Theme.Red.r, Theme.Red.g, Theme.Red.b, throb);
                p.lineCap = after > 0.3f ? LineCap.Butt : LineCap.Round;
                p.BeginPath(); p.Arc(c, rad, A(after), A(v)); p.Stroke();
                p.lineCap = LineCap.Round;
            }
            // the needle end
            if (v > 0.3f)
            {
                float ang = A(after) * Mathf.Deg2Rad;
                Circle(p, c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad, 3, Theme.Ink);
            }
        }
    }

    /// <summary>Small formatting and rule helpers shared by the deal desk, the dilemma modal and the Expo card.</summary>
    public static class DealText
    {
        public static bool PerUnit(Offer o) { return o.Type != (int)OfferType.BridgeInvestor; }

        public static string TypeName(Offer o)
        {
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder: return "Retail bulk order";
                case OfferType.Liquidator: return "Liquidation";
                case OfferType.BridgeInvestor: return "Bridge investment";
            }
            return "Offer";
        }

        /// <summary>The offer's kind in a word or two, for phone and tablet rows.</summary>
        public static string ShortType(Offer o)
        {
            switch ((OfferType)o.Type)
            {
                case OfferType.BulkOrder: return "Bulk order";
                case OfferType.BridgeInvestor: return "Investment";
            }
            return TypeName(o);
        }

        public static string UnitPrice(double v)
        {
            if (v >= 1000) return Game.Money(v);
            return "$" + v.ToString("0.00");
        }

        /// <summary>The ask or counter in its own unit: per unit for orders, cash for the investor.</summary>
        public static string Price(Offer o, double v) { return PerUnit(o) ? UnitPrice(v) : Game.Money(v); }

        /// <summary>Units the deal moves: a liquidator takes only what is in stock on the day you close.</summary>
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
            int left = WeeksLeft(deadline, now);
            return Mathf.Clamp01((left + 1f) / (total + 1f));
        }

        public static string LeftLabel(int left)
        {
            if (left <= 0) return "Ends this week";
            return left == 1 ? "1 week left" : left + " weeks left";
        }

        public static string ShortLeft(int left)
        {
            if (left <= 0) return "Last wk";
            return left + " wk";
        }

        public static Color TemperColor(int t)
        {
            switch (t) { case 0: return Theme.Copper; case 1: return Theme.Teal; default: return Theme.Lime; }
        }

        public static string TemperTip(int t)
        {
            string head = "Temperament: " + Game.TemperamentNames[Mathf.Clamp(t, 0, 2)] + ". ";
            switch (t)
            {
                case 0: return head + "A tight buyer opens only 5–10% under the most they can pay. Little room: ask carefully.";
                case 1: return head + "A fair buyer opens 10–18% under the most they can pay.";
                default: return head + "A generous buyer opens 18–25% under the most they can pay. There is room to ask for more.";
            }
        }

        public const string Rules =
            "How haggling works. An ask at or under what they can pay is always accepted, at your number. " +
            "Above it, they lose patience: 20 points, plus 2 for every 1% over their limit. They then counter, " +
            "each round halving the gap to their limit. At zero patience they walk away, and think less of you (relationship −1). " +
            "Read the tone: \"Well above what we can do\" means you are more than 15% over; \"We're close\" means under 5%.";

        public static string RelationTip(Counterparty cp)
        {
            if (cp == null) return "";
            string s = "Relationship " + (cp.Relationship > 0 ? "+" : "") + cp.Relationship + " (−3 to +3). ";
            s += "Each point is worth 10 points of starting patience and, with retailers, 3% more room between their opening and their limit. ";
            s += "Delivering a bulk order on time: +1. Late delivery: −2. Walking away from you: −1. ";
            if (cp.Walks > 0) s += "They have walked " + cp.Walks + (cp.Walks == 1 ? " time" : " times") + "; at 3 they stop calling for a year.";
            return s;
        }
    }

    /// <summary>Small builders used across the deal desk files.</summary>
    public static class DealKit
    {
        private static readonly Color[] MonoTints = { Theme.Copper, Theme.Teal, Theme.Blue, Theme.Violet, Theme.Lime, Theme.Warn };

        /// <summary>A round monogram for a counterparty: initials on a tinted disc.</summary>
        public static VisualElement Monogram(string name, float size = 40)
        {
            int h = 0;
            foreach (var ch in name ?? "") h = h * 31 + ch;
            var tint = MonoTints[Mathf.Abs(h) % MonoTints.Length];
            var e = new VisualElement();
            e.style.width = e.style.height = size;
            e.style.flexShrink = 0;
            Kit.Radius(e, size / 2);
            e.style.backgroundColor = new Color(tint.r, tint.g, tint.b, 0.16f);
            Kit.Border(e, new Color(tint.r, tint.g, tint.b, 0.55f));
            e.style.alignItems = Align.Center;
            e.style.justifyContent = Justify.Center;
            string ini = "";
            foreach (var w in (name ?? "?").Split(' ', '&'))
                if (w.Length > 0 && char.IsLetter(w[0]) && ini.Length < 2) ini += char.ToUpperInvariant(w[0]);
            var l = Kit.Display(ini, Mathf.Max(12, (int)(size * 0.38f)), tint, true);
            l.pickingMode = PickingMode.Ignore;
            e.Add(l);
            return e;
        }

        /// <summary>Relationship pips: three red to the left, three green to the right of a centre tick.</summary>
        public static VisualElement Pips(int rel)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.flexShrink = 0;
            for (int k = -3; k <= 3; k++)
            {
                var pip = new VisualElement();
                if (k == 0)
                {
                    pip.style.width = 2; pip.style.height = 14;
                    pip.style.backgroundColor = Theme.TextFaint;
                    pip.style.marginLeft = pip.style.marginRight = 3;
                }
                else
                {
                    pip.style.width = 10; pip.style.height = 8;
                    Kit.Radius(pip, 2);
                    pip.style.marginLeft = 1.5f; pip.style.marginRight = 1.5f;
                    bool on = k < 0 ? rel <= k : rel >= k;
                    var c = k < 0 ? Theme.Red : Theme.Lime;
                    pip.style.backgroundColor = on ? c : Theme.Hairline;
                }
                row.Add(pip);
            }
            return row;
        }

        /// <summary>A label over a value, the value as a display number, with a tip.</summary>
        public static VisualElement Figure(string label, string value, string tip, Color? color = null, int size = Theme.FsBig)
        {
            var s = Kit.Stat(label, value, color, size);
            if (!string.IsNullOrEmpty(tip)) Kit.Tip(s, () => tip);
            return s;
        }

        /// <summary>
        /// Slams a rotated stamp ("DEAL") over a host element: it drops from 2x with a thump and a
        /// small shake, holds, then fades. The host must be a positioned container.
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
            Kit.Radius(box, 10);
            box.style.paddingLeft = box.style.paddingRight = 34;
            box.style.paddingTop = 4; box.style.paddingBottom = 6;
            box.style.backgroundColor = new Color(Theme.Ink.r, Theme.Ink.g, Theme.Ink.b, 0.78f);
            box.style.rotate = new Rotate(new Angle(-9));
            var l = Kit.Display(text, 84, color, true);
            l.style.letterSpacing = 10;
            l.pickingMode = PickingMode.Ignore;
            box.Add(l);
            layer.Add(box);
            host.Add(layer);
            box.style.opacity = 0;
            Tween.To(0.2f, k =>
            {
                float s = Mathf.Lerp(2.1f, 1f, k);
                box.style.scale = new Scale(new Vector3(s, s, 1));
                box.style.opacity = Mathf.Clamp01(k * 1.6f);
            }, Tween.OutQuint, () =>
            {
                if (thump) Sfx.Thump();
                Tween.Shake(host, 5, 0.28f);
                Tween.To(0.35f, k => layer.style.opacity = 1 - k, Tween.Linear, () => { layer.RemoveFromHierarchy(); done?.Invoke(); }, 1.15f, layer);
            }, 0, box);
        }

        /// <summary>A speech line from the counterparty: a bubble with a tail, popped in.</summary>
        public static VisualElement Speech(string who, string text, Color accent)
        {
            var wrap = Kit.Row(10, Align.FlexStart);
            wrap.Add(Monogram(who, 34));
            var bubble = new VisualElement();
            bubble.style.flexShrink = 1;
            bubble.style.flexGrow = 1;
            bubble.style.backgroundColor = Theme.Raised;
            Kit.Border(bubble, new Color(accent.r, accent.g, accent.b, 0.5f));
            Kit.Radius(bubble, 10);
            bubble.style.borderTopLeftRadius = 2;
            bubble.style.paddingLeft = bubble.style.paddingRight = 12;
            bubble.style.paddingTop = 8; bubble.style.paddingBottom = 9;
            var l = Kit.Text("\u201C" + text + "\u201D", Theme.Fs, Theme.Text);
            l.style.unityFontStyleAndWeight = FontStyle.Italic;
            bubble.Add(l);
            wrap.Add(bubble);
            return wrap;
        }

        public static VisualElement Panel(float pad = 14)
        {
            var e = new VisualElement();
            e.style.backgroundColor = Theme.Raised;
            Kit.Radius(e, 10);
            Kit.Pad(e, pad);
            e.style.flexShrink = 0;
            return e;
        }

        /// <summary>A left-ruled note (the "why you're getting this" line and similar).</summary>
        public static VisualElement Note(string caps, string text, Color accent)
        {
            var e = Kit.Col(4);
            e.style.borderLeftWidth = 3; e.style.borderLeftColor = accent;
            e.style.paddingLeft = 14; e.style.paddingTop = 4; e.style.paddingBottom = 4;
            e.style.backgroundColor = new Color(accent.r, accent.g, accent.b, 0.06f);
            e.Add(Kit.Caps(caps, accent));
            e.Add(Kit.Text(text, Theme.Fs));
            return e;
        }

        public static void SetEnabled(Button b, bool on) { b.SetEnabled(on); }
    }

    /// <summary>One round at the table, kept on the client for the counter log (Core keeps only the latest counter).</summary>
    public sealed class DealRound
    {
        public double Ask;
        public double Counter;
        public double Cost;
        public string Tone = "";
        public AskResult Result;
        public int Week;
    }

    /// <summary>
    /// The rounds of an offer, read from Core's saved history (G.OfferHistory), so the log survives a reload.
    /// Returns a fresh list each call: anything a caller adds to it is a local echo only.
    /// </summary>
    public static class DealLog
    {
        public static List<DealRound> For(Game g, int offerId)
        {
            var l = new List<DealRound>();
            var h = g != null ? g.OfferHistory(offerId) : null;
            if (h == null) return l;
            foreach (var r in h)
                l.Add(new DealRound { Ask = r.Ask, Counter = r.Counter, Cost = r.Cost, Tone = r.Tone ?? "", Result = (AskResult)r.Result, Week = r.Week });
            return l;
        }
    }
}
