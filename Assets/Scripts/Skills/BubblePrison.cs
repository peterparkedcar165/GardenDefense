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
    private const float travelSpeed = 4f;
    private const float minTravelTime = 1f;
    private const float arcPeakHeight = 1.1f;
    private const float arcRiseEnd = 0.5f;
    private const float spawnScaleDuration = 0.3f;

    // its look, Tommy's big bubble (2026-12-18), from her data: it grows over her head as it sets off (its appear frames
    // after the empty first one, in place of the old scale up from nothing), then its hold frames loop while it flies,
    // at half her animation speed (prisonFrameTime). the drawn bubble, its ground shadow and the targeting circle are
    // exactly as wide (Tommy, 2026-12-22), each measured by its drawn pixels (PixelMask.DrawnBox), the shadow keeping
    // its flatness. it is always opaque: the transparency bar is only for the bubbles round trapped insects. without
    // those frames it keeps the old 16 px bubble at scale 4, scaling up
    private Sprite[] appearFrames, holdFrames;
    private float frameTime = 0.1f;
    private SpriteRenderer visualRenderer;

    public void Initialize(Vector3 target, float trapRadius, float duration, float damageTakenBonus, Plant source)
    {
        this.targetPosition = target;
        this.trapRadius = trapRadius;
        this.duration = duration;
        this.damageTakenBonus = damageTakenBonus;
        this.source = source;
        visual = transform.Find("Visual");
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
            t.gameObject.layer = ignoreLayer;
        StartCoroutine(BubbleRoutine());

        WaterlilyData data = source != null ? source.data as WaterlilyData : null;
        visualRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
        if (data != null && data.prisonHoldFrames != null && data.prisonHoldFrames.Length > 0 && visualRenderer != null)
        {
            appearFrames = data.prisonAppearFrames;
            holdFrames = data.prisonHoldFrames;
            frameTime = Mathf.Max(0.01f, data.prisonFrameTime);
            FitToCircle();
            StartCoroutine(Animate());
        }
        else
            StartCoroutine(SpawnScale());
    }

    // the drawn bubble (its full hold frame) and its shadow scaled to the targeting circle's drawn width
    private void FitToCircle()
    {
        float width = SkillTargetingManager.instance != null ? SkillTargetingManager.instance.CircleWidth(trapRadius) : 2f * trapRadius;
        if (width <= 0f) return;
        float rootScale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));

        float bubble = PixelMask.DrawnBox(holdFrames[0]).width;
        if (bubble > 0f) visual.localScale = Vector3.one * (width / rootScale / bubble);

        Transform shadow = transform.Find("Shadow");
        SpriteRenderer shadowRenderer = shadow != null ? shadow.GetComponent<SpriteRenderer>() : null;
        float drawn = shadowRenderer != null ? PixelMask.DrawnBox(shadowRenderer.sprite).width : 0f;
        if (drawn <= 0f) return;
        Vector3 was = shadow.localScale;
        float x = width / rootScale / drawn;
        float flatness = Mathf.Abs(was.x) > 0.0001f ? was.y / Mathf.Abs(was.x) : 1f;
        shadow.localScale = new Vector3(x, x * flatness, was.z);
    }

    private IEnumerator Animate()
    {
        int appearing = appearFrames != null ? Mathf.Max(0, appearFrames.Length - 1) : 0;
        float elapsed = 0f;
        while (true)
        {
            int frame = Mathf.FloorToInt(elapsed / frameTime);
            Sprite sprite = frame < appearing ? appearFrames[1 + frame] : holdFrames[(frame - appearing) % holdFrames.Length];
            if (visualRenderer.sprite != sprite) visualRenderer.sprite = sprite;
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    private IEnumerator SpawnScale()
    {
        Vector3 fullScale = transform.localScale;
        transform.localScale = Vector3.zero;
        float elapsed = 0f;
        while (elapsed < spawnScaleDuration)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(Vector3.zero, fullScale, elapsed / spawnScaleDuration);
            yield return null;
        }
        transform.localScale = fullScale;
    }

    private IEnumerator BubbleRoutine()
    {
        float totalDistance = Vector3.Distance(transform.position, targetPosition);
        float speed = Mathf.Min(travelSpeed, totalDistance / minTravelTime);
        float startY = visual != null ? visual.localPosition.y : 0f;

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
                float baseY = Mathf.Lerp(startY, 0f, progress);
                Vector3 pos = visual.localPosition;
                pos.y = arcY + baseY;
                visual.localPosition = pos;
            }

            yield return null;
        }

        transform.position = targetPosition;
        if (visual != null)
            visual.localPosition = new Vector3(visual.localPosition.x, 0f, visual.localPosition.z);

        // impact: traps what it lands on, no damage (Tommy, 2026-11-28: the impact damage is gone)
        ImpactInsects();

        Destroy(gameObject);
    }

    private void ImpactInsects()
    {
        Transform center = visual ?? transform;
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
