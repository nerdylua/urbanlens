using System.Linq;
using UnityEditor;
using UnityEngine;

/// Phase 3.6: extra ILLUSTRATIVE tree species (Poly Haven island_tree_01, Sketchfab coconut palm by 00amza, CC-BY)
/// as Foliage-shader materials + TreeField.extraSpecies. Idempotent. Args: base (Jacaranda), island, palm weights.
public static class Phase3Species
{
    const string Isl = "Assets/ThirdParty/PolyHaven/IslandTree01/";
    const string Palm = "Assets/ThirdParty/Sketchfab/CoconutPalm/";

    public static string Run(float wBase, float wIsland, float wPalm)
    {
        foreach (var f in new[] { Isl + "IslandTree01_LOD_A.fbx", Isl + "IslandTree01_LOD_B.fbx", Palm + "CoconutPalm_LOD_A.fbx" })
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(f);
            mi.bakeAxisConversion = true;              // Blender Z-up -> mesh data Y-up (instanced drawing uses the raw mesh)
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importAnimation = false; mi.isReadable = false;
            mi.importTangents = ModelImporterTangents.CalculateMikk;
            mi.SaveAndReimport();
        }
        Tex(Isl + "island_tree_01_leaves_rgba_1k.png", false, true);
        Tex(Isl + "island_tree_01_branches_diff_1k.png", false, false);
        Tex(Isl + "island_tree_01_diff_1k.jpg", false, false);
        Tex(Isl + "island_tree_01_leaves_nor_gl_1k.png", true, false);
        Tex(Isl + "island_tree_01_branches_nor_gl_1k.png", true, false);
        Tex(Palm + "palm_coconut_basecolor.png", false, true);
        ImpostorTex(Isl + "island_tree_01_impostor_albedo.png", Isl + "island_tree_01_impostor_normal.png");
        ImpostorTex(Palm + "palm_coconut_impostor_albedo.png", Palm + "palm_coconut_impostor_normal.png");

        var iBr = Mat(Isl + "IslandTree01_Branches.mat", T(Isl + "island_tree_01_branches_diff_1k.png"), T(Isl + "island_tree_01_branches_nor_gl_1k.png"), false, false, 14f);
        var iTr = Mat(Isl + "IslandTree01_Trunk.mat", T(Isl + "island_tree_01_diff_1k.jpg"), null, false, false, 14f);
        var iLf = Mat(Isl + "IslandTree01_Leaves.mat", T(Isl + "island_tree_01_leaves_rgba_1k.png"), T(Isl + "island_tree_01_leaves_nor_gl_1k.png"), true, false, 14f);
        var iIm = Mat(Isl + "IslandTree01_Impostor.mat", T(Isl + "island_tree_01_impostor_albedo.png"), T(Isl + "island_tree_01_impostor_normal.png"), true, true, 14f);
        var pM = Mat(Palm + "CoconutPalm.mat", T(Palm + "palm_coconut_basecolor.png"), null, true, false, 16f);
        var pIm = Mat(Palm + "CoconutPalm_Impostor.mat", T(Palm + "palm_coconut_impostor_albedo.png"), T(Palm + "palm_coconut_impostor_normal.png"), true, true, 16f);

        var tf = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>().GetComponent<UrbanLens.World.TreeField>();
        var so = new SerializedObject(tf);
        so.FindProperty("baseWeight").floatValue = wBase;
        var arr = so.FindProperty("extraSpecies");
        arr.arraySize = 2;
        Fill(arr.GetArrayElementAtIndex(0), "Island tree (broadleaf, illustrative)", wIsland, M(Isl + "IslandTree01_LOD_A.fbx"), new[] { iBr, iTr, iLf },
             M(Isl + "IslandTree01_LOD_B.fbx"), new[] { iBr, iTr, iLf }, iIm, 14.28f, 7.0f, 9.0f, new Vector2(0.092f, 0.486f));
        Fill(arr.GetArrayElementAtIndex(1), "Coconut palm (illustrative)", wPalm, M(Palm + "CoconutPalm_LOD_A.fbx"), new[] { pM },
             M(Palm + "CoconutPalm_LOD_A.fbx"), new[] { pM }, pIm, 16.32f, 8.0f, 14.5f, Vector2.zero);
        so.ApplyModifiedPropertiesWithoutUndo();
        tf.enabled = false; tf.enabled = true;     // rebuild impostor meshes
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(tf.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(tf.gameObject.scene);
        AssetDatabase.SaveAssets();
        var mA = M(Isl + "IslandTree01_LOD_A.fbx"); var mP = M(Palm + "CoconutPalm_LOD_A.fbx");
        return $"island A bounds {mA.bounds.center:F2}/{mA.bounds.extents:F2} sub {mA.subMeshCount}; palm bounds {mP.bounds.center:F2}/{mP.bounds.extents:F2}";
    }

