using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// What the game remembers on this device, with the same calls as PlayerPrefs, and in the real game it is PlayerPrefs. In
    /// a test run ("-touchrun dir") it is the file dir/prefs.txt instead: several test players run at the same time, each one
    /// must be a real first launch, and none may touch the settings of the person at this computer.
    /// </summary>
    public static class LocalPrefs
    {
        private static bool _asked;
        private static string _file;
        private static Dictionary<string, string> _values;

        /// <summary>The folder of a test run, or null in the real game.</summary>
        public static string TestDir { get { return Test ? Path.GetDirectoryName(_file) : null; } }

        private static bool Test
        {
            get
            {
                if (_asked) return _file != null;
                _asked = true;
                string dir = GameApp.Arg("-touchrun");
                if (dir == null) return false;
                _file = Path.Combine(dir, "prefs.txt");
                _values = new Dictionary<string, string>();
                try
                {
                    if (File.Exists(_file))
                        foreach (var l in File.ReadAllLines(_file)) { int at = l.IndexOf('='); if (at > 0) _values[l.Substring(0, at)] = l.Substring(at + 1); }
                }
                catch (IOException e) { Debug.LogWarning("test settings: " + e.Message); }
                return true;
            }
        }

        public static bool HasKey(string key) { return Test ? _values.ContainsKey(key) : PlayerPrefs.HasKey(key); }

        public static int GetInt(string key, int other = 0)
        {
            if (!Test) return PlayerPrefs.GetInt(key, other);
            string s; int v;
            return _values.TryGetValue(key, out s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : other;
        }

        public static float GetFloat(string key, float other = 0)
        {
            if (!Test) return PlayerPrefs.GetFloat(key, other);
            string s; float v;
            return _values.TryGetValue(key, out s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : other;
        }

        public static void SetInt(string key, int v) { if (Test) _values[key] = v.ToString(CultureInfo.InvariantCulture); else PlayerPrefs.SetInt(key, v); }
        public static void SetFloat(string key, float v) { if (Test) _values[key] = v.ToString("R", CultureInfo.InvariantCulture); else PlayerPrefs.SetFloat(key, v); }
        public static void DeleteKey(string key) { if (Test) _values.Remove(key); else PlayerPrefs.DeleteKey(key); }

        /// <summary>As on a phone: what was not saved is gone when the app is killed.</summary>
        public static void Save()
        {
            if (!Test) { PlayerPrefs.Save(); return; }
            var l = new List<string>();
            foreach (var kv in _values) l.Add(kv.Key + "=" + kv.Value);
            try { File.WriteAllLines(_file + ".tmp", l.ToArray()); if (File.Exists(_file)) File.Delete(_file); File.Move(_file + ".tmp", _file); }
            catch (IOException e) { Debug.LogWarning("test settings: " + e.Message); }
        }
    }
}
