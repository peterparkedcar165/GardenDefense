using UnityEngine;

// the afterimage of an insect the Poison Shroom's mind attack hits (Tommy, 2026-12-25: "similar to Confusion in pokemon",
// "when it deals the damage, there's an afterimage of the target that grows up and back down"): a see through copy of its
// sprite as it is at that moment, washed in psychic violet, swelling round its middle to Growth times its size and back
// over Length seconds of game time, then gone. it stays on the insect as it walks, drawn just in front of it, hidden while
// the insect is (fog, darkness), and is an object of its own, so an insect that dies under it doesn't take it along. the
// colour, size, length and opacity are Claude's (proposal)
public class MindAfterimage : MonoBehaviour
{
    private const float Growth = 1.5f;
    private const float Length = 0.4f;
    private const float Opacity = 0.65f;
    // the last share of it, over which it fades out as it settles back on the insect
    private const float FadeShare = 0.25f;
    // how far the copy's own colours are washed toward the violet
    private const float Wash = 0.55f;
    private static readonly Color Violet = new Color32(0xB0, 0x7C, 0xFF, 0xFF);

    // one material for every afterimage (the hit flash's shader holds a sprite at a colour), made when first needed
    private static Material _wash;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _wash = null;

    private SpriteRenderer body, copy;
    // the middle of the drawn insect, in its sprite's own units, which the copy swells round
    private Vector3 middle;
    private Vector3 bodyScale;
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
        image.copy = go.AddComponent<SpriteRenderer>();
        image.copy.sprite = body.sprite;
        image.copy.flipX = body.flipX;
        image.copy.flipY = body.flipY;
        Material wash = WashMaterial();
        image.copy.sharedMaterial = wash != null ? wash : body.sharedMaterial;
        Vector2 drawn = PixelMask.DrawnBox(body.sprite).center;
        image.middle = new Vector3(body.flipX ? -drawn.x : drawn.x, drawn.y, 0f);
        image.bodyScale = body.transform.lossyScale;
        image.transform.position = body.transform.position;
        image.Place();
    }

    private static Material WashMaterial()
    {
        if (_wash != null) return _wash;
        Shader shader = Shader.Find("Custom/SpriteHitFlash");
        if (shader == null) return null;
        _wash = new Material(shader);
        _wash.SetColor("_FlashColor", Violet);
        _wash.SetFloat("_FlashAmount", Wash);
        return _wash;
    }

    private void LateUpdate()
    {
        age += Time.deltaTime;
        if (age >= Length) { Destroy(gameObject); return; }
        Place();
    }

    private void Place()
    {
        float u = Mathf.Clamp01(age / Length);
        // up and back down, smoothly
        float swell = 1f + (growth - 1f) * Mathf.Sin(u * Mathf.PI);
        // the insect gone meanwhile: it ends where it last was
        if (body != null)
        {
            bodyScale = body.transform.lossyScale;
            transform.rotation = body.transform.rotation;
            Vector3 offset = transform.rotation * Vector3.Scale(middle, bodyScale);
            transform.position = body.transform.position + offset * (1f - swell);
            copy.sortingLayerID = body.sortingLayerID;
            copy.sortingOrder = body.sortingOrder + 1;
            copy.enabled = body.enabled;
            copy.forceRenderingOff = body.forceRenderingOff;
        }
        transform.localScale = bodyScale * swell;
        float fade = u > 1f - FadeShare ? (1f - u) / FadeShare : 1f;
        copy.color = new Color(1f, 1f, 1f, Opacity * fade);
    }
}
