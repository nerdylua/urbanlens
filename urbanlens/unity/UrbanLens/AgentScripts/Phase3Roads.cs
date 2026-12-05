using UnityEditor;
using UnityEngine;

/// Phase 3.5: roads and rail on the UrbanLens/Road shader, then a world rebuild (kerbs, shoulders, junction lift). Idempotent.
public static class Phase3Roads
{
    const string Detail = "Assets/ThirdParty/PolyHaven/GroundTextures/ground_detail_1k.png";

    public static string Run()
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(Detail);
        ti.sRGBTexture = false; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
        ti.SaveAndReimport();
        var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(Detail);

        string log = "";
        foreach (var (path, rail) in new[] { ("Assets/UrbanLens/Materials/World/Roads.mat", false), ("Assets/UrbanLens/Materials/World/Rail.mat", true) })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            m.shader = Shader.Find("UrbanLens/Road");
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_Detail", detail);
            m.SetFloat("_AsphaltScale", 15f);
            m.SetFloat("_BallastScale", 4f);
            m.SetFloat("_IsRail", rail ? 1f : 0f);
            EditorUtility.SetDirty(m);
            log += m.name + " -> " + m.shader.name + " (" + m.shader.isSupported + "); ";
        }
        AssetDatabase.SaveAssets();
        Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>().Build();
        return log;
    }
}
