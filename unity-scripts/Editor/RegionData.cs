using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 地方定義（データ）。lite 版の REGIONS（docs/hd2d-region-data-design-2026-11-18.md）と同じ考え方で、
// 地方を1つ足す作業を「ここへ1エントリ足す＋素材を置く」にする。
// 座標は Unity 側（地方の中心が x=0。lite の z は符号を反転）。lite の値を写すときは x - centerX、z は反転する。
// 世界地図は docs/hd2d-world-map-alignment-2026-11-19.md（4×4 の大地方グリッド、北が上）。
public class RegionExitDef
{
    public string edge;        // "west" / "east" / "north" / "south"
    public float at;           // 出口の位置（west/east は x、north/south は z）。この位置より外側が出口になる
    public string toScene;     // 行き先のシーン名。null ならまだ無い地方で、壁のまま
    public Vector2 spawn;      // 行き先での x, z
    public int row;            // 行き先での向き（0=南 2=東 4=北 6=西）
}

public class RegionNpc
{
    public string name;
    public string sheet;       // Assets/Art/Sprites/ のシート（3列×3行）
    public float height;
    public Vector2 pos;        // x, z
}

// 置物を乱数で散らす（小道の線 zCenter から offMin〜offMax 離れた所）。side: 0=両側 +1=奥側（北）だけ -1=手前側だけ
public class RegionScatter
{
    public string kind;        // pine / forest / oak / poplar / poplarRow / bush / rock / reed / log / stump
    public int count;
    public int seed;
    public Vector2 xRange;
    public float zCenter;
    public float offMin, offMax;
    public Vector2 size;
    public int side;
}

// 決まった場所に1つ置く物（大岩など）
public class RegionProp
{
    public string kind;        // rock / log / stump
    public Vector2 pos;
    public float size;
    public float yaw;
    public float obstacle;     // 当たり判定の半径（0 ならなし）
}

public class RegionDef
{
    public string id, label, scene;
    public string kind = "land";             // land=地面の上の地方 / sea=湖と同じ水辺の地方
    public float centerX;
    public float minX, maxX, minZ, maxZ;     // 歩ける範囲（nono の中心）
    public Color fog;
    public float fogNear, fogFar;
    public Color sunColor;
    public float sunIntensity;
    public Color ambientSky, ambientEquator, ambientGround;
    public Color background;                 // カメラの背景色
    public float exposure;
    public bool snow;                        // 木・岩・草に雪をかぶせる
    public float treeSimplify;               // 木の間引き（頂点をまとめる格子の大きさ[m]。0 でなし）
    public bool brightPines;                 // 松を近くで見る色（緑）にする
    public float relief = 1f;                // 起伏の強さ（rolling の地方で Meadow.Height に掛ける）
    public bool rolling;                     // 起伏のある地形（Meadow.Height の地方用の式）
    public string groundDiffuse, groundNormal;
    public Color groundTint = Color.white, pathTint = Color.white;
    public float sparkle;                    // 地面のきらめき（雪だけ）
    public float soft;                       // 地面のふかふか感（0〜1）
    public string golem;                     // 巨大なゴーレム（sand / ice / lava / snow / wood / machine）か、龍（dragon）。地方ごとの現れ方は Golem.cs
    public bool sandstorm;                   // 砂嵐（砂の筋と砂ぼこり、ときどき突風で見通しが短くなる）
    public string footprint;                 // 足跡："snow" / "sand"（時間で薄れて消える）
    public string backdrop;                  // 遠景の写真（Assets/Art/Env/）
    public Color backdropTint = new Color(0.95f, 0.95f, 1f);
    public int motes;                        // 漂う光の数
    public Color moteColor = Color.white;
    public Vector3 spawn;                    // 最初に入ったときの位置（x, 0, z）
    public List<Vector2> keepClear = new List<Vector2>(); // 到着位置（置物を避ける）
    public List<RegionExitDef> exits = new List<RegionExitDef>();
    public List<RegionNpc> npcs = new List<RegionNpc>();
    public List<RegionScatter> scatter = new List<RegionScatter>();
    public List<RegionProp> props = new List<RegionProp>();
    public Color mist; public int mistCount;  // 低い霧（加算の板の色と枚数）
    public bool marsh;                       // kind=sea の水辺を沼にする（泥の岸・葦・木・ホタル）
    public bool poolWater;                   // 池をオアシスの水にする（平ら）
    public bool riverWater; public Vector2 ford;  // river を水の小川にする／歩いて渡れる区間（z の範囲）
    public Vector3[] river;                  // 溶岩の川（x, z, 幅の点列）
    public bool poolLava;                    // 池を溶岩にする
    public bool poolIce;                     // 池を凍った湖にする
    public Vector3 pool;                     // 毒の池（x, z, 半径。半径0でなし）
    public Vector3[] grassPatches;           // 草むら（x, z, 半径）。はじまりの野と同じ草を、池ぐらいの広さで生やす
}

public static class RegionDefs
{
    static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

