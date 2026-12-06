using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UrbanLens.Core;
using UrbanLens.UI;

/// Phase 5.7 UI provenance dump (Play Mode). For two states (2025 + all change, 2018 + interior only) and each HUD
/// tab, opens every (i) expander, waits for the chart animations to come to rest, and writes every visible Text of
/// the HUD to Screenshots/ui_dump/hud.json for pipeline/phase5/ui_provenance.py. (The texts of the removed Phase 1
/// dashboard are frozen in pipeline/phase5/dashboard_texts.json.) Poll for Screenshots/ui_dump/done.txt.
public static class Phase5Ui
{
    public static string Dump()
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "ui_dump"));
        Directory.CreateDirectory(dir);
        File.Delete(Path.Combine(dir, "done.txt"));
        new GameObject("UiDump") { hideFlags = HideFlags.DontSave }.AddComponent<UiDumpRunner>().Dir = dir;
        return "started " + dir;
    }

    /// Edit Mode, 5.7: remove the Phase 1 DashboardController from the scene (by type name, so this still compiles
    /// once the class is deleted) and save the scene.
    public static string RemoveDashboard()
    {
        int n = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (mb != null && mb.GetType().Name == "DashboardController") { Object.DestroyImmediate(mb); n++; }
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
        return $"removed {n}; saved {scene.path}";
    }
}

public class UiDumpRunner : MonoBehaviour
{
    public string Dir;

    static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "").Replace("\t", "\\t");

    IEnumerator Start()
    {
        UrbanLens.World.DataLens.CursorOverride = null;
        var hud = FindFirstObjectByType<HudController>();
        var study = FindFirstObjectByType<StudyAreaManager>();
        var sel = typeof(HudController).GetMethod("SelectTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var hudRoot = GameObject.Find("UrbanLensHUD");
        // The key hint is part of the HUD: make sure it is up (it fades after the first input).
        typeof(HudController).GetField("hintTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(hud, 1f);
        var sb = new StringBuilder("[\n");
        bool first = true;
        var states = new[] { ("2025_all", OverlayLayerController.Year.Y2025, StudyAreaManager.ChangeView.All),
                             ("2018_interior", OverlayLayerController.Year.Y2018, StudyAreaManager.ChangeView.InteriorOnly) };
        foreach (var (name, year, cv) in states)
        {
            study.SetYear(year); study.SetChangeView(cv);
            for (int tab = 0; tab < 5; tab++)
            {
                sel.Invoke(hud, new object[] { tab });
                yield return null;
                foreach (var b in hudRoot.GetComponentsInChildren<Button>())
                {
                    var t = b.GetComponentInChildren<Text>();
                    var info = b.transform.parent.parent.Find("Info");
                    if (t != null && t.text == "i" && info != null && !info.gameObject.activeSelf) b.onClick.Invoke();
                }
                for (float w = 0; w < 3.2f; w += Time.unscaledDeltaTime) yield return null;   // transition + charts at rest
                foreach (var t in hudRoot.GetComponentsInChildren<Text>())
                {
                    if (string.IsNullOrWhiteSpace(t.text) || t.text == "i") continue;
                    sb.Append(first ? "" : ",\n").Append($"  {{\"state\": \"{name}\", \"tab\": {tab}, \"path\": \"{Esc(NodePath(t.transform))}\", \"text\": \"{Esc(t.text)}\"}}");
                    first = false;
                }
            }
        }
        sb.Append("\n]\n");
        File.WriteAllText(Path.Combine(Dir, "hud.json"), sb.ToString(), new UTF8Encoding(false));

        sel.Invoke(hud, new object[] { 0 });
        File.WriteAllText(Path.Combine(Dir, "done.txt"), "ok");
        Destroy(gameObject);
    }

    static string NodePath(Transform t)
    {
        var s = t.name;
        for (var p = t.parent; p != null && p.name != "Root"; p = p.parent) s = p.name + "/" + s;
        return s;
    }
}
