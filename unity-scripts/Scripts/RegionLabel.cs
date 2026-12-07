using UnityEngine;

// 画面左上に地方名を表示する（白・太字・大きめ。読みやすいように影を付ける）
public class RegionLabel : MonoBehaviour
{
    [SerializeField] string label = "";
    GUIStyle style, shadow;
    Font font;

    void OnGUI()
    {
        if (string.IsNullOrEmpty(label)) return;
        int size = Mathf.Max(22, Mathf.RoundToInt(Mathf.Min(Screen.width, Screen.height) * 0.06f));
        if (font == null) font = Resources.Load<Font>("RegionLabelFont"); // 太字の日本語フォント（地方名の文字だけを切り出したもの）
        if (style == null || style.fontSize != size)
        {
            style = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft, wordWrap = false };
            style.normal.textColor = Color.white;
            shadow = new GUIStyle(style);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        }
        var sa = Screen.safeArea; float mm = Mathf.Min(Screen.width, Screen.height) * 0.045f;
        float pad = size * 0.5f, off = Mathf.Max(2f, size * 0.06f);
        var rect = new Rect(sa.x + mm, (Screen.height - sa.yMax) + mm, Screen.width - (sa.x + mm) * 2f, size * 1.6f);
        GUI.Label(new Rect(rect.x + off, rect.y + off, rect.width, rect.height), label, shadow);
        GUI.Label(rect, label, style);
    }
}
