using UnityEngine;

// このシーンの曲名を BgmPlayer に伝える（地方ごとに1つ置く）
public class BgmSelector : MonoBehaviour
{
    [SerializeField] string song = "rg_hajimari";
    void Start() { BgmPlayer.Play(song); }
}
