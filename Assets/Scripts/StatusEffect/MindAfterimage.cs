using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// the afterimage of an insect the Poison Shroom's mind attack hits (Tommy, 2026-12-25: "similar to Confusion in
// pokemon", "when it deals the damage, there's an afterimage of the target that grows up and back down"), and his own
// as he attacks ("add the same afterimage on the poison shroom himself the moment he attacks, but with a strength of
// 1.2"): a copy of the sprite that swells to so many times its size and settles back over so many seconds of game time,
// half of them up and half down. as Tommy set it: "make the strength be 1.75", "for the afterimage on the target, let's
// make the total 0.4", "rendered behind the actual target", "the pivot be at their feet, so nothing grows downwards",
// "the color should be the same as the insect aka unchanged", "an opacity of 50%". it wears the frame its body shows,
// turned as it is, so once it has settled back it is exactly behind it and needs no fade. an object of its own,
// following the body, hidden while the body is (fog, darkness) and gone with it. one to a body: hit again before it has
// settled back, it grows again from the size it has, so it stays at its 50% (Claude's pick)
public class MindAfterimage : MonoBehaviour
{
    private const float Growth = 1.75f;
    private const float Length = 0.4f;
    private const float Opacity = 0.5f;
    // how much further back than its body it sorts: next to nothing, so only the body itself comes in front of it. behind an
    // insect's outline it is a little more than the outline is thick, as each copy the outline is made of sorts on its own
    private const float Behind = 0.001f, BehindOutline = 0.06f;

    private static readonly List<MindAfterimage> showing = new List<MindAfterimage>();

    private Entity entity;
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
        image.entity = entity;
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

        // sorted where the body is (its own group's place, under tree tops), a hair further back. an outlined insect's outline
        // lies one order under it (Entity.SetHighlight): then it goes behind that too, so the outline stays clear (Claude's
        // pick). a plant's own white one doesn't: its range circle lies there as well and would cover the afterimage
        SortingGroup group = body.GetComponentInParent<SortingGroup>();
        bool grouped = group != null && group.enabled;
        bool outlined = !grouped && entity is Insect && entity.IsHighlighted;
        sorter.sortingLayerID = grouped ? group.sortingLayerID : body.sortingLayerID;
        sorter.sortingOrder = grouped ? group.sortingOrder : outlined ? body.sortingOrder - 1 : body.sortingOrder;
        float sortY = grouped ? group.transform.position.y
            : body.spriteSortPoint == SpriteSortPoint.Pivot ? at.position.y : body.bounds.center.y;
        transform.position = new Vector3(at.position.x, sortY + (outlined ? BehindOutline : Behind), at.position.z);
        copy.transform.SetPositionAndRotation(at.position + toFeet * (1f - swell), at.rotation);
        copy.transform.localScale = scale * swell;
    }
}
