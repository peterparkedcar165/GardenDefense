using System.Collections.Generic;
using UnityEngine;

// the level's sight blockers at the art's own pixel size (Tommy, 2026-11-28: "really perfectly the very fine pixel"):
// what stops a plant's line of sight stops its shots and its skill lines too, from the same middle (RayFan,
// LineOfSight). it began as the light grid; light goes through everything now (Tommy, 2026-11-28: round lights).
// flat, no heights (Tommy, 2026-11-28: "let's not do that height thing"): a pixel stops a line or it doesn't, by the
// ground the line starts on.
// from low ground: raised ground of every tier, out to its drawn rugged edge (CliffBuilder: a raised cell's top piece
// outline and rim tufts count, the bit outside the outline doesn't), and every sight blocking obstacle standing on low
// ground, by its drawn pixels (PixelMask; a LowCollider cell never blocks).
// from high ground: the decoration tiers standing on it (HighgroundGround2 and up, out to their own drawn edges) and
// every sight blocking obstacle standing on high ground. nothing on low ground stops it and it sees down past its own
// cliffs. from a decoration tier's own ground only the obstacles on high ground stop it.
// gaps under SealPixels * 2 across between obstacles are sealed (Tommy: narrow gaps blocked), and gaps under
// BridgePixels * 2 between obstacles in neighbouring cells, side by side or corner to corner (Tommy, 2026-11-29: no
// seeing through the cracks between obstacles). a line from inside an obstacle's own cell (a lamp tile) isn't stopped by
// that cell. an insect's look is also stopped by the barrier between two obstacles in touching cells, however wide the drawn gap
// (Tommy, 2027-01-01, PaintBarriers); a plant's isn't. rebuilt when an obstacle or cliff changes (Version)
public static class LightMask
{
    public const int PixelsPerUnit = 64;
    // gaps narrower than twice this many pixels between obstacles are closed (Tommy, 2026-11-28: "both blocked")
    public const int SealPixels = 5;
    // and gaps narrower than twice this between obstacles in neighbouring cells (half a cell): the cracks a line slipped
    // through between two obstacles side by side or corner to corner (Tommy, 2026-11-29)
    public const int BridgePixels = 16;
    private const int MarginCells = 3;

    // the ground a line starts on (LevelOf): low ground, high ground, or a decoration tier on high ground
    public const int Low = 0, High = 1, UpperTier = 2;

    private static bool _dirty = true;
    private static int _version;
    // goes up whenever the blockers change, so sight knows to look again
    public static int Version { get { Ensure(); return _version; } }

