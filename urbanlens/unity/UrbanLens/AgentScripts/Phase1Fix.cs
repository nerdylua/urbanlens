using UnityEditor;
using UnityEngine;
public static class Phase1Fix {
    public static string Run() {
        var log = "";
        bool ok = EditorApplication.ExecuteMenuItem("UrbanLens/Enforce Layer Render Queues");
        log += "enforce menu: " + ok + "\n";
        var gs = AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/UniversalRenderPipelineGlobalSettings.asset");
        if (gs != null && SerializationUtility.HasManagedReferencesWithMissingTypes(gs)) {
            SerializationUtility.ClearAllManagedReferencesWithMissingTypes(gs);
            EditorUtility.SetDirty(gs);
            log += "cleared missing refs on global settings\n";
        }
        AssetDatabase.SaveAssets();
        foreach (var n in new[]{"Vegetation","BuiltUp","Water"}) {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/UrbanLens/Materials/LandCover_{n}.mat");
            log += n + " queue " + m.renderQueue + "\n";
        }
        return log;
    }
}
