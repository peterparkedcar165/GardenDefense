using System.Collections.Generic;
using UnityEngine;

// a sprite's exact pixel silhouette (Tommy, 2026-11-28: sight blocked by the very pixels of a tree or boulder,
// not a box or a rough outline). a pixel counts when it's nearly opaque, so the see through ground shadows under trees
// and boulders (alpha under 0.75, two overlapping ones too) never block. holes inside are filled. the tile textures
// aren't readable, so their pixels are copied off the graphics card once (Blit and ReadPixels) and kept per texture
public static class PixelMask
{
    private const byte SolidAlpha = 224;

    public class Shape
    {
        public int width, height;
        public bool[] solid;           // row by row from the bottom left, holes filled
        public Vector2 pivot;          // the sprite's pivot, in its pixels
        public float pixelsPerUnit;
        public List<Vector2[]> exact;  // outer outlines along pixel edges, in sprite units around the pivot
        public List<Vector2[]> smooth; // the same, the one pixel stairs straightened (colliders)

        public bool Solid(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && solid[y * width + x];
        // a pixel's middle in sprite units around the pivot
        public Vector2 Centre(int x, int y) => new Vector2((x + 0.5f - pivot.x) / pixelsPerUnit, (y + 0.5f - pivot.y) / pixelsPerUnit);
    }

    private static readonly Dictionary<Sprite, Shape> Shapes = new Dictionary<Sprite, Shape>();
    private static readonly Dictionary<Sprite, Edge> Edges = new Dictionary<Sprite, Edge>();
    private static readonly Dictionary<Texture2D, Color32[]> TexturePixels = new Dictionary<Texture2D, Color32[]>();
    private static readonly Dictionary<Sprite, Rect> Boxes = new Dictionary<Sprite, Rect>();
    private static readonly Dictionary<(Sprite, int, int, int, bool), Sprite> Rims = new Dictionary<(Sprite, int, int, int, bool), Sprite>();
    private static readonly Dictionary<Sprite, Spread> Spreads = new Dictionary<Sprite, Spread>();
    private static readonly Dictionary<Sprite, Picture> Pictures = new Dictionary<Sprite, Picture>();
    // the last sprite SpriteAlpha read: the afterimage and the highlight of an insect that is hit ask for the same one
    private static Sprite lastRead;
    private static byte[] lastAlpha;

    // the copied textures are only needed while a level builds its obstacles
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Shapes.Clear();
        Edges.Clear();
        TexturePixels.Clear();
        Boxes.Clear();
        Rims.Clear();
        Spreads.Clear();
        Pictures.Clear();
        lastRead = null;
        lastAlpha = null;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= DropPixels;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += DropPixels;
    }

    private static void DropPixels(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        TexturePixels.Clear();
        lastRead = null;
        lastAlpha = null;
    }

    // null for no sprite, a tightly packed or rotated one, or one with nothing solid in it
    public static Shape Of(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;
        if (Shapes.TryGetValue(sprite, out Shape cached)) return cached;
        Shape shape = Build(sprite);
        Shapes[sprite] = shape;
        return shape;
    }

