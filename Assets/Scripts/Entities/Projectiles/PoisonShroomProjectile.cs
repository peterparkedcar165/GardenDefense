using UnityEngine;

public class PoisonShroomProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into it
    private static readonly DamageTag[] HitTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
    }

    // deals no direct damage (the hit is there for its on hit effects); all damage comes from the stack of Toxin it adds
    // (Tommy, 2026-12-25: Toxin stacks; her max Attack level used to splash spores onto the 2 nearest insects, now her
    // Toxin ticks count as attacks instead, ToxinEffect)
    protected override void OnHit(Insect insect)
    {
        insect.Damage(0f, damageType, elementalType, source, true, HitTags);

        PoisonShroom shroom = source as PoisonShroom;
        if (shroom == null || insect == null || !insect.IsAlive) return;
        insect.ApplyEffect(new ToxinEffect(insect, shroom.ToxinDuration, 1, source));
    }
}
