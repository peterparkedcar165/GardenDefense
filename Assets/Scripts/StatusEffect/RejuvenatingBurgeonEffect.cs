using UnityEngine;

public class RejuvenatingBurgeonEffect : RegenerationEffect
{
    // armor the plant holds for as long as the burgeon lasts, taken back when it ends or refreshes
    private readonly float armorBonus;

    public RejuvenatingBurgeonEffect(Entity target, float duration, int level, Entity source, float healPerTick, float tickInterval, float armorBonus = 0f)
        : base(target, duration, level, source,
               healingPerSecond: healPerTick,
               tickInterval: tickInterval)
    {
        elementalType = ElementalType.Grass;
        this.armorBonus = armorBonus;
    }

    // the blossom on the ground under its target (BurgeonBlossom; Tommy, 2027-01-01) opens, pulses and ends with it
    public float HealEvery => TickInterval;

    public override void OnApply()
    {
        target.armorAdder += armorBonus;
        BurgeonBlossom.Hold(this);
    }

    public override void OnExpire()
    {
        target.armorAdder -= armorBonus;
        BurgeonBlossom.Release(this);
    }

    protected override void HealTick(float share)
    {
        float amount = healingPerSecond * share;
        HealTarget(amount);
        BurgeonBlossom.Healed(this);
        // the heal goes on after rhodiola dies or is uprooted; only a living rhodiola gets anything
        // back ("is" skips unity's destroyed check, so test it with != null as well): with her passive at max
        // level, her burgeon on any plant, herself included, fills her golden sap (Tommy, 2026-11-27)
        if (source is Rhodiola rhodiola && rhodiola != null && rhodiola.IsAlive && rhodiola.BurgeonFillsSap && target is Plant)
            rhodiola.AddSap(amount);
    }

    public override string GetName()        => "<color=green><b>Rejuvenating Burgeon</b></color>";
    public override string GetDescription() =>
        $"Recovering <color=green><b>{Mathf.RoundToInt(healingPerSecond)}</b></color> health every <color=green><b>{TickInterval:0.##}s</b></color>." +
        (armorBonus > 0f ? $" Grants <color=#00CED1><b>+{armorBonus:F0} Armor</b></color>." : "");
}
