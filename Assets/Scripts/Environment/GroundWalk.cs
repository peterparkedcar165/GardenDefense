using System.Collections.Generic;
using UnityEngine;

// the ground a plant that walks on it can get to (the Iris): tiles of one level, next to each other. cliffs, obstacles, water and
// fires are closed to her, what stands on a tile isn't. the way itself is WalkRoute's, and the red part of her range circle is made
// from the same (WalkShape)
public static class GroundWalk
{
    private static readonly HashSet<Tile> _reached = new HashSet<Tile>();
    private static readonly Queue<Tile> _edge = new Queue<Tile>();
    private static readonly Vector2Int[] Sides = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };

    public static int LevelOf(Tile tile) => LightMask.LevelOf(tile.transform.position, tile.isHighground);

    // never walked on at all. a low tile that a cliff is drawn over is up on it for the eye, so she doesn't cross it
    public static bool Closed(Tile tile, int level) => tile == null || tile.tileType == TileType.Water || tile.tileType == TileType.Obstacle
        || tile.tileType == TileType.Heat || tile.isHeatSource || LevelOf(tile) != level || (!tile.isHighground && LightMask.HighAt(tile.transform.position));

    // a plant or a pot stands on it: she walks past that (WalkRoute). it closed the tile to her at first (Tommy, 2026-12-31: "it could
    // just walk past the acorn right next to it")
    public static bool Taken(Tile tile) => tile.isOccupied || tile.sharer != null || tile.tileType == TileType.Potted || tile.tileType == TileType.WaterPotted;

    // every tile that can be reached from this one, until the next Flood
    public static void Flood(Tile start)
    {
        _reached.Clear();
        _edge.Clear();
        if (start == null) return;
        int level = LevelOf(start);
        _reached.Add(start);
        _edge.Enqueue(start);
        while (_edge.Count > 0)
        {
            Vector2Int key = Tile.TileKey(_edge.Dequeue().transform.position);
            foreach (Vector2Int side in Sides)
                if (Tile.allTiles.TryGetValue(key + 2 * side, out Tile to) && !_reached.Contains(to) && !Closed(to, level))
                {
                    _reached.Add(to);
                    _edge.Enqueue(to);
                }
        }
    }

    public static bool Reached(Tile tile) => tile != null && _reached.Contains(tile);
}
