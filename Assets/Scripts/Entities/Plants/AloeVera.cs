using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the water gun aloe vera (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt). her attack is a volley of fast water
// shots at one target (AloeWaterShot): damage on an insect, healing on a plant or friendly minion. her passive is the
// puddles they leave (AloePuddle). her skill is the Hydrating Tsunami (AloeTsunami), aimed as a line. she is a Shooter
// (Tommy, 2026-12-11): she needs a clear line to whatever she shoots, ally or insect, and her shots crash into what's in
// the way. one attack is one volley
public class AloeVera : Shooter
{
    // a shot's healing, for the tooltips and the shots (fed by Restorative Mist through healAmountAdder)
    [Header("Aloe Vera")]
    public float healAmount;
    // fed by the Restorative Mist skill tree node (StatType.HealAmountFlat)
    public float healAmountAdder;

    private bool _isSkillTargeting = false;
    private readonly HashSet<Plant> _highlightedPlants = new HashSet<Plant>();
    // reused every frame by UpdateHighlights instead of a new set each time
    private readonly HashSet<Plant> _desiredHighlights = new HashSet<Plant>();

    private bool autoCastEnabled = false;
    private Vector3 autoCastPosition;
    public override bool UsesAutoCast => true;
    public override bool IsAutoCasting => autoCastEnabled;

    private Coroutine _volley;
    // what FindTarget picked last, for the volley Shoot starts right after
    private GameObject _aimedAt;

    private AloeVeraData AVData => data as AloeVeraData;
    private float DrizzleBarrierDuration => 16f * (1f + skillDurationMultiplier) + skillDurationAdder;

    // skill tree unlock ids
    public const string PressureNozzleUnlock   = "aloevera_pressure_nozzle";
    public const string LingeringPuddlesUnlock = "aloevera_lingering_puddles";
    public const string InstantSkillUnlock     = "aloevera_instant_skill";
    public const string RogueWaveUnlock        = "aloevera_rogue_wave";
    public const string CleansingTideUnlock    = "aloevera_cleansing_tide";

