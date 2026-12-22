using System;
using System.Collections.Generic;
using System.Globalization;
using DeviceForge.Client.App;
using UnityEngine;

namespace DeviceForge.Client.Tutorial
{
    /// <summary>
    /// What the lesson, the goals and the first-time cards remember about one company: finished steps, stamped goals, seen
    /// cards, small counters. It lives in the company's own save (GameState.Seen, "id" or "id=value"), so loading an older
    /// save also brings back what was known then. Saves from before the lesson simply have nothing here.
    /// </summary>
    internal static class LessonStore
    {
        private static int Index(string id)
        {
            var g = Session.G;
            if (g == null) return -1;
            var list = g.S.Seen;
            for (int i = 0; i < list.Count; i++)
            {
                string s = list[i];
                if (s != null && s.StartsWith(id, StringComparison.Ordinal) && (s.Length == id.Length || s[id.Length] == '=')) return i;
            }
            return -1;
        }

        /// <summary>The value, "1" for a plain mark, "" when there is none.</summary>
        public static string Get(string id)
        {
            int i = Index(id);
            if (i < 0) return "";
            string s = Session.G.S.Seen[i];
            return s.Length == id.Length ? "1" : s.Substring(id.Length + 1);
        }

        public static void Set(string id, string value)
        {
            if (Session.G == null) return;
            var list = Session.G.S.Seen;
            int i = Index(id);
            if (string.IsNullOrEmpty(value)) { if (i >= 0) list.RemoveAt(i); return; }
            string s = value == "1" ? id : id + "=" + value;
            if (i < 0) list.Add(s); else list[i] = s;
        }

        public static bool Has(string id) { return Index(id) >= 0; }
        public static void Mark(string id) { Set(id, "1"); }
        public static void Forget(string id) { Set(id, null); }

        public static double Number(string id)
        {
            double v;
            return double.TryParse(Get(id), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : 0;
        }

        public static void SetNumber(string id, double v) { if (v == 0) Forget(id); else Set(id, v.ToString("R", CultureInfo.InvariantCulture)); }

        // ---- facts about this device, not about one company (a scripted run keeps them to itself)

        private static readonly HashSet<string> Scripted = new HashSet<string>();
        private static bool InScript { get { return GameApp.I != null && GameApp.I.SmokeDir != null; } }

        public static bool Device(string id) { return InScript ? Scripted.Contains(id) : PlayerPrefs.GetInt("df.lesson." + id, 0) == 1; }

        public static void MarkDevice(string id)
        {
            if (InScript) { Scripted.Add(id); return; }
            PlayerPrefs.SetInt("df.lesson." + id, 1);
            PlayerPrefs.Save();
        }
    }
}
