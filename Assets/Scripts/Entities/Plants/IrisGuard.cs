using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

// WALKING TO A PLANT AND GUARDING IT (Tommy, 2026-12-30, GD - Iris Paladin Prompt). she is planted on a tile of her own and can be
// moved to a plant on the same ground level inside her Attack Range; she can't jump, so she walks up to that plant's tile and shares
// it (Tile.sharer). there she steps in between the plant and the enemy and pushes the plant slightly aside. under 15% Health she
// goes back to her own tile, where she regenerates faster. her own tile stays hers all the while (Tile.keptFor). the numbers are in
// IrisData, proposals of the prompt but for the ones Tommy gave
public partial class Iris
{
    private enum Place { Home, Walking, Guarding }
    private Place _place;

    // the plant she guards or is on her way to, and its tile. null at home and on her way back
    private Plant _ward;
    private Tile _wardTile;
    // the ground under her while she walks
    private Tile _ground;

    private bool _resting;
    // where the plant stood that she was with when it was gone or she left to rest. she goes back once a plant stands there, the same
    // one, revived, or another (Tommy, 2026-12-31: "if the protected plant dies and is revived, make it so that the iris saves it, so
    // she would go back to it. also if another plant is placed on top, should do the same"). however it went, uprooted and moved too, and
    // until she is sent somewhere else (Claude's readings)
    private Tile _backTo;

    private Collider2D _ownCollider;
    private int _restOrder;
    private Material _restMaterial;

    // the plant she shields right now, null while she is on her way or at home
    public Plant Ward => _place == Place.Guarding && !WardGone ? _ward : null;
    private bool WardGone => _ward == null || !_ward.IsAlive || _ward.occupiedTile != _wardTile;

    private void WakeGuard()
    {
        _ownCollider = GetComponent<Collider2D>();
        if (MainRenderer == null) return;
        _restOrder = MainRenderer.sortingOrder;
        _restMaterial = MainRenderer.sharedMaterial;
    }

    // ---------- her place on the tiles ----------
    public override Tile StandsOn => _place == Place.Home ? occupiedTile : _place == Place.Guarding ? _wardTile : _ground;
    protected override Tile ClickTile => _place == Place.Home ? occupiedTile : null;

    // her range is where she can pick a plant: anywhere in it she can walk to, round cliffs and obstacles alike (Tommy, 2026-12-31:
    // "make it so that the iris can walk through grass if there are no obstacles to find a target that far and behind some
    // obstacles"). what she can't walk on shows red on her circle (WalkShape). measured from her own tile wherever she is
    public override bool WalksItsRange => true;
    protected override Tile WalksFrom => occupiedTile;
    protected override Vector2 SightMiddle => occupiedTile != null ? (Vector2)occupiedTile.transform.position : base.SightMiddle;
    protected override bool SightFromHigh => occupiedTile != null ? occupiedTile.isHighground : base.SightFromHigh;

    // while she guards, insects go for the plant and not for her (Tommy, 2027-01-01: "make it so that an iris can never be single
    // targetted if she is protecting, the target is always the plant that is protected")
    public override bool CanBeTargetedBy(Insect insect) => _place != Place.Guarding;

    // who is meant by one aimed at: for an Iris who protects a plant, that plant, whoever went for her before she stood beside it, a
    // taunt of hers too. whatever keeps hold of a target or has a shot on its way to one asks here. everyone else is meant as they are
    public static T InPlaceOf<T>(T aimedAt) where T : class =>
        aimedAt is Iris iris && iris != null && iris.Ward is T ward ? ward : aimedAt;

    // and what hits an area hits the plant, of which she takes her part, and not her a second time (a proposal of the prompt)
    public override bool Damage(float damageDealt, DamageType damageType, ElementalType elementalType, Entity source, bool canCrit, DamageTag[] damageTag, bool forceCrit = false, float? onHitEffectivenessOverride = null, Insect striker = null)
    {
        if (Ward != null && source is Insect && !Has(damageTag, DamageTag.DoT) && !Has(damageTag, DamageTag.Redirected))
        {
            if (Has(damageTag, DamageTag.AoE)) return false;
            // an attack on her alone that got here all the same is one on the plant
            if (Has(damageTag, DamageTag.Attack))
                return Ward.Damage(damageDealt, damageType, elementalType, source, canCrit, damageTag, forceCrit, onHitEffectivenessOverride, striker);
        }
        return base.Damage(damageDealt, damageType, elementalType, source, canCrit, damageTag, forceCrit, onHitEffectivenessOverride, striker);
    }

    private static bool Has(DamageTag[] tags, DamageTag tag) => tags != null && System.Array.IndexOf(tags, tag) >= 0;

    protected override void LeaveTile()
    {
        LetGo();
        _backTo = null;
        if (occupiedTile != null) occupiedTile.keptFor = null;
        base.LeaveTile();
    }

