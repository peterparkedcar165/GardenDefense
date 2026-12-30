using UnityEngine;
using System.Collections;

public class Iris : Shooter
{
    [SerializeField] private GameObject geyserPrefab;
    [SerializeField] private SpriteRenderer closedVisual;
    [SerializeField] private SpriteRenderer openVisual;

    private SpriteRenderer _rootRenderer;
    private float sunTickTimer = 0f;
    private float regenTickTimer = 0f;
    private const float RegenTickInterval = 1f;

    // open/closed is HP-reactive ("healthy" = at full HP, closes the instant she takes damage),
    // but the actual flip is rate-limited by _stateChangeCooldownTimer so hovering right at max
    // HP (e.g. small chip damage racing the regen tick) can't flicker the state back and forth
    private bool _isOpen;
    private float _stateChangeCooldownTimer;
    private const float StateChangeCooldown = 3f;

    private IrisData IrisStats => data as IrisData;

    private const float ClosedArmorBonus = 30f; // Path2 max, while closed

    // skill tree node unlock ids
    public const string BoggedBarrierUnlock   = "iris_bogged_barrier";
    public const string FruitfulBloomUnlock  = "iris_fruitful_bloom";
    public const string InstantSkillUnlock   = "iris_instant_skill";
    public const string TidalSurgeUnlock     = "iris_tidal_surge";
    public const string LingeringMireUnlock  = "iris_lingering_mire";

    // Fruitful Bloom: while open, Sun generation ticks 1s sooner and yields 15% more Sun per tick
    private const float FruitfulBloomCooldownReduction = 1f;
    private const float FruitfulBloomSunYieldBonus     = 0.15f;
    // Bogged Barrier: while closed, regen that would overheal becomes a shield instead, capped at
    // this percent of Max Health (see UpdatePassive)
    private const float BoggedBarrierShieldCapPercent = 0.10f;
    private static readonly HealTag[] RegenTags = { HealTag.Regeneration };
    // Tidal Surge: a Geyser crit knocks insects this much higher (see Geyser.cs), and any assist
    // credit (see Insect.attackerSet) cuts the Skill cooldown by this many seconds
    public const float TidalSurgeCritKnockUpBonus = 0.35f;
    private const float TidalSurgeAssistCooldownReduction = 1f;

    private float SunInterval
    {
        get
        {
            float interval = (IrisStats?.baseSunInterval ?? 4f) * (1f + sunGenerationCooldown);
            if (SkillTreeManager.HasUnlock(this, FruitfulBloomUnlock) && _isOpen)
                interval = Mathf.Max(0.5f, interval - FruitfulBloomCooldownReduction);
            return interval;
        }
    }
    private int   BaseSunGenerated => IrisStats?.baseSunGenerated ?? 2;
    private int   OpenBonusSun => (IrisStats?.baseOpenBonusSun ?? 2) + (IrisStats?.path2OpenBonusSunPerLevel ?? 1) * effectivePath2Level;
    private float RegenPercentPerSecond => (IrisStats?.baseRegenPercent ?? 0.02f) + (IrisStats?.path2RegenPercentPerLevel ?? 0.01f) * effectivePath2Level;
    private float ReduceChance => (IrisStats?.baseReduceChance ?? 0.35f) + (IrisStats?.path2ReduceChancePerLevel ?? 0.05f) * effectivePath2Level;
    // attacks are 100% Attack Damage plus a percentage of Max Health on top - the percentage
    // grows per Path1 level instead of a flat Attack Damage increase (see Shoot/OnPath1Upgrade)
    public float HealthDamageScalingPercent => (IrisStats?.baseHealthDamageScaling ?? 0.12f) + (IrisStats?.path1HealthScalingPerLevel ?? 0.02f) * effectivePath1Level;
    public float HealthScalingDamage => maxHealth * HealthDamageScalingPercent;
    // flat Max Health granted per Path2 level - read live every UpdateStats tick (see below),
    // same convention as this plant's other Path2 scalings (OpenBonusSun, RegenPercentPerSecond)
    public float PassiveMaxHealthBonus => (IrisStats?.path2MaxHealthPerLevel ?? 15f) * effectivePath2Level;
    private float GeyserRadius =>
        skillRadius + (IrisStats?.path3GeyserRadiusPerLevel ?? 0.15f) * effectivePath3Level;
    private float KnockUpHeight => ScaleCC(((IrisStats?.baseKnockUpHeight ?? 0f) + (IrisStats?.path3KnockUpPerLevel ?? 1f) * effectivePath3Level) * skillDuration);
    private float KnockUpForce => Mathf.Sqrt(2f * Insect.gravity * KnockUpHeight);
    private float GeyserDamage =>
        (IrisStats?.baseGeyserDamage ?? 0f) + (IrisStats?.path3GeyserDamagePerLevel ?? 15f) * effectivePath3Level + skillDamageMultiplier * magicPower;

