using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 草むら：はじまりの野と同じ草（NONO/Grass、三角形の葉を起動時に生成）を、円形の区画だけに生やす（池ぐらいの広さ）。
// patches は (x, z, 半径)。縁へ向かって、まばらになり背も低くなる。
public class GrassPatches : MonoBehaviour
{
    [SerializeField] Material material;
    [SerializeField] Vector3[] patches;
    [SerializeField] float spacing = 0.22f;
    [SerializeField] int bladesPerTuft = 18;
    Transform walker;
    static readonly int WalkerId = Shader.PropertyToID("_GrassWalker");

    // 起伏の強さなどは RegionArrival が Awake で決めるので、草の生成は Start（全部の Awake のあと）で行う
    void Start() { var p = FindFirstObjectByType<PlayerController>(); if (p != null) walker = p.transform; Generate(); }
    void Update() { if (walker != null) Shader.SetGlobalVector(WalkerId, walker.position); }

    void Generate()
    {
        if (patches == null) return;
        var rng = new System.Random(11);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        for (int pi = 0; pi < patches.Length; pi++)
        {
            var c = patches[pi]; float R = c.z;
            var vertices = new List<Vector3>(); var colors = new List<Color32>(); var normals = new List<Vector3>(); var triangles = new List<int>();
            for (float x = c.x - R; x < c.x + R; x += spacing)
                for (float z = c.y - R; z < c.y + R; z += spacing)
                {
                    // 円の縁をゆるくゆがめる
                    float ang = Mathf.Atan2(z - c.y, x - c.x), rr = R * (0.88f + 0.14f * Mathf.Sin(ang * 3f + pi) + 0.06f * Mathf.Sin(ang * 7f));
                    float d = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y)); if (d > rr) continue;
                    float edge = 1f - d / rr; // 中心 1 → 縁 0
                    if (edge < Next(0f, 0.28f)) continue;
                    var tuft = new Vector3(x + Next(-0.12f, 0.12f), 0f, z + Next(-0.12f, 0.12f));
                    var normal = Meadow.Normal(tuft.x, tuft.z);
                    float patch = Mathf.PerlinNoise(tuft.x * 0.35f + 40f, tuft.z * 0.35f + 40f);
                    float height = Mathf.Lerp(0.22f, 0.36f, patch) * Mathf.Lerp(0.5f, 1f, edge);
                    Color root = Color.Lerp(new Color(0.27f, 0.44f, 0.13f), new Color(0.34f, 0.50f, 0.14f), patch);
                    Color tip = Color.Lerp(new Color(0.40f, 0.66f, 0.20f), new Color(0.55f, 0.76f, 0.24f), Next(0f, 1f));
                    root.a = 0f; tip.a = 1f;
                    for (int b = 0; b < bladesPerTuft; b++)
                    {
                        float yaw = Next(0f, Mathf.PI * 2f);
                        var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * Next(0.017f, 0.028f);
                        var foot = tuft + new Vector3(Next(-0.11f, 0.11f), 0f, Next(-0.11f, 0.11f));
                        var top = foot + new Vector3(Next(-0.09f, 0.09f), height * Next(0.75f, 1.2f), Next(-0.09f, 0.09f));
                        foot.y = Meadow.Height(foot.x, foot.z); top.y += foot.y;
                        int n = vertices.Count;
                        normals.Add(normal); normals.Add(normal); normals.Add(normal);
                        vertices.Add(foot - side); vertices.Add(top); vertices.Add(foot + side);
                        colors.Add(root); colors.Add(tip); colors.Add(root);
                        triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
                    }
                }
            if (vertices.Count == 0) continue;
            var mesh = new Mesh { name = "GrassPatch", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetNormals(normals); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            var go = new GameObject("GrassPatch"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = material; mr.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
}
