using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.Rendering;

public class Sunflower : Shooter
{
    public float channelDuration = 1f;
    public int sunGenerated;
    public float skillAoERadius, sunrayDamagePerSecond;
    public float cooldownReductionPerHit;
    [SerializeField] private GameObject sunrayPrefab;

    [Header("Body")]
    // her body Animator lives on Plant now (bodyAnimator, Body Animation section) - separate
    // from circleAnimator, which only drives the charge-up orb. "Attack"/"Skill" triggers switch
    // her body pose; both transitions back to Idle via Has Exit Time, so nothing here resets them
    // the Attack clip's own authored Length in seconds, as shown in the Animation window - set
    // this to match whatever that value actually is, same convention as circleClipLength, so the
    // body's pose is stretched or compressed to fit exactly inside AttackChargeTime instead of
    // drifting out of sync with it as attack speed changes
    [SerializeField] private float bodyAttackClipLength = 0.5f;
    // same idea, but stretched/compressed to fit the skill's channel time instead (see
    // OnTargetConfirmed) - set to the SunflowerSkill clip's own authored Length
    [SerializeField] private float bodySkillClipLength = 0.5f;
    private const string BodyAttackTrigger = "Attack";
    private const string BodySkillTrigger = "Skill";

    // PlayBodyAnimation (on Plant) fits a body clip to a duration and puts Animator.speed back
    // to 1 afterwards, replaced rather than stacked when Skill interrupts a still charging Attack

    [Header("Grimoire (cosmetic)")]
    // the floating book - purely cosmetic, no gameplay effect. its unflipped art faces left, same
    // convention Plant.UpdateFacingFlip already uses for the body itself, so its own flip state
    // just mirrors whichever side of her it's currently sitting on
    [SerializeField] private Transform bookTransform;
    [SerializeField] private SpriteRenderer bookSpriteRenderer;
    // it is in her reflection too
    public override SpriteRenderer HeldRenderer => bookSpriteRenderer;
    [SerializeField] private float bookBobAmplitude = 0.05f;
    [SerializeField] private float bookBobSpeed = 2f;
    // how quickly the book catches up to its target side when she flips facing - a flat Lerp
    // factor per second, never an instant snap
    [SerializeField] private float bookXLerpSpeed = 4f;
    // the book's Animator has no idle state/clip at all - it normally just sits there as
    // whatever static sprite is on bookSpriteRenderer. the Animator component itself stays
    // disabled except for the moment it's actually playing the generate clip, so there's never a
    // risk of it idling mid-animation - see PlayBookGenerateAnimation
    [SerializeField] private Animator bookAnimator;
    // the clip's own authored Length in seconds, as shown in the Animation window - same
    // convention as circleClipLength/bodyAttackClipLength, set this once to match that real
    // value and leave it alone
    [SerializeField] private float bookGenerateAuthoredClipLength = 0.5f;
    // how long the generate animation should actually take to play out - freely tunable to
    // taste, independent of the clip's own real length. the Animator's speed is scaled so the
    // authored clip stretches or compresses to fit exactly this duration
    [SerializeField] private float bookGenerateClipLength = 0.5f;
    private Coroutine _bookAnimatorDisableRoutine;

    // tints from white (passive cooldown just reset) to this color (passive fully charged,
    // about to generate) as GetPassiveBarFill() rises - and back down the same way when the
    // timer resets, rather than snapping straight back to white the instant it does
    [SerializeField] private Color bookGeneratingColor = Color.yellow;
    [SerializeField] private float bookColorLerpSpeed = 3f;
    // real texture-brightness, not a scene light: this project's URP Volume (see
    // DefaultVolumeProfile.asset) already has Bloom active, so pushing the sprite's color channels
    // past 1.0 (HDR) genuinely overexposes and blooms, same as dragging a Brightness slider past
    // 100% in an art program - no separate light/shader needed, just the raw color value
    [SerializeField] private float bookGlowIntensity = 2f;
    // smoothed 0-1 "how charged" value, drives the sprite tint
    private float _bookCharge;

    // the book is sorted with her, a hair in front of her body: a Sunray whose foot is in front of her is over both (Tommy, 2027-01-02:
    // "sunray should render above the sunflower's book"). before, it was over everything that stood around her
    private SortingGroup _bookSorter;
    private Vector3 _bookAt;
    private const float BookInFront = 0.02f;

