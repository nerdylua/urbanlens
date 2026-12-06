using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UrbanLens.Camera;
using UrbanLens.Core;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 5 data lens (check-in 1: "lens + change glow"). The model is photoreal by default; the hologram data is
    /// drawn only inside a circle that follows the cursor over the diorama. Left click pins or unpins it, L turns the
    /// lens off (full-field overlay as in Phase 4), - and = resize it. Inside the lens the change glow is the default;
    /// the class keys (C, V, B, W) switch the lens to classes and X brings change back.
    /// Styling only: which cells are lit inside the lens is exactly the Phase 4 data (mask fidelity check).
    /// </summary>
    public class DataLens : MonoBehaviour
    {
        [SerializeField] private HologramField field;
        [SerializeField] private StudyAreaManager manager;
        [SerializeField] private UrbanLensWorld world;
        [SerializeField] private bool startOn = true;
        [Tooltip("Lens radius as a fraction of the camera distance (before the user scale).")]
        [SerializeField] private float radiusPerDistance = 0.3f;
        [SerializeField] private float minRadius = 30f, maxRadius = 1800f;

        private OrbitCamera orbit;
        private UnityEngine.Camera cam;
        private Vector2 pressPos;
        private bool pressed;

        /// <summary>Test hook (agent scripts): a screen position used instead of the mouse. Null in normal use.</summary>
        public static Vector2? CursorOverride;
        public static Vector2 Cursor(Mouse m) => CursorOverride ?? (m != null ? m.position.ReadValue() : Vector2.zero);

        public bool On { get; private set; }
        public bool Pinned { get; set; }
        public Vector2 Center { get; set; }
        public float Scale { get; set; } = 1f;
        public float Radius => orbit == null ? 500f : Mathf.Clamp(radiusPerDistance * orbit.Distance * Scale, minRadius, maxRadius);

        private System.Collections.IEnumerator Start()
        {
            cam = UnityEngine.Camera.main;
            if (cam != null) orbit = cam.GetComponent<OrbitCamera>();
            yield return null;   // after StudyAreaManager.Start has applied its own start state
            if (startOn) SetOn(true, true);
        }

        /// <summary>Turn the lens on or off. With changeDefault the overlay switches to the change glow.</summary>
        public void SetOn(bool on, bool changeDefault = false)
        {
            On = on;
            if (on && changeDefault && manager != null)
            {
                manager.SetCombinedVisible(false);
                foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) manager.SetLayerVisible(c, false);
                manager.SetChangeView(StudyAreaManager.ChangeView.All);
            }
            Push();
        }

        /// <summary>Pin the lens at a world position (lookdev, tour, HUD).</summary>
        public void PinAt(Vector2 xz) { Center = xz; Pinned = true; Push(); }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.lKey.wasPressedThisFrame) SetOn(!On);
                if (kb.minusKey.wasPressedThisFrame) Scale = Mathf.Max(0.25f, Scale / 1.25f);
                if (kb.equalsKey.wasPressedThisFrame) Scale = Mathf.Min(4f, Scale * 1.25f);
                // Classes on demand: a class key while the change glow shows switches the lens to classes.
                if (On && manager != null && manager.Change != StudyAreaManager.ChangeView.Off &&
                    (kb.cKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame || kb.bKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame))
                    manager.SetChangeView(StudyAreaManager.ChangeView.Off);
            }

            var mouse = Mouse.current;
            if (On && mouse != null && cam != null && !Dev.LookdevRunner.Running)
            {
                Vector2 mp = Cursor(mouse);
                bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                bool wipe = YearFront.Active && FindWipe();
                // A click (press and release without moving) pins or unpins; drags stay with the camera and wipe.
                if (mouse.leftButton.wasPressedThisFrame) { pressed = !overUI; pressPos = mp; }
                if (mouse.leftButton.wasReleasedThisFrame && pressed && !wipe && (mp - pressPos).magnitude < 4f)
                {
                    Pinned = !Pinned;
                    if (!Pinned && Ground(mp, out var g0)) Center = g0;
                }
                if (mouse.leftButton.wasReleasedThisFrame) pressed = false;
                bool inWindow = mp.x >= 0 && mp.y >= 0 && mp.x <= Screen.width && mp.y <= Screen.height;
                if (!Pinned && inWindow && !overUI && !mouse.rightButton.isPressed && !mouse.middleButton.isPressed && Ground(mp, out var g))
                    Center = g;
            }
            Push();
        }

        private YearFront front;
        private bool FindWipe()
        {
            if (front == null) front = FindFirstObjectByType<YearFront>();
            return front != null && front.Current == YearFront.Mode.Wipe;
        }

        private void Push()
        {
            if (field == null) return;
            // Lookdev shots are deterministic: an unpinned (cursor-driven) lens shows no data while they render,
            // so the shots stay photoreal. A lens with a hugely negative radius lights nothing and has no ring.
            if (!On) { field.SetLens(Vector4.zero); return; }
            bool show = Pinned || !Dev.LookdevRunner.Running;
            field.SetLens(show ? new Vector4(Center.x, Center.y, Radius, 1f) : new Vector4(0f, 0f, -1e5f, 1f));
        }

        /// <summary>Where the cursor ray meets the terrain surface (march, then bisect).</summary>
        public bool Ground(Vector2 screen, out Vector2 xz)
        {
            xz = default;
            if (cam == null) cam = UnityEngine.Camera.main;
            if (cam == null || world == null || world.Terrain == null) return false;
            var t = world.Terrain;
            var ray = cam.ScreenPointToRay(screen);
            float step = Mathf.Max(4f, (orbit != null ? orbit.Distance : 2000f) / 120f), prev = 0f;
            for (int k = 1; k <= 480; k++)
            {
                float s = k * step;
                Vector3 p = ray.GetPoint(s);
                if (Mathf.Abs(p.x) > GeoGrid.WidthM * 0.6f || Mathf.Abs(p.z) > GeoGrid.HeightM * 0.6f) { if (k * step > 2f * (orbit != null ? orbit.Distance : 2000f)) return false; prev = s; continue; }
                if (p.y <= t.SurfaceHeightAt(p.x, p.z))
                {
                    float a = prev, b = s;
                    for (int j = 0; j < 18; j++)
                    {
                        float m = 0.5f * (a + b);
                        Vector3 q = ray.GetPoint(m);
                        if (q.y <= t.SurfaceHeightAt(q.x, q.z)) b = m; else a = m;
                    }
                    Vector3 hit = ray.GetPoint(b);
                    xz = new Vector2(hit.x, hit.z);
                    return true;
                }
                prev = s;
            }
            return false;
        }
    }
}
