using UnityEngine;
using System.Collections.Generic;
using System.Collections;

// the Leaf Assassin (Tommy, 2026-12-29, GD - Leaf Assassin Prompt; the Leaf Ranger until then, whose arrows and texts are in the
// history): he shares a tile with another plant, slips onto the path to fight, and strikes insects from behind. where he is:
//   Home     on his tile. his collider is off, so a click there is the other plant's or the tile's, and nothing can target him
//   Moving   on his way to the tile the player moved him to. nothing can target or hurt him
//   Out      off his tile: on his way to an insect, fighting it, or going home. what has noticed him can target him
//   Cutting  in Thousand Cuts, there for each strike and gone between two. nothing can target or hurt him
public class LeafAssassin : Aura
{
    private LeafAssassinData LeafStats => data as LeafAssassinData;

    // skill tree node unlock ids. 5a, 5b, 10a and 10b were the Leaf Ranger's Focused Strikes, Verdant Focus, Leaping Arrows and
    // Ricochet; their node ids stay, so a save's points stay in their slots
    public const string SlipAwayUnlock        = "leafassassin_slip_away";
    public const string ExecutionerUnlock     = "leafassassin_executioner";
    public const string ShadowClonesUnlock    = "leafassassin_shadow_clones";
    public const string DeathMarkUnlock       = "leafassassin_death_mark";
    public const string InstantSkillUnlock    = "leafassassin_instant_skill";

    // ---------- his numbers ----------
    // his Move belongs to his Skill path, and each level of it makes him wait less (Tommy, 2026-12-29)
    private float RelocateCooldown => Mathf.Max(0f, (LeafStats?.relocateCooldown ?? 30f) - MoveCooldownPerLevel * effectivePath3Level);
    private float MoveCooldownPerLevel => LeafStats?.path3RelocateCooldownPerLevel ?? 2f;
    // as much faster or slower than its number as his Movement Speed is than its base (Claude's pick)
    private float RelocateSpeed    => (LeafStats?.relocateSpeed ?? 6f) * (baseMovementSpeed > 0f ? movementSpeed / baseMovementSpeed : 1f);
    // his Attack Range is the circle he hunts in round his tile (Tommy, 2026-12-29: "attack range means the circle he hunts in").
    // how far his blades reach from where he stands is its own number
    private float StrikeReach      => LeafStats?.strikeReach ?? 1.25f;
    // what his attacks from behind deal of his damage in all, 120%, +20% a level (Tommy, 2026-12-29: "for the attack bonus damage,
    // instead of being insects that can't see him, do: attacking from behind")
    private float BehindDamage     => (LeafStats?.behindDamage ?? 1.2f) + (LeafStats?.path1BehindDamagePerLevel ?? 0.2f) * effectivePath1Level;
    private float InvisibleSeconds => LeafStats?.invisibleSeconds ?? 6f;
    private float PassiveEvasion   => (LeafStats?.passiveEvasion ?? 0.12f) + (LeafStats?.path2EvasionPerLevel ?? 0.02f) * effectivePath2Level;
    private float PassiveStealth   => (LeafStats?.passiveStealth ?? 0.12f) + (LeafStats?.path2StealthPerLevel ?? 0.02f) * effectivePath2Level;
    private float CritPerLevel     => LeafStats?.path1CriticalChancePerLevel ?? 0.03f;
    // where no light reaches him (Tommy, 2026-12-29: "when in darkness/non-illuminated, double these numbers", his passive's Evasion and
    // Stealth and the Critical Chance of his Attack levels). where he is himself, so out on the road too, as the Silverfish has it
    private bool InDarkness        => DarknessManager.instance != null && !DarknessManager.instance.IsIlluminated(transform.position);
    private float LethalRange      => LeafStats?.lethalRange ?? 4f;
    private float LethalDamage     => (LeafStats?.lethalDamage ?? 1.5f) + (LeafStats?.path2LethalDamagePerLevel ?? 0.2f) * effectivePath2Level;
    private float LethalCooldownPerLevel => LeafStats?.path2LethalCooldownPerLevel ?? 1f;
    private float LethalGroundSeconds => LeafStats?.lethalGroundSeconds ?? 3f;
    private float CutSecondsPerLevel => LeafStats?.path3SkillDurationPerLevel ?? 0.5f;
    // max level (Tommy, 2026-12-29: "Scoring a kill allows the Leaf Assassin to strike 3 times more", instead of twice as fast)
    private int   StrikesPerKill   => LeafStats?.maxedStrikesPerKill ?? 3;
    private float CutInterval      => LeafStats?.cutInterval ?? 0.25f;
    private float CutDamage        => (LeafStats?.cutDamage ?? 1f) + CutDamagePerLevel * effectivePath3Level;
    private float CutDamagePerLevel => LeafStats?.path3CutDamagePerLevel ?? 0.1f;
    private float ExecutionerHealth => LeafStats?.executionerHealth ?? 0.1f;
    private float ShadowDamage      => LeafStats?.shadowDamage ?? 0.5f;
    private float DeathMarkShare    => LeafStats?.deathMarkShare ?? 0.25f;

    // his Movement Speed (Tommy, 2026-12-29: "the leaf assassin should have a movement speed stat"), worked out as an insect's is:
    // tiles a second as he runs to an insect and home. the only plant that has one
    [System.NonSerialized] public float movementSpeed, baseMovementSpeed, movementSpeedAdder, movementSpeedMultiplier;

    // ---------- where he is ----------
    private enum Place { Home, Moving, Out, Cutting }
    private Place _place = Place.Home;
    private readonly LeapRun _run = new LeapRun();
    // the tile he is on his way to, his already; occupiedTile stays his old one until he gets there (a proposal of the prompt)
    private Tile _goingTo;
    // the ground under him while he is off his tile, null in the air
    private Tile _ground;
    private bool _ran, _faceRight;
    private Collider2D _collider;
    private SpriteRenderer _body, _shadow;
    private Sprite _restSprite;

    // beside the plant he shares his tile with, so both can be seen (Claude's pick)
    private static readonly Vector2 Beside = new Vector2(0.3f, -0.06f);
    private const float SlideSpeed = 2f;

    // nothing can target, hit or weaken him
    private bool Untouchable => _place == Place.Moving || _place == Place.Cutting;

    private void SetPlace(Place place)
    {
        _place = place;
        if (_collider != null) _collider.enabled = place == Place.Out || place == Place.Cutting;
    }

    private Vector3 At(Vector2 point) => new Vector3(point.x, point.y, transform.position.z);

    // where he stands on a tile: its middle, or beside the other plant there
    private Vector2 HomePoint(Tile tile) => (Vector2)tile.transform.position + (tile.isOccupied ? Beside : Vector2.zero);

    // ---------- his place on a tile ----------
    public override bool SharesTile => true;
    public override bool MovesItself => true;
    public override Tile StandsOn => _place == Place.Home ? occupiedTile : _ground;

    // the tile he was on his way to is free again too
    protected override void LeaveTile()
    {
        base.LeaveTile();
        if (_goingTo != null && _goingTo.sharer == this) _goingTo.sharer = null;
        _goingTo = null;
        SetCarryHover(false);
    }

    // Relocate (Tommy): the player's Move, his own every 30 s or the Transplant fertilizer's. the new tile is his at once and his
    // old place free, and he runs there. he drops a fight he is in; in Thousand Cuts he comes back to the new tile (Claude's reading)
    public override void TriggerTransplant(Tile destination)
    {
        if (!TransplantReady || occupiedTile == null || _goingTo != null || destination == null || destination == occupiedTile
            || destination.sharer != null) return;
        if (occupiedTile.sharer == this) occupiedTile.sharer = null;
        SetCarryHover(false);
        DiscardDeadRecord(destination, true);
        destination.sharer = this;
        _goingTo = destination;
        transplantCooldownTimer = TransplantFertilizerEffect.IsActive
            ? Mathf.Min(RelocateCooldown, TransplantFertilizerEffect.CooldownSeconds) : RelocateCooldown;
        if (_place == Place.Cutting) return;
        EndSwing();
        EndDash();
        _target = null;
        SetPlace(Place.Moving);
    }

    // his tile, the bonus of its height and its pot change as he gets there (a proposal of the prompt)
    private void Arrive()
    {
        occupiedTile = _goingTo;
        _goingTo = null;
        ApplyHighgroundBonus(occupiedTile.isHighground);
        SitInPot();
        SetPlace(Place.Home);
    }

