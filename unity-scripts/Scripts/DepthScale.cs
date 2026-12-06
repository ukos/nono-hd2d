using UnityEngine;

// 奥へ行くほどキャラクターを少し小さくする（遠近感）。プレイヤーの Body に付ける
public class DepthScale : MonoBehaviour
{
    [SerializeField] float startZ = 0.5f;     // ここより奥から小さくなる
    [SerializeField] float perMeter = 0.045f; // 1m 奥へ行くごとに縮む割合
    [SerializeField] float minScale = 0.68f;

    void LateUpdate()
    {
        float z = transform.parent != null ? transform.parent.position.z : transform.position.z;
        transform.localScale = Vector3.one * Mathf.Clamp(1f - (z - startZ) * perMeter, minScale, 1f);
    }
}
