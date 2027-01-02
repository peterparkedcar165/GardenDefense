using UnityEngine;
using System.Collections.Generic;

// the aloe vera (Tommy, 2026-12-11). her attack is her old lobbed water droplet again (AloeVeraProjectile; Tommy:
// "revert her attack to her old lobbing projectile", after the water gun and the holy water burst), catapulted to where
// its target will be (Fire), bursting on landing, hurting insects and healing and cooling plants in its radius. her passive is the puddles
// it leaves (AloePuddle). her skill is the Hydrating Tsunami (AloeTsunami), aimed as a line. a Lobber: no line of sight
public class AloeVera : Lobber
{
    // a droplet's healing, for the tooltips and the droplets (fed by Restorative Mist through healAmountAdder)
    [Header("Aloe Vera")]
    public float healAmount;
    // fed by the Restorative Mist skill tree node (StatType.HealAmountFlat)
    public float healAmountAdder;

    private bool _isSkillTargeting = false;
    private readonly HashSet<Plant> _highlightedPlants = new HashSet<Plant>();
    // reused every frame by UpdateHighlights instead of a new set each time
    private readonly HashSet<Plant> _desiredHighlights = new HashSet<Plant>();

    // degrees a droplet's burst cools each plant in it
    public float tempReduction;

    private AloeVeraData AVData => data as AloeVeraData;
    private float DrizzleBarrierDuration => 16f * (1f + skillDurationMultiplier) + skillDurationAdder;

    // skill tree unlock ids
    public const string LingeringPuddlesUnlock = "aloevera_lingering_puddles";
    public const string InstantSkillUnlock     = "aloevera_instant_skill";
    public const string RogueWaveUnlock        = "aloevera_rogue_wave";
    public const string CleansingTideUnlock    = "aloevera_cleansing_tide";

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        AloeLights.Load();

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    // her numbers, each from her data with the code's own default when there is none

    private float AttackMaxHealthScaling        => AVData?.attackMaxHealthScaling        ?? 0.05f;
    private float HealMaxHealthScaling          => AVData?.healMaxHealthScaling          ?? 0.04f;
    private float HealMagicPowerScaling         => AVData?.healMagicPowerScaling         ?? 0.22f;
    private float TsunamiDamageMaxHealthScaling => AVData?.tsunamiDamageMaxHealthScaling ?? 0.10f;
    private float TsunamiHealMaxHealthScaling   => AVData?.tsunamiHealMaxHealthScaling   ?? 0.10f;
    private float AttackMaxHealthBonus          => maxHealth * AttackMaxHealthScaling;
    private float HealPerLevel                  => AVData?.path1HealPerLevel ?? 5f;
    private float HealBonus                     => magicPower * HealMagicPowerScaling + maxHealth * HealMaxHealthScaling;

    private bool LingeringPuddles => SkillTreeManager.HasUnlock(this, LingeringPuddlesUnlock);
    private bool RogueWave        => SkillTreeManager.HasUnlock(this, RogueWaveUnlock);
    private bool CleansingTide    => SkillTreeManager.HasUnlock(this, CleansingTideUnlock);

    private float MissingHealthHeal => AVData?.path2MissingHealthHeal ?? 0.15f;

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

        // max Attack level: the droplet's burst radius doubled
        float path1RadiusBonus = IsPath1Maxed ? baseAoERadius : 0f;
        aoERadiusAdder += path1RadiusBonus;
        // attackDamage is worked out inside base.UpdateStats(), so the Max Health share goes in through the adder before
        // it (last frame's maxHealth, the usual one frame lag)
        float attackMaxHealthBonus = AttackMaxHealthBonus;
        attackDamageAdder += attackMaxHealthBonus;
        base.UpdateStats();
        attackDamageAdder -= attackMaxHealthBonus;
        aoERadiusAdder -= path1RadiusBonus;
        skillChargeRateAdder -= rainChargeBonus;

