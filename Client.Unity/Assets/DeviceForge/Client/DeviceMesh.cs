using System.Collections.Generic;
using UnityEngine;

namespace DeviceForge.Client
{
    /// <summary>
    /// Procedural device geometry: rounded-rectangle slabs with a round bevel on both faces
    /// (phone bodies, tablets, camera islands, buttons) and flat rounded-rectangle plates (screens).
    /// Normals are analytic, so the bevel catches light smoothly.
    /// </summary>
    public static class DeviceMesh
    {
        /// <summary>Outline of a rounded rectangle (counter-clockwise from the right edge), with outward normals.</summary>
        private static void Outline(float w, float h, float r, int cornerSegs, List<Vector2> pts, List<Vector2> nrm)
        {
            Outline(w, h, r, r, cornerSegs, pts, nrm);
        }

        /// <summary>As above with separate radii for the two top and the two bottom corners (the halves of a fold).</summary>
        private static void Outline(float w, float h, float rTop, float rBottom, int cornerSegs, List<Vector2> pts, List<Vector2> nrm)
        {
            pts.Clear(); nrm.Clear();
            float max = Mathf.Min(w, h) * 0.5f - 1e-4f;
            rTop = Mathf.Min(rTop, max); rBottom = Mathf.Min(rBottom, max);
            float hx = w * 0.5f, hy = h * 0.5f;
            var centers = new[] { new Vector2(hx - rTop, hy - rTop), new Vector2(rTop - hx, hy - rTop), new Vector2(rBottom - hx, rBottom - hy), new Vector2(hx - rBottom, rBottom - hy) };
            for (int c = 0; c < 4; c++)
            {
                float r = c < 2 ? rTop : rBottom;
                for (int i = 0; i <= cornerSegs; i++)
                {
                    float a = (c * 90f + 90f * i / cornerSegs) * Mathf.Deg2Rad;
                    var n = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    pts.Add(centers[c] + n * r);
                    nrm.Add(n);
                }
            }
        }

        /// <summary>
        /// A slab of size w x h x depth centred on the origin, front face toward -Z (toward a camera
        /// looking down +Z), with corner radius r and a round bevel of radius b on both faces.
        /// Submesh 0 is the body.
        /// </summary>
        public static Mesh Slab(float w, float h, float depth, float r, float b, int cornerSegs = 10, int bevelSegs = 6)
        {
            return Slab2(w, h, depth, r, r, b, cornerSegs, bevelSegs);
        }

