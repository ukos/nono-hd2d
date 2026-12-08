using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 地方の共通ビルダー。RegionDefs のデータ（地形・霧・光・置物・NPC・出口）から1地方ぶんのシーンを作る。
// 湖畔（Lakeside）は専用の景観（湖・夕日）なので BuildLakesideScene が作る。
// 地面の上の地方（kind = land：雪原・森・荒れ地）と、湖と同じ水辺の地方（kind = sea：群青の海）をここで作る。
// メニュー：NONO > Build Region Scenes / バッチモード：-executeMethod BuildRegionScene.Run
public static class BuildRegionScene
{
    static readonly string[] Reeds = { "Reeds/Reeds01-01.obj", "Reeds/Reeds01-02.obj", "Reeds/Reeds01-05.obj", "Reeds/Reeds01-08.obj" };
    const float BoardZ = 14f, BoardWidth = 44f, BoardHeight = 11f, BoardBottom = -0.5f;
    const float PathZ = -0.5f; // 踏み固めた道の線

    [MenuItem("NONO/Build Region Scenes")]
    public static void Run()
    {
        foreach (var def in RegionDefs.All)
            if (def.scene != "Lakeside") Build(def);
    }

    // 環境変数 NONO_ONLY=Daishinrin のように指定すると、その地方だけ作る
    public static void RunOne()
    {
        string only = System.Environment.GetEnvironmentVariable("NONO_ONLY");
        foreach (var def in RegionDefs.All)
            if (def.scene == only) Build(def);
    }

    public static void Build(RegionDef def)
    {
        Directory.CreateDirectory(BuildLakesideScene.Gen);
        Directory.CreateDirectory("Assets/Scenes");
        BuildLakesideScene.AddTag("ShallowWater");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SceneryModels.ConfigureImports();
        SceneryModels.ResetCount();
        SceneryModels.Snow = def.snow;
        SceneryModels.Bright = def.brightPines;
        SceneryModels.Mossy = def.id == "kasumi";
        ProceduralWorld.StoneMoss = def.id == "kasumi" ? 0.9f : 0.12f;
        Meadow.Snow = def.rolling; Meadow.Relief = def.relief;
        BuildLakesideScene.BackdropFile = def.kind == "sea" ? def.backdrop : "backdrop_evening.jpg";

        Deepen(def);
        SetupLighting(def);
        var root = new GameObject("Environment").transform;
        if (def.kind == "sea") BuildSea(root, def);
        else
        {
            BuildGround(root, def);
            BuildBoard(root, def);
            BuildScatter(root, def);
            BuildProps(root, def);
            if (def.grassPatches != null)
            {   // 草むら（はじまりの野と同じ草）
                var gp = new GameObject("GrassPatches").AddComponent<GrassPatches>(); gp.transform.SetParent(root, false);
                BuildLakesideScene.Set(gp, "material", pp => pp.objectReferenceValue = BuildLakesideScene.Save(new Material(Shader.Find("NONO/Grass")), "Grass"));
                BuildLakesideScene.Set(gp, "patches", pp => { pp.arraySize = def.grassPatches.Length; for (int i = 0; i < def.grassPatches.Length; i++) pp.GetArrayElementAtIndex(i).vector3Value = def.grassPatches[i]; });
            }
            BuildBounds(root, def);
            BuildMotes(def);
            ProceduralRuins.Mist(root, def);
        }

        var player = BuildLakesideScene.BuildPlayer(def.spawn);
        BuildLakesideScene.AddRegionLabel(def.label);
        BuildLakesideScene.AddBgm(def.id == "guren" ? "rg_kouren" : "rg_" + def.id);
        BuildFootprints(def);
        BuildFluff(def);
        if (!string.IsNullOrEmpty(def.golem)) BuildGolem(def);
        foreach (var npc in def.npcs) BuildNpc(npc);
        BuildLakesideScene.BuildCamera(player.transform, def.background);
        BuildLakesideScene.BuildPostProcess(def.exposure, def.id + "Volume");
        BuildLakesideScene.BuildUI(player.GetComponent<PlayerController>(), withTitle: false);
        RegionBuild.AddRegionParts(def);
        BuildLakesideScene.ConfigurePipelines();

        EditorSceneManager.SaveScene(scene, $"Assets/Scenes/{def.scene}.unity");
        SceneryModels.Snow = false;
        SceneryModels.Bright = false;
        SceneryModels.Mossy = false;
        Meadow.Snow = false;
        BuildLakesideScene.BackdropFile = "backdrop_evening.jpg";
        RegionDefs.RegisterScenes();
        AssetDatabase.SaveAssets();
        Debug.Log($"NONO: {def.scene} scene built, scenery triangles = {SceneryModels.Triangles}");
    }

    // 光は湖の夕景のまま（時間変化なし）、霧と環境光だけ地方の色にする
    // 奥（北）へ歩ける範囲を広げる。北の出口の線も同じだけ奥へ動かす（水辺の地方は水に入るのでそのまま）
    const float DeepenBy = 2.8f;
    static readonly System.Collections.Generic.HashSet<string> deepened = new System.Collections.Generic.HashSet<string>();
    static void Deepen(RegionDef def)
    {
        if (def.kind == "sea" || !deepened.Add(def.id)) return;
        def.maxZ += DeepenBy;
        foreach (var e in def.exits) if (e.edge == "north") e.at += DeepenBy;
    }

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

