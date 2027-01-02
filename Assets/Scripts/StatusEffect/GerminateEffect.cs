using UnityEngine;

public class GerminateEffect : StatusEffect
{
    public static GameObject bloomPrefab;

    // seconds until Water and Grass germinate on the same insect again, counted as Freeze's
    public const float WaitForNext = 2f;

    // 2 (Tommy, 2026-12-25; it was 2.5), 3 with a maxed Begonia's Blessed Mist
    private const float BaseAoERadius = 2f;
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
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Germinate", new Color(0.3f, 1f, 0.2f), IsReaction);
        bulb = GerminateBulb.Attach(target);
    }

    private void RemoveBulb()
    {
        if (bulb != null) bulb.Remove();
        bulb = null;
    }

    // the seed outlives its insect (Tommy, 2026-12-25: "the flowers should not be destroyed IF the target with the germinate
    // dies, it should linger"): when an insect dies with it still on, the seed stays where the insect died, turning, and blooms
    // there when its time is up, as it would have on the insect (GerminateBulb.Linger). a killing Fire hit burns it away first
    // (Entity.Damage), so that one never lingers
    public override void OnTargetDied()
    {
        if (detonated || target == null) { RemoveBulb(); return; }
        detonated = true;
        Vector3 spot = target.transform.position;
        GerminateBulb.Linger(bulb, spot, Mathf.Max(0f, duration), () => Bloom(spot, null));
        bulb = null;
    }

    public override void OnTick(float deltaTime) { }

    // the bloom (Tommy, 2026-12-25): his two green flowers (Sprites/Effects/GerminateFlowers on the GerminateParticle material,
    // one of the two at random for each) burst from the middle, each at its own size (50 to 100% of their 32 px), turn and
    // speed (50 to 100% of the top speed), slowing evenly to a stop, so they come to rest from halfway out to the circle's edge.
    // the top speed is half the first one (Tommy, 2026-12-25: halved; halved again for "still too fast", then that reverted), so
    // the burst takes twice as long (0.54 s) for the fastest still to reach the edge; the damage rides them out (GerminateBloom).
    // their opacity starts at 0.5 and falls to 0 from halfway through the burst (Claude's pick), and once the burst is over they
    // shrink to nothing over 0.33 s. 80 flowers (Tommy: "add more particles"; it was 40, how many more is Claude's pick)
    public const float BloomBurstSeconds = 0.54f;
    private const float BloomShrinkSeconds = 0.33f, BloomFadeFrom = 0.5f, BloomFlowerSize = 0.5f, BloomOpacity = 0.5f;
    private const int BloomFlowers = 80;

    private static void ShapeBloom(ParticleSystem ps, float radius)
    {
        float lifetime = BloomBurstSeconds + BloomShrinkSeconds;
        float burstShare = BloomBurstSeconds / lifetime;
        var main = ps.main;
        main.startLifetime = lifetime;
        // a speed falling evenly to nothing over the burst covers half of start speed x burst, so the fastest end at the edge
        float topSpeed = 2f * radius / BloomBurstSeconds;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * topSpeed, topSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f * BloomFlowerSize, BloomFlowerSize);
        main.startColor = Color.white;
        main.startRotation3D = false;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)BloomFlowers) });

        // all from the middle
        var shape = ps.shape;
        shape.radius = 0.02f;
        shape.radiusThickness = 1f;

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = false;

        float fallRate = 1f / burstShare;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = velocity.y = velocity.z = new ParticleSystem.MinMaxCurve(0f);
        velocity.speedModifier = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f, -fallRate, -fallRate),
            new Keyframe(burstShare, 0f, -fallRate, 0f),
            new Keyframe(1f, 0f, 0f, 0f)));

        float shrinkRate = 1f / (1f - burstShare);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f, 0f, 0f),
            new Keyframe(burstShare, 1f, 0f, -shrinkRate),
            new Keyframe(1f, 0f, -shrinkRate, 0f)));

        // the fade begins halfway through the burst (Tommy, 2026-12-25: "should begin sooner"; it began as the burst ended)
        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(BloomOpacity, 0f), new GradientAlphaKey(BloomOpacity, burstShare * BloomFadeFrom), new GradientAlphaKey(0f, 1f) });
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
        Bloom(target.transform.position, target as Insect);
    }

    // the flowers burst from origin and the damage spreads out with them (GerminateBloom): the carrier, if it is still there,
    // takes it at once, every other insect when the flowers reach it, capped at maxAoeTargets, the first reached (the nearest)
    private void Bloom(Vector3 origin, Insect carrier)
    {
        PlayBloomSound(origin);
        GameObject burst = null;
        if (bloomPrefab != null)
        {
            burst = Object.Instantiate(bloomPrefab, origin, Quaternion.identity);
            ParticleSystem ps = burst.GetComponent<ParticleSystem>();
            if (ps != null) ShapeBloom(ps, aoeRadius);
        }
        GerminateBloom.Begin(burst, origin, aoeRadius, BloomBurstSeconds, ComputeDamage(), source, carrier, maxAoeTargets, damageTags);
    }

    // the bloom's sound (Tommy, 2026-12-26: his germinate.wav, volume 0.15; pitch 0.95 to 1.05, Claude's pick), as long as the
    // burst. once a frame at most, so a few going off together are no louder than one. loaded the first time it's needed, like
    // the water splash (WaterZone), so no scene or prefab holds it
    private static SoundEffect bloomSound;
    private static int bloomSoundFrame = -1;

    private static void PlayBloomSound(Vector3 at)
    {
        if (bloomSoundFrame == Time.frameCount) return;
        if (bloomSound == null)
        {
            AudioClip clip = Resources.Load<AudioClip>("Sounds/Effects/germinate");
            if (clip == null) return;
            bloomSound = new SoundEffect { clips = new[] { new SoundClip { clip = clip, volume = 0.15f, minPitch = 0.95f, maxPitch = 1.05f } } };
        }
        bloomSoundFrame = Time.frameCount;
        SfxPlayer.Play(bloomSound, at);
    }
}
