using UnityEngine;
using System.Collections.Generic;

public class Zinnia : Aura
{
    private ZinniaData ZData => data as ZinniaData;
    [SerializeField] private GameObject fireBurstPrefab;
    [SerializeField] private float sunRadiusMultiplier = 2f;

    private readonly HashSet<Plant> _highlightedPlants = new HashSet<Plant>();
    // reused every frame by UpdateHighlights instead of a new set each time
    private readonly HashSet<Plant> _desiredHighlights = new HashSet<Plant>();

    private float FireDamageBonusBase => (ZData?.baseFireDamageBonus ?? 0f)   + (ZData?.path2FireDamageBonusPerLevel ?? 0.04f) * effectivePath2Level;
    private float FireDamageBonusMP   => (ZData?.basePassiveMultiplier ?? 0f) * magicPower / 100f;
    private float FireDamageBonus     => FireDamageBonusBase + FireDamageBonusMP;
    private float MagicPowerBonus     => (ZData?.baseMagicPowerBonus ?? 0f)   + (ZData?.path2MagicPowerBonusPerLevel ?? 5f)    * effectivePath2Level;
    private float EABonusAtMaxLevel   => IsPath2Maxed ? (ZData?.baseElementalAffinityBonus ?? 0.1f) : 0f;
    public  float AblazeBonusDamage   => (ZData?.baseDetonationMultiplier ?? 0.6f) * magicPower + (ZData?.baseDetonationFlat ?? 15f);
    public  float AblazeMaxHealthPercent => (ZData?.baseAblazeMaxHealthPercent ?? 0.03f) + (ZData?.path1AblazeMaxHealthPercentPerLevel ?? 0.01f) * effectivePath1Level;
    private int   SunIntensity        => (ZData?.baseSkillIntensity ?? 0) + (ZData?.path3SunIntensityPerLevel ?? 1) * effectivePath3Level;
    private float SunHeatingPerSecond => (ZData?.baseSunHeatingPerSecond ?? 1f) + (ZData?.path3HeatingPerLevel ?? 0.2f) * effectivePath3Level;

    // skill tree unlock ids
    public const string SmolderingCoreUnlock = "zinnia_smoldering_core";
    public const string SolarFlareUnlock     = "zinnia_solar_flare";
    public const string InstantSkillUnlock   = "zinnia_instant_skill";
    private const float SolarFlareAttackSpeedBonus = 0.3f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        Plant.OnPlantPlaced += HandlePlantPlaced;
        ApplyAuraToAllInRange();

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    private void HandlePlantPlaced(Plant plant)
    {
        if (!IsAlive) return;
        ApplyAuraToAllInRange();
    }

    public override void UpdateStats()
    {
        float path1ASBonus = IsPath1Maxed ? (ZData?.path1MaxAttackSpeedBonus ?? 0.4f) : 0f;
        // Solar Flare (skill tree): bonus Attack Speed while her own Artificial Sun is up
        // (ActivateSkill applies the effect to herself, same self-targeting IceBeamEffect/
        // RainExposedEffect use elsewhere for "while skill is active" checks)
        bool solarFlareActive = HasEffect<ArtificialSunEffect>() && SkillTreeManager.HasUnlock(this, SolarFlareUnlock);
        float solarFlareBonus = solarFlareActive ? SolarFlareAttackSpeedBonus : 0f;
        attackSpeedTotalMultiplier += path1ASBonus + solarFlareBonus;
        base.UpdateStats();
        attackSpeedTotalMultiplier -= path1ASBonus + solarFlareBonus;
    }

