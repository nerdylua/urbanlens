using UnityEditor; using UnityEngine;
public static class Cam {
    // args: yaw, pitch, distance, panX, panZ
    public static string Set(float yaw, float pitch, float dist, float px, float pz) {
        var o = Object.FindFirstObjectByType<UrbanLens.Camera.OrbitCamera>();
        var t = typeof(UrbanLens.Camera.OrbitCamera);
        var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        t.GetField("yaw", f).SetValue(o, yaw); t.GetField("pitch", f).SetValue(o, pitch);
        t.GetField("distance", f).SetValue(o, dist); t.GetField("panOffset", f).SetValue(o, new Vector3(px, 0, pz));
        t.GetField("minPitch", f).SetValue(o, 1f); t.GetField("maxPitch", f).SetValue(o, 89.9f);
        return "ok";
    }
    public static string Layers(bool on) {
        var m = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        foreach (UrbanLens.Core.LandCoverClass c in System.Enum.GetValues(typeof(UrbanLens.Core.LandCoverClass))) m.SetLayerVisible(c, on);
        return "ok";
    }
    public static string Year(int y) {
        var m = Object.FindFirstObjectByType<UrbanLens.Core.StudyAreaManager>();
        m.SetYear(y == 2018 ? UrbanLens.Core.OverlayLayerController.Year.Y2018 : UrbanLens.Core.OverlayLayerController.Year.Y2025);
        return "ok";
    }
    public static string HideUI(bool hide) {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = !hide;
        return "ok";
    }

    /// Renders the main camera at a fixed resolution (no UI) and writes a PNG under the project root.
    public static string Shot(string path, int w, int h) {
        var cam = Camera.main;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        var prev = cam.targetTexture; cam.targetTexture = rt; cam.aspect = (float)w / h;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        cam.targetTexture = prev; cam.ResetAspect(); RenderTexture.active = null;
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path)));
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        return System.IO.Path.GetFullPath(path);
    }
}
