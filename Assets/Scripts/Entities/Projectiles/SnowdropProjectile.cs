using UnityEngine;

// his snowball. its look (Tommy's art, 2026-12-28, GD - Snowdrop Animations Prompt) is played in code from his data's frames: its
// start in the hand it leaves, its loop as it flies, never turned (its light stays on top), snow and sparkles left behind on its
// way, and its end wherever it hits. his old fly and hit particles play with them (Tommy, 2026-12-28), from the prefab as before
public class SnowdropProjectile : Projectile
{
    private static readonly DamageTag[] attackTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    // how far apart the bits it leaves behind are (Claude's number)
    private const float TrailEvery = 0.3f;

    private SnowdropData _art;
    private SpriteRenderer _ball;
    private float _clock;
    // it flies straight from the hand that throws it to its target (Tommy, 2026-12-28). what is hit and what stops it still goes by
    // the ground line from the middle of his tile, the one he sees along, so this is how far the ball is drawn from that line:
    // all of it at the hand, nothing left at the target
    private Vector3 _handGap;
    private Vector3 _aimedAt;
    private Vector3 _lastBase;
    private bool _hadTarget, _gapShown, _blocked;
    private float _trailAt = TrailEvery;
    private bool _sparkleNext;

    private float FrameTime => Mathf.Max(0.01f, _art.animationFrameTime);

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        _art = source != null ? source.data as SnowdropData : null;
        _ball = visual.GetComponent<SpriteRenderer>();
        _aimedAt = target;
        ShowFrame();
    }

    // where the hand it leaves is, right after Initialize
    public void ThrownFrom(Vector3 hand)
    {
        _handGap = hand - visual.position;
        _lastBase = transform.position;
        _hadTarget = trackedInsect != null;
        _gapShown = false;
        ShowGap();
        // the start is a spark: it stays in the hand, and the ball is whole from the first moment
        if (_art != null) SpriteStripPlayer.PlayOnce(_art.snowballStart, FrameTime, hand, _ball);
    }

    // the gap closes in step with the way left to the target, or to the spot when there was none. once its target is gone the gap
    // stays as it is, so the ball flies straight on
    protected override void OnBaseMoved()
    {
        float step = Vector3.Distance(_lastBase, transform.position);
        _lastBase = transform.position;
        _gapShown = false;
        if (trackedInsect != null) _aimedAt = trackedInsect.transform.position;
        else if (_hadTarget) return;
        float left = Vector3.Distance(transform.position, _aimedAt);
        if (step > 0f) _handGap *= left / (left + step);
    }

    // draws the ball that far from its line, once a frame, before it breaks if it does. its shadow goes along sideways, on the ground
    private void ShowGap()
    {
        if (_gapShown) return;
        _gapShown = true;
        visual.position += _handGap;
        if (shadow != transform) shadow.position += Vector3.right * _handGap.x;
    }

    protected override void Update()
    {
        _clock += Time.deltaTime;
        ShowFrame();
        base.Update();
    }

    private void ShowFrame()
    {
        if (_art == null || _ball == null || _art.snowballLoop == null || _art.snowballLoop.Length == 0) return;
        _ball.sprite = _art.snowballLoop[Mathf.FloorToInt(_clock / FrameTime) % _art.snowballLoop.Length];
    }

    protected override void Move()
    {
        base.Move();
        if (_blocked) return;
        ShowGap();
        float flown = RangeTravelled;
        if (_art == null || flown < _trailAt) return;
        _trailAt = flown + TrailEvery;
        Vector3 at = visual.position + (Vector3)(Random.insideUnitCircle * 0.05f);
        SpriteStripPlayer.PlayOnce(_sparkleNext ? _art.snowballSparkle : _art.snowballSnow, FrameTime, at, _ball);
        _sparkleNext = !_sparkleNext;
    }

    // it breaks on what it hits, an insect or an obstacle
    private void Break()
    {
        if (_art != null) SpriteStripPlayer.PlayOnce(_art.snowballEnd, FrameTime, visual.position, _ball);
    }

    protected override void OnHit(Insect insect)
    {
        ShowGap();
        Break();
        insect.Damage(projectileDamage, damageType, elementalType, source, true, attackTags);

        if (!insect.IsAlive) return;
        (source as Snowdrop)?.OnIceAttackHit(insect);
    }

    protected override void OnBlocked()
    {
        _blocked = true;
        PlaceVisualAndShadow();
        visual.position += _handGap;
        Break();
        base.OnBlocked();
    }

    // stopped by an obstacle, its hit particles would play on the line and not where the ball is
    protected override void ConfigureHitParticles(ParticleSystem ps)
    {
        if (_blocked) ps.transform.position += _handGap;
    }
}
