using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// 置物の 3D モデル（Assets/ThirdParty）をシーンに置く部品。
// FBX の中から使う LOD のメッシュを1つだけ取り出し、URP のマテリアルを割り当てる。
public static class SceneryModels
{
    const string Root = "Assets/ThirdParty/";
    const string Gen = "Assets/Generated";
    const float Cutoff = 0.28f;

    public static int Triangles { get; private set; }
    public static void ResetCount() { Triangles = 0; materials.Clear(); }

    // FBX のマテリアル名 → (画像, 葉のように透過で抜くか, 色味)
    static readonly Dictionary<string, (string texture, bool foliage, Color tint)> Table =
        new Dictionary<string, (string, bool, Color)>
        {
            { "Trunk01", ("Oak/barkOak001.png", false, new Color(1.75f, 1.6f, 1.45f)) },
            { "Branches001", ("Oak/BranchesOak001.png", true, new Color(1.5f, 1.65f, 1.15f)) },
            { "BarkPoplar001_ALP", ("Poplar/Poplar_Bark001.png", false, new Color(1.4f, 1.3f, 1.2f)) },
            { "BranchesPoplar001_ALP", ("Poplar/BranchesPoplar001.png", true, new Color(0.85f, 0.98f, 0.72f)) },
            { "BranchesPoplar001_Billboard_ALP", ("Poplar/PoplarTree001_Billboard.png", true, new Color(0.45f, 0.45f, 0.55f)) },
            { "Tree_0Mat", ("Pine/bark01.png", false, new Color(0.6f, 0.55f, 0.55f)) },
            { "Tree_1Mat", ("Pine/pine_branch.png", true, new Color(0.55f, 0.6f, 0.62f)) },
            { "Material #25", ("Bush/T_Bush01_d.png", true, new Color(1.2f, 1.4f, 1.1f)) },
            { "Material #26", ("Bush/T_Bush02_d.png", true, new Color(0.9f, 1.15f, 0.95f)) },
            { "Material #28", ("Bush/T_Bush04_d.png", true, new Color(0.95f, 1.6f, 1.05f)) },
            { "defaultMat", ("Reeds/VL1X8_002.png", true, new Color(1.2f, 1.15f, 0.9f)) },
            { "rock_07", ("Rock/rock_07_diff_1k.jpg", false, new Color(1.5f, 1.4f, 1.35f)) },
            { "rock_09", ("Rock/rock_09_diff_1k.jpg", false, new Color(1.7f, 1.6f, 1.55f)) },
            { "rock_moss_set_02", ("Rock/rock_moss_set_02_diff_1k.jpg", false, new Color(1.2f, 1.5f, 1.15f)) },
            { "tree_stump_01", ("Stump/tree_stump_01_diff_1k.jpg", false, Color.white) },
            { "dead_tree_trunk", ("Drift/dead_tree_trunk_diff_1k.jpg", false, new Color(1.5f, 1.4f, 1.3f)) },
        };

    // 凹凸の画像（あるものだけ）
    static readonly Dictionary<string, string> Normals = new Dictionary<string, string>
    {
        { "rock_07", "Rock/rock_07_nor_gl_1k.jpg" },
        { "rock_moss_set_02", "Rock/rock_moss_set_02_nor_gl_1k.jpg" },
    };

    // 木と茂みは NONO/Foliage（裏から当たる夕日でもつぶれない陰影）を使う
    static readonly HashSet<string> Plants = new HashSet<string>
    {
        "Trunk01", "Branches001", "BarkPoplar001_ALP", "BranchesPoplar001_ALP", "Material #25", "Material #26", "Material #28",
    };

