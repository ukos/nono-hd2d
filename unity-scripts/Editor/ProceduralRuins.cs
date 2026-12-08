using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 終末の大地の手作りモデル：枯れ木・崩れたアーチ・折れた柱・毒の池。ビルド時に計算で作り、Generated に保存する。
public static class ProceduralRuins
{
    class Mb
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>();
        // 先細りの角柱（sides=4 なら箱）。a→b、半径 ra→rb
        public void Frustum(Vector3 a, Vector3 b, float ra, float rb, int sides, float twist = 0f)
        {
            Vector3 d = (b - a).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u);
            int s0 = v.Count;
            float len = (b - a).magnitude;
            for (int i = 0; i <= sides; i++)
            {
                float ang = (i % sides) * Mathf.PI * 2f / sides + twist;
                Vector3 r = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                v.Add(a + r * ra); uv.Add(new Vector2(i * 0.5f, 0f));
                v.Add(b + r * rb); uv.Add(new Vector2(i * 0.5f, len * 0.5f));
            }
            for (int i = 0; i < sides; i++)
            {
                int k = s0 + i * 2;
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); // 表向き（時計回り）
            }
            // 上下のふた
            int ca = v.Count; v.Add(a); uv.Add(Vector2.zero); int cb = v.Count; v.Add(b); uv.Add(Vector2.zero);
            for (int i = 0; i < sides; i++)
            {
                int k = s0 + i * 2;
                t.AddRange(new[] { ca, k + 2, k, cb, k + 1, k + 3 });
            }
        }
        public Mesh ToMesh(string name)
        {
            var m = new Mesh { vertices = v.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            string path = $"{BuildLakesideScene.Gen}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    // 枯れ木：幹から枝分かれを再帰で作る（同じ seed なら同じ形）
    static Mesh DeadTree(int seed)
    {
        var rng = new System.Random(seed);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        var mb = new Mb();
        void Branch(Vector3 p, Vector3 dir, float len, float rad, int depth)
        {
            Vector3 q = p + dir * len;
            mb.Frustum(p, q, rad, rad * 0.62f, 5);
            if (depth == 0 || rad < 0.012f) return;
            int kids = depth == 4 ? 3 : 2;
            for (int i = 0; i < kids; i++)
            {
                Vector3 nd = (dir + new Vector3(R(-0.9f, 0.9f), R(-0.1f, 0.55f), R(-0.9f, 0.9f))).normalized;
                if (nd.y < -0.2f) nd.y = -0.2f;
                Branch(p + dir * len * R(0.55f, 1f), nd.normalized, len * R(0.55f, 0.78f), rad * 0.62f, depth - 1);
            }
        }
        Branch(Vector3.zero, (Vector3.up + new Vector3(R(-0.12f, 0.12f), 0, R(-0.12f, 0.12f))).normalized, 1.25f, 0.09f, 4);
        // 根元のふくらみ
        mb.Frustum(new Vector3(0, -0.1f, 0), new Vector3(0, 0.35f, 0), 0.14f, 0.09f, 6);
        return mb.ToMesh("RuinDeadTree" + seed);
    }

    // 崩れたアーチ：2本の柱と半円。ひとつ欠け、片方の柱は途中で折れている
    static Mesh Arch()
    {
        var mb = new Mb();
        float half = 1.5f, h = 3.0f, rr = 0.18f;
        mb.Frustum(new Vector3(-half, -0.1f, 0), new Vector3(-half, h, 0), 0.42f, 0.34f, 4, Mathf.PI / 4f);
        mb.Frustum(new Vector3(half, -0.1f, 0), new Vector3(half, 1.9f, 0.05f), 0.42f, 0.36f, 4, Mathf.PI / 4f + 0.1f);
        mb.Frustum(new Vector3(half, 1.9f, 0.05f), new Vector3(half + 0.15f, 2.15f, 0.05f), 0.30f, 0.14f, 4, 0.5f); // 折れ口
        // 半円の石を並べる（右側の上3つは崩れて無い）
        int n = 9;
        for (int i = 0; i < n; i++)
        {
            if (i >= 6) continue;
            float a0 = Mathf.PI - i * Mathf.PI / n, a1 = Mathf.PI - (i + 1) * Mathf.PI / n;
            var p0 = new Vector3(Mathf.Cos(a0) * half, h + Mathf.Sin(a0) * 1.1f, 0);
            var p1 = new Vector3(Mathf.Cos(a1) * half, h + Mathf.Sin(a1) * 1.1f, 0);
            mb.Frustum(p0, p1, 0.30f, 0.30f, 4, Mathf.PI / 4f);
        }
        // 床に落ちた石
        mb.Frustum(new Vector3(2.0f, 0.1f, 0.6f), new Vector3(2.7f, 0.15f, 0.9f), 0.28f, 0.26f, 4, 0.7f);
        mb.Frustum(new Vector3(2.9f, 0.1f, -0.4f), new Vector3(3.2f, 0.4f, -0.2f), 0.24f, 0.2f, 4, 0.3f);
        return mb.ToMesh("RuinArch");
    }

    // 折れた柱：段の土台と太い胴、ぎざぎざの上端
    static Mesh Pillar()
    {
        var mb = new Mb();
        mb.Frustum(new Vector3(0, -0.1f, 0), new Vector3(0, 0.3f, 0), 0.95f, 0.9f, 4, Mathf.PI / 4f);
        mb.Frustum(new Vector3(0, 0.3f, 0), new Vector3(0, 0.6f, 0), 0.72f, 0.66f, 4, Mathf.PI / 4f);
        mb.Frustum(new Vector3(0, 0.6f, 0), new Vector3(0, 2.6f, 0), 0.5f, 0.44f, 8);
        // ぎざぎざの上端
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.PI * 2f / 5f;
            var b = new Vector3(Mathf.Cos(a) * 0.2f, 2.6f, Mathf.Sin(a) * 0.2f);
            mb.Frustum(b, b + new Vector3(0, 0.12f + 0.14f * (i % 3), 0), 0.2f, 0.07f, 4, a);
        }
        // 倒れた胴
        mb.Frustum(new Vector3(1.0f, 0.3f, 0.5f), new Vector3(2.6f, 0.4f, 1.4f), 0.44f, 0.4f, 8);
        return mb.ToMesh("RuinPillar");
    }

    // 鳥居：2本の柱、笠木、貫
    static Mesh Torii()
    {
        var mb = new Mb();
        foreach (float x in new[] { -1.1f, 1.1f })
            mb.Frustum(new Vector3(x, -0.1f, 0), new Vector3(x * 0.96f, 3.0f, 0), 0.17f, 0.14f, 8);
        mb.Frustum(new Vector3(-1.1f, 2.45f, 0), new Vector3(1.1f, 2.45f, 0), 0.07f, 0.07f, 4, Mathf.PI / 4f);
        mb.Frustum(new Vector3(-1.75f, 3.08f, 0), new Vector3(1.75f, 3.08f, 0), 0.13f, 0.13f, 4, Mathf.PI / 4f);
        mb.Frustum(new Vector3(-1.6f, 3.3f, 0), new Vector3(1.6f, 3.3f, 0), 0.07f, 0.07f, 4, Mathf.PI / 4f);
        return mb.ToMesh("RuinTorii");
    }

    static Material stoneMat, barkMat, woodMat;
    static Material Wood() => woodMat ? woodMat : (woodMat = BuildLakesideScene.Save(BuildLakesideScene.Lit("RuinWood", BuildLakesideScene.Tex("Assets/ThirdParty/Drift/dead_tree_trunk_diff_1k.jpg", true, FilterMode.Bilinear), new Color(1.1f, 0.38f, 0.3f)), "RuinWood"));
    static Material Stone() => stoneMat ? stoneMat : (stoneMat = BuildLakesideScene.Save(BuildLakesideScene.Lit("RuinStone", BuildLakesideScene.Tex("Assets/ThirdParty/Rock/rock_09_diff_1k.jpg", true, FilterMode.Bilinear), new Color(0.62f, 0.48f, 0.46f)), "RuinStone"));
    static Material Bark() => barkMat ? barkMat : (barkMat = BuildLakesideScene.Save(BuildLakesideScene.Lit("RuinBark", BuildLakesideScene.Tex("Assets/ThirdParty/Drift/dead_tree_trunk_diff_1k.jpg", true, FilterMode.Bilinear), new Color(0.34f, 0.27f, 0.27f)), "RuinBark"));

    // ---- 取り込んだ外部モデル（Altar Ruins のトリムシート、ヤシ）----
    static Material altarMat, mossMat, palmMat;
    public static Material AltarMat(bool moss) => Altar(moss);
    static Material Altar(bool moss)
    {
        if (moss ? mossMat : altarMat) return moss ? mossMat : altarMat;
        string n = moss ? "Moss" : "Trim_Sheet";
        var m = BuildLakesideScene.Lit("Altar" + n, BuildLakesideScene.Tex($"Assets/ThirdParty/Altar/{n}_Diffuse.jpg", true, FilterMode.Bilinear), moss ? new Color(2.2f, 2.3f, 1.8f) : new Color(2.3f, 2.05f, 1.9f));
        m.SetTexture("_BumpMap", BuildLakesideScene.LinearTex($"Assets/ThirdParty/Altar/{n}_Normal.jpg"));
        m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
        var saved = BuildLakesideScene.Save(m, "Altar" + n);
        if (moss) mossMat = saved; else altarMat = saved;
        return saved;
    }
    static Material Palm()
    {
        if (palmMat) return palmMat;
        var m = new Material(Shader.Find("NONO/Foliage"));
        m.SetTexture("_BaseMap", BuildLakesideScene.Tex("Assets/ThirdParty/Palm/Palm trees diffuse.png", true, FilterMode.Bilinear));
        m.SetColor("_BaseColor", Color.white); m.SetFloat("_Cutoff", 0.5f); m.SetFloat("_Leaf", 0.7f); m.SetFloat("_Cull", 0f);
        return palmMat = BuildLakesideScene.Save(m, "PalmLeaf");
    }

    // kind: "ruin:Arch_3"（Altar）/ "palm:PalmTreeSingleBended"。size は ruin が元の大きさに対する倍率、palm が高さ[m]
    public static GameObject PlaceModel(Transform parent, string kind, Vector3 pos, float size, float yaw)
    {
        string[] k = kind.Split(':');
        string path = k[0] == "ruin" ? $"Assets/ThirdParty/Altar/{k[1]}.fbx" : $"Assets/ThirdParty/Palm/{k[1]}.FBX";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new System.IO.FileNotFoundException(path);
        var go = (GameObject)Object.Instantiate(prefab, parent);
        go.name = k[1];
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            r.sharedMaterial = k[0] == "ruin" ? Altar(!(k[1].StartsWith("Rubble") || k[1].StartsWith("Stone_slab"))) : Palm();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        var b = new Bounds(); bool first = true;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        float len = k[0] == "palm" ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
        float sc = k[0] == "ruin" ? size : size / Mathf.Max(0.01f, len); // ruin は倍率（1 = 元の大きさ）
        go.transform.localScale = Vector3.one * sc;
        // 底を地面に、中心を pos に
        var nb = new Bounds(); first = true;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { if (first) { nb = r.bounds; first = false; } else nb.Encapsulate(r.bounds); }
        go.transform.position += new Vector3(pos.x - nb.center.x, pos.y - nb.min.y - 0.03f, pos.z - nb.center.z);
        return go;
    }

    // ---- 光る宝箱：箱と丸い蓋、金の縁。弱い発光、暖色の点光源、にじむ光の板 ----
    static Material chestMat;
    public static void Chest(Transform parent, Vector3 pos, float size, float yaw)
    {
        var mb = new Mb();
        mb.Frustum(new Vector3(0, -0.1f, 0), new Vector3(0, 0.5f, 0), 0.6f, 0.6f, 4, Mathf.PI / 4f);       // 箱（正方形の断面）
        var body = mb.ToMesh("RuinChestBody");
        var lid = new Mb();
        for (int i = 0; i < 6; i++)                                                                         // 丸い蓋：横向きの角柱を並べる
        {
            float a0 = Mathf.PI * i / 6f, a1 = Mathf.PI * (i + 1) / 6f;
            var p0 = new Vector3(0f, 0.5f + Mathf.Sin(a0) * 0.22f, Mathf.Cos(a0) * 0.6f);
            var p1 = new Vector3(0f, 0.5f + Mathf.Sin(a1) * 0.22f, Mathf.Cos(a1) * 0.6f);
            lid.Frustum(p0 + Vector3.right * 0.6f, p0 - Vector3.right * 0.6f, 0.06f, 0.06f, 4);
            lid.Frustum(p0, p1, 0.03f, 0.03f, 4);
        }
        mb = null;
        if (!chestMat)
        {
            var m = BuildLakesideScene.Lit("RuinChest", BuildLakesideScene.Tex("Assets/ThirdParty/Drift/dead_tree_trunk_diff_1k.jpg", true, FilterMode.Bilinear), new Color(0.9f, 0.6f, 0.42f));
            m.SetColor("_EmissionColor", new Color(1.3f, 0.75f, 0.28f)); m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            chestMat = BuildLakesideScene.Save(m, "RuinChest");
        }
        var root = new GameObject("Chest").transform;
        root.SetParent(parent, true);
        root.position = pos; root.rotation = Quaternion.Euler(0f, yaw, 0f); root.localScale = Vector3.one * size;
        var g = BuildLakesideScene.MeshObject(root, "Body", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), chestMat, true, true); g.transform.localPosition = new Vector3(0f, 0.25f, 0f); g.transform.localRotation = Quaternion.identity; g.transform.localScale = new Vector3(1.2f, 0.5f, 1.0f);
        var l = BuildLakesideScene.MeshObject(root, "Lid", lid.ToMesh("RuinChestLid"), chestMat, true, true); l.transform.localPosition = Vector3.zero; l.transform.localRotation = Quaternion.identity; l.transform.localScale = Vector3.one;
        var lightGo = new GameObject("ChestLight"); lightGo.transform.SetParent(root, false); lightGo.transform.localPosition = new Vector3(0f, 0.7f, 0f);
        var light = lightGo.AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.7f, 0.35f); light.intensity = 6f; light.range = 4.2f; light.shadows = LightShadows.None;
        var glow = BuildLakesideScene.Additive("RuinChestGlow", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), new Color(1f, 0.7f, 0.35f, 1f));
        var q = BuildLakesideScene.MeshObject(root, "Glow", BuildLakesideScene.QuadMesh(false), glow, false, false);
        q.transform.localPosition = new Vector3(0f, 0.5f, 0f); q.transform.rotation = Quaternion.identity; q.transform.localScale = Vector3.one * 2.4f;
    }

    // 低い霧：地面に沿って広がる、弱い加算の板
    public static void Mist(Transform parent, RegionDef def)
    {
        if (def.mistCount <= 0) return;
        var mat = BuildLakesideScene.Additive(def.id + "Mist", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), def.mist);
        var mesh = BuildLakesideScene.QuadMesh(false);
        var rng = new System.Random(def.id.GetHashCode() & 0xfff);
        var root = new GameObject("Mist").transform; root.SetParent(parent, true);
        for (int i = 0; i < def.mistCount; i++)
        {
            float x = Mathf.Lerp(def.minX - 4f, def.maxX + 4f, (float)rng.NextDouble());
            float z = Mathf.Lerp(def.minZ + 3f, def.maxZ + 7f, (float)rng.NextDouble());
            var go = BuildLakesideScene.MeshObject(root, "Mist", mesh, mat, false, false);
            go.transform.position = new Vector3(x, Meadow.Height(x, z) + Mathf.Lerp(0.5f, 1.1f, (float)rng.NextDouble()), z);
            go.transform.localScale = new Vector3(Mathf.Lerp(5f, 9f, (float)rng.NextDouble()), Mathf.Lerp(1.6f, 2.8f, (float)rng.NextDouble()), 1f);
        }
    }


    // ---- 大森林の巨木の里：巨木、吊り橋、ランタン、光の筋 ----
    static Mesh GiantTree(int seed)
    {
        var mb = new Mb();
        const int Rings = 30, Sides = 28;
        float H = 18f, R = 1.0f;
        var rng = new System.Random(seed);
        float ph = (float)rng.NextDouble() * 6.28f;
        int lobes = 5 + seed % 3;
        for (int i = 0; i <= Rings; i++)
        {
            float y = -0.4f + H * Mathf.Pow(i / (float)Rings, 1.3f);
            float taper = Mathf.Lerp(1.0f, 0.62f, y / H);
            float flare = 1.2f * Mathf.Exp(-Mathf.Max(0f, y) / 1.7f);
            for (int j = 0; j <= Sides; j++)
            {
                float a = (j % Sides) * Mathf.PI * 2f / Sides;
                float lobe = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(a * lobes + ph), 2f);
                float bump = (Mathf.PerlinNoise(a * 2.3f + seed, y * 0.7f) - 0.5f) * 0.28f;
                float r = R * taper * (1f + flare * (0.35f + lobe) + bump);
                mb.v.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r));
                mb.uv.Add(new Vector2(j * 0.35f, y * 0.35f));
            }
        }
        for (int i = 0; i < Rings; i++)
            for (int j = 0; j < Sides; j++)
            {
                int a = i * (Sides + 1) + j, b = a + Sides + 1;
                mb.t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 }); // 表向き（時計回り）
            }
        // 太い枝：幹の途中から斜めに伸ばす
        for (int k = 0; k < 4; k++)
        {
            float a = ph + k * 1.7f, y0 = 7f + k * 2.2f;
            var p0 = new Vector3(Mathf.Cos(a) * 0.8f, y0, Mathf.Sin(a) * 0.8f);
            var p1 = p0 + new Vector3(Mathf.Cos(a) * 3.2f, 1.8f, Mathf.Sin(a) * 3.2f);
            var p2 = p1 + new Vector3(Mathf.Cos(a + 0.4f) * 3.0f, 1.4f, Mathf.Sin(a + 0.4f) * 3.0f);
            mb.Frustum(p0, p1, 0.55f, 0.38f, 8); mb.Frustum(p1, p2, 0.38f, 0.2f, 6);
        }
        return mb.ToMesh("RuinGiantTree" + seed);
    }

    static Material giantMat, plankMat, lanternMat;
    // 巨木の樹皮：足元から高さ 5m ほどまで苔むす（汚し付きの材質）
    static Material GiantBark()
    {
        if (giantMat) return giantMat;
        var m = new Material(Shader.Find("NONO/Grime"));
        m.SetTexture("_MainTex", BuildLakesideScene.Tex("Assets/ThirdParty/Pine/bark01.png", true, FilterMode.Bilinear));
        m.SetColor("_Tint", new Color(0.78f, 0.74f, 0.58f)); m.SetFloat("_Dirt", 0.5f); m.SetFloat("_Moss", 1f); m.SetFloat("_MossH", 5.5f);
        return giantMat = BuildLakesideScene.Save(m, "RuinGiantBark");
    }
    static Material Plank() => plankMat ? plankMat : (plankMat = BuildLakesideScene.Save(BuildLakesideScene.Lit("RuinPlank", BuildLakesideScene.Tex("Assets/ThirdParty/Drift/dead_tree_trunk_diff_1k.jpg", true, FilterMode.Bilinear), new Color(1.2f, 0.95f, 0.7f)), "RuinPlank"));

    public static void GiantTree(Transform parent, Vector3 pos, float size, int pick)
    {
        int s = pick % 3;
        var go = BuildLakesideScene.MeshObject(parent, "GiantTree", Get("giant" + s, () => GiantTree(300 + s)), GiantBark(), true, true);
        go.transform.position = pos; go.transform.localScale = Vector3.one * size;
    }

    // 吊り橋：板、縄の手すり、杭。pos から yaw の向きに length だけ伸びる（見た目だけ）
    public static void Bridge(Transform parent, string id, Vector3 pos, float length, float yaw)
    {
        var mb = new Mb();
        var dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.right; var side = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        float w = 1.5f;
        int n = Mathf.RoundToInt(length / 0.32f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, sag = Mathf.Sin(t * Mathf.PI) * -0.35f;
            var c = pos + dir * (t * length) + Vector3.up * sag;
            mb.Frustum(c - side * (w * 0.5f), c + side * (w * 0.5f), 0.14f, 0.14f, 4, Mathf.PI / 4f);
        }
        for (int k = 0; k <= 8; k++)
        {
            float t = k / 8f, sag = Mathf.Sin(t * Mathf.PI) * -0.35f;
            var c = pos + dir * (t * length) + Vector3.up * sag;
            foreach (float sx in new[] { -1f, 1f })
                mb.Frustum(c + side * (sx * w * 0.5f), c + side * (sx * w * 0.5f) + Vector3.up * 1.0f, 0.07f, 0.06f, 5);
        }
        for (int i = 0; i < n; i += 2)
        {
            float t0 = i / (float)n, t1 = Mathf.Min(1f, (i + 2) / (float)n);
            foreach (float sx in new[] { -1f, 1f })
            {
                var a = pos + dir * (t0 * length) + Vector3.up * (Mathf.Sin(t0 * Mathf.PI) * -0.35f + 0.95f) + side * (sx * w * 0.5f);
                var b = pos + dir * (t1 * length) + Vector3.up * (Mathf.Sin(t1 * Mathf.PI) * -0.35f + 0.95f) + side * (sx * w * 0.5f);
                mb.Frustum(a, b, 0.03f, 0.03f, 4);
            }
        }
        BuildLakesideScene.MeshObject(parent, "Bridge", mb.ToMesh(id + "Bridge"), Plank(), true, true);
    }

    public static void Lantern(Transform parent, Vector3 pos, float size)
    {
        var mb = new Mb();
        mb.Frustum(pos, pos + Vector3.up * 2.2f * size, 0.06f * size, 0.05f * size, 5);
        mb.Frustum(pos + Vector3.up * 2.2f * size, pos + new Vector3(0.5f * size, 2.2f * size, 0f), 0.04f * size, 0.04f * size, 4);
        BuildLakesideScene.MeshObject(parent, "LanternPost", mb.ToMesh("RuinLanternPost"), Plank(), true, false);
        if (!lanternMat)
        {
            var m = BuildLakesideScene.Lit("RuinLantern", Texture2D.whiteTexture, new Color(1f, 0.75f, 0.35f));
            m.SetColor("_EmissionColor", new Color(2.2f, 1.3f, 0.5f)); m.EnableKeyword("_EMISSION");
            lanternMat = BuildLakesideScene.Save(m, "RuinLantern");
        }
        var cube = BuildLakesideScene.MeshObject(parent, "Lantern", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), lanternMat, false, false);
        cube.transform.position = pos + new Vector3(0.5f * size, 1.95f * size, 0f); cube.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f) * size;
        var glow = BuildLakesideScene.Additive("RuinLanternGlow", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), new Color(1f, 0.7f, 0.3f, 1f));
        var q = BuildLakesideScene.MeshObject(parent, "LanternGlow", BuildLakesideScene.QuadMesh(false), glow, false, false);
        q.transform.position = cube.transform.position; q.transform.localScale = Vector3.one * 1.3f * size;
    }

    // 木漏れ日の光の筋：細長い加算の板を斜めに
    public static void Shaft(Transform parent, Vector3 pos, float size, float tilt)
    {
        var mat = BuildLakesideScene.Additive("RuinShaft", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), new Color(0.5f, 0.42f, 0.2f, 1f));
        var q = BuildLakesideScene.MeshObject(parent, "Shaft", BuildLakesideScene.QuadMesh(false), mat, false, false);
        q.transform.position = pos; q.transform.rotation = Quaternion.Euler(0f, 0f, tilt); q.transform.localScale = new Vector3(size * 0.28f, size, 1f);
    }

    static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();
    static Mesh Get(string key, System.Func<Mesh> make) { if (!cache.TryGetValue(key, out var m) || m == null) cache[key] = m = make(); return m; }

    public static void Reset() { cache.Clear(); stoneMat = barkMat = woodMat = altarMat = mossMat = palmMat = chestMat = giantMat = plankMat = lanternMat = null; }

    public static void Place(Transform parent, string kind, Vector3 pos, float size, float yaw, int pick)
    {
        Mesh mesh; Material mat;
        switch (kind)
        {
            case "deadTree": { int s = pick % 5; mesh = Get("tree" + s, () => DeadTree(100 + s)); mat = Bark(); break; }
            case "arch": mesh = Get("arch", Arch); mat = Stone(); break;
            case "pillar": mesh = Get("pillar", Pillar); mat = Stone(); break;
            case "torii": mesh = Get("torii", Torii); mat = Wood(); break;
            default: throw new System.ArgumentException(kind);
        }
        var go = BuildLakesideScene.MeshObject(parent, kind, mesh, mat, kind != "deadTree" || size > 3f, true);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * size;
    }

    // 毒の池の窪み：中心から 1.25R の外は 0、0.6R の内側は最大。縁は角度でゆがめる（地面の頂点と池の円盤で同じ式を使う）
    static Vector3 poolDef; static float poolScale = 1f; static bool poolIce;
    public static void SetPool(Vector3 p, bool ice = false) { poolDef = p; poolScale = ice ? 0.5f : 1f; poolIce = ice; }
    static float Wob(float a) => 1f + 0.14f * Mathf.Sin(a * 3f + 1f) + 0.08f * Mathf.Sin(a * 7f + 2f) + 0.05f * Mathf.Sin(a * 13f);
    // 地面の頂点の高さ。毒の池は窪み、氷の湖は岸まで平らにならす
    public static float PoolGround(float x, float z, float h)
    {
        if (poolDef.z <= 0f) return h;
        if (!poolIce) return h - PoolDepth(x, z);
        float dx = x - poolDef.x, dz = z - poolDef.y;
        float r = Mathf.Sqrt(dx * dx + dz * dz) / (poolDef.z * Wob(Mathf.Atan2(dz, dx)));
        float w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.95f, 1.4f, r));
        return Mathf.Lerp(h, Meadow.Height(poolDef.x, poolDef.y), w);
    }
    public static float PoolDepth(float x, float z)
    {
        if (poolDef.z <= 0f) return 0f;
        float dx = x - poolDef.x, dz = z - poolDef.y;
        float a = Mathf.Atan2(dz, dx);
        float wob = 1f + 0.14f * Mathf.Sin(a * 3f + 1f) + 0.08f * Mathf.Sin(a * 7f + 2f) + 0.05f * Mathf.Sin(a * 13f);
        float r = Mathf.Sqrt(dx * dx + dz * dz) / (poolDef.z * wob);
        float bump = (Mathf.PerlinNoise(x * 2.1f, z * 2.1f) - 0.5f) * 0.12f;   // 底のでこぼこ
        float nz = Mathf.PerlinNoise(x * 3.3f + 4f, z * 3.3f);
        // 縁の盛り上がり（岸の土手）：1.25〜1.7R のあたりをこぶ状に持ち上げる
        float lip = Mathf.Clamp01(1f - Mathf.Abs(r - 1.42f) / 0.3f);
        lip = lip * lip * (3f - 2f * lip) * (0.10f + 0.16f * nz) * poolScale;
        float dip = Mathf.Clamp01(1f - Mathf.InverseLerp(0.6f, 1.25f, r));
        dip = dip * dip * (3f - 2f * dip);                     // なめらかな擂り鉢
        return dip * (0.6f + bump + (nz - 0.5f) * 0.1f) * poolScale - lip;
    }

    static Material WaterMat(bool ice, bool water, bool lava = false)
    {
        if (ice && !water) return new Material(Shader.Find("NONO/Ice"));
        var m = new Material(Shader.Find("NONO/Toxic"));
        if (!lava && !water) { m.SetColor("_A", new Color(0.20f, 0.07f, 0.28f)); m.SetColor("_B", new Color(0.15f, 0.30f, 0.15f)); m.SetFloat("_Glow", 0.08f); m.SetFloat("_Foam", 0.35f); m.SetFloat("_Soft", 0.45f); } // 毒の池：光らせない
        if (lava) { m.SetColor("_A", new Color(0.55f, 0.07f, 0.02f)); m.SetColor("_B", new Color(1.0f, 0.62f, 0.12f)); m.SetColor("_Rim", new Color(0.07f, 0.04f, 0.035f)); }
        if (water) { m.SetColor("_A", new Color(0.10f, 0.34f, 0.46f)); m.SetColor("_B", new Color(0.30f, 0.62f, 0.62f)); m.SetFloat("_Fade", 1f); m.SetFloat("_Foam", 0.8f); m.SetFloat("_Soft", 0.4f); }
        return m;
    }

    // 毒の池：窪みの中の水面。水面より高い所は地面が覆い、境目は窪みの縁に自然にできる
    public static void Pool(Transform parent, string id, Vector2 center, float radius, bool ice = false, bool water = false, bool lava = false)
    {
        float sum = 0f;
        if (ice) sum = Meadow.Height(center.x, center.y) * 16f;
        else for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI / 8f;
            sum += Meadow.Height(center.x + Mathf.Cos(a) * radius, center.y + Mathf.Sin(a) * radius);
        }
        float y = ice ? sum / 16f + 0.015f : sum / 16f - 0.24f * poolScale;
        var mb = new Mb();
        int seg = 48;
        float R = ice ? radius * 0.92f : radius * 1.2f;
        mb.v.Add(new Vector3(center.x, y, center.y)); mb.uv.Add(new Vector2(0.5f, 0.5f));
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            float rr = ice ? R * Wob(a) : R;
            mb.v.Add(new Vector3(center.x + Mathf.Cos(a) * rr, y, center.y + Mathf.Sin(a) * rr));
            mb.uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
        }
        for (int i = 1; i <= seg; i++) mb.t.AddRange(new[] { 0, i + 1, i });
        var mesh = mb.ToMesh(id + "Pool");
        var mat = BuildLakesideScene.Save(WaterMat(ice, water, lava), id + "Pool");
        if (lava)
        {
            var lg = new GameObject("LavaLight"); lg.transform.SetParent(parent, false); lg.transform.position = new Vector3(center.x, y + 0.8f, center.y);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.15f); l.intensity = 9f; l.range = radius * 3.2f; l.shadows = LightShadows.None;
        }
        var poolGo = BuildLakesideScene.MeshObject(parent, "ToxicPool", mesh, mat, false, false);
        if (ice && !water)
        {   // 凍った湖：歩ける（滑る）。障害物の輪は置かない
            var iz = poolGo.AddComponent<IceZone>(); iz.center = center; iz.radius = R * 0.97f;
            return;
        }
        if (!ice) ProceduralWorld.ShoreRocks(parent, id, center, radius, y, lava);
        if (water) return; // オアシスの浅い水は歩いて入れる
        // 歩けないように縁に障害物の輪（窪みの外側まで）
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI * 2f / 16f;
            BuildLakesideScene.Obstacle(parent, new Vector3(center.x + Mathf.Cos(a) * radius * 0.9f, 0f, center.y + Mathf.Sin(a) * radius * 0.9f), radius * 0.4f);
        }
    }
}
