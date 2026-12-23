using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace DeviceForge.Client.UI
{
    /// <summary>Size class of the safe canvas (docs/LAYOUT.md §1.3).</summary>
    public enum SizeClass { Compact, Regular, Wide }

    /// <summary>What changed in the last <see cref="Layout.Changed"/>.</summary>
    [Flags]
    public enum LayoutChange { None = 0, Scale = 1, Size = 2, Safe = 4, Class = 8, Input = 16 }

    /// <summary>
    /// The adaptive layout service (docs/LAYOUT.md §1). Owns the panel scale (1 u is about 1 pt on handhelds and one
    /// Windows logical pixel on desktops), the size class, the input profile (touch or mouse) and the safe area.
    /// GameApp calls <see cref="Init"/> once before the shell is built and <see cref="Poll"/> every frame.
    ///
    /// Dev flags (Windows player): -dpi N, -form phone|tablet|desktop, -safe L,T,R,B (px), -touch, -uiscale P, -layoutdebug.
    /// </summary>
    public static class Layout
    {
        // ---------------------------------------------------------------- state (all sizes in u unless named Px)

        public static SizeClass Class { get; private set; } = SizeClass.Wide;
        public static bool Compact { get { return Class == SizeClass.Compact; } }
        public static bool Regular { get { return Class == SizeClass.Regular; } }
        public static bool Wide { get { return Class == SizeClass.Wide; } }
        /// <summary>Touch profile: tips on tap / long-press, 44 u targets everywhere. Handhelds and -touch.</summary>
        public static bool Touch { get; private set; }
        /// <summary>Phone or tablet form factor (base 160 dpi). Desktop otherwise (base 96 dpi).</summary>
        public static bool Handheld { get; private set; }
        /// <summary>Panel scale: pixels per u.</summary>
        public static float Scale { get; private set; } = 1f;
        public static float Dpi { get; private set; }
        /// <summary>"arg" (-dpi), "screen" (Screen.dpi) or "fallback".</summary>
        public static string DpiSource { get; private set; } = "";
        /// <summary>The whole screen in u.</summary>
        public static Vector2 Canvas { get; private set; }
        /// <summary>Screen size in px.</summary>
        public static Vector2Int ScreenPx { get; private set; }
        /// <summary>Safe-area insets (u) from the OS or -safe: left, top, right, bottom.</summary>
        public static Vector4 RawInsets { get; private set; }
        /// <summary>
        /// Insets the UI is laid out in (u): the raw insets, raised to 8 u on the left, right and bottom on Touch
        /// (rounded corners, back-swipe and gesture-bar areas). The SafeRoot uses these.
        /// </summary>
        public static Vector4 Insets { get; private set; }
        /// <summary>The rect (u, top-left origin) all text and controls must sit in.</summary>
        public static Rect Safe { get; private set; }
        /// <summary>True when -safe simulates insets (the shell then tints them so screenshots show them).</summary>
        public static bool SimulatedSafe { get; private set; }
        public static bool DebugOverlay { get; private set; }

        /// <summary>User "UI size" setting in percent (80..150). Persisted.</summary>
        public static int UserScale { get; private set; } = 100;
        public static readonly int[] UserScaleSteps = { 80, 90, 100, 110, 125, 150 };

        /// <summary>Smallest interactive target (both sides) for the current class and profile.</summary>
        public static float MinTarget { get { return Class == SizeClass.Wide && !Touch ? 24f : 44f; } }

        /// <summary>Fires after any change (window resize, rotation, safe area, UI size, class). See <see cref="LastChange"/>.</summary>
        public static event Action Changed;
        public static LayoutChange LastChange { get; private set; }
        /// <summary>Increments whenever the class or input profile changes (the shell rebuilds instruments then).</summary>
        public static int Generation { get; private set; }

        public const float CompactMaxH = 500, CompactMaxW = 760, WideMinW = 1440, WideMinH = 800, Hysteresis = 24;
        public const float TouchMargin = 8;

        private static PanelSettings _panel;
        private static string _form;          // -form
        private static float _argDpi;         // -dpi
        private static Vector4 _argSafePx;    // -safe
        private static bool _argTouch;
        private static int _lastW = -1, _lastH = -1;
        private static float _lastDpi = -1;
        private static Rect _lastSafePx;
        private static ScreenOrientation _lastOrientation;
        private static bool _dirty;
        private static bool _hasClass;
        private static VisualElement _root;
        private static int _computedFrame = -10;

        /// <summary>
        /// Follows the panel root: when the panel's real size (root size x scale) disagrees with Screen.width/height
        /// (seen when Windows shrinks a window that does not fit the desktop), the panel size wins.
        /// </summary>
        public static void Track(VisualElement root)
        {
            _root = root;
            root.RegisterCallback<GeometryChangedEvent>(_ =>
            {
                var sz = root.layout.size;
                if (sz.x > 1 && sz.y > 1 && (Mathf.Abs(sz.x - Canvas.x) > 1f || Mathf.Abs(sz.y - Canvas.y) > 1f)) _dirty = true;
            });
        }

        /// <summary>The panel size in px: the root's size x scale once laid out, else the screen.</summary>
        private static Vector2 PanelPx()
        {
            float sw = Mathf.Max(1, Screen.width), sh = Mathf.Max(1, Screen.height);
            if (_root == null || _panel == null) return new Vector2(sw, sh);
            var sz = _root.layout.size;
            if (float.IsNaN(sz.x) || sz.x < 2 || sz.y < 2) return new Vector2(sw, sh);
            var px = sz * _panel.scale;
            // only trust the panel when neither the screen size nor the scale just changed (the panel lays out a frame later)
            if (Screen.width == _lastW && Screen.height == _lastH && Time.frameCount - _computedFrame >= 2
                && (Mathf.Abs(px.x - sw) > 2 || Mathf.Abs(px.y - sh) > 2)) return px;
            return new Vector2(sw, sh);
        }

        // ---------------------------------------------------------------- setup

        public static void Init(PanelSettings panel)
        {
            _panel = panel;
            if (_panel != null)
            {
                _panel.scaleMode = PanelScaleMode.ConstantPixelSize;
                _panel.scale = 1f;
            }
            _form = (Arg("-form") ?? "").ToLowerInvariant();
            float d;
            if (float.TryParse(Arg("-dpi") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d) && d > 0) _argDpi = d;
            string safe = Arg("-safe");
            if (!string.IsNullOrEmpty(safe))
            {
                var p = safe.Split(',');
                float[] v = new float[4];
                for (int i = 0; i < 4 && i < p.Length; i++) float.TryParse(p[i], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v[i]);
                _argSafePx = new Vector4(v[0], v[1], v[2], v[3]);
                SimulatedSafe = true;
            }
            _argTouch = Flag("-touch");
            DebugOverlay = Flag("-layoutdebug");

            Handheld = Application.isMobilePlatform || _form == "phone" || _form == "tablet" || (_form == "" && _argDpi >= 140);
            if (_form == "desktop") Handheld = false;
            Touch = Handheld || _argTouch;

            int us = PlayerPrefs.GetInt("df_ui_scale", 100);
            int arg;
            if (int.TryParse(Arg("-uiscale") ?? "", out arg) && arg > 0) us = arg;
            UserScale = Mathf.Clamp(us, 50, 200);
            Compute();
            _dirty = false;
        }

        /// <summary>Call once a frame: recomputes when the screen, dpi, orientation or safe area changed.</summary>
        public static void Poll()
        {
            if (_root != null && Time.frameCount - _computedFrame >= 2)
            {
                var sz = _root.layout.size;
                if (sz.x > 1 && sz.y > 1 && (Mathf.Abs(sz.x - Canvas.x) > 1f || Mathf.Abs(sz.y - Canvas.y) > 1f)) _dirty = true;
            }
            if (_dirty || Screen.width != _lastW || Screen.height != _lastH || Screen.safeArea != _lastSafePx
                || Screen.orientation != _lastOrientation || (_argDpi <= 0 && !Mathf.Approximately(Screen.dpi, _lastDpi)))
            {
                _dirty = false;
                Compute();
            }
        }

        /// <summary>Sets the user UI size (percent) and persists it. The canvas floor (624 x 352 u of safe area) still applies.</summary>
        public static void SetUserScale(int percent, bool persist = true)
        {
            UserScale = Mathf.Clamp(percent, 50, 200);
            if (persist)
            {
                PlayerPrefs.SetInt("df_ui_scale", UserScale);
                PlayerPrefs.Save();
            }
            _dirty = true;
            Poll();
        }

        /// <summary>Index of the biggest UI size step that still changes something here (the canvas floor clamps the ones above).</summary>
        public static int MaxUserScaleStep()
        {
            int i = UserScaleSteps.Length - 1;
            while (i > 0 && Mathf.Approximately(RawScale(UserScaleSteps[i]), RawScale(UserScaleSteps[i - 1]))) i--;
            return i;
        }

        /// <summary>True when the UI size step would change anything (the canvas floor clamps big steps on small screens).</summary>
        public static bool UserScaleEffective(int percent)
        {
            float a = RawScale(percent), b = RawScale(UserScale);
            return !Mathf.Approximately(a, b) || percent == UserScale;
        }

        // ---------------------------------------------------------------- the maths (§1.1)

        private static float BaseDpi { get { return Handheld ? 160f : 96f; } }

        private static float ResolveDpi(out string source)
        {
            if (_argDpi > 0) { source = "arg"; return _argDpi; }
            float sd = Screen.dpi;
            if (sd > 1) { source = "screen"; return sd; }
            source = "fallback";
            if (!Handheld) return 96f;
            float shortSide = Mathf.Min(Screen.width, Screen.height), longSide = Mathf.Max(Screen.width, Screen.height);
            float aspect = shortSide > 0 ? longSide / shortSide : 1.78f;
            return aspect >= 1.6f ? shortSide / 400f * 160f : shortSide / 800f * 160f;
        }

        private static float RawScale(int userPercent)
        {
            string src;
            float dpi = ResolveDpi(out src);
            float s = dpi / BaseDpi * (userPercent / 100f);
            var px = PanelPx();
            float w = px.x, h = px.y;
            // the floor counts what is left inside the notch and the home bar: every phone layout is made for 624 x 352 u
            // of safe area. A side takes its inset or the touch margin (in u), whichever is larger, so each pair is a limit
            s = Mathf.Min(s, w / 640f, h / 360f);
            var c = SafePx(w, h);
            float m = Touch ? TouchMargin : 0;
            s = Mathf.Min(s, Mathf.Min((w - c.x - c.z) / 624f, (w - Mathf.Max(c.x, c.z)) / (624f + m)));
            s = Mathf.Min(s, Mathf.Min((h - c.y - c.w) / 352f, (h - c.y) / (352f + m)));
            return Mathf.Max(s, 0.5f);
        }

        /// <summary>The unsafe edges in px: left, top, right, bottom.</summary>
        private static Vector4 SafePx(float w, float h)
        {
            if (SimulatedSafe) return _argSafePx;
            var sa = Screen.safeArea;
            if (sa.width <= 0 || sa.height <= 0) return Vector4.zero;
            return new Vector4(Mathf.Max(0, sa.xMin), Mathf.Max(0, h - sa.yMax), Mathf.Max(0, w - sa.xMax), Mathf.Max(0, sa.yMin));
        }

        private static void Compute()
        {
            var change = LayoutChange.None;
            var ppx = PanelPx();
            int w = Mathf.Max(1, Mathf.RoundToInt(ppx.x)), h = Mathf.Max(1, Mathf.RoundToInt(ppx.y));
            if (Mathf.Abs(w * 1f - ScreenPx.x) > 0.5f || Mathf.Abs(h * 1f - ScreenPx.y) > 0.5f) change |= LayoutChange.Size;
            _lastW = Screen.width; _lastH = Screen.height;
            _computedFrame = Time.frameCount;
            _lastDpi = Screen.dpi;
            _lastSafePx = Screen.safeArea;
            _lastOrientation = Screen.orientation;

            string src;
            Dpi = ResolveDpi(out src);
            DpiSource = src;
            float scale = RawScale(UserScale);
            if (!Mathf.Approximately(scale, Scale)) change |= LayoutChange.Scale;
            Scale = scale;
            if (_panel != null && !Mathf.Approximately(_panel.scale, scale)) _panel.scale = scale;
            ScreenPx = new Vector2Int(w, h);
            Canvas = new Vector2(w / scale, h / scale);

            // safe area in u
            var rawPx = SafePx(w, h);
            var raw = new Vector4(Mathf.Max(0, rawPx.x / scale), Mathf.Max(0, rawPx.y / scale), Mathf.Max(0, rawPx.z / scale), Mathf.Max(0, rawPx.w / scale));
            float m = Touch ? TouchMargin : 0;
            var ins = new Vector4(Mathf.Max(raw.x, m), raw.y, Mathf.Max(raw.z, m), Mathf.Max(raw.w, m));
            if (raw != RawInsets || ins != Insets) change |= LayoutChange.Safe;
            RawInsets = raw;
            Insets = ins;
            Safe = new Rect(ins.x, ins.y, Mathf.Max(1, Canvas.x - ins.x - ins.z), Mathf.Max(1, Canvas.y - ins.y - ins.w));

            // size class from the safe canvas (raw insets), with a 24 u band so a dragged window edge does not flicker
            float sw = Canvas.x - raw.x - raw.z, sh = Canvas.y - raw.y - raw.w;
            var cls = ClassFor(sw, sh, _hasClass ? Class : (SizeClass?)null);
            if (!_hasClass || cls != Class) { change |= LayoutChange.Class; Generation++; }
            Class = cls;
            _hasClass = true;

            Theme.Apply(cls, Touch);
            LastChange = change;
            if (change != LayoutChange.None)
            {
                Debug.Log("[DeviceForge] layout " + Describe());
                Changed?.Invoke();
            }
        }

        /// <summary>The size class for a safe canvas (u). prev, when given, applies the 24 u hysteresis band.</summary>
        public static SizeClass ClassFor(float w, float h, SizeClass? prev)
        {
            float cH = CompactMaxH, cW = CompactMaxW, wW = WideMinW, wH = WideMinH;
            if (prev == SizeClass.Compact) { cH += Hysteresis; cW += Hysteresis; }
            if (prev == SizeClass.Wide) { wW -= Hysteresis; wH -= Hysteresis; }
            if (h < cH || w < cW) return SizeClass.Compact;
            if (!Handheld && w >= wW && h >= wH) return SizeClass.Wide;
            return SizeClass.Regular;
        }

        /// <summary>
        /// Frame selection (LAYOUT §4 intro): a screen uses its Regular frame only when its area is at least 1000 x 600 u;
        /// below that (8" tablets, short windows) it uses its Compact frame with the current (Regular) tokens.
        /// </summary>
        public static bool UseCompactFrame(Vector2 area)
        {
            if (Class == SizeClass.Compact) return true;
            if (Class == SizeClass.Wide) return false;
            return area.x < 1000 || area.y < 600;
        }

        public static string Describe()
        {
            return "px " + ScreenPx.x + "x" + ScreenPx.y + ", dpi " + Dpi.ToString("0.#") + " (" + DpiSource + "), " + (Handheld ? "handheld" : "desktop")
                + ", ui " + UserScale + "%, scale " + Scale.ToString("0.###") + ", canvas " + Canvas.x.ToString("0") + "x" + Canvas.y.ToString("0")
                + ", safe " + R(Safe) + ", class " + Class + ", " + (Touch ? "touch" : "mouse");
        }

        private static string R(Rect r) { return r.x.ToString("0") + "," + r.y.ToString("0") + " " + r.width.ToString("0") + "x" + r.height.ToString("0"); }

        /// <summary>USS classes for the root: df-compact / df-regular / df-wide and df-touch / df-mouse.</summary>
        public static void ApplyClasses(VisualElement root)
        {
            root.EnableInClassList("df-compact", Class == SizeClass.Compact);
            root.EnableInClassList("df-regular", Class == SizeClass.Regular);
            root.EnableInClassList("df-wide", Class == SizeClass.Wide);
            root.EnableInClassList("df-touch", Touch);
            root.EnableInClassList("df-mouse", !Touch);
        }

        private static string Arg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == name) return args[i + 1];
            return null;
        }

        private static bool Flag(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs()) if (a == name) return true;
            return false;
        }
    }
}
