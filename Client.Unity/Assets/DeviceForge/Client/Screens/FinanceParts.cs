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
    /// Weekly ledgers recorded on the client as the weeks pass, for the 13- and 52-week P&amp;L views.
    /// The save keeps only this week, this year and lifetime totals, so weeks played before this
    /// session (or before a load) are not in here; revenue is always exact from GameState.RevenueWeeks.
    /// </summary>
    public static class FinanceLedger
    {
        public sealed class WeekRow
        {
            public int Week;
            public double Revenue, Cogs, Payroll, Research, Marketing, Facilities, Tooling, Interest, Other;
        }

        private static readonly List<WeekRow> Rows = new List<WeekRow>();
        private static Game _game;

        [AppInit]
        private static void Register(Shell shell)
        {
            Session.OnWeek += _ => Record();
        }

        private static bool Sync(Game g)
        {
            if (g == null) return false;
            if (!ReferenceEquals(g, _game)) { Rows.Clear(); _game = g; }
            return true;
        }

        // Core keeps spending booked between ticks in Week0 and closes the whole week into S.LastWeek.
        private static void Record()
        {
            var g = Session.G;
            if (!Sync(g)) return;
            var w = g.S.LastWeek;
            if (w == null) return;
            Rows.Add(new WeekRow
            {
                Week = g.S.Week - 1, Revenue = w.Revenue, Cogs = w.Cogs, Payroll = w.Payroll, Research = w.Research,
                Marketing = w.Marketing, Facilities = w.Facilities, Tooling = w.Tooling, Interest = w.Interest, Other = w.Other,
            });
            while (Rows.Count > 104) Rows.RemoveAt(0);
        }

        /// <summary>The recorded weeks among the last n (for the current game only).</summary>
        public static List<WeekRow> Last(int n)
        {
            var list = new List<WeekRow>();
            var g = Session.G;
            if (g == null || !ReferenceEquals(g, _game)) return list;
            foreach (var r in Rows) if (r.Week >= g.S.Week - n) list.Add(r);
            return list;
        }
    }

    /// <summary>
    /// Cash over time with the overdraft floor, the zero line, the "now" divider and a dashed
    /// 12-week forecast with its band (§11.3, §13.2 Finance).
    /// </summary>
    public sealed class CashChart : Drawn
    {
        public readonly List<float> History = new List<float>();
        public readonly List<float> Forecast = new List<float>();   // starts at the last history value
        public float Floor;
        public float Reveal = 1;
        public Color Color = Theme.Lime;
        public float Lo, Hi;

        public void Set(IList<float> history, IList<float> forecast, float floor)
        {
            History.Clear(); History.AddRange(history);
            Forecast.Clear(); Forecast.AddRange(forecast);
            Floor = floor;
            float lo = Mathf.Min(0, floor), hi = 1;
            foreach (var v in History) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
            foreach (var v in Forecast) { lo = Mathf.Min(lo, v); hi = Mathf.Max(hi, v); }
            float pad = (hi - lo) * 0.08f;
            Lo = lo - pad; Hi = hi + pad;
            Redraw();
        }

        public void Animate() { Tween.To(0.8f, k => { Reveal = k; Redraw(); }, Tween.InOutCubic, null, 0, this); }

        public float YOf(Rect r, float v) { return r.yMax - r.height * (v - Lo) / Mathf.Max(1, Hi - Lo); }

        protected override void Draw(Painter2D p, Rect r)
        {
            int nh = History.Count, nf = Forecast.Count;
            int total = Mathf.Max(2, nh + Mathf.Max(0, nf - 1));
            float X(int i) { return r.xMin + r.width * i / (total - 1); }

            // below the floor: a red wash
            float fy = YOf(r, Floor);
            if (fy < r.yMax)
            {
                p.fillColor = new Color(Theme.Red.r, Theme.Red.g, Theme.Red.b, 0.07f);
                p.BeginPath(); p.MoveTo(new Vector2(r.xMin, fy)); p.LineTo(new Vector2(r.xMax, fy)); p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax)); p.ClosePath(); p.Fill();
            }
            // grid and zero line
            for (int i = 1; i < 4; i++) Line(p, new Vector2(r.xMin, r.yMin + r.height * i / 4), new Vector2(r.xMax, r.yMin + r.height * i / 4), Theme.Hairline, 1);
            float zy = YOf(r, 0);
            Line(p, new Vector2(r.xMin, zy), new Vector2(r.xMax, zy), Theme.TextFaint, 1);
            for (float x = r.xMin; x < r.xMax; x += 12) Line(p, new Vector2(x, fy), new Vector2(Mathf.Min(x + 6, r.xMax), fy), Theme.Red, 1.5f);

            if (nh >= 2)
            {
                int shown = Mathf.Max(2, Mathf.CeilToInt(nh * Reveal));
                p.fillColor = new Color(Color.r, Color.g, Color.b, 0.12f);
                p.BeginPath(); p.MoveTo(new Vector2(X(0), zy));
                for (int i = 0; i < shown; i++) p.LineTo(new Vector2(X(i), YOf(r, History[i])));
                p.LineTo(new Vector2(X(shown - 1), zy)); p.ClosePath(); p.Fill();
                p.strokeColor = Color; p.lineWidth = 2.5f; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
                p.BeginPath(); p.MoveTo(new Vector2(X(0), YOf(r, History[0])));
                for (int i = 1; i < shown; i++) p.LineTo(new Vector2(X(i), YOf(r, History[i])));
                p.Stroke();
                // colour the last point by state
                var last = History[shown - 1];   // the dot rides the line's end while it draws in
                Circle(p, new Vector2(X(shown - 1), YOf(r, last)), 5, last < Floor ? Theme.Red : last < 0 ? Theme.Warn : Color);
            }
            // now divider and the forecast
            if (nf >= 2 && Reveal >= 0.99f)
            {
                float nx = X(nh - 1);
                for (float y = r.yMin; y < r.yMax; y += 8) Line(p, new Vector2(nx, y), new Vector2(nx, Mathf.Min(r.yMax, y + 4)), Theme.TextFaint, 1);
                // widening uncertainty band: ±(4% of the range) growing with the horizon
                float band = (Hi - Lo) * 0.04f;
                p.fillColor = new Color(Theme.Amber.r, Theme.Amber.g, Theme.Amber.b, 0.08f);
                p.BeginPath();
                p.MoveTo(new Vector2(nx, YOf(r, Forecast[0])));
                for (int i = 1; i < nf; i++) p.LineTo(new Vector2(X(nh - 1 + i), YOf(r, Forecast[i] + band * i / (nf - 1) * 3)));
                for (int i = nf - 1; i >= 1; i--) p.LineTo(new Vector2(X(nh - 1 + i), YOf(r, Forecast[i] - band * i / (nf - 1) * 3)));
                p.ClosePath(); p.Fill();
                for (int i = 1; i < nf; i++)
                {
                    var a = new Vector2(X(nh - 2 + i), YOf(r, Forecast[i - 1]));
                    var b = new Vector2(X(nh - 1 + i), YOf(r, Forecast[i]));
                    Line(p, a, Vector2.Lerp(a, b, 0.6f), Theme.Amber, 2);
                }
                var end = Forecast[nf - 1];
                Circle(p, new Vector2(X(nh - 2 + nf), YOf(r, end)), 4, end < Floor ? Theme.Red : Theme.Amber);
            }
        }
    }

    /// <summary>Forecast helper: the simple 12-week cash projection the Finance screen and its tips share.</summary>
    public static class CashForecast
    {
        public sealed class Result
        {
            public readonly List<float> Cash = new List<float>();
            public double Revenue, Payroll, Upkeep, Marketing, Loans, Batches;
            public double Burn { get { return Payroll + Upkeep + Marketing + Loans; } }
            public int FloorWeek = -1;    // first forecast week below the floor, -1 if none
        }

        /// <summary>
        /// Weekly revenue is the average of the last 8 weeks; costs are this week's payroll, rent or
        /// upkeep, marketing and loan instalments; batch balances fall due on their arrival week.
        /// </summary>
        public static Result Run(Game g, int weeks = 12)
        {
            var res = new Result();
            var rw = g.S.RevenueWeeks;
            int n = Math.Min(8, rw.Count);
            double rev = 0;
            for (int i = rw.Count - n; i < rw.Count; i++) rev += rw[i];
            res.Revenue = n > 0 ? rev / n : 0;
            res.Payroll = g.WeeklyPayroll();
            res.Upkeep = g.Facility.WeeklyCost;
            foreach (var p in g.S.Products) if (p.Owner < 0 && g.OnSale(p)) res.Marketing += p.Marketing;
            foreach (var l in g.S.Loans) res.Loans += l.Payment;
            double cash = g.S.Cash;
            res.Cash.Add((float)cash);
            double floor = g.OverdraftFloor;
            for (int k = 0; k < weeks; k++)
            {
                double outflow = res.Payroll + res.Upkeep + res.Marketing;
                foreach (var l in g.S.Loans) if (k < l.WeeksLeft) outflow += l.Payment;
                foreach (var p in g.S.Products)
                {
                    if (p.Owner >= 0) continue;
                    foreach (var b in p.Batches)
                    {
                        int due = Math.Max(0, b.ArrivalWeek - g.S.Week);
                        if (due == k) { outflow += b.Remaining; res.Batches += b.Remaining; }
                    }
                }
                if (cash < 0) outflow += -cash * Defs.OverdraftRate / 52;
                cash += res.Revenue - outflow;
                res.Cash.Add((float)cash);
                if (res.FloorWeek < 0 && cash < floor) res.FloorWeek = k + 1;
            }
            return res;
        }
    }

    /// <summary>A horizontal headroom meter: where cash sits between the overdraft floor and a comfortable level.</summary>
    public sealed class Headroom : Drawn
    {
        public float Floor, Cash, Top;
        protected override void Draw(Painter2D p, Rect r)
        {
            FillRoundRect(p, r, r.height / 2, Theme.Hairline);
            float span = Mathf.Max(1, Top - Floor);
            float k = Mathf.Clamp01((Cash - Floor) / span);
            float zx = r.xMin + r.width * Mathf.Clamp01((0 - Floor) / span);
            var c = Cash < Floor ? Theme.Red : Cash < 0 ? Theme.Warn : Theme.Lime;
            if (k > 0.001f) FillRoundRect(p, new Rect(r.xMin, r.yMin, Mathf.Max(r.height, r.width * k), r.height), r.height / 2, c);
            Line(p, new Vector2(zx, r.yMin - 4), new Vector2(zx, r.yMax + 4), Theme.Text, 2);
        }
    }
}
