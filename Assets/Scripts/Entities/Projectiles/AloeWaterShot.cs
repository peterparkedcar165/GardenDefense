using UnityEngine;
using System.Collections.Generic;

// one shot of the aloe vera's water gun (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt): flies straight and fast
// at its target, no arc and no hover. on an insect it deals her shot damage, on a plant or friendly minion it heals.
// either way it leaves or grows her puddle where the target stands (AloePuddle). a shot whose target dies flies on to
// where it was and makes its puddle there. made in code, with a placeholder streak (AloeArt).
// she is a Shooter (Tommy, 2026-12-11), so like every Shooter's projectile it crashes into the first blocker on its way
// (LineOfSight.Blocked, from her ground) and is gone, no hit and no puddle, unless it has climbed past
// Projectile.FliesOverHeight on its way up to a flyer. its root moves on the ground, its visual at the shot's height.
// any hostile insect it meets on the way takes it, whatever it was aimed at, a heal for a plant included (Tommy,
// 2026-12-11): the same two part check as every projectile (Projectile.HandleInsectHits), the ground positions within
// both hitboxes and the shot's height within reach of the insect's body, so a low shot passes under a flyer. that
// insect takes her shot damage and gets the puddle
public class AloeWaterShot : MonoBehaviour
{
    private static readonly DamageTag[] ShotTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget };

    // hidden passive kept from her old droplet: a heal cuts a plant's Scorch short, by this share of Scorch's own
    // duration a shot (a five shot volley about the old droplet's third)
    private const float ScorchCutPerShot = 0.07f;
    // close enough to count as landed
    private const float LandDistance = 0.08f;
    // the height it leaves her at, and a plant's body height it aims at
    private const float MuzzleHeight = 0.3f;
    private const float PlantBodyHeight = 0.25f;

    private AloeVera source;
    private AloeVeraData data;
    private Entity target;
    private bool heal;
    private float amount;
    private float damage;
    private float missingHealthShare;
    private float baseHitbox;
    private float visualHitbox;
    private DamageType damageType;
    private ElementalType elementalType;
    private float speed;
    private bool fromHigh;
    private bool stopsAtBlockers;
    // where the target stands, and how high its body is above that, followed while it lives
    private Vector3 feet;
    private float targetHeight;
    private float height;
    private Transform visual;
    private SpriteRenderer sr;

    // heal: heals the target by amount (plus missingHealthShare of its missing health), else damages it by amount.
    // damage: what an insect that catches it on the way takes
    public static void Fire(AloeVera source, Entity target, bool heal, float amount, float missingHealthShare, float damage)
    {
        if (source == null || target == null) return;
        GameObject go = new GameObject("AloeWaterShot");
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        if (ignore >= 0) go.layer = ignore;
        go.transform.position = source.transform.position;
        AloeWaterShot shot = go.AddComponent<AloeWaterShot>();
        shot.source = source;
        shot.data = source.data as AloeVeraData;
        shot.target = target;
        shot.heal = heal;
        shot.amount = amount;
        shot.missingHealthShare = missingHealthShare;
        shot.damage = damage;
        shot.baseHitbox = source.data != null ? source.data.baseProjectileHitboxRadius : 0.1f;
        shot.visualHitbox = source.data != null ? source.data.baseProjectileVisualHitboxRadius : 0.1f;
        shot.damageType = source.damageType;
        shot.elementalType = source.elementalType;
        shot.speed = Mathf.Max(1f, source.projectileSpeed);
        shot.fromHigh = source.OnHighground;
        shot.stopsAtBlockers = source.NeedsLineOfSight;
        shot.height = MuzzleHeight;

        GameObject vis = new GameObject("Visual");
        vis.transform.SetParent(go.transform, false);
        vis.transform.localPosition = new Vector3(0f, MuzzleHeight, 0f);
        shot.visual = vis.transform;
        shot.sr = AloeArt.AddRenderer(vis, AloeArt.Streak, source, AloeArt.ShotLayer, AloeArt.ShotOrder);
        shot.Track();
        shot.Face(shot.feet - go.transform.position, shot.targetHeight - shot.height);
    }

    private static bool Alive(Entity e) =>
        e != null && (e is Plant p ? p.IsAlive : e is Insect i ? i.IsAlive : e.health > 0f);

    private void Track()
    {
        if (!Alive(target)) return;
        feet = target.transform.position;
        targetHeight = target is Insect insect ? insect.GetAimPoint().y - feet.y : PlantBodyHeight;
    }

    // the streak points the way it is seen to move: along the ground, tilted up or down by its climb
    private void Face(Vector3 ground, float climb)
    {
        Vector2 seen = new Vector2(ground.x, ground.y + climb);
        if (seen.sqrMagnitude < 0.0001f) return;
        visual.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(seen.y, seen.x) * Mathf.Rad2Deg);
    }

    private void Update()
    {
        Track();
        Vector3 toGround = feet - transform.position;
        toGround.z = 0f;
        float groundDist = toGround.magnitude;
        float heightGap = targetHeight - height;
        float remaining = Mathf.Sqrt(groundDist * groundDist + heightGap * heightGap);
        float step = speed * Time.deltaTime;
        if (remaining <= Mathf.Max(LandDistance, step))
        {
            transform.position = new Vector3(feet.x, feet.y, transform.position.z);
            height = targetHeight;
            visual.localPosition = new Vector3(0f, height, 0f);
            Land();
            return;
        }

        // the speed split between the ground and the climb, so both finish together (as Projectile.Move)
        Vector3 stepFrom = transform.position;
        Vector3 groundStep = toGround / remaining * step;
        float climb = heightGap / remaining * step;
        transform.position += groundStep;
        height += climb;
        visual.localPosition = new Vector3(0f, height, 0f);
        Face(groundStep, climb);

        if (stopsAtBlockers && height <= Projectile.FliesOverHeight
            && LineOfSight.Blocked(stepFrom, transform.position, fromHigh, out Vector2 blockedAt))
        {
            transform.position = new Vector3(blockedAt.x, blockedAt.y, transform.position.z);
            Splash();
            PlayHitSound();
            Destroy(gameObject);
            return;
        }

        Insect caught = Caught();
        if (caught != null) HitOnTheWay(caught);
    }

    // the first hostile insect the shot meets where it is now (see the class note), or null
    private Insect Caught()
    {
        Vector3 basePos = transform.position;
        Vector3 visualPos = visual.position;
        List<Insect> insects = Insect.allInsects;
        for (int i = 0; i < insects.Count; i++)
        {
            Insect insect = insects[i];
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed) continue;
            float baseReach = baseHitbox + insect.BaseHitboxRadius;
            Vector2 flat = basePos - insect.transform.position;
            if (flat.sqrMagnitude > baseReach * baseReach) continue;
            float visualReach = visualHitbox + insect.VisualHitboxRadius;
            if ((visualPos - insect.GetAimPoint()).sqrMagnitude > visualReach * visualReach) continue;
            return insect;
        }
        return null;
    }

    // caught by an insect: it takes her shot damage and gets the puddle, as if it had been the target
    private void HitOnTheWay(Insect insect)
    {
        bool sourceAlive = source != null;
        Vector3 at = insect.transform.position;
        if (sourceAlive) insect.Damage(damage, damageType, elementalType, source, true, ShotTags);
        else insect.Damage(damage, damageType, elementalType, ShotTags);
        if (sourceAlive) AloePuddle.ShotLanded(source, insect, at);
        Splash();
        // a hit with her alive plays her hit sound through Entity.Damage
        if (!sourceAlive) PlayHitSound();
        Destroy(gameObject);
    }

    private void Land()
    {
        // she may be gone by now (a destroyed plant compares equal to null): then the shot lands as nobody's
        bool sourceAlive = source != null;
        // her hit sound (Tommy, 2026-12-11: aloeVeraProjectileHit) on every landing: a hit on an insect plays it already
        // (Entity.Damage plays the plant's hitSound on attack hits), every other landing here
        bool sounded = false;
        if (Alive(target))
        {
            if (heal)
            {
                float extra = missingHealthShare > 0f ? target.MissingHealth * missingHealthShare : 0f;
                target.Heal(amount + extra, sourceAlive ? source : null);
                if (target is Plant plant) plant.GetEffect<ScorchEffect>()?.ReduceByFraction(ScorchCutPerShot);
            }
            else if (target is Insect insect)
            {
                if (sourceAlive) { insect.Damage(amount, damageType, elementalType, source, true, ShotTags); sounded = true; }
                else insect.Damage(amount, damageType, elementalType, ShotTags);
            }
        }

        if (sourceAlive) AloePuddle.ShotLanded(source, target, feet);
        Splash();
        if (!sounded) PlayHitSound();
        Destroy(gameObject);
    }

    private void PlayHitSound()
    {
        if (data != null) SfxPlayer.Play(data.hitSound, visual.position);
    }

    private void Splash() =>
        AloeSplash.Play(visual.position, data != null ? data.shotSplashRadius : 0.35f, data, sr,
            data != null ? data.shotSplashDroplets : 4);
}
