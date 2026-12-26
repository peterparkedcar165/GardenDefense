using UnityEngine;

// saguaro defense: the shield his club swing builds on himself at max attack level (Tommy, 2026-12-03: 10% of the damage
// his attacks deal, up to 35% of his max health). one shield that every hit tops up to its cap, lasting until it
// breaks (proposal)
public class SaguaroShieldEffect : ShieldEffect
{
    public override bool IsInfinite => true;

    private float _cap;

    public SaguaroShieldEffect(Entity target, Entity source, float amount, float cap)
        : base(target, float.MaxValue, 1, source, amount)
    {
        _cap = cap;
        this.amount = Mathf.Min(this.amount, cap);
        elementalType = ElementalType.Poison;
    }

    protected override float ShieldCap => _cap;

    // a hit's share added to the shield, scaled by the same heal and shield bonuses a new one gets, never past the cap
    public void TopUp(float raw, float cap)
    {
        _cap = cap;
        float bonus = source != null ? source.healingBonus : 0f;
        amount = Mathf.Min(cap, amount + raw * (1f + target.healingReceived) * (1f + bonus));
    }

    public override string GetName() => "<color=purple>Saguaro Armor</color>";
}
