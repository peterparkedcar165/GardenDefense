// on the plant an Iris protects, for as long as she does (Tommy, 2027-01-01: "make Protecting and Protected both status effects and make
// sure to describe them properly"). it shows what the plant gets, with the numbers of the moment; the Armor, the damage and the rest are
// the Iris's own doing (IrisShield). she has ProtectingEffect. what her max levels add isn't in it (Tommy, same day). a buff from her, so she gets
// an assist for what this one hits (Plant.AddAssistersTo; Tommy, same day: "protecting always counts as an assist"). one Iris to a plant, so there is never a second. the wording is Claude's
public class ProtectedEffect : StatusEffect
{
    private readonly Iris iris;

    public ProtectedEffect(Plant target, Iris iris) : base(target, float.MaxValue, 1, iris)
    {
        this.iris = iris;
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        durationIsFinal = true;
    }

    public override string GetName() => "<color=#4FC3F7>Protected</color>";

    public override string GetDescription()
    {
        if (iris == null) return "";
        return $"Increases <color=#00CED1><b>Armor</b></color> by <color=green><b>{iris.ArmorGivenNow}</b></color>.\n" +
                   $"<color=green><b>{iris.GuardShare * 100f:F0}%</b></color> of direct damage taken is redirected to the {iris.GetName()}, who retaliates against direct <b>Melee</b> attacks.";
    }
}
