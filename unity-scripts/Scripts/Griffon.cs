using System.Collections.Generic;
using UnityEngine;

// 大溪谷のグリフォン。空から舞い降りて、地面に降り立つ。攻撃はしてこない。
// 到着：遠くの空から、円を描くように高度を下げ、地面すれすれで羽ばたいて砂ぼこりを立てて着地する。
// 着地後：翼をたたみ、あたりを見回してのんびり過ごす。形は起動時に計算で作る（鷲の頭と翼、獅子の体）。
public class Griffon : MonoBehaviour
{
    [SerializeField] Material furMat, featherMat, wingMat, beakMat, eyeMat;
    [SerializeField] float size = 1.5f;
    [SerializeField] Vector4 area = new Vector4(-9f, 9f, 5f, 8f); // 降りる場所の範囲

    enum State { Wait, Fly, Land, Rest }
    State state = State.Wait; float stateT, waitT, flap;
    Transform player, body, neck, head, jaw, tail0, tail1;
    Transform wingL, wingR, outerL, outerR; readonly List<Transform> legs = new List<Transform>();
    Vector3 start, land; float landYaw;
    const float FlyTime = 11f;
    Vector3 Rest0 => land + Vector3.up * (1.35f * size);

    void Start()
    {
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        Build();
        transform.localScale = Vector3.one * size;
        SetPose(Vector3.down * 100f, 0f, 0f, 0f, 1f, 0f);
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

    // 前が +Z、上が +Y。体の長さは約 3.4m（size 倍する前）
    void Build()
    {
        body = Part(transform, "Body", Vector3.zero, null, null);
        Part(body, "Haunch", new Vector3(0, 0.1f, -0.9f), Golem.Lump(0.85f, 0.8f, 1.1f, 1, 0.06f), furMat);
        Part(body, "Belly", new Vector3(0, 0, 0.1f), Golem.Lump(0.8f, 0.75f, 1.2f, 2, 0.06f), furMat);
        Part(body, "Chest", new Vector3(0, 0.25f, 0.95f), Golem.Lump(0.85f, 0.9f, 0.85f, 3, 0.06f), featherMat);
        neck = Part(body, "Neck", new Vector3(0, 0.9f, 1.25f), Golem.Lump(0.5f, 0.7f, 0.5f, 4, 0.05f), featherMat); neck.localRotation = Quaternion.Euler(-20f, 0, 0);
        head = Part(neck, "Head", new Vector3(0, 0.75f, 0.25f), Golem.Lump(0.42f, 0.4f, 0.52f, 5, 0.04f), featherMat);
        Part(head, "BeakTop", new Vector3(0, -0.02f, 0.55f), Golem.Cone(0.25f, 0.8f, 6), beakMat).localRotation = Quaternion.Euler(90f, 0, 0);
        jaw = Part(head, "BeakLow", new Vector3(0, -0.2f, 0.4f), Golem.Cone(0.17f, 0.55f, 5), beakMat); jaw.localRotation = Quaternion.Euler(90f, 0, 0);
        foreach (float s in new[] { -1f, 1f })
        {
            Part(head, "Eye", new Vector3(s * 0.3f, 0.12f, 0.3f), Golem.Lump(0.08f, 0.08f, 0.06f, 6, 0.02f), eyeMat);
            var ear = Part(head, "Tuft", new Vector3(s * 0.2f, 0.4f, -0.1f), Golem.Cone(0.1f, 0.6f, 5), featherMat); ear.localRotation = Quaternion.Euler(-20f, 0, s * 15f);
        }
        var crest = Part(head, "Crest", new Vector3(0, 0.35f, -0.25f), Golem.Cone(0.14f, 0.7f, 5), featherMat); crest.localRotation = Quaternion.Euler(-40f, 0, 0);
        // しっぽ
        tail0 = Part(body, "Tail0", new Vector3(0, 0.15f, -1.8f), Golem.Lump(0.18f, 0.18f, 0.7f, 7, 0.05f), furMat); tail0.localRotation = Quaternion.Euler(-15f, 0, 0);
        tail1 = Part(tail0, "Tail1", new Vector3(0, 0, -0.75f), Golem.Lump(0.16f, 0.16f, 0.6f, 8, 0.05f), furMat);
        Part(tail1, "Tuft", new Vector3(0, 0, -0.75f), Golem.Lump(0.35f, 0.3f, 0.6f, 9, 0.2f), featherMat);
        // 脚：前脚は鷲の爪、後脚は獅子の足
        foreach (var (x, z, front) in new[] { (-0.5f, 0.85f, true), (0.5f, 0.85f, true), (-0.5f, -1.1f, false), (0.5f, -1.1f, false) })
        {
            var leg = Part(body, "Leg", new Vector3(x, -0.45f, z), Golem.Lump(0.2f, 0.65f, 0.2f, 20 + legs.Count, 0.06f), front ? featherMat : furMat);
            leg.localPosition += Vector3.down * 0.55f; // 脚の中心を足元寄りに
            var foot = Part(leg, "Foot", new Vector3(0, -0.55f, 0.15f), Golem.Lump(0.26f, 0.12f, 0.4f, 30 + legs.Count, 0.06f), front ? beakMat : furMat);
            for (int c = 0; c < 3; c++) { var cl = Part(foot, "Claw", new Vector3((c - 1) * 0.12f, 0, 0.38f), Golem.Cone(0.05f, 0.3f, 4), beakMat); cl.localRotation = Quaternion.Euler(80f, 0, 0); }
            legs.Add(leg);
        }
        // 翼：付け根（肩）→ 内翼 → 外翼（風切り羽が扇状に並ぶ）
        wingL = Wing(-1f, out outerL); wingR = Wing(1f, out outerR);
    }

    Transform Wing(float side, out Transform outer)
    {
        var sh = Part(body, side < 0 ? "WingL" : "WingR", new Vector3(side * 0.6f, 0.75f, 0.5f), null, null);
        var inner = Part(sh, "Inner", new Vector3(side * 1.25f, 0, 0), Golem.Lump(1.3f, 0.12f, 0.75f, 40, 0.05f), wingMat);
        for (int i = 0; i < 5; i++) Part(sh, "Cover", new Vector3(side * (0.4f + i * 0.5f), 0.1f, -0.2f - i * 0.05f), Golem.Lump(0.45f, 0.1f, 0.6f, 50 + i, 0.08f), featherMat);
        outer = Part(sh, "Outer", new Vector3(side * 2.5f, 0, 0), null, null);
        for (int i = 0; i < 7; i++)
        {
            float a = (i - 3) * 9f * side;   // 扇のひらき
            var f = Part(outer, "Feather", Vector3.zero, Golem.Lump(1.5f, 0.05f, 0.22f, 60 + i, 0.04f), wingMat);
            f.localPosition = Quaternion.Euler(0, a, 0) * new Vector3(side * 1.5f, 0, -0.1f * i + 0.2f);
            f.localRotation = Quaternion.Euler(0, a, 0);
        }
        return sh;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt;
        switch (state)
        {
            case State.Wait:
                if (player == null || RegionTransition.Busy) return;
                waitT += dt; if (waitT > 2.0f) Begin();
                return;
            case State.Fly: Fly(dt); break;
            case State.Land: LandPose(dt); break;
            case State.Rest: Rest(dt); break;
        }
    }

    void Begin()
    {
        float px = player.position.x; float x = Mathf.Clamp(px + (px > 0f ? -3f : 3f), area.x, area.y), z = Mathf.Lerp(area.z, area.w, 0.5f);
        land = new Vector3(x, Meadow.Height(x, z), z); landYaw = 180f + Random.Range(-25f, 25f);
        float side = px > 0f ? -1f : 1f;
        start = new Vector3(land.x + side * 30f, 9f, land.z + 22f);
        state = State.Fly; stateT = 0f; Debug.Log("GRIFFON fly");
    }

    Vector3 FlyPos(float u)
    {
        float e = Mathf.SmoothStep(0f, 1f, u * 0.9f + 0.1f * u * u);
        Vector3 p = Vector3.Lerp(start, land, e);
        float turns = u * 1.25f * Mathf.PI * 2f, r = (1f - u) * (1f - u) * 7f;
        p += new Vector3(Mathf.Cos(turns) - 1f, 0f, Mathf.Sin(turns)) * r;
        p.y = land.y + 1.35f * size + Mathf.Pow(1f - u, 1.6f) * (start.y - land.y) + Mathf.Sin(u * 9f) * 0.5f * (1f - u);
        return p;
    }

    void Fly(float dt)
    {
        float u = Mathf.Clamp01(stateT / FlyTime);
        Vector3 p = FlyPos(u), q = FlyPos(Mathf.Min(1f, u + 0.02f)); Vector3 dir = q - p;
        float yaw = u < 0.97f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : landYaw;
        float landing = Mathf.SmoothStep(0f, 1f, (u - 0.82f) / 0.18f);
        yaw = Mathf.LerpAngle(yaw, landYaw, landing);
        float pitch = Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg, -20f, 35f) * (1f - landing) - landing * 22f;
        float bank = Mathf.Clamp(Mathf.DeltaAngle(transform.eulerAngles.y, yaw) * -1.5f, -35f, 35f) * (1f - landing);
        // 羽ばたき：舞い降りる間は大きくゆっくり、着地の直前は素早く
        flap += dt * Mathf.Lerp(3.2f, 8.5f, landing);
        SetPose(p, yaw, pitch, bank, 0f, 1f);
        if (landing > 0.5f && Random.value < dt * 16f) FluffFx.Burst(new Vector3(p.x, land.y, p.z), 2, 2.2f, 2.8f);
        if (u >= 1f) { state = State.Land; stateT = 0f; CameraFollow.Kick(0.18f); FluffFx.Burst(land, 14, 2.6f, 3.2f); Debug.Log("GRIFFON land"); }
    }

