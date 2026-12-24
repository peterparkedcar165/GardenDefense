using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

public class Waterlily : Shooter
{
    // a Shooter (PlantData.attackStyle; Tommy, 2026-12-18): her bubble homes on its target and needs a clear line, a
    // blocker in the way stops it. she was a Lobber from 2026-11-27, her shot rising and falling onto the target.
    // at her attack path's max level she lobs again (Tommy, 2026-12-22, in place of the stun at max Soaked stacks): her
    // bubble rises and comes down onto its target (WaterlilyProjectile), and she needs no clear line (NeedsLineOfSight)
    public bool LobsBubbles => IsPath1Maxed;
    public override bool NeedsLineOfSight => !LobsBubbles && base.NeedsLineOfSight;

    public float AoERange, baseAoERange, AoERangeMultiplier, AoERangeAdder;
    public float skillAoERadius;
    public float splashDamage;
    [SerializeField] private GameObject bubbleTrapPrefab;

    private WaterlilyData WLData => data as WaterlilyData;

    // skill tree node unlock ids
    public const string InstantSkillUnlock = "waterlily_instant_skill";
    public const string BubbleBacktrackUnlock = "waterlily_bubble_backtrack";
    // node 5.2, Drowning Prison since 2026-12-03 (was Bursting Pressure's pop hit); the id stays as it was
    public const string DrowningPrisonUnlock = "waterlily_bubble_pop_damage";
    public const string ExtraTargetUnlock = "waterlily_extra_target";
    public const string ExtendBubbleDurationUnlock = "waterlily_extend_bubble_duration";

    // Twin Bloom: 35% less attack damage, no on hit cut any more (Tommy, 2026-12-03: was 50% and 35% on hit)
    private const float ExtraTargetDamageMultiplier = 0.65f;
    // Lingering Tide (Tommy, 2026-12-03: 0.5, was 0.2)
    private const float BubbleDurationExtension = 0.5f;

    private float SplashDamageRatio => WLData?.splashDamageRatio ?? 0.35f;

    // soaked duration, split into base and magic power parts for the description brackets. soakDurationAdder is Plant
    // Growth's Deepening Chill, seconds on top (Tommy, 2026-12-01; PlantStatApplier.SoakDurationFlat)
    public float soakDurationAdder;
    private float SoakDurationBase => (WLData?.baseSoakDuration ?? 4f) + (WLData?.path2SoakDurationPerLevel ?? 0.5f) * effectivePath2Level + soakDurationAdder;
    private float SoakDurationMP   => (WLData?.soakDurationMP ?? 1f) * magicPower / 100f;
    public float SoakDuration      => SoakDurationBase + SoakDurationMP;

    // bubble prison duration and the extra damage imprisoned insects take, same base/MP split
    private float BubbleDurationMP   => (WLData?.bubbleDurationMP ?? 2f) * magicPower / 100f;
    private float BubbleDuration     => skillDuration + BubbleDurationMP;
    private float DamageTakenBase    => (WLData?.baseBubbleDamageTaken ?? 0.15f) + (WLData?.path3DamageTakenPerLevel ?? 0.05f) * effectivePath3Level;
    private float DamageTakenMP      => (WLData?.bubbleDamageTakenMP ?? 0.05f) * magicPower / 100f;
    public float BubbleDamageTaken   => DamageTakenBase + DamageTakenMP;

    // flat cap with no per level scaling; maxSoakStacksAdder is the skill tree's flat bonus on top
    // (see PlantStatApplier.MaxSlowStacksFlat)
    public int maxSoakStacksAdder;
    public int MaxSoakStacks => (WLData?.maxSoakStacks ?? 4) + maxSoakStacksAdder;

    // how many nearest insects around the main target the splash hits, +1 per attack path level
    public int SplashTargets => (WLData?.splashMaxExtraTargets ?? 2) + (WLData?.path1SplashTargetsPerLevel ?? 1) * effectivePath1Level;

