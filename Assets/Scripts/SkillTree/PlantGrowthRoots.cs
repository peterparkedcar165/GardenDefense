using System;
using UnityEngine;

// the roots of the plant growth screen, drawn pixel by pixel into the 480 by 604 ground texture. it ports the mockup's
// drawRoots (Tommy, 2026-12-24, GD - Plant Growth Roots Prompt) and comes out the same to the pixel as the browser drew it.
// one root goes from each node of the step above to each node of a step, the first step's from the plant's base. a root
// is a quadratic through a midpoint moved sideways by up to 8 either way (park and miller, seed 3, one number for each
// root drawn), with a wobble of sin(t times 9 plus the level) times 1.6, max(2, round(6 minus level times 0.4)) thick with
// a 1 px edge each side. grown roots are bark coloured with root hairs, growing roots are blue and grow downward, roots
// not grown yet are dotted. the caller says which root is which; the ones into or out of a fork's unchosen node come as
// hidden and are skipped before their random number, as the mockup's closed slots are.
// the browser keeps premultiplied 8 bit colour and blends the dots and the half pixel root hairs in its own integer way
// (measured in edge, every case), so the pixels are premultiplied while drawing and turned back at the end the way
// toDataURL does it
public static class PlantGrowthRoots
{
    public const int Width = 480, Height = 604;

    public enum Link { Hidden, NotGrown, Growing, Grown }

    // art px, x right and y down from the ground image's top: the plant's base, where the first step's roots start
    public static readonly Vector2Int Base = new Vector2Int(240, 79);

    // the ground starts at y 80, each step's layer is 48 deep and its node sits 26 into it. a single node wiggles
    // sideways by step, a fork's two nodes sit at x 196 and 284
    const int Sky = 80, LayerHeight = 48, NodeDepth = 26, Middle = 240, ForkLeft = 196, ForkRight = 284;
    static readonly int[] Wiggle = { 0, -14, 10, -8, 0, 12, -12, 6, -6, 0 };

    // a root is 41 points, t from 0 to 1 in 40 steps
    const int Segments = 40;

    static readonly Color32 GrownBody = new Color32(0xE8, 0xD6, 0xAE, 255);
    static readonly Color32 GrownEdge = new Color32(0x7A, 0x5C, 0x38, 255);
    static readonly Color32 GrownLight = new Color32(0xFF, 0xF4, 0xD8, 255);
    static readonly Color32 Hair = new Color32(0xD8, 0xC4, 0x9A, 255);
    static readonly Color32 GrowingBody = new Color32(0xA8, 0xEC, 0xFF, 255);
    static readonly Color32 GrowingEdge = new Color32(0x3F, 0x7F, 0x9A, 255);
    static readonly Color32 GrowingLight = new Color32(0xE6, 0xFB, 0xFF, 255);

    // a dot is rgba (240, 225, 190, 0.75): the browser holds it as alpha 191 with the colour premultiplied and rounded,
    // and a dot pixel keeps (c times 65) >> 8 of what is under it, 65 being 256 minus 191
    const int DotR = 180, DotG = 169, DotB = 142, DotA = 191, DotKeep = 65;

    // a root hair on a half pixel (odd thickness) covers each of its two pixels at 127 of 255: the hair colour times
    // 128 >> 8, over (c times 129) >> 8 of what is under it
    const int HalfR = (0xD8 * 128) >> 8, HalfG = (0xC4 * 128) >> 8, HalfB = (0x9A * 128) >> 8, HalfA = (255 * 128) >> 8;
    const int HalfKeep = 129;

    // the float nearest 1 / 255, as the browser's readback scales a byte
    const float OneOver255 = 1f / 255f;

    // the pixels drawn on, so only they are turned back from premultiplied
    struct Area
    {
        public int minX, maxX, minY, maxY;

        public void Add(int x0, int x1, int y)
        {
            if (x0 < minX) minX = x0;
            if (x1 > maxX) maxX = x1;
            if (y < minY) minY = y;
            if (y > maxY) maxY = y;
        }
    }

    // art px, x right and y down from the ground image's top, of a node (0 based) of a step (0 based) that has count
    // nodes. a step of 2 is the fork; a step past the wiggle table does not wiggle
    public static Vector2Int NodePosition(int step, int node, int count)
    {
        int y = Sky + step * LayerHeight + NodeDepth;
        if (count >= 2) return new Vector2Int(node == 0 ? ForkLeft : ForkRight, y);
        int wiggle = step >= 0 && step < Wiggle.Length ? Wiggle[step] : 0;
        return new Vector2Int(Middle + wiggle, y);
    }

