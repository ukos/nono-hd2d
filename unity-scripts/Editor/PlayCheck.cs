using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 再生モードで nono を自動操作し、8方向・歩幅・当たり判定・波紋を数値で確かめる。
// バッチモード（-quit は付けない）：-executeMethod PlayCheck.Run
// 調べるシーンは環境変数 NONO_SCENE（未指定は Lakeside）。
[InitializeOnLoad]
public static class PlayCheck
{
    const string Flag = "NONO.PlayCheck";
    const string Errors = "NONO.PlayCheckErrors";
    static IEnumerator routine;
    static int lastFrame = -1, warmup;

    static PlayCheck()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        string scene = Environment.GetEnvironmentVariable("NONO_SCENE");
        EditorSceneManager.OpenScene(string.IsNullOrEmpty(scene) ? "Assets/Scenes/Lakeside.unity" : scene);
        DumpColliders();
        Footprints();
        SessionState.SetBool(Flag, true);
        SessionState.SetInt(Errors, 0);
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void OnLog(string message, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            SessionState.SetInt(Errors, SessionState.GetInt(Errors, 0) + 1);
    }

    static void DumpColliders()
    {
        var lines = new List<string>();
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            var p = c.transform.position;
            if (c is CapsuleCollider cap) lines.Add($"capsule ({p.x:F2},{p.z:F2}) r={cap.radius:F3}");
            else if (c is BoxCollider box) lines.Add($"box ({p.x + box.center.x:F2},{p.z + box.center.z:F2}) size=({box.size.x:F2},{box.size.z:F2}) trigger={box.isTrigger}");
        }
        lines.Sort(StringComparer.Ordinal);
        foreach (var l in lines) Debug.Log("CHECK collider " + l);
    }

    // 足元〜背丈の高さで、見た目が当たり判定の円からどれだけはみ出すか（葉は除く）
    static void Footprints()
    {
        var capsules = UnityEngine.Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None);
        foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            string name = mr.transform.parent != null ? mr.transform.parent.name : "";
            if (!(name.StartsWith("Oak") || name.StartsWith("PoplarTree") || name.StartsWith("rock") ||
                  name.StartsWith("tree_stump") || name.StartsWith("dead_tree_trunk"))) continue;
            var b = mr.bounds;
            if (b.center.z > 10f || Mathf.Max(b.size.x, b.size.z) < 0.45f) continue; // 対岸と小石は対象外
            var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var materials = mr.sharedMaterials;
            float worst = float.NegativeInfinity, foot = float.NegativeInfinity;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                if (materials[Mathf.Min(s, materials.Length - 1)].IsKeywordEnabled("_ALPHATEST_ON")) continue;
                foreach (int i in mesh.GetTriangles(s))
                {
                    var w = mr.transform.TransformPoint(vertices[i]);
                    float above = w.y - Meadow.Height(w.x, w.z);
                    if (above < 0.05f || above > 1.2f) continue;
                    float outside = capsules.Min(c => Vector2.Distance(new Vector2(w.x, w.z), new Vector2(c.transform.position.x, c.transform.position.z)) - c.radius);
                    worst = Mathf.Max(worst, outside);
                    if (above < 0.4f) foot = Mathf.Max(foot, outside);
                }
            }
            Debug.Log($"CHECK footprint {name} at ({b.center.x:F2},{b.center.z:F2}) width={Mathf.Max(b.size.x, b.size.z):F2} max_outside={worst:F2} foot_outside={foot:F2}");
        }
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        if (Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        Time.captureFramerate = 30; // 実行速度に左右されないよう 1 フレーム = 1/30 秒に固定
        if (++warmup < 10) return;
        if (routine == null) routine = Scenario();
        bool more;
        try { more = routine.MoveNext(); }
        catch (Exception e) { Debug.LogException(e); more = false; }
        if (more) return;

        int errors = SessionState.GetInt(Errors, 0);
        Debug.Log($"CHECK done, runtime errors = {errors}");
        SessionState.SetBool(Flag, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(errors == 0 ? 0 : 2);
    }

    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    // 地方の切り替え：湖畔の東端から白嶺へ、白嶺の西端から湖畔へ、歩いて往復する
    static IEnumerator Trip()
    {
        PlayerController player = null; VirtualJoystick stick = null; CharacterController cc = null;
        var velocity = typeof(PlayerController).GetField("velocity", Private);
        var input = typeof(VirtualJoystick).GetProperty("InputVector");
        void Refind()
        {
            player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
            stick = UnityEngine.Object.FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
            cc = player.GetComponent<CharacterController>();
        }
        void Push(Vector2 v) => input.SetValue(stick, v);
        void Warp(float x, float z)
        {
            cc.enabled = false;
            player.transform.position = new Vector3(x, 0f, z);
            cc.enabled = true;
            velocity.SetValue(player, Vector2.zero);
            Physics.SyncTransforms();
        }
        IEnumerator Walk(Vector2 dir, string target, string label)
        {
            string before = RegionTransition.CurrentScene;
            var b = player.transform.position;
            int n = 0;
            while (n++ < 3000 && !(RegionTransition.CurrentScene == target && !RegionTransition.Busy && n > 2))
            {
                if (stick != null) Push(dir);
                yield return null;
            }
            // 読み込み直後はプレイヤーとスティックが新しくなる
            yield return null; yield return null;
            Refind();
            Push(Vector2.zero);
            var a = player.transform.position;
            Debug.Log($"CHECK trip {label}: {before} ({b.x:F2},{b.z:F2}) -> {RegionTransition.CurrentScene} ({a.x:F2},{a.z:F2}) frames={n} busy={RegionTransition.Busy}");
        }

        Refind();
        for (int round = 1; round <= 2; round++)
        {
            Warp(13.0f, -0.6f);
            for (int i = 0; i < 20; i++) yield return null;
            { var w = Walk(Vector2.right, "Hakurei", $"round{round} lake->hakurei"); while (w.MoveNext()) yield return null; }
            for (int i = 0; i < 30; i++) yield return null;
            // 到着後に動けること（東へ少し歩く）と、出現位置が出口の外であること
            var s0 = player.transform.position; Push(Vector2.right);
            for (int i = 0; i < 30; i++) yield return null;
            Push(Vector2.zero);
            Debug.Log($"CHECK trip walk_after_arrival dx={player.transform.position.x - s0.x:F2} scene={RegionTransition.CurrentScene}");
            // 東の壁まで歩いて止まること
            Warp(16.0f, -0.4f); Push(Vector2.right);
            for (int i = 0; i < 90; i++) yield return null;
            Push(Vector2.zero);
            Debug.Log($"CHECK trip hakurei_east_wall x={player.transform.position.x:F2} scene={RegionTransition.CurrentScene}");
            Warp(-12.5f, -0.4f);
            for (int i = 0; i < 20; i++) yield return null;
            { var w = Walk(Vector2.left, "Lakeside", $"round{round} hakurei->lake"); while (w.MoveNext()) yield return null; }
            for (int i = 0; i < 30; i++) yield return null;
        }
    }

    static IEnumerator Scenario()
    {
        if (Environment.GetEnvironmentVariable("NONO_TRIP") == "1")
        {
            var trip = Trip();
            while (trip.MoveNext()) yield return trip.Current;
            yield break;
        }
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        var stick = UnityEngine.Object.FindFirstObjectByType<VirtualJoystick>(FindObjectsInactive.Include);
        var cc = player.GetComponent<CharacterController>();
        var anim = player.GetComponentInChildren<SpriteFrameAnimator>();
        var sr = anim.GetComponent<SpriteRenderer>();
        var velocity = typeof(PlayerController).GetField("velocity", Private);
        var phase = typeof(SpriteFrameAnimator).GetField("walkPhase", Private);
        var input = typeof(VirtualJoystick).GetProperty("InputVector");

        void Push(Vector2 v) => input.SetValue(stick, v);
        void Warp(float x, float z)
        {
            cc.enabled = false;
            player.transform.position = new Vector3(x, 0f, z);
            cc.enabled = true;
            velocity.SetValue(player, Vector2.zero);
            Physics.SyncTransforms();
        }
        int Cell(out int col)
        {
            var rect = sr.sprite.rect;
            col = Mathf.RoundToInt(rect.x / rect.width);
            return Mathf.RoundToInt((sr.sprite.texture.height - rect.y) / rect.height) - 1;
        }

        // 1) 8方向と歩幅
        string[] names = { "S", "SE", "E", "NE", "N", "NW", "W", "SW" };
        for (int d = 0; d < 8; d++)
        {
            float a = (-90f + 45f * d) * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Warp(-0.8f, -2.5f);
            Push(dir);
            for (int i = 0; i < 20; i++) yield return null; // 向きの切り替えを待つ
            var start = player.transform.position;
            float phase0 = (float)phase.GetValue(anim);
            var cols = new StringBuilder();
            var rows = new HashSet<int>();
            for (int i = 0; i < 24; i++)
            {
                yield return null;
                rows.Add(Cell(out int col));
                cols.Append(col);
            }
            var moved = player.transform.position - start;
            float dist = new Vector2(moved.x, moved.z).magnitude;
            float stride = dist / Mathf.Max(0.0001f, (float)phase.GetValue(anim) - phase0);
            Debug.Log($"CHECK walk {names[d]} row={string.Join("/", rows)} heading={Mathf.Atan2(moved.z, moved.x) * Mathf.Rad2Deg:F0} speed={dist / 0.8f:F2} step={stride:F3} cols={cols}");
            Push(Vector2.zero);
            for (int i = 0; i < 20; i++) yield return null;
        }

        // 2) 当たり判定：各障害物へ8方向から歩き込み、最も近づいた距離を見る
        var obstacles = UnityEngine.Object.FindObjectsByType<CapsuleCollider>(FindObjectsSortMode.None)
            .Where(c => c.GetComponent<CharacterController>() == null)
            .OrderBy(c => c.transform.position.x).ThenBy(c => c.transform.position.z).ToArray();
        foreach (var o in obstacles)
        {
            var center = new Vector2(o.transform.position.x, o.transform.position.z);
            float contact = o.radius + cc.radius;
            float worst = float.PositiveInfinity, gap = 0f;
            int tried = 0;
            for (int d = 0; d < 8; d++)
            {
                float a = 45f * d * Mathf.Deg2Rad;
                var from = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (contact + 0.5f);
                if (Mathf.Abs(from.x) > 15.4f || from.y < -8.5f || from.y > 2.95f) continue;
                Warp(from.x, from.y);
                if (Physics.OverlapCapsule(new Vector3(from.x, 0.32f, from.y), new Vector3(from.x, 0.92f, from.y), cc.radius,
                        ~0, QueryTriggerInteraction.Ignore).Any(h => h != cc)) continue;
                tried++;
                for (int i = 0; i < 40; i++)
                {
                    var p = new Vector2(player.transform.position.x, player.transform.position.z);
                    Push((center - p).normalized);
                    yield return null;
                    p = new Vector2(player.transform.position.x, player.transform.position.z);
                    worst = Mathf.Min(worst, Vector2.Distance(p, center));
                    gap = Mathf.Max(gap, Mathf.Abs(player.transform.Find("Body").position.y - Meadow.Height(p.x, p.y)));
                }
                Push(Vector2.zero);
            }
            Debug.Log($"CHECK collide ({center.x:F2},{center.y:F2}) contact={contact:F3} closest={worst:F3} tried={tried} off_ground={gap:F3}");
        }

        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Lakeside") yield break; // 以降は湖畔専用

        // 3) 波紋：草 → 水際 → 草 と歩いて出入りする（瞬間移動ではトリガーの出入りが起きないため）
        Warp(-2.6f, -1.0f);
        for (int i = 0; i < 40; i++) yield return null;
        var legs = new (string label, Vector2 push, int frames)[]
        {
            ("grass_to_water", Vector2.up, 43), ("along_water", Vector2.right, 40),
            ("back_to_grass", Vector2.down, 40), ("along_grass", Vector2.right, 40),
        };
        foreach (var leg in legs)
        {
            Push(leg.push);
            int most = 0, last = 0;
            for (int i = 0; i < leg.frames; i++)
            {
                yield return null;
                last = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Count(r => r.name == "Ripple");
                most = Mathf.Max(most, last);
            }
            Debug.Log($"CHECK ripple {leg.label} z={player.transform.position.z:F2} max_visible={most} at_end={last}");
        }
        Push(Vector2.zero);

        // 4) 置物とクロガネに正面から歩き込んだ状態を撮る
        var touches = new (string name, Vector2 center, Vector2 from)[]
        {
            ("oak", new Vector2(-6.2f, 1.0f), new Vector2(-4.9f, 0.1f)), ("rock", new Vector2(-4.3f, 1.95f), new Vector2(-3.2f, 0.7f)),
            ("stump", new Vector2(7.9f, -0.9f), new Vector2(6.6f, -1.6f)), ("kurogane", new Vector2(2.6f, 0.4f), new Vector2(1.2f, 0.3f)),
            ("drift", new Vector2(2.4f, 2.5f), new Vector2(2.4f, 1.2f)),
        };
        foreach (var t in touches)
        {
            Warp(t.from.x, t.from.y);
            for (int i = 0; i < 30; i++)
            {
                var p = new Vector2(player.transform.position.x, player.transform.position.z);
                Push((t.center - p).normalized);
                yield return null;
            }
            Push(Vector2.zero);
            for (int i = 0; i < 90; i++) yield return null; // カメラが追いつくのを待つ
            CaptureScreenshot.Capture(1280, 720, $"Screenshots/check/{t.name}.png");
        }
    }
}
