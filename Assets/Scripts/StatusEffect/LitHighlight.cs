using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// a slight highlight round an entity that comes up and goes again, lit like its body: dim at night, unlike the outlines of
// what is selected or targeted, which the lights don't touch (Tommy, 2026-12-25: "when the poison shroom attacks, please
// give it a slight pink highlight. (affected by light)"). a rim RimPixels wide round what its body draws, weaker further out
// (PixelMask.Rim), in the body's own lit material and at most Strength strong (Claude's picks). while the body wears an
// outline, the white one of a selected plant, it lies round that one, which would swallow it. it lies over the body's
// afterimage (MindAfterimage), which would hide it. an object of its own, following the body and the frame it shows, hidden
// while the body is (fog, darkness) and gone with it. one to a body: set off again while it shows, it comes up again from
// the strength it has
public class LitHighlight : MonoBehaviour
{
    private const int RimPixels = 2;
    private const float Strength = 0.6f;
    // further forward than the afterimage, both next to nothing, so whatever stands in front of the body covers it too
    private const float InFront = 0.002f;

    private static readonly List<LitHighlight> showing = new List<LitHighlight>();

    private Entity entity;
    private SpriteRenderer body, rim;
    private SortingGroup sorter;
    private Color colour;
    private float age, length;

    // how much of its strength it has right now: up and back down, smoothly
    private float Glow => Mathf.Sin(Mathf.Clamp01(age / length) * Mathf.PI);

    // body: the renderer the entity is drawn with. length: the seconds of game time it takes, half of them coming up
    public static void Flash(Entity entity, SpriteRenderer body, Color colour, float length)
    {
        if (entity == null || body == null || length <= 0f) return;
        foreach (LitHighlight running in showing)
            if (running != null && running.body == body)
            {
                running.age = length * Mathf.Asin(running.Glow) / Mathf.PI;
                running.length = length;
                running.colour = colour;
                return;
            }

        GameObject go = new GameObject("Lit Highlight");
        go.layer = body.gameObject.layer;
        LitHighlight highlight = go.AddComponent<LitHighlight>();
        highlight.entity = entity;
        highlight.body = body;
        highlight.colour = colour;
        highlight.length = length;
        highlight.sorter = go.AddComponent<SortingGroup>();
        GameObject drawn = new GameObject("Rim");
        drawn.layer = go.layer;
        drawn.transform.SetParent(go.transform, false);
        highlight.rim = drawn.AddComponent<SpriteRenderer>();
        // the body's own look, not the red flash it wears as it is hit
        highlight.rim.sharedMaterial = entity.NormalSpriteMaterial != null ? entity.NormalSpriteMaterial : body.sharedMaterial;
        highlight.Place();
        showing.Add(highlight);
    }

    private void OnDestroy() => showing.Remove(this);

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (body == null || age >= length) { Destroy(gameObject); return; }
        Place();
    }

    private void Place()
    {
        Transform at = body.transform;
        int outline = entity != null && body.sprite != null ? Mathf.RoundToInt(entity.OutlineReach * body.sprite.pixelsPerUnit) : 0;
        rim.sprite = PixelMask.Rim(body.sprite, RimPixels, outline);
        rim.flipX = body.flipX;
        rim.flipY = body.flipY;
        Color now = colour;
        now.a *= Strength * Glow * body.color.a;
        rim.color = now;
        rim.enabled = body.enabled;
        rim.forceRenderingOff = body.forceRenderingOff;
        MindAfterimage.SortInFront(sorter, body, InFront);
        rim.transform.SetPositionAndRotation(at.position, at.rotation);
        rim.transform.localScale = at.lossyScale;
    }
}
