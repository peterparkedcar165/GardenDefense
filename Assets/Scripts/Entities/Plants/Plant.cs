using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;

// the base stats the Encyclopedia and loadout screens show for a plant (see GetBaseStats)
public struct PlantBaseStats
{
    public float attackDamage, attackSpeed, attackRange, skillCooldown, passiveCooldown;
    public int piercing;
}

// MostDamage, LowestHealth, HighestHealth and Reaction (Tommy, 2026-11-28) come last, so the ones saved before keep
// their numbers; every plant picks them through Plant.FindBySharedTargeting
public enum TARGETING { Nearest, First, Last, Strongest, Fastest, Slowest, MostDamage, LowestHealth, HighestHealth, Reaction }

// a plant's job in the garden, replaces the old families. no mechanics read it yet
public enum PlantRole { Tank, DPS, Support }

// a plant's bond (Carrot's Soil Bond, Snowdrop's Snow Bond), captured on death and restored on revival. the partner is
// kept by its tile, so the bond keeps working even if that plant itself dies and gets revived later, since it's resolved
// live from the tile rather than pinned to the old (destroyed) instance. it was the per plant auto cast state until auto
// cast became one button for every plant (Tommy, 2026-12-24); the bonds are all that is left of it, and the Calendula's
// lock since 2026-12-26
[System.Serializable]
public struct BondState
{
    public Tile partnerTile;
    // the plant itself and the prefab it was placed from, for a lock that stays with its plant (the Calendula's). only
    // held while playing, never written into a scene's tiles
    [System.NonSerialized] public Plant partner;
    [System.NonSerialized] public GameObject partnerPrefab;
    // the partner is the Leaf Assassin on that tile, not the plant he shares it with (Snowdrop's bond)
    public bool partnerSharesTile;
}

[System.Serializable]
public class DeadPlantRecord
{
    public GameObject prefab;
    public Sprite previewSprite;
    public Vector3 spriteLocalPosition;
    public int sortingLayerID;
    public int sortingOrder;
    public int path1Level, path2Level, path3Level;
    public bool path3Unlocked;
    public int totalSunSpent;
    public int exp;
    public float skillCooldownRemaining;
    public float deathTime;
    public BondState bondState;
    public int orbitRadius;
    public Dictionary<string, float> mulchCarry;
    // the mulches it had equipped, stopped. a rhodiola skill revive brings them back
    // (MulchManager.RestoreMulches); any other revive leaves them lost
    public List<MulchEffect> mulches;
    // its Stats window numbers, which a revived plant carries on with (Tommy, 2026-12-01)
    public PlantStats stats;
}

