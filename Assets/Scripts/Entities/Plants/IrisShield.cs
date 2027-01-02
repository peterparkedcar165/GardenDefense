using UnityEngine;

// HER SHIELD (Tommy, 2026-12-30, GD - Iris Paladin Prompt; the share is in the second path and the hit back goes by her Armor since
// 2026-12-31, both his): "each time her plant would take direct damage, physical or
// magic, she takes a % of it", and "each time she takes damage she hits the attacker back with damage based on the power of the
// attack". direct is every hit an insect makes but its damage over time (a proposal of the prompt). the numbers are in IrisData
public partial class Iris
{
    // Attack and Counter (Tommy, 2026-12-31: "it should also be tagged attack and counter damage"), and Melee as she is a melee plant
    // (Tommy, same day), so it never misses, sets off on hit effects and drinks with lifesteal like the other melee plants' attacks. not
    // passive damage any more, as it is in her Attack path now (Claude's reading)
    private static readonly DamageTag[] HitBackTags = { DamageTag.Attack, DamageTag.Melee, DamageTag.Counter };

    // of a hit on the plant she guards, how much she takes
    public float GuardShare => Mathf.Clamp01((IrisStats?.baseGuardShare ?? 0.5f) + (IrisStats?.path2GuardSharePerLevel ?? 0.05f) * effectivePath2Level);
    // of the whole hit, before anyone's armor, how much she hits back with: 3% for each point of the Armor she has right now (Tommy,
    // 2026-12-31: "make the retaliation 3% per armor yes", 1% earlier that day)
    public float HitBackShare => Mathf.Max(0f, armor) * (IrisStats?.hitBackPerArmor ?? 0.03f);

    // of her own Armor, what the plant she protects gets on top of its own (Tommy, 2026-12-31: "when protecting a plant, 50% of the
    // iris' armor is given to it", "+10% armor given per level"; 2027-01-01: "make it start at 25%"). she keeps hers (Claude's reading), whatever it is at the moment
    public float ArmorGiven => (IrisStats?.baseArmorGiven ?? 0.25f) + (IrisStats?.path2ArmorGivenPerLevel ?? 0.1f) * effectivePath2Level;

    // who has some of it now, and how much
    private Plant _armored;
    private int _armorGiven;
    // for the texts of the two status effects below
    public int ArmorGivenNow => _armorGiven;
    public float HealShare => IrisStats?.healShare ?? 0.25f;
    public float SunCut => IrisStats?.sunCutPerShare ?? 1f;

    // hers changes with her level, her mulches and what is on her, so it is looked at every frame, and taken back as she leaves. with it
    // come and go the two status effects that show she protects it (Tommy, 2027-01-01): Protecting on her, Protected on the plant
    private void GiveArmor()
    {
        Plant to = IsAlive ? Ward : null;
        int gives = to != null ? Mathf.RoundToInt(Mathf.Max(0f, armor) * ArmorGiven) : 0;
        if (to == _armored && gives == _armorGiven) return;
        bool another = to != _armored;
        if (_armored != null)
        {
            _armored.armorAdder -= _armorGiven;
            if (another) _armored.RemoveEffect<ProtectedEffect>(this);
        }
        if (another) RemoveEffect<ProtectingEffect>();
        _armored = to;
        _armorGiven = gives;
        if (to == null) return;
        to.armorAdder += gives;
        if (!another) return;
        to.ApplyEffect(new ProtectedEffect(to, this));
        ApplyEffect(new ProtectingEffect(this, to));
    }

    // until her shield can be heard again
    private float _blockSoundAt;

    // the Iris who takes her share of this hit on a plant, null for none
    public static Iris Shielding(Plant plant, DamageType damageType, DamageTag[] tags)
    {
        if (damageType == DamageType.True || Has(tags, DamageTag.DoT) || Has(tags, DamageTag.Redirected)) return null;
        return ProtectorOf(plant);
    }

    // the Iris who protects this plant right now, null for none
    private static Iris ProtectorOf(Plant plant) =>
        plant.occupiedTile != null && plant.occupiedTile.sharer is Iris iris && iris.IsAlive && iris.Ward == plant ? iris : null;

    // who gets the status effect an insect puts on someone: that one, or at max Attack level the Iris who protects it (Tommy,
    // 2026-12-31: "whenever an insect would inflict a status effect on the protected plant, it goes to the iris instead"). every
    // insect's Attack and shot asks here once its hit is through, so a new one has to as well. a change of temperature is no status
    // effect and stays on the plant. null when the one who would get it isn't alive any more
    public static Entity TakerOfEffects(Entity struck)
    {
        struck = InPlaceOf(struck);
        Iris protector = struck is Plant plant ? ProtectorOf(plant) : null;
        Entity taker = protector != null && protector.IsPath1Maxed ? protector : struck;
        return IsLiving(taker) ? taker : null;
    }

