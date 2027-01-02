using UnityEngine;

// one piece of the Aloe Vera's gel: her droplet and its shadow, the wave of its burst, a star, a crown, a puddle, her Tsunami or the water it
// leaves (Tommy, 2027-01-02, GD - Aloe Vera Gel Prompt). a flat square on the game's pixels whose shader works the picture out (AloeGel.hlsl,
// his numbers), never scaled and never turned. all of them wear the same material, their numbers go with the square. AloeLights lends
// them. places are in game pixels in the world
public class AloePiece
{
    private const float BubbleKind = 0f, RingKind = 1f, StarKind = 2f, CrownKind = 3f, PuddleKind = 4f, WaveKind = 5f, WakeKind = 6f, ShadowKind = 7f;
    // how much room his shader wants round each
    private const float BubbleReach = 20f, RingRoom = 12f, StarRoom = 6f, PuddleFlat = 0.8f;
    private const float WaveBack = 160f, WaveAhead = 8f, WaveHigh = 72f;
    public const int Ripples = 4;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From"), LookId = Shader.PropertyToID("_Look");
    private static readonly int MoreId = Shader.PropertyToID("_More"), RipplesId = Shader.PropertyToID("_Ripples");
    private static Material look;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("AloeGel");

    private readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load() => _ = Look;

    public AloePiece(Transform group)
    {
        drawn = GlowArt.Make("Gel", group, 0, group.gameObject.layer, Look);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    // inPots: only where a pot's mask is (AloePuddle.PotMask)
    public void Sort(int sortingLayer, int order, bool inPots = false)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
        drawn.maskInteraction = inPots ? SpriteMaskInteraction.VisibleInsideMask : SpriteMaskInteraction.None;
    }

    public void Hide() => drawn.enabled = false;

    // ---------- v: 0 to 1 over its life ----------

    public void Bubble(Vector2 middle, float turn) => Round(middle, BubbleReach, BubbleReach, BubbleReach, BubbleKind, turn, default, default);

    public void Ring(Vector2 middle, float area, float v) =>
        Round(middle, area + RingRoom, area + RingRoom, area + RingRoom, RingKind, v, new Vector4(area, 0f, 0f, 0f), default);

    // turn: in radians, clockwise from the right
    public void Star(Vector2 middle, float radius, float points, float turn, float v) =>
        Round(middle, radius + StarRoom, radius + StarRoom, radius + StarRoom, StarKind, v, new Vector4(radius, points, turn, 0f), default);

    // middle: where it jumps up, on the ground
    public void Crown(Vector2 middle, float radius, float high, float v) =>
        Round(middle, radius * 1.3f + 2f, radius * 0.5f + 2f, high * 1.25f + 14f, CrownKind, v, new Vector4(radius, high, 0f, 0f), default);

    // solid: 0 to 1. ripples: x, y from its middle, age 0 to 1, 1, and how many of them
    public void Puddle(Vector2 middle, float radius, float seed, float solid, Vector4[] ripples, int count)
    {
        if (radius < 2f || solid <= 0f) { Hide(); return; }
        numbers.SetVectorArray(RipplesId, ripples);
        Round(middle, radius + 2f, radius * PuddleFlat + 2f, radius * PuddleFlat + 2f, PuddleKind, 0f, new Vector4(radius, seed, solid, count), default);
    }

    // an oval. half: how far it goes to each side, and up and down
    public void Shadow(Vector2 middle, Vector2 half, float solid) =>
        Round(middle, half.x + 1f, half.y + 1f, half.y + 1f, ShadowKind, 0f, new Vector4(half.x, half.y, solid, 0f), default);

    // ---------- her Tsunami. middle: of her tile. way: where it rolls, 1 long. reach: how far it has rolled, and half its width ----------

    // stands: 0 to 1, as it rises and sinks. t, here and below: seconds, running on
    public void Wave(Vector2 middle, Vector2 way, Vector2 reach, float stands, float t) =>
        Along(middle, way, Mathf.Max(reach.x - WaveBack, -WaveAhead), reach.x + WaveAhead, reach.y, WaveHigh, WaveKind, t, new Vector4(way.x, way.y, reach.x, reach.y), new Vector4(stands, 0f, 0f, 0f));

    // since: seconds since it set out. speed: in game pixels a second
    public void Wake(Vector2 middle, Vector2 way, Vector2 reach, float since, float speed, float t) =>
        Along(middle, way, 0f, reach.x, reach.y, 0f, WakeKind, t, new Vector4(way.x, way.y, reach.x, reach.y), new Vector4(since, speed, 0f, 0f));

    // the upright square round a stretch of ground along way, and so much higher
    private void Along(Vector2 middle, Vector2 way, float from, float to, float half, float higher, float kind, float number, Vector4 first, Vector4 second)
    {
        Vector2 back = way * from, front = way * to;
        float x = Mathf.Abs(way.y) * half + 2f, y = Mathf.Abs(way.x) * half + 2f;
        Vector2 low = new Vector2(Mathf.Floor(Mathf.Min(back.x, front.x) - x), Mathf.Floor(Mathf.Min(back.y, front.y) - y));
        Vector2 high = new Vector2(Mathf.Ceil(Mathf.Max(back.x, front.x) + x), Mathf.Ceil(Mathf.Max(back.y, front.y) + y + higher));
        Draw(middle, low, high - low, kind, number, first, second);
    }

    // so far to the sides of its middle pixel, under it and over it
    private void Round(Vector2 middle, float aside, float under, float over, float kind, float number, Vector4 first, Vector4 second)
    {
        int side = Mathf.CeilToInt(aside), low = Mathf.CeilToInt(under), high = Mathf.CeilToInt(over);
        Draw(middle, new Vector2(-side, -low), new Vector2(2 * side + 1, low + high + 1), kind, number, first, second);
    }

    // from: its corner, from the middle pixel
    private void Draw(Vector2 middle, Vector2 from, Vector2 size, float kind, float number, Vector4 first, Vector4 second)
    {
        middle = new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y));
        drawn.transform.position = (middle + from) / GlowArt.PixelsPerTile;
        drawn.transform.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, kind, number));
        numbers.SetVector(FromId, new Vector4(middle.x, middle.y, from.x, from.y));
        numbers.SetVector(LookId, first);
        numbers.SetVector(MoreId, second);
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
    }
}