    // ---------- his life ----------
    protected override void Awake()
    {
        base.Awake();
        LoadData();
        _collider = GetComponent<Collider2D>();
        _body = GetMainRenderer();
        if (_body != null) { _restSprite = _body.sprite; _restOrder = _body.sortingOrder; }
        Transform shadow = transform.Find("Shadow");
        if (shadow != null) { _shadow = shadow.GetComponent<SpriteRenderer>(); _shadowSide = shadow.localPosition.x; }
        SetPlace(Place.Home);
        OnPath1Upgrade(effectivePath1Level);
        Entity.OnEntityDied += OnAnyEntityDied;
        Entity.OnEntityHit += OnAnyEntityHit;

        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    protected override void Start()
    {
        base.Start();
        _run.Stand(transform.position);
        if (occupiedTile == null) return;
        _run.Stand(HomePoint(occupiedTile));
        transform.position = At(_run.Position);
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityDied -= OnAnyEntityDied;
        Entity.OnEntityHit -= OnAnyEntityHit;
        DropDeathMarks();
        Unnotice();
    }

    // his ghost lies on his tile the way he stands there, not as he was out on the path
    public override void Kill()
    {
        LieDown();
        base.Kill();
    }

    public override void Kill(Entity source)
    {
        LieDown();
        base.Kill(source);
    }

    private void LieDown()
    {
        if (_body == null || _body.transform == transform) return;
        DrawHop(0f);
        _body.sprite = _restSprite;
        SetSeen(1f);
        if (occupiedTile != null && occupiedTile.isOccupied) _body.transform.position += (Vector3)Beside;
    }

    protected override void Update()
    {
        base.Update();   // Aura sets attackCooldown = 1 / attackSpeed
        // a copy in a portrait stands on no tile
        if (occupiedTile == null || !IsAlive) return;
        float dt = Time.deltaTime;
        if (attackCooldownTimer < attackCooldown) attackCooldownTimer += dt;
        _ran = false;
        // stunned he stands still, but a leap or a fall goes on to its end
        bool held = IsStunned || IsChanneling;
        switch (_place)
        {
            case Place.Home:    StayHome(dt, held); break;
            case Place.Moving:  if (!held || _run.InAir) RunToNewTile(dt); break;
            case Place.Out:     FightOnThePath(dt, held); break;
            case Place.Cutting: if (!held) KeepCutting(dt); break;
        }
        EndDeathMarks();
        HoldTarget();
        DrawHop(_run.Hop);
        FollowGround();
    }

    // on his tile he slides over when another plant comes to stand there, and back when it is gone
    private void StayHome(float dt, bool held)
    {
        Vector2 home = HomePoint(occupiedTile);
        _run.Stand(Vector2.MoveTowards(transform.position, home, SlideSpeed * dt));
        transform.position = At(_run.Position);
        if (held) return;
        if (GoOnCutting() || LethalStrike()) return;
        PickTarget();
        if (_target != null) SetPlace(Place.Out);
    }

    private void RunToNewTile(float dt)
    {
        if (Run(HomePoint(_goingTo), RelocateSpeed, dt)) Arrive();
    }

    // goes on toward a point, leaping over what is in the way, with his afterimages behind him. true once he stands there
    private bool Run(Vector2 goal, float speed, float dt)
    {
        Vector2 before = transform.position;
        bool there = _run.Step(goal, speed, dt, occupiedTile, _goingTo);
        transform.position = At(_run.Position);
        _ran = _run.Ran;
        if (_ran) _runTime += dt;
        if (_run.Landed) Land();
        // once for each leap, over one obstacle or several (Tommy, 2026-12-29: "jump sound effect for the leaf assassin")
        if (_run.TookOff && LeafStats != null) SfxPlayer.Play(LeafStats.jumpSound, transform.position);
        if (Mathf.Abs(_run.Heading.x) > 0.1f) _faceRight = _run.Heading.x > 0f;
        _trail += Vector2.Distance(before, transform.position);
        return there;
    }

    private void Land()
    {
        _landedAt = Time.time;
        Puff(_run.Position, LandPuff);
    }

    // the ground under him, for its height, the tree tops over it and his shadow on water
    private void FollowGround()
    {
        Tile under = _place == Place.Home ? occupiedTile : _run.InAir ? null : Tile.At(transform.position);
        if (ReferenceEquals(under, _ground)) return;
        _ground = under;
        SortUnderTrees();
        SetGroundShadow();
    }

    public override void Damage(float damageDealt, DamageType damageType, ElementalType elementalType, DamageTag[] damageTag)
    {
        if (Untouchable) return;
        base.Damage(damageDealt, damageType, elementalType, damageTag);
    }

    public override bool Damage(float damageDealt, DamageType damageType, ElementalType elementalType, Entity source, bool canCrit, DamageTag[] damageTag, bool forceCrit = false, float? onHitEffectivenessOverride = null, Insect striker = null)
    {
        if (Untouchable) return false;
        return base.Damage(damageDealt, damageType, elementalType, source, canCrit, damageTag, forceCrit, onHitEffectivenessOverride, striker);
    }

    public override void ApplyEffect(StatusEffect effect)
    {
        if (Untouchable && effect.effectType == StatusEffect.Type.negative && !effect.climate) return;
        base.ApplyEffect(effect);
    }

    // ---------- on the path ----------
    private Insect _target;
    private TARGETING _targetedBy;
    private bool _closing;
    // where he stands beside his target, from the insect
    private Vector2 _side;
    private float _nextLook;
    private const float LookEvery = 0.1f;
    // how far from an insect he stands, and how much of his reach it can walk away before he goes after it (Claude's numbers)
    private const float StandOff = 0.65f, KeepUp = 0.85f;

    public override bool UsesTargeting => true;
    // the one he faces: in an attack the one his strike goes at. never one that is dead, he keeps looking where he struck last
    protected override GameObject GetHighlightTarget()
    {
        Insect at = _swing != null && Strikable(_striking) ? _striking : _target;
        return Strikable(at) ? at.gameObject : null;
    }
    // he goes to the insect, so nothing in between hides it from him
    public override bool NeedsLineOfSight => false;
    // the walkers, and a flyer once it is grounded, high ground or low: he goes there
    public override bool IsValidFlightTarget(Insect insect) => !insect.isFlying;

    // his reach is his tile's surroundings, wherever he is himself right now
    private bool _inReachOnly;
    protected override bool IsWithinAttackRange(Insect insect, float distance)
    {
        if (occupiedTile == null || TwinExcluded(insect)) return false;
        if (_inReachOnly && (Vector2.Distance(transform.position, insect.GetApproachPoint(transform.position)) > StrikeReach || !OnItsGround(insect))) return false;
        return InHisCircle(insect);
    }

    // the circle he hunts in, round his tile wherever he is, and his skill's too (Tommy, 2026-12-29: "skill finding radius should be
    // the same as attack range")
    private bool InHisCircle(Insect insect) => occupiedTile != null
        && insect.SeenDistance(Vector2.Distance(occupiedTile.transform.position, insect.transform.position)) <= attackRange;

    // high ground and low, as for every melee fighter (Tommy, 2026-12-29: "should not be able to attack a ground insect while he's on a
    // highground tile, and vice versa. he should also not aim to move to a highground tile to attack a ground insect"): he strikes
    // an insect only from the ground it stands on, by the tile, and goes only to a spot on that ground. from a tile up on a cliff he
    // leaps down to it first (Claude's reading). one in the air is at his height wherever he is
    private static bool IsHigh(Vector2 at)
    {
        Tile tile = Tile.At(at);
        return tile != null && tile.isHighground;
    }

    private bool OnItsGround(Insect insect) => IsHigh(transform.position) == IsHigh(insect.transform.position);

    // whether he has room to stand there beside it, on its ground
    private bool RoomBeside(Insect insect, Vector2 side)
    {
        Vector2 at = insect.transform.position;
        return !LeapRun.Shut(at + side, occupiedTile) && IsHigh(at + side) == IsHigh(at);
    }

    // an insect of the wave that a strike of his can land on
    public static bool Strikable(Insect insect) =>
        insect != null && insect.IsAlive && insect.team != Team.Friendly && !insect.isBurrowed && insect.carriedBy == null;

    // he stays with an insect until it is dead or out of his reach, or the player picks another targeting (Claude's pick)
    private void PickTarget()
    {
        bool keep = Strikable(_target) && _targetedBy == targeting && CanReachInsect(_target)
            && (forcedPriorityTarget == null || forcedPriorityTarget == _target || !CanReachInsect(forcedPriorityTarget));
        if (keep || (_target == null && Time.time < _nextLook)) return;
        _nextLook = Time.time + LookEvery;
        _targetedBy = targeting;
        _target = FindTarget();
        if (_target != null) CloseIn();
    }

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
        return target != null ? target.GetComponent<Insect>() : null;
    }

    // he comes up behind it, along the path it walks
    private void CloseIn()
    {
        _closing = true;
        if (Invisible) { _side = Behind(_target); return; }
        Vector2 ahead = Heading(_target);
        _side = (Mathf.Abs(ahead.x) >= Mathf.Abs(ahead.y) ? new Vector2(-Mathf.Sign(ahead.x), 0f) : new Vector2(0f, -Mathf.Sign(ahead.y))) * StandOff;
        // no room there: the other side, or right on it
        if (!RoomBeside(_target, _side)) _side = -_side;
        if (!RoomBeside(_target, _side)) _side = Vector2.zero;
    }

    // while he is Invisible he always goes behind the insect (Tommy, 2026-12-29: "while invisible, when he looks for a new target, he
    // will always aim to move behind them"), the way it is drawn facing, as in his skill. with no room there he stands closer behind
    // it, or right on it, never in front (Claude's pick)
    private Vector2 Behind(Insect insect)
    {
        Vector2 back = insect.FacesRight ? Vector2.left : Vector2.right;
        for (float off = StandOff; off > 0.2f; off -= 0.2f)
            if (RoomBeside(insect, back * off)) return back * off;
        return Vector2.zero;
    }

    // the way an insect goes, or the way it looks when it doesn't
    private static Vector2 Heading(Insect insect)
    {
        Vector2 ahead = (Vector2)insect.PointAheadOnPath(0.5f) - (Vector2)insect.transform.position;
        if (ahead.sqrMagnitude > 0.0001f) return ahead.normalized;
        SpriteRenderer drawn = insect.MainRenderer;
        return drawn != null && drawn.flipX ? Vector2.right : Vector2.left;
    }

    // on his way home he goes for an insect as soon as he finds one, in the middle of a leap as well (Tommy, 2026-12-30: "while the leaf
    // ranger walks back to his tile, if he finds another valid target, he should interrupt his current path to go towards the new
    // target"): over plants and obstacles the way home is often one long leap, and that was finished first. the same in a leap at
    // one that is gone before he gets there (Claude's reading)
    private void TurnInTheAir()
    {
        PickTarget();
        if (_target != null) _run.Turn((Vector2)_target.transform.position + _side, movementSpeed, occupiedTile, _goingTo);
    }

