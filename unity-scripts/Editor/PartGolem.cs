using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Asset の部品（柱・岩）を組み合わせたゴーレム 3 種と、その色違い。
//   A：Inferno の柱（トーテム型）  B：岩（浮遊型）  C：Altar の石柱（積み木型）
// 部品は関節（腕・脚の付け根）にぶら下げ、IceGolemAnim で歩くと手足を振る。B は部品がゆっくり浮き沈みする（PartFloat）。
public static class PartGolem
{
    class P { public string pack, fbx; public Vector3 basePos; public float size; public Vector3 rot; public bool byWidth; public Vector3 stretch = Vector3.one; public string pivot; }
    static P Q(string pack, string fbx, float x, float y, float z, float size, Vector3 rot, string pivot, bool byWidth = false, Vector3? stretch = null)
        => new P { pack = pack, fbx = fbx, basePos = new Vector3(x, y, z), size = size, rot = rot, byWidth = byWidth, pivot = pivot, stretch = stretch ?? Vector3.one };

    static P[] Design(char d)
    {
        const string I = "Inferno", M = "Mountain", Y = "Idyllic", A = "Altar";
        var v = Vector3.zero; var l = new System.Collections.Generic.List<P>();
        if (d == 'A')
        {
            foreach (float s in new[] { -1f, 1f })
            {
                string leg = s < 0 ? "LegL" : "LegR", arm = s < 0 ? "ArmL" : "ArmR";
                l.Add(Q(I, "ColumnBigBroken_001", s * 0.95f, 0f, 0f, 1.0f, v, leg)); l.Add(Q(I, "ColumnBig_001", s * 0.95f, 0.95f, 0f, 1.35f, v, leg)); l.Add(Q(I, "ColumnBig_001", s * 0.95f, 2.25f, 0f, 1.45f, v, leg));
                l.Add(Q(I, "ColumnBig_001", s * 2.55f, 4.5f, 0f, 2.0f, new Vector3(0, 0, s * 22f), arm, false, new Vector3(1.25f, 1f, 1.25f))); l.Add(Q(I, "ColumnBig_001", s * 3.15f, 2.45f, 0f, 2.1f, new Vector3(0, 0, s * -4f), arm, false, new Vector3(1.1f, 1f, 1.1f)));
            }
            l.Add(Q(I, "PedestalBig_001", 0, 3.65f, 0, 2.8f, v, "Body", true)); l.Add(Q(I, "ColumnBigBroken_001", 0, 4.2f, 0, 2.5f, v, "Body", false, new Vector3(1.6f, 1f, 1.4f)));
            l.Add(Q(I, "PedestalBig_001", 0, 6.7f, 0, 4.8f, v, "Body", true)); l.Add(Q(I, "ColumnBigBroken_002", 0, 7.4f, 0, 1.5f, v, "Body"));
        }
        else if (d == 'B')
        {
            foreach (float s in new[] { -1f, 1f })
            {
                string leg = s < 0 ? "LegL" : "LegR", arm = s < 0 ? "ArmL" : "ArmR";
                l.Add(Q(M, "rock_set_03", s * 0.75f, 0f, 0.1f, 1.5f, new Vector3(0, s * 8, 0), leg, true)); l.Add(Q(M, "rock_set_02", s * 0.75f, 0.2f, 0f, 1.35f, v, leg, false, new Vector3(0.9f, 1f, 0.9f)));
                l.Add(Q(Y, "Rock_Big_02", s * 0.75f, 1.5f, 0f, 1.5f, new Vector3(0, 0, s * 90), leg, false, new Vector3(0.7f, 1f, 0.75f)));
                l.Add(Q(Y, "Rock_Big_01", s * 2.0f, 2.95f, 0f, 1.7f, new Vector3(0, 0, s * 90), arm, false, new Vector3(0.65f, 1f, 0.7f))); l.Add(Q(M, "rock_set_01", s * 2.15f, 1.75f, 0f, 1.15f, new Vector3(0, 0, 180f + s * 10), arm));
                l.Add(Q(M, "rock_set_04", s * 1.45f, 4.45f, 0f, 1.0f, new Vector3(0, s * 25, 0), "Body", true));
            }
            l.Add(Q(M, "rock_set_03", 0, 2.9f, 0, 2.4f, v, "Body", true)); l.Add(Q(M, "rock_set_02", 0, 3.2f, 0, 2.1f, v, "Body", false, new Vector3(1.45f, 1f, 1.25f))); l.Add(Q(M, "rock_set_01", 0, 5.25f, 0.05f, 0.95f, new Vector3(0, 20, 0), "Body"));
        }
        else
        {
            foreach (float s in new[] { -1f, 1f })
            {
                string leg = s < 0 ? "LegL" : "LegR", arm = s < 0 ? "ArmL" : "ArmR";
                l.Add(Q(A, "Broken_column", s * 0.85f, 0f, 0f, 1.4f, v, leg)); l.Add(Q(A, "Column_broken_small", s * 0.85f, 1.4f, 0f, 1.2f, v, leg)); l.Add(Q(A, "Stone_post_3", s * 0.9f, 2.55f, 0f, 1.4f, new Vector3(0, 0, s * -8f), leg));
                l.Add(Q(A, "Stone_post_1", s * 2.1f, 3.8f, 0f, 1.9f, new Vector3(0, 0, s * 25f), arm)); l.Add(Q(A, "Column_broken_small", s * 2.7f, 1.75f, 0f, 2.0f, new Vector3(0, 0, s * -3f), arm));
            }
            float[] ang = { -40, -20, 0, 20, 40 };
            for (int i = 0; i < 5; i++) l.Add(Q(A, "Column", (i - 2) * 0.42f, 2.55f, 0f, 1.25f, new Vector3(0, 0, ang[i]), "Body"));
            l.Add(Q(A, "Stone_post_2", 0, 3.3f, 0, 2.6f, v, "Body", false, new Vector3(2.1f, 1f, 1.5f))); l.Add(Q(A, "Stone_post_3", 0, 5.95f, 0, 1.5f, v, "Body"));
        }
        return l.ToArray();
    }

