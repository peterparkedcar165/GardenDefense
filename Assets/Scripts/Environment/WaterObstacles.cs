using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

// the obstacles in the water (Tommy, 2026-12-27: "can it reflect obstacles like boulders and trees?"; made by WaterReflections). what
// stands on the three obstacle maps by the water is mirrored in it: boulders, bushes, rock piles, pines and palms. a whole tree or
// forest turns over at the foot of its front trunk row, not each of its tiles on its own, and one that stands back from the
// water shows only the part that still reaches it. water higher or lower than the ground it stands on doesn't show it. made once
// as the level starts, and again when a rock is broken; only a swaying bush or palm is kept up with
public class WaterObstacles
{
    private static readonly string[] Maps = { "Collider", "LowCollider", PineForestTile.TreesMap };
    private static readonly Vector3Int[] Ways = { Vector3Int.up, Vector3Int.down, Vector3Int.left, Vector3Int.right };
    private static readonly int LineId = Shader.PropertyToID("_LineY"), FadeId = Shader.PropertyToID("_FadePixels"), CutId = Shader.PropertyToID("_AlphaCut"),
        GroundId = Shader.PropertyToID("_Ground");
    private const float Pixel = 1f / WaterReflections.PixelsPerUnit;
    // tiles under the foot of an obstacle in which there has to be water
    private const float Reach = 3f;

    // a tile of an obstacle map
    private class Piece
    {
        public Vector3Int cell;
        public Vector2 middle, at, flip;   // the cell's middle, where the sprite's pivot is, and 1 or below 0 for a mirrored tile
        public PixelMask.Shape shape;
        public int thing;                  // which of the map's things it belongs to, a boulder or a forest
        public Piece under;                // the tile that stands on the ground under it, itself on the lowest row
        public int ground;                 // how high the ground under it is (WaterReflections.GroundAt)
        public Rect box;                   // round its solid pixels
        public float line;                 // where its thing's reflection turns over
        public bool reflects;

        public bool Solid(Vector2 p)
        {
            Vector2 d = (p - at) * flip * shape.pixelsPerUnit + shape.pivot;
            return shape.Solid(Mathf.FloorToInt(d.x), Mathf.FloorToInt(d.y));
        }

        public Rect Below => Rect.MinMaxRect(box.xMin, 2f * line - box.yMax, box.xMax, Mathf.Min(line, 2f * line - box.yMin));
    }

    // what turns over at one line, stands at one height and fades over one length
    private class Group
    {
        public float line;
        public int ground;
        public bool tall;
        public Transform root;
        public Material material;
    }

    // a bush or a palm in the wind
    private struct Swaying
    {
        public Tilemap map;
        public Vector3Int cell;
        public Sprite[] frames;
        public SpriteRenderer mirror;
    }

    private readonly Transform parent;
    private readonly WaterReflectionStyle style;
    private readonly System.Func<Rect, int, bool> onWater;
    private readonly int layer, order;
    private readonly HashSet<Sprite> never = new HashSet<Sprite>();
    private readonly List<Piece> byWater = new List<Piece>();
    private readonly List<Group> groups = new List<Group>();
    private readonly List<Swaying> swaying = new List<Swaying>();

    // onWater: whether a box of the world lies over water at a height, or at any for a negative one
    public WaterObstacles(Transform parent, WaterReflectionStyle style, System.Func<Rect, int, bool> onWater, int layer, int order)
    {
        this.parent = parent;
        this.style = style;
        this.onWater = onWater;
        this.layer = layer;
        this.order = order;
        if (style.neverMirrored != null)
            foreach (Sprite sprite in style.neverMirrored)
                if (sprite != null) never.Add(sprite);
    }

    public void Clear()
    {
        foreach (Group group in groups)
        {
            if (group.root != null) Object.Destroy(group.root.gameObject);
            Object.Destroy(group.material);
        }
        groups.Clear();
        byWater.Clear();
        swaying.Clear();
    }