    private static Shape Build(Sprite sprite)
    {
        if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None)) return null;
        Color32[] pixels = Pixels(sprite.texture);
        if (pixels == null) return null;
        Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
        int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
        int texW = sprite.texture.width;
        if (w <= 0 || h <= 0) return null;

        bool[] solid = new bool[w * h];
        bool any = false;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y0 + y) * texW + x0 + x;
                if (i < 0 || i >= pixels.Length || pixels[i].a < SolidAlpha) continue;
                solid[y * w + x] = true;
                any = true;
            }
        if (!any) return null;
        FillHoles(solid, w, h);

        Shape shape = new Shape
        {
            width = w, height = h, solid = solid,
            pivot = sprite.pivot, pixelsPerUnit = sprite.pixelsPerUnit,
        };
        shape.exact = new List<Vector2[]>();
        shape.smooth = new List<Vector2[]>();
        foreach (List<Vector2Int> loop in Outlines(solid, w, h))
        {
            Vector2[] exact = new Vector2[loop.Count];
            for (int i = 0; i < loop.Count; i++)
                exact[i] = new Vector2((loop[i].x - shape.pivot.x) / shape.pixelsPerUnit, (loop[i].y - shape.pivot.y) / shape.pixelsPerUnit);
            shape.exact.Add(exact);
            // specks of a few pixels block sight (exact) but are too small for a collider
            if (Mathf.Abs(Area(loop)) < 6f) continue;
            Vector2[] smooth = Simplify(exact, 0.75f / shape.pixelsPerUnit);
            // a thin spike straightened from both sides can cross itself; such an outline stays exact
            if (smooth.Length < 3 || Crosses(smooth)) smooth = exact;
            shape.smooth.Add(smooth);
        }
        return shape;
    }

    // a cliff top piece's drawn edge (Tommy, 2026-11-28: cliff edges rugged as drawn): which of its pixels lie outside
    // the outline, on the low side. the piece is see through in the middle, so whatever the middle reaches without
    // crossing a drawn pixel (fully opaque; the cliffs' shadows don't count) is the raised top; the drawn outline and rim
    // tufts are raised too; the see through rest, shadows included, is outside
    public class Edge
    {
        public int width, height;
        public bool[] outside;
        public bool Outside(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && outside[y * width + x];
    }

    // null for no piece (a cell raised all round) or one that can't be read
    public static Edge CliffEdge(Sprite sprite)
    {
        if (sprite == null || sprite.texture == null) return null;
        if (Edges.TryGetValue(sprite, out Edge cached)) return cached;
        Edge edge = BuildEdge(sprite);
        Edges[sprite] = edge;
        return edge;
    }

    private static Edge BuildEdge(Sprite sprite)
    {
        if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None)) return null;
        Color32[] pixels = Pixels(sprite.texture);
        if (pixels == null) return null;
        Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
        int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
        int texW = sprite.texture.width;
        if (w <= 0 || h <= 0) return null;
        bool[] drawn = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y0 + y) * texW + x0 + x;
                // only fully drawn pixels: the outline and tufts are opaque, the cliffs' shadows see through (alpha 178 and
                // 89, Tommy's ledge shadows, 2026-12-19: "make sure that the shadows of cliffs don't count for the cliff
                // hitboxes"), so the raised ground ends at the drawn outline and a shadow is low ground
                drawn[y * w + x] = i >= 0 && i < pixels.Length && pixels[i].a == 255;
            }
        // the middle, or the see through pixel nearest it
        int start = -1;
        float best = float.MaxValue;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (drawn[y * w + x]) continue;
                float dx = x + 0.5f - w * 0.5f, dy = y + 0.5f - h * 0.5f;
                float d = dx * dx + dy * dy;
                if (d < best) { best = d; start = y * w + x; }
            }
        bool[] top = new bool[w * h];
        if (start >= 0)
        {
            Stack<int> open = new Stack<int>();
            top[start] = true;
            open.Push(start);
            while (open.Count > 0)
            {
                int i = open.Pop();
                int x = i % w, y = i / w;
                void Reach(int nx, int ny)
                {
                    int j = ny * w + nx;
                    if (drawn[j] || top[j]) return;
                    top[j] = true;
                    open.Push(j);
                }
                if (x > 0) Reach(x - 1, y);
                if (x < w - 1) Reach(x + 1, y);
                if (y > 0) Reach(x, y - 1);
                if (y < h - 1) Reach(x, y + 1);
            }
        }
        bool[] outside = new bool[w * h];
        for (int i = 0; i < outside.Length; i++) outside[i] = !drawn[i] && !top[i];
        return new Edge { width = w, height = h, outside = outside };
    }

    // the box round a sprite's drawn pixels (at least half opaque), in sprite units around its pivot, so it leaves out
    // the empty border of a frame (Tommy, 2026-12-22: a trapped insect's bubble is 15% bigger than the insect). only
    // the sprite's own part of its texture is copied and only the box is kept, once per sprite. the sprite's own bounds
    // when its pixels can't be read (tightly packed or rotated) or it has nothing drawn
    public static Rect DrawnBox(Sprite sprite)
    {
        if (sprite == null) return new Rect();
        if (Boxes.TryGetValue(sprite, out Rect cached)) return cached;
        Rect box = new Rect(sprite.bounds.min, sprite.bounds.size);
        byte[] alpha = SpriteAlpha(sprite, out RectInt region);
        if (alpha != null)
        {
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
            for (int y = 0; y < region.height; y++)
                for (int x = 0; x < region.width; x++)
                {
                    if (alpha[y * region.width + x] < 128) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            if (maxX >= 0)
            {
                // a packed sprite's part of the atlas may start inside its own rect
                Vector2 offset = sprite.packed ? sprite.textureRectOffset : Vector2.zero;
                float ppu = sprite.pixelsPerUnit;
                box = Rect.MinMaxRect(
                    (minX + offset.x - sprite.pivot.x) / ppu, (minY + offset.y - sprite.pivot.y) / ppu,
                    (maxX + 1 + offset.x - sprite.pivot.x) / ppu, (maxY + 1 + offset.y - sprite.pivot.y) / ppu);
            }
        }
        Boxes[sprite] = box;
        return box;
    }

    // where a sprite draws something (at least half opaque), or any other frame of its sheet does, about a pixel of the map fine:
    // all that a body covers from the first frame of its animation to the last. the stars in the water keep clear of it, so an idle
    // doesn't make them blink (WaterStars; Tommy, 2026-12-27)
    public class Spread
    {
        public Rect frame;     // the sprite's whole rect, in sprite units around its pivot
        public int across, up;
        public bool[] drawn;   // row by row from the bottom left

        public bool Drawn(Vector2 p)
        {
            int x = Mathf.FloorToInt((p.x - frame.xMin) / frame.width * across), y = Mathf.FloorToInt((p.y - frame.yMin) / frame.height * up);
            return x >= 0 && y >= 0 && x < across && y < up && drawn[y * across + x];
        }
    }

    // scale: how big the sprite is drawn. null when its pixels can't be read (tightly packed or rotated). a sheet whose frames don't
    // lie on a grid of the sprite's own size counts as that one frame. made once per sprite, read once per sheet
    public static Spread SpreadOf(Sprite sprite, float scale)
    {
        if (sprite == null || sprite.texture == null) return null;
        if (Spreads.TryGetValue(sprite, out Spread cached)) return cached;
        foreach (KeyValuePair<Sprite, Spread> known in Spreads)
            if (known.Value != null && known.Key != null && known.Key.texture == sprite.texture && known.Key.rect.size == sprite.rect.size && known.Key.pivot == sprite.pivot)
                return Spreads[sprite] = known.Value;
        return Spreads[sprite] = BuildSpread(sprite, scale);
    }

    private static Spread BuildSpread(Sprite sprite, float scale)
    {
        Texture2D sheet = sprite.texture;
        Rect r = sprite.rect;
        int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
        if (w <= 0 || h <= 0) return null;
        Spread spread = new Spread { frame = new Rect(-sprite.pivot / sprite.pixelsPerUnit, r.size / sprite.pixelsPerUnit) };
        bool grid = !sprite.packed && sheet.width % w == 0 && sheet.height % h == 0 && Mathf.RoundToInt(r.x) % w == 0 && Mathf.RoundToInt(r.y) % h == 0;
        if (!grid)
        {
            byte[] alpha = SpriteAlpha(sprite, out RectInt region);
            if (alpha == null || sprite.packed) return null;
            spread.across = region.width;
            spread.up = region.height;
            spread.drawn = new bool[alpha.Length];
            for (int i = 0; i < alpha.Length; i++) spread.drawn[i] = alpha[i] >= 128;
            return spread;
        }
        // art finer than the map is copied smaller, a pixel of the map to a pixel
        float size = Mathf.Min(1f, scale * 64f / sprite.pixelsPerUnit);
        spread.across = Mathf.Max(1, Mathf.RoundToInt(w * size));
        spread.up = Mathf.Max(1, Mathf.RoundToInt(h * size));
        int columns = sheet.width / w, rows = sheet.height / h, wide = spread.across * columns;
        Color32[] pixels = FromCard(sheet, wide, spread.up * rows);
        if (pixels == null) return null;
        spread.drawn = new bool[spread.across * spread.up];
        for (int i = 0; i < pixels.Length; i++)
            if (pixels[i].a >= 128) spread.drawn[i / wide % spread.up * spread.across + i % wide % spread.across] = true;
        return spread;
    }

    // a white rim, so many pixels wide, round a sprite's drawn pixels (at least half opaque), as a sprite that lies right on it:
    // full strength on its inner side and weaker by the pixel further out (the Poison Shroom's highlight as he attacks and the
    // one of the insect he hits, LitHighlight). gap: the pixels left free between the two. grid: for art much finer than the rim
    // is wide (the painted insects), so many of its pixels across make one of the rim's, width and gap counted in those, and the
    // rim is smooth like that art. solid: full strength all the way out, like a plant's outline. made once per sprite. null when its
    // pixels can't be read (tightly packed or rotated)
    public static Sprite Rim(Sprite sprite, int width, int gap = 0, int grid = 1, bool solid = false)
    {
        if (sprite == null || width <= 0) return null;
        grid = Mathf.Max(1, grid);
        if (Rims.TryGetValue((sprite, width, gap, grid, solid), out Sprite cached)) return cached;
        byte[] alpha = SpriteAlpha(sprite, out RectInt region);
        Sprite rim = alpha != null ? BuildRim(sprite, region, alpha, width, gap, grid, solid) : null;
        Rims[(sprite, width, gap, grid, solid)] = rim;
        return rim;
    }

    private static Sprite BuildRim(Sprite sprite, RectInt region, byte[] alpha, int width, int gap, int grid, bool solid)
    {
        // how much of each of the rim's pixels the sprite draws. a quarter of it is enough, so a thin leg isn't lost on a coarse
        // grid
        int across = (region.width + grid - 1) / grid, up = (region.height + grid - 1) / grid;
        int[] drawn = new int[across * up];
        for (int y = 0; y < region.height; y++)
            for (int x = 0; x < region.width; x++)
                if (alpha[y * region.width + x] >= 128) drawn[y / grid * across + x / grid]++;
        bool Drawn(int x, int y) => x >= 0 && y >= 0 && x < across && y < up && drawn[y * across + x] * 4 >= grid * grid;

        // an empty pixel all round it, so a smooth one fades out instead of being cut
        int reach = gap + width, margin = reach + 1, w = across + margin * 2, h = up + margin * 2;
        // how many pixels off the nearest drawn one each pixel is, as far as reach: written round every drawn pixel at an edge
        int[] away = new int[w * h];
        for (int i = 0; i < away.Length; i++) away[i] = reach + 1;
        for (int y = 0; y < up; y++)
            for (int x = 0; x < across; x++)
            {
                if (!Drawn(x, y)) continue;
                away[(y + margin) * w + x + margin] = 0;
                if (Drawn(x - 1, y) && Drawn(x + 1, y) && Drawn(x, y - 1) && Drawn(x, y + 1)) continue;
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dx = -reach; dx <= reach; dx++)
                    {
                        int i = (y + margin + dy) * w + x + margin + dx;
                        away[i] = Mathf.Min(away[i], Mathf.CeilToInt(Mathf.Sqrt(dx * dx + dy * dy)));
                    }
            }
        Color32[] pixels = new Color32[w * h];
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = new Color32(255, 255, 255, (byte)(away[i] <= gap || away[i] > reach ? 0 : solid ? 255 : 255 * (reach + 1 - away[i]) / width));
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = sprite.name + " Rim", filterMode = grid > 1 ? FilterMode.Bilinear : FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        // a packed sprite's part of the atlas may start inside its own rect
        Vector2 offset = sprite.packed ? sprite.textureRectOffset : Vector2.zero;
        Vector2 pivot = new Vector2(((sprite.pivot.x - offset.x) / grid + margin) / w, ((sprite.pivot.y - offset.y) / grid + margin) / h);
        return Sprite.Create(tex, new Rect(0, 0, w, h), pivot, sprite.pixelsPerUnit / grid, 0, SpriteMeshType.FullRect);
    }

    // the alpha of a sprite's own part of its texture, and which part that is. null when its pixels can't be read (tightly packed
    // or rotated)
    private static byte[] SpriteAlpha(Sprite sprite, out RectInt region)
    {
        region = default;
        if (sprite.texture == null) return null;
        if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None)) return null;
        Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
        region = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
        if (lastRead != sprite)
        {
            lastAlpha = RegionAlpha(sprite.texture, region);
            lastRead = sprite;
        }
        return lastAlpha;
    }

    // a sprite's alpha, kept, so asking for a point every frame reads the card once a sprite
    private struct Picture
    {
        public int width, height;
        public byte[] alpha;
    }

    // whether a point of the world is on what a renderer draws of its sprite, or at most so many of its pixels beside it. where the
    // sprite can't be read its whole box counts
    public static bool Covers(SpriteRenderer body, Vector2 point, int margin = 0)
    {
        if (body == null || !body.enabled || body.sprite == null) return false;
        Bounds box = body.bounds;
        if (point.x < box.min.x || point.x > box.max.x || point.y < box.min.y || point.y > box.max.y) return false;
        Sprite sprite = body.sprite;
        if (!Pictures.TryGetValue(sprite, out Picture picture))
        {
            Rect r = sprite.packed ? sprite.textureRect : sprite.rect;
            RectInt region = new RectInt(Mathf.RoundToInt(r.x), Mathf.RoundToInt(r.y), Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height));
            picture = new Picture { width = region.width, height = region.height, alpha = AlphaOf(sprite.texture, region) };
            Pictures[sprite] = picture;
        }
        if (picture.alpha == null) return true;
        Vector2 at = body.transform.InverseTransformPoint(point);
        if (body.flipX) at.x = -at.x;
        if (body.flipY) at.y = -at.y;
        int x = Mathf.FloorToInt(at.x * sprite.pixelsPerUnit + sprite.pivot.x), y = Mathf.FloorToInt(at.y * sprite.pixelsPerUnit + sprite.pivot.y);
        for (int dy = -margin; dy <= margin; dy++)
            for (int dx = -margin; dx <= margin; dx++)
            {
                int px = x + dx, py = y + dy;
                if (px >= 0 && py >= 0 && px < picture.width && py < picture.height && picture.alpha[py * picture.width + px] >= 128) return true;
            }
        return false;
    }

    // the same of any part of a sheet, not kept (OutlineMask). null when it can't be read
    public static byte[] AlphaOf(Texture2D sheet, RectInt part) => sheet != null ? RegionAlpha(sheet, part) : null;

    // the alpha of one part of a texture, row by row from the bottom left, read straight when it's readable, otherwise
    // only that part copied off the graphics card
    private static byte[] RegionAlpha(Texture2D tex, RectInt r)
    {
        if (r.width <= 0 || r.height <= 0) return null;
        try
        {
            byte[] alpha = new byte[r.width * r.height];
            if (tex.isReadable)
            {
                Color[] colors = tex.GetPixels(r.x, r.y, r.width, r.height);
                for (int i = 0; i < alpha.Length; i++) alpha[i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(colors[i].a) * 255f);
                return alpha;
            }
            RenderTexture rt = RenderTexture.GetTemporary(r.width, r.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(tex, rt, new Vector2((float)r.width / tex.width, (float)r.height / tex.height),
                new Vector2((float)r.x / tex.width, (float)r.y / tex.height));
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(r.width, r.height, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, r.width, r.height), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] pixels = copy.GetPixels32();
            Object.Destroy(copy);
            for (int i = 0; i < alpha.Length; i++) alpha[i] = pixels[i].a;
            return alpha;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[PixelMask] couldn't read the pixels of {tex.name}: {e.Message}");
            return null;
        }
    }

    // the texture's pixels, read straight when it's readable, otherwise copied off the graphics card
    private static Color32[] Pixels(Texture2D tex)
    {
        if (TexturePixels.TryGetValue(tex, out Color32[] cached) && cached != null) return cached;
        Color32[] result = null;
        try
        {
            result = tex.isReadable ? tex.GetPixels32() : FromCard(tex, tex.width, tex.height);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[PixelMask] couldn't read the pixels of {tex.name}: {e.Message}");
        }
        TexturePixels[tex] = result;
        return result;
    }

    // a whole texture copied off the graphics card, as so many pixels across and up, row by row from the bottom left. null when it
    // can't be read
    public static Color32[] FromCard(Texture2D tex, int width, int height)
    {
        try
        {
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Color32[] pixels = copy.GetPixels32();
            Object.Destroy(copy);
            return pixels;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning($"[PixelMask] couldn't read the pixels of {tex.name}: {e.Message}");
            return null;
        }
    }

    // empty pixels the outside can't reach become solid
    private static void FillHoles(bool[] solid, int w, int h)
    {
        bool[] outside = new bool[w * h];
        Stack<int> open = new Stack<int>();
        void Seed(int x, int y)
        {
            int i = y * w + x;
            if (solid[i] || outside[i]) return;
            outside[i] = true;
            open.Push(i);
        }
        for (int x = 0; x < w; x++) { Seed(x, 0); Seed(x, h - 1); }
        for (int y = 0; y < h; y++) { Seed(0, y); Seed(w - 1, y); }
        while (open.Count > 0)
        {
            int i = open.Pop();
            int x = i % w, y = i / w;
            if (x > 0) Seed(x - 1, y);
            if (x < w - 1) Seed(x + 1, y);
            if (y > 0) Seed(x, y - 1);
            if (y < h - 1) Seed(x, y + 1);
        }
        for (int i = 0; i < solid.Length; i++) if (!outside[i]) solid[i] = true;
    }

    // the outlines along pixel edges, solid on the left of each step (counter clockwise round a solid patch). where two
    // solid pixels touch only at a corner the walk turns left, so they make two outlines meeting at that point
    private static List<List<Vector2Int>> Outlines(bool[] solid, int w, int h)
    {
        bool S(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && solid[y * w + x];
        int Key(int x, int y) => y * (w + 1) + x;
        // each edge from a corner: its end and direction (0 right, 1 up, 2 left, 3 down)
        Dictionary<int, List<int>> from = new Dictionary<int, List<int>>();
        List<Vector2Int> starts = new List<Vector2Int>();
        List<int> dirs = new List<int>();
        void Add(int ax, int ay, int dir)
        {
            int k = Key(ax, ay);
            if (!from.TryGetValue(k, out List<int> list)) from[k] = list = new List<int>(2);
            list.Add(starts.Count);
            starts.Add(new Vector2Int(ax, ay));
            dirs.Add(dir);
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!solid[y * w + x]) continue;
                if (!S(x, y - 1)) Add(x, y, 0);
                if (!S(x + 1, y)) Add(x + 1, y, 1);
                if (!S(x, y + 1)) Add(x + 1, y + 1, 2);
                if (!S(x - 1, y)) Add(x, y + 1, 3);
            }
        Vector2Int[] step = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(-1, 0), new Vector2Int(0, -1) };
        bool[] used = new bool[starts.Count];
        List<List<Vector2Int>> loops = new List<List<Vector2Int>>();
        for (int first = 0; first < starts.Count; first++)
        {
            if (used[first]) continue;
            List<Vector2Int> loop = new List<Vector2Int>();
            int e = first;
            while (e >= 0 && !used[e])
            {
                used[e] = true;
                int dir = dirs[e];
                loop.Add(starts[e]);
                Vector2Int end = starts[e] + step[dir];
                int next = -1;
                if (from.TryGetValue(Key(end.x, end.y), out List<int> outs))
                {
                    int left = (dir + 1) & 3;
                    foreach (int o in outs)
                    {
                        if (used[o] && o != first) continue;
                        if (next < 0 || dirs[o] == left) next = o;
                    }
                }
                if (next == first) break;
                e = next;
            }
            loops.Add(MergeStraight(loop));
        }
        return loops;
    }

    private static float Area(List<Vector2Int> p)
    {
        float a = 0f;
        for (int i = 0; i < p.Count; i++)
        {
            Vector2Int q = p[(i + 1) % p.Count];
            a += p[i].x * q.y - q.x * p[i].y;
        }
        return a * 0.5f;
    }

    // corners only: drop points in the middle of a straight run
    private static List<Vector2Int> MergeStraight(List<Vector2Int> loop)
    {
        List<Vector2Int> result = new List<Vector2Int>(loop.Count);
        int n = loop.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2Int a = loop[(i + n - 1) % n], b = loop[i], c = loop[(i + 1) % n];
            Vector2Int d1 = b - a, d2 = c - b;
            if (d1.x * d2.y - d1.y * d2.x == 0 && d1.x * d2.x + d1.y * d2.y > 0) continue;
            result.Add(b);
        }
        return result;
    }

    // whether two sides of a closed outline that don't share a corner cross or touch
    private static bool Crosses(Vector2[] p)
    {
        int n = p.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % n];
            for (int j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1) continue;
                if (SegmentsMeet(a, b, p[j], p[(j + 1) % n])) return true;
            }
        }
        return false;
    }

    private static bool SegmentsMeet(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        float Cross(Vector2 o, Vector2 u, Vector2 v) => (u.x - o.x) * (v.y - o.y) - (u.y - o.y) * (v.x - o.x);
        float d1 = Cross(c, d, a), d2 = Cross(c, d, b), d3 = Cross(a, b, c), d4 = Cross(a, b, d);
        const float eps = 1e-9f;
        if (((d1 > eps && d2 < -eps) || (d1 < -eps && d2 > eps)) && ((d3 > eps && d4 < -eps) || (d3 < -eps && d4 > eps))) return true;
        bool On(Vector2 o, Vector2 u, Vector2 q, float cr) => Mathf.Abs(cr) <= eps && q.x >= Mathf.Min(o.x, u.x) - eps && q.x <= Mathf.Max(o.x, u.x) + eps && q.y >= Mathf.Min(o.y, u.y) - eps && q.y <= Mathf.Max(o.y, u.y) + eps;
        return On(c, d, a, d1) || On(c, d, b, d2) || On(a, b, c, d3) || On(a, b, d, d4);
    }

    // a closed outline with points closer than tolerance to the line between their neighbours dropped (Douglas
    // Peucker, split at the point farthest from the first)
    private static Vector2[] Simplify(Vector2[] loop, float tolerance)
    {
        int n = loop.Length;
        if (n <= 4) return loop;
        int far = 0;
        float best = -1f;
        for (int i = 1; i < n; i++)
        {
            float d = (loop[i] - loop[0]).sqrMagnitude;
            if (d > best) { best = d; far = i; }
        }
        List<Vector2> result = new List<Vector2>();
        bool[] keep = new bool[n + 1];
        keep[0] = keep[far] = keep[n] = true;
        Vector2 P(int i) => loop[i % n];
        void Run(int a, int b)
        {
            if (b - a < 2) return;
            Vector2 pa = P(a), pb = P(b), ab = pb - pa;
            float len = ab.magnitude;
            int worst = -1;
            float worstDist = tolerance;
            for (int i = a + 1; i < b; i++)
            {
                Vector2 ap = P(i) - pa;
                float d = len < 1e-6f ? ap.magnitude : Mathf.Abs(ab.x * ap.y - ab.y * ap.x) / len;
                if (d > worstDist) { worstDist = d; worst = i; }
            }
            if (worst < 0) return;
            keep[worst] = true;
            Run(a, worst);
            Run(worst, b);
        }
        Run(0, far);
        Run(far, n);
        for (int i = 0; i < n; i++) if (keep[i]) result.Add(loop[i]);
        return result.ToArray();
    }
}
