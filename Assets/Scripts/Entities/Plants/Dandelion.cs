using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// the dandelion, an apprentice wizard of the wind (Tommy, 2026-12-04, GD - Dandelion Wizard Prompt; he/him). his attack is
// an instant beam of Wind Magic from his wand (Tommy: still projectile damage, and still a shooter, so it needs a clear line
// to its target) that chains on to 1 + Attack level more insects within 2 tiles, each chain a beam too and 10% weaker,
// added up (DandelionBeam is how it looks). his passive, Intercept, catches an insect's projectile in his attack range once
// it's within 1 tile of its target, whoever it's aimed at, and sends it back at its shooter as his own (Interceptable,
// ReturnedShot). his skill charges a cyclone that goes back along the path towards the entrance, carrying every insect
// in it but the heavy ones, which it slows, while lightning chains between all of them every half second (DandelionCyclone).
// numbers not set by Tommy are Claude's (proposal), on DandelionData
public class Dandelion : Shooter
{
    // no Twin Pod (Tommy, 2026-12-25: projectile attacks only): his attack is a wand beam, not a projectile
    public override bool FiresTwinShots => false;

    private DandelionData DData => data as DandelionData;

    // plant growth node unlock ids (Tommy, 2026-12-05, GD - Dandelion Plant Growth Prompt). the ids keep the names the nodes
    // had first, so saves keep what was bought: 5.1 Counterspell, 5.2 Double Catch, 10.1 Hurricane, 10.2 Elemental Vortex
    public const string CounterspellUnlock    = "dandelion_windfall";
    public const string DoubleCatchUnlock     = "dandelion_overgrowth";
    public const string HurricaneUnlock       = "dandelion_tailwind";
    public const string ElementalVortexUnlock = "dandelion_seedbomb";
    public const string InstantSkillUnlock    = "dandelion_instant_skill";

    // Counterspell (Tommy): once a projectile he caught is sent back, +1.5 attack speed for his next 3 wand bolts; a new
    // one before they're used starts the 3 again (proposal)
    private const float CounterspellAttackSpeed = 1.5f;
    private const int CounterspellAttacks = 3;
    // Double Catch (Tommy): Intercept holds 2 charges, coming back one at a time on its cooldown (proposal)
    private const int DoubleCatchCharges = 2;
    // the bar's second charge fills over the first in his laser's cyan (proposal)
    private static readonly Color SecondChargeColor = new Color32(0x2F, 0xEF, 0xDF, 0xFF);

    private const string WindColor = "#B2EBF2";
    private static readonly Color WindTint = new Color(0.698f, 0.922f, 0.949f);

