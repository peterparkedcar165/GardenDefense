using UnityEngine;

// Confused, the Poison Shroom's Passive max level bonus (Tommy, 2026-12-25, GD - Poison Shroom Neurotoxin Prompt): its mind
// gives out, so it turns round and walks back along its path at its own speed (a flyer flies back along its own), can't
// attack meanwhile, then goes on forward. a hard crowd control, so everything that waits for one to end waits for this one
// too, and Tenacity shortens it; the walk back is the Bubble Prison's (Insect.PullBackTowardPreviousWaypoint), and its look
// turns by itself with the way it moves. another hard crowd control, a bubble or being off the ground holds it still
// meanwhile. a small swirl turns over its head (ConfusedSwirl, placeholder art). nothing puts it on any more: Contagion took
// that bonus over later the same day, with the Poison Shroom's new attack
public class ConfusedEffect : HardCrowdControl
{
    private static readonly EffectTag[] ConfusedTags = { EffectTag.CrowdControl };
    private ConfusedSwirl swirl;

    public ConfusedEffect(Entity target, float duration, Entity source) : base(target, duration, 1, source)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Poison;
        tags = ConfusedTags;
    }

    public override string GetName() => "<color=#B07CFF>Confused</color>";
    public override string GetDescription() => "Walks back along its path and can't attack.";

    public override void OnApply()
    {
        base.OnApply();
        swirl = ConfusedSwirl.Over(target as Insect);
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Confused", new Color(0.69f, 0.49f, 1f));
    }

    public override void OnTick(float deltaTime)
    {
        if (deltaTime <= 0f || target is not Insect insect || !insect.IsAlive || insect.team == Team.Friendly) return;
        if (HeldStill(insect)) return;
        insect.PullBackTowardPreviousWaypoint(insect.CurrentMoveSpeed);
    }

    // whether it walks right now (Insect.ShowBody plays its walk then, though a crowd control is on it)
    public static bool Walking(Insect insect) => insect != null && insect.HasEffect<ConfusedEffect>() && !HeldStill(insect);

    private static bool HeldStill(Insect insect)
    {
        if (insect.carriedBy != null || insect.movementPaused || insect.HasEffect<BubblePrisonEffect>()) return true;
        if (insect.affectedByGravity && !insect.isOnGround) return true;
        foreach (StatusEffect effect in insect.activeEffects)
            if (effect is HardCrowdControl && effect is not ConfusedEffect) return true;
        return false;
    }

    public override void OnExpire()
    {
        base.OnExpire();
        ClearSwirl();
    }

    public override void OnTargetDied() => ClearSwirl();

    private void ClearSwirl()
    {
        if (swirl != null) Object.Destroy(swirl.gameObject);
        swirl = null;
    }
}
