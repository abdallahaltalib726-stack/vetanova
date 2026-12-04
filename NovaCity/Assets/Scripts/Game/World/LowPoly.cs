using System.Collections.Generic;
using UnityEngine;

namespace Vetanova.Game.World
{
    /// <summary>
    /// Flat-shaded low-poly building blocks (boxes, roofs, cones, domes) made in code,
    /// plus one cached material per colour. Matches the Figma art direction:
    /// flat colours, no textures, a few hundred triangles per building.
    /// </summary>
    public static class LowPoly
    {
        private static readonly Dictionary<Color, Material> Materials = new Dictionary<Color, Material>();
        private static Material _base;
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static Material Mat(Color color)
        {
            if (Materials.TryGetValue(color, out var m) && m != null) return m;
            if (_base == null)
            {
                // Borrow Unity's default material so this works in any render pipeline and in builds.
                var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                _base = probe.GetComponent<Renderer>().sharedMaterial;
                Object.Destroy(probe);
            }
            m = new Material(_base) { color = color, name = "LowPoly " + ColorUtility.ToHtmlStringRGB(color) };
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.05f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            Materials[color] = m;
            return m;
        }

        public static GameObject Part(string name, Transform parent, Mesh mesh, Color color, Vector3 position, Vector3 scale, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Mat(color);
            return go;
        }

        /// <summary>Box whose bottom sits at <paramref name="position"/>.y.</summary>
        public static GameObject Box(string name, Transform parent, Color color, Vector3 position, Vector3 size, float yRotation = 0f)
        {
            var p = position + new Vector3(0, size.y / 2f, 0);
            return Part(name, parent, Cube, color, p, size, Quaternion.Euler(0, yRotation, 0));
        }

        public static Mesh Cube => Cached("cube", () => Prism(4, 0.5f * Mathf.Sqrt(2f), 1f, 45f, true));

        /// <summary>Gable roof: a triangular prism 1 wide (x), 1 high, 1 deep (z), bottom at y=0.</summary>
        public static Mesh Gable => Cached("gable", () =>
        {
            var v = new[]
            {
                new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0, 1, -0.5f),
                new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0, 1, 0.5f),
            };
            var tris = new List<int[]>
            {
                new[] { 0, 2, 1 }, new[] { 3, 4, 5 },          // gable ends
                new[] { 0, 3, 5 }, new[] { 0, 5, 2 },          // left slope
                new[] { 1, 2, 5 }, new[] { 1, 5, 4 },          // right slope
                new[] { 0, 1, 4 }, new[] { 0, 4, 3 },          // bottom
            };
            return Flat(v, tris);
        });

        /// <summary>Four-sided pyramid, base 1x1 at y=0, apex at y=1.</summary>
        public static Mesh Pyramid => Cached("pyramid", () => Cone(4, 0.5f * Mathf.Sqrt(2f), 45f));

        public static Mesh TreeCone => Cached("cone7", () => Cone(7, 0.5f, 0f));

        public static Mesh Cylinder8 => Cached("cyl8", () => Prism(8, 0.5f, 1f, 0f, true));

        public static Mesh Dome => Cached("dome", () => BuildDome(10, 4));

        private static Mesh Cached(string key, System.Func<Mesh> make)
        {
            if (Meshes.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = key;
            Meshes[key] = m;
            return m;
        }

        /// <summary>Regular n-sided prism, radius r, height h, bottom at y=0 (centred for the cube).</summary>
        private static Mesh Prism(int sides, float r, float h, float startAngle, bool centred)
        {
            float y0 = centred ? -h / 2f : 0f, y1 = y0 + h;
            var verts = new List<Vector3>();
            var tris = new List<int[]>();
            var ring0 = new int[sides];
            var ring1 = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (startAngle + i * 360f / sides) * Mathf.Deg2Rad;
                var p = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                ring0[i] = verts.Count; verts.Add(new Vector3(p.x, y0, p.z));
                ring1[i] = verts.Count; verts.Add(new Vector3(p.x, y1, p.z));
            }
            int top = verts.Count; verts.Add(new Vector3(0, y1, 0));
            int bottom = verts.Count; verts.Add(new Vector3(0, y0, 0));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                tris.Add(new[] { ring0[i], ring1[i], ring1[j] });
                tris.Add(new[] { ring0[i], ring1[j], ring0[j] });
                tris.Add(new[] { top, ring1[j], ring1[i] });
                tris.Add(new[] { bottom, ring0[i], ring0[j] });
            }
            return Flat(verts.ToArray(), tris);
        }

        private static Mesh Cone(int sides, float r, float startAngle)
        {
            var verts = new List<Vector3>();
            var tris = new List<int[]>();
            int apex = verts.Count; verts.Add(new Vector3(0, 1, 0));
            int centre = verts.Count; verts.Add(Vector3.zero);
            var ring = new int[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (startAngle + i * 360f / sides) * Mathf.Deg2Rad;
                ring[i] = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r));
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                tris.Add(new[] { ring[i], apex, ring[j] });
                tris.Add(new[] { centre, ring[i], ring[j] });
            }
            return Flat(verts.ToArray(), tris);
        }

        private static Mesh BuildDome(int sides, int rings)
        {
            var verts = new List<Vector3>();
            var tris = new List<int[]>();
            var grid = new int[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            {
                float phi = (r / (float)rings) * Mathf.PI / 2f;   // 0 at the equator, 90° at the top
                float y = Mathf.Sin(phi) * 0.5f;
                float rad = Mathf.Cos(phi) * 0.5f;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    grid[r, s] = verts.Count;
                    verts.Add(new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad));
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int n = (s + 1) % sides;
                tris.Add(new[] { grid[r, s], grid[r + 1, s], grid[r + 1, n] });
                tris.Add(new[] { grid[r, s], grid[r + 1, n], grid[r, n] });
            }
            return Flat(verts.ToArray(), tris);
        }

        /// <summary>Builds a mesh with no shared vertices so every face is flat-shaded.
        /// Winding is fixed so each face points away from the shape's centre.</summary>
        private static Mesh Flat(Vector3[] source, List<int[]> faces)
        {
            var centre = Vector3.zero;
            foreach (var v in source) centre += v;
            centre /= source.Length;

            var verts = new List<Vector3>();
            var idx = new List<int>();
            foreach (var f in faces)
            {
                Vector3 a = source[f[0]], b = source[f[1]], c = source[f[2]];
                var normal = Vector3.Cross(b - a, c - a);
                var faceCentre = (a + b + c) / 3f;
                if (Vector3.Dot(normal, faceCentre - centre) < 0) { var t = b; b = c; c = t; }
                idx.Add(verts.Count); verts.Add(a);
                idx.Add(verts.Count); verts.Add(b);
                idx.Add(verts.Count); verts.Add(c);
            }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
