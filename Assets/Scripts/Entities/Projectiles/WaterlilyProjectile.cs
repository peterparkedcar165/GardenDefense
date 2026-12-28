using UnityEngine;
using System.Collections.Generic;

// the waterlily's bubble. its look (Tommy, 2026-12-11, gd_waterlily_pack) is played in code from her data's frames: it
// leaves her mouth at once, its appear frames playing as it goes (Appear, frame by frame with her attack; Tommy,
// 2026-12-22: it moves right away, it held still at her mouth until they were done), then its travel frames loop, and it
// pops wherever it ends (a hit, a blocker, its range), the pop left to play out on its own. it homes on its target like
// any shot (Tommy, 2026-12-18: she's no longer a Lobber, no rise and no lobbed descent), its height meeting the target's
// on the way, at full speed and at the normal projectile order.
// at her attack path's max level it is lobbed (Tommy, 2026-12-22, Waterlily.LobsBubbles): it rises and comes down onto
// its target as it did from 2026-11-27 to 2026-12-18, drawn over what it flies over and passing over blockers (she needs
// no clear line then), but it rises from her mouth at once, with no hold there
public class WaterlilyProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SingleTarget, DamageTag.Attack, DamageTag.Projectile };

    private Transform bubble1, bubble2, bubble3;
    private float bobPhase1, bobPhase2, bobPhase3;
    private const float bobSpeed = 6f;
    private const float bobAmplitude = 0.12f;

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

    // the look: its frames, how long each shows, and how long its appear frames still play
    private Sprite[] _appearFrames, _travelFrames, _popFrames;
    private float _frameTime = 0.1f, _appearFrameTime = 0.1f;
    private float _appearLeft, _animTimer;
    private SpriteRenderer _visualRenderer;

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        bubble1 = transform.Find("Bubble1");
        bubble2 = transform.Find("Bubble2");
        bubble3 = transform.Find("Bubble3");
        bobPhase1 = 0f;
        bobPhase2 = Mathf.PI * 0.66f;
        bobPhase3 = Mathf.PI * 1.33f;

        WaterlilyData data = source != null ? source.data as WaterlilyData : null;
        _appearFrames = data != null ? data.bubbleAppearFrames : null;
        _travelFrames = data != null ? data.bubbleTravelFrames : null;
        _popFrames = data != null ? data.bubblePopFrames : null;
        _frameTime = Mathf.Max(0.01f, data != null ? data.animationFrameTime : 0.1f);
        _visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        ShowFrame(_travelFrames, 0);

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

    // its appear frames after the empty first one, frameTime each (her attack's own frames), while it already flies; then
    // its travel frames
    public void Appear(float frameTime)
    {
        if (_appearFrames == null || _appearFrames.Length < 2) return;
        _appearFrameTime = Mathf.Max(0.01f, frameTime);
        _appearLeft = (_appearFrames.Length - 1) * _appearFrameTime;
        _animTimer = 0f;
        ShowFrame(_appearFrames, 1);
    }

    private void ShowFrame(Sprite[] frames, int index)
    {
        if (_visualRenderer == null || frames == null || frames.Length == 0) return;
        _visualRenderer.sprite = frames[Mathf.Clamp(index, 0, frames.Length - 1)];
    }

    private void Animate()
    {
        _animTimer += Time.deltaTime;
        if (_appearLeft > 0f)
        {
            _appearLeft -= Time.deltaTime;
            if (_appearLeft > 0f) { ShowFrame(_appearFrames, 1 + Mathf.FloorToInt(_animTimer / _appearFrameTime)); return; }
            _animTimer = 0f;
        }
        if (_travelFrames != null && _travelFrames.Length > 0)
            ShowFrame(_travelFrames, Mathf.FloorToInt(_animTimer / _frameTime) % _travelFrames.Length);
    }

    // wherever it ends, it pops there (its pop frames play out on their own)
    protected override void OnBeforeDestroy()
    {
        if (_popFrames != null && _popFrames.Length > 0)
            SpriteStripPlayer.PlayOnce(_popFrames, _frameTime, visual != null ? visual.position : transform.position, _visualRenderer);
        base.OnBeforeDestroy();
    }

    protected override void Update()
    {
        Animate();
        base.Update();
        bobPhase1 += bobSpeed * Time.deltaTime;
        bobPhase2 += bobSpeed * Time.deltaTime;
        bobPhase3 += bobSpeed * Time.deltaTime;
        SetBobY(bubble1, bobPhase1);
        SetBobY(bubble2, bobPhase2);
        SetBobY(bubble3, bobPhase3);
    }

    private void SetBobY(Transform bubble, float phase)
    {
        if (bubble == null) return;
        Vector3 pos = bubble.localPosition;
        pos.y = Mathf.Sin(phase) * bobAmplitude;
        bubble.localPosition = pos;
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

    // the hit burst travels out exactly as far as her splash radius, with the same fit Calendula's
    // fire burst uses for her attack range. keeps the burst's own authored lifetime
    protected override void ConfigureHitParticles(ParticleSystem ps)
    {
        if (source is Waterlily waterlily)
            ParticleRadiusFit.FitBurstToRadius(ps, waterlily.AoERange, ps.main.startLifetime.constantMax);
    }

    // particle-trail detach-before-destroy is now handled generically by the base class
    // (Projectile.OnBeforeDestroy), for every child particle system automatically
}
