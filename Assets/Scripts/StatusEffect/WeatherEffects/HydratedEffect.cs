// a plant on or next to water on a Hot level (Tommy, 2026-12-10, in place of water holding it at 10): +50% Heat
// Resistance, so the heat warms it more slowly (Plant.UpdateTemperature). Plant.UpdateTemperature puts it on and takes it off.
// an aloe vera's puddle gives its own effect, AloeGellifiedEffect
public class HydratedEffect : StatusEffect
{
    public const float HeatResistanceBonus = 0.5f;

    public HydratedEffect(Entity target) : base(target, float.MaxValue, 1, null)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        durationIsFinal = true;
        climate = true;
    }

    public override void OnApply()
    {
        if (target is Plant plant) plant.heatResistanceAdder += HeatResistanceBonus;
    }

    public override void OnExpire()
    {
        if (target is Plant plant) plant.heatResistanceAdder -= HeatResistanceBonus;
    }

    public override string GetName() => "<color=#4FC3F7><b>Hydrated</b></color>";
    public override string GetDescription() =>
        $"On or next to water: increase <color=#FF8000><b>Heat Resistance</b></color> by <color=green><b>{HeatResistanceBonus * 100f:F0}%</b></color>, so the heat warms it more slowly.";
}
