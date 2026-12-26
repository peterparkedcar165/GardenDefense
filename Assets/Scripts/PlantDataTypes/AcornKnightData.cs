using UnityEngine;
using UnityEngine.Serialization;

[CreateAssetMenu(fileName = "AcornKnightData", menuName = "Scriptable Objects/PlantData/AcornKnight")]
public class AcornKnightData : PlantData
{
    [Header("Semicircle Swing And Bash")]
    // both the sword swing and the shield bash hit any number of insects they geometrically
    // reach - no cap on either - and share this same 10%-per-extra-target falloff, each with its
    // own floor (see AcornKnight.SwingMinDamageMultiplier/BashMinDamageMultiplier)
    public float coneFalloffPerTarget = 0.10f;
    // one attack is two sword strikes that split his Attack Damage between them: the down strike
    // deals this share of it and the up strike the other, so a full set deals 1x Attack Damage
    public float downStrikeDamagePercent = 0.6f;
    public float upStrikeDamagePercent = 0.4f;

    [Header("Guard Stance And Bash")]
    [FormerlySerializedAs("baseDefensiveArmor")] public float baseGuardDefense = 20f;
    [FormerlySerializedAs("path2DefensiveArmorPerLevel")] public float path2GuardDefensePerLevel = 6f;
    public float defensiveAttackSpeedPenalty = 0.75f;
    // each Path2 (passive) level takes this much off the Attack Speed penalty (not the range one)
    public float path2DefensiveAttackSpeedPenaltyReductionPerLevel = 0.03f;
    public float defensiveAttackRangePenalty = 0.25f;
    // grace period after no insect is targeting the Knight, before the guard drops
    public float stanceExitDelay = 1f;
    // how long Shield Bash stuns each insect it hits - Path2 max only (see Level5Section), flat,
    // no per-level scaling, independent of the skill's shield-throw stun
    public float bashStunDuration = 0.15f;
    // Shield Bash's damage is this percent of Defense (for the closest insect hit), separate from
    // the per extra insect falloff (coneFalloffPerTarget) that still applies on top for every insect
    // beyond that one. 50% plus 5% per Path 2 level (Tommy, 2026-11-22; was 10% a level)
    public float baseBashDamagePercent = 0.5f;
    public float path2BashDamagePercentPerLevel = 0.05f;
    // skill tree node 5a (Vengeful Guard): Attack Cooldown refunded per insect hit taken while
    // in Guard Stance
    public float counterStanceCooldownReduction = 0.2f;
    // skill tree node 5b (Elemental Guard, Tommy 2026-12-26): Guard Stance also gives him this much Fire, Water, Grass,
    // Poison, Ice and Wind Resistance, not Physical, and this much more a passive level (bonus levels too): 21% at 5
    public float elementalGuardBase = 0.06f;
    public float elementalGuardPerLevel = 0.03f;
    // skill tree node 10a (Crashing Buckler, Tommy 2026-11-30): when the Buckler meets the ground it
    // strikes again, its throw's damage and Stun, to every insect this far from it (the radius is
    // Claude's, proposal)
    public float bucklerImpactRadius = 1.5f;
    // skill tree node 10b (Ricochet Buckler, Tommy 2026-11-30): after its first insect the Buckler
    // bounces on to this many more, each the nearest one not yet struck within bucklerBounceRange of
    // it (the range is Claude's, proposal)
    public int bucklerBounces = 5;
    public float bucklerBounceRange = 3f;

    [Header("Passive Regen - percent of max health, ticks once per second, no level scaling")]
    public float baseRegenPercentPerSecond = 0.005f;
    public float boostedRegenPercentPerSecond = 0.02f;
    // seconds without taking damage before regen jumps from base to boosted
    public float regenBoostDelay = 6f;

    [Header("Skill: Shield Throw")]
    // flat line skill shot range, independent of melee attackRange
    public float skillThrowRange = 7.5f;
    public float shieldThrowSpeed = 10f;
    public float shieldStunDuration = 1.5f;
    public float baseSkillAttackSpeedBonus = 0.2f;
    public float shieldReequipDelay = 1f;

    [Header("Path 1 Scaling")]
    public float path1AttackDamagePerLevel = 8f;
    public float path1AttackSpeedPerLevel = 0.05f;
    [FormerlySerializedAs("path1ArmorPerLevel")] public int path1DefensePerLevel = 4;

    [Header("Path 3 Scaling")]
    public float path3SkillDurationPerLevel = 2f;
    public float path3HealthPerLevel = 50f;
    public float path3AttackSpeedBonusPerLevel = 0.05f;
    // seconds of shield lifetime granted per 1 point of Magic Power
    public float skillDurationMPMultiplier = 0.10f;
}
