using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class AcornKnight : Aura
{
    [SerializeField] private Transform swordVisual;
    [SerializeField] private Transform shieldVisual;
    [SerializeField] private GameObject shieldProjectilePrefab;
    [SerializeField] private GameObject shieldPrefab;

    // his body animation (Body Animation section on Plant). the frame rate of his action clips,
    // and each clip's frame count plus the frames (counted from 0) where something happens: the
    // sword's down and up strikes, the shield bash's smack, and the frame the thrown shield leaves
    // his hand. each hit lands on its frame. the clips in Sprites/Plants/AcornKnight are built
    // with these same numbers
    [Header("Attack Animation")]
    [SerializeField] private float attackClipFrameRate = 12f;
    [SerializeField] private int attackClipFrames = 12;
    [SerializeField] private int downStrikeFrame = 2;
    [SerializeField] private int upStrikeFrame = 6;
    [SerializeField] private int bashClipFrames = 8;
    [SerializeField] private int bashStrikeFrame = 3;
    [SerializeField] private int throwClipFrames = 11;
    [SerializeField] private int shieldReleaseFrame = 5;
    // the shield bash's ring, a child of the Visual. no clip shows it since 2027-01-01 (AcornHit in its place, Tommy). mirrored with the body by hand, since facing
    // only flips the body's own SpriteRenderer
    [SerializeField] private SpriteRenderer shieldFxRenderer;
    [Tooltip("the pictures of the buckler's spin, which flies back to him as light")]
    [SerializeField] private Sprite[] shieldSpinFrames;
    public Sprite[] BucklerSpin => shieldSpinFrames;
    private const string BodyAttackTrigger = "Attack";
    private const string BodyBashTrigger = "Bash";
    private const string BodySkillTrigger = "Skill";
    private const string BodyShieldOutBool = "ShieldOut";
    private const string BodyGuardingBool = "Guarding";

    // a thrown shield that strikes an insect drops right in front of it, no knock back (tommy,
    // 2026-11-19): it comes to rest this far ahead of the insect along the way it walks, hopping
    // there from where it struck in a small arc this high that gravity brings back down (the arc
    // itself plays on the landed shield, see AcornKnightShield.PlayLanding)
    [Header("Shield Landing")]
    [SerializeField] private float shieldLandAhead = 0.4f;
    [SerializeField] private float shieldBounceHeight = 0.35f;

    // the screen jolts each time the thrown shield strikes an insect (Tommy, 2026-12-24: "i want screen to shake when the
    // shield hits a target"; ScreenShake.Bump: 4 game pixels, settling in 0.2 s, Tommy's numbers the same day)
    [Header("Screen Shake")]
    [Tooltip("how far the view jolts, in game pixels, each time the thrown shield strikes an insect")]
    [SerializeField] private float shieldHitShakePixels = 4f;
    [Tooltip("seconds the jolt takes to settle (0: a single frame)")]
    [SerializeField] private float shieldHitShakeSeconds = 0.2f;

    // while the throw animation plays he faces where the shield is going instead of his target,
    // and starts no attack
    private float _throwFacingUntil;
    private bool Throwing => Time.time < _throwFacingUntil;
    private bool _throwFacingRight;
    private Coroutine _throwRoutine;
    // the last swing's clip plays until then, and the next one waits for it: Vengeful Guard can have it ready sooner, but his
    // body only leaves a swing at its end, so one started before would land its hits with no swing to see (as in the throw)
    private float _swingUntil;

    private AcornKnightData AcornData => data as AcornKnightData;

    private const float SwingArcDegrees = 60f;
    // how long the placeholder sword and shield visuals take to rock through a swing. authored
    // against data.baseAttackSpeed and scaled inversely with current attackSpeed, so a faster
    // Knight swings them faster
    private const float BaseSwingDuration = 0.18f;
    private float SwingDuration
    {
        get
        {
            float baseSpeed = data != null && data.baseAttackSpeed > 0f ? data.baseAttackSpeed : attackSpeed;
            return BaseSwingDuration * (baseSpeed / Mathf.Max(0.01f, attackSpeed));
        }
    }

    // neither the sword strikes nor Shield Bash cap how many insects they can hit. the falloff
    // per extra insect just bottoms out at each one's own floor instead of ever reaching 0
    private const float SwingMinDamageMultiplier = 0.25f;
    private const float BashMinDamageMultiplier = 0.25f;
    private Coroutine _swordSetRoutine;

    private Insect _mainTarget;
    private Vector2 _facingDir = Vector2.right;
    private float _swordSwingTimer;
    private float _shieldSwingTimer;

    // counts down only while no insect is currently targeting the Knight (see IsTargetingMe).
    // reset to StanceExitDelay every frame at least one qualifying insect is targeting it, so the
    // guard drops StanceExitDelay seconds after the last one stops, not after the last hit landed
    private float _stanceExitTimer;

    private bool _shieldOut;
    private float _reequipTimer;
    private float shieldHealth, shieldRadius;
    // skill damage is a flat percent of Armor, no level scaling at all
    private const float SkillDamageArmorPercent = 1.5f;
    private AcornKnightShield _activeShield;
    // the last throw's damage, which a Crashing Buckler's landing deals again
    private float _throwDamage;

    // passive regen, no level scaling at all: a slow trickle normally, picking up to a faster
    // rate once nothing has damaged the Knight for a while. reset on every hit regardless of
    // source/amount, via the shared OnEntityHit event (filtered to hits where this is the target)
    private float _noDamageTimer;
    private float _regenTickTimer;
    private const float RegenTickInterval = 1f;

    // skill tree node unlock ids. 5b, 10a and 10b were Evasive Guard, Cleaving Strikes and Relentless
    // Bash until Tommy's 2026-11-30 rework (their node ids stay, so a save's points carry over)
    public const string InstantSkillUnlock    = "acorn_instant_skill";
    public const string CounterStanceUnlock   = "acorn_counter_stance";
    public const string MagicalBucklerUnlock  = "acorn_magical_buckler";
    public const string CrashingBucklerUnlock = "acorn_crashing_buckler";
    public const string RicochetBucklerUnlock = "acorn_ricochet_buckler";

    public float ConeFalloffPerTarget   => AcornData?.coneFalloffPerTarget   ?? 0.10f;
    public float DownStrikeDamagePercent => AcornData?.downStrikeDamagePercent ?? 0.6f;
    public float UpStrikeDamagePercent   => AcornData?.upStrikeDamagePercent   ?? 0.4f;
    public float StanceExitDelay        => AcornData?.stanceExitDelay        ?? 1f;
    public float SkillThrowRange        => AcornData?.skillThrowRange       ?? 7.5f;
    public float ShieldThrowSpeed       => AcornData?.shieldThrowSpeed       ?? 10f;
    public float ShieldStunDuration     => AcornData?.shieldStunDuration     ?? 1.5f;
    public float SkillAttackSpeedBonus =>
        (AcornData?.baseSkillAttackSpeedBonus ?? 0.2f) + (AcornData?.path3AttackSpeedBonusPerLevel ?? 0.05f) * effectivePath3Level;
    public float ShieldReequipDelay     => AcornData?.shieldReequipDelay     ?? 1f;

    public float DefensiveArmor =>
        (AcornData?.baseDefensiveArmor ?? 20f) + (AcornData?.path2DefensiveArmorPerLevel ?? 6f) * effectivePath2Level;
    // Guard Stance's Attack Speed penalty, lowered by every Path2 level (never below 0)
    public float DefensiveAttackSpeedPenaltyReductionPerLevel => AcornData?.path2DefensiveAttackSpeedPenaltyReductionPerLevel ?? 0.03f;
    public float DefensiveAttackSpeedPenalty => Mathf.Max(0f,
        (AcornData?.defensiveAttackSpeedPenalty ?? 0.75f) - DefensiveAttackSpeedPenaltyReductionPerLevel * effectivePath2Level);
    public float DefensiveAttackRangePenalty => AcornData?.defensiveAttackRangePenalty ?? 0.25f;

    // Path1's own Armor bonus (not Path2's Guard Stance bonus, which is already unavailable while
    // the shield is out) - lost entirely for as long as the shield is out
    public float AttackPathArmorBonus => (AcornData?.path1ArmorPerLevel ?? 4) * effectivePath1Level;

    // how long Shield Bash stuns every insect it hits. max level (Path2) only, see Level5Section in
    // GetPath2Description. flat, no per-level scaling, since it doesn't exist below max at all
    public float BashStunDuration => AcornData?.bashStunDuration ?? 0.15f;
    // Shield Bash's own damage is this percent of Armor (for the first/closest insect hit this
    // cast) - the separate 10%-per-extra-insect falloff (see Bash()) still applies on top of this
    public float BashDamagePercent =>
        (AcornData?.baseBashDamagePercent ?? 0.5f) + (AcornData?.path2BashDamagePercentPerLevel ?? 0.05f) * effectivePath2Level;

    // percent of max health, ticking once per second, no level scaling at all - picks up to the
    // boosted rate once nothing has damaged the Knight for RegenBoostDelay seconds
    public float BaseRegenPercent => AcornData?.baseRegenPercentPerSecond ?? 0.01f;
    public float BoostedRegenPercent => AcornData?.boostedRegenPercentPerSecond ?? 0.03f;
    public float RegenBoostDelay => AcornData?.regenBoostDelay ?? 6f;

    // skill tree node 5a (Vengeful Guard): taking Physical damage while in Guard Stance refunds
    // a slice of Attack Cooldown, rewarding tanking hits instead of just sitting on the bonus armor
    public float CounterStanceCooldownReduction => AcornData?.counterStanceCooldownReduction ?? 0.2f;
    // skill tree node 10a (Crashing Buckler): how far from where the Buckler meets the ground its
    // landing strikes
    public float BucklerImpactRadius => AcornData?.bucklerImpactRadius ?? 1.5f;
    // skill tree node 10b (Ricochet Buckler): how many more insects the Buckler bounces on to after
    // its first, and how far each bounce can reach
    public int BucklerBounces => AcornData?.bucklerBounces ?? 5;
    public float BucklerBounceRange => AcornData?.bucklerBounceRange ?? 3f;

    // toggle target like any Shooter (Nearest/First/Last/Strongest), same UI affordance
    public override bool UsesTargeting => true;

    // no attack cooldown bar under his health (tommy, 2026-11-15), unlike other aura plants
    protected override bool GetAttackBarVisible() => false;

    // shield lifetime scales with Magic Power - a raw-seconds bonus, so no /100 division (see
    // feedback_magic_power_scaling memory: only decimal-percentage stats divide)
    public float SkillDurationMP => (AcornData?.skillDurationMPMultiplier ?? 0.10f) * magicPower;

    public bool IsDefensiveStance => !_shieldOut && _stanceExitTimer > 0f;

    // cooldown starts the instant the shield is thrown (see OnTargetConfirmed), but the skill
    // button must also stay locked out past that if the shield is still alive on the field -
    // cooldown alone isn't enough once skill cooldown reduction (skill tree, etc) brings it below
    // the shield's own lifetime
    public override bool SkillReady => base.SkillReady && _activeShield == null;

    protected override void Awake()
    {
        base.Awake();
        AcornPiece.Load();
        LoadData();

        OnPath1Upgrade(effectivePath1Level);
        OnPath3Upgrade(effectivePath3Level);

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }

        _noDamageTimer = RegenBoostDelay; // starts already at the boosted rate, nothing's hit it yet
        Entity.OnEntityHit += HandleAnyEntityHit;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityHit -= HandleAnyEntityHit;
    }

    // ---------- his light (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt) ----------

    // what goes on on his body, made when there is something and gone with it
    private AcornGlow _glow;
    private AcornGlow Glow => _glow ??= AcornGlow.On(this);
    public void GlowIsOver() => _glow = null;
    private bool _guardShown;
    public bool FacesRight => MainRenderer != null && MainRenderer.flipX;

    // sparks where insects hit his guard and his buckler, at most this often each (the prompt's proposal)
    private const float SparksEvery = 0.1f;
    private float _guardSparksAt, _bucklerSparksAt;

    // none for damage over time (the prompt's proposal)
    private static bool IsInsectsHit(EntityEventData data, out Insect by)
    {
        by = data.striker != null ? data.striker : data.source as Insect;
        return by != null && by.team != Team.Friendly && System.Array.IndexOf(data.tags, DamageTag.DoT) < 0;
    }

    // at a place he holds or lies in, off towards the one that hit it
    private void SparkOnHit(EntityEventData data)
    {
        if (data.target == this)
        {
            if (!IsDefensiveStance || Time.time < _guardSparksAt || !IsInsectsHit(data, out Insect by)) return;
            _guardSparksAt = Time.time + SparksEvery;
            AcornHit.Guarded(this, FacesRight, by.BodyCenter);
        }
        else if (_activeShield != null && data.target == _activeShield)
        {
            if (Time.time < _bucklerSparksAt || !IsInsectsHit(data, out Insect by)) return;
            _bucklerSparksAt = Time.time + SparksEvery;
            AcornHit.BucklerHit(_activeShield, _activeShield.RestsOn, by.BodyCenter);
        }
    }

    private void HandleAnyEntityHit(EntityEventData data)
    {
        SparkOnHit(data);
        if (data.target != this) return;
        _noDamageTimer = 0f;

        // Vengeful Guard: the timer counts up to his cooldown, so a hit that brings his next swing closer adds to it. it took
        // away until 2026-12-27, which put the swing off (Tommy: "fix vengeful guard")
        if (IsDefensiveStance && data.damageType == DamageType.Physical && SkillTreeManager.HasUnlock(this, CounterStanceUnlock))
            attackCooldownTimer += CounterStanceCooldownReduction;
    }

    // one array each, not a new one for every insect a strike or bash hits
    private static readonly DamageTag[] SwordHitTags = { DamageTag.Melee, DamageTag.Attack };
    private static readonly DamageTag[] BashHitTags = { DamageTag.Melee, DamageTag.Attack, DamageTag.Counter, DamageTag.PassiveDamage };

    private const float MainTargetInterval = 0.15f;
    private float _mainTargetTimer;

    protected override void Update()
    {
        base.Update(); // Aura sets attackCooldown = 1 / attackSpeed

        TickTimers(Time.deltaTime);
        TickRegen(Time.deltaTime);

        // his target search runs every frame while his attack is ready, so a swing is never late, and
        // otherwise every MainTargetInterval, or at once when his target dies or leaves his reach;
        // the sword and shield still follow the target every frame
        bool attackReady = attackCooldownTimer >= attackCooldown;
        _mainTargetTimer -= Time.deltaTime;
        bool targetLost = !ReferenceEquals(_mainTarget, null)
            && (_mainTarget == null || !_mainTarget.IsAlive || !CanReachInsect(_mainTarget));
        if (attackReady || targetLost || _mainTargetTimer <= 0f)
        {
            _mainTarget = FindTarget();
            _mainTargetTimer = MainTargetInterval;
        }
        if (_mainTarget != null)
            SetFacing(_mainTarget.GetApproachPoint(transform.position));

        // no attack starts while the throw animation plays: its swing couldn't show, so its hits
        // would land with no swing (Tommy, 2026-11-27). the cooldown still fills, so he swings the
        // moment the throw ends
        bool stunned = IsStunned || IsChanneling;
        if (attackCooldownTimer < attackCooldown)
            attackCooldownTimer += Time.deltaTime;
        else if (!stunned && !Throwing && Time.time >= _swingUntil && _mainTarget != null)
        {
            FaceAttackTarget(_mainTarget.gameObject);
            Attack();
        }

        UpdateFacingVisual();
        SetBodyBool(BodyShieldOutBool, _shieldOut);
        SetBodyBool(BodyGuardingBool, IsDefensiveStance);
        UpdateBodyFacing();
        if (_guardShown == IsDefensiveStance) return;
        _guardShown = IsDefensiveStance;
        if (_guardShown) Glow.Guard(true);
        else _glow?.Guard(false);
    }

    // runs after Plant's own facing flip (base.Update), so the throw can override it
    private void UpdateBodyFacing()
    {
        SpriteRenderer body = GetMainRenderer();
        if (body == null) return;
        if (Time.time < _throwFacingUntil) body.flipX = _throwFacingRight;
        if (shieldFxRenderer != null) shieldFxRenderer.flipX = body.flipX;
    }

    private void TickTimers(float dt)
    {
        if (_reequipTimer > 0f)
        {
            _reequipTimer -= dt;
            if (_reequipTimer <= 0f)
            {
                _shieldOut = false;
                Glow.Regained();
                AcornHit.Regained(this, FacesRight);
            }
        }

        // the guard stays up as long as at least one insect is currently targeting the Knight in
        // melee, and only starts counting down the exit delay once none are
        bool anyTargeting = false;
        bool magical = SkillTreeManager.HasUnlock(this, MagicalBucklerUnlock);
        foreach (Insect insect in Insect.allInsects)
        {
            if (!IsTargetingMe(insect, magical)) continue;
            anyTargeting = true;
            break;
        }

        if (anyTargeting)
            _stanceExitTimer = StanceExitDelay;
        else if (_stanceExitTimer > 0f)
            _stanceExitTimer -= dt;
    }

    // percent-of-max-health regen, no level scaling: BaseRegenPercent normally, bumping up to
    // BoostedRegenPercent once nothing has damaged the Knight for RegenBoostDelay seconds
    // straight - reset on every hit via HandleAnyEntityHit, regardless of source or amount.
    // ticks once per RegenTickInterval (a real heal pulse, not a smooth per-frame trickle) - a
    // while loop in case a single frame's dt ever spans more than one full tick (lag spike, very
    // high game-speed multiplier)
    private void TickRegen(float dt)
    {
        if (!IsAlive) return;
        _noDamageTimer += dt;
        _regenTickTimer += dt;

        while (_regenTickTimer >= RegenTickInterval)
        {
            _regenTickTimer -= RegenTickInterval;
            float ratePercent = _noDamageTimer >= RegenBoostDelay ? BoostedRegenPercent : BaseRegenPercent;
            if (ratePercent > 0f) Heal(maxHealth * ratePercent, this, new HealTag[] { HealTag.Regeneration });
        }
    }

    // an insect "engages in targeting" the Knight when its own live target resolves to this
    // plant (Insect.target already accounts for taunts, aggressivity and range) and it would
    // deal Physical damage, or Magic damage once he has Magical Buckler (skill tree 5b, Tommy
    // 2026-11-30). other attackers never trigger the guard, regardless of range. the Magic ones are the ranged insects (Wood
    // Ant, Bombardier Beetle), which have no target of that kind, so Magical Buckler did nothing against them until
    // 2026-12-26: one counts while it charges a shot at him and until that shot lands
    private bool IsTargetingMe(Insect insect, bool magical)
    {
        if (insect == null || !insect.IsAlive) return false;
        if (insect.attackDamageType != DamageType.Physical && !(magical && insect.attackDamageType == DamageType.Magic)) return false;
        return insect is IShooterInsect shooter ? shooter.ShotTarget == this : insect.target == (IAttackable)this;
    }

    private void SetFacing(Vector2 towards)
    {
        Vector2 to = towards - (Vector2)transform.position;
        if (to.sqrMagnitude > 0.0001f)
            _facingDir = to.normalized;
    }

    // body flip is handled generically by Plant.UpdateFacingFlip (off the same
    // GetHighlightTarget() this plant already overrides) - only the sword/shield rotation
    // angle, which that generic mechanism doesn't need, is tracked here
    private void UpdateFacingVisual()
    {
        float baseAngle = Mathf.Atan2(_facingDir.y, _facingDir.x) * Mathf.Rad2Deg;

        if (swordVisual != null)
        {
            float angle = baseAngle;
            if (_swordSwingTimer > 0f)
            {
                _swordSwingTimer -= Time.deltaTime;
                float t01 = 1f - Mathf.Clamp01(_swordSwingTimer / SwingDuration);
                angle += Mathf.Sin(t01 * Mathf.PI) * SwingArcDegrees * 0.5f;
            }
            swordVisual.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        if (shieldVisual != null)
        {
            shieldVisual.gameObject.SetActive(!_shieldOut);
            float angle = baseAngle;
            if (_shieldSwingTimer > 0f)
            {
                _shieldSwingTimer -= Time.deltaTime;
                float t01 = 1f - Mathf.Clamp01(_shieldSwingTimer / SwingDuration);
                angle += Mathf.Sin(t01 * Mathf.PI) * SwingArcDegrees * 0.5f;
            }
            shieldVisual.rotation = Quaternion.Euler(0f, 0f, angle);
        }
    }

    // same toggle-target helpers every Shooter uses (Plant.FindNearest/FindFirst/FindLast/
    // FindStrongest already filter by attackRange and night visibility)
    private Insect FindTarget()
    {
        GameObject target;
        switch (targeting)
        {
            case TARGETING.First:     target = FindFirst(Insect.allInsects);     break;
            case TARGETING.Nearest:   target = FindNearest(Insect.allInsects);   break;
            case TARGETING.Last:      target = FindLast(Insect.allInsects);      break;
            case TARGETING.Strongest: target = FindStrongest(Insect.allInsects); break;
            case TARGETING.Fastest:   target = FindFastest(Insect.allInsects);   break;
            case TARGETING.Slowest:   target = FindSlowest(Insect.allInsects);   break;
            default:                  target = FindBySharedTargeting(Insect.allInsects); break;
        }
        return target != null ? target.GetComponent<Insect>() : null;
    }

    protected override GameObject GetHighlightTarget() => _mainTarget != null ? _mainTarget.gameObject : null;

    // one attack is a full set: a down strike, then an up strike, each dealing its damage the
    // moment its strike frame shows in the attack clip. in Guard Stance the attack is a single
    // Shield Bash instead, landing on the bash clip's smack frame. a clip plays at its own speed
    // and is only sped up when attacks come faster than it lasts. base.Attack() still fires right
    // away, so the cooldown reset happens the moment the attack starts
    protected override void Attack()
    {
        base.Attack();
        Insect target = _mainTarget;
        if (target == null) return;

        if (IsDefensiveStance)
        {
            _shieldSwingTimer = SwingDuration;
            float bashLength = ClipLength(bashClipFrames);
            float bashSpeed = Mathf.Max(1f, bashLength / Mathf.Max(0.01f, attackCooldown));
            PlayBodyAnimation(BodyBashTrigger, bashLength, bashLength / bashSpeed);
            _swingUntil = Time.time + bashLength / bashSpeed;
            float smackDelay = Mathf.Max(0, bashStrikeFrame) / (Mathf.Max(0.01f, attackClipFrameRate) * bashSpeed);
            Glow.WindUp(true, smackDelay);
            BeginAttackWindup(smackDelay, () =>
            {
                _glow?.LetGo();
                Insect bashed = StrikeTarget(target);
                // the star and the wave at his shield (AcornHit), whether it lands on anything or not (the prompt's proposal)
                AcornHit.Bash(this, FacesRight, attackRange);
                if (bashed != null && bashed.IsAlive) Bash(bashed);
            });
            return;
        }

        float clipLength = ClipLength(attackClipFrames);
        float speed = Mathf.Max(1f, clipLength / Mathf.Max(0.01f, attackCooldown));
        PlayBodyAnimation(BodyAttackTrigger, clipLength, clipLength / speed);
        _swingUntil = Time.time + clipLength / speed;

        if (_swordSetRoutine != null) StopCoroutine(_swordSetRoutine);
        _swordSetRoutine = StartCoroutine(SwordSetRoutine(target, speed));
    }

    private float ClipLength(int frames) => Mathf.Max(1, frames) / Mathf.Max(0.01f, attackClipFrameRate);

    // the sword's swish (data.attackSound, Tommy's swish-13, 2026-11-29) plays on each strike frame, where the sword trail
    // shows, not when the attack starts. Buckler Bash plays nothing at its start, as before; its hits play hitSound
    protected override bool PlaysOwnAttackSound => true;

    // waits for each strike frame at the clip's current playback speed, then strikes. each strike
    // covers the side its target is on at that moment, or the last side if the target died. the
    // swish plays on both strikes even then, since the clip and its trails still play
    private IEnumerator SwordSetRoutine(Insect target, float speed)
    {
        float frame = 1f / (Mathf.Max(0.01f, attackClipFrameRate) * speed);
        float facingSign = FacingSignTowards(target);

        yield return WaitForStrike(Mathf.Max(0, downStrikeFrame) * frame, GlintDownAt / speed, true);
        PlaySwordSwish();
        target = StrikeTarget(target);
        if (target != null && target.IsAlive) facingSign = FacingSignTowards(target);
        SwordStrike(target, facingSign, DownStrikeDamagePercent, true);

        yield return WaitForStrike(Mathf.Max(0, upStrikeFrame - downStrikeFrame) * frame, GlintUpAt / speed - Mathf.Max(0, downStrikeFrame) * frame, false);
        PlaySwordSwish();
        target = StrikeTarget(target);
        if (target != null && target.IsAlive) facingSign = FacingSignTowards(target);
        SwordStrike(target, facingSign, UpStrikeDamagePercent, false);

        _swordSetRoutine = null;
    }

    // a glint on his blade before each strike (Tommy, 2027-01-02), this far into the clip at its own speed
    private const float GlintDownAt = 0.06f, GlintUpAt = 0.4f;

    // WaitUnfrozen, with the glint on its way
    private IEnumerator WaitForStrike(float seconds, float glintAt, bool down)
    {
        bool shown = false;
        for (float t = 0f; t < seconds;)
        {
            yield return null;
            if (!IsFrozenSolid) t += Time.deltaTime;
            if (shown || t < glintAt) continue;
            shown = true;
            AcornHit.Glint(this, FacesRight, down);
        }
    }

    // a strike or bash whose target died while he swung goes to the insect his targeting has now, if he can reach one
    // (Tommy, 2026-12-02); with none, the sword covers the last side and the bash, as before, lands on nothing
    private Insect StrikeTarget(Insect target)
    {
        if (target != null && target.IsAlive) return target;
        if (_mainTarget == null || !_mainTarget.IsAlive || !CanReachInsect(_mainTarget)) _mainTarget = FindTarget();
        return _mainTarget != null && _mainTarget.IsAlive ? _mainTarget : target;
    }

    private void PlaySwordSwish()
    {
        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
    }

    // 1 when the target is to the Knight's right, minus 1 when to his left
    private float FacingSignTowards(Insect target)
    {
        Vector2 targetApproach = target.GetApproachPoint(transform.position);
        float facingSign = Mathf.Sign(targetApproach.x - transform.position.x);
        return facingSign == 0f ? 1f : facingSign;
    }

    // the flash of an insect his sword hits, before the red of any hit (Tommy, 2027-01-01, GD - Acorn Knight Hits Prompt)
    private static readonly Color HitGold = new Color32(255, 214, 120, 255);
    private const float HitGoldAmount = 0.7f, HitGoldTime = 0.07f;

    // one sword strike, dealing damageShare of Attack Damage (the down and up strikes split it):
    // every insect in reach on that side, the target first, then the rest closest to it first,
    // with falloff per extra insect bottoming out at SwingMinDamageMultiplier. each strike is its own attack
    // (Echo Seed counts it), and its on hit effects are as strong as its share of Attack Damage (Tommy, 2026-12-02: the
    // down swing's 60%, the up swing's 40%): his on hit effectiveness is scaled only while its hits land, then put back
    private void SwordStrike(Insect target, float facingSign, float damageShare, bool down)
    {
        _swordSwingTimer = SwingDuration;
        List<Insect> hits = InsectsInReach(target, facingSign);

        float fullOnHit = onHitEffectiveness;
        onHitEffectiveness = fullOnHit * Mathf.Max(0f, damageShare);
        try
        {
            for (int i = 0; i < hits.Count; i++)
            {
                Insect insect = hits[i];
                if (insect == null || !insect.IsAlive) continue;
                float falloff = Mathf.Max(SwingMinDamageMultiplier, 1f - ConeFalloffPerTarget * i);
                // held before the hit, which can be its end: a star and sparks where it lands, and its first moment golden (Tommy, 2027-01-01)
                BodySpot on = BodyLights.Hold(insect);
                if (!insect.Damage(attackDamage * damageShare * falloff, damageType, elementalType, this, false, SwordHitTags)) { BodyLights.Release(ref on); continue; }
                AcornHit.Sword(on, i, down, facingSign > 0f);
                insect.BrightHit(HitGold, HitGoldAmount, HitGoldTime);
            }
        }
        finally { onHitEffectiveness = fullOnHit; }
    }

    // omnidirectional: every insect in reach all around the middle of his shield (Tommy, 2027-01-02: "make it so that his attack center is
    // at the shield's center, since his buckler bash attacks around him, not in front"), the target first, then the rest closest to it first. same falloff as the sword, down to its own floor, scaling off
    // Armor instead of Attack Damage and tagged as counter damage. at Path2 max only, every
    // insect hit also gets stunned for BashStunDuration
    private void Bash(Insect target)
    {
        bool toRight = FacesRight;
        Vector2 middle = AcornHit.ShieldMiddle(this, toRight);
        List<Insect> hits = InsectsInReach(target, 0f, middle);

        for (int i = 0; i < hits.Count; i++)
        {
            Insect insect = hits[i];
            if (insect == null || !insect.IsAlive) continue;
            float falloff = Mathf.Max(BashMinDamageMultiplier, 1f - ConeFalloffPerTarget * i);
            BodySpot on = BodyLights.Hold(insect);
            bool landed = insect.Damage(armor * BashDamagePercent * falloff, damageType, elementalType, this, false, BashHitTags);
            if (landed) AcornHit.Bashed(on, i, middle, toRight);
            else BodyLights.Release(ref on);

            if (insect.IsAlive && IsPath2Maxed)
                insect.ApplyEffect(new StunEffect(insect, BashStunDuration, 1, this));
        }
    }

    // the insects a strike or bash reaches: every insect within attack range of the Knight. facingSign 0 reaches all around, 1 or minus 1 only that side of the
    // Knight (straight above or below him counts as either side). ordered target first, then
    // closest to the target, which is the order the falloff counts in. it is its own list, so a
    // hit that kills an insect can't change it mid loop. middle: where it is counted from, if not from him. the target counts there as long
    // as he himself reaches it (the prompt's proposal: the insect he bashes is always hit)
    private List<Insect> InsectsInReach(Insect target, float facingSign, Vector2? middle = null)
    {
        Vector2 own = transform.position, origin = middle ?? own;
        Vector2 center = target != null && target.IsAlive ? target.GetApproachPoint(origin) : origin;
        List<Insect> hits = new List<Insect>();

        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || MeleeOutOfReach(insect)) continue;
            Vector2 approach = insect.GetApproachPoint(origin);
            if (Vector2.Distance(origin, approach) > attackRange
                && !(middle.HasValue && insect == target && Vector2.Distance(own, insect.GetApproachPoint(own)) <= attackRange)) continue;
            if (facingSign != 0f && (approach.x - origin.x) * facingSign < 0f) continue;
            hits.Add(insect);
        }

        hits.Sort((a, b) =>
        {
            if (a == b) return 0;
            if (a == target) return -1;
            if (b == target) return 1;
            return Vector2.Distance(center, a.GetApproachPoint(origin))
                .CompareTo(Vector2.Distance(center, b.GetApproachPoint(origin)));
        });
        return hits;
    }

    public override void UpdateStats()
    {
        bool defensive = IsDefensiveStance;

        // total-attack-speed changes go through attackSpeedTotalMultiplier (bumped around
        // base.UpdateStats(), like every other total-multiplier bonus in this codebase) rather
        // than post-multiplying the already-computed attackSpeed, so they compose correctly
        // instead of also scaling flat adders applied below
        float speedBonus = 0f;
        if (defensive)  speedBonus -= DefensiveAttackSpeedPenalty;
        if (_shieldOut) speedBonus += SkillAttackSpeedBonus;

        float rangeMultiplierDelta = defensive ? -DefensiveAttackRangePenalty : 0f;
        // goes through armorAdder (bumped around base.UpdateStats(), same convention as every
        // other temporary stat change here) rather than subtracting from the already-computed
        // armor directly, so it composes correctly with armor from other sources instead of
        // clobbering them
        float armorAdderDelta = _shieldOut ? -AttackPathArmorBonus : 0f;

        attackSpeedTotalMultiplier += speedBonus;
        attackRangeTotalMultiplier += rangeMultiplierDelta;
        armorAdder += armorAdderDelta;
        base.UpdateStats();
        attackSpeedTotalMultiplier -= speedBonus;
        attackRangeTotalMultiplier -= rangeMultiplierDelta;
        armorAdder -= armorAdderDelta;

        if (defensive)
        {
            armor += Mathf.RoundToInt(DefensiveArmor);
            // Magical Buckler (skill tree 5b, Tommy 2026-11-30): Guard Stance's Armor again as Magic Armor
            if (SkillTreeManager.HasUnlock(this, MagicalBucklerUnlock))
                magicArmor += Mathf.RoundToInt(DefensiveArmor);
        }

        skillDuration += SkillDurationMP;

        if (IsPath1Maxed)
            attackDamage += armor * 0.33f;
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + level * (AcornData?.path1AttackDamagePerLevel ?? 8f);
        baseAttackSpeed  = data.baseAttackSpeed  + level * (AcornData?.path1AttackSpeedPerLevel  ?? 0.05f);
        baseArmor        = data.baseArmor        + level * (AcornData?.path1ArmorPerLevel        ?? 4);
    }

    public override void OnPath3Upgrade(int level)
    {
        float durPerLevel     = AcornData?.path3SkillDurationPerLevel ?? 2f;
        float hpPerLevel      = AcornData?.path3HealthPerLevel        ?? 50f;

        baseSkillDuration = data.baseSkillDuration + durPerLevel * level;
        shieldHealth      = data.baseSkillHealth   + hpPerLevel  * level;
        shieldRadius      = data.baseSkillRadius; // flat, no longer scales with level
    }

    // line skill shot: player aims a point (clamped to SkillThrowRange, a flat distance
    // independent of melee attackRange), the shield is fired straight at it and stops at the
    // first insect it touches (ShieldThrowProjectile has no piercing), or at the clamped point
    // itself (max range) if it hits nothing - either way it then falls to the ground there
    // his skill sound plays on the throw's release frame (ReleaseShieldRoutine), not when the aim begins
    protected override bool PlaysSkillSoundOnCast => true;

    public override void ActivateSkill()
    {
        if (!SkillReady || _shieldOut) return;
        SkillTargetingManager.instance.BeginTargeting(SkillThrowRange, OnTargetConfirmed, transform.position, SkillThrowRange, asLine: true, lineWidth: GetProjectileLineWidth(), lineStopsAtObstaclesFor: this);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the insect attacking a plant, else the strongest, among the
    // insects he sees within his attack range (Tommy, 2026-12-24: AutoCastAim.SeenInRange, so in his line of sight, and in
    // the dark by his sword's rule, no light needed; his manual throw still reaches SkillThrowRange). the throw is led to
    // where it will be when the buckler gets there (its release frame, then its flight), and a throw the first obstacle
    // would stop short of it isn't made. its score is that insect's.
    // a flyer is thrown at up in the air (Tommy, 2026-12-28: "make sure that he can aim properly at flying insects and that his
    // shield can actually hit them"; the throw used to go to the ground under it): the shield climbs to it, so the climb
    // counts in its flight and only the low part of its way can be blocked
    public override AutoCastPlan PlanAutoCast()
    {
        if (_shieldOut || shieldProjectilePrefab == null) return default;
        Vector2 from = transform.position;
        float release = Mathf.Max(0, shieldReleaseFrame) / Mathf.Max(0.01f, attackClipFrameRate);
        Vector3 aim = Vector3.zero;
        Insect flyer = null;
        float bestScore = 0f;
        bool found = false, bestAttacking = false;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!AutoCastAim.SeenInRange(insect, this)) continue;
            Vector3 at;
            Vector2 blockable;
            if (insect.isFlying)
            {
                at = insect.InterceptFor(from, ShieldThrowSpeed, delay: release);
                float height = insect.GetAimPoint().y - insect.transform.position.y;
                blockable = height > Projectile.FliesOverHeight ? Vector2.Lerp(from, at, Projectile.FliesOverHeight / height) : (Vector2)at;
            }
            else
            {
                float distance = Vector2.Distance(from, insect.transform.position);
                at = insect.PredictPosition(release + distance / Mathf.Max(0.1f, ShieldThrowSpeed));
                blockable = at;
            }
            if (Vector2.Distance(from, at) > SkillThrowRange || LineOfSight.Blocked(from, blockable, OnHighground, out _)) continue;
            bool attacking = insect.target is Plant;
            float score = AutoCastAim.Score(insect);
            bool better = !found || (attacking && !bestAttacking) || (attacking == bestAttacking && score > bestScore);
            if (!better) continue;
            found = true;
            aim = at;
            flyer = insect.isFlying ? insect : null;
            bestScore = score;
            bestAttacking = attacking;
        }
        if (!found) return default;
        return AutoCastPlan.At(aim, bestScore, () => Throw(aim, flyer));
    }

    // reads straight off the projectile prefab's own CircleCollider2D so the targeting line always
    // matches whatever the projectile's actual hit width is tuned to, rather than a second
    // hardcoded number that can silently drift out of sync with it
    private float GetProjectileLineWidth()
    {
        CircleCollider2D col = shieldProjectilePrefab != null ? shieldProjectilePrefab.GetComponent<CircleCollider2D>() : null;
        return col != null ? col.radius * 2f : 0.08f;
    }

    private void OnTargetConfirmed(Vector3 position) => Throw(position, null);

    // flyer: the flying insect an auto throw is for, which the shield climbs to. null for every other throw, which flies along
    // the ground (one aimed by hand at a flyer's body touches it there)
    private void Throw(Vector3 position, Insect flyer)
    {
        if (shieldProjectilePrefab == null) return;

        // the skill tutorial's cast page keeps the game paused for aiming; the throw and the flight
        // need it running, until the shield lands (OnShieldLanded pauses it again)
        if (TutorialManager.instance != null && TutorialManager.instance.IsWaitingForEvent(TutorialEvents.AcornShieldLanded))
            GameManager.instance?.SetPause(false);

        Vector2 toTarget = (Vector2)position - (Vector2)transform.position;
        Vector2 landPos = toTarget.magnitude > SkillThrowRange
            ? (Vector2)transform.position + toTarget.normalized * SkillThrowRange
            : (Vector2)position;

        // flat percent of current Armor, no level scaling - captured right now before _shieldOut
        // flips true below, since Guard Stance's armor bonus (if currently up) drops out of armor
        // the instant the shield is out, so reading it after that point would silently undercut
        // the throw's own damage
        float damage = armor * SkillDamageArmorPercent;
        _throwDamage = damage;

        SetFacing(landPos);
        _shieldOut = true;
        _shieldSwingTimer = SwingDuration;
        skillCooldownTimer = skillCooldown; // cooldown starts the instant the shield is cast

        // the throw animation cuts off whatever his body was showing, and the hits of a sword set or
        // a bash still to come go with it, so no damage lands without its swing showing (Tommy,
        // 2026-11-27; they used to keep striking underneath the throw). the shield leaves his hand
        // on its release frame
        if (_swordSetRoutine != null)
        {
            StopCoroutine(_swordSetRoutine);
            _swordSetRoutine = null;
        }
        CancelAttackWindup();
        _swingUntil = 0f; // the cut swing holds nothing back: he swings the moment the throw ends
        float throwLength = ClipLength(throwClipFrames);
        PlayBodyAnimation(BodySkillTrigger, throwLength, throwLength, interrupt: true);
        _throwFacingUntil = Time.time + throwLength;
        _throwFacingRight = landPos.x > transform.position.x;

        Glow.WindUp(false, Mathf.Max(0, shieldReleaseFrame) / Mathf.Max(0.01f, attackClipFrameRate));
        if (_throwRoutine != null) StopCoroutine(_throwRoutine);
        _throwRoutine = StartCoroutine(ReleaseShieldRoutine(landPos, damage, flyer));
    }

    private IEnumerator ReleaseShieldRoutine(Vector2 landPos, float damage, Insect flyer)
    {
        yield return WaitUnfrozen(Mathf.Max(0, shieldReleaseFrame) / Mathf.Max(0.01f, attackClipFrameRate));
        _throwRoutine = null;
        _glow?.LetGo();

        // aimed at the flyer once more as the shield leaves his hand. one that died or changed sides during the wind up isn't
        // thrown at any more: the shield goes along the ground to where it was headed
        if (flyer != null && (!flyer.IsAlive || flyer.team == Team.Friendly)) flyer = null;
        if (flyer != null)
        {
            Vector2 way = flyer.InterceptFor(transform.position, ShieldThrowSpeed) - transform.position;
            landPos = (Vector2)transform.position + Vector2.ClampMagnitude(way, SkillThrowRange);
        }

        // his skill sound as the buckler leaves his hand (Tommy, 2026-12-24: a shield thrown like a frisbee, cut to start at
        // once), not when the skill is pressed and the aim begins, nor at the start of the throw's wind up
        if (data != null) SfxPlayer.Play(data.skillSound, transform.position);
        GameObject obj = Instantiate(shieldProjectilePrefab, BodySpot, Quaternion.identity);
        ShieldThrowProjectile proj = obj.GetComponent<ShieldThrowProjectile>();
        // Ricochet Buckler (skill tree 10b): it bounces on to more insects before it comes down
        int bounces = SkillTreeManager.HasUnlock(this, RicochetBucklerUnlock) ? BucklerBounces : 0;
        if (proj != null)
        {
            proj.Initialize(landPos, damage, damageType, elementalType, ShieldThrowSpeed, this, OnShieldHit, OnShieldLanded, bounces, BucklerBounceRange, flyer);
            AcornHit.Release(this, _throwFacingRight, proj.Way);
        }
        else _shieldOut = false;
    }

    // every insect the flying shield strikes (it deals the damage itself), each bounce of a Ricochet Buckler too: the
    // screen jolts, even when the hit killed it, and it's Stunned, routed through the ordinary StunEffect like any other
    // hard CC in the game
    private void OnShieldHit(Insect insect)
    {
        ScreenShake.Bump(shieldHitShakePixels, shieldHitShakeSeconds);
        if (insect != null && insect.IsAlive)
            insect.ApplyEffect(new StunEffect(insect, ShieldStunDuration, 1, this));
    }

    // called by the flying shield once it comes down: at the insect it struck (with Ricochet
    // Buckler, the struck one farthest along the path), or at its clamped landing point or an
    // obstacle when it struck none. height: how high over that spot it is, up where it met a flyer, 0 for a throw along the
    // ground
    private void OnShieldLanded(Vector3 position, Insect hitInsect, float height)
    {
        // the skill tutorial moves on once the shield is down: a moment later, so its landing shows,
        // then the game pauses for the next page
        if (TutorialManager.instance != null && TutorialManager.instance.IsWaitingForEvent(TutorialEvents.AcornShieldLanded))
            TutorialManager.instance.NotifyEventAfter(TutorialEvents.AcornShieldLanded, 0.4f, true);

        if (shieldPrefab == null) { _shieldOut = false; return; }

        // a struck insect gets the shield dropped right in front of it, in its way
        Vector3 restAt = hitInsect != null ? LandingInFront(position, hitInsect) : position;
        GameObject obj = Instantiate(shieldPrefab, restAt, Quaternion.identity);
        AcornKnightShield shield = obj.GetComponent<AcornKnightShield>();
        if (shield == null) { _shieldOut = false; return; }

        // listen before Initialize: it kills a shield that lands on water straight away, and a
        // missed OnShieldGone would leave the Knight shieldless (and unable to guard) for good
        _activeShield = shield;
        shield.OnShieldGone += HandleShieldGone;
        shield.Initialize(shieldRadius, shieldHealth, skillDuration, this);
        bool crashing = SkillTreeManager.HasUnlock(this, CrashingBucklerUnlock);
        System.Action<Vector3> touchdown = at =>
        {
            AcornHit.Landed(shield, shield.RestsOn);
            BucklerGlow.On(shield);
            if (!crashing) return;
            AcornHit.Crashed(shield, shield.RestsOn, BucklerImpactRadius);
            Impact(at);
        };
        shield.PlayLanding(hitInsect != null, position.x > transform.position.x, position, shieldBounceHeight, shield.Sank ? null : touchdown, height);
    }

    // Crashing Buckler (skill tree 10a, Tommy 2026-11-30): the moment the Buckler meets the ground it
    // strikes again, the throw's damage and Stun to every insect within BucklerImpactRadius of it
    // (the one it struck too, when that one is near), tagged as area skill damage
    private static readonly DamageTag[] ImpactTags = { DamageTag.SkillDamage, DamageTag.AoE };

    private void Impact(Vector3 at)
    {
        foreach (Insect insect in new List<Insect>(Insect.allInsects))
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) continue;
            if (Vector2.Distance(at, insect.transform.position) > BucklerImpactRadius) continue;
            if (insect.Damage(_throwDamage, damageType, elementalType, this, false, ImpactTags)) insect.BrightHit(HitGold, HitGoldAmount, HitGoldTime);
            if (insect.IsAlive) insect.ApplyEffect(new StunEffect(insect, ShieldStunDuration, 1, this));
        }
    }

    // where a shield that struck an insect comes to rest: shieldLandAhead in front of the insect
    // along its path (round a corner if it's at one), so the insect walks straight into it once
    // the stun ends. it stays where it struck when that spot would be off the grid (the path's
    // exit) or on water, so the landing never costs the shield
    private Vector3 LandingInFront(Vector3 struckAt, Insect struck)
    {
        if (shieldLandAhead <= 0f) return struckAt;
        Vector3 landing = struck.PointAheadOnPath(shieldLandAhead);
        landing.z = struckAt.z;
        if (!Tile.IsInsideGrid(landing) || AcornKnightShield.IsWaterAt(landing)) return struckAt;
        return landing;
    }

    // cooldown itself already started the instant the shield was thrown (see OnTargetConfirmed) -
    // this just clears the active-shield reference (which SkillReady also gates on, so the skill
    // stays locked out even if the cooldown already ran out while the shield was still up) and
    // starts the re-equip delay, which holds the Knight in the shield-out state a little longer
    // before it can enter defensive stance or lose the skill's attack speed bonus
    private void HandleShieldGone()
    {
        AcornKnightShield gone = _activeShield;
        if (gone != null) gone.OnShieldGone -= HandleShieldGone;
        _activeShield = null;
        _reequipTimer = ShieldReequipDelay;
        // it flies back to him as light and is there as he has it back (Tommy, 2027-01-02), but not out of the water
        if (gone == null || gone.Sank || this == null || !IsAlive || MainRenderer == null) return;
        BucklerFlight.Back(this, gone.RestsOn + new Vector2(0f, 9f / GlowArt.PixelsPerTile), ShieldReequipDelay, MainRenderer.sortingLayerID, BucklerOrder);
    }

    // where the buckler is drawn in his own layer, as it is in flight (AcornProjectile.prefab)
    private const int BucklerOrder = 2;

    public override string GetName() => TitleName("green");

    public override string GetDescription() =>
        $"A young gritty and determined acornling, the {GetName()} uses his sword to slash his foes, his shield to take cover when he detects danger and to hinder insects within the path.";

    public override string GetAttackDescription() =>
        $"Whenever {GetName()} is not being targeted by a <color=#A0522D><b>Physical</b></color> damaging insect, he holds an <color=orange><b>Attack Stance</b></color>.\n\n" +
        $"<color=orange><b>Attack Stance</b></color>: {GetName()} swings his sword down, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage * DownStrikeDamagePercent:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}, then back up, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage * UpStrikeDamagePercent:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}, to all insects in range on the side his target is on.";

    // the healing as real numbers here, the percentages with shift (Tommy, 2026-12-31)
    public override string GetPassiveDescription() =>
        $"{GetName()} heals himself for <color=green><b>{maxHealth * BaseRegenPercent:0.#}</b></color> <color=red><b>Health</b></color> per second. After not being damaged for <color=green><b>{RegenBoostDelay:F0}s</b></color>, the healing increases to <color=green><b>{maxHealth * BoostedRegenPercent:0.#}</b></color> per second.\n\n" +
        $"If {GetName()} is being targeted by a <color=#A0522D><b>Physical</b></color> damaging insect, he changes into <color=orange><b>Guard Stance</b></color>, during which he gains <color=#00CED1><b>+{DefensiveArmor:F0} Armor</b></color>, while losing <color=green><b>{DefensiveAttackSpeedPenalty * 100f:F0}% Attack Speed</b></color> and <color=green><b>{DefensiveAttackRangePenalty * 100f:F0}% Attack Range</b></color>.\n\n" +
        $"While in <color=orange><b>Guard Stance</b></color>, his attacks become an omnidirectional <color=green><b>Buckler Bash</b></color> dealing <color={PlantData.ElementalColor(elementalType)}><b>{armor * BashDamagePercent:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.\n\n" +
        PlantData.RetainAggroLine();

    public override string GetSkillDesription() =>
        $"The {GetName()} throws his buckler, stopping at the first insect hit and dealing <color={PlantData.ElementalColor(elementalType)}><b>{armor * SkillDamageArmorPercent:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} and <b>Stunning</b> it for <color=green><b>{ShieldStunDuration:F1}s</b></color>. The <color=green><b>Buckler</b></color> then sits at the hit location for <color=green><b>{skillDuration:F1}</b></color> [<color=#FFB6C1><b>+{SkillDurationMP:F1}</b></color>] seconds, blocking and <b>Taunting</b> insects, with <color=green><b>{shieldHealth:F0}</b></color> health.\n\n" +
        $"While the buckler is out, {GetName()} cannot guard, loses <color=#00CED1><b>{AttackPathArmorBonus:F0} Armor</b></color>, and gains <color=green><b>+{SkillAttackSpeedBonus * 100f:F0}%</b></color> <color=green><b>Attack Speed</b></color>.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl = AcornData?.path1AttackDamagePerLevel ?? 8f;
        float aspl = AcornData?.path1AttackSpeedPerLevel  ?? 0.05f;
        int   armorpl = AcornData?.path1ArmorPerLevel     ?? 4;
        string desc = details
            ? $"Whenever {GetName()} is not being targeted by a <color=#A0522D><b>Physical</b></color> damaging insect, he holds an <color=orange><b>Attack Stance</b></color>.\n\n" +
              $"<color=orange><b>Attack Stance</b></color>: {GetName()} swings his sword down, dealing <color={PlantData.ElementalColor(elementalType)}><b>[{DownStrikeDamagePercent * 100f:F0}% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}, then back up, dealing <color={PlantData.ElementalColor(elementalType)}><b>[{UpStrikeDamagePercent * 100f:F0}% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}, to all insects in range on the side his target is on, with <color=green><b>{ConeFalloffPerTarget * 100f:F0}%</b></color> falloff per extra insect hit down to a <color=green><b>{SwingMinDamageMultiplier * 100f:F0}%</b></color> minimum."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=#00CED1><b>Armor</b></color> by <color=green><b>{armorpl}</b></color> per level. [<color=green><b>+{armorpl * effectivePath1Level}</b></color>]\n\n" +
               $"{Level5Section(path1Level, details ? "Increase Attack Damage by <color=green><b>33%</b></color> of <color=#00CED1><b>Armor</b></color>." : $"Increase Attack Damage by <color=#00CED1><b>{armor * 0.33f:F0}</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float armorpl = AcornData?.path2DefensiveArmorPerLevel ?? 6f;
        float bashDmgPl = AcornData?.path2BashDamagePercentPerLevel ?? 0.05f;
        string desc = details
            ? $"{GetName()} heals himself for <color=green><b>{BaseRegenPercent * 100f:0.#}%</b></color> <color=red><b>Health</b></color> per second. After not being damaged for <color=green><b>{RegenBoostDelay:F0}s</b></color>, the healing increases to <color=green><b>{BoostedRegenPercent * 100f:F0}%</b></color> per second.\n\n" +
              $"If {GetName()} is being targeted by a <color=#A0522D><b>Physical</b></color> damaging insect, he changes into <color=orange><b>Guard Stance</b></color>, during which he gains <color=#00CED1><b>[({AcornData?.baseDefensiveArmor ?? 20f:F0}) + ({armorpl:F0}/Lvl.)] Armor</b></color>, while losing <color=green><b>{DefensiveAttackSpeedPenalty * 100f:F0}% Attack Speed</b></color> and <color=green><b>{DefensiveAttackRangePenalty * 100f:F0}% Attack Range</b></color>.\n\n" +
              $"While in <color=orange><b>Guard Stance</b></color>, his attacks become an omnidirectional <color=green><b>Buckler Bash</b></color> dealing <color={PlantData.ElementalColor(elementalType)}><b>[({(AcornData?.baseBashDamagePercent ?? 0.5f) * 100f:F0}%) + ({bashDmgPl * 100f:F0}%/Lvl.) Armor]</b></color> {PlantData.DamageTypeLabel(damageType)}.\n\n" +
              PlantData.RetainAggroLine()
            : GetPassiveDescription();
        return $"Special:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase guard <color=#00CED1><b>Armor</b></color> by <color=green><b>{armorpl:F0}</b></color> per level. [<color=green><b>+{armorpl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Buckler Bash</b></color> Armor scaling by <color=green><b>{bashDmgPl * 100f:F0}%</b></color> per level. [<color=green><b>+{bashDmgPl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Decrease <color=orange><b>Guard Stance</b></color>'s <color=green><b>Attack Speed</b></color> penalty by <color=green><b>{DefensiveAttackSpeedPenaltyReductionPerLevel * 100f:F0}%</b></color> per level. [<color=green><b>-{DefensiveAttackSpeedPenaltyReductionPerLevel * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"<color=green><b>Buckler Bash</b></color> inflicts a <color=green><b>{BashStunDuration:F2}</b></color> second <b>Stun</b> on insects hit.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float durpl     = AcornData?.path3SkillDurationPerLevel ?? 2f;
        float hppl      = AcornData?.path3HealthPerLevel        ?? 50f;
        float durMP     = AcornData?.skillDurationMPMultiplier  ?? 0.10f;
        string skillMaxBonus = details
            ? $"Whenever the <color=green><b>Buckler</b></color> is healed, its lifetime is extended by 2% of the healing amount, in seconds.\n\nThe <color=green><b>Buckler</b></color> inherits the {DisplayName}'s <color=#00CED1><b>Base Armor</b></color>."
            : $"Whenever the <color=green><b>Buckler</b></color> is healed, its lifetime is extended by 2% of the healing amount, in seconds.\n\nThe <color=green><b>Buckler</b></color> gains <color=#00CED1><b>{baseArmor:F0} Base Armor</b></color>.";
        float aspl = AcornData?.path3AttackSpeedBonusPerLevel ?? 0.05f;
        string desc = details
            ? $"The {GetName()} throws his buckler, stopping at the first insect hit and dealing <color={PlantData.ElementalColor(elementalType)}><b>[{SkillDamageArmorPercent * 100f:F0}% Armor]</b></color> {PlantData.DamageTypeLabel(damageType)}, <b>Stunning</b> it for <color=green><b>{ShieldStunDuration:F1}s</b></color>. The <color=green><b>Buckler</b></color> then sits at the hit location for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> [<color=#FFB6C1><b>+{durMP * 100f:F0}% Magic Power</b></color>] seconds, blocking and <b>Taunting</b> insects who stop at it. The <color=green><b>Buckler</b></color> has <color=green><b>[({data.baseSkillHealth:F0}) + ({hppl:F0}/Lvl.)]</b></color> health.\n\n" +
              $"While the buckler is out, {GetName()} cannot guard, loses <color=#00CED1><b>{AttackPathArmorBonus:F0} Armor</b></color>, and gains <color=green><b>[({(AcornData?.baseSkillAttackSpeedBonus ?? 0.2f) * 100f:F0}%) + ({aspl * 100f:F0}%/Lvl.)]</b></color> <color=green><b>Attack Speed</b></color>."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Buckler</b></color> lifetime by <color=green><b>{durpl:F0}</b></color> seconds per level. [<color=green><b>+{durpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Buckler</b></color> health by <color=green><b>{hppl:F0}</b></color> per level. [<color=green><b>+{hppl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Attack Speed</b></color> bonus by <color=green><b>{aspl * 100f:F0}%</b></color> per level. [<color=green><b>+{aspl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, skillMaxBonus)}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
