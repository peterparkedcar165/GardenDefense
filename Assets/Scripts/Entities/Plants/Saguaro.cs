using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the saguaro, a big honcho with a club. his kit is Tommy's (2026-12-03, his saguaro rework prompt): the club swing,
// a passive that takes the melee hits on his neighbours and hits back, and home run. numbers Tommy didn't set are
// Claude's (proposal), all in SaguaroData
public class Saguaro : Aura
{
    private SaguaroData SagData => data as SaguaroData;

    // every placed saguaro, for the passive's search for one next to a hurt plant
    private static readonly List<Saguaro> placed = new List<Saguaro>();

    // growth node unlock ids
    public const string BarbedRetortUnlock = "saguaro_barbed_retort";
    public const string RetaliatorySpikesUnlock = "saguaro_retaliatory_spikes";
    public const string InstantSkillUnlock = "saguaro_instant_skill";

    // club swing: attack damage plus a share of his defense, the share growing per attack level
    private float DefenseScalingPercent => (SagData?.baseDefenseScalingPercent ?? 0.35f) + (SagData?.path1DefenseScalingPerLevel ?? 0.05f) * effectivePath1Level;
    private float SwingDamage => attackDamage + defense * DefenseScalingPercent;
    private float SwingStun => SagData?.swingStunDuration ?? 0.1f;
    // max attack level
    private float MaxDefenseHitPercent => SagData?.path1MaxDefenseHitPercent ?? 0.15f;
    private float MaxShieldPercent => SagData?.path1MaxShieldPercent ?? 0.1f;
    private float MaxShieldCapPercent => SagData?.path1MaxShieldCapPercent ?? 0.35f;

    // passive
    private float TauntInterval => SagData?.tauntInterval ?? 4f;
    private float TauntDuration => SagData?.tauntDuration ?? 2f;
    private float TauntMinHealth => SagData?.tauntMinHealth ?? 0.25f;
    private float CooldownCutOnHit => SagData?.cooldownCutOnHit ?? 0.1f;
    private float RetaliationDefensePercent => (SagData?.baseRetaliationDefensePercent ?? 0.2f) + (SagData?.path2RetaliationPerLevel ?? 0.04f) * effectivePath2Level;
    private float RetaliationDamage => defense * RetaliationDefensePercent;
    private float _tauntTimer;

    // home run: both hits' share of attack damage grows per skill level, and so does the knockback
    private float HomeRunBonus => (SagData?.path3DamagePerLevel ?? 0.1f) * effectivePath3Level;
    private float SlamAdPercent => (SagData?.slamDamagePercent ?? 1f) + HomeRunBonus;
    private float SlamDefensePercent => SagData?.slamDefensePercent ?? 0.5f;
    private float BatAdPercent => (SagData?.swingDamagePercent ?? 1.5f) + HomeRunBonus;
    private float BatDefensePercent => SagData?.swingDefensePercent ?? 0.75f;
    private float SlamDamage => attackDamage * SlamAdPercent + defense * SlamDefensePercent;
    private float BatDamage => attackDamage * BatAdPercent + defense * BatDefensePercent;
    private float KnockbackTiles => (SagData?.knockbackTiles ?? 12f) + (SagData?.path3KnockbackPerLevel ?? 0.25f) * effectivePath3Level;
    // the launch speed that keeps an insect up KnockUpAirTime seconds (up and down again under Insect.gravity)
    private float KnockUpAirTime => SagData?.knockUpAirTime ?? 1.5f;
    private float KnockUpForce => Insect.gravity * KnockUpAirTime * 0.5f;
    private float SwingDelay => SagData?.swingDelay ?? 0.8f;
    private float BatAirTime => SagData?.batAirTime ?? 1.2f;
    private Coroutine _homeRun;
    private bool HomeRunning => _homeRun != null;

