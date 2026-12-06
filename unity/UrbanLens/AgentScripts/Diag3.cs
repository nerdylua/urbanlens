using UnityEngine;
public static class Diag3
{
    public static string Run()
    {
        string s = "";
        foreach (var r in Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>().GetComponentsInChildren<MeshRenderer>(true))
            if (r.sharedMaterial && (r.sharedMaterial.name.Contains("Ground") || r.name.Contains("Terrain") || r.name.Contains("Ground")))
            {
                var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b);
                s += r.name + " mat=" + r.sharedMaterial.name + " parent=" + (r.transform.parent ? r.transform.parent.name : "") + " en=" + r.enabled + " act=" + r.gameObject.activeInHierarchy + " sh=" + (r.sharedMaterial ? r.sharedMaterial.shader.name : "null")
                   + " mask=" + (b.GetTexture("_GroundMask") ? b.GetTexture("_GroundMask").name : "-") + "\n";
            }
        return s;
    }
}
