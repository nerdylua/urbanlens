using UnityEditor;
using UnityEngine;

/// Phase 3.8: plinth (ebonised wood + brass apron inlays) and illustrative strata on the model's cut-section walls.
/// Idempotent. Args: skirt depth (m below the lowest terrain, = table level), plinth height (m).
public static class Phase3Plinth
{
    const string Tex = "Assets/UrbanLens/Textures/Plinth/", Mats = "Assets/UrbanLens/Materials/World/",
                 Wood = "Assets/ThirdParty/PolyHaven/WoodTable/";

    public static string Run(float skirtDepth, float height)
    {
        AssetDatabase.ImportAsset(Tex, ImportAssetOptions.ImportRecursive);
        Imp(Tex + "apron_albedo.png", t => { t.sRGBTexture = true; t.maxTextureSize = 8192; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.CompressedHQ; });
        Imp(Tex + "apron_mask.png", t => { t.sRGBTexture = false; t.maxTextureSize = 8192; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Clamp; t.alphaSource = TextureImporterAlphaSource.FromInput; });
        Imp(Tex + "apron_normal.png", t => { t.textureType = TextureImporterType.NormalMap; t.maxTextureSize = 8192; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Clamp; });

        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var baseM = Mat(Mats + "Plinth_Base.mat", lit);
        baseM.SetTexture("_BaseMap", T(Wood + "wood_table_001_diff_2k.jpg"));
        baseM.SetColor("_BaseColor", new Color(0.381f, 0.381f, 0.381f));     // linear 0.12 = prep_plinth.py EBONY
        baseM.SetTexture("_BumpMap", T(Wood + "wood_table_001_nor_gl_2k.jpg")); baseM.EnableKeyword("_NORMALMAP");
        baseM.SetFloat("_BumpScale", 0.6f);
        baseM.SetFloat("_Smoothness", 0.45f); baseM.SetFloat("_Metallic", 0f);
        baseM.SetTexture("_MetallicGlossMap", null); baseM.DisableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(baseM);

        var apron = Mat(Mats + "Plinth_Apron.mat", lit);
        apron.SetTexture("_BaseMap", T(Tex + "apron_albedo.png")); apron.SetColor("_BaseColor", Color.white);
        apron.SetTexture("_BumpMap", T(Tex + "apron_normal.png")); apron.EnableKeyword("_NORMALMAP"); apron.SetFloat("_BumpScale", 1f);
        apron.SetTexture("_MetallicGlossMap", T(Tex + "apron_mask.png")); apron.EnableKeyword("_METALLICSPECGLOSSMAP");
        apron.SetFloat("_Smoothness", 1f); apron.SetFloat("_GlossMapScale", 1f); apron.SetFloat("_SmoothnessTextureChannel", 0f);
        EditorUtility.SetDirty(apron);

        var sides = AssetDatabase.LoadAssetAtPath<Material>(Mats + "Diorama_Sides.mat");
        sides.shader = Shader.Find("UrbanLens/Strata");
        sides.SetTexture("_Detail", T("Assets/ThirdParty/PolyHaven/GroundTextures/ground_detail_1k.png"));
        EditorUtility.SetDirty(sides);

        var world = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var so = new SerializedObject(world);
        so.FindProperty("skirtDepth").floatValue = skirtDepth;
        so.ApplyModifiedPropertiesWithoutUndo();
        world.Build();

        var pl = world.GetComponent<UrbanLens.World.DioramaPlinth>() ?? world.gameObject.AddComponent<UrbanLens.World.DioramaPlinth>();
        var ps = new SerializedObject(pl);
        ps.FindProperty("world").objectReferenceValue = world;
        ps.FindProperty("baseMaterial").objectReferenceValue = baseM;
        ps.FindProperty("apronMaterial").objectReferenceValue = apron;
        ps.FindProperty("height").floatValue = height;
        ps.ApplyModifiedPropertiesWithoutUndo();
        pl.Build();

        var env = Object.FindFirstObjectByType<UrbanLens.World.DioramaEnvironment>();
        if (env != null) env.Apply();                                         // table follows the new base level

        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        AssetDatabase.SaveAssets();
        return $"plinth built: base y {world.BaseY}, top {world.BaseY + height}; strata shader {(sides.shader != null ? sides.shader.name : "missing")}";
    }

    static Texture2D T(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    static Material Mat(string path, Shader sh)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        return m;
    }

    static void Imp(string path, System.Action<TextureImporter> f)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        f(ti); ti.SaveAndReimport();
    }
}
