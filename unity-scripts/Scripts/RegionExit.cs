using UnityEngine;

// 地方の端に置く出口（Trigger）。入った先のシーンと出現位置を持つ。
public class RegionExit : MonoBehaviour
{
    [SerializeField] string scene;
    [SerializeField] Vector2 spawn; // 行き先での x, z
    [SerializeField] int row;       // 行き先での向き（スプライトの行：2=東向き、6=西向き）

    public void Enter() => RegionTransition.Go(scene, spawn, row);
}