public abstract class Plant : Entity, IAttackable
{
    public static List<Plant> allPlants = new List<Plant>();
    private static readonly List<GameObject> _ghosts = new List<GameObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        allPlants = new List<Plant>();
        SceneManager.sceneLoaded += (scene, mode) =>
        {
            // a scene added over the level (Plant Growth over its end screen) leaves them
            if (mode == LoadSceneMode.Additive) return;
            allPlants.Clear();
            HideDeadPlantGhosts();
        };
    }

    public PlantData data;
    public Tile occupiedTile;
    public GameObject selfPrefab;

    // ---------- its place on a tile ----------
    // true for the Leaf Assassin alone (Tommy, 2026-12-29): he takes his own place on a tile (Tile.sharer), so he can stand on
    // one another plant has, or another can be placed on his. every other plant takes the tile itself (Tile.isOccupied)
    public virtual bool SharesTile => false;

    // whether an insect may go for it at all: the Leaf Assassin only while he is out on the path, and only what has noticed him
    // (Insect.CanReachPlant asks, before the ground between the two)
    public virtual bool CanBeTargetedBy(Insect insect) => true;

    // gone for a moment and back at once, the Leaf Assassin in a Lethal Strike: the insects after it wait where they are and don't
    // attack until then (Insect.WaitsFor)
    public virtual bool Away => false;

    // the chance that an insect it attacked doesn't notice it (a proposal of GD - Leaf Assassin Prompt, 2026-12-29). only the Leaf
    // Assassin has a use for it. not Visibility, which is how far off an insect sees a plant
    [System.NonSerialized] public float baseStealth, stealthAdder, stealth;

    // the ground it stands on: its tile, or for the Leaf Assassin and the Iris the ground under them while they are away from it, null
    // in the air
    public virtual Tile StandsOn => occupiedTile;

    // the tile a click on it is a click on too, null for none: the Iris on her way stands on nobody's
    protected virtual Tile ClickTile => occupiedTile;

    public virtual void TakeTile(Tile tile)
    {
        occupiedTile = tile;
        if (SharesTile) { tile.sharer = this; return; }
        tile.isOccupied = true;
        Collider2D tileCol = tile.GetComponent<Collider2D>();
        if (tileCol != null) tileCol.enabled = false;
    }

    // ---------- pushed a little aside ----------
    // the Iris steps in between the plant she guards and the enemy and pushes the plant slightly aside (Tommy, 2026-12-30). only what
    // is drawn of it moves: its body and shadow, what it holds, its bars (PlantWidget.shift), what follows its body (BodyLift) and
    // where its shots leave from (BodySpot). its own place never moves, so its tile, its range and the point insects walk to stay on
    // the middle of its tile
    public Vector2 Aside { get; private set; }
    private Vector2 _asideGoal, _asideSpeed;
    // about how long it slides (IrisData.guardSlideSeconds)
    private float _asideSeconds = 0.2f;
    private readonly List<Transform> _asideParts = new List<Transform>();

    // where its body stands, for what starts at it
    public Vector3 BodySpot => transform.position + (Vector3)Aside;
    // the same shift as its parts have it in their own numbers
    protected Vector3 AsideInside => transform.InverseTransformVector(Aside);
    // a plant drawn on its own place, with nothing in between (the Waterlily), can't be pushed without moving it
    public bool CanBePushed => MainRenderer != null && MainRenderer.transform != transform;

    public void PushAside(Vector2 to, float seconds)
    {
        if (!CanBePushed) return;
        _asideGoal = to;
        _asideSeconds = seconds;
        if (_asideParts.Count == 0 && to != Vector2.zero) FindAsideParts();
    }

    // every part of it that is drawn, but not its range circles and what else lies round it on its own (SortOnItsOwn)
    private void FindAsideParts()
    {
        foreach (Transform part in transform)
        {
            if (part == circleRadius || part == darkCircleRadius || part.GetComponentInChildren<SpriteRenderer>(true) == null) continue;
            if (part.TryGetComponent(out UnityEngine.Rendering.SortingGroup own) && own.sortAtRoot) continue;
            _asideParts.Add(part);
        }
    }

    private void TickAside()
    {
        float dt = Time.deltaTime;
        if (Aside == _asideGoal || dt <= 0f) return;
        // SmoothDamp is nearly there after about three times the time it is given
        Vector2 next = Vector2.SmoothDamp(Aside, _asideGoal, ref _asideSpeed, _asideSeconds / 3f, Mathf.Infinity, dt);
        if ((next - _asideGoal).sqrMagnitude < 0.000004f) { next = _asideGoal; _asideSpeed = Vector2.zero; }
        // moved by the difference, so what else moves a part (a float, a pot, a hit's shake) goes on
        Vector3 by = next - Aside;
        foreach (Transform part in _asideParts)
            if (part != null) part.position += by;
        Aside = next;
        if (_widget != null) _widget.shift = next;
        if (Aside == Vector2.zero && _asideGoal == Vector2.zero) _asideParts.Clear();
    }

    // what follows its body follows it aside too
    public override Vector3 BodyLift => Aside;

    // gives its place back, leaving whoever else stands on the tile alone
    protected virtual void LeaveTile()
    {
        if (occupiedTile == null) return;
        if (SharesTile) { if (occupiedTile.sharer == this) occupiedTile.sharer = null; return; }
        occupiedTile.isOccupied = false;
        Collider2D tileCol = occupiedTile.GetComponent<Collider2D>();
        if (tileCol != null) tileCol.enabled = true;
    }

    // tracks whether the +0.5 attack range (and Cattail/LeafAssassin +15% crit) highground bonus
    // is currently applied, so ApplyHighgroundBonus can add/remove it exactly once instead of
    // stacking - set on initial placement (Tile.OnMouseDown) and recalculated on every
    // TriggerTransplant, since relocating can move a plant on or off highground
    public bool hasHighgroundBonus;

    // highground range bonus, added into the same percent pool as fertilizer and skill tree range
    public const float HighgroundRangeBonus = 0.5f;

    public void ApplyHighgroundBonus(bool shouldHaveBonus)
    {
        if (shouldHaveBonus == hasHighgroundBonus) return;
        float sign = shouldHaveBonus ? 1f : -1f;
        attackRangeMultiplier += HighgroundRangeBonus * sign;
        if (this is Cattail || this is LeafAssassin)
            criticalChanceAdder += 0.15f * sign;
        hasHighgroundBonus = shouldHaveBonus;
        OnHighgroundBonusChanged();
    }

    // a plant standing where only the very top of pines covers its tile (Tile.underTreeTop, Tommy 2026-11-28) is drawn
    // behind the trees: all its renderers sort as one group on the Colliders layer, over the boulders and bushes (0) and
    // campfires (1) and under the Trees map (3, GridTilemaps.DrawTreesOnTop; Tommy, 2026-12-03: it was under them all, so a
    // boulder above drew over its head), its parts kept in their own order. its range circles and glitter sort on their own and stay
    // over the trees (SortOnItsOwn), and its widget is a canvas, not a renderer, so it stays over them too. a plant moved
    // off such a tile sorts as before. called wherever a plant gets its tile (placing, reviving, transplanting)
    public const string UnderTreesLayer = "Colliders";
    public const int UnderTreesOrder = 2;
    private UnityEngine.Rendering.SortingGroup _underTrees;

    public void SortUnderTrees()
    {
        Tile ground = StandsOn;
        bool under = ground != null && ground.underTreeTop;
        if (_underTrees == null)
        {
            // a plant with a sorting group of its own keeps it
            if (!under || GetComponent<UnityEngine.Rendering.SortingGroup>() != null) return;
            _underTrees = gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            _underTrees.sortingLayerName = UnderTreesLayer;
            _underTrees.sortingOrder = UnderTreesOrder;
        }
        _underTrees.enabled = under;
    }

    // a plant standing in a Flower Pot or Water Pot is drawn PlantData.potLift higher, so its feet land in the new pot's soil
    // (Tommy, 2026-11-30, GD - Pots and Water Prompt; only the plants whose art reaches lower than the rest have one). only its
    // look moves (its main renderer's transform, never the root, so its range and targeting stay where they were), back down
    // off a pot. called wherever a plant gets its tile (placing, reviving, transplanting), next to SortUnderTrees
    private float appliedPotLift;

    public void SitInPot()
    {
        bool potted = occupiedTile != null && (occupiedTile.tileType == TileType.Potted || occupiedTile.tileType == TileType.WaterPotted);
        float lift = potted && data != null ? data.potLift : 0f;
        if (Mathf.Approximately(lift, appliedPotLift)) return;
        SpriteRenderer main = MainRenderer;
        if (main == null || main.transform == transform) return;
        main.transform.localPosition += Vector3.up * (lift - appliedPotLift);
        appliedPotLift = lift;
    }

    // on a water tile a plant's round ground shadow is only half as strong, since the water shows its reflection in the same place
    // (Tommy, 2026-12-28: "half as strong"; WaterReflectionStyle.plantShadow). anywhere else it is as its prefab has it, in a Water
    // Pot too: nothing is mirrored in a pot (Claude's pick). only how see through it is changes, never its size, which the Poison
    // Shroom's float sets and his reflection reads. called wherever a plant gets its tile, next to SitInPot
    private SpriteRenderer groundShadow;
    private float groundShadowAlpha;

    public void SetGroundShadow()
    {
        if (groundShadow == null)
        {
            Transform found = transform.Find("Shadow");
            groundShadow = found != null ? found.GetComponent<SpriteRenderer>() : null;
            if (groundShadow == null) return;
            groundShadowAlpha = groundShadow.color.a;
        }
        Tile ground = StandsOn;
        bool onWater = ground != null && ground.tileType == TileType.Water;
        Color shade = groundShadow.color;
        shade.a = groundShadowAlpha * (onWater ? WaterReflectionStyle.Instance.plantShadow : 1f);
        groundShadow.color = shade;
    }

    // anything else standing under tree tops (a flower or water pot), drawn behind the trees the same way. order: its
    // place among the things behind the trees (a pot goes under its plant)
    public static void SortBehindTrees(GameObject thing, int order = UnderTreesOrder)
    {
        if (thing == null || thing.GetComponent<UnityEngine.Rendering.SortingGroup>() != null) return;
        UnityEngine.Rendering.SortingGroup group = thing.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortingLayerName = UnderTreesLayer;
        group.sortingOrder = order;
    }

    // a range visual (the range circles, Begonia's glitter) sorts on its own at its renderer's layer and order, out of
    // its plant's group, so it stays over the tree tops while the plant is drawn behind them (Tommy, 2026-11-28: the
    // range indicator above the treetops). on a plant in the open it sorts just as before
    public static void SortOnItsOwn(Transform visual)
    {
        if (visual == null || visual.GetComponent<UnityEngine.Rendering.SortingGroup>() != null) return;
        Renderer renderer = visual.GetComponentInChildren<Renderer>(true);
        UnityEngine.Rendering.SortingGroup group = visual.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortAtRoot = true;
        if (renderer == null) return;
        group.sortingLayerID = renderer.sortingLayerID;
        group.sortingOrder = renderer.sortingOrder;
    }

    // hook for a plant whose own "grant a buff to everyone currently in range" scan is only
    // ever re-run on specific events (placement, a path upgrade, another plant appearing - see
    // Calendula/Begonia's own ApplyAuraToAllInRange) rather than every frame. without this, such
    // a plant's attackRange/lightEmissionRange NUMBER still correctly includes the highground
    // bonus (that's computed fresh every UpdateStats tick regardless), but anyone only newly in
    // range BECAUSE of that bonus never actually gets the buff until some unrelated plant
    // happens to be placed somewhere else on the field and triggers a rescan. default: no-op
    protected virtual void OnHighgroundBonusChanged() {}

    // how many "tickets" this plant holds in an insect's weighted-random target roll (see
    // Insect.FindTauntWeightedPlantInRange). baseTauntValue is author-set per plant in its
    // PlantData asset (default 3 there) - tauntValueAdder is the only
    // way to shift it at runtime from there (no multiplier, by design). floored at 0: a plant
    // at 0 tickets can never be rolled, i.e. unselectable
    public float baseTauntValue;
    public float tauntValueAdder;
    public float tauntValue;

    // generic hook: when set, FindNearest/FindFirst/FindLast/FindStrongest return this insect
    // first (if still alive, hostile, and within whatever this plant's own IsWithinAttackRange
    // allows) before falling back to their normal selection logic. null for every plant by
    // default - currently only driven by Snowdrop, which points his bonded partner's own
    // instance at the current Snow Mark carrier
    public Insect forcedPriorityTarget;

    public virtual bool ShowRangeCircle => true;
    // the range circle's alpha, placed and in the placing preview; below 0 keeps the circle's own (0.2)
    public virtual float RangeCircleAlpha => -1f;
    // the circle's own alpha before RangeCircleAlpha, for the target indicator copied from it
    private float _circleOwnAlpha = -1f;

    // the radius a range circle shows: the range, but no further than the map's farthest corner from where it stands, so a
    // range wider than the map (the Leaf Assassin's 99, Tommy 2026-12-07: shown so the player sees what blocks his line of
    // sight) covers the map with its red parts at a size that reads. ranges up to WideRange never ask the map
    public const float WideRange = 8f;
    public static float RangeCircleRadius(Vector2 at, float range) =>
        range <= WideRange ? range : Mathf.Min(range, LightMask.FarthestCornerFrom(at));
    protected virtual float ShownRange => RangeCircleRadius(transform.position, attackRange);
    // the circle itself, for a plant that keeps it round its tile while it is away (the Leaf Assassin)
    protected Transform RangeCircle => circleRadius;
    protected virtual bool GetPassiveBarVisible() => passiveCooldown > 0f && passiveCooldownTimer > 0f;
    protected virtual float GetPassiveBarFill() => passiveCooldown > 0f ? Mathf.Clamp01(1f - passiveCooldownTimer / passiveCooldown) : 1f;
    protected virtual bool GetAttackBarVisible() => false;
    protected virtual float GetAttackBarFill() => attackCooldown > 0f ? Mathf.Clamp01(attackCooldownTimer / attackCooldown) : 0f;
    // a plant's own color for its cooldown bars in the widget. null = the style's color for the
    // bar's position under the health bar
    protected virtual Color? AttackBarColor => null;
    protected virtual Color? PassiveBarColor => null;
    // a second fill drawn over the passive bar in its own colour (the Dandelion's second Intercept charge); below 0 none
    protected virtual float GetPassiveBarSecondFill() => -1f;
    protected virtual Color? PassiveBarSecondColor => null;
    // true puts the passive bar right under the health bar, above the attack bar (rhodiola's sap)
    protected virtual bool PassiveBarFirst => false;
    // a passive bar that shows whenever the plant is alive, not only while it's hovered or selected, its widget with it
    // (Rhodiola's golden sap, Tommy 2026-12-01)
    protected virtual bool PassiveBarAlwaysShown => false;

    // a bar a path's tooltip shows between its description and its upgrades (PlantUpgradeUI), drawn and moving
    // like the info panel's health bar: path is 1 to 3, false for none (Tommy, 2026-11-27: Rhodiola's Passive
    // shows her Golden Sap)
    public virtual bool TryGetPathBar(int path, out float value, out float max, out Color color)
    {
        value = max = 0f;
        color = Color.white;
        return false;
    }
    [SerializeField] private Transform circleRadius;
    private Transform darkCircleRadius;
    private CircleCollider2D _circleCollider;
    private bool _isSelected = false;
    private UnityEngine.Rendering.Universal.Light2D _light2D;
    private LightFader _lightFader;
    private float _lastLightEmissionRange;
    protected virtual float LightIntensity => 0.5f;
    // the bar widget over the plant (health, attack and passive cooldown bars, skill circle),
    // replacing the old health bar and its stacked cooldown bars. fed every frame in Update and
    // TickHealthWidget
    private PlantWidget _widget;
    [SerializeField] private float lightInnerRadius = 1.2f;
    [SerializeField] private float lightFalloffStrength = 0.2f;

    // lightInnerRadius is a fixed absolute distance, which works fine for the normal (larger)
    // light radii most plants use - but for a small light (e.g. Glowing Swarm's 0.75), clamping
    // straight to lightEmissionRange collapses inner == outer, killing the falloff gradient
    // entirely and making the light render as a flat, hard-edged disc instead of fading out like
    // Calendula's. only scale it down when the light is actually too small for the normal value
    // to fit, so every existing (larger) light keeps its exact current look
    private float ComputeLightInnerRadius(float outerRadius) =>
        outerRadius <= lightInnerRadius ? outerRadius * 0.4f : lightInnerRadius;
    // off on day levels, and on dark levels while sunlight has the point lights switched off
    protected virtual bool ShowLight => DarknessManager.LightsVisible;
    public virtual bool ShowDarkCircle => true;

    // stunned plants (e.g. Webbed by a Cave Spider) cannot attack
    public bool IsStunned => HasEffect<HardCrowdControl>();

    // while true this plant can't pick an insect as a target, deal it damage, or put a debuff on it.
    // it can still be hit, and anything that targets plants or runs on a timer (heals, sun) keeps
    // working. nothing sets it right now (the old bud mulch did); kept as a general switch
    [System.NonSerialized] public bool cannotTargetInsects;

    // mulch state that belongs to this one plant and has to survive its death and revival (seasoned
    // oak's armor climb). copied into DeadPlantRecord on death and back onto the revived plant
    public readonly Dictionary<string, float> mulchCarry = new Dictionary<string, float>();

    // equipped loot mulches, in slot order, at most MulchRegistry.plantSlots (see MulchManager)
    [System.NonSerialized] public readonly List<MulchEffect> mulches = new List<MulchEffect>();

    // what this plant's own mulches add, each put in by its MulchEffect and taken back out when it
    // stops. its own sun production is multiplied by 1 + mulchSunProductionBonus (drought), slows
    // it applies get mulchSlowBonus (hinder), primers it applies start their cooldown shorter by
    // mulchPrimerCooldownReduction, a share of it (reaction adept), and regeneration it receives
    // heals it 1 + mulchRegenerationBonus as much (rejuvenator)
    [System.NonSerialized] public float mulchSunProductionBonus;
    [System.NonSerialized] public float mulchSlowBonus;
    [System.NonSerialized] public float mulchPrimerCooldownReduction;
    [System.NonSerialized] public float mulchRegenerationBonus;

    // the base internal cooldown of the primers of an element this plant puts on insects, usual being the insect's own, 10
    // seconds (the Poison Shroom's Poison is shorter at his max Passive level, Entity.PrimerCooldownFrom)
    public virtual float PrimerBaseCooldown(ElementalType element, float usual) => usual;

    // drop stats, in percents. mulchDropRate is added to the base drop chance of every kill this plant
    // takes part in, killing or assisting (1 = one more percent, so 2% becomes 3%; Tommy, 2026-11-21: was
    // Item Drop Rate, a multiplier; every participant's adds up since 2026-11-29, MulchManager.CreditFor).
    // rareItemDropRate makes those drops Rare and Epic more often (25 = those weigh 25% more), added up
    // the same way. from mulches (scavenger, four leaf clover) or skill tree nodes (StatType.MulchDropRate,
    // RareItemDropRate)
    [System.NonSerialized] public float mulchDropRate;
    [System.NonSerialized] public float rareItemDropRate;

    // silenced plants cannot cast their Skill. any HardCrowdControl also silences,
    // without the plant carrying the Silence effect itself
    public bool IsSilenced => HasEffect<SilenceEffect>() || HasEffect<HardCrowdControl>();

    // channeling a skill: the plant cannot perform its normal auto-attack while this is active
    public bool IsChanneling => HasEffect<ChannelingEffect>();

    // call when a skill that locks out attacking begins; channels for the data-driven duration
    // (channelDuration on the plant's data). a duration of 0 means no channel
    protected void BeginChannel()
    {
        float dur = data != null ? data.channelDuration : 0f;
        if (dur > 0f) ApplyEffect(new ChannelingEffect(this, dur, 1, this));
    }

    // hover/selection state, used by owned minions to show their range circles alongside the plant
    public bool IsHovered  => _hoverHighlighted;
    public bool IsSelected => PlantUpgradeUI.instance != null && PlantUpgradeUI.instance.GetSelectedPlant() == this;

    // overridden by plants with a bond (UsesBond), so it survives their own death and revival. see BondState for how
    // the partner is kept
    public virtual BondState CaptureBondState() => default;
    public virtual void RestoreBondState(BondState state) { }

    // finds whichever plant currently occupies a tile (if any). used to resolve a bond partner
    // live rather than pinning to a specific instance, so a partner that dies and gets
    // revived (a brand new instance on the same tile) is picked back up automatically
    // sharer: the Leaf Assassin standing there instead of the plant he may share the tile with
    public static Plant GetPlantOnTile(Tile tile, bool sharer = false)
    {
        if (tile == null) return null;
        foreach (Plant p in allPlants)
            if (p != null && p.occupiedTile == tile && p.SharesTile == sharer) return p;
        return null;
    }

    // how many currently-alive plants on the field share this exact PlantData asset - used to
    // enforce PlantData.placementLimit (e.g. Unique plants capped at 1 live copy)
    public static int CountAlive(PlantData data)
    {
        if (data == null) return 0;
        int count = 0;
        foreach (Plant p in allPlants)
            if (p != null && p.IsAlive && p.data == data) count++;
        return count;
    }

    // Unique plants are capped at 1 live copy even when placementLimit is left at 0 (unset) - no
    // need to remember to author placementLimit separately for every Unique plant
    public static bool AtPlacementLimit(PlantData data)
    {
        if (data == null) return false;
        int limit = data.placementLimit > 0 ? data.placementLimit
            : data.category == PlantData.PlantCategory.Unique ? 1 : 0;
        return limit > 0 && CountAlive(data) >= limit;
    }

    // most plants keep their sprite on a separate "Visual" child rather than the root (see
    // StoreDeadRecord's own comment on the same point) - centers on that child's SpriteRenderer
    // instead, falling back to the base (transform.position) for the rare plant with none (e.g.
    // Waterlily)
    // looked up once and kept: every heal (regeneration ticks too) asked for it
    private SpriteRenderer _visualCenterRenderer;

    protected override Vector3 GetVisualCenter()
    {
        if (_visualCenterRenderer == null) _visualCenterRenderer = GetComponentInChildren<SpriteRenderer>();
        return _visualCenterRenderer != null ? _visualCenterRenderer.transform.position : base.GetVisualCenter();
    }

    // its feet are the lowest pixel drawn of it as its prefab stands, so no frame of its animation moves them, and they are counted
    // from its sprite's own place, so they rise with a floating plant. a plant under twice BodyMiddlePixels high has its middle
    // half way up (Claude's proposal). measured once and kept
    private float? _bodyCentreLift;

    protected override Vector3 GetBodyCenter()
    {
        Vector3 at = GetVisualCenter();
        SpriteRenderer drawn = _visualCenterRenderer;
        if (drawn == null) return at;
        if (!_bodyCentreLift.HasValue)
        {
            Transform same = selfPrefab == null ? null : drawn.transform == transform ? selfPrefab.transform : selfPrefab.transform.Find(drawn.name);
            if (same == null || !same.TryGetComponent(out SpriteRenderer stands) || stands.sprite == null) stands = drawn;
            Rect box = PixelMask.DrawnBox(stands.sprite);
            float scale = Mathf.Abs(stands.transform.lossyScale.y);
            _bodyCentreLift = box.yMin * scale + Mathf.Min(BodyMiddlePixels / 64f, box.height * scale * 0.5f);
        }
        return at + Vector3.up * _bodyCentreLift.Value;
    }

    // its ghost goes in its own place on its tile. null when it leaves none
    private DeadPlantRecord StoreDeadRecord()
    {
        // a plant that can't be left as a ghost banks its exp now instead (Tommy, 2026-12-01: a plant that dies keeps its exp)
        if (occupiedTile == null || selfPrefab == null) { BankExp(); return null; }
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        DeadPlantRecord record = new DeadPlantRecord
        {
            prefab              = selfPrefab,
            previewSprite       = sr != null ? sr.sprite                  : null,
            // world-space offset from the plant root, not sr.transform.localPosition - for a
            // plant like Waterlily whose sprite sits directly on the root (no separate "Visual"
            // child like most plants), localPosition is relative to the plant's PARENT, which is
            // null for a placed (unparented) plant, making it equal the plant's full world
            // position instead of a small offset. ShowDeadPlantGhosts adds this straight onto
            // the tile's position, so that bug alone used to roughly double the ghost's position
            spriteLocalPosition = sr != null ? sr.transform.position - BodySpot : Vector3.zero,
            sortingLayerID      = sr != null ? sr.sortingLayerID          : 0,
            sortingOrder        = sr != null ? sr.sortingOrder            : 0,
            path1Level   = path1Level,
            path2Level   = path2Level,
            path3Level   = path3Level,
            path3Unlocked = path3Unlocked,
            totalSunSpent = totalSunSpent,
            exp          = exp,
            skillCooldownRemaining = skillCooldownTimer,
            deathTime    = Time.time,
            bondState    = CaptureBondState(),
            orbitRadius  = orbitRadius,
            mulchCarry   = new Dictionary<string, float>(mulchCarry),
            stats        = Stats,
        };
        if (SharesTile) occupiedTile.deadSharer = record;
        else occupiedTile.deadPlant = record;
        return record;
    }

    public static void ShowDeadPlantGhosts()
    {
        HideDeadPlantGhosts();
        foreach (var kvp in Tile.allTiles)
        {
            ShowGhost(kvp.Value, kvp.Value.deadPlant);
            ShowGhost(kvp.Value, kvp.Value.deadSharer);
        }
    }

    private static void ShowGhost(Tile tile, DeadPlantRecord record)
    {
        if (record == null || record.previewSprite == null) return;

        GameObject ghost = new GameObject("DeadPlantGhost");
        ghost.transform.position = tile.transform.position + record.spriteLocalPosition;
        SpriteRenderer sr = ghost.AddComponent<SpriteRenderer>();
        sr.sprite = record.previewSprite;
        sr.sortingLayerID = record.sortingLayerID;
        sr.sortingOrder   = record.sortingOrder;
        sr.color = Color.white;
        ghost.AddComponent<GhostFlicker>();
        _ghosts.Add(ghost);
    }

    // called right after placing a new plant: if it's Unique (capped at 1 live copy) and an
    // older dead copy of that exact same plant is still sitting as a revivable ghost elsewhere,
    // that ghost has to be invalidated - reviving it later would create a second live copy of a
    // plant that's only ever supposed to have one
    public static void ClearGhostsOfSameType(Plant placed)
    {
        if (placed == null || placed.selfPrefab == null || placed.data == null) return;
        if (placed.data.category != PlantData.PlantCategory.Unique) return;

        foreach (var kvp in Tile.allTiles)
        {
            Tile other = kvp.Value;
            if (other == placed.occupiedTile) continue;
            if (other.deadPlant != null && other.deadPlant.prefab == placed.selfPrefab)
                DiscardDeadRecord(other);
            if (other.deadSharer != null && other.deadSharer.prefab == placed.selfPrefab)
                DiscardDeadRecord(other, true);
        }
    }

    // a ghost that can no longer be revived (a plant placed or transplanted onto its tile, a new Unique plant of its kind): its exp
    // is banked for the level like any plant that died and stayed dead, then the record goes (Tommy, 2026-12-01: a plant
    // that dies and isn't revived doesn't lose its exp; it used to be dropped with the record)
    // sharer: the Leaf Assassin's own ghost there instead of the other plant's; each goes only when its own place is taken
    public static void DiscardDeadRecord(Tile tile, bool sharer = false)
    {
        if (tile == null) return;
        if (sharer)
        {
            BankRecordExp(tile.deadSharer);
            tile.deadSharer = null;
            return;
        }
        if (tile.deadPlant == null) return;
        BankRecordExp(tile.deadPlant);
        tile.deadPlant = null;
    }

    private static void BankRecordExp(DeadPlantRecord record)
    {
        if (record == null || record.exp <= 0 || record.prefab == null) return;
        Plant kind = record.prefab.GetComponent<Plant>();
        if (kind == null || kind.data == null) return;
        pendingLevelExp.TryGetValue(kind.data.plantName, out int current);
        pendingLevelExp[kind.data.plantName] = current + record.exp;
        record.exp = 0;
    }

    public static void HideDeadPlantGhosts()
    {
        foreach (GameObject g in _ghosts)
            if (g != null) Destroy(g);
        _ghosts.Clear();
    }

    // restoreMulches: a rhodiola skill revive, the plant comes back with the mulches it had. every
    // other revive leaves them lost
    public static Plant RevivePlant(Tile tile, bool restoreMulches = false)
    {
        DeadPlantRecord record = tile != null ? tile.NextDead : null;
        if (record == null) return null;
        if (record == tile.deadPlant) tile.deadPlant = null;
        else tile.deadSharer = null;

        GameObject obj = Instantiate(record.prefab, tile.transform.position, Quaternion.identity);
        Plant plant = obj.GetComponent<Plant>();
        if (plant == null) { Destroy(obj); return null; }

        plant.selfPrefab    = record.prefab;
        plant.TakeTile(tile);
        plant.path1Level    = record.path1Level;
        plant.path2Level    = record.path2Level;
        plant.path3Level    = record.path3Level;
        plant.path3Unlocked = record.path3Unlocked;
        plant.totalSunSpent = record.totalSunSpent;
        plant.exp           = record.exp;
        // its Stats window numbers carry on from before it died (Tommy, 2026-12-01): the fresh ones it got on waking go
        if (record.stats != null)
        {
            PlantStats.All.Remove(plant.Stats);
            plant.Stats = record.stats;
        }
        // what its levels give, the bonus ones too: Plant Growth's, its tile's and the weather's. until 2026-12-27 it came back
        // with what only the bought ones give and got the rest at its next upgrade, one at max level never (Tommy: "please
        // fix"). a growth mulch's levels come back with the mulch (RestoreMulches)
        plant.JoinWeather();
        plant.RecomputeEffectivePathLevels();
        plant.OnPath1Upgrade(plant.effectivePath1Level);
        plant.OnPath2Upgrade(plant.effectivePath2Level);
        plant.OnPath3Upgrade(plant.effectivePath3Level);
        plant.UpdateStats();

        plant.health = 1f;
        plant.UpdateHealthBar();
        // the cooldown kept ticking while the plant was dead, resume as if it never died
        plant.skillCooldownTimer = Mathf.Max(0f, record.skillCooldownRemaining - (Time.time - record.deathTime));
        plant.RestoreBondState(record.bondState);
        plant.orbitRadius = record.orbitRadius > 0 ? record.orbitRadius : 1;
        if (record.mulchCarry != null)
            foreach (KeyValuePair<string, float> entry in record.mulchCarry)
                plant.mulchCarry[entry.Key] = entry.Value;
        plant.ApplyHighgroundBonus(tile.isHighground);
        plant.SortUnderTrees();
        plant.SitInPot();
        plant.SetGroundShadow();
        if (restoreMulches) MulchManager.RestoreMulches(record, plant);
        return plant;
    }

    public override void UpdateStats()
    {
        base.UpdateStats();
        tauntValue = Mathf.Max(0f, baseTauntValue + tauntValueAdder);
        comfortMin = baseComfortMin + comfortMinAdder;
        comfortMax = baseComfortMax + comfortMaxAdder;
        temperatureMin = baseTemperatureMin + temperatureMinAdder;
        temperatureMax = baseTemperatureMax + temperatureMaxAdder;
        heatResistance = baseHeatResistance + heatResistanceAdder + (baseHeatResistance * heatResistanceMultiplier);
        coldResistance = baseColdResistance + coldResistanceAdder + (baseColdResistance * coldResistanceMultiplier);
        respiration = baseRespiration + respirationAdder;
        stealth = Mathf.Clamp01(baseStealth + stealthAdder);
        passiveCooldown = Mathf.Max(basePassiveCooldown * 0.2f, basePassiveCooldown + passiveCooldownAdder + (basePassiveCooldown * passiveCooldownMultiplier) - (basePassiveCooldown * passiveCooldownReductionMultiplier));
        passiveDuration = basePassiveDuration + passiveDurationAdder + (basePassiveDuration * passiveDurationMultiplier);
        if (data != null) baseSkillCooldown = Mathf.Max(MinBaseSkillCooldown, data.baseSkillCooldown - data.path3CooldownReductionPerLevel * effectivePath3Level);
        skillCooldown = Mathf.Max(baseSkillCooldown * 0.2f, baseSkillCooldown - skillCooldownReductionAdder - (baseSkillCooldown * skillCooldownReductionMultiplier));
        skillChargeRate = Mathf.Max(0f, baseSkillChargeRate + skillChargeRateAdder);
        skillRadius = baseSkillRadius + skillRadiusAdder + (baseSkillRadius * skillRadiusMultiplier);
        skillDamageMultiplier = baseSkillDamageMultiplier + skillDamageMultiplierAdder;
        skillDamage += baseSkillDamage * skillDamageMultiplier;
        float plantSpriteRadius = _circleCollider != null ? _circleCollider.radius * 2 : 0f;

        if (ShowRangeCircle && circleRadius != null)
        {
            // circleRadius.localScale = new Vector3((attackRange * 2f)  + plantSpriteRadius, (attackRange * 2f) + plantSpriteRadius, 1f); // INCLUDES SPRITE
            float shown = ShownRange;
            circleRadius.localScale = new Vector3(shown * 2f, shown * 2f, 1f);
        }
        if (darkCircleRadius != null)
            darkCircleRadius.localScale = new Vector3(attackRange, attackRange, 1f);

        if (lightEmissionRange > 0 && _light2D == null)
        {
            GameObject lightObj = new GameObject("PlantLight");
            lightObj.transform.SetParent(transform);
            lightObj.transform.localPosition = Vector3.zero;

            _light2D = lightObj.AddComponent<UnityEngine.Rendering.Universal.Light2D>();
            _light2D.lightType = UnityEngine.Rendering.Universal.Light2D.LightType.Point;
            _light2D.intensity = 0f;
            _light2D.falloffIntensity = lightFalloffStrength;
            _light2D.targetSortingLayers = GetAllSortingLayerIDs();

            _lightFader = lightObj.AddComponent<LightFader>();
            _lightFader.Setup(_light2D, LightIntensity);
        }

        if (_light2D != null)
            _light2D.enabled = ShowLight;

        // weather bonuses are now applied via SunlightExposedEffect, RainExposedEffect, SnowExposedEffect
        // which modify the adder fields directly, so nothing extra needed here
    }
    public TileType[] allowedTiles;
    public TARGETING targeting = TARGETING.First;
    public virtual bool UsesTargeting => false;

    // secondary "flying first" targeting toggle (Cattail). when on, the plant prefers flying targets
    public bool prioritizeFlying = false;
    public virtual bool UsesFlyingToggle => false;

    // fixed orbit radius toggle: available on every plant as long as Tansy is part of the
    // player's selected roster for this level (her orbit projectiles read the specific orbited
    // plant's own toggle, not hers), not just on Tansy herself. cycles 1..MaxOrbitRadius,
    // wrapping back to 1
    public int orbitRadius = 1;
    public bool UsesRadiusToggle => SaveManager.instance != null && SaveManager.instance.selectedLoadout.Contains("Tansy");
    public virtual int MaxOrbitRadius => Mathf.Max(1, Mathf.FloorToInt(attackRange));

    // the attack range this plant will have the moment it is placed, for the placement preview.
    // reads only data and the managers, never this component's own stat fields, so it is safe to
    // call on the prefab. same formula as Entity.UpdateStats: (base + flat + base * percent) * total,
    // where base already includes the path levels the skill tree's effective point nodes give
    public virtual float PreviewAttackRange(bool onHighground)
    {
        if (data == null) return 0f;
        int p1 = Mathf.RoundToInt(SkillTreeManager.SumStat(data, StatType.Path1LevelAdder));
        int p2 = Mathf.RoundToInt(SkillTreeManager.SumStat(data, StatType.Path2LevelAdder));
        int p3 = Mathf.RoundToInt(SkillTreeManager.SumStat(data, StatType.Path3LevelAdder));
        // same as GetWeatherPath2Bonus: fire plants in sunny weather get one extra passive level
        if (data.elementalType == ElementalType.Fire && IsWeatherActive(WeatherType.Sunny)) p2 += 1;

        float baseRange = data.baseAttackRange
            + RangePerLevel(data, 1) * p1 + RangePerLevel(data, 2) * p2 + RangePerLevel(data, 3) * p3;
        float flat = SkillTreeManager.SumStat(data, StatType.AttackRangeFlat);
        float percent = SkillTreeManager.SumStat(data, StatType.AttackRange)
            + (onHighground ? HighgroundRangeBonus : 0f);

        float range = baseRange + flat + baseRange * percent;
        // melee attackers never reach past their own base range, same clamp as UpdateStats
        if (IsMeleeAttacker) range = Mathf.Min(range, baseRange);
        return range;
    }

    private static bool IsWeatherActive(WeatherType type)
    {
        if (WeatherManager.instance == null) return false;
        foreach (WeatherEntry entry in WeatherManager.instance.GetActiveWeather())
            if (entry.type == type) return true;
        return false;
    }

    // every plant names its per level range field pathNAttackRangePerLevel on its data (most use
    // path 1, Calendula and Carrot path 2, Tansy both), 0 when that path doesn't add range
    private static readonly System.Collections.Generic.Dictionary<(System.Type, int), System.Reflection.FieldInfo> _rangePerLevelFields
        = new System.Collections.Generic.Dictionary<(System.Type, int), System.Reflection.FieldInfo>();

    private static float RangePerLevel(PlantData data, int path)
    {
        var key = (data.GetType(), path);
        if (!_rangePerLevelFields.TryGetValue(key, out System.Reflection.FieldInfo field))
        {
            field = data.GetType().GetField($"path{path}AttackRangePerLevel");
            if (field != null && field.FieldType != typeof(float)) field = null;
            _rangePerLevelFields[key] = field;
        }
        return field != null ? (float)field.GetValue(data) : 0f;
    }

    // Burgeon plants that command minions: the info panel shows a "relocate formation" button,
    // and clicking it (after aiming a point) calls RelocateMinionFormation
    public virtual bool CommandsMinions => false;
    public virtual void RelocateMinionFormation(Vector3 worldPoint) { }

    // plants with a bond (Carrot, Snowdrop): the info panel's Bond button picks the partner, a second click breaks it.
    // a bond, not the skill, so it stays its own button now that auto cast is one button for every plant (Tommy, 2026-12-24).
    // the Calendula's lock is the same button with its own word and a tooltip (Tommy, 2026-12-26)
    public virtual bool UsesBond => false;
    public virtual bool IsBonded => false;
    public virtual void ToggleBond() { }
    public virtual string BondWord => "Bond";
    // the player is picking the partner right now (the button reads "Pick one")
    public virtual bool IsPickingBond => SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsPlantTargeting;
    // what the button's tooltip says, false for none
    public virtual bool TryGetBondTooltip(out string title, out string text, out string clicks)
    {
        title = text = clicks = null;
        return false;
    }

    // ---------- auto cast (Tommy, 2026-12-24, GD - Auto Cast Prompt) ----------

    // what this plant would cast its skill at right now and how good that cast is (AutoCastAim does the searching). each
    // plant gives its own rule and calls the same code its manual cast runs on confirm. none by default: a plant without
    // a rule never casts by itself
    public virtual AutoCastPlan PlanAutoCast() => default;

    // how good a plan must be before it is cast (PlantData.autoCastMinScore)
    public float AutoCastMinScore => data != null ? data.autoCastMinScore : 1f;

    // the plan last made, for the debug overlay (Alt+A)
    public AutoCastPlan LastAutoCastPlan { get; private set; }

    public bool SkillUnlocked => path3Unlocked;

    // AutoCaster asks a plant whose skill is ready for its plan and casts it once it scores enough, the skill sound first as
    // a manual cast plays it (TriggerSkill), unless the skill plays its own when it goes off. never while the player is
    // aiming something of this plant's. castIt false only makes the plan, for the overlay. true when it cast
    public bool TryAutoCast(bool castIt)
    {
        if (!IsAlive || !path3Unlocked) { LastAutoCastPlan = default; return false; }
        if (SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsAimingFor(this)) return false;
        AutoCastPlan plan = PlanAutoCast();
        LastAutoCastPlan = plan;
        if (!castIt || !SkillReady || !plan.CanCast || plan.score < AutoCastMinScore) return false;
        if (data != null && !PlaysSkillSoundOnCast) SfxPlayer.Play(data.skillSound, transform.position);
        plan.cast();
        return true;
    }

    // the simple rule for the plants outside the release (the prompt: the DLC plants, cast when an insect is in range):
    // the best insect this plant's own attack can reach, its score the plan's
    protected AutoCastPlan WhenInsectInRange(System.Action cast)
    {
        Insect best = AutoCastAim.BestReachable(this, out float score);
        return best != null ? AutoCastPlan.Now(score, cast) : default;
    }

    // the same, aimed at that insect (a circle on it, a line or a direction toward it)
    protected AutoCastPlan AtInsectInRange(System.Action<Vector3> cast)
    {
        Insect best = AutoCastAim.BestReachable(this, out float score);
        if (best == null) return default;
        Vector3 at = best.transform.position;
        return AutoCastPlan.At(at, score, () => cast(at));
    }
    // sunCost is the final, actually-charged placement cost: baseSunCost minus any
    // sunCostReductionAdder from skill tree nodes or fertilizers (StatType.SunCostReduction),
    // computed once in LoadData after those effects are applied
    public int sunCost, baseSunCost, sunCostReductionAdder, totalSunSpent = 0;
    [System.NonSerialized] public ElementalType elementalType;
    [System.NonSerialized] public DamageType damageType;
    public int exp = 0;
    public float expBoost;
    public float activeCooldown;

    [Header("Body Animation")]
    // the Animator on this plant's Visual (its drawn body). optional: a plant without animations
    // yet leaves it empty, and every body helper below quietly does nothing
    [SerializeField] protected Animator bodyAnimator;
    // Animator.speed is one multiplier shared by every state, so after a clip is sped up or slowed
    // down it is put back to 1 when that clip would have finished, or Idle keeps the leftover speed
    private Coroutine _bodySpeedResetRoutine;
    // parameter names of the controller currently on bodyAnimator, so asking for one it doesn't
    // have (an empty or half built controller) is skipped instead of warning every frame
    private RuntimeAnimatorController _bodyParametersFor;
    private readonly HashSet<string> _bodyParameters = new HashSet<string>();
    // a skill's body animation owns the body until this time, see PlayBodyAnimation
    private float _bodyInterruptUntil;

    [Header("Temperature")]
    public float temperature = 10f;
    // set from the plant's element and data when it loads (LoadData), whatever a prefab holds
    public float baseComfortMin = 5f,    comfortMinAdder,    comfortMin;
    public float baseComfortMax = 20f,   comfortMaxAdder,    comfortMax;
    public float baseTemperatureMin = -10f, temperatureMinAdder, temperatureMin;
    public float baseTemperatureMax = 40f,  temperatureMaxAdder, temperatureMax;
    public const float TemperatureFloor = -10f, TemperatureCeiling = 40f;
    // percentage: slows how fast temperature drifts from Hot/Cold weather, not the damage it deals
    public float baseHeatResistance, heatResistanceAdder, heatResistanceMultiplier, heatResistance;
    public float baseColdResistance, coldResistanceAdder, coldResistanceMultiplier, coldResistance;

    [Header("Air")]
    // 0-100 resource that depletes while Submerged (Underwater weather), mirrors Temperature
    public float air = 100f;
    // percentage: slows how fast Air depletes while Submerged, same shape as heat/cold resistance
    public float baseRespiration, respirationAdder, respiration;

    [Header("Passive")]
    public float basePassiveCooldown, passiveCooldown, passiveCooldownAdder, passiveCooldownReductionMultiplier, passiveCooldownMultiplier;
    public float passiveCooldownTimer;
    public float basePassiveDuration, passiveDuration, passiveDurationAdder, passiveDurationMultiplier;


    [Header("Skill")]
    public float baseSkillCooldown, skillCooldown, skillCooldownReductionAdder, skillCooldownReductionMultiplier;
    public float skillCooldownTimer;
    // multiplier on how fast the skill charges, base 1 is normal speed, 2 charges twice as fast
    public float baseSkillChargeRate = 1f, skillChargeRate = 1f, skillChargeRateAdder;
    // the hidden rain bonus of aloe vera and iris: the skill charges 20% faster per level of rain
    // exposure. they add it to skillChargeRateAdder only around base.UpdateStats and take it off after,
    // so it adds up with pollen haste, plant growth nodes and any other bonus instead of overwriting them
    // (Tommy, 2026-12-02)
    protected float RainSkillChargeBonus => 0.2f * (GetEffect<RainExposedEffect>()?.level ?? 0);
    public float baseSkillRadius, skillRadius, skillRadiusAdder, skillRadiusMultiplier;
    public float baseSkillDamageMultiplier, skillDamageMultiplier, skillDamageMultiplierAdder;
    public float baseSkillHealth, skillHealth;
    public virtual bool SkillReady => path3Unlocked && skillCooldownTimer <= 0 && !IsSilenced && !IsChanneling && !SkillHeld;
    // a plant's own rule that keeps its skill from being cast though it has cooled down (the Poison Shroom with as many insects
    // under Mind Control as he can have, Tommy, 2026-12-26): its button is covered as if silenced, the widget's circle doesn't
    // glow, auto cast waits
    public virtual bool SkillHeld => false;

    // call whenever something reduces this plant's Skill Cooldown by a fixed amount outside of
    // its normal per-frame tick (the Symbiosis/Wither family
    // passive, Hellebore/Cattail/Sunflower/Iris's Tidal Surge, etc.) - centralizes the floor-at-
    // zero clamp and shows the shared wind-colored "-N" indicator so every source reads the same
    // by: the other plant cutting it (the old Dandelion's pulse, until 2026-12-04; none now), which then takes part in this one's
    // kills for a while, like a heal (Tommy, 2026-11-30; AddAssistersTo)
    public void ReduceSkillCooldown(float amount, Plant by = null)
    {
        if (amount <= 0f || skillCooldownTimer <= 0f) return;
        skillCooldownTimer = Mathf.Max(0f, skillCooldownTimer - amount);
        SkillCooldownIndicator.Spawn(transform.position + Vector3.up * 0.25f, amount);
        if (by != null && by != this)
        {
            recentCooldownHelp.RemoveAll(h => Time.time - h.time > SupportAssistWindow);
            recentCooldownHelp.Add(new HealRecord { healer = by, time = Time.time });
        }
    }


    // Transplant fertilizer only - counts down from TransplantFertilizerEffect.CooldownSeconds after
    // each use, same shape as skillCooldownTimer but independent of it (and of skillChargeRate -
    // this is a utility cooldown, not a skill). stays at 0 (always ready) while the fertilizer
    // isn't active, since the button itself is hidden in that case anyway
    [Header("Transplant")]
    public float transplantCooldownTimer;
    public virtual bool TransplantReady => transplantCooldownTimer <= 0f;
    // a plant with a Move button of its own, the fertilizer or not (the Leaf Assassin's Relocate, Tommy, 2026-12-29; the Iris's)
    public virtual bool MovesItself => false;
    // its Move takes it to another plant, not to a free tile (the Iris, Tommy, 2026-12-30), and which tiles it may go to. a click on
    // any other does nothing, and the player goes on picking
    public virtual bool MovesToPlants => false;
    public virtual bool CanMoveTo(Tile tile) => tile != null && System.Array.IndexOf(allowedTiles, tile.tileType) != -1;
    // what its Move button says while the player picks, and while it can't be moved whatever its cooldown (null: it can)
    public virtual string MovePrompt => "Pick a tile";
    // the button's word and colour: a purple Relocate, like the word Darkness (Tommy, 2027-01-01: "change the "Move" button to
    // "Relocate", turn it purple like the darkness color"), but for the Iris's blue Protect
    public virtual string MoveWord => "Relocate";
    public virtual PixelButton.Tint MoveTint => PixelButton.Tint.Purple;
    public virtual string MoveHeld => null;

    [Header("Paths")]
    public int path1Level, path2Level, path3Level, path1LevelAdder, path2LevelAdder, path3LevelAdder, effectivePath1Level, effectivePath2Level, effectivePath3Level;
    public bool path3Unlocked;


    // an attack timer already past any cooldown (it counts up to 1 / attackSpeed), however slow the plant attacks
    private const float AttackReadyTimer = 9999f;

    protected override void Awake()
    {
        _circleCollider = GetComponent<CircleCollider2D>();
        baseMaxHealth = 200;
        healthBarOffset = new Vector3(0, 0.7f, 0);
        base.Awake();
        // it can attack the moment it stands on the field, placed or revived (Tommy, 2026-12-27: "able to attack right away
        // without having to wait for their attack timer to finish cooling down")
        attackCooldownTimer = AttackReadyTimer;
        _widget = PlantWidget.Create(transform, healthBarOffset.y);
        baseCriticalChance = 0.05f;
        baseCriticalDamage = 1.5f;
        allPlants.Add(this);
        // its numbers for the Stats window from the moment it's placed; a loadout preview copy counts nowhere
        Stats = PlantStats.Begin(this, !BuildingPreview);
    }

    protected void LoadData()
    {
        if (data == null) return;
        baseTauntValue         = data.tauntValue;
        baseMaxHealth          = data.baseMaxHealth;
        baseAttackDamage       = data.baseAttackDamage;
        baseMagicPower        = data.baseMagicPower;
        baseAttackSpeed        = data.baseAttackSpeed;
        baseAttackRange        = data.baseAttackRange;
        baseHealingBonus       = data.baseHealingBonus;
        baseHealingReceived    = data.baseHealingReceived;
        baseTenacity           = data.baseTenacity;
        baseArmor      = data.baseArmor;
        baseMagicArmor = data.baseMagicArmor;
        baseFireResistance     = data.baseFireResistance;
        baseWaterResistance    = data.baseWaterResistance;
        basePoisonResistance   = data.basePoisonResistance;
        baseIceResistance      = data.baseIceResistance;
        baseGrassResistance   = data.baseGrassResistance;
        baseWindResistance     = data.baseWindResistance;
        baseDotResistance      = data.baseDotResistance;
        baseHeatResistance     = data.baseHeatResistance;
        baseColdResistance     = data.baseColdResistance;
        baseRespiration        = data.baseRespiration;
        basePhysicalDamage     = data.basePhysicalDamage;
        baseMagicDamage        = data.baseMagicDamage;
        baseArmorPenFlat       = data.baseArmorPenFlat;
        baseArmorPenPercent    = data.baseArmorPenPercent;
        baseMagicPenFlat       = data.baseMagicPenFlat;
        baseMagicPenPercent    = data.baseMagicPenPercent;
        baseLifesteal          = data.baseLifesteal;
        baseVisibility         = data.baseVisibility;
        baseOnHitEffectiveness = data.baseOnHitEffectiveness;
        baseFireDamage         = data.baseFireDamage;
        baseWaterDamage        = data.baseWaterDamage;
        baseGrassDamage       = data.baseGrassDamage;
        baseWindDamage         = data.baseWindDamage;
        basePoisonDamage       = data.basePoisonDamage;
        baseIceDamage          = data.baseIceDamage;
        baseCriticalChance     = data.baseCriticalChance;
        baseCriticalDamage     = data.baseCriticalDamage;
        baseDotDamage          = data.baseDotDamage;
        baseelementalAffinity     = data.baseelementalAffinity;
        basePassiveDamage      = data.basePassiveDamage;
        baseSkillDamage        = data.baseSkillDamage;
        baseCoordinatedDamage  = data.baseCoordinatedDamage;
        baseLightEmissionRange        = data.baseLightEmissionRange;
        baseMinionDamage              = data.baseMinionDamage;
        baseCounterDamage             = data.baseCounterDamage;
        startingShield                = data.startingShield;
        baseSunCost                   = data.sunCost;
        basePassiveCooldown           = data.basePassiveCooldown;
        basePassiveDuration           = data.basePassiveDuration;
        baseSkillCooldown             = data.baseSkillCooldown;
        baseSkillDuration             = data.baseSkillDuration;
        baseSkillRadius               = data.baseSkillRadius;
        baseSkillDamageMultiplier     = data.baseSkillDamageMultiplier;
        baseSkillHealth               = data.baseSkillHealth;
        elementalType                 = data.elementalType;
        damageType                    = data.damageType;
        if (elementalType == ElementalType.Fire) heatResistanceAdder += 0.25f; // 25% resistance to heat-driven warming (Tommy, 2026-12-10; was 50%)
        if (elementalType == ElementalType.Ice)  coldResistanceAdder += 0.5f; // 50% resistance to cold-driven cooling, not full immunity
        // comfort by element (Tommy, 2026-12-10, GD - Temperature Rework Prompt): 5 to 20, Fire 5 to 30, Ice -5 to 20; a
        // heat immune plant (data.heatImmune: Aloe Vera, Saguaro, Holly) is comfortable up to 40. every meter runs from
        // -10 to 40 and starts at 10, inside every zone
        baseComfortMin = elementalType == ElementalType.Ice ? -5f : 5f;
        baseComfortMax = data.heatImmune ? TemperatureCeiling : elementalType == ElementalType.Fire ? 30f : 20f;
        baseTemperatureMin = TemperatureFloor;
        baseTemperatureMax = TemperatureCeiling;
        // a preview copy (the loadout screen's texts) keeps its base stats: no skill tree (Tommy, 2026-11-27)
        if (!BuildingPreview) SkillTreeManager.ApplyTo(this);
        if (!BuildingPreview) FertilizerManager.instance?.NotifyPlantPlaced(this);
        // baseSunCost is fixed above; sunCostReductionAdder only ever comes from the skill tree
        // call just above (StatType.SunCostReduction), so this always reflects it once it's run
        sunCost = Mathf.Max(0, baseSunCost - sunCostReductionAdder);
        RecomputeEffectivePathLevels();
        UpdateStats();
        health = maxHealth;
        UpdateHealthBar();
        if (!BuildingPreview) OnPlantPlaced?.Invoke(this);
    }

    // true while PlantPreview sets up a copy of a plant only to read its texts: the copy is never
    // placed, so nothing is told it was placed or removed (events, fertilizer, mulches, aims)
    public static bool BuildingPreview;

    // fires once a plant's stats are actually valid (end of LoadData, not Awake — subclasses
    // call LoadData from their own Awake, after their data-driven fields are set up). lets
    // stationary aura plants (Hellebore, Begonia, Zinnia, Calendula) react when a new plant
    // appears nearby, instead of re-scanning the whole field every tick
    public static event System.Action<Plant> OnPlantPlaced;

    // fires from OnDestroy, for ANY removal cause (death, uproot/sell, scene unload) - lets a
    // plant holding a reference to another specific plant (e.g. Carrot's Psionic Bond) clean
    // that reference up no matter how the bonded plant leaves the field
    public static event System.Action<Plant> OnPlantRemoved;

    protected int[] GetAllSortingLayerIDs()
    {
        var layers = UnityEngine.SortingLayer.layers;
        int[] ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++)
            ids[i] = layers[i].id;
        return ids;
    }

    protected virtual void OnDestroy()
    {
        WeatherManager.OnWeatherAdded   -= HandleWeatherAdded;
        WeatherManager.OnWeatherRemoved -= HandleWeatherRemoved;
        // a tooltip's copy (PlantPreview) was never placed: it only leaves the plant list
        if (BuildingPreview)
        {
            allPlants.Remove(this);
            ReleaseHitFlashMaterial();
            return;
        }
        ClearTargetHighlight();
        MulchManager.OnPlantRemoved(this);
        allPlants.Remove(this);
        // an aim this plant started (a skill target, a plant to bond, a dead tile to revive) can't be
        // confirmed for a plant that's gone: a dying or uprooted plant cancels it. aims are started
        // from the selected plant's panel, so the selected plant going cancels any aim too
        SkillTargetingManager targeting = SkillTargetingManager.instance;
        if (targeting != null)
        {
            bool selected = PlantUpgradeUI.instance != null && PlantUpgradeUI.instance.GetSelectedPlant() == this;
            if (selected) targeting.CancelAll();
            else targeting.CancelFor(this);
        }
        if (PlantUpgradeUI.instance != null && PlantUpgradeUI.instance.GetSelectedPlant() == this)
            PlantUpgradeUI.instance.HidePanel();
        ReleaseHitFlashMaterial();
        OnPlantRemoved?.Invoke(this);
    }

    // its bars over it, for the Iris to keep hers clear of
    public PlantWidget Widget => _widget;

    // true while a plant has no use for its bars, whatever else would show them (the Leaf Assassin)
    protected virtual bool WidgetHidden => false;

    // the widget over the plant. the attack and passive cooldown bars show only while it's hovered
    // or selected, like the old ones did; the widget itself shows while hovered, selected, hurt or
    // shielded, or once the skill is unlocked (PlantWidgetStyle decides the last one)
    private void UpdateWidget()
    {
        if (_widget == null) return;
        bool focused = _isSelected || _hoverHighlighted;

        // bars stack in the order they're first added
        if (PassiveBarFirst) { UpdatePassiveBar(focused); UpdateAttackBar(focused); }
        else { UpdateAttackBar(focused); UpdatePassiveBar(focused); }

        float charge = skillCooldown > 0f ? Mathf.Clamp01(1f - skillCooldownTimer / skillCooldown) : 1f;
        _widget.SetSkill(path3Unlocked, charge, skillCooldownTimer <= 0f && !SkillHeld);

        PlantWidgetStyle style = PlantWidget.Style;
        bool hurt = health < maxHealth || TotalShield > 0f;
        bool skill = path3Unlocked && style != null && style.showWhileSkillUnlocked;
        bool always = style != null && style.alwaysVisible;
        // a plant with mulches always shows its widget, so its rarity squares stay visible like
        // items in teamfight tactics (proposal: the vault only says they sit above the plant)
        bool mulched = mulches.Count > 0;
        // the temperature bar, the lowest bar, shown all the time on Hot and Cold levels (Tommy, 2026-12-10)
        bool warmth = UpdateTemperatureBar();
        _widget.SetVisible(IsAlive && !WidgetHidden && (focused || hurt || skill || always || mulched || PassiveBarAlwaysShown || warmth));
        UpdateMulchMarkers();
    }

    // the plant's place on its -10 to 40 meter, in a colour for how far past its comfort it is, with a mark at each end of
    // its comfort; only where the weather moves the meter (Hot and Cold). true while shown
    private bool UpdateTemperatureBar()
    {
        WeatherManager weather = WeatherManager.instance;
        bool show = IsAlive && weather != null && (weather.temperature == TemperatureType.Hot || weather.temperature == TemperatureType.Cold);
        if (!show)
        {
            _widget.RemoveTemperatureBar();
            return false;
        }
        float range = Mathf.Max(0.01f, temperatureMax - temperatureMin);
        PlantWidgetStyle style = PlantWidget.Style;
        Color color = style != null ? style.TemperatureColor(temperature - comfortMax, comfortMin - temperature, IsFrozenSolid) : Color.white;
        _widget.SetTemperatureBar((temperature - temperatureMin) / range, color,
            (comfortMin - temperatureMin) / range, (comfortMax - temperatureMin) / range);
        return true;
    }

    // the rarity squares by the health bar, rebuilt only when what's equipped changes
    private int _mulchMarkerKey = -1;
    private readonly List<Color> _mulchMarkerColors = new List<Color>();

    private void UpdateMulchMarkers()
    {
        int key = mulches.Count;
        foreach (MulchEffect effect in mulches)
            key = key * 4 + (effect != null ? (int)effect.Rarity + 1 : 0);
        if (key == _mulchMarkerKey) return;
        _mulchMarkerKey = key;
        _mulchMarkerColors.Clear();
        foreach (MulchEffect effect in mulches)
            if (effect != null) _mulchMarkerColors.Add(MulchTierColors.Get(effect.Rarity));
        _widget.SetMulchMarkers(_mulchMarkerColors);
    }

    private void UpdateAttackBar(bool focused)
    {
        if (focused && GetAttackBarVisible()) _widget.SetExtraBar("attack", GetAttackBarFill(), AttackBarColor);
        else _widget.RemoveExtraBar("attack");
    }

    private void UpdatePassiveBar(bool focused)
    {
        if ((focused || PassiveBarAlwaysShown) && GetPassiveBarVisible())
        {
            _widget.SetExtraBar("passive", GetPassiveBarFill(), PassiveBarColor);
            _widget.SetExtraBarOverlay("passive", GetPassiveBarSecondFill(), PassiveBarSecondColor);
        }
        else _widget.RemoveExtraBar("passive");
    }

    protected override void TickHealthWidget(bool shieldJustExpired)
    {
        if (_widget != null) _widget.SetHealth(health, maxHealth, TotalShield, shieldJustExpired);
    }

    [SerializeField] private SpriteRenderer mainRenderer;
    private bool _hoverHighlighted;

    protected override SpriteRenderer GetMainRenderer() => mainRenderer != null ? mainRenderer : base.GetMainRenderer();

    public override void SetHighlight(Color color)
    {
        bool targeting = SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsPlantTargeting;
        if (_isSelected || (_hoverHighlighted && !targeting))
            color = Color.white;
        else if (_hoverHighlighted && targeting)
            color = Color.yellow;
        base.SetHighlight(color);
    }

    public override void ClearHighlight()
    {
        if (_isSelected || _hoverHighlighted) return;
        base.ClearHighlight();
    }

    // a mulch the player hovers or drags would upgrade one this plant has (MulchInventoryUI): its outline flashes in and out
    // in the rarity's colour (Tommy, 2026-12-30: "it's not super obvious, make the highlight flash in and out"). pulse goes
    // 1 to 0 and back. a selected or hovered plant's white outline goes to the colour and back instead of away (Claude's
    // pick); it used to stay plain white, so it showed nothing at all
    public virtual void ShowMerge(Color color, float pulse)
    {
        if (_isSelected || _hoverHighlighted) color = Color.Lerp(Color.white, color, pulse);
        else color.a = pulse;
        base.SetHighlight(color);
    }

    public void EndMerge()
    {
        if (_isSelected || _hoverHighlighted) SetHighlight(Color.white);
        else ClearHighlight();
    }

    // takes its outline off though it is selected or hovered (the Leaf Assassin while he is hard to see)
    protected void DropHighlight() => base.ClearHighlight();

    // every targeting plant (UsesTargeting == true) overrides this with whatever it would
    // currently pick as its target, purely for display - a read-only query, no side effects, so
    // it's safe to poll every frame while this plant is selected. returning null (the default)
    // simply shows no target highlight, so a plant with no meaningful "current single target"
    // concept (e.g. an AoE-only attacker) doesn't need to override it at all
    protected virtual GameObject GetHighlightTarget() => null;

    // > 0 shows a copy of this plant's own range-circle indicator stuck to its currently
    // highlighted target instead of (or alongside) one centered on the plant itself (the Leaf Ranger's
    // Leaping Arrows stuck their bounce radius on it). most plants don't need this (their own range circle already covers
    // what they need to show), so the default is "don't show one". takes the target itself since
    // a flat/ground-plane radius may need to depend on how high that specific target is flying
    protected virtual float GetTargetRangeIndicatorRadius(Insect target) => -1f;

    // the insect outlined while this plant is selected, the one it would attack now, and the outline's colour: red, the
    // Poison Shroom's purple (Tommy, 2026-12-25). all asked every frame, so a plant that aims its skill at one insect can
    // outline that one instead for as long as it aims (his Mind Control)
    protected virtual bool ShowsTargetHighlight => _isSelected;

    protected virtual Insect GetHighlightInsect()
    {
        GameObject target = GetHighlightTarget();
        return target != null ? target.GetComponent<Insect>() : null;
    }

    protected virtual Color GetTargetHighlightColor(Insect target) => Color.red;

    // as thick as a plant's own outline however small the insect (Entity.SetBoldHighlight), for a colour that needs it
    protected virtual bool BoldTargetHighlight => false;

    private Insect _highlightedTarget;
    private Transform _targetRangeIndicator;

    private void UpdateTargetHighlight()
    {
        if (!UsesTargeting) return;

        Insect desired = null;
        if (ShowsTargetHighlight)
        {
            Insect candidate = GetHighlightInsect();
            if (candidate != null && candidate.IsAlive) desired = candidate;
        }

        if (_highlightedTarget != desired)
        {
            if (_highlightedTarget != null) _highlightedTarget.ClearHighlight();
            _highlightedTarget = desired;

            if (_targetRangeIndicator != null)
            {
                Destroy(_targetRangeIndicator.gameObject);
                _targetRangeIndicator = null;
            }
            if (desired != null && circleRadius != null && GetTargetRangeIndicatorRadius(desired) > 0f)
            {
                _targetRangeIndicator = Instantiate(circleRadius, desired.transform);
                _targetRangeIndicator.name = "TargetRangeIndicator";
                // the copy would carry this plant's red line of sight area along (a still picture of it)
                Transform copiedShade = _targetRangeIndicator.Find("SightShade");
                if (copiedShade != null) Destroy(copiedShade.gameObject);
                _targetRangeIndicator.localPosition = Vector3.zero;
                SpriteRenderer sr = _targetRangeIndicator.GetComponentInChildren<SpriteRenderer>();
                if (sr != null) sr.color = new Color(0f, 1f, 0f, (_circleOwnAlpha >= 0f ? _circleOwnAlpha : sr.color.a) * 0.6f);
                _targetRangeIndicator.gameObject.SetActive(true);
            }
        }
        // every frame, not only as the target changes: its colour can change, and another plant's outline on the same insect
        // can end (one whose skill was aimed over it)
        if (desired != null)
        {
            Color colour = GetTargetHighlightColor(desired);
            if (BoldTargetHighlight) desired.SetBoldHighlight(colour);
            else desired.SetHighlight(colour);
        }

        // keeps the indicator's size current even while the same target stays highlighted - e.g.
        // a level bought mid-selection can change it
        if (_targetRangeIndicator != null && _highlightedTarget != null)
        {
            float radius = GetTargetRangeIndicatorRadius(_highlightedTarget);
            _targetRangeIndicator.localScale = new Vector3(radius * 2f, radius * 2f, 1f);
        }
    }

    private void ClearTargetHighlight()
    {
        if (_highlightedTarget != null)
        {
            _highlightedTarget.ClearHighlight();
            _highlightedTarget = null;
        }
        if (_targetRangeIndicator != null)
        {
            Destroy(_targetRangeIndicator.gameObject);
            _targetRangeIndicator = null;
        }
    }

    // generic left/right facing for every targeting plant: mirrors GetMainRenderer()'s sprite
    // via flipX toward whatever GetHighlightTarget() currently resolves to, so no separate
    // left/right art is needed. convention: a plant's unflipped art faces LEFT by default, and
    // flipX mirrors it to face right - holds its last facing (no snap to default) when there's
    // no current target, so it doesn't flicker when insects momentarily clear out of range
    // dead zone: the target has to be at least this far to one side before the plant turns, so an
    // insect almost straight above or below it (a melee plant's attacker) can wobble across its
    // middle without flipping it left and right every few frames. 0.15 units is about 5 tile pixels
    private const float FacingFlipThreshold = 0.15f;

    // idle look around: a plant with nothing to face and nothing going on (not stunned,
    // channeling, winding up an attack or playing a skill animation) turns the other way every
    // 4 to 6 seconds, picked at random each time, so it reads as alive. the clock restarts
    // whenever it has a target again
    private const float IdleTurnMinInterval = 4f;
    private const float IdleTurnMaxInterval = 6f;
    private float _idleTurnTimer = -1f;

    // the target it faces is picked again every FacingRetargetInterval, or at once when that target
    // dies or goes: the pick runs the plant's whole target search (every insect, with its range,
    // night and flight checks), which ran every frame on every plant just to turn the sprite. the
    // sprite still follows the picked target every frame, and attacks do their own fresh search
    private const float FacingRetargetInterval = 0.15f;
    private GameObject _facingTarget;
    private Insect _facingInsect;
    private float _facingRetargetTimer;

    private GameObject FacingTarget()
    {
        if (!UsesTargeting) return null;
        _facingRetargetTimer -= Time.deltaTime;
        bool lost = !ReferenceEquals(_facingTarget, null)
            && (_facingTarget == null || !_facingTarget.activeInHierarchy || (_facingInsect != null && !_facingInsect.IsAlive));
        if (lost || _facingRetargetTimer <= 0f)
        {
            _facingRetargetTimer = FacingRetargetInterval;
            _facingTarget = GetHighlightTarget();
            _facingInsect = _facingTarget != null ? _facingTarget.GetComponent<Insect>() : null;
        }
        return _facingTarget;
    }

    private void UpdateFacingFlip()
    {
        GameObject targetObj = FacingTarget();
        if (targetObj == null)
        {
            UpdateIdleTurn();
            return;
        }
        _idleTurnTimer = -1f;
        TurnToward(targetObj, _facingInsect);
    }

    private void TurnToward(GameObject targetObj, Insect insect)
    {
        Vector2 targetPos = insect != null ? insect.GetApproachPoint(transform.position) : (Vector2)targetObj.transform.position;
        float dx = targetPos.x - transform.position.x;
        if (Mathf.Abs(dx) < FacingFlipThreshold) return;

        SpriteRenderer sr = GetMainRenderer();
        if (sr != null) sr.flipX = dx > 0f;
    }

    // the safety net for the facing delay (Tommy, 2026-11-23): whatever a plant actually attacks, it
    // faces at once and keeps facing until its next pick, even when the last 0.15 s pick chose
    // something else or nothing. every attack path calls this with its target
    protected void FaceAttackTarget(GameObject target)
    {
        if (target == null || !UsesTargeting) return;
        _facingTarget = target;
        _facingInsect = target.GetComponent<Insect>();
        _facingRetargetTimer = FacingRetargetInterval;
        _idleTurnTimer = -1f;
        TurnToward(target, _facingInsect);
    }

    // true while a move of the plant's own holds its body (the Snowdrop's, which its script plays itself)
    protected virtual bool BodyBusy => false;

    private void UpdateIdleTurn()
    {
        bool busy = IsStunned || IsChanneling || _attackWindupRoutine != null || Time.time < _bodyInterruptUntil || BodyBusy;
        if (busy) return;

        if (_idleTurnTimer < 0f) _idleTurnTimer = Random.Range(IdleTurnMinInterval, IdleTurnMaxInterval);
        _idleTurnTimer -= Time.deltaTime;
        if (_idleTurnTimer > 0f) return;

        SpriteRenderer sr = GetMainRenderer();
        if (sr != null) sr.flipX = !sr.flipX;
        _idleTurnTimer = Random.Range(IdleTurnMinInterval, IdleTurnMaxInterval);
    }

    // lets another plant show/hide THIS plant's own range circle (e.g. Carrot highlighting its
    // Soil Bond target while Carrot itself is selected) without marking this plant as selected -
    // Select()/Deselect() are reserved for this plant's own actual selection state
    // seenFrom: a plant that targets through this range with its own eyes, so the red part of the circle is what it can't
    // see from where it stands (a max level Snowdrop's bond, Tommy, 2026-12-06); null, this plant's own
    public void ShowExternalRangeCircle(bool show, Plant seenFrom = null)
    {
        _sightFrom = show ? seenFrom : null;
        if (ShowRangeCircle && circleRadius != null)
            circleRadius.gameObject.SetActive(show);
    }

    private Plant _sightFrom;

    protected override void Start()
    {
        base.Start();
        GetMainRenderer();
        // the widget measures this plant's own sprite to sit just above it, not at one fixed height
        if (_widget != null)
            _widget.FollowSpriteTop(GetMainRenderer(), data != null ? data.widgetHeightOffset : 0);

        JoinWeather();

        if (ShowRangeCircle && circleRadius != null)
        {
            // its circles stay over the tree tops when it stands behind them (the dark one is a copy of this one)
            SortOnItsOwn(circleRadius);
            circleRadius.gameObject.SetActive(false);
            SpriteRenderer circleSprite = circleRadius.GetComponentInChildren<SpriteRenderer>(true);
            // drawn per pixel, crisp at any range (Tommy, 2026-12-24); the dark circle and the target indicator are copies of it
            RangeCircleLook.UseDisc(circleSprite);
            if (circleSprite != null)
            {
                _circleOwnAlpha = circleSprite.color.a;
                if (RangeCircleAlpha >= 0f)
                {
                    Color c = circleSprite.color;
                    c.a = RangeCircleAlpha;
                    circleSprite.color = c;
                }
            }
            if (!ShowDarkCircle) return;
            darkCircleRadius = Instantiate(circleRadius, circleRadius.parent);
            darkCircleRadius.name = "DarkCircleRadius";
            SpriteRenderer sr = darkCircleRadius.GetComponentInChildren<SpriteRenderer>();
            if (sr != null) sr.color = new Color(1f, 0.85f, 0f, sr.color.a);
            darkCircleRadius.gameObject.SetActive(false);
        }
    }

    // subscribe to weather changes and apply all currently active weather effects: as it starts, or already as it is revived, so
    // the bonus Passive level the weather gives counts as its levels are put back on it (RevivePlant)
    private bool _inWeather;

    private void JoinWeather()
    {
        if (_inWeather) return;
        _inWeather = true;
        WeatherManager.OnWeatherAdded   += HandleWeatherAdded;
        WeatherManager.OnWeatherRemoved += HandleWeatherRemoved;
        if (WeatherManager.instance == null) return;
        foreach (WeatherEntry entry in WeatherManager.instance.GetActiveWeather())
            ApplyWeatherEffect(entry.type, entry.intensity);
    }

    private void HandleWeatherAdded(WeatherType type, int intensity)
    {
        // remove any existing effect for this type first (intensity may have changed)
        RemoveWeatherEffect(type);
        ApplyWeatherEffect(type, intensity);
    }

    private void HandleWeatherRemoved(WeatherType type)
    {
        RemoveWeatherEffect(type);
    }

    private void ApplyWeatherEffect(WeatherType w, int intensity)
    {
        switch (w)
        {
            case WeatherType.Sunny:      ApplyEffect(new SunlightExposedEffect(this, this, intensity)); break;
            case WeatherType.Rain:       ApplyEffect(new RainExposedEffect(this, this, intensity));     break;
            case WeatherType.Snow:       ApplyEffect(new SnowExposedEffect(this, this, intensity));    break;
            case WeatherType.Underwater: ApplyEffect(new SubmergedEffect(this, this, intensity));      break;
            case WeatherType.Sandstorm:  ApplyEffect(new SandstormExposedEffect(this, this, intensity)); break;
        }
    }

    private void RemoveWeatherEffect(WeatherType w)
    {
        switch (w)
        {
            case WeatherType.Sunny:      RemoveEffect<SunlightExposedEffect>(); break;
            case WeatherType.Rain:       RemoveEffect<RainExposedEffect>();     break;
            case WeatherType.Snow:       RemoveEffect<SnowExposedEffect>();    break;
            case WeatherType.Underwater: RemoveEffect<SubmergedEffect>();      break;
            case WeatherType.Sandstorm:  RemoveEffect<SandstormExposedEffect>(); break;
        }
    }

    protected override void OnHover()
    {
        if (ShowRangeCircle && circleRadius != null)
            circleRadius.gameObject.SetActive(true);
        if (darkCircleRadius != null && DarknessManager.instance != null && DarknessManager.instance.isDark)
            darkCircleRadius.gameObject.SetActive(true);
        _hoverHighlighted = true;
        SetHighlight(Color.white);
    }

    // a mulch carried over the plant (a bag slot or a ground drop being dragged, MulchInventoryUI) shows it hovered, exactly
    // as the bare pointer does: outline, range circle, widget (Tommy, 2026-11-29). it stays hovered while either holds
    private bool _carryHovered;

    public void SetCarryHover(bool on)
    {
        if (_carryHovered == on) return;
        _carryHovered = on;
        if (on) OnHover();
        else if (!IsMouseOver) OnHoverExit();
    }

    protected override void OnHoverExit()
    {
        if (_carryHovered) return;
        _hoverHighlighted = false;
        ClearHighlight();
        if (_isSelected) return;
        if (ShowRangeCircle && circleRadius != null)
            circleRadius.gameObject.SetActive(false);
        if (darkCircleRadius != null)
            darkCircleRadius.gameObject.SetActive(false);
        RefreshHealthBarVisibility();
    }

    public void Select()
    {
        _isSelected = true;
        SetHighlight(Color.white);
        if (ShowRangeCircle && circleRadius != null)
            circleRadius.gameObject.SetActive(true);
        if (darkCircleRadius != null && DarknessManager.instance != null && DarknessManager.instance.isDark)
            darkCircleRadius.gameObject.SetActive(true);
    }

    public void Deselect()
    {
        _isSelected = false;
        ClearHighlight();
        ClearTargetHighlight();
        if (ShowRangeCircle && circleRadius != null)
            circleRadius.gameObject.SetActive(false);
        if (darkCircleRadius != null)
            darkCircleRadius.gameObject.SetActive(false);
        RefreshHealthBarVisibility();
    }

    protected override void Update()
    {
        base.Update();
        RecomputeEffectivePathLevels();
        UpdateTargetHighlight();
        UpdateFacingFlip();
        UpdateSightShade();

        if (_light2D != null)
        {
            if (lightEmissionRange != _lastLightEmissionRange)
            {
                if (lightEmissionRange > 0f && _lastLightEmissionRange <= 0f)
                {
                    // turning on from fully off: pop the radius out, then fade intensity up from black
                    _light2D.pointLightOuterRadius = lightEmissionRange;
                    _light2D.pointLightInnerRadius = ComputeLightInnerRadius(lightEmissionRange);
                    _lightFader?.FadeIn(1f);
                }
                else if (lightEmissionRange <= 0f)
                {
                    // turning off: fade the light out in place, radius stays as-is
                    _lightFader?.FadeOut(1f);
                }
                else
                {
                    // already lit and resizing (e.g. Floral Glow changing an already-illuminated
                    // plant's range): fade the old radius out, swap it, fade the new one back in
                    _lightFader?.CrossFadeTo(lightEmissionRange, ComputeLightInnerRadius(lightEmissionRange));
                }

                _lastLightEmissionRange = lightEmissionRange;
            }
        }

        if (passiveCooldownTimer > 0)
            passiveCooldownTimer -= Time.deltaTime;
        if (skillCooldownTimer > 0)
            skillCooldownTimer -= Time.deltaTime * skillChargeRate;
        if (transplantCooldownTimer > 0)
            transplantCooldownTimer -= Time.deltaTime;

        TickAside();
        UpdateWidget();

        if (_hoverHighlighted)
            SetHighlight(Color.white);

        UpdateTemperature();
        UpdateAir();
    }

    private float airDamageTimer;
    private int airDamageTicks;   // consecutive ticks spent at 0 Air, resets on recovery

    // Oxygen equivalent of Heal(): scales by this plant's own Respiration internally, and
    // returns the (Respiration-scaled) amount actually provided, so callers that track
    // cumulative Oxygen handed out (e.g. Kelp's Sun production) can accumulate the real total
    public float ReplenishOxygen(float amount)
    {
        float scaled = amount * (1f + respiration);
        air = Mathf.Min(air + scaled, 100f);
        return scaled;
    }

    // mirrors UpdateTemperature: only relevant while actually Submerged (Underwater weather).
    // an active IRespirationEffect flips depletion into regeneration at that effect's own rate,
    // instead of just slowing the drain the way Respiration (the resistance stat) does
    private void UpdateAir()
    {
        if (!HasEffect<SubmergedEffect>()) return;

        IRespirationEffect bestRespiration = null;
        foreach (StatusEffect e in activeEffects)
        {
            if (e is IRespirationEffect r && (bestRespiration == null || r.RespirationRegenPerSecond > bestRespiration.RespirationRegenPerSecond))
                bestRespiration = r;
        }

        bool inAirBubble = occupiedTile != null && occupiedTile.isAirBubble;

        if (bestRespiration != null)
        {
            // the Respiration stat also boosts regen while an IRespirationEffect is active,
            // not just the depletion mitigation
            float regen = bestRespiration.RespirationRegenPerSecond * (1f + respiration) * Time.deltaTime;
            air = Mathf.Min(air + regen, 100f);
            bestRespiration.OnOxygenGranted(regen);
        }
        else if (!inAirBubble)
            air = Mathf.Max(air - 10f * Mathf.Max(0f, 1f - respiration) * Time.deltaTime, 0f);

        // same ramping rate/formula as running out of comfort on temperature, just Wind True damage
        if (air <= 0f)
        {
            airDamageTimer += Time.deltaTime;
            if (airDamageTimer >= 2f)
            {
                airDamageTimer = 0f;
                airDamageTicks++;
                float dmg = maxHealth * 0.03f * 2f + maxHealth * TemperatureDamageRampPerTick * (airDamageTicks - 1);
                float taken = SourcelessDamage(dmg, DamageType.True, ElementalType.Wind, temperatureDamageTags);
                Damage(dmg, DamageType.True, ElementalType.Wind, temperatureDamageTags);
                DamageIndicator.Spawn(GetIndicatorPosition(), taken, ElementalType.Wind, false);
            }
        }
        else
        {
            airDamageTimer = 0f;
            airDamageTicks = 0;
        }
    }

    // running out of Air's damage (UpdateAir): 6% Max Health every 2 s, 2% more each tick
    private static readonly DamageTag[] temperatureDamageTags = { DamageTag.Weather };
    private const float TemperatureDamageRampPerTick = 0.02f;  // +2% max health damage per tick

    private void UpdateTemperature()
    {
        if (WeatherManager.instance != null)
        {
            switch (WeatherManager.instance.temperature)
            {
                case TemperatureType.Hot:
                    bool rainCoolsHeat = WeatherManager.instance.GetIntensity(WeatherType.Rain) >= 5
                                      || WeatherManager.instance.GetIntensity(WeatherType.Snow) >= 5;
                    if (rainCoolsHeat)
                        temperature = Mathf.Max(temperature - 1f * Time.deltaTime, comfortMin);
                    else
                        // Heat Resistance only slows the heat-driven rise, not the recovery above
                        temperature += 1f * Mathf.Max(0f, 1f - heatResistance) * Time.deltaTime;
                    break;
                case TemperatureType.Cold:
                    bool sunWarmsFreeze = WeatherManager.instance.GetIntensity(WeatherType.Sunny) >= 5;
                    if (sunWarmsFreeze)
                        temperature = Mathf.Min(temperature + 1f * Time.deltaTime, comfortMax);
                    else
                        // Cold Resistance only slows the cold-driven drop, not the recovery above
                        temperature -= 1f * Mathf.Max(0f, 1f - coldResistance) * Time.deltaTime;
                    break;
                default:
                    // Warm/Normal/Chill aren't extreme enough to drive Temperature at all: force it
                    // back into Comfort instead of leaving it stuck wherever a prior Hot/Cold left it
                    temperature = Mathf.Clamp(temperature, comfortMin, comfortMax);
                    break;
            }
        }
        temperature = Mathf.Clamp(temperature, temperatureMin, temperatureMax);

        // on or next to water on a Hot level a plant is Hydrated, +50% Heat Resistance (Tommy, 2026-12-10: in place of
        // water holding it at 10). an aloe vera's puddle gives its own effect instead (AloeGellifiedEffect, 2026-12-11)
        bool hydrated = WeatherManager.instance != null && WeatherManager.instance.temperature == TemperatureType.Hot
            && occupiedTile != null && (occupiedTile.tileType == TileType.Water || occupiedTile.isWaterAdjacent);
        if (hydrated != HasEffect<HydratedEffect>())
        {
            if (hydrated) ApplyEffect(new HydratedEffect(this));
            else RemoveEffect<HydratedEffect>();
        }

        if (WeatherManager.instance != null && WeatherManager.instance.temperature == TemperatureType.Cold
            && occupiedTile != null && (occupiedTile.isHeatSource || occupiedTile.isHeatAdjacent))
            temperature = Mathf.Max(temperature, 10f);

        // past comfort (Tommy, 2026-12-10, GD - Temperature Rework Prompt): no ramping damage any more, but Overheated above
        // it and Frostbitten below it, both scaled by how far past, full at 20 degrees
        ClimateEffect<OverheatedEffect>(temperature - comfortMax, () => new OverheatedEffect(this));
        ClimateEffect<FrostbittenEffect>(comfortMin - temperature, () => new FrostbittenEffect(this));

        // frozen solid at the bottom of the meter, thawed only above 0 (Tommy, 2026-12-10); the meter still drifts
        bool frozen = IsFrozenSolid;
        // a skill's body animation keeps the body for as long after the thaw as it had left
        if (frozen && _bodyInterruptUntil > Time.time) _bodyInterruptUntil += Time.deltaTime;
        if (!frozen && temperature <= temperatureMin + 0.0001f) ApplyEffect(new FrozenSolidEffect(this));
        else if (frozen && temperature > FrozenSolidEffect.ThawAbove) RemoveEffect<FrozenSolidEffect>();
    }

    public bool IsFrozenSolid => HasEffect<FrozenSolidEffect>();

    // a timed step that waits with the plant while it is Frozen Solid (Tommy, 2026-12-10: a frozen plant is paused, not
    // cancelled, so an attack in progress finishes on thaw): counts only the time it isn't frozen
    protected IEnumerator WaitUnfrozen(float seconds)
    {
        for (float t = 0f; t < seconds;)
        {
            yield return null;
            if (!IsFrozenSolid) t += Time.deltaTime;
        }
    }

    // on while the plant is past its comfort (degreesPast above 0), told every frame how far past, off back inside
    private void ClimateEffect<T>(float degreesPast, System.Func<T> make) where T : ClimateEffect
    {
        T effect = GetEffect<T>();
        if (degreesPast <= 0f)
        {
            if (effect != null) RemoveEffect<T>();
            return;
        }
        if (effect == null)
        {
            ApplyEffect(make());
            effect = GetEffect<T>();
            if (effect == null) return;
        }
        effect.SetDegreesPast(degreesPast);
    }

    public virtual void ActivateSkill() {}

    // an echo seed repeating one of this plant's attacks: the on hit effects that aren't debuffs
    // (waterlily's splash) happen again. the mulch repeats the debuffs itself. target can be dead or
    // gone by now, groundPoint and aimPoint are where it was when the attack hit
    public virtual void RepeatOnHitEffects(Insect target, Vector3 groundPoint, Vector3 aimPoint) {}

    // every manual caller (UI button/hotkey) should call TriggerSkill instead of ActivateSkill()
    // directly, so the skill sound plays uniformly regardless of which plant/path triggers it -
    // ActivateSkill() itself stays the per-plant override point for the actual skill behaviour.
    // auto cast plays the same sound itself before its plan's cast (TryAutoCast)
    // this plant's numbers this level (the info panel's Stats window)
    public PlantStats Stats { get; private set; }

    public void TriggerSkill()
    {
        if (data != null && !PlaysSkillSoundOnCast) SfxPlayer.Play(data.skillSound, transform.position);
        ActivateSkill();
    }

    // a plant whose skill is aimed first plays its skill sound itself when the skill goes off (Tommy, 2026-12-11: the
    // aloe vera's wave), not when the button is pressed and the aim begins
    protected virtual bool PlaysSkillSoundOnCast => false;

    private void RecomputeEffectivePathLevels()
    {
        effectivePath1Level = path1Level + path1LevelAdder;
        effectivePath2Level = path2Level + path2LevelAdder + GetWeatherPath2Bonus();
        effectivePath3Level = path3Level + path3LevelAdder;
    }

    private int GetWeatherPath2Bonus()
    {
        if (elementalType == ElementalType.Fire && HasEffect<SunlightExposedEffect>())
            return 1;

        if (elementalType == ElementalType.Water)
        {
            bool onWater = occupiedTile != null && (occupiedTile.tileType == TileType.Water || occupiedTile.isWaterAdjacent);
            if (onWater || HasEffect<RainExposedEffect>() || HasEffect<SubmergedEffect>()) return 1;
        }

        if (elementalType == ElementalType.Grass && occupiedTile != null && occupiedTile.tileType == TileType.Grass)
            return 1;

        if (elementalType == ElementalType.Wind && occupiedTile != null && occupiedTile.isHighground)
            return 1;

        if (elementalType == ElementalType.Ice && HasEffect<SnowExposedEffect>())
            return 1;

        // moonlight: dark enough for night to matter, but not the deeper pitch-black state -
        // rain clouds block the moon out, so this doesn't count while it's raining
        if (elementalType == ElementalType.Poison && DarknessManager.instance != null
            && DarknessManager.instance.isDark && !DarknessManager.instance.pitchBlack
            && (WeatherManager.instance == null || !WeatherManager.instance.HasWeather(WeatherType.Rain)))
            return 1;

        return 0;
    }

    public void Uproot()
    {
        float refundRate = GameManager.instance.currentWave == 0 ? 1f : 0.5f;
        GameManager.instance.SunCount += (int)(totalSunSpent * refundRate);
        Debug.Log("Uprooted " + GetName() + " and refunded " + (int)(totalSunSpent * refundRate));
        GameManager.instance.UpdateSun();
        // bargain seeds gives its discount back when the plant that had it is uprooted for all its cost
        FertilizerManager.instance?.NotifyPlantUprooted(this, refundRate >= 1f);
        BankExp();
        if (data.plantName == "AcornKnight" && occupiedTile.tileType == TileType.Dirt)
            TutorialManager.instance?.NotifyEvent(TutorialEvents.UprootAcornKnightFromDirt);
        // need some sound effects eventually
        LeaveTile();
        PlantSelector.instance.SetUprootMode(false);
        PlantUpgradeUI.instance.HidePanel();
        DetachAndFadeLight();
        Destroy(gameObject);
    }

    // Transplant mulch: moves this exact instance (same stats/levels/active effects) onto a new
    // tile, free of charge - unlike Uproot, nothing is destroyed or refunded. Tile.OnMouseDown
    // already validated destination.tileType against allowedTiles and that it's unoccupied before
    // calling this, same checks placement itself uses
    // the Leaf Assassin runs there instead (his own TriggerTransplant)
    public virtual void TriggerTransplant(Tile destination)
    {
        if (!TransplantReady || occupiedTile == null || destination == null || destination == occupiedTile) return;

        LeaveTile();

        // same as a fresh placement onto a tile that held a ghost - it can no longer be revived (its exp is kept)
        DiscardDeadRecord(destination);

        transform.position = destination.transform.position;
        TakeTile(destination);
        ApplyHighgroundBonus(destination.isHighground);
        SortUnderTrees();
        SitInPot();
        SetGroundShadow();

        transplantCooldownTimer = TransplantFertilizerEffect.CooldownSeconds;
    }

    // the part of a whole exp still owed to it by a level that pays more a kill (Insect.PaidInLevel)
    [System.NonSerialized] public float killExpLeftOver;

    public void GainExp(int amount)
    {
        int gained = (int)(amount * (1 + expBoost));
        exp += gained;
        if (Stats != null) Stats.expGained += gained;
    }

    // exp banked mid-level (via Uproot, or a level ending) but not yet committed to the
    // persistent save - only CommitPendingExpToSave() (a won level) and CommitLostLevelExp() (a lost
    // one) write this into saveData
    private static readonly Dictionary<string, int> pendingLevelExp = new Dictionary<string, int>();

    // clears any exp left over from a previous attempt at this level (e.g. after a game over and
    // retry) - called once per level load, see ProceduralLevel.Start
    public static void ResetPendingExpForNewLevel() => pendingLevelExp.Clear();

    // the exp a plant type has earned this level so far, banked or still on its plants (wisdom
    // leaf's tooltip). wisdom leaf itself is only added at level end
    public static int LevelExpSoFar(string plantName)
    {
        pendingLevelExp.TryGetValue(plantName, out int total);
        foreach (Plant plant in allPlants)
            if (plant != null && plant.data != null && plant.data.plantName == plantName) total += plant.exp;
        // and on its ghosts, waiting to be revived
        foreach (var kvp in Tile.allTiles)
            total += RecordExp(kvp.Value.deadPlant, plantName) + RecordExp(kvp.Value.deadSharer, plantName);
        return total;
    }

    private static int RecordExp(DeadPlantRecord record, string plantName)
    {
        if (record == null || record.exp <= 0 || record.prefab == null) return 0;
        Plant kind = record.prefab.GetComponent<Plant>();
        return kind != null && kind.data != null && kind.data.plantName == plantName ? record.exp : 0;
    }

    // banks this plant's session exp into pendingLevelExp, staged until the level is actually won
    private void BankExp()
    {
        if (exp <= 0 || data == null) return;
        pendingLevelExp.TryGetValue(data.plantName, out int current);
        pendingLevelExp[data.plantName] = current + exp;
        exp = 0;
    }

    // one plant type's exp for a won level (Tommy, 2026-11-29, GD - End Screens Prompt): what it earned (base), the Garden
    // Health bonus (base x the garden's share: +100% at 180 or more since 2026-12-09, none under it), the First Clear bonus
    // (base x FirstClearExpShare the first time this plant wins the level) and the Wisdom Leaf bonus (base x every wisdom leaf on
    // its living plants, added together). the Victory screen shows each part
    public class ExpGain
    {
        public string plantName;
        public int baseExp;
        public int healthBonus;
        public int wisdomBonus;
        public float wisdomShare;
        public int firstClearBonus;
        public int Total => Mathf.Max(0, baseExp + healthBonus + firstClearBonus + wisdomBonus);
    }

    // the first time a plant wins a level its exp gets this share of it on top (Tommy, 2026-12-03: "+100% First Clear",
    // so farming exp is still possible, but less encouraged; 2026-12-06: the plant's first win there, not the player's)
    public const float FirstClearExpShare = 1f;

    // exp only ever becomes real (persistent) here, at a level's end (see ProceduralLevel.RunWaves and LoseLevel). the
    // bonuses are worked out once here, at level end, since exp is a whole number and a small percent per kill would
    // round away. firstClearFor says, by plant name, which plants are winning the level for the first time
    public static List<ExpGain> CommitPendingExpToSave(float gardenHealthShare, System.Func<string, bool> firstClearFor) =>
        CommitPending(baseExp => Mathf.RoundToInt(baseExp * gardenHealthShare), firstClearFor, true, "Level complete", "garden health");

    // a lost level: its plants keep all the exp they earned (Tommy, 2026-12-30: "remove the exp penalty when losing a
    // level"; 25% of it before) and the Wisdom Leaf bonus on it, with no Garden Health or First Clear part. save false (a
    // test level) works it out without saving
    public static List<ExpGain> CommitLostLevelExp(bool save) =>
        CommitPending(baseExp => 0, null, save, "Level lost", "garden health");

    private static List<ExpGain> CommitPending(System.Func<int, int> firstBonus, System.Func<string, bool> firstClearFor, bool save, string what, string bonusName)
    {
        Debug.Log($"[Exp] {what} - total exp gained per plant this level ({pendingLevelExp.Count} plant type(s)):");
        List<ExpGain> gains = new List<ExpGain>();
        foreach (var kvp in pendingLevelExp)
        {
            float wisdom = MulchManager.WisdomBonusFor(kvp.Key);
            ExpGain gain = new ExpGain
            {
                plantName = kvp.Key,
                baseExp = kvp.Value,
                healthBonus = firstBonus(kvp.Value),
                wisdomBonus = Mathf.RoundToInt(kvp.Value * wisdom),
                firstClearBonus = firstClearFor != null && firstClearFor(kvp.Key) ? Mathf.RoundToInt(kvp.Value * FirstClearExpShare) : 0,
                wisdomShare = wisdom,
            };
            gains.Add(gain);
            Debug.Log($"[Exp]   {kvp.Key}: {gain.baseExp} exp, {bonusName} {gain.healthBonus:+0;-0;0}, first clear {gain.firstClearBonus:+0;-0;0}, wisdom leaf {gain.wisdomBonus:+0;-0;0} = {gain.Total}");
        }

        if (save && SaveManager.instance != null)
            foreach (ExpGain gain in gains)
                SaveManager.instance.saveData.AddPlantExp(gain.plantName, gain.Total);
        pendingLevelExp.Clear();
        return gains;
    }

    // called once from ProceduralLevel when a level ends, won or lost, so plants that survive to the
    // end still bank their exp (Uproot banks it individually, see Uproot() above). also sweeps
    // dead-but-not-yet-revived ghosts' stored exp, since Kill() deliberately leaves it on the
    // DeadPlantRecord (in case of revival) rather than banking it immediately
    public static void BankAllExpForLevelEnd()
    {
        foreach (Plant plant in new List<Plant>(allPlants))
            plant?.BankExp();

        foreach (var kvp in Tile.allTiles)
        {
            BankRecordExp(kvp.Value.deadPlant);
            BankRecordExp(kvp.Value.deadSharer);
        }
    }

    public virtual void OnPath1Upgrade(int level) {}
    public virtual void OnPath2Upgrade(int level) {}
    public virtual void OnPath3Unlock() {}
    public virtual void OnPath3Upgrade(int level) {}

    // UPGRADE COSTS
    // per level cap set by ProceduralLevel from LevelConfig, default 5
    public static int pathLevelCap = 5;
    // absolute cap, max level bonuses always require this regardless of the level cap
    public const int absoluteLevelCap = 5;

    public bool IsPath1Maxed => path1Level >= absoluteLevelCap;
    public bool IsPath2Maxed => path2Level >= absoluteLevelCap;
    public bool IsPath3Maxed => path3Level >= absoluteLevelCap;

    // upgrade cost scales with the plant's own suncost so premium plants cost
    // proportionally more to scale. base is the first level price as a fraction
    // of buy cost, step is the exponential multiplier/Lvl.
    const float upgradeBaseFactor = 0.25f;
    const float upgradeStepFactor = 2.1f;
    const float skillBaseFactor   = 0.5f;

    // FertilizerManager.UpgradeCostMultiplier is market day's discount, so the shown and charged cost
    // both include it
    int PathCost(int level, float baseFactor) =>
        Mathf.RoundToInt(sunCost * baseFactor * Mathf.Pow(upgradeStepFactor, level) * Mathf.Max(0f, FertilizerManager.UpgradeCostMultiplier));

    public int GetPath1Cost() => PathCost(path1Level, upgradeBaseFactor);
    public int GetPath2Cost() => PathCost(path2Level, upgradeBaseFactor);
    public int GetPath3Cost() => PathCost(path3Level, skillBaseFactor);

    public bool UpgradePath1()
    {
        if (path1Level >= pathLevelCap) return false;
        if (!GameManager.instance.SpendSun(GetPath1Cost())) return false;
        totalSunSpent += GetPath1Cost();
        path1Level++;
        effectivePath1Level = path1Level + path1LevelAdder;
        OnPath1Upgrade(effectivePath1Level);
        return true;
    }

    public bool UpgradePath2()
    {
        if (path2Level >= pathLevelCap) return false;
        if (!GameManager.instance.SpendSun(GetPath2Cost())) return false;
        totalSunSpent += GetPath2Cost();
        path2Level++;
        effectivePath2Level = path2Level + path2LevelAdder + GetWeatherPath2Bonus();
        OnPath2Upgrade(effectivePath2Level);
        return true;
    }

    public bool UnlockPath3()
    {
        if (path3Unlocked) return false;
        if (!GameManager.instance.SpendSun(GetPath3Cost())) return false;
        totalSunSpent += GetPath3Cost();
        path3Unlocked = true;
        OnPath3Unlock();
        return true;
    }

    public bool UpgradePath3()
    {
        if (!path3Unlocked) return false;
        if (path3Level >= pathLevelCap) return false;
        if (!GameManager.instance.SpendSun(GetPath3Cost())) return false;
        totalSunSpent += GetPath3Cost();
        path3Level++;
        effectivePath3Level = path3Level + path3LevelAdder;
        OnPath3Upgrade(effectivePath3Level);
        return true;
    }

    // grants one free level of every path (unlocking Path3 if needed) without spending sun or
    // touching totalSunSpent - used by skill tree "instant" capstone nodes. call at most once per
    // plant instance (from Awake, before UpdateStats), since it directly increments the level
    // counters rather than going through the sun-spending Upgrade methods above
    public void GrantFreePathLevels()
    {
        if (path1Level < pathLevelCap)
        {
            path1Level++;
            effectivePath1Level = path1Level + path1LevelAdder;
            OnPath1Upgrade(effectivePath1Level);
        }
        if (path2Level < pathLevelCap)
        {
            path2Level++;
            effectivePath2Level = path2Level + path2LevelAdder + GetWeatherPath2Bonus();
            OnPath2Upgrade(effectivePath2Level);
        }
        if (!path3Unlocked)
        {
            path3Unlocked = true;
            OnPath3Unlock();
        }
        if (path3Level < pathLevelCap)
        {
            path3Level++;
            effectivePath3Level = path3Level + path3LevelAdder;
            OnPath3Upgrade(effectivePath3Level);
        }
    }

    // the growth mulches: levels added to one path's effective level (1 attack, 2 passive, 3 skill),
    // not its point level, so the cost of the next point and the uproot refund don't change. the
    // path's hook runs again at the new effective level, the same way LoadData's skill tree adders
    // are baked in. a locked skill path gets the levels too, and they show once it's unlocked
    public void AddPathLevelBonus(int path, int delta)
    {
        if (delta == 0) return;
        switch (path)
        {
            case 1: path1LevelAdder += delta; break;
            case 2: path2LevelAdder += delta; break;
            case 3: path3LevelAdder += delta; break;
            default: return;
        }
        RecomputeEffectivePathLevels();
        switch (path)
        {
            case 1: OnPath1Upgrade(effectivePath1Level); break;
            case 2: OnPath2Upgrade(effectivePath2Level); break;
            case 3: OnPath3Upgrade(effectivePath3Level); break;
        }
    }

    // FIELD SELECTION
    private void OnMouseDown()
    {
        if (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject()) return;
        // the Leaf Assassin being placed or moved goes on this plant's tile too, and the Iris goes up to this plant
        Tile on = ClickTile;
        if (!SharesTile && on != null && on.TakesSharerClick()) return;
        // while she picks one, a click on any other plant does nothing (Tommy)
        PlantSelector selector = PlantSelector.instance;
        if (selector != null && selector.transplantMode && selector.transplantingPlant != null && selector.transplantingPlant.MovesToPlants) return;
        ClickedOnTile(on);
    }

    // a click on it, or on the tile it keeps while it is away (Tile.keptFor)
    public void ClickedOnTile(Tile tile) => ClickedOf(tile).ClickedOnField();

    // which of the two on a shared tile a click on this plant means: this one, and the Leaf Assassin when this one is already
    // selected, so each click on the tile switches between them (a proposal of GD - Leaf Assassin Prompt). the shovel takes the
    // one that is selected, and a skill that picks a plant takes this one (Claude's picks). the Iris who guards it is clicked on
    // her own body instead (ClickSpot)
    private Plant ClickedOf(Tile tile)
    {
        Plant sharer = !SharesTile && tile != null ? tile.sharer : null;
        if (sharer == null || !sharer.SharesTile) return this;
        if (SkillTargetingManager.instance != null && SkillTargetingManager.instance.IsPlantTargeting) return this;
        Plant selected = PlantUpgradeUI.instance != null ? PlantUpgradeUI.instance.GetSelectedPlant() : null;
        bool shovel = PlantSelector.instance != null && PlantSelector.instance.uprootMode;
        return selected == (shovel ? sharer : this) ? sharer : this;
    }

    // a click on this plant, or on the tile the Leaf Assassin stands on alone (Tile)
    public void ClickedOnField()
    {
        // the click chooses a fallen plant to revive, and the Leaf Assassin's ghost can lie on a living plant's tile
        if (SkillTargetingManager.instance.IsDeadTileTargeting) return;
        if (SkillTargetingManager.instance.WasPlantCancelledThisFrame) return;
        if (SkillTargetingManager.instance.IsPlantTargeting) { SkillTargetingManager.instance.ConfirmPlantTarget(this); return; }
        if (SkillTargetingManager.instance.IsTargeting) return;
        if (PlantSelector.instance.uprootMode)
        {
            // the settings' Confirm before uprooting (Tommy, 2026-11-30): asks first when on
            if (GameSettings.ConfirmUproot)
            {
                string name = data != null ? data.displayName : "this plant";
                ConfirmPopup.Show("Uproot " + name + "?", "Uproot", () => { if (this != null) Uproot(); });
            }
            else Uproot();
            return;
        }
        if (data.plantName == "AcornKnight")
            TutorialManager.instance?.NotifyEvent(TutorialEvents.ClickPlacedAcornKnight);
        PlantUpgradeUI.instance.ShowPanel(this);
    }

    public float ScaleCC(float baseDuration) => baseDuration + immobilizeDurationAdder + baseDuration * immobilizeDurationMultiplier;

    // PATH NAMES & HOVER DESCRIPTIONS
    public virtual PlantBaseStats GetBaseStats() => data == null ? default : new PlantBaseStats
    {
        attackDamage    = data.baseAttackDamage,
        attackSpeed     = data.baseAttackSpeed,
        attackRange     = data.baseAttackRange,
        skillCooldown   = data.baseSkillCooldown,
        passiveCooldown = data.basePassiveCooldown,
        piercing        = data.basePiercing,
    };

    // what the paths are headed with on the info panel, in Discoveries and in the Growth Bonus: Attack, Special and Skill for every
    // plant (Tommy, 2026-12-02; the second was Passive until 2026-12-31: "from now on, i want passive to be renamed special"). the
    // code goes on calling it passive or path 2
    public virtual string Path1Title => "Attack";
    public virtual string Path2Title => "Special";
    public virtual string GetPath1Name() => "Attack";
    public virtual string GetPath2Name() => "Special";
    public virtual string GetPath3Name() => "Skill";
    public virtual string GetPath1Description(bool details = false) => "";
    public virtual string GetPath2Description(bool details = false) => "";
    public virtual string GetPath3Description(bool details = false) => "";

    protected static string ShiftHint(bool details) =>
        details ? "<color=grey>[Release SHIFT for overview]</color>"
                : "<color=grey>[Hold SHIFT for details]</color>";

    // a skill text's cooldown: what each Skill level takes off its base (PlantData.path3CooldownReductionPerLevel; Tommy, 2026-12-28:
    // "every plant should have a Reduce cooldown by X seconds. on their skill"), then the cooldown as it is now
    protected string SkillCooldownLine()
    {
        string now = $"Cooldown: <b>{(skillCooldown < 10f ? skillCooldown.ToString("0.#") : Mathf.RoundToInt(skillCooldown).ToString())}s</b>";
        float perLevel = data != null ? data.path3CooldownReductionPerLevel : 0f;
        if (perLevel <= 0f) return now;
        string least = MinBaseSkillCooldown > 0f ? $", never below <color=green><b>{MinBaseSkillCooldown:F0}s</b></color>" : "";
        return $"Reduce <color=green><b>Base Skill Cooldown</b></color> by <color=green><b>{perLevel:0.##}s</b></color> per level{least}. [<color=green><b>-{perLevel * effectivePath3Level:0.##}s</b></color>]\n\n{now}";
    }

    // as low as its Skill levels can bring its Base Skill Cooldown (the Rhodiola's 10 s)
    protected virtual float MinBaseSkillCooldown => 0f;

    // where an Attack, Passive or Skill text's sections start (Tommy, 2026-11-26): the upgrades (each plant puts
    // UpgradesBreak after its description) and the max level bonus (Level5Section starts with MaxLevelBreak).
    // the plant info panel cuts the text there into framed boxes (PlantUpgradeUI.ShowTooltip); both are zero
    // width characters, so a text shown whole reads as before
    public const string UpgradesBreak = "\u200B";
    public const string MaxLevelBreak = "\u2060";

    protected string Level5Section(int pathLevel, string bonusText = null)
    {
        bool unlocked = pathLevel >= absoluteLevelCap;
        string header = $"{MaxLevelBreak}<color={(unlocked ? "green" : "grey")}><b>[Max Level Bonus]</b></color>";
        if (bonusText == null) return header;
        string body = unlocked
            ? bonusText
            : $"<color=grey>{System.Text.RegularExpressions.Regex.Replace(bonusText, "</?color[^>]*>", "")}</color>";
        return $"{header}\n\n{body}";
    }
    public virtual string GetElement() => PlantData.ElementalTag(data != null ? data.elementalType : elementalType);

    public virtual string GetElementDescription()
    {
        switch (data != null ? data.elementalType : elementalType)
        {
            case ElementalType.Fire:
            return $"Increase Special tree level by <color=green>1</color> when exposed to sunlight\n50% Heat Resistance";

            case ElementalType.Grass:
            return $"Can be placed on <color=green>Grass</color>.\nIncrease Special tree level by <color=green>1</color> when placed on Grass";

            case ElementalType.Water:
            return $"Increase Special tree level by <color=green>1</color> when near natural water";

            case ElementalType.Poison:
            return $"Increase Special tree level by <color=green>1</color> when exposed to moonlight (dark, but not pitch black, and not raining)";

            case ElementalType.Ice:
            return $"Increase Special tree level by <color=green>1</color> when exposed to snow\n50% Cold Resistance";

            case ElementalType.Wind:
            return $"Increase Special tree level by <color=green>1</color> when in high altitude";

            default:
            return "";
        }
    }

    // DESCRIPTIONS
    public virtual string GetName() => DisplayName;

    // the plant's name as players see it (Tommy, 2026-11-26): PlantData.displayName. every plant's title
    // and every description that names a plant read it, so renaming a plant in its data renames it
    // everywhere (Rhodiola is Rhodiola Rosea). plantName stays the save key
    public string DisplayName => data != null && !string.IsNullOrEmpty(data.displayName) ? data.displayName : GetType().Name;

    // the title the info panel and tooltips show: the display name, bold, in the plant's colour
    protected string TitleName(string color) => $"<b><color={color}>{DisplayName}</color></b>";

    // another plant's display name by its save key (plantName), from Resources/PlantRegistry, for a
    // description that mentions a plant it doesn't hold. falls back to the key
    private static PlantRegistry _nameRegistry;
    public static string DisplayNameOf(string plantName)
    {
        if (_nameRegistry == null) _nameRegistry = Resources.Load<PlantRegistry>("PlantRegistry");
        if (_nameRegistry != null && _nameRegistry.plants != null)
            foreach (PlantData d in _nameRegistry.plants)
                if (d != null && d.plantName == plantName && !string.IsNullOrEmpty(d.displayName)) return d.displayName;
        return plantName;
    }

    public virtual string GetDescription()
    {
        return "";
    }

    public virtual string GetAttackDescription()
    {
        return "";
    }

    public virtual string GetSkillDesription()
    {
        return "";
    }

    public virtual string GetPassiveDescription()
    {
        return "";
    }

    private void DetachAndFadeLight()
    {
        if (_light2D == null) return;
        GameObject lightObj = _light2D.gameObject;
        // the light may already be disabled (see Update()'s own FadeOut when lightEmissionRange
        // drops to 0, which leaves the object inactive rather than destroyed so it can fade back
        // in later) - a coroutine can't start on an inactive object, so it has to be reactivated
        // here before handing it a fresh FadeOut, or this whole detach-and-destroy silently no-ops
        lightObj.SetActive(true);
        lightObj.transform.SetParent(null);
        LightFader fader = _lightFader ?? lightObj.AddComponent<LightFader>();
        fader.SetupForFadeOut(_light2D);
        fader.FadeOut(0.3f, destroyOnComplete: true);
        _light2D = null;
        _lightFader = null;
    }

    public override void Kill()
    {
        // exp is NOT banked here - StoreDeadRecord keeps it on the DeadPlantRecord in case this
        // plant is revived, and a revived plant needs its exp intact rather than zeroed out
        MulchManager.instance?.OnPlantDied(this, StoreDeadRecord());
        LeaveTile();
        DetachAndFadeLight();
        base.Kill();
    }

    public override void Kill(Entity source)
    {
        MulchManager.instance?.OnPlantDied(this, StoreDeadRecord());
        LeaveTile();
        DetachAndFadeLight();
        base.Kill(source);
    }

    // IAttackable
    // a distance the approach point can't be closer than (its collider's box around the center), so a
    // range check can rule a plant out before GetApproachPoint's physics query (Insect's plant pick)
    public float ApproachDistanceAtLeast(Vector3 from)
    {
        if (_circleCollider == null || !_circleCollider.enabled) return Vector2.Distance(from, transform.position);
        Bounds box = _circleCollider.bounds;
        return Mathf.Max(0f, Vector2.Distance(from, box.center) - box.extents.magnitude);
    }

    public Vector3 GetApproachPoint(Vector3 from)
    {
        if (_circleCollider != null && _circleCollider.enabled)
            return Physics2D.ClosestPoint(from, _circleCollider);
        return transform.position;
    }

    private static readonly DamageTag[] MeleeHitTags = { DamageTag.Melee, DamageTag.Attack };

    public bool ReceiveAttack(float damage, Insect attacker)
    {
        float missChance = Mathf.Clamp01(evasion - attacker.accuracy);
        if (UnityEngine.Random.value < missChance)
        {
            StatusIndicator.Spawn(GetIndicatorPosition(), "Miss", new Color(0.55f, 0.6f, 0.75f));
            OnEvaded(attacker);
            return false;
        }
        Damage(damage, attacker.attackDamageType, attacker.attackElementalType, attacker, false, MeleeHitTags);
        OnHitByInsect(attacker);
        return true;
    }

    protected virtual void OnHitByInsect(Insect attacker) {}
    public bool IsAlive => health > 0;
    public Vector3 Position => transform.position;

    // kill participation for the plants supporting this one (Insect.attackerSet: its exp share, Compost Tea, the Stats
    // window's kills and assists), pulled in by Insect.RegisterAttacker whenever this plant lands an attack or debuff.
    // buffs/shields are NOT stored here at all - they only count if still active at the moment of attack, so they're
    // checked live against activeEffects (see BuffSupporters below). heals and skill cooldown cuts are different: they
    // are instant, so instead we remember who gave them and for how long the window stays open
    private const float SupportAssistWindow = 8f;
    private readonly List<HealRecord> recentHeals = new List<HealRecord>();
    // plants that cut this one's skill cooldown (ReduceSkillCooldown's by; it was the old Dandelion's pulse, Tommy,
    // 2026-11-30: "when she reduces a plant's cooldown, it works as an assist"; kept for any later source)
    private readonly List<HealRecord> recentCooldownHelp = new List<HealRecord>();

    // who gave the support and when (a heal or a cooldown cut)
    private struct HealRecord
    {
        public Plant healer;
        public float time;
    }

    public void RegisterHeal(Plant healer)
    {
        if (healer == null || healer == this) return;
        recentHeals.RemoveAll(h => Time.time - h.time > SupportAssistWindow);
        recentHeals.Add(new HealRecord { healer = healer, time = Time.time });
    }

    // every plant that counts as an assist on this plant's hit (buffing or shielding it right now, or
    // healed it or cut its skill cooldown within SupportAssistWindow), added straight into the set:
    // Insect.RegisterAttacker runs on every hit, and walking the properties below made new enumerators each time
    public void AddAssistersTo(HashSet<Plant> set)
    {
        foreach (StatusEffect e in activeEffects)
            if (e.effectType == StatusEffect.Type.positive && e.source is Plant p && p != this)
                set.Add(p);
        foreach (HealRecord h in recentHeals)
            if (Time.time - h.time <= SupportAssistWindow)
                set.Add(h.healer);
        foreach (HealRecord h in recentCooldownHelp)
            if (Time.time - h.time <= SupportAssistWindow)
                set.Add(h.healer);
    }

    public IEnumerable<Plant> RecentHealers
    {
        get
        {
            foreach (HealRecord h in recentHeals)
                if (Time.time - h.time <= SupportAssistWindow)
                    yield return h.healer;
        }
    }

    // buffs/shields (StatusEffect.Type.positive) currently active on this plant, sourced from
    // other plants - only counts as an assist while the effect is still up, unlike heals above
    public IEnumerable<Plant> BuffSupporters
    {
        get
        {
            foreach (StatusEffect e in activeEffects)
                if (e.effectType == StatusEffect.Type.positive && e.source is Plant p && p != this)
                    yield return p;
        }
    }

    // generates sun scaled by this plant's sunYieldMultiplier, rounded up (sun can't be decimal),
    // and pops the +Sun indicator at indicatorPosition (defaults to this plant's own position,
    // e.g. Aeonium granting sun via a nearby plant's Blessing passes that plant's position instead)
    // fromKill marks sun paid for a kill (glowshroom) rather than this plant's own production, for
    // mulches that only care about one of the two. mulchSunProductionBonus is this plant's drought
    // mulch, its pause and its boost; nothing is banked or shown while it sits at zero. public for
    // the sun sap mulch, which makes any plant a small sun producer
    public int GenerateSun(int amount, Vector3? indicatorPosition = null, bool fromKill = false)
    {
        int total = Mathf.CeilToInt(amount * (1f + sunYieldMultiplier) * Mathf.Max(0f, 1f + mulchSunProductionBonus));
        if (total <= 0) return 0;
        GameManager.instance?.AddSun(total);
        // the Stats window's Sun Generated: passives, mulches, sun makers, never sun from kills (Tommy, 2026-11-30)
        if (Stats != null && !fromKill) Stats.sunMade += total;
        SunIndicator.Spawn((indicatorPosition ?? transform.position) + new Vector3(0.25f, 0.5f, 0f), total);
        MulchManager.NotifySunGenerated(this, total, fromKill);
        return total;
    }

    // hook for plants that can validly target insects beyond their own circle (e.g. Carrot's
    // Soil Bond, which shares its bonded ally's range - a second circle centered on the ally,
    // not just a bigger one centered on Carrot). default: the standard single-circle check
    // an insect a Twin Pod shot leaves out is never in range while its target is picked
    protected virtual bool IsWithinAttackRange(Insect insect, float distance) => distance <= attackRange && !TwinExcluded(insect);

    // forcedPriorityTarget short-circuit shared by every Find* method below - null for virtually
    // every plant, so this is a cheap no-op in the common case
    private GameObject ForcedPriorityTargetOrNull()
    {
        if (forcedPriorityTarget == null || !forcedPriorityTarget.IsAlive || forcedPriorityTarget.team == Team.Friendly) return null;
        if (TwinExcluded(forcedPriorityTarget)) return null;
        return CanReachInsect(forcedPriorityTarget) ? forcedPriorityTarget.gameObject : null;
    }

    // TWIN POD (mulch, Tommy 2026-12-25): after its plant's every N attacks, the next attack also fires at another insect.
    // only an attack that is a projectile, a Shooter's or a Lobber's (Tommy: "ONLY works for projectile attacks from
    // shooters, and also works for lobbers"): the plants whose attack is a beam, an instant hit or a breath say false
    public virtual bool FiresTwinShots => false;

    // the insects left out while a Twin Pod shot's target is picked and fired at: the one the attack was made at, and any
    // other Twin Pod's shot of the same attack
    private readonly HashSet<Insect> _twinExcluded = new HashSet<Insect>();
    protected bool TwinExcluded(Insect insect) => insect != null && _twinExcluded.Count > 0 && _twinExcluded.Contains(insect);

    // after one of its attacks at first: each Twin Pod on it counts the attack, and each one charged fires it once more at
    // pick's insect (the plant's next pick by its own targeting, first left out), by fire. a charge with no other insect
    // in range waits for the next attack that has one. only attacks at insects count. the shot made here isn't counted
    protected void TwinPodAfterAttack(GameObject first, System.Func<GameObject> pick, System.Action<GameObject> fire)
    {
        if (!FiresTwinShots || mulches == null || mulches.Count == 0) return;
        Insect firstInsect = first != null ? first.GetComponent<Insect>() : null;
        if (firstInsect == null) return;
        _twinExcluded.Clear();
        _twinExcluded.Add(firstInsect);
        try
        {
            for (int i = 0; i < mulches.Count; i++)
            {
                if (mulches[i] is not TwinPodMulchEffect pod) continue;
                if (!pod.Charged) { pod.CountAttack(); continue; }
                GameObject other = pick();
                Insect otherInsect = other != null ? other.GetComponent<Insect>() : null;
                if (otherInsect == null || !otherInsect.IsAlive || _twinExcluded.Contains(otherInsect)) continue;
                // still left out while it fires, so a shot that picks its target again inside picks the same one
                fire(other);
                pod.Spend();
                _twinExcluded.Add(otherInsect);
            }
        }
        finally { _twinExcluded.Clear(); }
    }

    protected GameObject FindNearest(System.Collections.Generic.List<Insect> insects)
    {
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        GameObject nearest = null;
        float nearestDist = Mathf.Infinity;
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            // ground position, not GetAimPoint() - a knockup only bounces the insect's visual
            // sprite upward (never its actual root position), and that visual offset shares the
            // same world axis this 2D range check reads, so using the aim point here would let a
            // plant "see" an insect that only looks airborne, never actually moved
            // the range checks use how far it looks (Visibility), nearest is still the real distance
            float real = Vector3.Distance(transform.position, insect.transform.position);
            float dist = insect.SeenDistance(real);
            if (IsWithinAttackRange(insect, dist) && real < nearestDist && IsValidNightTarget(insect, dist) && IsValidFlightTarget(insect) && InSight(insect))
            {
                nearestDist = real;
                nearest = insect.gameObject;
            }
        }
        return nearest;
    }

    protected GameObject FindStrongest(System.Collections.Generic.List<Insect> insects)
    {
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        GameObject strongest = null;
        float highestMaxHealth = -1f;
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
            if (!IsWithinAttackRange(insect, dist) || !IsValidNightTarget(insect, dist) || !IsValidFlightTarget(insect) || !InSight(insect)) continue;
            if (insect.maxHealth > highestMaxHealth)
            {
                highestMaxHealth = insect.maxHealth;
                strongest = insect.gameObject;
            }
        }
        return strongest;
    }

    // fastest or slowest insect in range by its current movement speed (slows count), ties going
    // to whichever is furthest along the path, same as First
    protected GameObject FindFastest(System.Collections.Generic.List<Insect> insects) => FindBySpeed(insects, true);
    protected GameObject FindSlowest(System.Collections.Generic.List<Insect> insects) => FindBySpeed(insects, false);

    private GameObject FindBySpeed(System.Collections.Generic.List<Insect> insects, bool fastest)
    {
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        // a reused list (it was a new one on every call, and Fastest and Slowest plants call this
        // every frame while waiting): filled and read here only, so nothing keeps it between calls
        System.Collections.Generic.List<Insect> inRange = _speedCandidates;
        inRange.Clear();
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
            if (!IsWithinAttackRange(insect, dist) || !IsValidNightTarget(insect, dist) || !IsValidFlightTarget(insect) || !InSight(insect)) continue;
            inRange.Add(insect);
        }
        Insect best = PickBySpeed(inRange, fastest);
        inRange.Clear();
        return best != null ? best.gameObject : null;
    }

    private readonly System.Collections.Generic.List<Insect> _speedCandidates = new System.Collections.Generic.List<Insect>();

    // picks among insects that already passed every range check, so plants with their own
    // candidate lists (e.g. Nerium Oleander's chain) can use the same rule
    // takes the list itself (it took any sequence, which made a new enumerator on every call)
    protected static Insect PickBySpeed(System.Collections.Generic.List<Insect> candidates, bool fastest)
    {
        const float SpeedTieTolerance = 0.01f;
        Insect best = null;
        float bestSpeed = 0f, bestDistToNext = Mathf.Infinity;
        int bestWaypoint = -1;
        for (int c = 0; c < candidates.Count; c++)
        {
            Insect insect = candidates[c];
            if (insect == null) continue;
            float speed = insect.CurrentMoveSpeed;
            Transform waypoint = insect.GetCurrentWaypoint();
            float distToNext = waypoint != null ? Vector3.Distance(insect.transform.position, waypoint.position) : Mathf.Infinity;
            bool better;
            if (best == null) better = true;
            else if (Mathf.Abs(speed - bestSpeed) > SpeedTieTolerance) better = fastest ? speed > bestSpeed : speed < bestSpeed;
            else better = insect.currentWaypointIndex > bestWaypoint
                || (insect.currentWaypointIndex == bestWaypoint && distToNext < bestDistToNext);
            if (!better) continue;
            best = insect; bestSpeed = speed; bestWaypoint = insect.currentWaypointIndex; bestDistToNext = distToNext;
        }
        return best;
    }

    protected GameObject FindFirst(System.Collections.Generic.List<Insect> insects)
    {
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        GameObject furthest = null;
        int highestWaypointIndex = -1;
        float closestDistToNext = Mathf.Infinity;
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
            if (!IsWithinAttackRange(insect, dist) || !IsValidNightTarget(insect, dist) || !IsValidFlightTarget(insect) || !InSight(insect)) continue;
            Transform waypoint = insect.GetCurrentWaypoint();
            if (waypoint == null) continue;
            if (insect.currentWaypointIndex > highestWaypointIndex)
            {
                highestWaypointIndex = insect.currentWaypointIndex;
                closestDistToNext = Vector3.Distance(insect.transform.position, waypoint.position);
                furthest = insect.gameObject;
            }
            else if (insect.currentWaypointIndex == highestWaypointIndex)
            {
                float d = Vector3.Distance(insect.transform.position, waypoint.position);
                if (d < closestDistToNext) { closestDistToNext = d; furthest = insect.gameObject; }
            }
        }
        return furthest;
    }

    protected GameObject FindLast(System.Collections.Generic.List<Insect> insects)
    {
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        GameObject last = null;
        int lowestWaypointIndex = int.MaxValue;
        float furthestDistToNext = -1f;
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
            if (!IsWithinAttackRange(insect, dist) || !IsValidNightTarget(insect, dist) || !IsValidFlightTarget(insect) || !InSight(insect)) continue;
            Transform waypoint = insect.GetCurrentWaypoint();
            if (waypoint == null) continue;
            if (insect.currentWaypointIndex < lowestWaypointIndex)
            {
                lowestWaypointIndex = insect.currentWaypointIndex;
                furthestDistToNext = Vector3.Distance(insect.transform.position, waypoint.position);
                last = insect.gameObject;
            }
            else if (insect.currentWaypointIndex == lowestWaypointIndex)
            {
                float d = Vector3.Distance(insect.transform.position, waypoint.position);
                if (d > furthestDistToNext) { furthestDistToNext = d; last = insect.gameObject; }
            }
        }
        return last;
    }

    // the targeting modes every plant shares (Tommy, 2026-11-28).
    // Most Damage: the insect one of its hits would hurt most (HitDamageShare: a physical Acorn Knight goes for a Worker
    // Ant over an armored Soldier Ant). Low Health and High Health: the least and the most health left. Reaction: one its
    // hit would set off an elemental reaction on (CanReactOn). each plant's own targeting switch picks the older modes
    // itself and hands the rest to FindBySharedTargeting; a tie goes to the one furthest along the path, so with every
    // insect reacting, or none, Reaction picks as First does
    protected GameObject FindBySharedTargeting(List<Insect> insects)
    {
        if (!IsSharedTargeting(targeting)) return FindFirst(insects);
        if (cannotTargetInsects) return null;
        GameObject forced = ForcedPriorityTargetOrNull();
        if (forced != null) return forced;

        List<Insect> admitted = _sharedCandidates;
        admitted.Clear();
        foreach (Insect insect in insects)
        {
            if (insect == null || !insect.IsAlive || insect.carriedBy != null) continue;
            float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
            if (!IsWithinAttackRange(insect, dist) || !IsValidNightTarget(insect, dist) || !IsValidFlightTarget(insect) || !InSight(insect)) continue;
            admitted.Add(insect);
        }
        Insect best = PickBySharedTargeting(admitted);
        admitted.Clear();
        return best != null ? best.gameObject : null;
    }

    private readonly List<Insect> _sharedCandidates = new List<Insect>();

    public static bool IsSharedTargeting(TARGETING mode) =>
        mode == TARGETING.MostDamage || mode == TARGETING.LowestHealth || mode == TARGETING.HighestHealth || mode == TARGETING.Reaction;

    // the best of insects that already passed every range check (a plant with its own candidates, like Nerium
    // Oleander's chain, uses it too): the highest score for the mode, a tie to the one furthest along the path
    protected Insect PickBySharedTargeting(List<Insect> candidates)
    {
        Insect best = null;
        float bestScore = 0f, bestDistToNext = Mathf.Infinity;
        int bestWaypoint = -1;
        for (int c = 0; c < candidates.Count; c++)
        {
            Insect insect = candidates[c];
            if (insect == null) continue;
            float score = SharedScore(insect);
            Transform waypoint = insect.GetCurrentWaypoint();
            float distToNext = waypoint != null ? Vector3.Distance(insect.transform.position, waypoint.position) : Mathf.Infinity;
            bool better;
            if (best == null) better = true;
            else if (Mathf.Abs(score - bestScore) > 0.001f * Mathf.Max(1f, Mathf.Abs(bestScore))) better = score > bestScore;
            else better = insect.currentWaypointIndex > bestWaypoint
                || (insect.currentWaypointIndex == bestWaypoint && distToNext < bestDistToNext);
            if (!better) continue;
            best = insect; bestScore = score; bestWaypoint = insect.currentWaypointIndex; bestDistToNext = distToNext;
        }
        return best;
    }

    private float SharedScore(Insect insect)
    {
        switch (targeting)
        {
            case TARGETING.MostDamage:    return HitDamageShare(insect);
            case TARGETING.LowestHealth:  return -insect.health;
            case TARGETING.HighestHealth: return insect.health;
            case TARGETING.Reaction:      return CanReactOn(insect) ? 1f : 0f;
            default:                      return 0f;
        }
    }

    // how much of one of its attack hits would reach an insect, as a share of its attack damage: the parts of
    // Entity.Damage that differ from insect to insect. its armor or magic armor after this plant's penetration (true
    // damage goes through), its resistance to this plant's element, any extra damage it takes, its chance to dodge this
    // plant's accuracy, and the crit chance and crit damage it takes more of
    public float HitDamageShare(Insect insect)
    {
        float share = Mathf.Max(0f, 1f + insect.damageTakenBonus);
        if (damageType == DamageType.Physical)
        {
            float a = Mathf.Max(-99f, insect.armor * (1f - armorPenPercent) - armorPenFlat);
            share *= 1f - a / (ArmorCoefficient + a);
        }
        else if (damageType == DamageType.Magic)
        {
            float a = Mathf.Max(-99f, insect.magicArmor * (1f - magicPenPercent) - magicPenFlat);
            share *= 1f - a / (ArmorCoefficient + a);
        }
        share *= ElementShare(insect, elementalType);
        share *= 1f - Mathf.Clamp01(insect.evasion - accuracy);
        float crit = Mathf.Clamp01(criticalChance + insect.bonusCritChanceReceived);
        share *= 1f + crit * (criticalDamage * (1f + insect.bonusCritDamageReceived) - 1f);
        return share;
    }

    private static float ElementShare(Insect insect, ElementalType element)
    {
        switch (element)
        {
            case ElementalType.Fire:   return Mathf.Max(0f, 1f - insect.fireResistance);
            case ElementalType.Water:  return Mathf.Max(0f, 1f - insect.waterResistance);
            case ElementalType.Ice:    return Mathf.Max(0f, 1f - insect.iceResistance);
            case ElementalType.Wind:   return Mathf.Max(0f, 1f - insect.windResistance);
            case ElementalType.Grass:  return Mathf.Max(0f, 1f - insect.grassResistance);
            case ElementalType.Poison: return Mathf.Max(0f, 1f - insect.poisonResistance);
            default:                   return 1f;
        }
    }

    // would one of its hits set off an elemental reaction on an insect: the insect carries the primer of another element
    // this plant's element reacts with (fire, water, ice, grass and poison each react with the four others, wind with
    // any of them: ElementalEffects), and this plant's own primer can land on it now (the insect's cooldown for this
    // element has run out). a neutral plant never reacts
    public bool CanReactOn(Insect insect)
    {
        switch (elementalType)
        {
            case ElementalType.Fire:   return insect.fireInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Fire);
            case ElementalType.Water:  return insect.waterInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Water);
            case ElementalType.Ice:    return insect.iceInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Ice);
            case ElementalType.Grass:  return insect.grassInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Grass);
            case ElementalType.Poison: return insect.poisonInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Poison);
            case ElementalType.Wind:   return insect.windInternalCooldown <= 0f && HasOtherPrimer(insect, ElementalType.Wind);
            default:                   return false;
        }
    }

    private static bool HasOtherPrimer(Insect insect, ElementalType own) =>
        (own != ElementalType.Fire && insect.HasEffect<FirePrimer>())
        || (own != ElementalType.Water && insect.HasEffect<WaterPrimer>())
        || (own != ElementalType.Ice && insect.HasEffect<IcePrimer>())
        || (own != ElementalType.Grass && insect.HasEffect<GrassPrimer>())
        || (own != ElementalType.Poison && insect.HasEffect<PoisonPrimer>());

    // the mode's name on the targeting button and in its tooltip (Tommy, 2026-11-28: the new ones in two words)
    public static string TargetingName(TARGETING mode) => mode switch
    {
        TARGETING.MostDamage    => "Most Damage",
        TARGETING.LowestHealth  => "Low Health",
        TARGETING.HighestHealth => "High Health",
        _                       => mode.ToString(),
    };

    // can this plant, using its own complete targeting logic, actually reach this insect right
    // now? default: the standard single circle plus this plant's own night-visibility rule.
    // public (not protected) so a DIFFERENT plant can ask "would you be able to see this" without
    // needing to know how targeting actually works for that specific plant - e.g. Carrot's Soil
    // Bond calls this on its bonded ally rather than re-deriving a plain circle from its
    // attackRange, so a plant with exotic reach (like Nerium Oleander's sprout-chain targeting,
    // which bypasses the normal range circle entirely) is still seen correctly through the bond
    public virtual bool CanReachInsect(Insect insect) => InReach(insect) && InSight(insect);

    // within its range circle and a target it could pick, its line of sight aside: a plant that looks with its own eyes
    // through another's range asks only this (a max level Snowdrop through his bond, Tommy, 2026-12-06)
    public bool InReach(Insect insect)
    {
        float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
        return IsWithinAttackRange(insect, dist) && IsValidNightTarget(insect, dist) && IsValidFlightTarget(insect);
    }

    // an insect it sees within its attack range: in its range as its targeting measures it (the insect's Visibility
    // counted), seen in the dark the way its attacks see (IsValidNightTarget: a melee plant needs no light, most others see
    // the nearer half of their range unlit) and in its line of sight. flyers aren't ruled out, a melee plant's flight rule
    // is for its attacks (AutoCastAim.SeenInRange)
    public bool SeesInRange(Insect insect)
    {
        float dist = insect.SeenDistance(Vector3.Distance(transform.position, insect.transform.position)); // see FindNearest
        return IsWithinAttackRange(insect, dist) && IsValidNightTarget(insect, dist) && InSight(insect);
    }

    // ---------- line of sight (Tommy, 2026-11-27) ----------
    // a plant that needs a clear line (straight and homing shooters, Stargazer, Kelp, Rhodiola: NeedsLineOfSight)
    // can't target an insect or an ally it can't see. flat, no heights (Tommy, 2026-11-28): from low ground the
    // obstacles standing on low ground (by their drawn pixels; a LowCollider cell never blocks) and cliffs block the
    // line; from high ground only the obstacles standing on high ground and the cliffs of the decoration tiers on it
    // (HighgroundGround2 and up) do, so it sees down past its own cliffs and over everything on low ground. a flying
    // insect is hidden only when the low part of the line to it is blocked (InSight). what it sees is its own lines
    // (RayFan, on the sight grid, LightMask); the part of its range it can't see shows red on its range circle
    // (SightShade). its light is another matter: round, through everything (Tommy, 2026-11-28)
    // melee plants need one too (Tommy, 2026-11-27: Acorn Knight, Bird of Paradise, Saguaro). since 2026-11-30 the plant's
    // category says (PlantData.attackStyle, Tommy): Shooter and Melee need a clear line, Lobber and Aura don't. a plant
    // with no data keeps the old rule
    public virtual bool NeedsLineOfSight =>
        data != null ? data.attackStyle == AttackStyle.Shooter || data.attackStyle == AttackStyle.Melee : IsMeleeAttacker;

    // a melee plant (its range bonuses do nothing, it can't normally target flyers) is one whose category is Melee
    public override bool IsMeleeAttacker => data != null ? data.attackStyle == AttackStyle.Melee : base.IsMeleeAttacker;

    // its attack goes for one insect at a time: a Shooter's and a Melee plant's. an Aura's hits all around it, the Poison
    // Shroom's aside. the Calendula's auto cast looks for the strongest of these
    public virtual bool AttacksOneTarget =>
        data != null && (data.attackStyle == AttackStyle.Shooter || data.attackStyle == AttackStyle.Melee);

    // its lines out from where it stands (RayFan, Tommy 2026-11-28): its sight and the red part of its range circle
    // read these same ones, from the same middle. cast when first needed, and again when it moves, its ground changes,
    // its range grows past them or the blockers change
    private RayFan _fan;
    private int _sightVersion;

    public bool OnHighground
    {
        get
        {
            Tile ground = StandsOn;
            return ground != null && ground.isHighground;
        }
    }

    // out past its range by a cell, in half cell steps so small range changes don't cast again
    private float FanReach => Mathf.Ceil((attackRange + 1f) * 2f) * 0.5f;

    private RayFan EnsureFan() => SightFanReaching(FanReach);

    // a plant that walks in its range, the Iris: she needs no clear line to a plant, only a way there, and the red part of her circle
    // is what she can't walk on (WalkShape; Tommy, 2026-12-31). where she sets out from, her own tile
    public virtual bool WalksItsRange => false;
    protected virtual Tile WalksFrom => StandsOn;
    private WalkShape _walkShape;
    // where its lines start, on what ground: where it stands, but for the Iris, whose range stays round her own tile
    protected virtual Vector2 SightMiddle => transform.position;
    protected virtual bool SightFromHigh => OnHighground;

    // its lines out to at least this far (another plant's range circle painted as seen from here, see SightFrom), in half
    // cell steps; never shorter than its own sight needs
    public RayFan SightFanReaching(float reach)
    {
        Vector2 here = SightMiddle;
        reach = Mathf.Max(FanReach, Mathf.Ceil(reach * 2f) * 0.5f);
        bool high = SightFromHigh;
        if (_fan != null && _fan.Fits(here, high, reach)) return _fan;
        if (_fan != null) reach = Mathf.Max(reach, _fan.Reach);
        _fan = LineOfSight.Cast(here, high, reach, _fan);
        _sightVersion++;
        return _fan;
    }

    // goes up whenever its lines are cast again
    public int SightVersion => _sightVersion;

    // can this plant see a point on the ground (an ally, or a ground insect's spot)
    public bool CanSee(Vector3 point)
    {
        if (!NeedsLineOfSight) return true;
        return EnsureFan().Sees(point);
    }

    // a flying insect: the line to it rises from the plant to its body, the way a shot climbs to it (Projectile), so
    // only its part lower than Projectile.FliesOverHeight can be blocked. hidden when the first blocker toward the
    // spot under it comes before that height (Tommy, 2026-11-27: skip a flyer whose shot would crash first)
    public bool InSight(Insect insect)
    {
        if (!insect.isFlying) return CanSee(insect.transform.position);
        if (!NeedsLineOfSight) return true;
        RayFan fan = EnsureFan();
        Vector2 toward = (Vector2)insect.transform.position - fan.Origin;
        float ground = toward.magnitude;
        if (ground < 0.001f) return true;
        float height = insect.GetAimPoint().y - insect.transform.position.y;
        float lowPart = height > Projectile.FliesOverHeight ? ground * Projectile.FliesOverHeight / height : ground;
        return fan.Clear(fan.Origin + toward / ground * lowPart) >= lowPart - 1e-4f;
    }

    // the red part of its range circle, kept up to date while the circle shows
    private SightShade _sightShade;
    private void UpdateSightShade()
    {
#if UNITY_EDITOR
        // Alt+F8 on a selected plant: its line of sight readout in the console (LineOfSight.LogReadout); Alt since 2026-12-19
        // (DebugKeys), so F8 alone is only Cycle 8's targeting key
        if (_isSelected && DebugKeys.Pressed(UnityEngine.InputSystem.Key.F8))
        {
            LineOfSight.LogReadout($"{name} (needs line of sight: {NeedsLineOfSight})", transform.position, OnHighground, attackRange, NeedsLineOfSight ? EnsureFan() : null, occupiedTile);
            Debug.Log($"[LineOfSight] {name}: sight version {_sightVersion}; " + (_sightShade != null ? _sightShade.Describe() : "no red area made yet") +
                      $"; circleRadius '{(circleRadius != null ? circleRadius.name : "none")}' active {(circleRadius != null && circleRadius.gameObject.activeInHierarchy)}");
        }
#endif
        if (circleRadius == null || !circleRadius.gameObject.activeInHierarchy) return;
        // shown by another plant that targets through this range with its own eyes (a max level Snowdrop's bond, Tommy,
        // 2026-12-06): the red part is what that plant can't see, from where it stands
        Plant from = _sightFrom != null && _sightFrom.IsAlive && _sightFrom.NeedsLineOfSight ? _sightFrom : null;
        if (from != null)
        {
            Vector2 centre = circleRadius.position;
            if (_sightShade == null) _sightShade = SightShade.On(circleRadius);
            RayFan seen = from.SightFanReaching(Vector2.Distance(centre, from.transform.position) + ShownRange + 1f);
            _sightShade.ShowFrom(seen, from.SightVersion, ShownRange, centre);
            return;
        }
        if (WalksItsRange && WalksFrom != null)
        {
            _walkShape = WalkShape.Round(WalksFrom, ShownRange, _walkShape);
            if (_sightShade == null) _sightShade = SightShade.On(circleRadius);
            _sightShade.ShowGround(_walkShape, ShownRange);
            return;
        }
        if (!NeedsLineOfSight)
        {
            if (_sightShade != null) _sightShade.Hide();
            return;
        }
        RayFan fan = EnsureFan();
        if (_sightShade == null) _sightShade = SightShade.On(circleRadius);
        _sightShade.Show(fan, _sightVersion, ShownRange);
    }

    // a melee plant (see IsMeleeAttacker) can't normally pick a flying insect as a target - it
    // has no way to reach one in melee. the one exception: an insect that has already chosen to
    // attack THIS plant (see Insect.target) stays targetable, so the plant can fight back instead
    // of standing there defenseless while something flying whittles it down
    // on high ground (Tommy, 2026-11-27) it's the other way round over low ground: a grounded insect down there is out of
    // its reach, a flying one is at its height and can be targeted
    public virtual bool IsValidFlightTarget(Insect insect)
    {
        if (!IsMeleeAttacker) return true;
        if (OnHighground && !OnHighgroundTile(insect)) return insect.isFlying;
        if (!insect.isFlying) return true;
        return ReferenceEquals(insect.target, this);
    }

    // a melee plant on high ground can't reach a grounded insect on low ground (Tommy, 2026-11-27): for the hits a melee
    // attack lands besides its target (cleaves, slams), which don't go through IsValidFlightTarget
    public bool MeleeOutOfReach(Insect insect) => IsMeleeAttacker && OnHighground && !insect.isFlying && !OnHighgroundTile(insect);

    // whether the cell an insect is over is high ground
    private static bool OnHighgroundTile(Insect insect) =>
        Tile.allTiles.TryGetValue(Tile.TileKey(insect.transform.position), out Tile t) && t != null && t.isHighground;

    public virtual bool IsValidNightTarget(Insect insect, float distance)
    {
        if (cannotTargetInsects) return false;
        if (insect.isBurrowed && !DetectsBurrowed) return false;
        if (DarknessManager.instance == null || !DarknessManager.instance.isDark) return true;
        // melee plants fight at point-blank range regardless of visibility - darkness's halved
        // sight range only matters for plants that actually need to see farther than arm's reach
        if (IsMeleeAttacker) return true;
        if (distance <= attackRange * 0.5f) return true;
        return DarknessManager.instance.IsIlluminated(insect.transform.position);
    }

    // override on a plant that can specifically detect burrowed insects (ground-level
    // detection). false by default: a burrowed insect just can't be picked as anyone's primary
    // target. this only stops it from being SELECTED - incidental splash/AoE that overlaps its
    // position is separately blocked by Entity.Damage's CanHitBurrowed tag requirement, since
    // that isn't gated by target selection at all
    public virtual bool DetectsBurrowed => false;

    // an attack whose hits land over several frames but counts as one (Calendula's breath; Tommy, 2026-12-02: every time
    // she breathes is one attack). RaiseGroupedAttack when it is made, then deal each of its hits inside BeginGroupedHit
    // and EndGroupedHit, so a hit can tell which attack it belongs to (Echo Seed counts the attack and echoes all its hits)
    public static event System.Action<Plant, int> OnGroupedAttack;
    // the grouped attack the hit being dealt right now belongs to, 0 for any other hit
    public int GroupedHitId { get; private set; }
    private int _groupedAttackSerial;

    protected int RaiseGroupedAttack()
    {
        int id = ++_groupedAttackSerial;
        OnGroupedAttack?.Invoke(this, id);
        return id;
    }

    protected void BeginGroupedHit(int id) => GroupedHitId = id;
    protected void EndGroupedHit() => GroupedHitId = 0;

    // generic windup/resolve split for attacks. call this from Attack()/Shoot() instead of
    // dealing damage or spawning a projectile immediately, so a plant can have a charge-up before
    // the actual hit lands. today, with no animations wired up on any plant yet, windupSeconds is
    // just a plain timer read from data. once a plant has a real Animator, the same onResolve
    // callback can instead be invoked from an Animation Event placed on the clip's hit/fire
    // frame, so the calling code in Attack()/Shoot() never needs to change, only what drives the
    // resolve does. onResolve should re-validate anything it closed over (is the target still
    // alive, still in range) rather than trusting a snapshot taken back when the windup started
    private Coroutine _attackWindupRoutine;

    protected void BeginAttackWindup(float windupSeconds, System.Action onResolve)
    {
        if (_attackWindupRoutine != null) return; // already mid windup, refuse a second one
        _attackWindupRoutine = StartCoroutine(AttackWindupRoutine(windupSeconds, onResolve));
    }

    // drops a windup that hasn't landed yet, so its hit never happens (Acorn Knight's shield throw
    // cutting off a bash whose animation it replaced)
    protected void CancelAttackWindup()
    {
        if (_attackWindupRoutine == null) return;
        StopCoroutine(_attackWindupRoutine);
        _attackWindupRoutine = null;
    }

    private IEnumerator AttackWindupRoutine(float windupSeconds, System.Action onResolve)
    {
        if (windupSeconds > 0f)
            yield return WaitUnfrozen(windupSeconds);
        _attackWindupRoutine = null;
        onResolve?.Invoke();
    }

    // seconds of windup before an attack fires, at the CURRENT attack speed - data.baseAttackChargeTime
    // is authored against the plant's own base Attack Speed, same convention as Sunflower's bolt
    // delay: scales inversely with attack speed, same 1/attackSpeed relationship attackCooldown uses
    public float AttackChargeTime
    {
        get
        {
            if (data == null || data.baseAttackChargeTime <= 0f) return 0f;
            float baseSpeed = data.baseAttackSpeed > 0f ? data.baseAttackSpeed : attackSpeed;
            return data.baseAttackChargeTime * (baseSpeed / Mathf.Max(0.01f, attackSpeed));
        }
    }

    // animation-driven counterpart to BeginAttackWindup, for a plant with a real attack charge
    // animation (drawing a bow, swinging a sword, summoning a fireball): instead of a plain
    // timer, this plays animator's clip at whatever speed makes its full clipLength fit exactly
    // into AttackChargeTime, so the whole animation visibly speeds up or slows down with attack
    // speed while an Animation Event placed on the exact frame the attack should fire (calling
    // OnAttackChargeFireFrame()) still lands at a fixed fraction of the clip either way.
    // clipLength is the clip's own authored Length in seconds (shown in the Animation window) -
    // Unity doesn't expose this before the state is actually entered, so it's passed in rather
    // than queried. falls back to firing immediately if no animator is wired up yet.
    //
    // keyed per-Animator rather than a single shared field: a plant can have multiple charge
    // animations genuinely overlapping in time (e.g. Sunflower's three max-level circles, each
    // starting on its own staggered timer rather than waiting for the previous one to finish) - a
    // single shared "pending callback" would get clobbered by the second BeginAnimatedAttackCharge
    // call before the first one's Animation Event ever fires, since each Animator is its own
    // stable, never-reused-concurrently identity, this isolates them correctly
    private readonly Dictionary<Animator, System.Action> _pendingChargeFireCallbacks = new Dictionary<Animator, System.Action>();

    // fires a trigger on the body animator, stretched or squeezed so a clip of clipLength seconds
    // fits exactly inside targetDuration. interrupt is for skills: it clears any trigger still
    // waiting and keeps every other body animation off the body until this one is done (its state
    // needs an Any State transition, or one from every state, with no exit time). it only cuts
    // the animation short, never the logic behind it, so an attack in progress still lands
    protected void PlayBodyAnimation(string trigger, float clipLength, float targetDuration, bool interrupt = false)
    {
        if (!BodyHasParameter(trigger)) return;
        if (!interrupt && Time.time < _bodyInterruptUntil) return;

        if (interrupt)
        {
            foreach (AnimatorControllerParameter p in bodyAnimator.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger) bodyAnimator.ResetTrigger(p.name);
            _bodyInterruptUntil = Time.time + Mathf.Max(0f, targetDuration);
        }

        if (_bodySpeedResetRoutine != null) StopCoroutine(_bodySpeedResetRoutine);
        bodyAnimator.speed = targetDuration > 0f && clipLength > 0f ? Mathf.Max(0.01f, clipLength / targetDuration) : 1f;
        bodyAnimator.SetTrigger(trigger);
        _bodySpeedResetRoutine = StartCoroutine(ResetBodySpeedAfter(targetDuration));
        StartCoroutine(DropUnusedBodyTrigger(trigger));
    }

    // a trigger the current state has no transition for would sit there and play its animation
    // late, the next time the body reaches a state that takes it, out of step with the logic. so
    // once the animator has had a real frame to use it (and finished any transition in progress)
    // whatever is left of it is dropped
    private IEnumerator DropUnusedBodyTrigger(string trigger)
    {
        do { yield return null; } while (Time.deltaTime <= 0f);
        while (bodyAnimator != null && bodyAnimator.IsInTransition(0)) yield return null;
        yield return null;
        if (bodyAnimator != null) bodyAnimator.ResetTrigger(trigger);
    }

    private IEnumerator ResetBodySpeedAfter(float delay)
    {
        yield return WaitUnfrozen(delay);
        if (bodyAnimator != null) bodyAnimator.speed = 1f;
        _bodySpeedResetRoutine = null;
    }

    protected void SetBodyBool(string parameter, bool value)
    {
        if (BodyHasParameter(parameter)) bodyAnimator.SetBool(parameter, value);
    }

    private bool BodyHasParameter(string parameter)
    {
        if (bodyAnimator == null || bodyAnimator.runtimeAnimatorController == null || !bodyAnimator.isInitialized) return false;
        if (_bodyParametersFor != bodyAnimator.runtimeAnimatorController)
        {
            _bodyParametersFor = bodyAnimator.runtimeAnimatorController;
            _bodyParameters.Clear();
            foreach (AnimatorControllerParameter p in bodyAnimator.parameters) _bodyParameters.Add(p.name);
        }
        return _bodyParameters.Contains(parameter);
    }

    protected void BeginAnimatedAttackCharge(Animator animator, string triggerName, float clipLength, System.Action onFireFrame)
    {
        if (animator == null) { onFireFrame?.Invoke(); return; }
        _pendingChargeFireCallbacks[animator] = onFireFrame;
        float chargeTime = AttackChargeTime;
        animator.speed = chargeTime > 0f && clipLength > 0f ? Mathf.Max(0.01f, clipLength / chargeTime) : 1f;
        animator.SetTrigger(triggerName);
    }

    // hook this up (indirectly, via AttackChargeAnimationRelay on the same GameObject as the
    // Animator) to an Animation Event on the attack charge clip's fire frame. sourceAnimator
    // identifies which pending charge this is, so overlapping charges on different Animators
    // never cross-resolve each other
    public void OnAttackChargeFireFrame(Animator sourceAnimator)
    {
        if (sourceAnimator == null) return;
        if (!_pendingChargeFireCallbacks.TryGetValue(sourceAnimator, out System.Action callback)) return;
        _pendingChargeFireCallbacks.Remove(sourceAnimator);
        callback?.Invoke();
    }
}
