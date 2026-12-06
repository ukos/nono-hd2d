using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 地方定義（データ）。lite 版の REGIONS（docs/hd2d-region-data-design-2026-11-18.md）と同じ考え方で、
// 地方を1つ足す作業を「ここへ1エントリ足す＋素材を置く」にする。
// 座標は Unity 側（地方の中心が x=0。lite の z は符号を反転）。lite の値を写すときは x - centerX、z は反転する。
public class RegionExitDef
{
    public string edge;        // "west" / "east"
    public float at;           // 出口の位置（x）。この x より外側が出口になる
    public string toScene;     // 行き先のシーン名。null ならまだ無い地方で、壁のまま
    public Vector2 spawn;      // 行き先での x, z
    public int row;            // 行き先での向き（2=東向き、6=西向き）
}

public class RegionNpc
{
    public string name;
    public string sheet;       // Assets/Art/Sprites/ のシート（3列×3行）
    public float height;
    public Vector2 pos;        // x, z
}

public class RegionScatter
{
    public string kind;        // "pine" / "rock" / "frost"（霜の草）
    public int count;
    public int seed;
    public Vector2 xRange;
    public float zCenter;      // 小道の線
    public float offMin, offMax;
    public Vector2 size;
}

public class RegionDef
{
    public string id, label, scene;
    public float centerX;
    public float minX, maxX, minZ, maxZ;     // 歩ける範囲（nono の中心）
    public Color fog;
    public float fogNear, fogFar;
    public Color sunColor;
    public float sunIntensity;
    public Color ambientSky, ambientEquator, ambientGround;
    public Color background;                 // カメラの背景色
    public float exposure;
    public bool snow;
    public Vector3 spawn;                    // 最初に入ったときの位置（x, 0, z）
    public List<RegionExitDef> exits = new List<RegionExitDef>();
    public List<RegionNpc> npcs = new List<RegionNpc>();
    public List<RegionScatter> scatter = new List<RegionScatter>();
}

public static class RegionDefs
{
    static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    // はじまりの野（湖畔）。専用の景観（湖・夕日・背景写真）は BuildLakesideScene が作る（lite の custom:'lake' にあたる）。
    // 東の端から白嶺の雪山へ。
    public static readonly RegionDef Hajimari = new RegionDef
    {
        id = "hajimari", label = "はじまりの野", scene = "Lakeside", centerX = 0f,
        minX = -15.5f, maxX = 15.5f, minZ = -8.6f, maxZ = 3.05f,
        spawn = new Vector3(0f, 0f, -0.6f),
        exits = { new RegionExitDef { edge = "east", at = 15.25f, toScene = "Hakurei", spawn = new Vector2(-14.8f, -0.4f), row = 2 } },
    };

    // 白嶺の雪山。lite の hakurei（centerX 340）を写した。西の端からはじまりの野へ。
    // 東・北・南の出口（大森林・終末の大地・群青の海）は、その地方を作るまで壁のまま。
    public static readonly RegionDef Hakurei = new RegionDef
    {
        id = "hakurei", label = "白嶺の雪山", scene = "Hakurei", centerX = 340f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xa9a7cf), fogNear = 14f, fogFar = 44f,
        sunColor = Hex(0xffb36b), sunIntensity = 1.55f, // 光は湖の夕景のまま
        ambientSky = Hex(0xb7bde6), ambientEquator = Hex(0xa6a9d0), ambientGround = Hex(0x8a8fb4),
        background = Hex(0x6f84cf), exposure = 0.25f, snow = true,
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        exits =
        {
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Lakeside", spawn = new Vector2(14.7f, -0.6f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.2f, toScene = null },
        },
        npcs = { new RegionNpc { name = "Shiro", sheet = "shiro_sheet.png", height = 1.02f, pos = new Vector2(5.6f, 1.5f) } },
        scatter =
        {
            new RegionScatter { kind = "pine", count = 16, seed = 71, xRange = new Vector2(-15.5f, 15.5f), zCenter = -0.6f, offMin = 4.6f, offMax = 8.6f, size = new Vector2(2.6f, 4.2f) },
            new RegionScatter { kind = "rock", count = 18, seed = 73, xRange = new Vector2(-16f, 16f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(0.9f, 1.8f) },
            new RegionScatter { kind = "frost", count = 70, seed = 79, xRange = new Vector2(-16f, 16f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.7f, 1.2f) },
            // 奥の低い針葉樹林（遠景の板の手前）。zCenter は絶対位置
            new RegionScatter { kind = "forest", count = 110, seed = 83, xRange = new Vector2(-34f, 36f), zCenter = 8.2f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.0f, 4.6f) },
        },
    };

    public static readonly RegionDef[] All = { Hajimari, Hakurei };

    // ビルドに入れるシーン（最初の地方が先頭）
    public static void RegisterScenes()
    {
        EditorBuildSettings.scenes = All
            .Where(r => System.IO.File.Exists($"Assets/Scenes/{r.scene}.unity"))
            .Select(r => new EditorBuildSettingsScene($"Assets/Scenes/{r.scene}.unity", true)).ToArray();
    }
}

// 地方ごとの共通部品：出現位置の処理、端の出口（Trigger）と壁
public static class RegionBuild
{
    public static void AddRegionParts(RegionDef def)
    {
        var root = new GameObject("Region").transform;
        var arrival = root.gameObject.AddComponent<RegionArrival>();
        BuildLakesideScene.Set(arrival, "snowTerrain", p => p.boolValue = def.snow);

        float centerZ = (def.minZ + def.maxZ) / 2f, depth = def.maxZ - def.minZ + 2f;
        foreach (var exit in def.exits)
        {
            if (exit.toScene == null) continue;
            bool east = exit.edge == "east";
            float outer = (east ? def.maxX : def.minX) + (east ? 0.8f : -0.8f); // 壁の中心
            var go = new GameObject("Exit_" + exit.edge + "_" + exit.toScene);
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3((exit.at + outer) / 2f, 1.5f, centerZ);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(Mathf.Abs(outer - exit.at), 3f, depth);
            var comp = go.AddComponent<RegionExit>();
            BuildLakesideScene.Set(comp, "scene", p => p.stringValue = exit.toScene);
            BuildLakesideScene.Set(comp, "spawn", p => p.vector2Value = exit.spawn);
            BuildLakesideScene.Set(comp, "row", p => p.intValue = exit.row);
        }
    }
}
