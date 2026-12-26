using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "HelleboreData", menuName = "Scriptable Objects/PlantData/Hellebore")]
public class HelleboreData : PlantData
{
    [Header("Path 1 - Attack")]
    public float path1AttackSpeedPerLevel = 0.05f;
    public float path1MagicPowerPerLevel  = 5f;
    public float path1AttackRangePerLevel = 0.2f;

    [Header("Passive - Self Defense")]
    [FormerlySerializedAs("selfArmorBase")] public int   selfDefenseBase      = 14;
    [FormerlySerializedAs("selfArmorPerLevel")] public int   selfDefensePerLevel  = 5;
    [FormerlySerializedAs("selfArmorMP")] public float selfDefenseMP        = 0.14f;
    public float passiveCDRPerHit   = 0.5f;

    [Header("Path 2 - Passive")]
    public float path2CDRPerLevel       = 0.1f;
    public float path2AuraSharePerLevel = 0.05f;

    [Header("Passive - Aura")]
    public float auraShareBase = 0.5f;

    [Header("Skill - Thorned Guard")]
    public float shieldAmount      = 120f;
    public float shieldMP          = 0.5f;
    public float shieldDuration    = 12f;
    public float reflectPoisonBase = 15f;
    public float reflectPoisonMP   = 0.2f;

    [Header("Path 3 - Skill")]
    public float path3ShieldPerLevel   = 30f;
    public float path3DurationPerLevel = 2f;
    public float path3ReflectPerLevel  = 5f;
}
