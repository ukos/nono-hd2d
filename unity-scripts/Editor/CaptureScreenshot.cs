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
    static int frames;

    static CaptureScreenshot()
    {
        if (!SessionState.GetBool(Flag, false)) return;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Lakeside.unity");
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
        if (++frames < 200) return;

        Capture(1280, 720, "Screenshots/lakeside.png");
        Capture(590, 1280, "Screenshots/lakeside_portrait.png"); // iPhone 縦持ち相当

        int errors = SessionState.GetInt(Errors, 0);
        Debug.Log($"NONO: screenshot saved, runtime errors = {errors}");
        SessionState.SetBool(Flag, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(errors == 0 ? 0 : 2);
    }
}
