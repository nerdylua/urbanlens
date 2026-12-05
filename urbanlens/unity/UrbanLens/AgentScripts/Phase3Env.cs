using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UrbanLens.World;

/// Phase 3.1: HDRI cubemaps, sky/table/pedestal materials and the DioramaEnvironment with three presets. Idempotent.
public static class Phase3Env
{
    const string Hdri = "Assets/ThirdParty/PolyHaven/HDRI/";
    const string Wood = "Assets/ThirdParty/PolyHaven/WoodTable/";
    const string Mats = "Assets/UrbanLens/Materials/Environment/";

    // Diorama treated as a ~60 cm physical model: 9800 m / 0.6 m = 16,333 world metres per real metre.
    const float WorldPerRealMetre = 9800f / 0.6f;

    public static string Run()
    {
        if (!AssetDatabase.IsValidFolder("Assets/UrbanLens/Materials/Environment"))
            AssetDatabase.CreateFolder("Assets/UrbanLens/Materials", "Environment");

        var warm = Sky("brown_photostudio_02", 1f);
        var gallery = Sky("studio_small_08", 1f);
        var outdoor = Sky("kloofendal_48d_partly_cloudy_puresky", 1f);

        // Textures for the wooden tabletop (Poly Haven wood_table_001, 1.5 m sample).
        Tex(Wood + "wood_table_001_nor_gl_2k.jpg", t => t.textureType = TextureImporterType.NormalMap);
        Tex(Wood + "wood_table_001_ms_2k.png", t => { t.sRGBTexture = false; });
        Tex(Wood + "wood_table_001_ao_2k.png", t => { t.sRGBTexture = false; });
        var table = Lit("Env_TableWood");
        table.SetTexture("_BaseMap", Load<Texture2D>(Wood + "wood_table_001_diff_2k.jpg"));
        table.SetTexture("_BumpMap", Load<Texture2D>(Wood + "wood_table_001_nor_gl_2k.jpg")); table.EnableKeyword("_NORMALMAP");
        table.SetTexture("_MetallicGlossMap", Load<Texture2D>(Wood + "wood_table_001_ms_2k.png")); table.EnableKeyword("_METALLICSPECGLOSSMAP");
        table.SetTexture("_OcclusionMap", Load<Texture2D>(Wood + "wood_table_001_ao_2k.png")); table.EnableKeyword("_OCCLUSIONMAP");
        table.SetFloat("_Smoothness", 0.55f);
        table.SetFloat("_BumpScale", 1f);

        var pedestal = Lit("Env_Pedestal");
        pedestal.SetColor("_BaseColor", new Color(0.055f, 0.057f, 0.062f));
        pedestal.SetFloat("_Smoothness", 0.28f);
        pedestal.SetFloat("_Metallic", 0f);
        AssetDatabase.SaveAssets();


        var scene = EditorSceneManager.GetActiveScene();
        var worldGo = GameObject.Find("UrbanLensWorld");
        var go = GameObject.Find("DioramaEnvironment") ?? new GameObject("DioramaEnvironment");
        var env = go.GetComponent<DioramaEnvironment>() ?? go.AddComponent<DioramaEnvironment>();
        var light = Object.FindFirstObjectByType<Light>();

        var so = new SerializedObject(env);
        so.FindProperty("world").objectReferenceValue = worldGo.GetComponent<UrbanLensWorld>();
        so.FindProperty("sun").objectReferenceValue = light;
        var list = so.FindProperty("presets");
        list.arraySize = 3;
        Preset(list.GetArrayElementAtIndex(0), "Warm studio table", warm, "brown_photostudio_02",
            new Color(1f, 0.98f, 0.95f), 2.0f, 37.4f, 1.0f, 1.0f, 0.85f, DioramaEnvironment.Surface.Table, table, 1.5f * WorldPerRealMetre);
        Preset(list.GetArrayElementAtIndex(1), "Gallery pedestal", gallery, "studio_small_08",
            new Color(0.93f, 0.94f, 1f), 2.2f, 32f, 0.9f, 1.0f, 0.85f, DioramaEnvironment.Surface.Pedestal, pedestal, 2500f);
        Preset(list.GetArrayElementAtIndex(2), "Outdoor floating", outdoor, "kloofendal_48d_partly_cloudy_puresky",
            new Color(1f, 0.96f, 0.9f), 2.8f, 47.9f, 1.0f, 1.0f, 0.9f, DioramaEnvironment.Surface.None, null, 2500f);
        so.FindProperty("active").intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        env.Apply();

        // Post-processing on for the main camera (the volume holds tonemapping etc.).
        var camData = Camera.main.GetComponent<UniversalAdditionalCameraData>();
        if (camData != null) camData.renderPostProcessing = true;
        Camera.main.allowHDR = true;
        Camera.main.clearFlags = CameraClearFlags.Skybox;

        // Less gloss on the draped ribbons: at grazing angles they mirrored the bright studio HDRI.
        foreach (var (mat, sm) in new[] { ("Roads", 0.15f), ("Rail", 0.12f) })
        {
            var m = Load<Material>("Assets/UrbanLens/Materials/World/" + mat + ".mat");
            if (m != null) { m.SetFloat("_Smoothness", sm); EditorUtility.SetDirty(m); }
        }
        AssetDatabase.SaveAssets();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return "environment presets: Warm studio table, Gallery pedestal, Outdoor floating | camera post " + (camData != null);
    }


