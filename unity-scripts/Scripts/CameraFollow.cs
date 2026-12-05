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

    Vector3 Desired(Vector3 f) => new Vector3(f.x, height - f.z * heightPerDepth, f.z - distance);

    void Apply()
    {
        transform.position = position;
        transform.LookAt(new Vector3(focus.x, lookHeight, focus.z + lookAhead));
    }
}
