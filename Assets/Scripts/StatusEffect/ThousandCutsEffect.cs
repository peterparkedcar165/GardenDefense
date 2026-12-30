// the Leaf Assassin in his skill (Tommy, 2026-12-29: "casting skill should give him Thousand Cuts status effect, during which he
// executes the thousand cuts strikes. once that timer expires, he goes back to normal attacks"). he strikes for as long as he has it
// (LeafAssassin.KeepCutting)
public class ThousandCutsEffect : StatusEffect
{
    public ThousandCutsEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.positive;
        elementalType = ElementalType.Grass;
    }

    // taken from him early, he has no time left either
    public override void OnExpire()
    {
        if (duration > 0f) duration = 0f;
    }

    public override string GetName() => "<color=green>Thousand Cuts</color>";
    public override string GetDescription() => "Strikes one insect after another from behind, anywhere within his Attack Range, in place of his normal attacks.";
}
