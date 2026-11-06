using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace VirtualMuseum.EditorTools
{
    /// <summary>
    /// Процедурні меші з UV у метрах (щоб текстури підлоги/стін не розтягувались),
    /// збережені як під-асети одного файлу.
    /// </summary>
    public static class MeshFactory
    {
        static string _containerPath;
        static Object _container;
        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();

        public static void Begin(string containerPath)
        {
            _containerPath = containerPath;
            Cache.Clear();
            AssetDatabase.DeleteAsset(containerPath);
            _container = null;
        }

        static Mesh Store(string key, Mesh mesh)
        {
            mesh.name = key;
            mesh.RecalculateBounds();
            if (_containerPath == null) return mesh;
            if (_container == null)
            {
                AssetDatabase.CreateAsset(mesh, _containerPath);
                _container = mesh;
            }
            else
            {
                AssetDatabase.AddObjectToAsset(mesh, _container);
            }
            Cache[key] = mesh;
            return mesh;
        }

        static string Key(string prefix, params float[] values)
        {
            var sb = new System.Text.StringBuilder(prefix);
            foreach (var v in values) sb.Append('_').Append(v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        /// <summary>Паралелепіпед з центром у (0,0,0). UV - світові метри (з урахуванням worldOffset).</summary>
        public static Mesh Box(Vector3 size, Vector3 worldOffset = default, bool worldUV = true)
        {
            string key = Key("Box", size.x, size.y, size.z, worldUV ? worldOffset.x : 0, worldUV ? worldOffset.y : 0, worldUV ? worldOffset.z : 0);
            if (Cache.TryGetValue(key, out var cached)) return cached;

            var h = size * 0.5f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void Face(Vector3 n, Vector3 u, Vector3 v)
            {
                // u, v - осі грані (одиничні), половинні розміри беремо з h
                float hu = Mathf.Abs(Vector3.Dot(h, u));
                float hv = Mathf.Abs(Vector3.Dot(h, v));
                float hn = Mathf.Abs(Vector3.Dot(h, n));
                Vector3 c = n * hn;
                int i0 = verts.Count;
                Vector3[] corners =
                {
                    c - u * hu - v * hv,
                    c + u * hu - v * hv,
                    c + u * hu + v * hv,
                    c - u * hu + v * hv
                };
                foreach (var p in corners)
                {
                    verts.Add(p);
                    norms.Add(n);
                    Vector3 wp = worldUV ? p + worldOffset : p + h;
                    uvs.Add(new Vector2(Vector3.Dot(wp, u), Vector3.Dot(wp, v)));
                }
                tris.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }

            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.back);
            Face(Vector3.forward, Vector3.left, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            Face(Vector3.right, Vector3.forward, Vector3.up);
            Face(Vector3.left, Vector3.back, Vector3.up);

            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            return Store(key, mesh);
        }

        /// <summary>Циліндр з основою в y=0. UV бічної поверхні в метрах.</summary>
        public static Mesh Cylinder(float radius, float height, int segments = 40)
        {
            string key = Key("Cyl", radius, height, segments);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            float circ = 2f * Mathf.PI * radius;
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(n * radius);
                verts.Add(n * radius + Vector3.up * height);
                norms.Add(n);
                norms.Add(n);
                float u = i / (float)segments * circ;
                uvs.Add(new Vector2(u, 0f));
                uvs.Add(new Vector2(u, height));
                if (i < segments)
                {
                    int b = i * 2;
                    tris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                }
            }
            // кришки
            foreach (bool top in new[] { true, false })
            {
                int center = verts.Count;
                float y = top ? height : 0f;
                var n = top ? Vector3.up : Vector3.down;
                verts.Add(new Vector3(0f, y, 0f));
                norms.Add(n);
                uvs.Add(Vector2.zero);
                for (int i = 0; i <= segments; i++)
                {
                    float a = i / (float)segments * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
                    verts.Add(p);
                    norms.Add(n);
                    uvs.Add(new Vector2(p.x, p.z));
                    if (i < segments)
                    {
                        int a0 = center + 1 + i, a1 = center + 2 + i;
                        if (top) tris.AddRange(new[] { center, a1, a0 });
                        else tris.AddRange(new[] { center, a0, a1 });
                    }
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            return Store(key, mesh);
        }

        /// <summary>Пласка горизонтальна площина (для кілець-індикаторів), UV 0..1, дивиться вгору.</summary>
        public static Mesh FlatQuad(float size)
        {
            string key = Key("FlatQuad", size);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            float h = size * 0.5f;
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(h, 0, h), new Vector3(-h, 0, h) };
            mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateTangents();
            return Store(key, mesh);
        }

        /// <summary>Вертикальна площина (полотно картини), дивиться в +Z (назовні від стіни), UV 0..1.</summary>
        public static Mesh Canvas(float width, float height)
        {
            string key = Key("Canvas", width, height);
            if (Cache.TryGetValue(key, out var cached)) return cached;
            float w = width * 0.5f, hh = height * 0.5f;
            var mesh = new Mesh();
            mesh.vertices = new[] { new Vector3(w, -hh, 0), new Vector3(-w, -hh, 0), new Vector3(-w, hh, 0), new Vector3(w, hh, 0) };
            mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
            // глядач дивиться з +Z у бік -Z, тож його ліва рука - це +X: ліва частина зображення на +X
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateTangents();
            return Store(key, mesh);
        }
    }
}