    private void SetPlace(Place place)
    {
        bool wasHome = _place == Place.Home;
        _place = place;
        bool home = place == Place.Home;
        if (wasHome != home && occupiedTile != null)
        {
            occupiedTile.keptFor = home ? null : this;
            if (occupiedTile.TryGetComponent(out Collider2D tileCollider)) tileCollider.enabled = !home;
            // the pointer leaving a collider that goes off no longer finds her
            if (home) SetCarryHover(false);
        }
        // beside a plant the clicks over the tile are the plant's, and those on her own body hers (UpdateClickSpot)
        if (_ownCollider != null) _ownCollider.enabled = place != Place.Guarding;
        if (place != Place.Guarding && MainRenderer != null) MainRenderer.sortingOrder = _restOrder;
        // on her way she passes over free tiles, which take clicks too: a hair nearer to the camera, so one on her is hers
        if (occupiedTile != null)
        {
            Vector3 at = transform.position;
            at.z = occupiedTile.transform.position.z - (place == Place.Walking ? 0.01f : 0f);
            transform.position = at;
        }
        SortUnderTrees();
        SetGroundShadow();
    }

    // gives up the plant she is with: her place on its tile is free and it slides back
    private void LetGo()
    {
        if (_wardTile != null && _wardTile.sharer == this) _wardTile.sharer = null;
        if (_ward != null) _ward.PushAside(Vector2.zero, SlideSeconds);
        _ward = null;
        _wardTile = null;
        GiveArmor();
    }

    // ---------- Move ----------
    // no cooldown on it (Tommy, 2026-12-31). a new tile of her own by the Transplant fertilizer still waits the fertilizer's, from this
    // time on (Claude's reading)
    private float _replantAt;
    public override bool MovesItself => true;
    public override bool MovesToPlants => true;
    public override bool TransplantReady => base.TransplantReady && !_resting;
    public override string MovePrompt => "Pick a plant";
    // (Tommy, 2027-01-01: "for the iris, instead of "Move" button, do "Protect" and make the button blue")
    public override string MoveWord => "Protect";
    public override PixelButton.Tint MoveTint => PixelButton.Tint.Blue;
    public override string MoveHeld => _resting ? "Resting" : null;

    // a plant inside her Attack Range, measured from her own tile wherever she is, that she can walk to, however long the way round is
    // (Claude's reading), and that nobody stands beside yet. so never one on ground of another height. her own tile calls her back.
    // with the Transplant fertilizer a free tile too, which becomes hers
    public override bool CanMoveTo(Tile tile)
    {
        if (tile == null || occupiedTile == null) return false;
        if (tile == occupiedTile) return _wardTile != null;
        if (CanGuard(Plant.GetPlantOnTile(tile)))
        {
            GroundWalk.Flood(Underfoot);
            return GroundWalk.Reached(tile);
        }
        return TransplantFertilizerEffect.IsActive && Time.time >= _replantAt && HasRoomOn(tile);
    }

    private bool HasRoomOn(Tile tile) => tile.HasRoomFor(this);

    // all of it but the way there. the Leaf Assassin and another Iris are never guarded, and one of them beside a plant is enough
    private bool CanGuard(Plant plant)
    {
        if (plant == null || plant == this || !plant.IsAlive || plant.SharesTile || plant is Iris || plant.occupiedTile == null) return false;
        if (plant.occupiedTile.sharer != null) return false;
        return Vector2.Distance(occupiedTile.transform.position, plant.occupiedTile.transform.position) <= attackRange + 0.001f
            && GroundWalk.LevelOf(plant.occupiedTile) == GroundWalk.LevelOf(occupiedTile);
    }

    public override void TriggerTransplant(Tile destination)
    {
        if (!TransplantReady || !CanMoveTo(destination)) return;
        _backTo = null;
        if (destination == occupiedTile)
        {
            LetGo();
            SetOut();
        }
        else if (destination.isOccupied) GoTo(Plant.GetPlantOnTile(destination));
        else
        {
            base.TriggerTransplant(destination);
            _replantAt = Time.time + TransplantFertilizerEffect.CooldownSeconds;
            // on her new tile at once, as every plant the fertilizer moves
            _place = Place.Home;
            if (_ownCollider != null) _ownCollider.enabled = true;
            if (MainRenderer != null) MainRenderer.sortingOrder = _restOrder;
            SetCarryHover(false);
            SortUnderTrees();
            SetGroundShadow();
        }
        transplantCooldownTimer = IrisStats?.moveCooldown ?? 0f;
    }

    private void GoTo(Plant plant)
    {
        LetGo();
        _ward = plant;
        _wardTile = plant.occupiedTile;
        _wardTile.sharer = this;
        SetOut();
    }

    // ---------- the way ----------
    // the places she walks to one after the other, straight from each to the next (WalkRoute)
    private readonly List<Vector2> _route = new List<Vector2>();
    private int _step;
    // where she was when she set out, on which tile, and how long the way was then
    private Vector2 _setOutFrom;
    private Tile _setOutOn;
    private float _wayLength, _nextWayLook;

