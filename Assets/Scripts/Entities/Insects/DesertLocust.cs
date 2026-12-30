using UnityEngine;

public class DesertLocust : Insect
{
    private const float devourDuration = 12f;
    private DesertLocustData LData => data as DesertLocustData;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
    }

    public override void Attack()
    {
        IAttackable current = target;
        if (current == null) return;
        bool hit = current.ReceiveAttack(attackDamage, this);
        if (hit && Iris.TakerOfEffects(current as Entity) is Entity victim)
            ApplyDevour(victim);
    }

    private void ApplyDevour(Entity victim)
    {
        DevourEffect existing = victim.GetEffect<DevourEffect>();
        if (existing == null)
        {
            victim.ApplyEffect(new DevourEffect(victim, devourDuration, 1, DamageCredit) { minion = AsMinion });
            existing = victim.GetEffect<DevourEffect>();
        }
        existing?.AddStack(attackDamage * (LData?.devourReductionPercent ?? 1f));
    }

    public override string GetAbilityDescription() =>
        $"Attacks inflict Devour, which reduces the target's Max Health equal to " +
        $"<b>{(LData?.devourReductionPercent ?? 1f) * 100f:F0}%</b> of the attack's damage, for <color=green><b>{devourDuration:F0}</b></color> seconds.";
}
