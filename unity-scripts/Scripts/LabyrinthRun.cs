using System.Collections.Generic;
using UnityEngine;

// 大迷宮のシーン。入るたびに seed で迷宮を生成し、床・壁・階段・宝珠を実行時に組み立てる。
// 階の移動は同じシーンの読み直し（暗転は RegionTransition）。画面右上に踏破済みの部屋だけを開示するミニマップを出す。
[DefaultExecutionOrder(-100)]
public class LabyrinthRun : MonoBehaviour
{
    [SerializeField] Material floorMat, wallMat, stoneMat, lampMat, orbMat, flameMat, darkMat, metalMat, golemMat, golemAccent, golemGlow;
    [SerializeField] GameObject creaturePrefab; [SerializeField] Material[] creatureMats; [SerializeField] AnimationClip creatureIdle, creatureMove;
    public static readonly Vector2 GateFront = new Vector2(6f, 1.6f); // 黄昏の地の石門の前（戻る位置）
    public const string ReturnScene = "Tasogare";
    const float T = 2.5f, WallH = 2.6f;

    LabData d; Transform content, player, orb; Light orbLight;
    byte[] visited; Texture2D mini; int lastTx = -1, lastTy = -1;
    Vector3 startPos, goalPos; bool exitArmed, finished;
    string toast; float toastUntil, flashUntil;
    class Trap { public LabTrap t; public Transform vis; public bool shown; public Vector3 pos; }
    readonly List<Trap> traps = new List<Trap>();
    class Arrow { public Transform tf; public float vx, wait; }
    readonly List<Arrow> arrows = new List<Arrow>();
    int trapTx = -1, trapTy = -1; Vector3 prevSafe; Vector3 stairDir = Vector3.forward; bool trapBusy;
    Font font; GUIStyle styleBig, styleSmall, shadowBig, shadowSmall;

    void Awake() { Meadow.Flat = true; }
    void OnDestroy() { Meadow.Flat = false; Shader.SetGlobalVector("_LabPlayer", new Vector4(-9999f, -9999f, 0f, 0f)); }

    void Start()
    {
        if (!LabyrinthState.active) LabyrinthState.Begin();
        var pc = FindFirstObjectByType<PlayerController>();
        player = pc.transform;
        var ds = player.GetComponentInChildren<DepthScale>(); if (ds != null) Destroy(ds);
        BuildFloor(LabyrinthState.floor);
        Teleport(startPos, 4);
        Show(LabyrinthState.floor == 1 ? $"大迷宮に入った。今回の最奥は地下{LabyrinthState.deepest}階…" :
            $"地下{LabyrinthState.floor}階（{LabyrinthGen.BandName(d.band)}）" + (LabyrinthState.floor == LabyrinthState.deepest ? "　ここが最奥だ" : ""));
        MarkVisited();
        if (creaturePrefab != null) new GameObject("Minotaur").AddComponent<ModelCreature>().InitLab(d, T, creaturePrefab, creatureMats, creatureIdle, creatureMove, 4.5f); // 迷路をうろつくミノタウロス
        else if (golemMat != null) new GameObject("StoneGolem").AddComponent<Golem>().InitLab(golemMat, golemAccent, golemGlow, d, T);
    }

    void Teleport(Vector3 p, int row)
    {
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false; player.position = new Vector3(p.x, 0f, p.z); cc.enabled = true; Physics.SyncTransforms();
        var anim = player.GetComponentInChildren<SpriteFrameAnimator>(); if (anim != null) anim.Face(row);
    }

