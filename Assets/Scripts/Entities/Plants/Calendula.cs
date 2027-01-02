using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the Calendula, her kit reworked by Tommy (2026-12-01, GD - Calendula Rework Prompt). attack: she gathers flame in her hand
// and blows it forward in a cone aimed at her target, as long as her attack range: every insect a flame touches takes full
// damage, once a breath (CalendulaBreath; Tommy, 2027-01-01). passive: her light reaches her attack range (+5% a path 2 level) and a golden wisp circles her,
// giving her Magic Armor and shooting a bolt back at any insect that hits her with direct Magic damage. skill (Floral
// Glow): she sends a second wisp to guard a plant, which gets her light, her wisp's Magic Armor, her backfire, the fire on
// its attacks and Attack Speed. her burst and her targeting see walls: a Shooter (PlantData.attackStyle). max levels (Tommy,
// 2026-12-02): Petals, every golden wisp also attacks; Illuminate, a second wisp of her own; Floral Glow, a second wisp sent
public class Calendula : Aura
{
    protected override float LightIntensity => 1f;

    private CalendulaData CData => data as CalendulaData;

    [Header("Golden Wisps")]
    // her wisps' look: Tommy's winged petal wisp flapping (calendula_wisp_flap.png, 9 frames of 32 by 32 at 64 per unit,
    // 2026-12-23), at wispFlapFrameTime seconds a frame (his 130 ms)
    [SerializeField] private Sprite[] wispFlapFrames;
    [SerializeField] private float wispFlapFrameTime = 0.13f;
    // the placeholder they wore before it (goldenWisp.png), only for a wisp without the flap
    [SerializeField] private Sprite goldenWispSprite;

    [Header("The Blow")]
    // her attack clip (calendula_attack_blow, Tommy's 17 frames at 130 ms) and the frame she blows on (frame 11, counted
    // from 0 here as 10): the flame goes out then. the clip is only sped up when attacks come faster than it lasts
    [SerializeField] private float attackClipFrameRate = 1f / 0.13f;
    [SerializeField] private int attackClipFrames = 17;
    [SerializeField] private int blowFrame = 10;
    // the frame her open hand starts to move (frame 4, counted from 0 here as 3): she has gathered enough flame and the
    // sparks stop flying from the lantern then (Tommy, 2026-12-01; it was frame 7, her hand at her mouth)
    [SerializeField] private int chargeEndFrame = 3;
    // the first frame after she stops blowing (frame 13, her smile, counted from 0 here as 12): she breathes fire from
    // blowFrame until then
    [SerializeField] private int blowEndFrame = 12;
    private const string BodyAttackTrigger = "Attack";

    [Header("Floral Glow Particles")]
    // whichever plant currently carries Floral Glow has these attached to its own projectiles
    // (see Projectile.Initialize/OnTriggerEnter2D) - read generically off the FloralGlowEffect
    // instance, so any plant's projectile can pick them up regardless of its own particle setup
    [SerializeField] private GameObject floralGlowFlyParticlePrefab;
    [SerializeField] private GameObject floralGlowHitParticlePrefab;
    public GameObject FloralGlowFlyParticlePrefab => floralGlowFlyParticlePrefab;
    public GameObject FloralGlowHitParticlePrefab => floralGlowHitParticlePrefab;

    // floral glow's on hit damage scaling, from CalendulaData
    public float FloralGlowDamageScaling =>
        (CData?.floralGlowBaseDamageScaling ?? 0.25f) + (CData?.floralGlowDamageScalingPerLevel ?? 0.05f) * effectivePath3Level;

    // the blow's cone in degrees
    public float ConeAngle => (CData?.baseConeAngle ?? 30f) + (CData?.path1ConeAnglePerLevel ?? 3f) * effectivePath1Level;
    // her light's radius as a share of her attack range
    private float LightShare => (CData?.baseLightShare ?? 1f) + (CData?.path2LightSharePerLevel ?? 0.05f) * effectivePath2Level;
    // the Magic Armor her wisp gives her, and the plant her sent wisp guards
    public int WispMagicArmor => Mathf.RoundToInt((CData?.baseWispMagicArmor ?? 12f) + (CData?.path2WispMagicArmorPerLevel ?? 6f) * effectivePath2Level);
    // the backfire bolt's damage
    public float BoltDamage => (CData?.baseBoltDamage ?? 36f) + (CData?.path2BoltDamagePerLevel ?? 9f) * effectivePath2Level;
    private float BackfireDelay => CData?.backfireDelay ?? 0.5f;
    // the Attack Speed her sent wisp gives the plant it guards
    public float GuardAttackSpeedBonus => (CData?.guardBaseAttackSpeedBonus ?? 0.1f) + (CData?.path3GuardAttackSpeedPerLevel ?? 0.05f) * effectivePath3Level;
    // the light her sent wisp gives the plant it guards, her own Base Illumination Range (FloralGlowEffect)
    public float GuardLight => baseLightEmissionRange;

    // Igniting Glow: Floral Glow's coordinated hit applies a Fire Primer like any other Fire
    // damage would - without it, that hit is tagged NoPrimer so it never does (see FloralGlowEffect)
    public bool IgnitingGlowActive => SkillTreeManager.HasUnlock(this, IgnitingGlowUnlock);

    // she aims her blow, so she has a target (and the targeting choice)
    public override bool UsesTargeting => true;

    // skill tree node unlock ids
    public const string GuidingLightUnlock  = "calendula_guiding_light";
    public const string RadiantAuraUnlock   = "calendula_radiant_aura";
    public const string InstantSkillUnlock  = "calendula_instant_skill";
    public const string BorrowedLightUnlock = "calendula_borrowed_light";
    public const string IgnitingGlowUnlock  = "calendula_igniting_glow";

    private float _guidingLightTimer;
    private float _radiantAuraTimer;
    private const float GuidingLightInterval   = 0.25f;
    private const float RadiantAuraInterval    = 0.5f;
    // percent of max health healed per second - scaled by RadiantAuraInterval at each tick so
    // ticking more often (smoother health bar movement) doesn't change the actual heal rate
    private const float RadiantAuraHealPercent = 0.025f;

    // her own wisps (one, two at Illuminate's max level), and the ones she has sent (one, two at Floral Glow's max level) and
    // the plant they guard (one at a time)
    private int _wispArmorGiven;
    private readonly List<CalendulaWisp> _ownWisps = new List<CalendulaWisp>();
    private bool _wispsMade;
    private readonly List<CalendulaWisp> _sentWisps = new List<CalendulaWisp>();
    private Plant _guarded;

