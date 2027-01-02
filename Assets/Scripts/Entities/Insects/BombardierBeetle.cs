using UnityEngine;

// ranged artillery insect: implements IShooterInsect, so Insect.target's base getter already
// returns null for it (base UpdateAttack() no-ops, never melees) without needing its own
// override. instead it runs its own scan/lock/charge/fire cycle every frame via Update(),
// independent of whether it's currently being carried - this is what lets it fire while being
// carried without the base Insect class needing to know anything about it
public class BombardierBeetle : Insect, IShooterInsect
{
    private BombardierBeetleData BData => data as BombardierBeetleData;

    private float fireCooldownTimer;
    private bool isCharging;
    private float chargeTimer;
    private bool isPostFireDelay;
    private float postFireTimer;
    private Entity lockedTarget;
    // its last bomb, gone once it has landed
    private BombardierBeetleProjectile lastBomb;
    public Entity ShotTarget => isCharging ? lockedTarget : lastBomb != null ? lastBomb.FlyingAt : null;
    // a taunt held it in place last frame, so it walks on once the taunt ends between shots
    private bool heldByTaunt;
    private Vector3 lockedPosition;
    // the light at its tail while it charges, and the circle on the ground where the bomb will hit, which goes on with the bomb (Tommy, 2027-01-02, GD - Wood Ant
    // and Bombardier Effects Prompt)
    private BeetleCharge glow;
    private BombTarget circle;

    // where the tip of its tail is, from the middle of its picture, in game pixels: to the side it doesn't face
    private const float TailBack = 34f;
    // in game pixels in the world. it goes with its body
    public Vector2 Tail
    {
        get
        {
            Vector2 body = (visual != null ? visual.position : transform.position) * GlowArt.PixelsPerTile;
            return ShooterPiece.Middle(body + new Vector2(_facingRight ? -TailBack : TailBack, 0f));
        }
    }

    private float ChargeTime => BData != null ? BData.attackChargeTime : 0.75f;
    private float SplashRadius => BData != null ? BData.splashRadius : 1f;

    private void ShowCharge()
    {
        float whole = Mathf.Max(0.01f, ChargeTime), past = Mathf.Min(whole, whole - chargeTimer);
        float flight = Vector3.Distance(Tail / GlowArt.PixelsPerTile, lockedPosition) / Mathf.Max(0.01f, BData != null ? BData.projectileSpeed : 4f);
        glow ??= BeetleCharge.On(this);
        glow.Show(past / whole);
        circle ??= BombTarget.Begin();
        circle.Show(this, lockedPosition, SplashRadius, past / (whole + flight));
    }

    // cut off: both go at once
    private void StopCharge()
    {
        glow?.Stop();
        glow = null;
        circle?.Stop();
        circle = null;
    }

    private float PostFireDelay => BData != null ? BData.postFireDelay : 0.35f;

    // it stands for the rest of its shot and the beat after it, and for good while a taunt holds it
    protected override float OwnStop => !attackMovementPaused ? 0f : heldByTaunt ? Mathf.Infinity
        : isCharging ? chargeTimer + PostFireDelay : isPostFireDelay ? postFireTimer : 0f;
    protected override float NextStop => team != Team.Friendly && attackSpeed > 0f && PlantInRange()
        ? Mathf.Max(0f, 1f / attackSpeed - fireCooldownTimer) : Mathf.Infinity;

