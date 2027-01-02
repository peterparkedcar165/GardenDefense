using System.Collections.Generic;
using UnityEngine;

public abstract class FlyingInsect : Insect
{
    // how long an immobilize grounds a flyer past its own end (a knock up: 5 seconds in all)
    public const float GroundAfterImmobilize = 4f;

    // its flying sprite, facing left like the ground one (both mirrored to face right, Insect.ShowFacing)
    [SerializeField] private Sprite spriteFlyLeft;

    public override void AddSprites(List<Sprite> to)
    {
        base.AddSprites(to);
        to.Add(spriteFlyLeft);
    }

    private bool ShowsFlight => isFlying && spriteFlyLeft != null;
    public override Sprite HeadPicture => ShowsFlight ? spriteFlyLeft : base.HeadPicture;
    public override Vector2 HeadShare => ShowsFlight && data != null ? data.headInFlight : base.HeadShare;

    public float flightSpeed; // flight speed is ALWAYS 2x of movementSpeed
    public float flightHeight;
    private float hoverSpeed;
    private float hoverAmplitude;
    private float hoverPhase;
    // its real horizontal velocity while flying, measured each frame, so it can be carried into a fall
    private Vector3 _flightVelocity;
    private Vector3 _lastPosition;

    protected override void Awake()
    {
        base.Awake();
        float baseHeight = data != null ? data.baseFlightHeight : 1.75f;
        flightHeight = Random.Range(baseHeight - 0.2f, baseHeight + 0.2f);
        hoverSpeed = Random.Range(2f, 3f);
        hoverAmplitude = Random.Range(0.075f, 0.125f);
        hoverPhase = Random.Range(0f, Mathf.PI * 2f);
        isFlying = true;
        _lastPosition = transform.position;
        visual = transform.Find("Visual");
        if (visual != null)
        {
            visual.localPosition += new Vector3(0, 0.4f + flightHeight, 0);
        }
    }

    public override void UpdateStats()
    {
        base.UpdateStats();
        {
            flightSpeed = 2f * movementSpeed;
        }
    }

    protected override float GetMoveSpeed() => isFlying ? flightSpeed : movementSpeed;

    public virtual void SetFlight(bool newState)
    {
        bool wasFlying = isFlying;
        isFlying = newState;

        // while flying, obstacle collision is ignored entirely (see Insect.Move's isFlying
        // bypass), so landing can leave it positioned directly on top of one. higher than an obstacle
        // it falls on over it and looks where it comes down (Tommy, 2026-12-28, Insect.ComesDown);
        // lower, push it clear from the obstacle tile's own center so it doesn't end up stuck inside
        // solid geometry
        if (wasFlying && !newState)
        {
            // knocked out of the air: keep flying forward while it falls (see Insect.fallMomentum),
            // capped at its flight speed so a one frame position jump can't fling it
            Vector3 flat = new Vector3(_flightVelocity.x, _flightVelocity.y, 0f);
            fallMomentum = Vector3.ClampMagnitude(flat, flightSpeed);
            if (OverObstacles) LookWhereItComesDown();
            else PushOffObstacleIfLanded();
        }
    }

    private void PushOffObstacleIfLanded()
    {
        Collider2D hit = Physics2D.OverlapCircle(transform.position, 0.15f, ObstacleLayer);
        if (hit == null) return;

        // a cliff's thin wall (CliffBuilder) has no middle to push away from: the insect steps just off
        // the line, on the side it landed on
        if (hit is EdgeCollider2D)
        {
            Vector2 closest = hit.ClosestPoint(transform.position);
            Vector2 away = (Vector2)transform.position - closest;
            if (away.sqrMagnitude < 0.0001f) away = Vector2.down;
            Vector2 off = closest + away.normalized * 0.2f;
            transform.position = new Vector3(off.x, off.y, transform.position.z);
            return;
        }

        Vector3 obstacleCenter = hit.bounds.center;
        Vector2 pushDir = transform.position - obstacleCenter;
        if (pushDir.sqrMagnitude < 0.0001f) pushDir = Vector2.up;
        else pushDir.Normalize();

        float pushDistance = Mathf.Max(hit.bounds.extents.x, hit.bounds.extents.y) + 0.2f;
        transform.position = obstacleCenter + (Vector3)(pushDir * pushDistance);
    }

    // its attack pose shows only in the air (the wasp's is a flying sting); grounded it keeps its ground sprite
    protected override void UpdateFacingSprite() =>
        ShowFacing(!isFlying ? spriteLeft : ShowingAttackPose ? spriteAttackLeft : spriteFlyLeft != null ? spriteFlyLeft : spriteLeft);

    public override void ApplyEffect(StatusEffect effect)
    {
        // a Freeze that Insect.ApplyEffect is about to block outright for an ICryotolerant flyer
        // shouldn't still ground it on the way through
        bool blockedByCryotolerance = this is ICryotolerant && effect is FreezeEffect;
        // the dandelion's cyclone grounds it too (VortexLiftEffect, Tommy, 2026-12-04: the tornado is an immobilize, counted
        // like a stun or airborne); it keeps the ground going while it carries the flyer (DandelionCyclone.Carry)
        if (effect is HardCrowdControl and not BubblePrisonEffect && !blockedByCryotolerance)
        {
            float groundDuration = effect is KnockUpEffect ? 5f : effect.duration + GroundAfterImmobilize;
            // never cut a longer ground that is already running short (e.g. Waterlily's Soaked)
            GroundedEffect existingGround = GetEffect<GroundedEffect>();
            if (existingGround == null || existingGround.duration < groundDuration)
                base.ApplyEffect(new GroundedEffect(this, groundDuration, 1, effect.source));
        }
        base.ApplyEffect(effect);
    }

    protected override void Update()
    {
        base.Update();
        if (isFlying && Time.deltaTime > 0f) _flightVelocity = (transform.position - _lastPosition) / Time.deltaTime;
        _lastPosition = transform.position;
        if (!isDying && isFlying && visual != null && !HasEffect<BubblePrisonEffect>())
        {
            hoverPhase += Time.deltaTime * hoverSpeed;
            Vector3 pos = visual.localPosition;
            pos.y = Mathf.MoveTowards(pos.y, 0.4f + flightHeight + Mathf.Sin(hoverPhase) * hoverAmplitude, 3f * Time.deltaTime);
            visual.localPosition = pos;
        }
    }

    // appended to every flying insect's description (Insect.GetDescription), after cryotolerance and
    // before the (always last) AggressivityLine
    protected string FlyingLine() =>
        $"\n\n<b>Flying:</b> Immobilization effects ground it for the effect's duration + 4 seconds " +
        $"(5 seconds if Knocked Up).";

    protected override string TraitLines() => base.TraitLines() + FlyingLine();
}

// whenever a flying insect is HARD CC'ed, they get grounded, bringing their visual down to their original position
// Grounded will be an effect that when applied, sets flying to false. and on every tick, drops
// the visual Y position until it reaches the position of its gameobject
// when NOT grounded, insect's visual flies up until it reaches its flightHeight
// upon expire of Grounded, isFlying is set back to true.

// now the issue, if an insect is grounded, it will constantly shove its visual downwards, but if it's knocked up, there might be conflict
// or if it's bubbled by the water lily, what to do?