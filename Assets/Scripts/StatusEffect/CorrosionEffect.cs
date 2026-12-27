using UnityEngine;

// Fire+Poison primer combo reaction: corrosive defense decay. every second, defense is reduced by
// 1 * (1 + elementalAffinity), for as long as the effect is active (base duration 12s).
//
// deliberately a single instance per target, not source-stackable and not IElementalAffinityEffect
// (that interface would let the higher-affinity instance always win and discard a newer, weaker
// one - the opposite of what this needs): any reapplication, regardless of affinity, always takes
// over as the active instance and keeps ticking at ITS OWN rate going forward. the accumulated
// total is carried across via OnReapply so the existing defense reduction is preserved rather than
// reset - the old instance's OnExpire reverts its own share, then the new instance's OnApply
// immediately re-applies the inherited total before continuing to tick from there. tracked as a
// double (not the defenseAdder float directly) so many small fractional ticks over a long duration
// don't drift/round away, and the exact accumulated amount can always be restored precisely.
//
// the Wood Ant's spray puts it on plants too (Tommy, 2026-11-30, GD - Wood Ant Prompt): with an initial cut, a share of the
// target's defense at that moment (Tommy: 25%), taken on the first application only (one on top inherits the total and takes
// no second cut), and its own flat rate a second (Tommy: 1). that one is no reaction (no Botanical Alchemy, no Discoveries
// find); the reaction's keeps its numbers (no initial cut, 1 x (1 + elemental affinity) a second)
public class CorrosionEffect : StatusEffect
{
    private const float TickInterval = 1f;
    private float tickTimer;
    private double totalDefenseReduction;
    private float cachedelementalAffinity;
    private readonly float initialDefenseShare;
    private readonly float fixedRate;
    private readonly bool reaction;
    // it took over from one already there (OnReapply): no initial cut again
    private bool inherited;

    public override bool IsReaction => reaction;

    // initialDefenseShare: the share of the target's defense cut at once (0.25 = 25%). ratePerSecond 0 or less: the reaction's
    // rate. reaction false: the Wood Ant's spray
    public CorrosionEffect(Entity target, float duration, int level, Entity source, float initialDefenseShare = 0f,
        float ratePerSecond = 0f, bool reaction = true) : base(target, duration, level, source)
    {
        cachedelementalAffinity = source?.elementalAffinity ?? 0f;
        effectType = Type.negative;
        elementalType = reaction ? ElementalType.Fire : ElementalType.Poison;
        this.initialDefenseShare = initialDefenseShare;
        fixedRate = ratePerSecond;
        this.reaction = reaction;
    }

    private float RatePerSecond => fixedRate > 0f ? fixedRate : 1f * (1f + cachedelementalAffinity);

    // in Poison's colours, as Poisoned is (Tommy, 2026-12-02)
    public override string GetName() => "<color=purple>Corrosion</color>";
    // with the defense it has taken so far (Tommy: plants show the current reduction)
    public override string GetDescription() =>
        $"Reduces Defense by <color=green><b>{RatePerSecond:0.#}</b></color> every second." +
        (totalDefenseReduction > 0d ? $" Defense reduced by <color=red><b>{totalDefenseReduction:0.#}</b></color> so far." : "");

    public override void OnReapply(StatusEffect previous)
    {
        if (previous is CorrosionEffect prev)
        {
            totalDefenseReduction = prev.totalDefenseReduction;
            tickTimer = prev.tickTimer;
            inherited = true;
        }
    }

    public override void OnApply()
    {
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Corrosion", new Color(0.6f, 0.1f, 0.8f));

        // restores whatever total was inherited from a previous instance (see OnReapply) - the old
        // instance's own OnExpire already reverted its share right before this ran
        if (totalDefenseReduction != 0d)
            target.defenseAdder -= (float)totalDefenseReduction;

        // the first one cuts its share of the defense the target has now (none off defense already at or below 0)
        if (inherited || initialDefenseShare <= 0f) return;
        float cut = Mathf.Max(0f, target.defense) * initialDefenseShare;
        if (cut <= 0f) return;
        totalDefenseReduction += cut;
        target.defenseAdder -= cut;
    }

    public override void OnTick(float deltaTime)
    {
        tickTimer += deltaTime;
        if (tickTimer < TickInterval) return;
        tickTimer -= TickInterval;

        double increment = RatePerSecond;
        totalDefenseReduction += increment;
        target.defenseAdder -= (float)increment;
        // Botanical Alchemy: every defense drop pays the plant that applied it (the reaction's only)
        if (reaction) MulchManager.ReactionEvent(this, source, target.transform.position);
    }

    public override void OnExpire()
    {
        target.defenseAdder += (float)totalDefenseReduction;
    }
}
