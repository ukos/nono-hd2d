using UnityEngine;
using UnityEngine.SceneManagement;

// 確認用：アドレスに ?go=シーン名 を付けると、そのシーンから始める（例 index.html?go=Guren）。付けなければ何もしない。
public class DebugHider : MonoBehaviour
{
    public string[] names; float t;
    void Update()
    {
        t += Time.deltaTime; if (t < 4f) return; t = 0f;
        foreach (var tr in FindObjectsByType<Transform>(FindObjectsSortMode.None)) foreach (var n in names) if (tr.name == n) tr.gameObject.SetActive(false);
    }
}

public static class DebugBoot
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Go()
    {
        string u = Application.absoluteURL; int h = u.IndexOf("hide=");
        if (h >= 0) { string names = u.Substring(h + 5).Split('&', '#')[0]; var dh = new GameObject("DebugHide"); Object.DontDestroyOnLoad(dh); dh.AddComponent<DebugHider>().names = names.Split(','); }   // 確認用：名前を指定して物を消す（光の玉の切り分け）
        int i = u.IndexOf("go=");
        if (i < 0) return;
        string n = u.Substring(i + 3).Split('&', '#')[0];
        if (!string.IsNullOrEmpty(n) && SceneManager.GetActiveScene().name != n && Application.CanStreamedLevelBeLoaded(n)) SceneManager.LoadScene(n);
    }
}
