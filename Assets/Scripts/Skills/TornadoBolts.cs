using UnityEngine;

// where the lightning of the Dandelion's tornado starts (Tommy's Tornado 1, 2027-01-01, GD - Dandelion Tornado Prompt). places are in game
// pixels (64 a tile) from the tornado's own place on the ground, y up. only maths in here
public static class TornadoBolts
{
    // bolts inside it, only for looks: this many that take turns, each starting again after so long
    public const int Inside = 4;
    public const float InsideEvery = 0.62f;

    private static float Hash(float n) { float s = Mathf.Sin(n * 127.1f + 11.7f) * 43758.5f; return s - Mathf.Floor(s); }

    // a place on the funnel, as TnFunnel in DandelionTornado.hlsl: how high (0 to 1) and at what angle. grown: 0 to 1 as it forms
    // size: 1, 1.35 with Hurricane
    public static Vector2 Place(float high, float angle, float t, float grown, float wide, float size)
    {
        float r = (32f + 68f * Mathf.Pow(high, 1.2f)) * wide * Mathf.Lerp(0.35f, 1f, grown);
        return new Vector2((Mathf.Cos(angle) * r + Mathf.Sin(t * 1.9f + high * 2.6f) * 14f * high) * size,
            (high * 160f * Mathf.Lerp(0.2f, 1f, grown) - Mathf.Sin(angle) * r * 0.4f) * size);
    }

    // where strike number n leaves it. ask once, as it strikes
    public static Vector2 StrikeFrom(int n, float t, float grown, float size)
    {
        float seed = n % 997 * 17f + 3f;
        return Place(0.55f + 0.4f * Hash(seed + 2f), Hash(seed + 6f) * Mathf.PI * 2f, t, grown, 0.9f, size);
    }

    // one of the bolts inside it, which: 0 to Inside - 1. false: none of that one now. a, b: from and to. since: seconds since it left.
    // number: for WindLightning.Bolt. near: in front of the insects, else behind them. some: are there insects in it; then there are fewer
    public static bool InsideBolt(int which, float t, float grown, float size, bool some, out Vector2 a, out Vector2 b, out float since, out int number, out bool near)
    {
        float q = t / InsideEvery + which * 0.41f, n = Mathf.Floor(q);
        float seed = n % 997f * 7f + which * 53f;
        since = (q - n) * InsideEvery;
        number = (int)seed;
        a = Vector2.zero;
        b = Vector2.zero;
        near = true;
        if (grown < 0.5f || Hash(seed) > (some ? 0.4f / 3f : 0.4f)) return false;
        float angle = Hash(seed + 6f) * Mathf.PI * 2f, length = 0.65f * (0.75f + 0.25f * Hash(seed + 4f)), low = Hash(seed + 2f) * (1f - length) + 0.02f;
        a = Place(Mathf.Min(1f, low + length), angle + 1f + Hash(seed + 8f) * 1.6f, t, grown, 0.9f, size);
        b = Place(low, angle, t, grown, 0.9f, size);
        near = Mathf.Sin(angle + 0.9f) >= 0f;
        return true;
    }
}
