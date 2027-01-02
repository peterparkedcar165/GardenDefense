using UnityEngine;

public class SludgeEffect : StatusEffect
{
    public float bonusDuration;

    public override bool IsReaction => true;

    public SludgeEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        bonusDuration = 4f * (1f + source.elementalAffinity);
        effectType = Type.negative;
        elementalType = ElementalType.Poison;
    }

    public override string GetName() => "<color=purple>Sludge</color>";
    public override string GetDescription() => $"Increase duration of <color=#9400D3><b>DoT</b></color> effects by <color=green><b>{bonusDuration:F1}s</b></color>.";

    public override void ShowName() =>
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Sludge", new Color(0.6f, 0.1f, 0.8f), IsReaction);

    public override void OnApply()
    {
        if (!NameIsShown) ShowName();

        bool hasDoT = false;
        foreach (StatusEffect effect in target.activeEffects)
        {
            if (effect is DoTEffect)
            {
                effect.duration += bonusDuration;
                hasDoT = true;
            }
        }

        if (hasDoT)
        {
            target.RemoveEffect<SludgeEffect>();
            // it stays to be seen for a while
            ReactionLight.SludgeUsedUp(target);
            // Botanical Alchemy: used up on the spot, which pays the plant that applied it
            MulchManager.ReactionEvent(this, source, target.transform.position);
        }
    }

    public override void OnTick(float deltaTime) { }
    public override void OnExpire() { }
}
