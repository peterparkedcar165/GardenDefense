using UnityEngine;

// colder than comfort (Tommy, 2026-12-10; the name is Claude's proposal): for every degree past it, -2.5% Attack Speed,
// full at 20 degrees past (-50%), and every second True Ice damage of its Max Health: 1% just below comfort, rising
// evenly to 8% at 20 degrees past (Tommy: by how cold, not by how long; was 2 to 10%). none while Frozen Solid
public class FrostbittenEffect : ClimateEffect
{
    public const float AttackSpeedPerDegree = 0.025f;
    public const float DamageAtEdge = 0.01f, DamageAtFull = 0.08f;
    private const float TickInterval = 1f;

    private static readonly DamageTag[] DamageTags = { DamageTag.Weather, DamageTag.DoT };
    private static readonly EffectTag[] Tags = { EffectTag.DoT };

    private float speedScale = 1f;   // the share of Attack Speed left, as applied
    private float tickTimer;

    public FrostbittenEffect(Entity target) : base(target, ElementalType.Ice)
    {
        tags = Tags;
    }

    public float DamageShare => DamageAtEdge + (DamageAtFull - DamageAtEdge) * Share(degreesPast);
    // the share of Attack Speed it takes now
    public float AttackSpeedCut => 1f - speedScale;

    protected override void Apply(float degrees)
    {
        float scale = 1f - AttackSpeedPerDegree * FullAt * Share(degrees);
        target.attackSpeedTotalMultiplier *= scale / speedScale;
        speedScale = scale;
        target.UpdateStats();
    }

    public override void OnTick(float deltaTime)
    {
        // the ice encases a frozen plant: no cold damage, the next tick a full second after the thaw
        if (target.HasEffect<FrozenSolidEffect>()) { tickTimer = 0f; return; }
        tickTimer += deltaTime;
        if (tickTimer < TickInterval) return;
        tickTimer -= TickInterval;
        float dmg = target.maxHealth * DamageShare;
        float taken = target.SourcelessDamage(dmg, DamageType.True, ElementalType.Ice, DamageTags);
        target.Damage(dmg, DamageType.True, ElementalType.Ice, DamageTags);
        // the no source Damage() doesn't show a number on its own (as Sandstorm's)
        DamageIndicator.Spawn(target.transform.position + Vector3.up * 0.25f, taken, ElementalType.Ice, false);
    }

    public override string GetName() => "<color=#00FFFF><b>Frostbitten</b></color>";
    public override string GetDescription() =>
        $"<color=#00FFFF><b>{degreesPast:F1}°</b></color> past comfort. {ComfortText()}" +
        $"Reduce <color=green><b>Attack Speed</b></color> by <color=red><b>{(1f - speedScale) * 100f:F1}%</b></color> and take " +
        $"<color=red><b>{DamageShare * 100f:F1}%</b></color> of <color=#FF6B81><b>Max Health</b></color> as <color=#00FFFF><b>Ice</b></color> " +
        $"True Damage every second. <color=#888888>{AttackSpeedPerDegree * 100f:F1}% Attack Speed per degree, at most {AttackSpeedPerDegree * FullAt * 100f:F0}%; " +
        $"damage {DamageAtEdge * 100f:F0}% just past comfort to {DamageAtFull * 100f:F0}% at {FullAt:F0}° past.</color>";
}
