using System.Collections.Generic;
using UnityEngine;

// 天嶺の霊峰の空を飛ぶ東洋の龍。長い体をうねらせ、たてがみ・ひげ・角・四本の脚を持つ。
// 体は「頭の通った道を、少し遅れて追う」だけで、うねる。道は大きな楕円（画面の手前を横切り、奥へ回る）。
// 形は起動時に計算で作る。うろこの模様も計算で作る（ビルド容量は増えない）。
public class EasternDragon : MonoBehaviour
{
    [SerializeField] Material bodyMat, maneMat, hornMat, eyeMat;
    [SerializeField] Vector3 center = new Vector3(0f, 4.4f, 6f);   // 飛ぶ道の中心
    [SerializeField] Vector3 radius = new Vector3(24f, 1.3f, 11f);  // x 幅、y のうねり、z 幅

    const int N = 44; const float Spacing = 0.78f;
    readonly Transform[] seg = new Transform[N];
    readonly float[] rad = new float[N];
    Transform head, jaw; readonly List<Transform> whiskers = new List<Transform>(); readonly List<Transform> legs = new List<Transform>();
    float t0;

    void Start()
    {
        bodyMat.SetTexture("_BaseMap", ScaleTexture());
        BuildTable();
        BuildBody();
        t0 = Random.value * 20f;
        Apply(0f);
    }

