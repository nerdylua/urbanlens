using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class WireCamera {
    public static string Run() {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        var orbit = Object.FindFirstObjectByType<UrbanLens.Camera.OrbitCamera>();
        var so = new SerializedObject(orbit);
        so.FindProperty("world").objectReferenceValue = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        return "wired";
    }
}
