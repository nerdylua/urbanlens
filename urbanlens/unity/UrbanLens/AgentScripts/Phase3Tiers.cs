using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Phase 3.0: Laptop / College render tiers. Copies the PC URP asset + renderer into Assets/Settings/Tiers,
/// tunes each, and sets Quality levels to [Mobile, Laptop, College] (Mobile kept for the later AR build). Idempotent.
public static class Phase3Tiers
{
    const string Dir = "Assets/Settings/Tiers/";

    public static string Run()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Settings/Tiers")) AssetDatabase.CreateFolder("Assets/Settings", "Tiers");
        var laptop = MakeTier("Laptop");
        var college = MakeTier("College");

        // Laptop: integrated GPU. Native resolution, soft shadows low, 2k shadow map.
        laptop.renderScale = 1f;
        laptop.msaaSampleCount = 1;
        laptop.supportsHDR = true;
        laptop.shadowDistance = 6000f;
        laptop.shadowCascadeCount = 4;
        laptop.mainLightShadowmapResolution = 2048;
        SetSoftShadowQuality(laptop, 1);  // Low

        // College: strong GPU. 4x MSAA, 8k shadow map, high soft shadows.
        college.renderScale = 1f;
        college.msaaSampleCount = 4;
        college.supportsHDR = true;
        college.shadowDistance = 6000f;
        college.shadowCascadeCount = 4;
        college.mainLightShadowmapResolution = 8192;
        SetSoftShadowQuality(college, 3); // High
        EditorUtility.SetDirty(laptop); EditorUtility.SetDirty(college);

        // Quality levels: rename PC -> Laptop, add College after it.
        var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
        var arr = qs.FindProperty("m_QualitySettings");
        int pc = -1, col = -1;
        for (int i = 0; i < arr.arraySize; i++)
        {
            string n = arr.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue;
            if (n == "PC" || n == "Laptop") pc = i;
            if (n == "College") col = i;
        }
        if (pc < 0) return "error: no PC/Laptop quality level";
        if (col < 0)
        {
            arr.InsertArrayElementAtIndex(pc);           // duplicates the PC entry at pc+1
            col = pc + 1;
        }
        var lp = arr.GetArrayElementAtIndex(pc);
        lp.FindPropertyRelative("name").stringValue = "Laptop";
        lp.FindPropertyRelative("customRenderPipeline").objectReferenceValue = laptop;
        var cp = arr.GetArrayElementAtIndex(col);
        cp.FindPropertyRelative("name").stringValue = "College";
        cp.FindPropertyRelative("customRenderPipeline").objectReferenceValue = college;
        cp.FindPropertyRelative("anisotropicTextures").intValue = 2;   // forced on
        cp.FindPropertyRelative("lodBias").floatValue = 2f;
        lp.FindPropertyRelative("anisotropicTextures").intValue = 1;   // per texture
        qs.FindProperty("m_CurrentQuality").intValue = pc;
        // Standalone default -> Laptop (the college machine switches with F9).
        qs.ApplyModifiedPropertiesWithoutUndo();
        QualitySettings.SetQualityLevel(pc, true);

        // Graphics default pipeline -> Laptop asset (used when a level has none).
        GraphicsSettings.defaultRenderPipeline = laptop;

        // Hotkey component on the manager.
        var scene = EditorSceneManager.GetActiveScene();
        var mgr = GameObject.Find("UrbanLensManager");
        if (mgr != null && mgr.GetComponent<UrbanLens.Core.QualityTierHotkey>() == null)
            mgr.AddComponent<UrbanLens.Core.QualityTierHotkey>();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        return "levels: " + string.Join(", ", QualitySettings.names) + " | current " + QualitySettings.names[QualitySettings.GetQualityLevel()];
    }

    static UniversalRenderPipelineAsset MakeTier(string name)
    {
        string rpPath = Dir + "UrbanLens_" + name + "_RP.asset", rdPath = Dir + "UrbanLens_" + name + "_Renderer.asset";
        if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath) == null)
        {
            AssetDatabase.CopyAsset("Assets/Settings/PC_RPAsset.asset", rpPath);
            AssetDatabase.CopyAsset("Assets/Settings/PC_Renderer.asset", rdPath);
        }
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(rpPath);
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rdPath);
        var so = new SerializedObject(rp);
        var list = so.FindProperty("m_RendererDataList");
        list.arraySize = 1;
        list.GetArrayElementAtIndex(0).objectReferenceValue = rd;
        so.FindProperty("m_DefaultRendererIndex").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        return rp;
    }

    static void SetSoftShadowQuality(UniversalRenderPipelineAsset rp, int q)
    {
        var so = new SerializedObject(rp);
        var p = so.FindProperty("m_SoftShadowQuality");
        if (p != null) { p.intValue = q; so.ApplyModifiedPropertiesWithoutUndo(); }
        var s = so.FindProperty("m_SoftShadowsSupported");
        if (s != null) { s.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