    public void Build()
    {
        Clear();
        foreach (string name in Maps)
        {
            Tilemap map = GridTilemaps.LevelMap(name);
            if (map != null && map.gameObject.activeInHierarchy && map.TryGetComponent(out TilemapRenderer drawn) && drawn.enabled) Build(map);
        }
    }

    private void Build(Tilemap map)
    {
        Dictionary<Vector3Int, Piece> pieces = new Dictionary<Vector3Int, Piece>();
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
        {
            Sprite sprite = map.GetSprite(cell);
            if (sprite == null || never.Contains(sprite)) continue;
            // nearly opaque pixels only, so the shadow drawn into an obstacle's sprite isn't its foot
            PixelMask.Shape shape = PixelMask.Of(sprite);
            if (shape != null) pieces[cell] = NewPiece(map, cell, shape);
        }

        // tiles whose solid pixels meet at the edge between them are one thing
        int things = 0;
        Stack<Piece> open = new Stack<Piece>();
        foreach (Piece first in pieces.Values)
        {
            if (first.thing > 0) continue;
            first.thing = ++things;
            open.Push(first);
            while (open.Count > 0)
            {
                Piece piece = open.Pop();
                foreach (Vector3Int way in Ways)
                {
                    if (!pieces.TryGetValue(piece.cell + way, out Piece next) || next.thing > 0 || !Meet(piece, next, (Vector2Int)way)) continue;
                    next.thing = piece.thing;
                    open.Push(next);
                }
            }
        }

        // where each stands: the lowest tile of its thing under it, with nothing but tiles in between (the crown of a palm hangs over
        // empty ones). such a row of tiles stands on one line, the lowest foot in it, so a trunk's holds for its branches too
        HashSet<int> tall = new HashSet<int>();
        Dictionary<(int, int), float> feet = new Dictionary<(int, int), float>();
        foreach (Piece piece in pieces.Values)
        {
            piece.under = piece;
            for (Vector3Int cell = piece.cell + Vector3Int.down; map.HasTile(cell); cell += Vector3Int.down)
                if (pieces.TryGetValue(cell, out Piece lower) && lower.thing == piece.thing) piece.under = lower;
            if (piece.under != piece) { tall.Add(piece.thing); continue; }
            (int, int) row = (piece.thing, piece.cell.y);
            feet[row] = feet.TryGetValue(row, out float foot) ? Mathf.Min(foot, piece.box.yMin) : piece.box.yMin;
        }

        foreach (Piece piece in pieces.Values)
        {
            bool isTall = tall.Contains(piece.thing);
            piece.line = isTall ? feet[(piece.thing, piece.under.cell.y)] : piece.box.yMin;
            piece.ground = WaterReflections.GroundAt(piece.under.middle);
            piece.reflects = onWater(Rect.MinMaxRect(piece.box.xMin, piece.line - Reach, piece.box.xMax, piece.line), piece.ground)
                && onWater(piece.Below, piece.ground);
            if (piece.reflects) Reflect(map, piece, isTall);
            if (piece.reflects || onWater(piece.box, -1)) byWater.Add(piece);
        }
    }

