// the dandelion's cyclone slowing the insects too heavy to carry off (Tommy, 2026-12-04: medium ones are pulled in, heavy
// ones only slowed): a flat share off its movement speed while it stands in the cyclone, refreshed every frame it does
// (DandelionCyclone)
public class WindsweptEffect : StatusEffect
{
    private readonly float slowness;
    private float applied;

    public WindsweptEffect(Entity target, float duration, Entity source, float slowness) : base(target, duration, 1, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Wind;
        tags = SlowTags;
        this.slowness = slowness;
    }

    private static readonly EffectTag[] SlowTags = { EffectTag.Slow };

    public override string GetName() => "<color=#B2EBF2>Windswept</color>";
    public override string GetDescription() =>
        $"Caught in a cyclone: <color=green><b>Movement Speed</b></color> reduced by <color=green><b>{slowness * 100f:F0}%</b></color> while inside.";

    public override void OnApply()
    {
        if (!(target is Insect insect)) return;
        applied = slowness + MulchManager.SlowBonusFrom(source);
        insect.movementSpeedMultiplier -= applied;
    }

    public override void OnExpire()
    {
        if (target is Insect insect) insect.movementSpeedMultiplier += applied;
        applied = 0f;
    }
}
