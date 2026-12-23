using System;
using System.Globalization;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.Screens
{
    /// <summary>
    /// Read-only helpers for the spec sheet (docs/DEPTH.md 3 and 7.2): which phone the numbers are shown on, the picture and
    /// colour of a line, prices in short form, and a number that rolls from before to after. Nothing here changes the game.
    /// </summary>
    public static class ResearchModel
    {
        // ---------------------------------------------------------------- names of 0.2.0 (the review and the market still say them)

        private static readonly string[] PlainTracks = { "Chip", "Cooling", "Radio", "Screen", "Battery", "Body" };
        private static readonly string[][] PlainTiers =
        {
            new[] { "First chip", "Faster chip", "Quick chip", "Smart chip", "Turbo chip", "Super chip" },
            new[] { "Warm chips", "Cool chips", "Cooler chips", "Coolest chips" },
            new[] { "Voice radio", "Text radio", "Data radio", "Fast radio", "Wide radio" },
            new[] { "Plain screen", "Grey screen", "Colour screen", "Bright screen", "Fine screen" },
            new[] { "Nickel battery", "Lithium battery", "Strong lithium", "Slim lithium" },
            new[] { "Hand built", "Slim body", "Short keys", "Tight body", "Slider body" },
        };

        public static string PlainTrack(TrackId t) { return PlainTracks[(int)t]; }
        public static string PlainName(TrackId t, int tier)
        {
            var n = PlainTiers[(int)t];
            if (tier >= 1 && tier <= n.Length) return n[tier - 1];
            var line = Defs.LineOf(t);
            var g = line.HasValue ? Lines.Gen(line.Value, tier) : null;
            return g != null ? g.Name : PlainTracks[(int)t] + " " + tier;
        }

        // ---------------------------------------------------------------- pictures and colours of the nine lines

        private static readonly Color[] LineColors =
        {
            ArtKeys.Silicon, Theme.Hex(0xE0408F), Theme.Hex(0xA9602C), ArtKeys.DisplayC, Theme.Hex(0x7083A8), ArtKeys.CellsC, ArtKeys.RadioC, Theme.Hex(0x1E9E54), ArtKeys.Assembly,
        };

        public static Color LineColor(LineId line) { return LineColors[Mathf.Clamp((int)line, 0, LineColors.Length - 1)]; }

        /// <summary>The picture of the newest thing a line has; for a camera that is not there yet, its first one.</summary>
        public static string LinePicture(Game g, LineId line)
        {
            var d = Lines.Gen(line, Math.Max(1, g.BestGen(line)));
            return d != null ? d.Picture : "parts/part_unknown";
        }

        private static readonly string[] ExtraKeys = { "torch", "music", "loud", "card", "flash", "way", "front", "finger", "pay", "seal", "air", "face", "big", "sky", "magnet" };

        /// <summary>The drawn picture of an extra (1 to 15).</summary>
        public static string ExtraPicture(int id) { return "parts/extra_" + ExtraKeys[Mathf.Clamp(id, 1, ExtraKeys.Length) - 1]; }

        /// <summary>"Sep 2002" for a week of the calendar.</summary>
        public static string Month(int week)
        {
            int year = Defs.StartYear + week / 52, month = Math.Min(11, week % 52 * 12 / 52);
            return CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month + 1) + " " + year;
        }
        public static string Month(int year, int month) { return CultureInfo.InvariantCulture.DateTimeFormat.GetAbbreviatedMonthName(month) + " " + year; }

        public static Project ProjectOn(Game g, LineId line)
        {
            foreach (var p in g.S.Tech.Projects) if (p.Line == (int)line) return p;
            return null;
        }

        /// <summary>How far a breakthrough is, 0 to 1.</summary>
        public static float Share(Project p) { return p.Work > 0 ? Mathf.Clamp01((float)(p.Done / p.Work)) : 0; }

        // ---------------------------------------------------------------- the phone the numbers are shown on

        /// <summary>The newest phone the player can still change, else a preview of what follows the newest one, else null.</summary>
        public static Design Phone(Game g)
        {
            if (g == null) return null;
            Design open = null, any = null;
            foreach (var x in g.S.Designs)
            {
                if (x.Owner >= 0) continue;
                any = x;
                if (!x.Locked) open = x;
            }
            if (open != null) return open;
            foreach (var p in g.S.Products) if (p.Owner < 0 && p.Design != null) any = p.Design;
            return any != null ? g.PreviewSuccessor(any) : null;
        }

        /// <summary>The design the Bench has selected, else the newest unlocked player design, else the newest player design.</summary>
        public static Design PreviewDesign(Game g)
        {
            var d = g.DesignById(Session.SelectedDesignId);
            return d != null && d.Owner < 0 ? d : Phone(g);
        }

        /// <summary>
        /// The phone with the newest generation of one line in it (a copy; the player's design stays as it is), so that the large
        /// number, Stronger, Leaner and the breakthrough all speak of the same phone.
        /// </summary>
        public static Design Fitted(Game g, Design on, LineId line)
        {
            int best = g.BestGen(line);
            if (on == null || best < 1 || line == LineId.Body || on.Gen(line) == best) return on;
            var d = on.Clone();
            string err;
            return g.SetGen(d, line, best, out err) ? d : on;
        }

        /// <summary>The number of a line as the company can make it today: on the player's phone when it has one, else the line's own.</summary>
        public static string Today(Game g, LineId line, SpecRow row)
        {
            int best = g.BestGen(line);
            // a body stays as thick as the player made it: what counts here is how thin it could be
            if (row != null && line != LineId.Body)
            {
                if (row.Next.Length > 0) return Short(row.Next);
                if (row.Now.Length > 0) return Short(row.Now);
            }
            return best < 1 ? "" : Short(Lines.Number(line, best, g.S.Tech.Strong[Game.TechKey(line, best)]));
        }

        // ---------------------------------------------------------------- words and numbers

        public static Color A(Color c, float a) { return new Color(c.r, c.g, c.b, a); }

        /// <summary>Short money for tiles and buttons: $304k, $4.10M, $306M, $1.2B.</summary>
        public static string CompactMoney(double v)
        {
            double a = Math.Abs(v);
            string s = v < 0 ? "−$" : "$";
            if (a >= 9.995e8) return s + (a / 1e9).ToString("0.0", CultureInfo.InvariantCulture) + "B";
            if (a >= 9.995e7) return s + (a / 1e6).ToString("0", CultureInfo.InvariantCulture) + "M";
            if (a >= 9.995e6) return s + (a / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + "M";
            if (a >= 9.995e5) return s + (a / 1e6).ToString("0.00", CultureInfo.InvariantCulture) + "M";
            if (a >= 1e4) return s + (a / 1e3).ToString("0", CultureInfo.InvariantCulture) + "k";
            if (a >= 1e3) return s + (a / 1e3).ToString("0.0", CultureInfo.InvariantCulture) + "k";
            return s + a.ToString("0", CultureInfo.InvariantCulture);
        }

        /// <summary>Core's figure for a narrow place: "4 things", "1.1M apps".</summary>
        public static string Short(string s) { return (s ?? "").Replace(" things to do", " things").Replace(" million apps", "M apps"); }

        /// <summary>A pair without what both begin with: 1.9" 40 nits and 1.9" 48 nits become 40 nits and 48 nits.</summary>
        public static void Pair(ref string before, ref string after)
        {
            before = Short(before); after = Short(after);
            int i = before.IndexOf("\" ", StringComparison.Ordinal);
            if (i > 0 && after.StartsWith(before.Substring(0, i + 2), StringComparison.Ordinal)) { before = before.Substring(i + 2); after = after.Substring(i + 2); }
        }

        public static string Weeks(int w) { return w == 1 ? "1 week" : w >= 999 ? "waits" : w + " weeks"; }
        public static string Points(double rp) { return Math.Ceiling(rp - 1e-9).ToString("0", CultureInfo.InvariantCulture); }

        /// <summary>
        /// Rolls a label from one figure to another when both are the same kind ("8.6 h" to "9.0 h"); otherwise it just shows
        /// the new one. The text ends exactly on "to".
        /// </summary>
        public static void Roll(Label l, string from, string to)
        {
            Tween.Cancel(l);
            double a, b; string pa, sa, pb, sb; int da, db;
            if (Tween.ReduceMotion || from == to || !Split(from, out pa, out a, out da, out sa) || !Split(to, out pb, out b, out db, out sb) || pa != pb || sa != sb)
            { l.text = to; return; }
            int d = Math.Max(da, db);
            string f = "F" + d;
            l.text = from;
            Tween.To(0.45f, k => l.text = pb + (a + (b - a) * k).ToString(f, CultureInfo.InvariantCulture) + sb, Tween.OutCubic, () => l.text = to, 0.15f, l);
        }

        /// <summary>The last number in a text, with what stands before and after it.</summary>
        private static bool Split(string s, out string pre, out double v, out int decimals, out string post)
        {
            pre = post = ""; v = 0; decimals = 0;
            if (string.IsNullOrEmpty(s)) return false;
            int end = s.Length - 1;
            while (end >= 0 && !char.IsDigit(s[end])) end--;
            if (end < 0) return false;
            int start = end;
            while (start > 0 && (char.IsDigit(s[start - 1]) || s[start - 1] == '.')) start--;
            string n = s.Substring(start, end - start + 1);
            int dot = n.IndexOf('.');
            decimals = dot < 0 ? 0 : n.Length - dot - 1;
            pre = s.Substring(0, start); post = s.Substring(end + 1);
            return double.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
        }
    }
}
