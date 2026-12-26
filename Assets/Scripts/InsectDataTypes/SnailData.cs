using UnityEngine;

[CreateAssetMenu(fileName = "SnailData", menuName = "Scriptable Objects/InsectData/Snail")]
public class SnailData : InsectData
{
    [Header("Snail")]
    // on top of its base 23 while it has a shield: 57% off a hit (198 / (150 + 198)). 175 is Tommy's (2026-12-26)
    public float defenseBonusWhileShielded = 175f;
    public float moveSpeedBonusWhileUnshielded = 0.5f;
}
