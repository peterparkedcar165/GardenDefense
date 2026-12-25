using UnityEngine;

// the Poison Shroom's Mind Control on an insect (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt): his for good, it
// walks back along its path and fights other insects. built on the retired Ghost Fungus's hypnosis (HypnotizedEffect,
// Insect.ApplyHypnosis: the kill's rewards are paid as it turns, and it is out of the wave from then on), with what differs:
// it keeps its health, its Toxin and its other effects, it waits at the path's start instead of leaving
// (Insect.holdsAtPathStart), it has the skill level's Attack Damage and Max Health on top (its health grows by what its Max
// Health gains, Entity.Update), and at the skill's max level its hits put his Toxin on what they hit (OnHit). its damage
// counts as his. a violet tint marks it (placeholder art)
public class MindControlledEffect : HypnotizedEffect
{
    private static readonly Color Tint = new Color(0.80f, 0.64f, 1f);
    private static int _turned;

    private readonly PoisonShroom shroom;
    private readonly float attackBonus, healthBonus;
    // when it was turned, for the cap: the first one turned is the first to go (PoisonShroom.MakeRoom)
    public readonly int Order;
    // the young of a controlled Queen Ant are born his too, but only she counts toward the cap
    public readonly bool Counted;

    public MindControlledEffect(Entity target, PoisonShroom shroom, float attackBonus, float healthBonus, bool counted = true)
        : base(target, shroom)
    {
        this.shroom = shroom;
        this.attackBonus = attackBonus;
        this.healthBonus = healthBonus;
        Counted = counted;
        Order = ++_turned;
        elementalType = ElementalType.Poison;
    }

    protected override string IndicatorLabel => "Mind Controlled";
    protected override Color IndicatorColor => new Color(0.69f, 0.49f, 1f);

    public override void OnApply()
    {
        if (target is not Insect insect) return;
        insect.ApplyHypnosis(source, true);
        insect.holdsAtPathStart = true;
        insect.attackDamageMultiplier += attackBonus;
        insect.maxHealthMultiplier += healthBonus;
        insect.attackSourceOverride = shroom;
        Colour(insect, Tint);
        if (Counted)
            StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), IndicatorLabel, IndicatorColor);
    }

    // one of its hits landed: at the skill's max level, a stack of his Toxin, as if he had hit it himself (so its Confusion
    // and its Contagion come with it)
    private void OnHit(Insect victim)
    {
        if (victim == null || !victim.IsAlive || victim.team == Team.Friendly) return;
        if (shroom == null || !shroom.IsAlive || !shroom.IsPath3Maxed) return;
        victim.ApplyEffect(new ToxinEffect(victim, shroom.ToxinDuration, 1, shroom));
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
            insect.attackSourceOverride = null;
            Colour(insect, Color.white);
        }
        base.OnExpire();
    }

    // keeps the sprite's own opacity (a burrowing or fading insect's)
    private static void Colour(Insect insect, Color colour)
    {
        SpriteRenderer body = insect.visual != null ? insect.visual.GetComponent<SpriteRenderer>() : null;
        if (body == null) return;
        colour.a = body.color.a;
        body.color = colour;
    }

    public override HypnotizedEffect Clone(Entity newTarget) =>
        new MindControlledEffect(newTarget, shroom, attackBonus, healthBonus, false);

    public override string GetName() => "<color=#B07CFF>Mind Controlled</color>";
    public override string GetDescription() => "An ally for good: walks back along its path and attacks other insects.";
}
