using UnityEngine;

// the smoke of Thousand Cuts' shadow beside its shader (Tommy's Thousand cuts 1, 2027-01-02, GD - Leaf Assassin Cuts Prompt): what rolls out
// from him as he casts, billows along the edge and rises in it. everything is in game pixels (64 a tile), y up. radius: his Attack
// Range. only maths in here: no objects, no garbage
public class LeafSmoke
{
    public const int Most = 512;
    // Back: over the shadow, under everything that stands on it. Ground: the wisps, over Back. Front: over the insects and him
    public const int Back = 0, Ground = 1, Front = 2;

    private struct Puff { public Vector2 at, speed; public float drag, radius, strong, age, life; public int layer; }
    private readonly Puff[] puffs = new Puff[Most];
    private int count;
    private float edgeOwed, wispsOwed;

    public int Count => count;

    // how far the shadow has rolled out, age seconds after his cast
    public static float Grow(float age) { float u = 1f - Mathf.Clamp01(age / 0.45f); return 1f - u * u * u; }
    // how much of it is left, this long after Thousand Cuts is over. 1 before
    public static float Left(float since) { float u = Mathf.Clamp01(since / 0.6f); return 1f - u * u * (3f - 2f * u); }

    // as he casts
    public void Begin(Vector2 middle, float radius)
    {
        count = 0;
        edgeOwed = wispsOwed = 0f;
        int burst = Mathf.RoundToInt(34f * radius / 160f);
        for (int q = 0; q < burst; q++)
        {
            float a = q / (float)burst * Mathf.PI * 2f + Random.Range(-0.1f, 0.1f), s = radius * Random.Range(1.5f, 3.1f), x = Mathf.Cos(a), y = Mathf.Sin(a);
            Add(Back, new Vector2(middle.x + x * 6f, middle.y + y * 6f), new Vector2(x * s, y * s + 4f), 3.1f, Random.Range(9f, 18f), Random.Range(0.5f, 0.95f), 0.95f);
        }
    }

    // age: seconds since his cast. running: Thousand Cuts isn't over yet. after it call this until Count is 0
    public void Step(float dt, Vector2 middle, float radius, float age, bool running)
    {
        float grown = Grow(age), r = radius * grown, wide = radius / 160f;
        if (running && grown > 0.6f)
        {
            edgeOwed += 30f * wide * dt;
            for (; edgeOwed >= 1f; edgeOwed--)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), q = r + Random.Range(-7f, 3f), x = Mathf.Cos(a), y = Mathf.Sin(a);
                float vx = x * Random.Range(-4f, 9f) + y * Random.Range(4f, 16f), vy = y * Random.Range(-4f, 5f) - x * Random.Range(2f, 8f) + Random.Range(9f, 26f);
                Add(y < -0.15f ? Front : Back, new Vector2(middle.x + x * q, middle.y + y * q), new Vector2(vx, vy), 0.9f, Random.Range(9f, 20f), Random.Range(0.8f, 1.5f), Random.Range(0.7f, 1f));
            }
        }
        if (running && grown > 0.9f)
        {
            wispsOwed += 32f * wide * wide * dt;
            for (; wispsOwed >= 1f; wispsOwed--)
            {
                float a = Random.Range(0f, Mathf.PI * 2f), q = r * Mathf.Sqrt(Random.Range(0f, 0.85f));
                Add(Ground, new Vector2(middle.x + Mathf.Cos(a) * q, middle.y + Mathf.Sin(a) * q), new Vector2(Random.Range(-9f, 9f), Random.Range(10f, 28f)), 0.5f, Random.Range(6f, 14f), Random.Range(0.8f, 1.5f), Random.Range(0.6f, 0.95f));
            }
        }
        int kept = 0;
        for (int i = 0; i < count; i++)
        {
            Puff p = puffs[i];
            p.age += dt;
            if (p.age >= p.life) continue;
            float slow = Mathf.Max(0f, 1f - p.drag * dt);
            p.speed = new Vector2(p.speed.x * slow, p.speed.y * slow);
            p.at = new Vector2(p.at.x + p.speed.x * dt, p.at.y + p.speed.y * dt);
            puffs[kept++] = p;
        }
        count = kept;
    }

    // the puffs of one layer for the shader's SmokePuff, oldest first: x, y, radius, strength. comes back with how many
    public int Fill(int layer, Vector4[] list)
    {
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            if (puffs[i].layer != layer) continue;
            float t = puffs[i].age / puffs[i].life, grow = Mathf.Clamp01(t * 2.5f);
            grow = grow * grow * (3f - 2f * grow);
            list[n++] = new Vector4(puffs[i].at.x, puffs[i].at.y, puffs[i].radius * Mathf.Lerp(0.55f, 1f, grow) * (1f + t * 0.5f), puffs[i].strong * Mathf.Pow(1f - t, 1.3f));
        }
        return n;
    }

    // with no room left it is not added
    private void Add(int layer, Vector2 at, Vector2 speed, float drag, float radius, float life, float strong)
    {
        if (count < Most) puffs[count++] = new Puff { at = at, speed = speed, drag = drag, radius = radius, life = life, strong = strong, age = 0f, layer = layer };
    }
}
