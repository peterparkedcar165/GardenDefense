using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// the blooms of Germinate (Tommy, 2027-01-02: "make it so that the waves particle is what dictates whenever an insect is hit by the germination,
// just like the calendula's attack"). one of these a level, with every wave that is out and every seed whose insect died. the insect that
// carried it takes its damage at once, every other one the moment the outer edge of the wave that is drawn (GerminateLight) touches what is
// drawn of it, where it is right then, each once and at most so many, the first ones it touches. every one of them pays Botanical Alchemy
// up to the bloom's cap. game time. and it keeps flying insects drawn over a bloom that reaches them ("a flying insect should always render
// above the germination")
public class GerminateBloom : MonoBehaviour
{
    // an insect this far inside the edge that wasn't touched on its way in came out of nowhere, where the wave has passed (claude's number, in pixels)
    private const float Passed = 32f;

    private class Wave
    {
        public GerminateLight light;
        public Vector2 from;
        public float edge, damage;
        public int othersLeft, payouts;
        public Entity source;
        public bool canCrit, spent;
        public readonly HashSet<Insect> done = new HashSet<Insect>();
    }

    private class Seed { public float left; public System.Action blooms; }

    private struct Touched { public Insect insect; public float away; }

    private static readonly DamageTag[] tags = { DamageTag.AoE, DamageTag.ElementalDebuff };
    private static readonly System.Comparison<Touched> nearestFirst = (a, b) => a.away.CompareTo(b.away);

    private static GerminateBloom shared;

    private readonly List<Wave> waves = new List<Wave>();
    private readonly Stack<Wave> spare = new Stack<Wave>();
    private readonly List<Seed> seeds = new List<Seed>();
    private readonly List<Touched> touched = new List<Touched>();
    private readonly List<Insect> over = new List<Insect>();
    private readonly Dictionary<Insect, SortingGroup> raised = new Dictionary<Insect, SortingGroup>();

    private static GerminateBloom Shared => shared != null ? shared : shared = new GameObject("GerminateBloom").AddComponent<GerminateBloom>();

    // the seed of an insect that died with it on blooms where it was once its time is up
    public static void Later(float seconds, System.Action blooms) => Shared.seeds.Add(new Seed { left = seconds, blooms = blooms });

    // reach: in tiles. carrier: the insect it was on, null for a seed that outlived its insect
    public static void Begin(GerminateSpot at, float reach, float damage, Entity source, Insect carrier, int maxOthers)
    {
        GerminateBloom blooms = Shared;
        Wave wave = blooms.spare.Count > 0 ? blooms.spare.Pop() : new Wave();
        wave.light = GerminateLight.Begin(at, reach * GlowArt.PixelsPerTile);
        wave.from = at.wave;
        wave.edge = 0f;
        wave.damage = damage;
        wave.source = source;
        wave.canCrit = source != null && source.ElementalReactionCanCrit;
        wave.othersLeft = maxOthers;
        wave.payouts = 0;
        wave.spent = false;
        wave.done.Clear();
        blooms.waves.Add(wave);
        if (carrier == null) return;
        // the carrier at once, whatever the cap
        wave.done.Add(carrier);
        if (at.flies) blooms.Raise(carrier);
        if (carrier.IsAlive) Strike(wave, carrier);
    }

    private void Update()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        for (int i = seeds.Count - 1; i >= 0; i--)
        {
            Seed seed = seeds[i];
            seed.left -= seconds;
            if (seed.left > 0f) continue;
            seeds.RemoveAt(i);
            seed.blooms();
        }
        for (int i = waves.Count - 1; i >= 0; i--)
        {
            Wave wave = waves[i];
            wave.light.age += seconds;
            if (!wave.spent) Spread(wave);
            if (wave.light.age < GerminateLight.LastsSeconds) continue;
            wave.light = null;
            wave.source = null;
            waves.RemoveAt(i);
            spare.Push(wave);
        }
    }

    // every insect the edge has got to since the last frame, the nearest first
    private void Spread(Wave wave)
    {
        float before = wave.edge;
        wave.edge = wave.light.Edge;
        wave.spent = wave.light.age >= GerminateLight.WaveSeconds;
        touched.Clear();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || wave.done.Contains(insect) || !BodySpot.BoxOf(insect, out Vector2 middle, out Vector2 size)) continue;
            float away = GerminateLight.Away(wave.from, middle, size);
            if (away <= wave.edge) touched.Add(new Touched { insect = insect, away = away });
        }
        if (touched.Count > 1) touched.Sort(nearestFirst);
        for (int i = 0; i < touched.Count; i++)
        {
            Insect insect = touched[i].insect;
            wave.done.Add(insect);
            if (wave.othersLeft <= 0 || touched[i].away < before - Passed || !insect.IsAlive) continue;
            wave.othersLeft--;
            Strike(wave, insect);
        }
    }

    private static void Strike(Wave wave, Insect insect)
    {
        // held before the hit, which can be its end
        BodySpot on = BodyLights.Hold(insect);
        bool flies = insect.InTheAir;
        // Botanical Alchemy: every insect the bloom damages pays the plant that applied it, at most the cap for this one bloom
        MulchManager.PayReaction(wave.source, insect.transform.position, ref wave.payouts);
        if (wave.source != null)
            insect.Damage(wave.damage, DamageType.Physical, ElementalType.Grass, wave.source, wave.canCrit, tags);
        else
            insect.Damage(wave.damage, DamageType.Physical, ElementalType.Grass, tags);
        GerminateHit.On(on, flies);
    }

    // ---------- flying insects are drawn over it ----------

    // before the light and the outlines find out where a body is sorted
    private void LateUpdate()
    {
        if (waves.Count == 0 && over.Count == 0) return;
        // one that is over it stays there as long as the bloom reaches it, dying or brought down too
        for (int i = over.Count - 1; i >= 0; i--)
        {
            Insect insect = over[i];
            if (insect != null && Covered(insect)) continue;
            if (raised.TryGetValue(insect, out SortingGroup group) && group != null) group.enabled = false;
            raised.Remove(insect);
            over.RemoveAt(i);
        }
        if (waves.Count == 0) return;
        foreach (Insect insect in Insect.allInsects) RaiseIfCovered(insect);
        foreach (Insect insect in Insect.friendlyInsects) RaiseIfCovered(insect);
    }

    private void RaiseIfCovered(Insect insect)
    {
        if (insect != null && insect.InTheAir && !raised.ContainsKey(insect) && Covered(insect)) Raise(insect);
    }

    private bool Covered(Insect insect)
    {
        if (!BodySpot.BoxOf(insect, out Vector2 middle, out Vector2 size)) return false;
        foreach (Wave wave in waves)
            if (wave.light.Covers(middle, size)) return true;
        return false;
    }

    // its body with all that is on it, and not its shadow, as far over the others of its layer as it was before
    private void Raise(Insect insect)
    {
        SpriteRenderer body = insect.MainRenderer;
        if (body == null || raised.ContainsKey(insect)) return;
        if (!body.TryGetComponent(out SortingGroup group)) group = body.gameObject.AddComponent<SortingGroup>();
        group.sortingLayerID = body.sortingLayerID;
        group.sortingOrder = GerminateLight.FlyersOrder + body.sortingOrder;
        group.enabled = true;
        raised[insect] = group;
        over.Add(insect);
    }
}
