using System.Collections.Generic;
using UnityEngine;

// an insect's projectile the dandelion's intercept can catch and send back (Tommy, 2026-12-04, his apprentice wizard kit):
// the wood ant's acid spray and the bombardier beetle's fire bomb. each one is in Interceptable.live while it flies
public interface IInterceptable
{
    // where it is over the ground
    Vector3 GroundPosition { get; }
    // where it is drawn, for the wind flash of the catch and his hold beam
    Vector3 DrawnPosition { get; }
    // its own sprite (not its shadow), outlined in his laser colour while he holds it (InterceptHighlight)
    SpriteRenderer Drawn { get; }
    // still on its way to a plant, not caught and not landed yet, and within CatchDistance of where it is going (Tommy,
    // 2026-12-04: at most 1 tile from its target; it was at least halfway)
    bool CanBeCaught { get; }
    void Catch(ReturnedShot shot);
}

public static class Interceptable
{
    public const float CatchDistance = 1f * Tile.CellSize;
    public static readonly List<IInterceptable> live = new List<IInterceptable>();
}

// a caught projectile on its way back (Tommy, 2026-12-04): it is the dandelion's now, its damage raised by his magic power
// (each point +1%), with the projectile's own damage tags and its own effects, plus Counter. before his passive's level 5 it
// isn't an attack, so Attack is taken off; at level 5 it is one (on hit effects, crits) and chains like his attack. it
// waits where it was caught for Pause seconds while he aims it (Tommy, 2026-12-04: he charges his wand), then flies back at
// the insect that shot it, or if that one died meanwhile at his own target (AimAt). if the one it flies at dies on the
// way, or he had no target, it keeps on to the first insect it meets, or bursts where it was headed
public class ReturnedShot
{
    private static readonly DamageTag[] SingleTags = { DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.Counter };
    private static readonly DamageTag[] SingleAttackTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.Counter };
    private static readonly DamageTag[] SplashTags = { DamageTag.Projectile, DamageTag.AoE, DamageTag.Counter };
    private static readonly DamageTag[] SplashAttackTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.AoE, DamageTag.Counter };

    public readonly Dandelion by;
    // how long he holds it, swinging it round him
    public readonly float pause;
    public readonly float multiplier;
    public readonly bool isAttack;
    private float _pauseLeft;

    public ReturnedShot(Dandelion by, float multiplier, bool isAttack, float pause)
    {
        this.by = by;
        this.multiplier = multiplier;
        this.isAttack = isAttack;
        this.pause = pause;
        _pauseLeft = pause;
    }

    // true while it still hangs where it was caught
    public bool Waiting(float deltaTime)
    {
        if (_pauseLeft <= 0f) return false;
        _pauseLeft -= deltaTime;
        return true;
    }

    // what it flies back at, decided once, as he lets it go: the insect that shot it if it's still alive, else the target he
    // would attack now (Dandelion.ReturnTarget, his targeting choice in his range), else nothing
    public Insect AimAt(Insect shooter)
    {
        if (_aimed) return _aim;
        _aimed = true;
        if (shooter != null && shooter.IsAlive) _aim = shooter;
        else if (by != null && by.IsAlive) _aim = by.ReturnTarget();
        return _aim;
    }

    private bool _aimed;
    private Insect _aim;

    // one hit of it on an insect: its own damage, type and element. splash: the bomb's burst round the one it hit
    public void Hit(Insect insect, float damage, DamageType damageType, ElementalType elementalType, bool splash)
    {
        if (insect == null || !insect.IsAlive) return;
        DamageTag[] tags = splash ? (isAttack ? SplashAttackTags : SplashTags) : (isAttack ? SingleAttackTags : SingleTags);
        float dealt = damage * multiplier;
        if (by != null) insect.Damage(dealt, damageType, elementalType, by, isAttack, tags);
        else insect.Damage(dealt, damageType, elementalType, tags);
    }

    // at his passive's level 5 the one it hit is where it chains on from, like his wand bolt
    public void ChainFrom(Insect insect, float damage, DamageType damageType, ElementalType elementalType)
    {
        if (!isAttack || by == null || !by.IsAlive || insect == null) return;
        by.ChainFrom(insect, damage * multiplier, damageType, elementalType, true);
    }

    // with the shooter dead: the first insect it meets on its way, or null
    public static Insect MetOnTheWay(Vector3 groundPosition)
    {
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed) continue;
            float reach = insect.BaseHitboxRadius + MeetReach;
            Vector2 apart = groundPosition - insect.transform.position;
            if (apart.sqrMagnitude <= reach * reach) return insect;
        }
        return null;
    }

    private const float MeetReach = 0.15f;
}

// a projectile while the dandelion holds it (Tommy, 2026-12-04): like a lasso or a ball on a chain, with momentum. his laser
// catches it moving and pulls it round him: it keeps going the way it was going, curves in to SwingRadius from him and
// sweeps round behind him (at least MinSweep), and is let go where its swing points at the one it goes back to (the
// shooter, or his own target if the shooter died: the same pick ReturnedShot.AimAt makes as it's let go), flying on from
// there. it starts at the speed it was caught at and leaves at its own speed. drawn over every plant and insect meanwhile
// (the air layer his beams use, above his hold beam); Release puts it back on its own layer and order
public class InterceptSwing
{
    private const string Layer = "Non-Colliders_Air";
    private const int Order = 3;
    // how far from him it swings, how much of a turn it makes at least, and how high it flies meanwhile (proposal)
    private const float SwingRadius = 0.7f * Tile.CellSize;
    private const float MinSweep = Mathf.PI;
    private const float SwingHeight = 0.3f;
    // how fast the point it is let go at may follow a target that moves or changes, radians a second
    private const float AimTurnSpeed = 6f;
    // the swing's starting and ending speed relative to an even sweep, kept where the sweep never runs backwards
    private const float MaxSlope = 2.5f;

