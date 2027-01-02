using System.Collections.Generic;
using UnityEngine;

// what flies off the Wood Ant's acid and the Bombardier Beetle's fire (Tommy, 2027-01-02, GD - Wood Ant and Bombardier Effects Prompt). places and
// speeds are in game pixels, up is up. each of them is on its own once it is out

// bubbles of acid, twinkles of fire and hot drops
public class ShooterBits
{
    public enum Kind { Bubble, Hot }

    private struct Bit { public Kind kind; public Vector2 at, speed; public float falls, big, age, life; }

    private readonly List<Bit> bits = new List<Bit>();

    public bool Any => bits.Count > 0;

    // falls: how much faster it falls every second. big: 0 to 1
    public void Add(Kind kind, Vector2 at, Vector2 speed, float falls, float big, float life) =>
        bits.Add(new Bit { kind = kind, at = at, speed = speed, falls = falls, big = big, life = life });

    public void Step(float seconds)
    {
        int kept = 0;
        for (int i = 0; i < bits.Count; i++)
        {
            Bit one = bits[i];
            one.age += seconds;
            if (one.age >= one.life) continue;
            one.speed.y -= one.falls * seconds;
            one.at += one.speed * seconds;
            bits[kept++] = one;
        }
        bits.RemoveRange(kept, bits.Count - kept);
    }

    public void Draw(LightSpot on, int order)
    {
        foreach (Bit one in bits)
            if (one.kind == Kind.Bubble) ShooterPiece.Bubble(on, order, one.at, one.big, one.age / one.life);
            else ShooterPiece.Hot(on, order, one.at, one.big, one.age / one.life);
    }
}

// drops of acid, which melt into each other. one that meets the ground leaves a mark there (AcidGround)
public class AcidDrops
{
    // the prompt says up to a second for the ones of a shot that flies, and nothing for the others, which are on the ground before that
    private const float Life = 1f, Falls = 420f, ShrinksFrom = 0.7f, ShrinksBy = 0.5f, Smallest = 0.7f;
    // the line they meet the ground at, round the feet's, and how wide a mark one leaves
    private const float Lower = 8f, Higher = 5f, MarkWide = 1.5f;

    private struct Drop { public Vector2 at, speed; public float falls, radius, ground, age; }

    private readonly List<Drop> drops = new List<Drop>();
    private static Vector4[] list = new Vector4[128];

    public bool Any => drops.Count > 0;

    // feet: how far up the ground is there
    public void Add(Vector2 at, Vector2 speed, float radius, float feet, float falls = Falls) =>
        drops.Add(new Drop { at = at, speed = speed, radius = radius, falls = falls, ground = feet + Random.Range(-Lower, Higher) });

    private static float Now(Drop one) => one.radius * (1f - ShrinksBy * Mathf.Clamp01((one.age / Life - ShrinksFrom) / (1f - ShrinksFrom)));

    public void Step(float seconds)
    {
        int kept = 0;
        for (int i = 0; i < drops.Count; i++)
        {
            Drop one = drops[i];
            one.age += seconds;
            if (one.age >= Life) continue;
            one.speed.y -= one.falls * seconds;
            one.at += one.speed * seconds;
            if (one.speed.y < 0f && one.at.y <= one.ground)
            {
                AcidGround.Mark(new Vector2(one.at.x, one.ground), Now(one) * MarkWide);
                continue;
            }
            drops[kept++] = one;
        }
        drops.RemoveRange(kept, drops.Count - kept);
    }

    public void Draw(LightSpot on, int order)
    {
        if (drops.Count == 0) return;
        if (list.Length < drops.Count) list = new Vector4[drops.Count * 2];
        int count = 0;
        foreach (Drop one in drops)
        {
            float radius = Now(one);
            if (radius >= Smallest) list[count++] = new Vector4(one.at.x, one.at.y, radius, 0f);
        }
        ShooterPiece.Slime(on, order, list, count);
    }
}

// sparks of fire, each a white head with a tail
public class FireSparks
{
    private const float StartsOut = 4f, Slowest = 0.4f, Fastest = 1.25f, Falls = 200f, Drag = 2.6f, Shortest = 0.2f, Longest = 0.5f;

    private struct Spark { public Vector2 at, speed; public float falls, age, life; }

    private readonly List<Spark> sparks = new List<Spark>();

    public bool Any => sparks.Count > 0;

    // angle: in radians
    public void Throw(Vector2 from, float angle, float speed, float falls = Falls, float longest = Longest)
    {
        Vector2 way = ShooterPiece.Way(angle);
        sparks.Add(new Spark { at = from + way * StartsOut, speed = way * (speed * Random.Range(Slowest, Fastest)), falls = falls, life = Random.Range(Shortest, longest) });
    }

    public void Step(float seconds)
    {
        int kept = 0;
        for (int i = 0; i < sparks.Count; i++)
        {
            Spark one = sparks[i];
            one.age += seconds;
            if (one.age >= one.life) continue;
            one.speed.y -= one.falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - Drag * seconds);
            one.at += one.speed * seconds;
            sparks[kept++] = one;
        }
        sparks.RemoveRange(kept, sparks.Count - kept);
    }

    public void Draw(LightSpot on, int order)
    {
        foreach (Spark one in sparks) ShooterPiece.Spark(on, order, one.at, one.speed, ShooterPiece.S((1f - one.age / one.life) / 0.55f));
    }
}

// pieces of fire that run together
public class FireFlames
{
    private const float Coolest = 0.04f, Smallest = 1f;

    private struct Flame { public Vector2 at, speed; public float drag, falls, radius, age, life; }

    private readonly List<Flame> flames = new List<Flame>();
    private static Vector4[] list = new Vector4[128];

    public bool Any => flames.Count > 0;

    // waits: seconds until it is there
    public void Add(Vector2 at, Vector2 speed, float drag, float falls, float radius, float life, float waits = 0f) =>
        flames.Add(new Flame { at = at, speed = speed, drag = drag, falls = falls, radius = radius, life = life, age = -waits });

    public void Step(float seconds)
    {
        int kept = 0;
        for (int i = 0; i < flames.Count; i++)
        {
            Flame one = flames[i];
            one.age += seconds;
            if (one.age >= one.life) continue;
            if (one.age > 0f)
            {
                float moved = Mathf.Min(seconds, one.age);
                one.speed.y -= one.falls * moved;
                one.speed *= Mathf.Max(0f, 1f - one.drag * moved);
                one.at += one.speed * moved;
            }
            flames[kept++] = one;
        }
        flames.RemoveRange(kept, flames.Count - kept);
    }

    public void Draw(LightSpot on, int order)
    {
        if (flames.Count == 0) return;
        if (list.Length < flames.Count) list = new Vector4[flames.Count * 2];
        int count = 0;
        foreach (Flame one in flames)
        {
            if (one.age < 0f) continue;
            float v = one.age / one.life, radius = one.radius * Mathf.Lerp(0.6f, 1f, ShooterPiece.S(5f * v)) * (1f - 0.63f * v), heat = 1.05f * Mathf.Pow(1f - v, 0.8f);
            if (radius > Smallest && heat > Coolest) list[count++] = new Vector4(one.at.x, one.at.y, radius, heat);
        }
        ShooterPiece.Blaze(on, order, list, count);
    }
}
