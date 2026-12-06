using System.Collections.Generic;
using UnityEngine;
using UrbanLens.Core;

namespace UrbanLens.World
{
    /// <summary>
    /// Builds the real-data scene base at load time (1 unit = 1 m, ward bbox centred on the origin):
    /// DEM terrain with the Sentinel-2 true-colour image, diorama sides, Overture buildings and roads,
    /// and drapes the classification layers onto the terrain. Generated objects are never saved into
    /// the scene (HideFlags.DontSave), so the scene file stays small and the data files stay the source.
    /// </summary>
    [ExecuteAlways]
    public class UrbanLensWorld : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int GroundMaskId = Shader.PropertyToID("_GroundMask");

        [Header("Data (Assets/UrbanLens/Data/Phase2)")]
        [SerializeField] private TextAsset demBytes;
        [SerializeField] private TextAsset buildingBytes;
        [SerializeField] private TextAsset roadBytes;
        [Tooltip("Phase 5.0b: cells where roads are hidden in 2018 (pipeline/phase5/prepare_road_years.py).")]
        [SerializeField] private TextAsset roadNewCells;
        [Tooltip("water.bytes (pipeline/phase3/prepare_water.py): per-year water cells with DEM level.")]
        [SerializeField] private TextAsset waterBytes;
        [SerializeField] private Texture2D ground2018;
        [SerializeField] private Texture2D ground2025;
        [Tooltip("Class masks for the ground detail shader (R built-up, G vegetation, B water), per year.")]
        [SerializeField] private Texture2D groundMask2018;
        [SerializeField] private Texture2D groundMask2025;

        [Header("Materials")]
        [SerializeField] private Material groundMaterial;
        [SerializeField] private Material skirtMaterial;
        [SerializeField] private Material buildingMaterial;
        [SerializeField] private Material roadMaterial;
        [SerializeField] private Material railMaterial;
        [SerializeField] private Material waterMaterial;
        [SerializeField] private float waterLift = 0.2f;

        [Header("Build settings")]
        [SerializeField, Range(1, 8)] private int terrainStep = 2;
        [SerializeField, Range(1f, 5f)] private float exaggeration = 1.5f;
        [SerializeField] private float skirtDepth = 150f;
        [Tooltip("Screen height fraction above which a building chunk uses its detailed mesh (rooftop dressing).")]
        [SerializeField, Range(0.01f, 1f)] private float buildingDetailScreenHeight = 0.35f;
        [SerializeField, Range(1, 16)] private int buildingChunks = 8;
        [SerializeField] private bool buildInEditMode = true;

        [Header("Links to the existing visualisation")]
        [SerializeField] private StudyAreaManager manager;
        [SerializeField] private GameObject legacyGround;
        [SerializeField] private float overlayLift = 3f;
        [SerializeField] private TreeField trees;
        [SerializeField] private TreeField shrubs;   // ground cover (illustrative, NDVI-driven density)

        private Transform root;
        private Renderer groundRenderer;
        private Renderer water2018, water2025;
        private readonly List<Renderer> newBuildings = new List<Renderer>();
        private MaterialPropertyBlock block;
        private List<BuildingRecord> buildingCache;
        private List<RoadNetwork.Segment> roadCache;

        public GeoTerrain Terrain { get; private set; }
        public float Exaggeration => exaggeration;
        /// <summary>World y of the diorama's flat underside.</summary>
        public float BaseY => -skirtDepth;
        public bool IsBuilt => root != null;
        public int BuildingCount { get; private set; }
        public int NewBuildingCount { get; private set; }

        private void OnEnable()
        {
            if (!Application.isPlaying && !buildInEditMode) return;
            Build();
            if (manager != null) manager.StateChanged += ApplyState;
            YearFront.OnActiveChanged += ApplyState;
        }

        private void OnDisable()
        {
            if (manager != null) manager.StateChanged -= ApplyState;
            YearFront.OnActiveChanged -= ApplyState;
            Clear();
        }

