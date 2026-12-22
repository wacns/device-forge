using UnityEngine;
using UnityEngine.Rendering;

namespace DeviceForge.Client
{
    /// <summary>
    /// The studio look of the device (§14.4): material instances, the procedural studio cubemap, the
    /// key-legend atlas and the contact-shadow blob. Everything is generated in code.
    /// The transparent and emissive templates live in Resources/Device (made by ProjectBuild.Setup) so
    /// their shader variants ship in the player; without them we configure copies at run time.
    /// </summary>
    public static class DeviceLook
    {
        public const string KeyResource = "Device/DeviceKey";
        public const string ClearResource = "Device/DeviceClear";
        public const string ShadowResource = "Device/DeviceShadow";

        private const string BaseColor = "_BaseColor";
        private const string BaseMap = "_BaseMap";
        private const string Metallic = "_Metallic";
        private const string Smoothness = "_Smoothness";
        public const string EmissionColor = "_EmissionColor";
        private const string EmissionMap = "_EmissionMap";

        /// <summary>Sets a URP Lit or Unlit material to transparent: premultiplied (glass, keeps highlights) or alpha blend.</summary>
        public static void MakeTransparent(Material m, bool premultiply)
        {
            if (m == null) return;
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", premultiply ? 1 : 0);
            m.SetFloat("_SrcBlend", premultiply ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (premultiply) m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); else m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Material Template(string resource, Material fallback, System.Action<Material> configure)
        {
            var res = Resources.Load<Material>(resource);
            var m = res != null ? new Material(res) : new Material(fallback);
            if (res == null) configure(m);
            m.hideFlags = HideFlags.DontSave;
            return m;
        }

        public static Material Instance(Material src, string name)
        {
            var m = new Material(src) { name = name, hideFlags = HideFlags.DontSave };
            return m;
        }

        /// <summary>Rubber keys: lit, low gloss, an emission map for the backlight.</summary>
        public static Material Keys(Material body)
        {
            var m = Template(KeyResource, body, x => { x.EnableKeyword("_EMISSION"); });
            m.name = "DeviceKeys";
            m.SetFloat(Metallic, 0f);
            m.SetFloat(Smoothness, 0.42f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetTexture(EmissionMap, KeyGlowAtlas());
            m.SetColor(EmissionColor, Color.black);
            return m;
        }

        /// <summary>Clear lit material: x-ray shell and the cover glass over the screen.</summary>
        public static Material Clear(Material body, string name)
        {
            var m = Template(ClearResource, body, x => MakeTransparent(x, true));
            m.name = name;
            return m;
        }

        public static Material Shadow(Material unlit)
        {
            var m = Template(ShadowResource, unlit, x => MakeTransparent(x, false));
            m.name = "DeviceShadow";
            m.SetTexture(BaseMap, ShadowBlob());
            m.SetColor(BaseColor, new Color(0, 0, 0, 0.62f));
            return m;
        }

        /// <summary>
        /// Painted plastic with a soft sheen; pale neutral shells read as satin metal paint. Smoother than this, the flat
        /// back mirrors the key light and flashes white at some angles.
        /// </summary>
        public static void Shell(Material m, Color shell, float alpha = 1f)
        {
            float h, s, v;
            Color.RGBToHSV(shell, out h, out s, out v);
            bool metal = s < 0.2f && v > 0.45f;
            var c = shell; c.a = alpha;
            m.SetColor(BaseColor, c);
            m.SetFloat(Metallic, metal ? 0.55f : 0.08f);
            m.SetFloat(Smoothness, metal ? 0.58f : 0.54f);
        }

        // ------------------------------------------------------------------ slab finishes (docs/DEPTH.md §10)

        /// <summary>The colour of the frame round a slab: plastic to Body 6, then metal that takes some of the shell colour.</summary>
        public static Color FrameTint(int body, Color shell)
        {
            if (body <= 6) return shell;
            if (body == 7) return Color.Lerp(new Color(0.80f, 0.81f, 0.84f), shell, 0.42f);
            if (body == 8) return Color.Lerp(new Color(0.90f, 0.90f, 0.92f), shell, 0.22f);
            return Color.Lerp(shell, new Color(0.62f, 0.60f, 0.57f), 0.4f);
        }

        /// <summary>Frame material: moulded plastic (6), brushed metal (7), polished metal (8), blasted tinted metal (9).</summary>
        public static void Frame(Material m, int body, Color shell)
        {
            if (body <= 6) { Shell(m, shell); m.SetTexture(BaseMap, null); return; }
            m.SetColor(BaseColor, FrameTint(body, shell));
            m.SetTexture(BaseMap, body == 8 ? null : Brushed());
            m.SetFloat(Metallic, body == 7 ? 0.5f : body == 8 ? 0.72f : 0.6f);
            m.SetFloat(Smoothness, body == 7 ? 0.56f : body == 8 ? 0.8f : 0.5f);
        }

        /// <summary>Back panel: the metal of the frame (7), glossy glass over colour (8), frosted glass (9).</summary>
        public static void Back(Material m, int body, Color shell)
        {
            m.SetColor(BaseColor, Color.Lerp(shell, Color.white, 0.06f));
            m.SetTexture(BaseMap, Sheen());
            m.SetFloat(Metallic, body >= 9 ? 0.2f : 0.12f);
            m.SetFloat(Smoothness, body >= 9 ? 0.52f : 0.86f);
        }

        /// <summary>A plain metal or glass part: colour, metal and gloss only, so no new shader variant is needed.</summary>
        public static void Plain(Material m, Color c, float metal, float gloss)
        {
            m.SetColor(BaseColor, c);
            m.SetTexture(BaseMap, null);
            m.SetFloat(Metallic, metal);
            m.SetFloat(Smoothness, gloss);
        }

        private static Texture2D _brushed, _sheen;

        /// <summary>Fine streaks that run round the frame (they vary along V only).</summary>
        private static Texture2D Brushed()
        {
            if (_brushed != null) return _brushed;
            const int w = 4, h = 256;
            var px = new Color[w * h];
            var rng = new System.Random(77);
            float slow = 0.9f;
            for (int y = 0; y < h; y++)
            {
                slow = Mathf.Lerp(slow, 0.9f + 0.1f * (float)rng.NextDouble(), 0.35f);
                float v = Mathf.Clamp01(slow + 0.05f * ((float)rng.NextDouble() - 0.5f));
                for (int x = 0; x < w; x++) px[y * w + x] = new Color(v, v, v, 1);
            }
            _brushed = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "BrushedMetal", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            _brushed.SetPixels(px); _brushed.Apply(true);
            return _brushed;
        }

        /// <summary>Depth under a glass back: lighter at the top left, deeper at the bottom right, one soft band between.</summary>
        private static Texture2D Sheen()
        {
            if (_sheen != null) return _sheen;
            const int n = 64;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = (x + (n - 1 - y)) / (2f * (n - 1));       // 0 at the top left
                    float band = Mathf.Exp(-(d - 0.42f) * (d - 0.42f) * 70f);
                    float v = Mathf.Lerp(0.98f, 0.62f, d) + band * 0.16f;
                    px[y * n + x] = new Color(Mathf.Clamp01(v), Mathf.Clamp01(v), Mathf.Clamp01(v + 0.02f), 1);
                }
            _sheen = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "GlassSheen", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _sheen.SetPixels(px); _sheen.Apply(true);
            return _sheen;
        }

        /// <summary>Makes an alpha-blended picture material from the shipped shadow template (makers' portraits).</summary>
        public static Material Picture(Material unlit)
        {
            var m = Template(ShadowResource, unlit, x => MakeTransparent(x, false));
            m.name = "DevicePicture";
            m.SetColor(BaseColor, Color.white);
            return m;
        }

        /// <summary>Keys contrast with the shell: silver rubber on dark shells, graphite rubber on light ones.</summary>
        public static bool LightLegends(Color shell)
        {
            return shell.grayscale > 0.5f;
        }

        public static Color KeyTint(Color shell)
        {
            if (LightLegends(shell)) return Color.Lerp(new Color(0.82f, 0.83f, 0.85f), shell, 0.15f);
            return Color.Lerp(new Color(0.66f, 0.68f, 0.72f), shell, 0.35f);
        }

        public static void KeyMaterial(Material m, Color shell, float alpha = 1f)
        {
            var c = KeyTint(shell); c.a = alpha;
            m.SetColor(BaseColor, c);
            m.SetTexture(BaseMap, KeyAtlas(LightLegends(shell)));
        }

        // ------------------------------------------------------------------ key legend atlas

        public const int AtlasCols = 5, AtlasRows = 4, Cell = 96;

        /// <summary>UV rectangle (u0, v0, width, height) of a legend in the key atlas.</summary>
        public static Vector4 LegendCell(KeyLegend l)
        {
            int i = (int)l, col = i % AtlasCols, row = i / AtlasCols;
            // Inset half a pixel so mip sampling never bleeds a neighbour's glyph.
            float pu = 0.5f / (AtlasCols * Cell), pv = 0.5f / (AtlasRows * Cell);
            return new Vector4((float)col / AtlasCols + pu, 1f - (float)(row + 1) / AtlasRows + pv, 1f / AtlasCols - 2 * pu, 1f / AtlasRows - 2 * pv);
        }

        private static readonly string[] Letters = { "", "", "ABC", "DEF", "GHI", "JKL", "MNO", "PQRS", "TUV", "WXYZ" };
        private static readonly Color CallGreen = new Color(0.2f, 0.82f, 0.36f), EndRed = new Color(0.95f, 0.28f, 0.22f);

        private static Texture2D _atlasDark, _atlasLight, _glow;

        private static float[] LegendMask(out Color[] tint)
        {
            int W = AtlasCols * Cell, H = AtlasRows * Cell;
            var c = new PixelCanvas(W, H);
            c.Clear(Color.black);
            for (int i = 0; i <= (int)KeyLegend.Blank; i++)
            {
                int x0 = (i % AtlasCols) * Cell, y0 = (i / AtlasCols) * Cell, mid = y0 + Cell / 2;
                var l = (KeyLegend)i;
                if (l <= KeyLegend.D9)
                {
                    string dg = ((int)l).ToString(), le = Letters[(int)l];
                    int wd = PixelCanvas.TextW(dg, 4), wl = PixelCanvas.TextW(le, 2), gap = le.Length > 0 ? 5 : 0;
                    int x = x0 + (Cell - wd - gap - wl) / 2;
                    c.Text(x, mid - 14, dg, Color.white, 4);
                    if (le.Length > 0) c.Text(x + wd + gap, mid - 4, le, Color.white, 2);
                }
                else if (l == KeyLegend.Star) c.Text(x0 + (Cell - PixelCanvas.TextW("*", 4)) / 2, mid - 14, "*", Color.white, 4);
                else if (l == KeyLegend.Hash) c.Text(x0 + (Cell - PixelCanvas.TextW("#", 4)) / 2, mid - 14, "#", Color.white, 4);
                else if (l == KeyLegend.Call) c.Icon(x0 + (Cell - 27) / 2, mid - 10, PixelCanvas.IconHandset, CallGreen, 3);
                else if (l == KeyLegend.End) c.Icon(x0 + (Cell - 27) / 2, mid - 10, PixelCanvas.IconHandset, EndRed, 3);
                else if (l == KeyLegend.Soft) c.RoundRect(x0 + Cell / 2 - 15, mid - 2.5f, 30, 5, 2.5f, Color.white);
                else if (l == KeyLegend.Nav)
                {
                    float cx = x0 + Cell * 0.5f, cy = mid, rr = Cell * 0.36f;
                    for (int k = 0; k < 4; k++)
                    {
                        var dir = new Vector2(Mathf.Cos(k * Mathf.PI * 0.5f), Mathf.Sin(k * Mathf.PI * 0.5f));
                        var side = new Vector2(-dir.y, dir.x);
                        for (int t = 0; t < 7; t++)
                            for (int s = -t; s <= t; s++)
                            {
                                var p = new Vector2(cx, cy) + dir * (rr + 3 - t) + side * (s * 0.9f);
                                c.Circle(p.x, p.y, 0.8f, Color.white);
                            }
                    }
                }
                else if (l == KeyLegend.Select)
                {
                    c.Circle(x0 + Cell * 0.5f, mid, Cell * 0.3f, Color.white);
                    c.Circle(x0 + Cell * 0.5f, mid, Cell * 0.3f - 4, Color.black);
                }
            }
            tint = c.Px;
            var mask = new float[W * H];
            for (int i = 0; i < mask.Length; i++) mask[i] = Mathf.Max(c.Px[i].r, Mathf.Max(c.Px[i].g, c.Px[i].b));
            return mask;
        }

        /// <summary>Base colour atlas: concave rubber keys with printed legends (dark on silver, or light on graphite).</summary>
        public static Texture2D KeyAtlas(bool lightLegends)
        {
            var cached = lightLegends ? _atlasLight : _atlasDark;
            if (cached != null) return cached;
            Color[] tint;
            var mask = LegendMask(out tint);
            int W = AtlasCols * Cell, H = AtlasRows * Cell;
            var c = new PixelCanvas(W, H);
            float keyV = lightLegends ? 0.24f : 1f;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    // Concave cap: a touch lighter in the middle of each cell.
                    float u = (x % Cell) / (float)Cell - 0.5f, v = (y % Cell) / (float)Cell - 0.5f;
                    float dish = 0.93f + 0.07f * Mathf.Clamp01(1f - (u * u + v * v) * 3f);
                    var key = new Color(keyV * dish, keyV * dish, keyV * dish, 1);
                    int i = y * W + x;
                    var t = tint[i];
                    bool colored = Mathf.Abs(t.r - t.g) > 0.2f;
                    Color legend = colored ? (lightLegends ? Color.Lerp(t, Color.white, 0.25f) : t * 0.75f) : (lightLegends ? Color.white : new Color(0.12f, 0.12f, 0.13f));
                    var o = Color.Lerp(key, legend, mask[i]); o.a = 1;
                    c.Px[i] = o;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = lightLegends ? "KeyAtlasLight" : "KeyAtlasDark", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            c.Upload(tex, 1, 0, 0);
            if (lightLegends) _atlasLight = tex; else _atlasDark = tex;
            return tex;
        }

        /// <summary>Emission atlas: bright legends with a soft halo, and a faint glow through the rubber.</summary>
        public static Texture2D KeyGlowAtlas()
        {
            if (_glow != null) return _glow;
            Color[] tint;
            var mask = LegendMask(out tint);
            int W = AtlasCols * Cell, H = AtlasRows * Cell;
            var halo = Blur(Blur(mask, W, H, 3), W, H, 3);
            var c = new PixelCanvas(W, H);
            for (int i = 0; i < mask.Length; i++)
            {
                var t = tint[i];
                bool colored = Mathf.Abs(t.r - t.g) > 0.2f;
                var col = colored ? t : Color.white;
                int cellIndex = (i / W / Cell) * AtlasCols + (i % W) / Cell;
                float k = cellIndex == (int)KeyLegend.Blank ? 0f : Mathf.Clamp01(0.12f + halo[i] * 0.45f + mask[i]);
                var o = Color.Lerp(Color.white, col, mask[i]) * k; o.a = 1;
                c.Px[i] = o;
            }
            _glow = new Texture2D(W, H, TextureFormat.RGBA32, true) { name = "KeyGlowAtlas", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            c.Upload(_glow, 1, 0, 0);
            return _glow;
        }

        private static float[] Blur(float[] src, int w, int h, int r)
        {
            var tmp = new float[src.Length];
            var dst = new float[src.Length];
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += src[y * w + Mathf.Clamp(x + k, 0, w - 1)];
                    tmp[y * w + x] = s * inv;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int k = -r; k <= r; k++) s += tmp[Mathf.Clamp(y + k, 0, h - 1) * w + x];
                    dst[y * w + x] = s * inv;
                }
            return dst;
        }

