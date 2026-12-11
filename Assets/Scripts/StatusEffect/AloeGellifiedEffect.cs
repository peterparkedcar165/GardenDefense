// a plant standing in an aloe vera's puddle (Tommy, 2026-12-11: her own effect, not Hydrated): +50% Heat Resistance, so
// the heat warms it more slowly. AloePuddle puts it on while the plant is in one of her puddles and takes it off when it
// isn't. it is hers, not the weather's, so it holds on every level, and it adds to Hydrated
public class AloeGellifiedEffect : StatusEffect
{
    public const float HeatResistanceBonus = 0.5f;
    public const string TextColor = "#7CD992";

    public AloeGellifiedEffect(Entity target, Entity source) : base(target, float.MaxValue, 1, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        durationIsFinal = true;
    }

    public override void OnApply()
    {
        if (target is Plant plant) plant.heatResistanceAdder += HeatResistanceBonus;
    }

    public override void OnExpire()
    {
        if (target is Plant plant) plant.heatResistanceAdder -= HeatResistanceBonus;
    }

    public override string GetName() => $"<color={TextColor}><b>Aloe Gellified</b></color>";
    public override string GetDescription() =>
        $"In an Aloe Vera's puddle: increase <color=#FF8000><b>Heat Resistance</b></color> by <color=green><b>{HeatResistanceBonus * 100f:F0}%</b></color>, so the heat warms it more slowly.";
}
