using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public enum DamageType
{
    Physical,
    Magic,
    True,
    Environmental
}

public enum DamageTag
{
    Projectile,
    SingleTarget,
    // MultiTarget,
    AoE,
    DoT,
    Melee,
    Attack,
    // damage by an insect that fights for a plant: its summon, or one under the Poison Shroom's Mind Control. the plant is the
    // source, and its Minion Damage raises it. a Mind Controlled insect's attack is Skill Damage too, and the insect's attack,
    // not the plant's (Entity.Damage's striker)
    MinionDamage,
    PassiveDamage,
    SkillDamage,
    ElementalDebuff,
    Coordinated,
    Counter,
    Weather,
    BypassShield,
    Germinate,
    Brittle,
    SpecialCanCrit,
    CanHitBurrowed,
    // generic on-hit bonus damage (e.g. Bird of Paradise's per-stack bonus and its missing-health
    // finisher) - deliberately excludes Attack so it doesn't re-trigger Entity.HandleOnHitEffects
    OnHit,
    // suppresses just the hitSound played below (nothing else) - combine with Attack for a hit
    // that should still miss-roll/trigger OnHit/etc normally but not add to the sound stack (e.g.
    // Calendula capping how many of one AoE sweep's hits actually play the sound)
    SilentHit,
    // this specific hit can never apply an elemental Primer, regardless of its ElementalType or
    // internal cooldown state (e.g. Floral Glow's coordinated hit, unless Igniting Glow is unlocked)
    NoPrimer,
    // damage a saguaro took for the plant next to him (Saguaro.TryTakeFor): already rolled and mitigated by that plant,
    // so it isn't rolled again and can't be passed on a second time
    Redirected,
    // a beam's hit (the Snowdrop's Ice Beam): with Attack and SingleTarget it counts like a single target projectile's
    // for Floral Glow and Ablaze (Tommy, 2026-12-06: the Ice Beam is an attack)
    Beam
    // IgnoresPhysicalResistance,
    // IgnoresMagicResistance,
    // IgnoresIceResistance,
    // IgnoresGrassResistance,
    // IgnoresFireResistance,
    // IgnoresWaterResistance,
    // IgnoresWindResistance
}

public enum ElementalType
{
    Fire, Water, Grass, Poison, Ice, Wind, Neutral
}

public struct EntityEventData
{
    public Entity target;
    public Entity source;
    public Vector3 position;
    public float damage;
    public float amount;
    public DamageType damageType;
    public ElementalType elementalType;
    public DamageTag[] tags;
    // overrides source.onHitEffectiveness for this specific event (e.g. a weaker proc from splash/AoE damage)
    public float? effectivenessOverride;
    // OnHeal-only counterpart to tags above (DamageTag doesn't apply to heals) - set by
    // Entity.Heal()'s own tags parameter, see StatusEffect.HealTarget for how an effect gets
    // HealTag.Regeneration attached automatically
    public HealTag[] healTags;
    // the hit or heal was a critical one (Damage and Heal set it; mulch tooltips count crits)
    public bool isCrit;
    // the insect whose own attack the hit was, when source only has the credit for it (Entity.Damage's striker)
    public Insect striker;
}

public abstract class Entity : MonoBehaviour
{
    private SpriteRenderer _flashRenderer;
    private Material _originalMaterial;
    private Material _flashMaterial;
    // worn instead of its own one while something tints it (SetSpriteTint)
    private Material _tintMaterial;
    // its sprite's own material, not the hit flash's nor a tint (a sprite stuck on it, Germinate's bulb, is lit as it is)
    public Material NormalSpriteMaterial => _originalMaterial;
    // the tint it wears right now, null for none (its reflection in the water wears it too)
    public Material SpriteTint => _tintMaterial;
    // the colour a hit gives it right now, its alpha how much of it (HitFlash), for a copy that stands in for it (BodySpot)
    public Color HitColor
    {
        get
        {
            if (_flashCoroutine == null || _flashMaterial == null) return Color.clear;
            Color colour = _flashMaterial.GetColor(FlashColorId);
            colour.a = _flashMaterial.GetFloat(FlashAmountId);
            return colour;
        }
    }
    private static readonly int FlashColorId = Shader.PropertyToID("_FlashColor"), FlashAmountId = Shader.PropertyToID("_FlashAmount");
    private Coroutine _flashCoroutine;

    [Header("Base Stats")]
    public float baseMaxHealth, baseAttackDamage, baseMagicPower, baseAttackSpeed, baseAttackRange, baseHealingBonus, baseHealingReceived;
    public int baseArmor, baseMagicArmor;
    public int baseArmorPenFlat, baseMagicPenFlat;
    public float baseArmorPenPercent, baseMagicPenPercent;
    public float baseFireResistance, baseWaterResistance, baseGrassResistance, baseWindResistance, basePoisonResistance, baseIceResistance;
    public float basePhysicalDamage, baseMagicDamage, baseFallDamage;
    // disabled: had zero effect on proc frequency since the Primer swap (Primers proc
    // deterministically on cooldown, not this roll) and no writer/reader anywhere touches it now
    // public float baseElementalEffectChance;
    // disabled: every chance-based proc that used to read this (Sunflower/Iris/Dandelion sun
    // and skill timers, Waterlily's slow, Stargazer's flammable) was converted to a deterministic
    // equivalent, so this has no reader left - kept out, not deleted, so the BonusEffectChance
    // ordinal in StatType and any already-serialized fertilizer roll stay valid
    // public float baseBonusEffectChance;
    public float baseFireDamage, baseWaterDamage, baseGrassDamage, baseWindDamage, basePoisonDamage, baseIceDamage;
    public float baseCriticalChance, baseCriticalDamage;

    // Plant Growth's nodes raise a plant's base stats (Tommy, 2026-12-24: "all these plant growth nodes do increase BASE stats"):
    // the base it sets itself (its data and its paths, set again whenever a path changes) times 1 + the percent, plus the flat
    // amount, is its grown base, the base every bonus and multiplier works from. SkillTreeManager.ApplyTo fills these (through
    // PlantStatApplier.ApplyGrowth); mulches, fertilizers, pots and buffs still add on top as before. an insect leaves them at 0
    [System.NonSerialized] public float growthMaxHealthPercent, growthAttackDamagePercent, growthAttackSpeedPercent, growthAttackRangePercent;
    [System.NonSerialized] public float growthAttackDamageFlat, growthAttackSpeedFlat, growthAttackRangeFlat, growthMagicPowerFlat;
    [System.NonSerialized] public float growthArmorFlat, growthMagicArmorFlat, growthCriticalChanceFlat, growthCriticalDamageFlat;
    public float GrownMaxHealth => baseMaxHealth * (1f + growthMaxHealthPercent);
    public float GrownAttackDamage => baseAttackDamage * (1f + growthAttackDamagePercent) + growthAttackDamageFlat;
    public float GrownAttackSpeed => baseAttackSpeed * (1f + growthAttackSpeedPercent) + growthAttackSpeedFlat;
    public float GrownAttackRange => baseAttackRange * (1f + growthAttackRangePercent) + growthAttackRangeFlat;
    public float GrownMagicPower => baseMagicPower + growthMagicPowerFlat;
    public float GrownArmor => baseArmor + growthArmorFlat;
    public float GrownMagicArmor => baseMagicArmor + growthMagicArmorFlat;
    public float GrownCriticalChance => baseCriticalChance + growthCriticalChanceFlat;
    public float GrownCriticalDamage => baseCriticalDamage + growthCriticalDamageFlat;
    // hidden from the stat panel on purpose (see StatsPanelTooltip, which lists stats by hand) -
    // stack additively with criticalChance itself rather than getting their own multiplier
    // pipeline, since nothing needs one yet (the Critical Rejuvenation and Critical Rot mulches)
    public float baseCriticalHealChance, baseCriticalDotChance, baseCriticalReactionChance;
    public float baseMinimumDamage = 0.8f, baseMaximumDamage = 1.2f;
    public float baseDotResistance, baseDotDamage, baseFallDamageResistance;
    public float baseelementalAffinity;
    public float basePassiveDamage, baseSkillDamage, baseCoordinatedDamage;
    public float baseSkillDuration;
    public float baseTenacity;
    public float baseLightEmissionRange;
    public float baseLifesteal;
    public float baseCounterDamage;
    public float baseDebuffGivenDuration, baseBuffGivenDuration, baseBuffReceivedDuration, baseDebuffReceivedDuration;
    public float baseDotDuration, baseRegenerationDuration, baseShieldDuration, baseSunGenerationCooldown;
    public float baseEvasion, baseAccuracy;
    // Visibility (Tommy, 2026-11-23): the share of the other side's range this can be seen in, 1 = 100%.
    // a plant at 50% is only seen by an insect with a 6 targeting range within 3, and the same for an
    // insect seen by a plant. 0 = never seen. see SeenDistance
    public float baseVisibility = 1f;
    public float baseBonusCritChanceReceived, baseBonusCritDamageReceived, baseProjectileSpeed;
    public float baseOnHitEffectiveness = 1f;

    public static event System.Action<EntityEventData> OnHit;
    public static event System.Action<EntityEventData> OnEntityHit;
    public static event System.Action<StatusEffect> OnEffectApplied;
    public static event System.Action<Entity, Entity> OnCriticalHit;
    public static event System.Action<EntityEventData> OnEntityKilled;
    public static event System.Action<EntityEventData> OnEntityDied;
    public static event System.Action<EntityEventData> OnHeal;
    public static event System.Action<EntityEventData> OnShieldAcquire;
    public static event System.Action<EntityEventData> OnShieldExpire;

    protected static void RaiseEntityDied(EntityEventData data) => OnEntityDied?.Invoke(data);

    // single centralized dispatcher for all on-hit effects, rather than each effect
    // subscribing to OnHit individually. add a new on-hit effect here as its own check
    static Entity()
    {
        OnHit += HandleOnHitEffects;
    }

    private static void HandleOnHitEffects(EntityEventData data)
    {
        if (data.source == null || data.target is not Insect insect) return;

        // Waterlily: her bubble splashes the insects around the one it hit. checked before the
        // alive check below, so a bubble that kills its target still splashes. a miss never gets
        // here, so a missed bubble doesn't splash
        if (data.source is Waterlily waterlily && HasTag(data.tags, DamageTag.Projectile))
            waterlily.Splash(insect, data.position, insect.Lift);

        // Rhodiola: her attack's drained life comes out of the insect as its on hit effect (Tommy, 2026-11-27).
        // before the alive check too, so a hit that kills still drains
        if (data.source is Rhodiola rhodiola)
            rhodiola.OnAttackHit(insect, data.damage);

        if (!insect.IsAlive) return;

        // fast-attacking sources (Snowdrop, Stargazer) deal reduced on-hit effect damage per hit,
        // so their overall on-hit output doesn't scale with attack speed the way base damage does
        float effectiveness = data.effectivenessOverride ?? data.source.onHitEffectiveness;

        // Poison Shroom: his attack landed (a miss never gets here), Neurotoxin and the afterimage. not his Neurotoxin's own
        // ticks, nor the attacks of an insect under his Mind Control: those are the insect's, OnHit isn't raised for them
        if (data.source is PoisonShroom shroom && !IsAttackTick(data.tags))
            shroom.OnMindHit(insect);

        // Bird of Paradise: Talon Focus stack gain plus its per-stack on-hit bonus damage (and,
        // at Path1 max with full stacks, the percent-current-health finisher). not gated to any
        // particular attack tag combination, unlike Floral Glow/Ablaze below
        if (data.source is BirdOfParadise bird)
            bird.OnAttackHit(insect, effectiveness);

        // Floral Glow and Ablaze proc off single-target attacks (but not, say, a passive aura
        // tick or an AoE sweep) - requires Attack (already guaranteed by the OnHit gate above,
        // checked again here for clarity), plus either a melee hit, or a single-target
        // projectile or beam hit (SingleTarget alone doesn't qualify a non-projectile, non-melee hit;
        // the Snowdrop's Ice Beam is a Beam since 2026-12-06, Tommy).
        // Tansy's own Floral Glow (the orbiting-projectile version) doesn't proc through here -
        // it deals its damage directly off the projectile instead
        if (data.tags == null || !System.Array.Exists(data.tags, t => t == DamageTag.Attack)) return;
        bool isMelee = System.Array.Exists(data.tags, t => t == DamageTag.Melee);
        bool isSingleTargetProjectile = System.Array.Exists(data.tags, t => t == DamageTag.Projectile || t == DamageTag.Beam)
            && System.Array.Exists(data.tags, t => t == DamageTag.SingleTarget);
        // the Poison Shroom's attack, a hit in the mind with no projectile, is one too (Tommy, 2026-12-25), and so is a
        // damage over time tick that counts as an attack (his Neurotoxin at max Attack level)
        bool isMindHit = data.source is PoisonShroom && HasTag(data.tags, DamageTag.SingleTarget);
        if (!isMelee && !isSingleTargetProjectile && !isMindHit && !IsAttackTick(data.tags)) return;

        CarriedOnHits(data.source, insect, effectiveness);
    }

    // the on hit effects any plant's attacks can carry, from what it was given: Floral Glow and Ablaze. an insect under the
    // Poison Shroom's Mind Control brings his along at his skill's max level (MindControlledEffect)
    public static void CarriedOnHits(Entity plant, Insect insect, float effectiveness)
    {
        FloralGlowEffect floralGlow = plant.GetEffect<FloralGlowEffect>();
        if (floralGlow != null)
            floralGlow.Trigger(insect, effectiveness);

        AblazeEffect ablaze = plant.GetEffect<AblazeEffect>();
        if (ablaze != null)
            ablaze.Trigger(insect, effectiveness);
    }

