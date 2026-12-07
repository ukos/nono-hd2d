using UnityEngine;

// 雪・砂の「ふかふか」演出と砂嵐。四角い板を1枚のメッシュにまとめて毎フレーム組み直す（描画は1回）。
//  Puffs：歩くと足元から粉がふわっと舞い上がって消える（雪は白、砂は黄土色）
//  Storm：画面を横切る砂の筋と大きな砂ぼこり。ときどき突風になり、霧が濃く（見通しが短く）なる
public class FluffFx : MonoBehaviour
{
    public enum Mode { Puffs, Storm }
    [SerializeField] Material material;   // NONO/Puff
    [SerializeField] Mode mode = Mode.Puffs;
    [SerializeField] Color color = Color.white;
    [SerializeField] Color hazeColor = new Color(0.85f, 0.7f, 0.45f);
    [SerializeField] Vector2 wind = new Vector2(-1f, -0.25f); // 砂嵐の流れる向き（x, z）

    const int PuffN = 260, StreakN = 120, BlobN = 26;
    int n;
    Mesh mesh; Vector3[] vert; Color[] col; Vector3[] puffPos, puffVel; float[] age, life, size;
    PlayerController player; Transform cam;
    Vector3 last; bool hasLast; float acc; int next;
    float baseFogEnd, baseFogStart; Color baseFog;
    Vector3[] seed; // 砂嵐：粒ごとの乱数（箱の中の位置）