        // a droplet's healing grows with the Attack path (Tommy, 2026-12-11), its cooling is a flat 5 degrees
        healAmount = (AVData?.baseHealAmount ?? 32f) + HealPerLevel * effectivePath1Level + HealBonus + healAmountAdder;
        tempReduction = AVData?.baseTempReduction ?? 5f;
    }

    protected override void Update()
    {
        base.Update();
        UpdateHighlights();
    }

    // whom she lobs at, in this order, each in range: the injured plant with the lowest Health, the injured friendly
    // minion with the lowest Health, an insect by her targeting mode, and on a Hot level the hottest plant. a Lobber, so
    // CanSee is always true for her (kept for a plant category change)
    public override GameObject FindLobberTarget()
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

        GameObject enemyTarget = base.FindLobberTarget();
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

    // one attack is one droplet (the Lobber calls this once its cooldown is up, and plays the attack sound once),
    // catapulted to where its target will be when it comes down (Tommy, 2026-12-11): an insect's spot that many seconds
    // ahead along the way it walks, round its turns and corners (Insect.PredictPosition), worked out a few times over so
    // the flight time and the landing agree; a plant where it stands. the Lobber's own straight line guess isn't used
    protected override void Fire(GameObject target, Vector3 landingPos)
    {
        if (projectilePrefab == null || target == null) return;
        Entity aimed = target.GetComponent<Entity>();
        Vector3 start = BodySpot;
        Vector3 landing = target.transform.position;
        float flight = FlightTime(start, landing);
        if (aimed is Insect insect)
            for (int i = 0; i < PredictionPasses; i++)
            {
                landing = insect.PredictPosition(flight);
                if (i + 1 < PredictionPasses) flight = FlightTime(start, landing);
            }

        // a flyer is met at its body's height, where it flies (Tommy, 2026-12-11: her droplet hits flying insects)
        float endHeight = aimed is Insect flyer && flyer.isFlying ? Mathf.Max(0f, flyer.GetAimPoint().y - flyer.transform.position.y) : 0f;

        GameObject obj = Instantiate(projectilePrefab, start, Quaternion.identity);
        AloeVeraProjectile proj = obj.GetComponent<AloeVeraProjectile>();
        if (proj == null) return;
        proj.arcPeakHeight = projectileHeight;
        proj.Initialize(aimed, landing, flight, attackDamage, aoERadius, healAmount, tempReduction,
                        damageType, elementalType, this, IsPath2Maxed ? MissingHealthHeal : 0f, endHeight);
    }

    private const int PredictionPasses = 4;

    // a lob's time in the air: its length at her Projectile Speed, never under her data's minFlightDuration
    private float FlightTime(Vector3 a, Vector3 b) =>
        Mathf.Max(minFlightDuration, Vector2.Distance(a, b) / Mathf.Max(0.1f, projectileSpeed));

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

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the best line for her wave, picked each cast: the insects it
    // hits where they will be when it reaches them (it rolls out at TsunamiSpeed), and the plants it heals, each worth
    // twice its missing share of health, at most 1 (a plant at half health counts 1). a wave with only plants in it is
    // still worth it once they are hurt enough. 2 (AloeVeraData.autoCastMinScore 2)
    public override AutoCastPlan PlanAutoCast()
    {
        Vector3 from = transform.position;
        float speed = Mathf.Max(0.5f, TsunamiSpeed);
        if (!AutoCastAim.BestLine(this, from, TsunamiLength, TsunamiWidth,
                insect => Vector2.Distance(from, insect.transform.position) / speed, null, null, HealWorth, false,
                out Vector2 dir, out float score))
            return default;
        Vector3 toward = from + (Vector3)(dir * TsunamiLength);
        return AutoCastPlan.At(toward, score, () => CastTsunami(toward));
    }

    // the plants her wave along dir would heal, each worth twice its missing share of health, at most 1
    private float HealWorth(Vector2 dir, float length)
    {
        float worth = 0f;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || plant == this || !plant.IsAlive || plant.maxHealth <= 0f) continue;
            if (!InWave(plant.transform.position, dir)) continue;
            worth += Mathf.Min(1f, 2f * plant.MissingHealth / plant.maxHealth);
        }
        return worth;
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

        if (_isSkillTargeting)
        {
            Vector3 toward = SkillTargetingManager.instance.GetMouseWorldPosition();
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
            highlightColor = Color.cyan;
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
        $"The {GetName()} lobs water droplets that burst on landing, hurting insects and healing and cooling plants, and leave cooling puddles. She heals injured allies before she engages insects.";

    public override string GetAttackDescription() => AttackText(false);

    // detailed: the damage and healing as what they're made of
    private string AttackText(bool details)
    {
        string damage = details
            ? $"<color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage + <color=#FFB6C1>{AttackMaxHealthScaling * 100f:0.#}% Max Health</color>]</b></color>"
            : $"<color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> [<color=#FFB6C1><b>+{AttackMaxHealthBonus:F0}</b></color>]";
        string heal = details
            ? $"<color=green><b>[({AVData?.baseHealAmount ?? 32f:F0}) + ({HealPerLevel:F0}/Lvl.) + <color=#FFB6C1>{HealMagicPowerScaling * 100f:0.#}% Magic Power</color> + <color=#FFB6C1>{HealMaxHealthScaling * 100f:0.#}% Max Health</color>]</b></color>"
            : $"<color=green><b>{healAmount:F0}</b></color> [<color=#FFB6C1><b>+{HealBonus:F0}</b></color>]";
        return $"Lobs a water droplet to where her target will be when it lands, bursting within <color=green><b>{aoERadius:0.#}</b></color> radius. " +
               $"Insects in it, flying ones too, take {damage} {PlantData.DamageTypeLabel(damageType)}, and plants and friendly minions in it are healed for {heal} Health, plants also cooling by <color=#4FC3F7><b>{tempReduction:0.#}</b></color> degrees, down to <color=green><b>10</b></color>. " +
               $"A flying insect it lands right on is <color=#8B4513><b>Grounded</b></color> for <color=green><b>{AVData?.directHitGroundDuration ?? 3f:0.#}s</b></color>. " +
               "She heals the injured ally with the lowest Health in range before she engages insects.";
    }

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
        return $"A droplet that lands on a target without a puddle of hers makes one where it lands, <color=green><b>{PuddleStartRadius * 2f:0.#}</b></color> tile across. Each further droplet on that target grows it by <color=green><b>{PuddleGrowthPerHit * 2f:0.#}</b></color>, up to <color=green><b>{PuddleMaxRadius * 2f:0.#}</b></color> tiles across, and renews its <color=green><b>{PuddleDuration:0.#}s</b></color>. Puddles stay where they are made. She keeps up to <color=green><b>{MaxPuddles}</b></color> at once; a new one dries up the oldest.\n\n" +
               $"Plants and friendly minions in a puddle are <color={AloeGellifiedEffect.TextColor}><b>Aloe Gellified</b></color>, given every <color=green><b>{AloeGellifiedEffect.RenewEvery:0.##}s</b></color> for <color=green><b>{AloeGellifiedEffect.Lasts:0.##}s</b></color>: they heal {heal} Health a second, and plants cool by {cool} degrees a second, down to <color=green><b>10</b></color>. Several of her puddles count once; another Aloe Vera's puddles add their own.";
    }

    public override string GetPath1Description(bool details = false)
    {
        float rangepl = AVData?.path1AttackRangePerLevel ?? 0.2f;
        float hppl    = AVData?.path1MaxHealthPerLevel   ?? 20f;
        string desc = AttackText(details);
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase each droplet's <color=green><b>Base Healing</b></color> by <color=green><b>{HealPerLevel:F0}</b></color> per level. [<color=green><b>+{HealPerLevel * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:F1}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:F1}</b></color>]\n\n" +
               $"Increase <color=red><b>Base Max Health</b></color> by <color=red><b>{hppl:F0}</b></color> per level. [<color=red><b>+{hppl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Increase the droplet's burst radius to <color=green><b>{baseAoERadius * 2f:0.#}</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        return $"Special:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase puddle healing by <color=green><b>{PuddleHealPerLevel:0.#}</b></color> a second per level. [<color=green><b>+{PuddleHealPerLevel * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"Increase puddle cooling by <color=#4FC3F7><b>{PuddleCoolingPerLevel:0.#}</b></color> degrees a second per level. [<color=#4FC3F7><b>+{PuddleCoolingPerLevel * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"Increase the puddles' max size by <color=green><b>{PuddleMaxRadiusPerLevel * 2f:0.#}</b></color> tiles across per level. [<color=green><b>+{PuddleMaxRadiusPerLevel * 2f * effectivePath2Level:0.#}</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Each droplet's heal also restores <color=green><b>{MissingHealthHeal * 100f:F0}%</b></color> of the target's <color=green><b>Missing Health</b></color>.")}\n\n" +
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