    private void FightOnThePath(float dt, bool held)
    {
        if (_dash != null) { KeepLethal(dt); return; }
        if (held && !_run.InAir) return;
        if (_swing != null) return;
        if (!_run.InAir)
        {
            if (GoOnCutting() || LethalStrike()) return;
            PickTarget();
        }
        else if (!held && !Strikable(_target)) TurnInTheAir();
        // nothing to fight: home
        if (_target == null)
        {
            if (Run(HomePoint(occupiedTile), movementSpeed, dt)) SetPlace(Place.Home);
            return;
        }
        if (!_closing && (Vector2.Distance(transform.position, _target.GetApproachPoint(transform.position)) > StrikeReach * KeepUp || !OnItsGround(_target))) CloseIn();
        if (_closing || _run.InAir)
        {
            // it turned before he was there: round to its back
            if (Invisible) _side = Behind(_target);
            // it walked on, and there is no room on that side of it any more
            else if (_side != Vector2.zero && !RoomBeside(_target, _side)) CloseIn();
            if (Run((Vector2)_target.transform.position + _side, movementSpeed, dt)) _closing = false;
            return;
        }
        if (attackCooldownTimer < attackCooldown) return;
        FaceAttackTarget(_target.gameObject);
        Attack();
    }

    // ---------- the insect he holds ----------
    // he fights the way a summon does (Tommy, 2026-12-29: "the insect-plant combat mechanic functions like a minion for the leaf
    // ranger, so it occupies an insect and engages in melee combat, UNLESS they cannot see the leaf ranger"): the insect he fights
    // stops, turns to him and fights back once it sees him and is in his reach, whatever its aggressivity. one at a time, as a
    // summon holds one. one that doesn't see him walks on, and he goes along with it. he lets go at once when he turns Invisible,
    // goes for another or is gone from the path (Claude's reading). a Lethal Strike in the middle of it doesn't end it: the insect
    // keeps him in sight until he is back (Tommy, 2026-12-29: "the insect should not lose sight (unless he goes invisible by other
    // means)")
    private Insect _held;

    private void HoldTarget()
    {
        bool striking = _dash != null && _held != null && _held == _target;
        Insect fought = _place == Place.Out && Strikable(_target) && !_target.isFlying && SeenBy(_target)
            && (striking || (!_run.InAir && OnItsGround(_target)
                && Vector2.Distance(transform.position, _target.GetApproachPoint(transform.position)) <= StrikeReach))
            && _target.GetHeldBy(this) ? _target : null;
        if (_held != null && _held != fought) _held.RemoveEffect<EngagedEffect>(this);
        _held = fought;
    }

    // ---------- who sees him (a proposal of the prompt) ----------
    // an insect doesn't see him until he has attacked it: each attack of his, both strikes together, makes it notice him, unless his
    // Stealth hides him again. only one that has noticed him can target him, while he is out: the one he fights because he holds it,
    // the others by their own aggressivity (Insect.CanReachPlant). the small eye over it shows it
    private readonly Dictionary<Insect, NoticeEye> _noticedBy = new Dictionary<Insect, NoticeEye>();
    private readonly List<Insect> _gone = new List<Insect>();

    public bool Invisible => HasEffect<InvisibleEffect>();
    private bool SeenBy(Insect insect) => insect != null && _noticedBy.ContainsKey(insect) && !Invisible;
    public override bool CanBeTargetedBy(Insect insect) => _place == Place.Out && SeenBy(insect);
    // Tommy, 2026-12-29: "insects that keep fighting him won't attack until he comes back from lethal strike"
    public override bool Away => _place == Place.Out && _dash != null;

    private void GetNoticedBy(Insect insect)
    {
        if (insect == null || !insect.IsAlive || Invisible || _noticedBy.ContainsKey(insect) || _slippedFrom.Contains(insect)) return;
        if (Random.value < stealth) return;
        // those that died since
        _gone.Clear();
        foreach (Insect seen in _noticedBy.Keys) if (seen == null || !seen.IsAlive) _gone.Add(seen);
        foreach (Insect seen in _gone) _noticedBy.Remove(seen);
        _noticedBy[insect] = NoticeEye.Over(insect, LeafStats != null ? LeafStats.noticeEye : null);
    }

    // every insect forgets him
    public void Unnotice()
    {
        foreach (NoticeEye eye in _noticedBy.Values) if (eye != null) Destroy(eye.gameObject);
        _noticedBy.Clear();
    }

    // ---------- his attack, Double Strike ----------
    // two quick strikes like the Acorn Knight's, each half his Attack Damage and half his on hit effects, and nothing but his target
    // is hit (Tommy: "normal attacks are single target only"). when each lands and how long the two take, sped up when his attacks
    // come faster than that (Claude's numbers)
    private const float FirstStrike = 0.1f, SecondStrike = 0.28f, SwingSeconds = 0.42f, StrikePose = 0.12f;
    private const float StrikeShare = 0.5f;
    private static readonly DamageTag[] AttackTags = { DamageTag.Attack, DamageTag.Melee, DamageTag.SingleTarget };
    // Lethal Strike is an attack too (Tommy, 2026-12-29: "lethal strike should also have Attack tag")
    private static readonly DamageTag[] LethalTags = { DamageTag.Attack, DamageTag.PassiveDamage, DamageTag.Melee, DamageTag.SingleTarget };
    private Coroutine _swing;

    protected override bool GetAttackBarVisible() => false;
    // his dagger swings for each strike (WindUp)
    protected override bool PlaysOwnAttackSound => true;

    protected override void Attack()
    {
        base.Attack();
        _swing = StartCoroutine(DoubleStrike(_target));
    }

    private void EndSwing()
    {
        if (_swing != null) StopCoroutine(_swing);
        _swing = null;
    }

    private IEnumerator DoubleStrike(Insect target)
    {
        _slippedFrom.Clear();
        float speed = Mathf.Max(1f, SwingSeconds / Mathf.Max(0.01f, attackCooldown));
        // whether he is behind it counts from the start of the attack, for both strikes (a proposal of the prompt)
        float share = DamageShare(target);
        yield return WindUp(FirstStrike / speed, target, false);
        Strike(target, share, speed, false);

        yield return WindUp((SecondStrike - FirstStrike) / speed, target, true);
        // the first one killed it: the second goes to another only if he can reach one from here
        if (!Strikable(_striking)) GoForAnother();
        Insect second = _striking;
        if (second != target) share = DamageShare(second);
        Strike(second, share, speed, true);

        yield return WaitUnfrozen((SwingSeconds - SecondStrike) / speed);
        GetNoticedBy(target);
        if (second != target) GetNoticedBy(second);
        _swing = null;
    }

    // waits for a strike, and swings a moment before it, so the loudest part of the swing and the hit come together (GD - Leaf
    // Assassin Attack Sounds Prompt, 2026-12-29). with nobody to hit it is silent. the sound goes at its own pace however fast the
    // game does, so it starts that much earlier in a faster one
    private bool _swung;
    // the insect the next strike goes at
    private Insect _striking;

    // another: with the target dead he goes for another one he can reach, for the second strike
    private IEnumerator WindUp(float seconds, Insect target, bool another)
    {
        _swung = false;
        _striking = target;
        float swingAt = seconds - (LeafStats?.swingLead ?? 0.06f) * Time.timeScale;
        for (float t = 0f; t < seconds;)
        {
            if (another && !Strikable(_striking)) GoForAnother();
            if (!_swung && t >= swingAt && InStrikeReach(_striking)) Swing();
            yield return null;
            if (!IsFrozenSolid) t += Time.deltaTime;
        }
    }

    // he turns to it right away, once the first strike's pose is over, so he faces it before the second one lands (Tommy, 2026-12-29:
    // "if the first hit and the second hit requires him to turn around, make him turn around")
    private void GoForAnother()
    {
        _striking = FindInReach();
        if (_striking != null) FaceAttackTarget(_striking.gameObject);
    }

    private void Swing()
    {
        _swung = true;
        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
    }

    // near enough for a strike to land, also when it has moved a little since he began
    private bool InStrikeReach(Insect insect) => Strikable(insect) && !insect.isFlying && OnItsGround(insect)
        && Vector2.Distance(transform.position, insect.GetApproachPoint(transform.position)) <= StrikeReach * 1.5f;

    private Insect FindInReach()
    {
        _inReachOnly = true;
        try { return FindTarget(); }
        finally { _inReachOnly = false; }
    }

    private float DamageShare(Insect insect) => IsBehind(insect) ? BehindDamage : 1f;

    // whether he is at its back, the way it is drawn facing. right above or below it that says nothing, so there it goes by its road,
    // and one that is in a fight with him has turned to him (Claude's reading). Lethal Strike always puts him there, Thousand Cuts goes by
    // its dash (CutShare)
    private const float BesideIt = 0.2f;
    private bool IsBehind(Insect insect)
    {
        if (insect == null) return false;
        Vector2 off = transform.position - insect.transform.position;
        if (Mathf.Abs(off.x) > BesideIt) return off.x > 0f != insect.FacesRight;
        return insect != _held && Vector2.Dot(off, Heading(insect)) < 0f;
    }

    private void Strike(Insect insect, float share, float speed, bool up)
    {
        if (!InStrikeReach(insect)) return;
        ShowStrike(insect, StrikePose / speed, up);
        float full = onHitEffectiveness;
        onHitEffectiveness = full * StrikeShare;
        try { insect.Damage(attackDamage * StrikeShare * share, damageType, elementalType, this, true, AttackTags); }
        finally { onHitEffectiveness = full; }
    }

    // his strike pose and the streak across the insect, and the swing if there was nobody to swing at until now
    private void ShowStrike(Insect insect, float seconds, bool up)
    {
        _strikeUntil = Time.time + seconds;
        _landedAt = -10f;
        Vector3 at = insect.GetAimPoint();
        if (Mathf.Abs(at.x - transform.position.x) > 0.05f) _faceRight = at.x > transform.position.x;
        LeafSlash.Show(at, LeafStats != null ? LeafStats.slashStreak : null, _body, _faceRight, up);
        if (!_swung) Swing();
    }

