using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using UrbanLens.Core;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 4.5: in-world hologram annotations (N toggles them).
    ///  - The ward boundary as a low glowing fence (data/study_area/study_area.geojson via
    ///    pipeline/phase4/prepare_annotations.py -> Data/annotations.json).
    ///  - Callouts on poles: classifier class areas 2018 -> 2025 (stats.json, read at runtime) at the ward centroid,
    ///    and the documented NDWI lake figures at the Vaderahalli quarry lake.
    /// No text is written here that is not in those files. Callouts face the camera, scale with distance and fade
    /// out in close-ups. Play Mode only; generated objects are not saved.
    /// </summary>
    public class Annotations : MonoBehaviour
    {
        [SerializeField] private UrbanLensWorld world;
        [SerializeField] private StudyAreaManager manager;
        [SerializeField] private TextAsset annotationsJson;
        [SerializeField] private Material lineMaterial;
        [SerializeField] private float fenceHeight = 45f;
        [SerializeField] private float lift = 2f;
        [Tooltip("Callouts fade out when the camera is closer than this to the model (m).")]
        [SerializeField] private float fadeNear = 700f;
        [SerializeField] private bool visible = true;

        private const int OverlayLayer = 8;   // "Annotations" (AgentScripts/Phase4Overlay.cs)

        private class Callout { public Vector3 Anchor; public Transform Panel; public LineRenderer Pole; public float Height; }

        private GeoTerrain builtFor;
        private Transform root;
        private readonly List<Callout> callouts = new List<Callout>();
        private Material panelMaterial;
        private MeshRenderer fenceRenderer;
        private MaterialPropertyBlock fenceBlock;

        public bool Visible { get => visible; set { visible = value; if (root != null) root.gameObject.SetActive(value); } }

        private void Update()
        {
            if (world != null && world.Terrain != null && world.Terrain != builtFor && manager != null && manager.Stats != null) Build();
            var kb = Keyboard.current;
            if (kb != null && kb.nKey.wasPressedThisFrame) Visible = !Visible;
            if (root != null && visible) Place();
        }

        private void Build()
        {
            builtFor = world.Terrain;
            if (root != null) Destroy(root.gameObject);
            callouts.Clear();
            root = new GameObject("Annotations (not saved)") { hideFlags = HideFlags.DontSave }.transform;
            root.SetParent(transform, false);
            var data = (Dictionary<string, object>)UrbanLens.Data.MiniJson.Parse(annotationsJson.text);

            // Ward boundary fence.
            var ward = (Dictionary<string, object>)data["ward_outline"];
            var pts = new List<Vector3>();
            foreach (List<object> p in (List<object>)ward["points_xz"])
            {
                float x = (float)(double)p[0], z = (float)(double)p[1];
                pts.Add(new Vector3(x, builtFor.SurfaceHeightAt(x, z) + lift, z));
            }
            var fence = new GameObject("WardFence") { hideFlags = HideFlags.DontSave };
            fence.transform.SetParent(root, false);
            fence.AddComponent<MeshFilter>().sharedMesh = FenceMesh(pts, fenceHeight);
            var fr = fenceRenderer = fence.AddComponent<MeshRenderer>();
            fr.sharedMaterial = lineMaterial; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Class areas callout (numbers from stats.json at runtime).
            var s = manager.Stats;
            var inv = CultureInfo.InvariantCulture;
            string Row(string name, LandCoverClass c) =>
                $"{name}  {s.AreaHa(2018, c).ToString("N2", inv)} → {s.AreaHa(2025, c).ToString("N2", inv)} ha";
            var ca = (Dictionary<string, object>)data["class_areas"];
            AddCallout(Xz(ca["anchor_xz"]), 520f, (string)ward["label"] + " · classified area 2018 → 2025",
                new[] { Row("Vegetation", LandCoverClass.Vegetation), Row("Built-up", LandCoverClass.BuiltUp),
                        Row("Water (classifier)", LandCoverClass.Water),
                        "Classifier areas. 2018 accuracy unverified; change is boundary-dominated." });

            var lake = (Dictionary<string, object>)data["lake"];
            var lines = new List<string>();
            foreach (var l in (List<object>)lake["lines"]) lines.Add((string)l);
            AddCallout(Xz(lake["anchor_xz"]), 300f, (string)lake["title"], lines.ToArray());
            root.gameObject.SetActive(visible);
        }

        private static Vector2 Xz(object o) { var l = (List<object>)o; return new Vector2((float)(double)l[0], (float)(double)l[1]); }

        private static Mesh FenceMesh(List<Vector3> pts, float h)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                v.Add(pts[i]); uv.Add(new Vector2(i, 0));
                v.Add(pts[i] + Vector3.up * h); uv.Add(new Vector2(i, 1));
                if (i > 0) { int a = (i - 1) * 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            }
            var m = new Mesh { name = "WardFence", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            // HoloLine multiplies by vertex colour: a mesh without colours feeds it undefined values, which with
            // MSAA (College tier) became NaN/huge pixels that bloom spread over the whole view.
            var col = new Color32[v.Count]; for (int i = 0; i < col.Length; i++) col[i] = new Color32(255, 255, 255, 255);
            m.SetColors(col);
            m.RecalculateBounds();
            return m;
        }

        private void AddCallout(Vector2 xz, float height, string title, string[] lines)
        {
            var c = new Callout { Anchor = new Vector3(xz.x, builtFor.SurfaceHeightAt(xz.x, xz.y) + lift, xz.y), Height = height };
            var pole = new GameObject("Pole") { hideFlags = HideFlags.DontSave };
            pole.transform.SetParent(root, false);
            c.Pole = pole.AddComponent<LineRenderer>();
            c.Pole.sharedMaterial = lineMaterial; c.Pole.positionCount = 2; c.Pole.useWorldSpace = true;
            c.Pole.textureMode = LineTextureMode.Stretch; c.Pole.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            c.Pole.startColor = c.Pole.endColor = new Color(1, 1, 1, 0.6f);

            var panel = new GameObject("Callout " + title) { hideFlags = HideFlags.DontSave }.transform;
            panel.SetParent(root, false);
            var t = MakeText(panel, title, 0.0f, 70, FontStyle.Bold, new Color(0.85f, 0.97f, 1f));
            float y = -1.1f;
            foreach (var l in lines) { MakeText(panel, l, y, 56, FontStyle.Normal, new Color(0.75f, 0.9f, 1f)); y -= 0.85f; }
            // Dark glass backing so the text reads over the model.
            panelMaterial ??= MakePanelMaterial();
            var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.hideFlags = HideFlags.DontSave; Destroy(bg.GetComponent<Collider>());
            bg.transform.SetParent(panel, false);
            float w = 0; foreach (var l in lines) w = Mathf.Max(w, l.Length); w = Mathf.Max(w, title.Length * 1.2f);
            bg.transform.localPosition = new Vector3(0, (y + 0.6f) * 0.5f, 0.05f);
            bg.transform.localScale = new Vector3(w * 0.29f + 1.2f, -y + 1.4f, 1);
            bg.GetComponent<MeshRenderer>().sharedMaterial = panelMaterial;
            bg.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // Panels go on the Annotations layer: drawn after post-processing (sharp, on top; Phase4Overlay).
            foreach (var tr in panel.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = OverlayLayer;
            c.Panel = panel;
            callouts.Add(c);
        }

        private static TextMesh MakeText(Transform parent, string text, float y, int size, FontStyle style, Color color)
        {
            var go = new GameObject("Text") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, y, 0);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = size; tm.characterSize = 0.1f; tm.anchor = TextAnchor.UpperCenter;
            tm.fontStyle = style; tm.color = color;
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            return tm;
        }

        private static Material MakePanelMaterial()
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.DontSave };
            LandCoverLayer.ConfigureUnlitTransparent(m, 2990);   // before the text (3000)
            m.SetColor("_BaseColor", new Color(0.02f, 0.05f, 0.08f, 0.62f));
            return m;
        }

        private void Place()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return;
            // Close-ups hide the callouts: how far the camera is zoomed out (distance to the ground point it looks at).
            float zoom = new Plane(Vector3.up, Vector3.zero).Raycast(new Ray(cam.transform.position, cam.transform.forward), out float hit)
                ? hit : float.MaxValue;
            float zoomVis = Mathf.Clamp01((zoom - fadeNear) / (fadeNear * 0.6f));
            if (fenceRenderer != null)
            {
                // The boundary fence stands 45 m tall: in low close-ups it would fill the sky, so it fades with the callouts.
                fenceBlock ??= new MaterialPropertyBlock();
                fenceBlock.SetFloat("_Intensity", zoomVis);
                fenceRenderer.SetPropertyBlock(fenceBlock);
                fenceRenderer.enabled = zoomVis > 0.01f;
            }
            foreach (var c in callouts)
            {
                Vector3 top = c.Anchor + Vector3.up * c.Height;
                float dist = Vector3.Distance(cam.transform.position, top);
                float vis = zoomVis;
                bool on = vis > 0.01f;
                c.Panel.gameObject.SetActive(on); c.Pole.enabled = on;
                if (!on) continue;
                c.Pole.SetPosition(0, c.Anchor); c.Pole.SetPosition(1, top);
                c.Pole.startWidth = c.Pole.endWidth = dist * 0.0022f;
                c.Panel.position = top + Vector3.up * dist * 0.012f;
                c.Panel.rotation = cam.transform.rotation;   // screen-aligned: no perspective skew
                c.Panel.localScale = Vector3.one * dist * 0.027f * vis;   // title ~2 % of screen height
            }
        }
    }
}
