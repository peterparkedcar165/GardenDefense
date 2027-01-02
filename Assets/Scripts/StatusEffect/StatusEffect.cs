using UnityEngine;

public class StatusEffect
{
    public float duration;
    public enum Type
    {
        positive,
        neutral,
        negative,
        primer
    }

    public enum EffectTag
    {
        ElementalReaction,
        DoT,
        CrowdControl,
        Slow,
        Regenerative
    }
    public Type effectType;
    public ElementalType elementalType = ElementalType.Neutral;
    public bool visible = true;
    public int level;
    public Entity target, source;

    // the insect that put it on, when that one was turned and fights for a plant (the Poison Shroom's Mind Control): its attack
    // inflicts what it always did (Tommy, 2026-12-27: "keep all onhits that the insect would have done, like the scorpion
    // venom"), with the plant as the source. its ticks are that insect's damage (Entity.Damage's striker), with the plant's
    // Skill Damage and Minion Damage as its hits have, two of them stack like two enemies would (SameGiver), and the plant's
    // own Echo Seed leaves it alone
    public Insect minion;

    // one shared empty array (nothing writes into an effect's tags); subclasses assign their own
    // static readonly arrays
    public EffectTag[] tags = System.Array.Empty<EffectTag>();
    public bool sourceStackable = false;

    // of two effects of one kind that are sourceStackable: true when they are from the same one, so the new one replaces the
    // old. two scorpions under one Poison Shroom's Mind Control are two, though he is the source of both Venoms
    public bool SameGiver(StatusEffect other) => source == other.source && ReferenceEquals(minion, other.minion);

    // a duration handed over exactly as it is (Plague Bearer's spread): Entity.ApplyEffect leaves it
    // alone instead of scaling it by the source's and target's duration stats again
    public bool durationIsFinal;

    // the level's own climate on a plant (Overheated, Frostbitten): no plant or insect gives it, so no ward blocks or
    // reflects it (Entity.ApplyEffect); Plant.UpdateTemperature puts it on and takes it off
    public bool climate;

    // an elemental reaction's effect (Burn, Poisoned, Frostbite, Corrosion, Freeze, Steam, Sludge,
    // Brittle, Fracture, Germinate): applying it pays Botanical Alchemy (Entity.ApplyEffect)
    public virtual bool IsReaction => false;
    // the Botanical Alchemy payouts this reaction has made on its target, at most
    // BotanicalAlchemyMulchData.MaxEventsPerReaction; back to 0 whenever the reaction is refreshed
    public int alchemyPayouts;


    public StatusEffect(Entity target, float duration, int level, Entity source)
    {
        this.target = target;
        this.duration = duration;
        this.level = level;
        this.source = source;
    }

    // its name over its target, as it begins. a reaction of two primers has shown it already, as they were used up (ReactionFlights; Tommy,
    // 2027-01-02: "the elemental reaction indicator should appear when the primers are consumed, and not when the reaction goes off")
    public virtual void ShowName() {}
    protected bool NameIsShown => ReferenceEquals(ReactionFlights.Landing, this);

    public virtual void OnApply() {}
    public virtual void OnTick(float deltaTime) {}
    public virtual void OnExpire() {}
    // it ran out on its own (Entity.TickEffects), right before OnExpire. never called when it is
    // cleansed, used up, replaced or removed early, or when its target dies
    public virtual void OnNaturalExpire() {}
    public virtual void OnTargetDied() {}
    public virtual void OnReapply(StatusEffect previous) {}
    public virtual void OnDamageReceived(ElementalType elementalType, Entity damageSource, DamageTag[] damageTags = null) {}
    public virtual bool TryBlockNegativeEffect(StatusEffect incoming) => false;

    public bool IsExpired()
    {
        return duration <= 0;
    }

    // convenience for any effect's OnTick (or OnApply) that heals its target - automatically
    // attaches HealTag.Regeneration if this effect itself carries EffectTag.Regenerative, so a
    // mulch/stat that cares about "regenerative healing" specifically (e.g. Rejuvenator) doesn't
    // need every such effect to remember to flag it by hand. use this instead of calling
    // target.Heal() directly from any effect whose own tags include Regenerative
    protected void HealTarget(float amount)
    {
        bool isRegen = false;
        if (tags != null)
            foreach (EffectTag t in tags)
                if (t == EffectTag.Regenerative) { isRegen = true; break; }

        target.Heal(amount, source, isRegen ? RegenHealTags : null);
    }

    // shared by every regenerative heal tick: heal listeners only read the tags
    private static readonly HealTag[] RegenHealTags = { HealTag.Regeneration };

    // echo seed's second application of a debuff (EchoSeedMulchEffect): a copy of this effect as
    // it is now. anything it keeps changing while it runs (a tick timer) gets its own copy
    // (OnCopiedForEcho), so the copy and this one never share state
    public StatusEffect CopyForEcho()
    {
        StatusEffect copy = (StatusEffect)MemberwiseClone();
        copy.OnCopiedForEcho();
        return copy;
    }

    // runs on the copy right after CopyForEcho made it
    protected virtual void OnCopiedForEcho() {}


    public virtual string GetDescription()
    {
        return "";
    }

    public virtual string GetGeneralDescription()
    {
        return "";
    }

    public virtual string GetName()
    {
        return "";
    }

}
