using System.Collections.Generic;
using UnityEngine;

// 妖怪の里の九尾の狐（体長約6m）。里の東側の地面から姿を現し、ゆっくり空へ舞い上がって、里の上を飛ぶ。攻撃はしてこない。
// 九本の尾は扇のように広がってゆらめき、尾の先に青白い狐火がともる。形は起動時に計算で作る。
public class NineTailedFox : MonoBehaviour
{
    [SerializeField] Material furMat, goldMat, darkMat, fireMat, eyeMat;
    [SerializeField] float size = 1.7f;
    [SerializeField] Vector2 emergeAt = new Vector2(13.5f, 4.2f);       // 現れる場所（里の東側）
    [SerializeField] Vector3 center = new Vector3(0f, 4.4f, 7f);        // 飛ぶ道の中心
    [SerializeField] Vector3 radius = new Vector3(21f, 1.1f, 8f);

    const int TailN = 9, TailSeg = 5;
    enum State { Wait, Emerge, Ascend, Fly }
    State state = State.Wait; float stateT, waitT, riseOff = 5f, flyU, tailPhase;
    Transform player, body, neck, head, jaw; readonly Transform[][] tails = new Transform[TailN][]; readonly Transform[] flames = new Transform[TailN];
    readonly List<Transform> legs = new List<Transform>(); readonly List<Transform> ears = new List<Transform>();
    Vector3 pos; float yaw, pitch, bank;
    Vector3 ascendFrom;

