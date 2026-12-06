using UnityEngine;

/// CLI entry points for the lookdev harness (UrbanLens.Dev.LookdevRunner). Run while in Play Mode.
public static class Lookdev
{
    /// Overlays off, then start shooting S1-S6 into Screenshots/lookdev/<tag>/.
    public static string Shoot(string tag)
    {
        var m = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        if (m != null)
            foreach (UrbanLens.Core.LandCoverClass c in System.Enum.GetValues(typeof(UrbanLens.Core.LandCoverClass)))
                m.SetLayerVisible(c, false);
        return UrbanLens.Dev.LookdevRunner.Begin(tag);
    }

    /// Same shots at a chosen resolution, e.g. 3840 x 2160 on the College tier (college session checklist).
    public static string ShootAt(string tag, int width, int height)
    {
        var m = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        if (m != null)
            foreach (UrbanLens.Core.LandCoverClass c in System.Enum.GetValues(typeof(UrbanLens.Core.LandCoverClass)))
                m.SetLayerVisible(c, false);
        return UrbanLens.Dev.LookdevRunner.Begin(tag, width, height);
    }

    public static string Tier(string name)
    {
        UrbanLens.Core.QualityTier.Set(name == "College" ? UrbanLens.Core.QualityTier.Tier.College : UrbanLens.Core.QualityTier.Tier.Laptop);
        return QualitySettings.names[QualitySettings.GetQualityLevel()];
    }

    public static string Env(int index)
    {
        var e = Object.FindFirstObjectByType<UrbanLens.World.DioramaEnvironment>();
        e.SetPreset(index);
        return e.Presets[e.Active].name;
    }

    /// Integrity check setup: only the terrain (satellite texture) visible, no tilt-shift; shoot S6 top-down.
    public static string MapCheck(string tag)
    {
        SetMapCheck(true);
        return UrbanLens.Dev.LookdevRunner.Begin(tag, 1600, 900, "S6");
    }

    public static string MapRestore() { SetMapCheck(false); return "restored"; }

    static void SetMapCheck(bool on)
    {
        var w = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        foreach (var r in w.GetComponentsInChildren<MeshRenderer>(true))
            if (r.gameObject.name != "Terrain") r.enabled = !on;
        foreach (var tf in Object.FindObjectsByType<UrbanLens.World.TreeField>(FindObjectsSortMode.None)) tf.enabled = !on;   // trees + shrubs
        var an = Object.FindFirstObjectByType<UrbanLens.World.Annotations>();
        if (an != null) an.Visible = !on;                        // Phase 4.5 labels (poles are LineRenderers)
        var yf = Object.FindFirstObjectByType<UrbanLens.World.YearFront>();
        if (yf != null && on) yf.SetWipe(false);
        var ts = Object.FindFirstObjectByType<UrbanLens.Camera.TiltShiftController>();
        if (ts != null) ts.Enabled = !on;
        var m = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        if (m != null)
            foreach (UrbanLens.Core.LandCoverClass c in System.Enum.GetValues(typeof(UrbanLens.Core.LandCoverClass)))
                m.SetLayerVisible(c, false);
    }

    /// Live grading/light tuning (writes the look profile asset and the active environment preset's sun).
    public static string Tune(float exposure, float contrast, float saturation, float temperature, float sunR, float sunG, float sunB, float sunIntensity)
    {
        var p = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/UrbanLens_Look.asset");
        p.TryGet(out UnityEngine.Rendering.Universal.ColorAdjustments ca);
        ca.postExposure.Override(exposure); ca.contrast.Override(contrast); ca.saturation.Override(saturation);
        p.TryGet(out UnityEngine.Rendering.Universal.WhiteBalance wb); wb.temperature.Override(temperature);
        UnityEditor.EditorUtility.SetDirty(p);
        var e = Object.FindFirstObjectByType<UrbanLens.World.DioramaEnvironment>();
        var pr = e.Presets[e.Active];
        pr.sunColor = new Color(sunR, sunG, sunB); pr.sunIntensity = sunIntensity;
        e.Apply();
        return "tuned " + pr.name;
    }

    /// Clears a stuck run (leftover runner object, Running flag).
    public static string Reset() => UrbanLens.Dev.LookdevRunner.ResetState();

    public static string Status() =>
        UrbanLens.Dev.LookdevRunner.Running ? "running" : "done: " + UrbanLens.Dev.LookdevRunner.LastOutput;
}
