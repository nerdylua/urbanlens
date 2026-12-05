using UnityEditor;
using UnityEngine;

/// Phase 3.7: water surfaces (UrbanLens/Water) from water.bytes (pipeline/phase3/prepare_water.py). Idempotent.
/// Args: smoothness, ripple wavelength (m), ripple slope, shore depth fade (m).
public static class Phase3Water
{
    public static string Run(float smoothness, float wavelength, float slope, float shore)
    {
        const string data = "Assets/UrbanLens/Data/Phase2/water.bytes", mp = "Assets/UrbanLens/Materials/World/Water.mat";
        AssetDatabase.ImportAsset(data);
        AssetDatabase.ImportAsset("Assets/UrbanLens/Shaders/Water.shader");
        var sh = Shader.Find("UrbanLens/Water");
        if (sh == null) return "shader missing";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, mp); }
        m.shader = sh;
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", smoothness); m.SetFloat("_RippleScale", wavelength);
        m.SetFloat("_RippleStrength", slope); m.SetFloat("_ShoreDepth", shore); m.SetFloat("_RippleSpeed", 1.2f);
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;
        EditorUtility.SetDirty(m);

        var world = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var so = new SerializedObject(world);
        so.FindProperty("waterBytes").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>(data);
        so.FindProperty("waterMaterial").objectReferenceValue = m;
        so.ApplyModifiedPropertiesWithoutUndo();
        world.Build();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        AssetDatabase.SaveAssets();
        var w = world.transform.GetComponentsInChildren<MeshFilter>(true);
        string log = "";
        foreach (var f in w) if (f.name.StartsWith("Water")) log += $"{f.name}: {f.sharedMesh.vertexCount / 4} cells, y {f.sharedMesh.bounds.min.y:F1}-{f.sharedMesh.bounds.max.y:F1}; ";
        return log;
    }
}