    // applies or refreshes the stacking Soaked, called on both the direct hit and splash damage.
    // if this waterlily's own cap can't push the stack any higher (e.g. a lower level waterlily
    // hitting a target already stacked up by a stronger one), the level never drops, only the
    // duration refreshes
    public void ApplyStackingSoak(Insect insect)
    {
        if (insect == null || !insect.IsAlive) return;
        int currentStacks = insect.GetEffect<SoakedEffect>()?.level ?? 0;
        // Path 2 max level: inflicts two stacks per hit instead of one, still clamped to
        // MaxSoakStacks below, so it can never push a target past its actual stack cap
        int stacksPerHit = IsPath2Maxed ? 2 : 1;
        int attemptedStacks = Mathf.Min(currentStacks + stacksPerHit, MaxSoakStacks);
        int newStacks = Mathf.Max(currentStacks, attemptedStacks);
        insect.ApplyEffect(new SoakedEffect(insect, SoakDuration, newStacks, this));
    }

    // skill max bonus: Bubble Prison popping leaves the insect at this waterlily's full stack cap
    public void ApplyFullSoak(Insect insect)
    {
        if (insect == null || !insect.IsAlive) return;
        int currentStacks = insect.GetEffect<SoakedEffect>()?.level ?? 0;
        insect.ApplyEffect(new SoakedEffect(insect, SoakDuration, Mathf.Max(currentStacks, MaxSoakStacks), this));
    }

    // her bubble's splash, an on hit effect of her attack (Entity.HandleOnHitEffects calls it as the
    // bubble's damage lands): splash damage and a Soaked stack on the nearest insects around center,
    // never the insect the bubble hit itself. its reach counts height too (Insect.SplashDistance): it bursts at
    // centerLift, the height the hit insect was lifted to, so a bubble on an insect knocked high into the air doesn't
    // splash the insects on the ground under it (Tommy, 2026-12-22)
    public void Splash(Insect mainTarget, Vector3 center, float centerLift = 0f)
    {
        DamageTag[] splashTags = { DamageTag.AoE, DamageTag.PassiveDamage };

        List<Insect> splashTargets = new List<Insect>();
        foreach (Insect splashedInsect in Insect.allInsects)
        {
            if (splashedInsect == null || !splashedInsect.IsAlive || splashedInsect == mainTarget) continue;
            if (splashedInsect.SplashDistance(center, centerLift) <= AoERange)
                splashTargets.Add(splashedInsect);
        }

        // splash only hits the nearest N insects (2 base, +1 per attack path level), the
        // main target is unaffected by this cap, it always takes full damage
        if (splashTargets.Count > SplashTargets)
        {
            splashTargets.Sort((a, b) =>
                a.SplashDistance(center, centerLift).CompareTo(b.SplashDistance(center, centerLift)));
            splashTargets.RemoveRange(SplashTargets, splashTargets.Count - SplashTargets);
        }

        foreach (Insect splashedInsect in splashTargets)
        {
            splashedInsect.Damage(splashDamage, damageType, elementalType, this, true, splashTags);
            ApplyStackingSoak(splashedInsect);
        }
    }

    // an echo seed repeating her attack: the hit insect is soaked again and the bubble splashes
    // again, around where the insect is now (or where it was hit, if it died), with the hit burst
    // played again so the second splash shows. no second pop sound: repeated on hit effects play
    // no sound of their own (Tommy, 2026-11-29)
    public override void RepeatOnHitEffects(Insect target, Vector3 groundPoint, Vector3 aimPoint)
    {
        bool targetHere = target != null && target.IsAlive;
        Vector3 center = targetHere ? target.transform.position : groundPoint;
        PlaySplashBurst(targetHere ? target.GetAimPoint() : aimPoint);
        if (targetHere) ApplyStackingSoak(target);
        Splash(target, center, targetHere ? target.Lift : 0f);
    }

    // her bubble's hit burst prefab (off her projectile prefab), also the Bubble Prison's landing splash
    public GameObject SplashParticlePrefab =>
        projectilePrefab != null && projectilePrefab.GetComponent<Projectile>() is Projectile bubble ? bubble.HitParticlePrefab : null;

