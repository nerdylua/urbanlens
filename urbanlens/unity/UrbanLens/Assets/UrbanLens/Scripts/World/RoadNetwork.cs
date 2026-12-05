using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// Road and rail ribbons from Overture transportation segments (OpenStreetMap-derived), draped on
    /// the DEM surface. Widths are nominal per class (prepare_vectors.py ROAD_WIDTH), not surveyed.
    /// Vertex colour r = class index / 14 (for shading major vs minor roads); UV0 = (across 0..1, metres along).
    /// </summary>
    public static class RoadNetwork
    {
        public const int RailClass = 13;

        public struct Segment { public int Class; public float Width; public Vector2[] Pts; }

        public static List<Segment> Load(byte[] bytes)
        {
            var list = new List<Segment>();
            using var br = new BinaryReader(new MemoryStream(bytes));
            int count = br.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int cls = br.ReadByte();
                float w = br.ReadSingle();
                int n = br.ReadUInt16();
                var pts = new Vector2[n];
                for (int k = 0; k < n; k++) { float x = br.ReadSingle(), z = br.ReadSingle(); pts[k] = GeoGrid.LocalToWorld(x, z); }
                list.Add(new Segment { Class = cls, Width = w, Pts = pts });
            }
            return list;
        }

        /// <summary>Builds ribbon meshes (split to stay small) for segments whose class passes the filter.</summary>
        public static List<Mesh> Build(List<Segment> segs, System.Func<int, bool> classFilter, GeoTerrain terrain,
                                       float lift, float maxStep, string name)
        {
            var meshes = new List<Mesh>();
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var tri = new List<int>();
            var dense = new List<Vector2>();
            void Flush()
            {
                if (v.Count == 0) return;
                var m = new Mesh { name = $"{name}_{meshes.Count}", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                meshes.Add(m);
                v.Clear(); col.Clear(); uv.Clear(); tri.Clear();
            }

            foreach (var s in segs)
            {
                if (!classFilter(s.Class)) continue;
                dense.Clear();
                for (int k = 0; k < s.Pts.Length - 1; k++)
                {
                    Vector2 a = s.Pts[k], b = s.Pts[k + 1];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / maxStep));
                    for (int q = 0; q < steps; q++) dense.Add(Vector2.Lerp(a, b, q / (float)steps));
                }
                dense.Add(s.Pts[s.Pts.Length - 1]);
                if (dense.Count < 2) continue;

                float half = s.Width * 0.5f, along = 0f;
                var c = new Color(s.Class / 14f, 0, 0, 1);
                int start = v.Count;
                for (int k = 0; k < dense.Count; k++)
                {
                    Vector2 prev = dense[Mathf.Max(0, k - 1)], next = dense[Mathf.Min(dense.Count - 1, k + 1)];
                    Vector2 dir = (next - prev).normalized;
                    Vector2 side = new Vector2(-dir.y, dir.x) * half; // left side
                    Vector2 p = dense[k];
                    if (k > 0) along += Vector2.Distance(dense[k - 1], p);
                    Vector2 l = p + side, r = p - side;
                    v.Add(new Vector3(l.x, terrain.HeightAt(l.x, l.y) + lift, l.y));
                    v.Add(new Vector3(r.x, terrain.HeightAt(r.x, r.y) + lift, r.y));
                    col.Add(c); col.Add(c);
                    uv.Add(new Vector2(0, along)); uv.Add(new Vector2(1, along));
                }
                for (int k = 0; k < dense.Count - 1; k++)
                {
                    int a = start + k * 2; // a = left, a+1 = right, next pair a+2, a+3
                    tri.Add(a); tri.Add(a + 2); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3);
                }
                if (v.Count > 500000) Flush();
            }
            Flush();
            return meshes;
        }
    }
}
