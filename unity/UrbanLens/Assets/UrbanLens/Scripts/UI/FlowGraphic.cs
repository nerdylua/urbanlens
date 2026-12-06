using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.4 change-flow chart: ribbons from 2018 classes (left) to 2025 classes (right), widths linear in cell
    /// count on one scale. Each ribbon has an interior part (solid) and a boundary-adjacent part (faint), stacked.
    /// Only changed cells are drawn; the unchanged diagonal is stated in text, as it would dwarf every flow.
    /// The ribbons grow left to right when shown.
    /// </summary>
    public class FlowGraphic : MaskableGraphic
    {
        public struct Flow { public int From, To; public float Interior, Boundary; public Color Color; }

        public readonly List<Flow> Flows = new();
        public float Scale;          // pixels per cell
        public float NodeWidth = 8f, Gap = 10f, MinPx = 1f;
        public Color[] NodeColors = new Color[3];
        public bool InteriorOnly;
        public float Progress = 1f;
        public readonly float[] LeftY = new float[3], RightY = new float[3], LeftH = new float[3], RightH = new float[3];

        private float t = 1f;
        protected override void OnEnable() { base.OnEnable(); t = 0f; }

        private void Update()
        {
            if (t >= 1f) return;
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / 1.1f);
            Progress = 1f - (1f - t) * (1f - t) * (1f - t);
            SetVerticesDirty();
        }

        private float W(Flow f) => Mathf.Max(MinPx, ((InteriorOnly ? 0 : f.Boundary) + f.Interior) * Scale);

        /// <summary>Node layout (top-down, from the rect top), so labels can be placed by the builder.</summary>
        public void Layout()
        {
            var r = rectTransform.rect;
            for (int side = 0; side < 2; side++)
            {
                float y = 0;
                var ys = side == 0 ? LeftY : RightY; var hs = side == 0 ? LeftH : RightH;
                for (int n = 0; n < 3; n++)
                {
                    float h = 0;
                    foreach (var f in Flows) if ((side == 0 ? f.From : f.To) == n) h += W(f);
                    ys[n] = y; hs[n] = h; y += h + Gap;
                }
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Layout();
            var r = rectTransform.rect;
            float x0 = r.xMin + NodeWidth, x1 = r.xMax - NodeWidth, top = r.yMax;
            // Nodes.
            for (int n = 0; n < 3; n++)
            {
                Quad(vh, r.xMin, top - LeftY[n] - LeftH[n], r.xMin + NodeWidth, top - LeftY[n], NodeColors[n]);
                Quad(vh, r.xMax - NodeWidth, top - RightY[n] - RightH[n], r.xMax, top - RightY[n], NodeColors[n]);
            }
            // Ribbons, stacked in flow order on both sides.
            var lo = new float[3]; var ro = new float[3];
            foreach (var f in Flows)
            {
                float wi = Mathf.Max(f.Interior * Scale, f.Interior > 0 ? MinPx * 0.5f : 0f), wb = InteriorOnly ? 0f : f.Boundary * Scale;
                float tot = Mathf.Max(MinPx, wi + wb);
                float ya = top - LeftY[f.From] - lo[f.From], yb = top - RightY[f.To] - ro[f.To];
                // interior part first (top of the ribbon), then boundary
                Ribbon(vh, x0, ya, x1, yb, Mathf.Min(wi, tot), new Color(f.Color.r, f.Color.g, f.Color.b, 0.85f));
                if (wb > 0) Ribbon(vh, x0, ya - wi, x1, yb - wi, wb, new Color(f.Color.r, f.Color.g, f.Color.b, 0.28f));
                lo[f.From] += tot; ro[f.To] += tot;
            }
        }

        private void Ribbon(VertexHelper vh, float xa, float ya, float xb, float yb, float w, Color c)
        {
            if (w <= 0) return;
            const int N = 28;
            int start = vh.currentVertCount;
            float xEnd = Mathf.Lerp(xa, xb, Progress);
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, x = Mathf.Lerp(xa, xEnd, u);
                float s = Mathf.InverseLerp(xa, xb, x);
                float k = s * s * (3 - 2 * s);
                float y = Mathf.Lerp(ya, yb, k);
                Vert(vh, x, y, c); Vert(vh, x, y - w, c);
                if (i > 0) { int a = start + (i - 1) * 2; vh.AddTriangle(a, a + 2, a + 1); vh.AddTriangle(a + 1, a + 2, a + 3); }
            }
        }

        private void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color c)
        {
            int s = vh.currentVertCount;
            Vert(vh, x0, y0, c); Vert(vh, x0, y1, c); Vert(vh, x1, y1, c); Vert(vh, x1, y0, c);
            vh.AddTriangle(s, s + 1, s + 2); vh.AddTriangle(s + 2, s + 3, s);
        }

        private static void Vert(VertexHelper vh, float x, float y, Color c)
        {
            var v = UIVertex.simpleVert;
            v.position = new Vector3(x, y); v.color = c;
            vh.AddVert(v);
        }
    }
}
