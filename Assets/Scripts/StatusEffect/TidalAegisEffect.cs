using UnityEngine;

// the shield the Iris's skill puts on her and on the plant she protects (Tommy, 2026-12-31: "shields herself and her protected plant
// for X seconds, during this time her self regeneration is doubled, and increase fire resistance by 35%"). both get the Fire Resistance
// (Claude's reading), each for as long as its own shield holds ("if the shield breaks, the bonus regeneration and fire resistance must
// be gone", Tommy, same day). she looks for this one on herself when she regenerates (Iris.RegenPercentPerSecond). the name is Claude's
public class TidalAegisEffect : ShieldEffect
{
    private readonly float _fireResistance;

    public TidalAegisEffect(Entity target, float duration, int level, Entity source, float amount, float fireResistance)
        : base(target, duration, level, source, amount)
    {
        elementalType = ElementalType.Water;
        _fireResistance = fireResistance;
    }

    public override void OnApply()
    {
        base.OnApply();
        target.fireResistanceAdder += _fireResistance;
    }

    // when it breaks as well as when its time is up
    public override void OnExpire()
    {
        target.fireResistanceAdder -= _fireResistance;
        base.OnExpire();
    }

    // Lingering Tide (Plant Growth, Claude's proposal): what is left of it when its time is up heals the plant that had it. it had the
    // healing bonuses of both already, and Heal counts them again
    public override void OnNaturalExpire()
    {
        base.OnNaturalExpire();
        if (amount <= 0f || source is not Plant iris || !SkillTreeManager.HasUnlock(iris, Iris.LingeringMireUnlock)) return;
        target.Heal(amount / Mathf.Max(0.01f, (1f + target.healingReceived) * (1f + source.healingBonus)), source);
    }

    public override string GetName() => "<color=#4FC3F7>Tidal Aegis</color>";
    protected override string GetShieldDetails() =>
        $"Increases <color=orange><b>Fire Resistance</b></color> by <color=green><b>{_fireResistance * 100f:F0}%</b></color>." +
        (target == source ? " Self regeneration is doubled." : "");
}
