using UnityEngine;

// the Calendula's fire, as round pieces that run into each other (Tommy's Golden breath and Projectile 2, 2027-01-01, GD - Calendula
// Fire Prompt). each piece is a Vector4: x and y in game pixels (64 a tile, y up), its radius in pixels, its heat. CalendulaFire.hlsl
// draws a list of them, and the breath's list is also what hurts: one list for the eye and for the damage, so they can't disagree.
// only maths in here: no objects, no garbage. t is always seconds since her attack started, so nothing grows without end
public static class CalendulaFire
{
    // 64 until 2027-01-01, which a cone of 48 degrees filled already (Tommy: "having a wider angle should also mean having more particles
    // to blow when she attacks")
    public const int Most = 128;
    // how much of a flame's radius hurts
    public const float HurtShare = 0.6f;

    public const float HandSize = 18f;
    private const float StreamWidth = 7f, StreamArc = 4f, FlameSize = 20f, BurnOut = 0.45f, Rise = 16f, Flicker = 8f;

    private static float Ease(float z) { z = Mathf.Clamp01(z); return z * z * (3f - 2f * z); }
    private static float Hash(float n) { float s = Mathf.Sin(n * 127.1f + 11.7f) * 43758.5f; return s - Mathf.Floor(s); }

    // how big the flame on her hand is, 0 to 1. blow: when she blows. breath: how long she does
    public static float Grown(float t, float blow, float breath)
    {
        if (t < 0f) return 0f;
        if (t < blow) return Ease((t - 0.1f) / 0.32f);
        return t < blow + breath ? 1f - (t - blow) / breath : 0f;
    }

    // ---------- the breath ----------

    // flames for a cone: 40 for her first 30 degrees, never more than fit
    public static int FlameCount(float cone) { return Mathf.Clamp(Mathf.RoundToInt(40f * cone / 30f), 8, Most); }

    // flame number q of a breath, since: seconds since she blows. false when it isn't there. from: where the fire comes out of her hand.
    // aim: which way, in radians. cone: in degrees. reach: in pixels. travel: seconds to the end of it. seed: another whole number from
    // 0 to 90 for every breath. hurts: it still burns enough to hurt
    public static bool Flame(int q, int count, float since, Vector2 from, float aim, float cone, float reach, float travel, float breath, float seed, out Vector4 flame, out bool hurts)
    {
        flame = Vector4.zero;
        hurts = false;
        float age = since - q / (float)count * breath;
        if (age < 0f) return false;
        float life = travel * (0.9f + 0.1f * Hash(q + seed));
        float burnt = Mathf.Clamp01((age - life * 0.72f) / BurnOut);
        if (burnt >= 1f) return false;
        float z = Mathf.Clamp01(age / life);
        float angle = aim - (Hash(q + seed + 50f) + Hash(q + seed + 90f) - 1f) * 0.5f * cone * Mathf.PI / 180f;
        float along = reach * (0.84f + 0.16f * Hash(q + seed + 7f)) * (1f - (1f - z) * (1f - z));
        float up = Mathf.Max(0f, age - life * 0.6f) * Rise;
        float off = Mathf.Sin(age * 16f + q * 2.3f) * 2f * z;
        float size = z < 0.35f ? Mathf.Lerp(0.45f, 1f, z / 0.35f) : Mathf.Lerp(1f, 0.72f, (z - 0.35f) / 0.65f);
        float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
        flame.x = from.x + c * along + s * off;
        flame.y = from.y + s * along - c * off + up;
        flame.z = FlameSize / 2f * size * (0.75f + 0.5f * Hash(q + seed + 21f)) * Mathf.Pow(1f - burnt, 0.6f);
        flame.w = Mathf.Lerp(1.15f, 0.5f, z * 0.8f) * (1f - burnt * 0.75f);
        hurts = burnt < 0.5f;
        return true;
    }

    // ---------- what she gathers: her lantern, the stream, the flame on her hand. each adds to the list and returns its new length ----------

    public static int Lantern(Vector4[] fire, int n, Vector2 lantern, float t, float gather)
    {
        float k = Ease((t + 0.05f) / 0.12f) * (1f - Ease((t - gather) / 0.3f));
        if (k <= 0f) return n;
        for (int j = 0; j < 3 && n < fire.Length; j++)
            fire[n++] = new Vector4(lantern.x + Mathf.Sin(t * 11f + j) * 0.8f, lantern.y + j * 2.6f * k, (4.2f - j) * k, 0.9f - 0.2f * j);
        return n;
    }

