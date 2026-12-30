using UnityEngine;

// HER GUARD, the first path (Tommy, 2026-12-30, GD - Iris Paladin Prompt): "each time her plant would take direct damage, physical or
// magic, she takes a % of it", and "each time she takes damage she hits the attacker back with damage based on the power of the
// attack". direct is every hit an insect makes but its damage over time (a proposal of the prompt, as are the numbers, in IrisData)
public partial class Iris
{
    private static readonly DamageTag[] ShareTags = { DamageTag.Redirected };
    private static readonly DamageTag[] HitBackTags = { DamageTag.PassiveDamage, DamageTag.Counter };

    // of a hit on the plant she guards, how much she takes
    public float GuardShare => Mathf.Clamp01((IrisStats?.baseGuardShare ?? 0.4f) + (IrisStats?.path1GuardSharePerLevel ?? 0.04f) * effectivePath1Level);
    // of the whole hit, before anyone's armor, how much she hits back with
    public float HitBackShare => (IrisStats?.baseHitBack ?? 0.8f) + (IrisStats?.path1HitBackPerLevel ?? 0.1f) * effectivePath1Level;

    // max Guard level: until she can take a killing blow whole again
    private float _savedTimer;

    // the Iris who takes her share of this hit on a plant, null for none
    public static Iris Shielding(Plant plant, DamageType damageType, DamageTag[] tags)
    {
        if (plant.occupiedTile == null || damageType == DamageType.True || Has(tags, DamageTag.DoT) || Has(tags, DamageTag.Redirected)) return null;
        return plant.occupiedTile.sharer is Iris iris && iris.IsAlive && iris.Ward == plant ? iris : null;
    }

    // max Guard level (a proposal of the prompt): every 30 s a hit that would kill the plant is hers alone. left: what would still
    // reach its Health
    public bool TakesItWhole(Plant plant, float left)
    {
        if (!IsPath1Maxed || _savedTimer > 0f || left < plant.health) return false;
        _savedTimer = IrisStats?.saveCooldown ?? 30f;
        return true;
    }

    // her part of a hit, through her own armor. it was rolled with the plant's, crit and all, so it isn't again, and nobody takes it
    // for her. each time brings her next Sun nearer
    public void TakeShare(Plant plant, float amount, DamageType damageType, ElementalType elementalType, Entity source)
    {
        CutSunCooldown(plant);
        Damage(amount, damageType, elementalType, source, false, ShareTags);
    }

    private void OnAnyEntityHit(EntityEventData hit)
    {
        // a hit on herself, with nobody's part in it
        if (hit.target != this || Has(hit.tags, DamageTag.DoT) || Has(hit.tags, DamageTag.Redirected)) return;
        HitBack(hit.source, hit.amount);
    }

    // hitting back can't set off another hit back (an insect that hits back when hit)
    private static bool _hittingBack;

    // power: the whole hit. for one on her plant once that hit is through (Entity.Damage), as it may kill the insect
    public void HitBack(Entity source, float power)
    {
        if (_hittingBack || !IsAlive || power <= 0f || source is not Insect attacker || attacker == null || !attacker.IsAlive) return;
        _hittingBack = true;
        try { attacker.Damage(power * HitBackShare, damageType, elementalType, this, false, HitBackTags); }
        finally { _hittingBack = false; }
    }

    public override string GetPath1Name() => "Guard";
}
