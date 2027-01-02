using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// freestanding lobbed projectile (not a Projectile subclass - that base class is plant-only and
// travels in a straight line with no arc). flies from the beetle to a fixed impact position set
// at fire time, then resolves damage there regardless of whether the primary target is still
// alive - this is the "shoots at the locked position/empty space" behavior from BombardierBeetle.
// the dandelion's intercept can catch it in the air and lob it back at the beetle, splash and
// Scorch and all (ReturnedShot). its primary target is a plant, the acorn knight's buckler when that
// is taunting the beetle (Tommy, 2026-12-24), or a friendly insect that holds it (2026-12-28); the splash hits the
// plants around it either way
public class BombardierBeetleProjectile : MonoBehaviour, IInterceptable
{
    private static readonly DamageTag[] SingleTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget };
    private static readonly DamageTag[] SplashTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.AoE };
    // a turned beetle's bomb on insects: its own attack, and the skill's and a minion's damage (Tommy, 2026-12-27), credited to
    // the plant that turned it (Tommy, 2026-12-25; Entity.Damage's striker)
    private static readonly DamageTag[] MinionSingleTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.SkillDamage, DamageTag.MinionDamage };
    private static readonly DamageTag[] MinionSplashTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.AoE, DamageTag.SkillDamage, DamageTag.MinionDamage };

    [SerializeField] private Transform visual;
    [SerializeField] private float arcPeakHeight = 1.5f;

    private Vector3 startPos, targetPos;
    private Entity primaryTarget;
    private float primaryDamage, splashDamage, splashRadius, scorchChance, scorchDuration, scorchDPS, scorchHealthPercent, travelDuration;
    private DamageType damageType;
    private ElementalType elementalType;
    private Entity source;
    // thrown by a turned beetle: it bursts on insects, not plants, and the dandelion leaves it alone
    private bool friendly;

    // in the air on its way to the plants, until it lands or is caught
    private bool flying;
    // seconds it has flown towards the plants
    private float flightElapsed;
    private ReturnedShot returned;
    private float speed;
    // where the beetle was when the bomb was caught, for a way back with no one left to aim at
    private Vector3 senderLastSeen;
    private InterceptPull held;
    // what is drawn of it, and the circle on the ground where it will hit, with how long the beetle charged
    private BombLight glow;
    private BombTarget circle;
    private float charged;
    // reused copy of the insect list for the returned burst, so a kill mid loop is safe
    private readonly List<Insect> insectSnapshot = new List<Insect>();

    public void Initialize(Vector3 start, Vector3 target, Entity primaryTarget,
        float primaryDamage, float splashDamage, float splashRadius,
        float scorchChance, float scorchDuration, float scorchDPS, float scorchHealthPercent,
        DamageType damageType, ElementalType elementalType, Entity source, float projectileSpeed)
    {
        startPos = start;
        targetPos = target;
        this.primaryTarget = primaryTarget;
        this.primaryDamage = primaryDamage;
        this.splashDamage = splashDamage;
        this.splashRadius = splashRadius;
        this.scorchChance = scorchChance;
        this.scorchDuration = scorchDuration;
        this.scorchDPS = scorchDPS;
        this.scorchHealthPercent = scorchHealthPercent;
        this.damageType = damageType;
        this.elementalType = elementalType;
        this.source = source;
        friendly = source is Insect sender && sender.team == Team.Friendly;
        speed = Mathf.Max(0.01f, projectileSpeed);
        travelDuration = Vector3.Distance(start, target) / speed;

        transform.position = start;
        flying = true;
        ShooterPiece.TakeOver(Drawn, true);
        Insect beetle = source as Insect;
        Vector2 way = (Vector2)(target - start) + Vector2.up * (Mathf.PI * arcPeakHeight);
        glow = visual != null ? BombLight.Fly(Drawn, beetle, (Vector2)start * GlowArt.PixelsPerTile, way, beetle != null ? beetle.FacesRight : way.x > 0f) : null;
        if (!Interceptable.live.Contains(this)) Interceptable.live.Add(this);
        StartCoroutine(FlyRoutine());
    }

    private void OnDestroy() => Interceptable.live.Remove(this);

    // the circle the beetle showed while it charged this long
    public void Bring(BombTarget target, float chargeTime)
    {
        circle = target;
        charged = chargeTime;
        ShowCircle();
    }

    private void ShowCircle() => circle?.Show(this, targetPos, splashRadius, (charged + flightElapsed) / Mathf.Max(0.01f, charged + travelDuration));

    private void DropCircle()
    {
        circle?.Stop();
        circle = null;
    }

    public Vector3 GroundPosition => transform.position;
    public Vector3 DrawnPosition => visual != null ? visual.position : transform.position;
    public SpriteRenderer Drawn => visual != null ? visual.GetComponent<SpriteRenderer>() : null;
    public bool CanBeCaught => flying && returned == null && !friendly;
    public float DistanceToTarget => Vector2.Distance(transform.position, targetPos);
    public Insect Sender => source as Insect;
    // the one it was thrown at (not those its splash catches), null once it has landed or the dandelion caught it
    public Entity FlyingAt => flying && returned == null ? primaryTarget : null;

    public void Catch(ReturnedShot shot)
    {
        returned = shot;
        DropCircle();
        held = new InterceptPull(transform, Drawn, shot, source as Insect,
            (Vector2)(targetPos - startPos) / Mathf.Max(0.01f, travelDuration), speed);
        senderLastSeen = source != null ? source.transform.position : transform.position;
        StopAllCoroutines();
        StartCoroutine(ReturnRoutine());
    }

    private IEnumerator FlyRoutine()
    {
        flightElapsed = 0f;
        while (flightElapsed < travelDuration)
        {
            // the Iris it was thrown at stands beside her plant by now: it comes down on the plant, in the same time and arc
            Entity meant = Iris.InPlaceOf(primaryTarget);
            if (meant != primaryTarget)
            {
                primaryTarget = meant;
                targetPos = meant.transform.position;
                float done = Mathf.Min(0.95f, flightElapsed / travelDuration);
                startPos = (transform.position - targetPos * done) / (1f - done);
            }
            flightElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(flightElapsed / travelDuration);
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            if (visual != null)
            {
                Vector3 vp = visual.localPosition;
                vp.y = Mathf.Sin(t * Mathf.PI) * arcPeakHeight;
                visual.localPosition = vp;
            }
            ShowCircle();
            yield return null;
        }

        flying = false;
        transform.position = targetPos;
        Impact();
        Destroy(gameObject);
    }

    private void Impact()
    {
        DropCircle();
        glow?.Blast(targetPos, splashRadius);
        if (Entity.IsLiving(primaryTarget))
            DealDamage(primaryTarget, primaryDamage, DamageTag.SingleTarget);

        if (friendly)
        {
            insectSnapshot.Clear();
            insectSnapshot.AddRange(Insect.allInsects);
            foreach (Insect insect in insectSnapshot)
            {
                if (insect == null || !insect.IsAlive || insect == primaryTarget || insect.team == Team.Friendly) continue;
                if (Vector2.Distance(insect.transform.position, targetPos) > splashRadius) continue;
                DealDamage(insect, splashDamage, DamageTag.AoE);
            }
            return;
        }

        foreach (Plant plant in new List<Plant>(Plant.allPlants))
        {
            if (plant == null || !plant.IsAlive || plant == primaryTarget) continue;
            if (Vector3.Distance(plant.transform.position, targetPos) > splashRadius) continue;
            DealDamage(plant, splashDamage, DamageTag.AoE);
        }
    }

    // a star on what it hit. on: held for it before the hit, which may kill it
    private void Star(BodySpot on, bool landed)
    {
        if (landed && glow != null) glow.Hit(on);
        else BodyLights.Release(ref on);
    }

    private void DealDamage(Entity hit, float damage, DamageTag rangeTag)
    {
        // the two tag sets are made once and shared (nothing writes into them)
        DamageTag[] tags = rangeTag == DamageTag.SingleTarget ? SingleTags
                         : rangeTag == DamageTag.AoE ? SplashTags
                         : new DamageTag[] { DamageTag.Attack, DamageTag.Projectile, rangeTag };
        Entity credit = source;
        Insect turned = friendly ? source as Insect : null;
        if (friendly)
        {
            tags = rangeTag == DamageTag.SingleTarget ? MinionSingleTags : MinionSplashTags;
            // the beetle may have died while its bomb flew: still the plant's it fought for
            if (turned is not null) credit = turned.DamageCredit;
        }
        BodySpot on = BodyLights.Hold(hit);
        bool landed = hit.Damage(damage, damageType, elementalType, credit, false, tags, striker: turned);
        Star(on, landed);
        // a miss leaves no Scorch on it (until 2026-12-27 it did)
        if (!landed) return;

        if (Iris.TakerOfEffects(hit) is Entity scorched && Random.value < scorchChance)
            scorched.ApplyEffect(new ScorchEffect(scorched, scorchDuration, 1, credit, scorchDPS, scorchHealthPercent) { minion = turned });
        if (friendly) MindControlledEffect.Hit(source, hit);
    }

    // caught: it hangs while he aims it, then arcs back at the beetle (or his own target if the beetle died meanwhile:
    // ReturnedShot.AimAt) from wherever it was, at its own speed, following that one as it walks. once that one is dead it
    // flies on to where it was, bursting on the first insect it meets, or there
    private IEnumerator ReturnRoutine()
    {
        while (returned.Waiting(returned.Clock(Time.deltaTime)))
        {
            held?.Tick(returned.Clock(Time.deltaTime));
            yield return null;
        }
        held?.Release();
        held = null;

        Insect shooter = returned.AimAt(source as Insect);
        Vector3 lastSeen = shooter != null ? shooter.transform.position : senderLastSeen;
        float fromHeight = visual != null ? visual.localPosition.y : 0f;
        float covered = 0f;
        while (true)
        {
            bool alive = shooter != null && shooter.IsAlive;
            if (alive) lastSeen = shooter.transform.position;
            Vector3 at = new Vector3(transform.position.x, transform.position.y, 0f);
            Vector3 to = new Vector3(lastSeen.x, lastSeen.y, 0f);

            if (!alive)
            {
                Insect met = ReturnedShot.MetOnTheWay(at);
                if (met != null)
                {
                    ReturnedImpact(at, met);
                    break;
                }
            }

            float step = speed * returned.ThrowSpeed * Time.deltaTime;
            float remaining = Vector3.Distance(at, to);
            if (step >= remaining)
            {
                transform.position = to;
                ReturnedImpact(to, alive ? shooter : null);
                break;
            }
            transform.position = at + (to - at) / remaining * step;
            covered += step;
            if (visual != null)
            {
                float t = covered / (covered + remaining - step);
                Vector3 vp = visual.localPosition;
                vp.y = Mathf.Lerp(fromHeight, 0f, t) + Mathf.Sin(t * Mathf.PI) * arcPeakHeight * 0.5f;
                visual.localPosition = vp;
            }
            yield return null;
        }

        flying = false;
        returned.Burst(visual != null ? visual.position : transform.position);
        Destroy(gameObject);
    }

    // the beetle's own burst, on insects now: its full damage on the one it landed on, the splash on the rest around, each
    // rolling its Scorch; the one it landed on is where it chains on from at his passive's level 5
    private void ReturnedImpact(Vector3 at, Insect primary)
    {
        Entity owner = returned.by;
        glow?.Blast(at, splashRadius);
        if (primary != null && primary.IsAlive)
        {
            if (HitBack(primary, primaryDamage, false)) ScorchInsect(primary, owner);
        }

        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.allInsects);
        foreach (Insect insect in insectSnapshot)
        {
            if (insect == null || !insect.IsAlive || insect == primary || insect.team == Team.Friendly) continue;
            if (Vector2.Distance(insect.transform.position, at) > splashRadius) continue;
            if (HitBack(insect, splashDamage, true)) ScorchInsect(insect, owner);
        }

        if (primary != null) returned.ChainFrom(primary);
    }

    private bool HitBack(Insect insect, float damage, bool splash)
    {
        BodySpot on = BodyLights.Hold(insect);
        bool landed = returned.Hit(insect, damage, damageType, elementalType, splash);
        Star(on, landed);
        return landed;
    }

    private void ScorchInsect(Insect insect, Entity owner)
    {
        if (owner == null || insect == null || !insect.IsAlive || Random.value >= scorchChance) return;
        insect.ApplyEffect(new ScorchEffect(insect, scorchDuration, 1, owner, scorchDPS, scorchHealthPercent));
    }
}
