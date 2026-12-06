using UnityEditor;
using UnityEngine;

/// Phase 3.6: all tree LOD materials on UrbanLens/Foliage (shared wind), new albedo+normal impostor atlas. Idempotent.
/// Args: wind sway (m), leaf flutter (m), translucency.
public static class Phase3Trees
{
    const string Dir = "Assets/ThirdParty/PolyHaven/JacarandaTree/";

    public static string Run(float sway, float flutter, float translucency)
    {
        Imp(Dir + "jacaranda_impostor_albedo.png", t => { t.sRGBTexture = true; t.alphaSource = TextureImporterAlphaSource.FromInput;
            t.alphaIsTransparency = true; t.mipmapEnabled = true; t.mipMapsPreserveCoverage = true; t.alphaTestReferenceValue = 0.4f;
            t.maxTextureSize = 2048; t.anisoLevel = 4; t.wrapMode = TextureWrapMode.Clamp; });
        Imp(Dir + "jacaranda_impostor_normal.png", t => { t.textureType = TextureImporterType.Default; t.sRGBTexture = false;
            t.maxTextureSize = 2048; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.CompressedHQ; });

        var sh = Shader.Find("UrbanLens/Foliage");
        string log = "";
        foreach (var (name, leaf, impostor) in new[] { ("Jacaranda_Leaves", true, false), ("Jacaranda_Trunk", false, false),
                                                       ("Jacaranda_Branches", false, false), ("Jacaranda_Impostor", true, true) })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Dir + name + ".mat");
            if (m == null) { log += name + " missing; "; continue; }
            var baseMap = m.GetTexture("_BaseMap"); var bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            m.shader = sh;
            if (impostor)
            {
                baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "jacaranda_impostor_albedo.png");
                bump = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "jacaranda_impostor_normal.png");
                m.EnableKeyword("_IMPOSTOR"); m.SetFloat("_Impostor", 1);
            }
            else { m.DisableKeyword("_IMPOSTOR"); m.SetFloat("_Impostor", 0); }
            m.SetTexture("_BaseMap", baseMap); m.SetTexture("_BumpMap", bump);
            m.SetColor("_BaseColor", impostor ? new Color(0.62f, 0.64f, 0.62f) : Color.white);   // impostor: bake has no canopy self-shadowing
            m.SetFloat("_Cutoff", leaf ? 0.4f : 0.0f);
            m.SetFloat("_Smoothness", leaf ? 0.2f : 0.08f);
            m.SetFloat("_IsLeaf", leaf ? 1 : 0);
            m.SetFloat("_Translucency", translucency);
            m.SetFloat("_WindStrength", sway);
            m.SetFloat("_WindFlutter", flutter);
            m.SetFloat("_TreeHeight", 19.5f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            log += name + " (" + (baseMap ? baseMap.name : "no tex") + "); ";
        }
        AssetDatabase.SaveAssets();
        return log;
    }

    static void Imp(string path, System.Action<TextureImporter> f)
    {
        AssetDatabase.ImportAsset(path);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        f(ti); ti.SaveAndReimport();
    }
}