    void Start()
    {
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        furMat.SetTexture("_BaseMap", FurTexture());
        Build();
        transform.localScale = Vector3.one * size;
        pos = new Vector3(emergeAt.x, 0f, emergeAt.y); yaw = -100f;
        Pose(0f);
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

    // 前が +Z、上が +Y。鼻先から尾の付け根まで約 3.6m（size 倍する前）
    void Build()
    {
        body = Part(transform, "Body", Vector3.zero, null, null);
        Part(body, "Chest", new Vector3(0, 0.05f, 0.7f), Golem.Lump(0.62f, 0.7f, 0.85f, 1, 0.05f), furMat);
        Part(body, "Belly", new Vector3(0, 0, -0.2f), Golem.Lump(0.58f, 0.58f, 0.9f, 2, 0.05f), furMat);
        Part(body, "Haunch", new Vector3(0, 0.05f, -1.1f), Golem.Lump(0.62f, 0.65f, 0.75f, 3, 0.05f), furMat);
        Part(body, "Ruff", new Vector3(0, 0.15f, 1.2f), Golem.Lump(0.7f, 0.6f, 0.45f, 4, 0.2f), furMat); // 胸の毛
        neck = Part(body, "Neck", new Vector3(0, 0.55f, 1.2f), Golem.Lump(0.3f, 0.55f, 0.3f, 5, 0.05f), furMat); neck.localRotation = Quaternion.Euler(-30f, 0, 0);
        head = Part(neck, "Head", new Vector3(0, 0.62f, 0.2f), Golem.Lump(0.38f, 0.33f, 0.45f, 6, 0.04f), furMat);
        Part(head, "Snout", new Vector3(0, -0.07f, 0.5f), Golem.Lump(0.16f, 0.14f, 0.42f, 7, 0.04f), furMat);
        Part(head, "Nose", new Vector3(0, -0.04f, 0.9f), Golem.Lump(0.08f, 0.07f, 0.07f, 8, 0.02f), darkMat);
        jaw = Part(head, "Jaw", new Vector3(0, -0.22f, 0.45f), Golem.Lump(0.12f, 0.06f, 0.34f, 9, 0.04f), furMat);
        foreach (float s in new[] { -1f, 1f })
        {
            var e = Part(head, "Ear", new Vector3(s * 0.22f, 0.36f, -0.12f), Golem.Cone(0.17f, 0.8f, 6), furMat); e.localRotation = Quaternion.Euler(-10f, 0, s * 12f); ears.Add(e);
            Part(e, "EarTip", new Vector3(0, 0.55f, 0), Golem.Cone(0.1f, 0.3f, 5), darkMat);
            Part(head, "Eye", new Vector3(s * 0.2f, 0.1f, 0.34f), Golem.Lump(0.09f, 0.05f, 0.05f, 10, 0.02f), eyeMat).localRotation = Quaternion.Euler(0, 0, s * -20f);
            var cheek = Part(head, "Cheek", new Vector3(s * 0.32f, -0.12f, 0.05f), Golem.Cone(0.1f, 0.38f, 5), furMat); cheek.localRotation = Quaternion.Euler(-80f, s * 25f, 0);
            Part(head, "Mark", new Vector3(s * 0.16f, 0.2f, 0.4f), Golem.Lump(0.015f, 0.12f, 0.02f, 11, 0.01f), goldMat);
        }
        Part(head, "Brow", new Vector3(0, 0.3f, 0.3f), Golem.Lump(0.05f, 0.05f, 0.02f, 12, 0.01f), goldMat);
        // 脚：飛ぶときはたたむ
        foreach (var (x, z) in new[] { (-0.38f, 0.9f), (0.38f, 0.9f), (-0.38f, -1.1f), (0.38f, -1.1f) })
        {
            var leg = Part(body, "Leg", new Vector3(x, -0.4f, z), Golem.Lump(0.12f, 0.6f, 0.12f, 20 + legs.Count, 0.05f), furMat); leg.localPosition += Vector3.down * 0.3f;
            Part(leg, "Paw", new Vector3(0, -0.6f, 0.05f), Golem.Lump(0.14f, 0.08f, 0.2f, 30 + legs.Count, 0.05f), darkMat);
            legs.Add(leg);
        }
        // 九本の尾：扇のように広げ、太い房にする。先に狐火
        for (int i = 0; i < TailN; i++)
        {
            float a = (i - 4) * 17f;                              // 扇のひらき（左右）
            float elev = 28f + 14f * Mathf.Cos((i - 4) * 0.35f);   // まん中ほど高く
            var root = Part(body, "Tail" + i, new Vector3(0, 0.2f, -1.7f), null, null);
            root.localRotation = Quaternion.Euler(-elev, 180f + a, 0f);
            var segs = new Transform[TailSeg]; Transform parent = root;
            for (int j = 0; j < TailSeg; j++)
            {
                float len = 0.85f, r = 0.28f * Mathf.Sin(Mathf.PI * (0.25f + 0.75f * j / (TailSeg - 1f)) * 0.9f) + 0.1f;
                var pivot = j == 0 ? root : Part(parent, "S" + j, new Vector3(0, 0, len * 0.95f), null, null);
                Part(pivot, "Fur", new Vector3(0, 0, len * 0.5f), Golem.Lump(r, r, len * 0.62f, 40 + i * 6 + j, 0.12f), j >= TailSeg - 2 ? goldMat : furMat);
                segs[j] = pivot; parent = pivot;
            }
            tails[i] = segs;
            var flame = Part(segs[TailSeg - 1], "Fire", new Vector3(0, 0.3f, 1.2f), Golem.Lump(0.13f, 0.2f, 0.13f, 90 + i, 0.15f), fireMat);
            flames[i] = flame;
        }
    }

    // ふわふわした毛並み（縦の筋ののような濃淡）
    static Texture2D FurTexture()
    {
        const int N = 128; var px = new Color[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float n = Mathf.PerlinNoise(x * 0.35f, y * 0.04f) * 0.6f + Mathf.PerlinNoise(x * 0.9f + 7f, y * 0.12f) * 0.4f;
            float v = 0.82f + n * 0.3f;
            px[y * N + x] = new Color(v, v * 0.97f, v * 0.9f, 1f);
        }
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat }; t.SetPixels(px); t.Apply();
        return t;
    }

