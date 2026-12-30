using UnityEngine;

// the leaf arrow (Tommy, 2026-12-08, GD - Leaf Ranger Rework Prompt). in his base kit it pierces like any other
// piercing shot: straight on through insects until its Piercing is used up, damage halved from the 2nd hit. with Plant
// Growth 10.1 (Leaping Arrows) its Piercing bounces from insect to insect instead; with 10.2 (Ricochet) it glances off an
// obstacle or a cliff it would break on. its ground follows it: after a hit it counts as on the ground of the insect it
// hit, so once it has hit one on low ground, low obstacles and the cliffs stop it (or it ricochets off them). its range
// and Long Shot measure its whole path, every bounce and ricochet included
public class LeafArrowProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    // Leaping Arrows: the bounce chain, same feel as NeriumOleanderProjectile - minus its sprout mechanic, and minus its
    // Path1-max "can rebounce onto an already-hit target" exception: this one never revisits an insect it's already hit
    // (it only searches among insects _alreadyHit doesn't contain). "piercing" is reused directly as the bounce counter
    // (how many extra targets beyond the first it can still redirect to). detection goes through the base class's normal
    // Base+Visual dual check; only what happens after a hit (OnAfterHit) differs
    private const float BounceHitPause = 0.05f;
    private float pauseTimer = 0f;
    private bool awaitingRetarget = false;
    private bool hasBounced = false;
    private bool leaping;
    private float bounceRadius = 2.5f;
    private float bounceSpeedMultiplier = 0.66f;

    // Ricochet: it is put this far out of the blocker along its way out, and every ricochet counts at least this much on
    // its path, so an arrow wedged in a corner still reaches its range and ends (Claude's pick, proposal)
    private bool ricochet;
    private const float RicochetClearance = 2f / LightMask.PixelsPerUnit;
    private const float RicochetMinTravel = 0.1f;
    private const int RicochetClearSteps = 4;

    // Long Shot (his attack's max level bonus): extra damage a tile travelled, up to the cap; 0 a tile without it
    private float longShotPerTile;
    private float longShotCap;

    // the ground it counts as on (its plant's at the start, then the last hit insect's), and how far it has gone in all
    private bool onHigh;
    private float travelled;
    private Vector3 lastPos;

    // set by the Leaf Ranger right after Initialize(), from his Plant Growth unlocks and his data (nobody shoots it now)
    public void SetUp(bool leapingArrows, float radius, float speedMultiplier, bool ricochets, float longShotPerTile, float longShotCap)
    {
        leaping = leapingArrows;
        bounceRadius = radius;
        bounceSpeedMultiplier = speedMultiplier;
        ricochet = ricochets;
        this.longShotPerTile = longShotPerTile;
        this.longShotCap = longShotCap;
    }

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        onHigh = source != null && source.OnHighground;
        travelled = 0f;
        lastPos = transform.position;
    }

    // it flies straight where it was aimed, ahead of its insect (Tommy, 2026-12-24: movement predicted rather than homing; the
    // leaf assassin and each Leaping Arrows bounce aim with Insect.InterceptFor), its insect only lifting it to a flyer's height
    protected override bool Homes => false;

    protected override bool ShotFromHigh => onHigh;
    protected override float RangeTravelled => travelled;

    protected override void OnBaseMoved()
    {
        travelled += Vector3.Distance(lastPos, transform.position);
        lastPos = transform.position;
    }

    protected override void Move()
    {
        // Leaping Arrows: freezes the arrow in place at the point of impact; the actual retarget (and the
        // destroy-if-nothing-found fallback) happens once the pause elapses, same as Oleander. base.Move() (and
        // therefore HandleInsectHits()) simply doesn't run while paused, so no new hit can register mid-freeze
        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            if (pauseTimer <= 0f && awaitingRetarget)
            {
                awaitingRetarget = false;
                if (!RetargetNextBounce())
                {
                    OnBeforeDestroy();
                    Destroy(gameObject);
                }
            }
            return;
        }

        base.Move();

        // sprite art faces left by default (angle 180), same convention as SunflowerProjectile/
        // SnowdropProjectile - the rotation needed to point it along the current heading is the
        // heading's own angle minus that 180 offset. only Visual rotates - Base stays unrotated
        // so Shadow (also a child of Base) doesn't spin along with it. reads VisualHeading (not
        // "direction") so the sprite tilts up/down while climbing or diving toward a flying
        // target instead of staying flat
        Vector3 heading = VisualHeading;
        float angle = Mathf.Atan2(heading.y, heading.x) * Mathf.Rad2Deg;
        visual.rotation = Quaternion.Euler(0f, 0f, angle - 180f);
    }

    // Ricochet (Plant Growth 10.2, Tommy 2026-12-08): instead of breaking on an obstacle or a cliff it glances off it, the
    // angle out equal to the angle in (mirrored round the surface's way out, read from the blocker's pixels around the
    // spot). no hit: no damage, no Piercing used, no hit sounds, only its break sparks. it drops the insect it was aimed at
    // and keeps its speed and height, and goes on until its Piercing hits are used (no ricochet cap) or its whole path
    // reaches its range
    protected override void OnBlocked()
    {
        if (!ricochet)
        {
            base.OnBlocked();
            return;
        }
        Vector2 at = transform.position;
        Vector2 from = lastPos;
        travelled += Vector2.Distance(from, at) + RicochetMinTravel;
        Vector2 d = ((Vector2)direction).normalized;
        Vector2 n = LineOfSight.SurfaceNormal(at, d, onHigh, from);
        Vector2 r = d - 2f * Vector2.Dot(d, n) * n;
        // never on into the blocker: straight back when the mirror wouldn't leave it
        if (Vector2.Dot(r, n) <= 0.01f) r = -d;
        direction = new Vector3(r.x, r.y, 0f).normalized;

        // just outside the blocker along its way out, a little farther while that spot is still in it
        Vector2 p = at + n * RicochetClearance;
        for (int i = 0; i < RicochetClearSteps && LineOfSight.StopsAt(p, onHigh, from); i++) p += n * RicochetClearance;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
        lastPos = transform.position;

        trackedTarget = null;
        trackedInsect = null;
        PlaceVisualAndShadow();
        PlayHitParticles();
    }

    protected override void OnHit(Insect insect)
    {
        float damage = projectileDamage;
        // Long Shot: its whole path so far, a tile a world unit
        if (longShotPerTile > 0f) damage *= 1f + Mathf.Min(longShotCap, longShotPerTile * travelled);
        insect.Damage(damage, damageType, elementalType, source, true, HitTags);
        PlaySound(hit);
        // from now on it counts as on the ground of the insect it hit (Tommy, 2026-12-08: all his arrows)
        onHigh = LineOfSight.HighAt(insect.transform.position);
    }

    // with Leaping Arrows, called after every hit (not just once piercing/bounces run out) - redirects toward the
    // nearest un-hit target as long as any bounces remain, instead of the base class's default "just keep flying
    // straight until piercing runs out, then destroy" (which it does without them)
    protected override void OnAfterHit(Insect insect)
    {
        if (!leaping)
        {
            base.OnAfterHit(insect);
            return;
        }
        if (piercing > 0)
        {
            piercing--;
            // slows to bounceSpeedMultiplier of the ORIGINAL speed starting on the first bounce -
            // applied once (not re-multiplied on every later bounce too, which would compound
            // into a crawl)
            if (!hasBounced)
            {
                hasBounced = true;
                projectileSpeed *= bounceSpeedMultiplier;
            }
            pauseTimer = BounceHitPause;
            awaitingRetarget = true;
            return;
        }
        OnBeforeDestroy();
        Destroy(gameObject);
    }

    // nearest live, un-hit, hostile insect within bounceRadius that the arrow can see from where it is, on the ground it
    // counts as on (so a bounce never aims into a cliff; Claude's pick, proposal) - returns false (nothing redirected)
    // once none remain, so the caller destroys the arrow instead
    private bool RetargetNextBounce()
    {
        Insect nearest = null;
        float nearestDist = bounceRadius;
        foreach (Insect i in Insect.allInsects)
        {
            if (i == null || !i.IsAlive || i.team == Team.Friendly) continue;
            if (_alreadyHit.Contains(i)) continue;

            // bounceRadius is the hypotenuse of a right triangle whose two legs are the
            // ground-plane distance to this candidate and however high it's currently flying -
            // NOT a plain Vector3.Distance to its elevated GetAimPoint(), which would fold
            // height straight into the same axis ground-plane lane position already uses
            // (wrongly treating "2 lanes over" and "2 units up" as the same kind of distance)
            float groundDist = Vector3.Distance(transform.position, i.transform.position);
            float height = i.GetAimPoint().y - i.transform.position.y;
            float dist = Mathf.Sqrt(groundDist * groundDist + height * height);
            if (dist >= nearestDist) continue;
            if (!LineOfSight.SeesBetween(transform.position, VisualHeightOffset, i.transform.position, height, onHigh)) continue;
            nearestDist = dist;
            nearest = i;
        }
        if (nearest == null) return false;

        // straight at where the next insect will be when the arrow, now at its bounce speed, gets there
        trackedTarget = nearest.gameObject;
        trackedInsect = nearest;
        Vector3 lead = nearest.InterceptFor(transform.position, projectileSpeed * speedMultiplier) - transform.position;
        lead.z = 0f;
        direction = lead.sqrMagnitude > 0.000001f ? lead.normalized : (nearest.transform.position - transform.position).normalized;
        return true;
    }
}
