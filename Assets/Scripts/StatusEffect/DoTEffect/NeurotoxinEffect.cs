using UnityEngine;

// the Poison Shroom's Neurotoxin, his passive (Tommy, 2026-12-26: "Attacks inflict Neurotoxin for 6 seconds, dealing X Magic
// Damage plus" a share of the target's current health "per second"; it was Toxin, which stacked, until 2026-12-25). one tick
// a second, quicker with a Plant Growth node (PoisonShroom.NeurotoxinTickInterval), the first one that long after the hit
// that put it on, which has just dealt its own damage. a tick deals a flat amount from his Passive level and his Magic Power,
// his Attack Damage no longer counts (it was a sixth of that until 2026-12-26), the same however long it lasts and however
// quick the ticks are ("should the neurotoxin duration be increase, the damage per tick remains the same, but overall damage
// will increase"), plus the share of the insect's current health, as one Poison Magic hit (one damage number). it doesn't
// stack: hit again, its duration starts over and it ticks on where it was. with Mind Torture, a Plant Growth choice of the
// passive, its duration adds up instead (stacks). at his max Attack
// level a tick counts as an attack (Attack and DoT tags, Entity.IsAttackTick): it fires on hit effects, but never puts
// Neurotoxin on (only his attack, his Mind Controlled insects' hits and Contagion do) and nothing that counts attacks
// counts it. it jumps on when the insect dies with it (Contagion, PoisonShroom.SpreadContagion).
// one per Poison Shroom on an insect (source stackable). not tagged ElementalDebuff, so its ticks can still put a Poison
// primer on
public class NeurotoxinEffect : DoTEffect
{
    private static readonly DamageTag[] TickTags = { DamageTag.DoT };
    // a tick that counts as an attack: a single target hit, without the attack's impact sound every second
    private static readonly DamageTag[] AttackTickTags = { DamageTag.DoT, DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SilentHit };

    private readonly float damagePerTick;
    // the share of the insect's CURRENT health a tick deals on top
    private readonly float healthShare;

    // MIND TORTURE (Tommy, 2026-12-26: "Neurotoxin duration now stacks. [this means that contagion can stack duration of
    // neurotoxin, and attacking an already neurotoxined target adds up the duration]"): put on an insect that has it, the
    // seconds that one had left are added to its own, with no limit. a tick stays as big
    private readonly bool stacks;
    // the seconds it brought itself, without those
    private float brought;

    public NeurotoxinEffect(Entity target, float duration, PoisonShroom source)
        : base(target, duration, 1, source, source != null ? source.NeurotoxinTickInterval : 1f)
    {
        elementalType = ElementalType.Poison;
        sourceStackable = true;
        damagePerTick = source != null ? source.NeurotoxinTickDamage : 0f;
        healthShare = source != null ? source.NeurotoxinHealthShare : 0f;
        stacks = source != null && SkillTreeManager.HasUnlock(source, PoisonShroom.MindTortureUnlock);
    }

    public override void OnReapply(StatusEffect previous)
    {
        base.OnReapply(previous);
        brought = duration;
        if (stacks) duration += Mathf.Max(0f, previous.duration);
    }

    // a Sludge adds its seconds here (DoTEffect), which it didn't bring either
    public override void OnApply()
    {
        if (brought <= 0f) brought = duration;
        base.OnApply();
        NeurotoxinLight.Hold(target);
    }

    // an echo of it (Echo Seed) is one more hit's: it adds what a hit brings, not the whole stack once more
    protected override void OnCopiedForEcho()
    {
        base.OnCopiedForEcho();
        if (stacks && brought > 0f) duration = brought;
    }

    // Contagion: it jumps on when the insect dies
    public override void OnTargetDied()
    {
        if (source != null && source is PoisonShroom shroom && shroom.IsAlive && target is Insect dying) shroom.SpreadContagion(dying);
    }

    // one tick, or the share of one left at a natural expiry (the shared DoT timing, OverTimeTicker)
    protected override void DealTick(float share)
    {
        NeurotoxinLight.Ticked(target);
        // the health share is read from what it has at each tick, so it tapers off as the target dies
        float finalDamage = (damagePerTick + target.health * healthShare) * share;

        // his max Attack level: the tick counts as an attack (Tommy, 2026-12-25)
        bool asAttack = source != null && source is PoisonShroom shroom && shroom.IsPath1Maxed;
        DamageTag[] tags = asAttack ? AttackTickTags : TickTags;
        if (source != null)
            target.Damage(finalDamage, DamageType.Magic, ElementalType.Poison, source, source.DotCanCrit || source.ElementalReactionCanCrit, tags);
        else
            target.Damage(finalDamage, DamageType.Magic, ElementalType.Poison, tags);
    }

    public override string GetName() => "<color=purple>Neurotoxin</color>";
    public override string GetDescription() =>
        $"Deals <color=green><b>{damagePerTick:F0}</b></color> <color=purple>Poison</color> <color=#FFB6C1>Magic</color> damage, plus <color=green><b>{healthShare * 100f:0.##}%</b></color> of current health, every <color=green><b>{TickInterval:0.##}s</b></color>.";
}