    // shared by every hit, nothing writes into them
    private static readonly DamageTag[] SwingTags = { DamageTag.AoE, DamageTag.Attack, DamageTag.Melee, DamageTag.Counter };
    private static readonly DamageTag[] DefenseHitTags = { DamageTag.OnHit };
    private static readonly DamageTag[] RetaliationTags = { DamageTag.PassiveDamage, DamageTag.Counter };
    // what he takes for the plant next to him: true damage, or at max passive level physical damage his own defense reduces
    private static readonly DamageTag[] RedirectTags = { DamageTag.Redirected, DamageTag.True };
    private static readonly DamageTag[] MaxRedirectTags = { DamageTag.Redirected };
    private static readonly DamageTag[] HomeRunTags = { DamageTag.SkillDamage, DamageTag.AoE, DamageTag.Melee };
    // max skill level (Tommy): the slam and the swing count as attacks, so their on hit effects go off
    private static readonly DamageTag[] HomeRunAttackTags = { DamageTag.SkillDamage, DamageTag.AoE, DamageTag.Melee, DamageTag.Attack };

    // a retaliation can't set off another one (an insect that hits back when hit)
    private static bool _retaliating;

    // toggles his target like the acorn knight: the target picks which side he swings at
    public override bool UsesTargeting => true;
    protected override GameObject GetHighlightTarget() => FindTarget()?.gameObject;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        // how long Barbed Retort's and Retaliatory Spikes' Punctured lasts
        basePassiveDuration = 8f;
        Entity.OnEntityHit += HandleSelfDamaged;
        if (!BuildingPreview) placed.Add(this);

