using UnityEngine;

// HER KIT (Tommy, 2026-12-30, GD - Iris Paladin Prompt): a bodyguard. she has no attack, regenerates, walks up to another plant
// and takes part of the direct damage it would take, hits back, and makes Sun, sooner for every blow she takes off it. what belongs
// to which path, their numbers and both their texts are Tommy's since 2026-12-31. the walking
// and standing beside a plant are in IrisGuard.cs. her skill, Tidal Aegis, is
// Tommy's too (2026-12-31, the Geyser before). the share of a hit she takes and what she hits back with are in IrisShield.cs. what is still marked as a proposal is Claude's, for him to tune
public partial class Iris : Plant
{
    private float regenTickTimer = 0f;
    private const float RegenTickInterval = 1f;

    private IrisData IrisStats => data as IrisData;

    // skill tree node unlock ids
    public const string BoggedBarrierUnlock   = "iris_bogged_barrier";
    public const string FruitfulBloomUnlock  = "iris_fruitful_bloom";
    public const string InstantSkillUnlock   = "iris_instant_skill";
    public const string TidalSurgeUnlock     = "iris_tidal_surge";
    public const string LingeringMireUnlock  = "iris_lingering_mire";

    // Bogged Barrier: regeneration past her full health becomes a shield instead, up to this share of her Max Health
    private const float BoggedBarrierShieldCapPercent = 0.10f;
    // Fruitful Bloom (proposals of the prompt): 15% more Sun, and 2 seconds sooner
    private const float FruitfulBloomSunYield = 0.15f;
    private const float FruitfulBloomCooldownCut = 2f;
    private static readonly HealTag[] RegenTags = { HealTag.Regeneration };
    // Tidal Surge: an insect she had a hand in dying (see Insect.attackerSet) cuts the Skill cooldown by this many seconds. until her
    // skill changed (2026-12-31) it made the Geyser's crits throw higher, too
    private const float TidalSurgeAssistCooldownReduction = 1f;

    // tiles a second
    public float MovementSpeed => IrisStats?.baseMovementSpeed ?? 1.8f;

    // of her Max Health a second: 4% on her own tile, 1% anywhere else (Tommy, 2026-12-31)
    private float HomeRegenPercent => IrisStats?.homeRegenPercent ?? 0.04f;
    private float AwayRegenPercent => IrisStats?.baseRegenPercent ?? 0.01f;
    // doubled while the shield of her Tidal Aegis holds (Tommy, 2026-12-31)
    private float RegenPercentPerSecond => (IsHome ? HomeRegenPercent : AwayRegenPercent) * (HasEffect<TidalAegisEffect>() ? AegisRegeneration : 1f);
    // of her Max Health: under the first she goes home, from the second on she has rested enough
    private float RestBelow => IrisStats?.restBelowHealth ?? 0.15f;
    private float RestUntil => IrisStats?.restUntilHealth ?? 0.5f;
    // her Sun, in the second path (Tommy, 2026-12-30): a timer like the Sunflower's. nothing that happens to her stops it
    private int SunMade => (IrisStats?.baseSunGenerated ?? 8) + (IrisStats?.path2SunPerLevel ?? 2) * effectivePath2Level;
    private float SunInterval => passiveCooldown * (1f + sunGenerationCooldown);
    protected override Color? PassiveBarColor => PlantWidget.Style != null ? PlantWidget.Style.sunBarColor : (Color?)null;

