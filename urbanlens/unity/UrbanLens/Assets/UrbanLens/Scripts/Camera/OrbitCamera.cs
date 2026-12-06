using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace UrbanLens.Camera
{
    /// <summary>
    /// Orbit (right-drag), pan (middle-drag), zoom (scroll) and reset around a focus point.
    /// Uses the Unity Input System package (project Active Input Handling = Input System).
    /// </summary>
    public class OrbitCamera : MonoBehaviour
    {
        [Header("Focus")]
        [SerializeField] private Transform focusTarget;
        [SerializeField] private float distance = 1500f;
        [SerializeField] private float minDistance = 200f;
        [SerializeField] private float maxDistance = 8000f;
        [SerializeField] private float yaw = 45f;
        [SerializeField] private float pitch = 45f;

        [Header("Sensitivity")]
        [SerializeField] private float orbitSpeed = 0.25f;
        [SerializeField] private float panSpeed = 0.5f;
        [SerializeField] private float zoomStep = 0.1f;
        [SerializeField] private float minPitch = 10f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Terrain following (optional)")]
        [Tooltip("When set, the focus point sits on the DEM surface and the camera never goes below it.")]
        [SerializeField] private UrbanLens.World.UrbanLensWorld world;
        [SerializeField] private float groundClearance = 8f;

        private Vector3 panOffset = Vector3.zero;
        private UnityEngine.Camera cam;
        private float focusHeight;
        private bool focusHeightInit;
        // True while an orbit/pan drag that started over UI is in progress; such drags are ignored.
        private bool dragStartedOverUI;
        private float defaultDistance;
        private float defaultYaw;
        private float defaultPitch;

        private void Start()
        {
            defaultDistance = distance;
            defaultYaw = yaw;
            defaultPitch = pitch;
            ApplyTransform();
        }

        // Smooth flight to a view (FlyTo). Any orbit, pan or zoom input cancels it.
        private bool flying;
        private float flyT, flySeconds;
        private float fromYaw, fromPitch, fromDist, toYaw, toPitch, toDist;
        private Vector3 fromPan, toPan;

        /// <summary>True while a FlyTo is in progress.</summary>
        public bool Flying => flying;

        private void LateUpdate()
        {
            HandleMouse();
            if (flying)
            {
                flyT += Time.unscaledDeltaTime / Mathf.Max(flySeconds, 0.01f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(flyT));
                // Distance eases in log space, so a long zoom feels even; the arc rises over long pans.
                float lift = 1f + 0.6f * Mathf.Sin(Mathf.PI * k) * Mathf.Clamp01((toPan - fromPan).magnitude / 4000f);
                yaw = Mathf.LerpAngle(fromYaw, toYaw, k);
                pitch = Mathf.Lerp(fromPitch, toPitch, k);
                distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(fromDist), Mathf.Log(toDist), k)) * lift;
                panOffset = Vector3.Lerp(fromPan, toPan, k);
                if (flyT >= 1f) flying = false;
            }
            ApplyTransform();
        }

        /// <summary>Fly smoothly to a view over the given seconds (the change tour). Pitch limits are ignored.</summary>
        public void FlyTo(float newYaw, float newPitch, float newDistance, Vector2 pan, float seconds = 2.5f)
        {
            fromYaw = yaw; fromPitch = pitch; fromDist = Mathf.Max(distance, 1f); fromPan = panOffset;
            toYaw = newYaw; toPitch = Mathf.Clamp(newPitch, 1f, 89.9f); toDist = Mathf.Max(newDistance, 1f);
            toPan = new Vector3(pan.x, 0f, pan.y);
            flyT = 0f; flySeconds = seconds; flying = true;
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 delta = mouse.delta.ReadValue();
            bool pointerOverUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            // A drag that starts on the dashboard must not move the camera.
            if (mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                dragStartedOverUI = pointerOverUI;
            if (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed)
                dragStartedOverUI = false;

            bool input = (mouse.rightButton.isPressed || mouse.middleButton.isPressed) && !dragStartedOverUI && delta.sqrMagnitude > 0.01f
                         || Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f && !pointerOverUI;
            if (input) flying = false;

            if (mouse.rightButton.isPressed && !dragStartedOverUI)
            {
                yaw += delta.x * orbitSpeed;
                pitch = Mathf.Clamp(pitch - delta.y * orbitSpeed, minPitch, maxPitch);
            }

            if (mouse.middleButton.isPressed && !dragStartedOverUI)
            {
                Vector3 move = (-transform.right * delta.x - transform.up * delta.y) * panSpeed * distance * 0.001f;
                panOffset += move;
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !pointerOverUI)
            {
                distance = Mathf.Clamp(distance * (1f - Mathf.Sign(scroll) * zoomStep), minDistance, maxDistance);
            }
        }

        private void ApplyTransform()
        {
            Vector3 focus = (focusTarget != null ? focusTarget.position : Vector3.zero) + panOffset;
            var terrain = world != null ? world.Terrain : null;
            if (terrain != null)
            {
                // Focus on the ground under the pan point (smoothed so panning over hills is not jumpy).
                panOffset.y = 0f;
                float ground = terrain.HeightAt(focus.x, focus.z);
                focusHeight = focusHeightInit ? Mathf.Lerp(focusHeight, ground, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime)) : ground;
                focusHeightInit = true;
                focus.y = focusHeight;
            }
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 pos = focus + rot * new Vector3(0f, 0f, -distance);
            if (terrain != null)
            {
                float minY = terrain.HeightAt(pos.x, pos.z) + groundClearance;
                if (pos.y < minY) { pos.y = minY; rot = Quaternion.LookRotation(focus - pos); }
            }
            transform.position = pos;
            transform.rotation = rot;
            FocusPoint = focus;

            // World is in metres (km-scale): scale the clip planes with distance to keep depth precision.
            if (cam == null) cam = GetComponent<UnityEngine.Camera>();
            if (cam != null)
            {
                cam.nearClipPlane = Mathf.Clamp(distance * 0.002f, 0.3f, 20f);
                cam.farClipPlane = Mathf.Max(distance * 6f, 30000f);
            }
        }

        /// <summary>Current orbit focus point (world), after terrain following.</summary>
        public Vector3 FocusPoint { get; private set; }
        public float Distance => distance;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public Vector2 Pan => new Vector2(panOffset.x, panOffset.z);

        /// <summary>Jump to an exact view (used by lookdev shots and the cinematic). Pitch limits are ignored.</summary>
        public void SetView(float newYaw, float newPitch, float newDistance, Vector2 pan)
        {
            flying = false;
            yaw = newYaw;
            pitch = Mathf.Clamp(newPitch, 1f, 89.9f);
            distance = newDistance;
            panOffset = new Vector3(pan.x, 0f, pan.y);
            focusHeightInit = false;
            ApplyTransform();
        }

        /// <summary>Return focus, distance and angles to their starting values.</summary>
        public void ResetCamera()
        {
            flying = false;
            panOffset = Vector3.zero;
            distance = defaultDistance;
            yaw = defaultYaw;
            pitch = defaultPitch;
            ApplyTransform();
        }
    }
}
