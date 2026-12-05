using UnityEditor;
using UnityEngine;

/// Phase 3.4: ground material on the UrbanLens/Ground shader (luminance-only detail by class mask). Idempotent.
/// Args: grass, soil and urban tile sizes (m), detail strength, normal strength.
public static class Phase3Ground
{
    const string Tx = "Assets/ThirdParty/PolyHaven/GroundTextures/";
    const string Masks = "Assets/UrbanLens/Textures/ground_mask_";

    public static string Run(float grass, float soil, float urban, float strength, float normal)
    {
        Imp(Tx + "ground_detail_1k.png", t => { t.sRGBTexture = false; t.anisoLevel = 8; t.wrapMode = TextureWrapMode.Repeat; });
        foreach (var id in new[] { "aerial_grass_rock", "dirt_aerial_02", "gravel_concrete" })
            Imp(Tx + id + "_nor_gl_1k.jpg", t => { t.textureType = TextureImporterType.NormalMap; t.anisoLevel = 8; });
        foreach (var y in new[] { "2018", "2025" })
            Imp(Masks + y + ".png", t => { t.sRGBTexture = false; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp;
                                           t.textureCompression = TextureImporterCompression.Uncompressed; t.npotScale = TextureImporterNPOTScale.None; });

        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/UrbanLens/Materials/World/Ground_S2.mat");
        var baseMap = m.GetTexture("_BaseMap");
        m.shader = Shader.Find("UrbanLens/Ground");
        m.SetTexture("_BaseMap", baseMap);
        m.SetColor("_BaseColor", Color.white);
        m.SetTexture("_GroundMask", T(Masks + "2025.png"));
        m.SetTexture("_Detail", T(Tx + "ground_detail_1k.png"));
        m.SetTexture("_NormGrass", T(Tx + "aerial_grass_rock_nor_gl_1k.jpg"));
        m.SetTexture("_NormSoil", T(Tx + "dirt_aerial_02_nor_gl_1k.jpg"));
        m.SetTexture("_NormUrban", T(Tx + "gravel_concrete_nor_gl_1k.jpg"));
        m.SetVector("_Scales", new Vector4(grass, soil, urban, 0));
        m.SetFloat("_DetailStrength", strength);
        m.SetFloat("_NormalStrength", normal);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();

        var w = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var so = new SerializedObject(w);
        so.FindProperty("groundMask2018").objectReferenceValue = T(Masks + "2018.png");
        so.FindProperty("groundMask2025").objectReferenceValue = T(Masks + "2025.png");
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(w.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(w.gameObject.scene);
        return "ground -> " + m.shader.name + " supported " + m.shader.isSupported + ", base " + (baseMap ? baseMap.name : "none");
    }

    static Texture2D T(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    static void Imp(string path, System.Action<TextureImporter> f)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
        f(ti); ti.SaveAndReimport();
    }
}
