using UnityEngine;

// タイトル表示。何かのキー・クリック・タップで消える。
[RequireComponent(typeof(CanvasGroup))]
public class TitleOverlay : MonoBehaviour
{
    [SerializeField] float fadeSeconds = 0.6f;
    CanvasGroup group;
    bool closing;

    void Awake() { group = GetComponent<CanvasGroup>(); }

    void Update()
    {
        if (!closing && (Input.anyKeyDown || Input.touchCount > 0))
        {
            closing = true;
            group.blocksRaycasts = false;
        }
        if (!closing) return;
        group.alpha -= Time.deltaTime / fadeSeconds;
        if (group.alpha <= 0f) gameObject.SetActive(false);
    }
}
