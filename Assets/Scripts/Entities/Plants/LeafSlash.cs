using UnityEngine;

// the bright streak of one of the Leaf Assassin's strikes, across the insect it lands on (Claude's pick: his body only has one
// strike pose for his attack). his dash and stab shows its hit by itself and has none
public class LeafSlash : MonoBehaviour
{
    private const float Seconds = 0.16f;

    private SpriteRenderer drawn;
    private float age;
    private Vector3 size;

    // mirrored: it is struck from the right. up: the second strike of the two comes back up
    public static void Show(Vector3 at, Sprite sprite, SpriteRenderer like, bool mirrored, bool up, float scale = 1f)
    {
        if (sprite == null || like == null) return;
        GameObject go = new GameObject("Leaf Slash");
        go.layer = like.gameObject.layer;
        go.transform.position = at;
        go.transform.rotation = Quaternion.Euler(0f, 0f, (up ? 28f : -28f) * (mirrored ? -1f : 1f));
        LeafSlash slash = go.AddComponent<LeafSlash>();
        slash.size = Vector3.one * scale;
        slash.drawn = go.AddComponent<SpriteRenderer>();
        slash.drawn.sprite = sprite;
        slash.drawn.flipX = mirrored;
        slash.drawn.flipY = up;
        slash.drawn.sortingLayerID = like.sortingLayerID;
        slash.drawn.sortingOrder = like.sortingOrder + 2;
        slash.Draw();
    }

    private void Update()
    {
        age += Time.deltaTime;
        if (age >= Seconds) { Destroy(gameObject); return; }
        Draw();
    }

    private void Draw()
    {
        float t = age / Seconds;
        transform.localScale = size * Mathf.Lerp(0.8f, 1.15f, t);
        drawn.color = new Color(1f, 1f, 1f, 1f - t * t);
    }
}
