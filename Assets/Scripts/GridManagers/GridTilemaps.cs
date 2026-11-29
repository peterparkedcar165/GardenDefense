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
}
