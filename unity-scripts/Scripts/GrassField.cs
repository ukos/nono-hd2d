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

// 全面の芝。三角形1枚の葉を起動時に生成する（画像も透過も使わず、ビルド容量も増えない）。
// 画面外の分を描かないように、区画ごとのメッシュに分ける。
public class GrassField : MonoBehaviour
{
    [SerializeField] Material material; // NONO/Grass
    [SerializeField] Vector2 xRange = new Vector2(-26f, 26f);
    [SerializeField] float zMin = -10f;
    [SerializeField] float spacing = 0.21f;
    [SerializeField] int bladesPerTuft = 8;
    [SerializeField] float chunkWidth = 6.5f;

    void Awake()
    {
        var rng = new System.Random(3);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        for (float x0 = xRange.x; x0 < xRange.y; x0 += chunkWidth)
        {
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            for (float x = x0; x < Mathf.Min(x0 + chunkWidth, xRange.y); x += spacing)
                for (float z = zMin; z < 2.4f; z += spacing)
                {
                    var tuft = new Vector3(x + Next(-0.12f, 0.12f), 0f, z + Next(-0.12f, 0.12f));
                    float margin = Shore.GrassEdge(tuft.x) - tuft.z; // 砂地との境目までの距離
                    if (margin < Next(-0.15f, 0.2f)) continue;
                    // ゆるいまだら模様（背丈と色味）
                    float patch = Mathf.PerlinNoise(tuft.x * 0.35f + 40f, tuft.z * 0.35f + 40f);
                    float height = Mathf.Lerp(0.11f, 0.18f, patch) * Mathf.Clamp(0.5f + margin, 0.5f, 1f);
                    Color root = Color.Lerp(new Color(0.27f, 0.44f, 0.13f), new Color(0.34f, 0.50f, 0.14f), patch).linear;
                    Color tip = Color.Lerp(new Color(0.40f, 0.66f, 0.20f), new Color(0.55f, 0.76f, 0.24f), Next(0f, 1f)).linear;
                    root.a = 0f; // アルファは風で揺れる量
                    tip.a = 1f;
                    for (int b = 0; b < bladesPerTuft; b++)
                    {
                        float yaw = Next(0f, Mathf.PI * 2f);
                        var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * Next(0.02f, 0.032f);
                        var foot = tuft + new Vector3(Next(-0.11f, 0.11f), 0f, Next(-0.11f, 0.11f));
                        var top = foot + new Vector3(Next(-0.09f, 0.09f), height * Next(0.75f, 1.2f), Next(-0.09f, 0.09f));
                        int n = vertices.Count;
                        vertices.Add(foot - side); vertices.Add(top); vertices.Add(foot + side);
                        colors.Add(root); colors.Add(tip); colors.Add(root);
                        triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                    }
                }
            if (vertices.Count == 0) continue;

            var mesh = new Mesh { name = "GrassChunk", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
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
