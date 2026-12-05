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
    /// Mesh contract (read by Shaders/Building.shader):
    ///   colour r = building hash, g = height source / 2, b = in ward, a = part (1 building, 0.5 stair room, 0 tank)
    ///   UV0 walls (perimeter m, height above base m), roofs (world x, z); UV1 (base y, roof height above base);
    ///   UV2 walls (distance along edge m, edge length m), caps (0, -1).
    /// ILLUSTRATIVE dressing added here (detailed meshes only; far LOD meshes are plain extrusions): a 0.9 m parapet, and on some roofs a stair room and black water tanks
    /// (typical Bengaluru rooftops), placed deterministically by hash. They are not observed features.
    /// </summary>
    public static class BuildingField
    {
        public const float ParapetHeight = 0.9f;

        private class Builder
        {
            public readonly List<Vector3> V = new(); public readonly List<Vector3> N = new(); public readonly List<Color> C = new();
            public readonly List<Vector2> UV0 = new(), UV1 = new(), UV2 = new(); public readonly List<int> T = new();
            public readonly List<int> Roof = new();
            public void Clear() { V.Clear(); N.Clear(); C.Clear(); UV0.Clear(); UV1.Clear(); UV2.Clear(); T.Clear(); }
            public int Add(Vector3 p, Vector3 n, Color c, Vector2 a, Vector2 b, Vector2 d)
            { V.Add(p); N.Add(n); C.Add(c); UV0.Add(a); UV1.Add(b); UV2.Add(d); return V.Count - 1; }
        }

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
                                             GeoTerrain terrain, int chunksPerSide, string prefix, bool detailed = true)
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
            var bld = new Builder();
            foreach (var kv in buckets)
            {
                bld.Clear();
                foreach (int i in kv.Value) AddBuilding(all[i], i, terrain, bld, detailed);
                var m = new Mesh { name = $"{prefix}_{kv.Key}", indexFormat = IndexFormat.UInt32 };
                m.SetVertices(bld.V); m.SetNormals(bld.N); m.SetColors(bld.C);
                m.SetUVs(0, bld.UV0); m.SetUVs(1, bld.UV1); m.SetUVs(2, bld.UV2);
                m.SetTriangles(bld.T, 0);
                m.RecalculateBounds();
                meshes.Add(m);
            }
            return meshes;
        }

        private static void AddBuilding(BuildingRecord b, int id, GeoTerrain terrain, Builder o, bool detailed)
        {
            var ring = b.Ring;
            int count = ring.Length;
            if (count < 3) return;
            float baseY = float.MaxValue;
            foreach (var p in ring) baseY = Mathf.Min(baseY, terrain.HeightAt(p.x, p.y));
            baseY -= 1f; // sink slightly so slopes do not show a gap
            float topY = baseY + 1f + b.Height;
            float roofH = topY - baseY;
            float hash = Hash01(id);
            var c = new Color(hash, b.HeightSource / 2f, b.InWard ? 1f : 0f, 1f);
            var anim = new Vector2(baseY, roofH);
            var cap = new Vector2(0f, -1f);
            float parTop = detailed ? topY + ParapetHeight : topY;

            // Walls (up to the parapet top) and the parapet's inner face.
            float perim = 0f;
            for (int k = 0; k < count; k++)
            {
                Vector2 p0 = ring[k], p1 = ring[(k + 1) % count];
                float len = Vector2.Distance(p0, p1);
                if (len < 0.01f) continue;
                Vector2 d = (p1 - p0) / len;
                var normal = new Vector3(d.y, 0f, -d.x); // CCW ring -> outward normal on the right
                int s = o.Add(new Vector3(p0.x, baseY, p0.y), normal, c, new Vector2(perim, 0), anim, new Vector2(0, len));
                o.Add(new Vector3(p1.x, baseY, p1.y), normal, c, new Vector2(perim + len, 0), anim, new Vector2(len, len));
                o.Add(new Vector3(p0.x, parTop, p0.y), normal, c, new Vector2(perim, parTop - baseY), anim, new Vector2(0, len));
                o.Add(new Vector3(p1.x, parTop, p1.y), normal, c, new Vector2(perim + len, parTop - baseY), anim, new Vector2(len, len));
                o.T.Add(s); o.T.Add(s + 2); o.T.Add(s + 1);
                o.T.Add(s + 1); o.T.Add(s + 2); o.T.Add(s + 3);
                perim += len;
            }

            // Roof: flat, ear-clipped.
            int r0 = o.V.Count;
            foreach (var p in ring) o.Add(new Vector3(p.x, topY, p.y), Vector3.up, c, new Vector2(p.x, p.y), anim, cap);
            o.Roof.Clear();
            EarClip(ring, o.Roof);
            for (int k = 0; k < o.Roof.Count; k += 3)
            {
                // CCW in XZ (seen from above) must become clockwise for Unity front faces.
                o.T.Add(r0 + o.Roof[k]); o.T.Add(r0 + o.Roof[k + 2]); o.T.Add(r0 + o.Roof[k + 1]);
            }

            if (detailed) AddRooftop(b, id, ring, topY, c, anim, o);
        }

        /// <summary>Illustrative rooftop: stair room ("headroom") and/or black water tanks, by hash.</summary>
        private static void AddRooftop(BuildingRecord b, int id, Vector2[] ring, float topY, Color c, Vector2 anim, Builder o)
        {
            float area = 0f; Vector2 cen = Vector2.zero;
            for (int k = 0; k < ring.Length; k++)
            {
                Vector2 p0 = ring[k], p1 = ring[(k + 1) % ring.Length];
                float cr = p0.x * p1.y - p1.x * p0.y;
                area += cr; cen += (p0 + p1) * cr;
            }
            area *= 0.5f;
            if (area < 35f) return;
            cen /= 6f * area;
            // Orientation: the longest edge.
            Vector2 dir = Vector2.right; float best = 0f;
            for (int k = 0; k < ring.Length; k++)
            {
                Vector2 e = ring[(k + 1) % ring.Length] - ring[k];
                if (e.sqrMagnitude > best) { best = e.sqrMagnitude; dir = e.normalized; }
            }
            Vector2 side = new Vector2(-dir.y, dir.x);
            float h2 = Hash01(id * 7 + 3), h3 = Hash01(id * 13 + 5), h4 = Hash01(id * 29 + 11);
            int floors = Mathf.RoundToInt(b.Height / 3.2f);
            var tankCol = new Color(c.r, c.g, c.b, 0f);

            if (floors >= 2 && h2 < 0.65f)
            {
                float hw = 1.4f, hd = 1.6f, rh = 2.7f;     // stair room half width / half depth / height
                Vector2 off = (dir * (h3 - 0.5f) + side * (h4 - 0.5f)) * Mathf.Sqrt(area) * 0.35f;
                foreach (var pos in new[] { cen + off, cen })
                {
                    if (!BoxInside(ring, pos, dir, side, hw + 0.4f, hd + 0.4f)) continue;
                    AddBox(o, pos, dir, side, hw, hd, topY, topY + rh, new Color(c.r, c.g, c.b, 0.5f), anim);
                    if (h3 < 0.85f)
                    {
                        AddTank(o, pos + dir * 0.55f, topY + rh, 0.65f + 0.1f * h4, 1.25f + 0.25f * h2, tankCol, anim);
                        if (area > 150f && h4 < 0.5f) AddTank(o, pos - dir * 0.75f, topY + rh, 0.6f, 1.2f, tankCol, anim);
                    }
                    return;
                }
            }
            if (h3 < 0.6f)
            {
                Vector2 pos = cen + (dir * (h4 - 0.5f)) * Mathf.Sqrt(area) * 0.3f;
                if (BoxInside(ring, pos, dir, side, 1.2f, 1.2f))
                    AddTank(o, pos, topY, 0.6f + 0.1f * h2, 1.15f + 0.3f * h4, tankCol, anim);
            }
        }

        private static bool BoxInside(Vector2[] ring, Vector2 c, Vector2 dir, Vector2 side, float hw, float hd)
        {
            return Inside(ring, c + dir * hw + side * hd) && Inside(ring, c + dir * hw - side * hd) &&
                   Inside(ring, c - dir * hw + side * hd) && Inside(ring, c - dir * hw - side * hd) && Inside(ring, c);
        }

        private static bool Inside(Vector2[] r, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = r.Length - 1; i < r.Length; j = i++)
                if ((r[i].y > p.y) != (r[j].y > p.y) && p.x < (r[j].x - r[i].x) * (p.y - r[i].y) / (r[j].y - r[i].y) + r[i].x)
                    inside = !inside;
            return inside;
        }

        private static void AddBox(Builder o, Vector2 c, Vector2 dir, Vector2 side, float hw, float hd, float y0, float y1, Color col, Vector2 anim)
        {
            Vector2[] q = { c - dir * hw - side * hd, c + dir * hw - side * hd, c + dir * hw + side * hd, c - dir * hw + side * hd };
            // q is CCW when dir x side > 0 (side = left of dir), so outward normals are on the right of each edge.
            float h = y1 - y0;
            for (int k = 0; k < 4; k++)
            {
                Vector2 p0 = q[k], p1 = q[(k + 1) % 4];
                float len = Vector2.Distance(p0, p1);
                Vector2 d = (p1 - p0) / len;
                var n = new Vector3(d.y, 0f, -d.x);
                int s = o.Add(new Vector3(p0.x, y0, p0.y), n, col, new Vector2(k * 10f, 0), anim, new Vector2(0, len));
                o.Add(new Vector3(p1.x, y0, p1.y), n, col, new Vector2(k * 10f + len, 0), anim, new Vector2(len, len));
                o.Add(new Vector3(p0.x, y1, p0.y), n, col, new Vector2(k * 10f, h), anim, new Vector2(0, len));
                o.Add(new Vector3(p1.x, y1, p1.y), n, col, new Vector2(k * 10f + len, h), anim, new Vector2(len, len));
                o.T.Add(s); o.T.Add(s + 2); o.T.Add(s + 1);
                o.T.Add(s + 1); o.T.Add(s + 2); o.T.Add(s + 3);
            }
            int t = o.V.Count;
            foreach (var p in q) o.Add(new Vector3(p.x, y1, p.y), Vector3.up, col, new Vector2(p.x, p.y), anim, new Vector2(0, -1));
            o.T.Add(t); o.T.Add(t + 2); o.T.Add(t + 1);
            o.T.Add(t); o.T.Add(t + 3); o.T.Add(t + 2);
        }

        private static void AddTank(Builder o, Vector2 c, float y0, float r, float h, Color col, Vector2 anim)
        {
            const int seg = 8;
            int s = o.V.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg;
                var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var p = new Vector3(c.x + n.x * r, 0f, c.y + n.z * r);
                o.Add(new Vector3(p.x, y0, p.z), n, col, Vector2.zero, anim, new Vector2(0, -1));
                o.Add(new Vector3(p.x, y0 + h, p.z), n, col, Vector2.zero, anim, new Vector2(0, -1));
            }
            for (int k = 0; k < seg; k++)
            {
                int a = s + k * 2;
                o.T.Add(a); o.T.Add(a + 1); o.T.Add(a + 2);
                o.T.Add(a + 2); o.T.Add(a + 1); o.T.Add(a + 3);
            }
            // Slightly domed lid.
            int top = o.Add(new Vector3(c.x, y0 + h + r * 0.25f, c.y), Vector3.up, col, Vector2.zero, anim, new Vector2(0, -1));
            int rim = o.V.Count;
            for (int k = 0; k <= seg; k++)
            {
                float a = k * Mathf.PI * 2f / seg;
                o.Add(new Vector3(c.x + Mathf.Cos(a) * r, y0 + h, c.y + Mathf.Sin(a) * r),
                      new Vector3(Mathf.Cos(a) * 0.4f, 0.9f, Mathf.Sin(a) * 0.4f).normalized, col, Vector2.zero, anim, new Vector2(0, -1));
            }
            for (int k = 0; k < seg; k++) { o.T.Add(top); o.T.Add(rim + k + 1); o.T.Add(rim + k); }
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
