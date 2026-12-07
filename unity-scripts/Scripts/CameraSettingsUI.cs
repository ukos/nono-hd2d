using UnityEngine;
using UnityEngine.SceneManagement;

// 画面右上の「設定」ボタンと設定画面（lite 版の設定画面と同じ構成：全体マップ・カメラ・視点・BGM）。
// どの場面にも自動で1つ出る。設定を開いている間は主人公が動かない。半透明なので、画面を見ながらカメラを調整できる。
// 剣の進化状態・お宝は、この試作にはその仕組みがないので載せていない。
public class CameraSettingsUI : MonoBehaviour
{
    public static float BottomY;   // ボタンの下端（他の表示が避ける）
    public static bool Open;
    Vector2 scroll; bool dragging, dragMoved, dragOnSlider; readonly System.Collections.Generic.List<Rect> sliderRects = new System.Collections.Generic.List<Rect>(); Font font; GUIStyle btn, label, small, cell, slider, thumb; int styleSize;

    // 全体マップ（4×4、上が北）。シーン名・表示名・色
    static readonly string[] Scenes = { "Lakeside", "Hyouga", "Gunjou", "Umisoko", "Reihou", "Daishinrin", "Tasogare", "Shumatsu", "Hakurei", "Kikai", "Shakusa", "Daikeikoku", "Guren", "Kasumi", "Youkai", "Jungle" };
    static readonly string[] Names = { "はじまりの野", "氷河", "群青の海", "海の底", "天嶺の霊峰", "大森林", "黄昏の地", "終末の大地", "白嶺の雪山", "機械遺跡", "灼砂の砂漠", "大溪谷", "紅蓮の火山", "霞の竹林", "妖怪の里", "ジャングル" };
    static readonly Color[] Cols =
    {
        new Color(0.26f, 0.36f, 0.50f), new Color(0.50f, 0.64f, 0.72f), new Color(0.10f, 0.20f, 0.46f), new Color(0.05f, 0.22f, 0.30f),
        new Color(0.55f, 0.70f, 0.85f), new Color(0.12f, 0.30f, 0.15f), new Color(0.46f, 0.26f, 0.32f), new Color(0.36f, 0.10f, 0.10f),
        new Color(0.70f, 0.76f, 0.86f), new Color(0.52f, 0.36f, 0.16f), new Color(0.76f, 0.62f, 0.34f), new Color(0.62f, 0.36f, 0.20f),
        new Color(0.52f, 0.12f, 0.05f), new Color(0.58f, 0.72f, 0.62f), new Color(0.22f, 0.16f, 0.38f), new Color(0.14f, 0.40f, 0.20f),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<CameraSettingsUI>() != null) return;
        var go = new GameObject("CameraSettingsUI"); DontDestroyOnLoad(go); go.AddComponent<CameraSettingsUI>();
    }

    void Awake()
    {
        CameraFollow.DistAdd = PlayerPrefs.GetFloat("cam_dist", 0f);
        CameraFollow.HeightAdd = PlayerPrefs.GetFloat("cam_height", 0f);
        CameraFollow.LookAdd = PlayerPrefs.GetFloat("cam_look", 0f);
        BgmPlayer.Muted = PlayerPrefs.GetInt("bgm_off", 0) == 1;
    }
    void Save() { PlayerPrefs.SetFloat("cam_dist", CameraFollow.DistAdd); PlayerPrefs.SetFloat("cam_height", CameraFollow.HeightAdd); PlayerPrefs.SetFloat("cam_look", CameraFollow.LookAdd); PlayerPrefs.SetInt("bgm_off", BgmPlayer.Muted ? 1 : 0); PlayerPrefs.Save(); }

    void OnGUI()
    {
        if (FindFirstObjectByType<CameraFollow>() == null) { BottomY = 0f; Open = false; return; }
        if (font == null) font = Resources.Load<Font>("RegionLabelFont");
        int u = Mathf.Max(18, Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.034f));
        if (btn == null || styleSize != u)
        {
            styleSize = u;
            btn = new GUIStyle(GUI.skin.button) { font = font, fontSize = u, alignment = TextAnchor.MiddleCenter };
            label = new GUIStyle(GUI.skin.label) { font = font, fontSize = u, alignment = TextAnchor.MiddleLeft, richText = true }; label.normal.textColor = Color.white;
            small = new GUIStyle(label) { alignment = TextAnchor.MiddleRight };
            cell = new GUIStyle(label) { fontSize = Mathf.Max(11, Mathf.RoundToInt(u * 0.62f)), alignment = TextAnchor.MiddleCenter, wordWrap = true };
            slider = new GUIStyle(GUI.skin.horizontalSlider) { fixedHeight = u * 0.45f };
            thumb = new GUIStyle(GUI.skin.horizontalSliderThumb) { fixedWidth = u * 1.1f, fixedHeight = u * 1.1f };
        }
        float pad = u * 0.6f, bw = u * 4.5f, bh = u * 2.0f; // 設定ボタン（ひとまわり大きく）
        // 画面端・ノッチ・角丸から離す余白
        var sa = Screen.safeArea; float mm = Mathf.Min(Screen.width, Screen.height) * 0.045f;
        float mL = sa.x + mm, mR = (Screen.width - sa.xMax) + mm, mT = (Screen.height - sa.yMax) + mm, mB = sa.y + mm;
        var br = new Rect(Screen.width - bw - mR - u * 1.6f, mT, bw, bh); // 少し左へ
        BottomY = br.yMax;
        var old = GUI.color; GUI.color = new Color(1f, 1f, 1f, Open ? 0.95f : 0.75f);
        if (!Open && GUI.Button(br, "設定", btn)) Open = true;
        GUI.color = old;
        if (!Open) return;

        float ww = Mathf.Min(Screen.width - mL - mR, u * 24f), rowH = u * 2.0f;
        float cw = (ww - pad * 2f - u * 0.3f * 3f) / 4f, ch = cw * 0.46f;
        float blankH = u * 1.6f, camRow = u * 3.0f, btnH = u * 2.2f;
        float wh = rowH + 2f * (u * 1.5f + blankH + u * 0.3f) + (u * 1.5f + 4f * ch + u * 0.3f * 3f + u * 0.6f + u * 0.5f) + (u * 1.5f + camRow * 3f + u * 0.4f + btnH) + pad * 2f;
        var wr = new Rect(Screen.width - ww - mR, mT, ww, Mathf.Min(wh, Screen.height - mT - mB));
        GUI.color = new Color(0.02f, 0.03f, 0.08f, 0.62f); GUI.DrawTexture(wr, Texture2D.whiteTexture); GUI.color = old;

        // スワイプでのスクロール（スライダー上から始めたドラッグは除く）
        float maxScroll = Mathf.Max(0f, wh - wr.height);
        var ev = Event.current;
        if (ev.type == EventType.MouseDown) { dragging = wr.Contains(ev.mousePosition); dragMoved = false; dragOnSlider = false; var lp = ev.mousePosition - wr.position + scroll; foreach (var sr in sliderRects) if (sr.Contains(lp)) dragOnSlider = true; }
        else if (ev.type == EventType.MouseDrag && dragging && !dragOnSlider) { if (Mathf.Abs(ev.delta.y) > 0f) { scroll.y -= ev.delta.y; dragMoved = true; } }
        else if (ev.type == EventType.MouseUp) dragging = false;
        if (ev.type == EventType.ScrollWheel && wr.Contains(ev.mousePosition)) { scroll.y += ev.delta.y * u * 1.5f; ev.Use(); }
        scroll.y = Mathf.Clamp(scroll.y, 0f, maxScroll);
        sliderRects.Clear();

        scroll = GUI.BeginScrollView(wr, scroll, new Rect(0, 0, ww, wh), false, false, GUIStyle.none, GUIStyle.none);
        float x = pad, y = pad;
        GUI.Label(new Rect(x, y, ww * 0.5f, rowH), "設定", label);
        if (GUI.Button(new Rect(ww - pad - u * 5.5f, y + rowH * 0.08f, u * 5.5f, rowH * 0.84f), "閉じる", btn)) { Open = false; Save(); }
        y += rowH;

        // ---- 剣の進化状態・お宝（この試作にはまだ仕組みがないので、枠だけ） ----
        foreach (var title in new[] { "剣の進化状態", "お宝" })
        {
            GUI.Label(new Rect(x, y, ww, u * 1.4f), title, label); y += u * 1.5f;
            GUI.color = new Color(1f, 1f, 1f, 0.08f); GUI.DrawTexture(new Rect(x, y, ww - pad * 2f, blankH), Texture2D.whiteTexture); GUI.color = old;
            y += blankH + u * 0.3f;
        }

        // ---- 全体マップ ----
        GUI.Label(new Rect(x, y, ww, u * 1.4f), "全体マップ（上が北）", label); y += u * 1.5f;
        string cur = SceneManager.GetActiveScene().name; bool inLab = cur == "Labyrinth"; string curCell = inLab ? "Tasogare" : cur;
        var player = FindFirstObjectByType<PlayerController>();
        for (int i = 0; i < 16; i++)
        {
            int cx = i % 4, cy = i / 4;
            var r = new Rect(x + cx * (cw + u * 0.3f), y + cy * (ch + u * 0.3f), cw, ch);
            GUI.color = new Color(Cols[i].r, Cols[i].g, Cols[i].b, 0.9f); GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old; GUI.Label(r, Names[i], cell);
            if (Scenes[i] == curCell)
            {
                GUI.color = new Color(1f, 0.85f, 0.3f, 1f);
                float t = Mathf.Max(2f, u * 0.14f);
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), Texture2D.whiteTexture);
                if (!inLab && player != null)
                {
                    float px = Mathf.Clamp01(Mathf.InverseLerp(-16.6f, 17.6f, player.transform.position.x)), pz = Mathf.Clamp01(Mathf.InverseLerp(-8f, 3.4f, player.transform.position.z));
                    float d = u * 0.5f; GUI.color = new Color(1f, 0.25f, 0.25f, 1f);
                    GUI.DrawTexture(new Rect(r.x + px * (r.width - d), r.yMax - d - pz * (r.height - d), d, d), Texture2D.whiteTexture);
                }
                GUI.color = old;
            }
        }
        y += 4f * (ch + u * 0.3f) + u * 0.3f;
        if (inLab) { GUI.Label(new Rect(x, y - u * 0.2f, ww, u * 1.2f), "いまは大迷宮の中（入口は黄昏の地）", cell); }
        y += u * 0.5f;

        // ---- カメラ・視点（1項目＝上段に名前と値、下段にスライダー） ----
        GUI.Label(new Rect(x, y, ww, u * 1.4f), "カメラ・視点", label); y += u * 1.5f;
        float cwid = ww - pad * 2f;
        bool changed = false;
        float Row(string name, string hint, float v, float lo, float hi)
        {
            GUI.Label(new Rect(x, y, cwid * 0.7f, u * 1.3f), name + "  <size=" + Mathf.RoundToInt(u * 0.6f) + "><color=#b8c4e0>" + hint + "</color></size>", label);
            var sr = new Rect(x, y + u * 1.55f, cwid, u * 1.2f); sliderRects.Add(new Rect(sr.x - u * 0.5f, sr.y - u * 0.4f, sr.width + u, sr.height + u * 0.8f));
            float nv = GUI.HorizontalSlider(new Rect(sr.x, sr.y + u * 0.35f, sr.width, u * 0.6f), v, lo, hi, slider, thumb);
            GUI.Label(new Rect(x + cwid * 0.7f, y, cwid * 0.3f, u * 1.3f), nv.ToString("0.0"), small);
            if (!Mathf.Approximately(nv, v)) changed = true;
            y += camRow; return nv;
        }
        CameraFollow.DistAdd = Row("距離", "近い ↔ 遠い", CameraFollow.DefDist + CameraFollow.DistAdd, 5f, 14f) - CameraFollow.DefDist;
        CameraFollow.HeightAdd = Row("高さ", "低い ↔ 高い", CameraFollow.DefHeight + CameraFollow.HeightAdd, 3f, 12f) - CameraFollow.DefHeight;
        CameraFollow.LookAdd = Row("角度（注視点）", "手前 ↔ 奥", CameraFollow.DefLook + CameraFollow.LookAdd, 0f, 4f) - CameraFollow.DefLook;
        y += u * 0.4f;
        float gap = u * 0.6f, half = (cwid - gap) / 2f;
        if (GUI.Button(new Rect(x, y, half, btnH), "カメラを初期値に戻す", btn)) { CameraFollow.DistAdd = CameraFollow.HeightAdd = CameraFollow.LookAdd = 0f; changed = true; }
        if (GUI.Button(new Rect(x + half + gap, y, half, btnH), BgmPlayer.Muted ? "BGM OFF" : "BGM ON", btn)) { BgmPlayer.Muted = !BgmPlayer.Muted; changed = true; }
        GUI.EndScrollView();
        if (changed) Save();
    }
}
