using UnityEditor; using UnityEngine; using System.Linq;
public static class Diag5
{
    public static string Run()
    {
        AssetDatabase.Refresh();
        string s = "";
        foreach (var p in new[] { "Assets/ThirdParty/PolyHaven/IslandTree01/IslandTree01_LOD_A.fbx", "Assets/ThirdParty/PolyHaven/IslandTree01/IslandTree01_LOD_B.fbx", "Assets/ThirdParty/Sketchfab/CoconutPalm/CoconutPalm_LOD_A.fbx" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            var mr = go.GetComponentInChildren<MeshRenderer>(); var mf = go.GetComponentInChildren<MeshFilter>();
            var m = mf.sharedMesh;
            s += p.Substring(p.LastIndexOf('/') + 1) + ": sub=" + m.subMeshCount + " mats=[" + string.Join(",", mr.sharedMaterials.Select(x => x ? x.name : "null")) + "] bounds c=" + m.bounds.center.ToString("F2") + " ext=" + m.bounds.extents.ToString("F2")
               + " tris=" + string.Join("/", Enumerable.Range(0, m.subMeshCount).Select(i => m.GetIndexCount(i) / 3)) + " childScale=" + mf.transform.localScale.ToString("F3") + " rot=" + mf.transform.localRotation.eulerAngles.ToString("F0") + "\n";
        }
        return s;
    }
}
