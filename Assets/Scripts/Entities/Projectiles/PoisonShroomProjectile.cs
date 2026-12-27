using UnityEngine;

public class PoisonShroomProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
    }

    // unused since his attack is no projectile any more (Tommy, 2026-12-25, PoisonShroom.Shoot): his hit and the Neurotoxin
    // it puts on, by a shot
    protected override void OnHit(Insect insect)
    {
        PoisonShroom shroom = source as PoisonShroom;
        insect.Damage(shroom != null ? shroom.attackDamage : 0f, damageType, elementalType, source, true, HitTags);
        if (shroom == null || insect == null || !insect.IsAlive) return;
        insect.ApplyEffect(new NeurotoxinEffect(insect, shroom.NeurotoxinDuration, shroom));
    }
}