    // read live every UpdateStats, like her other numbers that grow with a path
    public float PathMaxHealthBonus => (IrisStats?.path1MaxHealthPerLevel ?? 30f) * effectivePath1Level;
    // times her own regeneration while it holds ("doubled", Tommy, and so her text says)
    private const float AegisRegeneration = 2f;
    // of her Max Health, the shield her skill gives each of them
    private float AegisShare => (IrisStats?.baseAegisShield ?? 0.25f) + (IrisStats?.path3AegisShieldPerLevel ?? 0.05f) * effectivePath3Level;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        WakeGuard();
        // Fruitful Bloom: her Sun Yield and her Sun's cooldown, for good like any other node's stat
        if (!BuildingPreview && SkillTreeManager.HasUnlock(this, FruitfulBloomUnlock))
        {
            sunYieldMultiplier += FruitfulBloomSunYield;
            passiveCooldownAdder -= FruitfulBloomCooldownCut;
        }
        passiveCooldownTimer = data.basePassiveCooldown + passiveCooldownAdder;

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }

        Entity.OnEntityKilled += OnAnyEntityKilled;
        Entity.OnEntityHit += OnAnyEntityHit;
        Entity.OnHeal += OnAnyHeal;
    }

    protected override void OnDestroy()
    {
        EndGuard();
        base.OnDestroy();
        Entity.OnEntityKilled -= OnAnyEntityKilled;
        Entity.OnEntityHit -= OnAnyEntityHit;
        Entity.OnHeal -= OnAnyHeal;
    }

    // Tidal Surge: scoring an assist (she hit the insect at some point, but didn't land the
    // killing blow herself) cuts her skill's cooldown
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
        UpdateGuard();
        UpdatePassive();
    }

    // nothing she has goes for an insect by itself, so no circle for the half of her range she sees in the dark
    public override bool ShowDarkCircle => false;

    private void UpdatePassive()
    {
        if (occupiedTile != null && passiveCooldownTimer <= 0f)
        {
            int made = GenerateSun(SunMade);
            if (made > 0) SunGenerationParticleEffect.Spawn(GetVisualCenter(), made, 0.25f);
            passiveCooldownTimer += SunInterval;
        }
        regenTickTimer += Time.deltaTime;
        if (regenTickTimer >= RegenTickInterval)
        {
            regenTickTimer -= RegenTickInterval;
            Regenerate(maxHealth * RegenPercentPerSecond);
        }
    }

    // each time she takes damage off another plant the Sun comes a second sooner, however often that is (Tommy, 2026-12-31: "remove
    // the cooldown restriction"). hits on herself don't count
    private void CutSunCooldown()
    {
        if (passiveCooldownTimer > 0f) passiveCooldownTimer -= IrisStats?.sunCutPerShare ?? 1f;
    }

    private void Regenerate(float baseHeal)
    {
        // given and received, like the acorn knight's (Tommy, 2026-11-22): she is the healer
        // and it's tagged regeneration, so Entity.Heal applies her Healing Bonus and Healing
        // Received once each, rejuvenator boosts it and critical rejuvenation can crit it.
        // healAmount is what Heal will try to give, before any crit, for the overheal below
        float healAmount = baseHeal * MulchManager.RegenerationReceivedFactor(this)
            * (1f + healingReceived) * (1f + healingBonus);
        float missing = maxHealth - health;
        Heal(baseHeal, this, RegenTags);

        // Bogged Barrier: whatever part of this tick's heal would have gone past full health
        // tops up a Shield instead, up to BoggedBarrierShieldCapPercent of Max Health
        if (!SkillTreeManager.HasUnlock(this, BoggedBarrierUnlock)) return;
        float overheal = Mathf.Max(0f, healAmount - missing);
        if (overheal <= 0f) return;
        BoggedBarrierEffect barrier = GetEffect<BoggedBarrierEffect>();
        float currentShield = barrier?.amount ?? 0f;
        float newAmount = Mathf.Min(maxHealth * BoggedBarrierShieldCapPercent, currentShield + overheal);
        if (newAmount > currentShield)
        {
            // ShieldEffect's constructor rescales whatever amount is passed in by
            // (1 + healingReceived) * (1 + healingBonus) - divide it back out here
            // so the resulting shield lands exactly on newAmount
            float rescale = (1f + healingReceived) * (1f + healingBonus);
            ApplyEffect(new BoggedBarrierEffect(this, this, newAmount / rescale));
        }
        // at its cap it only lasts on, so it stays up for as long as she is at full health
        else if (barrier != null) barrier.duration = Mathf.Max(barrier.duration, BoggedBarrierEffect.Lasts);
    }

    // ---------- her skill: Tidal Aegis ----------
    // "shields herself and her protected plant for X seconds, during this time her self regeneration is doubled, and increase fire
    // resistance by 35%" (Tommy, 2026-12-31). the plant only while she stands beside it
    public override void ActivateSkill()
    {
        if (SkillReady) CastAegis();
    }

    private void CastAegis()
    {
        skillCooldownTimer = skillCooldown;
        GiveAegis(this);
        if (Ward != null) GiveAegis(Ward);
    }

    private void GiveAegis(Plant to)
    {
        TidalAegisEffect aegis = new TidalAegisEffect(to, skillDuration, 1, this, maxHealth * AegisShare, IrisStats?.aegisFireResistance ?? 0.35f);
        // one from before gives way, whatever is left of it
        to.RemoveEffect<TidalAegisEffect>();
        to.ApplyEffect(aegis);
        AegisLook.Show(to, aegis, IrisStats?.homeEmblem, _restMaterial);
    }

    // auto cast: "this will be used the moment either she or her protected plant reach 15%" (Tommy, 2026-12-31), shields counted
    public override AutoCastPlan PlanAutoCast() => InNeed ? AutoCastPlan.Now(1f, CastAegis) : default;

    // while she rests she is under it for a while anyway, so then only with an insect after her (Claude's pick)
    private bool InNeed => (IsLow(this) && (!_resting || _aggroed)) || (Ward != null && IsLow(Ward));

    // under 15% of its Max Health, with what is left of its shields (Tommy, same day: "for the 15% health threshold, take into account
    // shields")
    private bool IsLow(Plant plant) => plant.health + plant.TotalShield < plant.maxHealth * RestBelow;

    // looked at every frame before she thinks of going home, not only every quarter second as the AutoCaster does: "if the skill is
    // available, she should not be heading back home, she should pop the shield before"
    private void CastInNeed()
    {
        if (GameSettings.AutoCast && SkillReady && InNeed && AutoCaster.LevelRunning) TryAutoCast(true);
    }

    // max Skill level: whatever hits one of the two while it has her Tidal Aegis gets Waterweight, the Geyser's bonus from before
    // (Claude's proposal). a hit is every direct one, its shield may take all of it. on the plant it is counted once, not for her share too
    private void WeighDown(EntityEventData hit)
    {
        if (!IsPath3Maxed || hit.target is not Plant struck || hit.source is not Insect attacker || attacker == null || !attacker.IsAlive) return;
        if (Has(hit.tags, DamageTag.DoT) || Has(hit.tags, DamageTag.Redirected) || struck.GetEffect<TidalAegisEffect>()?.source != this) return;
        attacker.ApplyEffect(new WaterweightEffect(attacker, IrisStats?.waterweightDuration ?? 8f, 1, this,
            IrisStats?.waterweightArmorShred ?? 20f, IrisStats?.waterweightFallDamageResistanceShred ?? 0.15f));
    }

    public override void UpdateStats()
    {
        // hidden, undocumented, skill charges faster per level of rain exposure (Plant.RainSkillChargeBonus)
        float rainChargeBonus = RainSkillChargeBonus;
        skillChargeRateAdder += rainChargeBonus;

        base.UpdateStats();

        skillChargeRateAdder -= rainChargeBonus;
        maxHealth += PathMaxHealthBonus;
    }

    // +8 Armor and +30 Max Health a level (Tommy, 2026-12-31). PathMaxHealthBonus is read live (UpdateStats), so of the health only
    // what she has now is topped up here, by one level's worth
    public override void OnPath1Upgrade(int level)
    {
        baseArmor = data.baseArmor + level * (IrisStats?.path1ArmorPerLevel ?? 8);
        health += IrisStats?.path1MaxHealthPerLevel ?? 30f;
        UpdateHealthBar();
    }
    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (IrisStats?.path3SkillDurationPerLevel ?? 1f) * level;
    }

    public override string GetName() => TitleName("#4FC3F7");
    // a proposal of the prompt, word for word
    public override string GetDescription() =>
        "A devoted paladin who leaves her own bed to stand beside another plant, taking its blows on her shield and turning them into sunlight.";

    // both texts are Tommy's (2026-12-31), the real numbers here and the percentages with shift, as he asked. Attack and Passive like
    // every other plant's paths, not Guard and Sun any more, now that guarding is in the passive (Claude's reading)
    // every form of "Protect" wears the water color (Tommy, 2026-12-31: "any iteration of protect should be water colored")
    public override string GetAttackDescription() =>
        $"The <color=#4FC3F7><b>{DisplayName}</b></color> does not <b>Attack</b>. Instead, she retaliates <color={PlantData.ElementalColor(elementalType)}><b>{HitBackShare * 100f:F0}%</b></color> of the damage dealt from enemies' direct <b>Melee</b> attacks against her or her <color=#4FC3F7><b>Protected</b></color> ally as {PlantData.DamageTypeLabel(damageType)}.\n\n" +
        $"When standing in her own tile, she regenerates <color=green><b>{maxHealth * HomeRegenPercent:0.#}</b></color> <color=red><b>Health</b></color> every second. Otherwise, she regenerates <color=green><b>{maxHealth * AwayRegenPercent:0.#}</b></color>.\n\n" +
        $"Under <color=green><b>{maxHealth * RestBelow:F0}</b></color> <color=red><b>Health</b></color>, she returns to her tile to rest, until she heals back to at least <color=green><b>{maxHealth * RestUntil:F0}</b></color>.";

    public override string GetPassiveDescription() =>
        $"The <color=#4FC3F7><b>{DisplayName}</b></color> can be repositioned to <color=#4FC3F7><b>Protect</b></color> a plant in range.\n\n" +
        $"When <color=#4FC3F7><b>Protecting</b></color> a plant, <color=green><b>{ArmorGiven * 100f:F0}%</b></color> of the <color=#4FC3F7><b>{DisplayName}</b></color>' <color=#00CED1><b>Armor</b></color> is given to it, and <color=green><b>{GuardShare * 100f:F0}%</b></color> of direct damage taken by the plant will be redirected to the <color=#4FC3F7><b>{DisplayName}</b></color> as {PlantData.DamageTypeLabel(DamageType.True)}.\n\n" +
        $"The <color=#4FC3F7><b>{DisplayName}</b></color> generates <color=green><b>{SunMade}</b></color> <color=yellow>Sun</color> every <color=green><b>{SunInterval:F1}</b></color> seconds. Taking damage from <color=#4FC3F7><b>Protecting</b></color> a plant reduces the cooldown by <color=green><b>{Seconds(IrisStats?.sunCutPerShare ?? 1f)}</b></color>.";

    private static string Seconds(float s) => s.ToString("0.##") + (Mathf.Approximately(s, 1f) ? " second" : " seconds");

    public override string GetPath1Description(bool details = false)
    {
        int armorpl = IrisStats?.path1ArmorPerLevel ?? 8;
        float hppl = IrisStats?.path1MaxHealthPerLevel ?? 30f;
        string desc = details
            ? $"The <color=#4FC3F7><b>{DisplayName}</b></color> does not <b>Attack</b>. Instead, she retaliates <color={PlantData.ElementalColor(elementalType)}><b>[{(IrisStats?.hitBackPerArmor ?? 0.03f) * 100f:0.##}% per Armor]</b></color> of the damage dealt from enemies' direct <b>Melee</b> attacks against her or her <color=#4FC3F7><b>Protected</b></color> ally as {PlantData.DamageTypeLabel(damageType)}.\n\n" +
              $"When standing in her own tile, she regenerates <color=green><b>{HomeRegenPercent * 100f:0.##}%</b></color> of her <color=red><b>Max Health</b></color> every second. Otherwise, she regenerates <color=green><b>{AwayRegenPercent * 100f:0.##}%</b></color>.\n\n" +
              $"Under <color=green><b>{RestBelow * 100f:F0}%</b></color> <color=red><b>Health</b></color>, she returns to her tile to rest, until she heals back to at least <color=green><b>{RestUntil * 100f:F0}%</b></color>."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=#00CED1><b>Armor</b></color> by <color=green><b>{armorpl}</b></color> per level. [<color=green><b>+{armorpl * effectivePath1Level}</b></color>]\n\n" +
               $"Increase <color=red><b>Max Health</b></color> by <color=green><b>{hppl:F0}</b></color> per level. [<color=green><b>+{PathMaxHealthBonus:F0}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Whenever an insect would inflict a <b>Status Effect</b> on the <color=#4FC3F7><b>Protected</b></color> plant, it goes to the <color=#4FC3F7><b>{DisplayName}</b></color> instead.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        int sunpl = IrisStats?.path2SunPerLevel ?? 2;
        float sharepl = (IrisStats?.path2GuardSharePerLevel ?? 0.05f) * 100f;
        float givenpl = (IrisStats?.path2ArmorGivenPerLevel ?? 0.1f) * 100f;
        string desc = details
            ? $"The <color=#4FC3F7><b>{DisplayName}</b></color> can be repositioned to <color=#4FC3F7><b>Protect</b></color> a plant in range.\n\n" +
              $"When <color=#4FC3F7><b>Protecting</b></color> a plant, <color=green><b>[({(IrisStats?.baseArmorGiven ?? 0.5f) * 100f:F0}%) + ({givenpl:F0}%/Lvl.)]</b></color> of the <color=#4FC3F7><b>{DisplayName}</b></color>' <color=#00CED1><b>Armor</b></color> is given to it, and <color=green><b>[({(IrisStats?.baseGuardShare ?? 0.5f) * 100f:F0}%) + ({sharepl:F0}%/Lvl.)]</b></color> of direct damage taken by the plant will be redirected to the <color=#4FC3F7><b>{DisplayName}</b></color> as {PlantData.DamageTypeLabel(DamageType.True)}.\n\n" +
              $"The <color=#4FC3F7><b>{DisplayName}</b></color> generates <color=green><b>[({IrisStats?.baseSunGenerated ?? 8}) + ({sunpl}/Lvl.)]</b></color> <color=yellow>Sun</color> every <color=green><b>{SunInterval:F1}</b></color> seconds. Taking damage from <color=#4FC3F7><b>Protecting</b></color> a plant reduces the cooldown by <color=green><b>{Seconds(IrisStats?.sunCutPerShare ?? 1f)}</b></color>."
            : GetPassiveDescription();
        return $"Special:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=yellow><b>Sun Generated</b></color> by <color=green><b>{sunpl}</b></color> per level. [<color=green><b>+{sunpl * effectivePath2Level}</b></color>]\n\n" +
               $"Increase <color=#00CED1><b>Armor Given</b></color> by <color=green><b>{givenpl:F0}%</b></color> per level. [<color=green><b>+{givenpl * effectivePath2Level:F0}%</b></color>]\n\n" +
               $"Increase <color=green><b>Damage Redirection</b></color> by <color=green><b>{sharepl:F0}%</b></color> per level. [<color=green><b>+{sharepl * effectivePath2Level:F0}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"When <color=#4FC3F7><b>Protecting</b></color> a plant, <color=green><b>{(IrisStats?.healShare ?? 0.35f) * 100f:F0}%</b></color> of the <b>Healing</b> received on either the <color=#4FC3F7><b>{DisplayName}</b></color> or the <color=#4FC3F7><b>Protected</b></color> plant is also given to the other.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    // what it does is Tommy's (2026-12-31), the wording Claude's
    public override string GetSkillDesription() =>
        $"The <color=#4FC3F7><b>{DisplayName}</b></color> grants herself and the plant she is <color=#4FC3F7><b>Protecting</b></color> a <color=grey><b>Shield</b></color> of <color=green><b>{maxHealth * AegisShare:F0}</b></color> for <color=green><b>{skillDuration:0.#}</b></color> seconds.\n\n" +
        $"While <color=grey><b>Shielded</b></color>, her self regeneration is doubled, and both gain <color=green><b>{(IrisStats?.aegisFireResistance ?? 0.35f) * 100f:F0}%</b></color> <color=orange><b>Fire Resistance</b></color>.";

    public override string GetPath3Description(bool details = false)
    {
        float shieldpl = (IrisStats?.path3AegisShieldPerLevel ?? 0.05f) * 100f;
        float secondspl = IrisStats?.path3SkillDurationPerLevel ?? 1f;
        string desc = details
            ? $"The <color=#4FC3F7><b>{DisplayName}</b></color> grants herself and the plant she is <color=#4FC3F7><b>Protecting</b></color> a <color=grey><b>Shield</b></color> of <color=green><b>[({(IrisStats?.baseAegisShield ?? 0.25f) * 100f:F0}%) + ({shieldpl:0.##}%/Lvl.)]</b></color> of her <color=red><b>Max Health</b></color> for <color=green><b>[({data.baseSkillDuration:0.#}) + ({secondspl:0.##}/Lvl.)]</b></color> seconds.\n\n" +
              $"While <color=grey><b>Shielded</b></color>, her self regeneration is doubled, and both gain <color=green><b>{(IrisStats?.aegisFireResistance ?? 0.35f) * 100f:F0}%</b></color> <color=orange><b>Fire Resistance</b></color>."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase the <color=grey><b>Shield</b></color> by <color=green><b>{shieldpl:0.##}%</b></color> of her <color=red><b>Max Health</b></color> per level. [<color=green><b>+{shieldpl * effectivePath3Level:0.##}%</b></color>]\n\n" +
               $"Increase its duration by <color=green><b>{Seconds(secondspl)}</b></color> per level. [<color=green><b>+{secondspl * effectivePath3Level:0.##}s</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Insects that hit either of them while <color=grey><b>Shielded</b></color> are inflicted with <color=#4FC3F7><b>Waterweight</b></color> for <color=green><b>{IrisStats?.waterweightDuration ?? 8f:F0}</b></color> seconds, reducing <color=#00CED1><b>Armor</b></color> by <color=red><b>{IrisStats?.waterweightArmorShred ?? 20f:F0}</b></color> and <color=#A0522D><b>Fall Damage Resistance</b></color> by <color=red><b>{(IrisStats?.waterweightFallDamageResistanceShred ?? 0.15f) * 100f:F0}%</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
