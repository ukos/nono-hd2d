using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 湖岸の形。地面の組み立て・芝・水面シェーダー（LakeWater.shader の ShoreZ）で同じ式を使う。
public static class Shore
{
    // 水際の z
    public static float WaterLine(float x) =>
        3.45f + 0.2f * Mathf.Sin(x * 0.7f) + 0.12f * Mathf.Sin(x * 1.9f + 1.3f) + 0.05f * Mathf.Sin(x * 4.3f);

    // 芝が砂に変わる z
    public static float GrassEdge(float x) => 1.95f + 0.22f * Mathf.Sin(x * 1.1f + 0.4f) + 0.12f * Mathf.Sin(x * 3.1f);
}

// 草地の起伏と、土がのぞく場所。地面・芝・置物・歩行で同じ式を使う。
public static class Meadow
{
    static float Noise(float x, float z) => Mathf.PerlinNoise(x, z) - 0.5f;

    // 地面の高さ。水際の手前では 0 にならして、湖岸の形を崩さない。
    // 雪原の地形（白嶺の雪山）。RegionArrival がシーンの読み込み時に切り替える
    public static bool Snow;
    public static bool Flat; // 大迷宮：平らな床
    public static float Relief = 1f; // 起伏の強さ（地方ごと。RegionArrival が設定）

    public static float Height(float x, float z)
    {
        if (Flat) return 0f;
        if (Snow)
            return (Noise(x * 0.16f + 31.7f, z * 0.2f + 17.3f) * 0.9f + Noise(x * 0.5f + 5.1f, z * 0.55f + 9.7f) * 0.22f) * 0.9f * Relief;
        float fade = Mathf.SmoothStep(0f, 1f, (Shore.GrassEdge(x) - 0.2f - z) / 1.8f);
        if (fade <= 0f) return 0f;
        return (Noise(x * 0.19f + 107.3f, z * 0.26f + 103.1f) * 0.85f + Noise(x * 0.55f + 121f, z * 0.6f + 111f) * 0.2f) * fade;
    }

    public static Vector3 Normal(float x, float z)
    {
        const float E = 0.2f;
        return new Vector3(Height(x - E, z) - Height(x + E, z), 2f * E, Height(x, z - E) - Height(x, z + E)).normalized;
    }

    // 砂地の割合（0=手前の草地、1=湖側の砂地）。境目はうねらせる
    public static float Beach(float x, float z)
    {
        float border = 0.05f + (Mathf.PerlinNoise(x * 0.33f + 200f, 5.5f) - 0.5f) * 1.6f
                             + (Mathf.PerlinNoise(x * 1.4f + 80f, z * 1.4f + 40f) - 0.5f) * 0.6f;
        return Mathf.SmoothStep(0f, 1f, (z - border) / 0.7f);
    }

    // 土の割合（0=草、1=土）
    public static float Soil(float x, float z)
    {
        float n = Mathf.PerlinNoise(x * 0.42f + 151f, z * 0.55f + 117f) * 0.8f + Mathf.PerlinNoise(x * 1.6f + 103f, z * 1.9f + 109f) * 0.2f;
        return Mathf.SmoothStep(0f, 1f, (n - 0.58f) / 0.1f);
    }
}

// 全面の芝。三角形1枚の葉を起動時に生成する（画像も透過も使わず、ビルド容量も増えない）。
// 画面外の分を描かないように、区画ごとのメッシュに分ける。nono の足元の草は少し倒す。
public class GrassField : MonoBehaviour
{
    [SerializeField] Material material; // NONO/Grass
    [SerializeField] Vector2 xRange = new Vector2(-26f, 26f);
    [SerializeField] float zMin = -10f;
    [SerializeField] float spacing = 0.21f;
    [SerializeField] int bladesPerTuft = 20;
    [SerializeField] Transform walker; // 足元の草を倒す対象
    [SerializeField] float chunkWidth = 6.5f;

    static readonly int WalkerId = Shader.PropertyToID("_GrassWalker");

    void Update()
    {
        if (walker != null) Shader.SetGlobalVector(WalkerId, walker.position);
    }