    // 翼をたたむ
    void LandPose(float dt)
    {
        float k = Mathf.SmoothStep(0f, 1f, stateT / 1.6f);
        flap += dt * Mathf.Lerp(6f, 0f, k);
        SetPose(Rest0, landYaw, 0f, 0f, 1f - k, 1f);
        if (stateT > 1.8f) { state = State.Rest; stateT = 0f; }
    }

    void Rest(float dt)
    {
        float s = Time.time;
        // あたりを見回し、ときどき翼を少しひろげて、くちばしを鳴らす
        float look = Mathf.Sin(s * 0.5f) * 40f, spread = Mathf.Max(0f, Mathf.Sin(s * 0.23f) - 0.8f) * 2.5f;
        SetPose(Rest0, landYaw + Mathf.Sin(s * 0.11f) * 25f, 0f, 0f, spread * 0.4f, 1f, look);
    }

    // fold: 0=ひろげる 1=たたむ。wingFlap: 0..1
    void SetPose(Vector3 p, float yaw, float pitch, float bank, float fold, float ground, float look = 0f)
    {
        transform.position = p;
        transform.rotation = Quaternion.Euler(pitch, yaw, bank);
        bool air = state == State.Fly;
        float f = Mathf.Sin(flap);
        float upDown = air ? f * 38f + 8f : 0f;
        foreach (var (w, o, s) in new[] { (wingL, outerL, -1f), (wingR, outerR, 1f) })
        {
            // ひろげたとき：付け根は上下に、外翼は遅れてしなる。たたむとき：後ろへ折る
            float spread = 1f - fold;
            w.localRotation = Quaternion.Euler(0, s * -fold * 70f, s * (upDown * spread - fold * 55f + 0f));
            o.localRotation = Quaternion.Euler(0, s * -fold * 130f, s * (Mathf.Sin(flap - 0.8f) * 24f * spread * (air ? 1f : 0f) - fold * 40f));
        }
        neck.localRotation = Quaternion.Euler(-20f + (air ? 15f : 0f), look, 0);
        head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 0.7f) * 6f, 0, 0);
        jaw.localRotation = Quaternion.Euler(90f + Mathf.Max(0f, Mathf.Sin(Time.time * 1.9f) - 0.85f) * 120f, 0, 0);
        tail0.localRotation = Quaternion.Euler(-15f + Mathf.Sin(Time.time * 1.1f) * 5f, Mathf.Sin(Time.time * 0.9f) * 12f, 0);
        // 飛んでいる間は脚をたたみ、降りるときに伸ばす
        float tuck = air ? Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, (stateT / FlyTime - 0.78f) / 0.2f)) : 0f;
        foreach (var leg in legs) leg.localRotation = Quaternion.Euler(tuck * -70f, 0, 0);
    }
}
