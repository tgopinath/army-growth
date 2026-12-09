using System.Collections.Generic;
using UnityEngine;

namespace ArmyGrowth
{
    /// <summary>
    /// Procedural flat-shaded low-poly primitives, all unit-sized and centred on the origin
    /// (Disc and Ring lie flat at y = 0, facing up). Every face has its own vertices so the
    /// vertex-lit shader produces crisp facets.
    /// </summary>
    public static class MeshFactory
    {
        static Mesh box, sphere, hemisphere, cylinder, cone, wedge, disc, ring;

        public static Mesh Box => box != null ? box : (box = BuildBox());
        public static Mesh Sphere => sphere != null ? sphere : (sphere = BuildIcosphere());
        public static Mesh Hemisphere => hemisphere != null ? hemisphere : (hemisphere = BuildHemisphere(10, 3));
        public static Mesh Cylinder => cylinder != null ? cylinder : (cylinder = BuildCylinder(10));
        public static Mesh Cone => cone != null ? cone : (cone = BuildCone(8));
        public static Mesh Wedge => wedge != null ? wedge : (wedge = BuildWedge());
        public static Mesh Disc => disc != null ? disc : (disc = BuildDisc(20));
        public static Mesh Ring => ring != null ? ring : (ring = BuildRing(28, 0.42f));

        sealed class Builder
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<int> tris = new List<int>();

            /// <summary>Adds a triangle wound so its normal points away from <paramref name="center"/> (convex shapes).</summary>
            public void TriOut(Vector3 a, Vector3 b, Vector3 c, Vector3 center)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - center) < 0f) { var t = b; b = c; c = t; n = -n; }
                Add(a, b, c, n.normalized);
            }

            /// <summary>Adds a triangle wound so its normal points along <paramref name="facing"/>.</summary>
            public void TriFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 facing)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(n, facing) < 0f) { var t = b; b = c; c = t; n = -n; }
                Add(a, b, c, n.normalized);
            }

            public void QuadOut(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center)
            {
                TriOut(a, b, c, center);
                TriOut(a, c, d, center);
            }

            public void QuadFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing)
            {
                TriFacing(a, b, c, facing);
                TriFacing(a, c, d, facing);
            }

            void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                normals.Add(n); normals.Add(n); normals.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(verts);
                m.SetNormals(normals);
                m.SetTriangles(tris, 0);
                m.RecalculateBounds();
                m.UploadMeshData(true); // frees the CPU copy; meshes are never edited after creation
                return m;
            }
        }

        static Mesh BuildBox()
        {
            var b = new Builder();
            Vector3 P(float x, float y, float z) => new Vector3(x * 0.5f, y * 0.5f, z * 0.5f);
            var o = Vector3.zero;
            b.QuadOut(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), o); // -z
            b.QuadOut(P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), o);     // +z
            b.QuadOut(P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), P(-1, -1, 1), o); // -x
            b.QuadOut(P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), o);     // +x
            b.QuadOut(P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), o); // -y
            b.QuadOut(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), o);     // +y
            return b.Build("AG_Box");
        }

        static Mesh BuildIcosphere()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var v = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int[] f =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            var b = new Builder();
            for (int i = 0; i < f.Length; i += 3)
            {
                Vector3 a = v[f[i]].normalized, c1 = v[f[i + 1]].normalized, c2 = v[f[i + 2]].normalized;
                Vector3 ab = (a + c1).normalized, bc = (c1 + c2).normalized, ca = (c2 + a).normalized;
                const float r = 0.5f;
                b.TriOut(a * r, ab * r, ca * r, Vector3.zero);
                b.TriOut(c1 * r, bc * r, ab * r, Vector3.zero);
                b.TriOut(c2 * r, ca * r, bc * r, Vector3.zero);
                b.TriOut(ab * r, bc * r, ca * r, Vector3.zero);
            }
            return b.Build("AG_Sphere");
        }

        static Mesh BuildHemisphere(int segments, int rings)
        {
            var b = new Builder();
            var center = new Vector3(0f, 0.05f, 0f);
            Vector3 P(int ring, int seg)
            {
                float lat = ring / (float)rings * Mathf.PI * 0.5f;
                float lon = seg / (float)segments * Mathf.PI * 2f;
                return new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * 0.5f;
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                if (r == rings - 1) b.TriOut(P(r, s), P(r, s + 1), new Vector3(0f, 0.5f, 0f), center);
                else b.QuadOut(P(r, s), P(r, s + 1), P(r + 1, s + 1), P(r + 1, s), center);
            }
            for (int s = 0; s < segments; s++) b.TriFacing(Vector3.zero, P(0, s), P(0, s + 1), Vector3.down);
            return b.Build("AG_Hemisphere");
        }

        static Mesh BuildCylinder(int sides)
        {
            var b = new Builder();
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Rim(i, sides, 0.5f), c = Rim(i + 1, sides, 0.5f);
                Vector3 up = Vector3.up * 0.5f;
                b.QuadOut(a - up, c - up, c + up, a + up, Vector3.zero);
                b.TriFacing(up, a + up, c + up, Vector3.up);
                b.TriFacing(-up, a - up, c - up, Vector3.down);
            }
            return b.Build("AG_Cylinder");
        }

        static Mesh BuildCone(int sides)
        {
            var b = new Builder();
            var apex = new Vector3(0f, 0.5f, 0f);
            var baseY = new Vector3(0f, -0.5f, 0f);
            var center = new Vector3(0f, -0.25f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = Rim(i, sides, 0.5f) + baseY, c = Rim(i + 1, sides, 0.5f) + baseY;
                b.TriOut(a, c, apex, center);
                b.TriFacing(baseY, a, c, Vector3.down);
            }
            return b.Build("AG_Cone");
        }

        /// <summary>Triangular prism (tents, roofs): ridge along z at the top.</summary>
        static Mesh BuildWedge()
        {
            var b = new Builder();
            var center = new Vector3(0f, -0.17f, 0f);
            Vector3 l0 = new Vector3(-0.5f, -0.5f, -0.5f), r0 = new Vector3(0.5f, -0.5f, -0.5f), t0 = new Vector3(0f, 0.5f, -0.5f);
            Vector3 dz = new Vector3(0f, 0f, 1f);
            b.TriOut(l0, r0, t0, center);
            b.TriOut(l0 + dz, r0 + dz, t0 + dz, center);
            b.QuadOut(l0, r0, r0 + dz, l0 + dz, center);
            b.QuadOut(l0, t0, t0 + dz, l0 + dz, center);
            b.QuadOut(r0, t0, t0 + dz, r0 + dz, center);
            return b.Build("AG_Wedge");
        }

        static Mesh BuildDisc(int sides)
        {
            var b = new Builder();
            for (int i = 0; i < sides; i++) b.TriFacing(Vector3.zero, Rim(i, sides, 0.5f), Rim(i + 1, sides, 0.5f), Vector3.up);
            return b.Build("AG_Disc");
        }

        static Mesh BuildRing(int sides, float inner)
        {
            var b = new Builder();
            for (int i = 0; i < sides; i++)
                b.QuadFacing(Rim(i, sides, inner), Rim(i, sides, 0.5f), Rim(i + 1, sides, 0.5f), Rim(i + 1, sides, inner), Vector3.up);
            return b.Build("AG_Ring");
        }

        static Vector3 Rim(int i, int sides, float radius)
        {
            float a = i / (float)sides * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
        }
    }
}
