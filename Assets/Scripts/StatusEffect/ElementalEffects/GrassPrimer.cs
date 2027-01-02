using UnityEngine;

public class GrassPrimer : ElementalDebuff
{
    public GrassPrimer(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        elementalType = ElementalType.Grass;
    }

    public override string GetName() => "<color=green>Grass</color>";
    public override string GetDescription() => "Used as a primer to react with other elements";

    protected override void OnPrimerApply()
    {
        Insect insect = (Insect)target;

        if (insect.HasEffect<FirePrimer>())
        {
            insect.RemoveEffect<GrassPrimer>();
            insect.RemoveEffect<FirePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Grass, new BurnEffect(insect, 6f, 1, source));
        }
        else if (insect.HasEffect<IcePrimer>())
        {
            insect.RemoveEffect<GrassPrimer>();
            insect.RemoveEffect<IcePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Ice, ElementalType.Grass, new BrittleEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<PoisonPrimer>())
        {
            insect.RemoveEffect<GrassPrimer>();
            insect.RemoveEffect<PoisonPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Grass, ElementalType.Poison, new PoisonedEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<WaterPrimer>())
        {
            if (insect.germinateInternalCooldown <= 0 && !ReactionFlights.Coming<GerminateEffect>(insect))
            {
                insect.RemoveEffect<GrassPrimer>();
                insect.RemoveEffect<WaterPrimer>();
                ReactionFlights.Begin(insect, ElementalType.Water, ElementalType.Grass, new GerminateEffect(insect, 2f, 1, source));
            }
        }
    }
}
