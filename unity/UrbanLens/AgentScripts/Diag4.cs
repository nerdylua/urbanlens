using UnityEditor; using UnityEngine;
public static class Diag4
{
    public static string Run()
    {
        string s = "";
        foreach (var p in new[] { "Assets/ThirdParty/PolyHaven/JacarandaTree/Jacaranda_LOD_A.fbx", "Assets/ThirdParty/PolyHaven/JacarandaTree/Jacaranda_LOD_B.fbx" })
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(p))
                if (m is Mesh mesh) s += p.Substring(p.LastIndexOf('/') + 1) + " " + mesh.name + " bounds c=" + mesh.bounds.center.ToString("F2") + " ext=" + mesh.bounds.extents.ToString("F2") + " sub=" + mesh.subMeshCount + " v=" + mesh.vertexCount + "\n";
        var tf = Object.FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>().GetComponent<UrbanLens.World.TreeField>();
        var so = new SerializedObject(tf);
        s += "near=" + so.FindProperty("lodNear").objectReferenceValue + " mid=" + so.FindProperty("lodMid").objectReferenceValue + " imp=" + so.FindProperty("impostorMaterial").objectReferenceValue;
        for (int i = 0; i < so.FindProperty("lodNearMaterials").arraySize; i++) s += " nm" + i + "=" + so.FindProperty("lodNearMaterials").GetArrayElementAtIndex(i).objectReferenceValue;
        return s;
    }
}
