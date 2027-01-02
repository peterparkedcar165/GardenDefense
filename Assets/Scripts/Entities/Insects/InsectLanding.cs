using System.Collections.Generic;
using UnityEngine;

// where an insect thrown off its path may come down, and its way back onto the path (Tommy, 2026-12-04, the saguaro's
// home run; the dandelion's cyclone drops what it carried by the same rule). a valid tile is on the map, isn't water, an
// obstacle or a plant's, and has a way on foot to a waypoint of the insect's path. once down it goes on from the path tile it is on,
// further along than where it was heading included (Tommy, 2026-12-11: batting an insect ahead is the player's mistake), or from the
// nearest one on foot (ToRoad, Tommy, 2026-12-29), like one that was pushed or fell out of the air; what the cyclone drops too since
// 2027-01-02. an insect pushed over an obstacle or a cliff while it is higher than they are (Tommy, 2026-12-28)
// comes down by the same rule when it would land on one (OffBlockers)
public static class InsectLanding
{
    public static bool CanLandOn(Tile tile)
    {
        if (tile == null || tile.isOccupied) return false;
        Vector3 to = tile.transform.position;
        Bounds map = CameraFit.MapBounds;
        if (map.size.sqrMagnitude > 0f && !map.Contains(new Vector3(to.x, to.y, map.center.z))) return false;
        return Physics2D.OverlapCircle(to, 0.3f, Blockers) == null;
    }

    // ground an insect can walk on: not an obstacle and not water (it would drown)
    public static bool Walkable(Tile tile) =>
        tile != null && tile.tileType != TileType.Obstacle && tile.tileType != TileType.Water && tile.tileType != TileType.WaterPotted;

    public static Tile TileAt(Vector3 point) => Tile.allTiles.TryGetValue(Tile.TileKey(point), out Tile tile) ? tile : null;

    // a straight walk from a to b would hit an obstacle or a cliff edge (an insect's body counted)
    public static bool WalkBlocked(Vector3 a, Vector3 b)
    {
        Vector2 step = b - a;
        float length = step.magnitude;
        return length > 0.0001f && Physics2D.CircleCast(a, 0.15f, step / length, length, Blockers).collider != null;
    }

    private static int _blockers = -1;
    private static int Blockers => _blockers != -1 ? _blockers : (_blockers = LayerMask.GetMask("Obstacle"));

    // how far off the nearest valid tile may be for one coming down on something
    private const int LandingRings = 8;
    // the searches made for insects coming down, kept a second so those pushed over together share them
    private static readonly Dictionary<(Transform[], int), WalkBack> _recent = new Dictionary<(Transform[], int), WalkBack>();
    private static float _recentSince;

    // where an insect coming down where it is now should land instead: null when it can stand there (or falls into water).
    // on an obstacle or a cliff's edge, or on ground it couldn't walk back from (up on a cliff no road leads over), the
    // nearest valid tile. a flyer needs no way back, it flies again
    public static Tile OffBlockers(Insect insect)
    {
        Vector3 at = insect.transform.position;
        Tile under = Tile.At(at);
        if (under == null) return null;
        if (Time.time - _recentSince > 1f || Time.time < _recentSince)
        {
            _recent.Clear();
            _recentSince = Time.time;
        }
        WalkBack walk = insect is FlyingInsect ? null : WalkBack.ToNearest(insect, _recent);
        if (Physics2D.OverlapCircle(at, 0.15f, Blockers) == null
            && (walk == null || !Walkable(under) || walk.next.ContainsKey(under))) return null;
        return NearestLanding(at, walk, LandingRings);
    }

    // the search out from every path tile, kept a second as the others are
    private static WalkBack _toRoads;
    private static PathManager _toRoadsFor;
    private static float _toRoadsSince;

