using UnityEngine;
using System.Collections.Generic;

// the aloe vera's puddles (Tommy, 2026-12-11, GD - Aloe Vera Water Gun Prompt; made where her attack lands, her lobbed
// droplet's burst now). a droplet landing on a target with no puddle of hers makes one where it lands; each further one on
// that target grows it and renews its time (Renew only renews it). a puddle stays
// where it was made, so a target that walked out of it starts a new one, and she keeps only so many at once (the oldest
// dries up). the Hydrating Tsunami leaves one under each plant it heals, outside that count.
// plants and friendly minions in a puddle are Aloe Gellified (AloeGellifiedEffect, Tommy: her own effect, it heals them and
// cools the plants): given every 0.1 s to everything in one, lasting 0.15 s. the puddle itself heals and cools nothing.
// each aloe vera's puddles give it once (Tommy, 2026-12-11): a target in several of hers gets one, by the best of them,
// and another aloe vera's puddles give their own on top (the effect is source stackable);
// insects on the ground in one get the Water primer, with no damage: as they step in, and again while inside whenever they
// carry no primer. a flyer never touches it; a Grounded one does once it has landed (Grounded clears isFlying)
// it's drawn on the ground, under the insects and the plants' shadows, and again over the flower and water pots, under
// their plants (Tommy, 2026-12-22): a copy over the pots, shown only inside each pot's mask (PotMask)
public class AloePuddle : MonoBehaviour
{
    public static readonly List<AloePuddle> all = new List<AloePuddle>();

    // how long a puddle dried up early (her oldest, when she has too many) takes to fade away, from the alpha it had
    private const float DryTime = 0.35f;
    // how fast the drawn puddle catches up with its size, in tiles a second
    private const float GrowSpeed = 3f;

    private AloeVera owner;
    private Entity madeFor;
    private bool countsTowardCap;
    private float radius;
    private float maxRadius;
    private float duration;
    private float timeLeft;
    private float shownRadius;
    private float dryTimer = -1f;
    private float dryFromAlpha = 1f;
    // share of its time it stays at full alpha (AloeVeraData.puddleFadeStart, Tommy 2026-12-19: fades from about 70%)
    private float fadeStart = 0.7f;
    // what it looks like, and how solid that is right now
    private PuddleGel gel;
    private float shownAlpha = 1f;

    public const string Layer = AloeLights.GroundLayer;
    public const int Order = 20;
    // the puddle again over the flower and water pots (Tommy, 2026-12-22: over the pots, still under the plants), shown
    // only where a pot is (PotMask): on the Plants layer over the pots (-4 and lower) and under the range circles (-1) and
    // the plants (0). the puddle itself stays under the insects and the plants' shadows
    public const string OverPotsLayer = "Plants";
    public const int OverPotsOrder = -3;

    // her numbers, kept from the last frame she was alive
    private float healPerSecond;
    private float coolingPerSecond;
    private float debuffDepletionRate = 1f;

    public bool Drying => dryTimer >= 0f;
    public float Radius => radius;

    // her attack landed on target, centred at feet: grow the puddle she made for it if the landing is in it, else make a
    // new one there (drying up her oldest when she has too many)
    public static void BurstLanded(AloeVera owner, Entity target, Vector3 feet)
    {
        if (owner == null) return;
        if (target != null)
        {
            foreach (AloePuddle p in all)
            {
                if (p.Drying || !p.countsTowardCap || !ReferenceEquals(p.owner, owner) || !ReferenceEquals(p.madeFor, target)) continue;
                if (Vector2.Distance(p.transform.position, feet) > p.radius) continue;
                p.Grow(owner.PuddleGrowthPerHit, owner.PuddleMaxRadius, owner.PuddleDuration);
                return;
            }
        }

        int mine = 0;
        AloePuddle oldest = null;
        foreach (AloePuddle p in all)
        {
            if (p.Drying || !p.countsTowardCap || !ReferenceEquals(p.owner, owner)) continue;
            mine++;
            if (oldest == null) oldest = p;
        }
        // all is in the order they were made, so the first one of hers is her oldest
        for (int extra = mine - owner.MaxPuddles + 1; extra > 0 && oldest != null; extra--)
        {
            oldest.DryUp();
            oldest = null;
            foreach (AloePuddle p in all)
                if (!p.Drying && p.countsTowardCap && ReferenceEquals(p.owner, owner)) { oldest = p; break; }
        }

        Make(owner, target, feet, owner.PuddleStartRadius, owner.PuddleMaxRadius, owner.PuddleDuration, true);
    }

