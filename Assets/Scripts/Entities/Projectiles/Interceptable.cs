using System.Collections.Generic;
using UnityEngine;

// an insect's projectile the dandelion's intercept can catch and send back (Tommy, 2026-12-04, his apprentice wizard kit):
// the wood ant's acid spray and the bombardier beetle's fire bomb. each one is in Interceptable.live while it flies
public interface IInterceptable
{
    // where it is over the ground
    Vector3 GroundPosition { get; }
    // where it is drawn
    Vector3 DrawnPosition { get; }
    // its own sprite (not its shadow), which glows once he caught it (HeldShot) and his hold beam goes to
    SpriteRenderer Drawn { get; }
    // still on its way to a plant, not caught and not landed yet
    bool CanBeCaught { get; }
    // how far it still is from where it is going, over the ground: he only catches it within his catch distance (Tommy,
    // 2026-12-04: at most 1 tile from its target; it was at least halfway)
    float DistanceToTarget { get; }
    // the insect that shot it, which he faces while he holds it (Tommy, 2026-12-05), or null
    Insect Sender { get; }
    void Catch(ReturnedShot shot);
}

public static class Interceptable
{
    public static readonly List<IInterceptable> live = new List<IInterceptable>();
}

// a caught projectile on its way back (Tommy, 2026-12-04): it is the dandelion's now, its damage raised by his magic power
// (each point +1%), with its own effects. it is a Projectile, Single Target or AoE (a bomb's splash), Counter and Passive
// Damage hit that can crit, in its own element; at his passive's level 5 (its max level bonus, Tommy 2026-12-05) it is an
// Attack too, and the insect it lands on is where his usual Wind chains start (Dandelion.ChainFrom). it
// waits where it was caught for Pause seconds while he aims it (Tommy, 2026-12-04: he charges his wand), then flies back at
// the insect that shot it, or if that one died meanwhile at his own target (AimAt). if the one it flies at dies on the
// way, or he had no target, it keeps on to the first insect it meets, or bursts where it was headed
public class ReturnedShot
{
    private static readonly DamageTag[] SingleTags = { DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.Counter, DamageTag.PassiveDamage };
    private static readonly DamageTag[] SingleAttackTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.Counter, DamageTag.PassiveDamage };
    private static readonly DamageTag[] SplashTags = { DamageTag.Projectile, DamageTag.AoE, DamageTag.Counter, DamageTag.PassiveDamage };
    private static readonly DamageTag[] SplashAttackTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.AoE, DamageTag.Counter, DamageTag.PassiveDamage };

    public readonly Dandelion by;
    // how he catches, holds and throws it (his DandelionData's numbers)
    public readonly InterceptMotion motion;
    public float pause => motion.hold;
    // its speed on the way back, times its own
    public float ThrowSpeed => motion.throwSpeed;
    public readonly float multiplier;
    public readonly bool isAttack;
    private float _pauseLeft;

    public ReturnedShot(Dandelion by, float multiplier, bool isAttack, InterceptMotion motion)
    {
        this.by = by;
        this.multiplier = multiplier;
        this.isAttack = isAttack;
        this.motion = motion;
        _pauseLeft = motion.hold;
    }

    // the time a held projectile gets this frame: none while he is Frozen Solid (Tommy, 2026-12-10: what he holds is kept,
    // and doesn't move, until he thaws)
    public float Clock(float deltaTime) => by != null && by.IsFrozenSolid ? 0f : deltaTime;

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

    // one hit of it on an insect: its own damage, type and element. splash: the bomb's burst round the one it hit. false when
    // it missed (it can once it is an Attack), so it leaves nothing on that one
    public bool Hit(Insect insect, float damage, DamageType damageType, ElementalType elementalType, bool splash)
    {
        if (insect == null || !insect.IsAlive) return false;
        DamageTag[] tags = splash ? (isAttack ? SplashAttackTags : SplashTags) : (isAttack ? SingleAttackTags : SingleTags);
        float dealt = damage * multiplier;
        // it can always crit (Tommy, 2026-12-04)
        if (by != null) return insect.Damage(dealt, damageType, elementalType, by, true, tags);
        insect.Damage(dealt, damageType, elementalType, tags);
        return true;
    }

    // where it ends, hit or not: the same sparkles as where he caught it (Tommy, 2026-12-04; wind glints until 2027-01-01). the
    // insects' projectiles have no landing particles of their own to play with it
    public void Burst(Vector3 at)
    {
        if (by != null) DandelionLights.Burst((Vector2)at * GlowArt.PixelsPerTile, by);
    }

    // once it is an Attack (his passive's level 5) the one it hit is where his usual Wind chains start (only its own hit is in its element)
    public void ChainFrom(Insect insect)
    {
        if (!isAttack || by == null || !by.IsAlive || insect == null) return;
        by.ChainFrom(insect);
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

// the numbers of a catch and its throw, from his DandelionData (the Intercept Motion page edits them)
public struct InterceptMotion
{
    public float hold, slowShare, stillShare, lowestSpeed, brakeShape, throwShape, throwSpeed, pullToward, circle;
    public bool followWand;
    public float followLag, followDistance, followSize;

    public static InterceptMotion From(DandelionData d) => new InterceptMotion
    {
        hold = Mathf.Max(0.05f, d != null ? d.interceptPause : 1f),
        slowShare = Mathf.Clamp(d != null ? d.interceptSlowShare : 0.45f, 0f, 0.95f),
        stillShare = Mathf.Clamp(d != null ? d.interceptStillShare : 0.1f, 0f, 0.95f),
        lowestSpeed = Mathf.Clamp01(d != null ? d.interceptLowestSpeed : 0f),
        brakeShape = Mathf.Max(0.1f, d != null ? d.interceptBrakeShape : 1f),
        throwShape = Mathf.Max(0.1f, d != null ? d.interceptThrowShape : 1f),
        throwSpeed = Mathf.Max(0.1f, d != null ? d.interceptThrowSpeed : 1f),
        pullToward = Mathf.Clamp01(d != null ? d.interceptPullToward : 0f),
        circle = Mathf.Clamp01(d != null ? d.interceptCircle : 0f),
        followWand = d == null || d.interceptFollowWand,
        followLag = Mathf.Max(0.01f, d != null ? d.interceptFollowLag : 0.6f),
        followDistance = Mathf.Clamp01(d != null ? d.interceptFollowDistance : 0.2f),
        followSize = Mathf.Max(0f, d != null ? d.interceptFollowSize : 2.85f),
    };
}

// a projectile while the dandelion holds it (Tommy, 2026-12-04: "it must continue moving", "continue on forward, same
// velocity that it had, but it would essentially stop at some point, as if the dandelion was pulling it in towards him,
// and then throw it back towards the shooter"; then "it should never stop"). over his hold it keeps flying the way it was,
// as fast as it was, slowing down (slow share of the hold, brake shape: v = low + (caught - low) x (1 - p)^shape, low being
// lowest speed x its caught speed, turning towards him by pull toward), then for the still share either hangs still (low
// 0) or keeps moving at its lowest speed, turning round in a curve on his side until it faces the one it goes back to,
// then speeds up towards that one (the shooter, or his own target if the shooter died: the same pick ReturnedShot.AimAt
// makes as it's let go; v = low + (throw - low) x p^throw shape), reaching the throw speed as he lets it go, so the throw
// carries straight on. circle (Tommy: "how much the projectile circles around the dandelion") steers its carrying on round
// him instead of straight: its way leans from where it was going to across the line to him, the way it was already
// passing him, by circle (eased in over the first quarter of the slowing), at its own speed, so it swings round him. its height stays where it was caught. drawn over every plant and insect
// meanwhile (the air layer his beams use, above his hold beam); Release puts it back on its own layer
public class InterceptPull
{
    private const string Layer = "Non-Colliders_Air";
    private const int Order = 3;

    private readonly Transform _root;
    private readonly SpriteRenderer _drawn;
    private readonly ReturnedShot _shot;
    private readonly Insect _shooter;
    private readonly Vector2 _caughtVelocity;
    private readonly InterceptMotion _m;
    private readonly float _throwSpeed;
    private readonly int _layer, _order;
    private Vector3 _aim, _centre;
    private float _age, _heading;
    // which way it turns round at its lowest speed: +1 to its left, -1 to its right, 0 not chosen yet
    private float _turn;
    // which way it swings round him with circle above 0: +1 round to its left, -1 to its right, 0 not chosen yet
    private float _swing;
    private bool _released;
    // following his wand: where its drawn middle aims for is the wand's point as it was at the catch, plus the wand's
    // movement since (times the swing size), plus as much of its catch offset from the wand as it keeps (keeps its distance)
    private bool _following;
    private Vector3 _tipAtCatch, _offsetAtCatch;
    private Vector2 _followVelocity;

    // root: the projectile's ground position; velocity: how it was moving over the ground when caught; speed: its own
    // speed, times the throw speed for the throw
    public InterceptPull(Transform root, SpriteRenderer drawn, ReturnedShot shot, Insect shooter, Vector2 velocity, float speed)
    {
        _root = root;
        _drawn = drawn;
        _shot = shot;
        _shooter = shooter;
        _caughtVelocity = velocity;
        _m = shot != null ? shot.motion : InterceptMotion.From(null);
        _throwSpeed = Mathf.Max(0f, speed) * _m.throwSpeed;
        _aim = root != null ? root.position : Vector3.zero;
        _centre = _aim;
        Dandelion by = shot != null ? shot.by : null;
        if (_m.followWand && by != null && root != null)
        {
            _following = true;
            _tipAtCatch = by.WandTip;
            Vector3 drawnAt = drawn != null ? drawn.transform.position : root.position;
            _offsetAtCatch = drawnAt - _tipAtCatch;
            _followVelocity = velocity;
        }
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
        if (_following && FollowWand(deltaTime)) return;
        // the speed at the middle of this frame, so the distance it covers follows the curve closely
        float mid = (_age + deltaTime * 0.5f) / _m.hold;
        _age += deltaTime;
        _aim = AimPoint();
        Dandelion by = _shot != null ? _shot.by : null;
        if (by != null) _centre = by.transform.position;

        Vector2 velocity = Vector2.zero;
        float slowEnd = _m.slowShare, throwStart = Mathf.Min(0.99f, _m.slowShare + _m.stillShare);
        float caught = _caughtVelocity.magnitude, low = caught * _m.lowestSpeed;
        Vector2 toward = (Vector2)(_aim - _root.position);
        if (mid < slowEnd)
        {
            float p = mid / Mathf.Max(0.0001f, slowEnd);
            float speed = low + (caught - low) * Mathf.Pow(1f - p, _m.brakeShape);
            Vector2 way = _caughtVelocity.sqrMagnitude > 0.0001f ? _caughtVelocity.normalized : Vector2.zero;
            Vector2 toHim = (Vector2)(_centre - _root.position);
            if (_m.pullToward > 0f && toHim.sqrMagnitude > 0.0001f)
                way = Vector2.Lerp(way, toHim.normalized, _m.pullToward * p).normalized;
            if (_m.circle > 0f && toHim.sqrMagnitude > 0.0001f)
            {
                // across the line to him, the way it was already passing him
                if (_swing == 0f) _swing = toHim.x * _caughtVelocity.y - toHim.y * _caughtVelocity.x <= 0f ? 1f : -1f;
                Vector2 round = _swing > 0f ? new Vector2(toHim.y, -toHim.x) : new Vector2(-toHim.y, toHim.x);
                way = Vector2.Lerp(way, round.normalized, _m.circle * Mathf.Min(1f, p / 0.25f)).normalized;
            }
            velocity = way * speed;
            if (way.sqrMagnitude > 0.0001f) _heading = Mathf.Atan2(way.y, way.x);
        }
        else if (mid < throwStart)
        {
            // still, or turning round at its lowest speed, on his side, to face the one it goes back to by the throw
            if (low > 0f && toward.sqrMagnitude > 0.0001f)
            {
                if (_turn == 0f)
                {
                    Vector2 facing = new Vector2(Mathf.Cos(_heading), Mathf.Sin(_heading));
                    Vector2 side = (Vector2)(_centre - _root.position);
                    if (side.sqrMagnitude < 0.0001f) side = toward;
                    _turn = facing.x * side.y - facing.y * side.x >= 0f ? 1f : -1f;
                }
                float want = Mathf.Atan2(toward.y, toward.x);
                float left = Mathf.Repeat(_turn * (want - _heading), 2f * Mathf.PI);
                // a hair past it the other way: settle back rather than go round again
                if (left > 2f * Mathf.PI - 0.3f) left -= 2f * Mathf.PI;
                float timeLeft = Mathf.Max(deltaTime, (throwStart - mid) * _m.hold + deltaTime * 0.5f);
                _heading += _turn * left * Mathf.Min(1f, deltaTime / timeLeft);
                velocity = new Vector2(Mathf.Cos(_heading), Mathf.Sin(_heading)) * low;
            }
        }
        else
        {
            float p = Mathf.Clamp01((mid - throwStart) / Mathf.Max(0.01f, 1f - throwStart));
            if (toward.sqrMagnitude > 0.0001f)
            {
                velocity = toward.normalized * (low + (_throwSpeed - low) * Mathf.Pow(p, _m.throwShape));
                _heading = Mathf.Atan2(toward.y, toward.x);
            }
        }
        _root.position += (Vector3)(velocity * deltaTime);
    }

    // the hold following his wand's point (Tommy, 2026-12-05): its drawn middle chases where the wand's movement says it
    // should be, smoothed by the lag (so it trails a little behind, and carries on at first with the speed it was caught
    // at); its ground position moves with it, its height kept. false once he's gone, so the other motion carries on
    private bool FollowWand(float deltaTime)
    {
        Dandelion by = _shot != null ? _shot.by : null;
        if (by == null || !by.IsAlive) { _following = false; return false; }
        _age += deltaTime;
        Vector3 tip = by.WandTip;
        Vector3 want = _tipAtCatch + (tip - _tipAtCatch) * _m.followSize + _offsetAtCatch * _m.followDistance;
        Vector3 lift = _drawn != null ? _drawn.transform.position - _root.position : Vector3.zero;
        Vector2 at = _root.position;
        Vector2 to = (Vector2)(want - lift);
        Vector2 next = Vector2.SmoothDamp(at, to, ref _followVelocity, _m.followLag, Mathf.Infinity, deltaTime);
        _root.position = new Vector3(next.x, next.y, _root.position.z);
        if (_followVelocity.sqrMagnitude > 0.0001f) _heading = Mathf.Atan2(_followVelocity.y, _followVelocity.x);
        return true;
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
