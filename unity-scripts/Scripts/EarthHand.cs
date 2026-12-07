using System.Collections.Generic;
using UnityEngine;

// 黄昏の地：地面から、土でできた大きな右手が肘まで生えてきて、ぐっぱぐっぱと開いたり閉じたりする（高さ約5m）。
// 手のひらは手前（カメラ側）を向く。形は起動時に計算で作る。
public class EarthHand : MonoBehaviour
{
    [SerializeField] Material earthMat, darkMat;
    [SerializeField] Vector2 at = new Vector2(-7.0f, 5.6f);
    [SerializeField] float size = 1f;

    const float ForeLen = 2.9f, PalmH = 1.7f;
    Transform arm, wrist, palm; readonly List<Transform[]> fingers = new List<Transform[]>(); Transform[] thumb;
    Transform player; float waitT, stateT, rise; int stage; // 0 待つ 1 せり上がる 2 ぐっぱ
    static readonly float[] Len = { 1.25f, 1.55f, 1.45f, 1.1f };
    static readonly float[] X = { -0.78f, -0.27f, 0.27f, 0.78f };

    void Start()
    {
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        Build();
        transform.localScale = Vector3.one * size;
        Pose(0f, 0f);
    }

    Transform Part(Transform parent, string name, Vector3 local, Mesh mesh, Material mat)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = local;
        if (mesh != null)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
        }
        return go.transform;
    }

    // 上が +Y、手のひらが -Z（手前）向き
    void Build()
    {
        arm = Part(transform, "Arm", Vector3.zero, null, null);
        Part(arm, "Elbow", new Vector3(0, 0.2f, 0), Golem.Lump(1.25f, 1.0f, 1.2f, 1, 0.14f), earthMat);
        Part(arm, "Fore", new Vector3(0, ForeLen * 0.5f, 0), Golem.Lump(0.95f, ForeLen * 0.55f, 0.85f, 2, 0.14f), earthMat);
        Part(arm, "Chunk1", new Vector3(0.5f, 1.0f, -0.55f), Golem.Lump(0.45f, 0.4f, 0.4f, 3, 0.2f), earthMat);
        Part(arm, "Chunk2", new Vector3(-0.55f, 1.8f, -0.4f), Golem.Lump(0.4f, 0.5f, 0.35f, 4, 0.2f), earthMat);
        wrist = Part(arm, "Wrist", new Vector3(0, ForeLen, 0), null, null);
        palm = Part(wrist, "Palm", new Vector3(0, PalmH * 0.45f, 0), Golem.Lump(1.2f, PalmH * 0.62f, 0.5f, 5, 0.1f), earthMat);
        for (int i = 0; i < 4; i++)
        {
            var root = Part(wrist, "Finger" + i, new Vector3(X[i], PalmH * 0.95f, 0), null, null);
            var segs = new Transform[3]; Transform parent = root; float l = Len[i];
            for (int j = 0; j < 3; j++)
            {
                float len = l * (j == 0 ? 0.42f : j == 1 ? 0.33f : 0.25f), r = 0.3f - j * 0.04f;
                var pivot = j == 0 ? root : Part(parent, "J" + j, new Vector3(0, l * (j == 1 ? 0.42f : 0.33f), 0), null, null);
                Part(pivot, "Seg", new Vector3(0, len * 0.5f, 0), Golem.Lump(r, len * 0.58f, r, 10 + i * 4 + j, 0.15f), earthMat);
                segs[j] = pivot; parent = pivot;
            }
            fingers.Add(segs);
        }
        // 親指（手のひらの右側から斜めに）
        thumb = new Transform[2];
        var t0 = Part(wrist, "Thumb", new Vector3(1.0f, PalmH * 0.3f, 0), null, null); t0.localRotation = Quaternion.Euler(0, 0, -50f);
        Part(t0, "Seg", new Vector3(0, 0.45f, 0), Golem.Lump(0.34f, 0.55f, 0.34f, 40, 0.15f), earthMat);
        var t1 = Part(t0, "J1", new Vector3(0, 0.9f, 0), null, null); Part(t1, "Seg", new Vector3(0, 0.35f, 0), Golem.Lump(0.3f, 0.42f, 0.3f, 41, 0.15f), earthMat);
        thumb[0] = t0; thumb[1] = t1;
        // 爪のような黒っぽい割れ目（指先）
        foreach (var f in fingers) Part(f[2], "Tip", new Vector3(0, 0.38f, -0.1f), Golem.Lump(0.22f, 0.18f, 0.2f, 50, 0.1f), darkMat);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt;
        if (stage == 0)
        {
            if (player == null || RegionTransition.Busy) return;
            waitT += dt; if (waitT > 1.8f) { stage = 1; stateT = 0f; Debug.Log("HAND rise"); }
            return;
        }
        if (stage == 1)
        {
            rise = Mathf.Clamp01(stateT / 3.6f);
            CameraFollow.Kick(0.06f * (1f - rise) + 0.02f);
            if (Random.value < dt * 12f) FluffFx.Burst(new Vector3(transform.position.x + Random.Range(-1.8f, 1.8f), transform.position.y, transform.position.z + Random.Range(-1.4f, 1.4f)), 2, 2.4f, 1.6f);
            if (rise >= 1f) { stage = 2; stateT = 0f; CameraFollow.Kick(0.3f); FluffFx.Burst(transform.position, 12, 3f, 3.2f); Debug.Log("HAND grip"); }
        }
        Pose(Mathf.SmoothStep(0f, 1f, rise), stage == 2 ? stateT : 0f);
    }

    // rise: 0..1 地面から出る割合　t: ぐっぱの時間
    void Pose(float k, float t)
    {
        float s = size;
        float depth = (ForeLen + PalmH + 1.8f) * (1f - k);
        float x = at.x, z = at.y;
        transform.position = new Vector3(x, Meadow.Height(x, z) - depth * s, z);
        transform.rotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 0.3f) * 6f, 0);
        arm.localRotation = Quaternion.Euler(-6f + Mathf.Sin(Time.time * 0.8f) * 3f, 0, Mathf.Sin(Time.time * 0.6f) * 3f);
        // ぐっぱ：0=ぱー（ひろげる）… 1=ぐー（握る）。ぐーの時間を少し長く
        float c = stage == 2 ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sin(t * 2.0f) * 1.4f + 0.5f)) : 0f;
        wrist.localRotation = Quaternion.Euler(-8f * c + 8f * (1f - c), 0, 0);
        for (int i = 0; i < fingers.Count; i++)
        {
            var f = fingers[i];
            float spread = (i - 1.5f) * 7f * (1f - c);
            f[0].localRotation = Quaternion.Euler(-c * 80f, 0, -spread);   // 手前（-Z）へ曲げる
            f[1].localRotation = Quaternion.Euler(-c * 95f, 0, 0);
            f[2].localRotation = Quaternion.Euler(-c * 75f, 0, 0);
        }
        thumb[0].localRotation = Quaternion.Euler(-c * 35f, 0, -50f + c * 30f);
        thumb[1].localRotation = Quaternion.Euler(-c * 45f, 0, 0);
    }
}
