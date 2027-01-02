using UnityEngine;

// the Poison Shroom's Mind Control on an insect (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt): his for good, it
// walks back along its path and fights other insects. built on the retired Ghost Fungus's hypnosis (HypnotizedEffect,
// Insect.ApplyHypnosis: the kill's rewards are paid as it turns, and it is out of the wave from then on), with what differs:
// it keeps its health, its Neurotoxin and its other effects, and it has the skill's Attack Damage and Max Health on top (its
// health grows by what its Max Health gains, Entity.Update). it walks all the way back to the spawn point it came from and
// destroys itself there, which frees its place under the limit (Insect.MoveBackward; Tommy, 2026-12-27, it waited at the
// path's start until then). its attack stays its own (Tommy, 2026-12-27: "should be considered the insect's attack, but not
// the plant. but skill damage and minion damage should be included in the attacks"): it can miss and inflicts what it always
// did (StatusEffect.minion), and his on hit effects come with it only at the skill's max level (OnHit); he gets the credit and
// raises it by his Skill Damage and Minion Damage (Entity.Damage's striker). it is tinted a little purple (Tint)
public class MindControlledEffect : HypnotizedEffect
{
    // Tommy, 2026-12-26: "mindcontrolled insects should have their tint a lil bit purple". the violet it had until then was the
    // sprite renderer's own colour, which can only darken: it hardly showed on brown and black ants, and took the Fruit Fly's
    // and the Mosquito's own colour away. now a material that pulls the sprite's colours toward purple before the lights fall
    // on it (SpriteLitTint): the purple and how strong it is are set on Resources/MindControlTint (Claude's numbers)
    private static Material _tint;
    private static Material Tint
    {
        get
        {
            if (_tint == null) _tint = Resources.Load<Material>("MindControlTint");
            // rather no tint than a shader that can't run
            return _tint != null && _tint.shader != null && _tint.shader.isSupported ? _tint : null;
        }
    }

    // MIND OVER MATTER, a Plant Growth choice of the skill (Claude's proposal, 2026-12-26; Tommy: "10.2 something with skill"):
    // healed to full Health as it turns, and this much Attack Speed
    private const float OverMatterAttackSpeed = 0.5f;

    private readonly PoisonShroom shroom;
    private readonly float attackBonus, healthBonus;
    private readonly bool overMatter;
    // the young of a controlled Queen Ant are born his too (QueenAnt.SpawnRandomAnt, Clone), but only she counts toward the
    // limit (Tommy, 2026-12-26: "any babies it produces should also be mind controlled, but these babies do not count
    // towards the limit"; PoisonShroom.Controlled)
    public readonly bool Counted;

    public MindControlledEffect(Entity target, PoisonShroom shroom, float attackBonus, float healthBonus, bool overMatter, bool counted = true)
        : base(target, shroom)
    {
        this.shroom = shroom;
        this.attackBonus = attackBonus;
        this.healthBonus = healthBonus;
        this.overMatter = overMatter;
        Counted = counted;
        elementalType = ElementalType.Poison;
    }

    protected override string IndicatorLabel => "Mind Controlled";
    protected override Color IndicatorColor => new Color(0.69f, 0.49f, 1f);

    public override void OnApply()
    {
        if (target is not Insect insect) return;
        bool heals = overMatter && Counted;
        float missing = insect.maxHealth - insect.health;
        insect.ApplyHypnosis(source, true, heals);
        if (heals && missing >= 1f)
        {
            HealIndicator.Spawn(insect.GetAimPoint(), missing);
            HealParticleEffect.Spawn(insect, insect.GetAimPoint(), missing);
        }
        insect.attackDamageMultiplier += attackBonus;
        insect.maxHealthMultiplier += healthBonus;
        if (overMatter) insect.attackSpeedMultiplier += OverMatterAttackSpeed;
        insect.attackSourceOverride = shroom;
        insect.SetSpriteTint(Tint);
        MindControlledLight.Hold(insect);
        if (Counted)
            StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), IndicatorLabel, IndicatorColor);
    }

    // one of its attacks landed: at the skill's max level it ALSO applies his own on hit effects (Tommy, 2026-12-27: "instead of
    // the insect applying neurotoxin, make it so that the insect ALSO applies the poison shroom's on-hit effects"), as if he had
    // hit it himself: Neurotoxin (its Contagion comes with it) and what his attacks were given, Floral Glow and Ablaze
    private void OnHit(Insect victim)
    {
        if (victim == null || !victim.IsAlive || victim.team == Team.Friendly) return;
        if (shroom == null || !shroom.IsAlive || !shroom.IsPath3Maxed) return;
        victim.ApplyEffect(new NeurotoxinEffect(victim, shroom.NeurotoxinDuration, shroom));
        Entity.CarriedOnHits(shroom, victim, shroom.onHitEffectiveness);
    }

    // an insect's attack landed on another: does nothing unless the one that hit is under Mind Control. from its bite
    // (Insect.ReceiveAttack) and from the shots of the two that shoot (the Wood Ant's and the Bombardier Beetle's)
    public static void Hit(Entity attacker, Entity victim)
    {
        if (attacker is Insect insect && insect != null && insect.team == Team.Friendly && victim is Insect hit)
            insect.GetEffect<MindControlledEffect>()?.OnHit(hit);
    }

    // it never runs out: only if something takes the control off it, undone and an enemy again
    public override void OnExpire()
    {
        if (target is Insect insect && insect != null)
        {
            insect.attackDamageMultiplier -= attackBonus;
            insect.maxHealthMultiplier -= healthBonus;
            if (overMatter) insect.attackSpeedMultiplier -= OverMatterAttackSpeed;
            insect.attackSourceOverride = null;
            insect.SetSpriteTint(null);
        }
        base.OnExpire();
    }

    public override HypnotizedEffect Clone(Entity newTarget) =>
        new MindControlledEffect(newTarget, shroom, attackBonus, healthBonus, overMatter, false);

    public override string GetName() => "<color=#B07CFF>Mind Controlled</color>";
    // Tommy, 2026-12-27: "Mind Controlled status effect should mention +% Attack Damage and +%Max Health"
    public override string GetDescription() =>
        "An ally for good: walks back along its path and attacks other insects, with " +
        $"<color=green><b>+{attackBonus * 100f:F0}%</b></color> <color=green><b>Attack Damage</b></color>" +
        (overMatter ? $", <color=green><b>+{OverMatterAttackSpeed * 100f:F0}%</b></color> <color=green><b>Attack Speed</b></color>" : "") +
        $" and <color=green><b>+{healthBonus * 100f:F0}%</b></color> <color=red><b>Max Health</b></color>. " +
        "Once it reaches the insects' spawn point, it destroys itself.";
}