    void Awake()
    {
        var rng = new System.Random(3);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        // 株の位置（x, 大きさ, z）。湖側の砂地に散らし、手前との境目にも少し混ぜる
        var clumps = new List<Vector3>();
        for (float x = xRange.x; x < xRange.y; x += Next(0.5f, 1.5f))
        {
            float z = Next(0.1f, Shore.GrassEdge(x) + 0.15f);
            clumps.Add(new Vector3(x, Next(0.6f, 1.2f), z));
            if (rng.NextDouble() < 0.45) clumps.Add(new Vector3(x + Next(0.2f, 0.5f), Next(0.4f, 0.7f), z + Next(-0.25f, 0.25f)));
        }

        for (float x0 = xRange.x; x0 < xRange.y; x0 += chunkWidth)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color32>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            for (float x = x0; x < Mathf.Min(x0 + chunkWidth, xRange.y); x += spacing)
                for (float z = zMin; z < 2.4f; z += spacing)
                {
                    var tuft = new Vector3(x + Next(-0.12f, 0.12f), 0f, z + Next(-0.12f, 0.12f));
                    float margin = Shore.GrassEdge(tuft.x) - tuft.z; // 砂地との境目までの距離
                    if (margin < Next(-0.15f, 0.2f)) continue;
                    if (Meadow.Soil(tuft.x, tuft.z) > Next(0.15f, 0.75f)) continue; // 土がのぞく所
                    if (Meadow.Beach(tuft.x, tuft.z) > Next(0.02f, 0.6f)) continue; // 砂地
                    var normal = Meadow.Normal(tuft.x, tuft.z);
                    // ゆるいまだら模様（背丈と色味）
                    float patch = Mathf.PerlinNoise(tuft.x * 0.35f + 40f, tuft.z * 0.35f + 40f);
                    float height = Mathf.Lerp(0.22f, 0.36f, patch) * Mathf.Clamp(0.5f + margin, 0.5f, 1f);
                    Color root = Color.Lerp(new Color(0.27f, 0.44f, 0.13f), new Color(0.34f, 0.50f, 0.14f), patch);
                    Color tip = Color.Lerp(new Color(0.40f, 0.66f, 0.20f), new Color(0.55f, 0.76f, 0.24f), Next(0f, 1f));
                    root.a = 0f; // アルファは風で揺れる量
                    tip.a = 1f;
                    for (int b = 0; b < bladesPerTuft; b++)
                    {
                        float yaw = Next(0f, Mathf.PI * 2f);
                        var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * Next(0.017f, 0.028f);
                        var foot = tuft + new Vector3(Next(-0.11f, 0.11f), 0f, Next(-0.11f, 0.11f));
                        var top = foot + new Vector3(Next(-0.09f, 0.09f), height * Next(0.75f, 1.2f), Next(-0.09f, 0.09f));
                        foot.y = Meadow.Height(foot.x, foot.z);
                        top.y += foot.y;
                        int n = vertices.Count;
                        normals.Add(normal); normals.Add(normal); normals.Add(normal);
                        vertices.Add(foot - side); vertices.Add(top); vertices.Add(foot + side);
                        colors.Add(root); colors.Add(tip); colors.Add(root);
                        triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                    }
                }
            // 砂地の草の株：背の高い葉が根元から放射状に開く
            foreach (var clump in clumps)
            {
                if (clump.x < x0 || clump.x >= x0 + chunkWidth) continue;
                var normal = Meadow.Normal(clump.x, clump.z);
                float height = Next(0.45f, 0.72f) * clump.y;
                Color root = new Color(0.22f, 0.32f, 0.11f);
                Color tip = Color.Lerp(new Color(0.42f, 0.60f, 0.18f), new Color(0.66f, 0.66f, 0.26f), Next(0f, 1f));
                root.a = 0f;
                tip.a = 0.8f;
                for (int b = 0; b < 150; b++)
                {
                    float angle = Next(0f, Mathf.PI * 2f), r = Next(0f, 1f);
                    var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    var side = new Vector3(-outward.z, 0f, outward.x) * Next(0.016f, 0.028f);
                    var foot = new Vector3(clump.x, 0f, clump.z) + outward * (r * 0.2f * clump.y);
                    foot.y = Meadow.Height(foot.x, foot.z);
                    var top = foot + outward * (r * Next(0.14f, 0.36f)) + Vector3.up * (height * Next(0.6f, 1.15f) * (1f - 0.35f * r));
                    int n = vertices.Count;
                    vertices.Add(foot - side); vertices.Add(top); vertices.Add(foot + side);
                    colors.Add(root); colors.Add(tip); colors.Add(root);
                    normals.Add(normal); normals.Add(normal); normals.Add(normal);
                    triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                }
            }
            if (vertices.Count == 0) continue;

            var mesh = new Mesh { name = "GrassChunk", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);

            var go = new GameObject("GrassChunk");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
