using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the aloe vera's lobbed water droplet (back since Tommy, 2026-12-11: "revert her attack to her old lobbing projectile";
// the water gun and the holy water burst came between): it homes on its target, hovers over it, falls and bursts. the
// burst heals and cools every plant and friendly minion in its radius and hurts every insect on the ground in it, and
// since the puddle passive stays, it makes or grows her puddle where it lands (AloePuddle)
public class AloeVeraProjectile : MonoBehaviour
{
    // made once and shared by every insect the burst hits: nothing writes into it. SilentHit: her hit sound plays once a
    // burst (below), not once per insect
    private static readonly DamageTag[] BurstTags = { DamageTag.AoE, DamageTag.Attack, DamageTag.Projectile, DamageTag.SilentHit };

    private Transform visual;
    private Transform trackedTarget;
    private Vector3 lastKnownPosition; // updated every frame; used as destination once target dies
    private bool hasTriedRetarget; // only attempt to find a replacement target once

    private float speed;
    private float aoERadius;
    private float healAmount;
    private float tempReduction;
    private float missingHealthShare;
    private bool isHealMode;
    private float damage;
    private DamageType damageType;
    private ElementalType elementalType;
    private AloeVera source;

    private float bobDuration; // set by AloeVera based on attack speed
    // what it was fired at, for the puddle if it has lost its target by the time it lands
    private Entity _firstTarget;
    // the splash's look, kept from the start in case she is gone by the time it lands
    private AloeVeraData splashData;

    [Header("Arc Timing")]
    public float fallTime = 0.28f;   // seconds for the visual to fall from peak to 0

    [Header("Arc Shape")]
    public float arcPeakHeight = 1.5f;

    [Header("Bob Shape")]
    public float bobAmplitude = 0.10f;  // height of the hover oscillation
    public float bobFrequency = 8f;     // oscillations per second

    // how close the projectile must be to its (possibly still-moving) target before it's allowed
    // to leave the bob and start falling
    public float FallAllowedRadius = 1f;

    private void Awake()
    {
        gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
    }

    /// <param name="trackTarget">The transform to home toward (may be a moving insect or plant).</param>
    /// <param name="fallbackPos">Fallback world position if trackTarget is already null at spawn.</param>
    /// <param name="bobDuration">How long the projectile bobs at peak; set by caller based on attack speed.</param>
    public void Initialize(Transform trackTarget, Vector3 fallbackPos,
                           float damage, float speed, float aoERadius,
                           float healAmount, float tempReduction, bool isHealMode,
                           float bobDuration,
                           DamageType damageType, ElementalType elementalType, AloeVera source,
                           float missingHealthShare = 0f)
    {
        this.trackedTarget     = trackTarget;
        _firstTarget           = trackTarget != null ? trackTarget.GetComponent<Entity>() : null;
        this.lastKnownPosition = trackTarget != null ? trackTarget.position : fallbackPos;
        this.damage            = damage;
        this.speed             = speed;
        this.aoERadius         = aoERadius;
        this.healAmount        = healAmount;
        this.tempReduction     = tempReduction;
        this.missingHealthShare = missingHealthShare;
        this.isHealMode        = isHealMode;
        this.bobDuration       = bobDuration;
        this.damageType        = damageType;
        this.elementalType     = elementalType;
        this.source            = source;

        splashData = source != null ? source.data as AloeVeraData : null;
        visual = transform.Find("Visual");
        if (visual != null)
        {
            SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
            if (sr != null) sr.sortingOrder = 1;
        }

        StartCoroutine(FlyRoutine());
    }

    // Returns the target's current position; caches it so we keep heading there after death.
    private Vector3 GetTargetPosition()
    {
        if (trackedTarget != null && trackedTarget.gameObject.activeInHierarchy)
        {
            lastKnownPosition = trackedTarget.position;
        }
        else
        {
            TryRetarget();
            if (trackedTarget != null && trackedTarget.gameObject.activeInHierarchy)
                lastKnownPosition = trackedTarget.position;
        }
        return lastKnownPosition;
    }

    // if our original target died mid-flight, try once to pick up a fresh valid target of the
    // same kind (heal target for heal-mode shots, enemy insect for attack-mode shots) instead of
    // just riding out to the empty spot where the old target used to be
    private void TryRetarget()
    {
        if (hasTriedRetarget || source == null) return;
        hasTriedRetarget = true;

        GameObject candidate = source.FindLobberTarget();
        if (candidate == null) return;

        bool candidateIsHealable = candidate.GetComponent<Plant>() != null
                                 || (candidate.GetComponent<Insect>() is Insect ins && ins.team == Team.Friendly);

        if (candidateIsHealable == isHealMode)
            trackedTarget = candidate.transform;
    }