    // はじまりの野（湖畔）。専用の景観（湖・夕日・背景写真）は BuildLakesideScene が作る（lite の custom:'lake' にあたる）。
    // 地図の左上（行0・列0）。南＝天嶺の霊峰。北の湖は歩いても地方は変わらない（東は氷河＝未作成）。
    public static readonly RegionDef Hajimari = new RegionDef
    {
        id = "hajimari", label = "はじまりの野", scene = "Lakeside", centerX = 0f,
        minX = -15.5f, maxX = 15.5f, minZ = -8.6f, maxZ = 3.05f,
        spawn = new Vector3(0f, 0f, -0.6f),
        exits =
        {
            new RegionExitDef { edge = "east", at = 15.25f, toScene = "Hyouga", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
            new RegionExitDef { edge = "south", at = -8.1f, toScene = "Reihou", spawn = new Vector2(0f, 4.2f), row = 0 },
        },
    };

    // 白嶺の雪山（lite の hakurei、centerX 340）。北＝天嶺の霊峰、東＝灼砂の砂漠。西は地図の端、南（紅蓮の火山）は未作成。
    public static readonly RegionDef Hakurei = new RegionDef
    {
        id = "hakurei", label = "白嶺の雪山", scene = "Hakurei", golem = "snow", centerX = 340f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xb4b8dc), fogNear = 12f, fogFar = 42f,
        sunColor = Hex(0xffc29a), sunIntensity = 1.7f, // 低い夕日。影は青く
        ambientSky = Hex(0x93a6e2), ambientEquator = Hex(0x7488cc), ambientGround = Hex(0x5a6aa0),
        background = Hex(0x6f84cf), exposure = 0.25f, snow = true, rolling = true, relief = 1.6f,
        groundDiffuse = "Snow/snow_02_diff_1k.jpg", groundNormal = "Snow/snow_02_nor_gl_1k.jpg",
        groundTint = new Color(0.82f, 0.95f, 1.25f), pathTint = new Color(0.70f, 0.70f, 0.80f), sparkle = 1f, soft = 1f, footprint = "snow",
        backdrop = "backdrop_snow.jpg", motes = 150,
        pool = new Vector3(-3.4f, 1.8f, 3.8f), poolIce = true, moteColor = new Color(0.85f, 0.92f, 1f),
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Guren", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Reihou", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Kikai", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        props =
        {
            new RegionProp { kind = "torii", pos = new Vector2(1.6f, 4.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(-0.6f, 4.6f), size = 0.9f, yaw = 10f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(3.8f, 4.6f), size = 0.9f, yaw = -10f },
            new RegionProp { kind = "rock", pos = new Vector2(-9.8f, -3.7f), size = 3.3f, yaw = 30f, obstacle = 1.3f },
            new RegionProp { kind = "rock", pos = new Vector2(11.6f, -3.9f), size = 3.6f, yaw = 200f, obstacle = 1.4f },
            new RegionProp { kind = "rock", pos = new Vector2(13.4f, -2.4f), size = 2.2f, yaw = 80f, obstacle = 0.9f },
        },
        npcs = { new RegionNpc { name = "Shiro", sheet = "shiro_sheet.png", height = 1.02f, pos = new Vector2(5.6f, 1.5f) } },
        scatter =
        {
            new RegionScatter { kind = "pine", count = 30, seed = 71, xRange = new Vector2(-15.5f, 15.5f), zCenter = -0.6f, offMin = 4.6f, offMax = 8.6f, size = new Vector2(2.6f, 4.2f), side = 1 },
            new RegionScatter { kind = "rock", count = 18, seed = 73, xRange = new Vector2(-16f, 16f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(0.9f, 1.8f) },
            new RegionScatter { kind = "reed", count = 70, seed = 79, xRange = new Vector2(-16f, 16f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.7f, 1.2f) },
            // 奥の低い針葉樹林（遠景の板の手前）。zCenter は絶対位置
            new RegionScatter { kind = "forest", count = 160, seed = 83, xRange = new Vector2(-34f, 36f), zCenter = 8.2f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.0f, 4.6f), side = 1 },
        },
    };

    // 大森林（lite の daishinrin、centerX 85）。西＝天嶺の霊峰、東＝黄昏の地、南＝灼砂の砂漠。北（氷河）はまだ壁。
    public static readonly RegionDef Daishinrin = new RegionDef
    {
        id = "daishinrin", label = "大森林", scene = "Daishinrin", golem = "wood", centerX = 85f,
        minX = -16.4f, maxX = 17.5f, minZ = -8.0f, maxZ = 2.6f,
        fog = Hex(0x5a4a34), fogNear = 9f, fogFar = 32f,
        sunColor = Hex(0xffd08a), sunIntensity = 1.8f,
        ambientSky = Hex(0xa49064), ambientEquator = Hex(0x80745a), ambientGround = Hex(0x3a4a34),
        background = Hex(0x1e2b26), exposure = 0.45f, rolling = true, relief = 1.7f, brightPines = true, treeSimplify = 0.14f,
        groundDiffuse = "ForestFloor/forest_leaves_02_diff_1k.jpg", groundNormal = "ForestFloor/forest_leaves_02_nor_gl_1k.jpg",
        groundTint = new Color(0.62f, 0.84f, 0.66f), pathTint = new Color(0.80f, 0.74f, 0.66f), sparkle = 0f,
        backdrop = "backdrop_forest.jpg", backdropTint = new Color(0.9f, 0.9f, 0.95f), motes = 70, moteColor = new Color(0.9f, 1f, 0.7f),
        spawn = new Vector3(-14.6f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "north", at = 2.1f, toScene = "Hyouga", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.9f, toScene = "Reihou", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.0f, toScene = "Tasogare", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Kikai", spawn = new Vector2(0f, 4.2f), row = 0 },
        },
        npcs = { new RegionNpc { name = "Yoru", sheet = "yoru_sheet.png", height = 1.1f, pos = new Vector2(5f, 1.2f) } },
        scatter =
        {
            new RegionScatter { kind = "pk:Pagan/Bush_2|wo", count = 14, seed = 1801, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 7.4f, size = new Vector2(1.2f, 2.0f) },
            new RegionScatter { kind = "pk:Pagan/Tree_1|o", count = 6, seed = 1803, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.5f, offMax = 7.6f, size = new Vector2(4.0f, 5.5f), side = 1 },
            new RegionScatter { kind = "pk:Pagan/Grass_1|ws", count = 40, seed = 1805, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.2f, offMax = 7.4f, size = new Vector2(0.5f, 0.8f) },
            new RegionScatter { kind = "oak", count = 10, seed = 7, xRange = new Vector2(-16f, 17f), zCenter = -0.4f, offMin = 3.6f, offMax = 6.6f, size = new Vector2(4.6f, 6.4f), side = 1 },
            new RegionScatter { kind = "poplar", count = 10, seed = 9, xRange = new Vector2(-16f, 17f), zCenter = -0.4f, offMin = 3.2f, offMax = 7.2f, size = new Vector2(4.4f, 6.6f), side = 1 },
            new RegionScatter { kind = "bush", count = 30, seed = 13, xRange = new Vector2(-16f, 17f), zCenter = -0.4f, offMin = 1.6f, offMax = 7.4f, size = new Vector2(0.8f, 1.5f) },
            new RegionScatter { kind = "rock", count = 8, seed = 17, xRange = new Vector2(-16f, 17f), zCenter = -0.4f, offMin = 2.0f, offMax = 7.0f, size = new Vector2(0.7f, 1.3f) },
            new RegionScatter { kind = "pine", count = 24, seed = 31, xRange = new Vector2(-16f, 17f), zCenter = 2.6f, offMin = 1.2f, offMax = 4.4f, size = new Vector2(3.4f, 5.2f), side = 1 },
            new RegionScatter { kind = "forest", count = 30, seed = 19, xRange = new Vector2(-34f, 36f), zCenter = 7.2f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.4f, 5.0f), side = 1 },
            new RegionScatter { kind = "poplarRow", count = 170, seed = 23, xRange = new Vector2(-40f, 42f), zCenter = 10.5f, offMin = 0f, offMax = 3.4f, size = new Vector2(5.4f, 8.6f), side = 1 },
            new RegionScatter { kind = "giantTree", count = 12, seed = 29, xRange = new Vector2(-34f, 36f), zCenter = 9.2f, offMin = 0f, offMax = 2.2f, size = new Vector2(2.0f, 3.2f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "pk:Pagan/House_1|wO", pos = new Vector2(-11.5f, 4.8f), size = 6.5f, yaw = 25f, obstacle = 0.3f },
            new RegionProp { kind = "pk:Pagan/House_1|wO", pos = new Vector2(9.8f, 4.6f), size = 6.2f, yaw = -30f, obstacle = 0.3f },
            new RegionProp { kind = "pk:Pagan/Fence_1|wo", pos = new Vector2(-8.2f, -3.2f), size = 1.6f, yaw = 10f },
            new RegionProp { kind = "pk:Pagan/Fence_1|wo", pos = new Vector2(-7.0f, -3.0f), size = 1.6f, yaw = 10f },
            new RegionProp { kind = "pk:Pagan/Fence_1|wo", pos = new Vector2(-5.8f, -2.9f), size = 1.6f, yaw = 5f },
            new RegionProp { kind = "pk:Pagan/Fence_1|wo", pos = new Vector2(6.2f, -3.4f), size = 1.6f, yaw = -8f },
            new RegionProp { kind = "pk:Pagan/Fence_1|wo", pos = new Vector2(7.4f, -3.5f), size = 1.6f, yaw = -8f },
            new RegionProp { kind = "pk:Pagan/Barrel_1|o", pos = new Vector2(-8.8f, -6.2f), size = 0.9f, yaw = 0f },
            new RegionProp { kind = "pk:Pagan/Barrel_1|o", pos = new Vector2(-8.2f, -6.6f), size = 0.9f, yaw = 0f },
            new RegionProp { kind = "pk:Pagan/Chest_1|o", pos = new Vector2(12.5f, -4.2f), size = 0.8f, yaw = 20f },
            new RegionProp { kind = "pk:Pagan/Wheelbarrow|wo", pos = new Vector2(-13.5f, -3.2f), size = 1.3f, yaw = 60f },
            new RegionProp { kind = "pk:Pagan/Sack_closed_2|o", pos = new Vector2(12.2f, -7.0f), size = 0.7f, yaw = 30f },
            new RegionProp { kind = "log", pos = new Vector2(3.5f, 1.3f), size = 1.5f, yaw = -30f, obstacle = 0.4f },
            // 巨木の里：太い巨木、吊り橋、ランタン、木漏れ日の筋
            new RegionProp { kind = "giantTree", pos = new Vector2(-9.5f, 5.4f), size = 1.5f },
            new RegionProp { kind = "giantTree", pos = new Vector2(-1.0f, 6.3f), size = 1.7f },
            new RegionProp { kind = "giantTree", pos = new Vector2(8.2f, 5.6f), size = 1.5f },
            new RegionProp { kind = "bridge", pos = new Vector2(-8.0f, 5.8f), size = 6.4f, yaw = 4f },
            new RegionProp { kind = "bridge", pos = new Vector2(0.4f, 6.2f), size = 6.6f, yaw = -3f },
            new RegionProp { kind = "lantern", pos = new Vector2(-3.4f, 1.2f), size = 1.0f },
            new RegionProp { kind = "lantern", pos = new Vector2(4.2f, 1.4f), size = 1.0f },
            new RegionProp { kind = "lantern", pos = new Vector2(10.0f, 0.4f), size = 1.0f },
            new RegionProp { kind = "shaft", pos = new Vector2(-5.0f, 3.6f), size = 10f, yaw = 14f },
            new RegionProp { kind = "shaft", pos = new Vector2(2.0f, 4.2f), size = 11f, yaw = 12f },
            new RegionProp { kind = "shaft", pos = new Vector2(7.0f, 3.4f), size = 9f, yaw = 16f },
            new RegionProp { kind = "shaft", pos = new Vector2(-12.0f, 3.0f), size = 9f, yaw = 13f },
        },
    };

    // 終末の大地（lite の shumatsu、centerX 255）。西＝黄昏の地、北＝海の底。右端の地方。
    public static readonly RegionDef Shumatsu = new RegionDef
    {
        id = "shumatsu", label = "終末の大地", scene = "Shumatsu", golem = "beast", centerX = 255f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0x3a1c26), fogNear = 14f, fogFar = 50f,
        sunColor = Hex(0xff8050), sunIntensity = 1.35f,
        ambientSky = Hex(0x9a6270), ambientEquator = Hex(0x7a5260), ambientGround = Hex(0x503a44),
        background = Hex(0x2a1418), exposure = 0.68f, rolling = true, relief = 2.0f,
        groundDiffuse = "Wasteland/dry_ground_rocks_diff_1k.jpg", groundNormal = "Wasteland/dry_ground_rocks_nor_gl_1k.jpg",
        groundTint = new Color(0.46f, 0.37f, 0.36f), pathTint = new Color(0.80f, 0.70f, 0.66f), sparkle = 0f,
        backdrop = "backdrop_shumatsu.jpg", mist = new Color(0.34f, 0.12f, 0.14f, 1f), mistCount = 14, motes = 60, moteColor = new Color(1f, 0.55f, 0.35f),
        pool = new Vector3(12.0f, 2.2f, 3.0f),
        spawn = new Vector3(0f, 0f, -6.2f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Daikeikoku", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Tasogare", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Umisoko", spawn = new Vector2(0f, -6.2f), row = 4 },
        },
        npcs =
        {
            new RegionNpc { name = "Kurogane", sheet = "kurogane_sheet.png", height = 1.12f, pos = new Vector2(3.5f, 1.4f) },
            new RegionNpc { name = "Gou", sheet = "gou_sheet.png", height = 1.18f, pos = new Vector2(-8f, 1.2f) },
        },
        scatter =
        {
            new RegionScatter { kind = "deadTree", count = 12, seed = 53, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 3.4f, offMax = 7.6f, size = new Vector2(0.8f, 1.2f) },
            new RegionScatter { kind = "deadTree", count = 34, seed = 57, xRange = new Vector2(-30f, 32f), zCenter = 7.0f, offMin = 0f, offMax = 4.6f, size = new Vector2(1.2f, 1.9f), side = 1 },
            new RegionScatter { kind = "rock", count = 26, seed = 55, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.6f, 1.5f) },
            new RegionScatter { kind = "reed", count = 40, seed = 59, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "log", count = 5, seed = 61, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.0f, size = new Vector2(1.0f, 1.8f) },
            // 奥の岩山（遠景の板の手前）
            new RegionScatter { kind = "rock", count = 60, seed = 67, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(2.2f, 4.6f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "pk:Castle/Castle|wgb", pos = new Vector2(0f, 11f), size = 17f, yaw = 0f },
            new RegionProp { kind = "pk:Castle/Tower B|gb", pos = new Vector2(-11f, 9.5f), size = 9f, yaw = 10f },
            new RegionProp { kind = "pk:Castle/Tower A|gb", pos = new Vector2(12.5f, 9f), size = 11f, yaw = -10f },
            new RegionProp { kind = "pk:Castle/Tower A|gb", pos = new Vector2(-17f, 8f), size = 10f, yaw = 0f },
            new RegionProp { kind = "pk:Castle/Wall|wgb", pos = new Vector2(-6f, 8.2f), size = 7f, yaw = 0f },
            new RegionProp { kind = "pk:Castle/Wall|wgb", pos = new Vector2(6.5f, 8.2f), size = 7f, yaw = 0f },
            new RegionProp { kind = "pk:Castle/Wall|wgb", pos = new Vector2(-14f, 8.6f), size = 7f, yaw = 5f },
            new RegionProp { kind = "pk:Castle/Wall|wgb", pos = new Vector2(15f, 8.6f), size = 7f, yaw = -5f },
            new RegionProp { kind = "arch", pos = new Vector2(-7.5f, 2.2f), size = 1.0f, yaw = 8f },
            new RegionProp { kind = "arch", pos = new Vector2(8.6f, -2.2f), size = 0.9f, yaw = 200f },
            new RegionProp { kind = "pillar", pos = new Vector2(4.4f, 2.6f), size = 1.4f, yaw = 30f, obstacle = 0.9f },
            new RegionProp { kind = "rock", pos = new Vector2(6.8f, 3.0f), size = 2.6f, yaw = 20f, obstacle = 1.1f },
            new RegionProp { kind = "rock", pos = new Vector2(-12f, 2.8f), size = 2.1f, yaw = 260f, obstacle = 0.9f },
            new RegionProp { kind = "stump", pos = new Vector2(-4f, 2.8f), size = 0.9f, yaw = 40f, obstacle = 0.4f },
        },
    };