        [ContextMenu("Rebuild")]
        public void Build()
        {
            Clear();
            if (demBytes == null) { Debug.LogError("[UrbanLens] UrbanLensWorld: DEM bytes not assigned."); return; }
            var sw = System.Diagnostics.Stopwatch.StartNew();

            Terrain = new GeoTerrain(demBytes.bytes, terrainStep);
            Terrain.SetExaggeration(exaggeration);

            var go = new GameObject("Generated World (not saved)") { hideFlags = HideFlags.DontSave };
            root = go.transform;
            root.SetParent(transform, false);

            groundRenderer = AddMesh("Terrain", Terrain.BuildSurface("TerrainSurface"), groundMaterial, true);
            AddMesh("DioramaSides", Terrain.BuildSkirt(skirtDepth), skirtMaterial, false);

            if (roadBytes != null)
            {
                roadCache ??= RoadNetwork.Load(roadBytes.bytes);
                var newCells = roadNewCells != null ? RoadNetwork.LoadNewCells(roadNewCells.bytes) : null;
                foreach (var m in RoadNetwork.Build(roadCache, c => c != RoadNetwork.RailClass, Terrain, 0.15f, 10f, "Roads", isNewCell: newCells))
                    AddMesh(m.name, m, roadMaterial, false, castShadows: false);
                if (newCells != null)
                    Debug.Log($"[UrbanLens] Roads: {RoadNetwork.LastNewM / 1000f:F1} of {RoadNetwork.LastTotalM / 1000f:F1} km hidden in 2018 " +
                              "(on cells not built-up in 2018 and built-up in 2025; derived from the classification).");
                foreach (var m in RoadNetwork.Build(roadCache, c => c == RoadNetwork.RailClass, Terrain, 0.35f, 10f, "Rail", shoulder: 1.4f))
                    AddMesh(m.name, m, railMaterial, false, castShadows: false);
            }

            if (waterBytes != null && waterMaterial != null)
            {
                var wm = BuildWater(waterBytes.bytes);
                water2018 = AddMesh("Water_2018", wm[0], waterMaterial, true);
                water2025 = AddMesh("Water_2025", wm[1], waterMaterial, true);
            }

            if (buildingBytes != null)
            {
                buildingCache ??= BuildingField.Load(buildingBytes.bytes);
                BuildingCount = buildingCache.Count;
                System.Func<BuildingRecord, bool> isPersistent = b => !b.InWard || b.Present2018;
                System.Func<BuildingRecord, bool> isNew = b => b.InWard && !b.Present2018;
                NewBuildingCount = 0;
                foreach (var b in buildingCache) if (isNew(b)) NewBuildingCount++;
                AddBuildingLods(isPersistent, "Buildings_Persistent", false);
                AddBuildingLods(isNew, "Buildings_NewSince2018", true);
            }

            if (Application.isPlaying) DrapeOverlays();
            // Both years for the year front (Phase 4.3/4.4; only read while the front is active).
            if (ground2018 != null) Shader.SetGlobalTexture("_UL_S2_2018", ground2018);
            if (ground2025 != null) Shader.SetGlobalTexture("_UL_S2_2025", ground2025);
            if (groundMask2018 != null) Shader.SetGlobalTexture("_UL_Mask_2018", groundMask2018);
            if (groundMask2025 != null) Shader.SetGlobalTexture("_UL_Mask_2025", groundMask2025);
            var nb = new MaterialPropertyBlock();
            foreach (var r in newBuildings) if (r != null) { r.GetPropertyBlock(nb); nb.SetFloat("_UL_New", 1f); r.SetPropertyBlock(nb); }
            ApplyState();
            Debug.Log($"[UrbanLens] World built in {sw.ElapsedMilliseconds} ms: DEM {Terrain.MinElevationM:F0}-{Terrain.MaxElevationM:F0} m, " +
                      $"{BuildingCount} buildings ({NewBuildingCount} in-ward not on 2018 built-up), x{exaggeration} relief.");
        }

        private float pendingExaggeration = -1f;
        private float pendingSince;

        /// <summary>Requests a new exaggeration; the rebuild runs once the value stops changing (slider drags).</summary>
        public void SetExaggeration(float value)
        {
            pendingExaggeration = Mathf.Clamp(value, 1f, 5f);
            pendingSince = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (pendingExaggeration < 0f || Time.realtimeSinceStartup - pendingSince < 0.35f) return;
            exaggeration = pendingExaggeration;
            pendingExaggeration = -1f;
            Build();
        }

