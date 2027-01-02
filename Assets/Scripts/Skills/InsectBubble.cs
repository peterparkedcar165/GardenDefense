using UnityEngine;

// the bubble round an insect the Waterlily's skill holds (Tommy, 2027-01-01, GD - Waterlily Water Prompt): it opens round the insect, wobbles
// until it has settled, little bubbles rise in it, and as it lets go it bursts where it was. centred on the insect's drawn body and wider
// than it by her data's share (Tommy, 2026-12-22), in front of it, and hidden while the insect is. WaterDrops runs it
public class InsectBubble
{
    private const float Opens = 0.18f, Settles = 0.5f, Wobble = 0.02f, MoreWobble = 0.06f, Turns = 4f;
    private const float BubblesASecond = 5f, PopSeconds = 0.32f;

    private readonly Insect insect;
    private readonly SpriteRenderer body;
    private readonly int layer, order;
    private readonly float radius, start, solid;
    // its drawn body in its sprite's own units, and how wide and high that is in game pixels
    private readonly Rect box;
    private readonly Vector2 size;
    private WaterPiece piece;
    private Vector2 at;
    private float age, debt;
    private bool seen;

    // order: over every part of the insect. wider: how much wider than its wider side. null without a body to go round
    public static InsectBubble Round(Insect insect, SpriteRenderer body, int order, float wider, float solid)
    {
        if (body == null || body.sprite == null) return null;
        InsectBubble made = new InsectBubble(insect, body, order, wider, solid);
        WaterDrops.Hold(made);
        return made;
    }

    private InsectBubble(Insect insect, SpriteRenderer body, int order, float wider, float solid)
    {
        this.insect = insect;
        this.body = body;
        this.order = order;
        this.solid = solid;
        layer = body.sortingLayerID;
        box = PixelMask.DrawnBox(body.sprite);
        Vector3 scale = body.transform.lossyScale;
        size = new Vector2(box.width * Mathf.Abs(scale.x), box.height * Mathf.Abs(scale.y)) * GlowArt.PixelsPerTile;
        radius = Mathf.Max(size.x, size.y) * (1f + wider) * 0.5f;
        start = Random.Range(0f, Mathf.PI * 2f);
        piece = WaterDrops.Take(layer, order);
        Look();
    }

    // where the insect is, and whether it can be seen. it stays where it was once the insect is gone
    private void Look()
    {
        Vector2 middle = new Vector2(body.flipX ? -box.center.x : box.center.x, box.center.y);
        at = (Vector2)body.transform.TransformPoint(middle) * GlowArt.PixelsPerTile;
        seen = body.enabled && body.gameObject.activeInHierarchy && (insect == null || !insect.HiddenInDark);
    }

    // false once it has burst
    public bool Step(float seconds)
    {
        if (piece == null) return false;
        // the insect went without letting go of it
        if (body == null) { Burst(); return false; }
        age += seconds;
        Look();
        if (!seen) { piece.Hide(); return true; }
        float settled = Mathf.Max(0f, 1f - age / Settles);
        piece.Bubble(at, radius * Mathf.SmoothStep(0f, 1f, age / Opens), Wobble + MoreWobble * settled, start + Turns * age, solid);
        for (debt += BubblesASecond * seconds; debt >= 1f; debt -= 1f)
            WaterDrops.Bubble(at + new Vector2(Random.Range(-0.5f, 0.5f) * size.x, -Random.Range(0.1f, 0.5f) * size.y), new Vector2(0f, Random.Range(10f, 26f)), 0f,
                Random.Range(0.6f, 1.2f), 0.7f, 0f, layer, order + 1);
        return true;
    }

    // it lets go
    public void Burst()
    {
        if (piece == null) return;
        WaterDrops.Give(ref piece);
        if (!seen || !WaterDrops.There) return;
        WaterDrops.Pop(at, radius, PopSeconds, layer, order);
        WaterDrops.Burst(at, 16, 130f, 21f, 70f, 340f, layer, order + 1);
    }
}