    // wand beam. a piercing bonus from anywhere adds chains, as it adds the leaf assassin's bounces
    public int Chains => (DData?.baseChains ?? 1) + (DData?.path2ChainsPerLevel ?? 1) * effectivePath2Level + piercing;
    private float ChainJump => (DData?.chainJumpRange ?? 3f) * Tile.CellSize;
    private float ChainFalloff => DData?.chainFalloff ?? 0.1f;
    // the point of his wand in each frame of his idle (Tommy's idle v2, 2026-12-04: the wand rises and sinks with his
    // breathing), art pixels from the frame's top left, his unflipped art facing left. read off the sheet's 17 frames, after
    // the sheet was moved 3 px left so he is centred and turns round in place (Tommy, 2026-12-04): if the art changes,
    // these need reading off again. a frame not in it uses frame 0's point
    private static readonly Dictionary<string, Vector2> WandTips = new Dictionary<string, Vector2>
    {
        { "dandelion_idle_0", new Vector2(7f, 31f) },
        { "dandelion_idle_1", new Vector2(8f, 30f) },
        { "dandelion_idle_2", new Vector2(9f, 29f) },
        { "dandelion_idle_3", new Vector2(9f, 29f) },
        { "dandelion_idle_4", new Vector2(9f, 29f) },
        { "dandelion_idle_5", new Vector2(8f, 30f) },
        { "dandelion_idle_6", new Vector2(7f, 31f) },
        { "dandelion_idle_7", new Vector2(7f, 31f) },
        { "dandelion_idle_8", new Vector2(7f, 31f) },
        { "dandelion_idle_9", new Vector2(7f, 31f) },
        { "dandelion_idle_10", new Vector2(7f, 30f) },
        { "dandelion_idle_11", new Vector2(7f, 29f) },
        { "dandelion_idle_12", new Vector2(7f, 31f) },
        { "dandelion_idle_13", new Vector2(7f, 31f) },
        { "dandelion_idle_14", new Vector2(7f, 31f) },
        { "dandelion_idle_15", new Vector2(7f, 31f) },
        { "dandelion_idle_16", new Vector2(7f, 31f) },
        // his wand flick (Tommy, 2026-12-05, gd_dandelion_attack): 82 by 76 cells, the export's 76 widened by 6 empty
        // columns on the right so his body is the middle, read off each frame: the wand's top left end while it points
        // left, its top while he raises it (frames 2 to 4). the beam leaves on frame 5 (dandelion_attack_4)
        { "dandelion_attack_0", new Vector2(15f, 37f) },
        { "dandelion_attack_1", new Vector2(18f, 35f) },
        { "dandelion_attack_2", new Vector2(23f, 33f) },
        { "dandelion_attack_3", new Vector2(28f, 34f) },
        { "dandelion_attack_4", new Vector2(1f, 46f) },
        { "dandelion_attack_5", new Vector2(1f, 46f) },
        { "dandelion_attack_6", new Vector2(1f, 46f) },
        { "dandelion_attack_7", new Vector2(1f, 46f) },
        { "dandelion_attack_8", new Vector2(7f, 42f) },
        // his intercept (Tommy, 2026-12-05, gd_dandelion_intercept), cells like the attack's: the wand's end in each frame,
        // where his hold laser starts, so it follows the wand (Tommy). on frames 4 and 7 the wand is hidden behind his hair
        // as it swings: frame 4 swinging it back over his head (the top of his hair), frame 7 bringing it up again for the
        // flick (where it goes behind his hair above his raised hand), so the laser's start sweeps along the wand's path
        { "dandelion_intercept_0", new Vector2(12f, 35f) },
        { "dandelion_intercept_1", new Vector2(14f, 32f) },
        { "dandelion_intercept_2", new Vector2(19f, 28f) },
        { "dandelion_intercept_3", new Vector2(40f, 10f) },
        { "dandelion_intercept_4", new Vector2(62f, 36f) },
        { "dandelion_intercept_5", new Vector2(63f, 41f) },
        { "dandelion_intercept_6", new Vector2(21f, 26f) },
        { "dandelion_intercept_7", new Vector2(13f, 39f) },
        { "dandelion_intercept_8", new Vector2(9f, 51f) },
        { "dandelion_intercept_9", new Vector2(9f, 45f) },
        { "dandelion_intercept_10", new Vector2(11f, 36f) },
        { "dandelion_intercept_11", new Vector2(11f, 36f) },
    };
    private static readonly Vector2 WandTipFrame0 = new Vector2(7f, 31f);
    // the beam's hit is still projectile damage (Tommy). the chained hits: attacks only at his attack's level 5 (Tommy).
    // a returned projectile's chains are counters too
    private static readonly DamageTag[] HitTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget };
    // every chain hit is Passive Damage, whatever it chains from (Tommy, 2026-12-04)
    private static readonly DamageTag[] ChainTags = { DamageTag.Projectile, DamageTag.SingleTarget, DamageTag.PassiveDamage };
    private static readonly DamageTag[] ChainAttackTags = { DamageTag.Projectile, DamageTag.Attack, DamageTag.SingleTarget, DamageTag.PassiveDamage };

    // intercept
    // never under 1 second, whatever lowers it (Tommy, 2026-12-05; it was 0.5)
    private const float MinInterceptCooldown = 1f;
    private float InterceptCooldown =>
        Mathf.Max(MinInterceptCooldown, (DData?.baseInterceptCooldown ?? 6f) - (DData?.path2InterceptCooldownPerLevel ?? 0.5f) * effectivePath2Level);
    private float InterceptBase => DData?.interceptBaseShare ?? 2f;
    private float InterceptMpScaling => DData?.interceptMagicPowerScaling ?? 0.02f;
    private float InterceptBonus => magicPower * InterceptMpScaling;
    // catches he has in hand (1, 2 with Double Catch), full from the start, and how far the next one has come back
    private int _interceptCharges = -1;
    private float _rechargeTimer;
    private int MaxInterceptCharges => SkillTreeManager.HasUnlock(this, DoubleCatchUnlock) ? DoubleCatchCharges : 1;

    // cyclone
    private float CycloneChargeTime => DData?.cycloneChargeTime ?? 1f;
    private float CycloneSpeed => DData?.cycloneSpeed ?? 0.6f;
    private float CycloneRadius => (DData?.cycloneRadius ?? 1.5f) * Tile.CellSize * CycloneSize;
    // plant growth 10.1 Hurricane (Tommy, 2026-12-05, round 2): the cyclone is 35% bigger (its reach and its look) and lasts
    // 50% longer, on top of its Skill Duration; the node's text says these numbers
    private const float HurricaneSize = 1.35f;
    private const float HurricaneDuration = 1.5f;
    private bool HasHurricane => SkillTreeManager.HasUnlock(this, HurricaneUnlock);
    private float CycloneSize => HasHurricane ? HurricaneSize : 1f;
    private float CycloneDuration => skillDuration * (HasHurricane ? HurricaneDuration : 1f);
    // a strike of its lightning: flat, more a Skill level, + 7.5% magic power
    private float CycloneBaseDamage => (DData?.cycloneBaseDamage ?? 9f) + (DData?.path3CycloneDamagePerLevel ?? 3f) * effectivePath3Level;
    private float CycloneMpPercent => DData?.cycloneMagicPowerPercent ?? 0.075f;
    private float CycloneSlow => DData?.cycloneSlow ?? 0.4f;
    private float CycloneStrikeInterval => DData?.cycloneTickInterval ?? 0.5f;
    private float CycloneStrikeDamage => CycloneBaseDamage + magicPower * CycloneMpPercent;

    protected override void Awake()
    {
        base.Awake();
        LoadData();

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
        TickIntercept();
        UpdateCycloneAim();
        UpdateHold();
    }

    // the bar under his health shows the intercept coming back, always shown and in wind's colour (Tommy, 2026-12-05)
    protected override bool GetPassiveBarVisible() => true;
    protected override bool PassiveBarAlwaysShown => true;
    protected override Color? PassiveBarColor => WindTint;
    // with Double Catch two colours (Tommy): the first charge fills in wind's colour; once it's full the second fills over it
    // in his laser's cyan
    protected override float GetPassiveBarFill() =>
        _interceptCharges >= 1 ? 1f : RechargeShare();
    protected override float GetPassiveBarSecondFill() =>
        MaxInterceptCharges < 2 ? -1f : _interceptCharges >= 2 ? 1f : _interceptCharges == 1 ? RechargeShare() : 0f;
    protected override Color? PassiveBarSecondColor => SecondChargeColor;
    private float RechargeShare() => InterceptCooldown > 0f ? Mathf.Clamp01(_rechargeTimer / InterceptCooldown) : 1f;

    // wand beam

    // his wand flick (Tommy, 2026-12-05, gd_dandelion_attack): 9 frames over 0.91 s, the beam leaves on frame 5, 0.45 s in,
    // as the wand snaps forward. played faster only when his attack comes round sooner than the clip lasts (Rhodiola's way)
    private const string BodyAttackTrigger = "Attack";
    private const float AttackClipLength = 0.91f;
    private const float AttackReleaseTime = 0.45f;
    private Insect _flickTarget;
    private Coroutine _flickRoutine;

    // the attack sound plays when the beam leaves, not when the flick starts
    protected override bool PlaysOwnAttackSound => true;

    protected override void Shoot(Vector3 target)
    {
        GameObject picked = FindTarget();
        Insect insect = picked != null ? picked.GetComponent<Insect>() : null;
        if (insect == null || !insect.IsAlive) return;
        if (_flickRoutine != null) { StopCoroutine(_flickRoutine); _flickRoutine = null; ReleaseBeam(); }
        _flickTarget = insect;
        float speed = Mathf.Max(1f, AttackClipLength / Mathf.Max(0.01f, attackCooldown));
        PlayBodyAnimation(BodyAttackTrigger, AttackClipLength, AttackClipLength / speed);
        _flickRoutine = StartCoroutine(ReleaseAfter(AttackReleaseTime / speed));
    }

    private IEnumerator ReleaseAfter(float seconds)
    {
        if (seconds > 0f) yield return WaitUnfrozen(seconds);
        _flickRoutine = null;
        ReleaseBeam();
    }

    // the beam hits at once, where things are now (no lead, nothing flies). the target was picked with a clear line to it,
    // like any shooter's (Plant.InSight), but another insect on the way takes it first, as it would a projectile (Tommy,
    // 2026-12-04: like the snowdrop's ice beam, FirstInTheWay). if the insect the flick was for died, or left his range or
    // his sight meanwhile, it goes to whoever his targeting picks now; nothing if he was stunned, caught a projectile or
    // started his cyclone since the flick began
    private void ReleaseBeam()
    {
        Insect insect = _flickTarget;
        _flickTarget = null;
        if (!IsAlive || IsStunned || IsChanneling || AttackHeld) return;
        if (insect == null || !insect.IsAlive || !CanReachInsect(insect))
        {
            GameObject again = FindTarget();
            insect = again != null ? again.GetComponent<Insect>() : null;
        }
        if (insect == null || !insect.IsAlive) return;
        FaceAttackTarget(insect.gameObject);
        Vector3 wand = SnapWandPoint();
        if (data != null) SfxPlayer.Play(data.attackSound, wand);
        insect = FirstInTheWay(wand, insect) ?? insect;
        Vector3 aim = insect.GetAimPoint();
        DandelionBeam beam = DandelionBeam.Play(wand, aim, GetMainRenderer(), DData?.beamSeedSprite);
        PlayBeamGlints(wand, DData?.wandGlints ?? 6, DData?.wandGlintSpread ?? 0.06f);
        PlayBeamGlints(aim, DData?.targetGlints ?? 10, DData?.targetGlintSpread ?? 0.15f);
        insect.Damage(attackDamage, damageType, elementalType, this, true, HitTags);
        StartCoroutine(ChainRoutine(insect, beam, aim, attackDamage, damageType, elementalType, IsPath1Maxed ? ChainAttackTags : ChainTags));
        SpendCounterspell();
    }

    // Counterspell (plant growth 5.1): a wand bolt uses one of its attacks; the last one ends it
    private void SpendCounterspell()
    {
        CounterspellEffect counterspell = GetEffect<CounterspellEffect>();
        if (counterspell == null) return;
        counterspell.attacksLeft--;
        if (counterspell.attacksLeft <= 0) RemoveEffect<CounterspellEffect>();
    }

    // Counterspell starts as a caught projectile is sent back
    private void StartCounterspell()
    {
        if (!SkillTreeManager.HasUnlock(this, CounterspellUnlock)) return;
        CounterspellEffect counterspell = GetEffect<CounterspellEffect>();
        if (counterspell != null) counterspell.attacksLeft = CounterspellAttacks;
        else ApplyEffect(new CounterspellEffect(this, this, CounterspellAttackSpeed, CounterspellAttacks));
    }

    // where his beam leaves him: the point of his wand in the frame he's showing, through the sprite's pivot and pixels
    // per unit, on whichever side he faces
    public Vector3 WandTip => WandPoint();
    // how near its target a projectile must be for him to catch it (Tommy: 1 tile)
    private float CatchDistance => (DData?.interceptCatchDistance ?? 1f) * Tile.CellSize;

    // the first other insect the beam touches on its way to its target, or null: tested like a projectile along it
    // (Projectile.HandleInsectHits), its ground spot running from his feet to the target's and its drawn spot from his wand
    // to the target's middle, both within the projectile hit sizes (PlantData's projectile hitbox radii) plus the insect's,
    // so one walking under a beam that rises to a flyer isn't in its way
    private Insect FirstInTheWay(Vector3 wand, Insect target)
    {
        Vector2 drawnFrom = wand, drawnTo = target.GetAimPoint();
        Vector2 groundFrom = transform.position, groundTo = target.transform.position;
        Vector2 drawn = drawnTo - drawnFrom;
        float lengthSq = drawn.sqrMagnitude;
        if (lengthSq < 0.0001f) return null;
        float baseRadius = data != null ? data.baseProjectileHitboxRadius : 0.1f;
        float visualRadius = data != null ? data.baseProjectileVisualHitboxRadius : 0.1f;
        Insect first = null;
        float firstAlong = 1f;
        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || insect == target || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed) continue;
            Vector2 aim = insect.GetAimPoint();
            float along = Vector2.Dot(aim - drawnFrom, drawn) / lengthSq;
            if (along <= 0f || along >= firstAlong) continue;
            float visualReach = visualRadius + insect.VisualHitboxRadius;
            if ((drawnFrom + drawn * along - aim).sqrMagnitude > visualReach * visualReach) continue;
            float baseReach = baseRadius + insect.BaseHitboxRadius;
            Vector2 ground = Vector2.Lerp(groundFrom, groundTo, along);
            if ((ground - (Vector2)insect.transform.position).sqrMagnitude > baseReach * baseReach) continue;
            firstAlong = along;
            first = insect;
        }
        return first;
    }

    private Vector3 WandPoint()
    {
        SpriteRenderer body = GetMainRenderer();
        if (body == null) return transform.position + Vector3.up * 0.25f;
        Sprite sprite = body.sprite;
        Vector2 tip = sprite != null && WandTips.TryGetValue(sprite.name, out Vector2 known) ? known : WandTipFrame0;
        float ppu = sprite != null ? sprite.pixelsPerUnit : 64f;
        Vector2 pivot = sprite != null ? sprite.pivot : new Vector2(32f, 32f);
        float height = sprite != null ? sprite.rect.height : 64f;
        return ArtPoint(body, tip, pivot, height, ppu);
    }

    // where his wand points on the flick's snap frame (frame 5, dandelion_attack_4), whatever frame shows right now: the beam
    // leaves at that frame's start, while the frame before it is still on screen until the animator next updates, which
    // put the beam on his face (Tommy, 2026-12-05: "the beam should come out of his wand, rather than his body"). the attack
    // sheet's cells are 82 by 76 with a centre pivot at 64 per unit
    private static readonly Vector2 SnapWandTip = new Vector2(1f, 46f);
    private static readonly Vector2 AttackCellPivot = new Vector2(41f, 38f);
    private const float AttackCellHeight = 76f;

    private Vector3 SnapWandPoint()
    {
        SpriteRenderer body = GetMainRenderer();
        if (body == null) return transform.position + Vector3.up * 0.25f;
        return ArtPoint(body, SnapWandTip, AttackCellPivot, AttackCellHeight, 64f);
    }

    // an art pixel (from its frame's top left, his unflipped art facing left) in the world, through the frame's pivot and
    // pixels per unit, on whichever side he faces
    private static Vector3 ArtPoint(SpriteRenderer body, Vector2 pixel, Vector2 pivot, float height, float ppu)
    {
        Vector3 local = new Vector3((pixel.x - pivot.x) / ppu, (height - pixel.y - pivot.y) / ppu, 0f);
        if (body.flipX) local.x = -local.x;
        return body.transform.TransformPoint(local);
    }

    // true while a chain hit is being dealt: a chain never starts from one
    private bool _dealingChainHit;

    // his usual chains from an insect a projectile he sent back hit, once it's an Attack at his passive's level 5 (Tommy,
    // 2026-12-05: its max level bonus): the projectile's own hit is only on that insect, in its own element; the chains are
    // his, Wind Magic from his attack damage with the usual chain tags, as after his wand bolt. a chain hit never starts more
    // chains: chains only start from the wand bolt's hit and here
    public void ChainFrom(Insect from)
    {
        if (from == null || _dealingChainHit) return;
        StartCoroutine(ChainRoutine(from, null, from.GetAimPoint(), attackDamage, damageType, elementalType,
            IsPath1Maxed ? ChainAttackTags : ChainTags));
    }

    // jump after jump: each to the nearest insect not hit yet within the jump range of the last one hit, with a clear line
    // between them (only its part no higher than an obstacle, Tommy 2026-12-28), each 10% less of the first hit's damage, added up. each chain's
    // beam leaves the moment the last beam has shot out all the way (DandelionBeam.Landed), from that beam's tip, so one's
    // end touches the next one's start (Tommy, 2026-12-04). lastBeam: the beam that hit from, null if none did (a returned
    // projectile); tip: where that beam ended, or from's middle
    private IEnumerator ChainRoutine(Insect from, DandelionBeam lastBeam, Vector3 tip, float damage, DamageType type,
        ElementalType element, DamageTag[] tags)
    {
        int chains = Chains;
        if (chains <= 0) yield break;
        HashSet<Insect> hit = new HashSet<Insect> { from };
        Vector3 ground = from.transform.position;
        float height = from.GetAimPoint().y - ground.y;
        for (int n = 1; n <= chains; n++)
        {
            while (lastBeam != null && !lastBeam.Landed) yield return null;
            // the last one hit, where it is now if it's still there, for the search
            if (from != null)
            {
                ground = from.transform.position;
                height = from.GetAimPoint().y - ground.y;
            }
            Insect next = NextChainTarget(ground, height, hit);
            if (next == null) yield break;
            hit.Add(next);
            Vector3 nextAim = next.GetAimPoint();
            lastBeam = DandelionBeam.Play(tip, nextAim, GetMainRenderer(), DData?.beamSeedSprite);
            PlayBeamGlints(nextAim, DData?.targetGlints ?? 10, DData?.targetGlintSpread ?? 0.15f);
            // at his passive's level 5 chains deal full damage (Tommy, 2026-12-05)
            float share = IsPath2Maxed ? 1f : Mathf.Max(0f, 1f - ChainFalloff * n);
            from = next;
            ground = next.transform.position;
            tip = nextAim;
            height = nextAim.y - ground.y;
            // nothing the chain hit sets off (its on hit effects) can start more chains (Tommy, 2026-12-05)
            _dealingChainHit = true;
            try { next.Damage(damage * share, type, element, this, true, tags); }
            finally { _dealingChainHit = false; }
        }
    }

    private Insect NextChainTarget(Vector3 ground, float fromHeight, HashSet<Insect> hit)
    {
        Insect nearest = null;
        float nearestDistance = ChainJump;
        foreach (Insect i in Insect.allInsects)
        {
            if (i == null || !i.IsAlive || i.team == Team.Friendly || i.isBurrowed || hit.Contains(i)) continue;
            // as far as the leaf assassin's bounce counts it: along the ground and up to how high it flies
            float along = Vector2.Distance(ground, i.transform.position);
            float height = i.GetAimPoint().y - i.transform.position.y;
            float distance = Mathf.Sqrt(along * along + height * height);
            if (distance > nearestDistance) continue;
            if (!LineOfSight.SeesBetween(ground, fromHeight, i.transform.position, height, false)) continue;
            nearestDistance = distance;
            nearest = i;
        }
        return nearest;
    }

    // intercept

    // the first insect projectile in his attack range once it's ready, whoever it's aimed at, and only once it's at most 1
    // tile from its target (Tommy, 2026-12-04; IInterceptable.CanBeCaught). a stun or any other hard crowd control keeps
    // him from catching (proposal)
    private void TickIntercept()
    {
        float cooldown = InterceptCooldown;
        int max = MaxInterceptCharges;
        if (_interceptCharges < 0) _interceptCharges = max;
        if (_interceptCharges > max) _interceptCharges = max;
        // charges come back one at a time on the cooldown
        if (_interceptCharges < max)
        {
            _rechargeTimer += Time.deltaTime;
            if (_rechargeTimer >= cooldown)
            {
                _interceptCharges++;
                _rechargeTimer = 0f;
            }
        }
        else _rechargeTimer = 0f;
        // one projectile at a time: with a second charge he catches again once the first is sent back
        if (_interceptCharges <= 0 || Time.time < _holdUntil) return;
        if (IsStunned) return;
        float reachSq = attackRange * attackRange;
        float catchDistance = CatchDistance;
        for (int i = 0; i < Interceptable.live.Count; i++)
        {
            IInterceptable shot = Interceptable.live[i];
            if (shot == null || !shot.CanBeCaught || shot.DistanceToTarget > catchDistance) continue;
            Vector2 apart = shot.GroundPosition - transform.position;
            if (apart.sqrMagnitude > reachSq) continue;
            Catch(shot);
            return;
        }
    }

    // while he holds it (Tommy, 2026-12-04): he faces it, it is outlined in his laser's colour (and stays so on its way
    // back), drawn over everything, carried on its way and slowed to a stop, then thrown back (InterceptPull), his old
    // laser runs from his wand's point to it
    // (DandelionHoldBeam), and he doesn't attack until it flies back
    private void Catch(IInterceptable shot)
    {
        _interceptCharges--;
        Vector3 at = shot.DrawnPosition;
        InterceptMotion motion = InterceptMotion.From(DData);
        float hold = motion.hold;
        // the returned projectile is an Attack at his passive's level 5, its max level bonus, and so sets off his chains (Tommy,
        // 2026-12-05)
        shot.Catch(new ReturnedShot(this, InterceptBase + InterceptBonus, IsPath2Maxed, motion));
        _held = shot as MonoBehaviour;
        _heldShot = shot;
        _holdUntil = Time.time + hold;
        GameObject aim = HoldAim();
        if (aim != null) FaceAttackTarget(aim);
        // his pull back and flick (Tommy, 2026-12-05, gd_dandelion_intercept), at the speed that puts its forward snap
        // (frame 9) on the hold's end, when the projectile is thrown
        PlayBodyAnimation(BodyInterceptTrigger, InterceptClipLength, InterceptClipLength * Mathf.Max(0.05f, hold) / InterceptSnapTime);
        // the outline stays on for good, on its way back too (Tommy, 2026-12-04), and goes with the projectile
        InterceptHighlight.Apply(shot.Drawn, DData != null ? DData.interceptHighlightColor : LaserColor, float.PositiveInfinity);
        DandelionHoldBeam.Play(this, shot, hold, GetMainRenderer());
        PlayCatchGlints(at);
        StatusIndicator.Spawn(at + Vector3.up * 0.2f, "Intercepted", WindTint);
    }

    // what a projectile he held flies back at when the insect that shot it died while he aimed it (Tommy, 2026-12-04): the
    // target he would attack now, by his targeting choice in his range; null if there is none
    public Insect ReturnTarget()
    {
        GameObject picked = FindTarget();
        return picked != null ? picked.GetComponent<Insect>() : null;
    }

    // the intercept clip: 12 frames over 1.42 s, slow pull back, a hold with the wand behind him, the flick, the forward
    // snap on frame 9 at 1.03 s, then a recoil and a blink
    private const string BodyInterceptTrigger = "Intercept";
    private const float InterceptClipLength = 1.42f;
    private const float InterceptSnapTime = 1.03f;

    // the laser's cyan, for an outline with no data
    private static readonly Color LaserColor = new Color32(0x2F, 0xEF, 0xDF, 0xFF);
    private MonoBehaviour _held;
    private IInterceptable _heldShot;
    private float _holdUntil = float.MinValue;

    protected override bool AttackHeld => Time.time < _holdUntil;

    // while he holds a projectile he faces whoever it will be sent back at (Tommy, 2026-12-05: the sender or the
    // retaliation target, not the projectile), so his flick throws it their way
    private void UpdateHold()
    {
        if (ReferenceEquals(_held, null)) return;
        // frozen solid: he keeps what he holds, as it is, until he thaws (Tommy, 2026-12-10)
        if (_held != null && IsFrozenSolid) { _holdUntil += Time.deltaTime; return; }
        if (_held == null || Time.time >= _holdUntil)
        {
            // the hold is over and the projectile is sent back (it's still there): Counterspell starts
            if (_held != null) StartCounterspell();
            _held = null;
            _heldShot = null;
            return;
        }
        GameObject aim = HoldAim();
        if (aim != null) FaceAttackTarget(aim);
    }

    // the insect that shot it while it lives, else the one he would send it at now (his own target, as ReturnedShot.AimAt
    // picks when the throw comes)
    private GameObject HoldAim()
    {
        Insect sender = _heldShot != null ? _heldShot.Sender : null;
        if (sender != null && sender.IsAlive) return sender.gameObject;
        Insect other = ReturnTarget();
        return other != null ? other.gameObject : null;
    }

    // a puff of wind glints where he catches it (proposal), made in code like Begonia's range glitter; a projectile he
    // sent back puffs the same where it ends (Tommy, 2026-12-04: ReturnedShot.Burst)
    private ParticleSystem _glints;
    private bool _glintsTried;

    public void PlayCatchGlints(Vector3 at)
    {
        if (_glints == null)
        {
            if (_glintsTried) return;
            _glintsTried = true;
            DandelionData d = DData;
            if (d == null) return;
            _glints = MakeGlints("CatchGlints", d.pulseGlitterColorA, d.pulseGlitterColorB, d.pulseGlitterLifetime, d.pulseGlitterSize);
            if (_glints == null) return;
        }
        ParticleSystem.EmitParams burst = new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true };
        _glints.Emit(burst, Mathf.Max(1, DData?.catchGlints ?? 18));
    }

    // glints in his beam's colours (Tommy, 2026-12-04): on his wand's point as a beam leaves it and on each insect a beam
    // hits. each starts somewhere within the spread and drifts gently outwards (proposal)
    private ParticleSystem _beamGlints;
    private bool _beamGlintsTried;
    private static readonly Vector2 BeamGlintSpeed = new Vector2(0.15f, 0.5f);

    private void PlayBeamGlints(Vector3 at, int count, float spread)
    {
        if (count <= 0) return;
        if (_beamGlints == null)
        {
            if (_beamGlintsTried) return;
            _beamGlintsTried = true;
            DandelionData d = DData;
            if (d == null) return;
            _beamGlints = MakeGlints("BeamGlints", d.beamGlitterColorA, d.beamGlitterColorB, d.beamGlitterLifetime, d.beamGlitterSize);
            if (_beamGlints == null) return;
        }
        ParticleSystem.EmitParams glint = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Random.insideUnitCircle * spread;
            Vector2 outwards = offset.sqrMagnitude > 0.000001f ? offset.normalized : Vector2.up;
            glint.position = new Vector3(at.x + offset.x, at.y + offset.y, at.z);
            glint.velocity = outwards * Random.Range(BeamGlintSpeed.x, BeamGlintSpeed.y);
            _beamGlints.Emit(glint, 1);
        }
    }

    // a glint system made in code, emitting only when told to (Emit): the catch's and the beam's
    private ParticleSystem MakeGlints(string name, Color colorA, Color colorB, Vector2 lifetime, Vector2 size)
    {
        DandelionData d = DData;
        Material material = d != null ? d.pulseGlitterMaterial : null;
        if (material == null)
        {
            MulchRegistry registry = MulchIcon.Registry;
            if (registry != null) material = registry.glitterMaterial;
        }
        if (material == null) return null;

        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem glints = go.AddComponent<ParticleSystem>();
        glints.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // the system's own emission is off
        ParticleSystem.MainModule main = glints.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, Mathf.Max(lifetime.x, lifetime.y));
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1f);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, Mathf.Max(size.x, size.y));
        main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 128;
        ParticleSystem.EmissionModule emission = glints.emission;
        emission.enabled = false;

        // a catch throws them out of a small ring round it
        ParticleSystem.ShapeModule shape = glints.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.15f;
        shape.radiusThickness = 1f;
        shape.arc = 360f;

        // each glint appears quickly, then fades to nothing
        ParticleSystem.ColorOverLifetimeModule color = glints.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.45f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = "Non-Colliders_Air";
        glints.Play();
        return glints;
    }

    // cyclone

    // the player picks where it forms, shown as a circle its size (Tommy, 2026-12-04: a cast targeting skill), inside his
    // attack range: the circle's edge stops at his range's edge (Tommy), so its middle is at most his range less its
    // radius from him. his range shows while the player aims. it forms there while he channels, already sweeping insects
    // up, then goes to the nearest point of the path if it isn't on it and back along the path from there (DandelionCyclone)
    private bool _aimingCyclone;
    private float CycloneCastReach => Mathf.Max(0f, attackRange - CycloneRadius);

    public override void ActivateSkill()
    {
        if (!SkillReady || SkillTargetingManager.instance == null) return;
        SkillTargetingManager.instance.BeginTargeting(CycloneRadius, OnCycloneTargeted, transform.position, CycloneCastReach);
        _aimingCyclone = true;
        _aimPaths = DandelionCyclone.Paths();
        ShowExternalRangeCircle(true);
    }

    // auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt): a spot just ahead of the biggest group on the path: every insect
    // he could catch is tried as the middle where it will be once the cyclone has formed (its charge time, and a moment
    // more), within his cast reach, scoring the insects that will be inside it then. the cyclone then runs back along the
    // path through the rest of them. 3 insects or an elite (DandelionData.autoCastMinScore 3)
    public override AutoCastPlan PlanAutoCast()
    {
        float lead = CycloneChargeTime + 0.25f;
        float reach = Mathf.Max(0.01f, CycloneCastReach);
        if (!AutoCastAim.BestCircle(this, transform.position, reach, CycloneRadius, _ => lead, null, out Vector3 at, out float score))
            return default;
        return AutoCastPlan.At(at, score, () => OnCycloneTargeted(at));
    }

    private void UpdateCycloneAim()
    {
        if (!_aimingCyclone) return;
        SkillTargetingManager targeting = SkillTargetingManager.instance;
        if (targeting != null && targeting.IsTargetingFor(this))
        {
            ShowExternalRangeCircle(true);
            DrawCycloneWay(targeting.CurrentAim);
            return;
        }
        _aimingCyclone = false;
        HideCycloneWay();
        if (!IsSelected && !IsMouseOver) ShowExternalRangeCircle(false);
    }

    // while aiming, lines along the way the cyclone would go from the aimed spot (Tommy, 2026-12-04): to the nearest point
    // of the path, then back along it, as far as it gets in its time (or to the entrance). drawn like the other skills' aim
    // lines (SkillTargetingManager.LineSprite)
    private const float AimWayWidth = 0.08f;
    private static readonly Color AimWayColor = new Color(1f, 1f, 1f, 0.5f);
    private List<List<Vector3>> _aimPaths;
    private readonly List<SpriteRenderer> _aimWayLines = new List<SpriteRenderer>();

    private void DrawCycloneWay(Vector3 at)
    {
        List<Vector3> way = DandelionCyclone.Trim(DandelionCyclone.WayFrom(at, _aimPaths), CycloneSpeed * CycloneDuration);
        int used = 0;
        for (int i = 0; i + 1 < way.Count; i++)
        {
            Vector3 a = way[i], b = way[i + 1];
            float length = Vector2.Distance(a, b);
            if (length < 0.001f) continue;
            SpriteRenderer line = AimWayLine(used++);
            line.transform.SetPositionAndRotation(new Vector3(a.x, a.y, 0f),
                Quaternion.Euler(0f, 0f, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg));
            line.transform.localScale = new Vector3(length, AimWayWidth, 1f);
            line.gameObject.SetActive(true);
        }
        for (int i = used; i < _aimWayLines.Count; i++)
            if (_aimWayLines[i] != null) _aimWayLines[i].gameObject.SetActive(false);
    }

    private SpriteRenderer AimWayLine(int index)
    {
        while (_aimWayLines.Count <= index) _aimWayLines.Add(null);
        if (_aimWayLines[index] != null) return _aimWayLines[index];
        GameObject go = new GameObject("CycloneWayLine");
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = SkillTargetingManager.LineSprite;
        sr.color = AimWayColor;
        sr.sortingLayerName = "Indicators";
        _aimWayLines[index] = sr;
        return sr;
    }

    private void HideCycloneWay()
    {
        foreach (SpriteRenderer line in _aimWayLines)
            if (line != null) line.gameObject.SetActive(false);
        _aimPaths = null;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        foreach (SpriteRenderer line in _aimWayLines)
            if (line != null) Destroy(line.gameObject);
        _aimWayLines.Clear();
    }

    private void OnCycloneTargeted(Vector3 at)
    {
        if (!IsAlive || !SkillReady) return;
        skillCooldownTimer = skillCooldown;
        float charge = CycloneChargeTime;
        ApplyEffect(new ChannelingEffect(this, charge, 1, this));
        DandelionCyclone.Create(this, at, charge, CycloneDuration, CycloneSpeed, CycloneRadius,
            CycloneStrikeInterval, CycloneSlow, DData?.cyclonePullSpeed ?? 0.8f, CycloneSize, SkillTreeManager.HasUnlock(this, ElementalVortexUnlock));
    }

    // the lightning inside his cyclone landing on one of the insects caught in it (DandelionCyclone.Strike picks them). chain: 0 for the
    // one it struck, then counting up with each jump. they go by the rules of his chains (Tommy, 2027-01-01: "normally, only the first
    // target is dealt full damage, and would benefit from the on-hit effect"): each 10% weaker, added up, all of them full with his
    // Special maxed. at his skill's max level the strike is an Attack, so it has On-Hit effects, and with his attack maxed too its chains
    // are ("if the attack is also maxed, the chains on the lightning strikes from the tornado will also trigger on-hit effects"). what
    // isn't an Attack can't crit, as the cyclone couldn't. Claude's number: a chain never does less than a tenth, as it has no last jump
    private static readonly DamageTag[] StrikeTags = { DamageTag.SingleTarget, DamageTag.SkillDamage };
    private static readonly DamageTag[] StrikeAttackTags = { DamageTag.Attack, DamageTag.SingleTarget, DamageTag.SkillDamage };
    private const float LeastStrikeShare = 0.1f;

    public void StrikeInCyclone(Insect insect, int chain, ElementalType element)
    {
        bool attack = IsPath3Maxed && (chain == 0 || IsPath1Maxed);
        float share = chain == 0 || IsPath2Maxed ? 1f : Mathf.Max(LeastStrikeShare, 1f - ChainFalloff * chain);
        insect.Damage(CycloneStrikeDamage * share, damageType, element, this, attack, attack ? StrikeAttackTags : StrikeTags);
        // Elemental Vortex's element: the Wind touch a Wind hit would have given (Windshear with any primer there)
        if (element != ElementalType.Wind && insect != null && insect.IsAlive) insect.ApplyWindTouch(this);
    }

    // his attack's sound, once a strike (proposal)
    public void PlayStrikeSound(Vector3 at)
    {
        if (data != null) SfxPlayer.Play(data.attackSound, at);
    }

    // a jump of it, as his wand's beam looks
    public void ShowStrike(Vector3 from, Vector3 to)
    {
        DandelionBeam.Play(from, to, GetMainRenderer(), DData?.beamSeedSprite);
        PlayBeamGlints(to, DData?.targetGlints ?? 10, DData?.targetGlintSpread ?? 0.15f);
    }

    // upgrades

    public override void OnPath1Upgrade(int level)
    {
        baseAttackDamage = data.baseAttackDamage + level * (DData?.path1AttackDamagePerLevel ?? 4f);
        baseAttackRange = data.baseAttackRange + level * (DData?.path1AttackRangePerLevel ?? 0.1f);
        baseAttackSpeed = data.baseAttackSpeed + level * (DData?.path1AttackSpeedPerLevel ?? 0.03f);
    }

    public override void OnPath2Upgrade(int level)
    {
        baseMagicPower = data.baseMagicPower + level * (DData?.path2MagicPowerPerLevel ?? 10f);
    }

    public override void OnPath3Upgrade(int level)
    {
        baseSkillDuration = data.baseSkillDuration + level * (DData?.path3SkillDurationPerLevel ?? 2f);
    }

    // texts

    private string Num(string text) => $"<color=green><b>{text}</b></color>";
    private string Wind(string text) => $"<color={WindColor}><b>{text}</b></color>";

    public override string GetName() => TitleName(WindColor);

    // the names Tommy gave them (2026-12-04); Discoveries heads the skill with its name
    public override string GetPath1Name() => "Wand Bolt";
    public override string GetPath2Name() => "Intercept";
    public override string GetPath3Name() => "Cyclone";

    // Tommy's text (2026-12-04, the tooltip editor)
    public override string GetDescription() =>
        $"A skilled apprentice from the [INSERT SCHOOL NAME] Academy, the {GetName()}'s wand shoots beams that leap from insect to insect, catches projectiles and returns them to senders, and he summons a cyclone that carries insects back the way they came.";

    public override string GetAttackDescription() => AttackText(false);

    // Tommy's text (2026-12-04, the tooltip editor); held shift shows the damage as its share of Attack Damage.
    // the damage type label alone, no element: the number's color shows it (Tommy)
    private string AttackText(bool details) =>
        $"The {GetName()} casts a magical beam from his wand, dealing {(details ? Wind("[100% Attack Damage]") : Wind($"{attackDamage:F0}"))} {PlantData.DamageTypeLabel(damageType)} to the first target hit.";

    public override string GetPath1Description(bool details = false)
    {
        float adpl = DData?.path1AttackDamagePerLevel ?? 4f;
        float rangepl = DData?.path1AttackRangePerLevel ?? 0.1f;
        float aspl = DData?.path1AttackSpeedPerLevel ?? 0.03f;
        // the max bonus is Tommy's (2026-12-04, the tooltip editor); range and attack speed a level since 2026-12-04 (Tommy),
        // the chains a level moved to the passive
        return $"Attack:\n\n{AttackText(details)}\n\n{UpgradesBreak}" +
               $"Increase {Num("Base Attack Damage")} by {Num($"{adpl:0.##}")} per level. [{Num($"+{adpl * effectivePath1Level:0.##}")}]\n\n" +
               $"Increase {Num("Base Attack Range")} by {Num($"{rangepl:0.##}")} per level. [{Num($"+{rangepl * effectivePath1Level:0.##}")}]\n\n" +
               $"Increase {Num("Base Attack Speed")} by {Num($"{aspl:0.##}")} per level. [{Num($"+{aspl * effectivePath1Level:0.##}")}]\n\n" +
               $"{Level5Section(path1Level, "Chain hits apply <color=#FF80C0><b>On-Hit</b></color> effects.")}\n\n" +
               $"Level: [{Num($"{path1Level}/{pathLevelCap}")}] {Num($"(+{effectivePath1Level - path1Level})")}\n\n" +
               ShiftHint(details);
    }

    public override string GetPassiveDescription() => PassiveText(false);

    // Tommy's text (2026-12-04, the tooltip editor). the chain moved here from the attack (Tommy, 2026-12-04); it comes first
    // so the cooldown line stays under the intercept it belongs to (proposal). the returned damage is shown as its share of
    // the original, 200% plus the magic power part (Tommy, 2026-12-06; 100% before); held shift shows that formula. the cooldown is written like a skill's
    // (SkillCooldownLine), its number green as the path lowers it (Tommy)
    private string PassiveText(bool details)
    {
        string share = details
            ? $"<color=#FFB6C1><b>[{InterceptBase * 100f:0.##}% + {InterceptMpScaling * 100f:0.##}% per Magic Power]</b></color>"
            : $"<color=#FFB6C1><b>{(InterceptBase + InterceptBonus) * 100f:F0}%</b></color>";
        return $"The {GetName()}'s attack chains up to {Num($"{Chains}")} subsequent insects within a {Num($"{ChainJump / Tile.CellSize:0.##}")}-radius <color=#FF80C0><b>On-Hit</b></color>. Each chain deals {Num($"{ChainFalloff * 100f:F0}%")} reduced damage.\n\n" +
               $"The {GetName()} intercepts insects' projectiles before they hit their target, turning them into his own and returning them to the sender, dealing {share} of the original damage.\n\n" +
               $"Cooldown: {Num($"{InterceptCooldown:0.##}s")}";
    }

    public override string GetPath2Description(bool details = false)
    {
        int chainspl = DData?.path2ChainsPerLevel ?? 1;
        float cdpl = DData?.path2InterceptCooldownPerLevel ?? 0.5f;
        float mppl = DData?.path2MagicPowerPerLevel ?? 10f;
        // the chain and cooldown lines and the max bonus are Tommy's (2026-12-04, the tooltip editor; the chains a level moved
        // here from the attack the same day)
        return $"Special:\n\n{PassiveText(details)}\n\n{UpgradesBreak}" +
               $"Increase number of chains by {Num($"{chainspl}")} per level. [{Num($"+{chainspl * effectivePath2Level}")}]\n\n" +
               $"Reduce cooldown by {Num($"{cdpl:0.##}s")} per level. [{Num($"-{cdpl * effectivePath2Level:0.##}s")}]\n\n" +
               $"Increase <color=#FFB6C1><b>Magic Power</b></color> by {Num($"{mppl:0.##}")} per level. [{Num($"+{mppl * effectivePath2Level:0.##}")}]\n\n" +
               $"{Level5Section(path2Level, $"The returned projectile is considered an {Num("Attack.")}\n\nChains deal full damage.")}\n\n" +
               $"Level: [{Num($"{path2Level}/{pathLevelCap}")}] {Num($"(+{effectivePath2Level - path2Level})")}\n\n" +
               ShiftHint(details);
    }

    public override string GetSkillDesription() => SkillText(false);

    // Tommy's text (2027-01-01); held shift shows the damage as its flat part and its share of Magic Power. Heavy is a word with a
    // tooltip (the gloss in EncyclopediaData.json), its colour Claude's pick
    private const string HeavyColor = "#D2A679";

    private string SkillText(bool details)
    {
        string damage = details
            ? Wind($"{CycloneBaseDamage:0.##}") + $" <color=#FFB6C1><b>[+{CycloneMpPercent * 100f:0.##}% Magic Power]</b></color>"
            : Wind($"{CycloneStrikeDamage:F0}");
        return $"Conjures a tornado at the targeted location, pulling in insects caught in its path, and then moving backwards along the path for {Num($"{CycloneDuration:0.##}")} seconds.\n\n" +
               $"Insects caught within the tornado are struck with lightning bolts every {Num($"{CycloneStrikeInterval:0.##}")} seconds, dealing {damage} {PlantData.DamageTypeLabel(damageType)}.\n\n" +
               $"<color={HeavyColor}><b>Heavy</b></color> insects are instead Slowed by {Num($"{CycloneSlow * 100f:F0}%")}.";
    }

    public override string GetPath3Description(bool details = false)
    {
        float durpl = DData?.path3SkillDurationPerLevel ?? 2f;
        float dmgpl = DData?.path3CycloneDamagePerLevel ?? 3f;
        return $"Skill:\n\n{SkillText(details)}\n\n{UpgradesBreak}" +
               $"Increase cyclone lifetime by {Num($"{durpl:0.##}s")} per level. [{Num($"+{durpl * effectivePath3Level:0.##}s")}]\n\n" +
               $"Increase the damage by {Num($"{dmgpl:0.##}")} per level. [{Num($"+{dmgpl * effectivePath3Level:0.##}")}]\n\n" +
               $"{SkillCooldownLine()}\n\n" +
               $"{Level5Section(path3Level, $"Lightning strikes within the tornado are considered {Num("Attack")}, benefitting from <color=#FF80C0><b>On-Hit</b></color> effects.")}\n\n" +
               $"Level: [{Num($"{path3Level}/{pathLevelCap}")}] {Num($"(+{effectivePath3Level - path3Level})")}\n\n" +
               ShiftHint(details);
    }
}
