using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the saguaro, a big honcho with a club. his kit is Tommy's (2026-12-03, his saguaro rework prompt): the club swing,
// a passive that takes his neighbours' physical damage and hits back, and home run. numbers Tommy didn't set are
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

    // club swing: attack damage plus a share of his armor, the share growing per attack level
    private float ArmorScalingPercent => (SagData?.baseArmorScalingPercent ?? 0.35f) + (SagData?.path1ArmorScalingPerLevel ?? 0.05f) * effectivePath1Level;
    private float SwingDamage => attackDamage + armor * ArmorScalingPercent;
    private float SwingStun => SagData?.swingStunDuration ?? 0.1f;
    // max attack level
    private float MaxArmorHitPercent => SagData?.path1MaxArmorHitPercent ?? 0.15f;
    private float MaxShieldPercent => SagData?.path1MaxShieldPercent ?? 0.1f;
    private float MaxShieldCapPercent => SagData?.path1MaxShieldCapPercent ?? 0.35f;

    // passive
    private float TauntInterval => SagData?.tauntInterval ?? 4f;
    private float TauntDuration => SagData?.tauntDuration ?? 2f;
    private float TauntMinHealth => SagData?.tauntMinHealth ?? 0.25f;
    private float CooldownCutOnHit => SagData?.cooldownCutOnHit ?? 0.1f;
    private float RetaliationArmorPercent => (SagData?.baseRetaliationArmorPercent ?? 0.2f) + (SagData?.path2RetaliationPerLevel ?? 0.04f) * effectivePath2Level;
    private float RetaliationDamage => armor * RetaliationArmorPercent;
    private float _tauntTimer;

    // home run: both hits' share of attack damage grows per skill level, and so does the knockback
    private float HomeRunBonus => (SagData?.path3DamagePerLevel ?? 0.1f) * effectivePath3Level;
    private float SlamAdPercent => (SagData?.slamDamagePercent ?? 1f) + HomeRunBonus;
    private float SlamArmorPercent => SagData?.slamArmorPercent ?? 0.5f;
    private float BatAdPercent => (SagData?.swingDamagePercent ?? 1.5f) + HomeRunBonus;
    private float BatArmorPercent => SagData?.swingArmorPercent ?? 0.75f;
    private float SlamDamage => attackDamage * SlamAdPercent + armor * SlamArmorPercent;
    private float BatDamage => attackDamage * BatAdPercent + armor * BatArmorPercent;
    private float KnockbackTiles => (SagData?.knockbackTiles ?? 12f) + (SagData?.path3KnockbackPerLevel ?? 0.25f) * effectivePath3Level;
    private float LineWidth => SagData?.lineWidth ?? 0.9f;
    // the launch speed that keeps an insect up KnockUpAirTime seconds (up and down again under Insect.gravity)
    private float KnockUpAirTime => SagData?.knockUpAirTime ?? 1.5f;
    private float KnockUpForce => Insect.gravity * KnockUpAirTime * 0.5f;
    private float SwingDelay => SagData?.swingDelay ?? 0.8f;
    private float BatAirTime => SagData?.batAirTime ?? 1.2f;
    private Coroutine _homeRun;
    private bool HomeRunning => _homeRun != null;

    // shared by every hit, nothing writes into them
    private static readonly DamageTag[] SwingTags = { DamageTag.AoE, DamageTag.Attack, DamageTag.Melee, DamageTag.Counter };
    private static readonly DamageTag[] ArmorHitTags = { DamageTag.OnHit };
    private static readonly DamageTag[] RetaliationTags = { DamageTag.PassiveDamage, DamageTag.Counter };
    private static readonly DamageTag[] RedirectTags = { DamageTag.Redirected };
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
    // above or below him counts as either side), each for attack damage plus a share of his armor, stunning it. at max
    // attack level each hit also deals a share of his armor as physical damage, and a share of all he dealt becomes
    // saguaro armor on himself
    private void ClubSwing(Insect target)
    {
        Attack();
        FaceAttackTarget(target.gameObject);
        float side = SideOf(target);
        Lean(side, SwingLeanDegrees);

        float dealt = 0f;
        foreach (Insect insect in SideHits(target, side))
        {
            if (insect == null || !insect.IsAlive) continue;
            dealt += Hit(insect, SwingDamage, SwingTags);
            if (insect.IsAlive) insect.ApplyEffect(new StunEffect(insect, SwingStun, 1, this));
            if (IsPath1Maxed && insect.IsAlive) dealt += Hit(insect, armor * MaxArmorHitPercent, ArmorHitTags);
        }
        if (IsPath1Maxed) GainSaguaroArmor(dealt * MaxShieldPercent);
    }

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

    // one hit, and the health it actually took off the insect (after its armor; a shield it has takes none)
    private float Hit(Insect insect, float amount, DamageTag[] tags)
    {
        float before = insect.health;
        insect.Damage(amount, damageType, elementalType, this, false, tags);
        return Mathf.Max(0f, before - (insect != null ? insect.health : 0f));
    }

    // tops up his one saguaro armor, never past its cap (a share of his max health)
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

    // the passive (Tommy, 2026-12-03): an insect's physical damage on a plant next to a saguaro is his to take, after
    // that plant's own armor (Entity.Damage calls this with what the plant would have lost). he takes it as true damage,
    // at max passive level as physical damage his own armor reduces too. the plant's own shield isn't used, his is.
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
            DamageType type = saguaro.IsPath2Maxed ? DamageType.Physical : DamageType.True;
            saguaro.Damage(damage, type, ElementalType.Neutral, source, false, RedirectTags);
            return true;
        }
        return false;
    }

    // taking physical damage cuts his attack cooldown and hits back at whoever dealt it, ranged insects too, for a share
    // of his armor as poison damage (Tommy; the share is Claude's, proposal). the true damage he takes for a neighbour
    // doesn't count; at max passive level, when it's physical, it does. Barbed Retort and Retaliatory Spikes (growth
    // nodes) add Punctured
    private void HandleSelfDamaged(EntityEventData data)
    {
        if (data.target != this || !IsAlive || data.damageType != DamageType.Physical) return;
        attackCooldownTimer += CooldownCutOnHit;

        if (_retaliating || !(data.source is Insect attacker) || attacker == null || !attacker.IsAlive) return;
        _retaliating = true;
        try
        {
            attacker.Damage(RetaliationDamage, damageType, elementalType, this, false, RetaliationTags);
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

    // home run (Tommy): he aims a line within his attack range. an obstacle in the way cuts it short, as melee hits are
    public override void ActivateSkill()
    {
        if (!SkillReady || HomeRunning) return;
        SkillTargetingManager.instance.BeginTargeting(attackRange, OnHomeRunAimed, transform.position, attackRange, asLine: true,
            lineWidth: LineWidth, fixedLineLength: attackRange, lineStopsAtObstaclesFor: this);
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

    // he slams the ground: the slam's damage and a knock up of KnockUpAirTime on every insect in the line. SwingDelay
    // later, near the top of it, he swings through the same insects for the swing's damage and bats each one like a
    // baseball (Tommy, 2026-12-04): knocked up again and away along the line, in an arc of BatAirTime, to a tile
    // picked as it's hit (HomeRunFlightEffect), landing hard (fall damage and its stun). he channels from the slam to
    // the swing, so he can't attack meanwhile. flying insects are hit but not batted away (proposal)
    private IEnumerator HomeRunRoutine(Vector2 dir)
    {
        DamageTag[] tags = IsPath3Maxed ? HomeRunAttackTags : HomeRunTags;
        List<Insect> struck = InLine(dir, LineLength(dir));
        float side = dir.x < 0f ? -1f : 1f;
        FaceAttackTarget(struck.Count > 0 && struck[0] != null ? struck[0].gameObject : null);

        // he channels from the slam to the swing (Tommy, 2026-12-04: no attacks while he's in his skill)
        ApplyEffect(new ChannelingEffect(this, SwingDelay + ChannelSpare, 1, this));

        if (data != null) SfxPlayer.Play(data.skillSound, transform.position);
        Lean(side, SlamLeanDegrees);
        foreach (Insect insect in struck)
        {
            if (insect == null || !insect.IsAlive) continue;
            insect.Damage(SlamDamage, damageType, elementalType, this, false, tags);
            if (insect != null && insect.IsAlive && CanBeBatted(insect))
                insect.ApplyEffect(new KnockUpEffect(insect, 30f, 1, this, KnockUpForce));
        }

        yield return new WaitForSeconds(SwingDelay);

        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
        Lean(side, BatLeanDegrees);
        Dictionary<(Transform[], int), WalkBack> walks = new Dictionary<(Transform[], int), WalkBack>();
        foreach (Insect insect in struck)
        {
            if (insect == null || !insect.IsAlive) continue;
            Vector3 from = insect.transform.position;
            insect.Damage(BatDamage, damageType, elementalType, this, false, tags);
            if (insect == null || !insect.IsAlive || !CanBeBatted(insect)) continue;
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

    // how far the line reaches: his attack range, or up to the first obstacle in the way
    private float LineLength(Vector2 dir)
    {
        Vector2 origin = transform.position;
        Vector2 end = origin + dir * attackRange;
        return LineOfSight.Blocked(origin, end, OnHighground, out Vector2 at) ? Vector2.Distance(origin, at) : attackRange;
    }

    // the insects in the line, nearest first: ahead of him along dir, no further than length, and within half its width
    // of the middle (their own size counted). burrowed insects can't be hit, and the high ground rule of his melee holds
    private List<Insect> InLine(Vector2 dir, float length)
    {
        Vector2 origin = transform.position;
        float halfWidth = LineWidth * 0.5f;
        List<Insect> found = new List<Insect>();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.isBurrowed || MeleeOutOfReach(insect)) continue;
            Vector2 offset = (Vector2)insect.transform.position - origin;
            float along = Vector2.Dot(offset, dir);
            float across = Mathf.Abs(offset.x * dir.y - offset.y * dir.x);
            if (along < -InsectBody || along > length + InsectBody || across > halfWidth + InsectBody) continue;
            found.Add(insect);
        }
        found.Sort((a, b) => Vector2.Dot((Vector2)a.transform.position - origin, dir)
            .CompareTo(Vector2.Dot((Vector2)b.transform.position - origin, dir)));
        return found;
    }

    // how much of an insect's own size counts toward being in the line (proposal)
    private const float InsectBody = 0.2f;

    // walking insects can be batted; flying, carried or fully tenacious ones can't
    private static bool CanBeBatted(Insect insect) =>
        !insect.isFlying && insect.carriedBy == null && insect.tenacity < 1f;

    // the landing rule (Tommy, 2026-12-04: the furthest valid tile; knocked up, it goes over obstacles): the insect
    // picks its tile first, then flies there in a straight line over anything in the way. the knockback is shortened by
    // its tenacity. a valid tile is on the map, isn't water, an obstacle or a plant's, and has a way on foot to a
    // waypoint of the insect's path no further along than the one it was heading for (WalkBack); the farthest such tile
    // along the line, else none and it stays put. once down it walks to the nearest of those waypoints, around whatever
    // it flew over, and goes on along its path from there (Tommy, 2026-12-04). walks holds one search per path and
    // waypoint, shared by the insects hit together
    private void BatAway(Insect insect, Vector3 from, Vector2 dir, Dictionary<(Transform[], int), WalkBack> walks)
    {
        Transform[] path = insect.Waypoints;
        if (path == null || path.Length == 0) return;
        int heading = Mathf.Clamp(insect.currentWaypointIndex, 0, path.Length - 1);
        if (!walks.TryGetValue((path, heading), out WalkBack walk)) walks[(path, heading)] = walk = WalkBack.To(path, heading);

        float distance = KnockbackTiles * Tile.CellSize * Mathf.Clamp01(1f - insect.tenacity);
        Tile start = Tile.At(from);
        for (float d = distance; d >= MinKnockback; d -= KnockbackStep)
        {
            Tile tile = Tile.At(from + (Vector3)(dir * d));
            if (tile == null || tile == start || !walk.next.ContainsKey(tile) || !CanLandOn(tile)) continue;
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

    private static bool CanLandOn(Tile tile)
    {
        if (tile.isOccupied) return false;
        Vector3 to = tile.transform.position;
        Bounds map = CameraFit.MapBounds;
        if (map.size.sqrMagnitude > 0f && !map.Contains(new Vector3(to.x, to.y, map.center.z))) return false;
        return Physics2D.OverlapCircle(to, 0.3f, LandingBlockers) == null;
    }

    // ground an insect can walk on: not an obstacle and not water (it would drown)
    private static bool Walkable(Tile tile) =>
        tile != null && tile.tileType != TileType.Obstacle && tile.tileType != TileType.Water && tile.tileType != TileType.WaterPotted;

    private static Tile TileAt(Vector3 point) => Tile.allTiles.TryGetValue(Tile.TileKey(point), out Tile tile) ? tile : null;

    // a straight walk from a to b would hit an obstacle or a cliff edge (an insect's body counted)
    private static bool WalkBlocked(Vector3 a, Vector3 b)
    {
        Vector2 step = b - a;
        float length = step.magnitude;
        return length > 0.0001f && Physics2D.CircleCast(a, 0.15f, step / length, length, LandingBlockers).collider != null;
    }

    private static readonly Vector2Int[] WalkSteps =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    // the ways back onto a path: a search out over the grid from the tiles of every waypoint up to the one the insect
    // was heading for, in tile steps (diagonals only past two open sides, no step through an obstacle or over a cliff
    // edge). every tile reached knows the next tile toward its nearest such waypoint on foot, and which waypoint that is
    public class WalkBack
    {
        public readonly Dictionary<Tile, Tile> next = new Dictionary<Tile, Tile>();
        private readonly Dictionary<Tile, int> _waypoint = new Dictionary<Tile, int>();

        public static WalkBack To(Transform[] path, int heading)
        {
            WalkBack walk = new WalkBack();
            Queue<Tile> open = new Queue<Tile>();
            // the later waypoints first, so a tie goes to the one that sends it back the least
            for (int i = heading; i >= 0; i--)
            {
                if (path[i] == null) continue;
                Tile tile = Tile.At(path[i].position);
                if (!Walkable(tile) || walk.next.ContainsKey(tile)) continue;
                walk.next[tile] = null;
                walk._waypoint[tile] = i;
                open.Enqueue(tile);
            }
            while (open.Count > 0)
            {
                Tile tile = open.Dequeue();
                Vector3 at = tile.transform.position;
                foreach (Vector2Int step in WalkSteps)
                {
                    Tile near = TileAt(at + new Vector3(step.x, step.y, 0f) * Tile.CellSize);
                    if (near == null || walk.next.ContainsKey(near) || !Walkable(near)) continue;
                    if (step.x != 0 && step.y != 0
                        && (!Walkable(TileAt(at + new Vector3(step.x, 0f, 0f) * Tile.CellSize))
                            || !Walkable(TileAt(at + new Vector3(0f, step.y, 0f) * Tile.CellSize)))) continue;
                    if (WalkBlocked(near.transform.position, at)) continue;
                    walk.next[near] = tile;
                    walk._waypoint[near] = walk._waypoint[tile];
                    open.Enqueue(near);
                }
            }
            return walk;
        }

        // the walk from a landing tile to its nearest waypoint: the search's tiles, then the waypoint, with every corner
        // it can see past cut (each leg a straight walk that hits nothing)
        public List<Vector3> RouteFrom(Tile landing, Transform[] path, float z, out int waypoint)
        {
            waypoint = _waypoint[landing];
            List<Vector3> steps = new List<Vector3>();
            for (Tile tile = next[landing]; tile != null; tile = next[tile])
                steps.Add(new Vector3(tile.transform.position.x, tile.transform.position.y, z));
            Vector3 end = path[waypoint].position;
            steps.Add(new Vector3(end.x, end.y, z));

            List<Vector3> route = new List<Vector3>();
            Vector3 at = landing.transform.position;
            int i = 0;
            while (i < steps.Count)
            {
                int far = i;
                for (int j = steps.Count - 1; j > i; j--)
                    if (!WalkBlocked(at, steps[j])) { far = j; break; }
                route.Add(steps[far]);
                at = steps[far];
                i = far + 1;
            }
            return route;
        }
    }

    private static int _landingBlockers = -1;
    private static int LandingBlockers => _landingBlockers != -1 ? _landingBlockers : (_landingBlockers = LayerMask.GetMask("Obstacle"));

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

    // stats and upgrades

    public override void UpdateStats()
    {
        base.UpdateStats();
        temperatureMax = comfortMax;
    }

    // his attack range never changes (Tommy: fixed range)
    public override void OnPath1Upgrade(int level)
    {
        baseArmor = data.baseArmor + Mathf.RoundToInt((SagData?.path1ArmorPerLevel ?? 8f) * level);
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
        $"Swings his club at every insect on his target's side within his attack range, dealing <color=purple><b>{SwingDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} and <color=#FFD700><b>Stunning</b></color> them for <color=green><b>{SwingStun:0.##}s</b></color>.";

    public override string GetPassiveDescription() => PassiveText(false);

    // detailed: the hit back as its share of his armor instead of the number
    private string PassiveText(bool details) =>
        $"Every <color=green><b>{TauntInterval:0.##}s</b></color>, while above <color=green><b>{TauntMinHealth * 100f:F0}%</b></color> health, he <color=green><b>Taunts</b></color> insects within his attack range for <color=green><b>{TauntDuration:0.##}s</b></color>.\n\n" +
        $"{PlantData.DamageTypeLabel(DamageType.Physical)} dealt to plants next to him is given to him: the plant's <color=#00CED1><b>Armor</b></color> reduces it first, then he takes what's left as {PlantData.DamageTypeLabel(IsPath2Maxed ? DamageType.Physical : DamageType.True)}.\n\n" +
        $"Taking {PlantData.DamageTypeLabel(DamageType.Physical)} cuts <color=green><b>{CooldownCutOnHit:0.##}s</b></color> off his attack cooldown and hits the attacker back for " +
        (details ? $"<color=purple><b>[{RetaliationArmorPercent * 100f:F0}% Armor]</b></color>" : $"<color=purple><b>{RetaliationDamage:F0}</b></color>") +
        $" <color=purple>Poison</color> {PlantData.DamageTypeLabel(damageType)}.\n\n" +
        PlantData.RetainAggroLine();

    public override string GetSkillDesription() =>
        $"Targets a line within his attack range. He slams the ground, dealing <color=purple><b>{SlamDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} and <color=#4FC3F7><b>Knocking Up</b></color> the insects in it for <color=green><b>{KnockUpAirTime:0.##}s</b></color>, " +
        $"then, <color=green><b>{SwingDelay:0.##}s</b></color> later, smashes them while airborne for <color=purple><b>{BatDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}, knocking them up again and <color=green><b>{KnockbackTiles:0.##}</b></color> tiles away in the direction of the swing, like a batted ball. " +
        "Flying insects are hit but not knocked away. He can't attack until the swing is done.";

    private string DetailedSkill() =>
        $"Targets a line within his attack range. He slams the ground, dealing <color=purple><b>[{SlamAdPercent * 100f:F0}% Attack Damage + {SlamArmorPercent * 100f:F0}% Armor]</b></color> {PlantData.DamageTypeLabel(damageType)} and <color=#4FC3F7><b>Knocking Up</b></color> the insects in it for <color=green><b>{KnockUpAirTime:0.##}s</b></color>, " +
        $"then, <color=green><b>{SwingDelay:0.##}s</b></color> later, smashes them while airborne for <color=purple><b>[{BatAdPercent * 100f:F0}% Attack Damage + {BatArmorPercent * 100f:F0}% Armor]</b></color> {PlantData.DamageTypeLabel(damageType)}, knocking them up again and <color=green><b>{KnockbackTiles:0.##}</b></color> tiles away in the direction of the swing, like a batted ball. " +
        "Flying insects are hit but not knocked away. He can't attack until the swing is done.";

    public override string GetPath1Description(bool details = false)
    {
        float armorpl   = SagData?.path1ArmorPerLevel        ?? 8f;
        float scalingpl = SagData?.path1ArmorScalingPerLevel ?? 0.05f;
        string desc = details
            ? $"Swings his club at every insect on his target's side within his attack range, dealing <color=purple><b>[100% Attack Damage + {ArmorScalingPercent * 100f:F0}% Armor]</b></color> {PlantData.DamageTypeLabel(damageType)} and <color=#FFD700><b>Stunning</b></color> them for <color=green><b>{SwingStun:0.##}s</b></color>."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=#00CED1><b>Base Armor</b></color> by <color=#00CED1><b>{armorpl:F0}</b></color> per level. [<color=#00CED1><b>+{armorpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=#00CED1><b>Armor</b></color> scaling by <color=green><b>{scalingpl * 100f:F0}%</b></color> per level. [<color=green><b>+{scalingpl * effectivePath1Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"Attacks deal an extra <color=#00CED1><b>{MaxArmorHitPercent * 100f:F0}%</b></color> of his <color=#00CED1><b>Armor</b></color> as {PlantData.DamageTypeLabel(DamageType.Physical)} on hit, and <color=green><b>{MaxShieldPercent * 100f:F0}%</b></color> of the damage his attacks deal becomes a <color=#00CED1><b>Shield</b></color> on himself, up to <color=green><b>{MaxShieldCapPercent * 100f:F0}%</b></color> of his <color=green><b>Max Health</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float hppl = SagData?.path2HealthPerLevel ?? 70f;
        float retpl = SagData?.path2RetaliationPerLevel ?? 0.04f;
        return $"Passive:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Max Health</b></color> by <color=green><b>{hppl:F0}</b></color> per level. [<color=green><b>+{hppl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase the hit back's <color=#00CED1><b>Armor</b></color> scaling by <color=green><b>{retpl * 100f:F0}%</b></color> per level. [<color=green><b>+{retpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, $"The damage he takes for his neighbours becomes {PlantData.DamageTypeLabel(DamageType.Physical)}, reduced by his own <color=#00CED1><b>Armor</b></color> too.")}\n\n" +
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
