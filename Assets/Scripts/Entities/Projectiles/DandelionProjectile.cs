using UnityEngine;

// the dandelion's wand bolt (Tommy, 2026-12-04, his apprentice wizard kit): it hits its target, then jumps on to the
// nearest insect it hasn't hit within the jump range (2 tiles), as many times as it has chains. each chain deals 10% less
// of the bolt's damage, added up (the 6th deals 40%). like the leaf ranger's arrow it stops a moment on every hit, then
// flies at its next target, and a hop can land on any insect it touches on the way. the first hit is his attack; the
// chained ones are attacks too only at his attack's level 5 (on hit effects). a returned insect projectile at his
// passive's level 5 chains with one of these, starting at the insect it hit (StartChainFrom)
public class DandelionProjectile : Projectile
{
    // made once and shared by every hit: nothing writes into them
    private static readonly DamageTag[] HitTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };

    private const float HopPause = 0.05f;

    private float boltDamage;
    private int chainsLeft;
    private int chainIndex;
    private float jumpRange = 2f;
    private float falloffPerChain = 0.1f;
    private DamageTag[] chainTags = HitTags;
    private float pauseTimer;
    private bool awaitingRetarget;

    public override void Initialize(Vector3 target, float projectileDamage, float projectileSpeed, float maxRange, int piercing, DamageType damageType, ElementalType elementalType, Shooter source)
    {
        base.Initialize(target, projectileDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, source);
        boltDamage = projectileDamage;
    }

    // how it chains: how many times, how far a jump reaches, how much less each chain deals (added up) and the chained
    // hits' tags
    public void SetChains(int chains, float jumpRange, float falloffPerChain, DamageTag[] chainTags)
    {
        chainsLeft = Mathf.Max(0, chains);
        this.jumpRange = jumpRange;
        this.falloffPerChain = falloffPerChain;
        this.chainTags = chainTags;
    }

    // a bolt that is only the chain of a hit something else made on `from` (a returned projectile): it starts at that insect,
    // as its first chain. false when there is no insect to jump to, and it's gone
    public bool StartChainFrom(Insect from)
    {
        _alreadyHit.Add(from);
        chainIndex = 1;
        transform.position = from.transform.position;
        VisualHeightOffset = from.GetAimPoint().y - from.transform.position.y;
        PlaceVisualAndShadow();
        if (chainsLeft > 0 && RetargetNextChain())
        {
            chainsLeft--;
            return true;
        }
        Destroy(gameObject);
        return false;
    }

    // its damage keeps to itself, the base class's halving on a second hit doesn't apply
    protected override bool DisablePierceFalloff => true;

    protected override void Move()
    {
        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.deltaTime;
            if (pauseTimer <= 0f && awaitingRetarget)
            {
                awaitingRetarget = false;
                if (!RetargetNextChain())
                {
                    OnBeforeDestroy();
                    Destroy(gameObject);
                }
            }
            return;
        }
        base.Move();
    }

    protected override void OnHit(Insect insect)
    {
        float share = Mathf.Max(0f, 1f - falloffPerChain * chainIndex);
        insect.Damage(boltDamage * share, damageType, elementalType, source, true, chainIndex == 0 ? HitTags : chainTags);
        PlaySound(hit);
    }

    protected override void OnAfterHit(Insect insect)
    {
        if (chainsLeft > 0)
        {
            chainsLeft--;
            chainIndex++;
            pauseTimer = HopPause;
            awaitingRetarget = true;
            return;
        }
        OnBeforeDestroy();
        Destroy(gameObject);
    }

    // the nearest live hostile insect it hasn't hit within the jump range, counting how high it flies (as the leaf ranger's
    // bounce does). a hop only goes a little past its jump: one whose target dies doesn't fly on across the map
    private bool RetargetNextChain()
    {
        Insect nearest = null;
        float nearestDistance = jumpRange;
        foreach (Insect i in Insect.allInsects)
        {
            if (i == null || !i.IsAlive || i.team == Team.Friendly || i.isBurrowed) continue;
            if (_alreadyHit.Contains(i)) continue;
            float ground = Vector3.Distance(transform.position, i.transform.position);
            float height = i.GetAimPoint().y - i.transform.position.y;
            float distance = Mathf.Sqrt(ground * ground + height * height);
            if (distance > nearestDistance) continue;
            nearestDistance = distance;
            nearest = i;
        }
        if (nearest == null) return false;

        spawnPosition = transform.position;
        maxRange = jumpRange + HopOvershoot;
        trackedTarget = nearest.gameObject;
        trackedInsect = nearest;
        direction = (nearest.transform.position - transform.position).normalized;
        return true;
    }

    private const float HopOvershoot = 1f;
}
