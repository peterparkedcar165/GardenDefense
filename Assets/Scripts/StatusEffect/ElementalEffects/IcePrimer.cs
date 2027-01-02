using UnityEngine;

public class IcePrimer : ElementalDebuff
{
    public IcePrimer(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        elementalType = ElementalType.Ice;
    }

    public override string GetName() => "<color=#00FFFF>Ice</color>";
    public override string GetDescription() => "Used as a primer to react with other elements";

    protected override void OnPrimerApply()
    {
        Insect insect = (Insect)target;

        if (insect.HasEffect<FirePrimer>())
        {
            insect.RemoveEffect<IcePrimer>();
            insect.RemoveEffect<FirePrimer>();
            ReactionFlights.Begin(insect, ElementalType.Fire, ElementalType.Ice, new FractureEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<GrassPrimer>())
        {
            insect.RemoveEffect<IcePrimer>();
            insect.RemoveEffect<GrassPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Ice, ElementalType.Grass, new BrittleEffect(insect, 8f, 1, source));
        }
        else if (insect.HasEffect<PoisonPrimer>())
        {
            insect.RemoveEffect<IcePrimer>();
            insect.RemoveEffect<PoisonPrimer>();
            ReactionFlights.Begin(insect, ElementalType.Ice, ElementalType.Poison, new FrostbiteEffect(insect, 6f, 1, source));
        }
        else if (insect.HasEffect<WaterPrimer>())
        {
            if (insect.freezeInternalCooldown <= 0 && !ReactionFlights.Coming<FreezeEffect>(insect))
            {
                insect.RemoveEffect<IcePrimer>();
                insect.RemoveEffect<WaterPrimer>();
                ReactionFlights.Begin(insect, ElementalType.Water, ElementalType.Ice, new FreezeEffect(insect, 3f * (1f + source.elementalAffinity), 1, source));
            }
        }
    }
}
