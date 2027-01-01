using System.Collections.Generic;
using UnityEngine;

// what is red in the range circle of a plant that walks in it, the Iris, pixel by pixel on the sight grid (LightMask): cliffs up to
// their drawn edge and obstacles by their drawn shape, the same shapes that stop a shooter's line (Tommy, 2026-12-31: "draw the
// shape of the cliff edges just like the way you do for shooters and cliffs/obstacles"), and ground there is no way to. what lies
// behind them isn't red when she can walk round. water is red too, every tile of it (Tommy, 2027-01-01: "iris CANNOT walk on water,
// therefore cannot protect a plant on a water tile"; it stayed clear before). SightShade shows it
public sealed class WalkShape
{
    // Side pixels each way from its lower left corner in the world, 255 where it is red
    public byte[] Red { get; private set; } = new byte[0];
    public int Side { get; private set; }
    public Vector2 Corner { get; private set; }
    public bool Any { get; private set; }
    // goes up every time it is made again
    public int Made { get; private set; }

    private Tile _start;
    private float _reach;
    private int _version = -1;

    private const byte Unknown = 1;
    private enum Ground : byte { Open, Shut, Other }
    private static readonly Queue<int> _next = new Queue<int>();

    // the shape round a tile out to at least this far, made again only when something about it changed
    public static WalkShape Round(Tile start, float reach, WalkShape reuse = null)
    {
        // in half tile steps, so small changes of a range don't make it again
        reach = Mathf.Ceil((reach + 1f) * 2f) * 0.5f;
        WalkShape shape = reuse ?? new WalkShape();
        if (shape._start == start && shape._version == LightMask.Version && reach <= shape._reach) return shape;
        shape._start = start;
        shape._reach = reach;
        shape._version = LightMask.Version;
        shape.Made++;
        shape.Make();
        return shape;
    }

    private void Make()
    {
        int side = Mathf.RoundToInt(2f * _reach * LightMask.PixelsPerUnit);
        if (Red.Length != side * side) Red = new byte[side * side];
        Side = side;
        Vector2Int first = LightMask.PixelAt((Vector2)_start.transform.position - Vector2.one * _reach + Vector2.one * (0.5f / LightMask.PixelsPerUnit));
        Corner = LightMask.CornerOf(first);
        int level = GroundWalk.LevelOf(_start);
        GroundWalk.Flood(_start);

        // whole cells first: open where she can get to, shut where she could walk but has no way to and on water, other for all the rest
        int cell = LightMask.PixelsPerUnit;
        int cx0 = Mathf.FloorToInt((float)first.x / cell), cy0 = Mathf.FloorToInt((float)first.y / cell);
        int wide = Mathf.FloorToInt((float)(first.x + side - 1) / cell) - cx0 + 1, high = Mathf.FloorToInt((float)(first.y + side - 1) / cell) - cy0 + 1;
        Ground[] cells = new Ground[wide * high];
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                Vector2 middle = LightMask.CornerOf(new Vector2Int((cx0 + x) * cell, (cy0 + y) * cell)) + Vector2.one * 0.5f;
                Tile tile = Tile.allTiles.TryGetValue(Tile.TileKey(middle), out Tile there) ? there : null;
                bool water = tile != null && tile.tileType == TileType.Water;
                cells[y * wide + x] = GroundWalk.Reached(tile) ? Ground.Open : !water && GroundWalk.Closed(tile, level) ? Ground.Other : Ground.Shut;
            }

        for (int y = 0; y < side; y++)
        {
            int py = first.y + y, row = (Mathf.FloorToInt((float)py / cell) - cy0) * wide;
            for (int x = 0; x < side; x++)
            {
                int px = first.x + x;
                Ground on = cells[row + (px - cx0 * cell) / cell];
                Red[y * side + x] = LightMask.StopsWalker(px, py, level) || on == Ground.Shut ? (byte)255 : on == Ground.Open ? (byte)0 : Unknown;
            }
        }

        // the rest of a cell with an obstacle or a cliff's edge in it goes with the open ground it lies against
        _next.Clear();
        for (int i = 0; i < Red.Length; i++)
            if (Red[i] == 0) Spread(i);
        while (_next.Count > 0) Spread(_next.Dequeue());
        Any = false;
        for (int i = 0; i < Red.Length; i++)
        {
            if (Red[i] == Unknown) Red[i] = 255;
            if (Red[i] != 0) Any = true;
        }
    }

    private void Spread(int from)
    {
        int x = from % Side;
        if (x > 0) Open(from - 1);
        if (x < Side - 1) Open(from + 1);
        if (from >= Side) Open(from - Side);
        if (from < Red.Length - Side) Open(from + Side);
    }

    private void Open(int at)
    {
        if (Red[at] != Unknown) return;
        Red[at] = 0;
        _next.Enqueue(at);
    }
}
