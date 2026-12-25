using System.Collections.Generic;
using UnityEngine;

// Twin Pod (Tommy, 2026-12-25, GD - Poison Shroom Toxin and Twin Pod Prompt): after its plant fires this many attacks,
// the next attack also fires at another insect. like Echo Seed, but only for projectile attacks, a Shooter's or a
// Lobber's (Tommy: "ONLY works for projectile attacks from shooters, and also works for lobbers"); the plants whose
// attack is a beam, an instant hit or a breath can't use it (Plant.FiresTwinShots), so it never drops for them
[CreateAssetMenu(fileName = "TwinPodMulch", menuName = "Scriptable Objects/Mulch/Twin Pod")]
public class TwinPodMulchData : MulchData
{
    [Tooltip("after this many attacks, the next attack also fires at another insect (Tommy: 4, 3, 2)")]
    public TierValue everyAttacks = new TierValue(4f, 3f, 2f);

    public override MulchEffect CreateEffect(MulchItem item) => new TwinPodMulchEffect(this, item);

    public override string GetDescription(MulchItem item)
    {
        int n = Mathf.Max(1, everyAttacks.GetInt(item.rarity));
        return $"After every {Green(n.ToString())} {Kw("Attacks", "green")}, the next attack also fires at another insect.";
    }

    // a plant in the loadout whose attack is a projectile, a Shooter's or a Lobber's
    public override bool IsUseful(List<PlantData> loadout)
    {
        if (loadout == null) return false;
        foreach (PlantData plant in loadout)
            if (FiresTwinShots(plant)) return true;
        return false;
    }

    public override string UsefulFor => "a Shooter or a Lobber whose attack is a projectile";

    public static bool FiresTwinShots(PlantData plant) =>
        plant != null && (plant.attackStyle == AttackStyle.Shooter || plant.attackStyle == AttackStyle.Lobber)
        && plant.plantPrefab != null && plant.plantPrefab.FiresTwinShots;
}
