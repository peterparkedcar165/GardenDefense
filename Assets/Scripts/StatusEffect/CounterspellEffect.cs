using UnityEngine;

// the Dandelion's Counterspell (plant growth 5.1, Tommy 2026-12-05, GD - Dandelion Plant Growth Prompt): once a projectile
// he caught is sent back, flat attack speed for his next few wand bolts (Dandelion.SpendCounterspell takes them off and
// ends it with the last). it lasts until they're used
public class CounterspellEffect : StatusEffect
{
    private readonly float attackSpeedBonus;
    public int attacksLeft;

    public CounterspellEffect(Entity target, Entity source, float attackSpeedBonus, int attacks)
        : base(target, float.PositiveInfinity, 1, source)
    {
        this.attackSpeedBonus = attackSpeedBonus;
        attacksLeft = attacks;
        effectType = Type.positive;
        elementalType = ElementalType.Wind;
    }

    public override void OnApply() => target.attackSpeedAdder += attackSpeedBonus;
    public override void OnExpire() => target.attackSpeedAdder -= attackSpeedBonus;

    public override string GetName() => "<color=#B2EBF2>Counterspell</color>";
    public override string GetDescription() =>
        $"Increase <color=green><b>Attack Speed</b></color> by <color=green><b>{attackSpeedBonus:0.##}</b></color> for the next <color=green><b>{attacksLeft}</b></color> {(attacksLeft == 1 ? "attack" : "attacks")}.";
}
