using UnityEngine;

public class CaveSpider : Insect
{
    private CaveSpiderData CSData => data as CaveSpiderData;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        aggressivity = Aggressivity.Low;
    }

    public override void Attack()
    {
        IAttackable current = target;
        if (current == null) return;
        bool hit = current.ReceiveAttack(attackDamage, this);
        if (hit && Iris.TakerOfEffects(current as Entity) is Entity victim)
            victim.ApplyEffect(new WebbedEffect(victim, CSData?.webbedDuration ?? 3f, 1, DamageCredit) { minion = AsMinion });
    }

    public override string GetAbilityDescription() =>
        $"Attacks inflict Webbed for <b>{(CSData?.webbedDuration ?? 3f):F0}</b> seconds, " +
        "restricting any attacks or skill usage.";
}