    // the max Attack level echo: renews the puddle she made for target there, without growing it
    public static void Renew(AloeVera owner, Entity target, Vector3 at)
    {
        if (owner == null || target == null) return;
        foreach (AloePuddle p in all)
        {
            if (p.Drying || !p.countsTowardCap || !ReferenceEquals(p.owner, owner) || !ReferenceEquals(p.madeFor, target)) continue;
            if (Vector2.Distance(p.transform.position, at) > p.radius) continue;
            p.timeLeft = p.duration;
            return;
        }
    }

    // a puddle of hers at a spot. countsTowardCap: one of her attack's puddles, which she keeps only so many of
    public static AloePuddle Make(AloeVera owner, Entity madeFor, Vector3 at, float radius, float maxRadius, float duration, bool countsTowardCap)
    {
        GameObject go = new GameObject("AloePuddle");
        go.transform.position = new Vector3(at.x, at.y, 0f);
        AloePuddle puddle = go.AddComponent<AloePuddle>();
        puddle.owner = owner;
        puddle.madeFor = madeFor;
        puddle.countsTowardCap = countsTowardCap;
        puddle.radius = radius;
        puddle.maxRadius = Mathf.Max(radius, maxRadius);
        puddle.duration = duration;
        puddle.timeLeft = duration;
        puddle.shownRadius = radius * 0.5f;
        AloeVeraData data = owner != null ? owner.data as AloeVeraData : null;
        puddle.fadeStart = data != null ? data.puddleFadeStart : 0.7f;
        puddle.gel = new PuddleGel(at);
        puddle.gel.Hit(true);
        puddle.ReadOwner();
        puddle.Draw(0f, true);
        all.Add(puddle);
        return puddle;
    }

    // a placed flower or water pot's shape as a sprite mask, so the puddles' copies show over it (PotBonus.Dress calls it
    // as the pot is placed, with its look's sprite on). not under tree tops: the pot is drawn behind the trees there, and a
    // copy over it would draw over the trees, so there a puddle stays under the pot
    public static void PotMask(GameObject pot, bool underTreeTop)
    {
        if (pot == null || underTreeTop) return;
        Transform visual = pot.transform.Find("Visual");
        SpriteRenderer look = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (look == null || look.sprite == null) return;
        GameObject go = new GameObject("PuddleMask");
        go.layer = visual.gameObject.layer;
        go.transform.SetParent(visual, false);
        SpriteMask mask = go.AddComponent<SpriteMask>();
        mask.sprite = look.sprite;
        // only for the puddles' copies, and not for what else goes by a mask (the Leaf Assassin's afterimages)
        mask.isCustomRangeActive = true;
        mask.frontSortingLayerID = mask.backSortingLayerID = SortingLayer.NameToID(OverPotsLayer);
        mask.frontSortingOrder = OverPotsOrder + 1;
        mask.backSortingOrder = OverPotsOrder - 1;
    }

    // is this spot in any puddle that hasn't dried up
    public static bool Covers(Vector3 at)
    {
        for (int i = 0; i < all.Count; i++)
        {
            AloePuddle p = all[i];
            if (p != null && !p.Drying && Vector2.Distance(p.transform.position, at) <= p.radius) return true;
        }
        return false;
    }

    private void Grow(float by, float max, float newDuration)
    {
        maxRadius = Mathf.Max(maxRadius, max);
        radius = Mathf.Min(radius + by, maxRadius);
        duration = newDuration;
        timeLeft = newDuration;
        gel.Hit(false);
    }

