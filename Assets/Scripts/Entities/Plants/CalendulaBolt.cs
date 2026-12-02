using UnityEngine;

// the Calendula's backfire bolt (Tommy, 2026-12-01): shot by one of her golden wisps at an insect that hit her (or the plant
// her sent wisp guards) with direct Magic damage, it flies after that insect and deals Fire Magic counter damage when it
// reaches it. it fizzles if the insect dies on the way, and goes with the Calendula. a wisp's normal attack (Petals' max
// level) is the same bolt with the attack tags
public class CalendulaBolt : MonoBehaviour
{
    private const float BoltScale = 0.09f;
    private const float HitDistance = 0.12f;
    // made once and shared by every bolt: nothing writes into them
    private static readonly DamageTag[] Tags = { DamageTag.Counter, DamageTag.PassiveDamage, DamageTag.Projectile, DamageTag.SingleTarget };
    // a wisp's normal attack: an attack, and coordinated damage (Tommy, 2026-12-02)
    public static readonly DamageTag[] AttackTags = { DamageTag.Attack, DamageTag.Coordinated, DamageTag.Projectile, DamageTag.SingleTarget };

    private Calendula owner;
    private Insect target;
    private float damage;
    private float speed;
    private DamageTag[] tags = Tags;

    public static void Create(Calendula owner, Sprite look, Vector3 at, Insect target, float damage, float speed, int sortingLayer, int sortingOrder,
        DamageTag[] tags = null)
    {
        GameObject go = new GameObject("Backfire Bolt");
        go.transform.position = at;
        go.transform.localScale = Vector3.one * BoltScale;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = look;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder + 1;
        CalendulaBolt bolt = go.AddComponent<CalendulaBolt>();
        bolt.owner = owner;
        bolt.target = target;
        bolt.damage = damage;
        bolt.speed = speed;
        bolt.tags = tags ?? Tags;
    }

    private void Update()
    {
        if (owner == null || !owner.IsAlive || target == null || !target.IsAlive)
        {
            Destroy(gameObject);
            return;
        }
        Vector3 goal = target.GetAimPoint();
        goal.z = transform.position.z;
        transform.position = Vector3.MoveTowards(transform.position, goal, speed * Time.deltaTime);
        if (Vector3.Distance(transform.position, goal) > HitDistance) return;
        target.Damage(damage, DamageType.Magic, ElementalType.Fire, owner, true, tags);
        Destroy(gameObject);
    }
}