    public static int Stream(Vector4[] fire, int n, Vector2 lantern, Vector2 hand, float grown, float t, float gather)
    {
        if (t < 0f || t > gather + 0.16f) return n;
        float head = Ease(t / 0.16f), tail = Ease((t - gather) / 0.16f);
        for (int j = 0; j < 16 && n < fire.Length; j++)
        {
            float u = Mathf.Repeat(j / 16f + t * 2.6f, 1f);
            if (u > head || u < tail) continue;
            float e = Ease(u), w = Mathf.Sin(u * 9f - t * 16f) * 1.6f;
            float x = Mathf.Lerp(lantern.x, hand.x, e);
            float y = Mathf.Lerp(lantern.y + 2f, hand.y + HandSize * 0.3f * grown, e) + Mathf.Sin(Mathf.PI * u) * StreamArc;
            fire[n++] = new Vector4(x + w * 0.5f, y - w, StreamWidth / 2f * (0.65f + 0.35f * Mathf.Sin(j * 2.4f + t * 9f)) * (1.1f - 0.45f * u) * Mathf.Min(1f, (head - u) * 8f + 0.4f), 0.95f);
        }
        return n;
    }

    public static int Hand(Vector4[] fire, int n, Vector2 hand, float grown, float t)
    {
        if (grown <= 0.03f) return n;
        float z = HandSize * grown, f = t * Flicker;
        for (int k = 0; k < 5 && n < fire.Length; k++)
        {
            float heat = k == 0 ? 1.1f : k == 1 ? 1f : k == 2 ? 0.75f : k == 3 ? 0.55f : 0.45f;
            fire[n++] = new Vector4(hand.x + Mathf.Sin(f - k * 1.1f) * k * 0.055f * z, hand.y + z * (0.18f + k * 0.19f + 0.03f * Mathf.Sin(f * 1.3f + k)), z * (0.36f - 0.055f * k), heat);
        }
        float q = Mathf.Repeat(f * 0.28f, 1f);
        if (n < fire.Length) fire[n++] = new Vector4(hand.x + Mathf.Sin(f * 0.7f) * z * 0.12f, hand.y + z * (0.85f + q * 0.55f), z * 0.15f * (1f - q), 0.5f * (1f - q) + 0.25f);
        return n;
    }

    // ---------- what her wisps shoot ----------

    public const float BoltSize = 12f, BoltTail = 13f, BurstSize = 20f, BurstTime = 0.42f, FlashTime = 0.16f;

    // the ball of fire and its tail. way: where it flies, one long. flown: how far it has come. t: seconds, running on
    public static int Bolt(Vector4[] fire, int n, Vector2 at, Vector2 way, float flown, float t)
    {
        float z = BoltSize / 2f;
        if (n < fire.Length) fire[n++] = new Vector4(at.x, at.y, z * 1.25f, 1.25f);
        for (int j = 1; j <= 5 && n < fire.Length; j++)
        {
            float q = j / 5f, l = Mathf.Min(flown, q * BoltTail);
            fire[n++] = new Vector4(at.x - way.x * l, at.y - way.y * l - Mathf.Sin(j * 1.9f + t * 30f) * q * z * 0.55f, z * (1.05f - 0.8f * q), 1f - 0.55f * q);
        }
        return n;
    }

    // the flash as it leaves the wisp. since: seconds since it did
    public static int Flash(Vector4[] fire, int n, Vector2 at, Vector2 way, float since)
    {
        float k = 1f - since / FlashTime;
        if (since < 0f || k <= 0f) return n;
        if (n < fire.Length) fire[n++] = new Vector4(at.x, at.y, BoltSize * 0.9f * k, 1.2f * k + 0.2f);
        for (int j = 0; j < 5 && n < fire.Length; j++)
        {
            float a = (j - 2) * 0.5f, l = BoltSize * (1f - k) * 1.1f, c = Mathf.Cos(a) * l, s = Mathf.Sin(a) * l;
            fire[n++] = new Vector4(at.x + way.x * c + way.y * s, at.y + way.y * c - way.x * s, BoltSize * 0.35f * k, 0.7f);
        }
        return n;
    }

    // the burst as it hits. since: seconds since it did
    public static int Burst(Vector4[] fire, int n, Vector2 at, float since)
    {
        float z = since / BurstTime;
        if (z < 0f || z >= 1f) return n;
        float whole = BurstSize / 2f, e = 1f - (1f - z) * (1f - z) * (1f - z);
        for (int q = 0; q < 9 && n < fire.Length; q++)
        {
            float a = q / 9f * Mathf.PI * 2f + 0.4f, l = whole * 0.72f * e * (0.75f + 0.4f * Hash(q));
            fire[n++] = new Vector4(at.x + Mathf.Cos(a) * l, at.y - Mathf.Sin(a) * l + z * z * 6f, whole * 0.52f * Mathf.Pow(1f - z, 0.7f) * (0.7f + 0.5f * Hash(q + 3f)), 1.05f - 0.7f * z);
        }
        if (z < 0.45f && n < fire.Length) fire[n++] = new Vector4(at.x, at.y, whole * 0.6f * Mathf.Sqrt(1f - z / 0.45f), 1.3f);
        return n;
    }
}
