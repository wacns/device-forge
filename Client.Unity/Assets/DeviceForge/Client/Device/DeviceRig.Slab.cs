using System;
using System.Collections.Generic;
using DeviceForge.Core;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// The parts of the rig that came with 0.3.0 (docs/DEPTH.md §10): glass slabs and the fold, cameras on
    /// the back, the sliding keypad, the makers' signatures, and the moves (fold, slide, keypad leaves).
    /// Moves only touch transforms, never meshes. Materials change colour, metal, gloss and base texture
    /// only, so the player build needs no shader variant beyond the ones it already ships.
    /// </summary>
    public sealed partial class DeviceRig
    {
        /// <summary>Gives the picture of a person (GameState id) for the names signed inside the back. Set once by the app.</summary>
        public static Func<int, Texture2D> PortraitOf;

        private Transform _halfA, _halfB, _at;      // A: the whole phone, the lid or the upper half; B: the tray or the lower half
        private Material _frame, _back, _chrome, _iris, _light, _dim, _picture;
        private readonly List<Material> _signMats = new List<Material>();
        private Color _xrayTint = Color.grey;
        private float _fold = -1, _slide = -1;
        private Slot _leaveGlass;
        private DeviceLayout _leaveTo;

        private void MakeSlabMaterials(Material body, Material unlit)
        {
            _frame = DeviceLook.Instance(body, "DeviceFrame");
            _back = DeviceLook.Instance(body, "DeviceBack");
            _chrome = DeviceLook.Instance(body, "DeviceChrome");
            DeviceLook.Plain(_chrome, new Color(0.78f, 0.79f, 0.82f), 0.7f, 0.74f);
            _iris = DeviceLook.Instance(body, "DeviceIris");
            DeviceLook.Plain(_iris, new Color(0.05f, 0.07f, 0.20f), 0.35f, 0.94f);
            _light = DeviceLook.Instance(unlit, "DeviceLight");
            _light.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _light.SetColor("_BaseColor", new Color(1f, 0.95f, 0.80f));
            _dim = DeviceLook.Instance(unlit, "DeviceDim");
            _dim.SetTexture("_BaseMap", Texture2D.whiteTexture);
            _dim.SetColor("_BaseColor", new Color(0.10f, 0.12f, 0.20f));
            _picture = DeviceLook.Picture(unlit);
        }

        private static readonly Quaternion Front = Quaternion.identity;
        private static readonly Quaternion BackFace = Quaternion.Euler(0, 180, 0);
        private static readonly Quaternion TopFace = Quaternion.Euler(90, 0, 0);
        private static readonly Quaternion BottomFace = Quaternion.Euler(-90, 0, 0);
        private static readonly Quaternion RightFace = Quaternion.Euler(0, -90, 0);
        private static readonly Quaternion LeftFace = Quaternion.Euler(0, 90, 0);

        private static Mesh Slab2Mm(float w, float h, float d, float rTop, float rBottom, float b, int cs, int bs)
        {
            return DeviceMesh.Cached(Key("slab2" + cs + "." + bs, w, h, d, rTop, rBottom, b), () => DeviceMesh.Slab2(w * S, h * S, d * S, rTop * S, rBottom * S, b * S, cs, bs));
        }

        private static Mesh Plate2Mm(float w, float h, float rTop, float rBottom, Rect uv)
        {
            return DeviceMesh.Cached(Key("plate2", w, h, rTop, rBottom, uv.y, uv.height), () => DeviceMesh.Plate2(w * S, h * S, rTop * S, rBottom * S, uv, 8));
        }

        private static Mesh DiscMm(float d) { return PlateMm(d, d, d * 0.5f); }

        private static Mesh DrumMm(float d, float depth, float bevel) { return SlabMm(d, d, depth, d * 0.5f, bevel, 8, 2); }

        // ------------------------------------------------------------------ touch and fold

        private void BuildSlab(DeviceSpec d, Color shell, Color company)
        {
            var L = Layout;
            float halfT = L.T * 0.5f;
            int body = d.Body;
            DeviceLook.Frame(_frame, body, shell);
            DeviceLook.Back(_back, body, shell);

            int halves = L.Fold ? 2 : 1;
            for (int half = 0; half < halves; half++)
            {
                _at = half == 0 ? _halfA : _halfB;
                const float gap = 0.25f;
                float y0 = half == 1 ? L.H * 0.5f + gap : 0, y1 = L.Fold && half == 0 ? L.H * 0.5f - gap : L.H;
                bool outerTop = half == 0, outerBottom = half == halves - 1;
                float cx = L.W * 0.5f;

                // Metal or plastic frame.
                float inner = L.Bevel + 0.3f;
                Put(Slab2Mm(L.W, y1 - y0, L.T, outerTop ? L.Radius : inner, outerBottom ? L.Radius : inner, L.Bevel, 14, 6),
                    _frame, P(cx, (y0 + y1) * 0.5f, 0), Front, Group.Shell);

                // One sheet of glass over the face, a hair proud of the frame.
                float gy0 = outerTop ? L.Edge : y0 + 0.1f, gy1 = outerBottom ? L.H - L.Edge : y1 - 0.1f;
                float grT = outerTop ? L.GlassR : 0.5f, grB = outerBottom ? L.GlassR : 0.5f;
                Put(Slab2Mm(L.W - 2 * L.Edge, gy1 - gy0, 0.7f, grT, grB, 0.3f, 10, 2), _glass, P(cx, (gy0 + gy1) * 0.5f, -halfT + 0.05f), Front, Group.Fixed);
                float glassZ = -halfT - 0.3f;

                // The lit panel. A fold shows the upper or the lower part of one texture.
                var sc = L.Screen;
                float sy0 = outerTop ? sc.yMin : y0 + 0.1f, sy1 = outerBottom ? sc.yMax : y1 - 0.1f;
                var uv = new Rect(0, (sc.yMax - sy1) / sc.height, 1, (sy1 - sy0) / sc.height);
                Put(Plate2Mm(sc.width, sy1 - sy0, outerTop ? L.ScreenR : 0.1f, outerBottom ? L.ScreenR : 0.1f, uv), _screen,
                    P(cx, (sy0 + sy1) * 0.5f, glassZ - 0.04f), Front, Group.Screen);
                // The clear cover carries the studio reflections over panel and border alike.
                Put(Plate2Mm(L.W - 2 * L.Edge - 0.6f, gy1 - gy0 - 0.6f, Mathf.Max(0.3f, grT - 0.3f), Mathf.Max(0.3f, grB - 0.3f), new Rect(0, 0, 1, 1)), _cover,
                    P(cx, (gy0 + gy1) * 0.5f, glassZ - 0.14f), Front, Group.Fixed);

                BuildSlabBack(d, y0, y1, outerTop, outerBottom);
            }

            // Hinge: a metal barrel at the back between the halves.
            if (L.Fold)
            {
                _at = _halfB;
                Put(SlabMm(L.W - 5f, 5f, 2.4f, 1.1f, 1f, 5, 3), _chrome, P(L.W * 0.5f, L.H * 0.5f, halfT - 1.1f), Front, Group.Detail);
            }
            _at = _halfA;
            float z = -halfT - 0.42f;
            Put(PlateMm(L.Earpiece.width, L.Earpiece.height, L.Earpiece.height * 0.5f), _dim, P(L.Earpiece.center.x, L.Earpiece.center.y, z), Front, Group.Fixed);

            // The key under the glass: round on the first slabs, wide and flat on the metal ones. A finger key gets a bright rim.
            if (L.HomeKey.width > 0)
            {
                var k = L.HomeKey;
                bool finger = d.Has(DeviceSpec.KFingerKey);
                float r = k.height * 0.5f;
                Put(SlabMm(k.width, k.height, 0.9f, r, 0.35f, 8, 2), finger ? _chrome : _frame, P(k.center.x, k.center.y, -halfT - 0.25f), Front, Group.Fixed);
                Put(PlateMm(k.width - 1.5f, k.height - 1.5f, r - 0.75f), _glass, P(k.center.x, k.center.y, -halfT - 0.74f), Front, Group.Fixed);
                if (body <= 6) Put(DiscMm(2f), _logo, P(k.center.x, k.center.y, -halfT - 0.8f), Front, Group.Fixed);
            }
            else if (d.Has(DeviceSpec.KFingerKey) && d.Screen < 10)
            {
                float fy = L.H * (L.Fold ? 0.6f : 0.31f);
                _at = L.Fold ? _halfB : _halfA;
                Put(DrumMm(13f, 0.8f, 0.3f), _chrome, P(L.W * 0.5f, fy, halfT + 0.1f), Front, Group.Detail);
                Put(DiscMm(11.4f), _back, P(L.W * 0.5f, fy, halfT + 0.53f), BackFace, Group.Detail);
                _at = _halfA;
            }

            // Front camera and face key.
            if (L.FaceBar.width > 0)
            {
                var f = L.FaceBar;
                Put(PlateMm(f.width, f.height, f.height * 0.5f), _glass, P(f.center.x, f.center.y, z), Front, Group.Fixed);
                Put(DiscMm(f.height * 0.5f), _dim, P(f.xMin + f.height * 0.55f, f.center.y, z - 0.05f), Front, Group.Fixed);
            }
            if (L.FrontCamD > 0)
            {
                Put(DiscMm(L.FrontCamD), _glass, P(L.FrontCam.x, L.FrontCam.y, z - 0.03f), Front, Group.Fixed);
                Put(DiscMm(L.FrontCamD * 0.45f), _iris, P(L.FrontCam.x, L.FrontCam.y, z - 0.08f), Front, Group.Fixed);
            }

            BuildSlabEdges(d);
            var cam = CameraRect(d);
            BuildCamera(d, cam);

            // Company mark on the back, inside the magnet ring when there is one.
            _at = L.Fold ? _halfB : _halfA;
            float bz = halfT + 0.33f;
            var logo = L.Logo;
            if (d.Has(DeviceSpec.KMagnetBack))
            {
                logo.y = L.H * (L.Fold ? 0.76f : 0.56f);
                float md = L.Fold ? 40f : 46f;
                Put(DeviceMesh.Cached(Key("magnet", md), () => DeviceMesh.Ring(md * S, md * S, md * 0.5f * S, 1.5f * S, 16)), _chrome, P(L.W * 0.5f, logo.y, bz), BackFace, Group.Detail);
            }
            Put(PlateMm(L.LogoD, L.LogoD, L.LogoD * 0.32f), _logo, P(logo.x, logo.y, bz), BackFace, Group.Detail);
            Put(PlateMm(L.LogoD * 0.45f, L.LogoD * 0.45f, L.LogoD * 0.1f), _back, P(logo.x, logo.y, bz + 0.05f), BackFace, Group.Detail);
            _at = _halfA;
        }

        private void BuildSlabBack(DeviceSpec d, float y0, float y1, bool outerTop, bool outerBottom)
        {
            var L = Layout;
            float halfT = L.T * 0.5f, cx = L.W * 0.5f;
            if (d.Body <= 6) return;                              // one moulded shell
            if (d.Body == 7)
            {
                // Metal back with a dark window at each end, where the radio looks out.
                float w = L.W - 2 * L.Bevel - 1.2f, r = L.Radius - L.Bevel - 0.6f, top = L.Bevel + 0.6f;
                Put(Slab2Mm(w, 13f, 0.4f, r, 0.3f, 0.12f, 8, 1), _back, P(cx, top + 6.5f, halfT), Front, Group.Detail);
                Put(Slab2Mm(w, 9f, 0.4f, 0.3f, r, 0.12f, 8, 1), _back, P(cx, L.H - top - 4.5f, halfT), Front, Group.Detail);
                return;
            }
            float e = d.Body == 8 ? 1.3f : 0.9f;
            float by0 = outerTop ? e : y0 + 1.2f, by1 = outerBottom ? L.H - e : y1 - 1.2f;
            Put(Slab2Mm(L.W - 2 * e, by1 - by0, 0.7f, outerTop ? L.Radius - e : 0.6f, outerBottom ? L.Radius - e : 0.6f, 0.32f, 10, 2),
                _back, P(cx, (by0 + by1) * 0.5f, halfT - 0.05f), Front, Group.Detail);
        }

        /// <summary>Side keys, port, sound holes, card slot and antenna breaks round the frame.</summary>
        private void BuildSlabEdges(DeviceSpec d)
        {
            var L = Layout;
            float halfT = L.T * 0.5f, flat = Mathf.Max(1.2f, L.T - 2 * L.Bevel);
            float keyT = Mathf.Min(2.6f, Mathf.Max(1.4f, flat * 0.62f));
            Put(SlabMm(1.4f, 11f, keyT, 0.6f, 0.3f, 4, 2), _frame, P(L.W + 0.05f, L.PowerY, 0), Front, Group.Detail);
            for (int k = 0; k < 2; k++)
                Put(SlabMm(1.4f, 9.5f, keyT, 0.6f, 0.3f, 4, 2), _frame, P(-0.05f, L.VolumeY + k * 12f, 0), Front, Group.Detail);

            // Antenna breaks in a metal frame.
            if (d.Body >= 7)
                for (int k = 0; k < 4; k++)
                {
                    _at = L.Fold && k >= 2 ? _halfB : _halfA;
                    Put(PlateMm(flat, 1.1f, 0.05f), d.Body == 7 ? _back : _dim, P((k & 1) == 0 ? -0.03f : L.W + 0.03f, k < 2 ? L.Radius + 5f : L.H - L.Radius - 5f, 0),
                        (k & 1) == 0 ? LeftFace : RightFace, Group.Detail);
                }
            _at = _halfA;
            if (d.Has(DeviceSpec.KCardSlot))
                Put(PlateMm(Mathf.Min(flat, 1f), 13f, 0.45f), _glass, P(-0.04f, L.H * (L.Fold ? 0.12f : 0.62f), 0), LeftFace, Group.Detail);
            if (d.Has(DeviceSpec.KTorch)) TopLight(L.W * 0.28f);
            if (d.Body <= 7) Put(DiscMm(Mathf.Min(3.4f, flat)), _glass, P(L.W * 0.76f, -0.04f, 0), TopFace, Group.Detail);

            // Bottom edge: port and sound holes; a loudspeaker opens more of them, Big sound also sings from the top.
            _at = L.Fold ? _halfB : _halfA;
            float portH = Mathf.Min(flat, d.Body <= 7 ? 2.2f : 2.6f);
            Put(PlateMm(d.Body <= 7 ? 11f : 8.6f, portH, portH * 0.5f), _glass, P(L.W * 0.5f, L.H + 0.04f, 0), BottomFace, Group.Detail);
            bool big = d.Has(DeviceSpec.KBigSound);
            int holes = big ? 7 : d.Has(DeviceSpec.KLoudSpeaker) ? 6 : 3;
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < holes; k++)
                    Put(DiscMm(1.2f), _glass, P(L.W * 0.5f + side * (9f + k * 2.1f), L.H + 0.04f, 0), BottomFace, Group.Detail);
            _at = _halfA;
            if (big)
                for (int k = 0; k < holes; k++)
                    Put(DiscMm(1.2f), _glass, P(L.W * 0.5f - 6.3f + k * 2.1f, -0.04f, 0), TopFace, Group.Detail);
        }

        private void TopLight(float xMm)
        {
            Put(PlateMm(4.6f, 2f, 1f), _light, P(xMm, -0.05f, 0), TopFace, Group.Detail);
        }

        // ------------------------------------------------------------------ cameras on the back

        /// <summary>Where the camera part sits on the board, in millimetres of the body (empty without one).</summary>
        private Rect CameraRect(DeviceSpec d)
        {
            var p = d.Part(DeviceSpec.KCamera);
            if (p == null) return new Rect(-999, -999, 0, 0);
            return new Rect(Layout.BoardX + p.X * d.Cell, Layout.BoardY + p.Y * d.Cell, p.W * d.Cell, p.H * d.Cell);
        }

        private static readonly float[] LensMm = { 6f, 6f, 7f, 8f, 8.5f, 9f, 9.5f, 10f, 11f, 12f, 13.5f };

        /// <summary>
        /// One to three lenses where the part sits (seen from behind the board is mirrored, as in a real phone).
        /// Up to Camera 6 a single eye; from 7 a raised island; the last one is a bright bar with a small fourth eye.
        /// </summary>
        private void BuildCamera(DeviceSpec d, Rect r)
        {
            if (r.width <= 0) return;
            var L = Layout;
            float halfT = L.T * 0.5f;
            if (L.Fold) _at = r.center.y > L.H * 0.5f ? _halfB : _halfA;
            int gen = Mathf.Clamp(d.Camera, 1, 10), n = d.Lenses;
            bool along = r.width >= r.height;
            float step = (along ? r.width : r.height) / n;
            float eye = Mathf.Min(LensMm[gen], Mathf.Min(step, along ? r.height : r.width) - 0.5f);
            float bump = d.IsSlab ? Mathf.Lerp(0.5f, 2f, (gen - 1) / 9f) : 0.8f;

            // Where the flash goes: past the last lens if the body has room, otherwise under the first one.
            float room = L.W - L.Bevel - 3f - r.xMax;
            bool right = along && room >= 5f, left = !right && along && r.xMin - L.Bevel - 3f >= 5f;
            var flash = right ? new Vector2(r.xMax + 3f, r.center.y) : left ? new Vector2(r.xMin - 3f, r.center.y) : new Vector2(r.center.x, r.yMax + 2.5f);
            float baseZ = halfT + (d.Body >= 8 && d.IsSlab ? 0.3f : 0f);

            if (gen >= 7)
            {
                var isl = Rect.MinMaxRect(r.xMin + 0.4f, r.yMin + 0.4f, r.xMax - 0.4f, r.yMax - 0.4f);
                if (gen >= 10 || d.Flash)
                {
                    if (right) isl.xMax = r.xMax + 6f; else if (left) isl.xMin = r.xMin - 6f; else isl.yMax = r.yMax + 5f;
                }
                if (gen >= 10) { isl.xMin = Mathf.Min(isl.xMin, L.Bevel + 3f); isl.xMax = Mathf.Max(isl.xMax, L.W - L.Bevel - 3f); }
                isl.yMin = Mathf.Max(isl.yMin, L.Edge + 2f);
                float ir = gen == 7 ? Mathf.Min(isl.width, isl.height) * 0.5f : gen == 8 ? 4f : 5.5f;
                Put(SlabMm(isl.width, isl.height, bump * 2f, ir, Mathf.Min(0.7f, bump * 0.6f), 8, 3), gen >= 10 ? _chrome : gen == 7 ? _glass : _frame,
                    P(isl.center.x, isl.center.y, baseZ), Front, Group.Detail);
                baseZ += bump;
                bump *= 0.7f;
            }
            for (int i = 0; i < n; i++)
            {
                float t = (i + 0.5f) * step;
                float x = along ? r.xMin + t : r.center.x, y = along ? r.center.y : r.yMin + t;
                Lens(x, y, eye, baseZ, bump, gen);
            }
            if (gen >= 10 && (right || left)) Lens(flash.x, flash.y + 3f, 3.6f, baseZ, bump * 0.4f, 1);
            if (d.Flash)
                Put(DrumMm(3f, 0.5f, 0.2f), _light, P(flash.x, flash.y - (gen >= 10 ? 3f : 0f), baseZ + 0.05f), Front, Group.Detail);
        }

        private void Lens(float x, float y, float eye, float z, float bump, int gen)
        {
            Put(DrumMm(eye, bump * 2f, Mathf.Min(0.5f, bump * 0.7f)), gen >= 3 ? _chrome : _glass, P(x, y, z), Front, Group.Detail);
            float top = z + bump;
            Put(DiscMm(eye - 1.4f), _glass, P(x, y, top + 0.04f), BackFace, Group.Detail);
            Put(DiscMm(eye * (gen >= 5 ? 0.52f : 0.42f)), _iris, P(x, y, top + 0.09f), BackFace, Group.Detail);
            Put(DiscMm(eye * 0.18f), _glass, P(x, y, top + 0.13f), BackFace, Group.Detail);
            Put(DiscMm(eye * 0.09f), _light, P(x - eye * 0.13f, y - eye * 0.13f, top + 0.17f), BackFace, Group.Detail);
        }

        // ------------------------------------------------------------------ slider tray

        /// <summary>The number keys on the tray under a slider's lid. They hide inside the lid until it slides up.</summary>
        private void BuildTrayKeys(float faceZ)
        {
            var L = Layout;
            KeyLegend[] legends = { KeyLegend.D1, KeyLegend.D2, KeyLegend.D3, KeyLegend.D4, KeyLegend.D5, KeyLegend.D6, KeyLegend.D7, KeyLegend.D8, KeyLegend.D9, KeyLegend.Star, KeyLegend.D0, KeyLegend.Hash };
            float left = L.FlatL, w = L.FlatR - L.FlatL, top = L.H - L.SlideMm + 2.2f, h = L.SlideMm - 2.2f - Mathf.Max(3f, L.Bevel);
            float px = w / 3f, py = h / 4f;
            const float depth = 1f;
            for (int i = 0; i < 12; i++)
            {
                float kw = px - 0.9f, kh = py - 0.9f;
                var legend = legends[i];
                var cell = DeviceLook.LegendCell(legend);
                var mesh = DeviceMesh.Cached(Key("key" + (int)legend, kw, kh, depth, kh * 0.38f), () => DeviceMesh.KeyCap(kw * S, kh * S, depth * S, kh * 0.38f * S, cell));
                Put(mesh, _keys, P(left + (i % 3 + 0.5f) * px, top + (i / 3 + 0.5f) * py, faceZ - depth * 0.5f + 0.4f), Front, Group.Keys, 6 + i / 3 + i % 3);
            }
        }

        // ------------------------------------------------------------------ names signed inside the back

        private void BuildSignatures(DeviceSpec d)
        {
            if (d.Signed.Count == 0 || PortraitOf == null) return;
            var L = Layout;
            if (L.Fold || L.Slider) _at = _halfB;
            int n = Mathf.Min(5, d.Signed.Count);
            float size = Mathf.Min(13f, (L.W - 8f) / n - 1f), y = L.H - L.Bevel - 4f - size * 0.5f;
            int shown = 0;
            for (int i = 0; i < d.Signed.Count && shown < n; i++)
            {
                Texture2D tex = null;
                try { tex = PortraitOf(d.Signed[i]); } catch (Exception e) { Debug.LogException(e); }
                if (tex == null) continue;
                while (_signMats.Count <= shown) _signMats.Add(DeviceLook.Instance(_picture, "Signature" + _signMats.Count));
                _signMats[shown].SetTexture("_BaseMap", tex);
                float x = L.W * 0.5f + (shown - (n - 1) * 0.5f) * (size + 1f), z = L.T * 0.5f - 0.6f;
                Put(DiscMm(size), _logo, P(x, y, z), BackFace, Group.XRay);
                Put(PlateMm(size * 0.94f, size * 0.94f, size * 0.47f), _signMats[shown], P(x, y, z + 0.1f), BackFace, Group.XRay);
                shown++;
            }
        }

        // ------------------------------------------------------------------ moves

        /// <summary>
        /// Folds the phone: 0 = open and flat, up to 150 degrees. Past flat it sits down like an open book on its
        /// lower half, screen toward the camera, its foot staying where the foot of the open phone stands.
        /// </summary>
        public void SetFold(float degrees)
        {
            if (Layout == null) return;
            float a = Layout.Fold ? Mathf.Clamp(degrees, 0, 150) : 0;
            if (Mathf.Abs(a - _fold) < 0.01f) return;
            _fold = a;
            float sit = Mathf.Clamp01(a / 70f);
            float down = Mathf.Min(a + 14f * sit, 84f);                      // the lower half lies down toward the viewer
            float up = down - a;                                             // the upper half leans back a little, then closes over it
            var axis = new Vector3(0, 0, -Layout.T * 0.5f * S);
            var ra = Quaternion.Euler(up, 0, 0); var rb = Quaternion.Euler(down, 0, 0);
            float half = Layout.H * 0.5f * S, rad = down * Mathf.Deg2Rad;
            float grow = Layout.Fold ? 1f + 0.3f * sit : 1f;                 // half the height leaves room to show it larger
            Pivot.localScale = new Vector3(grow, grow, grow);
            var sitDown = new Vector3(0, half * (Mathf.Cos(rad) - 1f / grow), half * 0.5f * Mathf.Sin(rad));
            if (!Layout.Fold) { sitDown = Vector3.zero; axis = Vector3.zero; ra = rb = Quaternion.identity; }
            _halfA.localRotation = ra; _halfA.localPosition = axis - ra * axis + sitDown;
            _halfB.localRotation = rb; _halfB.localPosition = axis - rb * axis + sitDown;
            GroundShadow(Mathf.Sin(rad));
        }

        public float FoldAngle { get { return Mathf.Max(0, _fold); } }

        /// <summary>Opens a slider: 0 closed, 1 open. The lid goes up and the tray down by half the way each.</summary>
        public void SetSlide(float k)
        {
            if (Layout == null || !Layout.Slider) { _slide = 0; return; }
            k = Mathf.Clamp01(k);
            if (Mathf.Abs(k - _slide) < 0.0005f) return;
            _slide = k;
            float half = Layout.SlideMm * 0.5f * S * k;
            _halfA.localPosition = new Vector3(0, half, 0);
            _halfB.localPosition = new Vector3(0, -half, 0);
            GroundShadow(0);
        }

        private void GroundShadow(float lying)
        {
            var L = Layout;
            float slide = L.Slider ? L.SlideMm * 0.5f * Mathf.Max(0, _slide) : 0;
            Ground.localPosition = new Vector3(0, -(L.H * 0.5f + slide) * S - 0.1f, 0);
            Ground.GetChild(0).localScale = new Vector3(L.W * S * 1.9f, 1, Mathf.Lerp(L.T * S * 4.5f, L.H * 0.5f * S * 1.8f, lying));
        }

        /// <summary>
        /// The day the keypad leaves (DEPTH §5.1). Call after Build of the old phone with the layout of the new one,
        /// then SetLeave(0..1), then Build the new phone: keys sink into the body, a sheet of glass grows down
        /// over the face, and the body takes its new size.
        /// </summary>
        public void BeginLeave(DeviceSpec next)
        {
            _leaveTo = DeviceLayout.From(next);
            var g = _leaveTo.Glass;
            _at = _halfA;
            _leaveGlass = Put(Slab2Mm(g.width, g.height, 0.7f, _leaveTo.GlassR, _leaveTo.GlassR, 0.3f, 10, 2), _glass, Vector3.zero, Front, Group.Fixed);
            _leaveGlass.Go.SetActive(false);
            SetLeave(0);
        }

        public void SetLeave(float k)
        {
            if (_leaveGlass == null) return;
            var L = Layout;
            k = Mathf.Clamp01(k);
            float sink = Mathf.SmoothStep(0, 1, Mathf.Clamp01(k / 0.4f));
            for (int i = 0; i < _used; i++)
            {
                var s = _slots[i];
                if (s.Group != Group.Keys) continue;
                float late = s.KeyOrder < 0 ? 0 : s.KeyOrder * 0.02f;
                float mine = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - late) / 0.28f));
                bool top = s.Base.y > L.H * 0.5f * S;                      // the stub antenna and the power key go down into the top edge
                s.Go.transform.localPosition = s.Base + (top ? new Vector3(0, -9f * S * sink, 0) : new Vector3(0, 0, 3f * S * mine));
            }
            // The body grows or shrinks to the new one while the glass runs down from the old window.
            float grow = Mathf.SmoothStep(0, 1, Mathf.Clamp01((k - 0.3f) / 0.6f));
            var size = new Vector3(Mathf.Lerp(1, _leaveTo.W / L.W, grow), Mathf.Lerp(1, _leaveTo.H / L.H, grow), Mathf.Lerp(1, _leaveTo.T / L.T, grow));
            Pivot.localScale = size;
            bool on = grow > 0.001f;
            _leaveGlass.Go.SetActive(on);
            if (!on) return;
            var from = L.Glass; var to = _leaveTo.Glass;
            // Both rectangles as shares of their body, so the scale above carries them along.
            float x0 = Mathf.Lerp(from.xMin / L.W, to.xMin / _leaveTo.W, grow), x1 = Mathf.Lerp(from.xMax / L.W, to.xMax / _leaveTo.W, grow);
            float y0 = Mathf.Lerp(from.yMin / L.H, to.yMin / _leaveTo.H, grow), y1 = Mathf.Lerp(from.yMax / L.H, to.yMax / _leaveTo.H, grow);
            var tr = _leaveGlass.Go.transform;
            tr.localPosition = P((x0 + x1) * 0.5f * L.W, (y0 + y1) * 0.5f * L.H, -L.T * 0.5f - 0.5f);
            tr.localScale = new Vector3((x1 - x0) * L.W / to.width, (y1 - y0) * L.H / to.height, 1f);
        }

        // ------------------------------------------------------------------ screen page

        /// <summary>Shows a part of a wide screen texture: pages = how many it holds, page = which one (may be between two).</summary>
        public void SetScreenPage(float page, int pages)
        {
            _screen.SetTextureScale("_BaseMap", new Vector2(1f / Mathf.Max(1, pages), 1));
            _screen.SetTextureOffset("_BaseMap", new Vector2(page / Mathf.Max(1, pages), 0));
        }

        /// <summary>Panels get brighter over the years: from Screen 11 the picture may shine a little over white.</summary>
        public float ScreenGain = 1f;
    }
}
