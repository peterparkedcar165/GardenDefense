using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class PoisonShroom : Shooter
{
    private PoisonShroomData PSData => data as PoisonShroomData;

    // NEUROTOXIN, his passive since 2026-12-26 (Tommy: "Attacks inflict Neurotoxin"; it was the attack's until then), what his
    // attack puts on an insect (NeurotoxinEffect). it ticks once a second, and quicker with the Plant Growth node (Tommy,
    // 2026-12-26: "Reduce Neurotoxin tick interval by 0.05 per level", neurotoxinTickReduction,
    // PlantStatApplier.NeurotoxinTickIntervalFlat; until then the node made it last longer): more ticks, each as big. the
    // passive's other half, his psychic sense, is at NeedsLineOfSight
    public float neurotoxinTickReduction;
    public float NeurotoxinDuration => PSData?.baseNeurotoxinDuration ?? 6f;
    public float NeurotoxinTickInterval => Mathf.Max(0.1f, 1f - neurotoxinTickReduction);

    // a tick's flat part (Tommy, 2026-12-26: "the neurotoxin damage will no longer be based on
    // the attack damage, but it's going to be a flat amount, which also scales with magic power. starts at 16 per tick, + 8 per
    // level"; 24 and 12 since the day after), and what his Magic Power adds to it (15% of it, Claude's number, proposal).
    // Passive Damage raises all of a tick
    private float NeurotoxinBaseDamage => ((PSData?.baseNeurotoxinDamage ?? 24f) + (PSData?.path2NeurotoxinDamagePerLevel ?? 12f) * effectivePath2Level) * (1f + passiveDamage);
    private float NeurotoxinMagicPowerScaling => PSData?.neurotoxinMagicPowerScaling ?? 0.15f;
    private float NeurotoxinMagicPowerDamage => magicPower * NeurotoxinMagicPowerScaling * (1f + passiveDamage);
    public float NeurotoxinTickDamage => NeurotoxinBaseDamage + NeurotoxinMagicPowerDamage;

    // and the share of the insect's current health a tick deals on top (Tommy, 2026-12-25: "it was supposed to be the Current
    // Health damage"; the numbers are his, 2026-12-26)
    public float NeurotoxinHealthShare => ((PSData?.baseNeurotoxinHealthShare ?? 0.012f) + (PSData?.path2NeurotoxinHealthSharePerLevel ?? 0.004f) * effectivePath2Level) * (1f + passiveDamage);

    // CONTAGION, part of his passive at every level (Tommy, 2026-12-27: "inject the maxlevelbonus into the main passive, written
    // last"; it was his Passive's max level for two days): how far and to how many insects a dying insect's Neurotoxin spreads
    public float ContagionRange => PSData?.contagionRange ?? 1.5f;
    public int ContagionTargets => Mathf.Max(0, PSData?.contagionTargets ?? 1);

    // his Passive's max level since then (Tommy: "Reduce base Poison primer internal cooldown inflicted by the Poison Shroom to 4
    // seconds"): an insect he puts the Poison primer on, by a hit or by a tick of Neurotoxin, can get the next one that much
    // sooner (Entity.PrimerCooldownFrom). a Reaction Adept on him takes its share off these 4 seconds
    private float MaxPassivePrimerCooldown => Mathf.Max(0f, PSData?.maxPassivePrimerCooldown ?? 4f);
    public override float PrimerBaseCooldown(ElementalType element, float usual) =>
        element == ElementalType.Poison && IsPath2Maxed ? Mathf.Min(usual, MaxPassivePrimerCooldown) : usual;

    // MIND CONTROL, his skill (Tommy, 2026-12-25, GD - Poison Shroom Mind Control Prompt; it was the poison field, whose
    // PoisonField, PoisonBlob and prefabs nothing uses any more): how many insects can be under it at once (Tommy, 2026-12-26:
    // 3, SkillHeld), and what the one he takes gets: Attack Damage per Skill level (proposal), and Max Health (Tommy,
    // 2026-12-27: "change the max health bonus to 50% + 25% per level")
    public int MaxControlled => Mathf.Max(1, PSData?.maxControlled ?? 2);
    public float ControlledAttackBonus => (PSData?.path3ControlledAttackPerLevel ?? 0.1f) * effectivePath3Level;
    public float ControlledHealthBonus => (PSData?.baseControlledHealthBonus ?? 0.5f) + (PSData?.path3ControlledHealthPerLevel ?? 0.25f) * effectivePath3Level;

    // reused by FindTarget on every call (cleared first) so targeting makes no garbage; only
    // read during that call, never handed out or kept
    private readonly List<Insect> _freshScratch = new List<Insect>(), _allScratch = new List<Insect>();

    // skill tree node unlock ids. since 2026-12-26 5.1 and 5.2 are Tommy's Crowd Control (Shoot) and Mind Torture
    // (NeurotoxinEffect.stacks), in place of two nodes of the poison field, which did nothing since Mind Control replaced it.
    // 10.1 and 10.2 are Claude's proposals (Tommy: "10.1 something with skill", "10.2 something with skill"), Hive Mind
    // (MindControl) and Mind Over Matter (MindControlledEffect), where Toxic Catalyst and Executioner's Bloom were
    public const string CrowdControlUnlock   = "poison_crowd_control";
    public const string MindTortureUnlock    = "poison_mind_torture";
    public const string InstantSkillUnlock   = "poison_instant_skill";
    public const string HiveMindUnlock       = "poison_hive_mind";
    public const string MindOverMatterUnlock = "poison_mind_over_matter";

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        SetUpFloat();

        // LoadData already applied any skill tree path1LevelAdder/path3LevelAdder ("+1 Effective X
        // Point" nodes) and recomputed effectivePath1/3Level from them, so re-running these hooks
        // here bakes that virtual level straight into attackDamage/skillDuration/etc. - at level 0
        // (the common case with no adder) this reduces to exactly the plain base values these
        // lines used to assign directly. Path2Upgrade is a no-op for PoisonShroom (its Path2 scaling
        // reads effectivePath2Level live, NeurotoxinTickDamage and NeurotoxinHealthShare), so it's skipped here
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
    // he is mirrored in the water at his shadow, so his reflection hangs as far under it as he floats over it
    public override float? GroundLine => _floatShadow != null ? _floatShadow.localPosition.y : (float?)null;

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

    // HIS ATTACK (Tommy, 2026-12-26: "Attacks the mind of a targeted insect using psychic powers, dealing X Magic Damage";
    // 2026-12-25: "similar to Confusion in pokemon, the psychic move. its a non-projectile"): the hit lands on the insect HitDelay after
    // he unleashes it, with nothing flying to it and nothing in the way of it (he needs no line of sight). it deals his Attack
    // Damage and fires on hit effects (Floral Glow and Ablaze, Entity.HandleOnHitEffects). if it doesn't miss, OnMindHit
    private static readonly DamageTag[] MindTags = { DamageTag.Attack, DamageTag.SingleTarget };
    // of an insect hit along with another (Crowd Control): the same hit, his impact sound not once more
    private static readonly DamageTag[] CrowdTags = { DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SilentHit };

    // CROWD CONTROL, a Plant Growth choice (Tommy, 2026-12-26: "Attacks now also hit the two nearest insects in a 1.25-radius"):
    // the two nearest his target as he unleashes it, a ring closing on each. they are hit as hard as it and in the same
    // moment, with all that a hit of his brings (on hit effects, Neurotoxin, the afterimage)
    private const int CrowdTargets = 2;
    private const float CrowdRadius = 1.25f;

    // PSYCHIC SENSE, the other half of his passive (Tommy, 2026-12-25: "detects the presence of foes through his psychic powers,
    // allowing him to attack past obstacles", "this makes it so that he can target anybody within his attack range"): he needs
    // no line of sight, and the dark takes nothing off his range ("make it so that he also doesnt get the reduced attack range
    // in darkness", which his texts leave out on purpose: "not going to mention it"), so the circle that shows the halved range
    // is off too. Mind Control reaches as far (InMindsReach). only an insect under the ground is out of reach, no hit of his
    // gets down there. his plant tag is Aura (PlantData.attackStyle; Tommy, 2026-12-27: "poison shroom should no longer be a
    // Shooter but rather, an Aura"). in code he stays a Shooter, for its attack timer and its targeting modes
    public override bool NeedsLineOfSight => false;
    public override bool ShowDarkCircle => false;
    public override bool IsValidNightTarget(Insect insect, float distance) =>
        !cannotTargetInsects && (!insect.isBurrowed || DetectsBurrowed);

    // no Twin Pod any more: it only works for projectile attacks (Tommy, 2026-12-25)
    public override bool FiresTwinShots => false;

    // an Aura that goes for one insect at a time, so a Calendula's auto cast still picks him
    public override bool AttacksOneTarget => true;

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
        List<Insect> crowd = null;
        if (SkillTreeManager.HasUnlock(this, CrowdControlUnlock))
        {
            crowd = NearestTo(insect, CrowdTargets, CrowdRadius, Exposed);
            foreach (Insect other in crowd) MindRing.Close(this, other, ringSprite, HitDelay);
        }
        StartCoroutine(HitAfterDelay(insect, crowd));
    }

    // an insect his mind can still get at: a living enemy, not under the ground nor carried by another
    private static bool Exposed(Insect insect) =>
        insect != null && insect.IsAlive && insect.team != Team.Friendly && !insect.isBurrowed && insect.carriedBy == null;

    // the insects nearest another one, the nearest first: at most count of them, within radius tiles of it
    private static List<Insect> NearestTo(Insect middle, int count, float radius, System.Predicate<Insect> valid)
    {
        List<Insect> near = new List<Insect>();
        Vector3 from = middle.transform.position;
        foreach (Insect insect in Insect.allInsects)
            if (insect != null && insect != middle && Vector3.Distance(from, insect.transform.position) <= radius && valid(insect))
                near.Add(insect);
        near.Sort((a, b) => Vector3.Distance(from, a.transform.position).CompareTo(Vector3.Distance(from, b.transform.position)));
        if (near.Count > count) near.RemoveRange(count, near.Count - count);
        return near;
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
    // that insect died, turned friendly, burrowed or was picked up since, it lands on whoever his targeting picks now. those
    // of the crowd (Crowd Control, null without it) it can't get at any more are left out, and none is hit twice
    private IEnumerator HitAfterDelay(Insect insect, List<Insect> crowd)
    {
        if (HitDelay > 0f) yield return WaitUnfrozen(HitDelay);
        if (!IsAlive) yield break;
        if (!Exposed(insect))
        {
            GameObject again = FindTarget();
            insect = again != null ? again.GetComponent<Insect>() : null;
        }
        bool landed = insect != null && insect.IsAlive;
        if (landed) insect.Damage(attackDamage, damageType, elementalType, this, true, MindTags);
        if (crowd == null) yield break;
        foreach (Insect other in crowd)
        {
            if (other == insect || !Exposed(other)) continue;
            other.Damage(attackDamage, damageType, elementalType, this, true, landed ? CrowdTags : MindTags);
            landed = true;
        }
    }

    // the hit landed and the insect lives (Entity.HandleOnHitEffects): Neurotoxin, and the afterimage of the insect swelling and
    // settling back (MindAfterimage, Tommy: "when it deals the damage, there's an afterimage of the target that grows up and back
    // down"). his pink highlight comes and goes with it (Tommy: "i want it on the targeted insect too when it gets attacked").
    // Neurotoxin is an on hit effect (Tommy, 2026-12-26: "it should be an on hit thing, so essentially echo seed would proc it
    // twice, which is unneeded unless that one plant growth node is unlocked"): an Echo Seed puts it on a second time, which
    // only starts its time over, but adds it once more with Mind Torture (NeurotoxinEffect.OnCopiedForEcho). so Echo Seed drops
    // for him only once that node is bought (Tommy, 2026-12-27; the condition on EchoSeedMulchData.asset)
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

    // Contagion: an insect with his Neurotoxin died (NeurotoxinEffect.OnTargetDied). it spreads to the nearest insects within
    // his contagion range of it, each getting it for its full duration as the spore puff carrying it lands (ContagionPuff,
    // placeholder art)
    public void SpreadContagion(Insect dying)
    {
        int count = ContagionTargets;
        if (dying == null || count <= 0) return;
        Vector3 start = dying.GetAimPoint();
        foreach (Insect receiver in NearestTo(dying, count, ContagionRange, insect => insect.IsAlive && insect.team != Team.Friendly))
            ContagionPuff.Launch(start, receiver, () =>
            {
                if (this == null || receiver == null || !receiver.IsAlive) return;
                receiver.ApplyEffect(new NeurotoxinEffect(receiver, NeurotoxinDuration, this));
            });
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

    // each Skill level takes 2 seconds off his Base Skill Cooldown (Tommy, 2026-12-27: "skill should reduce the cooldown by 2
    // seconds per level"). what the insect he takes gets is read as he casts it (ControlledAttackBonus, ControlledHealthBonus)
    public override void OnPath3Upgrade(int level)
    {
        baseSkillCooldown = Mathf.Max(0f, data.baseSkillCooldown - level * (PSData?.path3CooldownReductionPerLevel ?? 2f));
    }

    // while he is selected the insect his mind goes for is outlined in purple (Tommy, 2026-12-25: "when selecting the poison
    // shroom in game, please highlight its target in purple"), the purple his name is written in
    private static readonly Color TargetColour = new Color32(0xA0, 0x20, 0xF0, 0xFF);

    // and as thick as his own white outline: as thin as the other plants' red one the purple hardly showed on the insects
    // (Tommy, 2026-12-25, asked for it again: "make it so that when selecting the poison shroom, its target is highlighted in
    // purple")
    protected override bool BoldTargetHighlight => true;

    // cast by hand: a small circle to put on an insect within his attack range. while he aims it only the insect it would
    // take is outlined, in Mind Control's violet, one that resists in red (Claude's pick)
    private const float PickRadius = 0.6f;
    private static readonly Color PickColour = new Color32(0xB0, 0x7C, 0xFF, 0xFF);

    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        SkillTargetingManager.instance.BeginTargeting(PickRadius, OnTargetConfirmed, transform.position, attackRange);
    }

    // THE LIMIT (Tommy, 2026-12-26: "the skill must not go off if 3 insects are already being mind controlled"; until then one
    // more could be taken and the first one turned died for it): the insects under Mind Control right now, whichever Poison
    // Shroom took them, one that died or was dug up since too. a controlled Queen Ant's young don't count
    // (MindControlledEffect.Counted)
    public static int Controlled
    {
        get
        {
            int count = 0;
            foreach (Insect friend in Insect.friendlyInsects)
            {
                MindControlledEffect hold = friend != null && friend.IsAlive ? friend.GetEffect<MindControlledEffect>() : null;
                if (hold != null && hold.Counted) count++;
            }
            return count;
        }
    }

    // the insects his rings are closing on (TakeOver). they are as good as taken, so another Poison Shroom's count too
    private readonly List<Insect> _taking = new List<Insect>();
    private static int Taken
    {
        get
        {
            int count = Controlled;
            foreach (Plant plant in allPlants)
                if (plant is PoisonShroom other && other.IsAlive) count += other._taking.Count;
            return count;
        }
    }

    // held back at the limit: the skill's button is covered and the circle over him doesn't glow (Plant.SkillHeld)
    public override bool SkillHeld => Taken >= MaxControlled;

    private static bool IsBeingTaken(Insect insect)
    {
        foreach (Plant plant in allPlants)
            if (plant is PoisonShroom other && other.IsAlive && other._taking.Contains(insect)) return true;
        return false;
    }

    // whom his mind can't take: a boss never (the prompt's), an elite only once his Skill is maxed (Tommy, 2026-12-26:
    // "maxlevelbonus, Elite insects can be mind controlled"; any elite could be taken until then)
    private bool Resists(Insect insect) => insect.IsBoss || (insect.CountsAsElite && !IsPath3Maxed);

    private bool AimingSkill => SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsTargetingFor(this);

    // while he aims it shows even if another plant was selected meanwhile
    protected override bool ShowsTargetHighlight => base.ShowsTargetHighlight || AimingSkill;

    protected override Insect GetHighlightInsect() =>
        AimingSkill ? PickAt(SkillTargetingManager.instance.CurrentAim) : base.GetHighlightInsect();

    protected override Color GetTargetHighlightColor(Insect target) =>
        !AimingSkill ? TargetColour : Resists(target) ? Color.red : PickColour;

    // an insect his mind can reach: a living enemy on the map, in his range (no line of sight, like his attack), not under
    // the ground or carried by another. every cast asks this, by hand and by auto cast, and so does Hive Mind's second insect
    // (Tommy, 2026-12-27: "the poison shroom can only cast skill manual and automatically within his attack radius")
    private bool InMindsReach(Insect insect) =>
        Exposed(insect) && CanReachInsect(insect) && Tile.At(insect.transform.position) != null;

    // whether it will still be in his range as his last ring closes, walking on as it does now: auto cast leaves one that is on
    // its way out alone, or it would turn outside his circle. one cast at by hand is taken all the same (Claude's pick)
    private bool StaysInMindsReach(Insect insect) =>
        IsWithinAttackRange(insect, insect.SeenDistance(Vector3.Distance(transform.position, insect.PredictPosition(MindRing.SkillLength))));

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

    // nothing there, one that resists, or the limit reached while he aimed (another Poison Shroom took one): said over the
    // spot, and the skill stays ready
    private void OnTargetConfirmed(Vector3 position)
    {
        Color refused = new Color(1f, 0.45f, 0.4f);
        Insect insect = PickAt(position);
        if (insect == null)
            StatusIndicator.Spawn(position, "No insect here", new Color(0.55f, 0.6f, 0.75f));
        else if (SkillHeld)
            StatusIndicator.Spawn(insect.GetAimPoint(), $"Already controlling {MaxControlled}", refused);
        else if (Resists(insect))
            StatusIndicator.Spawn(insect.GetAimPoint(), insect.IsBoss ? "Bosses resist Mind Control" : "Elites resist Mind Control", refused);
        else
            MindControl(insect);
    }

    // auto cast (Tommy, 2026-12-26: "in auto mode, skill must prioritize strongest insects, in terms of max health and attack
    // damage"): the one whose Max Health times Attack Damage is the most (how the two make one number is Claude's pick), as soon
    // as there is one (PoisonShroomData.autoCastMinScore 1). one that resists is left out, one without any Attack Damage (the
    // Glowworm), as it couldn't fight, one another Poison Shroom is taking already, and one about to leave his range
    public override AutoCastPlan PlanAutoCast()
    {
        Insect best = null;
        float most = 0f;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!InMindsReach(insect) || Resists(insect) || IsBeingTaken(insect) || !StaysInMindsReach(insect)) continue;
            float strength = insect.maxHealth * insect.attackDamage;
            if (strength <= most) continue;
            most = strength;
            best = insect;
        }
        return best != null ? AutoCastPlan.At(best.transform.position, AutoCastAim.Score(best), () => MindControl(best)) : default;
    }

    // Mind Control (Tommy, 2026-12-26: "casting the skill uses three rings for both the poison shroom and the insect, and on the
    // last ring hit is when the skill actually hits", "the mind control should not have the after image on the insect"): the
    // cooldown starts here (the prompt's proposal), and the insect is his once its last ring has closed
    private void MindControl(Insect insect)
    {
        if (!InMindsReach(insect) || Resists(insect) || SkillHeld) return;
        skillCooldownTimer = skillCooldown;
        FlashEyes();
        List<Insect> insects = new List<Insect> { insect };
        // HIVE MIND, a Plant Growth choice (Claude's proposal, 2026-12-26): the nearest insect around it too, as far as Crowd
        // Control reaches and within his range, if there is room for it under the limit. one that resists, that is being taken
        // already, or that couldn't fight for him (without Attack Damage, as for auto cast) is passed over
        if (SkillTreeManager.HasUnlock(this, HiveMindUnlock) && Taken + 1 < MaxControlled)
            insects.AddRange(NearestTo(insect, 1, CrowdRadius, other => InMindsReach(other) && other.attackDamage > 0f
                && !Resists(other) && !IsBeingTaken(other)));
        StartCoroutine(TakeOver(insects));
    }

    // until the last ring closes an insect goes on as before, and he can attack meanwhile. if it dies, goes under the ground,
    // is carried off or becomes a friend first, its rings stop, and with none left (Hive Mind takes two) the skill is ready
    // again; leaving his range doesn't save it. if he dies or is dug up it is over too, and his rings go with him (all the
    // prompt's proposals)
    private IEnumerator TakeOver(List<Insect> insects)
    {
        _taking.AddRange(insects);
        List<MindRing> own = new List<MindRing>();
        for (int i = 0; i < MindRing.SkillRings; i++)
            own.Add(MindRing.Open(this, ringSprite, i * MindRing.SkillStagger));
        // each insect's, in the order of the insects
        List<List<MindRing>> closing = new List<List<MindRing>>();
        foreach (Insect insect in insects)
        {
            List<MindRing> rings = new List<MindRing>();
            for (int i = 0; i < MindRing.SkillRings; i++)
                rings.Add(MindRing.Close(this, insect, ringSprite, MindRing.CloseLength, i * MindRing.SkillStagger));
            closing.Add(rings);
        }
        for (float t = 0f; t < MindRing.SkillLength;)
        {
            yield return null;
            if (!IsAlive)
            {
                foreach (Insect insect in insects) _taking.Remove(insect);
                yield break;
            }
            for (int i = insects.Count - 1; i >= 0; i--)
            {
                if (Exposed(insects[i])) continue;
                MindRing.Stop(closing[i]);
                closing.RemoveAt(i);
                _taking.Remove(insects[i]);
                insects.RemoveAt(i);
            }
            if (insects.Count == 0)
            {
                MindRing.Stop(own);
                skillCooldownTimer = 0f;
                yield break;
            }
            if (!IsFrozenSolid) t += Time.deltaTime;
        }
        // his for good (MindControlledEffect)
        bool overMatter = SkillTreeManager.HasUnlock(this, MindOverMatterUnlock);
        foreach (Insect insect in insects)
        {
            _taking.Remove(insect);
            insect.ApplyEffect(new MindControlledEffect(insect, this, ControlledAttackBonus, ControlledHealthBonus, overMatter));
        }
    }

    public override string GetName() => TitleName("purple");
    public override string GetPath2Name() => "Psychic Sense";
    public override string GetPath3Name() => "Mind Control";

    public override string GetDescription() =>
        $"The {GetName()} poisons the minds of insects from afar.";

    // the attack's, the passive's and the skill's texts are Tommy's words (2026-12-26), the upgrades' Claude's drafts (he may
    // rewrite them in the Plant Tooltip Editor)
    public override string GetAttackDescription() =>
        $"Attacks the mind of a targeted insect using psychic powers, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl    = PSData?.path1AttackDamagePerLevel ?? 4f;
        float aspl    = PSData?.path1AttackSpeedPerLevel ?? 0.06f;
        float rangepl = PSData?.path1AttackRangePerLevel ?? 0.1f;
        string desc = details
            ? $"Attacks the mind of a targeted insect using psychic powers, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)}."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:F2}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:F2}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:0.##}</b></color> per level. [<color=green><b>+{rangepl * effectivePath1Level:0.##}</b></color>]\n\n" +
               $"{Level5Section(path1Level, $"<color=purple><b>Neurotoxin</b></color>'s damage counts as <color=green><b>Attack</b></color> and applies <color=#FF80C0><b>On-Hit</b></color> effects.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    // Tommy's "per second" while it ticks once a second, how often it does with the Plant Growth node that makes it quicker
    private string NeurotoxinPace => NeurotoxinTickInterval > 0.995f ? "per second" : $"every <color=green><b>{NeurotoxinTickInterval:0.##}</b></color> seconds";

    public override string GetPassiveDescription() =>
        $"The {GetName()} can be placed on any unobstructed tile, and detects the presence of foes through his psychic powers, allowing him to attack past obstacles.\n\nAttacks inflict <color=purple><b>Neurotoxin</b></color> <color=#FF80C0><b>On-Hit</b></color> for <color=green><b>{NeurotoxinDuration:0.##}</b></color> seconds, dealing <color={PlantData.ElementalColor(elementalType)}><b>{NeurotoxinBaseDamage:F0}</b></color> [<color=#FFB6C1><b>+{NeurotoxinMagicPowerDamage:F0}</b></color>] {PlantData.DamageTypeLabel(damageType)} plus <color={PlantData.ElementalColor(elementalType)}><b>{NeurotoxinHealthShare * 100f:0.##}%</b></color> of the target's <color=red><b>Current Health</b></color> {NeurotoxinPace}.\n\nWhen an insect affected with <color=purple><b>Neurotoxin</b></color> dies, it spreads to the nearest insect within a <color=green><b>{ContagionRange:0.##}</b></color> radius.";

    public override string GetPath2Description(bool details = false)
    {
        float dmgpl     = PSData?.path2NeurotoxinDamagePerLevel ?? 12f;
        float shareBase = PSData?.baseNeurotoxinHealthShare ?? 0.012f;
        float sharepl   = PSData?.path2NeurotoxinHealthSharePerLevel ?? 0.004f;
        string desc = details
            ? $"The {GetName()} can be placed on any unobstructed tile, and detects the presence of foes through his psychic powers, allowing him to attack past obstacles.\n\nAttacks inflict <color=purple><b>Neurotoxin</b></color> <color=#FF80C0><b>On-Hit</b></color> for <color=green><b>{NeurotoxinDuration:0.##}</b></color> seconds, dealing <color={PlantData.ElementalColor(elementalType)}><b>[({PSData?.baseNeurotoxinDamage ?? 24f:F0}) + ({dmgpl:F0}/Lvl.) + </b></color><color=#FFB6C1><b>{NeurotoxinMagicPowerScaling * 100f:0.#}% Magic Power</b></color><color={PlantData.ElementalColor(elementalType)}><b>]</b></color> {PlantData.DamageTypeLabel(damageType)} plus <color={PlantData.ElementalColor(elementalType)}><b>[({shareBase * 100f:0.##}%) + ({sharepl * 100f:0.##}%/Lvl.)]</b></color> of the target's <color=red><b>Current Health</b></color> {NeurotoxinPace}.\n\nWhen an insect affected with <color=purple><b>Neurotoxin</b></color> dies, it spreads to the nearest insect within a <color=green><b>{ContagionRange:0.##}</b></color> radius."
            : GetPassiveDescription();
        string maxBonus = $"Reduce base <color={PlantData.ElementalColor(elementalType)}><b>Poison</b></color> primer internal cooldown inflicted by the {GetName()} to <color=green><b>{MaxPassivePrimerCooldown:0.##}</b></color> seconds.";
        return $"Passive:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=purple><b>Neurotoxin</b></color>'s damage by <color=green><b>{dmgpl:F0}</b></color> per level. [<color=green><b>+{dmgpl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase <color=purple><b>Neurotoxin</b></color>'s <color=red><b>Current Health</b></color> damage by <color=green><b>{sharepl * 100f:0.##}%</b></color> per level. [<color=green><b>+{sharepl * effectivePath2Level * 100f:0.##}%</b></color>]\n\n" +
               $"{Level5Section(path2Level, maxBonus)}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    // the Max Health it gets, the 50% it starts with in it (Tommy, 2026-12-27; until then only the share per level was told)
    public override string GetSkillDesription() =>
        $"Take over an insect's mind, granting it <color=green><b>+{ControlledHealthBonus * 100f:F0}%</b></color> <color=red><b>Max Health</b></color>. For the remainder of its lifetime, it walks backwards along the path and fights for the garden.";

    // "also show in the skill tooltip how many insects are mind controlled" (Tommy, 2026-12-26): of how many can be, red at the
    // limit, when the skill can't be cast. only in the game, not on the loadout screen or in Discoveries (PlantPreview)
    private string ControlledLine()
    {
        if (BuildingPreview) return "";
        int count = Controlled;
        return $"<color=#B07CFF><b>Mind Controlled</b></color> insects: <color={(count < MaxControlled ? "green" : "red")}><b>{count}/{MaxControlled}</b></color>\n\n";
    }

    public override string GetPath3Description(bool details = false)
    {
        float adpl = PSData?.path3ControlledAttackPerLevel ?? 0.1f;
        float hppl = PSData?.path3ControlledHealthPerLevel ?? 0.25f;
        float cdrpl = PSData?.path3CooldownReductionPerLevel ?? 2f;
        string desc = details
            ? $"Take over an insect's mind, granting it <color=green><b>[({(PSData?.baseControlledHealthBonus ?? 0.5f) * 100f:F0}%) + ({hppl * 100f:F0}%/Lvl.)]</b></color> <color=red><b>Max Health</b></color>. For the remainder of its lifetime, it walks backwards along the path and fights for the garden."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{ControlledLine()}{UpgradesBreak}" +
               $"Increase the controlled insect's <color=green><b>Attack Damage</b></color> by <color=green><b>{adpl * 100f:F0}%</b></color> per level. [<color=green><b>+{adpl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the controlled insect's <color=red><b>Max Health</b></color> by <color=green><b>{hppl * 100f:F0}%</b></color> per level. [<color=green><b>+{hppl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Reduce <color=green><b>Base Skill Cooldown</b></color> by <color=green><b>{cdrpl:0.#}s</b></color> per level. [<color=green><b>-{cdrpl * effectivePath3Level:0.#}s</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"The controlled insect's attacks also apply the {GetName()}'s <color=#FF80C0><b>On-Hit</b></color> effects.\n\nElite insects can be mind controlled.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
