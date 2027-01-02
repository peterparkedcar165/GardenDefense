using UnityEngine;

// the pieces Germinate's light is drawn with (Tommy, 2027-01-02, GD - Germinate Prompt): flat squares on the game's pixels whose shader works the
// picture out (Germinate.hlsl, his numbers), and his small leaves and flowers. places are in game pixels in the world. v: 0 to 1 over a
// piece's life
public static class GerminatePiece
{
    private const string LeafSheet = "Germinate/GerminateBits", FlowerSheet = "Germinate/GerminateFlowersSmall";
    private const int LeafHangs = 5, FlowerHangs = 7;
    // how wide the small flowers of his sheet are, in its order, and the narrowest that is still drawn
    private static readonly float[] flowerWide = { 13f, 11f, 9f, 7f, 5f, 3f };
    private const float NarrowestFlower = 1.6f;

    private const float StarKind = 0f, RingKind = 1f, FlowerKind = 2f;
    private const float Glow = 6f, BigFlower = 82f, BigFlowerRoom = 88f;
    // the big flower is the farthest thing out while the wave is still small
    public const float AtLeastWide = BigFlowerRoom;

    private static readonly int LookId = Shader.PropertyToID("_Look");
    private static Material look, bitLook;
    private static Material Look => look != null ? look : look = Resources.Load<Material>("GerminateLight");
    // what every leaf and small flower wears, so they go out together
    private static Material BitLook => bitLook != null ? bitLook : bitLook = Resources.Load<Material>("GerminateBit");

    public static void Load()
    {
        _ = Look;
        _ = BitLook;
        GlowArt.Sheet(LeafSheet);
        GlowArt.Sheet(FlowerSheet);
    }

    // turn: which way its first point is, in radians, clockwise from the right
    public static void Star(LightSpot on, int order, Vector2 at, float radius, float points, float turn, float v) =>
        Round(on, order, at, radius + Glow, StarKind, v, new Vector4(radius, points, turn, 0f));

    public static void Ring(LightSpot on, int order, Vector2 at, float radius, float wide, float v) =>
        Round(on, order, at, radius + wide + Glow, RingKind, v, new Vector4(radius, wide, 0f, 0f));

    // open, strong: 0 to 1. turn: in radians, clockwise
    public static void Flower(LightSpot on, int order, Vector2 at, float open, float strong, float turn) =>
        Round(on, order, at, BigFlowerRoom, FlowerKind, 0f, new Vector4(BigFlower, open, strong, turn));

    private static void Round(LightSpot on, int order, Vector2 at, float room, float kind, float number, Vector4 told)
    {
        if (Look == null) return;
        Vector2 half = Vector2.one * Mathf.Ceil(room), pixel = new Vector2(Mathf.Floor(at.x), Mathf.Floor(at.y));
        on.Light(Look, true, order, pixel - half, half * 2f + Vector2.one, kind, number).look.SetVector(LookId, told);
    }

    // shape: 0 to 2. turn: in quarters. glows: the ones of the bloom add a little light, which the shader reads from its renderer's red
    public static void Leaf(LightSpot on, int order, int shape, int turn, Vector2 at, float solid, bool glows)
    {
        if (solid <= 0f) return;
        float light = glows ? 1f : 0f;
        on.Spark(GlowArt.Sheet(LeafSheet), shape * 4 + (turn & 3), at, LeafHangs, true, order, BitLook).color = new Color(light, light, light, solid);
    }

    // the one of his sheet whose width is nearest, never another size
    public static void SmallFlower(LightSpot on, int order, Vector2 at, float wide)
    {
        if (wide < NarrowestFlower) return;
        int best = 0;
        for (int i = 1; i < flowerWide.Length; i++)
            if (Mathf.Abs(flowerWide[i] - wide) < Mathf.Abs(flowerWide[best] - wide)) best = i;
        Sprite[] sheet = GlowArt.Sheet(FlowerSheet);
        if (best >= sheet.Length) return;
        Vector2 corner = new Vector2(Mathf.Floor(at.x) - FlowerHangs, Mathf.Floor(at.y) - FlowerHangs);
        on.Picture(sheet[best], corner, true, order, BitLook).color = new Color(0f, 0f, 0f, 1f);
    }
}