    protected override void Awake()
    {
        base.Awake();
        LoadData();

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    // her numbers, each from her data with the code's own default when there is none

    private float ShotAttackDamageShare         => AVData?.shotAttackDamageShare         ?? 0.2f;
    private float ShotDamageMaxHealthScaling    => AVData?.shotDamageMaxHealthScaling    ?? 0.02f;
    private float ShotHealMaxHealthScaling      => AVData?.shotHealMaxHealthScaling      ?? 0.012f;
    private float ShotHealMagicPowerScaling     => AVData?.shotHealMagicPowerScaling     ?? 0.014f;
    private float TsunamiDamageMaxHealthScaling => AVData?.tsunamiDamageMaxHealthScaling ?? 0.10f;
    private float TsunamiHealMaxHealthScaling   => AVData?.tsunamiHealMaxHealthScaling   ?? 0.10f;
    private float ShotDamageMaxHealthBonus      => maxHealth * ShotDamageMaxHealthScaling;
    // a shot's damage (Tommy, 2026-12-11): 20% of her Attack Damage and 2% of her Max Health
    public float ShotDamage                     => attackDamage * ShotAttackDamageShare + ShotDamageMaxHealthBonus;
    private float ShotHealPerLevel              => AVData?.path1ShotHealPerLevel ?? 1f;
    private float ShotHealBonus                 => magicPower * ShotHealMagicPowerScaling + maxHealth * ShotHealMaxHealthScaling;

    private bool PressureNozzle   => SkillTreeManager.HasUnlock(this, PressureNozzleUnlock);
    private bool LingeringPuddles => SkillTreeManager.HasUnlock(this, LingeringPuddlesUnlock);
    private bool RogueWave        => SkillTreeManager.HasUnlock(this, RogueWaveUnlock);
    private bool CleansingTide    => SkillTreeManager.HasUnlock(this, CleansingTideUnlock);

    private int BaseShotsPerVolley => AVData?.shotsPerVolley ?? 5;
    private int MaxLevelShots      => AVData?.path1MaxShotsPerVolley ?? 8;
    private int NozzleShots        => AVData?.pressureNozzleShots ?? 1;
    public int ShotsPerVolley =>
        (IsPath1Maxed ? MaxLevelShots : BaseShotsPerVolley) + (PressureNozzle ? NozzleShots : 0);
    private float ShotInterval => AVData?.shotInterval ?? 0.08f;
    private float MissingHealthHeal => AVData?.path2MissingHealthHeal ?? 0.03f;

    // puddles (radii; the texts give them as tiles across, Tommy: 1 across, up to 2)
    public float PuddleStartRadius  => AVData?.puddleStartRadius ?? 0.5f;
    public float PuddleGrowthPerHit => AVData?.puddleGrowthPerHit ?? 0.2f;
    private float PuddleMaxRadiusPerLevel => AVData?.path2PuddleMaxRadiusPerLevel ?? 0.1f;
    public float PuddleMaxRadius =>
        (LingeringPuddles ? (AVData?.lingeringPuddlesMaxRadius ?? 1.5f) : (AVData?.puddleMaxRadius ?? 1f))
        + PuddleMaxRadiusPerLevel * effectivePath2Level;
    private float LingeringExtraDuration => AVData?.lingeringPuddlesExtraDuration ?? 2f;
    public float PuddleDuration => (AVData?.puddleDuration ?? 4f) + (LingeringPuddles ? LingeringExtraDuration : 0f);
    public int MaxPuddles => AVData?.maxPuddles ?? 4;
    // the puddles' healing a second (Tommy, 2026-12-11): 6, +1 per Passive level, +0.8% of her Max Health, +2% of her Magic Power
    private float PuddleBaseHeal => AVData?.basePuddleHealPerSecond ?? 6f;
    private float PuddleHealPerLevel => AVData?.path2PuddleHealPerLevel ?? 1f;
    private float PuddleHealMaxHealthScaling => AVData?.puddleHealMaxHealthScaling ?? 0.008f;
    private float PuddleHealMagicPowerScaling => AVData?.puddleHealMagicPowerScaling ?? 0.02f;
    private float PuddleHealBonus => maxHealth * PuddleHealMaxHealthScaling + magicPower * PuddleHealMagicPowerScaling;
    public float PuddleHealPerSecond => PuddleBaseHeal + PuddleHealPerLevel * effectivePath2Level + PuddleHealBonus;
    private float PuddleCoolingPerLevel => AVData?.path2PuddleCoolingPerLevel ?? 0.3f;
    public float PuddleCoolingPerSecond => (AVData?.puddleCoolingPerSecond ?? 1.5f) + PuddleCoolingPerLevel * effectivePath2Level;
    private float CleansingTideRate => AVData?.cleansingTideDepletionRate ?? 2f;
    public float PuddleDebuffDepletionRate => CleansingTide ? CleansingTideRate : 1f;

    // hydrating tsunami
    private float TsunamiBaseDamage   => AVData?.baseTsunamiDamage ?? 60f;
    private float TsunamiBaseHeal     => AVData?.baseTsunamiHeal ?? 40f;
    private float TsunamiDamagePerLevel => AVData?.path3TsunamiDamagePerLevel ?? 20f;
    private float TsunamiHealPerLevel   => AVData?.path3TsunamiHealPerLevel ?? 10f;
    private float TsunamiLengthPerLevel => AVData?.path3TsunamiLengthPerLevel ?? 0.5f;
    private float RogueWaveExtraWidth   => AVData?.rogueWaveExtraWidth ?? 1f;
    private float RogueWaveLengthMultiplier => AVData?.rogueWaveLengthMultiplier ?? 1.5f;
    public float TsunamiDamage => TsunamiBaseDamage + TsunamiDamagePerLevel * effectivePath3Level + maxHealth * TsunamiDamageMaxHealthScaling;
    public float TsunamiHeal   => TsunamiBaseHeal + TsunamiHealPerLevel * effectivePath3Level + maxHealth * TsunamiHealMaxHealthScaling;
    public float TsunamiWidth  => (AVData?.tsunamiWidth ?? 3f) + (RogueWave ? RogueWaveExtraWidth : 0f);
    public float TsunamiLength =>
        ((AVData?.tsunamiLength ?? 6f) + TsunamiLengthPerLevel * effectivePath3Level) * (RogueWave ? RogueWaveLengthMultiplier : 1f);
    public float TsunamiSpeed => AVData?.tsunamiSpeed ?? 6f;
    public float TsunamiKnockback => AVData?.tsunamiKnockback ?? 1.5f;
    public float TsunamiPuddleRadius => AVData?.tsunamiPuddleRadius ?? 1f;
    public float TsunamiPuddleDuration => (AVData?.tsunamiPuddleDuration ?? 4f) + (LingeringPuddles ? LingeringExtraDuration : 0f);
    private float DrizzleBarrierCap => AVData?.drizzleBarrierCap ?? 120f;

    public override void UpdateStats()
    {
        // hidden, undocumented, skill charges faster per level of rain exposure (Plant.RainSkillChargeBonus)
        float rainChargeBonus = RainSkillChargeBonus;
        skillChargeRateAdder += rainChargeBonus;

        base.UpdateStats();
        skillChargeRateAdder -= rainChargeBonus;

        // a shot's healing grows with the Attack path (Tommy, 2026-12-11)
        healAmount = (AVData?.baseShotHeal ?? 5f) + ShotHealPerLevel * effectivePath1Level + ShotHealBonus + healAmountAdder;
    }

    protected override void Update()
    {
        base.Update();
        UpdateHighlights();

        if (autoCastEnabled && SkillReady)
            CastTsunami(autoCastPosition);
    }

    // click Auto Cast to pick a target, click again to turn it off
    public override void ToggleAutoCast()
    {
        if (autoCastEnabled)
        {
            autoCastEnabled = false;
            return;
        }
        _isSkillTargeting = true;
        BeginWaveTargeting(OnAutoCastTargetConfirmed);
    }

    private void OnAutoCastTargetConfirmed(Vector3 position)
    {
        _isSkillTargeting = false;
        autoCastEnabled = true;
        autoCastPosition = position;
    }

    public override AutoCastState CaptureAutoCastState() =>
        new AutoCastState { enabled = autoCastEnabled, targetPosition = autoCastPosition };

    public override void RestoreAutoCastState(AutoCastState state)
    {
        if (!state.enabled) return;
        autoCastEnabled = true;
        autoCastPosition = state.targetPosition;
    }

    // whom she shoots, in this order, each in range and in sight: the injured plant with the lowest Health, the injured
    // friendly minion with the lowest Health, an insect by her targeting mode, and on a Hot level the hottest plant
    protected override GameObject FindTarget()
    {
        _aimedAt = PickTarget();
        return _aimedAt;
    }

    private GameObject PickTarget()
    {
        // priority 1: an injured plant (lowest health wins)
        Plant bestPlant = null;
        float lowestPlantHealth = Mathf.Infinity;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == this || plant == null || !plant.IsAlive) continue;
            if (plant.health >= plant.maxHealth) continue;
            if (Vector3.Distance(transform.position, plant.transform.position) > attackRange) continue;
            if (!CanSee(plant.transform.position)) continue;
            if (plant.health < lowestPlantHealth) { lowestPlantHealth = plant.health; bestPlant = plant; }
        }
        if (bestPlant != null) return bestPlant.gameObject;