    private static WalkBack ToRoads()
    {
        if (_toRoads != null && _toRoadsFor == PathManager.instance && Time.time - _toRoadsSince <= 1f && Time.time >= _toRoadsSince) return _toRoads;
        _toRoadsFor = PathManager.instance;
        _toRoadsSince = Time.time;
        return _toRoads = WalkBack.ToTiles(RoadTiles.All);
    }

    // where an insect that was knocked about goes on (Tommy, 2026-12-29: "if the insect is knocked onto a non-path tile, it looks for
    // the nearest path tile, otherwise, looks for the next waypoint"): the stretch of road over the path tile it is on, with no route,
    // or over the nearest path tile, with the route there: on foot around what stands between, straight there in the air. false when
    // it finds none
    public static bool ToRoad(Insect insect, out RoadTiles.Stretch stretch, out List<Vector3> route)
    {
        route = null;
        Vector3 at = insect.transform.position;
        Tile under = Tile.At(at);
        if (RoadTiles.Over(under, insect, out stretch)) return true;
        if (insect.isFlying)
        {
            Tile near = RoadTiles.Nearest(at);
            if (!RoadTiles.Over(near, insect, out stretch)) return false;
            route = new List<Vector3> { On(near, at.z) };
            return true;
        }
        if (under == null) return false;
        WalkBack walk = ToRoads();
        // at the edge of a tile it can't stand on: from the nearest one beside it that it can step to
        Tile start = walk.next.ContainsKey(under) ? under : Beside(at, under, walk);
        if (start == null) return false;
        Tile road = start;
        while (walk.next[road] != null) road = walk.next[road];
        if (!RoadTiles.Over(road, insect, out stretch)) return false;
        route = walk.Route(start, at, On(road, at.z));
        if (start != under) route.Insert(0, On(start, at.z));
        return true;
    }

    private static Vector3 On(Tile tile, float z) => new Vector3(tile.transform.position.x, tile.transform.position.y, z);

    private static Tile Beside(Vector3 at, Tile under, WalkBack walk)
    {
        Tile best = null;
        float bestDistance = float.MaxValue;
        foreach (Vector2Int step in WalkSteps)
        {
            Tile tile = TileAt(under.transform.position + new Vector3(step.x, step.y, 0f) * Tile.CellSize);
            if (tile == null || !walk.next.ContainsKey(tile) || WalkBlocked(at, tile.transform.position)) continue;
            float distance = ((Vector2)(tile.transform.position - at)).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = tile;
        }
        return best;
    }

    // the way on foot from one spot to another, around what stands between; null when there is none
    public static List<Vector3> WayRound(Vector3 from, Vector3 to)
    {
        Tile start = Tile.At(from), goal = Tile.At(to);
        if (start == null || goal == null || start == goal || !Walkable(goal)) return null;
        WalkBack walk = WalkBack.ToSpot(goal, start);
        return walk.next.ContainsKey(start) ? walk.Route(start, from, new Vector3(to.x, to.y, from.z)) : null;
    }

