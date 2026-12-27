using UnityEngine;

// hotter than comfort (Tommy, 2026-12-10): for every degree past it, -2.5% Max Health and -1.75 Armor and Magic Armor,
// full at 20 degrees past (-50%, -35, -35). no damage: current health shrinks with Max Health, in the same proportion,
// and comes back the same way as the plant cools
public class OverheatedEffect : ClimateEffect
{
    public const float MaxHealthPerDegree = 0.025f;
    public const float ArmorPerDegree = 1.75f;

    private float healthScale = 1f;   // the share of Max Health left, as applied
    private float armorDrop;          // the Armor and Magic Armor taken, as applied

    public OverheatedEffect(Entity target) : base(target, ElementalType.Fire) { }

    // what it takes now: the share of Max Health, and the Armor and Magic Armor
    public float MaxHealthCut => 1f - healthScale;
    public float ArmorCut => armorDrop;

    protected override void Apply(float degrees)
    {
        float scale = 1f - MaxHealthPerDegree * FullAt * Share(degrees);
        float drop = ArmorPerDegree * FullAt * Share(degrees);
        float ratio = scale / healthScale;
        target.maxHealthTotalMultiplier *= ratio;
        target.health *= ratio;
        target.armorAdder += armorDrop - drop;
        target.magicArmorAdder += armorDrop - drop;
        healthScale = scale;
        armorDrop = drop;
        target.UpdateStats();
    }

    public override string GetName() => "<color=orange><b>Overheated</b></color>";
    public override string GetDescription() =>
        $"<color=orange><b>{degreesPast:F1}°</b></color> past comfort. {ComfortText()}" +
        $"Reduce <color=#FF6B81><b>Max Health</b></color> by <color=red><b>{(1f - healthScale) * 100f:F1}%</b></color> " +
        $"(its <color=#FF0000><b>Health</b></color> with it, given back as it cools) and <color=#00CED1><b>Armor</b></color> " +
        $"and <color=#FF69B4><b>Magic Armor</b></color> by <color=red><b>{armorDrop:F1}</b></color>. " +
        $"<color=#888888>{MaxHealthPerDegree * 100f:F1}% and {ArmorPerDegree:F2} per degree, at most {MaxHealthPerDegree * FullAt * 100f:F0}% and {ArmorPerDegree * FullAt:F0} at {FullAt:F0}° past.</color>";
}