    protected override void Update()
    {
        base.Update();

        if (attackCooldownTimer < attackCooldown)
            attackCooldownTimer += Time.deltaTime;
        else if (!IsStunned && !IsChanneling && (HasInsectsInRange() || HasPlantsInRange()))
            Attack();

        UpdateHighlights();
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the sun conjured at her own spot, worth the insects within
    // reach of the plants it would cover (every plant inside ArtificialSunRadius, herself too), each insect counted once.
    // a plant there has to see the insect past obstacles itself (Tommy, 2026-12-24: obstacles count, lobbers aside), not
    // her. 2 (ZinniaData.autoCastMinScore 2)
    public override AutoCastPlan PlanAutoCast()
    {
        float radius = ArtificialSunRadius, score = 0f;
        foreach (Insect insect in Insect.allInsects)
        {
            foreach (Plant plant in Plant.allPlants)
            {
                if (plant == null || !plant.IsAlive) continue;
                if (Vector2.Distance(transform.position, plant.transform.position) > radius) continue;
                if (!AutoCastAim.Hittable(insect, plant) || !plant.CanReachInsect(insect)) continue;
                score += AutoCastAim.Score(insect);
                break;
            }
        }
        return score > 0f ? AutoCastPlan.Now(score, ActivateSkill) : default;
    }

    protected override void Attack()
    {
        base.Attack();
        if (fireBurstPrefab != null)
        {
            GameObject burst = Instantiate(fireBurstPrefab, transform.position, Quaternion.identity);
            ParticleSystem ps = burst.GetComponent<ParticleSystem>();
            if (ps != null)
            {
                const float lifetime = 0.25f;

                var main = ps.main;
                main.startLifetime = lifetime;
                main.startSpeed = new ParticleSystem.MinMaxCurve(
                    attackRange * 0.7f / lifetime,
                    attackRange        / lifetime);

                var lvol = ps.limitVelocityOverLifetime;
                lvol.enabled = true;
                lvol.separateAxes = false;
                lvol.dampen = 0.4f;
                // the curve and the fade never change, so they are built once and shared by every
                // zinnia (the particle system copies them when they are assigned)
                if (_burstLimitCurve == null)
                {
                    _burstLimitCurve = new AnimationCurve(
                        new Keyframe(0f,   1f, 0f, 0f),
                        new Keyframe(0.5f, 1f, 0f, 0f),
                        new Keyframe(1f,   0f, 0f, 0f)
                    );
                }
                lvol.limit = new ParticleSystem.MinMaxCurve(attackRange / lifetime, _burstLimitCurve);

                var col = ps.colorOverLifetime;
                col.enabled = true;
                if (_burstFade == null)
                {
                    _burstFade = new Gradient();
                    _burstFade.SetKeys(
                        new GradientColorKey[] {
                            new GradientColorKey(Color.white, 0f),
                            new GradientColorKey(Color.white, 1f)
                        },
                        new GradientAlphaKey[] {
                            new GradientAlphaKey(1f, 0f),
                            new GradientAlphaKey(1f, 0.5f),
                            new GradientAlphaKey(0f, 1f)
                        }
                    );
                }
                col.color = new ParticleSystem.MinMaxGradient(_burstFade);
            }
        }
        // Smoldering Core (skill tree): bonus damage against Ice-elemental insects specifically
        bool smolderingCore = SkillTreeManager.HasUnlock(this, SmolderingCoreUnlock);
        List<Insect> insects = GetInsectsInRange();
        foreach (Insect insect in insects)
        {
            float dmg = (smolderingCore && insect.attackElementalType == ElementalType.Ice) ? attackDamage * 1.5f : attackDamage;
            insect.Damage(dmg, damageType, elementalType, this, true, AttackTags);
        }

        List<Plant> plants = GetPlantsInRange();
        foreach (Plant plant in plants)
        {
            plant.ApplyEffect(new AblazeEffect(plant, 8f, 1, this, AblazeBonusDamage, AblazeMaxHealthPercent));
        }
    }

    // shared by every hit instead of a new tag array per insect, nothing writes into it
    private static readonly DamageTag[] AttackTags = { DamageTag.AoE, DamageTag.Attack };
    private static AnimationCurve _burstLimitCurve;
    private static Gradient _burstFade;

    // one list, filled again on every attack instead of a new list each time
    private readonly List<Plant> _plantsInRange = new List<Plant>();

    private List<Plant> GetPlantsInRange()
    {
        _plantsInRange.Clear();
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || plant == this) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                _plantsInRange.Add(plant);
        }
        return _plantsInRange;
    }

    private bool HasPlantsInRange()
    {
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || plant == this) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                return true;
        }
        return false;
    }

    // applied once on placement, on a Path2 upgrade, or whenever any new plant appears on the
    // field (via Plant.OnPlantPlaced) — not re-scanned every tick. removal is handled entirely
    // by ZinniaAuraEffect itself (PlantAuraBuffEffect base)
    private void ApplyAuraToAllInRange()
    {
        foreach (Plant plant in new List<Plant>(Plant.allPlants))
        {
            if (plant == null || !plant.IsAlive) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) > attackRange) continue;
            plant.ApplyEffect(new ZinniaAuraEffect(plant, 1, this, attackRange, FireDamageBonus, MagicPowerBonus, EABonusAtMaxLevel));
        }
    }

    private void UpdateHighlights()
    {
        bool isSelected = IsSelected;

        // nothing to show and nothing shown, so there is nothing to add or clear
        if (!isSelected && _highlightedPlants.Count == 0) return;

        HashSet<Plant> desired = _desiredHighlights;
        desired.Clear();
        if (isSelected)
        {
            foreach (Plant plant in Plant.allPlants)
            {
                if (plant == null) continue;
                if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                    desired.Add(plant);
            }
        }

        foreach (Plant p in _highlightedPlants)
            if (p != null && !desired.Contains(p)) p.ClearHighlight();

        foreach (Plant p in desired)
            p.SetHighlight(Color.green);

        _highlightedPlants.Clear();
        foreach (Plant p in desired)
            _highlightedPlants.Add(p);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Plant.OnPlantPlaced -= HandlePlantPlaced;
        foreach (Plant p in _highlightedPlants)
            if (p != null) p.ClearHighlight();
    }

    // lightEmissionRangeMultiplier is applied here directly rather than through lightEmissionRange
    // itself, since that stat scales off baseLightEmissionRange (0 for Zinnia) and would otherwise
    // always multiply out to zero regardless of any Illumination Range Multiplier fertilizer roll
    private float ArtificialSunRadius => (attackRange * sunRadiusMultiplier + lightEmissionRange) * (1f + lightEmissionRangeMultiplier);

    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        skillCooldownTimer = skillCooldown;
        ApplyEffect(new ArtificialSunEffect(this, skillDuration, this, ArtificialSunRadius, SunIntensity, LightIntensity, SunHeatingPerSecond, IsPath3Maxed));
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackSpeed = data.baseAttackSpeed + (ZData?.path1AttackSpeedPerLevel ?? 0.08f) * level;
        baseAttackRange = data.baseAttackRange + (ZData?.path1AttackRangePerLevel ?? 0.15f) * level;
    }

    public override void OnPath2Upgrade(int level) => ApplyAuraToAllInRange();

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (ZData?.path3SkillDurationPerLevel ?? 2f) * level;
    }

    public override string GetName() => TitleName("orange");

    public override string GetDescription() =>
        $"The {GetName()} ignites the battlefield with fiery synergy, burning nearby insects and marking nearby plants with <color=orange><b>Ablaze</b></color>, empowering them with fire and magic.";

    public override string GetPath1Description(bool details = false)
    {
        float aspl  = ZData?.path1AttackSpeedPerLevel ?? 0.08f;
        float arpl  = ZData?.path1AttackRangePerLevel ?? 0.15f;
        float maxAS = ZData?.path1MaxAttackSpeedBonus ?? 0.4f;
        float ablazepl = ZData?.path1AblazeMaxHealthPercentPerLevel ?? 0.01f;
        string desc = details
            ? $"Releases fiery sparks dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)} to all insects in range. Nearby plants instead take no damage and are marked with <color=orange><b>Ablaze</b></color>, causing their next projectile attack to deal <color=orange><b>[({ZData?.baseDetonationFlat ?? 15f:F0}) + ({(ZData?.baseDetonationMultiplier ?? 0.6f) * 100f:F0}% <color=#FFB6C1>Magic Power</color>)]</b></color> + <color=orange><b>[({(ZData?.baseAblazeMaxHealthPercent ?? 0.03f) * 100f:F0}%) + ({ablazepl * 100f:0.#}%/Lvl.)]</b></color> of the target's Max Health as bonus <color=orange><b>Fire</b></color> <color=#FFB6C1><b>Magic</b></color> damage."
            : $"Releases fiery sparks dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} to all insects in range. Nearby plants instead take no damage and are marked with <color=orange><b>Ablaze</b></color>, causing their next projectile attack to deal <color=orange><b>{AblazeBonusDamage:F0}</b></color> + <color=orange><b>{AblazeMaxHealthPercent * 100f:0.#}%</b></color> of the target's Max Health as bonus <color=orange><b>Fire</b></color> <color=#FFB6C1><b>Magic</b></color> damage.";
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=green><b>Attack Range</b></color> by <color=green><b>{arpl:F2}</b></color> per level. [<color=green><b>+{arpl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=orange><b>Ablaze</b></color> Max Health damage by <color=green><b>{ablazepl * 100f:F1}%</b></color> per level. [<color=green><b>+{ablazepl * effectivePath1Level * 100f:F1}%</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Increases {GetName()}'s own <color=green><b>Attack Speed</b></color> by <color=green><b>{maxAS * 100f:F0}%</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float fdpl   = ZData?.path2FireDamageBonusPerLevel ?? 0.04f;
        float mppl   = ZData?.path2MagicPowerBonusPerLevel ?? 5f;
        float fdMult = ZData?.basePassiveMultiplier ?? 0f;
        float eaBon  = ZData?.baseElementalAffinityBonus ?? 0.1f;
        string desc = details
            ? $"Plants within her attack radius gain <color=orange><b>Zinnia's Warmth</b></color>, increasing <color=orange><b>Fire Damage</b></color> by <color=green><b>[({(ZData?.baseFireDamageBonus ?? 0f) * 100f:F0}%) + ({fdpl * 100f:F0}%/Lvl.) + <color=#FFB6C1>{fdMult * 100f:F0}% Magic Power</color>]</b></color> and <color=#FFB6C1><b>Magic Power</b></color> by <color=green><b>[({(ZData?.baseMagicPowerBonus ?? 0f):F0}) + ({mppl:F0}/Lvl.)]</b></color>."
            : $"Plants within her attack radius gain <color=orange><b>Zinnia's Warmth</b></color>, increasing <color=orange><b>Fire Damage</b></color> by <color=green><b>{FireDamageBonusBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{FireDamageBonusMP * 100f:F0}%</b></color>] and <color=#FFB6C1><b>Magic Power</b></color> by <color=green><b>{MagicPowerBonus:F0}</b></color>.";
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=orange><b>Fire Damage</b></color> bonus by <color=green><b>{fdpl * 100f:F0}%</b></color> per level. [<color=green><b>+{fdpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase <color=#FFB6C1><b>Magic Power</b></color> bonus by <color=green><b>{mppl:F0}</b></color> per level. [<color=green><b>+{mppl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Plants affected by <color=orange><b>Zinnia's Warmth</b></color> also gain <color=green><b>{eaBon * 100f:F0}% Elemental Affinity</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float durpl = ZData?.path3SkillDurationPerLevel ?? 2f;
        int   sipl  = ZData?.path3SunIntensityPerLevel ?? 1;
        float baseHeat = ZData?.baseSunHeatingPerSecond ?? 1f;
        float heatpl   = ZData?.path3HeatingPerLevel    ?? 0.2f;
        string desc = details
            ? $"Gather energy from within to conjure an <color=orange><b>Artificial Sun</b></color> that shines within a radius of <color=green><b>{ArtificialSunRadius:F1}</b></color> for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> seconds. Plants illuminated by the sunlight receive the effects of being <color=green><b>Exposed to Sunlight</b></color> at intensity <color=green><b>[({ZData?.baseSkillIntensity ?? 0}) + ({sipl}/Lvl.)]</b></color>. The <color=orange><b>Artificial Sun</b></color> also emits heat, warming up plants for <color=green><b>[({baseHeat:F1}) + ({heatpl:F1}/Lvl.)]</b></color> per second."
            : GetSkillDesription();
        string exposureBreakdown = details
            ? $"<color=green><b>[Exposed to Sunlight]</b></color>: Increase <color=orange><b>Fire Damage</b></color> by <color=green><b>{SunlightExposedEffect.baseBonus * 100f:F0}% + {SunlightExposedEffect.bonusPerLevel * 100f:F0}%</b></color> per level of intensity. Decrease <color=#4FC3F7><b>Water Damage</b></color> by <color=green><b>{SunlightExposedEffect.baseBonus * 100f:F0}% + {SunlightExposedEffect.bonusPerLevel * 100f:F0}%</b></color> per level of intensity.\n\n"
            : "";
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               exposureBreakdown +
               $"Increase <color=orange><b>Artificial Sun</b></color> lifetime by <color=green><b>{durpl:F0}</b></color> seconds per level. [<color=green><b>+{durpl * effectivePath3Level:F0}s</b></color>]\n\n" +
               $"Increase intensity by <color=green><b>{sipl}</b></color> per level. [<color=green><b>{SunIntensity}</b></color>]\n\n" +
               $"Increase warming by <color=green><b>{heatpl:F1}</b></color> per second per level. [<color=green><b>+{heatpl * effectivePath3Level:F1}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"<color=orange><b>Fire</b></color> plants illuminated by the <color=orange><b>Artificial Sun</b></color> benefit from an additional <color=green><b>Passive</b></color> level bonus.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetAttackDescription() =>
        $"Releases fiery sparks dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} to all insects in range. Nearby plants take no damage and are instead marked with <color=orange><b>Ablaze</b></color>.";

    public override string GetPassiveDescription() =>
        $"Plants within her radius gain <color=orange><b>Zinnia's Warmth</b></color>: <color=orange><b>+{FireDamageBonusBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{FireDamageBonusMP * 100f:F0}%</b></color>] Fire Damage, <color=#FFB6C1><b>+{MagicPowerBonus:F0}</b></color> Magic Power.";

    public override string GetSkillDesription() =>
        $"Gather energy from within to conjure an <color=orange><b>Artificial Sun</b></color> that shines within a radius of <color=green><b>{ArtificialSunRadius:F1}</b></color> for <color=green><b>{skillDuration:F0}</b></color> seconds. Plants illuminated by the sunlight receive the effects of being <color=green><b>Exposed to Sunlight</b></color> at intensity <color=green><b>{SunIntensity}</b></color>. The <color=orange><b>Artificial Sun</b></color> also emits heat, warming up plants for <color=green><b>{SunHeatingPerSecond:F1}</b></color> per second.";
}