    static Material Variant(string variant, string name)
    {
        string path = BuildLakesideScene.Gen + "/PG_" + name + ".mat";
        Material m;
        if (variant == "ice")
        {
            m = BuildLakesideScene.Lit("PG_" + name, BuildLakesideScene.Tex("Assets/Art/Env/gtex_ice.jpg", true, FilterMode.Bilinear), new Color(0.88f, 0.97f, 1.08f));
            m.SetFloat("_Smoothness", 0.55f); m.SetFloat("_SpecularHighlights", 1f); m.DisableKeyword("_SPECULARHIGHLIGHTS_OFF"); EditorUtility.SetDirty(m); return m;
        }
        m = new Material(Shader.Find("NONO/Grime"));
        m.SetTexture("_MainTex", Texture2D.whiteTexture);
        m.SetColor("_Tint", variant == "white" ? new Color(1.25f, 1.24f, 1.2f) : variant == "gold" ? new Color(1.5f, 1.18f, 0.55f) : new Color(0.12f, 0.12f, 0.14f)); // gold：くすんだ金
        m.SetTexture("_DetailTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Rock/rock_09_diff_1k.jpg")); m.SetFloat("_DetailAmt", variant == "white" ? 0.22f : variant == "gold" ? 0.45f : 0.6f);
        m.SetFloat("_Dirt", variant == "white" ? 0.45f : variant == "gold" ? 0.8f : 0.5f); m.SetFloat("_Moss", variant == "white" ? 0.12f : 0f); m.SetFloat("_MossH", 1.2f); m.SetFloat("_Rust", 0f);
        return BuildLakesideScene.Save(m, "PG_" + name);
    }

    static GameObject Make(P p, string variant, string matName)
    {
        GameObject go;
        if (p.pack == "Altar")
        {
            go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ThirdParty/Altar/" + p.fbx + ".fbx"));
            var mat = variant == "orig" ? ProceduralRuins.AltarMat(false) : Variant(variant, matName);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;
        }
        else
        {
            go = PackModels.Make(null, p.pack, p.fbx, true, null);
            if (variant != "orig") { var mat = Variant(variant, matName); foreach (var r in go.GetComponentsInChildren<Renderer>()) { var ms = new Material[r.sharedMaterials.Length]; for (int i = 0; i < ms.Length; i++) ms[i] = mat; r.sharedMaterials = ms; } }
        }
        return go;
    }

    // 設計図 d（'A' 'B' 'C'）と色 variant（orig / white / black / ice）から、プレハブを作る。大きさの調整は呼び出し側（ModelCreature）
    public static GameObject Build(char d, string variant)
    {
        foreach (var pk in new[] { "Inferno", "Mountain", "Idyllic" }) PackModels.Prepare(pk, 512);
        string name = "PartGolem_" + d + "_" + variant;
        var root = new GameObject(name).transform;
        Transform Pivot(string n, Vector3 pos) { var t = new GameObject(n).transform; t.SetParent(root, false); t.position = pos; return t; }
        var parts = Design(d);
        float legTop = d == 'A' ? 3.6f : d == 'B' ? 2.9f : 2.55f, armTop = d == 'A' ? 6.5f : d == 'B' ? 4.4f : 5.4f, armX = d == 'A' ? 2.7f : d == 'B' ? 1.8f : 2.2f, legX = d == 'A' ? 0.95f : d == 'B' ? 0.75f : 0.85f;
        var body = Pivot("Body", Vector3.zero); var legL = Pivot("LegL", new Vector3(-legX, legTop, 0)); var legR = Pivot("LegR", new Vector3(legX, legTop, 0));
        var armL = Pivot("ArmL", new Vector3(-armX, armTop, 0)); var armR = Pivot("ArmR", new Vector3(armX, armTop, 0));
        // 肩・腕の付け根は Body の下にして、Body が揺れても一緒に動くようにする
        foreach (var t in new[] { legL, legR, armL, armR }) t.SetParent(body, true);
        foreach (var p in parts)
        {
            var go = Make(p, variant, d + "_" + variant); go.transform.SetParent(root, false);
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.Euler(p.rot); go.transform.localScale = Vector3.one;
            var b = PackModels.Bounds(go); float cur = p.byWidth ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            go.transform.localScale = Vector3.Scale(Vector3.one * (p.size / Mathf.Max(0.001f, cur)), p.stretch);
            b = PackModels.Bounds(go);
            go.transform.position += new Vector3(p.basePos.x - b.center.x, p.basePos.y - b.min.y, p.basePos.z - b.center.z);
            Transform piv = p.pivot == "LegL" ? legL : p.pivot == "LegR" ? legR : p.pivot == "ArmL" ? armL : p.pivot == "ArmR" ? armR : body;
            go.transform.SetParent(piv, true);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.receiveShadows = true; }
        }
        var anim = root.gameObject.AddComponent<IceGolemAnim>(); anim.body = body; anim.legL = legL; anim.legR = legR; anim.armL = armL; anim.armR = armR;
        if (d == 'B') root.gameObject.AddComponent<PartFloat>();
        string path = BuildLakesideScene.Gen + "/" + name + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path); Object.DestroyImmediate(root.gameObject);
        return prefab;
    }

    // 確認用：全部の色違いを 1 枚に並べる（-executeMethod PartGolem.Preview、-quit 付き・グラフィックあり）
    public static void Preview()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var lg = new GameObject("L").AddComponent<Light>(); lg.type = LightType.Directional; lg.transform.rotation = Quaternion.Euler(35, 150, 0); lg.intensity = 1.5f;
        RenderSettings.ambientLight = new Color(0.68f, 0.68f, 0.74f);
        var list = new (char, string)[] { ('A', "orig"), ('A', "white"), ('A', "gold"), ('B', "orig"), ('B', "ice"), ('C', "orig"), ('C', "white"), ('C', "black") };
        for (int i = 0; i < list.Length; i++)
        {
            var pf = Build(list[i].Item1, list[i].Item2); var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            go.transform.position = Vector3.zero; var b = PackModels.Bounds(go);
            float sc = 6.2f / b.size.y; go.transform.localScale = Vector3.one * sc; b = PackModels.Bounds(go);
            go.transform.position = new Vector3(i * 6.2f - b.center.x + 0f, -b.min.y, 0);
            go.GetComponent<IceGolemAnim>().enabled = false;
        }
        var cam = new GameObject("C").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.8f, 0.84f, 0.9f);
        cam.orthographic = true; cam.orthographicSize = 8.2f; cam.transform.position = new Vector3(3.5f * 6.2f, 3.4f, -30f);
        Directory.CreateDirectory("Screenshots"); var rt = new RenderTexture(2000, 560, 24); cam.targetTexture = rt; cam.aspect = 2000f / 560f; cam.Render(); cam.Render();
        RenderTexture.active = rt; var t2 = new Texture2D(2000, 560, TextureFormat.RGB24, false); t2.ReadPixels(new Rect(0, 0, 2000, 560), 0, 0); t2.Apply();
        File.WriteAllBytes("Screenshots/partgolem_all.png", t2.EncodeToPNG()); RenderTexture.active = null;
        Debug.Log("PARTGOLEM preview done");
    }
}
