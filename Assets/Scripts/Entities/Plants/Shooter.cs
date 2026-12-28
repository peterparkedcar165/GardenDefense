using UnityEngine;
using System.Collections.Generic;

public abstract class Shooter : Plant
{
    public override bool UsesTargeting => true;
    // whether its shots need a clear line comes from its category (PlantData.attackStyle: Shooter yes, Lobber no, Tommy
    // 2026-11-30); Carrot is a shooter in code but a Lobber in data, its attack comes from below. the Waterlily lobs only at
    // her attack path's max level (Waterlily.NeedsLineOfSight)
    public GameObject projectilePrefab;
    // base and final (projectileSpeed lives on Entity now)
    public float baseMaxRange, maxRange;
    public int basePiercing, piercing;
    // bonuses
    protected float maxRangeAdder, maxRangeMultiplier;
    public int piercingAdder;

    // fires every time this specific Shooter actually looses a shot (right alongside Shoot()/
    // OnShoot(), regardless of whether a subclass's OnShoot override calls base), carrying the
    // GameObject it aimed at. Carrot's Soil Bond (and OldCarrot's Psionic Bond) subscribes to a
    // specific bound instance's OnFired rather than a global broadcast, so it only ever reacts
    // to that one plant shooting
    public event System.Action<GameObject> OnFired;

    public override void UpdateStats()
    {
        base.UpdateStats();
        maxRange = Mathf.Max(baseMaxRange + maxRangeAdder + (baseMaxRange * maxRangeMultiplier), attackRange);
        piercing = basePiercing + piercingAdder;
    }

    protected override void Awake()
    {
        base.Awake();
        if (data != null)
        {
            baseProjectileSpeed = data.baseProjectileSpeed;
            baseMaxRange        = data.baseMaxRange;
            basePiercing        = data.basePiercing;
        }
    }

    protected override void Update()
    {
        base.Update();

        attackCooldown = 1 / attackSpeed;

        if (attackCooldownTimer < attackCooldown)
        {
            attackCooldownTimer += Time.deltaTime;
        }
        else if (!IsStunned && !IsChanneling && !AttackHeld)
        {
            GameObject target = FindTarget();
            if (target != null)
            {
                FaceAttackTarget(target);
                attackCooldownTimer = 0;
                Vector3 predictedPosition = PredictTargetPosition(target);
                Shoot(predictedPosition);
                OnShoot();
                OnFired?.Invoke(target);
                if (data != null && !PlaysOwnAttackSound) SfxPlayer.Play(data.attackSound, transform.position);
                CountForTwinPod(target);
            }
        }

    }

    // a shooter's attack is a projectile; the ones whose attack is a beam or an instant hit say false (Plant.FiresTwinShots)
    public override bool FiresTwinShots => true;

    // its attack at target was made: its Twin Pods count it, and a charged one fires its extra shot. a plant whose shots leave
    // later, or whose attack is a projectile only some of the time, does this itself as they go (the Snowdrop)
    protected virtual void CountForTwinPod(GameObject target) => TwinPodAfterAttack(target, FindTwinTarget, TwinShot);

    // a Twin Pod shot's target: its next pick by its own targeting (the insect it just shot is left out meanwhile)
    protected virtual GameObject FindTwinTarget() => FindTarget();

    // a Twin Pod shot: the same attack once more, at other. a plant whose attack can't start again while one is on its way
    // (a wind up, a charge) fires its extra projectile itself instead
    protected virtual void TwinShot(GameObject other) => Shoot(PredictTargetPosition(other));

    // true while something of the plant's own keeps it from attacking (the dandelion holding a projectile he caught)
    protected virtual bool AttackHeld => false;

    protected abstract void Shoot(Vector3 target);
    protected virtual void OnShoot() {}

    protected override GameObject GetHighlightTarget() => FindTarget();

    // opt out of the automatic once-per-Shoot() attack sound above, for plants (e.g. Sunflower's
    // triple shot) where a single Shoot() call can fire multiple projectiles and each one should
    // get its own sound instead - such plants play data.attackSound themselves per projectile
    protected virtual bool PlaysOwnAttackSound => false;

    protected virtual GameObject FindTarget()
    {
        switch (targeting)
        {
            case TARGETING.First:     return FindFirst(Insect.allInsects);
            case TARGETING.Nearest:   return FindNearest(Insect.allInsects);
            case TARGETING.Last:      return FindLast(Insect.allInsects);
            case TARGETING.Strongest: return FindStrongest(Insect.allInsects);
            case TARGETING.Fastest:   return FindFastest(Insect.allInsects);
            case TARGETING.Slowest:   return FindSlowest(Insect.allInsects);
            default:                  return FindBySharedTargeting(Insect.allInsects);
        }
    }

    protected virtual Vector3 PredictTargetPosition(GameObject target)
    {
        Insect insect = target.GetComponent<Insect>();

        if (insect == null)
        return target.transform.position;

        Vector3 aimPos = insect.GetAimPoint();
        float distance = Vector3.Distance(transform.position, aimPos);
        float travelTime = distance / projectileSpeed;
        Vector3 predictedPosition = aimPos + insect.GetVelocity() * 0.75f * travelTime;

        return predictedPosition;
    }

}
