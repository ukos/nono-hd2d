using System.Collections.Generic;
using UnityEngine;

// ---------- 大迷宮の生成（lite 版 generateLabyrinth の移植。同じ seed なら同じ迷宮） ----------
public class LabRoom { public int x, y, w, h, cx, cy; }
public class LabTrap { public int tx, ty; public string kind; }
public class LabData
{
    public int w, h, floor; public string band; public bool deepest;
    public byte[] tiles;                 // 0=床 1=壁
    public Vector2Int start, goal;
    public List<LabRoom> rooms = new List<LabRoom>();
    public Dictionary<LabRoom, string> types = new Dictionary<LabRoom, string>();
    public List<LabTrap> traps = new List<LabTrap>();
    public int pathLen;
    public bool IsFloor(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && tiles[y * w + x] == 0;
}

public static class LabyrinthGen
{
    class Rng
    {
        uint a; public Rng(uint seed) { a = seed; }
        public double Next() // mulberry32（JS 版と同じ）
        {
            unchecked
            {
                a += 0x6D2B79F5u; uint t = a;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public int Int(int n) => (int)System.Math.Floor(Next() * n);
    }

    public static string BandOf(int f) => f <= 5 ? "low" : f <= 10 ? "mid" : "deep";
    public static string BandName(string b) => b == "low" ? "低層" : b == "mid" ? "中層" : "深層";

    public static LabData ForFloor(int runSeed, int floor, int deepestFloor)
    {
        string band = BandOf(floor);
        uint seedF = unchecked((uint)(runSeed * 31 + floor * 977));
        int w = 25, h = 19, rooms = 9;
        if (band == "mid") { w = 31; h = 23; rooms = 12; }
        else if (band == "deep")
        {
            int k = new Rng(seedF).Int(3);
            if (k == 0) { w = 19; h = 15; rooms = 7; } else if (k == 1) { w = 23; h = 15; rooms = 7; } else { w = 23; h = 19; rooms = 8; }
        }
        return Generate(seedF, w, h, rooms, floor, band, floor == deepestFloor);
    }

    public static int[] Bfs(LabData d, Vector2Int s)
    {
        var dist = new int[d.w * d.h]; for (int i = 0; i < dist.Length; i++) dist[i] = -1;
        var q = new List<int> { s.y * d.w + s.x }; dist[q[0]] = 0;
        int[] dx = { 1, -1, 0, 0 }, dy = { 0, 0, 1, -1 };
        for (int head = 0; head < q.Count; head++)
        {
            int cur = q[head], cx = cur % d.w, cy = cur / d.w;
            for (int k = 0; k < 4; k++)
            {
                int nx = cx + dx[k], ny = cy + dy[k];
                if (nx < 0 || ny < 0 || nx >= d.w || ny >= d.h) continue;
                int ni = ny * d.w + nx;
                if (d.tiles[ni] == 0 && dist[ni] < 0) { dist[ni] = dist[cur] + 1; q.Add(ni); }
            }
        }
        return dist;
    }

    public static LabData Generate(uint seed, int w, int h, int targetRooms, int floor, string band, bool deepest)
    {
        var d = new LabData { w = w, h = h, floor = floor, band = band, deepest = deepest, tiles = new byte[w * h] };
        for (int i = 0; i < d.tiles.Length; i++) d.tiles[i] = 1;
        var rng = new Rng(seed);
        int tries = 0;
        while (d.rooms.Count < targetRooms && tries < 400)
        {
            tries++;
            int rw = 3 + rng.Int(3), rh = 3 + rng.Int(2);
            int rx = 1 + rng.Int(w - rw - 2), ry = 1 + rng.Int(h - rh - 2);
            bool overlap = false;
            foreach (var r in d.rooms) if (rx < r.x + r.w + 1 && rx + rw + 1 > r.x && ry < r.y + r.h + 1 && ry + rh + 1 > r.y) { overlap = true; break; }
            if (overlap) continue;
            d.rooms.Add(new LabRoom { x = rx, y = ry, w = rw, h = rh, cx = rx + (rw >> 1), cy = ry + (rh >> 1) });
        }
        void Carve(int x, int y) { if (x > 0 && y > 0 && x < w - 1 && y < h - 1) d.tiles[y * w + x] = 0; }
        foreach (var r in d.rooms) for (int y = r.y; y < r.y + r.h; y++) for (int x = r.x; x < r.x + r.w; x++) Carve(x, y);
        var centers = d.rooms.ConvertAll(r => new Vector2Int(r.cx, r.cy));
        var connected = new List<int> { 0 }; var rest = new List<int>(); for (int i = 1; i < centers.Count; i++) rest.Add(i);
        var edges = new List<Vector2Int>();
        while (rest.Count > 0)
        {
            int bi = -1, bj = -1, bd = 1000000;
            foreach (int i in connected) foreach (int j in rest)
            {
                int dd = Mathf.Abs(centers[i].x - centers[j].x) + Mathf.Abs(centers[i].y - centers[j].y);
                if (dd < bd) { bd = dd; bi = i; bj = j; }
            }
            edges.Add(new Vector2Int(bi, bj)); connected.Add(bj); rest.Remove(bj);
        }
        for (int i = 0; i + 1 < centers.Count; i++) if (rng.Next() < 0.3) edges.Add(new Vector2Int(i, i + 1)); // ループ
        foreach (var e in edges)
        {
            Vector2Int a = centers[e.x], b = centers[e.y]; int x = a.x, y = a.y;
            void DigH(int x2) { while (x != x2) { Carve(x, y); x += (int)Mathf.Sign(x2 - x); } Carve(x, y); }
            void DigV(int y2) { while (y != y2) { Carve(x, y); y += (int)Mathf.Sign(y2 - y); } Carve(x, y); }
            if (rng.Next() < 0.5) { DigH(b.x); DigV(b.y); } else { DigV(b.y); DigH(b.x); }
        }
        // start/goal は部屋同士で最も遠いペア
        d.start = centers[0]; d.goal = centers[0]; int gd = -1;
        foreach (var c in centers)
        {
            var dist = Bfs(d, c);
            foreach (var o in centers) { int dd = dist[o.y * w + o.x]; if (dd > gd) { gd = dd; d.start = c; d.goal = o; } }
        }
        d.pathLen = gd;
        LabRoom RoomOf(int tx, int ty) => d.rooms.Find(r => tx >= r.x && tx < r.x + r.w && ty >= r.y && ty < r.y + r.h);
        var startRoom = RoomOf(d.start.x, d.start.y); var goalRoom = RoomOf(d.goal.x, d.goal.y);
        d.types[startRoom] = "start";
        if (goalRoom != null && goalRoom != startRoom) d.types[goalRoom] = deepest ? "treasure" : "stairs";
        var restRooms = d.rooms.FindAll(r => !d.types.ContainsKey(r));
        if (floor % 5 == 0 && !deepest && restRooms.Count > 0)
        {
            var small = restRooms.FindAll(r => r.w * r.h <= 2); var cand = small.Count > 0 ? small : restRooms;
            d.types[cand[rng.Int(cand.Count)]] = "spring";
        }
        int houses = 0;
        foreach (var r in restRooms)
        {
            if (d.types.ContainsKey(r)) continue;
            double x = rng.Next();
            if (x < 0.28) d.types[r] = "empty";
            else if (x < 0.64) d.types[r] = "monster";
            else if (x < 0.86) d.types[r] = "trap";
            else if (floor >= 2 && houses < (band == "deep" ? 3 : 2)) { houses++; d.types[r] = "house"; }
            else d.types[r] = "monster";
        }
        string[] kinds = { "spike", "spike", "arrow", "arrow", "pit", "warp" };
        foreach (var r in d.rooms)
        {
            if (d.types[r] != "trap") continue;
            int n = Mathf.RoundToInt((float)((3 + rng.Next() * 3) * (band == "deep" ? 1.5 : 1)));
            int placed = 0, guard = 0;
            while (placed < n && guard++ < 60)
            {
                int tx = r.x + rng.Int(r.w), ty = r.y + rng.Int(r.h);
                if (tx == r.cx && ty == r.cy) continue;
                if (d.traps.Exists(t => t.tx == tx && t.ty == ty)) continue;
                d.traps.Add(new LabTrap { tx = tx, ty = ty, kind = kinds[rng.Int(kinds.Length)] });
                placed++;
            }
        }
        return d;
    }
}

// 潜行の状態（シーンをまたいで持つ）。階の切り替えは同じシーンの読み直し
public static class LabyrinthState
{
    public static bool active;
    public static int seed, deepest, floor;
    public static void Begin() { active = true; seed = Random.Range(1, int.MaxValue); deepest = 11 + Random.Range(0, 10); floor = 1; }
    public static void End() { active = false; }
}