    // 雪の地方（白嶺の雪山）では、木・岩・草も NONO/Foliage で雪をかぶせる。(雪の量, 色味の上書き)
    public static bool Snow;
    // 森の地方：遠景用に暗くしてある松の色を、近くで見る色（緑）に戻す
    public static bool Bright;
    // 岩に苔をかぶせる地方（霞の竹林）：rock_07 / rock_09 を NONO/Grime（苔つき）で描く
    public static bool Mossy;
    static readonly Dictionary<string, Color> BrightTint = new Dictionary<string, Color>
    {
        { "Tree_0Mat", new Color(1.2f, 1.1f, 1.05f) }, { "Tree_1Mat", new Color(0.85f, 1.2f, 0.9f) },
    };
    static readonly Dictionary<string, (float amount, Color? tint)> SnowLook = new Dictionary<string, (float, Color?)>
    {
        { "Tree_0Mat", (0.5f, new Color(1.25f, 1.15f, 1.1f)) },
        { "Tree_1Mat", (1.0f, new Color(0.6f, 0.9f, 0.9f)) },
        { "rock_07", (0.85f, null) }, { "rock_09", (0.85f, null) }, { "rock_moss_set_02", (0.85f, new Color(1.5f, 1.4f, 1.3f)) },
        { "defaultMat", (0.55f, new Color(1.7f, 1.8f, 1.9f)) },
        { "tree_stump_01", (0.7f, null) }, { "dead_tree_trunk", (0.7f, null) },
        { "Material #25", (0.8f, null) }, { "Material #26", (0.8f, null) }, { "Material #28", (0.8f, new Color(1.2f, 1.5f, 1.3f)) },
        { "Trunk01", (0.5f, null) }, { "Branches001", (0.9f, null) }, { "BarkPoplar001_ALP", (0.5f, null) }, { "BranchesPoplar001_ALP", (0.9f, null) },
    };

    static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    static readonly Dictionary<string, Mesh> sharedMeshes = new Dictionary<string, Mesh>();
    static string curKey;
    static string Fnv(string k) { uint h = 2166136261; foreach (char c in k) { h ^= c; h *= 16777619; } return h.ToString("x8"); }