    // 群青の海（lite の gunjou、centerX 1105）。湖と同じ水辺の作り（kind = sea）。南＝黄昏の地、東＝海の底。北は海（出口なし）。
    // 西（灼砂の砂漠）・東（海の底）・南（霞の竹林）はまだ壁。
    public static readonly RegionDef Gunjou = new RegionDef
    {
        id = "gunjou", label = "群青の海", scene = "Gunjou", kind = "sea", centerX = 1105f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.6f, maxZ = 3.05f,
        fog = Hex(0x2c4a66), fogNear = 16f, fogFar = 48f,
        sunColor = Hex(0xffb36b), sunIntensity = 1.55f,
        ambientSky = Hex(0x8a9ee0), ambientEquator = Hex(0x7088b8), ambientGround = Hex(0x5a6a74),
        background = Hex(0x24405c), exposure = 0.55f, soft = 1f, footprint = "sand",
        backdrop = "backdrop_sea.jpg",
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Hyouga", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "south", at = -8.1f, toScene = "Tasogare", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Umisoko", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        npcs = { new RegionNpc { name = "Nibulus", sheet = "nibulus_sheet.png", height = 0.95f, pos = new Vector2(5.4f, 1.0f) } },
        scatter =
        {
            new RegionScatter { kind = "pk:RocksStylized/SM_Rocks_01|wgod", count = 8, seed = 1901, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(1.3f, 2.8f) },
            new RegionScatter { kind = "pk:RocksStylized/SM_Rocks_04|wgod", count = 8, seed = 1903, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(1.3f, 2.8f) },
            new RegionScatter { kind = "pk:RocksStylized/SM_Rocks_07|wgod", count = 8, seed = 1905, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(1.3f, 2.8f) },
            new RegionScatter { kind = "pk:RocksStylized/SM_Rocks_10|wgod", count = 6, seed = 1907, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(1.3f, 2.8f) },
            new RegionScatter { kind = "pk:RocksStylized/SM_Rocks_03|wgod", count = 10, seed = 1909, xRange = new Vector2(-30f, 32f), zCenter = 6.0f, offMin = 0f, offMax = 5.0f, size = new Vector2(1.3f, 2.8f) },
        },
    };