    // the bubble's own hit burst (off her projectile prefab), fitted to her splash radius like the
    // bubble fits it (WaterlilyProjectile.ConfigureHitParticles)
    private void PlaySplashBurst(Vector3 position)
    {
        if (projectilePrefab == null) return;
        Projectile bubble = projectilePrefab.GetComponent<Projectile>();
        if (bubble == null || bubble.HitParticlePrefab == null) return;

        GameObject obj = Instantiate(bubble.HitParticlePrefab, position, Quaternion.identity);
        ParticleSystem ps = obj.GetComponent<ParticleSystem>();
        if (ps != null) ParticleRadiusFit.FitBurstToRadius(ps, AoERange, ps.main.startLifetime.constantMax);
        float lifetime = ps != null ? ps.main.duration + ps.main.startLifetime.constantMax : 2f;
        Destroy(obj, lifetime);
    }

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        baseAoERange   = WLData?.baseAoERange ?? 0.75f;
        skillAoERadius = data.baseSkillRadius;
        Entity.OnEntityHit += OnAnyEntityHit;

        // LoadData already applied any skill tree path1LevelAdder/path2LevelAdder/
        // path3LevelAdder ("+1 Effective X Point" nodes) and recomputed
        // effectivePath1/2/3Level from them, so re-running these three hooks here bakes that
        // virtual level straight into the relevant stats
        OnPath1Upgrade(effectivePath1Level);
        OnPath2Upgrade(effectivePath2Level);
        OnPath3Upgrade(effectivePath3Level);

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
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

    protected override void Update()
    {
        base.Update();
        AoERange = baseAoERange + AoERangeAdder + (baseAoERange * AoERangeMultiplier);
    }

    private void OnAnyEntityHit(EntityEventData hit)
    {
        if (hit.source != this) return;
        if (hit.target is not Insect insect) return;

        // skill tree node 10.2: any Water damage this Waterlily deals to an insect currently caught
        // in one of her own Bubble Prisons extends that bubble's remaining duration. the bubble's own
        // Drowning Prison ticks (node 5.2) don't (Tommy, 2026-12-03)
        if (hit.elementalType == ElementalType.Water && SkillTreeManager.HasUnlock(this, ExtendBubbleDurationUnlock)
            && !BubblePrisonEffect.IsDrowningTick(hit.tags))
        {
            BubblePrisonEffect bubble = insect.GetEffect<BubblePrisonEffect>();
            if (bubble != null) bubble.duration += BubbleDurationExtension;
        }
    }

    public override void UpdateStats()
    {
        bool extraTarget = SkillTreeManager.HasUnlock(this, ExtraTargetUnlock);
        // her own factor goes on only while the stats are worked out, then comes back off: setting
        // the multiplier outright wiped what others put on it (Quick Sap's damage cut)
        float extraTargetFactor = extraTarget ? ExtraTargetDamageMultiplier : 1f;
        attackDamageTotalMultiplier *= extraTargetFactor;
        base.UpdateStats();
        attackDamageTotalMultiplier /= extraTargetFactor;
        // splash is a fixed fraction of the bubble's own damage, no per level or magic power scaling
        splashDamage = attackDamage * SplashDamageRatio;
    }

    // her look (Tommy, 2026-12-11, gd_waterlily_pack): her attack clip plays (sped up only when her attack cooldown is
    // shorter than it), and on its bubble frame the bubble leaves her mouth, growing as it flies. the target
    // is picked again then: the one she aimed at if it still lives, else whatever she would pick now, else the spot she
    // aimed at
    private const string BodyAttackTrigger = "Attack";
    private const string BodySkillTrigger = "Skill";
    private static readonly int SkillStateHash = Animator.StringToHash("Skill");
    private float FrameTime => Mathf.Max(0.01f, WLData?.animationFrameTime ?? 0.1f);

