using UnityEngine;

public class GerminateEffect : StatusEffect
{
    // seconds until Water and Grass germinate on the same insect again, counted as Freeze's
    public const float WaitForNext = 2f;

    // 2 (Tommy, 2026-12-25; it was 2.5), 3 with a maxed Begonia's Blessed Mist
    private const float BaseAoERadius = 2f;
    private const int BaseMaxAoeTargets = 4;
    private readonly float aoeRadius;
    private readonly int maxAoeTargets;
    private float cachedelementalAffinity;
    private bool detonated;
    // its light while it waits (Tommy, 2027-01-02, GD - Germinate Prompt: it beats faster and faster, in place of his turning bulb)
    private GerminateBeat beat;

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

    public override void ShowName() =>
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Germinate", new Color(0.3f, 1f, 0.2f), IsReaction);

    public override void OnApply()
    {
        if (!NameIsShown) ShowName();
        beat = new GerminateBeat(target, duration);
    }

    private void StopBeating()
    {
        beat?.Stop();
        beat = null;
    }

    // the seed outlives its insect (Tommy, 2026-12-25: "the flowers should not be destroyed IF the target with the germinate
    // dies, it should linger"): when an insect dies with it still on, the seed stays where the insect died, beating on, and blooms
    // there when its time is up, as it would have on the insect. a killing Fire hit burns it away first (Entity.Damage), so that one
    // never lingers
    public override void OnTargetDied()
    {
        if (detonated || target == null) { StopBeating(); return; }
        detonated = true;
        GerminateSpot spot = new GerminateSpot(target);
        beat?.Linger();
        GerminateBloom.Later(Mathf.Max(0f, duration), () =>
        {
            StopBeating();
            Bloom(spot, null);
        });
    }

    public override void OnTick(float deltaTime) { }

    public override void OnExpire()
    {
        // it stops as it ends, whether it blooms or a Fire hit burns it away. not the seed of an insect that died
        if (target != null && !(detonated && target.health <= 0f)) StopBeating();
        // detonates once. a germination chain primer can set off a new germinate on this same
        // insect while this one is still expiring, and that replacement calls OnExpire again
        if (target == null || detonated) return;
        detonated = true;
        Bloom(new GerminateSpot(target), target as Insect);
    }

    // the carrier, if it is still there, takes the damage at once, every other insect when the wave touches it, the first maxAoeTargets of
    // them (GerminateBloom)
    private void Bloom(GerminateSpot at, Insect carrier)
    {
        PlayBloomSound(at.wave / GlowArt.PixelsPerTile);
        GerminateBloom.Begin(at, aoeRadius, ComputeDamage(), source, carrier, maxAoeTargets);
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