    // max Passive level: of any healing she or her plant receives, 25% also goes to the other (Tommy, 2026-12-31). what they really got,
    // so nothing for a heal past full health (Claude's reading). it "should not stack with itself": while one is given, no heal is
    // shared again, not even one that heal sets off
    private static bool _sharingHeal;

    private void OnAnyHeal(EntityEventData heal)
    {
        if (_sharingHeal || !IsPath2Maxed || !IsAlive || heal.amount <= 0f) return;
        Plant ward = Ward;
        if (ward == null) return;
        Plant other = heal.target == this ? ward : heal.target == ward ? this : null;
        if (other == null) return;
        // hers in the Stats window, without her Healing Bonus, so it is 25% and no more. what the other has of Healing Received counts.
        // a share of regeneration is regeneration too
        float share = heal.amount * HealShare / Mathf.Max(0.01f, 1f + healingBonus);
        _sharingHeal = true;
        try { other.Heal(share, this, heal.healTags); }
        finally { _sharingHeal = false; }
    }

    // her part of a hit, already cut by the plant's armor, so her own does nothing to it, as with true damage (Tommy, 2026-12-30). it was
    // rolled with the plant's part too, crit and all, so it isn't again, and nobody takes it for her. it has the type and tags of the
    // hit on the plant (Tommy, 2026-12-31: "all damages types and tags dealt to the protected plant should also be dealt to the iris when
    // its redirected"), so a Calendula's wisps on her answer a magic one; its element too, and that her armor still doesn't cut it, are
    // Claude's readings. each time brings her next Sun nearer and is heard
    public void TakeShare(float amount, DamageType type, ElementalType element, Entity source, DamageTag[] tags)
    {
        CutSunCooldown();
        PlayBlock();
        int count = tags?.Length ?? 0;
        DamageTag[] hers = new DamageTag[count + 1];
        if (count > 0) System.Array.Copy(tags, hers, count);
        hers[count] = DamageTag.Redirected;
        NextHitWorkedOut = true;
        Damage(amount, type, element, source, false, hers);
    }

    // Tommy's block sound (2026-12-30: "new sound for iris when she blocks"), each time she takes damage off another plant, and each time
    // she hits back, protecting a plant or not (Tommy, 2027-01-01: "its the sound that should be played for the counter attack"). a hit on
    // her plant that she answers does both at once and is heard once. at most once every blockSoundEvery seconds, so a swarm doesn't pile
    // it up (a proposal of the prompt), by the real clock, not the game's speed
    private void PlayBlock()
    {
        if (IrisStats == null || Time.unscaledTime < _blockSoundAt) return;
        _blockSoundAt = Time.unscaledTime + IrisStats.blockSoundEvery;
        SfxPlayer.Play(IrisStats.blockSound, transform.position);
    }

    private void OnAnyEntityHit(EntityEventData hit)
    {
        WeighDown(hit);
        // a hit on herself, with nobody's part in it
        if (hit.target != this || Has(hit.tags, DamageTag.DoT) || Has(hit.tags, DamageTag.Redirected)) return;
        HitBack(hit.source, hit.amount, hit.tags);
    }

    // hitting back can't set off another hit back (an insect that hits back when hit)
    private static bool _hittingBack;

    // power: the whole hit. for one on her plant once that hit is through (Entity.Damage), as it may kill the insect
    public void HitBack(Entity source, float power, DamageTag[] tags)
    {
        if (_hittingBack || !IsAlive || power <= 0f || source is not Insect attacker || attacker == null || !attacker.IsAlive) return;
        RememberHit(attacker);
        // only one that hit up close (Tommy, 2026-12-31: "please specify direct melee"), a ranged insect gets nothing back
        if (!Has(tags, DamageTag.Melee)) return;
        PlayBlock();
        _hittingBack = true;
        // held before the hit, which can be its end: a star and sparkles where it lands (Tommy, 2027-01-01, GD - Iris Light Prompt)
        BodySpot on = BodyLights.Hold(attacker);
        bool landed = false;
        try { landed = attacker.Damage(power * HitBackShare, damageType, elementalType, this, false, HitBackTags); }
        finally
        {
            _hittingBack = false;
            if (landed) IrisStrike.Hit(this, on);
            else BodyLights.Release(ref on);
        }
    }
}
