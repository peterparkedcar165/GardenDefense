using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PoisonShroom : Shooter
{
    private PoisonShroomData PSData => data as PoisonShroomData;

    // NEUROTOXIN, what his attack puts on an insect (Tommy, 2026-12-25, NeurotoxinEffect): it lasts the data's seconds plus the
    // Plant Growth node's (neurotoxinDurationAdder, PlantStatApplier.NeurotoxinDurationFlat), and a tick deals his Attack Damage
    // divided by 6 however long that is
    public float neurotoxinDurationAdder;
    public float NeurotoxinDuration => (PSData?.baseNeurotoxinDuration ?? 6f) + neurotoxinDurationAdder;
    private float NeurotoxinDivisor => Mathf.Max(0.01f, PSData?.neurotoxinDamageDivisor ?? 6f);
    public float NeurotoxinTickDamage => attackDamage / NeurotoxinDivisor;

    // his passive (Tommy, 2026-12-25: "Neurotoxin deals an extra ... Magic Damage every tick", "it was supposed to be the Current
    // Health damage"): the share of the insect's current health every tick deals on top. the numbers are Tommy's, 2026-12-26.
    // its other half, his psychic sense, is at NeedsLineOfSight
    public float NeurotoxinHealthShare => ((PSData?.baseNeurotoxinHealthShare ?? 0.012f) + (PSData?.path2NeurotoxinHealthSharePerLevel ?? 0.004f) * effectivePath2Level) * (1f + passiveDamage);

    // CONTAGION, his Passive's max level (Tommy, 2026-12-25: "maxlevelbonus passive: the current contagion mechanic"; it was the
    // passive itself, and Confusion the max level): how far and to how many insects a dying insect's Neurotoxin spreads
    public float ContagionRange => PSData?.contagionRange ?? 1.5f;
    public int ContagionTargets => Mathf.Max(0, PSData?.contagionTargets ?? 1);

    // MIND CONTROL, his skill (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt; it was the poison field, whose
    // PoisonField, PoisonBlob and prefabs nothing uses any more): how many insects can be his at once (the prompt's 3,
    // proposal), and what each Skill level adds to the one he takes (proposal)
    public int MaxControlled => Mathf.Max(1, PSData?.maxControlled ?? 3);
    public float ControlledAttackBonus => (PSData?.path3ControlledAttackPerLevel ?? 0.1f) * effectivePath3Level;
    public float ControlledHealthBonus => (PSData?.path3ControlledHealthPerLevel ?? 0.1f) * effectivePath3Level;

    // reused by FindTarget on every call (cleared first) so targeting makes no garbage; only
    // read during that call, never handed out or kept
    private readonly List<Insect> _freshScratch = new List<Insect>(), _allScratch = new List<Insect>();

    // skill tree node unlock ids. the first two changed the poison field, so they do nothing since Mind Control replaced it
    // (2026-12-25), until Tommy picks what they become
    public const string LingeringToxinsUnlock   = "poison_field_lingering";
    public const string DelayedBloomUnlock      = "poison_field_delayed_bloom";
    public const string InstantSkillUnlock      = "poison_instant_skill";
    public const string ToxicCatalystUnlock     = "poison_toxic_catalyst";
    public const string ExecutionersBloomUnlock = "poison_executioners_bloom";

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        SetUpFloat();

        // LoadData already applied any skill tree path1LevelAdder/path3LevelAdder ("+1 Effective X
        // Point" nodes) and recomputed effectivePath1/3Level from them, so re-running these hooks
        // here bakes that virtual level straight into attackDamage/skillDuration/etc. - at level 0
        // (the common case with no adder) this reduces to exactly the plain base values these
        // lines used to assign directly. Path2Upgrade is a no-op for PoisonShroom (its Path2
        // scaling reads effectivePath2Level live, NeurotoxinHealthShare), so it's skipped here
        OnPath1Upgrade(effectivePath1Level);
        OnPath3Upgrade(effectivePath3Level);

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    protected override void Update()
    {
        base.Update();
        Float();
        HoldIdle();
    }

    // after the animator has put up this frame's sprite, so the lit eyes never show over closed lids
    private void LateUpdate() => TickEyes();

    // HIS IDLE (Tommy, 2026-12-25, GD - Poison Shroom Idle Animation Prompt): poisonshroom_idle.png, 16 frames at 150 ms. his
    // tentacles' movement plays twice in it and he blinks once, nothing else on him moves. the clip only changes his sprite;
    // his float stays in Float. a loop is as long as his bob, and each one starts it where its own bob starts, so several of
    // him don't blink together
    private static readonly int IdleState = Animator.StringToHash("Idle");

    protected override void Start()
    {
        base.Start();
        if (bodyAnimator != null) bodyAnimator.Play(IdleState, 0, Mathf.Repeat(_floatClock / FloatPeriod, 1f));
    }

    // it holds its frame while his float holds, stunned. Frozen Solid stops it and sets it going again by itself
    // (FrozenSolidEffect), so it is left alone then
    private void HoldIdle()
    {
        if (bodyAnimator == null || IsFrozenSolid) return;
        float speed = IsStunned ? 0f : 1f;
        if (bodyAnimator.speed != speed) bodyAnimator.speed = speed;
    }

    // he floats (Tommy, 2026-12-25: "the poison shroom will be floating, but not too high so it doesn't obstruct plants on the
    // tile above"; then higher twice, his shadow "about at 35% of the height of the tile" and he "a little bit" higher over it;
    // "the bobbing should be smooth rather than snapping"). in the prefab his shadow lies 0.15 under his tile's middle, 35% up
    // it, and his Visual rests 24 px over the middle (Claude's number): his tentacles hang about 10 px over the shadow, and his
    // cap reaches 17 px into the tile above, no further than the feet of a plant there. he bobs smoothly FloatPixels up and
    // down over FloatPeriod seconds of game time, his shadow a little smaller while he is up; each one starts somewhere in the
    // bob, and it holds while he is stunned or frozen solid (Claude's picks)
    private const float FloatPixels = 2f, FloatPeriod = 2.4f, FloatPixelsPerUnit = 64f, ShadowShrinkPerPixel = 0.04f;
    // about where the look of a plant that stands on its tile rests, over the tile's middle
    private const float StandingHeight = 10f / 64f;
    private Transform _floatBody, _floatShadow;
    private float _floatHeight, _floatClock, _floatBob;
    private Vector3 _floatShadowScale;

    // what follows him follows his body (Entity.BodyLift; Tommy: "all visuals that follow the poison shroom should actually
    // follow it"): how much higher it floats than a standing plant's, bob and all, for what goes round it or flies to it
    // (Calendula's wisps), and his Visual for what is stuck onto him
    public override Vector3 BodyLift => new Vector3(0f, _floatHeight + _floatBob, 0f);
    public override Transform BodyTransform => _floatBody != null ? _floatBody : transform;

    private void SetUpFloat()
    {
        _floatBody = transform.Find("Visual");
        _floatShadow = transform.Find("Shadow");
        if (_floatBody != null) _floatHeight = _floatBody.localPosition.y - StandingHeight;
        if (_floatShadow != null) _floatShadowScale = _floatShadow.localScale;
        _floatClock = Random.value * FloatPeriod;
    }

    private void Float()
    {
        if (_floatBody == null) return;
        if (!IsStunned && !IsFrozenSolid) _floatClock += Time.deltaTime;
        float pixels = Mathf.Sin(_floatClock * 2f * Mathf.PI / FloatPeriod) * FloatPixels;
        // only the bob's own change is added, so anything else that moves his Visual (a pot's lift, SitInPot) stays
        float bob = pixels / FloatPixelsPerUnit;
        _floatBody.localPosition += new Vector3(0f, bob - _floatBob, 0f);
        _floatBob = bob;
        if (_floatShadow != null)
        {
            float shrink = 1f - ShadowShrinkPerPixel * pixels;
            _floatShadow.localScale = new Vector3(_floatShadowScale.x * shrink, _floatShadowScale.y * shrink, _floatShadowScale.z);
        }
    }

    // HIS ATTACK (Tommy, 2026-12-25: "Attacks the mind of a targeted insect, dealing X Magic Damage and applying Neurotoxin",
    // "similar to Confusion in pokemon, the psychic move. its a non-projectile"): the hit lands on the insect HitDelay after
    // he unleashes it, with nothing flying to it and nothing in the way of it (he needs no line of sight). it deals his Attack
    // Damage and fires on hit effects (Floral Glow and Ablaze, Entity.HandleOnHitEffects). if it doesn't miss, OnMindHit
    private static readonly DamageTag[] MindTags = { DamageTag.Attack, DamageTag.SingleTarget };

    // PSYCHIC SENSE, the other half of his passive (Tommy, 2026-12-25: "detects the presence of foes through his psychic powers,
    // allowing him to attack past obstacles", "this makes it so that he can target anybody within his attack range"): he needs
    // no line of sight, and the dark takes nothing off his range ("make it so that he also doesnt get the reduced attack range
    // in darkness", which his texts leave out on purpose: "not going to mention it"), so the circle that shows the halved range
    // is off too. Mind Control reaches as far (InMindsReach). only an insect under the ground is out of reach, no hit of his
    // gets down there. he stays a Shooter for his targeting and his tag in Discoveries
    public override bool NeedsLineOfSight => false;
    public override bool ShowDarkCircle => false;
    public override bool IsValidNightTarget(Insect insect, float distance) =>
        !cannotTargetInsects && (!insect.isBurrowed || DetectsBurrowed);

    // no Twin Pod any more: it only works for projectile attacks (Tommy, 2026-12-25)
    public override bool FiresTwinShots => false;

    protected override void Shoot(Vector3 target)
    {
        GameObject picked = FindTarget();
        Insect insect = picked != null ? picked.GetComponent<Insect>() : null;
        if (insect == null || !insect.IsAlive) return;
        FlashEyes();
        MindAfterimage.Show(this, MainRenderer, OwnAfterimageGrowth, OwnAfterimageLength);
        LitHighlight.Flash(this, MainRenderer, AttackPink, OwnAfterimageLength);
        // a psychic ring opens on him, and one closes on the insect just as the hit lands (Tommy, 2026-12-26, MindRing)
        MindRing.Open(this, ringSprite);
        MindRing.Close(this, insect, ringSprite, HitDelay);
        StartCoroutine(HitAfterDelay(insect));
    }

    // Tommy, 2026-12-25: "add the same afterimage on the poison shroom himself the moment he attacks, but with a strength of
    // 1.2". its 0.8 seconds are twice the hit's delay, so it is at its biggest as the hit lands. the target's has a length of
    // its own (MindAfterimage.Length)
    private const float OwnAfterimageGrowth = 1.2f, OwnAfterimageLength = 0.8f;

    // Tommy, 2026-12-25: "when the poison shroom attacks, please give it a slight pink highlight. (affected by light)": it comes
    // and goes with his afterimage (LitHighlight). the pink of the Magic and On-Hit texts (Claude's pick)
    private static readonly Color AttackPink = new Color32(0xFF, 0x80, 0xC0, 0xFF);

    // Tommy, 2026-12-25: "the attack will have a 0.4 delay before it can hit the target". his sound (data.attackSound,
    // psychic_soft, Tommy's) plays as he unleashes it, a swell that is loudest as the hit lands
    private float HitDelay => Mathf.Max(0f, PSData?.attackHitDelay ?? 0.4f);

    // once unleashed it lands on its insect wherever that one went meanwhile, his being stunned doesn't stop it either. if
    // that insect died, turned friendly, burrowed or was picked up since, it lands on whoever his targeting picks now
    private IEnumerator HitAfterDelay(Insect insect)
    {
        if (HitDelay > 0f) yield return WaitUnfrozen(HitDelay);
        if (!IsAlive) yield break;
        if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed || insect.carriedBy != null)
        {
            GameObject again = FindTarget();
            insect = again != null ? again.GetComponent<Insect>() : null;
        }
        if (insect == null || !insect.IsAlive) yield break;
        insect.Damage(attackDamage, damageType, elementalType, this, true, MindTags);
    }

    // the hit landed and the insect lives (Entity.HandleOnHitEffects): Neurotoxin, and the afterimage of the insect swelling and
    // settling back (MindAfterimage, Tommy: "when it deals the damage, there's an afterimage of the target that grows up and back
    // down"). his pink highlight comes and goes with it (Tommy: "i want it on the targeted insect too when it gets attacked")
    public void OnMindHit(Insect insect)
    {
        MindAfterimage.Show(insect);
        LitHighlight.Flash(insect, insect.MainRenderer, AttackPink, MindAfterimage.Length);
        insect.ApplyEffect(new NeurotoxinEffect(insect, NeurotoxinDuration, this));
    }

    // his eyes light up as he does it (the prompt's, placeholder art: eyeFlashSprite, only his eye pixels, brighter), over
    // his sprite, turned with it. drawn for open eyes, so not on the frames of his idle he blinks on (blinkFrames, 8 to 10)
    private const float EyeFlashTime = 0.3f;
    [SerializeField] private Sprite eyeFlashSprite;
    // the ring of his attack and of Mind Control (Tommy's art, MindRing)
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Sprite[] blinkFrames;
    private SpriteRenderer _eyes;
    private float _eyeFlashLeft;

    private void FlashEyes()
    {
        if (eyeFlashSprite == null || _floatBody == null) return;
        if (_eyes == null)
        {
            GameObject go = new GameObject("Eye Flash");
            go.layer = _floatBody.gameObject.layer;
            go.transform.SetParent(_floatBody, false);
            _eyes = go.AddComponent<SpriteRenderer>();
            _eyes.sprite = eyeFlashSprite;
        }
        _eyeFlashLeft = EyeFlashTime;
        TickEyes();
    }

    private void TickEyes()
    {
        if (_eyes == null) return;
        _eyeFlashLeft = Mathf.Max(0f, _eyeFlashLeft - Time.deltaTime);
        SpriteRenderer body = MainRenderer;
        _eyes.enabled = _eyeFlashLeft > 0f && body != null && body.enabled
            && (blinkFrames == null || System.Array.IndexOf(blinkFrames, body.sprite) < 0);
        if (!_eyes.enabled) return;
        _eyes.flipX = body.flipX;
        _eyes.sortingLayerID = body.sortingLayerID;
        _eyes.sortingOrder = body.sortingOrder + 1;
        float lit = Mathf.Sin(Mathf.Clamp01(_eyeFlashLeft / EyeFlashTime) * Mathf.PI);
        _eyes.color = new Color(1f, 1f, 1f, lit);
    }

    // whom his mind goes for (Claude's pick, proposal, 2026-12-25; before Toxin stacked he spread his spores the same way): his
    // forced target first; then an insect without his Neurotoxin, so it gets round the crowd; when they all have it, any of
    // them. his targeting mode picks among them
    protected override GameObject FindTarget()
    {
        if (forcedPriorityTarget != null && forcedPriorityTarget.IsAlive)
        {
            GameObject forced = base.FindTarget();
            if (forced != null && forced == forcedPriorityTarget.gameObject) return forced;
        }

        List<Insect> fresh = _freshScratch, all = _allScratch;
        fresh.Clear();
        all.Clear();
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float distance = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position));
            if (!IsWithinAttackRange(insect, distance) || !IsValidNightTarget(insect, distance) || !InSight(insect)) continue;
            all.Add(insect);
            // one that runs out before a hit unleashed now lands is as good as none
            NeurotoxinEffect own = FindOwnNeurotoxin(insect);
            if (own == null || own.duration <= HitDelay) fresh.Add(insect);
        }
        if (all.Count == 0) return null;
        return PickByTargeting(fresh.Count > 0 ? fresh : all);
    }

    private NeurotoxinEffect FindOwnNeurotoxin(Insect insect)
    {
        foreach (StatusEffect e in insect.activeEffects)
            if (e is NeurotoxinEffect neurotoxin && neurotoxin.source == this) return neurotoxin;
        return null;
    }

    // Contagion, at his max Passive level: an insect with his Neurotoxin died (NeurotoxinEffect.OnTargetDied). it spreads to the
    // nearest insects within his contagion range of it, each getting it for its full duration as the spore puff carrying it
    // lands (ContagionPuff, placeholder art)
    public void SpreadContagion(Insect dying)
    {
        int count = ContagionTargets;
        if (!IsPath2Maxed || dying == null || count <= 0) return;
        Vector3 from = dying.transform.position;
        float range = ContagionRange;
        List<(Insect insect, float distance)> near = UnityEngine.Pool.ListPool<(Insect, float)>.Get();
        try
        {
            foreach (Insect insect in Insect.allInsects)
            {
                if (insect == null || insect == dying || !insect.IsAlive || insect.team == Team.Friendly) continue;
                float distance = Vector3.Distance(from, insect.transform.position);
                if (distance <= range) near.Add((insect, distance));
            }
            near.Sort((a, b) => a.distance.CompareTo(b.distance));
            Vector3 start = dying.GetAimPoint();
            for (int i = 0; i < near.Count && i < count; i++)
            {
                Insect receiver = near[i].insect;
                ContagionPuff.Launch(start, receiver, () =>
                {
                    if (this == null || receiver == null || !receiver.IsAlive) return;
                    receiver.ApplyEffect(new NeurotoxinEffect(receiver, NeurotoxinDuration, this));
                });
            }
        }
        finally
        {
            UnityEngine.Pool.ListPool<(Insect, float)>.Release(near);
        }
    }

    private GameObject PickByTargeting(List<Insect> candidates)
    {
        switch (targeting)
        {
            case TARGETING.Nearest:   return FindNearest(candidates);
            case TARGETING.Last:      return FindLast(candidates);
            case TARGETING.Strongest: return FindStrongest(candidates);
            case TARGETING.Fastest:   return FindFastest(candidates);
            case TARGETING.Slowest:   return FindSlowest(candidates);
            default:                  return FindBySharedTargeting(candidates);
        }
    }

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + level * (PSData?.path1AttackDamagePerLevel ?? 4f);
        baseAttackSpeed  = data.baseAttackSpeed  + level * (PSData?.path1AttackSpeedPerLevel  ?? 0.06f);
        baseAttackRange  = data.baseAttackRange  + level * (PSData?.path1AttackRangePerLevel  ?? 0.1f);
    }

    public override void OnPath2Upgrade(int level) { }

    public override void UpdateStats()
    {
        // Executioner's Bloom trades Total Attack Damage for bonus Neurotoxin damage against
        // low-health insects (applied only in NeurotoxinEffect).
        // attackDamageTotalMultiplier is an input to base.UpdateStats()'s formula, so it's
        // toggled around the call like AcornKnight's defensive-stance speed penalty, rather than post-multiplying
        // the already-computed attackDamage
        bool executionersBloom = SkillTreeManager.HasUnlock(this, ExecutionersBloomUnlock);
        float damagePenalty = executionersBloom ? -0.25f : 0f;
        attackDamageTotalMultiplier += damagePenalty;

        base.UpdateStats();

        attackDamageTotalMultiplier -= damagePenalty;
    }

    // his skill's levels are read as he casts it (ControlledAttackBonus, ControlledHealthBonus)
    public override void OnPath3Upgrade(int level) { }

    // while he is selected the insect his mind goes for is outlined in purple (Tommy, 2026-12-25: "when selecting the poison
    // shroom in game, please highlight its target in purple"), the purple his name is written in
    private static readonly Color TargetColour = new Color32(0xA0, 0x20, 0xF0, 0xFF);

    // and as thick as his own white outline: as thin as the other plants' red one the purple hardly showed on the insects
    // (Tommy, 2026-12-25, asked for it again: "make it so that when selecting the poison shroom, its target is highlighted in
    // purple")
    protected override bool BoldTargetHighlight => true;

    // cast by hand: a small circle to put on an insect within his attack range. while he aims it only the insect it would
    // take is outlined, in Mind Control's violet, a boss in red as it resists (Claude's pick)
    private const float PickRadius = 0.6f;
    private static readonly Color PickColour = new Color32(0xB0, 0x7C, 0xFF, 0xFF);

    public override void ActivateSkill() =>
        SkillTargetingManager.instance.BeginTargeting(PickRadius, OnTargetConfirmed, transform.position, attackRange);

    private bool AimingSkill => SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsTargetingFor(this);

    // while he aims it shows even if another plant was selected meanwhile
    protected override bool ShowsTargetHighlight => base.ShowsTargetHighlight || AimingSkill;

    protected override Insect GetHighlightInsect() =>
        AimingSkill ? PickAt(SkillTargetingManager.instance.CurrentAim) : base.GetHighlightInsect();

    protected override Color GetTargetHighlightColor(Insect target) =>
        !AimingSkill ? TargetColour : target.IsBoss ? Color.red : PickColour;

    // an insect his mind can reach: a living enemy on the map, in his range (no line of sight, like his attack), not under
    // the ground or carried by another
    private bool InMindsReach(Insect insect) =>
        insect != null && insect.IsAlive && insect.team != Team.Friendly && !insect.isBurrowed && insect.carriedBy == null
        && CanReachInsect(insect) && Tile.At(insect.transform.position) != null;

    // the one nearest the aim, by its feet or its body, or none
    private Insect PickAt(Vector3 at)
    {
        Insect best = null;
        float bestDistance = PickRadius;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!InMindsReach(insect)) continue;
            float distance = Mathf.Min(Vector2.Distance(at, insect.transform.position), Vector2.Distance(at, insect.GetAimPoint()));
            if (distance > bestDistance) continue;
            bestDistance = distance;
            best = insect;
        }
        return best;
    }

    // nothing there, or a boss: said over the spot, and the skill stays ready
    private void OnTargetConfirmed(Vector3 position)
    {
        Insect insect = PickAt(position);
        if (insect == null)
            StatusIndicator.Spawn(position, "No insect here", new Color(0.55f, 0.6f, 0.75f));
        else if (insect.IsBoss)
            StatusIndicator.Spawn(insect.GetAimPoint(), "Bosses resist Mind Control", new Color(1f, 0.45f, 0.4f));
        else
            MindControl(insect);
    }

    // auto cast (Tommy, 2026-12-25: "auto cast picks the strongest insect in range"): the one with the most Max Health, bosses
    // left out, as soon as there is one (PoisonShroomData.autoCastMinScore 1)
    public override AutoCastPlan PlanAutoCast()
    {
        Insect best = null;
        foreach (Insect insect in Insect.allInsects)
            if (InMindsReach(insect) && !insect.IsBoss && (best == null || insect.maxHealth > best.maxHealth)) best = insect;
        return best != null ? AutoCastPlan.At(best.transform.position, AutoCastAim.Score(best), () => MindControl(best)) : default;
    }

    // Mind Control (Tommy, 2026-12-26: "casting the skill uses three rings for both the poison shroom and the insect, and on the
    // last ring hit is when the skill actually hits", "the mind control should not have the after image on the insect"): the
    // cooldown starts here (the prompt's proposal), and the insect is his once its last ring has closed
    private void MindControl(Insect insect)
    {
        if (!InMindsReach(insect) || insect.IsBoss) return;
        skillCooldownTimer = skillCooldown;
        FlashEyes();
        StartCoroutine(TakeOver(insect));
    }

    // until the last ring closes the insect goes on as before, and he can attack meanwhile. if it dies, goes under the ground,
    // is carried off or becomes a friend first, the rings stop and the skill is ready again; leaving his range doesn't save it.
    // if he dies or is dug up it is over too, and his rings go with him (all the prompt's proposals)
    private IEnumerator TakeOver(Insect insect)
    {
        List<MindRing> rings = new List<MindRing>();
        for (int i = 0; i < MindRing.SkillRings; i++)
        {
            rings.Add(MindRing.Open(this, ringSprite, i * MindRing.SkillStagger));
            rings.Add(MindRing.Close(this, insect, ringSprite, MindRing.CloseLength, i * MindRing.SkillStagger));
        }
        for (float t = 0f; t < MindRing.SkillLength;)
        {
            yield return null;
            if (!IsAlive) yield break;
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed || insect.carriedBy != null)
            {
                MindRing.Stop(rings);
                skillCooldownTimer = 0f;
                yield break;
            }
            if (!IsFrozenSolid) t += Time.deltaTime;
        }
        // his for good (MindControlledEffect)
        MakeRoom();
        insect.ApplyEffect(new MindControlledEffect(insect, this, ControlledAttackBonus, ControlledHealthBonus));
    }

    // at the cap, the one turned first dies to make room (the prompt's proposal). counted over the whole field, so a revived
    // Poison Shroom still counts the ones he took before
    private void MakeRoom()
    {
        while (true)
        {
            Insect oldest = null;
            int order = int.MaxValue, count = 0;
            foreach (Insect friend in Insect.friendlyInsects)
            {
                MindControlledEffect hold = friend != null && friend.IsAlive ? friend.GetEffect<MindControlledEffect>() : null;
                if (hold == null || !hold.Counted) continue;
                count++;
                if (hold.Order >= order) continue;
                order = hold.Order;
                oldest = friend;
            }
            if (oldest == null || count < MaxControlled) return;
            oldest.Kill();
        }
    }

    public override string GetName() => TitleName("purple");
    public override string GetPath1Name() => "Neurotoxin";
    public override string GetPath2Name() => "Psychic Sense";
    public override string GetPath3Name() => "Mind Control";

    public override string GetDescription() =>
        $"The {GetName()} poisons the minds of insects from afar.";

    // the attack's and the passive's texts are Tommy's words (2026-12-25), the rest Claude's drafts (he may rewrite them in the
    // Plant Tooltip Editor)
    public override string GetAttackDescription() =>
        $"Attacks the mind of a targeted insect, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} and applying <color=purple><b>Neurotoxin</b></color> for <color=green><b>{NeurotoxinDuration:0.#}</b></color> seconds, which deals <color={PlantData.ElementalColor(elementalType)}><b>{NeurotoxinTickDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} per second.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl    = PSData?.path1AttackDamagePerLevel ?? 4f;
        float aspl    = PSData?.path1AttackSpeedPerLevel ?? 0.06f;
        float rangepl = PSData?.path1AttackRangePerLevel ?? 0.1f;
        string desc = details
            ? $"Attacks the mind of a targeted insect, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)} and applying <color=purple><b>Neurotoxin</b></color> for <color=green><b>{NeurotoxinDuration:0.#}</b></color> seconds, which deals <color={PlantData.ElementalColor(elementalType)}><b>[Attack Damage / {NeurotoxinDivisor:0.#}]</b></color> {PlantData.DamageTypeLabel(damageType)} per second."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:0.##}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:0.##}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"<color=purple><b>Neurotoxin</b></color>'s damage counts as <color=green><b>Attack</b></color> and applies <color=#FF80C0><b>On-Hit</b></color> effects.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPassiveDescription() =>
        $"The {GetName()} detects the presence of foes through his psychic powers, allowing him to attack past obstacles.\n\n<color=purple><b>Neurotoxin</b></color> deals an extra <color={PlantData.ElementalColor(elementalType)}><b>{NeurotoxinHealthShare * 100f:0.##}%</b></color> of the target's <color=red><b>Current Health</b></color> as {PlantData.DamageTypeLabel(damageType)} every tick.";

    public override string GetPath2Description(bool details = false)
    {
        float shareBase = PSData?.baseNeurotoxinHealthShare ?? 0.012f;
        float sharepl   = PSData?.path2NeurotoxinHealthSharePerLevel ?? 0.004f;
        string desc = details
            ? $"The {GetName()} detects the presence of foes through his psychic powers, allowing him to attack past obstacles.\n\n<color=purple><b>Neurotoxin</b></color> deals an extra <color={PlantData.ElementalColor(elementalType)}><b>[({shareBase * 100f:0.##}%) + ({sharepl * 100f:0.##}%/Lvl.)]</b></color> of the target's <color=red><b>Current Health</b></color> as {PlantData.DamageTypeLabel(damageType)} every tick."
            : GetPassiveDescription();
        string maxBonus = $"<color=purple><b>Contagion</b></color>: when an insect with <color=purple><b>Neurotoxin</b></color> dies, <color=purple><b>Neurotoxin</b></color> spreads to the nearest insect within <color=green><b>{ContagionRange:0.##}</b></color> tiles.";
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=purple><b>Neurotoxin</b></color>'s <color=red><b>Current Health</b></color> damage by <color=green><b>{sharepl * 100f:0.##}%</b></color> per level. [<color=green><b>+{sharepl * effectivePath2Level * 100f:0.##}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, maxBonus)}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetSkillDesription() =>
        $"<color=#B07CFF><b>Mind Control</b></color>: takes over the mind of an insect in range, turning it into an ally for good. It walks back along its path and attacks other insects. Bosses resist. Up to <color=green><b>{MaxControlled}</b></color> at once.";

    public override string GetPath3Description(bool details = false)
    {
        float adpl = PSData?.path3ControlledAttackPerLevel ?? 0.1f;
        float hppl = PSData?.path3ControlledHealthPerLevel ?? 0.1f;
        return $"Skill:\n\n{GetSkillDesription()}\n\n{UpgradesBreak}" +
               $"Increase the controlled insect's <color=green><b>Attack Damage</b></color> by <color=green><b>{adpl * 100f:F0}%</b></color> per level. [<color=green><b>+{adpl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the controlled insect's <color=red><b>Max Health</b></color> by <color=green><b>{hppl * 100f:F0}%</b></color> per level. [<color=green><b>+{hppl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, "The controlled insect's attacks inflict <color=purple><b>Neurotoxin</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
