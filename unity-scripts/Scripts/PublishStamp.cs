using System.Collections;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// タイトル画面の下に公開日時を出す。公開のたびに更新される StreamingAssets/version.json（{"published":"2026-12-08 14:30 JST"}）を読む。
// 読めなければ何も出さない。標準フォントは日本語が出せないので、英字で表示する。
[RequireComponent(typeof(Text))]
public class PublishStamp : MonoBehaviour
{
    [System.Serializable] class Info { public string published; }

    IEnumerator Start()
    {
        var label = GetComponent<Text>(); label.text = "";
        string url = Application.streamingAssetsPath + "/version.json?t=" + System.DateTime.UtcNow.Ticks; // キャッシュを避ける
        using (var r = UnityWebRequest.Get(url))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) yield break;
            var info = JsonUtility.FromJson<Info>(r.downloadHandler.text);
            if (info != null && !string.IsNullOrEmpty(info.published)) label.text = "Published " + info.published;
        }
    }
}
