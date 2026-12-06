using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UrbanLens.Core;
using UrbanLens.UI;
using UrbanLens.World;

/// Showcase stills for the report (Phase 5.7). GameView(w, h) fixes the Game view resolution (Edit Mode; Unity then
/// renders at that size even in a smaller window, and ScreenCapture includes the HUD and on-screen captions).
/// Shoot(name) stages one shot in Play Mode and writes Screenshots/showcase/<name>.png, then done_<name>.txt.
/// Nothing here changes data: shots only choose the camera, the year, the overlays and the HUD tab.
public static class Phase5Showcase
{
    public static string GameView(int w, int h)
    {
        var asm = typeof(Editor).Assembly;
        var gvType = asm.GetType("UnityEditor.GameView");
        var sizesType = asm.GetType("UnityEditor.GameViewSizes");
        var single = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
        var sizes = single.GetProperty("instance").GetValue(null);
        var group = sizesType.GetProperty("currentGroup").GetValue(sizes);
        var gType = group.GetType();
        int n = (int)gType.GetMethod("GetTotalCount").Invoke(group, null), idx = -1;
        for (int i = 0; i < n; i++)
        {
            var s = gType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
            var st = s.GetType();
            if ((int)st.GetProperty("width").GetValue(s) == w && (int)st.GetProperty("height").GetValue(s) == h &&
                st.GetProperty("sizeType").GetValue(s).ToString() == "FixedResolution") { idx = i; break; }
        }
        if (idx < 0)
        {
            var sizeType = asm.GetType("UnityEditor.GameViewSize");
            var kind = System.Enum.Parse(asm.GetType("UnityEditor.GameViewSizeType"), "FixedResolution");
            var size = System.Activator.CreateInstance(sizeType, kind, w, h, "UrbanLens " + w + "x" + h);
            gType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
            idx = n;
        }
        var gv = EditorWindow.GetWindow(gvType);
        var prop = gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        int prev = (int)prop.GetValue(gv);
        prop.SetValue(gv, idx);
        gv.Repaint();
        return $"game view size index {prev} -> {idx} ({w}x{h})";
    }

    public static string GameViewIndex(int idx)
    {
        var gvType = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        var gv = EditorWindow.GetWindow(gvType);
        gvType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(gv, idx);
        gv.Repaint();
        return "index " + idx;
    }

    public static string Shoot(string name)
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "showcase"));
        Directory.CreateDirectory(dir);
        File.Delete(Path.Combine(dir, "done_" + name + ".txt"));
        var r = new GameObject("Showcase") { hideFlags = HideFlags.DontSave }.AddComponent<ShowcaseRunner>();
        r.Dir = dir; r.Name = name;
        return "started " + name + " at " + Screen.width + "x" + Screen.height;
    }
}

/// Phase 6 check: start the showreel and capture frames at fixed times (Screenshots/showcase/reel_<t>.png).
public static class ShowreelFrames
{
    public static string Run()
    {
        var dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "showcase"));
        Directory.CreateDirectory(dir);
        File.Delete(Path.Combine(dir, "done_reel.txt"));
        new GameObject("ReelFrames") { hideFlags = HideFlags.DontSave }.AddComponent<ReelFramesRunner>().Dir = dir;
        return "started";
    }
}

public class ReelFramesRunner : MonoBehaviour
{
    public string Dir;
    IEnumerator Start()
    {
        FindFirstObjectByType<UrbanLens.World.Showreel>().Play();
        float t0 = Time.unscaledTime;
        foreach (var at in new[] { 4f, 10f, 16f, 20f, 23f, 29f, 36f, 42f, 46f, 52f, 59f, 66f, 74f })
        {
            while (Time.unscaledTime - t0 < at) yield return null;
            ScreenCapture.CaptureScreenshot(Path.Combine(Dir, $"reel_{at:00}.png"));
            yield return null;
        }
        while (UrbanLens.World.Showreel.Playing) yield return null;
        File.WriteAllText(Path.Combine(Dir, "done_reel.txt"), $"ended at {Time.unscaledTime - t0:F1} s");
        Destroy(gameObject);
    }
}

