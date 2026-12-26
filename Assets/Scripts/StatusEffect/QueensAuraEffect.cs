// Queen Ant's own aura buff (see QueenAnt.ApplyQueensAura) - same regen-over-time base as any other
// RegenerationEffect, plus a flat Defense grant on top while it's up. on ants, or on the garden's insects and plants
// from a Mind Controlled one
public class QueensAuraEffect : RegenerationEffect
{
    private readonly float defenseBonus;

    public QueensAuraEffect(Entity target, float duration, int level, Entity source, float healingPerSecond, float defenseBonus, float tickInterval = 1f)
        : base(target, duration, level, source, healingPerSecond, tickInterval)
    {
        this.defenseBonus = defenseBonus;
        // only one Queen's Aura at a time, regardless of how many Queen Ants are in range -
        // overrides RegenerationEffect's own default of true (which lets independent sources,
        // e.g. two different healer plants, each keep their own stacked instance)
        sourceStackable = false;
    }

    // deliberately skips base.OnApply() - that spawns RegenerationEffect's own "Regeneration"
    // status indicator, which would otherwise pop up constantly since this effect keeps getting
    // reapplied every scan tick to every ant in range
    public override void OnApply()
    {
        target.defenseAdder += defenseBonus;
    }

    public override void OnExpire()
    {
        target.defenseAdder -= defenseBonus;
    }

    // still in range: it runs on, with a share of the max health its target has by now (a plant's grows with its upgrades)
    public void Refresh(float newDuration, float newHealingPerSecond)
    {
        duration = newDuration;
        healingPerSecond = newHealingPerSecond;
    }

    public override string GetName() => "<color=#FFD700>Queen's Aura</color>";
    public override string GetDescription() =>
        $"Recovering <color=#88FF88><b>{healingPerSecond:F0}</b></color> health per second, and <color=#00CED1><b>+{defenseBonus:F0} Defense</b></color>, from a nearby Queen Ant.";
}
