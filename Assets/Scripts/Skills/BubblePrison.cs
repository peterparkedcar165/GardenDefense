using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// the Waterlily's skill: a big bubble that grows over her head, flies to the aimed spot and traps what it lands on. since 2027-01-01 (Tommy, GD -
// Waterlily Water Prompt: "the size of the bubble should be equal to its area of effect") it is worked out by WaterlilyWater.hlsl at every
// size, drops are drawn into it as it grows and fall from it as it flies, and where it lands it bursts, with two rings along the ground,
// drops and little bubbles
public class BubblePrison : MonoBehaviour
{
    private float trapRadius;
    private float duration;
    private float damageTakenBonus;
    private Plant source;
    private Vector3 targetPosition;
    private Transform shadow;
    private const float travelSpeed = 4f;
    private const float minTravelTime = 1f;
    private const float arcPeakHeight = 1.1f;
    private const float arcRiseEnd = 0.5f;

    // the screen jolts when the bubble lands (Tommy, 2026-12-24: "a shake equal to the acorn's shield, for the waterlily's
    // skill, when it lands"): ScreenShake.Bump, as far in game pixels and as long to settle as the acorn knight's shield hit
    [Header("Screen Shake")]
    [Tooltip("how far the view jolts, in game pixels, when the bubble lands")]
    [SerializeField] private float landShakePixels = 4f;
    [Tooltip("seconds the jolt takes to settle (0: a single frame)")]
    [SerializeField] private float landShakeSeconds = 0.2f;

    // her skill (Tommy, 2026-12-22): the bubble grows over her head while she charges, from nothing to full size (Charge, then
    // SetGrowth as the cast goes on), and fires once it is full (Fire). it sits at her ground spot, its drawn bubble lifted to
    // her head, so its shadow grows on the ground under her and travels along the ground. gone if she dies or is removed before
    // it fires
    private bool fired;
    private float grown;

    // half as wide as the aiming circle, in game pixels. the bubble, its shadow and the rings on the ground all go by it
    private float radius;
    // the point of the bubble that sits on its spot, as a share of its height from its bottom (Tommy, 2026-12-22: not its
    // middle). that spot (anchor, local to the prison) is over her head while it grows, so it grows upward from there, then goes
    // down to the target with the shadow under it
    private float anchorShare = 0.1f;
    private Vector3 anchor;

    private WaterPiece bubble;
    private float solid = 0.65f;
    private int ownLayer, ownOrder, groundLayer, groundOrder;
    private int layer, order;
    private Vector3 fullShadowScale;
    private float clock, drawnInDebt, fallDebt;
    private SoundEffect landSound;

    // the picture's numbers, Tommy's
    private const float Wobble = 0.02f, Turns = 5f;
    private const float DrawnInASecond = 46f, DrawnInUntil = 0.75f, FallASecond = 32f;
    private const float PopSeconds = 0.3f, SecondSplash = 0.72f, SecondSplashAfter = 0.14f;
    private const float DropsAtStart = 60f, BubblesAtStart = 36f, StartRadius = 64f;

    // the middle of the drawn bubble, in game pixels in the world
    private Vector2 Middle => (Vector2)(transform.position + anchor) * GlowArt.PixelsPerTile + Vector2.up * (radius * grown * (1f - 2f * anchorShare));
    // the spot over her head while it grows
    private Vector2 Head => (Vector2)(transform.position + anchor) * GlowArt.PixelsPerTile;