public class ShowcaseRunner : MonoBehaviour
{
    public string Dir, Name;

    IEnumerator Start()
    {
        var study = FindFirstObjectByType<StudyAreaManager>();
        var hud = FindFirstObjectByType<HudController>();
        var holo = FindFirstObjectByType<HologramField>();
        var lens = FindFirstObjectByType<DataLens>();
        var tour = FindFirstObjectByType<ChangeTour>();
        var front = FindFirstObjectByType<YearFront>();
        var notes = FindFirstObjectByType<Annotations>();
        var orbit = UnityEngine.Camera.main.GetComponent<UrbanLens.Camera.OrbitCamera>();
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;

        // Common reset: College tier, no tour, no wipe, no lens, no data layers, HUD hidden, key hint faded,
        // no hover tooltip (virtual cursor off screen).
        QualityTier.Set(QualityTier.Tier.College);
        if (tour != null && tour.Current >= 0) tour.Leave();
        if (front != null) front.SetWipe(false);
        if (lens != null) lens.SetOn(false);
        DataLens.CursorOverride = new Vector2(-500, -500);
        study.SetYear(OverlayLayerController.Year.Y2025);
        study.SetChangeView(StudyAreaManager.ChangeView.Off);
        study.SetCombinedVisible(false);
        foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) { study.SetLayerVisible(c, false); study.SetLayerOpacity(c, 0.85f); }
        if (holo != null) holo.SetStyle(HologramField.Style.Glass);
        if (notes != null) notes.Visible = false;
        typeof(HudController).GetField("hintTarget", flags).SetValue(hud, 0f);
        hud.SetVisible(false);

        switch (Name)
        {
            case "01_hero":          // the tabletop diorama in its studio (the S1 hero view)
                orbit.SetView(20f, 32f, 10500f, Vector2.zero);
                break;
            case "02_change":        // 2018 -> 2025 change field over the whole ward (all change, glass style)
                study.SetChangeView(StudyAreaManager.ChangeView.All);
                orbit.SetView(338f, 40f, 6200f, new Vector2(300, -200));
                break;
            case "03_wipe":          // comparison wipe at stop B: 2018 west of the line, 2025 east
                orbit.SetView(18f, 33f, 1500f, new Vector2(3830, -2140));
                if (front != null) front.SetWipe(true, 3830f);
                break;
            case "04_street":        // photoreal close-up: buildings, roads and trees at street scale
                orbit.SetView(52f, 22f, 300f, new Vector2(3755, -705));
                break;
            case "05_app":           // the whole app: change tour stop A, lens pinned, glass HUD on the Change tab
                // staged directly rather than with the tour, whose caption would cover the card
                hud.SetVisible(true);
                study.SetChangeView(StudyAreaManager.ChangeView.All);
                orbit.SetView(20f, 40f, 1900f, new Vector2(-2710, 2230));
                lens.SetOn(true); lens.PinAt(new Vector2(-2710, 2230));
                typeof(HudController).GetMethod("SelectTab", flags).Invoke(hud, new object[] { 1 });
                break;
        }
        // Settle: streaming, LODs, tilt-shift focus, chart animations and the hint fade.
        for (float w = 0; w < 7f; w += Time.unscaledDeltaTime) yield return null;
        for (int f = 0; f < 30; f++) yield return null;
        var path = Path.Combine(Dir, Name + ".png");
        ScreenCapture.CaptureScreenshot(path);
        for (int f = 0; f < 10; f++) yield return null;
        for (float w = 0; w < 1.5f && !File.Exists(path); w += Time.unscaledDeltaTime) yield return null;

        // Leave the scene as a user would find it.
        if (Name == "05_app") lens.SetOn(false);
        if (front != null) front.SetWipe(false);
        DataLens.CursorOverride = null;
        hud.SetVisible(true);
        File.WriteAllText(Path.Combine(Dir, "done_" + Name + ".txt"), "ok");
        Destroy(gameObject);
    }
}
