public abstract class ShieldEffect : StatusEffect
{
    public float amount;
    public readonly float originalAmount;
    public virtual bool IsInfinite => false;

    // what any shield gives a snail on top of its own shielded armor (the Snail's text reads these)
    public const float SnailShellArmor = 150f;
    public const float SnailShellSpeedLoss = 0.2f;

    protected ShieldEffect(Entity target, float duration, int level, Entity source, float amount)
        : base(target, duration, level, source)
    {
        if (source != null && source.shieldDuration != 0f)
            this.duration *= (1f + source.shieldDuration);
        // shields scale with the source's Heals & Shield Bonus and the target's Heals & Shield Received, like heals
        float bonus = source != null ? source.healingBonus : 0f;
        float scaled = amount * (1f + target.healingReceived) * (1f + bonus);
        this.amount = scaled;
        this.originalAmount = scaled;
        effectType = Type.positive;
    }

    protected virtual float ShieldCap => originalAmount;
    protected virtual string GetShieldDetails() => string.Empty;

    public override string GetDescription()
    {
        string remaining = $"\n\nShield Health: [<color=grey><b>{amount:F0}/{ShieldCap:F0}</b></color>]";
        string details = GetShieldDetails();
        return string.IsNullOrEmpty(details) ? remaining.TrimStart() : $"{details}{remaining}";
    }

    public override void OnApply()
    {
        // a shelled snail trades speed for armor. only the first shield applies it,
        // so additional shields (of any type) don't stack the bonus
        if (target is Snail && ShieldCount() == 1)
        {
            target.armorAdder += SnailShellArmor;
            ((Insect)target).movementSpeedAdder -= SnailShellSpeedLoss;
        }
    }

    public virtual void OnAbsorbHit(Entity attacker, DamageType damageType) { }

    public override void OnTick(float deltaTime) { }

    public override void OnExpire()
    {
        // revert only when the last shield is gone (this one is still counted here)
        if (target is Snail && ShieldCount() <= 1)
        {
            target.armorAdder -= SnailShellArmor;
            ((Insect)target).movementSpeedAdder += SnailShellSpeedLoss;
        }
    }

    private int ShieldCount()
    {
        int count = 0;
        foreach (StatusEffect e in target.activeEffects)
            if (e is ShieldEffect) count++;
        return count;
    }
}
