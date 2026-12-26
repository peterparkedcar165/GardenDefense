using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "SnowFlyData", menuName = "Scriptable Objects/InsectData/SnowFly")]
public class SnowFlyData : InsectData
{
    [Header("Snow Fly")]
    [FormerlySerializedAs("snowArmorBonus")] public float snowDefenseBonus = 25f;
}
