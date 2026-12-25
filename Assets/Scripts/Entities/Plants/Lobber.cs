using UnityEngine;

public abstract class Lobber : Plant
{
    public override bool UsesTargeting => true;
    public GameObject projectilePrefab;

    [Header("Lobber")]
    public float baseAoERadius = 1.5f;
    public float aoERadius;
    public float minFlightDuration = 0.5f;
    public float projectileHeight = 1.2f;

    protected float aoERadiusAdder;

    protected override void Awake()
    {
        base.Awake();
        if (data != null)
        {
            baseProjectileSpeed = data.baseProjectileSpeed;
            baseAoERadius       = data.baseAoERadius;
            minFlightDuration   = data.minFlightDuration;
            projectileHeight    = data.projectileHeight;
        }
    }

    public override void UpdateStats()
    {
        base.UpdateStats();
        aoERadius = baseAoERadius + aoERadiusAdder;
    }

    protected override void Update()
    {
        base.Update();

        attackCooldown = 1f / attackSpeed;
        if (attackCooldownTimer < attackCooldown)
        {
            attackCooldownTimer += Time.deltaTime;
        }
        else if (!IsStunned && !IsChanneling)
        {
            GameObject target = FindLobberTarget();
            if (target != null)
            {
                FaceAttackTarget(target);
                attackCooldownTimer = 0f;
                Fire(target, GetLandingPosition(target));
                if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
                // Twin Pod (Tommy, 2026-12-25: it works for lobbers too): only a lob at an insect counts, and the extra lob
                // goes at the next insect its targeting picks (a heal lob at a plant isn't an attack)
                TwinPodAfterAttack(target, FindInsectByTargeting, other => Fire(other, GetLandingPosition(other)));
            }
        }
    }

    public override bool FiresTwinShots => true;

    public virtual GameObject FindLobberTarget() => FindInsectByTargeting();

    // the insect its targeting mode picks
    protected GameObject FindInsectByTargeting()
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

    protected override GameObject GetHighlightTarget() => FindLobberTarget();

    protected virtual Vector3 GetLandingPosition(GameObject target)
    {
        Insect insect = target.GetComponent<Insect>();
        if (insect != null && insect.IsAlive)
        {
            float dist = Vector3.Distance(transform.position, insect.transform.position);
            float travelTime = dist / Mathf.Max(projectileSpeed, 0.01f);
            return insect.GetAimPoint() + insect.GetVelocity() * 0.75f * travelTime;
        }
        return target.transform.position;
    }

    protected abstract void Fire(GameObject target, Vector3 landingPos);
}
