using System.Collections.Generic;
using UnityEngine;

// the Calendula's golden breath (Tommy, 2027-01-01, GD - Calendula Fire Prompt: "would love to make it so that the fire particles ARE what
// determine if the insect takes damage or not, in game"). its flames come from CalendulaFire.Flame, and the same list is drawn and hurts:
// an insect takes the blow's damage in the first frame a flame that still burns touches its body, once a breath, whichever flame it was.
// where there is no flame there is no damage. on its own once she has blown: if she dies the flames that are out burn on, with the damage
// she had as she blew, and no more come. it waits while she is Frozen Solid
public class CalendulaBreath : MonoBehaviour
{
    private const int OrderAboveHer = 5, MaxHitSounds = 3;
    // embers for her first 30 degrees. a wider cone has more of them, as it has more flames (Tommy, 2027-01-01: "having a wider angle
    // should also mean having more particles to blow when she attacks")
    private const float EmbersADegree = 30f / 30f;
    // a frame longer than this looks at the flames in between too, so at high game speed none jumps over an insect
    private const float LongestStep = 1f / 60f;
    // an insect's body is a circle round the middle of it, this much of its drawn width (the prompt's proposal)
    private const float BodyShare = 0.25f;

    private static readonly Stack<CalendulaBreath> spare = new Stack<CalendulaBreath>();
    private static readonly List<Insect> near = new List<Insect>();
    private static readonly bool[] hurting = new bool[CalendulaFire.Most];

    private Calendula owner;
    private FireLight fire;
    private readonly HashSet<Insect> hit = new HashSet<Insect>();
    private Vector2 from, stood;
    private bool stoodHigh;
    private float aim, cone, reach, travel, breath, seed, since, began, emberDebt;
    // how long she has been blowing: she stops as she dies
    private float blown;
    private int flames, embers, attack, sounds, layer, order;
    private float damage;

    // mouth: where the fire comes out, on her hand. body: the middle of who she blows at. both in game pixels, in the world. travel: how
    // long a flame takes to the end of it. breath: how long she blows. t: her attack's seconds as she does. attack: the one the hits belong to
    public static void Blow(Calendula owner, Vector2 mouth, Vector2 body, float cone, float range, float travel, float breath, float t, float damage, int attack, SpriteRenderer her)
    {
        CalendulaBreath one = null;
        while (one == null && spare.Count > 0) one = spare.Pop();
        if (one == null) one = new GameObject("Calendula Breath") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<CalendulaBreath>();
        one.gameObject.SetActive(true);
        Vector2 to = body - mouth;
        one.owner = owner;
        one.from = mouth;
        one.stood = owner.transform.position;
        one.stoodHigh = owner.OnHighground;
        one.aim = Mathf.Atan2(to.y, to.x);
        one.cone = cone;
        // as far as who she aims at, when its body is farther from her hand than her range (the prompt's proposal)
        one.reach = Mathf.Max(range * GlowArt.PixelsPerTile, to.magnitude);
        one.travel = travel;
        one.breath = breath;
        one.seed = Random.Range(0, 91);
        one.began = t;
        one.since = one.emberDebt = one.blown = 0f;
        one.flames = CalendulaFire.FlameCount(cone);
        one.embers = Mathf.RoundToInt(EmbersADegree * cone);
        one.damage = damage;
        one.attack = attack;
        one.sounds = 0;
        one.hit.Clear();
        one.layer = her != null ? her.sortingLayerID : 0;
        one.order = (her != null ? her.sortingOrder : 0) + OrderAboveHer;
        one.fire = FireLights.Take(FireKind.Calendula, mouth, one.layer, one.order);
    }

    private void Update()
    {
        float seconds = Time.deltaTime;
        bool alive = owner != null && owner.IsAlive;
        if (fire == null || seconds <= 0f || alive && owner.IsFrozenSolid) return;
        near.Clear();
        foreach (Insect insect in Insect.allInsects)
            if (insect != null && insect.IsAlive && insect.team != Team.Friendly && !insect.isBurrowed && !hit.Contains(insect)) near.Add(insect);
        int steps = Mathf.Max(1, Mathf.CeilToInt(seconds / LongestStep - 0.01f));
        for (int i = 0; i < steps; i++)
        {
            since += seconds / steps;
            if (alive) blown = since;
            Burn(Flames(), alive);
        }
        near.Clear();
        if (alive && since <= breath + seconds) ThrowEmbers(seconds);

        // the last flame is out
        if (since > breath + travel * 0.72f + 0.45f)
        {
            FireLights.Give(ref fire);
            gameObject.SetActive(false);
            spare.Push(this);
            return;
        }
        // anew: a hit can have started something else that draws a fire
        fire.Draw(Flames(), new Vector2(Mathf.Cos(aim), Mathf.Sin(aim)) * 90f + new Vector2(0f, 22f), 1f, began + since);
    }