    // max level (Tommy): "killing an insect turns him Invisible for 6 seconds", any kill of his, and any assist since later that day
    // ("make it kill and assists"), counted as the Stats window does (Insect.attackerSet). one during it doesn't begin it again
    private void OnAnyEntityDied(EntityEventData death)
    {
        if (death.target is not Insect insect) return;
        bool kill = ReferenceEquals(death.source, this);
        if (!kill && !insect.attackerSet.Contains(this)) return;
        _noticedBy.Remove(insect);
        if (IsPath1Maxed && IsAlive && !Invisible) ApplyEffect(new InvisibleEffect(this, InvisibleSeconds, 1, this));
        if (!kill) return;
        if (IsPath2Maxed && insect == _felled && insect.HurtByFall && Time.time <= _felledUntil) passiveCooldownTimer = 0f;
        if (IsPath3Maxed && IsAlive) LengthenCuts();
    }

    // ---------- his passive ----------
    public override void UpdateStats()
    {
        float dark = InDarkness ? LeafStats?.darknessMultiplier ?? 2f : 1f;
        baseEvasion = PassiveEvasion * dark;
        baseStealth = PassiveStealth * dark;
        baseCriticalChance = (data != null ? data.baseCriticalChance : 0.05f) + CritPerLevel * effectivePath1Level * dark;
        baseMovementSpeed = LeafStats?.baseMovementSpeed ?? 3f;
        movementSpeed = Mathf.Max(0f, baseMovementSpeed + movementSpeedAdder + baseMovementSpeed * movementSpeedMultiplier);
        base.UpdateStats();
    }

    // Lethal Strike (Tommy): "every X seconds he teleports behind a flying insect, deals massive damage and knocks it down". the
    // strongest flyer round his tile, always from behind, and then he blinks back (AfterLethal). it waits, ready, while
    // there is none. the insect doesn't notice him for it (Claude's reading)
    private Vector2 _cameFrom;
    private bool _cameFromHome;

    private bool LethalStrike()
    {
        if (passiveCooldownTimer > 0f) return false;
        Insect flyer = LethalTarget();
        if (flyer == null) return false;
        passiveCooldownTimer = passiveCooldown;
        _cameFrom = transform.position;
        _cameFromHome = _place == Place.Home;
        SetPlace(Place.Out);
        Appear(flyer, LeafStats?.lethalStab, 1f, FromBehind(flyer));
        return true;
    }

