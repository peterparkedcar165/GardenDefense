using UnityEngine;

public class FirePrimer : ElementalDebuff
{
    public FirePrimer(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        elementalType = ElementalType.Fire;
    }

    public override string GetName() => "<color=orange>Fire</color>";
    public override string GetDescription() => "Used as a primer to react with other elements";

    protected override void OnPrimerApply()
    {
        Insect insect = (Insect)target;

        if (insect.HasEffect<IcePrimer>())
        {
            insect.RemoveEffect<FirePrimer>();
            insect.RemoveEffect<IcePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Ice, new FractureEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<GrassPrimer>())
        {
            insect.RemoveEffect<FirePrimer>();
            insect.RemoveEffect<GrassPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Grass, new BurnEffect(insect, 6f, 1, source));
        }
        else if (insect.HasEffect<PoisonPrimer>())
        {
            insect.RemoveEffect<FirePrimer>();
            insect.RemoveEffect<PoisonPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Poison, new CorrosionEffect(insect, 12f, 1, source));
        }
        else if (insect.HasEffect<WaterPrimer>())
        {
            insect.RemoveEffect<FirePrimer>();
            insect.RemoveEffect<WaterPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Water, new SteamEffect(insect, 8f, 1, source));
        }
    }
}
