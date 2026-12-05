using UnityEngine;

// 子オブジェクト（加算合成の板）をホタルとして漂わせ、明滅させる。
public class Fireflies : MonoBehaviour
{
    static readonly int ColorId = Shader.PropertyToID("_BaseColor");
    [SerializeField] Color color = new Color(1f, 0.9f, 0.55f, 1f);

    Transform[] flies;
    Vector3[] homes;
    Renderer[] renderers;
    MaterialPropertyBlock block;
    Transform cam;

    void Start()
    {
        int n = transform.childCount;
        flies = new Transform[n];
        homes = new Vector3[n];
        renderers = new Renderer[n];
        for (int i = 0; i < n; i++)
        {
            flies[i] = transform.GetChild(i);
            homes[i] = flies[i].position;
            renderers[i] = flies[i].GetComponent<Renderer>();
        }
        block = new MaterialPropertyBlock();
        if (Camera.main != null) cam = Camera.main.transform;
    }

    void LateUpdate()
    {
        float t = Time.time;
        for (int i = 0; i < flies.Length; i++)
        {
            float s = i * 7.31f;
            flies[i].position = homes[i] + new Vector3(
                Mathf.Sin(t * 0.5f + s) * 0.5f,
                Mathf.Sin(t * 0.8f + s * 1.7f) * 0.25f,
                Mathf.Cos(t * 0.4f + s * 0.6f) * 0.4f);
            if (cam != null) flies[i].rotation = cam.rotation;
            Color c = color;
            c.a = 0.8f * Mathf.Clamp01(0.5f + 0.6f * Mathf.Sin(t * 2.1f + s * 3f));
            block.SetColor(ColorId, c);
            renderers[i].SetPropertyBlock(block);
        }
    }
}
