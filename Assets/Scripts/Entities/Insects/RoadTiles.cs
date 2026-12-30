using System.Collections.Generic;
using UnityEngine;

// which way the road goes on every path tile: the waypoint before it and the next one, on each road that runs over it (Tommy,
// 2026-12-29: "each path tile should find its "previous" and "next" waypoint, this allows for an insect that is knocked onto a far
// path tile to properly find its new waypoint"). a road is an entrance's lead in and then the shared path, as SpawnManager builds it.
// worked out once a level, the first time an insect needs it
public static class RoadTiles
{
    public struct Road
    {
        public Transform[] waypoints;
        public Vector3 start;
    }

    // a stretch of a road over a tile: next is the waypoint it leads to, the one before it is next - 1 (the spawn point before the first)
    public struct Stretch
    {
        public Road road;
        public int next;
    }

    // a stretch runs over a tile when it passes this near its middle, in tiles (Claude's number). a path tile with none that near goes
    // by the nearest one
    private const float Near = 0.75f;
    // two stretches as near as this to each other's distance are as near, so the corner between them belongs to the later one
    private const float Same = 0.05f;

    private static readonly Dictionary<Tile, List<Stretch>> _over = new Dictionary<Tile, List<Stretch>>();
    private static PathManager _madeFor;

    public static List<Road> Roads()
    {
        List<Road> roads = new List<Road>();
        Transform[] main = PathManager.instance != null && PathManager.instance.waypoints != null ? PathManager.instance.waypoints : new Transform[0];
        foreach (SpawnManager spawner in Object.FindObjectsByType<SpawnManager>(FindObjectsSortMode.None))
        {
            if (spawner.spawnEntries == null) continue;
            foreach (SpawnEntry entry in spawner.spawnEntries)
            {
                if (entry == null || entry.spawnPoint == null) continue;
                Transform[] lead = entry.leadInWaypoints ?? new Transform[0];
                Transform[] full = new Transform[lead.Length + main.Length];
                lead.CopyTo(full, 0);
                main.CopyTo(full, lead.Length);
                Vector3 start = entry.spawnPoint.position;
                roads.Add(new Road { waypoints = full, start = new Vector3(start.x, start.y, 0f) });
            }
        }
        return roads;
    }

    public static bool SameRoad(Transform[] a, Transform[] b)
    {
        if (a == b) return true;
        if (a == null || b == null || a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    private static void Make()
    {
        if (_madeFor != null && _madeFor == PathManager.instance) return;
        _madeFor = PathManager.instance;
        _over.Clear();
        List<Road> roads = Roads();
        if (roads.Count == 0) return;
        foreach (Tile tile in Tile.allTiles.Values)
            if (tile != null && tile.tileType == TileType.Path) _over[tile] = StretchesOver(tile.transform.position, roads);
    }

    private static List<Stretch> StretchesOver(Vector2 at, List<Road> roads)
    {
        List<Stretch> over = new List<Stretch>();
        Stretch nearest = default;
        float nearestOff = float.MaxValue;
        List<float> off = new List<float>();
        foreach (Road road in roads)
        {
            off.Clear();
            Vector2 from = road.start;
            foreach (Transform waypoint in road.waypoints)
            {
                // a waypoint that is gone is passed over
                if (waypoint == null) { off.Add(float.MaxValue); continue; }
                Vector2 to = waypoint.position, way = to - from;
                float t = way.sqrMagnitude > 0f ? Mathf.Clamp01(Vector2.Dot(at - from, way) / way.sqrMagnitude) : 0f;
                off.Add(Vector2.Distance(at, from + way * t));
                from = to;
            }
            for (int i = 0; i < off.Count; i++)
            {
                if (off[i] < nearestOff)
                {
                    nearestOff = off[i];
                    nearest = new Stretch { road = road, next = i };
                }
                if (off[i] > Near * Tile.CellSize || (i + 1 < off.Count && off[i + 1] <= off[i] + Same)) continue;
                over.Add(new Stretch { road = road, next = i });
            }
        }
        if (over.Count == 0 && nearestOff < float.MaxValue) over.Add(nearest);
        return over;
    }

    // the stretch an insect on this tile goes along: one of its own road before another's, and where its road crosses itself the one
    // nearest to where it was heading. false when the tile isn't a path tile
    public static bool Over(Tile tile, Insect insect, out Stretch found)
    {
        found = default;
        Make();
        if (tile == null || !_over.TryGetValue(tile, out List<Stretch> over)) return false;
        bool any = false, own = false;
        int away = 0;
        foreach (Stretch stretch in over)
        {
            bool its = SameRoad(stretch.road.waypoints, insect.Waypoints);
            int off = Mathf.Abs(stretch.next - insect.currentWaypointIndex);
            if (any && (its == own ? !its || off >= away : !its)) continue;
            any = true;
            own = its;
            away = off;
            found = stretch;
        }
        return any;
    }

    // every path tile a road runs over
    public static IEnumerable<Tile> All
    {
        get
        {
            Make();
            return _over.Keys;
        }
    }

    // the path tile nearest to a point, over anything in between; null when there is none
    public static Tile Nearest(Vector2 at)
    {
        Tile best = null;
        float bestDistance = float.MaxValue;
        foreach (Tile tile in All)
        {
            if (tile == null) continue;
            float distance = ((Vector2)tile.transform.position - at).sqrMagnitude;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = tile;
        }
        return best;
    }
}