    private static Vector2 _origin;   // world corner of pixel (0, 0), on a cell corner
    private static int _w, _h;
    private static ushort[] _owner;   // the obstacle a blocking pixel belongs to (a sealed pixel: the nearest one's), 0 none
    private static bool[] _raised;    // raised ground of any tier out to its drawn edge
    private static bool[] _upper;     // a decoration tier's raised ground (HighgroundGround2 and up)
    private static readonly Dictionary<ObstacleZone, int> _ids = new Dictionary<ObstacleZone, int>();
    // per obstacle id, whether it stands on high ground (only those stop a look from high ground)
    private static readonly List<bool> _high = new List<bool> { false };
    private static bool[] _highOf = { false };
    // the sealing's working space, kept between builds
    private static int[] _sealDist, _sealBack, _sealNear, _sealWide;
    // which cells hold a sight blocking obstacle (the grid's origin is on a cell corner, PixelsPerUnit pixels a cell)
    private static bool[] _obstacleCell;
    // the barriers between touching obstacles, which only an insect's look stops at: LowBarrier and HighBarrier, for obstacles
    // standing on low and on high ground
    private static byte[] _barrier;
    private const byte LowBarrier = 1, HighBarrier = 2;
    // which cells are high ground by their tiles with no raised ground drawn on them (StopsWalker)
    private static bool[] _highCell;
    private static int _cw, _ch;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _dirty = true;
        _owner = null;
        _raised = null;
        _upper = null;
        _sealDist = _sealBack = _sealNear = _sealWide = null;
        _obstacleCell = null;
        _barrier = null;
        _ids.Clear();
        _high.Clear();
        _high.Add(false);
        _highOf = new[] { false };
    }

    public static void MarkDirty() => _dirty = true;

    private static void Ensure()
    {
        if (!_dirty) return;
        _dirty = false;
        _version++;
        Build();
    }

    private static void Build()
    {
        _ids.Clear();
        _high.Clear();
        _high.Add(false);
        // the area: every tile, with a margin
        bool any = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;
        foreach (Tile t in Tile.allTiles.Values)
        {
            if (t == null) continue;
            Vector2 p = t.transform.position;
            if (!any) { min = max = p; any = true; }
            else { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        }
        if (!any) { _w = _h = 0; _owner = null; _raised = null; _upper = null; _highOf = new[] { false }; return; }
        // tiles stand on cell middles, so a cell corner is half a cell off
        _origin = min - new Vector2(0.5f + MarginCells, 0.5f + MarginCells);
        int w = Mathf.CeilToInt((max.x - min.x + 1f + 2 * MarginCells) * PixelsPerUnit);
        int h = Mathf.CeilToInt((max.y - min.y + 1f + 2 * MarginCells) * PixelsPerUnit);
        if (_owner == null || _w != w || _h != h)
        {
            _w = w; _h = h;
            _owner = new ushort[w * h];
            _raised = new bool[w * h];
            _upper = new bool[w * h];
            _barrier = new byte[w * h];
        }
        else
        {
            System.Array.Clear(_owner, 0, _owner.Length);
            System.Array.Clear(_raised, 0, _raised.Length);
            System.Array.Clear(_upper, 0, _upper.Length);
            System.Array.Clear(_barrier, 0, _barrier.Length);
        }
        _cw = (w + PixelsPerUnit - 1) / PixelsPerUnit;
        _ch = (h + PixelsPerUnit - 1) / PixelsPerUnit;
        if (_obstacleCell == null || _obstacleCell.Length != _cw * _ch) _obstacleCell = new bool[_cw * _ch];
        else System.Array.Clear(_obstacleCell, 0, _obstacleCell.Length);
        if (_highCell == null || _highCell.Length != _cw * _ch) _highCell = new bool[_cw * _ch];
        else System.Array.Clear(_highCell, 0, _highCell.Length);
        foreach (Tile t in Tile.allTiles.Values)
        {
            if (t == null || !t.isHighground) continue;
            int cx = Mathf.FloorToInt(t.transform.position.x - _origin.x), cy = Mathf.FloorToInt(t.transform.position.y - _origin.y);
            if (cx >= 0 && cy >= 0 && cx < _cw && cy < _ch) _highCell[cy * _cw + cx] = true;
        }

        _barrierCells.Clear();
        int next = 1;
        foreach (ObstacleZone zone in Object.FindObjectsByType<ObstacleZone>(FindObjectsInactive.Exclude))
        {
            if (!zone.blocksSight || next >= ushort.MaxValue) continue;
            int id = next++;
            _ids[zone] = id;
            Tile tile = zone.transform.parent != null ? zone.transform.parent.GetComponent<Tile>() : null;
            _high.Add(tile != null && tile.isHighground);
            if (tile != null)
            {
                int cx = Mathf.FloorToInt(tile.transform.position.x - _origin.x), cy = Mathf.FloorToInt(tile.transform.position.y - _origin.y);
                if (cx >= 0 && cy >= 0 && cx < _cw && cy < _ch) _obstacleCell[cy * _cw + cx] = true;
                _barrierCells[new Vector2Int(cx, cy)] = tile.isHighground;
            }
            if (zone.art != null) PaintArt(zone, id);
            else PaintCollider(zone, id);
        }
        _highOf = _high.ToArray();
        Seal();
        PaintBarriers();

        List<CliffBuilder.RaisedCell> cells = new List<CliffBuilder.RaisedCell>();
        foreach (CliffBuilder cliffs in Object.FindObjectsByType<CliffBuilder>(FindObjectsInactive.Exclude))
            cliffs.CollectRaised(cells);
        foreach (CliffBuilder.RaisedCell cell in cells) PaintRaised(cell);
    }

    // an obstacle's solid pixels where the tilemap draws them: the cell's middle, through the tile's own matrix (as
    // Tile.ShapeObstacle); a sprite drawn at another pixel size covers each of our pixels whose middle it covers
    private static void PaintArt(ObstacleZone zone, int id)
    {
        PixelMask.Shape s = zone.art;
        Matrix4x4 toWorld = Matrix4x4.Translate(zone.transform.position) * zone.artMatrix;
        int sub = Mathf.Max(1, Mathf.CeilToInt(PixelsPerUnit / s.pixelsPerUnit));
        for (int y = 0; y < s.height; y++)
            for (int x = 0; x < s.width; x++)
            {
                if (!s.solid[y * s.width + x]) continue;
                for (int sy = 0; sy < sub; sy++)
                    for (int sx = 0; sx < sub; sx++)
                    {
                        Vector2 local = new Vector2((x + (sx + 0.5f) / sub - s.pivot.x) / s.pixelsPerUnit, (y + (sy + 0.5f) / sub - s.pivot.y) / s.pixelsPerUnit);
                        Vector2 world = toWorld.MultiplyPoint3x4(local);
                        int px = PixelX(world.x), py = PixelY(world.y);
                        if (Inside(px, py)) _owner[py * _w + px] = (ushort)id;
                    }
            }
    }

    // an obstacle without art (no tile sprite found): the pixels inside its collider
    private static void PaintCollider(ObstacleZone zone, int id)
    {
        if (!zone.TryGetComponent(out Collider2D col) || !col.enabled) return;
        Bounds b = col.bounds;
        int x0 = PixelX(b.min.x), x1 = PixelX(b.max.x), y0 = PixelY(b.min.y), y1 = PixelY(b.max.y);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
                if (Inside(x, y) && col.OverlapPoint(PixelCentre(x, y))) _owner[y * _w + x] = (ushort)id;
    }

    // closes gaps narrower than twice SealPixels between obstacles (a morphological closing: grow every obstacle by
    // SealPixels, then shrink the result back by as much, so outer edges stay where they're drawn and only narrow
    // gaps and notches fill). distances are 3 4 chamfer, in thirds of a pixel. a filled pixel belongs to the nearest
    // obstacle, so it stands on that one's ground and a lamp's own cell still knows whose it is
    private static void Seal()
    {
        int n = _w * _h;
        const int Inf = int.MaxValue / 4;
        int limit = 3 * SealPixels;
        int bridge = 3 * BridgePixels;
        if (_sealDist == null || _sealDist.Length != n) { _sealDist = new int[n]; _sealBack = new int[n]; _sealNear = new int[n]; _sealWide = new int[n]; }
        int[] dist = _sealDist;
        int[] near = _sealNear;
        for (int i = 0; i < n; i++)
        {
            bool solid = _owner[i] != 0;
            dist[i] = solid ? 0 : Inf;
            near[i] = solid ? i : -1;
        }
        Chamfer(dist, near);
        // grown set: within the seal distance of an obstacle. now the distance from every pixel to the nearest pixel
        // outside it
        int[] back = _sealBack;
        for (int i = 0; i < n; i++) back[i] = dist[i] <= limit ? Inf : 0;
        Chamfer(back, null);
        // the same closing grown to BridgePixels, used only between two neighbouring obstacle cells
        int[] wide = _sealWide;
        for (int i = 0; i < n; i++) wide[i] = dist[i] <= bridge ? Inf : 0;
        Chamfer(wide, null);
        for (int i = 0; i < n; i++)
        {
            if (_owner[i] != 0 || near[i] < 0) continue;
            bool narrow = dist[i] <= limit && back[i] > limit;
            bool crack = !narrow && dist[i] <= bridge && wide[i] > bridge && BetweenNeighbours(i % _w, i / _w);
            if (narrow || crack) _owner[i] = _owner[near[i]];
        }
    }

    // "if two obstacle tiles are next to eachother or touching, [they] create a barrier so insects cannot see through them" (Tommy,
    // 2027-01-01): a line from the middle of one obstacle's cell to the middle of the other's, side by side or corner to corner, both
    // on ground of the same height. three pixels wide, so no slanted look slips between two of them. what is drawn of the obstacles
    // stops a look by itself, so a look past their outer side stays as it was
    private static readonly Dictionary<Vector2Int, bool> _barrierCells = new Dictionary<Vector2Int, bool>();
    private static readonly Vector2Int[] BarrierWays = { new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(-1, 1) };

    private static void PaintBarriers()
    {
        foreach (KeyValuePair<Vector2Int, bool> cell in _barrierCells)
            foreach (Vector2Int way in BarrierWays)
            {
                if (!_barrierCells.TryGetValue(cell.Key + way, out bool high) || high != cell.Value) continue;
                int x = cell.Key.x * PixelsPerUnit + PixelsPerUnit / 2, y = cell.Key.y * PixelsPerUnit + PixelsPerUnit / 2;
                for (int step = 0; step <= PixelsPerUnit; step++, x += way.x, y += way.y)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            if (Inside(x + dx, y + dy)) _barrier[(y + dy) * _w + x + dx] |= high ? HighBarrier : LowBarrier;
            }
    }

    private static bool ObstacleCell(int cx, int cy) => cx >= 0 && cy >= 0 && cx < _cw && cy < _ch && _obstacleCell[cy * _cw + cx];

    // whether a pixel lies between two neighbouring obstacle cells: in an obstacle's cell on the side facing another one
    // (beside it or across the nearest corner), or in the corner where two obstacles meet corner to corner
    private static bool BetweenNeighbours(int x, int y)
    {
        int cx = x / PixelsPerUnit, cy = y / PixelsPerUnit;
        int half = PixelsPerUnit / 2;
        int nx = x - cx * PixelsPerUnit < half ? cx - 1 : cx + 1;
        int ny = y - cy * PixelsPerUnit < half ? cy - 1 : cy + 1;
        if (ObstacleCell(cx, cy) && (ObstacleCell(nx, cy) || ObstacleCell(cx, ny) || ObstacleCell(nx, ny))) return true;
        return ObstacleCell(nx, cy) && ObstacleCell(cx, ny);
    }

    // a two pass chamfer distance transform, carrying the nearest source pixel along when near is given
    private static void Chamfer(int[] d, int[] near)
    {
        int w = _w, h = _h;
        for (int y = 0; y < h; y++)
        {
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                int i = row + x;
                int v = d[i];
                if (v == 0) continue;
                int from = -1;
                if (x > 0 && d[i - 1] + 3 < v) { v = d[i - 1] + 3; from = i - 1; }
                if (y > 0)
                {
                    int j = i - w;
                    if (d[j] + 3 < v) { v = d[j] + 3; from = j; }
                    if (x > 0 && d[j - 1] + 4 < v) { v = d[j - 1] + 4; from = j - 1; }
                    if (x < w - 1 && d[j + 1] + 4 < v) { v = d[j + 1] + 4; from = j + 1; }
                }
                d[i] = v;
                if (near != null && from >= 0) near[i] = near[from];
            }
        }
        for (int y = h - 1; y >= 0; y--)
        {
            int row = y * w;
            for (int x = w - 1; x >= 0; x--)
            {
                int i = row + x;
                int v = d[i];
                if (v == 0) continue;
                int from = -1;
                if (x < w - 1 && d[i + 1] + 3 < v) { v = d[i + 1] + 3; from = i + 1; }
                if (y < h - 1)
                {
                    int j = i + w;
                    if (d[j] + 3 < v) { v = d[j] + 3; from = j; }
                    if (x < w - 1 && d[j + 1] + 4 < v) { v = d[j + 1] + 4; from = j + 1; }
                    if (x > 0 && d[j - 1] + 4 < v) { v = d[j - 1] + 4; from = j - 1; }
                }
                d[i] = v;
                if (near != null && from >= 0) near[i] = near[from];
            }
        }
    }

    // a raised cell out to its drawn edge: the whole cell, less the part of its cliff top piece outside the outline. a
    // decoration tier's cell is upper ground as well
    private static void PaintRaised(CliffBuilder.RaisedCell cell)
    {
        int x0 = Mathf.RoundToInt((cell.corner.x - _origin.x) * PixelsPerUnit);
        int y0 = Mathf.RoundToInt((cell.corner.y - _origin.y) * PixelsPerUnit);
        int size = Mathf.Max(1, Mathf.RoundToInt(cell.size * PixelsPerUnit));
        PixelMask.Edge edge = PixelMask.CliffEdge(cell.top);
        int cx = (x0 + size / 2) / PixelsPerUnit, cy = (y0 + size / 2) / PixelsPerUnit;
        if (cx >= 0 && cy >= 0 && cx < _cw && cy < _ch) _highCell[cy * _cw + cx] = false;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (edge != null && edge.Outside(x * edge.width / size, y * edge.height / size)) continue;
                int px = x0 + x, py = y0 + y;
                if (!Inside(px, py)) continue;
                int i = py * _w + px;
                _raised[i] = true;
                if (cell.upperTier) _upper[i] = true;
            }
    }

    private static int PixelX(float worldX) => Mathf.FloorToInt((worldX - _origin.x) * PixelsPerUnit);
    private static int PixelY(float worldY) => Mathf.FloorToInt((worldY - _origin.y) * PixelsPerUnit);
    private static bool Inside(int x, int y) => x >= 0 && y >= 0 && x < _w && y < _h;
    private static Vector2 PixelCentre(int x, int y) => _origin + new Vector2((x + 0.5f) / PixelsPerUnit, (y + 0.5f) / PixelsPerUnit);

    // whether a point is up on raised ground (out to its drawn edge)
    public static bool HighAt(Vector2 world)
    {
        Ensure();
        if (_raised == null) return false;
        int x = PixelX(world.x), y = PixelY(world.y);
        return Inside(x, y) && _raised[y * _w + x];
    }

    // whether an obstacle that blocks sight is drawn at a point, whatever ground it stands on (what the Leaf Assassin leaps over)
    public static bool ObstacleAt(Vector2 world)
    {
        Ensure();
        if (_owner == null) return false;
        int x = PixelX(world.x), y = PixelY(world.y);
        return Inside(x, y) && _owner[y * _w + x] != 0;
    }

    // the ground a line from a point starts on: Low, or for something standing on high ground High, or UpperTier when
    // it stands on a decoration tier there
    public static int LevelOf(Vector2 world, bool high)
    {
        if (!high) return Low;
        Ensure();
        if (_upper == null) return High;
        int x = PixelX(world.x), y = PixelY(world.y);
        return Inside(x, y) && _upper[y * _w + x] ? UpperTier : High;
    }

    // the pixel a point lies in, and the lower left corner of one in the world
    public static Vector2Int PixelAt(Vector2 world)
    {
        Ensure();
        return new Vector2Int(PixelX(world.x), PixelY(world.y));
    }

    public static Vector2 CornerOf(Vector2Int pixel) => _origin + (Vector2)pixel / PixelsPerUnit;

    // whether one that walks on this ground (LevelOf) can't stand on a pixel: ground of another height up to its drawn edge, or an
    // obstacle standing on its own ground, by its drawn pixels (WalkShape). after PixelAt
    public static bool StopsWalker(int x, int y, int level)
    {
        if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return false;
        int i = y * _w + x, id = _owner[i];
        if (id != 0 && _highOf[id] == (level != Low)) return true;
        bool raised = _raised[i] || _highCell[y / PixelsPerUnit * _cw + x / PixelsPerUnit];
        return level == Low ? raised : level == High ? !raised || _upper[i] : !_upper[i];
    }

    // the obstacle whose cell a look starts in (a lamp tile), which doesn't stop it
    public static int OwnCell(Vector2 world)
    {
        Ensure();
        Tile t = Tile.At(world);
        if (t == null || t.tileType != TileType.Obstacle) return 0;
        ObstacleZone zone = t.GetComponentInChildren<ObstacleZone>();
        return zone != null && _ids.TryGetValue(zone, out int id) ? id : 0;
    }

    // does a pixel stop a line starting on this ground (level), the obstacle skip aside. barriers: an insect's look
    private static bool Stops(int x, int y, int skip, int level, bool barriers = false)
    {
        if ((uint)x >= (uint)_w || (uint)y >= (uint)_h) return false;
        int i = y * _w + x;
        if (barriers && (_barrier[i] & (level == Low ? LowBarrier : HighBarrier)) != 0) return true;
        int id = _owner[i];
        bool obstacle = id != 0 && id != skip;
        switch (level)
        {
            case Low: return _raised[i] || (obstacle && !_highOf[id]);
            case High: return _upper[i] || (obstacle && _highOf[id]);
            default: return obstacle && _highOf[id];
        }
    }

    // how far the sight grid's farthest corner (the level and its margin, where every line ends) is from a point: a range
    // past it reaches the whole map (Plant.RangeCircleRadius). infinite while there's no grid
    public static float FarthestCornerFrom(Vector2 world)
    {
        Ensure();
        if (_owner == null) return float.PositiveInfinity;
        float x1 = _origin.x + (float)_w / PixelsPerUnit, y1 = _origin.y + (float)_h / PixelsPerUnit;
        float dx = Mathf.Max(Mathf.Abs(world.x - _origin.x), Mathf.Abs(world.x - x1));
        float dy = Mathf.Max(Mathf.Abs(world.y - _origin.y), Mathf.Abs(world.y - y1));
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    // how far a straight line from origin along dir (normalised) gets before a pixel stops it, out to maxDistance (all
    // of it when nothing does). a line through a pixel corner is stopped only when both pixels beside it stop it
    public static float March(Vector2 origin, Vector2 dir, float maxDistance, int skip, int level, bool barriers = false)
    {
        Ensure();
        if (_owner == null || maxDistance <= 0f) return maxDistance;
        float px = (origin.x - _origin.x) * PixelsPerUnit, py = (origin.y - _origin.y) * PixelsPerUnit;
        float max = maxDistance * PixelsPerUnit;
        int x = Mathf.FloorToInt(px), y = Mathf.FloorToInt(py);
        int stepX = dir.x > 0f ? 1 : -1, stepY = dir.y > 0f ? 1 : -1;
        float ax = Mathf.Abs(dir.x), ay = Mathf.Abs(dir.y);
        float tDeltaX = ax > 1e-6f ? 1f / ax : float.MaxValue;
        float tDeltaY = ay > 1e-6f ? 1f / ay : float.MaxValue;
        float tMaxX = ax > 1e-6f ? (stepX > 0 ? x + 1 - px : px - x) / ax : float.MaxValue;
        float tMaxY = ay > 1e-6f ? (stepY > 0 ? y + 1 - py : py - y) / ay : float.MaxValue;
        while (true)
        {
            float tIn;
            float gap = tMaxX - tMaxY;
            if (gap < 1e-4f && gap > -1e-4f)
            {
                tIn = tMaxX;
                if (tIn > max) break;
                if (Stops(x + stepX, y, skip, level, barriers) && Stops(x, y + stepY, skip, level, barriers)) return tIn / PixelsPerUnit;
                x += stepX; y += stepY;
                tMaxX += tDeltaX; tMaxY += tDeltaY;
            }
            else if (gap < 0f)
            {
                tIn = tMaxX;
                if (tIn > max) break;
                x += stepX;
                tMaxX += tDeltaX;
            }
            else
            {
                tIn = tMaxY;
                if (tIn > max) break;
                y += stepY;
                tMaxY += tDeltaY;
            }
            if ((uint)x >= (uint)_w || (uint)y >= (uint)_h)
            {
                if (x < -1 || y < -1 || x > _w || y > _h) break;
                continue;
            }
            if (Stops(x, y, skip, level, barriers)) return tIn / PixelsPerUnit;
        }
        return maxDistance;
    }

    // how far the straight line from a toward b gets before something stops it (the whole way when nothing does)
    public static float Clear(Vector2 a, Vector2 b, int skip, int level, bool barriers = false)
    {
        Vector2 d = b - a;
        float dist = d.magnitude;
        if (dist < 1e-5f) return dist;
        return March(a, d / dist, dist, skip, level, barriers);
    }

    // the way out of what stopped a line at a point, for a ricochet (the leaf arrow, Tommy 2026-12-08): the
    // pixels within a few of it that stop a line on this ground, their pull away from the point added up and turned to
    // face the line. the way back along the line (dir reversed) when none are near or they give no clear way
    public static Vector2 SurfaceNormal(Vector2 world, Vector2 dir, int level)
    {
        Ensure();
        Vector2 back = dir.sqrMagnitude > 1e-8f ? -dir.normalized : Vector2.up;
        if (_owner == null) return back;
        const int Reach = 3;
        int cx = PixelX(world.x), cy = PixelY(world.y);
        Vector2 away = Vector2.zero;
        for (int y = -Reach; y <= Reach; y++)
            for (int x = -Reach; x <= Reach; x++)
            {
                if (x * x + y * y > Reach * Reach || !Stops(cx + x, cy + y, 0, level)) continue;
                away -= PixelCentre(cx + x, cy + y) - world;
            }
        if (away.sqrMagnitude < 1e-8f) return back;
        Vector2 n = away.normalized;
        return Vector2.Dot(n, back) > 0.05f ? n : back;
    }

    // whether a pixel next to a point stops a line on this ground (where a ricochet puts the arrow back)
    public static bool StopsAt(Vector2 world, int level)
    {
        Ensure();
        return _owner != null && Stops(PixelX(world.x), PixelY(world.y), 0, level);
    }

    // whether a straight line from a to b, starting on this ground (level), runs into something, and where
    public static bool Blocked(Vector2 a, Vector2 b, int level, out Vector2 at) => Blocked(a, b, OwnCell(a), level, out at);

    public static bool Blocked(Vector2 a, Vector2 b, int skip, int level, out Vector2 at)
    {
        at = b;
        Vector2 d = b - a;
        float dist = d.magnitude;
        if (dist < 1e-5f) return false;
        float clear = Clear(a, b, skip, level);
        if (clear >= dist - 1e-5f) return false;
        at = a + d / dist * clear;
        return true;
    }

#if UNITY_EDITOR
    // for the F8 readout: what the grid holds at a point
    public static string Describe(Vector2 world)
    {
        Ensure();
        if (_owner == null) return "no sight grid (no tiles)";
        int x = PixelX(world.x), y = PixelY(world.y);
        if (!Inside(x, y)) return "outside the sight grid";
        int i = y * _w + x;
        int id = _owner[i];
        return $"grid {_w}x{_h} px, version {_version}; here: obstacle {id}{(id != 0 && _highOf[id] ? " (on high ground)" : "")}, raised ground {_raised[i]}, decoration tier {_upper[i]}";
    }
#endif
}
