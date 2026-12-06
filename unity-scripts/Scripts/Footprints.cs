using System.Collections.Generic;
using UnityEngine;

// プレイヤーの足跡。歩いた距離ごとに左右交互に地面へ貼り、時間がたつと薄れて消える。
// 画像は起動時に計算で作る（ビルド容量は増えない）。雪と砂で色と寿命を変える。
public class Footprints : MonoBehaviour
{
    [SerializeField] Material material;   // NONO/Decal
    [SerializeField] Color color = new Color(0.30f, 0.38f, 0.66f, 0.95f);
    [SerializeField] float life = 14f;    // 消えるまでの秒数
    [SerializeField] float stride = 0.42f; // 1歩の距離
    [SerializeField] bool shoreOnly;      // 水際（Shore.WaterLine）より奥の水中には付けない

    const int Pool = 44;
    struct Print { public Transform t; public Renderer r; public float born; }
    readonly List<Print> prints = new List<Print>();
    PlayerController player;
    MaterialPropertyBlock block;
    Mesh quad;
    Vector3 last;
    float walked;
    bool right, hasLast;
    int next;

    static readonly int ColorId = Shader.PropertyToID("_BaseColor");

    void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        block = new MaterialPropertyBlock();
        var tex = MakeTexture();
        var mat = new Material(material) { mainTexture = tex };
        mat.SetTexture("_BaseMap", tex);
        quad = new Mesh
        {
            vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) },
            uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) },
            triangles = new[] { 0, 2, 1, 2, 3, 1 },
        };
        quad.RecalculateBounds();
        for (int i = 0; i < Pool; i++)
        {
            var go = new GameObject("Footprint");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = quad;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            prints.Add(new Print { t = go.transform, r = mr, born = -999f });
        }
    }

    // つま先が丸く、かかとが細い足の形（縦長の2つの楕円）
    static Texture2D MakeTexture()
    {
        const int W = 32, H = 64;
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H * 2f - 1f; // -1〜1、v>0 がつま先
                float toe = 1f - Mathf.Clamp01(Mathf.Sqrt((u / 0.78f) * (u / 0.78f) + ((v - 0.30f) / 0.62f) * ((v - 0.30f) / 0.62f)));
                float heel = 1f - Mathf.Clamp01(Mathf.Sqrt((u / 0.55f) * (u / 0.55f) + ((v + 0.62f) / 0.30f) * ((v + 0.62f) / 0.30f)));
                float a = Mathf.SmoothStep(0f, 0.35f, Mathf.Max(toe, heel * 0.9f));
                px[y * W + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    void Update()
    {
        if (player == null) return;
        float now = Time.time;
        for (int i = 0; i < prints.Count; i++)
        {
            var p = prints[i];
            if (!p.t.gameObject.activeSelf) continue;
            float age = (now - p.born) / life;
            if (age >= 1f) { p.t.gameObject.SetActive(false); continue; }
            var c = color;
            c.a *= Mathf.Pow(1f - age, 1.3f); // 最初は濃く、だんだん薄れる
            block.SetColor(ColorId, c);
            p.r.SetPropertyBlock(block);
        }

        var pos = player.transform.position;
        if (!hasLast) { last = pos; hasLast = true; return; }
        var step = new Vector3(pos.x - last.x, 0f, pos.z - last.z);
        float d = step.magnitude;
        if (d < 0.001f) return;
        last = pos;
        if (!player.IsMoving) return;
        walked += d;
        if (walked < stride) return;
        walked = 0f;
        right = !right;

        var heading = step / d;
        var side = Vector3.Cross(Vector3.up, heading) * (right ? 0.1f : -0.1f);
        float x = pos.x + side.x, z = pos.z + side.z;
        if (shoreOnly && z > Shore.WaterLine(x) - 0.25f) return;
        var normal = Meadow.Normal(x, z);
        var rot = Quaternion.LookRotation(heading, normal) * Quaternion.Euler(90f, 0f, 0f);
        var print = prints[next];
        next = (next + 1) % prints.Count;
        print.t.SetPositionAndRotation(new Vector3(x, Meadow.Height(x, z) + 0.025f, z), rot);
        print.t.localScale = new Vector3(0.17f, 0.3f, 1f);
        prints[(next + prints.Count - 1) % prints.Count] = new Print { t = print.t, r = print.r, born = now };
        print.t.gameObject.SetActive(true);
    }
}
