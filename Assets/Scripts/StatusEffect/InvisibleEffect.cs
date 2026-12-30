// the Leaf Assassin unseen (Tommy, 2026-12-29, GD - Leaf Assassin Prompt: "killing an insect turns him Invisible for 6 seconds"):
// every insect forgets him as it begins, and none can notice or target him while it lasts. attacking doesn't end it
public class InvisibleEffect : StatusEffect
{
    public InvisibleEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Grass;
    }

    public override void OnApply()
    {
        if (target is LeafAssassin assassin) assassin.Unnotice();
    }

    public override string GetName() => "<color=green>Invisible</color>";
    public override string GetDescription() => "Insects cannot see or target him.";
}
