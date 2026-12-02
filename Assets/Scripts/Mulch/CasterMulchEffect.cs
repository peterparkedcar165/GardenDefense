using UnityEngine;

// through the normal stat (StatType.SkillCooldown, Plant.skillCooldownReductionMultiplier): its share of the base skill
// cooldown comes off with the plant's other reductions, never below a fifth of the base (Plant.UpdateStats)
public class CasterMulchEffect : MulchEffect
{
    private readonly CasterMulchData typedData;
    private float reduction;

    public CasterMulchEffect(CasterMulchData data, MulchItem item) : base(item)
    {
        typedData = data;
    }

    public override void Activate()
    {
        if (Owner == null) return;
        reduction = V(typedData.cooldownReduction);
        PlantStatApplier.Apply(Owner, StatType.SkillCooldown, reduction);
    }

    public override void Deactivate()
    {
        if (Owner != null) PlantStatApplier.Apply(Owner, StatType.SkillCooldown, -reduction);
        reduction = 0f;
    }

    // its plant's skill cooldown now, and what it would be without it (Plant.UpdateStats's formula with its part taken out)
    public override string GetStatus()
    {
        if (Owner == null || Owner.baseSkillCooldown <= 0f) return null;
        float b = Owner.baseSkillCooldown;
        float without = Mathf.Max(b * 0.2f, b - Owner.skillCooldownReductionAdder - b * (Owner.skillCooldownReductionMultiplier - reduction));
        return $"Skill Cooldown: {Owner.skillCooldown:0.#}s ({without:0.#}s without it)";
    }
}
