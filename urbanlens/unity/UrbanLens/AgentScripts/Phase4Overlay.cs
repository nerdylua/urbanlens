using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Phase 4.5: an "Annotations" layer drawn after post-processing (crisp text, not blurred by the tilt-shift DOF,
/// always on top), via a RenderObjects feature in both tier renderers. The layer is removed from the normal passes.
public static class Phase4Overlay
{
    public const int Layer = 8;

    public static string Setup()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        layers.GetArrayElementAtIndex(Layer).stringValue = "Annotations";
        tm.ApplyModifiedProperties();
        string outp = "";
        foreach (var tier in new[] { "Laptop", "College" })
        {
            var path = "Assets/Settings/Tiers/UrbanLens_" + tier + "_Renderer.asset";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            var f = rd.rendererFeatures.OfType<RenderObjects>().FirstOrDefault(x => x.name == "Annotations");
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<RenderObjects>();
                f.name = "Annotations";
                AssetDatabase.AddObjectToAsset(f, rd);
                var so = new SerializedObject(rd);
                var feats = so.FindProperty("m_RendererFeatures");
                feats.arraySize++;
                feats.GetArrayElementAtIndex(feats.arraySize - 1).objectReferenceValue = f;
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long id);
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            f.settings.Event = RenderPassEvent.AfterRenderingPostProcessing;
            f.settings.filterSettings.RenderQueueType = RenderQueueType.Transparent;
            f.settings.filterSettings.LayerMask = 1 << Layer;
            f.settings.overrideDepthState = true;
            f.settings.depthCompareFunction = CompareFunction.Always;
            f.settings.enableWrite = false;
            f.SetActive(true);
            rd.opaqueLayerMask &= ~(1 << Layer);
            rd.transparentLayerMask &= ~(1 << Layer);
            EditorUtility.SetDirty(f); EditorUtility.SetDirty(rd);
            outp += tier + " ok; ";
        }
        AssetDatabase.SaveAssets();
        return outp;
    }
}
