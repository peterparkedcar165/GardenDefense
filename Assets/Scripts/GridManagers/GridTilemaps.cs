using UnityEngine;
using UnityEngine.Tilemaps;

// a tilemap found by its name beside another one under the same grid, for a map a grid manager reads without a
// field wired in every scene (LowCollider, Tommy 2026-11-28)
public static class GridTilemaps
{
    public static Tilemap Sibling(Tilemap near, string name)
    {
        if (near == null || near.transform.parent == null) return null;
        foreach (Transform child in near.transform.parent)
            if (child.name == name && child.TryGetComponent(out Tilemap map)) return map;
        return null;
    }

    // what the pine forest makes of a cell, painted on its Trees map or (on maps from before it, Tommy 2026-11-29) on
    // Collider: Top when only the very top of pines covers it (PineForestTile.IsTopRow, Tommy 2026-11-28: open ground,
    // a plant can stand there and is drawn behind the trees, Tile.underTreeTop), Trunk when the forest takes it (an
    // obstacle), None. map: the one holding the forest's tile there
    public enum Forest { None, Top, Trunk }

    public static Forest ForestAt(Tilemap trees, Tilemap collider, Vector3Int cell, out Tilemap map)
    {
        map = null;
        PineForestTile forest = null;
        if (trees != null && trees.GetTile(cell) is PineForestTile onTrees) { map = trees; forest = onTrees; }
        else if (collider != null && collider.GetTile(cell) is PineForestTile onCollider) { map = collider; forest = onCollider; }
        if (forest == null) return Forest.None;
        return forest.IsTopRow(map, cell) ? Forest.Top : Forest.Trunk;
    }

    // an obstacle cell's shape from whichever map holds its tile (Tile.ShapeObstacle, Tommy 2026-11-28)
    public static void ShapeObstacle(Tile tile, Vector3Int cell, params Tilemap[] maps)
    {
        if (tile == null || tile.tileType != TileType.Obstacle) return;
        foreach (Tilemap map in maps)
        {
            if (map == null || !map.HasTile(cell)) continue;
            tile.ShapeObstacle(map.GetSprite(cell), map.GetTransformMatrix(cell));
            return;
        }
    }

    public static bool Has(Tilemap map, Vector3Int cell) => map != null && map.HasTile(cell);

    // the Trees map drawn over what stands under the tree tops (Plant.UnderTreesOrder): those plants, insects and pots
    // sort on the trees' layer between the boulders and bushes (Collider, LowCollider at 0, campfires at 1) and the trees,
    // so a boulder in the row above no longer draws over a plant's head (Tommy, 2026-12-03: its shadow over Rhodiola's
    // hair). set when the level loads, so every level's Trees map follows it whatever order it was saved with
    public static void DrawTreesOnTop(Tilemap trees)
    {
        TilemapRenderer look = trees != null ? trees.GetComponent<TilemapRenderer>() : null;
        if (look != null && look.sortingOrder <= Plant.UnderTreesOrder) look.sortingOrder = Plant.UnderTreesOrder + 1;
        // every cell drawn afresh, so the pieces a scene saved before a change to the forest's art (the pines' random front
        // and back, Tommy 2026-12-05) show as the tile picks them now
        if (trees != null) trees.RefreshAllTiles();
    }

    // the level's maps the pickaxe works on (Tommy, 2026-11-30, GD - Nursery Round 2 Prompt), set by the level's grid
    // manager once its tiles are built: its ground map (cells are found through it, as the manager finds them), the two
    // obstacle maps a rock sits on, and what a cell is without them (the manager's own order with the rocks left out:
    // Obstacle while something else still blocks it, a tree or a lamp)
    private static Tilemap levelGround, levelCollider, levelLowCollider;
    private static System.Func<Vector3Int, TileType> groundUnder;

    public static void SetLevel(Tilemap groundMap, Tilemap collider, Tilemap lowCollider, System.Func<Vector3Int, TileType> ground)
    {
        levelGround = groundMap;
        levelCollider = collider;
        levelLowCollider = lowCollider;
        groundUnder = ground;
    }

    // another map of the level by its name (Water, Collider, LowCollider, Trees), null before its grid manager has made its tiles
    public static Tilemap LevelMap(string name) => Sibling(levelGround != null ? levelGround : levelCollider != null ? levelCollider : levelLowCollider, name);

    private static bool CellOf(Tile tile, out Vector3Int cell)
    {
        cell = default;
        Tilemap any = levelGround != null ? levelGround : levelCollider != null ? levelCollider : levelLowCollider;
        if (tile == null || any == null || groundUnder == null || (levelCollider == null && levelLowCollider == null)) return false;
        cell = any.WorldToCell(tile.transform.position);
        return true;
    }

    // a rock the pickaxe can break: the tile is an obstacle only because of rock or boulder art on Collider or LowCollider
    // (Pickaxes.breakable), with nothing else there that keeps it one. trees, bushes and the rest stay (Tommy)
    public static bool IsRock(Tile tile)
    {
        if (tile == null || tile.tileType != TileType.Obstacle || !CellOf(tile, out Vector3Int cell)) return false;
        bool onCollider = Has(levelCollider, cell), onLow = Has(levelLowCollider, cell);
        if (!onCollider && !onLow) return false;
        if (onCollider && !Pickaxes.Instance.Breaks(levelCollider.GetSprite(cell))) return false;
        if (onLow && !Pickaxes.Instance.Breaks(levelLowCollider.GetSprite(cell))) return false;
        return groundUnder(cell) != TileType.Obstacle;
    }

    // breaks the rock on a tile (PickaxeTool): its tile comes off its map, its obstacle box goes at once (sight is worked
    // out again without it and it pushes no insect) and the cell becomes the ground under it, buildable like any other
    public static bool BreakRock(Tile tile)
    {
        if (!IsRock(tile) || !CellOf(tile, out Vector3Int cell)) return false;
        if (Has(levelCollider, cell)) levelCollider.SetTile(cell, null);
        if (Has(levelLowCollider, cell)) levelLowCollider.SetTile(cell, null);
        // it is no longer mirrored in the water
        WaterReflections.ObstaclesChanged();
        ObstacleZone zone = tile.GetComponentInChildren<ObstacleZone>();
        if (zone != null)
        {
            zone.gameObject.SetActive(false);
            Object.Destroy(zone.gameObject);
        }
        tile.obstacleBlocksSight = true;
        TileType ground = groundUnder(cell);
        tile.tileType = ground;
        // a rock that sat in a puddle: the tiles round it are next to water now, as the grid managers mark them
        if (ground == TileType.Water)
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    Vector3 p = tile.transform.position + new Vector3(dx * Tile.CellSize, dy * Tile.CellSize, 0f);
                    if (Tile.allTiles.TryGetValue(Tile.TileKey(p), out Tile next) && next != null) next.isWaterAdjacent = true;
                }
        LightMask.MarkDirty();
        return true;
    }
}
