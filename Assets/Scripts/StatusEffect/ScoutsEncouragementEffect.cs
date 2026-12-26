// the Scout Ant's aura: flat Movement Speed on an insect, or a share of its Attack Speed on a plant near a Mind Controlled one
// (Tommy, 2026-12-26: "except for plants it will increase attack speed")
public class ScoutsEncouragementEffect : StatusEffect
{
    private readonly float speedBonus;

    public ScoutsEncouragementEffect(Entity target, float duration, int level, Entity source, float speedBonus)
        : base(target, duration, level, source)
    {
        effectType = Type.positive;
        this.speedBonus = speedBonus;
    }

    public override void OnApply()
    {
        if (target is Insect insect)
            insect.movementSpeedAdder += speedBonus;
        else
            target.attackSpeedMultiplier += speedBonus;
    }

    public override void OnExpire()
    {
        if (target is Insect insect)
            insect.movementSpeedAdder -= speedBonus;
        else
            target.attackSpeedMultiplier -= speedBonus;
    }

    public override string GetName() => "<color=#8B4513>Scout's Encouragement</color>";
    public override string GetDescription() => target is Insect
        ? $"<color=green><b>Movement Speed</b></color> increased by <color=green><b>{speedBonus:F1}</b></color> by a nearby Scout Ant."
        : $"<color=green><b>Attack Speed</b></color> increased by <color=green><b>{speedBonus * 100f:0.#}%</b></color> by a nearby Scout Ant.";
}