    public void DryUp()
    {
        if (Drying) return;
        dryTimer = 0f;
        dryFromAlpha = shownAlpha;
    }

    private void ReadOwner()
    {
        if (owner == null) return;
        healPerSecond = owner.PuddleHealPerSecond;
        coolingPerSecond = owner.PuddleCoolingPerSecond;
        debuffDepletionRate = owner.PuddleDebuffDepletionRate;
    }

    private void Draw(float seconds, bool lies) => gel.Step(seconds, shownRadius * GlowArt.PixelsPerTile, shownAlpha, lies);

    private void OnDestroy()
    {
        gel?.End();
        all.Remove(this);
        if (all.Count == 0)
        {
            _wasInside.Clear();
            _nowInside.Clear();
        }
    }

    private void Update()
    {
        if (Time.frameCount != _lastTickFrame)
        {
            _lastTickFrame = Time.frameCount;
            TickAll(Time.deltaTime);
        }

        if (Drying)
        {
            dryTimer += Time.deltaTime;
            shownAlpha = dryFromAlpha * Mathf.Clamp01(1f - dryTimer / DryTime);
            Draw(Time.deltaTime, false);
            if (dryTimer >= DryTime) Destroy(gameObject);
            return;
        }

        ReadOwner();
        timeLeft -= Time.deltaTime;
        // its time is up: it has faded out already, so it goes at once (it works until then)
        if (timeLeft <= 0f)
        {
            all.Remove(this);
            Destroy(gameObject);
            return;
        }

        shownRadius = Mathf.MoveTowards(shownRadius, radius, GrowSpeed * Time.deltaTime);
        // full for the first fadeStart of its time, then evenly down to nothing by its end (Tommy, 2026-12-19); a hit that
        // grows or renews it sets its time back, so it's full again
        float fadeSeconds = Mathf.Max(0.0001f, (1f - fadeStart) * duration);
        shownAlpha = Mathf.Clamp01(timeLeft / fadeSeconds);
        Draw(Time.deltaTime, true);
    }

    // what every puddle does, once a frame for all of them together

    private static int _lastTickFrame = -1;
    private static float _gelTimer;
    private static HashSet<Insect> _wasInside = new HashSet<Insect>();
    private static HashSet<Insect> _nowInside = new HashSet<Insect>();
    private static readonly List<Plant> _plants = new List<Plant>();
    private static readonly List<Insect> _insects = new List<Insect>();

    // the best puddle covering a spot: the one that heals most (null when none does)
    private static AloePuddle Best(Vector3 at)
    {
        AloePuddle best = null;
        for (int i = 0; i < all.Count; i++)
        {
            AloePuddle p = all[i];
            if (p == null || p.Drying) continue;
            if (Vector2.Distance(p.transform.position, at) > p.radius) continue;
            if (best == null || p.healPerSecond > best.healPerSecond) best = p;
        }
        return best;
    }

    // the fastest debuff depletion among the puddles covering a spot
    private static float DepletionAt(Vector3 at)
    {
        float rate = 1f;
        for (int i = 0; i < all.Count; i++)
        {
            AloePuddle p = all[i];
            if (p == null || p.Drying) continue;
            if (Vector2.Distance(p.transform.position, at) > p.radius) continue;
            rate = Mathf.Max(rate, p.debuffDepletionRate);
        }
        return rate;
    }

