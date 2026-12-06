using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Phase 3.9 profiling helper (Play Mode): switch one feature on/off for A/B frame-time shots, and start a partial
/// lookdev run. Not used by the app.
public static class Perf
{
    public static string Set(string what, int on)
    {
        bool b = on != 0;
        var world = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        switch (what)
        {
            case "dof": Object.FindFirstObjectByType<UrbanLens.Camera.TiltShiftController>().Enabled = b; break;
            case "ssao":
                var rd = (UniversalRendererData)((UniversalRenderPipelineAsset)QualitySettings.renderPipeline).rendererDataList[0];
                foreach (var f in rd.rendererFeatures) if (f != null && f.name.Contains("Ambient")) f.SetActive(b);
                break;
            case "shadows": RenderSettings.sun.shadows = b ? LightShadows.Soft : LightShadows.None; break;
            case "trees": world.GetComponent<UrbanLens.World.TreeField>().enabled = b; break;
            case "shrubs": world.transform.Find("Shrubs").GetComponent<UrbanLens.World.TreeField>().enabled = b; break;
            default:
                int n = 0;
                foreach (var r in world.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.StartsWith(what)) { r.enabled = b; n++; }
                return what + " renderers " + n;
        }
        return what + "=" + b;
    }

    public static string Shots(string tag, string only) => UrbanLens.Dev.LookdevRunner.Begin(tag, 1600, 900, only);
}
