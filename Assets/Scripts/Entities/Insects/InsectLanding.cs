using System.Collections.Generic;
using UnityEngine;

// where an insect thrown off its path may come down, and its way back onto the path (Tommy, 2026-12-04, the saguaro's
// home run; the dandelion's cyclone drops what it carried by the same rule). a valid tile is on the map, isn't water, an
// obstacle or a plant's, and has a way on foot to a waypoint of the insect's path no further along than the one it was
// heading for. once down it walks to the nearest of those waypoints, around whatever it flew over, and goes on along its
// path from there (Insect.ReturnAlong). the cyclone's drop walks instead to the next waypoint along the path from where it
// came down (WalkBack.Onward). the home run's walk takes the nearest waypoint of the whole path, further along included
// (WalkBack.ToNearest, Tommy, 2026-12-11: batting an insect ahead is the player's mistake)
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

    // the valid tile nearest to a point, searched ring by ring out to maxRings tiles away; null when there is none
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
                    if (tile == null || !walk.next.ContainsKey(tile) || !CanLandOn(tile)) continue;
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

    // the ways back onto a path: a search out over the grid from the tiles of every waypoint up to the one the insect
    // was heading for, in tile steps (diagonals only past two open sides, no step through an obstacle or over a cliff
    // edge). every tile reached knows the next tile toward its nearest such waypoint on foot, and which waypoint that is
    public class WalkBack
    {
        public readonly Dictionary<Tile, Tile> next = new Dictionary<Tile, Tile>();
        private readonly Dictionary<Tile, int> _waypoint = new Dictionary<Tile, int>();

        // the search for an insect, on its own path and the waypoint it was heading for; null when it has no path
        public static WalkBack For(Insect insect, Dictionary<(Transform[], int), WalkBack> made)
        {
            Transform[] path = insect.Waypoints;
            if (path == null || path.Length == 0) return null;
            int heading = Mathf.Clamp(insect.currentWaypointIndex, 0, path.Length - 1);
            if (!made.TryGetValue((path, heading), out WalkBack walk)) made[(path, heading)] = walk = To(path, heading);
            return walk;
        }

        // the way to the next waypoint along an insect's path from a landing tile (Tommy, 2026-12-04, the dandelion's
        // cyclone: the next available waypoint, not the nearest): the end of the stretch of its path nearest the tile,
        // or if it can't walk there the first one after it it can, never past the one it was heading for. null when it
        // can walk to none of them. made: the searches already made, one waypoint each
        public static WalkBack Onward(Insect insect, Tile landing, Dictionary<(Transform[], int), WalkBack> made)
        {
            Transform[] path = insect.Waypoints;
            if (path == null || path.Length == 0 || landing == null) return null;
            int heading = Mathf.Clamp(insect.currentWaypointIndex, 0, path.Length - 1);
            for (int i = NextAlong(landing.transform.position, path, heading); i <= heading; i++)
            {
                if (path[i] == null) continue;
                if (!made.TryGetValue((path, i), out WalkBack walk)) made[(path, i)] = walk = Between(path, i, i);
                if (walk.next.ContainsKey(landing)) return walk;
            }
            return null;
        }

        // the waypoint at the end of the stretch of the path nearest a point, the stretches up to the one ending at
        // heading; a point as near two stretches (at the waypoint between them) goes on to the later one
        public static int NextAlong(Vector3 point, Transform[] path, int heading)
        {
            Vector2 at = point;
            int best = 0;
            float bestDistance = path[0] != null ? ((Vector2)path[0].position - at).sqrMagnitude : float.MaxValue;
            for (int i = 1; i <= heading; i++)
            {
                if (path[i - 1] == null || path[i] == null) continue;
                Vector2 a = path[i - 1].position, b = path[i].position, ab = b - a;
                float t = ab.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(at - a, ab) / ab.sqrMagnitude) : 0f;
                float distance = (a + ab * t - at).sqrMagnitude;
                if (distance > bestDistance + 0.0001f) continue;
                bestDistance = Mathf.Min(bestDistance, distance);
                best = i;
            }
            return best;
        }

        public static WalkBack To(Transform[] path, int heading) => Between(path, 0, heading);

        // the search from every waypoint of an insect's path, those past the one it was heading for included (Tommy,
        // 2026-12-11, the saguaro's home run: the insect is smart and makes for the nearest one on foot); null when it has
        // no path. made: the searches already made, this one under the key (path, -1)
        public static WalkBack ToNearest(Insect insect, Dictionary<(Transform[], int), WalkBack> made)
        {
            Transform[] path = insect.Waypoints;
            if (path == null || path.Length == 0) return null;
            if (!made.TryGetValue((path, -1), out WalkBack walk)) made[(path, -1)] = walk = Between(path, 0, path.Length - 1);
            return walk;
        }

        // the search from the tiles of waypoints first to last of a path
        private static WalkBack Between(Transform[] path, int first, int last)
        {
            WalkBack walk = new WalkBack();
            Queue<Tile> open = new Queue<Tile>();
            // the later waypoints first, so a tie goes to the one that sends it back the least
            for (int i = last; i >= first; i--)
            {
                if (path[i] == null) continue;
                Tile tile = Tile.At(path[i].position);
                if (!Walkable(tile) || walk.next.ContainsKey(tile)) continue;
                walk.next[tile] = null;
                walk._waypoint[tile] = i;
                open.Enqueue(tile);
            }
            while (open.Count > 0)
            {
                Tile tile = open.Dequeue();
                Vector3 at = tile.transform.position;
                foreach (Vector2Int step in WalkSteps)
                {
                    Tile near = TileAt(at + new Vector3(step.x, step.y, 0f) * Tile.CellSize);
                    if (near == null || walk.next.ContainsKey(near) || !Walkable(near)) continue;
                    if (step.x != 0 && step.y != 0
                        && (!Walkable(TileAt(at + new Vector3(step.x, 0f, 0f) * Tile.CellSize))
                            || !Walkable(TileAt(at + new Vector3(0f, step.y, 0f) * Tile.CellSize)))) continue;
                    if (WalkBlocked(near.transform.position, at)) continue;
                    walk.next[near] = tile;
                    walk._waypoint[near] = walk._waypoint[tile];
                    open.Enqueue(near);
                }
            }
            return walk;
        }

        // the walk from a landing tile to its search's nearest waypoint: the search's tiles, then the waypoint, with every corner
        // it can see past cut (each leg a straight walk that hits nothing)
        public List<Vector3> RouteFrom(Tile landing, Transform[] path, float z, out int waypoint)
        {
            waypoint = _waypoint[landing];
            List<Vector3> steps = new List<Vector3>();
            for (Tile tile = next[landing]; tile != null; tile = next[tile])
                steps.Add(new Vector3(tile.transform.position.x, tile.transform.position.y, z));
            Vector3 end = path[waypoint].position;
            steps.Add(new Vector3(end.x, end.y, z));

            List<Vector3> route = new List<Vector3>();
            Vector3 at = landing.transform.position;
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
