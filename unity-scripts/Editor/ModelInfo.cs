using UnityEditor;
using UnityEngine;

public static class ModelInfo
{
    public static void Run()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/ThirdParty/Altar", "Assets/ThirdParty/Palm" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            Bounds b = new Bounds(); bool first = true; int tris = 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                var mb = mf.sharedMesh.bounds; var t = mf.transform;
                var c = t.TransformPoint(mb.center); var e = Vector3.Scale(mb.extents, t.lossyScale);
                var bb = new Bounds(c, e * 2f); if (first) { b = bb; first = false; } else b.Encapsulate(bb);
                tris += mf.sharedMesh.triangles.Length / 3;
            }
            Debug.Log($"MODELINFO {p} size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) tris={tris}");
        }
    }
}
