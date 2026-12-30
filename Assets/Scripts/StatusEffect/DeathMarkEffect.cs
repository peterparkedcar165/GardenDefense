using UnityEngine;

// Death Mark, the Leaf Assassin's Plant Growth 10.2 (Tommy, 2026-12-30), on each insect his Thousand Cuts struck. it keeps the damage
// they dealt to it, and he deals its share of that again when the skill ends (LeafAssassin.EndDeathMarks)
public class DeathMarkEffect : StatusEffect
{
    private readonly float share;
    // what the strikes took from it, and what they were before its armor and resistances
    private float taken, dealt;
    private SnowMarkLook look;

    public DeathMarkEffect(Insect target, LeafAssassin source, float share) : base(target, float.PositiveInfinity, 1, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Grass;
        sourceStackable = true;
        durationIsFinal = true;
        this.share = share;
    }

    // the hit at the end, before its armor and resistances
    public float Blow => dealt * share;

    public void Add(float taken, float dealt)
    {
        this.taken += taken;
        this.dealt += dealt;
    }

    public override void OnApply()
    {
        if ((source as LeafAssassin)?.data is LeafAssassinData art && art.deathMark != null)
            look = SnowMarkLook.Attach(target, new[] { art.deathMark }, 1f, "DeathMark", 3);
    }

    public override void OnExpire() => RemoveLook();
    public override void OnTargetDied() => RemoveLook();

    private void RemoveLook()
    {
        if (look != null) look.Remove();
        look = null;
    }

    public override string GetName() => "<color=green>Death Mark</color>";
    public override string GetDescription() =>
        $"Takes about <color=green><b>{taken * share:F0}</b></color> damage when Thousand Cuts ends: {share * 100f:F0}% of what its strikes dealt.";
}
