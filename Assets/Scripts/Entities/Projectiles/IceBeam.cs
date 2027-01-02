using UnityEngine;
using System.Collections.Generic;

// Snowdrop's Ice Beam skill - a permanent child of his prefab, not something spawned/destroyed
// per shot. Snowdrop toggles it active/inactive based on whether he currently has the
// IceBeamEffect status and a target, and while active calls UpdateBeam every frame so it
// continuously rotates to track his current target and keeps its length up to date; actual
// damage is only dealt when Snowdrop's own attack cooldown fires (DealDamage), using whatever
// the beam is touching at that exact moment - so DPS still matches his attack speed, even
// though the visual itself is continuous. what it looks like is IceBeamLook's, at its own size: beamWidth
// is only what it hits
public class IceBeam : MonoBehaviour
{
    // SilentHit: the beam doesn't play the Snowdrop's hitSound, which is his projectile's (Tommy, 2026-11-29: the cold snap
    // is "for when a snowdrop lands a projectile hit"). Beam: an attack like his projectile's, so Floral Glow and Ablaze
    // go off on it too (Tommy, 2026-12-06)
    private static readonly DamageTag[] attackTags = { DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SkillDamage, DamageTag.SilentHit, DamageTag.Beam };

    // as wide as the drawn beam, 11 to 13 pixels (GD - Snowdrop Animations Prompt, a proposal; it was 0.1)
    [SerializeField] private float beamWidth = 0.2f;
    [SerializeField] private float turnSpeedDegreesPerSecond = 720f;

    // the screen shakes as it does for the Sunflower's sunray (Tommy, 2026-12-28: "the lazer, when it hits, it should have the same
    // screen shake as the sunray"), for as long as the beam can be seen on an insect, then it eases out. two beams shake no harder
    [Tooltip("how hard the view shakes, in game pixels, while the beam is on an insect (under 1: a pixel, less often). the Sunray's is 0.5")]
    [SerializeField] private float shakePixels = 0.5f;
    private int _shake;
    private bool _shaking;

    private void ShakeWhile(bool hitting)
    {
        if (hitting == _shaking) return;
        _shaking = hitting;
        if (hitting) _shake = ScreenShake.Begin(shakePixels);
        else ScreenShake.End(_shake);
    }

    private readonly List<Insect> _currentHits = new List<Insect>();
    // how far along the beam each of them is, the insect it is aimed at counting as the nearest
    private readonly List<float> _hitOrder = new List<float>();

    private IceBeamLook _look;
    // whether it has reached what it hits yet: his hits wait for it
    public bool Shows => _look == null || _look.Shows;

    // off: no target, or he can't attack. the beam is gone at once
    private void OnDisable()
    {
        _currentHits.Clear();
        ShakeWhile(false);
        if (_look != null) _look.Finish();
    }

