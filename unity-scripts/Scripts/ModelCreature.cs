using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

public enum CreatureMode { FlyCircuit, EmergeFly, FlyLand, Ground }

// Asset Store のモデル（龍・ミノタウロス）を、地方ごとの動きで動かす。
//  FlyCircuit：空を大きく周回する（天嶺の霊峰）   EmergeFly：地面から現れて飛び立つ（妖怪の里）
//  FlyLand：空から舞い降りて着地する（大溪谷）     Ground：（氷河）割れ目から出てきて歩く／（終末の大地）最初から歩く
// どれもプレイヤーを狙わず、攻撃しない。大きさは targetSize（m）に自動でそろえる。
public class ModelCreature : MonoBehaviour
{
    [SerializeField] GameObject modelPrefab;
    [SerializeField] Material[] mats;
    [SerializeField] AnimationClip idleClip, moveClip, fastClip, takeOffClip, landClip;
    [SerializeField] CreatureMode mode = CreatureMode.FlyCircuit;
    [SerializeField] float targetSize = 7.5f;
    [SerializeField] bool sizeByHeight;
    [SerializeField] float yawOffset;                                     // モデルの前が +Z でないときの補正
    [SerializeField] Vector3 center = new Vector3(0f, 4.4f, 6f);          // 飛ぶ道の中心
    [SerializeField] Vector3 radius = new Vector3(24f, 1.3f, 11f);
    [SerializeField] Vector4 area = new Vector4(-14f, 14f, 5f, 8f);       // うろつく範囲／降りる範囲
    [SerializeField] Vector2 emergeAt = new Vector2(13.5f, 4.2f);
    [SerializeField] float flySpeed = 7f;
    [SerializeField] bool cracks, startsWalking, shedSand, stayPut; // shedSand：現れるとき体から砂が舞い落ちる／stayPut：歩き回らない

    enum S { Wait, Intro, Ascend, Fly, Approach, Landing, Rest, Idle, Walk }
    S state = S.Wait; float stateT, waitT, riseOff, bank, pitch, yaw, pathDist, scale = 1f, modelH = 5f, footY;
    Transform player, model; Animator anim; PlayableGraph graph; AnimationMixerPlayable mixer;
    readonly List<AnimationClip> clips = new List<AnimationClip>(); readonly List<float> weights = new List<float>(); readonly List<float> targets = new List<float>(); float fadeSpeed = 2f;
    readonly Dictionary<AnimationClip, int> slot = new Dictionary<AnimationClip, int>();
    Vector3 pos, goal, start, land, ascendFrom; float landYaw, walkSpeed = 1.6f, wanderCool; CrackFx crackFx;
    Vector3[] tab; float[] cum; float total;
    readonly System.Random rng = new System.Random(3);
    // 迷路（大迷宮）
    bool inMaze; LabData maze; float mazeT; readonly List<Vector3> path = new List<Vector3>();
    public void InitLab(LabData d, float tile, GameObject prefab, Material[] m, AnimationClip idle, AnimationClip move, float size)
    {
        modelPrefab = prefab; mats = m; idleClip = idle; moveClip = move; mode = CreatureMode.Ground; targetSize = size; sizeByHeight = true; startsWalking = true;
        inMaze = true; maze = d; mazeT = tile; walkSpeed = 1.1f;
    }

