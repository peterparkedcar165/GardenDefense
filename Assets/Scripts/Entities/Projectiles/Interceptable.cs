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
    public readonly float multiplier;
    public readonly bool isAttack;
    private float _pauseLeft;

    public ReturnedShot(Dandelion by, float multiplier, bool isAttack, float pause)
    {
        this.by = by;
        this.multiplier = multiplier;
        this.isAttack = isAttack;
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

// how a projectile looks while the dandelion holds it (Tommy, 2026-12-04): drawn over every plant and insect (the air
// layer his beams use, above his hold beam), bobbing gently up and down round the height it was caught at. Release puts it
// back on its own layer and order as it flies back, its height wherever the bob left it
public class HeldLook
{
    private const string Layer = "Non-Colliders_Air";
    private const int Order = 3;
    // how far up and down it bobs and how long one bob takes (proposal)
    private const float BobHeight = 0.05f;
    private const float BobPeriod = 0.5f;

    private readonly Transform _visual;
    private readonly SpriteRenderer _drawn;
    private readonly float _restY;
    private readonly int _layer, _order;
    private float _age;
    private bool _released;

    public HeldLook(Transform visual, SpriteRenderer drawn)
    {
        _visual = visual;
        _drawn = drawn;
        _restY = visual != null ? visual.localPosition.y : 0f;
        if (drawn == null) return;
        _layer = drawn.sortingLayerID;
        _order = drawn.sortingOrder;
        drawn.sortingLayerName = Layer;
        drawn.sortingOrder = Order;
    }

    public void Tick(float deltaTime)
    {
        if (_released || _visual == null) return;
        _age += deltaTime;
        Vector3 local = _visual.localPosition;
        local.y = _restY + Mathf.Sin(_age * 2f * Mathf.PI / BobPeriod) * BobHeight;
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
