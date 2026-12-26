// every stat a skill tree node, a wild mulch roll or a plant's own data can point at. appended
// to, never reordered: assets store these by their number

public enum StatType
{
    AttackDamage,
    AttackSpeed,
    AttackRange,
    FireDamage,
    IceDamage,
    WaterDamage,
    GrassDamage,
    PoisonDamage,
    WindDamage,
    CriticalChance,
    CriticalDamage,
    elementalAffinity,
    PassiveDamage,
    SkillDamage,
    SkillCooldown,
    DoTDamage,
    Piercing,
    ImmobilizeDurationAdder,
    ImmobilizeDurationMultiplier,
    PassiveCooldown,
    PassiveDurationMultiplier,
    SkillDurationAdder,
    SkillDurationMultiplier,
    CoordinatedDamage,
    HealingBonus,
    IlluminationRangeAdder,
    IlluminationRangeMultiplier,
    CounterDamage,
    // the Physical element's damage bonus (Claude's proposal, 2026-12-26), as FireDamage is Fire's
    PhysicalDamage,
    // unused: there is no magic damage any more (Tommy, 2026-12-26). kept in place, with the other Magic ones below, so every
    // member after them keeps its number. Magic Power is not one of them
    MagicDamage,
    PhysicalResistance,
    // unused, see MagicDamage
    MagicResistance,
    MagicPower,
    DebuffGivenDuration,
    BuffGivenDuration,
    BuffReceivedDuration,
    DebuffReceivedDuration,
    MinionDamage,
    FallDamage,
    // Armor until 2026-12-26, with the penetration and the shred: the same place, only the names changed
    Defense,
    // unused, see MagicDamage
    MagicArmor,
    DefensePenetration,
    // unused, see MagicDamage
    MagicPenetration,
    DefenseShred,
    // unused, see MagicDamage
    MagicArmorShred,
    DoTDuration,
    RegenerationDuration,
    ShieldDuration,
    SunGenerationCooldownMultiplier,
    MaxHealth,
    SunYield,
    CurrencyYield,
    // unused: Ground element was removed from the game. kept in place (not deleted) so every
    // member below keeps its serialized ordinal - existing fertilizer assets reference these by
    // that raw int, not by name
    GroundDamage,
    BonusEffectChance,
    MinimumDamage,
    MaximumDamage,
    // unused: the elemental-proc roll this stat fed (elementalEffectRoll in Entity.cs) was
    // replaced by the deterministic Primer combo system. kept in place (not deleted) so
    // HeatResistance/ColdResistance/Respiration below keep their serialized ordinals
    ElementalEffectChance,
    HeatResistance,
    ColdResistance,
    Respiration,
    // flat (non-percentage) versions of AttackDamage/AttackSpeed, added for skill tree nodes that
    // grant a plain "Increase Base X by Y" bonus rather than a percentage multiplier - appended
    // here rather than next to their percentage counterparts to keep every ordinal above stable
    AttackDamageFlat,
    AttackSpeedFlat,
    // virtual per-path level bonuses (skill tree "+1 Effective X Point" nodes) - added to
    // path1LevelAdder/path2LevelAdder/path3LevelAdder rather than the real purchased level, so
    // they boost a plant's OnPathXUpgrade output without costing sun or counting as a real level
    Path1LevelAdder,
    Path2LevelAdder,
    Path3LevelAdder,
    // flat reduction to a plant's placement sun cost, applied at Tile placement time (before the
    // plant even exists) via SkillTreeManager.GetSunCostReduction - never applied through
    // PlantStatApplier since there is no live plant instance yet when it matters
    SunCostReduction,
    // flat (non-percentage) skill cooldown reduction, for skill tree nodes that grant a plain
    // "reduce cooldown by N seconds" bonus rather than a percentage multiplier - feeds
    // Plant.skillCooldownReductionAdder, appended here to keep every ordinal above stable
    SkillCooldownFlat,
    // same idea as SkillCooldownFlat but for passive cooldown (e.g. Sunflower's sun generation
    // timer) - feeds Plant.passiveCooldownAdder
    PassiveCooldownFlat,
    // flat (non-percentage) attack range, same idea as AttackDamageFlat/AttackSpeedFlat above -
    // feeds Plant.attackRangeAdder
    AttackRangeFlat,
    // Waterlily-specific: raises her stacking Slow's cap by a flat amount per rank. plant-specific
    // (cast in PlantStatApplier, same pattern as Piercing/Shooter) since MaxSlowStacks isn't a
    // generic Entity/Plant field
    MaxSlowStacksFlat,
    // PoisonShroom-specific: flat seconds taken off the time between two Neurotoxin ticks per rank (Tommy, 2026-12-26:
    // "Reduce Neurotoxin tick interval by 0.05 per level"; until then it made Neurotoxin last longer. the name changed,
    // its place in the list didn't, so the trees keep it) - plant-specific since it isn't a generic Entity/Plant field
    NeurotoxinTickIntervalFlat,
    // flat projectile speed, same idea as AttackRangeFlat above - feeds Entity.projectileSpeedAdder.
    // added for Rhodiola's reworked attack tree (Shooter-based healer)
    ProjectileSpeedFlat,
    // percentage of TOTAL (fully computed) Attack Damage/Defense, applied last via
    // Entity.attackDamageTotalMultiplier/defenseTotalMultiplier - distinct from the existing
    // AttackDamage/Defense entries above, which only scale the base stat before adders
    AttackDamageTotalMultiplier,
    DefenseTotalMultiplier,
    // feeds Plant.skillChargeRateAdder - a rate multiplier on how fast skillCooldownTimer counts
    // down (1 = normal speed, +0.1 = 10% faster), not a flat/percentage reduction to the cooldown
    // duration itself. League of Legends' Ability Haste is the reference point for this stat
    SkillChargeRate,
    // Snowdrop-specific: flat addition to SnowMarkPercent (the % Max Health portion of his Snow
    // Mark bonus damage), same pattern as MaxSlowStacksFlat/NeurotoxinTickIntervalFlat above - plant-
    // specific since SnowMarkPercent isn't a generic Entity/Plant field
    SnowMarkPercentFlat,
    // Aloe Vera-specific: flat addition to each water droplet's heal (healAmount), same
    // pattern as SnowMarkPercentFlat above - plant-specific since healAmount isn't a generic
    // Entity/Plant field
    HealAmountFlat,
    // loot mulch drop stats on plants (Plant.mulchDropRate, Plant.rareItemDropRate), in percents:
    // MulchDropRate adds to the base drop chance (1 = +1%), RareItemDropRate weighs Rare and Epic
    // more (25 = +25%). MulchDropRate was ItemDropRate, same slot (Tommy, 2026-11-21)
    MulchDropRate,
    RareItemDropRate,
    // Entity.visibilityAdder: the share of an insect's range a plant can be seen in (Tommy,
    // 2026-11-23), e.g. -0.25 = seen 25% less far. appended to keep every ordinal above stable
    Visibility,
    // plant specific Plant Growth stats (Tommy, 2026-12-01, round 1), each feeding one adder on its
    // plant: Waterlily's Soaked duration in seconds, Rhodiola's attack to healing ratio (her drain's
    // share of the damage, 0.1 = 10 points) and her base Golden Sap, and Begonia's Grass Resistance
    // reduction (0.02 = 2 points). appended to keep every ordinal above stable
    SoakDurationFlat,
    DrainHealShareFlat,
    GoldenSapCapFlat,
    GrassResistanceShredFlat,
    // Entity.damageResistanceAdder (Tommy, 2026-12-26): a share less damage from every hit, whatever its element, true damage
    // too, 0.1 = 10% less. appended to keep every ordinal above stable
    DamageResistance
}
