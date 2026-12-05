using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Imports the Poly Haven jacaranda LODs, builds URP materials and wires the TreeField. Idempotent.
public static class Phase2Trees
{
    const string Dir = "Assets/ThirdParty/PolyHaven/JacarandaTree/";

    public static string Run()
    {
        var log = new System.Text.StringBuilder();
        foreach (var f in new[] { "Jacaranda_LOD_A.fbx", "Jacaranda_LOD_B.fbx" })
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(Dir + f);
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.importAnimation = false; mi.importCameras = false; mi.importLights = false;
            mi.isReadable = false; mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.importNormals = ModelImporterNormals.Import;
            mi.SaveAndReimport();
        }
        foreach (var t in new[] { "jacaranda_tree_branches_nor_gl_2k.jpg", "jacaranda_tree_trunk_nor_gl_2k.jpg", "jacaranda_tree_leaves_nor_gl_2k.jpg" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Dir + t);
            ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport();
        }
        foreach (var t in new[] { "jacaranda_tree_leaves_rgba_2k.png", "jacaranda_impostor_atlas.png" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Dir + t);
            ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.4f; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
        }

        var bark = Lit("Jacaranda_Branches", "jacaranda_tree_branches_diff_2k.jpg", "jacaranda_tree_branches_nor_gl_2k.jpg", false);
        var trunk = Lit("Jacaranda_Trunk", "jacaranda_tree_trunk_diff_2k.jpg", "jacaranda_tree_trunk_nor_gl_2k.jpg", false);
        var leaves = Lit("Jacaranda_Leaves", "jacaranda_tree_leaves_rgba_2k.png", "jacaranda_tree_leaves_nor_gl_2k.jpg", true);
        var imp = Lit("Jacaranda_Impostor", "jacaranda_impostor_atlas.png", null, true);
        AssetDatabase.SaveAssets();

        Material[] MapMats(string fbx)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + fbx);
            var r = go.GetComponentInChildren<MeshRenderer>();
            var names = r.sharedMaterials.Select(m => m != null ? m.name : "").ToArray();
            log.AppendLine(fbx + " submesh materials: " + string.Join(", ", names) +
                           " bounds " + go.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size);
            return names.Select(n => n.Contains("leaves") ? leaves : n.Contains("trunk") ? trunk : bark).ToArray();
        }
        Mesh MeshOf(string fbx) => AssetDatabase.LoadAssetAtPath<GameObject>(Dir + fbx).GetComponentInChildren<MeshFilter>().sharedMesh;

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var worldGo = GameObject.Find("UrbanLensWorld");
        var tf = worldGo.GetComponent<UrbanLens.World.TreeField>() ?? worldGo.AddComponent<UrbanLens.World.TreeField>();
        var so = new SerializedObject(tf);
        so.FindProperty("treeBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UrbanLens/Data/Phase2/trees.bytes");
        so.FindProperty("world").objectReferenceValue = worldGo.GetComponent<UrbanLens.World.UrbanLensWorld>();
        so.FindProperty("lodNear").objectReferenceValue = MeshOf("Jacaranda_LOD_A.fbx");
        so.FindProperty("lodMid").objectReferenceValue = MeshOf("Jacaranda_LOD_B.fbx");
        SetArray(so.FindProperty("lodNearMaterials"), MapMats("Jacaranda_LOD_A.fbx"));
        SetArray(so.FindProperty("lodMidMaterials"), MapMats("Jacaranda_LOD_B.fbx"));
        so.FindProperty("impostorMaterial").objectReferenceValue = imp;
        so.ApplyModifiedPropertiesWithoutUndo();

        var wso = new SerializedObject(worldGo.GetComponent<UrbanLens.World.UrbanLensWorld>());
        wso.FindProperty("trees").objectReferenceValue = tf;
        wso.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        return log.ToString();
    }

    static void SetArray(SerializedProperty p, Material[] mats)
    {
        p.arraySize = mats.Length;
        for (int i = 0; i < mats.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = mats[i];
    }

    static Material Lit(string name, string baseTex, string normalTex, bool cutout)
    {
        string path = "Assets/ThirdParty/PolyHaven/JacarandaTree/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + baseTex));
        m.SetColor("_BaseColor", Color.white);
        if (normalTex != null)
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + normalTex));
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Smoothness", cutout ? 0.3f : 0.15f);
        m.SetFloat("_Metallic", 0f);
        if (cutout)
        {
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.doubleSidedGI = true;
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
        }
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }
}
