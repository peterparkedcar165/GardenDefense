using UnityEngine;

// elemental reactions beside their shader (Tommy's nine saves, 2027-01-02, GD - Elemental Reactions Prompt). everything is in game pixels
// (64 a tile), y up. only maths in here: no objects, no garbage

// the numbers ReactionBody of ElementReactions.hlsl wants for one insect, from what is on it
public class ReactionNumbers
{
    public const int Freeze = 0, Frostbite = 1, Fracture = 2, Brittle = 3, Steam = 4, Sludge = 5, Corrosion = 6, Count = 7;
    // of each: seconds since it began (since the balls touched), under 0 while it isn't on the insect, and 1, which goes to 0 over 0.3 s
    // once it has ended
    public readonly float[] age = { -1f, -1f, -1f, -1f, -1f, -1f, -1f };
    public readonly float[] left = new float[Count];
    // seconds since the last critical hit it took, since the last hit Brittle added to, and since Corrosion last took armor
    public float sinceCrit = 9f, sinceBrittleHit = 9f, sinceArmor = 9f;
    // how many hits Brittle has added to since it began
    public int brittleHits;
    // two elements meet: seconds since the balls touched, under 0 before. 9: nothing. their colours as in the shader (ER_FIRE to ER_WIND)
    public float meeting = 9f;
    public int first, second;
    // for insects wider than 80 px the shine on the glass needs more room: half of what is drawn of it, wide and 0.7 times high
    public float reach = 43f;

    public Vector4 ice, crack, glass, coat, light;

    private static float S(float z) { z = Mathf.Clamp01(z); return z * z * (3f - 2f * z); }
    // how much of a reaction is there: it comes in over 0.22 s
    private float There(int which) { return age[which] < 0f ? 0f : S(age[which] / 0.22f) * S(left[which]); }

    // t: seconds, running on. seed: a whole number of the insect's own. false: nothing of it is on the body, so nothing has to be drawn
    public bool Work(float t, float seed)
    {
        ice = crack = glass = coat = light = Vector4.zero;
        float k = There(Freeze);
        ice.x = 0.85f * k;
        k = There(Frostbite);
        if (k > 0f) { ice.y = (0.35f + 0.65f * S(age[Frostbite] / 3f)) * 1.1f * k; ice.z = 0.75f; }
        k = There(Fracture);
        if (k > 0f)
        {
            crack.x = S(age[Fracture] / 0.25f) * 1.5f * k;
            crack.y = Mathf.Max(0.9f * (0.8f + 0.3f * Mathf.Sin(5f * t + seed)), Mathf.Clamp01(1f - sinceCrit / 0.45f));
            crack.z = 0.5f * k;
        }
        k = There(Brittle);
        if (k > 0f)
        {
            glass.x = 0.7f * k;
            crack.w = Mathf.Min(4, brittleHits) * 0.3f * k;
            glass.z = sinceBrittleHit < 0.25f ? 1f : 0.5f;
            float u = Mathf.Repeat(age[Brittle], 1.4f) * 340f;
            glass.y = u < 127f + reach ? u - 22f - reach : 9999f;
        }
        k = There(Steam);
        glass.w = 0.35f * k * (0.75f + 0.25f * Mathf.Sin(6f * t + seed));
        k = There(Sludge);
        if (k > 0f) coat.x = 0.2875f * S(age[Sludge] / 0.7f) * S(left[Sludge]);
        k = There(Corrosion);
        if (k > 0f)
        {
            coat.y = 0.92f * S(age[Corrosion] / 3.2f);
            coat.z = k;
            if (sinceArmor < 0.4f) { light.x = 1f - sinceArmor / 0.4f; light.y = sinceArmor < 0.14f ? 1f : 0f; }
        }
        if (meeting > -0.12f && meeting < 0.6f)
        {
            light.z = 0.8f * S((meeting + 0.12f) / 0.1f) * (1f - S(meeting / 0.6f));
            light.w = first + 8f * second;
        }
        return ice.x + ice.z + crack.z + crack.w + glass.x + glass.w + coat.x + coat.z + light.z > 0f;
    }
}

// the two balls that fly in
public static class ReactionMeeting
{
    // both primers are used up, and this many seconds later the balls touch the insect and the reaction begins
    public const float Seconds = 0.3f;

    // where a ball is, from the insect's middle. which: 0 or 1. u: 0 to 1, 1 as it touches
    public static Vector2 Ball(int which, float u)
    {
        float a = which * Mathf.PI + u * u * 5.2f + 0.4f, r = Mathf.Lerp(46f, 3f, Mathf.Pow(u, 1.6f));
        return new Vector2(Mathf.Cos(a) * r, -Mathf.Sin(a) * r * 0.55f);
    }
    // it is behind the insect then, its trail with it
    public static bool Behind(int which, float u) => Ball(which, u).y > 0f;
}

// steam, and the smoke of Corrosion: puffs as the Snowdrop's IcePuffs, that may also rise faster and grow more. Fill gives ReactionFog its list
public class ReactionPuffs
{
    public const int Most = 32;

    private struct Puff { public Vector2 at, speed; public float drag, lift, grow, radius, strong, age, life; }
    private readonly Puff[] puffs = new Puff[Most];
    private int count;

    public int Count => count;

    // with no room left the oldest one goes. lift: px a second it rises faster every second. grow: 1 for a burst, 1.4 steam, 1.3 smoke
    public void Add(Vector2 at, Vector2 speed, float drag, float lift, float grow, float radius, float life, float strong)
    {
        if (count == Most)
        {
            count--;
            for (int i = 0; i < count; i++) puffs[i] = puffs[i + 1];
        }
        puffs[count++] = new Puff { at = at, speed = speed, drag = drag, lift = lift, grow = grow, radius = radius, life = life, strong = strong };
    }

    public void Step(float dt)
    {
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            Puff p = puffs[i];
            p.age += dt;
            if (p.age >= p.life) continue;
            p.speed.y += p.lift * dt;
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
            list[i] = new Vector4(puffs[i].at.x, puffs[i].at.y, puffs[i].radius * Mathf.Lerp(0.55f, 1f, grow) * (1f + puffs[i].grow * t * 0.5f), puffs[i].strong * Mathf.Pow(1f - t, 1.3f));
        }
        return count;
    }
}
