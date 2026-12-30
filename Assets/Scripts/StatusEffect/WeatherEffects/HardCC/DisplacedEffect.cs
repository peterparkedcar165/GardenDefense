using UnityEngine;

public class DisplacedEffect : HardCrowdControl
{
    public DisplacedEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Wind;
    }

    public override string GetName() => "<color=#B2EBF2>Displaced</color>";
    public override string GetDescription() => "Currently being displaced against its will. When the effect ends, the insect goes on along the path from where it is, or walks to the nearest path tile first.";

    public override void OnApply()
    {
        if (target is Insect insect) insect.lastSource = source;
    }
    public override void OnExpire() { }
}