    private static Piece NewPiece(Tilemap map, Vector3Int cell, PixelMask.Shape shape)
    {
        Matrix4x4 own = map.GetTransformMatrix(cell);
        Piece piece = new Piece
        {
            cell = cell, shape = shape,
            middle = map.GetCellCenterWorld(cell),
            at = map.LocalToWorld(map.CellToLocalInterpolated(cell + map.tileAnchor)) + new Vector3(own.m03, own.m13, 0f),
            flip = new Vector2(own.m00 < 0f ? -1f : 1f, own.m11 < 0f ? -1f : 1f)
        };
        int left = shape.width, right = 0, low = shape.height, high = 0;
        for (int y = 0; y < shape.height; y++)
            for (int x = 0; x < shape.width; x++)
            {
                if (!shape.Solid(x, y)) continue;
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x + 1);
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y + 1);
            }
        Vector2 a = piece.at + (new Vector2(left, low) - shape.pivot) / shape.pixelsPerUnit * piece.flip;
        Vector2 b = piece.at + (new Vector2(right, high) - shape.pivot) / shape.pixelsPerUnit * piece.flip;
        piece.box = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        return piece;
    }

    // solid on both sides of the edge between two tiles, somewhere along it
    private static bool Meet(Piece piece, Piece next, Vector2 way)
    {
        Vector2 edge = piece.middle + way * 0.5f, along = new Vector2(way.y, way.x);
        for (float t = -0.5f + Pixel * 0.5f; t < 0.5f; t += Pixel)
            if (piece.Solid(edge + along * t - way * (Pixel * 0.5f)) && next.Solid(edge + along * t + way * (Pixel * 0.5f))) return true;
        return false;
    }

    private void Reflect(Tilemap map, Piece piece, bool tall)
    {
        Group group = groups.Find(g => g.tall == tall && g.ground == piece.ground && Mathf.Abs(g.line - piece.line) < Pixel * 0.25f);
        if (group == null)
        {
            // sorted by the line it hangs from, among the plants' and insects'
            group = new Group { line = piece.line, ground = piece.ground, tall = tall, root = new GameObject("Obstacles").transform, material = new Material(style.reflectionShader) { name = "Water Obstacles" } };
            group.root.SetParent(parent, false);
            group.root.position = new Vector3(0f, piece.line, 0f);
            SortingGroup sorting = group.root.gameObject.AddComponent<SortingGroup>();
            sorting.sortingLayerID = layer;
            sorting.sortingOrder = order;
            group.material.SetFloat(LineId, piece.line);
            group.material.SetFloat(GroundId, piece.ground + 1);
            groups.Add(group);
        }

        GameObject go = new GameObject("Obstacle");
        go.transform.SetParent(group.root, false);
        go.transform.position = new Vector3(piece.at.x, 2f * piece.line - piece.at.y, 0f);
        go.transform.localScale = new Vector3(piece.flip.x, -piece.flip.y, 1f);
        SpriteRenderer mirror = go.AddComponent<SpriteRenderer>();
        mirror.sprite = map.GetSprite(piece.cell);
        mirror.color = map.color * map.GetColor(piece.cell);
        mirror.sharedMaterial = group.material;
        mirror.sortingLayerID = layer;
        if (map.GetTile(piece.cell) is AnimatedTile tile && tile.m_AnimatedSprites != null && tile.m_AnimatedSprites.Length > 1)
            swaying.Add(new Swaying { map = map, cell = piece.cell, frames = tile.m_AnimatedSprites, mirror = mirror });
    }

    // the style's numbers, live, and each swaying one on the frame its tile shows
    public void Tick()
    {
        foreach (Group group in groups)
        {
            group.material.SetFloat(FadeId, group.tall ? style.tallFadePixels : style.fadePixels);
            // just under it: a pixel that has it stays
            group.material.SetFloat(CutId, (style.obstacleAlpha - 0.5f) / 255f);
        }
        foreach (Swaying one in swaying)
        {
            int frame = one.map != null ? one.map.GetAnimationFrame(one.cell) : -1;
            if (frame >= 0 && frame < one.frames.Length && one.mirror.sprite != one.frames[frame]) one.mirror.sprite = one.frames[frame];
        }
    }

    // whether an obstacle or its reflection is drawn at a point of the world by the water (the stars keep clear of them)
    public bool Covers(Vector2 p)
    {
        foreach (Piece piece in byWater)
            if (piece.Solid(p) || piece.reflects && p.y < piece.line && piece.Solid(new Vector2(p.x, 2f * piece.line - p.y))
                && WaterReflections.GroundAt(p) == piece.ground) return true;
        return false;
    }
}
