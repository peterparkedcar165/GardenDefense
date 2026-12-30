// Shared Cover, the Leaf Assassin's Plant Growth 5.1 (a proposal of GD - Leaf Assassin Prompt, 2026-12-29): the plant on his tile
// has his Evasion too. he puts it on and takes it off again (LeafAssassin.ShareCover)
public class SharedCoverEffect : StatusEffect
{
    public readonly float evasion;

    public SharedCoverEffect(Entity target, Entity source, float evasion) : base(target, float.PositiveInfinity, 1, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Grass;
        durationIsFinal = true;
        this.evasion = evasion;
    }

    public override void OnApply() => target.evasionAdder += evasion;
    public override void OnExpire() => target.evasionAdder -= evasion;

    public override string GetName() => "<color=green>Shared Cover</color>";
    public override string GetDescription() => $"Evasion increased by {evasion * 100f:F0}% while the Leaf Assassin shares this tile.";
}