    [Header("Stats")]
    public float maxHealth, health, attackDamage, magicPower, attackSpeed, attackCooldown, attackCooldownTimer, attackRange, healingBonus, healingReceived;
    public float MissingHealth => maxHealth - health;
    public float physicalResistance, magicResistance;
    // magicResistance has no base/multiplier of its own (it's purely derived from magicArmor
    // below) - this is the one knob a status effect can use to grant flat bonus Magic Resistance
    // without touching Magic Armor itself
    public float magicResistanceAdder;
    // armor value that yields exactly 50% damage reduction (resistance = armor / (ArmorCoefficient + armor))
    // shared by both physical and magic mitigation, was 100
    protected const float ArmorCoefficient = 150f;

    public int armor, magicArmor;
    public float armorPenFlat, magicPenFlat, armorPenPercent, magicPenPercent;
    public float fireResistance, waterResistance, grassResistance, windResistance, poisonResistance, iceResistance;
    public float physicalDamage, magicDamage, fallDamage;
    // public float elementalEffectChance; (disabled, see baseElementalEffectChance)
    // public float bonusEffectChance; (disabled, see baseBonusEffectChance)
    public float fireDamage, waterDamage, grassDamage, windDamage, poisonDamage, iceDamage;
    public float criticalChance, criticalDamage;
    public float criticalHealChance, criticalDotChance, criticalReactionChance;
    public float minimumDamage, maximumDamage;
    public float dotResistance, dotDamage, fallDamageResistance;
    public float elementalAffinity;
    public float passiveDamage, skillDamage, coordinatedDamage;
    public float skillDuration;
    public float lightEmissionRange;
    public float lifesteal;
    public float counterDamage;
    public float tenacity;
    public float debuffGivenDuration, buffGivenDuration, buffReceivedDuration, debuffReceivedDuration;
    // extra damage this entity takes from every source, e.g. 0.08 = +8%. never recomputed by
    // UpdateStats, effects add it in OnApply and take the same amount back in OnExpire (Bubble Prison)
    public float damageTakenBonus;

    // the increased damage taken from being trapped in water (bubble prison). if more than one
    // source ever gives it, an entity only gets the strongest one, never the sum. each source sets
    // its own entry under its own key and clears it when it ends; damageTakenBonus carries
    // whichever entry is largest
    private readonly Dictionary<object, float> waterVulnerability = new Dictionary<object, float>();
    private float appliedWaterVulnerability;

    public void SetWaterVulnerability(object key, float bonus)
    {
        if (key == null) return;
        waterVulnerability[key] = bonus;
        RefreshWaterVulnerability();
    }

    public void ClearWaterVulnerability(object key)
    {
        if (key != null && waterVulnerability.Remove(key)) RefreshWaterVulnerability();
    }

    private void RefreshWaterVulnerability()
    {
        float strongest = 0f;
        foreach (float bonus in waterVulnerability.Values)
            strongest = Mathf.Max(strongest, bonus);
        damageTakenBonus += strongest - appliedWaterVulnerability;
        appliedWaterVulnerability = strongest;
    }
    public float dotDuration, regenerationDuration, shieldDuration, sunGenerationCooldown;
    public float burnDurationBonus;   // multiplies the duration of Burns this entity causes (e.g. Stargazer)
    public float baseMinionDamage;    // the plant's inherent minion damage bonus
    public float minionDamage;        // multiplier on the damage this plant's minions deal (DamageTag.MinionDamage)
    public float shieldBonusDamage, shieldToughness;
    public float startingShield;
    public bool debuffsFrozen;
    public bool bypassShields;

    private int _healCanCritSources;
    public bool HealCanCrit => _healCanCritSources > 0;
    public void AddHealCanCrit()    => _healCanCritSources++;
    public void RemoveHealCanCrit() => _healCanCritSources = Mathf.Max(0, _healCanCritSources - 1);

    private int _dotCanCritSources;
    public bool DotCanCrit => _dotCanCritSources > 0;
    public void AddDotCanCrit()    => _dotCanCritSources++;
    public void RemoveDotCanCrit() => _dotCanCritSources = Mathf.Max(0, _dotCanCritSources - 1);

    private int _elementalReactionCanCritSources;
    public bool ElementalReactionCanCrit => _elementalReactionCanCritSources > 0;
    public void AddElementalReactionCanCrit()    => _elementalReactionCanCritSources++;
    public void RemoveElementalReactionCanCrit() => _elementalReactionCanCritSources = Mathf.Max(0, _elementalReactionCanCritSources - 1);
    public float evasion, accuracy;
    public float visibility = 1f;
    public float bonusCritChanceReceived, bonusCritDamageReceived, projectileSpeed;
    public float onHitEffectiveness;

    [Header("Stat Adders")]
    public float maxHealthAdder, attackDamageAdder, magicPowerAdder, attackSpeedAdder, attackRangeAdder, healingBonusAdder, healingReceivedAdder;
    public float armorAdder, magicArmorAdder;
    public float armorPenFlatAdder, magicPenFlatAdder, armorPenPercentAdder, magicPenPercentAdder;
    public float fireResistanceAdder, waterResistanceAdder, grassResistanceAdder, windResistanceAdder, poisonResistanceAdder, iceResistanceAdder;
    public float physicalDamageAdder, magicDamageAdder, fallDamageAdder;
    // public float elementalEffectChanceAdder; (disabled, see baseElementalEffectChance)
    // public float bonusEffectChanceAdder; (disabled, see baseBonusEffectChance)
    public float fireDamageAdder, waterDamageAdder, grassDamageAdder, windDamageAdder, poisonDamageAdder, iceDamageAdder;
    public float criticalChanceAdder, criticalDamageAdder;
    public float criticalHealChanceAdder, criticalDotChanceAdder, criticalReactionChanceAdder;
    public float minimumDamageAdder, maximumDamageAdder;
    public float dotResistanceAdder, dotDamageAdder, fallDamageResistanceAdder;
    public float elementalAffinityAdder;
    // flat seconds knocked off a GerminateEffect's duration when this entity is its source (see
    // GerminateEffect's constructor) - Begonia's Blessing is the only current contributor
    public float germinateDetonationSpeedup;
    public float passiveDamageAdder, skillDamageAdder, coordinatedDamageAdder;
    public float skillDurationAdder;
    public float tenacityAdder, immobilizeDurationAdder;
    public float shieldBonusDamageAdder, shieldToughnessAdder;
    public float lightEmissionRangeAdder;
    public float lifestealAdder;
    public float minionDamageAdder;
    public float counterDamageAdder;
    public float debuffGivenDurationAdder, buffGivenDurationAdder, buffReceivedDurationAdder, debuffReceivedDurationAdder;
    public float dotDurationAdder, regenerationDurationAdder, shieldDurationAdder, sunGenerationCooldownMultiplier;
    public float evasionAdder, accuracyAdder;
    public float visibilityAdder;
    public float bonusCritChanceReceivedAdder, bonusCritDamageReceivedAdder, projectileSpeedAdder;
    public float sunYieldAdder, currencyYieldAdder;
    public float onHitEffectivenessAdder;

    [Header("Stat Multipliers")]
    public float maxHealthMultiplier, attackDamageMultiplier, magicPowerMultiplier, attackSpeedMultiplier, attackRangeMultiplier, healingBonusMultiplier, healingReceivedMultiplier;
    public float armorMultiplier, magicArmorMultiplier;
    public float armorPenFlatMultiplier, magicPenFlatMultiplier, armorPenPercentMultiplier, magicPenPercentMultiplier;
    public float fireResistanceMultiplier, waterResistanceMultiplier, grassResistanceMultiplier, windResistanceMultiplier, poisonResistanceMultiplier, iceResistanceMultiplier;
    public float physicalDamageMultiplier, magicDamageMultiplier;
    // public float elementalEffectChanceMultiplier; (disabled, see baseElementalEffectChance)
    // public float bonusEffectChanceMultiplier; (disabled, see baseBonusEffectChance)
    public float fireDamageMultiplier, waterDamageMultiplier, grassDamageMultiplier, windDamageMultiplier, poisonDamageMultiplier, iceDamageMultiplier;
    public float criticalChanceMultiplier, criticalDamageMultiplier;
    public float dotResistanceMultiplier, dotDamageMultiplier;
    public float elementalAffinityMultiplier;
    public float passiveDamageMultiplier, coordinatedDamageMultiplier;
    public float skillDurationMultiplier;
    public float tenacityMultiplier, immobilizeDurationMultiplier;
    public float lightEmissionRangeMultiplier;
    public float lifestealMultiplier;
    public float counterDamageMultiplier;
    public float debuffGivenDurationMultiplier, buffGivenDurationMultiplier, buffReceivedDurationMultiplier, debuffReceivedDurationMultiplier;
    public float evasionMultiplier, accuracyMultiplier;
    public float visibilityMultiplier;
    public float bonusCritChanceReceivedMultiplier, projectileSpeedMultiplier;
    public float sunYieldMultiplier, currencyYieldMultiplier;
    public float maxHealthTotalMultiplier = 1f, attackDamageTotalMultiplier = 1f, magicPowerTotalMultiplier = 1f;
    public float attackSpeedTotalMultiplier = 1f, attackRangeTotalMultiplier = 1f;
    public float criticalChanceTotalMultiplier = 1f, criticalDamageTotalMultiplier = 1f;
    public float armorTotalMultiplier = 1f, magicArmorTotalMultiplier = 1f;
    public float armorPenFlatTotalMultiplier = 1f, magicPenFlatTotalMultiplier = 1f;

    [Header("Internal Cooldowns")]
    // how long each per-element Primer timer takes to clear before that element can primer the
    // same target again - derived like every other stat below (base + adder + base*multiplier),
    // so something (e.g. Begonia) can shorten it instead of only ever bypassing it outright
    public float baseInternalCooldown = 10f;
    public float internalCooldownAdder;
    public float internalCooldownMultiplier;
    public float internalCooldown, fireInternalCooldown, waterInternalCooldown, grassInternalCooldown, iceInternalCooldown, poisonInternalCooldown, windInternalCooldown, freezeInternalCooldown, germinateInternalCooldown;
    // per-element adjustments on top of the shared internalCooldown above - e.g. a debuff that
    // shortens only Water's cooldown on THIS entity, without touching Fire/Grass/etc, or
    // anything else that only ever wants to affect one specific element's primer timer
    public float fireInternalCooldownAdder, waterInternalCooldownAdder, grassInternalCooldownAdder,
                 iceInternalCooldownAdder, poisonInternalCooldownAdder, windInternalCooldownAdder;
    public float fireInternalCooldownMultiplier, waterInternalCooldownMultiplier, grassInternalCooldownMultiplier,
                 iceInternalCooldownMultiplier, poisonInternalCooldownMultiplier, windInternalCooldownMultiplier;
    // how long a lone Primer (e.g. Fire with no partner yet) sits on a target waiting for a second
    // element to land and react with it, before expiring on its own with no effect
    public float elementalDebuffDuration = 6f;

    [Header("Debug")]
    public float timeAlive, totalDamageDealt;

    // true for a melee attacker (currently Bird of Paradise and Acorn Knight) - caps attackRange
    // at baseAttackRange in UpdateStats() below, since reaching farther than your own base melee
    // range from a fertilizer/skill node/aura doesn't make sense the way it does for a shooter
    public virtual bool IsMeleeAttacker => false;

    // how far away this entity looks to the other side choosing a target: the real distance divided
    // by its visibility, so it is only seen within that share of the chooser's range (exactly the real
    // distance at 100%). only an insect picking a plant and a plant picking an insect use it (Tommy,
    // 2026-11-23): healers picking an ally, and insects picking insects, use the real distance, and so
    // do area effects that hit everything in a radius and the reach of an attack on a chosen target
    public float SeenDistance(float realDistance) =>
        visibility > 0f ? realDistance / visibility : float.PositiveInfinity;

    // a plant or an insect still there and alive: Plant and Insect each have their own IsAlive, Entity has none (an
    // insect's shot whose target is a plant or the acorn knight's buckler asks this)
    public static bool IsLiving(Entity entity) => entity != null && entity is IAttackable attackable && attackable.IsAlive;

