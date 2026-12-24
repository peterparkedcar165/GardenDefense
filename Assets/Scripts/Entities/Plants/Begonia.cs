using UnityEngine;
using System.Collections.Generic;

public class Begonia : Aura
{
    private readonly HashSet<Plant> _highlightedPlants = new HashSet<Plant>();
    // reused every frame by UpdateHighlights instead of a new set each time
    private readonly HashSet<Plant> _desiredHighlights = new HashSet<Plant>();

    private BegoniaData BData => data as BegoniaData;

    // Attack: her flowers tick independently of the generic attackSpeed/attackCooldown cycle -
    // she has no single target, so there's nothing for that cycle to drive here
    private float _flowerTickTimer;
    private const float FlowerTickInterval = 0.1f;
    // short buffer so BegoniaFlowersEffect naturally lapses shortly after an insect leaves range,
    // instead of needing to be manually removed - same trick Saguaro's taunt pulse uses
    private const float FlowerEffectRefreshDuration = 0.35f;

    private float WaterCooldownReduction => (BData?.baseWaterCooldownReduction ?? 2f) + (BData?.path1CooldownReductionPerLevel ?? 0.6f) * effectivePath1Level;
    // base kit: insects in her flowers lose grass resistance, growing with her attack path. grassResistanceShredAdder is
    // Plant Growth's Softening Mist, 0.02 a level (Tommy, 2026-12-01, who calls her flowers her mist;
    // PlantStatApplier.GrassResistanceShredFlat)
    public float grassResistanceShredAdder;
    private float GrassResistanceShredAmount => (BData?.baseGrassResistanceShred ?? 0.12f) + (BData?.path1GrassResistanceShredPerLevel ?? 0.04f) * effectivePath1Level + grassResistanceShredAdder;
    // her Water primer lasts the insect's usual primer duration plus this, growing with her attack path
    private float WaterPrimerDurationBonus => (BData?.path1WaterPrimerDurationPerLevel ?? 1f) * effectivePath1Level;

    // attack path max bonus: a reaction her own primer sets off is credited to whoever applied
    // the first primer (see WaterPrimer), so it runs on that plant's stats instead of hers
    public bool YieldsReactionSource => IsPath1Maxed;

    // unaffected by darkness - her flower field and Blessing aura already scan via
    // GetInsectsInRange/distance checks rather than CanReachInsect, so they were never actually
    // mechanically halved at night, but this keeps her fully exempt (and drops the misleading
    // half-range dark circle indicator) in case anything else ever calls CanReachInsect on her
    public override bool ShowDarkCircle => false;
    public override bool IsValidNightTarget(Insect insect, float distance) => !cannotTargetInsects;

    // skill tree node unlock ids
    public const string InstantSkillUnlock      = "begonia_instant_skill";
    public const string BloomingAffinityUnlock  = "begonia_blooming_affinity";
    public const string BloomingVigorUnlock     = "begonia_blooming_vigor";
    public const string FertileWatersUnlock     = "begonia_fertile_waters";
    public const string RebloomUnlock           = "begonia_rebloom";

    // passive: her own base elemental affinity and grass damage (passive levels plus magic power)
    private float ElementalAffinityBonusBase => (BData?.baseElementalAffinityBonus ?? 0.24f) + (BData?.path2ElementalAffinityPerLevel ?? 0.08f) * effectivePath2Level;
    private float ElementalAffinityBonusMP   => (BData?.basePassiveMultiplier ?? 0f) * magicPower / 100f;
    private float ElementalAffinityBonus     => ElementalAffinityBonusBase + ElementalAffinityBonusMP;

    private float GrassDamageBonusBase => (BData?.baseGrassDamageBonus ?? 0.2f) + (BData?.path2GrassDamagePerLevel ?? 0.04f) * effectivePath2Level;
    private float GrassDamageBonusMP   => (BData?.basePassiveMultiplier ?? 0f) * magicPower / 100f;
    private float GrassDamageBonus     => GrassDamageBonusBase + GrassDamageBonusMP;

