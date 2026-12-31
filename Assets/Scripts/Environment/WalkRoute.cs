using System.Collections.Generic;
using UnityEngine;

// the shortest way over the ground for the Iris, to a plant or home, cutting corners (Tommy, 2026-12-31: "she should be able to cut
// corners, for smart pathing"; from the middle of a tile to the middle of the next before). it is looked for on points a quarter of a
// tile apart and then pulled straight, so she walks in any direction. she keeps her feet on firm ground by the drawn shapes of the
// obstacles and cliffs (LightMask.StopsWalker), and a way close past another plant counts as longer, the nearer the more, so she keeps
// clear of it where there is room and squeezes past where there isn't (the numbers are Claude's)
public static class WalkRoute
{
    // her feet under her middle, and how far they reach to each side, in tiles, as her sheets are drawn
    public const float FeetDown = 0.4f, FeetAside = 0.35f;
    // a tile's middle this much under hers has to be open too, or she would stand in front of an obstacle covering it
    private const float BodyDown = 0.1f;
    // points a tile, and how far apart a straight line is looked at, in tiles
    private const int Points = 4;
    private const float Look = 0.125f;
    // how near a plant counts, in tiles from the middle of its tile, and how many times longer the way is right on it
    private const float NearPlant = 0.5f, OnPlant = 6f;
    private const float Shut = float.PositiveInfinity;

    private static Vector2 _middle;
    private static int _level;
    private static Tile _own, _goal;

    private static readonly Dictionary<Vector2Int, float> _worth = new Dictionary<Vector2Int, float>();
    private static readonly Dictionary<Vector2Int, float> _far = new Dictionary<Vector2Int, float>();
    private static readonly Dictionary<Vector2Int, Vector2Int> _before = new Dictionary<Vector2Int, Vector2Int>();
    private static readonly List<Vector2> _way = new List<Vector2>();
    private static readonly List<float> _wayFar = new List<float>();
    // the points still to go on from, the nearest first (a binary heap)
    private static readonly List<KeyValuePair<float, Vector2Int>> _heap = new List<KeyValuePair<float, Vector2Int>>();

    // the way from a place on the ground to the middle of the goal, or to that far from it for a plant to stand beside. ground: the tile
    // she stands on there. own: her own tile, which stays taken while she is away but has nothing on it. false when there is none
    public static bool Find(Vector2 from, Tile ground, Tile goal, float beside, Tile own, List<Vector2> points)
    {
        points.Clear();
        if (ground == null || goal == null) return false;
        Set(ground, goal, own);
        Vector2 end = goal.transform.position;
        if (!Search(from, end, beside > 0f, out Vector2Int last)) return false;

        _way.Clear();
        _wayFar.Clear();
        for (Vector2Int at = last; ; at = _before[at])
        {
            _way.Add(PlaceOf(at));
            _wayFar.Add(_far[at]);
            if (_before[at] == at) break;
        }
        _way.Add(from);
        _wayFar.Add(0f);
        _way.Reverse();
        _wayFar.Reverse();

        // pulled straight: from each point on to the farthest one there is a line to that is no longer than the way between them
        for (int i = 0; i < _way.Count - 1;)
        {
            int next = i + 1;
            for (int j = _way.Count - 1; j > next; j--)
                if (Length(_way[i], _way[j]) <= _wayFar[j] - _wayFar[i] + 0.02f) next = j;
            points.Add(_way[next]);
            i = next;
        }
        if (beside > 0f)
        {
            Vector2 side = (points.Count > 1 ? points[points.Count - 2] : from) - end;
            Vector2 near = points[points.Count - 1] - end;
            if (near.sqrMagnitude > 0.0001f && Vector2.Dot(side, near) <= 0f) side = near;
            points[points.Count - 1] = side.sqrMagnitude > 0.0001f ? end + side.normalized * beside : end;
        }
        return true;
    }

    // how long a way found before is by now: something put down on it or taken off it changes that
    public static float Length(Vector2 from, List<Vector2> points, Tile ground, Tile goal, Tile own)
    {
        if (ground == null) return 0f;
        Set(ground, goal, own);
        float length = 0f;
        foreach (Vector2 to in points)
        {
            length += Mathf.Min(Length(from, to), 1000f);
            from = to;
        }
        return length;
    }

    private static void Set(Tile ground, Tile goal, Tile own)
    {
        _middle = ground.transform.position;
        _level = GroundWalk.LevelOf(ground);
        _goal = goal;
        _own = own;
    }

    private static Vector2 PlaceOf(Vector2Int point) => _middle + (Vector2)point / Points;