    protected override void Awake()
    {
        base.Awake();
        LoadData();

        // LoadData already applied any skill tree path1LevelAdder ("+1 Effective Attack Point")
        // and recomputed effectivePath1Level from it, so re-running this hook here bakes that
        // virtual level straight into attackSpeed. HealthDamageScalingPercent doesn't need this -
        // like Path2/Path3, it reads effectivePath1Level live (OpenBonusSun, RegenPercentPerSecond,
        // GeyserDamage, etc. do the same for effectivePath2/3Level)
        OnPath1Upgrade(effectivePath1Level);

        _rootRenderer = GetComponent<SpriteRenderer>();
        _isOpen = health >= maxHealth;
        SetVisualState(_isOpen);

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }

        Entity.OnEntityKilled += OnAnyEntityKilled;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityKilled -= OnAnyEntityKilled;
    }

    // Tidal Surge: scoring an assist (she hit the insect at some point, but didn't land the
    // killing blow herself) cuts the Geyser's cooldown
    private void OnAnyEntityKilled(EntityEventData data)
    {
        if (!SkillTreeManager.HasUnlock(this, TidalSurgeUnlock)) return;
        if (data.source == this) return;
        if (data.target is not Insect insect || !insect.attackerSet.Contains(this)) return;
        ReduceSkillCooldown(TidalSurgeAssistCooldownReduction);
    }

    protected override void Update()
    {
        base.Update();
        UpdatePassive();
    }

    protected override bool GetPassiveBarVisible() => true;
    protected override float GetPassiveBarFill() =>
        SunInterval > 0f ? Mathf.Clamp01(sunTickTimer / SunInterval) : 0f;

    private void UpdatePassive()
    {
        if (_stateChangeCooldownTimer > 0f) _stateChangeCooldownTimer -= Time.deltaTime;

        bool healthy = health >= maxHealth;
        if (healthy != _isOpen && _stateChangeCooldownTimer <= 0f)
        {
            _isOpen = healthy;
            _stateChangeCooldownTimer = StateChangeCooldown;
            SetVisualState(_isOpen);
        }

        if (!_isOpen)
        {
            regenTickTimer += Time.deltaTime;
            if (regenTickTimer >= RegenTickInterval)
            {
                regenTickTimer -= RegenTickInterval;
                // Path2 max removes the out-of-combat requirement: the doubled rate is always active
                bool doubled = IsPath2Maxed || !IsInCombat;
                float regenPerTick = RegenPercentPerSecond * (doubled ? 2f : 1f);
                // given and received, like the acorn knight's (Tommy, 2026-11-22): she is the healer
                // and it's tagged regeneration, so Entity.Heal applies her Healing Bonus and Healing
                // Received once each, rejuvenator boosts it and critical rejuvenation can crit it.
                // healAmount is what Heal will try to give, before any crit, for the overheal below
                float baseHeal = maxHealth * regenPerTick;
                float healAmount = baseHeal * MulchManager.RegenerationReceivedFactor(this)
                    * (1f + healingReceived) * (1f + healingBonus);
                float missing = maxHealth - health;
                Heal(baseHeal, this, RegenTags);

                // Bogged Barrier: whatever portion of this tick's heal would have overhealed
                // instead tops up a Shield, capped at BoggedBarrierShieldCapPercent of Max Health
                if (SkillTreeManager.HasUnlock(this, BoggedBarrierUnlock))
                {
                    float overheal = Mathf.Max(0f, healAmount - missing);
                    if (overheal > 0f)
                    {
                        float cap = maxHealth * BoggedBarrierShieldCapPercent;
                        float currentShield = GetEffect<BoggedBarrierEffect>()?.amount ?? 0f;
                        float newAmount = Mathf.Min(cap, currentShield + overheal);
                        if (newAmount > currentShield)
                        {
                            // ShieldEffect's constructor rescales whatever amount is passed in by
                            // (1 + healingReceived) * (1 + healingBonus) - divide it back out here
                            // so the resulting shield lands exactly on newAmount
                            float rescale = (1f + healingReceived) * (1f + healingBonus);
                            ApplyEffect(new BoggedBarrierEffect(this, this, newAmount / rescale));
                        }
                    }
                }
            }
        }
        else
        {
            regenTickTimer = 0f;
        }

        sunTickTimer += Time.deltaTime;
        if (sunTickTimer >= SunInterval)
        {
            sunTickTimer -= SunInterval;
            int generatedTotal = GenerateSun(BaseSunGenerated + (_isOpen ? OpenBonusSun : 0));
            SunGenerationParticleEffect.Spawn(GetVisualCenter(), generatedTotal, 0.5f);
        }
    }

    // called on every attack hit (see IrisProjectile.OnHit) - deterministically advances the
    // Sun timer by ReduceChance seconds, making the next tick arrive sooner. used to be a
    // ReduceChance% roll to add a full second; this is the RNG-free, expectation-preserving
    // equivalent (Path1 max applies the same 50% boost directly instead of through a roll)
    public void TryReduceSunTimer()
    {
        sunTickTimer += ReduceChance * (IsPath1Maxed ? 1.5f : 1f);
    }

    protected override SpriteRenderer GetMainRenderer()
    {
        return _isOpen ? openVisual : closedVisual;
    }

    private void SetVisualState(bool open)
    {
        ResetOutlineRenderers();
        if (_rootRenderer != null) _rootRenderer.enabled = !open;
        if (closedVisual != null) closedVisual.gameObject.SetActive(!open);
        if (openVisual != null) openVisual.gameObject.SetActive(open);
    }

    protected override void Shoot(Vector3 target)
    {
        if (projectilePrefab == null) return;
        GameObject proj = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
        IrisProjectile irisProj = proj.GetComponent<IrisProjectile>();
        if (irisProj != null)
        {
            irisProj.SetTarget(FindTarget());
            irisProj.Initialize(target, attackDamage + HealthScalingDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, this);
        }
    }

    public override void ActivateSkill()
    {
        SkillTargetingManager.instance.BeginTargeting(GeyserRadius, OnTargetConfirmed);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the best circle anywhere on the field, flyers counting double,
    // led to where the insects will be when the geyser bursts (a second, half that in rain, as SpawnGeyser waits) and a
    // moment more. 3 insects (IrisData.autoCastMinScore 3)
    public override AutoCastPlan PlanAutoCast()
    {
        if (geyserPrefab == null) return default;
        bool isRaining = WeatherManager.instance != null && WeatherManager.instance.HasWeather(WeatherType.Rain);
        float lead = (isRaining ? 0.5f : 1f) + 0.25f;
        if (!AutoCastAim.BestCircle(this, transform.position, 0f, GeyserRadius, _ => lead,
                insect => insect.isFlying ? 2f : 1f, out Vector3 at, out float score))
            return default;
        return AutoCastPlan.At(at, score, () => OnTargetConfirmed(at));
    }

    private void OnTargetConfirmed(Vector3 position)
    {
        skillCooldownTimer = skillCooldown;
        StartCoroutine(SpawnGeyser(position));
    }

    private IEnumerator SpawnGeyser(Vector3 position)
    {
        bool isRaining = WeatherManager.instance != null && WeatherManager.instance.HasWeather(WeatherType.Rain);
        yield return WaitUnfrozen(isRaining ? 0.5f : 1f);
        if (geyserPrefab == null) yield break;
        GameObject obj = Instantiate(geyserPrefab, position, Quaternion.identity);
        obj.GetComponent<Geyser>()?.Initialize(position, GeyserRadius, skillDuration, GeyserDamage, KnockUpForce, this);
        if (IsPath3Maxed)
        {
            foreach (Insect insect in new System.Collections.Generic.List<Insect>(Insect.allInsects))
            {
                if (insect == null || !insect.IsAlive) continue;
                if (Vector3.Distance(position, insect.transform.position) <= GeyserRadius)
                    insect.ApplyEffect(new WaterweightEffect(insect, IrisStats?.waterweightDuration ?? 8f, 1, this,
                        IrisStats?.waterweightArmorShred ?? 20f, IrisStats?.waterweightFallDamageResistanceShred ?? 0.15f));
            }
        }
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackSpeed = data.baseAttackSpeed + (IrisStats?.path1AttackSpeedPerLevel ?? 0.05f) * level;
    }

    public override void UpdateStats()
    {
        // hidden, undocumented, skill charges faster per level of rain exposure (Plant.RainSkillChargeBonus)
        float rainChargeBonus = RainSkillChargeBonus;
        skillChargeRateAdder += rainChargeBonus;

        // sunYieldMultiplier is never reset by base.UpdateStats() (unlike armor, which is
        // recomputed fresh from scratch every frame) - adding to it directly here would
        // permanently accumulate every single frame instead of just this one. add before
        // base.UpdateStats() and subtract right after
        bool fruitfulBloomActive = SkillTreeManager.HasUnlock(this, FruitfulBloomUnlock) && _isOpen;
        float sunYieldBonus = fruitfulBloomActive ? FruitfulBloomSunYieldBonus : 0f;
        sunYieldMultiplier += sunYieldBonus;

        base.UpdateStats();

        sunYieldMultiplier -= sunYieldBonus;
        skillChargeRateAdder -= rainChargeBonus;
        maxHealth += PassiveMaxHealthBonus;
        if (IsPath2Maxed && !_isOpen)
        {
            armor += (int)ClosedArmorBonus;
        }
    }

    // RegenPercentPerSecond, OpenBonusSun, ReduceChance and PassiveMaxHealthBonus are all
    // computed live from effectivePath2Level (see UpdateStats for the Max Health bonus) - this
    // only needs to top up current health by the flat per-level amount at the moment it's granted
    public override void OnPath2Upgrade(int level)
    {
        health += IrisStats?.path2MaxHealthPerLevel ?? 15f;
        UpdateHealthBar();
    }
    public override void OnPath3Upgrade(int level) { }

    public override string GetName() => TitleName("#4FC3F7");
    public override string GetDescription() =>
        $"The {GetName()} is self-sufficient, providing herself with regeneration as well as generating sun for the garden.";

    public override string GetAttackDescription() =>
        $"Fires a water bolt at a single target dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage + HealthScalingDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetPath1Description(bool details = false)
    {
        float hppl = IrisStats?.path1HealthScalingPerLevel ?? 0.02f;
        float aspl = IrisStats?.path1AttackSpeedPerLevel    ?? 0.05f;
        string desc = details
            ? $"Fires a water bolt at a single target dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> [<color=green><b>+{HealthDamageScalingPercent * 100f:F0}% Max Health</b></color>] {PlantData.DamageTypeLabel(damageType)}."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Max Health</b></color> damage scaling by <color=green><b>{hppl * 100f:F0}%</b></color> per level. [<color=green><b>+{hppl * effectivePath1Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"{Level5Section(path1Level, "Increase the Sun timer advance per attack hit by <color=green><b>50%</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPassiveDescription() =>
        $"Every <color=green><b>{SunInterval:F1}</b></color> seconds, generates <color=green><b>{BaseSunGenerated}</b></color> <color=yellow>Sun</color>.\n\n" +
              $"When damaged, she <b><color=#4FC3F7>closes</color></b>, regenerating <color=red><b>{RegenPercentPerSecond * 100f:0.#}%</b></color> Max Health per second (doubled to <color=red><b>{RegenPercentPerSecond * 200f:0.#}%</b></color> when out of combat).\n\n" +
              $"When healthy, she <b><color=#4FC3F7>opens</color></b>, generating <color=green><b>{OpenBonusSun}</b></color> additional <color=yellow>Sun</color> per production.\n\n" +
              $"Attacks reduce the <color=yellow>Sun</color> generation timer by <color=green><b>{ReduceChance:F2}</b></color> seconds on hit.\n\n" +
              PlantData.RetainAggroLine();

    public override string GetPath2Description(bool details = false)
    {
        float regenpl  = IrisStats?.path2RegenPercentPerLevel ?? 0.01f;
        int   sunpl    = IrisStats?.path2OpenBonusSunPerLevel ?? 1;
        float reducepl = IrisStats?.path2ReduceChancePerLevel ?? 0.05f;
        float hppl     = IrisStats?.path2MaxHealthPerLevel    ?? 15f;
        string desc = details
            ? $"Every <color=green><b>{SunInterval:F1}</b></color> seconds, generates <color=green><b>{BaseSunGenerated}</b></color> <color=yellow>Sun</color>.\n\n" +
              $"When damaged, she <b><color=#4FC3F7>closes</color></b>, regenerating <color=red><b>[({(IrisStats?.baseRegenPercent ?? 0.02f) * 100f:0.#}%) + ({regenpl * 100f:0.#}%/Lvl.)]</b></color> Max Health per second (doubled when out of combat).\n\n" +
              $"When healthy, she <b><color=#4FC3F7>opens</color></b>, generating <color=green><b>[({IrisStats?.baseOpenBonusSun ?? 2}) + ({sunpl}/Lvl.)]</b></color> additional <color=yellow>Sun</color> per production.\n\n" +
              $"Attacks reduce the <color=yellow>Sun</color> generation timer by <color=green><b>[({(IrisStats?.baseReduceChance ?? 0.35f):F2}) + ({reducepl:F2}/Lvl.)]</b></color> seconds on hit.\n\n" +
              PlantData.RetainAggroLine()
            : GetPassiveDescription();
        string stateLine = $"<b><color=#4FC3F7>{(_isOpen ? "OPEN" : "CLOSED")}</color></b>";
        return $"Passive:\n\n{stateLine}\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase regeneration by <color=red><b>{regenpl * 100f:0.#}%</b></color> per level. [<color=red><b>+{regenpl * effectivePath2Level * 100f:0.#}%</b></color>]\n\n" +
               $"Increase open-state Sun production by <color=green><b>{sunpl}</b></color> per level. [<color=green><b>+{sunpl * effectivePath2Level}</b></color>]\n\n" +
               $"Increase the Sun timer reduction per hit by <color=green><b>{reducepl:F2}s</b></color> per level. [<color=green><b>+{reducepl * effectivePath2Level:F2}s</b></color>]\n\n" +
               $"Increase <color=green><b>Max Health</b></color> by <color=green><b>{hppl:F0}</b></color> per level. [<color=green><b>+{hppl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Remove the out-of-combat condition from the regeneration (always doubled). Increase Armor by <color=green><b>{ClosedArmorBonus:F0}</b></color> when in <b><color=#4FC3F7>closed</color></b> state.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetSkillDesription()
    {
        float dmgpl    = IrisStats?.path3GeyserDamagePerLevel  ?? 15f;
        return $"Target a location. After a brief delay, a geyser erupts, dealing <color={PlantData.ElementalColor(elementalType)}><b>{(IrisStats?.baseGeyserDamage ?? 0f) + dmgpl * effectivePath3Level:F0}</b></color> [<color=#FFB6C1><b>+{skillDamageMultiplier * magicPower:F0}</b></color>] {PlantData.DamageTypeLabel(damageType)} and knocking all insects airborne by <color=green><b>{KnockUpHeight:F0}</b></color> units.";
    }

    public override string GetPath3Description(bool details = false)
    {
        float dmgpl    = IrisStats?.path3GeyserDamagePerLevel  ?? 15f;
        float knockpl  = IrisStats?.path3KnockUpPerLevel        ?? 1f;
        float radiuspl = IrisStats?.path3GeyserRadiusPerLevel   ?? 0.15f;
        string desc = details
            ? $"Target a location. After a brief delay, a geyser erupts, dealing <color={PlantData.ElementalColor(elementalType)}><b>[({IrisStats?.baseGeyserDamage:F0}) + ({dmgpl:F0}/Lvl.) + <color=#FFB6C1>{skillDamageMultiplier * 100f:F0}% Magic Power</color>]</b></color> {PlantData.DamageTypeLabel(damageType)} and knocking all insects airborne by <color=green><b>[({IrisStats?.baseKnockUpHeight:F0}) + ({knockpl:F0}/Lvl.)]</b></color> units within radius <color=green><b>[({data.baseSkillRadius:F2}) + ({radiuspl:F2}/Lvl.)]</b></color>."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase the flat component of geyser damage by <color=green><b>{dmgpl:F0}</b></color> per level. [<color=green><b>+{dmgpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase the knock-up height by <color=green><b>{knockpl:F0}</b></color> per level. [<color=green><b>+{knockpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase the radius of the geyser by <color=green><b>{radiuspl:F2}</b></color> per level. [<color=green><b>+{radiuspl * effectivePath3Level:F2}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Successful <color=#4FC3F7><b>Geyser</b></color> hits inflict <color=#4FC3F7><b>Waterweight</b></color> for <color=green><b>{IrisStats?.waterweightDuration ?? 8f:F0}</b></color> seconds, reducing <color=#00CED1><b>Armor</b></color> by <color=red><b>{IrisStats?.waterweightArmorShred ?? 20f:F0}</b></color> and <color=#A0522D><b>Fall Damage Resistance</b></color> by <color=red><b>{(IrisStats?.waterweightFallDamageResistanceShred ?? 0.15f) * 100f:F0}%</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
