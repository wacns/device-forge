using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>What a phone's panel is: how good the glass is, what software runs on it, and its shape.</summary>
    public struct PanelSpec
    {
        public int Screen, Software;     // generations
        public bool Slab;                // touch or fold: a finger works it
        public float Aspect;             // width over height
        public bool KeyBelow;            // a real key under the glass, so the software draws no home bar
        public bool FingerGlass;         // the finger key sits under the panel

        public static PanelSpec Of(DeviceSpec s)
        {
            return new PanelSpec
            {
                Screen = Mathf.Max(1, s.Screen), Software = Mathf.Max(1, s.Software), Slab = s.IsSlab, Aspect = s.ScreenW / Mathf.Max(1f, s.ScreenH),
                KeyBelow = s.Body <= 7, FingerGlass = s.Body >= 8 && s.Screen >= 10 && s.Has(DeviceSpec.KFingerKey),
            };
        }

        /// <summary>An unchanged keypad-era look: every panel before Colour Menu came on an active colour screen.</summary>
        public bool Classic { get { return !Slab && (Screen <= 3 || Software <= 2); } }

        public string Key
        {
            get { return Classic ? ((int)DeviceScreen.LookFor(Screen)).ToString() : Screen + "." + Software + (Slab ? "t" : "k") + Mathf.RoundToInt(Aspect * 200) + (KeyBelow ? "b" : "") + (FingerGlass ? "f" : ""); }
        }

        /// <summary>Pixels of the canvas. Slabs grow from 160 to 270 wide and never pass 270 x 585.</summary>
        public void Pixels(out int w, out int h, out int up, out float grid, out float falloff)
        {
            if (!Slab) { DeviceScreen.Spec(DeviceScreen.LookFor(Screen), out w, out h, out up, out grid, out falloff); return; }
            w = Screen <= 6 ? 160 : Screen == 7 ? 208 : Screen <= 9 ? 240 : 270;
            h = Mathf.RoundToInt(w / Mathf.Clamp(Aspect, 0.4f, 1f) * 0.5f) * 2;
            if (h > 585) h = 584;
            up = Screen <= 6 ? 2 : 1;
            grid = Screen <= 6 ? 0.05f : 0f;
            falloff = Screen <= 6 ? 0.16f : Screen == 7 ? 0.08f : 0f;
        }
    }

    /// <summary>
    /// The software of 2003 and later: a colour menu and a mail page for late keypad phones, and one
    /// home screen a software generation for slabs (pads, shelf of apps, mosaic, voice, cards, helper).
    /// The wallpaper and the depth of the black come from the panel, the layout from the software.
    /// All of it is our own drawing.
    /// </summary>
    public static partial class DeviceScreen
    {
        private static readonly Color[] Pads =
        {
            C(0xFFB02E), C(0x2EC4B6), C(0xA47CFF), C(0xFF6B5E), C(0x7CC93A), C(0x4C9BFF), C(0xFF6B9A), C(0xE2C48A),
        };
        private static Color C(uint v) { return new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f, 1); }
        private static Color Mix(Color a, Color b, float t) { var c = Color.Lerp(a, b, t); c.a = 1; return c; }

        public static Texture2D NewTarget(PanelSpec p, int pages = 1)
        {
            int w, h, up; float grid, falloff;
            p.Pixels(out w, out h, out up, out grid, out falloff);
            return new Texture2D(w * up * pages, h * up, TextureFormat.RGBA32, true)
            {
                name = "DeviceScreen", wrapMode = pages > 1 ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave,
            };
        }

        /// <summary>
        /// The idle screen of a phone. pages = 2 draws a second page beside the first, so a Smooth Glass panel
        /// can swipe between them by moving the texture. Cached by everything it shows.
        /// </summary>
        public static Texture2D Home(PanelSpec p, Color company, string brand, string date, int pages = 1)
        {
            if (p.Classic) return Home(p.Screen, company, brand, date);
            if (!p.Slab) pages = 1;
            string key = p.Key + "x" + pages + "|" + ColorUtility.ToHtmlStringRGB(company) + "|" + brand + "|" + date;
            Texture2D tex;
            if (Fetch(key, out tex)) return tex;
            tex = NewTarget(p, pages);
            int w, h, up; float grid, falloff;
            p.Pixels(out w, out h, out up, out grid, out falloff);
            string b = PixelCanvas.Printable(brand, 24), dt = PixelCanvas.Printable(date, 12);
            var c = new PixelCanvas(w, h);
            if (!p.Slab)
            {
                if (p.Software == 3) DrawMenu(c, b, company); else DrawMail(c, b, company);
                c.Upload(tex, up, grid, falloff);
            }
            else
            {
                // Everything but the date is kept, so a new game month costs one upload and not a whole drawing.
                string baseKey = p.Key + "x" + pages + "|" + ColorUtility.ToHtmlStringRGB(company) + "|" + b;
                if (_basePx == null || _baseKey != baseKey)
                {
                    var all = new Color[w * pages * h];
                    for (int page = 0; page < pages; page++)
                    {
                        Wallpaper(c, p.Screen, company);
                        if (page == 0) DrawSlabHome(c, p, company, b); else DrawSlabApps(c, p, company);
                        Panel(c, p.Screen);
                        for (int y = 0; y < h; y++) System.Array.Copy(c.Px, y * w, all, y * w * pages + page * w, w);
                    }
                    _basePx = all; _baseKey = baseKey;
                }
                var wide = new PixelCanvas(w * pages, h);
                System.Array.Copy(_basePx, wide.Px, _basePx.Length);
                DrawDate(wide, p, w, dt);
                wide.Upload(tex, up, grid, falloff);
            }
            Keep(key, tex);
            return tex;
        }

        private static Color[] _basePx;
        private static string _baseKey = "";

        /// <summary>The month and year, where each software keeps it (on the first page, w pixels wide).</summary>
        private static void DrawDate(PixelCanvas c, PanelSpec p, float w, string date)
        {
            float u = w / 100f;
            var ink = Color.white;
            switch (Mathf.Clamp(p.Software, 1, 10))
            {
                case 6: c.StrokeCentered(w * 0.5f, 34 * u, date, 3.8f * u, 0.7f * u, ink, 0.9f); break;
                case 7: c.Stroke(6 * u, 35 * u, date, 4 * u, 0.7f * u, ink, 0.9f); break;
                case 8: c.Stroke(8 * u, 86 * u, date, 4.4f * u, 0.75f * u, ink, 0.85f); break;
                case 9: c.StrokeCentered(w * 0.5f, 47 * u, date, 4.2f * u, 0.8f * u, ink, 0.85f); break;
                case 10:
                    var day = date.Split(' ');
                    for (int k = 0; k < day.Length && k < 2; k++) c.Stroke(77 * u, (24 + k * 8) * u, day[k], 4.4f * u, 0.85f * u, ink, k == 0 ? 0.95f : 0.65f);
                    break;
            }
        }

        /// <summary>The dim clock that Living Glass keeps on while the phone sleeps.</summary>
        public static Texture2D AlwaysOn(PanelSpec p, Color company, string date)
        {
            string key = p.Key + "|on|" + ColorUtility.ToHtmlStringRGB(company) + "|" + date;
            Texture2D tex;
            if (Fetch(key, out tex)) return tex;
            tex = NewTarget(p);
            int w, h, up; float grid, falloff;
            p.Pixels(out w, out h, out up, out grid, out falloff);
            var c = new PixelCanvas(w, h);
            c.Clear(Color.black);
            float u = w / 100f;
            var ink = Mix(company, Color.white, 0.55f);
            c.StrokeCentered(w * 0.5f, h * 0.24f, "10", 26 * u, 2.2f * u, ink, 0.9f);
            c.StrokeCentered(w * 0.5f, h * 0.24f + 34 * u, "08", 26 * u, 2.2f * u, ink, 0.55f);
            c.StrokeCentered(w * 0.5f, h * 0.24f + 70 * u, PixelCanvas.Printable(date, 12), 4.6f * u, 0.8f * u, ink, 0.6f);
            c.RingLine(w * 0.5f, h * 0.78f, 7 * u, 0.9f * u, ink, 0.35f);
            c.RingLine(w * 0.5f, h * 0.78f, 7 * u, 1.3f * u, company, 0.9f, 0, 0.7f);
            c.Upload(tex, up, grid, falloff);
            Keep(key, tex);
            return tex;
        }

        // ------------------------------------------------------------------ late keypad phones

        /// <summary>Software 3, Colour Menu: nine painted tiles, one lit.</summary>
        private static void DrawMenu(PixelCanvas c, string brand, Color company)
        {
            float f = c.W / 168f; int ts = f >= 1.3f ? 2 : 1;
            c.Gradient(Mix(company, Color.black, 0.45f), Mix(company, Color.black, 0.85f));
            c.Glow(c.W * 0.5f, c.H * 0.15f, c.W * 0.6f, Mix(company, Color.white, 0.4f), 0.3f);
            c.Rect(0, 0, c.W, Mathf.RoundToInt(12 * f), Color.black, 0.4f);
            Status(c, Color.white, Mix(Color.white, company, 0.4f), ts);
            c.TextCentered(Mathf.RoundToInt(17 * f), Fit(brand, c.W - 8, ts), Color.white, ts);
            float cell = 48 * f, tile = 38 * f, x0 = (c.W - cell * 3) * 0.5f, y0 = 32 * f;
            for (int k = 0; k < 9; k++)
            {
                float x = x0 + (k % 3) * cell + (cell - tile) * 0.5f, y = y0 + (k / 3) * cell;
                if (k == 0) { c.RoundRect(x - 4 * f, y - 4 * f, tile + 8 * f, tile + 8 * f, 11 * f, Color.white, null, 0.95f); }
                var col = Pads[k % Pads.Length];
                c.RoundRect(x, y, tile, tile, 8 * f, Mix(col, Color.white, 0.25f), Mix(col, Color.black, 0.2f));
                Sym(c, k, x + tile * 0.5f, y + tile * 0.5f, tile * 0.52f, Color.white);
            }
            float by = c.H - 15 * f;
            c.Rect(0, Mathf.RoundToInt(by), c.W, Mathf.RoundToInt(15 * f) + 1, Color.black, 0.45f);
            int ty = Mathf.RoundToInt(by + (15 * f - 7 * ts) * 0.5f);
            c.Text(Mathf.RoundToInt(5 * f), ty, "OPEN", Color.white, ts);
            c.Text(c.W - Mathf.RoundToInt(5 * f) - PixelCanvas.TextW("BACK", ts), ty, "BACK", Color.white, ts);
        }

        /// <summary>Software 4, Pocket Mail: a day page with letters, faces and a small picture.</summary>
        private static void DrawMail(PixelCanvas c, string brand, Color company)
        {
            float f = c.W / 168f; int ts = f >= 1.3f ? 2 : 1;
            c.Gradient(C(0xF4F1EA), C(0xDDE3EC));
            c.Rect(0, 0, c.W, Mathf.RoundToInt(44 * f), Mix(company, Color.black, 0.35f));
            Status(c, Color.white, Color.white, ts);
            c.Text(Mathf.RoundToInt(8 * f), Mathf.RoundToInt(19 * f), Clock, Color.white, ts + 1);
            Sym(c, 11, c.W - 20 * f, 27 * f, 20 * f, C(0xFFD25A));
            for (int k = 0; k < 4; k++)
            {
                float y = (50 + k * 36) * f;
                if (k == 0) c.RoundRect(3 * f, y - 2 * f, c.W - 6 * f, 34 * f, 5 * f, Mix(company, Color.white, 0.55f));
                var col = Pads[(k * 3 + 1) % Pads.Length];
                c.Circle(20 * f, y + 15 * f, 11 * f, col);
                Sym(c, k == 0 ? 0 : 2, 20 * f, y + 15 * f, 12 * f, Color.white);
                var ink = C(0x26303F);
                c.RoundRect(38 * f, y + 6 * f, (70 - k * 9) * f, 6 * f, 3 * f, ink);
                c.RoundRect(38 * f, y + 18 * f, (104 - (k * 23) % 31) * f, 4 * f, 2 * f, ink, null, 0.4f);
                c.Rect(Mathf.RoundToInt(38 * f), Mathf.RoundToInt(y + 32 * f), Mathf.RoundToInt(122 * f), 1, ink, 0.15f);
            }
            float by = c.H - 26 * f;
            c.Rect(0, Mathf.RoundToInt(by), c.W, Mathf.RoundToInt(27 * f), Mix(company, Color.black, 0.5f));
            int[] tabs = { 0, 5, 4, 3 };
            for (int k = 0; k < 4; k++)
            {
                float x = c.W * (k + 0.5f) / 4f;
                if (k == 0) c.RoundRect(x - 15 * f, by + 3 * f, 30 * f, 20 * f, 6 * f, Color.white, null, 0.25f);
                Sym(c, tabs[k], x, by + 13 * f, 15 * f, Color.white);
            }
        }

        // ------------------------------------------------------------------ what the glass does to a picture

        /// <summary>Early glass is a little pale; Deep Black is truly black; Sun and Living Glass are vivid.</summary>
        private static void Panel(PixelCanvas c, int screen)
        {
            float lift = screen <= 6 ? 0.085f : screen == 7 ? 0.04f : 0f, sat = screen <= 6 ? 0.82f : screen == 7 ? 0.95f : screen >= 11 ? 1.12f : 1.04f;
            for (int i = 0; i < c.Px.Length; i++)
            {
                var p = c.Px[i];
                float g = p.r * 0.3f + p.g * 0.59f + p.b * 0.11f;
                c.Px[i] = new Color(Mathf.Clamp01((g + (p.r - g) * sat) * (1 - lift) + lift), Mathf.Clamp01((g + (p.g - g) * sat) * (1 - lift) + lift), Mathf.Clamp01((g + (p.b - g) * sat) * (1 - lift) + lift * 1.15f), 1);
            }
        }

        // ------------------------------------------------------------------ wallpapers, one a panel generation

        private static void Wallpaper(PixelCanvas c, int screen, Color company)
        {
            float w = c.W, h = c.H;
            var light = Mix(company, Color.white, 0.45f); var deep = Mix(company, Color.black, 0.82f); var warm = C(0xFFB56B); var cool = C(0x3E6BFF);
            switch (Mathf.Clamp(screen, 6, 12))
            {
                case 6:      // rings on water
                    c.Gradient(Mix(company, Color.black, 0.35f), Mix(company, Color.black, 0.8f));
                    for (int k = 0; k < 6; k++) c.RingLine(w * 0.62f, h * 0.46f, w * (0.1f + k * 0.14f), w * 0.02f, light, 0.34f - k * 0.05f);
                    c.Glow(w * 0.62f, h * 0.46f, w * 0.4f, light, 0.3f);
                    break;
                case 7:      // hills in the evening
                    c.Gradient(Mix(cool, company, 0.35f), C(0xFFC98A));
                    c.Circle(w * 0.7f, h * 0.44f, w * 0.1f, C(0xFFF0CC));
                    c.Hill(h * 0.60f, h * 0.05f, 5.2f, 0.4f, Mix(C(0x7F6AA8), company, 0.25f), C(0x5A4A8A));
                    c.Hill(h * 0.70f, h * 0.05f, 6.4f, 2.1f, C(0x4B5A92), C(0x2C3564));
                    c.Hill(h * 0.82f, h * 0.04f, 7.7f, 4.0f, C(0x22335C), C(0x101A33));
                    break;
                case 8:      // one bright flower on true black
                    c.Clear(Color.black);
                    for (int k = 0; k < 9; k++) c.Petal(w * 0.60f, h * 0.60f, w * 0.52f, w * 0.24f, k * 40f + 12f, Mix(company, C(0x3A0F4F), 0.45f), Mix(company, Color.white, 0.3f), 0.9f);
                    for (int k = 0; k < 9; k++) c.Petal(w * 0.60f, h * 0.60f, w * 0.30f, w * 0.15f, k * 40f + 32f, warm, Mix(company, warm, 0.5f), 0.95f);
                    c.Circle(w * 0.60f, h * 0.60f, w * 0.055f, C(0xFFE9A8));
                    break;
                case 9:      // tall dunes
                    c.Gradient(deep, Mix(company, cool, 0.4f));
                    for (int k = 0; k < 6; k++)
                        c.Hill(h * (0.42f + k * 0.10f), h * 0.055f, 3.4f + k * 0.35f, k * 1.3f, Mix(Mix(light, warm, k / 6f), Color.white, 0.12f), Mix(deep, company, 0.2f), 0.85f);
                    break;
                case 10:     // ribbons
                    c.Clear(C(0x07060F));
                    for (int k = 0; k < 26; k++)
                    {
                        float t = k / 25f;
                        var col = Mix(C(0x07060F), Mix(Mix(company, cool, t), warm, Mathf.Clamp01(t * 1.5f - 0.7f)), 0.35f + 0.5f * t);
                        Vector2 a = default;
                        for (int i = 0; i <= 22; i++)
                        {
                            float u = i / 22f;
                            var b = new Vector2(w * (u * 1.2f - 0.1f), h * (0.42f + 0.22f * t + 0.16f * Mathf.Sin(u * 4.4f + t * 2.6f)) + h * 0.05f * Mathf.Sin(u * 9f - t * 4f));
                            if (i > 0) c.Line(a.x, a.y, b.x, b.y, w * 0.026f, col);
                            a = b;
                        }
                    }
                    break;
                case 11:     // full sun
                    c.Gradient(C(0xFF9A3D), Mix(company, C(0xFF4F6B), 0.5f));
                    for (int k = 4; k >= 0; k--) c.Circle(w * 0.5f, h * 0.70f, w * (0.30f + k * 0.14f), Mix(C(0xFFF6D8), C(0xFFA23F), k / 4.5f), 0.45f);
                    c.Circle(w * 0.5f, h * 0.70f, w * 0.27f, C(0xFFFBEA));
                    c.Hill(h * 0.86f, h * 0.02f, 4f, 1f, Mix(company, C(0x7A1F55), 0.5f), C(0x2B0D33));
                    break;
                default:     // northern light
                    c.Gradient(C(0x04050E), Mix(company, C(0x0B1230), 0.75f));
                    var bands = new[] { C(0x36F0B0), light, C(0x8F6BFF), company };
                    for (int k = 0; k < 4; k++)
                        for (int i = 0; i < c.W; i++)
                        {
                            float u = i / w, y0 = h * (0.30f + 0.10f * k + 0.07f * Mathf.Sin(u * (3f + k) + k * 1.7f));
                            for (int j = 0; j < c.H; j++)
                            {
                                float d = (y0 - j) / h;
                                float s = d < 0 ? Mathf.Exp(d * 60f) : Mathf.Exp(-d * 7f);
                                if (s > 0.02f) { int at = j * c.W + i; var o = c.Px[at] + bands[k] * (s * 0.42f * (0.7f + 0.3f * Mathf.Sin(u * 38f + k * 2f))); o.a = 1; c.Px[at] = o; }
                            }
                        }
                    c.Hill(h * 0.90f, h * 0.02f, 7f, 0.6f, C(0x070A18), C(0x03040A));
                    break;
            }
        }

        // ------------------------------------------------------------------ software for fingers

        private static void SlabStatus(PixelCanvas c, float u, Color ink, float inset)
        {
            float y = 3f * u + inset, x = 6f * u + inset;
            c.Stroke(x, y, Clock, 4.4f * u, 0.85f * u, ink);
            float r = c.W - 6f * u - inset;
            c.RoundRect(r - 9 * u, y, 8.4f * u, 4.4f * u, 1.3f * u, ink, null, 0.35f);
            c.RoundRect(r - 9 * u, y, 6f * u, 4.4f * u, 1.3f * u, ink);
            for (int k = 0; k < 4; k++) c.RoundRect(r - (19 - k * 2.1f) * u, y + (3.3f - k * 1.1f) * u, 1.4f * u, (1.1f + k * 1.1f) * u, 0.5f * u, ink);
        }

        private static void DrawSlabHome(PixelCanvas c, PanelSpec p, Color company, string brand)
        {
            float w = c.W, h = c.H, u = w / 100f;
            bool light = p.Screen == 11;
            var ink = Color.white;
            float inset = p.KeyBelow ? 0 : 2.4f * u;
            int soft = Mathf.Clamp(p.Software, 1, 10);
            if (soft <= 5) c.Rect(0, 0, c.W, Mathf.RoundToInt(9 * u), Color.black, 0.75f);
            SlabStatus(c, u, ink, soft <= 5 ? -0.6f * u : inset);
            float foot = p.KeyBelow ? 0 : 6f * u;

            if (soft <= 4)
            {
                // Software made for keys on a finger's phone: a list, too small and too crowded.
                string[] rows = { "MESSAGES", "NAMES", "CALLS", "TUNES", "GAMES", "CLOCK", "TOOLS", "PICTURES", "RADIO", "NOTES", "HELP", "ABOUT" };
                int n = Mathf.Min(rows.Length, Mathf.FloorToInt((h - 26 * u) / (10.5f * u)));
                for (int k = 0; k < n; k++)
                {
                    float y = 12 * u + k * 10.5f * u;
                    c.Rect(Mathf.RoundToInt(3 * u), Mathf.RoundToInt(y), Mathf.RoundToInt(94 * u), Mathf.RoundToInt(9.6f * u), k == 0 ? company : Color.black, k == 0 ? 0.9f : 0.45f);
                    Sym(c, k, 9 * u, y + 4.8f * u, 5.5f * u, Pads[k % Pads.Length]);
                    c.Stroke(16 * u, y + 2.9f * u, rows[k], 3.8f * u, 0.7f * u, ink);
                }
                c.Rect(0, Mathf.RoundToInt(h - 12 * u), c.W, Mathf.RoundToInt(12 * u) + 1, Color.black, 0.8f);
                c.Stroke(5 * u, h - 8 * u, "OPEN", 4 * u, 0.8f * u, ink); c.Stroke(w - 21 * u, h - 8 * u, "BACK", 4 * u, 0.8f * u, ink);
                return;
            }

            if (soft == 5)
            {
                // Touch One: big glossy pebbles, three across, and a dark shelf.
                c.StrokeCentered(w * 0.5f, 13.5f * u, PixelCanvas.StrokeFit(brand, 4.6f * u, 90 * u), 4.6f * u, 0.9f * u, ink, 0.9f);
                string[] names = { "MAIL", "WEB", "TUNES", "PHOTOS", "MAPS", "CLOCK", "NOTES", "GAMES", "TOOLS", "SKY", "CHAT", "STARS" };
                int[] syms = { 0, 5, 3, 4, 6, 13, 10, 9, 8, 11, 12, 9 };
                float y0 = 23 * u, pitch = 31.5f * u, dock = 28 * u;
                int rows = Mathf.Clamp(Mathf.FloorToInt((h - y0 - dock) / pitch), 1, 4);
                pitch = (h - y0 - dock) / rows;
                for (int k = 0; k < rows * 3; k++)
                {
                    float x = (18 + (k % 3) * 32) * u, y = y0 + (k / 3) * pitch + 10 * u;
                    Pebble(c, x, y, 20 * u, Pads[(k * 3 + k / 3) % Pads.Length], syms[k]);
                    c.StrokeCentered(x, y + 13 * u, names[k], 3.3f * u, 0.65f * u, ink);
                }
                c.Rect(0, Mathf.RoundToInt(h - dock + 2 * u), c.W, Mathf.RoundToInt(dock), Color.black, 0.55f);
                c.Rect(0, Mathf.RoundToInt(h - dock + 2 * u), c.W, 1, Color.white, 0.5f);
                int[] low = { 1, 2, 12 };
                for (int k = 0; k < 3; k++) Pebble(c, (18 + k * 32) * u, h - dock * 0.5f + 1 * u, 20 * u, k == 0 ? C(0x3FBF5A) : k == 1 ? C(0x8A93A6) : C(0x3D8BFF), low[k]);
                return;
            }

            if (soft == 6)
            {
                // App Shop: clock on top, four small apps across with counters, dock and page dots.
                c.StrokeCentered(w * 0.5f, 16 * u, Clock, 13 * u, 1.5f * u, ink);
                AppGrid(c, u, 44 * u, h - 30 * u - foot, 16.5f, 5f, 0, true);
                Dots(c, u, h - 26 * u - foot, 3, 0);
                c.RoundRect(3 * u, h - 22 * u - foot, 94 * u, 20 * u, 5 * u, Color.white, null, 0.22f);
                int[] low = { 1, 0, 5, 3 };
                for (int k = 0; k < 4; k++) Tile(c, (14 + k * 24) * u, h - 12 * u - foot, 16 * u, 4.6f * u, Pads[(k * 2 + 4) % 8], low[k], 0.18f);
                Homebar(c, u, p, ink);
                return;
            }

            if (soft == 7)
            {
                // Cloud Keep: a flat mosaic, a photo and the weather among the apps.
                float g = 2.4f * u, m = 4 * u, cell = (w - 2 * m - 3 * g) / 4f, step = cell + g;
                c.Stroke(m + 2 * u, 15 * u, Clock, 15 * u, 1.3f * u, ink);
                float y = 45 * u;
                Photo(c, m, y, cell * 2 + g, cell * 2 + g, 2 * u, company);
                Flat(c, m + step * 2, y, cell, cell, u, 0, Pads[5]); Flat(c, m + step * 3, y, cell, cell, u, 2, Pads[3]);
                Flat(c, m + step * 2, y + step, cell * 2 + g, cell, u, 7, Pads[1]);
                y += step * 2;
                Flat(c, m, y, cell, cell, u, 3, Pads[6]); Flat(c, m + step, y, cell * 2 + g, cell, u, 11, Pads[0]); Flat(c, m + step * 3, y, cell, cell, u, 5, Pads[4]);
                y += step;
                if (y + cell * 2 < h - foot) { Flat(c, m, y, cell * 2 + g, cell, u, 6, Pads[2]); Flat(c, m + step * 2, y, cell, cell, u, 4, Pads[7]); Flat(c, m + step * 3, y, cell, cell, u, 13, Pads[5]); y += step; }
                if (y + cell < h - foot) { Flat(c, m, y, cell, cell, u, 1, Pads[4]); Flat(c, m + step, y, cell, cell, u, 12, Pads[1]); Flat(c, m + step * 2, y, cell * 2 + g, cell, u, 14, Pads[3]); }
                Homebar(c, u, p, ink);
                return;
            }

            if (soft == 8)
            {
                // Voice: a thin clock, round marks, and a line that listens.
                c.Stroke(8 * u, 24 * u, "10", 25 * u, 1.5f * u, ink);
                c.Stroke(8 * u, 54 * u, "08", 25 * u, 1.5f * u, Mix(company, Color.white, 0.35f));
                float y = h - foot - 24 * u;
                c.RoundRect(6 * u, y, 88 * u, 17 * u, 8.5f * u, Color.black, null, 0.55f);
                c.Circle(14.5f * u, y + 8.5f * u, 5.6f * u, company);
                Sym(c, 12, 14.5f * u, y + 8.5f * u, 6 * u, Color.white);
                for (int k = 0; k < 20; k++)
                {
                    float a = (0.25f + 0.75f * Mathf.Abs(Mathf.Sin(k * 1.9f) * Mathf.Sin(k * 0.33f + 0.4f))) * 5f * u, x = (27 + k * 3.1f) * u;
                    c.Line(x, y + 8.5f * u - a, x, y + 8.5f * u + a, 1.4f * u, Mix(company, C(0x6FE3FF), k / 19f));
                }
                int rows = h > 190 * u ? 2 : 1;
                for (int k = 0; k < rows * 4; k++)
                    Tile(c, (15 + (k % 4) * 23.3f) * u, y - (rows - k / 4) * 22 * u + 10 * u, 16 * u, 8 * u, Pads[(k * 3 + 1) % 8], new[] { 1, 0, 5, 4, 3, 6, 2, 8 }[k], 0f);
                Homebar(c, u, p, ink);
                return;
            }

            if (soft == 9)
            {
                // Private Mode: calm cards, a ring for the day, and a keyhole that says whose phone it is.
                c.StrokeCentered(w * 0.5f, 20 * u, Clock, 21 * u, 2.6f * u, ink);
                float y = 62 * u, card = 42 * u;
                for (int k = 0; k < 2; k++) c.RoundRect((6 + k * 46) * u, y, card, card, 8 * u, Color.black, null, 0.5f);
                c.RingLine(27 * u, y + 21 * u, 13 * u, 3.4f * u, Color.white, 0.2f);
                c.RingLine(27 * u, y + 21 * u, 13 * u, 3.4f * u, company, 1f, 0, 0.72f);
                Sym(c, 15, 27 * u, y + 21 * u, 10 * u, Color.white);
                Sym(c, 11, 63 * u, y + 13 * u, 13 * u, C(0xFFD25A)); c.Stroke(73 * u, y + 9 * u, "21", 8 * u, 1.3f * u, ink);
                for (int k = 0; k < 4; k++) c.RoundRect((57 + k * 8.4f) * u, y + (34 - k % 3 * 4) * u, 4.6f * u, (4 + k % 3 * 4) * u, 1.6f * u, Mix(company, Color.white, 0.4f));
                AppGrid(c, u, y + card + 8 * u, h - foot - 26 * u, 15.5f, 5.2f, 3, false);
                c.RoundRect(32 * u, h - foot - 17 * u, 36 * u, 12 * u, 6 * u, Color.black, null, 0.5f);
                Sym(c, 16, 41 * u, h - foot - 11 * u, 7 * u, company);
                c.RoundRect(48 * u, h - foot - 12.2f * u, 14 * u, 2.4f * u, 1.2f * u, ink, null, 0.7f);
                Homebar(c, u, p, ink);
                return;
            }

            // Helper: a bold clock, and one friendly light that has already done the errands.
            {
                var strong = light ? C(0xFFFFFF) : Mix(company, Color.white, 0.72f);
                c.Stroke(9 * u, 22 * u, "10", 34 * u, 5.2f * u, strong);
                c.Stroke(9 * u, 64 * u, "08", 34 * u, 5.2f * u, light ? C(0x5A1840) : company);
                float y = h - foot - 66 * u;
                c.RoundRect(5 * u, y, 90 * u, 38 * u, 10 * u, C(0x0A0C18), null, 0.62f);
                for (int k = 3; k >= 0; k--) c.Circle(20 * u, y + 19 * u, (5.5f + k * 1.9f) * u, Mix(Mix(company, C(0x36F0B0), k * 0.3f), Color.white, 0.5f - k * 0.12f), k == 0 ? 1f : 0.4f);
                Sym(c, 9, 20 * u, y + 19 * u, 7 * u, C(0x1A1030));
                for (int k = 0; k < 3; k++)
                {
                    c.Circle(40 * u, y + (9.5f + k * 9.5f) * u, 2.6f * u, k < 2 ? C(0x36F0B0) : Color.white, k < 2 ? 1f : 0.35f);
                    if (k < 2) { c.Line(38.8f * u, y + (9.5f + k * 9.5f) * u, 39.7f * u, y + (10.5f + k * 9.5f) * u, 0.8f * u, C(0x0A0C18)); c.Line(39.7f * u, y + (10.5f + k * 9.5f) * u, 41.4f * u, y + (8.5f + k * 9.5f) * u, 0.8f * u, C(0x0A0C18)); }
                    c.RoundRect(46 * u, y + (7.9f + k * 9.5f) * u, (40 - k * 7) * u, 3.2f * u, 1.6f * u, ink, null, k < 2 ? 0.9f : 0.45f);
                }
                c.RoundRect(5 * u, h - foot - 24 * u, 90 * u, 21 * u, 10.5f * u, Color.white, null, 0.2f);
                int[] low = { 1, 12, 5, 4 };
                for (int k = 0; k < 4; k++) Tile(c, (17.5f + k * 21.7f) * u, h - foot - 13.5f * u, 15.5f * u, 6.2f * u, Pads[(k * 3 + 4) % 8], low[k], 0.12f);
                if (p.FingerGlass) FingerMark(c, u, w * 0.5f, h - foot - 78 * u, Mix(company, Color.white, 0.5f));
                Homebar(c, u, p, ink);
            }
        }

        /// <summary>The second page a Smooth Glass phone swipes to: apps from top to bottom.</summary>
        private static void DrawSlabApps(PixelCanvas c, PanelSpec p, Color company)
        {
            float h = c.H, u = c.W / 100f, foot = p.KeyBelow ? 0 : 6f * u;
            SlabStatus(c, u, Color.white, p.KeyBelow ? 0 : 2.4f * u);
            c.RoundRect(6 * u, 14 * u, 88 * u, 11 * u, 5.5f * u, Color.black, null, 0.4f);
            c.RingLine(14 * u, 19 * u, 2.4f * u, 0.8f * u, Color.white); c.Line(15.8f * u, 20.8f * u, 17.6f * u, 22.6f * u, 0.9f * u, Color.white);
            AppGrid(c, u, 31 * u, h - foot - 12 * u, 16f, 5.4f, 2, false);
            Dots(c, u, h - foot - 5 * u, 2, 1);
            Homebar(c, u, p, Color.white);
        }

        private static void Homebar(PixelCanvas c, float u, PanelSpec p, Color ink)
        {
            if (!p.KeyBelow) c.RoundRect(33 * u, c.H - 4.2f * u, 34 * u, 1.5f * u, 0.75f * u, ink, null, 0.85f);
        }

        private static void Dots(PixelCanvas c, float u, float y, int n, int on)
        {
            for (int k = 0; k < n; k++) c.Circle(c.W * 0.5f + (k - (n - 1) * 0.5f) * 4.4f * u, y, 1.1f * u, Color.white, k == on ? 1f : 0.4f);
        }

        private static void FingerMark(PixelCanvas c, float u, float x, float y, Color ink)
        {
            for (int k = 0; k < 4; k++) c.RingLine(x, y, (1.6f + k * 1.7f) * u, 0.7f * u, ink, 0.75f, 0.62f + k * 0.03f, 0.76f);
        }

        private static readonly int[] GridSyms = { 5, 4, 6, 3, 9, 13, 14, 12, 8, 10, 7, 11, 2, 15, 0, 1, 16, 3, 4, 9, 6, 14, 5, 12, 10, 8, 13, 7 };

        private static void AppGrid(PixelCanvas c, float u, float y0, float y1, float size, float radius, int seed, bool counts)
        {
            float pitch = 22.5f * u;
            int rows = Mathf.Clamp(Mathf.FloorToInt((y1 - y0) / pitch), 0, 7);
            if (rows == 0) return;
            pitch = Mathf.Min((y1 - y0) / rows, 25f * u);
            for (int k = 0; k < rows * 4; k++)
            {
                float x = (14 + (k % 4) * 24) * u, y = y0 + (k / 4 + 0.5f) * pitch;
                Tile(c, x, y, size * u, radius * u, Pads[(k * 3 + k / 4 + seed) % 8], GridSyms[(k + seed * 4) % GridSyms.Length], counts ? 0.22f : 0.1f);
                if (counts && k % 5 == 1) { c.Circle(x + size * 0.46f * u, y - size * 0.46f * u, 3.4f * u, Color.white); c.Circle(x + size * 0.46f * u, y - size * 0.46f * u, 2.8f * u, C(0xF0413A)); }
            }
        }

        private static void Tile(PixelCanvas c, float cx, float cy, float size, float radius, Color col, int sym, float gloss)
        {
            c.RoundRect(cx - size * 0.5f, cy - size * 0.5f, size, size, radius, Mix(col, Color.white, gloss), Mix(col, Color.black, gloss * 0.8f));
            Sym(c, sym, cx, cy, size * 0.55f, Color.white);
        }

        private static void Pebble(PixelCanvas c, float cx, float cy, float size, Color col, int sym)
        {
            float r = size * 0.5f;
            c.Circle(cx + size * 0.02f, cy + size * 0.06f, r, Color.black, 0.45f);
            c.Circle(cx, cy, r, Mix(col, Color.black, 0.35f));
            c.Circle(cx, cy, r * 0.92f, col);
            c.Petal(cx - r * 0.86f, cy - r * 0.38f, r * 1.72f, r * 1.0f, 0, Mix(col, Color.white, 0.75f), Mix(col, Color.white, 0.6f), 0.75f);
            Sym(c, sym, cx, cy + size * 0.04f, size * 0.5f, Color.white);
        }

        private static void Flat(PixelCanvas c, float x, float y, float w, float h, float u, int sym, Color col)
        {
            c.RoundRect(x, y, w, h, 1.6f * u, col);
            if (w > h * 1.5f)
            {
                Sym(c, sym, x + h * 0.5f, y + h * 0.5f, h * 0.5f, Color.white);
                c.RoundRect(x + h * 0.95f, y + h * 0.32f, w - h * 1.3f, h * 0.12f, h * 0.06f, Color.white, null, 0.95f);
                c.RoundRect(x + h * 0.95f, y + h * 0.56f, (w - h * 1.3f) * 0.65f, h * 0.10f, h * 0.05f, Color.white, null, 0.6f);
            }
            else Sym(c, sym, x + w * 0.5f, y + h * 0.5f, h * 0.5f, Color.white);
        }

        private static void Photo(PixelCanvas c, float x, float y, float w, float h, float r, Color company)
        {
            c.RoundRect(x, y, w, h, r, C(0x8FD0FF), C(0xFFE3B8));
            c.Circle(x + w * 0.72f, y + h * 0.30f, w * 0.10f, C(0xFFF7DA));
            for (int i = Mathf.CeilToInt(x + 1); i < x + w - 1; i++)
            {
                float t = (i - x) / w;
                float a = y + h * (0.55f + 0.12f * Mathf.Sin(t * 6f + 1f)), b = y + h * (0.74f + 0.07f * Mathf.Sin(t * 5f + 3f));
                for (int j = Mathf.CeilToInt(a); j < y + h - 1; j++) c.Blend(i, j, j < b ? Mix(C(0x5F8F7A), company, 0.25f) : C(0x2F5B4C), 1);
            }
        }

        // ------------------------------------------------------------------ marks

        /// <summary>Small marks of our own, drawn with round pens: 0 letter, 1 call, 2 person, 3 note, 4 camera, 5 globe, 6 pin, 7 cloud, 8 dial, 9 star, 10 leaf, 11 sun, 12 bubble, 13 clock, 14 chart, 15 heart, 16 keyhole.</summary>
        private static void Sym(PixelCanvas c, int kind, float x, float y, float s, Color ink)
        {
            float p = Mathf.Max(1f, s * 0.13f), h = s * 0.5f;
            switch (kind % 17)
            {
                case 0:
                    c.RoundRect(x - h, y - h * 0.72f, s, s * 0.72f, s * 0.1f, ink);
                    var cut = new Color(0, 0, 0, 1);
                    c.Line(x - h * 0.8f, y - h * 0.45f, x, y + h * 0.15f, p * 0.7f, cut, 0.4f); c.Line(x, y + h * 0.15f, x + h * 0.8f, y - h * 0.45f, p * 0.7f, cut, 0.4f);
                    break;
                case 1:
                    c.Line(x - h * 0.62f, y - h * 0.62f, x - h * 0.30f, y + h * 0.08f, p * 1.5f, ink); c.Line(x - h * 0.30f, y + h * 0.08f, x + h * 0.62f, y + h * 0.62f, p * 1.5f, ink);
                    c.Circle(x - h * 0.55f, y - h * 0.55f, p * 1.45f, ink); c.Circle(x + h * 0.55f, y + h * 0.58f, p * 1.45f, ink);
                    break;
                case 2: c.Circle(x, y - h * 0.38f, h * 0.42f, ink); c.RoundRect(x - h * 0.75f, y + h * 0.16f, h * 1.5f, h * 0.8f, h * 0.55f, ink); break;
                case 3: c.Circle(x - h * 0.35f, y + h * 0.55f, h * 0.36f, ink); c.Line(x - h * 0.06f, y + h * 0.5f, x - h * 0.06f, y - h * 0.8f, p, ink); c.Line(x - h * 0.06f, y - h * 0.8f, x + h * 0.6f, y - h * 0.5f, p * 1.3f, ink); break;
                case 4: c.RingLine(x, y, h * 0.78f, p, ink); c.Circle(x, y, h * 0.4f, ink); c.Circle(x + h * 0.86f, y - h * 0.86f, p * 0.7f, ink); break;
                case 5: c.RingLine(x, y, h * 0.85f, p * 0.85f, ink); c.Line(x - h * 0.85f, y, x + h * 0.85f, y, p * 0.7f, ink); c.Line(x, y - h * 0.85f, x, y + h * 0.85f, p * 0.7f, ink); c.RingLine(x, y, h * 0.4f, p * 0.6f, ink, 0.8f); break;
                case 6: c.Circle(x, y - h * 0.28f, h * 0.56f, ink); c.Line(x - h * 0.2f, y, x, y + h * 0.8f, p, ink); c.Line(x + h * 0.2f, y, x, y + h * 0.8f, p, ink); c.Circle(x, y - h * 0.28f, h * 0.2f, Color.black, 0.45f); break;
                case 7: c.Circle(x - h * 0.4f, y + h * 0.15f, h * 0.38f, ink); c.Circle(x + h * 0.05f, y - h * 0.15f, h * 0.5f, ink); c.Circle(x + h * 0.52f, y + h * 0.18f, h * 0.34f, ink); c.RoundRect(x - h * 0.5f, y + h * 0.1f, h * 1.1f, h * 0.43f, h * 0.2f, ink); break;
                case 8: c.RingLine(x, y, h * 0.8f, p, ink, 1f, 0.62f, 0.76f); c.Line(x, y, x + h * 0.42f, y - h * 0.42f, p, ink); c.Circle(x, y, p, ink); break;
                case 9: for (int k = 0; k < 5; k++) { float a = (k * 72 - 90) * Mathf.Deg2Rad; c.Line(x, y, x + Mathf.Cos(a) * h * 0.8f, y + Mathf.Sin(a) * h * 0.8f, p * 1.9f, ink); } break;
                case 10: c.Petal(x - h * 0.7f, y + h * 0.7f, s * 1.0f, h * 1.15f, -45, ink, ink); c.Line(x - h * 0.8f, y + h * 0.8f, x + h * 0.2f, y - h * 0.2f, p * 0.6f, Color.black, 0.3f); break;
                case 11: c.Circle(x, y, h * 0.42f, ink); for (int k = 0; k < 8; k++) { float a = k * 45 * Mathf.Deg2Rad; c.Line(x + Mathf.Cos(a) * h * 0.66f, y + Mathf.Sin(a) * h * 0.66f, x + Mathf.Cos(a) * h * 0.9f, y + Mathf.Sin(a) * h * 0.9f, p * 0.85f, ink); } break;
                case 12: c.RoundRect(x - h * 0.85f, y - h * 0.7f, h * 1.7f, h * 1.2f, h * 0.5f, ink); c.Line(x - h * 0.3f, y + h * 0.4f, x - h * 0.45f, y + h * 0.8f, p, ink); break;
                case 13: c.RingLine(x, y, h * 0.8f, p, ink); c.Line(x, y, x, y - h * 0.48f, p * 0.9f, ink); c.Line(x, y, x + h * 0.36f, y + h * 0.16f, p * 0.9f, ink); break;
                case 14: for (int k = 0; k < 3; k++) c.RoundRect(x + (k * 0.55f - 0.8f) * h, y + (0.35f - k * 0.45f) * h, h * 0.4f, (0.4f + k * 0.45f) * h, h * 0.12f, ink); break;
                case 15: c.Circle(x - h * 0.3f, y - h * 0.18f, h * 0.38f, ink); c.Circle(x + h * 0.3f, y - h * 0.18f, h * 0.38f, ink); c.Line(x - h * 0.34f, y, x, y + h * 0.5f, h * 0.5f, ink); c.Line(x + h * 0.34f, y, x, y + h * 0.5f, h * 0.5f, ink); break;
                default: c.Circle(x, y - h * 0.3f, h * 0.45f, ink); c.Line(x, y, x, y + h * 0.65f, h * 0.45f, ink); break;
            }
        }
    }
}
