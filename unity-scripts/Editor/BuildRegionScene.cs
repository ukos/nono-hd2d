using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 地方の共通ビルダー。RegionDefs のデータ（地形・霧・光・置物・NPC・出口）から1地方ぶんのシーンを作る。
// 湖畔（Lakeside）は専用の景観（湖・夕日）なので BuildLakesideScene が作り、こちらは雪原のような「地面の上の地方」を作る。
// メニュー：NONO > Build Region Scenes / バッチモード：-executeMethod BuildRegionScene.Run
public static class BuildRegionScene
{
    static readonly string[] Reeds = { "Reeds/Reeds01-01.obj", "Reeds/Reeds01-02.obj", "Reeds/Reeds01-05.obj", "Reeds/Reeds01-08.obj" };
    const float BoardZ = 14f, BoardWidth = 44f, BoardHeight = 11f, BoardBottom = -0.5f;

    [MenuItem("NONO/Build Region Scenes")]
    public static void Run()
    {
        foreach (var def in RegionDefs.All)
            if (def.scene != "Lakeside") Build(def);
    }

    public static void Build(RegionDef def)
    {
        Directory.CreateDirectory(BuildLakesideScene.Gen);
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SceneryModels.ConfigureImports();
        SceneryModels.ResetCount();
        SceneryModels.Snow = def.snow;
        Meadow.Snow = def.snow;

        SetupLighting(def);
        var root = new GameObject("Environment").transform;
        BuildGround(root, def);
        BuildBoard(root, def);
        BuildScatter(root, def);
        BuildBounds(root, def);
        BuildMotes(def);

        var player = BuildLakesideScene.BuildPlayer(def.spawn);
        foreach (var npc in def.npcs) BuildNpc(npc);
        BuildLakesideScene.BuildCamera(player.transform, def.background);
        BuildLakesideScene.BuildPostProcess(def.exposure, def.id + "Volume");
        BuildLakesideScene.BuildUI(player.GetComponent<PlayerController>(), withTitle: false);
        RegionBuild.AddRegionParts(def);
        BuildLakesideScene.ConfigurePipelines();

        EditorSceneManager.SaveScene(scene, $"Assets/Scenes/{def.scene}.unity");
        SceneryModels.Snow = false;
        Meadow.Snow = false;
        RegionDefs.RegisterScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"NONO: {def.scene} scene built, scenery triangles = {SceneryModels.Triangles}");
    }

    // 光は湖の夕景のまま（時間変化なし）、霧と環境光だけ地方の色にする
    static void SetupLighting(RegionDef def)
    {
        RenderSettings.skybox = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = def.fog;
        RenderSettings.fogStartDistance = def.fogNear;
        RenderSettings.fogEndDistance = def.fogFar;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = def.ambientSky;
        RenderSettings.ambientEquatorColor = def.ambientEquator;
        RenderSettings.ambientGroundColor = def.ambientGround;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = def.sunColor;
        sun.intensity = def.sunIntensity;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.LookRotation(new Vector3(14f, -11f, -5f));
        RenderSettings.sun = sun;

        var fill = new GameObject("Fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = BuildLakesideScene.Hex(0x7a86ff);
        fill.intensity = 0.2f;
        fill.shadows = LightShadows.None;
        fill.transform.rotation = Quaternion.LookRotation(new Vector3(-8f, -6f, 10f));
    }

    // ---------- 地面：雪原（起伏は Meadow.Height の雪用の式）。踏み固めた道を頂点色 b に入れる ----------
    static void BuildGround(Transform parent, RegionDef def)
    {
        float x0 = def.minX - 14f, x1 = def.maxX + 14f, z0 = -14.4f, z1 = BoardZ;
        const float Step = 0.5f;
        int cols = Mathf.CeilToInt((x1 - x0) / Step) + 1, rows = Mathf.CeilToInt((z1 - z0) / Step) + 1;
        float pathZ = def.spawn.z;
        var vertices = new Vector3[cols * rows];
        var colors = new Color[cols * rows];
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                float x = Mathf.Min(x0 + i * Step, x1), z = Mathf.Min(z0 + j * Step, z1);
                vertices[i * rows + j] = new Vector3(x, Meadow.Height(x, z), z);
                float line = pathZ + 0.55f * Mathf.Sin(x * 0.33f) + (Mathf.PerlinNoise(x * 0.5f, 3.3f) - 0.5f) * 0.8f;
                float path = 1f - Mathf.SmoothStep(0.25f, 1.15f, Mathf.Abs(z - line));
                path *= Mathf.SmoothStep(0.15f, 0.55f, Mathf.PerlinNoise(x * 0.9f + 40f, z * 0.9f)) * 0.5f + 0.5f;
                colors[i * rows + j] = new Color(0f, 0f, path, 1f);
            }
        var triangles = new List<int>();
        for (int i = 0; i < cols - 1; i++)
            for (int j = 0; j < rows - 1; j++)
            {
                int a = i * rows + j, b = a + rows;
                triangles.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b });
            }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vertices, colors = colors, triangles = triangles.ToArray() };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path2 = $"{BuildLakesideScene.Gen}/{def.id}Ground.asset";
        AssetDatabase.DeleteAsset(path2);
        AssetDatabase.CreateAsset(mesh, path2);

        var mat = new Material(Shader.Find("NONO/SnowGround"));
        mat.SetColor("_Tint", new Color(1.3f, 1.4f, 1.65f));
        mat.SetTexture("_SnowMap", BuildLakesideScene.Tex("Assets/ThirdParty/Snow/snow_02_diff_1k.jpg", true, FilterMode.Bilinear));
        mat.SetTexture("_SnowNormal", BuildLakesideScene.LinearTex("Assets/ThirdParty/Snow/snow_02_nor_gl_1k.jpg"));
        BuildLakesideScene.MeshObject(parent, "Ground", mesh, BuildLakesideScene.Save(mat, def.id + "Ground"), false, true);
    }

    // ---------- 遠景：山並みの写真の板。下の縁は頂点のアルファで地面になじませる ----------
    static void BuildBoard(Transform parent, RegionDef def)
    {
        var tex = BuildLakesideScene.Imported(BuildLakesideScene.Env + "backdrop_snow.jpg", TextureWrapMode.Mirror, TextureWrapMode.Clamp, 2048, true);
        var mat = BuildLakesideScene.Unlit(def.id + "Backdrop", tex, new Color(0.95f, 0.95f, 1.0f), false);
        BuildLakesideScene.NoFog(mat);
        mat.renderQueue = 2010; // 地面のあとに描く（板は深度を書かない）
        float span = BuildLakesideScene.BackSpan, l = -span / 2f, r = span / 2f;
        float u0 = l / BoardWidth + 0.5f, u1 = r / BoardWidth + 0.5f, top = BoardBottom + BoardHeight, mid = BoardBottom + 2.2f;
        var mesh = new Mesh
        {
            vertices = new[]
            {
                new Vector3(l, BoardBottom), new Vector3(r, BoardBottom), new Vector3(l, mid), new Vector3(r, mid),
                new Vector3(l, top), new Vector3(r, top),
            },
            uv = new[]
            {
                new Vector2(u0, 0f), new Vector2(u1, 0f), new Vector2(u0, 0.2f), new Vector2(u1, 0.2f),
                new Vector2(u0, 1f), new Vector2(u1, 1f),
            },
            colors = new[]
            {
                new Color(1, 1, 1, 0), new Color(1, 1, 1, 0), Color.white, Color.white, Color.white, Color.white,
            },
            triangles = new[] { 0, 2, 1, 2, 3, 1, 2, 4, 3, 4, 5, 3 },
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = $"{BuildLakesideScene.Gen}/{def.id}Backdrop.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        BuildLakesideScene.MeshObject(parent, "Backdrop", mesh, mat, false, false).transform.position = new Vector3(0f, 0f, BoardZ);
    }

    // ---------- 置物：データの scatter を小道の両側に散らす ----------
    static void BuildScatter(Transform parent, RegionDef def)
    {
        foreach (var s in def.scatter)
        {
            var rng = new System.Random(s.seed);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            for (int n = 0; n < s.count; n++)
            {
                float x = Next(s.xRange.x, s.xRange.y);
                float off = Next(s.offMin, s.offMax);
                float z = s.kind == "pine" || s.kind == "forest" ? s.zCenter + off : s.zCenter + (rng.NextDouble() < 0.5 ? off : -off);
                if (Mathf.Abs(x - def.spawn.x) < 1.6f && Mathf.Abs(z - def.spawn.z) < 1.6f) continue;
                float size = Next(s.size.x, s.size.y);
                float yaw = Next(0f, 360f);
                bool walkable = z > def.minZ - 0.5f && z < def.maxZ + 0.5f;
                switch (s.kind)
                {
                    case "pine":
                    case "forest":
                        {
                            bool tall = rng.NextDouble() < 0.5;
                            SceneryModels.Place(parent, tall ? "Pine/Pine3.fbx" : "Pine/Pine1.fbx", "", new Vector3(x, -0.1f, z), size, yaw, shadows: s.kind == "pine");
                            if (walkable) BuildLakesideScene.Obstacle(parent, new Vector3(x, 0f, z), 0.28f);
                            break;
                        }
                    case "rock":
                        {
                            bool a = rng.NextDouble() < 0.5;
                            SceneryModels.Place(parent, a ? "Rock/rock_07_1k.fbx" : "Rock/rock_09_1k.fbx", a ? "rock_07_LOD2" : "rock_09_LOD2",
                                new Vector3(x, 0f, z), size, yaw, byWidth: true, centerXZ: true);
                            if (walkable) BuildLakesideScene.Obstacle(parent, new Vector3(x, 0f, z), size * 0.42f);
                            break;
                        }
                    case "frost":
                        SceneryModels.Place(parent, Reeds[rng.Next(Reeds.Length)], "", new Vector3(x, -0.05f, z), size, yaw, byWidth: true, shadows: false);
                        break;
                    default:
                        throw new System.ArgumentException("未知の scatter: " + s.kind);
                }
            }
        }
    }

    // 歩ける範囲の外側に壁を置く（CharacterController の半径ぶん外）。出口の Trigger は RegionBuild が重ねる
    static void BuildBounds(Transform parent, RegionDef def)
    {
        float cz = (def.minZ + def.maxZ) / 2f, depth = def.maxZ - def.minZ + 2f, width = def.maxX - def.minX + 4f;
        BuildLakesideScene.Wall(parent, new Vector3(def.minX - 0.8f, 1f, cz), new Vector3(1f, 2f, depth));
        BuildLakesideScene.Wall(parent, new Vector3(def.maxX + 0.8f, 1f, cz), new Vector3(1f, 2f, depth));
        BuildLakesideScene.Wall(parent, new Vector3((def.minX + def.maxX) / 2f, 1f, def.maxZ + 0.8f), new Vector3(width, 2f, 1f));
        BuildLakesideScene.Wall(parent, new Vector3((def.minX + def.maxX) / 2f, 1f, def.minZ - 0.8f), new Vector3(width, 2f, 1f));
    }

    // 雪の粒のきらめき（ホタルと同じ仕組みで、白く漂わせる）
    static void BuildMotes(RegionDef def)
    {
        var mat = BuildLakesideScene.Additive(def.id + "Mote", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), Color.white);
        var root = new GameObject("Motes");
        var fireflies = root.AddComponent<Fireflies>();
        BuildLakesideScene.Set(fireflies, "color", p => p.colorValue = new Color(0.85f, 0.92f, 1f, 1f));
        var mesh = BuildLakesideScene.QuadMesh(false);
        var rng = new System.Random(def.id.GetHashCode() & 0xffff);
        for (int i = 0; i < 40; i++)
        {
            var pos = new Vector3(
                Mathf.Lerp(def.minX, def.maxX, (float)rng.NextDouble()),
                Mathf.Lerp(0.4f, 2.4f, (float)rng.NextDouble()),
                Mathf.Lerp(def.minZ, def.maxZ + 2f, (float)rng.NextDouble()));
            var go = BuildLakesideScene.MeshObject(root.transform, "Mote", mesh, mat, false, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * 0.22f;
        }
    }

    // NPC：2D の静止スプライト（クロガネと同じ方法）
    static void BuildNpc(RegionNpc npc)
    {
        var go = new GameObject(npc.name);
        go.transform.position = new Vector3(npc.pos.x, Meadow.Height(npc.pos.x, npc.pos.y), npc.pos.y);
        BuildLakesideScene.Character(go.transform, BuildLakesideScene.Sprites + npc.sheet, 3, npc.height, 1.6f, new Color(0.95f, 0.95f, 1.0f));
        BuildLakesideScene.Blob(go.transform, 0.75f, go.transform.position, BuildLakesideScene.BlobMaterial(), 1f);
        BuildLakesideScene.Obstacle(go.transform, go.transform.position, 0.3f);
    }
}
