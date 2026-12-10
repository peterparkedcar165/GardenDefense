using UnityEngine;

[CreateAssetMenu(fileName = "AloeVeraData", menuName = "Scriptable Objects/PlantData/AloeVera")]
public class AloeVeraData : PlantData
{
    [Header("Aloe Vera")]
    public float baseHealAmount = 24f;
    public float baseTempReduction = 4.5f;

    [Header("Soothing Rain")]
    public float baseSkillHealPerTick = 10f;
    public float baseSkillHealInterval = 1f;
    public float baseSkillTempReduction = 2f;

    // how long the water droplet hovers/bobs at the peak of its arc above the target before
    // falling - scaled down by Attack Speed at runtime (see AloeVera.Fire), and reduced to 0
    // outright by the Flash Drop skill tree node
    [Header("Attack Arc")]
    public float baseLobTime = 0.4f;

    // Max Health scaling: flat % of her own current Max Health added on top of each output's
    // other sources (Magic Power included) - same direct-coefficient convention as her existing
    // Magic Power bonuses, just independently tunable per output here
    [Header("Max Health Scaling")]
    public float healMaxHealthScaling      = 0.05f;
    public float attackMaxHealthScaling    = 0.05f;
    public float skillHealMaxHealthScaling = 0.05f;

    [Header("Path 1 Scaling")]
    public float path1AttackSpeedPerLevel = 0.02f;
    public float path1AttackRangePerLevel = 0.2f;
    // Attack path also grants flat Max Health per level
    public float path1MaxHealthPerLevel = 20f;

    [Header("Path 2 Scaling")]
    public float path2HealPerLevel = 8f;
    public float path2TempReductionPerLevel = 0.5f;

    [Header("Path 3 Scaling")]
    public float path3SkillHealPerLevel = 2f;
    public float path3SkillDurationPerLevel = 1f;
    public float path3RadiusPerLevel = 0.3f;

    [Header("Splash (Tommy, 2026-12-10)")]
    [Tooltip("the droplets' material (Material/AloeSplash); none: no splash")]
    public Material splashMaterial;
    [Tooltip("droplets thrown out, plus this many more for every tile of the burst's radius")]
    public int splashDroplets = 10;
    public int splashDropletsPerRadius = 6;
    [Tooltip("their colours, picked between these two")]
    public Color splashColorA = new Color32(0xB3, 0xEC, 0xFF, 0xF2);
    public Color splashColorB = new Color32(0x4F, 0xC3, 0xF7, 0xF2);
    [Tooltip("seconds a droplet lives")]
    public Vector2 splashLifetime = new Vector2(0.3f, 0.55f);
    [Tooltip("its size in world units (64 px a unit)")]
    public Vector2 splashSize = new Vector2(0.07f, 0.12f);
    [Tooltip("how far out it flies, times the burst's radius, over its life")]
    public Vector2 splashReach = new Vector2(0.45f, 0.9f);
    [Tooltip("how fast it is thrown up before it falls back")]
    public Vector2 splashLift = new Vector2(0.9f, 1.8f);
}
