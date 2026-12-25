using UnityEngine;
using System.Collections.Generic;

public class GerminateEffect : StatusEffect
{
    public static GameObject bloomPrefab;

    private const float BaseAoERadius = 2.5f;
    private const int BaseMaxAoeTargets = 4;
    private readonly float aoeRadius;
    private readonly int maxAoeTargets;
    private float cachedelementalAffinity;
    private bool detonated;
    // the bulb stuck on the insect while it lasts (Tommy, 2026-12-24: his rotating bulb), gone as it ends and the bloom goes off
    private GerminateBulb bulb;

    // removed without blooming (a Fire hit burns it away, Entity.Damage)
    public void CancelBloom() => detonated = true;

    public override bool IsReaction => true;

    public GerminateEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        cachedelementalAffinity = source?.elementalAffinity ?? 0f;
        // snapshotted here, at application - a Blossoming plant's Germinate keeps the larger
        // radius/target cap even if Blossoming expires before this Germinate detonates
        bool radiusBonus = source?.GetEffect<BlossomingEffect>()?.GrantsGerminateRadiusBonus ?? false;
        aoeRadius = radiusBonus ? BaseAoERadius * BlossomingEffect.GerminateRadiusMultiplier : BaseAoERadius;
        maxAoeTargets = radiusBonus ? BlossomingEffect.GerminateMaxTargetsBonus : BaseMaxAoeTargets;
        effectType = Type.negative;
        elementalType = ElementalType.Grass;

        // Begonia's Blessing (base kit): detonates earlier for Germinates sourced from a
        // blessed plant - never lets it go below a sliver of delay
        if (source != null && source.germinateDetonationSpeedup > 0f)
            this.duration = Mathf.Max(0.1f, this.duration - source.germinateDetonationSpeedup);
    }

    // 22 × (1 + 225% elemental affinity), snapshotted from the source on apply
    private float ComputeDamage() => 22f * (1f + 2.25f * cachedelementalAffinity);

    public override string GetName() => "<color=green>Germinate</color>";
    public override string GetDescription()
    {
        return $"Detonates in <color=green><b>{duration:F1}s</b></color>. Deals <color=green><b>{ComputeDamage():F0}</b></color> <color=green>Grass</color> Physical damage to nearby insects.";
    }

    public override void OnApply()
    {
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Germinate", new Color(0.3f, 1f, 0.2f));
        bulb = GerminateBulb.Attach(target);
    }

    private void RemoveBulb()
    {
        if (bulb != null) bulb.Remove();
        bulb = null;
    }

    public override void OnTargetDied() => RemoveBulb();

    public override void OnTick(float deltaTime) { }

    // the bloom (Tommy, 2026-12-25): his two green flowers (Sprites/Effects/GerminateFlowers on the GerminateParticle material,
    // one of the two at random for each) burst from the middle, slowing evenly to a stop around the circle's edge (80 to 100% of
    // the radius), then shrink to nothing as their opacity falls from 0.75 to 0. 40 flowers drawn at their own 32 px, over
    // 0.6 s, the burst the first 45% of it (Claude's picks)
    private const float BloomLifetime = 0.6f, BloomBurstShare = 0.45f, BloomFlowerSize = 0.5f, BloomOpacity = 0.75f;
    private const int BloomFlowers = 40;

    private static void ShapeBloom(ParticleSystem ps, float radius)
    {
        float burstTime = BloomLifetime * BloomBurstShare;
        var main = ps.main;
        main.startLifetime = BloomLifetime;
        // a speed falling evenly to nothing over burstTime covers half of start speed x burstTime
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f * radius * 0.8f / burstTime, 2f * radius / burstTime);
        main.startSize = BloomFlowerSize;
        main.startColor = Color.white;
        main.startRotation = 0f;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)BloomFlowers) });

        // all from the middle
        var shape = ps.shape;
        shape.radius = 0.02f;
        shape.radiusThickness = 1f;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = false;

        float fallRate = 1f / BloomBurstShare;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = velocity.y = velocity.z = new ParticleSystem.MinMaxCurve(0f);
        velocity.speedModifier = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f, -fallRate, -fallRate),
            new Keyframe(BloomBurstShare, 0f, -fallRate, 0f),
            new Keyframe(1f, 0f, 0f, 0f)));

        float shrinkRate = 1f / (1f - BloomBurstShare);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f, 0f, 0f),
            new Keyframe(BloomBurstShare, 1f, 0f, -shrinkRate),
            new Keyframe(1f, 0f, -shrinkRate, 0f)));

        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(BloomOpacity, 0f), new GradientAlphaKey(BloomOpacity, BloomBurstShare), new GradientAlphaKey(0f, 1f) });
        colour.color = new ParticleSystem.MinMaxGradient(fade);

        // one of the two flowers each, kept for its whole life (frame over time is a share of the sheet: a random constant)
        var sheet = ps.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.numTilesX = 2;
        sheet.numTilesY = 1;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.9999f);
        sheet.startFrame = 0f;
        sheet.cycleCount = 1;
    }

    readonly DamageTag[] damageTags = new DamageTag[] { DamageTag.AoE, DamageTag.ElementalDebuff };
    public override void OnExpire()
    {
        // the bulb goes as it ends, whether it blooms or a Fire hit burns it away
        RemoveBulb();
        // detonates once. a germination chain primer can set off a new germinate on this same
        // insect while this one is still expiring, and that replacement calls OnExpire again
        if (target == null || detonated) return;
        detonated = true;

        if (bloomPrefab != null)
        {
            GameObject burst = Object.Instantiate(bloomPrefab, target.transform.position, Quaternion.identity);
            ParticleSystem ps = burst.GetComponent<ParticleSystem>();
            if (ps != null) ShapeBloom(ps, aoeRadius);
        }

        float damage = ComputeDamage();
        Vector3 origin = target.transform.position;

        // the insect that actually carried Germinate always detonates on itself unconditionally;
        // everyone else caught in the blast is capped at maxAoeTargets, nearest first
        Insect mainTarget = target as Insect;
        List<Insect> others = new List<Insect>();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect == mainTarget) continue;
            if (Vector3.Distance(origin, insect.transform.position) <= aoeRadius)
                others.Add(insect);
        }

        if (others.Count > maxAoeTargets)
        {
            others.Sort((a, b) =>
                Vector3.Distance(origin, a.transform.position).CompareTo(Vector3.Distance(origin, b.transform.position)));
            others.RemoveRange(maxAoeTargets, others.Count - maxAoeTargets);
        }

        if (mainTarget != null && mainTarget.IsAlive) others.Add(mainTarget);

        // Botanical Alchemy: every insect the bloom damages pays the plant that applied it, at most
        // the cap for this one bloom
        int bloomPayouts = 0;
        foreach (Insect insect in others)
        {
            MulchManager.PayReaction(source, insect.transform.position, ref bloomPayouts);
            if (source != null)
                insect.Damage(damage, DamageType.Physical, ElementalType.Grass, source, source.ElementalReactionCanCrit, damageTags);
            else
                insect.Damage(damage, DamageType.Physical, ElementalType.Grass, damageTags);
        }
    }
}
