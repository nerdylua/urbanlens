using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace UrbanLens.Rendering
{
    /// <summary>
    /// Phase 5.2: blurred copy of the final frame for the glass HUD panels (UrbanLens/GlassPanel samples the global
    /// _UL_HudBlur in screen space). Dual Kawase: `levels` downsamples by two, then upsamples back to `outputLevel`
    /// (1 = half resolution, 2 = quarter). Runs only for the main camera and only while a HUD asks for it
    /// (HudBlurFeature.Wanted), so hiding the HUD (Tab) costs nothing.
    /// </summary>
    public class HudBlurFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material material;   // Hidden/UrbanLens/HudBlur
        [SerializeField, Range(2, 7)] private int levels = 4;
        [SerializeField, Range(1, 3)] private int outputLevel = 2;

        /// <summary>Set by the HUD while glass panels are on screen.</summary>
        public static bool Wanted;

        private BlurPass pass;

        public override void Create()
        {
            pass = new BlurPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing + 5 };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var cam = data.cameraData.camera;
            if (!Wanted || material == null || data.cameraData.cameraType != CameraType.Game || !cam.CompareTag("MainCamera"))
            { Shader.SetGlobalFloat(BlurPass.OnId, 0f); return; }
            pass.Setup(material, levels, Mathf.Min(outputLevel, levels - 1));
            renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing) => pass?.Dispose();

        private class BlurPass : ScriptableRenderPass
        {
            public static readonly int OnId = Shader.PropertyToID("_UL_HudBlurOn");
            private static readonly int TexId = Shader.PropertyToID("_UL_HudBlur");
            private Material mat;
            private int levels, outLevel;
            private RTHandle output;
            private static bool warned;

            public void Setup(Material m, int l, int o) { mat = m; levels = l; outLevel = o; }

            public override void RecordRenderGraph(RenderGraph rg, ContextContainer frameData)
            {
                var res = frameData.Get<UniversalResourceData>();
                var cam = frameData.Get<UniversalCameraData>();
                if (res.isActiveTargetBackBuffer)
                {
                    if (!warned) { warned = true; Debug.LogWarning("[UrbanLens] HUD blur: frame goes straight to the back buffer; glass panels fall back to a plain tint."); }
                    Shader.SetGlobalFloat(OnId, 0f);
                    return;
                }
                int w = cam.cameraTargetDescriptor.width, h = cam.cameraTargetDescriptor.height;
                var chain = new TextureHandle[levels];
                TextureHandle cur = res.activeColorTexture;
                for (int i = 0; i < levels; i++)
                {
                    w = Mathf.Max(1, w / 2); h = Mathf.Max(1, h / 2);
                    var d = new TextureDesc(w, h) { colorFormat = GraphicsFormat.B10G11R11_UFloatPack32, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "HudBlur" + i };
                    chain[i] = rg.CreateTexture(d);
                    rg.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(cur, chain[i], mat, 0), "HUD blur down " + i);
                    cur = chain[i];
                }
                for (int i = levels - 2; i > outLevel - 1; i--)
                {
                    rg.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(cur, chain[i], mat, 1), "HUD blur up " + i);
                    cur = chain[i];
                }
                // Final upsample into a persistent texture the UI can sample after the camera has finished.
                int ow = Mathf.Max(1, cam.cameraTargetDescriptor.width >> outLevel), oh = Mathf.Max(1, cam.cameraTargetDescriptor.height >> outLevel);
                var od = new RenderTextureDescriptor(ow, oh, GraphicsFormat.B10G11R11_UFloatPack32, 0);
                RenderingUtils.ReAllocateHandleIfNeeded(ref output, od, FilterMode.Bilinear, TextureWrapMode.Clamp, name: "_UL_HudBlur");
                var dst = rg.ImportTexture(output);
                rg.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(cur, dst, mat, 1), "HUD blur out");
                Shader.SetGlobalTexture(TexId, output);
                Shader.SetGlobalFloat(OnId, 1f);
            }

            public void Dispose() { output?.Release(); output = null; }
        }
    }
}
