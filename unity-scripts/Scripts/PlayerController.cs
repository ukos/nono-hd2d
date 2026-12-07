using UnityEngine;

// 試作用プレイヤー：8方向歩行のみ（攻撃・ジャンプ等は入れない）
// 入力はキーボード（矢印/WASD）と VirtualJoystick の合算。
// 移動は XZ 平面。数値は lite 版（lite/index.html の animate）に合わせている。
// 見た目（スプライト）は SpriteFrameAnimator 側が担当する。
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] float moveSpeed = 2.5f;        // 最高速度[m/s]
    [SerializeField] VirtualJoystick joystick;      // 任意。未設定ならキーボードのみ

    CharacterController cc;
    SpriteFrameAnimator anim;
    Transform body;
    Vector2 velocity; // XZ 平面の速度（x=右、y=奥）

    // 他のスクリプト（波紋など）が参照する現在の状態
    public Vector2 MoveInput { get; private set; }
    public bool IsMoving { get; private set; }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        body = transform.Find("Body");
        anim = GetComponentInChildren<SpriteFrameAnimator>();
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        if (joystick != null && joystick.InputVector.sqrMagnitude > input.sqrMagnitude)
            input = joystick.InputVector;
        if (RegionTransition.Busy) input = Vector2.zero;
        input = Vector2.ClampMagnitude(input, 1f);
        if (CameraSettingsUI.Open) input = Vector2.zero; // 設定画面を開いている間は動かない
        MoveInput = input;

        // 目標速度へ指数追随（立ち上がり・停止をなめらかに）
        bool onIce = IceZone.On(transform.position.x, transform.position.z);
        float accel = 1f - Mathf.Pow(onIce ? 0.40f : 0.0025f, dt); // 氷の上は加減速がゆっくり＝滑る
        velocity += (input * moveSpeed - velocity) * accel;
        float speed = velocity.magnitude;

        // 歩幅は「実際に進んだ距離」で進める（壁に当たっている間は足踏みしない）
        float moved = 0f;
        if (speed > 0.02f)
        {
            Vector3 before = transform.position;
            // カメラが固定角（斜め見下ろし）前提なので、そのまま XZ に写す
            // 坂（RampZone）の上は高さを合わせる。段差では少しずつ昇り降りする
            float dy = Mathf.Clamp((RampZone.Height(transform.position.x, transform.position.z) - transform.position.y) / Mathf.Max(dt, 0.001f), -6f, 6f);
            cc.Move(new Vector3(velocity.x, dy, velocity.y) * dt);
            Vector3 delta = transform.position - before;
            delta.y = 0f;
            moved = delta.magnitude;
        }
        IsMoving = speed > 0.4f;

        // 起伏：当たり判定は平らな面のまま、見た目（Body）だけ高さを合わせる
        if (body != null)
            body.localPosition = new Vector3(0f, Meadow.Height(transform.position.x, transform.position.z), 0f);

        if (anim != null)
            anim.Tick(velocity, moved, dt);
    }
}