    // 取り込み設定。モデルは圧縮し、画像は用途ごとに解像度を絞る。
    public static void ConfigureImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root.TrimEnd('/') }))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.SaveAndReimport();
        }
        foreach (var entry in Table.Values)
        {
            string path = Root + entry.texture;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer == null) throw new FileNotFoundException(path);
            importer.textureType = TextureImporterType.Default;
            importer.maxTextureSize = path.Contains("rock_moss") ? 1024 : 512; // 葉の板も 512（容量削減）
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = entry.foliage;
            // 遠くで葉が痩せて消えないように、縮小しても透過の面積を保つ
            importer.mipMapsPreserveCoverage = entry.foliage;
            importer.alphaTestReferenceValue = Cutoff;
            importer.anisoLevel = 2;
            importer.SaveAndReimport();
        }
        foreach (var normal in Normals.Values)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(Root + normal);
            if (importer == null) throw new FileNotFoundException(Root + normal);
            importer.textureType = TextureImporterType.NormalMap;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
        }
    }

    static Material MaterialFor(string name)
    {
        if (Mossy && !Snow && (name == "rock_07" || name == "rock_09") && Table.TryGetValue(name, out var re))
        {
            string mk = name + "@moss";
            if (materials.TryGetValue(mk, out var mc)) return mc;
            var gm = new Material(Shader.Find("NONO/Grime"));
            gm.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + re.texture));
            gm.SetColor("_Tint", re.tint); gm.SetFloat("_Dirt", 0.5f); gm.SetFloat("_Moss", 1f); gm.SetFloat("_MossH", 1.6f); gm.SetFloat("_Rust", 0f);
            string gp = $"{Gen}/Scenery_{name}_moss.mat"; AssetDatabase.DeleteAsset(gp); AssetDatabase.CreateAsset(gm, gp);
            return materials[mk] = gm;
        }
        string key = Snow ? name + "@snow" : Bright && BrightTint.ContainsKey(name) ? name + "@bright" : name;
        if (materials.TryGetValue(key, out var cached)) return cached;
        if (!Table.TryGetValue(name, out var entry)) throw new System.ArgumentException("未登録のマテリアル名: " + name);

        bool snowy = Snow && SnowLook.TryGetValue(name, out _);
        var m = new Material(Shader.Find(Plants.Contains(name) || snowy ? "NONO/Foliage" : "Universal Render Pipeline/Lit"));
        if (Plants.Contains(name) || snowy)
        {
            m.SetFloat("_Leaf", entry.foliage ? 1f : 0f);
            m.SetFloat("_Cutoff", 0f);
            m.SetFloat("_Cull", (float)CullMode.Back);
            m.SetFloat("_Snow", snowy ? SnowLook[name].amount : 0f);
            if (snowy && SnowLook[name].tint.HasValue) entry.tint = SnowLook[name].tint.Value;
        }
        if (!Snow && Bright && BrightTint.TryGetValue(name, out var bright)) entry.tint = bright;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + entry.texture));
        m.SetColor("_BaseColor", entry.tint);
        m.SetFloat("_Smoothness", 0f);
        m.SetFloat("_SpecularHighlights", 0f);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.SetFloat("_EnvironmentReflections", 0f);
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if (entry.foliage)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", Cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", (float)CullMode.Off);
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        if (Normals.TryGetValue(name, out var bump))
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Root + bump));
            m.EnableKeyword("_NORMALMAP");
        }
        m.enableInstancing = true;

        string path = $"{Gen}/Scenery_{key.Replace(" ", "").Replace("#", "").Replace("@", "_")}.mat";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        materials[key] = m;
        return m;
    }

    // model: Assets/ThirdParty からの相対パス / mesh: 使うメッシュのオブジェクト名
    // size: 高さ（byWidth なら水平方向の長い辺）[m] / centerXZ: 原点がずれているモデルを中心に寄せる
    public static GameObject Place(Transform parent, string model, string mesh, Vector3 pos, float size,
        float yaw = 0f, bool byWidth = false, bool centerXZ = false, bool shadows = true, float clearBelow = 0f, bool denseLeaves = false, float simplify = 0f)
    {
        bool modify = simplify > 0f || denseLeaves || clearBelow > 0f;
        if (modify) size = Mathf.Round(size * 4f) / 4f; // 大きさを 0.25m 刻みに丸めて、同じ形の木は加工したメッシュを共有する（容量削減）
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + model);
        if (asset == null) throw new FileNotFoundException(Root + model);
        var renderers = asset.GetComponentsInChildren<MeshRenderer>(true);
        var source = renderers.Length == 1 ? renderers[0] : renderers.First(r => r.name == mesh);
        var sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;

        // 起伏に合わせて置く（傾いた所で浮かないように少し沈める）
        float ground = Meadow.Height(pos.x, pos.z);
        if (ground != 0f) pos.y += ground - 0.05f;

        var holder = new GameObject(Path.GetFileNameWithoutExtension(model));
        var child = new GameObject("Mesh");
        child.transform.SetParent(holder.transform, false);
        child.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
        child.transform.localScale = source.transform.lossyScale;
        child.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
        var mr = child.AddComponent<MeshRenderer>();
        mr.sharedMaterials = source.sharedMaterials.Select(m => MaterialFor(m.name)).ToArray();
        mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;

        Bounds b = mr.bounds;
        if (centerXZ) child.transform.position -= new Vector3(b.center.x, 0f, b.center.z);
        float current = byWidth ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        holder.transform.localScale = Vector3.one * (size / current);
        holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        holder.transform.position = pos;
        holder.transform.SetParent(parent, true);
        holder.isStatic = true;
        child.isStatic = true;

        if (modify)
        {
            string key = $"{model}|{mesh}|{size:F2}|{simplify:F2}|{denseLeaves}|{clearBelow:F2}|{Snow}";
            if (!sharedMeshes.TryGetValue(key, out var shared) || shared == null)
            {
                curKey = key;
            if (simplify > 0f)
            {
                sharedMesh = Simplify(sharedMesh, child.transform, pos, simplify);
                child.GetComponent<MeshFilter>().sharedMesh = sharedMesh;
            }
            if (denseLeaves)
            {
                sharedMesh = AddLeaves(sharedMesh, child.transform, pos, mr.sharedMaterials);
                child.GetComponent<MeshFilter>().sharedMesh = sharedMesh;
            }
            if (clearBelow > 0f)
            {
                sharedMesh = TrimLowBranches(sharedMesh, child.transform, pos, clearBelow, mr.sharedMaterials, size);
                child.GetComponent<MeshFilter>().sharedMesh = sharedMesh;
            }

                curKey = null; shared = sharedMesh; sharedMeshes[key] = shared;
            }
            sharedMesh = shared; child.GetComponent<MeshFilter>().sharedMesh = shared;
        }

        for (int i = 0; i < sharedMesh.subMeshCount; i++) Triangles += (int)(sharedMesh.GetIndexCount(i) / 3);
        return holder;
    }

    // 枝を払ったあと宙に浮いた葉を消す：払った高さの近くで、残った枝から離れている葉の面を捨てる
    static void RemoveFloatingLeaves(Mesh mesh, Transform t, float below, Material[] mats, float size)
    {
        float Reach = 0.3f * Mathf.Max(1f, size / 3.8f);
        var vertices = mesh.vertices;
        bool Foliage(int s) => mats[Mathf.Min(s, mats.Length - 1)].IsKeywordEnabled("_ALPHATEST_ON");
        Vector3 Centre(int[] tri, int i) => t.TransformPoint((vertices[tri[i]] + vertices[tri[i + 1]] + vertices[tri[i + 2]]) / 3f);

        var wood = new Dictionary<Vector3Int, List<Vector3>>();
        void Add(Vector3 p)
        {
            var key = Vector3Int.FloorToInt(p / Reach);
            if (!wood.TryGetValue(key, out var list)) wood[key] = list = new List<Vector3>();
            list.Add(p);
        }
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            if (Foliage(s)) continue;
            var tri = mesh.GetTriangles(s);
            for (int i = 0; i < tri.Length; i += 3)
            {
                Add(Centre(tri, i));
                for (int k = 0; k < 3; k++) Add(t.TransformPoint(vertices[tri[i + k]]));
            }
        }
        bool NearWood(Vector3 p)
        {
            var key = Vector3Int.FloorToInt(p / Reach);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (wood.TryGetValue(key + new Vector3Int(x, y, z), out var list))
                            foreach (var w in list)
                                if ((w - p).sqrMagnitude < Reach * Reach) return true;
            return false;
        }
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            if (!Foliage(s)) continue;
            var tri = mesh.GetTriangles(s);
            var kept = new List<int>(tri.Length);
            for (int i = 0; i < tri.Length; i += 3)
            {
                var c = Centre(tri, i);
                if (c.y >= below || NearWood(c)) { kept.Add(tri[i]); kept.Add(tri[i + 1]); kept.Add(tri[i + 2]); }
            }
            mesh.SetTriangles(kept, s);
        }
    }

    // 間引き：cell[m] の格子と画像上の近さが同じ頂点を1つにまとめ、潰れた面を捨てる
    static Mesh Simplify(Mesh source, Transform t, Vector3 foot, float cell)
    {
        var v = source.vertices;
        var n = source.normals;
        var uv = source.uv;
        var map = new Dictionary<(Vector3Int, Vector2Int), int>();
        var remap = new int[v.Length];
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        for (int i = 0; i < v.Length; i++)
        {
            var w = t.TransformPoint(v[i]) / cell;
            var key = (Vector3Int.RoundToInt(w), new Vector2Int(Mathf.RoundToInt(uv[i].x * 24f), Mathf.RoundToInt(uv[i].y * 24f)));
            if (!map.TryGetValue(key, out int j))
            {
                j = vertices.Count;
                map[key] = j;
                vertices.Add(v[i]);
                normals.Add(n[i]);
                uvs.Add(uv[i]);
            }
            remap[i] = j;
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, subMeshCount = source.subMeshCount };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var old = source.GetTriangles(s);
            var kept = new List<int>();
            for (int i = 0; i < old.Length; i += 3)
            {
                int a = remap[old[i]], b = remap[old[i + 1]], c = remap[old[i + 2]];
                if (a != b && b != c && c != a) { kept.Add(a); kept.Add(b); kept.Add(c); }
            }
            mesh.SetTriangles(kept, s);
        }
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        Save(mesh, "Simplified", foot);
        return mesh;
    }

    // 葉を増やす：葉の面だけを幹のまわりに回して少し縮めた複製を2組重ねる
    static Mesh AddLeaves(Mesh source, Transform t, Vector3 foot, Material[] mats)
    {
        var vertices = new List<Vector3>(source.vertices);
        var normals = new List<Vector3>(source.normals);
        var tangents = new List<Vector4>(source.tangents);
        var uv = new List<Vector2>(source.uv);
        var submeshes = new List<int>[source.subMeshCount];
        int count = vertices.Count;
        for (int s = 0; s < source.subMeshCount; s++) submeshes[s] = new List<int>(source.GetTriangles(s));

        var copies = new[] { (yaw: 47f, scale: new Vector3(0.9f, 0.96f, 0.9f)), (yaw: 163f, scale: new Vector3(0.78f, 1.02f, 0.78f)) };
        foreach (var copy in copies)
        {
            var move = t.worldToLocalMatrix * Matrix4x4.Translate(foot) *
                       Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, copy.yaw, 0f), copy.scale) *
                       Matrix4x4.Translate(-foot) * t.localToWorldMatrix;
            for (int s = 0; s < source.subMeshCount; s++)
            {
                if (!mats[Mathf.Min(s, mats.Length - 1)].IsKeywordEnabled("_ALPHATEST_ON")) continue;
                var added = new Dictionary<int, int>();
                foreach (int i in source.GetTriangles(s))
                {
                    if (!added.TryGetValue(i, out int n))
                    {
                        n = vertices.Count;
                        added[i] = n;
                        vertices.Add(move.MultiplyPoint3x4(vertices[i]));
                        if (normals.Count > i) normals.Add(move.MultiplyVector(normals[i]).normalized);
                        if (tangents.Count > i) tangents.Add(tangents[i]);
                        if (uv.Count > i) uv.Add(uv[i]);
                    }
                    submeshes[s].Add(n);
                }
            }
        }

        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, subMeshCount = source.subMeshCount };
        mesh.SetVertices(vertices);
        if (normals.Count == vertices.Count) mesh.SetNormals(normals);
        if (tangents.Count == vertices.Count) mesh.SetTangents(tangents);
        if (uv.Count == vertices.Count) mesh.SetUVs(0, uv);
        for (int s = 0; s < submeshes.Length; s++) mesh.SetTriangles(submeshes[s], s);
        mesh.RecalculateBounds();
        Save(mesh, "Leaves", foot);
        return mesh;
    }

    static void Save(Mesh mesh, string kind, Vector3 foot)
    {
        string path = curKey != null ? $"{Gen}/{kind}_{Fnv(curKey)}.asset" : $"{Gen}/{kind}_{Mathf.RoundToInt(foot.x * 10)}_{Mathf.RoundToInt(foot.z * 10)}.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
    }

    const float TrunkKeep = 0.45f; // 幹として残す半径[m]

    // 下枝払い：幹の周り以外で height より低い面を削った複製を作る（キャラに葉が被さらないように）
    static Mesh TrimLowBranches(Mesh source, Transform t, Vector3 foot, float height, Material[] mats, float size)
    {
        var mesh = Object.Instantiate(source);
        var vertices = mesh.vertices;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            var triangles = mesh.GetTriangles(s);
            float keep = mats[Mathf.Min(s, mats.Length - 1)].IsKeywordEnabled("_ALPHATEST_ON") ? TrunkKeep : 0.28f;
            keep *= Mathf.Max(1f, size / 3.8f);
            var kept = new List<int>(triangles.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var c = t.TransformPoint((vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f);
                bool low = c.y < foot.y + height && new Vector2(c.x - foot.x, c.z - foot.z).magnitude > keep;
                if (!low) { kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]); }
            }
            mesh.SetTriangles(kept, s);
        }
        RemoveFloatingLeaves(mesh, t, foot.y + height + 0.9f, mats, size);
        Save(mesh, "Trimmed", foot);
        return mesh;
    }
}