    private static void TickAll(float dt)
    {
        // Aloe Gellified is given every 0.1 s (a long frame gives it once, not several times)
        _gelTimer += dt;
        bool gelNow = _gelTimer >= AloeGellifiedEffect.RenewEvery;
        if (gelNow) _gelTimer = Mathf.Min(_gelTimer - AloeGellifiedEffect.RenewEvery, AloeGellifiedEffect.RenewEvery);

        _plants.Clear();
        _plants.AddRange(Plant.allPlants);
        foreach (Plant plant in _plants)
        {
            if (plant == null || !plant.IsAlive) continue;
            Vector3 at = plant.transform.position;
            AloePuddle best = Best(at);
            if (best == null) continue;

            if (gelNow) GellifyAll(plant);

            // Cleansing Tide (Plant Growth): debuffs deplete faster in her puddles. this is on top of the normal countdown
            float rate = DepletionAt(at);
            if (rate > 1f)
            {
                List<StatusEffect> effects = plant.activeEffects;
                for (int e = 0; e < effects.Count; e++)
                {
                    StatusEffect effect = effects[e];
                    if (effect.effectType != StatusEffect.Type.negative || effect.climate) continue;
                    effect.duration -= (rate - 1f) * dt;
                }
            }
        }

        if (gelNow)
        {
            _insects.Clear();
            _insects.AddRange(Insect.friendlyInsects);
            foreach (Insect ally in _insects)
            {
                if (ally == null || !ally.IsAlive) continue;
                GellifyAll(ally);
            }
        }

        // walking insects: the Water primer as they step in, and again while inside whenever they carry none
        _nowInside.Clear();
        _insects.Clear();
        _insects.AddRange(Insect.allInsects);
        foreach (Insect insect in _insects)
        {
            if (insect == null || !insect.IsAlive || insect.isFlying || insect.isBurrowed || !insect.isOnGround) continue;
            AloePuddle best = Best(insect.transform.position);
            if (best == null) continue;
            _nowInside.Add(insect);
            if (best.owner == null) continue;
            bool steppedIn = !_wasInside.Contains(insect);
            if (steppedIn || !CarriesPrimer(insect))
                insect.ApplyEffect(new WaterPrimer(insect, insect.elementalDebuffDuration, 1, best.owner));
        }
        HashSet<Insect> swap = _wasInside;
        _wasInside = _nowInside;
        _nowInside = swap;
    }

    // Aloe Gellified from each aloe vera whose puddle it stands in, once per aloe vera (by her best puddle there):
    // renewed if it has hers, else given. puddles left by an aloe vera that is gone count as one more giver
    private static readonly Dictionary<AloeVera, AloePuddle> _bestByOwner = new Dictionary<AloeVera, AloePuddle>();
    private static AloePuddle _bestOrphan;
    private static void GellifyAll(Entity target)
    {
        _bestByOwner.Clear();
        _bestOrphan = null;
        Vector3 at = target.transform.position;
        for (int i = 0; i < all.Count; i++)
        {
            AloePuddle p = all[i];
            if (p == null || p.Drying) continue;
            if (Vector2.Distance(p.transform.position, at) > p.radius) continue;
            if (p.owner == null)
            {
                if (_bestOrphan == null || p.healPerSecond > _bestOrphan.healPerSecond) _bestOrphan = p;
                continue;
            }
            if (!_bestByOwner.TryGetValue(p.owner, out AloePuddle had) || p.healPerSecond > had.healPerSecond)
                _bestByOwner[p.owner] = p;
        }
        foreach (KeyValuePair<AloeVera, AloePuddle> pair in _bestByOwner) Gellify(target, pair.Key, pair.Value);
        if (_bestOrphan != null) Gellify(target, null, _bestOrphan);
        _bestByOwner.Clear();
    }

    private static void Gellify(Entity target, Entity by, AloePuddle puddle)
    {
        AloeGellifiedEffect gel = target.GetEffect<AloeGellifiedEffect>(by);
        if (gel != null) gel.Renew(puddle.healPerSecond, puddle.coolingPerSecond);
        else target.ApplyEffect(new AloeGellifiedEffect(target, by, puddle.healPerSecond, puddle.coolingPerSecond));
    }

    private static bool CarriesPrimer(Insect insect)
    {
        List<StatusEffect> effects = insect.activeEffects;
        for (int i = 0; i < effects.Count; i++)
            if (effects[i].effectType == StatusEffect.Type.primer) return true;
        return false;
    }
}
