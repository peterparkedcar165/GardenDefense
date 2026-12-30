// the Iris's water bolt, until 2026-12-30: she has no attack any more (GD - Iris Paladin Prompt). kept for its prefab, which is in
// Prefabs/Deprecated too
public class IrisProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.SingleTarget, DamageTag.Attack, DamageTag.Projectile };

    protected override void OnHit(Insect insect)
    {
        insect.Damage(projectileDamage, damageType, elementalType, source, true,
            HitTags);
    }
}
