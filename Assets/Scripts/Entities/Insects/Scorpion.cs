using UnityEngine;

public class Scorpion : Insect
{
    public float venomDPS      = 16f;
    public float venomDuration = 12f;

    private ScorpionData SData => data as ScorpionData;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        aggressivity   = Aggressivity.Low;
        if (SData != null)
        {
            venomDPS      = SData.venomDPS;
            venomDuration = SData.venomDuration;
        }
    }

    public override void Attack()
    {
        IAttackable current = target;
        if (current == null) return;
        bool hit = current.ReceiveAttack(attackDamage, this);
        Entity victim = current as Entity;
        if (hit && victim != null && current.IsAlive)
            victim.ApplyEffect(new VenomEffect(victim, venomDuration, 1, this, venomDPS));
    }

    public override string GetAbilityDescription() =>
        $"Attacks apply Venom, dealing <color=purple><b>{(SData?.venomDPS ?? venomDPS):F0}</b></color> " +
        $"{PlantData.DamageLabel(ElementalType.Poison)} per second for <b>{(SData?.venomDuration ?? venomDuration):F0}</b> seconds.";
}