    private const float BookBaseHeight = -0.1f;
    private const float BookBaseXLeft = -0.35f;
    private const float BookBaseXRight = 0.35f;

    // called the instant the passive actually fires (see Update) - plays the one generate clip
    // once, then disables the Animator again so the book goes back to its plain static sprite
    // instead of holding on the clip's last frame
    private void PlayBookGenerateAnimation()
    {
        if (bookAnimator == null) return;
        if (_bookAnimatorDisableRoutine != null) StopCoroutine(_bookAnimatorDisableRoutine);

        bookAnimator.enabled = true;
        bookAnimator.speed = bookGenerateClipLength > 0f && bookGenerateAuthoredClipLength > 0f
            ? Mathf.Max(0.01f, bookGenerateAuthoredClipLength / bookGenerateClipLength) : 1f;
        bookAnimator.Play(0, 0, 0f);
        _bookAnimatorDisableRoutine = StartCoroutine(DisableBookAnimatorAfter(bookGenerateClipLength));
    }

    private IEnumerator DisableBookAnimatorAfter(float delay)
    {
        yield return WaitUnfrozen(delay);
        if (bookAnimator != null) bookAnimator.enabled = false;
        if (bookTransform != null) _bookAt = bookTransform.localPosition;
        _bookAnimatorDisableRoutine = null;
    }

    private void UpdateBook()
    {
        if (bookTransform == null) return;

        SpriteRenderer mainRenderer = GetMainRenderer();
        bool facingRight = mainRenderer != null && mainRenderer.flipX;
        float targetX = facingRight ? BookBaseXRight : BookBaseXLeft;

        Vector3 local = _bookAt;
        // pushed aside with her (Plant.Aside)
        Vector3 aside = AsideInside;
        float newX = Mathf.Lerp(local.x - aside.x, targetX, bookXLerpSpeed * Time.deltaTime);
        float bobY = BookBaseHeight + Mathf.Sin(Time.time * bookBobSpeed) * bookBobAmplitude;
        _bookAt = new Vector3(newX + aside.x, bobY + aside.y, local.z);
        SortBook(mainRenderer);
        bookTransform.position = transform.TransformPoint(_bookAt);

        if (bookSpriteRenderer != null) bookSpriteRenderer.flipX = newX > 0f;
    }

    private void SortBook(SpriteRenderer body)
    {
        if (body == null) return;
        if (_bookSorter == null)
        {
            _bookSorter = new GameObject("Book Sorting") { layer = gameObject.layer }.AddComponent<SortingGroup>();
            _bookSorter.transform.SetParent(transform, false);
            bookTransform.SetParent(_bookSorter.transform, true);
        }
        // her own layer and order, not those of a group she is in under tree tops: the book is in that one with her
        _bookSorter.sortingLayerID = body.sortingLayerID;
        _bookSorter.sortingOrder = body.sortingOrder;
        Vector3 at = transform.position;
        float sortY = body.spriteSortPoint == SpriteSortPoint.Pivot ? body.transform.position.y : body.bounds.center.y;
        _bookSorter.transform.position = new Vector3(at.x, sortY - BookInFront, at.z);
    }

    // GetPassiveBarFill() (Plant.cs) is already a smooth, continuously-rising ratio while the
    // timer counts down normally - the one moment it ISN'T smooth is the instant the passive
    // actually fires and passiveCooldownTimer hard-resets to full, snapping fill from 1 back to
    // 0 in a single frame. lerping the displayed color toward the fill-based target (rather than
    // just setting it directly) smooths over exactly that reset too, not just the rise
    // the glow only actually starts climbing once GetPassiveBarFill() reaches this fraction of
    // the way to full - fully charged still corresponds to fill = 1
    private const float BookGlowStartFill = 0.75f;

