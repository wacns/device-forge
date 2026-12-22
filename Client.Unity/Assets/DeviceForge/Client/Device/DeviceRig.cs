using System.Collections.Generic;
using DeviceForge.Client.UI;
using DeviceForge.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DeviceForge.Client
{
    /// <summary>
    /// One physical handset built from a Design (§14.4): body, screen window, keypad, earpiece, antenna,
    /// side buttons, ports, back details and the x-ray board. Game objects are pooled and meshes are
    /// cached by their parameters, so a rebuild on every bench edit only re-points renderers.
    /// The live turntable and the thumbnail studio each own one.
    /// </summary>
    public sealed partial class DeviceRig
    {
        /// <summary>Millimetres to scene units (a 115 mm phone is about 3.2 units tall).</summary>
        public const float S = 1f / 36f;

        private enum Group { Shell, Keys, Fixed, Detail, XRay, Screen }

        private sealed class Slot
        {
            public GameObject Go;
            public MeshFilter Mf;
            public MeshRenderer Mr;
            public Group Group;
            public Material Opaque;
            public int KeyOrder;
            public Vector3 Base;     // where Build put it (the keypad-leaves move starts there)
        }

        public readonly Transform Root, Pivot, Ground;
        public DeviceLayout Layout { get; private set; }
        /// <summary>What was built last (null before the first Build).</summary>
        public DeviceSpec Spec { get; private set; }
        public float HeightUnits { get; private set; }
        public float WidthUnits { get; private set; }

        private readonly int _layer;
        private readonly List<Slot> _slots = new List<Slot>();
        private int _used;
        private readonly Material _body, _keys, _glass, _screen, _logo, _clearShell, _clearKeys, _cover, _shadow, _board, _boardClear;
        private readonly Dictionary<int, Material> _blockMats = new Dictionary<int, Material>();
        private readonly MeshRenderer _groundMr;
        private MaterialPropertyBlock _mpb;
        private float _xray = -1f;
        private Color _shell = Color.grey;

        public DeviceRig(Transform parent, string name, Material body, Material screen, Material glass, int layer)
        {
            _layer = layer;
            Root = new GameObject(name).transform;
            Root.SetParent(parent, false);
            Pivot = new GameObject("Pivot").transform;
            Pivot.SetParent(Root, false);
            _halfA = new GameObject("HalfA").transform;
            _halfA.SetParent(Pivot, false);
            _halfB = new GameObject("HalfB").transform;
            _halfB.SetParent(Pivot, false);
            _at = _halfA;
            Ground = new GameObject("Ground").transform;
            Ground.SetParent(Root, false);

            _body = DeviceLook.Instance(body, "DeviceBodyLive");
            _glass = DeviceLook.Instance(glass, "DeviceGlassLive");
            _glass.SetColor("_BaseColor", new Color(0.012f, 0.013f, 0.016f));
            _glass.SetFloat("_Metallic", 0.05f);
            _glass.SetFloat("_Smoothness", 0.92f);
            _screen = DeviceLook.Instance(screen, "DeviceScreenLive");
            _logo = DeviceLook.Instance(screen, "DeviceLogo");
            _logo.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _keys = DeviceLook.Keys(body);
            _clearShell = DeviceLook.Clear(body, "DeviceShellXRay");
            _clearKeys = DeviceLook.Clear(body, "DeviceKeysXRay");
            _cover = DeviceLook.Clear(body, "DeviceCoverGlass");
            _cover.SetColor("_BaseColor", new Color(0.02f, 0.025f, 0.03f, 0.06f));
            _cover.SetFloat("_Metallic", 0f);
            _cover.SetFloat("_Smoothness", 0.96f);
            _shadow = DeviceLook.Shadow(screen);
            _board = DeviceLook.Instance(body, "DeviceBoard");
            _board.SetColor("_BaseColor", Theme.BoardGreen);
            _board.SetFloat("_Metallic", 0f);
            _board.SetFloat("_Smoothness", 0.5f);
            // The substrate is see-through in x-ray, so the parts read from behind as the turntable spins.
            _boardClear = DeviceLook.Clear(body, "DeviceBoardXRay");
            _boardClear.SetColor("_BaseColor", new Color(Theme.BoardGreen.r, Theme.BoardGreen.g, Theme.BoardGreen.b, 0.4f));
            _boardClear.SetFloat("_Metallic", 0f);
            _boardClear.SetFloat("_Smoothness", 0.55f);

            var g = new GameObject("ContactShadow");
            g.transform.SetParent(Ground, false);
            g.AddComponent<MeshFilter>().sharedMesh = DeviceMesh.Cached("ground", () => DeviceMesh.Ground(1, 1));
            _groundMr = g.AddComponent<MeshRenderer>();
            _groundMr.sharedMaterial = _shadow;
            _groundMr.shadowCastingMode = ShadowCastingMode.Off;
            _groundMr.receiveShadows = false;
            MakeSlabMaterials(body, screen);
            SetLayer(Root, _layer);
        }

        /// <summary>The x-ray colour of each board part (amber chip, teal radio...), matching its line or what it is.</summary>
        public static Color PartColor(int kind)
        {
            switch (kind)
            {
                case (int)PartKind.Soc: return Theme.Amber;
                case (int)PartKind.Radio: return Theme.Teal;
                case (int)PartKind.Audio: return Theme.Violet;
                case (int)PartKind.Vibration: return Theme.Lime;
                case (int)PartKind.IrPort: return Theme.Warn;
                case DeviceSpec.KMemory: return Color.Lerp(Theme.Amber, Theme.Red, 0.45f);
                case DeviceSpec.KStorage: return Color.Lerp(Theme.Amber, Theme.Lime, 0.5f);
                case DeviceSpec.KCamera: return Theme.Red;
                case DeviceSpec.KFrontCamera:
                case DeviceSpec.KFaceKey: return Color.Lerp(Theme.Red, Color.white, 0.35f);
                case DeviceSpec.KLoudSpeaker:
                case DeviceSpec.KBigSound:
                case DeviceSpec.KMusic: return Color.Lerp(Theme.Violet, Color.white, 0.25f);
                case DeviceSpec.KWayFinder:
                case DeviceSpec.KTapPay:
                case DeviceSpec.KSkyText: return Color.Lerp(Theme.Teal, Color.white, 0.35f);
                case DeviceSpec.KAirCharge:
                case DeviceSpec.KMagnetBack: return Theme.Copper;
                default: return Theme.TextDim;
            }
        }

        public static Color BatteryColor { get { return Theme.Blue; } }

        // ------------------------------------------------------------------ build

        private Vector3 P(float xMm, float yMm, float zMm)
        {
            return new Vector3((xMm - Layout.W * 0.5f) * S, (Layout.H * 0.5f - yMm) * S, zMm * S);
        }

        private Slot Put(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Group group, int keyOrder = -1)
        {
            Slot s;
            if (_used < _slots.Count) s = _slots[_used];
            else
            {
                s = new Slot { Go = new GameObject("Part") };
                s.Go.layer = _layer;
                s.Go.transform.SetParent(_at, false);
                s.Mf = s.Go.AddComponent<MeshFilter>();
                s.Mr = s.Go.AddComponent<MeshRenderer>();
                s.Mr.shadowCastingMode = ShadowCastingMode.Off;
                s.Mr.receiveShadows = false;
                s.Mr.lightProbeUsage = LightProbeUsage.Off;
                s.Mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                _slots.Add(s);
            }
            _used++;
            s.Go.SetActive(true);
            if (s.Go.transform.parent != _at) s.Go.transform.SetParent(_at, false);
            s.Base = pos;
            s.Go.transform.localPosition = pos;
            s.Go.transform.localRotation = rot;
            s.Go.transform.localScale = Vector3.one;
            s.Mf.sharedMesh = mesh;
            s.Mr.sharedMaterial = mat;
            s.Mr.SetPropertyBlock(null);
            s.Group = group;
            s.Opaque = mat;
            s.KeyOrder = keyOrder;
            return s;
        }

        private static string Key(string kind, params float[] v)
        {
            var sb = new System.Text.StringBuilder(kind);
            foreach (var f in v) { sb.Append('_'); sb.Append(DeviceMesh.K(f)); }
            return sb.ToString();
        }

        private static Mesh SlabMm(float w, float h, float d, float r, float b, int cs = 6, int bs = 3)
        {
            return DeviceMesh.Cached(Key("slab" + cs + "." + bs, w, h, d, r, b), () => DeviceMesh.Slab(w * S, h * S, d * S, r * S, b * S, cs, bs));
        }

        /// <summary>A rubber part with no legend (antenna, side keys): UVs in the atlas's blank cell.</summary>
        private static Mesh RubberMm(float w, float h, float d, float r)
        {
            return DeviceMesh.Cached(Key("rubber", w, h, d, r), () => DeviceMesh.KeyCap(w * S, h * S, d * S, r * S, DeviceLook.LegendCell(KeyLegend.Blank)));
        }

        private static Mesh PlateMm(float w, float h, float r)
        {
            return DeviceMesh.Cached(Key("plate", w, h, r), () => DeviceMesh.Plate(w * S, h * S, r * S, 8));
        }

        /// <summary>
        /// Rebuilds the handset from a design. br is the bench evaluation (board grid and battery
        /// rectangle) for the x-ray; null skips the board.
        /// </summary>
        public void Build(DeviceSpec d, Color shell, Color company, BenchResult br)
        {
            Spec = d;
            Layout = DeviceLayout.From(d);
            var L = Layout;
            _shell = shell;
            _used = 0;
            _at = _halfA;
            Pivot.localScale = Vector3.one;
            _leaveGlass = null;
            _logo.SetColor("_BaseColor", company);
            if (L.Slab) BuildSlab(d, shell, company);
            else BuildKeypad(d);
            BuildBoard(d, br);
            _at = _halfA;
            for (int i = _used; i < _slots.Count; i++) _slots[i].Go.SetActive(false);

            // Materials and the contact shadow.
            _xrayTint = L.Slab ? DeviceLook.FrameTint(d.Body, shell) : shell;
            DeviceLook.Shell(_body, shell);
            DeviceLook.Shell(_clearShell, _xrayTint, 1f);
            DeviceLook.KeyMaterial(_keys, shell);
            DeviceLook.KeyMaterial(_clearKeys, shell);
            bool metalKeys = d.LateKeypad;
            _keys.SetFloat("_Metallic", metalKeys ? 0.15f : 0f);
            _keys.SetFloat("_Smoothness", metalKeys ? 0.62f : 0.42f);
            HeightUnits = (L.H + 7f) * S;
            WidthUnits = L.W * S;
            _fold = -1; _slide = -1;
            SetFold(0); SetSlide(0);
            float x = _xray; _xray = -1f;
            SetXRay(Mathf.Max(0, x));
        }

        /// <summary>The 2000 to 2006 handset: shell, window, keypad, antenna, side keys, back.</summary>
        private void BuildKeypad(DeviceSpec d)
        {
            var L = Layout;
            float halfT = L.T * 0.5f;
            var front = Quaternion.identity;
            bool late = d.LateKeypad;

            // Body: rounded slab with a soft bevel on both faces. A slider is a lid over a tray (the tray carries the board).
            if (!L.Slider)
                Put(DeviceMesh.Cached(Key("body", L.W, L.H, L.T, L.Radius, L.Bevel), () => DeviceMesh.Slab(L.W * S, L.H * S, L.T * S, L.Radius * S, L.Bevel * S, 14, 7)),
                    _body, Vector3.zero, front, Group.Shell);
            else
            {
                float lid = L.T * 0.4f, tray = L.T - lid, bev = Mathf.Min(L.Bevel, lid * 0.42f);
                Put(DeviceMesh.Cached(Key("body", L.W, L.H, lid, L.Radius, bev), () => DeviceMesh.Slab(L.W * S, L.H * S, lid * S, L.Radius * S, bev * S, 14, 7)),
                    _body, new Vector3(0, 0, (-halfT + lid * 0.5f) * S), front, Group.Shell);
                _at = _halfB;
                Put(DeviceMesh.Cached(Key("body", L.W, L.H, tray, L.Radius, bev), () => DeviceMesh.Slab(L.W * S, L.H * S, tray * S, L.Radius * S, bev * S, 14, 7)),
                    _body, new Vector3(0, 0, (halfT - tray * 0.5f) * S), front, Group.Shell);
                BuildTrayKeys(-halfT + lid);
                _at = _halfA;
            }

            // Screen window: black glass surround, the lit panel, a chrome-ish trim and a clear cover catching the light.
            var gl = L.Glass; var sc = L.Screen;
            float gr = Mathf.Min(3f, gl.width * 0.12f);
            Put(PlateMm(gl.width, gl.height, gr), _glass, P(gl.center.x, gl.center.y, -halfT - 0.06f), front, Group.Fixed);
            Put(PlateMm(sc.width, sc.height, 0.6f), _screen, P(sc.center.x, sc.center.y, -halfT - 0.12f), front, Group.Screen);
            Put(DeviceMesh.Cached(Key("ring", gl.width + 0.9f, gl.height + 0.9f, gr + 0.45f, 0.5f), () => DeviceMesh.Ring((gl.width + 0.9f) * S, (gl.height + 0.9f) * S, (gr + 0.45f) * S, 0.5f * S)),
                _body, P(gl.center.x, gl.center.y, -halfT - 0.07f), front, Group.Shell);
            Put(PlateMm(gl.width, gl.height, gr), _cover, P(gl.center.x, gl.center.y, -halfT - 0.2f), front, Group.Fixed);

            // Earpiece slot and the company mark.
            var ep = L.Earpiece;
            Put(PlateMm(ep.width, ep.height, ep.height * 0.5f), _glass, P(ep.center.x, ep.center.y, -halfT - 0.05f), front, Group.Fixed);
            Put(PlateMm(L.LogoD, L.LogoD, L.LogoD * 0.5f), _logo, P(L.Logo.x, L.Logo.y, -halfT - 0.06f), front, Group.Fixed);

            // Keypad.
            foreach (var k in L.Keys)
            {
                float r = k.Round ? Mathf.Min(k.R.width, k.R.height) * 0.5f : Mathf.Min(k.R.width, k.R.height) * 0.38f;
                var cell = DeviceLook.LegendCell(k.Legend);
                var mesh = DeviceMesh.Cached(Key("key" + (int)k.Legend, k.R.width, k.R.height, k.Depth, r), () => DeviceMesh.KeyCap(k.R.width * S, k.R.height * S, k.Depth * S, r * S, cell));
                Put(mesh, _keys, P(k.R.center.x, k.R.center.y, -halfT - k.Depth * 0.5f + 0.3f), front, Group.Keys, k.Order);
            }

            // Stub antenna over the radio, power key on top, volume rocker on the left, port on the bottom.
            float sideZ = L.Slider ? -halfT + L.T * 0.2f : 0f;      // on a slider the keys sit on the lid, the rest on the tray
            if (L.Slider) _at = _halfB;
            if (!late) Put(RubberMm(6.6f, 6.6f, 9f, 3.3f), _keys, P(L.AntennaX, -3f, halfT * 0.1f), Quaternion.Euler(-90, 0, 0), Group.Keys);
            _at = _halfA;
            float pwX = L.AntennaX > L.W * 0.5f ? L.W * 0.3f : L.W * 0.7f;
            Put(RubberMm(7.5f, 3.2f, 1.8f, 0.9f), _keys, P(pwX, -0.3f, sideZ), Quaternion.Euler(-90, 0, 0), Group.Keys);
            Put(RubberMm(1.8f, 12f, 3.4f, 0.9f), _keys, P(-0.3f, Mathf.Max(L.Glass.y + 4f, 18f), sideZ), front, Group.Keys);
            if (L.Slider) _at = _halfB;
            Put(PlateMm(9f, 1.6f, 0.8f), _glass, P(L.W * 0.5f, L.H + 0.04f, L.Slider ? halfT - L.T * 0.3f : 0f), Quaternion.Euler(-90, 0, 0), Group.Detail);
            Put(PlateMm(1.2f, 1.2f, 0.6f), _glass, P(L.W * 0.5f + 8f, L.H + 0.04f, L.Slider ? halfT - L.T * 0.3f : 0f), Quaternion.Euler(-90, 0, 0), Group.Detail);

            if (d.Has(DeviceSpec.KTorch)) TopLight(L.AntennaX > L.W * 0.5f ? L.W * 0.5f - 5f : L.W * 0.5f + 5f);
            if (d.Has(DeviceSpec.KCardSlot)) Put(PlateMm(L.T * 0.1f + 0.5f, 13f, 0.5f), _glass, P(L.W + 0.04f, L.H * 0.55f, halfT * 0.25f), Quaternion.Euler(0, -90, 0), Group.Detail);

            // Back: battery door seam and a small speaker grille.
            if (L.Slider) _at = _halfB;
            var back = Quaternion.Euler(0, 180, 0);
            float dw = L.W - L.Bevel * 2 - 5f, dTop = L.H * 0.4f, dBot = L.H - L.Bevel - 3.5f;
            if (dw > 6 && dBot - dTop > 6)
                Put(DeviceMesh.Cached(Key("door", dw, dBot - dTop), () => DeviceMesh.Ring(dw * S, (dBot - dTop) * S, 3f * S, 0.32f * S)),
                    _glass, P(L.W * 0.5f, (dTop + dBot) * 0.5f, halfT + 0.04f), back, Group.Detail);
            var cam = CameraRect(d);
            int rows = d.Has(DeviceSpec.KLoudSpeaker) || d.Has(DeviceSpec.KBigSound) ? 4 : 2;
            for (int gy = 0; gy < rows; gy++)
                for (int gx = 0; gx < 4; gx++)
                    if (!cam.Overlaps(new Rect(L.W * 0.5f - 4f, L.Bevel + 5f, 8f, rows * 2.2f + 1f))) Put(PlateMm(1.1f, 1.1f, 0.55f), _glass, P(L.W * 0.5f - 3.3f + gx * 2.2f, L.Bevel + 6f + gy * 2.2f, halfT + 0.04f), back, Group.Detail);

            BuildCamera(d, cam);
            _at = _halfA;
        }

        /// <summary>X-ray board (§5): the actual layout as coloured blocks inside the shell. A fold splits it at the hinge.</summary>
        private void BuildBoard(DeviceSpec d, BenchResult br)
        {
            var L = Layout;
            float halfT = L.T * 0.5f;
            var front = Quaternion.identity;
            if (L.Slider) _at = _halfB;
            if (br != null && br.Cols > 0 && br.Rows > 0)
            {
                float cell = d.Cell, bx = (L.W - br.Cols * cell) * 0.5f;
                float boardZ = halfT - (L.Slab ? 1.5f : 2.4f), thick = L.Slab ? 0.6f : 0.9f;
                float max = L.Slab ? Mathf.Max(1.2f, L.T - 3.2f) : 99f;     // nothing stands taller than the body allows
                float bw = br.Cols * cell, bh = br.Rows * cell;
                int hinge = L.Fold ? (d.HingeRow >= 0 ? d.HingeRow : br.Rows / 2) : -1;
                for (int half = 0; half < (hinge > 0 ? 2 : 1); half++)
                {
                    float y0 = half == 0 ? 0 : (hinge + 1) * cell, y1 = hinge > 0 && half == 0 ? hinge * cell : bh;
                    if (y1 - y0 < 1) continue;
                    if (L.Fold) _at = half == 0 ? _halfA : _halfB;
                    Put(SlabMm(bw, y1 - y0, thick, 1f, 0.25f, 3, 1), _boardClear, P(bx + bw * 0.5f, L.BoardY + (y0 + y1) * 0.5f, boardZ), front, Group.XRay);
                }
                for (int i = 0; i < d.Parts.Count; i++)
                {
                    var p = d.Parts[i];
                    float ph = Mathf.Min(max, PartHeight(p.Kind));
                    float w = p.W * cell - 1f, h = p.H * cell - 1f;
                    if (w <= 0 || h <= 0) continue;
                    if (L.Fold) _at = hinge > 0 && p.Y > hinge ? _halfB : _halfA;
                    Put(SlabMm(w, h, ph, 0.9f, 0.4f, 3, 1), BlockMat(p.Kind, PartColor(p.Kind)),
                        P(bx + (p.X + p.W * 0.5f) * cell, L.BoardY + (p.Y + p.H * 0.5f) * cell, boardZ - thick * 0.5f - ph * 0.5f), front, Group.XRay);
                }
                float depth = L.Slab ? Mathf.Max(1.6f, Mathf.Min(max, L.T - 3.5f)) : Mathf.Max(2f, L.T - 5f - 0.6f);
                // The battery comes from the grid, so a fold shows one in each half.
                for (int half = 0; half < (hinge > 0 ? 2 : 1); half++)
                {
                    int r0 = half == 0 ? 0 : hinge + 1, r1 = hinge > 0 && half == 0 ? hinge : br.Rows;
                    int x0 = 99, x1 = -1, y0 = 99, y1 = -1;
                    for (int y = r0; y < r1; y++)
                        for (int x = 0; x < br.Cols; x++)
                        {
                            int at = y * br.Cols + x;
                            if (br.Grid == null || at >= br.Grid.Length || br.Grid[at] != -2) continue;
                            x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                        }
                    if (x1 < 0) continue;
                    if (L.Fold) _at = half == 0 ? _halfA : _halfB;
                    float w = (x1 - x0 + 1) * cell - 1f, h = (y1 - y0 + 1) * cell - 1f;
                    Put(SlabMm(w, h, depth, 1.6f, Mathf.Min(0.8f, depth * 0.4f), 4, 2), BlockMat(-2, BatteryColor),
                        P(bx + (x0 + x1 + 1) * 0.5f * cell, L.BoardY + (y0 + y1 + 1) * 0.5f * cell, boardZ - thick * 0.5f - depth * 0.5f), front, Group.XRay);
                }
                BuildSignatures(d);
            }
            _at = _halfA;
        }

        private static float PartHeight(int kind)
        {
            switch ((PartKind)kind)
            {
                case PartKind.Soc: return 1.8f;
                case PartKind.Radio: return 2.8f;
                case PartKind.Audio: return 3.6f;
                case PartKind.Vibration: return 3f;
                case (PartKind)DeviceSpec.KCamera: return 4f;
                case (PartKind)DeviceSpec.KMemory:
                case (PartKind)DeviceSpec.KStorage: return 1.4f;
                default: return 2.2f;
            }
        }

        private Material BlockMat(int kind, Color c)
        {
            Material m;
            if (_blockMats.TryGetValue(kind, out m)) return m;
            m = DeviceLook.Instance(_board, "XRay" + kind);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.55f);
            _blockMats[kind] = m;
            return m;
        }

        // ------------------------------------------------------------------ live state

        public void SetScreen(Texture tex) { _screen.SetTexture("_BaseMap", tex); }

        /// <summary>Panel brightness: 0 = backlight off (mono LCDs stay faintly legible), 1 = lit.</summary>
        public void SetScreenPower(float power, float offLevel)
        {
            float v = Mathf.Lerp(offLevel, 1f, Mathf.Clamp01(power)) * ScreenGain;
            _screen.SetColor("_BaseColor", new Color(v, v, v, 1));
        }

        /// <summary>Keypad backlight glow through the rubber (colour, 0..1).</summary>
        public void SetBacklight(Color c, float level)
        {
            _keys.SetColor(DeviceLook.EmissionColor, c * (0.9f * Mathf.Clamp01(level)));
            ClearRipple();
        }

        /// <summary>Key-by-key ripple for Power-on: keys light in order, front value t seconds into the ripple.</summary>
        public void Ripple(Color c, float t, float stepSeconds)
        {
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _keys.SetColor(DeviceLook.EmissionColor, Color.black);
            for (int i = 0; i < _used; i++)
            {
                var s = _slots[i];
                if (s.KeyOrder < 0 || s.Mr.sharedMaterial != _keys) continue;
                float k = Mathf.Clamp01((t - s.KeyOrder * stepSeconds) / 0.14f);
                float flash = k < 1 ? k * 1.4f : 1f;
                _mpb.Clear();
                _mpb.SetColor(DeviceLook.EmissionColor, c * (0.9f * flash));
                s.Mr.SetPropertyBlock(_mpb);
            }
        }

        private void ClearRipple()
        {
            for (int i = 0; i < _used; i++) if (_slots[i].KeyOrder >= 0) _slots[i].Mr.SetPropertyBlock(null);
        }

        /// <summary>X-ray amount 0..1: the shell and keys fade to about 15% and the board blocks appear.</summary>
        public void SetXRay(float k)
        {
            k = Mathf.Clamp01(k);
            if (Mathf.Abs(k - _xray) < 0.0005f) return;
            _xray = k;
            bool on = k > 0.001f;
            float shellA = Mathf.Lerp(1f, 0.15f, k), keyA = Mathf.Lerp(1f, 0.2f, k);
            DeviceLook.Shell(_clearShell, _xrayTint, shellA);
            DeviceLook.KeyMaterial(_clearKeys, _shell, keyA);
            float pop = Mathf.SmoothStep(0.7f, 1f, k);
            for (int i = 0; i < _used; i++)
            {
                var s = _slots[i];
                switch (s.Group)
                {
                    case Group.Shell: s.Mr.sharedMaterial = on ? _clearShell : s.Opaque; break;
                    case Group.Keys: s.Mr.sharedMaterial = on ? _clearKeys : s.Opaque; break;
                    // The window, screen, earpiece, mark and back details would hide the board: they go too.
                    case Group.Detail:
                    case Group.Fixed:
                    case Group.Screen: s.Go.SetActive(k < 0.3f); break;
                    case Group.XRay:
                        s.Go.SetActive(on);
                        s.Go.transform.localScale = new Vector3(pop, pop, pop);
                        break;
                }
            }
        }

        public void SetActive(bool on) { Root.gameObject.SetActive(on); }

        /// <summary>World-space corners of the lit screen panel (top-left, top-right, bottom-right, bottom-left).</summary>
        public Vector3[] ScreenCorners()
        {
            var sc = Layout.Screen;
            float z = -Layout.T * 0.5f - 0.12f;
            var low = Layout.Fold ? _halfB : _halfA;
            return new[]
            {
                _halfA.TransformPoint(P(sc.xMin, sc.yMin, z)), _halfA.TransformPoint(P(sc.xMax, sc.yMin, z)),
                low.TransformPoint(P(sc.xMax, sc.yMax, z)), low.TransformPoint(P(sc.xMin, sc.yMax, z)),
            };
        }

        /// <summary>World-space middle of the power key: on the top edge of a keypad phone, on the right side of a slab.</summary>
        public Vector3 PowerKey
        {
            get
            {
                if (Layout.Slab) return _halfA.TransformPoint(P(Layout.W + 0.3f, Layout.PowerY, 0));
                return _halfA.TransformPoint(P(Layout.AntennaX > Layout.W * 0.5f ? Layout.W * 0.3f : Layout.W * 0.7f, -0.6f, Layout.Slider ? -Layout.T * 0.3f : 0));
            }
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }
    }
}