    static void Preset(SerializedProperty p, string name, Material sky, string hdriId, Color sun, float intensity, float elevation,
        float ambient, float refl, float shadow, DioramaEnvironment.Surface surface, Material surfMat, float tile)
    {
        p.FindPropertyRelative("name").stringValue = name;
        p.FindPropertyRelative("skybox").objectReferenceValue = sky;
        p.FindPropertyRelative("reflection").objectReferenceValue = Load<Cubemap>(Hdri + hdriId + ".hdr");
        p.FindPropertyRelative("ambientIntensity").floatValue = ambient;
        p.FindPropertyRelative("reflectionIntensity").floatValue = refl;
        p.FindPropertyRelative("sunColor").colorValue = sun;
        p.FindPropertyRelative("sunIntensity").floatValue = intensity;
        p.FindPropertyRelative("sunElevation").floatValue = Mathf.Clamp(elevation, 30f, 55f);
        p.FindPropertyRelative("sunYaw").floatValue = 135f;
        p.FindPropertyRelative("shadowStrength").floatValue = shadow;
        p.FindPropertyRelative("surface").enumValueIndex = (int)surface;
        p.FindPropertyRelative("surfaceMaterial").objectReferenceValue = surfMat;
        p.FindPropertyRelative("surfaceTile").floatValue = tile;
    }

    static Material Sky(string id, float exposure)
    {
        Tex(Hdri + id + ".hdr", t =>
        {
            t.textureShape = TextureImporterShape.TextureCube;
            t.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
            t.maxTextureSize = 2048;
            t.mipmapEnabled = true;
            t.textureCompression = TextureImporterCompression.CompressedHQ;
            t.wrapMode = TextureWrapMode.Clamp;
        });
        string path = Mats + "Sky_" + id + ".mat";
        var m = Load<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Skybox/Cubemap")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_Tex", Load<Cubemap>(Hdri + id + ".hdr"));
        m.SetFloat("_Exposure", exposure);
        m.SetFloat("_Rotation", 0f);
        m.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Lit(string name)
    {
        string path = Mats + name + ".mat";
        var m = Load<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Tex(string path, System.Action<TextureImporter> f)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        f(ti); ti.SaveAndReimport();
    }

    static T Load<T>(string path) where T : Object => AssetDatabase.LoadAssetAtPath<T>(path);
}
