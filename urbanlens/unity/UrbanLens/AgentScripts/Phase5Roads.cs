using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UrbanLens.Camera;
using UrbanLens.Core;
using UrbanLens.World;

/// Phase 5.0b: wire road_new_cells.bytes into UrbanLensWorld (Edit Mode), and capture a stop in 2018, 2025 and wipe.
public static class Phase5Roads
{
    public static string Setup()
    {
        if (Application.isPlaying) return "error: exit Play Mode first";
        const string path = "Assets/UrbanLens/Data/Phase2/road_new_cells.bytes";
        AssetDatabase.ImportAsset(path);
        var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
        if (ta == null) return "error: " + path + " not found";
        var w = Object.FindFirstObjectByType<UrbanLensWorld>();
        var so = new SerializedObject(w);
        so.FindProperty("roadNewCells").objectReferenceValue = ta;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(w.gameObject.scene);
        return $"wired {ta.bytes.Length} bytes into {w.name}; scene saved";
    }

    /// Play Mode: hologram off, annotations hidden; render 2018, 2025 and the wipe at the stop's x into
    /// Screenshots/lookdev/<tag>/. Poll Lookdev.Status-style via Phase5Roads.Status.
    public static string Capture(string tag, float x, float z, float yaw, float pitch, float dist)
    {
        if (!Application.isPlaying) return "error: enter Play Mode first";
        var m = Object.FindFirstObjectByType<StudyAreaManager>();
        m.SetChangeView(StudyAreaManager.ChangeView.Off); m.SetCombinedVisible(false);
        foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) m.SetLayerVisible(c, false);
        var a = Object.FindFirstObjectByType<Annotations>(); if (a != null) a.Visible = false;
        var go = new GameObject("P5RoadsCapture") { hideFlags = HideFlags.DontSave };
        go.AddComponent<Cap>().Init(tag, new Vector2(x, z), yaw, pitch, dist);
        Done = null;
        return "started " + tag;
    }

    public static string Done;
    public static string Status() => Done ?? "running";

    class Cap : MonoBehaviour
    {
        string tag; Vector2 at; float yaw, pitch, dist;
        public void Init(string t, Vector2 p, float y, float pi, float d) { tag = t; at = p; yaw = y; pitch = pi; dist = d; }
        IEnumerator Start()
        {
            var cam = UnityEngine.Camera.main;
            cam.GetComponent<OrbitCamera>().SetView(yaw, pitch, dist, at);
            var m = FindFirstObjectByType<StudyAreaManager>();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "lookdev", tag));
            Directory.CreateDirectory(dir);
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            string[] states = { "2018", "2025", "wipe" };
            for (int i = 0; i < states.Length; i++)
            {
                var yf = FindFirstObjectByType<YearFront>();
                yf.SetWipe(false);
                if (states[i] == "wipe") { m.SetYear(OverlayLayerController.Year.Y2025); yf.SetWipe(true, at.x); }
                else m.SetYear(states[i] == "2018" ? OverlayLayerController.Year.Y2018 : OverlayLayerController.Year.Y2025);
                for (int f = 0; f < (i == 0 ? 90 : 30); f++) yield return null;
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(dir, states[i] + ".png"), tex.EncodeToPNG());
                Destroy(tex);
            }
            FindFirstObjectByType<YearFront>().SetWipe(false);
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = true;
            Done = "done: " + dir;
            Destroy(gameObject);
        }
    }
}
