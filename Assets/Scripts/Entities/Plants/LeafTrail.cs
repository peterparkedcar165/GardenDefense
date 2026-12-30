using UnityEngine;

// one afterimage of the Leaf Assassin as he runs or dashes: himself as he was right there, fading out (Tommy, 2026-12-29: "afterimages
// of the leafranger himself, not green silhouettes")
public class LeafTrail : MonoBehaviour
{
    // how long one lasts and how much of him it shows at first. the one where he goes from shows more and lasts longer, so it reads
    // as the place he left (Claude's numbers)
    private const float Seconds = 0.28f, Strength = 0.5f;
    private const float StartSeconds = 0.4f, StartStrength = 0.8f;

    private SpriteRenderer drawn;
    private Color colour;
    private float age, seconds, strength;

    // his body as it is drawn now. normal: its own material, without the flash of a hit. start: he goes from here
    public static void Leave(SpriteRenderer body, Material normal, bool start = false)
    {
        if (body != null) Leave(body, normal, body.sprite, body.transform.position, body.flipX, body.color.a, body.sortingOrder, start);
    }

    // his body as it is about to be drawn: with this picture, there, turned that way
    public static void Leave(SpriteRenderer body, Material normal, Sprite sprite, Vector3 at, bool flipped, float seen, int order, bool start)
    {
        if (body == null || sprite == null) return;
        GameObject go = new GameObject("Leaf Trail");
        go.layer = body.gameObject.layer;
        go.transform.SetPositionAndRotation(at, body.transform.rotation);
        go.transform.localScale = body.transform.lossyScale;
        LeafTrail trail = go.AddComponent<LeafTrail>();
        trail.colour = body.color;
        trail.colour.a = seen;
        trail.seconds = start ? StartSeconds : Seconds;
        trail.strength = start ? StartStrength : Strength;
        trail.drawn = go.AddComponent<SpriteRenderer>();
        trail.drawn.sprite = sprite;
        trail.drawn.flipX = flipped;
        trail.drawn.sharedMaterial = normal != null ? normal : body.sharedMaterial;
        trail.drawn.sortingLayerID = body.sortingLayerID;
        trail.drawn.sortingOrder = order - 1;
        trail.Show();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= seconds) { Destroy(gameObject); return; }
        Show();
    }

    private void Show()
    {
        Color now = colour;
        now.a *= strength * (1f - age / seconds);
        drawn.color = now;
    }
}