    // how many wisps Floral Glow sends: its max level sends an additional one (Tommy, 2026-12-02), which doubles what the
    // wisps give the guarded plant (their Magic Armor, and a retaliation bolt from each)
    private int SentWispCount => IsPath3Maxed ? 2 : 1;

    // the Magic Armor the guarded plant has from the wisps guarding it, one share each
    public int GuardWispMagicArmor
    {
        get
        {
            int guarding = 0;
            foreach (CalendulaWisp wisp in _sentWisps)
                if (wisp != null && !wisp.Gone) guarding++;
            return WispMagicArmor * Mathf.Max(1, guarding);
        }
    }

    private void VanishSentWisps()
    {
        foreach (CalendulaWisp wisp in _sentWisps)
            if (wisp != null) wisp.Vanish();
        _sentWisps.Clear();
    }

    // how many wisps of her own she has: Illuminate's max level gives her a second (Tommy, 2026-12-02), which doubles what
    // her wisps give her (their Magic Armor, and a retaliation bolt from each)
    private int OwnWispCount => IsPath2Maxed ? 2 : 1;

    protected override void Awake()
    {
        base.Awake();
        LoadData();
        CalendulaGather.Load();

        // LoadData already applied any skill tree path1LevelAdder/path2LevelAdder/
        // path3LevelAdder ("+1 Effective X Point" nodes) and recomputed
        // effectivePath1/2/3Level from them, so re-running these three hooks here bakes that
        // virtual level straight into attackDamage/attackRange/skillDuration/etc.
        OnPath1Upgrade(effectivePath1Level);
        OnPath2Upgrade(effectivePath2Level);
        OnPath3Upgrade(effectivePath3Level);

        Entity.OnEntityHit += HandleEntityHit;

        // free skill readiness on placement - deliberately bypasses UnlockPath3() (which spends
        // sun and adds to totalSunSpent) so this can't be abused for an inflated uproot refund
        if (SkillTreeManager.HasUnlock(this, InstantSkillUnlock))
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
    }

    // her own wisps come with her (in Start, so a tooltip's preview copy, thrown away at once, never makes one). an
    // override: a Start of her own hid Plant.Start from Unity, so her widget, weather and range circles never set up
    protected override void Start()
    {
        base.Start();
        if (BuildingPreview || !HasWispLook) return;
        _wispsMade = true;
        MakeOwnWisps();
    }

    // whether her wisps have something to look like: the flap frames, or the old placeholder
    private bool HasWispLook => (wispFlapFrames != null && wispFlapFrames.Length > 0 && wispFlapFrames[0] != null) || goldenWispSprite != null;

    // as many wisps of her own as she should have; a second one circles opposite the first
    private void MakeOwnWisps()
    {
        if (!_wispsMade || !HasWispLook || !IsAlive) return;
        _ownWisps.RemoveAll(w => w == null || w.Gone);
        while (_ownWisps.Count < OwnWispCount)
        {
            CalendulaWisp wisp = CalendulaWisp.Create(this, wispFlapFrames, wispFlapFrameTime, goldenWispSprite, transform.position);
            if (_ownWisps.Count > 0) wisp.SetAngle(_ownWisps[0].Angle + Mathf.PI * 2f * _ownWisps.Count / OwnWispCount);
            wisp.Orbit(this);
            _ownWisps.Add(wisp);
        }
    }

    // where she sends a wisp from: her first own wisp, or herself
    private Vector3 OwnWispPosition
    {
        get
        {
            foreach (CalendulaWisp wisp in _ownWisps)
                if (wisp != null && !wisp.Gone) return wisp.transform.position;
            return transform.position;
        }
    }

    // Borrowed Light: every plant currently carrying a Floral Glow cast by this Calendula acts as
    // a second illumination source, sharing her Guiding Light/
    // Radiant Aura fork with anything standing in range of the target instead of Calendula herself
    // filled once a frame into one reused list (up to three ticks ask for it in the same frame),
    // and only read inside this Calendula's own Update
    private readonly List<Plant> _floralGlowTargets = new List<Plant>();
    private int _floralGlowTargetsFrame = -1;

