using UnityEngine;

namespace UrbanLens.Camera
{
    /// <summary>
    /// Drives the miniature depth of field (Shaders/TiltShiftDOF.shader): focus on the orbit focus point, blur
    /// strength in screen-height units so it looks the same at any resolution, tap count per quality tier.
    /// Purely an optical effect; turn it off (Enabled = false) for map-reading views.
    /// </summary>
    [RequireComponent(typeof(OrbitCamera))]
    public class TiltShiftController : MonoBehaviour
    {
        [SerializeField] private bool effectEnabled = true;
        [Tooltip("Blur diameter for objects at infinity, as a fraction of screen height.")]
        [SerializeField, Range(0f, 0.1f)] private float strength = 0.03f;
        [SerializeField, Range(0f, 0.1f)] private float maxBlur = 0.03f;
        [Tooltip("Depth band around the focus point that stays sharp, as a fraction of the focus distance.")]
        [SerializeField, Range(0f, 0.5f)] private float focusRange = 0.04f;
        [SerializeField] private int laptopSamples = 22;
        [SerializeField] private int collegeSamples = 64;

        private OrbitCamera orbit;
        private UnityEngine.Camera cam;

        private static readonly int IdEnabled = Shader.PropertyToID("_TS_Enabled");
        private static readonly int IdFocus = Shader.PropertyToID("_TS_FocusDist");
        private static readonly int IdStrength = Shader.PropertyToID("_TS_Strength");
        private static readonly int IdMax = Shader.PropertyToID("_TS_MaxCoC");
        private static readonly int IdSamples = Shader.PropertyToID("_TS_Samples");
        private static readonly int IdRange = Shader.PropertyToID("_TS_FocusRange");

        public bool Enabled { get => effectEnabled; set => effectEnabled = value; }
        public float Strength { get => strength; set => strength = Mathf.Clamp(value, 0f, 0.1f); }
        public float FocusRange { get => focusRange; set => focusRange = Mathf.Clamp(value, 0f, 0.5f); }

        private void OnEnable()
        {
            orbit = GetComponent<OrbitCamera>();
            cam = GetComponent<UnityEngine.Camera>();
        }

        private void OnDisable() => Shader.SetGlobalFloat(IdEnabled, 0f);

        private void LateUpdate()
        {
            if (orbit == null || cam == null) return;
            float focus = Mathf.Max(1f, Vector3.Dot(orbit.FocusPoint - cam.transform.position, cam.transform.forward));
            Shader.SetGlobalFloat(IdEnabled, effectEnabled && strength > 0f ? 1f : 0f);
            Shader.SetGlobalFloat(IdFocus, focus);
            Shader.SetGlobalFloat(IdStrength, strength);
            Shader.SetGlobalFloat(IdMax, maxBlur);
            Shader.SetGlobalFloat(IdRange, focusRange);
            Shader.SetGlobalFloat(IdSamples, Core.QualityTier.Current == Core.QualityTier.Tier.College ? collegeSamples : laptopSamples);
        }
    }
}
