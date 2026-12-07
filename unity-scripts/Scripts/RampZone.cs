using System.Collections.Generic;
using UnityEngine;

// 登れる坂（階段の見た目に重ねる）。自分のローカル座標で、幅 ±halfW、奥行き z0→z1 の間に高さ h0→h1 の傾斜を作る。
// プレイヤーの高さ（transform.y）をこの傾斜に合わせる。
public class RampZone : MonoBehaviour
{
    public float halfW = 1f, z0 = 0f, z1 = 1f, h0 = 0f, h1 = 1f;
    static readonly List<RampZone> all = new List<RampZone>();
    void OnEnable() { all.Add(this); }
    void OnDisable() { all.Remove(this); }

    public static float Height(float x, float z)
    {
        float best = 0f;
        for (int i = 0; i < all.Count; i++)
        {
            var r = all[i]; if (r == null) continue;
            Vector3 l = r.transform.InverseTransformPoint(new Vector3(x, 0f, z));
            if (Mathf.Abs(l.x) > r.halfW || l.z < r.z0 || l.z > r.z1) continue;
            float h = Mathf.Lerp(r.h0, r.h1, (l.z - r.z0) / (r.z1 - r.z0));
            if (h > best) best = h;
        }
        return best;
    }
}