    private readonly Transform _root, _visual;
    private readonly SpriteRenderer _drawn;
    private readonly ReturnedShot _shot;
    private readonly Insect _shooter;
    private readonly float _duration, _startRadius, _startAngle, _startHeight, _spin, _startSlope, _endSlope;
    private readonly int _layer, _order;
    private Vector3 _centre, _aim;
    private float _releaseAngle, _sweep, _age;
    private bool _released;

    // root: the projectile's ground position; visual: its drawn part, raised by its height; velocity: how it was moving
    // over the ground when caught; speed: its own speed, for the throw
    public InterceptSwing(Transform root, Transform visual, SpriteRenderer drawn, ReturnedShot shot, Insect shooter,
        Vector2 velocity, float speed)
    {
        _root = root;
        _visual = visual;
        _drawn = drawn;
        _shot = shot;
        _shooter = shooter;
        _duration = Mathf.Max(0.05f, shot != null ? shot.pause : 1f);
        _centre = Centre();
        _aim = AimPoint();

        Vector2 from = (Vector2)(root.position - _centre);
        _startRadius = from.magnitude;
        _startAngle = Mathf.Atan2(from.y, from.x);
        _startHeight = visual != null ? visual.localPosition.y : 0f;
        // it keeps turning the way it was already going round him; straight at him, it goes round the left
        float cross = from.x * velocity.y - from.y * velocity.x;
        _spin = cross < 0f ? -1f : 1f;
        _releaseAngle = ReleaseAngle(_aim);
        _sweep = Mathf.Repeat(_spin * (_releaseAngle - _startAngle), 2f * Mathf.PI);
        if (_sweep < MinSweep) _sweep += 2f * Mathf.PI;

        // the speeds at both ends, as slopes of the sweep against an even one: the speed it was caught at (the laser turns
        // it, it doesn't stop it) at first, its throw speed at the end
        _startSlope = Mathf.Clamp(velocity.magnitude / Mathf.Max(0.05f, _startRadius) * _duration / _sweep, 0f, MaxSlope);
        _endSlope = Mathf.Clamp(speed / SwingRadius * _duration / _sweep, 0f, MaxSlope);

        if (drawn == null) return;
        _layer = drawn.sortingLayerID;
        _order = drawn.sortingOrder;
        drawn.sortingLayerName = Layer;
        drawn.sortingOrder = Order;
    }

    private Vector3 Centre()
    {
        Dandelion by = _shot != null ? _shot.by : null;
        return by != null ? by.transform.position : _centre;
    }

    // the one it will go back to as things are now: the shooter, else his own target, else where it last aimed
    private Vector3 AimPoint()
    {
        if (_shooter != null && _shooter.IsAlive) return _shooter.transform.position;
        Dandelion by = _shot != null ? _shot.by : null;
        Insect target = by != null && by.IsAlive ? by.ReturnTarget() : null;
        return target != null ? target.transform.position : _aim;
    }

    // the angle round him where its swing, SwingRadius out, heads straight at `aim`: where the line from `aim` just touches
    // the circle, on the side its turn needs (square to the line from him to it if `aim` is inside the circle)
    private float ReleaseAngle(Vector3 aim)
    {
        Vector2 toward = (Vector2)(aim - _centre);
        if (toward.sqrMagnitude < 0.0001f) toward = Vector2.left;
        float distance = toward.magnitude;
        float touch = distance > SwingRadius ? Mathf.Acos(SwingRadius / distance) : Mathf.PI * 0.5f;
        return Mathf.Atan2(toward.y, toward.x) - _spin * touch;
    }

    public void Tick(float deltaTime)
    {
        if (_released || _root == null) return;
        _age += deltaTime;
        float t = Mathf.Clamp01(_age / _duration);
        _centre = Centre();
        _aim = AimPoint();

        // the throw follows the one it goes back to as it moves or changes, smoothly
        float wanted = ReleaseAngle(_aim);
        float turn = Mathf.DeltaAngle(_releaseAngle * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        turn = Mathf.Clamp(turn, -AimTurnSpeed * deltaTime, AimTurnSpeed * deltaTime);
        _releaseAngle += turn;
        _sweep = Mathf.Max(0f, _sweep + _spin * turn);

        // how far round it has come: a curve from its own speed round him to its throw speed (cubic, ends fixed)
        float t2 = t * t, t3 = t2 * t;
        float along = (t3 - 2f * t2 + t) * _startSlope + (-2f * t3 + 3f * t2) + (t3 - t2) * _endSlope;
        float angle = _startAngle + _spin * _sweep * along;
        float eased = t * t * (3f - 2f * t);
        float radius = Mathf.Lerp(_startRadius, SwingRadius, eased);

        Vector3 at = _centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;
        at.z = _root.position.z;
        _root.position = at;
        if (_visual == null) return;
        Vector3 local = _visual.localPosition;
        local.y = Mathf.Lerp(_startHeight, SwingHeight, eased);
        _visual.localPosition = local;
    }

    public void Release()
    {
        if (_released) return;
        _released = true;
        if (_drawn == null) return;
        _drawn.sortingLayerID = _layer;
        _drawn.sortingOrder = _order;
    }
}