    // Begonia's Blessing gives other plants a share of her own current totals (85% +5% per passive
    // level), so anything that raises hers (fertilizers, skill nodes, blossoming) raises theirs too.
    // she is never affected by her own blessing, germinate bonuses included
    private float BlessingShare       => (BData?.baseBlessingShare ?? 0.85f) + (BData?.path2BlessingSharePerLevel ?? 0.05f) * effectivePath2Level;
    private float BlessingAffinity    => BlessingShare * elementalAffinity;
    private float BlessingGrassDamage => BlessingShare * grassDamage;
    // what the blessing currently on the field was built with, to reapply it only when hers change
    private float _grantedAffinity = float.NaN;
    private float _grantedGrass    = float.NaN;
    private const float BlessingRefreshThreshold = 0.0005f;

    private float GerminateSpeedupBonus => (BData?.baseGerminateSpeedup ?? 0.5f) + (BData?.path2GerminateSpeedupPerLevel ?? 0.1f) * effectivePath2Level;

    private float AttackSpeedBonusBase => (BData?.baseAttackSpeedBonus ?? 0f) + (BData?.path3AttackSpeedBonusPerLevel ?? 0.04f) * effectivePath3Level;
    private float AttackSpeedBonusMP   => (BData?.baseSkillMultiplier ?? 0f) * magicPower / 100f;
    private float AttackSpeedBonus     => AttackSpeedBonusBase + AttackSpeedBonusMP;

    private float PrimerCooldownReduction =>
        (BData?.basePrimerCooldownReduction ?? 0.5f) + (BData?.path3PrimerCooldownReductionPerLevel ?? 0.1f) * effectivePath3Level
        + (SkillTreeManager.HasUnlock(this, FertileWatersUnlock) ? 0.5f : 0f);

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

    // same reasoning as Calendula's own override - highground changes attackRange (the number
    // itself recomputes every frame regardless), but the actual Blessing grant to everyone
    // currently in range only runs on specific events, so it needs its own rescan here too
    protected override void OnHighgroundBonusChanged() => ApplyAuraToAllInRange();

    public override void UpdateStats()
    {
        // her passive sets her own base values fresh every frame (nothing accumulates), and as
        // base values anything that multiplies those stats scales them too
        if (data != null)
        {
            baseelementalAffinity = data.baseelementalAffinity + ElementalAffinityBonus;
            baseGrassDamage       = data.baseGrassDamage + GrassDamageBonus;
        }
        base.UpdateStats();
    }

    protected override void Update()
    {
        base.Update();
        UpdateHighlights();
        UpdateRangeGlitter();

        if (float.IsNaN(_grantedAffinity)
            || Mathf.Abs(BlessingAffinity - _grantedAffinity) > BlessingRefreshThreshold
            || Mathf.Abs(BlessingGrassDamage - _grantedGrass) > BlessingRefreshThreshold)
            ApplyAuraToAllInRange();

        _flowerTickTimer += Time.deltaTime;
        if (_flowerTickTimer >= FlowerTickInterval)
        {
            _flowerTickTimer -= FlowerTickInterval;
            TickFlowers();
        }
    }

    // every tick: refresh (or apply) the standing-in-her-flowers debuff on every insect in range,
    // and reprime with Water if that insect's (now-shortened) internal cooldown has lapsed
    private void TickFlowers()
    {
        float reduction = WaterCooldownReduction;
        float shred = GrassResistanceShredAmount;

        foreach (Insect insect in GetInsectsInRange())
        {
            BegoniaFlowersEffect existing = insect.GetEffect<BegoniaFlowersEffect>();
            if (existing != null)
            {
                existing.duration = FlowerEffectRefreshDuration;
                // keeps the shred and cooldown reduction live, so an insect already standing in
                // her flowers picks up a new attack path level right away
                existing.UpdateValues(reduction, shred);
            }
            else
                insect.ApplyEffect(new BegoniaFlowersEffect(insect, FlowerEffectRefreshDuration, this, reduction, shred));

            if (insect.waterInternalCooldown <= 0f)
            {
                insect.waterInternalCooldown = insect.ElementInternalCooldown(insect.waterInternalCooldownAdder, insect.waterInternalCooldownMultiplier);
                insect.ApplyEffect(new WaterPrimer(insect, insect.elementalDebuffDuration + WaterPrimerDurationBonus, 1, this));
            }
        }
    }

