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

    // until her shield can be heard again
    private float _blockSoundAt;

    // the Iris who takes her share of this hit on a plant, null for none
    public static Iris Shielding(Plant plant, DamageType damageType, DamageTag[] tags)
    {
        if (plant.occupiedTile == null || damageType == DamageType.True || Has(tags, DamageTag.DoT) || Has(tags, DamageTag.Redirected)) return null;
        return plant.occupiedTile.sharer is Iris iris && iris.IsAlive && iris.Ward == plant ? iris : null;
    }

    // who gets what else an insect's hit does, its effects and its change of temperature: the one it was meant for, also when she took
    // a share of the damage, and at max Guard level she does instead, the whole of it (Tommy, 2026-12-30: "when she mitigates a hit,
    // its special on hit effects go to her instead"). every insect's Attack and shot asks here once its hit is through, so a new one
    // has to as well. null when that one isn't alive any more
    public static Entity TakerOfEffects(Entity struck)
    {
        Entity taker = struck is Plant plant && plant.SharedBy != null && plant.SharedBy.IsPath1Maxed ? plant.SharedBy : struck;
        return IsLiving(taker) ? taker : null;
    }

    // her part of a hit, already cut by the plant's armor, as true damage (Tommy, 2026-12-30), so her own armor does nothing to it. no
    // element, as the Saguaro's: the insect's was counted with the plant's part. it was rolled with that too, crit and all, so it isn't
    // again, and nobody takes it for her. each time brings her next Sun nearer and is heard
    public void TakeShare(Plant plant, float amount, Entity source)
    {
        CutSunCooldown(plant);
        PlayBlock();
        Damage(amount, DamageType.True, ElementalType.Neutral, source, false, ShareTags);
    }

    // Tommy's block sound (2026-12-30: "new sound for iris when she blocks"), each time she takes damage off another plant. at most once
    // every blockSoundEvery seconds, so a swarm doesn't pile it up (a proposal of the prompt), by the real clock, not the game's speed
    private void PlayBlock()
    {
        if (IrisStats == null || Time.unscaledTime < _blockSoundAt) return;
        _blockSoundAt = Time.unscaledTime + IrisStats.blockSoundEvery;
        SfxPlayer.Play(IrisStats.blockSound, transform.position);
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
}
