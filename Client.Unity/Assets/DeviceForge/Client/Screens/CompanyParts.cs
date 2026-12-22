using System;
using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>Small builders shared by the Research, Company and Money screens.</summary>
    public static class DeskUi
    {
        /// <summary>
        /// A line of a detail sheet: the picture, one or two words and the figure on a dark well. The whole line opens its tip.
        /// </summary>
        public static VisualElement PicLine(string key, string words, out Label value, Func<string> tip = null, float pic = 32)
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.minHeight = Theme.T.MinTarget + 2;
            row.style.flexShrink = 0;
            row.Add(Kit.Pic(key, pic));
            var w = Kit.Text(words, Theme.Fs);
            w.style.marginLeft = 10;
            w.style.flexShrink = 1;
            row.Add(w);
            row.Add(Kit.Spacer());
            var well = Kit.Well(4);
            well.style.paddingLeft = well.style.paddingRight = 10;
            well.style.minWidth = 72;
            well.style.marginLeft = 8;
            well.style.flexShrink = 0;
            value = Kit.Display("", Theme.Fs, Theme.Text, true);
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            value.style.whiteSpace = WhiteSpace.NoWrap;
            well.Add(value);
            row.Add(well);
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

        /// <summary>A round plus or minus (the icon family has Plus only).</summary>
        public static Button Round(bool plus, Action onClick, float size = 44)
        {
            var b = Kit.Button("", onClick);
            b.style.width = size; b.style.height = size;
            b.style.paddingLeft = b.style.paddingRight = 0;
            Kit.Radius(b, size / 2);
            if (plus) { b.Add(new Icon(IconKind.Plus, size * 0.45f, Theme.Text)); return b; }
            var bar = new VisualElement();
            bar.style.width = size * 0.34f; bar.style.height = 4;
            Kit.Radius(bar, 2);
            bar.style.backgroundColor = Theme.Text;
            bar.pickingMode = PickingMode.Ignore;
            b.Add(bar);
            return b;
        }
    }

    /// <summary>Lead seats and trait effects for the Company screen (§11.1). The slice opens two seats (Defs.LeadSeats).</summary>
    public static class LeadInfo
    {
        public sealed class Seat
        {
            public string Name, Short, Icon, Effect;
            /// <summary>The building it needs. Only the first Defs.LeadSeats.Length seats can be filled in this build.</summary>
            public int Opens;
        }

        /// <summary>The six seats of the design. The first Defs.LeadSeats.Length are open in this build.</summary>
        public static readonly Seat[] Seats =
        {
            new Seat { Name = "Chief Engineer", Short = "Chief", Icon = "icons/rp", Effect = "+10% research points, and +1% on every phone's scores per 2 skill", Opens = 1 },
            new Seat { Name = "Ops Lead", Short = "Supply", Icon = "icons/stat_delivery", Effect = "Boxes arrive a week sooner, 10% fewer faults", Opens = 1 },
            new Seat { Name = "Industrial Designer", Short = "Design", Icon = "icons/axis_build", Effect = "Samples a week faster, better build", Opens = 2 },
            new Seat { Name = "Marketing Lead", Short = "Ads", Icon = "icons/stat_reach", Effect = "Ads reach 15% more people", Opens = 2 },
            new Seat { Name = "Deal Maker", Short = "Deals", Icon = "icons/nav_deals", Effect = "Callers are more patient", Opens = 3 },
            new Seat { Name = "Finance Lead", Short = "Money", Icon = "icons/nav_money", Effect = "Cheaper loans", Opens = 4 },
        };

        public static bool SeatOpen(int seat) { return seat < Defs.LeadSeats.Length; }

        public static string SeatName(int seat) { return seat < Defs.LeadSeats.Length ? Defs.LeadSeats[seat] : (seat < Seats.Length ? Seats[seat].Name : "Seat"); }

        /// <summary>What a seat does with this lead in it, with the lead's numbers.</summary>
        public static string SeatEffect(int seat, Lead l)
        {
            if (seat == 0 && l != null) return "+10% research points and +" + (l.Skill / 2) + "% on every phone's scores";
            return seat < Seats.Length ? Seats[seat].Effect : "";
        }

        /// <summary>Trait effect text, and whether the simulation applies it yet.</summary>
        /// <summary>The trait line for a lead: Frugal names the part family it makes cheaper.</summary>
        public static string TraitEffect(Lead l, out bool active)
        {
            string t = TraitEffect(l != null ? l.Trait : null, out active);
            if (l != null && l.Trait == "Frugal") t = "Unit cost −4% on " + ResearchModel.PlainTrack(Game.FrugalFamily(l)).ToLowerInvariant() + " parts";
            return t;
        }

        public static string TraitEffect(string trait, out bool active)
        {
            active = false;
            switch (trait)
            {
                case "Showman": active = true; return "More buzz in the first 4 weeks of every launch";
                case "Perfectionist": active = true; return "20% fewer faults on new phones";
                case "Thermal Whisperer": active = true; return "Cooling parts work 8% better";
                case "Packer": active = true; return "Auto-arrange finds more room, often 1 or 2 battery squares";
                case "Frugal": active = true; return "Unit cost −4% on one part family";
                case "Steady Hands": active = true; return "New parts cause half the usual extra faults";
                case "Night Owl": active = true; return "Overtime hurts the mood half as much";
                case "Ex-Kobbel": active = true; return "Tells you Kobbel's next phone up to 4 weeks early";
                default: return "";
            }
        }

        /// <summary>The trait's badge.</summary>
        public static string TraitIcon(string trait)
        {
            switch (trait)
            {
                case "Showman": return "icons/stat_reach";
                case "Perfectionist": return "icons/state_ok";
                case "Thermal Whisperer": return "icons/stat_heat";
                case "Packer": return "icons/stat_space";
                case "Frugal": return "icons/stat_cost";
                case "Steady Hands": return "icons/axis_build";
                case "Night Owl": return "icons/fx_morale";
                case "Ex-Kobbel": return "people/emblem_kobbel";
                default: return "icons/star";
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
}
