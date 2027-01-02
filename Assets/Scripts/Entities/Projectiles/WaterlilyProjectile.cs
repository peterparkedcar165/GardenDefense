using UnityEngine;
using System.Collections.Generic;

// the waterlily's bubble. since 2027-01-01 it is the one she blew at her mouth (WaterlilyMouth), worked out by WaterlilyWater.hlsl (Tommy, GD -
// Waterlily Water Prompt), with little bubbles behind it, and it bursts wherever it ends (a hit, a blocker, its range). it
// homes on its target like any shot (Tommy, 2026-12-18: she's no longer a Lobber, no rise and no lobbed descent), its height
// meeting the target's on the way, at full speed and at the normal projectile order.
// at her attack path's max level it is lobbed (Tommy, 2026-12-22, Waterlily.LobsBubbles): it rises and comes down onto
// its target as it did from 2026-11-27 to 2026-12-18, drawn over what it flies over and passing over blockers (she needs
// no clear line then), but it rises from her mouth at once, with no hold there
public class WaterlilyProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SingleTarget, DamageTag.Attack, DamageTag.Projectile };

    // lobbed: its travel speed eases from 0 up to full projectile speed from the moment it leaves her mouth, so it
    // barely drifts toward the target while the visual rises straight up and eases to a stop at the top. once the rise
    // is done the height eases from the top down to the target's height, landing exactly on it however far it went
    private bool _lobbed;
    private float _riseHeight;
    private float _riseDuration;
    private float _riseTimer;
    private bool _launched;
    private float _startHeight;
    private float _launchHeight;
    private float _accelDuration;
    private float _accelTimer;
    // a target this close ends the rise early, so the bubble still has room to come down onto it
    // instead of passing over it while still high
    private const float EarlyLaunchDistance = 0.5f;
    private float _traveled;
    private Vector3 _lastBasePos;

    // where the descent ends: the target's ground spot and the height the bubble meets it at,
    // updated every frame while the target is tracked. when the target dies, gets hit or is
    // dropped, the bubble keeps coming down onto that last spot instead of freezing its height
    // in the air and sailing over grounded insects. it ends no higher than _groundAimHeight, so a
    // bubble that was chasing a flyer still comes down to grounded insects' height
    private Vector3 _destination;
    private float _destinationHeight;
    private float _groundAimHeight;
    private bool _targetLost;
    private bool _reachedDestination;

    // the look: the old picture's renderer is off and says where the bubble is sorted
    private const float Turns = 5f, BubblesASecond = 26f, Behind = 6.6f;
    private SpriteRenderer _visualRenderer;
    private WaterPiece _bubble;
    private float _age, _turn, _debt;
    private bool _burst;

    private Vector2 Pixel => (Vector2)visual.position * GlowArt.PixelsPerTile;

    protected override void Awake()
    {
        base.Awake();
        _visualRenderer = visual.GetComponent<SpriteRenderer>();
        if (_visualRenderer != null) _visualRenderer.enabled = false;
    }

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        WaterlilyData data = source != null ? source.data as WaterlilyData : null;
        _lobbed = source is Waterlily lily && lily.LobsBubbles;
        if (_lobbed) BeginLob(data, target);
    }

    // its rise and descent (set up once, when it leaves her mouth)
    private void BeginLob(WaterlilyData data, Vector3 target)
    {
        _riseHeight = data != null ? data.projectileRiseHeight : 0.8f;
        _riseDuration = Mathf.Max(0.01f, data != null ? data.projectileRiseDuration : 0.3f);
        _accelDuration = data != null ? data.projectileLaunchAccelDuration : 0.6f;
        _accelTimer = 0f;
        speedMultiplier = _accelDuration > 0f ? 0f : 1f;
        _riseTimer = 0f;
        _launched = false;
        _startHeight = VisualHeightOffset;
        _groundAimHeight = data != null ? data.projectileGroundAimHeight : 0.4f;
        // until a tracked target says otherwise, the descent ends on the aimed spot at ground height
        _destination = target;
        _destinationHeight = _groundAimHeight;
        _targetLost = false;
        _reachedDestination = false;
        TrackDestination();
        // this projectile sets the visual height itself for the whole flight
        holdVisualHeight = true;
        // in the air it draws over the insects it flies over (Projectile.LobbedOrder)
        if (_visualRenderer != null) _visualRenderer.sortingOrder = LobbedOrder;
    }

    // from the middle of the bubble at her mouth, so nothing jumps as it leaves. turned: how far its light has turned. its way goes on from
    // the same place on the ground as before
    public void LeaveFrom(Vector2 ball, float turned)
    {
        PlaceVisualAndShadow();
        VisualHeightOffset += ball.y / GlowArt.PixelsPerTile - visual.position.y;
        PlaceVisualAndShadow();
        // a lobbed one still rises to the same height
        if (_lobbed) _riseHeight += _startHeight - VisualHeightOffset;
        _startHeight = VisualHeightOffset;
        _turn = turned;
        if (_visualRenderer != null) _bubble = WaterDrops.Take(_visualRenderer.sortingLayerID, _visualRenderer.sortingOrder);
        Draw();
    }

    private void Draw() => _bubble?.Bubble(Pixel, WaterlilyMouth.Radius, WaterlilyMouth.Wobble, _turn + Turns * _age, WaterlilyMouth.Solid);

    private void Shed()
    {
        Vector2 way = VisualHeading, side = new Vector2(-way.y, way.x);
        for (_debt += BubblesASecond * Time.deltaTime; _debt >= 1f; _debt -= 1f)
            WaterDrops.Bubble(Pixel - way * (Behind + Random.Range(-5.5f, 5.5f)) + side * Random.Range(-6.6f, 6.6f), way * -Random.Range(0f, 18f) + Vector2.up * Random.Range(4f, 22f), 0f,
                Random.Range(0.4f, 1f), 1f, 0f, _visualRenderer.sortingLayerID, _visualRenderer.sortingOrder);
    }

    private void Burst()
    {
        if (_visualRenderer != null) WaterDrops.AttackBurst(Pixel, _visualRenderer.sortingLayerID, _visualRenderer.sortingOrder);
    }

    // as it hits, and as it breaks on an obstacle
    protected override void PlayHitParticles()
    {
        _burst = true;
        Burst();
    }

    // wherever else it ends, it bursts there too
    protected override void OnBeforeDestroy()
    {
        if (!_burst) Burst();
        WaterDrops.Give(ref _bubble);
        base.OnBeforeDestroy();
    }

    private void OnDestroy() => WaterDrops.Give(ref _bubble);

    protected override void Update()
    {
        _burst = false;
        base.Update();
        // it is gone
        if (_bubble == null || Time.deltaTime <= 0f) return;
        _age += Time.deltaTime;
        Shed();
        Draw();
    }

    // the splash is an on hit effect of this hit now (Waterlily.Splash, called from
    // Entity.HandleOnHitEffects while the damage below lands), so an echo seed can repeat it
    protected override void OnHit(Insect insect) // to change for every plant
    {

        insect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);

        if (source is Waterlily waterlily)
            waterlily.ApplyStackingSoak(insect);
    }

    // a bubble an obstacle or a cliff breaks splashes there as well (Tommy, 2026-12-28: "when the waterlily's attack projectile
    // hits an obstacle and blows up, it should also splash onto valid nearby targets"): her usual splash round the spot it broke
    // at, nobody left out since it hit nobody. a bubble high enough to be over the ground's insects flies over obstacles
    // (StopsAtBlockers), so this one counts from the ground
    protected override void OnBlocked()
    {
        if (source != null && source is Waterlily waterlily) waterlily.Splash(null, transform.position);
        base.OnBlocked();
    }

    protected override void Move()
    {
        // lobbed: speed eases in over _accelDuration from the moment it leaves her mouth, smooth at both ends (no snap at
        // the start or when it reaches full speed)
        if (_lobbed)
        {
            if (_accelTimer < _accelDuration)
            {
                _accelTimer = Mathf.Min(_accelTimer + Time.deltaTime, _accelDuration);
                float a = _accelTimer / _accelDuration;
                speedMultiplier = a * a * (3f - 2f * a);
            }
            else speedMultiplier = 1f;
        }
        base.Move();
    }

    // the rise is over: from here the height heads down to the target, measured from this point
    private void Launch()
    {
        _launched = true;
        _launchHeight = VisualHeightOffset;
        _traveled = 0f;
        _lastBasePos = transform.position;
    }

    protected override void OnBaseMoved()
    {
        if (!_lobbed) return;
        TrackDestination();

        if (!_launched)
        {
            // rise: the visual goes straight up and eases to a stop at the top while Base drifts
            _riseTimer = Mathf.Min(_riseTimer + Time.deltaTime, _riseDuration);
            float t = _riseTimer / _riseDuration;
            VisualHeightOffset = _startHeight + _riseHeight * (1f - (1f - t) * (1f - t));
            bool targetClose = trackedInsect != null
                && Vector3.Distance(transform.position, trackedInsect.transform.position) < EarlyLaunchDistance;
            if (_riseTimer >= _riseDuration || targetClose) Launch();
            return;
        }

        if (trackedInsect == null && !_targetLost)
        {
            // the target just died, was hit or was dropped: the descent carries on to its last
            // spot. coming down lower than it was aiming (a flyer) restarts the curve from the
            // current height, so the bubble doesn't jump
            _targetLost = true;
            if (_destinationHeight > _groundAimHeight)
            {
                _destinationHeight = _groundAimHeight;
                _launchHeight = VisualHeightOffset;
                _traveled = 0f;
            }
        }

        // down at the lost target's spot: fly straight on at this height, low enough to hit
        // grounded insects on the way, same straight line every other projectile keeps
        if (_reachedDestination) return;

        _traveled += Vector3.Distance(_lastBasePos, transform.position);
        _lastBasePos = transform.position;

        Vector3 toDestination = _destination - transform.position;
        float remaining = toDestination.magnitude;
        if (_targetLost && (remaining < 0.0001f || Vector3.Dot(direction, toDestination) <= 0f))
        {
            VisualHeightOffset = _destinationHeight;
            _reachedDestination = true;
            return;
        }

        // progress along the travel, measured against the target's current spot so it still lands
        // right on a target that keeps moving. eased at both ends, so it leaves the top of the rise
        // without a jolt
        float s = _traveled + remaining > 0.0001f ? _traveled / (_traveled + remaining) : 1f;
        float eased = s * s * (3f - 2f * s);
        VisualHeightOffset = Mathf.Lerp(_launchHeight, _destinationHeight, eased);
    }

    // while the target is tracked, the descent ends on its ground spot at its aim height
    private void TrackDestination()
    {
        if (trackedInsect == null) return;
        _destination = trackedInsect.transform.position;
        _destinationHeight = trackedInsect.GetAimPoint().y - trackedInsect.transform.position.y;
    }
}
