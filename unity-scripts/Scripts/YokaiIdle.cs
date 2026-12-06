using UnityEngine;

// 立ち絵の住人：その場で呼吸するように上下に揺れ、プレイヤーのいる側（画面の左右）へ顔を向ける。
// 元の絵は右向き。
[RequireComponent(typeof(SpriteRenderer))]
public class YokaiIdle : MonoBehaviour
{
    [SerializeField] float amp = 0.03f;
    [SerializeField] float speed = 1.6f;
    SpriteRenderer sr; SpriteShadowCaster caster; PlayerController player; Transform cam;
    float baseY, phase;

    void Start()
    {
        sr = GetComponent<SpriteRenderer>();
        caster = GetComponentInChildren<SpriteShadowCaster>();
        if (caster != null) caster.SetFrame(sr.sprite);
        player = FindFirstObjectByType<PlayerController>();
        if (Camera.main != null) cam = Camera.main.transform;
        baseY = transform.localPosition.y;
        phase = Random.value * 6.28f;
    }

    void LateUpdate()
    {
        var p = transform.localPosition;
        p.y = baseY + Mathf.Abs(Mathf.Sin(Time.time * speed + phase)) * amp;
        transform.localPosition = p;
        if (player != null && cam != null)
        {
            float side = Vector3.Dot(player.transform.position - transform.position, cam.right);
            if (Mathf.Abs(side) > 0.4f) sr.flipX = side < 0f;
        }
    }
}
