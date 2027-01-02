using UnityEngine;

// one piece of the Snowdrop's ice: a spot of light, a star, a ring, a snowflake, his shot, soft snow, his beam or the threads of his bond
// (Tommy, 2027-01-02, GD - Snowdrop Ice Prompt). a flat square on the game's pixels whose shader works the picture out (SnowdropIce.hlsl, his
// numbers). all of them wear the same material, their numbers go with the square. SnowdropLights lends them. places are in game pixels in
// the world
public class IcePiece
{
    private const float SpotKind = 0f, StarKind = 1f, RingKind = 2f, FlakeKind = 3f, ShotKind = 4f, FogKind = 5f, BeamKind = 6f, ThreadsKind = 7f;
    // how much room his shader wants round each, for its glow
    private const float Glow = 6f, ShotReach = 18f, BeamRoom = 28f, ThreadRoom = 18f;

    private static readonly int QuadId = Shader.PropertyToID("_Quad"), FromId = Shader.PropertyToID("_From"), LookId = Shader.PropertyToID("_Look");
    private static readonly int MoreId = Shader.PropertyToID("_More"), PuffsId = Shader.PropertyToID("_Puffs");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] puffs = new Vector4[IcePuffs.Most];
    private static Material look;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("SnowdropIce");

    private readonly SpriteRenderer drawn;
    private readonly MaterialPropertyBlock numbers = new MaterialPropertyBlock();

    public static void Load() => _ = Look;

    public IcePiece(Transform group)
    {
        drawn = GlowArt.Make("Ice", group, 0, group.gameObject.layer, Look);
        drawn.sprite = PixelLight.Flat;
        drawn.enabled = false;
    }

    public void Sort(int sortingLayer, int order)
    {
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
    }

    public void Hide() => drawn.enabled = false;

    // ---------- round a pixel ----------

    public void Spot(Vector2 at, float radius, float strong) => Round(at, radius, SpotKind, 0f, new Vector4(radius, strong, 0f, 0f), default);

    // turn: in radians. t: 0 to 1 over its life
    public void Star(Vector2 at, float radius, float points, float turn, float t) =>
        Round(at, radius + Glow, StarKind, t, new Vector4(radius, points, turn, 0f), default);

    // t: how far it has broken up, 0 to 1
    public void Ring(Vector2 at, float radius, float wide, float t) => Round(at, radius + wide + Glow, RingKind, t, new Vector4(radius, wide, 0f, 0f), default);

    // flat: 1 upright, 0.5 lying on the ground
    public void Flake(Vector2 at, float radius, float turn, float thick, float strong, float flat, float grown) =>
        Round(at, radius + Glow, FlakeKind, 0f, new Vector4(radius, turn, thick, strong), new Vector4(flat, grown, 0f, 0f));

    // way: where it flies, of length 1. t: seconds that run on, its snowflake spins by them
    public void Shot(Vector2 at, Vector2 way, float t) => Round(at, ShotReach, ShotKind, t, new Vector4(way.x, way.y, 0f, 0f), default);

    private void Round(Vector2 at, float reach, float kind, float number, Vector4 first, Vector4 second)
    {
        Square(at, reach, out Vector2 corner, out Vector2 size);
        Draw(corner, size, Vector2.right, kind, number, first, second);
    }

    // the pixel it is in is the middle one
    private static void Square(Vector2 at, float reach, out Vector2 corner, out Vector2 size)
    {
        int half = Mathf.CeilToInt(reach);
        corner = new Vector2(Mathf.Floor(at.x) - half, Mathf.Floor(at.y) - half);
        size = Vector2.one * (2 * half + 1);
    }

    // ---------- along something ----------

    // soft snow. way: what its square lies along, one long. the snow is the same whichever way that is, it only has less empty room round it
    public void Fog(IcePuffs cloud, float t, float solid, Vector2 way)
    {
        int count = cloud.Fill(puffs);
        if (count == 0) { Hide(); return; }
        Hold(count, way, out Vector2 corner, out Vector2 size);
        numbers.SetVectorArray(PuffsId, puffs);
        Draw(corner, size, way, FogKind, t, new Vector4(count, solid, 0f, 0f), default);
    }

    // a square that holds every puff
    private static void Hold(int count, Vector2 way, out Vector2 corner, out Vector2 size)
    {
        Vector2 up = new Vector2(-way.y, way.x), low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector2 at = puffs[i], lies = new Vector2(Vector2.Dot(at, way), Vector2.Dot(at, up)), half = Vector2.one * puffs[i].z;
            low = Vector2.Min(low, lies - half);
            high = Vector2.Max(high, lies + half);
        }
        low = new Vector2(Mathf.Floor(low.x), Mathf.Floor(low.y));
        size = new Vector2(Mathf.Ceil(high.x), Mathf.Ceil(high.y)) - low;
        corner = way * low.x + up * low.y;
    }

    // out01: how far it has shot out, 0 to 1
    public void Beam(Vector2 from, Vector2 to, float out01, float t)
    {
        // the ball in his hands has a middle pixel
        from = new Vector2(Mathf.Floor(from.x) + 0.5f, Mathf.Floor(from.y) + 0.5f);
        Along(from, to, out01, BeamRoom, BeamKind, t, new Vector4(out01, 0f, 0f, 0f));
    }

    public void Threads(Vector2 a, Vector2 b, float grown, float strong, float t) =>
        Along(a, b, 1f, ThreadRoom, ThreadsKind, t, new Vector4(grown, strong, 0f, 0f));

    // its square is turned along it, or a long one that runs across covers half the screen. the shader goes by whole game pixels of the
    // world either way
    private void Along(Vector2 from, Vector2 to, float share, float room, float kind, float t, Vector4 second)
    {
        Vector2 way = to - from;
        float whole = way.magnitude;
        way = whole > 0.001f ? way / whole : Vector2.right;
        Vector2 up = new Vector2(-way.y, way.x);
        Draw(from - (way + up) * room, new Vector2(Mathf.Ceil(whole * share + 2f * room), 2f * room), way, kind, t, new Vector4(from.x, from.y, to.x, to.y), second);
    }

    private void Draw(Vector2 corner, Vector2 size, Vector2 way, float kind, float number, Vector4 first, Vector4 second)
    {
        Transform square = drawn.transform;
        square.SetPositionAndRotation(corner / GlowArt.PixelsPerTile, way == Vector2.right ? Quaternion.identity : Quaternion.Euler(0f, 0f, Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg));
        square.localScale = new Vector3(size.x / GlowArt.PixelsPerTile, size.y / GlowArt.PixelsPerTile, 1f);
        numbers.SetVector(QuadId, new Vector4(size.x, size.y, kind, number));
        numbers.SetVector(FromId, new Vector4(corner.x, corner.y, way.x, way.y));
        numbers.SetVector(LookId, first);
        numbers.SetVector(MoreId, second);
        drawn.SetPropertyBlock(numbers);
        drawn.enabled = true;
    }

    // ---------- the same on a body (BodySpot) ----------

    public static void Flake(BodySpot on, bool inFront, int order, Vector2 at, float radius, float turn, float thick, float strong, float flat, float grown)
    {
        if (Look == null) return;
        Square(at, radius + Glow, out Vector2 corner, out Vector2 size);
        Tell(on.Light(Look, inFront, order, corner, size, FlakeKind, 0f).look, corner, new Vector4(radius, turn, thick, strong), new Vector4(flat, grown, 0f, 0f));
    }

    public static void Fog(BodySpot on, bool inFront, int order, IcePuffs cloud, float t, float solid)
    {
        int count = cloud.Fill(puffs);
        if (count == 0 || Look == null) return;
        Hold(count, Vector2.right, out Vector2 corner, out Vector2 size);
        Material own = on.Light(Look, inFront, order, corner, size, FogKind, t).look;
        own.SetVectorArray(PuffsId, puffs);
        Tell(own, corner, new Vector4(count, solid, 0f, 0f), default);
    }

    private static void Tell(Material own, Vector2 corner, Vector4 first, Vector4 second)
    {
        own.SetVector(FromId, new Vector4(corner.x, corner.y, 1f, 0f));
        own.SetVector(LookId, first);
        own.SetVector(MoreId, second);
    }
}