    public virtual void UpdateStats()
    {
        // every base here is the grown base (Plant Growth's nodes in it, see the growth fields)
        float hp = GrownMaxHealth, ad = GrownAttackDamage, mp = GrownMagicPower, aspd = GrownAttackSpeed, range = GrownAttackRange;
        maxHealth = (hp + maxHealthAdder + (hp * maxHealthMultiplier)) * maxHealthTotalMultiplier;
        attackDamage = Mathf.Max(0f, (ad + attackDamageAdder + (ad * attackDamageMultiplier)) * attackDamageTotalMultiplier);
        magicPower = (mp + magicPowerAdder + (mp * magicPowerMultiplier)) * magicPowerTotalMultiplier;
        attackSpeed = (aspd + attackSpeedAdder + (aspd * attackSpeedMultiplier)) * attackSpeedTotalMultiplier;
        attackRange = (range + attackRangeAdder + (range * attackRangeMultiplier)) * attackRangeTotalMultiplier;
        // melee attackers don't reach any farther than their own base range, no matter how much
        // bonus range they pick up (fertilizers, skill nodes, auras) - attackRangeTotalMultiplier
        // still applies below baseAttackRange though, so a plant's own range PENALTY (e.g. Acorn
        // Knight's Guard Stance) still works normally, only increases past base get clamped off. the plant's own base, without
        // Plant Growth's range: a melee plant's range bonuses do nothing (PlantData.attackStyle)
        if (IsMeleeAttacker)
            attackRange = Mathf.Min(attackRange, baseAttackRange);
        healingBonus = baseHealingBonus + healingBonusAdder + (baseHealingBonus * healingBonusMultiplier);
        healingReceived = baseHealingReceived + healingReceivedAdder + (baseHealingReceived * healingReceivedMultiplier);
        fireResistance = baseFireResistance + fireResistanceAdder + (baseFireResistance * fireResistanceMultiplier);
        waterResistance = baseWaterResistance + waterResistanceAdder + (baseWaterResistance * waterResistanceMultiplier);
        grassResistance = baseGrassResistance + grassResistanceAdder + (baseGrassResistance * grassResistanceMultiplier);
        windResistance = baseWindResistance + windResistanceAdder + (baseWindResistance * windResistanceMultiplier);
        poisonResistance = basePoisonResistance + poisonResistanceAdder + (basePoisonResistance * poisonResistanceMultiplier);
        iceResistance = baseIceResistance + iceResistanceAdder + (baseIceResistance * iceResistanceMultiplier);
        physicalDamage = basePhysicalDamage + physicalDamageAdder + (basePhysicalDamage * physicalDamageMultiplier);
        magicDamage = baseMagicDamage + magicDamageAdder + (baseMagicDamage * magicDamageMultiplier);
        fallDamage = baseFallDamage + fallDamageAdder;
        fireDamage = baseFireDamage + fireDamageAdder + (baseFireDamage * fireDamageMultiplier);
        waterDamage = baseWaterDamage + waterDamageAdder + (baseWaterDamage * waterDamageMultiplier);
        grassDamage = baseGrassDamage + grassDamageAdder + (baseGrassDamage * grassDamageMultiplier);
        windDamage = baseWindDamage + windDamageAdder + (baseWindDamage * windDamageMultiplier);
        poisonDamage = basePoisonDamage + poisonDamageAdder + (basePoisonDamage * poisonDamageMultiplier);
        iceDamage = baseIceDamage + iceDamageAdder + (baseIceDamage * iceDamageMultiplier);
        minimumDamage = baseMinimumDamage + minimumDamageAdder;
        maximumDamage = baseMaximumDamage + maximumDamageAdder;
        float cc = GrownCriticalChance, cd = GrownCriticalDamage;
        criticalChance = (cc + criticalChanceAdder + (cc * criticalChanceMultiplier)) * criticalChanceTotalMultiplier;
        criticalDamage = (cd + criticalDamageAdder + (cd * criticalDamageMultiplier)) * criticalDamageTotalMultiplier;
        criticalHealChance = baseCriticalHealChance + criticalHealChanceAdder;
        criticalDotChance = baseCriticalDotChance + criticalDotChanceAdder;
        criticalReactionChance = baseCriticalReactionChance + criticalReactionChanceAdder;
        bonusCritChanceReceived = baseBonusCritChanceReceived + bonusCritChanceReceivedAdder + (baseBonusCritChanceReceived * bonusCritChanceReceivedMultiplier);
        bonusCritDamageReceived = baseBonusCritDamageReceived + bonusCritDamageReceivedAdder;
        projectileSpeed = baseProjectileSpeed + projectileSpeedAdder + (baseProjectileSpeed * projectileSpeedMultiplier);
        onHitEffectiveness = Mathf.Max(0f, baseOnHitEffectiveness + onHitEffectivenessAdder);
        dotResistance = baseDotResistance + dotResistanceAdder + (baseDotResistance * dotResistanceMultiplier);
        fallDamageResistance = baseFallDamageResistance + fallDamageResistanceAdder;
        dotDamage = baseDotDamage + dotDamageAdder + (baseDotDamage * dotDamageMultiplier);
        elementalAffinity = baseelementalAffinity + elementalAffinityAdder + (baseelementalAffinity * elementalAffinityMultiplier);
        passiveDamage = basePassiveDamage + passiveDamageAdder + (basePassiveDamage * passiveDamageMultiplier);
        skillDamage = baseSkillDamage + skillDamageAdder;
        coordinatedDamage = baseCoordinatedDamage + coordinatedDamageAdder + (baseCoordinatedDamage * coordinatedDamageMultiplier);
        skillDuration = baseSkillDuration + skillDurationAdder + (baseSkillDuration * skillDurationMultiplier);
        tenacity = baseTenacity + tenacityAdder + (baseTenacity * tenacityMultiplier);
        shieldBonusDamage = shieldBonusDamageAdder;
        shieldToughness   = shieldToughnessAdder;
        lightEmissionRange = baseLightEmissionRange + lightEmissionRangeAdder + (baseLightEmissionRange * lightEmissionRangeMultiplier);
        lifesteal = baseLifesteal + lifestealAdder + (baseLifesteal * lifestealMultiplier);
        minionDamage = baseMinionDamage + minionDamageAdder;
        counterDamage = baseCounterDamage + counterDamageAdder + (baseCounterDamage * counterDamageMultiplier);
        debuffGivenDuration    = baseDebuffGivenDuration    + debuffGivenDurationAdder    + (baseDebuffGivenDuration    * debuffGivenDurationMultiplier);
        buffGivenDuration      = baseBuffGivenDuration      + buffGivenDurationAdder      + (baseBuffGivenDuration      * buffGivenDurationMultiplier);
        buffReceivedDuration   = baseBuffReceivedDuration   + buffReceivedDurationAdder   + (baseBuffReceivedDuration   * buffReceivedDurationMultiplier);
        debuffReceivedDuration = baseDebuffReceivedDuration + debuffReceivedDurationAdder + (baseDebuffReceivedDuration * debuffReceivedDurationMultiplier);
        // percentage bonuses for effect categories (e.g. 0.2 = 20% longer); base + adder only, no multiplier since base is typically 0
        dotDuration           = baseDotDuration           + dotDurationAdder;
        regenerationDuration  = baseRegenerationDuration  + regenerationDurationAdder;
        shieldDuration        = baseShieldDuration        + shieldDurationAdder;
        sunGenerationCooldown = Mathf.Max(-0.8f, sunGenerationCooldownMultiplier);
        evasion  = baseEvasion  + evasionAdder  + (baseEvasion  * evasionMultiplier);
        accuracy = baseAccuracy + accuracyAdder + (baseAccuracy * accuracyMultiplier);
        visibility = Mathf.Max(0f, baseVisibility + visibilityAdder + (baseVisibility * visibilityMultiplier));
        float arm = GrownArmor, marm = GrownMagicArmor;
        armor      = (int)(((arm  + armorAdder)      + (arm  * armorMultiplier))      * armorTotalMultiplier);
        magicArmor = (int)(((marm + magicArmorAdder) + (marm * magicArmorMultiplier)) * magicArmorTotalMultiplier);
        physicalResistance = armor      / (ArmorCoefficient + armor);
        magicResistance    = magicArmor / (ArmorCoefficient + magicArmor) + magicResistanceAdder;
        armorPenFlat = (baseArmorPenFlat + armorPenFlatAdder + baseArmorPenFlat * armorPenFlatMultiplier) * armorPenFlatTotalMultiplier;
        magicPenFlat = (baseMagicPenFlat + magicPenFlatAdder + baseMagicPenFlat * magicPenFlatMultiplier) * magicPenFlatTotalMultiplier;
        armorPenPercent = baseArmorPenPercent  + armorPenPercentAdder  + (baseArmorPenPercent * armorPenPercentMultiplier);
        magicPenPercent = baseMagicPenPercent  + magicPenPercentAdder  + (baseMagicPenPercent * magicPenPercentMultiplier);
        internalCooldown = Mathf.Max(0f, baseInternalCooldown + internalCooldownAdder + (baseInternalCooldown * internalCooldownMultiplier));
        UpdateHealthBar();
    }

    // the shared internalCooldown above, further adjusted per-element - e.g. a debuff that only
    // shortens Water's cooldown on this entity sets waterInternalCooldownAdder/Multiplier without
    // touching the other elements' own timers. public so a non-Entity source (e.g. Begonia's
    // flower aura, which primers without ever dealing damage) can set a target's cooldown itself
    public float ElementInternalCooldown(float adder, float multiplier) =>
        Mathf.Max(0f, internalCooldown + adder + (internalCooldown * multiplier));

    // the cooldown an element starts on this entity as source puts its primer on it: the one above, worked out from the plant's
    // own base where it has one (Plant.PrimerBaseCooldown), then its Reaction Adept's share off it
    private float PrimerCooldownFrom(Entity source, ElementalType element, float adder, float multiplier)
    {
        float cooldown = ElementInternalCooldown(adder, multiplier);
        float ownBase = source is Plant plant ? plant.PrimerBaseCooldown(element, baseInternalCooldown) : baseInternalCooldown;
        if (ownBase != baseInternalCooldown)
        {
            float shared = Mathf.Max(0f, ownBase + internalCooldownAdder + ownBase * internalCooldownMultiplier);
            cooldown = Mathf.Max(0f, shared + adder + shared * multiplier);
        }
        return MulchManager.PrimerCooldown(cooldown, source);
    }

