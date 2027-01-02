using UnityEngine;

// what shows wherever a heal lands (Entity.Heal): little crosses and sparkles that rise, and light that washes up whoever is healed
// (HealLight; Tommy, 2027-01-01, GD - Healing Particles Prompt: "regular healing particle (generic), may be able to recolor it based on
// the plant/effect/element", "for the healing, go with Healing 1"). which heal has which colour is all in here. the old burst
// (HealParticles in Resources) is unused since
public static class HealParticleEffect
{
    // a colour: its hue, 0 to 360, and how colourful it is, 0 to 1 (HealLight.hlsl). the green is Tommy's, the others are the colours of
    // his page, and which of them is whose is the prompt's proposal
    private static readonly Vector2 Green = new Vector2(125f, 0.9f), Fire = new Vector2(28f, 0.96f), Water = new Vector2(202f, 0.88f),
        Ice = new Vector2(186f, 0.95f), Wind = new Vector2(172f, 0.38f), Poison = new Vector2(284f, 0.78f), Lifesteal = new Vector2(350f, 0.85f);

    public static void Spawn(Entity target, float amount, Entity giver = null, HealTag[] tags = null) => HealLight.Begin(target, amount, Colour(giver, tags));

    private static Vector2 Colour(Entity giver, HealTag[] tags)
    {
        if (Entity.HasHealTag(tags, HealTag.Lifesteal)) return Lifesteal;
        // the Aloe Vera's heals are green like her gel, not the blue of a Water plant (a proposal of GD - Aloe Vera Gel Prompt, 2027-01-02)
        if (giver is not Plant plant || plant is AloeVera) return Green;
        return plant.elementalType switch
        {
            ElementalType.Fire => Fire,
            ElementalType.Water => Water,
            ElementalType.Ice => Ice,
            ElementalType.Wind => Wind,
            ElementalType.Poison => Poison,
            _ => Green,
        };
    }
}