    // ---------- 地面（起伏は Meadow.Height の地方用の式）。踏み固めた道を頂点色 b に入れる ----------
    static void BuildGround(Transform parent, RegionDef def)
    {
        ProceduralRuins.SetPool(def.pool, def.poolIce || def.poolWater);
        float x0 = def.minX - 14f, x1 = def.maxX + 14f, z0 = -14.4f, z1 = BoardZ;
        const float Step = 0.5f;
        int cols = Mathf.CeilToInt((x1 - x0) / Step) + 1, rows = Mathf.CeilToInt((z1 - z0) / Step) + 1;
        var vertices = new Vector3[cols * rows];
        var colors = new Color[cols * rows];
        for (int i = 0; i < cols; i++)
            for (int j = 0; j < rows; j++)
            {
                float x = Mathf.Min(x0 + i * Step, x1), z = Mathf.Min(z0 + j * Step, z1);
                vertices[i * rows + j] = new Vector3(x, ProceduralRuins.PoolGround(x, z, Meadow.Height(x, z)), z);
                float line = PathZ + 0.55f * Mathf.Sin(x * 0.33f) + (Mathf.PerlinNoise(x * 0.5f, 3.3f) - 0.5f) * 0.8f;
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
        string meshPath = $"{BuildLakesideScene.Gen}/{def.id}Ground.asset";
        AssetDatabase.DeleteAsset(meshPath);
        AssetDatabase.CreateAsset(mesh, meshPath);

        var mat = new Material(Shader.Find("NONO/SnowGround"));
        mat.SetColor("_Tint", def.groundTint);
        mat.SetColor("_PathTint", def.pathTint);
        mat.SetFloat("_Sparkle", def.sparkle);
        mat.SetFloat("_Soft", def.soft);
        mat.SetTexture("_SnowMap", BuildLakesideScene.Tex(GroundPath(def.groundDiffuse), true, FilterMode.Bilinear));
        mat.SetTexture("_SnowNormal", BuildLakesideScene.LinearTex(GroundPath(def.groundNormal)));
        BuildLakesideScene.MeshObject(parent, "Ground", mesh, BuildLakesideScene.Save(mat, def.id + "Ground"), false, true);
    }

    // "Assets/" で始まらなければ Assets/ThirdParty/ からの相対パス
    static string GroundPath(string p) => p.StartsWith("Assets/") ? p : "Assets/ThirdParty/" + p;

    // ---------- 遠景：写真の板。下の縁は頂点のアルファで地面になじませる ----------
    static void BuildBoard(Transform parent, RegionDef def)
    {
        var tex = BuildLakesideScene.Imported(BuildLakesideScene.Env + def.backdrop, TextureWrapMode.Mirror, TextureWrapMode.Clamp, 2048, true);
        var mat = BuildLakesideScene.Unlit(def.id + "Backdrop", tex, def.backdropTint, false);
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
        ProceduralRuins.Reset(); ProceduralWorld.Reset(); PackModels.Reset();
        foreach (var s in def.scatter)
        {
            int before = SceneryModels.Triangles;
            var rng = new System.Random(s.seed);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            for (int n = 0; n < s.count; n++)
            {
                float x = Next(s.xRange.x, s.xRange.y);
                float off = Next(s.offMin, s.offMax);
                float sign = s.side != 0 ? s.side : (rng.NextDouble() < 0.5 ? 1f : -1f);
                float z = s.zCenter + sign * off;
                float size = Next(s.size.x, s.size.y);
                float yaw = Next(0f, 360f);
                int pick = rng.Next(1000); // 乱数の消費は位置の除外に関わらず一定にする
                if (def.keepClear.Any(k => Vector2.Distance(k, new Vector2(x, z)) < 1.6f)) continue;
                if (def.kind == "sea" && z > 1.5f) continue; // 水の中には置かない
                if (def.pool.z > 0f && Vector2.Distance(new Vector2(def.pool.x, def.pool.y), new Vector2(x, z)) < def.pool.z + 0.8f) continue;
                PlaceOne(parent, def, s.kind, new Vector3(x, 0f, z), size, yaw, pick);
            }
            Debug.Log($"NONO: scatter {s.kind} x{s.count} triangles = {SceneryModels.Triangles - before}");
        }
    }

    static void BuildProps(Transform parent, RegionDef def)
    {
        if (def.pool.z > 0f) ProceduralRuins.Pool(parent, def.id, new Vector2(def.pool.x, def.pool.y), def.pool.z, def.poolIce || def.poolWater, def.poolWater, def.poolLava);
        if (def.river != null && def.river.Length > 1) ProceduralWorld.LavaRiver(parent, def.id, def.river, def.riverWater, def.ford);
        foreach (var p in def.props)
        {
            PlaceOne(parent, def, p.kind, new Vector3(p.pos.x, 0f, p.pos.y), p.size, p.yaw, 0);
            if (p.obstacle > 0f && p.kind.StartsWith("ruin:"))
            {
                // 部品ごとの当たり判定：壁は長い向き（モデルの z）に沿って、アーチと門は両側の柱に
                string n = p.kind.Substring(5);
                var q = Quaternion.Euler(0f, p.yaw, 0f);
                var c = new Vector3(p.pos.x, 0f, p.pos.y);
                if (n.StartsWith("Wall"))
                {
                    float len = (n == "Wall_broken_1" ? 3.7f : 2.05f) * p.size;
                    foreach (float t in new[] { -0.33f, 0f, 0.33f }) BuildLakesideScene.Obstacle(parent, c + q * new Vector3(0f, 0f, t * len), p.obstacle * p.size);
                }
                else if (n.StartsWith("Arch") || n.StartsWith("Gate"))
                {
                    float half = (n.StartsWith("Arch") ? 1.85f : 1.5f) * p.size;
                    foreach (float sx in new[] { -1f, 1f }) BuildLakesideScene.Obstacle(parent, c + q * new Vector3(sx * half, 0f, 0f), p.obstacle * p.size);
                }
                else BuildLakesideScene.Obstacle(parent, c, p.obstacle * Mathf.Max(0.6f, p.size));
            }
            else if (p.obstacle > 0f) BuildLakesideScene.Obstacle(parent, new Vector3(p.pos.x, 0f, p.pos.y), p.obstacle);
        }
    }


    // 立ち絵の住人（河童・天狗・化けギツネ）。kind は "yokaiNpc:kappa" のように名前で渡す
    static readonly string[] YokaiSprites = { "kappa", "tengu", "kitsune" };
    static readonly float[] YokaiHeights = { 0.95f, 1.35f, 0.7f };
    static void YokaiNpc(Transform parent, int which, Vector3 pos, float scale)
    {
        int k = Mathf.Clamp(which, 0, 2);
        string path = "Assets/Art/Sprites/yokai_" + YokaiSprites[k] + ".png";
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        imp.textureType = TextureImporterType.Sprite; imp.spriteImportMode = SpriteImportMode.Single;
        imp.mipmapEnabled = false; imp.filterMode = FilterMode.Bilinear; imp.alphaIsTransparency = true;
        var ts = new TextureImporterSettings(); imp.ReadTextureSettings(ts);
        ts.spriteAlignment = (int)SpriteAlignment.BottomCenter; ts.spritePixelsPerUnit = tex.height / (YokaiHeights[k] * scale);
        imp.SetTextureSettings(ts); imp.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);

        var go = new GameObject("Yokai_" + YokaiSprites[k]);
        go.transform.SetParent(parent, false); go.transform.position = pos;
        var vis = new GameObject("Visual"); vis.transform.SetParent(go.transform, false);
        var sr = vis.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.color = new Color(0.93f, 0.9f, 1f);
        sr.sharedMaterial = BuildLakesideScene.CharacterMaterial();
        vis.AddComponent<CylindricalBillboard>();
        vis.AddComponent<YokaiIdle>();
        var shadow = new GameObject("Shadow"); shadow.transform.SetParent(vis.transform, false);
        shadow.AddComponent<MeshFilter>(); shadow.AddComponent<MeshRenderer>();
        var caster = shadow.AddComponent<SpriteShadowCaster>();
        BuildLakesideScene.Set(caster, "shadowShader", p => p.objectReferenceValue = Shader.Find("NONO/ShadowOnly"));
        BuildLakesideScene.Obstacle(parent, pos, 0.35f * scale);
    }