    // what a hit nobody dealt (the weather, a fall, running out of air) takes off in the end. the no source Damage() below
    // takes this much, and those that show their own number over the target show it too, not the number before resistances
    public float SourcelessDamage(float damageDealt, DamageType damageType, ElementalType elementalType, DamageTag[] damageTag)
    {
        float modifiedDamage, elementalMultiplier, dotMultiplier;
        switch (elementalType)
        {
            case ElementalType.Fire:
            elementalMultiplier = Mathf.Max(0f, 1 - fireResistance);
            break;
            case ElementalType.Water:
            elementalMultiplier = Mathf.Max(0f, 1 - waterResistance);
            break;
            case ElementalType.Ice:
            elementalMultiplier = Mathf.Max(0f, 1 - iceResistance);
            break;
            case ElementalType.Wind:
            elementalMultiplier = Mathf.Max(0f, 1 - windResistance);
            break;
            case ElementalType.Grass:
            elementalMultiplier = Mathf.Max(0f, 1 - grassResistance);
            break;
            case ElementalType.Poison:
            elementalMultiplier = Mathf.Max(0f, 1 - poisonResistance);
            break;
            default:
            elementalMultiplier = 1;
            break;
        }

        switch (damageType)
        {
            case DamageType.Physical:
            modifiedDamage = damageDealt * Mathf.Max(0f, 1 - physicalResistance);
            break;
            case DamageType.Magic:
            modifiedDamage = damageDealt * Mathf.Max(0f, 1 - magicResistance);
            break;
            default:
            modifiedDamage = damageDealt;
            break;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.DoT))
        {
            dotMultiplier = Mathf.Max(0f, 1 - dotResistance);
        } else
        {
            dotMultiplier = 1;
        }
        return Mathf.Round(modifiedDamage * elementalMultiplier * dotMultiplier * Mathf.Max(0f, 1f + damageTakenBonus));
    }

    public virtual void Damage(float damageDealt, DamageType damageType, ElementalType elementalType, DamageTag[] damageTag)
    {
        // burrowed insects can't be hit by anything new that doesn't explicitly carry
        // CanHitBurrowed (e.g. a splash/AoE attack that happens to overlap one incidentally) -
        // this is the hard backstop, independent of whether targeting logic picked it or not.
        // DoT ticks (burn/poison/etc) are exempt: those are already-running effects from before
        // it burrowed, not a new attack reaching it underground, so they keep ticking normally
        if (this is Insect burrowedCheck && burrowedCheck.isBurrowed
            && !System.Array.Exists(damageTag, t => t == DamageTag.CanHitBurrowed)
            && !System.Array.Exists(damageTag, t => t == DamageTag.DoT))
            return;

        float finalDamage = SourcelessDamage(damageDealt, damageType, elementalType, damageTag);
        bool bypassShield = System.Array.Exists(damageTag, t => t == DamageTag.BypassShield);
        float healthBefore = health;
        float passed = (!bypassShield && HasShield()) ? DrainShields(finalDamage, 0f, null, damageType) : finalDamage;
        health -= passed;
        health = Mathf.Max(0f, health);
        // the plant's Stats window: only the health it lost, by damage type (PlantStats)
        if (this is Plant hurtPlant && hurtPlant.Stats != null) hurtPlant.Stats.Took(healthBefore - health, damageType);
        RefreshCombatState();
        TriggerHitFlash(System.Array.Exists(damageTag, t => t == DamageTag.DoT), finalDamage, damageType, false);
        if (this is Insect soundInsect && soundInsect.data != null && !System.Array.Exists(damageTag, t => t == DamageTag.DoT))
            SfxPlayer.Play(soundInsect.data.hitSound, transform.position);
        UpdateHealthBar();
        StatusEffect[] hitSnapshot = RentEffectSnapshot(out int hitCount);
        try { for (int i = 0; i < hitCount; i++) hitSnapshot[i].OnDamageReceived(elementalType, null, damageTag); }
        finally { ReturnEffectSnapshot(hitSnapshot, hitCount); }

        // amount carries the raw PRE-mitigation damage (the method's own input, before
        // armor/resistance reduce it to finalDamage) - unused by heal-side listeners (which
        // reuse this same struct for OnHeal), so safe to repurpose here for anything that needs
        // to know what a hit would have dealt before defenses, e.g. a damage-reflection effect
        var evtData = new EntityEventData { target = this, position = transform.position, damage = finalDamage, amount = damageDealt, damageType = damageType, elementalType = elementalType, tags = damageTag };
        if (System.Array.Exists(damageTag, t => t == DamageTag.Attack))
            OnHit?.Invoke(evtData);
        OnEntityHit?.Invoke(evtData);
        if (health <= 0 && !_deathStarted)
        {
            _deathStarted = true;
            OnEntityKilled?.Invoke(evtData);
            Kill();
        }
    }

    // onHitEffectivenessOverride: when a DamageTag.OnHit hit's effectiveness should come from a
    // different entity than source (e.g. Floral Glow's bonus hit is sourced from Calendula, but
    // should scale with the blessed ally's own onHitEffectiveness, not Calendula's) - defaults to
    // source.onHitEffectiveness when not provided
    // the Wind primer a Wind hit puts on an insect (it only lands where another primer is, and sets off Windshear), with no
    // hit of its own: the Dandelion's cyclone keeps it while it deals another element (Elemental Vortex, Tommy 2026-12-05)
    public void ApplyWindTouch(Entity source)
    {
        if (!(this is Insect windInsect) || windInternalCooldown > 0) return;
        if (!(windInsect.HasEffect<FirePrimer>() || windInsect.HasEffect<IcePrimer>() ||
              windInsect.HasEffect<WaterPrimer>() || windInsect.HasEffect<PoisonPrimer>() ||
              windInsect.HasEffect<GrassPrimer>())) return;
        windInternalCooldown = PrimerCooldownFrom(source, ElementalType.Wind, windInternalCooldownAdder, windInternalCooldownMultiplier);
        ApplyEffect(new WindPrimer(this, 0.5f, 1, source));
    }

    // the next sourced hit on this entity does this many times its damage to shields only; health takes the normal hit,
    // and only the part of it the shields didn't use (the Snowdrop's Snow Mark on a shielded insect, Tommy, 2026-12-07).
    // its maker sets it just before the hit and puts it back to 1 after
    [System.NonSerialized] public float NextHitShieldMultiplier = 1f;
    // the next hit on this one is worked out already, as the Iris's share of a hit on her plant: it keeps its type, element and tags for
    // whatever looks at them, but can't miss or crit, and no armor, resistance or bonus changes it a second time
    [System.NonSerialized] protected bool NextHitWorkedOut;

    // striker: the insect whose own attack this is, when source only has the credit for it: one under the Poison Shroom's Mind
    // Control (Tommy, 2026-12-27: "should be considered the insect's attack, but not the plant. but skill damage and minion
    // damage should be included in the attacks. so it should miss since it's an attack, and it should apply the insect's on hit
    // effects"). source gets the kill, its exp, the Stats window and the primers, and raises the hit by its Skill Damage and
    // Minion Damage (the hit's tags); everything else about the hit is the striker's (its accuracy, element, penetration, roll,
    // crit, lifesteal), and source's on hit effects don't go off. it can be dead and destroyed by the time its shot lands, so
    // only its numbers are read
    // gives back whether the hit landed: false for a miss and for a target it can't touch, so a shot leaves nothing on that one
    public virtual bool Damage(float damageDealt, DamageType damageType, ElementalType elementalType, Entity source, bool canCrit, DamageTag[] damageTag, bool forceCrit = false, float? onHitEffectivenessOverride = null, Insect striker = null) // damage with source
    {
        // taken now, so a hit made inside this one (Brittle's bonus hit) doesn't get it too
        float shieldHitMultiplier = NextHitShieldMultiplier;
        NextHitShieldMultiplier = 1f;
        bool workedOut = NextHitWorkedOut;
        NextHitWorkedOut = false;

        if (this is Insect burrowedCheck && burrowedCheck.isBurrowed
            && !System.Array.Exists(damageTag, t => t == DamageTag.CanHitBurrowed)
            && !System.Array.Exists(damageTag, t => t == DamageTag.DoT))
            return false;

        if (source == null)
        {
            Damage(damageDealt, damageType, elementalType, damageTag);
            return true;
        }

        // whose hit it is (striker, above)
        Entity hitter = striker is null ? source : striker;

        // a plant that can't target insects can't hurt one either, whatever its kit does
        if (this is Insect && hitter is Plant dormantPlant && dormantPlant.cannotTargetInsects)
            return false;

        if (!workedOut && HasHalvingTaunt(hitter) && System.Array.Exists(damageTag, t => t == DamageTag.Attack))
            damageDealt *= 0.5f;

        // melee attacks roll their miss check upstream in ReceiveAttack (so the counter
        // can be gated on the same result); here we only handle non-melee attacks
        // a damage over time tick that counts as an attack never misses
        if (!workedOut && System.Array.Exists(damageTag, t => t == DamageTag.Attack)
            && !System.Array.Exists(damageTag, t => t == DamageTag.Melee)
            && !System.Array.Exists(damageTag, t => t == DamageTag.DoT))
        {
            float missChance = Mathf.Clamp01(evasion - hitter.accuracy);
            if (UnityEngine.Random.value < missChance)
            {
                StatusIndicator.Spawn(GetIndicatorPosition(), "Miss", new Color(0.55f, 0.6f, 0.75f));
                OnEvaded(hitter);
                return false;
            }
        }

        // the Iris beside a plant takes a share of every hit an insect makes on it (Tommy, 2026-12-30), once the plant's own armor has
        // cut it, further down. what she hits back with goes by the whole hit, before any of it
        float wholeHit = damageDealt;
        Iris guardian = this is Plant warded && source is Insect ? Iris.Shielding(warded, damageType, damageTag) : null;

        if (this is Insect insect && source is Plant plant)
            insect.RegisterAttacker(plant);
        // Discoveries: an element is found the first time its hit lands on an insect (Tommy, 2026-11-30)
        if (this is Insect) EncyclopediaFinds.ElementHit(elementalType);

        float modifiedDamage, elementalMultiplier, finalDamage, dotMultiplier, passiveDamageMult, skillDamageMult, minionDamageMult, coordinatedDamageMult, counterDamageMult, onHitMult;
        bool isCrit = false;

        // elemental effect procs/elementalEffectChance disabled - Primers proc deterministically
        // on cooldown now instead of this roll

        if (this.HasEffect<BrittleEffect>() && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff))
        {
            // tripled against shields only (Tommy, 2026-12-07, with the Snow Mark's shield bonus: health takes the normal
            // hit, and only the part of it the shields didn't use; it tripled the whole hit while shielded before). made
            // before this hit drains any shield below
            BrittleEffect brittle = GetEffect<BrittleEffect>();
            float brittleDamage = brittle.bonusDamage;
            NextHitShieldMultiplier = 3f;
            try { Damage(brittleDamage, damageType, ElementalType.Grass, source, false, ReactionHitTags); }
            finally { NextHitShieldMultiplier = 1f; }
            ReactionLight.BrittleHit(this);
            // Botanical Alchemy: every bonus hit pays the plant that applied the Brittle
            MulchManager.ReactionEvent(brittle, brittle.source, transform.position);
        }

        // Freeze + Fire: a non-DoT Fire hit instantly thaws a frozen target, and the thermal shock
        // deals bonus damage equal to the hit multiplied by 1.5x the attacker's elemental affinity.
        // the Melt fertilizer replaces this outright: instead of one instant shatter, every qualifying
        // Fire hit just chips the Freeze's remaining duration down and the hit itself deals bonus damage
        if (this.HasEffect<FreezeEffect>() && elementalType == ElementalType.Fire
            && !System.Array.Exists(damageTag, t => t == DamageTag.DoT)
            && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff))
        {
            if (FertilizerManager.MeltActive)
            {
                GetEffect<FreezeEffect>().duration -= FertilizerManager.MeltFreezeDurationReduction;
                damageDealt *= FertilizerManager.MeltDamageMultiplier;
            }
            else
            {
                RemoveEffect<FreezeEffect>();
                Damage(damageDealt * 1.5f * source.elementalAffinity, damageType, ElementalType.Fire, source, false, ReactionHitTags);
            }
        }

        // windshear detonation replaced by the Primer combo system (Wind now uses WindPrimer)
        /*
        // windshear: any other element's damage consumes it and shreds that element's resistance, scaled
        // by the elemental affinity of whichever plant originally applied the Windshear primer (not the
        // plant landing this detonating hit). one subclass per element, so multiple Windsheared debuffs
        // can be active on the same target at once
        if (this.HasEffect<WindshearEffect>() && elementalType != ElementalType.Wind && elementalType != ElementalType.Neutral
            && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff))
        {
            Entity windshearSource = GetEffect<WindshearEffect>().source;
            RemoveEffect<WindshearEffect>();
            StatusEffect windsheared = elementalType switch
            {
                ElementalType.Fire   => new WindshearFireEffect(this, 4f, 1, windshearSource),
                ElementalType.Water  => new WindshearWaterEffect(this, 4f, 1, windshearSource),
                ElementalType.Grass  => new WindshearGrassEffect(this, 4f, 1, windshearSource),
                ElementalType.Poison => new WindshearPoisonEffect(this, 4f, 1, windshearSource),
                ElementalType.Ice    => new WindshearIceEffect(this, 4f, 1, windshearSource),
                _ => null
            };
            if (windsheared != null)
                ApplyEffect(windsheared);
        }
        */

        switch (elementalType)
        {
            case ElementalType.Fire:
            elementalMultiplier = Mathf.Max(0f, 1 - fireResistance) * (1 + hitter.fireDamage);
            if (this is Insect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff)
                && !System.Array.Exists(damageTag, t => t == DamageTag.NoPrimer) && fireInternalCooldown <= 0)
                {
                    fireInternalCooldown = PrimerCooldownFrom(hitter, ElementalType.Fire, fireInternalCooldownAdder, fireInternalCooldownMultiplier);
                    ApplyEffect(new FirePrimer(this, elementalDebuffDuration, 1, source));
                }

                // a Fire hit burns a Germinate away without setting its bloom off (Tommy, 2026-11-23:
                // removing it used to detonate it early)
                GerminateEffect germinate = GetEffect<GerminateEffect>();
                if (germinate != null)
                {
                    germinate.CancelBloom();
                    RemoveEffect<GerminateEffect>();
                }

            break;

            case ElementalType.Water:
            elementalMultiplier = Mathf.Max(0f, 1 - waterResistance) * (1 + hitter.waterDamage);
            if (this is Insect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff))
                {
                    if (waterInternalCooldown <= 0)
                    {
                        waterInternalCooldown = PrimerCooldownFrom(hitter, ElementalType.Water, waterInternalCooldownAdder, waterInternalCooldownMultiplier);
                        ApplyEffect(new WaterPrimer(this, elementalDebuffDuration, 1, source));
                    }
                }

                // Begonia's Blossoming: while the source carries it, Water damage shaves a flat
                // amount off this insect's own Water primer timer, independent of the gate above
                BlossomingEffect waterBlossoming = hitter.GetEffect<BlossomingEffect>();
                if (waterBlossoming != null)
                    waterInternalCooldown = Mathf.Max(0f, waterInternalCooldown - waterBlossoming.PrimerCooldownReduction);

            break;

            case ElementalType.Ice:
            elementalMultiplier = Mathf.Max(0f, 1 - iceResistance) * (1 + hitter.iceDamage);
            if (this is Insect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff)
                && !System.Array.Exists(damageTag, t => t == DamageTag.NoPrimer) && iceInternalCooldown <= 0)
                {
                    iceInternalCooldown = PrimerCooldownFrom(hitter, ElementalType.Ice, iceInternalCooldownAdder, iceInternalCooldownMultiplier);
                    ApplyEffect(new IcePrimer(this, elementalDebuffDuration, 1, source));
                }

            break;

            case ElementalType.Wind:
            elementalMultiplier = Mathf.Max(0f, 1 - windResistance) * (1 + hitter.windDamage);
            if (this is Insect windInsect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff))
                {
                    ApplyWindTouch(source);
                    if (source is Anemone anemone)
                        anemone.ApplyWindErosion(windInsect);
                }

            break;

            case ElementalType.Grass:
            elementalMultiplier = Mathf.Max(0f, 1 - grassResistance) * (1 + hitter.grassDamage);
            if (this is Insect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff) && grassInternalCooldown <= 0)
                {
                    grassInternalCooldown = PrimerCooldownFrom(hitter, ElementalType.Grass, grassInternalCooldownAdder, grassInternalCooldownMultiplier);
                    ApplyEffect(new GrassPrimer(this, elementalDebuffDuration, 1, source));
                }

                // Begonia's Blossoming: while the source carries it, Grass damage shaves a flat
                // amount off this insect's own Grass primer timer, independent of the gate above
                BlossomingEffect grassBlossoming = hitter.GetEffect<BlossomingEffect>();
                if (grassBlossoming != null)
                    grassInternalCooldown = Mathf.Max(0f, grassInternalCooldown - grassBlossoming.PrimerCooldownReduction);

            break;

            case ElementalType.Poison:
            elementalMultiplier = Mathf.Max(0f, 1 - poisonResistance) * (1 + hitter.poisonDamage);
            if (this is Insect && !System.Array.Exists(damageTag, t => t == DamageTag.ElementalDebuff) && poisonInternalCooldown <= 0)
                {
                    poisonInternalCooldown = PrimerCooldownFrom(hitter, ElementalType.Poison, poisonInternalCooldownAdder, poisonInternalCooldownMultiplier);
                    ApplyEffect(new PoisonPrimer(this, elementalDebuffDuration, 1, source));
                }

            break;

            default:
            elementalMultiplier = 1;
            break;
        }

        switch (damageType)
        {
            case DamageType.Physical:
            {
                float effArmor = Mathf.Max(-99f, armor * (1f - hitter.armorPenPercent) - hitter.armorPenFlat);
                modifiedDamage = damageDealt * (1f - effArmor / (ArmorCoefficient + effArmor));
                break;
            }
            case DamageType.Magic:
            {
                float effMagicArmor = Mathf.Max(-99f, magicArmor * (1f - hitter.magicPenPercent) - hitter.magicPenFlat);
                modifiedDamage = damageDealt * (1f - effMagicArmor / (ArmorCoefficient + effMagicArmor));
                break;
            }
            default:
            modifiedDamage = damageDealt;
            break;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.DoT))
        {
            dotMultiplier = Mathf.Max(0f, 1 - dotResistance) * (1 + hitter.dotDamage);
        } else
        {
            dotMultiplier = 1;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.PassiveDamage))
        {
            passiveDamageMult = 1 + source.passiveDamage;
        } else
        {
            passiveDamageMult = 1;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.SkillDamage))
        {
            skillDamageMult = 1 + source.skillDamage;
        } else
        {
            skillDamageMult = 1;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.MinionDamage))
        {
            minionDamageMult = 1 + source.minionDamage;
        } else
        {
            minionDamageMult = 1;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.Coordinated))
        {
            coordinatedDamageMult = 1 + source.coordinatedDamage;
        } else
        {
            coordinatedDamageMult = 1;
        }

        if (System.Array.Exists(damageTag, t => t == DamageTag.Counter))
        {
            counterDamageMult = 1 + source.counterDamage;
        } else
        {
            counterDamageMult = 1;
        }

        // generic on-hit bonus damage (Floral Glow, Ablaze, Bird of Paradise's passive/finisher):
        // scales with onHitEffectiveness same as base damage would, but sourced from whichever
        // entity's effectiveness the caller specifies (see onHitEffectivenessOverride above),
        // not necessarily the same entity as source
        if (System.Array.Exists(damageTag, t => t == DamageTag.OnHit))
        {
            onHitMult = onHitEffectivenessOverride ?? source.onHitEffectiveness;
        } else
        {
            onHitMult = 1;
        }

        if (workedOut)
        {
            modifiedDamage = damageDealt;
            elementalMultiplier = dotMultiplier = passiveDamageMult = skillDamageMult = minionDamageMult = coordinatedDamageMult = counterDamageMult = onHitMult = 1f;
        }

        finalDamage = modifiedDamage * elementalMultiplier * dotMultiplier * passiveDamageMult * skillDamageMult * minionDamageMult * coordinatedDamageMult * counterDamageMult * onHitMult
            * Mathf.Max(0f, 1f + damageTakenBonus);

        // damage variance roll, dot ticks stay flat so aggregated numbers remain stable
        // min always wins, when min surpasses max every roll lands on min. redirected damage was rolled already
        if (!System.Array.Exists(damageTag, t => t == DamageTag.DoT) && !System.Array.Exists(damageTag, t => t == DamageTag.Redirected))
        {
            float minRoll = hitter.minimumDamage;
            float maxRoll = Mathf.Max(hitter.maximumDamage, minRoll);
            finalDamage *= Random.Range(minRoll, maxRoll);
        }

        // forceCrit lets a caller pre-roll one shared crit check and guarantee the outcome here
        // instead of letting each Damage call roll its own (e.g. Carrot's eruption: one roll,
        // applied identically to every insect it hits)
        if (!workedOut && (canCrit || forceCrit || System.Array.Exists(damageTag, t => t == DamageTag.SpecialCanCrit)))
        {
            // DoT hits get criticalDotChance stacked on top (Critical Rot). criticalReactionChance
            // has no reader yet - ordinary attacks pass canCrit=true too, so it can't just piggyback
            // on this same check without also buffing every normal attack crit roll; wire it up
            // once something specifically needs it
            bool isDoTHit = System.Array.Exists(damageTag, t => t == DamageTag.DoT);
            float extraCritChance = isDoTHit ? hitter.criticalDotChance : 0f;
            if (forceCrit || Random.value < hitter.criticalChance + bonusCritChanceReceived + extraCritChance)
            {
                finalDamage *= hitter.criticalDamage * (1f + bonusCritDamageReceived);
                isCrit = true;
                OnCriticalHit?.Invoke(source, this);
                // Botanical Alchemy: every crit a Fractured insect takes pays the plant that applied the Fracture
                FractureEffect fracture = GetEffect<FractureEffect>();
                if (fracture != null)
                {
                    ReactionLight.Crit(this);
                    MulchManager.ReactionEvent(fracture, fracture.source, transform.position);
                }
            }
        }

        finalDamage = Mathf.Round(finalDamage);

        bool bypassShield = System.Array.Exists(damageTag, t => t == DamageTag.BypassShield) || hitter.bypassShields;

        // the Iris's part of what this plant would take, before its shields (Tommy, 2026-12-30: "the iris should take the mitigation
        // damage as true damage, after the reduction of the plant she protects"). the two parts add up to the whole. hers first, then a
        // Saguaro takes what is left of a physical one (a proposal of GD - Iris Paladin Prompt)
        if (guardian != null)
        {
            float hers = Mathf.Round(finalDamage * guardian.GuardShare);
            finalDamage -= hers;
            guardian.TakeShare(hers, damageType, elementalType, source, damageTag);
        }

        // the saguaro's passive (Tommy, 2026-12-03): an insect's physical damage on a plant next to him, after this
        // plant's own armor, is his to take instead, and this plant takes nothing
        if (this is Plant guarded && source is Insect && damageType == DamageType.Physical
            && !System.Array.Exists(damageTag, t => t == DamageTag.Redirected)
            && Saguaro.TryTakeFor(guarded, finalDamage, source))
        {
            if (guardian != null) guardian.HitBack(source, wholeHit, damageTag);
            return true;
        }

        float healthBefore = health;
        float passed = (!bypassShield && HasShield()) ? DrainShields(finalDamage, hitter.shieldBonusDamage, source, damageType, shieldHitMultiplier) : finalDamage;
        health -= passed;
        health = Mathf.Max(0f, health);
        // the Stats window (PlantStats): only the health actually removed counts, overkill counts nothing
        float removed = healthBefore - health;
        if (source is Plant dealer && dealer.Stats != null) dealer.Stats.Dealt(removed, damageTag, isCrit);
        if (this is Plant hurt && hurt.Stats != null) hurt.Stats.Took(removed, damageType);
        RefreshCombatState();
        source.RefreshCombatState();
        TriggerHitFlash(System.Array.Exists(damageTag, t => t == DamageTag.DoT), finalDamage, damageType, isCrit);
        // the plant's own hits only: its summon bites in its name, not with its attack's sound
        if (source is Plant impactPlant && impactPlant.data != null && System.Array.Exists(damageTag, t => t == DamageTag.Attack)
            && !System.Array.Exists(damageTag, t => t == DamageTag.SilentHit || t == DamageTag.MinionDamage))
            SfxPlayer.Play(impactPlant.data.hitSound, transform.position);
        if (this is Insect soundInsect && soundInsect.data != null && !System.Array.Exists(damageTag, t => t == DamageTag.DoT))
            SfxPlayer.Play(soundInsect.data.hitSound, transform.position);
        source.totalDamageDealt += finalDamage; // FOR DEBUG
        if (this is Insect damagedInsect) damagedInsect.lastSource = source;
        // lifesteal only drinks from attacks, never from damage over time, skills or splash procs
        // without the attack tag (Tommy, 2026-11-21), but a tick that counts as an attack is one (the Poison
        // Shroom's Neurotoxin at max Attack level, Tommy 2026-12-25: it fires on hit effects, Lifesap among them)
        if (hitter.lifesteal > 0f && System.Array.Exists(damageTag, t => t == DamageTag.Attack)
            && (!System.Array.Exists(damageTag, t => t == DamageTag.DoT) || IsAttackTick(damageTag))
            && (striker is null || IsLiving(striker)))
            hitter.Heal(finalDamage * hitter.lifesteal, null, LifestealHealTags);

        // damage indicator

        DamageIndicator.Spawn(GetIndicatorPosition(), finalDamage, elementalType, isCrit);
        if (System.Array.Exists(damageTag, t => t == DamageTag.DoT))
            DoTAggregator.AddDamage(this, finalDamage, elementalType);

        UpdateHealthBar();
        StatusEffect[] hitSnapshot = RentEffectSnapshot(out int hitCount);
        try { for (int i = 0; i < hitCount; i++) hitSnapshot[i].OnDamageReceived(elementalType, source, damageTag); }
        finally { ReturnEffectSnapshot(hitSnapshot, hitCount); }

        // amount carries the raw PRE-mitigation damage (damageDealt as it stood right before
        // armor/resistance reduced it to finalDamage) - see the non-sourced overload above for
        // the full rationale
        var evtData = new EntityEventData { target = this, source = source, position = transform.position, damage = finalDamage, amount = damageDealt, damageType = damageType, elementalType = elementalType, tags = damageTag, isCrit = isCrit, striker = striker };
        // not for an insect's attack in its plant's name: it isn't the plant's attack
        if (striker is null && System.Array.Exists(damageTag, t => t == DamageTag.Attack))
            OnHit?.Invoke(evtData);
        OnEntityHit?.Invoke(evtData);
        if (guardian != null) guardian.HitBack(source, wholeHit, damageTag);
        if (health <= 0 && !_deathStarted)
        {
            _deathStarted = true;
            OnEntityKilled?.Invoke(evtData);
            Kill(source);
        }
        return true;
    }

    // it evaded an attack of this one, a shot's here or a melee one's (Plant.ReceiveAttack). the Leaf Assassin's Slip Away
    protected virtual void OnEvaded(Entity attacker) {}

    // a heal this entity gave went past its target's max health by overflow (see Heal)
    public virtual void OnHealOverflow(Entity healed, float overflow) {}

