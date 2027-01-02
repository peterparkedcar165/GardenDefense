using UnityEngine;

// the Wood Ant (Tommy, 2026-11-30, GD - Wood Ant Prompt): a ranged acid sprayer, the Acorn Knight's counter. it walks its
// path, and when a plant is in range and in sight it stops and channels, a ball of acid growing at its abdomen for WoodAntData.channelTime (WoodAntCharge),
// then sprays it at the plant: Poison Magic damage and Corrosion (WoodAntProjectile). it stays rooted a beat, then walks on,
// or channels again once its attack speed allows if a plant is still in range. a stun, freeze, knock up or any other hard
// crowd control while it channels cuts the spray off (proposal). like the Bombardier Beetle it never melees
// (IShooterInsect): a taunt pulls its spray (a plant's, or an acorn knight's buckler's, Tommy 2026-12-24), an Oblivious one
// ignores plants. being Magic, its hits never put the Acorn Knight in Guard Stance, unless he has Magical Buckler
public class WoodAnt : Ant, IShooterInsect
{
    private WoodAntData WData => data as WoodAntData;

    private float cooldownTimer;
    private bool channeling;
    private float channelTimer;
    private float postFireTimer;
    private Entity lockedTarget;
    // its last spray, gone once it has landed
    private WoodAntProjectile lastSpray;
    public Entity ShotTarget => channeling ? lockedTarget : lastSpray != null ? lastSpray.FlyingAt : null;
    // a taunt held it in place last frame, so it walks on once the taunt ends between sprays
    private bool heldByTaunt;
    // the ball of acid while it channels, and the dots to whom it aims at (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt)
    private WoodAntCharge glow;

    // where the end of its abdomen is, from the middle of its picture, in game pixels: to the side it doesn't face, and up
    private const float AbdomenBack = 22f, AbdomenUp = -2f;
    // the middle of the ball, in game pixels in the world. it goes with its body
    public Vector2 Ball
    {
        get
        {
            Vector2 body = (visual != null ? visual.position : transform.position) * GlowArt.PixelsPerTile;
            return ShooterPiece.Middle(body + new Vector2(_facingRight ? -AbdomenBack : AbdomenBack, AbdomenUp));
        }
    }

    private float ChannelTime => WData != null ? WData.channelTime : 2.5f;
    private float PostFireDelay => WData != null ? WData.postFireDelay : 0.35f;

