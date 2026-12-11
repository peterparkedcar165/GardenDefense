using UnityEngine;

// one shot of the aloe vera's water gun (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt): flies straight and fast
// at its target, no arc and no hover. on an insect it deals her shot damage, on a plant or friendly minion it heals.
// either way it leaves or grows her puddle where the target stands (AloePuddle). a shot whose target dies flies on to
// where it was and makes its puddle there. made in code, with a placeholder streak (AloeArt)
public class AloeWaterShot : MonoBehaviour
{
    private static readonly DamageTag[] ShotTags = { DamageTag.Attack, DamageTag.Projectile, DamageTag.SingleTarget };

    // hidden passive kept from her old droplet: a heal cuts a plant's Scorch short, by this share of Scorch's own
    // duration a shot (a five shot volley about the old droplet's third)
    private const float ScorchCutPerShot = 0.07f;
    // close enough to count as landed
    private const float LandDistance = 0.08f;

    private AloeVera source;
    private AloeVeraData data;
    private Entity target;
    private bool heal;
    private float amount;
    private float missingHealthShare;
    private DamageType damageType;
    private ElementalType elementalType;
    private float speed;
    private Vector3 aim;
    private Vector3 feet;
    private SpriteRenderer sr;

    // heal: heals the target by amount (plus missingHealthShare of its missing health), else damages it by amount
    public static void Fire(AloeVera source, Entity target, bool heal, float amount, float missingHealthShare, Vector3 from)
    {
        if (source == null || target == null) return;
        GameObject go = new GameObject("AloeWaterShot");
        int ignore = LayerMask.NameToLayer("Ignore Raycast");
        if (ignore >= 0) go.layer = ignore;
        go.transform.position = from;
        AloeWaterShot shot = go.AddComponent<AloeWaterShot>();
        shot.source = source;
        shot.data = source.data as AloeVeraData;
        shot.target = target;
        shot.heal = heal;
        shot.amount = amount;
        shot.missingHealthShare = missingHealthShare;
        shot.damageType = source.damageType;
        shot.elementalType = source.elementalType;
        shot.speed = Mathf.Max(1f, source.projectileSpeed);
        shot.sr = AloeArt.AddRenderer(go, AloeArt.Streak, source, AloeArt.ShotLayer, AloeArt.ShotOrder);
        shot.Track();
        shot.Face(shot.aim - from);
    }

    private static bool Alive(Entity e) =>
        e != null && (e is Plant p ? p.IsAlive : e is Insect i ? i.IsAlive : e.health > 0f);

    // where it flies (the body) and where its puddle goes (the feet), followed while the target lives
    private void Track()
    {
        if (!Alive(target)) return;
        feet = target.transform.position;
        aim = target is Insect insect ? insect.GetAimPoint() : feet + Vector3.up * 0.25f;
    }

    private void Face(Vector3 dir)
    {
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
    }

    private void Update()
    {
        Track();
        Vector3 to = aim - transform.position;
        float step = speed * Time.deltaTime;
        if (to.magnitude <= Mathf.Max(LandDistance, step))
        {
            transform.position = aim;
            Land();
            return;
        }
        transform.position += to.normalized * step;
        Face(to);
    }

    private void Land()
    {
        // she may be gone by now (a destroyed plant compares equal to null): then the shot lands as nobody's
        bool sourceAlive = source != null;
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
                if (sourceAlive) insect.Damage(amount, damageType, elementalType, source, true, ShotTags);
                else insect.Damage(amount, damageType, elementalType, ShotTags);
            }
        }

        if (sourceAlive) AloePuddle.ShotLanded(source, target, feet);
        AloeSplash.Play(transform.position, data != null ? data.shotSplashRadius : 0.35f, data, sr,
            data != null ? data.shotSplashDroplets : 4);
        Destroy(gameObject);
    }
}
