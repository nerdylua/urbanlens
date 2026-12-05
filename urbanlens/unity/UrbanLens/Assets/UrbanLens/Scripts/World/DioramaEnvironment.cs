using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace UrbanLens.World
{
    /// <summary>
    /// The space the diorama is presented in (Phase 3.1): HDRI sky / ambient / reflections, the key light, and the
    /// surface the model stands on (wooden table, gallery pedestal, or nothing). Several presets can be compared;
    /// one is active. HDRIs are pre-rotated (pipeline/phase3/prep_hdri.py) so their key light is in the north-west,
    /// which is where the directional light comes from. Generated geometry is not saved with the scene.
    /// Nothing here is data: it is presentation only.
    /// </summary>
    [ExecuteAlways]
    public class DioramaEnvironment : MonoBehaviour
    {
        public enum Surface { None, Table, Pedestal }

        [Serializable]
        public class Preset
        {
            public string name = "Preset";
            public Material skybox;                     // Skybox/Cubemap with the rotated HDRI
            public Cubemap reflection;                  // same HDRI, for specular reflections
            [Range(0f, 4f)] public float ambientIntensity = 1f;
            [Range(0f, 2f)] public float reflectionIntensity = 1f;
            public Color sunColor = Color.white;
            public float sunIntensity = 2f;
            [Range(5f, 85f)] public float sunElevation = 40f;
            public float sunYaw = 135f;                 // light travel direction yaw (135 = from the north-west)
            [Range(0f, 1f)] public float shadowStrength = 0.9f;
            public Surface surface = Surface.Table;
            public Material surfaceMaterial;
            public float surfaceTile = 2500f;           // metres per texture repeat
        }

        [SerializeField] private UrbanLensWorld world;
        [SerializeField] private Light sun;
        [SerializeField] private List<Preset> presets = new();
        [SerializeField] private int active;

        private GameObject root;
        private int builtIndex = -1;

        public IReadOnlyList<Preset> Presets => presets;
        public int Active => active;

        public void SetPreset(int index)
        {
            active = Mathf.Clamp(index, 0, Mathf.Max(0, presets.Count - 1));
            Apply();
        }

        public bool SetPreset(string presetName)
        {
            int i = presets.FindIndex(p => p.name == presetName);
            if (i < 0) return false;
            SetPreset(i);
            return true;
        }

        private void OnEnable() => Apply();
        private void OnDisable() => Clear();
        private void OnValidate() { builtIndex = -1; }

        private void Update()
        {
            if (builtIndex != active) Apply();
        }

        public void Apply()
        {
            if (presets.Count == 0 || world == null) return;
            var p = presets[Mathf.Clamp(active, 0, presets.Count - 1)];

            if (p.skybox != null) RenderSettings.skybox = p.skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = p.ambientIntensity;
            if (p.reflection != null)
            {
                RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = p.reflection;
            }
            RenderSettings.reflectionIntensity = p.reflectionIntensity;
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();

            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(p.sunElevation, p.sunYaw, 0f);
                sun.color = p.sunColor;
                sun.intensity = p.sunIntensity;
                sun.shadowStrength = p.shadowStrength;
                RenderSettings.sun = sun;
            }

            BuildSurface(p);
            builtIndex = active;
        }

        private void Clear()
        {
            if (root == null) return;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) DestroyImmediate(mf.sharedMesh);
            DestroyImmediate(root);
            root = null;
            builtIndex = -1;
        }

        private void BuildSurface(Preset p)
        {
            Clear();
            if (p.surface == Surface.None || p.surfaceMaterial == null) return;
            root = new GameObject("Diorama Environment (not saved)") { hideFlags = HideFlags.DontSave };
            root.transform.SetParent(transform, false);

            float baseY = world.BaseY;
            float hx = GeoGrid.WidthM * 0.5f, hz = GeoGrid.HeightM * 0.5f;
            Bounds b = p.surface == Surface.Table
                // Tabletop: wide slab whose top touches the diorama's underside.
                ? new Bounds(new Vector3(0, baseY - 250f, 1500f), new Vector3(hx * 2 + 26000f, 500f, hz * 2 + 16000f))
                // Pedestal: a block slightly larger than the model, going far down.
                : new Bounds(new Vector3(0, baseY - 3000f, 0), new Vector3(hx * 2 + 700f, 6000f, hz * 2 + 700f));

            var go = new GameObject(p.surface.ToString()) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = Box(b, p.surfaceTile);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = p.surfaceMaterial;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        /// <summary>Axis-aligned box with world-scaled UVs on every face.</summary>
        private static Mesh Box(Bounds b, float tile)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 mn = b.min, mx = b.max;
            void Face(Vector3 o, Vector3 u, Vector3 w, Vector3 normal)
            {
                int s = v.Count;
                Vector3[] q = { o, o + u, o + w, o + u + w };
                foreach (var c in q)
                {
                    v.Add(c); n.Add(normal);
                    uv.Add(new Vector2(Vector3.Dot(c, u.normalized), Vector3.Dot(c, w.normalized)) / tile);
                }
                // Winding chosen so the face points along `normal`.
                bool flip = Vector3.Dot(Vector3.Cross(u, w), normal) < 0;
                if (!flip) t.AddRange(new[] { s, s + 2, s + 1, s + 1, s + 2, s + 3 });
                else t.AddRange(new[] { s, s + 1, s + 2, s + 1, s + 3, s + 2 });
            }
            var sx = new Vector3(mx.x - mn.x, 0, 0); var sy = new Vector3(0, mx.y - mn.y, 0); var sz = new Vector3(0, 0, mx.z - mn.z);
            Face(new Vector3(mn.x, mx.y, mn.z), sx, sz, Vector3.up);
            Face(mn, sx, sz, Vector3.down);
            Face(mn, sx, sy, Vector3.back);
            Face(new Vector3(mn.x, mn.y, mx.z), sx, sy, Vector3.forward);
            Face(mn, sz, sy, Vector3.left);
            Face(new Vector3(mx.x, mn.y, mn.z), sz, sy, Vector3.right);
            var m = new Mesh { name = "EnvBox", hideFlags = HideFlags.DontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }
    }
}