    // the flames that burn right now, in the list, and which of them hurt
    private int Flames()
    {
        Vector4[] list = FireKind.Calendula.list;
        int count = 0;
        for (int q = 0; q < flames; q++)
        {
            if (q / (float)flames * breath > blown) break;
            if (!CalendulaFire.Flame(q, flames, since, from - fire.From, aim, cone, reach, travel, breath, seed, out Vector4 flame, out bool hurts)) continue;
            hurting[count] = hurts;
            list[count++] = flame;
        }
        return count;
    }

    private void Burn(int count, bool alive)
    {
        Vector4[] list = FireKind.Calendula.list;
        for (int i = near.Count - 1; i >= 0; i--)
        {
            Insect insect = near[i];
            if (insect == null || !insect.IsAlive) { near.RemoveAt(i); continue; }
            if (!Touched(list, count, (Vector2)insect.GetAimPoint() * GlowArt.PixelsPerTile - fire.From, BodySpot.Wide(insect) * BodyShare) || !Reached(insect, alive)) continue;
            near.RemoveAt(i);
            hit.Add(insect);
            owner.BreathHit(insect, damage, attack, sounds++ < MaxHitSounds);
            // it can have drawn over the list
            count = Flames();
        }
    }

    private static bool Touched(Vector4[] list, int count, Vector2 middle, float radius)
    {
        for (int i = 0; i < count; i++)
        {
            if (!hurting[i]) continue;
            float far = list[i].z * CalendulaFire.HurtShare + radius;
            if (((Vector2)list[i] - middle).sqrMagnitude <= far * far) return true;
        }
        return false;
    }

    // fire doesn't hurt through a cliff or a boulder (Plant.InSight, and the same line from where she stood once she is gone)
    private bool Reached(Insect insect, bool alive)
    {
        if (alive) return owner.InSight(insect);
        Vector2 at = insect.transform.position;
        float high = insect.isFlying ? insect.GetAimPoint().y - at.y : 0f;
        if (high > Projectile.FliesOverHeight) at = Vector2.Lerp(stood, at, Projectile.FliesOverHeight / high);
        return !LineOfSight.Blocked(stood, at, stoodHigh, stood, out _);
    }

    // they only look nice, they don't hurt
    private void ThrowEmbers(float seconds)
    {
        emberDebt = Mathf.Min(embers, emberDebt + embers * seconds / breath);
        while (emberDebt >= 1f)
        {
            emberDebt -= 1f;
            float a = aim + cone * 0.6f * (Random.value + Random.value - 1f) * Mathf.Deg2Rad;
            FireLights.Throw(FireKind.Calendula, from, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(150f, 520f), 3.2f, 50f, Random.Range(0.5f, 1.2f), 0.2f, layer, order + 1);
        }
    }

    private void OnDestroy() => FireLights.Give(ref fire);

    // what hurts right now, in the Scene view: red circles, and the bodies they look for in white
    private void OnDrawGizmos()
    {
        if (fire == null) return;
        int count = Flames();
        Gizmos.color = Color.red;
        for (int i = 0; i < count; i++)
            if (hurting[i]) Gizmos.DrawWireSphere(((Vector2)FireKind.Calendula.list[i] + fire.From) / GlowArt.PixelsPerTile, FireKind.Calendula.list[i].z * CalendulaFire.HurtShare / GlowArt.PixelsPerTile);
        Gizmos.color = Color.white;
        foreach (Insect insect in Insect.allInsects)
            if (insect != null && insect.IsAlive) Gizmos.DrawWireSphere(insect.GetAimPoint(), BodySpot.Wide(insect) * BodyShare / GlowArt.PixelsPerTile);
    }
}
