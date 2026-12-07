using System.Collections.Generic;
using UnityEngine;

// 凍った湖の範囲。この上は歩けるが、加減速がゆっくりになって滑る（縁は池と同じ式でゆがめてある）
public class IceZone : MonoBehaviour
{
    public Vector2 center; public float radius;
    static readonly List<IceZone> all = new List<IceZone>();
    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }
    static float Wob(float a) => 1f + 0.14f * Mathf.Sin(a * 3f + 1f) + 0.08f * Mathf.Sin(a * 7f + 2f) + 0.05f * Mathf.Sin(a * 13f);
    public static bool On(float x, float z)
    {
        foreach (var i in all)
        {
            float dx = x - i.center.x, dz = z - i.center.y;
            float rr = i.radius * Wob(Mathf.Atan2(dz, dx));
            if (dx * dx + dz * dz < rr * rr) return true;
        }
        return false;
    }
}
