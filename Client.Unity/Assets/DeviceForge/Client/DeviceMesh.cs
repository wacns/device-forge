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
            pts.Clear(); nrm.Clear();
            r = Mathf.Min(r, Mathf.Min(w, h) * 0.5f - 1e-4f);
            float hx = w * 0.5f - r, hy = h * 0.5f - r;
            var centers = new[] { new Vector2(hx, hy), new Vector2(-hx, hy), new Vector2(-hx, -hy), new Vector2(hx, -hy) };
            for (int c = 0; c < 4; c++)
            {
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
            b = Mathf.Min(b, depth * 0.5f - 1e-4f);
            var pts = new List<Vector2>();
            var nrm = new List<Vector2>();
            Outline(w, h, r, cornerSegs, pts, nrm);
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
                    tris.Add(a); tris.Add(c); tris.Add(bq);
                    tris.Add(bq); tris.Add(c); tris.Add(d);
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
            var pts = new List<Vector2>();
            var nrm = new List<Vector2>();
            Outline(w, h, r, cornerSegs, pts, nrm);
            var verts = new List<Vector3> { Vector3.zero };
            var uvs = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var norms = new List<Vector3> { Vector3.back };
            var tris = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                verts.Add(new Vector3(pts[i].x, pts[i].y, 0));
                uvs.Add(new Vector2(pts[i].x / w + 0.5f, pts[i].y / h + 0.5f));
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
    }
}
