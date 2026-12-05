using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UrbanLens.Core;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 4.3 / 4.4: the "year front", a north-south line that splits the model into a 2018 side and a 2025 side
    /// (Shaders/YearFront.hlsl; ground, water, new buildings, trees, shrubs and the hologram all read it).
    ///  - Transition: when the year changes, the front sweeps west to east and the new year replaces the old one
    ///    behind it (buildings new since 2018 rise or sink, one-year trees grow or shrink).
    ///  - Wipe: a draggable comparison line, 2018 west of it and 2025 east of it.
    /// There are only two observations. Positions inside the soft ramp are a visual blend, and the on-screen caption
    /// says so. Keys: T = switch year with the transition, Y = wipe on/off, [ ] = move the wipe, left-drag = drag it.
    /// </summary>
    public class YearFront : MonoBehaviour
    {
        // Shared state (C# mirror of the shader globals), read by TreeField and UrbanLensWorld.
        public static bool Active { get; private set; }
        public static float X { get; private set; }
        public static float Ramp { get; private set; } = 1f;
        public static float WestYear { get; private set; }   // 0 = 2018 on the west side, 1 = 2025
        public static int Version { get; private set; }

        /// <summary>0 = 2018 .. 1 = 2025 at world x (same formula as UL_Year01).</summary>
        public static float Year01(float x)
        {
            float east = Mathf.Clamp01((x - X) / Mathf.Max(Ramp, 1e-3f) + 0.5f);
            return Mathf.Lerp(WestYear, 1f - WestYear, east);
        }

        public enum Mode { Off, Transition, Wipe, Hold }

        private static readonly int FrontId = Shader.PropertyToID("_UL_Front");
        private static readonly int FrontColorId = Shader.PropertyToID("_UL_FrontColor");

        [SerializeField] private StudyAreaManager manager;
        [SerializeField] private UrbanLensWorld world;
        [Tooltip("Sweep duration (s) for the year transition.")]
        [SerializeField] private float duration = 2.6f;
        [Tooltip("Soft ramp width (m) of the transition front: buildings rise and trees grow across it.")]
        [SerializeField] private float transitionRamp = 700f;
        [SerializeField] private bool autoTransition = true;
        [SerializeField] private Color lineColor = new Color(0.45f, 0.85f, 1.0f) * 2.2f;
        [SerializeField] private Material curtainMaterial;

        private Mode mode = Mode.Off;
        private float t0;
        private OverlayLayerController.Year lastYear;
        private GameObject curtain;
        private TextMesh label18, label25;
        private string caption;

        public Mode Current => mode;
        /// <summary>Year labels on the line (off for integrity renders).</summary>
        public bool LabelsVisible { get; set; } = true;
        public float WipeX { get; private set; }

        private void OnEnable()
        {
            if (manager != null) { lastYear = manager.Year; manager.StateChanged += OnState; }
        }

        private void OnDisable()
        {
            if (manager != null) manager.StateChanged -= OnState;
            SetFront(false, 0, 1, 0);
        }

        private void OnState()
        {
            if (manager.Year == lastYear) return;
            lastYear = manager.Year;
            if (autoTransition && mode != Mode.Wipe) PlayTransition();
        }

        /// <summary>Animate to the currently selected year (the manager's year is already set).</summary>
        public void PlayTransition()
        {
            mode = Mode.Transition; t0 = Time.unscaledTime;
            bool to25 = manager.Year == OverlayLayerController.Year.Y2025;
            caption = to25 ? "2018 → 2025: transition between two observations (no intermediate data)"
                           : "2025 → 2018: transition between two observations (no intermediate data)";
        }

        public void SetWipe(bool on, float x = 0f)
        {
            mode = on ? Mode.Wipe : Mode.Off;
            WipeX = x;
            caption = on ? "Comparison: 2018 west of the line, 2025 east. Two observations; nothing in between is inferred." : null;
            if (!on) SetFront(false, 0, 1, 0);
        }

        /// <summary>Development: freeze the front at one moment of a transition (lookdev shots).</summary>
        public void Hold(float x, float ramp, float westYear, string text)
        {
            mode = Mode.Hold; holdX = x; holdRamp = ramp; holdWest = westYear; caption = text;
        }
        private float holdX, holdRamp, holdWest;

        public void SetWipeX(float x) { WipeX = Mathf.Clamp(x, -GeoGrid.WidthM * 0.5f, GeoGrid.WidthM * 0.5f); }

        private void Update()
        {
            HandleInput();
            float hx = GeoGrid.WidthM * 0.5f;
            if (mode == Mode.Transition)
            {
                float k = Mathf.Clamp01((Time.unscaledTime - t0) / Mathf.Max(duration, 0.01f));
                k = k * k * (3 - 2 * k);
                float x = Mathf.Lerp(-hx - transitionRamp, hx + transitionRamp, k);
                bool to25 = manager.Year == OverlayLayerController.Year.Y2025;
                SetFront(true, x, transitionRamp, to25 ? 1f : 0f);    // the new year is behind (west of) the front
                if (k >= 1f) { mode = Mode.Off; caption = null; SetFront(false, 0, 1, 0); }
            }
            else if (mode == Mode.Wipe)
                SetFront(true, WipeX, 1f, 0f);
            else if (mode == Mode.Hold)
                SetFront(true, holdX, holdRamp, holdWest);
            UpdateVisuals();
        }

        private void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.tKey.wasPressedThisFrame && mode != Mode.Wipe)
                    manager.SetYear(manager.Year == OverlayLayerController.Year.Y2018 ? OverlayLayerController.Year.Y2025 : OverlayLayerController.Year.Y2018);
                if (kb.yKey.wasPressedThisFrame) SetWipe(mode != Mode.Wipe, CameraFocusX());
                float step = Mathf.Max(20f, CameraDistance() * 0.04f);
                if (kb.leftBracketKey.isPressed) { if (mode != Mode.Wipe) SetWipe(true, CameraFocusX()); SetWipeX(WipeX - step * Time.unscaledDeltaTime * 8f); }
                if (kb.rightBracketKey.isPressed) { if (mode != Mode.Wipe) SetWipe(true, CameraFocusX()); SetWipeX(WipeX + step * Time.unscaledDeltaTime * 8f); }
            }
            var mouse = Mouse.current;
            if (mode == Mode.Wipe && mouse != null && mouse.leftButton.isPressed)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
                var cam = UnityEngine.Camera.main;
                if (cam == null) return;
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                float planeY = world != null && world.Terrain != null ? world.Terrain.SurfaceHeightAt(WipeX, CameraFocusZ()) : 0f;
                if (new Plane(Vector3.up, new Vector3(0, planeY, 0)).Raycast(ray, out float d)) SetWipeX(ray.GetPoint(d).x);
            }
        }

        private static void SetFront(bool active, float x, float ramp, float westYear)
        {
            if (Active == active && Mathf.Approximately(X, x) && Mathf.Approximately(Ramp, ramp) && Mathf.Approximately(WestYear, westYear)) return;
            bool wasActive = Active;
            Active = active; X = x; Ramp = ramp; WestYear = westYear; Version++;
            Shader.SetGlobalVector(FrontId, new Vector4(x, active ? 1 : 0, ramp, westYear));
            if (wasActive != active) OnActiveChanged?.Invoke();
        }

        /// <summary>Raised when the front switches on or off (UrbanLensWorld enables both years' renderers while on).</summary>
        public static event System.Action OnActiveChanged;

        private void UpdateVisuals()
        {
            Shader.SetGlobalColor(FrontColorId, lineColor);
            if (curtain == null && curtainMaterial != null) BuildCurtain();
            if (curtain != null)
            {
                curtain.SetActive(Active);
                if (Active) curtain.transform.position = new Vector3(X, 0, 0);
            }
            if (label18 != null)
            {
                bool show = Active && LabelsVisible;
                label18.gameObject.SetActive(show); label25.gameObject.SetActive(show);
                if (show)
                {
                    var cam = UnityEngine.Camera.main;
                    float dist = CameraDistance();
                    float z = CameraFocusZ();
                    float y = (world != null && world.Terrain != null ? world.Terrain.SurfaceHeightAt(X, z) : 0f) + dist * 0.08f;
                    float off = dist * 0.07f;
                    bool west18 = WestYear < 0.5f;
                    label18.transform.position = new Vector3(X + (west18 ? -off : off), y, z);
                    label25.transform.position = new Vector3(X + (west18 ? off : -off), y, z);
                    foreach (var l in new[] { label18, label25 })
                    {
                        l.transform.rotation = Quaternion.LookRotation(l.transform.position - cam.transform.position);
                        l.transform.localScale = Vector3.one * dist * 0.0055f;   // ~3.5 % of the view distance tall
                    }
                }
            }
        }

        private void BuildCurtain()
        {
            // A thin vertical sheet of light along the front, the full north-south extent of the model.
            float hz = GeoGrid.HeightM * 0.5f, h = 260f;
            var m = new Mesh { name = "FrontCurtain", hideFlags = HideFlags.DontSave };
            m.vertices = new[] { new Vector3(0, -40, -hz), new Vector3(0, -40, hz), new Vector3(0, h, hz), new Vector3(0, h, -hz) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateBounds();
            curtain = new GameObject("YearFront Curtain (not saved)") { hideFlags = HideFlags.DontSave };
            curtain.transform.SetParent(transform, false);
            curtain.AddComponent<MeshFilter>().sharedMesh = m;
            var r = curtain.AddComponent<MeshRenderer>();
            r.sharedMaterial = curtainMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            label18 = MakeLabel("2018");
            label25 = MakeLabel("2025");
        }

        private TextMesh MakeLabel(string text)
        {
            var go = new GameObject("YearFront Label " + text) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text; tm.fontSize = 64; tm.characterSize = 1f; tm.anchor = TextAnchor.MiddleCenter;
            tm.color = new Color(0.8f, 0.95f, 1f);
            tm.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
            return tm;
        }

        private static float CameraDistance()
        {
            var cam = UnityEngine.Camera.main;
            return cam != null ? Mathf.Max(50f, Vector3.Distance(cam.transform.position, FocusPoint())) : 2000f;
        }

        private static float CameraFocusX() => FocusPoint().x;
        private static float CameraFocusZ() => FocusPoint().z;

        private static Vector3 FocusPoint()
        {
            var cam = UnityEngine.Camera.main;
            if (cam == null) return Vector3.zero;
            var ray = new Ray(cam.transform.position, cam.transform.forward);
            if (new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float d))
            {
                var p = ray.GetPoint(d);
                return new Vector3(Mathf.Clamp(p.x, -GeoGrid.WidthM * 0.5f, GeoGrid.WidthM * 0.5f), 0, Mathf.Clamp(p.z, -GeoGrid.HeightM * 0.5f, GeoGrid.HeightM * 0.5f));
            }
            return Vector3.zero;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(caption)) return;
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height * 0.022f) };
            st.normal.textColor = new Color(0.85f, 0.95f, 1f);
            var r = new Rect(0, Screen.height * 0.9f, Screen.width, Screen.height * 0.06f);
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(new Rect(Screen.width * 0.2f, r.y, Screen.width * 0.6f, r.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(r, caption, st);
        }
    }
}
