using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Phase 3.2: tilt-shift pass in both tier renderers, the "UrbanLens_Look" volume profile, albedo calibration.
/// Args: postExposure, contrast, saturation, bloomIntensity, vignette. Idempotent.
public static class Phase3Look
{
    const string MatPath = "Assets/UrbanLens/Materials/Environment/M_TiltShiftDOF.mat";
    const string ProfilePath = "Assets/Settings/UrbanLens_Look.asset";

    public static string Run(float postExposure, float contrast, float saturation, float bloom, float vignette)
    {
        // 1. Material + full-screen feature on both tiers.
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null) { mat = new Material(Shader.Find("UrbanLens/TiltShiftDOF")); AssetDatabase.CreateAsset(mat, MatPath); }
        string log = "";
        foreach (var tier in new[] { "Laptop", "College" })
        {
            var path = "Assets/Settings/Tiers/UrbanLens_" + tier + "_Renderer.asset";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            var f = rd.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(x => x.name == "TiltShiftDOF");
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                f.name = "TiltShiftDOF";
                AssetDatabase.AddObjectToAsset(f, rd);
                var so = new SerializedObject(rd);
                var feats = so.FindProperty("m_RendererFeatures");
                feats.arraySize++;
                feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = f;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long id);
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            f.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            f.requirements = ScriptableRenderPassInput.Depth;
            f.fetchColorBuffer = true;
            f.passMaterial = mat;
            f.passIndex = 0;
            f.SetActive(true);
            EditorUtility.SetDirty(f); EditorUtility.SetDirty(rd);
            log += tier + " tilt-shift ok; ";
        }

        // 2. Look profile.
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, ProfilePath); }
        T Get<T>() where T : VolumeComponent
        {
            if (!profile.TryGet(out T c)) { c = profile.Add<T>(true); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, profile); }
            c.active = true;
            return c;
        }
        var tm = Get<Tonemapping>(); tm.mode.Override(TonemappingMode.Neutral);
        var ca = Get<ColorAdjustments>();
        ca.postExposure.Override(postExposure); ca.contrast.Override(contrast); ca.saturation.Override(saturation);
        var wb = Get<WhiteBalance>(); wb.temperature.Override(0f); wb.tint.Override(0f);
        var bl = Get<Bloom>(); bl.threshold.Override(1.1f); bl.intensity.Override(bloom); bl.scatter.Override(0.6f); bl.highQualityFiltering.Override(true);
        var vg = Get<Vignette>(); vg.intensity.Override(vignette); vg.smoothness.Override(0.45f);
        var dof = Get<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Off);   // our own pass handles DOF
        EditorUtility.SetDirty(profile);

        var vol = GameObject.Find("Global Volume")?.GetComponent<Volume>();
        if (vol != null) vol.sharedProfile = profile;

        // 3. Albedo calibration: pure white (1.0) clips under any sensible exposure. 0.68 ~ painted plaster.
        //    (Phase 3.3 replaces this with real facade materials.)
        var b = AssetDatabase.LoadAssetAtPath<Material>("Assets/UrbanLens/Materials/World/Buildings.mat");
        b.SetColor("_BaseColor", new Color(0.70f, 0.68f, 0.64f)); EditorUtility.SetDirty(b);
        // Wood grain is magnified ~16,000x on the tabletop: soften relief and gloss so it reads as a varnished top.
        var w = AssetDatabase.LoadAssetAtPath<Material>("Assets/UrbanLens/Materials/Environment/Env_TableWood.mat");
        w.SetFloat("_BumpScale", 0.45f); w.SetFloat("_Smoothness", 0.5f); w.SetColor("_BaseColor", new Color(0.9f, 0.88f, 0.86f));
        EditorUtility.SetDirty(w);

        // 4. Controller on the camera.
        var cam = Camera.main.gameObject;
        if (cam.GetComponent<UrbanLens.Camera.TiltShiftController>() == null) cam.AddComponent<UrbanLens.Camera.TiltShiftController>();

        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return log + "profile " + ProfilePath + " on Global Volume: " + (vol != null);
    }

    /// Runtime tuning in Play Mode (no asset save needed for experiments).
    public static string TiltShift(float strength, bool on)
    {
        var t = Object.FindFirstObjectByType<UrbanLens.Camera.TiltShiftController>();
        t.Strength = strength; t.Enabled = on;
        return "tilt-shift " + on + " " + strength;
    }
}
