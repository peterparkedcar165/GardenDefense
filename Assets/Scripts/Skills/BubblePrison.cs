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
    // at half her animation speed (prisonFrameTime). it is scaled so the drawn bubble is as wide as the targeting
    // circle, twice the trap radius, its shadow growing with it (Tommy, 2026-12-22), and it is as see through as her
    // data's transparency bar, read every frame. without those frames it keeps the old 16 px bubble at scale 4, scaling up
    private Sprite[] appearFrames, holdFrames;
    private float frameTime = 0.1f;
    private SpriteRenderer visualRenderer;
    private WaterlilyData lookData;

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
            lookData = data;
            float size = SizeToCircle(data, holdFrames[0]);
            visual.localScale = Vector3.one * size;
            Transform shadow = transform.Find("Shadow");
            if (shadow != null) shadow.localScale *= size;
            StartCoroutine(Animate());
        }
        else
            StartCoroutine(SpawnScale());
    }

    // the scale that makes the drawn bubble (prisonBubbleDrawnPixels of its frame) as wide as the targeting circle
    private float SizeToCircle(WaterlilyData data, Sprite frame)
    {
        float ppu = frame != null ? frame.pixelsPerUnit : 64f;
        float drawnWidth = Mathf.Max(1f, data.prisonBubbleDrawnPixels) / ppu;
        return trapRadius > 0f ? 2f * trapRadius / drawnWidth : 1f;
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
            float alpha = 1f - Mathf.Clamp01(lookData != null ? lookData.prisonBubbleTransparency : 0f);
            Color tint = visualRenderer.color;
            if (!Mathf.Approximately(tint.a, alpha)) { tint.a = alpha; visualRenderer.color = tint; }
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
