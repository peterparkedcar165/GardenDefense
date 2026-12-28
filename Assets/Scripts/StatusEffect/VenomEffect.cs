using UnityEngine;

// the Scorpion's, on whatever it hits: a plant, an insect that was turned, the Acorn Knight's Buckler, and from a Scorpion
// under Mind Control any insect, as the Poison Shroom's (StatusEffect.minion). until 2026-12-27 its damage only worked on
// plants: on an insect it showed and did nothing
public class VenomEffect : StatusEffect
{
    // shared by every instance and every tick: nothing writes into them
    private static readonly EffectTag[] DotEffectTags = { EffectTag.DoT };
    private static readonly DamageTag[] TickTags = { DamageTag.DoT };
    private static readonly DamageTag[] MinionTickTags = { DamageTag.DoT, DamageTag.SkillDamage, DamageTag.MinionDamage };

    private readonly float damagePerSecond;
    // the shared over time timing (OverTimeTicker): a tick every half second
    private readonly OverTimeTicker ticks = new OverTimeTicker(0.5f);

    public VenomEffect(Entity target, float duration, int level, Entity source, float damagePerSecond)
        : base(target, duration, level, source)
    {
        this.damagePerSecond = damagePerSecond;
        effectType = Type.negative;
        elementalType = ElementalType.Poison;
        sourceStackable = true;
        tags = DotEffectTags;
    }

    public override void OnApply()
    {
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Venom", new Color(0.6f, 0.2f, 0.8f));
    }

    public override void OnTick(float deltaTime)
    {
        if (!Entity.IsLiving(target)) return;
        int due = ticks.Advance(deltaTime);
        for (int i = 0; i < due && Entity.IsLiving(target); i++) DealTick(1f);
    }

    public override void OnNaturalExpire()
    {
        float share = ticks.LeftoverShare(duration);
        if (share > 0.0001f && Entity.IsLiving(target)) DealTick(share);
    }

    private void DealTick(float share) =>
        target.Damage(damagePerSecond * ticks.baseInterval * share, DamageType.Magic, ElementalType.Poison, source, minion is null && source.DotCanCrit,
            minion is null ? TickTags : MinionTickTags, striker: minion);

    public override string GetName() => "<color=purple>Venom</color>";
    public override string GetDescription() => $"Inflicts <color=green><b>{damagePerSecond:F0}</b></color> <color=purple>Poison</color> <color=#FFB6C1>Magic</color> damage per second.";
}
