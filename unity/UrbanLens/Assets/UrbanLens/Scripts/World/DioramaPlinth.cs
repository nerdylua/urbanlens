using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 3.8: the finished base the diorama stands on (presentation only). An ebonised-wood plinth with a
    /// chamfered top edge and a shadow-line foot, slightly larger than the model, plus a deeper apron on the south
    /// (front) side carrying the brass nameplate, true-north arrow and true-length scale bar
    /// (textures from pipeline/phase3/prep_plinth.py; the apron rect below must match that script).
    /// The model's cut-section walls (UrbanLensWorld skirt, UrbanLens/Strata) rise out of the plinth top.
    /// Generated geometry is not saved with the scene.
    /// </summary>
    [ExecuteAlways]
    public class DioramaPlinth : MonoBehaviour
    {
        [SerializeField] private UrbanLensWorld world;
        [SerializeField] private Material baseMaterial;
        [SerializeField] private Material apronMaterial;
        [Tooltip("Plinth height above the table (m). The strata walls show above it.")]
        [SerializeField] private float height = 120f;
        [SerializeField] private float overhang = 160f;     // west, east, north (prep_plinth.py OVERHANG)
        [SerializeField] private float apron = 900f;        // south (prep_plinth.py APRON)
        [SerializeField] private float chamfer = 25f;
        [SerializeField] private float woodTile = 1500f;    // prep_plinth.py WOOD_TILE

        private const float ModelHX = 4900f, ModelHZ = 4600f;   // GeoGrid half extents (prep_plinth.py MODEL_HX/HZ)
        private GameObject root;

        private void OnEnable() => Build();
        private void OnDisable() => Clear();

        [ContextMenu("Rebuild")]
        public void Build()
        {
            Clear();
            if (world == null || baseMaterial == null) return;
            root = new GameObject("Plinth (not saved)") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(transform, false);

            float b = world.BaseY, t = b + height;
            float x0 = -ModelHX - overhang, x1 = ModelHX + overhang, z0 = -ModelHZ - apron, z1 = ModelHZ + overhang;

            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            // Profile (outward offset, y) from the top edge down: chamfer, face, shadow-line step, foot.
            var prof = new[] { new Vector2(0, t), new Vector2(chamfer, t - chamfer), new Vector2(chamfer, b + 18f),
                               new Vector2(chamfer - 20f, b + 18f), new Vector2(chamfer - 20f, b) };
            // Sides: south (-z), east (+x), north (+z), west (-x); corners counter-clockwise seen from above.
            var dirs = new[] { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };
            for (int s = 0; s < 4; s++)
            {
                Vector3 dir = dirs[s], along = Vector3.Cross(Vector3.up, dir);   // along the side, left to right seen from outside
                for (int k = 0; k + 1 < prof.Length; k++)
                {
                    Vector2 p0 = prof[k], p1 = prof[k + 1];
                    Vector3 a0 = Corner(s, p0.x, x0, x1, z0, z1, p0.y), a1 = Corner((s + 1) % 4, p0.x, x0, x1, z0, z1, p0.y);
                    Vector3 c0 = Corner(s, p1.x, x0, x1, z0, z1, p1.y), c1 = Corner((s + 1) % 4, p1.x, x0, x1, z0, z1, p1.y);
                    Vector2 d = p1 - p0; Vector2 pn = new Vector2(-d.y, d.x).normalized;   // profile normal (out, up)
                    Vector3 nrm = (dir * pn.x + Vector3.up * pn.y).normalized;
                    Quad(v, n, uv, tri, a0, a1, c1, c0, nrm, p => new Vector2(Vector3.Dot(p, along), p.y) / woodTile);
                }
            }
            // Top: main slab (under and around the model) and the apron (separate material).
            float zApronBack = -ModelHZ;
            Quad(v, n, uv, tri, new Vector3(x0, t, zApronBack), new Vector3(x0, t, z1), new Vector3(x1, t, z1), new Vector3(x1, t, zApronBack),
                 Vector3.up, p => new Vector2(p.x, p.z) / woodTile);
            var baseMesh = new Mesh { name = "PlinthBase", hideFlags = HideFlags.DontSave };
            baseMesh.SetVertices(v); baseMesh.SetNormals(n); baseMesh.SetUVs(0, uv); baseMesh.SetTriangles(tri, 0);
            baseMesh.RecalculateTangents(); baseMesh.RecalculateBounds();
            Add("PlinthBase", baseMesh, baseMaterial, true);

            if (apronMaterial != null)
            {
                v.Clear(); n.Clear(); uv.Clear(); tri.Clear();
                float hx = ModelHX + overhang;
                Quad(v, n, uv, tri, new Vector3(x0, t, z0), new Vector3(x0, t, zApronBack), new Vector3(x1, t, zApronBack), new Vector3(x1, t, z0),
                     Vector3.up, p => new Vector2((p.x + hx) / (2 * hx), (p.z - z0) / apron));
                var am = new Mesh { name = "PlinthApron", hideFlags = HideFlags.DontSave };
                am.SetVertices(v); am.SetNormals(n); am.SetUVs(0, uv); am.SetTriangles(tri, 0);
                am.RecalculateTangents(); am.RecalculateBounds();
                Add("PlinthApron", am, apronMaterial, false);
            }
        }

        /// <summary>Corner i of the top rectangle (0 SW, 1 SE, 2 NE, 3 NW), pushed out by `off` on both axes.</summary>
        private static Vector3 Corner(int i, float off, float x0, float x1, float z0, float z1, float y) => i switch
        {
            0 => new Vector3(x0 - off, y, z0 - off),
            1 => new Vector3(x1 + off, y, z0 - off),
            2 => new Vector3(x1 + off, y, z1 + off),
            _ => new Vector3(x0 - off, y, z1 + off),
        };

        private static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tri,
                                 Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, System.Func<Vector3, Vector2> map)
        {
            int s = v.Count;
            foreach (var p in new[] { a, b, c, d }) { v.Add(p); n.Add(nrm); uv.Add(map(p)); }
            // Unity (left-handed): a clockwise triangle seen from the front has Cross(b - a, c - a) towards the viewer.
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) > 0;
            if (front) { tri.Add(s); tri.Add(s + 1); tri.Add(s + 2); tri.Add(s); tri.Add(s + 2); tri.Add(s + 3); }
            else { tri.Add(s); tri.Add(s + 2); tri.Add(s + 1); tri.Add(s); tri.Add(s + 3); tri.Add(s + 2); }
        }

        private void Add(string name, Mesh mesh, Material mat, bool shadows)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        private void Clear()
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) DestroyImmediate(mf.sharedMesh);
            DestroyImmediate(root);
            root = null;
        }
    }
}
