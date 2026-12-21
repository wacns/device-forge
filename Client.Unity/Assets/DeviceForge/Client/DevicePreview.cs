using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

namespace DeviceForge.Client
{
    /// <summary>
    /// An off-screen studio that renders a procedural device into a RenderTexture, shown in the UI as
    /// an element's background. The stage lives on its own layer far from everything else.
    /// </summary>
    public sealed class DevicePreview : MonoBehaviour
    {
        public const int StageLayer = 31;

        public Material BodyMaterial;
        public Material ScreenMaterial;
        public Material GlassMaterial;
        public RenderTexture Target { get; private set; }

        private Transform _device;
        private Camera _cam;
        private float _yaw = -28f;
        public bool Spin = true;

        public static DevicePreview Current { get; private set; }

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

        private void Build(int width, int height)
        {
            Target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8, name = "DevicePreviewRT" };
            Target.Create();

            var camGo = new GameObject("StageCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0, 0.15f, -7.2f);
            camGo.transform.localRotation = Quaternion.Euler(1f, 0, 0);
            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.cullingMask = 1 << StageLayer;
            _cam.fieldOfView = 30f;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 50f;
            _cam.targetTexture = Target;
            _cam.allowHDR = false;

            AddLight("Key", new Vector3(35, -35, 0), 1.25f, new Color(1f, 0.96f, 0.9f));
            AddLight("Rim", new Vector3(15, 160, 0), 0.8f, new Color(0.55f, 0.75f, 1f));
            AddLight("Fill", new Vector3(-10, 60, 0), 0.45f, new Color(1f, 0.8f, 0.6f));

            _device = new GameObject("Device").transform;
            _device.SetParent(transform, false);
            BuildPhone(_device);
            SetLayer(transform, StageLayer);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.45f, 0.52f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.22f, 0.25f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.08f, 0.1f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = StudioCubemap();
            RenderSettings.reflectionIntensity = 0.8f;
        }

        private void AddLight(string name, Vector3 euler, float intensity, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.intensity = intensity;
            l.color = color;
            l.cullingMask = 1 << StageLayer;
            l.shadows = LightShadows.None;
        }

        private void BuildPhone(Transform root)
        {
            float w = 1.5f, h = 3.15f, d = 0.16f, r = 0.24f;
            Part(root, "Body", DeviceMesh.Slab(w, h, d, r, 0.055f), BodyMaterial, Vector3.zero);
            // Display: black glass border then the lit panel slightly in front.
            Part(root, "Glass", DeviceMesh.Plate(w - 0.06f, h - 0.06f, r - 0.03f), GlassMaterial, new Vector3(0, 0, -d * 0.5f - 0.002f));
            Part(root, "Screen", DeviceMesh.Plate(w - 0.14f, h - 0.14f, r - 0.07f), ScreenMaterial, new Vector3(0, 0, -d * 0.5f - 0.004f));
            // Camera island on the back.
            var island = Part(root, "CameraIsland", DeviceMesh.Slab(0.62f, 0.62f, 0.05f, 0.16f, 0.018f), GlassMaterial, new Vector3(-0.38f, 1.12f, d * 0.5f + 0.02f));
            for (int i = 0; i < 3; i++)
            {
                var pos = new Vector3(i == 2 ? 0.13f : -0.12f, i == 1 ? -0.13f : 0.13f, 0.03f);
                if (i == 2) pos.y = 0f;
                Part(island, "Lens" + i, DeviceMesh.Lens(0.1f, 0.05f), BodyMaterial, pos);
            }
            // Side buttons.
            Part(root, "Power", DeviceMesh.Slab(0.03f, 0.36f, 0.06f, 0.015f, 0.01f), BodyMaterial, new Vector3(w * 0.5f + 0.01f, 0.55f, 0));
            Part(root, "Vol", DeviceMesh.Slab(0.03f, 0.5f, 0.06f, 0.015f, 0.01f), BodyMaterial, new Vector3(-w * 0.5f - 0.01f, 0.75f, 0));
        }

        private static Transform Part(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        private static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayer(t.GetChild(i), layer);
        }

