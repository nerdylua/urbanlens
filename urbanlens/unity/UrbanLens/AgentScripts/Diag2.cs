using UnityEngine; using System.Linq;
public static class Diag2 {
    public static string Tris() {
        var w = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
        var all = Resources.FindObjectsOfTypeAll<MeshFilter>().Where(f => f.sharedMesh != null && f.gameObject.scene.IsValid());
        var groups = all.GroupBy(f => f.transform.parent != null ? f.transform.parent.name : f.name)
            .Select(g => g.Key + ": " + g.Count() + " meshes, " + (g.Sum(f => (long)f.sharedMesh.GetIndexCount(0)) / 3 / 1000) + "k tris");
        return string.Join(" | ", groups);
    }
}