    private void UpdateBookColor()
    {
        if (bookSpriteRenderer == null) return;

        // remaps fill so 0..0.75 all reads as "not glowing yet" (0) and 0.75..1 stretches across
        // the full glow ramp (0 to 1) - InverseLerp already clamps, so fill below the threshold
        // (including right after a reset) correctly lands on 0, not a negative value
        float glowTarget = Mathf.InverseLerp(BookGlowStartFill, 1f, GetPassiveBarFill());
        _bookCharge = Mathf.Lerp(_bookCharge, glowTarget, bookColorLerpSpeed * Time.deltaTime);

        // white itself is left un-boosted (1,1,1,1) at zero charge - only the lerp TOWARD the
        // glow color pushes past 1.0, so the brightness ramp starts normal and overexposes more
        // as she gets closer to actually generating
        Color boostedGlow = bookGeneratingColor * bookGlowIntensity;
        boostedGlow.a = 1f;
        bookSpriteRenderer.color = Color.Lerp(Color.white, boostedGlow, _bookCharge);
    }

    private SunflowerData SFData => data as SunflowerData;
    private float SunMarkDuration => passiveDuration;
    private float SunGenInterval  => passiveCooldown * (1f + sunGenerationCooldown);

    // skill tree node unlock ids
    public const string AmbientSunProcUnlock = "sunflower_ambient_sun_proc";
    // Heatstroke (Tommy, 2026-11-27), in the slot Scorching Mark had (its node id kept, so a bought one carries over)
    public const string HeatstrokeUnlock = "sunflower_heatstroke";
    public const string ExtraProjectileUnlock = "sunflower_extra_projectile";
    public const string HomingSunrayUnlock    = "sunflower_homing_sunray";
    public const string SunrayRefreshUnlock   = "sunflower_sunray_refresh";
    public const string InstantSkillUnlock    = "sunflower_instant_skill";

    private const float AmbientSunProcReduction = 0.1f;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        SunflowerCharge.Load();
        basePassiveDuration  = 6f;
        passiveCooldownTimer = data.basePassiveCooldown;
        Entity.OnEntityHit += OnAnyEntityHit;

        // the Animator defaults to enabled the instant the component exists, which would
        // otherwise auto-play its one state (no idle to sit on) the moment she spawns - force it
        // off here so it only ever plays during PlayBookGenerateAnimation's own window
        if (bookAnimator != null) bookAnimator.enabled = false;
        if (bookTransform != null) _bookAt = bookTransform.localPosition;

        // LoadData already applied any skill tree path1LevelAdder/path2LevelAdder/
        // path3LevelAdder ("+1 Effective X Point" nodes) and recomputed
        // effectivePath1/2/3Level from them, so re-running these three hooks here bakes that
        // virtual level straight into cooldownReductionPerHit/skillAoERadius/etc.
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

    private void OnAnyEntityHit(EntityEventData data)
    {
        if (data.source != this) return;
        if (data.elementalType != ElementalType.Fire) return;
        if (!IsPath2Maxed) return;
        if (data.target is Insect insect)
        {
            insect.ApplyEffect(new SunMarkEffect(insect, SunMarkDuration, 1, this));
        }
    }

    protected override void Update()
    {
        base.Update();

        UpdateBook();
        UpdateBookColor();

        int sunpl = SFData?.path2SunPerLevel ?? 3;
        sunGenerated = (SFData?.baseSunGenerated ?? 10) + sunpl * effectivePath2Level;

        if (passiveCooldownTimer <= 0)
        {
            GenerateSunTick();
            passiveCooldownTimer += passiveCooldown * (1f + sunGenerationCooldown);
        }
    }

    // one sun tick with its book animation, without touching the passive timer. the timer above
    // calls it
    public int GenerateSunTick()
    {
        int generatedTotal = GenerateSun(sunGenerated);
        if (generatedTotal > 0 && bookTransform != null)
            SunGenerationParticleEffect.Spawn(bookTransform.position, generatedTotal, 0.25f);
        PlayBookGenerateAnimation();
        return generatedTotal;
    }

    public override void UpdateStats()
    {
        // her triple shot halves Attack Damage only while the stats are worked out, then is taken
        // back off, like Stargazer: setting the multiplier outright wiped what others put on it
        // (Quick Sap's damage cut never showed on her)
        float tripleShot = IsPath1Maxed ? 0.5f : 1f;
        attackDamageTotalMultiplier *= tripleShot;
        base.UpdateStats();
        attackDamageTotalMultiplier /= tripleShot;
        float dpspl = SFData?.path3SunrayDPSPerLevel ?? 15f;
        sunrayDamagePerSecond = (SFData?.baseSunrayDPS ?? 0f) + dpspl * effectivePath3Level + skillDamageMultiplier * magicPower;
    }