    static void Fill(SerializedProperty e, string name, float w, Mesh near, Material[] nm, Mesh mid, Material[] mm, Material imp,
                     float size, float centre, float top, Vector2 off)
    {
        e.FindPropertyRelative("name").stringValue = name;
        e.FindPropertyRelative("weight").floatValue = w;
        e.FindPropertyRelative("lodNear").objectReferenceValue = near;
        e.FindPropertyRelative("lodMid").objectReferenceValue = mid;
        Arr(e.FindPropertyRelative("lodNearMaterials"), nm); Arr(e.FindPropertyRelative("lodMidMaterials"), mm);
        e.FindPropertyRelative("impostorMaterial").objectReferenceValue = imp;
        e.FindPropertyRelative("impostorSize").floatValue = size;
        e.FindPropertyRelative("impostorCenter").floatValue = centre;
        e.FindPropertyRelative("topCardHeight").floatValue = top;
        e.FindPropertyRelative("topCardOffset").vector2Value = off;
    }

    static void Arr(SerializedProperty p, Material[] m) { p.arraySize = m.Length; for (int i = 0; i < m.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = m[i]; }

    /// Y-up copy of the FBX mesh (these Blender exports keep Z-up mesh data under a node rotation, which
    /// instanced drawing ignores). Saved next to the FBX as <name>_yup.asset and refreshed on every run.
    static Mesh M(string fbx)
    {
        var src = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().First();
        string path = fbx.Replace(".fbx", "_yup.asset");
        var m = Object.Instantiate(src); m.name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (src.bounds.extents.z > src.bounds.extents.y * 0.9f && src.bounds.center.z < 0)
        {
            var q = Quaternion.Euler(90, 0, 0);
            var v = m.vertices; var n = m.normals; var t = m.tangents;
            for (int i = 0; i < v.Length; i++) v[i] = q * v[i];
            for (int i = 0; i < n.Length; i++) n[i] = q * n[i];
            for (int i = 0; i < t.Length; i++) { var r = q * new Vector3(t[i].x, t[i].y, t[i].z); t[i] = new Vector4(r.x, r.y, r.z, t[i].w); }
            m.vertices = v; m.normals = n; m.tangents = t; m.RecalculateBounds();
        }
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); m = old; }
        else AssetDatabase.CreateAsset(m, path);
        return m;
    }
    static Texture2D T(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

    static Material Mat(string path, Texture tex, Texture nrm, bool leaf, bool impostor, float height)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("UrbanLens/Foliage")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("UrbanLens/Foliage");
        m.SetTexture("_BaseMap", tex); m.SetTexture("_BumpMap", nrm);
        m.SetColor("_BaseColor", impostor ? new Color(0.62f, 0.64f, 0.62f) : Color.white);   // impostor: bake has no canopy self-shadowing
        m.SetFloat("_Cutoff", leaf ? 0.4f : 0f);
        m.SetFloat("_Smoothness", leaf ? 0.2f : 0.08f);
        m.SetFloat("_IsLeaf", leaf ? 1 : 0);
        m.SetFloat("_Translucency", 0.35f);
        m.SetFloat("_WindStrength", 0.25f); m.SetFloat("_WindFlutter", 0.04f);
        m.SetFloat("_TreeHeight", height);
        if (impostor) { m.EnableKeyword("_IMPOSTOR"); m.SetFloat("_Impostor", 1); } else { m.DisableKeyword("_IMPOSTOR"); m.SetFloat("_Impostor", 0); }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Tex(string path, bool normal, bool alpha)
    {
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        t.sRGBTexture = !normal;
        if (alpha) { t.alphaSource = TextureImporterAlphaSource.FromInput; t.alphaIsTransparency = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.4f; }
        t.anisoLevel = 4;
        t.SaveAndReimport();
    }

    static void ImpostorTex(string albedo, string normal)
    {
        var a = (TextureImporter)AssetImporter.GetAtPath(albedo);
        a.sRGBTexture = true; a.alphaSource = TextureImporterAlphaSource.FromInput; a.alphaIsTransparency = true;
        a.mipMapsPreserveCoverage = true; a.alphaTestReferenceValue = 0.4f; a.wrapMode = TextureWrapMode.Clamp; a.anisoLevel = 4;
        a.SaveAndReimport();
        var n = (TextureImporter)AssetImporter.GetAtPath(normal);
        n.textureType = TextureImporterType.Default; n.sRGBTexture = false; n.wrapMode = TextureWrapMode.Clamp;
        n.textureCompression = TextureImporterCompression.CompressedHQ;
        n.SaveAndReimport();
    }
}
