using UnityEngine;

// one piece of the Waterlily's water: a bubble, a ring where one bursts, a splash on the ground or a ripple in her pond (Tommy, 2027-01-01, GD -
// Waterlily Water Prompt). a flat square on the game's pixels whose shader works the picture out at its size (WaterlilyWater.hlsl, his
// numbers), so nothing is ever scaled. all of them wear the same two materials, their numbers go with the square. WaterDrops lends them
public class WaterPiece
{
    private const float BubbleKind = 0f, PopKind = 1f, SplashKind = 2f, RippleKind = 3f;
    // the stencil test of the ripple, as the reflections have it: only where the water marked itself (CompareFunction.Equal)
    private const float OnlyMarked = 3f;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), LookId = Shader.PropertyToID("_Look"), PlaceId = Shader.PropertyToID("_Place");
    private static readonly int MarkedId = Shader.PropertyToID("_Marked");
    private static Material water, ripple;

    public readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load()
    {
        if (water == null) water = Resources.Load<Material>("WaterlilyWater");
        if (ripple != null || water == null) return;
        ripple = new Material(water) { name = "WaterlilyRipple" };
        ripple.SetFloat(MarkedId, OnlyMarked);
    }

    public WaterPiece(Transform group)
    {
        drawn = GlowArt.Make("Water", group, 0, group.gameObject.layer, water);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    public void Begin(int sortingLayer, int order)
    {
        drawn.sharedMaterial = water;
        Sort(sortingLayer, order);
    }

    public void Sort(int sortingLayer, int order)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
    }

    public void Hide() => drawn.enabled = false;

    // at: its middle, in game pixels in the world. radius: in game pixels. solid: how little is seen through it, 0 to 1
    public void Bubble(Vector2 at, float radius, float wobble, float turn, float solid)
    {
        // the shader draws none under this
        if (radius < 1.2f) { Hide(); return; }
        Draw(at, radius * (1f + wobble) + 2f, 1f, BubbleKind, turn, new Vector4(radius, wobble, solid, 0f), default);
    }

    // since: seconds since it started, for these three. size: the radius of the bubble that bursts
    public void Pop(Vector2 at, float size, float since, float life) => Draw(at, 1.25f * size + 11f, 1f, PopKind, since, new Vector4(size, life, 0f, 0f), default);

    public void Splash(Vector2 at, float size, float since) => Draw(at, size + 10f, 0.5f, SplashKind, since, new Vector4(size, 0f, 0f, 0f), default);

    // ground: how high the water it is in lies, as the reflections count it (WaterReflections.GroundAt)
    public void Ripple(Vector2 at, float size, float since, int ground)
    {
        drawn.sharedMaterial = ripple;
        Draw(at, size + 8f, 0.45f, RippleKind, since, new Vector4(size, 0f, 0f, 0f), new Vector4(0f, 0f, ground + 1f, 0f));
    }

    // reach: from its middle pixel to every side, flat of it up and down
    private void Draw(Vector2 at, float reach, float flat, float kind, float number, Vector4 look, Vector4 place)
    {
        int across = Mathf.CeilToInt(reach), up = Mathf.CeilToInt(reach * flat);
        Vector2 corner = new Vector2(Mathf.Floor(at.x) - across, Mathf.Floor(at.y) - up), size = new Vector2(2 * across + 1, 2 * up + 1);
        drawn.transform.position = corner / GlowArt.PixelsPerTile;
        drawn.transform.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, kind, number));
        numbers.SetVector(LookId, look);
        place.x = corner.x;
        place.y = corner.y;
        numbers.SetVector(PlaceId, place);
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
    }
}
