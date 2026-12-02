using UnityEngine;

[CreateAssetMenu(fileName = "DandelionData", menuName = "Scriptable Objects/PlantData/Dandelion")]
public class DandelionData : PlantData
{
    public float baseBeamWidth;
    public float baseGustSpeed = 2.5f;

    [Header("Path 1 Scaling")]
    public float path1AttackSpeedPerLevel = 0.05f;
    public float path1AttackRangePerLevel = 0.2f;
    public float path1MagicPowerPerLevel = 5f;

    [Header("Path 2 Scaling - Pollinator's Pulse")]
    public float basePassiveInterval = 16f;
    public float path2IntervalReductionPerLevel = 1f;
    public float basePassiveProcChance = 0.5f;
    public float path2ProcChancePerLevel = 0.05f;
    public float basePassiveTickReduction = 1f;
    public float path2TickReductionPerLevel = 0.25f;

    public float baseWindGustRange = 10f;

    [Header("Path 3 Scaling - Wind Gust / Pollen Haste")]
    public float baseGustDamage = 42f;
    public float path3GustDamagePerLevel = 12f;
    public float path3BeamWidthPerLevel = 0.25f;
    public float path3WindGustRangePerLevel = 0.5f;
    public float basePollenHasteBonus = 0.10f;
    public float path3HasteBonusPerLevel = 0.04f;
    // drives the generic Plant.baseSkillDuration/skillDuration stat (see OnPath3Upgrade) -
    // Pollen Haste's duration reads straight off skillDuration rather than its own field
    public float path3SkillDurationPerLevel = 2f;

    [Header("Pulse Glitter")]
    [Tooltip("wind coloured glints that swirl all over her attack range each time her passive pulses, just for show. empty uses the ground mulches' glint (MulchGlitter)")]
    public Material pulseGlitterMaterial;
    [Tooltip("each glint gets a colour between these two (Wind's #B2EBF2 and a mint white)")]
    public Color pulseGlitterColorA = new Color(0.698f, 0.922f, 0.949f);
    public Color pulseGlitterColorB = new Color(0.92f, 1f, 0.96f);
    [Tooltip("glints a pulse puts on each square unit of her range, so a bigger range isn't thinner")]
    public float pulseGlitterDensity = 1.5f;
    [Tooltip("seconds a glint lasts, min and max")]
    public Vector2 pulseGlitterLifetime = new Vector2(0.8f, 1.4f);
    [Tooltip("world size of a glint, min and max")]
    public Vector2 pulseGlitterSize = new Vector2(0.07f, 0.12f);
    [Tooltip("how fast the glints swirl round her, turns a second (anticlockwise)")]
    public float pulseGlitterSwirl = 0.12f;
    [Tooltip("how fast a glint rises, units per second, min and max")]
    public Vector2 pulseGlitterRiseSpeed = new Vector2(0.1f, 0.3f);
}
