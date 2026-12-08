using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Asset Store の素材（Assets/ThirdParty/Packs/<パック名>/）の置き方。
// FBX の材質は名前で matmap.json から画像を引き、URP Lit・汚し付き Grime・葉用 Foliage のどれかを作る。画像は 512 に縮めて容量を抑える。
public static class PackModels
{
    const string Root = "Assets/ThirdParty/Packs/";
    [System.Serializable] class Item { public string name, albedo, normal; public float[] color; public bool clip; }
    [System.Serializable] class Map { public List<Item> items; }
    static readonly Dictionary<string, Dictionary<string, Item>> maps = new Dictionary<string, Dictionary<string, Item>>();
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly HashSet<string> configured = new HashSet<string>();
    public static void Reset() { mats.Clear(); }

    static Dictionary<string, Item> MapOf(string pack)
    {
        if (maps.TryGetValue(pack, out var m)) return m;
        var d = new Dictionary<string, Item>();
        var js = JsonUtility.FromJson<Map>(File.ReadAllText(Root + pack + "/matmap.json"));
        foreach (var it in js.items) d[it.name] = it;
        return maps[pack] = d;
    }

    // 取り込み設定：モデルは圧縮、画像は 512（地形などは 1024）に縮めてクランチ圧縮
    static void Configure(string pack, int maxTex)
    {
        if (!configured.Add(pack)) return;
        var map = MapOf(pack);
        var normals = new HashSet<string>(); foreach (var it in map.Values) if (!string.IsNullOrEmpty(it.normal)) normals.Add(it.normal);
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + pack + "/Textures" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p); if (imp == null) continue;
            bool isN = normals.Contains(Path.GetFileName(p));
            imp.textureType = isN ? TextureImporterType.NormalMap : TextureImporterType.Default;
            imp.maxTextureSize = maxTex; imp.mipmapEnabled = true; imp.anisoLevel = 2;
            imp.crunchedCompression = true; imp.compressionQuality = 50;
            bool alpha = false; foreach (var it in map.Values) if (it.clip && it.albedo == Path.GetFileName(p)) alpha = true;
            imp.alphaIsTransparency = alpha; imp.mipMapsPreserveCoverage = alpha; imp.alphaTestReferenceValue = 0.4f;
            imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            imp.SaveAndReimport();
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + pack }))
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)); if (imp == null) continue;
            imp.isReadable = false; imp.importCameras = false; imp.importLights = false; imp.meshCompression = ModelImporterMeshCompression.Medium;
            if (!pack.StartsWith("Golem")) imp.importAnimation = false;
            imp.SaveAndReimport();
        }
    }

    // FBX の材質名 → matmap の材質名（パックごとの対応）。見つからなければ null
    static string Resolve(string pack, string slot, string fbx, out Color? baseColor, out bool forceClip)
    {
        baseColor = null; forceClip = false; var map = MapOf(pack);
        foreach (var c in new[] { slot, slot + "Texture", slot + "Textura" }) if (map.ContainsKey(c)) return c;
        string f = fbx;
        switch (pack)
        {
            case "Idyllic":
                if (slot.StartsWith("Trunk")) return f.StartsWith("Fir") ? "Fir_Bark" : "Tree_Bark";
                if (slot.StartsWith("Leaves")) return f.StartsWith("Fir") ? "Fir_Branch" : "Broadleaf_Green";
                if (slot.StartsWith("PlantBundle")) return "Plant";
                if (slot == "Lit")
                {
                    if (f.StartsWith("Bush_")) return f.Substring(0, 7);
                    if (f.StartsWith("Grass")) return "Grass_01";
                    return f;
                }
                break;
            case "Mountain":
                if (slot.StartsWith("TT_checker")) return "mountain_terrain_01";
                if (slot == "bark01") return "bark_01";
                if (slot == "beech leaf") { forceClip = true; return "leaves_01"; }
                break;
            case "Golem": if (slot.StartsWith("Default")) return "Giant01_Texture01"; break;
            case "ProNature":
                if (slot.StartsWith("TreesTrunk")) { baseColor = new Color(0.58f, 0.46f, 0.34f); return "M_Trunk_URP"; }
                if (slot.StartsWith("Stones")) { baseColor = new Color(0.5f, 0.47f, 0.44f); return "M_Stones_URP"; }
                if (slot.Contains("Pall") || slot.Contains("Leaf") || slot.StartsWith("Tress")) { forceClip = true; return "M_Foliage_Trees_URP"; }
                break;
        }
        return null;
    }

    public static void Prepare(string pack, int maxTex = 1024) { Configure(pack, maxTex); }
    static Texture2D Tex(string pack, string file) => string.IsNullOrEmpty(file) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(Root + pack + "/Textures/" + file);

    public static Material MaterialFor(string pack, string matName, bool grime, Color? tint = null, float moss = 0.25f, string fbx = "")
    {
        Color? baseOverride = null; bool forceClip = false;
        string resolved = Resolve(pack, matName, fbx, out baseOverride, out forceClip); if (resolved != null) matName = resolved;
        if (pack == "Idyllic")
        {   // 葉の絵が白っぽく、色は材質の色で付けている素材：緑に寄せる
            if (matName == "Fir_Branch") baseOverride = new Color(0.32f, 0.52f, 0.30f);
            else if (matName.StartsWith("Bush_0")) baseOverride = new Color(0.55f, 0.85f, 0.42f);
            else if (matName.StartsWith("Broadleaf_")) baseOverride = new Color(0.42f, 0.64f, 0.30f);
        }
        string key = pack + "|" + matName + "|" + forceClip + "|" + grime + "|" + (tint.HasValue ? tint.Value.ToString() : "") + "|" + moss;
        if (mats.TryGetValue(key, out var c) && c) return c;
        MapOf(pack).TryGetValue(matName, out var it);
        Color col = baseOverride ?? (it != null && it.color != null && it.color.Length >= 3 ? new Color(it.color[0], it.color[1], it.color[2], 1f) : Color.white);
        if (tint.HasValue) col *= tint.Value;
        var albedo = it != null ? Tex(pack, it.albedo) : null; var normal = it != null ? Tex(pack, it.normal) : null;
        Material m; string saveName = "Pk_" + pack + "_" + matName.Replace(" ", "") + (grime ? "_g" : "") + (tint.HasValue ? "_t" + Mathf.Abs(tint.Value.GetHashCode() % 9999) : "");
        if (it != null && (it.clip || forceClip))
        {
            m = new Material(Shader.Find("NONO/Foliage"));
            m.SetTexture("_BaseMap", albedo); m.SetColor("_BaseColor", col); m.SetFloat("_Leaf", 1f); m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0f); m.SetFloat("_Snow", 0f);
        }
        else if (grime)
        {
            m = new Material(Shader.Find("NONO/Grime"));
            m.SetTexture("_MainTex", albedo != null ? albedo : Texture2D.whiteTexture); m.SetColor("_Tint", col);
            m.SetFloat("_Dirt", 0.9f); m.SetFloat("_Moss", moss); m.SetFloat("_MossH", 1.2f); m.SetFloat("_Rust", 0f);
            if (pack == "Inferno") { m.SetTexture("_DetailTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Rock/rock_09_diff_1k.jpg")); m.SetFloat("_DetailAmt", 1f); m.SetFloat("_Dirt", 1.1f); } // ローポリに石の模様と汚し
        }
        else
        {
            m = BuildLakesideScene.Lit(saveName, albedo, col);
            m.SetFloat("_Smoothness", 0f); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.enableInstancing = true;
        }
        return mats[key] = BuildLakesideScene.Save(m, saveName);
    }

    // pos：地面の位置（高さは起伏に合わせる）。size：高さ[m]（byWidth なら水平の長い辺）
    public static GameObject Place(Transform parent, string pack, string fbx, Vector3 pos, float size, float yaw, bool byWidth = false, bool grime = false, Color? tint = null, float moss = 0.25f, bool shadows = true, int maxTex = 512, float vStretch = 1f)
    {
        Configure(pack, maxTex);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + pack + "/" + fbx + ".fbx");
        if (asset == null) throw new FileNotFoundException(Root + pack + "/" + fbx + ".fbx");
        var go = (GameObject)Object.Instantiate(asset, parent);
        go.name = fbx;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var ms0 = r.sharedMaterials; bool bb = false; foreach (var m0 in ms0) if (m0 != null && m0.name.Contains("Billboard")) bb = true;
            if (bb) { Object.DestroyImmediate(r.gameObject); continue; } // 遠景用の板は使わない
            var ms = r.sharedMaterials; var nm = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++) nm[i] = MaterialFor(pack, ms[i] != null ? ms[i].name : "", grime, tint, moss, fbx);
            r.sharedMaterials = nm;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f); go.transform.position = Vector3.zero; go.transform.localScale = Vector3.one;
        var b = Bounds(go);
        float cur = byWidth ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
        go.transform.localScale = new Vector3(1f, vStretch, 1f) * (size / Mathf.Max(0.001f, cur));
        b = Bounds(go);
        float g = Meadow.Height(pos.x, pos.z);
        go.transform.position += new Vector3(pos.x - b.center.x, g - 0.05f - b.min.y, pos.z - b.center.z);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        return go;
    }
    // パックの FBX を、材質を当てて生成するだけ（大きさ・位置は呼び出し側で決める。ゴーレムなど、部品を組み合わせるときに使う）
    public static GameObject Make(Transform parent, string pack, string fbx, bool grime = true, Color? tint = null, int maxTex = 512)
    {
        Configure(pack, maxTex);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + pack + "/" + fbx + ".fbx");
        if (asset == null) throw new FileNotFoundException(Root + pack + "/" + fbx + ".fbx");
        var go = (GameObject)Object.Instantiate(asset, parent); go.name = fbx;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var ms = r.sharedMaterials; var nm = new Material[ms.Length];
            for (int i = 0; i < ms.Length; i++) nm[i] = MaterialFor(pack, ms[i] != null ? ms[i].name : "", grime, tint, 0.25f, fbx);
            r.sharedMaterials = nm;
        }
        return go;
    }
    public static Bounds Bounds(GameObject go)
    {
        var b = new Bounds(); bool first = true;
        foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }

    // 確認用：モデルの大きさ、材質名と対応、ゴーレムの骨の名前をログへ（-executeMethod PackModels.Inspect）
    public static void Inspect()
    {
        foreach (var dir in Directory.GetDirectories(Root))
        {
            string pack = Path.GetFileName(dir); Configure(pack, 512);
            foreach (var f in Directory.GetFiles(dir, "*.fbx"))
            {
                var a = AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/')); if (a == null) continue;
                var go = Object.Instantiate(a); var b = Bounds(go);
                var names = new List<string>(); int tris = 0;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { foreach (var m in r.sharedMaterials) { string n = m != null ? m.name : "(null)"; bool ok = MapOf(pack).ContainsKey(n); names.Add(n + (ok ? "" : "?")); } var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3; else if (r is SkinnedMeshRenderer s && s.sharedMesh != null) tris += s.sharedMesh.triangles.Length / 3; }
                Debug.Log($"PACK {pack}/{Path.GetFileName(f)} size={b.size} tris={tris} mats=[{string.Join(",", new HashSet<string>(names))}]");
                if (pack == "Golem") { foreach (var t in go.GetComponentsInChildren<Transform>()) Debug.Log("BONE " + t.name + " depth=" + Depth(t) + " lp=" + t.localPosition.ToString("F2")); }
                Object.DestroyImmediate(go);
            }
        }
    }
    static int Depth(Transform t) { int d = 0; while (t.parent != null) { d++; t = t.parent; } return d; }
}
