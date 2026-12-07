using UnityEngine;

// HD-2D 用固定角カメラ：対象へ緩やかに追従する。
// 距離・高さ・注視点は lite 版の既定値（CAM_DEFAULTS）に合わせている。
// lite は +Z が手前、Unity は -Z が手前なので、Z の符号を反転して移植した。
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [SerializeField] Transform target;
    [SerializeField] float distance = 8.4f;       // 手前方向の距離
    [SerializeField] float height = 6.7f;         // カメラの高さ
    [SerializeField] float lookHeight = 2.0f;     // 注視点の高さ
    [SerializeField] float lookAhead = 1.6f;      // 注視点を奥へずらす量
    [SerializeField] float heightPerDepth = 0.18f;// 手前に来るほど高くする割合

    Vector3 focus, position;
    Camera cam;

    void Start()
    {
        cam = GetComponent<Camera>();
        cam.fieldOfView = FieldOfViewFor(cam.aspect);
        if (target == null) return;
        focus = Ground(target.position);
        position = Desired(focus);
        Apply();
    }

    void LateUpdate()
    {
        cam.fieldOfView = FieldOfViewFor(cam.aspect); // 端末の回転に追従
        if (target == null) return;
        float k = 1f - Mathf.Pow(0.002f, Time.deltaTime);
        focus = Vector3.Lerp(focus, Ground(target.position), k);
        position = Vector3.Lerp(position, Desired(focus), k);
        Apply();
    }

    // 垂直画角は lite と同じく画面の縦横比で切り替える（縦長ほど広く）
    public static float FieldOfViewFor(float aspect) => aspect < 0.75f ? 54f : (aspect < 1.1f ? 44f : 36f);

    static Vector3 Ground(Vector3 p) => new Vector3(p.x, 0f, p.z);

    // 設定画面（右上の「設定」ボタン）で調整する値：距離・高さ・角度（注視点の高さ）
    // 既定：距離 8.4・高さ 6.7・注視点の高さ 2.0（lite 版 CAM_DEFAULTS と同じ）。設定画面ではこれに足す形で持つ
    public const float DefDist = 8.4f, DefHeight = 6.7f, DefLook = 2.0f;
    public static float DistAdd, HeightAdd, LookAdd;
    Vector3 Desired(Vector3 f) => new Vector3(f.x, height + HeightAdd - f.z * heightPerDepth, f.z - (distance + DistAdd));

    // 画面の揺れ（地面を揺らす演出）。Kick で与えた大きさは、すぐ弱まる
    static float shake;
    public static void Kick(float amount) { shake = Mathf.Max(shake, amount); }

    void Apply()
    {
        Vector3 off = Vector3.zero;
        if (shake > 0.002f)
        {
            float t = Time.time * 38f;
            off = new Vector3(Mathf.PerlinNoise(t, 1f) - 0.5f, Mathf.PerlinNoise(t, 7f) - 0.5f, 0f) * 2f * shake;
            shake *= Mathf.Exp(-5f * Time.deltaTime);
        }
        transform.position = position + off;
        transform.LookAt(new Vector3(focus.x, lookHeight + LookAdd, focus.z + lookAhead));
    }
}
