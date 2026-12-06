using UnityEditor;
using UnityEngine;
using UrbanLens.Core;
using UrbanLens.World;

/// Phase 5 data lens: Setup (Edit Mode) adds DataLens to the world object; Pin/Off drive it in Play Mode.
public static class Phase5Lens
{
    public static string Setup()
    {
        if (Application.isPlaying) return "error: exit Play Mode first";
        var w = Object.FindFirstObjectByType<UrbanLensWorld>();
        var l = w.GetComponent<DataLens>() ?? w.gameObject.AddComponent<DataLens>();
        var so = new SerializedObject(l);
        so.FindProperty("field").objectReferenceValue = Object.FindFirstObjectByType<HologramField>();
        so.FindProperty("manager").objectReferenceValue = Object.FindFirstObjectByType<StudyAreaManager>();
        so.FindProperty("world").objectReferenceValue = w;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(w.gameObject.scene);
        return $"DataLens on {w.name}; scene saved";
    }

    public static string Pin(float x, float z, float scale)
    {
        var l = Object.FindFirstObjectByType<DataLens>();
        if (!l.On) l.SetOn(true, true);
        l.Scale = scale; l.PinAt(new Vector2(x, z));
        return $"lens at {x},{z} r {l.Radius:F0} m";
    }

    public static string Set(bool on) { Object.FindFirstObjectByType<DataLens>().SetOn(on); return "lens " + on; }
}
