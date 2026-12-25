using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PoisonShroom : Shooter
{
    private PoisonShroomData PSData => data as PoisonShroomData;

    // TOXIN (Tommy, 2026-12-25, GD - Poison Shroom Toxin and Twin Pod Prompt: Toxic Spore renamed Toxin, and it stacks):
    // each hit adds a stack, up to the cap, every new stack starting the duration again (ToxinEffect). its duration is
    // the attack's now (it was the passive's, longer per Passive level): the data's plus the Plant Growth node's flat seconds
    // (toxinDurationAdder, PlantStatApplier.ToxinDurationFlat)
    public float toxinDurationAdder;
    public float ToxinDuration => (PSData?.baseToxinDuration ?? 6f) + toxinDurationAdder;
    public int MaxToxinStacks => Mathf.Max(1, PSData?.maxToxinStacks ?? 5);

    // CONTAGION (his passive, Tommy 2026-12-25): the share of the insect's current health a Toxin stack deals a second,
    // and how far and to how many insects a dying insect's stacks jump (SpreadContagion)
    public float PercentHealthPerStack => (PSData?.basePercentHealthPerStack ?? 0.003f) + (PSData?.path2PercentHealthPerStackPerLevel ?? 0.001f) * effectivePath2Level;
    public float ContagionRange => (PSData?.baseContagionRange ?? 1.5f) + (PSData?.path2ContagionRangePerLevel ?? 0.25f) * effectivePath2Level;
    public int ContagionTargets => Mathf.Max(0, PSData?.contagionTargets ?? 2);

    // CONFUSION (his Passive's max level, Tommy 2026-12-25, GD - Poison Shroom Neurotoxin Prompt; it was Damage Over Time
    // can crit, which the Critical Rot mulch gives): an insect at the Toxin cap walks back along its path for a moment, once
    // every ConfusionCooldown seconds; a boss is slowed instead (ToxinEffect.OnApply asks, ConfusedEffect does it)
    public float ConfusionDuration => PSData?.confusionDuration ?? 1.5f;
    public float ConfusionCooldown => PSData?.confusionCooldown ?? 8f;
    public float ConfusionBossSlow => PSData?.confusionBossSlow ?? 0.5f;

    public void TryConfuse(Insect insect)
    {
        if (!IsPath2Maxed || insect == null || !insect.IsAlive || insect.team == Team.Friendly) return;
        if (Time.time < insect.confusedAgainAt) return;
        insect.confusedAgainAt = Time.time + ConfusionCooldown;
        if (insect.IsBoss)
            insect.ApplyEffect(new SlowEffect(insect, ConfusionDuration, 1, this)
            {
                elementalType = ElementalType.Poison,
                slowness = ConfusionBossSlow + MulchManager.SlowBonusFrom(this),
            });
        else
            insect.ApplyEffect(new ConfusedEffect(insect, ConfusionDuration, this));
    }

    // MIND CONTROL, his skill (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt; it was the poison field, whose
    // PoisonField, PoisonBlob and prefabs nothing uses any more): how many insects can be his at once (the prompt's 3,
    // proposal), and what each Skill level adds to the one he takes (proposal)
    public int MaxControlled => Mathf.Max(1, PSData?.maxControlled ?? 3);
    public float ControlledAttackBonus => (PSData?.path3ControlledAttackPerLevel ?? 0.1f) * effectivePath3Level;
    public float ControlledHealthBonus => (PSData?.path3ControlledHealthPerLevel ?? 0.1f) * effectivePath3Level;

    // reused by FindTarget on every call (cleared first) so targeting makes no garbage; only
    // read during that call, never handed out or kept
    private readonly List<Insect> _freshScratch = new List<Insect>();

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
        // scaling reads effectivePath2Level live in UpdateStats instead), so it's skipped here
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

    // NEUROTOXIN, his attack (Tommy, 2026-12-25, GD - Poison Shroom Neurotoxin Prompt: "poisons the mind of the target",
    // "similar to Confusion in pokemon, the psychic move. its a non-projectile"): the hit lands on the insect HitDelay after
    // he unleashes it, with nothing flying to it and nothing in the way of it (he needs no line of sight), a 0 damage attack
    // that is there for its on hit effects (Floral Glow and Ablaze fire on it, Entity.HandleOnHitEffects). if it doesn't
    // miss, OnMindHit
    private static readonly DamageTag[] MindTags = { DamageTag.Attack, DamageTag.SingleTarget };

    // his mind goes round obstacles (Tommy); he stays a Shooter for his targeting and his tag in Discoveries
    public override bool NeedsLineOfSight => false;

    // no Twin Pod any more: it only works for projectile attacks (Tommy, 2026-12-25)
    public override bool FiresTwinShots => false;

    protected override void Shoot(Vector3 target)
    {
        GameObject picked = FindTarget();
        Insect insect = picked != null ? picked.GetComponent<Insect>() : null;
        if (insect == null || !insect.IsAlive) return;
        FlashEyes();
        MindAfterimage.Show(this, MainRenderer, OwnAfterimageGrowth, OwnAfterimageLength);
        StartCoroutine(HitAfterDelay(insect));
    }

    // Tommy, 2026-12-25: "add the same afterimage on the poison shroom himself the moment he attacks, but with a strength of
    // 1.2". its 0.8 seconds are twice the hit's delay, so it is at its biggest as the hit lands. the target's own is the
    // shorter one, 0.4 (Tommy), so both have settled back at the same moment
    private const float OwnAfterimageGrowth = 1.2f, OwnAfterimageLength = 0.8f;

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
        insect.Damage(0f, damageType, elementalType, this, true, MindTags);
    }

    // the hit landed (Entity.HandleOnHitEffects): a stack of Toxin, and the afterimage of the insect swelling and settling
    // back (MindAfterimage, Tommy: "when it deals the damage, there's an afterimage of the target that grows up and back down")
    public void OnMindHit(Insect insect)
    {
        MindAfterimage.Show(insect);
        insect.ApplyEffect(new ToxinEffect(insect, ToxinDuration, 1, this));
    }

    // his eyes light up as he does it (the prompt's, placeholder art: eyeFlashSprite, only his eye pixels, brighter), over
    // his sprite, turned with it. drawn for open eyes, so not on the frames of his idle he blinks on (blinkFrames, 8 to 10)
    private const float EyeFlashTime = 0.3f;
    [SerializeField] private Sprite eyeFlashSprite;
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

    // whom his mind goes for, now that Toxin stacks (Claude's pick, proposal, 2026-12-25; his spores used to spread to
    // insects without one): his forced target first; then an insect whose Toxin from him is about to run out (within
    // RefreshMargin), so its stacks aren't lost; then, by his targeting mode, one still below the stack cap; and when every
    // insect in range is capped, the one whose Toxin has the least time left
    protected override GameObject FindTarget()
    {
        if (forcedPriorityTarget != null && forcedPriorityTarget.IsAlive)
        {
            GameObject forced = base.FindTarget();
            if (forced != null && forced == forcedPriorityTarget.gameObject) return forced;
        }

        List<Insect> building = _freshScratch;
        building.Clear();
        Insect expiring = null, leastTimeInsect = null;
        float expiringTime = float.MaxValue, leastTime = float.MaxValue;
        float margin = RefreshMargin;
        int cap = MaxToxinStacks;

        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float distance = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position));
            if (!IsWithinAttackRange(insect, distance) || !IsValidNightTarget(insect, distance) || !InSight(insect)) continue;

            // what will be left of its Toxin as a hit unleashed now lands; one that runs out before then can't be saved
            ToxinEffect own = FindOwnToxin(insect);
            float left = own != null ? own.duration - HitDelay : 0f;
            if (left <= 0f || own.Stacks < cap) building.Add(insect);
            if (left <= 0f) continue;
            if (left <= margin && left < expiringTime) { expiringTime = left; expiring = insect; }
            if (own.Stacks >= cap && left < leastTime) { leastTime = left; leastTimeInsect = insect; }
        }

        if (expiring != null) return expiring.gameObject;
        if (building.Count > 0) return PickByTargeting(building);
        return leastTimeInsect != null ? leastTimeInsect.gameObject : null;
    }

    // a Toxin with less than this left gets its refresh first: one attack's wait and a little more
    private float RefreshMargin => attackCooldown + 0.5f;

    public ToxinEffect FindOwnToxin(Insect insect)
    {
        foreach (StatusEffect e in insect.activeEffects)
            if (e is ToxinEffect toxin && toxin.source == this) return toxin;
        return null;
    }

    // Contagion: an insect with his Toxin died (ToxinEffect.OnTargetDied). its stacks jump to the nearest insects within
    // his contagion range of it, each gaining that many (up to the cap) with a fresh duration as the spore puff carrying
    // them lands (ContagionPuff, placeholder art)
    public void SpreadContagion(Insect dying, int stacks)
    {
        int count = ContagionTargets;
        if (dying == null || stacks <= 0 || count <= 0) return;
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
                    receiver.ApplyEffect(new ToxinEffect(receiver, ToxinDuration, stacks, this));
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
        baseAttackDamage = data.baseAttackDamage + level * (PSData?.path1AttackDamagePerLevel ?? 8f);
        baseAttackSpeed  = data.baseAttackSpeed  + level * (PSData?.path1AttackSpeedPerLevel  ?? 0.08f);
        baseAttackRange  = data.baseAttackRange  + level * (PSData?.path1AttackRangePerLevel  ?? 0.1f);
    }

    public override void OnPath2Upgrade(int level) { }

    public override void UpdateStats()
    {
        // Executioner's Bloom trades Total Attack Damage for bonus Toxin damage against
        // low-health insects (applied only in ToxinEffect).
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

    // his for good (MindControlledEffect): a ripple flies from his eyes to it, and its afterimage swells bigger than an
    // attack's
    private void MindControl(Insect insect)
    {
        if (!InMindsReach(insect) || insect.IsBoss) return;
        skillCooldownTimer = skillCooldown;
        MakeRoom();
        FlashEyes();
        SpriteRenderer body = MainRenderer;
        MindRipple.Send(VisualCenter, insect, body != null ? body.sortingLayerID : 0, body != null ? body.sortingOrder + 2 : 0);
        MindAfterimage.Show(insect, 1.9f);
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
    public override string GetPath2Name() => "Contagion";
    public override string GetPath3Name() => "Mind Control";

    public override string GetDescription() =>
        $"The {GetName()} poisons the minds of insects from afar.";

    // the texts (Tommy, 2026-12-25: the prompt's drafts by Claude; he may rewrite them in the Plant Tooltip Editor)
    public override string GetAttackDescription() =>
        $"<color=purple><b>Neurotoxin</b></color>: poisons the mind of his target, inflicting a stack of <color=purple><b>Toxin</b></color>, up to <color=green><b>{MaxToxinStacks}</b></color> stacks. <color=purple><b>Toxin</b></color> deals <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} per stack every second for <color=green><b>{ToxinDuration:F1}</b></color> seconds. His attacks ignore obstacles.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl    = PSData?.path1AttackDamagePerLevel ?? 8f;
        float aspl    = PSData?.path1AttackSpeedPerLevel ?? 0.08f;
        float rangepl = PSData?.path1AttackRangePerLevel ?? 0.1f;
        string desc = details
            ? $"<color=purple><b>Neurotoxin</b></color>: poisons the mind of his target, inflicting a stack of <color=purple><b>Toxin</b></color>, up to <color=green><b>{MaxToxinStacks}</b></color> stacks. <color=purple><b>Toxin</b></color> deals <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)} per stack every second for <color=green><b>{ToxinDuration:F1}</b></color> seconds. His attacks ignore obstacles."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:F1}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:F1}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"<color=purple><b>Toxin</b></color>'s damage counts as <color=green><b>Attack</b></color> and applies <color=#FF80C0><b>On-Hit</b></color> effects.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPassiveDescription() =>
        $"<color=purple><b>Contagion</b></color>: when an insect with <color=purple><b>Toxin</b></color> dies, its stacks spread to the <color=green><b>{ContagionTargets}</b></color> nearest insects within <color=green><b>{ContagionRange:F2}</b></color> tiles. <color=purple><b>Toxin</b></color> also deals <color=green><b>{PercentHealthPerStack * 100f:F1}%</b></color> of the target's current health per stack every second.";

    public override string GetPath2Description(bool details = false)
    {
        float pctBase   = PSData?.basePercentHealthPerStack ?? 0.003f;
        float pctpl     = PSData?.path2PercentHealthPerStackPerLevel ?? 0.001f;
        float rangeBase = PSData?.baseContagionRange ?? 1.5f;
        float rangepl   = PSData?.path2ContagionRangePerLevel ?? 0.25f;
        string desc = details
            ? $"<color=purple><b>Contagion</b></color>: when an insect with <color=purple><b>Toxin</b></color> dies, its stacks spread to the <color=green><b>{ContagionTargets}</b></color> nearest insects within <color=green><b>[({rangeBase:F2}) + ({rangepl:F2}/Lvl.)]</b></color> tiles. <color=purple><b>Toxin</b></color> also deals <color=green><b>[({pctBase * 100f:F1}%) + ({pctpl * 100f:F1}%/Lvl.)]</b></color> of the target's current health per stack every second."
            : GetPassiveDescription();
        string maxBonus = $"Insects poisoned to <color=green><b>{MaxToxinStacks}</b></color> stacks of <color=purple><b>Toxin</b></color> are <color=#B07CFF><b>Confused</b></color> for <color=green><b>{ConfusionDuration:0.#}</b></color> seconds, walking back along their path. Once per insect every <color=green><b>{ConfusionCooldown:0.#}</b></color> seconds. Bosses are instead slowed by <color=green><b>{ConfusionBossSlow * 100f:F0}%</b></color>.";
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=purple><b>Toxin</b></color>'s current health damage by <color=green><b>{pctpl * 100f:F1}%</b></color> per stack per level. [<color=green><b>+{pctpl * effectivePath2Level * 100f:F1}%</b></color>]\n\n" +
               $"Increase <color=purple><b>Contagion</b></color>'s range by <color=green><b>{rangepl:F2}</b></color> tiles per level. [<color=green><b>+{rangepl * effectivePath2Level:F2}</b></color>]\n\n" +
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
               $"{Level5Section(path3Level, "The controlled insect's attacks inflict <color=purple><b>Toxin</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