    private bool PlantInRange()
    {
        foreach (Plant plant in Plant.allPlants)
            if (plant != null && plant.IsAlive && CanReachPlant(plant) &&
                plant.SeenDistance(Vector3.Distance(transform.position, plant.GetApproachPoint(transform.position))) <= attackRange) return true;
        return false;
    }

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        aggressivity = Aggressivity.High;
    }

    // a lobber: its shot falls on any plant, on highground and on water too (Tommy, 2026-12-08)
    protected override bool IsLobber => true;

    protected override void Update()
    {
        base.Update();
        if (isDying)
        {
            StopCharge();
            return;
        }
        TickAttack();
    }

    private void TickAttack()
    {
        // a turned one (hypnotized, or under Mind Control) bombs the insects in its range, never the plants (Tommy,
        // 2026-12-25; it used to go on bombing them). a bomb it was charging at a plant as it turned is dropped
        bool friend = team == Team.Friendly;
        if (friend && isCharging && lockedTarget is not Insect)
        {
            isCharging = false;
            StopCharge();
            lockedTarget = null;
            fireCooldownTimer = 0f;
            attackMovementPaused = false;
        }

        // while an active Taunt's taunter is a living plant or an acorn knight's buckler (Tommy, 2026-12-24), or a friendly
        // insect that holds it (2026-12-28), it takes
        // absolute priority over the normal backline scan and forces the beetle to root in place, per IShooterInsect's
        // contract: forced to engage the taunter via its own shoot mechanism, never melee
        Entity tauntTarget = friend ? null : GetTauntTarget();
        bool isTaunted = tauntTarget != null;

        // taunted: stand completely still for as long as the taunt holds, not just during the
        // charge/post-fire windows like the normal cycle allows. a taunt that ends while it waits
        // between shots lets it walk on, as the end of its post fire delay would
        if (isTaunted && carriedBy == null)
            attackMovementPaused = true;
        else if (heldByTaunt && carriedBy == null && !isCharging && !isPostFireDelay)
            attackMovementPaused = false;
        heldByTaunt = isTaunted;

        // stays rooted for a beat after firing before it starts walking again, then the attack
        // speed cooldown below plays out while it's free to move, until it's ready to stop again
        if (isPostFireDelay)
        {
            postFireTimer -= Time.deltaTime;
            if (postFireTimer <= 0f)
            {
                isPostFireDelay = false;
                if (carriedBy == null && !isTaunted)
                    attackMovementPaused = false;
            }
            return;
        }

        if (isCharging)
        {
            // an Iris who got to her plant meanwhile: the bomb is for the plant
            Entity meant = Iris.InPlaceOf(lockedTarget);
            if (meant != lockedTarget)
            {
                lockedTarget = meant;
                lockedPosition = meant.transform.position;
            }
            chargeTimer -= Time.deltaTime;
            ShowCharge();
            if (chargeTimer <= 0f && !WaitsFor(lockedTarget))
                FireProjectile();
            return;
        }

        if (HasEffect<HardCrowdControl>()) return;
        if (attackSpeed <= 0f) return;

        fireCooldownTimer += Time.deltaTime;
        if (fireCooldownTimer < 1f / attackSpeed) return;

        // a taunt bypasses the backline scan (and its attackRange gate) entirely - being forced
        // to engage something specific shouldn't depend on it happening to be in scan range
        Entity candidate = friend ? FoeInAttackRange() : isTaunted ? tauntTarget : FindBacklineTarget();
        if (candidate == null || WaitsFor(candidate)) return; // stays "ready" and keeps rescanning every frame until one appears

        fireCooldownTimer = 0f;
        lockedTarget = candidate;
        lockedPosition = candidate.transform.position;
        isCharging = true;
        chargeTimer = ChargeTime;

        // grounded: the charge visibly roots it in place. carried: it keeps moving with its
        // carrier and fires anyway, per spec. uses attackMovementPaused (not movementPaused) so
        // a charging/recovering beetle still reads as pickup-eligible to a Duskdarter
        if (carriedBy == null)
            attackMovementPaused = true;
    }

    // among plants within attack range, picks the one furthest from any Path tile (the deepest
    // "backline" plant) rather than the nearest one
    private Plant FindBacklineTarget()
    {
        Plant best = null;
        float bestPathDist = -1f;

        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            if (!CanReachPlant(plant)) continue;

            float rangeDist = plant.SeenDistance(Vector3.Distance(transform.position, plant.GetApproachPoint(transform.position)));
            if (rangeDist > attackRange) continue;

            float pathDist = DistanceToNearestPathTile(plant.transform.position);
            if (pathDist > bestPathDist)
            {
                bestPathDist = pathDist;
                best = plant;
            }
        }

        return best;
    }

    private static float DistanceToNearestPathTile(Vector3 position)
    {
        float best = float.MaxValue;
        foreach (Tile tile in Tile.allTiles.Values)
        {
            if (tile == null || tile.tileType != TileType.Path) continue;
            float d = Vector3.Distance(position, tile.transform.position);
            if (d < best) best = d;
        }
        return best == float.MaxValue ? 0f : best;
    }

    // fires at the locked position regardless of whether the target is still alive, still in
    // range, or (if carried) the beetle has since wandered off - the lock is final the instant
    // the charge begins
    private void FireProjectile()
    {
        isCharging = false;
        // an insect walks on while it charges: the bomb goes where that one will be as it comes down
        if (lockedTarget is Insect foe && IsLiving(foe))
        {
            float flight = Vector3.Distance(transform.position, foe.transform.position) / Mathf.Max(0.1f, BData != null ? BData.projectileSpeed : 4f);
            lockedPosition = foe.PredictPosition(flight);
        }
        SpawnProjectile(lockedPosition, lockedTarget);
        StopCharge();
        lockedTarget = null;

        // attackMovementPaused (if it was ever set) stays true through this delay too - only
        // cleared once the delay itself elapses, in TickAttack
        isPostFireDelay = true;
        postFireTimer = PostFireDelay;
    }

    private void SpawnProjectile(Vector3 impactPosition, Entity primaryTarget)
    {
        GameObject prefab = BData != null ? BData.projectilePrefab : null;
        if (prefab == null) return;

        // from the tip of its tail (Tommy, 2027-01-02; the middle of its picture until then), which goes up and down with its picture. the root
        // stays the anchor for all targeting and range logic above, this only affects where the bomb comes from
        Vector3 launchPosition = Tail / GlowArt.PixelsPerTile;

        GameObject obj = Instantiate(prefab, launchPosition, Quaternion.identity);
        BombardierBeetleProjectile proj = obj.GetComponent<BombardierBeetleProjectile>();
        if (proj == null) return;
        lastBomb = proj;

        float splashPercent       = BData != null ? BData.splashDamagePercent  : 0.5f;
        float splashRadius        = SplashRadius;
        float scorchChance        = BData != null ? BData.scorchChance        : 0.5f;
        float scorchDuration      = BData != null ? BData.scorchDuration      : 8f;
        float scorchDPS           = BData != null ? BData.scorchDPS           : 16f;
        float scorchHealthPercent = BData != null ? BData.scorchHealthPercent : 0.04f;
        float projSpeed           = BData != null ? BData.projectileSpeed     : 4f;

        proj.Initialize(launchPosition, impactPosition, primaryTarget,
            attackDamage, attackDamage * splashPercent, splashRadius,
            scorchChance, scorchDuration, scorchDPS, scorchHealthPercent,
            attackDamageType, attackElementalType, this, projSpeed);
        proj.Bring(circle, ChargeTime);
        circle = null;
    }

    public override string GetAbilityDescription() =>
        "Lobs a fire bomb at whichever plant sits deepest in the garden, scorching it and anything nearby.";
}
