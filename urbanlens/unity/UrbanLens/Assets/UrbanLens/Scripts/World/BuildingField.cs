using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>One footprint from buildings.bytes (pipeline/phase2/prepare_vectors.py).</summary>
    public struct BuildingRecord
    {
        public float Height;
        public bool InWard;
        public bool Present2018;   // derived from the 2018 built-up classification (unverified)
        public int HeightSource;   // 0 Overture attribute, 1 GHSL-derived (illustrative), 2 default
        public Vector2[] Ring;     // world XZ, counter-clockwise, open
    }

    /// <summary>
    /// Extrudes the Overture footprints into building meshes, batched into spatial chunks.
    /// Buildings are split into two sets so the year switch can show 2018 vs 2025:
    ///   "Persistent": outside the ward (context, no classification) or inside the ward and on a
    ///                 2018 built-up pixel; "New": inside the ward and not on a 2018 built-up pixel.
    /// Vertex colour: r = building hash (0..1), g = height source / 2, b = in ward, a = 1.
    /// UV0: walls (perimeter metres, height metres), roofs (world x, z) for facade/roof tiling.
    /// UV1: (building base Y, building height) for growth animation shaders.
    /// </summary>
    public static class BuildingField
    {
        public static List<BuildingRecord> Load(byte[] bytes)
        {
            var list = new List<BuildingRecord>();
            using var br = new BinaryReader(new MemoryStream(bytes));
            int count = br.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                float h = br.ReadSingle();
                byte flags = br.ReadByte();
                int n = br.ReadUInt16();
                var ring = new Vector2[n];
                for (int k = 0; k < n; k++)
                {
                    float x = br.ReadSingle(), z = br.ReadSingle();
                    ring[k] = GeoGrid.LocalToWorld(x, z);
                }
                list.Add(new BuildingRecord
                {
                    Height = h,
                    InWard = (flags & 1) != 0,
                    Present2018 = (flags & 2) != 0,
                    HeightSource = (flags >> 2) & 3,
                    Ring = ring
                });
            }
            return list;
        }

        /// <summary>Builds chunk meshes for the buildings selected by <paramref name="filter"/>.</summary>
        public static List<Mesh> BuildChunks(List<BuildingRecord> all, Func<BuildingRecord, bool> filter,
                                             GeoTerrain terrain, int chunksPerSide, string prefix)
        {
            var buckets = new Dictionary<int, List<int>>();
            for (int i = 0; i < all.Count; i++)
            {
                if (!filter(all[i])) continue;
                Vector2 c = all[i].Ring[0];
                int cx = Mathf.Clamp((int)((c.x / GeoGrid.WidthM + 0.5f) * chunksPerSide), 0, chunksPerSide - 1);
                int cz = Mathf.Clamp((int)((c.y / GeoGrid.HeightM + 0.5f) * chunksPerSide), 0, chunksPerSide - 1);
                int key = cz * chunksPerSide + cx;
                if (!buckets.TryGetValue(key, out var l)) buckets[key] = l = new List<int>();
                l.Add(i);
            }

            var meshes = new List<Mesh>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var col = new List<Color>();
            var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>(); var tri = new List<int>();
            var roofIdx = new List<int>();
            foreach (var kv in buckets)
            {
                v.Clear(); n.Clear(); col.Clear(); uv0.Clear(); uv1.Clear(); tri.Clear();
                foreach (int i in kv.Value) AddBuilding(all[i], i, terrain, v, n, col, uv0, uv1, tri, roofIdx);
                var m = new Mesh { name = $"{prefix}_{kv.Key}", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetColors(col); m.SetUVs(0, uv0); m.SetUVs(1, uv1);
                m.SetTriangles(tri, 0);
                m.RecalculateBounds();
                meshes.Add(m);
            }
            return meshes;
        }

        private static void AddBuilding(BuildingRecord b, int id, GeoTerrain terrain, List<Vector3> v, List<Vector3> n,
                                        List<Color> col, List<Vector2> uv0, List<Vector2> uv1, List<int> tri, List<int> roofIdx)
        {
            var ring = b.Ring;
            int count = ring.Length;
            if (count < 3) return;
            float baseY = float.MaxValue;
            foreach (var p in ring) baseY = Mathf.Min(baseY, terrain.HeightAt(p.x, p.y));
            baseY -= 1f; // sink slightly so slopes do not show a gap
            float topY = baseY + 1f + b.Height;
            float hash = Hash01(id);
            var c = new Color(hash, b.HeightSource / 2f, b.InWard ? 1f : 0f, 1f);
            var anim = new Vector2(baseY, topY - baseY);

            // Walls: one quad per edge with flat normals.
            float perim = 0f;
            for (int k = 0; k < count; k++)
            {
                Vector2 p0 = ring[k], p1 = ring[(k + 1) % count];
                float len = Vector2.Distance(p0, p1);
                if (len < 0.01f) continue;
                Vector2 d = (p1 - p0) / len;
                var normal = new Vector3(d.y, 0f, -d.x); // CCW ring -> outward normal on the right
                int s = v.Count;
                v.Add(new Vector3(p0.x, baseY, p0.y)); v.Add(new Vector3(p1.x, baseY, p1.y));
                v.Add(new Vector3(p0.x, topY, p0.y)); v.Add(new Vector3(p1.x, topY, p1.y));
                for (int q = 0; q < 4; q++) { n.Add(normal); col.Add(c); uv1.Add(anim); }
                uv0.Add(new Vector2(perim, 0)); uv0.Add(new Vector2(perim + len, 0));
                uv0.Add(new Vector2(perim, topY - baseY)); uv0.Add(new Vector2(perim + len, topY - baseY));
                tri.Add(s); tri.Add(s + 2); tri.Add(s + 1);
                tri.Add(s + 1); tri.Add(s + 2); tri.Add(s + 3);
                perim += len;
            }

            // Roof: flat, ear-clipped.
            int r0 = v.Count;
            foreach (var p in ring)
            {
                v.Add(new Vector3(p.x, topY, p.y)); n.Add(Vector3.up); col.Add(c); uv1.Add(anim);
                uv0.Add(new Vector2(p.x, p.y));
            }
            roofIdx.Clear();
            EarClip(ring, roofIdx);
            for (int k = 0; k < roofIdx.Count; k += 3)
            {
                // CCW in XZ (seen from above) must become clockwise for Unity front faces.
                tri.Add(r0 + roofIdx[k]); tri.Add(r0 + roofIdx[k + 2]); tri.Add(r0 + roofIdx[k + 1]);
            }
        }

        private static float Hash01(int i)
        {
            uint x = (uint)i * 2654435761u;
            x ^= x >> 15; x *= 2246822519u; x ^= x >> 13;
            return (x & 0xFFFFFF) / (float)0xFFFFFF;
        }

        /// <summary>Ear clipping for a simple counter-clockwise polygon. Falls back to a fan.</summary>
        public static void EarClip(Vector2[] p, List<int> outTris)
        {
            int n = p.Length;
            var idx = new List<int>(n);
            for (int i = 0; i < n; i++) idx.Add(i);
            int guard = 0;
            while (idx.Count > 3 && guard++ < n * n)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int a = idx[(i + idx.Count - 1) % idx.Count], b = idx[i], c = idx[(i + 1) % idx.Count];
                    if (Cross(p[a], p[b], p[c]) <= 1e-6f) continue; // reflex
                    bool inside = false;
                    for (int k = 0; k < idx.Count && !inside; k++)
                    {
                        int q = idx[k];
                        if (q == a || q == b || q == c) continue;
                        inside = InTri(p[q], p[a], p[b], p[c]);
                    }
                    if (inside) continue;
                    outTris.Add(a); outTris.Add(b); outTris.Add(c);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            for (int i = 1; i + 1 < idx.Count; i++) { outTris.Add(idx[0]); outTris.Add(idx[i]); outTris.Add(idx[i + 1]); }
        }

        private static float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

        private static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(a, b, p) >= 0 && Cross(b, c, p) >= 0 && Cross(c, a, p) >= 0;
    }
}