    // snaps rotation instantly instead of smoothly turning - call once, the moment the beam
    // transitions from inactive to active, so it doesn't visibly sweep in from whatever stale
    // direction it was left facing the last time it was active
    public void SnapToTarget(Vector3 targetPosition)
    {
        Vector3 toTarget = targetPosition - transform.position;
        if (toTarget.sqrMagnitude <= 0.0001f) return;
        float angle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    // rotates smoothly toward targetPosition, re-scans along the (possibly still turning) facing direction for every hostile
    // insect within beamWidth, and resizes the visual: it stops at the first one in the way, or reaches the target otherwise.
    // call every frame while the beam is active.
    // targetHeight: how far the aim point sits above the target's feet (a flying insect's body is about 2 up).
    // pierces: his skill's max level (Tommy, 2027-01-01: "Ice Beam extends infinitely and can hit up to 3 insects.", it hit every
    // insect on its line before; 2026-12-28: "the beam will still stop at obstacles"): it runs on past them to the first obstacle
    // and hits up to mostHits of the insects it touches: target, the one it is aimed at, then the nearest ones (claude's reading)
    public void UpdateBeam(Vector3 targetPosition, float maxRange, float targetHeight = 0f, bool pierces = false, int mostHits = 1, Insect target = null)
    {
        Vector3 origin = transform.position;
        Vector3 toTarget = targetPosition - origin;
        if (toTarget.sqrMagnitude > 0.0001f)
        {
            float desiredAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            Quaternion desiredRotation = Quaternion.Euler(0f, 0f, desiredAngle);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRotation, turnSpeedDegreesPerSecond * Time.deltaTime);
        }

        Vector3 direction = transform.right;
        // it always reaches the target it is given: that one was picked by how far its edge is from him, this is measured from the
        // ball in his hands to its middle
        float range = Mathf.Max(maxRange, toTarget.magnitude);
        float clear = ClearLength(origin, direction, range, toTarget.magnitude, targetHeight);
        bool obstacle = clear < range;
        range = Mathf.Min(range, clear);
        if (pierces) range = Mathf.Min(range, LineOfSight.MaxDistance);

        // every hostile insect within beamWidth of the beam's CURRENT facing line - may not be
        // the same insects the beam was aimed at a moment ago if it's still mid-turn, which is
        // correct: it only hits what it's actually touching. unless it pierces, only the nearest one
        // along the line matters: it is tracked as the scan goes (this runs every frame, and a new
        // list plus a sort every frame only ever used its first entry)
        _currentHits.Clear();
        _hitOrder.Clear();
        Insect first = null;
        float firstAlong = float.MaxValue;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) continue;
            // GetAimPoint(), not transform.position - a flying/levitating insect's visual sits
            // well above its logical root position, and the beam rotates to aim at that same
            // visual point (see Snowdrop.Update), so the hit-scan has to measure insects the
            // same way or it'll aim at one position and scan for hits around a different one
            Vector3 toInsect = insect.GetAimPoint() - origin;
            float along = Vector3.Dot(toInsect, direction);
            if (along < 0f || along > range) continue;
            float perp = (toInsect - direction * along).magnitude;
            // one that pierces hits every body it touches, as a projectile would: it is aimed at its target's middle, so the
            // middles of the ones behind are hardly ever right on its line (Tommy, 2026-12-28: "not properly hitting insects behind
            // its main target"). one that doesn't still only stops at an insect whose middle is in its way
            if (perp > beamWidth * 0.5f + (pierces ? insect.VisualHitboxRadius : 0f)) continue;
            if (pierces) AddHit(insect, insect == target ? -1f : along, mostHits);
            else if (along < firstAlong)
            {
                firstAlong = along;
                first = insect;
            }
        }

        if (first != null) _currentHits.Add(first);

        // it stops on the first insect in its path. with nothing on the line it reaches to the
        // target, never past range - not blindly out to maxRange, since maxRange can now be
        // unlimited (Path2 max removes the cap entirely) and a literal infinite-length sprite
        // would break the visual. a piercing one runs its whole range: to an obstacle, or LineOfSight.MaxDistance (40 tiles),
        // past every map's edge
        float beamLength = pierces ? range : first != null ? firstAlong : Mathf.Min(range, toTarget.magnitude);

        if (_look == null) _look = IceBeamLook.Create(_owner);
        // what it hits is seen on every insect, and on the obstacle it stops at if that is what stops it
        if (_look != null) _look.Shine(origin, direction, beamLength, _currentHits, obstacle && beamLength >= range && (pierces || first == null));
        ShakeWhile(Shows && _currentHits.Count > 0);
    }

    // keeps the first mostHits of them, the nearest first
    private void AddHit(Insect insect, float order, int mostHits)
    {
        int at = _hitOrder.Count;
        while (at > 0 && _hitOrder[at - 1] > order) at--;
        if (at >= mostHits) return;
        _currentHits.Insert(at, insect);
        _hitOrder.Insert(at, order);
        if (_currentHits.Count <= mostHits) return;
        _currentHits.RemoveAt(mostHits);
        _hitOrder.RemoveAt(mostHits);
    }

    // line of sight (Tommy, 2026-11-27): the beam stops at the first obstacle in its way, like his shots (from low
    // ground an obstacle there or a cliff, from high ground only an obstacle on high ground or a decoration tier's
    // cliff). it rises in a straight line
    // from him to the target's body, so it runs over the ground toward the target's feet, and the part of it higher
    // than Projectile.FliesOverHeight (on its way up to a flying insect) passes over them all. past the target it runs on at
    // the target's height: over the ground beyond its feet, or over everything past a flyer. there it counts as coming from the
    // ground the target stands on, not from his: from high ground at an insect on low ground, it stops at the first obstacle or
    // cliff behind that insect (Tommy, 2026-12-28), as the leaf arrow does after a hit. gives how far along
    // the beam it reaches. on the ground it runs from his tile's middle, where he looks from, not from the ball in his hands, so
    // it is never stopped short of an insect he sees
    private Plant _owner;
    private float ClearLength(Vector3 origin, Vector3 direction, float range, float targetDistance, float targetHeight)
    {
        if (_owner == null) _owner = GetComponentInParent<Plant>();
        if (_owner == null || targetDistance < 0.0001f) return range;
        float length = Mathf.Min(range, LineOfSight.MaxDistance);
        bool high = _owner.OnHighground;
        bool fliesOver = targetHeight > Projectile.FliesOverHeight;

        // up to the target: the beam's height at a point is targetHeight times how far along to the target it is
        float rise = Mathf.Min(length, targetDistance);
        if (fliesOver) rise = Mathf.Min(rise, targetDistance * Projectile.FliesOverHeight / targetHeight);
        if (rise <= 0f) return range;
        Vector2 ground = _owner.transform.position;
        Vector2 targetFeet = (Vector2)(origin + direction * targetDistance) - Vector2.up * targetHeight;
        Vector2 groundEnd = Vector2.Lerp(ground, targetFeet, rise / targetDistance);
        if (LineOfSight.Blocked(ground, groundEnd, high, out Vector2 at))
        {
            float groundLength = Vector2.Distance(ground, groundEnd);
            return groundLength > 0.0001f ? rise * Vector2.Distance(ground, at) / groundLength : 0f;
        }

        // past it, level
        if (fliesOver || length <= targetDistance) return range;
        Vector2 feet = groundEnd;
        Vector2 far = feet + (Vector2)direction * (length - targetDistance);
        return LineOfSight.Blocked(feet, far, LineOfSight.HighAt(feet), out at) ? targetDistance + Vector2.Distance(feet, at) : range;
    }

    // damages whatever the beam is touching right now (as of the most recent UpdateBeam call) -
    // called once per actual attack, not every frame
    public void DealDamage(float damage, DamageType damageType, ElementalType elementalType, Snowdrop source)
    {
        foreach (Insect insect in _currentHits)
        {
            if (insect == null || !insect.IsAlive) continue;
            insect.Damage(damage, damageType, elementalType, source, true, attackTags);
            if (insect.IsAlive) source.OnIceAttackHit(insect);
        }
    }
}
