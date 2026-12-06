using UnityEngine;

// 歯車などをゆっくり回す（ローカル軸まわり、度/秒）
public class Spin : MonoBehaviour
{
    [SerializeField] Vector3 axis = Vector3.up;
    [SerializeField] float degreesPerSecond = 10f;
    void Update() { transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self); }
}
