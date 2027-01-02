using UnityEngine;

// how far every pixel round a shot is from the shot itself, for the glow of the Dandelion's psychic hold (2027-01-01, GD - Dandelion Hold
// Prompt). made once for each sprite a shot has, and kept. only maths in here
public static class ShotGlow
{
    // the glow reaches this far past the shot, in game pixels
    public const int Reach = 15;

    // drawn: which pixels of the sprite are drawn, wide x high, from its bottom left. edge: how many pixels to add on every side
    // (Reach divided by how big one of its pixels is drawn, rounded up). back comes (wide + 2 * edge) x (high + 2 * edge) distances in the
    // sprite's own pixels, 0 on the shot. times the size one of its pixels is drawn at, that is 'away' in PsychicGlow
    public static float[] Distances(bool[] drawn, int wide, int high, int edge)
    {
        int w = wide + 2 * edge, h = high + 2 * edge;
        float[] away = new float[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int px = x - edge, py = y - edge;
                if (px >= 0 && py >= 0 && px < wide && py < high && drawn[py * wide + px]) continue;
                float best = (edge + 1f) * (edge + 1f);
                for (int j = Mathf.Max(0, py - edge); j <= Mathf.Min(high - 1, py + edge); j++)
                    for (int i = Mathf.Max(0, px - edge); i <= Mathf.Min(wide - 1, px + edge); i++)
                        if (drawn[j * wide + i]) best = Mathf.Min(best, (i - px) * (i - px) + (j - py) * (j - py));
                away[y * w + x] = Mathf.Sqrt(best);
            }
        return away;
    }
}
