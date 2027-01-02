using UnityEngine;

// the Sunflower's fireball, as round pieces of fire that run into each other (Tommy's Attack 1, 2027-01-01, GD - Sunflower Fireball
// Attack Prompt). each piece is a Vector4: x and y in game pixels (64 a tile, y up), its radius in pixels, its heat. SunflowerFire.hlsl
// draws a list of them. only maths in here: no objects, no garbage. each function adds to the list and returns its new length
public static class SunflowerFire
{
    public const int Most = 48;
    public const float BallSize = 16f, HitSize = 48f, HitTime = 0.35f, FlashTime = 0.16f, RingTime = 0.28f;
    private const float Tail = 16f, CircleStart = 34f, Turns = 1.8f;

    private static float Ease(float z) { z = Mathf.Clamp01(z); return z * z * (3f - 2f * z); }
    private static float Hash(float n) { float s = Mathf.Sin(n * 127.1f + 11.7f) * 43758.5f; return s - Mathf.Floor(s); }

    // where ball number i of count forms, from her feet in game pixels, when she faces left (mirror x when she faces right): one next to
    // her face, more of them in a fan over her, from the side she faces to the other
    public static Vector2 Spot(int i, int count)
    {
        if (count < 2) return new Vector2(-27f, 38f);
        float a = Mathf.PI * (1f - i / (float)(count - 1));
        return new Vector2(Mathf.Cos(a) * 29f, 38f + Mathf.Sin(a) * 34f);
    }

    // two flames that turn round each other, thicken and close into the ball. g: 0 to 1 over her charge. t: seconds, running on.
    // which: 0, 1, 2... for each ball, so they don't turn alike
    public static int Forming(Vector4[] fire, int n, Vector2 at, float g, float t, int which)
    {
        float whole = BallSize / 2f, turn = Mathf.PI * 2f * Turns * (g + 0.5f * g * g) + which * 1.3f;
        float shut = Ease(g / 0.68f), core = Ease((g - 0.42f) / 0.34f);
        float r = Mathf.Lerp(CircleStart / 2f, whole * 0.5f, shut), length = Mathf.Lerp(0.9f, 2.9f, Ease(g / 0.55f));
        float wide = Mathf.Lerp(1.8f, whole * 0.62f, Ease(g / 0.6f)) * Ease(g / 0.08f);
        for (int k = 0; k < 2; k++)
            for (int j = 0; j < 12 && n < fire.Length; j++)
            {
                float u = j / 11f, a = turn + k * Mathf.PI - u * length, away = r * (1f + 0.1f * u);
                fire[n++] = new Vector4(at.x + Mathf.Cos(a) * away, at.y - Mathf.Sin(a) * away, wide * (1f - u * 0.78f) * (0.9f + 0.14f * Mathf.Sin(j * 2.1f + t * 19f)), 1.05f - 0.5f * u);
            }
        if (core <= 0f) return n;
        if (n < fire.Length) fire[n++] = new Vector4(at.x, at.y, whole * 1.16f * core * (1f + 0.05f * Mathf.Sin(t * 22f + which)), Mathf.Lerp(0.9f, 1.35f, Ease((g - 0.75f) / 0.2f)));
        for (int j = 0; j < 5 && n < fire.Length; j++)
        {
            float a = turn * 1.1f + j * 1.257f;
            fire[n++] = new Vector4(at.x + Mathf.Cos(a) * whole * 0.55f * core, at.y - Mathf.Sin(a) * whole * 0.55f * core, whole * (0.55f + 0.14f * Mathf.Sin(t * 11f + j * 2f)) * core, 0.85f);
        }
        return n;
    }

    // the ball as it flies, with its tail. way: where it flies, one long. flown: how many pixels it has come
    public static int Ball(Vector4[] fire, int n, Vector2 at, Vector2 way, float flown, float t)
    {
        float whole = BallSize / 2f;
        for (int j = 0; j <= 6 && n < fire.Length; j++)
        {
            float q = j / 6f, l = Mathf.Min(flown, whole * 0.3f + q * Tail), off = Mathf.Sin(j * 1.9f + t * 26f) * q * whole * 0.35f;
            fire[n++] = new Vector4(at.x - way.x * l + way.y * off, at.y - way.y * l - way.x * off, whole * (1f - 0.8f * q), 1.05f - 0.6f * q);
        }
        if (n < fire.Length) fire[n++] = new Vector4(at.x, at.y, whole * 1.2f, 1.3f);
        return n;
    }

    // the flash where it leaves. since: seconds since it did
    public static int Flash(Vector4[] fire, int n, Vector2 at, float since)
    {
        float z = since / FlashTime, k = 1f - z;
        if (z < 0f || z >= 1f) return n;
        if (n < fire.Length) fire[n++] = new Vector4(at.x, at.y, BallSize * 0.75f * k, 1.3f);
        for (int j = 0; j < 6 && n < fire.Length; j++)
        {
            float a = j * Mathf.PI * 2f / 6f + 0.3f, l = BallSize * 0.8f * z;
            fire[n++] = new Vector4(at.x + Mathf.Cos(a) * l, at.y - Mathf.Sin(a) * l, BallSize * 0.3f * k, 0.8f);
        }
        return n;
    }

    // the burst as it hits. since: seconds since it did. turn: 0 to 3, another for every hit
    public static int Burst(Vector4[] fire, int n, Vector2 at, float since, float turn)
    {
        float z = since / HitTime;
        if (z < 0f || z >= 1f) return n;
        float whole = HitSize / 2f, e = 1f - (1f - z) * (1f - z) * (1f - z);
        for (int q = 0; q < 9 && n < fire.Length; q++)
        {
            float a = q / 9f * Mathf.PI * 2f + turn, l = whole * 0.72f * e * (0.75f + 0.4f * Hash(q));
            fire[n++] = new Vector4(at.x + Mathf.Cos(a) * l, at.y - Mathf.Sin(a) * l + z * z * 6f, whole * 0.52f * Mathf.Pow(1f - z, 0.7f) * (0.7f + 0.5f * Hash(q + 3f)), 1.05f - 0.7f * z);
        }
        if (z < 0.45f && n < fire.Length) fire[n++] = new Vector4(at.x, at.y, whole * 0.6f * Mathf.Sqrt(1f - z / 0.45f), 1.3f);
        return n;
    }
}
