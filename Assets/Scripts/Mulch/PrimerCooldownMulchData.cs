using System.Collections.Generic;
using UnityEngine;

// Reaction Adept (class and asset names kept from when it was Primer Cooldown Reduction): primers
// this plant lands start the insect's element cooldown some seconds shorter (Tommy, 2026-11-21: a
// flat cut in seconds, it was a percentage)
[CreateAssetMenu(fileName = "PrimerCooldownMulch", menuName = "Scriptable Objects/Mulch/Reaction Adept")]
public class PrimerCooldownMulchData : MulchData
{
    [Tooltip("seconds taken off the element cooldown an insect gets when this plant puts a primer on it. never below zero")]
    public TierValue cooldownReduction = new TierValue(2f, 4f, 8f);

    public override MulchEffect CreateEffect(MulchItem item) => new PrimerCooldownMulchEffect(this, item);

    // a reaction needs two elements (Tommy, 2026-11-29): it only drops when the plants brought into the level hold more
    // than one element (Physical doesn't count, it puts no primer on)
    public override bool IsUseful(List<PlantData> loadout)
    {
        HashSet<ElementalType> elements = new HashSet<ElementalType>();
        if (loadout != null)
            foreach (PlantData plant in loadout)
                if (plant != null && plant.elementalType != ElementalType.Physical) elements.Add(plant.elementalType);
        return elements.Count > 1;
    }

    public override string UsefulFor => "Plants of two different elements";

    public override string GetDescription(MulchItem item)
    {
        MulchTier r = item.rarity;
        return $"Reduce the cooldown of your elemental primer on insects by {Green(cooldownReduction.Get(r).ToString("0.#"))} seconds.";
    }
}
