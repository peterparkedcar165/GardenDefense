using UnityEngine;

public class PoisonPrimer : ElementalDebuff
{
    public PoisonPrimer(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        elementalType = ElementalType.Poison;
    }

    public override string GetName() => "<color=purple>Poison</color>";
    public override string GetDescription() => "Used as a primer to react with other elements";

    protected override void OnPrimerApply()
    {
        Insect insect = (Insect)target;

        if (insect.HasEffect<IcePrimer>())
        {
            insect.RemoveEffect<PoisonPrimer>();
            insect.RemoveEffect<IcePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Ice, ElementalType.Poison, new FrostbiteEffect(insect, 6f, 1, source));
        }
        else if (insect.HasEffect<FirePrimer>())
        {
            insect.RemoveEffect<PoisonPrimer>();
            insect.RemoveEffect<FirePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Poison, new CorrosionEffect(insect, 12f, 1, source));
        }
        else if (insect.HasEffect<GrassPrimer>())
        {
            insect.RemoveEffect<PoisonPrimer>();
            insect.RemoveEffect<GrassPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Grass, ElementalType.Poison, new PoisonedEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<WaterPrimer>())
        {
            insect.RemoveEffect<PoisonPrimer>();
            insect.RemoveEffect<WaterPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Water, ElementalType.Poison, new SludgeEffect(insect, 4f, 1, source));
        }
    }
}