    private Tile Goal => _wardTile != null ? _wardTile : occupiedTile;

    // the tile she stands on. on her way her feet say it, her middle can already be over the next one
    private Tile Underfoot => _place == Place.Walking ? GroundUnder(transform.position) : StandsOn != null ? StandsOn : occupiedTile;

    private Tile GroundUnder(Vector2 at)
    {
        Tile under = Tile.At(at + Vector2.down * WalkRoute.FeetDown);
        if (under != null && !GroundWalk.Closed(under, GroundWalk.LevelOf(occupiedTile))) return under;
        Tile over = Tile.At(at);
        return over != null ? over : occupiedTile;
    }

    // to the plant, or home. a plant she can no longer reach she gives up. home she always gets: with no way left she goes straight
    // (Claude's pick)
    private void SetOut()
    {
        Tile ground = Underfoot;
        Vector2 from = transform.position;
        if (_wardTile != null && !WalkRoute.Find(from, ground, _wardTile, StandOut, occupiedTile, _route)) LetGo();
        if (_wardTile == null && !WalkRoute.Find(from, ground, occupiedTile, 0f, occupiedTile, _route)) _route.Add(occupiedTile.transform.position);
        _step = 0;
        _setOutFrom = from;
        _setOutOn = ground;
        _wayLength = WalkRoute.Length(from, _route, ground, Goal, occupiedTile);
        _nextWayLook = Time.time + WayLook;
        _ground = ground;
        SetPlace(Place.Walking);
    }

    // how often she looks whether something was put in her way or taken out of it, in seconds
    private const float WayLook = 0.25f;

    private void Walk(float dt)
    {
        if (Time.time >= _nextWayLook)
        {
            _nextWayLook = Time.time + WayLook;
            if (Mathf.Abs(WalkRoute.Length(_setOutFrom, _route, _setOutOn, Goal, occupiedTile) - _wayLength) > 0.01f) SetOut();
        }
        Vector2 at = transform.position;
        float left = MovementSpeed * dt;
        while (left > 0f && _step < _route.Count)
        {
            Vector2 to = _route[_step];
            float far = Vector2.Distance(at, to);
            if (far > 0.0001f) _heading = (to - at) / far;
            if (far > left) { at += _heading * left; break; }
            at = to;
            left -= far;
            _step++;
        }
        PutAt(at);
        if (_step >= _route.Count) Arrive();
    }

    private void PutAt(Vector2 at)
    {
        transform.position = new Vector3(at.x, at.y, transform.position.z);
        if (_place != Place.Walking) return;
        Tile under = GroundUnder(at);
        if (under == _ground) return;
        _ground = under;
        SortUnderTrees();
        SetGroundShadow();
    }

    private void Arrive()
    {
        if (_wardTile == null)
        {
            transform.position = occupiedTile.transform.position;
            SetPlace(Place.Home);
            return;
        }
        Vector2 side = (Vector2)transform.position - (Vector2)_wardTile.transform.position;
        _angle = _side = side.sqrMagnitude > 0.0001f ? Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg : 180f;
        _angleSpeed = 0f;
        GoRoundTo(FirmSide(_angle));
        _arrived = true;
        SetPlace(Place.Guarding);
    }

    // ---------- in between ----------
    // where she stands round the plant, in degrees, where she is going to stand, and the same counted on from _angle the way she goes
    // round, which can be over half a turn
    private float _angle, _side, _goal, _angleSpeed;
    private bool _arrived;

    private float SlideSeconds => IrisStats?.guardSlideSeconds ?? 0.2f;
    private float PushedAside => IrisStats?.guardPushAside ?? 0.12f;
    // a plant that can't be pushed (the Waterlily, drawn on her own place) leaves her to step out as much further (Claude's pick)
    private float StandOut => (IrisStats?.guardStepIn ?? 0.25f) + (_ward != null && !_ward.CanBePushed ? PushedAside : 0f);

    // seconds she takes to get going and to stop, about, as she walks round the plant
    private const float WalkEase = 0.1f;
    // this near to her place, in tiles, she is there
    private const float NearlyThere = 0.02f;

    private const float FeetDown = WalkRoute.FeetDown, FeetAside = WalkRoute.FeetAside;

    // whether she would stand on firm ground that far from the middle of the plant's tile: on that tile or on ground she can walk on, not
    // on an obstacle, in water or over a cliff's edge (Tommy, 2026-12-31: "make sure that she doesn't walk around and step on obstacles
    // or fall off cliffs")
    private bool HasFooting(Vector2 off)
    {
        Vector2 feet = (Vector2)_wardTile.transform.position + off + Vector2.down * FeetDown;
        int level = GroundWalk.LevelOf(_wardTile);
        for (int side = -1; side <= 1; side++)
        {
            Tile under = Tile.At(feet + Vector2.right * (side * FeetAside));
            if (under != _wardTile && GroundWalk.Closed(under, level)) return false;
        }
        return true;
    }

