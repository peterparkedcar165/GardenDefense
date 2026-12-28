using UnityEngine;

// Snow Bond, on Snowdrop's bonded partner for as long as the bond lasts: it only shows the bond. the Attack Speed it is named
// after (his skill's max level, while the Ice Beam was on) went on 2026-12-28 (Tommy), when that level became the beam's piercing
public class SnowBondHasteEffect : StatusEffect
{
    private readonly Snowdrop snowdrop;

    public SnowBondHasteEffect(Entity target, Entity source, Snowdrop snowdrop)
        : base(target, float.MaxValue, 1, source)
    {
        this.snowdrop = snowdrop;
        effectType = Type.positive;
        elementalType = ElementalType.Ice;
        sourceStackable = true;
    }

    public override void OnApply() { }

    public override void OnTick(float deltaTime)
    {
        if (snowdrop == null || !snowdrop.IsAlive) duration = 0f;
    }

    public override void OnExpire() { }

    public override string GetName() => "<color=#00FFFF><b>Snow Bond</b></color>";
    public override string GetDescription() =>
        $"Bonded to {(snowdrop != null ? snowdrop.GetName() : "a Snowdrop")}.";
}
