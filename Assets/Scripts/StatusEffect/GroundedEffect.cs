public class GroundedEffect : StatusEffect
{
    private FlyingInsect flyingInsect;

    // a ground that lands on one still running takes over without starting the fall again (Tommy, 2026-12-02: a
    // waterlily hit on a falling flyer reset its fall). the replaced one gives no flight back as it goes, and the new
    // one keeps the fall's speed and drift instead of zeroing them
    private bool replaced;
    private bool inherited;

    public GroundedEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.negative;
    }

    public override string GetName() => "<color=#8B4513>Grounded</color>";
    public override string GetDescription() => "Prevents flight.";

    public override void OnReapply(StatusEffect previous)
    {
        if (previous is GroundedEffect prev)
        {
            prev.replaced = true;
            inherited = true;
        }
    }

    public override void OnApply()
    {
        if (target is Insect i)
        {
            if (!inherited) i.verticalVelocity = 0f;
            i.fallDamageSource = source;
        }
        flyingInsect = target as FlyingInsect;
        flyingInsect?.SetFlight(false);
    }

    public override void OnExpire()
    {
        if (flyingInsect == null || replaced) return;
        flyingInsect.verticalVelocity = 0f;
        flyingInsect.SetFlight(true);
    }
}
