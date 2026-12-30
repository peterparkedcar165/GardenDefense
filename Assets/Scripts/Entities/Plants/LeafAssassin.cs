using UnityEngine;
using System.Collections.Generic;

// the Leaf Assassin (Tommy, 2026-12-29, GD - Leaf Assassin Prompt), being built from the Leaf Ranger a section at a time
public class LeafAssassin : Aura
{
    private LeafAssassinData LeafStats => data as LeafAssassinData;

    public const string InstantSkillUnlock    = "leafassassin_instant_skill";

    // ---------- his numbers ----------
    private float RelocateCooldown => LeafStats?.relocateCooldown ?? 30f;
    private float RelocateSpeed    => LeafStats?.relocateSpeed ?? 9f;
    // the insects within this many tiles of his tile are his to fight, and his range circle shows them
    public float CoverRange        => LeafStats?.coverRange ?? 3f;
    private float PathSpeed        => LeafStats?.pathSpeed ?? 4f;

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
        if (shadow != null) _shadow = shadow.GetComponent<SpriteRenderer>();
        SetPlace(Place.Home);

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
        }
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
        PickTarget();
        if (_target != null) SetPlace(Place.Out);
    }

    private void RunToNewTile(float dt)
    {
        if (Run(HomePoint(_goingTo), RelocateSpeed, dt)) Arrive();
    }

    // goes on toward a point, leaping over what is in the way, with the green trail behind him. true once he stands there
    private bool Run(Vector2 goal, float speed, float dt)
    {
        Vector2 before = transform.position;
        bool there = _run.Step(goal, speed, dt, occupiedTile, _goingTo);
        transform.position = At(_run.Position);
        _ran = _run.Ran;
        if (_run.Landed) Land();
        if (Mathf.Abs(_run.Heading.x) > 0.1f) _faceRight = _run.Heading.x > 0f;
        _trail += Vector2.Distance(before, transform.position);
        if (_trail >= TrailEvery) { _trail = 0f; LeafTrail.Leave(_body); }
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
    protected override GameObject GetHighlightTarget() => _target != null ? _target.gameObject : null;
    // he goes to the insect, so nothing in between hides it from him
    public override bool NeedsLineOfSight => false;
    // the walkers, and a flyer once it is grounded, high ground or low: he goes there
    public override bool IsValidFlightTarget(Insect insect) => !insect.isFlying;

    // his reach is his tile's surroundings, wherever he is himself right now
    private bool _inReachOnly;
    protected override bool IsWithinAttackRange(Insect insect, float distance)
    {
        if (occupiedTile == null || TwinExcluded(insect)) return false;
        if (_inReachOnly && Vector2.Distance(transform.position, insect.GetApproachPoint(transform.position)) > attackRange) return false;
        return insect.SeenDistance(Vector2.Distance(occupiedTile.transform.position, insect.transform.position)) <= CoverRange;
    }

    // an insect of the wave that a strike of his can land on
    private static bool Strikable(Insect insect) =>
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
        Vector2 ahead = Heading(_target);
        _side = (Mathf.Abs(ahead.x) >= Mathf.Abs(ahead.y) ? new Vector2(-Mathf.Sign(ahead.x), 0f) : new Vector2(0f, -Mathf.Sign(ahead.y))) * StandOff;
        // no room there: the other side, or right on it
        if (LeapRun.Shut(Tile.At((Vector2)_target.transform.position + _side), occupiedTile)) _side = -_side;
        if (LeapRun.Shut(Tile.At((Vector2)_target.transform.position + _side), occupiedTile)) _side = Vector2.zero;
    }

    // the way an insect goes, or the way it looks when it doesn't
    private static Vector2 Heading(Insect insect)
    {
        Vector2 ahead = (Vector2)insect.PointAheadOnPath(0.5f) - (Vector2)insect.transform.position;
        if (ahead.sqrMagnitude > 0.0001f) return ahead.normalized;
        SpriteRenderer drawn = insect.MainRenderer;
        return drawn != null && drawn.flipX ? Vector2.right : Vector2.left;
    }

    private void FightOnThePath(float dt, bool held)
    {
        if (held && !_run.InAir) return;
        if (!_run.InAir)
        {
            PickTarget();
        }
        // nothing to fight: home
        if (_target == null)
        {
            if (Run(HomePoint(occupiedTile), PathSpeed, dt)) SetPlace(Place.Home);
            return;
        }
        if (!_closing && Vector2.Distance(transform.position, _target.GetApproachPoint(transform.position)) > attackRange * KeepUp) CloseIn();
        if (_closing || _run.InAir)
        {
            if (Run((Vector2)_target.transform.position + _side, PathSpeed, dt)) _closing = false;
            return;
        }
    }

    // ---------- who sees him (a proposal of the prompt) ----------
    // an insect doesn't see him until he has attacked it: each attack of his, both strikes together, makes it notice him, unless his
    // Stealth hides him again. only one that has noticed him can target him, while he is out, by the insect's own aggressivity
    // (Insect.CanReachPlant). the small eye over it shows it
    private readonly Dictionary<Insect, NoticeEye> _noticedBy = new Dictionary<Insect, NoticeEye>();
    private readonly List<Insect> _gone = new List<Insect>();

    public bool Invisible => HasEffect<InvisibleEffect>();
    private bool SeenBy(Insect insect) => insect != null && _noticedBy.ContainsKey(insect) && !Invisible;
    public override bool CanBeTargetedBy(Insect insect) => _place == Place.Out && SeenBy(insect);

    private void GetNoticedBy(Insect insect)
    {
        if (insect == null || !insect.IsAlive || Invisible || _noticedBy.ContainsKey(insect)) return;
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

    // ---------- how he looks ----------
    // his idle plays on his Animator, and everything else is put over it here, after it: the strike, the leap, the landing and the run
    private const int LandPuff = 7, TeleportPuff = 5;
    private const float TrailEvery = 0.35f, BodyHeight = 0.15f;
    private float _shownHop, _trail, _landedAt = -10f, _strikeUntil = -10f, _seen = 1f;
    private bool _posed;

    private void Puff(Vector2 at, int leaves) => LeafPuff.Show(At(at), LeafStats != null ? LeafStats.leaf : null, _body, leaves);

    // his body is that much higher, his shadow stays on the ground
    private void DrawHop(float hop)
    {
        if (_body == null || _body.transform == transform || Mathf.Approximately(hop, _shownHop)) return;
        _body.transform.localPosition += Vector3.up * (hop - _shownHop);
        _shownHop = hop;
    }

    public override Vector3 BodyLift => Vector3.up * _shownHop;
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
        if (_ran || _run.InAir || Time.time < _strikeUntil) _body.flipX = _faceRight;
        SetSeen(Invisible ? InvisibleAlpha : 1f);
        SyncOutline();
        KeepCircleOnTile();
    }

    private float InvisibleAlpha => LeafStats?.invisibleAlpha ?? 0.35f;

    private int _restOrder;

    private Sprite Pose()
    {
        LeafAssassinData look = LeafStats;
        if (look == null) return null;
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
        if (_ran) return since < FrameSeconds(look, 0) ? First(look.landFrames) : look.runPose;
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

    // no bars while he can't be hurt, and beside another plant only while he is the one selected, or they would lie on that one's
    // (Claude's pick)
    protected override bool WidgetHidden =>
        Untouchable || (_place == Place.Home && !IsSelected && occupiedTile != null && occupiedTile.isOccupied);

    // his circle shows the tiles he covers, round his tile wherever he is
    protected override float ShownRange => CoverRange;
    public override float PreviewAttackRange(bool onHighground) => CoverRange;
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
}
