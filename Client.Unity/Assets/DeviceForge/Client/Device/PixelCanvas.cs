using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// A tiny software canvas for the device's own screen (§5.8): top-down pixels, a 5x7 pixel font,
    /// 9x7 1-bit icons, antialiased rounded rectangles and glows. Uploaded with Texture2D.SetPixels.
    /// </summary>
    public sealed partial class PixelCanvas
    {
        public readonly int W, H;
        public readonly Color[] Px;

        public PixelCanvas(int w, int h) { W = w; H = h; Px = new Color[w * h]; }

        public void Clear(Color c) { for (int i = 0; i < Px.Length; i++) Px[i] = c; }

        public Color Get(int x, int y) { return Px[Mathf.Clamp(y, 0, H - 1) * W + Mathf.Clamp(x, 0, W - 1)]; }

        public void Blend(int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || a <= 0) return;
            int i = y * W + x;
            var o = Color.Lerp(Px[i], c, Mathf.Clamp01(a * c.a));
            o.a = 1;
            Px[i] = o;
        }

        public void Rect(int x, int y, int w, int h, Color c, float a = 1f)
        {
            for (int j = y; j < y + h; j++) for (int i = x; i < x + w; i++) Blend(i, j, c, a);
        }

        public void Frame(int x, int y, int w, int h, Color c, float a = 1f)
        {
            Rect(x, y, w, 1, c, a); Rect(x, y + h - 1, w, 1, c, a);
            Rect(x, y + 1, 1, h - 2, c, a); Rect(x + w - 1, y + 1, 1, h - 2, c, a);
        }

        /// <summary>Vertical gradient over the whole canvas.</summary>
        public void Gradient(Color top, Color bottom)
        {
            for (int y = 0; y < H; y++)
            {
                var c = Color.Lerp(top, bottom, H > 1 ? (float)y / (H - 1) : 0);
                c.a = 1;
                for (int x = 0; x < W; x++) Px[y * W + x] = c;
            }
        }

        /// <summary>Antialiased filled rounded rectangle; the optional bottom colour makes a vertical gradient.</summary>
        public void RoundRect(float x, float y, float w, float h, float r, Color c, Color? bottom = null, float a = 1f)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f);
            float cx = x + w * 0.5f, cy = y + h * 0.5f, hx = w * 0.5f - r, hy = h * 0.5f - r;
            for (int j = Mathf.FloorToInt(y) - 1; j <= Mathf.CeilToInt(y + h); j++)
                for (int i = Mathf.FloorToInt(x) - 1; i <= Mathf.CeilToInt(x + w); i++)
                {
                    float px = Mathf.Abs(i + 0.5f - cx) - hx, py = Mathf.Abs(j + 0.5f - cy) - hy;
                    float outside = new Vector2(Mathf.Max(px, 0), Mathf.Max(py, 0)).magnitude + Mathf.Min(Mathf.Max(px, py), 0) - r;
                    float cov = Mathf.Clamp01(0.5f - outside);
                    if (cov <= 0) continue;
                    var col = bottom.HasValue ? Color.Lerp(c, bottom.Value, Mathf.Clamp01((j + 0.5f - y) / h)) : c;
                    Blend(i, j, col, cov * a);
                }
        }

        public void Circle(float cx, float cy, float rad, Color c, float a = 1f)
        {
            for (int j = Mathf.FloorToInt(cy - rad) - 1; j <= Mathf.CeilToInt(cy + rad); j++)
                for (int i = Mathf.FloorToInt(cx - rad) - 1; i <= Mathf.CeilToInt(cx + rad); i++)
                {
                    float d = new Vector2(i + 0.5f - cx, j + 0.5f - cy).magnitude - rad;
                    Blend(i, j, c, Mathf.Clamp01(0.5f - d) * a);
                }
        }

        /// <summary>A soft gaussian light added over the canvas (wallpaper orbs, backlight bloom).</summary>
        public void Glow(float cx, float cy, float rad, Color c, float strength)
        {
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    float dx = (i - cx) / rad, dy = (j - cy) / rad;
                    float k = Mathf.Exp(-(dx * dx + dy * dy) * 2.2f) * strength;
                    if (k < 0.002f) continue;
                    int idx = j * W + i;
                    var o = Px[idx] + c * k; o.a = 1;
                    Px[idx] = o;
                }
        }

        // ------------------------------------------------------------------ text and icons

        public static int TextW(string s, int scale) { return s.Length == 0 ? 0 : (s.Length * 6 - 1) * scale; }

        public void Text(int x, int y, string s, Color c, int scale = 1, float a = 1f)
        {
            for (int k = 0; k < s.Length; k++)
            {
                byte[] g = Glyph(s[k]);
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                        if ((g[row] & (0x10 >> col)) != 0)
                            Rect(x + (k * 6 + col) * scale, y + row * scale, scale, scale, c, a);
            }
        }

        public void TextCentered(int y, string s, Color c, int scale = 1, float a = 1f)
        {
            Text((W - TextW(s, scale)) / 2, y, s, c, scale, a);
        }

        public void Icon(int x, int y, string[] rows, Color c, int scale = 1, float a = 1f)
        {
            for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i < rows[j].Length; i++)
                    if (rows[j][i] == '1') Rect(x + i * scale, y + j * scale, scale, scale, c, a);
        }

        public static readonly string[] IconMail = { "111111111", "110000011", "101000101", "100101001", "100010001", "100000001", "111111111" };
        public static readonly string[] IconPerson = { "000111000", "001111100", "001111100", "000111000", "011111110", "111111111", "111111111" };
        public static readonly string[] IconBell = { "000010000", "000111000", "001111100", "001111100", "011111110", "111111111", "000010000" };
        public static readonly string[] IconNote = { "000011100", "000010110", "000010010", "000010000", "011110000", "111110000", "011100000" };
        public static readonly string[] IconGame = { "110110110", "110110110", "000000000", "110110110", "110110110", "000000000", "110110110" };
        public static readonly string[] IconHandset = { "110000000", "111000000", "011000000", "001100000", "000110110", "000011111", "000001110" };

        /// <summary>Keeps A-Z, 0-9, space, ampersand and a few marks, upper-cased, so any name prints.</summary>
        public static string Printable(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char ch in s.ToUpperInvariant())
            {
                if (sb.Length >= max) break;
                if (Font.ContainsKey(ch)) sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private static byte[] Glyph(char ch)
        {
            byte[] g;
            if (Font.TryGetValue(char.ToUpperInvariant(ch), out g)) return g;
            return Font[' '];
        }

        private static readonly Dictionary<char, byte[]> Font = new Dictionary<char, byte[]>
        {
            { ' ', new byte[] { 0, 0, 0, 0, 0, 0, 0 } },
            { '0', new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E } },
            { '1', new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E } },
            { '2', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F } },
            { '3', new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E } },
            { '4', new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 } },
            { '5', new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E } },
            { '6', new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E } },
            { '7', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 } },
            { '8', new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E } },
            { '9', new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C } },
            { 'A', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11 } },
            { 'B', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E } },
            { 'C', new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E } },
            { 'D', new byte[] { 0x1C, 0x12, 0x11, 0x11, 0x11, 0x12, 0x1C } },
            { 'E', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F } },
            { 'F', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 } },
            { 'G', new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F } },
            { 'H', new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 } },
            { 'I', new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E } },
            { 'J', new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C } },
            { 'K', new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 } },
            { 'L', new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F } },
            { 'M', new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 } },
            { 'N', new byte[] { 0x11, 0x11, 0x19, 0x15, 0x13, 0x11, 0x11 } },
            { 'O', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } },
            { 'P', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 } },
            { 'Q', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D } },
            { 'R', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 } },
            { 'S', new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E } },
            { 'T', new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 } },
            { 'U', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } },
            { 'V', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 } },
            { 'W', new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x15, 0x0A } },
            { 'X', new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 } },
            { 'Y', new byte[] { 0x11, 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04 } },
            { 'Z', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F } },
            { ':', new byte[] { 0x00, 0x0C, 0x0C, 0x00, 0x0C, 0x0C, 0x00 } },
            { '.', new byte[] { 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x0C } },
            { '-', new byte[] { 0x00, 0x00, 0x00, 0x1F, 0x00, 0x00, 0x00 } },
            { '&', new byte[] { 0x0C, 0x12, 0x14, 0x08, 0x15, 0x12, 0x0D } },
            { '*', new byte[] { 0x00, 0x04, 0x15, 0x0E, 0x15, 0x04, 0x00 } },
            { '#', new byte[] { 0x0A, 0x0A, 0x1F, 0x0A, 0x1F, 0x0A, 0x0A } },
            { '/', new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 } },
            { '!', new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0x00, 0x04 } },
            { '\'', new byte[] { 0x04, 0x04, 0x08, 0x00, 0x00, 0x00, 0x00 } },
        };

        // ------------------------------------------------------------------ upload

        /// <summary>
        /// Upscales the canvas into a texture: each source pixel becomes an up x up block with a darker
        /// one-pixel gutter (the LCD pixel grid, strength 0..1), under a soft backlight falloff.
        /// </summary>
        public void Upload(Texture2D tex, int up, float grid, float falloff, Color[] scratch = null)
        {
            int tw = W * up, th = H * up;
            var outPx = scratch != null && scratch.Length == tw * th ? scratch : new Color[tw * th];
            for (int oy = 0; oy < th; oy++)
            {
                int sy = H - 1 - oy / up;       // texture rows run bottom-up
                bool gy = up >= 2 && (oy % up) == 0;
                float vy = (oy + 0.5f) / th - 0.42f;
                for (int ox = 0; ox < tw; ox++)
                {
                    var c = Px[sy * W + ox / up];
                    bool gx = up >= 2 && (ox % up) == up - 1;
                    float k = 1f;
                    if (gx || gy) k -= grid;
                    float vx = (ox + 0.5f) / tw - 0.5f;
                    k *= 1f - falloff * (vx * vx * 1.6f + vy * vy * 1.2f);
                    outPx[oy * tw + ox] = new Color(c.r * k, c.g * k, c.b * k, 1);
                }
            }
            tex.SetPixels(outPx);
            tex.Apply(true);
        }
    }
}
