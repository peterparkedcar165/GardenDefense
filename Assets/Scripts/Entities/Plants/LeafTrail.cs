using UnityEngine;

// one afterimage of the Leaf Assassin as he runs or dashes: himself as he was right there, fading out (Tommy, 2026-12-29: "afterimages
// of the leafranger himself, not green silhouettes")
public class LeafTrail : MonoBehaviour
{
    // how long one lasts and how much of him it shows at first. the one where he goes from shows more and lasts longer, so it reads
    // as the place he left (Claude's numbers)
    private const float Seconds = 0.28f, Strength = 0.5f;
    private const float StartSeconds = 0.4f, StartStrength = 0.8f;

    // the one that dashes away where he blinks from (Dash): how long each picture shows, how long it lasts in all, how long it fades
    // at its end and how many tiles it goes (Claude's numbers)
    private const float DashFrameSeconds = 0.05f, DashSeconds = 0.25f, DashFade = 0.12f, DashTiles = 0.8f;

    private SpriteRenderer drawn;
    private Color colour;
    private float age, seconds, strength;
    private Sprite[] dash;   // null for a still one
    private int dashFrames;
    private Vector3 from, way;

    // his body as it is drawn now. normal: its own material, without the flash of a hit
    public static void Leave(SpriteRenderer body, Material normal)
    {
        if (body != null) Leave(body, normal, body.sprite, body.transform.position, body.flipX, body.color.a, body.sortingOrder, false);
    }

    // his body as it is about to be drawn: with this picture, there, turned that way. start: he goes from here
    public static void Leave(SpriteRenderer body, Material normal, Sprite sprite, Vector3 at, bool flipped, float seen, int order, bool start)
    {
        Make(body, normal, sprite, at, flipped, seen, order, start);
    }

    // him dashing off where he blinks away from to attack, without the stab (Tommy, 2026-12-29: "there should be an animation of him at
    // the his origin location, dashing but without the stab part"): the first of these pictures, once, as he goes the way he looks
    public static void Dash(SpriteRenderer body, Material normal, Sprite[] pictures, int count, Vector3 at, bool right, float seen, int order)
    {
        if (pictures == null || pictures.Length == 0) return;
        LeafTrail trail = Make(body, normal, pictures[0], at, right, seen, order, false);
        if (trail == null) return;
        trail.dash = pictures;
        trail.dashFrames = Mathf.Clamp(count, 1, pictures.Length);
        trail.from = at;
        trail.way = (right ? Vector3.right : Vector3.left) * DashTiles;
        trail.seconds = DashSeconds;
        trail.Show();
    }

    private static LeafTrail Make(SpriteRenderer body, Material normal, Sprite sprite, Vector3 at, bool flipped, float seen, int order, bool start)
    {
        if (body == null || sprite == null) return null;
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
        return trail;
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
        if (dash != null)
        {
            drawn.sprite = dash[Mathf.Min((int)(age / DashFrameSeconds), dashFrames - 1)];
            transform.position = from + way * (age / seconds);
            now.a *= Mathf.Clamp01((seconds - age) / DashFade);
        }
        else now.a *= strength * (1f - age / seconds);
        drawn.color = now;
    }
}
