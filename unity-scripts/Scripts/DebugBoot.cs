using UnityEngine;
using UnityEngine.SceneManagement;

// 確認用：アドレスに ?go=シーン名 を付けると、そのシーンから始める（例 index.html?go=Guren）。付けなければ何もしない。
public static class DebugBoot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Go()
    {
        string u = Application.absoluteURL; int i = u.IndexOf("go=");
        if (i < 0) return;
        string n = u.Substring(i + 3).Split('&', '#')[0];
        if (!string.IsNullOrEmpty(n) && SceneManager.GetActiveScene().name != n && Application.CanStreamedLevelBeLoaded(n)) SceneManager.LoadScene(n);
    }
}
