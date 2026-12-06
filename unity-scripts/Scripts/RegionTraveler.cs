using UnityEngine;

// プレイヤーに付けて、出口の Trigger に入ったら地方を切り替える
public class RegionTraveler : MonoBehaviour
{
    void OnTriggerEnter(Collider other)
    {
        var exit = other.GetComponent<RegionExit>();
        if (exit != null) exit.Enter();
    }
}