    // 天嶺の霊峰（lite の reihou、centerX 510）。北＝はじまりの野、東＝大森林、南＝白嶺の雪山。左端の地方。
    public static readonly RegionDef Reihou = new RegionDef
    {
        id = "reihou", label = "天嶺の霊峰", scene = "Reihou", golem = "dragon", centerX = 510f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xbccbe8), fogNear = 34f, fogFar = 110f,
        sunColor = Hex(0xffe0bc), sunIntensity = 1.7f,
        ambientSky = Hex(0xa8c0f0), ambientEquator = Hex(0x90a8d0), ambientGround = Hex(0x607050),
        background = Hex(0xa4c0ee), exposure = 0.55f, rolling = true, relief = 1.4f,
        groundDiffuse = "Assets/Art/Env/gtex_grass.png", groundNormal = "ForestFloor/forest_leaves_02_nor_gl_1k.jpg",
        groundTint = new Color(0.95f, 1.05f, 0.9f), pathTint = new Color(0.78f, 0.72f, 0.62f), sparkle = 0f,
        backdrop = "backdrop_highland.jpg", mist = new Color(0.34f, 0.38f, 0.46f, 1f), mistCount = 14, motes = 10, moteColor = new Color(1f, 0.9f, 0.6f),
        spawn = new Vector3(0f, 0f, -6.2f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Lakeside", spawn = new Vector2(0f, -7.0f), row = 4 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Daishinrin", spawn = new Vector2(-14.6f, -0.4f), row = 2 },
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Hakurei", spawn = new Vector2(0f, 4.2f), row = 0 },
        },
        npcs = { new RegionNpc { name = "Kogane", sheet = "kogane_sheet.png", height = 1.06f, pos = new Vector2(-6.4f, 1.5f) } },
        scatter =
        {
            new RegionScatter { kind = "pk:Mountain/rock_set_01|wgo", count = 5, seed = 1701, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.4f, offMax = 7.4f, size = new Vector2(0.80f, 1.60f) },
            new RegionScatter { kind = "pk:Mountain/rock_set_02|wgo", count = 5, seed = 1703, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.4f, offMax = 7.4f, size = new Vector2(0.80f, 1.50f) },
            new RegionScatter { kind = "pk:Mountain/rock_set_03|wgo", count = 5, seed = 1705, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.4f, offMax = 7.4f, size = new Vector2(1.00f, 1.80f) },
            new RegionScatter { kind = "pk:Mountain/rock_set_04|wgo", count = 5, seed = 1707, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.4f, offMax = 7.4f, size = new Vector2(0.75f, 1.40f) },
            new RegionScatter { kind = "pk:Mountain/tree_01|o", count = 8, seed = 1709, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.5f, offMax = 7.6f, size = new Vector2(4.5f, 6.5f), side = 1 },
            new RegionScatter { kind = "pk:Mountain/rock_set_02|wgs", count = 20, seed = 1711, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(4f, 9f), side = 1 },
            new RegionScatter { kind = "reed", count = 220, seed = 127, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.7f, offMax = 7.6f, size = new Vector2(0.9f, 1.4f) },
            new RegionScatter { kind = "rock", count = 14, seed = 131, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.8f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "poplar", count = 18, seed = 137, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 4.4f, offMax = 7.6f, size = new Vector2(4.4f, 6.0f), side = 1 },
            new RegionScatter { kind = "forest", count = 120, seed = 139, xRange = new Vector2(-34f, 36f), zCenter = 8.0f, offMin = 0f, offMax = 4.0f, size = new Vector2(2.6f, 4.0f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "oak", pos = new Vector2(10f, 3.0f), size = 6.2f, yaw = 40f, obstacle = 0.45f },
            new RegionProp { kind = "pk:Mountain/mountain_terrain_01|wk", pos = new Vector2(-32f, 44f), size = 72f, yaw = 10f },
            new RegionProp { kind = "pk:Mountain/mountain_terrain_01|wk", pos = new Vector2(6f, 52f), size = 92f, yaw = 200f },
            new RegionProp { kind = "pk:Mountain/mountain_terrain_01|wk", pos = new Vector2(42f, 46f), size = 76f, yaw = 90f },
            new RegionProp { kind = "pk:Mountain/mountain_terrain_01|wk", pos = new Vector2(-4f, 36f), size = 44f, yaw = 150f },
        },    };

    // 黄昏の地（lite の tasogare、centerX 765）。西＝大森林、東＝終末の大地、北＝群青の海。
    public static readonly RegionDef Tasogare = new RegionDef
    {
        id = "tasogare", label = "黄昏の地", scene = "Tasogare", golem = "golemblack", centerX = 765f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0x4a3a58), fogNear = 14f, fogFar = 52f,
        sunColor = Hex(0xffc4a0), sunIntensity = 1.5f,
        ambientSky = Hex(0xa88ad0), ambientEquator = Hex(0x8a78a8), ambientGround = Hex(0x5a4a58),
        background = Hex(0x2c2126), exposure = 0.66f, rolling = true, relief = 2.4f,
        groundDiffuse = "Cracked/mud_cracked_dry_03_diff_1k.jpg", groundNormal = "Cracked/mud_cracked_dry_03_nor_gl_1k.jpg",
        groundTint = new Color(0.60f, 0.54f, 0.56f), pathTint = new Color(0.72f, 0.66f, 0.74f), sparkle = 0f,
        backdrop = "backdrop_twilight.jpg", mist = new Color(0.30f, 0.18f, 0.22f, 1f), mistCount = 16, motes = 10, moteColor = new Color(1f, 0.7f, 0.5f),
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f), new Vector2(12f, 2.6f), new Vector2(10.4f, 1.2f), new Vector2(13.6f, 1.2f), new Vector2(12f, 0f), new Vector2(12f, -1.6f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Shakusa", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Daishinrin", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Shumatsu", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Gunjou", spawn = new Vector2(0f, -6.2f), row = 4 },
        },
        npcs = { new RegionNpc { name = "Iwao", sheet = "iwao_sheet.png", height = 1.3f, pos = new Vector2(6f, 0.6f) } },
        scatter =
        {
            new RegionScatter { kind = "pk:Inferno/RockMid_001|wgob", count = 6, seed = 2201, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(1.6f, 3.0f) },
            new RegionScatter { kind = "pk:Inferno/RockMid_003|wgob", count = 6, seed = 2203, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(1.6f, 3.0f) },
            new RegionScatter { kind = "pk:Inferno/RockSmall_002|wgob", count = 10, seed = 2205, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.6f, offMax = 7.6f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "pk:Inferno/Stone_001|wgb", count = 14, seed = 2207, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.4f, offMax = 7.4f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "pk:Inferno/Grass_003|wgsb", count = 40, seed = 2209, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.2f, offMax = 7.4f, size = new Vector2(0.6f, 1.0f) },
            new RegionScatter { kind = "pk:Inferno/RockMid_002|wgsb", count = 24, seed = 2211, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(4f, 9f), side = 1 },
            new RegionScatter { kind = "deadTree", count = 12, seed = 231, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.6f, offMax = 7.6f, size = new Vector2(0.9f, 1.4f) },
            new RegionScatter { kind = "deadTree", count = 28, seed = 233, xRange = new Vector2(-30f, 32f), zCenter = 7.0f, offMin = 0f, offMax = 4.6f, size = new Vector2(1.3f, 2.1f), side = 1 },
            new RegionScatter { kind = "ruin:Rubble_3", count = 9, seed = 237, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 6.0f, size = new Vector2(0.9f, 1.6f) },
            new RegionScatter { kind = "ruin:Column_broken_small", count = 5, seed = 239, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.0f, offMax = 6.0f, size = new Vector2(0.9f, 1.5f) },
            new RegionScatter { kind = "reed", count = 60, seed = 217, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "rock", count = 14, seed = 211, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.7f, 1.5f) },
            new RegionScatter { kind = "rock", count = 50, seed = 219, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(2.2f, 5.0f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "pk:Inferno/Crag_001|wgb", pos = new Vector2(-14f, 10f), size = 16f, yaw = 30f },
            new RegionProp { kind = "pk:Inferno/Crag_001|wgb", pos = new Vector2(16f, 11f), size = 14f, yaw = 200f },
            new RegionProp { kind = "pk:Inferno/TowerBig_001|wgb", pos = new Vector2(-22f, 24f), size = 26f, yaw = 0f },
            new RegionProp { kind = "pk:Inferno/RockBig_003|wgb", pos = new Vector2(3f, 26f), size = 40f, yaw = 60f },
            new RegionProp { kind = "pk:Inferno/ColumnBigBroken_001|wgob", pos = new Vector2(-10.5f, 1.2f), size = 3.4f, yaw = 20f, obstacle = 0.4f },
            new RegionProp { kind = "pk:Inferno/ColumnBigBroken_002|wgob", pos = new Vector2(13f, -2.5f), size = 2.4f, yaw = 0f },
            new RegionProp { kind = "pk:Inferno/Brazier_002|wgob", pos = new Vector2(-3.5f, -2.4f), size = 1.3f, yaw = 0f },
            new RegionProp { kind = "pk:Inferno/Brazier_004|wgob", pos = new Vector2(2.0f, -3.2f), size = 1.8f, yaw = 40f },
            new RegionProp { kind = "pk:Inferno/Brazier_002|wgob", pos = new Vector2(10.0f, -0.6f), size = 1.3f, yaw = 0f },
            new RegionProp { kind = "pk:Inferno/WellSmall_001|wgob", pos = new Vector2(-12.5f, -4.8f), size = 3.0f, yaw = 0f },
            // 大迷宮の入口（石の大門）。戻る位置は LabyrinthRun.GateFront と合わせる（門の手前）
            new RegionProp { kind = "labGate", pos = new Vector2(6.0f, 7.0f), size = 1.7f, yaw = 0f }, // 入口の幅は従来の約2倍（柱の間隔も2倍）
            // 左：崩れた石壁の連なり（壁は z 方向に長いので 90° 回して横に伸ばす）
            new RegionProp { kind = "ruin:Wall_broken_1", pos = new Vector2(-9.0f, 2.2f), size = 1.25f, yaw = 92f, obstacle = 0.45f },
            new RegionProp { kind = "ruin:Wall_broken_2", pos = new Vector2(-5.2f, 2.5f), size = 1.5f, yaw = 86f, obstacle = 0.5f },
            new RegionProp { kind = "ruin:Wall_small", pos = new Vector2(-12.4f, 1.9f), size = 1.4f, yaw = 98f, obstacle = 0.5f },
            new RegionProp { kind = "ruin:Gate_broken", pos = new Vector2(-1.0f, 2.8f), size = 0.9f, yaw = 4f, obstacle = 0.45f },
            // 右：アーチと折れた柱
            new RegionProp { kind = "ruin:Arch_3", pos = new Vector2(12.2f, 2.5f), size = 0.75f, yaw = 190f, obstacle = 0.5f },
            new RegionProp { kind = "ruin:Broken_column", pos = new Vector2(10.2f, 1.6f), size = 1.5f, yaw = 30f, obstacle = 0.5f },
            new RegionProp { kind = "rock", pos = new Vector2(15.6f, -4.0f), size = 2.0f, yaw = 200f, obstacle = 0.8f },
            // 光る宝箱
            new RegionProp { kind = "chest", pos = new Vector2(-7.2f, 0.9f), size = 1.0f, yaw = 20f, obstacle = 0.45f },
            // 石畳：小道に沿って平らな石板
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-4.2f, -0.7f), size = 1.0f, yaw = 8f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-2.4f, -0.5f), size = 0.9f, yaw = 95f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-0.4f, -0.8f), size = 1.1f, yaw = 40f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(1.6f, -0.5f), size = 1.0f, yaw = 120f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(3.6f, -0.9f), size = 0.9f, yaw = 70f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(5.6f, -0.5f), size = 1.0f, yaw = 15f },
        },
    };

    // 海の底（lite の umisoko、centerX 595）。西＝群青の海、南＝終末の大地。北は沼（出口なし）。沼の景観（水草と倒木）。東・南はまだ壁。
    public static readonly RegionDef Umisoko = new RegionDef
    {
        id = "umisoko", label = "海の底", scene = "Umisoko", kind = "sea", marsh = true, centerX = 595f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.6f, maxZ = 3.05f,
        fog = Hex(0x2e4038), fogNear = 8f, fogFar = 26f,
        sunColor = Hex(0xffb36b), sunIntensity = 1.55f,
        ambientSky = Hex(0x7aa8a8), ambientEquator = Hex(0x5a8088), ambientGround = Hex(0x2c4440),
        background = Hex(0x1f2e26), exposure = 0.5f, soft = 0.6f, footprint = "sand",
        backdrop = "backdrop_marsh.jpg", motes = 26, moteColor = new Color(0.7f, 1f, 0.8f),
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Gunjou", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "south", at = -8.1f, toScene = "Shumatsu", spawn = new Vector2(0f, 4.2f), row = 0 },
        },
        scatter =
        {
            new RegionScatter { kind = "pk:Inferno/RockMid_001|wgo", count = 3, seed = 2301, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(1.4f, 2.6f) },
            new RegionScatter { kind = "pk:Inferno/RockSmall_003|wgo", count = 4, seed = 2303, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.6f, offMax = 7.4f, size = new Vector2(0.8f, 1.5f) },
            new RegionScatter { kind = "pk:Inferno/Stone_003|wg", count = 4, seed = 2305, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.4f, offMax = 7.4f, size = new Vector2(0.8f, 1.5f) },
            new RegionScatter { kind = "pk:Inferno/Spike_001|wo", count = 2, seed = 2307, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(0.8f, 1.4f) },
            new RegionScatter { kind = "reed", count = 260, seed = 139, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.7f, offMax = 7.4f, size = new Vector2(0.9f, 1.5f) },
            new RegionScatter { kind = "rock", count = 8, seed = 149, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.6f, offMax = 7.6f, size = new Vector2(0.7f, 1.4f) },
            new RegionScatter { kind = "log", count = 6, seed = 151, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.2f, offMax = 7.4f, size = new Vector2(1.0f, 1.8f) },
            new RegionScatter { kind = "stump", count = 4, seed = 153, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.2f, offMax = 7.0f, size = new Vector2(0.7f, 1.0f) },
            new RegionScatter { kind = "poplarRow", count = 45, seed = 157, xRange = new Vector2(-40f, 42f), zCenter = 9.5f, offMin = 0f, offMax = 3.4f, size = new Vector2(5.0f, 8.0f), side = 1 },
            new RegionScatter { kind = "forest", count = 40, seed = 159, xRange = new Vector2(-34f, 36f), zCenter = 6.8f, offMin = 0f, offMax = 3.6f, size = new Vector2(3.0f, 4.6f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "pk:Inferno/ColumnBigBroken_002|wo", pos = new Vector2(-12.5f, -2.4f), size = 2.6f, yaw = 10f, obstacle = 0.4f },
            new RegionProp { kind = "pk:Inferno/Brazier_002|wo", pos = new Vector2(-4.0f, -3.4f), size = 1.3f, yaw = 0f },
            new RegionProp { kind = "pk:Inferno/Brazier_004|wo", pos = new Vector2(6.0f, -4.0f), size = 1.8f, yaw = 0f },
        },
    };

    // 灼砂の砂漠（lite の shakusa、centerX 1020）。北＝大森林、西＝白嶺の雪山。南（紅蓮の火山）・東（機械遺跡）はまだ壁。
    public static readonly RegionDef Shakusa = new RegionDef
    {
        id = "shakusa", label = "灼砂の砂漠", scene = "Shakusa", centerX = 1020f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xd9c496), fogNear = 16f, fogFar = 52f,
        sunColor = Hex(0xfff0cc), sunIntensity = 1.75f,
        ambientSky = Hex(0xb4c8f0), ambientEquator = Hex(0xc8b890), ambientGround = Hex(0x9a8058),
        background = Hex(0x8ab4ea), exposure = 0.6f, rolling = true, relief = 2.2f,
        groundDiffuse = "Ground/gravelly_sand_diff_1k.jpg", groundNormal = "Ground/gravelly_sand_nor_gl_1k.jpg",
        groundTint = new Color(1.18f, 1.0f, 0.74f), pathTint = new Color(0.82f, 0.74f, 0.62f), sparkle = 0f,
        backdrop = "backdrop_desert.jpg", motes = 8, moteColor = new Color(1f, 0.9f, 0.6f),
        pool = new Vector3(-8.0f, 2.2f, 4.6f), poolWater = true, soft = 0.5f, footprint = "sand", sandstorm = true, golem = "sand",
        spawn = new Vector3(0f, 0f, 1.6f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Youkai", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Tasogare", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Kikai", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Daikeikoku", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        npcs =
        {
            new RegionNpc { name = "Mizuchi", sheet = "mizuchi_sheet.png", height = 1.05f, pos = new Vector2(5.4f, 1.4f) },
            new RegionNpc { name = "Hayate", sheet = "hayate_sheet.png", height = 1.3f, pos = new Vector2(-6.5f, 1.2f) },
        },
        scatter =
        {
            new RegionScatter { kind = "rock", count = 20, seed = 241, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.8f, 1.7f) },
            new RegionScatter { kind = "reed", count = 90, seed = 243, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.6f, 1.0f) },
            new RegionScatter { kind = "log", count = 4, seed = 245, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.6f, offMax = 7.4f, size = new Vector2(1.0f, 1.8f) },
            new RegionScatter { kind = "rock", count = 50, seed = 247, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(2.0f, 4.4f), side = 1 },
        },
        props =
        {
            new RegionProp { kind = "rock", pos = new Vector2(12f, 2.7f), size = 2.6f, yaw = 120f, obstacle = 1.0f },
            // オアシスのヤシ
            new RegionProp { kind = "palm:PalmTreeSingleBended", pos = new Vector2(-11.0f, 2.9f), size = 4.6f, yaw = 20f },
            new RegionProp { kind = "palm:PalmTreeTrio", pos = new Vector2(-9.6f, 3.4f), size = 4.2f, yaw = 80f },
            new RegionProp { kind = "palm:PalmTreeDualStraight", pos = new Vector2(-6.4f, 3.5f), size = 5.0f, yaw = 150f },
            new RegionProp { kind = "palm:PalmTreeSingleStraight", pos = new Vector2(-5.2f, 2.0f), size = 4.0f, yaw = 200f },
            new RegionProp { kind = "palm:PalmTreeDualBended", pos = new Vector2(-12.8f, 1.6f), size = 4.4f, yaw = 300f },
            new RegionProp { kind = "palm:PalmTreeSingleBended", pos = new Vector2(8.0f, 3.0f), size = 4.2f, yaw = 40f },
            new RegionProp { kind = "palm:PalmTreeTrio", pos = new Vector2(14.6f, 1.2f), size = 4.6f, yaw = 120f },
        },
    };

    // 氷河（行0・列1）。夜、オーロラ、氷の結晶と神殿、凍った湖。西＝はじまりの野、東＝群青の海、南＝大森林。北は地図の端。
    public static readonly RegionDef Hyouga = new RegionDef
    {
        id = "hyouga", label = "氷河", scene = "Hyouga", golem = "ice", centerX = 170f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0x6f8da2), fogNear = 14f, fogFar = 48f,
        sunColor = Hex(0xe6f2ff), sunIntensity = 1.0f,
        ambientSky = Hex(0x9fb8cc), ambientEquator = Hex(0x8098ac), ambientGround = Hex(0x4c6074),
        background = Hex(0x0d1c4c), exposure = 0.5f, snow = true, rolling = true, relief = 1.2f,
        groundDiffuse = "Assets/Art/Env/gtex_ice.jpg", groundNormal = "Assets/Art/Env/gtex_ice_n.png",
        groundTint = new Color(1.05f, 1.08f, 1.1f), pathTint = new Color(0.95f, 1.0f, 1.04f), sparkle = 0.55f, soft = 0f,
        backdrop = "backdrop_glacier.jpg", motes = 170, moteColor = new Color(0.7f, 0.95f, 1f),
        pool = new Vector3(-2.0f, 2.8f, 4.8f), poolIce = true,
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Lakeside", spawn = new Vector2(14.7f, -0.6f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Gunjou", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Daishinrin", spawn = new Vector2(0f, 4.2f), row = 0 },
        },
        props =
        {
            new RegionProp { kind = "iceTemple", pos = new Vector2(8.6f, 4.6f), size = 1.5f, yaw = 0f },
            new RegionProp { kind = "crystal", pos = new Vector2(12.8f, 1.4f), size = 2.7f, yaw = 30f },
            new RegionProp { kind = "crystal", pos = new Vector2(15.0f, -3.0f), size = 2.1f, yaw = 110f },
            new RegionProp { kind = "crystal", pos = new Vector2(-11.0f, 3.9f), size = 2.5f, yaw = 70f },
            new RegionProp { kind = "crystal", pos = new Vector2(-13.4f, -6.2f), size = 1.9f, yaw = 200f },
            new RegionProp { kind = "crystal", pos = new Vector2(-8.6f, -4.2f), size = 1.5f, yaw = 15f },
            new RegionProp { kind = "crystal", pos = new Vector2(7.0f, -4.4f), size = 1.4f, yaw = 160f },
            new RegionProp { kind = "crystal", pos = new Vector2(10.4f, -2.2f), size = 2.4f, yaw = 75f },
            new RegionProp { kind = "crystal", pos = new Vector2(-12.6f, 0.6f), size = 2.2f, yaw = 140f },
            new RegionProp { kind = "crystal", pos = new Vector2(-6.2f, 3.6f), size = 1.8f, yaw = 25f },
            new RegionProp { kind = "crystal", pos = new Vector2(3.4f, -6.0f), size = 2.0f, yaw = 190f },
            new RegionProp { kind = "crystal", pos = new Vector2(14.2f, 3.2f), size = 1.6f, yaw = 55f },
            new RegionProp { kind = "crystal", pos = new Vector2(-3.0f, -5.4f), size = 1.7f, yaw = 120f },
            new RegionProp { kind = "rock", pos = new Vector2(-10.4f, -3.2f), size = 3.6f, yaw = 60f, obstacle = 1.4f },
            new RegionProp { kind = "rock", pos = new Vector2(-14.2f, 3.4f), size = 2.6f, yaw = 200f, obstacle = 1.0f },
        },
        scatter =
        {
            new RegionScatter { kind = "crystal", count = 16, seed = 301, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(0.5f, 1.0f) },
            new RegionScatter { kind = "crystal", count = 28, seed = 303, xRange = new Vector2(-34f, 36f), zCenter = 8.2f, offMin = 0f, offMax = 4.4f, size = new Vector2(1.4f, 3.0f), side = 1 },
            new RegionScatter { kind = "rock", count = 14, seed = 307, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "rock", count = 40, seed = 309, xRange = new Vector2(-34f, 36f), zCenter = 8.4f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.0f, 6.0f), side = 1 },
            new RegionScatter { kind = "pine", count = 5, seed = 311, xRange = new Vector2(-15.5f, 15.5f), zCenter = -0.6f, offMin = 5.0f, offMax = 8.6f, size = new Vector2(2.4f, 3.4f), side = 1 },
        },
    };

    // 紅蓮の火山（行3・列0）。褐色の煙った空、溶岩の川と池、赤く光る岩。北＝白嶺の雪山。西は地図の端、東（霞の竹林）はまだ壁。
    public static readonly RegionDef Guren = new RegionDef
    {
        id = "guren", label = "紅蓮の火山", scene = "Guren", golem = "golemlava", centerX = 425f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0x80604e), fogNear = 11f, fogFar = 42f,
        sunColor = Hex(0xffa468), sunIntensity = 1.5f,
        ambientSky = Hex(0xb08c78), ambientEquator = Hex(0x8c6454), ambientGround = Hex(0x3c2622),
        background = Hex(0xa68068), exposure = 0.55f, rolling = true, relief = 2.0f,
        groundDiffuse = "Wasteland/dry_ground_rocks_diff_1k.jpg", groundNormal = "Wasteland/dry_ground_rocks_nor_gl_1k.jpg",
        groundTint = new Color(0.36f, 0.31f, 0.31f), pathTint = new Color(0.8f, 0.7f, 0.68f), sparkle = 0f,
        backdrop = "backdrop_volcano.jpg", mist = new Color(0.46f, 0.30f, 0.22f, 1f), mistCount = 12, motes = 230, moteColor = new Color(1f, 0.6f, 0.25f),
        pool = new Vector3(-9.0f, 2.2f, 3.0f), poolLava = true,
        ford = new Vector2(-2.2f, 1.4f),
        river = new[] { new Vector3(13.0f, 6.0f, 2.4f), new Vector3(10.5f, 3.6f, 2.8f), new Vector3(12.4f, 1.0f, 3.0f), new Vector3(10.0f, -1.8f, 3.0f), new Vector3(12.6f, -4.4f, 3.2f), new Vector3(11.0f, -7.8f, 3.6f) },
        spawn = new Vector3(0f, 0f, -6.2f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Kasumi", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Hakurei", spawn = new Vector2(0f, -6.2f), row = 4 },
        },
        props =
        {
            new RegionProp { kind = "causeway", pos = new Vector2(11.4f, -0.4f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "magma", pos = new Vector2(-14.2f, -1.0f), size = 2.2f, yaw = 20f, obstacle = 1.0f },
            new RegionProp { kind = "magma", pos = new Vector2(-12.6f, 4.4f), size = 1.9f, yaw = 80f },
            new RegionProp { kind = "magma", pos = new Vector2(-5.2f, -4.8f), size = 1.4f, yaw = 150f, obstacle = 0.9f },
            new RegionProp { kind = "magma", pos = new Vector2(4.6f, 3.8f), size = 1.5f, yaw = 40f, obstacle = 0.9f },
            new RegionProp { kind = "magma", pos = new Vector2(6.8f, -4.2f), size = 1.2f, yaw = 100f, obstacle = 0.8f },
        },
        scatter =
        {
            new RegionScatter { kind = "magma", count = 9, seed = 321, xRange = new Vector2(-16f, 8f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.6f, size = new Vector2(0.7f, 1.2f) },
            new RegionScatter { kind = "magma", count = 18, seed = 323, xRange = new Vector2(-34f, 36f), zCenter = 8.4f, offMin = 0f, offMax = 4.6f, size = new Vector2(2.0f, 3.6f), side = 1 },
            new RegionScatter { kind = "deadTree", count = 8, seed = 325, xRange = new Vector2(-16f, 8f), zCenter = -0.6f, offMin = 3.4f, offMax = 7.6f, size = new Vector2(0.8f, 1.2f) },
            new RegionScatter { kind = "rock", count = 14, seed = 327, xRange = new Vector2(-16f, 8f), zCenter = -0.6f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "reed", count = 30, seed = 329, xRange = new Vector2(-16f, 8f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "rock", count = 40, seed = 331, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(2.4f, 5.0f), side = 1 },
        },
    };

    // 大溪谷（行2・列3）。霞む台地、崖沿いの小道、崖に張りついた木組みの街。北＝終末の大地、西＝機械遺跡。東は地図の端、南（ジャングル）はまだ壁。
    public static readonly RegionDef Daikeikoku = new RegionDef
    {
        id = "daikeikoku", label = "大溪谷", scene = "Daikeikoku", golem = "griffon", centerX = 680f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xe8cfa6), fogNear = 15f, fogFar = 52f,
        sunColor = Hex(0xffe4c0), sunIntensity = 1.75f,
        ambientSky = Hex(0xc0cef0), ambientEquator = Hex(0xcaa886), ambientGround = Hex(0x8a5c3a),
        background = Hex(0xb4cdee), exposure = 0.55f, rolling = true, relief = 2.0f,
        groundDiffuse = "Ground/gravelly_sand_diff_1k.jpg", groundNormal = "Ground/gravelly_sand_nor_gl_1k.jpg",
        groundTint = new Color(0.88f, 0.78f, 0.60f), pathTint = new Color(0.72f, 0.62f, 0.50f), sparkle = 0f,
        backdrop = "backdrop_canyon.jpg", motes = 14, moteColor = new Color(1f, 0.88f, 0.62f), soft = 0.3f, footprint = "sand",
        spawn = new Vector3(0f, 0f, -6.2f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        grassPatches = new[] { new Vector3(1.5f, -4.4f, 3.4f), new Vector3(-10.5f, -4.8f, 2.4f), new Vector3(-4.5f, 0.8f, 2.4f), new Vector3(8.5f, 1.3f, 2.4f), new Vector3(13.2f, -5.6f, 2.4f), new Vector3(-13.5f, 1.4f, 2.3f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Jungle", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Shumatsu", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Shakusa", spawn = new Vector2(15.9f, -0.4f), row = 6 },
        },
        props =
        {
            new RegionProp { kind = "pk:Castle/Tower B|g", pos = new Vector2(-15f, -3.0f), size = 6f, yaw = 0f },
            new RegionProp { kind = "town", pos = new Vector2(11.6f, 3.2f), size = 1.2f, yaw = -8f },
            new RegionProp { kind = "rock", pos = new Vector2(-10.4f, 2.6f), size = 5.4f, yaw = 70f, obstacle = 2.0f },
            new RegionProp { kind = "rock", pos = new Vector2(-14.0f, -1.2f), size = 3.8f, yaw = 150f, obstacle = 1.4f },
            new RegionProp { kind = "rock", pos = new Vector2(-6.2f, 3.6f), size = 3.2f, yaw = 200f, obstacle = 1.2f },
            new RegionProp { kind = "rock", pos = new Vector2(6.4f, -4.8f), size = 2.4f, yaw = 40f, obstacle = 1.0f },
        },
        scatter =
        {
            new RegionScatter { kind = "reed", count = 130, seed = 341, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.6f, 1.1f) },
            new RegionScatter { kind = "rock", count = 24, seed = 343, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.9f, 2.0f) },
            new RegionScatter { kind = "rock", count = 70, seed = 345, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.0f, 7.0f), side = 1 },
        },
    };

    // 機械遺跡（行2・列2）。琥珀色の空、青銅の歯車と石の塔、石畳。北＝黄昏の地、西＝灼砂の砂漠、東＝大溪谷。南（妖怪の里）はまだ壁。
    public static readonly RegionDef Kikai = new RegionDef
    {
        id = "kikai", label = "機械遺跡", scene = "Kikai", golem = "golemwhite", centerX = 935f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0xcaa478), fogNear = 18f, fogFar = 60f,
        sunColor = Hex(0xffe0b4), sunIntensity = 1.4f,
        ambientSky = Hex(0xdcba90), ambientEquator = Hex(0xb08e6c), ambientGround = Hex(0x6a5440),
        background = Hex(0xe4c498), exposure = 0.55f, rolling = true, relief = 0f,
        groundDiffuse = "Assets/Art/Env/gtex_paving_moss.png", groundNormal = "Assets/Art/Env/gtex_cobble_n.png",
        groundTint = new Color(1.0f, 0.98f, 0.93f), pathTint = new Color(1.05f, 1.03f, 0.98f), sparkle = 0f,
        backdrop = "backdrop_machine.jpg", mist = new Color(0.56f, 0.42f, 0.28f, 1f), mistCount = 8, motes = 60, moteColor = new Color(1f, 0.85f, 0.55f),
        spawn = new Vector3(0f, 0f, -6.2f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "south", at = -7.5f, toScene = "Kasumi", spawn = new Vector2(0f, 4.2f), row = 0 },
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Daishinrin", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Hakurei", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Shakusa", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        props =
        {
            new RegionProp { kind = "pk:Castle/Tower B|g", pos = new Vector2(-13f, 6.5f), size = 8f, yaw = 0f },
            new RegionProp { kind = "pk:Castle/Tower A|g", pos = new Vector2(14.5f, 6.0f), size = 10f, yaw = 0f },
            new RegionProp { kind = "tower", pos = new Vector2(-8.8f, 3.6f), size = 1.5f, yaw = 12f, obstacle = 0.9f },
            new RegionProp { kind = "tower", pos = new Vector2(9.6f, 3.8f), size = 1.7f, yaw = -10f, obstacle = 0.9f },
            new RegionProp { kind = "tower", pos = new Vector2(5.2f, 5.3f), size = 1.9f, yaw = 6f },
            new RegionProp { kind = "gearUp", pos = new Vector2(-13.6f, 3.4f), size = 3.0f, yaw = 0f },
            new RegionProp { kind = "gearUp", pos = new Vector2(15.2f, 3.0f), size = 2.6f, yaw = 0f },
            new RegionProp { kind = "gear", pos = new Vector2(0.8f, -0.2f), size = 1.1f, yaw = 10f },
            new RegionProp { kind = "gear", pos = new Vector2(-1.9f, -1.5f), size = 0.75f, yaw = 70f },
            new RegionProp { kind = "gear", pos = new Vector2(2.9f, -1.9f), size = 0.85f, yaw = 30f },
            new RegionProp { kind = "gear", pos = new Vector2(-3.6f, 0.3f), size = 0.65f, yaw = 120f },
            new RegionProp { kind = "gear", pos = new Vector2(4.8f, 0.2f), size = 0.6f, yaw = 200f },
            new RegionProp { kind = "ruin:Wall_broken_1", pos = new Vector2(-4.8f, 2.6f), size = 1.3f, yaw = 92f, obstacle = 0.45f },
            new RegionProp { kind = "ruin:Wall_small", pos = new Vector2(2.2f, 2.8f), size = 1.4f, yaw = 88f, obstacle = 0.5f },
            new RegionProp { kind = "chest", pos = new Vector2(6.4f, 0.8f), size = 1.0f, yaw = 200f, obstacle = 0.45f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-6.4f, -0.9f), size = 1.0f, yaw = 8f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-4.4f, -0.6f), size = 0.9f, yaw = 95f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-2.4f, -0.9f), size = 1.1f, yaw = 40f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(-0.4f, -0.6f), size = 1.0f, yaw = 120f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(1.6f, -0.9f), size = 0.9f, yaw = 70f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(3.6f, -0.6f), size = 1.0f, yaw = 15f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(5.6f, -0.9f), size = 0.9f, yaw = 100f },
            new RegionProp { kind = "ruin:Rubble_4", pos = new Vector2(7.6f, -0.6f), size = 1.0f, yaw = 60f },
        },
        scatter =
        {
            new RegionScatter { kind = "pk:Idyllic/BroadleafTree_02|o", count = 6, seed = 2101, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.0f, offMax = 7.4f, size = new Vector2(5.0f, 7.0f), side = 1 },
            new RegionScatter { kind = "pk:Idyllic/Fir_01|o", count = 8, seed = 2103, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.2f, offMax = 7.6f, size = new Vector2(7.0f, 10.0f), side = 1 },
            new RegionScatter { kind = "pk:Idyllic/Bush_01_01|wo", count = 20, seed = 2105, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 2.0f, offMax = 7.4f, size = new Vector2(1.0f, 1.6f) },
            new RegionScatter { kind = "pk:Idyllic/Grass|ws", count = 70, seed = 2107, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.0f, offMax = 7.4f, size = new Vector2(0.5f, 0.8f) },
            new RegionScatter { kind = "pk:Pagan/Flower_1|ws", count = 30, seed = 2109, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.0f, offMax = 7.4f, size = new Vector2(0.3f, 0.5f) },
            new RegionScatter { kind = "pk:Idyllic/Fir_01|s", count = 40, seed = 2111, xRange = new Vector2(-34f, 36f), zCenter = 8.0f, offMin = 0f, offMax = 4.6f, size = new Vector2(8.0f, 12.0f), side = 1 },
            new RegionScatter { kind = "ruin:Rubble_3", count = 10, seed = 361, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.2f, size = new Vector2(0.9f, 1.6f) },
            new RegionScatter { kind = "ruin:Column_broken_small", count = 6, seed = 363, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.0f, offMax = 6.2f, size = new Vector2(0.9f, 1.5f) },
            new RegionScatter { kind = "rock", count = 14, seed = 365, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.2f, offMax = 7.8f, size = new Vector2(0.7f, 1.5f) },
            new RegionScatter { kind = "reed", count = 44, seed = 367, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "rock", count = 40, seed = 369, xRange = new Vector2(-34f, 36f), zCenter = 8.5f, offMin = 0f, offMax = 4.5f, size = new Vector2(2.2f, 5.0f), side = 1 },
        },
    };

    // 霞の竹林（行3・列1）。朝霧にかすむ竹の林。北＝機械遺跡、西＝紅蓮の火山、東＝妖怪の里。
    public static readonly RegionDef Kasumi = new RegionDef
    {
        id = "kasumi", label = "霞の竹林", scene = "Kasumi", centerX = 425f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.0f,
        fog = Hex(0xcfe0d2), fogNear = 14f, fogFar = 46f,
        sunColor = Hex(0xfff0d0), sunIntensity = 1.35f,
        ambientSky = Hex(0xd2e4dc), ambientEquator = Hex(0xb4cdb8), ambientGround = Hex(0x7a9474),
        background = Hex(0xcfe0d2), exposure = 0.5f, rolling = true, relief = 1.5f,
        groundDiffuse = "ForestFloor/forest_leaves_02_diff_1k.jpg", groundNormal = "ForestFloor/forest_leaves_02_nor_gl_1k.jpg",
        groundTint = new Color(0.78f, 1.0f, 0.74f), pathTint = new Color(0.80f, 0.78f, 0.62f), sparkle = 0f,
        backdrop = "backdrop_kasumi.jpg", motes = 40, moteColor = new Color(0.95f, 1f, 0.85f), mist = new Color(0.30f, 0.34f, 0.30f), mistCount = 16,
        spawn = new Vector3(0f, 0f, 1.6f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Kikai", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Guren", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Youkai", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        props =
        {
            new RegionProp { kind = "tenshu", pos = new Vector2(2.0f, 15.0f), size = 1.5f, yaw = 0f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(-3.6f, -2.6f), size = 1.4f, yaw = 20f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(4.8f, 1.0f), size = 1.4f, yaw = -30f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(11.0f, -2.2f), size = 1.4f, yaw = 10f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-9.0f, 10.5f), size = 1.2f, yaw = 190f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(11.0f, 9.5f), size = 1.3f, yaw = 170f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-2.5f, 12.5f), size = 1.1f, yaw = 182f },
            new RegionProp { kind = "lantern", pos = new Vector2(-3.4f, -2.6f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "lantern", pos = new Vector2(4.6f, 0.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "rock", pos = new Vector2(9.6f, -3.4f), size = 2.4f, yaw = 40f, obstacle = 1.0f },
            new RegionProp { kind = "rock", pos = new Vector2(-10.2f, -3.2f), size = 2.8f, yaw = 120f, obstacle = 1.1f },
            new RegionProp { kind = "mossRock", pos = new Vector2(-6.2f, -1.0f), size = 1.4f, yaw = 10f },
            new RegionProp { kind = "mossRock", pos = new Vector2(-2.0f, -0.2f), size = 1.2f, yaw = 70f },
            new RegionProp { kind = "mossRock", pos = new Vector2(2.4f, -1.0f), size = 1.5f, yaw = 120f },
            new RegionProp { kind = "mossRock", pos = new Vector2(7.4f, -0.3f), size = 1.3f, yaw = 200f },
            new RegionProp { kind = "stump", pos = new Vector2(6.0f, 2.2f), size = 1.1f, yaw = 10f },
        },
        scatter =
        {
            new RegionScatter { kind = "pk:Idyllic/Bush_02_01|wo", count = 24, seed = 2401, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 7.4f, size = new Vector2(1.0f, 1.7f) },
            new RegionScatter { kind = "pk:Idyllic/Grass|ws", count = 60, seed = 2403, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.0f, offMax = 7.4f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "pk:Idyllic/BroadleafTree_01|o", count = 6, seed = 2405, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 3.5f, offMax = 7.6f, size = new Vector2(7.0f, 9.0f), side = 1 },
            new RegionScatter { kind = "slab", count = 80, seed = 811, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 0f, offMax = 1.0f, size = new Vector2(0.9f, 1.3f) },
            new RegionScatter { kind = "bamboo", count = 80, seed = 801, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 4.2f, offMax = 7.8f, size = new Vector2(0.8f, 1.1f) },
            new RegionScatter { kind = "bamboo", count = 250, seed = 803, xRange = new Vector2(-34f, 36f), zCenter = 6.4f, offMin = 0f, offMax = 4.6f, size = new Vector2(0.9f, 1.3f), side = 1 },
            new RegionScatter { kind = "fern", count = 70, seed = 805, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.5f, 0.9f) },
            new RegionScatter { kind = "rock", count = 10, seed = 807, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.2f, size = new Vector2(0.6f, 1.2f) },
        },
    };

    // 妖怪の里（行3・列2）。宵、紫の提灯の灯る高床の家々と鳥居。北＝灼砂の砂漠、西＝霞の竹林、東＝ジャングル。
    public static readonly RegionDef Youkai = new RegionDef
    {
        id = "youkai", label = "妖怪の里", scene = "Youkai", golem = "fox", centerX = 680f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.4f,
        fog = Hex(0x2a2048), fogNear = 10f, fogFar = 44f,
        sunColor = Hex(0xa8b4ff), sunIntensity = 1.05f,
        ambientSky = Hex(0x7468b4), ambientEquator = Hex(0x5c5290), ambientGround = Hex(0x383058),
        background = Hex(0x1a1436), exposure = 0.95f, rolling = true, relief = 0.7f,
        groundDiffuse = "Assets/Art/Env/gtex_cobble.png", groundNormal = "Assets/Art/Env/gtex_cobble_n.png",
        groundTint = new Color(0.92f, 0.88f, 1.05f), pathTint = new Color(0.9f, 0.85f, 1.0f), sparkle = 0f,
        backdrop = "backdrop_youkai.jpg", motes = 70, moteColor = new Color(1f, 0.62f, 0.78f),
        spawn = new Vector3(0f, 0f, 1.6f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Shakusa", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Kasumi", spawn = new Vector2(15.9f, -0.4f), row = 6 },
            new RegionExitDef { edge = "east", at = 17.1f, toScene = "Jungle", spawn = new Vector2(-14.8f, -0.4f), row = 2 },
        },
        props =
        {
            new RegionProp { kind = "tenshu", pos = new Vector2(1.0f, 15.5f), size = 1.7f, yaw = 0f },
            new RegionProp { kind = "fountain", pos = new Vector2(-8.4f, -1.2f), size = 1.0f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "fountain", pos = new Vector2(9.0f, -1.2f), size = 0.95f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-14.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-14.2f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-10.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-10.2f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-6.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-6.199999999999999f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-2.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(-2.2f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(2.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(3.0f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(6.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(7.0f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(10.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(11.0f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(14.6f, 3.3f), size = 0.66f, yaw = 180f, obstacle = 1f },
            new RegionProp { kind = "yokaiHouse", pos = new Vector2(15.0f, -5.5f), size = 0.66f, yaw = 0f, obstacle = 1f },
            new RegionProp { kind = "yokaiNpc:kappa", pos = new Vector2(-6.6f, -2.5f), size = 1f, yaw = 0f },
            new RegionProp { kind = "yokaiNpc:tengu", pos = new Vector2(3.4f, -2.6f), size = 1f, yaw = 0f },
            new RegionProp { kind = "yokaiNpc:kitsune", pos = new Vector2(11.0f, -2.6f), size = 1f, yaw = 0f },
            new RegionProp { kind = "torii", pos = new Vector2(-6.4f, -1.2f), size = 0.9f, yaw = 90f },
            new RegionProp { kind = "torii", pos = new Vector2(0.4f, -1.2f), size = 0.9f, yaw = 90f },
            new RegionProp { kind = "torii", pos = new Vector2(7.2f, -1.2f), size = 0.9f, yaw = 90f },
            new RegionProp { kind = "paperLantern", pos = new Vector2(-12.0f, 1.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "paperLantern", pos = new Vector2(-4.0f, -3.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "paperLantern", pos = new Vector2(4.0f, 1.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "paperLantern", pos = new Vector2(12.0f, -3.9f), size = 1.0f, yaw = 0f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(-9.8f, -3.3f), size = 1.3f, yaw = 0f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(1.2f, 1.6f), size = 1.3f, yaw = 0f },
            new RegionProp { kind = "stoneLantern", pos = new Vector2(7.0f, -3.4f), size = 1.3f, yaw = 0f },
        },
        scatter =
        {
            new RegionScatter { kind = "slab", count = 40, seed = 831, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 0f, offMax = 1.6f, size = new Vector2(0.5f, 0.8f) },
            new RegionScatter { kind = "deadTree", count = 5, seed = 821, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 3.4f, offMax = 7.4f, size = new Vector2(1.2f, 1.9f) },
            new RegionScatter { kind = "reed", count = 90, seed = 823, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.7f, 1.2f) },
            new RegionScatter { kind = "rock", count = 16, seed = 825, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.4f, offMax = 7.4f, size = new Vector2(0.8f, 1.6f) },
            new RegionScatter { kind = "forest", count = 90, seed = 827, xRange = new Vector2(-34f, 36f), zCenter = 8.2f, offMin = 0f, offMax = 4.6f, size = new Vector2(3.0f, 4.6f), side = 1 },
        },
    };

    // ジャングル（行3・列3）。湿った密林、板根の大木とシダ。北＝大溪谷、西＝妖怪の里。
    public static readonly RegionDef Jungle = new RegionDef
    {
        id = "jungle", label = "ジャングル", scene = "Jungle", centerX = 935f,
        minX = -16.6f, maxX = 17.6f, minZ = -8.0f, maxZ = 3.0f,
        fog = Hex(0x6a8a62), fogNear = 8f, fogFar = 34f,
        sunColor = Hex(0xffe8a8), sunIntensity = 1.55f,
        ambientSky = Hex(0x9ac0a0), ambientEquator = Hex(0x6e9a70), ambientGround = Hex(0x3c5a38),
        background = Hex(0x7ea88a), exposure = 0.5f, rolling = true, relief = 2.0f,
        groundDiffuse = "Altar/Moss_Diffuse.jpg", groundNormal = "Altar/Moss_Normal.jpg",
        groundTint = new Color(1.5f, 2.0f, 1.2f), pathTint = new Color(1.5f, 2.0f, 1.2f), sparkle = 0f,
        backdrop = "backdrop_jungle.jpg", motes = 14, moteColor = new Color(0.85f, 1f, 0.6f), mist = new Color(0.20f, 0.28f, 0.20f), mistCount = 10,
        spawn = new Vector3(-14.8f, 0f, -0.4f),
        keepClear = { new Vector2(0f, 4.2f), new Vector2(0f, 1.6f), new Vector2(0f, -6.2f), new Vector2(-14.8f, -0.4f), new Vector2(15.9f, -0.4f) },
        exits =
        {
            new RegionExitDef { edge = "north", at = 2.9f, toScene = "Daikeikoku", spawn = new Vector2(0f, -6.2f), row = 4 },
            new RegionExitDef { edge = "west", at = -15.8f, toScene = "Youkai", spawn = new Vector2(15.9f, -0.4f), row = 6 },
        },
        props =
        {
            new RegionProp { kind = "pk:ProNature/ST_Tree_01_LOD0|o", pos = new Vector2(-4.0f, 3.2f), size = 13f, yaw = 20f, obstacle = 1f },
            new RegionProp { kind = "pk:ProNature/ST_Tree_01_LOD0|o", pos = new Vector2(11.5f, 3.2f), size = 12f, yaw = 140f, obstacle = 1f },
            new RegionProp { kind = "pk:Idyllic/BroadleafTree_03|o", pos = new Vector2(-3.0f, -6.8f), size = 8f, yaw = 10f, obstacle = 1f },
            new RegionProp { kind = "vines", pos = new Vector2(-12.0f, 2.8f), size = 1.1f, yaw = 0f },
            new RegionProp { kind = "vines", pos = new Vector2(-4.4f, 3.0f), size = 1.0f, yaw = 40f },
            new RegionProp { kind = "vines", pos = new Vector2(5.0f, 3.0f), size = 1.2f, yaw = 80f },
            new RegionProp { kind = "vines", pos = new Vector2(11.4f, 2.8f), size = 1.1f, yaw = 120f },
            new RegionProp { kind = "mossRock", pos = new Vector2(-0.6f, -0.9f), size = 1.7f, yaw = 10f },
            new RegionProp { kind = "mossRock", pos = new Vector2(1.0f, -0.3f), size = 1.5f, yaw = 80f },
            new RegionProp { kind = "mossRock", pos = new Vector2(2.4f, -1.0f), size = 1.8f, yaw = 150f },
            new RegionProp { kind = "mossRock", pos = new Vector2(3.7f, -0.2f), size = 1.4f, yaw = 40f },
            new RegionProp { kind = "shaft", pos = new Vector2(-6.0f, 2.0f), size = 9f, yaw = -12f },
            new RegionProp { kind = "shaft", pos = new Vector2(7.0f, 2.5f), size = 9f, yaw = 10f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(-9.4f, 2.4f), size = 1.7f, yaw = 20f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(-1.6f, 2.8f), size = 1.9f, yaw = 80f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(7.6f, 2.5f), size = 1.6f, yaw = 140f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(13.6f, 1.8f), size = 1.8f, yaw = 200f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(-12.4f, -5.0f), size = 1.7f, yaw = 260f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(2.6f, -5.4f), size = 1.8f, yaw = 310f, obstacle = 1f },
            new RegionProp { kind = "jungleTree", pos = new Vector2(11.0f, -5.0f), size = 1.6f, yaw = 40f, obstacle = 1f },
            new RegionProp { kind = "rock", pos = new Vector2(5.0f, -3.0f), size = 2.6f, yaw = 70f, obstacle = 1.0f },
            new RegionProp { kind = "log", pos = new Vector2(-5.4f, -3.4f), size = 1.6f, yaw = 20f },
            new RegionProp { kind = "palm:PalmTreeTrio", pos = new Vector2(-6.4f, 3.0f), size = 4.2f, yaw = 80f },
            new RegionProp { kind = "palm:PalmTreeSingleBended", pos = new Vector2(10.0f, 3.0f), size = 4.4f, yaw = 40f },
        },
        riverWater = true, ford = new Vector2(-2.4f, 1.4f),
        river = new[] { new Vector3(1.4f, -8.4f, 3.0f), new Vector3(0.4f, -4.4f, 3.4f), new Vector3(1.6f, -0.6f, 3.2f), new Vector3(0.8f, 2.4f, 3.0f), new Vector3(1.4f, 5.4f, 3.0f) },
        scatter =
        {
            new RegionScatter { kind = "pk:Idyllic/Bush_01_01|wo", count = 12, seed = 2001, xRange = new Vector2(-16f, 17f), zCenter = -0.5f, offMin = 1.8f, offMax = 7.4f, size = new Vector2(1.1f, 1.8f) },
            new RegionScatter { kind = "orchid", count = 120, seed = 849, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.6f, size = new Vector2(0.9f, 1.4f) },
            new RegionScatter { kind = "fern", count = 120, seed = 841, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.6f, offMax = 7.0f, size = new Vector2(1.0f, 1.8f) },
            new RegionScatter { kind = "bush", count = 40, seed = 843, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 2.2f, offMax = 7.0f, size = new Vector2(0.9f, 1.6f) },
            new RegionScatter { kind = "reed", count = 70, seed = 845, xRange = new Vector2(-16f, 17f), zCenter = -0.6f, offMin = 1.8f, offMax = 6.8f, size = new Vector2(0.7f, 1.2f) },
            new RegionScatter { kind = "jungleTree", count = 30, seed = 847, xRange = new Vector2(-34f, 36f), zCenter = 6.2f, offMin = 0f, offMax = 5.0f, size = new Vector2(1.5f, 2.3f), side = 1 },
        },
    };

    public static readonly RegionDef[] All = { Hajimari, Hakurei, Daishinrin, Shumatsu, Gunjou, Reihou, Tasogare, Umisoko, Shakusa, Hyouga, Guren, Daikeikoku, Kikai, Kasumi, Youkai, Jungle };

    // ビルドに入れるシーン（最初の地方が先頭）
    public static void RegisterScenes()
    {
        EditorBuildSettings.scenes = All.Select(r => r.scene).Concat(new[] { "Labyrinth" })
            .Where(n => System.IO.File.Exists($"Assets/Scenes/{n}.unity"))
            .Select(n => new EditorBuildSettingsScene($"Assets/Scenes/{n}.unity", true)).ToArray();
    }
}

// 地方ごとの共通部品：出現位置の処理、端の出口（Trigger）と壁
public static class RegionBuild
{
    public static void AddRegionParts(RegionDef def)
    {
        var root = new GameObject("Region").transform;
        var arrival = root.gameObject.AddComponent<RegionArrival>();
        BuildLakesideScene.Set(arrival, "snowTerrain", p => p.boolValue = def.rolling);
        BuildLakesideScene.Set(arrival, "relief", p => p.floatValue = def.relief);

        float centerX = (def.minX + def.maxX) / 2f, centerZ = (def.minZ + def.maxZ) / 2f;
        foreach (var exit in def.exits)
        {
            if (exit.toScene == null) continue;
            var go = new GameObject("Exit_" + exit.edge + "_" + exit.toScene);
            go.transform.SetParent(root, false);
            var box = go.AddComponent<BoxCollider>();
            box.isTrigger = true;
            bool alongX = exit.edge == "east" || exit.edge == "west";
            bool positive = exit.edge == "east" || exit.edge == "north";
            float limit = alongX ? (positive ? def.maxX : def.minX) : (positive ? def.maxZ : def.minZ);
            float outer = limit + (positive ? 0.8f : -0.8f); // 壁の中心
            float mid = (exit.at + outer) / 2f, len = Mathf.Abs(outer - exit.at);
            if (alongX)
            {
                go.transform.position = new Vector3(mid, 1.5f, centerZ);
                box.size = new Vector3(len, 3f, def.maxZ - def.minZ + 2f);
            }
            else
            {
                go.transform.position = new Vector3(centerX, 1.5f, mid);
                box.size = new Vector3(def.maxX - def.minX + 2f, 3f, len);
            }
            var comp = go.AddComponent<RegionExit>();
            BuildLakesideScene.Set(comp, "scene", p => p.stringValue = exit.toScene);
            BuildLakesideScene.Set(comp, "spawn", p => p.vector2Value = exit.spawn);
            BuildLakesideScene.Set(comp, "row", p => p.intValue = exit.row);
        }
    }
}