    // triple shot at max Path 1 fires 3 projectiles from a single Shoot() call, so the attack
    // sound is played per projectile (in FireBall) instead of the usual once-per-Shoot()
    protected override bool PlaysOwnAttackSound => true;

    // her passive bar is her sun generation cooldown, so it's sun colored (PlantWidgetStyle.sunBarColor)
    protected override Color? PassiveBarColor => PlantWidget.Style != null ? PlantWidget.Style.sunBarColor : (Color?)null;

    // caches whatever FindTarget() actually picked, so the charge sequence below can keep firing
    // at that exact insect later even if it has since walked outside attackRange - re-running
    // FindTarget() at fire time would otherwise silently retarget (or find nothing) the moment the
    // original target left range, breaking the lock
    private Insect _currentTarget;

    // true from the moment an attack commits (Shoot() called) until every bolt it's going to
    // fire actually has (see _pendingAttackShots), so a second Shoot() can't start on top of it.
    // a skill cast never waits on it: the skill pose cuts the attack pose off, and the attack's
    // orbs keep charging and firing underneath
    private bool _attackInProgress;
    private int _pendingAttackShots;

    // the target's game object the last search returned, so its insect component is only looked
    // up again when the pick changes, not on every search
    private GameObject _currentTargetGo;

    protected override GameObject FindTarget()
    {
        GameObject target = base.FindTarget();
        if (!ReferenceEquals(target, _currentTargetGo))
        {
            _currentTargetGo = target;
            _currentTarget = target != null ? target.GetComponent<Insect>() : null;
        }
        return target;
    }

    // the attack is committed to (cooldown reset, FindTarget already resolved) the moment Shoot() is called; each of its fireballs
    // forms first (SunflowerCharge) and is fired when it is whole. one below the Path1 max level bonus, and with it three, or four, each
    // starting boltDelay after the one before. the target is locked in right here (not picked again as they fire), so they go on at the
    // same insect whatever its range, and whichever first notices that it died finds another for the rest too.
    // the body's Attack pose starts the instant Shoot() commits, the first ball this many seconds later, a small beat so the pose
    // visibly leads it
    private const float BallSpawnDelay = 0.1f;
    private SunflowerCharge _charge;
    private Insect _lockedTarget;
    // where it was last, for when it dies and there is nobody else
    private Vector3 _lockedPlace;

    protected override void Shoot(Vector3 target)
    {
        // attackCooldownTimer resets the instant an attack commits (see Shooter.Update()), not
        // when it actually finishes - so if one full charge-to-fire cycle ever takes longer than
        // the cooldown between shots (easily true right after a skill channel, where the timer
        // has been quietly building up the whole 1.5s), a second Shoot() can fire before the
        // first one has resolved. without this guard that retriggers the
        // Attack pose on top of the still-playing one instead of just skipping this tick
        if (_attackInProgress) return;

        PlayBodyAnimation(BodyAttackTrigger, bodyAttackClipLength, AttackChargeTime);
        _lockedTarget = _currentTarget;
        _lockedPlace = _lockedTarget != null ? _lockedTarget.GetAimPoint() : transform.position;

        int shotCount = IsPath1Maxed ? (SkillTreeManager.HasUnlock(this, ExtraProjectileUnlock) ? 4 : 3) : 1;
        _attackInProgress = true;
        _pendingAttackShots = shotCount;

        _charge ??= new SunflowerCharge(this);
        _charge.Begin(shotCount);
        // 0.3s at base Attack Speed, scaling inversely with it, the same 1/attackSpeed relationship attackCooldown uses
        float boltDelay = 0.3f * (data.baseAttackSpeed / attackSpeed);
        for (int i = 0; i < shotCount; i++) StartCoroutine(FormBall(i, BallSpawnDelay + i * boltDelay));
    }