        private void Clear()
        {
            newBuildings.Clear();
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null) DestroyImmediate(mf.sharedMesh);
            DestroyImmediate(root.gameObject);
            root = null;
        }

        /// <summary>
        /// Each building chunk gets a LODGroup: detailed mesh (parapets, rooftop stair rooms and tanks) when the
        /// chunk is large on screen, plain extrusions otherwise. Both have the same footprints and roof heights.
        /// </summary>
        private void AddBuildingLods(System.Func<BuildingRecord, bool> filter, string prefix, bool isNewSet)
        {
            var near = BuildingField.BuildChunks(buildingCache, filter, Terrain, buildingChunks, prefix, true);
            var far = BuildingField.BuildChunks(buildingCache, filter, Terrain, buildingChunks, prefix + "_Far", false);
            for (int i = 0; i < near.Count; i++)
            {
                var group = new GameObject(near[i].name + "_LOD") { hideFlags = HideFlags.DontSave };
                group.transform.SetParent(root, false);
                var r0 = AddMesh(near[i].name, near[i], buildingMaterial, false, true, group.transform);
                var r1 = AddMesh(far[i].name, far[i], buildingMaterial, false, true, group.transform);
                var lod = group.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(buildingDetailScreenHeight, new Renderer[] { r0 }), new LOD(0.0005f, new Renderer[] { r1 }) });
                lod.RecalculateBounds();
                if (isNewSet) { newBuildings.Add(r0); newBuildings.Add(r1); }
            }
        }

        /// <summary>
        /// Flat 10 m water cells (2018, 2025) at each body's DEM level, exaggerated like the terrain. UVs address the
        /// Sentinel-2 image and class mask, which give the colour and the soft shoreline in UrbanLens/Water.
        /// </summary>
        private Mesh[] BuildWater(byte[] bytes)
        {
            var result = new Mesh[2];
            using var br = new System.IO.BinaryReader(new System.IO.MemoryStream(bytes));
            for (int y = 0; y < 2; y++)
            {
                int n = br.ReadInt32();
                var v = new List<Vector3>(n * 4); var uv = new List<Vector2>(n * 4); var tri = new List<int>(n * 6);
                for (int i = 0; i < n; i++)
                {
                    float lx = br.ReadSingle(), lz = br.ReadSingle(), e = br.ReadSingle();
                    float h = (e - Terrain.MinElevationM) * exaggeration + waterLift;
                    int s = v.Count;
                    foreach (var (dx, dz) in new[] { (0f, 0f), (0f, GeoGrid.Cell), (GeoGrid.Cell, GeoGrid.Cell), (GeoGrid.Cell, 0f) })
                    {
                        var w = GeoGrid.LocalToWorld(lx + dx, lz + dz);
                        v.Add(new Vector3(w.x, h, w.y)); uv.Add(GeoGrid.WorldToUV(w.x, w.y));
                    }
                    tri.Add(s); tri.Add(s + 1); tri.Add(s + 2); tri.Add(s); tri.Add(s + 2); tri.Add(s + 3);
                }
                var m = new Mesh { name = y == 0 ? "Water_2018" : "Water_2025", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
                var nrm = new Vector3[v.Count]; for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
                m.normals = nrm; m.RecalculateBounds();
                result[y] = m;
            }
            return result;
        }

        private Renderer AddMesh(string name, Mesh mesh, Material mat, bool receiveOnly, bool castShadows = true, Transform parent = null)
        {
            mesh.hideFlags = HideFlags.DontSave;
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent != null ? parent : root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows && !receiveOnly
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Puts the existing classification layers on draped copies of the terrain (Play Mode only).</summary>
        private void DrapeOverlays()
        {
            if (manager == null) return;
            if (legacyGround != null) legacyGround.SetActive(false);
            // Phase 4: the hologram (HologramField) draws the layers from one mesh; skip the four legacy drapes.
            if (FindFirstObjectByType<HologramField>() != null) return;
            float lift = overlayLift;
            foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass)))
            {
                var layer = manager.GetLayer(c);
                if (layer == null) continue;
                var mesh = Terrain.BuildSurface($"Overlay_{c}", lift += 0.5f);
                mesh.hideFlags = HideFlags.DontSave;
                var t = layer.transform;
                t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                t.GetComponent<MeshFilter>().sharedMesh = mesh;
            }
            var combined = manager.CombinedObject;
            if (combined != null && combined.TryGetComponent<MeshFilter>(out var cmf))
            {
                var mesh = Terrain.BuildSurface("Overlay_Combined", lift + 0.5f);
                mesh.hideFlags = HideFlags.DontSave;
                var t = combined.transform;
                t.localPosition = Vector3.zero; t.localRotation = Quaternion.identity; t.localScale = Vector3.one;
                cmf.sharedMesh = mesh;
            }
        }

        private void ApplyState()
        {
            var year = manager != null ? manager.Year : OverlayLayerController.Year.Y2025;
            bool is2018 = year == OverlayLayerController.Year.Y2018;
            if (groundRenderer != null)
            {
                block ??= new MaterialPropertyBlock();
                groundRenderer.GetPropertyBlock(block);
                var tex = is2018 ? ground2018 : ground2025;
                if (tex != null) block.SetTexture(BaseMapId, tex);
                var mask = is2018 ? groundMask2018 : groundMask2025;
                if (mask != null) block.SetTexture(GroundMaskId, mask);
                groundRenderer.SetPropertyBlock(block);
            }
            Shader.SetGlobalFloat("_UL_Year", is2018 ? 0f : 1f);   // roads (and any shader) outside the year front
            bool front = YearFront.Active;   // year front: both years' renderers on, the shaders pick per side
            foreach (var r in newBuildings) if (r != null) r.enabled = !is2018 || front;
            foreach (var (r, on, tex, mask, wy) in new[] { (water2018, is2018, ground2018, groundMask2018, 0f), (water2025, !is2018, ground2025, groundMask2025, 1f) })
            {
                if (r == null) continue;
                r.enabled = on || front;
                block ??= new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetFloat("_UL_WaterYear", wy);
                if (tex != null) block.SetTexture(BaseMapId, tex);
                if (mask != null) block.SetTexture(GroundMaskId, mask);
                r.SetPropertyBlock(block);
            }
            if (trees != null) trees.YearMask = is2018 ? 1 : 2;
            if (shrubs != null) shrubs.YearMask = is2018 ? 1 : 2;
        }
    }
}
