using UnityEditor;
using UnityEngine;

/// Phase 3.3: building material on the UrbanLens/Building shader, texture imports, world rebuild. Idempotent.
public static class Phase3Buildings
{
    const string Tx = "Assets/ThirdParty/PolyHaven/BuildingTextures/";
    const string Pal = "Assets/UrbanLens/Textures/Buildings/facade_palette.png";

    public static string Run()
    {
        Imp(Pal, t => { t.sRGBTexture = true; t.filterMode = FilterMode.Point; t.mipmapEnabled = false;
                        t.textureCompression = TextureImporterCompression.Uncompressed; t.wrapMode = TextureWrapMode.Clamp; t.npotScale = TextureImporterNPOTScale.None; });
        Imp(Tx + "facade_detail_1k.png", t => { t.sRGBTexture = false; t.anisoLevel = 4; });
        Imp(Tx + "beige_wall_001_nor_gl_1k.jpg", t => { t.textureType = TextureImporterType.NormalMap; t.anisoLevel = 4; });
        Imp(Tx + "concrete_floor_worn_001_nor_gl_1k.jpg", t => { t.textureType = TextureImporterType.NormalMap; t.anisoLevel = 4; });
        Imp(Tx + "concrete_floor_worn_001_diff_1k.jpg", t => { t.sRGBTexture = true; t.anisoLevel = 4; });

        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/UrbanLens/Materials/World/Buildings.mat");
        m.shader = Shader.Find("UrbanLens/Building");
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.18f);
        m.SetTexture("_Palette", T(Pal));
        m.SetTexture("_FacadeDetail", T(Tx + "facade_detail_1k.png"));
        m.SetTexture("_FacadeNormal", T(Tx + "beige_wall_001_nor_gl_1k.jpg"));
        m.SetTexture("_RoofAlbedo", T(Tx + "concrete_floor_worn_001_diff_1k.jpg"));
        m.SetTexture("_RoofNormal", T(Tx + "concrete_floor_worn_001_nor_gl_1k.jpg"));
        m.SetFloat("_DetailScale", 4f);
        m.SetFloat("_RoofScale", 6f);
        m.enableInstancing = false;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();

        var w = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var so = new SerializedObject(w);
        so.FindProperty("buildingChunks").intValue = 12;
        so.ApplyModifiedPropertiesWithoutUndo();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(w.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(w.gameObject.scene);
        w.Build();
        return "building material -> " + m.shader.name + " (supported: " + m.shader.isSupported + ")";
    }

    static Texture2D T(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    static void Imp(string path, System.Action<TextureImporter> f)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
        f(ti); ti.SaveAndReimport();
    }
}