    // one ball: it forms over AttackChargeTime, then it is fired. a skill cast only cuts the attack's pose short, the balls go on. it waits
    // while she is Frozen Solid, as WaitUnfrozen does
    private IEnumerator FormBall(int which, float delay)
    {
        yield return WaitUnfrozen(delay);
        float charge = AttackChargeTime;
        for (float t = 0f; t < charge;)
        {
            _charge.Form(which, t / charge);
            yield return null;
            if (!IsFrozenSolid) t += Time.deltaTime;
        }
        Vector2 ball = _charge.Middle(which);
        _charge.Leave(which);

        if (_lockedTarget == null || !_lockedTarget.IsAlive)
        {
            GameObject replacement = FindTarget();
            Insect insect = replacement != null ? replacement.GetComponent<Insect>() : null;
            if (insect != null) _lockedTarget = insect;
        }
        if (_lockedTarget != null && _lockedTarget.IsAlive) _lockedPlace = _lockedTarget.GetAimPoint();
        FireBall(ball);
    }

    // Twin Pod (Tommy, 2026-12-25): her attack charges before it fires, so it can't start again at once; instead each of
    // this attack's petals fires once more at the twin's insect as it goes
    private Insect _twinTarget;

    // her pick without moving her locked target (FindTarget keeps it)
    protected override GameObject FindTwinTarget() => base.FindTarget();

    protected override void TwinShot(GameObject other) => _twinTarget = other != null ? other.GetComponent<Insect>() : null;

    // one shot out of a ball (its middle, in game pixels), from right there, as before the fireball
    private void Launch(Vector2 ball, Insect at, Vector3 aim)
    {
        Vector2 middle = ball / GlowArt.PixelsPerTile;
        GameObject made = Instantiate(projectilePrefab, new Vector3(middle.x, middle.y, transform.position.z), Quaternion.identity);
        SunflowerProjectile shot = made.GetComponent<SunflowerProjectile>();
        if (shot == null) return;
        if (at != null) shot.SetTarget(at.gameObject);
        shot.Initialize(aim, attackDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, this);
        shot.LeaveFrom(middle);
    }

    // at the locked target wherever it is, or where it was last when it died as the ball formed
    private void FireBall(Vector2 ball)
    {
        if (projectilePrefab == null) { NotifyAttackShotFired(); return; }
        if (_twinTarget != null && _twinTarget.IsAlive) Launch(ball, _twinTarget, _twinTarget.GetAimPoint());
        Insect at = _lockedTarget != null && _lockedTarget.IsAlive ? _lockedTarget : null;
        Launch(ball, at, _lockedPlace);
        SpriteRenderer body = GetMainRenderer();
        int layer = body != null ? body.sortingLayerID : 0, order = (body != null ? body.sortingOrder : 0) + 1;
        FireLights.Play(FireLights.Puff.SunflowerFlash, ball, default, 0f, layer, order);
        FireLights.Play(FireLights.Puff.SunflowerRing, ball, default, 0f, layer, order);
        if (data != null) SfxPlayer.Play(data.attackSound, ball / GlowArt.PixelsPerTile);
        NotifyAttackShotFired();
    }

    // counts down the shots committed to back in Shoot(). once the last one has actually fired,
    // the attack is fully done and the next one may start
    private void NotifyAttackShotFired()
    {
        _pendingAttackShots--;
        if (_pendingAttackShots > 0) return;
        _attackInProgress = false;
        _twinTarget = null;
    }

    // deterministically shaves cooldownReductionPerHit seconds off the sun timer per attack hit -
    // used to be a chance to shave a full second; this is the RNG-free, expectation-preserving
    // equivalent
    public void ReduceSunTimer()
    {
        passiveCooldownTimer -= cooldownReductionPerHit;
    }

    // skill tree node 5a, Solar Harvest (Tommy, 2026-11-27; was Lingering Warmth): every Sunray tick on an insect takes
    // AmbientSunProcReduction (10%) of an attack's reduction off the sun timer, small since a beam ticks many times a
    // second across several insects
    public void TryReduceSunTimerSmall()
    {
        passiveCooldownTimer -= cooldownReductionPerHit * AmbientSunProcReduction;
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + level * (SFData?.path1AttackDamagePerLevel ?? 5f);
        baseAttackSpeed  = data.baseAttackSpeed  + level * (SFData?.path1AttackSpeedPerLevel  ?? 0.05f);
    }