    // clears the buffer to transparent and draws every link. order: for each step s from 0, for each node n of s, for
    // each node m of step s minus 1 (for step 0 a single link from Base, with m as minus 1): linkState(s, n, m). a
    // Hidden link is skipped before its random number is drawn, exactly like the mockup's closed slots return before
    // calling r(). grow (0..1) is how far every Growing link has grown, as drawRoots(grow) does. buffer layout as
    // Unity's Texture2D.SetPixels32 wants: art (x, y) at index (Height minus 1 minus y) times Width plus x.
    // a step with no nodes above it is linked from Base, as in the mockup; steps of more than 2 nodes use their first 2
    public static void Draw(Color32[] pixels, int[] stepCounts, Func<int, int, int, Link> linkState, float grow)
    {
        if (pixels == null || pixels.Length < Width * Height)
            throw new ArgumentException("needs Width times Height pixels", nameof(pixels));
        Array.Clear(pixels, 0, Width * Height);
        if (stepCounts == null || linkState == null) return;

        // how far a growing root reaches: point round(40 times grow), javascript's rounding. below 0 it draws nothing
        double reach = RoundHalfUp(Segments * (double)grow);
        int growLimit = reach >= Segments ? Segments : reach >= 0 ? (int)reach : -1;

        Span<int> xs = stackalloc int[Segments + 1];
        Span<int> ys = stackalloc int[Segments + 1];
        var area = new Area { minX = Width, maxX = -1, minY = Height, maxY = -1 };
        long seed = 3;
        for (int s = 0; s < stepCounts.Length; s++)
        {
            int count = Math.Min(stepCounts[s], 2);
            int above = s == 0 ? 0 : Math.Min(stepCounts[s - 1], 2);
            bool fromBase = above <= 0;
            for (int n = 0; n < count; n++)
            {
                Vector2Int b = NodePosition(s, n, count);
                for (int m = 0; m < (fromBase ? 1 : above); m++)
                {
                    Link state = linkState(s, n, fromBase ? -1 : m);
                    if (state == Link.Hidden) continue;
                    Vector2Int a = fromBase ? Base : NodePosition(s - 1, m, above);
                    seed = seed * 48271 % 2147483647;
                    DrawRoot(pixels, a, b, s + 1, state, seed / 2147483647.0, growLimit, xs, ys, ref area);
                }
            }
        }
        Unpremultiply(pixels, area);
    }

    // one root, level being its lower node's step counted from 1. the maths keeps the mockup's doubles and their order
    static void DrawRoot(Color32[] pixels, Vector2Int a, Vector2Int b, int level, Link state, double random,
        int growLimit, Span<int> xs, Span<int> ys, ref Area area)
    {
        int thick = Math.Max(2, (int)RoundHalfUp(6 - level * 0.4));
        double mx = (a.x + b.x) / 2.0 + (random - 0.5) * 16, my = (a.y + b.y) / 2.0;
        for (int i = 0; i <= Segments; i++)
        {
            double t = i / (double)Segments;
            double x = (1 - t) * (1 - t) * a.x + 2 * (1 - t) * t * mx + t * t * b.x + Math.Sin(t * 9 + level) * 1.6;
            double y = (1 - t) * (1 - t) * a.y + 2 * (1 - t) * t * my + t * t * b.y;
            xs[i] = (int)RoundHalfUp(x);
            ys[i] = (int)RoundHalfUp(y);
        }

        // not grown: 2 points on, 2 off, each a 2 px dot from x minus 1
        if (state == Link.NotGrown)
        {
            for (int i = 0; i <= Segments; i++)
            {
                if (i % 4 >= 2) continue;
                Dot(pixels, xs[i] - 1, ys[i], ref area);
                Dot(pixels, xs[i], ys[i], ref area);
            }
            return;
        }

        bool grown = state == Link.Grown;
        Color32 body = grown ? GrownBody : GrowingBody, edge = grown ? GrownEdge : GrowingEdge;
        Color32 light = grown ? GrownLight : GrowingLight;
        int last = state == Link.Growing ? growLimit : Segments;

        // every edge first, then the body with its highlight on the left, point by point; the last point is 1 narrower
        for (int i = 0; i <= last; i++)
        {
            int w = thick - i / Segments;
            Fill(pixels, xs[i] - (w >> 1) - 1, ys[i], w + 2, edge, ref area);
        }
        for (int i = 0; i <= last; i++)
        {
            int w = thick - i / Segments;
            Fill(pixels, xs[i] - (w >> 1), ys[i], w, body, ref area);
            Fill(pixels, xs[i] - (w >> 1), ys[i], 1, light, ref area);
        }
        if (!grown) return;

        // root hairs every 7th point from the 4th, sides taking turns, slanting down 1 px every 2. the mockup puts a hair
        // pixel at x plus side times (thick / 2 plus j), between two pixels when the thickness is odd
        for (int i = 4; i < Segments; i += 7)
        {
            int side = i % 2 == 1 ? 1 : -1;
            for (int j = 1; j < 6 + i % 4; j++)
            {
                int twice = 2 * xs[i] + side * (thick + 2 * j), y = ys[i] + (j >> 1);
                if ((twice & 1) == 0)
                {
                    Fill(pixels, twice >> 1, y, 1, Hair, ref area);
                }
                else
                {
                    HalfHair(pixels, twice >> 1, y, ref area);
                    HalfHair(pixels, (twice >> 1) + 1, y, ref area);
                }
            }
        }
    }

