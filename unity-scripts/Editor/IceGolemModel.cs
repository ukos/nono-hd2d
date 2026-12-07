using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// 氷のゴーレムの体を、先のとがった氷の柱の束で作る（胴・頭・背のとげ・両腕・両脚）。
// 柱は角ばった面（フラットシェーディング）で、根元から先へ細くなり、先端は尖る。高さは約5m（実際の大きさは ModelCreature が合わせる）。
public static class IceGolemModel
{
    class Mesher
    {
        public bool blunt; public int sideMul = 1; // 石柱：先は平ら、角数と段数を増やす
        public List<Vector3> v = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); public List<(Vector3 b, Vector3 d, float len, int tri0)> axes = new List<(Vector3, Vector3, float, int)>();
        // 柱：base から dir へ長さ len。根元の半径 r、sides 角形、段ごとに少しねじって細くなり、先は尖る
        public void Pillar(Vector3 b, Vector3 dir, float len, float r, int sides, float twist, System.Random rng)
        {
            dir.Normalize(); axes.Add((b, dir, len, t.Count / 3));
            Vector3 u = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.right : Vector3.up).normalized, w = Vector3.Cross(dir, u);
            sides *= sideMul;
            float[] h = { 0f, 0.22f, 0.45f, 0.62f, 0.78f, 0.9f };
            float[] k = { 1f, 1.08f, 0.96f, 0.8f, 0.58f, 0.32f };
            if (blunt) { h = new[] { 0f, 0.12f, 0.25f, 0.4f, 0.55f, 0.7f, 0.85f, 0.94f, 0.985f }; k = new[] { 1f, 1.04f, 0.98f, 1.03f, 0.97f, 1.02f, 0.98f, 0.94f, 0.86f }; }
            int rings = h.Length;
            int s0 = v.Count;
            float off = (float)rng.NextDouble() * 6.28f;
            for (int i = 0; i < rings; i++)
            {
                Vector3 c = b + dir * len * h[i];
                for (int j = 0; j < sides; j++)
                {
                    float a = off + j * Mathf.PI * 2f / sides + twist * i;
                    float jag = 1f + 0.12f * Mathf.Sin(j * 2.3f + i * 1.7f + off); // 面の大きさをふぞろいに
                    v.Add(c + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * r * k[i] * jag); uv.Add(new Vector2(j / (float)sides * 2f, h[i] * len * 0.5f));
                }
            }
            int tip = v.Count; v.Add(b + dir * len); uv.Add(new Vector2(0f, len * 0.5f));
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = s0 + i * sides + j, bb = s0 + i * sides + (j + 1) % sides, c = a + sides, d = bb + sides;
                    t.AddRange(new[] { a, c, bb, bb, c, d });
                }
            for (int j = 0; j < sides; j++) t.AddRange(new[] { s0 + (rings - 1) * sides + j, tip, s0 + (rings - 1) * sides + (j + 1) % sides });
        }
        // 面ごとに頂点を分けて法線を面の向きにそろえる（角ばった氷）。外向きになるよう巻き方向を直す
        public Mesh ToMesh(string name, Vector3 inside)
        {
            int ax = 0;
            var nv = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<int>();
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                int a = t[i], b = t[i + 1], c = t[i + 2];
                while (ax + 1 < axes.Count && axes[ax + 1].tri0 <= i / 3) ax++;
                Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]); Vector3 ctr = (v[a] + v[b] + v[c]) / 3f;
                var A = axes[ax]; Vector3 on = A.b + A.d * Mathf.Clamp(Vector3.Dot(ctr - A.b, A.d), 0f, A.len); // この柱の軸上でいちばん近い点から外へ
                if (Vector3.Dot(n, ctr - on) < 0f) { int s = b; b = c; c = s; }
                nt.Add(nv.Count); nt.Add(nv.Count + 1); nt.Add(nv.Count + 2);
                nv.Add(v[a]); nv.Add(v[b]); nv.Add(v[c]); nu.Add(uv[a]); nu.Add(uv[b]); nu.Add(uv[c]);
            }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(nv); m.SetUVs(0, nu); m.SetTriangles(nt, 0); m.RecalculateNormals(); m.RecalculateBounds();
            string path = $"{BuildLakesideScene.Gen}/{name}.asset"; AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path);
            return m;
        }
        public int Tris => t.Count / 3;
    }

    static Transform Part(Transform parent, string name, Vector3 pos, Mesh mesh, Material mat)
    {
        var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
        g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; mr.receiveShadows = true;
        return g.transform;
    }
    static Transform Pivot(Transform parent, string name, Vector3 pos) { var g = new GameObject(name).transform; g.SetParent(parent, false); g.localPosition = pos; return g; }

    public static GameObject Build(Material mat, bool stone = false, int mult = 1)
    {
        string pre = stone ? "StoneGolem" : "IceGolem";
        var rng = new System.Random(77);
        float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        var root = new GameObject(pre).transform;
        var body = Pivot(root, "Body", Vector3.zero);
        int tris = 0;

        // 胴・頭・背のとげ（腰 y=1.9 から上）
        var tor = new Mesher { blunt = stone, sideMul = stone ? 2 : 1 };
        tor.Pillar(new Vector3(0, 1.8f, 0), Vector3.up, 2.3f, 0.55f, 10, 0.12f, rng);                                   // 背骨の太い柱
        for (int i = 0; i < 10 * mult; i++)                                                                                       // 胸の柱
        {
            float a = i * 36f / mult + R(-8, 8), rad = R(0.35f, 0.6f);
            var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rad, 1.8f + R(0f, 0.3f), Mathf.Sin(a * Mathf.Deg2Rad) * rad);
            var dir = new Vector3(p.x * 0.45f, 1f, p.z * 0.45f);
            tor.Pillar(p, dir, R(1.5f, 2.3f), R(0.2f, 0.32f), 8, R(-0.2f, 0.2f), rng);
        }
        foreach (float sx in new[] { -1f, 1f })                                                                           // 肩の大きな柱
        {
            for (int i = 0; i < 4 * mult; i++) tor.Pillar(new Vector3(sx * (0.7f + i * 0.12f / mult), 3.0f, R(-0.2f, 0.2f)), new Vector3(sx * (0.5f + i * 0.2f / mult), 1f, R(-0.3f, 0.3f)), R(1.1f, 1.7f), R(0.16f, 0.24f), 8, 0.1f, rng);
        }
        for (int i = 0; i < 7 * mult; i++)                                                                                        // 背中のとげ
            tor.Pillar(new Vector3(R(-0.7f, 0.7f), R(2.2f, 3.2f), -0.55f), new Vector3(R(-0.4f, 0.4f), R(0.5f, 1.1f), -1f), R(1.0f, 1.8f), R(0.12f, 0.2f), 7, 0.1f, rng);
        for (int i = 0; i < 9 * mult; i++)                                                                                        // 頭（中央の高い尖りと冠）
        {
            float a = i * 40f / mult;
            var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.2f, 3.9f, 0.1f + Mathf.Sin(a * Mathf.Deg2Rad) * 0.2f);
            tor.Pillar(p, new Vector3(p.x * 2.2f, 1f, (p.z - 0.1f) * 2.2f), i == 0 ? 1.2f : R(0.6f, 1.0f), i == 0 ? 0.2f : R(0.09f, 0.14f), 7, 0.1f, rng);
        }
        tor.Pillar(new Vector3(0, 3.6f, 0.15f), new Vector3(0, 1f, 0.15f), 1.3f, 0.3f, 9, 0.1f, rng);
        tris += tor.Tris; Part(body, "Torso", Vector3.zero, tor.ToMesh(pre + "_Torso", new Vector3(0, 2.9f, 0)), mat);

        // 腕：肩 y=3.3 から垂れる柱の束。先は地面へ向かって尖る
        Transform[] arms = new Transform[2];
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            var piv = Pivot(body, s == 0 ? "ArmL" : "ArmR", new Vector3(sx * 1.25f, 3.3f, 0.05f)); arms[s] = piv;
            var m = new Mesher { blunt = stone, sideMul = stone ? 2 : 1 };
            m.Pillar(Vector3.zero, new Vector3(sx * 0.12f, -1f, 0.1f), 2.3f, 0.42f, 10, 0.1f, rng);
            for (int i = 0; i < 6 * mult; i++)
            {
                float a = i * 60f / mult + R(-10, 10); var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.33f, -0.1f - R(0, 0.4f), Mathf.Sin(a * Mathf.Deg2Rad) * 0.33f);
                m.Pillar(p, new Vector3(p.x * 0.5f + sx * 0.1f, -1f, p.z * 0.5f + 0.1f), R(1.5f, 2.4f), R(0.14f, 0.24f), 8, R(-0.2f, 0.2f), rng);
            }
            for (int i = 0; i < 4; i++) m.Pillar(new Vector3(sx * 0.1f, -1.9f, 0.05f), new Vector3(Mathf.Cos(i * 1.6f) * 0.4f, -0.6f, Mathf.Sin(i * 1.6f) * 0.4f + 0.2f), R(0.8f, 1.2f), R(0.14f, 0.2f), 7, 0.1f, rng); // 拳のとげ
            tris += m.Tris; Part(piv, "Mesh", Vector3.zero, m.ToMesh(pre + "_Arm" + s, new Vector3(0, -1f, 0)), mat);
        }

        // 脚：腰 y=1.9 から地面へ。足元は尖る
        Transform[] legs = new Transform[2];
        for (int s = 0; s < 2; s++)
        {
            float sx = s == 0 ? -1f : 1f;
            var piv = Pivot(body, s == 0 ? "LegL" : "LegR", new Vector3(sx * 0.6f, 1.95f, 0f)); legs[s] = piv;
            var m = new Mesher { blunt = stone, sideMul = stone ? 2 : 1 };
            m.Pillar(Vector3.zero, new Vector3(sx * 0.05f, -1f, 0.04f), 1.95f, 0.5f, 10, 0.1f, rng);
            for (int i = 0; i < 6 * mult; i++)
            {
                float a = i * 60f / mult + R(-10, 10); var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.38f, -0.05f - R(0, 0.3f), Mathf.Sin(a * Mathf.Deg2Rad) * 0.38f);
                m.Pillar(p, new Vector3(p.x * 0.35f, -1f, p.z * 0.35f + 0.08f), R(1.5f, 1.95f), R(0.15f, 0.26f), 8, R(-0.2f, 0.2f), rng);
            }
            tris += m.Tris; Part(piv, "Mesh", Vector3.zero, m.ToMesh(pre + "_Leg" + s, new Vector3(0, -1f, 0)), mat);
        }
        Debug.Log(pre + " の三角形数: " + tris);

        var anim = root.gameObject.AddComponent<IceGolemAnim>();
        anim.body = body; anim.legL = legs[0]; anim.legR = legs[1]; anim.armL = arms[0]; anim.armR = arms[1];
        string path = BuildLakesideScene.Gen + "/" + pre + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, path);
        Object.DestroyImmediate(root.gameObject);
        return prefab;
    }
}
