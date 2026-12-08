using UnityEngine;

// BGM。曲は lite 版と同じ音符データ（パブリックドメインのクラシックを含む）を事前に書き出した ogg（Resources/BGM）。
// 地方のシーンごとに BgmSelector が曲名を伝える。同じ曲なら途切れず続き、違う曲ならクロスフェードする。
public class BgmPlayer : MonoBehaviour
{
    static BgmPlayer instance;
    AudioSource[] src = new AudioSource[2];
    int cur;
    string curName;
    float fade = 1f;
    const float FadeTime = 1.4f, Volume = 0.55f;
    public static bool Muted = true; // 初期はオフ（設定で入れられる）

    public static void Play(string song)
    {
        if (instance == null)
        {
            var go = new GameObject("BGM");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<BgmPlayer>();
            for (int i = 0; i < 2; i++)
            {
                instance.src[i] = go.AddComponent<AudioSource>();
                instance.src[i].loop = true; instance.src[i].playOnAwake = false; instance.src[i].volume = 0f; instance.src[i].spatialBlend = 0f;
            }
        }
        instance.Switch(song);
    }

    void Switch(string song)
    {
        if (song == curName) return;
        var clip = Resources.Load<AudioClip>("BGM/" + song);
        if (clip == null) return;
        curName = song;
        cur = 1 - cur;
        src[cur].clip = clip; src[cur].volume = 0f; src[cur].Play();
        fade = 0f;
    }

    void Update()
    {
        fade = Mathf.Min(1f, fade + Time.unscaledDeltaTime / FadeTime);
        float m = Muted ? 0f : 1f;
        src[cur].volume = Volume * fade * m;
        var old = src[1 - cur];
        old.volume = Volume * (1f - fade) * m;
        if (fade >= 1f && old.isPlaying) old.Stop();
    }
}
