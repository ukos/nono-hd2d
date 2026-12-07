using System.Collections.Generic;
using UnityEngine;

// 灼砂の砂漠の巨大な砂のゴーレム。
// ・プレイヤーが砂漠に入ると、地面の下からせり上がって姿を現す（通常のカメラでは腰から下しか映らない大きさ）
// ・プレイヤーを狙わない。ゆっくりうろうろ歩き、ときどき地面にパンチする
// 形は起動時に計算で作る（でこぼこの砂の塊を関節ごとに組む）。足と腕は 2 関節の IK で、足は地面に着き、拳は地面を叩く。
public class SandGolem : MonoBehaviour
{
    [SerializeField] Material sandMat, eyeMat;
    [SerializeField] float size = 1.0f;
    [SerializeField] Vector4 area = new Vector4(-14f, 14f, 5.0f, 8.2f); // うろつく範囲（x最小, x最大, z最小, z最大）
    [SerializeField] Vector3 avoid = new Vector3(-8f, 2.2f, 7.6f);     // 近づかない円（オアシス）x, z, 半径

    // 寸法（size 倍する前、m）
    const float HipY = 4.7f, ThighL = 2.8f, ShinL = 2.8f, ArmU = 3.4f, ArmL = 3.4f, ShoulderX = 2.9f, ShoulderY = 3.9f, Ankle = 0.55f;
    const float RiseDepth = 13.5f, RiseTime = 5.5f;

    enum State { Wait, Rise, Idle, Walk, Punch }
    State state = State.Wait;
    float stateT, riseOff = RiseDepth, phase, speed, yaw, wanderCool;
    Vector3 pos, goal; Vector3 foot0, foot1; bool stance0 = true, stance1 = true;
    int punchArm; float nextPunch; bool impacted;
    Transform pelvis, spine, head, thigh0, thigh1, shin0, shin1, foot0T, foot1T, up0, up1, low0, low1;
    Transform player;
    Vector3 lastPlayerPos; float waitT;
    readonly System.Random rng = new System.Random(5);

    void Start()
    {
        BuildBody();
        if (Application.absoluteURL.Contains("golemview")) { CameraFollow.DistAdd = 24f; CameraFollow.HeightAdd = 5f; CameraFollow.LookAdd = 3f; } // 確認用：全身が見えるよう引く
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        transform.localScale = Vector3.one * size;
        gameObject.SetActive(true);
        Place(false);
    }

    // ---------------- 組み立て ----------------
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

