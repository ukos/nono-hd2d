using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 地方（エリア）の切り替え。地方は1シーンずつ。端の出口（RegionExit）に入ると、暗転して隣のシーンを読み込み、
// 出口に決められた出現位置へ置いて明るく戻す。出口の定義は lite 版の exits（edge / to / spawn）と同じ考え方。
public static class RegionTransition
{
    public static bool Busy { get; private set; }          // 切り替え中は操作を受け付けない
    public static bool HasTransitioned { get; private set; } // 一度でも切り替えたらタイトルは出さない
    public static string CurrentScene => SceneManager.GetActiveScene().name;

    static Vector2 pendingSpawn;
    static int pendingRow = -1;
    static bool hasPending;
    static RegionFader fader;

    public static void Go(string scene, Vector2 spawn, int row)
    {
        if (Busy) return;
        Busy = true;
        pendingSpawn = spawn;
        pendingRow = row;
        hasPending = true;
        if (fader == null)
        {
            var go = new GameObject("RegionFader");
            Object.DontDestroyOnLoad(go);
            fader = go.AddComponent<RegionFader>();
        }
        fader.StartCoroutine(fader.Run(scene));
    }

    // 新しいシーンの RegionArrival が呼ぶ。出現位置があれば取り出す
    public static bool TakeArrival(out Vector2 spawn, out int row)
    {
        spawn = pendingSpawn;
        row = pendingRow;
        bool had = hasPending;
        hasPending = false;
        return had;
    }

    internal static void Finish() { Busy = false; HasTransitioned = true; }
}

// 暗転用の画面（切り替えをまたいで残る）
public class RegionFader : MonoBehaviour
{
    const float FadeOut = 0.3f, FadeIn = 0.4f;
    CanvasGroup group;

    void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        group = gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        var imageGo = new GameObject("Black", typeof(RectTransform));
        imageGo.transform.SetParent(transform, false);
        var rt = (RectTransform)imageGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var image = imageGo.AddComponent<RawImage>();
        image.texture = Texture2D.blackTexture;
        image.raycastTarget = false;
    }

    public IEnumerator Run(string scene)
    {
        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / FadeOut;
            yield return null;
        }
        group.alpha = 1f;
        var load = SceneManager.LoadSceneAsync(scene);
        while (!load.isDone) yield return null;
        yield return null;
        yield return null; // 新しいシーンの最初のフレームが描かれるまで待つ
        RegionTransition.Finish();
        for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeIn;
            yield return null;
        }
        group.alpha = 0f;
    }
}
