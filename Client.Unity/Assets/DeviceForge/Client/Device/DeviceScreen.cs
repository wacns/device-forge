using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// The device's own screen (§5.8), drawn in code per display tier. The pixel counts follow the §5.8
    /// table turned to the E1 portrait panel: mono 64 x 96 (t1), 4-grey 96 x 128 (t2), 256-colour
    /// passive 120 x 160 (t3), colour active 168 x 224 (t4-t5) and 240 x 320 (t6+). Each is upscaled
    /// with a visible pixel grid, so research visibly sharpens the object.
    /// </summary>
    public static partial class DeviceScreen
    {
        public enum Look { Mono = 0, Grey = 1, Passive = 2, Active = 3, ActiveHigh = 4 }

        public static Look LookFor(int displayTier)
        {
            if (displayTier <= 1) return Look.Mono;
            if (displayTier == 2) return Look.Grey;
            if (displayTier == 3) return Look.Passive;
            if (displayTier <= 5) return Look.Active;
            return Look.ActiveHigh;
        }

        internal static void Spec(Look l, out int w, out int h, out int up, out float grid, out float falloff)
        {
            switch (l)
            {
                case Look.Mono: w = 64; h = 96; up = 4; grid = 0.16f; falloff = 0.55f; return;
                case Look.Grey: w = 96; h = 128; up = 3; grid = 0.12f; falloff = 0.45f; return;
                case Look.Passive: w = 120; h = 160; up = 2; grid = 0.08f; falloff = 0.3f; return;
                case Look.Active: w = 168; h = 224; up = 2; grid = 0.03f; falloff = 0.18f; return;
                default: w = 240; h = 320; up = 2; grid = 0f; falloff = 0.1f; return;
            }
        }

        // Mono LCD: yellow-green backlight and near-black liquid crystal.
        private static readonly Color MonoBg = new Color(0.58f, 0.73f, 0.33f);
        private static readonly Color MonoInk = new Color(0.08f, 0.14f, 0.07f);
        private static readonly Color GreyBg = new Color(0.69f, 0.75f, 0.70f);
        private static readonly Color GreyInk = new Color(0.09f, 0.12f, 0.12f);
        private static Color Grey(int level) { return Color.Lerp(GreyBg, GreyInk, level / 3f); }

        /// <summary>The colour the keypad backlight glows for this display generation.</summary>
        public static Color Backlight(int displayTier, Color company)
        {
            switch (LookFor(displayTier))
            {
                case Look.Mono: return new Color(0.55f, 1f, 0.32f);
                case Look.Grey: return new Color(0.55f, 0.95f, 0.78f);
                case Look.Passive: return new Color(0.55f, 0.78f, 1f);
                default: return Color.Lerp(new Color(0.85f, 0.92f, 1f), company, 0.35f);
            }
        }

        /// <summary>How bright the panel reads with the backlight off (mono LCDs stay legible in room light).</summary>
        public static float OffLevel(int displayTier)
        {
            var l = LookFor(displayTier);
            return l == Look.Mono ? 0.42f : l == Look.Grey ? 0.34f : 0.05f;
        }

        public static Texture2D NewTarget(int displayTier)
        {
            int w, h, up; float grid, falloff;
            Spec(LookFor(displayTier), out w, out h, out up, out grid, out falloff);
            return new Texture2D(w * up, h * up, TextureFormat.RGBA32, true)
            {
                name = "DeviceScreen", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave,
            };
        }

        // ------------------------------------------------------------------ home screen (cached)

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static readonly List<string> CacheOrder = new List<string>();

        /// <summary>
        /// The idle home screen for a display tier: brand, clock, the game's month and year, and a small
        /// menu. Cached by its inputs, so calling it every rebuild is cheap.
        /// </summary>
        public static Texture2D Home(int displayTier, Color company, string brand, string date)
        {
            var look = LookFor(displayTier);
            string key = (int)look + "|" + ColorUtility.ToHtmlStringRGB(company) + "|" + brand + "|" + date;
            Texture2D tex;
            if (Fetch(key, out tex)) return tex;
            tex = NewTarget(displayTier);
            int w, h, up; float grid, falloff;
            Spec(look, out w, out h, out up, out grid, out falloff);
            var c = new PixelCanvas(w, h);
            string b = PixelCanvas.Printable(brand, 24);
            string dt = PixelCanvas.Printable(date, 12);
            switch (look)
            {
                case Look.Mono: DrawMono(c, b, dt); break;
                case Look.Grey: DrawGrey(c, b, dt); break;
                case Look.Passive: DrawPassive(c, b, dt); break;
                default: DrawActive(c, b, dt, company); break;
            }
            c.Upload(tex, up, grid, falloff);
            Keep(key, tex);
            return tex;
        }

        private static bool Fetch(string key, out Texture2D tex)
        {
            if (!Cache.TryGetValue(key, out tex) || tex == null) return false;
            CacheOrder.Remove(key); CacheOrder.Add(key);
            return true;
        }

        private static void Keep(string key, Texture2D tex)
        {
            Cache[key] = tex; CacheOrder.Remove(key); CacheOrder.Add(key);
            // At most about 16 MB of screens (small ones are cheap, a 2020s panel is 1 MB).
            long bytes = 0;
            foreach (var t in Cache.Values) if (t != null) bytes += t.width * t.height * 16L / 3;
            while (CacheOrder.Count > 4 && bytes > 16L << 20)
            {
                Texture2D old;
                if (Cache.TryGetValue(CacheOrder[0], out old) && old != null) { bytes -= old.width * old.height * 16L / 3; Object.Destroy(old); }
                Cache.Remove(CacheOrder[0]); CacheOrder.RemoveAt(0);
            }
        }

        private const string Clock = "10:08";

        private static string Fit(string s, int maxPx, int scale)
        {
            while (s.Length > 0 && PixelCanvas.TextW(s, scale) > maxPx) s = s.Substring(0, s.Length - 1);
            return s.TrimEnd();
        }

        private static void Status(PixelCanvas c, Color ink, Color fill, int scale)
        {
            // Antenna mast and five signal bars on the left, battery with three cells on the right.
            int s = scale;
            c.Rect(1 * s, 1 * s, 3 * s, 1 * s, ink); c.Rect(2 * s, 2 * s, 1 * s, 5 * s, ink);
            for (int i = 0; i < 5; i++) c.Rect((5 + i * 2) * s, (6 - i) * s, 1 * s, (1 + i) * s, ink);
            int bx = c.W - 13 * s;
            c.Frame(bx, 1 * s, 11 * s, 6 * s, ink);
            c.Rect(bx + 11 * s, 3 * s, 1 * s, 2 * s, ink);
            for (int k = 0; k < 3; k++) c.Rect(bx + (2 + k * 3) * s, 3 * s, 2 * s, 2 * s, fill);
        }

        private static void DrawMono(PixelCanvas c, string brand, string date)
        {
            c.Clear(MonoBg);
            Status(c, MonoInk, MonoInk, 1);
            c.TextCentered(11, Fit(brand, 62, 1), MonoInk);
            for (int x = 2; x < c.W - 2; x += 2) c.Rect(x, 21, 1, 1, MonoInk);
            c.Text((c.W - PixelCanvas.TextW(Clock, 2)) / 2, 27, Clock, MonoInk, 2);
            c.TextCentered(46, date, MonoInk);
            // A tiny menu: three 1-bit icons, the first one selected.
            string[][] icons = { PixelCanvas.IconMail, PixelCanvas.IconPerson, PixelCanvas.IconBell };
            for (int k = 0; k < 3; k++)
            {
                int x = 6 + k * 21, y = 62;
                c.Icon(x, y, icons[k], MonoInk);
                if (k == 0) c.Frame(x - 2, y - 2, 13, 11, MonoInk);
            }
            c.TextCentered(75, "MESSAGES", MonoInk);
            c.Rect(0, 85, c.W, 11, MonoInk);
            c.TextCentered(87, "MENU", MonoBg);
            // LCD ghosting: crystals switching slowly leave a faint copy one pixel to the right.
            var src = (Color[])c.Px.Clone();
            for (int y = 0; y < c.H; y++)
                for (int x = 1; x < c.W; x++)
                {
                    bool inkLeft = src[y * c.W + x - 1].g < 0.4f, bgHere = src[y * c.W + x].g > 0.4f;
                    if (inkLeft && bgHere) c.Blend(x, y, MonoInk, 0.16f);
                }
        }

        private static void DrawGrey(PixelCanvas c, string brand, string date)
        {
            c.Clear(Grey(0));
            for (int y = 0; y < 10; y++) c.Rect(0, y, c.W, 1, Grey(1), 0.5f);
            Status(c, Grey(3), Grey(2), 1);
            // Company mark: a rounded tile with the brand initial.
            string initial = brand.Length > 0 ? brand.Substring(0, 1) : "S";
            c.RoundRect(38, 14, 20, 20, 5, Grey(3));
            c.Text(48 - PixelCanvas.TextW(initial, 2) / 2, 17, initial, Grey(0), 2);
            c.TextCentered(38, Fit(brand, 92, 1), Grey(3));
            c.Rect(8, 49, c.W - 16, 1, Grey(1));
            int cx = (c.W - PixelCanvas.TextW(Clock, 3)) / 2;
            c.Text(cx + 1, 56, Clock, Grey(1), 3);
            c.Text(cx, 55, Clock, Grey(3), 3);
            c.TextCentered(81, date, Grey(2));
            string[][] icons = { PixelCanvas.IconMail, PixelCanvas.IconPerson, PixelCanvas.IconBell };
            for (int k = 0; k < 3; k++)
            {
                int x = 10 + k * 28, y = 94;
                c.RoundRect(x, y, 21, 15, 3, k == 0 ? Grey(2) : Grey(1));
                c.Icon(x + 6, y + 4, icons[k], k == 0 ? Grey(0) : Grey(3));
            }
            c.Rect(0, 115, c.W, 13, Grey(3));
            c.TextCentered(118, "MENU", Grey(0));
            c.Text(c.W - 4 - PixelCanvas.TextW("NAMES", 1), 118, "NAMES", Grey(1));
            // Snap to the four grey levels the panel can show.
            for (int i = 0; i < c.Px.Length; i++)
            {
                float t = Mathf.InverseLerp(GreyBg.g, GreyInk.g, c.Px[i].g);
                c.Px[i] = Grey(Mathf.Clamp(Mathf.RoundToInt(t * 3f), 0, 3));
            }
        }

        private static readonly Color[] TileColors =
        {
            new Color(0.98f, 0.76f, 0.16f), new Color(0.22f, 0.78f, 0.42f), new Color(0.86f, 0.28f, 0.62f), new Color(0.98f, 0.48f, 0.16f),
        };

        private static void DrawPassive(PixelCanvas c, string brand, string date)
        {
            c.Gradient(new Color(0.03f, 0.08f, 0.30f), new Color(0.0f, 0.40f, 0.50f));
            c.Glow(c.W * 0.75f, c.H * 0.25f, c.W * 0.5f, new Color(0.25f, 0.35f, 0.7f), 0.35f);
            c.Rect(0, 0, c.W, 11, Color.black, 0.4f);
            Status(c, new Color(0.75f, 0.95f, 0.35f), new Color(0.4f, 0.95f, 0.4f), 1);
            c.TextCentered(16, Fit(brand, 116, 1), Color.white);
            int cx = (c.W - PixelCanvas.TextW(Clock, 3)) / 2;
            c.Text(cx + 1, 34, Clock, new Color(0, 0.05f, 0.15f), 3);
            c.Text(cx, 33, Clock, Color.white, 3);
            c.TextCentered(60, date, new Color(0.6f, 0.9f, 1f));
            string[][] icons = { PixelCanvas.IconMail, PixelCanvas.IconPerson, PixelCanvas.IconNote, PixelCanvas.IconGame };
            for (int k = 0; k < 4; k++)
            {
                int x = 6 + k * 28, y = 98;
                if (k == 0) c.Frame(x - 2, y - 2, 26, 26, Color.white);
                c.Rect(x, y, 22, 22, TileColors[k]);
                c.Rect(x, y, 22, 1, Color.white, 0.4f);
                c.Rect(x, y + 21, 22, 1, Color.black, 0.35f);
                c.Icon(x + 2, y + 4, icons[k], Color.white, 2);
            }
            c.TextCentered(130, "MESSAGES", Color.white);
            c.Rect(0, 147, c.W, 13, new Color(0.02f, 0.05f, 0.18f));
            c.Text(4, 150, "MENU", Color.white);
            c.Text(c.W - 4 - PixelCanvas.TextW("NAMES", 1), 150, "NAMES", Color.white);
            // 256 colours (3-3-2) with ordered dithering, and the slight smear of a passive panel.
            int[] bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
            for (int y = 0; y < c.H; y++)
            {
                Color prev = c.Px[y * c.W];
                for (int x = 0; x < c.W; x++)
                {
                    int i = y * c.W + x;
                    float th = (bayer[(y & 3) * 4 + (x & 3)] + 0.5f) / 16f - 0.5f;
                    var p = c.Px[i];
                    var q = new Color(Q(p.r, 7, th), Q(p.g, 7, th), Q(p.b, 3, th), 1);
                    c.Px[i] = Color.Lerp(q, prev, 0.22f);
                    prev = q;
                }
            }
        }

        private static float Q(float v, int levels, float th) { return Mathf.Clamp(Mathf.Round(v * levels + th), 0, levels) / levels; }

        private static void DrawActive(PixelCanvas c, string brand, string date, Color company)
        {
            float f = c.W / 168f;
            int S(float v) { return Mathf.RoundToInt(v * f); }
            var deep = company * 0.16f; deep.a = 1;
            var mid = company * 0.62f; mid.a = 1;
            c.Gradient(deep, mid);
            c.Glow(c.W * 0.22f, c.H * 0.72f, c.W * 0.55f, Color.Lerp(company, Color.white, 0.35f), 0.38f);
            c.Glow(c.W * 0.85f, c.H * 0.22f, c.W * 0.45f, Color.Lerp(company, new Color(1f, 0.75f, 0.35f), 0.55f), 0.22f);
            c.Rect(0, 0, c.W, S(12), Color.black, 0.32f);
            int ts = f >= 1.3f ? 2 : 1;
            Status(c, Color.white, Color.Lerp(Color.white, company, 0.4f), ts);
            int cs = Mathf.Max(3, S(4));
            int cx = (c.W - PixelCanvas.TextW(Clock, cs)) / 2, cy = S(28);
            c.Text(cx + S(1.5f), cy + S(1.5f), Clock, Color.black, cs, 0.3f);
            c.Text(cx, cy, Clock, Color.white, cs);
            c.TextCentered(cy + 7 * cs + S(8), date, Color.white, ts, 0.85f);
            c.TextCentered(cy + 7 * cs + S(22), Fit(brand, c.W - S(8), ts), Color.Lerp(company, Color.white, 0.6f), ts);
            string[][] icons = { PixelCanvas.IconMail, PixelCanvas.IconPerson, PixelCanvas.IconNote, PixelCanvas.IconGame };
            float tile = 30 * f, gap = (c.W - tile * 4) / 5f, ty = c.H - 66 * f;
            for (int k = 0; k < 4; k++)
            {
                float x = gap + k * (tile + gap);
                var top = Color.Lerp(TileColors[k], Color.white, 0.3f);
                c.RoundRect(x + 1, ty + 2, tile, tile, 8 * f, Color.black, null, 0.25f);
                var bottom = TileColors[k] * 0.85f; bottom.a = 1;
                c.RoundRect(x, ty, tile, tile, 8 * f, top, bottom);
                int isz = Mathf.Max(1, S(2));
                c.Icon(Mathf.RoundToInt(x + (tile - 9 * isz) * 0.5f), Mathf.RoundToInt(ty + (tile - 7 * isz) * 0.5f), icons[k], Color.white, isz);
            }
            c.Rect(0, c.H - S(16), c.W, S(16), Color.black, 0.3f);
            int sy = c.H - S(16) + (S(16) - 7 * ts) / 2;
            c.Text(S(6), sy, "MENU", Color.white, ts);
            c.Text(c.W - S(6) - PixelCanvas.TextW("NAMES", ts), sy, "NAMES", Color.white, ts);
        }

        // ------------------------------------------------------------------ boot (Power-on, §13.3)

        private static PixelCanvas _bootCanvas;
        private static Color[] _bootScratch;

        /// <summary>
        /// Draws one frame of the boot screen into target (from <see cref="NewTarget"/>): the company mark
        /// traced stroke by stroke as progress runs 0 to 1, then its initial and the brand name.
        /// </summary>
        public static void Boot(Texture2D target, PanelSpec panel, Color company, string brand, float progress)
        {
            var look = LookFor(panel.Screen);
            int w, h, up; float grid, falloff;
            panel.Pixels(out w, out h, out up, out grid, out falloff);
            if (_bootCanvas == null || _bootCanvas.W != w || _bootCanvas.H != h) _bootCanvas = new PixelCanvas(w, h);
            var c = _bootCanvas;
            Color bg, ink;
            switch (look)
            {
                case Look.Mono: bg = MonoBg; ink = MonoInk; break;
                case Look.Grey: bg = Grey(0); ink = Grey(3); break;
                case Look.Passive: bg = new Color(0.03f, 0.06f, 0.2f); ink = Color.white; break;
                default: bg = company * (panel.Slab && panel.Screen >= 8 ? 0f : 0.14f); bg.a = 1; ink = Color.Lerp(company, Color.white, 0.25f); break;
            }
            c.Clear(bg);
            float size = w * 0.42f, x0 = (w - size) * 0.5f, y0 = h * 0.36f - size * 0.5f, r = size * 0.24f;
            float stroke = Mathf.Max(1f, w / 56f);
            float trace = Mathf.Clamp01(progress / 0.6f);
            // Walk the rounded-square outline and stamp a dot along the traced part.
            int steps = Mathf.CeilToInt(size * 5f);
            for (int i = 0; i <= steps * trace; i++)
            {
                var p = OutlinePoint(i / (float)steps, x0, y0, size, r);
                c.Circle(p.x, p.y, stroke * 0.6f, ink);
            }
            if (trace > 0 && trace < 1)
            {
                var head = OutlinePoint(trace, x0, y0, size, r);
                c.Circle(head.x, head.y, stroke * 1.4f, ink, 0.5f);
            }
            string b = PixelCanvas.Printable(brand, 24);
            if (progress > 0.55f && b.Length > 0)
            {
                int s = Mathf.Max(2, Mathf.RoundToInt(size / 12f));
                string ini = b.Substring(0, 1);
                float a = Mathf.Clamp01((progress - 0.55f) / 0.15f);
                if (panel.Slab) c.StrokeCentered(w * 0.5f, y0 + size * 0.28f, ini, size * 0.44f, size * 0.07f, ink, a);
                else c.Text(Mathf.RoundToInt(w * 0.5f - PixelCanvas.TextW(ini, s) * 0.5f), Mathf.RoundToInt(y0 + size * 0.5f - 3.5f * s), ini, ink, s, a);
            }
            if (progress > 0.75f)
            {
                int ts = Mathf.Max(1, w / 120);
                float a = Mathf.Clamp01((progress - 0.75f) / 0.2f), cap = w * 0.055f;
                if (panel.Slab) c.StrokeCentered(w * 0.5f, y0 + size + h * 0.06f, PixelCanvas.StrokeFit(b, cap, w * 0.9f), cap, cap * 0.2f, ink, a);
                else c.TextCentered(Mathf.RoundToInt(y0 + size + h * 0.08f), Fit(b, w - 4, ts), ink, ts, a);
            }
            int n = target.width * target.height;
            if (_bootScratch == null || _bootScratch.Length != n) _bootScratch = new Color[n];
            c.Upload(target, up, grid, falloff, _bootScratch);
        }

        private static Vector2 OutlinePoint(float t, float x0, float y0, float size, float r)
        {
            // Clockwise from the top-left end of the top edge: four straight runs and four quarter arcs.
            float straight = size - 2 * r, arc = Mathf.PI * 0.5f * r;
            float total = 4 * (straight + arc);
            float d = Mathf.Repeat(t, 1f) * total;
            var corners = new[] { new Vector2(x0 + size - r, y0 + r), new Vector2(x0 + size - r, y0 + size - r), new Vector2(x0 + r, y0 + size - r), new Vector2(x0 + r, y0 + r) };
            var starts = new[] { new Vector2(x0 + r, y0), new Vector2(x0 + size, y0 + r), new Vector2(x0 + size - r, y0 + size), new Vector2(x0, y0 + size - r) };
            var dirs = new[] { Vector2.right, Vector2.up, Vector2.left, Vector2.down };
            for (int side = 0; side < 4; side++)
            {
                if (d <= straight) return starts[side] + dirs[side] * d;
                d -= straight;
                if (d <= arc)
                {
                    float a0 = (-90f + side * 90f) * Mathf.Deg2Rad, a = a0 + d / r;
                    return corners[side] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                }
                d -= arc;
            }
            return starts[0];
        }
    }
}
