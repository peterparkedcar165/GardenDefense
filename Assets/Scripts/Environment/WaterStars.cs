using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// the stars in the water of a night level (Tommy, 2026-12-27: "no moon during night time, but perhaps stars", "stars should fade
// in and out smoothly rather than snapping sprites"; made and moved along by WaterReflections). each is one pixel of the map,
// always in the same place, and swells from nothing to its full brightness and back in its own time; about one in eight is
// brighter and has a small plus round it. one keeps clear of the plants, insects and obstacles and of their reflections: when
// one comes near, it fades out, rather than being cut by the edge of the sprite. they lie over the water's glints
public class WaterStars
{
    // how bright a star is from 0 to 1: a white one from White on, the one with a plus from Plus on
    private const float White = 0.6f, Plus = 0.86f;
    private const float Pixel = 1f / WaterReflections.PixelsPerUnit;

    // a plant or an insect the stars keep clear of, as it is drawn right now
    public struct Cover
    {
        public PixelMask.Spread spread;
        public Vector2 at, size;   // where it is, and how big, below 0 when it is mirrored
        public float cos, sin;     // how it is turned
        public float line;         // where its reflection turns over
        public int ground;         // how high the ground it stands on is: only water that high shows it (WaterReflections.GroundAt)
        public Rect box, below;    // the box round it and round its reflection

        // reach: how far from it a star still counts as covered, in the world
        public static bool Of(SpriteRenderer drawn, float line, int ground, float reach, out Cover cover)
        {
            cover = default;
            Transform at = drawn.transform;
            Vector2 scale = at.lossyScale;
            PixelMask.Spread spread = PixelMask.SpreadOf(drawn.sprite, Mathf.Abs(scale.y));
            if (spread == null || Mathf.Abs(scale.x) < 0.001f || Mathf.Abs(scale.y) < 0.001f) return false;
            float turned = at.eulerAngles.z * Mathf.Deg2Rad;
            cover.spread = spread;
            cover.at = at.position;
            cover.size = scale * new Vector2(drawn.flipX ? -1f : 1f, drawn.flipY ? -1f : 1f);
            cover.cos = Mathf.Cos(turned);
            cover.sin = Mathf.Sin(turned);
            cover.line = line;
            cover.ground = ground;
            Vector2 middle = spread.frame.center * cover.size, half = spread.frame.size * scale * 0.5f;
            float x = Mathf.Abs(cover.cos * half.x) + Mathf.Abs(cover.sin * half.y) + reach, y = Mathf.Abs(cover.sin * half.x) + Mathf.Abs(cover.cos * half.y) + reach;
            Vector2 centre = cover.at + new Vector2(cover.cos * middle.x - cover.sin * middle.y, cover.sin * middle.x + cover.cos * middle.y);
            cover.box = new Rect(centre.x - x, centre.y - y, 2f * x, 2f * y);
            cover.below = new Rect(centre.x - x, 2f * line - centre.y - y, 2f * x, 2f * y);
            return true;
        }

        // drawn at a point of the world, or within reach of it
        private bool Near(Vector2 p, float reach)
        {
            for (int i = 0; i < Round.Length; i++)
            {
                Vector2 d = p + Round[i] * reach - at;
                if (spread.Drawn(new Vector2((cos * d.x + sin * d.y) / size.x, (cos * d.y - sin * d.x) / size.y))) return true;
            }
            return false;
        }

        public bool Has(Vector2 p, float reach) =>
            box.Contains(p) && Near(p, reach)
            || below.Contains(p) && Near(new Vector2(p.x, 2f * line - p.y), reach) && WaterReflections.GroundAt(p) == ground;
    }

    // a point and eight round it, for "within so many pixels"
    private static readonly Vector2[] Round =
    {
        Vector2.zero, Vector2.right, Vector2.left, Vector2.up, Vector2.down,
        new Vector2(0.75f, 0.75f), new Vector2(-0.75f, 0.75f), new Vector2(0.75f, -0.75f), new Vector2(-0.75f, -0.75f)
    };