        // ------------------------------------------------------------------ shadow and environment

        private static Texture2D _blob;

        public static Texture2D ShadowBlob()
        {
            if (_blob != null) return _blob;
            const int n = 64;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float r2 = u * u + v * v;
                    float a = Mathf.Exp(-r2 * 4.2f) * Mathf.Clamp01((1f - r2) * 3f);
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            _blob = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "ShadowBlob", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            _blob.SetPixels(px);
            _blob.Apply(false);
            return _blob;
        }

        /// <summary>
        /// A night-studio environment: near-black floor, graphite walls, a large warm softbox upper left
        /// (the key), a narrow cool strip to the right and behind (the rim), and a dim ceiling panel.
        /// Kept dim so grazing reflections on the side band stay a soft line, not a white frame.
        /// </summary>
        public static Cubemap StudioCubemap()
        {
            const int size = 128;
            var cube = new Cubemap(size, TextureFormat.RGBA32, true) { name = "StudioEnv", hideFlags = HideFlags.DontSave };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            var px = new Color[size * size];
            var keyDir = new Vector3(-0.62f, 0.5f, -0.6f).normalized;
            var rimDir = new Vector3(0.9f, 0.12f, 0.42f).normalized;
            var fillDir = new Vector3(0.45f, 0.05f, -0.9f).normalized;
            foreach (var f in faces)
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        Vector3 dir = FaceDir(f, (x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1).normalized;
                        float up = dir.y * 0.5f + 0.5f;
                        var c = Color.Lerp(new Color(0.012f, 0.013f, 0.016f), new Color(0.085f, 0.09f, 0.105f), Mathf.SmoothStep(0.25f, 0.9f, up));
                        float key = Box(dir, keyDir, 0.86f, 0.93f);
                        float rim = Strip(dir, rimDir, 0.11f, 0.6f);
                        float fill = Box(dir, fillDir, 0.9f, 0.96f);
                        float top = Mathf.SmoothStep(0.82f, 0.95f, dir.y);
                        c += new Color(1f, 0.9f, 0.78f) * key * 0.85f
                           + new Color(0.55f, 0.72f, 1f) * rim * 0.6f
                           + new Color(1f, 0.85f, 0.7f) * fill * 0.18f
                           + new Color(0.9f, 0.92f, 1f) * top * 0.22f;
                        c.a = 1;
                        px[y * size + x] = c;
                    }
                cube.SetPixels(px, f);
            }
            cube.Apply(true);
            return cube;
        }

