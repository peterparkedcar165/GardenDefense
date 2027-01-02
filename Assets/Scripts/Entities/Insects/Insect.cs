using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

public enum Aggressivity { None, Low, High }

public abstract class Insect : Entity, IAttackable
{
    public static List<Insect> allInsects = new List<Insect>();          // enemies only (the wave)
    public static List<Insect> friendlyInsects = new List<Insect>();     // minions + hypnotized insects
    // looked up once: it was a mask lookup by name on every read, several times per frame per insect
    private static int _obstacleLayer = -1;
    protected static int ObstacleLayer => _obstacleLayer != -1 ? _obstacleLayer : (_obstacleLayer = LayerMask.GetMask("Obstacle"));

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        allInsects = new List<Insect>();
        friendlyInsects = new List<Insect>();
        // a scene added over the level (Plant Growth over its end screen) leaves them
        SceneManager.sceneLoaded += (scene, mode) => { if (mode == LoadSceneMode.Additive) return; allInsects.Clear(); friendlyInsects.Clear(); };
    }
    public int currentWaypointIndex = 0;
    protected Transform[] waypoints;
    public bool isFlying = false;
    public static float gravity = 9.8f;
    public static float fallDamageMultiplier = 8f;        // damage = velocity * this + maxHealth * healthPercent
    public static float fallDamageHealthMin = 0.08f;      // 8% maxHealth at minimum velocity
    public static float fallDamageHealthMax = 0.16f;      // 16% maxHealth at peak velocity
    public static float fallDamageHealthVelocityCap = 20f; // velocity at which health % reaches max
    public float verticalVelocity = 0f;
    public Entity fallDamageSource;
    // while a fall damages it (ApplyGravity), so what hears of its death knows the fall killed it
    public bool HurtByFall { get; private set; }
    // non-null while a carrier insect (e.g. Duskdarter, see ICarrierInsect) is carrying this one:
    // movement/attacking/gravity are all suspended and it just rides at the carrier's position,
    // resuming everything normally the instant it's dropped (carriedBy set back to null)
    public Insect carriedBy;

    // read off the CARRIER (see Duskdarter/DarklingBeetle overrides) by whichever insect it's
    // carrying, in FollowCarrier() below - lets each carrier tune how high its passenger rides
    // on its back independently, e.g. via its own InsectData field
    public virtual float CarryPickupHeight => 0.9f;

    // true for a carrier (e.g. Darkling Beetle) whose passenger is fully immune to new incoming
    // damage while carried - checked in the Damage() overrides just below. any DoT already
    // ticking on the passenger before pickup keeps ticking (its damage is tagged DoT), but no new
    // hit of any kind, single-target or AoE, can land. Duskdarter does NOT set this - its
    // passenger is merely excluded from single-target selection (see Plant.FindNearest etc.),
    // still vulnerable to AoE/splash like ICarrierInsect.cs's own doc comment describes
    protected virtual bool ShieldsCarriedPassenger => false;

    private bool IsShieldedFromDamage(DamageTag[] damageTag) =>
        carriedBy != null && carriedBy.ShieldsCarriedPassenger &&
        !System.Array.Exists(damageTag, t => t == DamageTag.DoT);

    public override bool Damage(float damageDealt, DamageType damageType, ElementalType elementalType, Entity source, bool canCrit, DamageTag[] damageTag, bool forceCrit = false, float? onHitEffectivenessOverride = null, Insect striker = null)
    {
        if (IsShieldedFromDamage(damageTag)) return false;
        return base.Damage(damageDealt, damageType, elementalType, source, canCrit, damageTag, forceCrit, onHitEffectivenessOverride, striker);
    }

    public override void Damage(float damageDealt, DamageType damageType, ElementalType elementalType, DamageTag[] damageTag)
    {
        if (IsShieldedFromDamage(damageTag)) return;
        base.Damage(damageDealt, damageType, elementalType, damageTag);
    }
    // generic movement freeze, e.g. Duskdarter pausing both itself and its about-to-be-carried
    // passenger during the pickup sequence. only blocks Move(); attacking is unaffected.
    // deliberately checked by Duskdarter's pickup eligibility scan (an insect paused this way,
    // e.g. already mid-pickup by someone else, shouldn't be picked up again)
    public bool movementPaused;

    // separate movement freeze specifically for an insect pausing to charge/recover its own
    // attack (e.g. Bombardier Beetle). kept distinct from movementPaused so a beetle mid-attack
    // still reads as pickup-eligible to Duskdarter, which only checks movementPaused
    public bool attackMovementPaused;

    // true while underground (an Earthworm digging its own tunnel, or any ground insect currently
    // being routed through a completed UndergroundTunnel). still moves along its assigned path,
    // but can't attack or be attacked/targeted while burrowed (see Entity.Damage's CanHitBurrowed
    // gate and Plant.IsValidNightTarget's DetectsBurrowed check)
    [System.NonSerialized] public bool isBurrowed;
    private Coroutine _burrowVisualRoutine;
    private float _visualRestY;
    private bool _visualRestYCaptured;
    private const float BurrowSinkOffset = 0.3f;
    private const float BurrowFadeDuration = 0.5f;
    private const float UnburrowFadeDuration = 0.25f;

    // fades the sprite out and sinks it slightly as it burrows (reversed, faster, on unburrow).
    // the health bar is untouched throughout, since it's a separate renderer from the sprite and
    // needs to stay visible so the player can still track a burrowed insect's position/health
    public void SetBurrowed(bool burrowed)
    {
        isBurrowed = burrowed;
        if (visual == null || _spriteRenderer == null) return;

        if (!_visualRestYCaptured)
        {
            _visualRestY = visual.localPosition.y;
            _visualRestYCaptured = true;
        }

        if (_burrowVisualRoutine != null) StopCoroutine(_burrowVisualRoutine);
        _burrowVisualRoutine = StartCoroutine(BurrowVisualRoutine(burrowed));
    }

    private IEnumerator BurrowVisualRoutine(bool burrowed)
    {
        float duration = burrowed ? BurrowFadeDuration : UnburrowFadeDuration;
        float startAlpha = _spriteRenderer.color.a;
        float endAlpha = burrowed ? 0f : 1f;
        float startY = visual.localPosition.y;
        float endY = burrowed ? _visualRestY - BurrowSinkOffset : _visualRestY;

        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float p = Mathf.Clamp01(t / duration);
            Color c = _spriteRenderer.color;
            c.a = Mathf.Lerp(startAlpha, endAlpha, p);
            _spriteRenderer.color = c;
            Vector3 pos = visual.localPosition;
            pos.y = Mathf.Lerp(startY, endY, p);
            visual.localPosition = pos;
            yield return null;
        }

        Color finalColor = _spriteRenderer.color;
        finalColor.a = endAlpha;
        _spriteRenderer.color = finalColor;
        Vector3 finalPos = visual.localPosition;
        finalPos.y = endY;
        visual.localPosition = finalPos;
        _burrowVisualRoutine = null;
    }
    public bool affectedByGravity => carriedBy == null && !isFlying && (!HasEffect<BubblePrisonEffect>() || verticalVelocity < 0f) && !HasEffect<VortexLiftEffect>();
    protected virtual bool FallDamageImmune => false;
    public bool isOnGround => visual != null && visual.localPosition.y <= 0.4f;

    // how far this insect's body is lifted above where it normally is, in world units: knocked up, hanging in a Bubble
    // Prison, carried up by a vortex, falling. the Visual's ground is 0.4; a flyer cruising at its own flight height
    // counts as 0, like an insect on the ground (Tommy, 2026-12-22: splash reach counts height, see SplashDistance)
    public float Lift
    {
        get
        {
            if (visual == null) return 0f;
            float rest = 0.4f;
            if (isFlying && this is FlyingInsect flyer) rest += flyer.flightHeight;
            return Mathf.Max(0f, visual.localPosition.y - rest) * Mathf.Abs(transform.lossyScale.y);
        }
    }

    // how high its body is over the ground under it right now, a flyer's own height included (Lift leaves that out)
    public float HeightOverGround => visual == null ? 0f : Mathf.Max(0f, visual.localPosition.y - 0.4f) * Mathf.Abs(transform.lossyScale.y);

    // obstacles and cliffs are 1 high (Tommy, 2026-12-28: "insects that have a current height of above 1 can actually be knocked
    // past an obstacle/cliff"): higher than that nothing stops a push, lower it stops at them as before
    public bool OverObstacles => HeightOverGround > Projectile.FliesOverHeight;

    // seconds until it is down again, from its height over the ground and its rising speed
    public float AirTimeLeft
    {
        get
        {
            if (visual == null || isOnGround) return 0f;
            float height = Mathf.Max(0f, visual.localPosition.y - 0.4f);
            float up = -verticalVelocity;
            return (up + Mathf.Sqrt(Mathf.Max(0f, up * up + 2f * gravity * height))) / gravity;
        }
    }

    // how far a splash has to reach this insect: across the ground from the splash's spot to this insect's, and up or
    // down from the splash's height (the Lift of the insect it burst on) to this insect's Lift. so a splash on an insect
    // knocked high into the air doesn't reach the insects on the ground under it (Tommy, 2026-12-22)
    public float SplashDistance(Vector3 groundCenter, float centerLift)
    {
        Vector2 across = transform.position - groundCenter;
        float up = Lift - centerLift;
        return Mathf.Sqrt(across.sqrMagnitude + up * up);
    }

    [SerializeField] public InsectData data;

    // base and final
    public float movementSpeed, baseMovementSpeed;
    public Vector2 windVelocity;
    public Vector2 windMomentum;
    // horizontal speed a flyer had the moment it was knocked out of the air (FlyingInsect.SetFlight).
    // it keeps drifting with it while it falls, stunned or not, and stops once it touches down
    public Vector3 fallMomentum;
    private Vector2 windBlockMask = Vector2.one;
    public Entity lastSource;
    public Aggressivity aggressivity = Aggressivity.None;
    public float targetingRange = 0f;
    // a carrier (e.g. Duskdarter) picks the eligible candidate with the highest value here,
    // rather than the slowest one - see InsectData.carryPriority
    public int carryPriority = 0;
    private float _plantAttackCooldown = 0f;

    // "stuck" detection for a melee insect chasing a plant target: if it's actively trying to
    // close the distance (not yet in attack range) but genuinely can't move - not immobilized,
    // just physically blocked by an obstacle it spotted the plant through/behind and can't path
    // around - for StuckDropDuration seconds straight, it gives up on that specific plant so it
    // falls back to normal path-walking instead of beelining into a wall forever
    private float _stuckTimer;
    private Plant _stuckIgnoredPlant;
    private float _stuckIgnoreTimer;
    private const float StuckDropDuration = 3f;
    private const float StuckIgnoreCooldown = 5f;

    // combat side. Friendly = minion / hypnotized: seeks enemy insects, holds or walks back.
    public Team team = Team.Enemy;
    // the wave that spawned it (ProceduralLevel through SpawnManager.Spawn), for its health scaling and
    // its mulch count while two waves run at once. 0: spawned some other way, so the current wave
    [System.NonSerialized] public int spawnWave;
    // spawned by its wave's elite group (ProceduralLevel). whether it is an elite at all is CountsAsElite
    [System.NonSerialized] public bool isElite;
    // a Heavy insect (InsectData.weight; Tommy, 2027-01-01: "Queen Ant, Snail, Bombardier Beetle"): the dandelion's cyclone only
    // slows it, it isn't carried. being an elite doesn't make one heavy (Tommy, 2026-12-05: it gathers elites too); a boss is,
    // as it was before (there is none yet)
    public bool IsHeavy => IsBoss || (data != null && data.weight == InsectWeight.Heavy);
    // an elite: from an elite group, or one by its own data (InsectData.threatType Elite, the word on its card): the Queen Ant
    // (Tommy, 2026-12-27: "queen ants should be considered Elite insects"). the poison shroom's mind control only takes one at
    // his max skill level (Tommy, 2026-12-26)
    public bool CountsAsElite => isElite || (data != null && data.threatType == ThreatType.Elite);
    // a boss (InsectData.threatType Boss)
    public bool IsBoss => data != null && data.threatType == ThreatType.Boss;
    // the plants that hurt it or put an effect on it, each an assist when it dies to another (PlantStats)
    public int Wave => spawnWave > 0 ? spawnWave : (GameManager.instance != null ? GameManager.instance.currentWave : 0);
    public bool movingBackward = false;                 // friendlies that retreat to find a fight
    // the insects on its side, for the ones that help those around them. a friendly one (Mind Controlled) helps the garden's,
    // and its plants too (Tommy, 2026-12-26: "queen ant would have to heal her own allies so this includes babies and plants",
    // "scout ants will benefit the friendly insects, and plants, except for plants it will increase attack speed", "glowworm
    // will heal plants and friendly insects"; they went on helping the enemy)
    protected List<Insect> OwnSide => team == Team.Friendly ? friendlyInsects : allInsects;
    protected virtual bool ChasesTarget => true;        // false = hold position, let the target come
    protected virtual bool ScalesWithWave => true;      // false = health is not scaled by wave number
    private const float EngageHold = 0.4f;              // engagement is refreshed each frame while in range
    protected float EngageRange => Mathf.Max(attackRange, targetingRange);

    private Vector3 _preDisplacePosition;
    private bool _isDisplaced = false;
    private bool _returningToPath = false;

    // knocked about, it has lost its way: once it stands again (or flies on) with nothing to fight it finds the road from where it is
    // (FindRoad). a push, a fall out of the air and a carrier's drop do that, and a home run or the cyclone's drop as it lands. a friendly one that holds
    // its spot goes back to that instead
    private bool _lost;

    public void LoseRoad()
    {
        _lost = true;
        _returningToPath = false;
        _returnRoute = null;
    }

    private bool HoldsItsSpot => team == Team.Friendly && !movingBackward;

    private void PushEnded()
    {
        _isDisplaced = false;
        if (HoldsItsSpot) _returningToPath = true;
        else LoseRoad();
    }

    // on a path tile it goes on to the next waypoint from there, off the road to the nearest path tile first (Tommy, 2026-12-29:
    // "each path tile should find its "previous" and "next" waypoint, this allows for an insect that is knocked onto a far path tile to
    // properly find its new waypoint"; RoadTiles, InsectLanding.ToRoad). on another entrance's road it takes that one. before, a pushed
    // insect walked back to where it was pushed from. one that finds no road keeps looking as it goes on to its old waypoint
    public void FindRoad()
    {
        if (waypoints == null || !InsectLanding.ToRoad(this, out RoadTiles.Stretch stretch, out List<Vector3> route)) return;
        if (!RoadTiles.SameRoad(stretch.road.waypoints, waypoints)) RerouteTo(stretch.road.waypoints, stretch.road.start);
        currentWaypointIndex = stretch.next;
        _lost = false;
        _returningToPath = false;
        _returnRoute = null;
        if (route != null) ReturnAlong(route, stretch.next);
    }

    // sends it walking route, a way around obstacles to its path, then on along the path from waypoint resumeAt
    private List<Vector3> _returnRoute;
    private int _returnStep, _resumeWaypoint;

    public Transform[] Waypoints => waypoints;

    public void ReturnAlong(List<Vector3> route, int resumeAt)
    {
        if (route == null || route.Count == 0) return;
        _returnRoute = route;
        _returnStep = 0;
        _resumeWaypoint = resumeAt;
        _preDisplacePosition = route[0];
        _isDisplaced = false;
        _returningToPath = true;
        _flewOver = _walkAround = _lost = false;
    }

    // it was pushed over an obstacle or a cliff's edge up there: it looks where it comes down as it sinks below their height
    // (ComesDown), then finds the road once it stands again, or the way around them back to the spot it holds (WalkAround)
    private bool _flewOver, _walkAround;
    // coming down on something it can't stand on, it slides off to the nearest tile it can. Claude's number: tiles a second at
    // most, when the fall itself is over sooner
    private Vector2 _slideFrom, _slideTo;
    private float _slideTime, _slid;
    private const float SlideSpeed = 8f;

    // the next look at where it comes down is due: a flyer knocked out of the air may be over anything
    protected void LookWhereItComesDown() => _flewOver = true;

    // a push's step from where it is: over everything while it is higher than an obstacle, up to them while it isn't. it
    // never leaves the map
    public Vector3 PushStep(Vector3 step)
    {
        if (!OverObstacles) return ClampStepAgainstObstacles(transform.position, step);
        if (!_flewOver)
        {
            SweepStep(transform.position, step, 0.15f, out _, out bool blocked);
            _flewOver = blocked || Physics2D.OverlapCircle(transform.position + step, 0.15f, ObstacleLayer);
        }
        return KeepOnMap(transform.position, step);
    }

    // true while it slides off what it came down on. what it does there is Claude's pick: it lands on the nearest tile it can
    // stand on with a way back on foot, as the saguaro's home run picks one (InsectLanding)
    private bool ComesDown()
    {
        if (_slideTime > 0f)
        {
            bool batted = HasEffect<HomeRunFlightEffect>();
            if (batted || !affectedByGravity)
            {
                // knocked on by a home run, or picked up again (a bubble, a carrier): it looks again when that lets it fall
                _slideTime = 0f;
                _flewOver = !batted;
                return false;
            }
            _slid += Time.deltaTime;
            float t = Mathf.Clamp01(_slid / _slideTime);
            Vector2 at = Vector2.Lerp(_slideFrom, _slideTo, t);
            transform.position = new Vector3(at.x, at.y, transform.position.z);
            if (t >= 1f) _slideTime = 0f;
            return true;
        }
        if (!_flewOver || !affectedByGravity || OverObstacles) return false;
        _flewOver = false;
        // a home run picked its tile already
        if (HasEffect<HomeRunFlightEffect>()) return false;
        if (HoldsItsSpot) _walkAround = true;
        else LoseRoad();
        Tile landing = InsectLanding.OffBlockers(this);
        if (landing == null) return false;

        windMomentum = Vector2.zero;
        fallMomentum = Vector3.zero;
        if (_isDisplaced) PushEnded();
        _slideFrom = transform.position;
        _slideTo = landing.transform.position;
        _slid = 0f;
        _slideTime = Mathf.Max(0.05f, AirTimeLeft, Vector2.Distance(_slideFrom, _slideTo) / SlideSpeed);
        return true;
    }

    // back on its feet past something it flew over: to the spot it holds it goes on foot, around what stands between
    private void WalkAround()
    {
        if (this is FlyingInsect) return;
        bool routed = _returnRoute != null;
        int resume = routed ? _resumeWaypoint : currentWaypointIndex;
        Vector3 goal;
        if (routed) goal = _returnRoute[_returnRoute.Count - 1];
        else if (_returningToPath) goal = _preDisplacePosition;
        else return;
        if (InsectLanding.WalkBlocked(transform.position, goal)) ReturnAlong(InsectLanding.WayRound(transform.position, goal), resume);
        else if (routed) ReturnAlong(new List<Vector3> { goal }, resume);
    }
    private bool _debugOnPath = false;
    private bool _offPathSlownessActive = false;

    // insect art faces left, like plants, and flipX mirrors it to face right (Tommy, 2026-11-27): one sprite is enough
    [SerializeField] protected Sprite spriteLeft;
    // a pose held for a moment each time it lands an attack, facing left like spriteLeft (Tommy, 2026-12-02: the wasp's
    // curled stinger); with none it keeps its usual sprite
    [SerializeField] protected Sprite spriteAttackLeft;
    [Tooltip("seconds the attack pose stays up after each attack")]
    [SerializeField] private float attackPoseTime = 0.3f;
    private float _attackPoseTimer;
    protected bool ShowingAttackPose => spriteAttackLeft != null && _attackPoseTimer > 0f;
    [System.NonSerialized] protected SpriteRenderer _spriteRenderer;
    protected bool _facingRight = false;
    // the way it is drawn facing; on a road up or down it keeps the way it faced before
    public bool FacesRight => _facingRight;
    // in combat with another insect it faces that one (TrackFacing), and then again the way it faced before
    private bool _facingFoe, _facedRight;
    private const float FacingSlack = 0.05f;
    // its body animation, facing left like spriteLeft (Tommy, 2026-12-07: the Soldier Ant's idle and walk): this Animator
    // on its Visual plays its controller's Idle state while the insect stands still and its Walk state while it walks,
    // each from its first frame when it starts (with no Walk, walking shows spriteLeft). moved while it can't walk itself
    // (carried, stunned, caught in the cyclone) it idles. the idle's first frame is the insect's portrait (InsectData.sprite)
    // and the portraits play the controller's default state, Idle (PlantPortraitAnimator). an insect with none shows
    // spriteLeft, and an Animator not named here (the acorn knight's shield) runs as before
    [Tooltip("the Animator on the Visual that plays its Idle state standing still and its Walk state walking; none shows spriteLeft")]
    [UnityEngine.Serialization.FormerlySerializedAs("idleAnimator")]
    [SerializeField] private Animator bodyAnimator;
    public RuntimeAnimatorController IdleController => bodyAnimator != null ? bodyAnimator.runtimeAnimatorController : null;
    [System.NonSerialized] private Animator _bodyAnimator;
    private bool _hasWalk;
    private int _bodyState;   // the state playing, 0 while it shows its sprite
    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int WalkState = Animator.StringToHash("Walk");
    private float _stillTime;
    // slower than this many units a second counts as standing still, once it has for this many seconds
    private const float StillSpeed = 0.05f;
    private const float StillDelay = 0.1f;

    protected override SpriteRenderer GetMainRenderer() => _spriteRenderer != null ? _spriteRenderer : base.GetMainRenderer();
    protected override GameObject MadeFrom => data != null ? data.insectPrefab : null;

    // the sprites of its own that it can show, its prefab's as well: what is made of them once can be ready before one of them
    // walks in (FriendFoeOutlines)
    public virtual void AddSprites(List<Sprite> to)
    {
        to.Add(spriteLeft);
        to.Add(spriteAttackLeft);
    }
    private Vector3 _prevPosition;
    // where its road starts: the spawn point it came from, or for one born along the road (a Queen Ant's young, a swarm's
    // companions) its parent's. friendlies walk back here and destroy themselves (MoveBackward)
    private Vector3 _spawnPosition;
    public Vector3 SpawnPoint => _spawnPosition;

    public virtual IAttackable target
    {
        get
        {
            // shooter insects never use the base melee/UpdateAttack pipeline - they run their own
            // custom ranged attack cycle instead (see IShooterInsect). an insect with its own
            // bespoke targeting (Moth, Wasp, Harvestman, etc.) overrides `target` itself, which
            // takes precedence over this base getter entirely, so this only affects shooters that
            // don't need anything fancier than "never melee, consult GetTauntTarget() myself"
            if (this is IShooterInsect) return null;

            // friendlies (minions, hypnotized) fight enemy insects and ignore taunts (which aim at plants)
            if (team == Team.Friendly) return FindNearestEnemyInRange();

            IAttackable taunted = Taunter();
            if (taunted != null)
            {
                // Ironbark family passive: a taunt (e.g. Saguaro's pulse) forces every insect onto
                // it regardless of aggressivity, so the Retained lock should apply the same way -
                // TryApplyIronbarkAggro already no-ops for a non-Ironbark or non-Plant taunter
                TryApplyIronbarkAggro(taunted);
                return taunted;
            }

            if (HasEffect<ObliviousEffect>() && aggressivity != Aggressivity.None) return null;

            // Punctured (or anything else that zeroes out Attack Damage): an insect that can't
            // deal damage has no reason to go pick a fight with a plant anymore, so it stops
            // hunting via the aggression mechanic entirely - a Taunt (handled above, which
            // already returned by this point) still drags it into one regardless
            if (attackDamage <= 0f) return null;

            switch (aggressivity)
            {
                case Aggressivity.High:
                {
                    IAttackable highTarget = GetWeightedPlantTarget();
                    TryApplyIronbarkAggro(highTarget);
                    return highTarget;
                }
                case Aggressivity.Low:
                    if (_plantAttackCooldown > 0) return null;
                    IAttackable mediumTarget = GetWeightedPlantTarget();
                    TryApplyIronbarkAggro(mediumTarget);
                    return mediumTarget;
                default:
                    return null;
            }
        }
    }

    private IAttackable _cachedWeightedTarget;

    // target is a property, read many times per frame (movement, attack, stuck-detection, etc) -
    // FindTauntWeightedPlantInRange rolls a fresh random pick every call, so calling it directly
    // from target's getter made an insect with 2+ comparable-weight plants in range flicker
    // between different "chosen" plants within the same frame (move toward one, attack another),
    // which read as the insect visibly spazzing out. caching the roll fixes that: it sticks with
    // the same plant until that plant is no longer a valid pick (dead, out of range or sight, unreachable),
    // at which point it rerolls. a Low-aggressivity insect additionally gets its cache cleared the
    // moment _plantAttackCooldown finishes (see UpdateAttack), so it picks a fresh target for its
    // next approach instead of beelining back to the same one forever
    private IAttackable GetWeightedPlantTarget()
    {
        // an Iris it went for stands beside a plant by now: that plant, not any other
        _cachedWeightedTarget = Iris.InPlaceOf(_cachedWeightedTarget);
        // cachedPlant != null uses Plant's own (UnityEngine.Object) overloaded operator, which
        // correctly detects an already-destroyed GameObject - cachedPlant.IsAlive alone does NOT
        // catch this, since IsAlive is just "health > 0" on the stale managed wrapper, which keeps
        // reporting its last-known value even after the underlying plant's GameObject is gone.
        // without this check, a plant destroyed while still cached here throws
        // MissingReferenceException out of GetApproachPoint's own transform access below, which
        // aborts Move() every frame from then on - the insect just stops in place for good
        bool cachedStillValid = _cachedWeightedTarget is Plant cachedPlant && cachedPlant != null && cachedPlant.IsAlive
            && CanReachPlant(cachedPlant)
            && cachedPlant.SeenDistance(Vector3.Distance(transform.position, cachedPlant.GetApproachPoint(transform.position))) <= targetingRange
            && StillSees(cachedPlant);

        if (cachedStillValid)
        {
            // a species that insists on some plants drops one it settled for as soon as one it insists
            // on comes into range (looked for twice a second); otherwise it keeps its pick as usual
            if (!HasPlantPreference || PrefersPlant((Plant)_cachedWeightedTarget) || Time.time < _nextPreferenceCheck)
                return _cachedWeightedTarget;
            _nextPreferenceCheck = Time.time + PreferenceCheckInterval;
            if (FindTauntWeightedPlantInRange() is Plant better && PrefersPlant(better))
                _cachedWeightedTarget = better;
            return _cachedWeightedTarget;
        }

        // nothing in range was found already this frame: don't search every plant again for each of
        // the many reads of `target` in the same frame (a found plant is kept by the cache above)
        if (_cachedWeightedTarget == null && _noWeightedTargetFrame == Time.frameCount)
            return null;

        _cachedWeightedTarget = FindTauntWeightedPlantInRange();
        if (_cachedWeightedTarget == null) _noWeightedTargetFrame = Time.frameCount;
        return _cachedWeightedTarget;
    }

    private int _noWeightedTargetFrame = -1;

    private static readonly DamageTag[] MeleeHitTags = { DamageTag.Melee, DamageTag.Attack };
    // a plant's summon's
    private static readonly DamageTag[] MinionMeleeHitTags = { DamageTag.Melee, DamageTag.Attack, DamageTag.MinionDamage };
    // a turned insect's: its own attack, and the skill's and a minion's damage (Tommy, 2026-12-27; Entity.Damage's striker)
    private static readonly DamageTag[] TurnedMeleeHitTags = { DamageTag.Melee, DamageTag.Attack, DamageTag.SkillDamage, DamageTag.MinionDamage };

    private float attackTimer;

    // bonus
    public float movementSpeedAdder, movementSpeedMultiplier;
    
    // damage multiplier against path blockers. nothing reads it yet: there are no path blockers in the game
    public virtual float eatMultiplier => 1f;

    public override void UpdateStats()
    {
        base.UpdateStats();
        movementSpeed = Mathf.Max(0f, baseMovementSpeed + movementSpeedAdder + (baseMovementSpeed * movementSpeedMultiplier));
    }

    public int sunDrop;
    public float sunDropAdder;
    public float sunDropMultiplier;
    public int currencyDrop;
    public float currencyDropAdder;
    public float currencyDropMultiplier;
    public int expDrop;
    public DamageType attackDamageType = DamageType.Physical;
    public ElementalType attackElementalType = ElementalType.Neutral;

    // Fungal Hypnosis hooks: when a hypnotized insect attacks, credit the damage to this entity
    // (the plant) instead of itself, and slow the victim's attack speed
    public Entity attackSourceOverride;
    public float attackSlowPercent;
    public float attackSlowDuration;

    // it was an enemy and fights for a plant now (the Poison Shroom's Mind Control), unlike a plant's summon
    public bool Turned => team == Team.Friendly && !(this is Minion);
    // who its hits, and what they inflict, come from: the plant it fights for, itself without one
    public Entity DamageCredit => attackSourceOverride != null ? attackSourceOverride : this;
    // itself when it was turned, nothing on an enemy: whose attack it is (Entity.Damage's striker) and what the effects of its
    // attack note (StatusEffect.minion)
    public Insect AsMinion => Turned ? this : null;

    private GameManager gameManager;
    private Transform aimPoint;
    public Transform visual;
    private Transform _shadow;
    private Renderer _shadowRenderer;

    // the middle of its shadow on the ground (its feet when it shows none): water drowns it when the middle of its shadow is
    // in a water tile (Tommy, 2026-12-05; WaterZone)
    public Vector3 ShadowMiddle
    {
        get
        {
            if (_shadowRenderer == null || !_shadowRenderer.enabled || !_shadowRenderer.gameObject.activeInHierarchy) return transform.position;
            return _shadowRenderer.bounds.center;
        }
    }
    // every waypoint is aimed at its own random point within this many units of its centre, on each axis, picked once
    // per insect per waypoint (Tommy, 2026-12-03: -0.3 to 0.3), so insects don't all walk one line. it was one offset of
    // up to 0.1 for the whole path
    private const float WaypointLeeway = 0.3f;
    private Vector2[] _waypointOffsets;
    private Transform[] _waypointOffsetsFor;

    // where this insect heads for at waypoint i: its centre plus this insect's own offset for it. a new path (a reroute,
    // being dropped by a carrier) gets new offsets
    protected Vector3 WaypointTarget(int i)
    {
        if (_waypointOffsetsFor != waypoints || _waypointOffsets == null || _waypointOffsets.Length != waypoints.Length)
        {
            _waypointOffsetsFor = waypoints;
            _waypointOffsets = new Vector2[waypoints.Length];
            for (int k = 0; k < waypoints.Length; k++)
                _waypointOffsets[k] = new Vector2(Random.Range(-WaypointLeeway, WaypointLeeway), Random.Range(-WaypointLeeway, WaypointLeeway));
        }
        return waypoints[i].position + (Vector3)_waypointOffsets[i];
    }

    // Base/Visual hit radii for projectiles (see Projectile.cs): Base is this insect's own ground
    // position (transform.position) - a projectile's Base must be within BaseHitboxRadius of it
    // for a hit to even be considered, regardless of height. Visual is GetAimPoint() (follows
    // flight/levitation) - the projectile's own Visual must ALSO actually be touching it there.
    // both conditions have to hold, so a ground insect merely sharing a flying target's world-Y
    // band can't steal a hit it was never actually in the way of on the ground
    [Header("Hit Radii (Projectiles)")]
    [SerializeField] private float baseHitboxRadius = 0.3f;
    [SerializeField] private float visualHitboxRadius = 0.3f;
    public float BaseHitboxRadius => baseHitboxRadius;
    public float VisualHitboxRadius => visualHitboxRadius;

    // an insect whose pixel art is drawn bigger than 96 map pixels (the Queen Ant's 128 frame, about 198 drawn) wades through
    // water instead of drowning (Tommy, 2026-12-02); smaller ones still drown: the Snail (80 since Tommy made it 1.25x on
    // 2026-12-03; the line was 64 until then, moved so it still drowns), the Wasp (64), the scaled down Scout and Soldier
    // Ants (54). the drawn size counts its scale (the Queen at 0.85, Tommy 2026-12-03). painted art drowns as before
    private bool _tooBigToDrownKnown, _tooBigToDrown;
    public bool TooBigToDrown
    {
        get
        {
            if (_tooBigToDrownKnown) return _tooBigToDrown;
            _tooBigToDrownKnown = true;
            SpriteRenderer drawn = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            Sprite sprite = spriteLeft != null ? spriteLeft : drawn != null ? drawn.sprite : null;
            if (sprite == null || visual == null || sprite.pixelsPerUnit <= 0f) return _tooBigToDrown = false;
            // map pixels an art pixel covers (the map draws 64 game pixels a unit): about 1 for pixel art, scaled or not
            // (the Queen's 1.55); painted art's are far finer (0.06 to 0.16), so it never counts
            float artPixel = Mathf.Abs(visual.lossyScale.x) / sprite.pixelsPerUnit * 64f;
            if (artPixel < 0.5f) return _tooBigToDrown = false;
            float drawnFrame = Mathf.Max(sprite.rect.width, sprite.rect.height) * artPixel;
            return _tooBigToDrown = drawnFrame > 96.5f;
        }
    }
    // how far above the Visual's position the middle of the drawn body is, in world units. 0 for an insect whose sprite
    // is centred on its Visual; more for one drawn up from a pivot near its feet (the Queen Ant, Tommy, 2026-12-02: her
    // 128 px frame). shots aim there and the numbers and effects show there. the Visual itself stays at 0.4 on the
    // ground, as every insect's does (gravity, flight and burrowing all work from it)
    [SerializeField] private float bodyCentreLift = 0f;

    protected override void Awake()
    {
        base.Awake();
        allInsects.Add(this);
    }

    void OnDestroy()
    {
        MulchManager.instance?.NotifyInsectDestroyed(this);
        allInsects.Remove(this);
        friendlyInsects.Remove(this);
        if (PlantUpgradeUI.instance != null && PlantUpgradeUI.instance.GetSelectedInsect() == this)
            PlantUpgradeUI.instance.HidePanel();
        ReleaseHitFlashMaterial();
    }

    private Transform[]   _pendingPath;
    private Vector3?      _pendingSpawnPoint;

    /// <summary>Called by SpawnManager immediately after Instantiate, before Start runs. spawnPoint: where the path starts,
    /// for an insect born along it. Left out, it is where the insect stands.</summary>
    public void SetPath(Transform[] path, Vector3? spawnPoint = null)
    {
        _pendingPath = path;
        _pendingSpawnPoint = spawnPoint;
    }

    // live re-route (unlike SetPath, which only stages a path for the next Start()): used by
    // UndergroundTunnel to divert an already-walking insect through the tunnel mid-route. spawnPoint: where the new road
    // starts, when it is one from another entrance (the dandelion's cyclone)
    public void RerouteTo(Transform[] newWaypoints, Vector3? spawnPoint = null)
    {
        waypoints = newWaypoints;
        currentWaypointIndex = 0;
        if (spawnPoint.HasValue) _spawnPosition = spawnPoint.Value;
    }

    // the remaining stretch of this insect's own current path (from wherever it currently is),
    // starting at whichever of those waypoints sits nearest to `position`. used to splice a
    // tunnel's exit back onto the insect's normal route instead of restarting it from the top
    public Transform[] GetPathFromNearest(Vector3 position)
    {
        if (waypoints == null || waypoints.Length == 0) return new Transform[0];

        int nearestIndex = currentWaypointIndex;
        float nearestDist = float.MaxValue;
        for (int i = currentWaypointIndex; i < waypoints.Length; i++)
        {
            if (waypoints[i] == null) continue;
            float d = Vector3.Distance(position, waypoints[i].position);
            if (d < nearestDist) { nearestDist = d; nearestIndex = i; }
        }

        Transform[] result = new Transform[waypoints.Length - nearestIndex];
        System.Array.Copy(waypoints, nearestIndex, result, 0, result.Length);
        return result;
    }

    protected override void Start()
    {
        // scale before base.Start() applies the starting shield effect, so an insect with a
        // starting shield (e.g. Snail) gets a shield that grows with the wave the same way
        // baseMaxHealth already does below
        if (ScalesWithWave)
            startingShield *= WaveHealthMultiplier(Wave);
        base.Start();
        gameManager = FindAnyObjectByType<GameManager>();
        // counted under the wave it spawned in, for the mulch guaranteed when a wave's last insect
        // dies or leaks. friendlies (minions) are never counted
        MulchManager.instance?.RegisterInsect(this);
        // fought from now on: the loadout screen stops marking this insect NEW
        if (team != Team.Friendly) SaveManager.instance?.MarkInsectSeen(data);
        waypoints  = _pendingPath ?? PathManager.instance.waypoints;
        // an insect without its own exp gives a quarter of its sun, rounded up (half of the old half, Tommy 2026-12-03, when
        // every insect's exp was halved); every insect has its own today
        expDrop = data != null && data.expDrop > 0 ? data.expDrop : Mathf.CeilToInt(sunDrop / 2 / 2f);
        aimPoint = transform.Find("AimPoint");
        visual = transform.Find("Visual");
        _shadow = transform.Find("Shadow");
        _shadowRenderer = _shadow != null ? _shadow.GetComponent<Renderer>() : null;
        _spriteRenderer = visual?.GetComponent<SpriteRenderer>();
        // off until ShowBody picks a state; asked for its Walk while the prefab still has it on
        _bodyAnimator = IdleController != null ? bodyAnimator : null;
        if (_bodyAnimator != null)
        {
            _hasWalk = _bodyAnimator.isActiveAndEnabled && _bodyAnimator.HasState(0, WalkState);
            _bodyAnimator.enabled = false;
        }
        _prevPosition = transform.position;
        _spawnPosition = _pendingSpawnPoint ?? transform.position;   // captured at spawn (the SpawnPoint it came from)


        CreateHealthWidget();
        if (visual != null && healthBarInstance != null)
        {
            healthBarInstance.transform.SetParent(visual);
            healthBarInstance.transform.localPosition = new Vector3(-0.475f, 0.6f, 0);
        }

        if (ScalesWithWave)
        {
            int waveNumber = Wave;
            baseMaxHealth   *= WaveHealthMultiplier(waveNumber);
            // the armor bonus stops growing at the wave the health plateau starts (wave 15 with a 3x cap)
            int armorWave = Mathf.Min(waveNumber, PlateauWave());
            armorAdder      += (armorWave - 1) * Random.Range(1, 2);
            magicArmorAdder += (armorWave - 1) * Random.Range(1, 2);
        }
        UpdateStats();
        health = maxHealth;
        RefreshHealthBarVisibility();
    }

    // the running level's cap on the health scaling (LevelConfig.maxHealthMultiplier). 0 or less, or
    // no running level (a test scene), means no cap
    private static float HealthMultiplierCap()
    {
        LevelConfig config = ProceduralLevel.CurrentConfig;
        return config != null && config.maxHealthMultiplier > 0f ? config.maxHealthMultiplier : float.PositiveInfinity;
    }

    // wave 1 gets no bonus. each wave after that compounds a bonus that grows by 0.8 percentage
    // points per wave (wave 2 = +4%, wave 3 = +4.8%, wave 4 = +5.6%, ...), multiplied on top of the
    // previous wave's total. fixed, no randomness. it stops at the level's cap (3x reached at wave 15)
    private static float UncappedWaveHealthMultiplier(int waveNumber)
    {
        float multiplier = 1f;
        for (int w = 2; w <= waveNumber; w++)
        {
            float stepBonus = 0.04f + 0.008f * (w - 2);
            multiplier *= 1f + stepBonus;
        }
        return multiplier;
    }

    // the level's own multiplier comes on top, the cap doesn't touch it (LevelConfig.insectHealthMultiplier)
    private static float WaveHealthMultiplier(int waveNumber) =>
        Mathf.Min(UncappedWaveHealthMultiplier(waveNumber), HealthMultiplierCap()) * (ProceduralLevel.CurrentConfig?.insectHealthMultiplier ?? 1f);

    // the first wave whose health multiplier reaches the cap (wave 15 with a cap of 3), or
    // int.MaxValue when there is no cap
    private static int PlateauWave()
    {
        float cap = HealthMultiplierCap();
        if (float.IsPositiveInfinity(cap)) return int.MaxValue;
        float multiplier = 1f;
        for (int w = 2; w < 1000; w++)
        {
            multiplier *= 1f + 0.04f + 0.008f * (w - 2);
            if (multiplier >= cap) return w;
        }
        return int.MaxValue;
    }

    // an insect on the ground where only the very top of pines covers it (Tile.underTreeTop) is drawn behind the trees,
    // like a plant standing there (Tommy, 2026-11-30); one flying or carried stays over them. its health bar sorts on its
    // own and stays over the trees, as a plant's widget does. the tile is looked up again only when it walks onto another
    private UnityEngine.Rendering.SortingGroup _underTrees;
    private Vector2Int _coverKey = new Vector2Int(int.MinValue, int.MinValue);
    private bool _coverUnder;

    private void UpdateTreeCover()
    {
        Vector3 at = transform.position;
        Vector2Int key = new Vector2Int(Mathf.FloorToInt(at.x * 2f), Mathf.FloorToInt(at.y * 2f));
        if (key != _coverKey)
        {
            _coverKey = key;
            Tile tile = Tile.At(at);
            _coverUnder = tile != null && tile.underTreeTop;
        }
        SortUnderTrees(_coverUnder && !isFlying);
    }

    private void SortUnderTrees(bool under)
    {
        if (_underTrees == null)
        {
            if (!under) return;
            _underTrees = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            _underTrees.sortingLayerName = Plant.UnderTreesLayer;
            _underTrees.sortingOrder = Plant.UnderTreesOrder;
            _underTrees.enabled = false;
        }
        if (_underTrees.enabled == under) return;
        if (under && healthBarInstance != null) Plant.SortOnItsOwn(healthBarInstance.transform);
        _underTrees.enabled = under;
    }

    protected override void Update()
    {
        base.Update();
        ApplyGravity();
        if (isDying)
        {
            // no more walking or tracking once dying (Move()'s own isDying guard), but a knock back still carries the body
            CorpseDrift();
        }
        else if (carriedBy != null)
        {
            // the carrier already casts a shadow at this same ground position - showing the
            // passenger's own shadow too would just double it up directly underneath
            if (_shadow != null && _shadow.gameObject.activeSelf) _shadow.gameObject.SetActive(false);
            FollowCarrier();
            SortUnderTrees(false);
        }
        else
        {
            if (_shadow != null && !_shadow.gameObject.activeSelf) _shadow.gameObject.SetActive(true);
            Move();
            UpdateTreeCover();
            // burrowed: still travels its (tunnel) path, but can't fight or be off-path slowed
            // while underground and undetectable
            if (!isBurrowed)
            {
                UpdateAttack();
                RefreshEngagement();
                DebugPathTile();
            }
        }
        SyncAimPoint();
        TrackFacing();
        if (_attackPoseTimer > 0f) _attackPoseTimer -= Time.deltaTime;
        UpdateFacingSprite();
        UpdateDarknessVisibility();
    }

    // while carried: no pathing, targeting, or attacking of its own, just riding along at a
    // fixed height above the carrier's own visual (as if sitting on its back) instead of on the
    // ground - tracking the carrier's VISUAL, not its root, so a knock-up or any other effect
    // that bounces the carrier's sprite up carries the passenger's sprite up right along with it
    private void FollowCarrier()
    {
        transform.position = carriedBy.transform.position;

        // stay in lockstep with the carrier's own path progress for as long as it's carried, so
        // dropping doesn't snap it back onto its own stale route - which by then could be far
        // behind, or on an entirely different lane, from wherever the carrier actually is
        waypoints = carriedBy.waypoints;
        currentWaypointIndex = carriedBy.currentWaypointIndex;
        _spawnPosition = carriedBy._spawnPosition;

        if (visual == null) return;
        float carrierVisualY = carriedBy.visual != null ? carriedBy.visual.localPosition.y : 0f;
        Vector3 pos = visual.localPosition;
        pos.y = carrierVisualY + carriedBy.CarryPickupHeight;
        visual.localPosition = pos;
    }

    // in dark (cave) levels, hide the entire insect (body, health bar, shield, etc.)stead,
    // while it stands outside any emitted light, so the player only sees insects in
    // illuminated areas. uses forceRenderingOff so it never fights enabled/SetActive
    // logic elsewhere. visual only , movement, attacks, and targeting are unaffected
    private float _darknessCheckTimer;
    private const float darknessCheckInterval = 0.15f;
    private Renderer[] _cachedRenderers;
    private bool _renderersHidden;
    public bool HiddenInDark => _renderersHidden;

    private void UpdateDarknessVisibility()
    {
        if (isDying) return;

        _darknessCheckTimer -= Time.deltaTime;
        if (_darknessCheckTimer > 0f) return;
        _darknessCheckTimer = darknessCheckInterval;

        // only cave levels (pitchBlack) hide insects in shadow; other dark levels keep them visible
        bool pitchBlack = DarknessManager.instance != null && DarknessManager.instance.pitchBlack;
        bool shouldHide = pitchBlack && !DarknessManager.instance.IsIlluminated(transform.position);
        if (shouldHide == _renderersHidden && _cachedRenderers != null) return;
        _renderersHidden = shouldHide;

        if (_cachedRenderers == null)
            _cachedRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in _cachedRenderers)
            if (r != null) r.forceRenderingOff = shouldHide;
    }

    // the insect it is in combat with, null for none: for an enemy the friendly that holds it or the buckler that taunts it, for a
    // friendly the enemy it goes for, or the one it stands and shoots at. two in combat face each other wherever their road leads
    // (Tommy, 2026-12-28: "insects that are in combat should be facing each other. regardless of the waypoint's relative
    // position, then when the combat is over it goes back to normal"). a summon and the buckler don't turn. the Leaf Assassin holds an
    // insect in a fight too, so it turns to him; to a plant that only taunts it, it doesn't
    private Entity Adversary()
    {
        if (carriedBy != null || this is Minion) return null;
        Entity foe = team != Team.Friendly ? InFightWith()
            : this is IShooterInsect shooter ? (attackMovementPaused ? shooter.ShotTarget as Insect : null)
            : _engagedEnemy;
        return IsLiving(foe) ? foe : null;
    }

    private Entity InFightWith()
    {
        IAttackable taunter = Taunter();
        if (taunter is Plant plant) return ReferenceEquals(GetEffect<EngagedEffect>()?.taunter, plant) ? plant : null;
        return taunter as Insect;
    }

    private void TrackFacing()
    {
        Vector2 delta = transform.position - _prevPosition;
        Entity foe = Adversary();
        if (foe != null)
        {
            if (!_facingFoe) _facedRight = _facingRight;
            _facingFoe = true;
            // a stunned or frozen one can't turn, and one right above or below keeps the way it faces
            float side = foe.transform.position.x - transform.position.x;
            if (Mathf.Abs(side) > FacingSlack && !HasEffect<HardCrowdControl>()) _facingRight = side > 0f;
        }
        else if (_facingFoe)
        {
            _facingFoe = false;
            _facingRight = _facedRight;
        }
        else if (Mathf.Abs(delta.x) > 0.001f)
            _facingRight = delta.x > 0;
        // how long it has stood still; a paused frame moves nothing and changes nothing
        if (Time.deltaTime > 0f)
            _stillTime = delta.magnitude < StillSpeed * Time.deltaTime ? _stillTime + Time.deltaTime : 0f;
        _prevPosition = transform.position;
    }

    protected virtual void UpdateFacingSprite()
    {
        if (ShowBody()) return;
        ShowFacing(ShowingAttackPose ? spriteAttackLeft : spriteLeft);
    }

    // the picture its head is measured on, and where the head is on it (InsectData.head; Tommy, 2027-01-02): one that flies has two. an
    // animation's frames go by the picture of it standing
    public virtual Sprite HeadPicture => spriteLeft;
    public virtual Vector2 HeadShare => data != null ? data.head : new Vector2(0.2f, 0.1f);

    // plays the Idle while it stands still or is moved without walking, the Walk while it walks (not while an attack pose
    // is up or it's dying), mirrored while it faces right like spriteLeft; true while one shows. a frozen insect's holds
    // its frame
    protected bool ShowBody()
    {
        int state = 0;
        if (_bodyAnimator != null && !isDying && !ShowingAttackPose)
        {
            // a Confused insect is walking, back along its path, though that is a hard crowd control
            bool walking = _stillTime < StillDelay && carriedBy == null && (!HasEffect<HardCrowdControl>() || ConfusedEffect.Walking(this));
            state = !walking ? IdleState : _hasWalk ? WalkState : 0;
        }
        if (state != _bodyState)
        {
            _bodyState = state;
            if (_bodyAnimator != null)
            {
                _bodyAnimator.enabled = state != 0;
                if (state != 0) _bodyAnimator.Play(state, 0, 0f);
            }
        }
        if (state == 0) return false;
        _bodyAnimator.speed = HasEffect<FreezeEffect>() ? 0f : 1f;
        if (_spriteRenderer != null) _spriteRenderer.flipX = _facingRight;
        return true;
    }

    // shows the insect's left facing sprite, mirrored while it faces right. an insect with no sprite of its own (the
    // acorn knight's shield) keeps its own look and flip
    protected void ShowFacing(Sprite sprite)
    {
        if (_spriteRenderer == null || sprite == null) return;
        _spriteRenderer.sprite = sprite;
        _spriteRenderer.flipX = _facingRight;
    }

    private void ApplyGravity()
    {
        // a paused frame moves nothing: without this a knock up given while paused (a skill cast while paused) found
        // the insect still at the ground on the next frame, counted it as landed and zeroed its launch
        if (visual == null || !affectedByGravity || Time.deltaTime <= 0f) return;
        if (!isOnGround || verticalVelocity < 0f)
        {
            verticalVelocity += gravity * Time.deltaTime;
            Vector3 pos = visual.localPosition;
            pos.y -= verticalVelocity * Time.deltaTime;
            bool fell = false;
            if (pos.y <= 0.4f)
            {
                pos.y = 0.4f;
                fell = verticalVelocity >= 3f;
                // a body knocked up by the hit that killed it lands without hurting anything (Tommy, 2026-12-11)
                if (verticalVelocity >= 3f && !FallDamageImmune && !isDying)
                {
                    float healthPercent = Mathf.Lerp(fallDamageHealthMin, fallDamageHealthMax, Mathf.Clamp01((verticalVelocity - 3f) / (fallDamageHealthVelocityCap - 3f)));
                    float fallDmg = (verticalVelocity * fallDamageMultiplier + maxHealth * healthPercent);
                    Entity src = fallDamageSource != null ? fallDamageSource : lastSource;
                    HurtByFall = true;
                    if (src != null)
                    {
                        fallDmg *= (1f + src.fallDamage) * (1f - fallDamageResistance);
                        Damage(fallDmg, DamageType.Physical, ElementalType.Neutral, src, false, new DamageTag[0]);
                        ApplyEffect(new StunEffect(this, 2f, 1, src));
                    }
                    else
                        Damage(fallDmg, DamageType.Physical, ElementalType.Neutral, new DamageTag[0]);
                    HurtByFall = false;
                }
                verticalVelocity = 0f;
            }
            visual.localPosition = pos;
            // dust for every one that falls hard enough to be hurt, whatever brought it down (Tommy, 2027-01-02), also those no fall hurts and
            // the dead (a proposal of GD - Leaf Assassin Cuts Prompt)
            if (fell) FallDust.Raise(this);
        }
        else
        {
            verticalVelocity = 0f;
        }
    }

    protected override void OnHover()
    {
        base.OnHover();
        _widgetHovered = true;
    }

    protected override void OnHoverExit()
    {
        _widgetHovered = false;
        if (health >= maxHealth && !HasShield() && healthBarInstance != null)
            healthBarInstance.SetActive(false);
    }

    // the plants' bar widget without the skill circle (Tommy, 2026-11-20), red for enemies and
    // green like a plant's for friendlies. it follows the Visual, just above its sprite. without
    // Resources/PlantWidgetStyle.asset the old bar is spawned instead
    private PlantWidget _widget;
    private bool _widgetHovered;
    protected PlantWidget HealthWidget => _widget;
    // the transform the bar sits over and follows
    protected virtual Transform HealthWidgetAnchor => visual != null ? visual : transform;
    // false: the bar stays at HealthWidgetHeight instead of just above the sprite
    protected virtual bool HealthWidgetFollowsSprite => true;
    // world units from the anchor to the bar's middle, until (or instead of) the sprite measuring
    protected virtual float HealthWidgetHeight => 0.6f;

    private void CreateHealthWidget()
    {
        if (_widget != null || healthBarInstance != null) return;
        _widget = PlantWidget.Create(HealthWidgetAnchor, HealthWidgetHeight, false);
        if (_widget == null) { SpawnHealthBar(); return; }
        if (HealthWidgetFollowsSprite && _spriteRenderer != null)
            _widget.FollowSpriteTop(_spriteRenderer, data != null ? data.widgetHeightOffset : 0);
    }

    // shows while hurt or shielded, hovered or selected, like the old bar
    protected override void TickHealthWidget(bool shieldJustExpired)
    {
        if (_widget == null) return;
        _widget.SetHealth(health, maxHealth, TotalShield, shieldJustExpired);
        _widget.SetEnemy(team != Team.Friendly);
        bool selected = PlantUpgradeUI.instance != null && PlantUpgradeUI.instance.GetSelectedInsect() == this;
        bool hurt = health < maxHealth || TotalShield > 0f;
        _widget.SetVisible(IsAlive && (hurt || _widgetHovered || selected));
        // the primer icon over the bar stays up whether the bar shows or not, but not on a dying insect or one hidden
        // in the dark
        _widget.SetTopIconAllowed(IsAlive && !_renderersHidden);
    }

    // a primer's icon over this insect's health bar (ElementalDebuff), up until ClearTopIcon with the same key. false
    // when it has no bar widget (the old bar), and the primer places its own icon then
    public bool ShowTopIcon(object key, Sprite sprite, float scale, int gapPixels)
    {
        if (_widget == null) return false;
        _widget.SetTopIcon(key, sprite, scale, gapPixels);
        return true;
    }

    public void ClearTopIcon(object key)
    {
        if (_widget != null) _widget.ClearTopIcon(key);
    }

    // it is there at once, without fading in
    public void FinishTopIcon(object key)
    {
        if (_widget != null) _widget.FinishTopIcon(key);
    }

    protected virtual Vector3 AimPointOffset => Vector3.zero;

    private void SyncAimPoint()
    {
        if (visual != null && aimPoint != null)
        {
            Vector3 desired = visual.localPosition + AimPointOffset;
            if (aimPoint.localPosition != desired)
                aimPoint.localPosition = desired;
        }
    }

    // clamps a displacement step against obstacle colliders with collide and slide:
    // the insect moves up to the wall, then the blocked remainder is projected along
    // the wall surface, so a diagonal push into a wall keeps its sideways component.
    // swept circle, so thin walls cannot be tunneled through no matter the step size.
    // a step that starts inside a collider is allowed, so a stuck insect can escape
    public static Vector3 ClampStepAgainstObstacles(Vector3 from, Vector3 step, float bodyRadius = 0.15f)
    {
        Vector3 moved = SweepStep(from, step, bodyRadius, out Vector2 normal, out bool blocked);
        if (blocked)
        {
            Vector3 remaining = step - moved;
            Vector3 slide = remaining - (Vector3)(normal * Vector2.Dot(remaining, normal));
            moved += SweepStep(from + moved, slide, bodyRadius, out _, out _);
        }

        return KeepOnMap(from, moved);
    }

    // displacement may not leave the map rectangle. only applies to insects that are
    // already inside it, so insects walking in from an off map spawn are unaffected
    private static Vector3 KeepOnMap(Vector3 from, Vector3 moved)
    {
        Bounds map = CameraFit.MapBounds;
        if (map.size.sqrMagnitude > 0f && map.Contains(new Vector3(from.x, from.y, map.center.z)))
        {
            Vector3 dest = from + moved;
            dest.x = Mathf.Clamp(dest.x, map.min.x + 0.1f, map.max.x - 0.1f);
            dest.y = Mathf.Clamp(dest.y, map.min.y + 0.1f, map.max.y - 0.1f);
            moved = dest - from;
        }
        return moved;
    }

    private static Vector3 SweepStep(Vector3 from, Vector3 step, float bodyRadius, out Vector2 normal, out bool blocked)
    {
        normal = Vector2.zero;
        blocked = false;
        float dist = step.magnitude;
        if (dist < 0.0001f) return Vector3.zero;
        Vector2 dir = step / dist;
        RaycastHit2D hit = Physics2D.CircleCast(from, bodyRadius, dir, dist, ObstacleLayer);
        if (hit.collider == null || hit.distance <= 0.001f) return step;
        // grazing and parallel contacts do not block. this prevents the sweep from catching
        // on the seams between adjacent tile colliders while sliding along a flat wall
        if (Vector2.Dot(dir, hit.normal) > -0.05f) return step;
        blocked = true;
        normal = hit.normal;
        return (Vector3)(dir * Mathf.Max(0f, hit.distance - 0.02f));
    }

    protected virtual void Move()
    {
        if (_stuckIgnoreTimer > 0f) _stuckIgnoreTimer -= Time.deltaTime;

        if (isDying) return;
        if (movementPaused || attackMovementPaused) return;
        if (waypoints == null) return;
        if (ComesDown()) return;

        bool wasDisplaced = windMomentum.sqrMagnitude > 0.001f;

        if (windVelocity.sqrMagnitude > 0.001f)
        {
            if (!_isDisplaced && !_returningToPath)
            {
                _preDisplacePosition = transform.position;
                _isDisplaced = true;
            }
            windMomentum = new Vector2(windVelocity.x * windBlockMask.x, windVelocity.y * windBlockMask.y);
            windVelocity = Vector2.zero;
        }
        else
        {
            windBlockMask = Vector2.one;
            windMomentum = Vector2.Lerp(windMomentum, Vector2.zero, 5f * Time.deltaTime);
            if (windMomentum.sqrMagnitude <= 0.001f) windMomentum = Vector2.zero;
        }

        windBlockMask = Vector2.one;

        if (windMomentum.sqrMagnitude > 0.001f)
        {
            Vector3 delta = (Vector3)windMomentum * Time.deltaTime;
            Vector3 newPos = transform.position + delta;
            if (OverObstacles)
            {
                transform.position += PushStep(delta);
            }
            else if (!Physics2D.OverlapCircle(newPos, 0.3f, ObstacleLayer))
            {
                transform.position = newPos;
            }
            else
            {
                Vector3 newPosX = transform.position + new Vector3(delta.x, 0f, 0f);
                Vector3 newPosY = transform.position + new Vector3(0f, delta.y, 0f);
                if (!Physics2D.OverlapCircle(newPosX, 0.3f, ObstacleLayer))
                {
                    transform.position = newPosX;
                    windMomentum.y = 0f;
                    windBlockMask.y = 0f;
                }
                else if (!Physics2D.OverlapCircle(newPosY, 0.3f, ObstacleLayer))
                {
                    transform.position = newPosY;
                    windMomentum.x = 0f;
                    windBlockMask.x = 0f;
                }
                else
                {
                    windMomentum = Vector2.zero;
                    windBlockMask = Vector2.zero;
                }
            }
        }

        // the push just ended this frame
        if (wasDisplaced && windMomentum.sqrMagnitude <= 0.001f) PushEnded();

        // a flyer knocked out of the air keeps its flying momentum until it lands, even when stunned
        // or frozen, then the normal rules (and any crowd control) take over. held in a bubble or
        // already on the ground means there's no fall to carry it through
        if (fallMomentum.sqrMagnitude > 0.0001f)
        {
            if (affectedByGravity && !isOnGround)
                transform.position += PushStep(fallMomentum * Time.deltaTime);
            else
                fallMomentum = Vector3.zero;
        }

        if (HasEffect<HardCrowdControl>()) return;
        if (HasEffect<BubblePrisonEffect>()) return;
        if (affectedByGravity && !isOnGround) return;

        if (_walkAround && !_isDisplaced)
        {
            _walkAround = false;
            WalkAround();
        }
        // one with something to fight goes for that first (Claude's reading), and finds the road from there after
        if (_lost && !_isDisplaced && !(target is IAttackable foe && foe.IsAlive)) FindRoad();

        if (_returningToPath)
        {
            float dist = Vector3.Distance(transform.position, _preDisplacePosition);
            if (dist < 0.1f && _returnRoute != null && _returnStep + 1 < _returnRoute.Count)
            {
                _preDisplacePosition = _returnRoute[++_returnStep];
            }
            else if (dist < 0.1f)
            {
                _returningToPath = false;
                if (_returnRoute != null && waypoints != null)
                    currentWaypointIndex = Mathf.Clamp(_resumeWaypoint, 0, waypoints.Length);
                _returnRoute = null;
            }
            else
            {
                Vector3 dir = (_preDisplacePosition - transform.position).normalized;
                transform.position += dir * GetMoveSpeed() * Time.deltaTime;
            }
            return;
        }

        // read once: `target` works its answer out again on every read
        IAttackable moveTarget = target;
        if (moveTarget != null)
        {
            if (!moveTarget.IsAlive) { RemoveEffect<TauntEffect>(); }
            else
            {
                // held by a flyer it can't hit (one that has just turned to another): it stands until the hold runs out
                if (moveTarget is Insect ti && !CanReach(this, ti)) return;
                if (WaitsFor(moveTarget)) return;

                Vector3 approachPoint = moveTarget.GetApproachPoint(transform.position);
                float dist = Vector3.Distance(transform.position, approachPoint);
                if (dist > attackRange && ChasesTarget)
                {
                    // a taunt/forced target bypasses normal selection (which already filters out
                    // unreachable terrain like highground for ground insects). it still tries to
                    // walk there, but real obstacle colliders (e.g. a highground cliff edge) stop
                    // it just like they would any other movement, instead of it climbing straight
                    // through terrain it has no business reaching. flying insects ignore obstacle
                    // collision entirely here too, same as their normal path-walking already does
                    Vector3 dir = (approachPoint - transform.position).normalized;
                    Vector3 step = dir * GetMoveSpeed() * Time.deltaTime;
                    Vector3 beforePos = transform.position;
                    transform.position += isFlying ? step : ClampStepAgainstObstacles(transform.position, step);

                    // stuck: genuinely trying to close in on a melee plant target - every early
                    // return above already ruled out being immobilized - but making no real
                    // progress, because it spotted the plant through/behind an obstacle it has no
                    // way to path around. give up on this one specific plant for a while instead
                    // of beelining into a wall forever
                    if (moveTarget is Plant stuckPlant && (transform.position - beforePos).sqrMagnitude < 0.0001f)
                    {
                        _stuckTimer += Time.deltaTime;
                        if (_stuckTimer >= StuckDropDuration)
                        {
                            _stuckIgnoredPlant = stuckPlant;
                            _stuckIgnoreTimer = StuckIgnoreCooldown;
                            RemoveEffect<TauntEffect>();
                            _stuckTimer = 0f;
                        }
                    }
                    else
                    {
                        _stuckTimer = 0f;
                    }
                }
                else
                {
                    _stuckTimer = 0f; // already in range and attacking - not stuck
                }
                return;
            }
        }

        // friendlies with no target never walk the path forward; their idle behavior is overridable
        // (minions hold, hypnotized retreat, shroomlets return to their hold point)
        if (team == Team.Friendly)
        {
            FriendlyIdle();
            return;
        }

        if (currentWaypointIndex >= waypoints.Length)
        {
            ReachObjective();
            return;
        }

        Vector3 targetPos = WaypointTarget(currentWaypointIndex);
        Vector3 direction = (targetPos - transform.position).normalized;

        // clamp the step to the remaining distance instead of always adding the full step -
        // otherwise a large step (fast flyers, high game speed) can fly straight past the
        // waypoint without ever landing within the advance threshold, so the next frame's
        // direction flips back toward it and overshoots again the other way: an oscillation
        // that's most visible at sharp path corners and reads as the insect being stuck
        float waypointStep = GetMoveSpeed() * Time.deltaTime;
        float distToWaypoint = Vector3.Distance(transform.position, targetPos);
        if (waypointStep >= distToWaypoint)
        {
            transform.position = targetPos;
            currentWaypointIndex++;
        }
        else
        {
            transform.position += direction * waypointStep;
        }
    }

    // tiles are static, so standing still can't change the answer: only moved insects check again.
    // the check is a point test against tile colliders only (tiles are on the Default layer), into
    // a reused buffer: it was an all layer overlap that made a new array for every insect every frame
    private static readonly Collider2D[] _pathTileHits = new Collider2D[16];
    private static ContactFilter2D _pathTileFilter;
    private static bool _pathTileFilterReady;
    private Vector3 _lastPathCheckPosition = new Vector3(float.NaN, float.NaN, float.NaN);

    private void DebugPathTile()
    {
        if (transform.position == _lastPathCheckPosition) return;
        _lastPathCheckPosition = transform.position;
        if (!_pathTileFilterReady)
        {
            _pathTileFilter = new ContactFilter2D { useTriggers = Physics2D.queriesHitTriggers };
            _pathTileFilter.SetLayerMask(1 << 0);
            _pathTileFilterReady = true;
        }
        bool onPath = false;
        int count = Physics2D.OverlapPoint(transform.position, _pathTileFilter, _pathTileHits);
        for (int i = 0; i < count; i++)
        {
            if (_pathTileHits[i].TryGetComponent(out Tile tile) && tile.tileType == TileType.Path) { onPath = true; break; }
        }

        if (onPath && !_debugOnPath)
        {
            if (_offPathSlownessActive)
            {
                _offPathSlownessActive = false;
                RemoveEffect<OffPathSlownessEffect>();
            }
        }
        else if (!onPath && _debugOnPath)
        {
            if (!isFlying && !isDying && !_offPathSlownessActive && team != Team.Friendly)
            {
                _offPathSlownessActive = true;
                ApplyEffect(new OffPathSlownessEffect(this));
            }
        }

        _debugOnPath = onPath;
    }

    protected override Vector3 GetIndicatorPosition()
    {
        return visual != null ? visual.position + Vector3.up * (0.25f + bodyCentreLift) : base.GetIndicatorPosition();
    }

    protected override Vector3 GetVisualCenter()
    {
        return visual != null ? visual.position + Vector3.up * bodyCentreLift : base.GetVisualCenter();
    }

    public Vector3 GetAimPoint()
    {
        // aim at the middle of the drawn body, which follows the visual's vertical displacement (e.g. levitation);
        // falls back to the AimPoint child or the root if there's no visual
        if (visual != null) return visual.position + Vector3.up * bodyCentreLift;
        return aimPoint != null ? aimPoint.position : transform.position;
    }

    // the point this far ahead of the insect along the way it walks: its own waypoint offsets, round any
    // corners, stopping at the end of the path. for things dropped right in its way, like Acorn
    // Knight's thrown shield
    public Vector3 PointAheadOnPath(float distance) => PointAheadFrom(transform.position, currentWaypointIndex, ref distance);

    // walks distance from pos along its path from waypoint first on, round the corners; distance is left with what it
    // didn't use (the path ended first)
    private Vector3 PointAheadFrom(Vector3 pos, int first, ref float distance)
    {
        if (waypoints == null) return pos;
        for (int i = Mathf.Max(0, first); i < waypoints.Length && distance > 0f; i++)
        {
            if (waypoints[i] == null) break;
            Vector3 next = WaypointTarget(i);
            next.z = pos.z;
            float segment = Vector3.Distance(pos, next);
            if (segment >= distance) { Vector3 at = pos + (next - pos).normalized * distance; distance = 0f; return at; }
            pos = next;
            distance -= segment;
        }
        return pos;
    }

    // moves pos toward stop by up to distance, taking what it used off distance; true when it ran out on the way
    private static bool StepToward(ref Vector3 pos, Vector3 stop, ref float distance)
    {
        stop.z = pos.z;
        float segment = Vector3.Distance(pos, stop);
        if (segment >= distance) { pos += (stop - pos).normalized * distance; distance = 0f; return true; }
        pos = stop;
        distance -= segment;
        return false;
    }

    // where a straight shot from `from` at this speed meets it (Tommy, 2026-12-24: the leaf arrow aims ahead instead of
    // homing): its spot that many seconds ahead (PredictPosition, round its turns and corners), worked out a few times over so the
    // flight time and the spot agree; the flight counts the shot's climb to a flyer's height, as Projectile splits its speed. delay: the shot only leaves that
    // many seconds from now (the acorn knight's shield, on its release frame)
    public Vector3 InterceptFor(Vector3 from, float speed, int passes = 4, float delay = 0f)
    {
        Vector3 at = transform.position;
        float height = Mathf.Max(0f, GetAimPoint().y - transform.position.y);
        for (int i = 0; i < passes; i++)
        {
            Vector2 ground = (Vector2)(at - from);
            float seconds = delay + Mathf.Sqrt(ground.sqrMagnitude + height * height) / Mathf.Max(0.1f, speed);
            at = PredictPosition(seconds);
        }
        return at;
    }

    // where it will stand in seconds from now if it keeps doing what it does now (Tommy, 2026-12-11: the aloe vera's
    // catapulted droplet, "careful of turns and corners"): the way Move() takes it, walking along its path round its
    // corners, chasing the plant it targets until it is in reach, or walking its way back to the path after a knock, then
    // on along the path. one that stands still now stays for as long as that lasts and walks in the time left after it (Tommy,
    // 2026-12-28: "for skills that are auto cast aiming, please consider if an insect is immobilized or attacking"): StopLeft,
    // or its bite at a plant it bites once and walks on from (Low aggressivity). it stays for good while it attacks until its
    // target is gone, or is held, paused, in the air, carried or dying. one that stops for its next shot before then is where it
    // stops (NextStop). a push still sliding it adds what's left of the slide. an insect that moves its own way (Move
    // overridden) can override this, or OwnStop
    public virtual Vector3 PredictPosition(float seconds)
    {
        Vector3 here = transform.position;
        if (seconds <= 0f || isDying || waypoints == null) return here;
        if (movementPaused || carriedBy != null) return here;
        // momentum fades at 5 a second (Move), so what's left of a push carries it about momentum / 5 further
        if (windMomentum.sqrMagnitude > 0.001f && !attackMovementPaused) return here + (Vector3)(windMomentum / 5f);
        if (affectedByGravity && !isOnGround) return here;
        seconds = Mathf.Min(seconds - StopLeft(), NextStop);
        if (seconds <= 0f) return here;

        float distance = GetMoveSpeed() * seconds;
        if (_returningToPath)
        {
            // the walk back (as Move: the stop it's heading for, the rest of its route), then the path from where it resumes
            Vector3 pos = here;
            if (StepToward(ref pos, _preDisplacePosition, ref distance)) return pos;
            if (_returnRoute != null)
                for (int i = _returnStep + 1; i < _returnRoute.Count; i++)
                    if (StepToward(ref pos, _returnRoute[i], ref distance)) return pos;
            int resume = _returnRoute != null ? _resumeWaypoint : currentWaypointIndex;
            return PointAheadFrom(pos, resume, ref distance);
        }

        IAttackable moveTarget = target;
        if (moveTarget != null && moveTarget.IsAlive)
        {
            if (moveTarget is Insect ti && !CanReach(this, ti)) return here;
            if (!ChasesTarget) return here;
            Vector3 approach = moveTarget.GetApproachPoint(here);
            approach.z = here.z;
            float gap = Vector3.Distance(here, approach) - attackRange;
            if (gap > 0f) return here + (approach - here).normalized * Mathf.Min(distance, gap);
            // in reach: only one that bites a plant once (UpdateAttack) walks on, after the bite it is taking now
            if (aggressivity != Aggressivity.Low || moveTarget is not Plant || attackSpeed <= 0f || Taunter() != null) return here;
            distance -= GetMoveSpeed() * Mathf.Max(0f, 1f / attackSpeed - attackTimer);
            if (distance <= 0f) return here;
        }
        if (team == Team.Friendly) return here;
        return PointAheadFrom(here, currentWaypointIndex, ref distance);
    }

    // how many more seconds it can't walk: what is left of a stun, a freeze, a web or a bubble on it, or of a stop of its own,
    // whichever is longer
    private float StopLeft()
    {
        float left = OwnStop;
        foreach (StatusEffect effect in activeEffects)
            if (effect is HardCrowdControl || effect is BubblePrisonEffect) left = Mathf.Max(left, effect.duration);
        return left;
    }

    // how many more seconds it stands for something of its own, a shot it charges, a brood or a cast. each insect that stops for one
    // answers for itself; one that can't tell stands for good
    protected virtual float OwnStop => attackMovementPaused ? Mathf.Infinity : 0f;

    // how many seconds it walks until it stops to attack again, for one that shoots and walks on: when its next shot is ready, if a
    // plant is in its range now
    protected virtual float NextStop => Mathf.Infinity;

    public Transform GetCurrentWaypoint()
    {
        if (currentWaypointIndex >= waypoints.Length)
        return null;

        return waypoints[currentWaypointIndex];
    }

    private void UpdateAttack()
    {
        if (_plantAttackCooldown > 0)
        {
            _plantAttackCooldown -= Time.deltaTime;
            // cooldown just finished - clear the cached target so Low aggressivity rerolls
            // instead of beelining back to whatever it last attacked
            if (_plantAttackCooldown <= 0f)
                _cachedWeightedTarget = null;
        }

        // target is a computed property (re-derives from the current taunt/aggressivity/etc every
        // single access, by design - see Attack()'s own comment on why), so it can legitimately
        // return something different on back-to-back reads. cache it once here instead of reading
        // it repeatedly through this method, otherwise a target that stops qualifying (taunt
        // expiring, etc) between two of those re-evaluations can slip a null/dead reference past
        // the checks below and crash on the next line that reads it
        IAttackable currentTarget = target;
        if (currentTarget == null) return;
        if (!currentTarget.IsAlive) { RemoveEffect<TauntEffect>(); return; }
        if (currentTarget is Insect ti && !CanReach(this, ti)) return;   // cannot hit a flyer it can't reach
        // a taunt/forced target can put a plant on unreachable terrain (e.g. highground) within
        // attackRange by sheer distance even though the insect can't actually stand there; block
        // the attack itself as a last line of defense on top of the movement-side obstacle blocking
        if (currentTarget is Plant tp && !CanReachPlant(tp)) return;
        if (WaitsFor(currentTarget)) return;
        if (HasEffect<HardCrowdControl>()) return;
        if (attackSpeed <= 0) return;

        float dist = Vector3.Distance(transform.position, currentTarget.GetApproachPoint(transform.position));
        if (dist > attackRange) return;

        attackTimer += Time.deltaTime;
        if (attackTimer >= 1f / attackSpeed)
        {
            attackTimer = 0f;
            Attack();
            _attackPoseTimer = attackPoseTime;
            if (aggressivity == Aggressivity.Low && currentTarget is Plant)
                _plantAttackCooldown = PlantBiteCooldown;
        }
    }

    public virtual void Attack()
    {
        if (target == null) return;
        target.ReceiveAttack(attackDamage, this);
    }

    // per-species targeting preference: multiplies a candidate plant's tauntValue before the
    // weighted roll below. 1 (no preference) for every species today: the Wasp used it for sun
    // generators until it got PrefersPlant (2026-11-25)
    protected virtual float GetTauntAffinity(Plant plant) => 1f;

    // plants a species insists on (Tommy, 2026-11-25: the Wasp and sun generators). while any of them
    // is in range and reachable only they enter the lottery below; with none, every plant does as usual
    protected virtual bool HasPlantPreference => false;
    protected virtual bool PrefersPlant(Plant plant) => false;
    private float _nextPreferenceCheck;
    private const float PreferenceCheckInterval = 0.5f;

    private readonly List<(Plant plant, float tickets, bool preferred)> _tauntCandidates = new List<(Plant plant, float tickets, bool preferred)>();

    // every reachable plant in range and in sight enters a weighted lottery: its ticket count is
    // tauntValue * GetTauntAffinity, so per plant tauntValue and species
    // preference both shift the odds - replaces the old pure-nearest selection. a plant the
    // species insists on (PrefersPlant) beats all the others outright
    private IAttackable FindTauntWeightedPlantInRange()
    {
        _tauntCandidates.Clear();
        float totalTickets = 0f;
        float preferredTickets = 0f;

        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            if (!CanReachPlant(plant)) continue;
            if (plant == _stuckIgnoredPlant && _stuckIgnoreTimer > 0f) continue;
            // how far it looks (Visibility), not how far it is. ruled out first from a distance the
            // approach point can't beat, which skips the physics query for every plant far away
            if (plant.SeenDistance(plant.ApproachDistanceAtLeast(transform.position)) > targetingRange) continue;
            float dist = plant.SeenDistance(Vector3.Distance(transform.position, plant.GetApproachPoint(transform.position)));
            if (dist > targetingRange) continue;

            float tickets = plant.tauntValue * GetTauntAffinity(plant);
            if (tickets <= 0f || !SeesTarget(plant)) continue;

            bool preferred = HasPlantPreference && PrefersPlant(plant);
            _tauntCandidates.Add((plant, tickets, preferred));
            totalTickets += tickets;
            if (preferred) preferredTickets += tickets;
        }

        if (_tauntCandidates.Count == 0 || totalTickets <= 0f) return null;

        // only the plants it insists on are drawn from while any is here
        bool onlyPreferred = preferredTickets > 0f;
        float roll = Random.Range(0f, onlyPreferred ? preferredTickets : totalTickets);
        Plant last = null;
        foreach ((Plant plant, float tickets, bool preferred) in _tauntCandidates)
        {
            if (onlyPreferred && !preferred) continue;
            last = plant;
            roll -= tickets;
            if (roll <= 0f) return plant;
        }
        return last; // floating point fallback
    }

    // a lobber's shot comes down on its target from above, so it reaches any plant, on highground and on water, and a taunt
    // from a highground plant lands on it (Tommy, 2026-12-08: the bombardier beetle is a lobber; "lobber should be able to
    // reach anyone")
    protected virtual bool IsLobber => false;

    // retained aggro passive: forces this insect to keep attacking the given plant (if its data
    // has retainsAggro and it is above the health threshold) instead of retargeting elsewhere later
    private void TryApplyIronbarkAggro(IAttackable candidate)
    {
        if (candidate is not Plant plant || !plant.IsAlive || plant.data == null) return;
        if (!plant.data.retainsAggro) return;
        if (plant.health <= plant.maxHealth * IronbarkAggroEffect.HealthThreshold) return;
        // already retained by this plant: `target` is read many times a frame, and every read put a
        // new, identical effect on in place of the old one (firing the applied event each time)
        IronbarkAggroEffect retained = GetEffect<IronbarkAggroEffect>();
        if (retained != null && ReferenceEquals(retained.taunter, plant)) return;
        ApplyEffect(new IronbarkAggroEffect(this, plant, plant));
    }

    // same terrain rules FindNearestPlantInRange uses, shared so a taunted target (which
    // bypasses normal target selection) can't pull an insect onto terrain it can't reach
    protected bool CanReachPlant(Plant plant)
    {
        // the Leaf Assassin is nobody's target at home, and out on the path only of what has noticed him (Tommy, 2026-12-29)
        if (!plant.CanBeTargetedBy(this)) return false;
        // the ground it stands on now, which is his tile's only while he is home
        Tile ground = plant.StandsOn;
        if (ground == null || IsLobber) return true;
        if (isOnGround && ground.isHighground) return false;
        // a melee insect would walk onto the water to hit a plant there and drown; a flyer and a shooter reach it from where
        // they are (Tommy, 2026-12-08)
        if (!isFlying && this is not IShooterInsect && ground.tileType == TileType.Water) return false;
        return true;
    }

    // ---------- line of sight (Tommy, 2026-12-27) ----------
    // "insects should also take into account cliffs and obstacles when targetting an entity, just like plants do": an insect
    // goes only for what it has a clear straight line to, middle to middle, blocked the way a plant's is (LineOfSight: cliffs
    // and the obstacles standing on low ground hide what is behind them from an insect down there, a LowCollider one aside).
    // with one of the two in the air it is the plants' look at a flyer, from the one on the ground: only the low part of the
    // line can be blocked. between two up there nothing is. a taunt pulls it only while it sees the taunter (Taunter). a lobber
    // sees past everything, as a lobber plant does, and the jumping spider leaps over it. two obstacles that touch are a barrier, no
    // insect looks through between them, a plant still does where there is a gap (Tommy, 2027-01-01, LightMask.PaintBarriers)
    protected virtual bool NeedsLineOfSight => !IsLobber;

    // flying, or carried by one that does
    private bool InTheAir => isFlying || carriedBy != null;

    // `target` is read many times a frame: it looks at the same one once a frame
    private IAttackable _lookedAt;
    private int _lookedFrame = -1;
    private bool _sawIt;

    // whether it sees something it could go for: a plant, a buckler, a friendly insect, or an enemy once it is friendly itself
    protected bool SeesTarget(IAttackable other)
    {
        if (!NeedsLineOfSight) return true;
        if (_lookedFrame == Time.frameCount && ReferenceEquals(_lookedAt, other)) return _sawIt;
        _lookedFrame = Time.frameCount;
        _lookedAt = other;
        return _sawIt = ClearLineTo(other);
    }

    // whether it still sees the one it goes for already: for a plant the line to its near edge does as well, so a line that
    // grazes a corner on the way doesn't turn the insect round and back
    private bool StillSees(IAttackable other) =>
        SeesTarget(other) || (!InTheAir && other is Plant plant && ClearOnFoot(plant.GetApproachPoint(transform.position)));

    private bool ClearLineTo(IAttackable other)
    {
        Vector2 there = other.Position;
        Insect above = other is Insect { InTheAir: true } up ? up : null;
        if (InTheAir)
            return above != null || LineOfSight.SeesFlyer(there, this, other is Plant plant ? plant.OnHighground : LineOfSight.HighAt(there), true);
        Vector2 here = transform.position;
        return above != null ? LineOfSight.SeesFlyer(here, above, LineOfSight.HighAt(here), true) : ClearOnFoot(there);
    }

    // both on the ground. on high ground (a flyer knocked down up there, no road leads over it) it would see down past the
    // cliff's edge, but it can't walk down there, so for one that has to walk the line back must be clear too
    private bool ClearOnFoot(Vector2 there)
    {
        Vector2 here = transform.position;
        bool high = LineOfSight.HighAt(here);
        if (!LineOfSight.Sees(here, there, high, true)) return false;
        return !high || this is IShooterInsect || LineOfSight.Sees(there, here, LineOfSight.HighAt(there), true);
    }

    // who a taunt on it makes it go for now, null for nobody: the first taunt it follows. while it follows none of those on it
    // (their taunters gone or hidden) it does what it would do untaunted, and turns to the taunter once it sees it
    protected IAttackable Taunter()
    {
        foreach (StatusEffect effect in activeEffects)
            if (effect is TauntEffect taunt && Follows(taunt)) return Iris.InPlaceOf(taunt.taunter);
        return null;
    }

    // whether a taunt on it moves it now: its taunter is still there and in its sight. the friendly that holds it (EngagedEffect)
    // has looked for itself. a taunt it doesn't follow gives way to another (TauntEffect, AcornKnightShield)
    public bool Follows(TauntEffect taunt) =>
        (taunt.taunter as UnityEngine.Object) != null && (taunt is EngagedEffect || StillSees(Iris.InPlaceOf(taunt.taunter)));

    // moves this insect between the enemy pool (allInsects) and the friendly pool. friendlies
    // are out of allInsects so every plant/AoE that iterates it ignores them (no friendly fire)
    // friendly units (minions, hypnotized) show a green health bar; enemies stay red
    protected override Color HealthBarColor => team == Team.Friendly ? Color.green : EnemyHealthBarColor;
    protected override bool IsHealthBarAlly => team == Team.Friendly;

    public void SetTeam(Team newTeam)
    {
        if (team == newTeam) return;
        team = newTeam;
        if (newTeam == Team.Friendly)
        {
            allInsects.Remove(this);
            if (!friendlyInsects.Contains(this)) friendlyInsects.Add(this);
        }
        else
        {
            friendlyInsects.Remove(this);
            if (!allInsects.Contains(this)) allInsects.Add(this);
        }
        RefreshHealthBarColor();   // green when friendly, red when enemy
    }

    // the hypnotize transition (PvZ hypno style), triggered by HypnotizedEffect.OnApply. it counts
    // as a kill (sun/exp/death events) but keeps the body alive as a full-health friendly that
    // retreats. to hypnotize an insect, apply a HypnotizedEffect (or a subclass) , don't call this
    // directly. harmless / no-op on an already friendly insect. keepsState (the Poison Shroom's Mind Control, 2026-12-25): it
    // turns as it is, with the health and the effects it has, not healed and cleansed; fullHealth heals it all the same (his
    // Plant Growth choice Mind Over Matter)
    public void ApplyHypnosis(Entity source, bool keepsState = false, bool fullHealth = false)
    {
        if (team == Team.Friendly) return;
        // what it carries was an enemy's, not turned with it
        if (this is ICarrierInsect carrier) carrier.DropCarriedInsect();
        if (source is Plant p) RegisterAttacker(p);
        GrantKillParticipation(source);
        RaiseEntityDied(new EntityEventData { target = this, source = source, position = transform.position });
        MulchManager.instance?.NotifyInsectDied(this, source);
        GameManager.instance?.AddSun(SunReward(source));
        if (SaveManager.instance != null) SaveManager.instance.saveData.currency += CurrencyReward(source);

        RemoveEffect<TauntEffect>();   // drop any taunt/engagement it had as an enemy
        if (keepsState) RemoveEffect<ConfusedEffect>();   // it walks back on its own now
        else RemoveAllDebuffs();
        SetTeam(Team.Friendly);
        movingBackward = true;
        if (!keepsState || fullHealth) health = maxHealth;            // turned insects come back at full health
        UpdateHealthBar();
    }

    protected Insect _engagedEnemy;   // the enemy a friendly is locked onto (target stickiness)

    // a unit can hit another unless it is grounded while the target flies. so: ground hits ground,
    // flying hits anyone, ground cannot hit flying, but for the flyer that is attacking it (Tommy, 2026-12-28: "mind controlled
    // flying insects should be targettable by the insect they are currently attacking")
    protected static bool CanReach(Insect attacker, Insect target) =>
        attacker.isFlying || !target.isFlying || attacker.attackRange >= 1f || ReferenceEquals(target._engagedEnemy, attacker);

    // nearest enemy insect within engage range (used by friendlies). enemies live in allInsects
    protected IAttackable FindNearestEnemyInRange()
    {
        // one check made per insect, not a new one on every read of `target`
        _inEngageRange ??= e => Vector3.Distance(transform.position, e.transform.position) <= EngageRange;
        return StickyEnemy(_inEngageRange);
    }

    private System.Func<Insect, bool> _inEngageRange;

    // keeps the friendly locked onto one enemy until it dies or leaves the valid set, then picks the
    // nearest new one. this stops enemies that merely pass by from being briefly targeted/taunted.
    // only enemies this unit can actually hit are considered (a ground friendly ignores flyers), and only ones it sees
    protected Insect StickyEnemy(System.Func<Insect, bool> isValid)
    {
        if (_engagedEnemy != null && _engagedEnemy.IsAlive && _engagedEnemy.team != team &&
            CanReach(this, _engagedEnemy) && isValid(_engagedEnemy) && StillSees(_engagedEnemy))
            return _engagedEnemy;

        Insect nearest = null;
        float nearestDist = Mathf.Infinity;
        foreach (Insect enemy in allInsects)
        {
            if (enemy == null || !enemy.IsAlive || !CanReach(this, enemy) || !isValid(enemy)) continue;
            float d = Vector3.Distance(transform.position, enemy.transform.position);
            if (d < nearestDist && SeesTarget(enemy)) { nearestDist = d; nearest = enemy; }
        }
        _engagedEnemy = nearest;
        return nearest;
    }

    // how many enemies one friendly holds at once, the one it fights among them (Tommy, 2026-12-27: "one friendly insect that is
    // attacking for the garden can hold up to 3 adversaries instead of only 1"). a summon holds just the one (Minion)
    protected virtual int MaxHeld => 3;

    // a friendly locks the enemy it fights into combat (stops it advancing and makes it fight back), and with it the nearest
    // others in its engage range, up to MaxHeld: any more of them walk on. it still attacks one at a time. many friendlies can
    // gang the same enemy, but only one of them "holds" the engagement
    private void RefreshEngagement()
    {
        if (team != Team.Friendly) return;
        Insect enemy = target as Insect;
        if (enemy == null || !enemy.IsAlive) return;
        if (Vector3.Distance(transform.position, enemy.transform.position) > EngageRange) return;

        int held = Hold(enemy) ? 1 : 0;
        if (MaxHeld <= 1) return;
        // the others it has already stay held
        foreach (Insect other in allInsects)
        {
            if (held >= MaxHeld) return;
            if (other != enemy && CanHoldToo(other) && Holds(other) && Hold(other)) held++;
        }
        // then the nearest ones nobody has
        while (held < MaxHeld)
        {
            Insect nearest = null;
            float nearestDist = Mathf.Infinity;
            foreach (Insect other in allInsects)
            {
                if (other == enemy || !CanHoldToo(other) || Holds(other)) continue;
                float d = Vector3.Distance(transform.position, other.transform.position);
                if (d < nearestDist) { nearestDist = d; nearest = other; }
            }
            if (nearest == null || !Hold(nearest)) return;
            held++;
        }
    }

    private bool Holds(Insect enemy) => ReferenceEquals(enemy.GetEffect<EngagedEffect>()?.taunter, this);

    // puts its hold on an enemy or keeps it up; false when another living friendly has it already (it still attacks that one
    // if it is its target) or the hold didn't take
    private bool Hold(Insect enemy) => enemy.GetHeld(this, this);

    // a plant that fights the way a summon does, the Leaf Assassin (Tommy, 2026-12-29: "it occupies an insect and engages in melee
    // combat"), holds this insect, told every frame. not one that can't go for him, or gave up on him because it couldn't get to him
    public bool GetHeldBy(Plant fighter) =>
        !(fighter == _stuckIgnoredPlant && _stuckIgnoreTimer > 0f) && CanReachPlant(fighter) && GetHeld(fighter, fighter);

    // the plant it fights is gone for a moment (Plant.Away): it stands and doesn't attack until it is back (Tommy, 2026-12-29)
    protected static bool WaitsFor(object fought) => fought is Plant { Away: true };

    private bool GetHeld(IAttackable holder, Entity source)
    {
        EngagedEffect existing = GetEffect<EngagedEffect>();
        if (existing != null && existing.taunter != null && existing.taunter.IsAlive)
        {
            if (!ReferenceEquals(existing.taunter, holder)) return false;
            existing.duration = EngageHold; // refresh the holder's
            return true;
        }
        EngagedEffect hold = new EngagedEffect(this, EngageHold, 1, source, holder);
        ApplyEffect(hold);
        return activeEffects.Contains(hold);
    }

    // an enemy it can hold besides the one it fights: in its engage range and sight, one it could hit, above the ground, on its
    // own legs, and no one else's (a taunting plant's or buckler's, another friendly's). and one that can hit it: those that
    // can't walk past a flyer (Tommy, 2026-12-28: "they should not take aggro of insects that can't attack them (aka excluding
    // ranged insects)"). a ranged one it holds stands and shoots it (GetTauntTarget)
    private bool CanHoldToo(Insect other)
    {
        if (other == null || !other.IsAlive || other.isBurrowed || other.carriedBy != null) return false;
        if (!CanReach(this, other) || Vector3.Distance(transform.position, other.transform.position) > EngageRange) return false;
        if (other is not IShooterInsect && !CanReach(other, this)) return false;
        IAttackable holder = other.Taunter();
        return (holder == null || !holder.IsAlive || ReferenceEquals(holder, this)) && SeesTarget(other);
    }

    // set by FungalHypnosisEffect when the Ghost Fungus is path3 maxed
    public bool reversesAtSpawn;
    // true after reversesAtSpawn fires: the insect walks forward along the path again as a friendly
    public bool advancingAsFriendly;

    // what a friendly does when it has no target. default: retreat if hypnotized, else hold still
    protected virtual void FriendlyIdle()
    {
        if (movingBackward) MoveBackward();
        else if (advancingAsFriendly) MoveForwardAsFriendly();
    }

    // pulled backward while trapped in a Bubble Prison with Waterlily's backtrack skill tree
    // node unlocked - same waypoint walk-back idea as a hypnotized friendly's retreat, but
    // clamped at waypoint 0 instead of continuing on to the spawn point and despawning, since
    // this insect is still hostile and just temporarily crowd-controlled. safe to call every
    // tick: HardCrowdControl already blocks the insect's normal Move() while this is active, so
    // there's no competing movement to fight over
    public void PullBackTowardPreviousWaypoint(float speed)
    {
        if (waypoints == null || waypoints.Length == 0) return;

        Vector3 targetPos;
        if (currentWaypointIndex > 0)
        {
            Transform wp = waypoints[currentWaypointIndex - 1];
            if (wp == null) return;
            targetPos = WaypointTarget(currentWaypointIndex - 1);
        }
        else
        {
            targetPos = _spawnPosition;   // no earlier waypoint left: head for the spawn point
        }

        // never past it, so it doesn't jump back and forth over the spawn point once it is there
        transform.position = Vector3.MoveTowards(transform.position, targetPos, speed * Time.deltaTime);

        if (currentWaypointIndex > 0 && Vector3.Distance(transform.position, targetPos) < 0.1f)
            currentWaypointIndex--;
    }

    // friendlies that retreat walk back toward the previous waypoint, looking for a fight. once
    // they pass waypoint 0 they head for the spawn point they came from, and destroy themselves on arrival. one under Mind
    // Control too (Tommy, 2026-12-27: "mind controlled insects should travel until the spawn point of insects, and when they
    // do, they destroy themselves"; it stopped where its path comes onto the map until then)
    private void MoveBackward()
    {
        if (waypoints == null || waypoints.Length == 0) return;

        // a waypoint that is gone (a fallen tunnel's) is passed over, so nothing keeps it from getting there
        while (currentWaypointIndex > 0 && waypoints[currentWaypointIndex - 1] == null) currentWaypointIndex--;
        // before the first waypoint: head back to the spawn
        Vector3 targetPos = currentWaypointIndex > 0 ? WaypointTarget(currentWaypointIndex - 1) : _spawnPosition;

        // never past it, so a fast one doesn't step back and forth over it
        transform.position = Vector3.MoveTowards(transform.position, targetPos, GetMoveSpeed() * Time.deltaTime);

        if (Vector3.Distance(transform.position, targetPos) < 0.1f)
        {
            if (currentWaypointIndex > 0)
            {
                currentWaypointIndex--;
            }
            else if (reversesAtSpawn)
            {
                movingBackward    = false;
                advancingAsFriendly = true;
                currentWaypointIndex = 0;
            }
            else
            {
                QuietDeath();
            }
        }
    }

    // the enemy insect a turned shooter shoots: one it can reach within its attack range, kept until it dies or leaves it (the
    // Wood Ant and the Bombardier Beetle, which have no `target` of their own; the others bite what `target` gives them)
    protected Insect FoeInAttackRange()
    {
        _inShootingRange ??= e => !e.isBurrowed && e.carriedBy == null && Vector3.Distance(transform.position, e.transform.position) <= attackRange;
        return StickyEnemy(_inShootingRange);
    }

    private System.Func<Insect, bool> _inShootingRange;

    // walks forward along the path as a friendly (after reversing at spawn). despawns on reaching the end
    private void MoveForwardAsFriendly()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        if (currentWaypointIndex >= waypoints.Length) { QuietDeath(); return; }

        Transform wp = waypoints[currentWaypointIndex];
        if (wp == null) return;
        Vector3 targetPos = WaypointTarget(currentWaypointIndex);
        Vector3 dir = (targetPos - transform.position).normalized;
        transform.position += dir * GetMoveSpeed() * Time.deltaTime;

        if (Vector3.Distance(transform.position, targetPos) < 0.1f)
            currentWaypointIndex++;
    }

    protected virtual void ReachObjective()
    {
        DamagePlayerBase((int)baseAttackDamage);
        Destroy(gameObject);
    }

    // exposes gameManager (private, cached in Start) to subclasses that need to damage the
    // player's base outside of ReachObjective itself (e.g. Duskdarter's carried passenger).
    // every leak routes through here, so FertilizerManager.LeakDamageMultiplier covers both, and
    // the mulch manager hears about every leak (a wave's last insect leaking still drops its
    // guaranteed mulch)
    protected void DamagePlayerBase(int amount)
    {
        FertilizerManager.instance?.NotifyInsectLeaked(this);
        MulchManager.instance?.NotifyInsectLeaked(this);
        gameManager.Damage(Mathf.RoundToInt(amount * Mathf.Max(0f, FertilizerManager.LeakDamageMultiplier)));
    }

    protected virtual float GetMoveSpeed() => movementSpeed;
    // how fast it's currently travelling (flight speed for flyers in the air), for Fastest and Slowest targeting
    public float CurrentMoveSpeed => GetMoveSpeed();

    public virtual Vector3 GetVelocity()
    {
        if (currentWaypointIndex >= waypoints.Length)
        return Vector3.zero;

        Vector3 targetPos = WaypointTarget(currentWaypointIndex);
        Vector3 direction = (targetPos - transform.position).normalized;
        return direction * movementSpeed;
    }

    protected bool isDying = false;
    // killed and fading out (Kill): its body may still be flying from the hit that killed it
    public bool IsDying => isDying;

    // the knock that comes with a killing hit still plays (Tommy, 2026-12-11: "for visual satisfaction"): a knock up
    // still launches the body (gravity runs on while dying), a knock back still slides it (here, as Move() would, stopped
    // by obstacles unless it flies or is higher than they are), a home run still carries it toward its tile. it moves only while it fades: the
    // fade keeps its own 0.4 s, it doesn't wait for the knock to finish (Tommy)
    private void CorpseDrift()
    {
        if (windVelocity.sqrMagnitude > 0.001f)
        {
            windMomentum += windVelocity;
            windVelocity = Vector2.zero;
        }
        if (windMomentum.sqrMagnitude <= 0.001f)
        {
            windMomentum = Vector2.zero;
            return;
        }
        Vector3 step = (Vector3)windMomentum * Time.deltaTime;
        if (isFlying || OverObstacles || !Physics2D.OverlapCircle(transform.position + step, 0.3f, ObstacleLayer))
            transform.position += step;
        else
            windMomentum = Vector2.zero;
        windMomentum = Vector2.Lerp(windMomentum, Vector2.zero, 5f * Time.deltaTime);
    }

    // the wave this insect spawned in, and whether MulchManager still counts it there (for the
    // mulch guaranteed when a wave's last insect dies or leaks)
    [System.NonSerialized] public int mulchWave;
    [System.NonSerialized] public bool mulchCounted;

    // what a kill pays in this level (LevelConfig.killRewardMultiplier). the drops are small whole numbers, so the part of a whole
    // that is left over waits for the next kill instead of being rounded up or away each time
    private static float _sunLeftOver, _currencyLeftOver;

    private static int PaidInLevel(int reward, ref float leftOver)
    {
        float multiplier = ProceduralLevel.CurrentConfig?.killRewardMultiplier ?? 1f;
        if (Mathf.Approximately(multiplier, 1f)) return reward;
        float whole = reward * multiplier + leftOver;
        int paid = Mathf.FloorToInt(whole + 0.001f);
        leftOver = whole - paid;
        return paid;
    }

    // sun a kill gives, in this level (the Sunflower's Sun Mark pays its bonus through it too)
    public static int SunInLevel(int sun) => PaidInLevel(sun, ref _sunLeftOver);

    private int SunReward(Entity source)
    {
        float yieldAdder = source != null ? source.sunYieldAdder : 0f;
        float yieldMult  = source != null ? source.sunYieldMultiplier : 0f;
        return SunInLevel(Mathf.CeilToInt(sunDrop + sunDropAdder + yieldAdder + sunDrop * sunDropMultiplier + sunDrop * yieldMult));
    }

    private int CurrencyReward(Entity source)
    {
        float yieldAdder = source != null ? source.currencyYieldAdder : 0f;
        float yieldMult  = source != null ? source.currencyYieldMultiplier : 0f;
        return PaidInLevel(Mathf.CeilToInt(currencyDrop + currencyDropAdder + yieldAdder + currencyDrop * currencyDropMultiplier + currencyDrop * yieldMult), ref _currencyLeftOver);
    }

    public override void Kill(Entity source)
    {
        if (isDying) return;
        if (this is ICarrierInsect carrier) carrier.DropCarriedInsect();
        if (team == Team.Friendly) { QuietDeath(); return; }   // already counted as killed when turned
        isDying = true;
        foreach (StatusEffect e in activeEffects) e.OnTargetDied();
        RaiseEntityDied(new EntityEventData { target = this, source = source, position = transform.position });
        MulchManager.instance?.NotifyInsectDied(this, source);
        if (PlantUpgradeUI.instance?.GetSelectedInsect() == this) PlantUpgradeUI.instance.HidePanel();
        GrantKillParticipation(source);
        gameManager.AddSun(SunReward(source));
        if (SaveManager.instance != null) SaveManager.instance.saveData.currency += CurrencyReward(source);
        allInsects.Remove(this);
        friendlyInsects.Remove(this);
        StartCoroutine(DeathFade());
    }

    public override void Kill()
    {
        if (isDying) return;
        if (this is ICarrierInsect carrier) carrier.DropCarriedInsect();
        if (team == Team.Friendly) { QuietDeath(); return; }   // already counted as killed when turned
        isDying = true;
        foreach (StatusEffect e in activeEffects) e.OnTargetDied();
        RaiseEntityDied(new EntityEventData { target = this, position = transform.position });
        MulchManager.instance?.NotifyInsectDied(this, null);
        if (PlantUpgradeUI.instance?.GetSelectedInsect() == this) PlantUpgradeUI.instance.HidePanel();
        GrantKillParticipation(null);
        gameManager.AddSun(SunReward(null));
        if (SaveManager.instance != null) SaveManager.instance.saveData.currency += CurrencyReward(null);
        allInsects.Remove(this);
        friendlyInsects.Remove(this);
        StartCoroutine(DeathFade());
    }

    // a friendly (minion or hypnotized) dies without any reward, event, or sun (it was already
    // counted as killed when summoned/turned). just fades out and leaves the rosters
    private void QuietDeath()
    {
        isDying = true;
        foreach (StatusEffect e in activeEffects) e.OnTargetDied();
        ClearEngagementsByMe();   // its former victims must stop targeting this now-gone friendly
        if (PlantUpgradeUI.instance?.GetSelectedInsect() == this) PlantUpgradeUI.instance.HidePanel();
        allInsects.Remove(this);
        friendlyInsects.Remove(this);
        StartCoroutine(DeathFade());
    }

    // drops the EngagedEffects this insect created, so its victims release once it is gone
    public void ClearEngagementsByMe()
    {
        foreach (Insect e in allInsects)
        {
            EngagedEffect eng = e != null ? e.GetEffect<EngagedEffect>() : null;
            if (eng != null && ReferenceEquals(eng.taunter, this))
                e.RemoveEffect<EngagedEffect>();
        }
    }

    private IEnumerator DeathFade()
    {
        // the health bar is deliberately left active here (no more premature SetActive(false))
        // so GetComponentsInChildren below picks up its sprites too - body and health bar fade
        // out together, in sync, instead of the bar vanishing a frame ahead of everything else
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
        Color[] startColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            startColors[i] = renderers[i].color;

        float duration = 0.4f;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                Color c = startColors[i];
                c.a = alpha;
                renderers[i].color = c;
            }
            yield return null;
        }

        Destroy(gameObject);
    }


    // KILL PARTICIPATION

    // every plant that takes part in this insect's kill: each one that hit it or put a debuff on it, and the
    // plants supporting them at that moment. its death shares the exp among them, Compost Tea heals a plant on
    // it, and the Stats window counts the kill and the assists from it (GrantKillParticipation)
    public HashSet<Plant> attackerSet = new HashSet<Plant>();

    public void RegisterAttacker(Plant source)
    {
        if (source == null) return;
        attackerSet.Add(source); // if source already exists, the hashset automatically ignores it

        // a plant currently buffing/shielding the attacker, or one that healed it or cut its skill
        // cooldown within the last few seconds (Plant.SupportAssistWindow), is credited as an assist
        // too - see Plant.AddAssistersTo. unlike the attacker itself, this credit is conditional:
        // it only fires while the buff is still up / the window hasn't closed
        source.AddAssistersTo(attackerSet);
    }

    // the insect died or was turned: every plant on its kill participation list shares its exp, and the Stats window
    // gives the kill to the plant that landed it (killer) and an assist to every other one on the list (Tommy,
    // 2026-11-30: the Stats window's kill participation is this list, support included)
    private void GrantKillParticipation(Entity killer)
    {
        PlantStats.InsectKilled(attackerSet, killer as Plant);
        int attackerCount = attackerSet.Count;
        if (attackerCount == 0) return;

        // calculating the share per plant with a minimum of 10% obtained
        float share = Mathf.Max(0.10f, 1f / attackerCount);
        // round instead of truncate, and floor at 1 (not 0) whenever this insect actually carries
        // exp - otherwise a low-expDrop insect split across many attackers (10% floor) rounds
        // straight down to 0 and the kill/assist grants nothing at all
        int expReward = expDrop > 0 ? Mathf.Max(1, Mathf.RoundToInt(expDrop * share)) : 0;

        foreach (Plant plant in attackerSet)
        {
            plant.GainExp(PaidInLevel(expReward, ref plant.killExpLeftOver));
        }
    }




    void OnMouseDown()
    {
        if (SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsTargeting) return;
        PlantUpgradeUI.instance?.ShowPanel(this);
    }

    // IAttackable
    public bool ReceiveAttack(float damage, Insect attacker)
    {
        float missChance = Mathf.Clamp01(evasion - attacker.accuracy);
        if (UnityEngine.Random.value < missChance)
        {
            StatusIndicator.Spawn(GetIndicatorPosition(), "Miss", new Color(0.55f, 0.6f, 0.75f));
            return false;
        }
        Entity src = attacker.DamageCredit;
        DamageTag[] tags = attacker.Turned ? TurnedMeleeHitTags : attacker.team == Team.Friendly ? MinionMeleeHitTags : MeleeHitTags;
        Damage(damage, attacker.attackDamageType, attacker.attackElementalType, src, false, tags, striker: attacker.AsMinion);
        // Damage's lifesteal is for 'src': a plant's summon still heals itself off its own bite. a turned insect's is its own
        // already (striker)
        if (src != attacker && !attacker.Turned && attacker.lifesteal > 0f && attacker.IsAlive)
            attacker.Heal(damage * attacker.lifesteal);
        if (attacker.attackSlowPercent > 0f && IsAlive)
            ApplyEffect(new AttackSpeedSlowEffect(this, attacker.attackSlowDuration, 1, src, attacker.attackSlowPercent));
        MindControlledEffect.Hit(attacker, this);
        return true;
    }
    public bool IsAlive => health > 0 && !isDying;
    public Vector3 Position => transform.position;
    public Vector3 GetApproachPoint(Vector3 _) => transform.position;

    // DESCRIPTIONS
    protected void LoadData()
    {
        if (data == null) return;
        baseMaxHealth          = data.baseMaxHealth;
        baseAttackDamage       = data.baseAttackDamage;
        baseMagicPower        = data.baseMagicPower;
        baseAttackSpeed        = data.baseAttackSpeed;
        baseAttackRange        = data.baseAttackRange;
        baseMovementSpeed      = data.baseMovementSpeed;
        targetingRange         = data.baseTargetingRange;
        baseLifesteal          = data.baseLifesteal;
        basePhysicalDamage     = data.basePhysicalDamage;
        baseMagicDamage        = data.baseMagicDamage;
        baseArmorPenFlat       = data.baseArmorPenFlat;
        baseArmorPenPercent    = data.baseArmorPenPercent;
        baseMagicPenFlat       = data.baseMagicPenFlat;
        baseMagicPenPercent    = data.baseMagicPenPercent;
        baseTenacity           = data.baseTenacity;
        baseArmor      = data.baseArmor;
        baseMagicArmor = data.baseMagicArmor;
        baseFireResistance     = data.baseFireResistance;
        baseWaterResistance    = data.baseWaterResistance;
        baseGrassResistance   = data.baseGrassResistance;
        baseWindResistance     = data.baseWindResistance;
        basePoisonResistance   = data.basePoisonResistance;
        baseIceResistance      = data.baseIceResistance;
        baseDotResistance      = data.baseDotResistance;
        sunDrop                = data.sunDrop;
        sunDropAdder           = data.sunDropAdder;
        sunDropMultiplier      = data.sunDropMultiplier;
        currencyDrop           = data.currencyDrop > 0 ? data.currencyDrop : data.sunDrop / 2;
        currencyDropAdder      = data.currencyDropAdder;
        currencyDropMultiplier = data.currencyDropMultiplier;
        aggressivity           = data.aggressivity;
        carryPriority          = data.carryPriority;
        attackDamageType       = data.attackDamageType;
        attackElementalType    = data.attackElementalType;
        baseLightEmissionRange = data.baseLightEmissionRange;
        baseHealingBonus       = data.baseHealingBonus;
        baseHealingReceived    = data.baseHealingReceived;
        startingShield         = data.startingShield;
        baseEvasion            = data.baseEvasion;
        baseAccuracy           = data.baseAccuracy;
        baseVisibility         = data.baseVisibility;
    }

    public virtual string GetName()
    {
        return data != null ? data.displayName : "";
    }

    // what the insect is, in a few words (Tommy's words, InsectData.description)
    public string GetShortDescription() => data != null && !string.IsNullOrEmpty(data.description) ? data.description : "";

    // the insect's special trait with its numbers (Tommy, 2026-11-24), written by each insect's own
    // script. null or empty: it has none, shown as "None"
    public virtual string GetAbilityDescription() => null;

    // lines every insect of a kind shares, after the ability: cryotolerance here, flying in FlyingInsect
    protected virtual string TraitLines() => this is ICryotolerant ? CryotoleranceLine() : "";

    // the whole description, the same in the level and on the loadout screen: what it is, its ability,
    // its shared traits and its aggressivity. reads the data asset, so it also works on a prefab
    public virtual string GetDescription()
    {
        string brief = GetShortDescription();
        string ability = GetAbilityDescription();
        return (brief.Length > 0 ? brief + "\n\n" : "") + "<b>Special:</b> " + (string.IsNullOrEmpty(ability) ? "None" : ability)
            + TraitLines() + AggressivityLine();
    }

    // the same description in its parts, one framed box each in the info panel's tooltip (Tommy, 2026-11-26):
    // the short description, the ability, then the shared traits and the aggressivity
    public string[] GetDescriptionSections()
    {
        string ability = GetAbilityDescription();
        return new[]
        {
            GetShortDescription(),
            "<b>Special:</b> " + (string.IsNullOrEmpty(ability) ? "None" : ability),
            (TraitLines() + AggressivityLine()).Trim(),
        };
    }

    // the shared traits the loadout screen's insect tooltip lists under its boxes: only the ones with no
    // tag of their own (cryotolerance). Flying and the aggressivity are tags there (Tommy, 2026-11-25)
    public string GetUntaggedTraitsText() => (this is ICryotolerant ? CryotoleranceLine() : "").TrimStart('\n');

    // an insect's name in its own name colour (InsectData.nameColor), bold, for ability texts
    public static string ColoredName(Insect insect)
    {
        if (insect == null) return "";
        Color color = insect.data != null && insect.data.nameColor.a > 0f ? insect.data.nameColor : Color.white;
        return $"<color=#{ColorUtility.ToHtmlStringRGB(color)}><b>{insect.GetName()}</b></color>";
    }

    // the word the game shows for an aggressivity (Tommy, 2026-11-24: Passive, not None)
    public static string AggressivityName(Aggressivity aggressivity) =>
        aggressivity == Aggressivity.High ? "Aggressive" : aggressivity == Aggressivity.Low ? "Mildly aggressive" : "Passive";

    // seconds a mildly aggressive insect ignores plants after each bite on one
    public const float PlantBiteCooldown = 4f;

    // an exception to the aggressivity's usual rule, for the loadout screen's aggressivity tooltip
    // (Moth: passive, but goes after plants that give off light). null when there is none
    public virtual string AggressivityNote() => null;

    // appended to the end of every insect's GetDescription() - reads the data asset directly
    // (rather than the live instance field) so it reads correctly both in-battle and from the
    // loadout screen's uninstantiated prefab preview
    protected string AggressivityLine() =>
        $"\n\n<b>Aggressivity:</b> {AggressivityName(data != null ? data.aggressivity : Aggressivity.None)}";

    // shared line for any ICryotolerant insect (Winter Moth, Snow Ant, Snow Fly) - the immunity
    // itself is enforced below in ApplyEffect, not per-insect
    protected string CryotoleranceLine() =>
        "\n\n<b>Cryotolerance:</b> Immune to Freeze effect.";

    // for an IShooterInsect's own attack cycle: its `target` is always null (see above), so it asks this to still respect a
    // taunt, shooting the taunter with its own shot (never melee) in place of its usual pick for as long as the taunt holds.
    // the taunter is a living plant, or an acorn knight's buckler (Tommy, 2026-12-24: a ranged insect the buckler's taunt
    // reaches shoots the buckler, and so does every ranged insect made from now on), and one it sees unless it is a lobber
    // (Tommy, 2026-12-27, Taunter). or it is the friendly insect that holds it, a Mind Controlled one (Tommy, 2026-12-28: a
    // ranged insect can attack a flyer that takes its aggro. on the ground too: Claude's reading)
    protected Entity GetTauntTarget()
    {
        IAttackable taunter = Taunter();
        if (taunter is Plant plant) return plant.IsAlive ? plant : null;
        if (taunter is AcornKnightShield buckler) return buckler.IsAlive ? buckler : null;
        if (taunter is Insect friend && friend.Holds(this)) return friend.IsAlive ? friend : null;
        return null;
    }

    // checks the TAUNTER's own location, not the effect's source - e.g. Acorn Sprout (source) can
    // sit on highground while the Acorn Bomb it spawned (taunter) is down on lowground right next
    // to its victim, and that taunt must still land. Plants use the tile they stand on; a
    // taunter that's itself an Insect (e.g. Acorn Bomb) has no such tile, so it falls back to the
    // same isOnGround convention CanReachPlant already uses as a highground proxy
    private static bool IsOnHighground(IAttackable entity)
    {
        if (entity is Plant plant) return plant.OnHighground;
        if (entity is Insect insect) return !insect.isOnGround;
        return false;
    }

    // a taunter standing on a highground tile can't reach a grounded (non-flying, non-highground)
    // insect - mirrors the same line-of-sight rule Insect.CanReachPlant already enforces for
    // ordinary attacks, just applied in the opposite direction (highground taunter -> grounded
    // target). flying insects are exempt entirely, and a grounded insect that happens to also be
    // standing on highground (isOnGround is false while elevated, same convention CanReachPlant
    // relies on) is exempt too. so is one a flying friendly holds from the air: it hits back (CanReach) or shoots back
    private bool IsTauntBlockedByHighground(TauntEffect taunt)
    {
        if (taunt is EngagedEffect && taunt.taunter is Insect { isFlying: true }) return false;
        if (!IsOnHighground(taunt.taunter)) return false;
        if (isFlying || IsLobber) return false;
        if (!isOnGround) return false;
        return true;
    }

    // centralized Freeze immunity for any ICryotolerant insect, flying or not - FlyingInsect's
    // own ApplyEffect override guards its Grounded-on-hard-CC logic against this same case, so a
    // Freeze that gets blocked here can't still ground a cryotolerant flyer on its way through
    public override void ApplyEffect(StatusEffect effect)
    {
        if (this is ICryotolerant && effect is FreezeEffect) return;
        if (effect is TauntEffect taunt && IsTauntBlockedByHighground(taunt)) return;
        base.ApplyEffect(effect);
    }

}
