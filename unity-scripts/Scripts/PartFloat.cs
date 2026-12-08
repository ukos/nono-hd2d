using UnityEngine;

// 浮遊する岩のゴーレム：各部品が、少しずつずれてゆっくり浮き沈みする
public class PartFloat : MonoBehaviour
{
    Transform[] parts; Vector3[] basePos; float[] phase;
    void Start()
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var mf in GetComponentsInChildren<MeshFilter>()) list.Add(mf.transform.parent != null && mf.transform.parent != transform ? mf.transform : mf.transform);
        parts = list.ToArray(); basePos = new Vector3[parts.Length]; phase = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++) { basePos[i] = parts[i].localPosition; phase[i] = i * 1.7f; }
    }
    void LateUpdate()
    {
        for (int i = 0; i < parts.Length; i++) if (parts[i] != null) parts[i].localPosition = basePos[i] + Vector3.up * (Mathf.Sin(Time.time * 1.1f + phase[i]) * 0.06f);
    }
}