    static FluffFx puffs;
    void Start()
    {
        if (mode == Mode.Puffs) puffs = this;
        player = FindFirstObjectByType<PlayerController>();
        if (Camera.main != null) cam = Camera.main.transform;
        n = mode == Mode.Puffs ? PuffN : StreakN + BlobN;
        vert = new Vector3[n * 4]; col = new Color[n * 4];
        var uv = new Vector2[n * 4]; var tri = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(0, 1); uv[i * 4 + 3] = new Vector2(1, 1);
            int b = i * 4, t = i * 6;
            tri[t] = b; tri[t + 1] = b + 2; tri[t + 2] = b + 1; tri[t + 3] = b + 2; tri[t + 4] = b + 3; tri[t + 5] = b + 1;
        }
        mesh = new Mesh { name = "FluffFx" }; mesh.MarkDynamic();
        mesh.vertices = vert; mesh.uv = uv; mesh.triangles = tri; mesh.colors = col;
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);
        var go = new GameObject("FluffMesh"); go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = MakeMaterial();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
        if (mode == Mode.Puffs) { puffPos = new Vector3[n]; puffVel = new Vector3[n]; age = new float[n]; life = new float[n]; size = new float[n]; for (int i = 0; i < n; i++) age[i] = 99f; }
        else
        {
            seed = new Vector3[n]; var r = new System.Random(7);
            for (int i = 0; i < n; i++) seed[i] = new Vector3((float)r.NextDouble(), (float)r.NextDouble(), (float)r.NextDouble());
            baseFog = RenderSettings.fogColor; baseFogEnd = RenderSettings.fogEndDistance; baseFogStart = RenderSettings.fogStartDistance;
        }
    }

    // やわらかい丸の画像を計算で作る（ビルド容量は増えない）
    Material MakeMaterial()
    {
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[32 * 32];
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        {
            float u = (x + 0.5f) / 16f - 1f, v = (y + 0.5f) / 16f - 1f;
            float d = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v));
            px[y * 32 + x] = new Color(1, 1, 1, d * d * (3f - 2f * d));
        }
        tex.SetPixels(px); tex.Apply();
        var m = new Material(material); m.mainTexture = tex; m.SetTexture("_BaseMap", tex);
        return m;
    }

    void OnDestroy() { if (mode == Mode.Storm) { RenderSettings.fogColor = baseFog; RenderSettings.fogEndDistance = baseFogEnd; RenderSettings.fogStartDistance = baseFogStart; } }

    void LateUpdate()
    {
        if (cam == null) { if (Camera.main != null) cam = Camera.main.transform; else return; }
        if (mode == Mode.Puffs) UpdatePuffs(); else UpdateStorm();
        mesh.vertices = vert; mesh.colors = col;
    }

    void Quad(int i, Vector3 c, Vector3 right, Vector3 up, Color k)
    {
        int b = i * 4;
        vert[b] = c - right - up; vert[b + 1] = c + right - up; vert[b + 2] = c - right + up; vert[b + 3] = c + right + up;
        col[b] = col[b + 1] = col[b + 2] = col[b + 3] = k;
    }

    void UpdatePuffs()
    {
        float dt = Time.deltaTime;
        if (player != null)
        {
            Vector3 p = player.transform.position;
            if (hasLast)
            {
                Vector3 d = p - last; d.y = 0f;
                float moved = d.magnitude;
                if (moved < 1f) // 瞬間移動（地方切り替え）は除く
                {
                    acc += moved;
                    while (acc > 0.26f) { acc -= 0.26f; Spawn(p, -d.normalized); }
                }
            }
            last = p; hasLast = true;
        }
        Vector3 r = cam.right, u = cam.up;
        for (int i = 0; i < n; i++)
        {
            age[i] += dt;
            if (age[i] >= life[i]) { Quad(i, Vector3.zero, Vector3.zero, Vector3.zero, Color.clear); continue; }
            float t = age[i] / life[i];
            puffPos[i] += puffVel[i] * dt; puffVel[i] *= 1f - 1.6f * dt; puffVel[i].y += 0.1f * dt;
            float s = size[i] * (0.5f + 0.9f * Mathf.Sqrt(t));
            Color k = color; k.a = color.a * 0.6f * (1f - t) * Mathf.Clamp01(t * 12f);
            Quad(i, puffPos[i], r * s, u * s, k);
        }
    }

    void Spawn(Vector3 foot, Vector3 back)
    {
        // 体の前（カメラ側）には出さない：足元の後ろ側、かつカメラから見て奥に出し、低く舞わせる
        Vector3 away = cam != null ? new Vector3(cam.forward.x, 0f, cam.forward.z).normalized : Vector3.forward;
        for (int k = 0; k < 2; k++)
        {
            int i = next; next = (next + 1) % n;
            age[i] = 0f; life[i] = Random.Range(0.6f, 1.0f); size[i] = Random.Range(0.14f, 0.24f);
            puffPos[i] = foot + back * 0.18f + away * 0.28f + new Vector3(Random.Range(-0.1f, 0.1f), 0.05f, Random.Range(-0.08f, 0.08f));
            puffVel[i] = back * Random.Range(0.2f, 0.6f) + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.12f, 0.35f), Random.Range(-0.2f, 0.2f));
        }
    }

    // 大きな砂けむりを一度に出す（砂のゴーレムの足音・パンチ・せり上がり）。size は粒の大きさ、speed は広がる勢い
    public static void Burst(Vector3 c, int count, float size, float speed)
    {
        if (puffs == null || puffs.mode != Mode.Puffs || puffs.n == 0) return;
        for (int k = 0; k < count; k++)
        {
            int i = puffs.next; puffs.next = (puffs.next + 1) % puffs.n;
            puffs.age[i] = 0f; puffs.life[i] = Random.Range(1.2f, 2.4f); puffs.size[i] = Random.Range(0.5f, 1f) * size;
            Vector2 o = Random.insideUnitCircle;
            puffs.puffPos[i] = c + new Vector3(o.x, 0.1f, o.y) * size * 0.6f;
            puffs.puffVel[i] = new Vector3(o.x, 0f, o.y).normalized * speed * Random.Range(0.4f, 1f) + Vector3.up * speed * Random.Range(0.15f, 0.5f);
        }
    }

    // 砂が体から舞い落ちる：下向きの初速を大きくして、空気抵抗で止まるまでに数m落ちる
    public static void Fall(Vector3 c, int count, float size)
    {
        if (puffs == null || puffs.mode != Mode.Puffs || puffs.n == 0) return;
        for (int k = 0; k < count; k++)
        {
            int i = puffs.next; puffs.next = (puffs.next + 1) % puffs.n;
            puffs.age[i] = 0f; puffs.life[i] = Random.Range(0.9f, 1.8f); puffs.size[i] = Random.Range(0.4f, 1f) * size;
            puffs.puffPos[i] = c;
            puffs.puffVel[i] = new Vector3(Random.Range(-0.8f, 0.8f), -Random.Range(5f, 12f), Random.Range(-0.8f, 0.8f));
        }
    }

    // 突風：基本の弱い風に、およそ30秒ごとの強い風が重なる
    float Gust(float t)
    {
        float cyc = Mathf.Repeat(t, 34f);
        float peak = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 20f, cyc)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(26f, 32f, cyc)));
        return 0.3f + 0.7f * peak;
    }

    void UpdateStorm()
    {
        float t = Time.time, g = Gust(t);
        Vector3 w = new Vector3(wind.x, 0f, wind.y).normalized;
        Vector3 cp = cam.position, fwd = cam.forward;
        Vector3 center = cp + new Vector3(fwd.x, 0f, fwd.z).normalized * 8f;
        const float BX = 30f, BY = 7f, BZ = 22f;
        float speed = 7f + 10f * g;
        for (int i = 0; i < StreakN; i++)
        {
            Vector3 s = seed[i];
            float lx = Mathf.Repeat(s.x * BX + w.x * speed * t * (0.7f + s.z * 0.6f), BX) - BX * 0.5f;
            float lz = Mathf.Repeat(s.z * BZ + w.z * speed * t * (0.7f + s.x * 0.6f), BZ) - BZ * 0.5f;
            Vector3 c = new Vector3(center.x + lx, 0.15f + s.y * BY, center.z + lz);
            Vector3 side = Vector3.Cross(cam.forward, w).normalized;
            float len = 0.9f + 1.3f * g, wid = 0.035f + 0.02f * s.y;
            Color k = color; k.a = (0.18f + 0.5f * g) * (0.5f + 0.5f * s.z);
            Quad(i, c, w * len, side * wid, k);
        }
        // 大きな砂ぼこり（視界を黄土色にくもらせる）
        for (int j = 0; j < BlobN; j++)
        {
            int i = StreakN + j; Vector3 s = seed[i];
            float lx = Mathf.Repeat(s.x * BX + w.x * (3f + 5f * g) * t, BX) - BX * 0.5f;
            float lz = Mathf.Repeat(s.z * BZ + w.z * (3f + 5f * g) * t, BZ) - BZ * 0.5f;
            Vector3 c = new Vector3(center.x + lx, 0.8f + s.y * 3f, center.z + lz);
            float sz = 3.2f + 3f * s.y;
            Color k = hazeColor; k.a = (0.04f + 0.13f * g) * (0.6f + 0.4f * s.x);
            Quad(i, c, cam.right * sz, cam.up * sz * 0.6f, k);
        }
        RenderSettings.fogColor = Color.Lerp(baseFog, hazeColor, 0.55f * g);
        RenderSettings.fogEndDistance = Mathf.Lerp(baseFogEnd, baseFogEnd * 0.42f, g);
        RenderSettings.fogStartDistance = Mathf.Lerp(baseFogStart, baseFogStart * 0.3f, g);
    }
}