    private void HomeTowardTarget()
    {
        transform.position = Vector3.MoveTowards(
            transform.position, GetTargetPosition(), speed * Time.deltaTime);
    }

    private void SetVisualY(float y)
    {
        if (visual != null)
            visual.localPosition = new Vector3(0f, y, 0f);
    }

    private IEnumerator FlyRoutine()
    {
        float elapsed;

        // ── Phase 1: Rise ──────────────────────────────────────────────────────────
        // Root homes at full speed. Visual rises 0 → arcPeakHeight.
        // DISTANCE-BASED: phase does not end until root actually reaches the target,
        // so the bob can only start once we're sitting on top of it.
        float initialDistance = Mathf.Max(Vector3.Distance(transform.position, lastKnownPosition), 0.01f);

        while (true)
        {
            float remaining = Vector3.Distance(transform.position, GetTargetPosition());
            if (remaining <= 0.05f) break;

            HomeTowardTarget();

            // t = how far along the journey we are (0 at spawn, 1 at target)
            float progress = 1f - Mathf.Clamp01(remaining / initialDistance);
            SetVisualY(Mathf.Sin(progress * Mathf.PI * 0.5f) * arcPeakHeight);

            yield return null;
        }

        // Snap root exactly onto the target and lock the visual at peak.
        transform.position = GetTargetPosition();
        SetVisualY(arcPeakHeight);

        // ── Phase 2: Bob ───────────────────────────────────────────────────────────
        // Root continues tracking in case the target is still alive and moving.
        // Visual hovers and bobs gently at arcPeakHeight.
        // For attack-mode projectiles, hold the bob until the target insect is on the ground.
        // it's only allowed to fall once it's actually within FallAllowedRadius of the target -
        // if the target has drifted further than that (moved away, got knocked back, etc.) it
        // keeps bobbing and following rather than dropping somewhere far from its landing spot
        // a plain "!= null" (not "?."), since Unity's overloaded equality correctly detects a
        // destroyed-but-still-referenced target - "?." bypasses that and would throw
        // MissingReferenceException once the target insect's GameObject is actually destroyed
        elapsed = 0f;
        Insect trackedInsect = (!isHealMode && trackedTarget != null) ? trackedTarget.GetComponent<Insect>() : null;
        while (elapsed < bobDuration || (trackedInsect != null && !trackedInsect.isOnGround)
               || Vector3.Distance(transform.position, GetTargetPosition()) > FallAllowedRadius)
        {
            elapsed += Time.deltaTime;

            HomeTowardTarget();
            SetVisualY(arcPeakHeight + Mathf.Sin(elapsed * bobFrequency) * bobAmplitude);

            yield return null;
        }

        // ── Phase 3: Fall ──────────────────────────────────────────────────────────
        // Root homes to last known position (target may already be dead).
        // Visual falls arcPeakHeight → 0.
        elapsed = 0f;
        while (elapsed < fallTime)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallTime);

            HomeTowardTarget();
            SetVisualY(Mathf.Cos(t * Mathf.PI * 0.5f) * arcPeakHeight);

            yield return null;
        }

        // Snap exactly onto final target position and reset the visual offset.
        transform.position = GetTargetPosition();
        SetVisualY(0f);

        AloeSplash.Play(transform.position, aoERadius, splashData, visual != null ? visual.GetComponent<SpriteRenderer>() : null);
        Explode();
        // her puddle where it landed, for the target it was after (the passive, AloePuddle)
        if (source != null)
        {
            Entity landedOn = trackedTarget != null ? trackedTarget.GetComponent<Entity>() : _firstTarget;
            AloePuddle.BurstLanded(source, landedOn != null ? landedOn : _firstTarget, transform.position);
        }
        // her hit sound once a burst (Tommy, 2026-12-11: newDrop)
        if (splashData != null) SfxPlayer.Play(splashData.hitSound, transform.position);
        Destroy(gameObject);
    }

    // hidden passive: every plant this heal touches (single target or splash alike) has its
    // Scorch cut short by a fixed fraction of Scorch's own original duration
    private const float ScorchReductionOnHeal = 0.33f;
    // cools a plant down to this, never warming a cold one
    private const float CoolsDownTo = 10f;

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

        foreach (Insect insect in new List<Insect>(Insect.allInsects))
        {
            if (insect == null || !insect.IsAlive) continue;
            if (!insect.isOnGround) continue;
            if (Vector3.Distance(transform.position, insect.transform.position) <= aoERadius)
            {
                if (sourceAlive) insect.Damage(damage, damageType, elementalType, source, true, BurstTags);
                else insect.Damage(damage, damageType, elementalType, BurstTags);
            }
        }
    }
}