    // 頭の通る道：楕円を回りながら、高さがゆるやかに上下する。距離（m）で位置を引けるよう、表にしておく
    Vector3[] tab; float[] cum; float total;
    Vector3 Curve(float a)
    {
        float y = center.y + Mathf.Sin(a * 3f) * radius.y + Mathf.Sin(a * 7f + 1f) * radius.y * 0.35f;
        return new Vector3(center.x + Mathf.Cos(a) * radius.x, y, center.z + Mathf.Sin(a) * radius.z);
    }
    void BuildTable()
    {
        const int M = 1440; tab = new Vector3[M + 1]; cum = new float[M + 1];
        for (int i = 0; i <= M; i++) { tab[i] = Curve(i * Mathf.PI * 2f / M); if (i > 0) cum[i] = cum[i - 1] + Vector3.Distance(tab[i], tab[i - 1]); }
        total = cum[M];
    }
    Vector3 PathAt(float s)
    {
        s = Mathf.Repeat(s, total);
        int lo = 0, hi = cum.Length - 1;
        while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] <= s) lo = mid; else hi = mid; }
        float f = Mathf.InverseLerp(cum[lo], cum[hi], s);
        return Vector3.Lerp(tab[lo], tab[hi], f);
    }

    void BuildBody()
    {
        for (int i = 0; i < N; i++)
        {
            float f = i / (float)(N - 1);
            // 首は細く、胴がいちばん太く、尾に向かって細くなる
            float r = i == 0 ? 0.95f : Mathf.Lerp(0.62f, 0.12f, Mathf.Pow(f, 1.4f)) * (1f + 0.5f * Mathf.Sin(Mathf.Clamp01(f * 3f) * Mathf.PI * 0.5f));
            rad[i] = r;
            var m = Golem.Lump(r, r * 0.95f, Spacing * 0.75f, 100 + i, 0.05f);
            seg[i] = Part(transform, "Seg" + i, m, bodyMat);
            // たてがみ（背のとげ）
            if (i > 0 && i < N - 4 && i % 2 == 0)
            {
                var sp = Part(seg[i], "Mane", Golem.Cone(r * 0.35f, r * 1.7f, 5), maneMat); sp.localPosition = new Vector3(0, r * 0.8f, 0); sp.localRotation = Quaternion.Euler(-25f, 0, 0);
            }
        }
        head = seg[0];
        // 頭：鼻づら・あご・角・目・ひげ・耳
        Part(head, "Snout", Golem.Lump(0.55f, 0.45f, 0.95f, 200, 0.06f), bodyMat).localPosition = new Vector3(0, -0.05f, 1.15f);
        jaw = Part(head, "Jaw", Golem.Lump(0.45f, 0.22f, 0.9f, 201, 0.05f), bodyMat); jaw.localPosition = new Vector3(0, -0.5f, 0.95f);
        Part(head, "Nose", Golem.Lump(0.5f, 0.3f, 0.35f, 202, 0.05f), bodyMat).localPosition = new Vector3(0, 0.15f, 2.0f);
        foreach (float s in new[] { -1f, 1f })
        {
            var horn = Part(head, "Horn", Golem.Cone(0.16f, 1.8f, 6), hornMat); horn.localPosition = new Vector3(s * 0.35f, 0.7f, -0.2f); horn.localRotation = Quaternion.Euler(-70f, s * 12f, s * 10f);
            Part(head, "Eye", Golem.Lump(0.14f, 0.12f, 0.1f, 203, 0.02f), eyeMat).localPosition = new Vector3(s * 0.55f, 0.35f, 0.65f);
            var ear = Part(head, "Ear", Golem.Lump(0.5f, 0.1f, 0.3f, 204, 0.05f), bodyMat); ear.localPosition = new Vector3(s * 0.8f, 0.3f, -0.4f); ear.localRotation = Quaternion.Euler(0, 0, s * 25f);
            // ひげ：細長く、ゆらゆら揺れる
            var w = Part(head, "Whisker", Golem.Lump(0.05f, 0.05f, 2.4f, 205 + (int)s, 0.05f), maneMat); w.localPosition = new Vector3(s * 0.3f, -0.05f, 2.4f); w.localRotation = Quaternion.Euler(10f, s * 18f, 0); whiskers.Add(w);
            var w2 = Part(head, "Whisker2", Golem.Lump(0.04f, 0.04f, 1.8f, 207 + (int)s, 0.05f), maneMat); w2.localPosition = new Vector3(s * 0.5f, 0.0f, 1.6f); w2.localRotation = Quaternion.Euler(-5f, s * 40f, 0); whiskers.Add(w2);
        }
        var mane = Part(head, "Mane", Golem.Cone(0.3f, 1.5f, 5), maneMat); mane.localPosition = new Vector3(0, 0.9f, -0.3f); mane.localRotation = Quaternion.Euler(-35f, 0, 0);
        // 脚：胸と腰のあたりに二対。爪つき
        foreach (int i in new[] { 8, 26 })
            foreach (float s in new[] { -1f, 1f })
            {
                var leg = Part(seg[i], "Leg", Golem.Lump(0.2f, 0.2f, 0.8f, 300 + i, 0.08f), bodyMat); leg.localPosition = new Vector3(s * rad[i] * 0.9f, -rad[i] * 0.5f, 0); leg.localRotation = Quaternion.Euler(50f, s * 25f, 0); legs.Add(leg);
                for (int c = 0; c < 3; c++) { var claw = Part(leg, "Claw", Golem.Cone(0.06f, 0.4f, 4), hornMat); claw.localPosition = new Vector3((c - 1) * 0.12f, 0, 0.8f); claw.localRotation = Quaternion.Euler(90f, 0, 0); }
            }
        // 尾の房
        var tuft = Part(seg[N - 1], "Tuft", Golem.Lump(0.35f, 0.15f, 1.2f, 400, 0.15f), maneMat); tuft.localPosition = new Vector3(0, 0, -0.9f);
    }

    Transform Part(Transform parent, string name, Mesh mesh, Material mat)
    {
        var go = new GameObject(name); go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
        return go.transform;
    }

    void Update() { Apply(Time.time + t0); }

    void Apply(float time)
    {
        float speed = 6.5f;
        float u = time * speed; // 頭が進んだ距離（m）
        for (int i = 0; i < N; i++)
        {
            float uu = u - i * Spacing;
            Vector3 p = PathAt(uu);
            // 体をうねらせる（進行方向に直角へ、尾に向かって大きく）
            Vector3 ahead = PathAt(uu + 0.9f), side = Vector3.Cross(Vector3.up, (ahead - p).normalized);
            float wob = Mathf.Sin(uu * 0.45f) * Mathf.Lerp(0.5f, 1.6f, i / (float)N);
            float wy = Mathf.Cos(uu * 0.45f) * 0.5f * Mathf.Lerp(0.3f, 1f, i / (float)N);
            p += side * wob + Vector3.up * wy;
            seg[i].position = p;
        }
        for (int i = 0; i < N; i++)
        {
            Vector3 a = i == 0 ? seg[0].position + (seg[0].position - seg[1].position) : seg[i - 1].position, b = i == N - 1 ? seg[i].position - (seg[i - 1].position - seg[i].position) : seg[i + 1].position;
            Vector3 dir = (a - b); if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
            // 体の上が空を向くように、少し体をひねる
            seg[i].rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        }
        float fl = Time.time;
        for (int i = 0; i < whiskers.Count; i++) { var w = whiskers[i]; w.localRotation = Quaternion.Euler(10f + Mathf.Sin(fl * 2.2f + i) * 14f, (i % 2 == 0 ? -1f : 1f) * (18f + Mathf.Sin(fl * 1.7f + i * 2f) * 12f), 0); }
        jaw.localRotation = Quaternion.Euler(8f + Mathf.Sin(fl * 1.3f) * 6f, 0, 0);
        for (int i = 0; i < legs.Count; i++) legs[i].localRotation = Quaternion.Euler(50f + Mathf.Sin(fl * 3f + i * 1.3f) * 18f, (i % 2 == 0 ? -1f : 1f) * 25f, 0);
    }

    // うろこの模様（つやのある緑に、金の縁）
    static Texture2D ScaleTexture()
    {
        const int Nn = 128; var px = new Color[Nn * Nn];
        for (int y = 0; y < Nn; y++) for (int x = 0; x < Nn; x++)
        {
            float row = y / 16f, rx = x / 16f + (Mathf.FloorToInt(row) % 2 == 0 ? 0f : 0.5f);
            float fx = rx - Mathf.Floor(rx) - 0.5f, fy = row - Mathf.Floor(row) - 0.35f;
            float d = Mathf.Sqrt(fx * fx + fy * fy * 1.2f);
            float edge = Mathf.SmoothStep(0.38f, 0.5f, d);
            Color body = Color.Lerp(new Color(0.10f, 0.52f, 0.40f), new Color(0.20f, 0.72f, 0.55f), Mathf.Clamp01(1f - d * 1.6f));
            Color gold = new Color(0.92f, 0.72f, 0.25f);
            px[y * Nn + x] = Color.Lerp(body, gold, edge * 0.85f);
        }
        var t = new Texture2D(Nn, Nn, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat }; t.SetPixels(px); t.Apply();
        return t;
    }
}
