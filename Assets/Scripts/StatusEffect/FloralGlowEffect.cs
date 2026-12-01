using UnityEngine;

// Floral Glow on the plant the Calendula's sent wisp guards (Tommy, 2026-12-01, GD - Calendula Rework Prompt): her light
// and her wisp's Magic Armor, both kept in step with her live path 2 level, her backfire (Calendula listens for the hits),
// Attack Speed (her guard bonus, plus the path 3 max level bonus), and the fire on its attacks, as Floral Glow always had
public class FloralGlowEffect : StatusEffect
{
    private readonly Calendula calendula;

    // what this guard has given the plant so far, so a change of hers moves it by the difference and the end takes back
    // exactly that
    private float _lightGiven;
    private float _magicArmorGiven;
    private float _attackSpeedGiven;
    private float MaxLevelAttackSpeedBonus => (calendula?.data as CalendulaData)?.floralGlowMaxLevelAttackSpeedBonus ?? 0.15f;

    public FloralGlowEffect(Entity target, float duration, int level, Entity source, Calendula calendula)
        : base(target, duration, level, source)
    {
        this.calendula  = calendula;
        effectType      = Type.positive;
        elementalType   = ElementalType.Fire;
        // only one Floral Glow may be active on a plant at a time, regardless of which Calendula
        // cast it - a new cast always replaces whatever's currently active (see Entity.ApplyEffect)
        sourceStackable = false;
    }

    // 25% base, +5% per level, 50% at max level, defined on CalendulaData
    private float DamageScaling => calendula?.FloralGlowDamageScaling ?? 0.25f;

    // read generically by Projectile (fly particle attached on spawn, hit particle played
    // alongside the projectile's own) off whichever Calendula granted this instance
    public GameObject FlyParticlePrefab => calendula?.FloralGlowFlyParticlePrefab;
    public GameObject HitParticlePrefab => calendula?.FloralGlowHitParticlePrefab;

    public override void OnApply()
    {
        Plant plant = target as Plant;
        if (plant == null) return;
        StatusIndicator.Spawn(target.transform.position + new Vector3(0.4f, 0f, 0f), "Floral Glow", new Color(1f, 0.6f, 0f));

        _attackSpeedGiven = (calendula != null ? calendula.GuardAttackSpeedBonus : 0f)
            + (calendula != null && calendula.IsPath3Maxed ? MaxLevelAttackSpeedBonus : 0f);
        plant.attackSpeedMultiplier += _attackSpeedGiven;
        KeepInStep(plant);
        plant.UpdateStats();
    }

    public override void OnTick(float deltaTime) => KeepInStep(target as Plant);

    // her light and her wisp's Magic Armor as they are now
    private void KeepInStep(Plant plant)
    {
        if (plant == null || calendula == null) return;
        float light = calendula.baseLightEmissionRange;
        if (!Mathf.Approximately(light, _lightGiven))
        {
            plant.lightEmissionRangeAdder += light - _lightGiven;
            _lightGiven = light;
        }
        float magicArmor = calendula.WispMagicArmor;
        if (!Mathf.Approximately(magicArmor, _magicArmorGiven))
        {
            plant.magicArmorAdder += magicArmor - _magicArmorGiven;
            _magicArmorGiven = magicArmor;
        }
    }

    public override void OnExpire()
    {
        Plant plant = target as Plant;
        if (plant == null) return;
        plant.lightEmissionRangeAdder -= _lightGiven;
        plant.magicArmorAdder -= _magicArmorGiven;
        plant.attackSpeedMultiplier -= _attackSpeedGiven;
        _lightGiven = _magicArmorGiven = _attackSpeedGiven = 0f;
        plant.UpdateStats();
        if (calendula != null) calendula.OnGuardEnded(plant);
    }

    public void Trigger(Insect insect, float effectiveness)
    {
        if (calendula == null || insect == null || !insect.IsAlive) return;
        calendula.StartCoroutine(DelayedFireHit(insect, effectiveness));
    }

    private System.Collections.IEnumerator DelayedFireHit(Insect insect, float effectiveness)
    {
        yield return FireHitDelay;
        if (calendula == null || insect == null || !insect.IsAlive) yield break;
        float hitDamage = calendula.attackDamage * DamageScaling + calendula.skillDamageMultiplier * calendula.magicPower;
        // Igniting Glow is the only thing that lets this hit apply a Fire Primer like any other
        // Fire damage would - without it, NoPrimer suppresses that generic behavior entirely
        DamageTag[] tags = calendula.IgnitingGlowActive ? TagsWithPrimer : TagsNoPrimer;
        insect.Damage(hitDamage, DamageType.Magic, ElementalType.Fire, calendula, false, tags, false, effectiveness);
    }

    // made once and shared by every hit: nothing writes into them
    private static readonly UnityEngine.WaitForSeconds FireHitDelay = new UnityEngine.WaitForSeconds(0.03f);
    private static readonly DamageTag[] TagsWithPrimer = { DamageTag.SkillDamage, DamageTag.Coordinated, DamageTag.OnHit };
    private static readonly DamageTag[] TagsNoPrimer = { DamageTag.SkillDamage, DamageTag.Coordinated, DamageTag.OnHit, DamageTag.NoPrimer };

    private float CoordinatedDamage =>
        ((calendula?.attackDamage ?? 0f) * DamageScaling + (calendula?.skillDamageMultiplier ?? 0f) * (calendula?.magicPower ?? 0f))
        * (1f + (calendula?.coordinatedDamage ?? 0f));

    public override string GetName() => "<color=orange>Floral Glow</color>";
    public override string GetDescription()
    {
        // no Coordinated Damage named here (Tommy, 2026-12-01); the hit is still tagged and scaled as one
        string desc = $"Attacks inflict an extra <color=green><b>{CoordinatedDamage:F0}</b></color> <color=orange><b>Fire</b></color> <color=#FFB6C1><b>Magic</b></color> damage hit from the <color=orange><b>Calendula</b></color>.";
        if (calendula != null && calendula.IgnitingGlowActive)
            desc += $"\n\nApplies a <color=orange><b>Fire</b></color> Primer.";
        if (calendula != null)
        {
            desc += $"\n\nHer golden wisp gives <color=green><b>+{calendula.WispMagicArmor:F0}</b></color> bonus <color=#FF69B4><b>Magic Armor</b></color> and her light, and backfires at insects that hit with <color=#FFB6C1><b>Magic</b></color> damage.";
            desc += $"\n\nIncreases <color=green><b>Attack Speed</b></color> by <color=green><b>{_attackSpeedGiven * 100f:F0}%</b></color>.";
        }
        return desc;
    }
}