    // at the start of her cast: the bubble at her ground spot, drawn at chargePoint (over her head), size 0. it is drawn over her until
    // it fires
    public void Charge(Vector3 target, float trapRadius, Vector3 chargePoint, Plant source)
    {
        this.targetPosition = target;
        this.trapRadius = trapRadius;
        this.source = source;
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = ignoreLayer;

        float width = SkillTargetingManager.instance != null ? SkillTargetingManager.instance.CircleWidth(trapRadius) : 2f * trapRadius;
        radius = width * 0.5f * GlowArt.PixelsPerTile;

        // the old picture is off, it says where the bubble is sorted among the insects
        Transform visual = transform.Find("Visual");
        SpriteRenderer old = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (old != null)
        {
            ownLayer = old.sortingLayerID;
            ownOrder = old.sortingOrder;
        }
        if (visual != null) visual.gameObject.SetActive(false);

        shadow = transform.Find("Shadow");
        SpriteRenderer shade = shadow != null ? shadow.GetComponent<SpriteRenderer>() : null;
        if (shadow != null) fullShadowScale = shadow.localScale;
        if (shade != null)
        {
            groundLayer = shade.sortingLayerID;
            groundOrder = shade.sortingOrder;
            FitShadow(shade, width);
        }

        if (source != null && source.data is WaterlilyData data)
        {
            landSound = data.prisonLandSound;
            anchorShare = Mathf.Clamp01(data.prisonAnchorFromBottom);
            solid = 1f - Mathf.Clamp01(data.prisonProjectileTransparency);
        }

        SpriteRenderer her = source != null ? source.MainRenderer : null;
        layer = her != null ? her.sortingLayerID : ownLayer;
        order = her != null ? her.sortingOrder + 1 : ownOrder;
        bubble = WaterDrops.Take(layer, order);
        anchor = (Vector2)(chargePoint - transform.position);
        SetGrowth(0f);
    }

