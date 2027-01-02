using UnityEngine;

// the Wood Ant's acid spray (Tommy, 2026-11-30, GD - Wood Ant Prompt; drawn by AcidShot since 2027-01-02): a
// freestanding projectile like the Bombardier Beetle's (the Projectile base class is plant only), but straight, no lob. its
// root slides along the ground from the ant to the plant, the blob going from the abdomen's height to the plant's middle
// above its shadow. on arrival, if the plant is still alive: the ant's damage (Poison Magic) and Corrosion (a share of its
// armor cut at once on the first spray only, then a flat cut every second; CorrosionEffect). the dandelion's intercept can
// catch it on the way and send it back at the ant, Corrosion and all (ReturnedShot). what it flies at is a plant, the acorn
// knight's buckler when that is taunting the ant (Tommy, 2026-12-24), or a friendly insect that holds the ant (2026-12-28), hit
// the same way. it breaks on an obstacle or a cliff in its way, there and back, unless it is higher than they are (Tommy,
// 2026-12-28: "projectiles that are above height 1 can pass on top of obstacles, but if under 1, then they hit the obstacle and
// get destroyed")
public class WoodAntProjectile : MonoBehaviour, IInterceptable
{
    private static readonly DamageTag[] Tags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget };
    // a turned ant's spray at another insect: its own attack, and the skill's and a minion's damage (Tommy, 2026-12-27),
    // credited to the plant that turned it (Tommy, 2026-12-25; Entity.Damage's striker)
    private static readonly DamageTag[] MinionTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.SkillDamage, DamageTag.MinionDamage };
    // how high it ends, over the feet of a plant or the buckler (ShooterPiece.HitSpot)
    private const float TargetHeight = ShooterPiece.HitHeight / GlowArt.PixelsPerTile;

    [SerializeField] private Transform visual;

    private Vector3 start, end;
    private float launchHeight, travelTime, elapsed;
    private Entity target;
    private float damage, corrosionDuration, corrosionInitialShare, corrosionPerSecond;
    private DamageType damageType;
    private ElementalType elementalType;
    private Entity source;
    private bool flying;
    // shot by a turned ant: the dandelion leaves it alone
    private bool friendly;
    // shot at an insect, by a turned ant or at one: it follows it as it walks and ends at its body
    private bool follows;
    private float endHeight = TargetHeight;
    // the line it is stopped along: from the ant's middle, where it looks from, not from its abdomen, so it is never stopped
    // short of something the ant sees. on the way back, from where the dandelion let it go
    private Vector2 lineFrom, lineAt;
    private bool lineHigh;
    // what is drawn of it, until it has hit something
    private AcidShot glow;

    // caught by the dandelion: on its way back at the ant
    private ReturnedShot returned;
    private InterceptPull held;
    private float speed, height;
    private Vector3 shooterLastSeen;

    public void Initialize(Vector3 from, float fromHeight, Entity at, float damage, DamageType damageType, ElementalType elementalType,
        Entity source, float speed, float corrosionDuration, float corrosionInitialShare, float corrosionPerSecond)
    {
        start = new Vector3(from.x, from.y, 0f);
        end = new Vector3(at.transform.position.x, at.transform.position.y, 0f);
        launchHeight = fromHeight;
        target = at;
        this.damage = damage;
        this.damageType = damageType;
        this.elementalType = elementalType;
        this.source = source;
        friendly = source is Insect sender && sender.team == Team.Friendly;
        Insect foe = at is AcornKnightShield ? null : at as Insect;
        follows = foe != null;
        endHeight = follows ? Mathf.Max(TargetHeight, foe.GetAimPoint().y - foe.transform.position.y) : HeightOn(at);
        this.speed = Mathf.Max(0.01f, speed);
        this.corrosionDuration = corrosionDuration;
        this.corrosionInitialShare = corrosionInitialShare;
        this.corrosionPerSecond = corrosionPerSecond;
        travelTime = Mathf.Max(0.05f, Vector3.Distance(start, end) / this.speed);
        elapsed = 0f;
        flying = true;
        StartLine(source != null ? source.transform.position : start);
        transform.position = start;
        Place(0f);
        ShooterPiece.TakeOver(Drawn, false);
        Insect ant = source as Insect;
        Vector2 ball = new Vector2(start.x, start.y + launchHeight), spot = new Vector2(end.x, end.y + endHeight);
        glow = visual != null ? AcidShot.Fly(Drawn, transform, ant, ball * GlowArt.PixelsPerTile, spot - ball, ant != null ? ant.FacesRight : spot.x > ball.x) : null;
        if (!Interceptable.live.Contains(this)) Interceptable.live.Add(this);
    }

    private static float HeightOn(Entity on) => on.Feet.y - on.transform.position.y + TargetHeight;

    // the splash where it ends. on: whom it came to, held before the hit that may kill it, or none
    private void Splash(BodySpot on, bool landed)
    {
        glow?.Hit(on, landed);
        glow = null;
    }

    private void OnDestroy() => Interceptable.live.Remove(this);

    public Vector3 GroundPosition => transform.position;
    public Vector3 DrawnPosition => visual != null ? visual.position : transform.position;
    public SpriteRenderer Drawn => visual != null ? visual.GetComponent<SpriteRenderer>() : null;
    public bool CanBeCaught => flying && returned == null && !friendly;
    public float DistanceToTarget => Vector2.Distance(transform.position, end);
    public Insect Sender => source as Insect;
    // what it is on its way to, null once it has landed or the dandelion caught it
    public Entity FlyingAt => flying && returned == null ? target : null;

    public void Catch(ReturnedShot shot)
    {
        returned = shot;
        if (glow != null) glow.held = true;
        height = visual != null ? visual.localPosition.y : launchHeight;
        Vector2 heading = (Vector2)(end - start);
        held = new InterceptPull(transform, Drawn, shot, source as Insect,
            heading.sqrMagnitude > 0.0001f ? heading.normalized * speed : Vector2.zero, speed);
        shooterLastSeen = source != null ? source.transform.position : transform.position;
    }

    private void Update()
    {
        if (!flying) return;
        if (returned != null)
        {
            FlyBack();
            return;
        }
        Entity meant = Iris.InPlaceOf(target);
        if (meant != target) TurnTo(meant);
        elapsed += Time.deltaTime;
        if (follows && Entity.IsLiving(target)) end = new Vector3(target.transform.position.x, target.transform.position.y, 0f);
        float t = Mathf.Clamp01(elapsed / travelTime);
        float heightFrom = visual != null ? visual.localPosition.y : 0f;
        Place(t);
        if (Stopped(Vector2.Lerp(lineFrom, end, t), heightFrom))
        {
            flying = false;
            Splash(null, false);
            Destroy(gameObject);
            return;
        }
        if (t < 1f) return;
        flying = false;
        Hit();
        Destroy(gameObject);
    }

    // from where it is now on to another one: the Iris it was sprayed at stands beside her plant by now, so it is the plant's
    private void TurnTo(Entity other)
    {
        target = other;
        start = transform.position;
        end = new Vector3(other.transform.position.x, other.transform.position.y, 0f);
        if (visual != null) launchHeight = visual.localPosition.y;
        endHeight = HeightOn(other);
        travelTime = Mathf.Max(0.05f, Vector3.Distance(start, end) / speed);
        elapsed = 0f;
        StartLine(start);
    }

    private void StartLine(Vector2 from)
    {
        lineFrom = lineAt = from;
        lineHigh = LineOfSight.HighAt(from);
    }

    // whether something 1 high stands in the way of its next step along the line, while it was no higher than that
    private bool Stopped(Vector2 to, float heightFrom)
    {
        Vector2 from = lineAt;
        lineAt = to;
        return heightFrom <= Projectile.FliesOverHeight && LineOfSight.Blocked(from, to, lineHigh, lineFrom, out _);
    }

    private void Place(float t)
    {
        transform.position = Vector3.Lerp(start, end, t);
        if (visual == null) return;
        Vector3 local = visual.localPosition;
        local.y = Mathf.Lerp(launchHeight, endHeight, t);
        visual.localPosition = local;
    }

    private void Hit()
    {
        if (!Entity.IsLiving(target))
        {
            Splash(null, false);
            return;
        }
        Insect turned = friendly ? source as Insect : null;
        // the ant may have died while its spray flew: still the plant's it fought for
        Entity credit = turned is not null ? turned.DamageCredit : source;
        BodySpot on = glow != null ? BodyLights.Hold(target) : null;
        bool landed = target.Damage(damage, damageType, elementalType, credit, false, friendly ? MinionTags : Tags, striker: turned);
        Splash(on, landed);
        // a miss leaves no Corrosion on it (until 2026-12-27 it did)
        if (!landed) return;
        if (corrosionDuration > 0f && Iris.TakerOfEffects(target) is Entity corroded)
            corroded.ApplyEffect(new CorrosionEffect(corroded, corrosionDuration, 1, credit, corrosionInitialShare, corrosionPerSecond, false)
                { minion = turned });
        if (friendly) MindControlledEffect.Hit(source, target);
    }

    // back at its own speed, the blob easing to the middle of the one it is sent at (the ant, or his own target if the ant
    // died while he held it: ReturnedShot.AimAt). once that one is dead it flies on to where it was, hitting the first
    // insect it meets, and bursts there if it meets none
    private void FlyBack()
    {
        if (returned.Waiting(returned.Clock(Time.deltaTime)))
        {
            held?.Tick(returned.Clock(Time.deltaTime));
            return;
        }
        if (held != null)
        {
            held.Release();
            held = null;
            if (glow != null) glow.held = false;
            if (visual != null) height = visual.localPosition.y;
            StartLine(transform.position);
        }
        Insect shooter = returned.AimAt(source as Insect);
        bool alive = shooter != null && shooter.IsAlive;
        if (alive) shooterLastSeen = shooter.transform.position;
        Vector3 at = new Vector3(transform.position.x, transform.position.y, 0f);
        Vector3 to = new Vector3(shooterLastSeen.x, shooterLastSeen.y, 0f);

        if (!alive)
        {
            Insect met = ReturnedShot.MetOnTheWay(at);
            if (met != null)
            {
                HitBack(met);
                Finish();
                return;
            }
        }

        float step = speed * returned.ThrowSpeed * Time.deltaTime;
        float remaining = Vector3.Distance(at, to);
        float endHeight = alive ? shooter.GetAimPoint().y - shooter.transform.position.y : TargetHeight;
        if (Stopped(Vector3.MoveTowards(at, to, step), height))
        {
            Finish();
            return;
        }
        if (step >= remaining)
        {
            transform.position = to;
            if (alive) HitBack(shooter);
            Finish();
            return;
        }
        height = Mathf.Lerp(height, endHeight, step / remaining);
        transform.position = at + (to - at) / remaining * step;
        if (visual == null) return;
        Vector3 local = visual.localPosition;
        local.y = height;
        visual.localPosition = local;
    }

    private void HitBack(Insect insect)
    {
        BodySpot on = glow != null && insect != null ? BodyLights.Hold(insect) : null;
        bool landed = returned.Hit(insect, damage, damageType, elementalType, false);
        Splash(on, landed);
        if (landed && insect != null && insect.IsAlive && corrosionDuration > 0f && returned.by != null)
            insect.ApplyEffect(new CorrosionEffect(insect, corrosionDuration, 1, returned.by, corrosionInitialShare, corrosionPerSecond, false));
        returned.ChainFrom(insect);
    }

    private void Finish()
    {
        flying = false;
        // it broke on something, or where it was headed there is no one any more
        Splash(null, false);
        returned?.Burst(DrawnPosition);
        Destroy(gameObject);
    }
}
