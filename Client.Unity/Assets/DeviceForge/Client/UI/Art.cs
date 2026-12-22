using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client.UI
{
    /// <summary>
    /// The game's pictures: Resources/DFArt/&lt;group&gt;/&lt;name&gt;.png, asked for as "group/name" (docs/VISUAL.md §2).
    /// Loaded once and kept; big scenes are dropped with <see cref="Release"/>. A file that is not there is logged once,
    /// listed in <see cref="Missing"/> (for the smoke run) and drawn as a coloured tile by <see cref="Picture"/>.
    /// </summary>
    public static class Art
    {
        private const string Root = "DFArt/";
        // null: asked for, and there is no such file
        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly SortedSet<string> MissingKeys = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>Raised before Release drops a texture: pictures on screen that show it let go of it.</summary>
        internal static event Action<string> Releasing;

        /// <summary>The picture, or null when there is none (then it is listed in Missing).</summary>
        public static Texture2D Tex(string key)
        {
            var t = Find(key);
            if (t == null && !string.IsNullOrEmpty(key) && MissingKeys.Add(key)) Debug.LogWarning("[DeviceForge] missing picture: " + key);
            return t;
        }

        /// <summary>True when the picture exists. Asking does not count as missing.</summary>
        public static bool Has(string key) { return Find(key) != null; }

        private static Texture2D Find(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Texture2D t;
            if (Cache.TryGetValue(key, out t)) return t;
            t = Resources.Load<Texture2D>(Root + key);
            Cache[key] = t;
            return t;
        }

        /// <summary>The first of these pictures that exists, else the first one (so that it is reported).</summary>
        public static string First(params string[] keys)
        {
            foreach (var k in keys) if (Has(k)) return k;
            return keys.Length > 0 ? keys[0] : null;
        }

        /// <summary>Every picture that was asked for and is not in the game, sorted.</summary>
        public static IEnumerable<string> Missing { get { return MissingKeys; } }
        public static int MissingCount { get { return MissingKeys.Count; } }

        /// <summary>Loads pictures ahead of time, so the first frame of a scene does not hitch.</summary>
        public static void Preload(params string[] keys) { foreach (var k in keys) Tex(k); }

        /// <summary>Drops loaded pictures whose key starts with the prefix ("scenes/room_"), except `keep`. They load again when asked for.</summary>
        public static void Release(string prefix, string keep = null)
        {
            var drop = new List<string>();
            foreach (var kv in Cache) if (kv.Value != null && kv.Key != keep && kv.Key.StartsWith(prefix, StringComparison.Ordinal)) drop.Add(kv.Key);
            foreach (var k in drop)
            {
                Releasing?.Invoke(k);
                var t = Cache[k];
                Cache.Remove(k);
                Resources.UnloadAsset(t);
            }
        }

        // ---------------------------------------------------------------- gradients

        private static readonly Dictionary<ulong, Texture2D> Gradients = new Dictionary<ulong, Texture2D>();

        private static uint Pack(Color32 c) { return (uint)(c.r << 24) | (uint)(c.g << 16) | (uint)(c.b << 8) | c.a; }

        /// <summary>A 4 x 64 texture from the top colour to the bottom colour (UI Toolkit has no gradients). Cached.</summary>
        public static Texture2D Gradient(Color top, Color bottom)
        {
            ulong key = ((ulong)Pack(top) << 32) | Pack(bottom);
            Texture2D t;
            if (Gradients.TryGetValue(key, out t) && t != null) return t;
            const int w = 4, h = 64;
            t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave, name = "gradient" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                Color32 c = Color.Lerp(bottom, top, y / (h - 1f));   // texture rows run bottom to top
                for (int x = 0; x < w; x++) px[y * w + x] = c;
            }
            t.SetPixels32(px);
            t.Apply(false, true);
            Gradients[key] = t;
            return t;
        }
    }
}
