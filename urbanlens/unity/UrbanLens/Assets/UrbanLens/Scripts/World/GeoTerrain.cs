using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// Terrain surface built from the REAL Copernicus GLO-30 DEM (resampled to the 10 m ward grid
    /// by pipeline/phase2/fetch_dem.py). Heights are metres above the lowest DEM value, multiplied
    /// by a display exaggeration. Also builds the diorama "skirt" (vertical sides and base) and
    /// draped copies of the surface for the classification overlays.
    /// </summary>
    public class GeoTerrain
    {
        public float MinElevationM { get; private set; }
        public float MaxElevationM { get; private set; }
        public float Exaggeration { get; private set; } = 1f;

        private readonly float[] dem; // row 0 = north
        private readonly int step;

        public GeoTerrain(byte[] demBytes, int step)
        {
            if (demBytes == null || demBytes.Length != GeoGrid.Rows * GeoGrid.Cols * 4)
                throw new ArgumentException("dem_10m.f32.bytes has the wrong size");
            dem = new float[GeoGrid.Rows * GeoGrid.Cols];
            Buffer.BlockCopy(demBytes, 0, dem, 0, demBytes.Length);
            MinElevationM = float.MaxValue; MaxElevationM = float.MinValue;
            foreach (var v in dem) { MinElevationM = Mathf.Min(MinElevationM, v); MaxElevationM = Mathf.Max(MaxElevationM, v); }
            this.step = Mathf.Max(1, step);
        }

        public void SetExaggeration(float e) => Exaggeration = Mathf.Max(0.1f, e);

        /// <summary>DEM elevation in metres a.s.l. at world XZ (bilinear, clamped to the grid).</summary>
        public float ElevationAt(float x, float z)
        {
            float c = (x + GeoGrid.WidthM * 0.5f) / GeoGrid.Cell - 0.5f;
            float r = (GeoGrid.HeightM * 0.5f - z) / GeoGrid.Cell - 0.5f;
            c = Mathf.Clamp(c, 0, GeoGrid.Cols - 1.001f);
            r = Mathf.Clamp(r, 0, GeoGrid.Rows - 1.001f);
            int c0 = (int)c, r0 = (int)r;
            float fc = c - c0, fr = r - r0;
            float a = dem[r0 * GeoGrid.Cols + c0], b = dem[r0 * GeoGrid.Cols + c0 + 1];
            float d = dem[(r0 + 1) * GeoGrid.Cols + c0], e = dem[(r0 + 1) * GeoGrid.Cols + c0 + 1];
            return Mathf.Lerp(Mathf.Lerp(a, b, fc), Mathf.Lerp(d, e, fc), fr);
        }

        /// <summary>World Y of the terrain surface at world XZ.</summary>
        public float HeightAt(float x, float z) => (ElevationAt(x, z) - MinElevationM) * Exaggeration;

        /// <summary>
        /// World Y of the rendered surface mesh (BuildSurface triangulation at this terrain's step), so draped
        /// ribbons can sit a few centimetres above it without dipping under between DEM samples.
        /// </summary>
        public float SurfaceHeightAt(float x, float z)
        {
            int nc = (GeoGrid.Cols - 1) / step + 1, nr = (GeoGrid.Rows - 1) / step + 1;
            float gc = ((x + GeoGrid.WidthM * 0.5f) / GeoGrid.Cell - 0.5f) / step;
            float gr = ((GeoGrid.HeightM * 0.5f - z) / GeoGrid.Cell - 0.5f) / step;
            gc = Mathf.Clamp(gc, 0, nc - 1.001f); gr = Mathf.Clamp(gr, 0, nr - 1.001f);
            int i = (int)gc, j = (int)gr;
            float fc = gc - i, fr = gr - j;
            float H(int ii, int jj)
            {
                int c = Mathf.Min(ii * step, GeoGrid.Cols - 1), r = Mathf.Min(jj * step, GeoGrid.Rows - 1);
                return (dem[r * GeoGrid.Cols + c] - MinElevationM) * Exaggeration;
            }
            float a = H(i, j), b = H(i + 1, j), c0 = H(i, j + 1), d = H(i + 1, j + 1);
            return fc + fr <= 1f
                ? a + (b - a) * fc + (c0 - a) * fr
                : d + (c0 - d) * (1f - fc) + (b - d) * (1f - fr);
        }

        /// <summary>Surface mesh over the full bounding box, optionally lifted by <paramref name="lift"/> metres.</summary>
        public Mesh BuildSurface(string name, float lift = 0f)
        {
            int nc = (GeoGrid.Cols - 1) / step + 1;
            int nr = (GeoGrid.Rows - 1) / step + 1;
            var verts = new Vector3[nc * nr];
            var uvs = new Vector2[nc * nr];
            for (int j = 0; j < nr; j++)
            {
                int r = Mathf.Min(j * step, GeoGrid.Rows - 1);
                float z = GeoGrid.HeightM * 0.5f - (r + 0.5f) * GeoGrid.Cell;
                for (int i = 0; i < nc; i++)
                {
                    int c = Mathf.Min(i * step, GeoGrid.Cols - 1);
                    float x = -GeoGrid.WidthM * 0.5f + (c + 0.5f) * GeoGrid.Cell;
                    float y = (dem[r * GeoGrid.Cols + c] - MinElevationM) * Exaggeration + lift;
                    verts[j * nc + i] = new Vector3(x, y, z);
                    uvs[j * nc + i] = GeoGrid.WorldToUV(x, z);
                }
            }
            var tris = new int[(nc - 1) * (nr - 1) * 6];
            int t = 0;
            for (int j = 0; j < nr - 1; j++)
                for (int i = 0; i < nc - 1; i++)
                {
                    int a = j * nc + i, b = a + 1, c = a + nc, d = c + 1; // j grows southwards
                    tris[t++] = a; tris[t++] = b; tris[t++] = c;
                    tris[t++] = b; tris[t++] = d; tris[t++] = c;
                }
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.vertices = verts; m.uv = uvs; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Diorama sides: vertical walls from the surface edge down to <paramref name="baseDepth"/> metres
        /// below zero, plus a bottom face. UV.y = metres below the surface (for strata textures).
        /// </summary>
        public Mesh BuildSkirt(float baseDepth)
        {
            var v = new System.Collections.Generic.List<Vector3>();
            var uv = new System.Collections.Generic.List<Vector2>();
            var tri = new System.Collections.Generic.List<int>();
            float hw = GeoGrid.WidthM * 0.5f - GeoGrid.Cell * 0.5f, hh = GeoGrid.HeightM * 0.5f - GeoGrid.Cell * 0.5f;
            Vector3[] corners = { new Vector3(-hw, 0, hh), new Vector3(hw, 0, hh), new Vector3(hw, 0, -hh), new Vector3(-hw, 0, -hh) };
            float along = 0f;
            for (int s = 0; s < 4; s++)
            {
                Vector3 p0 = corners[s], p1 = corners[(s + 1) % 4];
                float len = Vector3.Distance(p0, p1);
                int n = Mathf.CeilToInt(len / (GeoGrid.Cell * step));
                int start = v.Count;
                for (int k = 0; k <= n; k++)
                {
                    Vector3 p = Vector3.Lerp(p0, p1, k / (float)n);
                    float top = HeightAt(p.x, p.z);
                    float u = (along + len * k / n);
                    v.Add(new Vector3(p.x, top, p.z)); uv.Add(new Vector2(u, 0));
                    v.Add(new Vector3(p.x, -baseDepth, p.z)); uv.Add(new Vector2(u, top + baseDepth));
                }
                for (int k = 0; k < n; k++)
                {
                    int a = start + k * 2;
                    // Outward-facing walls (corners run clockwise seen from above).
                    tri.Add(a); tri.Add(a + 1); tri.Add(a + 2);
                    tri.Add(a + 1); tri.Add(a + 3); tri.Add(a + 2);
                }
                along += len;
            }
            int b0 = v.Count;
            foreach (var c in corners) { v.Add(new Vector3(c.x, -baseDepth, c.z)); uv.Add(Vector2.zero); }
            tri.Add(b0); tri.Add(b0 + 2); tri.Add(b0 + 1); tri.Add(b0); tri.Add(b0 + 3); tri.Add(b0 + 2);

            var m = new Mesh { name = "DioramaSkirt", indexFormat = IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
