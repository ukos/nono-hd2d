using System.Collections.Generic;
using UnityEngine;

public enum GolemKind { Sand, Stone, Ice, Lava, Snow, Wood, Machine, Beast }

// 巨大なゴーレム（地方ごとに素材・大きさ・現れ方が違う）。どれもプレイヤーを狙わず、ゆっくり歩き回る。
//  Sand（灼砂の砂漠）：地面からせり上がる        Ice（氷河）：地面が割れて、とがった氷の体が出てくる
//  Lava（紅蓮の火山）：溶岩の川から岩がせり出して集まり、溶岩のゴーレムになる
//  Snow（白嶺の雪山）：地面が盛り上がって雪だるまが現れ、しばらくして崩れて消える
//  Wood（大森林）：最初から歩いている            Machine（機械遺跡）：飛んできた歯車が合体する
//  Stone（大迷宮）：迷路の通路を歩いている（入口はゲーム側から InitLab で渡す）
// 形は起動時に計算で作る（でこぼこの塊を関節ごとに組む）。足と腕は 2 関節の IK で、足は地面に着き、拳は地面を叩く。
public class Golem : MonoBehaviour
{
    [SerializeField] GolemKind kind = GolemKind.Sand;
    [SerializeField] Material mainMat, accentMat, extraMat, glowMat;
    [SerializeField] float size = 1f;
    [SerializeField] Vector4 area = new Vector4(-14f, 14f, 5.0f, 8.2f); // うろつく範囲（x最小, x最大, z最小, z最大）
    [SerializeField] Vector3 avoid = new Vector3(0f, 0f, 0f);          // 近づかない円（x, z, 半径）。半径 0 なら無し
    [SerializeField] Vector2 formAt = new Vector2(10.5f, 3.6f);         // 溶岩ゴーレムが生まれる川の位置

    // 寸法（size 倍する前、m）
    const float HipY = 4.7f, ThighL = 2.8f, ShinL = 2.8f, ArmU = 3.4f, ArmL = 3.4f, ShoulderX = 2.9f, ShoulderY = 3.9f, Ankle = 0.55f;
    const float RiseDepth = 13.5f;

    enum Intro { None, Rise, Cracks, Mound, Form, Assemble }
    enum State { Wait, Cracks, Mound, Rise, Form, Assemble, Idle, Walk, Punch, Crumble, Gone }
    State state = State.Wait; Intro intro;
    float stateT, riseOff = RiseDepth, grow = 1f, phase, speed, yaw, wanderCool, walkSpeed = 1.35f, turnRate = 22f, lifeTime, bornAt;
    bool canPunch = true, crumbles; float riseTime = 5.5f, baseLean;
    Vector3 pos, goal;
    bool stance0 = true, stance1 = true;
    int punchArm; float nextPunch; bool impacted;
    Transform pelvis, spine, head, thigh0, thigh1, shin0, shin1, foot0T, foot1T, up0, up1, low0, low1;
    Transform player; float waitT;
    readonly System.Random rng = new System.Random(5);
    // 見た目の作り分け
    bool facet; float amp = 0.16f, boxy = 1f;
    // 迷路
    LabData maze; float mazeT; readonly List<Vector3> path = new List<Vector3>(); bool inMaze;
    // 演出の部品
    readonly List<Transform> spinners = new List<Transform>();
    readonly List<Transform> pieces = new List<Transform>(); readonly List<Vector3> pieceFrom = new List<Vector3>();
    Transform mound; CrackFx cracks; Light glowLight;
    class Falling { public Transform t; public Vector3 v, spin; public float landed; }
    readonly List<Falling> falling = new List<Falling>(); List<Transform> crumbleOrder; float crumbleNext;

    public void InitLab(Material main, Material accent, Material glow, LabData d, float tile)
    {
        kind = GolemKind.Stone; mainMat = main; accentMat = accent; glowMat = glow; maze = d; mazeT = tile; inMaze = true; size = 0.43f;
    }

    void Start()
    {
        if (Application.absoluteURL.Contains("nogolem")) { Destroy(gameObject); return; } // 確認用
        Configure();
        BuildBody();
        if (Application.absoluteURL.Contains("golemview")) { CameraFollow.DistAdd = 7f; CameraFollow.HeightAdd = 5f; CameraFollow.LookAdd = 2f; } // 確認用：全身が見えるよう引く
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        bornAt = Time.time;
        if (inMaze) { StartMaze(); return; }
        pos = new Vector3((area.x + area.y) * 0.5f, 0f, (area.z + area.w) * 0.5f);
        if (intro == Intro.None) { state = State.Idle; riseOff = 0f; nextPunch = Time.time + 5f; Place(); }
        else { riseOff = RiseDepth; grow = 1f; Place(); }
    }

