using UnityEngine;

// the Snowdrop's ice beside its shader (Tommy's saves of 2027-01-02, GD - Snowdrop Ice Prompt). everything is in game pixels (64 a tile), y
// up. only maths in here: no objects, no garbage

// a cloud of soft snow: its puffs fly, slow down, grow and thin out. Fill gives SnowdropIce.hlsl's IceFog its list
public class IcePuffs
{
    public const int Most = 32;

    private struct Puff { public Vector2 at, speed; public float drag, radius, strong, age, life; }
    private readonly Puff[] puffs = new Puff[Most];
    private int count;

    public int Count => count;

    // with no room left the oldest one goes
    public void Add(Vector2 at, Vector2 speed, float drag, float radius, float life, float strong)
    {
        if (count == Most)
        {
            count--;
            for (int i = 0; i < count; i++) puffs[i] = puffs[i + 1];
        }
        puffs[count++] = new Puff { at = at, speed = speed, drag = drag, radius = radius, life = life, strong = strong };
    }

    // a puff as something hits. radius: 13 for a snowball, 18 for a mark that bursts. pieces: 9 and 11
    public void Burst(Vector2 at, float radius, int pieces)
    {
        for (int q = 0; q < pieces; q++)
        {
            float a = q / (float)pieces * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f), s = radius * Random.Range(1.2f, 3.4f);
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Add(at + new Vector2(way.x * radius * 0.2f, way.y * radius * 0.15f), new Vector2(way.x * s, way.y * s * 0.7f + 8f), 4.5f,
                radius * Random.Range(0.35f, 0.6f), Random.Range(0.35f, 0.75f), 0.95f);
        }
    }

    public void Step(float dt)
    {
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            Puff p = puffs[i];
            p.age += dt;
            if (p.age >= p.life) continue;
            p.speed *= Mathf.Max(0f, 1f - p.drag * dt);
            p.at += p.speed * dt;
            puffs[kept++] = p;
        }
        count = kept;
    }

    public int Fill(Vector4[] list)
    {
        for (int i = 0; i < count; i++)
        {
            float t = puffs[i].age / puffs[i].life, grow = Mathf.Clamp01(t * 2.5f);
            grow = grow * grow * (3f - 2f * grow);
            list[i] = new Vector4(puffs[i].at.x, puffs[i].at.y, puffs[i].radius * Mathf.Lerp(0.55f, 1f, grow) * (1f + t * 0.5f), puffs[i].strong * Mathf.Pow(1f - t, 1.3f));
        }
        return count;
    }
}

// where the flakes of his bond are. a: his feet, b: the other plant's. kind: the row of snow_bits.png, 0 the biggest to 3 the smallest
public static class SnowBond
{
    private static float Hash(float n) { float s = Mathf.Sin(n * 127.1f + 11.7f) * 43758.5f; return s - Mathf.Floor(s); }

    // the bond's own sway, as SnSway in the shader
    private static float Sway(float s, float whole, float t) { float u = s / whole; return Mathf.Sin(u * 7f - t * 2.2f) * 24f * u * (1f - u); }

    private static Vector2 At(Vector2 a, Vector2 b, float s, float whole, float off)
    {
        Vector2 way = (b - a) / whole;
        return a + way * s + new Vector2(way.y, -way.x) * off;
    }

    // ---------- the string of snowflakes ----------

    public static int StringCount(float whole) { return Mathf.Max(0, Mathf.CeilToInt((whole - 30f) / 40f)); }

    public static Vector2 StringFlake(int q, Vector2 a, Vector2 b, float t, out int kind, out float solid, out float along)
    {
        float whole = Mathf.Max(1f, Vector2.Distance(a, b));
        along = 30f + 40f * q;
        kind = q % 4 == 0 ? 0 : q % 4 == 2 ? 1 : 2;
        solid = 0.85f + 0.15f * Mathf.Sin(t * 3.4f + q * 1.9f);
        return At(a, b, along, whole, Sway(along, whole, t)) - new Vector2(0f, Mathf.Sin(t * 2.4f + q) * 1.2f);
    }

    // ---------- the snow that drifts from him to the other plant ----------

    // as many for every pixel as Tommy's 24 on a bond of 185 px, and never more than 72
    public static int DriftCount(float whole) { return Mathf.Clamp(Mathf.RoundToInt(whole * 24f / 185f), 6, 72); }

    public static Vector2 DriftFlake(int q, Vector2 a, Vector2 b, float t, out int kind, out float solid, out float along)
    {
        float whole = Mathf.Max(1f, Vector2.Distance(a, b));
        // 31 px a second, a little more or less for each
        float u = Mathf.Repeat(t * 0.168f * 185f / whole * (0.7f + 0.6f * Hash(q + 2f)) + Hash(q), 1f);
        along = u * whole;
        float off = Mathf.Sin(u * 9f + q * 2.1f + t) * (4f + 7f * Hash(q + 5f)) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.05f));
        kind = 3 - Mathf.FloorToInt(Hash(q + 8f) * 3.4f);
        solid = Mathf.Clamp01(u * 8f) * Mathf.Clamp01((1f - u) * 8f);
        return At(a, b, along, whole, Sway(along, whole, t) + off);
    }
}
