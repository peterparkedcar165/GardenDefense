using UnityEngine;

// the pieces the Acorn Knight's light is drawn with, and the stars of a Stun (Tommy, 2027-01-02, GD - Acorn Knight Effects Prompt): flat squares on the
// game's pixels whose shader works the picture out (AcornEffects.hlsl, his numbers), and the small things of his sheet. places are in
// game pixels in the world. v: 0 to 1 over a piece's life. mirrored: for one to his right, as all of it is drawn for him facing left
public static class AcornPiece
{
    private const string Sheet = "AcornKnight/AcornBits";
    private const int Hangs = 5;
    // rows of the sheet
    public const int StunRow = 3, ChipRow = 4;

    private const float StarKind = 0f, SparkKind = 1f, RingKind = 2f, SpotKind = 3f, TrailKind = 4f, ArcsKind = 5f, DustKind = 6f, GhostKind = 7f;
    // how much room his shader wants round each, for its glow
    private const float Glow = 6f, SparkReach = 8f, TrailRoom = 20f, ArcsWide = 34f, ArcsHigh = 26f;

    private static readonly int LookId = Shader.PropertyToID("_Look"), MirrorId = Shader.PropertyToID("_Mirror"), FromId = Shader.PropertyToID("_From");
    private static readonly int PuffsId = Shader.PropertyToID("_Puffs");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] puffs = new Vector4[IcePuffs.Most];
    private static Material look, bitLook;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("AcornEffects");
    // what every small thing wears, so they go out together
    private static Material BitLook => bitLook != null ? bitLook : bitLook = Resources.Load<Material>("AcornBit");

    public static void Load()
    {
        _ = Look;
        _ = BitLook;
        GlowArt.Sheet(Sheet);
    }

    // turn: which way its first point is, in radians, counter clockwise from the right. lean: 1 if the points that look away from that are shorter
    public static void Star(LightSpot on, int order, Vector2 at, float radius, float points, float turn, float v, float lean, bool mirrored) =>
        Round(on, true, order, at, radius + Glow, radius + Glow, StarKind, v, new Vector4(radius, points, turn, lean), mirrored);

    // flat: 1 for a round one, less for one that lies on the ground
    public static void Ring(LightSpot on, int order, Vector2 at, float radius, float wide, float v, float flat, bool mirrored) =>
        Round(on, true, order, at, radius + wide + Glow, (radius + wide + Glow) * flat, RingKind, v, new Vector4(radius, wide, flat, 0f), mirrored);

    // light: 0 to 1
    public static void Spark(LightSpot on, int order, Vector2 at, Vector2 speed, float light)
    {
        Vector2 pixel = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        Round(on, true, order, pixel, SparkReach, SparkReach, SparkKind, light, new Vector4(at.x - pixel.x, at.y - pixel.y, speed.x, speed.y), false);
    }

    public static void Spot(LightSpot on, bool inFront, int order, Vector2 at, float radius, float strong) =>
        Round(on, inFront, order, at, radius, radius, SpotKind, 0f, new Vector4(radius, strong, 0f, 0f), false);

    // behind something that flies this way (1 long). far: how long it is
    public static void Trail(LightSpot on, int order, Vector2 at, Vector2 way, float far) =>
        Round(on, false, order, at, far + TrailRoom, far + TrailRoom, TrailKind, 0f, new Vector4(way.x, way.y, far, 0f), false);

    // the halves of two arcs that spin round the buckler, before it or behind it. turn: in radians
    public static void Arcs(LightSpot on, bool inFront, int order, Vector2 at, float turn, bool mirrored) =>
        Round(on, inFront, order, at, ArcsWide, ArcsHigh, ArcsKind, 0f, new Vector4(turn, inFront ? 1f : 0f, 0f, 0f), mirrored);

    private static void Round(LightSpot on, bool inFront, int order, Vector2 at, float wide, float high, float kind, float number, Vector4 told, bool mirrored)
    {
        if (Look == null) return;
        Vector2 half = new Vector2(Mathf.Ceil(wide), Mathf.Ceil(high)), pixel = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        Material own = on.Light(Look, inFront, order, pixel - half, half * 2f + Vector2.one, kind, number).look;
        own.SetVector(LookId, told);
        own.SetFloat(MirrorId, mirrored ? 1f : 0f);
    }

    // in a square that holds every puff. clock: seconds, running on
    public static void Dust(LightSpot on, bool inFront, int order, IcePuffs cloud, float clock)
    {
        int count = cloud.Fill(puffs);
        if (count == 0 || Look == null) return;
        Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Vector2 at = puffs[i], reach = Vector2.one * puffs[i].z;
            low = Vector2.Min(low, at - reach);
            high = Vector2.Max(high, at + reach);
        }
        low = new Vector2(Mathf.Floor(low.x), Mathf.Floor(low.y));
        high = new Vector2(Mathf.Ceil(high.x), Mathf.Ceil(high.y));
        Material own = on.Light(Look, inFront, order, low, high - low, DustKind, clock).look;
        own.SetVectorArray(PuffsId, puffs);
        own.SetVector(FromId, new Vector4(low.x, low.y, 0f, 0f));
        own.SetVector(LookId, new Vector4(count, 0f, 0f, 0f));
        own.SetFloat(MirrorId, 0f);
    }

    // a golden shadow of a picture, its pivot on the corner of this pixel
    public static void Ghost(LightSpot on, bool inFront, int order, Sprite picture, Vector2 at, bool flipped, float golden, float strong)
    {
        if (Look == null || picture == null) return;
        Vector2 size = picture.rect.size, pivot = picture.pivot;
        Vector2 corner = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y)) - new Vector2(flipped ? size.x - pivot.x : pivot.x, pivot.y);
        PixelLight ghost = on.Light(Look, inFront, order, corner, size, GhostKind, 0f);
        ghost.Read(picture, flipped);
        ghost.look.SetVector(LookId, new Vector4(golden, strong, 0f, 0f));
        ghost.look.SetFloat(MirrorId, 0f);
    }

    // one cell of his sheet. solid: 0 to 1
    public static void Bit(LightSpot on, bool inFront, int order, int row, Vector2 at, float solid = 1f)
    {
        if (solid > 0f) on.Spark(GlowArt.Sheet(Sheet), row, at, Hangs, inFront, order, BitLook).color = new Color(1f, 1f, 1f, solid);
    }

    // a twinkle that comes and goes. big: how big it can be
    public static void Twinkle(LightSpot on, bool inFront, int order, Vector2 at, float big, float v)
    {
        float z = big * Mathf.Sin(Mathf.PI * v);
        Bit(on, inFront, order, z > 0.75f ? 0 : z > 0.4f ? 1 : 2, at);
    }

    // how far a wave has got: fast, then slower
    public static float Out(float v) => 1f - Mathf.Pow(1f - v, 2.2f);

    // a place on him: so far to the side he faces and up from his feet
    public static Vector2 On(Entity him, bool toRight, float outward, float up)
    {
        Vector2 feet = (Vector2)him.Feet * GlowArt.PixelsPerTile;
        return new Vector2(Mathf.Floor(feet.x) + (toRight ? outward : -outward), Mathf.Floor(feet.y) + up);
    }
}
