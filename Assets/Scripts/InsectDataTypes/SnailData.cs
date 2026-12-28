using UnityEngine;

[CreateAssetMenu(fileName = "SnailData", menuName = "Scriptable Objects/InsectData/Snail")]
public class SnailData : InsectData
{
    [Header("Snail")]
    // equivalent to 60% Physical Resistance (armor / (150 + armor) = 0.6 at armor = 225,
    // using Entity.ArmorCoefficient = 150)
    public float armorBonusWhileShielded = 225f;
    // a share of its base Movement Speed: its 0.2 goes up to 0.4 without a shield (Tommy, 2026-12-27)
    public float moveSpeedBonusWhileUnshielded = 1f;
}
