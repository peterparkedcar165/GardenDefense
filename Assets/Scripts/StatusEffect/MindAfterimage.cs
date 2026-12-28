using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// the afterimage of an insect the Poison Shroom's mind attack hits (Tommy, 2026-12-25: "similar to Confusion in
// pokemon", "when it deals the damage, there's an afterimage of the target that grows up and back down"), and his own
// as he attacks ("add the same afterimage on the poison shroom himself the moment he attacks, but with a strength of
// 1.2"): a copy of the sprite that swells to so many times its size and settles back over so many seconds of game time,
// half of them up and half down. as Tommy set it: "make the strength be 1.75", "for the target, make the duration of
// the after image 0.6", "make the afterimages actually render in front of the actual entity" (they were behind it
// before), "the pivot be at their feet, so nothing grows downwards", "the color should be the same as the insect aka
// unchanged", "an opacity of 50%". it wears the frame its body shows, turned as it is, so once it has settled back it
// lies exactly on it, looks the same and needs no fade. an object of its own, following the body, hidden while the body
// is (fog, darkness) and gone with it. one to a body: hit again before it has settled back, it grows again from the
// size it has, so it stays at its 50% (Claude's pick)
public class MindAfterimage : MonoBehaviour
{
    private const float Growth = 1.75f;
    // the highlight of the insect he hits lasts as long (PoisonShroom.OnMindHit)
    public const float Length = 0.6f;
    private const float Opacity = 0.5f;
    // how much further forward than its body it sorts: next to nothing, so it lies over that body and its outline alone, and
    // whatever stands in front of the body covers the afterimage as well
    private const float InFront = 0.001f;

    private static readonly List<MindAfterimage> showing = new List<MindAfterimage>();

    private SpriteRenderer body, copy;
    private SortingGroup sorter;
    private float age, growth, length;

    // how many times its body's size it is right now: up and back down, smoothly
    private float Swell => 1f + (growth - 1f) * Mathf.Sin(Mathf.Clamp01(age / length) * Mathf.PI);

    public static void Show(Insect insect, float growth = Growth) =>
        Show(insect, insect != null && insect.visual != null ? insect.visual.GetComponent<SpriteRenderer>() : null, growth, Length);

    // body: the renderer the entity is drawn with. length: the seconds it takes, up and back down
    public static void Show(Entity entity, SpriteRenderer body, float growth, float length)
    {
        if (entity == null || body == null || body.sprite == null) return;
        foreach (MindAfterimage running in showing)
            if (running != null && running.body == body) { running.GrowAgain(growth, length); return; }

        GameObject go = new GameObject("Mind Afterimage");
        go.layer = body.gameObject.layer;
        MindAfterimage image = go.AddComponent<MindAfterimage>();
        image.body = body;
        image.growth = growth;
        image.length = length;
        image.sorter = go.AddComponent<SortingGroup>();
        GameObject drawn = new GameObject("Copy");
        drawn.layer = go.layer;
        drawn.transform.SetParent(go.transform, false);
        image.copy = drawn.AddComponent<SpriteRenderer>();
        // the body's own look, not the red flash it wears as it is hit
        image.copy.sharedMaterial = entity.NormalSpriteMaterial != null ? entity.NormalSpriteMaterial : body.sharedMaterial;
        image.Place();
        showing.Add(image);
    }

    private void OnDestroy() => showing.Remove(this);

    // on its way up again from the size it has, to the new one (or to the size it has, when that is the bigger one)
    private void GrowAgain(float to, float over)
    {
        float now = Swell;
        growth = Mathf.Max(to, now);
        length = over;
        age = growth > 1f ? length * Mathf.Asin(Mathf.Clamp01((now - 1f) / (growth - 1f))) / Mathf.PI : 0f;
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (body == null || age >= length) { Destroy(gameObject); return; }
        Place();
    }

    private void Place()
    {
        Transform at = body.transform;
        copy.sprite = body.sprite;
        copy.flipX = body.flipX;
        copy.flipY = body.flipY;
        Color colour = body.color;
        colour.a *= Opacity;
        copy.color = colour;
        copy.enabled = body.enabled;
        copy.forceRenderingOff = body.forceRenderingOff;

        // round its feet: the middle of the bottom of what is drawn of it
        float swell = Swell;
        Rect box = PixelMask.DrawnBox(body.sprite);
        Vector3 feet = new Vector3(body.flipX ? -box.center.x : box.center.x, body.flipY ? -box.yMax : box.yMin, 0f);
        Vector3 scale = at.lossyScale;
        Vector3 toFeet = at.rotation * Vector3.Scale(feet, scale);

        SortInFront(sorter, body, InFront);
        copy.transform.SetPositionAndRotation(at.position + toFeet * (1f - swell), at.rotation);
        copy.transform.localScale = scale * swell;
    }

    // moves a sorting group to where a body is sorted, so much further forward: a hair, and what it holds lies over that body
    // and still under whatever stands in front of it (LitHighlight as well)
    public static void SortInFront(SortingGroup sorter, SpriteRenderer body, float by)
    {
        float sortY = SortedAt(body, out int layer, out int order);
        sorter.sortingLayerID = layer;
        sorter.sortingOrder = order;
        Vector3 at = body.transform.position;
        sorter.transform.position = new Vector3(at.x, sortY - by, at.z);
    }

    // where a body is sorted: its layer, its order and how far up (its own group's, under tree tops). FriendFoeOutlines puts its
    // line a hair behind that
    public static float SortedAt(SpriteRenderer body, out int layer, out int order)
    {
        SortingGroup group = body.GetComponentInParent<SortingGroup>();
        bool grouped = group != null && group.enabled;
        layer = grouped ? group.sortingLayerID : body.sortingLayerID;
        order = grouped ? group.sortingOrder : body.sortingOrder;
        return grouped ? group.transform.position.y
            : body.spriteSortPoint == SpriteSortPoint.Pivot ? body.transform.position.y : body.bounds.center.y;
    }
}