        // priority 2 (only if no injured plant in range): an injured friendly minion
        Insect bestAlly = null;
        float lowestAllyHealth = Mathf.Infinity;
        foreach (Insect ally in Insect.friendlyInsects)
        {
            if (ally == null || !ally.IsAlive) continue;
            if (ally.health >= ally.maxHealth) continue;
            if (Vector3.Distance(transform.position, ally.transform.position) > attackRange) continue;
            if (!CanSee(ally.transform.position)) continue;
            if (ally.health < lowestAllyHealth) { lowestAllyHealth = ally.health; bestAlly = ally; }
        }
        if (bestAlly != null) return bestAlly.gameObject;

        GameObject enemyTarget = base.FindTarget();
        if (enemyTarget != null) return enemyTarget;

        // last resort: nothing hurt to heal and nothing to attack - while it's Hot, proactively
        // cool down whichever plant in range is currently running the highest temperature
        if (WeatherManager.instance != null && WeatherManager.instance.temperature == TemperatureType.Hot)
        {
            Plant hottest = null;
            float highestTemp = Mathf.NegativeInfinity;
            foreach (Plant plant in Plant.allPlants)
            {
                if (plant == this || plant == null || !plant.IsAlive) continue;
                if (Vector3.Distance(transform.position, plant.transform.position) > attackRange) continue;
                if (!CanSee(plant.transform.position)) continue;
                if (plant.temperature > highestTemp) { highestTemp = plant.temperature; hottest = plant; }
            }
            if (hottest != null) return hottest.gameObject;
        }