    private List<Plant> GetFloralGlowTargets()
    {
        if (_floralGlowTargetsFrame == Time.frameCount) return _floralGlowTargets;
        _floralGlowTargetsFrame = Time.frameCount;
        _floralGlowTargets.Clear();
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            FloralGlowEffect fg = plant.GetEffect<FloralGlowEffect>();
            if (fg != null && fg.source == this) _floralGlowTargets.Add(plant);
        }
        return _floralGlowTargets;
    }

    // reused lists and tags for the ticks below, instead of new ones each time
    private readonly List<Insect> _guidingLightInsects = new List<Insect>();
    private readonly HashSet<Plant> _radiantHealed = new HashSet<Plant>();
    private static readonly HealTag[] RegenTags = { HealTag.Regeneration };

    protected override bool ShowLight => DarknessManager.instance != null && (DarknessManager.instance.isDark || DarknessManager.instance.pitchBlack);
    public override bool ShowDarkCircle => false;

    public override void UpdateStats()
    {
        // her light reaches her attack range, +5% a path 2 level (Tommy)
        baseLightEmissionRange = (GrownAttackRange + attackRangeAdder + (GrownAttackRange * attackRangeMultiplier)) * LightShare;
        // her wisps' Magic Armor is a bonus, not base (Tommy, 2026-12-01): kept in the adder, moved by the difference
        // whenever her path 2 level changes it. each of her own wisps gives it (two at Illuminate's max level)
        int wispArmor = WispMagicArmor * OwnWispCount;
        if (wispArmor != _wispArmorGiven)
        {
            magicArmorAdder += wispArmor - _wispArmorGiven;
            _wispArmorGiven = wispArmor;
        }

        base.UpdateStats();
    }

    protected override void Update()
    {
        base.Update();

        if (attackCooldownTimer < attackCooldown)
            attackCooldownTimer += Time.deltaTime;
        else if (!IsStunned && !IsChanneling && HasInsectsInRange())
        {
            Insect target = FindTarget();
            if (target != null) Attack(target);
        }

        bool borrowedLight = SkillTreeManager.HasUnlock(this, BorrowedLightUnlock);

        // Guiding Light: periodically shreds Armor/Magic Armor on every insect currently
        // illuminated, refreshed often enough that it never lapses while they stay in range.
        // Borrowed Light extends the same shred to insects illuminated by a Floral Glow target
        if (SkillTreeManager.HasUnlock(this, GuidingLightUnlock))
        {
            _guidingLightTimer += Time.deltaTime;
            if (_guidingLightTimer >= GuidingLightInterval)
            {
                _guidingLightTimer = 0f;
                // still a snapshot (an apply hook could change the live list), just into a reused list
                List<Insect> insects = _guidingLightInsects;
                insects.Clear();
                insects.AddRange(Insect.allInsects);
                List<Plant> glowTargets = borrowedLight ? GetFloralGlowTargets() : null;

                foreach (Insect insect in insects)
                {
                    if (insect == null || !insect.IsAlive) continue;
                    if (Vector2.Distance(transform.position, insect.transform.position) > lightEmissionRange) continue;
                    insect.ApplyEffect(new GuidingLightEffect(insect, GuidingLightInterval * 2f, 1, this));
                }

                if (glowTargets != null)
                {
                    foreach (Plant glowTarget in glowTargets)
                    foreach (Insect insect in insects)
                    {
                        if (insect == null || !insect.IsAlive) continue;
                        if (Vector2.Distance(glowTarget.transform.position, insect.transform.position) > lightEmissionRange) continue;
                        insect.ApplyEffect(new GuidingLightEffect(insect, GuidingLightInterval * 2f, 1, this));
                    }
                }
            }
        }

        // Radiant Aura: periodically heals every OTHER plant currently illuminated. Borrowed Light
        // extends the same heal to plants illuminated by a Floral Glow target, deduplicated so a
        // plant lit by both this Calendula and a glow target only gets healed once per tick
        if (SkillTreeManager.HasUnlock(this, RadiantAuraUnlock))
        {
            _radiantAuraTimer += Time.deltaTime;
            if (_radiantAuraTimer >= RadiantAuraInterval)
            {
                _radiantAuraTimer = 0f;
                HashSet<Plant> healed = _radiantHealed;
                healed.Clear();
                foreach (Plant plant in Plant.allPlants)
                {
                    if (plant == null || !plant.IsAlive || plant == this) continue;
                    if (Vector2.Distance(transform.position, plant.transform.position) > lightEmissionRange) continue;
                    healed.Add(plant);
                    plant.Heal(plant.maxHealth * RadiantAuraHealPercent * RadiantAuraInterval, this, RegenTags);
                }

                if (borrowedLight)
                {
                    foreach (Plant glowTarget in GetFloralGlowTargets())
                    foreach (Plant plant in Plant.allPlants)
                    {
                        if (plant == null || !plant.IsAlive || plant == this || healed.Contains(plant)) continue;
                        if (Vector2.Distance(glowTarget.transform.position, plant.transform.position) > lightEmissionRange) continue;
                        healed.Add(plant);
                        plant.Heal(plant.maxHealth * RadiantAuraHealPercent * RadiantAuraInterval, this, RegenTags);
                    }
                }
            }
        }

        UpdateWispAttacks();
        TrackAttackTarget();
        UpdateLock();
        UpdateLockHighlight();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        Entity.OnEntityHit -= HandleEntityHit;
        foreach (CalendulaWisp wisp in _ownWisps)
            if (wisp != null) wisp.Vanish();
        VanishSentWisps();
        if (_lockHighlighted != null) _lockHighlighted.ClearHighlight();
    }

    // ---------- attack: the blow ----------

    // her target by her targeting choice, as the Acorn Knight picks his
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

    protected override GameObject GetHighlightTarget()
    {
        Insect target = FindTarget();
        return target != null ? target.gameObject : null;
    }

    // the flame goes out on the blow frame, so the attack sound plays there too
    protected override bool PlaysOwnAttackSound => true;

    // how long a blown flame takes to reach the end of its way (Tommy, 2026-12-01:
    // slower than the 0.3 s it was, as it is blown and not propelled; it was 0.7 s until 2026-12-27, when he wanted "the fire
    // to move faster, and the damage to be dealt faster too"; the 0.4 is Claude's number)
    private float FlameTime => Mathf.Max(0.05f, CData?.blowFlameTime ?? 0.4f);

    // where her lantern's flame and her free hand are on each frame of the blow clip up to the blow, in art pixels of its
    // 64 px cells from the top left (read off Tommy's art, 2026-12-01). her lantern hangs at her side, then behind her
    // skirt from frame 6; her free hand swings out, then comes across to blow over it
    private static readonly Vector2[] LanternPixels =
    {
        new Vector2(12.5f, 53.5f), new Vector2(13f, 52.5f), new Vector2(13f, 52f), new Vector2(13.5f, 52.5f), new Vector2(14.5f, 52.5f),
        new Vector2(17f, 51.5f), new Vector2(19f, 52.5f), new Vector2(20f, 50f), new Vector2(19.5f, 49f), new Vector2(19.5f, 50f), new Vector2(19.5f, 50f),
    };
    private static readonly Vector2[] HandPixels =
    {
        new Vector2(48f, 39f), new Vector2(53f, 40f), new Vector2(53f, 41f), new Vector2(49f, 38f), new Vector2(44f, 41f),
        new Vector2(30f, 38f), new Vector2(16f, 41f), new Vector2(16f, 37f), new Vector2(13f, 41f), new Vector2(12f, 43f), new Vector2(12f, 44f),
    };

    // an art pixel of the clip's cells in the world, as her body sprite shows it now (mirrored when she faces right)
    private Vector3 ArtPoint(Vector2 pixel)
    {
        SpriteRenderer body = MainRenderer;
        if (body == null) return transform.position;
        float ppu = body.sprite != null ? body.sprite.pixelsPerUnit : 64f;
        Vector2 local = new Vector2(pixel.x - 32f, 32f - pixel.y) / ppu;
        if (body.flipX) local.x = -local.x;
        Vector3 world = body.transform.TransformPoint(local);
        world.z = transform.position.z;
        return world;
    }

    // the flame in her lantern and her free hand on a frame of the clip, in game pixels in the world. past the blow her hand stays there
    public Vector2 LanternPixel(int frame) => ArtPoint(FrameAnchor(LanternPixels, frame)) * GlowArt.PixelsPerTile;
    public Vector2 HandPixel(int frame) => ArtPoint(FrameAnchor(HandPixels, frame)) * GlowArt.PixelsPerTile;

    private static Vector2 FrameAnchor(Vector2[] table, int frame) => table[Mathf.Clamp(frame, 0, table.Length - 1)];

    // the clip plays, and on its blow frame the flame goes out at the target (where it is then, or the way it was when
    // the attack began if it died). while she gathers it, fire streams from her lantern to her hand (CalendulaGather)
    private void Attack(Insect target)
    {
        Attack();
        FaceAttackTarget(target.gameObject);
        float clipLength = Mathf.Max(1, attackClipFrames) / Mathf.Max(0.01f, attackClipFrameRate);
        float speed = Mathf.Max(1f, clipLength / Mathf.Max(0.01f, attackCooldown));
        PlayBodyAnimation(BodyAttackTrigger, clipLength, clipLength / speed);
        float frameRate = Mathf.Max(0.01f, attackClipFrameRate) * speed;
        float blowDelay = Mathf.Max(0, blowFrame) / frameRate;
        float breathTime = Mathf.Max(1, blowEndFrame - blowFrame) / frameRate;
        // in the clip's own seconds: its fire goes as much faster as the clip does
        float clipRate = Mathf.Max(0.01f, attackClipFrameRate);
        _gatherFire ??= new CalendulaGather(this);
        _gatherFire.Begin(speed, clipRate, Mathf.Clamp(chargeEndFrame, 0, blowFrame) / clipRate, Mathf.Max(0, blowFrame) / clipRate, Mathf.Max(1, blowEndFrame - blowFrame) / clipRate);
        _windingUp = true;
        _attackTarget = target;
        Remember(target);
        BeginAttackWindup(blowDelay, () =>
        {
            if (!IsAlive) { _windingUp = false; return; }
            // where it is now if she still sees it; if it died or slipped out of her sight, the insect her targeting
            // picks now; with none, where she last saw it
            TrackAttackTarget();
            _windingUp = false;
            Insect aimed = _attackTarget;
            if (aimed != null && SeesTarget(aimed)) FaceAttackTarget(aimed.gameObject);
            else FacePoint(_attackTargetLast);
            _attackTarget = null;
            Blow(breathTime);
        });
    }

    // her target's last known place (Tommy, 2026-12-01: "if she loses a target while shes channeling, she should still
    // attack at the target's last known location"): kept up while it lives and she sees it (her sight lines and the dark,
    // as her targeting; out of her range still counts), then left where she last saw it
    private Insect _attackTarget;
    private Vector3 _attackTargetLast, _attackBodyLast;
    // from when she begins to gather until she blows
    private bool _windingUp;
    private CalendulaGather _gatherFire;

    private void Remember(Insect insect)
    {
        _attackTargetLast = insect.transform.position;
        _attackBodyLast = insect.GetAimPoint();
    }

    private bool SeesTarget(Insect insect)
    {
        if (insect == null || !insect.IsAlive) return false;
        float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position));
        return IsValidNightTarget(insect, dist) && InSight(insect);
    }

    // while she winds up: if her target dies or slips out of her sight and her targeting picks another insect in her
    // range, she turns to that one and blows at it (Tommy, 2026-12-02); with none, the last place stays
    private void TrackAttackTarget()
    {
        if (_attackTarget != null && SeesTarget(_attackTarget)) { Remember(_attackTarget); return; }
        if (!_windingUp || !_gatherFire.Burns || !IsAlive) return;
        Insect next = FindTarget();
        if (next == null || !next.IsAlive || ReferenceEquals(next, _attackTarget)) return;
        _attackTarget = next;
        Remember(next);
        FaceAttackTarget(next.gameObject);
    }

    // turns her to a place rather than an insect (the remembered one), as her facing does
    private void FacePoint(Vector3 point)
    {
        SpriteRenderer body = MainRenderer;
        float dx = point.x - transform.position.x;
        if (body != null && Mathf.Abs(dx) >= 0.05f) body.flipX = dx > 0f;
    }

    // she breathes golden fire out of the flame on her hand (Tommy), aimed from the top of it at the target's body, for as long as she
    // blows, and what its flames touch is hurt (CalendulaBreath)
    private const float FlameTop = 9f;

    private void Blow(float breathTime)
    {
        if (data != null) SfxPlayer.Play(data.attackSound, transform.position);
        float clipRate = Mathf.Max(0.01f, attackClipFrameRate);
        // the breath is one attack the moment she blows, whatever it hits and whenever (Echo Seed, Tommy, 2026-12-02)
        CalendulaBreath.Blow(this, HandPixel(blowFrame) + Vector2.up * FlameTop, (Vector2)_attackBodyLast * GlowArt.PixelsPerTile, ConeAngle, attackRange, FlameTime, breathTime,
            Mathf.Max(0, blowFrame) / clipRate, attackDamage, RaiseGroupedAttack(), MainRenderer);
    }

    private static readonly DamageTag[] SweepTags       = { DamageTag.AoE, DamageTag.Attack };
    private static readonly DamageTag[] SweepTagsSilent = { DamageTag.AoE, DamageTag.Attack, DamageTag.SilentHit };

    // a flame of her breath touched an insect: the blow's full damage (no falloff, Tommy), marked as this breath's, so it belongs to the one
    // attack. only the first few of a breath are heard. it can come after she is gone
    public void BreathHit(Insect insect, float damage, int breath, bool heard)
    {
        BeginGroupedHit(breath);
        try { insect.Damage(damage, damageType, elementalType, this, true, heard ? SweepTags : SweepTagsSilent); }
        finally { EndGroupedHit(); }
    }

    private static Sprite _sparkSprite;

    // a 1 by 1 white sprite at 64 per unit, one art pixel, tinted and scaled by what uses it (her wisps' embers)
    internal static Sprite PixelSprite()
    {
        if (_sparkSprite != null) return _sparkSprite;
        Texture2D white = new Texture2D(1, 1) { filterMode = FilterMode.Point };
        white.SetPixel(0, 0, Color.white);
        white.Apply();
        _sparkSprite = Sprite.Create(white, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 64f);
        return _sparkSprite;
    }

    // ---------- passive: the backfire ----------

    // an insect's direct Magic hit (not damage over time) on her, or on the plant her sent wisp guards: that wisp shoots a
    // bolt back at the insect after BackfireDelay, no cooldown, one bolt a hit
    private void HandleEntityHit(EntityEventData e)
    {
        if (!IsAlive || e.damageType != DamageType.Magic || !(e.source is Insect attacker) || !attacker.IsAlive) return;
        if (e.tags != null && System.Array.IndexOf(e.tags, DamageTag.DoT) >= 0) return;
        if (!(e.target is Plant hitPlant)) return;
        // every wisp watching over the hit plant retaliates: her own ones (two at Illuminate's max level), or the one she sent
        if (hitPlant == this)
        {
            foreach (CalendulaWisp own in _ownWisps)
                if (own != null && !own.Gone) StartCoroutine(Backfire(own, hitPlant, attacker));
            return;
        }
        if (hitPlant != _guarded) return;
        foreach (CalendulaWisp sent in _sentWisps)
            if (sent != null && !sent.Gone) StartCoroutine(Backfire(sent, hitPlant, attacker));
    }

    // the bolt fizzles if the insect dies first, and never comes if she, the hit plant, or that wisp (its guard over) is gone
    private IEnumerator Backfire(CalendulaWisp wisp, Plant hitPlant, Insect attacker)
    {
        yield return WaitUnfrozen(BackfireDelay);
        if (!IsAlive || wisp == null || wisp.Gone || hitPlant == null || !hitPlant.IsAlive) yield break;
        if (attacker == null || !attacker.IsAlive) yield break;
        if (hitPlant != this && hitPlant != _guarded) yield break;
        wisp.FireBolt(attacker, BoltDamage, CData?.boltSpeed ?? 4.69f);
    }

    // ---------- skill: Floral Glow, the sent wisp ----------

    public override void ActivateSkill()
    {
        if (!SkillReady) return;
        SkillTargetingManager.instance.BeginPlantTargeting(OnTargetConfirmed, this);
    }

    private void OnTargetConfirmed(Plant targetPlant)
    {
        if (targetPlant == null) return;

        // can't target a plant that's already glowing from another Calendula - the click simply
        // doesn't go through, same as any other invalid target, and targeting stays open so the
        // player can immediately pick a different plant without re-clicking the skill
        if (HasForeignFloralGlow(targetPlant))
        {
            SkillTargetingManager.instance.BeginPlantTargeting(OnTargetConfirmed, this);
            return;
        }

        CastFloralGlow(targetPlant, effectivePath3Level + 1);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): the strongest single target attacker (Plant.AttacksOneTarget),
    // the most attack damage times attack speed, picked again each cast, of the plants with a target within the light she
    // would give them (TargetInGivenLight). not herself (her own wisps guard her already) nor a plant another Calendula
    // glows on. its score is 1. locked on a plant (below) she only casts there, by the same light, and not while it still
    // glows, by her or by another Calendula (Claude's picks)
    public override AutoCastPlan PlanAutoCast()
    {
        Plant locked = LivingLock;
        if (locked != null)
        {
            bool wants = locked.GetEffect<FloralGlowEffect>() == null && TargetInGivenLight(locked);
            return AutoCastPlan.At(locked.transform.position, wants ? 1f : 0f, () => CastFloralGlow(locked, effectivePath3Level + 1));
        }
        Plant best = AutoCastAim.BestAlly(StrikerStrength, out _);
        if (best == null) return default;
        return AutoCastPlan.At(best.transform.position, 1f, () => CastFloralGlow(best, effectivePath3Level + 1));
    }

    private float StrikerStrength(Plant plant)
    {
        if (plant == this || HasForeignFloralGlow(plant) || plant.data == null) return 0f;
        if (!plant.AttacksOneTarget || !TargetInGivenLight(plant)) return 0f;
        return Mathf.Max(0.01f, plant.attackDamage * plant.attackSpeed);
    }

    // Tommy, 2026-12-27: "cast only if there is a target within the given illumination range (disregarding obstacles)": an
    // insect stands within the light Floral Glow would give this plant. measured as that light is (DarknessManager), so
    // what stands in between doesn't matter, nor does the dark, which the light would lift. it was an insect within the
    // plant's own reach, for the Leaf Assassin one anywhere on the map. one the plant could never go for doesn't count: under
    // the ground, or a flyer over a melee plant
    private bool TargetInGivenLight(Plant plant)
    {
        if (plant.cannotTargetInsects) return false;
        float light = GuardLight;
        Vector3 at = plant.transform.position;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) continue;
            if ((insect.transform.position - at).sqrMagnitude > light * light) continue;
            if (insect.isBurrowed && !plant.DetectsBurrowed) continue;
            if (plant.IsValidFlightTarget(insect)) return true;
        }
        return false;
    }

    private bool HasForeignFloralGlow(Plant plant)
    {
        FloralGlowEffect existing = plant.GetEffect<FloralGlowEffect>();
        return existing != null && existing.source != this;
    }

    // shared by the manual skill cast and auto cast, does not reopen targeting on its own. she sends a wisp to the plant (two
    // at Floral Glow's max level); Floral Glow lands when the first arrives (WispArrived). one guard at a time (Tommy): a
    // new cast ends the guard she had
    private void CastFloralGlow(Plant targetPlant, int level)
    {
        skillCooldownTimer = skillCooldown;
        if (_guarded != null) _guarded.RemoveEffect<FloralGlowEffect>(this);
        VanishSentWisps();
        _guarded = null;

        if (!HasWispLook)
        {
            // safety fallback so the skill still does something without the wisp's look, rather than
            // silently consuming the cooldown for nothing
            Guard(targetPlant, level, null);
            return;
        }

        Vector3 from = OwnWispPosition;
        int count = SentWispCount;
        for (int i = 0; i < count; i++)
        {
            CalendulaWisp wisp = CalendulaWisp.Create(this, wispFlapFrames, wispFlapFrameTime, goldenWispSprite, from);
            // a second one circles opposite the first
            if (i > 0) wisp.SetAngle(_sentWisps[0].Angle + Mathf.PI * 2f * i / count);
            wisp.SendTo(targetPlant, CData?.floralGlowProjectileSpeed ?? 8f, (w, plant) => WispArrived(w, plant, level));
            _sentWisps.Add(wisp);
        }
    }

    // two Calendulas can both send to the same plant before either wisp lands: the first one to arrive wins, and the
    // other refunds its cooldown and fades, as the petal did
    private void WispArrived(CalendulaWisp wisp, Plant plant, int level)
    {
        if (!_sentWisps.Contains(wisp) || plant == null || !plant.IsAlive)
        {
            wisp.Vanish();
            return;
        }
        // a second wisp joins the guard the first one started
        if (plant == _guarded)
        {
            wisp.Orbit(plant);
            return;
        }
        if (HasForeignFloralGlow(plant))
        {
            skillCooldownTimer = 0f;
            VanishSentWisps();
            return;
        }
        Guard(plant, level, wisp);
    }

    private void Guard(Plant plant, int level, CalendulaWisp wisp)
    {
        _guarded = plant;
        if (wisp != null) wisp.Orbit(plant);
        plant.ApplyEffect(new FloralGlowEffect(plant, skillDuration, level, this, this));
    }

    // FloralGlowEffect's end: her sent wisps fade
    public void OnGuardEnded(Plant plant)
    {
        if (plant != _guarded) return;
        _guarded = null;
        VanishSentWisps();
    }

    // ---------- the skill's lock ----------

    // Tommy, 2026-12-26: "calendula should have a lock on mechanic for the skill so that when playing on Auto, the player can
    // choose which plant the calendula will focus on". the Lock button beside her panel (the Bond button, Plant.UsesBond),
    // there once her skill is unlocked: a click and then a plant locks her on it, another click lets it go. only auto cast
    // reads it (PlanAutoCast), a cast by hand goes where the player says. any plant her skill can go to can be locked.
    // the lock stays with its plant: it moves with a transplant, waits on the tile of a fallen one until it is revived (she
    // picks for herself meanwhile) and ends when the plant is uprooted or another kind stands in its place. it outlives
    // her own death too, like a bond (all Claude's picks)
    private Plant _locked;
    // where it stands or fell, null without a lock, and the prefab it was placed from, to know it again once revived
    private Tile _lockedTile;
    private GameObject _lockedPrefab;
    private Plant _lockHighlighted;

    private Plant LivingLock => _locked != null && _locked.IsAlive ? _locked : null;

    public override bool UsesBond => SkillUnlocked;
    public override bool IsBonded => _lockedTile != null;
    public override string BondWord => "Lock";
    // her skill picks a plant too, so only the lock's own pick counts
    public override bool IsPickingBond =>
        base.IsPickingBond && SkillTargetingManager.instance.IsPickingPlantFor(OnLockTargetConfirmed);

    public override void ToggleBond()
    {
        if (IsBonded) LockOn(null);
        else SkillTargetingManager.instance.BeginPlantTargeting(OnLockTargetConfirmed, this);
    }

    private void OnLockTargetConfirmed(Plant targetPlant)
    {
        if (targetPlant != null) LockOn(targetPlant);
    }

    private void LockOn(Plant plant)
    {
        _locked = plant;
        _lockedTile = plant != null ? plant.occupiedTile : null;
        _lockedPrefab = plant != null ? plant.selfPrefab : null;
    }

    private void UpdateLock()
    {
        if (_lockedTile == null) return;
        if (_locked != null)
        {
            if (_locked.occupiedTile != null) _lockedTile = _locked.occupiedTile;
            return;
        }
        // it fell and still lies there: wait for it
        if (_lockedTile.HasDeadPlant && _lockedTile.deadPlant.prefab == _lockedPrefab) return;
        if (_lockedTile.HasDeadSharer && _lockedTile.deadSharer.prefab == _lockedPrefab) return;
        // revived, it is a new plant on the same tile. anything else there, or nothing, and the lock is over
        Plant kind = _lockedPrefab != null ? _lockedPrefab.GetComponent<Plant>() : null;
        Plant there = Plant.GetPlantOnTile(_lockedTile, kind != null && kind.SharesTile);
        LockOn(there != null && there.selfPrefab == _lockedPrefab ? there : null);
    }

    // while she is selected the plant she is locked on is outlined in yellow, as her old auto cast target was
    private void UpdateLockHighlight()
    {
        Plant desired = IsSelected ? LivingLock : null;
        if (_lockHighlighted != null && _lockHighlighted != desired) _lockHighlighted.ClearHighlight();
        if (desired != null) desired.SetHighlight(Color.yellow);
        _lockHighlighted = desired;
    }

    public override BondState CaptureBondState() =>
        new BondState { partnerTile = _lockedTile, partner = _locked, partnerPrefab = _lockedPrefab };

    // what became of the plant while she was gone is sorted out by the next UpdateLock
    public override void RestoreBondState(BondState state)
    {
        _lockedTile = state.partnerTile;
        _locked = state.partner;
        _lockedPrefab = state.partnerPrefab;
    }

    public override bool TryGetBondTooltip(out string title, out string text, out string clicks)
    {
        const string Auto = "<b>Auto Cast</b>", Glow = "<color=orange><b>Floral Glow</b></color>";
        const string Lit = "within the <color=green><b>Illumination Range</b></color> it gives";
        string how;
        if (IsPickingBond)
        {
            title = "Lock: Pick one";
            text = $"Click the plant the {GetName()} should keep {Glow} for.";
            how = "Right click to cancel";
        }
        else if (IsBonded)
        {
            Plant kind = _locked != null ? _locked : _lockedPrefab != null ? _lockedPrefab.GetComponent<Plant>() : null;
            string name = $"<b>{(kind != null ? kind.DisplayName : "plant")}</b>";
            title = "Lock: On";
            text = _locked == this
                ? $"With {Auto} on, the {GetName()} keeps {Glow} for herself, and casts it once an insect is {Lit}."
                : $"With {Auto} on, the {GetName()} sends {Glow} only to the {name}, once an insect is {Lit}.";
            if (_locked == null) text += $"\n\nThe {name} has fallen. Until it is revived, the {GetName()} picks a plant herself.";
            how = "Left click to let go";
        }
        else
        {
            title = "Lock: Off";
            text = $"With {Auto} on, the {GetName()} sends {Glow} to the strongest attacker with an insect {Lit}. " +
                   "Lock her on a plant and she keeps it for that one.";
            how = "Left click, then click a plant";
        }
        clicks = $"<color=grey>[{how}]</color>";
        return true;
    }

    // ---------- Petals' max level: the wisps attack ----------

    // every golden wisp also unleashes normal attacks (Tommy, 2026-12-02): her own ones and the one she sent, each as often
    // as she attacks (wispAttackSpeedShare of her Attack Speed), a bolt of wispAttackDamageShare of her Attack Damage, Fire
    // Magic, an attack and coordinated damage. her own wisps shoot at her target; the sent one at the insect nearest the
    // plant it guards, within her attack range of that plant (Claude's pick, proposal)
    private void UpdateWispAttacks()
    {
        if (!IsPath1Maxed || !IsAlive) return;
        float interval = WispAttackInterval;
        foreach (CalendulaWisp wisp in _ownWisps) WispAttack(wisp, this, interval);
        if (_guarded != null)
            foreach (CalendulaWisp wisp in _sentWisps) WispAttack(wisp, _guarded, interval);
    }

    private void WispAttack(CalendulaWisp wisp, Plant anchor, float interval)
    {
        if (wisp == null || wisp.Gone || wisp.Travelling || anchor == null || !anchor.IsAlive) return;
        if (wisp.attackTimer < interval) wisp.attackTimer += Time.deltaTime;
        if (wisp.attackTimer < interval) return;
        Insect target = anchor == this ? FindTarget() : NearestInsectTo(anchor);
        if (target == null) return;
        wisp.attackTimer = 0f;
        wisp.FireBolt(target, attackDamage * WispDamageShare, CData?.boltSpeed ?? 4.69f, CalendulaBolt.AttackTags);
    }

    // the insect nearest the plant, within her attack range of it, that she could target (the dark, burrowed) and the plant
    // has a clear line to, since the bolt breaks on what stands in its way (2026-12-28)
    private Insect NearestInsectTo(Plant anchor)
    {
        Insect best = null;
        float bestDistance = float.MaxValue;
        Vector2 from = anchor.transform.position;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) continue;
            float distance = Vector2.Distance(from, insect.transform.position);
            if (distance > attackRange || distance >= bestDistance) continue;
            if (!IsValidNightTarget(insect, insect.SeenDistance(distance))) continue;
            Vector2 feet = insect.transform.position;
            if (!LineOfSight.SeesBetween(from, 0f, feet, insect.GetAimPoint().y - feet.y, anchor.OnHighground)) continue;
            best = insect;
            bestDistance = distance;
        }
        return best;
    }

    // ---------- paths ----------

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + (CData?.path1AttackDamagePerLevel ?? 4f) * level;
        baseAttackSpeed  = data.baseAttackSpeed  + (CData?.path1AttackSpeedPerLevel  ?? 0.02f) * level;
    }

    public override void OnPath2Upgrade(int level)
    {
        baseAttackRange = data.baseAttackRange + (CData?.path2AttackRangePerLevel ?? 0.2f) * level;
        baseMagicArmor  = data.baseMagicArmor;
        // Illuminate's max level: her second wisp joins her
        MakeOwnWisps();
    }

    public override void OnPath3Unlock()
    {
        skillCooldownTimer = 0f;
    }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + (CData?.path3SkillDurationPerLevel ?? 2f) * level;
    }

    // ---------- texts ----------

    public override string GetName() => TitleName("orange");
    public override string GetDescription() => $"A wanderer of the gloomy forest, the {GetName()}'s lantern illuminates the area around her, allowing her friends to see in the dark. She blows the magical golden flames from her lantern and commands her <color=#FFD700><b>Golden Wisp</b></color> to aid a friendly plant.";
    public override string GetPath1Name() => "Petals";
    public override string GetPath2Name() => "Illuminate";
    public override string GetPath3Name() => "Floral Glow";

    public override string GetAttackDescription()
        => $"Gathers flame in her hand and blows it towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} to every insect caught within the <color=green><b>{ConeAngle:F0}</b></color> degree cone.";

    public override string GetPassiveDescription() =>
        $"Illuminates the surrounding area allowing plants to gain vision on insects. Her <color=green><b>Base Illumination Range</b></color> is equal to <color=green><b>{LightShare * 100f:F0}%</b></color> of her <color=green><b>Attack Range</b></color>.\n\n" +
        $"The {GetName()} is watched over by one of her <color=#FFD700><b>Golden Wisps</b></color>, which grants her <color=green><b>+{WispMagicArmor}</b></color> <color=#FF69B4><b>Magic Armor</b></color>. Whenever the {GetName()} receives direct <color=#FFB6C1><b>Magic Damage</b></color>, the wisp retaliates, dealing <color=green><b>{BoltDamage:F0}</b></color> {PlantData.DamageTypeLabel(damageType)}.";

    public override string GetSkillDesription() =>
        $"Summon and command a <color=#FFD700><b>Golden Wisp</b></color> to come to the aid of a plant, granting <color=orange><b>Floral Glow</b></color> for <color=green><b>{skillDuration:F0}s</b></color>. While benefitting from <color=orange><b>Floral Glow</b></color>, the plant gains <color=green><b>{GuardAttackSpeedBonus * 100f:F0}%</b></color> <color=green><b>Attack Speed</b></color>, the same amount of <color=#FF69B4><b>Magic Armor</b></color> as one <color=#FFD700><b>Golden Wisp</b></color> grants the {GetName()}, and its single target attacks deal an additional <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage * FloralGlowDamageScaling:F0}</b></color> [<color=#FFB6C1><b>+{skillDamageMultiplier * magicPower:F0}</b></color>] {PlantData.DamageTypeLabel(damageType)} <color=#FF80C0><b>On-Hit</b></color>.\n\n" +
        $"Plants watched over by a <color=#FFD700><b>Golden Wisp</b></color> emit the same light as the {GetName()}.";

    // Petals' max level (Tommy, 2026-12-02): "Golden Wisp now also unleashes normal attacks. Dealing [50% Attack Damage]
    // Magic Damage every [100% Attack Speed]"; their damage counts as coordinated damage
    private float WispDamageShare => CData?.wispAttackDamageShare ?? 0.5f;
    private float WispSpeedShare => CData?.wispAttackSpeedShare ?? 1f;
    private float WispAttackInterval => 1f / Mathf.Max(0.01f, attackSpeed * WispSpeedShare);

    public override string GetPath1Description(bool details = false)
    {
        float adpl   = CData?.path1AttackDamagePerLevel ?? 4f;
        float aspl   = CData?.path1AttackSpeedPerLevel  ?? 0.02f;
        float conepl = CData?.path1ConeAnglePerLevel    ?? 3f;
        string desc = details
            ? $"Gathers flame in her hand and blows it towards her target, dealing <color={PlantData.ElementalColor(elementalType)}><b>[100% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)} to every insect caught within the <color=green><b>[({CData?.baseConeAngle ?? 30f:F0}) + ({conepl:F0}/Lvl.)]</b></color> degree cone."
            : GetAttackDescription();
        return $"Attack:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Damage</b></color> by <color=green><b>{adpl:F0}</b></color> per level. [<color=green><b>+{adpl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Attack Speed</b></color> by <color=green><b>{aspl:0.##}</b></color> per level. [<color=green><b>+{aspl * effectivePath1Level:0.##}</b></color>]\n\n" +
               $"Widen the cone by <color=green><b>{conepl:F0}</b></color> degrees per level. [<color=green><b>+{conepl * effectivePath1Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path1Level, details ? $"<color=#FFD700><b>Golden Wisps</b></color> now also unleash normal attacks, dealing <color={PlantData.ElementalColor(elementalType)}><b>[{WispDamageShare * 100f:F0}% Attack Damage]</b></color> {PlantData.DamageTypeLabel(damageType)} every <color=green><b>[{WispSpeedShare * 100f:F0}% Attack Speed]</b></color>." : $"<color=#FFD700><b>Golden Wisps</b></color> now also unleash normal attacks, dealing <color={PlantData.ElementalColor(elementalType)}><b>{attackDamage * WispDamageShare:F0}</b></color> {PlantData.DamageTypeLabel(damageType)} every <color=green><b>{WispAttackInterval:0.##}s</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path1Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath1Level - path1Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath2Description(bool details = false)
    {
        float rangepl = CData?.path2AttackRangePerLevel    ?? 0.2f;
        float lightpl = CData?.path2LightSharePerLevel     ?? 0.05f;
        float mrpl    = CData?.path2WispMagicArmorPerLevel ?? 6f;
        float boltpl  = CData?.path2BoltDamagePerLevel     ?? 9f;
        // tommy's wording (2026-12-02)
        string p2Bonus = $"The {GetName()} gains an additional <color=#FFD700><b>Golden Wisp</b></color> warding her, effectively benefitting her from the bonuses of two <color=#FFD700><b>Wisps</b></color>.";
        string desc = details
            ? $"Illuminates the surrounding area allowing plants to gain vision on insects. Her <color=green><b>Base Illumination Range</b></color> is equal to <color=green><b>[({(CData?.baseLightShare ?? 1f) * 100f:F0}%) + ({lightpl * 100f:F0}%/Lvl.)]</b></color> of her <color=green><b>Attack Range</b></color>.\n\n" +
              $"The {GetName()} is watched over by one of her <color=#FFD700><b>Golden Wisps</b></color>, which grants her <color=green><b>+[({CData?.baseWispMagicArmor ?? 12f:F0}) + ({mrpl:F0}/Lvl.)]</b></color> <color=#FF69B4><b>Magic Armor</b></color>. Whenever the {GetName()} receives direct <color=#FFB6C1><b>Magic Damage</b></color>, the wisp retaliates, dealing <color=green><b>[({CData?.baseBoltDamage ?? 36f:F0}) + ({boltpl:F0}/Lvl.)]</b></color> {PlantData.DamageTypeLabel(damageType)}."
            : GetPassiveDescription();
        return $"Special:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase <color=green><b>Base Attack Range</b></color> by <color=green><b>{rangepl:0.##}</b></color> per level. [<color=green><b>+{rangepl * effectivePath2Level:0.##}</b></color>]\n\n" +
               $"Increase <color=green><b>Base Illumination Range</b></color> by <color=green><b>{lightpl * 100f:F0}%</b></color> of <color=green><b>Attack Range</b></color> per level. [<color=green><b>+{lightpl * effectivePath2Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the wisp's <color=#FF69B4><b>Magic Armor</b></color> by <color=green><b>{mrpl:F0}</b></color> per level. [<color=green><b>+{mrpl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"Increase the bolt's damage by <color=green><b>{boltpl:F0}</b></color> per level. [<color=green><b>+{boltpl * effectivePath2Level:F0}</b></color>]\n\n" +
               $"{Level5Section(path2Level, p2Bonus)}\n\n" +
               $"Level: [<color=green><b>{path2Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath2Level - path2Level})</b></color>\n\n" +
               ShiftHint(details);
    }

    public override string GetPath3Description(bool details = false)
    {
        float durpl  = CData?.path3SkillDurationPerLevel ?? 2f;
        float dmgScalingBase = CData?.floralGlowBaseDamageScaling ?? 0.25f;
        float dmgScalingPerLevel = CData?.floralGlowDamageScalingPerLevel ?? 0.05f;
        float aspl = CData?.path3GuardAttackSpeedPerLevel ?? 0.05f;
        string desc = details
            ? $"Summon and command a <color=#FFD700><b>Golden Wisp</b></color> to come to the aid of a plant, granting <color=orange><b>Floral Glow</b></color> for <color=green><b>[({data.baseSkillDuration:F0}) + ({durpl:F0}/Lvl.)]</b></color> seconds. While benefitting from <color=orange><b>Floral Glow</b></color>, the plant gains <color=green><b>[({(CData?.guardBaseAttackSpeedBonus ?? 0.1f) * 100f:F0}%) + ({aspl * 100f:F0}%/Lvl.)]</b></color> <color=green><b>Attack Speed</b></color>, the same amount of <color=#FF69B4><b>Magic Armor</b></color> as one <color=#FFD700><b>Golden Wisp</b></color> grants the {GetName()}, and its single target attacks deal an additional <color={PlantData.ElementalColor(elementalType)}><b>[({dmgScalingBase * 100f:F0}%) + ({dmgScalingPerLevel * 100f:F0}%/Lvl.) Attack Damage + </b></color><color=#FFB6C1><b>{skillDamageMultiplier * 100f:F0}% Magic Power</b></color><color={PlantData.ElementalColor(elementalType)}><b>]</b></color> {PlantData.DamageTypeLabel(damageType)} <color=#FF80C0><b>On-Hit</b></color>.\n\n" +
              $"Plants watched over by a <color=#FFD700><b>Golden Wisp</b></color> emit the same light as the {GetName()}, and benefit from its retaliation as well."
            : GetSkillDesription();
        return $"Skill:\n\n{desc}\n\n{UpgradesBreak}" +
               $"Increase duration by <color=green><b>{durpl:F0}</b></color> seconds per level. [<color=green><b>+{durpl * effectivePath3Level:F0}</b></color>]\n\n" +
               $"Increase <color=green><b>Attack Damage</b></color> scaling by <color=green><b>{dmgScalingPerLevel * 100f:F0}%</b></color> per level. [<color=green><b>+{dmgScalingPerLevel * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"Increase the guarded plant's <color=green><b>Attack Speed</b></color> by <color=green><b>{aspl * 100f:F0}%</b></color> per level. [<color=green><b>+{aspl * effectivePath3Level * 100f:F0}%</b></color>]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"The {GetName()} sends an additional <color=#FFD700><b>Golden Wisp</b></color> to her target, effectively benefitting them from the bonuses of two <color=#FFD700><b>Wisps</b></color>.")}\n\n" +
               $"Level: [<color=green><b>{path3Level}/{pathLevelCap}</b></color>] <color=green><b>(+{effectivePath3Level - path3Level})</b></color>\n\n" +
               ShiftHint(details);
    }
}
