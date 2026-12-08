using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 氷河・紅蓮の火山・機械遺跡・大溪谷の置物を計算で作る（結晶、氷の神殿、歯車、塔、崖の街、溶岩の岩と川）。
// 面ごとに頂点を分けて、角ばった（フラットシェーディングの）見た目にする。
public static class ProceduralWorld
{
    class M
    {
        public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>();
        public void Frustum(Vector3 a, Vector3 b, float ra, float rb, int sides, float twist = 0f)
        {
            Vector3 d = (b - a).normalized;
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u);
            int s0 = v.Count; float len = (b - a).magnitude;
            for (int i = 0; i <= sides; i++)
            {
                float ang = (i % sides) * Mathf.PI * 2f / sides + twist;
                Vector3 r = u * Mathf.Cos(ang) + w * Mathf.Sin(ang);
                v.Add(a + r * ra); uv.Add(new Vector2(i * 0.5f, 0f));
                v.Add(b + r * rb); uv.Add(new Vector2(i * 0.5f, len * 0.5f));
            }
            for (int i = 0; i < sides; i++) { int k = s0 + i * 2; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); } // 表向き（時計回り）
            int ca = v.Count; v.Add(a); uv.Add(Vector2.zero); int cb = v.Count; v.Add(b); uv.Add(Vector2.zero);
            for (int i = 0; i < sides; i++) { int k = s0 + i * 2; t.AddRange(new[] { ca, k + 2, k, cb, k + 1, k + 3 }); }
        }
        // 直方体。half は半分の大きさ、yaw は y まわりの回転（度）
        public void Box(Vector3 c, Vector3 half, float yaw = 0f, float pitch = 0f)
        {
            var q = Quaternion.Euler(pitch, yaw, 0f);
            int s0 = v.Count;
            for (int i = 0; i < 8; i++)
            {
                var p = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                v.Add(c + q * Vector3.Scale(p, half)); uv.Add(new Vector2((i & 1) * half.x * 1.2f, ((i & 2) >> 1) * half.y * 1.2f + (i & 4) * half.z * 0.3f));
            }
            int[][] f = { new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 }, new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 } };
            foreach (var q4 in f) { t.AddRange(new[] { s0 + q4[0], s0 + q4[1], s0 + q4[2], s0 + q4[0], s0 + q4[2], s0 + q4[3] }); }
        }
        // 面ごとに頂点を分け、法線を面の向きにそろえて保存する
        public Mesh ToMesh(string name)
        {
            var nv = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<int>();
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                nt.Add(nv.Count); nt.Add(nv.Count + 1); nt.Add(nv.Count + 2);
                for (int k = 0; k < 3; k++) { nv.Add(v[t[i + k]]); nu.Add(uv[t[i + k]]); }
            }
            var m = new Mesh { vertices = nv.ToArray(), uv = nu.ToArray(), triangles = nt.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            string path = $"{BuildLakesideScene.Gen}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
    public static void Reset() { mats.Clear(); meshes.Clear(); SmoothMesh.Reset(); }
    public static float StoneMoss = 0.3f; // 石（敷石・苔岩）の苔の量。地方ごとに BuildRegionScene が決める

    static Material LitMat(string name, string tex, Color c)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var t = tex == null ? null : BuildLakesideScene.Tex(tex, true, FilterMode.Bilinear);
        return mats[name] = BuildLakesideScene.Lit(name, t, c);
    }
    // 汚し付きの材質（NONO/Grime）。tex は Assets 内のパスか null
    static Material GrimeMat(string name, string tex, Color c, float dirt = 1f, float moss = 0.3f, float rust = 0f, float mossH = 1.5f)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var nm = new Material(Shader.Find("NONO/Grime"));
        nm.SetTexture("_MainTex", tex == null ? Texture2D.whiteTexture : BuildLakesideScene.Tex(tex, true, FilterMode.Bilinear));
        nm.SetColor("_Tint", c); nm.SetFloat("_Dirt", dirt); nm.SetFloat("_Moss", moss); nm.SetFloat("_Rust", rust); nm.SetFloat("_MossH", mossH);
        return mats[name] = BuildLakesideScene.Save(nm, name);
    }
    static Material ShaderMat(string name, string shader, System.Action<Material> setup)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var nm = new Material(Shader.Find(shader)); setup(nm);
        return mats[name] = BuildLakesideScene.Save(nm, name);
    }
    static Mesh CachedS(string name, System.Func<SmoothMesh> build)
    {
        if (meshes.TryGetValue(name, out var m) && m) return m;
        return meshes[name] = build().ToMesh(name);
    }
    static Mesh Cached(string name, System.Func<M> build)
    {
        if (meshes.TryGetValue(name, out var m) && m) return m;
        return meshes[name] = build().ToMesh(name);
    }
    static Transform Root(Transform parent, string name, Vector3 pos, float size, float yaw)
    {
        var r = new GameObject(name).transform;
        r.SetParent(parent, true); r.position = pos; r.rotation = Quaternion.Euler(0f, yaw, 0f); r.localScale = Vector3.one * size;
        return r;
    }
    static float Ground(float x, float z) => Meadow.Height(x, z);


    // ---------- Shrine Pack（鳥居・石灯籠・提灯）。Asset Store の FBX を 512px の絵で使う ----------
    // part：FBX の中の使う部品の名前（縄や紙垂は使わない）
    static void ShrinePart(Transform root, string fbx, string part, string texName, Color tint, Color? emit, string emitTex = null)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Shrine/" + fbx + ".fbx");
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.name != part) continue;
            string mn = "Shrine_" + fbx + "_" + texName + (emit.HasValue ? "_e" : "");
            Material mat;
            if (!mats.TryGetValue(mn, out mat) || !mat)
            {
                var tex = BuildLakesideScene.Tex("Assets/ThirdParty/Shrine/" + texName + ".png", true, FilterMode.Bilinear);
                var m = BuildLakesideScene.Lit(mn, tex, tint);
                if (emit.HasValue)
                {
                    var et = BuildLakesideScene.Tex("Assets/ThirdParty/Shrine/" + emitTex + ".png", true, FilterMode.Bilinear);
                    m.SetTexture("_EmissionMap", et); m.SetColor("_EmissionColor", emit.Value); m.EnableKeyword("_EMISSION");
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(m);
                }
                mats[mn] = mat = m;
            }
            var o = BuildLakesideScene.MeshObject(root, part, mf.sharedMesh, mat, true, true);
            o.transform.localPosition = Vector3.zero; o.transform.localRotation = Quaternion.identity; o.transform.localScale = Vector3.one;
        }
    }
    public static void Torii(Transform parent, Vector3 pos, float size, float yaw)
    {
        var r = Root(parent, "Torii", pos, size, yaw);
        ShrinePart(r, "Torii", "Torii", "Torii_C", new Color(1.15f, 1.05f, 1.05f), null);
    }
    public static void StoneLantern(Transform parent, Vector3 pos, float size, float yaw)
    {
        var r = Root(parent, "StoneLantern", pos, size, yaw);
        ShrinePart(r, "StoneLantern", "StoneLantern", "StoneLantern_C", new Color(1.3f, 1.3f, 1.4f), null);
    }
    public static void PaperLanternPost(Transform parent, Vector3 pos, float size, float yaw)
    {
        var r = Root(parent, "PaperLanternPost", pos, size, yaw);
        ShrinePart(r, "PaperLantern", "LanternStand", "PaperLantern_C", new Color(0.9f, 0.85f, 0.85f), null);
        ShrinePart(r, "PaperLantern", "Lantern", "PaperLantern_C", new Color(1f, 0.9f, 0.8f), new Color(2.4f, 1.5f, 0.7f), "PaperLantern_E");
        var l = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(r, false); l.transform.localPosition = new Vector3(0f, 1.5f, 0.2f);
        l.type = LightType.Point; l.color = new Color(1f, 0.72f, 0.4f); l.intensity = 1.6f; l.range = 4.5f * size;
    }

    // ---------- 氷の結晶（六角柱の先が尖った塊。大きい1本と、傾いた小さい数本） ----------
    static Material CrystalMat() => ShaderMat("CrystalMat", "NONO/Crystal", m => { });
    static void Spire(M m, Vector3 baseP, Vector3 dir, float len, float r)
    {
        Vector3 mid = baseP + dir * len * 0.74f, tip = baseP + dir * len;
        m.Frustum(baseP, mid, r, r * 0.82f, 6);
        m.Frustum(mid, tip, r * 0.82f, r * 0.03f, 6);
    }
    public static void Crystal(Transform parent, Vector3 pos, float size, float yaw, int pick, bool obstacle)
    {
        int variant = Mathf.Abs(pick) % 4;
        var mesh = Cached("CrystalCluster" + variant, () =>
        {
            var rng = new System.Random(500 + variant); float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            var m = new M();
            Spire(m, new Vector3(0, -0.1f, 0), Quaternion.Euler(R(-6, 6), 0, R(-6, 6)) * Vector3.up, R(2.0f, 2.6f), 0.36f);
            int n = 3 + variant % 3;
            for (int i = 0; i < n; i++)
            {
                float az = i * 360f / n + R(-20, 20), tilt = R(14, 34);
                var dir = Quaternion.Euler(0, az, 0) * Quaternion.Euler(tilt, 0, 0) * Vector3.up;
                Spire(m, Quaternion.Euler(0, az, 0) * new Vector3(0, -0.1f, R(0.25f, 0.5f)), dir, R(0.7f, 1.5f), R(0.12f, 0.2f));
            }
            return m;
        });
        var root = Root(parent, "Crystal", pos, size, yaw);
        BuildLakesideScene.MeshObject(root, "Mesh", mesh, CrystalMat(), false, false).transform.localPosition = Vector3.zero;
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.5f * size);
    }

    // ---------- 氷の神殿（階段、柱、屋根、光る入口） ----------
    public static void IceTemple(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        // 氷の低ポリではなく、石柱・石板・石壁のオブジェ（Altar Ruins）で組み立てる。ローカル座標(x, 高さ, z)は大きさ倍率 size を掛けて置く
        var root = Root(parent, "IceTemple", pos, size, yaw);
        var q = Quaternion.Euler(0f, yaw, 0f);
        void Stone(string kind, Vector3 local, float fit, float yawLocal)
        {
            // 元の大きさのまま置いて、いちばん長い辺が fit[m] になる倍率を求めて置き直す
            var probe = ProceduralRuins.PlaceModel(root, kind, Vector3.zero, 1f, 0f);
            var bb = new Bounds(); bool first = true;
            foreach (var r in probe.GetComponentsInChildren<MeshRenderer>()) { if (first) { bb = r.bounds; first = false; } else bb.Encapsulate(r.bounds); }
            float longest = Mathf.Max(bb.size.x, bb.size.y, bb.size.z) / Mathf.Max(0.001f, root.lossyScale.x);
            Object.DestroyImmediate(probe);
            var w = ProceduralRuins.PlaceModel(root, kind, pos + q * (local * size), fit / Mathf.Max(0.01f, longest) * size / 1f, yaw + yawLocal);
            w.transform.SetParent(root, true);
        }
        Stone("ruin:Stone_slab_1", new Vector3(0, 0f, 0.1f), 4.6f, 0f);               // 基壇（二段）
        Stone("ruin:Stone_slab_2", new Vector3(0, 0.28f, 0.0f), 3.8f, 90f);
        foreach (float x in new[] { -1.45f, -0.5f, 0.5f, 1.45f }) Stone("ruin:Column", new Vector3(x, 0.55f, 0.75f), 2.6f, x * 40f); // 前の石柱
        foreach (float x in new[] { -1.5f, 1.5f }) Stone("ruin:Stone_post_1", new Vector3(x, 0.55f, -0.55f), 2.4f, 0f);           // 奥の石柱
        foreach (float x in new[] { -1.0f, 1.0f }) Stone("ruin:Wall_small", new Vector3(x, 0.55f, -0.6f), 1.5f, 0f);               // 入口の脇の石壁
        Stone("ruin:Stone_slab_2", new Vector3(0, 3.1f, 0.1f), 4.0f, 0f);             // 屋根の石板（二枚）
        Stone("ruin:Stone_slab_1", new Vector3(0, 3.4f, 0.1f), 2.8f, 90f);
        Stone("ruin:Column_broken_small", new Vector3(0, 3.6f, 0.1f), 0.9f, 0f);      // 頂の飾り
        var glow = BuildLakesideScene.Additive("IceTempleGlow", BuildLakesideScene.Tex(BuildLakesideScene.Env + "glow_dot.png", false, FilterMode.Bilinear), new Color(1f, 0.82f, 0.55f, 1f));
        var gq = BuildLakesideScene.MeshObject(root, "Glow", BuildLakesideScene.QuadMesh(false), glow, false, false);
        gq.transform.localPosition = new Vector3(0, 1.4f, 0.45f); gq.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
        var lg = new GameObject("TempleLight"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, 1.2f, 0.6f);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.82f, 0.6f); l.intensity = 7f; l.range = 6f; l.shadows = LightShadows.None;
        if (obstacle) foreach (float dx in new[] { -1.3f, 0f, 1.3f }) BuildLakesideScene.Obstacle(parent, pos + Quaternion.Euler(0, yaw, 0) * new Vector3(dx * size, 0, 0), 0.9f * size);
    }

    // ---------- 歯車（青銅・銅・紫がかった灰）。地面に寝かせるか、立てて奥に置く。ゆっくり回る ----------
    public static void Gear(Transform parent, Vector3 pos, float radius, float yaw, bool upright, int variant, bool obstacle)
    {
        variant = Mathf.Abs(variant) % 3;
        int teeth = 12 + variant * 4, spokes = 5 + variant;
        var mesh = Cached("Gear" + variant, () =>
        {
            var m = new M();
            int seg = teeth * 2;
            for (int i = 0; i < seg; i++)   // 輪
            {
                float a = i * 360f / seg; var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                m.Box(d * 0.86f + Vector3.up * 0.07f, new Vector3(0.1f, 0.07f, Mathf.PI * 0.86f / seg * 1.05f), a + 90f);
            }
            for (int i = 0; i < teeth; i++) // 歯
            {
                float a = i * 360f / teeth; var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                m.Box(d * 1.02f + Vector3.up * 0.07f, new Vector3(0.1f, 0.075f, 0.11f), a + 90f);
            }
            for (int i = 0; i < spokes; i++) // 輻
            {
                float a = i * 360f / spokes; var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                m.Box(d * 0.45f + Vector3.up * 0.06f, new Vector3(0.045f, 0.05f, 0.4f), a + 90f);
            }
            m.Frustum(new Vector3(0, 0, 0), new Vector3(0, 0.17f, 0), 0.2f, 0.17f, 10);
            return m;
        });
        Color[] cols = { new Color(0.62f, 0.44f, 0.24f), new Color(0.52f, 0.34f, 0.24f), new Color(0.46f, 0.40f, 0.46f) };
        var mat = GrimeMat("GearMat" + variant, null, cols[variant], 1.2f, 0.05f, 0.7f);
        Vector3 p = upright ? pos : new Vector3(pos.x, Ground(pos.x, pos.z) + 0.03f, pos.z);
        var root = Root(parent, upright ? "GearUp" : "Gear", p, radius, yaw);
        if (upright) root.rotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, 0f); // 軸が奥行き（カメラ向き）
        if (upright) root.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f, 0f, 0f);
        var g = BuildLakesideScene.MeshObject(root, "Spin", mesh, mat, true, true);
        var sp = g.AddComponent<Spin>();
        BuildLakesideScene.Set(sp, "degreesPerSecond", pr => pr.floatValue = (variant % 2 == 0 ? 1f : -1f) * (upright ? 5f : 12f));
        if (obstacle && upright) BuildLakesideScene.Obstacle(parent, new Vector3(pos.x, 0, pos.z), 0.6f * radius);
    }

    // ---------- 塔（石の八角形の段、青銅の帯と配管、とがった屋根） ----------
    public static void Tower(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        var stone = Cached("TowerStone", () =>
        {
            var m = new M();
            m.Frustum(new Vector3(0, -0.1f, 0), new Vector3(0, 1.4f, 0), 0.98f, 0.88f, 8, Mathf.PI / 8f);
            m.Frustum(new Vector3(0, 1.5f, 0), new Vector3(0, 2.7f, 0), 0.8f, 0.72f, 8, Mathf.PI / 8f);
            m.Frustum(new Vector3(0, 2.8f, 0), new Vector3(0, 3.6f, 0), 0.62f, 0.56f, 8, Mathf.PI / 8f);
            m.Frustum(new Vector3(0, 3.6f, 0), new Vector3(0, 3.78f, 0), 0.8f, 0.8f, 8, Mathf.PI / 8f);
            return m;
        });
        var bronze = Cached("TowerBronze", () =>
        {
            var m = new M();
            m.Frustum(new Vector3(0, 1.4f, 0), new Vector3(0, 1.52f, 0), 1.06f, 1.06f, 8, Mathf.PI / 8f);
            m.Frustum(new Vector3(0, 2.7f, 0), new Vector3(0, 2.82f, 0), 0.88f, 0.88f, 8, Mathf.PI / 8f);
            m.Frustum(new Vector3(0, 3.78f, 0), new Vector3(0, 4.7f, 0), 0.72f, 0.02f, 8, Mathf.PI / 8f);
            foreach (float a in new[] { 25f, 205f })
            {
                var d = Quaternion.Euler(0, a, 0) * Vector3.forward;
                m.Frustum(d * 1.0f, d * 1.0f + Vector3.up * 3.4f, 0.06f, 0.06f, 6);
            }
            return m;
        });
        var dark = Cached("TowerDark", () =>
        {
            var m = new M();
            foreach (float a in new[] { 0f, 90f, 180f, 270f }) { var q = Quaternion.Euler(0, a, 0); m.Box(q * new Vector3(0, 0.6f, 0.9f), new Vector3(0.16f, 0.32f, 0.04f), a); m.Box(q * new Vector3(0, 3.2f, 0.58f), new Vector3(0.11f, 0.24f, 0.04f), a); }
            return m;
        });
        var root = Root(parent, "Tower", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stone", stone, GrimeMat("TowerStoneMat", "Assets/ThirdParty/Altar/Trim_Sheet_Diffuse.jpg", new Color(1.9f, 1.9f, 1.6f), 1.2f, 0.25f, 0.1f), true, true);
        BuildLakesideScene.MeshObject(root, "Bronze", bronze, GrimeMat("GearMat0", null, new Color(0.62f, 0.44f, 0.24f), 1.2f, 0.05f, 0.7f), true, true);
        BuildLakesideScene.MeshObject(root, "Dark", dark, LitMat("DarkMat", null, new Color(0.05f, 0.04f, 0.04f)), false, false);
        var gearPos = pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0.9f * size, 0, 0.4f * size);
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.95f * size);
    }

    // ---------- 崖の街（段になった橙色の崖、木組みの家、足場、坑道の入口） ----------
    public static void Town(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        var rock = Cached("TownRock", () =>
        {
            var m = new M(); float y = -0.3f;
            var rng = new System.Random(77);
            foreach (var (c, r, h) in new[] { (new Vector2(0f, 0f), 3.3f, 2.0f), (new Vector2(-0.4f, 1.5f), 2.7f, 1.9f), (new Vector2(0.3f, 2.8f), 2.1f, 1.8f) })
            {
                m.Frustum(new Vector3(c.x, y, c.y), new Vector3(c.x, y + h, c.y), r * 1.06f, r * 0.96f, 9, (float)rng.NextDouble());
                y += h - 0.15f;
            }
            return m;
        });
        var walls = new M(); var wood = new M(); var roof = new M(); var dark = new M();
        var rng2 = new System.Random(81);
        float H0 = 1.7f, H1 = 3.4f, H2 = 5.0f;
        void House(Vector3 p, float s, float yw)
        {
            walls.Box(p + new Vector3(0, 0.45f * s, 0), new Vector3(0.6f * s, 0.45f * s, 0.5f * s), yw);
            var q = Quaternion.Euler(0, yw, 0);
            foreach (float sx in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) wood.Box(p + q * new Vector3(0.6f * s * sx, 0.5f * s, 0.5f * s * sz), new Vector3(0.05f * s, 0.5f * s, 0.05f * s), yw);
            wood.Box(p + new Vector3(0, 0.5f * s, 0), new Vector3(0.62f * s, 0.03f * s, 0.52f * s), yw);
            roof.Frustum(p + q * new Vector3(-0.75f * s, 1.02f * s, 0), p + q * new Vector3(0.75f * s, 1.02f * s, 0), 0.78f * s, 0.78f * s, 3, Mathf.PI * 1.5f);
            roof.Box(p + q * new Vector3(0.35f * s, 1.5f * s, 0.1f * s), new Vector3(0.08f * s, 0.2f * s, 0.08f * s), yw);
            dark.Box(p + q * new Vector3(0, 0.3f * s, 0.505f * s), new Vector3(0.1f * s, 0.2f * s, 0.01f * s), yw);
        }
        foreach (var (x, z, s) in new[] { (-1.9f, -0.5f, 0.8f), (-0.9f, -1.7f, 0.9f), (1.2f, -1.5f, 0.85f), (2.2f, 0.1f, 0.75f), (-2.1f, 0.9f, 0.7f) }) House(new Vector3(x, H0, z), s, (float)(rng2.NextDouble() * 24 - 12));
        foreach (var (x, z, s) in new[] { (-1.3f, 1.2f, 0.8f), (0.4f, 0.5f, 0.85f), (1.5f, 1.7f, 0.75f), (-0.3f, 2.2f, 0.7f) }) House(new Vector3(x, H1, z), s, (float)(rng2.NextDouble() * 24 - 12));
        foreach (var (x, z, s) in new[] { (-0.7f, 3.0f, 0.7f), (0.9f, 3.1f, 0.75f), (0.1f, 2.4f, 0.65f) }) House(new Vector3(x, H2, z), s, (float)(rng2.NextDouble() * 24 - 12));
        // 足場：柱と筋かい
        foreach (float sx in new[] { 2.6f, 3.4f }) foreach (float sz in new[] { -1.1f, -0.1f }) wood.Frustum(new Vector3(sx, 0f, sz), new Vector3(sx, H0 + 1.2f, sz), 0.07f, 0.07f, 4);
        wood.Box(new Vector3(3.0f, 1.1f, -0.6f), new Vector3(0.5f, 0.04f, 0.6f)); wood.Box(new Vector3(3.0f, H0 + 1.2f, -0.6f), new Vector3(0.5f, 0.04f, 0.6f));
        wood.Box(new Vector3(3.0f, 0.9f, -1.1f), new Vector3(0.55f, 0.03f, 0.03f), 0f, 40f); wood.Box(new Vector3(3.0f, 0.9f, -0.1f), new Vector3(0.55f, 0.03f, 0.03f), 0f, -40f);
        // 坑道の入口（暗い口と木の枠）
        foreach (float gx in new[] { -0.3f, 1.4f })
        {
            wood.Box(new Vector3(gx - 0.45f, 0.55f, -3.15f), new Vector3(0.07f, 0.55f, 0.07f)); wood.Box(new Vector3(gx + 0.45f, 0.55f, -3.15f), new Vector3(0.07f, 0.55f, 0.07f));
            wood.Box(new Vector3(gx, 1.15f, -3.15f), new Vector3(0.58f, 0.07f, 0.1f));
            dark.Box(new Vector3(gx, 0.5f, -3.0f), new Vector3(0.4f, 0.5f, 0.05f));
        }
        var rootT = Root(parent, "Town", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(rootT, "Cliff", rock, LitMat("TownRockMat", "Assets/ThirdParty/Rock/rock_07_diff_1k.jpg", new Color(1.3f, 0.78f, 0.48f)), true, true);
        BuildLakesideScene.MeshObject(rootT, "Walls", walls.ToMesh("TownWalls"), LitMat("TownWallMat", null, new Color(0.60f, 0.48f, 0.36f)), true, true);
        BuildLakesideScene.MeshObject(rootT, "Wood", wood.ToMesh("TownWood"), LitMat("TownWoodMat", null, new Color(0.30f, 0.20f, 0.13f)), true, true);
        BuildLakesideScene.MeshObject(rootT, "Roof", roof.ToMesh("TownRoof"), LitMat("TownRoofMat", null, new Color(0.46f, 0.34f, 0.27f)), true, true);
        BuildLakesideScene.MeshObject(rootT, "Dark", dark.ToMesh("TownDark"), LitMat("DarkMat", null, new Color(0.05f, 0.04f, 0.04f)), false, false);
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 0, 0.5f * size), 3.0f * size);
    }

    // ---------- 竹（節のある細い幹の束と、しなる葉） ----------
    public static void Bamboo(Transform parent, Vector3 pos, float size, float yaw, int pick, bool obstacle)
    {
        int variant = Mathf.Abs(pick) % 3;
        var stalk = Cached("BambooStalk2_" + variant, () =>
        {
            var m = new M(); var r = new System.Random(500 + variant);
            int n = 3 + variant;
            for (int i = 0; i < n; i++)
            {
                float ang = (float)r.NextDouble() * 6.283f, rad = 0.1f + (float)r.NextDouble() * 0.35f;
                Vector3 b = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                float h = 4.6f + (float)r.NextDouble() * 3.4f, lean = 0.14f + (float)r.NextDouble() * 0.22f, th = 0.055f + (float)r.NextDouble() * 0.02f;
                Vector3 lv = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * lean;
                int seg = 6; Vector3 prev = b;
                for (int k = 1; k <= seg; k++)
                {
                    float f = k / (float)seg; Vector3 cur = b + Vector3.up * h * f + lv * f * f * h * 0.25f;
                    m.Frustum(prev, cur, th * (1.15f - 0.4f * (k - 1) / seg), th * (1.15f - 0.4f * k / seg), 5);
                    m.Frustum(cur - (cur - prev).normalized * 0.04f, cur + (cur - prev).normalized * 0.04f, th * 1.35f, th * 1.35f, 5); // 節
                    prev = cur;
                }
            }
            return m;
        });
        var leaf = CachedS("BambooLeaf4_" + variant, () =>
        {
            var m = new SmoothMesh(); var r = new System.Random(520 + variant);
            int n = 3 + variant;
            for (int i = 0; i < n; i++)
            {
                float ang = (float)r.NextDouble() * 6.283f, rad = 0.1f + (float)r.NextDouble() * 0.35f;
                Vector3 b = new Vector3(Mathf.Cos(ang) * rad, 0f, Mathf.Sin(ang) * rad);
                float h = 4.6f + (float)r.NextDouble() * 3.4f, lean = 0.14f + (float)r.NextDouble() * 0.22f;
                Vector3 top = b + Vector3.up * h + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * lean * h * 0.25f;
                for (int k = 0; k < 9; k++)
                {
                    float a2 = k * 0.7f + (float)r.NextDouble() * 0.5f, lift = 0.35f - (k % 3) * 0.28f;
                    Vector3 d = new Vector3(Mathf.Cos(a2), lift, Mathf.Sin(a2)).normalized;
                    Vector3 s0 = top - Vector3.up * (0.05f + k * 0.2f);
                    m.LeafCard(s0, d, 0.7f, 0.78f, 0.22f, 4);
                }
            }
            return m;
        });
        var root = Root(parent, "Bamboo", new Vector3(pos.x, Ground(pos.x, pos.z) - 0.05f, pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stalk", stalk, LitMat("BambooStalkMat", null, new Color(0.34f, 0.50f, 0.24f)), true, true);
        BuildLakesideScene.MeshObject(root, "Leaf", leaf, SmoothMesh.Leaf("BambooLeafTex", "Assets/Art/Env/leaf_bamboo.png", new Color(1.1f, 1.25f, 0.95f)), true, true); // 絵を貼った葉の板
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.5f * size);
    }

    // ---------- 妖怪の里の町家（二階建て、格子、瓦の屋根、軒に並ぶ提灯）。正面は +z ----------
    public static void YokaiHouse(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        var stone = Cached("YkStone", () => { var m = new M(); m.Box(new Vector3(0, 0.25f, 0), new Vector3(1.75f, 0.25f, 1.3f)); return m; });
        var wood = Cached("YkWood", () =>
        {
            var m = new M();
            m.Box(new Vector3(0, 1.3f, -0.1f), new Vector3(1.6f, 0.8f, 1.1f));          // 一階
            m.Box(new Vector3(0, 2.75f, -0.15f), new Vector3(1.5f, 0.7f, 0.95f));       // 二階（少し引っ込む）
            foreach (float x in new[] { -1.62f, 1.62f }) m.Box(new Vector3(x, 1.4f, 1.05f), new Vector3(0.07f, 1.4f, 0.07f));
            m.Box(new Vector3(0, 1.97f, 1.1f), new Vector3(1.7f, 0.06f, 0.08f));        // 庇の梁
            for (int i = -8; i <= 8; i++) m.Box(new Vector3(i * 0.17f, 1.1f, 1.02f), new Vector3(0.025f, 0.6f, 0.025f)); // 格子
            for (int i = -6; i <= 6; i++) m.Box(new Vector3(i * 0.22f, 2.75f, 0.84f), new Vector3(0.02f, 0.5f, 0.02f)); // 二階の格子
            m.Box(new Vector3(0, 2.2f, 0.95f), new Vector3(1.55f, 0.05f, 0.08f));
            return m;
        });
        var roof = Cached("YkRoof", () =>
        {
            var m = new M();
            m.Box(new Vector3(0, 2.1f, 0.62f), new Vector3(1.9f, 0.05f, 0.75f), 0f, 22f);   // 一階の庇
            m.Box(new Vector3(0, 3.75f, 0.52f), new Vector3(1.95f, 0.06f, 0.95f), 0f, 30f);  // 本屋根（手前）
            m.Box(new Vector3(0, 3.75f, -0.82f), new Vector3(1.95f, 0.06f, 0.95f), 0f, -30f); // 本屋根（奥）
            m.Box(new Vector3(0, 4.28f, -0.15f), new Vector3(1.97f, 0.07f, 0.08f));          // 棟
            return m;
        });
        var lantern = Cached("YkLantern", () =>
        {
            var m = new M();
            foreach (float x in new[] { -1.3f, -0.65f, 0f, 0.65f, 1.3f }) m.Frustum(new Vector3(x, 1.72f, 1.25f), new Vector3(x, 2.0f, 1.25f), 0.17f, 0.15f, 6);
            foreach (float x in new[] { -1.0f, 0.3f, 1.0f }) m.Frustum(new Vector3(x, 3.1f, 1.0f), new Vector3(x, 3.45f, 1.0f), 0.2f, 0.18f, 6);
            return m;
        });
        var win = Cached("YkWindow", () =>
        {
            var m = new M();
            foreach (float x in new[] { -0.9f, 0f, 0.9f }) m.Box(new Vector3(x, 2.75f, 0.83f), new Vector3(0.3f, 0.38f, 0.02f));
            m.Box(new Vector3(0.9f, 1.1f, 1.0f), new Vector3(0.4f, 0.5f, 0.02f));
            return m;
        });
        var root = Root(parent, "YokaiHouse", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stone", stone, LitMat("YkStoneMat", null, new Color(0.30f, 0.29f, 0.32f)), true, true);
        BuildLakesideScene.MeshObject(root, "Wood", wood, LitMat("YkWoodMat", null, new Color(0.30f, 0.20f, 0.15f)), true, true);
        BuildLakesideScene.MeshObject(root, "Roof", roof, LitMat("YkRoofMat", null, new Color(0.20f, 0.23f, 0.32f)), true, true);
        BuildLakesideScene.MeshObject(root, "Lanterns", lantern, EmissiveMat("YkLanternMat", new Color(0.9f, 0.55f, 0.25f), new Color(2.4f, 1.25f, 0.5f)), false, false);
        BuildLakesideScene.MeshObject(root, "Windows", win, EmissiveMat("YkWindowMat", new Color(0.9f, 0.7f, 0.4f), new Color(1.8f, 1.1f, 0.5f)), false, false);
        foreach (float x in new[] { -0.9f, 0.9f })
        {
            var lg = new GameObject("YokaiLight"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(x, 1.6f, 2.1f);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.66f, 0.34f); l.intensity = 5.5f; l.range = 6.5f; l.shadows = LightShadows.None;
        }
        if (obstacle) foreach (float dx in new[] { -1.2f, 0f, 1.2f }) BuildLakesideScene.Obstacle(parent, pos + Quaternion.Euler(0, yaw, 0) * new Vector3(dx * size, 0, 0), 0.8f * size);
    }

    // ---------- ジャングルの大木（板根・傘の樹冠・垂れる蔓） ----------
    public static void JungleTree(Transform parent, Vector3 pos, float size, float yaw, int pick, bool obstacle)
    {
        int variant = Mathf.Abs(pick) % 3;
        var trunk = CachedS("JTrunk3_" + variant, () =>
        {
            var m = new SmoothMesh(); var r = new System.Random(600 + variant);
            float top = 6.2f + variant * 0.5f; int N = 14;
            var pts = new Vector3[N]; var rad = new float[N];
            for (int i = 0; i < N; i++)
            {
                float f = i / (float)(N - 1), y = -0.1f + (top + 0.1f) * f;
                pts[i] = new Vector3(0.1f * Mathf.Sin(f * 3.1f), y, 0.1f * Mathf.Sin(f * 2.2f + 1f));
                rad[i] = 0.17f - 0.04f * f + 0.34f * Mathf.Exp(-y * 1.5f); // 根元がふくらむ
            }
            m.Tube(pts, rad, 14, 2f, 0.35f);
            for (int k = 0; k < 5; k++) // 板根（なだらかに幹へ）
            {
                float a = k * 1.256f + (float)r.NextDouble() * 0.4f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                int M2 = 7; var bp = new Vector3[M2]; var br = new float[M2];
                for (int i = 0; i < M2; i++)
                {
                    float f = i / (float)(M2 - 1);
                    bp[i] = d * Mathf.Lerp(1.05f, 0.18f, f) + Vector3.up * (0.0f + 1.45f * f * f);
                    br[i] = Mathf.Lerp(0.15f, 0.05f, f);
                }
                m.Tube(bp, br, 8, 1f, 0.5f);
            }
            for (int k = 0; k < 6; k++) // 蔓
            {
                float a = k * 1.05f + 0.3f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 c = d * (1.7f + (float)r.NextDouble() * 0.8f); float len = 2.8f + (float)r.NextDouble() * 1.8f;
                var vp = new Vector3[5]; var vr = new float[5];
                for (int i = 0; i < 5; i++) { float f = i / 4f; vp[i] = c + Vector3.up * (top - 0.2f - len * f) + d * Mathf.Sin(f * 3f) * 0.08f; vr[i] = Mathf.Lerp(0.045f, 0.022f, f); }
                m.Tube(vp, vr, 6, 1f, 1f);
            }
            return m;
        });
        var canopy = CachedS("JCanopy3_" + variant, () =>
        {
            var m = new SmoothMesh(); var r = new System.Random(620 + variant);
            float top = 6.2f + variant * 0.5f;
            for (int k = 0; k < 7; k++)
            {
                float a = k * 1.047f + variant, rad = k == 0 ? 0f : 1.35f; Vector3 c = new Vector3(Mathf.Cos(a) * rad, top + 0.1f + (k % 2) * 0.45f, Mathf.Sin(a) * rad);
                m.Blob(c, new Vector3(1.55f - (k % 2) * 0.2f, 0.8f, 1.55f - (k % 2) * 0.2f), 9, 16, 700 + k + variant * 10, 0.16f, 3f);
            }
            return m;
        });
        var root = Root(parent, "JungleTree", new Vector3(pos.x, Ground(pos.x, pos.z) - 0.05f, pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Trunk", trunk, GrimeMat("JTrunkMoss", "Assets/ThirdParty/Pine/bark01.png", new Color(1.5f, 1.35f, 1.15f), 0.4f, 1f, 0f, 3.2f), true, true); // 樹皮の絵＋根元は苔
        BuildLakesideScene.MeshObject(root, "Canopy", canopy, SmoothMesh.Canopy("JCanopyTex", "Assets/Art/Env/foliage_canopy.png", new Color(1.05f, 1.3f, 0.95f)), true, true);
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.85f * size);
    }

    // ---------- 大きな葉の草（放射状にしなる広い葉）と、苔むした飛び石、蘭の花 ----------
    public static void Fern(Transform parent, Vector3 pos, float size, float yaw, int pick)
    {
        var mesh = CachedS("BroadLeaf2", () =>
        {
            var m = new SmoothMesh(); var r = new System.Random(710);
            for (int k = 0; k < 9; k++)
            {
                float a = (k * 40f + (float)r.NextDouble() * 15f) * Mathf.Deg2Rad; float len = 1.0f + (float)r.NextDouble() * 0.6f, wid = len * (0.5f + (float)r.NextDouble() * 0.12f);
                float lift = 0.9f - (float)r.NextDouble() * 0.35f;
                Vector3 d = new Vector3(Mathf.Cos(a), lift, Mathf.Sin(a)).normalized;
                m.LeafCard(new Vector3(Mathf.Cos(a) * 0.05f, 0.04f, Mathf.Sin(a) * 0.05f), d, len, wid, len * 0.65f, 6);
            }
            return m;
        });
        var root = Root(parent, "BroadLeaf", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Mesh", mesh, SmoothMesh.Leaf("BroadLeafTex", "Assets/Art/Env/leaf_broad.png", new Color(1.15f, 1.3f, 1.05f)), true, true);
    }

    public static void MossRock(Transform parent, Vector3 pos, float size, float yaw)
    {
        var rock = Cached("MossRockBase", () => { var m = new M(); m.Frustum(Vector3.zero, new Vector3(0, 0.3f, 0), 0.62f, 0.5f, 7, 0.2f); return m; });
        var moss = Cached("MossRockTop", () => { var m = new M(); m.Frustum(new Vector3(0, 0.3f, 0), new Vector3(0, 0.38f, 0), 0.5f, 0.34f, 7, 0.2f); return m; });
        var root = Root(parent, "MossRock", new Vector3(pos.x, Ground(pos.x, pos.z) + 0.02f, pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Rock", rock, GrimeMat("MossRockStone", "Assets/ThirdParty/Rock/rock_09_diff_1k.jpg", new Color(1.5f, 1.45f, 1.35f), 0.5f, 1f, 0f, 3f), true, true);
        { var rg = new GameObject("RockRamp"); rg.transform.SetParent(parent, true); rg.transform.position = new Vector3(pos.x, 0f, pos.z); rg.transform.rotation = Quaternion.Euler(0, yaw, 0); var rz = rg.AddComponent<RampZone>(); float hr = 0.46f * size; rz.halfW = hr; rz.z0 = -hr; rz.z1 = hr; rz.h0 = rz.h1 = 0.36f * size; } // 飛び石は上に乗って歩ける
        BuildLakesideScene.MeshObject(root, "Moss", moss, GrimeMat("MossRockTop", "Assets/ThirdParty/Altar/Moss_Diffuse.jpg", new Color(1.3f, 1.7f, 1.0f), 0f, 0f), true, true);
    }

    public static void Orchid(Transform parent, Vector3 pos, float size, float yaw, int pick)
    {
        var stem = Cached("OrchidStem", () =>
        {
            var m = new M();
            for (int k = 0; k < 3; k++) { float a = k * 2.1f; m.Frustum(new Vector3(0, 0, 0), new Vector3(Mathf.Cos(a) * 0.15f, 0.55f + k * 0.12f, Mathf.Sin(a) * 0.15f), 0.015f, 0.01f, 4); }
            return m;
        });
        var flower = Cached("OrchidFlower", () =>
        {
            var m = new M();
            for (int k = 0; k < 3; k++) { float a = k * 2.1f; Vector3 c = new Vector3(Mathf.Cos(a) * 0.15f, 0.55f + k * 0.12f, Mathf.Sin(a) * 0.15f); m.Frustum(c, c + new Vector3(0, 0.1f, 0), 0.09f, 0.02f, 5); }
            return m;
        });
        var cols = new[] { new Color(0.80f, 0.40f, 0.78f), new Color(0.95f, 0.65f, 0.20f), new Color(0.62f, 0.45f, 0.90f), new Color(0.95f, 0.38f, 0.30f) };
        var root = Root(parent, "Orchid", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stem", stem, LitMat("OrchidStemMat", null, new Color(0.22f, 0.45f, 0.20f)), false, false);
        BuildLakesideScene.MeshObject(root, "Flower", flower, EmissiveMat("OrchidMat" + (Mathf.Abs(pick) % 4), cols[Mathf.Abs(pick) % 4], cols[Mathf.Abs(pick) % 4] * 0.5f), false, false);
    }

    // ---------- 敷石（平たい不ぞろいな石。道に並べる） ----------
    public static void Slab(Transform parent, Vector3 pos, float size, float yaw, int pick)
    {
        int v = Mathf.Abs(pick) % 4;
        var mesh = Cached("Slab" + v, () =>
        {
            var m = new M(); var r = new System.Random(900 + v);
            m.Frustum(Vector3.zero, new Vector3(0, 0.07f + 0.02f * v, 0), 0.62f + 0.06f * v, 0.5f + 0.05f * v, 6 + (v % 2), (float)r.NextDouble());
            return m;
        });
        var root = Root(parent, "Slab", new Vector3(pos.x, Ground(pos.x, pos.z) - 0.015f, pos.z), size, yaw);
        root.localScale = new Vector3(size * (1f + 0.25f * (v % 3)), size, size * (1.1f - 0.1f * (v % 2)));
        BuildLakesideScene.MeshObject(root, "Slab", mesh, GrimeMat("SlabStone" + (v % 2), "Assets/ThirdParty/Rock/rock_07_diff_1k.jpg", v % 2 == 0 ? new Color(1.25f, 1.2f, 1.2f) : new Color(1.05f, 1.1f, 1.0f), 0.5f, StoneMoss, 0f, 1.5f), false, true);
    }


    // ---------- 石の渡り道（溶岩や川をまたぐ。長さ約8.4m、幅2.2m、地面から0.3mの高さ） ----------
    public static void Causeway(Transform parent, Vector3 pos, float size, float yaw)
    {
        var mesh = Cached("Causeway", () =>
        {
            var m = new M();
            m.Box(new Vector3(0, 0.15f, 0), new Vector3(4.2f, 0.17f, 1.1f));
            for (int i = -4; i <= 4; i++) foreach (float z in new[] { -1.12f, 1.12f }) m.Box(new Vector3(i * 0.95f, 0.45f, z), new Vector3(0.12f, 0.15f, 0.1f));
            m.Box(new Vector3(-4.35f, 0.08f, 0), new Vector3(0.3f, 0.1f, 0.95f)); m.Box(new Vector3(4.35f, 0.08f, 0), new Vector3(0.3f, 0.1f, 0.95f));
            return m;
        });
        var root = Root(parent, "Causeway", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Causeway", mesh, LitMat("CausewayMat", null, new Color(0.22f, 0.20f, 0.22f)), false, true);
        // 渡り道の上を歩ける：上面の高さに合わせ、両端はなだらかな坂にする
        {
            float L = 4.2f * size, W = 1.15f * size, H = 0.32f * size, E = 0.9f * size;
            var rg = new GameObject("CausewayRamp"); rg.transform.SetParent(parent, true); rg.transform.position = new Vector3(pos.x, 0f, pos.z); rg.transform.rotation = Quaternion.Euler(0f, yaw + 90f, 0f);
            foreach (var (z0, z1, h0, h1) in new[] { (-L, L, H, H), (L, L + E, H, 0f), (-L - E, -L, 0f, H) })
            { var rz = rg.AddComponent<RampZone>(); rz.halfW = W; rz.z0 = z0; rz.z1 = z1; rz.h0 = h0; rz.h1 = h1; }
        }
    }

    // ---------- 天守（石垣と、反りのある屋根の重なり。遠景の建物） ----------
    public static void Tenshu(Transform parent, Vector3 pos, float size, float yaw)
    {
        var white = Cached("TenshuWall", () =>
        {
            var m = new M();
            float y = 0f; float[] w = { 4.2f, 3.4f, 2.7f, 2.0f, 1.4f };
            for (int k = 0; k < w.Length; k++) { m.Box(new Vector3(0, y + 0.9f, 0), new Vector3(w[k] * 0.5f, 0.9f, w[k] * 0.42f)); y += 2.6f; }
            return m;
        });
        var roof = Cached("TenshuRoof", () =>
        {
            var m = new M();
            float y = 1.9f; float[] w = { 4.2f, 3.4f, 2.7f, 2.0f, 1.4f };
            for (int k = 0; k < w.Length; k++)
            {
                m.Frustum(new Vector3(0, y, 0), new Vector3(0, y + 0.55f, 0), w[k] * 0.98f, w[k] * 0.46f, 4, Mathf.PI / 4f);
                y += 2.6f;
            }
            m.Frustum(new Vector3(0, y - 0.7f, 0), new Vector3(0, y + 0.1f, 0), 0.9f, 0.04f, 4, Mathf.PI / 4f);
            return m;
        });
        var stone = Cached("TenshuBase", () => { var m = new M(); m.Frustum(new Vector3(0, -0.2f, 0), new Vector3(0, 1.0f, 0), 6.4f, 4.4f, 4, Mathf.PI / 4f); return m; });
        var root = Root(parent, "Tenshu", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Base", stone, LitMat("TenshuStoneMat", null, new Color(0.34f, 0.34f, 0.36f)), false, false);
        var wr = new GameObject("Walls").transform; wr.SetParent(root, false); wr.localPosition = new Vector3(0, 1.0f, 0);
        BuildLakesideScene.MeshObject(wr, "Wall", white, LitMat("TenshuWallMat", null, new Color(0.78f, 0.78f, 0.80f)), false, false);
        BuildLakesideScene.MeshObject(wr, "Roof", roof, LitMat("TenshuRoofMat", null, new Color(0.18f, 0.20f, 0.26f)), false, false);
    }

    // ---------- 石の手水鉢（水がたまった石の鉢と竹の筧） ----------
    public static void Fountain(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        var stone = Cached("FountainStone", () =>
        {
            var m = new M();
            m.Box(new Vector3(0, 0.3f, 0), new Vector3(0.9f, 0.3f, 0.5f));
            m.Box(new Vector3(0, 0.62f, 0.44f), new Vector3(0.9f, 0.04f, 0.06f)); m.Box(new Vector3(0, 0.62f, -0.44f), new Vector3(0.9f, 0.04f, 0.06f));
            m.Box(new Vector3(0.84f, 0.62f, 0), new Vector3(0.06f, 0.04f, 0.5f)); m.Box(new Vector3(-0.84f, 0.62f, 0), new Vector3(0.06f, 0.04f, 0.5f));
            m.Frustum(new Vector3(-0.7f, 0.6f, 0), new Vector3(-0.7f, 1.5f, 0), 0.07f, 0.06f, 5);
            m.Frustum(new Vector3(-0.7f, 1.5f, 0), new Vector3(-0.15f, 1.38f, 0), 0.06f, 0.06f, 5);
            return m;
        });
        var water = Cached("FountainWater", () => { var m = new M(); m.Box(new Vector3(0, 0.6f, 0), new Vector3(0.8f, 0.02f, 0.4f)); return m; });
        var root = Root(parent, "Fountain", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stone", stone, LitMat("FountainStoneMat", null, new Color(0.34f, 0.35f, 0.34f)), true, true);
        BuildLakesideScene.MeshObject(root, "Water", water, EmissiveMat("FountainWaterMat", new Color(0.12f, 0.25f, 0.32f), new Color(0.05f, 0.14f, 0.2f)), false, false);
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.9f * size);
    }

    // ---------- 垂れ下がる蔓（高い枝から数本） ----------
    public static void Vines(Transform parent, Vector3 pos, float size, float yaw, int pick)
    {
        var mesh = Cached("Vines", () =>
        {
            var m = new M(); var r = new System.Random(950);
            for (int k = 0; k < 7; k++)
            {
                Vector3 b = new Vector3((float)(r.NextDouble() - 0.5) * 3f, 6.5f, (float)(r.NextDouble() - 0.5) * 1.2f);
                float len = 3.2f + (float)r.NextDouble() * 2.4f; Vector3 prev = b;
                for (int sgm = 1; sgm <= 5; sgm++)
                {
                    Vector3 cur = b + Vector3.down * len * sgm / 5f + new Vector3(Mathf.Sin(sgm * 1.3f + k) * 0.18f, 0, Mathf.Cos(sgm * 1.1f + k) * 0.12f);
                    m.Frustum(prev, cur, 0.035f, 0.03f, 4);
                    if (sgm % 2 == 0) m.Box(cur + new Vector3(0.12f, 0, 0), new Vector3(0.14f, 0.015f, 0.07f), 20f * k, 20f);
                    prev = cur;
                }
            }
            return m;
        });
        var root = Root(parent, "Vines", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Mesh", mesh, LitMat("VineMat", null, new Color(0.28f, 0.42f, 0.18f)), false, true);
    }

    // ---------- 苔むした階段ピラミッド（遠景の遺跡） ----------
    public static void Pyramid(Transform parent, Vector3 pos, float size, float yaw)
    {
        var stone = Cached("PyrStone", () =>
        {
            var m = new M();
            for (int k = 0; k < 7; k++) { float w = 7.5f - k * 0.95f; m.Box(new Vector3(0, 0.55f + k * 1.1f, 0), new Vector3(w * 0.5f, 0.55f, w * 0.5f)); }
            m.Box(new Vector3(0, 8.3f, 0), new Vector3(0.9f, 0.7f, 0.9f));
            return m;
        });
        var moss = Cached("PyrMoss", () =>
        {
            var m = new M();
            for (int k = 0; k < 7; k++) { float w = 7.5f - k * 0.95f; m.Box(new Vector3(0, 1.08f + k * 1.1f, 0), new Vector3(w * 0.5f + 0.03f, 0.06f, w * 0.5f + 0.03f)); }
            return m;
        });
        var root = Root(parent, "Pyramid", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stone", stone, LitMat("PyrStoneMat", null, new Color(0.52f, 0.50f, 0.40f)), false, false);
        BuildLakesideScene.MeshObject(root, "Moss", moss, LitMat("PyrMossMat", null, new Color(0.28f, 0.46f, 0.20f)), false, false);
    }

    // ---------- 溶岩の岩（赤く光る割れ目つきの暗い岩の柱の塊） ----------
    static Material MagmaMat() => ShaderMat("MagmaMat", "NONO/Magma", m => { });
    public static void Magma(Transform parent, Vector3 pos, float size, float yaw, int pick, bool obstacle)
    {
        int variant = Mathf.Abs(pick) % 4;
        var mesh = Cached("MagmaCluster" + variant, () =>
        {
            var rng = new System.Random(900 + variant); float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            var m = new M(); int n = 4 + variant;
            for (int i = 0; i < n; i++)
            {
                var b = new Vector3(R(-0.7f, 0.7f), -0.1f, R(-0.5f, 0.5f)); float h = R(0.7f, 1.9f), r = R(0.26f, 0.5f);
                var dir = Quaternion.Euler(R(-12, 12), 0, R(-12, 12)) * Vector3.up;
                m.Frustum(b, b + dir * h, r, r * 0.6f, 7, R(0, 3));
                m.Frustum(b + dir * h, b + dir * (h + R(0.15f, 0.4f)), r * 0.6f, r * 0.12f, 7, R(0, 3));
            }
            return m;
        });
        var root = Root(parent, "Magma", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Mesh", mesh, MagmaMat(), true, true);
        if (obstacle) BuildLakesideScene.Obstacle(parent, pos, 0.75f * size);
    }

    // ---------- 溶岩の川：点列（x, z, 幅）に沿って帯を作る。縁は透明に抜け、まわりを赤く照らす ----------
    public static void LavaRiver(Transform parent, string id, Vector3[] pts, bool water = false, Vector2 ford = default)
    {
        var m = new M(); var samples = new List<Vector3>();
        for (int i = 0; i + 1 < pts.Length; i++)
        {
            float len = Vector2.Distance(new Vector2(pts[i].x, pts[i].y), new Vector2(pts[i + 1].x, pts[i + 1].y));
            int n = Mathf.Max(2, Mathf.CeilToInt(len / 0.5f));
            for (int k = 0; k < n; k++) { float f = (float)k / n; samples.Add(new Vector3(Mathf.Lerp(pts[i].x, pts[i + 1].x, f), Mathf.Lerp(pts[i].y, pts[i + 1].y, f), Mathf.Lerp(pts[i].z, pts[i + 1].z, f))); }
        }
        samples.Add(pts[pts.Length - 1]);
        for (int i = 0; i < samples.Count; i++)
        {
            var a = samples[Mathf.Max(0, i - 1)]; var b = samples[Mathf.Min(samples.Count - 1, i + 1)];
            var d = new Vector2(b.x - a.x, b.y - a.y).normalized; var nrm = new Vector2(-d.y, d.x);
            float w = samples[i].z * (1f + 0.18f * Mathf.Sin(i * 0.9f)) / 0.9f;
            const int Across = 9;
            for (int c = 0; c < Across; c++)
            {
                float side = Mathf.Lerp(-1f, 1f, c / (float)(Across - 1));
                float x = samples[i].x + nrm.x * w * 0.5f * side, z = samples[i].y + nrm.y * w * 0.5f * side;
                m.v.Add(new Vector3(x, Ground(x, z) + (water ? 0.12f : 0.1f), z)); m.uv.Add(new Vector2(0.5f, c / (float)(Across - 1)));
            }
            if (i > 0)
                for (int c = 0; c < Across - 1; c++)
                {
                    int k0 = (i - 1) * Across + c, k1 = i * Across + c;
                    m.t.AddRange(new[] { k0, k1, k0 + 1, k0 + 1, k1, k1 + 1 });
                    m.t.AddRange(new[] { k0, k0 + 1, k1, k0 + 1, k1 + 1, k1 }); // 裏面も（向きが道筋の方向で変わるため、両面にする）
                }
        }
        // 面ごとに分けずに保存（ToMesh は面ごとに頂点を分けるので、ここでは自前で作る）
        var mesh = new Mesh { vertices = m.v.ToArray(), uv = m.uv.ToArray(), triangles = m.t.ToArray() };
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        string path = $"{BuildLakesideScene.Gen}/{id}River.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(mesh, path);
        var mat = BuildLakesideScene.Save(water ? WaterRiverMat() : LavaMat(), id + "RiverMat");
        BuildLakesideScene.MeshObject(parent, "LavaRiver", mesh, mat, false, false);
        // 岸：水際の低い縁から、盛り上がった土手、外側へ下がる斜面。ごつごつした高さで凹凸を出す
        {
            var bm = new List<Vector3>(); var bu = new List<Vector2>(); var bt = new List<int>();
            float[] fr = { 0.34f, 0.46f, 0.62f, 0.85f }; float[] hh = { 0.1f, 0.26f, 0.2f, 0.05f };
            for (int sgn = -1; sgn <= 1; sgn += 2)
            {
                int baseIdx = bm.Count;
                for (int i = 0; i < samples.Count; i++)
                {
                    var a0 = samples[Mathf.Max(0, i - 1)]; var b0 = samples[Mathf.Min(samples.Count - 1, i + 1)];
                    var d0 = new Vector2(b0.x - a0.x, b0.y - a0.y).normalized; var n0 = new Vector2(-d0.y, d0.x);
                    float w0 = samples[i].z * (1f + 0.18f * Mathf.Sin(i * 0.9f)) / 0.9f;
                    for (int c = 0; c < 4; c++)
                    {
                        float x = samples[i].x + n0.x * w0 * fr[c] * sgn, z = samples[i].y + n0.y * w0 * fr[c] * sgn;
                        float lump = (Mathf.PerlinNoise(x * 1.9f + 7f, z * 1.9f) - 0.4f) * 0.22f + (Mathf.PerlinNoise(x * 6f, z * 6f + 3f) - 0.5f) * 0.08f;
                        float h = Ground(x, z) + (c == 0 ? 0.09f : Mathf.Max(0.04f, hh[c] + lump));
                        bm.Add(new Vector3(x, h, z)); bu.Add(new Vector2(x * 0.5f, z * 0.5f));
                    }
                }
                for (int i = 1; i < samples.Count; i++)
                    for (int c = 0; c < 3; c++)
                    {
                        int k0 = baseIdx + (i - 1) * 4 + c, k1 = baseIdx + i * 4 + c;
                        bt.AddRange(new[] { k0, k1, k0 + 1, k0 + 1, k1, k1 + 1, k0, k0 + 1, k1, k0 + 1, k1 + 1, k1 });
                    }
            }
            var bmesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = bm.ToArray(), uv = bu.ToArray(), triangles = bt.ToArray() };
            bmesh.RecalculateNormals();
            { var up = new Vector3[bm.Count]; for (int ni = 0; ni < up.Length; ni++) up[ni] = Vector3.up; bmesh.normals = up; } // 表裏の面が重なって法線がゼロになるのを防ぐ（NaN → 白い光の玉の原因だった）
            bmesh.RecalculateBounds();
            string bp = $"{BuildLakesideScene.Gen}/{id}Bank.asset"; AssetDatabase.DeleteAsset(bp); AssetDatabase.CreateAsset(bmesh, bp);
            var bmat = water ? GrimeMat("RiverBankMat", null, new Color(0.36f, 0.30f, 0.22f), 0.9f, 0.7f, 0f) : GrimeMat("LavaBankMat", null, new Color(0.16f, 0.13f, 0.13f), 0.8f, 0f, 0.15f);
            BuildLakesideScene.MeshObject(parent, "Bank", bmesh, bmat, false, true);
            // 岸の石
            var rm = new M(); var rr = new System.Random(id.GetHashCode() & 0xffff);
            float R(float lo, float hi) => lo + (float)rr.NextDouble() * (hi - lo);
            for (int i = 0; i < samples.Count; i += 2)
            {
                if (ford.y > ford.x && samples[i].y > ford.x && samples[i].y < ford.y) continue;
                foreach (int sgn in new[] { -1, 1 })
                {
                    if (rr.NextDouble() < 0.45) continue;
                    var a0 = samples[Mathf.Max(0, i - 1)]; var b0 = samples[Mathf.Min(samples.Count - 1, i + 1)];
                    var d0 = new Vector2(b0.x - a0.x, b0.y - a0.y).normalized; var n0 = new Vector2(-d0.y, d0.x);
                    float w0 = samples[i].z * 1.1f; float f = R(0.30f, 0.6f);
                    float x = samples[i].x + n0.x * w0 * f * sgn, z = samples[i].y + n0.y * w0 * f * sgn;
                    float sz = R(0.08f, 0.26f); var pc = new Vector3(x, Ground(x, z) + sz * 0.3f, z);
                    rm.Box(pc, new Vector3(sz * R(0.8f, 1.5f), sz * R(0.5f, 0.9f), sz * R(0.8f, 1.4f)), R(0f, 180f), R(-18f, 18f));
                }
            }
            var rmesh = rm.ToMesh(id + "BankRocks");
            BuildLakesideScene.MeshObject(parent, "BankRocks", rmesh, GrimeMat(water ? "BankRockMat" : "LavaRockMat", null, water ? new Color(0.46f, 0.44f, 0.40f) : new Color(0.2f, 0.17f, 0.17f), 1f, water ? 0.5f : 0f, 0f), true, true);
        }
        float acc = 0f;
        for (int i = 0; i < samples.Count; i++)
        {
            if (i > 0) acc += Vector2.Distance(new Vector2(samples[i].x, samples[i].y), new Vector2(samples[i - 1].x, samples[i - 1].y));
            if ((i == 0 || acc > 1.2f) && !(ford.y > ford.x && samples[i].y > ford.x && samples[i].y < ford.y)) { if (i > 0) acc = 0f; BuildLakesideScene.Obstacle(parent, new Vector3(samples[i].x, 0, samples[i].y), samples[i].z * 0.42f); }
        }
        for (int i = 0; i < samples.Count && !water; i += 9)
        {
            var lg = new GameObject("LavaLight"); lg.transform.SetParent(parent, false);
            lg.transform.position = new Vector3(samples[i].x, Ground(samples[i].x, samples[i].y) + 0.9f, samples[i].y);
            var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1f, 0.45f, 0.15f); l.intensity = 6f; l.range = 5f; l.shadows = LightShadows.None;
        }
    }
    // 池・沼の岸の石と土の盛り上がり。waterY は水面の高さ
    public static void ShoreRocks(Transform parent, string id, Vector2 center, float radius, float waterY, bool lava)
    {
        var m = new M(); var rr = new System.Random(id.GetHashCode() & 0xffff);
        float R(float lo, float hi) => lo + (float)rr.NextDouble() * (hi - lo);
        int n = Mathf.RoundToInt(radius * 9f);
        for (int i = 0; i < n; i++)
        {
            float a = R(0f, Mathf.PI * 2f), rad = radius * R(0.92f, 1.4f);
            float x = center.x + Mathf.Cos(a) * rad, z = center.y + Mathf.Sin(a) * rad;
            float sz = R(0.1f, 0.34f) * (rr.NextDouble() < 0.12 ? 2f : 1f);
            m.Box(new Vector3(x, Ground(x, z) + sz * 0.25f, z), new Vector3(sz * R(0.8f, 1.5f), sz * R(0.5f, 0.9f), sz * R(0.8f, 1.4f)), R(0f, 180f), R(-20f, 20f));
        }
        BuildLakesideScene.MeshObject(parent, "ShoreRocks", m.ToMesh(id + "ShoreRocks"), GrimeMat(lava ? "LavaRockMat" : "BankRockMat", null, lava ? new Color(0.2f, 0.17f, 0.17f) : new Color(0.46f, 0.44f, 0.40f), 1f, lava ? 0f : 0.5f, 0f), true, true);
    }
    static Material WaterRiverMat()
    {
        var m = new Material(Shader.Find("NONO/Toxic"));
        m.SetColor("_A", new Color(0.05f, 0.27f, 0.34f)); m.SetColor("_B", new Color(0.16f, 0.48f, 0.46f)); m.SetColor("_Rim", new Color(0.30f, 0.50f, 0.40f)); m.SetFloat("_Fade", 1f); m.SetFloat("_Foam", 0.9f); m.SetFloat("_Soft", 0.35f);
        return m;
    }
    static Material LavaMat()
    {
        var m = new Material(Shader.Find("NONO/Toxic"));
        m.SetColor("_A", new Color(0.50f, 0.07f, 0.02f)); m.SetColor("_B", new Color(0.85f, 0.38f, 0.07f)); m.SetColor("_Rim", new Color(0.07f, 0.04f, 0.035f)); m.SetFloat("_Fade", 1f); m.SetFloat("_Glow", 0.25f);
        return m;
    }

    // ---------- 大迷宮の石門（黄昏の地の北）。柱は高さ約5m、笠木に金の縁取り、頂に光る宝珠、両脇に石灯籠。門の中は暗い ----------
    static Material EmissiveMat(string name, Color baseColor, Color emission)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var nm = BuildLakesideScene.Lit(name, null, baseColor);
        nm.SetColor("_EmissionColor", emission); nm.EnableKeyword("_EMISSION"); nm.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        return mats[name] = BuildLakesideScene.Save(nm, name);
    }
    public static void StoneGate(Transform parent, Vector3 pos, float size, float yaw, bool obstacle)
    {
        var stone = Cached("GateStone", () =>
        {
            var m = new M();
            foreach (float x in new[] { -3.0f, 3.0f })
            {
                m.Box(new Vector3(x, 0.2f, 0), new Vector3(1.05f, 0.2f, 1.05f));           // 基壇
                m.Box(new Vector3(x, 0.55f, 0), new Vector3(0.92f, 0.15f, 0.92f));
                m.Frustum(new Vector3(x, 0.7f, 0), new Vector3(x, 4.9f, 0), 0.62f, 0.52f, 8, Mathf.PI / 8f); // 太い八角柱
                foreach (float by in new[] { 1.6f, 2.9f, 4.2f }) m.Frustum(new Vector3(x, by, 0), new Vector3(x, by + 0.14f, 0), 0.7f, 0.7f, 8, Mathf.PI / 8f); // 帯
                m.Box(new Vector3(x, 5.1f, 0), new Vector3(1.0f, 0.2f, 1.0f));              // 柱頭
                m.Box(new Vector3(x, 5.4f, 0), new Vector3(0.85f, 0.1f, 0.85f));
            }
            m.Box(new Vector3(0, 5.95f, 0), new Vector3(4.2f, 0.42f, 0.9f));                  // 楣（二段）
            m.Box(new Vector3(0, 6.6f, 0), new Vector3(4.6f, 0.26f, 1.0f));
            m.Box(new Vector3(0, 7.0f, 0), new Vector3(3.8f, 0.2f, 0.75f));                    // 冠
            foreach (float x in new[] { -4.5f, 4.5f }) m.Box(new Vector3(x, 6.95f, 0), new Vector3(0.28f, 0.28f, 0.28f)); // 隅飾り
            m.Box(new Vector3(0, 5.15f, 0), new Vector3(3.0f, 0.18f, 0.8f));                  // 通路の天井石
            foreach (float x in new[] { -5.4f, 5.4f })                                         // 袖壁（厚い石積み）
            {
                m.Box(new Vector3(x, 1.5f, 0), new Vector3(1.4f, 1.5f, 0.85f));
                m.Box(new Vector3(x, 3.05f, 0), new Vector3(1.55f, 0.12f, 1.0f));
                m.Box(new Vector3(x + Mathf.Sign(x) * 1.45f, 1.1f, 0), new Vector3(0.45f, 1.1f, 1.05f));        // 控え壁
                m.Box(new Vector3(x * 0.9f, 0.35f, -0.85f), new Vector3(0.9f, 0.35f, 0.3f));   // 根元の石段
            }
            m.Box(new Vector3(0, 0.12f, -1.5f), new Vector3(4.2f, 0.12f, 0.45f)); m.Box(new Vector3(0, 0.3f, -1.15f), new Vector3(3.9f, 0.1f, 0.4f)); // 門前の石段
            foreach (float x in new[] { -4.2f, 4.2f }) { m.Box(new Vector3(x, 0.15f, -1.5f), new Vector3(0.28f, 0.15f, 0.28f)); m.Frustum(new Vector3(x, 0.3f, -1.5f), new Vector3(x, 1.3f, -1.5f), 0.12f, 0.1f, 6); m.Box(new Vector3(x, 1.5f, -1.5f), new Vector3(0.24f, 0.2f, 0.24f)); m.Frustum(new Vector3(x, 1.7f, -1.5f), new Vector3(x, 2.0f, -1.5f), 0.3f, 0.04f, 4, Mathf.PI / 4f); } // 石灯籠
            return m;
        });
        var gold = Cached("GateGold", () =>
        {
            var m = new M();
            foreach (float x in new[] { -3.0f, 3.0f }) m.Frustum(new Vector3(x, 2.05f, 0), new Vector3(x, 2.25f, 0), 0.72f, 0.72f, 8, Mathf.PI / 8f);
            m.Box(new Vector3(0, 6.3f, -0.92f), new Vector3(4.2f, 0.04f, 0.03f)); m.Box(new Vector3(0, 6.88f, -1.02f), new Vector3(4.6f, 0.04f, 0.03f)); m.Box(new Vector3(0, 5.55f, -0.9f), new Vector3(4.15f, 0.05f, 0.03f));
            return m;
        });
        var orb = Cached("GateOrb", () =>
        {
            var m = new M();
            m.Frustum(new Vector3(0, 7.25f, 0), new Vector3(0, 7.55f, 0), 0.08f, 0.28f, 8); m.Frustum(new Vector3(0, 7.55f, 0), new Vector3(0, 7.9f, 0), 0.28f, 0.03f, 8);
            foreach (float x in new[] { -4.2f, 4.2f }) m.Box(new Vector3(x, 1.5f, -1.5f), new Vector3(0.1f, 0.12f, 0.1f));
            return m;
        });
        var dark = Cached("GateDark", () => { var m = new M(); m.Box(new Vector3(0, 2.5f, 0.05f), new Vector3(2.4f, 2.5f, 0.05f)); return m; });
        var root = Root(parent, "StoneGate", new Vector3(pos.x, Ground(pos.x, pos.z), pos.z), size, yaw);
        BuildLakesideScene.MeshObject(root, "Stone", stone, GrimeMat("GateStoneMat", "Assets/ThirdParty/Altar/Trim_Sheet_Diffuse.jpg", new Color(1.5f, 1.5f, 1.45f), 1.15f, 0.35f, 0f), true, true);
        BuildLakesideScene.MeshObject(root, "Gold", gold, EmissiveMat("GateGoldMat", new Color(0.78f, 0.58f, 0.18f), new Color(0.35f, 0.22f, 0.04f)), true, true);
        BuildLakesideScene.MeshObject(root, "Orb", orb, EmissiveMat("GateOrbMat", new Color(0.12f, 0.35f, 0.3f), new Color(0.18f, 0.95f, 0.75f) * 1.8f), false, false);
        BuildLakesideScene.MeshObject(root, "Dark", dark, LitMat("GateDarkMat", null, new Color(0.01f, 0.01f, 0.03f)), false, false);
        var lg = new GameObject("OrbLight"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, 7.8f, -0.4f);
        var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.2f, 1f, 0.78f); l.intensity = 6f; l.range = 8f; l.shadows = LightShadows.None;
        foreach (float x in new[] { -4.2f, 4.2f })
        {
            var f = new GameObject("LanternLight"); f.transform.SetParent(root, false); f.transform.localPosition = new Vector3(x, 1.5f, -1.8f);
            var fl = f.AddComponent<Light>(); fl.type = LightType.Point; fl.color = new Color(1f, 0.65f, 0.3f); fl.intensity = 4f; fl.range = 5f; fl.shadows = LightShadows.None;
        }
        if (obstacle)
        {
            var q = Quaternion.Euler(0, yaw, 0);
            foreach (float x in new[] { -3.0f, 3.0f }) BuildLakesideScene.Obstacle(parent, pos + q * new Vector3(x * size, 0, 0), 0.62f * size);
            foreach (float x in new[] { -4.0f, -4.7f, -5.4f, -6.1f, -6.8f, -7.4f, 4.0f, 4.7f, 5.4f, 6.1f, 6.8f, 7.4f }) BuildLakesideScene.Obstacle(parent, pos + q * new Vector3(x * size, 0, 0), 0.62f * size);
            foreach (float x in new[] { -4.2f, 4.2f }) BuildLakesideScene.Obstacle(parent, pos + q * new Vector3(x * size, 0, -1.5f * size), 0.3f * size);
            // 門前の石段は坂として登れる
        }
        {
            var rg = new GameObject("GateRamp"); rg.transform.SetParent(parent, true); rg.transform.position = pos; rg.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var rz = rg.AddComponent<RampZone>(); rz.halfW = 3.9f * size; rz.z0 = -1.95f * size; rz.z1 = -0.75f * size; rz.h0 = 0f; rz.h1 = 0.4f * size;
        }
        // 入口（歩いて入ると大迷宮へ）：門の下の通路に置く Trigger
        var trg = new GameObject("LabEntrance"); trg.transform.SetParent(parent, true);
        trg.transform.position = pos + Quaternion.Euler(0, yaw, 0) * new Vector3(0, 3.0f, -0.7f * size); trg.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var box = trg.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(4.4f * size, 7.0f, 2.0f * size);
        var exit = trg.AddComponent<RegionExit>();
        BuildLakesideScene.Set(exit, "scene", p => p.stringValue = "Labyrinth");
        BuildLakesideScene.Set(exit, "spawn", p => p.vector2Value = Vector2.zero);
        BuildLakesideScene.Set(exit, "row", p => p.intValue = 4);
    }
}