    Vector3 PathAt(float u)
    {
        float a = u * 0.028f;
        return new Vector3(center.x + Mathf.Cos(a) * radius.x, center.y + Mathf.Sin(a * 2.3f) * radius.y, center.z + Mathf.Sin(a) * radius.z);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt; tailPhase += dt;
        switch (state)
        {
            case State.Wait:
                if (player == null || RegionTransition.Busy) return;
                waitT += dt; if (waitT > 2.0f) { state = State.Emerge; stateT = 0f; Debug.Log("FOX emerge"); }
                break;
            case State.Emerge:
            {   // 地面からせり上がり、立ち上がる
                float k = Mathf.Clamp01(stateT / 4.5f);
                riseOff = 5f * Mathf.Pow(1f - k, 1.7f);
                if (Random.value < dt * 12f) FluffFx.Burst(new Vector3(pos.x + Random.Range(-2f, 2f), Meadow.Height(pos.x, pos.z), pos.z + Random.Range(-1.6f, 1.6f)), 2, 2.4f, 1.6f);
                CameraFollow.Kick(0.05f * (1f - k) + 0.01f);
                if (k >= 1f) { state = State.Ascend; stateT = 0f; ascendFrom = pos; riseOff = 0f; CameraFollow.Kick(0.2f); FluffFx.Burst(new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), 10, 3f, 3f); Debug.Log("FOX ascend"); }
                break;
            }
            case State.Ascend:
            {   // 地を蹴ってふわりと浮き、飛ぶ道へ
                float k = Mathf.SmoothStep(0f, 1f, stateT / 5f);
                flyU += dt * 5f;
                Vector3 target = PathAt(flyU);
                pos = Vector3.Lerp(ascendFrom, target, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.8f;
                if (k >= 1f) { state = State.Fly; stateT = 0f; Debug.Log("FOX fly"); }
                break;
            }
            case State.Fly:
                flyU += dt * 5f; pos = PathAt(flyU);
                break;
        }
        Pose(dt);
    }

    void Pose(float dt)
    {
        bool air = state == State.Fly || state == State.Ascend;
        Vector3 ground = new Vector3(pos.x, 0f, pos.z);
        if (state == State.Fly || state == State.Ascend)
        {
            Vector3 ahead = PathAt(flyU + 3f) - PathAt(flyU); ahead.y *= 0.6f;
            float wantYaw = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            if (state == State.Ascend) wantYaw = Mathf.LerpAngle(yaw, wantYaw, 0.05f);
            float prev = yaw; yaw = Mathf.LerpAngle(yaw, wantYaw, 1f - Mathf.Exp(-3f * Mathf.Max(dt, 0.001f)));
            bank = Mathf.Lerp(bank, Mathf.Clamp(Mathf.DeltaAngle(prev, yaw) * -12f, -25f, 25f), 0.1f);
            pitch = Mathf.Lerp(pitch, Mathf.Clamp(-ahead.y * 6f, -20f, 20f) + Mathf.Sin(tailPhase * 1.4f) * 2.5f, 0.1f);
            transform.position = pos + Vector3.up * (Mathf.Sin(tailPhase * 1.3f) * 0.25f);
        }
        else
        {   // 地面に立つ（里のほうを向く）
            transform.position = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) + 1.3f * size - riseOff * size, pos.z);
            pitch = 0f; bank = 0f;
        }
        transform.rotation = Quaternion.Euler(pitch, yaw, bank);
        float legTuck = air ? Mathf.SmoothStep(0f, 1f, state == State.Ascend ? stateT / 2f : 1f) : 0f;
        for (int i = 0; i < legs.Count; i++) legs[i].localRotation = Quaternion.Euler(legTuck * (i < 2 ? -75f : 70f) + Mathf.Sin(tailPhase * 1.5f + i) * 5f, 0, 0);
        neck.localRotation = Quaternion.Euler(-30f + (air ? 18f : 0f) + Mathf.Sin(tailPhase * 0.8f) * 3f, Mathf.Sin(tailPhase * 0.5f) * 10f, 0);
        jaw.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(tailPhase * 1.1f) - 0.9f) * 60f, 0, 0);
        foreach (var e in ears) e.localRotation = Quaternion.Euler(-10f + Mathf.Sin(tailPhase * 3f) * 4f, 0, e.localEulerAngles.z > 180f ? -12f : 12f);
        // 尾：ゆらゆら（先ほど大きく、位相をずらす）
        for (int i = 0; i < TailN; i++)
            for (int j = 1; j < TailSeg; j++)
            {
                float ph = tailPhase * 1.7f + i * 0.8f - j * 0.7f;
                tails[i][j].localRotation = Quaternion.Euler(Mathf.Sin(ph) * 9f * j * 0.5f, Mathf.Sin(ph * 0.8f + 1f) * 11f * j * 0.5f, 0);
            }
        for (int i = 0; i < TailN; i++) if (flames[i] != null) { float s = 1f + 0.35f * Mathf.Sin(tailPhase * 6f + i * 2f); flames[i].localScale = new Vector3(s, 1f + 0.5f * Mathf.Sin(tailPhase * 7f + i), s); }
    }
}