    void BuildBody()
    {
        pelvis = Part(transform, "Pelvis", Vector3.zero, null, null);
        Part(pelvis, "Hips", new Vector3(0, 0.1f, 0), Lump(1.9f, 1.15f, 1.35f, 1, 0.16f), sandMat);
        spine = Part(pelvis, "Spine", new Vector3(0, 0.6f, 0), null, null);
        Part(spine, "Torso", new Vector3(0, 2.2f, 0), Lump(2.6f, 2.5f, 1.75f, 2, 0.14f), sandMat);
        Part(spine, "Chest", new Vector3(0, 3.0f, 0.2f), Lump(2.4f, 1.4f, 1.6f, 3, 0.18f), sandMat);
        Part(spine, "BackHump", new Vector3(0, 3.4f, -1.4f), Lump(1.6f, 1.3f, 1.0f, 4, 0.25f), sandMat);
        Part(spine, "BackRockL", new Vector3(-1.2f, 2.0f, -1.7f), Lump(0.9f, 0.8f, 0.7f, 5, 0.25f), sandMat);
        Part(spine, "BackRockR", new Vector3(1.3f, 4.2f, -1.3f), Lump(0.8f, 0.9f, 0.7f, 6, 0.25f), sandMat);
        Part(spine, "ShoulderL", new Vector3(-ShoulderX, ShoulderY, 0), Lump(1.45f, 1.2f, 1.35f, 7, 0.2f), sandMat);
        Part(spine, "ShoulderR", new Vector3(ShoulderX, ShoulderY, 0), Lump(1.45f, 1.2f, 1.35f, 8, 0.2f), sandMat);
        head = Part(spine, "Head", new Vector3(0, 5.0f, 0.5f), Lump(1.1f, 0.95f, 1.05f, 9, 0.15f), sandMat);
        Part(head, "Brow", new Vector3(0, 0.25f, 0.8f), Lump(0.95f, 0.28f, 0.4f, 10, 0.1f), sandMat);
        Part(head, "EyeL", new Vector3(-0.42f, 0.05f, 0.98f), Lump(0.17f, 0.12f, 0.1f, 11, 0.02f), eyeMat);
        Part(head, "EyeR", new Vector3(0.42f, 0.05f, 0.98f), Lump(0.17f, 0.12f, 0.1f, 12, 0.02f), eyeMat);
        // 腕：肩（spine の子）から、上腕・前腕の 2 関節
        up0 = Part(spine, "UpperArmL", new Vector3(-ShoulderX, ShoulderY, 0), null, null); low0 = Part(up0, "ForeArmL", new Vector3(0, 0, ArmU), null, null);
        up1 = Part(spine, "UpperArmR", new Vector3(ShoulderX, ShoulderY, 0), null, null); low1 = Part(up1, "ForeArmR", new Vector3(0, 0, ArmU), null, null);
        foreach (var (u, l, s) in new[] { (up0, low0, 20), (up1, low1, 30) })
        {
            Part(u, "Seg", new Vector3(0, 0, ArmU * 0.5f), Lump(1.0f, 1.0f, ArmU * 0.58f, s, 0.14f), sandMat);
            Part(l, "Seg", new Vector3(0, 0, ArmL * 0.5f), Lump(0.9f, 0.9f, ArmL * 0.56f, s + 1, 0.14f), sandMat);
            Part(l, "Fist", new Vector3(0, 0, ArmL + 0.2f), Lump(1.3f, 1.25f, 1.3f, s + 2, 0.2f), sandMat);
        }
        // 脚：腰（pelvis の子）から、太もも・すねの 2 関節。足は地面に平らに置く
        thigh0 = Part(pelvis, "ThighL", new Vector3(-1.25f, -0.3f, 0), null, null); shin0 = Part(thigh0, "ShinL", new Vector3(0, 0, ThighL), null, null);
        thigh1 = Part(pelvis, "ThighR", new Vector3(1.25f, -0.3f, 0), null, null); shin1 = Part(thigh1, "ShinR", new Vector3(0, 0, ThighL), null, null);
        foreach (var (t, s, sd) in new[] { (thigh0, shin0, 40), (thigh1, shin1, 50) })
        {
            Part(t, "Seg", new Vector3(0, 0, ThighL * 0.5f), Lump(1.15f, 1.15f, ThighL * 0.6f, sd, 0.14f), sandMat);
            Part(s, "Seg", new Vector3(0, 0, ShinL * 0.5f), Lump(1.0f, 1.0f, ShinL * 0.6f, sd + 1, 0.14f), sandMat);
        }
        foot0T = Part(transform, "FootL", Vector3.zero, null, null); Part(foot0T, "Sole", new Vector3(0, -0.1f, 0.55f), Lump(1.15f, 0.65f, 1.7f, 60, 0.12f), sandMat);
        foot1T = Part(transform, "FootR", Vector3.zero, null, null); Part(foot1T, "Sole", new Vector3(0, -0.1f, 0.55f), Lump(1.15f, 0.65f, 1.7f, 61, 0.12f), sandMat);
    }

