using UnityEngine;

public class FreezeEffect : HardCrowdControl, IElementalAffinityEffect
{
    public float AffinityPower => source?.elementalAffinity ?? 0f;
    public override bool IsReaction => true;

    // once Freeze lands on a target, Freeze specifically can't land again for duration + 3s
    public override float InternalCooldownAfterExpiry => 3f;

    public FreezeEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Ice;
    }

    public override string GetName() => "<color=#00FFFF>Freeze</color>";
    public override string GetDescription() =>
        $"Target is completely frozen in place for <color=green><b>{duration:F1}s</b></color>.";

    public override void OnApply()
    {
        base.OnApply(); // sets the internal cooldown via InternalCooldownAfterExpiry
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Freeze", new Color(0f, 1f, 1f));
    }
}
