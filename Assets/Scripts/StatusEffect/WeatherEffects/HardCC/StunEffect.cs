public class StunEffect : HardCrowdControl
{
    public StunEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        // for stun, nothing occurs.
        effectType = Type.negative;
    }

    public override string GetName() => "<color=#FFD700>Stun</color>";
    public override string GetDescription() => "Prevent any action.";

    // stars circle over whoever is Stunned, whoever it is from (Tommy, 2027-01-02)
    public override void OnApply() => StunLight.On(target);

    public override void OnExpire()
    {
    }
}
