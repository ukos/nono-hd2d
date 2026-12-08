using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 「湖畔・夕景」シーンをコードで組み立てる（何度実行しても同じ結果になる）。
// 配置と色は lite 版の「はじまりの野」に合わせている。
// lite は +Z が手前、Unity は -Z が手前なので、Z は符号を反転して移植した。
// メニュー：NONO > Build Lakeside Scene
// バッチモード：-executeMethod BuildLakesideScene.Run
public static class BuildLakesideScene
{
    internal const string ScenePath = "Assets/Scenes/Lakeside.unity";
    internal const string Gen = "Assets/Generated";
    internal const string Env = "Assets/Art/Env/";
    internal const string Sprites = "Assets/Art/Sprites/";

    [MenuItem("NONO/Build Lakeside Scene")]
    public static void Run()
    {
        Directory.CreateDirectory(Gen);
        Directory.CreateDirectory("Assets/Scenes");
        AddTag("ShallowWater");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SceneryModels.ConfigureImports();
        SceneryModels.ResetCount();
        SetupLighting();
        var root = new GameObject("Environment").transform;
        BuildGround(root);
        BuildWater(root);
        BackdropFile = "backdrop_lake_dawn.jpg"; // 夜明けの湖（assets-src/lake-dawn-backdrop.jpg が正本）
        BuildBackdrop(root);
        BackdropFile = "backdrop_evening.jpg";
        BuildProps(root);
        BuildForeground(root);
        BuildPebbles(root);
        BuildBounds(root);
        BuildFireflies();

        var player = BuildPlayer();
        AddRegionLabel("はじまりの野");
        AddBgm("rg_hajimari");
        Set(Object.FindFirstObjectByType<GrassField>(), "walker", p => p.objectReferenceValue = player.transform);
        BuildRival();
        BuildCamera(player.transform);
        BuildPostProcess();
        BuildUI(player.GetComponent<PlayerController>());
        RegionBuild.AddRegionParts(RegionDefs.Hajimari);
        ConfigurePipelines();

        EditorSceneManager.SaveScene(scene, ScenePath);
        RegionDefs.RegisterScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"NONO: Lakeside scene built, scenery triangles = {SceneryModels.Triangles}");
    }

    // ---------- 光と霧 ----------
    internal static void SetupLighting()
    {
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Hex(0x6b5078);
        RenderSettings.fogStartDistance = 22f;
        RenderSettings.fogEndDistance = 58f;
        // lite の半球光の代わりに3色の環境光
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex(0xa992d0);
        RenderSettings.ambientEquatorColor = Hex(0x81799c);
        RenderSettings.ambientGroundColor = Hex(0x4d6652);

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Hex(0xffb36b);
        sun.intensity = 1.55f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(14f, -11f, -5f));
        RenderSettings.sun = sun;

        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = Hex(0x7a86ff);
        fill.intensity = 0.2f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.LookRotation(new Vector3(-8f, -6f, 10f));
    }

    // ---------- 地面 ----------
    internal static void BuildGround(Transform parent)
    {
        var mat = new Material(Shader.Find("NONO/ShoreGround"));
        mat.SetTexture("_GrassMap", Tex(Env + "gtex_grass.png", true, FilterMode.Bilinear));
        mat.SetTexture("_SandMap", Tex("Assets/ThirdParty/Ground/gravelly_sand_diff_1k.jpg", true, FilterMode.Bilinear));
        mat.SetTexture("_SandNormal", LinearTex("Assets/ThirdParty/Ground/gravelly_sand_nor_gl_1k.jpg"));
        MeshObject(parent, "Ground", ShoreMesh(), Save(mat, "ShoreGround"), false, true);

        var grass = new GameObject("GrassField").AddComponent<GrassField>();
        grass.transform.SetParent(parent);
        var blades = Save(new Material(Shader.Find("NONO/Grass")), "Grass");
        Set(grass, "material", p => p.objectReferenceValue = blades);
    }

    // 草地から水の中へ下っていく一枚の地面。草地には起伏と土の部分があり、境目の線は Shore の式でうねる。
    internal static Mesh ShoreMesh()
    {
        const int Columns = 361; // x は -45〜45 を 0.25m 刻み
        const int Field = 48;    // 草地の奥行き方向の分割
        const int Rows = Field + 8;
        var vertices = new Vector3[Columns * Rows];
        var colors = new Color[Columns * Rows];
        for (int i = 0; i < Columns; i++)
        {
            float x = -45f + i * 0.25f;
            float edge = Shore.GrassEdge(x), water = Shore.WaterLine(x);
            for (int j = 0; j < Field; j++)
            {
                float z = Mathf.Lerp(-14.4f, edge - 0.35f, j / (Field - 1f));
                vertices[i * Rows + j] = new Vector3(x, Meadow.Height(x, z), z);
                float beach = Meadow.Beach(x, z);
                colors[i * Rows + j] = new Color(beach, 0f, Meadow.Soil(x, z) * (1f - beach), 1f);
            }
            // (z, 高さ, 砂の割合, 濡れ具合)。最後の行は水の色が濃くなる所まで底を延ばす
            var shore = new[]
            {
                new Vector4(edge, 0f, 1f, 0f), new Vector4(edge + 0.25f, 0f, 1f, 0f), new Vector4(water - 0.45f, 0f, 1f, 0f),
                new Vector4(water - 0.2f, -0.05f, 1f, 0.55f), new Vector4(water, -0.15f, 1f, 0.75f),
                new Vector4(water + 0.25f, -0.24f, 1f, 0.75f), new Vector4(water + 0.9f, -0.42f, 1f, 0.75f),
                new Vector4(water + 4f, -0.8f, 1f, 0.75f),
            };
            for (int k = 0; k < shore.Length; k++)
            {
                vertices[i * Rows + Field + k] = new Vector3(x, shore[k].y, shore[k].x);
                colors[i * Rows + Field + k] = new Color(shore[k].z, shore[k].w, 0f, 1f);
            }
        }
        var triangles = new List<int>();
        for (int i = 0; i < Columns - 1; i++)
            for (int j = 0; j < Rows - 1; j++)
            {
                int a = i * Rows + j, b = a + Rows;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        var mesh = new Mesh { vertices = vertices, colors = colors, triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Gen + "/ShoreGround.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    internal static void BuildWater(Transform parent)
    {
        var water = Save(new Material(Shader.Find("NONO/LakeWater")), "Water");
        // 背景の板と同じ画像を映す。泡は模様の画像を使う
        water.SetTexture("_BackTex", BackdropTexture());
        water.SetVector("_BackRect", new Vector4(BackCenterX, BackWidth, BackBottom, BackHeight));
        water.SetFloat("_BackZ", BackZ);
        water.SetVector("_BackTint", BackTint.linear);
        water.SetVector("_SunPos", new Vector4(-11f, 2.6f, BackZ, 0f));
        water.SetTexture("_FoamTex", FoamTexture());
        // 波で頂点を上下させるので細かく分割する。手前の端は地面の下に隠れる
        MeshObject(parent, "Water", WaterMesh(), water, false, false).transform.position = new Vector3(0f, -0.15f, 0f);
    }

    internal static Mesh WaterMesh()
    {
        var zs = new List<float>();
        // 奥の端は背景の板の位置まで（板は深度を書かないので、向こう側に水があると板の上に描かれる）
        for (float z = 2.5f; z < BackZ - 0.3f; z += z < 12f ? 0.3f : 0.9f) zs.Add(z);
        zs.Add(BackZ);
        const int Columns = 185; // x は -55〜55 を約 0.6m 刻み
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        for (int i = 0; i < Columns; i++)
            foreach (float z in zs)
                vertices.Add(new Vector3(Mathf.Lerp(-55f, 55f, i / (Columns - 1f)), 0f, z));
        for (int i = 0; i < Columns - 1; i++)
            for (int j = 0; j < zs.Count - 1; j++)
            {
                int a = i * zs.Count + j, b = a + zs.Count;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        var mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        string path = Gen + "/LakeWater.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ---------- 遠景 ----------
    // 対岸・山・雲は夕景に調整した写真1枚（Assets/Art/Env/backdrop_evening.jpg、横180度×縦36度）。
    // 水面シェーダーも同じ板の位置を使って映り込みを計算する。
    internal const float BackZ = 22f, BackWidth = 55f, BackHeight = 11f, BackBottom = -0.5f, BackCenterX = 6f;
    internal const float BackSpan = 130f; // 板の幅。写真より外側は左右反転して続ける
    internal static readonly Color BackTint = new Color(0.88f, 0.86f, 0.88f);

    internal static string BackdropFile = "backdrop_evening.jpg"; // 群青の海は別の写真に差し替える
    internal static Texture2D BackdropTexture() => Imported(Env + BackdropFile, TextureWrapMode.Mirror, TextureWrapMode.Clamp, 2048, true);
    internal static Texture2D FoamTexture() => Imported(Env + "foam_lace.png", TextureWrapMode.Repeat, TextureWrapMode.Repeat, 512, false);

    internal static Texture2D Imported(string path, TextureWrapMode u, TextureWrapMode v, int size, bool srgb)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = srgb;
        importer.wrapModeU = u;
        importer.wrapModeV = v;
        importer.filterMode = FilterMode.Trilinear;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 4;
        importer.maxTextureSize = size;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static void BuildBackdrop(Transform parent)
    {
        var mat = Unlit("Backdrop", BackdropTexture(), BackTint, false);
        NoFog(mat);
        float left = -BackSpan / 2f, right = BackSpan / 2f;
        float u0 = (left - BackCenterX) / BackWidth + 0.5f, u1 = (right - BackCenterX) / BackWidth + 0.5f;
        float top = BackBottom + BackHeight;
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(left, BackBottom), new Vector3(right, BackBottom), new Vector3(left, top), new Vector3(right, top) },
            uv = new[] { new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u0, 1f), new Vector2(u1, 1f) },
            triangles = new[] { 0, 2, 1, 2, 3, 1 },
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Gen + "/Backdrop.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        MeshObject(parent, "Backdrop", mesh, mat, false, false).transform.position = new Vector3(0f, 0f, BackZ);
    }

    // ---------- 置物（3D モデル）。位置と当たり判定はビルボード版と同じ ----------
    internal const string Oak = "Oak/OakBigTree01.fbx", OakMesh = "HQ_OakTree01_LOD3";
    internal const string Poplar = "Poplar/PoplarTree001.fbx";

    internal static void BuildFarTrees(Transform parent)
    {
        var rng = new System.Random(5);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        // 手前の列：針葉樹（2種を向きと大きさで変化させる）
        for (float x = -46f; x <= 46f; x += Next(2.2f, 3.0f))
        {
            bool tall = rng.NextDouble() < 0.5;
            SceneryModels.Place(parent, tall ? "Pine/Pine3.fbx" : "Pine/Pine1.fbx", "", new Vector3(x, -0.1f, Next(24.6f, 25.6f)),
                tall ? Next(3.6f, 4.8f) : Next(2.6f, 3.4f), Next(0f, 360f), shadows: false);
        }
        // 奥の列：ポプラ（立体、いちばん軽い LOD）を3列重ねて森の厚みを出す。板の木は使わない
        for (int row = 0; row < 3; row++)
            for (float x = -50f + row * 0.7f; x <= 50f; x += Next(2.4f, 3.4f))
                SceneryModels.Place(parent, Poplar, "PoplarTree001_LOD3", new Vector3(x, -0.1f, 26.4f + row * 2.2f + Next(-0.6f, 0.6f)),
                    Next(3.6f, 6.0f) + row * 0.6f, Next(0f, 360f), shadows: false);
        // 根元の下草：隙間を埋める（いちばん軽い LOD）
        for (float x = -46f; x <= 46f; x += Next(0.8f, 1.7f))
            SceneryModels.Place(parent, "Bush/Bush01.FBX", "Bush01_LOD3", new Vector3(x, Next(-0.45f, -0.1f), Next(24.2f, 25.4f)),
                Next(1.1f, 2.4f), Next(0f, 360f), byWidth: true, shadows: false);
    }

    internal static void BuildProps(Transform parent)
    {
        // (x, lite の z, 大きさ, 種類 0=オーク 1=ポプラ)
        var trees = new[]
        {
            new Vector4(-11.5f, 1.0f, 1.1f, 1), new Vector4(8.6f, 1.6f, 1.5f, 0),
            new Vector4(13.2f, -0.6f, 1.18f, 1), new Vector4(-10.8f, 3.8f, 1.0f, 0), new Vector4(11.8f, 3.6f, 1.07f, 0),
            new Vector4(-14.4f, -1.5f, 1.2f, 0), new Vector4(-9.0f, -1.6f, 1.05f, 1), new Vector4(4.5f, -2.05f, 0.95f, 1),
            new Vector4(10.8f, -1.5f, 1.05f, 0), new Vector4(-14.6f, 3.8f, 1.1f, 0), new Vector4(15.0f, 3.0f, 1.15f, 1),
        };
        var rng = new System.Random(11);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        foreach (var t in trees)
        {
            var pos = new Vector3(t.x, 0f, -t.y);
            if (t.w < 0.5f) SceneryModels.Place(parent, Oak, OakMesh, pos, 2.65f * t.z * 1.15f, Next(0f, 360f), clearBelow: 1.9f, denseLeaves: true);
            else SceneryModels.Place(parent, Poplar, "PoplarTree001_LOD2", pos, 2.65f * t.z * 1.5f, Next(0f, 360f), denseLeaves: true);
            Obstacle(parent, pos, 0.3f * t.z + 0.08f);
        }

        // 木の数を3倍に：各木のそばに、位置と大きさをずらした2本を足す（出入口・スタート地点・湖の際は避ける）
        var rng2 = new System.Random(23);
        float N2(float a, float b) => Mathf.Lerp(a, b, (float)rng2.NextDouble());
        foreach (var t in trees)
            for (int c = 0; c < 2; c++)
            {
                var pos = new Vector3(Mathf.Clamp(t.x + N2(-3.2f, 3.2f), -15f, 15.2f), 0f, Mathf.Clamp(-t.y + N2(-2.4f, 2.0f), -7.6f, 2.6f));
                if (new Vector2(pos.x, pos.z + 0.6f).magnitude < 2.6f || Mathf.Abs(pos.x) > 14.2f && Mathf.Abs(pos.z + 0.5f) < 1.8f) continue;
                float sz = t.z * N2(0.8f, 1.1f);
                if (t.w < 0.5f) SceneryModels.Place(parent, Oak, OakMesh, pos, 2.65f * sz * 1.15f, N2(0f, 360f), clearBelow: 1.9f, denseLeaves: true);
                else SceneryModels.Place(parent, Poplar, "PoplarTree001_LOD2", pos, 2.65f * sz * 1.5f, N2(0f, 360f), denseLeaves: true);
                Obstacle(parent, pos, 0.3f * sz + 0.08f);
            }

        // 大きなオーク（左右に1本ずつ）。下枝を高めに払い、岸を歩く nono が葉に隠れないようにする
        // (x, z, 高さ, 向き)
        foreach (var big in new[] { new Vector4(-5.8f, 1.2f, 5.8f, 200f), new Vector4(6.7f, 0.4f, 5.4f, 40f) })
        {
            var pos = new Vector3(big.x, 0f, big.y);
            SceneryModels.Place(parent, Oak, OakMesh, pos, big.z, big.w, clearBelow: 2.3f, denseLeaves: true);
            Obstacle(parent, pos, 0.5f);
        }

        // Asset Store の素材：Idyllic Fantasy Nature の木・茂み・草と、Rocks Stylized の石（汚し入り）
        {
            void Pk(string pack, string fbx, float x, float z, float size, float yaw, float obstacle = 0f, bool w = false, bool grime = false)
            {
                var pp = new Vector3(x, 0f, z); PackModels.Place(parent, pack, fbx, pp, size, yaw, byWidth: w, grime: grime, tint: pack == "RocksStylized" ? new Color(0.6f, 0.56f, 0.52f) : (Color?)null); // 石は白すぎないよう少し暗く
                if (obstacle > 0f) Obstacle(parent, pp, obstacle);
            }
            Pk("Idyllic", "BroadleafTree_01", -13.2f, -5.6f, 7.5f, 20f, 0.35f); Pk("Idyllic", "BroadleafTree_02", 13.4f, -6.0f, 8f, 140f, 0.35f);
            Pk("Idyllic", "BroadleafTree_01", -9.5f, -7.0f, 7.5f, 60f, 0.35f); Pk("Idyllic", "BroadleafTree_03", 6.8f, -7.2f, 6.5f, 200f, 0.35f);
            Pk("Idyllic", "Bush_01_01", -14.2f, -1.5f, 1.3f, 10f, 0.5f, true); Pk("Idyllic", "Bush_01_01", 14.4f, -3.5f, 1.4f, 80f, 0.5f, true);
            Pk("Idyllic", "Bush_01_01", -6.5f, -5.0f, 1.2f, 150f, 0.45f, true); Pk("Idyllic", "Bush_01_01", 10.5f, -5.0f, 1.3f, 30f, 0.5f, true);
            Pk("Idyllic", "Bush_02_01", 4.0f, 2.4f, 1.2f, 100f, 0.45f, true); Pk("Idyllic", "Bush_02_01", -12.0f, 2.2f, 1.4f, 220f, 0.5f, true);
            var gr = new System.Random(77);
            for (int i = 0; i < 26; i++)
            {
                float gx = (float)(gr.NextDouble() * 30.0 - 15.0), gz = (float)(gr.NextDouble() * 9.5 - 7.2);
                if (new Vector2(gx, gz + 0.6f).magnitude < 2.4f) continue;
                Pk("Idyllic", "Grass", gx, gz, 0.5f + (float)gr.NextDouble() * 0.35f, (float)gr.NextDouble() * 360f, 0f, true);
            }
            Pk("RocksStylized", "SM_Rocks_01", -12.5f, 2.0f, 2.2f, 30f, 0.8f, true, true); Pk("RocksStylized", "SM_Rocks_04", 11.8f, 1.6f, 1.8f, 120f, 0.65f, true, true);
            Pk("RocksStylized", "SM_Rocks_07", -2.5f, 2.6f, 1.4f, 250f, 0.5f, true, true); Pk("RocksStylized", "SM_Rocks_10", 8.0f, 2.7f, 1.6f, 70f, 0.55f, true, true);
            Pk("RocksStylized", "SM_Rocks_03", -8.5f, -6.2f, 1.8f, 10f, 0.65f, true, true); Pk("RocksStylized", "SM_Rocks_05", 12.0f, -7.0f, 2.4f, 190f, 0.85f, true, true);
        }

        // 岸の岩
        var rock = new Vector3(-4.3f, 0f, 1.95f);
        SceneryModels.Place(parent, "Rock/rock_07_1k.fbx", "rock_07_LOD2", rock, 1.1f, 35f, byWidth: true, centerXZ: true);
        SceneryModels.Place(parent, "Rock/rock_moss_set_02_1k.fbx", "rock_moss_set_02_rock07", rock + new Vector3(0.7f, -0.03f, -0.15f), 0.75f, 120f, byWidth: true, centerXZ: true);
        SceneryModels.Place(parent, "Rock/rock_09_1k.fbx", "rock_09_LOD2", rock + new Vector3(-0.55f, 0f, -0.35f), 0.5f, 200f, byWidth: true, centerXZ: true);
        Obstacle(parent, rock, 0.65f);
        // 脇の2個ぶん（見た目に合わせて追加）
        Obstacle(parent, rock + new Vector3(0.7f, 0f, -0.15f), 0.4f);
        Obstacle(parent, rock + new Vector3(-0.55f, 0f, -0.35f), 0.25f);
        // 小石
        foreach (var p in new[] { new Vector2(-10.4f, 2.6f), new Vector2(0.4f, 2.8f), new Vector2(6.6f, 2.45f), new Vector2(12.9f, 2.7f) })
            SceneryModels.Place(parent, "Rock/rock_09_1k.fbx", "rock_09_LOD3", new Vector3(p.x, 0f, p.y), Next(0.25f, 0.4f), Next(0f, 360f), byWidth: true, centerXZ: true);

        // 流木
        var drift = new Vector3(2.4f, 0f, 2.5f);
        var log = SceneryModels.Place(parent, "Drift/dead_tree_trunk_1k.fbx", "dead_tree_trunk", drift, 1.45f, 0f, byWidth: true, centerXZ: true, simplify: 0.09f);
        // 長い向きを x（岸に沿う向き）にそろえて、少しだけ斜めにする
        var logSize = log.GetComponentInChildren<MeshRenderer>().bounds.size;
        var thick = logSize.z > logSize.x ? new Vector3(2.2f, 2.2f, 1f) : new Vector3(1f, 2.2f, 2.2f); // 元は細いので太さだけ増やす
        log.transform.localScale = Vector3.Scale(log.transform.localScale, thick);
        log.transform.rotation = Quaternion.Euler(0f, logSize.z > logSize.x ? 82f : -8f, 0f);
        Debug.Log($"NONO: log triangles = {log.GetComponentInChildren<MeshFilter>().sharedMesh.triangles.Length / 3}, size = {logSize}");
        Obstacle(parent, drift + Vector3.right * 0.38f, 0.3f);
        Obstacle(parent, drift + Vector3.left * 0.38f, 0.3f);

        // 切り株
        var stump = new Vector3(7.9f, 0f, -0.9f);
        SceneryModels.Place(parent, "Stump/tree_stump_01_1k.fbx", "", stump, 0.95f, 25f, byWidth: true);
        Obstacle(parent, stump, 0.42f);

        // 水際の葦（lite の草の位置のうち、水際のもの）
        var reeds = new[]
        {
            new Vector2(-8.5f, 1.9f), new Vector2(-5.1f, 2.1f), new Vector2(-1.8f, 1.8f), new Vector2(1.4f, 2.15f),
            new Vector2(4.9f, 1.85f), new Vector2(8.1f, 2.1f), new Vector2(11.6f, 1.9f), new Vector2(-13.8f, 2.0f), new Vector2(14.6f, 2.2f),
        };
        string[] reedModels = { "Reeds/Reeds01-01.obj", "Reeds/Reeds01-02.obj", "Reeds/Reeds01-05.obj", "Reeds/Reeds01-08.obj" };
        // 1か所につき3株を重ねて茂みにする
        for (int i = 0; i < reeds.Length; i++)
            for (int j = 0; j < 3; j++)
                SceneryModels.Place(parent, reedModels[(i + j) % reedModels.Length], "",
                    new Vector3(reeds[i].x + (j - 1) * 0.35f + Next(-0.1f, 0.1f), 0f, reeds[i].y + Next(-0.15f, 0.2f)),
                    Next(0.8f, 1.25f), Next(0f, 360f), byWidth: true);

        // 波打ち際の葦（水際の線に沿って、まばらに）
        for (float x = -17f; x <= 17f; x += Next(1.6f, 3.4f))
        {
            int clump = rng.Next(1, 4);
            for (int j = 0; j < clump; j++)
            {
                float rx = x + j * 0.3f;
                SceneryModels.Place(parent, reedModels[rng.Next(reedModels.Length)], "",
                    new Vector3(rx, -0.1f, Shore.WaterLine(rx) + Next(-0.2f, 0.15f)), Next(0.6f, 1.1f), Next(0f, 360f), byWidth: true, shadows: false);
            }
        }

        // 手前の茂み
        var bushes = new[] { new Vector2(-9.7f, -2.6f), new Vector2(6.3f, -3.1f), new Vector2(-0.6f, -4.2f), new Vector2(-12.6f, -0.2f), new Vector2(14.0f, -1.8f) };
        int[] kinds = { 1, 2, 4 };
        for (int i = 0; i < bushes.Length; i++)
        {
            int k = kinds[i % kinds.Length];
            SceneryModels.Place(parent, $"Bush/Bush0{k}.FBX", $"Bush0{k}_LOD1", new Vector3(bushes[i].x, 0f, bushes[i].y), Next(0.8f, 1.1f), Next(0f, 360f), byWidth: true);
        }
    }

    // 手前の見せ場：左に苔むした大岩、右に茂み
    internal static void BuildForeground(Transform parent)
    {
        const string Moss = "Rock/rock_moss_set_02_1k.fbx";
        var rocks = new Vector3(-4.0f, 0f, -1.2f);
        SceneryModels.Place(parent, Moss, "rock_moss_set_02_rock07", rocks, 2.1f, 25f, byWidth: true, centerXZ: true);
        SceneryModels.Place(parent, Moss, "rock_moss_set_02_rock09", rocks + new Vector3(1.05f, -0.05f, -0.5f), 1.2f, 140f, byWidth: true, centerXZ: true);
        SceneryModels.Place(parent, Moss, "rock_moss_set_02_rock11", rocks + new Vector3(-1.05f, 0f, -0.6f), 1.0f, 260f, byWidth: true, centerXZ: true);
        Obstacle(parent, rocks, 0.95f);
        Obstacle(parent, rocks + new Vector3(1.05f, 0f, -0.5f), 0.55f);
        Obstacle(parent, rocks + new Vector3(-1.05f, 0f, -0.6f), 0.5f);

        var shrubs = new Vector3(4.4f, 0f, -1.7f);
        SceneryModels.Place(parent, "Bush/Bush04.FBX", "Bush04_LOD1", shrubs, 1.35f, 40f, byWidth: true);
        SceneryModels.Place(parent, "Bush/Bush04.FBX", "Bush04_LOD1", shrubs + new Vector3(0.7f, 0f, -0.6f), 1.05f, 160f, byWidth: true);
        SceneryModels.Place(parent, "Bush/Bush04.FBX", "Bush04_LOD1", shrubs + new Vector3(0.8f, 0f, 0.35f), 0.85f, 300f, byWidth: true);
        SceneryModels.Place(parent, Moss, "rock_moss_set_02_rock12", shrubs + new Vector3(-0.5f, 0f, -0.55f), 0.6f, 80f, byWidth: true, centerXZ: true);
        Obstacle(parent, shrubs + new Vector3(0.2f, 0f, -0.1f), 0.75f);
        Obstacle(parent, shrubs + new Vector3(-0.5f, 0f, -0.55f), 0.3f);
    }

    // 砂地の小石。1個20面の不ぞろいな石をまとめて1枚のメッシュにする
    internal static void BuildPebbles(Transform parent)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var ico = new[]
        {
            V(-1, t, 0), V(1, t, 0), V(-1, -t, 0), V(1, -t, 0), V(0, -1, t), V(0, 1, t),
            V(0, -1, -t), V(0, 1, -t), V(t, 0, -1), V(t, 0, 1), V(-t, 0, -1), V(-t, 0, 1),
        };
        int[] faces =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };
        var rng = new System.Random(23);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int n = 0; n < 1100; n++)
        {
            float x = Next(-22f, 22f);
            float z = Next(-0.4f, Shore.WaterLine(x) - 0.1f);
            if (Meadow.Beach(x, z) < 0.5f) continue;
            float size = rng.NextDouble() < 0.06 ? Next(0.07f, 0.12f) : Next(0.018f, 0.05f);
            var turn = Quaternion.Euler(Next(-15f, 15f), Next(0f, 360f), Next(-15f, 15f));
            var stretch = new Vector3(Next(0.8f, 1.4f), Next(0.45f, 0.75f), Next(0.8f, 1.2f));
            var shape = new Vector3[ico.Length];
            for (int i = 0; i < ico.Length; i++)
                shape[i] = turn * Vector3.Scale(ico[i].normalized * (size * Next(0.75f, 1.2f)), stretch);
            var at = new Vector3(x, Meadow.Height(x, z) + size * 0.2f, z);
            var offset = new Vector2(Next(0f, 1f), Next(0f, 1f));
            for (int f = 0; f < faces.Length; f++) // 面ごとに頂点を分けて、角ばった陰影にする
            {
                var v = shape[faces[f]];
                triangles.Add(vertices.Count);
                vertices.Add(at + v);
                uvs.Add(offset + new Vector2(v.x, v.z + v.y) * 1.5f);
            }
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Gen + "/Pebbles.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        var mat = Lit("Pebbles", Tex("Assets/ThirdParty/Rock/rock_09_diff_1k.jpg", true, FilterMode.Bilinear), new Color(1.6f, 1.5f, 1.4f));
        MeshObject(parent, "Pebbles", mesh, mat, false, true);
    }

    internal static Texture2D LinearTex(string path)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException(path);
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = false; // 凹凸の向きを数値のまま読む
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = 512; // 凹凸の画像は 512 で十分（容量削減）
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static void BuildBounds(Transform parent)
    {
        // 歩ける範囲：x ±15.5、z -8.6〜3.05（CharacterController の半径ぶん外側に壁を置く）
        Wall(parent, new Vector3(-16.3f, 1f, -2.2f), new Vector3(1f, 2f, 15.4f));
        Wall(parent, new Vector3(16.3f, 1f, -2.2f), new Vector3(1f, 2f, 15.4f));
        Wall(parent, new Vector3(0f, 1f, 3.85f), new Vector3(34f, 2f, 1f));
        Wall(parent, new Vector3(0f, 1f, -9.4f), new Vector3(34f, 2f, 1f));

        var shallow = new GameObject("ShallowWater") { tag = "ShallowWater" };
        shallow.transform.SetParent(parent);
        var box = shallow.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 0.5f, 3.05f);
        box.size = new Vector3(34f, 1f, 2f); // z 2.05 より奥が浅瀬
    }

    internal static void BuildFireflies()
    {
        var mat = Additive("Firefly", Tex(Env + "glow_dot.png", false, FilterMode.Bilinear), Color.white);
        var root = new GameObject("Fireflies");
        root.AddComponent<Fireflies>();
        var mesh = QuadMesh(false);
        var rng = new System.Random(11);
        for (int i = 0; i < 24; i++)
        {
            var pos = new Vector3(
                Mathf.Lerp(-14f, 14f, (float)rng.NextDouble()),
                Mathf.Lerp(0.5f, 1.8f, (float)rng.NextDouble()),
                Mathf.Lerp(-3f, 2f, (float)rng.NextDouble()));
            var go = MeshObject(root.transform, "Firefly", mesh, mat, false, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.34f;
        }
    }

    // ---------- キャラクター ----------
    // 画面左上の地方名
    // 曲（Resources/BGM の ogg）を指定する。取り込み設定は WebGL 向けに小さく（モノラル・Vorbis）
    internal static void AddBgm(string song)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/BGM" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            var ss = new AudioImporterSampleSettings { loadType = AudioClipLoadType.CompressedInMemory, compressionFormat = AudioCompressionFormat.Vorbis, quality = 0.25f, sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate, sampleRateOverride = 22050 };
            if (imp.forceToMono && imp.defaultSampleSettings.quality == 0.25f) continue;
            imp.forceToMono = true; imp.loadInBackground = false; imp.defaultSampleSettings = ss; imp.SetOverrideSampleSettings("WebGL", ss);
            imp.SaveAndReimport();
        }
        var go = new GameObject("BgmSelector");
        var sel = go.AddComponent<BgmSelector>();
        Set(sel, "song", p => p.stringValue = song);
    }

    internal static void AddRegionLabel(string label)
    {
        var go = new GameObject("RegionLabel");
        var c = go.AddComponent<RegionLabel>();
        Set(c, "label", p => p.stringValue = label);
    }

    internal static GameObject BuildPlayer(Vector3? spawn = null)
    {
        var player = new GameObject("Player");
        player.transform.position = spawn ?? new Vector3(0f, 0f, -0.6f);
        player.AddComponent<RegionTraveler>();
        var cc = player.AddComponent<CharacterController>();
        cc.radius = 0.3f;
        cc.height = 1.2f;
        cc.center = new Vector3(0f, 0.62f, 0f);
        cc.skinWidth = 0.02f;
        cc.minMoveDistance = 0f;
        player.AddComponent<PlayerController>();
        var ripple = player.AddComponent<FootstepRipple>();
        Set(ripple, "rippleMaterial", p => p.objectReferenceValue = Save(new Material(Shader.Find("NONO/RippleRing")), "Ripple"));

        var body = new GameObject("Body").transform; // 起伏に合わせて上下する見た目の親
        body.SetParent(player.transform, false);
        body.gameObject.AddComponent<DepthScale>();
        Character(body, Sprites + "nono_sheet8z3.png", 8, 1.18f, 0f);
        Blob(body, 0.75f, player.transform.position, BlobMaterial(), 1f);

        // 提灯のような暖色の光（lite の partyLight）
        var lantern = new GameObject("Lantern").AddComponent<Light>();
        lantern.transform.SetParent(player.transform, false);
        lantern.transform.localPosition = new Vector3(0f, 1.6f, -0.3f);
        lantern.type = LightType.Point;
        lantern.color = Hex(0xffa050);
        lantern.intensity = 2.2f;
        lantern.range = 6f;
        return player;
    }

    internal static void BuildRival()
    {
        var rival = new GameObject("Kurogane");
        rival.transform.position = new Vector3(2.6f, Meadow.Height(2.6f, 0.4f), 0.4f);
        Character(rival.transform, Sprites + "kurogane_sheet.png", 3, 1.12f, 1.6f);
        Blob(rival.transform, 0.75f, rival.transform.position, BlobMaterial(), 1f);
        Obstacle(rival.transform, rival.transform.position, 0.3f);
    }

    internal static Material CharacterMaterial() => Save(new Material(Shader.Find("NONO/Character")), "CharacterBlend");

    internal static void Character(Transform parent, string sheetPath, int rows, float height, float idleFps, Color? tint = null)
    {
        var visual = new GameObject("Visual");
        visual.transform.SetParent(parent, false);
        var sr = visual.AddComponent<SpriteRenderer>();
        sr.color = tint ?? new Color(0.93f, 0.86f, 0.9f); // 夕景に馴染ませる色味
        sr.sharedMaterial = CharacterMaterial(); // 背景の光（太陽・影・提灯・霧）を受けてなじませる
        visual.AddComponent<CylindricalBillboard>();
        var anim = visual.AddComponent<SpriteFrameAnimator>();
        var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>(sheetPath);
        if (sheet == null) throw new FileNotFoundException(sheetPath);
        Set(anim, "sheet", p => p.objectReferenceValue = sheet);
        Set(anim, "rows", p => p.intValue = rows);
        Set(anim, "worldHeight", p => p.floatValue = height);
        Set(anim, "idleFps", p => p.floatValue = idleFps);

        var shadow = new GameObject("Shadow");
        shadow.transform.SetParent(visual.transform, false);
        shadow.AddComponent<MeshFilter>();
        shadow.AddComponent<MeshRenderer>();
        var caster = shadow.AddComponent<SpriteShadowCaster>();
        Set(caster, "shadowShader", p => p.objectReferenceValue = Shader.Find("NONO/ShadowOnly"));
    }

    // ---------- カメラとポストプロセス ----------
    internal static void BuildCamera(Transform target, Color? background = null)
    {
        var go = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background ?? Hex(0x666f9f); // 背景写真の上端の色
        cam.fieldOfView = 36f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        go.AddComponent<AudioListener>();
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        var follow = go.AddComponent<CameraFollow>();
        Set(follow, "target", p => p.objectReferenceValue = target);

        // 再生前でもゲーム画面と同じ位置にしておく
        var f = new Vector3(target.position.x, 0f, target.position.z);
        go.transform.position = new Vector3(f.x, 6.7f - f.z * 0.18f, f.z - 8.4f);
        go.transform.LookAt(new Vector3(f.x, 2.0f, f.z + 1.6f));
    }

    internal static void BuildPostProcess(float exposure = 0.55f, string name = "LakesideVolume")
    {
        string path = Gen + "/" + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = AddEffect<Bloom>(profile);
        bloom.threshold.Override(0.82f);
        bloom.intensity.Override(0.7f);
        bloom.scatter.Override(0.6f);
        AddEffect<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
        var grade = AddEffect<ColorAdjustments>(profile);
        grade.postExposure.Override(exposure);
        var vignette = AddEffect<Vignette>(profile);
        vignette.intensity.Override(0.2f);
        vignette.smoothness.Override(0.5f);
        EditorUtility.SetDirty(profile);

        var volume = new GameObject("Global Volume").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;
        volume.sharedProfile = profile;
    }

    internal static T AddEffect<T>(VolumeProfile profile) where T : VolumeComponent
    {
        var c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    // ---------- UI（タッチ用スティックとタイトル） ----------
    internal static void BuildUI(PlayerController player, bool withTitle = true)
    {
        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(800f, 600f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        var es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        var disc = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/disc.png");
        var discSprite = SpriteFromPng(disc);

        var outer = UIImage(canvasGo.transform, "Joystick", discSprite, new Color(1f, 1f, 1f, 0.18f), new Vector2(150f, 150f));
        outer.anchorMin = outer.anchorMax = Vector2.zero;
        outer.anchoredPosition = new Vector2(120f, 120f);
        var knob = UIImage(outer, "Knob", discSprite, new Color(1f, 1f, 1f, 0.55f), new Vector2(60f, 60f));
        knob.GetComponent<Image>().raycastTarget = false;
        var stick = outer.gameObject.AddComponent<VirtualJoystick>();
        Set(stick, "knob", p => p.objectReferenceValue = knob);
        Set(player, "joystick", p => p.objectReferenceValue = stick);

        if (!withTitle) return;
        var title = SolidBackground(canvasGo.transform, "Title", Hex(0x03153D));
        title.anchorMin = Vector2.zero;
        title.anchorMax = Vector2.one;
        title.sizeDelta = Vector2.zero;
        title.gameObject.AddComponent<CanvasGroup>();
        title.gameObject.AddComponent<TitleOverlay>();
        var logo = Logo(title);
        // WebGL の組み込みフォントは日本語を表示できないため、英字にしている
        // ロゴ画像の絵の下端（画像の下から約26%）の直下に置く
        var hint = Label(logo, "tap or press any key", 22, new Vector2(0f, -6f));
        hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0.258f);
        hint.pivot = new Vector2(0.5f, 1f);
        hint.sizeDelta = new Vector2(500f, 40f);
        // 公開日時（version.json から読む）。「tap or press any key」の下
        var stamp = Label(logo, "", 18, Vector2.zero);
        stamp.anchorMin = stamp.anchorMax = new Vector2(0.5f, 0.258f);
        stamp.pivot = new Vector2(0.5f, 1f);
        stamp.sizeDelta = new Vector2(500f, 34f);
        stamp.anchoredPosition = new Vector2(0f, -46f);
        stamp.GetComponent<UnityEngine.UI.Text>().color = new Color(0.82f, 0.78f, 0.7f, 0.85f);
        stamp.gameObject.AddComponent<PublishStamp>();
    }

    internal static RectTransform UIImage(Transform parent, string name, Sprite sprite, Color color, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        return rt;
    }

    // 単色の背景。UI の色指定は暗い色が丸められてロゴの地色とずれるため、画像で塗る
    internal static RectTransform SolidBackground(Transform parent, string name, Color color)
    {
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, color);
        var saved = SavePng(tex, "title_bg", false);
        var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(saved));
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.AddComponent<RawImage>().texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Gen + "/title_bg.png");
        return (RectTransform)go.transform;
    }

    // 正方形のロゴを、画面の下端の案内を除いた範囲へ全体が収まる大きさで置く
    internal static RectTransform Logo(Transform parent)
    {
        var area = (RectTransform)new GameObject("LogoArea", typeof(RectTransform)).transform;
        area.SetParent(parent, false);
        area.anchorMin = new Vector2(0f, 0.1f);
        area.anchorMax = Vector2.one;
        area.offsetMin = area.offsetMax = Vector2.zero;

        string path = "Assets/Art/Title/logo-hd2d-full.jpg";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException(path);
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        // 圧縮すると地色がずれて背景との継ぎ目が出るため、無圧縮
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();

        var go = new GameObject("Logo", typeof(RectTransform));
        go.transform.SetParent(area, false);
        var image = go.AddComponent<RawImage>();
        image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        image.raycastTarget = false;
        var fit = go.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 1f;
        return (RectTransform)go.transform;
    }

    internal static RectTransform Label(Transform parent, string text, int size, Vector2 pos)
    {
        var go = new GameObject("Label", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var label = go.AddComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(1f, 0.92f, 0.8f);
        label.raycastTarget = false;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(700f, 90f);
        rt.anchoredPosition = pos;
        return rt;
    }

    // ---------- URP 設定 ----------
    internal static void ConfigurePipelines()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            asset.supportsHDR = true;
            asset.shadowDistance = 30f;
            asset.supportsCameraDepthTexture = true; // 水際をぼかすため
            EditorUtility.SetDirty(asset);
        }
    }

    // ---------- 部品 ----------
    internal static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    internal static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    internal static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    internal static Texture2D Tex(string path, bool repeat, FilterMode filter)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer == null) throw new FileNotFoundException(path);
        importer.textureType = TextureImporterType.Default;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.filterMode = filter;
        importer.alphaIsTransparency = importer.DoesSourceTextureHaveAlpha();
        // ドット絵の小物はにじみを避けてミップマップなし
        importer.mipmapEnabled = filter != FilterMode.Point;
        importer.anisoLevel = 4;
        importer.maxTextureSize = 1024;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    internal static Texture2D SavePng(Texture2D tex, string name, bool repeat)
    {
        string path = $"{Gen}/{name}.png";
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        return Tex(path, repeat, FilterMode.Bilinear);
    }

    internal static Sprite SpriteFromPng(Texture2D tex)
    {
        string path = AssetDatabase.GetAssetPath(tex);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    internal static Texture2D FadedStrip(string source)
    {
        var src = new Texture2D(2, 2);
        src.LoadImage(File.ReadAllBytes(source));
        var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        for (int y = 0; y < src.height; y++)
        {
            float v = (y + 0.5f) / src.height;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Min(v, 1f - v) / 0.3f);
            for (int x = 0; x < src.width; x++)
            {
                var c = src.GetPixel(x, y);
                c.a = a;
                dst.SetPixel(x, y, c);
            }
        }
        Object.DestroyImmediate(src);
        var tex = SavePng(dst, "sand_strip", true);
        // 縦方向は繰り返さない（端の透明が反対側へ回り込まないように）
        var importer = (TextureImporter)AssetImporter.GetAtPath($"{Gen}/sand_strip.png");
        importer.wrapModeV = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>($"{Gen}/sand_strip.png");
    }

    internal static Material Save(Material m, string name)
    {
        string path = $"{Gen}/{name}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            existing.shader = m.shader;
            existing.CopyPropertiesFromMaterial(m);
            existing.shaderKeywords = m.shaderKeywords;
            existing.renderQueue = m.renderQueue;
            Object.DestroyImmediate(m);
            return existing;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    internal static Material Lit(string name, Texture tex, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        return Save(m, name);
    }

    // アルファで形を抜く両面の板（影も同じ形で落ちる）
    internal static Material Cutout(string name, Texture tex)
    {
        var m = Lit(name, tex, Color.white);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.45f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.SetFloat("_Cull", (float)CullMode.Off);
        m.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetShaderPassEnabled("ShadowCaster", false);
        m.renderQueue = (int)RenderQueue.Transparent - 20;
        EditorUtility.SetDirty(m);
    }

    internal static Material Unlit(string name, Texture tex, Color color, bool transparent)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Cull", (float)CullMode.Off);
        m = Save(m, name);
        if (transparent) MakeTransparent(m);
        return m;
    }

    // URP Unlit は霧を受けるので、遠景は霧なし版のシェーダーに差し替える
    internal static void NoFog(Material m)
    {
        var tex = m.GetTexture("_BaseMap");
        var color = m.GetColor("_BaseColor");
        bool transparent = m.renderQueue >= (int)RenderQueue.Transparent - 20;
        m.shader = Shader.Find("NONO/Backdrop");
        m.shaderKeywords = new string[0];
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        m.renderQueue = transparent ? (int)RenderQueue.Transparent - 30 : (int)RenderQueue.Geometry;
        EditorUtility.SetDirty(m);
    }

    internal static Material Additive(string name, Texture tex, Color color)
    {
        var m = new Material(Shader.Find("NONO/Additive"));
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", color);
        return Save(m, name);
    }

    internal static Material blobCache;
    internal static Material BlobMaterial()
    {
        if (blobCache != null) return blobCache;
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        for (int y = 0; y < 128; y++)
            for (int x = 0; x < 128; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(64f, 64f));
                tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0.85f * Mathf.Clamp01(1f - (d - 6f) / 56f)));
            }
        blobCache = Unlit("Blob", SavePng(tex, "blob", false), new Color(0f, 0f, 0f, 0.36f), true);
        return blobCache;
    }

    internal static readonly Dictionary<bool, Mesh> quads = new Dictionary<bool, Mesh>();

    // bottomPivot=true は下中央が原点、false は中央が原点
    internal static Mesh QuadMesh(bool bottomPivot)
    {
        string path = $"{Gen}/{(bottomPivot ? "QuadBottom" : "QuadCenter")}.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        float y0 = bottomPivot ? 0f : -0.5f;
        mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-0.5f, y0), new Vector3(0.5f, y0), new Vector3(-0.5f, y0 + 1f), new Vector3(0.5f, y0 + 1f) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    internal static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material mat, bool castShadow, bool receiveShadow)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = receiveShadow;
        return go;
    }

    internal static GameObject Flat(Transform parent, string name, float w, float d, Vector3 pos, Material mat, bool receiveShadow)
    {
        var go = MeshObject(parent, name, QuadMesh(false), mat, false, receiveShadow);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = new Vector3(w, d, 1f);
        return go;
    }

    // pos は下辺の中央
    internal static GameObject Upright(Transform parent, string name, float w, float h, Vector3 pos, Material mat, bool castShadow)
    {
        var go = MeshObject(parent, name, QuadMesh(true), mat, castShadow, false);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(w, h, 1f);
        return go;
    }

    internal static void Prop(Transform parent, string name, float w, float h, Vector3 pos, Material mat)
    {
        Upright(parent, name, w, h, pos, mat, true);
    }

    internal static void Blob(Transform parent, float w, Vector3 pos, Material mat, float scale)
    {
        var go = Flat(parent, "Blob", w * scale, w * 0.45f * scale, new Vector3(pos.x, pos.y + 0.02f, pos.z), mat, false);
        go.transform.SetParent(parent, true);
    }

    internal static void Obstacle(Transform parent, Vector3 pos, float radius)
    {
        var go = new GameObject("Obstacle");
        go.transform.position = pos;
        go.transform.SetParent(parent, true);
        var c = go.AddComponent<CapsuleCollider>();
        c.radius = radius;
        c.height = 3f + 2f * radius; // 太い判定でも丸い端に乗り上げないように長くする
        c.center = new Vector3(0f, 1f, 0f);
    }

    internal static void Wall(Transform parent, Vector3 center, Vector3 size)
    {
        var go = new GameObject("Wall");
        go.transform.SetParent(parent);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    internal static void Set(Object target, string property, System.Action<SerializedProperty> apply)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(property);
        if (p == null) throw new System.ArgumentException($"{target.GetType().Name}.{property} が見つかりません");
        apply(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    internal static void AddTag(string tag)
    {
        var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var tags = so.FindProperty("tags");
        for (int i = 0; i < tags.arraySize; i++)
            if (tags.GetArrayElementAtIndex(i).stringValue == tag) return;
        tags.InsertArrayElementAtIndex(tags.arraySize);
        tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
