using UnityEngine;

[CreateAssetMenu(fileName = "SnailData", menuName = "Scriptable Objects/InsectData/Snail")]
public class SnailData : InsectData
{
    [Header("Snail")]
    // takes 60% off a hit on its own (defense / (150 + defense) = 0.6 at 225)
    public float defenseBonusWhileShielded = 225f;
    public float moveSpeedBonusWhileUnshielded = 0.5f;
}