    protected override void Shoot(Vector3 target)
    {
        GameObject aimed = FindTarget();
        float clipLength = Mathf.Max(1, WLData?.attackClipFrames ?? 10) * FrameTime;
        float speed = Mathf.Max(1f, clipLength / Mathf.Max(0.01f, attackCooldown));
        PlayBodyAnimation(BodyAttackTrigger, clipLength, clipLength / speed);
        float frameTime = FrameTime / speed;
        float delay = Mathf.Max(0, WLData?.attackBubbleFrame ?? 4) * frameTime;
        BeginAttackWindup(delay, () =>
        {
            if (!IsAlive) return;
            GameObject primary = aimed != null && aimed.GetComponent<Insect>() is Insect still && still.IsAlive ? aimed : FindTarget();
            Vector3 at = primary != null ? PredictTargetPosition(primary) : target;
            if (primary != null) FaceAttackTarget(primary);
            FireBubble(primary, at, frameTime);

            // skill tree node 10.1: an extra bubble at the next-most-valid target under the same
            // targeting rule, excluding whichever insect the primary shot already picked
            if (SkillTreeManager.HasUnlock(this, ExtraTargetUnlock))
            {
                GameObject secondary = FindSecondTarget(primary);
                if (secondary != null)
                    FireBubble(secondary, PredictTargetPosition(secondary), frameTime);
            }
        });
    }

    // a pixel of the pack's 128 px frame (from the top left) in the world, as her body shows it now (mirrored when she
    // faces right): her 64 px frames are its middle, centred on her body's middle, pack pixel (64, 72 from the top)
    private Vector3 ArtPoint(Vector2 pixel)
    {
        SpriteRenderer body = MainRenderer;
        float ppu = body != null && body.sprite != null ? body.sprite.pixelsPerUnit : 64f;
        Vector2 local = new Vector2(pixel.x - 64f, 72f - pixel.y) / ppu;
        if (body != null && body.flipX) local.x = -local.x;
        Vector3 world = (body != null ? body.transform : transform).TransformPoint(local);
        world.z = transform.position.z;
        return world;
    }

    // the insect FindSecondTarget leaves out, only set for the length of that call
    private Insect _excludedTarget;

    protected override bool IsWithinAttackRange(Insect insect, float distance)
    {
        if (_excludedTarget != null && ReferenceEquals(insect, _excludedTarget)) return false;
        return base.IsWithinAttackRange(insect, distance);
    }

    // the primary's insect is turned away by IsWithinAttackRange for the length of this call,
    // instead of copying every insect into a new list on each shot
    private GameObject FindSecondTarget(GameObject exclude)
    {
        Insect excludeInsect = exclude != null ? exclude.GetComponent<Insect>() : null;

        // the old copied list never changed the forced pick (a snow bond partner's mark), so when
        // the left out insect is that forced target the copied list is still used, to pick
        // exactly as before
        if (excludeInsect != null && ReferenceEquals(excludeInsect, forcedPriorityTarget))
        {
            List<Insect> copy = new List<Insect>(Insect.allInsects);
            copy.Remove(excludeInsect);
            return FindSecondByTargeting(copy);
        }

        Insect previous = _excludedTarget;
        _excludedTarget = excludeInsect;
        try { return FindSecondByTargeting(Insect.allInsects); }
        finally { _excludedTarget = previous; }
    }

    private GameObject FindSecondByTargeting(List<Insect> pool)
    {
        switch (targeting)
        {
            case TARGETING.First:     return FindFirst(pool);
            case TARGETING.Nearest:   return FindNearest(pool);
            case TARGETING.Last:      return FindLast(pool);
            case TARGETING.Strongest: return FindStrongest(pool);
            case TARGETING.Fastest:   return FindFastest(pool);
            case TARGETING.Slowest:   return FindSlowest(pool);
            default:                  return FindBySharedTargeting(pool);
        }
    }

    // the bubble starts at her mouth and flies at once, its appear frames playing with her attack's (frameTime each)
    private void FireBubble(GameObject targetObj, Vector3 targetPos, float frameTime)
    {
        Vector3 mouth = ArtPoint(WLData?.mouthPixel ?? new Vector2(40f, 73f));
        GameObject projectile = Instantiate(projectilePrefab, mouth, Quaternion.identity);
        WaterlilyProjectile bubble = projectile.GetComponent<WaterlilyProjectile>();
        if (bubble != null)
        {
            bubble.SetTarget(targetObj);
            bubble.Initialize(targetPos, attackDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, this);
            bubble.Appear(frameTime);
        }
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + level * (WLData?.path1AttackDamagePerLevel ?? 5f);
        baseAttackRange = data.baseAttackRange + level * (WLData?.path1AttackRangePerLevel ?? 0.5f);
        // the attack path adds splash targets (SplashTargets) and, again since 2026-11-30 (Tommy), attack speed
        baseAttackSpeed = data.baseAttackSpeed + level * (WLData?.path1AttackSpeedPerLevel ?? 0.03f);
    }

