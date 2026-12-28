using System.Collections.Generic;
using UnityEngine;

// where a painted body is, for the thin line round it (FriendFoeOutlines). painted art is many times finer than the map and see
// through in places: a fly's middle, a wing, the dust of a moth, so a line round its plain pixels would paint the inside of the
// body and ring every speck. so it is read once per sprite, on a grid of about two cells to a pixel of the map: a cell is body when
// at least half of it is drawn solid, gaps too narrow for a line on both sides are closed, holes are filled and specks left out
// (Claude's numbers, picked from pictures of every painted insect). wings that are drawn see through stay outside the line, as the
// prompt has it for shadows. pixel art needs none: its own pixels are its outline
public static class OutlineMask
{
    // art with more pixels to a tile than this is painted. the pixel art of the game has 41 to 75, the painted one 320 and up
    private const float PaintedFrom = 128f;
    private const float CellsPerTile = 128f, PixelsPerTile = 64f;
    // gaps up to twice this many cells are closed
    private const int Close = 2;
    // a part smaller than this many pixels of the map is a speck
    private const float LeastPart = 6f;

    public static bool Painted(float perTile) => perTile > PaintedFrom;

    // the mask of one part of a sheet, whose art has perTile pixels to a tile: at least half is body, less isn't, smooth in between.
    // used: how much of it the part takes up. null when its pixels can't be read
    public static Texture2D Make(Texture2D sheet, RectInt part, float perTile, float leastAlpha, out Vector2 used)
    {
        used = Vector2.one;
        byte[] alpha = PixelMask.AlphaOf(sheet, part);
        if (alpha == null) return null;
        int cell = Mathf.Max(1, Mathf.RoundToInt(perTile / CellsPerTile));
        int across = (part.width + cell - 1) / cell, up = (part.height + cell - 1) / cell;

        // how much of each cell is drawn solid. an empty edge all round it, so what is closed and filled ends at the frame
        const int edge = Close + 1;
        int w = across + edge * 2, h = up + edge * 2;
        float[] cover = new float[w * h];
        bool[] solid = new bool[w * h];
        byte least = (byte)Mathf.Clamp(Mathf.CeilToInt(leastAlpha), 1, 255);
        for (int cy = 0; cy < up; cy++)
            for (int cx = 0; cx < across; cx++)
            {
                int x0 = cx * cell, x1 = Mathf.Min(x0 + cell, part.width), y0 = cy * cell, y1 = Mathf.Min(y0 + cell, part.height), drawn = 0;
                for (int y = y0; y < y1; y++)
                    for (int i = y * part.width + x0, end = y * part.width + x1; i < end; i++)
                        if (alpha[i] >= least) drawn++;
                int at = (cy + edge) * w + cx + edge;
                cover[at] = drawn / (float)((x1 - x0) * (y1 - y0));
                solid[at] = cover[at] >= 0.5f;
            }

        bool[] closed = Grown(Grown(solid, w, h, true), w, h, false);
        for (int i = 0; i < solid.Length; i++) solid[i] |= closed[i];
        FillHoles(solid, w, h);
        float cells = perTile / PixelsPerTile / cell;
        DropSpecks(solid, w, h, LeastPart * cells * cells);

        byte[] mask = new byte[across * up];
        for (int cy = 0; cy < up; cy++)
            for (int cx = 0; cx < across; cx++)
            {
                int at = (cy + edge) * w + cx + edge;
                mask[cy * across + cx] = (byte)Mathf.RoundToInt(255f * (solid[at] ? Mathf.Max(cover[at], 0.75f) : Mathf.Min(cover[at], 0.49f)));
            }
        Texture2D made = new Texture2D(across, up, TextureFormat.Alpha8, false, true) { name = sheet.name + " Outline", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        made.SetPixelData(mask, 0);
        made.Apply(false, true);
        used = new Vector2(part.width / (float)(across * cell), part.height / (float)(up * cell));
        return made;
    }

    // what is so (true or false) made bigger by Close cells on all sides, round at the corners
    private static bool[] Grown(bool[] from, int w, int h, bool what)
    {
        bool[] to = (bool[])from.Clone();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (from[y * w + x] != what) continue;
                // the inside of an area has nothing to add
                if (x > 0 && y > 0 && x < w - 1 && y < h - 1 && from[y * w + x - 1] == what && from[y * w + x + 1] == what
                    && from[(y - 1) * w + x] == what && from[(y + 1) * w + x] == what) continue;
                for (int dy = -Close; dy <= Close; dy++)
                    for (int dx = -Close; dx <= Close; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (dx * dx + dy * dy <= Close * Close + 1 && nx >= 0 && ny >= 0 && nx < w && ny < h) to[ny * w + nx] = what;
                    }
            }
        return to;
    }

    // the empty cells that can't be reached from the empty edge become solid
    private static void FillHoles(bool[] solid, int w, int h)
    {
        bool[] outside = new bool[w * h];
        Stack<int> open = new Stack<int>();
        outside[0] = true;
        open.Push(0);
        void Reach(int i)
        {
            if (solid[i] || outside[i]) return;
            outside[i] = true;
            open.Push(i);
        }
        while (open.Count > 0)
        {
            int i = open.Pop(), x = i % w, y = i / w;
            if (x > 0) Reach(i - 1);
            if (x < w - 1) Reach(i + 1);
            if (y > 0) Reach(i - w);
            if (y < h - 1) Reach(i + w);
        }
        for (int i = 0; i < solid.Length; i++) solid[i] = !outside[i];
    }

    // parts of fewer cells than that are taken out, cells that touch at a corner being one part
    private static void DropSpecks(bool[] solid, int w, int h, float least)
    {
        bool[] seen = new bool[w * h];
        List<int> part = new List<int>();
        for (int first = 0; first < solid.Length; first++)
        {
            if (!solid[first] || seen[first]) continue;
            part.Clear();
            part.Add(first);
            seen[first] = true;
            for (int at = 0; at < part.Count; at++)
            {
                int x = part[at] % w, y = part[at] / w;
                for (int ny = Mathf.Max(0, y - 1); ny <= Mathf.Min(h - 1, y + 1); ny++)
                    for (int nx = Mathf.Max(0, x - 1); nx <= Mathf.Min(w - 1, x + 1); nx++)
                    {
                        int next = ny * w + nx;
                        if (!solid[next] || seen[next]) continue;
                        seen[next] = true;
                        part.Add(next);
                    }
            }
            if (part.Count < least) foreach (int i in part) solid[i] = false;
        }
    }
}
