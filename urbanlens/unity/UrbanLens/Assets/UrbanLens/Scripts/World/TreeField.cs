using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// GPU-instanced display trees from trees.bytes (pipeline/phase2/prepare_trees.py).
    /// Density follows per-year Sentinel-2 NDVI; placement inside each 10 m pixel is illustrative.
    /// Three distance LODs: near mesh, mid mesh, far crossed-quad impostor. LOD lists are rebuilt
    /// when the camera moves, then drawn with Graphics.RenderMeshInstanced every frame.
    /// </summary>
    [ExecuteAlways]
    public class TreeField : MonoBehaviour
    {
        [SerializeField] private TextAsset treeBytes;
        [SerializeField] private UrbanLensWorld world;

        [Header("Meshes (submeshes are mapped to materials by index)")]
        [SerializeField] private Mesh lodNear;
        [SerializeField] private Material[] lodNearMaterials;
        [SerializeField] private Mesh lodMid;
        [SerializeField] private Material[] lodMidMaterials;
        [SerializeField] private Material impostorMaterial;
        [SerializeField] private float impostorSize = 24.9f;        // impostor_meta.json ortho_size_m
        [SerializeField] private float impostorCenter = 9.73f;      // impostor_meta.json center_height_m

        [Header("LOD distances: near/mid come from Core.QualityTier (per render tier)")]
        [SerializeField] private float maxDistance = 40000f;
        [SerializeField] private bool castShadows = true;

        private struct Tree { public Vector3 Pos; public float Scale; public float Rot; public byte Flags; }
        private Tree[] trees;
        private Mesh impostorMesh;
        private readonly List<Matrix4x4> near = new(), mid = new(), far = new();
        private Vector3 lastCamPos = new Vector3(float.NaN, 0, 0);
        private int lastYearMask = -1;
        private Core.QualityTier.Tier lastTier;
        private float lastExaggeration = -1f;

        public int YearMask { get; set; } = 2; // bit0 = 2018, bit1 = 2025
        public int VisibleCount { get; private set; }

        private void OnEnable()
        {
            impostorMesh = BuildImpostorMesh();
            Load();
        }

        private void OnDisable()
        {
            if (impostorMesh != null) DestroyImmediate(impostorMesh);
        }

        private void Load()
        {
            trees = null;
            if (treeBytes == null) return;
            using var br = new BinaryReader(new MemoryStream(treeBytes.bytes));
            int n = br.ReadInt32();
            trees = new Tree[n];
            for (int i = 0; i < n; i++)
            {
                float x = br.ReadSingle(), z = br.ReadSingle();
                var w = GeoGrid.LocalToWorld(x, z);
                trees[i] = new Tree { Pos = new Vector3(w.x, 0, w.y), Scale = br.ReadSingle(), Rot = br.ReadSingle(), Flags = br.ReadByte() };
            }
            lastExaggeration = -1f;
        }

        private void SnapToTerrain()
        {
            var t = world != null ? world.Terrain : null;
            if (t == null || trees == null) return;
            for (int i = 0; i < trees.Length; i++)
                trees[i].Pos.y = t.HeightAt(trees[i].Pos.x, trees[i].Pos.z) - 0.3f;
            lastExaggeration = t.Exaggeration;
        }

        private void Update()
        {
            if (trees == null || world == null || world.Terrain == null) return;
            if (!Mathf.Approximately(lastExaggeration, world.Terrain.Exaggeration)) { SnapToTerrain(); lastCamPos.x = float.NaN; }

            var cam = Application.isPlaying ? UnityEngine.Camera.main : null;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (cam == null) return;

            Vector3 cp = cam.transform.position;
            if (float.IsNaN(lastCamPos.x) || (cp - lastCamPos).sqrMagnitude > 25f || lastYearMask != YearMask || lastTier != Core.QualityTier.Current)
                Rebucket(cp);

            Draw(lodNear, lodNearMaterials, near, castShadows);
            Draw(lodMid, lodMidMaterials, mid, castShadows && Core.QualityTier.TreeMidShadows);
            if (impostorMaterial != null) Draw(impostorMesh, new[] { impostorMaterial }, far, false);
        }

        private void Rebucket(Vector3 cp)
        {
            near.Clear(); mid.Clear(); far.Clear();
            var lod = Core.QualityTier.TreeLodDistances;
            float n2 = lod.x * lod.x, m2 = lod.y * lod.y, x2 = maxDistance * maxDistance;
            foreach (var t in trees)
            {
                if ((t.Flags & YearMask) == 0) continue;
                float d2 = (t.Pos - cp).sqrMagnitude;
                if (d2 > x2) continue;
                var m = Matrix4x4.TRS(t.Pos, Quaternion.Euler(0, t.Rot, 0), Vector3.one * t.Scale);
                if (d2 < n2 && lodNear != null) near.Add(m);
                else if (d2 < m2 && lodMid != null) mid.Add(m);
                else far.Add(m);
            }
            VisibleCount = near.Count + mid.Count + far.Count;
            lastCamPos = cp; lastYearMask = YearMask; lastTier = Core.QualityTier.Current;
        }

        private void Draw(Mesh mesh, Material[] mats, List<Matrix4x4> list, bool shadows)
        {
            if (mesh == null || mats == null || list.Count == 0) return;
            for (int sub = 0; sub < mesh.subMeshCount && sub < mats.Length; sub++)
            {
                if (mats[sub] == null) continue;
                var rp = new RenderParams(mats[sub])
                {
                    shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                    receiveShadows = true,
                    worldBounds = new Bounds(Vector3.zero, new Vector3(20000, 4000, 20000))
                };
                for (int start = 0; start < list.Count; start += 1023)
                    Graphics.RenderMeshInstanced(rp, mesh, sub, list, Mathf.Min(1023, list.Count - start), start);
            }
        }

        /// <summary>Two crossed quads; UV left half = front view, right half = side view (impostor atlas).</summary>
        private Mesh BuildImpostorMesh()
        {
            float h = impostorSize * 0.5f, c = impostorCenter;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>(); var tri = new List<int>();
            void Quad(Vector3 right, float u0, float u1)
            {
                int s = v.Count;
                v.Add(-right * h + Vector3.up * (c - h)); v.Add(right * h + Vector3.up * (c - h));
                v.Add(-right * h + Vector3.up * (c + h)); v.Add(right * h + Vector3.up * (c + h));
                uv.Add(new Vector2(u0, 0)); uv.Add(new Vector2(u1, 0)); uv.Add(new Vector2(u0, 1)); uv.Add(new Vector2(u1, 1));
                for (int k = 0; k < 4; k++) n.Add(Vector3.up); // soft, sky-facing lighting for foliage cards
                tri.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
            }
            Quad(Vector3.right, 0f, 0.5f);
            Quad(Vector3.forward, 0.5f, 1f);
            var m = new Mesh { name = "TreeImpostor", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }
    }
}
