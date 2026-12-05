using UnityEditor;
using UnityEngine;

/// Phase 3.6: ILLUSTRATIVE ground cover. A second TreeField ("Shrubs", child of the world) drawing only impostor cards
/// of a clump of Poly Haven shrub_04 (CC0) at shrubs.bytes (pipeline/phase3/prepare_shrubs.py, NDVI-driven density),
/// within maxDistance of the camera. Idempotent. Args: draw distance (m), shadows (0/1).
public static class Phase3Shrubs
{
    const string Dir = "Assets/ThirdParty/PolyHaven/Shrub04/";

    public static string Run(float distance, int shadows)
    {
        AssetDatabase.ImportAsset("Assets/UrbanLens/Data/Phase2/shrubs.bytes");
        var a = (TextureImporter)AssetImporter.GetAtPath(Dir + "shrubclump_impostor_albedo.png");
        a.sRGBTexture = true; a.alphaSource = TextureImporterAlphaSource.FromInput; a.alphaIsTransparency = true;
        a.mipMapsPreserveCoverage = true; a.alphaTestReferenceValue = 0.4f; a.wrapMode = TextureWrapMode.Clamp; a.anisoLevel = 4;
        a.maxTextureSize = 1024; a.SaveAndReimport();
        var n = (TextureImporter)AssetImporter.GetAtPath(Dir + "shrubclump_impostor_normal.png");
        n.textureType = TextureImporterType.Default; n.sRGBTexture = false; n.wrapMode = TextureWrapMode.Clamp;
        n.maxTextureSize = 1024; n.textureCompression = TextureImporterCompression.CompressedHQ; n.SaveAndReimport();

        string mp = Dir + "Shrub_Impostor.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null) { m = new Material(Shader.Find("UrbanLens/Foliage")); AssetDatabase.CreateAsset(m, mp); }
        m.shader = Shader.Find("UrbanLens/Foliage");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "shrubclump_impostor_albedo.png"));
        m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "shrubclump_impostor_normal.png"));
        m.SetColor("_BaseColor", new Color(0.58f, 0.60f, 0.56f));   // bake has no self-shadowing
        m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Smoothness", 0.15f); m.SetFloat("_IsLeaf", 1);
        m.SetFloat("_Translucency", 0.3f); m.SetFloat("_WindStrength", 0.04f); m.SetFloat("_WindFlutter", 0.01f);
        m.SetFloat("_TreeHeight", 1.4f);
        m.EnableKeyword("_IMPOSTOR"); m.SetFloat("_Impostor", 1); m.enableInstancing = true;
        EditorUtility.SetDirty(m);

        var world = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var t = world.transform.Find("Shrubs");
        if (t == null) { t = new GameObject("Shrubs").transform; t.SetParent(world.transform, false); }
        var tf = t.GetComponent<UrbanLens.World.TreeField>() ?? t.gameObject.AddComponent<UrbanLens.World.TreeField>();
        var so = new SerializedObject(tf);
        so.FindProperty("treeBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UrbanLens/Data/Phase2/shrubs.bytes");
        so.FindProperty("world").objectReferenceValue = world;
        so.FindProperty("lodNear").objectReferenceValue = null; so.FindProperty("lodMid").objectReferenceValue = null;
        so.FindProperty("impostorMaterial").objectReferenceValue = m;
        so.FindProperty("impostorSize").floatValue = 2.335f;        // impostor_meta.json ortho_size_m
        so.FindProperty("impostorCenter").floatValue = 0.70f;
        so.FindProperty("topCardHeight").floatValue = 0.9f;
        so.FindProperty("topCardOffset").vector2Value = new Vector2(-0.020f, -0.092f);   // Unity (x, z) = (-x_b, -y_b)
        so.FindProperty("baseWeight").floatValue = 1f;
        so.FindProperty("extraSpecies").arraySize = 0;
        so.FindProperty("maxDistance").floatValue = distance;
        so.FindProperty("castShadows").boolValue = false;
        so.FindProperty("impostorOnly").boolValue = true;
        so.FindProperty("impostorShadows").boolValue = shadows != 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        var wso = new SerializedObject(world);
        wso.FindProperty("shrubs").objectReferenceValue = tf; wso.ApplyModifiedPropertiesWithoutUndo();
        tf.enabled = false; tf.enabled = true;
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        AssetDatabase.SaveAssets();
        return "shrubs wired, distance " + distance;
    }
}
