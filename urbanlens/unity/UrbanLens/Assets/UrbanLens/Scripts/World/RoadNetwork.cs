using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// Road and rail ribbons from Overture transportation segments (OpenStreetMap-derived), draped on
    /// the DEM surface. Widths are nominal per class (prepare_vectors.py ROAD_WIDTH), not surveyed.
    /// Vertex colour r = class index / 14, g = width / 32 m, b = per-segment hash.
    /// UV0 = (across: 0..1 on the top surface, below 0 / above 1 on the side skirts; metres along).
    /// Side skirts hide the lift above the DEM: vertical kerbs for major roads (motorway..secondary), sloped ballast shoulders for rail.
    /// UV1.x = 1 on stretches "new since 2018" (Phase 5.0b): runs of at least MinNewRun vertices on cells this project's
    /// classification marks not built-up in 2018 and built-up in 2025 (pipeline/phase5/prepare_road_years.py). The
    /// Road shader hides them in the 2018 view. Derived from the classification, not from dated road records.
    /// Major classes sit slightly higher than minor ones so overlapping ribbons at junctions resolve by class
    /// instead of z-fighting.
    /// </summary>
    public static class RoadNetwork
    {
        public const int RailClass = 13;

        public struct Segment { public int Class; public float Width; public Vector2[] Pts; }

        /// Minimum run of flagged vertices (10 m apart) before a stretch is treated as new: 5 = about 50 m.
        public const int MinNewRun = 5;
        /// Length statistics of the last Build with a cell mask (metres).
        public static float LastTotalM, LastNewM;

        /// Cell mask from road_new_cells.bytes: int32 cols, int32 rows, bits row 0 = north, LSB first.
        public static System.Func<Vector2, bool> LoadNewCells(byte[] bytes)
        {
            int cols = System.BitConverter.ToInt32(bytes, 0), rows = System.BitConverter.ToInt32(bytes, 4);
            float hx = cols * 5f, hz = rows * 5f;   // 10 m cells, origin at the grid centre
            return p =>
            {
                int c = Mathf.FloorToInt((p.x + hx) / 10f), r = Mathf.FloorToInt((hz - p.y) / 10f);
                if (c < 0 || r < 0 || c >= cols || r >= rows) return false;
                int i = r * cols + c;
                return (bytes[8 + (i >> 3)] & (1 << (i & 7))) != 0;
            };
        }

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
                                       float lift, float maxStep, string name, float shoulder = 0f,
                                       System.Func<Vector2, bool> isNewCell = null)
        {
            if (isNewCell != null) { LastTotalM = 0; LastNewM = 0; }
            var meshes = new List<Mesh>();
            var v = new List<Vector3>(); var col = new List<Color>(); var uv = new List<Vector2>(); var uv1 = new List<Vector2>(); var tri = new List<int>();
            var dense = new List<Vector2>();
            void Flush()
            {
                if (v.Count == 0) return;
                var m = new Mesh { name = $"{name}_{meshes.Count}", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetColors(col); m.SetUVs(0, uv); m.SetUVs(1, uv1); m.SetTriangles(tri, 0);
                m.RecalculateNormals(); m.RecalculateBounds();
                meshes.Add(m);
                v.Clear(); col.Clear(); uv.Clear(); uv1.Clear(); tri.Clear();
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

                // Year flags per vertex, keeping only runs of >= MinNewRun (single noisy cells never cut a road).
                var isNew = new bool[dense.Count];
                if (isNewCell != null)
                {
                    for (int k = 0; k < dense.Count; k++) isNew[k] = isNewCell(dense[k]);
                    for (int k = 0; k < dense.Count;)
                    {
                        if (!isNew[k]) { k++; continue; }
                        int e = k; while (e < dense.Count && isNew[e]) e++;
                        if (e - k < MinNewRun) for (int q = k; q < e; q++) isNew[q] = false;
                        k = e;
                    }
                    for (int k = 1; k < dense.Count; k++)
                    {
                        float d = Vector2.Distance(dense[k - 1], dense[k]);
                        LastTotalM += d; if (isNew[k] && isNew[k - 1]) LastNewM += d;
                    }
                }

                float half = s.Width * 0.5f, along = 0f;
                float hash = Hash(s.Pts[0]);
                // Junction order: motorway..tertiary on top, then residential/service, then tracks/paths.
                float classLift = s.Class <= 4 ? 0.08f : (s.Class >= 9 && s.Class <= 12 ? -0.06f : 0f);
                float segLift = lift + classLift + hash * 0.03f;
                var c = new Color(s.Class / 14f, s.Width / 32f, hash, 1);
                int start = v.Count, n = dense.Count;
                var left = new Vector3[n]; var right = new Vector3[n]; var ln = new Vector2[n]; var alongs = new float[n];
                for (int k = 0; k < n; k++)
                {
                    Vector2 prev = dense[Mathf.Max(0, k - 1)], next = dense[Mathf.Min(n - 1, k + 1)];
                    Vector2 dir = (next - prev).normalized;
                    Vector2 side = new Vector2(-dir.y, dir.x) * half; // left side
                    Vector2 p = dense[k];
                    if (k > 0) along += Vector2.Distance(dense[k - 1], p);
                    Vector2 l = p + side, r = p - side;
                    left[k] = new Vector3(l.x, terrain.SurfaceHeightAt(l.x, l.y) + segLift, l.y);
                    right[k] = new Vector3(r.x, terrain.SurfaceHeightAt(r.x, r.y) + segLift, r.y);
                    ln[k] = new Vector2(-dir.y, dir.x); alongs[k] = along;
                    v.Add(left[k]); v.Add(right[k]);
                    col.Add(c); col.Add(c);
                    uv.Add(new Vector2(0, along)); uv.Add(new Vector2(1, along));
                    var f = new Vector2(isNew[k] ? 1 : 0, 0); uv1.Add(f); uv1.Add(f);
                }
                for (int k = 0; k < n - 1; k++)
                {
                    int a = start + k * 2; // a = left, a+1 = right, next pair a+2, a+3
                    tri.Add(a); tri.Add(a + 2); tri.Add(a + 1);
                    tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3);
                }
                // Skirts: separate vertices so they get their own (side-facing) normals.
                float skirtU = shoulder > 0 ? -0.4f : -0.1f;
                bool skirts = shoulder > 0 || s.Class <= 3;   // kerbs on major roads only (triangle budget)
                for (int sd = 0; sd < (skirts ? 2 : 0); sd++)
                {
                    float sgn = sd == 0 ? 1f : -1f;
                    int sStart = v.Count;
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 top = sd == 0 ? left[k] : right[k];
                        Vector2 o = ln[k] * (sgn * shoulder);
                        float bx = top.x + o.x, bz = top.z + o.y;
                        v.Add(top); v.Add(new Vector3(bx, terrain.SurfaceHeightAt(bx, bz) - 0.3f, bz));
                        col.Add(c); col.Add(c);
                        var f1 = new Vector2(isNew[k] ? 1 : 0, 0); uv1.Add(f1); uv1.Add(f1);
                        float u0 = sd == 0 ? 0f : 1f, u1 = sd == 0 ? skirtU : 1f - skirtU;
                        uv.Add(new Vector2(u0, alongs[k])); uv.Add(new Vector2(u1, alongs[k]));
                    }
                    for (int k = 0; k < n - 1; k++)
                    {
                        int a = sStart + k * 2; // a = top, a+1 = bottom
                        if (sd == 0) { tri.Add(a); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 3); }
                        else { tri.Add(a); tri.Add(a + 2); tri.Add(a + 1); tri.Add(a + 2); tri.Add(a + 3); tri.Add(a + 1); }
                    }
                }
                if (v.Count > 500000) Flush();
            }
            Flush();
            return meshes;
        }

        static float Hash(Vector2 p) => Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.y * 78.233f) * 43758.5453f) % 1f;
    }
}
