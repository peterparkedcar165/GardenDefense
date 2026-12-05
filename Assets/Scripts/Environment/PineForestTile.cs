using UnityEngine;
using UnityEngine.Tilemaps;

// the pine forest brush (Tommy, 2026-11-27: "fill it up with seamless groups of trees", the pine groups side by side left
// grass between them that looked free to build on). paint a forest's cells and it stands one of his pines (the 2 by 3
// pine_single) on every spot where a whole pine fits inside the forest, one cell apart both ways like his blocks, so the
// forest is one seamless mass. each cell shows every pine over it, the nearer ones (lower) over the ones behind, and the
// left one under the right one in a row: pieces[mask] holds those composites, made by scratchpad pines/forest_assets.py.
// mask bit (dy + 2) * 2 + (dx + 1) says a pine stands with its 2 by 3 box's bottom left cell at (x + dx, y + dy), dx -1
// or 0, dy -2 to 0. a forest is the brush's cells on its maps together: Trees, its own (Tommy, 2026-11-29: so a bush or
// a stone on Collider can share a cell with a tree top), and Collider and Non-Collider_Air where forests were painted
// before (ForestMaps). past the map's edge (no Ground tile) it counts as forest, so trees along the edge go on past it
// and the camera cuts them; nothing is painted outside the map
[CreateAssetMenu(fileName = "PineForestTile", menuName = "Garden Defense/Pine Forest Tile")]
public class PineForestTile : TileBase
{
    [Tooltip("64 composites by mask (0 unused): the forest sheet's pieces in order")]
    public Sprite[] pieces;
    // the same pieces with the left pine of a row in front of the right one (Tommy, 2026-12-05: "all the right trees are
    // in front of the left trees"), by mask + 64 * order, order bit dy + 2 set for a row (both its pines standing) whose
    // left pine is in front; made by scratchpad pines/forest_swapped.py, empty where no such row is
    [Tooltip("the pieces with the left pine of a row in front: mask + 64 * order bits (bit dy + 2)")]
    public Sprite[] swapped;
    [Tooltip("what it shows in a tile palette")]
    public Sprite paletteIcon;

    private const int Full = 63;