    private Insect LethalTarget()
    {
        if (cannotTargetInsects) return null;
        Insect flyer = null;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!Strikable(insect) || !insect.isFlying) continue;
            if (insect.SeenDistance(Vector2.Distance(occupiedTile.transform.position, insect.transform.position)) > LethalRange) continue;
            if (flyer == null || insect.maxHealth > flyer.maxHealth) flyer = insect;
        }
        return flyer;
    }

    // until the dagger is back he stays up there. a flyer that is gone before the stab leaves him another one, or with none left
    // Lethal Strike ready again
    private void KeepLethal(float dt)
    {
        if (!Dash(dt))
        {
            Insect other = LethalTarget();
            if (other != null) Appear(other, LeafStats?.lethalStab, 1f, FromBehind(other));
            else EndDash();
        }
        if (_dash == null) AfterLethal();
    }

    // Tommy, 2026-12-29: "after using lethal strike, he must blink back to his original position, UNLESS he finds a new target closer
    // to him at his current position that at his original position". the insect he was after stays his target, and he looks for
    // another only when it is gone (Claude's reading): nearer to where he is now, he drops down here and goes for it, and otherwise
    // he is back where he was, with a puff of leaves at both ends
    private void AfterLethal()
    {
        bool another = !Strikable(_target) || !CanReachInsect(_target);
        if (another)
        {
            _targetedBy = targeting;
            _target = FindTarget();
        }
        bool stays = _target != null
            && Vector2.Distance(_run.Position, _target.transform.position) < Vector2.Distance(_cameFrom, _target.transform.position);
        if (_target != null && (another || stays)) CloseIn();
        if (stays)
        {
            _run.Fall(_run.Position, _run.Hop);
            return;
        }
        LeaveImage();
        Puff(_run.Position + Vector2.up * (_run.Hop + BodyHeight), TeleportPuff);
        _run.Stand(_cameFrom);
        transform.position = At(_cameFrom);
        _trail = 0f;
        Puff(_cameFrom + Vector2.up * BodyHeight, TeleportPuff);
        if (_cameFromHome) SetPlace(Place.Home);
        if (_target != null) FaceAttackTarget(_target.gameObject);
    }

    private void StabFlyer(Insect flyer)
    {
        Stab(flyer, LethalDamage * BehindDamage, LethalTags);
        if (flyer != null && flyer.IsAlive)
        {
            DropPassenger(flyer);
            flyer.ApplyEffect(new GroundedEffect(flyer, LethalGroundSeconds, 1, this));
        }
        // max level (a proposal of the prompt): one that kills is ready again at once
        else if (IsPath2Maxed) passiveCooldownTimer = 0f;
        _felled = flyer;
        _felledUntil = Time.time + LethalGroundSeconds;
    }

    // the flyer Lethal Strike is bringing down: when that fall kills it, it is ready again as well (Tommy, 2026-12-29: "should include
    // if the fall damage that it did kills it", OnAnyEntityDied)
    private Insect _felled;
    private float _felledUntil;

    private static void DropPassenger(Insect insect)
    {
        if (insect is ICarrierInsect carrier && carrier.CarriedInsect != null) carrier.DropCarriedInsect();
    }

    // ---------- his dash and stab ----------
    // Tommy's animation, for Lethal Strike and Thousand Cuts (GD - Leaf Assassin Dash and Stab Prompt, 2026-12-29): he appears behind
    // an insect, dashes at it and stabs. he goes along with it until then, a flyer at its height, and the strike lands as the 4th
    // picture shows. the seconds are the game's, so they stop when it is paused. in Thousand Cuts he doesn't stop behind it: he dashes
    // on through it and fades out past it (Tommy, 2027-01-01: "make him dash past through the insect and then fade out", and "but dont
    // change lethal strike")
    public const int StabFrame = 4;
    private LeafAssassinData.StabStep[] _dash;   // null while he is in none
    private static readonly LeafAssassinData.StabStep[] NoSteps = new LeafAssassinData.StabStep[0];
    private Insect _dashAt;
    private float _dashTime, _dashScale;
    private Vector2 _dashWay;   // where it goes, 1 long
    private bool _stabbed;
    // from his strike on through the insect, and how far his image slides on from there as it fades
    private Vector2 _passFrom, _passTo;
    private float _passSlide;

    // his dash is heard from when he appears, in place of the swing (Tommy, 2026-12-29: "sound that plays when dashing, aka the
    // passive against a flyer or the skill on every hit"). it is longer than a strike of Thousand Cuts, so each dash fades out the
    // one before it (a proposal of the prompt), and the last one plays to its end
    private const float DashSoundFade = 0.05f;
    private HeldSound _dashSound;

    private void SoundDash()
    {
        if (_dashSound != null) _dashSound.FadeOut(DashSoundFade);
        _dashSound = LeafStats != null ? HeldSound.Play(LeafStats.dashSound, transform) : null;
    }

    // always behind it (Tommy, 2026-12-29), the way it is drawn facing and not the way its path goes: those two differ near a
    // corner, on a road up or down, and when it has turned to one it fights
    private static Vector2 FromBehind(Insect insect) => insect.FacesRight ? Vector2.right : Vector2.left;

    // a strike of Thousand Cuts begins on the side of the insect he was on before it, and ends on the other (Tommy, 2027-01-01: "if he
    // was on the left side of the insect and dashes to it, its going to begin on the left, and then since he slides through them , he is
    // now in this new position on the right side"). some go slanting, from above it or below (Tommy: "make it so that he can also spawn
    // diagonally and dash diagonally, just for cool looks"): where he was, or either when he was about level with it, and never over a
    // cliff. right above or below it he goes on the way he looks (Claude's numbers and reading)
    private const float StraightCuts = 0.33f, LevelWithIt = 0.5f;

    private Vector2 CutWay(Insect insect, Vector2 from, bool looksRight)
    {
        Vector2 off = from - (Vector2)insect.transform.position;
        float side = Mathf.Abs(off.x) > 0.05f ? -Mathf.Sign(off.x) : looksRight ? 1f : -1f;
        Vector2 straight = new Vector2(side, 0f);
        if (Random.value < StraightCuts) return straight;
        float above = Mathf.Abs(off.y) > LevelWithIt ? Mathf.Sign(off.y) : Random.value < 0.5f ? 1f : -1f;
        float slant = (LeafStats?.cutDashSlant ?? 35f) * Mathf.Deg2Rad;
        Vector2 slanting = new Vector2(side * Mathf.Cos(slant), -above * Mathf.Sin(slant));
        if (insect.isFlying) return slanting;
        float before = LeafStats?.dashFrom ?? 1.2f, past = (LeafStats?.cutDashPast ?? 1f) + LeafTrail.FadeOutTiles;
        return RoomToward(insect, -slanting, before) >= before && RoomToward(insect, slanting, past) >= past ? slanting : straight;
    }

    // what a strike of Thousand Cuts deals for where it comes from: from its back what all his attacks from behind do, and at max level
    // every one does (Tommy, 2027-01-01: "they no longer are considered ALWAYS backstabs, it will depend on where he is", and the max
    // level's "All strikes are considered backstabs.")
    private float CutShare(Insect insect, Vector2 way) => IsPath3Maxed || way.x > 0f == insect.FacesRight ? BehindDamage : 1f;

    // a puff of leaves where he was, and he is beside the insect, to dash at it this way. scale: how much longer its steps last
    private void Appear(Insect insect, LeafAssassinData.StabStep[] steps, float scale, Vector2 way)
    {
        // between two strikes of Thousand Cuts he has faded out already, past the last insect
        if (_place != Place.Cutting || _lastCut == null || (_dash != null && !_stabbed)) DashOff(insect);
        Puff((Vector2)transform.position + Vector2.up * (_run.Hop + BodyHeight), TeleportPuff);
        _dash = steps ?? NoSteps;
        _dashAt = insect;
        _dashTime = 0f;
        _dashScale = scale;
        _stabbed = false;
        _landedAt = _strikeUntil = -10f;
        _dashWay = way;
        _faceRight = way.x > 0f;
        GoAlong(0f);
        LeaveStart();
        SoundDash();
        Puff(_run.Position + Vector2.up * (_run.Hop + BodyHeight), TeleportPuff);
    }

    // how far its own ground goes on from it that way, up to this far
    private static float RoomToward(Insect insect, Vector2 way, float far)
    {
        Vector2 at = insect.transform.position;
        bool high = IsHigh(at);
        for (float off = 0.05f; off < far; off += 0.05f)
            if (IsHigh(at + way * off) != high) return Mathf.Max(0f, off - 0.05f);
        return far;
    }

    // where a dash at this insect is, at its height. way: where he dashes. share: how much of the way to it is done. through: a strike
    // of Thousand Cuts, which lands closer to it as he goes on
    public Vector2 DashPoint(Insect insect, Vector2 way, float share, bool through, out float height)
    {
        height = insect.isFlying ? Mathf.Max(0.2f, insect.GetAimPoint().y - insect.transform.position.y - 0.2f) : 0f;
        float from = LeafStats?.dashFrom ?? 1.2f, to = through ? LeafStats?.cutDashTo ?? 0.3f : LeafStats?.dashTo ?? 0.55f;
        if (!insect.isFlying)
        {
            // on its ground all the way: beside a cliff he appears closer to it, and his dash is shorter (Claude's numbers)
            from = RoomToward(insect, -way, from);
            to = Mathf.Min(to, from, Mathf.Max(0.25f, from - 0.2f));
        }
        return (Vector2)insect.transform.position - way * Mathf.Lerp(from, to, share);
    }

    // where a strike of Thousand Cuts takes him, through the insect and past it. slide: how much further his image goes as it fades.
    // on the insect's ground too: before a cliff he stops, just past it at the least (Claude's numbers)
    public Vector2 PassPoint(Insect insect, Vector2 way, out float slide)
    {
        float past = LeafStats?.cutDashPast ?? 1f;
        slide = LeafTrail.FadeOutTiles;
        if (!insect.isFlying)
        {
            float room = RoomToward(insect, way, past + slide);
            past = Mathf.Min(past, Mathf.Max(0.3f, room));
            slide = Mathf.Clamp(room - past, 0f, slide);
        }
        return (Vector2)insect.transform.position + way * past;
    }

    private void GoAlong(float share)
    {
        Vector2 at = DashPoint(_dashAt, _dashWay, share, _place == Place.Cutting, out float height);
        GoTo(at, height);
    }

    private void GoTo(Vector2 at, float height)
    {
        _trail += Vector2.Distance(_run.Position, at);
        _run.Hover(at, height);
        transform.position = At(at);
    }

    // goes on with it for this long, and out of it at its end (_dash null). false when the insect is gone before the stab
    private bool Dash(float dt)
    {
        if (_dash == null) return true;
        if (!_stabbed && !Strikable(_dashAt)) return false;
        _dashTime += dt;
        float until = SecondsOf(_dash, StabFrame) * _dashScale, end = SecondsOf(_dash, int.MaxValue) * _dashScale;
        if (!_stabbed)
        {
            GoAlong(until > 0f ? Mathf.Clamp01(_dashTime / until) : 1f);
            if (_dashTime >= until)
            {
                _stabbed = true;
                if (_place == Place.Cutting)
                {
                    _passFrom = _run.Position;
                    _passTo = PassPoint(_dashAt, _dashWay, out _passSlide);
                    Cut(_dashAt);
                }
                else StabFlyer(_dashAt);
            }
        }
        if (_dash == null || !_stabbed) return true;
        bool cutting = _place == Place.Cutting;
        // on through it, also when the strike killed it
        if (cutting) GoTo(Vector2.Lerp(_passFrom, _passTo, end > until ? Mathf.Clamp01((_dashTime - until) / (end - until)) : 1f), _run.Hop);
        if (_dashTime >= end)
        {
            // gone again: he fades out as he dashes on, while he is at the next one already
            if (cutting) FadeOut();
            _dash = null;
        }
        return true;
    }

    private void FadeOut()
    {
        if (_body == null || LeafStats == null) return;
        LeafTrail.FadeOut(_body, NormalSpriteMaterial, DashPicture(LeafStats.dashStabFrames),
            _body.transform.position + Vector3.up * (_run.Hop - _shownHop), _faceRight, _dashWay * _passSlide, _run.InAir ? _restOrder + 1 : _restOrder);
    }

    // an attack, so Entity.Damage plays his hit sound when it lands, and it can crit (Tommy, 2026-12-29: "all of his attacks should be
    // able to crit")
    private void Stab(Insect insect, float times, DamageTag[] tags)
    {
        // the screen shakes for each one that lands (Tommy, 2026-12-29: "each strike skill strike and lethal strike should shake the
        // screen for half of the acorn shield's")
        if (insect.Damage(attackDamage * times, damageType, elementalType, this, true, tags))
            ScreenShake.Bump(LeafStats?.stabShakePixels ?? 2f, LeafStats?.stabShakeSeconds ?? 0.2f);
    }

    // cut short, or nobody left to stab: he comes down from where he is, and a Lethal Strike that didn't land is ready again
    private void EndDash()
    {
        if (_dash == null) return;
        _dash = null;
        if (!_stabbed && _place == Place.Out) passiveCooldownTimer = 0f;
        if (_run.InAir) _run.Fall(_run.Position, _run.Hop);
    }

    // how long the steps before this picture last, all of them for one there is none of
    public static float SecondsOf(LeafAssassinData.StabStep[] steps, int frame)
    {
        float seconds = 0f;
        foreach (LeafAssassinData.StabStep step in steps)
        {
            if (step.frame >= frame) break;
            seconds += step.seconds;
        }
        return seconds;
    }

    private Sprite DashPicture(Sprite[] frames) => PictureAt(frames, _dash, _dashTime, _dashScale);

    // the picture of these steps at this time, each lasting scale times as long
    public static Sprite PictureAt(Sprite[] frames, LeafAssassinData.StabStep[] steps, float time, float scale)
    {
        if (frames == null || steps.Length == 0) return null;
        float left = time;
        int i = 0;
        while (i < steps.Length - 1 && left >= steps[i].seconds * scale) left -= steps[i++].seconds * scale;
        int frame = steps[i].frame - 1;
        return frame >= 0 && frame < frames.Length ? frames[frame] : null;
    }

    public override void OnPath1Upgrade(int level)
    {
        if (data == null) return;
        baseAttackDamage = data.baseAttackDamage + (LeafStats?.path1AttackDamagePerLevel ?? 4f) * level;
        baseAttackSpeed  = data.baseAttackSpeed  + (LeafStats?.path1AttackSpeedPerLevel  ?? 0.05f) * level;
        baseAttackRange  = data.baseAttackRange  + (LeafStats?.path1AttackRangePerLevel  ?? 0.2f) * level;
    }

    public override void OnPath2Upgrade(int level)
    {
        if (data != null) basePassiveCooldown = Mathf.Max(1f, data.basePassiveCooldown - LethalCooldownPerLevel * level);
    }

    // ---------- his skill, Thousand Cuts ----------
    // he teleports behind one insect after another in his circle and strikes it (Tommy: "keeps teleporting behind randomly
    // chosen insects within a radius"), flyers too, and since 2027-01-01 from the side he was on (CutWay). he is seen for each strike and gone between
    // two (Tommy, 2026-12-29: "he appears and dashes and slashes on the targets randomly"; he was gone all through it). the same one
    // twice in a row only when it is alone. it lasts his Skill Duration, however many strikes that is (Tommy, 2026-12-29:
    // "let's make it duration based", after a strike counter that evening), which is the time of the ThousandCutsEffect his cast
    // gives him (Tommy, 2026-12-29: "casting skill should give him Thousand Cuts status effect, during which he executes the thousand
    // cuts strikes. once that timer expires, he goes back to normal attacks"). it runs like any effect's, insects or not (Claude's
    // reading): with none near he waits on his tile, and goes on as soon as one is in his circle, if it still runs
    // each strike is an attack too (Tommy, 2026-12-29: "each skill hit should also be considered an Attack, so the Attack tag, on top
    // of the SkillDamage tag"): it sets off his on hit effects, in full, and Lifesteal
    private static readonly DamageTag[] CutTags = { DamageTag.Attack, DamageTag.SkillDamage, DamageTag.Melee, DamageTag.SingleTarget };
    private readonly List<Insect> _inRadius = new List<Insect>();
    private float _cutSeconds, _nextCut;
    private ThousandCutsEffect _cuts;
    // no strike begins with less than this left, so rounding adds none
    private const float CutSecondsSlack = 0.01f;
    private Insect _lastCut;

    // not on his way to a new tile, and not again before he is back
    public override bool SkillHeld => _place == Place.Moving || _place == Place.Cutting;

    public override void OnPath3Upgrade(int level)
    {
        if (data != null) baseSkillDuration = data.baseSkillDuration + CutSecondsPerLevel * level;
    }

    // he vanishes with a sound only when he really casts (Tommy, 2026-12-29: "the sound when the skill is cast")
    protected override bool PlaysSkillSoundOnCast => true;

    // with no insect near he keeps his skill (Claude's pick)
    public override void ActivateSkill()
    {
        if (occupiedTile == null || SkillHeld || NextCut() == null) return;
        ApplyEffect(new ThousandCutsEffect(this, skillDuration, 1, this));
        GoOnCutting();
        skillCooldownTimer = skillCooldown;
        if (data != null) SfxPlayer.Play(data.skillSound, transform.position);
    }

    // while his Thousand Cuts run and an insect is in his circle. false when he can't
    private bool GoOnCutting()
    {
        ThousandCutsEffect cuts = GetEffect<ThousandCutsEffect>();
        if (cuts == null || cuts.duration <= CutSecondsSlack) return false;
        _lastCut = null;
        if (NextCut() == null) return false;
        EndSwing();
        EndDash();
        _target = null;
        _cuts = cuts;
        _cutSeconds = cuts.duration;
        _nextCut = 0f;
        _run.Stand(transform.position);
        SetPlace(Place.Cutting);
        return true;
    }

    // max level: a kill while Thousand Cuts runs, by a strike or anything else of his, makes it as much longer as 3 more strikes take
    // (Claude's reading), so its timer shows them
    private void LengthenCuts()
    {
        float more = StrikesPerKill * CutInterval;
        ThousandCutsEffect cuts = GetEffect<ThousandCutsEffect>();
        if (cuts != null) cuts.duration += more;
        else if (_place == Place.Cutting)
        {
            // its last strike killed when its time was already over
            _cuts = new ThousandCutsEffect(this, _cuts.duration + more, 1, this) { durationIsFinal = true };
            ApplyEffect(_cuts);
        }
        if (_place == Place.Cutting) _cutSeconds += more;
    }

    private void KeepCutting(float dt)
    {
        // never longer than the effect: it runs on while he is stunned, and may be taken from him
        _cutSeconds = Mathf.Min(_cutSeconds, _cuts.duration + dt);
        // from one strike to the next, so a long frame loses none
        while (true)
        {
            if (_nextCut <= 0f)
            {
                if (_cutSeconds <= CutSecondsSlack || !NextStrike()) { BackHome(); return; }
            }
            float step = Mathf.Min(dt, _nextCut);
            _nextCut -= step;
            _cutSeconds -= step;
            dt -= step;
            // it is gone before the stab: another one at once
            if (!Dash(step) && (_cutSeconds <= CutSecondsSlack || !NextStrike())) { BackHome(); return; }
            if (dt <= 0f) return;
        }
    }

    // the seconds of a strike's pictures are for this interval, and never longer than the interval is
    private const float StabInterval = 0.25f;

    private bool NextStrike()
    {
        Insect insect = NextCut();
        if (insect == null) return false;
        _nextCut = Mathf.Max(0.05f, CutInterval);
        LeafAssassinData.StabStep[] steps = LeafStats?.cutStab ?? NoSteps;
        float scale = Mathf.Min(_nextCut / StabInterval, _nextCut / Mathf.Max(0.01f, SecondsOf(steps, int.MaxValue)));
        // the insect was gone before this strike's stab: its shadow is on its way already
        bool again = _dash != null && !_stabbed;
        Vector2 was = _run.Position;
        bool looked = _faceRight;
        Appear(insect, steps, scale, CutWay(insect, was, looked));
        if (!again) SendShadow(insect, was, looked, steps, scale);
        return true;
    }

    private Insect NextCut()
    {
        _inRadius.Clear();
        if (cannotTargetInsects) return null;
        foreach (Insect insect in Insect.allInsects)
            if (Strikable(insect) && InHisCircle(insect)) _inRadius.Add(insect);
        if (_inRadius.Count == 0) return null;
        if (_inRadius.Count > 1) _inRadius.Remove(_lastCut);
        return _inRadius[Random.Range(0, _inRadius.Count)];
    }

    private void Cut(Insect insect)
    {
        _lastCut = insect;
        Stab(insect, CutDamage * CutShare(insect, _dashWay), CutTags);
    }

    // ---------- Plant Growth 10.1 and 10.2 ----------
    // Shadow Clones (Tommy, 2026-12-30: "for both shadow clones and death mark, i want both", ideas of Claude's): with each strike of
    // Thousand Cuts a shadow of him strikes another insect in his circle, at the same moment and as he does, from where he was, for half the
    // damage. with only one insect there is no other, so no shadow comes (Claude's reading). it is his attack too: it can crit and
    // sets off his on hit effects at half (Claude's reading), and a kill of it is his. no shake and no second hit sound of his for it
    private static readonly DamageTag[] ShadowTags = { DamageTag.Attack, DamageTag.SkillDamage, DamageTag.Melee, DamageTag.SingleTarget, DamageTag.SilentHit };

    private void SendShadow(Insect struck, Vector2 was, bool looked, LeafAssassinData.StabStep[] steps, float scale)
    {
        if (_body == null || LeafStats == null || !SkillTreeManager.HasUnlock(this, ShadowClonesUnlock)) return;
        _inRadius.Clear();
        foreach (Insect insect in Insect.allInsects)
            if (insect != struck && Strikable(insect) && InHisCircle(insect)) _inRadius.Add(insect);
        if (_inRadius.Count == 0) return;
        Insect other = _inRadius[Random.Range(0, _inRadius.Count)];
        LeafShadow.Send(this, _body, NormalSpriteMaterial, other, CutWay(other, was, looked), LeafStats.dashStabFrames, steps, scale,
            _body.transform.position - transform.position - Vector3.up * _shownHop, _restOrder);
    }

    public void ShadowStrike(Insect insect, Vector2 way)
    {
        float full = onHitEffectiveness;
        onHitEffectiveness = full * ShadowDamage;
        try { insect.Damage(attackDamage * CutDamage * CutShare(insect, way) * ShadowDamage, damageType, elementalType, this, true, ShadowTags); }
        finally { onHitEffectiveness = full; }
    }

    // Death Mark (Tommy, 2026-12-30, with Shadow Clones): every insect the strikes of Thousand Cuts hit is marked, and when it ends
    // each takes a quarter of the damage they dealt to it again, all at once. its armor and resistances count then as they do for a
    // strike, and the strikes' crits are in it. it isn't an attack: no on hit effects, and no crit of its own (Claude's reading)
    private static readonly DamageTag[] MarkTags = { DamageTag.SkillDamage, DamageTag.SingleTarget };
    private readonly Dictionary<Insect, DeathMarkEffect> _marks = new Dictionary<Insect, DeathMarkEffect>();
    private readonly List<DeathMarkEffect> _ending = new List<DeathMarkEffect>();

    private void MarkForDeath(Insect insect, EntityEventData hit)
    {
        if (_ending.Count > 0 || !HasTag(hit.tags, DamageTag.SkillDamage) || !SkillTreeManager.HasUnlock(this, DeathMarkUnlock)) return;
        if (!_marks.TryGetValue(insect, out DeathMarkEffect mark))
        {
            mark = _marks[insect] = new DeathMarkEffect(insect, this, DeathMarkShare);
            insect.ApplyEffect(mark);
        }
        mark.Add(hit.damage, hit.amount * (hit.isCrit ? criticalDamage * (1f + insect.bonusCritDamageReceived) : 1f));
    }

    // his skill is over, also while he waits at home with no insect near
    private void EndDeathMarks()
    {
        if (_marks.Count == 0 || _place == Place.Cutting || HasEffect<ThousandCutsEffect>()) return;
        _ending.AddRange(_marks.Values);
        _marks.Clear();
        bool any = false;
        foreach (DeathMarkEffect mark in _ending)
        {
            Insect insect = mark.target as Insect;
            if (insect == null || !insect.IsAlive) continue;
            insect.RemoveEffect<DeathMarkEffect>(this);
            if (insect.team == Team.Friendly) continue;
            Vector3 at = insect.GetAimPoint();
            if (!insect.Damage(mark.Blow, damageType, elementalType, this, false, MarkTags)) continue;
            any = true;
            Sprite streak = LeafStats != null ? LeafStats.slashStreak : null;
            LeafSlash.Show(at, streak, _body, false, false, MarkSlash);
            LeafSlash.Show(at, streak, _body, true, false, MarkSlash);
        }
        _ending.Clear();
        if (!any) return;
        // one hit sound and one shake for all of them (Claude's pick)
        if (data != null) SfxPlayer.Play(data.hitSound, transform.position);
        ScreenShake.Bump(LeafStats?.stabShakePixels ?? 2f, LeafStats?.stabShakeSeconds ?? 0.2f);
    }

    // how much bigger than a strike's its two crossing streaks are (Claude's number)
    private const float MarkSlash = 1.3f;

    private void DropDeathMarks()
    {
        foreach (DeathMarkEffect mark in _marks.Values)
            if (mark.target != null) mark.target.RemoveEffect<DeathMarkEffect>(this);
        _marks.Clear();
    }

    private void BackHome()
    {
        // its time is over: normal attacks again. with some left he is only out of insects
        if (_cutSeconds <= CutSecondsSlack) RemoveEffect<ThousandCutsEffect>();
        _cutSeconds = 0f;
        EndDash();
        Puff((Vector2)transform.position + Vector2.up * BodyHeight, TeleportPuff);
        if (_goingTo != null) Arrive();
        SetPlace(Place.Home);
        _run.Stand(HomePoint(occupiedTile));
        transform.position = At(_run.Position);
        Land();
    }

    // auto cast (a proposal of the prompt): 4 insects in the radius, or an elite. what is between them and him doesn't matter, the
    // skill takes him to each of them
    private const int AutoCastInsects = 4;

    public override AutoCastPlan PlanAutoCast()
    {
        if (occupiedTile == null || SkillHeld || cannotTargetInsects) return default;
        int count = 0;
        bool elite = false;
        float score = 0f;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!Strikable(insect) || !InHisCircle(insect)) continue;
            count++;
            elite |= insect.CountsAsElite;
            score += AutoCastAim.Score(insect);
        }
        return count >= AutoCastInsects || elite ? AutoCastPlan.Now(score, ActivateSkill) : default;
    }

    // ---------- Plant Growth 5.1 and 5.2 ----------
    // Slip Away (Tommy, 2026-12-30: "instead of shared cover, do slip away", an idea of Claude's): when he evades an attack, the insect
    // that made it loses sight of him, turns away and walks on, so he can hit it from behind again. the next attack of his that ends
    // lets it notice him again. an attack he is in the middle of doesn't, it began before that (Claude's reading)
    private readonly HashSet<Insect> _slippedFrom = new HashSet<Insect>();

    protected override void OnEvaded(Entity attacker)
    {
        base.OnEvaded(attacker);
        if (attacker is not Insect insect || !SkillTreeManager.HasUnlock(this, SlipAwayUnlock)) return;
        if (_noticedBy.TryGetValue(insect, out NoticeEye eye))
        {
            if (eye != null) Destroy(eye.gameObject);
            // the one he holds is let go with it (HoldTarget)
            _noticedBy.Remove(insect);
        }
        if (_swing != null) _slippedFrom.Add(insect);
    }

    // Executioner: a hit of his that leaves an insect under a tenth of its Health finishes it, bosses aside
    private void OnAnyEntityHit(EntityEventData hit)
    {
        if (!ReferenceEquals(hit.source, this) || hit.target is not Insect insect || !insect.IsAlive) return;
        if (!insect.IsBoss && insect.health > 0f && insect.health <= insect.maxHealth * ExecutionerHealth
            && SkillTreeManager.HasUnlock(this, ExecutionerUnlock)) insect.Kill(this);
        else MarkForDeath(insect, hit);
    }

    // ---------- how he looks ----------
    // his idle plays on his Animator, and everything else is put over it here, after it: the strike, the leap, the landing and the run
    private const int LandPuff = 7, TeleportPuff = 5;
    // his body's middle over the ground: his Visual's height on the prefab, which puts his feet as low as the other plants' (Tommy,
    // 2026-12-29: "make them stand properly like the other plants")
    private const float BodyHeight = 0.2f;
    private float _shownHop, _trail, _runTime, _landedAt = -10f, _strikeUntil = -10f, _seen = 1f;
    private bool _posed;

    // his afterimages (Tommy, 2026-12-29: "afterimages of the leafranger himself", as he runs and "whenever he uses his skill"; the
    // dash of Lethal Strike leaves them too, Claude's pick): one every so many tiles he runs, closer together as he dashes at a
    // flyer, and one where he goes from to appear behind an insect
    private const float TrailEvery = 0.35f, DashTrailEvery = 0.2f;
    private int _imageFrame = -1;

    // where he dashes from, before he does (Tommy, 2026-12-29: "afterimages on the original position before the leaf assassin dashes.
    // just to show his original position, and that he's moving"). his body isn't drawn there yet, so it is put together here
    private void LeaveStart()
    {
        _trail = 0f;
        if (_body == null || LeafStats == null) return;
        LeafTrail.Leave(_body, NormalSpriteMaterial, DashPicture(LeafStats.dashStabFrames), _body.transform.position + Vector3.up * (_run.Hop - _shownHop),
            _faceRight, _place != Place.Cutting && Invisible ? InvisibleAlpha : 1f, _run.InAir ? _restOrder + 1 : _restOrder, true);
    }

    // where he blinks from he is seen dashing off toward the insect, up to the stab, while he is already behind it (LeafTrail.Dash):
    // for Lethal Strike and the first strike of Thousand Cuts, whose time stays as it is. after the others he fades out (FadeOut)
    private void DashOff(Insect insect)
    {
        if (_body == null || LeafStats == null) return;
        float across = insect.transform.position.x - transform.position.x;
        LeafTrail.Dash(_body, NormalSpriteMaterial, LeafStats.dashStabFrames, StabFrame - 1, _body.transform.position + Vector3.up * (_run.Hop - _shownHop),
            Mathf.Abs(across) > 0.05f ? across > 0f : _faceRight, _place != Place.Cutting && Invisible ? InvisibleAlpha : 1f, _run.InAir ? _restOrder + 1 : _restOrder);
    }

    // his body as it was last drawn. none while he is gone between two strikes, and one a frame at most
    private void LeaveImage()
    {
        if (_imageFrame == Time.frameCount || (_place == Place.Cutting && Faded)) return;
        _imageFrame = Time.frameCount;
        LeafTrail.Leave(_body, NormalSpriteMaterial);
    }

    private void Puff(Vector2 at, int leaves) => LeafPuff.Show(At(at), LeafStats != null ? LeafStats.leaf : null, _body, leaves);

    // his body is that much higher, his shadow stays on the ground
    private void DrawHop(float hop)
    {
        if (_body == null || _body.transform == transform || Mathf.Approximately(hop, _shownHop)) return;
        _body.transform.localPosition += Vector3.up * (hop - _shownHop);
        _shownHop = hop;
    }

    public override Vector3 BodyLift => base.BodyLift + Vector3.up * _shownHop;
    public override Transform BodyTransform => _body != null ? _body.transform : transform;
    // in the water he turns over at his shadow while he leaps
    public override float? GroundLine => _shownHop > 0.01f && _shadow != null ? _shadow.transform.localPosition.y : (float?)null;
    protected override bool BodyBusy => _place != Place.Home;

    private void LateUpdate()
    {
        if (_body == null || occupiedTile == null) return;
        Sprite pose = Pose();
        if (pose != null) _body.sprite = pose;
        // his Animator draws the next frame of his idle by itself
        else if (_posed && (bodyAnimator == null || bodyAnimator.runtimeAnimatorController == null)) _body.sprite = _restSprite;
        _posed = pose != null;
        // in the air he passes over the other plants
        int order = _run.InAir ? _restOrder + 1 : _restOrder;
        if (_body.sortingOrder != order) _body.sortingOrder = order;
        if (_ran || _run.InAir || _dash != null || Time.time < _strikeUntil) _body.flipX = _faceRight;
        KeepShadowUnderHim();
        // in Thousand Cuts he is there for each strike, and between two only the player who has him selected sees a little of him
        SetSeen(_place == Place.Cutting ? _dash != null ? 1f : IsSelected ? CuttingAlpha : 0f : Invisible ? InvisibleAlpha : 1f);
        // now that he is posed where he is
        if (_trail >= (_dash != null && _place != Place.Cutting ? DashTrailEvery : TrailEvery)) { _trail = 0f; LeaveImage(); }
        SyncOutline();
        KeepCircleOnTile();
    }

    // his shadow is under his feet, which are drawn toward his back, so it changes sides as he turns (Tommy, 2026-12-29: "fix the
    // shadow, such that its properly centered with his body"). the prefab has it where it is while he looks left, as he is drawn
    private float _shadowSide;

    private void KeepShadowUnderHim()
    {
        if (_shadow == null) return;
        Vector3 at = _shadow.transform.localPosition;
        float x = _body.flipX ? -_shadowSide : _shadowSide;
        if (Mathf.Abs(at.x - x) < 0.0001f) return;
        at.x = x;
        _shadow.transform.localPosition = at;
    }

    private float InvisibleAlpha => LeafStats?.invisibleAlpha ?? 0.5f;
    private float CuttingAlpha => LeafStats?.cuttingAlpha ?? 0.2f;

    private int _restOrder;

    private Sprite Pose()
    {
        LeafAssassinData look = LeafStats;
        if (look == null) return null;
        if (_dash != null) return DashPicture(look.dashStabFrames);
        if (Time.time < _strikeUntil) return look.strikePose;
        if (_run.InAir)
        {
            // he takes off, then stays in the air. a short leap has a quicker take off, so there is always some of both
            float each = Mathf.Min(look.takeOffFrameSeconds, _run.AirLength * 0.15f);
            int count = look.takeOffFrames != null ? look.takeOffFrames.Length : 0;
            if (_run.AirTime < each * count) return look.takeOffFrames[Mathf.Clamp((int)(_run.AirTime / Mathf.Max(0.001f, each)), 0, count - 1)];
            return Loop(look.airFrames, look.airFrameSeconds, _run.AirTime - each * count);
        }
        float since = Time.time - _landedAt;
        // running on after a leap he shows only its first frame, standing he comes to his feet
        if (_ran) return since < FrameSeconds(look, 0) ? First(look.landFrames) : Loop(look.runFrames, look.runFrameSeconds, _runTime);
        if (look.landFrames != null)
            for (int i = 0; i < look.landFrames.Length; i++)
            {
                float lasts = FrameSeconds(look, i);
                if (since < lasts) return look.landFrames[i];
                since -= lasts;
            }
        return look.crouchesAtHome && _place == Place.Home ? look.crouchPose : null;
    }

    private static float FrameSeconds(LeafAssassinData look, int frame) =>
        look.landFrameSeconds != null && frame < look.landFrameSeconds.Length ? look.landFrameSeconds[frame] : 0.09f;

    private static Sprite First(Sprite[] frames) => frames != null && frames.Length > 0 ? frames[0] : null;

    private static Sprite Loop(Sprite[] frames, float each, float at) =>
        frames == null || frames.Length == 0 ? null : frames[(int)(Mathf.Max(0f, at) / Mathf.Max(0.01f, each)) % frames.Length];

    // how much of him is drawn. faded he has no selection outline, which would show through him, only his green line
    private bool Faded => _seen < 0.99f;

    private void SetSeen(float seen)
    {
        if (_body == null) return;
        Color colour = _body.color;
        if (!Mathf.Approximately(colour.a, seen)) { colour.a = seen; _body.color = colour; }
        if (_shadow != null && _shadow.enabled != seen > 0.3f) _shadow.enabled = seen > 0.3f;
        if (Mathf.Approximately(_seen, seen)) return;
        _seen = seen;
        if (Faded) DropHighlight();
        else if (IsSelected) SetHighlight(Color.white);
    }

    public override void SetHighlight(Color color)
    {
        if (Faded) DropHighlight();
        else base.SetHighlight(color);
    }

    public override void ShowMerge(Color color, float pulse)
    {
        if (Faded) DropHighlight();
        else base.ShowMerge(color, pulse);
    }

    // no bars while he can't be hurt, and beside another plant only while he is the one selected, or they would lie on that one's
    // (Claude's pick)
    protected override bool WidgetHidden =>
        Untouchable || (_place == Place.Home && !IsSelected && occupiedTile != null && occupiedTile.isOccupied);

    // his circle stays round his tile wherever he is
    public override bool ShowDarkCircle => false;

    private void KeepCircleOnTile()
    {
        if (RangeCircle == null) return;
        Vector3 at = occupiedTile.transform.position;
        at.z = RangeCircle.position.z;
        if (RangeCircle.position != at) RangeCircle.position = at;
    }

    // ---------- texts ----------
    public override string GetName() => TitleName("green");

    public override string GetDescription() =>
        "A silent assassin who hides beside other plants, then slips onto the path to strike insects that never see him coming.";

    public override string GetPath1Name() => "Attack";
    public override string GetPath2Name() => "Special";
    public override string GetPath3Name() => "Skill";

    private string InColour(string text) => $"<color={PlantData.ElementalColor(elementalType)}><b>{text}</b></color>";
    private static string Green(string text) => $"<color=green><b>{text}</b></color>";
    private static string LevelLine(int level, int effective) =>
        $"Level: [{Green($"{level}/{pathLevelCap}")}] {Green($"(+{effective - level})")}\n\n";

    public override string GetAttackDescription() => AttackText(false);

    private string AttackText(bool details)
    {
        float first = LeafStats?.behindDamage ?? 1.2f, each = LeafStats?.path1BehindDamagePerLevel ?? 0.2f;
        string damage = InColour(details ? $"[{StrikeShare * 100f:F0}% Attack Damage]" : $"{attackDamage * StrikeShare:F0}");
        string behind = Green(details ? $"[({first * 100f:F0}%) + ({each * 100f:F0}%/Lvl.)]" : $"{BehindDamage * 100f:F0}%");
        return $"Strikes his target twice with his leaf blades, dealing {damage} {PlantData.DamageTypeLabel(damageType)} with each strike.\n\n" +
               $"Attacks from behind deal {behind} damage.";
    }

    public override string GetPath1Description(bool details = false)
    {
        float damage = LeafStats?.path1AttackDamagePerLevel ?? 4f, speed = LeafStats?.path1AttackSpeedPerLevel ?? 0.05f;
        float behind = LeafStats?.path1BehindDamagePerLevel ?? 0.2f, range = LeafStats?.path1AttackRangePerLevel ?? 0.2f;
        return $"Attack:\n\n{AttackText(details)}\n\n{UpgradesBreak}" +
               $"Increase {Green("Base Attack Damage")} by {Green($"{damage:0.#}")} per level. [{Green($"+{damage * effectivePath1Level:0.#}")}]\n\n" +
               $"Increase {Green("Base Attack Speed")} by {Green($"{speed:F2}")} per level. [{Green($"+{speed * effectivePath1Level:F2}")}]\n\n" +
               $"Increase {Green("Base Attack Range")} by {Green($"{range:0.##}")} per level. [{Green($"+{range * effectivePath1Level:0.##}")}]\n\n" +
               $"Increase <color=#FFD700><b>Critical Chance</b></color> by {Green($"{CritPerLevel * 100f:0.#}%")} per level, doubled while he is in darkness. [{Green($"+{CritPerLevel * effectivePath1Level * 100f:0.#}%")}]\n\n" +
               $"Increase damage from behind by {Green($"{behind * 100f:F0}%")} per level. [{Green($"+{behind * effectivePath1Level * 100f:F0}%")}]\n\n" +
               $"{Level5Section(path1Level, $"Kills and assists turn him {Green("Invisible")} for {Green($"{InvisibleSeconds:0.#}")} seconds. No insect sees or targets him while it lasts.")}\n\n" +
               LevelLine(path1Level, effectivePath1Level) + ShiftHint(details);
    }

    public override string GetPassiveDescription() => PassiveText(false);

    private string PassiveText(bool details)
    {
        LeafAssassinData look = LeafStats;
        string Share(float now, float start, float each) =>
            Green(details ? $"[({start * 100f:F0}%) + ({each * 100f:F0}%/Lvl.)]" : $"{now * 100f:F0}%");
        // without what an attack from behind adds, which it still does (Tommy, 2026-12-29: "in the passive description, remove the
        // modifier from the backstab, but keep the mechanic")
        string damage = InColour(details
            ? $"[(({(look?.lethalDamage ?? 1.5f) * 100f:F0}%) + ({(look?.path2LethalDamagePerLevel ?? 0.2f) * 100f:F0}%/Lvl.)) Attack Damage]"
            : $"{attackDamage * LethalDamage:F0}");
        return $"Can share a tile with another plant.\n\n" +
               $"Leaves his tile to fight insects on the ground within {Green($"{attackRange:0.#}")} tiles of it. An insect does not see him until he attacks it, and only those that see him can attack him. The one he is fighting stops to fight back once it sees him.\n\n" +
               $"Gains {Share(PassiveEvasion, look?.passiveEvasion ?? 0.12f, look?.path2EvasionPerLevel ?? 0.02f)} {Green("Evasion")} and " +
               $"{Share(PassiveStealth, look?.passiveStealth ?? 0.12f, look?.path2StealthPerLevel ?? 0.02f)} {Green("Stealth")}, the chance to stay unseen after he attacks. Both are doubled while he is in darkness.\n\n" +
               $"{Green("Lethal Strike:")} every {Green(details ? $"[({data?.basePassiveCooldown ?? 10f:0.#}) - ({LethalCooldownPerLevel:0.#}/Lvl.)]" : $"{passiveCooldown:0.#}")} seconds, teleports behind the strongest flying insect within {Green($"{LethalRange:0.#}")} tiles, " +
               $"dealing {damage} {PlantData.DamageTypeLabel(damageType)} as an attack from behind, and grounds it for {Green($"{LethalGroundSeconds:0.#}")} seconds. Carriers drop the insect they are carrying.";
    }

    public override string GetPath2Description(bool details = false)
    {
        float evade = LeafStats?.path2EvasionPerLevel ?? 0.02f, hide = LeafStats?.path2StealthPerLevel ?? 0.02f;
        float lethal = LeafStats?.path2LethalDamagePerLevel ?? 0.2f;
        return $"Special:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase {Green("Evasion")} by {Green($"{evade * 100f:F0}%")} per level. [{Green($"+{evade * effectivePath2Level * 100f:F0}%")}]\n\n" +
               $"Increase {Green("Stealth")} by {Green($"{hide * 100f:F0}%")} per level. [{Green($"+{hide * effectivePath2Level * 100f:F0}%")}]\n\n" +
               $"Increase {Green("Lethal Strike")} damage by {Green($"{lethal * 100f:F0}%")} of Attack Damage per level. [{Green($"+{lethal * effectivePath2Level * 100f:F0}%")}]\n\n" +
               $"Reduce {Green("Lethal Strike")} cooldown by {Green($"{LethalCooldownPerLevel:0.##}s")} per level. [{Green($"-{LethalCooldownPerLevel * effectivePath2Level:0.##}s")}]\n\n" +
               $"{Level5Section(path2Level, $"A {Green("Lethal Strike")} that kills, by its hit or by the fall, is ready again at once.")}\n\n" +
               LevelLine(path2Level, effectivePath2Level) + ShiftHint(details);
    }

    public override string GetSkillDesription() => SkillText(false);

    private string SkillText(bool details)
    {
        string lasts = Green(details ? $"[({data?.baseSkillDuration ?? 3f:0.#}) + ({CutSecondsPerLevel:0.#}/Lvl.)]s" : $"{skillDuration:0.#}s");
        string damage = InColour(details ? $"[(({(LeafStats?.cutDamage ?? 1f) * 100f:F0}%) + ({CutDamagePerLevel * 100f:F0}%/Lvl.)) Attack Damage]" : $"{attackDamage * CutDamage:F0}");
        string wait = Green(details ? $"[({LeafStats?.relocateCooldown ?? 30f:0.#}) - ({MoveCooldownPerLevel:0.#}/Lvl.)]" : $"{RelocateCooldown:0.#}");
        return $"Gains {Green("Thousand Cuts")} for {lasts}. During it he vanishes and strikes every {Green($"{CutInterval:0.###}s")}. Before each strike he teleports to a random insect within {Green($"{attackRange:0.#}")} tiles of his tile, flying or not, " +
               $"and deals {damage} {PlantData.DamageTypeLabel(damageType)}.\n\n" +
               "Nothing can target or hurt him until he is back on his tile.\n\n" +
               $"With no insect within reach he waits on his tile for the next one. When {Green("Thousand Cuts")} ends, he goes back to his normal attacks.\n\n" +
               $"{Green("Move:")} can be sent to another tile every {wait} seconds.";
    }

    public override string GetPath3Description(bool details = false)
    {
        return $"Skill:\n\n{SkillText(details)}\n\n{UpgradesBreak}" +
               $"Increase damage by {Green($"{CutDamagePerLevel * 100f:F0}%")} of Attack Damage per level. [{Green($"+{CutDamagePerLevel * effectivePath3Level * 100f:F0}%")}]\n\n" +
               $"Increase {Green("Skill Duration")} by {Green($"{CutSecondsPerLevel:0.##}s")} per level. [{Green($"+{CutSecondsPerLevel * effectivePath3Level:0.##}s")}]\n\n" +
               $"Reduce {Green("Move")} cooldown by {Green($"{MoveCooldownPerLevel:0.##}s")} per level. [{Green($"-{MoveCooldownPerLevel * effectivePath3Level:0.##}s")}]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Scoring a kill allows the {DisplayName} to strike {Green($"{StrikesPerKill}")} times more.\n\nAll strikes are considered backstabs.")}\n\n" +
               LevelLine(path3Level, effectivePath3Level) + ShiftHint(details);
    }
}
