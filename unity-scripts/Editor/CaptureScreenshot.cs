using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 再生モードに入ってゲーム画面を PNG に保存し、実行時エラーの有無も記録する。
// バッチモード（-quit は付けない）：-executeMethod CaptureScreenshot.Run
// 出力：Screenshots/lakeside.png と lakeside_portrait.png（タッチUIとタイトルは含まない）
[InitializeOnLoad]
public static class CaptureScreenshot
{
    const string Flag = "NONO.Capture";
    const string Errors = "NONO.CaptureErrors";
    const string Name = "NONO.CaptureName";
    static int frames;

    static CaptureScreenshot()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        string scene = System.Environment.GetEnvironmentVariable("NONO_SCENE");
        if (string.IsNullOrEmpty(scene)) scene = "Lakeside";
        SessionState.SetString(Name, scene.ToLowerInvariant());
        EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity");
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

    public static void Capture(int width, int height, string path)
    {
        var cam = Camera.main;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.aspect = width / (float)height;
        cam.fieldOfView = CameraFollow.FieldOfViewFor(cam.aspect);
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        RenderPipeline.SubmitRenderRequest(cam, request); // 最初の1回は描画が崩れることがあるので捨てる
        RenderPipeline.SubmitRenderRequest(cam, request);
        RenderTexture.active = rt;
        var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.ResetAspect();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        EditorApplication.QueuePlayerLoopUpdate();
        ++frames;
        // NONO_AT="x,z" で nono をその位置へ置いて撮る
        string at = System.Environment.GetEnvironmentVariable("NONO_AT");
        if (frames == 3 && !string.IsNullOrEmpty(at))
        {
            var xz = at.Split(',');
            var player = Object.FindFirstObjectByType<PlayerController>();
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false;
            player.transform.position = new Vector3(float.Parse(xz[0]), 0f, float.Parse(xz[1]));
            cc.enabled = true;
            Physics.SyncTransforms();
        }
        if (frames < 200) return;

        string name = SessionState.GetString(Name, "lakeside") + (string.IsNullOrEmpty(at) ? "" : "_at");
        Capture(1280, 720, $"Screenshots/{name}.png");
        Capture(590, 1280, $"Screenshots/{name}_portrait.png"); // iPhone 縦持ち相当

        // 画面に入っている描画物の三角形数（視錐台に入る MeshRenderer の合計。影は含まない）
        foreach (var size in new[] { new Vector2(1280, 720), new Vector2(590, 1280) })
        {
            var cam = Camera.main;
            cam.aspect = size.x / size.y;
            cam.fieldOfView = CameraFollow.FieldOfViewFor(cam.aspect);
            var planes = GeometryUtility.CalculateFrustumPlanes(cam);
            long tris = 0;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy || !GeometryUtility.TestPlanesAABB(planes, mr.bounds)) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) tris += mf.sharedMesh.GetIndexCount(i) / 3;
            }
            Debug.Log($"NONO: visible triangles {size.x}x{size.y} = {tris}");
            cam.ResetAspect();
        }
        int errors = SessionState.GetInt(Errors, 0);
        Debug.Log($"NONO: screenshot saved, runtime errors = {errors}");
        SessionState.SetBool(Flag, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(errors == 0 ? 0 : 2);
    }
}
