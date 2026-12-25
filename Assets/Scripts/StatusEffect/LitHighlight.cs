using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// a slight highlight round an entity that comes up and goes again, lit like its body: dim at night, unlike the outlines of
// what is selected or targeted, which the lights don't touch (Tommy, 2026-12-25: "when the poison shroom attacks, please
// give it a slight pink highlight. (affected by light)", then "the same pink highlight on the poison shroom on the attack, i
// want it on the targeted insect too when it gets attacked"). a rim round what its body draws, weaker further out
// (PixelMask.Rim), as wide on every body: RimPixels where 64 pixels make a tile, whatever the art and the size it is drawn at.
// in the body's own lit material and at most Strength strong (Claude's picks). while the body wears an outline, the white one
// of a selected plant or the purple one of his target, it lies round that one, which would swallow it. it lies over the body's
// afterimage (MindAfterimage), which would hide it. an object of its own, following the body and the frame it shows, hidden
// while the body is (fog, darkness) and gone with it. one to a body: set off again while it shows, it comes up again from
// the strength it has
public class LitHighlight : MonoBehaviour
{
    private const float RimPixels = 2f, PixelsPerTile = 64f;
    private const float Strength = 0.6f;
    // further forward than the afterimage, both next to nothing, so whatever stands in front of the body covers it too
    private const float InFront = 0.002f;

    private static readonly List<LitHighlight> showing = new List<LitHighlight>();

    private Entity entity;
    private SpriteRenderer body, rim;
    private SortingGroup sorter;
    private Color colour;
    private float age, length;
    // how big the body was drawn as it was set off, so a body changing size doesn't have its rim made anew every frame
    private float size;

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
        highlight.size = Mathf.Max(0.01f, Mathf.Abs(body.transform.lossyScale.x));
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
        rim.sprite = body.sprite != null ? RimOf(body.sprite) : null;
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

    // the insects' art runs from about 41 pixels a tile to 1400: the rim of a painted one is made on a grid of about 64 a tile
    private Sprite RimOf(Sprite sprite)
    {
        float perTile = sprite.pixelsPerUnit / size;
        int grid = Mathf.Max(1, Mathf.RoundToInt(perTile / PixelsPerTile));
        int width = Mathf.Max(1, Mathf.RoundToInt(RimPixels * perTile / grid / PixelsPerTile));
        int outline = entity != null ? Mathf.RoundToInt(entity.OutlineReach * sprite.pixelsPerUnit / grid) : 0;
        return PixelMask.Rim(sprite, width, outline, grid);
    }
}
