using UnityEngine;

public class LeafRanger : Shooter
{
    // his range reaches past the map, but his circle shows (Tommy, 2026-12-07) so the player sees what blocks his line of
    // sight: it covers the map from where he stands (Plant.RangeCircleRadius) with its red parts. the darkness circle
    // would cover it all the same, so it stays off
    public override bool ShowDarkCircle => false;
    // his circle covers the map, so it is fainter than the others' 20% (Tommy, 2026-12-08); its red parts stay as they are
    public override float RangeCircleAlpha => 0.1f;
    private LeafRangerData LRData => data as LeafRangerData;

    // Plant Growth 10.1, Leaping Arrows (Tommy, 2026-12-08, GD - Leaf Ranger Rework Prompt; his passive's bounce until
    // then): how far a bounced arrow can seek its next target, a flat 2.5 (no Passive scaling any more)
    private bool LeapingArrows => SkillTreeManager.HasUnlock(this, LeapingArrowsUnlock);
    private float BounceRadius => LRData?.baseBounceRadius ?? 2.5f;

    // projectile speed from the first bounce onward, as a % of the arrow's original speed
    private float BounceSpeedMultiplier => LRData?.bounceSpeedMultiplier ?? 0.66f;

    // Attack max level bonus, Long Shot (Tommy, 2026-12-08; it was +30 Armor Penetration): more damage for every tile the
    // arrow has travelled (its whole path, bounces and ricochets too), up to a cap
    private float LongShotPerTile => LRData?.longShotPerTile ?? 0.03f;
    private float LongShotCap => LRData?.longShotCap ?? 0.6f;

    // Passive max level bonus, Hindering Arrows (Tommy, 2026-12-08): a carrier his hit makes drop its passenger can't pick
    // up another insect for this long
    private float HinderingSeconds => LRData?.hinderingArrowsSeconds ?? 8f;

    // with Leaping Arrows, shows the bounce radius stuck to whichever insect is currently highlighted (his own red target
    // highlight), on top of it - a separate indicator from his own range circle, stuck to the target. none without it
    //
    // BounceRadius is the hypotenuse of a right triangle (see RetargetNextBounce in
    // LeafRangerProjectile), not a flat ground-plane radius: its two legs are the ground-plane
    // distance to a candidate and however high that candidate is flying. this indicator sits
    // flat on the ground under the CURRENT target, so what it should actually show is the
    // ground-plane leg left over once this target's own height has "used up" part of that
    // hypotenuse budget - a higher target leaves a smaller ground-radius for the next bounce to
    // reach, same math RetargetNextBounce uses to decide what's actually in range
    protected override float GetTargetRangeIndicatorRadius(Insect target)
    {
        if (!LeapingArrows) return 0f;
        float height = target.GetAimPoint().y - target.transform.position.y;
        float groundRadiusSq = BounceRadius * BounceRadius - height * height;
        return groundRadiusSq > 0f ? Mathf.Sqrt(groundRadiusSq) : 0f;
    }

    // no targeting needed: the skill just buffs herself
    private bool autoCastEnabled = false;
    public override bool UsesAutoCast => true;
    public override bool IsAutoCasting => autoCastEnabled;

    // skill tree node unlock ids
    public const string FocusedStrikesUnlock = "leafranger_focused_strikes";
    public const string VerdantFocusUnlock   = "leafranger_verdant_focus";
    public const string InstantSkillUnlock   = "leafranger_instant_skill";
    // 10.1 and 10.2 (Tommy, 2026-12-08): Leaping Arrows took Executioner's place, Ricochet True Flight's (gone). Executioner
    // is off the tree, kept for later (a candidate for the Skill's max level bonus): no node grants it now
    public const string LeapingArrowsUnlock  = "leafranger_leaping_arrows";
    public const string RicochetUnlock       = "leafranger_ricochet";
    public const string ExecutionerUnlock    = "leafranger_executioner";

