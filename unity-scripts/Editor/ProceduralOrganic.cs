using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// なめらかな有機物の部品（幹・樹冠の塊・葉の板）。ProceduralWorld の M は面ごとに法線を分けて角ばらせるが、
// こちらは頂点ごとに法線を持たせて丸く見せる。葉は透過つきの板に絵を貼る。
public class SmoothMesh
{
    public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>();

    void Tri(int a, int b, int c, bool flipCheck = true)
    {
        // 法線の向きに合わせて巻き方向をそろえる（表＝時計回り。法線 = cross(b-a, c-a)）
        Vector3 g = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        Vector3 avg = n[a] + n[b] + n[c];
        if (flipCheck && Vector3.Dot(g, avg) < 0f) { int s = b; b = c; c = s; }
        t.Add(a); t.Add(b); t.Add(c);
    }

    // 中心線 pts に沿った半径 rad の管。vScale は絵の縦の繰り返し（長さ1mあたり）
    public void Tube(Vector3[] pts, float[] rad, int sides, float uRep = 2f, float vPerM = 0.5f)
    {
        int s0 = v.Count; float run = 0f;
        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 d = (i < pts.Length - 1 ? pts[i + 1] - pts[i] : pts[i] - pts[i - 1]);
            if (i > 0 && i < pts.Length - 1) d = pts[i + 1] - pts[i - 1];
            d.Normalize();
            Vector3 u = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(d, u);
            if (i > 0) run += (pts[i] - pts[i - 1]).magnitude;
            for (int k = 0; k <= sides; k++)
            {
                float a = (k % sides) * Mathf.PI * 2f / sides;
                Vector3 r = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                v.Add(pts[i] + r * rad[i]); n.Add(r); uv.Add(new Vector2(k / (float)sides * uRep, run * vPerM));
            }
        }
        int ring = sides + 1;
        for (int i = 0; i < pts.Length - 1; i++)
            for (int k = 0; k < sides; k++)
            {
                int a = s0 + i * ring + k, b = a + 1, c = a + ring, e = c + 1;
                Tri(a, c, b); Tri(b, c, e);
            }
    }

    // 楕円体の塊。rough で表面をでこぼこにして、葉のかたまりらしくする
    public void Blob(Vector3 c, Vector3 radius, int rings, int sides, int seed, float rough = 0.18f, float uvScale = 3f)
    {
        var rng = new System.Random(seed); float ph = (float)rng.NextDouble() * 10f, ph2 = (float)rng.NextDouble() * 10f;
        int s0 = v.Count;
        for (int i = 0; i <= rings; i++)
        {
            float lat = Mathf.PI * i / rings; float y = Mathf.Cos(lat), r = Mathf.Sin(lat);
            for (int k = 0; k <= sides; k++)
            {
                float lon = (k % sides) * Mathf.PI * 2f / sides;
                Vector3 dir = new Vector3(r * Mathf.Cos(lon), y, r * Mathf.Sin(lon));
                float bump = 1f + rough * (Mathf.Sin(lon * 3f + ph) * Mathf.Cos(lat * 4f + ph2) * 0.6f + Mathf.Sin(lon * 7f + lat * 5f + ph2) * 0.4f);
                Vector3 p = new Vector3(dir.x * radius.x, dir.y * radius.y, dir.z * radius.z) * bump;
                v.Add(c + p);
                n.Add(new Vector3(dir.x / radius.x, dir.y / radius.y, dir.z / radius.z).normalized);
                uv.Add(new Vector2(k / (float)sides * uvScale, (1f - i / (float)rings) * uvScale));
            }
        }
        int ring = sides + 1;
        for (int i = 0; i < rings; i++)
            for (int k = 0; k < sides; k++)
            {
                int a = s0 + i * ring + k, b = a + 1, cc = a + ring, e = cc + 1;
                if (i > 0) Tri(a, cc, b);
                if (i < rings - 1) Tri(b, cc, e);
            }
    }

    // 曲がった葉の板。base から dir の向きへ長さ len、幅 wid、先が垂れる。rows 段に割って丸みを出す。絵は下が付け根・上が先
    public void LeafCard(Vector3 basePos, Vector3 dir, float len, float wid, float droop, int rows = 5)
    {
        int s0 = v.Count; dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir); if (side.sqrMagnitude < 1e-4f) side = Vector3.right; side.Normalize();
        Vector3 up = Vector3.Cross(dir, side).normalized;
        Vector3 prev = basePos;
        for (int i = 0; i <= rows; i++)
        {
            float f = i / (float)rows;
            Vector3 c = basePos + dir * len * f + Vector3.down * droop * f * f;
            Vector3 tan = (i < rows ? basePos + dir * len * ((i + 1) / (float)rows) + Vector3.down * droop * ((i + 1) / (float)rows) * ((i + 1) / (float)rows) - c : c - prev).normalized;
            Vector3 nrm = Vector3.Cross(tan, side).normalized; if (nrm.y < 0f) nrm = -nrm;
            // 葉の面を少し内側へ反らす（中央が高い）
            for (int k = 0; k < 2; k++)
            {
                float sx = k == 0 ? -1f : 1f;
                v.Add(c + side * sx * wid * 0.5f + nrm * 0.0f); n.Add((nrm + Vector3.up * 0.4f).normalized); uv.Add(new Vector2(k, f));
            }
            prev = c;
        }
        for (int i = 0; i < rows; i++)
        {
            int a = s0 + i * 2, b = a + 1, c2 = a + 2, e = a + 3;
            t.Add(a); t.Add(c2); t.Add(b); t.Add(b); t.Add(c2); t.Add(e); // 材質を Cull Off にして両面に見せる
        }
    }

    public Mesh ToMesh(string name)
    {
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds();
        string path = $"{BuildLakesideScene.Gen}/{name}.asset";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ---- 材質 ----
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    public static void Reset() { mats.Clear(); }
    static Texture2D Tex(string path, bool alpha)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default; imp.maxTextureSize = 256; imp.mipmapEnabled = true; imp.alphaIsTransparency = alpha;
            imp.mipMapsPreserveCoverage = alpha; imp.alphaTestReferenceValue = 0.4f; imp.wrapMode = alpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.anisoLevel = 2;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    // 葉（透過あり・両面）：NONO/Foliage
    public static Material Leaf(string name, string tex, Color tint)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var nm = new Material(Shader.Find("NONO/Foliage"));
        nm.SetTexture("_BaseMap", Tex(tex, true)); nm.SetColor("_BaseColor", tint);
        nm.SetFloat("_Leaf", 1f); nm.SetFloat("_Cutoff", 0.4f); nm.SetFloat("_Cull", 0f); nm.SetFloat("_Snow", 0f);
        return mats[name] = BuildLakesideScene.Save(nm, name);
    }
    // 樹冠（透過なしの葉のかたまり）：NONO/Foliage の幹用（_Leaf=0）だと暗いので葉として扱う
    public static Material Canopy(string name, string tex, Color tint)
    {
        if (mats.TryGetValue(name, out var m) && m) return m;
        var nm = new Material(Shader.Find("NONO/Foliage"));
        nm.SetTexture("_BaseMap", Tex(tex, false)); nm.SetColor("_BaseColor", tint);
        nm.SetFloat("_Leaf", 1f); nm.SetFloat("_Cutoff", 0f); nm.SetFloat("_Cull", 2f); nm.SetFloat("_Snow", 0f);
        return mats[name] = BuildLakesideScene.Save(nm, name);
    }
}