    // an opaque row of pixels
    static void Fill(Color32[] pixels, int x, int y, int width, Color32 colour, ref Area area)
    {
        if ((uint)y >= Height) return;
        int x0 = Math.Max(x, 0), x1 = Math.Min(x + width, Width);
        if (x0 >= x1) return;
        int row = (Height - 1 - y) * Width;
        for (int i = x0; i < x1; i++) pixels[row + i] = colour;
        area.Add(x0, x1 - 1, y);
    }

    // one dot pixel over what is there, premultiplied
    static void Dot(Color32[] pixels, int x, int y, ref Area area)
    {
        if ((uint)x >= Width || (uint)y >= Height) return;
        int k = (Height - 1 - y) * Width + x;
        Color32 c = pixels[k];
        pixels[k] = new Color32((byte)(DotR + ((c.r * DotKeep) >> 8)), (byte)(DotG + ((c.g * DotKeep) >> 8)),
            (byte)(DotB + ((c.b * DotKeep) >> 8)), (byte)(DotA + ((c.a * DotKeep) >> 8)));
        area.Add(x, x, y);
    }

    // half of a root hair pixel over what is there, premultiplied
    static void HalfHair(Color32[] pixels, int x, int y, ref Area area)
    {
        if ((uint)x >= Width || (uint)y >= Height) return;
        int k = (Height - 1 - y) * Width + x;
        Color32 c = pixels[k];
        pixels[k] = new Color32((byte)(HalfR + ((c.r * HalfKeep) >> 8)), (byte)(HalfG + ((c.g * HalfKeep) >> 8)),
            (byte)(HalfB + ((c.b * HalfKeep) >> 8)), (byte)(HalfA + ((c.a * HalfKeep) >> 8)));
        area.Add(x, x, y);
    }

    // premultiplied back to plain colour, as the browser reads its canvas out: each channel over 255, times 1 over
    // (alpha over 255), at most 1, times 255, every step rounded to a float, then rounded half to even
    static void Unpremultiply(Color32[] pixels, Area area)
    {
        for (int y = area.minY; y <= area.maxY; y++)
        {
            int row = (Height - 1 - y) * Width;
            for (int x = area.minX; x <= area.maxX; x++)
            {
                Color32 c = pixels[row + x];
                if (c.a == 0 || c.a == 255) continue;
                float inverse = (float)(1f / (float)(c.a * OneOver255));
                pixels[row + x] = new Color32(Straight(c.r, inverse), Straight(c.g, inverse), Straight(c.b, inverse), c.a);
            }
        }
    }

    static byte Straight(byte channel, float inverse)
    {
        float v = (float)((float)(channel * OneOver255) * inverse);
        if (v > 1f) v = 1f;
        return (byte)Math.Round((float)(v * 255f), MidpointRounding.ToEven);
    }

    // javascript's Math.round: a half goes up, toward plus infinity
    static double RoundHalfUp(double v)
    {
        double f = Math.Floor(v);
        return v - f >= 0.5 ? f + 1 : f;
    }
}
