using UnityEngine;

// his shot, a shard of ice. it looks as Tommy's Snowball 1 since 2027-01-02 (GD - Snowdrop Ice Prompt; drawn frames and particles before):
// SnowballLight shows the shard, what comes off it and how it breaks. the prefab's own picture only says what it is drawn with
public class SnowdropProjectile : Projectile
{
    private static readonly DamageTag[] attackTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    private SnowballLight _light;
    // it flies straight from the hand that throws it to its target (Tommy, 2026-12-28). what is hit and what stops it still goes by
    // the ground line from the middle of his tile, the one he sees along, so this is how far the ball is drawn from that line:
    // all of it at the hand, nothing left at the target
    private Vector3 _handGap;
    private Vector3 _aimedAt;
    private Vector3 _lastBase;
    private bool _hadTarget, _gapShown, _blocked;

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        _aimedAt = target;
    }

    // where the hand it leaves is, right after Initialize
    public void ThrownFrom(Vector3 hand)
    {
        _handGap = hand - visual.position;
        _lastBase = transform.position;
        _hadTarget = trackedInsect != null;
        _gapShown = false;
        ShowGap();
        if (visual.TryGetComponent(out SpriteRenderer ball)) _light = SnowballLight.Fly(visual, _aimedAt - transform.position - _handGap, ball.sortingLayerID, ball.sortingOrder);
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

    protected override void Move()
    {
        base.Move();
        if (!_blocked) ShowGap();
    }

    protected override void OnHit(Insect insect)
    {
        ShowGap();
        _light?.Hit(visual.position);
        insect.Damage(projectileDamage, damageType, elementalType, source, true, attackTags);

        if (!insect.IsAlive) return;
        (source as Snowdrop)?.OnIceAttackHit(insect);
    }

    // it breaks on an obstacle as it does on an insect
    protected override void OnBlocked()
    {
        _blocked = true;
        PlaceVisualAndShadow();
        visual.position += _handGap;
        _light?.Hit(visual.position);
        base.OnBlocked();
    }

    protected override void OnBeforeDestroy()
    {
        base.OnBeforeDestroy();
        _light?.End();
        _light = null;
    }
}
