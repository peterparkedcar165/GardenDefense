using System.Collections;
using UnityEngine;

// Windshear hits only the insect it reacts on, no explosion (Tommy, 2026-12-04, GD - Windshear Single Target Prompt): two
// bursts, Wind then the used up primer's element, each 42 x (1 + 1.4 x elemental affinity) Magic (Tommy, 2026-12-05; 32 x
// (1 + 1.2 x) before; at first 52 x (1 + 0.6 x elemental affinity) to every insect within 1.5 tiles)
public class WindPrimer : ElementalDebuff
{
    private const float BurstBase = 42f;
    private const float BurstAffinityScaling = 1.4f;

    // fires once both bursts are done, with where the reaction happened (nothing listens yet)
    public static event System.Action<Vector3, Entity> OnWindshearTriggered;
    // fires as a Windshear goes off: the insect it reacted on and the element it used up (the Dandelion's Elemental Vortex)
    public static event System.Action<Insect, ElementalType> OnWindshearReaction;

    private static float BurstDamage(Entity source) =>
        BurstBase * (1f + BurstAffinityScaling * (source != null ? source.elementalAffinity : 0f));

    public WindPrimer(Entity target, float duration, int level, Entity source) : base(target, duration, level, source)
    {
        elementalType = ElementalType.Wind;
    }

    public override string GetName() => "<color=#B2EBF2>Wind</color>";
    public override string GetDescription()
    {
        float halfDamage = BurstDamage(source);
        return $"Reacts with an existing primer, dealing <color=#E0E0E0><b>{halfDamage:F0}</b></color> Wind + <color=#E0E0E0><b>{halfDamage:F0}</b></color> elemental Magic damage to this insect. ({BurstBase:F0} × (1 + {BurstAffinityScaling:0.##}× <color=#FFD700>{(source != null ? source.elementalAffinity : 0f) * 100:F0}% Elemental Affinity</color>))";
    }

    protected override void OnPrimerApply()
    {
        Insect insect = (Insect)target;

        if (insect.HasEffect<FirePrimer>())
        {
            insect.RemoveEffect<FirePrimer>();
            insect.RemoveEffect<WindPrimer>();
            ReactionFlights.BeginWindshear(insect, ElementalType.Fire, source, BurstDamage(source));
            return;
        }
        if (insect.HasEffect<IcePrimer>())
        {
            insect.RemoveEffect<IcePrimer>();
            insect.RemoveEffect<WindPrimer>();
            ReactionFlights.BeginWindshear(insect, ElementalType.Ice, source, BurstDamage(source));
            return;
        }
        if (insect.HasEffect<WaterPrimer>())
        {
            insect.RemoveEffect<WaterPrimer>();
            insect.RemoveEffect<WindPrimer>();
            ReactionFlights.BeginWindshear(insect, ElementalType.Water, source, BurstDamage(source));
            return;
        }
        if (insect.HasEffect<PoisonPrimer>())
        {
            insect.RemoveEffect<PoisonPrimer>();
            insect.RemoveEffect<WindPrimer>();
            ReactionFlights.BeginWindshear(insect, ElementalType.Poison, source, BurstDamage(source));
            return;
        }
        if (insect.HasEffect<GrassPrimer>())
        {
            insect.RemoveEffect<GrassPrimer>();
            insect.RemoveEffect<WindPrimer>();
            ReactionFlights.BeginWindshear(insect, ElementalType.Grass, source, BurstDamage(source));
            return;
        }

        insect.RemoveEffect<WindPrimer>();
    }

    // its name, as the two primers are used up
    public static void ShowWindshear(Insect target) =>
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Windshear", new Color(0.85f, 1f, 0.85f), true);

    // the balls have touched it (ReactionFlights): it goes off now. halfDamage: of each hit, worked out as the two primers met
    public static void Windshear(Insect target, Entity source, ElementalType primerElement, float halfDamage) =>
        target.StartCoroutine(WindshearDelay(target, source, primerElement, halfDamage));

    private static IEnumerator WindshearDelay(Insect target, Entity source, ElementalType primerElement, float halfDamage)
    {
        OnWindshearReaction?.Invoke(target, primerElement);
        Vector3 at = target.transform.position;

        // Botanical Alchemy: setting Windshear off pays the Wind plant, and so does each of its two hits (Tommy,
        // 2026-11-23), at most the cap for this one reaction
        int applied = 0, burstPayouts = 0;
        MulchManager.PayReaction(source, at, ref applied);

        yield return FirstBurstWait;
        if (target != null && target.IsAlive) ReactionLight.Windshear(target, primerElement);
        Burst(target, halfDamage, ElementalType.Wind, source, ref burstPayouts);
        yield return SecondBurstWait;
        Burst(target, halfDamage, primerElement, source, ref burstPayouts);

        if (target != null) at = target.transform.position;
        OnWindshearTriggered?.Invoke(at, source);
    }

    // made once and shared by every windshear: nothing writes into them
    private static readonly DamageTag[] WindshearTags = { DamageTag.ElementalDebuff };
    private static readonly WaitForSeconds FirstBurstWait = new WaitForSeconds(0.1f);
    private static readonly WaitForSeconds SecondBurstWait = new WaitForSeconds(0.05f);

    // one burst of the reaction on the insect it reacted on; nothing if it died after the first
    private static void Burst(Insect target, float damage, ElementalType element, Entity source, ref int payouts)
    {
        if (target == null || !target.IsAlive) return;
        MulchManager.PayReaction(source, target.transform.position, ref payouts);
        target.Damage(damage, DamageType.Magic, element, source, source?.ElementalReactionCanCrit ?? false, WindshearTags);
    }

}
