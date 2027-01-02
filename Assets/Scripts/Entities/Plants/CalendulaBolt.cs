using System.Collections.Generic;
using UnityEngine;

// what the Calendula's golden wisps shoot: at an insect that hit her (or the plant her sent wisp guards) with direct Magic damage, which
// it flies after and deals Fire Magic counter damage when it reaches it (Tommy, 2026-12-01), and a wisp's normal attack (Petals' max
// level), the same with the attack tags. it fizzles if the insect dies on the way, and goes with the Calendula. it breaks on an obstacle
// or a cliff in its way unless it has climbed higher than they are, like every shot (Tommy, 2026-12-28). it is a golden burning petal
// since 2027-01-01 (Tommy, GD - Calendula Fire Prompt: "the projectile's color should also be golden. saved projectile 1 for calendula"):
// the petal, the fire under it, embers behind it, a flash as it leaves the wisp and a burst as it hits or breaks
public class CalendulaBolt : MonoBehaviour
{
    private const float HitDistance = 0.12f;
    // the petal: a quarter turn so many times a second, and how far its cell hangs left of it and under it
    private const float TurnsASecond = 18f;
    private const int Turns = 4, PetalHangs = 4;
    private const float EmbersASecond = 44f, FlashAhead = 7f;
    private const int BurstEmbers = 12;
    private static readonly Vector2 Flow = new Vector2(0f, 46f);
    // made once and shared by every bolt: nothing writes into them
    private static readonly DamageTag[] Tags = { DamageTag.Counter, DamageTag.PassiveDamage, DamageTag.Projectile, DamageTag.SingleTarget };
    // a wisp's normal attack: an attack, and coordinated damage (Tommy, 2026-12-02)
    public static readonly DamageTag[] AttackTags = { DamageTag.Attack, DamageTag.Coordinated, DamageTag.Projectile, DamageTag.SingleTarget };
    private static readonly Stack<CalendulaBolt> spare = new Stack<CalendulaBolt>();

    private Calendula owner;
    private Insect target;
    private float damage;
    private float speed;
    private DamageTag[] tags = Tags;
    private SpriteRenderer petal;
    private FireLight fire;
    // which way it flies, one long, its seconds, and how many game pixels it has come
    private Vector2 way;
    private float clock, flown, emberDebt;
    private int layer, order;
    // the ground under it, from the middle of the plant its wisp circles to its insect's feet, and how high over it it is
    private Vector2 ground, firedFrom;
    private bool fromHigh;
    private float height = BodyHeight;
    private const float BodyHeight = 0.4f;

    public static void Create(Calendula owner, Vector3 at, Plant circled, Insect target, float damage, float speed, int sortingLayer, int sortingOrder, DamageTag[] tags = null)
    {
        CalendulaBolt bolt = null;
        while (bolt == null && spare.Count > 0) bolt = spare.Pop();
        if (bolt == null)
        {
            bolt = new GameObject("Backfire Bolt").AddComponent<CalendulaBolt>();
            bolt.petal = GlowArt.Make("Petal", bolt.transform, sortingLayer, bolt.gameObject.layer);
        }
        bolt.gameObject.SetActive(true);
        bolt.transform.position = at;
        bolt.owner = owner;
        bolt.target = target;
        bolt.damage = damage;
        bolt.speed = speed;
        bolt.tags = tags ?? Tags;
        bolt.layer = sortingLayer;
        bolt.order = sortingOrder;
        bolt.petal.sortingLayerID = sortingLayer;
        bolt.petal.sortingOrder = sortingOrder + 2;
        bolt.clock = bolt.flown = bolt.emberDebt = 0f;
        bolt.height = BodyHeight;
        bolt.ground = bolt.firedFrom = circled != null ? circled.transform.position : at;
        bolt.fromHigh = circled != null ? circled.OnHighground : LineOfSight.HighAt(at);
        Vector2 heading = target.GetAimPoint() - at;
        bolt.way = heading.sqrMagnitude > 0.000001f ? heading.normalized : Vector2.left;
        bolt.fire = FireLights.Take(FireKind.Calendula, bolt.Pixel, sortingLayer, sortingOrder + 1);
        FireLights.Play(FireLights.Puff.CalendulaFlash, bolt.Pixel + bolt.way * FlashAhead, bolt.way, 0f, sortingLayer, sortingOrder + 1);
        bolt.Draw();
    }

    private Vector2 Pixel => (Vector2)transform.position * GlowArt.PixelsPerTile;

    private void Update()
    {
        if (owner == null || !owner.IsAlive || target == null || !target.IsAlive)
        {
            Gone();
            return;
        }
        if (Time.deltaTime <= 0f) return;
        Vector3 from = transform.position, goal = target.GetAimPoint();
        goal.z = from.z;
        if ((goal - from).sqrMagnitude > 0.000001f) way = (goal - from).normalized;
        float left = Vector3.Distance(from, goal);
        float share = left > 0.0001f ? Mathf.Clamp01(speed * Time.deltaTime / left) : 1f;
        transform.position = Vector3.Lerp(from, goal, share);
        flown += left * share * GlowArt.PixelsPerTile;
        clock += Time.deltaTime;
        if (Stopped(share)) return;
        if (Vector3.Distance(transform.position, goal) <= HitDistance)
        {
            Insect hit = target;
            Burst();
            hit.Damage(damage, DamageType.Magic, ElementalType.Fire, owner, true, tags);
            return;
        }
        Shed();
        Draw();
    }

    // its step over the ground, the same share of the way as the drawn one. a normal attack breaks with the sound of her hit
    private bool Stopped(float share)
    {
        Vector2 from = ground, feet = target.transform.position;
        float heightFrom = height;
        ground = Vector2.Lerp(ground, feet, share);
        height = Mathf.Lerp(height, target.GetAimPoint().y - feet.y, share);
        if (heightFrom > Projectile.FliesOverHeight || !LineOfSight.Blocked(from, ground, fromHigh, firedFrom, out _)) return false;
        if (tags == AttackTags && owner.data != null) SfxPlayer.Play(owner.data.hitSound, transform.position);
        Burst();
        return true;
    }

    private void Draw()
    {
        if (fire == null) return;
        GlowArt.Glide(petal, GlowArt.Sheet("Calendula/CalendulaPetal"), Mathf.FloorToInt(clock * TurnsASecond) % Turns, Pixel, PetalHangs);
        petal.enabled = true;
        fire.Draw(CalendulaFire.Bolt(fire.kind.list, 0, Pixel - fire.From, way, flown), Flow, 1f, clock);
    }

    private void Shed()
    {
        emberDebt += EmbersASecond * Time.deltaTime;
        while (emberDebt >= 1f)
        {
            emberDebt -= 1f;
            FireLights.Throw(FireKind.Calendula, Pixel + Random.insideUnitCircle * 2f, way * Random.Range(5f, 40f) + Vector2.up * Random.Range(4f, 20f), 2f, 0f, Random.Range(0.25f, 0.7f), 0.2f, layer, order);
        }
    }

    private void Burst()
    {
        FireLights.Play(FireLights.Puff.CalendulaBurst, Pixel, way, 0f, layer, order + 1);
        FireLights.Scatter(FireKind.Calendula, BurstEmbers, Pixel, 40f, 170f, 20f, 3f, 90f, 0.3f, 0.8f, 0.2f, layer, order + 2);
        Gone();
    }

    private void Gone()
    {
        FireLights.Give(ref fire);
        petal.enabled = false;
        owner = null;
        target = null;
        gameObject.SetActive(false);
        spare.Push(this);
    }

    private void OnDestroy() => FireLights.Give(ref fire);
}
