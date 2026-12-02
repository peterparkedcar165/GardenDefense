using UnityEngine;

// Caster (Tommy, 2026-12-02): this plant's Skill Cooldown Reduction goes up by 8% / 16% / 32%
[CreateAssetMenu(fileName = "CasterMulch", menuName = "Scriptable Objects/Mulch/Caster")]
public class CasterMulchData : MulchData
{
    [Tooltip("skill cooldown reduction this plant gains, e.g. 0.08 = 8% of its base skill cooldown off")]
    public TierValue cooldownReduction = new TierValue(0.08f, 0.16f, 0.32f);

    public override MulchEffect CreateEffect(MulchItem item) => new CasterMulchEffect(this, item);

    // only a plant with a skill cooldown can use it
    public override bool IsUseful(System.Collections.Generic.List<PlantData> loadout)
    {
        if (loadout != null)
            foreach (PlantData plant in loadout)
                if (plant != null && plant.baseSkillCooldown > 0f) return true;
        return false;
    }

    public override string UsefulFor => "A plant with a skill cooldown";

    public override string GetDescription(MulchItem item)
    {
        MulchTier r = item.rarity;
        return $"Increase {Kw("Skill Cooldown Reduction", "green")} by {Green(Pct(cooldownReduction.Get(r)))}.";
    }
}
