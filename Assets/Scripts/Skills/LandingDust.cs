using UnityEngine;

// the dust where an insect falls to the ground, beside LandingDust.hlsl (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt). everything is in
// game pixels (64 a tile), y up. only maths in here: no objects, no garbage
public class LandingDust
{
    public const int Most = 18;

    private struct Puff { public Vector2 at, speed; public float radius, age, life; }
    private readonly Puff[] puffs = new Puff[Most];
    private int count;

    public int Count => count;

    // at: the insect's feet. wide: half of what is drawn of it, 20 for the wasp it was made with
    public void Land(Vector2 at, float wide)
    {
        count = Most;
        for (int q = 0; q < Most; q++)
        {
            float side = q % 2 == 1 ? 1f : -1f;
            puffs[q] = new Puff
            {
                at = new Vector2(at.x + side * Random.Range(wide * 0.2f, wide), at.y + Random.Range(-4f, 2f)),
                speed = new Vector2(side * Random.Range(30f, 120f), Random.Range(4f, 40f)),
                radius = Random.Range(4f, 9f), age = 0f, life = Random.Range(0.35f, 0.75f)
            };
        }
    }

    public void Step(float dt)
    {
        int kept = 0;
        float slow = Mathf.Max(0f, 1f - 3f * dt);
        for (int i = 0; i < count; i++)
        {
            Puff p = puffs[i];
            p.age += dt;
            if (p.age >= p.life) continue;
            p.speed = new Vector2(p.speed.x * slow, p.speed.y * slow);
            p.at = new Vector2(p.at.x + p.speed.x * dt, p.at.y + p.speed.y * dt);
            puffs[kept++] = p;
        }
        count = kept;
    }

    // for the shader's DustFog: x, y, radius, strength
    public int Fill(Vector4[] list)
    {
        for (int i = 0; i < count; i++)
        {
            float t = puffs[i].age / puffs[i].life, grow = Mathf.Clamp01(t * 2.5f);
            grow = grow * grow * (3f - 2f * grow);
            list[i] = new Vector4(puffs[i].at.x, puffs[i].at.y, puffs[i].radius * Mathf.Lerp(0.55f, 1f, grow) * (1f + t * 0.5f), 0.8f * Mathf.Pow(1f - t, 1.3f));
        }
        return count;
    }
}
