using System.Collections.Generic;
using UnityEngine;

// the sparkles that fly off a hit on the Iris's shield and off an insect she strikes back at (Tommy, 2027-01-01, GD - Iris Light Prompt):
// thrown once, then on their own in the world. they shrink and don't fade. also which picture of the sheet a sparkle is, for her sigil
public class IrisSparkles
{
    public const string Sheet = "Iris/IrisSparkles";
    // the colours of the sheet, by the row they start at
    public const int Violet = 0, Gold = 3, Water = 6;
    public const int Hangs = 3;
    private const float Drag = 3.4f, Falls = 110f;

    private struct Sparkle { public Vector2 at, speed; public float age, life, strong; public int row; }

    private readonly List<Sparkle> _all = new List<Sparkle>();

    public int Count => _all.Count;
    public void Clear() => _all.Clear();

    // the row of its size, from its colour's first. v: 0 to 1 over its life
    public static int SizeRow(float v, float strong)
    {
        float z = Mathf.Sin(Mathf.PI * v) * strong;
        return z > 0.75f ? 0 : z > 0.4f ? 1 : 2;
    }

    // one from a place in game pixels in the world. way: where it goes, give or take spread, both in degrees. up: so much more upward
    public void Throw(Vector2 from, float way, float spread, float speed, float up, float life, float strong, int colour)
    {
        float a = (way + Random.Range(-spread, spread)) * Mathf.Deg2Rad;
        _all.Add(new Sparkle { at = from, speed = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed + Vector2.up * up, life = life, strong = strong, row = colour });
    }

    // the oldest go, so no more than this many are left
    public void Keep(int most)
    {
        if (_all.Count > most) _all.RemoveRange(0, _all.Count - Mathf.Max(0, most));
    }

    public void Step(float seconds)
    {
        for (int i = _all.Count - 1; i >= 0; i--)
        {
            Sparkle one = _all[i];
            one.age += seconds;
            one.speed.y -= Falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - Drag * seconds);
            one.at += one.speed * seconds;
            if (one.age < one.life) _all[i] = one;
            else _all.RemoveAt(i);
        }
    }

    public void Draw(BodySpot on, int order)
    {
        Sprite[] cells = GlowArt.Sheet(Sheet);
        foreach (Sparkle one in _all) on.Spark(cells, one.row + SizeRow(one.age / one.life, one.strong), one.at, Hangs, true, order);
    }
}
