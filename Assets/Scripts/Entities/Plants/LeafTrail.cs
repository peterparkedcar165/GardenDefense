using UnityEngine;

// one afterimage of the Leaf Assassin as he runs or dashes: himself as he was right there, fading out (Tommy, 2026-12-29: "afterimages
// of the leafranger himself, not green silhouettes")
public class LeafTrail : MonoBehaviour
{
    // how long one lasts and how much of him it shows at first (Claude's numbers)
    private const float Seconds = 0.28f, Strength = 0.5f;

    private SpriteRenderer drawn;
    private Color colour;
    private float age;

    // normal: his body's own material, without the flash of a hit
    public static void Leave(SpriteRenderer body, Material normal)
    {
        if (body == null || body.sprite == null) return;
        GameObject go = new GameObject("Leaf Trail");
        go.layer = body.gameObject.layer;
        go.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        go.transform.localScale = body.transform.lossyScale;
        LeafTrail trail = go.AddComponent<LeafTrail>();
        trail.colour = body.color;
        trail.drawn = go.AddComponent<SpriteRenderer>();
        trail.drawn.sprite = body.sprite;
        trail.drawn.flipX = body.flipX;
        trail.drawn.sharedMaterial = normal != null ? normal : body.sharedMaterial;
        trail.drawn.sortingLayerID = body.sortingLayerID;
        trail.drawn.sortingOrder = body.sortingOrder - 1;
        trail.Show();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Seconds) { Destroy(gameObject); return; }
        Show();
    }

    private void Show()
    {
        Color now = colour;
        now.a *= Strength * (1f - age / Seconds);
        drawn.color = now;
    }
}