    Vector3 World(int tx, int ty) => new Vector3((tx + 0.5f) * T, 0f, (ty + 0.5f) * T);
    Vector2Int TileOf(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / T), Mathf.FloorToInt(p.z / T));
    void Show(string msg) { toast = msg; toastUntil = Time.time + 3.4f; }

    // ---------- 組み立て ----------
    void BuildFloor(int floor)
    {
        d = LabyrinthGen.ForFloor(LabyrinthState.seed, floor, LabyrinthState.deepest);
        content = new GameObject("LabContent").transform;
        startPos = World(d.start.x, d.start.y); goalPos = World(d.goal.x, d.goal.y);
        Vector3 stairTile = startPos; stairDir = FindStairDir(out stairTile); startPos = stairTile - stairDir * 0.7f;
        visited = new byte[d.w * d.h]; exitArmed = false;
        mini = new Texture2D(d.w, d.h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        // 床：床タイルだけに四角を張る
        var fv = new List<Vector3>(); var fu = new List<Vector2>(); var ft = new List<int>(); var fn = new List<Vector3>();
        for (int y = 0; y < d.h; y++) for (int x = 0; x < d.w; x++)
        {
            if (!d.IsFloor(x, y)) continue;
            if (!d.deepest && x == d.goal.x && y == d.goal.y) continue; // 下り階段は床に穴を開ける
            int k = fv.Count; float x0 = x * T, x1 = (x + 1) * T, z0 = y * T, z1 = (y + 1) * T;
            fv.Add(new Vector3(x0, 0, z0)); fv.Add(new Vector3(x0, 0, z1)); fv.Add(new Vector3(x1, 0, z1)); fv.Add(new Vector3(x1, 0, z0));
            fu.Add(new Vector2(0, 0)); fu.Add(new Vector2(0, 1)); fu.Add(new Vector2(1, 1)); fu.Add(new Vector2(1, 0));
            for (int i = 0; i < 4; i++) fn.Add(Vector3.up);
            ft.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        Obj("Floor", MakeMesh(fv, fu, fn, ft), floorMat, false);

        // 壁：床に面した側面と上面だけを張る。当たり判定は床に（斜めも）接する壁タイルに置く
        var wv = new List<Vector3>(); var wu = new List<Vector2>(); var wt = new List<int>(); var wn = new List<Vector3>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e, Vector3 n)
        {
            int k = wv.Count; wv.Add(a); wv.Add(b); wv.Add(c); wv.Add(e);
            wu.Add(new Vector2(0, 0)); wu.Add(new Vector2(0, 1)); wu.Add(new Vector2(1, 1)); wu.Add(new Vector2(1, 0));
            for (int i = 0; i < 4; i++) wn.Add(n);
            wt.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
        }
        var colRoot = new GameObject("Colliders").transform; colRoot.SetParent(content, false);
        for (int y = 0; y < d.h; y++) for (int x = 0; x < d.w; x++)
        {
            if (d.IsFloor(x, y)) continue;
            bool adj4 = d.IsFloor(x + 1, y) || d.IsFloor(x - 1, y) || d.IsFloor(x, y + 1) || d.IsFloor(x, y - 1);
            bool adj8 = adj4 || d.IsFloor(x + 1, y + 1) || d.IsFloor(x - 1, y + 1) || d.IsFloor(x + 1, y - 1) || d.IsFloor(x - 1, y - 1);
            float x0 = x * T, x1 = (x + 1) * T, z0 = y * T, z1 = (y + 1) * T;
            if (adj8)
            {
                var col = new GameObject("W").AddComponent<BoxCollider>();
                col.transform.SetParent(colRoot, false); col.transform.position = new Vector3((x + 0.5f) * T, WallH / 2f, (y + 0.5f) * T);
                col.size = new Vector3(T, WallH, T);
            }
            if (!adj4) continue;
            Quad(new Vector3(x0, WallH, z0), new Vector3(x0, WallH, z1), new Vector3(x1, WallH, z1), new Vector3(x1, WallH, z0), Vector3.up);
            if (d.IsFloor(x, y - 1)) Quad(new Vector3(x0, 0, z0), new Vector3(x0, WallH, z0), new Vector3(x1, WallH, z0), new Vector3(x1, 0, z0), Vector3.back);
            if (d.IsFloor(x, y + 1)) Quad(new Vector3(x1, 0, z1), new Vector3(x1, WallH, z1), new Vector3(x0, WallH, z1), new Vector3(x0, 0, z1), Vector3.forward);
            if (d.IsFloor(x - 1, y)) Quad(new Vector3(x0, 0, z1), new Vector3(x0, WallH, z1), new Vector3(x0, WallH, z0), new Vector3(x0, 0, z0), Vector3.left);
            if (d.IsFloor(x + 1, y)) Quad(new Vector3(x1, 0, z0), new Vector3(x1, WallH, z0), new Vector3(x1, WallH, z1), new Vector3(x1, 0, z1), Vector3.right);
        }
        Obj("Walls", MakeMesh(wv, wu, wn, wt), wallMat, false);
        // 迷宮の外周（外へ出ないように）
        foreach (var (c, s) in new[] { (new Vector3(-1f, 1.5f, d.h * T / 2), new Vector3(2f, 3f, d.h * T + 4f)), (new Vector3(d.w * T + 1f, 1.5f, d.h * T / 2), new Vector3(2f, 3f, d.h * T + 4f)),
            (new Vector3(d.w * T / 2, 1.5f, -1f), new Vector3(d.w * T + 4f, 3f, 2f)), (new Vector3(d.w * T / 2, 1.5f, d.h * T + 1f), new Vector3(d.w * T + 4f, 3f, 2f)) })
        { var b = new GameObject("Edge").AddComponent<BoxCollider>(); b.transform.SetParent(colRoot, false); b.transform.position = c; b.size = s; }

        // 部屋の灯り（光る小さな燭台。実際の光はプレイヤーの提灯のみ）
        foreach (var r in d.rooms) AddLamp(World(r.x, r.y) + new Vector3(-T * 0.35f, 0, -T * 0.35f));

        // 入口（上の階への階段）：いちばん近い壁に付ける。出口は階段の手前
        StairsUp(stairTile, stairDir);
        if (d.deepest) Orb(goalPos); else StairsDown(goalPos);
        AddLamp(stairTile - stairDir * 0.4f + new Vector3(stairDir.z, 0, stairDir.x) * 1.15f);
        BuildTraps();
    }

    static Mesh MakeMesh(List<Vector3> v, List<Vector2> u, List<Vector3> n, List<int> t)
    {
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetUVs(0, u); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }
    GameObject Obj(string name, Mesh mesh, Material mat, bool shadows)
    {
        var go = new GameObject(name); go.transform.SetParent(content, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        return go;
    }
    GameObject Prim(PrimitiveType t, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(t); go.name = name; Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(content, false); go.transform.position = pos; go.transform.localScale = scale;
        var mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        return go;
    }
    void AddLamp(Vector3 p)
    {
        Prim(PrimitiveType.Cube, "LampPost", p + new Vector3(0, 0.35f, 0), new Vector3(0.14f, 0.7f, 0.14f), stoneMat);
        Prim(PrimitiveType.Cube, "LampFlame", p + new Vector3(0, 0.78f, 0), new Vector3(0.16f, 0.2f, 0.16f), flameMat);
        var q = Prim(PrimitiveType.Quad, "LampGlow", p + new Vector3(0, 0.9f, 0), new Vector3(1.6f, 1.6f, 1f), lampMat);
        q.transform.rotation = Quaternion.LookRotation(Vector3.forward);
    }
    // 開始タイルから4方向に進み、最初に当たる壁がいちばん近い向きを探す（階段を付ける壁）
    Vector3 FindStairDir(out Vector3 tileCenter)
    {
        int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
        int best = 99, bi = 0; Vector2Int bt = d.start;
        for (int k = 0; k < 4; k++)
        {
            int x = d.start.x, y = d.start.y, n = 0;
            while (d.IsFloor(x + dx[k], y + dz[k])) { x += dx[k]; y += dz[k]; n++; }
            if (n < best || (n == best && k == 2)) { best = n; bi = k; bt = new Vector2Int(x, y); }
        }
        tileCenter = World(bt.x, bt.y);
        return new Vector3(dx[bi], 0, dz[bi]);
    }
    GameObject Step(Vector3 center, Vector3 size, Material m, string name = "Step")
    {
        var go = Prim(PrimitiveType.Cube, name, center, size, m); return go;
    }
    // 上り階段：壁に向かって6段、両側に石の縁、壁には門枠と外の光
    void StairsUp(Vector3 tile, Vector3 dir)
    {
        Vector3 side = new Vector3(dir.z, 0, dir.x); // 階段の幅の向き
        bool alongX = Mathf.Abs(dir.x) > 0.5f;
        float depth = 0.2f, w = 1.5f;
        for (int i = 0; i < 6; i++)
        {
            float h = 0.16f * (i + 1);
            var c = tile + dir * (0.05f + depth * (i + 0.5f)) + Vector3.up * (h / 2f);
            Step(c, alongX ? new Vector3(depth, h, w) : new Vector3(w, h, depth), floorMat);
        }
        var ramp = new GameObject("StairRamp"); ramp.transform.SetParent(content, false);
        ramp.transform.position = tile; ramp.transform.rotation = Quaternion.LookRotation(dir);
        var rz = ramp.AddComponent<RampZone>(); rz.halfW = w / 2f; rz.z0 = 0.05f; rz.z1 = 0.05f + depth * 6f; rz.h0 = 0f; rz.h1 = 0.16f * 6f; // 階段は坂として登れる
        float len = 1.2f, topH = 1.0f;
        foreach (float sgn in new[] { -1f, 1f })
        {
            var c = tile + dir * (0.05f + len / 2f) + side * (sgn * (w / 2f + 0.1f)) + Vector3.up * (topH / 2f + 0.03f);
            Step(c, alongX ? new Vector3(len, topH + 0.06f, 0.2f) : new Vector3(0.2f, topH + 0.06f, len), stoneMat, "Rail");
            var post = tile + dir * 0.12f + side * (sgn * (w / 2f + 0.1f)) + Vector3.up * 1.15f;
            Step(post, new Vector3(0.24f, 0.3f, 0.24f), stoneMat, "Post");
        }
        // 壁の門枠：柱2本と楣。中は外の光
        Vector3 face = tile + dir * (T / 2f - 0.04f);
        foreach (float sgn in new[] { -1f, 1f })
            Step(face + side * (sgn * 0.95f) + Vector3.up * 1.15f, new Vector3(0.22f, 2.3f, 0.22f), stoneMat, "Jamb");
        Step(face + Vector3.up * 2.3f, alongX ? new Vector3(0.26f, 0.24f, 2.2f) : new Vector3(2.2f, 0.24f, 0.26f), stoneMat, "Lintel");
        var glow = Prim(PrimitiveType.Quad, "ExitLight", face + Vector3.up * 1.1f - dir * 0.03f, new Vector3(1.6f, 2.2f, 1f), lampMat);
        glow.transform.rotation = Quaternion.LookRotation(-dir);
        var l = new GameObject("StairLight"); l.transform.SetParent(content, false); l.transform.position = face + Vector3.up * 1.4f - dir * 0.6f;
        var lt = l.AddComponent<Light>(); lt.type = LightType.Point; lt.color = new Color(1f, 0.85f, 0.6f); lt.intensity = 2.2f; lt.range = 5f; lt.shadows = LightShadows.None;
    }
    // 下り階段：床のタイルを抜いて、5段で穴の底へ。階段は北→南に下がり、奥は闇
    void StairsDown(Vector3 p)
    {
        float half = T / 2f, depth = 1.6f;
        // 穴の壁（内向き）
        Step(p + new Vector3(0, -depth / 2f, half - 0.02f), new Vector3(T, depth, 0.1f), wallMat, "PitN");
        Step(p + new Vector3(-half + 0.02f, -depth / 2f, 0), new Vector3(0.1f, depth, T), wallMat, "PitW");
        Step(p + new Vector3(half - 0.02f, -depth / 2f, 0), new Vector3(0.1f, depth, T), wallMat, "PitE");
        Step(p + new Vector3(0, -depth / 2f, -half + 0.02f), new Vector3(T, depth, 0.1f), darkMat, "PitS");
        // 縁取り
        foreach (var o in new[] { new Vector3(0, 0, half + 0.08f), new Vector3(0, 0, -half - 0.08f) })
            Step(p + o + Vector3.up * 0.06f, new Vector3(T + 0.3f, 0.12f, 0.16f), stoneMat, "Coping");
        foreach (var o in new[] { new Vector3(half + 0.08f, 0, 0), new Vector3(-half - 0.08f, 0, 0) })
            Step(p + o + Vector3.up * 0.06f, new Vector3(0.16f, 0.12f, T), stoneMat, "Coping");
        // 段：上の縁から南へ5段
        for (int i = 0; i < 5; i++)
        {
            float top = -0.3f * (i + 1), zc = half - 0.4f * (i + 0.5f) - 0.05f;
            float thick = 0.3f * (i + 1);
            var c = p + new Vector3(0, top - 0.04f - 0.2f, zc) ; // 上面が top になるよう、厚み 0.4 の箱
            Step(new Vector3(c.x, top - 0.2f, c.z), new Vector3(T - 0.14f, 0.4f, 0.4f), floorMat, "Step");
        }
        Step(p + new Vector3(0, -depth + 0.1f, -half + 0.5f), new Vector3(T - 0.14f, 0.2f, 1.0f), darkMat, "Bottom");
        var gl = new GameObject("PitLight"); gl.transform.SetParent(content, false); gl.transform.position = p + Vector3.up * 0.2f;
        var lt = gl.AddComponent<Light>(); lt.type = LightType.Point; lt.color = new Color(0.55f, 0.75f, 1f); lt.intensity = 1.2f; lt.range = 4f; lt.shadows = LightShadows.None;
        var ring = Prim(PrimitiveType.Quad, "Ring", p + new Vector3(0, 0.035f, 0), new Vector3(T + 0.5f, T + 0.5f, 1f), lampMat);
        ring.transform.rotation = Quaternion.Euler(90, 0, 0);
    }

    // ---------- 罠（踏むまで見えない。HP の仕組みはまだないので、押し戻し・矢・落下・ワープで表す） ----------
    void BuildTraps()
    {
        traps.Clear(); arrows.Clear(); trapTx = trapTy = -1;
        foreach (var t in d.traps)
        {
            var pos = World(t.tx, t.ty);
            var root = new GameObject("Trap_" + t.kind).transform; root.SetParent(content, false); root.position = pos;
            Transform Part(PrimitiveType pt, Vector3 lp, Vector3 sc, Material m)
            {
                var g = Prim(pt, "p", pos + lp, sc, m).transform; g.SetParent(root, true); return g;
            }
            if (t.kind == "spike")
            {
                Part(PrimitiveType.Cube, new Vector3(0, 0.03f, 0), new Vector3(1.5f, 0.06f, 1.5f), stoneMat);
                foreach (var o in new[] { (-0.45f, -0.45f), (0.45f, -0.45f), (0f, 0f), (-0.45f, 0.45f), (0.45f, 0.45f), (0f, -0.45f), (0f, 0.45f), (-0.45f, 0f), (0.45f, 0f) })
                {
                    var sp = Part(PrimitiveType.Cube, new Vector3(o.Item1, 0.2f, o.Item2), new Vector3(0.11f, 0.34f, 0.11f), metalMat); sp.rotation = Quaternion.Euler(0, 45f, 0);
                    var tip = Part(PrimitiveType.Cube, new Vector3(o.Item1, 0.4f, o.Item2), new Vector3(0.05f, 0.1f, 0.05f), metalMat); tip.rotation = Quaternion.Euler(0, 45f, 0);
                }
            }
            else if (t.kind == "pit") { Part(PrimitiveType.Cylinder, new Vector3(0, 0.025f, 0), new Vector3(1.6f, 0.01f, 1.6f), darkMat); Part(PrimitiveType.Cylinder, new Vector3(0, 0.012f, 0), new Vector3(1.85f, 0.01f, 1.85f), stoneMat); }
            else if (t.kind == "warp") { Part(PrimitiveType.Cylinder, new Vector3(0, 0.03f, 0), new Vector3(1.5f, 0.01f, 1.5f), orbMat); Part(PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0), new Vector3(0.95f, 0.01f, 0.95f), darkMat); }
            else { Part(PrimitiveType.Cube, new Vector3(0, 0.025f, 0), new Vector3(1.2f, 0.05f, 1.2f), stoneMat); Part(PrimitiveType.Cube, new Vector3(-0.62f, 0.2f, 0), new Vector3(0.1f, 0.35f, 0.4f), metalMat); }
            root.gameObject.SetActive(false);
            traps.Add(new Trap { t = t, vis = root, pos = pos });
        }
    }

    void MovePlayer(Vector3 p)
    {
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false; player.position = new Vector3(p.x, 0f, p.z); cc.enabled = true; Physics.SyncTransforms();
    }

    void CheckTrap(Vector2Int pt)
    {
        if (trapBusy || (pt.x == trapTx && pt.y == trapTy)) return;
        var prev = new Vector2Int(trapTx, trapTy); trapTx = pt.x; trapTy = pt.y;
        var tr = traps.Find(o => o.t.tx == pt.x && o.t.ty == pt.y);
        if (tr == null) { prevSafe = player.position; return; }
        if (!tr.shown) { tr.shown = true; tr.vis.gameObject.SetActive(true); }
        switch (tr.t.kind)
        {
            case "spike":
                Show("トゲの床だ！ 足を取られて押し戻された"); flashUntil = Time.time + 0.35f;
                MovePlayer(prevSafe == Vector3.zero ? startPos : prevSafe); trapTx = -1;
                break;
            case "arrow":
                {
                    Show("矢の仕掛けだ！");
                    LabRoom room = d.rooms.Find(r => pt.x >= r.x && pt.x < r.x + r.w && pt.y >= r.y && pt.y < r.y + r.h);
                    bool fromL = Random.value < 0.5f;
                    float x0 = room != null ? (fromL ? room.x : room.x + room.w) * T + (fromL ? 0.3f : -0.3f) : player.position.x - 8f;
                    var tf = Prim(PrimitiveType.Cube, "Arrow", new Vector3(x0, 0.95f, player.position.z), new Vector3(0.85f, 0.05f, 0.05f), metalMat).transform;
                    arrows.Add(new Arrow { tf = tf, vx = fromL ? 7.5f : -7.5f, wait = 0.35f });
                    prevSafe = player.position;
                    break;
                }
            case "pit":
                {
                    int dd = Mathf.Min(LabyrinthState.deepest, LabyrinthState.floor + 1 + Random.Range(0, 5)) - LabyrinthState.floor;
                    flashUntil = Time.time + 0.25f;
                    if (dd <= 0) { Show("落とし穴だ！ だが底は固く、這い上がった"); break; }
                    Show($"落とし穴だ！ {dd}階 落ちて 地下{LabyrinthState.floor + dd}階へ");
                    trapBusy = true; int nf = LabyrinthState.floor + dd; StartCoroutine(GoFloor(nf));
                    break;
                }
            case "warp":
                {
                    int nf = LabyrinthState.floor;
                    for (int g = 0; g < 20 && nf == LabyrinthState.floor; g++) nf = Random.Range(1, LabyrinthState.deepest + 1);
                    Show($"ワープの床だ！ 地下{nf}階へ飛ばされた");
                    trapBusy = true; StartCoroutine(GoFloor(nf));
                    break;
                }
        }
    }
    System.Collections.IEnumerator GoFloor(int f)
    {
        yield return new WaitForSeconds(0.4f);
        LabyrinthState.floor = f; RegionTransition.Go("Labyrinth", Vector2.zero, 4);
    }
    void UpdateArrows()
    {
        for (int i = arrows.Count - 1; i >= 0; i--)
        {
            var a = arrows[i];
            if (a.wait > 0f) { a.wait -= Time.deltaTime; continue; }
            var p = a.tf.position; p.x += a.vx * Time.deltaTime; a.tf.position = p;
            var at = TileOf(p);
            bool hit = Mathf.Abs(p.x - player.position.x) < 0.55f && Mathf.Abs(p.z - player.position.z) < 0.55f;
            if (hit) { Show("矢が当たった！ よろめいた"); flashUntil = Time.time + 0.3f; }
            if (hit || !d.IsFloor(at.x, at.y)) { Destroy(a.tf.gameObject); arrows.RemoveAt(i); }
        }
    }

    void Orb(Vector3 p)
    {
        orb = Prim(PrimitiveType.Sphere, "Orb", p + new Vector3(0, 1.25f, 0), Vector3.one * 0.7f, orbMat).transform;
        var lg = new GameObject("OrbLight"); lg.transform.SetParent(content, false); lg.transform.position = p + new Vector3(0, 1.5f, 0);
        orbLight = lg.AddComponent<Light>(); orbLight.type = LightType.Point; orbLight.color = new Color(0.18f, 0.91f, 0.75f); orbLight.intensity = 7f; orbLight.range = 8f; orbLight.shadows = LightShadows.None;
        var g = Prim(PrimitiveType.Quad, "OrbGlow", p + new Vector3(0, 1.3f, 0), new Vector3(3.2f, 3.2f, 1f), lampMat); g.transform.rotation = Quaternion.LookRotation(Vector3.forward);
    }

    // ---------- 毎フレーム ----------
    void Update()
    {
        if (player == null || d == null) return;
        Shader.SetGlobalVector("_LabPlayer", new Vector4(player.position.x, player.position.z, 0f, 0f));
        if (orb != null) { orb.Rotate(0f, 80f * Time.deltaTime, 0f); orb.position = goalPos + new Vector3(0, 1.25f + Mathf.Sin(Time.time * 2f) * 0.12f, 0); if (orbLight != null) orbLight.intensity = 6f + Mathf.Sin(Time.time * 2f) * 1.5f; }
        if (RegionTransition.Busy || finished) return;
        UpdateArrows();
        var pt = TileOf(player.position);
        if (!d.IsFloor(pt.x, pt.y)) return;
        CheckTrap(pt);
        if (pt.x != lastTx || pt.y != lastTy) { lastTx = pt.x; lastTy = pt.y; MarkVisited(); }
        float dStart = Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(startPos.x, startPos.z));
        if (!exitArmed && dStart > 3f) exitArmed = true;
        if (exitArmed && dStart < 0.9f)
        {
            if (LabyrinthState.floor == 1) { LabyrinthState.End(); RegionTransition.Go(ReturnScene, GateFront, 0); }
            else { LabyrinthState.floor--; RegionTransition.Go("Labyrinth", Vector2.zero, 4); }
            return;
        }
        float dGoal = Vector2.Distance(new Vector2(player.position.x, player.position.z), new Vector2(goalPos.x, goalPos.z));
        if (dGoal < 0.9f)
        {
            if (!d.deepest) { LabyrinthState.floor++; RegionTransition.Go("Labyrinth", Vector2.zero, 4); }
            else
            {
                finished = true; Show("最深部の宝珠に触れた！ 大迷宮を踏破した。入口へ戻ります…");
                Invoke(nameof(LeaveCleared), 3.2f);
            }
        }
    }
    void LeaveCleared() { LabyrinthState.End(); RegionTransition.Go(ReturnScene, GateFront, 0); }

    // 入った部屋は部屋全体、通路は周囲2タイルだけ開示する
    void MarkVisited()
    {
        var pt = TileOf(player.position);
        void Mark(int x, int y) { if (d.IsFloor(x, y)) visited[y * d.w + x] = 1; }
        foreach (var r in d.rooms) if (pt.x >= r.x && pt.x < r.x + r.w && pt.y >= r.y && pt.y < r.y + r.h)
            for (int y = r.y; y < r.y + r.h; y++) for (int x = r.x; x < r.x + r.w; x++) Mark(x, y);
        for (int dy = -2; dy <= 2; dy++) for (int dx = -2; dx <= 2; dx++) { if (Mathf.Abs(dx) == 2 && Mathf.Abs(dy) == 2) continue; Mark(pt.x + dx, pt.y + dy); }
        var px = new Color32[d.w * d.h];
        var tan = new Color32(201, 180, 137, 255); var clear = new Color32(0, 0, 0, 0);
        for (int i = 0; i < px.Length; i++) px[i] = visited[i] != 0 ? tan : clear;
        if (visited[d.goal.y * d.w + d.goal.x] != 0) px[d.goal.y * d.w + d.goal.x] = d.deepest ? new Color32(47, 232, 192, 255) : new Color32(159, 200, 255, 255);
        if (visited[d.start.y * d.w + d.start.x] != 0) px[d.start.y * d.w + d.start.x] = new Color32(255, 255, 255, 255);
        if (pt.x >= 0 && pt.y >= 0 && pt.x < d.w && pt.y < d.h) px[pt.y * d.w + pt.x] = new Color32(255, 215, 94, 255);
        mini.SetPixels32(px); mini.Apply();
    }

    // ---------- 画面表示 ----------
    void OnGUI()
    {
        if (d == null) return;
        if (font == null) font = Resources.Load<Font>("RegionLabelFont");
        int big = Mathf.Max(18, Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.034f));
        if (styleBig == null || styleBig.fontSize != big)
        {
            styleBig = new GUIStyle(GUI.skin.label) { font = font, fontSize = big, alignment = TextAnchor.UpperLeft, wordWrap = false }; styleBig.normal.textColor = Color.white;
            shadowBig = new GUIStyle(styleBig); shadowBig.normal.textColor = new Color(0, 0, 0, 0.8f);
        }
        float pad = big * 0.6f, regionSize = Mathf.Max(22, Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.06f));
        var sa = Screen.safeArea; float mm = Mathf.Min(Screen.width, Screen.height) * 0.045f;
        float regionH = (Screen.height - sa.yMax) + mm + regionSize * 1.75f; // 地方名（左上）の下に、階層の表示を置く
        string hud = $"地下{d.floor}階（{LabyrinthGen.BandName(d.band)}） 最奥は地下{LabyrinthState.deepest}階";
        var hr = new Rect(sa.x + mm, regionH, Screen.width - (sa.x + mm) * 2f, big * 1.6f);
        GUI.Label(new Rect(hr.x + 2, hr.y + 2, hr.width, hr.height), hud, shadowBig); GUI.Label(hr, hud, styleBig);
        if (Time.time < toastUntil && !string.IsNullOrEmpty(toast))
        {
            var tr = new Rect(pad, Screen.height - big * 3.2f, Screen.width - pad * 2f, big * 1.8f);
            GUI.Label(new Rect(tr.x + 2, tr.y + 2, tr.width, tr.height), toast, shadowBig); GUI.Label(tr, toast, styleBig);
        }
        if (Time.time < flashUntil) { GUI.color = new Color(0.85f, 0.1f, 0.1f, 0.35f * (flashUntil - Time.time) / 0.35f); GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white; }
        if (CameraSettingsUI.Open) return; // 設定画面の上にミニマップを重ねない
        // ミニマップ（右上）。北が上
        float cell = Mathf.Max(4f, Mathf.Round(Mathf.Min(Screen.width, Screen.height) * 0.0085f));
        float mw = d.w * cell, mh = d.h * cell, mx = Screen.width - mw - pad, my = Mathf.Max(pad + big * 1.5f, CameraSettingsUI.BottomY + pad * 0.6f + big * 1.4f);
        GUI.color = new Color(0f, 0f, 0f, 0.55f); GUI.DrawTexture(new Rect(mx - 4, my - 4, mw + 8, mh + 8), Texture2D.whiteTexture);
        GUI.color = Color.white; GUI.DrawTexture(new Rect(mx, my, mw, mh), mini, ScaleMode.StretchToFill, true);
        // テクスチャは y が下から上（北が上）に並ぶので、そのまま北が上になる
        var lab = new Rect(mx, my - big * 1.35f, mw, big * 1.4f);
        GUI.Label(new Rect(lab.x + 1, lab.y + 1, lab.width, lab.height), "大迷宮", shadowBig); GUI.Label(lab, "大迷宮", styleBig);
    }
}