    public override void OnPath2Upgrade(int level)
    {
        baseAoERange = (WLData?.baseAoERange ?? 0.75f) + level * (WLData?.path2AoERangePerLevel ?? 0.05f);
    }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (WLData?.path3SkillDurationPerLevel ?? 2f) * level;
        skillAoERadius    = data.baseSkillRadius   + (WLData?.path3RadiusPerLevel        ?? 0.2f) * level;
    }

    public override void ActivateSkill()
    {
        SkillTargetingManager.instance.BeginTargeting(skillAoERadius, OnTargetConfirmed);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the best circle among the insects other plants can reach, so
    // the trapped ones get hit, led to where they will be when the bubble lands (her charge, ChargeTime, then its flight:
    // 4 tiles a second, a second at least, as BubblePrison flies). with no other plant there, her own reach counts.
    // 3 insects or an elite (WaterlilyData.autoCastMinScore 3)
    public override AutoCastPlan PlanAutoCast()
    {
        if (bubbleTrapPrefab == null) return default;
        float release = ChargeTime;
        Vector3 from = transform.position;
        System.Func<Insect, float> lead = insect => release + Mathf.Max(Vector2.Distance(from, insect.transform.position) / 4f, 1f);
        bool others = HasOtherPlant();
        System.Func<Insect, float> inReach = insect => InSomeReach(insect.PredictPosition(lead(insect)), others) ? 1f : 0f;
        if (!AutoCastAim.BestCircle(this, from, 0f, skillAoERadius, lead, inReach, out Vector3 at, out float score))
            return default;
        return AutoCastPlan.At(at, score, () => OnTargetConfirmed(at));
    }

    private bool HasOtherPlant()
    {
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant != this && plant.IsAlive) return true;
        return false;
    }

    // a point some plant's attack range covers: another plant's, or hers when she is alone
    private bool InSomeReach(Vector2 at, bool others)
    {
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || (others && plant == this)) continue;
            if (Vector2.Distance(plant.transform.position, at) <= plant.attackRange) return true;
        }
        return false;
    }

    // her skill (Tommy, 2026-12-11, gd_waterlily_pack): her cast clip plays and she channels (no attacks), a freeze
    // holding the cast where it is. since 2026-12-22 (Tommy) the Bubble Prison itself grows over her head while she
    // charges, from nothing to full size, and fires at the aimed spot once it is full. since 2026-12-24 (Tommy) the charge
    // lasts her data's Channel Duration (ChargeTime, 1 s), the clip sped or slowed so its release frame shows right then
    private void OnTargetConfirmed(Vector3 position)
    {
        if (bubbleTrapPrefab == null) return;
        skillCooldownTimer = skillCooldown;
        float clipLength = Mathf.Max(1, WLData?.skillClipFrames ?? 22) * FrameTime;
        float release = ChargeTime;
        float releaseAtOwnSpeed = Mathf.Max(0, WLData?.skillReleaseFrame ?? 17) * FrameTime;
        float playLength = releaseAtOwnSpeed > 0f ? clipLength * release / releaseAtOwnSpeed : clipLength;
        PlayBodyAnimation(BodySkillTrigger, clipLength, playLength, interrupt: true);
        // and straight into the cast state, so it starts this frame whatever state she is in (Tommy, 2026-12-11: the cast
        // didn't show); the trigger's own Any State transition then has nothing left to do
        if (bodyAnimator != null && bodyAnimator.isInitialized && bodyAnimator.HasState(0, SkillStateHash))
            bodyAnimator.Play(SkillStateHash, 0, 0f);
        else
            Debug.LogWarning($"[Waterlily] no Skill state to play: animator {(bodyAnimator != null ? "set" : "missing")}, controller {(bodyAnimator != null && bodyAnimator.runtimeAnimatorController != null ? bodyAnimator.runtimeAnimatorController.name : "none")}", this);
        ApplyEffect(new ChannelingEffect(this, release + 0.2f, 1, this));
        StartCoroutine(ChargePrison(position, release));
    }

    // how long she charges the bubble before it fires: her data's Channel Duration (Tommy, 2026-12-24), or with none set
    // the cast clip's release frame at its own speed (17 frames, 1.7 s)
    private float ChargeTime
    {
        get
        {
            float channel = data != null ? data.channelDuration : 0f;
            return channel > 0f ? channel : Mathf.Max(0, WLData?.skillReleaseFrame ?? 17) * FrameTime;
        }
    }

    // the bubble at her ground spot, drawn over her head (skillBubblePixel), growing with the time she has charged (only
    // time she isn't Frozen Solid counts, like WaitUnfrozen), then fired at full size
    private System.Collections.IEnumerator ChargePrison(Vector3 position, float chargeTime)
    {
        GameObject obj = Instantiate(bubbleTrapPrefab, transform.position, Quaternion.identity);
        BubblePrison bubble = obj.GetComponent<BubblePrison>();
        if (bubble != null)
        {
            bubble.Charge(position, skillAoERadius, ArtPoint(WLData?.skillBubblePixel ?? new Vector2(64f, 32f)), this);
            StartGlow(bubble);
        }
        for (float t = 0f; t < chargeTime;)
        {
            yield return null;
            if (!IsAlive) break;
            if (!IsFrozenSolid) t += Time.deltaTime;
            if (bubble != null) bubble.SetGrowth(t / chargeTime);
        }
        RemoveEffect<ChannelingEffect>();
        if (bubble == null) yield break;
        if (IsAlive) bubble.Fire(BubbleDuration, BubbleDamageTaken);
        else Destroy(bubble.gameObject);
    }

    // her cast glow (Tommy, 2026-12-24): the white ball over her head with the particles gathering to it while she casts,
    // her skill clip's SkillParticles child (the pack's particle frames on its own renderer, apart from her body). its white
    // ball is kept the size of the Bubble Prison growing there and centred on it, the particles scaled with it, and the
    // bubble is drawn just in front of it. once the bubble has fired, the glow's last frames (the ball shrinking to a dot,
    // the ring) stay where the bubble left, at the size they had then
    private const string GlowChild = "SkillParticles";
    // the white ball's width in pack pixels in each of the 22 particle frames, read off
    // waterlily_skill_cast_particles_22f.png: frames 0 and 1 have none yet (frame 2's width stands in), and from 17 on the
    // bubble has fired (unused). its middle is pack pixel (64, 32) from the top left in every frame
    private static readonly int[] GlowBallPixels = { 8, 8, 8, 16, 18, 18, 20, 16, 18, 18, 20, 16, 18, 18, 19, 30, 30, 8, 8, 8, 8, 8 };
    private static readonly Vector2 GlowBallPixel = new Vector2(64f, 32f);
    private SpriteRenderer _glow;
    private bool _glowSearched;
    private BubblePrison _glowBubble;
    private bool _glowPlaced;
    private float _glowUnitsPerPixel;
    private Vector3 _glowCentre;
    private Sprite _glowFrame;
    private int _glowFrameWidth;

    private void StartGlow(BubblePrison bubble)
    {
        if (!_glowSearched)
        {
            _glowSearched = true;
            Transform child = transform.Find(GlowChild);
            _glow = child != null ? child.GetComponent<SpriteRenderer>() : null;
        }
        if (_glow == null) return;
        _glowBubble = bubble;
        _glowPlaced = false;
        bubble.DrawOver(_glow);
    }

    // the white ball's width in the frame the clip shows (the frame's number is the end of its sprite's name)
    private int GlowBallWidth(Sprite frame)
    {
        if (frame == _glowFrame) return _glowFrameWidth;
        _glowFrame = frame;
        _glowFrameWidth = 18;
        string name = frame.name;
        int cut = name.LastIndexOf('_');
        if (cut >= 0 && int.TryParse(name.Substring(cut + 1), out int index) && index >= 0 && index < GlowBallPixels.Length)
            _glowFrameWidth = GlowBallPixels[index];
        return _glowFrameWidth;
    }

    // after the animator has set this frame's glow sprite and the charge has grown the bubble
    private void LateUpdate()
    {
        if (_glow == null) return;
        Sprite frame = _glow.sprite;
        Transform glow = _glow.transform;
        if (frame == null)
        {
            if (_glowPlaced)
            {
                glow.localPosition = Vector3.zero;
                glow.localScale = Vector3.one;
                _glowPlaced = false;
                _glowBubble = null;
            }
            return;
        }
        if (_glowBubble != null && !_glowBubble.Fired && _glowBubble.DrawnCircle(out Vector3 centre, out float width))
        {
            _glowUnitsPerPixel = width / Mathf.Max(1, GlowBallWidth(frame));
            _glowCentre = centre;
            _glowPlaced = true;
        }
        if (!_glowPlaced) return;
        float ppu = frame.pixelsPerUnit;
        float scale = _glowUnitsPerPixel * ppu;
        Vector2 ballFromPivot = new Vector2(GlowBallPixel.x - frame.pivot.x, frame.rect.height - GlowBallPixel.y - frame.pivot.y) / ppu;
        float parentScale = glow.parent != null ? Mathf.Abs(glow.parent.lossyScale.x) : 1f;
        glow.localScale = Vector3.one * (scale / Mathf.Max(0.0001f, parentScale));
        Vector3 at = _glowCentre - (Vector3)(ballFromPivot * scale);
        at.z = glow.position.z;
        glow.position = at;
    }

    public override string GetName() => TitleName("#3399FF");

    public override string GetDescription() =>
        $"The {GetName()} shoots her targets with little bubbles that soak surrounding insects. She can also imprison her foes with her larger bubble, leaving them exposed to her allies.";

    public override string GetAttackDescription() =>
        $"Blow little bubbles towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetSkillDesription() =>
        $"Blow a large bubble onto a targetted area, trapping insects within the bubble and keeping them airborne for <color=green><b>{skillDuration:F1}</b></color> [<color=#FFB6C1><b>+{BubbleDurationMP:F1}</b></color>] seconds within a <color=green><b>{skillAoERadius:F1}</b></color> radius.\n\n" +
        $"Imprisoned insects take <color=green><b>{DamageTakenBase * 100f:F0}%</b></color> [<color=#FFB6C1><b>+{DamageTakenMP * 100f:F0}%</b></color>] increased damage from all sources.";

    private string SoakLine() =>
        $"Dealing damage with attacks and splash damage inflicts a stacking <color=#4FC3F7><b>Soaked</b></color> for <color=green><b>{SoakDurationBase:F1}s</b></color> [<color=#FFB6C1><b>+{SoakDurationMP:F1}s</b></color>], slowing by <color=green><b>{SoakedEffect.baseSoakSlowness * 100f:F0}%</b></color> + <color=green><b>{SoakedEffect.soakSlownessPerLevel * 100f:F0}%</b></color> per stack, up to <color=#4FC3F7><b>{MaxSoakStacks}</b></color> stacks. <color=#4FC3F7><b>Soaked</b></color> insects are grounded.";

    private string SplashLine() =>
        $"Attacks deal <color={PlantData.ElementalColor(elementalType)}><b>{splashDamage:F1}</b></color> {PlantData.DamageTypeLabel(damageType)} to the <color=green><b>{SplashTargets}</b></color> nearest insects around the target within a <color=green><b>{AoERange:F2}</b></color> radius.";

    public override string GetPassiveDescription() =>
        $"{SplashLine()}\n\n{SoakLine()}";

    public override string GetPath1Description(bool details = false)
    {
        float dmgpl     = WLData?.path1AttackDamagePerLevel ?? 5f;
        float rangepl   = WLData?.path1AttackRangePerLevel ?? 0.5f;
        float aspl      = WLData?.path1AttackSpeedPerLevel ?? 0.03f;
        int   targetspl = WLData?.path1SplashTargetsPerLevel ?? 1;
        string desc = details
            ? $"Blows little bubbles towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}, and splashing to the <color=green><b>[({WLData?.splashMaxExtraTargets ?? 2}) + ({targetspl}/Lvl.)]</b></color> nearest insects around the target <color=#FF80C0><b>On-Hit</b></color>."
            : $"Blows little bubbles towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}, and splashing to the <color=green><b>{SplashTargets}</b></color> nearest insects around the target <color=#FF80C0><b>On-Hit</b></color>.";
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{dmgpl:F0}</b></color> per level. [<color=green><b>+{dmgpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase splash targets by <color=green><b>{targetspl}</b></color> per level. [<color=green><b>+{targetspl * effectivePath1Level}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:F1}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:F1}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"{GetName()} now lobs projectiles, passing over obstacles.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float soakpl = WLData?.path2SoakDurationPerLevel ?? 0.5f;
        float aoepl  = WLData?.path2AoERangePerLevel     ?? 0.05f;
        string desc = details
            ? $"Attacks deal <color={PlantData.ElementalColor(elementalType)}><b>[{SplashDamageRatio * 100f:F0}% <color=green><b>Attack Damage</b></color>]</b></color> {PlantData.DamageTypeLabel(damageType)} to the <color=green><b>{SplashTargets}</b></color> nearest insects around the target within a <color=green><b>[({WLData?.baseAoERange ?? 0.75f:F2}) + ({aoepl:F2}/Lvl.)]</b></color> radius.\n\n" +
              $"Dealing damage with attacks and splash damage inflicts a stacking <color=#4FC3F7><b>Soaked</b></color> for <color=green><b>[({WLData?.baseSoakDuration ?? 4f:F1}) + ({soakpl:F1}/Lvl.)]</b></color> [<color=#FFB6C1><b>+{(WLData?.soakDurationMP ?? 1f):F1}s per 100 Magic Power</b></color>] seconds, slowing by <color=green><b>{SoakedEffect.baseSoakSlowness * 100f:F0}%</b></color> + <color=green><b>{SoakedEffect.soakSlownessPerLevel * 100f:F0}%</b></color> per stack, up to <color=#4FC3F7><b>{MaxSoakStacks}</b></color> stacks. <color=#4FC3F7><b>Soaked</b></color> insects are grounded."
            : GetPassiveDescription();
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=#4FC3F7><b>Soaked</b></color> duration by <color=green><b>{soakpl:F1}s</b></color> per level. [<color=green><b>+{soakpl * effectivePath2Level:F1}s</b></color>]\n\n" +
               $"Increase splash radius by <color=green><b>{aoepl:F2}</b></color> per level. [<color=green><b>+{aoepl * effectivePath2Level:F2}</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"Inflicts two stacks of <color=#4FC3F7><b>Soaked</b></color> instead of one.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float takenpl  = WLData?.path3DamageTakenPerLevel   ?? 0.05f;
        float durpl    = WLData?.path3SkillDurationPerLevel ?? 2f;
        float radiuspl = WLData?.path3RadiusPerLevel        ?? 0.2f;
        string desc = details
            ? $"Blows a large bubble onto a targeted area, trapping insects within the bubble and keeping them airborne for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> [<color=#FFB6C1><b>+{(WLData?.bubbleDurationMP ?? 2f):F1}s per 100 Magic Power</b></color>] seconds within a <color=green><b>[({data.baseSkillRadius:F1}) + ({radiuspl:F2}/Lvl.)]</b></color> radius.\n\n" +
              $"Imprisoned insects take <color=green><b>[({(WLData?.baseBubbleDamageTaken ?? 0.15f) * 100f:F0}%) + ({takenpl * 100f:F0}%/Lvl.)]</b></color> [<color=#FFB6C1><b>+{(WLData?.bubbleDamageTakenMP ?? 0.05f) * 100f:F0}% per 100 Magic Power</b></color>] increased damage from all sources."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase damage taken by imprisoned insects by <color=green><b>{takenpl * 100f:F0}%</b></color> per level. [<color=green><b>+{takenpl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase duration by <color=green><b>{durpl:F0}</b></color> seconds per level. [<color=green><b>+{durpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase bubble radius by <color=green><b>{radiuspl:F2}</b></color> per level. [<color=green><b>+{radiuspl * effectivePath3Level:F2}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, "Imprisoned insects slowly rise during the effect, taking fall damage when it ends. When the bubble pops, insects inside are left at full <color=#4FC3F7><b>Soaked</b></color> stacks.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
