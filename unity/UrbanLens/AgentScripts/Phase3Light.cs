using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Phase 3.1: SSAO tuned for the metre-scale world per tier, and the camera-driven shadow range. Idempotent.
public static class Phase3Light
{
    public static string Run()
    {
        var log = "";
        // name, downsample, intensity, radius (m), samples (0 low,1 med,2 high), blur (0 high,1 med,2 low), falloff (m)
        log += Ssao("Laptop", true, 0.9f, 6f, 1, 0, 5000f);
        log += Ssao("College", false, 1.1f, 6f, 2, 0, 9000f);

        var cam = Camera.main.gameObject;
        if (cam.GetComponent<UrbanLens.Camera.ShadowRangeController>() == null)
            cam.AddComponent<UrbanLens.Camera.ShadowRangeController>();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return log + " | ShadowRangeController on camera";
    }

    static string Ssao(string tier, bool downsample, float intensity, float radius, int samples, int blur, float falloff)
    {
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Tiers/UrbanLens_" + tier + "_Renderer.asset");
        foreach (var f in rd.rendererFeatures)
        {
            if (f == null || f.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
            var so = new SerializedObject(f);
            var s = so.FindProperty("m_Settings");
            s.FindPropertyRelative("Downsample").boolValue = downsample;
            s.FindPropertyRelative("Intensity").floatValue = intensity;
            s.FindPropertyRelative("Radius").floatValue = radius;
            s.FindPropertyRelative("Samples").enumValueIndex = samples;
            s.FindPropertyRelative("BlurQuality").enumValueIndex = blur;
            s.FindPropertyRelative("Falloff").floatValue = falloff;
            s.FindPropertyRelative("DirectLightingStrength").floatValue = 0.35f;
            so.ApplyModifiedPropertiesWithoutUndo();
            f.SetActive(true);
            EditorUtility.SetDirty(f); EditorUtility.SetDirty(rd);
            return tier + " SSAO set; ";
        }
        return tier + " SSAO NOT FOUND; ";
    }
}
