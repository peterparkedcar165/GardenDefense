public class GroundedEffect : StatusEffect
{
    private FlyingInsect flyingInsect;

    // a ground that lands on one still running takes over quietly (Tommy, 2026-12-02: a waterlily hit on a falling
    // flyer reset its fall): the replaced one gives no flight back as it goes, so the fall keeps its speed and drift
    private bool replaced;

    public GroundedEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.negative;
    }

    public override string GetName() => "<color=#8B4513>Grounded</color>";
    public override string GetDescription() => "Prevents flight.";

    public override void OnReapply(StatusEffect previous)
    {
        if (previous is GroundedEffect prev) prev.replaced = true;
    }

    public override void OnApply()
    {
        flyingInsect = target as FlyingInsect;
        // the fall speed is set once, when a ground takes a flyer out of the air; a ground on an insect already
        // falling or walking (one replacing another, a stun mid fall) leaves its fall alone (Tommy, 2026-12-02)
        if (flyingInsect != null && flyingInsect.isFlying)
        {
            flyingInsect.verticalVelocity = 0f;
            // it drifts on as it falls, so it finds the road from where it comes down (Tommy, 2026-12-29)
            flyingInsect.LoseRoad();
        }
        if (target is Insect i) i.fallDamageSource = source;
        flyingInsect?.SetFlight(false);
    }

    public override void OnExpire()
    {
        if (flyingInsect == null || replaced) return;
        flyingInsect.verticalVelocity = 0f;
        flyingInsect.SetFlight(true);
    }
}
