using System.IO;
using UnityEditor;
using UnityEngine;
using UrbanLens.Core;
using UrbanLens.World;

/// Phase 4.1 setup and checks for the hologram layers.
public static class Phase4Holo
{
    const string TexDir = "Assets/UrbanLens/Textures/Holo/";
    const string MatPath = "Assets/UrbanLens/Materials/Hologram.mat";

    /// Edit Mode: exact import settings for the class textures, material, HologramField on the world object.
    public static string Setup()
    {
        foreach (var file in new[] { "holo_classes_2018", "holo_classes_2025", "holo_change" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(TexDir + file + ".png");
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.filterMode = FilterMode.Point;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.npotScale = TextureImporterNPOTScale.None;    // keep 980 x 920: one texel per 10 m cell
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
        }
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if (mat == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MatPath));
            mat = new Material(Shader.Find("UrbanLens/Hologram"));
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        mat.shader = Shader.Find("UrbanLens/Hologram");

        var world = Object.FindFirstObjectByType<UrbanLensWorld>();
        var hf = world.GetComponent<HologramField>() ?? world.gameObject.AddComponent<HologramField>();
        var so = new SerializedObject(hf);
        so.FindProperty("world").objectReferenceValue = world;
        so.FindProperty("manager").objectReferenceValue = Object.FindFirstObjectByType<StudyAreaManager>();
        so.FindProperty("material").objectReferenceValue = mat;
        so.FindProperty("classes2018").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "holo_classes_2018.png");
        so.FindProperty("classes2025").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "holo_classes_2025.png");
        so.FindProperty("change").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "holo_change.png");
        so.FindProperty("style").enumValueIndex = 0;   // CHECK-IN 1 (2026-12-05): Glass is the default
        so.ApplyModifiedProperties();
        var dash = Object.FindFirstObjectByType<UrbanLens.UI.DashboardController>();
        if (dash != null)
        {
            var ds = new SerializedObject(dash);
            AssetDatabase.ImportAsset("Assets/UrbanLens/Data/change_counts.json");
            ds.FindProperty("changeCounts").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UrbanLens/Data/change_counts.json");
            ds.ApplyModifiedProperties();
        }
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "holo_classes_2018.png");
        return $"ok: {t.width}x{t.height} {t.format} filter {t.filterMode}; HologramField on {world.name}";
    }

    /// Play Mode: show layers (all = combined, or one class) for a year in a style.
    public static string Show(string what, int year, int style)
    {
        // Phase 5: the data lens limits the hologram to a circle; the Phase 4 renders need the full field.
        var lens = Object.FindFirstObjectByType<DataLens>();
        if (lens != null && lens.On) lens.SetOn(false);
        var m = Object.FindFirstObjectByType<StudyAreaManager>();
        var hf = Object.FindFirstObjectByType<HologramField>();
        m.SetYear(year == 2018 ? OverlayLayerController.Year.Y2018 : OverlayLayerController.Year.Y2025);
        m.SetChangeView(what == "change" ? StudyAreaManager.ChangeView.All
                      : what == "interior" ? StudyAreaManager.ChangeView.InteriorOnly : StudyAreaManager.ChangeView.Off);
        if (what == "change" || what == "interior")
        {
            m.SetCombinedVisible(false);
            foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) m.SetLayerVisible(c, false);
        }
        else if (what == "none") { m.SetCombinedVisible(false); foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) m.SetLayerVisible(c, false); }
        else if (what == "all") m.SetCombinedVisible(true);
        else
        {
            m.SetCombinedVisible(false);
            foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass)))
                m.SetLayerVisible(c, c.ToString().ToLower() == what);
        }
        hf.SetStyle((HologramField.Style)style);
        return $"{what} {year} style {(HologramField.Style)style}; holo on={hf.Renderer != null && hf.Renderer.enabled}";
    }

    /// Edit Mode: YearFront component (transition + wipe) on the world object, with its curtain material.
    public static string SetupFront()
    {
        const string cm = "Assets/UrbanLens/Materials/FrontCurtain.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(cm);
        if (mat == null) { mat = new Material(Shader.Find("UrbanLens/FrontCurtain")); AssetDatabase.CreateAsset(mat, cm); }
        var world = Object.FindFirstObjectByType<UrbanLensWorld>();
        var yf = world.GetComponent<YearFront>() ?? world.gameObject.AddComponent<YearFront>();
        var so = new SerializedObject(yf);
        so.FindProperty("manager").objectReferenceValue = Object.FindFirstObjectByType<StudyAreaManager>();
        so.FindProperty("world").objectReferenceValue = world;
        so.FindProperty("curtainMaterial").objectReferenceValue = mat;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        return "YearFront on " + world.name;
    }

    /// Edit Mode: Annotations component (ward fence + callouts) on the world object.
    public static string SetupAnnotations()
    {
        const string lm = "Assets/UrbanLens/Materials/HoloLine.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(lm);
        if (mat == null) { mat = new Material(Shader.Find("UrbanLens/HoloLine")); AssetDatabase.CreateAsset(mat, lm); }
        AssetDatabase.ImportAsset("Assets/UrbanLens/Data/annotations.json");
        var world = Object.FindFirstObjectByType<UrbanLensWorld>();
        var an = world.GetComponent<Annotations>() ?? world.gameObject.AddComponent<Annotations>();
        var so = new SerializedObject(an);
        so.FindProperty("world").objectReferenceValue = world;
        so.FindProperty("manager").objectReferenceValue = Object.FindFirstObjectByType<StudyAreaManager>();
        so.FindProperty("annotationsJson").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UrbanLens/Data/annotations.json");
        so.FindProperty("lineMaterial").objectReferenceValue = mat;
        so.ApplyModifiedProperties();
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(world.gameObject.scene);
        UnityEditor.SceneManagement.EditorSceneManager.SaveScene(world.gameObject.scene);
        return "Annotations on " + world.name;
    }

    /// Play Mode: freeze the front. mode "off", "wipe" (x), or "hold" (x, ramp, westYear 0/1).
    public static string Front(string mode, float x, float ramp, float westYear)
    {
        var yf = Object.FindFirstObjectByType<YearFront>();
        if (mode == "off") yf.SetWipe(false);
        else if (mode == "wipe") { yf.SetWipe(true, x); }
        else yf.Hold(x, ramp, westYear, westYear > 0.5f ? "2018 → 2025: transition between two observations (no intermediate data)" : "2025 → 2018: transition");
        return $"front {mode} x {x}: active {YearFront.Active}";
    }

    /// Play Mode: wipe integrity renders. Top-down orthographic render of the model (ground, water, buildings,
    /// hologram; trees are drawn per frame and are not in these renders) in three states: 2018, 2025, and the wipe
    /// at x = 0. pipeline/phase4/wipe_check.py compares the west half with 2018 and the east half with 2025.
    public static string WipeCheck(string tag, string what)
    {
        var yf = Object.FindFirstObjectByType<YearFront>();
        var ts = Object.FindFirstObjectByType<UrbanLens.Camera.TiltShiftController>();
        if (ts != null) ts.Enabled = false;
        Shader.SetGlobalFloat("_TS_Enabled", 0f);
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "wipe_check", tag));
        Directory.CreateDirectory(dir);
        int w = 1960, h = 1840;
        var go = new GameObject("WipeCam") { hideFlags = HideFlags.DontSave };
        var cam = go.AddComponent<UnityEngine.Camera>();
        cam.orthographic = true; cam.orthographicSize = 4600f; cam.aspect = 980f / 920f;
        cam.transform.position = new Vector3(0, 3000, 0); cam.transform.rotation = Quaternion.Euler(90, 0, 0);
        cam.nearClipPlane = 1; cam.farClipPlane = 6000;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.allowMSAA = false;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        cam.targetTexture = rt;
        void Shot(string name)
        {
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
        yf.SetWipe(false);
        Show(what, 2018, 0); Shot("y2018");
        Show(what, 2025, 0); Shot("y2025");
        yf.LabelsVisible = false;
        yf.SetWipe(true, 0f); yf.SendMessage("Update");   // apply the front now
        Shot("wipe");
        yf.SetWipe(false); yf.SendMessage("Update");
        yf.LabelsVisible = true;
        cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        if (ts != null) ts.Enabled = true;
        return "wrote " + dir;
    }

    /// Material look values (writes the material asset) and projection height.
    public static string Tune(float fill, float emission, float edgeBoost, float lift)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        mat.SetFloat("_Fill", fill); mat.SetFloat("_Emission", emission); mat.SetFloat("_EdgeBoost", edgeBoost);
        EditorUtility.SetDirty(mat);
        var hf = Object.FindFirstObjectByType<HologramField>();
        if (hf != null)
        {
            hf.SetLift(lift);
            if (!Application.isPlaying)
            {
                var so = new SerializedObject(hf); so.FindProperty("lift").floatValue = lift; so.ApplyModifiedProperties();
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(hf.gameObject.scene);
            }
        }
        return $"fill {fill} emission {emission} edge {edgeBoost} lift {lift}";
    }

    /// Play Mode: shoot S1-S6 with layers shown (Lookdev.Shoot would hide them).
    public static string Shoot(string tag, string what, int year, int style, string only)
    {
        Show(what, year, style);
        return UrbanLens.Dev.LookdevRunner.Begin(tag, 1600, 900, string.IsNullOrEmpty(only) ? null : only);
    }

    /// Play Mode: as Shoot, at any resolution (College tier 4K captures).
    public static string ShootAt(string tag, string what, int width, int height)
    {
        Show(what, 2025, 0);
        return UrbanLens.Dev.LookdevRunner.Begin(tag, width, height, null);
    }

    /// Play Mode: mask fidelity renders. For each class and year, render ONLY the hologram (styled, as shown to
    /// users) top-down orthographic over the exact grid at 3 px per 10 m cell, into Screenshots/holo_fidelity/<tag>/.
    /// pipeline/phase4/mask_fidelity.py compares the lit cells with the source masks.
    public static string Fidelity(string tag, int style)
    {
        var hf = Object.FindFirstObjectByType<HologramField>();
        var r = hf.Renderer;
        var ts = Object.FindFirstObjectByType<UrbanLens.Camera.TiltShiftController>();
        bool tsWas = ts != null && ts.Enabled; if (ts != null) ts.Enabled = false;
        Shader.SetGlobalFloat("_TS_Enabled", 0f);   // the controller only updates it next frame; cam.Render() is now
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "holo_fidelity", tag));
        Directory.CreateDirectory(dir);
        int layer = 31, prevLayer = r.gameObject.layer;
        r.gameObject.layer = layer;
        const int S = 3; int w = 980 * S, h = 920 * S;
        var go = new GameObject("FidelityCam") { hideFlags = HideFlags.DontSave };
        var cam = go.AddComponent<UnityEngine.Camera>();
        cam.orthographic = true; cam.orthographicSize = 4600f; cam.aspect = 980f / 920f;
        cam.transform.position = new Vector3(0, 3000, 0); cam.transform.rotation = Quaternion.Euler(90, 0, 0);
        cam.nearClipPlane = 1; cam.farClipPlane = 6000;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);
        cam.cullingMask = 1 << layer; cam.allowMSAA = false; cam.allowHDR = false;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
        cam.targetTexture = rt;
        var outp = new System.Text.StringBuilder();
        foreach (var year in new[] { 2018, 2025 })
            foreach (var cls in new[] { "builtup", "vegetation", "water" })
            {
                Show(cls, year, style);
                cam.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = prev;
                File.WriteAllBytes(Path.Combine(dir, $"{cls}_{year}.png"), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                outp.Append($"{cls}_{year} ");
            }
        foreach (var what in new[] { "change", "interior" })
        {
            Show(what, 2025, style);
            cam.Render();
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(dir, $"{what}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            outp.Append(what + " ");
        }
        cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        r.gameObject.layer = prevLayer;
        if (ts != null) ts.Enabled = tsWas;
        return "wrote " + outp + "to " + dir;
    }
}