// method for healing
    public virtual void Heal(float healingAmount, Entity source = null, HealTag[] tags = null)
    {
        DecayEffect decay = GetEffect<DecayEffect>();
        if (decay != null)
        {
            float invertDmg = Mathf.Round(healingAmount);
            if (invertDmg > 0f)
            {
                DamageTag[] invertTags = { DamageTag.PassiveDamage };
                if (decay.source != null)
                    Damage(invertDmg, DamageType.Magic, ElementalType.Poison, decay.source, false, invertTags);
                else
                    Damage(invertDmg, DamageType.Magic, ElementalType.Poison, invertTags);
            }
            return;
        }

        // the healed plant's rejuvenator mulch: regeneration it receives heals it more, whoever gives
        // it (Tommy, 2026-11-21: it used to be the giver's). insects are never affected
        if (this is Plant && HasHealTag(tags, HealTag.Regeneration))
            healingAmount *= MulchManager.RegenerationReceivedFactor(this);

        float bonus = source != null ? source.healingBonus : 0f;
        float intended = healingAmount * (1f + healingReceived) * (1f + bonus);
        float actual = Mathf.Min(intended, maxHealth - health);
        // the part of the heal past full health, told to whoever gave it (nothing uses it since
        // rhodiola's 2026-11-27 kit; her golden sap used to store it). before any heal crit, and before
        // the early out so a heal on a plant already at full health counts in full
        float overflow = intended - Mathf.Max(0f, actual);
        if (source != null && overflow > 0f) source.OnHealOverflow(this, overflow);
        if (actual <= 0f) return;
        bool isCrit = false;
        if (source != null && source.HealCanCrit && Random.value < source.criticalChance + source.criticalHealChance)
        {
            actual *= 1.5f;
            actual = Mathf.Min(actual, maxHealth - health);
            isCrit = true;
        }
        health += actual;
        // the Stats window (PlantStats): healing done and received, never past full health
        if (source is Plant healer && healer.Stats != null) healer.Stats.healingDone += actual;
        if (this is Plant healedForStats && healedForStats.Stats != null) healedForStats.Stats.healingReceived += actual;
        // skill-tree assist credit: a real (non-zero) heal opens an 8-second assist window on the
        // healed plant for the healer - see Plant.RegisterHeal/RecentHealers
        if (this is Plant healedPlant && source is Plant healSource)
            healedPlant.RegisterHeal(healSource);
        OnHeal?.Invoke(new EntityEventData { target = this, source = source, position = transform.position, damage = actual, amount = actual, healTags = tags, isCrit = isCrit });
        UpdateHealthBar();
        // one that rounds to +0 shows neither number nor motes (Tommy, 2026-12-31: "healing that would show +0 due to a decimal number
        // should not show at all"). it still heals
        if (Mathf.RoundToInt(actual) > 0)
        {
            HealIndicator.Spawn(GetIndicatorPosition(), actual, isCrit);
            HealParticleEffect.Spawn(this, actual, source, tags);
        }
    }

    // a lifesteal heal is tagged so lifesap's tooltip can count it
    private static readonly HealTag[] LifestealHealTags = { HealTag.Lifesteal };

    // shared by Heal() above and any mulch/effect that needs to check a heal's own tags
    public static bool HasHealTag(HealTag[] tags, HealTag tag)
    {
        if (tags == null) return false;
        foreach (HealTag t in tags)
            if (t == tag) return true;
        return false;
    }

    // the same check for a hit's damage tags
    public static bool HasTag(DamageTag[] tags, DamageTag tag)
    {
        if (tags == null) return false;
        foreach (DamageTag t in tags)
            if (t == tag) return true;
        return false;
    }

    // a damage over time tick that counts as an attack (Attack and DoT both): it fires on hit effects like an attack, but
    // nothing that counts attacks (Echo Seed, Twin Pod) counts it, and it never puts Neurotoxin on (Tommy, 2026-12-25)
    public static bool IsAttackTick(DamageTag[] tags) => HasTag(tags, DamageTag.Attack) && HasTag(tags, DamageTag.DoT);

