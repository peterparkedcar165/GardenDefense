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
// forests already on Collider or Non-Collider_Air in the open scene. editor only, undone with the paint
[InitializeOnLoad]
public static class PineForestTrees
{
    // over what stands under the tree tops (Plant.UnderTreesOrder 2) and the boulders and bushes (Tommy, 2026-12-03)
    private const int TreesOrder = 3;
    private const string MoveUndo = "Move Pine Forests To Trees Map";
    private static readonly HashSet<Tilemap> pending = new HashSet<Tilemap>();

    static PineForestTrees()
    {
        Tilemap.tilemapTileChanged -= OnTilesChanged;
        Tilemap.tilemapTileChanged += OnTilesChanged;
    }

    // a pine painted on Collider: moved once the paint is done (not inside the map's own change)
    private static void OnTilesChanged(Tilemap map, Tilemap.SyncTile[] changes)
    {
        if (map == null || map.name != "Collider" || EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (Tilemap.SyncTile change in changes)
        {
            if (!(change.tile is PineForestTile)) continue;
            if (pending.Count == 0) EditorApplication.delayCall += MovePending;
            pending.Add(map);
            return;
        }
    }

    private static void MovePending()
    {
        Tilemap[] maps = new Tilemap[pending.Count];
        pending.CopyTo(maps);
        pending.Clear();
        foreach (Tilemap map in maps)
            if (map != null) MoveForest(map);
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
