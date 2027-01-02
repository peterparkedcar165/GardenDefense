using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the thrown shield, sitting on the path after its throw lands. clone of AcornShield adapted for
// Acorn Knight: the throw's projectile already dealt its hit and stun before this spawns, so this
// is hp, lifetime, taunt and path blocking, same as the old bomb, plus the landing animation on
// its Visual (see PlayLanding). kept as its own class rather than editing AcornShield.cs, which is now unused by
// the live AcornKnight but left in place rather than deleted outright
public class AcornKnightShield : Minion
{
    private float radius;
    private Transform shadow;

    private readonly HashSet<Insect> tauntedInsects = new HashSet<Insect>();
    private float tauntTickTimer = 0f;

    // skill tree node unlock ids, kept identical to the old bomb's so existing skillPurchases
    // on the shared tree asset still resolve to a working node
    private const string GrassDotUnlock = "acorn_bomb_grass_dot";
    private const string MagicArmorUnlock = "acorn_bomb_magic_armor";
    private const float GrassDotTickInterval = 1f;
    private const float GrassDotArmorPercent = 0.25f;
    private const int MagicArmorBonus = 100;
    private bool _hasGrassDot;
    private float _grassDotTimer;
    private static readonly DamageTag[] grassDotTags = { DamageTag.SkillDamage, DamageTag.AoE };

    private Collider2D _clickCollider;
    private SpriteRenderer _visualSR;
    private SpriteRenderer[] _outlineRenderers;
    // looked up once for every shield, and this shield's own outline material, destroyed with it
    private static Shader _silhouetteShader;
    private Material _outlineMaterial;
    // reused copy of the insect list for the grass tick, refilled each tick instead of a new list
    private readonly List<Insect> _grassDotSnapshot = new List<Insect>();
    private bool _isHovered;

    private GameObject _lifetimeBarInstance;
    private Transform _lifetimeBarFill;
    private float _lifetimeElapsed;

    // it came down on water, and was gone at once
    public bool Sank { get; private set; }
    // the spot it rests on: the lowest pixel of it as it lies there, in the last picture of Fall, this far under the middle of that picture
    private const float LiesUnder = 29f / 64f;
    private float _drawnUp;
    public Vector2 RestsOn => (Vector2)transform.position + new Vector2(0f, _drawnUp - LiesUnder * radius);

    private bool _goneNotified;
    // fired once, whether the shield expires or is destroyed, so the Knight can start its skill
    // cooldown and begin the re-equip delay
    public event System.Action OnShieldGone;

    public override string GetName() => "<b><color=green>Buckler</color></b>";
    public override string GetDescription()
    {
        float remaining = Mathf.Max(0f, lifetime - _lifetimeElapsed);
        return $"Blocks path while it lasts\nTime remaining: {Mathf.CeilToInt(remaining)}s";
    }

    // the landing on the Visual's Animator: Impact (the shield flashing where it struck an insect)
    // then Fall (the drawn drop to the ground, resting on its last frame). with no insect struck it
    // goes straight to Fall. the art is drawn for a throw to the left, so a throw to the right
    // mirrors it. purely visual, the shield blocks and taunts from the moment it spawns
    private const string FallState = "Fall";
    // the Impact clip's length, which the bounce arc below is timed to, so Fall's drawn drop
    // starts the moment the arc comes back down
    [SerializeField] private int impactClipFrames = 6;
    [SerializeField] private float landingClipFrameRate = 12f;
    // the frame of Fall where the shield meets the ground, its dust puffing out (frames counted from 0)
    [SerializeField] private int touchdownFrame = 4;

    // struckAt is where the shield hit the insect. it already sits where it comes to rest (in front
    // of the insect, see AcornKnight.LandingInFront), so its Visual starts back at struckAt and
    // hops here in an arc bounceHeight high under gravity. onTouchdown, when given, is called with
    // where it rests on the frame it meets the ground (Crashing Buckler, AcornKnight.Impact). fromHeight:
    // how high over struckAt it is, up where a throw at a flyer ended, so it comes down from there
    public void PlayLanding(bool struckInsect, bool thrownRight, Vector3 struckAt, float bounceHeight, System.Action<Vector3> onTouchdown = null, float fromHeight = 0f)
    {
        if (onTouchdown != null) StartCoroutine(TouchdownRoutine(struckInsect, onTouchdown));
        Transform v = visual != null ? visual : transform.Find("Visual");
        if (v == null) return;
        SpriteRenderer sr = v.GetComponent<SpriteRenderer>();
        if (sr != null) sr.flipX = thrownRight;
        Animator anim = v.GetComponent<Animator>();
        if (anim != null && !struckInsect) anim.Play(FallState, 0, 0f);
        if (struckInsect) StartCoroutine(BounceRoutine(v, struckAt, bounceHeight, fromHeight));
        else if (fromHeight > 0f) StartCoroutine(DropRoutine(v, fromHeight));
    }

