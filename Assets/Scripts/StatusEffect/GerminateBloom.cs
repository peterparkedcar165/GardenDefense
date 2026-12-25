using System.Collections.Generic;
using UnityEngine;

// a Germinate bloom's damage spreads with its flowers (Tommy, 2026-12-25: "the damage dealt by the germination will not be
// instant in a circle, it will be based on the particle speed"). the fastest flowers leave the middle at full speed and slow
// evenly to a stop at the circle's edge over the burst (GerminateEffect.ShapeBloom), so their front is at
// radius x (1 - (1 - t / burst)^2) at time t; each insect takes the bloom's damage once, the moment that front reaches where it
// is now. the insect that carried the Germinate takes it at once, as before; the others are capped as before, now the first
// ones the front reaches (the nearest), and each still pays Botanical Alchemy up to the bloom's cap. runs on game time, on the
// bloom's own particle object (or a stand in when there is none), and goes once the front has reached the edge
public class GerminateBloom : MonoBehaviour
{
    private Vector3 origin;
    private float radius, burstSeconds, damage, age;
    private int othersLeft, payouts;
    private Entity source;
    private bool canCrit;
    private DamageTag[] tags;
    private readonly HashSet<Insect> hit = new HashSet<Insect>();
    private readonly List<Insect> reached = new List<Insect>();
    private bool ownHost;

    public static void Begin(GameObject host, Vector3 origin, float radius, float burstSeconds, float damage, Entity source,
        Insect carrier, int maxOthers, DamageTag[] tags)
    {
        bool own = host == null;
        if (own) host = new GameObject("Germinate Bloom");
        host.transform.position = origin;
        GerminateBloom bloom = host.AddComponent<GerminateBloom>();
        bloom.origin = origin;
        bloom.radius = radius;
        bloom.burstSeconds = Mathf.Max(0.01f, burstSeconds);
        bloom.damage = damage;
        bloom.source = source;
        bloom.canCrit = source != null && source.ElementalReactionCanCrit;
        bloom.othersLeft = maxOthers;
        bloom.tags = tags;
        bloom.ownHost = own;
        // the carrier at once, whatever the cap
        if (carrier != null)
        {
            bloom.hit.Add(carrier);
            if (carrier.IsAlive) bloom.Strike(carrier);
        }
        bloom.Spread();
    }

    private void Update()
    {
        age += Time.deltaTime;
        Spread();
    }

    // every insect the front has reached and not yet hit, nearest first, the others capped
    private void Spread()
    {
        float u = Mathf.Clamp01(age / burstSeconds);
        float front = radius * (1f - (1f - u) * (1f - u));
        reached.Clear();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || hit.Contains(insect)) continue;
            if (Vector3.Distance(origin, insect.transform.position) <= front) reached.Add(insect);
        }
        if (reached.Count > 1)
            reached.Sort((a, b) => Vector3.Distance(origin, a.transform.position).CompareTo(Vector3.Distance(origin, b.transform.position)));
        foreach (Insect insect in reached)
        {
            hit.Add(insect);
            if (othersLeft <= 0) continue;
            othersLeft--;
            if (insect != null && insect.IsAlive) Strike(insect);
        }
        if (u >= 1f) Finish();
    }

    private void Strike(Insect insect)
    {
        // Botanical Alchemy: every insect the bloom damages pays the plant that applied it, at most the cap for this one bloom
        MulchManager.PayReaction(source, insect.transform.position, ref payouts);
        if (source != null)
            insect.Damage(damage, DamageType.Physical, ElementalType.Grass, source, canCrit, tags);
        else
            insect.Damage(damage, DamageType.Physical, ElementalType.Grass, tags);
    }

    private void Finish()
    {
        if (ownHost) Destroy(gameObject);
        else Destroy(this);
    }
}