        return null;
    }

    // one attack is one volley at what FindTarget just picked (the Shooter calls it once its cooldown is up, and plays the
    // attack sound once)
    protected override void Shoot(Vector3 target)
    {
        if (_volley != null) StopCoroutine(_volley);
        _volley = StartCoroutine(Volley(_aimedAt));
    }

    // the volley's shots, a short beat apart, all at one target. if it dies or goes out of sight before the volley is
    // done, the rest go to whatever she would pick next. a fast enough Attack Speed squeezes the beat so a volley ends
    // before the next
    private IEnumerator Volley(GameObject first)
    {
        int shots = ShotsPerVolley;
        float interval = Mathf.Min(ShotInterval, attackCooldown * 0.8f / Mathf.Max(1, shots));
        Entity target = first != null ? first.GetComponent<Entity>() : null;
        for (int i = 0; i < shots; i++)
        {
            if (i > 0) yield return WaitUnfrozen(interval);
            if (!IsAlive || IsStunned) break;
            if (!Alive(target) || !Seen(target))
            {
                GameObject next = PickTarget();
                target = next != null ? next.GetComponent<Entity>() : null;
                if (target == null) break;
            }
            FaceAttackTarget(target.gameObject);
            ShootAt(target);
        }
        _volley = null;
    }

    private static bool Alive(Entity e) =>
        e != null && (e is Plant p ? p.IsAlive : e is Insect i ? i.IsAlive : e.health > 0f);

    // in her sight: an insect by the line to its body (a flyer's low part only), anything else by its spot on the ground
    private bool Seen(Entity e) =>
        e is Insect insect && insect.team != Team.Friendly ? InSight(insect) : CanSee(e.transform.position);

    private static bool Heals(Entity target) =>
        target is Plant || (target is Insect ins && ins.team == Team.Friendly);

    private void ShootAt(Entity target)
    {
        bool heal = Heals(target);
        float amount = heal ? healAmount : ShotDamage;
        float missingShare = heal && IsPath2Maxed ? MissingHealthHeal : 0f;
        AloeWaterShot.Fire(this, target, heal, amount, missingShare, ShotDamage);
    }

    public override void OnPath1Upgrade(int level)
    {
        // her healing (UpdateStats), range and Max Health (Tommy, 2026-12-11)
        baseAttackRange = data.baseAttackRange + level * (AVData?.path1AttackRangePerLevel ?? 0.2f);

        // same pattern Saguaro.OnPath2Upgrade uses: baseMaxHealth is recomputed from scratch off
        // the full level each call, but health only ever receives the flat per-level increment -
        // correct as long as this fires once per level-up transition, same assumption that
        // pattern already relies on
        float hppl = AVData?.path1MaxHealthPerLevel ?? 20f;
        baseMaxHealth = data.baseMaxHealth + hppl * level;
        health += hppl;
    }

    // skill

    public override string GetPath3Name() => "Hydrating Tsunami";

    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        _isSkillTargeting = true;
        BeginWaveTargeting(OnTargetConfirmed);
    }

    protected override bool PlaysSkillSoundOnCast => true;

    // aimed as a line from her, as wide and long as the wave (like the Saguaro's slam line)
    private void BeginWaveTargeting(System.Action<Vector3> onConfirm)
    {
        float length = TsunamiLength;
        SkillTargetingManager.instance.BeginTargeting(length, onConfirm, transform.position, length, asLine: true,
            lineWidth: TsunamiWidth, fixedLineLength: length);
    }

    private void OnTargetConfirmed(Vector3 position)
    {
        _isSkillTargeting = false;
        CastTsunami(position);
    }

    // shared by the manual skill cast and auto cast, does not reopen targeting on its own
    private void CastTsunami(Vector3 toward)
    {
        if (!IsAlive || !SkillReady) return;
        Vector2 dir = toward - transform.position;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        skillCooldownTimer = skillCooldown;
        // her skill sound as the wave goes out, from the button and from auto cast alike (Tommy: waveMovingWater)
        if (data != null) SfxPlayer.Play(data.skillSound, transform.position);
        AloeTsunami.Cast(this, dir.normalized);
    }

    // heals target and says how much went past its max health (the Tsunami's Drizzle Barrier)
    private bool _catchingOverflow;
    private float _caughtOverflow;
    public float HealCatchingOverflow(Entity target, float amount)
    {
        _catchingOverflow = true;
        _caughtOverflow = 0f;
        target.Heal(amount, this);
        _catchingOverflow = false;
        return _caughtOverflow;
    }

    public override void OnHealOverflow(Entity healed, float overflow)
    {
        base.OnHealOverflow(healed, overflow);
        if (_catchingOverflow) _caughtOverflow += overflow;
    }

    // inside the wave aimed along dir: ahead of her, no further than its length, within half its width
    private bool InWave(Vector2 at, Vector2 dir)
    {
        Vector2 offset = at - (Vector2)transform.position;
        float along = Vector2.Dot(offset, dir);
        float across = Mathf.Abs(offset.x * dir.y - offset.y * dir.x);
        return along >= 0f && along <= TsunamiLength && across <= TsunamiWidth * 0.5f;
    }

    private void UpdateHighlights()
    {
        if (!SkillTargetingManager.instance.IsTargeting) _isSkillTargeting = false;

        bool isSelected = IsSelected;

        // nothing to show and nothing shown, so there is nothing to add or clear
        if (!_isSkillTargeting && !isSelected && _highlightedPlants.Count == 0) return;

        HashSet<Plant> desired = _desiredHighlights;
        desired.Clear();
        Color highlightColor = Color.cyan;

        if (_isSkillTargeting || (autoCastEnabled && isSelected))
        {
            Vector3 toward = _isSkillTargeting ? SkillTargetingManager.instance.GetMouseWorldPosition() : autoCastPosition;
            Vector2 dir = toward - transform.position;
            if (dir.sqrMagnitude > 0.0001f)
            {
                dir.Normalize();
                foreach (Plant plant in Plant.allPlants)
                {
                    if (plant == null || plant == this) continue;
                    if (InWave(plant.transform.position, dir)) desired.Add(plant);
                }
            }
            highlightColor = _isSkillTargeting ? Color.cyan : Color.yellow;
        }
        else if (isSelected)
        {
            foreach (Plant plant in Plant.allPlants)
            {
                if (plant == null) continue;
                if (Vector2.Distance(transform.position, plant.transform.position) <= attackRange)
                    desired.Add(plant);
            }
            highlightColor = Color.cyan;
        }

        foreach (Plant p in _highlightedPlants)
            if (p != null && !desired.Contains(p)) p.ClearHighlight();

        foreach (Plant p in desired)
            p.SetHighlight(highlightColor);

        _highlightedPlants.Clear();
        foreach (Plant p in desired)
            _highlightedPlants.Add(p);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (Plant p in _highlightedPlants)
            if (p != null) p.ClearHighlight();
    }

    // texts

    public override string GetName() => TitleName("#4FC3F7");

    public override string GetDescription() =>
        $"The {GetName()} fires a water gun: quick volleys of water that hurt insects and heal plants, leaving cooling puddles where they land. She heals injured allies before she engages insects.";

    public override string GetAttackDescription() =>
        $"Fires a volley of <color=green><b>{ShotsPerVolley}</b></color> water shots at one target. Each shot deals <color={PlantData.ElementalColor(elementalType)}><b>{ShotDamage:F0}</b></color> [<color=#FFB6C1><b>+{ShotDamageMaxHealthBonus:F0}</b></color>] {PlantData.DamageTypeLabel(damageType)} to an insect, or heals a plant or friendly minion for <color=green><b>{healAmount:F0}</b></color> [<color=#FFB6C1><b>+{ShotHealBonus:F0}</b></color>] Health. An insect a shot meets on its way takes the shot instead. She heals the injured ally with the lowest Health in range before she engages insects.";

    public override string GetPassiveDescription() => PassiveText(false);

    // detailed: each number as what it's made of. puddle sizes are given as tiles across (Tommy, 2026-12-11)
    private string PassiveText(bool details)
    {
        string heal = details
            ? $"<color=green><b>[({PuddleBaseHeal:0.#}) + ({PuddleHealPerLevel:0.#}/Lvl.) + <color=#FFB6C1>{PuddleHealMagicPowerScaling * 100f:0.#}% Magic Power</color> + <color=#FFB6C1>{PuddleHealMaxHealthScaling * 100f:0.#}% Max Health</color>]</b></color>"
            : $"<color=green><b>{PuddleHealPerSecond:0.#}</b></color> [<color=#FFB6C1><b>+{PuddleHealBonus:0.#}</b></color>]";
        string cool = details
            ? $"<color=#4FC3F7><b>[({AVData?.puddleCoolingPerSecond ?? 1.5f:0.#}) + ({PuddleCoolingPerLevel:0.#}/Lvl.)]</b></color>"
            : $"<color=#4FC3F7><b>{PuddleCoolingPerSecond:0.#}</b></color>";
        return $"A shot that lands on a target without a puddle of hers makes one centred on it, <color=green><b>{PuddleStartRadius * 2f:0.#}</b></color> tile across. Each further hit on that target grows it by <color=green><b>{PuddleGrowthPerHit * 2f:0.#}</b></color>, up to <color=green><b>{PuddleMaxRadius * 2f:0.#}</b></color> tiles across, and renews its <color=green><b>{PuddleDuration:0.#}s</b></color>. Puddles stay where they are made. She keeps up to <color=green><b>{MaxPuddles}</b></color> at once; a new one dries up the oldest.\n\n" +
               $"Plants and friendly minions in a puddle are <color={AloeGellifiedEffect.TextColor}><b>Aloe Gellified</b></color>, given every <color=green><b>{AloeGellifiedEffect.RenewEvery:0.##}s</b></color> for <color=green><b>{AloeGellifiedEffect.Lasts:0.##}s</b></color>: they heal {heal} Health a second, and plants cool by {cool} degrees a second, down to <color=green><b>10</b></color>. Several of her puddles count once; another Aloe Vera's puddles add their own.";
    }

    public override string GetPath1Description(bool details = false)
    {
        float rangepl = AVData?.path1AttackRangePerLevel ?? 0.2f;
        float hppl    = AVData?.path1MaxHealthPerLevel   ?? 20f;
        string desc = details
            ? $"Fires a volley of <color=green><b>{ShotsPerVolley}</b></color> water shots at one target. Each shot deals <color={PlantData.ElementalColor(elementalType)}><b>[{ShotAttackDamageShare * 100f:0.#}% Attack Damage + <color=#FFB6C1>{ShotDamageMaxHealthScaling * 100f:0.#}% Max Health</color>]</b></color> {PlantData.DamageTypeLabel(damageType)} to an insect, or heals a plant or friendly minion for <color=green><b>[({AVData?.baseShotHeal ?? 5f:F0}) + ({ShotHealPerLevel:F0}/Lvl.) + <color=#FFB6C1>{ShotHealMagicPowerScaling * 100f:0.#}% Magic Power</color> + <color=#FFB6C1>{ShotHealMaxHealthScaling * 100f:0.#}% Max Health</color>]</b></color> Health. An insect a shot meets on its way takes the shot instead. She heals the injured ally with the lowest Health in range before she engages insects."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase each shot's <color=green><b>Base Healing</b></color> by <color=green><b>{ShotHealPerLevel:F0}</b></color> per level. [<color=green><b>+{ShotHealPerLevel * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:F1}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:F1}</b></color>]\n\n" +
               $"Increase <color=red><b>Base Max Health</b></color> by <color=red><b>{hppl:F0}</b></color> per level. [<color=red><b>+{hppl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Each volley fires <color=green><b>{MaxLevelShots}</b></color> shots instead of <color=green><b>{BaseShotsPerVolley}</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        return $"Passive:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase puddle healing by <color=green><b>{PuddleHealPerLevel:0.#}</b></color> a second per level. [<color=green><b>+{PuddleHealPerLevel * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"Increase puddle cooling by <color=#4FC3F7><b>{PuddleCoolingPerLevel:0.#}</b></color> degrees a second per level. [<color=#4FC3F7><b>+{PuddleCoolingPerLevel * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"Increase the puddles' max size by <color=green><b>{PuddleMaxRadiusPerLevel * 2f:0.#}</b></color> tiles across per level. [<color=green><b>+{PuddleMaxRadiusPerLevel * 2f * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Each shot's heal also restores <color=green><b>{MissingHealthHeal * 100f:F0}%</b></color> of the target's <color=green><b>Missing Health</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetSkillDesription() => SkillText(false);

    // detailed: the damage and healing as what they're made of
    private string SkillText(bool details)
    {
        string damage = details
            ? $"<color={PlantData.ElementalColor(elementalType)}><b>[({TsunamiBaseDamage:F0}) + ({TsunamiDamagePerLevel:F0}/Lvl.) + <color=#FFB6C1>{TsunamiDamageMaxHealthScaling * 100f:F0}% Max Health</color>]</b></color>"
            : $"<color={PlantData.ElementalColor(elementalType)}><b>{TsunamiDamage:F0}</b></color>";
        string heal = details
            ? $"<color=green><b>[({TsunamiBaseHeal:F0}) + ({TsunamiHealPerLevel:F0}/Lvl.) + <color=#FFB6C1>{TsunamiHealMaxHealthScaling * 100f:F0}% Max Health</color>]</b></color>"
            : $"<color=green><b>{TsunamiHeal:F0}</b></color>";
        return $"Targets a direction. A wave of aloe water <color=green><b>{TsunamiWidth:0.#}</b></color> tiles wide crashes forward <color=green><b>{TsunamiLength:0.#}</b></color> tiles. " +
               $"Insects it reaches take {damage} {PlantData.DamageTypeLabel(damageType)} and are knocked back <color=green><b>{TsunamiKnockback:0.#}</b></color> tiles; flying insects are hit but not knocked back. " +
               $"Plants it reaches are healed for {heal} Health and get a puddle under them, <color=green><b>{TsunamiPuddleRadius * 2f:0.#}</b></color> tiles across for <color=green><b>{TsunamiPuddleDuration:0.#}s</b></color>, that doesn't count toward her puddle limit.";
    }

    public override string GetPath3Description(bool details = false)
    {
        return $"Skill:\n\n{SkillText(details)}\n\n{UpgradesBreak}" +
               $"Increase the wave's damage by <color=green><b>{TsunamiDamagePerLevel:F0}</b></color> per level. [<color=green><b>+{TsunamiDamagePerLevel * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase the wave's healing by <color=green><b>{TsunamiHealPerLevel:F0}</b></color> per level. [<color=green><b>+{TsunamiHealPerLevel * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase the wave's length by <color=green><b>{TsunamiLengthPerLevel:0.#}</b></color> tiles per level. [<color=green><b>+{TsunamiLengthPerLevel * effectivePath3Level:0.#}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Overhealing from the wave becomes <color=#4FC3F7><b>Drizzle Barrier</b></color>, shielding the plant for up to <color=green><b>{DrizzleBarrierCap:F0}</b></color> for <color=green><b>{DrizzleBarrierDuration:F0}s</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