    // applied once on placement, on a Path2 upgrade, or whenever any new plant appears on the
    // field (via Plant.OnPlantPlaced) — not re-scanned every tick. removal is handled entirely
    // by BegoniaBlessingEffect itself (PlantAuraBuffEffect base)
    private void ApplyAuraToAllInRange()
    {
        bool grantsGerminateCrit = path2Level >= Plant.absoluteLevelCap;
        _grantedAffinity = BlessingAffinity;
        _grantedGrass    = BlessingGrassDamage;
        foreach (Plant plant in new List<Plant>(Plant.allPlants))
        {
            if (plant == null || !plant.IsAlive) continue;
            if (plant == this) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) > attackRange) continue;
            plant.ApplyEffect(new BegoniaBlessingEffect(plant, 1, this, attackRange,
                _grantedAffinity, _grantedGrass, grantsGerminateCrit, GerminateSpeedupBonus));
        }
    }

    // immediate, self-centered: no more "click a point on the field" step. plants within her
    // attack range (the same range her passive aura already uses) are granted Blossoming
    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        skillCooldownTimer = skillCooldown;

        // Blooming Affinity/Vigor (skill tree): a snapshot of her own current Begonia's Blessing
        // bonus, granted directly to Blossoming's targets - zero (no-op) when the matching
        // unlock isn't picked
        float blossomAffinityBonus = SkillTreeManager.HasUnlock(this, BloomingAffinityUnlock) ? BlessingAffinity    : 0f;
        float blossomGrassBonus    = SkillTreeManager.HasUnlock(this, BloomingVigorUnlock)    ? BlessingGrassDamage : 0f;

        foreach (Plant plant in new List<Plant>(Plant.allPlants))
        {
            if (plant == null || !plant.IsAlive) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                plant.ApplyEffect(new BlossomingEffect(plant, skillDuration, effectivePath3Level + 1, this, AttackSpeedBonus, PrimerCooldownReduction,
                    blossomAffinityBonus, blossomGrassBonus));
        }
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt). the prompt's rule picks the spot covering the most plants in
    // combat, but Blossoming has no spot any more: it is cast round her, on every plant within her range. so it goes off
    // when enough of the plants it would cover are in the fight (AutoCastAim.InCombat), herself among them; each counts 1.
    // 2 plants (BegoniaData.autoCastMinScore 2)
    public override AutoCastPlan PlanAutoCast()
    {
        float fighting = 0f;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            if (Vector2.Distance(transform.position, plant.transform.position) > attackRange) continue;
            if (AutoCastAim.InCombat(plant)) fighting += 1f;
        }
        return fighting > 0f ? AutoCastPlan.Now(fighting, ActivateSkill) : default;
    }

    private void UpdateHighlights()
    {
        bool isSelected = IsSelected;

        // nothing to show and nothing shown, so there is nothing to add or clear
        if (!isSelected && _highlightedPlants.Count == 0) return;

        HashSet<Plant> desired = _desiredHighlights;
        desired.Clear();
        Color highlightColor = Color.green;

        if (isSelected)
        {
            foreach (Plant plant in Plant.allPlants)
            {
                if (plant == null) continue;
                if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                    desired.Add(plant);
            }
            highlightColor = Color.green;
        }

        foreach (Plant p in _highlightedPlants)
            if (p != null && !desired.Contains(p)) p.ClearHighlight();

        foreach (Plant p in desired)
            p.SetHighlight(highlightColor);

        _highlightedPlants.Clear();
        foreach (Plant p in desired)
            _highlightedPlants.Add(p);
    }

    // water coloured glints rising and fading all over her attack range while she isn't selected,
    // marking it (Tommy, 2026-11-22). selected, her range circle shows instead and the glints left
    // fade out. made in code like the ground mulches' glitter, numbers on BegoniaData
    private ParticleSystem _rangeGlitter;
    private bool _rangeGlitterTried;
    private float _rangeGlitterRadius = -1f;

    private void UpdateRangeGlitter()
    {
        if (_rangeGlitter == null && !BuildRangeGlitter()) return;
        if (Mathf.Abs(attackRange - _rangeGlitterRadius) > 0.001f) FitRangeGlitter();

        // keeps going while she's selected too (Tommy, 2026-11-22)
        bool show = IsAlive;
        if (show && !_rangeGlitter.isEmitting) _rangeGlitter.Play();
        else if (!show && _rangeGlitter.isEmitting) _rangeGlitter.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private bool BuildRangeGlitter()
    {
        if (_rangeGlitterTried) return false;
        _rangeGlitterTried = true;
        BegoniaData d = BData;
        if (d == null) return false;

        Material material = d.rangeGlitterMaterial;
        if (material == null)
        {
            MulchRegistry registry = MulchIcon.Registry;
            if (registry != null) material = registry.glitterMaterial;
        }
        if (material == null) return false;

        GameObject go = new GameObject("RangeGlitter");
        go.transform.SetParent(transform, false);
        _rangeGlitter = go.AddComponent<ParticleSystem>();
        _rangeGlitter.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = _rangeGlitter.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(d.rangeGlitterLifetime.x, Mathf.Max(d.rangeGlitterLifetime.x, d.rangeGlitterLifetime.y));
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(d.rangeGlitterSize.x, Mathf.Max(d.rangeGlitterSize.x, d.rangeGlitterSize.y));
        main.startColor = new ParticleSystem.MinMaxGradient(d.rangeGlitterColorA, d.rangeGlitterColorB);
        main.startRotation = 0f;
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // her own scale never shrinks the disc, it stays exactly her range
        main.scalingMode = ParticleSystemScalingMode.Local;

        // spread over the whole disc of her range, around the same point her range is measured from
        ParticleSystem.ShapeModule shape = _rangeGlitter.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radiusThickness = 1f;
        shape.arc = 360f;

        ParticleSystem.VelocityOverLifetimeModule velocity = _rangeGlitter.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
        velocity.y = new ParticleSystem.MinMaxCurve(d.rangeGlitterRiseSpeed.x, Mathf.Max(d.rangeGlitterRiseSpeed.x, d.rangeGlitterRiseSpeed.y));
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // each glint appears quickly, rises, then fades to nothing
        ParticleSystem.ColorOverLifetimeModule color = _rangeGlitter.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        // drawn where her range circle is (Plants layer, just under the plants)
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = "Plants";
        renderer.sortingOrder = -1;
        // sorted on its own, so it stays over the tree tops when she stands behind them
        SortOnItsOwn(go.transform);
        return true;
    }

    // the disc follows her range, and the rate follows its area so a bigger range isn't sparser
    private void FitRangeGlitter()
    {
        BegoniaData d = BData;
        _rangeGlitterRadius = attackRange;
        float radius = Mathf.Max(0.01f, attackRange);
        float rate = Mathf.Max(0f, d != null ? d.rangeGlitterDensity : 0.8f) * Mathf.PI * radius * radius;
        float longest = d != null ? Mathf.Max(d.rangeGlitterLifetime.x, d.rangeGlitterLifetime.y) : 1.6f;

        ParticleSystem.ShapeModule shape = _rangeGlitter.shape;
        shape.radius = radius;
        ParticleSystem.EmissionModule emission = _rangeGlitter.emission;
        emission.rateOverTime = rate;
        ParticleSystem.MainModule main = _rangeGlitter.main;
        main.maxParticles = Mathf.Clamp(Mathf.CeilToInt(rate * longest * 1.5f) + 4, 8, 500);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Plant.OnPlantPlaced -= HandlePlantPlaced;
        foreach (Plant p in _highlightedPlants)
            if (p != null) p.ClearHighlight();
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackRange = data.baseAttackRange + (BData?.path1AttackRangePerLevel ?? 0.2f) * level;
        ApplyAuraToAllInRange();
    }

    public override void OnPath2Upgrade(int level) => ApplyAuraToAllInRange();

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (BData?.path3SkillDurationPerLevel ?? 1f) * level;
    }

    public override string GetName() => TitleName("#4FC3F7");
    public override string GetDescription() =>
        $"Exiled from [insert evil land], {GetName()}'s censer covers the area in magical water vapor, allowing for various ailments on her foes. She may also come in aid to her allies through numerous buffs.";

    public override string GetPath1Description(bool details = false)
    {
        float rangepl = BData?.path1AttackRangePerLevel ?? 0.2f;
        float cdrpl   = BData?.path1CooldownReductionPerLevel ?? 0.6f;
        float shredpl = BData?.path1GrassResistanceShredPerLevel ?? 0.04f;
        float durpl   = BData?.path1WaterPrimerDurationPerLevel ?? 1f;
        string desc = details
            ? $"{GetName()} releases a mystical vapor with her censer, applying <color=#4FC3F7><b>Water</b></color> primer to insects that come in contact with the mist with <color=green><b>[({(BData?.baseWaterCooldownReduction ?? 2f):F1}s) + ({cdrpl:F1}s/Lvl.)]</b></color> reduced internal cooldown. Insects caught in the mist have <color=green><b>[({(BData?.baseGrassResistanceShred ?? 0.12f) * 100f:F0}%) + ({shredpl * 100f:F0}%/Lvl.)]</b></color> reduced <color=green><b>Grass Resistance</b></color>."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:F2}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=#4FC3F7><b>Water</b></color> internal cooldown reduction by <color=green><b>{cdrpl:F1}s</b></color> per level. [<color=green><b>+{cdrpl * effectivePath1Level:F1}s</b></color>]\n\n" +
               $"Increase <color=green><b>Grass Resistance</b></color> reduction by <color=green><b>{shredpl * 100f:F0}%</b></color> per level. [<color=green><b>+{shredpl * effectivePath1Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase <color=#4FC3F7><b>Water</b></color> Primer duration by <color=green><b>{durpl:0.#}s</b></color> per level. [<color=green><b>+{durpl * effectivePath1Level:0.#}s</b></color>]\n\n" +
               $"{Level5Section(path1Level, "When her <color=#4FC3F7><b>Water</b></color> primer sets off a reaction, the reaction is credited to whoever applied the first primer, using that plant's stats instead of hers.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float eapl = BData?.path2ElementalAffinityPerLevel ?? 0.08f;
        float gdpl = BData?.path2GrassDamagePerLevel ?? 0.04f;
        float gspl = BData?.path2GerminateSpeedupPerLevel ?? 0.1f;
        float sharepl = BData?.path2BlessingSharePerLevel ?? 0.05f;
        float mpMult = BData?.basePassiveMultiplier ?? 0f;
        string desc = details
            ? $"{GetName()} gains <color=green><b>[({(BData?.baseElementalAffinityBonus ?? 0.24f) * 100f:F0}%) + ({eapl * 100f:F0}%/Lvl.) + <color=#FFB6C1>{mpMult * 100f:F0}% Magic Power</color>]</b></color> base <color=green><b>Elemental Affinity</b></color> and <color=green><b>[({(BData?.baseGrassDamageBonus ?? 0.2f) * 100f:F0}%) + ({gdpl * 100f:F0}%/Lvl.) + <color=#FFB6C1>{mpMult * 100f:F0}% Magic Power</color>]</b></color> base <color=green><b>Grass Damage</b></color>.\n\n" +
              $"Plants within her mist are granted <color=#4FC3F7><b>Blooming Vapor</b></color>, increasing their <color=green><b>Elemental Affinity</b></color> and <color=green><b>Grass Damage</b></color> by <color=green><b>[({(BData?.baseBlessingShare ?? 0.85f) * 100f:F0}%) + ({sharepl * 100f:F0}%/Lvl.)]</b></color> of her own, and making their <color=green><b>Germinate</b></color> triggers detonate <color=green><b>[({(BData?.baseGerminateSpeedup ?? 0.5f):F1}s) + ({gspl:F1}s/Lvl.)]</b></color> earlier."
            : GetPassiveDescription();
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase her base <color=green><b>Elemental Affinity</b></color> by <color=green><b>{eapl * 100f:F0}%</b></color> per level. [<color=green><b>+{eapl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase her base <color=green><b>Grass Damage</b></color> by <color=green><b>{gdpl * 100f:F0}%</b></color> per level. [<color=green><b>+{gdpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the <color=#4FC3F7><b>Blooming Vapor</b></color> share by <color=green><b>{sharepl * 100f:F0}%</b></color> per level. [<color=green><b>+{sharepl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase <color=green><b>Germinate</b></color> speedup by <color=green><b>{gspl:F1}s</b></color> per level. [<color=green><b>+{gspl * effectivePath2Level:F1}s</b></color>]\n\n" +
               $"{Level5Section(path2Level, "<color=#4FC3F7><b>Blooming Vapor</b></color> allows <color=green><b>Germinate</b></color> triggers to critically strike.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float aspl     = BData?.path3AttackSpeedBonusPerLevel  ?? 0.04f;
        float durpl    = BData?.path3SkillDurationPerLevel     ?? 1f;
        float pcrpl    = BData?.path3PrimerCooldownReductionPerLevel ?? 0.1f;
        float mpMult   = BData?.baseSkillMultiplier ?? 0f;
        string desc = details
            ? $"Grant plants within her mist the <color=#4FC3F7><b>Blessed Mist</b></color> for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> seconds, " +
              $"increasing <color=green><b>Attack Speed</b></color> by <color=green><b>[({(BData?.baseAttackSpeedBonus ?? 0f) * 100f:F0}%) + ({aspl * 100f:F0}%/Lvl.) + <color=#FFB6C1>{mpMult * 100f:F0}% Magic Power</color>]</b></color>. " +
              $"While active, dealing <color=#4FC3F7><b>Water</b></color> or <color=green><b>Grass</b></color> damage reduces that insect's own primer cooldown for that element by <color=green><b>[({(BData?.basePrimerCooldownReduction ?? 0.5f):F1}s) + ({pcrpl:F1}s/Lvl.)]</b></color>."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Attack Speed</b></color> bonus by <color=green><b>{aspl * 100f:F0}%</b></color> per level. [<color=green><b>+{aspl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase duration by <color=green><b>{durpl:F0}</b></color> second per level. [<color=green><b>+{durpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase primer cooldown reduction by <color=green><b>{pcrpl:F1}s</b></color> per level. [<color=green><b>+{pcrpl * effectivePath3Level:F1}s</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Plants under <color=#4FC3F7><b>Blessed Mist</b></color> have their <color=green><b>Germinate</b></color> radius increased by <color=green><b>{(BlossomingEffect.GerminateRadiusMultiplier - 1f) * 100f:F0}%</b></color> and its max targets raised to <color=green><b>{BlossomingEffect.GerminateMaxTargetsBonus}</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetAttackDescription() =>
        $"{GetName()} releases a mystical vapor with her censer, applying <color=#4FC3F7><b>Water</b></color> primer to insects that come in contact with the mist with <color=green><b>{WaterCooldownReduction:F1}s</b></color> reduced internal cooldown. Insects caught in the mist have <color=green><b>{GrassResistanceShredAmount * 100f:F0}%</b></color> reduced <color=green><b>Grass Resistance</b></color>.";

    public override string GetPassiveDescription() =>
        $"{GetName()} gains <color=green><b>{ElementalAffinityBonusBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{ElementalAffinityBonusMP * 100f:F0}%</b></color>] base <color=green><b>Elemental Affinity</b></color> " +
        $"and <color=green><b>{GrassDamageBonusBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{GrassDamageBonusMP * 100f:F0}%</b></color>] base <color=green><b>Grass Damage</b></color>.\n\n" +
        $"Plants within her mist are granted <color=#4FC3F7><b>Blooming Vapor</b></color>, increasing their <color=green><b>Elemental Affinity</b></color> by <color=green><b>{BlessingAffinity * 100f:F0}%</b></color> " +
        $"and <color=green><b>Grass Damage</b></color> by <color=green><b>{BlessingGrassDamage * 100f:F0}%</b></color> ({BlessingShare * 100f:F0}% of her own). " +
        $"Their <color=green><b>Germinate</b></color> triggers detonate <color=green><b>{GerminateSpeedupBonus:F1}s</b></color> earlier.";

    public override string GetSkillDesription() =>
        $"Grant plants within her mist the <color=#4FC3F7><b>Blessed Mist</b></color> effect for <color=green><b>{skillDuration:F0}s</b></color>, " +
        $"increasing <color=green><b>Attack Speed</b></color> by <color=green><b>{AttackSpeedBonusBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{AttackSpeedBonusMP * 100f:F0}%</b></color>]. " +
        $"While active, dealing <color=#4FC3F7><b>Water</b></color> or <color=green><b>Grass</b></color> damage reduces that insect's own primer cooldown for that element by <color=green><b>{PrimerCooldownReduction:F1}s</b></color>.";
}
