using UnityEngine;

// 氷のゴーレムの動き（骨はなく、足・腕の付け根を振る）。歩く速さに合わせて足と腕を交互に振り、止まっているときはゆっくり揺れる。
public class IceGolemAnim : MonoBehaviour
{
    public Transform body, legL, legR, armL, armR;
    Vector3 last; float phase, speed;

    void Start() { last = transform.position; }
    void Update()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float v = (transform.position - last).magnitude / dt; last = transform.position;
        speed = Mathf.Lerp(speed, Mathf.Clamp01(v / Mathf.Max(0.001f, 1.6f * transform.lossyScale.y * 0.5f)), 1f - Mathf.Exp(-5f * dt));
        phase += dt * (1.2f + speed * 3.0f);
        float sw = Mathf.Sin(phase) * 24f * speed, br = Mathf.Sin(phase * 0.6f);
        if (legL) legL.localRotation = Quaternion.Euler(sw, 0, 0);
        if (legR) legR.localRotation = Quaternion.Euler(-sw, 0, 0);
        if (armL) armL.localRotation = Quaternion.Euler(-sw * 0.9f + br * 3f, 0, -4f - br * 2f);
        if (armR) armR.localRotation = Quaternion.Euler(sw * 0.9f - br * 3f, 0, 4f + br * 2f);
        if (body)
        {
            body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(phase)) * 0.12f * speed + br * 0.03f, 0);
            body.localRotation = Quaternion.Euler(0, Mathf.Sin(phase) * 3.5f * speed, br * 1.2f);
        }
    }
}