    // the valid tile nearest to a point, searched ring by ring out to maxRings tiles away; null when there is none. walk: the
    // way back it needs from there, none when null
    public static Tile NearestLanding(Vector3 point, WalkBack walk, int maxRings)
    {
        Tile centre = Tile.At(point);
        if (centre == null) return null;
        Vector3 at = centre.transform.position;
        for (int ring = 0; ring <= maxRings; ring++)
        {
            Tile best = null;
            float bestDistance = float.MaxValue;
            for (int x = -ring; x <= ring; x++)
                for (int y = -ring; y <= ring; y++)
                {
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) != ring) continue;
                    Tile tile = TileAt(at + new Vector3(x, y, 0f) * Tile.CellSize);
                    if (tile == null || !(walk != null ? walk.next.ContainsKey(tile) : Walkable(tile)) || !CanLandOn(tile)) continue;
                    float distance = (tile.transform.position - point).sqrMagnitude;
                    if (distance >= bestDistance) continue;
                    bestDistance = distance;
                    best = tile;
                }
            if (best != null) return best;
        }
        return null;
    }

    private static readonly Vector2Int[] WalkSteps =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    // the ways back onto a path: a search out over the grid from the tiles of its waypoints or of the road, in tile steps (diagonals
    // only past two open sides, no step through an obstacle or over a cliff edge). every tile reached knows the next tile toward the
    // nearest of them on foot
    public class WalkBack
    {
        public readonly Dictionary<Tile, Tile> next = new Dictionary<Tile, Tile>();

        // the search from every waypoint of an insect's path, those past the one it was heading for included, for whether it has
        // a way back from a tile at all (the saguaro's home run, the cyclone's drop, OffBlockers); null when it has no path. made: the
        // searches already made, this one under the key (path, -1)
        public static WalkBack ToNearest(Insect insect, Dictionary<(Transform[], int), WalkBack> made)
        {
            Transform[] path = insect.Waypoints;
            if (path == null || path.Length == 0) return null;
            if (!made.TryGetValue((path, -1), out WalkBack walk)) made[(path, -1)] = walk = ToWaypoints(path);
            return walk;
        }

        private static WalkBack ToWaypoints(Transform[] path)
        {
            List<Tile> goals = new List<Tile>();
            foreach (Transform waypoint in path)
            {
                Tile tile = waypoint != null ? Tile.At(waypoint.position) : null;
                if (Walkable(tile)) goals.Add(tile);
            }
            return ToTiles(goals);
        }

        // the search from every one of these tiles
        public static WalkBack ToTiles(IEnumerable<Tile> goals)
        {
            WalkBack walk = new WalkBack();
            Queue<Tile> open = new Queue<Tile>();
            foreach (Tile goal in goals)
            {
                if (goal == null || walk.next.ContainsKey(goal)) continue;
                walk.next[goal] = null;
                open.Enqueue(goal);
            }
            walk.Spread(open, null);
            return walk;
        }

        // the search from one tile, done once it has reached another
        public static WalkBack ToSpot(Tile goal, Tile start)
        {
            WalkBack walk = new WalkBack();
            Queue<Tile> open = new Queue<Tile>();
            walk.next[goal] = null;
            open.Enqueue(goal);
            walk.Spread(open, start);
            return walk;
        }

        // out over the grid from the tiles in open, to the end or until it reaches a tile
        private void Spread(Queue<Tile> open, Tile until)
        {
            while (open.Count > 0)
            {
                Tile tile = open.Dequeue();
                if (tile == until) return;
                Vector3 at = tile.transform.position;
                foreach (Vector2Int step in WalkSteps)
                {
                    Tile near = TileAt(at + new Vector3(step.x, step.y, 0f) * Tile.CellSize);
                    if (near == null || next.ContainsKey(near) || !Walkable(near)) continue;
                    if (step.x != 0 && step.y != 0
                        && (!Walkable(TileAt(at + new Vector3(step.x, 0f, 0f) * Tile.CellSize))
                            || !Walkable(TileAt(at + new Vector3(0f, step.y, 0f) * Tile.CellSize)))) continue;
                    if (WalkBlocked(near.transform.position, at)) continue;
                    next[near] = tile;
                    open.Enqueue(near);
                }
            }
        }

        // the walk from a spot on a tile the search reached, along its tiles and on to the end, its corners cut
        public List<Vector3> Route(Tile start, Vector3 from, Vector3 end)
        {
            List<Vector3> steps = new List<Vector3>();
            for (Tile tile = next[start]; tile != null; tile = next[tile])
                steps.Add(new Vector3(tile.transform.position.x, tile.transform.position.y, end.z));
            steps.Add(end);

            List<Vector3> route = new List<Vector3>();
            Vector3 at = from;
            int i = 0;
            while (i < steps.Count)
            {
                int far = i;
                for (int j = steps.Count - 1; j > i; j--)
                    if (!WalkBlocked(at, steps[j])) { far = j; break; }
                route.Add(steps[far]);
                at = steps[far];
                i = far + 1;
            }
            return route;
        }
    }
}
