using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UrbanLens.Core;
using UrbanLens.Rendering;
using UrbanLens.UI;

/// Phase 5.2-5.3 glass HUD setup (Edit Mode): materials, the blur feature on both tier renderers, and the HUD
/// component next to the dashboard. Play Mode helpers: Snap, Tab.
public static class Phase5Hud
{
    const string Mat = "Assets/UrbanLens/Materials/";

    static Material MakeMat(string name, string shader)
    {
        var path = Mat + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        return m;
    }

    public static string Setup()
    {
        if (Application.isPlaying) return "error: exit Play Mode first";
        AssetDatabase.ImportAsset("Assets/UrbanLens/Fonts/IBMPlexSans-Medium.ttf");
        var glass = MakeMat("GlassPanel", "UrbanLens/GlassPanel");
        var blur = MakeMat("HudBlur", "Hidden/UrbanLens/HudBlur");
        var log = "";
        foreach (var (rd, levels, outLevel) in new[] {
            ("Assets/Settings/Tiers/UrbanLens_Laptop_Renderer.asset", 4, 2),
            ("Assets/Settings/Tiers/UrbanLens_College_Renderer.asset", 5, 1) })
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rd);
            var f = data.rendererFeatures.OfType<HudBlurFeature>().FirstOrDefault();
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<HudBlurFeature>();
                f.name = "HudBlur";
                AssetDatabase.AddObjectToAsset(f, data);
                data.rendererFeatures.Add(f);
                var dso = new SerializedObject(data);
                var map = dso.FindProperty("m_RendererFeatureMap");
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
                map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }
            var so = new SerializedObject(f);
            so.FindProperty("material").objectReferenceValue = blur;
            so.FindProperty("levels").intValue = levels;
            so.FindProperty("outputLevel").intValue = outLevel;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            log += $"{data.name}: blur {levels}/{outLevel}; ";
        }
        AssetDatabase.SaveAssets();

        var existing = Object.FindFirstObjectByType<HudController>();
        var host = existing != null ? existing.gameObject : Object.FindFirstObjectByType<StudyAreaManager>().gameObject;
        var hud = host.GetComponent<HudController>() ?? host.AddComponent<HudController>();
        var hso = new SerializedObject(hud);
        hso.FindProperty("study").objectReferenceValue = Object.FindFirstObjectByType<StudyAreaManager>();
        hso.FindProperty("changeCounts").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UrbanLens/Data/change_counts.json");
        hso.FindProperty("glassMaterial").objectReferenceValue = glass;
        foreach (var (prop, file) in new[] { ("font", "IBMPlexSans-Medium"), ("fontRegular", "IBMPlexSans-Regular"),
                                             ("fontSemiBold", "IBMPlexSans-SemiBold"), ("fontMono", "IBMPlexMono-Regular") })
        {
            var fp = "Assets/UrbanLens/Fonts/" + file + ".ttf";
            AssetDatabase.ImportAsset(fp);
            hso.FindProperty(prop).objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(fp);
        }
        hso.ApplyModifiedPropertiesWithoutUndo();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(host.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(host.scene);
        return log + $"HUD on {host.name}; scene saved";
    }

    /// Edit Mode: the hover readout reads holo_change.png on the CPU, so it must be readable (same pixels).
    public static string SetupHover()
    {
        const string path = "Assets/UrbanLens/Textures/Holo/holo_change.png";
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        if (!ti.isReadable) { ti.isReadable = true; ti.SaveAndReimport(); }
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        return $"{path} readable {t.isReadable} {t.width}x{t.height} {t.format}";
    }

    public static string Snap(string name)
    {
        var p = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "lookdev", name + ".png"));
        ScreenCapture.CaptureScreenshot(p);
        return p;
    }

    public static string Tab(int i)
    {
        var h = Object.FindFirstObjectByType<HudController>();
        typeof(HudController).GetMethod("SelectTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(h, new object[] { i });
        return "tab " + i;
    }
}

/// Play Mode: HUD on vs off frame times, interleaved (on, off, off, on) at S1-S6, after a settle at each view. Writes
/// Screenshots/lookdev/p5_hud_perf.json when done.
public static class Phase5HudPerf
{
    public static string Run()
    {
        var go = new GameObject("HudPerf") { hideFlags = HideFlags.DontSave };
        go.AddComponent<HudPerfRunner>();
        return "started";
    }
}

