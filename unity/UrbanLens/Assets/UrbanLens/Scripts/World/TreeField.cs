using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// GPU-instanced display trees from trees.bytes (pipeline/phase2/prepare_trees.py).
    /// Density follows per-year Sentinel-2 NDVI; placement inside each 10 m pixel is illustrative.
    /// Three distance LODs: near mesh, mid mesh, far impostor (two crossed cards + a top card). LOD lists are rebuilt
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
        [SerializeField] private float topCardHeight = 13f;         // horizontal card, mid-canopy
        [SerializeField] private Vector2 topCardOffset = new Vector2(0.71f, -0.38f); // top-view bake centre (Unity x, z)

        [System.Serializable]
        public class Species
        {
            public string name;
            [Tooltip("Relative share of trees (hash-picked per tree position). The base species above uses baseWeight.")]
            public float weight = 1f;
            public Mesh lodNear; public Material[] lodNearMaterials;
            public Mesh lodMid; public Material[] lodMidMaterials;
            public Material impostorMaterial;
            public float impostorSize = 15f, impostorCenter = 7.5f, topCardHeight = 9f;
            public Vector2 topCardOffset;
            [HideInInspector] public Mesh impostorMesh;
            [System.NonSerialized] public List<Matrix4x4> near = new(), mid = new(), far = new();
        }

        [Header("Species mix (ILLUSTRATIVE: species are unknown from the data; picked by a hash of position)")]
        [SerializeField] private float baseWeight = 0.5f;
        [SerializeField] private Species[] extraSpecies = new Species[0];

        [Header("LOD distances: near/mid come from Core.QualityTier (per render tier)")]
        [SerializeField] private float maxDistance = 40000f;
        [SerializeField] private bool castShadows = true;
        [Tooltip("Draw every instance with the impostor cards (ground cover: no mesh LODs).")]
        [SerializeField] private bool impostorOnly;
        [SerializeField] private bool impostorShadows;

        private const float CellSize = 250f;                 // spatial grid, used when maxDistance is small
        private Dictionary<long, List<int>> grid;

        private struct Tree { public Vector3 Pos; public float Scale; public float Rot; public byte Flags; }
        private Tree[] trees;
        private Mesh impostorMesh;
        private readonly List<Matrix4x4> near = new(), mid = new(), far = new();
        private Vector3 lastCamPos = new Vector3(float.NaN, 0, 0);
        private int lastYearMask = -1;
        private int lastFrontVersion = -1;
        private Core.QualityTier.Tier lastTier;
        private float lastExaggeration = -1f;

        public int YearMask { get; set; } = 2; // bit0 = 2018, bit1 = 2025
        public int VisibleCount { get; private set; }

        private void OnEnable()
        {
            impostorMesh = BuildImpostorMesh(impostorSize, impostorCenter, topCardHeight, topCardOffset);
            foreach (var sp in extraSpecies)
            {
                sp.impostorMesh = BuildImpostorMesh(sp.impostorSize, sp.impostorCenter, sp.topCardHeight, sp.topCardOffset);
                sp.near ??= new(); sp.mid ??= new(); sp.far ??= new();
            }
            Load();
        }

        private void OnDisable()
        {
            if (impostorMesh != null) DestroyImmediate(impostorMesh);
            foreach (var sp in extraSpecies) if (sp.impostorMesh != null) DestroyImmediate(sp.impostorMesh);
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
            grid = null;
            if (maxDistance < 5000f)
            {
                grid = new Dictionary<long, List<int>>();
                for (int i = 0; i < n; i++)
                {
                    long key = Key(Mathf.FloorToInt(trees[i].Pos.x / CellSize), Mathf.FloorToInt(trees[i].Pos.z / CellSize));
                    if (!grid.TryGetValue(key, out var l)) grid[key] = l = new List<int>();
                    l.Add(i);
                }
            }
        }

        private static long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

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
            if (float.IsNaN(lastCamPos.x) || (cp - lastCamPos).sqrMagnitude > 25f || lastYearMask != YearMask || lastTier != Core.QualityTier.Current
                || (lastFrontVersion != YearFront.Version && (YearFront.Active || lastFrontVersion >= 0)))
                Rebucket(cp);

            Draw(lodNear, lodNearMaterials, near, castShadows);
            Draw(lodMid, lodMidMaterials, mid, castShadows && Core.QualityTier.TreeMidShadows);
            if (impostorMaterial != null) Draw(impostorMesh, new[] { impostorMaterial }, far, impostorShadows);
            foreach (var sp in extraSpecies)
            {
                Draw(sp.lodNear, sp.lodNearMaterials, sp.near, castShadows);
                Draw(sp.lodMid != null ? sp.lodMid : sp.lodNear, sp.lodMid != null ? sp.lodMidMaterials : sp.lodNearMaterials, sp.mid,
                     castShadows && Core.QualityTier.TreeMidShadows);
                if (sp.impostorMaterial != null) Draw(sp.impostorMesh, new[] { sp.impostorMaterial }, sp.far, impostorShadows);
            }
        }

        private void Rebucket(Vector3 cp)
        {
            near.Clear(); mid.Clear(); far.Clear();
            foreach (var sp in extraSpecies) { sp.near.Clear(); sp.mid.Clear(); sp.far.Clear(); }
            var lod = Core.QualityTier.TreeLodDistances;
            float n2 = lod.x * lod.x, m2 = lod.y * lod.y, x2 = maxDistance * maxDistance;
            float total = baseWeight; foreach (var sp in extraSpecies) total += sp.weight;
            int count = 0;
            IEnumerable<int> candidates = grid != null ? GridRange(cp) : AllIndices();
            foreach (int ti in candidates)
            {
                var t = trees[ti];
                float grow = 1f;
                if (YearFront.Active)
                {
                    // Year front (Phase 4.3/4.4): trees present in only one year grow or shrink across the front.
                    float y = YearFront.Year01(t.Pos.x);
                    grow = ((t.Flags & 1) != 0 ? 1f - y : 0f) + ((t.Flags & 2) != 0 ? y : 0f);
                    grow = grow * grow * (3f - 2f * grow);
                    if (grow < 0.02f) continue;
                }
                else if ((t.Flags & YearMask) == 0) continue;
                float d2 = (t.Pos - cp).sqrMagnitude;
                if (d2 > x2) continue;
                var m = Matrix4x4.TRS(t.Pos, Quaternion.Euler(0, t.Rot, 0), Vector3.one * (t.Scale * grow));
                // Stable per-tree species pick (same tree keeps its species across years and frames).
                float h = Mathf.Abs(Mathf.Sin(t.Pos.x * 12.9898f + t.Pos.z * 78.233f) * 43758.5453f) % 1f * total;
                Species sp = null;
                if (h >= baseWeight)
                {
                    float acc = baseWeight;
                    foreach (var e in extraSpecies) { acc += e.weight; if (h < acc) { sp = e; break; } }
                    sp ??= extraSpecies[extraSpecies.Length - 1];
                }
                var nl = sp != null ? sp.near : near; var ml = sp != null ? sp.mid : mid; var fl = sp != null ? sp.far : far;
                if (impostorOnly) fl.Add(m);
                else if (d2 < n2) nl.Add(m);
                else if (d2 < m2) ml.Add(m);
                else fl.Add(m);
                count++;
            }
            VisibleCount = count;
            lastCamPos = cp; lastYearMask = YearMask; lastTier = Core.QualityTier.Current;
            lastFrontVersion = YearFront.Active ? YearFront.Version : -1;
        }

        private IEnumerable<int> AllIndices() { for (int i = 0; i < trees.Length; i++) yield return i; }

        private IEnumerable<int> GridRange(Vector3 cp)
        {
            int x0 = Mathf.FloorToInt((cp.x - maxDistance) / CellSize), x1 = Mathf.FloorToInt((cp.x + maxDistance) / CellSize);
            int z0 = Mathf.FloorToInt((cp.z - maxDistance) / CellSize), z1 = Mathf.FloorToInt((cp.z + maxDistance) / CellSize);
            for (int cx = x0; cx <= x1; cx++)
                for (int cz = z0; cz <= z1; cz++)
                    if (grid.TryGetValue(Key(cx, cz), out var l))
                        foreach (int i in l) yield return i;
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

        /// <summary>
        /// Impostor: two crossed vertical cards plus one horizontal card for views from above (impostor atlas
        /// quadrants: front TL, side TR, top BL; see pipeline/phase3/prep_impostor.py). Each card carries
        /// normal = facing direction and tangent = image-right with w so that cross(N, T) * w = image-up,
        /// because the atlas normals are stored in that card frame. Axes follow the FBX import (Unity = -x, z, -y of Blender).
        /// </summary>
        private static Mesh BuildImpostorMesh(float size, float centre, float topHeight, Vector2 topOffset)
        {
            float h = size * 0.5f, c = centre;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var n = new List<Vector3>();
            var tg = new List<Vector4>(); var tri = new List<int>();
            void Card(Vector3 centre, Vector3 right, Vector3 up, Vector3 normal, Vector2 uvMin)
            {
                int s = v.Count;
                v.Add(centre - right * h - up * h); v.Add(centre + right * h - up * h);
                v.Add(centre - right * h + up * h); v.Add(centre + right * h + up * h);
                uv.Add(uvMin); uv.Add(uvMin + new Vector2(0.5f, 0)); uv.Add(uvMin + new Vector2(0, 0.5f)); uv.Add(uvMin + new Vector2(0.5f, 0.5f));
                float w = Vector3.Dot(Vector3.Cross(normal, right), up) >= 0 ? 1f : -1f;
                for (int k = 0; k < 4; k++) { n.Add(normal); tg.Add(new Vector4(right.x, right.y, right.z, w)); }
                tri.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
            }
            Card(new Vector3(0, c, 0), Vector3.left, Vector3.up, Vector3.forward, new Vector2(0f, 0.5f));    // front
            Card(new Vector3(0, c, 0), Vector3.back, Vector3.up, Vector3.left, new Vector2(0.5f, 0.5f));     // side
            Card(new Vector3(topOffset.x, topHeight, topOffset.y), Vector3.left, Vector3.back, Vector3.up, new Vector2(0f, 0f)); // top
            var m = new Mesh { name = "TreeImpostor", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTangents(tg); m.SetTriangles(tri, 0); m.RecalculateBounds();
            return m;
        }
    }
}