    void Start()
    {
        if (Application.absoluteURL.Contains("nogolem")) { Destroy(gameObject); return; } // 確認用
        var p = FindFirstObjectByType<PlayerController>(); if (p != null) player = p.transform;
        model = Instantiate(modelPrefab, transform).transform; model.localPosition = Vector3.zero; model.localRotation = Quaternion.Euler(0, yawOffset, 0);
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            r.updateWhenOffscreen = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true;
            var ms = r.sharedMaterials; var nm = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++) nm[i] = PickMat(ms[i] != null ? ms[i].name : "", r.name);
            r.sharedMaterials = nm;
        }
        // 大きさをそろえる（バインドポーズの外形で測る）
        var b = new Bounds(model.position, Vector3.zero); bool first = true;
        foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        float dim = sizeByHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        scale = dim > 0.001f ? targetSize / dim : 1f;
        model.localScale = Vector3.one * scale;
        Debug.Log("CREATURE size " + name + " bounds=" + b.size + " dim=" + dim + " scale=" + scale + " mode=" + mode);
        if (Application.absoluteURL.Contains("golemview")) { CameraFollow.DistAdd = Mathf.Max(7f, targetSize * 1.1f); CameraFollow.HeightAdd = Mathf.Max(5f, targetSize * 0.55f); CameraFollow.LookAdd = Mathf.Max(2f, targetSize * 0.3f); } // 確認用：全身が見えるよう引く
        footY = -(b.min.y - model.position.y) * scale; modelH = b.size.y * scale;
        if (mode == CreatureMode.Ground || mode == CreatureMode.EmergeFly) model.localPosition = new Vector3(0, footY, 0);
        SetupAnimation();
        if (mode == CreatureMode.FlyCircuit || mode == CreatureMode.EmergeFly) BuildTable();
        Hide();
        if (inMaze)
        {   // 入口から遠い床のタイルに置く
            var floors = new List<Vector2Int>();
            for (int y = 0; y < maze.h; y++) for (int x = 0; x < maze.w; x++)
                if (maze.IsFloor(x, y) && Mathf.Abs(x - maze.start.x) + Mathf.Abs(y - maze.start.y) >= 12) floors.Add(new Vector2Int(x, y));
            if (floors.Count == 0) { Destroy(gameObject); return; }
            var t = floors[rng.Next(floors.Count)]; pos = new Vector3((t.x + 0.5f) * mazeT, 0f, (t.y + 0.5f) * mazeT); yaw = 90f; state = S.Idle; PlayLoop(idleClip, 0.1f); Show(); Place(); return;
        }
        if (mode == CreatureMode.Ground && startsWalking) { pos = new Vector3((area.x + area.y) * 0.5f, 0f, (area.z + area.w) * 0.5f); state = S.Idle; PlayLoop(idleClip, 0.1f); Show(); Place(); }
    }

    Material PickMat(string slotName, string rendererName)
    {
        if (mats == null || mats.Length == 0) return null;
        if (mats.Length > 1 && (slotName.ToLower().Contains("axe") || rendererName.ToLower().Contains("axe"))) return mats[1];
        return mats[0];
    }

    // ---- アニメーション（複数のクリップを混ぜて切り替える） ----
    void SetupAnimation()
    {
        anim = model.GetComponent<Animator>(); if (anim == null) anim = model.gameObject.AddComponent<Animator>();
        anim.runtimeAnimatorController = null; anim.applyRootMotion = false; anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var c in new[] { idleClip, moveClip, fastClip, takeOffClip, landClip }) if (c != null && !slot.ContainsKey(c)) { slot[c] = clips.Count; clips.Add(c); weights.Add(0f); targets.Add(0f); }
        graph = PlayableGraph.Create("Creature"); graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        var output = AnimationPlayableOutput.Create(graph, "Anim", anim);
        mixer = AnimationMixerPlayable.Create(graph, Mathf.Max(1, clips.Count));
        for (int i = 0; i < clips.Count; i++) { var cp = AnimationClipPlayable.Create(graph, clips[i]); graph.Connect(cp, 0, mixer, i); mixer.SetInputWeight(i, 0f); }
        output.SetSourcePlayable(mixer); graph.Play();
    }
    void OnDestroy() { if (graph.IsValid()) graph.Destroy(); }

    void PlayLoop(AnimationClip c, float fade) { Play(c, fade, true); }
    void Play(AnimationClip c, float fade, bool restart)
    {
        if (c == null || !slot.TryGetValue(c, out int s)) return;
        fadeSpeed = 1f / Mathf.Max(0.05f, fade);
        for (int i = 0; i < targets.Count; i++) targets[i] = i == s ? 1f : 0f;
        if (restart) mixer.GetInput(s).SetTime(0);
    }
    void TickAnimation(float dt, float speedMul = 1f)
    {
        if (!graph.IsValid()) return;
        for (int i = 0; i < clips.Count; i++)
        {
            weights[i] = Mathf.MoveTowards(weights[i], targets[i], dt * fadeSpeed); mixer.SetInputWeight(i, weights[i]);
            var pl = mixer.GetInput(i); double t = pl.GetTime() + 0; // 速度は 1 のまま進む。ループするクリップは巻き戻す
            bool oneShot = clips[i] == takeOffClip || clips[i] == landClip;
            if (!oneShot && t > clips[i].length) pl.SetTime(t - clips[i].length);
            pl.SetSpeed(speedMul);
        }
    }
    void Hide() { foreach (var r in model.GetComponentsInChildren<Renderer>()) r.enabled = false; }
    void Show() { foreach (var r in model.GetComponentsInChildren<Renderer>()) r.enabled = true; }

    // ---- 飛ぶ道 ----
    Vector3 Curve(float a) { float y = center.y + Mathf.Sin(a * 3f) * radius.y + Mathf.Sin(a * 7f + 1f) * radius.y * 0.35f; return new Vector3(center.x + Mathf.Cos(a) * radius.x, y, center.z + Mathf.Sin(a) * radius.z); }
    void BuildTable()
    {
        const int M = 1440; tab = new Vector3[M + 1]; cum = new float[M + 1];
        for (int i = 0; i <= M; i++) { tab[i] = Curve(i * Mathf.PI * 2f / M); if (i > 0) cum[i] = cum[i - 1] + Vector3.Distance(tab[i], tab[i - 1]); }
        total = cum[M];
    }
    Vector3 PathAt(float s)
    {
        s = Mathf.Repeat(s, total); int lo = 0, hi = cum.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] <= s) lo = mid; else hi = mid; }
        return Vector3.Lerp(tab[lo], tab[hi], Mathf.InverseLerp(cum[lo], cum[hi], s));
    }

    float logT;
    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f); stateT += dt;
        logT += dt; if (logT > 5f && state != S.Wait) { logT = 0f; var vp = Camera.main != null ? Camera.main.WorldToViewportPoint(transform.position) : Vector3.zero; Debug.Log("CREATURE " + name + " state=" + state + " pos=" + transform.position + " viewport=" + vp + " scale=" + model.localScale.x); }
        switch (state)
        {
            case S.Wait:
                if (player == null || RegionTransition.Busy) return;
                waitT += dt; if (waitT > 1.8f) Begin();
                return;
            case S.Intro: UpdateIntro(dt); break;
            case S.Ascend: UpdateAscend(dt); break;
            case S.Fly: UpdateFly(dt); break;
            case S.Approach: UpdateApproach(dt); break;
            case S.Landing: case S.Rest: UpdateRest(dt); break;
            case S.Idle: case S.Walk: UpdateWalk(dt); break;
        }
        TickAnimation(dt);
    }

    void Begin()
    {
        float px = player.position.x;
        Show(); stateT = 0f;
        switch (mode)
        {
            case CreatureMode.FlyCircuit:
                pathDist = Random.value * total; state = S.Fly; PlayLoop(moveClip, 0.3f); Debug.Log("CREATURE fly"); break;
            case CreatureMode.EmergeFly:
                pos = new Vector3(emergeAt.x, 0f, emergeAt.y); yaw = -100f; riseOff = modelH; state = S.Intro; PlayLoop(idleClip, 0.2f); Debug.Log("CREATURE emerge"); break;
            case CreatureMode.FlyLand:
            {
                float x = Mathf.Clamp(px + (px > 0f ? -3f : 3f), area.x, area.y), z = Mathf.Lerp(area.z, area.w, 0.5f);
                land = new Vector3(x, Meadow.Height(x, z), z); landYaw = 180f + Random.Range(-25f, 25f);
                float side = px > 0f ? -1f : 1f; start = new Vector3(land.x + side * 30f, 11f, land.z + 24f);
                state = S.Approach; PlayLoop(moveClip, 0.3f); Debug.Log("CREATURE approach"); break;
            }
            case CreatureMode.Ground:
            {
                float x = Mathf.Clamp(px + (px > 0f ? -4f : 4f), area.x, area.y), z = Mathf.Lerp(area.z, area.w, 0.6f);
                pos = new Vector3(x, 0f, z); yaw = 180f; riseOff = modelH; state = S.Intro;
                if (cracks) crackFx = CrackFx.Create(pos, Mathf.Max(5f, targetSize * 0.8f));
                PlayLoop(idleClip, 0.2f); Debug.Log("CREATURE intro"); break;
            }
        }
        Place();
    }

    void Place()
    {
        Vector3 gp = pos;
        if (state == S.Intro || state == S.Idle || state == S.Walk || state == S.Rest || state == S.Landing)
            transform.position = new Vector3(gp.x, Meadow.Height(gp.x, gp.z) - riseOff, gp.z);
        transform.rotation = Quaternion.Euler(pitch, yaw, bank);
    }

    void UpdateIntro(float dt)
    {
        float dur = mode == CreatureMode.EmergeFly ? 4.5f : 5f, lead = cracks ? 2.6f : 0f;
        float t = stateT - lead;
        if (cracks && stateT < lead) { crackFx.Grow(Mathf.Clamp01(stateT / lead)); riseOff = modelH; CameraFollow.Kick(0.03f + 0.05f * stateT / lead); transform.position = new Vector3(pos.x, Meadow.Height(pos.x, pos.z) - modelH, pos.z); return; }
        float k = Mathf.Clamp01(t / dur);
        riseOff = modelH * Mathf.Pow(1f - k, 1.7f);
        if (Random.value < dt * 12f) FluffFx.Burst(new Vector3(pos.x + Random.Range(-3f, 3f), Meadow.Height(pos.x, pos.z), pos.z + Random.Range(-2f, 2f)), 2, 2.8f, 1.8f);
        CameraFollow.Kick(0.06f * (1f - k) + 0.01f);
        if (shedSand) Shed(1f, modelH - riseOff);
        Place();
        if (k >= 1f)
        {
            riseOff = 0f; CameraFollow.Kick(0.3f); FluffFx.Burst(new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), 12, 3.5f, 3.4f); if (crackFx != null) crackFx.Fade();
            if (mode == CreatureMode.EmergeFly) { state = S.Ascend; stateT = 0f; ascendFrom = pos; pathDist = Random.value * total; Play(takeOffClip != null ? takeOffClip : moveClip, 0.3f, true); Debug.Log("CREATURE ascend"); }
            else { state = S.Idle; stateT = 0f; wanderCool = 1f; PlayLoop(idleClip, 0.3f); Debug.Log("CREATURE idle"); }
        }
    }

    void UpdateAscend(float dt)
    {
        float k = Mathf.SmoothStep(0f, 1f, stateT / 6f); pathDist += dt * flySpeed * k;
        Vector3 target = PathAt(pathDist);
        Vector3 p = Vector3.Lerp(new Vector3(ascendFrom.x, Meadow.Height(ascendFrom.x, ascendFrom.z) + footY * 0f, ascendFrom.z), target, k);
        Face(PathAt(pathDist + 4f) - PathAt(pathDist), p, k);
        transform.position = p;
        if (stateT > 2.2f && targets.Count > 0 && moveClip != null) Play(moveClip, 1.2f, false);
        if (k >= 1f) { state = S.Fly; stateT = 0f; Debug.Log("CREATURE fly"); }
    }

    void Face(Vector3 dir, Vector3 p, float blend)
    {
        float wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float prev = yaw; yaw = Mathf.LerpAngle(yaw, wantYaw, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
        bank = Mathf.Lerp(bank, Mathf.Clamp(Mathf.DeltaAngle(prev, yaw) * -10f, -25f, 25f), 0.1f);
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(-Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg * 1.5f, -25f, 25f), 0.08f);
        transform.rotation = Quaternion.Euler(pitch, yaw, bank);
    }

    void UpdateFly(float dt)
    {
        pathDist += dt * flySpeed; Vector3 p = PathAt(pathDist);
        Face(PathAt(pathDist + 4f) - p, p, 1f); transform.position = p;
        // ときどき羽ばたきをやめて滑空する
        if (fastClip != null && moveClip != null)
        {
            bool glide = Mathf.Sin(stateT * 0.35f) > 0.55f; Play(glide ? fastClip : moveClip, 1.2f, false);
        }
    }

    // 空から円を描くように降りる（大溪谷）
    Vector3 ApproachPos(float u)
    {
        float e = Mathf.SmoothStep(0f, 1f, u * 0.9f + 0.1f * u * u); Vector3 p = Vector3.Lerp(start, land, e);
        float turns = u * 1.25f * Mathf.PI * 2f, r = (1f - u) * (1f - u) * 8f;
        p += new Vector3(Mathf.Cos(turns) - 1f, 0f, Mathf.Sin(turns)) * r;
        p.y = land.y + Mathf.Pow(1f - u, 1.6f) * (start.y - land.y) + Mathf.Sin(u * 9f) * 0.5f * (1f - u);
        return p;
    }
    void UpdateApproach(float dt)
    {
        const float T = 13f; float u = Mathf.Clamp01(stateT / T);
        Vector3 p = ApproachPos(u), q = ApproachPos(Mathf.Min(1f, u + 0.02f)); Vector3 d = q - p;
        float landing = Mathf.SmoothStep(0f, 1f, (u - 0.8f) / 0.2f);
        if (u < 0.97f) Face(Vector3.Lerp(d, new Vector3(Mathf.Sin(landYaw * Mathf.Deg2Rad), -0.1f, Mathf.Cos(landYaw * Mathf.Deg2Rad)), landing), p, 1f);
        transform.position = p;
        if (u > 0.78f && landClip != null && targets[slot[landClip]] < 0.5f) Play(landClip, 0.5f, true);
        if (landing > 0.4f && Random.value < dt * 16f) FluffFx.Burst(new Vector3(p.x, land.y, p.z), 2, 2.8f, 3f);
        if (u >= 1f) { state = S.Landing; stateT = 0f; pos = land; yaw = landYaw; bank = 0f; pitch = 0f; CameraFollow.Kick(0.25f); FluffFx.Burst(land, 16, 3.2f, 3.6f); Debug.Log("CREATURE land"); Place(); }
    }
    void UpdateRest(float dt)
    {
        if (state == S.Landing && stateT > 2.5f) { state = S.Rest; stateT = 0f; PlayLoop(idleClip, 1f); }
        Place();
    }

    // ---- 地上をうろつく ----
    bool Inside(float x, float z) => false;
    // 体の出ている部分（地面から h[m]）の表面から、砂のつぶが落ちる。rate は 0〜1 の勢い
    void Shed(float rate, float h)
    {
        if (h <= 0.3f) return;
        float n = rate * 90f * Time.deltaTime; int c = Mathf.FloorToInt(n) + (Random.value < n - Mathf.Floor(n) ? 1 : 0);
        float g = Meadow.Height(pos.x, pos.z), r = targetSize * 0.2f;
        for (int i = 0; i < c; i++)
        {
            float a = Random.value * 6.283f, y = g + Random.Range(0.3f, 1f) * h;
            FluffFx.Fall(new Vector3(pos.x + Mathf.Cos(a) * r * Random.Range(0.4f, 1f), y, pos.z + Mathf.Sin(a) * r * Random.Range(0.4f, 1f)), 1, 0.8f);
        }
    }
    static readonly Collider[] hits = new Collider[16];
    // 置物（Obstacle などの当たり判定）に足元が触れるか。プレイヤーと Trigger は無視
    bool Blocked(Vector3 p)
    {
        float r = Mathf.Clamp(targetSize * 0.18f, 0.5f, 1.1f);
        int n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * 0.5f, p + Vector3.up * 1.8f, r, hits, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = hits[i];
            if (c == null || c.transform.IsChildOf(transform)) continue;
            if (player != null && c.transform.IsChildOf(player)) continue;
            if (c.GetComponent<CharacterController>() != null) continue;
            return true;
        }
        return false;
    }
    void UpdateWalk(float dt)
    {
        if (inMaze) { WalkMaze(dt); return; }
        if (stayPut) { if (shedSand && stateT < 5f) Shed(1f - stateT / 5f, modelH); Place(); return; }
        Vector3 to = goal - pos; to.y = 0f; float dist = to.magnitude;
        if (state == S.Walk && dist < 0.8f) { state = S.Idle; stateT = 0f; wanderCool = Random.Range(2f, 4f); PlayLoop(idleClip, 0.5f); }
        if (state == S.Idle && stateT > wanderCool) { PickGoal(); state = S.Walk; stateT = 0f; PlayLoop(moveClip != null ? moveClip : idleClip, 0.4f); }
        if (state == S.Walk)
        {
            Vector3 dir = to.normalized;
            if (player != null) { Vector3 away = pos - player.position; away.y = 0f; float lim = targetSize * 0.9f; if (away.magnitude < lim) dir += away.normalized * (lim - away.magnitude) * 0.25f; }
            float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; yaw = Mathf.MoveTowardsAngle(yaw, want, 28f * dt);
            Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            float v = walkSpeed * Mathf.Clamp01(1.4f - Mathf.Abs(Mathf.DeltaAngle(yaw, want)) / 60f);
            Vector3 np = pos + f * v * dt;
            if (Blocked(np)) { state = S.Idle; stateT = 0f; wanderCool = 0.3f; PlayLoop(idleClip, 0.3f); goal = pos; yaw += Random.Range(40f, 120f) * (Random.value < 0.5f ? -1f : 1f); } // 置物に当たったら止まって向きを変える
            else pos = np;
            pos = new Vector3(Mathf.Clamp(pos.x, area.x, area.y), 0f, Mathf.Clamp(pos.z, area.z, area.w));
        }
        Place();
    }
    void PickGoal()
    {
        for (int i = 0; i < 24; i++)
        {
            float lo = area.x, hi = area.y;
            if (player != null) { lo = Mathf.Max(area.x, player.position.x - 9f); hi = Mathf.Min(area.y, player.position.x + 9f); if (hi < lo + 2f) { lo = area.x; hi = area.y; } }
            float x = Mathf.Lerp(lo, hi, (float)rng.NextDouble()), z = Mathf.Lerp(area.z, area.w, (float)rng.NextDouble());
            if ((new Vector2(x, z) - new Vector2(pos.x, pos.z)).magnitude < 4f) continue;
            if (player != null && new Vector2(x - player.position.x, z - player.position.z).magnitude < 5f) continue;
            goal = new Vector3(x, 0f, z); return;
        }
        goal = pos;
    }

    // ---- 迷路：通路の中心を、行き先のタイルへ向かって歩く ----
    void WalkMaze(float dt)
    {
        if (path.Count == 0)
        {
            if (state == S.Walk) { state = S.Idle; stateT = 0f; wanderCool = Random.Range(1f, 3f); PlayLoop(idleClip, 0.5f); }
            if (stateT > wanderCool) { MazePath(); if (path.Count > 0) { state = S.Walk; stateT = 0f; PlayLoop(moveClip != null ? moveClip : idleClip, 0.4f); } else stateT = 0f; }
            Place(); return;
        }
        Vector3 to = path[0] - pos; to.y = 0f;
        if (to.magnitude < 0.5f) { path.RemoveAt(0); return; }
        float want = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg; yaw = Mathf.MoveTowardsAngle(yaw, want, 80f * dt);
        Vector3 f = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        pos += f * walkSpeed * dt * Mathf.Clamp01(1.4f - Mathf.Abs(Mathf.DeltaAngle(yaw, want)) / 60f);
        Place();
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
}
