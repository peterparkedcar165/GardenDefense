using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;

// the pine forests' own Trees map (Tommy, 2026-11-29: the tree tops fought bushes and stones for their Collider cells).
// paint the Pine Forest brush on Collider as always: right after, its cells move to the Trees map beside Collider (made
// the first time, set up like Collider and drawn just over it, Colliders layer order 1), so a bush or a stone painted on
// Collider can share a cell with a tree top and is drawn under it. painting trees over a bush on Collider replaces the
// bush (one tile a cell), so trees first, then bushes. Tools > Garden Defense > Move Pine Forests To Trees Map moves the
// forests already on Collider or Non-Collider_Air in the open scene. editor only, undone with the paint.
// and the other way round (Tommy, 2026-12-05): a bush, stone or any other tile painted on Collider or LowCollider over a
// pine takes that cell from the forest, unless the cell is a tree top (only pines' crowns, PineForestTile.IsTopRow), where
// both stay as before, the bush or stone drawn under the crowns
[InitializeOnLoad]
public static class PineForestTrees
{
    // over what stands under the tree tops (Plant.UnderTreesOrder 2) and the boulders and bushes (Tommy, 2026-12-03)
    private const int TreesOrder = 3;
    private const string MoveUndo = "Move Pine Forests To Trees Map";
    private const string ClearUndo = "Clear Pines Under Obstacles";
    private static readonly HashSet<Tilemap> pending = new HashSet<Tilemap>();
    // cells just painted on Collider or LowCollider, by map, to look at once the paint is done
    private static readonly Dictionary<Tilemap, HashSet<Vector3Int>> paintedObstacles = new Dictionary<Tilemap, HashSet<Vector3Int>>();

    static PineForestTrees()
    {
        Tilemap.tilemapTileChanged -= OnTilesChanged;
        Tilemap.tilemapTileChanged += OnTilesChanged;
    }