        // free skill readiness on placement, bypassing UnlockPath3() (which spends sun and adds to totalSunSpent) so
        // it can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityHit -= HandleSelfDamaged;
        placed.Remove(this);
    }

    protected override void Update()
    {
        base.Update();

        if (attackCooldownTimer < attackCooldown)
            attackCooldownTimer += Time.deltaTime;
        else if (!IsStunned && !IsChanneling && !HomeRunning)
        {
            Insect target = FindTarget();
            if (target != null) ClubSwing(target);
        }

        TickTaunt();
        TickLean();
    }

    // the same toggle target helpers every shooter uses (they already check attack range, night and flight)
    private Insect FindTarget()
    {
        GameObject target;
        switch (targeting)
        {
            case TARGETING.First:     target = FindFirst(Insect.allInsects);     break;
            case TARGETING.Nearest:   target = FindNearest(Insect.allInsects);   break;
            case TARGETING.Last:      target = FindLast(Insect.allInsects);      break;
            case TARGETING.Strongest: target = FindStrongest(Insect.allInsects); break;
            case TARGETING.Fastest:   target = FindFastest(Insect.allInsects);   break;
            case TARGETING.Slowest:   target = FindSlowest(Insect.allInsects);   break;
            default:                  target = FindBySharedTargeting(Insect.allInsects); break;
        }
        Insect insect = target != null ? target.GetComponent<Insect>() : null;
        return insect != null && !MeleeOutOfReach(insect) ? insect : null;
    }

    // attack

    // club swing (Tommy): like the acorn knight, he hits every insect in his attack range on his target's side (straight
    // above or below him counts as either side), each for attack damage plus a share of his defense, stunning it. at max
    // attack level each hit also deals a share of his defense as poison damage, and a share of all he dealt becomes
    // saguaro defense on himself
    private void ClubSwing(Insect target)
    {
        Attack();
        FaceAttackTarget(target.gameObject);
        float side = SideOf(target);
        Lean(side, SwingLeanDegrees);
        // the swing's hitbox, shown for a moment (Tommy, 2026-12-11): the half of his range on the side he swings at
        HitboxFlash.HalfCircle(transform.position, side > 0f ? 0f : 180f, attackRange, HitboxFlashColor);

        float dealt = 0f;
        foreach (Insect insect in SideHits(target, side))
        {
            if (insect == null || !insect.IsAlive) continue;
            dealt += Hit(insect, SwingDamage, SwingTags);
            if (insect.IsAlive) insect.ApplyEffect(new StunEffect(insect, SwingStun, 1, this));
            if (IsPath1Maxed && insect.IsAlive) dealt += Hit(insect, defense * MaxDefenseHitPercent, DefenseHitTags);
        }
        if (IsPath1Maxed) GainSaguaroArmor(dealt * MaxShieldPercent);
    }

    // the colour his hit areas flash in (proposal)
    private static readonly Color HitboxFlashColor = new Color(1f, 0.95f, 0.8f, 0.55f);

    // 1 when the insect is to his right, minus 1 when to his left
    private float SideOf(Insect insect)
    {
        float dx = insect.GetApproachPoint(transform.position).x - transform.position.x;
        return dx < 0f ? -1f : 1f;
    }

    // its own list, so a hit that kills an insect can't change it mid swing
    private List<Insect> SideHits(Insect target, float side)
    {
        Vector2 origin = transform.position;
        List<Insect> hits = new List<Insect>();
        foreach (Insect insect in GetInsectsInRange())
            if ((insect.GetApproachPoint(origin).x - origin.x) * side >= 0f) hits.Add(insect);
        if (target != null && target.IsAlive && !hits.Contains(target)) hits.Insert(0, target);
        return hits;
    }

    // one hit, and the health it actually took off the insect (after its defense; a shield it has takes none)
    private float Hit(Insect insect, float amount, DamageTag[] tags)
    {
        float before = insect.health;
        insect.Damage(amount, elementalType, this, false, tags);
        return Mathf.Max(0f, before - (insect != null ? insect.health : 0f));
    }

    // tops up his one saguaro defense, never past its cap (a share of his max health)
    private void GainSaguaroArmor(float raw)
    {
        if (raw <= 0f || !IsAlive) return;
        float cap = maxHealth * MaxShieldCapPercent;
        SaguaroShieldEffect shield = GetEffect<SaguaroShieldEffect>();
        if (shield != null) shield.TopUp(raw, cap);
        else ApplyEffect(new SaguaroShieldEffect(this, this, raw, cap));
    }

    // passive

    // every TauntInterval seconds while his health is above TauntMinHealth of his max, he taunts the insects in his
    // attack range for TauntDuration (Tommy: a taunt; how often and how long are Claude's, proposal). with none in
    // range he waits and taunts the first that comes
    private void TickTaunt()
    {
        if (_tauntTimer > 0f) _tauntTimer -= Time.deltaTime;
        if (_tauntTimer > 0f || health <= maxHealth * TauntMinHealth || !HasInsectsInRange()) return;
        _tauntTimer = TauntInterval;

        List<Insect> insects = Insect.allInsects;
        Vector3 center = transform.position;
        float rangeSqr = attackRange * attackRange;
        // from the end with a null check, so an apply hook that kills or spawns an insect can't break the loop
        for (int i = insects.Count - 1; i >= 0; i--)
        {
            if (i >= insects.Count) continue;
            Insect insect = insects[i];
            if (insect == null || !insect.IsAlive) continue;
            if ((insect.transform.position - center).sqrMagnitude <= rangeSqr)
                insect.ApplyEffect(new TauntEffect(insect, TauntDuration, 1, this, this) { tauntStrength = 2 });
        }
    }

    // a plant next to him is one on the 8 tiles around his (proposal; tiles are a unit apart)
    private const float NeighbourReach = 1.1f;

    // the passive (Tommy, 2026-12-03): an insect's melee hit on a plant next to a saguaro is his to take, any element, never
    // damage over time (Tommy, 2026-12-26: only the melee ones; it was every physical hit), after that plant's own defense
    // (Entity.Damage calls this with what the plant would have lost). he takes it as true damage, at max passive level as
    // physical damage his own defense reduces too. the plant's own shield isn't used, his is.
    // with two saguaros by the plant the first placed takes it, and saguaros don't take each other's (proposal)
    public static bool TryTakeFor(Plant plant, float damage, Entity source)
    {
        if (plant == null || plant is Saguaro || damage <= 0f || plant.occupiedTile == null) return false;
        Vector3 at = plant.transform.position;
        for (int i = 0; i < placed.Count; i++)
        {
            Saguaro saguaro = placed[i];
            if (saguaro == null || !saguaro.IsAlive || saguaro.occupiedTile == null) continue;
            Vector3 d = saguaro.transform.position - at;
            if (Mathf.Abs(d.x) > NeighbourReach || Mathf.Abs(d.y) > NeighbourReach) continue;
            saguaro.Damage(damage, ElementalType.Physical, source, false, saguaro.IsPath2Maxed ? MaxRedirectTags : RedirectTags);
            return true;
        }
        return false;
    }

    // an insect's own hit on him, ranged insects' too, cuts his attack cooldown and is hit back for a share of his defense as
    // poison damage (Tommy; the share is Claude's, proposal). damage over time doesn't count, nor the true damage he takes
    // for a neighbour; at max passive level, when that is physical, it does (any insect's hit is Claude's proposal,
    // 2026-12-26; it was any physical damage). Barbed Retort and Retaliatory Spikes (growth nodes) add Punctured
    private void HandleSelfDamaged(EntityEventData data)
    {
        if (data.target != this || !IsAlive || !IsInsectHit(data) || HasTag(data.tags, DamageTag.True)) return;
        attackCooldownTimer += CooldownCutOnHit;

        if (_retaliating || !(data.source is Insect attacker) || attacker == null || !attacker.IsAlive) return;
        _retaliating = true;
        try
        {
            attacker.Damage(RetaliationDamage, elementalType, this, false, RetaliationTags);
            if (attacker.IsAlive && SkillTreeManager.HasUnlock(this, RetaliatorySpikesUnlock))
                attacker.ApplyEffect(new PuncturedEffect(attacker, passiveDuration, 1, this));
            bool melee = data.tags != null && System.Array.Exists(data.tags, t => t == DamageTag.Melee);
            if (melee && attacker.IsAlive && SkillTreeManager.HasUnlock(this, BarbedRetortUnlock))
                attacker.ApplyEffect(new PuncturedEffect(attacker, passiveDuration, 1, this));
        }
        finally { _retaliating = false; }
    }

    // skill

    public override string GetPath3Name() => "Home Run";

    // his skill sound plays at the slam (HomeRunRoutine), not when the aim begins
    protected override bool PlaysSkillSoundOnCast => true;

    // home run (Tommy, 2026-12-11): he aims a half circle of his attack range, the skill's whole area, with an arrow down its
    // middle the way the insects are batted (SkillTargetingManager.BeginHalfCircleTargeting). it was a line until then.
    // the arrow reaches as far as any insect can be batted (Tommy): from the half circle's edge, the knockback's full length
    public override void ActivateSkill()
    {
        if (!SkillReady || HomeRunning) return;
        SkillTargetingManager.instance.BeginHalfCircleTargeting(transform.position, attackRange, OnHomeRunAimed,
            attackRange + KnockbackTiles * Tile.CellSize);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the best half circle: every direction (AutoCastAim's evenly
    // round and toward each insect) scored by the insects his slam would strike there (InHalfCircle, the skill's own),
    // and of two equal ones the one that bats them back up their path. 2 insects or an elite (SaguaroData.autoCastMinScore 2)
    private readonly List<Vector2> _autoDirections = new List<Vector2>();

    public override AutoCastPlan PlanAutoCast()
    {
        if (HomeRunning) return default;
        Vector2 from = transform.position;
        AutoCastAim.CandidateDirections(this, from, _autoDirections);
        float best = 0f, bestBack = float.NegativeInfinity;
        Vector2 bestDir = Vector2.right;
        foreach (Vector2 dir in _autoDirections)
        {
            float score = 0f, back = 0f;
            foreach (Insect insect in InHalfCircle(dir))
            {
                if (!AutoCastAim.Hittable(insect, this)) continue;
                score += AutoCastAim.Score(insect);
                // how much this way points back where it came from: away from the point it walks to next
                Vector2 ahead = (Vector2)insect.PointAheadOnPath(1f) - (Vector2)insect.transform.position;
                if (ahead.sqrMagnitude > 0.0001f) back -= Vector2.Dot(dir, ahead.normalized);
            }
            if (score <= 0f) continue;
            if (score > best + 0.001f || (Mathf.Abs(score - best) <= 0.001f && back > bestBack))
            {
                best = score;
                bestBack = back;
                bestDir = dir;
            }
        }
        if (best <= 0f) return default;
        Vector3 toward = transform.position + (Vector3)(bestDir * attackRange);
        return AutoCastPlan.At(toward, best, () => OnHomeRunAimed(toward));
    }

    private void OnHomeRunAimed(Vector3 position)
    {
        if (!IsAlive || !SkillReady || HomeRunning) return;
        Vector2 dir = position - transform.position;
        if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
        dir.Normalize();
        skillCooldownTimer = skillCooldown;
        _homeRun = StartCoroutine(HomeRunRoutine(dir));
    }

    // he slams the ground: the slam's damage and a knock up of KnockUpAirTime on every insect in the half circle. SwingDelay
    // later, near the top of it, he swings through the same insects for the swing's damage and bats each one like a
    // baseball (Tommy, 2026-12-04): knocked up again and away along the aimed direction, in an arc of BatAirTime, to a tile
    // picked as it's hit (HomeRunFlightEffect), landing hard (fall damage and its stun). he channels from the slam to
    // the swing, so he can't attack meanwhile. flying insects are hit but not batted away (proposal)
    private IEnumerator HomeRunRoutine(Vector2 dir)
    {
        DamageTag[] tags = IsPath3Maxed ? HomeRunAttackTags : HomeRunTags;
        List<Insect> struck = InHalfCircle(dir);
        float side = dir.x < 0f ? -1f : 1f;
        HitboxFlash.HalfCircle(transform.position, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg, attackRange, HitboxFlashColor);
        FaceAttackTarget(struck.Count > 0 && struck[0] != null ? struck[0].gameObject : null);

        // he channels from the slam to the swing (Tommy, 2026-12-04: no attacks while he's in his skill)
        ApplyEffect(new ChannelingEffect(this, SwingDelay + ChannelSpare, 1, this));

        if (data != null) SfxPlayer.Play(data.skillSound, transform.position);
        Lean(side, SlamLeanDegrees);
        foreach (Insect insect in struck)
        {
            if (insect == null || !insect.IsAlive) continue;
            insect.Damage(SlamDamage, elementalType, this, false, tags);
            // knocked up even when the slam killed it, its body flying before it fades (Tommy, 2026-12-11)
            if (insect != null && CanBeBatted(insect))
                insect.ApplyEffect(new KnockUpEffect(insect, 30f, 1, this, KnockUpForce));
        }

        yield return WaitUnfrozen(SwingDelay);

        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
        Lean(side, BatLeanDegrees);
        Dictionary<(Transform[], int), InsectLanding.WalkBack> walks = new Dictionary<(Transform[], int), InsectLanding.WalkBack>();
        foreach (Insect insect in struck)
        {
            if (insect == null || !insect.IsAlive) continue;
            Vector3 from = insect.transform.position;
            insect.Damage(BatDamage, elementalType, this, false, tags);
            // batted away even when the swing killed it: the body flies to its tile, then fades (Tommy, 2026-12-11)
            if (insect == null || !CanBeBatted(insect)) continue;
            insect.ApplyEffect(new KnockUpEffect(insect, 30f, 1, this, BatLaunch(insect)));
            BatAway(insect, from, dir, walks);
        }
        RemoveEffect<ChannelingEffect>();
        _homeRun = null;
    }

    // the channel lasts the wait and a moment more, ended by hand once the swing is done
    private const float ChannelSpare = 0.2f;

    // the launch speed that lands the insect BatAirTime seconds from now, from its height now: like a batted ball it
    // goes up again first. a knock up only adds to an insect still rising, so its rise is taken off (tenacity still
    // shortens the flight, KnockUpEffect)
    private float BatLaunch(Insect insect)
    {
        float t = Mathf.Max(0.3f, BatAirTime);
        float height = insect.visual != null ? Mathf.Max(0f, insect.visual.localPosition.y - 0.4f) : 0f;
        float launch = (Insect.gravity * t * t * 0.5f - height) / t;
        if (!insect.isOnGround && insect.verticalVelocity < 0f) launch += insect.verticalVelocity;
        return Mathf.Max(0.5f, launch);
    }

    // the insects in the half circle he aimed, nearest first: within his attack range and seen, as his swing (the high
    // ground rule of his melee holds), on the dir side of him (its edge counts, as the swing's straight up or down does).
    // burrowed insects can't be hit
    private List<Insect> InHalfCircle(Vector2 dir)
    {
        Vector2 origin = transform.position;
        List<Insect> found = new List<Insect>();
        foreach (Insect insect in GetInsectsInRange())
        {
            if (insect.isBurrowed) continue;
            if (Vector2.Dot((Vector2)insect.GetApproachPoint(origin) - origin, dir) < 0f) continue;
            found.Add(insect);
        }
        found.Sort((a, b) => ((Vector2)a.transform.position - origin).sqrMagnitude
            .CompareTo(((Vector2)b.transform.position - origin).sqrMagnitude));
        return found;
    }

    // walking insects can be batted; flying, carried or fully tenacious ones can't
    private static bool CanBeBatted(Insect insect) =>
        !insect.isFlying && insect.carriedBy == null && insect.tenacity < 1f;

    // the landing rule (Tommy, 2026-12-04: the furthest valid tile; knocked up, it goes over obstacles): the insect
    // picks its tile first, then flies there in a straight line over anything in the way. the knockback is shortened by
    // its tenacity. a valid tile is on the map, isn't water, an obstacle or a plant's, and has a way on foot to a
    // waypoint of the insect's path, any of them (InsectLanding.WalkBack.ToNearest); the farthest such tile along the line,
    // else none and it stays put. once down it walks to the nearest waypoint on foot, around whatever it flew over, even
    // one further along than where it was heading (Tommy, 2026-12-11: that's the player's mistake), and goes on along its
    // path from there. walks holds the searches, shared by the insects hit together
    private void BatAway(Insect insect, Vector3 from, Vector2 dir, Dictionary<(Transform[], int), InsectLanding.WalkBack> walks)
    {
        // the nearest waypoint of its whole path, even one further along (Tommy, 2026-12-11)
        InsectLanding.WalkBack walk = InsectLanding.WalkBack.ToNearest(insect, walks);
        if (walk == null) return;
        Transform[] path = insect.Waypoints;

        float distance = KnockbackTiles * Tile.CellSize * Mathf.Clamp01(1f - insect.tenacity);
        Tile start = Tile.At(from);
        for (float d = distance; d >= MinKnockback; d -= KnockbackStep)
        {
            Tile tile = Tile.At(from + (Vector3)(dir * d));
            if (tile == null || tile == start || !walk.next.ContainsKey(tile) || !InsectLanding.CanLandOn(tile)) continue;
            Vector3 landing = tile.transform.position;
            landing.z = from.z;
            List<Vector3> route = walk.RouteFrom(tile, path, from.z, out int waypoint);
            insect.ApplyEffect(new HomeRunFlightEffect(insect, this, from, landing, Mathf.Max(MinFlightTime, AirTimeLeft(insect)), route, waypoint));
            return;
        }
    }

    private const float MinKnockback = 0.5f;
    private const float KnockbackStep = 0.25f;
    private const float MinFlightTime = 0.25f;

    // seconds until the insect's knock up lands it: from its height over the ground and its rising speed
    private static float AirTimeLeft(Insect insect)
    {
        if (insect.visual == null || insect.isOnGround) return 0f;
        float height = Mathf.Max(0f, insect.visual.localPosition.y - 0.4f);
        float up = -insect.verticalVelocity;
        float g = Insect.gravity;
        return (up + Mathf.Sqrt(Mathf.Max(0f, up * up + 2f * g * height))) / g;
    }

    // the swing and home run show as a lean toward the side he hits, pivoting on his feet (he has no attack animation
    // yet, proposal)
    private const float SwingLeanDegrees = 14f;
    private const float SlamLeanDegrees = 18f;
    private const float BatLeanDegrees = 24f;
    private const float LeanTime = 0.28f;
    private Transform _leanVisual;
    private Vector3 _leanRestPosition;
    private Quaternion _leanRestRotation;
    private float _leanTimer, _leanSide, _leanDegrees;

    private void Lean(float side, float degrees)
    {
        if (_leanVisual == null)
        {
            SpriteRenderer sr = GetMainRenderer();
            if (sr == null) return;
            _leanVisual = sr.transform;
            _leanRestPosition = _leanVisual.localPosition;
            _leanRestRotation = _leanVisual.localRotation;
        }
        _leanSide = side;
        _leanDegrees = degrees;
        _leanTimer = LeanTime;
    }

    private void TickLean()
    {
        if (_leanVisual == null || _leanTimer <= 0f) return;
        _leanTimer = Mathf.Max(0f, _leanTimer - Time.deltaTime);
        float angle = Mathf.Sin((1f - _leanTimer / LeanTime) * Mathf.PI) * _leanDegrees * -_leanSide;
        // his feet are the bottom of the sprite, half its height under the visual's middle, at the visual's scale
        Vector3 feet = new Vector3(0f, -0.5f * _leanVisual.localScale.y, 0f);
        Quaternion turn = Quaternion.Euler(0f, 0f, angle);
        _leanVisual.localRotation = _leanRestRotation * turn;
        _leanVisual.localPosition = _leanRestPosition + (feet - turn * feet);
    }

    // stats and upgrades (his heat immunity is his data's heatImmune, Plant.LoadData)

    // his attack range never changes (Tommy: fixed range)
    public override void OnPath1Upgrade(int level)
    {
        baseDefense = data.baseDefense + Mathf.RoundToInt((SagData?.path1DefensePerLevel ?? 8f) * level);
        baseAttackRange = data.baseAttackRange;
    }

    public override void OnPath2Upgrade(int level)
    {
        float hppl = SagData?.path2HealthPerLevel ?? 70f;
        baseMaxHealth = (data?.baseMaxHealth ?? 250f) + hppl * level;
        health += hppl;
        UpdateHealthBar();
    }

    // texts

    public override string GetName() => TitleName("green");

    public override string GetDescription() =>
        "A big honcho with a club. He takes the hits meant for his neighbours and bats insects out of the garden.";

    public override string GetAttackDescription() =>
        $"Swings his club at every insect on his target's side within his attack range, dealing <color=purple><b>{SwingDamage:F0}</b></color> {PlantData.DamageLabel(elementalType)} and <color=#FFD700><b>Stunning</b></color> them for <color=green><b>{SwingStun:0.##}s</b></color>.";

    public override string GetPassiveDescription() => PassiveText(false);

    // detailed: the hit back as its share of his defense instead of the number
    private string PassiveText(bool details) =>
        $"Every <color=green><b>{TauntInterval:0.##}s</b></color>, while above <color=green><b>{TauntMinHealth * 100f:F0}%</b></color> health, he <color=green><b>Taunts</b></color> insects within his attack range for <color=green><b>{TauntDuration:0.##}s</b></color>.\n\n" +
        $"Damage from insects' melee attacks on plants next to him is given to him: the plant's <color=#00CED1><b>Defense</b></color> reduces it first, then he takes what's left as {(IsPath2Maxed ? PlantData.DamageLabel(ElementalType.Physical) : PlantData.TrueDamageLabel)}.\n\n" +
        $"An insect's hit on him cuts <color=green><b>{CooldownCutOnHit:0.##}s</b></color> off his attack cooldown and is hit back for " +
        (details ? $"<color=purple><b>[{RetaliationDefensePercent * 100f:F0}% Defense]</b></color>" : $"<color=purple><b>{RetaliationDamage:F0}</b></color>") +
        $" {PlantData.DamageLabel(elementalType)}.\n\n" +
        PlantData.RetainAggroLine();

    public override string GetSkillDesription() =>
        $"Targets a direction: the half of his attack range that way. He slams the ground, dealing <color=purple><b>{SlamDamage:F0}</b></color> {PlantData.DamageLabel(elementalType)} and <color=#4FC3F7><b>Knocking Up</b></color> the insects in it for <color=green><b>{KnockUpAirTime:0.##}s</b></color>, " +
        $"then, <color=green><b>{SwingDelay:0.##}s</b></color> later, smashes them while airborne for <color=purple><b>{BatDamage:F0}</b></color> {PlantData.DamageLabel(elementalType)}, knocking them up again and <color=green><b>{KnockbackTiles:0.##}</b></color> tiles away in the aimed direction, like a batted ball. " +
        "Flying insects are hit but not knocked away. He can't attack until the swing is done.";

    private string DetailedSkill() =>
        $"Targets a direction: the half of his attack range that way. He slams the ground, dealing <color=purple><b>[{SlamAdPercent * 100f:F0}% Attack Damage + {SlamDefensePercent * 100f:F0}% Defense]</b></color> {PlantData.DamageLabel(elementalType)} and <color=#4FC3F7><b>Knocking Up</b></color> the insects in it for <color=green><b>{KnockUpAirTime:0.##}s</b></color>, " +
        $"then, <color=green><b>{SwingDelay:0.##}s</b></color> later, smashes them while airborne for <color=purple><b>[{BatAdPercent * 100f:F0}% Attack Damage + {BatDefensePercent * 100f:F0}% Defense]</b></color> {PlantData.DamageLabel(elementalType)}, knocking them up again and <color=green><b>{KnockbackTiles:0.##}</b></color> tiles away in the aimed direction, like a batted ball. " +
        "Flying insects are hit but not knocked away. He can't attack until the swing is done.";

    public override string GetPath1Description(bool details = false)
    {
        float defensepl   = SagData?.path1DefensePerLevel        ?? 8f;
        float scalingpl = SagData?.path1DefenseScalingPerLevel ?? 0.05f;
        string desc = details
            ? $"Swings his club at every insect on his target's side within his attack range, dealing <color=purple><b>[100% Attack Damage + {DefenseScalingPercent * 100f:F0}% Defense]</b></color> {PlantData.DamageLabel(elementalType)} and <color=#FFD700><b>Stunning</b></color> them for <color=green><b>{SwingStun:0.##}s</b></color>."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=#00CED1><b>Base Defense</b></color> by <color=#00CED1><b>{defensepl:F0}</b></color> per level. [<color=#00CED1><b>+{defensepl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=#00CED1><b>Defense</b></color> scaling by <color=green><b>{scalingpl * 100f:F0}%</b></color> per level. [<color=green><b>+{scalingpl * effectivePath1Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Attacks deal an extra <color=purple><b>{MaxDefenseHitPercent * 100f:F0}%</b></color> of his <color=#00CED1><b>Defense</b></color> as {PlantData.DamageLabel(elementalType)} on hit, and <color=green><b>{MaxShieldPercent * 100f:F0}%</b></color> of the damage his attacks deal becomes a <color=#00CED1><b>Shield</b></color> on himself, up to <color=green><b>{MaxShieldCapPercent * 100f:F0}%</b></color> of his <color=green><b>Max Health</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float hppl = SagData?.path2HealthPerLevel ?? 70f;
        float retpl = SagData?.path2RetaliationPerLevel ?? 0.04f;
        return $"Passive:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Max Health</b></color> by <color=green><b>{hppl:F0}</b></color> per level. [<color=green><b>+{hppl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase the hit back's <color=#00CED1><b>Defense</b></color> scaling by <color=green><b>{retpl * 100f:F0}%</b></color> per level. [<color=green><b>+{retpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"The damage he takes for his neighbours becomes {PlantData.DamageLabel(ElementalType.Physical)}, reduced by his own <color=#00CED1><b>Defense</b></color> too.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float dmgpl = SagData?.path3DamagePerLevel ?? 0.1f;
        float kbpl = SagData?.path3KnockbackPerLevel ?? 0.25f;
        string skill = details ? DetailedSkill() : GetSkillDesription();
        return $"Skill:\n\n{skill}\n\n{UpgradesBreak}" +
               $"Increase both hits' damage by <color=green><b>{dmgpl * 100f:F0}%</b></color> <color=green><b>Attack Damage</b></color> per level. [<color=green><b>+{dmgpl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the knockback by <color=green><b>{kbpl:0.##}</b></color> tiles per level. [<color=green><b>+{kbpl * effectivePath3Level:0.##}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, "The slam and the swing both count as <color=green><b>Attacks</b></color>, triggering on hit effects.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
