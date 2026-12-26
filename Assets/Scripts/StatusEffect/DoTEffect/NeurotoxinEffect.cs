using UnityEngine;

// the Poison Shroom's Neurotoxin, his passive (Tommy, 2026-12-26: "Attacks inflict Neurotoxin, dealing X Magic Damage plus"
// a share of the target's current health "per second"; it was Toxin, which stacked, until 2026-12-25). one tick a second,
// the first one a second after the hit that put it on, which has just dealt its own damage. a tick deals a flat amount
// from his Passive level and his Magic Power, his Attack Damage no longer counts (it was a sixth of that until 2026-12-26),
// the same however long it lasts ("should the neurotoxin duration be increase, the damage per tick remains the same, but
// overall damage will increase"), plus the share of the insect's current health, as one Poison Magic hit (one damage
// number). it doesn't stack: hit again, its duration starts over and it ticks on where it was. at his max Attack
// level a tick counts as an attack (Attack and DoT tags, Entity.IsAttackTick): it fires on hit effects, but never puts
// Neurotoxin on (only his attack, his Mind Controlled insects' hits and Contagion do) and nothing that counts attacks
// counts it. at his max Passive level it jumps on when the insect dies with it (Contagion, PoisonShroom.SpreadContagion).
// one per Poison Shroom on an insect (source stackable). not tagged ElementalDebuff, so its ticks can still put a Poison
// primer on
public class NeurotoxinEffect : DoTEffect
{
    private static readonly DamageTag[] TickTags = { DamageTag.DoT };
    // a tick that counts as an attack: a single target hit, without the attack's impact sound every second
    private static readonly DamageTag[] AttackTickTags = { DamageTag.DoT, DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SilentHit };

    private const float internalCooldownReductionPerTick = 1f;

    private readonly float damagePerTick;
    // the share of the insect's CURRENT health a tick deals on top
    private readonly float healthShare;
    private readonly bool toxicCatalystActive;

    public NeurotoxinEffect(Entity target, float duration, PoisonShroom source)
        : base(target, duration, 1, source, 1f)
    {
        elementalType = ElementalType.Poison;
        sourceStackable = true;
        damagePerTick = source != null ? source.NeurotoxinTickDamage : 0f;
        healthShare = source != null ? source.NeurotoxinHealthShare : 0f;
        toxicCatalystActive = source != null && SkillTreeManager.HasUnlock(source, PoisonShroom.ToxicCatalystUnlock);
    }

    // Contagion (his Passive's max level): it jumps on when the insect dies
    public override void OnTargetDied()
    {
        if (source != null && source is PoisonShroom shroom && shroom.IsAlive && target is Insect dying) shroom.SpreadContagion(dying);
    }

    // one tick, or the share of one left at a natural expiry (the shared DoT timing, OverTimeTicker)
    protected override void DealTick(float share)
    {
        // Executioner's Bloom: bonus damage finishing off insects already below 33% health
        // (the health check first, so the unlock is only looked up for a target that low)
        bool execute = target.health / target.maxHealth < 0.33f
                       && source is PoisonShroom ps && SkillTreeManager.HasUnlock(ps, PoisonShroom.ExecutionersBloomUnlock);
        // the health share is read from what it has at each tick, so it tapers off as the target dies
        float finalDamage = (damagePerTick + target.health * healthShare) * (execute ? 1.66f : 1f) * share;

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

    public override string GetName() => "<color=purple>Neurotoxin</color>";
    public override string GetDescription() =>
        $"Deals <color=green><b>{damagePerTick:F0}</b></color> <color=purple>Poison</color> <color=#FFB6C1>Magic</color> damage, plus <color=green><b>{healthShare * 100f:0.##}%</b></color> of current health, every <color=green><b>{TickInterval:F1}s</b></color>.";
}
