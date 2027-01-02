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
    // where it comes down, the insect it struck there (null for none) and how high over the ground it is
    private System.Action<Vector3, Insect, float> onLanded;
    private bool _landed;

    // an auto throw at a flying insect (Tommy, 2026-12-28: "make sure that he can aim properly at flying insects and that his
    // shield can actually hit them"): its root goes straight along the ground to where the flyer will be, the drawn shield
    // climbs evenly to the flyer's height with its shadow under it, and it strikes the first insect it reaches both on the
    // ground and as drawn, as the other shots do. a flyer that dies on the way leaves it on its line
    private Insect flyer;
    private bool climbing;
    private float climbTo;
    private float reach;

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

    // the light round it (Tommy, 2027-01-02, BucklerFlight), and the way it flies as it is drawn, 1 long
    private BucklerFlight _light;
    public Vector2 Way => _light != null ? _light.Way : (Vector2)direction;
    // well over the ground, after a flyer
    public bool UpInTheAir => VisualHeightOffset > 0.25f;

    public void Initialize(Vector3 landPosition, float damage, DamageType damageType, ElementalType elementalType, float speed, Plant source,
        System.Action<Insect> onHit, System.Action<Vector3, Insect, float> onLanded, int bounces = 0, float bounceRange = 0f, Insect flyer = null)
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
        this.flyer = flyer;
        climbing = flyer != null;
        if (climbing) climbTo = HeightOf(flyer);
        // as wide as a throw along the ground, whose collider touches them
        CircleCollider2D body = GetComponent<CircleCollider2D>();
        reach = body != null ? body.radius : baseHitboxRadius;
        FaceFlight();
        SpriteRenderer drawn = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (drawn == null) return;
        Vector2 way = landPosition - transform.position;
        if (climbing) way.y += climbTo - VisualHeightOffset;
        _light = BucklerFlight.Out(this, drawn, way.normalized);
    }

    // how high over its ground spot a flyer's body is drawn, 0 for an insect on the ground
    private static float HeightOf(Insect insect) =>
        insect.isFlying ? Mathf.Max(0f, insect.GetAimPoint().y - insect.transform.position.y) : 0f;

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
        if (climbing)
        {
            Climb();
            return;
        }
        Vector3 stepFrom = transform.position;
        transform.position += direction * projectileSpeed * Time.deltaTime;
        if (StopAtBlocker(stepFrom)) return;
        if (!Tile.IsInsideGrid(transform.position) || Vector3.Distance(spawnPosition, transform.position) >= maxRange)
            Land(null, landPosition);
    }

    // line of sight (Tommy, 2026-11-27): it stops at the first obstacle in its way and lands right in front of it
    // (from low ground any obstacle or cliff, from high ground only an obstacle on high ground)
    private bool StopAtBlocker(Vector3 stepFrom)
    {
        if (source == null || !LineOfSight.Blocked(stepFrom, transform.position, source.OnHighground, spawnPosition, out Vector2 blockedAt)) return false;
        Vector3 hitPoint = new Vector3(blockedAt.x, blockedAt.y, transform.position.z);
        Vector3 rest = hitPoint - direction * Mathf.Min(ObstacleBackOff, Vector3.Distance(spawnPosition, hitPoint));
        transform.position = rest;
        Land(null, rest);
        return true;
    }

    // a step of a throw at a flyer. once it is higher than FliesOverHeight it flies over what would stop it, like every shot.
    // it comes down where it was headed when it struck nothing
    private void Climb()
    {
        if (flyer != null && flyer.IsAlive) climbTo = HeightOf(flyer);
        Vector3 stepFrom = transform.position;
        bool low = VisualHeightOffset <= FliesOverHeight;
        bool there = StepTo(landPosition, climbTo);
        if (low && StopAtBlocker(stepFrom)) return;
        Insect met = Met();
        if (met != null) Meet(met);
        else if (there || !Tile.IsInsideGrid(transform.position)) Land(null, landPosition);
    }

    // the insect a throw at a flyer has reached, the one it was thrown at first
    private Insect Met()
    {
        if (flyer != null && Reaches(flyer)) return flyer;
        foreach (Insect insect in Insect.allInsects)
            if (insect != null && Reaches(insect)) return insect;
        return null;
    }

    private bool Reaches(Insect insect)
    {
        if (!insect.IsAlive || insect.team == Team.Friendly) return false;
        return Vector2.Distance(transform.position, insect.transform.position) <= reach + insect.BaseHitboxRadius
            && Vector2.Distance(visual.position, insect.GetAimPoint()) <= reach + insect.VisualHitboxRadius;
    }

    // one step at the shield's speed towards a spot on the ground and a height over it, both reached at the same moment (the
    // ground and the climb or dive share its speed, as in Projectile.Move). true once it is there
    private bool StepTo(Vector3 goal, float height)
    {
        goal.z = transform.position.z;
        Vector3 to = goal - transform.position;
        float climb = height - VisualHeightOffset;
        float left = Mathf.Sqrt(to.sqrMagnitude + climb * climb);
        float step = projectileSpeed * Time.deltaTime;
        bool there = left <= step;
        float share = there ? 1f : step / left;
        if (!there && to.sqrMagnitude > 0.0001f) direction = to.normalized;
        transform.position += to * share;
        VisualHeightOffset += climb * share;
        PlaceVisualAndShadow();
        FaceFlight();
        return there;
    }

    protected override void OnTriggerEnter2D(Collider2D other)
    {
        // a throw at a flyer finds what it strikes itself (Met)
        if (_landed || homing || climbing) return;
        if (other.CompareTag("Insect"))
        {
            Insect insect = other.GetComponentInParent<Insect>();
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) return;
            Meet(insect);
        }
    }

    // the first insect it strikes: it comes down there, or bounces on with Ricochet Buckler
    private void Meet(Insect insect)
    {
        if (bounces <= 0)
        {
            Land(insect, transform.position);
            return;
        }
        Strike(insect);
        Bounce();
    }

    // one insect struck: the throw's damage here, the Knight's stun through onHit
    private void Strike(Insect insect)
    {
        Hit(insect);
        struck.Add(insect);
        onHit?.Invoke(insect);
    }

    // its light is held before the hit, which can be the insect's end
    private void Hit(Insect insect)
    {
        BodySpot on = BodyLights.Hold(insect);
        insect.Damage(projectileDamage, damageType, elementalType, source, true, HitTags);
        AcornHit.Struck(on, Way);
        _light?.Turned();
        PlaySound(hit);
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

    // the flight to an insect, following it as it walks, up to a flyer's body and back down to one on the ground; one that
    // dies on the way is given up for the next, or, on the way down, for whichever struck insect is farthest along then
    private void Home()
    {
        if (chasing == null || !chasing.IsAlive)
        {
            homing = false;
            if (landing) ComeDown();
            else Bounce();
            return;
        }
        if (!StepTo(chasing.transform.position, HeightOf(chasing))) return;
        homing = false;
        if (landing) Land(chasing, transform.position, true);
        else
        {
            Strike(chasing);
            Bounce();
        }
    }

    // alreadyStruck: the insect it comes down at took its hit on the way (a bounce)
    private void Land(Insect hitInsect, Vector3 position, bool alreadyStruck = false)
    {
        if (_landed) return;
        _landed = true;

        if (hitInsect != null && !alreadyStruck)
        {
            Hit(hitInsect);
            onHit?.Invoke(hitInsect);
        }

        _light?.Over();
        onLanded?.Invoke(position, hitInsect, VisualHeightOffset);
        OnBeforeDestroy();
        Destroy(gameObject);
    }
}
