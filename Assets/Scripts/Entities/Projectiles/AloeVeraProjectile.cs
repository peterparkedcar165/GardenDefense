using UnityEngine;
using System.Collections.Generic;

// the aloe vera's lobbed water droplet (back since Tommy, 2026-12-11: "revert her attack to her old lobbing projectile";
// the water gun and the holy water burst came between). catapulted (Tommy, 2026-12-11: "catapulted to where it predicts
// the insect will be ... careful of turns and corners"): she works out where her target will stand when the droplet
// comes down (Insect.PredictPosition, along its path round its corners) and lobs it there in one arc, no homing and no
// hovering (AloeVera.Fire). wherever it comes down it bursts: it heals and cools every plant and friendly minion in its
// radius and hurts every insect in it, flying ones too (Tommy, 2026-12-11), and since the puddle passive stays, it makes
// or grows her puddle there (AloePuddle). lobbed at a flyer it ends at the flyer's body height, and a flyer it lands
// right on (its target, within its hitbox and a little) is Grounded
public class AloeVeraProjectile : MonoBehaviour
{
    // made once and shared by every insect the burst hits: nothing writes into it. SilentHit: her hit sound plays once a
    // burst (below), not once per insect
    private static readonly DamageTag[] BurstTags = { DamageTag.AoE, DamageTag.Attack, DamageTag.Projectile, DamageTag.SilentHit };

    private Transform visual;
    private Vector3 from, to;
    private float flightTime, elapsed, peak, endHeight;
    private float aoERadius;
    private float healAmount;
    private float tempReduction;
    private float missingHealthShare;
    private float damage;
    private DamageType damageType;
    private ElementalType elementalType;
    private AloeVera source;
    // what it was lobbed at, for the puddle
    private Entity target;
    // the splash's look, kept from the start in case she is gone by the time it lands
    private AloeVeraData splashData;

    [Header("Arc Shape")]
    [Tooltip("the highest the arc goes, for the longest lob; shorter lobs go lower")]
    public float arcPeakHeight = 1.5f;

    private void Awake()
    {
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    // lobbed from where it is now to landing, coming down flightTime seconds later
    public void Initialize(Entity target, Vector3 landing, float flightTime,
                           float damage, float aoERadius, float healAmount, float tempReduction,
                           DamageType damageType, ElementalType elementalType, AloeVera source, float missingHealthShare,
                           float endHeight = 0f)
    {
        this.target = target;
        from = transform.position;
        to = new Vector3(landing.x, landing.y, from.z);
        this.flightTime = Mathf.Max(0.05f, flightTime);
        this.damage = damage;
        this.aoERadius = aoERadius;
        this.healAmount = healAmount;
        this.tempReduction = tempReduction;
        this.missingHealthShare = missingHealthShare;
        this.damageType = damageType;
        this.elementalType = elementalType;
        this.source = source;
        // a short lob goes lower than a long one (proposal: 0.6 of the distance, at least 0.8, at most arcPeakHeight)
        peak = Mathf.Clamp(Vector2.Distance(from, to) * 0.6f, 0.8f, Mathf.Max(0.8f, arcPeakHeight));
        // ending up at a flyer's height: the arc still climbs over it
        this.endHeight = Mathf.Max(0f, endHeight);

        splashData = source != null ? source.data as AloeVeraData : null;
        visual = transform.Find("Visual");
        if (visual != null)
        {
            SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = Projectile.LobbedOrder;
        }
    }

    // the ground point moves straight and evenly from her to the landing, the droplet rides a parabola over it
    private void Update()
    {
        if (flightTime <= 0f) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / flightTime);
        transform.position = Vector3.Lerp(from, to, t);
        if (visual != null) visual.localPosition = new Vector3(0f, endHeight * t + 4f * peak * t * (1f - t), 0f);
        if (t < 1f) return;

        AloeSplash.Play(transform.position, aoERadius, splashData, visual != null ? visual.GetComponent<SpriteRenderer>() : null);
        Explode();
        if (source != null) AloePuddle.BurstLanded(source, target, transform.position);
        // her hit sound once a burst (Tommy, 2026-12-11: newDrop)
        if (splashData != null) SfxPlayer.Play(splashData.hitSound, transform.position);
        Destroy(gameObject);
    }

    // hidden passive: every plant this heal touches (single target or splash alike) has its
    // Scorch cut short by a fixed fraction of Scorch's own original duration
    private const float ScorchReductionOnHeal = 0.33f;
    // cools a plant down to this, never warming a cold one
    private const float CoolsDownTo = 10f;
    // how much past a flyer's own hitbox still counts as landing right on it (proposal)
    private const float DirectHitSlack = 0.25f;

    // the burst: heals and cools every plant and friendly minion in its radius (at max Passive level each heal also
    // restores missingHealthShare of the missing health), hurts every insect on the ground in it. she may be gone by now:
    // then it lands as nobody's
    private void Explode()
    {
        bool sourceAlive = source != null;
        Entity by = sourceAlive ? source : null;
        foreach (Plant plant in new List<Plant>(Plant.allPlants))
        {
            if (plant == null || !plant.IsAlive) continue;
            if (Vector3.Distance(transform.position, plant.transform.position) <= aoERadius)
            {
                float bonus = missingHealthShare > 0f ? plant.MissingHealth * missingHealthShare : 0f;
                plant.Heal(healAmount + bonus, by);
                if (plant.temperature > CoolsDownTo)
                    plant.temperature = Mathf.Max(plant.temperature - tempReduction, CoolsDownTo);
                plant.GetEffect<ScorchEffect>()?.ReduceByFraction(ScorchReductionOnHeal);
            }
        }

        // also heal friendly minions caught in the burst (they live in friendlyInsects, not allInsects)
        foreach (Insect ally in new List<Insect>(Insect.friendlyInsects))
        {
            if (ally == null || !ally.IsAlive) continue;
            if (Vector3.Distance(transform.position, ally.transform.position) <= aoERadius)
            {
                float bonus = missingHealthShare > 0f ? ally.MissingHealth * missingHealthShare : 0f;
                ally.Heal(healAmount + bonus, by);
            }
        }

        // every insect in it, flying ones too (Tommy, 2026-12-11)
        foreach (Insect insect in new List<Insect>(Insect.allInsects))
        {
            if (insect == null || !insect.IsAlive || insect.isBurrowed) continue;
            if (Vector3.Distance(transform.position, insect.transform.position) <= aoERadius)
            {
                if (sourceAlive) insect.Damage(damage, damageType, elementalType, source, true, BurstTags);
                else insect.Damage(damage, damageType, elementalType, BurstTags);
            }
        }

        // a flyer it was lobbed at and lands right on is Grounded (its hitbox and a little counts as right on)
        if (target is Insect aimed && aimed != null && aimed.IsAlive && aimed.isFlying)
        {
            float reach = aimed.BaseHitboxRadius + DirectHitSlack;
            if (((Vector2)(aimed.transform.position - transform.position)).sqrMagnitude <= reach * reach)
            {
                float seconds = splashData != null ? splashData.directHitGroundDuration : 3f;
                aimed.ApplyEffect(new GroundedEffect(aimed, seconds, 1, by));
            }
        }
    }
}