    static void PlaceOne(Transform parent, RegionDef def, string kind, Vector3 pos, float size, float yaw, int pick)
    {
        bool walkable = pos.z > def.minZ - 0.5f && pos.z < def.maxZ + 0.5f && pos.x > def.minX - 0.5f && pos.x < def.maxX + 0.5f;
        bool far = pos.z > def.maxZ + 3f; // 遠景の手前の列
        if (kind.StartsWith("yokaiNpc:"))
        {
            YokaiNpc(parent, System.Array.IndexOf(YokaiSprites, kind.Substring(9)), new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size);
            return;
        }
        switch (kind)
        {
            case "pine":
            case "forest":
                SceneryModels.Place(parent, pick % 2 == 0 ? "Pine/Pine3.fbx" : "Pine/Pine1.fbx", "", new Vector3(pos.x, -0.1f, pos.z), size, yaw, shadows: kind == "pine", simplify: kind == "forest" ? def.treeSimplify * 1.4f : 0f);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 0.28f);
                break;
            case "oak":
                SceneryModels.Place(parent, BuildLakesideScene.Oak, BuildLakesideScene.OakMesh, pos, size, yaw, clearBelow: 1.9f);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 0.2f + size * 0.025f);
                break;
            case "poplar":
                SceneryModels.Place(parent, BuildLakesideScene.Poplar, far ? "PoplarTree001_LOD3" : "PoplarTree001_LOD2", pos, size, yaw, shadows: !far);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 0.2f + size * 0.015f);
                break;
            case "poplarFar": // 奥の列：いちばん軽い LOD
                SceneryModels.Place(parent, BuildLakesideScene.Poplar, "PoplarTree001_LOD3", new Vector3(pos.x, -0.1f, pos.z), size, yaw, shadows: false);
                break;
            case "poplarRow":
                SceneryModels.Place(parent, BuildLakesideScene.Poplar, "PoplarTree001_LOD3", new Vector3(pos.x, -0.1f, pos.z), size, yaw, shadows: false); // 板ではなく立体の木
                break;
            case "bush":
                {
                    int k = new[] { 1, 2, 4 }[pick % 3];
                    SceneryModels.Place(parent, $"Bush/Bush0{k}.FBX", $"Bush0{k}_LOD1", pos, size, yaw, byWidth: true);
                    if (walkable) BuildLakesideScene.Obstacle(parent, pos, size * 0.3f);
                    break;
                }
            case "rock":
                {
                    bool a = pick % 2 == 0;
                    string mesh = far ? "rock_09_LOD3" : a ? "rock_07_LOD2" : "rock_09_LOD2";
                    string model = far || !a ? "Rock/rock_09_1k.fbx" : "Rock/rock_07_1k.fbx";
                    SceneryModels.Place(parent, model, mesh, pos, size, yaw, byWidth: true, centerXZ: true, shadows: !far);
                    if (walkable) BuildLakesideScene.Obstacle(parent, pos, size * 0.42f);
                    break;
                }
            case "reed":
                SceneryModels.Place(parent, Reeds[pick % Reeds.Length], "", new Vector3(pos.x, -0.05f, pos.z), size, yaw, byWidth: true, shadows: false);
                break;
            case "log":
                PlaceLog(parent, pos, size, yaw);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 0.35f);
                break;
            case "stump":
                SceneryModels.Place(parent, "Stump/tree_stump_01_1k.fbx", "", pos, size, yaw, byWidth: true);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, size * 0.42f);
                break;
            case "deadTree":
                ProceduralRuins.Place(parent, kind, new Vector3(pos.x, -0.05f, pos.z), size, yaw, pick);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 0.25f);
                break;
            case "giantTree":
                ProceduralRuins.GiantTree(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, pick);
                if (walkable) BuildLakesideScene.Obstacle(parent, pos, 1.6f * size);
                break;
            case "bridge":
                ProceduralRuins.Bridge(parent, def.id, new Vector3(pos.x, Meadow.Height(pos.x, pos.z) + 3.2f, pos.z), size, yaw);
                break;
            case "lantern":
                ProceduralRuins.Lantern(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size);
                break;
            case "shaft":
                ProceduralRuins.Shaft(parent, new Vector3(pos.x, 3.2f, pos.z), size, yaw);
                break;
            case "chest":
                ProceduralRuins.Chest(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw);
                break;
            case "torii":
                {
                    var tp = new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z);
                    ProceduralWorld.Torii(parent, tp, size, yaw);
                    var q = Quaternion.Euler(0f, yaw, 0f);
                    foreach (float sx in new[] { -2.05f, 2.05f })
                        BuildLakesideScene.Obstacle(parent, pos + q * new Vector3(sx * size, 0f, 0f), 0.3f * size);
                    break;
                }
            case "stoneLantern":
                ProceduralWorld.StoneLantern(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw);
                BuildLakesideScene.Obstacle(parent, pos, 0.22f * size);
                break;
            case "paperLantern":
                ProceduralWorld.PaperLanternPost(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw);
                BuildLakesideScene.Obstacle(parent, pos, 0.2f * size);
                break;
            case "pillar":
                ProceduralRuins.Place(parent, kind, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw, pick);
                break;
            case "arch":
                {
                    ProceduralRuins.Place(parent, kind, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw, pick);
                    var q = Quaternion.Euler(0f, yaw, 0f);
                    foreach (float sx in new[] { -1.5f, 1.5f })
                        BuildLakesideScene.Obstacle(parent, pos + q * new Vector3(sx * size, 0f, 0f), 0.42f * size);
                    break;
                }
                        case "crystal":
                ProceduralWorld.Crystal(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw, pick, walkable);
                break;
            case "iceTemple":
                ProceduralWorld.IceTemple(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), size, yaw, walkable);
                break;
            case "gear":
                ProceduralWorld.Gear(parent, pos, size, yaw, false, Mathf.RoundToInt(pos.x * 3f + pos.z * 5f), false);
                break;
            case "gearUp":
                ProceduralWorld.Gear(parent, new Vector3(pos.x, Meadow.Height(pos.x, pos.z) + size * 0.8f, pos.z), size, yaw, true, Mathf.RoundToInt(pos.x * 3f + pos.z * 5f), walkable);
                break;
            case "tower":
                ProceduralWorld.Tower(parent, pos, size, yaw, walkable);
                break;
            case "town":
                ProceduralWorld.Town(parent, pos, size, yaw, walkable);
                break;
            case "labGate":
                ProceduralWorld.StoneGate(parent, pos, size, yaw, walkable);
                break;
            case "bamboo":
                ProceduralWorld.Bamboo(parent, pos, size, yaw, pick, walkable);
                break;
            case "yokaiHouse":
                ProceduralWorld.YokaiHouse(parent, new Vector3(pos.x, 0f, pos.z), size, yaw, walkable);
                break;
            case "jungleTree":
                ProceduralWorld.JungleTree(parent, pos, size, yaw, pick, walkable);
                break;
            case "causeway":
                ProceduralWorld.Causeway(parent, pos, size, yaw);
                break;
            case "slab":
                ProceduralWorld.Slab(parent, pos, size, yaw, pick);
                break;
            case "tenshu":
                ProceduralWorld.Tenshu(parent, pos, size, yaw);
                break;
            case "fountain":
                ProceduralWorld.Fountain(parent, pos, size, yaw, walkable);
                break;
            case "vines":
                ProceduralWorld.Vines(parent, pos, size, yaw, pick);
                break;
            case "pyramid":
                ProceduralWorld.Pyramid(parent, pos, size, yaw);
                break;
            case "mossRock":
                ProceduralWorld.MossRock(parent, pos, size, yaw);
                break;
            case "orchid":
                ProceduralWorld.Orchid(parent, pos, size, yaw, pick);
                break;
            case "fern":
                ProceduralWorld.Fern(parent, pos, size, yaw, pick);
                break;
            case "magma":
                ProceduralWorld.Magma(parent, pos, size, yaw, pick, walkable);
                break;
            default:
                if (kind.StartsWith("pk:"))
                {   // Asset Store の素材："pk:パック/FBX名|フラグ"  w=幅で大きさを決める g=汚し付き（苔・すす） o=当たり判定 O=広い当たり判定 s=影なし
                    string spec = kind.Substring(3); string flags = ""; int bar = spec.IndexOf('|'); if (bar >= 0) { flags = spec.Substring(bar + 1); spec = spec.Substring(0, bar); }
                    int sl = spec.IndexOf('/'); string pack = spec.Substring(0, sl), fbx = spec.Substring(sl + 1);
                    PackModels.Place(parent, pack, fbx, pos, size, yaw, byWidth: flags.Contains("w"), grime: flags.Contains("g"), tint: flags.Contains("d") ? new Color(0.6f, 0.56f, 0.52f) : flags.Contains("b") ? new Color(3.4f, 3.2f, 3.4f) : (Color?)null, vStretch: flags.Contains("k") ? 1.7f : 1f, shadows: !flags.Contains("s"), maxTex: pack == "Mountain" ? 1024 : 512);
                    if (walkable && flags.Contains("o")) BuildLakesideScene.Obstacle(parent, pos, 0.3f * size);
                    if (walkable && flags.Contains("O")) BuildLakesideScene.Obstacle(parent, pos, 0.45f * size);
                    return;
                }
                if (kind.StartsWith("ruin:") || kind.StartsWith("palm:"))
                {
                    var g = ProceduralRuins.PlaceModel(parent, kind, new Vector3(pos.x, Meadow.Height(pos.x, pos.z) - (kind.StartsWith("ruin:") ? 0.07f : 0f), pos.z), size, yaw);
                    if (kind.StartsWith("ruin:")) BuildLakesideScene.Blob(parent, Mathf.Clamp(size * 2.4f, 1.2f, 4.5f), new Vector3(pos.x, Meadow.Height(pos.x, pos.z), pos.z), BuildLakesideScene.BlobMaterial(), 1f); // 接地の柔らかい影
                    if (walkable && kind.StartsWith("palm:")) BuildLakesideScene.Obstacle(parent, pos, 0.3f);
                    return;
                }
                throw new System.ArgumentException("未知の置物: " + kind);
        }
    }

    // 倒木：長い向きを x にそろえ、元は細いので太さだけ増やす（湖畔の流木と同じ）
    static void PlaceLog(Transform parent, Vector3 pos, float size, float yaw)
    {
        var log = SceneryModels.Place(parent, "Drift/dead_tree_trunk_1k.fbx", "dead_tree_trunk", pos, size, 0f, byWidth: true, centerXZ: true, simplify: 0.09f);
        var logSize = log.GetComponentInChildren<MeshRenderer>().bounds.size;
        var thick = logSize.z > logSize.x ? new Vector3(2.2f, 2.2f, 1f) : new Vector3(1f, 2.2f, 2.2f);
        log.transform.localScale = Vector3.Scale(log.transform.localScale, thick);
        log.transform.rotation = Quaternion.Euler(0f, (logSize.z > logSize.x ? 82f : -8f) + yaw * 0.1f, 0f);
    }

    // 歩ける範囲の外側に壁を置く（CharacterController の半径ぶん外）。出口の Trigger は RegionBuild が重ねる
    static void BuildBounds(Transform parent, RegionDef def)
    {
        float cz = (def.minZ + def.maxZ) / 2f, depth = def.maxZ - def.minZ + 2f, width = def.maxX - def.minX + 4f, cx = (def.minX + def.maxX) / 2f;
        BuildLakesideScene.Wall(parent, new Vector3(def.minX - 0.8f, 1f, cz), new Vector3(1f, 2f, depth));
        BuildLakesideScene.Wall(parent, new Vector3(def.maxX + 0.8f, 1f, cz), new Vector3(1f, 2f, depth));
        BuildLakesideScene.Wall(parent, new Vector3(cx, 1f, def.maxZ + 0.8f), new Vector3(width, 2f, 1f));
        BuildLakesideScene.Wall(parent, new Vector3(cx, 1f, def.minZ - 0.8f), new Vector3(width, 2f, 1f));
    }

    // 漂う光（ホタル／雪のきらめき）。ホタルと同じ仕組みで漂わせる
    static void BuildMotes(RegionDef def)
    {
        if (def.motes <= 0) return;
        var mat = BuildLakesideScene.Additive(def.id + "Mote", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), Color.white);
        var root = new GameObject("Motes");
        var fireflies = root.AddComponent<Fireflies>();
        BuildLakesideScene.Set(fireflies, "color", p => p.colorValue = def.moteColor);
        var mesh = BuildLakesideScene.QuadMesh(false);
        var rng = new System.Random(def.id.GetHashCode() & 0xffff);
        for (int i = 0; i < def.motes; i++)
        {
            var pos = new Vector3(
                Mathf.Lerp(def.minX, def.maxX, (float)rng.NextDouble()),
                Mathf.Lerp(0.4f, 2.4f, (float)rng.NextDouble()),
                Mathf.Lerp(def.minZ, def.maxZ + 2f, (float)rng.NextDouble()));
            var go = BuildLakesideScene.MeshObject(root.transform, "Mote", mesh, mat, false, false);
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * (def.snow ? 0.12f : 0.34f);
        }
    }

    static Material BuildSeaMaterial(Material mat, RegionDef def)
    {
        mat.SetFloat("_Soft", def.soft);
        return BuildLakesideScene.Save(mat, "SeaGround");
    }

    // 足跡：歩いた所に残り、時間がたつと薄れて消える（雪は青みの影、砂は湿った暗い色）
    static void BuildFootprints(RegionDef def)
    {
        if (string.IsNullOrEmpty(def.footprint)) return;
        bool snow = def.footprint == "snow";
        var mat = new Material(Shader.Find("NONO/Decal"));
        var go = new GameObject("Footprints");
        var fp = go.AddComponent<Footprints>();
        BuildLakesideScene.Set(fp, "material", p => p.objectReferenceValue = BuildLakesideScene.Save(mat, "Footprint" + def.footprint));
        BuildLakesideScene.Set(fp, "color", p => p.colorValue = snow ? new Color(0.36f, 0.42f, 0.64f, 0.70f) : new Color(0.30f, 0.22f, 0.15f, 0.62f));
        BuildLakesideScene.Set(fp, "life", p => p.floatValue = snow ? 16f : 12f);
        BuildLakesideScene.Set(fp, "shoreOnly", p => p.boolValue = def.kind == "sea");
    }

    // ---------- 巨大なゴーレムと龍（地方ごとに素材と現れ方が違う。動きは Golem.cs / EasternDragon.cs） ----------
    static Material GolemLit(string name, string tex, Color tint, float smooth = 0f)
    {
        var m = BuildLakesideScene.Lit(name, string.IsNullOrEmpty(tex) ? null : BuildLakesideScene.Tex(tex, true, FilterMode.Bilinear), tint);
        if (smooth > 0f) { m.SetFloat("_Smoothness", smooth); m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_SpecularHighlights", 1f); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material GolemGlow(string name, Color baseColor, Color emission)
    {
        var m = BuildLakesideScene.Lit(name, null, baseColor);
        m.SetColor("_EmissionColor", emission); m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        return m;
    }

    internal static AnimationClip ClipOf(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi != null && !mi.importAnimation) { mi.importAnimation = true; mi.SaveAndReimport(); }   // 取り込み直後はアニメが無効になっていることがある
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is AnimationClip c && !c.name.StartsWith("__preview__")) return c;
        Debug.LogWarning("アニメが見つかりません: " + path); return null;
    }

    // 龍・ミノタウロス（Asset Store のモデル）。動きは ModelCreature.cs
    static bool BuildCreature(RegionDef def)
    {
        const string D = "Assets/ThirdParty/Creatures/FourEvilDragonsHP/", M = "Assets/ThirdParty/Creatures/minotaur1/";
        string fbx, tex, idle = null, move = null, fast = null, takeOff = null, land = null; CreatureMode mode; float size = 7.5f; bool byHeight = false, cracks = false, walks = false; var tint = Color.white;
        var area = new Vector4(def.minX + 3f, def.maxX - 3f, def.maxZ + 1.8f, def.maxZ + 5.0f); var emerge = new Vector2(def.maxX - 4f, def.maxZ + 1.0f);
        switch (def.golem)
        {
            case "dragon":   // 天嶺の霊峰：空を周回
                fbx = D + "Mesh/DragonSoulEaterMesh.fbx"; tex = D + "Texture/DragonSoulEater/GreenHP.png"; mode = CreatureMode.FlyCircuit;
                idle = D + "Animations/DragonSoulEater/Idle.fbx"; move = D + "Animations/DragonSoulEater/Fly Forward.fbx"; fast = D + "Animations/DragonSoulEater/Fly Glide.fbx"; break;
            case "fox":      // 妖怪の里：東の地面から現れて飛び立つ
                fbx = D + "Mesh/DragonTerrorBringerMesh.fbx"; tex = D + "Texture/DragonTerrorBringer/purpleHP.png"; mode = CreatureMode.EmergeFly;
                idle = D + "Animations/DragonTerrorBringer/idle01.fbx"; move = D + "Animations/DragonTerrorBringer/FlyForward.fbx"; fast = D + "Animations/DragonTerrorBringer/FlyGlide.fbx"; takeOff = D + "Animations/DragonTerrorBringer/TakeOff.fbx"; break;
            case "griffon":  // 大溪谷：空から降りて着地
                fbx = D + "Mesh/DragonUsurperMesh.fbx"; tex = D + "Texture/DragonUsurper/RedHP.png"; mode = CreatureMode.FlyLand; area = new Vector4(-6f, 6f, def.maxZ + 0.5f, def.maxZ + 2.5f);
                idle = D + "Animations/DragonUsurper/idle01.fbx"; move = D + "Animations/DragonUsurper/FlyForward.fbx"; land = D + "Animations/DragonUsurper/Land.fbx"; break;
            case "ice":      // 氷河：氷が割れて出てきて、歩く
                fbx = "PG:B:ice"; tex = null; mode = CreatureMode.Ground; cracks = true; size = 10f; byHeight = true; break;   // 先のとがった氷の柱でできた氷のゴーレム（前回の2倍、10m）
            case "sand":     // 灼砂の砂漠：砂の中から石柱のゴーレム（15m）が現れる。歩き回らず、砂が体から舞い落ちる
                fbx = "PG:B:orig"; tex = null; mode = CreatureMode.Ground; size = 15f; byHeight = true; area = new Vector4(-14f, 14f, 5.0f, 8.2f); break;
            case "golemblack":   // 黄昏の地：黒い石のゴーレムが歩く
                fbx = "PG:C:black"; tex = null; mode = CreatureMode.Ground; size = 7f; byHeight = true; walks = true; area = new Vector4(def.minX + 2f, def.maxX - 2f, -2.5f, 8.0f); break;
            case "golemwhite":   // 機械遺跡：白い石のゴーレムが歩く
                fbx = "PG:A:white"; tex = null; mode = CreatureMode.Ground; size = 6f; byHeight = true; walks = true; area = new Vector4(def.minX + 3f, def.maxX - 3f, 1.0f, def.maxZ + 2.5f); break;
            case "golemlava":    // 紅蓮の火山：溶岩の模様のゴーレム（15m）が歩く
                fbx = "PG:A:orig"; tex = null; mode = CreatureMode.Ground; size = 15f; byHeight = true; walks = true; area = new Vector4(-12f, 13f, 2.0f, 6.5f); break;
            case "snow":     // 白嶺の雪山：白い石柱のゴーレム（設計図 C・白）が歩く
                fbx = "PG:C:white"; tex = null; mode = CreatureMode.Ground; size = 5f; byHeight = true; walks = true; area = new Vector4(def.minX + 3f, def.maxX - 3f, 0.8f, def.maxZ + 1.4f); break;
            case "beast": case "wood": case "lava": case "machine":   // ゴーレムは、どの地方もミノタウロス（体色は、そのままと、赤と、終末の大地のこげ茶）
                fbx = M + "Base mesh/minotaur1.fbx"; tex = M + "Textures/t_minotaur1_AlbedoTransparency.png"; mode = CreatureMode.Ground; size = def.golem == "beast" ? 10f : 4.5f; byHeight = true; walks = def.golem != "sand" && def.golem != "lava";
                if (def.golem == "beast") tint = new Color(0.52f, 0.34f, 0.24f);                       // こげ茶
                else if (def.golem == "lava" || def.golem == "machine") tint = new Color(1.7f, 0.42f, 0.38f); // 赤
                if (def.golem == "sand") area = new Vector4(-14f, 14f, 5.0f, 8.2f);
                if (def.golem == "snow") area = new Vector4(def.minX + 3f, def.maxX - 3f, 0.8f, def.maxZ + 1.4f);
                if (def.golem == "wood") area = new Vector4(def.minX + 1.5f, def.maxX - 1.5f, -5.0f, def.maxZ + 1.5f);
                if (def.golem == "lava") area = new Vector4(-12f, 13f, 2.0f, 6.5f);
                if (def.golem == "machine") area = new Vector4(def.minX + 3f, def.maxX - 3f, 1.0f, def.maxZ + 2.5f);
                idle = M + "Animations/minotaur1@idle.fbx"; move = M + "Animations/minotaur1@walk_forward.fbx"; break;
            default: return false;
        }
        if (fbx.StartsWith("PG:"))
        {
            // Asset の部品（柱・岩）を組み合わせたゴーレム。PG:設計図(A/B/C):色(orig/white/black/ice)
            var pgp = fbx.Split(':'); char design = pgp[1][0]; string pgv = pgp[2]; bool iceG = pgv == "ice", stoneG = fbx == "PG:B:orig";
            var ip = PartGolem.Build(design, pgv);
            var igo = new GameObject("Creature"); var imc = igo.AddComponent<ModelCreature>();
            BuildLakesideScene.Set(imc, "modelPrefab", p => p.objectReferenceValue = ip);
            BuildLakesideScene.Set(imc, "mode", p => p.enumValueIndex = (int)mode);
            BuildLakesideScene.Set(imc, "targetSize", p => p.floatValue = size);
            BuildLakesideScene.Set(imc, "sizeByHeight", p => p.boolValue = true);
            BuildLakesideScene.Set(imc, "cracks", p => p.boolValue = iceG);
            BuildLakesideScene.Set(imc, "startsWalking", p => p.boolValue = walks);
            BuildLakesideScene.Set(imc, "shedSand", p => p.boolValue = stoneG);
            BuildLakesideScene.Set(imc, "stayPut", p => p.boolValue = stoneG);
            BuildLakesideScene.Set(imc, "area", p => p.vector4Value = area);
            BuildLakesideScene.Set(imc, "emergeAt", p => p.vector2Value = emerge);
            return true;
        }
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (prefab == null) { Debug.LogWarning("モデルが見つかりません: " + fbx); return false; }
        bool mino = fbx.Contains("minotaur1");
        var body = GolemLit("Creature_" + def.id, tex, tint, 0.2f);
        body.SetFloat("_Cull", 0f); body.SetFloat("_Smoothness", mino ? 0.15f : 0.25f);
        if (mino) { body.SetTexture("_BumpMap", BuildLakesideScene.LinearTex(M + "Textures/t_minotaur1_Normal.png")); body.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(body);
        var mats = new System.Collections.Generic.List<Material> { body };
        if (mino) mats.Add(GolemLit("Creature_axe", M + "Textures/t_minotaur1_axe_AlbedoTransparency.png", Color.white, 0.3f));
        var go = new GameObject("Creature"); var mc = go.AddComponent<ModelCreature>();
        BuildLakesideScene.Set(mc, "modelPrefab", p => p.objectReferenceValue = prefab);
        BuildLakesideScene.Set(mc, "mats", p => { p.arraySize = mats.Count; for (int i = 0; i < mats.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = mats[i]; });
        BuildLakesideScene.Set(mc, "idleClip", p => p.objectReferenceValue = ClipOf(idle));
        BuildLakesideScene.Set(mc, "moveClip", p => p.objectReferenceValue = ClipOf(move));
        BuildLakesideScene.Set(mc, "fastClip", p => p.objectReferenceValue = ClipOf(fast));
        BuildLakesideScene.Set(mc, "takeOffClip", p => p.objectReferenceValue = ClipOf(takeOff));
        BuildLakesideScene.Set(mc, "landClip", p => p.objectReferenceValue = ClipOf(land));
        BuildLakesideScene.Set(mc, "mode", p => p.enumValueIndex = (int)mode);
        BuildLakesideScene.Set(mc, "targetSize", p => p.floatValue = size);
        BuildLakesideScene.Set(mc, "sizeByHeight", p => p.boolValue = byHeight);
        BuildLakesideScene.Set(mc, "cracks", p => p.boolValue = cracks);
        BuildLakesideScene.Set(mc, "startsWalking", p => p.boolValue = walks);
        BuildLakesideScene.Set(mc, "area", p => p.vector4Value = area);
        BuildLakesideScene.Set(mc, "emergeAt", p => p.vector2Value = emerge);
        return true;
    }

    // 海の底の海の渦：水面に渦巻の絵を二重に重ね、逆向きにゆっくり回す
    static void BuildWhirlpool(Transform root)
    {
        // 渦潮：暗い穴と、逆向きに回る二重の白い渦（中心ほど速い）
        var tex = BuildLakesideScene.Tex(BuildLakesideScene.Env + "swirl2.png", false, FilterMode.Bilinear);
        var big = BuildLakesideScene.Additive("SwirlBig", tex, new Color(0.8f, 0.95f, 1f, 1f));
        var small = BuildLakesideScene.Additive("SwirlSmall", tex, new Color(0.65f, 0.88f, 1f, 1f));
        var coreMat = new Material(Shader.Find("Sprites/Default")); coreMat.SetTexture("_MainTex", BuildLakesideScene.Tex(BuildLakesideScene.Env + "whirl_core.png", false, FilterMode.Bilinear));
        coreMat = BuildLakesideScene.Save(coreMat, "WhirlCore");
        var c0 = new Vector3(-5f, -0.1f, 9.5f);
        foreach (var (y, sz, mat, dps) in new[] { (-0.105f, 9f, coreMat, 0f), (-0.1f, 15f, big, -26f), (-0.09f, 8.5f, small, 52f) })
        {
            var holder = new GameObject("Whirlpool").transform; holder.SetParent(root, false); holder.position = new Vector3(c0.x, y, c0.z);
            if (dps != 0f) { var sp = holder.gameObject.AddComponent<Spin>(); BuildLakesideScene.Set(sp, "degreesPerSecond", p => p.floatValue = dps); }
            var q = BuildLakesideScene.MeshObject(holder, "Swirl", BuildLakesideScene.QuadMesh(false), mat, false, false);
            q.transform.localPosition = Vector3.zero; q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); q.transform.localScale = new Vector3(sz, sz, 1f);
        }
    }

    static void BuildGolem(RegionDef def)
    {
        if (BuildCreature(def)) return;
        const string TP = "Assets/ThirdParty/";
        if (def.golem == "dragon")
        {
            var dgo = new GameObject("EasternDragon"); var dr = dgo.AddComponent<EasternDragon>();
            var body = GolemLit("DragonBody", null, Color.white, 0.35f);
            var mane = GolemLit("DragonMane", null, new Color(0.95f, 0.72f, 0.22f), 0.25f);
            var horn = GolemLit("DragonHorn", null, new Color(0.96f, 0.93f, 0.82f), 0.2f);
            var eye = GolemGlow("DragonEye", new Color(0.3f, 0.05f, 0.03f), new Color(1f, 0.25f, 0.12f) * 3f);
            BuildLakesideScene.Set(dr, "bodyMat", p => p.objectReferenceValue = body);
            BuildLakesideScene.Set(dr, "maneMat", p => p.objectReferenceValue = mane);
            BuildLakesideScene.Set(dr, "hornMat", p => p.objectReferenceValue = horn);
            BuildLakesideScene.Set(dr, "eyeMat", p => p.objectReferenceValue = eye);
            return;
        }
        if (def.golem == "griffon")
        {
            var ggo = new GameObject("Griffon"); var gr = ggo.AddComponent<Griffon>();
            var fur = GolemLit("GriffonFur", null, new Color(0.72f, 0.5f, 0.24f), 0.15f);
            var fea = GolemLit("GriffonFeather", null, new Color(0.93f, 0.9f, 0.8f), 0.2f);
            var wing = GolemLit("GriffonWing", null, new Color(0.55f, 0.36f, 0.17f), 0.2f);
            var beak = GolemLit("GriffonBeak", null, new Color(0.95f, 0.75f, 0.2f), 0.3f);
            var geye = GolemGlow("GriffonEye", new Color(0.4f, 0.25f, 0.03f), new Color(1f, 0.7f, 0.1f) * 2.5f);
            BuildLakesideScene.Set(gr, "furMat", p => p.objectReferenceValue = fur); BuildLakesideScene.Set(gr, "featherMat", p => p.objectReferenceValue = fea);
            BuildLakesideScene.Set(gr, "wingMat", p => p.objectReferenceValue = wing); BuildLakesideScene.Set(gr, "beakMat", p => p.objectReferenceValue = beak);
            BuildLakesideScene.Set(gr, "eyeMat", p => p.objectReferenceValue = geye);
            BuildLakesideScene.Set(gr, "area", p => p.vector4Value = new Vector4(-9f, 9f, def.maxZ + 2f, def.maxZ + 4.5f));
            return;
        }
        if (def.golem == "fox")
        {
            var fgo = new GameObject("NineTailedFox"); var fx = fgo.AddComponent<NineTailedFox>();
            var fur = GolemLit("FoxFur", null, new Color(1f, 0.97f, 0.9f), 0.1f);
            var gold = GolemLit("FoxGold", null, new Color(0.96f, 0.72f, 0.28f), 0.2f);
            var fdark = GolemLit("FoxDark", null, new Color(0.08f, 0.06f, 0.07f));
            var fire = GolemGlow("FoxFire", new Color(0.2f, 0.4f, 0.8f), new Color(0.35f, 0.7f, 1.0f) * 3.5f);
            var feye = GolemGlow("FoxEye", new Color(0.4f, 0.1f, 0.05f), new Color(1f, 0.35f, 0.15f) * 3f);
            BuildLakesideScene.Set(fx, "furMat", p => p.objectReferenceValue = fur); BuildLakesideScene.Set(fx, "goldMat", p => p.objectReferenceValue = gold);
            BuildLakesideScene.Set(fx, "darkMat", p => p.objectReferenceValue = fdark); BuildLakesideScene.Set(fx, "fireMat", p => p.objectReferenceValue = fire);
            BuildLakesideScene.Set(fx, "eyeMat", p => p.objectReferenceValue = feye);
            return;
        }
        if (def.golem == "hand")
        {
            var hgo = new GameObject("EarthHand"); var eh = hgo.AddComponent<EarthHand>();
            var earth = GolemLit("EarthHand", "Assets/ThirdParty/" + def.groundDiffuse, new Color(0.85f, 0.62f, 0.5f));
            var dark = GolemLit("EarthHandDark", null, new Color(0.12f, 0.08f, 0.07f));
            BuildLakesideScene.Set(eh, "size", p => p.floatValue = 0.4f); BuildLakesideScene.Set(eh, "at", p => p.vector2Value = new Vector2(-5.0f, 3.0f));
            BuildLakesideScene.Set(eh, "earthMat", p => p.objectReferenceValue = earth); BuildLakesideScene.Set(eh, "darkMat", p => p.objectReferenceValue = dark);
            return;
        }
        Material main, accent = null, extra = null, glow;
        GolemKind kind; float size; var area = new Vector4(def.minX + 3f, def.maxX - 3f, def.maxZ + 1.8f, def.maxZ + 5.0f);
        if (def.golem == "snow") area = new Vector4(def.minX + 3f, def.maxX - 3f, 0.8f, def.maxZ + 1.4f);   // 雪原の開けた所（森の手前）
        if (def.golem == "wood") area = new Vector4(def.minX + 1.5f, def.maxX - 1.5f, -5.0f, def.maxZ + 1.5f);
        if (def.golem == "machine") area = new Vector4(def.minX + 3f, def.maxX - 3f, 1.0f, def.maxZ + 2.5f); var avoid = Vector3.zero; var formAt = new Vector2(10.5f, 3.6f);
        switch (def.golem)
        {
            case "sand":
                kind = GolemKind.Sand; size = 1.0f; area = new Vector4(-14f, 14f, 5.0f, 8.2f); avoid = new Vector3(def.pool.x, def.pool.y, def.pool.z * 1.2f);
                main = GolemLit("GolemSand", def.groundDiffuse.StartsWith("Assets/") ? def.groundDiffuse : TP + def.groundDiffuse, new Color(1.08f, 0.86f, 0.60f));
                glow = GolemGlow("GolemSandEye", new Color(0.3f, 0.15f, 0.04f), new Color(1.0f, 0.62f, 0.15f) * 3f); break;
            case "ice":
                kind = GolemKind.Ice; size = 0.43f;
                main = GolemLit("GolemIce", "Assets/Art/Env/gtex_ice.jpg", new Color(0.72f, 0.9f, 1.15f), 0.65f);
                accent = GolemLit("GolemIceSpike", "Assets/Art/Env/gtex_ice.jpg", new Color(0.85f, 0.97f, 1.3f), 0.8f);
                glow = GolemGlow("GolemIceEye", new Color(0.1f, 0.2f, 0.3f), new Color(0.5f, 0.9f, 1f) * 3f); break;
            case "lava":
                kind = GolemKind.Lava; size = 0.87f; area = new Vector4(-12f, 13f, 2.0f, 6.5f);
                main = GolemLit("GolemLava", TP + "Rock/rock_09_diff_1k.jpg", new Color(0.42f, 0.34f, 0.32f));
                main.SetColor("_EmissionColor", Color.white); main.EnableKeyword("_EMISSION"); main.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                accent = GolemGlow("GolemLavaCore", new Color(0.5f, 0.12f, 0.02f), new Color(1.0f, 0.45f, 0.08f) * 2.0f);
                glow = GolemGlow("GolemLavaEye", new Color(0.5f, 0.3f, 0.05f), new Color(1.0f, 0.85f, 0.3f) * 3f);
                if (def.river != null && def.river.Length > 1) { var rp = def.river[1]; formAt = new Vector2(rp.x, rp.y); }
                break;
            case "snow":
                kind = GolemKind.Snow; size = 0.43f;
                main = GolemLit("GolemSnow", TP + "Snow/snow_02_diff_1k.jpg", new Color(1.05f, 1.08f, 1.2f));
                accent = GolemLit("GolemSnowTwig", TP + "Oak/barkOak001.png", new Color(0.35f, 0.26f, 0.2f));
                extra = GolemLit("GolemSnowCarrot", null, new Color(0.92f, 0.32f, 0.1f));
                glow = GolemLit("GolemSnowCoal", null, new Color(0.04f, 0.04f, 0.05f)); break;
            case "wood":
                kind = GolemKind.Wood; size = 0.6f;
                main = GolemLit("GolemWood", TP + "Oak/barkOak001.png", new Color(0.85f, 0.74f, 0.62f));
                accent = GolemLit("GolemWoodMoss", TP + "Rock/rock_moss_set_02_diff_1k.jpg", new Color(0.7f, 0.9f, 0.6f));
                extra = GolemLit("GolemWoodLeaf", null, new Color(0.22f, 0.52f, 0.16f));
                glow = GolemGlow("GolemWoodEye", new Color(0.4f, 0.25f, 0.05f), new Color(1.0f, 0.7f, 0.2f) * 3f); break;
            case "beast":
                kind = GolemKind.Beast; size = 0.52f;
                main = GolemLit("GolemBeast", TP + "Wasteland/dry_ground_rocks_diff_1k.jpg", new Color(0.13f, 0.11f, 0.11f));
                accent = GolemLit("GolemBeastHorn", null, new Color(0.78f, 0.72f, 0.58f), 0.3f);
                extra = GolemLit("GolemBeastRing", null, new Color(0.9f, 0.7f, 0.2f), 0.5f);
                glow = GolemGlow("GolemBeastEye", new Color(0.3f, 0.03f, 0.02f), new Color(1f, 0.15f, 0.08f) * 3.5f); break;
            default: // machine
                kind = GolemKind.Machine; size = 0.7f;
                main = GolemLit("GolemMachine", TP + "Altar/Trim_Sheet_Diffuse.jpg", new Color(1.0f, 0.68f, 0.38f), 0.3f);
                accent = GolemLit("GolemMachineSteel", TP + "Altar/Trim_Sheet_Diffuse.jpg", new Color(0.6f, 0.64f, 0.7f), 0.3f);
                extra = GolemLit("GolemMachineGear", TP + "Altar/Trim_Sheet_Diffuse.jpg", new Color(0.85f, 0.55f, 0.25f), 0.35f);
                glow = GolemGlow("GolemMachineEye", new Color(0.3f, 0.05f, 0.03f), new Color(1f, 0.25f, 0.1f) * 3.5f); break;
        }
        var go = new GameObject("Golem"); var g = go.AddComponent<Golem>();
        BuildLakesideScene.Set(g, "kind", p => p.enumValueIndex = (int)kind);
        BuildLakesideScene.Set(g, "size", p => p.floatValue = size);
        BuildLakesideScene.Set(g, "area", p => p.vector4Value = area);
        BuildLakesideScene.Set(g, "avoid", p => p.vector3Value = avoid);
        BuildLakesideScene.Set(g, "formAt", p => p.vector2Value = formAt);
        BuildLakesideScene.Set(g, "mainMat", p => p.objectReferenceValue = main);
        if (accent != null) BuildLakesideScene.Set(g, "accentMat", p => p.objectReferenceValue = accent);
        if (extra != null) BuildLakesideScene.Set(g, "extraMat", p => p.objectReferenceValue = extra);
        BuildLakesideScene.Set(g, "glowMat", p => p.objectReferenceValue = glow);
    }

    static Color DustColor(string golem) => golem == "ice" ? new Color(0.88f, 0.96f, 1f, 0.9f) : golem == "lava" ? new Color(0.38f, 0.32f, 0.30f, 0.6f)
        : golem == "wood" ? new Color(0.52f, 0.44f, 0.30f, 0.5f) : new Color(0.62f, 0.60f, 0.56f, 0.55f);

    // 雪・砂のふかふか（歩くと粉が舞う）と砂嵐
    static void BuildFluff(RegionDef def)
    {
        var mat = BuildLakesideScene.Save(new Material(Shader.Find("NONO/Puff")), "PuffMat");
        bool golemDust = !string.IsNullOrEmpty(def.golem) && def.golem != "dragon";
        if ((!string.IsNullOrEmpty(def.footprint) && def.kind == "land") || golemDust)
        {
            bool snow = def.footprint == "snow";
            var go = new GameObject("WalkPuffs"); var fx = go.AddComponent<FluffFx>();
            BuildLakesideScene.Set(fx, "material", p => p.objectReferenceValue = mat);
            BuildLakesideScene.Set(fx, "mode", p => p.enumValueIndex = 0);
            BuildLakesideScene.Set(fx, "color", p => p.colorValue = snow ? new Color(1f, 1f, 1f, 0.95f) : def.footprint == "sand" ? new Color(0.82f, 0.70f, 0.50f, 0.55f) : DustColor(def.golem));
        }
        if (def.sandstorm)
        {
            var go = new GameObject("SandStorm"); var fx = go.AddComponent<FluffFx>();
            BuildLakesideScene.Set(fx, "material", p => p.objectReferenceValue = mat);
            BuildLakesideScene.Set(fx, "mode", p => p.enumValueIndex = 1);
            BuildLakesideScene.Set(fx, "color", p => p.colorValue = new Color(0.93f, 0.80f, 0.55f, 1f));
            BuildLakesideScene.Set(fx, "hazeColor", p => p.colorValue = new Color(0.86f, 0.70f, 0.44f, 1f));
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

    // ---------- 群青の海：湖と同じ水辺（岸の地面・水面・映り込む遠景）に、海の置物を置く ----------
    static void BuildSea(Transform root, RegionDef def)
    {
        var mat = new Material(Shader.Find("NONO/ShoreGround"));
        string diff = def.marsh ? "Assets/ThirdParty/ForestFloor/forest_leaves_02_diff_1k.jpg" : "Assets/ThirdParty/Ground/gravelly_sand_diff_1k.jpg";
        string nor = def.marsh ? "Assets/ThirdParty/ForestFloor/forest_leaves_02_nor_gl_1k.jpg" : "Assets/ThirdParty/Ground/gravelly_sand_nor_gl_1k.jpg";
        mat.SetTexture("_GrassMap", BuildLakesideScene.Tex(diff, true, FilterMode.Bilinear));
        mat.SetTexture("_SandMap", BuildLakesideScene.Tex(diff, true, FilterMode.Bilinear));
        mat.SetTexture("_SandNormal", BuildLakesideScene.LinearTex(nor));
        BuildLakesideScene.MeshObject(root, "Ground", BuildLakesideScene.ShoreMesh(), BuildSeaMaterial(mat, def), false, true);
        BuildLakesideScene.BuildWater(root);
        BuildLakesideScene.BuildBackdrop(root);

        var rng = new System.Random(31);
        float Next(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        // 岸の岩（大小）
        var rocks = new Vector3(-6.2f, 0f, -2.6f);
        SceneryModels.Place(root, "Rock/rock_07_1k.fbx", "rock_07_LOD2", rocks, 2.3f, 25f, byWidth: true, centerXZ: true);
        SceneryModels.Place(root, "Rock/rock_09_1k.fbx", "rock_09_LOD2", rocks + new Vector3(1.1f, -0.05f, -0.5f), 1.2f, 140f, byWidth: true, centerXZ: true);
        SceneryModels.Place(root, "Rock/rock_09_1k.fbx", "rock_09_LOD2", rocks + new Vector3(-1.0f, 0f, -0.6f), 1.0f, 260f, byWidth: true, centerXZ: true);
        BuildLakesideScene.Obstacle(root, rocks, 1.0f);
        BuildLakesideScene.Obstacle(root, rocks + new Vector3(1.1f, 0f, -0.5f), 0.55f);
        BuildLakesideScene.Obstacle(root, rocks + new Vector3(-1.0f, 0f, -0.6f), 0.5f);
        var rocks2 = new Vector3(9.5f, 0f, 1.2f);
        SceneryModels.Place(root, "Rock/rock_07_1k.fbx", "rock_07_LOD2", rocks2, 1.5f, 80f, byWidth: true, centerXZ: true);
        BuildLakesideScene.Obstacle(root, rocks2, 0.65f);
        // 流木
        PlaceLog(root, new Vector3(2.4f, 0f, 2.5f), 1.45f, 0f);
        BuildLakesideScene.Obstacle(root, new Vector3(2.8f, 0f, 2.5f), 0.3f);
        BuildLakesideScene.Obstacle(root, new Vector3(2.0f, 0f, 2.5f), 0.3f);
        // 岸の木（柳の代わりに細い木を数本）
        foreach (var t in def.id == "gunjou" ? new Vector2[0] : new[] { new Vector2(-13.5f, 1.2f), new Vector2(13.4f, -1.2f), new Vector2(15.6f, 2.0f) }) // 群青の海は砂地に木を植えない
        {
            SceneryModels.Place(root, BuildLakesideScene.Poplar, "PoplarTree001_LOD2", new Vector3(t.x, 0f, t.y), Next(4.4f, 5.6f), Next(0f, 360f), denseLeaves: true);
            BuildLakesideScene.Obstacle(root, new Vector3(t.x, 0f, t.y), 0.3f);
        }
        // 波打ち際の葦
        for (float x = -17f; x <= 18f; x += Next(1.8f, 3.6f))
        {
            int clump = rng.Next(1, 4);
            for (int j = 0; j < clump; j++)
            {
                float rx = x + j * 0.3f;
                SceneryModels.Place(root, Reeds[rng.Next(Reeds.Length)], "", new Vector3(rx, -0.1f, Shore.WaterLine(rx) + Next(-0.2f, 0.15f)), Next(0.6f, 1.1f), Next(0f, 360f), byWidth: true, shadows: false);
            }
        }
        BuildLakesideScene.BuildPebbles(root);
        if (def.marsh)
        {
            BuildScatter(root, def);
            BuildMotes(def);
            // 水辺の葦をさらに濃く（岸の近くだけ）
            for (float x = -17f; x <= 18f; x += Next(0.7f, 1.5f))
                for (int j = 0, n = rng.Next(2, 5); j < n; j++)
                {
                    float rx = x + j * 0.25f;
                    SceneryModels.Place(root, Reeds[rng.Next(Reeds.Length)], "", new Vector3(rx, -0.1f, Shore.WaterLine(rx) + Next(-0.5f, 0.2f)), Next(0.9f, 1.6f), Next(0f, 360f), byWidth: true, shadows: false);
                }
        }

        if (def.id == "umisoko") BuildWhirlpool(root);
        // 壁と浅瀬（z 2.05 より奥は水に入る）
        BuildBounds(root, def);
        var shallow = new GameObject("ShallowWater") { tag = "ShallowWater" };
        shallow.transform.SetParent(root);
        var box = shallow.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3((def.minX + def.maxX) / 2f, 0.5f, 3.05f);
        box.size = new Vector3(def.maxX - def.minX + 2f, 1f, 2f);
    }
}
