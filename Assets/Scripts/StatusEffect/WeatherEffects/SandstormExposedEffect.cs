using UnityEngine;

// applied to every plant while the level's weather includes Sandstorm. reduces Accuracy by
// 10% per intensity level and deals 4 + 4 per intensity level damage every 3 seconds (Tommy, 2026-12-10: was every second,
// GD - Desert Levels 11-13 Prompt) - Aloe Vera and Saguaro are
// desert-adapted and immune to both, and any plant currently carrying a Holly's Snow Ward
// (granted by her passive or her Blizzard, at 1.5x power) is also immune for as long as that
// holds - the immunity is SnowWardEffect's own doing, this just checks for its presence.
// immunity is re-checked every tick rather than baked in at construction, since Snow Ward can be
// granted or lost well after Sandstorm is already active
public class SandstormExposedEffect : StatusEffect
{
    private const float PenaltyPerLevel = 0.1f;
    private const float BaseDamagePerHit = 4f;
    private const float DamagePerHitPerLevel = 4f;
    public const float DamageTickInterval = 3f;

    private readonly float basePenalty;
    private readonly float damagePerHit;
    private bool wasImmune;
    private float damageTickTimer;

    private static readonly DamageTag[] sandstormDamageTags = { DamageTag.Weather, DamageTag.DoT, DamageTag.True };

    public SandstormExposedEffect(Entity target, Entity source, int intensity)
        : base(target, float.MaxValue, intensity, source)
    {
        effectType = Type.negative;
        basePenalty = PenaltyPerLevel * level;
        damagePerHit = BaseDamagePerHit + DamagePerHitPerLevel * level;
        desertAdapted = target is AloeVera || target is Saguaro;
    }

    // a plant's kind never changes, so that part is worked out once; snow ward is still read
    // every frame, since it comes and goes
    private readonly bool desertAdapted;

    private bool IsImmune() =>
        desertAdapted || target.HasEffect<SnowWardEffect>();

    public override void OnApply()
    {
        wasImmune = IsImmune();
        if (!wasImmune) target.accuracyAdder -= basePenalty;
    }

    public override void OnExpire()
    {
        if (!wasImmune) target.accuracyAdder += basePenalty;
    }

    public override void OnTick(float deltaTime)
    {
        bool immuneNow = IsImmune();
        if (immuneNow != wasImmune)
        {
            target.accuracyAdder += immuneNow ? basePenalty : -basePenalty;
            wasImmune = immuneNow;
        }

        if (immuneNow) return;

        damageTickTimer += deltaTime;
        if (damageTickTimer < DamageTickInterval) return;
        damageTickTimer -= DamageTickInterval;

        float dmg = damagePerHit;
        float taken = target.SourcelessDamage(dmg, ElementalType.Physical, sandstormDamageTags);
        target.Damage(dmg, ElementalType.Physical, sandstormDamageTags);
        // the no-source Damage() overload doesn't spawn one on its own (unlike the sourced
        // overload) - same manual spawn other weather/environmental damage (e.g. temperature) uses
        DamageIndicator.Spawn(target.transform.position + Vector3.up * 0.25f, taken, ElementalType.Physical, false);
    }

    public override string GetName() => "<color=#E8D9A8>[Weather]: Sandstorm</color>";
    public override string GetDescription() =>
        $"Reduce <color=red><b>Accuracy</b></color> by <color=red><b>{basePenalty * 100f:F0}%</b></color> and deal <color=red><b>{damagePerHit:F0}</b></color> {PlantData.TrueDamageLabel} every <color=red><b>{DamageTickInterval:F0}</b></color> seconds.";
}