    // the shadow at full size as wide as the aiming circle, by its drawn pixels (PixelMask.DrawnBox), keeping its flatness (Tommy,
    // 2026-12-22)
    private void FitShadow(SpriteRenderer shade, float width)
    {
        float drawn = PixelMask.DrawnBox(shade.sprite).width;
        if (drawn <= 0f || width <= 0f) return;
        Vector3 was = shadow.localScale;
        float x = width / Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x)) / drawn;
        float flatness = Mathf.Abs(was.x) > 0.0001f ? was.y / Mathf.Abs(was.x) : 1f;
        fullShadowScale = new Vector3(x, x * flatness, was.z);
    }

    // how far it has grown, 0 to 1, as her cast goes on
    public void SetGrowth(float grown)
    {
        this.grown = Mathf.Clamp01(grown);
        if (shadow != null) shadow.localScale = fullShadowScale * this.grown;
    }

    // full size: it flies to the target and traps what it lands on, sorted among the insects from then on
    public void Fire(float duration, float damageTakenBonus)
    {
        if (fired) return;
        fired = true;
        layer = ownLayer;
        order = ownOrder;
        bubble?.Sort(layer, order);
        this.duration = duration;
        this.damageTakenBonus = damageTakenBonus;
        SetGrowth(1f);
        StartCoroutine(BubbleRoutine());
    }

    private void Update()
    {
        if (!fired && (source == null || !source.IsAlive)) Destroy(gameObject);
    }

    // once it has its place and its size for this frame. it waits while she is Frozen Solid, until it has left her
    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (bubble == null || seconds <= 0f || !fired && source != null && source.IsFrozenSolid) return;
        clock += seconds;
        bubble.Bubble(Middle, radius * grown, Wobble, Turns * clock, solid);
        if (!fired && grown < DrawnInUntil)
            for (drawnInDebt += DrawnInASecond * seconds; drawnInDebt >= 1f; drawnInDebt -= 1f)
                WaterDrops.DrawIn(Head + Vector2.up * (radius * Mathf.Lerp(0.35f, 0.85f, grown)), Random.Range(0f, Mathf.PI * 2f), Random.Range(0.6f, 1.1f) * radius + 14f,
                    Random.Range(0.6f, 1.8f), Random.Range(0.3f, 0.5f), layer, order + 1);
        if (fired)
            for (fallDebt += FallASecond * seconds; fallDebt >= 1f; fallDebt -= 1f)
                WaterDrops.Throw(Middle + new Vector2(Random.Range(-0.5f, 0.5f), -Random.Range(0.5f, 0.9f)) * radius, new Vector2(0f, -20f), 0f, 300f,
                    Random.Range(0.3f, 0.7f), layer, order + 1);
    }

    private void OnDestroy() => WaterDrops.Give(ref bubble);

    private IEnumerator BubbleRoutine()
    {
        float totalDistance = Vector3.Distance(transform.position, targetPosition);
        float speed = Mathf.Min(travelSpeed, totalDistance / minTravelTime);
        // its anchor leaves her head and ends on the ground at the target
        Vector3 start = anchor;

        // travel with parabolic arc
        while (Vector3.Distance(transform.position, targetPosition) > 0.05f)
        {
            transform.position = Vector3.MoveTowards(transform.position, targetPosition, speed * Time.deltaTime);

            if (totalDistance > 0f)
            {
                float progress = 1f - (Vector3.Distance(transform.position, targetPosition) / totalDistance);
                float arcY;
                if (progress < arcRiseEnd)
                    arcY = Mathf.Sin(progress / arcRiseEnd * Mathf.PI * 0.5f) * arcPeakHeight;
                else
                    arcY = Mathf.Cos((progress - arcRiseEnd) / (1f - arcRiseEnd) * Mathf.PI * 0.5f) * arcPeakHeight;
                anchor = new Vector3(Mathf.Lerp(start.x, 0f, progress), arcY + Mathf.Lerp(start.y, 0f, progress), start.z);
            }

            yield return null;
        }

        transform.position = targetPosition;
        anchor = new Vector3(0f, 0f, start.z);

        // impact: traps what it lands on, no damage (Tommy, 2026-11-28: the impact damage is gone), splashes and jolts the
        // screen, whether it caught anything or not
        ImpactInsects();
        Splash();
        // its splash sound (Tommy, 2026-12-25), kept with her data from the start so it plays even if she died while it flew
        if (landSound != null) SfxPlayer.Play(landSound, transform.position);
        ScreenShake.Bump(landShakePixels, landShakeSeconds);

        Destroy(gameObject);
    }

    // it bursts where it was, two rings open along the ground under the insects, drops fly out over its area and lie where they come
    // down, and little bubbles rise from it
    private void Splash()
    {
        Vector2 spot = (Vector2)transform.position * GlowArt.PixelsPerTile;
        WaterDrops.Pop(Middle, radius, PopSeconds, layer, order);
        WaterDrops.Splash(spot, radius, 0f, groundLayer, groundOrder);
        WaterDrops.Splash(spot, radius * SecondSplash, SecondSplashAfter, groundLayer, groundOrder);

        float area = radius / StartRadius * (radius / StartRadius);
        for (int i = Mathf.RoundToInt(DropsAtStart * area); i > 0; i--)
        {
            float q = Random.Range(0f, Mathf.PI * 2f), x = Mathf.Cos(q), y = Mathf.Sin(q), speed = Random.Range(0.3f, 1f) * 3f * radius;
            WaterDrops.ThrowOnGround(spot + new Vector2(x * 0.5f, y * 0.25f) * radius, new Vector2(x * speed, y * speed * 0.4f + Random.Range(50f, 170f)), 1.4f, 420f,
                Random.Range(0.6f, 1.1f), spot.y + y * 0.5f * radius - 6f, layer, order + 1);
        }
        for (int i = Mathf.RoundToInt(BubblesAtStart * area); i > 0; i--)
            WaterDrops.Bubble(spot + new Vector2(Random.Range(-0.85f, 0.85f), Random.Range(0f, 0.5f)) * radius, new Vector2(0f, Random.Range(6f, 30f)), 0f,
                Random.Range(0.8f, 1.8f), 1f, Random.Range(0f, 0.5f), layer, order + 1);
    }

    private void ImpactInsects()
    {
        // round the aimed spot, where the anchor and shadow landed (the drawn bubble's middle is above it)
        Transform center = transform;
        List<Insect> snapshot = new List<Insect>(Insect.allInsects);
        foreach (Insect insect in snapshot)
        {
            if (insect == null || !insect.IsAlive) continue;
            if (Vector3.Distance(center.position, insect.transform.position) <= trapRadius)
            {
                // skill max bonus: insects rise while trapped (fall damage when it ends) and the
                // pop leaves everything inside at full Soaked stacks
                bool maxed = source is Waterlily wl && wl.IsPath3Maxed;
                insect.ApplyEffect(new BubblePrisonEffect(insect, duration, 1, source, maxed, damageTakenBonus, maxed));
            }
        }
    }
}
