using System;
using System.Collections.Generic;
using System.Globalization;
using DeviceForge.Core;

namespace DeviceForge.Client.Screens
{
    /// <summary>Core's numbers made short enough for a 44 u row, and small counts the bench needs. No Unity in here, so it can be tested alone.</summary>
    public static class BenchWords
    {
        /// <summary>"36 things to do" -> "36 things", "400,000 apps" -> "400k apps", "2 million apps" -> "2M apps", "6.3\" 1,300 nits" -> "6.3\" 1,300 nits".</summary>
        public static string Short(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace(" things to do", " things").Replace(" million apps", "M apps");
            int at = s.IndexOf(",000 apps", StringComparison.Ordinal);
            return at > 0 ? s.Substring(0, at) + "k apps" : s;
        }

        /// <summary>
        /// Before and now as two short texts. The unit is written once when both have the same ("8.6" and "14 h"); of a screen the
        /// size stays when it changed, else the brightness. before is "" when there is none, or when the two would not fit.
        /// </summary>
        public static void Pair(string before, string now, int room, out string was, out string value)
        {
            value = Short(now);
            was = Short(before);
            int q = value.IndexOf("\" ", StringComparison.Ordinal);
            if (q > 0)
            {
                int w = was.IndexOf("\" ", StringComparison.Ordinal);
                bool size = w > 0 && was.Substring(0, w) != value.Substring(0, q), light = w > 0 && was.Substring(w + 2) != value.Substring(q + 2);
                if (size && !light) { value = value.Substring(0, q + 1); was = was.Substring(0, w + 1); }
                else if (light && !size) { value = value.Substring(q + 2); was = was.Substring(w + 2); }
                // both changed: the whole of today's screen says more than half of each
            }
            // no room for both: the size of a screen says more
            q = value.IndexOf("\" ", StringComparison.Ordinal);
            if (q > 0 && value.Length > room + 2) { value = value.Substring(0, q + 1); int w = was.IndexOf('"'); if (w > 0) was = was.Substring(0, w + 1); }
            if (value.Length == 0 && was.Length == 0) return;
            if (was == value) { was = ""; return; }
            if (was.Length > 0)
            {
                string a, b;
                Split(was, out a, out string ua);
                Split(value, out b, out string ub);
                if (ua.Length > 0 && ua == ub) was = a;
            }
            if (was.Length + value.Length > room) was = "";
        }

        /// <summary>"8.6 h" -> "8.6" and " h".</summary>
        private static void Split(string s, out string number, out string unit)
        {
            int i = 0;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.' || s[i] == ',' || s[i] == '$')) i++;
            number = s.Substring(0, i);
            unit = s.Substring(i);
        }

        /// <summary>A number on its way from one text to another: k = 0 gives from, 1 gives to. Texts with another unit or shape simply change half way.</summary>
        public static string Roll(string from, string to, double k)
        {
            if (k >= 1) return to;
            if (k <= 0) return from;
            string a, b, ua, ub;
            Split(from ?? "", out a, out ua);
            Split(to ?? "", out b, out ub);
            string head = b.StartsWith("$", StringComparison.Ordinal) ? "$" : "";
            double x, y;
            if (ua != ub || a.StartsWith("$", StringComparison.Ordinal) != (head.Length > 0)
                || !double.TryParse(a.Replace("$", ""), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out x)
                || !double.TryParse(b.Replace("$", ""), NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out y)) return k < 0.5 ? from : to;
            int dot = b.IndexOf('.'), digits = dot < 0 ? 0 : b.Length - dot - 1;
            return head + (x + (y - x) * k).ToString((b.IndexOf(',') >= 0 ? "#,0" : "0") + (digits > 0 ? "." + new string('0', digits) : ""), CultureInfo.InvariantCulture) + ub;
        }

        /// <summary>Dollars with a sign: "+$1.20", "-$14".</summary>
        public static string Dollars(double v)
        {
            double a = Math.Abs(v);
            return (v < 0 ? "−$" : "+$") + a.ToString(a < 10 ? "0.00" : "0", CultureInfo.InvariantCulture);
        }

        public static string Signed(double v, string format, string unit) { return (v < 0 ? "−" : "+") + Math.Abs(v).ToString(format, CultureInfo.InvariantCulture) + unit; }

        /// <summary>Everything the Extras row counts: sound, buzz, infrared, the learned ones on the board, flash and seal.</summary>
        public static int Extras(Design d)
        {
            int n = (d.Flash ? 1 : 0) + (d.Seal ? 1 : 0);
            foreach (var p in d.Parts)
                if (p.Kind == (int)PartKind.Audio || p.Kind == (int)PartKind.Vibration || p.Kind == (int)PartKind.IrPort || p.Kind >= (int)PartKind.Torch) n++;
            return n;
        }

        /// <summary>
        /// After the body changed size or shape: every part that broke a rule by it (left its edge, hangs over the side, lies on the
        /// hinge or on another part) goes to the nearest place where it may lie, if there is one. The others stay where they are.
        /// </summary>
        public static void Settle(Design d)
        {
            int cols = Bench.Cols(d), rows = Bench.Rows(d), hinge = Bench.HingeRow(d);
            for (int i = 0; i < d.Parts.Count; i++)
            {
                var p = d.Parts[i];
                if (Free(d, i, p.X, p.Y, p.W, p.H, cols, rows, hinge)) continue;
                int best = int.MaxValue, bx = 0, by = 0, bw = 0, bh = 0;
                for (int o = 0; o < (p.W == p.H ? 1 : 2); o++)
                {
                    int w = o == 0 ? p.W : p.H, h = o == 0 ? p.H : p.W;
                    for (int y = 0; y + h <= rows; y++)
                        for (int x = 0; x + w <= cols; x++)
                        {
                            int far = Math.Abs(x - p.X) + Math.Abs(y - p.Y) + 3 * o;
                            if (far < best && Free(d, i, x, y, w, h, cols, rows, hinge)) { best = far; bx = x; by = y; bw = w; bh = h; }
                        }
                }
                if (best == int.MaxValue) continue;
                p.X = bx; p.Y = by; p.W = bw; p.H = bh;
            }
        }

        private static bool Free(Design d, int self, int x, int y, int w, int h, int cols, int rows, int hinge)
        {
            if (x < 0 || y < 0 || x + w > cols || y + h > rows) return false;
            if (!Bench.SpotOk((PartKind)d.Parts[self].Kind, d, x, y, w, h, cols, rows)) return false;
            for (int k = 0; k < d.Parts.Count; k++)
            {
                if (k == self) continue;
                var q = d.Parts[k];
                if (q.X < x + w && x < q.X + q.W && q.Y < y + h && y < q.Y + q.H) return false;
            }
            return true;
        }
    }
}
