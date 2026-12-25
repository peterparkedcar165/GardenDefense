using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class BubblePrison : MonoBehaviour
{
    private float trapRadius;
    private float duration;
    private float damageTakenBonus;
    private Plant source;
    private Vector3 targetPosition;
    private Transform visual;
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

    // her skill (Tommy, 2026-12-22): the bubble grows over her head while she charges, from nothing to full size, scaled
    // (Charge, then SetGrowth as the cast goes on), and fires once it is full (Fire). it sits at her ground spot, its
    // drawn bubble lifted to her head, so its shadow grows on the ground under her and travels along the ground. gone
    // if she dies or is removed before it fires
    private bool fired;

    // its look, Tommy's big bubble (2026-12-18), from her data: its hold frames loop the whole time at half her
    // animation speed (prisonFrameTime); the appear frames aren't used, the growth is scale only. at full size the
    // drawn bubble, its ground shadow and the targeting circle are exactly as wide (Tommy, 2026-12-22), each measured by
    // its drawn pixels (PixelMask.DrawnBox), the shadow keeping its flatness. it is 15% see through, flat
    // (prisonProjectileTransparency; the bar for the bubbles round trapped insects doesn't touch it). without those
    // frames it keeps the old 16 px bubble at scale 4
    private Sprite[] holdFrames;
    private float frameTime = 0.1f;
    private SpriteRenderer visualRenderer;
    // while it charges it is drawn just over her cast's white glow (DrawOver); its own order back once it fires
    private int ownOrder, ownLayer;
    private bool drawingOver;
    private Vector3 fullVisualScale, fullShadowScale;

    // the point of the drawn bubble that sits on its spot, towards its bottom (Tommy, 2026-12-22: not its middle;
    // prisonAnchorFromBottom of its drawn height up from its bottom edge), in the sprite's own units round its pivot.
    // that spot (anchor, local to the prison) is over her head while it grows, so it grows upward from there, then
    // goes down to the target with the shadow under it. the old bubble keeps its middle there
    private Vector2 spriteAnchor;
    private Vector3 anchor;

    // the splash when it lands (Tommy, 2026-12-22: lots of water particles), her bubble's hit burst (little bubbles)
    // played three times, kept from the start so it still splashes if she dies while it flies: a ring thrown out along
    // the ground to the trap radius, bubbles floating up over the trap area (they're bubbles: they float, they don't
    // fall like drops), and bubbles evenly round the big bubble's outline where it pops, showing its roundness
    private GameObject splashPrefab;
    private SoundEffect landSound;
    private int splashRing = 150, splashFloat = 100, splashOutline = 80;
    private const float RingLifetime = 0.7f;
    private static Gradient _fade;
    // the drawn bubble's box in its sprite's units (PixelMask.DrawnBox), for where its outline is when it pops
    private Rect drawnBox;

    // at the start of her cast: the bubble at her ground spot, drawn at chargePoint (the bubble over her head), size 0
    public void Charge(Vector3 target, float trapRadius, Vector3 chargePoint, Plant source)
    {
        this.targetPosition = target;
        this.trapRadius = trapRadius;
        this.source = source;
        visual = transform.Find("Visual");
        shadow = transform.Find("Shadow");
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = ignoreLayer;

        fullVisualScale = visual != null ? visual.localScale : Vector3.one;
        fullShadowScale = shadow != null ? shadow.localScale : Vector3.one;
        WaterlilyData data = source != null ? source.data as WaterlilyData : null;
        visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (source is Waterlily lily) splashPrefab = lily.SplashParticlePrefab;
        if (data != null) landSound = data.prisonLandSound;
        if (data != null)
        {
            splashRing = Mathf.Max(0, data.prisonSplashRingParticles);
            splashFloat = Mathf.Max(0, data.prisonSplashFloatParticles);
            splashOutline = Mathf.Max(0, data.prisonSplashOutlineParticles);
        }
        if (data != null && data.prisonHoldFrames != null && data.prisonHoldFrames.Length > 0 && visualRenderer != null)
        {
            holdFrames = data.prisonHoldFrames;
            frameTime = Mathf.Max(0.01f, data.prisonFrameTime);
            visualRenderer.sprite = holdFrames[0];
            FitToCircle();
            Rect drawn = PixelMask.DrawnBox(holdFrames[0]);
            drawnBox = drawn;
            spriteAnchor = new Vector2(drawn.center.x, drawn.yMin + drawn.height * Mathf.Clamp01(data.prisonAnchorFromBottom));
            Color tint = visualRenderer.color;
            tint.a = 1f - Mathf.Clamp01(data.prisonProjectileTransparency);
            visualRenderer.color = tint;
            StartCoroutine(Animate());
        }

        Vector3 lift = chargePoint - transform.position;
        anchor = new Vector3(lift.x, lift.y, visual != null ? visual.localPosition.z : 0f);
        SetGrowth(0f);
    }

    // the drawn bubble placed so its anchor point is on the anchor spot, at its present scale
    private void PlaceVisual()
    {
        if (visual == null) return;
        Vector3 scale = visual.localScale;
        visual.localPosition = new Vector3(anchor.x - spriteAnchor.x * scale.x, anchor.y - spriteAnchor.y * scale.y, anchor.z);
    }

    // how far it has grown, 0 to 1, as her cast goes on
    public void SetGrowth(float grown)
    {
        grown = Mathf.Clamp01(grown);
        if (visual != null) visual.localScale = fullVisualScale * grown;
        if (shadow != null) shadow.localScale = fullShadowScale * grown;
        PlaceVisual();
    }

    // drawn just in front of this renderer while it charges (Tommy, 2026-12-24: her cast's white circle behind the bubble;
    // they were on the same layer and order, so either could come out on top)
    public void DrawOver(SpriteRenderer under)
    {
        if (visualRenderer == null || under == null) return;
        if (!drawingOver)
        {
            ownLayer = visualRenderer.sortingLayerID;
            ownOrder = visualRenderer.sortingOrder;
            drawingOver = true;
        }
        visualRenderer.sortingLayerID = under.sortingLayerID;
        visualRenderer.sortingOrder = under.sortingOrder + 1;
    }

    // full size: it flies to the target and traps what it lands on, sorted again as it always was among the insects
    public void Fire(float duration, float damageTakenBonus)
    {
        if (fired) return;
        fired = true;
        if (drawingOver && visualRenderer != null)
        {
            visualRenderer.sortingLayerID = ownLayer;
            visualRenderer.sortingOrder = ownOrder;
            drawingOver = false;
        }
        this.duration = duration;
        this.damageTakenBonus = damageTakenBonus;
        SetGrowth(1f);
        StartCoroutine(BubbleRoutine());
    }

    private void Update()
    {
        if (!fired && (source == null || !source.IsAlive)) Destroy(gameObject);
    }

    // the full size scales: the drawn bubble (its full hold frame) and its shadow as wide as the targeting circle
    private void FitToCircle()
    {
        float width = SkillTargetingManager.instance != null ? SkillTargetingManager.instance.CircleWidth(trapRadius) : 2f * trapRadius;
        if (width <= 0f) return;
        float rootScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));

        float bubble = PixelMask.DrawnBox(holdFrames[0]).width;
        if (bubble > 0f) fullVisualScale = Vector3.one * (width / rootScale / bubble);

        SpriteRenderer shadowRenderer = shadow != null ? shadow.GetComponent<SpriteRenderer>() : null;
        float drawn = shadowRenderer != null ? PixelMask.DrawnBox(shadowRenderer.sprite).width : 0f;
        if (drawn <= 0f) return;
        Vector3 was = shadow.localScale;
        float x = width / rootScale / drawn;
        float flatness = Mathf.Abs(was.x) > 0.0001f ? was.y / Mathf.Abs(was.x) : 1f;
        fullShadowScale = new Vector3(x, x * flatness, was.z);
    }

    private IEnumerator Animate()
    {
        float elapsed = 0f;
        while (true)
        {
            Sprite sprite = holdFrames[Mathf.FloorToInt(elapsed / frameTime) % holdFrames.Length];
            if (visualRenderer.sprite != sprite) visualRenderer.sprite = sprite;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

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

            if (visual is not null && totalDistance > 0f)
            {
                float progress = 1f - (Vector3.Distance(transform.position, targetPosition) / totalDistance);
                float arcY;
                if (progress < arcRiseEnd)
                    arcY = Mathf.Sin(progress / arcRiseEnd * Mathf.PI * 0.5f) * arcPeakHeight;
                else
                    arcY = Mathf.Cos((progress - arcRiseEnd) / (1f - arcRiseEnd) * Mathf.PI * 0.5f) * arcPeakHeight;
                anchor = new Vector3(Mathf.Lerp(start.x, 0f, progress), arcY + Mathf.Lerp(start.y, 0f, progress), start.z);
                PlaceVisual();
            }

            yield return null;
        }

        transform.position = targetPosition;
        anchor = new Vector3(0f, 0f, start.z);
        PlaceVisual();

        // impact: traps what it lands on, no damage (Tommy, 2026-11-28: the impact damage is gone), splashes and jolts the
        // screen, whether it caught anything or not
        ImpactInsects();
        Splash();
        // its splash sound (Tommy, 2026-12-25), kept with her data from the start so it plays even if she died while it flew
        if (landSound != null) SfxPlayer.Play(landSound, transform.position);
        ScreenShake.Bump(landShakePixels, landShakeSeconds);

        Destroy(gameObject);
    }

    private void Splash()
    {
        if (splashPrefab == null) return;
        Vector3 at = transform.position;

        // the ring: out along the ground, stopping at the trap radius
        if (splashRing > 0)
        {
            ParticleSystem ring = SplashSystem(at, splashRing);
            if (ring != null)
            {
                var main = ring.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
                ParticleRadiusFit.FitBurstToRadius(ring, trapRadius, RingLifetime);
                ring.Play();
            }
        }

        // floating: little bubbles all over the area, drifting a little and rising slowly as they fade
        if (splashFloat > 0)
        {
            ParticleSystem floating = SplashSystem(at, splashFloat);
            if (floating != null)
            {
                Float(floating, new ParticleSystem.MinMaxCurve(1f, 1.8f), new ParticleSystem.MinMaxCurve(0.05f, 0.3f), -0.08f);
                var main = floating.main;
                main.startDelay = new ParticleSystem.MinMaxCurve(0f, 0.25f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
                var shape = floating.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.05f, trapRadius * 0.8f);
                shape.radiusThickness = 1f;
                shape.arc = 360f;
                shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
                floating.Play();
            }
        }

        // the outline: little bubbles evenly round where the big bubble was drawn, drifting outward and up
        if (splashOutline > 0 && visual != null)
        {
            Vector3 middle;
            float radius;
            if (drawnBox.width > 0f)
            {
                middle = visual.TransformPoint(drawnBox.center);
                radius = drawnBox.width * 0.5f * Mathf.Abs(visual.lossyScale.x);
            }
            else
            {
                Bounds drawn = visualRenderer != null ? visualRenderer.bounds : new Bounds(at, Vector3.one * trapRadius * 2f);
                middle = drawn.center;
                radius = drawn.extents.x;
            }
            middle.z = at.z;
            ParticleSystem outline = SplashSystem(middle, splashOutline);
            if (outline != null)
            {
                Float(outline, new ParticleSystem.MinMaxCurve(0.9f, 1.5f), new ParticleSystem.MinMaxCurve(0.2f, 0.6f), -0.06f);
                var main = outline.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.22f);
                var shape = outline.shape;
                shape.enabled = true;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = Mathf.Max(0.05f, radius);
                shape.radiusThickness = 0f;
                shape.arc = 360f;
                shape.arcMode = ParticleSystemShapeMultiModeValue.BurstSpread;
                outline.Play();
            }
        }
    }

    // bubbles that float: rising slowly (a little gravity turned upward), wobbling side to side, fading from halfway
    private static void Float(ParticleSystem ps, ParticleSystem.MinMaxCurve lifetime, ParticleSystem.MinMaxCurve speed, float gravity)
    {
        var main = ps.main;
        main.startLifetime = lifetime;
        main.startSpeed = speed;
        main.gravityModifier = gravity;
        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = false;
        var noise = ps.noise;
        noise.enabled = true;
        noise.separateAxes = false;
        noise.strength = 0.3f;
        noise.frequency = 0.6f;
        noise.scrollSpeed = 0.4f;
        noise.damping = true;
        noise.quality = ParticleSystemNoiseQuality.Low;
        var color = ps.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(Fade());
    }

    // one copy of her bubble's hit burst at the spot, stopped and emptied so it can be set up, bursting count droplets
    // at once, gone once they have all faded
    private ParticleSystem SplashSystem(Vector3 at, int count)
    {
        GameObject obj = Instantiate(splashPrefab, at, Quaternion.identity);
        ParticleSystem ps = obj.GetComponent<ParticleSystem>();
        if (ps == null) { Destroy(obj); return null; }
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.maxParticles = Mathf.Max(main.maxParticles, count);
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Min(count, short.MaxValue)) });
        // the prefab halves its droplets' speed here (speed modifier 0.5), which would stop the ring at half the trap
        // radius and keep the spray near the ground; nothing else in it moves them
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = false;
        Destroy(obj, main.duration + 2.5f);
        return ps;
    }

    // full until halfway through a droplet's life, then fading out, like the ring's (ParticleRadiusFit)
    private static Gradient Fade()
    {
        if (_fade != null) return _fade;
        _fade = new Gradient();
        _fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        return _fade;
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
