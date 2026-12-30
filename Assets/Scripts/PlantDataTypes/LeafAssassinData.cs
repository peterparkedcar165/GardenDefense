using UnityEngine;

[CreateAssetMenu(fileName = "LeafAssassinData", menuName = "Scriptable Objects/PlantData/LeafAssassin")]
public class LeafAssassinData : PlantData
{
    public float baseSkillAttackSpeedBonus;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 5f;
    public float path1AttackSpeedPerLevel = 0.05f;
    // Long Shot, the attack's max level bonus (Tommy, 2026-12-08): more damage a tile the arrow has travelled, up to the cap
    public float longShotPerTile = 0.03f;
    public float longShotCap = 0.6f;

    [Header("Path 2 Scaling")]
    public float baseCritChanceBonus = 0.1f;       // bonus crit chance granted at level 0 before upgrades
    public float path2CritChancePerLevel = 0.05f;  // additional crit chance per passive level
    // Hindering Arrows, the passive's max level bonus (Tommy, 2026-12-08): how long a carrier he made drop its passenger
    // can't pick up another
    public float hinderingArrowsSeconds = 8f;

    [Header("Leaping Arrows (Plant Growth 10.1)")]
    // how far an arrow can seek its next bounce target: a flat 2.5, no Passive scaling (Tommy, 2026-12-08)
    public float baseBounceRadius = 2.5f;
    public float bounceSpeedMultiplier = 0.66f;    // projectile speed from the first bounce onward (% of original)

    [Header("Path 3 Scaling")]
    public float path3AttackSpeedBonusPerLevel = 0.25f;
    public float path3SkillDurationPerLevel = 0.5f;
}
