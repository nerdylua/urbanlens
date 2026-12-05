using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace UrbanLens.Camera
{
    /// <summary>
    /// The diorama spans ~10 km but close-ups are ~100 m away, so one fixed shadow distance is either blurry up close
    /// or cut off from afar. This keeps the URP shadow distance proportional to the orbit distance, so the shadow
    /// cascades always cover what is on screen at the best resolution. The asset's own value is restored on exit.
    /// </summary>
    [RequireComponent(typeof(OrbitCamera))]
    public class ShadowRangeController : MonoBehaviour
    {
        [SerializeField] private float distanceFactor = 3.2f;
        [SerializeField] private float minShadowDistance = 350f;
        [SerializeField] private float maxShadowDistance = 24000f;

        private OrbitCamera orbit;
        private UniversalRenderPipelineAsset asset;
        private float original = -1f;

        private void OnEnable() => orbit = GetComponent<OrbitCamera>();

        private void LateUpdate()
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp != asset) { Restore(); asset = rp; original = rp != null ? rp.shadowDistance : -1f; }
            if (asset == null || orbit == null) return;
            float want = Mathf.Clamp(orbit.Distance * distanceFactor, minShadowDistance, maxShadowDistance);
            if (Mathf.Abs(asset.shadowDistance - want) > want * 0.05f) asset.shadowDistance = want;
        }

        private void OnDisable() => Restore();

        private void Restore()
        {
            if (asset != null && original > 0f) asset.shadowDistance = original;
        }
    }
}
