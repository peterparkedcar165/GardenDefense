public class WaterweightEffect : StatusEffect
{
    private readonly float defenseShred;
    private readonly float fallDamageResistanceShred;

    public WaterweightEffect(Entity target, float duration, int level, Entity source, float defenseShred, float fallDamageResistanceShred)
        : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Water;
        this.defenseShred = defenseShred;
        this.fallDamageResistanceShred = fallDamageResistanceShred;
    }

    public override void OnApply()
    {
        StatusIndicator.Spawn(target.transform.position + new UnityEngine.Vector3(0.4f, 0f, 0f), "Waterweight", new UnityEngine.Color(0.3f, 0.7f, 1f));
        target.defenseAdder -= defenseShred;
        target.fallDamageResistanceAdder -= fallDamageResistanceShred;
    }

    public override void OnExpire()
    {
        target.defenseAdder += defenseShred;
        target.fallDamageResistanceAdder += fallDamageResistanceShred;
    }

    public override void OnTick(float deltaTime) { }

    public override string GetName() => "<color=#4FC3F7>Waterweight</color>";
    public override string GetDescription() => $"<color=#00CED1><b>Defense</b></color> reduced by <color=red><b>{defenseShred:F0}</b></color>. <color=#A0522D><b>Fall Damage Resistance</b></color> reduced by <color=red><b>{fallDamageResistanceShred * 100f:F0}%</b></color>.";
}
