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

// a projectile while the dandelion holds it (Tommy, 2026-12-04: "it must continue moving", "continue on forward, same
// velocity that it had, but it would essentially stop at some point, as if the dandelion was pulling it in towards him,
// and then throw it back towards the shooter"). over his hold it keeps flying the way it was, as fast as it was, slowing
// evenly to a stop (SlowShare of the hold), hangs a moment (StillShare), then speeds up evenly towards the one it goes back
// to (the shooter, or his own target if the shooter died: the same pick ReturnedShot.AimAt makes as it's let go), reaching
// its own speed as he lets it go, so the throw carries straight on. its height stays where it was caught. drawn over every
// plant and insect meanwhile (the air layer his beams use, above his hold beam); Release puts it back on its own layer
public class InterceptPull
{
    private const string Layer = "Non-Colliders_Air";
    private const int Order = 3;
    // shares of the hold: slowing to a stop, then still, the rest winding up the throw (proposal)
    private const float SlowShare = 0.45f;
    private const float StillShare = 0.1f;

    private readonly Transform _root;
    private readonly SpriteRenderer _drawn;
    private readonly ReturnedShot _shot;
    private readonly Insect _shooter;
    private readonly Vector2 _caughtVelocity;
    private readonly float _duration, _speed;
    private readonly int _layer, _order;
    private Vector3 _aim;
    private float _age;
    private bool _released;

    // root: the projectile's ground position; velocity: how it was moving over the ground when caught; speed: its own
    // speed, for the throw
    public InterceptPull(Transform root, SpriteRenderer drawn, ReturnedShot shot, Insect shooter, Vector2 velocity, float speed)
    {
        _root = root;
        _drawn = drawn;
        _shot = shot;
        _shooter = shooter;
        _caughtVelocity = velocity;
        _speed = Mathf.Max(0f, speed);
        _duration = Mathf.Max(0.05f, shot != null ? shot.pause : 1f);
        _aim = root != null ? root.position : Vector3.zero;
        if (drawn == null) return;
        _layer = drawn.sortingLayerID;
        _order = drawn.sortingOrder;
        drawn.sortingLayerName = Layer;
        drawn.sortingOrder = Order;
    }

    // the one it will go back to as things are now: the shooter, else his own target, else where it last aimed
    private Vector3 AimPoint()
    {
        if (_shooter != null && _shooter.IsAlive) return _shooter.transform.position;
        Dandelion by = _shot != null ? _shot.by : null;
        Insect target = by != null && by.IsAlive ? by.ReturnTarget() : null;
        return target != null ? target.transform.position : _aim;
    }

    public void Tick(float deltaTime)
    {
        if (_released || _root == null || deltaTime <= 0f) return;
        // the speed at the middle of this frame, so the distance it covers is exact for the even slowing and speeding up
        float mid = (_age + deltaTime * 0.5f) / _duration;
        _age += deltaTime;
        _aim = AimPoint();

        Vector2 velocity;
        float slowEnd = SlowShare, throwStart = SlowShare + StillShare;
        if (mid < slowEnd)
            velocity = _caughtVelocity * (1f - mid / slowEnd);
        else if (mid < throwStart)
            velocity = Vector2.zero;
        else
        {
            Vector2 toward = (Vector2)(_aim - _root.position);
            float wound = Mathf.Clamp01((mid - throwStart) / Mathf.Max(0.01f, 1f - throwStart));
            velocity = toward.sqrMagnitude > 0.0001f ? toward.normalized * (_speed * wound) : Vector2.zero;
        }
        _root.position += (Vector3)(velocity * deltaTime);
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
