using System;
using System.Collections.Generic;
using DeviceForge.Client.App;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// An off-screen product studio (GAME_DESIGN 14.4) that renders the current design, from a
    /// 2000 keypad phone to a 2026 fold, into a RenderTexture, shown in the UI as an element's background. The stage lives on its
    /// own layer far from everything else. A second, hidden rig renders cached thumbnails without
    /// touching the live turntable. Entry points: ShowDesign, SetScreenTier, SetYaw/AddYaw/FaceFront,
    /// Spin, XRay, PowerOn, KeypadLeaves, FoldAngle, Thumbnail.
    /// </summary>
    public sealed partial class DevicePreview : MonoBehaviour
    {
        public const int StageLayer = 31;

        public Material BodyMaterial;
        public Material ScreenMaterial;
        public Material GlassMaterial;
        public RenderTexture Target { get; private set; }

        public static DevicePreview Current { get; private set; }

        /// <summary>Auto-rotate the turntable (18 degrees a second). SetYaw/AddYaw pause it for a moment.</summary>
        public bool Spin = true;
        public bool Spinning { get { return Spin; } set { Spin = value; } }

        /// <summary>X-ray view (5): fades the shell to 15% and shows the board layout inside. Set by the Bench.</summary>
        public bool XRay { get; set; }

        /// <summary>The design on the turntable (null before the first ShowDesign).</summary>
        public Design Shown { get; private set; }

        /// <summary>Raised during Power-on: "glow", "mark", "chime", "shake", "done", so the caller can time sound and UI.</summary>
        public event Action<string> PowerBeat;

        private const float FieldOfView = 24f;
        private const float Tilt = 6f, Roll = -3f;
        private const float ThreeQuarterYaw = -30f;

        private Camera _cam;
        private DeviceRig _live;
        private float _yaw = ThreeQuarterYaw;
        private float _holdUntil;
        private float _xr;
        private float _camDist, _camDistTarget = 10f;
        private Color _company = Color.white;
        private PanelSpec _panel;
        private DeviceSpec _spec;
        private string _brand = "", _date = "";
        private ulong _sig;
        private Color _shown = Color.grey;
        private bool _explicitCompany, _tierOverride;
        private float _dateCheck;

        // Face-front and Power-on state.
        private float _faceFrom, _faceTo, _faceStart = -1, _faceDur;
        private float _powerStart = -1;
        private bool _powerShort;
        private Action _powerDone;
        private int _beat;
        private Texture2D _bootTex;
        private string _bootKey = "";
        private float _screenPower = 1f;
        private const float BacklightLevel = 0.55f;

        public static DevicePreview Create(Material body, Material screen, Material glass, int width, int height)
        {
            var go = new GameObject("DeviceStage");
            go.transform.position = new Vector3(0, -500, 0);
            var p = go.AddComponent<DevicePreview>();
            p.BodyMaterial = body;
            p.ScreenMaterial = screen;
            p.GlassMaterial = glass;
            p.Build(width, height);
            Current = p;
            return p;
        }

        // ------------------------------------------------------------------ studio

        private void Build(int width, int height)
        {
            // Start small on phones (memory) and grow to the largest view actually on screen (see SizeToViews):
            // the texture always matches the view's physical pixels, so it stays sharp without wasting memory.
            int side = Mathf.Clamp(Mathf.Max(width, height), MinSide, MaxSide);
            if (Application.isMobilePlatform) side = Mathf.Min(side, 512);
            Target = new RenderTexture(side, side, 24, RenderTextureFormat.ARGB32) { antiAliasing = Msaa, name = "DevicePreviewRT" };
            Target.Create();

            _cam = MakeCamera("StageCamera", Target);

            // Product-shot lighting (14.1): warm key upper left, cool rim from the right and behind,
            // a low warm fill from the front and a soft top light for the key caps.
            AddLight("Key", new Vector3(0.55f, -0.55f, 0.62f), 1.35f, new Color(1f, 0.95f, 0.88f));
            AddLight("Rim", new Vector3(-0.82f, -0.12f, -0.56f), 1.25f, new Color(0.6f, 0.77f, 1f));
            AddLight("Fill", new Vector3(-0.25f, 0.3f, 0.92f), 0.28f, new Color(1f, 0.84f, 0.7f));
            AddLight("Top", new Vector3(0.05f, -1f, 0.25f), 0.35f, new Color(0.95f, 0.96f, 1f));

            DeviceRig.PortraitOf = Portrait;
            _live = new DeviceRig(transform, "Device", BodyMaterial, ScreenMaterial, GlassMaterial, StageLayer);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.16f, 0.17f, 0.2f);
            RenderSettings.ambientEquatorColor = new Color(0.08f, 0.08f, 0.09f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.025f);
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.05f, 0.052f, 0.06f));
            sh.AddDirectionalLight(Vector3.up, new Color(0.14f, 0.15f, 0.18f), 1f);
            sh.AddDirectionalLight(Vector3.down, new Color(0.02f, 0.02f, 0.02f), 1f);
            RenderSettings.ambientProbe = sh;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = DeviceLook.StudioCubemap();
            RenderSettings.reflectionIntensity = 0.65f;

            // Until a screen shows a design, the turntable holds the guided starter (5.6).
            ShowDesign(Bench.Pip1(), Theme.Shells[0]);
        }

        private Camera MakeCamera(string name, RenderTexture rt)
        {
            var camGo = new GameObject(name);
            camGo.transform.SetParent(transform, false);
            camGo.layer = StageLayer;
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << StageLayer;
            cam.fieldOfView = FieldOfView;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 40f;
            cam.targetTexture = rt;
            cam.allowHDR = false;
            return cam;
        }

        private void AddLight(string name, Vector3 travel, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.LookRotation(travel.normalized);
            go.layer = StageLayer;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.cullingMask = 1 << StageLayer;
            l.shadows = LightShadows.None;
        }

        /// <summary>Distance that fits a device of this size in the frame, with room for the shadow.</summary>
        private static float FitDistance(float heightUnits, float widthUnits)
        {
            float half = Mathf.Max(heightUnits * 0.5f / 0.8f, widthUnits * 0.9f) + 0.2f;
            return half / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        private static void Frame(Camera cam, Vector3 centre, float dist, float look)
        {
            float lift = dist * Mathf.Tan(5f * Mathf.Deg2Rad);
            cam.transform.localPosition = centre + new Vector3(0, lift, -dist);
            cam.transform.LookAt(cam.transform.parent.TransformPoint(centre + new Vector3(0, look, 0)));
        }

        // ------------------------------------------------------------------ the design

        /// <summary>
        /// Rebuilds the device on the turntable from a design: body W x H x T (mm), corner radius, the
        /// screen sized from the diagonal, the keypad for the input kind, antenna, buttons, the board for
        /// x-ray, and the device's own screen for its display tier. Cheap enough to call on every bench
        /// edit: an unchanged design returns at once, and meshes are cached by their parameters.
        /// The company colour (screen wallpaper, logo, backlight) comes from the design's owner.
        /// </summary>
        public void ShowDesign(Design d, Color shell)
        {
            if (d == null) return;
            Show(d, shell, CompanyColor(d), false);
        }

        /// <summary>As ShowDesign(d, shell), with an explicit company colour (kept until the next ShowDesign).</summary>
        public void ShowDesign(Design d, Color shell, Color company)
        {
            Show(d, shell, company, true);
        }

        private void Show(Design d, Color shell, Color company, bool explicitCompany)
        {
            if (_live == null || d == null) return;
            _explicitCompany = explicitCompany;
            if (_sample) { _sample = false; _foldAsked = null; }
            _tierOverride = false;
            Shown = d;
            _brand = BrandOf(d);
            ShowSpec(DeviceSpec.From(d), RivalShell(d, shell), company, () => BoardFor(d));
            _shown = shell;
        }

        /// <summary>Puts a phone on the turntable from its plain description (designs and the gallery both end here).</summary>
        private void ShowSpec(DeviceSpec spec, Color shell, Color company, Func<BenchResult> board)
        {
            if (_leaving) EndLeave(false);
            _date = DateText();
            _company = company;
            _spec = spec;
            _panel = PanelSpec.Of(spec);
            ulong sig = Mix(spec.Signature(), shell, company);
            if (sig != _sig)
            {
                bool first = _sig == 0;
                _sig = sig;
                _live.SetActive(true);
                _live.Build(spec, shell, company, board != null ? board() : null);
                ApplyPose(true);
                _camDistTarget = FitDistance(_live.HeightUnits, _live.WidthUnits);
                if (first || Tween.ReduceMotion) _camDist = _camDistTarget;
            }
            if (_powerStart < 0) ApplyIdleScreen();
        }

        /// <summary>
        /// Shows the screen look of another display tier on the live device (5.8), for previews such as a
        /// research hover. The next ShowDesign returns to the design's own tier.
        /// </summary>
        public void SetScreenTier(int displayTier, Color company)
        {
            _panel.Screen = Mathf.Max(1, displayTier);
            _company = company;
            _tierOverride = true;
            if (_powerStart < 0) ApplyIdleScreen();
        }

        private void ApplyIdleScreen()
        {
            if (_live == null) return;
            _live.ScreenGain = Gain(_panel);
            ShowHome();
            _live.SetScreenPower(_screenPower, DeviceScreen.OffLevel(_panel.Screen));
            _live.SetBacklight(KeyLight(_panel, _company), BacklightLevel * _screenPower);
        }

        /// <summary>Screen brightness 0..1 (0 = backlight off). The keypad backlight follows it.</summary>
        public float ScreenPower
        {
            get { return _screenPower; }
            set { _screenPower = Mathf.Clamp01(value); if (_powerStart < 0) ApplyIdleScreen(); }
        }

        /// <summary>
        /// The board for the x-ray. When the bench cannot answer for this shape (its grid is not the one the phone draws),
        /// the board is worked out from the placed parts, so the x-ray never shows a board wider than the body.
        /// </summary>
        private static BenchResult BoardFor(Design d)
        {
            var spec = DeviceSpec.From(d);
            var plan = DeviceLayout.From(spec);
            bool known = true;
            foreach (var p in d.Parts) known &= p.Kind >= 0 && p.Kind < Defs.Parts.Length;
            var br = known ? Evaluate(d) : null;
            return br != null && br.Cols == plan.Cols && br.Rows == plan.Rows ? br : DeviceGallery.Board(spec);
        }

        private static BenchResult Evaluate(Design d)
        {
            try
            {
                if (Session.G != null) return Session.G.Evaluate(d);
                return Bench.Evaluate(d, TechContext.Basic(2000));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DevicePreview] Board evaluation failed: " + e.Message);
                return null;
            }
        }

        private static Color CompanyColor(Design d)
        {
            if (d != null && d.Owner >= 0) return Theme.Rival[Mathf.Clamp(d.Owner, 0, Theme.Rival.Length - 1)];
            return Session.G != null ? Theme.Company(Session.G.S.CompanyColor) : Theme.Amber;
        }

        private static string BrandOf(Design d)
        {
            if (d != null && d.Owner >= 0 && d.Owner < Defs.Rivals.Length) return Defs.Rivals[d.Owner].Name;
            return Session.G != null ? Session.G.S.CompanyName : "Solderline";
        }

        /// <summary>The month and year on the device clock, from the game calendar ("JUL 2000").</summary>
        private static string DateText()
        {
            if (Session.G == null) return "";
            string s = Session.G.DateLabel ?? "";
            int i = s.LastIndexOf('\u00B7');
            return (i >= 0 ? s.Substring(i + 1) : s).Trim();
        }

        private static ulong Signature(Design d, Color shell, Color company) { return Mix(DeviceSpec.From(d).Signature(), shell, company); }

        private static ulong Mix(ulong h, Color shell, Color company)
        {
            void Add(long v) { unchecked { h ^= (ulong)v; h *= 1099511628211UL; } }
            Add(Mathf.RoundToInt(shell.r * 255) | Mathf.RoundToInt(shell.g * 255) << 8 | Mathf.RoundToInt(shell.b * 255) << 16);
            Add(Mathf.RoundToInt(company.r * 255) | Mathf.RoundToInt(company.g * 255) << 8 | Mathf.RoundToInt(company.b * 255) << 16);
            return h == 0 ? 1 : h;
        }

        // ------------------------------------------------------------------ turntable

        /// <summary>Current turntable angle in degrees (0 = facing the camera).</summary>
        public float Yaw { get { return _yaw; } }

        /// <summary>Sets the turntable angle (degrees, 0 = facing the camera). Auto-spin pauses for a moment.</summary>
        public void SetYaw(float yaw) { _yaw = Mathf.Repeat(yaw + 180f, 360f) - 180f; _faceStart = -1; _facing = false; _holdUntil = Time.unscaledTime + 1.5f; }

        /// <summary>Turns the device by a delta (mouse drag on the Bench). Auto-spin pauses for a moment.</summary>
        public void AddYaw(float delta) { SetYaw(_yaw + delta); }

        /// <summary>Turns smoothly to face the camera (or to the three-quarter view) and stops the spin.</summary>
        public void FaceFront(float seconds = 0.6f, bool threeQuarter = false)
        {
            Spin = false;
            _facing = !threeQuarter;
            float target = threeQuarter ? ThreeQuarterYaw : 0f;
            _faceFrom = _yaw;
            _faceTo = _yaw + Mathf.DeltaAngle(_yaw, target);
            _faceDur = Mathf.Max(0.01f, Tween.ReduceMotion ? 0.12f : seconds);
            _faceStart = Time.unscaledTime;
        }

        /// <summary>
        /// Where the device's own screen is in the turntable image right now, as a rectangle in 0..1 of
        /// the view (origin top-left, like UI Toolkit), for overlays drawn on the screen. With yaw near 0
        /// (FaceFront) it is a near-rectangle; at other angles this is its bounding box.
        /// </summary>
        public Rect ScreenViewportRect()
        {
            if (_live == null || _live.Layout == null || _cam == null) return new Rect(0.4f, 0.2f, 0.2f, 0.3f);
            Frame(_cam, Vector3.zero, _camDist > 0.01f ? _camDist : _camDistTarget, -0.06f * _live.HeightUnits);
            float x0 = 1, y0 = 1, x1 = 0, y1 = 0;
            foreach (var w in _live.ScreenCorners())
            {
                var v = _cam.WorldToViewportPoint(w);
                x0 = Mathf.Min(x0, v.x); x1 = Mathf.Max(x1, v.x);
                y0 = Mathf.Min(y0, 1f - v.y); y1 = Mathf.Max(y1, 1f - v.y);
            }
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        /// <summary>Where the power key is in the turntable image right now, 0..1 of the view (origin top-left).</summary>
        public Vector2 PowerKeyPoint()
        {
            if (_live == null || _live.Layout == null || _cam == null) return new Vector2(0.4f, 0.12f);
            Frame(_cam, Vector3.zero, _camDist > 0.01f ? _camDist : _camDistTarget, -0.06f * _live.HeightUnits);
            var v = _cam.WorldToViewportPoint(_live.PowerKey);
            return new Vector2(Mathf.Clamp01(v.x), Mathf.Clamp01(1f - v.y));
        }

        // ------------------------------------------------------------------ Power-on (13.3)

        /// <summary>True while PowerOn is playing.</summary>
        public bool PoweringOn { get { return _powerStart >= 0; } }

        /// <summary>
        /// Plays the device's part of Power-on (13.3), timed from this call (call it at the 0.6 s "cut to
        /// the Shell" beat): it turns to face front, the screen glows (flickering on mono and grey panels),
        /// the company mark draws itself on the device screen, the keypad backlight ripples key by key,
        /// then a small vibrate shake. About 2.25 s; the short version (also used under reduce motion) is
        /// 0.8 s. PowerBeat fires at each beat. Spin stays off afterwards.
        /// </summary>
        public void PowerOn(Action done = null, bool shortVersion = false)
        {
            if (_live == null || Shown == null) { done?.Invoke(); return; }
            if (_powerStart >= 0) FinishPower();
            _powerShort = shortVersion || Tween.ReduceMotion;
            _powerDone = done;
            _powerStart = Time.unscaledTime;
            _beat = 0;
            FaceFront(_powerShort ? 0.3f : 0.45f);
            if (_bootTex == null || _bootKey != _panel.Key)
            {
                if (_bootTex != null) Destroy(_bootTex);
                _bootTex = DeviceScreen.NewTarget(_panel);
                _bootKey = _panel.Key;
            }
            DeviceScreen.Boot(_bootTex, _panel, _company, _brand, 0);
            _live.SetScreenPage(0, 1);
            _live.ScreenGain = Gain(_panel);
            if (!_powerShort) _live.SetScreen(_bootTex);
            _live.SetScreenPower(0, DeviceScreen.OffLevel(_panel.Screen));
            _live.SetBacklight(Color.black, 0);
        }

        /// <summary>Jumps a running Power-on to its end state (Esc or click on the set piece).</summary>
        public void SkipPowerOn()
        {
            if (_powerStart < 0) return;
            FinishPower();
        }

        private void Beat(string name)
        {
            try { PowerBeat?.Invoke(name); }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void FinishPower()
        {
            _powerStart = -1;
            _screenPower = 1;
            ApplyIdleScreen();
            if (_beat < 5) { _beat = 5; Beat("done"); }
            var cb = _powerDone; _powerDone = null;
            cb?.Invoke();
        }

        private Vector3 UpdatePower(float now)
        {
            float t = now - _powerStart;
            float off = DeviceScreen.OffLevel(_panel.Screen);
            var look = DeviceScreen.LookFor(_panel.Screen);
            Color bl = KeyLight(_panel, _company);
            var shake = Vector3.zero;
            if (_powerShort)
            {
                if (t >= 0.15f)
                {
                    if (_beat < 1) { _beat = 1; Beat("glow"); }
                    _live.SetScreenPower(Mathf.Clamp01((t - 0.15f) / 0.25f), off);
                }
                if (t >= 0.4f && _beat < 3)
                {
                    _beat = 3;
                    _live.SetBacklight(bl, BacklightLevel);
                    Beat("chime");
                }
                if (t >= 0.8f) FinishPower();
                return shake;
            }
            // 0.40 glow: mono and grey panels flicker as the backlight strikes; colour panels fade in clean.
            if (t >= 0.4f)
            {
                if (_beat < 1) { _beat = 1; Beat("glow"); }
                float g = Mathf.Clamp01((t - 0.4f) / 0.3f);
                if (look <= DeviceScreen.Look.Grey && t < 0.75f) g *= Mathf.PerlinNoise(t * 37f, 0.3f) > 0.42f ? 1f : 0.25f;
                _live.SetScreenPower(g, off);
            }
            // 0.80 the company mark draws itself stroke by stroke.
            if (t >= 0.8f && t < 1.4f)
            {
                if (_beat < 2) { _beat = 2; Beat("mark"); }
                DeviceScreen.Boot(_bootTex, _panel, _company, _brand, Mathf.Clamp01((t - 0.8f) / 0.5f));
            }
            // 1.20 chime: the keypad backlight ripples key by key, in time with it.
            if (t >= 1.2f && t < 1.95f)
            {
                if (_beat < 3) { _beat = 3; Beat("chime"); }
                _live.Ripple(bl * BacklightLevel, t - 1.2f, 0.07f);
            }
            // 1.95 home screen, steady backlight; 2.00 a 2 px vibrate shake.
            if (t >= 1.95f && _beat < 4)
            {
                _beat = 4;
                ShowHome();
                _live.SetBacklight(bl, BacklightLevel);
                Beat("shake");
            }
            if (t >= 1.95f)
            {
                float k = Mathf.Clamp01(1f - (t - 1.95f) / 0.25f);
                shake = new Vector3(Mathf.Sin(t * 140f), Mathf.Cos(t * 117f) * 0.5f, 0) * (0.012f * k);
            }
            if (t >= 2.25f) FinishPower();
            return shake;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (_live == null) return;
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            SizeToViews(now);

            if (_faceStart >= 0)
            {
                float k = Mathf.Clamp01((now - _faceStart) / _faceDur);
                _yaw = Mathf.Lerp(_faceFrom, _faceTo, 1f - Mathf.Pow(1f - k, 3f));
                if (k >= 1) { _faceStart = -1; _yaw = Mathf.Repeat(_yaw + 180f, 360f) - 180f; }
            }
            else if (Spin && now >= _holdUntil)
                _yaw = Mathf.Repeat(_yaw + dt * 18f + 180f, 360f) - 180f;

            var shake = _powerStart >= 0 ? UpdatePower(now) : Vector3.zero;
            UpdateLeave(now);
            UpdatePose(dt);
            UpdateIdleScreen(now);

            // Gentle idle bob and sway (still under reduce motion).
            float bob = Tween.ReduceMotion ? 0 : Mathf.Sin(now * 1.15f) * 0.02f;
            float sway = Tween.ReduceMotion ? 0 : Mathf.Sin(now * 0.7f + 1.3f) * 0.6f;
            _live.Pivot.localPosition = new Vector3(0, bob, 0) + shake;
            _live.Pivot.localRotation = Quaternion.Euler(Tilt + sway, _yaw, Roll);
            _live.Ground.localRotation = Quaternion.Euler(0, _yaw, 0);

            // X-ray fade (smoothstep over 0.35 s).
            float target = XRay ? 1f : 0f;
            if (!Mathf.Approximately(_xr, target))
            {
                _xr = Mathf.MoveTowards(_xr, target, dt / (Tween.ReduceMotion ? 0.05f : 0.35f));
                _live.SetXRay(_xr * _xr * (3f - 2f * _xr));
            }

            // The camera glides to frame a resized body.
            if (_camDist <= 0.01f) _camDist = _camDistTarget;
            _camDist = Mathf.Lerp(_camDist, _camDistTarget, 1f - Mathf.Exp(-dt * 6f));
            Frame(_cam, Vector3.zero, _camDist, -0.06f * _live.HeightUnits);

            // The device clock shows the game month; refresh when it turns.
            if (now >= _dateCheck && _powerStart < 0 && !_leaving && !_sample && Shown != null)
            {
                _dateCheck = now + 1f;
                string date = DateText();
                // A new game, or a new company name or colour, re-dresses the device (unless a caller chose the colour).
                bool auto = !_explicitCompany && !_tierOverride;
                if (BrandOf(Shown) != _brand || (auto && CompanyColor(Shown) != _company)) Show(Shown, _shown, auto ? CompanyColor(Shown) : _company, _explicitCompany);
                else if (date != _date && (_cam.enabled || !_everViewed)) { _date = date; ApplyIdleScreen(); }   // nobody looking: no redraw
            }
        }

        private void OnDestroy()
        {
            if (Target != null) Target.Release();
            ClearThumbnails();
            if (Current == this) Current = null;
        }

        // ------------------------------------------------------------------ thumbnails (14.4)

        private const int ThumbCap = 96;
        private static readonly Vector3 ThumbOffset = new Vector3(120f, 0, 0);
        private DeviceRig _thumbRig;
        private Camera _thumbCam;
        private readonly Dictionary<string, LinkedListNode<KeyValuePair<string, Texture2D>>> _thumbs = new Dictionary<string, LinkedListNode<KeyValuePair<string, Texture2D>>>();
        private readonly LinkedList<KeyValuePair<string, Texture2D>> _thumbOrder = new LinkedList<KeyValuePair<string, Texture2D>>();

        /// <summary>
        /// A cached still of a design (front three-quarter, screen lit, transparent background) for cards
        /// and lists. Rendered once per look and size on a separate rig and camera, so the live turntable is
        /// untouched; the cache keeps the 96 most recent (older textures are destroyed, so fetch again
        /// rather than holding one for long). Returns null only when the studio is not available.
        /// </summary>
        public Texture2D Thumbnail(Design d, Color shell, int size = 256)
        {
            if (d == null || _live == null) return null;
            size = Mathf.Clamp(size, 32, 1024);
            var company = CompanyColor(d);
            // The clock date is left off thumbnails: it would not read at card size, and leaving it out means
            // a design renders once, not once a game month.
            string date = "";
            shell = RivalShell(d, shell);
            string key = Signature(d, shell, company).ToString("x") + "/" + size + "/" + BrandOf(d);
            LinkedListNode<KeyValuePair<string, Texture2D>> node;
            if (_thumbs.TryGetValue(key, out node))
            {
                if (node.Value.Value != null)
                {
                    _thumbOrder.Remove(node); _thumbOrder.AddFirst(node);
                    return node.Value.Value;
                }
                _thumbOrder.Remove(node); _thumbs.Remove(key);
            }

            Texture2D tex = null;
            try { tex = RenderThumb(d, shell, company, date, size); }
            catch (Exception e) { Debug.LogException(e); }
            if (tex == null) return null;
            node = _thumbOrder.AddFirst(new KeyValuePair<string, Texture2D>(key, tex));
            _thumbs[key] = node;
            while (_thumbOrder.Count > ThumbCap)
            {
                var last = _thumbOrder.Last;
                _thumbOrder.RemoveLast();
                _thumbs.Remove(last.Value.Key);
                if (last.Value.Value != null) Destroy(last.Value.Value);
            }
            return tex;
        }

        private Texture2D RenderThumb(Design d, Color shell, Color company, string date, int size)
        {
            if (_thumbRig == null)
            {
                _thumbRig = new DeviceRig(transform, "ThumbDevice", BodyMaterial, ScreenMaterial, GlassMaterial, StageLayer);
                _thumbRig.Root.localPosition = ThumbOffset;
                _thumbCam = MakeCamera("ThumbCamera", null);
                _thumbCam.enabled = false;
            }
            _thumbRig.SetActive(true);
            var spec = DeviceSpec.From(d);
            var panel = PanelSpec.Of(spec);
            _thumbRig.Build(spec, shell, company, null);
            _thumbRig.SetFold(ThumbFold);
            _thumbRig.ScreenGain = Gain(panel);
            _thumbRig.SetScreen(DeviceScreen.Home(panel, company, BrandOf(d), date));
            _thumbRig.SetScreenPower(1, 1);
            _thumbRig.SetBacklight(KeyLight(panel, company), BacklightLevel);
            _thumbRig.SetXRay(0);
            _thumbRig.Pivot.localPosition = Vector3.zero;
            _thumbRig.Pivot.localRotation = Quaternion.Euler(Tilt, ThreeQuarterYaw, Roll);
            _thumbRig.Ground.localRotation = Quaternion.Euler(0, ThreeQuarterYaw, 0);
            Frame(_thumbCam, ThumbOffset, FitDistance(_thumbRig.HeightUnits, _thumbRig.WidthUnits), -0.06f * _thumbRig.HeightUnits);

            var rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var prevActive = RenderTexture.active;
            Texture2D tex;
            try
            {
                _thumbCam.targetTexture = rt;
                _thumbCam.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Thumb " + d.Name, wrapMode = TextureWrapMode.Clamp, anisoLevel = 2 };
                tex.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                tex.Apply(true);
            }
            finally
            {
                RenderTexture.active = prevActive;
                _thumbCam.targetTexture = null;
                RenderTexture.ReleaseTemporary(rt);
                _thumbRig.SetActive(false);
            }
            return tex;
        }

        /// <summary>Drops every cached thumbnail (for example after the company colour or name changes).</summary>
        public void ClearThumbnails()
        {
            foreach (var n in _thumbOrder) if (n.Value != null) Destroy(n.Value);
            _thumbOrder.Clear();
            _thumbs.Clear();
        }

        // ------------------------------------------------------------------ UI helpers

        /// <summary>A generated wallpaper: a soft gradient with glowing orbs (kept for callers that set one).</summary>
        public static Texture2D Wallpaper(int w, int h, Color a, Color b)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Wallpaper", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (float)x / w, v = (float)y / h;
                    var c = Color.Lerp(b, a, v * 0.8f + u * 0.2f);
                    float o1 = Mathf.Exp(-((u - 0.25f) * (u - 0.25f) + (v - 0.68f) * (v - 0.68f) * 0.45f) * 18f);
                    float o2 = Mathf.Exp(-((u - 0.8f) * (u - 0.8f) + (v - 0.3f) * (v - 0.3f) * 0.45f) * 14f);
                    c += new Color(1f, 0.55f, 0.2f) * o1 * 0.55f + new Color(0.3f, 0.6f, 1f) * o2 * 0.5f;
                    c.a = 1;
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// An element showing the turntable (square, scaled to fit). Every view is tracked: the render texture follows
        /// the largest one on screen (in physical pixels), and the stage camera idles while none is attached.
        /// Show the turntable only through this (a raw Background.FromRenderTexture(Target) would go stale when idle).
        /// </summary>
        public static VisualElement View(RenderTexture rt)
        {
            var e = new VisualElement();
            e.style.backgroundImage = Background.FromRenderTexture(rt);
            e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
            e.RegisterCallback<AttachToPanelEvent>(_ => { Views.Add(e); _everViewed = true; _viewsDirty = true; });
            e.RegisterCallback<DetachFromPanelEvent>(_ => { Views.Remove(e); _viewsDirty = true; });
            e.RegisterCallback<GeometryChangedEvent>(_ => _viewsDirty = true);
            return e;
        }

        // ------------------------------------------------------------------ render texture size (mobile memory, sharpness)

        private const int MinSide = 128;
        /// <summary>Largest texture side: 1024 on phones and tablets, 2048 on desktops (and never above the GPU's limit).</summary>
        private static int MaxSide { get { return Mathf.Min(Application.isMobilePlatform ? 1024 : 2048, Mathf.Max(256, SystemInfo.maxTextureSize)); } }
        /// <summary>MSAA: 4x on handhelds (cheap on tile GPUs, half the memory of 8x), 8x on desktops.</summary>
        private static int Msaa { get { return Application.isMobilePlatform ? 4 : 8; } }

        private static readonly HashSet<VisualElement> Views = new HashSet<VisualElement>();
        private static bool _everViewed, _viewsDirty = true;
        private float _nextSizeCheck, _shrinkSince = -1, _idleSince = -1;
        private float _lastScale;

        /// <summary>The side (px) the largest attached view needs right now, or 0 when no view is on screen.</summary>
        public static int NeededSide()
        {
            float need = 0;
            foreach (var v in Views)
            {
                if (v.panel == null) continue;
                var wb = v.worldBound;
                if (float.IsNaN(wb.width) || wb.width < 2 || wb.height < 2) continue;
                need = Mathf.Max(need, Mathf.Min(wb.width, wb.height));   // contain: the image is the shorter side
            }
            if (need <= 0) return 0;
            float px = need * Mathf.Max(0.1f, Layout.Scale);
            return Mathf.Clamp(Mathf.CeilToInt(px / 64f) * 64, MinSide, MaxSide);
        }

        /// <summary>
        /// Grows the texture at once (after a short settle) when a bigger view appears, shrinks it after 1.5 s when the
        /// big view is gone, and idles the camera when no view has been on screen for a second.
        /// </summary>
        private void SizeToViews(float now)
        {
            if (Target == null || _cam == null) return;
            if (!Mathf.Approximately(_lastScale, Layout.Scale)) { _lastScale = Layout.Scale; _viewsDirty = true; }
            if (!_viewsDirty && now < _nextSizeCheck) return;
            _viewsDirty = false;
            _nextSizeCheck = now + 0.25f;

            int need = NeededSide();
            if (need == 0)
            {
                if (_everViewed)
                {
                    if (_idleSince < 0) _idleSince = now;
                    if (now - _idleSince > 1f && _cam.enabled) _cam.enabled = false;
                }
                _shrinkSince = -1;
                return;
            }
            _idleSince = -1;
            if (!_cam.enabled) _cam.enabled = true;

            int cur = Target.width;
            if (need > cur) { Resize(need); _shrinkSince = -1; }
            else if (need < cur * 0.7f)
            {
                if (_shrinkSince < 0) _shrinkSince = now;
                if (now - _shrinkSince > 1.5f) { Resize(need); _shrinkSince = -1; }
            }
            else _shrinkSince = -1;
        }

        /// <summary>Resizes the same RenderTexture object in place, so every view's background keeps pointing at it.</summary>
        private void Resize(int side)
        {
            if (Target == null || (Target.width == side && Target.height == side)) return;
            var active = RenderTexture.active == Target;
            if (active) RenderTexture.active = null;
            Target.Release();
            Target.width = side; Target.height = side;
            Target.antiAliasing = Msaa;
            Target.Create();
            if (_cam != null) _cam.Render();   // no empty frame in between
            foreach (var v in Views) v.MarkDirtyRepaint();
        }
    }
}
