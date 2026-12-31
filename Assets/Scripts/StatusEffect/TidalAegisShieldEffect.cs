// the shield of the Iris's Tidal Aegis. TidalAegisEffect puts it on, lasts as long and shows what is left of it
public class TidalAegisShieldEffect : ShieldEffect
{
    // the time it is given is final: TidalAegisEffect's own, already lengthened
    public TidalAegisShieldEffect(Entity target, float duration, Entity source, float amount)
        : base(target, duration, 1, source, amount)
    {
        this.duration = duration;
        durationIsFinal = true;
        elementalType = ElementalType.Water;
        visible = false;
    }

    // Lingering Tide (Plant Growth, Claude's proposal): what is left of it when its time is up heals the plant that had it. it had the
    // healing bonuses of both already, and Heal counts them again
    public override void OnNaturalExpire()
    {
        base.OnNaturalExpire();
        if (amount <= 0f || source is not Plant iris || !SkillTreeManager.HasUnlock(iris, Iris.LingeringMireUnlock)) return;
        target.Heal(amount / UnityEngine.Mathf.Max(0.01f, (1f + target.healingReceived) * (1f + source.healingBonus)), source);
    }

    public override string GetName() => "<color=#4FC3F7>Tidal Aegis</color>";
}