// method for death
    // set the first time this entity's death runs: it is only destroyed at the end of the frame, and a
    // hit landing on it in between (another attack, a DoT tick, Brittle's bonus hit inside the killing
    // hit) ran the death again, firing the kill event twice and, for a plant, storing its dead record
    // and handing its mulches over twice
    private bool _deathStarted;

    public virtual void Kill()
    {
        _deathStarted = true;
        foreach (StatusEffect e in activeEffects) e.OnTargetDied();
        OnEntityDied?.Invoke(new EntityEventData { target = this, position = transform.position });
        Destroy(gameObject);
    }

    public virtual void Kill(Entity source)
    {
        _deathStarted = true;
        foreach (StatusEffect e in activeEffects) e.OnTargetDied();
        OnEntityDied?.Invoke(new EntityEventData { target = this, source = source, position = transform.position });
        Destroy(gameObject);
    }

    protected virtual Vector3 GetIndicatorPosition()
    {
        return transform.position + Vector3.up * 0.25f;
    }

    // true visual center (no floating-text offset) - used for anything that should sit centered
    // on the sprite itself. base falls back to transform.position since
    // most plants have no separate visual child; Insect overrides to use its own visual transform
    protected virtual Vector3 GetVisualCenter()
    {
        return transform.position;
    }

    // the same, for things outside that aim at the sprite
    public Vector3 VisualCenter => GetVisualCenter();

    // the middle of its body, where the middle of its picture is a plant's face (Tommy, 2027-01-01, for Rhodiola's heal: "make sure
    // that the destination will be at the plant's middle of the body, not the face"): this many game pixels over a plant's feet
    // (Plant.GetBodyCenter), and the middle of the picture for everything else
    public const float BodyMiddlePixels = 16f;
    protected virtual Vector3 GetBodyCenter() => GetVisualCenter();
    public Vector3 BodyCenter => GetBodyCenter();

    // its body as it stands, to measure it by: its prefab's, where nothing it does moves it, or its own when it has none
    protected virtual GameObject MadeFrom => null;
    private SpriteRenderer _standing;
    public SpriteRenderer Standing
    {
        get
        {
            if (_standing != null) return _standing;
            SpriteRenderer body = MainRenderer;
            GameObject prefab = MadeFrom;
            Transform same = prefab == null || body == null ? null : body.transform == transform ? prefab.transform : prefab.transform.Find(body.name);
            return _standing = same != null && same.TryGetComponent(out SpriteRenderer stands) && stands.sprite != null ? stands : body;
        }
    }

    // its feet on the ground, the lowest pixel drawn of it as it stands, in the middle (Tommy, 2027-01-01, for the blossom under a
    // plant with Rejuvenating Burgeon). under it for one that floats, flies or hops. measured once and kept
    private Vector3? _feet;
    protected virtual Vector3 GroundSpot => transform.position;
    // how far its prefab already holds it over the ground (the Poison Shroom floats)
    protected virtual float HeldUp => 0f;
    public Vector3 Feet
    {
        get
        {
            if (!_feet.HasValue)
            {
                SpriteRenderer stands = Standing;
                if (stands == null) return GroundSpot;
                Transform root = MadeFrom != null && stands != MainRenderer ? MadeFrom.transform : transform;
                Vector3 from = stands.transform.position - root.position;
                _feet = new Vector3(from.x, from.y + PixelMask.DrawnBox(stands.sprite).yMin * Mathf.Abs(stands.transform.lossyScale.y) - HeldUp, 0f);
            }
            return GroundSpot + _feet.Value;
        }
    }

    // a floating plant lifts its body off the spot it stands on (the Poison Shroom's bob; Tommy, 2026-12-25: "all visuals
    // that follow the poison shroom should actually follow it"). BodyLift is how far it is lifted right now, for a visual
    // that follows the entity by its position (Calendula's wisps, Tansy's fireballs); BodyTransform is what carries the
    // body, for a visual stuck onto it (a web, an air bubble). nothing and its own transform for everything that doesn't float
    public virtual Vector3 BodyLift => Vector3.zero;
    public virtual Transform BodyTransform => transform;

    // its reflection in the water (WaterReflections; Tommy, 2026-12-27): how far over its own place the line lies that it turns
    // over, null for right where the lowest pixel drawn of it is, and a second sprite that is part of it (the Sunflower's book)
    public virtual float? GroundLine => null;
    public virtual SpriteRenderer HeldRenderer => null;