        /// <summary>A soft studio environment for reflections: bright softboxes above and to the sides, dark floor.</summary>
        private static Cubemap StudioCubemap()
        {
            const int size = 64;
            var cube = new Cubemap(size, TextureFormat.RGBA32, false) { name = "StudioEnv" };
            var faces = new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ };
            var px = new Color[size * size];
            foreach (var f in faces)
            {
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector3 dir = FaceDir(f, (x + 0.5f) / size * 2 - 1, (y + 0.5f) / size * 2 - 1).normalized;
                    float up = dir.y * 0.5f + 0.5f;
                    var c = Color.Lerp(new Color(0.03f, 0.035f, 0.045f), new Color(0.16f, 0.17f, 0.2f), Mathf.SmoothStep(0, 1, up));
                    // softbox strips
                    float strip = Mathf.SmoothStep(0.9f, 0.97f, Mathf.Abs(Vector3.Dot(dir, new Vector3(0.75f, 0.25f, -0.6f).normalized)));
                    float top = Mathf.SmoothStep(0.85f, 0.95f, dir.y);
                    c += new Color(1f, 0.95f, 0.88f) * (strip * 0.55f + top * 0.35f);
                    px[y * size + x] = c;
                }
                cube.SetPixels(px, f);
            }
            cube.Apply();
            return cube;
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

        public void SetYaw(float yaw) { _yaw = yaw; }

        /// <summary>
        /// Rebuilds the device on the turntable from a design: body W x H x T (mm), screen size from the
        /// diagonal, shell colour index (Theme.Shells), the display tier (screen look) and the input kind.
        /// Cheap enough to call on every bench edit. (The rendering pass refines the look.)
        /// </summary>
        public void ShowDesign(DeviceForge.Core.Design d, Color shell)
        {
            if (_device == null || d == null) return;
            for (int i = _device.childCount - 1; i >= 0; i--) Destroy(_device.GetChild(i).gameObject);
            if (BodyMaterial != null) BodyMaterial.SetColor("_BaseColor", shell);
            float s = 1f / 36f;   // mm to scene units: a 115 mm phone is ~3.2 units tall
            float w = (float)d.W * s, h = (float)d.H * s, t = (float)d.T * s;
            float r = Mathf.Min(w, h) * 0.16f;
            Part(_device, "Body", DeviceMesh.Slab(w, h, t, r, t * 0.3f), BodyMaterial, Vector3.zero);
            double diag = d.Diagonal * 25.4;
            float sw = (float)(diag * 0.6) * s, sh = (float)(diag * 0.8) * s;
            float zone = (float)DeviceForge.Core.Defs.InputZoneMm[Mathf.Clamp(d.Input, 0, 2)] * s;
            float sy = h * 0.5f - 0.12f - sh * 0.5f - (h - zone - sh) * 0.08f;
            Part(_device, "Glass", DeviceMesh.Plate(sw + 0.08f, sh + 0.08f, 0.04f), GlassMaterial, new Vector3(0, sy, -t * 0.5f - 0.002f));
            Part(_device, "Screen", DeviceMesh.Plate(sw, sh, 0.02f), ScreenMaterial, new Vector3(0, sy, -t * 0.5f - 0.004f));
            SetLayer(_device, StageLayer);
        }

        public bool Spinning { get { return Spin; } set { Spin = value; } }

        /// <summary>X-ray view (§5): fades the shell to 15% and shows the board layout inside. Set by the Bench.</summary>
        public bool XRay;

        /// <summary>
        /// A cached still of a design for cards and lists (front three-quarter view), or null when not available.
        /// Implemented by the device rendering pass; callers must handle null.
        /// </summary>
        public Texture2D Thumbnail(DeviceForge.Core.Design d, Color shell, int size = 256) { return null; }

        private void Update()
        {
            if (Spin) _yaw += Time.unscaledDeltaTime * 18f;
            if (_device != null) _device.localRotation = Quaternion.Euler(8f, _yaw, -4f);
        }

        private void OnDestroy()
        {
            if (Target != null) Target.Release();
        }

        /// <summary>A generated wallpaper for the lit screen: a soft gradient with glowing orbs and a clock.</summary>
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

        public static VisualElement View(RenderTexture rt)
        {
            var e = new VisualElement();
            e.style.backgroundImage = Background.FromRenderTexture(rt);
            return e;
        }
    }
}