    // the maps one forest spreads over, beside each other under the same grid. Trees first: the forests' own map
    public const string TreesMap = "Trees";
    private static readonly string[] ForestMaps = { TreesMap, "Collider", "Non-Collider_Air" };

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        Tilemap self = tilemap.GetComponent<Tilemap>();
        Tilemap ground = Sibling(self, "Ground");
        if (ground == null || ground == self || ground.GetUsedTilesCount() == 0)
            tileData.sprite = paletteIcon;
        else
        {
            int mask = MaskAt(position, tilemap, OthersOf(self), ground);
            tileData.sprite = mask == 0 ? Pick(Full) : PickOrdered(mask, RowOrder(position, mask));
        }
        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.flags = TileFlags.LockColor;
        tileData.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
    }

    // a cell's look depends on the cells 1 to each side and 2 up and down, on every map of the forest
    public override void RefreshTile(Vector3Int position, ITilemap tilemap)
    {
        Others others = OthersOf(tilemap.GetComponent<Tilemap>());
        for (int dx = -1; dx <= 1; dx++)
            for (int dy = -2; dy <= 2; dy++)
            {
                Vector3Int q = position + new Vector3Int(dx, dy, 0);
                tilemap.RefreshTile(q);
                if (others.a != null && others.a.GetTile(q) == this) others.a.RefreshTile(q);
                if (others.b != null && others.b.GetTile(q) == this) others.b.RefreshTile(q);
            }
    }

    private int MaskAt(Vector3Int p, ITilemap map, Others others, Tilemap ground)
    {
        int mask = 0;
        for (int dy = -2; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
                if (PineFits(p.x + dx, p.y + dy, map, others, ground)) mask |= 1 << ((dy + 2) * 2 + (dx + 1));
        return mask;
    }

    // a whole pine (2 wide, 3 tall) fits with its bottom left cell here
    private bool PineFits(int x, int y, ITilemap map, Others others, Tilemap ground)
    {
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 3; j++)
                if (!IsForest(x + i, y + j, map, others, ground)) return false;
        return true;
    }

    private bool IsForest(int x, int y, ITilemap map, Others others, Tilemap ground)
    {
        Vector3Int q = new Vector3Int(x, y, 0);
        if (map.GetTile(q) == this || others.Holds(this, q)) return true;
        return !ground.HasTile(q);
    }

    // whether only the very top of pines covers this forest cell of a map in a level (Tommy, 2026-11-28: "only the VERY
    // top row"): the row a pine's crown ends in, with no pine's middle or trunk row in it. such a cell takes no room: a
    // plant can stand there and is drawn behind the trees (GridTilemaps.ForestAt). a lone pine's top row and a forest's
    // top row are such cells; a forest that goes on past the map's edge has its crowns past it, and a cell no whole pine
    // fits (drawn as the full piece) isn't one
    public bool IsTopRow(Tilemap map, Vector3Int cell)
    {
        Tilemap ground = Sibling(map, "Ground");
        if (map == null || ground == null || ground == map) return false;
        Others others = OthersOf(map);
        bool crown = false;
        for (int dy = -2; dy <= 0; dy++)
            for (int dx = -1; dx <= 0; dx++)
            {
                if (!PineFits(cell.x + dx, cell.y + dy, map, others, ground)) continue;
                // a pine standing a row below (its middle) or here (its trunk) covers more than its crown
                if (dy > -2) return false;
                crown = true;
            }
        return crown;
    }

    private bool PineFits(int x, int y, Tilemap map, Others others, Tilemap ground)
    {
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 3; j++)
                if (!IsForest(x + i, y + j, map, others, ground)) return false;
        return true;
    }

    private bool IsForest(int x, int y, Tilemap map, Others others, Tilemap ground)
    {
        Vector3Int q = new Vector3Int(x, y, 0);
        if (map.GetTile(q) == this || others.Holds(this, q)) return true;
        return !ground.HasTile(q);
    }

    private Sprite Pick(int mask) => pieces != null && mask >= 0 && mask < pieces.Length ? pieces[mask] : null;

    // which of the rows covering this cell have their left pine in front: for each row where both pines stand, a coin
    // toss from its left pine's spot, so the pair is the same way round in every cell it covers
    private static int RowOrder(Vector3Int p, int mask)
    {
        int order = 0;
        for (int dy = -2; dy <= 0; dy++)
        {
            int left = 1 << ((dy + 2) * 2), right = 1 << ((dy + 2) * 2 + 1);
            if ((mask & left) != 0 && (mask & right) != 0 && LeftInFront(p.x - 1, p.y + dy)) order |= 1 << (dy + 2);
        }
        return order;
    }

    private static bool LeftInFront(int x, int y)
    {
        unchecked
        {
            uint h = (uint)x * 73856093u ^ (uint)y * 19349663u ^ 0x9E3779B9u;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h & 1u) != 0;
        }
    }

    private Sprite PickOrdered(int mask, int order)
    {
        if (order == 0) return Pick(mask);
        int i = mask + 64 * order;
        Sprite s = swapped != null && i < swapped.Length ? swapped[i] : null;
        return s != null ? s : Pick(mask);
    }

    // the forest's other maps beside one of them (at most two)
    private struct Others
    {
        public Tilemap a, b;
        public bool Holds(TileBase tile, Vector3Int q) => (a != null && a.GetTile(q) == tile) || (b != null && b.GetTile(q) == tile);
    }

    private static Others OthersOf(Tilemap self)
    {
        Others others = default;
        if (self == null || System.Array.IndexOf(ForestMaps, self.name) < 0) return others;
        foreach (string name in ForestMaps)
        {
            if (name == self.name) continue;
            Tilemap map = Sibling(self, name);
            if (map == null) continue;
            if (others.a == null) others.a = map;
            else others.b = map;
        }
        return others;
    }

    private static Tilemap Sibling(Tilemap self, string name)
    {
        if (self == null || self.transform.parent == null) return null;
        Transform t = self.transform.parent.Find(name);
        return t != null ? t.GetComponent<Tilemap>() : null;
    }
}
