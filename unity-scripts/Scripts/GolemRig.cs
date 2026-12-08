using UnityEngine;

// 巨人のモデル（Giant Monster Model - Golem）の動かし方。アニメーションのデータは無いので、骨をコードで振る。
// 回す軸は、体の向き（根元の右・前）から決める（骨ごとの向きのくせに左右されないように）。
public class GolemRig : MonoBehaviour
{
    public float armDown = 72f;     // 腕を下ろす角度（T ポーズから）。符号は左右で逆
    public float armSign = -1f; public float elbow = 18f;      // 腕を下ろす向き（モデルによって逆なので調整できる）
    Transform root; Transform thighL, thighR, shinL, shinR, uaL, uaR, faL, faR, spine, chest, head, hips;
    Transform[] all; Quaternion[] baseLocal; Vector3 hipsLocal0; Vector3 last; float phase, speed;

    static Transform Find(Transform t, string n) { if (t.name == n) return t; foreach (Transform c in t) { var r = Find(c, n); if (r != null) return r; } return null; }
    void Awake()
    {
        root = transform;
        thighL = Find(root, "B-thigh.L"); thighR = Find(root, "B-thigh.R"); shinL = Find(root, "B-shin.L"); shinR = Find(root, "B-shin.R");
        uaL = Find(root, "B-upperArm.L"); uaR = Find(root, "B-upperArm.R"); faL = Find(root, "B-forearm.L"); faR = Find(root, "B-forearm.R");
        spine = Find(root, "B-spine"); chest = Find(root, "B-chest"); head = Find(root, "B-head"); hips = Find(root, "B-hips");
        // 親から子の順（根元に近い骨が先）
        all = new[] { spine, chest, head, thighL, thighR, shinL, shinR, uaL, uaR, faL, faR };
        baseLocal = new Quaternion[all.Length]; for (int i = 0; i < all.Length; i++) baseLocal[i] = all[i] != null ? all[i].localRotation : Quaternion.identity;
        if (hips != null) hipsLocal0 = hips.localPosition;
        last = transform.position;
    }

    // 体の向き（root）基準の軸まわりに、骨を deg 回す。親の動きは子に引き継がれる
    void Rot(Transform b, Vector3 axisWorld, float deg) { if (b != null) b.rotation = Quaternion.AngleAxis(deg, axisWorld) * b.rotation; }

    // アニメーション（Animator）の後に上書きする
    void LateUpdate() { Pose(Time.deltaTime); }

    public void Pose(float dt)
    {
        dt = Mathf.Max(dt, 0.0001f);
        float v = (transform.position - last).magnitude / dt; last = transform.position;
        speed = Mathf.Lerp(speed, Mathf.Clamp01(v / Mathf.Max(0.001f, 1.1f * Mathf.Max(1f, transform.lossyScale.y) * 0.7f)), 1f - Mathf.Exp(-5f * dt));
        phase += dt * (1.3f + speed * 2.2f);
        float s = Mathf.Sin(phase) * speed, br = Mathf.Sin(phase * 0.5f), c = Mathf.Cos(phase) * speed;
        for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].localRotation = baseLocal[i];
        Vector3 right = root.right, fwd = root.forward, up = root.up;
        Rot(spine, up, s * 5f); Rot(chest, up, -s * 4f + br * 1.5f); Rot(head, up, s * 2f);
        Rot(thighL, right, s * 26f); Rot(thighR, right, -s * 26f);
        Rot(shinL, right, Mathf.Max(0f, -s) * 30f); Rot(shinR, right, Mathf.Max(0f, s) * 30f);
        // 腕：T ポーズから下ろし、肘を軽く曲げ、歩くと前後に振る
        Rot(uaL, fwd, -armSign * armDown); Rot(uaR, fwd, armSign * armDown);
        Rot(uaL, right, -s * 22f + br * 2f); Rot(uaR, right, s * 22f - br * 2f);
        Rot(faL, right, elbow); Rot(faR, right, elbow);
        if (hips != null) hips.localPosition = hipsLocal0 + Vector3.up * (Mathf.Abs(c) * 0.04f + br * 0.01f);
    }
}