// upon spawning, occurs before Start()
    protected virtual void Awake()
    {
        UpdateStats();
        health = maxHealth;
        // insects make their bar widget in Insect.Start (the old bar there only if the widget style is missing)

        _flashRenderer = GetComponentInChildren<SpriteRenderer>();
        if (_flashRenderer != null)
            _originalMaterial = _flashRenderer.sharedMaterial;
    }

    // the hit flash material is made on the first hit, not for every plant and insect that spawns,
    // and destroyed with its entity (ReleaseHitFlashMaterial from Plant's and Insect's OnDestroy):
    // every entity used to make one and none was ever destroyed, so they piled up over a level
    private static Shader _hitFlashShader;
    private static bool _hitFlashShaderLooked;

    private bool EnsureHitFlashMaterial()
    {
        if (_flashMaterial != null) return true;
        if (!_hitFlashShaderLooked)
        {
            _hitFlashShader = Shader.Find("Custom/SpriteHitFlash");
            _hitFlashShaderLooked = true;
        }
        if (_hitFlashShader == null) return false;
        _flashMaterial = new Material(_hitFlashShader);
        _flashMaterial.SetColor("_FlashColor", Color.red);
        return true;
    }

    protected void ReleaseHitFlashMaterial()
    {
        if (_flashMaterial == null) return;
        Destroy(_flashMaterial);
        _flashMaterial = null;
    }

    // a tint over its whole sprite, lit like the sprite itself: a material of the shader SpriteLitTint (Mind Control's purple).
    // null takes it off again. works from Awake on, before Start has run
    public void SetSpriteTint(Material tint)
    {
        if (_flashRenderer == null || _originalMaterial == null) return;
        _tintMaterial = tint;
        // a flash that runs right now puts it on when it ends
        if (_flashCoroutine == null) _flashRenderer.sharedMaterial = tint != null ? tint : _originalMaterial;
    }

    private static readonly int TintColorId = Shader.PropertyToID("_TintColor");
    private static readonly int TintAmountId = Shader.PropertyToID("_TintAmount");
    private static readonly int TintLiftId = Shader.PropertyToID("_TintLift");

    // the red flash wears the sprite's tint too, or it would be its own colour again for as long as each hit's flash takes
    private void TintFlash()
    {
        _flashMaterial.SetFloat(TintAmountId, _tintMaterial != null ? _tintMaterial.GetFloat(TintAmountId) : 0f);
        if (_tintMaterial == null) return;
        _flashMaterial.SetColor(TintColorId, _tintMaterial.GetColor(TintColorId));
        _flashMaterial.SetFloat(TintLiftId, _tintMaterial.GetFloat(TintLiftId));
    }

    protected virtual void Start()
    {
        if (startingShield > 0f)
            ApplyEffect(new StartingShieldEffect(this, this, startingShield));
    }

    //every tick
    protected virtual void Update()
    {
        UpdateStats();
        timeAlive += Time.deltaTime;
        TickEffects();
        TickHealthBarFill();
        TickDamageChunkFill();
        TickHealthWidget(_shieldJustExpired);
        _shieldJustExpired = false;
        if (_isHighlighted) SyncHighlightOutline();

        // keep current health in sync when maxHealth changes (buffs, effects, etc.): a maxHealth
        // increase carries the same gain into current health (so e.g. a plant that only gains its
        // placement-based maxHealth bonus a frame or two after spawn doesn't stay stuck missing that
        // health forever), while a decrease just clamps health down to avoid an overheal display.
        // _lastMaxHealth starts at -1 as a sentinel so the very first tick only syncs, never heals
        if (maxHealth != _lastMaxHealth)
        {
            if (_lastMaxHealth >= 0f)
            {
                float delta = maxHealth - _lastMaxHealth;
                if (delta > 0f) health += delta;
            }
            _lastMaxHealth = maxHealth;
            health = Mathf.Min(health, maxHealth);
            UpdateHealthBar();
        }

        if (fireInternalCooldown > 0)
        {
            fireInternalCooldown -= Time.deltaTime;
        }

        if (waterInternalCooldown > 0)
        {
            waterInternalCooldown -= Time.deltaTime;
        }

        if (grassInternalCooldown > 0)
        {
            grassInternalCooldown -= Time.deltaTime;
        }

        if (iceInternalCooldown > 0)
        {
            iceInternalCooldown -= Time.deltaTime;
        }

        if (poisonInternalCooldown > 0)
        {
            poisonInternalCooldown -= Time.deltaTime;
        }

        if (windInternalCooldown > 0)
        {
            windInternalCooldown -= Time.deltaTime;
        }

        if (freezeInternalCooldown > 0)
            freezeInternalCooldown -= Time.deltaTime;

        if (germinateInternalCooldown > 0)
            germinateInternalCooldown -= Time.deltaTime;

    }

    // hard CC internal cooldowns temporarily disabled
    /*
    // per-effect-type internal cooldown for hard CC effects that opt in (see
    // HardCrowdControl.InternalCooldownAfterExpiry) - e.g. once Freeze lands on this entity,
    // Freeze specifically can't land again until its own cooldown clears, independent of every
    // other hard CC type. stored as an absolute end time rather than a countdown, so no per-frame
    // decay bookkeeping is needed - replaced the old shared-pool diminishing-returns system
    private readonly System.Collections.Generic.Dictionary<System.Type, float> _hardCCCooldownEndTimes = new System.Collections.Generic.Dictionary<System.Type, float>();

    public bool IsHardCCOnInternalCooldown(System.Type effectType) =>
        _hardCCCooldownEndTimes.TryGetValue(effectType, out float endTime) && Time.time < endTime;

    public void SetHardCCInternalCooldown(System.Type effectType, float cooldownDuration) =>
        _hardCCCooldownEndTimes[effectType] = Time.time + cooldownDuration;
    */

    // generic "in combat" flag: refreshed on both the source and target of every Damage() call
    // (see the two Damage overloads), lasting InCombatEffect.Duration. lets any system check
    // "has this entity dealt or received damage recently" (e.g. AutoCastAim) without
    // tracking its own timer
    public bool IsInCombat => HasEffect<InCombatEffect>();

    // an entity already in combat just has its marker's time reset: every hit used to put a new
    // marker on in place of the old one (two per hit), firing the effect applied event each time
    public void RefreshCombatState()
    {
        InCombatEffect marker = GetEffect<InCombatEffect>();
        if (marker != null) { marker.duration = InCombatEffect.Duration; return; }
        ApplyEffect(new InCombatEffect(this));
    }

    // HEALTH BAR

    protected Vector3 healthBarOffset = new Vector3(0, 0.6f, 0); // OFFSET
    protected GameObject healthBarInstance;
    private Transform healthBarFill;
    private Transform shieldFill;
    private Transform damageChunkFill;
    private float _lastMaxHealth = -1f;

    // fluid health bar: the fill doesn't snap straight to health/shield, it eases toward them
    // every frame (see TickHealthBarFill, called from Update) so damage and healing read as motion
    private float _displayedHealth = -1f;
    private float _displayedShield = -1f;
    // shared with Plant's own attack/passive/skill cooldown bars, for a consistent feel
    protected const float HealthBarLerpSpeed = 12f;

    // trailing "damage chunk" bar: sits behind the main+shield fill holding the pre-hit total
    // protection (health + shield, so a shield-only hit still shows a chunk even though health
    // itself never moved), waits DamageChunkDelay before draining down to the real total at the
    // same HealthBarLerpSpeed as the main bar, so a hit briefly shows the exact chunk just lost
    // before it fades
    private float _chunkProtection = -1f;
    private float _lastProtectionForChunk = -1f;
    private float _chunkDelayTimer;
    private const float DamageChunkDelay = 0.25f;

    // set for one frame whenever a ShieldEffect is actually removed (duration ran out, or it was
    // fully depleted by damage) - a shield popping should just vanish, not fade/lerp out like a
    // health chip, and shouldn't leave a "damage taken" afterimage on the chunk bar either
    private bool _shieldJustExpired;

    private static GameObject _healthBarPrefab;

    protected void SpawnHealthBar()
    {
        if (_healthBarPrefab == null)
            _healthBarPrefab = Resources.Load<GameObject>("HealthBar");
        GameObject healthBarPrefab = _healthBarPrefab;
        if (healthBarPrefab == null)
        {
            Debug.LogWarning("HealthBar prefab not found in Resources folder");
            return;
        }

        healthBarInstance = Instantiate(healthBarPrefab, transform);

        Vector3 offset = healthBarOffset;
        offset.x -= 0.35625f;
        healthBarInstance.transform.localPosition = offset;

        Vector3 hbScale = healthBarInstance.transform.localScale;
        hbScale.x *= 0.75f;
        hbScale.y *= 0.75f;
        healthBarInstance.transform.localScale = hbScale;

        healthBarFill = healthBarInstance.transform.Find("Fill");
        SpriteRenderer fillRenderer = healthBarFill != null ? healthBarFill.GetComponent<SpriteRenderer>() : null;
        RefreshHealthBarColor();

        _displayedHealth = health;
        _displayedShield = TotalShield;
        _chunkProtection = health + TotalShield;
        _lastProtectionForChunk = _chunkProtection;

        if (healthBarFill != null)
        {
            int baseOrder = fillRenderer != null ? fillRenderer.sortingOrder : 0;

            GameObject shieldFillObj = new GameObject("ShieldFill");
            shieldFillObj.transform.SetParent(healthBarInstance.transform, false);
            shieldFillObj.transform.localPosition = healthBarFill.localPosition;
            shieldFillObj.transform.localScale    = healthBarFill.localScale;
            shieldFillObj.transform.localRotation = Quaternion.identity;

            SpriteRenderer shieldSR = shieldFillObj.AddComponent<SpriteRenderer>();
            if (fillRenderer != null)
            {
                shieldSR.sprite         = fillRenderer.sprite;
                shieldSR.sortingLayerID = fillRenderer.sortingLayerID;
                shieldSR.sortingOrder   = baseOrder + 1;
            }
            shieldSR.color   = new Color(0.55f, 0.55f, 0.55f, 1f);
            shieldSR.enabled = false;
            shieldFill = shieldFillObj.transform;

            GameObject chunkFillObj = new GameObject("DamageChunkFill");
            chunkFillObj.transform.SetParent(healthBarInstance.transform, false);
            chunkFillObj.transform.localPosition = healthBarFill.localPosition;
            chunkFillObj.transform.localScale    = healthBarFill.localScale;
            chunkFillObj.transform.localRotation = Quaternion.identity;

            SpriteRenderer chunkSR = chunkFillObj.AddComponent<SpriteRenderer>();
            if (fillRenderer != null)
            {
                chunkSR.sprite         = fillRenderer.sprite;
                chunkSR.sortingLayerID = fillRenderer.sortingLayerID;
                chunkSR.sortingOrder   = baseOrder;
            }
            chunkSR.color   = DamageChunkColor;
            chunkSR.enabled = false;
            damageChunkFill = chunkFillObj.transform;

            // front-to-back: main Fill > Shield > DamageChunk. previously Shield and DamageChunk
            // shared the same sortingOrder, an unresolved tie that could let either randomly win
            if (fillRenderer != null) fillRenderer.sortingOrder = baseOrder + 2;
        }

        healthBarInstance.SetActive(false);
    }

    // once a frame, right before the shield popped flag clears: plants and insects feed their
    // PlantWidget here (they use it instead of the health bar above)
    protected virtual void TickHealthWidget(bool shieldJustExpired) {}

    // plants and friendly units use a green fill, everything else red. overridable for teams
    protected static readonly Color EnemyHealthBarColor = new Color(0.6f, 0.05f, 0.05f);
    protected virtual Color HealthBarColor => this is Plant ? Color.green : EnemyHealthBarColor;

    // same ally/enemy split as HealthBarColor, used to color the damage chunk bar
    protected virtual bool IsHealthBarAlly => this is Plant;
    private static readonly Color EnemyDamageChunkColor = new Color(1f, 0.55f, 0f);
    private Color DamageChunkColor => IsHealthBarAlly ? Color.white : EnemyDamageChunkColor;

    // re-applies the fill and chunk colors (call when the team changes, e.g. a hypnotized insect)
    protected void RefreshHealthBarColor()
    {
        SpriteRenderer fillRenderer = healthBarFill != null ? healthBarFill.GetComponent<SpriteRenderer>() : null;
        if (fillRenderer != null) fillRenderer.color = HealthBarColor;

        SpriteRenderer chunkRenderer = damageChunkFill != null ? damageChunkFill.GetComponent<SpriteRenderer>() : null;
        if (chunkRenderer != null) chunkRenderer.color = DamageChunkColor;
    }

    // activation only - the fill itself is animated every frame by TickHealthBarFill, so a caller
    // reporting a change (damage, heal, shield gained, etc.) just needs the bar to become visible
    protected void UpdateHealthBar()
    {
        if (healthBarFill == null) return;
        if ((health < maxHealth || TotalShield > 0f) && healthBarInstance != null)
            healthBarInstance.SetActive(true);
    }

    // eases the displayed fill toward the real health/shield every frame instead of snapping,
    // so damage and healing read as motion on the bar rather than an instant jump
    private void TickHealthBarFill()
    {
        if (healthBarFill == null) return;

        float totalShieldAmount = TotalShield;
        float totalDisplay      = maxHealth + totalShieldAmount;
        if (totalDisplay <= 0f) return;

        float t = 1f - Mathf.Exp(-HealthBarLerpSpeed * Time.unscaledDeltaTime);
        _displayedHealth = Mathf.Lerp(_displayedHealth, health, t);
        _displayedShield = _shieldJustExpired ? totalShieldAmount : Mathf.Lerp(_displayedShield, totalShieldAmount, t);

        Vector3 hScale = healthBarFill.localScale;
        hScale.x = Mathf.Clamp01(_displayedHealth / totalDisplay);
        healthBarFill.localScale = hScale;

        if (shieldFill != null)
        {
            SpriteRenderer shieldSR = shieldFill.GetComponent<SpriteRenderer>();
            if (_displayedShield > 0.001f || totalShieldAmount > 0f)
            {
                Vector3 sScale = shieldFill.localScale;
                sScale.x = Mathf.Clamp01((_displayedHealth + _displayedShield) / totalDisplay);
                shieldFill.localScale = sScale;
                if (shieldSR != null) shieldSR.enabled = true;
            }
            else if (shieldSR != null)
            {
                shieldSR.enabled = false;
            }
        }
    }

    // holds the pre-hit total protection (health + shield) behind the main+shield fill, then -
    // after DamageChunkDelay seconds with no further drop - eases it down to the real total at the
    // same speed as the main bar. a fresh drop (another hit landing mid-drain, to either health or
    // shield) restarts the hold from wherever the chunk currently sits, rather than snapping it
    // back up to the original pre-hit value
    private void TickDamageChunkFill()
    {
        if (damageChunkFill == null) return;

        float currentProtection = health + TotalShield;

        if (_shieldJustExpired)
        {
            // a shield popping (duration ran out, or fully depleted) isn't damage - snap straight
            // to the new total instead of holding/draining an afterimage of it
            _chunkProtection = currentProtection;
            _chunkDelayTimer = 0f;
        }
        else if (currentProtection < _lastProtectionForChunk)
        {
            _chunkDelayTimer = DamageChunkDelay;
        }
        else if (currentProtection > _chunkProtection)
        {
            _chunkProtection = currentProtection;
            _chunkDelayTimer = 0f;
        }
        _lastProtectionForChunk = currentProtection;

        if (_chunkDelayTimer > 0f)
            _chunkDelayTimer -= Time.unscaledDeltaTime;
        else if (_chunkProtection > currentProtection)
            _chunkProtection = Mathf.Lerp(_chunkProtection, currentProtection, 1f - Mathf.Exp(-HealthBarLerpSpeed * Time.unscaledDeltaTime));

        float totalDisplay = maxHealth + TotalShield;
        if (totalDisplay <= 0f) return;

        SpriteRenderer chunkSR = damageChunkFill.GetComponent<SpriteRenderer>();
        bool visible = _chunkProtection > currentProtection + 0.001f;
        if (chunkSR != null) chunkSR.enabled = visible;
        if (visible)
        {
            Vector3 scale = damageChunkFill.localScale;
            scale.x = Mathf.Clamp01(_chunkProtection / totalDisplay);
            damageChunkFill.localScale = scale;
        }
    }

    // the red tint, and the shake that goes with it (HitShake), as hard as the hit was
    private void TriggerHitFlash(bool tick, float damage, DamageType type, bool crit)
    {
        if (_flashRenderer == null)
            _flashRenderer = GetComponentInChildren<SpriteRenderer>();
        if (_flashRenderer == null || !EnsureHitFlashMaterial()) return;
        if (_flashCoroutine != null) StopCoroutine(_flashCoroutine);
        _brightFor = 0f;
        _flashMaterial.SetColor(FlashColorId, Color.red);
        _flashCoroutine = StartCoroutine(HitFlash());
        ShakeFromHit(tick, HitShake.PixelsOf(this, damage, type, tick, crit));
    }

    protected virtual void ShakeFromHit(bool tick, float pixels) => HitShake.Hit(this, tick, pixels);

    // the hit it just took begins in a colour of its own, for so many seconds, and goes on in the red from where that is by then (the
    // Acorn Knight's sword)
    private float _brightFor;
    public void BrightHit(Color colour, float amount, float seconds)
    {
        if (_flashCoroutine == null || _flashMaterial == null) return;
        _brightFor = seconds;
        _flashMaterial.SetColor(FlashColorId, colour);
        _flashMaterial.SetFloat(FlashAmountId, amount);
    }

    private IEnumerator HitFlash()
    {
        _flashMaterial.SetFloat("_FlashAmount", 0.15f);
        TintFlash();
        _flashRenderer.material = _flashMaterial;

        float elapsed = 0f;
        while (elapsed < 0.3f)
        {
            elapsed += Time.unscaledDeltaTime;
            if (elapsed >= _brightFor)
            {
                if (_brightFor > 0f) _flashMaterial.SetColor(FlashColorId, Color.red);
                _brightFor = 0f;
                _flashMaterial.SetFloat(FlashAmountId, Mathf.Lerp(0.15f, 0f, elapsed / 0.3f));
            }
            yield return null;
        }

        _flashRenderer.material = _tintMaterial != null ? _tintMaterial : _originalMaterial;
        _flashCoroutine = null;
    }

    // shared outline-highlight system (colored silhouette duplicates ringed around the main
    // sprite) - used for selection, hover, and any plant/insect highlight (e.g. Begonia's green
    // radius highlight, or a red highlight on the insect a plant is currently targeting).
    // Plant/Insect each override GetMainRenderer() to point at their own specific sprite
    private SpriteRenderer _cachedOutlineRenderer;
    // named distinctly from AcornShield/AcornKnightShield's own unrelated _outlineRenderers
    // fields (hover outlines on those Minion-derived obstacles) - Unity logs a "same field name
    // serialized multiple times" warning if a base and derived class share a field name, even
    // when neither is actually [SerializeField]
    private SpriteRenderer[] _highlightOutlineRenderers;
    private bool _isHighlighted;
    private const int OutlineCount = 8;
    public const string OutlineName = "Outline";
    private const float OutlineWidth = 0.05f;
    // how far out the copies lie right now, in the sprite's own space
    private float _outlineReach;
    // the same while an outline shows, 0 when none does (LitHighlight keeps clear of it)
    public float OutlineReach => _isHighlighted ? _outlineReach : 0f;

    private static Material _outlineMaterial;
    protected static Material GetOutlineMaterial()
    {
        if (_outlineMaterial != null) return _outlineMaterial;
        Shader shader = Shader.Find("Custom/SpriteSilhouette");
        if (shader != null) _outlineMaterial = new Material(shader);
        return _outlineMaterial;
    }

    protected virtual SpriteRenderer GetMainRenderer()
    {
        if (_cachedOutlineRenderer != null) return _cachedOutlineRenderer;
        _cachedOutlineRenderer = GetComponentInChildren<SpriteRenderer>();
        return _cachedOutlineRenderer;
    }

    // the renderer it is drawn and faces with (a plant's and an insect's Visual), for what lies on its sprite (LitHighlight) and
    // for portraits that show it as it is (PlantPortraitAnimator); on a plant's prefab, the one its idle plays on
    public SpriteRenderer MainRenderer => GetMainRenderer();

    private void EnsureOutlineRenderers()
    {
        if (_highlightOutlineRenderers != null) return;
        SpriteRenderer sr = GetMainRenderer();
        if (sr == null) return;

        _highlightOutlineRenderers = new SpriteRenderer[OutlineCount];
        for (int i = 0; i < OutlineCount; i++)
        {
            GameObject obj = new GameObject(OutlineName);
            obj.transform.SetParent(sr.transform);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localScale = Vector3.one;
            obj.transform.localRotation = Quaternion.identity;
            obj.layer = gameObject.layer;

            SpriteRenderer outlineSR = obj.AddComponent<SpriteRenderer>();
            outlineSR.sortingLayerID = sr.sortingLayerID;
            outlineSR.sortingOrder = sr.sortingOrder - 1;
            outlineSR.enabled = false;
            Material mat = GetOutlineMaterial();
            if (mat != null) outlineSR.material = mat;
            _highlightOutlineRenderers[i] = outlineSR;
        }
    }

    public virtual void SetHighlight(Color color) => ShowHighlight(color, OutlineWidth);

    // the same outline, at least as thick in the world as a plant's however small the sprite is drawn. the outline lies in
    // the sprite's own space, so SetHighlight's is thinner on a smaller one: half as thick on most insects
    public void SetBoldHighlight(Color color)
    {
        SpriteRenderer sr = GetMainRenderer();
        if (sr != null) ShowHighlight(color, OutlineWidth / Mathf.Clamp(Mathf.Abs(sr.transform.lossyScale.x), 0.01f, 1f));
    }

    private void ShowHighlight(Color color, float reach)
    {
        EnsureOutlineRenderers();
        if (_highlightOutlineRenderers == null) return;
        SpriteRenderer sr = GetMainRenderer();
        if (_outlineReach != reach)
        {
            _outlineReach = reach;
            for (int i = 0; i < OutlineCount; i++)
            {
                float angle = i * (360f / OutlineCount) * Mathf.Deg2Rad;
                if (_highlightOutlineRenderers[i] != null)
                    _highlightOutlineRenderers[i].transform.localPosition = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * reach;
            }
        }
        foreach (SpriteRenderer outline in _highlightOutlineRenderers)
        {
            if (outline == null) continue;
            if (sr != null) outline.sprite = sr.sprite;
            outline.color = color;
            if (sr != null) outline.forceRenderingOff = BodySpot.IsOff(sr);
            outline.enabled = true;
        }
        _isHighlighted = true;
    }

    public virtual void ClearHighlight()
    {
        if (!_isHighlighted || _highlightOutlineRenderers == null) return;
        foreach (SpriteRenderer outline in _highlightOutlineRenderers)
            outline.enabled = false;
        _isHighlighted = false;
    }

    // keeps the outline's sprite/orientation in sync with the main renderer every frame while
    // highlighted - without this, flipping direction (flipX, plants and insects) or
    // a new sprite (a flyer landing) after SetHighlight() was first called left the
    // outline showing the stale, pre-flip silhouette until the next hover/select toggle
    // happened to refresh it
    // for a body whose picture is put on after the Animator's (the Leaf Assassin's poses): its outline shows the same one
    protected void SyncOutline()
    {
        if (_isHighlighted) SyncHighlightOutline();
    }

    private void SyncHighlightOutline()
    {
        if (_highlightOutlineRenderers == null) return;
        SpriteRenderer sr = GetMainRenderer();
        if (sr == null) return;
        foreach (SpriteRenderer outline in _highlightOutlineRenderers)
        {
            if (outline == null) continue;
            outline.sprite = sr.sprite;
            outline.flipX = sr.flipX;
            outline.flipY = sr.flipY;
            // none round a body that isn't drawn right now (a plant still forming out of Rhodiola's light)
            outline.forceRenderingOff = BodySpot.IsOff(sr);
        }
    }

    public void ShowHealthBar()
    {
        healthBarInstance?.SetActive(true);
    }

    [ContextMenu("Debug Shield")]

    public void RefreshHealthBarVisibility()
    {
        if (healthBarInstance == null) return;
        healthBarInstance.SetActive(health < maxHealth);
    }
    
    // the pointer itself is over this entity's collider right now (a plant can also show as hovered under a carried
    // mulch, Plant.SetCarryHover)
    protected bool IsMouseOver { get; private set; }

    void OnMouseEnter()
    {
        IsMouseOver = true;
        if (healthBarInstance != null)
            healthBarInstance.SetActive(true);
        OnHover();
    }

    void OnMouseExit()
    {
        IsMouseOver = false;
        OnHoverExit();
    }

    protected virtual void OnHover() {}
    protected virtual void OnHoverExit()
    {
        if (healthBarInstance != null)
            healthBarInstance.SetActive(false);
    }

    // SHIELD

    public float TotalShield
    {
        get
        {
            float total = 0f;
            foreach (StatusEffect e in activeEffects)
                if (e is ShieldEffect s) total += s.amount;
            return total;
        }
    }

    public bool HasShield() => TotalShield > 0f;

    public virtual void OnShieldBreak(ShieldEffect shield)
    {
        OnShieldExpire?.Invoke(new EntityEventData { target = this, source = shield.source, position = transform.position, amount = shield.amount });
    }

    // hitMultiplier: this one hit's own extra against shields (NextHitShieldMultiplier); what a shield takes is the damage
    // times the multiplier, and what reaches health is the part of the plain damage the shield didn't use
    private float DrainShields(float damage, float attackerShieldBonus, Entity source = null, DamageType damageType = DamageType.Physical, float hitMultiplier = 1f)
    {
        float multiplier = (1f + attackerShieldBonus) * Mathf.Max(0f, hitMultiplier) * (1f - shieldToughness);
        float remaining  = damage;

        // Pass 1: finite shields first (excluding Snow Ward, which is always drained last - see Pass 3)
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (!(activeEffects[i] is ShieldEffect shield) || shield.IsInfinite || shield is SnowWardEffect) continue;
            remaining = DrainSingleShield(shield, i, remaining, multiplier, source, damageType);
            if (activeEffects.Count <= i || activeEffects[i] != shield) i--;
            if (remaining <= 0f) return 0f;
        }

        // Pass 2: infinite shields next (excluding Snow Ward)
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (!(activeEffects[i] is ShieldEffect shield) || !shield.IsInfinite || shield is SnowWardEffect) continue;
            remaining = DrainSingleShield(shield, i, remaining, multiplier, source, damageType);
            if (activeEffects.Count <= i || activeEffects[i] != shield) i--;
            if (remaining <= 0f) return 0f;
        }

        // Pass 3: Snow Ward absolutely last, regardless of what other shields are present
        for (int i = 0; i < activeEffects.Count; i++)
        {
            if (!(activeEffects[i] is SnowWardEffect shield)) continue;
            remaining = DrainSingleShield(shield, i, remaining, multiplier, source, damageType);
            if (activeEffects.Count <= i || activeEffects[i] != shield) i--;
            if (remaining <= 0f) return 0f;
        }

        return remaining;
    }

    private float DrainSingleShield(ShieldEffect shield, int index, float remaining, float multiplier, Entity source, DamageType damageType)
    {
        float origToDeplete = multiplier > 0f ? shield.amount / multiplier : float.MaxValue;
        // the Stats window's Damage Blocked (Tommy, 2026-11-30): what a shield takes counts for the plant that gave it
        if (shield.source is Plant shieldGiver && shieldGiver.Stats != null) shieldGiver.Stats.damageBlocked += Mathf.Min(remaining, origToDeplete);
        if (remaining >= origToDeplete)
        {
            shield.OnAbsorbHit(source, damageType);
            remaining -= origToDeplete;
            OnShieldBreak(shield);
            shield.OnExpire();
            activeEffects.RemoveAt(index);
            _shieldJustExpired = true;
            return remaining;
        }
        shield.amount -= remaining * multiplier;
        shield.OnAbsorbHit(source, damageType);
        return 0f;
    }

    // STATUS EFFECTS

    public List<StatusEffect> activeEffects = new List<StatusEffect>();

    private static readonly DamageTag[] ReactionHitTags = { DamageTag.ElementalDebuff };

    // a copy of activeEffects to walk while the effects called may add or remove others, borrowed
    // from a shared pool: every hit and every new debuff made a new list. Damage can run again inside
    // the walk (Brittle's bonus hit), so each walk borrows its own copy
    private StatusEffect[] RentEffectSnapshot(out int count)
    {
        count = activeEffects.Count;
        StatusEffect[] copy = System.Buffers.ArrayPool<StatusEffect>.Shared.Rent(Mathf.Max(1, count));
        activeEffects.CopyTo(copy);
        return copy;
    }

    private static void ReturnEffectSnapshot(StatusEffect[] copy, int count)
    {
        System.Array.Clear(copy, 0, count);
        System.Buffers.ArrayPool<StatusEffect>.Shared.Return(copy);
    }
    private readonly List<StatusEffect> _tickSnapshot = new List<StatusEffect>();

    public virtual void ApplyEffect(StatusEffect effect)
    {
        // a landing effect starts its Botanical Alchemy count at 0 (an Echo Seed copy carries the old one's)
        effect.alchemyPayouts = 0;

        // a plant that can't target insects can't put a debuff or a primer on one either
        if (this is Insect && effect.source is Plant dormantSource && dormantSource.cannotTargetInsects
            && (effect.effectType == StatusEffect.Type.negative || effect.effectType == StatusEffect.Type.primer))
            return;

        // hard CC internal cooldown temporarily disabled
        /*
        // per-effect-type hard CC internal cooldown (see HardCrowdControl.InternalCooldownAfterExpiry)
        // - only rejects effect types that actually opt in (currently just Freeze), skill-sourced
        // hard CCs left at 0 are ungated here and rely on their own skill cooldown instead
        if (effect is HardCrowdControl hardCC && hardCC.InternalCooldownAfterExpiry > 0f
            && IsHardCCOnInternalCooldown(effect.GetType()))
            return;
        */

        // Hellebore Protection intercept: negative effects aimed at a shielded entity can be reflected (not the
        // level's climate, StatusEffect.climate)
        if (effect.effectType == StatusEffect.Type.negative && !effect.climate)
        {
            bool blocked = false;
            StatusEffect[] guards = RentEffectSnapshot(out int guardCount);
            try
            {
                for (int i = 0; i < guardCount && !blocked; i++)
                    blocked = guards[i].TryBlockNegativeEffect(effect);
            }
            finally { ReturnEffectSnapshot(guards, guardCount); }
            if (blocked) return;
        }

        // scale duration by source's given-duration stat and this entity's received-duration stat
        // (not a duration handed over as it is, see StatusEffect.durationIsFinal)
        if (effect.durationIsFinal) { }
        else if (effect.effectType == StatusEffect.Type.positive)
        {
            if (effect.source != null) effect.duration *= Mathf.Max(0f, 1f + effect.source.buffGivenDuration);
            effect.duration *= Mathf.Max(0f, 1f + buffReceivedDuration);
        }
        else if (effect.effectType == StatusEffect.Type.negative && !(effect is GerminateEffect))
        {
            if (effect.source != null) effect.duration *= Mathf.Max(0f, 1f + effect.source.debuffGivenDuration);
            effect.duration *= Mathf.Max(0f, 1f + debuffReceivedDuration);
        }

        // skill-tree assist credit: a debuff actually landing on an insect counts as an assist
        // just like dealing damage does (buffs/shields are credited live off activeEffects, and
        // heals off their own timed window - see Insect.RegisterAttacker and Plant.BuffSupporters)
        if (effect.effectType == StatusEffect.Type.negative && this is Insect debuffedInsect && effect.source is Plant debuffSource)
            debuffedInsect.RegisterAttacker(debuffSource);

        if (effect is ShieldEffect newShield)
        {
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                if (activeEffects[i].GetType() == effect.GetType() && activeEffects[i] is ShieldEffect existing)
                {
                    // sourceStackable shields from a different source coexist instead of merging;
                    // same-source (or non-stackable) shields still keep only the stronger one
                    if (effect.sourceStackable && !effect.SameGiver(existing))
                        continue;
                    if (newShield.amount <= existing.amount) return;
                    existing.OnExpire();
                    activeEffects.RemoveAt(i);
                    break;
                }
            }
        }
        else if (effect is IElementalAffinityEffect newElemental)
        {
            // unique per target: the instance with the higher elemental affinity wins, but any
            // attempted application refreshes the duration of whichever instance ends up active
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                if (activeEffects[i].GetType() == effect.GetType() && activeEffects[i] is IElementalAffinityEffect existingElemental)
                {
                    if (newElemental.AffinityPower >= existingElemental.AffinityPower)
                    {
                        effect.OnReapply(activeEffects[i]);
                        activeEffects[i].OnExpire();
                        activeEffects.RemoveAt(i);
                        break;
                    }
                    else
                    {
                        activeEffects[i].duration = effect.duration;
                        // a refresh: its Botanical Alchemy count starts again, and the plant that
                        // set the reaction off is paid for applying it
                        activeEffects[i].alchemyPayouts = 0;
                        if (effect.IsReaction) MulchManager.ReactionEvent(activeEffects[i], effect.source, transform.position);
                        if (effect.IsReaction && effect.source is Plant refresher && refresher.Stats != null) refresher.Stats.reactionsStarted++;
                        return;
                    }
                }
            }
        }
        else
        {
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                if (activeEffects[i].GetType() == effect.GetType())
                {
                    if (effect.sourceStackable && !effect.SameGiver(activeEffects[i]))
                        continue;
                    effect.OnReapply(activeEffects[i]);
                    activeEffects[i].OnExpire();
                    activeEffects.RemoveAt(i);
                    break;
                }
            }
        }

        activeEffects.Add(effect);
        effect.OnApply();
        // what Freeze, Frostbite, Fracture, Brittle, Steam, Sludge and Corrosion look like, wherever they come from
        ReactionLight.Applied(this, effect);
        // Discoveries: a reaction is found the first time it happens on an insect (Tommy, 2026-11-30)
        if (this is Insect) EncyclopediaFinds.EffectApplied(effect);
        // Botanical Alchemy: an elemental reaction landing pays the plant that set it off
        if (effect.IsReaction) MulchManager.ReactionEvent(effect, effect.source, transform.position);
        // the Stats window (PlantStats): reactions set off, primers put on insects
        if (effect.source is Plant giver && giver.Stats != null)
        {
            if (effect.IsReaction) giver.Stats.reactionsStarted++;
            if (effect is ElementalDebuff && this is Insect) giver.Stats.primersApplied++;
        }
        if (effect is ShieldEffect) UpdateHealthBar();
        OnEffectApplied?.Invoke(effect);
        if (effect is ShieldEffect acquiredShield)
            OnShieldAcquire?.Invoke(new EntityEventData { target = this, source = acquiredShield.source, position = transform.position, amount = acquiredShield.amount });
    }

    // a taunted attacker's attacks deal half damage. Retained (IronbarkAggroEffect) is a taunt underneath, so it keeps the
    // insect on its plant, but it doesn't weaken the attacks (Tommy, 2026-12-02)
    private static bool HasHalvingTaunt(Entity entity)
    {
        foreach (StatusEffect effect in entity.activeEffects)
            if (effect is TauntEffect && !(effect is IronbarkAggroEffect)) return true;
        return false;
    }

    public bool HasEffect<T>() where T : StatusEffect
    {
        foreach (StatusEffect effect in activeEffects)
        {
            if (effect is T)
            {
                return true;
            }
        }
        return false;
    }

    public int GetEffectLevel<T>() where T : StatusEffect
    {
        foreach (StatusEffect effect in activeEffects)
        {
            if (effect is T typedEffect)
            {
                return typedEffect.level;
            }
        }
        return 0; // no effect found
    }

    public T GetEffect<T>() where T : StatusEffect
    {
        foreach (StatusEffect effect in activeEffects)
        {
            if (effect is T typedEffect)
                return typedEffect;
        }
        return null;
    }

    // for sourceStackable effects where several instances of the same type can coexist (e.g.
    // Carrot's Psionic Mark - each Carrot hitting a target tracks its own stack independently)
    public T GetEffect<T>(Entity bySource) where T : StatusEffect
    {
        foreach (StatusEffect effect in activeEffects)
        {
            if (effect is T typedEffect && effect.source == bySource)
                return typedEffect;
        }
        return null;
    }

