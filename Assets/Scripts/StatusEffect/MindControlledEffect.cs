using UnityEngine;

// the Poison Shroom's Mind Control on an insect (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt): his for good, it
// walks back along its path and fights other insects. built on the retired Ghost Fungus's hypnosis (HypnotizedEffect,
// Insect.ApplyHypnosis: the kill's rewards are paid as it turns, and it is out of the wave from then on), with what differs:
// it keeps its health, its Neurotoxin and its other effects, it waits at the path's start instead of leaving
// (Insect.holdsAtPathStart), it has the skill level's Attack Damage and Max Health on top (its health grows by what its Max
// Health gains, Entity.Update), and at the skill's max level its hits put his Neurotoxin on what they hit (OnHit). its damage
// counts as his. a violet tint marks it (placeholder art)
public class MindControlledEffect : HypnotizedEffect
{
    private static readonly Color Tint = new Color(0.80f, 0.64f, 1f);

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
        insect.holdsAtPathStart = true;
        insect.attackDamageMultiplier += attackBonus;
        insect.maxHealthMultiplier += healthBonus;
        if (overMatter) insect.attackSpeedMultiplier += OverMatterAttackSpeed;
        insect.attackSourceOverride = shroom;
        Colour(insect, Tint);
        if (Counted)
            StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), IndicatorLabel, IndicatorColor);
    }

    // one of its hits landed: at the skill's max level, his Neurotoxin, as if he had hit it himself (so its Contagion comes
    // with it)
    private void OnHit(Insect victim)
    {
        if (victim == null || !victim.IsAlive || victim.team == Team.Friendly) return;
        if (shroom == null || !shroom.IsAlive || !shroom.IsPath3Maxed) return;
        victim.ApplyEffect(new NeurotoxinEffect(victim, shroom.NeurotoxinDuration, shroom));
    }

    // an insect hit another: does nothing unless the one that hit is under Mind Control. from its bite (Insect.ReceiveAttack)
    // and from the shots of the two that shoot (the Wood Ant's and the Bombardier Beetle's)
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
            insect.holdsAtPathStart = false;
            insect.attackDamageMultiplier -= attackBonus;
            insect.maxHealthMultiplier -= healthBonus;
            if (overMatter) insect.attackSpeedMultiplier -= OverMatterAttackSpeed;
            insect.attackSourceOverride = null;
            Colour(insect, Color.white);
        }
        base.OnExpire();
    }

    // keeps the sprite's own opacity (a burrowing or fading insect's). a controlled Queen Ant's newborn gets the effect before
    // it has found its Visual (Insect.Start), so it is looked up here: without the tint it looked like any enemy ant
    private static void Colour(Insect insect, Color colour)
    {
        Transform drawn = insect.visual != null ? insect.visual : insect.transform.Find("Visual");
        SpriteRenderer body = drawn != null ? drawn.GetComponent<SpriteRenderer>() : null;
        if (body == null) return;
        colour.a = body.color.a;
        body.color = colour;
    }

    public override HypnotizedEffect Clone(Entity newTarget) =>
        new MindControlledEffect(newTarget, shroom, attackBonus, healthBonus, overMatter, false);

    public override string GetName() => "<color=#B07CFF>Mind Controlled</color>";
    public override string GetDescription() => "An ally for good: walks back along its path and attacks other insects.";
}
