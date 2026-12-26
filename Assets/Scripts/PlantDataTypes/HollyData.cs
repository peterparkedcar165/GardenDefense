using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "HollyData", menuName = "Scriptable Objects/PlantData/Holly")]
public class HollyData : PlantData
{
    [Header("Passive - Snow Ward Shield")]
    public float baseShieldRampPerSecond = 4f;
    public float path2ShieldRampPerLevel = 2f;
    public float baseShieldMax = 40f;
    public float path2ShieldMaxPerLevel = 20f;
    public float shieldTickInterval = 0.5f;
    // how long Snow Ward lingers once a plant stops being refreshed by it (leaves the wind/blizzard)
    public float snowWardLingerDuration = 1f;
    // Path2 max level bonus: Snow Ward also grants this much Damage Resistance (Tommy, 2026-12-26: 10%; it was 15% Magic
    // Resistance)
    public float path2MaxDamageResistance = 0.1f;
    // Magic Power scaling: flat bonus per point of Holly's own Magic Power, same convention as
    // AloeVera's heal scaling (direct coefficient, not a per-100 normalization)
    public float shieldRampMagicPowerScaling = 0.1f;
    public float shieldMaxMagicPowerScaling  = 0.5f;

    [Header("Passive - Cooling")]
    public float baseCoolingPerSecond = 1f;
    public float path2CoolingPerLevel = 0.2f;

    [Header("Skill - Blizzard")]
    public float baseBlizzardDamagePerSecond = 20f;
    public float path3BlizzardDamagePerLevel = 4f;
    public float blizzardDamageMagicPowerScaling = 0.5f;
    public float blizzardTickInterval = 0.5f;
    public float baseBlizzardPowerMultiplier = 1.5f;
    public float path3BlizzardPowerPerLevel = 0.2f;
    public float path3SkillDurationPerLevel = 1f;
    public float path3BlizzardLengthPerLevel = 0.5f;
    public float path3BlizzardWidthPerLevel = 0.1f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 3f;
    [FormerlySerializedAs("path1MagicArmorPerLevel")] public int path1DefensePerLevel = 4;
    public float path1AttackRangePerLevel = 0.2f;
}
