using UnityEngine;

// the Iris's skill on her or on the plant she protects (Tommy, 2026-12-31: "shields herself and her protected plant for X seconds,
// during this time her self regeneration is doubled, and increase fire resistance by 35%"): the time it lasts and the Fire Resistance,
// both of them have it (Claude's reading). its shield is an effect of its own, not listed next to this one, so the time runs on when
// the shield breaks. she looks for this effect on herself when she regenerates (Iris.RegenPercentPerSecond). the name is Claude's
public class TidalAegisEffect : StatusEffect
{
    private readonly float _amount, _fireResistance;
    private TidalAegisShieldEffect _shield;

    public TidalAegisEffect(Entity target, float duration, int level, Entity source, float amount, float fireResistance)
        : base(target, duration, level, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        _amount = amount;
        _fireResistance = fireResistance;
        // it is as long as its shield, so what lengthens a shield lengthens it
        if (source != null) this.duration *= 1f + source.shieldDuration;
    }

    public float ShieldLeft => _shield != null && target != null && target.activeEffects.Contains(_shield) ? _shield.amount : 0f;

    public override void OnApply()
    {
        target.fireResistanceAdder += _fireResistance;
        // one from before is replaced
        target.RemoveEffect<TidalAegisShieldEffect>();
        _shield = new TidalAegisShieldEffect(target, duration, source, _amount);
        target.ApplyEffect(_shield);
    }

    public override void OnExpire() => target.fireResistanceAdder -= _fireResistance;

    public override string GetName() => "<color=#4FC3F7>Tidal Aegis</color>";
    public override string GetDescription()
    {
        string text = $"Increases <color=orange><b>Fire Resistance</b></color> by <color=green><b>{_fireResistance * 100f:F0}%</b></color>.";
        if (target == source) text += " Self regeneration is doubled.";
        return text + $"\n\nShield Health: [<color=grey><b>{ShieldLeft:F0}/{(_shield != null ? _shield.originalAmount : 0f):F0}</b></color>]";
    }
}
