using UnityEngine;

// his snowball. its look (Tommy's art, 2026-12-28, GD - Snowdrop Animations Prompt) is played in code from his data's frames: its
// start, then its loop as it flies, never turned (its light stays on top), snow and sparkles left behind on its way, and its end
// wherever it hits
public class SnowdropProjectile : Projectile
{
    private static readonly DamageTag[] attackTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    // it leaves his hand, but flies as it always did, from the middle of his tile: the gap between the two closes over this far
    private const float HandGapCloses = 0.5f;
    // how far apart the bits it leaves behind are (Claude's number)
    private const float TrailEvery = 0.3f;

    private SnowdropData _art;
    private SpriteRenderer _ball;
    private float _clock;
    private Vector3 _handGap;
    private float _trailAt = TrailEvery;
    private bool _sparkleNext;

    private float FrameTime => Mathf.Max(0.01f, _art.animationFrameTime);

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        _art = source != null ? source.data as SnowdropData : null;
        _ball = visual.GetComponent<SpriteRenderer>();
        ShowFrame();
    }

    // where the hand it leaves is, right after Initialize
    public void ThrownFrom(Vector3 hand)
    {
        _handGap = hand - visual.position;
        visual.position = hand;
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
        int frame = Mathf.FloorToInt(_clock / FrameTime);
        int starts = _art.snowballStart != null ? _art.snowballStart.Length : 0;
        _ball.sprite = frame < starts ? _art.snowballStart[frame] : _art.snowballLoop[(frame - starts) % _art.snowballLoop.Length];
    }

    protected override void Move()
    {
        base.Move();
        float flown = RangeTravelled;
        visual.position += _handGap * (1f - Mathf.Clamp01(flown / HandGapCloses));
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
        Break();
        insect.Damage(projectileDamage, damageType, elementalType, source, true, attackTags);

        if (!insect.IsAlive) return;
        (source as Snowdrop)?.OnIceAttackHit(insect);
    }

    protected override void OnBlocked()
    {
        Break();
        base.OnBlocked();
    }
}
