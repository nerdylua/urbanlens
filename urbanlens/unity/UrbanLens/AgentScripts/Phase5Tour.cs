using UnityEditor;
using UnityEngine;
using UrbanLens.World;

/// Phase 5.0b change tour: Setup (Edit Mode) adds ChangeTour to the world object; Go/Leave drive it in Play Mode.
public static class Phase5Tour
{
    public static string Setup()
    {
        if (Application.isPlaying) return "error: exit Play Mode first";
        const string path = "Assets/UrbanLens/Data/tour_stops.json";
        AssetDatabase.ImportAsset(path);
        var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        if (ta == null) return "error: " + path + " not found";
        var w = Object.FindFirstObjectByType<UrbanLensWorld>();
        var t = w.GetComponent<ChangeTour>() ?? w.gameObject.AddComponent<ChangeTour>();
        var so = new SerializedObject(t);
        so.FindProperty("tourJson").objectReferenceValue = ta;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(w.gameObject.scene);
        return $"ChangeTour on {w.name} with {ta.name}; scene saved";
    }

    public static string Go(int i)
    {
        var t = Object.FindFirstObjectByType<ChangeTour>();
        t.Go(i);
        return $"stop {i} of {t.Stops.Count}: {t.Stops[i].Caption}";
    }

    /// Play Mode: save the Game view (UI included) to Screenshots/lookdev/<name>.png at the end of this frame.
    public static string Snap(string name)
    {
        var p = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "lookdev", name + ".png"));
        ScreenCapture.CaptureScreenshot(p);
        return p;
    }

    public static string Year(int y)
    {
        Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>().SetYear(y == 2018 ? UrbanLens.Core.OverlayLayerController.Year.Y2018 : UrbanLens.Core.OverlayLayerController.Year.Y2025);
        return "year " + y;
    }

    public static string Leave() { Object.FindFirstObjectByType<ChangeTour>().Leave(); return "left"; }
}
