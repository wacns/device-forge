using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Small builders shared by the Company and Finance instruments (and the year-end set piece).</summary>
    public static class DeskUi
    {
        /// <summary>Caps label with an optional dim note on the right, used as a card header.</summary>
        public static VisualElement Header(string caps, string note = null, Color? capsColor = null)
        {
            var row = Kit.Row(10);
            row.style.marginBottom = Theme.Sp(12);
            row.Add(Kit.Caps(caps, capsColor ?? Theme.TextDim));
            row.Add(Kit.Spacer());
            if (!string.IsNullOrEmpty(note))
            {
                var n = Kit.Dim(note, Theme.FsTiny);
                n.name = "note";
                n.style.flexShrink = 1;
                row.Add(n);
            }
            return row;
        }

        /// <summary>A stat (caps label over a display number) whose value is returned for live updates, with a hover tip.</summary>
        public static VisualElement Stat(string label, Func<string> tip, out Label value, int size = Theme.FsBig, Color? color = null)
        {
            var c = Kit.Col(2);
            c.Add(Kit.Caps(label));
            value = Kit.Display("", size, color ?? Theme.Text, true);
            c.Add(value);
            if (tip != null) Kit.Tip(c, tip);
            return c;
        }

        /// <summary>A "label ...... value" line for dense panels.</summary>
        public static VisualElement Line(string label, out Label value, Func<string> tip = null, Color? valueColor = null)
        {
            var row = Kit.Row(8);
            row.style.height = 26;
            row.Add(Kit.Dim(label, Theme.FsSmall));
            row.Add(Kit.Spacer());
            value = Kit.Display("", Theme.FsSmall, valueColor ?? Theme.Text);
            row.Add(value);
            if (tip != null) Kit.Tip(row, tip);
            return row;
        }

        /// <summary>
        /// Wraps an element (usually a button that may be disabled) so a hover tip still shows: disabled
        /// elements get no pointer events, their enabled parent does.
        /// </summary>
        public static VisualElement Wrap(VisualElement b, Func<string> tip)
        {
            var w = new VisualElement();
            w.style.flexShrink = 0;
            w.Add(b);
            if (tip != null) Kit.Tip(w, tip);
            return w;
        }

        /// <summary>Sets gap margins on a container's children now (Kit.Row/Col only do it on a geometry change).</summary>
        public static void ApplyGap(VisualElement e, float gap, bool row)
        {
            int i = 0;
            foreach (var c in e.Children())
            {
                if (c.style.position == Position.Absolute) continue;
                if (row) c.style.marginLeft = i == 0 ? 0 : gap; else c.style.marginTop = i == 0 ? 0 : gap;
                i++;
            }
        }

        /// <summary>Square icon button for steppers.</summary>
        public static Button IconButton(IconKind kind, Action onClick, float size = 44)
        {
            var b = Kit.Button("", onClick);
            b.style.width = size; b.style.height = size;
            b.style.paddingLeft = b.style.paddingRight = 0;
            var ic = new Icon(kind, size * 0.45f, Theme.Text);
            b.Add(ic);
            return b;
        }

        /// <summary>A minus glyph: the icon family has Plus only.</summary>
        public static Button MinusButton(Action onClick, float size = 44)
        {
            var b = Kit.Button("", onClick);
            b.style.width = size; b.style.height = size;
            b.style.paddingLeft = b.style.paddingRight = 0;
            var bar = new VisualElement();
            bar.style.width = size * 0.34f; bar.style.height = 2;
            Kit.Radius(bar, 1);
            bar.style.backgroundColor = Theme.Text;
            bar.pickingMode = PickingMode.Ignore;
            b.Add(bar);
            return b;
        }

        public static string Pct(double v, string fmt = "0") { return (v * 100).ToString(fmt) + "%"; }
        public static string Rp(double v) { return v.ToString("0.0") + " RP/wk"; }
    }

    /// <summary>Lead seats and trait effects for the Company screen (§11.1). The slice opens two seats (Defs.LeadSeats).</summary>
    public static class LeadInfo
    {
        public sealed class Seat
        {
            public string Name, Effect, Opens;
        }

        /// <summary>The six seats of the design. The first Defs.LeadSeats.Length are open in this build.</summary>
        public static readonly Seat[] Seats =
        {
            new Seat { Name = "Chief Engineer", Effect = "+10% research points; +1% axis points per 2 skill", Opens = "Garage" },
            new Seat { Name = "Ops Lead", Effect = "Batches arrive a week sooner; defects −10%", Opens = "Garage" },
            new Seat { Name = "Industrial Designer", Effect = "Prototypes a week faster; BUILD ×1.03", Opens = "Workshop" },
            new Seat { Name = "Marketing Lead", Effect = "Marketing reach ×1.15; trends shown a year early", Opens = "Workshop" },
            new Seat { Name = "Deal Maker", Effect = "Partners' patience +20; their tone read a step early", Opens = "Studio Lab" },
            new Seat { Name = "Finance Lead", Effect = "Loan rates −2 points; guidance before going public", Opens = "Tech Building" },
        };

        public static bool SeatOpen(int seat) { return seat < Defs.LeadSeats.Length; }

        public static string SeatName(int seat) { return seat < Defs.LeadSeats.Length ? Defs.LeadSeats[seat] : (seat < Seats.Length ? Seats[seat].Name : "Seat"); }

        /// <summary>What a seat does with this lead in it, with the lead's numbers.</summary>
        public static string SeatEffect(int seat, Lead l)
        {
            if (seat == 0 && l != null) return "+10% research points; +" + (l.Skill / 2) + "% axis points on every design";
            return seat < Seats.Length ? Seats[seat].Effect : "";
        }

        /// <summary>Trait effect text, and whether the simulation applies it yet.</summary>
        /// <summary>The trait line for a lead: Frugal names the part family it makes cheaper.</summary>
        public static string TraitEffect(Lead l, out bool active)
        {
            string t = TraitEffect(l != null ? l.Trait : null, out active);
            if (l != null && l.Trait == "Frugal") t = "Unit cost −4% on " + Defs.Track(Game.FrugalFamily(l)).Name.ToLowerInvariant() + " parts";
            return t;
        }

        public static string TraitEffect(string trait, out bool active)
        {
            active = false;
            switch (trait)
            {
                case "Showman": active = true; return "Launch hype +0.02 for the first 4 weeks of every launch";
                case "Perfectionist": active = true; return "Defect rate −20% on new products";
                case "Thermal Whisperer": active = true; return "Cooling parts work 8% better";
                case "Packer": active = true; return "Auto-arrange tries more layouts (often 1-2 more battery cells)";
                case "Frugal": active = true; return "Unit cost −4% on one part family";
                case "Steady Hands": active = true; return "New-tier defect penalty halved (+12.5% instead of +25%)";
                case "Night Owl": active = true; return "Crunch costs 0.05 morale instead of 0.1";
                case "Ex-Kobbel": active = true; return "Kobbel's next release shows up to 4 weeks early";
                default: return "";
            }
        }

        public static double Salary(Lead l) { return Defs.LeadSalaryBase + Defs.LeadSalaryPerSkill * l.Skill; }
    }

    /// <summary>
    /// The engineer RP curve (§6.4): research points a week against engineer headcount, with the
    /// facility cap, the room the next facility gives, and the current headcount marked.
    /// </summary>
    public sealed class RpCurve : Drawn
    {
        public readonly List<float> Rp = new List<float>();   // index = engineers (0..N)
        public int Cap;                                        // engineers the current facility holds
        public int Current = -1;
        public float Marker;                                  // animated current position (engineers)
        public float Reveal = 1;
        public Color Color = Theme.Teal;

        public void Set(List<float> rp, int cap, int current)
        {
            Rp.Clear(); Rp.AddRange(rp);
            Cap = cap;
            float from = Marker;
            bool first = Current < 0;
            Current = current;
            if (first) Marker = current;
            else if (Mathf.Abs(from - current) > 0.01f)
                Tween.To(0.45f, k => { Marker = Mathf.Lerp(from, current, k); Redraw(); }, Tween.OutBack, null, 0, this);
            Redraw();
        }

        public void Animate() { Tween.To(0.8f, k => { Reveal = k; Redraw(); }, Tween.InOutCubic, null, 0, "rpcurve-reveal"); }

        public Vector2 Map(Rect r, float n, float rp)
        {
            int N = Mathf.Max(1, Rp.Count - 1);
            float hi = 0.0001f;
            foreach (var v in Rp) hi = Mathf.Max(hi, v);
            hi *= 1.12f;
            return new Vector2(r.xMin + r.width * n / N, r.yMax - r.height * rp / hi);
        }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Rp.Count < 2) return;
            int N = Rp.Count - 1;
            // grid
            for (int i = 1; i < 4; i++)
            {
                float y = r.yMin + r.height * i / 4;
                Line(p, new Vector2(r.xMin, y), new Vector2(r.xMax, y), Theme.Hairline, 1);
            }
            // beyond the facility cap: hatched room
            float capX = Map(r, Cap, 0).x;
            if (Cap < N)
            {
                p.fillColor = new Color(1, 1, 1, 0.025f);
                p.BeginPath(); p.MoveTo(new Vector2(capX, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(capX, r.yMax)); p.ClosePath(); p.Fill();
                for (float x = capX - r.height; x < r.xMax; x += 12)
                {
                    var a = new Vector2(Mathf.Max(capX, x), r.yMax - Mathf.Max(0, capX - x));
                    var b = new Vector2(Mathf.Min(r.xMax, x + r.height), r.yMin + Mathf.Max(0, x + r.height - r.xMax));
                    if (a.x < b.x) Line(p, a, b, new Color(1, 1, 1, 0.04f), 1);
                }
                for (float y = r.yMin; y < r.yMax; y += 8) Line(p, new Vector2(capX, y), new Vector2(capX, Mathf.Min(r.yMax, y + 4)), Theme.TextFaint, 1.5f);
            }
            // the curve
            int shown = Mathf.Max(2, Mathf.CeilToInt((N + 1) * Reveal));
            p.fillColor = new Color(Color.r, Color.g, Color.b, 0.12f);
            p.BeginPath();
            p.MoveTo(new Vector2(Map(r, 0, 0).x, r.yMax));
            for (int i = 0; i < shown; i++) p.LineTo(Map(r, i, Rp[i]));
            p.LineTo(new Vector2(Map(r, shown - 1, 0).x, r.yMax));
            p.ClosePath(); p.Fill();
            p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            // inside the cap: solid; beyond: faded
            p.strokeColor = Color; p.lineWidth = 2.5f;
            p.BeginPath(); p.MoveTo(Map(r, 0, Rp[0]));
            for (int i = 1; i < Mathf.Min(shown, Cap + 1); i++) p.LineTo(Map(r, i, Rp[i]));
            p.Stroke();
            if (shown > Cap + 1)
            {
                p.strokeColor = new Color(Color.r, Color.g, Color.b, 0.35f);
                p.BeginPath(); p.MoveTo(Map(r, Cap, Rp[Cap]));
                for (int i = Cap + 1; i < shown; i++) p.LineTo(Map(r, i, Rp[i]));
                p.Stroke();
            }
            for (int i = 0; i < shown; i++) Circle(p, Map(r, i, Rp[i]), 3, i <= Cap ? Color : new Color(Color.r, Color.g, Color.b, 0.35f));

            // current point: a guide down to the axis and an amber ring
            float m = Mathf.Clamp(Marker, 0, N);
            int lo = Mathf.FloorToInt(m), hiI = Mathf.Min(N, lo + 1);
            float rpAt = Mathf.Lerp(Rp[lo], Rp[hiI], m - lo);
            var c = Map(r, m, rpAt);
            for (float y = c.y + 8; y < r.yMax; y += 7) Line(p, new Vector2(c.x, y), new Vector2(c.x, Mathf.Min(r.yMax, y + 3)), Theme.Amber, 1.5f);
            Circle(p, c, 7, Theme.Amber);
            Circle(p, c, 3.5f, Theme.Ink);
            // the next engineer: a short amber dashed step
            if (Current < Cap && Current + 1 < Rp.Count)
            {
                var n = Map(r, Current + 1, Rp[Current + 1]);
                for (float t = 0; t < 1; t += 0.2f) Line(p, Vector2.Lerp(c, n, t), Vector2.Lerp(c, n, Mathf.Min(1, t + 0.1f)), Theme.Amber, 2);
                p.strokeColor = Theme.Amber; p.lineWidth = 2;
                p.BeginPath(); p.Arc(n, 6, 0, 360); p.Stroke();
            }
        }
    }

    /// <summary>A row of small pips (lab level, insolvency clock).</summary>
    public sealed class Pips : Drawn
    {
        public int Count = 4, Filled;
        public Color On = Theme.Teal, Off = Theme.Hairline;
        public float Flash = 0;     // 0..1 highlight on the last filled pip

        public Pips(int count, float width, float height = 12) { Count = count; style.width = width; style.height = height; style.flexShrink = 0; }

        protected override void Draw(Painter2D p, Rect r)
        {
            if (Count <= 0) return;
            float gap = 4, w = (r.width - gap * (Count - 1)) / Count;
            for (int i = 0; i < Count; i++)
            {
                var rr = new Rect(r.xMin + i * (w + gap), r.yMin, w, r.height);
                var c = i < Filled ? On : Off;
                if (i == Filled - 1 && Flash > 0) c = Color.Lerp(c, Color.white, Flash * 0.6f);
                FillRoundRect(p, rr, Mathf.Min(3, r.height / 2), c);
            }
        }
    }
}
