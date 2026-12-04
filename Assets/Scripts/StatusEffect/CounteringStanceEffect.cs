// Saguaro's Skill: Countering Stance. While active, grants flat Physical Resistance, and a melee hit
// on him hits the attacker back for a share of its Base Attack Damage plus a share of his Armor
// (Saguaro.HandleIncomingHit, Saguaro.CounterReflectPercent and CounterArmorScalingPercent).
// lives entirely on its own timer: the self-shield cast alongside it (SaguaroShieldEffect) is a
// separate effect with its own lifetime, so the shield breaking early doesn't cut this short
public class CounteringStanceEffect : StatusEffect
{
    public const float PhysicalResistanceBonus = 0.15f;

    public CounteringStanceEffect(Entity target, float duration, int level, Entity source)
        : base(target, duration, level, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Poison;
    }

    public override string GetName() => "<color=purple><b>Countering Stance</b></color>";
    // what the hit back really is (Tommy, 2026-12-02: texts match the actual values)
    public override string GetDescription()
    {
        Saguaro saguaro = target as Saguaro;
        string back = saguaro != null
            ? $"<color=green><b>{saguaro.CounterReflectPercent * 100f:F0}%</b></color> of its Base Attack Damage plus <color=#00CED1><b>{saguaro.CounterArmorScalingPercent * 100f:F0}%</b></color> of his Armor"
            : "a share of its Base Attack Damage plus a share of his Armor";
        return $"Gains <color=green><b>{PhysicalResistanceBonus * 100f:F0}%</b></color> Physical Resistance. Taking melee damage hits the attacker back for {back}.";
    }
}
