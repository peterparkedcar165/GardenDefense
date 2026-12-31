using System.Collections.Generic;
using UnityEngine;

// the ways over the ground for a plant that walks on it (the Iris): tile by tile, straight or slanting, over ground of one level,
// around cliffs, obstacles, water and fires. her range circle's red part is made from the same (WalkShape)
public static class GroundWalk
{
    private static readonly Dictionary<Tile, Tile> _cameFrom = new Dictionary<Tile, Tile>();
    private static readonly Dictionary<Tile, float> _far = new Dictionary<Tile, float>();
    private static readonly List<Tile> _edge = new List<Tile>();

    public static int LevelOf(Tile tile) => LightMask.LevelOf(tile.transform.position, tile.isHighground);

    // never walked on at all. a low tile that a cliff is drawn over is up on it for the eye, so she doesn't cross it
    public static bool Closed(Tile tile, int level) => tile == null || tile.tileType == TileType.Water || tile.tileType == TileType.Obstacle
        || tile.tileType == TileType.Heat || tile.isHeatSource || LevelOf(tile) != level || (!tile.isHighground && LightMask.HighAt(tile.transform.position));

    // a plant or a pot stands on it: she walks past that, close to the edge of the tile (Iris.PastSide), but goes round over free
    // ground when that is less than a tile longer (Claude's pick). they closed the tile to her at first (Tommy, 2026-12-31: "it could
    // just walk past the acorn right next to it")
    private const float PastSomething = 1f;
    public static bool Taken(Tile tile) => tile.isOccupied || tile.sharer != null || tile.tileType == TileType.Potted || tile.tileType == TileType.WaterPotted;

    private static Tile Beside(Tile tile, int dx, int dy)
    {
        Vector2Int key = Tile.TileKey(tile.transform.position);
        return Tile.allTiles.TryGetValue(new Vector2Int(key.x + 2 * dx, key.y + 2 * dy), out Tile other) ? other : null;
    }

    // every tile that can be reached from this one, each with the one before it on the shortest way there, until the next Flood.
    // own: her own tile, which stays taken while she is away but has nothing on it
    public static void Flood(Tile start, Tile own = null)
    {
        _cameFrom.Clear();
        _far.Clear();
        _edge.Clear();
        if (start == null) return;
        int level = LevelOf(start);
        _cameFrom[start] = null;
        _far[start] = 0f;
        _edge.Add(start);
        while (_edge.Count > 0)
        {
            int next = 0;
            for (int i = 1; i < _edge.Count; i++)
                if (_far[_edge[i]] < _far[_edge[next]]) next = i;
            Tile at = _edge[next];
            _edge.RemoveAt(next);
            float past = at != start && at != own && Taken(at) ? PastSomething : 0f;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    Tile to = Beside(at, dx, dy);
                    if (Closed(to, level)) continue;
                    if (dx != 0 && dy != 0)
                    {
                        // slanting only with ground on both sides
                        Tile a = Beside(at, dx, 0), b = Beside(at, 0, dy);
                        if (Closed(a, level) || Closed(b, level)) continue;
                    }
                    float far = _far[at] + (dx != 0 && dy != 0 ? 1.4142f : 1f) + past;
                    if (_far.TryGetValue(to, out float known) && known <= far) continue;
                    if (!_far.ContainsKey(to)) _edge.Add(to);
                    _far[to] = far;
                    _cameFrom[to] = at;
                }
        }
    }

    // what the last Flood found: whether it got to a tile, and the tile before one on the way there
    public static bool Reached(Tile tile) => tile != null && _cameFrom.ContainsKey(tile);
    public static Tile Before(Tile tile) => _cameFrom[tile];
}