    // it stands for the rest of its spray and the beat after it, and for good while a taunt holds it
    protected override float OwnStop => !attackMovementPaused ? 0f : heldByTaunt ? Mathf.Infinity
        : channeling ? channelTimer + PostFireDelay : Mathf.Max(0f, postFireTimer);
    protected override float NextStop => team != Team.Friendly && attackSpeed > 0f && attackDamage > 0f
        && !HasEffect<ObliviousEffect>() && NearestPlantInRange() != null ? Mathf.Max(0f, 1f / attackSpeed - cooldownTimer) : Mathf.Infinity;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
    }

    protected override void Update()
    {
        base.Update();
        if (isDying)
        {
            StopChannel();
            return;
        }
        TickAttack();
    }

    private void TickAttack()
    {
        // a turned one (hypnotized, or under Mind Control) sprays the insects in its range, never a plant (Tommy,
        // 2026-12-25; it used to stop spraying). a spray it was charging at a plant as it turned is dropped
        bool friend = team == Team.Friendly;
        if (friend && channeling && lockedTarget is not Insect)
        {
            StopChannel();
            lockedTarget = null;
            cooldownTimer = 0f;
            attackMovementPaused = false;
        }
        // a taunt's plant or buckler, or the friendly insect that holds it, goes before any other, and holds it in place for as
        // long as it lasts (IShooterInsect).
        // a taunt that ends while it waits between sprays lets it walk on, as its spray's end would
        Entity tauntTarget = friend ? null : GetTauntTarget();
        bool taunted = tauntTarget != null;
        if (taunted && carriedBy == null) attackMovementPaused = true;
        else if (heldByTaunt && carriedBy == null && !channeling && postFireTimer <= 0f) attackMovementPaused = false;
        heldByTaunt = taunted;

        if (postFireTimer > 0f)
        {
            postFireTimer -= Time.deltaTime;
            if (postFireTimer <= 0f && carriedBy == null && !taunted) attackMovementPaused = false;
            return;
        }

        if (channeling)
        {
            // an Iris who got to her plant meanwhile: the spray is for the plant
            lockedTarget = Iris.InPlaceOf(lockedTarget);
            if (HasEffect<HardCrowdControl>())
            {
                // cut off: it starts over from its attack speed's wait
                StopChannel();
                cooldownTimer = 0f;
                if (!taunted) attackMovementPaused = false;
                return;
            }
            channelTimer = Mathf.Max(0f, channelTimer - Time.deltaTime);
            ShowCharge(1f - channelTimer / Mathf.Max(0.01f, ChannelTime));
            if (channelTimer <= 0f && !WaitsFor(lockedTarget)) Fire();
            return;
        }

        if (HasEffect<HardCrowdControl>() || attackSpeed <= 0f || attackDamage <= 0f) return;
        cooldownTimer += Time.deltaTime;
        if (cooldownTimer < 1f / attackSpeed) return;

        Entity candidate = friend ? FoeInAttackRange()
            : taunted ? tauntTarget : HasEffect<ObliviousEffect>() ? null : NearestPlantInRange();
        if (candidate == null || WaitsFor(candidate)) return;   // stays ready and looks again every frame

        cooldownTimer = 0f;
        lockedTarget = candidate;
        channeling = true;
        channelTimer = ChannelTime;
        if (carriedBy == null) attackMovementPaused = true;
        _facingRight = candidate.transform.position.x > transform.position.x;
        ShowCharge(0f);
    }

    private Plant NearestPlantInRange()
    {
        Plant best = null;
        float bestDistance = float.MaxValue;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || !CanReachPlant(plant)) continue;
            float distance = plant.SeenDistance(Vector3.Distance(transform.position, plant.GetApproachPoint(transform.position)));
            if (distance > attackRange || distance >= bestDistance || !SeesTarget(plant)) continue;
            bestDistance = distance;
            best = plant;
        }
        return best;
    }

    // the spray leaves the abdomen at the plant or buckler it locked on, or the nearest plant still in range if that one is
    // gone meanwhile
    private void Fire()
    {
        channeling = false;
        Entity target = Entity.IsLiving(lockedTarget) ? lockedTarget : team == Team.Friendly ? FoeInAttackRange() : NearestPlantInRange();
        lockedTarget = null;
        Vector2 ball = Ball / GlowArt.PixelsPerTile;
        float launchHeight = ball.y - transform.position.y;
        Vector3 launch = new Vector3(ball.x, transform.position.y, 0f);
        StopChannel();
        if (target != null) Spray(launch, launchHeight, target);
        postFireTimer = PostFireDelay;
    }

    private void Spray(Vector3 launch, float launchHeight, Entity target)
    {
        GameObject prefab = WData != null ? WData.projectilePrefab : null;
        if (prefab == null) return;
        GameObject made = Instantiate(prefab, launch, Quaternion.identity);
        WoodAntProjectile spray = made.GetComponent<WoodAntProjectile>();
        if (spray == null)
        {
            Destroy(made);
            return;
        }
        lastSpray = spray;
        WoodAntData d = WData;
        spray.Initialize(launch, launchHeight, target, attackDamage, attackDamageType, attackElementalType, this,
            d != null ? d.projectileSpeed : 6f,
            d != null ? d.corrosionDuration : 8f,
            d != null ? d.corrosionInitialArmorShare : 0.25f,
            d != null ? d.corrosionArmorPerSecond : 1f);
    }

    // progress: 0 to 1. the ball grows with it and pulses faster as the spray nears, so the player can see it coming and stun it
    private void ShowCharge(float progress)
    {
        glow ??= WoodAntCharge.On(this);
        glow.Show(progress, lockedTarget);
    }

    private void StopChannel()
    {
        channeling = false;
        lockedTarget = null;
        glow?.Stop();
        glow = null;
    }

    public override string GetAbilityDescription()
    {
        WoodAntData d = WData;
        float channel = d != null ? d.channelTime : 2.5f;
        float duration = d != null ? d.corrosionDuration : 8f;
        float initialShare = d != null ? d.corrosionInitialArmorShare : 0.25f;
        float perSecond = d != null ? d.corrosionArmorPerSecond : 1f;
        return $"Stops and channels for <color=green><b>{channel:0.#}</b></color> seconds, then sprays acid at a plant in range, dealing " +
            $"<color=#A020F0><b>Poison</b></color> <color=#FFB6C1>Magic</color> Damage and applying <color=#A020F0><b>Corrosion</b></color> " +
            $"for <color=green><b>{duration:0.#}</b></color> seconds: <color=#00CED1><b>-{initialShare * 100f:0.#}% Armor</b></color> at once, then " +
            $"<color=#00CED1><b>-{perSecond:0.#} Armor</b></color> every second. Another spray refreshes it and keeps the Armor lost so far.\n\n" +
            $"A stun, a freeze or a knock up while it channels cancels the spray.";
    }
}
