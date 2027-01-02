using UnityEngine;
using System.Collections.Generic;

public class Snowdrop : Shooter
{
    // Twin Pod is for his snowballs only (Tommy, 2026-12-28: "twin pod should work for only the snowball attack, not the beam"):
    // counted, and its extra one thrown, as they leave his hand (Throw), so the beam's hits neither count nor use it up
    protected override void CountForTwinPod(GameObject target) {}

    // permanent children of this prefab (dragged in, starts inactive) - toggled active/inactive
    // and driven every frame from Update, rather than instantiated/destroyed per shot. iceBeam2
    // only ever lights up once Path1 max is granting a second shot while the skill is active
    [SerializeField] private IceBeam iceBeam;
    [SerializeField] private IceBeam iceBeam2;

    private SnowdropData SData => data as SnowdropData;

    public float SnowMarkFlatDamage => (SData?.snowMarkFlatDamageBase ?? 12f) + (SData?.snowMarkFlatDamagePerLevel ?? 6f) * effectivePath2Level;
    // snowMarkPercentAdder is fed by the Chilling Shot skill tree node (StatType.SnowMarkPercentFlat)
    public float snowMarkPercentAdder;
    private float SnowMarkPercentMP => (SData?.snowMarkDamagePercentMP ?? 0.01f) * magicPower / 100f;
    public float SnowMarkPercent   => (SData?.snowMarkDamagePercentBase ?? 0.02f) + (SData?.snowMarkDamagePercentPerLevel ?? 0.01f) * effectivePath2Level + snowMarkPercentAdder + SnowMarkPercentMP;
    public float SnowMarkDuration  => SData?.snowMarkDuration ?? 6f;
    // what the marking hit and the detonation do to a shield (Tommy, 2026-12-07: 200%, +40% a Passive level; the shield
    // only, health takes the normal hit), see DamageMark
    public float MarkShieldMultiplier => (SData?.markShieldMultiplierBase ?? 2f) + (SData?.markShieldMultiplierPerLevel ?? 0.4f) * effectivePath2Level;
    private int IceBeamMostHits => SData?.iceBeamMostHits ?? 3;
    private float IceBeamAttackSpeed => (SData?.iceBeamAttackSpeed ?? 3f) + (SData?.iceBeamAttackSpeedPerLevel ?? 0.4f) * effectivePath3Level;

    private static readonly DamageTag[] bonusTags = { DamageTag.Coordinated, DamageTag.OnHit, DamageTag.NoPrimer, DamageTag.PassiveDamage };

    // skill tree unlock ids
    public const string ChillingGraspUnlock = "snowdrop_chilling_grasp";
    public const string InstantSkillUnlock  = "snowdrop_instant_skill";
    public const string SecondTargetUnlock  = "snowdrop_second_target";
    public const string AssistRefundUnlock  = "snowdrop_assist_refund";
    public const string MarkCritUnlock      = "snowdrop_mark_crit";

    // Twin Shot (skill tree): grants the same bonus second shot Path1 max does, independently of
    // his actual Path1 level
    private bool HasSecondTarget => IsPath1Maxed || SkillTreeManager.HasUnlock(this, SecondTargetUnlock);

    // the generic effect system ages/expires this on its own - no separate timer needed
    public bool IceBeamActive => HasEffect<IceBeamEffect>();

    // Snow Bond: a permanent link to any plant on the field, resolved live from the tile it sits
    // on (like Calendula's auto-cast target / Carrot's Soil Bond) so a bonded plant that dies and
    // revives - a brand new instance - gets automatically picked back up instead of leaving a
    // stale link
    private Tile boundTile;
    // the bond is with the Leaf Assassin there, not with the plant he shares that tile with
    private bool boundSharer;
    private Plant boundPartner;
    private Plant _bondHighlighted;
    private static readonly Color BondHighlightColor = new Color(0.4f, 0.9f, 1f);

    public Plant BoundPartner => boundPartner;

    public override bool UsesBond => true;
    public override bool IsBonded => boundTile != null;

    // Path2 max: insects within the bonded plant's attack radius are also in this Snowdrop's range.
    // he still looks with his own eyes (Tommy, 2026-12-06: the red part of the bonded plant's circle
    // is what he can't see from where he stands), so only the partner's reach is asked here, and
    // his own line of sight (Plant.InSight, from him) decides the rest, as for any target
    protected override bool IsWithinAttackRange(Insect insect, float distance)
    {
        // the insect FindTarget(excluding) leaves out, only set for the length of that call, and those a Twin Pod's snowball does
        if (_excludedTarget != null && ReferenceEquals(insect, _excludedTarget)) return false;
        if (TwinExcluded(insect)) return false;
        if (distance <= attackRange) return true;
        // the bond lends range one step only: a Carrot bonded back to this Snowdrop asks this
        // Snowdrop about the same insect, which asked the Carrot, forever (a stack overflow)
        if (_resolvingBond || !IsPath2Maxed || boundPartner == null || !boundPartner.IsAlive) return false;
        _resolvingBond = true;
        try { return boundPartner.InReach(insect); }
        finally { _resolvingBond = false; }
    }

    private bool _resolvingBond;

    // tracked ourselves rather than read back off iceBeam.gameObject.activeSelf, so a stale or
    // unexpected read of Unity's own active-state can never silently skip the SetActive call. each beam's GameObject is on while it
    // has a target, and its look goes with it (IceBeamLook)
    private bool _beamWasActive;
    private bool _beam2WasActive;

