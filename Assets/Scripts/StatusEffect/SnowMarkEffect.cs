using UnityEngine;

// a plain marker debuff with no ticking behavior of its own - applied by Snowdrop's attack
// when a target isn't already carrying one. its only purpose is to be detected: by Snowdrop's
// own next attack (which refreshes it instead of re-dealing the bonus damage) and by his bonded
// partner's attacks (which detonate the same bonus damage and consume it - see
// Snowdrop.HandleBoundPartnerHit). source is always the Snowdrop that applied it
public class SnowMarkEffect : StatusEffect
{
    private const float ChillingGraspSlowPercent = 0.25f;
    private bool _slowApplied;
    private float _appliedAmount;
    private SnowMarkLook _look;

    public SnowMarkEffect(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Ice;
        sourceStackable = false;
    }

    public override string GetName() => "<color=#00FFFF>Snow Mark</color>";
    public override string GetDescription() =>
        $"Can be detonated by {Plant.DisplayNameOf("Snowdrop")}'s bonded partner for bonus <color=#00FFFF>Ice</color> Magic damage equal to a % of Max Health.";

    // Chilling Grasp (skill tree): checked once on apply rather than every tick, since the
    // unlock can't change mid-mark - re-checked fresh on every refresh/reapply too, since OnApply
    // only ever fires on a genuinely new instance (the old one's OnExpire runs first on refresh)
    public override void OnApply()
    {
        // the mark on the insect for as long as it lasts (Tommy's art, 2026-12-28)
        if ((source as Snowdrop)?.data is SnowdropData art) _look = SnowMarkLook.Attach(target, art.snowMarkLoop, art.animationFrameTime);

        if (source is Snowdrop snowdrop && target is Insect insect && SkillTreeManager.HasUnlock(snowdrop, Snowdrop.ChillingGraspUnlock))
        {
            _slowApplied = true;
            _appliedAmount = ChillingGraspSlowPercent + MulchManager.SlowBonusFrom(source);
            insect.movementSpeedMultiplier -= _appliedAmount;
        }
    }

    // a dead insect shows no mark
    public override void OnTargetDied() => RemoveLook();

    private void RemoveLook()
    {
        if (_look != null) _look.Remove();
        _look = null;
    }

    public override void OnExpire()
    {
        RemoveLook();
        if (_slowApplied && target is Insect insect)
            insect.movementSpeedMultiplier += _appliedAmount;
    }
}
