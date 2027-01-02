using UnityEngine;

// the pieces an elemental reaction's light is drawn with, on a body (BodySpot; Tommy, 2027-01-02, GD - Elemental Reactions Prompt): a flat square on the
// game's pixels whose shader works the picture out (ElementReactions.hlsl, his numbers). places are in game pixels, from the middle of the body if
// nothing else is said
public static class ReactionPiece
{
    // the colours as the shader has them
    public const int Fire = 0, Ice = 1, Water = 2, Poison = 3, Grass = 4, Wind = 5, Glass = 6;

    private const float StarKind = 0f, RingKind = 1f, BladeKind = 2f, BallKind = 3f, FogKind = 4f, FrostKind = 5f;
    // how much room his shader wants round each, for its glow
    private const float Glow = 6f, BladeReach = 30f, BallWide = 58f, BallHigh = 36f;
    // the frost's picture, and where the middle of the shadow is on it
    private static readonly Vector2 FrostSize = new Vector2(81f, 33f), FrostMiddle = new Vector2(40f, 16f);

    private static readonly int FromId = Shader.PropertyToID("_From"), LookId = Shader.PropertyToID("_Look"), PuffsId = Shader.PropertyToID("_Puffs");
    // one list for all of them, filled and handed to the shader at once
    private static readonly Vector4[] puffs = new Vector4[ReactionPuffs.Most];
    private static Material look, bitLook;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("ElementReactions");
    // what every small thing of theirs wears, so they go out together
    public static Material BitLook => bitLook != null ? bitLook : bitLook = Resources.Load<Material>("ElementReactionBit");

    public static void Load()
    {
        _ = Look;
        _ = BitLook;
    }

    public static int Colour(ElementalType element) => element switch
    {
        ElementalType.Fire => Fire,
        ElementalType.Ice => Ice,
        ElementalType.Water => Water,
        ElementalType.Poison => Poison,
        ElementalType.Grass => Grass,
        _ => Wind
    };

    // turn: which way its first point is, in radians. v: 0 to 1 over its life
    public static void Star(BodySpot on, int order, Vector2 off, float radius, float points, float turn, float v, int colour) =>
        Round(on, true, order, off, radius + Glow, radius + Glow, StarKind, v, new Vector4(radius, points, turn, colour));

    public static void Ring(BodySpot on, int order, float radius, float wide, float v, int colour) =>
        Round(on, true, order, default, radius + wide + Glow, radius + wide + Glow, RingKind, v, new Vector4(radius, wide, colour, 0f));

    public static void Blade(BodySpot on, int order, float which, float v) =>
        Round(on, true, order, default, BladeReach, BladeReach, BladeKind, v, new Vector4(which, 0f, 0f, 0f));

    // u: 0 to 1, 1 as it touches
    public static void Ball(BodySpot on, bool inFront, int order, int which, float u, int colour) =>
        Round(on, inFront, order, default, BallWide, BallHigh, BallKind, u, new Vector4(which, colour, 0f, 0f));

    private static void Round(BodySpot on, bool inFront, int order, Vector2 off, float wide, float high, float kind, float number, Vector4 told)
    {
        if (Look == null) return;
        Vector2 half = new Vector2(Mathf.Ceil(wide), Mathf.Ceil(high));
        on.Light(Look, inFront, order, on.Middle + off - half, half * 2f + Vector2.one, kind, number).look.SetVector(LookId, told);
    }

    // steam, or the smoke of Corrosion, in a square that holds every puff. they are where they are in the world
    public static void Fog(BodySpot on, int order, ReactionPuffs cloud, float clock, bool smoke)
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
        Material own = on.Light(Look, true, order, low, high - low, FogKind, clock).look;
        own.SetVectorArray(PuffsId, puffs);
        own.SetVector(FromId, new Vector4(low.x, low.y, 0f, 0f));
        own.SetVector(LookId, new Vector4(count, smoke ? 1f : 0f, 0f, 0f));
    }

    // the frost on the ground is no part of the body: a piece of its own
    public static PixelLight Frost(int sortingLayer, int order) => Look == null ? null : new PixelLight("Frost", BodyLights.Group, Look, sortingLayer, order);

    public static void Frost(PixelLight frost, Vector2 shadow, float strong)
    {
        frost.Draw(new Vector2(Mathf.Floor(shadow.x), Mathf.Floor(shadow.y)) - FrostMiddle, FrostSize, FrostKind, 0f);
        frost.look.SetVector(LookId, new Vector4(strong, 0f, 0f, 0f));
    }
}
