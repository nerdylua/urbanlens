using UnityEngine;
using UnityEngine.InputSystem;
using UrbanLens.Core;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 4.1: draws the classification layers as one hologram projected just above the terrain
    /// (UrbanLens/Hologram, one draped mesh, one class-packed texture per year from pipeline/phase4/prepare_holo.py).
    /// State comes from StudyAreaManager (year, per-class visibility and opacity, combined overlay), so the
    /// dashboard and hotkeys keep working; the old per-class quads are kept as state holders but not drawn.
    /// H cycles the styling (glass / scan / pixel). Play Mode only; generated objects are not saved.
    /// </summary>
    public class HologramField : MonoBehaviour
    {
        public enum Style { Glass = 0, Scan = 1, Pixel = 2 }

        private static readonly int ClassesId = Shader.PropertyToID("_Classes");
        private static readonly int VisibleId = Shader.PropertyToID("_Visible");
        private static readonly int StyleId = Shader.PropertyToID("_Style");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");
        private static readonly int ChangeId = Shader.PropertyToID("_Change");
        private static readonly int ChangeVisId = Shader.PropertyToID("_ChangeVis");
        private static readonly int LensId = Shader.PropertyToID("_Lens");

        [SerializeField] private UrbanLensWorld world;
        [SerializeField] private StudyAreaManager manager;
        [SerializeField] private Material material;
        [SerializeField] private Texture2D classes2018;
        [SerializeField] private Texture2D classes2025;
        [Tooltip("holo_change.png from pipeline/phase4/prepare_change.py.")]
        [SerializeField] private Texture2D change;
        [Tooltip("Height of the projection above the terrain surface (m).")]
        [SerializeField] private float lift = 4f;
        [Tooltip("Mesh vertex spacing (m). The texture is read per 10 m cell in the shader, so this only affects how closely the sheet follows the relief.")]
        [SerializeField] private float spacing = 20f;
        [SerializeField] private Style style = Style.Glass;

        private GeoTerrain builtFor;
        private MeshRenderer holo;
        private MaterialPropertyBlock block;

        private Vector4 lens;   // (x, z, radius m, on): DataLens

        public Style CurrentStyle => style;
        public Vector4 Lens => lens;
        /// <summary>holo_change.png (readable since Phase 5.5): R = 2018 class x 85, G = 2025 class x 85, B = 255 if a changed cell is boundary-adjacent.</summary>
        public Texture2D ChangeTexture => change;

        /// <summary>Data lens (Phase 5): the data is drawn only inside the circle. Styling only; which cells are
        /// lit inside it is unchanged.</summary>
        public void SetLens(Vector4 l)
        {
            if (l == lens) return;
            bool onChanged = (l.w > 0.5f) != (lens.w > 0.5f) || (l.z < 0f) != (lens.z < 0f);
            lens = l;
            if (holo == null) return;
            if (onChanged) { Apply(); return; }
            block ??= new MaterialPropertyBlock();
            holo.GetPropertyBlock(block);
            block.SetVector(LensId, lens);
            holo.SetPropertyBlock(block);
        }
        public Renderer Renderer => holo;

        private void OnEnable() { if (manager != null) manager.StateChanged += Apply; }
        private void OnDisable() { if (manager != null) manager.StateChanged -= Apply; }

        private void Update()
        {
            if (world != null && world.Terrain != null && world.Terrain != builtFor) Build();
            var kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame) SetStyle((Style)(((int)style + 1) % 3));
        }

        public void SetStyle(Style s) { style = s; Apply(); }

        /// <summary>Changes the projection height; the sheet is rebuilt next frame.</summary>
        public void SetLift(float metres) { lift = metres; builtFor = null; }

        private void Build()
        {
            builtFor = world.Terrain;
            if (holo == null)
            {
                var go = new GameObject("Hologram (not saved)") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>();
                holo = go.AddComponent<MeshRenderer>();
                holo.sharedMaterial = material;
                holo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                holo.receiveShadows = false;
            }
            var mf = holo.GetComponent<MeshFilter>();
            if (mf.sharedMesh != null) Destroy(mf.sharedMesh);
            mf.sharedMesh = BuildMesh(builtFor);
            HideLegacyLayers();
            if (classes2018 != null) Shader.SetGlobalTexture("_UL_Classes2018", classes2018);   // year front (YearFront.cs)
            if (classes2025 != null) Shader.SetGlobalTexture("_UL_Classes2025", classes2025);
            Apply();
        }

        /// <summary>Sheet over the full grid extent (cell edges, not centres), following the rendered terrain + lift.</summary>
        private Mesh BuildMesh(GeoTerrain t)
        {
            float hx = GeoGrid.WidthM * 0.5f, hz = GeoGrid.HeightM * 0.5f;
            int nx = Mathf.CeilToInt(GeoGrid.WidthM / spacing) + 1, nz = Mathf.CeilToInt(GeoGrid.HeightM / spacing) + 1;
            var v = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = Mathf.Min(-hx + i * spacing, hx), z = Mathf.Min(-hz + j * spacing, hz);
                    v[j * nx + i] = new Vector3(x, t.SurfaceHeightAt(x, z) + lift, z);
                }
            var tri = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;   // j grows northwards; faces up
                    tri[k++] = a; tri[k++] = c; tri[k++] = b;
                    tri[k++] = b; tri[k++] = c; tri[k++] = d;
                }
            var m = new Mesh { name = "Hologram", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.vertices = v; m.triangles = tri; m.RecalculateBounds();
            return m;
        }

        private void HideLegacyLayers()
        {
            if (manager == null) return;
            foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass)))
            {
                var l = manager.GetLayer(c);
                if (l != null && l.TryGetComponent<Renderer>(out var r)) r.forceRenderingOff = true;
            }
            if (manager.CombinedObject != null && manager.CombinedObject.TryGetComponent<Renderer>(out var cr)) cr.forceRenderingOff = true;
        }

        private void Apply()
        {
            if (holo == null || manager == null) return;
            bool is2018 = manager.Year == OverlayLayerController.Year.Y2018;
            float Vis(LandCoverClass c)
            {
                if (manager.CombinedVisible) return 1f;
                var l = manager.GetLayer(c);
                return l != null && l.IsVisible ? l.Opacity / 0.85f : 0f;   // 0.85 = the layers' default opacity -> full hologram
            }
            var vis = new Vector4(Vis(LandCoverClass.BuiltUp), Vis(LandCoverClass.Vegetation), Vis(LandCoverClass.Water), 0);
            block ??= new MaterialPropertyBlock();
            holo.GetPropertyBlock(block);
            var tex = is2018 ? classes2018 : classes2025;
            if (tex != null) block.SetTexture(ClassesId, tex);
            block.SetVector(VisibleId, vis);
            block.SetFloat(StyleId, (int)style);
            var cv = manager.Change;
            bool changeOn = cv != StudyAreaManager.ChangeView.Off && change != null;
            block.SetFloat(ModeId, changeOn ? 1f : 0f);
            if (change != null) block.SetTexture(ChangeId, change);
            block.SetVector(ChangeVisId, new Vector4(1, 1, 1, cv == StudyAreaManager.ChangeView.InteriorOnly ? 0 : 1));
            block.SetVector(LensId, lens);
            holo.SetPropertyBlock(block);
            bool lensOn = lens.w > 0.5f, lensHidden = lensOn && lens.z < 0f;   // hidden lens (lookdev): nothing to draw
            holo.enabled = !lensHidden && (changeOn || vis.x + vis.y + vis.z > 0 || lensOn);   // an empty lens still shows its ring
        }
    }
}
