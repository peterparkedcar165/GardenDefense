using UnityEngine;

// what the Poison Shroom's psychic light is drawn with (Tommy, 2027-01-01, GD - Poison Shroom Confusion Prompt, GD - Poison Shroom Mind
// Effects Prompt): the pieces of MindLight.shader and his sparkles
public static class MindLook
{
    // the pieces, in the order of MindLight.shader
    public const float RingClosing = 0f, RingOpening = 1f, Burst = 2f, NeurotoxinRing = 3f, CastSpiral = 4f, CastClosing = 5f, CastOpening = 6f, CastThread = 7f,
        ControlledSpiral = 8f, ControlledWave = 9f;

    private const string SparkleSheet = "PoisonShroom/MindSparkles";
    private const int Lights = 10, SparkleHangs = 2;

    private static readonly int LookId = Shader.PropertyToID("_Look"), EndsId = Shader.PropertyToID("_Ends");
    private static Material light;

    private static Material MindLight => light != null ? light : light = Resources.Load<Material>("MindLight");

    // its pictures, so the first attack of a level doesn't wait for them
    public static void Load()
    {
        _ = MindLight;
        GlowArt.Sheet(SparkleSheet);
        NeurotoxinLight.Load();
    }

    public static float Ease(float z) => Mathf.SmoothStep(0f, 1f, z);

    // one piece, round the middle of the body. wide, high: of its square, odd. time, hit, size: as its function in the shader has them. which:
    // as well, or the seconds since it began
    public static PixelLight Draw(BodySpot on, float piece, int order, int wide, int high, float time, float which, float hit, float size, Vector2 moved = default, bool inFront = true)
    {
        if (MindLight == null) return null;
        PixelLight made = on.Round(MindLight, inFront, order, wide, high, piece, time, moved);
        made.look.SetVector(LookId, new Vector4(which, hit, size, 0f));
        return made;
    }

    // how far its head is from its middle, to move a piece there: what his mind does to an insect is round its head (Tommy, 2027-01-02: "the
    // center of the circles that appear on insects should be on their head, since it's a mind attack and mind control")
    public static Vector2 AtHead(BodySpot on) => on.Head - on.Middle;

    // the threads of a cast. corner, size: of their square. from, to: their ends, from that corner
    public static PixelLight Thread(BodySpot on, int order, Vector2 corner, Vector2 size, Vector2 from, Vector2 to, float time)
    {
        if (MindLight == null) return null;
        PixelLight made = on.Light(MindLight, true, order, corner, size, CastThread, time);
        made.look.SetVector(EndsId, new Vector4(from.x, from.y, to.x, to.y));
        return made;
    }

    // a fifth stars, 35% crosses, a fifth diamonds and a quarter dots, in the order of the sheet
    public static int Kind()
    {
        float pick = Random.value;
        return pick < 0.2f ? 0 : pick < 0.55f ? 1 : pick < 0.75f ? 2 : 3;
    }

    // light: 0 to 10, rounded
    public static void Sparkle(BodySpot on, int kind, float light, Vector2 at, bool inFront, int order)
    {
        int lit = Mathf.Min(Lights, Mathf.RoundToInt(light));
        if (lit > 0) on.Spark(GlowArt.Sheet(SparkleSheet), kind * Lights + lit - 1, at, SparkleHangs, inFront, order);
    }
}
