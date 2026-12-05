using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Phase 2 scene setup: texture import settings, world materials, the UrbanLensWorld object,
/// camera ranges for the metre-scale world, shadow distance. Idempotent.
public static class Phase2Setup
{
    const string Data = "Assets/UrbanLens/Data/Phase2/";
    const string Tex = "Assets/UrbanLens/Textures/Phase2/";
    const string Mat = "Assets/UrbanLens/Materials/World/";

    public static string Run()
    {
        var log = new System.Text.StringBuilder();
        foreach (var y in new[] { "2018", "2025" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Tex + $"s2_rgb_{y}_2x.png");
            ti.maxTextureSize = 2048; ti.sRGBTexture = true; ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 8;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }

        if (!AssetDatabase.IsValidFolder("Assets/UrbanLens/Materials/World"))
            AssetDatabase.CreateFolder("Assets/UrbanLens/Materials", "World");
        var ground = MakeLit("Ground_S2", new Color(1, 1, 1), 0.05f);
        ground.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "s2_rgb_2025_2x.png"));
        var skirt = MakeLit("Diorama_Sides", new Color(0.36f, 0.27f, 0.2f), 0.1f);
        var bld = MakeLit("Buildings", new Color(0.88f, 0.86f, 0.82f), 0.25f);
        var road = MakeLit("Roads", new Color(0.16f, 0.16f, 0.17f), 0.35f);
        var rail = MakeLit("Rail", new Color(0.33f, 0.29f, 0.27f), 0.2f);
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var go = GameObject.Find("UrbanLensWorld") ?? new GameObject("UrbanLensWorld");
        var world = go.GetComponent<UrbanLens.World.UrbanLensWorld>() ?? go.AddComponent<UrbanLens.World.UrbanLensWorld>();
        var so = new SerializedObject(world);
        so.FindProperty("demBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "dem_10m.f32.bytes");
        so.FindProperty("buildingBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "buildings.bytes");
        so.FindProperty("roadBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(Data + "roads.bytes");
        so.FindProperty("ground2018").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "s2_rgb_2018_2x.png");
        so.FindProperty("ground2025").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "s2_rgb_2025_2x.png");
        so.FindProperty("groundMaterial").objectReferenceValue = ground;
        so.FindProperty("skirtMaterial").objectReferenceValue = skirt;
        so.FindProperty("buildingMaterial").objectReferenceValue = bld;
        so.FindProperty("roadMaterial").objectReferenceValue = road;
        so.FindProperty("railMaterial").objectReferenceValue = rail;
        so.FindProperty("manager").objectReferenceValue = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        var legacy = GameObject.Find("StudyArea/Ground");
        so.FindProperty("legacyGround").objectReferenceValue = legacy;
        so.ApplyModifiedPropertiesWithoutUndo();
        log.AppendLine("world wired; legacy ground " + (legacy != null));

        var camGo = Camera.main.gameObject;
        var orbit = camGo.GetComponent<UrbanLens.Camera.OrbitCamera>();
        var oso = new SerializedObject(orbit);
        oso.FindProperty("distance").floatValue = 12500f;
        oso.FindProperty("minDistance").floatValue = 40f;
        oso.FindProperty("maxDistance").floatValue = 30000f;
        oso.FindProperty("pitch").floatValue = 42f;
        oso.FindProperty("yaw").floatValue = 20f;
        oso.ApplyModifiedPropertiesWithoutUndo();

        var light = Object.FindFirstObjectByType<Light>();
        light.transform.rotation = Quaternion.Euler(38f, 135f, 0f);
        light.shadows = LightShadows.Soft;
        light.intensity = 2.2f;
        light.color = new Color(1f, 0.95f, 0.86f);

        var rp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        rp.shadowDistance = 6000f;
        rp.shadowCascadeCount = 4;
        rp.mainLightShadowmapResolution = 4096;
        EditorUtility.SetDirty(rp);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        world.Build();
        log.AppendLine("built=" + world.IsBuilt + " buildings=" + world.BuildingCount + " new=" + world.NewBuildingCount);
        return log.ToString();
    }

    static Material MakeLit(string name, Color c, float smooth)
    {
        string path = Mat + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }
}
