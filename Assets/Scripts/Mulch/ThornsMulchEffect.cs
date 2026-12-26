// an insect's melee attack landing on its plant (Entity.OnEntityHit, Attack and Melee tagged, not damage over time) hurts
// that insect back with true Physical damage, sourced to the plant
public class ThornsMulchEffect : MulchEffect
{
    private static readonly DamageTag[] ThornTags = { DamageTag.PassiveDamage, DamageTag.True };

    private readonly ThornsMulchData typedData;
    private bool listening;
    // what its thorns took off insects this level
    private float dealt;

    public ThornsMulchEffect(ThornsMulchData data, MulchItem item) : base(item)
    {
        typedData = data;
    }

    public override void Activate()
    {
        if (listening) return;
        listening = true;
        Entity.OnEntityHit += HandleHit;
    }

    public override void Deactivate()
    {
        if (!listening) return;
        listening = false;
        Entity.OnEntityHit -= HandleHit;
    }

    public override string GetStatus() => $"Thorns damage dealt: {dealt:0}";

    private void HandleHit(EntityEventData hit)
    {
        if (!OwnerAlive || hit.target != Owner || hit.source is not Insect attacker || !attacker.IsAlive) return;
        if (attacker.team == Team.Friendly) return;
        // only melee attacks (Tommy, 2026-11-21), whatever their element (Claude's proposal, 2026-12-26; only the physical
        // ones while hits had a type): a ranged hit doesn't prick the attacker
        if (!Entity.HasTag(hit.tags, DamageTag.Attack) || !Entity.HasTag(hit.tags, DamageTag.Melee)
            || Entity.HasTag(hit.tags, DamageTag.DoT)) return;
        dealt += DealDamage(attacker, V(typedData.damage), ElementalType.Physical, Owner, ThornTags);
    }
}