public class HudPerfRunner : MonoBehaviour
{
    System.Collections.IEnumerator Start()
    {
        var hud = FindFirstObjectByType<HudController>();
        var orbit = UnityEngine.Camera.main.GetComponent<UrbanLens.Camera.OrbitCamera>();
        var sb = new System.Text.StringBuilder("{\n");
        // LookdevRunner's S1-S6 views (5.7: all six, after the old dashboard was removed).
        var shots = new[] { ("S1", 20f, 32f, 10500f, Vector2.zero), ("S2", 30f, 30f, 1800f, new Vector2(2500, -500)),
                            ("S3", 45f, 20f, 180f, new Vector2(3755, -705)), ("S4", 200f, 12f, 90f, new Vector2(-935, 2555)),
                            ("S5", 60f, 32f, 900f, new Vector2(-2538, 1171)), ("S6", 0f, 89.9f, 8600f, Vector2.zero) };
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        for (int s = 0; s < shots.Length; s++)
        {
            var (id, yaw, pitch, dist, pan) = shots[s];
            orbit.SetView(yaw, pitch, dist, pan);
            hud.SetVisible(true);
            for (int f = 0; f < 120; f++) yield return null;   // settle after the view change (streaming, shaders)
            float[] on = new float[2], off = new float[2];
            // ABBA order (on, off, off, on), so a drift during the measurement cancels in the means.
            for (int rep = 0; rep < 2; rep++)
                for (int k = 0; k < 2; k++)
                {
                    int state = rep == 0 ? k : 1 - k;
                    hud.SetVisible(state == 0);
                    for (int f = 0; f < 40; f++) yield return null;
                    var dts = new float[150];
                    for (int f = 0; f < dts.Length; f++) { yield return null; dts[f] = Time.unscaledDeltaTime; }
                    System.Array.Sort(dts);
                    float med = dts[dts.Length / 2] * 1000f;
                    if (state == 0) on[rep] = med; else off[rep] = med;
                }
            float mOn = (on[0] + on[1]) / 2, mOff = (off[0] + off[1]) / 2;
            sb.Append($"  \"{id}\": {{\"hud_on_ms\": {mOn.ToString("F2", inv)}, \"hud_off_ms\": {mOff.ToString("F2", inv)}, \"cost_ms\": {(mOn - mOff).ToString("F2", inv)}, \"fps_on\": {(1000f / mOn).ToString("F1", inv)}, \"runs_on\": [{on[0].ToString("F2", inv)}, {on[1].ToString("F2", inv)}], \"runs_off\": [{off[0].ToString("F2", inv)}, {off[1].ToString("F2", inv)}]}}{(s < shots.Length - 1 ? "," : "")}\n");
        }
        sb.Append("}\n");
        hud.SetVisible(true);
        System.IO.File.WriteAllText(System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Screenshots", "lookdev", "p5_hud_perf.json")), sb.ToString());
        Destroy(gameObject);
    }
}

/// Check that the hover readout's CPU lookup (same indexing as HudHover) reproduces prepare_tour.py's window counts.
public static class Phase5HoverCheck
{
    public static string Window(float x, float z)
    {
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UrbanLens/Textures/Holo/holo_change.png");
        var px = t.GetPixels32();
        int c = Mathf.FloorToInt((x + 4900f) / 10f), r = Mathf.FloorToInt((4600f - z) / 10f);
        int changed = 0, interior = 0, v2b = 0, all = 0;
        for (int row = r - 25; row < r + 25; row++)
            for (int col = c - 25; col < c + 25; col++)
            {
                if (row < 0 || col < 0 || row >= t.height || col >= t.width) continue;
                var p = px[(t.height - 1 - row) * t.width + col];
                int a = Mathf.RoundToInt(p.r / 85f), b = Mathf.RoundToInt(p.g / 85f);
                if (a == 0 || b == 0) continue;
                all++;
                if (a != b) { changed++; if (p.b < 128) interior++; if (a == 1 && b == 2) v2b++; }
            }
        int wc = 0, wi = 0, wv = 0;
        for (int i = 0; i < px.Length; i++) { int a = Mathf.RoundToInt(px[i].r / 85f), b = Mathf.RoundToInt(px[i].g / 85f); if (a > 0 && b > 0 && a != b) { wc++; if (px[i].b < 128) wi++; if (a == 1 && b == 2) wv++; } }
        return $"window ward {all} changed {changed} interior {interior} veg->built {v2b} | whole ward changed {wc} interior {wi} veg->built {wv}";
    }
}

/// Play Mode: put the (virtual) mouse over a world point, so the hover readout can be captured without a hand.
public static class Phase5HoverTest
{
    public static string At(float x, float z)
    {
        var cam = UnityEngine.Camera.main;
        var w = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var p = new Vector3(x, w.Terrain.SurfaceHeightAt(x, z), z);
        var sp = cam.WorldToScreenPoint(p);
        UrbanLens.World.DataLens.CursorOverride = new Vector2(sp.x, sp.y);
        return $"mouse at {sp.x:F0},{sp.y:F0} for world {x},{z}";
    }

    public static string Clear() { UrbanLens.World.DataLens.CursorOverride = null; return "cursor override cleared"; }
}

/// Play Mode tests for 5.6: open every visible (i) expander, and fade or show the key hint.
public static class Phase5Onboarding
{
    public static string OpenInfo()
    {
        int n = 0;
        foreach (var b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
        {
            var t = b.GetComponentInChildren<UnityEngine.UI.Text>();
            if (t != null && t.text == "i" && b.gameObject.activeInHierarchy) { b.onClick.Invoke(); n++; }
        }
        return $"toggled {n} info expanders";
    }

    public static string Hint(float target)
    {
        var h = Object.FindFirstObjectByType<HudController>();
        typeof(HudController).GetField("hintTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(h, target);
        return "hint target " + target;
    }
}