// tick effects of the status effect. starts at end of the list
// checks until head, if duration is under or equal to 0, executes isExpired
// and then removes it from the list
    private void TickEffects()
    {
        // snapshot so effects that add/remove other effects during OnTick/OnExpire
        // can't corrupt the iteration (indices shifting out of range). one reused list per entity:
        // a new array every frame for every plant and insect kept the garbage collector busy
        _tickSnapshot.Clear();
        _tickSnapshot.AddRange(activeEffects);
        for (int s = 0; s < _tickSnapshot.Count; s++)
        {
            StatusEffect effect = _tickSnapshot[s];
            if (!activeEffects.Contains(effect)) continue; // already removed this frame

            bool durationFrozen = debuffsFrozen && effect.effectType == StatusEffect.Type.negative;

            effect.OnTick(Time.deltaTime);
            if (!durationFrozen)
                effect.duration -= Time.deltaTime;

            if (effect.IsExpired() && activeEffects.Contains(effect))
            {
                effect.OnNaturalExpire();
                effect.OnExpire();
                activeEffects.Remove(effect);
                if (effect is ShieldEffect expiredShield)
                {
                    _shieldJustExpired = true;
                    OnShieldExpire?.Invoke(new EntityEventData { target = this, source = expiredShield.source, position = transform.position, amount = expiredShield.amount });
                }
            }
        }
    }

    // removing all debuffs
    public void RemoveAllDebuffs()
    {
        // start at end of the list then go leftwards
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (activeEffects[i].effectType == StatusEffect.Type.negative)
            {
                activeEffects[i].OnExpire();
                activeEffects.RemoveAt(i);
            }
        }
    }

    // remove one specific effect

    public void RemoveEffect<T>() where T : StatusEffect
    {
        for (int i = activeEffects.Count -1; i>=0 ; i--)
        {
            if (activeEffects[i] is T)
            {
                activeEffects[i].OnExpire();
                activeEffects.RemoveAt(i);
                return;
            }
        }
    }

    // for sourceStackable effects where several instances of the same type can coexist (e.g.
    // multiple Carrots' Psionic Bond on the same Shooter): removes only the one from bySource,
    // leaving every other source's instance untouched
    public void RemoveEffect<T>(Entity bySource) where T : StatusEffect
    {
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            if (activeEffects[i] is T && activeEffects[i].source == bySource)
            {
                activeEffects[i].OnExpire();
                activeEffects.RemoveAt(i);
                return;
            }
        }
    }
}
