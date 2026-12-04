public class SaguaroShieldEffect : ShieldEffect
{
    public SaguaroShieldEffect(Entity target, float duration, int level, Entity source, float amount)
        : base(target, duration, level, source, amount)
    {
        elementalType = ElementalType.Poison;
    }

    public override string GetName() => "<color=purple>Saguaro Armor</color>";
}