    void Configure()
    {
        switch (kind)
        {
            case GolemKind.Sand: intro = Intro.Rise; riseTime = 5.5f; walkSpeed = 1.35f; break;
            case GolemKind.Ice: intro = Intro.Cracks; facet = true; amp = 0.10f; riseTime = 4.5f; walkSpeed = 1.2f; break;
            case GolemKind.Lava: intro = Intro.Form; facet = true; amp = 0.14f; boxy = 0.9f; walkSpeed = 1.2f; break;
            case GolemKind.Snow: intro = Intro.Mound; amp = 0.05f; riseTime = 4f; walkSpeed = 1.0f; crumbles = true; lifeTime = 38f; break;
            case GolemKind.Wood: intro = Intro.None; amp = 0.2f; walkSpeed = 1.2f; break;
            case GolemKind.Machine: intro = Intro.Assemble; facet = true; amp = 0.02f; boxy = 0.42f; walkSpeed = 1.3f; break;
            case GolemKind.Beast: intro = Intro.None; amp = 0.09f; walkSpeed = 1.0f; canPunch = false; turnRate = 28f; baseLean = 13f; break;
            case GolemKind.Stone: intro = Intro.None; facet = true; amp = 0.10f; boxy = 0.8f; walkSpeed = 0.9f; canPunch = false; turnRate = 70f; break;
        }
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
    Mesh L(float rx, float ry, float rz, int seed, float a = -1f) => Lump(rx, ry, rz, seed, a < 0f ? amp : a, facet, boxy);

    void BuildBody()
    {
        bool beast = kind == GolemKind.Beast, snow = kind == GolemKind.Snow, wood = kind == GolemKind.Wood, ice = kind == GolemKind.Ice, mach = kind == GolemKind.Machine, lava = kind == GolemKind.Lava, stone = kind == GolemKind.Stone;
        var m = mainMat; var eyes = glowMat != null ? glowMat : mainMat;
        pelvis = Part(transform, "Pelvis", Vector3.zero, null, null);
        Part(pelvis, "Hips", new Vector3(0, 0.1f, 0), L(snow ? 2.3f : 1.9f, snow ? 1.9f : 1.15f, snow ? 2.0f : 1.35f, 1), m);
        spine = Part(pelvis, "Spine", new Vector3(0, 0.6f, 0), null, null);
        if (snow)
        {   // 雪だるま：大きな玉の上に胴の玉、頭の玉
            Part(spine, "Torso", new Vector3(0, 2.3f, 0), L(2.4f, 2.3f, 2.1f, 2), m);
            Part(spine, "Chest", new Vector3(0, 3.1f, 0.2f), L(1.9f, 1.3f, 1.6f, 3), m);
        }
        else
        {
            Part(spine, "Torso", new Vector3(0, 2.2f, 0), L(2.6f, 2.5f, 1.75f, 2), m);
            Part(spine, "Chest", new Vector3(0, 3.0f, 0.2f), L(2.4f, 1.4f, 1.6f, 3), m);
            Part(spine, "BackHump", new Vector3(0, 3.4f, -1.4f), L(1.6f, 1.3f, 1.0f, 4, amp * 1.5f), m);
            Part(spine, "BackRockL", new Vector3(-1.2f, 2.0f, -1.7f), L(0.9f, 0.8f, 0.7f, 5, amp * 1.5f), m);
            Part(spine, "BackRockR", new Vector3(1.3f, 4.2f, -1.3f), L(0.8f, 0.9f, 0.7f, 6, amp * 1.5f), m);
        }
        Part(spine, "ShoulderL", new Vector3(-ShoulderX, ShoulderY, 0), L(1.45f, 1.2f, 1.35f, 7, amp * 1.2f), (stone || wood) && accentMat != null ? accentMat : m);
        Part(spine, "ShoulderR", new Vector3(ShoulderX, ShoulderY, 0), L(1.45f, 1.2f, 1.35f, 8, amp * 1.2f), m);
        head = Part(spine, "Head", new Vector3(0, snow ? 5.2f : 5.0f, 0.5f), L(snow ? 1.45f : 1.1f, snow ? 1.35f : 0.95f, snow ? 1.4f : 1.05f, 9, amp * 0.9f), m);
        if (beast)
        {
            head.localPosition = new Vector3(0, 4.7f, 1.6f);
            Part(head, "Snout", new Vector3(0, -0.4f, 1.0f), L(0.62f, 0.5f, 0.85f, 90), m);
            Part(head, "Nose", new Vector3(0, -0.35f, 1.8f), Lump(0.42f, 0.3f, 0.2f, 91, 0.04f, false, 1f), glowMat);
            Part(head, "NoseRing", new Vector3(0, -0.8f, 1.85f), Lump(0.28f, 0.28f, 0.06f, 92, 0.02f, false, 1f), extraMat);
            foreach (float sd in new[] { -1f, 1f })
            {
                var h1 = Part(head, "Horn", new Vector3(sd * 0.85f, 0.55f, 0.1f), Cone(0.3f, 1.7f, 7), accentMat); h1.localRotation = Quaternion.Euler(0, 0, -sd * 75f);
                var h2 = Part(h1, "HornTip", new Vector3(0, 1.6f, 0), Cone(0.2f, 1.5f, 7), accentMat); h2.localRotation = Quaternion.Euler(0, 0, sd * 70f);
                var ear = Part(head, "Ear", new Vector3(sd * 1.0f, 0.1f, -0.2f), L(0.55f, 0.12f, 0.3f, 93 + (int)sd), m); ear.localRotation = Quaternion.Euler(0, 0, sd * 20f);
            }
            Part(spine, "Hump", new Vector3(0, 4.2f, 0.4f), L(2.0f, 1.2f, 1.5f, 94), m);
        }
        Part(head, "EyeL", new Vector3(-0.42f, 0.1f, snow ? 1.3f : 0.98f), snow ? Lump(0.2f, 0.2f, 0.12f, 11, 0.02f, false, 1f) : L(0.17f, 0.12f, 0.1f, 11, 0.02f), eyes);
        Part(head, "EyeR", new Vector3(0.42f, 0.1f, snow ? 1.3f : 0.98f), snow ? Lump(0.2f, 0.2f, 0.12f, 12, 0.02f, false, 1f) : L(0.17f, 0.12f, 0.1f, 12, 0.02f), eyes);
        if (!snow) Part(head, "Brow", new Vector3(0, 0.3f, 0.8f), L(0.95f, 0.26f, 0.4f, 10, amp * 0.6f), m);

        if (snow)
        {   // 人参の鼻・マフラー・バケツの帽子
            var nose = Part(head, "Nose", new Vector3(0, -0.15f, 1.3f), Cone(0.22f, 1.3f, 7), extraMat); nose.localRotation = Quaternion.Euler(90f, 0, 0);
            Part(spine, "Scarf", new Vector3(0, 4.35f, 0.3f), Lump(1.75f, 0.35f, 1.6f, 13, 0.04f, false, 1f), extraMat);
            Part(head, "Hat", new Vector3(0, 1.25f, -0.1f), Lump(0.9f, 0.7f, 0.9f, 14, 0.02f, false, 0.45f), accentMat);
            Part(head, "HatBrim", new Vector3(0, 0.78f, -0.1f), Lump(1.35f, 0.16f, 1.35f, 15, 0.02f, false, 0.6f), accentMat);
            for (int i = 0; i < 3; i++) Part(spine, "Button" + i, new Vector3(0, 1.0f + i * 0.9f, 2.05f - i * 0.12f), Lump(0.2f, 0.2f, 0.12f, 16 + i, 0.02f, false, 1f), eyes);
        }
        if (stone)
        {   // 胸のルーン（青白く光る）
            Part(spine, "Rune", new Vector3(0, 2.9f, 1.55f), Lump(0.6f, 0.9f, 0.12f, 17, 0.03f, true, 1f), eyes);
            Part(spine, "RuneS", new Vector3(0, 1.4f, 1.6f), Lump(0.35f, 0.35f, 0.1f, 18, 0.03f, true, 1f), eyes);
        }
        if (lava)
        {   // 胸の溶岩の核
            Part(spine, "Core", new Vector3(0, 2.9f, 1.4f), Lump(1.0f, 1.1f, 0.5f, 19, 0.12f, false, 1f), accentMat);
            Part(spine, "CoreBack", new Vector3(0, 3.4f, -1.9f), Lump(1.1f, 1.0f, 0.5f, 20, 0.12f, false, 1f), accentMat);
            var lg = new GameObject("LavaLight"); lg.transform.SetParent(spine, false); lg.transform.localPosition = new Vector3(0, 3f, 2f);
            glowLight = lg.AddComponent<Light>(); glowLight.type = LightType.Point; glowLight.color = new Color(1f, 0.45f, 0.15f); glowLight.intensity = 14f; glowLight.range = 20f; glowLight.shadows = LightShadows.None;
        }
        if (ice)
        {   // からだ中がとがった氷
            var r = new System.Random(9);
            void Spikes(Transform t, Vector3 at, int n, float len, float rad)
            {
                for (int i = 0; i < n; i++)
                {
                    var dir = new Vector3((float)r.NextDouble() - 0.5f, (float)r.NextDouble() * 0.8f + 0.3f, (float)r.NextDouble() - 0.5f).normalized;
                    var s = Part(t, "Spike", at, Cone(rad, len * (0.6f + (float)r.NextDouble() * 0.8f), 6), accentMat);
                    s.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                }
            }
            Spikes(spine, new Vector3(-ShoulderX, ShoulderY + 0.6f, 0), 5, 2.4f, 0.4f); Spikes(spine, new Vector3(ShoulderX, ShoulderY + 0.6f, 0), 5, 2.4f, 0.4f);
            Spikes(spine, new Vector3(0, 3.8f, -1.2f), 7, 2.6f, 0.45f); Spikes(spine, new Vector3(0, 2.2f, 1.2f), 4, 1.5f, 0.3f);
            Spikes(head, new Vector3(0, 0.7f, 0), 6, 1.8f, 0.3f); Spikes(pelvis, new Vector3(0, 0.4f, -0.6f), 4, 1.6f, 0.35f);
        }
        if (wood)
        {   // 枝と葉、こけ
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f; var bp = new Vector3(Mathf.Cos(a) * 1.6f, 4.3f + (i % 3) * 0.5f, Mathf.Sin(a) * 1.2f - 0.4f);
                var br = Part(spine, "Branch", bp, L(0.28f, 0.28f, 1.6f, 30 + i, 0.15f), m); br.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(a), 1.2f, Mathf.Sin(a)));
                Part(br, "Leaves", new Vector3(0, 0, 1.9f), Lump(0.9f, 0.7f, 0.9f, 40 + i, 0.3f, false, 1f), extraMat);
            }
            Part(spine, "MossBack", new Vector3(0.4f, 3.2f, -1.9f), Lump(1.5f, 0.6f, 0.5f, 50, 0.3f, false, 1f), accentMat);
            Part(head, "Crown", new Vector3(0, 0.95f, 0), Lump(0.9f, 0.5f, 0.9f, 51, 0.35f, false, 1f), extraMat);
        }
        if (mach)
        {   // 歯車と配管
            var g1 = Part(spine, "GearShoulderL", new Vector3(-ShoulderX - 1.0f, ShoulderY + 0.3f, 0), Gear(1.3f, 12, 0.5f), extraMat); g1.localRotation = Quaternion.Euler(0, 90f, 0); spinners.Add(g1);
            var g2 = Part(spine, "GearShoulderR", new Vector3(ShoulderX + 1.0f, ShoulderY + 0.3f, 0), Gear(1.3f, 12, 0.5f), extraMat); g2.localRotation = Quaternion.Euler(0, 90f, 0); spinners.Add(g2);
            var g3 = Part(spine, "GearBack", new Vector3(0, 3.0f, -2.0f), Gear(2.1f, 16, 0.6f), extraMat); spinners.Add(g3);
            var g4 = Part(spine, "GearChest", new Vector3(0, 2.2f, 1.8f), Gear(0.9f, 10, 0.4f), accentMat); spinners.Add(g4);
            Part(spine, "Vent", new Vector3(1.4f, 4.6f, -1.2f), Lump(0.35f, 1.1f, 0.35f, 60, 0.02f, false, 0.5f), accentMat);
            Part(head, "Visor", new Vector3(0, 0.1f, 0.95f), Lump(0.9f, 0.18f, 0.12f, 61, 0.02f, false, 0.5f), eyes);
        }

        // 腕：肩（spine の子）から、上腕・前腕の 2 関節
        float ar = snow ? 0.42f : beast ? 1.2f : 1f, ar2 = snow ? 0.38f : beast ? 1.05f : 0.9f; var am = snow ? accentMat : m;
        up0 = Part(spine, "UpperArmL", new Vector3(-ShoulderX, ShoulderY, 0), null, null); low0 = Part(up0, "ForeArmL", new Vector3(0, 0, ArmU), null, null);
        up1 = Part(spine, "UpperArmR", new Vector3(ShoulderX, ShoulderY, 0), null, null); low1 = Part(up1, "ForeArmR", new Vector3(0, 0, ArmU), null, null);
        foreach (var (u, l, s) in new[] { (up0, low0, 20), (up1, low1, 30) })
        {
            Part(u, "Seg", new Vector3(0, 0, ArmU * 0.5f), L(ar, ar, ArmU * 0.58f, s, snow ? 0.12f : -1f), am);
            Part(l, "Seg", new Vector3(0, 0, ArmL * 0.5f), L(ar2, ar2, ArmL * 0.56f, s + 1, snow ? 0.12f : -1f), am);
            Part(l, "Fist", new Vector3(0, 0, ArmL + 0.2f), snow ? Lump(0.55f, 0.55f, 0.55f, s + 2, 0.2f, false, 1f) : L(1.3f, 1.25f, 1.3f, s + 2, amp * 1.2f), snow ? am : (lava ? accentMat : m));
            if (ice) { var sp = Part(l, "Spike", new Vector3(0, 0, ArmL + 1.0f), Cone(0.55f, 2.2f, 6), accentMat); sp.localRotation = Quaternion.Euler(90f, 0, 0); }
        }
        // 脚：腰（pelvis の子）から、太もも・すねの 2 関節。足は地面に平らに置く
        float lr = snow ? 1.35f : 1.15f, lr2 = snow ? 1.2f : 1.0f;
        thigh0 = Part(pelvis, "ThighL", new Vector3(-1.25f, -0.3f, 0), null, null); shin0 = Part(thigh0, "ShinL", new Vector3(0, 0, ThighL), null, null);
        thigh1 = Part(pelvis, "ThighR", new Vector3(1.25f, -0.3f, 0), null, null); shin1 = Part(thigh1, "ShinR", new Vector3(0, 0, ThighL), null, null);
        foreach (var (t, s, sd) in new[] { (thigh0, shin0, 40), (thigh1, shin1, 50) })
        {
            Part(t, "Seg", new Vector3(0, 0, ThighL * 0.5f), L(lr, lr, ThighL * 0.6f, sd), m);
            Part(s, "Seg", new Vector3(0, 0, ShinL * 0.5f), L(lr2, lr2, ShinL * 0.6f, sd + 1), mach && accentMat != null ? accentMat : m);
        }
        var soleMat = (wood || beast) && accentMat != null ? (beast ? glowMat : accentMat) : m;
        foot0T = Part(transform, "FootL", Vector3.zero, null, null); Part(foot0T, "Sole", new Vector3(0, -0.1f, 0.55f), L(1.15f, 0.65f, 1.7f, 60, amp * 0.8f), soleMat);
        foot1T = Part(transform, "FootR", Vector3.zero, null, null); Part(foot1T, "Sole", new Vector3(0, -0.1f, 0.55f), L(1.15f, 0.65f, 1.7f, 61, amp * 0.8f), soleMat);
        if (lava && mainMat != null) mainMat.SetTexture("_EmissionMap", CrackTexture());
    }

    // ---------------- 形の部品 ----------------
    // でこぼこの楕円体。boxy<1 で角ばった塊、facet で面ごとに平らな岩。法線は格子の差分から求める（継ぎ目の線が出ない）
    public static Mesh Lump(float rx, float ry, float rz, int seed, float amp, bool facet = false, float boxy = 1f)
    {
        int La = facet ? 7 : 14, Lo = facet ? 10 : 22;
        var pos = new Vector3[(La + 1) * Lo]; var uv = new Vector2[pos.Length];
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
                if (boxy < 0.999f) d = new Vector3(Mathf.Sign(d.x) * Mathf.Pow(Mathf.Abs(d.x), boxy), Mathf.Sign(d.y) * Mathf.Pow(Mathf.Abs(d.y), boxy), Mathf.Sign(d.z) * Mathf.Pow(Mathf.Abs(d.z), boxy));
                pos[i * Lo + j] = new Vector3(d.x * rx * k, d.y * ry * k, d.z * rz * k);
                uv[i * Lo + j] = new Vector2(ph / (Mathf.PI * 2f) * Mathf.Max(1f, (rx + rz) * 0.5f), th / Mathf.PI * Mathf.Max(1f, ry));
            }
        }
        var tri = new List<int>();
        for (int i = 0; i < La; i++)
            for (int j = 0; j < Lo; j++)
            {
                int a = i * Lo + j, b = i * Lo + (j + 1) % Lo, c = (i + 1) * Lo + j, e = (i + 1) * Lo + (j + 1) % Lo;
                tri.AddRange(new[] { a, b, c, b, e, c }); // 表向き（時計回り）
            }
        Mesh m;
        if (facet)
        {   // 頂点を共有しない＝面ごとに法線が別になる
            var v = new List<Vector3>(); var u = new List<Vector2>(); var t2 = new List<int>();
            for (int k = 0; k < tri.Count; k++) { v.Add(pos[tri[k]]); u.Add(uv[tri[k]]); t2.Add(k); }
            m = new Mesh { name = "GolemFacet" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t2, 0); m.RecalculateNormals();
        }
        else
        {
            var nrm = new Vector3[pos.Length];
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
            m = new Mesh { name = "GolemLump", vertices = pos, uv = uv, normals = nrm }; m.SetTriangles(tri, 0);
        }
        m.RecalculateBounds();
        return m;
    }
    static float N3(Vector3 p) => (Mathf.PerlinNoise(p.x, p.y) + Mathf.PerlinNoise(p.y + 11.1f, p.z) + Mathf.PerlinNoise(p.z + 23.7f, p.x)) / 3f;

    // 円錐（先が +Y）。氷のとげ・人参
    public static Mesh Cone(float r, float len, int sides)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        for (int i = 0; i < sides; i++)
        {
            float a0 = Mathf.PI * 2f * i / sides, a1 = Mathf.PI * 2f * (i + 1) / sides;
            int k = v.Count;
            v.Add(new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r)); v.Add(new Vector3(0, len, 0)); v.Add(new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r));
            u.Add(new Vector2(0, 0)); u.Add(new Vector2(0.5f, 1)); u.Add(new Vector2(1, 0));
            t.AddRange(new[] { k, k + 1, k + 2 });
        }
        var m = new Mesh { name = "GolemCone" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // 歯車（Z 軸まわりの円盤）
    public static Mesh Gear(float r, int teeth, float thick)
    {
        var v = new List<Vector3>(); var t = new List<int>(); var u = new List<Vector2>();
        var ring = new List<Vector2>();
        for (int i = 0; i < teeth; i++)
        {
            float a = Mathf.PI * 2f * i / teeth, w = Mathf.PI * 2f / teeth;
            foreach (var (da, rr) in new[] { (0f, 0.8f), (0.18f, 0.8f), (0.3f, 1.0f), (0.55f, 1.0f), (0.67f, 0.8f) })
                ring.Add(new Vector2(Mathf.Cos(a + da * w * 1.5f), Mathf.Sin(a + da * w * 1.5f)) * r * rr);
        }
        int n = ring.Count; float h = thick * 0.5f;
        void Tri(Vector3 a, Vector3 b, Vector3 c) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); u.Add(a * 0.3f); u.Add(b * 0.3f); u.Add(c * 0.3f); t.AddRange(new[] { k, k + 1, k + 2 }); }
        for (int i = 0; i < n; i++)
        {
            var p = ring[i]; var q = ring[(i + 1) % n];
            Tri(new Vector3(0, 0, h), new Vector3(p.x, p.y, h), new Vector3(q.x, q.y, h));
            Tri(new Vector3(0, 0, -h), new Vector3(q.x, q.y, -h), new Vector3(p.x, p.y, -h));
            Tri(new Vector3(p.x, p.y, -h), new Vector3(q.x, q.y, -h), new Vector3(p.x, p.y, h));
            Tri(new Vector3(q.x, q.y, -h), new Vector3(q.x, q.y, h), new Vector3(p.x, p.y, h));
        }
        var m = new Mesh { name = "GolemGear" }; m.SetVertices(v); m.SetUVs(0, u); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
    }

    // 溶岩のひび割れ（光る線）。ボロノイの縁を計算で作る
    static Texture2D crackTex;
    static Texture2D CrackTexture()
    {
        if (crackTex != null) return crackTex;
        const int N = 128; var px = new Color[N * N]; var pts = new Vector2[22]; var r = new System.Random(3);
        for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)r.NextDouble(), (float)r.NextDouble());
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            var p = new Vector2(x / (float)N, y / (float)N); float d1 = 9, d2 = 9;
            for (int i = 0; i < pts.Length; i++) for (int ox = -1; ox <= 1; ox++) for (int oy = -1; oy <= 1; oy++)
            {
                float d = (p - (pts[i] + new Vector2(ox, oy))).magnitude; if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
            }
            float e = Mathf.Clamp01(1f - (d2 - d1) * 22f); e = e * e;
            px[y * N + x] = new Color(1.0f, 0.42f, 0.08f) * (e * 2.2f);
        }
        crackTex = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat }; crackTex.SetPixels(px); crackTex.Apply();
        return crackTex;
    }

    // ---------------- 動き ----------------
    void Log(string s) { Debug.Log("GOLEM " + kind + " " + s); }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt;
        foreach (var g in spinners) if (g != null) g.Rotate(0, 0, 60f * dt * (g.name.Contains("Back") ? -1f : 1f), Space.Self);
        UpdateFalling(dt);
        if (glowLight != null) glowLight.intensity = (11f + 4f * Mathf.Sin(Time.time * 2.3f)) * Mathf.Clamp01(grow * 2f);
        switch (state)
        {
            case State.Wait:
                if (player == null || RegionTransition.Busy) return;
                waitT += dt; if (waitT > 1.6f) BeginIntro();
                return;
            case State.Cracks:
                cracks.Grow(Mathf.Clamp01(stateT / 2.6f));
                CameraFollow.Kick(0.03f + 0.05f * stateT / 2.6f);
                if (Random.value < dt * 10f) DustAround(1, 3.0f * size, 0.6f);
                if (stateT > 2.8f) { state = State.Rise; stateT = 0f; riseOff = RiseDepth; CameraFollow.Kick(0.4f); DustAround(8, 3f * size, 1.4f); Log("rise"); }
                break;
            case State.Mound:
                float mk = Mathf.SmoothStep(0f, 1f, stateT / 2.4f);
                mound.localScale = new Vector3(1f, Mathf.Max(0.02f, mk), 1f); mound.position = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) - 0.4f, pos.z);
                CameraFollow.Kick(0.03f); if (Random.value < dt * 8f) DustAround(1, 3.0f * size, 0.5f);
                if (stateT > 2.8f) { state = State.Rise; stateT = 0f; riseOff = RiseDepth * 0.75f; Log("rise"); }
                break;
            case State.Rise:
                float k = Mathf.Clamp01(stateT / riseTime);
                riseOff = RiseDepth * Mathf.Pow(1f - k, 1.8f);
                if (mound != null) { float s = Mathf.Max(0.01f, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, k))); mound.localScale = new Vector3(s, s, s); mound.position = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) - 0.4f, pos.z); }
                if (Random.value < dt * 14f) DustAround(1, 3.4f * size, 0.9f);
                CameraFollow.Kick(0.07f * (1f - k) * Mathf.Min(1f, size * 1.5f) + 0.02f);
                if (k >= 1f) { riseOff = 0f; if (mound != null) Destroy(mound.gameObject); if (cracks != null) cracks.Fade(); CameraFollow.Kick(0.3f); DustAround(10, 3.5f * size, 1.6f); EndIntro(); }
                break;
            case State.Form: UpdateForm(dt); break;
            case State.Assemble: UpdateAssemble(dt); break;
            case State.Idle: case State.Walk: Wander(dt); break;
            case State.Punch: if (stateT > 3.5f) { state = State.Idle; stateT = 0f; nextPunch = Time.time + Random.Range(6f, 11f); } break;
            case State.Crumble: UpdateCrumble(dt); if (state == State.Crumble) Wander(dt); break;
            case State.Gone: return;
        }
        Place();
    }

    void EndIntro() { state = State.Idle; stateT = 0f; wanderCool = 0.5f; nextPunch = Time.time + 4f; riseOff = 0f; grow = 1f; Log("idle"); }

    void BeginIntro()
    {
        // プレイヤーの少し奥（画面の中ほど）に現れる。避ける円の中は選ばない
        float px = player.position.x, x = Mathf.Clamp(px + (px > 0f ? -4f : 4f), area.x, area.y), z = Mathf.Lerp(area.z, area.w, 0.6f);
        for (int i = 0; i < 14 && Inside(x, z); i++) x = Mathf.Clamp(x + 3f, area.x, area.y);
        if (Inside(x, z)) x = area.y;
        pos = new Vector3(x, 0f, z); yaw = 180f; goal = pos; stateT = 0f;
        switch (intro)
        {
            case Intro.Rise: state = State.Rise; riseOff = RiseDepth; break;
            case Intro.Cracks: state = State.Cracks; cracks = CrackFx.Create(pos, 4.5f * Mathf.Max(0.6f, size * 1.6f)); riseOff = RiseDepth; break;
            case Intro.Mound:
                state = State.Mound; riseOff = RiseDepth;
                mound = Part(null, "SnowMound", Vector3.zero, Lump(3.6f, 1.9f, 3.6f, 70, 0.08f, false, 1f), mainMat); mound.localScale = new Vector3(1f, 0.02f, 1f);
                break;
            case Intro.Form: pos = new Vector3(formAt.x, 0f, formAt.y); goal = pos; BeginPieces(true); state = State.Form; grow = 0.03f; riseOff = 0f; break;
            case Intro.Assemble: BeginPieces(false); state = State.Assemble; grow = 0.03f; riseOff = 0f; break;
        }
        Log("intro " + intro);
        Place();
    }

    // 溶岩の岩・歯車の部品（合体する前の姿）
    void BeginPieces(bool rocks)
    {
        int n = rocks ? 9 : 11;
        for (int i = 0; i < n; i++)
        {
            Transform t; Vector3 from;
            if (rocks)
            {
                t = Part(null, "LavaRock", Vector3.zero, Lump(Random.Range(0.8f, 1.5f), Random.Range(0.7f, 1.2f), Random.Range(0.8f, 1.5f), 80 + i, 0.2f, true, 0.9f), mainMat);
                var o = Random.insideUnitCircle * 3.4f; from = new Vector3(pos.x + o.x, 0f, pos.z + o.y);
            }
            else
            {
                t = Part(null, "FlyGear", Vector3.zero, Gear(Random.Range(0.7f, 1.4f), Random.Range(8, 14), 0.4f), extraMat);
                float a = Random.value * Mathf.PI * 2f; from = new Vector3(pos.x + Mathf.Cos(a) * Random.Range(26f, 38f), Random.Range(9f, 20f), pos.z + 10f + Mathf.Sin(a) * Random.Range(10f, 20f));
            }
            pieces.Add(t); pieceFrom.Add(from);
        }
    }

    void UpdateForm(float dt)
    {   // 0〜2.4 秒：岩が川から押し上げられる　2.4〜6.4 秒：寄り集まりながら、ゴーレムが大きくなる
        float rise = Mathf.SmoothStep(0f, 1f, stateT / 2.4f), merge = Mathf.SmoothStep(0f, 1f, (stateT - 2.4f) / 4f);
        Vector3 c = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) + 4.5f * size, pos.z);
        for (int i = 0; i < pieces.Count; i++)
        {
            Vector3 f = pieceFrom[i]; Vector3 up = new Vector3(f.x, Meadow.Height(f.x, f.z) - 1.2f + rise * (2.4f + 0.4f * Mathf.Sin(Time.time * 2f + i)), f.z);
            pieces[i].position = Vector3.Lerp(up, c, merge); pieces[i].rotation = Quaternion.Euler(Time.time * 30f * (i + 1) % 360f, i * 40f, 0);
            pieces[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, merge * merge) * (0.4f + 0.6f * rise);
        }
        if (Random.value < dt * 10f) FluffFx.Burst(new Vector3(pos.x + Random.Range(-3f, 3f), Meadow.Height(pos.x, pos.z), pos.z + Random.Range(-3f, 3f)), 2, 2.2f, 1.6f);
        CameraFollow.Kick(0.03f + 0.04f * merge);
        grow = Mathf.Lerp(0.03f, 1f, Mathf.SmoothStep(0f, 1f, (stateT - 2.6f) / 3.8f));
        if (stateT > 6.6f) { foreach (var p in pieces) Destroy(p.gameObject); pieces.Clear(); CameraFollow.Kick(0.35f); DustAround(10, 3.5f * size, 1.6f); EndIntro(); }
    }

    void UpdateAssemble(float dt)
    {   // 0〜4.2 秒：歯車がぐるぐる回りながら飛んでくる　3.4〜6.4 秒：合体して、ゴーレムが大きくなる
        Vector3 c = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) + 5f * size, pos.z);
        for (int i = 0; i < pieces.Count; i++)
        {
            float k = Mathf.SmoothStep(0f, 1f, (stateT - i * 0.18f) / 3.8f);
            Vector3 f = pieceFrom[i]; Vector3 mid = Vector3.Lerp(f, c, k);
            mid += new Vector3(Mathf.Sin(stateT * 2f + i), Mathf.Cos(stateT * 1.7f + i), 0f) * (1f - k) * 2.2f;
            pieces[i].position = mid; pieces[i].rotation = Quaternion.Euler(stateT * 140f + i * 30f, stateT * 90f, stateT * 220f);
            pieces[i].localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, Mathf.SmoothStep(0f, 1f, (stateT - 3.4f) / 2.6f));
        }
        grow = Mathf.Lerp(0.03f, 1f, Mathf.SmoothStep(0f, 1f, (stateT - 3.4f) / 3.2f));
        CameraFollow.Kick(stateT > 3.4f ? 0.05f : 0f);
        if (stateT > 6.8f) { foreach (var p in pieces) Destroy(p.gameObject); pieces.Clear(); CameraFollow.Kick(0.3f); DustAround(8, 3.2f * size, 1.4f); EndIntro(); }
    }

    bool Inside(float x, float z) => avoid.z > 0f && new Vector2(x - avoid.x, z - avoid.y).magnitude < avoid.z + 3f * size;

    void Wander(float dt)
    {
        if (crumbles && state != State.Crumble && Time.time - bornAt > lifeTime && state != State.Punch) { StartCrumble(); return; }
        if (inMaze) { WanderMaze(dt); return; }
        Vector3 to = goal - pos; to.y = 0f; float dist = to.magnitude;
        float v = walkSpeed * Mathf.Pow(size, 0.6f);
        if (state == State.Walk && dist < 0.6f) { state = State.Idle; stateT = 0f; wanderCool = Random.Range(1.2f, 3.0f); }
        if (state == State.Idle)
        {
            if (canPunch && Time.time > nextPunch && speed < 0.15f) { StartPunch(); return; }
            if (stateT > wanderCool) { PickGoal(); state = State.Walk; stateT = 0f; }
        }
        float target = state == State.Walk ? v : 0f;
        if (state == State.Crumble) target = Mathf.Max(0f, v * (1f - stateT / 4f));
        speed = Mathf.MoveTowards(speed, target, dt * 0.6f);
        Vector3 dir = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.zero;
        if (player != null) { Vector3 away = pos - player.position; away.y = 0f; float lim = 6f * Mathf.Max(0.6f, size * 1.4f); if (away.magnitude < lim) dir += away.normalized * (lim - away.magnitude) * 0.25f; }
        if (state == State.Walk && dir.sqrMagnitude > 0.001f) MoveToward(dir, dt, true);
        else if (state == State.Crumble && speed > 0.05f) { Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward; MoveToward(f, dt, true); }
    }

    void MoveToward(Vector3 dir, float dt, bool clamp)
    {
        float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        yaw = Mathf.MoveTowardsAngle(yaw, want, turnRate * dt);
        Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        Vector3 np = pos + f * speed * dt * Mathf.Clamp01(1.4f - Mathf.Abs(Mathf.DeltaAngle(yaw, want)) / 60f);
        if (clamp)
        {
            if (Inside(np.x, np.z)) np = pos;
            np = new Vector3(Mathf.Clamp(np.x, area.x, area.y), 0f, Mathf.Clamp(np.z, area.z, area.w));
        }
        pos = np;
    }

    void PickGoal()
    {
        for (int i = 0; i < 24; i++)
        {
            float lo = area.x, hi = area.y;
            if (player != null) { lo = Mathf.Max(area.x, player.position.x - 9f); hi = Mathf.Min(area.y, player.position.x + 9f); if (hi < lo + 2f) { lo = area.x; hi = area.y; } }
            float x = Mathf.Lerp(lo, hi, (float)rng.NextDouble()), z = Mathf.Lerp(area.z, area.w, (float)rng.NextDouble());
            if ((new Vector2(x, z) - new Vector2(pos.x, pos.z)).magnitude < 4f) continue;
            bool ok = true;
            for (int k = 1; k <= 8; k++) { float t = k / 8f; if (Inside(Mathf.Lerp(pos.x, x, t), Mathf.Lerp(pos.z, z, t))) ok = false; }
            if (!ok) continue;
            if (player != null && new Vector2(x - player.position.x, z - player.position.z).magnitude < 5f) continue;
            goal = new Vector3(x, 0f, z); return;
        }
        goal = pos;
    }

    void StartPunch() { state = State.Punch; stateT = 0f; impacted = false; punchArm = 1 - punchArm; speed = 0f; Log("punch"); }

    // ---- 迷路の中（大迷宮）：通路の中心を、行き先のタイルへ向かって歩く ----
    void StartMaze()
    {
        var floors = new List<Vector2Int>();
        for (int y = 0; y < maze.h; y++) for (int x = 0; x < maze.w; x++)
            if (maze.IsFloor(x, y) && Mathf.Abs(x - maze.start.x) + Mathf.Abs(y - maze.start.y) >= 12) floors.Add(new Vector2Int(x, y));
        if (floors.Count == 0) { Destroy(gameObject); return; }
        var t = floors[rng.Next(floors.Count)];
        pos = new Vector3((t.x + 0.5f) * mazeT, 0f, (t.y + 0.5f) * mazeT); yaw = 90f; state = State.Idle; riseOff = 0f; Place();
        Log("maze start " + t);
    }

    void WanderMaze(float dt)
    {
        if (path.Count == 0)
        {
            speed = Mathf.MoveTowards(speed, 0f, dt);
            if (state == State.Walk) { state = State.Idle; stateT = 0f; wanderCool = Random.Range(1f, 3f); }
            if (stateT > wanderCool) { MazePath(); if (path.Count > 0) { state = State.Walk; stateT = 0f; } else stateT = 0f; }
            return;
        }
        speed = Mathf.MoveTowards(speed, walkSpeed * Mathf.Pow(size, 0.6f), dt * 0.6f);
        Vector3 to = path[0] - pos; to.y = 0f;
        if (to.magnitude < 0.5f) { path.RemoveAt(0); return; }
        MoveToward(to.normalized, dt, false);
    }

    void MazePath()
    {
        var from = new Vector2Int(Mathf.FloorToInt(pos.x / mazeT), Mathf.FloorToInt(pos.z / mazeT));
        var prev = new Dictionary<Vector2Int, Vector2Int>(); var q = new Queue<Vector2Int>(); var order = new List<Vector2Int>();
        prev[from] = from; q.Enqueue(from);
        var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };
        while (q.Count > 0) { var c = q.Dequeue(); order.Add(c); foreach (var dd in dirs) { var n = c + dd; if (maze.IsFloor(n.x, n.y) && !prev.ContainsKey(n)) { prev[n] = c; q.Enqueue(n); } } }
        var far = order.FindAll(o => Mathf.Abs(o.x - from.x) + Mathf.Abs(o.y - from.y) >= 6);
        if (far.Count == 0) return;
        var goalT = far[rng.Next(far.Count)]; var stack = new List<Vector2Int>();
        for (var c = goalT; c != from; c = prev[c]) stack.Add(c);
        stack.Reverse(); path.Clear();
        foreach (var c in stack) path.Add(new Vector3((c.x + 0.5f) * mazeT, 0f, (c.y + 0.5f) * mazeT));
    }

    // ---- 崩れて消える（雪だるま） ----
    void StartCrumble()
    {
        state = State.Crumble; stateT = 0f; Log("crumble");
        crumbleOrder = new List<Transform>();
        foreach (var r in GetComponentsInChildren<MeshRenderer>()) crumbleOrder.Add(r.transform);
        for (int i = crumbleOrder.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var t = crumbleOrder[i]; crumbleOrder[i] = crumbleOrder[j]; crumbleOrder[j] = t; }
        crumbleNext = 0f; CameraFollow.Kick(0.15f);
    }

    void UpdateCrumble(float dt)
    {
        float per = 7.5f / Mathf.Max(1, crumbleOrder.Count + falling.Count);
        crumbleNext -= dt;
        while (crumbleNext <= 0f && crumbleOrder.Count > 0)
        {
            crumbleNext += per * 1.3f;
            var t = crumbleOrder[crumbleOrder.Count - 1]; crumbleOrder.RemoveAt(crumbleOrder.Count - 1);
            if (t == null) continue;
            t.SetParent(null, true);
            falling.Add(new Falling { t = t, v = new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(0.5f, 2.5f), Random.Range(-1.5f, 1.5f)) * size * 2f, spin = Random.insideUnitSphere * 90f });
            FluffFx.Burst(t.position, 3, 1.8f * size, 1.4f);
        }
        if (crumbleOrder.Count == 0 && falling.Count == 0 && stateT > 1f) { state = State.Gone; Log("gone"); enabled = false; Destroy(gameObject, 0.5f); }
    }

    void UpdateFalling(float dt)
    {
        for (int i = falling.Count - 1; i >= 0; i--)
        {
            var f = falling[i];
            if (f.t == null) { falling.RemoveAt(i); continue; }
            Vector3 p = f.t.position; float g = Meadow.Height(p.x, p.z) + 0.2f;
            if (f.landed <= 0f)
            {
                f.v.y -= 14f * dt; p += f.v * dt; f.t.Rotate(f.spin * dt, Space.World);
                if (p.y <= g) { p.y = g; f.landed = 0.001f; FluffFx.Burst(p, 5, 2.4f * size, 2f); CameraFollow.Kick(0.1f * Mathf.Min(1f, size * 2f)); }
                f.t.position = p;
            }
            else
            {
                f.landed += dt; f.t.localScale *= 1f - 1.6f * dt;
                if (f.landed > 0.9f) { Destroy(f.t.gameObject); falling.RemoveAt(i); }
            }
        }
    }

    // ---------------- ポーズ ----------------
    static float Sm(float a, float b, float t) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, t));
    float GroundAt(float x, float z) => Meadow.Height(x, z) - riseOff * size * Mathf.Max(0.001f, grow);

    void Place()
    {
        float S = size * Mathf.Max(0.001f, grow);
        pos.y = 0f;
        transform.localScale = Vector3.one * S;
        transform.position = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) - riseOff * S, pos.z);
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        Quaternion R = transform.rotation;
        Vector3 fwd = R * Vector3.forward, right = R * Vector3.right;

        const float stride = 3.0f;
        phase += 2f * Mathf.PI * 0.6f * speed / (stride * S) * Time.deltaTime;
        float walkW = Mathf.Clamp01(speed / (0.7f * Mathf.Pow(size, 0.6f)));

        float punchW = 0f, wind = 0f, slam = 0f;
        if (state == State.Punch)
        {
            float t = stateT;
            punchW = Sm(0f, 0.6f, t) * (1f - Sm(2.5f, 3.4f, t));
            wind = Sm(0.2f, 1.1f, t) * (1f - Sm(1.1f, 1.38f, t));
            slam = Sm(1.1f, 1.38f, t) * (1f - Sm(1.9f, 3.1f, t));
            if (!impacted && t >= 1.38f) { impacted = true; OnImpact(S); }
        }
        float lean = slam * 38f - wind * 14f + baseLean;
        float drop = slam * 0.9f + wind * 0.15f;

        float bob = Mathf.Cos(phase * 2f) * 0.14f * walkW;
        pelvis.position = transform.position + Vector3.up * ((HipY - drop + bob) * S);
        float sway = Mathf.Sin(phase) * 5f * walkW;
        pelvis.rotation = R * Quaternion.Euler(0, -sway * 0.6f, Mathf.Cos(phase) * 2.5f * walkW);
        spine.localRotation = Quaternion.Euler(lean + 3f * walkW, sway * 1.4f - (punchArm == 1 ? 1 : -1) * wind * 14f, 0f);
        head.localRotation = Quaternion.Euler(-lean * 0.5f + Mathf.Sin(Time.time * 0.6f) * 3f, Mathf.Sin(Time.time * 0.4f) * 12f, 0f);

        Foot(0, thigh0, shin0, foot0T, -1f, fwd, right, walkW, S, ref stance0);
        Foot(1, thigh1, shin1, foot1T, 1f, fwd, right, walkW, S, ref stance1);
        Arm(up0, low0, -1f, fwd, right, walkW, punchW, wind, slam, punchArm == 0, S);
        Arm(up1, low1, 1f, fwd, right, walkW, punchW, wind, slam, punchArm == 1, S);
    }

    void Foot(int idx, Transform thigh, Transform shin, Transform foot, float side, Vector3 fwd, Vector3 right, float walkW, float S, ref bool stance)
    {
        float s = Mathf.Repeat(phase / (2f * Mathf.PI) + (idx == 0 ? 0f : 0.5f), 1f);
        float z, lift = 0f;
        if (s < 0.6f) z = Mathf.Lerp(1.5f, -1.5f, s / 0.6f);
        else { float t = (s - 0.6f) / 0.4f; z = Mathf.Lerp(-1.5f, 1.5f, Mathf.SmoothStep(0f, 1f, t)); lift = Mathf.Sin(t * Mathf.PI) * 1.1f; }
        z *= walkW; lift *= walkW;
        Vector3 basePos = transform.position + right * (side * 1.4f * S) + fwd * (z * S);
        Vector3 w = new Vector3(basePos.x, GroundAt(basePos.x, basePos.z) + (lift + Ankle) * S, basePos.z);
        bool nowStance = lift < 0.02f;
        if (nowStance && !stance && walkW > 0.3f && grow > 0.9f && riseOff < 0.1f) FootFall(w, S);
        stance = nowStance;
        Quaternion R = Quaternion.Euler(0, yaw, 0);
        TwoBone(thigh, shin, w, R * Vector3.forward * 0.8f + Vector3.up * 0.3f, ThighL * S, ShinL * S);
        foot.position = w; foot.rotation = R;
    }

    void Arm(Transform up, Transform low, float side, Vector3 fwd, Vector3 right, float walkW, float punchW, float wind, float slam, bool active, float S)
    {
        Vector3 sh = up.position;
        float swing = Mathf.Cos(phase + (side < 0 ? Mathf.PI : 0f)) * 1.5f * walkW;
        Vector3 hang = sh + Vector3.down * ((ArmU + ArmL - 0.9f) * S) + right * (side * 0.5f * S) + fwd * ((0.3f + swing) * S);
        Vector3 target = hang;
        if (active && punchW > 0.001f)
        {
            Vector3 upT = transform.position + Vector3.up * ((HipY + 8.2f) * S) + right * (side * 1.7f * S) + fwd * (-0.6f * S);
            Vector3 ground = transform.position + right * (side * 2.3f * S) + fwd * (4.4f * S);
            ground.y = GroundAt(ground.x, ground.z) + 1.25f * S;
            float k = Mathf.Max(wind, slam);
            target = Vector3.Lerp(hang, slam > 0.001f ? Vector3.Lerp(upT, ground, slam) : upT, Mathf.Clamp01(k));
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
    void FootFall(Vector3 w, float S)
    {
        FluffFx.Burst(new Vector3(w.x, w.y - Ankle * S, w.z), 5, 1.6f * S, 1.6f);
        float d = player != null ? Vector3.Distance(player.position, w) : 10f;
        CameraFollow.Kick(Mathf.Lerp(0.14f, 0.04f, Mathf.Clamp01(d / 14f)) * Mathf.Min(1f, S * 1.6f));
    }

    void OnImpact(float S)
    {
        var low = punchArm == 0 ? low0 : low1;
        Vector3 fist = low.position + low.forward * ((ArmL + 0.2f) * S);
        FluffFx.Burst(new Vector3(fist.x, fist.y - 1f * S, fist.z), 26, 3.0f * S, 4.2f);
        CameraFollow.Kick(0.55f * Mathf.Min(1f, S * 1.2f));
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

// 氷河の地面の割れ目（放射状のひび。暗い縁の上に白い芯）
public class CrackFx : MonoBehaviour
{
    Mesh mesh; Color[] cols; Vector3[] baseV; float fade = 1f; bool fading; Vector3 center;
    public static CrackFx Create(Vector3 c, float radius)
    {
        var go = new GameObject("IceCracks"); var f = go.AddComponent<CrackFx>(); f.Build(c, radius); return f;
    }
    void Build(Vector3 c, float radius)
    {
        center = c; var r = new System.Random(11); var v = new List<Vector3>(); var col = new List<Color>(); var t = new List<int>(); var u = new List<Vector2>();
        void Strip(List<Vector3> pts, float w0, float w1, Color k, float lift)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                Vector3 a = pts[i], b = pts[i + 1]; Vector3 d = (b - a); d.y = 0; d.Normalize(); Vector3 n = new Vector3(-d.z, 0, d.x);
                float wa = Mathf.Lerp(w0, w1, (float)i / (pts.Count - 1)), wb = Mathf.Lerp(w0, w1, (float)(i + 1) / (pts.Count - 1));
                int q = v.Count;
                foreach (var p in new[] { a - n * wa, a + n * wa, b - n * wb, b + n * wb }) { v.Add(new Vector3(p.x, Meadow.Height(p.x, p.z) + lift, p.z)); col.Add(k); u.Add(Vector2.zero); }
                t.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
            }
        }
        var lines = new List<(List<Vector3> pts, float w)>();
        for (int i = 0; i < 9; i++)
        {
            float ang = (i + (float)r.NextDouble() * 0.5f) * Mathf.PI * 2f / 9f; var pts = new List<Vector3> { c }; Vector3 cur = c;
            int segs = 6; float seg = radius / segs;
            for (int s = 0; s < segs; s++)
            {
                ang += ((float)r.NextDouble() - 0.5f) * 0.6f; cur += new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * seg * (0.8f + 0.4f * (float)r.NextDouble()); pts.Add(cur);
                if (s == 2 || s == 4) lines.Add((new List<Vector3> { cur, cur + new Vector3(Mathf.Cos(ang + (s == 2 ? 0.7f : -0.7f)), 0, Mathf.Sin(ang + (s == 2 ? 0.7f : -0.7f))) * seg * 1.6f }, 0.1f));
            }
            lines.Add((pts, 0.3f));
        }
        foreach (var l in lines) Strip(l.pts, l.w, l.w * 0.25f, new Color(0.04f, 0.08f, 0.16f, 0.95f), 0.05f);
        foreach (var l in lines) Strip(l.pts, l.w * 0.45f, l.w * 0.1f, new Color(0.75f, 0.92f, 1f, 0.95f), 0.06f);
        mesh = new Mesh { name = "IceCracks" }; mesh.SetVertices(v); mesh.SetColors(col); mesh.SetUVs(0, u); mesh.SetTriangles(t, 0); mesh.bounds = new Bounds(c, Vector3.one * 200f);
        cols = col.ToArray(); baseV = v.ToArray();
        var mat = new Material(Shader.Find("NONO/Puff")); mat.SetTexture("_BaseMap", Texture2D.whiteTexture);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        Grow(0f);
    }
    // 中心から外へ割れていく
    public void Grow(float k)
    {
        var v = new Vector3[baseV.Length];
        for (int i = 0; i < v.Length; i++) { var p = baseV[i] - center; v[i] = center + new Vector3(p.x * Mathf.Max(0.05f, k), p.y, p.z * Mathf.Max(0.05f, k)); }
        mesh.vertices = v;
    }
    public void Fade() { fading = true; }
    void Update()
    {
        if (!fading) return;
        fade -= Time.deltaTime / 9f; if (fade <= 0f) { Destroy(gameObject); return; }
        var c = new Color[cols.Length]; for (int i = 0; i < c.Length; i++) { c[i] = cols[i]; c[i].a *= fade; }
        mesh.colors = c;
    }
}
