public class HelleboreAuraEffect : PlantAuraBuffEffect
{
    private readonly float defenseBonus;

    public HelleboreAuraEffect(Entity target, int level, Plant source, float range, float defenseBonus)
        : base(target, level, source, range)
    {
        this.defenseBonus = defenseBonus;
        effectType      = Type.positive;
        elementalType   = ElementalType.Poison;
        sourceStackable = true;
    }

    public override void OnApply()  => target.defenseAdder += defenseBonus;
    public override void OnExpire() => target.defenseAdder -= defenseBonus;

    public override string GetName() => "<color=purple>Hellebore's Protection</color>";
    public override string GetDescription() =>
        $"<color=#00CED1><b>Defense</b></color> increased by <color=#00CED1><b>{(int)defenseBonus}</b></color>.";
}
