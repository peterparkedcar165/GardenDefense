using System.Collections.Generic;
using UnityEngine;

// the shield in flight during Acorn Knight's skill. straight line to a fixed, already clamped
// landing point, no piercing. whatever it touches first, or the landing point itself if it
// touches nothing, is where the shield comes to rest and spawns AcornKnightShield. every insect
// it strikes takes its damage here and the Knight's stun (onHit)
public class ShieldThrowProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SkillDamage, DamageTag.Projectile, DamageTag.SingleTarget };

    private Vector3 landPosition;
    private System.Action<Insect> onHit;
    private System.Action<Vector3, Insect> onLanded;
    private bool _landed;

    // Ricochet Buckler (skill tree 10b, Tommy 2026-11-30): after its first insect it flies on to up
    // to bounces more, each the nearest one not yet struck within bounceRange and in sight, striking
    // each the same, then comes down in front of whichever it struck is farthest along the path
    // (flying back to it when that isn't the last one)
    private int bounces;
    private float bounceRange;
    private readonly List<Insect> struck = new List<Insect>();
    private Insect chasing;
    // flying to an insect instead of along its line, and whether that is the one it comes down at
    private bool homing, landing;

    public void Initialize(Vector3 landPosition, float damage, DamageType damageType, ElementalType elementalType, float speed, Plant source,
        System.Action<Insect> onHit, System.Action<Vector3, Insect> onLanded, int bounces = 0, float bounceRange = 0f)
    {
        this.landPosition = landPosition;
        this.onHit = onHit;
        this.onLanded = onLanded;
        this.bounces = Mathf.Max(0, bounces);
        this.bounceRange = bounceRange;
        direction = (landPosition - transform.position).normalized;
        projectileDamage = damage;
        projectileSpeed = speed;
        piercing = 0;
        this.damageType = damageType;
        this.elementalType = elementalType;
        maxRange = Vector3.Distance(transform.position, landPosition);
        this.source = source;
        spawnPosition = transform.position;
        FaceFlight();
    }

    // the shield art is drawn flying left, so a flight to the right mirrors it
    private void FaceFlight()
    {
        SpriteRenderer sr = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (sr != null) sr.flipX = direction.x > 0f;
    }

    // how far short of an obstacle the shield comes down, so it rests in front of it rather than in it
    private const float ObstacleBackOff = 0.1f;

    protected override void Move()
    {
        if (homing)
        {
            Home();
            return;
        }
        Vector3 stepFrom = transform.position;
        transform.position += direction * projectileSpeed * Time.deltaTime;
        // line of sight (Tommy, 2026-11-27): it stops at the first obstacle in its way and lands right in front of it
        // (from low ground any obstacle or cliff, from high ground only an obstacle on high ground)
        if (source != null && LineOfSight.Blocked(stepFrom, transform.position, source.OnHighground, out Vector2 blockedAt))
        {
            Vector3 hitPoint = new Vector3(blockedAt.x, blockedAt.y, transform.position.z);
            Vector3 rest = hitPoint - direction * Mathf.Min(ObstacleBackOff, Vector3.Distance(spawnPosition, hitPoint));
            transform.position = rest;
            Land(null, rest);
            return;
        }
        if (!Tile.IsInsideGrid(transform.position) || Vector3.Distance(spawnPosition, transform.position) >= maxRange)
            Land(null, landPosition);
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        if (_landed || homing) return;
        if (other.CompareTag("Insect"))
        {
            Insect insect = other.GetComponentInParent<Insect>();
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) return;
            if (bounces <= 0)
            {
                Land(insect, transform.position);
                return;
            }
            Strike(insect);
            Bounce();
        }
    }

    // one insect struck: the throw's damage here, the Knight's stun through onHit
    private void Strike(Insect insect)
    {
        insect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);
        PlaySound(hit);
        struck.Add(insect);
        onHit?.Invoke(insect);
    }

    // on to the nearest insect not yet struck within bounceRange and in sight, while bounces are
    // left (the first insect and then bounces more); otherwise down
    private void Bounce()
    {
        if (struck.Count <= bounces)
        {
            Insect next = null;
            float best = bounceRange;
            foreach (Insect insect in Insect.allInsects)
            {
                if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || struck.Contains(insect)) continue;
                float d = Vector2.Distance(transform.position, insect.transform.position);
                if (d > best) continue;
                if (source != null && LineOfSight.Blocked(transform.position, insect.transform.position, source.OnHighground, out _)) continue;
                best = d;
                next = insect;
            }
            if (next != null)
            {
                chasing = next;
                homing = true;
                landing = false;
                return;
            }
        }
        ComeDown();
    }

    // down in front of whichever struck insect is farthest along the path now, flying to it first
    // unless it is already there; where it is when they have all died
    private void ComeDown()
    {
        Insect farthest = null;
        foreach (Insect insect in struck)
            if (insect != null && insect.IsAlive && (farthest == null || FartherAlong(insect, farthest))) farthest = insect;
        if (farthest == null)
        {
            Land(null, transform.position, true);
            return;
        }
        chasing = farthest;
        homing = true;
        landing = true;
        if (Vector2.Distance(transform.position, farthest.transform.position) < 0.05f) Land(farthest, transform.position, true);
    }

    // a further along its path than b, as First targeting reads it: a later waypoint, or the same
    // one closer to it
    private static bool FartherAlong(Insect a, Insect b)
    {
        if (a.currentWaypointIndex != b.currentWaypointIndex) return a.currentWaypointIndex > b.currentWaypointIndex;
        Transform wa = a.GetCurrentWaypoint(), wb = b.GetCurrentWaypoint();
        return wa != null && wb != null
            && Vector3.Distance(a.transform.position, wa.position) < Vector3.Distance(b.transform.position, wb.position);
    }

    // the flight to an insect, following it as it walks; one that dies on the way is given up for
    // the next, or, on the way down, for whichever struck insect is farthest along then
    private void Home()
    {
        if (chasing == null || !chasing.IsAlive)
        {
            homing = false;
            if (landing) ComeDown();
            else Bounce();
            return;
        }
        Vector3 goal = chasing.transform.position;
        goal.z = transform.position.z;
        Vector3 to = goal - transform.position;
        float step = projectileSpeed * Time.deltaTime;
        if (to.magnitude <= step)
        {
            transform.position = goal;
            homing = false;
            if (landing) Land(chasing, goal, true);
            else
            {
                Strike(chasing);
                Bounce();
            }
            return;
        }
        direction = to.normalized;
        transform.position += direction * step;
        FaceFlight();
    }

    // alreadyStruck: the insect it comes down at took its hit on the way (a bounce)
    private void Land(Insect hitInsect, Vector3 position, bool alreadyStruck = false)
    {
        if (_landed) return;
        _landed = true;

        if (hitInsect != null && !alreadyStruck)
        {
            hitInsect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);
            PlaySound(hit);
            onHit?.Invoke(hitInsect);
        }

        onLanded?.Invoke(position, hitInsect);
        OnBeforeDestroy();
        Destroy(gameObject);
    }
}