    // each beam's current target and its insect component, so the component isn't looked up
    // again every frame while the target stays the same
    private GameObject _beamTargetGo;
    private Insect _beamTargetInsect;
    private GameObject _beam2TargetGo;
    private Insect _beam2TargetInsect;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        SnowdropLights.Load();
        if (iceBeam != null) iceBeam.gameObject.SetActive(false);
        if (iceBeam2 != null) iceBeam2.gameObject.SetActive(false);
        _beamWasActive = false;
        _beam2WasActive = false;

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }

        Entity.OnEntityKilled += OnAnyEntityKilled;
    }

    // Lingering Frost (skill tree): scoring an assist (he hit the insect at some point, but
    // didn't land the killing blow himself) while the Skill is active refunds 1 second of the
    // Ice Beam's remaining duration
    private void OnAnyEntityKilled(EntityEventData data)
    {
        if (!IceBeamActive) return;
        if (!SkillTreeManager.HasUnlock(this, AssistRefundUnlock)) return;
        if (data.source == this) return;
        if (data.target is not Insect insect || !insect.attackerSet.Contains(this)) return;
        IceBeamEffect beam = GetEffect<IceBeamEffect>();
        if (beam != null) beam.duration += 1f;
    }

    protected override void Update()
    {
        // his sight lines out over the bonded plant's whole range at max level, so seeing an insect there is a look up,
        // not a walk along the line every time (cast again only when he or the blockers change)
        if (IsPath2Maxed && boundPartner != null && boundPartner.IsAlive && NeedsLineOfSight)
            SightFanReaching(Vector2.Distance(transform.position, boundPartner.transform.position) + boundPartner.attackRange + 1f);

        base.Update();
        AnimateBody();

        // strictly both: the skill has to be active AND he has to actually be attacking right
        // now (a valid target, and not stunned/channeling - the same conditions Shooter.Update
        // itself requires before it'll call Shoot at all) - fails either one and it's inactive,
        // no partial state. asked every frame rather than only on a shot, so it
        // appears/disappears the instant either condition changes
        bool isAttacking = !IsStunned && !IsChanneling;
        GameObject currentTarget = (IceBeamActive && isAttacking) ? FindTarget() : null;
        RaiseOrLowerHands(currentTarget, isAttacking);
        // the beam only comes once the ball is in his hands
        if (_move != Move.BeamLoop) currentTarget = null;
        // he turns to a new target at once, not only on his next hit, so the beam doesn't leave him backwards
        if (currentTarget != null && (!_beamWasActive || !ReferenceEquals(currentTarget, _beamTargetGo))) FaceAttackTarget(currentTarget);
        DriveBeam(iceBeam, currentTarget, ref _beamWasActive, ref _beamTargetGo, ref _beamTargetInsect);

        // Path1 max (or Twin Shot): the bonus second shot gets its own beam, aimed at whatever
        // the next-most-valid target is (excluding whatever the primary beam is on) - only ever
        // lit up while the primary beam is too, since there's no secondary shot without a primary one
        GameObject secondaryTarget = (HasSecondTarget && currentTarget != null) ? FindTarget(excluding: currentTarget) : null;
        DriveBeam(iceBeam2, secondaryTarget, ref _beam2WasActive, ref _beam2TargetGo, ref _beam2TargetInsect);
        SoundBeam();
        if (_chargeSound != null && IsStunned) _chargeSound.FadeOut(0.1f);

        ResyncBond();
        ShowBond();
        UpdateBondHighlight();
    }

    // the beam's loop (Tommy, 2026-12-28), from when it can be seen to when it goes: not as he winds up, nor with no target. a new
    // target goes on with the same loop. one loop however many beams there are (Tommy, 2026-12-28: "when a snowdrop casts two
    // lazers, only one sound should loop"), his two and those of every other Snowdrop too (Claude's reading), as the Poison
    // effect's bubbles do it: it fades out after the last. it holds for the pause menu (SegmentedLoop)
    private static SegmentedLoop _beamSound;
    private static int _beamsHeard;
    private bool _beamSounds;

    private void SoundBeam() => SoundBeam(_beamWasActive && iceBeam != null && iceBeam.Shows);

    private void SoundBeam(bool sounds)
    {
        if (sounds == _beamSounds) return;
        _beamSounds = sounds;
        _beamsHeard += sounds ? 1 : -1;
        if (!sounds)
        {
            if (_beamsHeard == 0 && _beamSound != null) _beamSound.Stop();
            return;
        }
        if (_beamsHeard > 1 && _beamSound != null) return;
        if (_beamSound == null) _beamSound = SegmentedLoop.On(new GameObject("Ice Beam Loop").transform);
        if (SData != null) _beamSound.Play(SData.iceBeamSound);
    }

    // gone, or switched off: his beam is no longer one of those heard
    private void OnDisable() => SoundBeam(false);

    // one beam this frame: on while it has a target, from the ball in his hands
    private void DriveBeam(IceBeam beam, GameObject target, ref bool wasActive, ref GameObject lastTarget, ref Insect targetInsect)
    {
        if (beam == null) return;
        bool on = target != null;
        // SetActive is called unconditionally every frame (cheap/idempotent in Unity) rather than guarded behind a
        // "did it change" check, so there's no way for that guard to end up skipping it
        beam.gameObject.SetActive(on);
        if (on)
        {
            // the component is only looked up again when the beam's target changes
            if (!ReferenceEquals(target, lastTarget))
            {
                lastTarget = target;
                targetInsect = target.GetComponent<Insect>();
            }
            Vector3 aimPoint = targetInsect != null ? targetInsect.GetAimPoint() : target.transform.position;
            beam.transform.position = BallSpot;
            // just turned on this frame - snap to the target instantly rather than smoothly
            // sweeping in from whatever direction it was left facing last time
            if (!wasActive) beam.SnapToTarget(aimPoint);
            // capped to attackRange, not maxRange (Shooter's own maxRange is a separate
            // "furthest a projectile can travel" stat that can run longer than his actual
            // targeting range) - the beam should never reach further than he can actually see.
            // Path2 max removes that cap entirely (Mathf.Infinity, not just the current
            // target's own distance - otherwise anything standing behind that target would
            // get excluded from the piercing scan even though piercing should still reach it).
            // Path3 max: it goes on to the first obstacle and hits up to 3 insects on its line (Tommy, 2027-01-01; all of them
            // since 2026-12-28, in place of the bonded partner's 35% Attack Speed)
            float range = IsPath2Maxed || IsPath3Maxed ? Mathf.Infinity : attackRange;
            beam.UpdateBeam(aimPoint, range, targetInsect != null ? aimPoint.y - targetInsect.transform.position.y : 0f, IsPath3Maxed, IceBeamMostHits, targetInsect);
        }
        wasActive = on;
    }

    // his body (Tommy's art, 2026-12-28, GD - Snowdrop Animations Prompt). his idle plays on its own; every other move is shown frame
    // by frame from here, so a snowball leaves on the very frame his hand lets go and his beam starts when his body says so. it
    // all waits while he is Frozen Solid. he kicks back a little with every throw, as first drawn (Tommy, 2026-12-28: "bring back the
    // shake on the snowball shooting animation"; it was out for an hour, GD - Snowdrop Attack Recoil Prompt). his fire end, a
    // stretch and a squash after the throw, still isn't played ("remove that bump")
    private enum Move { Idle, FireStart, FireLoop, ChargeStart, BeamStart, BeamLoop, SkillEnd, Bind, BeamRaise }
    private static readonly int[] MoveFrames = { 6, 4, 16, 4, 9, 24, 3, 28, 3 };
    private static readonly int[] MoveStates =
    {
        Animator.StringToHash("Idle"), Animator.StringToHash("FireStart"), Animator.StringToHash("FireLoop"),
        Animator.StringToHash("SkillChargeStart"), Animator.StringToHash("SkillBeamStart"), Animator.StringToHash("SkillBeamLoop"),
        Animator.StringToHash("SkillEnd"), Animator.StringToHash("Bind"), Animator.StringToHash("SkillEnd"),
    };
    // his fire loop holds two throws, one a hand: the ball leaves on its frames 1 and 9 (0 and 8 here), so this many apart, and a
    // throw is over this many frames after it
    private const float ThrowApart = 8f;
    private const float ThrowOver = 5f;

    private Move _move = Move.Idle;
    // how many frames into the move he is; in the fire loop, since his last throw
    private float _moveFrame;
    private int _shownFrame = -1;
    // the hand that threw last, 0 or 1: they take turns (a proposal of the prompt)
    private int _hand = 1;
    // an attack begun whose snowball hasn't left his hand, and what it was aimed at
    private bool _throwDue;
    private GameObject _throwTarget;
    private Vector3 _throwSpot;

    private float FrameTime => Mathf.Max(0.01f, SData?.animationFrameTime ?? 0.1f);

    // he doesn't look around in the middle of a move
    protected override bool BodyBusy => _move != Move.Idle;

    private void StartMove(Move move, float frame = 0f)
    {
        // his bind cut short before the roots came up: the new bond is still heard
        if (_bondSoundDue && move != Move.Bind) SoundBond();
        _move = move;
        _moveFrame = frame;
        _noTargetFor = 0f;
        _shownFrame = -1;
        ShowMove();
    }

    private void ShowMove()
    {
        if (bodyAnimator == null || !bodyAnimator.isInitialized) return;
        if (_move == Move.Idle)
        {
            bodyAnimator.speed = 1f;
            bodyAnimator.Play(MoveStates[0], 0, 0f);
            return;
        }
        int count = MoveFrames[(int)_move];
        int frame = Mathf.FloorToInt(_moveFrame);
        if (_move == Move.FireLoop) frame += _hand * (int)ThrowApart;
        frame = _move is Move.FireLoop or Move.BeamLoop ? frame % count : Mathf.Min(frame, count - 1);
        if (_move == Move.BeamRaise) frame = count - 1 - frame;
        if (frame == _shownFrame) return;
        _shownFrame = frame;
        // held on the middle of the frame until the next one
        bodyAnimator.speed = 0f;
        bodyAnimator.Play(MoveStates[(int)_move], 0, (frame + 0.5f) / count);
    }

    private void AnimateBody()
    {
        if (_move == Move.Idle || IsFrozenSolid) return;
        // above 1.25 attacks a second his throws play faster to keep up (a proposal of the prompt)
        bool firing = _move is Move.FireStart or Move.FireLoop;
        float pace = firing ? Mathf.Max(1f, ThrowApart * FrameTime * attackSpeed) : 1f;
        _moveFrame += Time.deltaTime * pace / FrameTime;

        if (_bondSoundDue && _moveFrame >= BondSoundFrame) SoundBond();
        float over = _moveFrame - MoveFrames[(int)_move];
        switch (_move)
        {
            case Move.FireStart:
                if (over < 0f) break;
                _hand = 1 - _hand;
                StartMove(Move.FireLoop, Mathf.Min(over, 1f));
                Throw();
                break;
            case Move.FireLoop:
                if (_throwDue && _moveFrame >= ThrowApart)
                {
                    _moveFrame = Mathf.Min(_moveFrame - ThrowApart, 1f);
                    _hand = 1 - _hand;
                    Throw();
                }
                else if (!_throwDue && _moveFrame >= ThrowOver) StartMove(Move.Idle);
                break;
            case Move.ChargeStart:
                if (over >= 0f) StartMove(Move.BeamStart, Mathf.Min(over, 1f));
                break;
            case Move.BeamStart:
                if (over >= 0f) BeginIceBeam();
                break;
            case Move.BeamLoop:
                if (!IceBeamActive) StartMove(Move.SkillEnd);
                break;
            case Move.BeamRaise:
                if (!IceBeamActive) StartMove(Move.SkillEnd, TurnedBack);
                else if (over >= 0f) StartMove(Move.BeamLoop, Mathf.Min(over, 1f));
                break;
            default:
                if (over >= 0f) StartMove(Move.Idle);
                break;
        }
        ShowMove();
        GatherSnow(pace);
    }

    // snow gathers in the hand that throws next until the ball leaves it, as fast as he throws (Tommy's Snowball 1, 2027-01-02, GD - Snowdrop
    // Ice Prompt), and only if one will
    private const float GatherFrom = 0.34f, GatherTo = 0.04f, GatherASecond = 46f;
    // over his body
    private const int GatherOrder = 4;
    private readonly SnowdropLights.Point[] _hands = { new SnowdropLights.Point(), new SnowdropLights.Point() };
    private float _gatherDue;

    private void GatherSnow(float pace)
    {
        SpriteRenderer body = MainRenderer;
        if (!_throwDue || body == null || _move is not (Move.FireStart or Move.FireLoop)) return;
        float left = ((_move == Move.FireStart ? MoveFrames[(int)Move.FireStart] : ThrowApart) - _moveFrame) * FrameTime;
        if (left > GatherFrom || left < GatherTo) return;
        int next = 1 - _hand;
        _hands[next].at = (Vector2)HandSpot(next) * GlowArt.PixelsPerTile;
        for (_gatherDue += GatherASecond * pace * Time.deltaTime; _gatherDue >= 1f; _gatherDue--)
            SnowdropLights.DrawIn(_hands[next], Random.value >= 0.4f, Random.Range(8f, 20f), Random.Range(0.5f, 1.6f), Random.Range(0.2f, 0.8f),
                Random.Range(0.15f, 0.3f) / pace, body.sortingLayerID, body.sortingOrder + GatherOrder);
    }

    // where his hand lets a snowball go, 0 or 1, and where the ball in his hands is that his beam comes from
    private Vector3 HandSpot(int hand) => ArtPoint(hand == 0 ? SData?.firstThrowPixel ?? new Vector2(55f, 78f) : SData?.secondThrowPixel ?? new Vector2(39f, 80f));
    public Vector3 BallSpot => ArtPoint(SData?.beamBallPixel ?? new Vector2(57f, 85f));

    // how many seconds into his wind up he is, -1 when he isn't winding up (IceCharge)
    public float ChargeTime => _move == Move.ChargeStart ? _moveFrame * FrameTime
        : _move == Move.BeamStart ? (MoveFrames[(int)Move.ChargeStart] + _moveFrame) * FrameTime : -1f;
    private IceCharge _charge;

    // with no target while his beam lasts he goes back to his idle, and up again for the next one (Tommy, 2026-12-28), both by his
    // skill's end: the ball shrinks and his hands come down into the idle's pose, and backwards for up, 3 frames each. he waits
    // LowerAfter seconds first, so going from one target to the next doesn't make him drop his hands (Claude's pick)
    private const float LowerAfter = 0.3f;
    private float _noTargetFor;
    // where the way up is on the way down, and the other way round
    private float TurnedBack => Mathf.Max(0f, MoveFrames[(int)Move.SkillEnd] - _moveFrame);

    private void RaiseOrLowerHands(GameObject target, bool canAttack)
    {
        if (!IceBeamActive || !canAttack) return;
        if (_move == Move.BeamLoop)
        {
            if (target != null) _noTargetFor = 0f;
            else if ((_noTargetFor += Time.deltaTime) >= LowerAfter) StartMove(Move.SkillEnd);
        }
        else if (target != null && _move is not (Move.ChargeStart or Move.BeamStart or Move.BeamRaise))
        {
            FaceAttackTarget(target);
            StartMove(Move.BeamRaise, _move == Move.SkillEnd ? TurnedBack : 0f);
        }
    }

    // a pixel of his 128 px frame (from the top left) in the world, as his body shows it now, mirrored when he faces right
    private Vector3 ArtPoint(Vector2 pixel)
    {
        SpriteRenderer body = MainRenderer;
        float ppu = body != null && body.sprite != null ? body.sprite.pixelsPerUnit : 64f;
        Vector2 local = new Vector2(pixel.x - 64f, 64f - pixel.y) / ppu;
        if (body != null && body.flipX) local.x = -local.x;
        Vector3 world = (body != null ? body.transform : transform).TransformPoint(local);
        world.z = transform.position.z;
        return world;
    }

    // his beam's hits wait until it shows, a frame after it starts
    protected override bool AttackHeld => IceBeamActive && !(_beamWasActive && iceBeam != null && iceBeam.Shows);

    public override void UpdateStats()
    {
        base.UpdateStats();

        // fixed Attack Speed while the beam is active - a hard override applied after every
        // other source has already fed into the base calculation above, so nothing (fertilizers,
        // family passives, skill-tree nodes) can raise or lower it for as long as this lasts
        if (IceBeamActive) attackSpeed = IceBeamAttackSpeed;
    }

    // his throw sounds as the snowball goes, not as he winds up, and his beam's hits make no sound (a proposal of the prompt)
    protected override bool PlaysOwnAttackSound => true;

    protected override void Shoot(Vector3 target)
    {
        if (IceBeamActive)
        {
            // each beam hits what it touches right now (both are driven every frame from Update). the second one is only up while
            // the bonus shot has a target of its own
            if (_beamWasActive) iceBeam?.DealDamage(attackDamage, damageType, elementalType, this);
            if (_beam2WasActive && iceBeam2 != null && iceBeam2.Shows) iceBeam2.DealDamage(attackDamage, damageType, elementalType, this);
            return;
        }

        // the last one is still in his hand (he only just got this fast): it goes now, so no attack is lost
        if (_throwDue) Throw();
        _throwDue = true;
        _throwTarget = FindTarget();
        _throwSpot = target;
        // straight on from the last throw while he is at it, else he winds up
        if (_move is not (Move.FireStart or Move.FireLoop)) StartMove(Move.FireStart);
    }

    // the snowball leaves his hand: at the insect he aimed at if it still lives, else at the one he would pick now, else at the
    // spot he aimed at
    private void Throw()
    {
        _throwDue = false;
        GameObject primary = _throwTarget != null && _throwTarget.GetComponent<Insect>() is Insect aimed && aimed.IsAlive && aimed.team != Team.Friendly
            ? _throwTarget : FindTarget();
        _throwTarget = null;
        if (primary != null) FaceAttackTarget(primary);
        // as it leaves his hand, once for both when he throws two (Tommy, 2026-12-28)
        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
        ThrowSnowball(primary != null ? PredictTargetPosition(primary) : _throwSpot, primary);

        // Path1 max (or Twin Shot): a second hit lands on whatever the next-most-valid target is
        // (same targeting rule as the primary shot, just excluding it), rather than hitting the
        // same insect twice
        if (primary == null) return;
        GameObject secondary = HasSecondTarget ? FindTarget(excluding: primary) : null;
        if (secondary != null) ThrowSnowball(PredictTargetPosition(secondary), secondary);

        // a charged Twin Pod's snowball goes at yet another insect, from the same hand
        TwinPodAfterAttack(primary, () => FindTarget(excluding: secondary), other => ThrowSnowball(PredictTargetPosition(other), other));
    }

    private void ThrowSnowball(Vector3 target, GameObject targetObj)
    {
        if (projectilePrefab == null) return;
        GameObject obj = Instantiate(projectilePrefab, BodySpot, Quaternion.identity);
        Projectile proj = obj.GetComponent<Projectile>();
        if (proj == null) return;

        proj.SetTarget(targetObj);
        proj.Initialize(target, attackDamage, projectileSpeed, maxRange, piercing, damageType, elementalType, this);
        if (proj is SnowdropProjectile snowball) snowball.ThrownFrom(HandSpot(_hand));
    }

    // same selection rule as the plant's normal targeting, just leaving out one specific insect
    // (the shot already aimed at it this attack). the insect is turned away by
    // IsWithinAttackRange for the length of this call, instead of copying every other insect
    // into a new list each time (this runs every frame while the second beam is up)
    private Insect _excludedTarget;

    private GameObject FindTarget(GameObject excluding)
    {
        Insect excluded = excluding != null ? excluding.GetComponent<Insect>() : null;

        // the old copied list never changed the forced pick, so when the left out insect is his
        // forced target (only if a snowdrop got placed on another snowdrop's bonded tile) the
        // copied list is still used, to pick exactly as before
        if (excluded != null && ReferenceEquals(excluded, forcedPriorityTarget))
        {
            List<Insect> copy = new List<Insect>();
            foreach (Insect insect in Insect.allInsects)
            {
                if (insect == null || insect.gameObject == excluding) continue;
                copy.Add(insect);
            }
            return FindByTargeting(copy);
        }

        Insect previous = _excludedTarget;
        _excludedTarget = excluded;
        try { return FindByTargeting(Insect.allInsects); }
        finally { _excludedTarget = previous; }
    }

    private GameObject FindByTargeting(List<Insect> pool) => targeting switch
    {
        TARGETING.Nearest   => FindNearest(pool),
        TARGETING.Last      => FindLast(pool),
        TARGETING.Strongest => FindStrongest(pool),
        TARGETING.Fastest   => FindFastest(pool),
        TARGETING.Slowest   => FindSlowest(pool),
        _                   => FindBySharedTargeting(pool)
    };

    // called by SnowdropProjectile/IceBeamProjectile right after their own direct-damage hit lands.
    // a target not already carrying this Snowdrop's own Snow Mark takes the bonus % Max Health
    // hit and gets marked; one that already does just has its mark refreshed instead
    public void OnIceAttackHit(Insect insect)
    {
        if (insect == null || !insect.IsAlive) return;

        SnowMarkEffect existing = insect.GetEffect<SnowMarkEffect>();
        if (existing != null && existing.source == this)
        {
            insect.ApplyEffect(new SnowMarkEffect(insect, SnowMarkDuration, 1, this));
            return;
        }

        float bonus = SnowMarkFlatDamage + insect.maxHealth * SnowMarkPercent;
        DamageMark(insect, bonus);
        if (!insect.IsAlive) return;

        insect.ApplyEffect(new SnowMarkEffect(insect, SnowMarkDuration, 1, this));
    }

    // Shattering Mark (skill tree): Snow Mark damage (both the initial application above and the
    // bonded partner's detonation below) can't critically strike by default - only this unlock
    // allows it
    private bool SnowMarkCanCrit => SkillTreeManager.HasUnlock(this, MarkCritUnlock);

    // Snow Bond: dealing the SAME bonus % Max Health hit, sourced from this Snowdrop, whenever
    // the bonded partner lands an Attack, PassiveDamage, or SkillDamage hit on the insect
    // currently carrying his Snow Mark - and only his (see OnIceAttackHit). consumes the mark
    // either way the detonation resolves. subscribed to OnEntityHit rather than OnHit since OnHit
    // only ever fires for DamageTag.Attack hits, and PassiveDamage/SkillDamage-only hits (no
    // Attack tag) still need to qualify here
    private static readonly DamageTag[] detonatingTags = { DamageTag.Attack, DamageTag.PassiveDamage, DamageTag.SkillDamage };

    private void HandleBoundPartnerHit(EntityEventData data)
    {
        if (data.source != boundPartner) return;
        if (data.tags == null || !System.Array.Exists(data.tags, t => System.Array.IndexOf(detonatingTags, t) >= 0)) return;
        if (data.target is not Insect insect || !insect.IsAlive) return;

        SnowMarkEffect mark = insect.GetEffect<SnowMarkEffect>();
        if (mark == null || mark.source != this) return;

        // detonating with an Attack specifically (as opposed to a Passive/Skill hit) quadruples
        // the % Max Health portion of the bonus - the flat portion is unaffected. 4x rather than
        // 2x because snowMarkDamagePercentBase was halved while keeping the Attack-detonation's
        // own absolute damage unchanged, so the multiplier doubled to compensate
        // the attack of an insect under a bound Poison Shroom's Mind Control isn't his attack: it counts as his Skill hit
        bool isAttack = data.striker is null && System.Array.Exists(data.tags, t => t == DamageTag.Attack);
        float percentMultiplier = isAttack ? 4f : 1f;
        float bonus = SnowMarkFlatDamage + insect.maxHealth * SnowMarkPercent * percentMultiplier;
        SoundMark(insect);
        SnowMarkLight.SetOff(insect);
        DamageMark(insect, bonus);
        insect.RemoveEffect<SnowMarkEffect>();
    }

    // a mark set off sounds at its insect (Tommy, 2026-12-28), killed by it or not; one put on, renewed or run out is silent.
    // a hit that sets off several at once sounds once (a proposal of the prompt)
    private int _markSoundFrame = -1;
    private void SoundMark(Insect insect)
    {
        if (SData == null || _markSoundFrame == Time.frameCount) return;
        _markSoundFrame = Time.frameCount;
        SfxPlayer.Play(SData.markConsumedSound, insect.transform.position);
    }

    // a Snow Mark hit (marking or detonating): against a shield it does MarkShieldMultiplier times its damage to the shield
    // only; health takes the normal hit, and only the part the shield didn't use (Tommy, 2026-12-07: a 100 hit at 400% on
    // a 200 shield breaks it with 50 of the hit, and the other 50 goes to health)
    private void DamageMark(Insect insect, float bonus)
    {
        insect.NextHitShieldMultiplier = MarkShieldMultiplier;
        try { insect.Damage(bonus, DamageType.Magic, ElementalType.Ice, this, SnowMarkCanCrit, bonusTags); }
        finally { if (insect != null) insect.NextHitShieldMultiplier = 1f; }
    }

    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        skillCooldownTimer = skillCooldown;
        // his beam is still on: it only starts its time over
        if (IceBeamActive)
        {
            ApplyEffect(new IceBeamEffect(this, skillDuration, 1, this));
            UpdateStats();
            return;
        }
        // a snowball still in his hand stays there, and that attack comes back as his beam's first
        if (_throwDue)
        {
            _throwDue = false;
            _throwTarget = null;
            attackCooldownTimer = attackCooldown;
        }
        // he winds up first (1.3 seconds, a proposal of the prompt); his body calls BeginIceBeam once it is done
        float windUp = (MoveFrames[(int)Move.ChargeStart] + MoveFrames[(int)Move.BeamStart]) * FrameTime;
        ApplyEffect(new ChannelingEffect(this, windUp + 0.2f, 1, this));
        StartMove(Move.ChargeStart);
        (_charge ??= new IceCharge(this)).Begin();
        // as fast as the game, as the wind up is, but always at its own pitch (Tommy, 2026-12-28)
        if (data != null) _chargeSound = HeldSound.Play(data.skillSound, transform, Mathf.Clamp(Time.timeScale, 0.5f, 4f));
    }

    // his charge sound (Tommy, 2026-12-28) plays once, as the wind up begins, not again when the beam is only renewed. stunned or
    // frozen in the middle of it, it fades out (a proposal of the prompt)
    private HeldSound _chargeSound;
    protected override bool PlaysSkillSoundOnCast => true;

    // the wind up is over: the skill's time starts with the beam, so he loses none of it
    private void BeginIceBeam()
    {
        RemoveEffect<ChannelingEffect>();
        ApplyEffect(new IceBeamEffect(this, skillDuration, 1, this));
        UpdateStats();
        StartMove(Move.BeamLoop);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): his bonded partner is attacking his marked insect (it can reach
    // the insect carrying his Snow Mark and sees it past obstacles, unless it's a lobber), which always clears the bar, or
    // the insects in his own reach score 3 or more (SnowdropData.autoCastMinScore 3)
    public override AutoCastPlan PlanAutoCast()
    {
        float inReach = AutoCastAim.ReachableScore(this);
        Insect mark = FindCurrentMark();
        Plant partner = BoundPartner;
        if (mark != null && partner != null && partner.IsAlive && partner.CanReachInsect(mark) && AutoCastAim.Hittable(mark, partner))
            return AutoCastPlan.Now(Mathf.Max(AutoCastMinScore, inReach, 1f), ActivateSkill);
        return inReach > 0f ? AutoCastPlan.Now(inReach, ActivateSkill) : default;
    }

    // click Bond to pick any plant on the field to link with, click again to break the bond.
    // clicking itself is silently rejected and stays in targeting mode - spamming clicks on an
    // invalid plant never confirms anything
    public override void ToggleBond()
    {
        if (boundTile != null)
        {
            boundTile = null;
            return;
        }
        SkillTargetingManager.instance.BeginPlantTargeting(OnBondTargetConfirmed, this);
    }

    private void OnBondTargetConfirmed(Plant targetPlant)
    {
        if (targetPlant == null) return; // cancelled
        // Snow Bond is exclusive: can't bond another Snowdrop, and a plant already bonded to
        // a DIFFERENT Snowdrop can't be bonded again until that bond is released
        if (targetPlant == this || targetPlant is Snowdrop || IsBoundByAnotherSnowdrop(targetPlant))
        {
            SkillTargetingManager.instance.BeginPlantTargeting(OnBondTargetConfirmed, this);
            return;
        }
        boundTile = targetPlant.occupiedTile;
        boundSharer = targetPlant.SharesTile;
        // his bind plays once (a proposal of the prompt); an attack or his skill cuts it short
        _bondSoundDue = true;
        if (_move is Move.Idle or Move.SkillEnd or Move.Bind)
        {
            StartMove(Move.Bind);
            _bondWaits = true;
        }
        else SoundBond();
    }

    // how the bond looks (Tommy's Snow Bond 1, 2027-01-02, GD - Snowdrop Ice Prompt): it grows from his feet to the other plant's once the roots
    // come up in his bind, or at once when that doesn't play or is cut short, and when the bond links up again by itself (claude's
    // reading). it fades once there is no one at the other end
    private const float BondGrowsAt = 0.55f;
    private bool _bondWaits;
    private SnowBondLight _bondLight;

    private void ShowBond()
    {
        if (_bondWaits && (_move != Move.Bind || _moveFrame * FrameTime >= BondGrowsAt)) _bondWaits = false;
        Plant to = boundPartner != null && boundPartner.IsAlive && !_bondWaits ? boundPartner : null;
        if (_bondLight != null && !ReferenceEquals(_bondLight.To, to)) EndBondLight();
        if (_bondLight == null && to != null) _bondLight = new SnowBondLight(this, to);
    }

    private void EndBondLight()
    {
        _bondLight?.End();
        _bondLight = null;
    }

    // a bond the player makes is heard once (Tommy, 2026-12-28), as he dives into the snow and the roots come up, half a second
    // into his bind (a proposal of the prompt), or at once when his bind doesn't play or is cut short. silent when a bond is
    // released or links up again by itself (ResyncBond)
    private const float BondSoundFrame = 5f;
    private bool _bondSoundDue;

    private void SoundBond()
    {
        _bondSoundDue = false;
        if (SData != null) SfxPlayer.Play(SData.bondSound, transform.position);
    }

    private bool IsBoundByAnotherSnowdrop(Plant candidate)
    {
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == this || plant is not Snowdrop other) continue;
            if (other.BoundPartner == candidate) return true;
        }
        return false;
    }

    // re-resolves whichever plant currently occupies boundTile every frame (cheap: a reference
    // compare, only doing real work when the occupant actually changed), keeps the
    // Entity.OnEntityHit subscription pointed at that live instance, and keeps its
    // forcedPriorityTarget synced to whichever insect currently carries this Snowdrop's own
    // Snow Mark (if any)
    private void ResyncBond()
    {
        // the Leaf Assassin takes his bond along when he moves to another tile, unless it was just broken (ToggleBond takes the tile away)
        if (boundTile != null && boundSharer && boundPartner != null && boundPartner.occupiedTile != null) boundTile = boundPartner.occupiedTile;
        Plant current = boundTile != null ? Plant.GetPlantOnTile(boundTile, boundSharer) : null;

        bool boundPartnerGone = boundPartner == null;
        if (boundPartnerGone || current != boundPartner)
        {
            if (!boundPartnerGone) Unbind();
            // a partner that died or was removed reads as null, so Unbind never ran for it: take
            // the hit handler off here too, or every new partner added one more
            SetPartnerHitSubscription(false);
            boundPartner = current;
            if (boundPartner != null)
            {
                SetPartnerHitSubscription(true);
                boundPartner.ApplyEffect(new SnowBondHasteEffect(boundPartner, this, this));
            }
        }

        if (boundPartner != null)
            boundPartner.forcedPriorityTarget = FindCurrentMark();
    }

    // the insect with his mark that his partner goes for first. several can carry one at once (his second shot's, and the
    // ones his Ice Beam hits at its max level), so one the partner can reach comes before the ones it can't
    private Insect FindCurrentMark()
    {
        Insect marked = null;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive) continue;
            SnowMarkEffect mark = insect.GetEffect<SnowMarkEffect>();
            if (mark == null || mark.source != this) continue;
            if (boundPartner == null || !boundPartner.IsAlive || boundPartner.CanReachInsect(insect)) return insect;
            if (marked == null) marked = insect;
        }
        return marked;
    }

    private bool _partnerHitSubscribed;

    private void SetPartnerHitSubscription(bool on)
    {
        if (on == _partnerHitSubscribed) return;
        _partnerHitSubscribed = on;
        if (on) Entity.OnEntityHit += HandleBoundPartnerHit;
        else Entity.OnEntityHit -= HandleBoundPartnerHit;
    }

    private void Unbind()
    {
        SetPartnerHitSubscription(false);
        if (boundPartner == null) return;
        if (boundPartner.forcedPriorityTarget != null) boundPartner.forcedPriorityTarget = null;
        boundPartner.RemoveEffect<SnowBondHasteEffect>(this);
        boundPartner = null;
    }

    // while this Snowdrop is selected, outline its bonded partner in icy blue and show its range
    // circle too, so it's obvious at a glance which plant is linked (mirrors Calendula/Carrot)
    private void UpdateBondHighlight()
    {
        Plant desired = IsSelected ? boundPartner : null;
        if (_bondHighlighted != null && _bondHighlighted != desired)
        {
            _bondHighlighted.ClearHighlight();
            _bondHighlighted.ShowExternalRangeCircle(false);
        }
        if (desired != null)
        {
            desired.SetHighlight(BondHighlightColor);
            // at max level he targets through its range himself, so its circle's red part is what he can't see
            // from where he stands (Tommy, 2026-12-06)
            desired.ShowExternalRangeCircle(true, IsPath2Maxed ? this : null);
        }
        _bondHighlighted = desired;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityKilled -= OnAnyEntityKilled;
        EndBondLight();
        Unbind();
        if (_bondHighlighted != null)
        {
            _bondHighlighted.ClearHighlight();
            _bondHighlighted.ShowExternalRangeCircle(false);
        }
    }

    public override BondState CaptureBondState() => new BondState { partnerTile = boundTile, partnerSharesTile = boundSharer };

    public override void RestoreBondState(BondState state)
    {
        if (state.partnerTile == null) return;
        boundTile = state.partnerTile;
        boundSharer = state.partnerSharesTile;
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + (SData?.path1AttackDamagePerLevel ?? 3f) * level;
        baseAttackSpeed  = data.baseAttackSpeed  + (SData?.path1AttackSpeedPerLevel  ?? 0.05f) * level;
        baseAttackRange  = data.baseAttackRange  + (SData?.path1AttackRangePerLevel  ?? 0.2f)  * level;
    }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (SData?.iceBeamDurationPerLevel ?? 1f) * level;
    }

    public override string GetName() => TitleName("#00FFFF");

    // a sinister ice warlock, he/him, and a kid, younger than the acorn knight (Tommy, 2026-12-28)
    public override string GetDescription() =>
        $"The {GetName()} is a sinister little ice warlock who marks his prey for his bonded partner to finish off.";

    public override string GetAttackDescription() =>
        $"Fires a magical snowball at his target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetPassiveDescription() =>
        $"Bond with a plant, excluding other <color=#00FFFF><b>Snowdrops</b></color> or other plants already bound.\n\n" +
        $"Attacks against unmarked targets deal <color=#00FFFF><b>{SnowMarkFlatDamage:F0}</b></color> + <color=#00FFFF><b>{(SnowMarkPercent - SnowMarkPercentMP) * 100f:F1}%</b></color> [<color=#FFB6C1><b>+{SnowMarkPercentMP * 100f:F1}%</b></color>] of its <color=red><b>Max Health</b></color> as {PlantData.DamageTypeLabel(damageType)}, and apply <color=#00FFFF><b>Snow Mark</b></color> for <color=green><b>{SnowMarkDuration:F0}s</b></color> <color=#FF80C0><b>On-Hit</b></color>.\n\n" +
        $"The bonded plant will target at highest priority the <color=#00FFFF><b>Snow Marked</b></color> insect. Direct damage inflicted by the bonded plant against the <color=#00FFFF><b>Marked</b></color> insect detonates the <color=#00FFFF><b>Snow Mark</b></color>, dealing <color=#00FFFF><b>{SnowMarkFlatDamage:F0}</b></color> + <color=#00FFFF><b>{SnowMarkPercent * 100f:F1}%</b></color> of the target's <color=red><b>Max Health</b></color> as {PlantData.DamageTypeLabel(damageType)}. If the detonation was dealt by an <color=#00FFFF><b>Attack</b></color>, deal <color=#00FFFF><b>{SnowMarkPercent * 400f:F1}%</b></color> <color=red><b>Max Health</b></color> instead.\n\n" +
        $"<color=#00FFFF><b>Snow Mark</b></color> deals <color=green><b>{MarkShieldMultiplier * 100f:F0}%</b></color> damage to <color=grey><b>Shields</b></color>.";

    public override string GetSkillDesription() =>
        $"{GetName()}'s attacks become an <color=#00FFFF><b>Ice Beam</b></color> for <color=green><b>{skillDuration:F0}s</b></color>, within which his Attack Speed is fixed at <color=green><b>{IceBeamAttackSpeed:F1}</b></color>.";

    public override string GetPath1Name() => "Frost Shot";
    public override string GetPath2Name() => "Snow Mark";
    public override string GetPath3Name() => "Ice Beam";

    public override string GetPath1Description(bool details = false)
    {
        float adpl = SData?.path1AttackDamagePerLevel ?? 3f;
        float aspl = SData?.path1AttackSpeedPerLevel ?? 0.05f;
        float arpl = SData?.path1AttackRangePerLevel ?? 0.2f;
        string desc = details
            ? $"Fires a magical snowball at his target, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{arpl:F1}</b></color> per level. [<color=green><b>+{arpl * effectivePath1Level:F1}</b></color>]\n\n" +
               $"{Level5Section(path1Level, "+1 Attack target count.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float flatpl = SData?.snowMarkFlatDamagePerLevel ?? 6f;
        float pctpl  = SData?.snowMarkDamagePercentPerLevel ?? 0.01f;
        string desc = details
            ? $"Bond with a plant, excluding other <color=#00FFFF><b>Snowdrops</b></color> or other plants already bound.\n\n" +
              $"Attacks against unmarked targets deal <color=#00FFFF><b>[({SData?.snowMarkFlatDamageBase ?? 12f:F0}) + ({flatpl:F0}/Lvl.)]</b></color> + <color=#00FFFF><b>[({(SData?.snowMarkDamagePercentBase ?? 0.02f) * 100f:F1}%) + ({pctpl * 100f:F1}%/Lvl.) + <color=#FFB6C1>{(SData?.snowMarkDamagePercentMP ?? 0.01f) * 100f:F0}% Magic Power</color>]</b></color> of its <color=red><b>Max Health</b></color> as {PlantData.DamageTypeLabel(damageType)}, and apply <color=#00FFFF><b>Snow Mark</b></color> for <color=green><b>{SnowMarkDuration:F0}s</b></color> <color=#FF80C0><b>On-Hit</b></color>.\n\n" +
              $"The bonded plant will target at highest priority the <color=#00FFFF><b>Snow Marked</b></color> insect. Direct damage inflicted by the bonded plant against the <color=#00FFFF><b>Marked</b></color> insect detonates the <color=#00FFFF><b>Snow Mark</b></color>, dealing the same bonus as <color=red><b>Max Health</b></color> {PlantData.DamageTypeLabel(damageType)}. If the detonation was dealt by an <color=#00FFFF><b>Attack</b></color>, deal quadruple that <color=red><b>Max Health</b></color> percentage instead.\n\n" +
              $"<color=#00FFFF><b>Snow Mark</b></color> deals <color=green><b>[({(SData?.markShieldMultiplierBase ?? 2f) * 100f:F0}%) + ({(SData?.markShieldMultiplierPerLevel ?? 0.4f) * 100f:F0}%/Lvl.)]</b></color> damage to <color=grey><b>Shields</b></color>."
            : GetPassiveDescription();
        return $"Special:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase damage by <color=green><b>{flatpl:F0}</b></color> per level. [<color=green><b>+{flatpl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase <color=red><b>Max Health</b></color> damage by <color=green><b>{pctpl * 100f:F1}%</b></color> per level. [<color=green><b>+{pctpl * effectivePath2Level * 100f:F1}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, "Snowdrop can target insects within the bonded plant's attack radius.\n\n<color=#00FFFF><b>Ice Beam</b></color>'s range cap is removed.")}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float durpl = SData?.iceBeamDurationPerLevel ?? 1f;
        float aspl = SData?.iceBeamAttackSpeedPerLevel ?? 0.4f;
        string desc = details
            ? $"{GetName()}'s attacks become an <color=#00FFFF><b>Ice Beam</b></color> for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> seconds, within which his Attack Speed is fixed at <color=green><b>[({(SData?.iceBeamAttackSpeed ?? 3f):F0}) + ({aspl:F1}/Lvl.)]</b></color>."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase duration by <color=green><b>{durpl:F0}</b></color> second per level. [<color=green><b>+{durpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase Attack Speed by <color=green><b>{aspl:F1}</b></color> per level. [<color=green><b>+{aspl * effectivePath3Level:F1}</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"<color=#00FFFF><b>Ice Beam</b></color> extends infinitely and can hit up to <color=green><b>{IceBeamMostHits}</b></color> insects.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