    public override void OnPath2Upgrade(int level)
    {
        // sun generation interval is fixed now - Path 2 only grows the amount (see Update()),
        // not the cadence
        cooldownReductionPerHit = (SFData?.baseCooldownReductionPerHit ?? 0.35f) + level * (SFData?.path2CooldownReductionPerLevel ?? 0.03f);
    }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (SFData?.path3SkillDurationPerLevel ?? 0.5f) * level;
        // the data gives the damage area's diameter (Tommy): the radius used for hits and targeting is half
        skillAoERadius    = SunrayDiameter(level) * 0.5f;
    }

    public override void ActivateSkill()
    {
        SkillTargetingManager.instance.BeginTargeting(skillAoERadius, OnTargetConfirmed);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the best circle, its insects led to where they will be when the
    // beam comes down (the channel, the extra beat, the spawn lead in) and half a second into it, along their paths round
    // their turns (Insect.PredictPosition), so a fast one is met where it will be. only the insects she sees count
    // (Tommy, 2026-12-24: AutoCastAim.SeenInRange, as the acorn knight: within her attack range, in her line of sight, in
    // the dark by her own rule); the beam itself comes down wherever they will be. 3 insects or an elite
    // (SunflowerData.autoCastMinScore 3)
    // this only says whether to cast. where the beam comes down is worked out again the moment it appears (ChannelAndSpawn)
    public override AutoCastPlan PlanAutoCast()
    {
        if (sunrayPrefab == null) return default;
        float lead = channelDuration + SunraySpawnExtraDelay + (SFData?.sunraySpawnLeadTime ?? 0.1f) + SunrayAimAhead;
        if (!BestSpot(lead, null, out Vector3 at, out float score)) return default;
        return AutoCastPlan.At(at, score, () => Cast(at, true));
    }

    // how far into the beam the insects are led to
    private const float SunrayAimAhead = 0.5f;

    // the best circle for the insects she sees, and those she saw before, where they will be so many seconds from now
    private bool BestSpot(float ahead, HashSet<Insect> sawBefore, out Vector3 at, out float score) =>
        AutoCastAim.BestCircle(this, transform.position, 0f, skillAoERadius, _ => ahead,
            insect => (sawBefore != null && sawBefore.Contains(insect)) || AutoCastAim.SeenInRange(insect, this) ? 1f : 0f, out at, out score);

    // the channel starts the instant the player casts, even mid attack: the Skill pose cuts the
    // Attack pose off (Attack to Skill has no exit time), while the attack's orbs keep charging
    // and fire as normal. the channel still stops new attacks from starting until it ends
    private void OnTargetConfirmed(Vector3 position) => Cast(position, false);

    // gameAims: cast by Auto Cast, so the game picks the spot and not the player
    private void Cast(Vector3 position, bool gameAims)
    {
        if (sunrayPrefab == null) return;
        skillCooldownTimer = skillCooldown;
        StartSkillChannel(position, gameAims);
    }

    private void StartSkillChannel(Vector3 position, bool gameAims)
    {
        // matches channelDuration (the flat 1s field actually used by ChannelAndSpawn's wait
        // below) rather than data.channelDuration, which BeginChannel reads separately for the
        // attack lockout - kept in sync manually on the data asset, see BeginChannel
        PlayBodyAnimation(BodySkillTrigger, bodySkillClipLength, channelDuration, interrupt: true);
        BeginChannel();   // can't attack until the sunray appears (set channelDuration in data)
        // the little sun she gathers and throws up, one for a cast, with one or two sunrays (Tommy, 2027-01-01)
        SunflowerSun.Begin(this, bodyAnimator, GetMainRenderer(), SFData?.sunSummonSound, SFData?.sunThrowSound);
        SunrayLight.Load(skillAoERadius);
        StartCoroutine(ChannelAndSpawn(position, gameAims));
    }

    // extra beat after the channel itself ends before the sunray actually appears - attack
    // lockout and the skill animation both finish on their own schedule same as before, this
    // just delays the spawn on top of that
    private const float SunraySpawnExtraDelay = 1f;

    // the damage area across, in tiles, at this Skill level (SunflowerData)
    private float SunrayDiameter(float level) =>
        (SFData?.baseSunrayDiameter ?? 2f) + (SFData?.path3DiameterPerLevel ?? 0.1f) * level;

    // every spot the game picks is picked the moment the beam appears, not when she casts (Tommy, 2026-12-30): Auto Cast's, among the
    // insects as they are by then, and the max level bonus' random insect. a spot the player picked stays theirs (Claude's reading)
    private IEnumerator ChannelAndSpawn(Vector3 position, bool gameAims)
    {
        // the insects she cast it at still count when they have walked out of her range by then, which is short, so the beam doesn't
        // leave them for a lone one that just came into it (Claude's pick)
        HashSet<Insect> castAt = null;
        if (gameAims)
        {
            castAt = new HashSet<Insect>();
            foreach (Insect insect in Insect.allInsects)
                if (insect != null && insect.IsAlive && AutoCastAim.SeenInRange(insect, this)) castAt.Add(insect);
        }

        yield return WaitUnfrozen(channelDuration);
        yield return WaitUnfrozen(SunraySpawnExtraDelay);

        // the spawn sound starts sunraySpawnLeadTime seconds before the beam is there, one for each. it is separate from (and not) the
        // skill's own activation sound
        SfxPlayer.Play(SFData?.sunraySpawnSound, position);
        if (IsPath3Maxed && RandomInsectOutside(position) != null) SfxPlayer.Play(SFData?.sunraySpawnSound, position);
        yield return WaitUnfrozen(SFData?.sunraySpawnLeadTime ?? 0.1f);

        // with none of them left it comes down where it was meant to when she cast (Claude's pick)
        if (gameAims && BestSpot(SunrayAimAhead, castAt, out Vector3 best, out _)) position = best;
        SpawnSunray(position);

        Insect other = IsPath3Maxed ? RandomInsectOutside(position) : null;
        if (other != null) SpawnSunray(other.transform.position);
    }

    // a random insect not already in the area of a sunray there (its hitbox touching it, as Sunray hits), null for none
    private Insect RandomInsectOutside(Vector3 position)
    {
        List<Insect> valid = new List<Insect>();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive) continue;
            if (Vector3.Distance(position, insect.transform.position) <= skillAoERadius + insect.BaseHitboxRadius) continue;
            valid.Add(insect);
        }
        return valid.Count > 0 ? valid[Random.Range(0, valid.Count)] : null;
    }

    private void SpawnSunray(Vector3 position)
    {
        GameObject obj = Instantiate(sunrayPrefab, position, Quaternion.identity);
        Sunray sunray = obj.GetComponent<Sunray>();
        if (sunray != null)
            sunray.Initialize(sunrayDamagePerSecond, skillAoERadius, skillDuration, this,
                SFData?.sunrayLoopSound, SFData?.sunrayEndSound, SFData?.sunrayEndLeadTime ?? 0.2f);
    }

    public override string GetName() => TitleName("orange");

    public override string GetDescription() =>
        $"A fragile but striking flower, the {GetName()} burns down her foes by shooting fire bolts, and helps the garden by generating precious <color=yellow>Sun</color>. She summons a powerful beam of firelight that crashes down and disintegrates insects.";

    public override string GetAttackDescription() =>
        $"The <color=orange><b>{DisplayName}</b></color> charges up a solar-powered energy orb then shoots it towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetSkillDesription()
    {
        float dpspl = SFData?.path3SunrayDPSPerLevel ?? 15f;
        return $"Conjures a large burst of solar energy and unleashes it, calling down a scorching beam from above dealing <color={PlantData.ElementalColor(elementalType)}><b>{(SFData?.baseSunrayDPS ?? 0f) + dpspl * effectivePath3Level:F0}</b></color> [<color=#FFB6C1><b>+{skillDamageMultiplier * magicPower:F0}</b></color>] {PlantData.DamageTypeLabel(damageType)} per second to insects within the designated area for <color=green><b>{skillDuration}</b></color> seconds.";
    }

    public override string GetPassiveDescription() =>
        $"The <color=orange><b>{DisplayName}</b></color> periodically generates <color=green><b>{sunGenerated}</b></color> <color=yellow>Sun</color> every <color=green><b>{SunGenInterval:F1}</b></color> seconds. Attacks reduce the cooldown by <color=green><b>{cooldownReductionPerHit:F2}</b></color> seconds <color=#FF80C0><b>On-Hit</b></color>.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl = SFData?.path1AttackDamagePerLevel ?? 5f;
        float aspl = SFData?.path1AttackSpeedPerLevel  ?? 0.05f;
        int projectileCount = SkillTreeManager.HasUnlock(this, ExtraProjectileUnlock) ? 4 : 3;
        string desc = details
            ? $"The <color=orange><b>{DisplayName}</b></color> charges up a solar-powered energy orb then shoots it towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Reduce <color=green><b>Total Attack Damage</b></color> by <color=green><b>50%</b></color>. Attacks now shoot <color=green><b>{projectileCount}</b></color> projectiles to the target.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        int sunpl = SFData?.path2SunPerLevel ?? 3;
        float cdrpl = SFData?.path2CooldownReductionPerLevel ?? 0.03f;
        string passiveMaxBonus = $"Dealing <color=red><b>Fire Damage</b></color> inflicts <color=#FFD700><b>Sun Mark</b></color> for <color=green><b>{SunMarkDuration:F0}s</b></color>, increasing the <color=yellow><b>Sun</b></color> yield of the target by <color=green><b>27%</b></color>.";
        string desc = details
            ? $"The <color=orange><b>{DisplayName}</b></color> periodically generates <color=green><b>[({SFData?.baseSunGenerated ?? 10}) + ({sunpl}/Lvl.)]</b></color> <color=yellow>Sun</color> every <color=green><b>{data.basePassiveCooldown:F0}</b></color> seconds. Attacks reduce the cooldown by <color=green><b>[({SFData?.baseCooldownReductionPerHit ?? 0.35f:F2}) + ({cdrpl:F2}/Lvl.)]</b></color> seconds <color=#FF80C0><b>On-Hit</b></color>."
            : GetPassiveDescription();
        return $"Special:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=yellow><b>Sun Generated</b></color> by <color=green><b>{sunpl}</b></color> per level. [<color=green><b>+{sunpl * effectivePath2Level}</b></color>]\n\n" +
               $"Increase <color=green><b>cooldown reduction on hit</b></color> by <color=green><b>{cdrpl:F2}s</b></color> per level. [<color=green><b>+{cdrpl * effectivePath2Level:F2}s</b></color>]\n\n" +
               $"{Level5Section(path2Level, passiveMaxBonus)}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float dpspl    = SFData?.path3SunrayDPSPerLevel    ?? 15f;
        float durpl    = SFData?.path3SkillDurationPerLevel ?? 0.5f;
        float diameterpl = SFData?.path3DiameterPerLevel   ?? 0.1f;
        string desc = details
            ? $"Conjures a large burst of solar energy and unleashes it, calling down a scorching beam from above dealing <color={PlantData.ElementalColor(elementalType)}><b>[({SFData?.baseSunrayDPS ?? 0f:F0}) + ({dpspl:F0}/Lvl.) + </b></color><color=#FFB6C1><b>{skillDamageMultiplier * 100f:F0}% Magic Power</b></color><color={PlantData.ElementalColor(elementalType)}><b>]</b></color> {PlantData.DamageTypeLabel(damageType)} per second to insects within a <color=green><b>[({SFData?.baseSunrayDiameter ?? 2f:F2}) + ({diameterpl:F2}/Lvl.)]</b></color> tile wide area for <color=green><b>[({data.baseSkillDuration:F1}) + ({durpl:F1}/Lvl.)]</b></color> seconds."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase damage by <color=green><b>{dpspl:F0}</b></color> per level. [<color=green><b>+{dpspl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase duration by <color=green><b>{durpl:F1}</b></color> second per level. [<color=green><b>+{durpl * effectivePath3Level:F1}</b></color>]\n\n" +
               $"Increase diameter by <color=green><b>{diameterpl:F2}</b></color> per level. [<color=green><b>+{diameterpl * effectivePath3Level:F2}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, "Unleashes an additional <color=orange><b>Sunray</b></color> at a random insect's location on the map.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
