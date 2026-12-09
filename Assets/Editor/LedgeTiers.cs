using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

// the ledge brush's floors in the editor (Tommy, 2026-12-09): a ledge band deeper than the level has tiers gets the
// tiers it needs right after the stroke (HighgroundTiers.AddTier, the same maps and cliff builder the menu item makes),
// so painting ledges is all there is to do. up to MaxFloors floors (Claude's cap, proposal); a deeper band's last
// floors stay a plateau at the top one
[InitializeOnLoad]
public static class LedgeTiers
{
    public const int MaxFloors = 5;
    private static bool _queued;

    static LedgeTiers()
    {
        Tilemap.tilemapTileChanged += OnTilesChanged;
    }

    private static void OnTilesChanged(Tilemap map, Tilemap.SyncTile[] changes)
    {
        if (_queued || map == null || map.name != "HighgroundGround" || EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!changes.Any(c => c.tile is LedgeTile)) return;
        _queued = true;
        EditorApplication.delayCall += () =>
        {
            _queued = false;
            if (map != null && !EditorApplication.isPlayingOrWillChangePlaymode) AddMissingTiers(map);
        };
    }

    private static void AddMissingTiers(Tilemap map)
    {
        CliffBuilder[] builders = Object.FindObjectsByType<CliffBuilder>(FindObjectsInactive.Include);
        CliffBuilder level = builders.FirstOrDefault(b => b.buildEdges && b.raisedMaps != null && System.Array.IndexOf(b.raisedMaps, map) >= 0);
        if (level == null || !level.MapBounds(out Vector2Int min, out Vector2Int max)) return;
        LedgeFloors.Invalidate(map);
        int need = Mathf.Min(MaxFloors, LedgeFloors.TopFloor(map, min, max));
        int have = 1 + builders.Count(b => !b.buildEdges);
        for (; have < need; have++)
            if (HighgroundTiers.AddTier(false) == null) return;
    }
}
