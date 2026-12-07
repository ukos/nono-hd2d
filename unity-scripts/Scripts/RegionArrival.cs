using UnityEngine;

// シーンに1つ置く。切り替えで来たときは、決められた出現位置へプレイヤーを置く（カメラが読む前に済ませる）。
// 地形の種類（雪原か）もここで設定する。
[DefaultExecutionOrder(-200)]
public class RegionArrival : MonoBehaviour
{
    [SerializeField] bool snowTerrain;
    [SerializeField] float relief = 1f;

    void Awake()
    {
        Meadow.Snow = snowTerrain; Meadow.Relief = relief;
        if (!RegionTransition.TakeArrival(out var spawn, out int row)) return;
        var player = FindFirstObjectByType<PlayerController>();
        if (player == null) return;
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.transform.position = new Vector3(spawn.x, 0f, spawn.y);
        cc.enabled = true;
        Physics.SyncTransforms();
        var anim = player.GetComponentInChildren<SpriteFrameAnimator>();
        if (anim != null && row >= 0) anim.Face(row);
    }
}