    // straight line across the ground from where it struck to where it rests, while the height
    // follows a gravity arc: launched up just fast enough to peak bounceHeight over where it struck
    // (fromHeight up for a flyer, else flight height) and be down at flight height after exactly the
    // Impact clip. the Shadow follows along the ground only
    private IEnumerator BounceRoutine(Transform v, Vector3 struckAt, float bounceHeight, float fromHeight)
    {
        Vector3 visualRest = v.localPosition;
        Vector3 shadowRest = shadow != null ? shadow.localPosition : Vector3.zero;
        Vector3 startOffset = struckAt - transform.position;
        startOffset.z = 0f;

        float duration = Mathf.Max(1, impactClipFrames) / Mathf.Max(0.01f, landingClipFrameRate);
        float rise = Mathf.Max(0f, bounceHeight);
        // the time up to the peak and the time down from it make up the clip
        float gravity = Mathf.Pow((Mathf.Sqrt(2f * rise) + Mathf.Sqrt(2f * (rise + fromHeight))) / duration, 2f);
        float launchSpeed = Mathf.Sqrt(2f * gravity * rise);

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            Vector3 ground = Vector3.Lerp(startOffset, Vector3.zero, t / duration);
            float height = fromHeight + launchSpeed * t - 0.5f * gravity * t * t;
            v.localPosition = visualRest + ground + Vector3.up * height;
            if (shadow != null) shadow.localPosition = shadowRest + ground;
            yield return null;
        }