    private class Star
    {
        public Vector2 at;
        public float bright, turn, start;   // how bright, how fast it twinkles (of the way from the longest to the shortest), where in it it begins
        public bool blocked;                // an obstacle or its reflection is there
        public float open = 1f;             // how far it is faded in where nothing covers it
        public float phase;
        public SpriteRenderer dot, plus;
    }

    private readonly WaterReflectionStyle style;
    private readonly List<Star> stars = new List<Star>();
    private readonly Dictionary<Texture2D, bool[]> openWater = new Dictionary<Texture2D, bool[]>();
    private Color32[] flat;

    // dot and arms: a white pixel, and the four round one
    public WaterStars(Transform parent, WaterReflectionStyle style, Tilemap water, List<Vector3Int> cells, Sprite dot, Sprite arms,
        Material material, int layer, int order)
    {
        this.style = style;
        foreach (Vector3Int cell in cells) Scatter(cell);
        foreach (Star star in stars)
        {
            star.dot = Draw("Star", star.at, dot);
            if (star.bright > Plus) star.plus = Draw("Star Plus", star.at, arms);
        }

        SpriteRenderer Draw(string name, Vector2 at, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            SpriteRenderer drawn = go.AddComponent<SpriteRenderer>();
            drawn.sprite = sprite;
            drawn.sharedMaterial = material;
            drawn.sortingLayerID = layer;
            drawn.sortingOrder = order;
            drawn.enabled = false;
            return drawn;
        }

        // a tile's stars, the same ones every time: the dice are thrown from its place on the map
        void Scatter(Vector3Int cell)
        {
            Sprite piece = water.GetSprite(cell);
            if (piece == null) return;
            bool[] open = OpenWater(piece, out int size);
            Vector3 corner = water.GetCellCenterWorld(cell) - new Vector3(0.5f, 0.5f, 0f);
            long dice = (cell.x * 73856093L ^ cell.y * 19349663L) & 0x7fffffff;
            dice = dice % 2147483646 + 1;
            float Roll() => (dice = dice * 48271 % 2147483647) / 2147483647f;
            for (int i = 0; i < 3; i++) Roll();
            for (int i = 0; i < style.stars; i++)
            {
                bool middle = i < style.starsInMiddle;
                // the first is likely a bright one, about one in eight has a plus
                float bright = i == 0 ? White + Roll() * (1f - White) : Roll() * 0.95f;
                float turn = Roll(), start = Roll() * 2f * Mathf.PI;
                // one of the middle's looks for a spot with water; another is only there if it falls on some
                for (int tries = middle ? 24 : 1; tries > 0; tries--)
                {
                    float span = middle ? size * 0.5625f : size;
                    int x = Mathf.FloorToInt((size - span) * 0.5f + Roll() * span), y = Mathf.FloorToInt((size - span) * 0.5f + Roll() * span);
                    bool Open(int px, int py) => px >= 0 && py >= 0 && px < size && py < size && open[py * size + px];
                    if (!Open(x, y) || bright > Plus && !(Open(x - 1, y) && Open(x + 1, y) && Open(x, y - 1) && Open(x, y + 1))) continue;
                    stars.Add(new Star { at = corner + new Vector3(x + 0.5f, y + 0.5f, 0f) / size, bright = bright, turn = turn, start = start });
                    break;
                }
            }
        }
    }

