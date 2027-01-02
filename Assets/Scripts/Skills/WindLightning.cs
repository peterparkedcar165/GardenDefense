using UnityEngine;

// the Dandelion's lightning as short straight pieces (Tommy's Lightning 2, 2027-01-01, GD - Dandelion Lightning Prompt): a jagged bolt
// with a second one that twists round it, and the small arcs that run over an insect it hit. WindLightning.hlsl draws a list of them.
// pieces: from x, y to x, y, in game pixels (64 a tile, y up). looks: half its thickness, how strong, how white. only maths in here: no
// objects, no garbage. each function adds to the lists and returns their new length
public static class WindLightning
{
    public const int Most = 64;
    public const float JumpTime = 0.05f, LastTime = 0.35f, ArcTime = 0.55f;

    private static float Hash(float n) { float s = Mathf.Sin(n * 127.1f + 11.7f) * 43758.5f; return s - Mathf.Floor(s); }

    private static int Piece(Vector4[] pieces, Vector4[] looks, int n, Vector2 a, Vector2 b, float thick, float strong, float white)
    {
        if (n >= pieces.Length || n >= looks.Length) return n;
        pieces[n] = new Vector4(a.x, a.y, b.x, b.y);
        looks[n] = new Vector4(thick * 0.5f, strong, white, 0f);
        return n + 1;
    }

    // a jagged way from a to b, as far as it has come (reach, 0 to 1). seed: which one. wild: how far it goes off the straight line
    private static int Jagged(Vector4[] pieces, Vector4[] looks, int n, Vector2 a, Vector2 b, float seed, float wild, float reach, float thick, float strong, float white)
    {
        float length = Mathf.Max(1f, Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)));
        int steps = Mathf.Clamp(Mathf.RoundToInt(length / 8f), 3, 39);
        float sideX = (b.y - a.y) / length, sideY = -(b.x - a.x) / length;
        Vector2 last = a;
        for (int j = 1; j <= steps; j++)
        {
            float u = j / (float)steps;
            if (u > reach + 0.000001f)
            {
                float part = reach * steps - (j - 1);
                if (part > 0f) n = Piece(pieces, looks, n, last, new Vector2(Mathf.Lerp(last.x, a.x + (b.x - a.x) * u, part), Mathf.Lerp(last.y, a.y + (b.y - a.y) * u, part)), thick, strong, white);
                break;
            }
            float off = (Hash(seed * 7.3f + j * 3.1f) - 0.5f) * 2f * wild * Mathf.Min(1f, Mathf.Min(u, 1f - u) * 5f)
                + (Hash(seed * 3.7f + Mathf.Floor(j / 3f)) - 0.5f) * wild * Mathf.Sin(Mathf.PI * u);
            Vector2 next = new Vector2(a.x + (b.x - a.x) * u + sideX * off, a.y + (b.y - a.y) * u + sideY * off);
            n = Piece(pieces, looks, n, last, next, thick, strong, white);
            last = next;
        }
        return n;
    }

    // one jump of the lightning. since: seconds since it left. t: seconds, running on. which: 0 from his wand, then 1, 2...
    // it has landed once since reaches JumpTime, and is over after JumpTime + LastTime. none at all now and then near its end: it flickers
    public static int Bolt(Vector4[] pieces, Vector4[] looks, int n, Vector2 a, Vector2 b, float since, float t, int which)
    {
        if (since < 0f || since > JumpTime + LastTime) return n;
        float reach = Mathf.Clamp01(since / JumpTime), gone = Mathf.Clamp01((since - JumpTime) / LastTime);
        float seed = which * 13f + 1f + Mathf.Floor(t * 40f) % 997f * 5f;
        if (gone > 0.35f && Hash(seed + 4f) < gone * 0.55f) return n;
        float strong = gone < 0.45f ? 1f : 1f - (gone - 0.45f) / 0.55f, thick = 2f * (gone < 0.3f ? 1f : 1f - (gone - 0.3f) * 0.7f);
        n = Jagged(pieces, looks, n, a, b, seed, 4f, reach, thick, strong, 1f);

        // the second one, that twists round it
        float length = Mathf.Max(1f, Mathf.Sqrt((b.x - a.x) * (b.x - a.x) + (b.y - a.y) * (b.y - a.y)));
        float sideX = (b.y - a.y) / length, sideY = -(b.x - a.x) / length;
        Vector2 last = a;
        for (int j = 0; j <= 24f * reach; j++)
        {
            float u = j / 24f;
            float off = Mathf.Sin(u * length / 13f - t * 22f) * 4.2f * Mathf.Sin(Mathf.PI * u) + (Hash(seed + j * 1.9f) - 0.5f) * 3f;
            Vector2 next = new Vector2(Mathf.Lerp(a.x, b.x, u) + sideX * off, Mathf.Lerp(a.y, b.y, u) + sideY * off);
            if (j > 0) n = Piece(pieces, looks, n, last, next, Mathf.Max(1f, thick * 0.55f), strong * 0.85f, 0.7f);
            last = next;
        }
        return n;
    }

    // the small arcs over an insect it hit. middle: of its body. since: seconds since the hit. which: another for each insect
    public static int Arcs(Vector4[] pieces, Vector4[] looks, int n, Vector2 middle, float since, float t, int which)
    {
        if (since < 0f || since > ArcTime) return n;
        float seed = Mathf.Floor(t * 16f) % 997f + which * 31f;
        for (int z = 0; z < 3; z++)
        {
            if (Hash(seed + z * 3f) < 0.35f + since * 0.6f) continue;
            float way = Hash(seed + z + 11f) * Mathf.PI * 2f;
            Vector2 a = new Vector2(middle.x + (Hash(seed + z) - 0.5f) * 44f, middle.y - (Hash(seed + z + 7f) - 0.5f) * 20f);
            n = Jagged(pieces, looks, n, a, new Vector2(a.x + Mathf.Cos(way) * 13f, a.y - Mathf.Sin(way) * 11f), seed + z * 17f, 4f, 1f, 1f, 1f - since * 1.2f, 1f);
        }
        return n;
    }
}