        v.localPosition = visualRest;
        if (shadow != null) shadow.localPosition = shadowRest;
    }

    // a throw at a flyer that struck nothing ends up in the air: it drops from there and meets the ground on Fall's touchdown
    // frame
    private IEnumerator DropRoutine(Transform v, float fromHeight)
    {
        Vector3 rest = v.localPosition;
        float duration = Mathf.Max(1, touchdownFrame) / Mathf.Max(0.01f, landingClipFrameRate);
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float share = t / duration;
            v.localPosition = rest + Vector3.up * (fromHeight * (1f - share * share));
            yield return null;
        }
        v.localPosition = rest;
    }

    // after the Impact clip when it struck an insect (Fall follows it), then Fall's frames up to the
    // touchdown one
    private IEnumerator TouchdownRoutine(bool struckInsect, System.Action<Vector3> onTouchdown)
    {
        float frame = 1f / Mathf.Max(0.01f, landingClipFrameRate);
        float impact = struckInsect ? Mathf.Max(1, impactClipFrames) * frame : 0f;
        yield return new WaitForSeconds(impact + Mathf.Max(0, touchdownFrame) * frame);
        onTouchdown(transform.position);
    }

    // called by AcornKnight immediately after Instantiate, once the throw has landed
    public void Initialize(float radius, float maxHp, float lifespan, Plant source)
    {
        this.radius = radius;
        owner = source;
        lifetime = lifespan;
        baseMaxHealth = maxHp;
        // max level (Path3): inherits the Knight's own BASE Armor (ignores Guard Stance's
        // temporary bonus and any other adders/multipliers active at throw time). below max:
        // unchanged, a snapshot of the Knight's current (fully computed) Armor
        bool inheritsBaseArmor = source is AcornKnight maxedKnight && maxedKnight.IsPath3Maxed;
        // his base Armor with Plant Growth's in it (the nodes raise base stats, Tommy 2026-12-24)
        baseArmor = source != null ? (int)(inheritsBaseArmor ? Mathf.RoundToInt(source.GrownArmor) : source.armor) : 0;
        baseMovementSpeed = 0f;
        baseFireResistance = -0.5f;
        isFlying = false;

        _hasGrassDot = SkillTreeManager.HasUnlock(source, GrassDotUnlock);
        if (SkillTreeManager.HasUnlock(source, MagicArmorUnlock))
            baseMagicArmor = MagicArmorBonus;

        visual = transform.Find("Visual");
        if (visual != null)
        {
            visual.localScale = new Vector3(radius, radius, 1f);
            _drawnUp = visual.localPosition.y;
        }

        shadow = transform.Find("Shadow");
        if (shadow != null)
            shadow.localScale = new Vector3(0.8f * radius, 0.4f * radius, 1f);

        SetRangeCircle(radius);

        _clickCollider = GetComponent<Collider2D>();
        if (_clickCollider == null)
        {
            var col = gameObject.AddComponent<CircleCollider2D>();
            col.radius = radius * 0.45f;
            col.isTrigger = true;
            _clickCollider = col;
        }

        UpdateStats();
        health = maxHealth;

        if (IsOnWaterTile())
        {
            Sank = true;
            Kill();
            return;
        }
    }

    protected override void Start()
    {
        base.Start();
        OnHeal += HandleHeal;

        if (healthBarInstance != null)
        {
            healthBarInstance.transform.SetParent(transform);
            healthBarInstance.transform.localPosition = new Vector3(-0.475f, 0.4f, 0f);
        }

        // with the bar widget the lifetime is a thin bar under its health (see Update)
        if (HealthWidget == null) SpawnLifetimeBar();

        _visualSR = GetComponentInChildren<SpriteRenderer>();
        if (_visualSR != null)
        {
            if (_silhouetteShader == null) _silhouetteShader = Shader.Find("Custom/SpriteSilhouette");
            Material mat = _silhouetteShader != null ? new Material(_silhouetteShader) : null;
            _outlineMaterial = mat;
            float localOffset = radius > 0f ? 0.05f / radius : 0.05f;
            const int count = 8;
            _outlineRenderers = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * (360f / count) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * localOffset;
                GameObject obj = new GameObject("Outline");
                obj.transform.SetParent(_visualSR.transform);
                obj.transform.localPosition = offset;
                obj.transform.localScale = Vector3.one;
                obj.transform.localRotation = Quaternion.identity;
                obj.layer = gameObject.layer;
                SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
                sr.sprite = _visualSR.sprite;
                sr.sortingLayerID = _visualSR.sortingLayerID;
                sr.sortingOrder = _visualSR.sortingOrder - 1;
                sr.color = Color.white;
                if (mat != null) sr.material = mat;
                sr.enabled = false;
                _outlineRenderers[i] = sr;
            }
        }
    }

    // the bar sits over the shield's root at its old height: its Visual bounces and its Fall clip
    // draws the drop inside the sprite, so the sprite's top would put the bar too high
    protected override Transform HealthWidgetAnchor => transform;
    protected override bool HealthWidgetFollowsSprite => false;
    protected override float HealthWidgetHeight => 0.4f;

    private void SpawnLifetimeBar()
    {
        GameObject prefab = Resources.Load<GameObject>("HealthBar");
        if (prefab == null) return;

        _lifetimeBarInstance = Instantiate(prefab, transform);
        _lifetimeBarInstance.transform.localPosition = new Vector3(-0.475f, 0.316f, 0f);

        Vector3 scale = _lifetimeBarInstance.transform.localScale;
        scale.x *= 0.75f;
        scale.y *= 0.35f;
        _lifetimeBarInstance.transform.localScale = scale;

        _lifetimeBarFill = _lifetimeBarInstance.transform.Find("Fill");
        if (_lifetimeBarFill != null)
        {
            SpriteRenderer sr = _lifetimeBarFill.GetComponent<SpriteRenderer>();
            if (sr != null) sr.color = Color.grey;
        }

        Transform shieldChild = _lifetimeBarInstance.transform.Find("ShieldFill");
        if (shieldChild != null) Destroy(shieldChild.gameObject);

        _lifetimeBarInstance.SetActive(false);
    }

    protected override void OnHover()     { base.OnHover();     _isHovered = true; }
    protected override void OnHoverExit()
    {
        base.OnHoverExit();
        _isHovered = false;
        if (PlantUpgradeUI.instance?.GetSelectedInsect() == this)
            ShowHealthBar();
    }

    void OnMouseDown()
    {
        if (SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsTargeting) return;
        PlantUpgradeUI.instance?.ShowPanel(this);
    }

    private void HandleHeal(EntityEventData data)
    {
        if (data.target != this) return;
        AcornKnight knight = owner as AcornKnight;
        if (knight == null || !knight.IsPath3Maxed) return;
        lifetime += data.amount * 0.02f;
    }

    private void OnDestroy()
    {
        OnHeal -= HandleHeal;
        if (_outlineMaterial != null) Destroy(_outlineMaterial);
    }

    public override void Attack() { }

    protected override void Update()
    {
        if (isDying) return;

        base.Update();
        _lifetimeElapsed += Time.deltaTime;
        UpdateTaunt();
        if (_hasGrassDot) UpdateGrassDot();

        if (rangeCircle != null)
            rangeCircle.position = transform.position;

        if (_outlineRenderers != null)
        {
            bool show = _isHovered || (PlantUpgradeUI.instance?.GetSelectedInsect() == this);
            if (_visualSR != null)
                foreach (var r in _outlineRenderers)
                    if (r != null) { r.sprite = _visualSR.sprite; r.enabled = show; }
        }

        if (HealthWidget != null)
        {
            bool selected = PlantUpgradeUI.instance?.GetSelectedInsect() == this;
            if ((_isHovered || selected) && lifetime > 0f)
                HealthWidget.SetExtraBar("lifetime", Mathf.Clamp01(1f - _lifetimeElapsed / lifetime), Color.grey);
            else
                HealthWidget.RemoveExtraBar("lifetime");
        }
        else if (_lifetimeBarInstance != null)
        {
            bool selected = PlantUpgradeUI.instance?.GetSelectedInsect() == this;
            _lifetimeBarInstance.SetActive(_isHovered || selected);
            if (_lifetimeBarFill != null && lifetime > 0f)
            {
                float remaining = Mathf.Clamp01(1f - (_lifetimeElapsed / lifetime));
                Vector3 s = _lifetimeBarFill.localScale;
                s.x = remaining;
                _lifetimeBarFill.localScale = s;
            }
        }
    }

    private bool IsOnWaterTile() => IsWaterAt(transform.position);

    // also used by AcornKnight, so a bounce never lands the shield on water
    public static bool IsWaterAt(Vector3 position)
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(position, 0.1f);
        foreach (Collider2D c in hits)
        {
            Tile tile = c.GetComponent<Tile>();
            if (tile != null && tile.tileType == TileType.Water) return true;
        }
        return false;
    }

    private void UpdateGrassDot()
    {
        _grassDotTimer -= Time.deltaTime;
        if (_grassDotTimer > 0f) return;
        _grassDotTimer = GrassDotTickInterval;

        float tickDamage = armor * GrassDotArmorPercent;
        _grassDotSnapshot.Clear();
        _grassDotSnapshot.AddRange(Insect.allInsects);
        foreach (Insect insect in _grassDotSnapshot)
        {
            if (insect == null || !insect.IsAlive) continue;
            if (Vector3.Distance(transform.position, insect.transform.position) <= radius)
                insect.Damage(tickDamage, DamageType.Physical, ElementalType.Grass, owner, false, grassDotTags);
        }
    }

    // every quarter second, every ground insect within its radius is taunted onto it for half a second. it takes an insect
    // off the plant it is after (Tommy, 2026-12-24: an insect targeting a plant when the buckler comes down nearby turns
    // on the buckler): a plant's own taunt gives way to this stronger one, and the hold a plant that keeps its attackers
    // puts on them (Retained, PlantData.retainsAggro: the knight himself, saguaro) is dropped once this taunt is
    // on. an insect another buckler taunts, or a friendly is fighting (EngagedEffect), stays theirs. one that has no clear
    // line to this buckler is taunted all the same and comes once it has one (Insect.Taunter)
    private void UpdateTaunt()
    {
        tauntedInsects.RemoveWhere(i => i == null || i.gameObject == null);
        tauntTickTimer -= Time.deltaTime;
        if (tauntTickTimer > 0f) return;
        tauntTickTimer = 0.25f;

        foreach (Insect insect in Insect.allInsects)
        {
            if (insect == null || !insect.IsAlive) continue;
            if (insect.isFlying) continue;
            if (Vector3.Distance(transform.position, insect.transform.position) > radius) continue;
            if (HeldByOther(insect)) continue;
            TauntEffect taunt = new TauntEffect(insect, 0.5f, 1, owner, this) { tauntStrength = 3 };
            insect.ApplyEffect(taunt);
            // refused (a buckler still up in its landing bounce counts as high ground to a grounded insect): its plant keeps it
            if (!insect.activeEffects.Contains(taunt)) continue;
            insect.RemoveEffect<IronbarkAggroEffect>();
            tauntedInsects.Add(insect);
        }
    }

    // taunted by something that isn't a plant and isn't this buckler: another buckler, or a friendly fighting it. the Leaf Assassin
    // fights as a friendly does, so the one he holds stays his too (Claude's reading)
    private bool HeldByOther(Insect insect)
    {
        foreach (StatusEffect effect in insect.activeEffects)
        {
            if (effect is not TauntEffect held || ReferenceEquals(held.taunter, this)) continue;
            if ((held.taunter is not Plant || held is EngagedEffect) && insect.Follows(held)) return true;
        }
        return false;
    }

    public override void Kill()
    {
        ClearTaunts();
        NotifyGone();
        base.Kill();
    }

    public override void Kill(Entity killSource)
    {
        ClearTaunts();
        NotifyGone();
        base.Kill(killSource);
    }

    private void NotifyGone()
    {
        if (_goneNotified) return;
        _goneNotified = true;
        OnShieldGone?.Invoke();
    }

    private void ClearTaunts()
    {
        foreach (Insect insect in tauntedInsects)
        {
            if (insect != null && insect.GetEffect<TauntEffect>()?.taunter == (IAttackable)this)
                insect.RemoveEffect<TauntEffect>();
        }
        tauntedInsects.Clear();
    }
}