    private static bool Search(Vector2 from, Vector2 end, bool beside, out Vector2Int last)
    {
        _worth.Clear();
        _far.Clear();
        _before.Clear();
        _heap.Clear();
        last = default;
        // the nearest firm point to begin with
        Vector2Int here = Vector2Int.RoundToInt((from - _middle) * Points), first = here;
        float least = float.MaxValue;
        for (int x = -Points; x <= Points; x++)
            for (int y = -Points; y <= Points; y++)
            {
                Vector2Int at = here + new Vector2Int(x, y);
                float off = Vector2.Distance(PlaceOf(at), from);
                if (off < least && WorthOf(at) < Shut) { least = off; first = at; }
            }
        if (least == float.MaxValue) return false;
        _far[first] = least;
        _before[first] = first;
        Push(least, first);
        // beside a plant is as good as on its tile
        float enough = beside ? 0.5f + 0.001f : 0.001f;
        while (_heap.Count > 0)
        {
            KeyValuePair<float, Vector2Int> nearest = Pop();
            Vector2Int at = nearest.Value;
            float far = nearest.Key;
            if (far > _far[at]) continue;
            if ((PlaceOf(at) - end).magnitude <= enough) { last = at; return true; }
            float worth = WorthOf(at);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    if (dx == 0 && dy == 0) continue;
                    Vector2Int to = at + new Vector2Int(dx, dy);
                    float there = WorthOf(to);
                    if (there == Shut) continue;
                    if (dx != 0 && dy != 0 && WorthOf(at + new Vector2Int(dx, 0)) == Shut && WorthOf(at + new Vector2Int(0, dy)) == Shut) continue;
                    float next = far + (dx != 0 && dy != 0 ? 1.4142f : 1f) / Points * (worth + there) * 0.5f;
                    if (_far.TryGetValue(to, out float known) && known <= next) continue;
                    _far[to] = next;
                    _before[to] = at;
                    Push(next, to);
                }
        }
        return false;
    }

    private static float WorthOf(Vector2Int point)
    {
        if (!_worth.TryGetValue(point, out float worth)) _worth[point] = worth = Worth(PlaceOf(point));
        return worth;
    }

    // how much a step there counts: 1 on free ground, more close to a plant, Shut where she can't stand
    private static float Worth(Vector2 at)
    {
        Vector2 feet = at + Vector2.down * FeetDown;
        if (GroundWalk.Closed(TileOver(feet), _level) || GroundWalk.Closed(TileOver(at + Vector2.down * BodyDown), _level)) return Shut;
        if (!Firm(feet + Vector2.left * FeetAside) || !Firm(feet + Vector2.right * FeetAside)) return Shut;
        Tile over = TileOver(at);
        if (over == null || over == _own || over == _goal || !GroundWalk.Taken(over)) return 1f;
        float near = 1f - Vector2.Distance(at, over.transform.position) / NearPlant;
        return near > 0f ? 1f + OnPlant * near * near : 1f;
    }

    // whether a foot has ground under it: an obstacle that shows on the sight grid and ground of another height count by what is drawn
    private static bool Firm(Vector2 foot)
    {
        Tile tile = TileOver(foot);
        if (!GroundWalk.Closed(tile, _level)) return true;
        if (tile == null || tile.tileType == TileType.Water || tile.tileType == TileType.Heat || tile.isHeatSource) return false;
        if (tile.tileType == TileType.Obstacle && !tile.obstacleBlocksSight) return false;
        Vector2Int pixel = LightMask.PixelAt(foot);
        return !LightMask.StopsWalker(pixel.x, pixel.y, _level);
    }

    private static Tile TileOver(Vector2 at)
    {
        Vector2 off = at - _middle;
        Vector2 middle = _middle + new Vector2(Mathf.Floor(off.x + 0.5f), Mathf.Floor(off.y + 0.5f));
        return Tile.allTiles.TryGetValue(Tile.TileKey(middle), out Tile tile) ? tile : null;
    }

    // a straight line, Shut when she can't walk all of it. where she sets out from isn't asked
    private static float Length(Vector2 from, Vector2 to)
    {
        float far = Vector2.Distance(from, to);
        if (far < 0.0001f) return 0f;
        int looks = Mathf.CeilToInt(far / Look);
        float worth = 0f;
        for (int i = 1; i <= looks; i++)
        {
            float here = Worth(Vector2.Lerp(from, to, (i - 0.5f) / looks));
            if (here == Shut) return Shut;
            worth += here;
        }
        return far * worth / looks;
    }

    private static void Push(float far, Vector2Int point)
    {
        _heap.Add(new KeyValuePair<float, Vector2Int>(far, point));
        int i = _heap.Count - 1;
        while (i > 0 && _heap[(i - 1) / 2].Key > _heap[i].Key)
        {
            (_heap[i], _heap[(i - 1) / 2]) = (_heap[(i - 1) / 2], _heap[i]);
            i = (i - 1) / 2;
        }
    }

    private static KeyValuePair<float, Vector2Int> Pop()
    {
        KeyValuePair<float, Vector2Int> top = _heap[0];
        int end = _heap.Count - 1;
        _heap[0] = _heap[end];
        _heap.RemoveAt(end);
        for (int i = 0; ;)
        {
            int least = i;
            for (int k = 2 * i + 1; k <= 2 * i + 2 && k < end; k++)
                if (_heap[k].Key < _heap[least].Key) least = k;
            if (least == i) return top;
            (_heap[i], _heap[least]) = (_heap[least], _heap[i]);
            i = least;
        }
    }
}