    // でこぼこの楕円体。法線は格子の差分から求める（継ぎ目の線が出ない）
    static Mesh Lump(float rx, float ry, float rz, int seed, float amp)
    {
        const int La = 14, Lo = 22;
        var pos = new Vector3[(La + 1) * Lo]; var uv = new Vector2[pos.Length]; var nrm = new Vector3[pos.Length];
        float so = seed * 17.31f;
        for (int i = 0; i <= La; i++)
        {
            float th = Mathf.PI * i / La;
            for (int j = 0; j < Lo; j++)
            {
                float ph = Mathf.PI * 2f * j / Lo;
                var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                float n = N3(d * 1.6f + new Vector3(so, so * 0.7f, so * 1.3f)) * 0.65f + N3(d * 3.8f + new Vector3(so * 1.7f, so, so * 0.4f)) * 0.35f;
                float k = 1f + (n - 0.5f) * 2f * amp;
                pos[i * Lo + j] = new Vector3(d.x * rx * k, d.y * ry * k, d.z * rz * k);
                uv[i * Lo + j] = new Vector2(ph / (Mathf.PI * 2f) * Mathf.Max(1f, (rx + rz) * 0.5f), th / Mathf.PI * Mathf.Max(1f, ry));
            }
        }
        for (int i = 0; i <= La; i++)
            for (int j = 0; j < Lo; j++)
            {
                if (i == 0) { nrm[i * Lo + j] = Vector3.up; continue; }
                if (i == La) { nrm[i * Lo + j] = Vector3.down; continue; }
                var du = pos[i * Lo + (j + 1) % Lo] - pos[i * Lo + (j + Lo - 1) % Lo];
                var dv = pos[(i + 1) * Lo + j] - pos[(i - 1) * Lo + j];
                var nn = Vector3.Cross(dv, du).normalized;
                if (Vector3.Dot(nn, pos[i * Lo + j]) < 0f) nn = -nn;
                nrm[i * Lo + j] = nn;
            }
        var tri = new List<int>();
        for (int i = 0; i < La; i++)
            for (int j = 0; j < Lo; j++)
            {
                int a = i * Lo + j, b = i * Lo + (j + 1) % Lo, c = (i + 1) * Lo + j, e = (i + 1) * Lo + (j + 1) % Lo;
                tri.AddRange(new[] { a, c, b, b, c, e });
            }
        var m = new Mesh { name = "GolemLump", vertices = pos, uv = uv, normals = nrm };
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        // 外向きを確かめて、裏返っていたら向きを直す
        return m;
    }
    static float N3(Vector3 p) => (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 11.1f, p.z) + Mathf.PerlinNoise(p.z + 23.7f, p.x)) / 3f;

    // ---------------- 動き ----------------
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt;
        if (state == State.Wait)
        {
            if (player == null || RegionTransition.Busy) return;
            waitT += dt;
            if (waitT > 1.6f) StartRise();
            return;
        }
        if (state == State.Rise)
        {
            float k = Mathf.Clamp01(stateT / RiseTime);
            riseOff = RiseDepth * (1f - (1f - Mathf.Pow(1f - k, 2.2f)) * 1f);
            riseOff = RiseDepth * Mathf.Pow(1f - k, 1.8f);
            if (Random.value < dt * 14f) DustAround(1, 3.4f * size, 0.9f);
            CameraFollow.Kick(0.07f * (1f - k) + 0.02f);
            if (k >= 1f) { riseOff = 0f; CameraFollow.Kick(0.35f); DustAround(10, 3.5f * size, 1.6f); state = State.Idle; stateT = 0f; nextPunch = Time.time + 4f; }
        }
        else if (state == State.Idle || state == State.Walk) Wander(dt);
        else if (state == State.Punch) { if (stateT > 3.5f) { state = State.Idle; stateT = 0f; nextPunch = Time.time + Random.Range(6f, 11f); } }
        Place(true);
    }

    void StartRise()
    {
        // プレイヤーの少し奥（画面の中ほど）の砂の下から。オアシスは避ける
        float px = player.position.x, x = Mathf.Clamp(px + (px > 0f ? -4f : 4f), area.x, area.y), z = 7.2f;
        for (int i = 0; i < 12 && Inside(x, z); i++) x = Mathf.Clamp(x + 3f, area.x, area.y);
        pos = new Vector3(x, 0f, z); yaw = 180f; goal = pos;
        state = State.Rise; stateT = 0f; riseOff = RiseDepth;
        Place(false);
    }

    bool Inside(float x, float z) => new Vector2(x - avoid.x, z - avoid.y).magnitude < avoid.z + 3f * size;

    void Wander(float dt)
    {
        Vector3 to = goal - pos; to.y = 0f; float dist = to.magnitude;
        // 目標に着いたら少し休んで、次の行き先を決める。ときどきパンチ
        if (state == State.Walk && dist < 0.6f) { state = State.Idle; stateT = 0f; wanderCool = Random.Range(1.2f, 3.0f); }
        if (state == State.Idle)
        {
            if (Time.time > nextPunch && speed < 0.15f) { StartPunch(); return; }
            if (stateT > wanderCool) { PickGoal(); state = State.Walk; stateT = 0f; }
        }
        float target = state == State.Walk ? 1.35f : 0f;
        speed = Mathf.MoveTowards(speed, target, dt * 0.6f);
        // プレイヤーに近づきすぎたら、そっと離れる向きに寄せる
        Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero;
        if (player != null) { Vector3 away = pos - player.position; away.y = 0f; if (away.magnitude < 6.5f) dir += away.normalized * (6.5f - away.magnitude) * 0.25f; }
        if (state == State.Walk && dir.sqrMagnitude > 0.001f)
        {
            float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 22f * dt);
            Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 np = pos + f * speed * dt * Mathf.Clamp01(1.4f - Mathf.Abs(Mathf.DeltaAngle(yaw, want)) / 60f);
            if (!Inside(np.x, np.z)) np = pos;
            pos = new Vector3(Mathf.Clamp(np.x, area.x, area.y), 0f, Mathf.Clamp(np.z, area.z, area.w));
        }
        else if (state == State.Idle) { speed = Mathf.MoveTowards(speed, 0f, dt); }
    }

    void PickGoal()
    {
        for (int i = 0; i < 20; i++)
        {
            float x = Mathf.Lerp(area.x, area.y, (float)rng.NextDouble()), z = Mathf.Lerp(area.z, area.w, (float)rng.NextDouble());
            if ((new Vector2(x, z) - new Vector2(pos.x, pos.z)).magnitude < 4f) continue;
            bool ok = true;
            for (int k = 1; k <= 8; k++) { float t = k / 8f; if (Inside(Mathf.Lerp(pos.x, x, t), Mathf.Lerp(pos.z, z, t))) ok = false; }
            if (!ok) continue;
            if (player != null && new Vector2(x - player.position.x, z - player.position.z).magnitude < 5f) continue;
            goal = new Vector3(x, 0f, z); return;
        }
        goal = pos;
    }

    void StartPunch()
    {
        state = State.Punch; stateT = 0f; impacted = false; punchArm = 1 - punchArm; speed = 0f;
    }

    // ---------------- ポーズ ----------------
    static float Sm(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
    float GroundAt(float x, float z) => Meadow.Height(x, z) - riseOff * size;

    void Place(bool animate)
    {
        float S = size;
        pos.y = 0f;
        transform.position = new Vector3(pos.x, GroundAt(pos.x, pos.z), pos.z);
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        Quaternion R = transform.rotation;
        Vector3 fwd = R * Vector3.forward, right = R * Vector3.right;

        // 歩きの位相（歩いた距離で進める）
        const float stride = 3.0f;
        phase += animate ? 2f * Mathf.PI * 0.6f * speed / (stride * S) * Time.deltaTime : 0f;
        float walkW = Mathf.Clamp01(speed / 1.0f);

        // パンチの段階
        float punchW = 0f, wind = 0f, slam = 0f;
        if (state == State.Punch)
        {
            float t = stateT;
            punchW = Sm(0f, 0.6f, t) * (1f - Sm(2.5f, 3.4f, t));
            wind = Sm(0.2f, 1.1f, t) * (1f - Sm(1.1f, 1.38f, t)); // 振りかぶり（1.1 秒でピーク）
            slam = Sm(1.1f, 1.38f, t) * (1f - Sm(1.9f, 3.1f, t));  // 叩きつけ（0.28 秒）と、ゆっくり戻る
            if (!impacted && t >= 1.38f) { impacted = true; OnImpact(); }
        }
        float lean = slam * 38f - wind * 14f;     // 前傾（叩く）・のけぞり（振りかぶり）
        float drop = slam * 0.9f + wind * 0.15f;  // 腰を落とす

        // 腰・背骨
        float bob = Mathf.Cos(phase * 2f) * 0.14f * walkW;
        Vector3 pelvisW = transform.position + Vector3.up * ((HipY - drop + bob) * S);
        pelvis.position = pelvisW;
        float sway = Mathf.Sin(phase) * 5f * walkW;
        pelvis.rotation = R * Quaternion.Euler(0, -sway * 0.6f, Mathf.Cos(phase) * 2.5f * walkW);
        spine.localRotation = Quaternion.Euler(lean + 3f * walkW, sway * 1.4f - (punchArm == 1 ? 1 : -1) * wind * 14f, 0f);
        head.localRotation = Quaternion.Euler(-lean * 0.5f + Mathf.Sin(Time.time * 0.6f) * 3f, Mathf.Sin(Time.time * 0.4f) * 12f, 0f);

        // 足：地面に着く足は歩いた分だけ後ろへ、浮く足は前へ運ぶ
        Foot(0, thigh0, shin0, foot0T, -1f, fwd, right, walkW, ref foot0, ref stance0);
        Foot(1, thigh1, shin1, foot1T, 1f, fwd, right, walkW, ref foot1, ref stance1);

        // 腕
        Arm(up0, low0, -1f, fwd, right, walkW, punchW, wind, slam, punchArm == 0);
        Arm(up1, low1, 1f, fwd, right, walkW, punchW, wind, slam, punchArm == 1);
    }

    void Foot(int idx, Transform thigh, Transform shin, Transform foot, float side, Vector3 fwd, Vector3 right, float walkW, ref Vector3 held, ref bool stance)
    {
        float S = size;
        float s = Mathf.Repeat(phase / (2f * Mathf.PI) + (idx == 0 ? 0f : 0.5f), 1f);
        float z, lift = 0f;
        if (s < 0.6f) z = Mathf.Lerp(1.5f, -1.5f, s / 0.6f);
        else { float t = (s - 0.6f) / 0.4f; z = Mathf.Lerp(-1.5f, 1.5f, Mathf.SmoothStep(0f, 1f, t)); lift = Mathf.Sin(t * Mathf.PI) * 1.1f; }
        z *= walkW; lift *= walkW;
        Vector3 basePos = transform.position + right * (side * 1.4f * S) + fwd * (z * S);
        // 止まっているときは、動かさずその場に置く
        Vector3 w = new Vector3(basePos.x, GroundAt(basePos.x, basePos.z) + (lift + Ankle) * S, basePos.z);
        bool nowStance = lift < 0.02f;
        if (nowStance && !stance && walkW > 0.3f) { FootFall(w); }
        stance = nowStance;
        // 止まっている間は、前の位置のまま（足が滑らないように）：歩きの重みが小さい間はゆっくり基本位置へ
        if (walkW < 0.02f) { w = new Vector3(basePos.x, GroundAt(basePos.x, basePos.z) + Ankle * S, basePos.z); }
        held = w;
        Quaternion R = Quaternion.Euler(0, yaw, 0);
        TwoBone(thigh, shin, w, R * Vector3.forward * 0.8f + Vector3.up * 0.3f, ThighL * S, ShinL * S);
        foot.position = w; foot.rotation = R;
    }

    void Arm(Transform up, Transform low, float side, Vector3 fwd, Vector3 right, float walkW, float punchW, float wind, float slam, bool active)
    {
        float S = size;
        Vector3 sh = up.position;
        // ふだんの腕：だらりと下げ、歩くと足と逆に振る
        float swing = Mathf.Cos(phase + (side < 0 ? Mathf.PI : 0f)) * 1.5f * walkW;
        Vector3 hang = sh + Vector3.down * ((ArmU + ArmL - 0.9f) * S) + right * (side * 0.5f * S) + fwd * ((0.3f + swing) * S);
        Vector3 target = hang;
        if (active && punchW > 0.001f)
        {
            Vector3 up0 = transform.position + Vector3.up * ((HipY + 8.2f) * S) + right * (side * 1.7f * S) + fwd * (-0.6f * S);
            Vector3 ground = transform.position + right * (side * 2.3f * S) + fwd * (4.4f * S);
            ground.y = GroundAt(ground.x, ground.z) + 1.25f * S;
            Vector3 punch = Vector3.Lerp(Vector3.Lerp(hang, up0, wind), ground, slam);
            // 叩きつけるあいだは、高い所から勢いよく：wind と slam のどちらかが勝つ
            float k = Mathf.Max(wind, slam);
            target = Vector3.Lerp(hang, slam > 0.001f ? Vector3.Lerp(up0, ground, slam) : up0, Mathf.Clamp01(k * 1.0f));
        }
        else if (!active && punchW > 0.001f) target = hang + right * (side * 1.2f * S) + Vector3.up * (0.6f * S * punchW);
        Vector3 pole = right * side * 0.8f - fwd * 0.5f + Vector3.up * 0.4f;
        TwoBone(up, low, target, pole, ArmU * S, ArmL * S);
    }

    // 2 関節 IK：root の位置から target へ。root は上の骨（z 軸が骨の向き）、mid は先の骨
    static void TwoBone(Transform root, Transform mid, Vector3 target, Vector3 pole, float l1, float l2)
    {
        Vector3 p = root.position; Vector3 d = target - p; float dist = Mathf.Clamp(d.magnitude, 0.2f, (l1 + l2) * 0.999f);
        Vector3 dir = d.normalized;
        float a = (l1 * l1 - l2 * l2 + dist * dist) / (2f * dist);
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 perp = Vector3.ProjectOnPlane(pole, dir); if (perp.sqrMagnitude < 1e-4f) perp = Vector3.ProjectOnPlane(Vector3.up, dir); perp.Normalize();
        Vector3 elbow = p + dir * a + perp * h;
        root.rotation = Quaternion.LookRotation(elbow - p, perp);
        mid.rotation = Quaternion.LookRotation(target - elbow, perp);
    }

    // ---------------- 演出 ----------------
    void FootFall(Vector3 w)
    {
        FluffFx.Burst(new Vector3(w.x, w.y - Ankle * size, w.z), 5, 1.6f * size, 1.6f);
        float d = player != null ? Vector3.Distance(player.position, w) : 10f;
        CameraFollow.Kick(Mathf.Lerp(0.14f, 0.04f, Mathf.Clamp01(d / 14f)));
    }

    void OnImpact()
    {
        Vector3 fist = (punchArm == 0 ? low0 : low1).position + (punchArm == 0 ? low0 : low1).forward * ((ArmL + 0.2f) * size);
        FluffFx.Burst(new Vector3(fist.x, fist.y - 1f * size, fist.z), 26, 3.0f * size, 4.2f);
        CameraFollow.Kick(0.55f);
    }

    void DustAround(int n, float radius, float power)
    {
        for (int i = 0; i < n; i++)
        {
            float a = Random.value * Mathf.PI * 2f;
            var c = new Vector3(pos.x + Mathf.Cos(a) * radius * Random.Range(0.5f, 1.1f), Meadow.Height(pos.x, pos.z), pos.z + Mathf.Sin(a) * radius * Random.Range(0.5f, 1.1f));
            FluffFx.Burst(c, 3, 2.2f * size * power, 2.4f * power);
        }
    }
}