    // the pixels of a piece of water that are flat in more than half of its frames: only there a star can be, or it would stand on the
    // bank, or in the shore's light edge half of the time. the piece's sheet holds its frames side by side
    private bool[] OpenWater(Sprite piece, out int size)
    {
        size = Mathf.Max(1, Mathf.RoundToInt(piece.rect.width));
        Texture2D sheet = piece.texture;
        if (openWater.TryGetValue(sheet, out bool[] known) && known.Length == size * size) return known;
        bool[] open = new bool[size * size];
        bool any = false;
        int across = sheet.width / size, up = sheet.height / size;
        Color32[] pixels = across > 0 && up > 0 ? PixelMask.FromCard(sheet, sheet.width, sheet.height) : null;
        if (pixels != null)
        {
            flat ??= FlatColours();
            for (int i = 0; i < open.Length; i++)
            {
                int times = 0;
                for (int f = 0; f < across * up; f++)
                    if (IsFlat(pixels[(f / across * size + i / size) * sheet.width + f % across * size + i % size])) times++;
                any |= open[i] = times * 2 > across * up;
            }
        }
        if (!any)
        {
            Debug.LogWarning($"[WaterStars] no flat water found on {sheet.name}: the stars lie anywhere in the middle of its tiles");
            for (int i = 0; i < open.Length; i++)
                open[i] = Mathf.Abs(i % size - size / 2) < size / 4 && Mathf.Abs(i / size - size / 2) < size / 4;
        }
        openWater[sheet] = open;
        return open;
    }

    // the flat colours, copied off the graphics card just as the water's sheet is, so both come out the same whatever it makes of them
    private Color32[] FlatColours()
    {
        Texture2D tex = new Texture2D(4, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        WaterReflectionStyle.FlatWater water = style.water;
        tex.SetPixels32(new Color32[] { water.main, water.second, water.third, water.main });
        tex.Apply(false, true);
        Color32[] colours = PixelMask.FromCard(tex, 4, 1);
        Object.Destroy(tex);
        return colours ?? new Color32[0];
    }

    private bool IsFlat(Color32 c)
    {
        if (c.a < 230) return false;
        foreach (Color32 f in flat)
            if (Mathf.Abs(c.r - f.r) <= 3 && Mathf.Abs(c.g - f.g) <= 3 && Mathf.Abs(c.b - f.b) <= 3) return true;
        return false;
    }

    // which stars an obstacle or its reflection covers, asked again when one is broken
    public void Block(System.Func<Vector2, bool> drawnAt)
    {
        foreach (Star star in stars)
        {
            star.blocked = false;
            for (int i = 0; i < Round.Length && !star.blocked; i++) star.blocked = drawnAt(star.at + Round[i] * (style.starDistance * Pixel));
        }
    }

    // a frame further, in real seconds. night: 0 with the sun out, 1 in the dark. covers: the plants and insects near the water
    public void Tick(float dt, float night, List<Cover> covers)
    {
        float reach = style.starDistance * Pixel;
        float slow = 2f * Mathf.PI / style.longestTwinkle, fast = 2f * Mathf.PI / style.shortestTwinkle;
        foreach (Star star in stars)
        {
            star.phase += Mathf.Lerp(slow, fast, star.turn) * dt;
            bool covered = star.blocked;
            for (int i = 0; i < covers.Count && !covered; i++) covered = covers[i].Has(star.at, reach);
            star.open = Mathf.MoveTowards(star.open, covered ? 0f : 1f, dt / style.starHideSeconds);

            float now = (0.5f + 0.5f * Mathf.Sin(star.phase + star.start)) * star.open * night;
            bool bright = star.bright > Plus;
            float dot = (bright ? 0.9f : 0.5f + 0.3f * star.bright) * now;
            if (bright)
            {
                // its plus comes once it is a third as bright as it gets, both arms over the star itself as well
                float arms = now > 0.3f ? dot * 0.5f * (now - 0.3f) / 0.7f : 0f;
                Show(star.plus, style.brightStarColour, arms);
                dot = 1f - (1f - dot) * (1f - arms) * (1f - arms);
            }
            Show(star.dot, star.bright > White ? style.brightStarColour : style.starColour, dot);
        }
    }

    private static void Show(SpriteRenderer drawn, Color colour, float alpha)
    {
        bool seen = alpha > 0.003f;
        if (drawn.enabled != seen) drawn.enabled = seen;
        if (!seen) return;
        colour.a = alpha;
        drawn.color = colour;
    }
}
