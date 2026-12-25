using UnityEngine;

// the Poison Shroom's Toxin (Tommy, 2026-12-25: Toxic Spore renamed Toxin, and it stacks; GD - Poison Shroom Toxin and
// Twin Pod Prompt). each Neurotoxin hit adds a stack, up to PoisonShroomData.maxToxinStacks (5), and every new stack starts the
// duration again (baseToxinDuration, 6 s, Claude's number). one tick a second: Attack Damage x stacks plus his passive's
// share of the insect's current Health per stack, as one Poison Magic hit (one damage number). at his max Attack level a
// tick counts as an attack (Attack and DoT tags, Entity.IsAttackTick): it fires on hit effects, but never adds stacks
// (only his Neurotoxin, his Mind Controlled insects' hits and Contagion do) and nothing that counts attacks counts it. when the insect dies with it,
// Contagion passes its stacks on (PoisonShroom.SpreadContagion). one per Poison Shroom on an insect (source stackable),
// shown with its stack count as its level. not tagged ElementalDebuff, so its ticks can still put a Poison primer on
public class ToxinEffect : DoTEffect
{
    private static readonly DamageTag[] TickTags = { DamageTag.DoT };
    // a tick that counts as an attack: a single target hit, without the attack's impact sound every second
    private static readonly DamageTag[] AttackTickTags = { DamageTag.DoT, DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SilentHit };

    private const float internalCooldownReductionPerTick = 1f;

    private readonly float damagePerStackPerTick;
    // the share of the insect's CURRENT health one stack deals a second
    private readonly float percentHealthPerStack;
    private readonly int maxStacks;
    // stacks this application adds to the ones already there
    private readonly int addStacks;
    private readonly bool toxicCatalystActive;
    private bool isContinuation;

    public int Stacks { get; private set; }

    public ToxinEffect(Entity target, float duration, int stacks, Entity source)
        : base(target, duration, 1, source, 1f)
    {
        effectType = Type.negative;
        elementalType = ElementalType.Poison;
        sourceStackable = true;
        PoisonShroom shroom = source as PoisonShroom;
        maxStacks = Mathf.Max(1, shroom != null ? shroom.MaxToxinStacks : 5);
        addStacks = Mathf.Max(1, stacks);
        Stacks = Mathf.Min(maxStacks, addStacks);
        level = Stacks;
        damagePerStackPerTick = (source?.attackDamage ?? 0f) * ticks.baseInterval;
        percentHealthPerStack = shroom != null ? shroom.PercentHealthPerStack : 0f;
        toxicCatalystActive = shroom != null && SkillTreeManager.HasUnlock(shroom, PoisonShroom.ToxicCatalystUnlock);
    }

    // called (on this new instance) only when the same source already had one running on this target, right before the
    // old one goes and this one takes over: its stacks carry on, plus this one's, up to the cap, with this one's fresh
    // duration and the tick timing carried over
    public override void OnReapply(StatusEffect previous)
    {
        base.OnReapply(previous);
        isContinuation = true;
        if (previous is ToxinEffect old)
        {
            Stacks = Mathf.Min(maxStacks, old.Stacks + addStacks);
            level = Stacks;
        }
    }

    public override void OnApply()
    {
        base.OnApply();
        if (!isContinuation) DealTick(1f);
        // his Passive's max level: at the stack cap the insect is Confused (PoisonShroom.TryConfuse, once every 8 s)
        if (Stacks >= maxStacks && TargetStanding && source != null && source is PoisonShroom shroom && target is Insect insect)
            shroom.TryConfuse(insect);
    }

    // Contagion: its stacks jump on when the insect dies (his passive)
    public override void OnTargetDied()
    {
        if (source == null || !(source is PoisonShroom shroom) || !shroom.IsAlive) return;
        if (target is Insect dying) shroom.SpreadContagion(dying, Stacks);
    }

    // one tick, or the share of one left at a natural expiry (the shared DoT timing, OverTimeTicker)
    protected override void DealTick(float share)
    {
        // Executioner's Bloom: bonus damage finishing off insects already below 33% health
        // (the health check first, so the unlock is only looked up for a target that low)
        bool execute = target.health / target.maxHealth < 0.33f
                       && source is PoisonShroom ps && SkillTreeManager.HasUnlock(ps, PoisonShroom.ExecutionersBloomUnlock);

        // percent health damage reads the target's CURRENT health at each tick, so it tapers off as the target dies
        float perStack = damagePerStackPerTick + target.health * percentHealthPerStack * ticks.baseInterval;
        float finalDamage = perStack * Stacks * (execute ? 1.66f : 1f) * share;

        // his max Attack level: the tick counts as an attack (Tommy, 2026-12-25)
        bool asAttack = source != null && source is PoisonShroom shroom && shroom.IsPath1Maxed;
        DamageTag[] tags = asAttack ? AttackTickTags : TickTags;
        if (source != null)
            target.Damage(finalDamage, DamageType.Magic, ElementalType.Poison, source, source.DotCanCrit || source.ElementalReactionCanCrit, tags);
        else
            target.Damage(finalDamage, DamageType.Magic, ElementalType.Poison, tags);

        // Toxic Catalyst: keeps Poison elemental reactions coming faster on this target
        if (toxicCatalystActive)
        {
            target.poisonInternalCooldown -= internalCooldownReductionPerTick * share;
            if (target.poisonInternalCooldown < 0f) target.poisonInternalCooldown = 0f;
        }
    }

    public override string GetName() => "<color=purple>Toxin</color>";
    public override string GetDescription() =>
        $"<color=green><b>{Stacks}</b></color> {(Stacks == 1 ? "stack" : "stacks")} (at most <color=green><b>{maxStacks}</b></color>): deals <color=green><b>{damagePerStackPerTick * Stacks:F0}</b></color> <color=purple>Poison</color> <color=#FFB6C1>Magic</color> damage, plus <color=green><b>{percentHealthPerStack * Stacks * 100f:F1}%</b></color> of current health, every <color=green><b>{TickInterval:F1}s</b></color>.";
}
