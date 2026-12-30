using UnityEngine;

// one copy of the faint green trail behind the Leaf Assassin as he runs (a proposal of GD - Leaf Assassin Prompt, 2026-12-29): his
// body as it was right there, all one green, fading out
public class LeafTrail : MonoBehaviour
{
    // Claude's numbers
    private const float Seconds = 0.28f, Strength = 0.35f;
    private static readonly Color Green = new Color(0.36f, 0.72f, 0.4f);
    private static Material flat;

    private SpriteRenderer drawn;
    private float age;

    public static void Leave(SpriteRenderer body)
    {
        if (body == null || body.sprite == null) return;
        if (flat == null)
        {
            Shader shader = Shader.Find("Custom/SpriteSilhouette");
            if (shader == null) return;
            flat = new Material(shader);
        }
        GameObject go = new GameObject("Leaf Trail");
        go.layer = body.gameObject.layer;
        go.transform.SetPositionAndRotation(body.transform.position, body.transform.rotation);
        go.transform.localScale = body.transform.lossyScale;
        LeafTrail trail = go.AddComponent<LeafTrail>();
        trail.drawn = go.AddComponent<SpriteRenderer>();
        trail.drawn.sprite = body.sprite;
        trail.drawn.flipX = body.flipX;
        trail.drawn.sharedMaterial = flat;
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
        Color colour = Green;
        colour.a = Strength * (1f - age / Seconds);
        drawn.color = colour;
    }
}
