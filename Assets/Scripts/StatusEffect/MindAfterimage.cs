using UnityEngine;
using UnityEngine.Rendering;

// the afterimage of an insect the Poison Shroom's mind attack hits (Tommy, 2026-12-25: "similar to Confusion in pokemon",
// "when it deals the damage, there's an afterimage of the target that grows up and back down"): a copy of its sprite that
// swells to Growth times its size and settles back over Length seconds of game time. as Tommy set it: "rendered behind the
// actual target", "the pivot be at their feet, so nothing grows downwards", "the color should be the same as the insect aka
// unchanged", "an opacity of 50%". it wears the frame the insect shows, turned as it is, so once it has settled back it is
// exactly behind the insect and needs no fade. an object of its own, following the insect as it walks, hidden while the
// insect is (fog, darkness) and gone with it. the size and the time are Claude's (proposal)
public class MindAfterimage : MonoBehaviour
{
    private const float Growth = 1.5f;
    private const float Length = 0.4f;
    private const float Opacity = 0.5f;
    // how much further back than the insect it sorts: next to nothing, so only the insect itself comes in front of it
    private const float Behind = 0.001f;

    private SpriteRenderer body, copy;
    private SortingGroup sorter;
    private float age, growth;

    public static void Show(Insect insect, float growth = Growth)
    {
        SpriteRenderer body = insect != null && insect.visual != null ? insect.visual.GetComponent<SpriteRenderer>() : null;
        if (body == null || body.sprite == null) return;
        GameObject go = new GameObject("Mind Afterimage");
        go.layer = body.gameObject.layer;
        MindAfterimage image = go.AddComponent<MindAfterimage>();
        image.body = body;
        image.growth = growth;
        image.sorter = go.AddComponent<SortingGroup>();
        GameObject drawn = new GameObject("Copy");
        drawn.layer = go.layer;
        drawn.transform.SetParent(go.transform, false);
        image.copy = drawn.AddComponent<SpriteRenderer>();
        // the insect's own look, not the red flash it wears as it is hit
        image.copy.sharedMaterial = insect.NormalSpriteMaterial != null ? insect.NormalSpriteMaterial : body.sharedMaterial;
        image.Place();
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (body == null || age >= Length) { Destroy(gameObject); return; }
        Place();
    }

    private void Place()
    {
        Transform insect = body.transform;
        copy.sprite = body.sprite;
        copy.flipX = body.flipX;
        copy.flipY = body.flipY;
        Color colour = body.color;
        colour.a *= Opacity;
        copy.color = colour;
        copy.enabled = body.enabled;
        copy.forceRenderingOff = body.forceRenderingOff;

        // up and back down, smoothly, round its feet: the middle of the bottom of what is drawn of it
        float swell = 1f + (growth - 1f) * Mathf.Sin(Mathf.Clamp01(age / Length) * Mathf.PI);
        Rect box = PixelMask.DrawnBox(body.sprite);
        Vector3 feet = new Vector3(body.flipX ? -box.center.x : box.center.x, body.flipY ? -box.yMax : box.yMin, 0f);
        Vector3 scale = insect.lossyScale;
        Vector3 toFeet = insect.rotation * Vector3.Scale(feet, scale);

        // sorted where the insect is (its own group's place, under tree tops), a hair further back
        SortingGroup group = body.GetComponentInParent<SortingGroup>();
        bool grouped = group != null && group.enabled;
        sorter.sortingLayerID = grouped ? group.sortingLayerID : body.sortingLayerID;
        sorter.sortingOrder = grouped ? group.sortingOrder : body.sortingOrder;
        float sortY = grouped ? group.transform.position.y
            : body.spriteSortPoint == SpriteSortPoint.Pivot ? insect.position.y : body.bounds.center.y;
        transform.position = new Vector3(insect.position.x, sortY + Behind, insect.position.z);
        copy.transform.SetPositionAndRotation(insect.position + toFeet * (1f - swell), insect.rotation);
        copy.transform.localScale = scale * swell;
    }
}
