using UnityEngine;
public static class Diag {
    public static string Trees(float yaw, float pitch, float dist, float px, float pz) {
        var o = Object.FindFirstObjectByType<UrbanLens.Camera.OrbitCamera>();
        o.SetView(yaw, pitch, dist, new Vector2(px, pz));
        var tf = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>().GetComponent<UrbanLens.World.TreeField>();
        var t = typeof(UrbanLens.World.TreeField); var f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        t.GetMethod("Rebucket", f).Invoke(tf, new object[] { Camera.main.transform.position });
        int n(string name) => ((System.Collections.Generic.List<Matrix4x4>)t.GetField(name, f).GetValue(tf)).Count;
        var a = (Mesh)t.GetField("lodNear", f).GetValue(tf); var b = (Mesh)t.GetField("lodMid", f).GetValue(tf);
        long tri(Mesh m) { long s = 0; for (int i = 0; i < m.subMeshCount; i++) s += m.GetIndexCount(i) / 3; return s; }
        return $"near {n("near")} x {tri(a)} tris, mid {n("mid")} x {tri(b)}, far {n("far")}; total ~{(n("near")*tri(a)+n("mid")*tri(b))/1e6:F1}M tris (x shadow cascades)";
    }
}