    // a pine painted on Collider: moved once the paint is done (not inside the map's own change). any other tile painted
    // on Collider or LowCollider: the pines under it looked at once the paint is done
    private static void OnTilesChanged(Tilemap map, Tilemap.SyncTile[] changes)
    {
        if (map == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (map.name != "Collider" && map.name != "LowCollider") return;
        foreach (Tilemap.SyncTile change in changes)
        {
            if (change.tile is PineForestTile)
            {
                if (map.name != "Collider") continue;
                if (pending.Count == 0 && paintedObstacles.Count == 0) EditorApplication.delayCall += MovePending;
                pending.Add(map);
                continue;
            }
            if (change.tile == null) continue;
            if (pending.Count == 0 && paintedObstacles.Count == 0) EditorApplication.delayCall += MovePending;
            if (!paintedObstacles.TryGetValue(map, out HashSet<Vector3Int> cells))
                paintedObstacles[map] = cells = new HashSet<Vector3Int>();
            cells.Add(change.position);
        }
    }

    // the pine cells under tiles just painted on Collider or LowCollider, except tree tops, taken off the forest's map.
    // every cell is judged before any is taken, on the forest as it was
    private static void ClearPinesUnder(Tilemap map, HashSet<Vector3Int> cells)
    {
        Tilemap trees = GridTilemaps.Sibling(map, PineForestTile.TreesMap);
        Tilemap collider = map.name == "Collider" ? map : GridTilemaps.Sibling(map, "Collider");
        Dictionary<Tilemap, List<Vector3Int>> clear = new Dictionary<Tilemap, List<Vector3Int>>();
        foreach (Vector3Int cell in cells)
        {
            TileBase painted = map.GetTile(cell);
            if (painted == null || painted is PineForestTile) continue;
            if (GridTilemaps.ForestAt(trees, collider, cell, out Tilemap holder) != GridTilemaps.Forest.Trunk) continue;
            if (holder == null || holder == map) continue;
            if (!clear.TryGetValue(holder, out List<Vector3Int> list)) clear[holder] = list = new List<Vector3Int>();
            list.Add(cell);
        }
        if (clear.Count == 0) return;
        Tilemap[] holders = new Tilemap[clear.Count];
        clear.Keys.CopyTo(holders, 0);
        Undo.RegisterCompleteObjectUndo(holders, ClearUndo);
        int count = 0;
        foreach (KeyValuePair<Tilemap, List<Vector3Int>> entry in clear)
        {
            entry.Key.SetTiles(entry.Value.ToArray(), new TileBase[entry.Value.Count]);
            count += entry.Value.Count;
        }
        EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
        Debug.Log($"[Trees] took {count} pine cell(s) off the forest under what was painted on {map.name} (tree tops are kept)");
    }

    private static void MovePending()
    {
        Tilemap[] maps = new Tilemap[pending.Count];
        pending.CopyTo(maps);
        pending.Clear();
        foreach (Tilemap map in maps)
            if (map != null) MoveForest(map);

        // the cells to look at, judged on the forest as it stood when they were painted
        List<KeyValuePair<Tilemap, HashSet<Vector3Int>>> painted = new List<KeyValuePair<Tilemap, HashSet<Vector3Int>>>(paintedObstacles);
        paintedObstacles.Clear();
        foreach (KeyValuePair<Tilemap, HashSet<Vector3Int>> entry in painted)
            if (entry.Key != null) ClearPinesUnder(entry.Key, entry.Value);
    }

    // every pine forest cell of the open scenes drawn afresh, with the pieces the tile picks now (Tommy, 2026-12-05: the
    // pines of a row in front of each other at random, where a scene saved them all right in front); undoable, saved with
    // the scene
    [MenuItem("Tools/Garden Defense/Redraw Pine Forests")]
    private static void RedrawForests()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int maps = 0;
        foreach (Tilemap map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include))
        {
            if (map.name != PineForestTile.TreesMap && map.name != "Collider" && map.name != "Non-Collider_Air") continue;
            bool forest = false;
            foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
                if (map.GetTile(cell) is PineForestTile) { forest = true; break; }
            if (!forest) continue;
            Undo.RegisterCompleteObjectUndo(map, "Redraw Pine Forests");
            map.RefreshAllTiles();
            EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
            maps++;
        }
        Debug.Log($"[Trees] redrew the pine forests on {maps} map(s)");
    }

    [MenuItem("Tools/Garden Defense/Move Pine Forests To Trees Map")]
    private static void MoveAllInScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int moved = 0;
        foreach (Tilemap map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include))
            if (map.name == "Collider" || map.name == "Non-Collider_Air") moved += MoveForest(map);
        Debug.Log($"[Trees] moved {moved} pine forest cells onto the Trees map");
    }

    // every pine forest cell of a map onto the Trees map beside it, same tile; that cell of this map is left empty
    private static int MoveForest(Tilemap map)
    {
        List<Vector3Int> cells = new List<Vector3Int>();
        List<TileBase> tiles = new List<TileBase>();
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
        {
            if (!(map.GetTile(cell) is PineForestTile tile)) continue;
            cells.Add(cell);
            tiles.Add(tile);
        }
        if (cells.Count == 0) return 0;
        Tilemap trees = TreesBeside(map);
        if (trees == null) return 0;
        Undo.RegisterCompleteObjectUndo(new Object[] { map, trees }, MoveUndo);
        // on Trees first, so the forest is whole the whole time and no piece changes
        trees.SetTiles(cells.ToArray(), tiles.ToArray());
        map.SetTiles(cells.ToArray(), new TileBase[cells.Count]);
        EditorSceneManager.MarkSceneDirty(map.gameObject.scene);
        return cells.Count;
    }

    // the Trees map beside a forest's map, made like Collider the first time it's needed
    private static Tilemap TreesBeside(Tilemap map)
    {
        Tilemap trees = GridTilemaps.Sibling(map, PineForestTile.TreesMap);
        if (trees != null) return trees;
        Transform grid = map.transform.parent;
        if (grid == null) return null;
        Tilemap collider = map.name == "Collider" ? map : GridTilemaps.Sibling(map, "Collider");
        Tilemap like = collider != null ? collider : map;
        TilemapRenderer look = like.GetComponent<TilemapRenderer>();
        int layer = look != null ? look.sortingLayerID : SortingLayer.NameToID("Colliders");
        trees = HighgroundTiers.NewMap(grid, PineForestTile.TreesMap, like, look, layer, TreesOrder, like.transform.GetSiblingIndex() + 1);
        Debug.Log("[Trees] added the Trees map beside Collider: the pine forests live there, so bushes and stones on Collider can share their cells");
        return trees;
    }
}