    // the side nearest to the one she wants where she has footing. above the plant she always has, her feet are on its tile there. of two
    // about as near she takes the one she is at, so an insect behind a cliff doesn't send her to and fro (Claude's pick)
    private float FirmSide(float wanted)
    {
        if (HasFooting(Toward(wanted) * StandOut)) return wanted;
        float best = 90f, least = float.MaxValue;
        for (float a = -180f; a < 180f; a += 5f)
        {
            if (!HasFooting(Toward(a) * StandOut)) continue;
            float cost = Mathf.Abs(Mathf.DeltaAngle(wanted, a)) + 0.25f * Mathf.Abs(Mathf.DeltaAngle(_side, a));
            if (cost < least) { best = a; least = cost; }
        }
        return best;
    }

    private bool FirmRound(float way)
    {
        for (float a = 5f; a < Mathf.Abs(way); a += 5f)
            if (!HasFooting(Toward(_angle + Mathf.Sign(way) * a) * StandOut)) return false;
        return true;
    }

    // the shorter way round, or the longer one where only that has footing all along
    private void GoRoundTo(float side)
    {
        _side = side;
        _angle = Mathf.DeltaAngle(0f, _angle);
        float way = Mathf.DeltaAngle(_angle, side), other = way > 0f ? way - 360f : way + 360f;
        if (!FirmRound(way) && FirmRound(other)) way = other;
        _goal = _angle + way;
        // one heading for the whole walk, so she doesn't change from walking forward to back halfway round
        Vector2 along = Toward(_side) - Toward(_angle);
        if (along.sqrMagnitude > 0.0001f) _heading = along.normalized;
    }

    // with no footing all the way on either side she squeezes past close to the plant, her feet on its own tile
    private Vector2 KeepFooting(Vector2 off)
    {
        if (HasFooting(off)) return off;
        Vector2 aside = new Vector2(Mathf.Clamp(off.x, FeetAside - 0.5f, 0.5f - FeetAside), off.y);
        Vector2 up = new Vector2(off.x, Mathf.Max(off.y, FeetDown - 0.5f));
        bool a = HasFooting(aside), b = HasFooting(up);
        if (a && b) return (aside - off).sqrMagnitude < (up - off).sqrMagnitude ? aside : up;
        return a ? aside : b ? up : new Vector2(aside.x, up.y);
    }

    private static Vector2 Toward(float degrees) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

    // she walks from one side of the plant to the other, and pushes it once she is there (Tommy, 2026-12-30: "she should be walking,
    // rather than quickly rotating. it should be a smooth walk from the iris from one corner to the other, and then the plant simply
    // gets slightly pushed"). until then it stays where it is. only for an insect that attacks the plant, and at once (Tommy, 2026-12-31:
    // "she should only circle around the protected plants for insects that would attack the protected plant"). true while she walks
    private bool StandBetween(float dt)
    {
        Vector2 middle = _wardTile.transform.position;
        if (_enemy != null)
        {
            Vector2 to = (Vector2)_enemy.GetAimPoint() - middle;
            if (to.sqrMagnitude > 0.01f)
            {
                float there = FirmSide(Mathf.Atan2(to.y, to.x) * Mathf.Rad2Deg);
                if (_arrived || Mathf.Abs(Mathf.DeltaAngle(_side, there)) > (IrisStats?.guardAttackerDegrees ?? 30f)) GoRoundTo(there);
            }
        }
        _arrived = false;
        // as fast as she walks anywhere (Tommy, 2026-12-31: "circling a plant should also be the same as the movement speed")
        float speed = MovementSpeed / Mathf.Max(0.01f, StandOut) * Mathf.Rad2Deg;
        _angle = Mathf.SmoothDamp(_angle, _goal, ref _angleSpeed, WalkEase, speed, dt);
        PutAt(middle + KeepFooting(Toward(_angle) * StandOut));
        bool walks = Mathf.Abs(_goal - _angle) * Mathf.Deg2Rad * StandOut > NearlyThere;
        if (!walks) _ward.PushAside(-Toward(_side) * PushedAside, SlideSeconds);
        SortBesideWard();
        return walks;
    }

    // behind the plant while she is above it, in front of it while she is below. what is lower is drawn in front anyway, so
    // she only leaves her usual order where that would go wrong
    private void SortBesideWard()
    {
        SpriteRenderer mine = MainRenderer, its = _ward.MainRenderer;
        if (mine == null || its == null) return;
        bool behind = Mathf.Sin(_angle * Mathf.Deg2Rad) > 0.05f;
        bool already = its.sortingOrder == _restOrder && (behind ? mine.bounds.center.y > its.bounds.center.y : mine.bounds.center.y < its.bounds.center.y);
        int order = already ? _restOrder : its.sortingOrder + (behind ? -1 : 1);
        if (mine.sortingOrder != order) mine.sortingOrder = order;
    }

