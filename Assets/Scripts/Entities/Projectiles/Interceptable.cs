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
    // still on its way to a plant, not caught and not landed yet, and at least MinProgress of the way from its shooter to
    // its target (Tommy, 2026-12-04: the catch is at least halfway)
    bool CanBeCaught { get; }
    void Catch(ReturnedShot shot);
}

public static class Interceptable
{
    public const float MinProgress = 0.5f;
    public static readonly List<IInterceptable> live = new List<IInterceptable>();
}

// a caught projectile on its way back (Tommy, 2026-12-04): it is the dandelion's now, its damage raised by his magic power
// (each point +1%), with the projectile's own damage tags and its own effects, plus Counter. before his passive's level 5 it
// isn't an attack, so Attack is taken off; at level 5 it is one (on hit effects, crits) and chains like his attack. it
// waits where it was caught for Pause seconds, then flies back at the insect that shot it; if that one died, it keeps on
// to the first insect it meets, or bursts where the shooter died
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
