using UnityEngine;

[CreateAssetMenu(fileName = "IrisData", menuName = "Scriptable Objects/PlantData/Iris")]
public class IrisData : PlantData
{
    [Tooltip("tiles she walks a second (a proposal of GD - Iris Paladin Prompt)")]
    public float baseMovementSpeed = 1.5f;
    [Tooltip("of her Max Health she regenerates a second, always, e.g. 0.01 = 1%")]
    public float baseRegenPercent = 0.01f;

    [Header("Geyser (her skill until Tommy decides the new one)")]
    public float baseKnockUpHeight;
    public float baseGeyserDamage;
    public float waterweightDuration = 8f;
    public float waterweightArmorShred = 20f;
    public float waterweightFallDamageResistanceShred = 0.15f;

    [Header("Path 2 Scaling")]
    public float path2MaxHealthPerLevel = 20f;

    [Header("Path 3 Scaling")]
    public float path3GeyserDamagePerLevel = 15f;
    public float path3KnockUpPerLevel = 1f;
    public float path3GeyserRadiusPerLevel = 0.15f;
}