        /// <summary>A slab whose top and bottom corners have their own radii. Both must be at least b.</summary>
        public static Mesh Slab2(float w, float h, float depth, float rTop, float rBottom, float b, int cornerSegs = 10, int bevelSegs = 6)
        {
            b = Mathf.Min(b, depth * 0.5f - 1e-4f);
            var pts = new List<Vector2>();
            var nrm = new List<Vector2>();
            Outline(w, h, rTop, rBottom, cornerSegs, pts, nrm);
            int n = pts.Count;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Loops from the front cap edge, around the side, to the back cap edge.
            // theta runs 90 (front, inset b) -> 0 (side) -> -90 (back, inset b).
            int loops = bevelSegs * 2 + 2;
            var loopTheta = new List<float>();
            var loopZ = new List<float>();
            float halfD = depth * 0.5f;
            for (int k = 0; k <= bevelSegs; k++)
            {
                float t = 90f - 90f * k / bevelSegs;
                loopTheta.Add(t);
                loopZ.Add(-(halfD - b + b * Mathf.Sin(t * Mathf.Deg2Rad)));
            }
            for (int k = 0; k <= bevelSegs; k++)
            {
                float t = -90f * k / bevelSegs;
                loopTheta.Add(t);
                loopZ.Add(-(-(halfD - b) + b * Mathf.Sin(t * Mathf.Deg2Rad)));
            }
            loops = loopTheta.Count;
            for (int l = 0; l < loops; l++)
            {
                float th = loopTheta[l] * Mathf.Deg2Rad;
                float inset = b * (1f - Mathf.Cos(th));
                for (int i = 0; i < n; i++)
                {
                    Vector2 p = pts[i] - nrm[i] * inset;
                    verts.Add(new Vector3(p.x, p.y, loopZ[l]));
                    // front is -Z: at theta=+90 the normal points -Z
                    norms.Add(new Vector3(nrm[i].x * Mathf.Cos(th), nrm[i].y * Mathf.Cos(th), -Mathf.Sin(th)).normalized);
                    uvs.Add(new Vector2((float)i / n, (float)l / (loops - 1)));
                }
            }
            for (int l = 0; l < loops - 1; l++)
            {
                for (int i = 0; i < n; i++)
                {
                    int i2 = (i + 1) % n;
                    int a = l * n + i, bq = l * n + i2, c = (l + 1) * n + i, d = (l + 1) * n + i2;
                    // Outward-facing winding (the spike had these reversed, so the camera saw the inside of
                    // the far wall as a bright rim around the device).
                    tris.Add(a); tris.Add(bq); tris.Add(c);
                    tris.Add(bq); tris.Add(d); tris.Add(c);
                }
            }
            // Caps (convex outline: fan from centre).
            Cap(verts, norms, uvs, tris, pts, nrm, b, loopZ[0], true, w, h);
            Cap(verts, norms, uvs, tris, pts, nrm, b, loopZ[loops - 1], false, w, h);

            var mesh = new Mesh { name = "Slab" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private static void Cap(List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            List<Vector2> pts, List<Vector2> nrm, float inset, float z, bool front, float w, float h)
        {
            int start = verts.Count;
            var nz = front ? Vector3.back : Vector3.forward;
            verts.Add(new Vector3(0, 0, z)); norms.Add(nz); uvs.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i < pts.Count; i++)
            {
                Vector2 p = pts[i] - nrm[i] * inset;
                verts.Add(new Vector3(p.x, p.y, z)); norms.Add(nz); uvs.Add(new Vector2(p.x / w + 0.5f, p.y / h + 0.5f));
            }
            for (int i = 0; i < pts.Count; i++)
            {
                int a = start + 1 + i, bq = start + 1 + (i + 1) % pts.Count;
                if (front) { tris.Add(start); tris.Add(bq); tris.Add(a); }
                else { tris.Add(start); tris.Add(a); tris.Add(bq); }
            }
        }

        /// <summary>A flat rounded-rectangle plate facing -Z with UVs 0..1 across its bounds (screens, glass).</summary>
        public static Mesh Plate(float w, float h, float r, int cornerSegs = 10)
        {
            return Plate2(w, h, r, r, new Rect(0, 0, 1, 1), cornerSegs);
        }

        /// <summary>A plate with its own top and bottom radii that shows only the part uv of its texture (fold screens).</summary>
        public static Mesh Plate2(float w, float h, float rTop, float rBottom, Rect uv, int cornerSegs = 10)
        {
            var pts = new List<Vector2>();
            var nrm = new List<Vector2>();
            Outline(w, h, rTop, rBottom, cornerSegs, pts, nrm);
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { uv.center };
            var norms = new List<Vector3> { Vector3.back };
            var tris = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                verts.Add(new Vector3(pts[i].x, pts[i].y, 0));
                uvs.Add(new Vector2(uv.x + (pts[i].x / w + 0.5f) * uv.width, uv.y + (pts[i].y / h + 0.5f) * uv.height));
                norms.Add(Vector3.back);
            }
            for (int i = 0; i < pts.Count; i++) { tris.Add(0); tris.Add(1 + (i + 1) % pts.Count); tris.Add(1 + i); }
            var mesh = new Mesh { name = "Plate" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A cylinder (lens) along Z, front face toward -Z.</summary>
        public static Mesh Lens(float radius, float depth, int segs = 32)
        {
            return Slab(radius * 2, radius * 2, depth, radius, Mathf.Min(depth * 0.45f, radius * 0.3f), segs / 4, 3);
        }

        // ------------------------------------------------------------------ device parts (rendering pass)

        /// <summary>
        /// A rubber key: a rounded slab whose UVs are projected from the front into one square cell of
        /// the key-legend atlas (cell = u0, v0, width, height in UV). The cell maps a square of side max(w, h)
        /// centred on the key, so glyphs keep their aspect on wide keys.
        /// </summary>
        public static Mesh KeyCap(float w, float h, float depth, float r, Vector4 cell)
        {
            var m = Slab(w, h, depth, r, Mathf.Min(depth * 0.48f, Mathf.Min(w, h) * 0.3f), 5, 3);
            var v = m.vertices;
            var uv = new Vector2[v.Length];
            float side = Mathf.Max(w, h);
            for (int i = 0; i < v.Length; i++)
                uv[i] = new Vector2(cell.x + (v[i].x / side + 0.5f) * cell.z, cell.y + (v[i].y / side + 0.5f) * cell.w);
            m.uv = uv;
            m.name = "KeyCap";
            return m;
        }

        /// <summary>A flat rounded-rectangle outline strip of the given line width, facing -Z (seams, battery door).</summary>
        public static Mesh Ring(float w, float h, float r, float line, int cornerSegs = 8)
        {
            var po = new List<Vector2>(); var no = new List<Vector2>();
            Outline(w, h, r, cornerSegs, po, no);
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            int n = po.Count;
            for (int i = 0; i < n; i++)
            {
                verts.Add(new Vector3(po[i].x, po[i].y, 0)); verts.Add(new Vector3(po[i].x - no[i].x * line, po[i].y - no[i].y * line, 0));
                norms.Add(Vector3.back); norms.Add(Vector3.back);
                uvs.Add(new Vector2((float)i / n, 1)); uvs.Add(new Vector2((float)i / n, 0));
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = i * 2 + 1, c = ((i + 1) % n) * 2, d = ((i + 1) % n) * 2 + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
            var mesh = new Mesh { name = "Ring" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A thin band wrapped around a rounded-rectangle outline (outset slightly from it), centred on z = 0
        /// with the given height along Z, normals facing out: the slider seam on the side of the body.
        /// </summary>
        public static Mesh Band(float w, float h, float r, float height, int cornerSegs = 10)
        {
            var po = new List<Vector2>(); var no = new List<Vector2>();
            Outline(w, h, r, cornerSegs, po, no);
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            int n = po.Count;
            for (int i = 0; i < n; i++)
            {
                var nn = new Vector3(no[i].x, no[i].y, 0);
                verts.Add(new Vector3(po[i].x, po[i].y, -height * 0.5f)); verts.Add(new Vector3(po[i].x, po[i].y, height * 0.5f));
                norms.Add(nn); norms.Add(nn);
                uvs.Add(new Vector2((float)i / n, 0)); uvs.Add(new Vector2((float)i / n, 1));
            }
            for (int i = 0; i < n; i++)
            {
                int a = i * 2, b = i * 2 + 1, c = ((i + 1) % n) * 2, d = ((i + 1) % n) * 2 + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(c); tris.Add(d); tris.Add(b);
            }
            var mesh = new Mesh { name = "Band" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A flat quad lying on the XZ plane facing up (+Y), UVs 0..1: the contact shadow.</summary>
        public static Mesh Ground(float w, float d)
        {
            var mesh = new Mesh { name = "Ground" };
            mesh.SetVertices(new List<Vector3> { new Vector3(-w / 2, 0, -d / 2), new Vector3(w / 2, 0, -d / 2), new Vector3(w / 2, 0, d / 2), new Vector3(-w / 2, 0, d / 2) });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) });
            mesh.SetTriangles(new[] { 0, 2, 1, 0, 3, 2 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ cache

        private static readonly Dictionary<string, LinkedListNode<KeyValuePair<string, Mesh>>> CacheIndex = new Dictionary<string, LinkedListNode<KeyValuePair<string, Mesh>>>();
        private static readonly LinkedList<KeyValuePair<string, Mesh>> CacheOrder = new LinkedList<KeyValuePair<string, Mesh>>();
        private const int CacheCap = 480;

        /// <summary>
        /// Returns the mesh for a parameter key, building it once. Least-recently-used meshes are destroyed
        /// past the cap (far more than one device uses, so meshes on screen are never evicted).
        /// </summary>
        public static Mesh Cached(string key, System.Func<Mesh> make)
        {
            LinkedListNode<KeyValuePair<string, Mesh>> node;
            if (CacheIndex.TryGetValue(key, out node) && node.Value.Value != null)
            {
                CacheOrder.Remove(node);
                CacheOrder.AddFirst(node);
                return node.Value.Value;
            }
            if (node != null) { CacheOrder.Remove(node); CacheIndex.Remove(key); }
            var mesh = make();
            mesh.hideFlags = HideFlags.DontSave;
            node = CacheOrder.AddFirst(new KeyValuePair<string, Mesh>(key, mesh));
            CacheIndex[key] = node;
            while (CacheOrder.Count > CacheCap)
            {
                var last = CacheOrder.Last;
                CacheOrder.RemoveLast();
                CacheIndex.Remove(last.Value.Key);
                if (last.Value.Value != null) Object.Destroy(last.Value.Value);
            }
            return mesh;
        }

        /// <summary>Millimetre-rounded key fragment for <see cref="Cached"/>.</summary>
        public static string K(float v) { return Mathf.RoundToInt(v * 2000f).ToString(); }
    }
}
