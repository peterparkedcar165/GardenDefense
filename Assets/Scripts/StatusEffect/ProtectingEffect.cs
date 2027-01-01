// on the Iris for as long as she protects a plant (Tommy, 2027-01-01: "make Protecting and Protected both status effects and make sure to
// describe them properly"). it shows what she does for it, with the numbers of the moment; the doing is the Iris's own (IrisShield).
// the plant has ProtectedEffect. a buff, as Discoveries only knows buffs, debuffs and primers, and the wording are Claude's
public class ProtectingEffect : StatusEffect
{
    private readonly Iris iris;
    private readonly Plant plant;

    public ProtectingEffect(Iris iris, Plant plant) : base(iris, float.MaxValue, 1, iris)
    {
        this.iris = iris;
        this.plant = plant;
        effectType = Type.positive;
        elementalType = ElementalType.Water;
        durationIsFinal = true;
    }

    public override string GetName() => "<color=#4FC3F7>Protecting</color>";

    public override string GetDescription()
    {
        if (iris == null || plant == null) return "";
        string s = $"Takes <color=green><b>{iris.GuardShare * 100f:F0}%</b></color> of the direct damage dealt to the {plant.GetName()}, gives it <color=green><b>{iris.ArmorGivenNow}</b></color> <color=#00CED1><b>Armor</b></color>, and retaliates against direct <b>Melee</b> attacks on it.\n" +
                   $"Each hit taken for it brings her next <color=yellow>Sun</color> <color=green><b>{iris.SunCut:0.##}s</b></color> closer.";
        if (iris.IsPath1Maxed)
            s += "\nTakes the <b>Status Effects</b> insects would inflict on it.";
        if (iris.IsPath2Maxed)
            s += $"\n<color=green><b>{iris.HealShare * 100f:F0}%</b></color> of the <b>Healing</b> either of them receives is also given to the other.";
        return s;
    }
}