    private const float ExecutionerHealthThreshold = 0.1f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        basePassiveDuration = 8f;
        Entity.OnEntityHit += OnAnyEntityHit;

        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityHit -= OnAnyEntityHit;
    }

    private void OnAnyEntityHit(EntityEventData data)
    {
        if (data.source != this) return;
        // passive, base kit (Tommy, 2026-12-08): a hit of his on a carrier (Duskdarter, Darkling Beetle) makes it drop the
        // insect it carries; a damage over time tick of his is no hit (Claude's pick, proposal)
        if (data.target is ICarrierInsect carrier && carrier.CarriedInsect != null
            && (data.tags == null || System.Array.IndexOf(data.tags, DamageTag.DoT) < 0))
        {
            carrier.DropCarriedInsect();
            // Hindering Arrows, passive max level: only when his hit breaks a tie, and a later hit doesn't start the time
            // again (Tommy, 2026-12-08; ICarrierInsect.HoldPickups)
            if (IsPath2Maxed) carrier.HoldPickups(HinderingSeconds);
        }
        // Executioner: any hit of his own that leaves an insect below 10% Health finishes it off
        if (!SkillTreeManager.HasUnlock(this, ExecutionerUnlock)) return;
        if (data.target is not Insect insect || !insect.IsAlive) return;
        if (insect.health > 0f && insect.health <= insect.maxHealth * ExecutionerHealthThreshold) insect.Kill(this);
    }

    public override void UpdateStats()
    {
        // passive grants a flat base crit bonus at level 0 plus/Lvl. scaling.
        // set before base.UpdateStats so the derived criticalChance picks it up
        baseCriticalChance = data.baseCriticalChance
            + (LRData?.baseCritChanceBonus ?? 0.1f)
            + (LRData?.path2CritChancePerLevel ?? 0.05f) * effectivePath2Level;

        // the attack's max level bonus is Long Shot now (on the arrow), no longer +30 Armor Penetration (Tommy, 2026-12-08)
        base.UpdateStats();
    }

    protected override void Update()
    {
        base.Update();
        basePiercing = data.basePiercing + effectivePath2Level;

        if (autoCastEnabled && SkillReady && HasValidTarget())
            TriggerSkill();
    }

    // only auto-casts while at least one actual enemy insect is alive anywhere on the map - no
    // point spending the cooldown on an attack speed buff with nothing around to shoot
    private bool HasValidTarget()
    {
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect != null && insect.IsAlive && insect.team != Team.Friendly)
                return true;
        }
        return false;
    }

    // click Auto Cast to toggle it on, click again to turn it off — no target to pick
    public override void ToggleAutoCast() => autoCastEnabled = !autoCastEnabled;

    public override AutoCastState CaptureAutoCastState() =>
        new AutoCastState { enabled = autoCastEnabled };

    public override void RestoreAutoCastState(AutoCastState state)
    {
        if (!state.enabled) return;
        autoCastEnabled = true;
    }

    public override bool IsValidNightTarget(Insect insect, float distance) => !cannotTargetInsects;

    // his vision can never be impaired - blocks any accuracy-reducing debuff outright rather than
    // just resisting it, so Accuracy can never be lowered below base no matter what lands on him.
    // nothing in the game currently targets a plant with these (Blind/BlindingPollenEffect are
    // only ever applied to insects right now), but this keeps him immune the moment anything ever does
    public override void ApplyEffect(StatusEffect effect)
    {
        if (effect is BlindEffect || effect is BlindingPollenEffect) return;
        base.ApplyEffect(effect);
    }

    protected override void OnShoot()
    {
        if (!IsPath2Maxed) return;
        VerdantFervorEffect existing = GetEffect<VerdantFervorEffect>();
        if (existing != null)
            existing.AddStack();
        else
            ApplyEffect(new VerdantFervorEffect(this, passiveDuration, 1, this));
    }

    protected override void Shoot(Vector3 target)
    {
        if (HasEffect<RapidFocusEffect>() && IsPath3Maxed)
        {
            FireVolley(target);
            return;
        }
        FireArrow(FindTarget(), target);
    }

    private void FireVolley(Vector3 target)
    {
        Vector3 baseDir = (target - transform.position).normalized;
        int arrowCount = 5;
        int centerIndex = arrowCount / 2;
        float totalSpread = 30f;
        float spacing = totalSpread / (arrowCount - 1);
        float startAngle = -totalSpread / 2f;
        GameObject primaryTarget = FindTarget();

        for (int i = 0; i < arrowCount; i++)
        {
            float angle = startAngle + spacing * i;
            Vector3 rotatedDir = Quaternion.Euler(0f, 0f, angle) * baseDir;
            Vector3 arrowTarget = transform.position + rotatedDir * maxRange;
            FireArrow(i == centerIndex ? primaryTarget : null, arrowTarget);
        }
    }

    private void FireArrow(GameObject targetObj, Vector3 targetPos)
    {
        GameObject projectile = Instantiate(projectilePrefab, transform.position, Quaternion.identity);
        LeafRangerProjectile arrow = projectile.GetComponent<LeafRangerProjectile>();
        if (arrow != null)
        {
            arrow.SetTarget(targetObj);
            arrow.Initialize(targetPos, attackDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, this);
            arrow.SetUp(LeapingArrows, BounceRadius, BounceSpeedMultiplier, SkillTreeManager.HasUnlock(this, RicochetUnlock),
                IsPath1Maxed ? LongShotPerTile : 0f, LongShotCap);
        }
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage   = data.baseAttackDamage   + (LRData?.path1AttackDamagePerLevel  ?? 5f)    * level;
        baseAttackSpeed    = data.baseAttackSpeed    + (LRData?.path1AttackSpeedPerLevel   ?? 0.05f) * level;
    }

    public override void OnPath2Upgrade(int level) { }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (LRData?.path3SkillDurationPerLevel ?? 0.5f) * level;
    }

    public override void ActivateSkill()
    {
        skillCooldownTimer = skillCooldown;
        float aspl = LRData?.path3AttackSpeedBonusPerLevel ?? 0.25f;
        float bonus = (LRData?.baseSkillAttackSpeedBonus ?? 3f) + aspl * effectivePath3Level + skillDamageMultiplier * magicPower;
        ApplyEffect(new RapidFocusEffect(this, skillDuration, 1, this, bonus));
    }

    public override string GetName() => TitleName("green");

    public override string GetDescription() =>
        $"The {GetName()} shoots slow but precise arrow shots from across the garden.";

    public override string GetPath1Name() => "Attack";
    public override string GetPath2Name() => "Passive";
    public override string GetPath3Name() => "Skill";

    public override string GetAttackDescription() =>
        $"Shoots slow but precise and fierce arrows at his target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl = LRData?.path1AttackDamagePerLevel ?? 5f;
        float aspl = LRData?.path1AttackSpeedPerLevel  ?? 0.05f;
        string desc = details
            ? $"Shoots slow but precise and fierce arrows at his target, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"<color=green><b>Long Shot:</b></color> his arrows deal <color=green><b>{LongShotPerTile * 100f:0.#}%</b></color> more damage for every tile they travel, up to <color=green><b>{LongShotCap * 100f:F0}%</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPassiveDescription()
    {
        float baseCrit = LRData?.baseCritChanceBonus    ?? 0.1f;
        float critpl   = LRData?.path2CritChancePerLevel ?? 0.05f;
        float totalCrit = baseCrit + critpl * effectivePath2Level;
        return $"The {GetName()}'s vision can never be impaired.\n\n" +
               $"His hits make carriers drop the insect they are carrying.\n\n" +
               $"Gains <color=green><b>{totalCrit * 100f:F0}%</b></color> <color=green>Base Critical Chance</color>, and <color=green><b>{piercing}</b></color> <color=green>Piercing</color>.";
    }

    public override string GetPath2Description(bool details = false)
    {
        float baseCrit = LRData?.baseCritChanceBonus    ?? 0.1f;
        float critpl   = LRData?.path2CritChancePerLevel ?? 0.05f;
        float totalCrit = baseCrit + critpl * effectivePath2Level;
        string desc = details
            ? $"The {GetName()}'s vision can never be impaired.\n\n" +
              $"His hits make carriers drop the insect they are carrying.\n\n" +
              $"Gains <color=green><b>[({baseCrit * 100f:F0}%) + ({critpl * 100f:F0}%/Lvl.)]</b></color> <color=green>Base Critical Chance</color>, and <color=green><b>[(0) + (1/Lvl.)]</b></color> <color=green>Piercing</color>."
            : GetPassiveDescription();
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green>Piercing</color> by <color=green><b>1</b></color> per level. [<color=green><b>+{effectivePath2Level}</b></color>]\n\n" +
               $"Increase <color=green>Base Critical Chance</color> by <color=green><b>{critpl * 100f:F0}%</b></color> per level. [<color=green><b>+{critpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Upon shooting, grant a level of <color=green><b>Verdant Fervor</b></color>, increasing <b>Total Attack Speed</b> by <color=green><b>3%</b></color> per level for <color=green><b>{passiveDuration:F0}s</b></color>.\n\n<color=green><b>Hindering Arrows:</b></color> when his arrow makes a carrier drop its passenger, it cannot pick up another insect for <color=green><b>{HinderingSeconds:0.#}</b></color> seconds.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetSkillDesription()
    {
        float aspl  = LRData?.path3AttackSpeedBonusPerLevel ?? 0.25f;
        float baseAS = LRData?.baseSkillAttackSpeedBonus    ?? 3f;
        return $"Enter a state of <color=green><b>Rapid Focus</b></color>, increasing <color=green>Attack Speed</color> by <color=green><b>{(baseAS + aspl * effectivePath3Level) * 100f + skillDamageMultiplier * magicPower * 100f:F0}%</b></color>, for <color=green><b>{skillDuration}</b></color> seconds.";
    }

    public override string GetPath3Description(bool details = false)
    {
        float aspl  = LRData?.path3AttackSpeedBonusPerLevel ?? 0.25f;
        float durpl = LRData?.path3SkillDurationPerLevel    ?? 0.5f;
        float baseAS = LRData?.baseSkillAttackSpeedBonus    ?? 3f;
        string desc = details
            ? $"Enter a state of <color=green><b>Rapid Focus</b></color>, increasing <color=green>Attack Speed</color> by <color=green><b>[({baseAS * 100f:F0}%) + ({aspl * 100f:F0}%/Lvl.) + <color=#FFB6C1>{skillDamageMultiplier * 100f:F0}% Magic Power</color>]</b></color>, for <color=green><b>[({data.baseSkillDuration:F1}) + ({durpl:F1}/Lvl.)]</b></color> seconds."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase Attack Speed bonus by <color=green><b>{aspl * 100f:F0}%</b></color> per level. [<color=green><b>+{aspl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase duration by <color=green><b>{durpl:F1}</b></color> seconds per level. [<color=green><b>+{durpl * effectivePath3Level:F1}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, "While the skill is active, shots instead fire a volley of <color=green><b>5</b></color> arrows in a <color=green><b>30°</b></color> cone.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