    // ---------- whom she faces ----------
    private const float LookEvery = 0.15f;
    // an insect nearly right above or below her doesn't turn her
    private const float TurnBeyond = 0.15f;
    private Insect _enemy;
    // some insect is after her or that plant right now
    private bool _aggroed;
    // when an insect last hit either of them. a mildly aggressive one forgets the plant with its bite, until it may bite again, and a
    // ranged one between its shots, so she turned to whoever was nearest the moment she was needed. it counts as attacking all that time
    private readonly Dictionary<Insect, float> _hitUs = new Dictionary<Insect, float>();
    private float _lastHitOnUs = float.NegativeInfinity;
    private const float AttackerFor = Insect.PlantBiteCooldown;
    // tiles another attacker has to be nearer than the one she stands against, so she doesn't go to and fro between two (Claude's number)
    private const float NearerBy = 0.5f;
    private float _nextLook;
    private Vector2 _heading;

    // the nearest one that attacks the plant she is beside, and no other there (Tommy, 2026-12-31). at home and on her way the nearest
    // that attacks her, else the nearest within 4 tiles
    private void LookForEnemy(float dt)
    {
        _nextLook -= dt;
        if (_nextLook > 0f && _enemy != null && _enemy.IsAlive) return;
        if (_nextLook > 0f && _enemy == null) return;
        _nextLook = LookEvery;
        if (_hitUs.Count > 0 && Time.time - _lastHitOnUs > AttackerFor) _hitUs.Clear();
        Vector2 from = Ward != null ? _wardTile.transform.position : transform.position;
        float near = IrisStats?.guardWatchRange ?? 4f;
        Plant prey = Ward != null ? _ward : this;
        Insect attacker = null, any = null;
        float attackerFar = float.MaxValue, anyFar = near;
        _aggroed = false;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.isBurrowed) continue;
            float far = Vector2.Distance(from, insect.GetAimPoint());
            if (Ward == null && far <= anyFar) { any = insect; anyFar = far; }
            bool after = Attacks(insect, prey);
            _aggroed |= after;
            if (!after && !(_hitUs.TryGetValue(insect, out float at) && Time.time - at <= AttackerFor)) continue;
            if (insect == _enemy) far -= NearerBy;
            if (far < attackerFar) { attacker = insect; attackerFar = far; }
        }
        _enemy = attacker != null ? attacker : any;
    }

    private void RememberHit(Insect insect)
    {
        _hitUs[insect] = _lastHitOnUs = Time.time;
        // seen at the next frame, not at the next look
        _nextLook = 0f;
    }

    private static bool Attacks(Insect insect, Plant plant) =>
        insect is IShooterInsect shooter ? shooter.ShotTarget == plant : insect.target == (IAttackable)plant;

    // her idle turns come back at home with nothing near
    protected override bool BodyBusy => _place != Place.Home || _enemy != null;

    private void Face()
    {
        SpriteRenderer body = MainRenderer;
        if (body == null) return;
        float dx = _enemy != null ? _enemy.GetAimPoint().x - transform.position.x : _place == Place.Walking ? _heading.x : 0f;
        // drawn looking left
        if (Mathf.Abs(dx) >= TurnBeyond) body.flipX = dx > 0f;
    }

    // ---------- how she moves ----------
    private static readonly int IdleState = Animator.StringToHash("Idle");
    private static readonly int ForwardState = Animator.StringToHash("WalkForward");
    private static readonly int BackState = Animator.StringToHash("WalkBack");
    private static readonly int GuardState = Animator.StringToHash("Guard");
    private int _shownState;
    // how long her eyes stay closed once nothing is after them any more, so they don't open between two attacks (Claude's number), and
    // what is left of it
    private const float BracedFor = 1f;
    private float _braced;

    // the way her shield faces she walks forward, the other way back (a proposal of the prompt). straight up or down it is the insect
    // that says which. standing, her eyes are closed while an insect is after her or after the plant she
    // protects, and open otherwise, at home and beside a plant alike (Tommy, 2026-12-31: "the eyes should only be closing when an insect
    // is aggrod against her, or against the plant she is protecting"). a ranged one is from the start of its shot until it lands
    private void Animate(bool walks)
    {
        if (bodyAnimator == null || bodyAnimator.runtimeAnimatorController == null) return;
        int state = _braced > 0f && bodyAnimator.HasState(0, GuardState) ? GuardState : IdleState;
        if (walks)
        {
            float shield = MainRenderer != null && MainRenderer.flipX ? 1f : -1f;
            float along = Mathf.Abs(_heading.x) > 0.3f ? _heading.x * shield
                : _enemy != null ? _heading.y * (_enemy.GetAimPoint().y - transform.position.y) : 1f;
            state = along >= 0f ? ForwardState : BackState;
        }
        if (state == _shownState) return;
        // the two ways she stands are the same breath, so from one to the other only her eye changes (the prompt)
        bool stood = Stands, stands = state == IdleState || state == GuardState;
        float from = stood && stands ? Mathf.Repeat(bodyAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f) : 0f;
        _shownState = state;
        bodyAnimator.Play(state, 0, from);
    }

    // ---------- her shield when she is hit ----------
    // how high her body is in each frame of the Guard clip: 0 the middle, 1 the top of her breath, 2 the bottom. as the sheets are drawn
    private static readonly int[] Breath = { 0, 1, 1, 1, 1, 0, 2, 2, 2, 0, 0, 0, 0 };
    // seconds into the shake, under 0 while there is none
    private float _shieldShake = -1f;
    // what the animator shows under it, and what was put over that
    private Sprite _underShake, _shakeShown;

    private bool Stands => _shownState == IdleState || _shownState == GuardState;

    // while she stands, beside a plant or at home (Tommy, 2026-12-31), a hit knocks her shield against her and nothing else of her moves (Tommy, 2026-12-30: "can you make a shield
    // shake animation for whenever she gets hit while protecting? like it just shakes horizontally, and the shield only"): her share of
    // a hit on her plant and a hit on herself. the red tint stays. a tick of damage over time shakes her a little as it did, a hit
    // during the shake doesn't start it over (the prompt's proposals), and walking she shakes as a whole, there is no sheet for that
    // (Claude's pick)
    protected override void ShakeFromHit(bool tick)
    {
        Sprite[] one = IrisStats?.shieldShakeRest;
        if (tick || !Stands || one == null || one.Length == 0) base.ShakeFromHit(tick);
        else if (_shieldShake < 0f) _shieldShake = 0f;
    }

    // over the frame the animator put up, before the outlines and reflections copy it. the Guard clip goes on underneath and each frame
    // is taken from the sheet of the height she is at, so her body goes on breathing. on HitShake's clock, which runs while paused
    private void ShowShieldShake()
    {
        SpriteRenderer body = MainRenderer;
        if (body == null || (_shieldShake < 0f && _shakeShown == null)) return;
        if (_shakeShown == null || body.sprite != _shakeShown) _underShake = body.sprite;
        int frame = Mathf.FloorToInt(_shieldShake / Mathf.Max(0.001f, IrisStats?.shieldShakeFrameTime ?? 0.02f));
        Sprite[] sheet = _shieldShake >= 0f && Stands ? ShakeSheet() : null;
        if (sheet == null || frame >= sheet.Length)
        {
            if (_shakeShown != null && body.sprite == _shakeShown) body.sprite = _underShake;
            _shieldShake = -1f;
            _shakeShown = _underShake = null;
            return;
        }
        body.sprite = _shakeShown = sheet[frame];
        _shieldShake += Time.unscaledDeltaTime;
    }

    private Sprite[] ShakeSheet()
    {
        float through = Mathf.Repeat(bodyAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime, 1f);
        int height = Breath[Mathf.Min((int)(through * Breath.Length), Breath.Length - 1)];
        return height == 1 ? IrisStats.shieldShakeUp : height == 2 ? IrisStats.shieldShakeDown : IrisStats.shieldShakeRest;
    }

    // ---------- resting ----------
    // under 15% Health, her shields counted, she goes back to her own tile, the moment she drops under it, and until 50% Health (Tommy,
    // 2026-12-31), when she goes
    // back to the plant she left (a proposal of the prompt), or the one that stands there by then. neither walk needs her Move
    private bool IsHome => _place == Place.Home;

    private void LookAfterHerself()
    {
        if (!_resting)
        {
            CastInNeed();
            if (!IsLow(this)) { GoBack(); return; }
            _resting = true;
            if (Picking) PlantSelector.instance.CancelTransplantMode();
            if (_wardTile != null) _backTo = _wardTile;
            LetGo();
            if (_place != Place.Home) SetOut();
            return;
        }
        CastInNeed();
        if (health < maxHealth * RestUntil) return;
        _resting = false;
        GoBack();
    }

    // to the plant that stands where hers did. not asked: her Attack Range, which may have shrunk since (she stays with a plant that
    // left it, too)
    private void GoBack()
    {
        if (_backTo == null || _wardTile != null || !_backTo.isOccupied || _backTo.sharer != null) return;
        Plant there = Plant.GetPlantOnTile(_backTo);
        if (there == null || !there.IsAlive || there == this || there is Iris || there.SharesTile) return;
        _backTo = null;
        GoTo(there);
    }

    private void UpdateGuard()
    {
        if (occupiedTile == null || !IsAlive)
        {
            ShowHomeMark(false);
            if (_clickSpot != null) _clickSpot.Under = false;
            return;
        }
        // the plant died, was uprooted or moved: home, until one stands there again
        if (_wardTile != null && WardGone)
        {
            _backTo = _wardTile;
            LetGo();
            SetOut();
        }
        LookAfterHerself();
        GiveArmor();
        float dt = Time.deltaTime;
        bool walks = false;
        // held where she is by a stun or the ice
        if (IsStunned || IsFrozenSolid) Animate(false);
        else if (dt > 0f)
        {
            LookForEnemy(dt);
            if (_aggroed) _braced = BracedFor;
            else _braced -= dt;
            // still walking as she gets to the plant: she may go on round it
            if (_place == Place.Walking) { Walk(dt); walks = _place != Place.Home; }
            else if (_place == Place.Guarding) walks = StandBetween(dt);
            Face();
            Animate(walks);
        }
        UpdatePicking();
        ShowHomeMark(true);
        UpdateClickSpot();
    }

    private void LateUpdate()
    {
        ShowShieldShake();
        if (occupiedTile == null) return;
        // her range is measured from her own tile, so its circle stays there
        if (RangeCircle != null)
        {
            Vector3 at = occupiedTile.transform.position;
            at.z = RangeCircle.position.z;
            if (RangeCircle.position != at) RangeCircle.position = at;
        }
        KeepBarsApart();
    }

    // her bars go over those of the plant where the two would cover each other
    private void KeepBarsApart()
    {
        PlantWidget mine = Widget, its = Ward != null ? _ward.Widget : null;
        if (mine == null) return;
        float lift = 0f;
        if (its != null && its.Shown && mine.Shown)
        {
            Rect here = mine.Box, there = its.Box;
            here.y -= mine.shift.y;
            if (here.Overlaps(there)) lift = there.yMax - here.yMin;
        }
        mine.shift = new Vector2(0f, Mathf.MoveTowards(mine.shift.y, lift, Time.unscaledDeltaTime * 3f));
    }

    // ---------- her own tile ----------
    // her emblem lies flat on it at half opacity (Tommy, 2026-12-31: "this is going to be the emblem that's going to be rendered under the
    // iris where she is placed", "we'll leave it at opacity 50%, on the tile she belongs"), all the while she is planted: under her at
    // home and on its own while she is away. until then a faint copy of her shimmered there while she was gone. while she picks another
    // plant from beside one it is lit in the light blue of those she can go to, since a click there calls her back
    // over the ground, the raised ground, the dirt patch and a Flower Pot, and under boulders, trees, shadows and all that stands or walks
    private const string EmblemLayer = "Colliders";
    private const int EmblemOrder = -3;
    private SpriteRenderer _homeMark;
    private Tile _homeMarkTile;
    // while she is selected it has the white outline of a selected plant too, wherever she is (Tommy, 2027-01-01: "when an iris is
    // selected, the sigil at her original tile should also be highlighted in white"). a ring round it, as the emblem is see through and
    // the copies behind a plant would shine through it. as wide as a plant's, in pixels of the map
    private const int HomeRingWidth = 3;
    private SpriteRenderer _homeRing;

    private void ShowHomeMark(bool show)
    {
        Sprite emblem = IrisStats?.homeEmblem;
        if (!show || emblem == null)
        {
            if (_homeMark != null) Destroy(_homeMark.gameObject);
            _homeMark = null;
            _homeMarkTile = null;
            return;
        }
        if (_homeMark == null)
        {
            _homeMark = new GameObject("IrisEmblem").AddComponent<SpriteRenderer>();
            _homeMark.sprite = emblem;
            // lit like her own body
            if (_restMaterial != null) _homeMark.sharedMaterial = _restMaterial;
            _homeMark.sortingLayerName = EmblemLayer;
            _homeMark.sortingOrder = EmblemOrder;
            _homeRing = new GameObject("IrisEmblemOutline").AddComponent<SpriteRenderer>();
            _homeRing.transform.SetParent(_homeMark.transform, false);
            _homeRing.sprite = PixelMask.Rim(emblem, HomeRingWidth, solid: true);
            Material outline = GetOutlineMaterial();
            if (outline != null) _homeRing.sharedMaterial = outline;
            _homeRing.sortingLayerName = EmblemLayer;
            _homeRing.sortingOrder = EmblemOrder;
        }
        if (_homeMarkTile != occupiedTile)
        {
            _homeMarkTile = occupiedTile;
            _homeMark.transform.position = occupiedTile.transform.position;
        }
        Color color = Picking && _wardTile != null ? PickColor : Color.white;
        color.a = IrisStats.homeEmblemOpacity;
        _homeMark.color = color;
        _homeRing.enabled = IsSelected;
    }

    // ---------- clicked beside a plant ----------
    // "when she's on a plant's tile she should also be clickable, if the player clicks on the right spot where [her] sprite is"
    // (Tommy, 2026-12-30): what can be seen of her takes the pointer, everything else over the tile stays the plant's. her own
    // collider stays off there, so only the pointer finds her and no shot does
    private const int ClickMargin = 2;
    private ClickSpot _clickSpot;

    // whether a point is on what can be seen of her beside the plant she guards, so not where the plant is drawn over her
    private bool SeenAt(Vector2 point)
    {
        if (Ward == null || !IsAlive || !PixelMask.Covers(MainRenderer, point, ClickMargin)) return false;
        SpriteRenderer mine = MainRenderer, its = _ward.MainRenderer;
        if (its == null) return true;
        bool under = its.sortingOrder != mine.sortingOrder ? its.sortingOrder > mine.sortingOrder : its.bounds.center.y < mine.bounds.center.y;
        return !under || !PixelMask.Covers(its, point);
    }

    // the Iris beside a plant whose body is at this point, null for none
    public static Iris GuardAt(Vector2 point)
    {
        foreach (Plant plant in allPlants)
            if (plant is Iris iris && iris.SeenAt(point)) return iris;
        return null;
    }

    // an insect drawn over the plants there, a flyer, keeps its own clicks
    private bool InsectOver(Vector2 point)
    {
        int mine = SortingLayer.GetLayerValueFromID(MainRenderer.sortingLayerID);
        foreach (Insect insect in Insect.allInsects)
        {
            SpriteRenderer its = insect != null && insect.IsAlive ? insect.MainRenderer : null;
            if (its != null && SortingLayer.GetLayerValueFromID(its.sortingLayerID) > mine && PixelMask.Covers(its, point)) return true;
        }
        return false;
    }

    // while the player places or moves something the click goes to the tile and the plant under her, as before
    private static bool PlacesSomething()
    {
        PlantSelector selector = PlantSelector.instance;
        if (selector != null && (selector.SelectedPlant != null || selector.transplantMode || selector.flowerPotMode || selector.waterPotMode
            || selector.pickaxeMode)) return true;
        return SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsDeadTileTargeting;
    }

    private void UpdateClickSpot()
    {
        bool under = false;
        Camera cam = Camera.main;
        if (Ward != null && cam != null && Mouse.current != null && !PlacesSomething())
        {
            Vector2 pointer = cam.ScreenToWorldPoint(Mouse.current.position.ReadValue());
            under = SeenAt(pointer) && !InsectOver(pointer);
        }
        if (_clickSpot == null)
        {
            if (!under) return;
            _clickSpot = ClickSpot.For(this);
        }
        // a hair nearer to the camera than the plant and the tiles, so the pointer finds her first
        Vector3 at = transform.position;
        at.z -= 0.01f;
        _clickSpot.transform.position = at;
        _clickSpot.Under = under;
    }

    // ---------- picking a plant ----------
    // the plants she can go to are lit, the rest dimmed (a proposal of the prompt), and where she is away the faint copy of her on her
    // own tile is lit too, to call her back (Claude's pick, as is the light blue of her name)
    private static readonly Color PickColor = new Color(0.31f, 0.765f, 0.969f);
    private const float DimTo = 0.45f;
    private bool _picking;
    private float _nextPickLook;
    private readonly List<Plant> _open = new List<Plant>();
    private readonly Dictionary<SpriteRenderer, Color> _dimmed = new Dictionary<SpriteRenderer, Color>();

    private bool Picking => PlantSelector.instance != null && PlantSelector.instance.transplantMode && PlantSelector.instance.transplantingPlant == this;

    private void UpdatePicking()
    {
        if (!Picking)
        {
            if (_picking) StopPicking();
            return;
        }
        if (!_picking)
        {
            _picking = true;
            _nextPickLook = 0f;
        }
        ShowExternalRangeCircle(true);
        if (Time.unscaledTime >= _nextPickLook)
        {
            _nextPickLook = Time.unscaledTime + 0.2f;
            FindOpen();
        }
        foreach (Plant plant in _open)
            if (plant != null) plant.SetHighlight(PickColor);
    }

    private void FindOpen()
    {
        Undim();
        foreach (Plant plant in _open)
            if (plant != null) plant.ClearHighlight();
        _open.Clear();
        GroundWalk.Flood(Underfoot);
        foreach (Plant plant in allPlants)
        {
            if (plant == null || plant == this || !plant.IsAlive || plant.occupiedTile == null) continue;
            if (CanGuard(plant) && GroundWalk.Reached(plant.occupiedTile)) { _open.Add(plant); continue; }
            SpriteRenderer body = plant.MainRenderer;
            // the Leaf Assassin's own script says how much of him is seen
            if (body == null || plant.SharesTile || _dimmed.ContainsKey(body)) continue;
            Color usual = body.color;
            _dimmed[body] = usual;
            body.color = new Color(usual.r * DimTo, usual.g * DimTo, usual.b * DimTo, usual.a);
        }
    }

    private void Undim()
    {
        foreach (KeyValuePair<SpriteRenderer, Color> one in _dimmed)
            if (one.Key != null) one.Key.color = one.Value;
        _dimmed.Clear();
    }

    private void StopPicking()
    {
        _picking = false;
        Undim();
        foreach (Plant plant in _open)
            if (plant != null) plant.ClearHighlight();
        _open.Clear();
        if (!IsSelected && !IsHovered) ShowExternalRangeCircle(false);
    }

    private void EndGuard()
    {
        if (_picking) StopPicking();
        ShowHomeMark(false);
        if (_clickSpot != null) Destroy(_clickSpot.gameObject);
        LetGo();
    }
}
