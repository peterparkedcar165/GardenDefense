// on the plant an Iris protects, for as long as she does (Tommy, 2027-01-01: "make Protecting and Protected both status effects and make
// sure to describe them properly"). it shows what the plant gets, with the numbers of the moment; the Armor, the damage and the rest are
// the Iris's own doing (IrisShield). she has ProtectingEffect. a buff from her, so like every plant that buffs another she gets an assist
// for what this one hits (Plant.AddAssistersTo). one Iris to a plant, so there is never a second. the wording is Claude's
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
        string her = $"the {iris.GetName()}";
        string s = $"Increases <color=#00CED1><b>Armor</b></color> by <color=green><b>{iris.ArmorGivenNow}</b></color>.\n" +
                   $"<color=green><b>{iris.GuardShare * 100f:F0}%</b></color> of direct damage taken is redirected to {her}, who retaliates against direct <b>Melee</b> attacks.";
        if (iris.IsPath1Maxed)
            s += $"\n<b>Status Effects</b> insects would inflict go to {her} instead.";
        if (iris.IsPath2Maxed)
            s += $"\n<color=green><b>{iris.HealShare * 100f:F0}%</b></color> of the <b>Healing</b> either of them receives is also given to the other.";
        return s;
    }
}
