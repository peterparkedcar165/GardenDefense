using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

// the ledge brush (Tommy, 2026-12-09: "a tile that allows me to just place cliff ledges, so the borders of the map can
// be only ledges of multiple floors"). painted on HighgroundGround like the cliff brush, it raises the cell, and each
// ledge cell climbs one floor more the deeper it sits in its band (LedgeFloors): the row touching open ground is
// floor 1, the next floor 2 and so on, so a band three cells deep along the map's edge draws three ledges stacked. floor 1
// is the level's own high ground, floor 2 and up the decoration tiers (HighgroundGround2 and up), whose cliffs draw
// themselves (CliffBuilder). in play a ledge cell is cliff only: no plant stands there (the grid managers make it an
// obstacle that blocks no sight itself; its cliffs do, as any tier's). in a level it shows the biome's ground (its
// cliff brush's), in a tile palette its icon
[CreateAssetMenu(fileName = "LedgeTile", menuName = "Garden Defense/Ledge Tile")]
public class LedgeTile : TileBase
{
    [Tooltip("the ground it shows in a level: the biome's cliff brush (day CliffBrush, desert CliffBrush)")]
    public TileBase ground;
    [Tooltip("what it shows in a tile palette")]
    public Sprite paletteIcon;

    public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData tileData)
    {
        if (ground != null && (paletteIcon == null || RaisedGroundTile.InLevel(tilemap)))
        {
            ground.GetTileData(position, tilemap, ref tileData);
            return;
        }
        tileData.sprite = paletteIcon;
        tileData.color = Color.white;
        tileData.transform = Matrix4x4.identity;
        tileData.flags = TileFlags.LockColor;
        tileData.colliderType = UnityEngine.Tilemaps.Tile.ColliderType.None;
    }

    public override bool GetTileAnimationData(Vector3Int position, ITilemap tilemap, ref TileAnimationData tileAnimationData)
    {
        return ground != null && (paletteIcon == null || RaisedGroundTile.InLevel(tilemap))
            && ground.GetTileAnimationData(position, tilemap, ref tileAnimationData);
    }
}

// which floor each ledge cell stands on (Tommy, 2026-12-09, the ledge brush): its depth in its band, counted from the
// nearest cell that isn't a ledge, plus that cell's own height (1 when it's high ground, 0 when low). counted with
// diagonals, so neighbours never differ by more than one floor and a band's corners step like its sides. outside the
// map a cell counts as the one beside it inside, as for the cliffs, so a band at the map's edge runs on off it. a
// cell that isn't a ledge is floor 0
public static class LedgeFloors
{
    private class Floors
    {
        public Vector2Int min, max;
        public int[] floor;
        public int top;
    }

    private static readonly Dictionary<Tilemap, Floors> Cache = new Dictionary<Tilemap, Floors>();

    // the source map changed (a stroke on HighgroundGround): its floors are worked out again when next asked
    public static void Invalidate(Tilemap source)
    {
        if (source != null) Cache.Remove(source);
    }

    // the floor of cell p, the map's cells running from min to max (the level's ground). preview: cells as a stroke
    // would leave them (a tile, or null for an erase), worked out afresh and not kept
    public static int FloorAt(Tilemap source, Vector2Int min, Vector2Int max, Vector3Int p,
        Dictionary<Vector3Int, TileBase> preview = null)
    {
        Floors f = Get(source, min, max, preview);
        if (f == null) return 0;
        int x = Mathf.Clamp(p.x, f.min.x, f.max.x), y = Mathf.Clamp(p.y, f.min.y, f.max.y);
        return f.floor[(y - f.min.y) * (f.max.x - f.min.x + 1) + x - f.min.x];
    }

    // the highest floor any ledge reaches (how many tiers the level needs)
    public static int TopFloor(Tilemap source, Vector2Int min, Vector2Int max)
    {
        Floors f = Get(source, min, max, null);
        return f != null ? f.top : 0;
    }

    public static bool IsLedge(Tilemap source, Vector3Int p) => source != null && source.GetTile(p) is LedgeTile;

    private static Floors Get(Tilemap source, Vector2Int min, Vector2Int max, Dictionary<Vector3Int, TileBase> preview)
    {
        if (source == null || max.x < min.x || max.y < min.y) return null;
        if (preview == null && Cache.TryGetValue(source, out Floors kept) && kept.min == min && kept.max == max) return kept;
        if (preview == null && Cache.Count > 8)
        {
            var gone = new List<Tilemap>();
            foreach (Tilemap map in Cache.Keys) if (map == null) gone.Add(map);
            foreach (Tilemap map in gone) Cache.Remove(map);
        }
        Floors f = Work(source, min, max, preview);
        if (preview == null) Cache[source] = f;
        return f;
    }

    private static Floors Work(Tilemap source, Vector2Int min, Vector2Int max, Dictionary<Vector3Int, TileBase> preview)
    {
        int w = max.x - min.x + 1, h = max.y - min.y + 1;
        int[] floor = new int[w * h];
        bool[] ledge = new bool[w * h];
        const int Far = int.MaxValue / 4;
        bool anyLedge = false, anyGround = false;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector3Int p = new Vector3Int(min.x + x, min.y + y, 0);
                TileBase tile = preview != null && preview.TryGetValue(p, out TileBase previewed) ? previewed : source.GetTile(p);
                int i = y * w + x;
                ledge[i] = tile is LedgeTile;
                if (ledge[i]) { floor[i] = Far; anyLedge = true; }
                else { floor[i] = tile != null ? 1 : 0; anyGround = true; }
            }
        var f = new Floors { min = min, max = max, floor = floor };
        if (!anyLedge) return f;
        if (!anyGround)
        {
            for (int i = 0; i < floor.Length; i++) floor[i] = 1;
            f.top = 1;
            return f;
        }
        // one floor more per step away from the open ground, diagonals included: sweeps both ways until nothing changes
        bool changed = true;
        while (changed)
        {
            changed = false;
            for (int pass = 0; pass < 2; pass++)
                for (int k = 0; k < w * h; k++)
                {
                    int i = pass == 0 ? k : w * h - 1 - k;
                    if (!ledge[i]) continue;
                    int x = i % w, y = i / w, best = floor[i];
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if ((dx == 0 && dy == 0) || nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                            int n = floor[ny * w + nx];
                            if (n < Far && n + 1 < best) best = n + 1;
                        }
                    if (best < floor[i]) { floor[i] = best; changed = true; }
                }
        }
        int top = 0;
        for (int i = 0; i < floor.Length; i++)
        {
            if (!ledge[i]) { floor[i] = 0; continue; }
            floor[i] = Mathf.Max(1, floor[i]);
            top = Mathf.Max(top, floor[i]);
        }
        f.top = top;
        return f;
    }
}