        private static float Box(Vector3 dir, Vector3 centre, float edge0, float edge1)
        {
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(edge0, edge1, Vector3.Dot(dir, centre)));
        }

        /// <summary>A tall soft strip: narrow across, long vertically.</summary>
        private static float Strip(Vector3 dir, Vector3 centre, float halfWidth, float halfHeight)
        {
            var flat = new Vector3(dir.x, 0, dir.z).normalized;
            var cflat = new Vector3(centre.x, 0, centre.z).normalized;
            float across = Mathf.Acos(Mathf.Clamp(Vector3.Dot(flat, cflat), -1, 1));
            float k = 1f - Mathf.SmoothStep(halfWidth * 0.5f, halfWidth, across);
            float v = 1f - Mathf.SmoothStep(halfHeight * 0.7f, halfHeight, Mathf.Abs(dir.y - centre.y));
            return k * v;
        }

        private static Vector3 FaceDir(CubemapFace f, float u, float v)
        {
            switch (f)
            {
                case CubemapFace.PositiveX: return new Vector3(1, -v, -u);
                case CubemapFace.NegativeX: return new Vector3(-1, -v, u);
                case CubemapFace.PositiveY: return new Vector3(u, 1, v);
                case CubemapFace.NegativeY: return new Vector3(u, -1, -v);
                case CubemapFace.PositiveZ: return new Vector3(u, -v, 1);
                default: return new Vector3(-u, -v, -1);
            }
        }
    }
}
