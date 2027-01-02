using System.Collections.Generic;
using UnityEngine;

// the dandelion's cyclone (Tommy, 2026-12-04, his apprentice wizard kit). it forms where the player cast it while he charges
// it, already sweeping insects up and hurting them (Tommy); then, off the path, it goes straight to the nearest point of a
// path, and back along the path from there, towards the entrance, at a constant speed (DandelionData.cycloneSpeed), for its time.
// it doesn't hurt by itself: every half second one lightning bolt strikes one insect in it, picked at random, and chains between all
// the insects caught in it, never to one outside (Tommy, 2027-01-01: "instead of the tornado dealing damage, it will be the
// lightning bolts. they will strike every 0.5 seconds, and they will chain between all the insects caught in the tornado. the
// chains should not target insects outside of the tornado", "only one insect is the main target (chosen absolutely
// randomly)"). Dandelion.StrikeInCyclone deals each hit. it gathers every insect but the heavy ones: each is carried along inside
// it (airborne, an immobilize: flyers grounded); a heavy one is only slowed (Tommy, 2027-01-01, Insect.IsHeavy; only a boss
// was since 2026-12-05), and is struck like the others (proposal).
// when it ends, the ones it carried come down on a valid
// tile by the saguaro's rule and walk on to the next waypoint of their path (InsectLanding).
// numbers not set by Tommy are Claude's (proposal): the charge, the radius, the pull and the slow
public class DandelionCyclone : MonoBehaviour
{
    // how fast a carried insect circles inside it, radians a second, how far from the middle, and how high a walking one
    // is lifted (under the height a fall hurts from: Insect.ApplyGravity, 3 a second)
    private const float OrbitSpeed = 5f;
    // a caught insect is drawn in from where it was, spiralling to its circle at this many units a second, never snapped
    // there (Tommy, 2026-12-04: a smooth displacement). its turn slows the further out it is, so it never whips round
    private const float SuckSpeed = 2f;
    private const float OrbitRadius = 0.45f;
    private const float CarryLift = 0.4f;
    private const float LiftSpeed = 3f;
    // the pull lets go this close to the middle
    private const float MinPullDistance = 0.3f;
    // how long the effects it puts on last, refreshed every frame an insect is in it
    private const float HoldTime = 0.25f;
    // a dropped insect's short hop to its landing tile, and how far round it the tile may be
    private const float DropTime = 0.35f;
    private const int LandingRings = 4;

    private Dandelion source;
    private List<Vector3> route;
    private int routeStep;
    private float chargeTime, chargeLeft, travelLeft, speed, radius, tickInterval, tickTimer, slowness, pullSpeed;
    // how long what it carried is stunned once down (DandelionData.cycloneDropStun)
    private float dropStun = 1f;
    // how big its funnel is drawn, 1.35 with plant growth 10.1 Hurricane (Tommy, 2026-12-05: 35% bigger and 50% longer, its
    // reach and time come in already grown, Dandelion.CycloneSize); his first Hurricane carried medium insects and pulled
    // heavy ones, then for a moment pulled bosses in
    private float scale = 1f;
    // plant growth 10.2 Elemental Vortex (Tommy, 2026-12-05): the first Windshear that goes off on an insect inside it gives
    // it the element that Windshear used up, for the rest of its life: its bolts are that element (still Magic, same
    // numbers), so they put that element's primer on every insect they hit (each primer's own internal cooldown), and a Wind
    // touch too, so it goes on setting off Windshear, and it's tinted that element's colour
    private bool elementalVortex;
    private ElementalType? vortexElement;
    private Color vortexTint = Color.white;
    private Vector3 chargeFrom;

    private readonly List<Insect> carried = new List<Insect>();
    // each carried insect's place round the middle: how far out (in the funnel's rings) and at what angle
    private readonly Dictionary<Insect, Vector2> orbit = new Dictionary<Insect, Vector2>();
    private readonly List<Insect> insectSnapshot = new List<Insect>();
    // every insect in it this frame, carried or slowed: who the lightning can hit
    private readonly List<Insect> inside = new List<Insect>();

    // the strike that runs: who it was on its way to already, who it is on its way to now and how long until it is there, how
    // many jumps it made and where the last one ended, in game pixels in the world
    private readonly HashSet<Insect> reached = new HashSet<Insect>();
    private Insect bound;
    private bool striking;
    private float jumpLeft, jumpTime;
    private int jumps;
    private Vector2 boltEnd;
    // a strike is always over before the next one: this long at most for all its jumps, and this long for one
    private const float StrikeTime = 0.4f, LongestJump = 0.05f;
    private ParticleSystem funnel;
    private bool ended;

    // the way back to an entrance from the nearest point of a path within reach of `from`: that point, then the path's
    // points back to where insects come in. null when no path comes within reach. where two entrances share the road, it
    // takes the one with the shorter way back (proposal)
    public static List<Vector3> RouteBackFrom(Vector3 from, float reach, List<List<Vector3>> paths = null)
    {
        List<Vector3> best = null;
        float bestDistance = float.MaxValue, bestWayBack = float.MaxValue;
        foreach (List<Vector3> path in paths ?? Paths())
        {
            for (int i = 0; i + 1 < path.Count; i++)
            {
                Vector3 point = ClosestOnSegment(from, path[i], path[i + 1]);
                float distance = Vector2.Distance(from, point);
                if (distance > reach) continue;
                float wayBack = Vector2.Distance(point, path[i]);
                for (int k = i; k > 0; k--) wayBack += Vector2.Distance(path[k], path[k - 1]);
                bool nearer = distance < bestDistance - 0.05f;
                bool tied = !nearer && distance <= bestDistance + 0.05f;
                if (!nearer && !(tied && wayBack < bestWayBack)) continue;
                bestDistance = Mathf.Min(bestDistance, distance);
                bestWayBack = wayBack;
                best = new List<Vector3> { point };
                for (int k = i; k >= 0; k--) best.Add(path[k]);
            }
        }
        return best;
    }

    // the whole way of a cyclone formed at `at`: that spot, then straight to the nearest point of a path (however far), then
    // back along it to the entrance; the spot alone with no path on the map. paths: Paths(), if already made
    public static List<Vector3> WayFrom(Vector3 at, List<List<Vector3>> paths = null)
    {
        List<Vector3> way = new List<Vector3> { Flat(at) };
        List<Vector3> back = RouteBackFrom(at, float.PositiveInfinity, paths);
        if (back != null) way.AddRange(back);
        return OnMap(way);
    }

    // the way cut where it leaves the map (Tommy, 2026-12-06: it stops moving once it reaches the spawn point): the spawn
    // points sit off the map's edge, so it stops where its road comes onto the map and waits there, in sight, as insects
    // walk in. a way that starts off the map is left as it is
    private static List<Vector3> OnMap(List<Vector3> way)
    {
        Bounds map = CameraFit.MapBounds;
        if (map.size.sqrMagnitude <= 0f || way.Count == 0 || !OnMap(map, way[0])) return way;
        for (int i = 1; i < way.Count; i++)
        {
            if (OnMap(map, way[i])) continue;
            List<Vector3> cut = way.GetRange(0, i);
            cut.Add(MapEdge(map, way[i - 1], way[i]));
            return cut;
        }
        return way;
    }

    private static bool OnMap(Bounds map, Vector3 point) =>
        point.x >= map.min.x && point.x <= map.max.x && point.y >= map.min.y && point.y <= map.max.y;

    // where a stretch from a point on the map to one off it crosses the map's edge
    private static Vector3 MapEdge(Bounds map, Vector3 a, Vector3 b)
    {
        Vector2 d = b - a;
        float t = 1f;
        if (d.x > 0f) t = Mathf.Min(t, (map.max.x - a.x) / d.x);
        else if (d.x < 0f) t = Mathf.Min(t, (map.min.x - a.x) / d.x);
        if (d.y > 0f) t = Mathf.Min(t, (map.max.y - a.y) / d.y);
        else if (d.y < 0f) t = Mathf.Min(t, (map.min.y - a.y) / d.y);
        return a + (Vector3)(d * Mathf.Clamp01(t));
    }

    // how far a point is from a road: its spawn point (when it has one), then its waypoints
    private static float DistanceToRoad(Vector3 point, Vector3? start, Transform[] path)
    {
        float best = float.MaxValue;
        Vector3? last = start;
        foreach (Transform waypoint in path)
        {
            if (waypoint == null) continue;
            Vector3 at = Flat(waypoint.position);
            best = Mathf.Min(best, last.HasValue ? Vector2.Distance(point, ClosestOnSegment(point, last.Value, at)) : Vector2.Distance(point, at));
            last = at;
        }
        if (last.HasValue && best == float.MaxValue) best = Vector2.Distance(point, last.Value);
        return best;
    }

    // how many waypoints a road has before the shared path, -1 when it doesn't end with the shared path (a tunnel's)
    private static int LeadLength(Transform[] path, Transform[] main)
    {
        int lead = path.Length - main.Length;
        if (lead < 0) return -1;
        for (int i = 0; i < main.Length; i++) if (path[lead + i] != main[i]) return -1;
        return lead;
    }

    // what it set down goes on along the road it's on now (Tommy, 2026-12-06: on a map with two entrances, an insect from
    // the first carried onto the second's road walks the second road from there, not back to its own): when another road
    // is clearly nearer to where the cyclone is than its own, it takes that road, heading no further along than it was (the
    // same waypoint of the shared path, or where the new road joins it if it hadn't got that far). on the shared path both
    // roads are as near, so it keeps its own
    private static void TakeRoadHere(Insect insect, Vector3 here, List<RoadTiles.Road> roads)
    {
        Transform[] own = insect.Waypoints;
        Transform[] main = PathManager.instance != null ? PathManager.instance.waypoints : null;
        if (own == null || own.Length == 0 || main == null || roads.Count < 2) return;
        int ownLead = LeadLength(own, main);
        if (ownLead < 0) return;
        Vector3? ownStart = null;
        foreach (RoadTiles.Road road in roads)
            if (RoadTiles.SameRoad(road.waypoints, own)) { ownStart = road.start; break; }
        float ownDistance = DistanceToRoad(here, ownStart, own);
        RoadTiles.Road? best = null;
        float bestDistance = ownDistance - 0.05f;
        foreach (RoadTiles.Road road in roads)
        {
            if (RoadTiles.SameRoad(road.waypoints, own)) continue;
            float distance = DistanceToRoad(here, road.start, road.waypoints);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = road;
        }
        if (!best.HasValue) return;
        Transform[] taken = best.Value.waypoints;
        int lead = LeadLength(taken, main);
        int heading = insect.currentWaypointIndex >= ownLead ? lead + (insect.currentWaypointIndex - ownLead) : lead;
        heading = Mathf.Clamp(heading, 0, taken.Length - 1);
        insect.RerouteTo(taken, best.Value.start);
        // a flyer goes straight on to the next waypoint along its new road; a walker's landing finds its way (End)
        insect.currentWaypointIndex = insect.isFlying
            ? InsectLanding.WalkBack.NextAlong(insect.transform.position, taken, heading)
            : heading;
    }

    // the first `length` of a way, cut where it runs out (the stretch a cyclone covers in its time)
    public static List<Vector3> Trim(List<Vector3> way, float length)
    {
        List<Vector3> cut = new List<Vector3>();
        if (way == null || way.Count == 0) return cut;
        cut.Add(way[0]);
        for (int i = 0; i + 1 < way.Count && length > 0f; i++)
        {
            float stretch = Vector2.Distance(way[i], way[i + 1]);
            if (stretch <= length)
            {
                cut.Add(way[i + 1]);
                length -= stretch;
            }
            else
            {
                cut.Add(way[i] + (way[i + 1] - way[i]) / stretch * length);
                length = 0f;
            }
        }
        return cut;
    }

    // every way in: an entrance, its lead in, then the shared path (SpawnManager); the shared path alone if there are none
    public static List<List<Vector3>> Paths()
    {
        List<List<Vector3>> paths = new List<List<Vector3>>();
        Transform[] main = PathManager.instance != null ? PathManager.instance.waypoints : null;
        foreach (SpawnManager spawner in FindObjectsByType<SpawnManager>(FindObjectsSortMode.None))
        {
            if (spawner.spawnEntries == null) continue;
            foreach (SpawnEntry entry in spawner.spawnEntries)
            {
                if (entry == null || entry.spawnPoint == null) continue;
                List<Vector3> path = new List<Vector3> { Flat(entry.spawnPoint.position) };
                AddPoints(path, entry.leadInWaypoints);
                AddPoints(path, main);
                if (path.Count > 1) paths.Add(path);
            }
        }
        if (paths.Count == 0 && main != null)
        {
            List<Vector3> path = new List<Vector3>();
            AddPoints(path, main);
            if (path.Count > 1) paths.Add(path);
        }
        return paths;
    }

    private static void AddPoints(List<Vector3> path, Transform[] points)
    {
        if (points == null) return;
        foreach (Transform point in points)
            if (point != null) path.Add(Flat(point.position));
    }

    private static Vector3 Flat(Vector3 point) => new Vector3(point.x, point.y, 0f);

    private static Vector3 ClosestOnSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector2 ab = b - a;
        float lengthSq = ab.sqrMagnitude;
        if (lengthSq < 0.0001f) return a;
        float t = Mathf.Clamp01(Vector2.Dot((Vector2)(point - a), ab) / lengthSq);
        return a + (Vector3)(ab * t);
    }

    // a cyclone forming at `at`: its way is from there to the nearest point of a path (however far), then back along it;
    // with no path on the map it stays where it formed
    public static DandelionCyclone Create(Dandelion by, Vector3 at, float chargeTime, float travelTime, float speed,
        float radius, float tickInterval, float slowness, float pullSpeed, float scale = 1f,
        bool elementalVortex = false)
    {
        GameObject made = new GameObject("Dandelion Cyclone");
        DandelionCyclone cyclone = made.AddComponent<DandelionCyclone>();
        cyclone.source = by;
        cyclone.route = WayFrom(at);
        cyclone.chargeTime = Mathf.Max(0.01f, chargeTime);
        cyclone.chargeLeft = cyclone.chargeTime;
        cyclone.travelLeft = travelTime;
        cyclone.speed = speed;
        cyclone.radius = radius;
        cyclone.tickInterval = Mathf.Max(0.05f, tickInterval);
        cyclone.slowness = slowness;
        cyclone.pullSpeed = pullSpeed;
        cyclone.scale = Mathf.Max(0.1f, scale);
        cyclone.elementalVortex = elementalVortex;
        if (elementalVortex) WindPrimer.OnWindshearReaction += cyclone.OnWindshear;
        cyclone.chargeFrom = Flat(at);
        if (by.data is DandelionData d) cyclone.dropStun = d.cycloneDropStun;
        made.transform.position = cyclone.chargeFrom;
        cyclone.BuildFunnel(by.data as DandelionData);
        return cyclone;
    }

    // a Windshear somewhere: the first on an insect inside it gives it that element (Elemental Vortex)
    private void OnWindshear(Insect insect, ElementalType used)
    {
        if (ended || vortexElement.HasValue || insect == null || used == ElementalType.Wind || used == ElementalType.Neutral) return;
        bool isIn = carried.Contains(insect) || (insect.transform.position - transform.position).sqrMagnitude <= radius * radius;
        if (!isIn) return;
        vortexElement = used;
        vortexTint = PlantData.ElementColor(used);
    }

    private void Update()
    {
        ShapeFunnel();
        if (ended) return;
        if (source == null || !source.IsAlive)
        {
            End();
            return;
        }

        // forming: it grows where it was cast, already taking insects in and striking them (Tommy, 2026-12-04)
        if (chargeLeft > 0f)
        {
            chargeLeft -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(chargeLeft / chargeTime);
            transform.position = chargeFrom;
            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, t);
            Sweep();
            return;
        }

        travelLeft -= Time.deltaTime;
        if (travelLeft <= 0f)
        {
            End();
            return;
        }
        Travel(speed * Time.deltaTime);
        Sweep();
    }

    // on along its way back, and it waits at the entrance once there
    private void Travel(float step)
    {
        Vector3 at = transform.position;
        while (step > 0f && routeStep + 1 < route.Count)
        {
            Vector3 next = route[routeStep + 1];
            float left = Vector2.Distance(at, next);
            if (left > step)
            {
                at += (next - at) / left * step;
                step = 0f;
            }
            else
            {
                at = next;
                step -= left;
                routeStep++;
            }
        }
        transform.position = at;
    }

    private void Sweep()
    {
        tickTimer += Time.deltaTime;
        bool tick = tickTimer >= tickInterval;
        if (tick) tickTimer -= tickInterval;
        Vector3 centre = transform.position;
        float radiusSq = radius * radius;

        // one that died, turned friendly, burrowed or was picked up by a carrier is no longer its to hold
        carried.RemoveAll(i => i == null || !i.IsAlive || i.team == Team.Friendly || i.isBurrowed || i.carriedBy != null);
        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.allInsects);
        inside.Clear();
        foreach (Insect insect in insectSnapshot)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed || insect.carriedBy != null) continue;
            bool held = carried.Contains(insect);
            Vector2 apart = insect.transform.position - centre;
            if (!held && apart.sqrMagnitude > radiusSq) continue;

            // every insect but a heavy one is carried
            bool lifted = !insect.IsHeavy;
            if (!held && lifted)
            {
                carried.Add(insect);
                orbit[insect] = Polar(insect.transform.position - centre);
                held = true;
            }
            if (held) Carry(insect, centre);
            else Slow(insect);

            if (insect.IsAlive) inside.Add(insect);
        }
        RunStrike();
        if (tick) Strike();
    }

    // one strike: down on one insect in it, each as likely as the next whatever its size, place or health (Tommy, 2027-01-01),
    // then from each to the nearest one it hasn't hit yet, until every insect in it was hit once. no line of sight, no end to
    // the jumps. none when nothing is in it
    private void Strike()
    {
        if (inside.Count == 0) return;
        reached.Clear();
        jumps = 0;
        jumpTime = Mathf.Min(LongestJump, StrikeTime / inside.Count);
        jumpLeft = 0f;
        striking = true;
        // down from the middle of its top (Claude's pick)
        Vector3 from = transform.position + Vector3.up * (FunnelHeight * scale * transform.localScale.y);
        boltEnd = (Vector2)from * GlowArt.PixelsPerTile;
        source.PlayStrikeSound(from);
        Leap(inside[Random.Range(0, inside.Count)]);
    }

    private void RunStrike()
    {
        if (!striking) return;
        jumpLeft -= Time.deltaTime;
        while (striking && jumpLeft <= 0f) Land();
    }

    // the bolt leaves for this one
    private void Leap(Insect next)
    {
        bound = next;
        reached.Add(next);
        jumpLeft += jumpTime;
        // the lightning of his attack (Tommy), in the element's colour with Elemental Vortex (proposal)
        boltEnd = DandelionBeam.Play(boltEnd, next, jumps, null, vortexTint, jumpTime).Tip;
    }

    // it is there: it hurts, unless that one died, burrowed or left the tornado meanwhile, and goes on from there to the nearest one
    // that is in it now and wasn't hit yet
    private void Land()
    {
        if (bound != null && bound.IsAlive && inside.Contains(bound))
        {
            boltEnd = DandelionBeam.MiddleOf(bound);
            source.StrikeInCyclone(bound, jumps, vortexElement ?? source.elementalType);
        }
        jumps++;
        Insect nearest = null;
        float nearestSq = float.MaxValue;
        foreach (Insect insect in inside)
        {
            if (insect == null || !insect.IsAlive || reached.Contains(insect)) continue;
            float apart = ((Vector2)insect.GetAimPoint() * GlowArt.PixelsPerTile - boltEnd).sqrMagnitude;
            if (apart >= nearestSq) continue;
            nearestSq = apart;
            nearest = insect;
        }
        if (nearest != null) Leap(nearest);
        else striking = false;
    }

    // where an offset from its middle lies on the funnel's rings: how far out and at what angle
    private static Vector2 Polar(Vector3 offset)
    {
        float depth = offset.y / FunnelTilt;
        return new Vector2(Mathf.Sqrt(offset.x * offset.x + depth * depth), Mathf.Atan2(depth, offset.x));
    }

    // inside it, circling its middle, a walking one lifted off the ground
    private void Carry(Insect insect, Vector3 centre)
    {
        Vector2 place = orbit.TryGetValue(insect, out Vector2 p) ? p : Polar(insect.transform.position - centre);
        float ring = Mathf.MoveTowards(place.x, OrbitRadius, SuckSpeed * Time.deltaTime);
        float angle = place.y + OrbitSpeed * OrbitRadius / Mathf.Max(ring, OrbitRadius) * Time.deltaTime;
        orbit[insect] = new Vector2(ring, angle);
        Vector3 at = centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * FunnelTilt, 0f) * ring;
        at.z = insect.transform.position.z;
        insect.transform.position = at;

        VortexLiftEffect lift = insect.GetEffect<VortexLiftEffect>();
        if (lift == null) insect.ApplyEffect(new VortexLiftEffect(insect, HoldTime, source));
        else lift.duration = HoldTime;
        // an immobilize (Tommy, 2026-12-04): a flyer it holds is grounded (FlyingInsect.ApplyEffect) all the while, and for
        // the usual time after it lets go
        GroundedEffect ground = insect.GetEffect<GroundedEffect>();
        float groundFor = HoldTime + FlyingInsect.GroundAfterImmobilize;
        if (ground != null && ground.duration < groundFor) ground.duration = groundFor;

        // walkers, and grounded flyers sinking from their flight height, are held up at the lift height, never falling
        if (insect.isFlying || insect.visual == null) return;
        Vector3 local = insect.visual.localPosition;
        local.y = Mathf.MoveTowards(local.y, 0.4f + CarryLift, LiftSpeed * Time.deltaTime);
        insect.visual.localPosition = local;
        insect.verticalVelocity = 0f;
    }

    private void Slow(Insect insect)
    {
        WindsweptEffect slow = insect.GetEffect<WindsweptEffect>();
        if (slow == null) insect.ApplyEffect(new WindsweptEffect(insect, HoldTime, source, slowness));
        else slow.duration = HoldTime;
    }

    // pulled towards its middle along its own path, so the pull never drags it through anything: only when the middle is
    // behind it (it walks into the middle by itself otherwise)
    // the further from its middle, the weaker the pull (Tommy, 2026-12-04): full at the middle, falling off in a straight
    // line to nothing at its edge (proposal). nothing calls it since 2026-12-05 (it carries every insect but the heavy
    // ones, which it only slows), kept in case a pull comes back
    private void Pull(Insect insect, Vector3 centre)
    {
        Vector3 at = insect.transform.position;
        float distance = Vector2.Distance(at, centre);
        if (distance <= MinPullDistance) return;
        if (insect.Waypoints == null) return;
        Transform heading = insect.GetCurrentWaypoint();
        if (heading == null) return;
        if (Vector2.Dot(centre - at, heading.position - at) >= 0f) return;
        float strength = 1f - Mathf.Clamp01(distance / Mathf.Max(0.01f, radius));
        if (strength <= 0f) return;
        insect.PullBackTowardPreviousWaypoint(pullSpeed * strength);
    }

    // over: what it carried comes down, each on the valid tile nearest it, stays there stunned for a second (Tommy,
    // 2026-12-06: still immobilized for an extra second, not moving right away), then walks on to the next waypoint along
    // its path from there that it can reach (Tommy, 2026-12-04: the next available one, not the nearest), and on from there
    private void End()
    {
        if (ended) return;
        ended = true;
        striking = false;
        Dictionary<(Transform[], int), InsectLanding.WalkBack> walks = new Dictionary<(Transform[], int), InsectLanding.WalkBack>();
        // kept apart from walks: these are keyed by the one waypoint they lead to, walks by the one an insect was heading for
        Dictionary<(Transform[], int), InsectLanding.WalkBack> onward = new Dictionary<(Transform[], int), InsectLanding.WalkBack>();
        List<RoadTiles.Road> roads = carried.Count > 0 ? RoadTiles.Roads() : null;
        Vector3 here = Flat(transform.position);
        foreach (Insect insect in carried)
        {
            if (insect == null || !insect.IsAlive) continue;
            insect.RemoveEffect<VortexLiftEffect>();
            TakeRoadHere(insect, here, roads);
            if (!Drop(insect, walks, onward)) Stun(insect);
        }
        carried.Clear();

        // its wind lets go and the specks finish on their own
        if (funnel != null)
        {
            funnel.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, funnel.main.startLifetime.constantMax + 0.1f);
        }
        else Destroy(gameObject);
    }

    // a walker's hop down to the valid tile nearest it, stunned once there (CycloneDropEffect); false when there's no hop
    // (a flyer, or no path or tile to come down on)
    private bool Drop(Insect insect, Dictionary<(Transform[], int), InsectLanding.WalkBack> walks,
        Dictionary<(Transform[], int), InsectLanding.WalkBack> onward)
    {
        if (insect.isFlying) return false;
        InsectLanding.WalkBack walk = InsectLanding.WalkBack.For(insect, walks);
        if (walk == null) return false;
        Vector3 from = insect.transform.position;
        Tile tile = InsectLanding.NearestLanding(from, walk, LandingRings);
        if (tile == null) return false;
        Vector3 landing = tile.transform.position;
        landing.z = from.z;
        InsectLanding.WalkBack next = InsectLanding.WalkBack.Onward(insect, tile, onward) ?? walk;
        List<Vector3> back = next.RouteFrom(tile, insect.Waypoints, from.z, out int waypoint);
        insect.ApplyEffect(new CycloneDropEffect(insect, source, from, landing, DropTime, back, waypoint, dropStun));
        return true;
    }

    // one with no hop is stunned where it was let go
    private void Stun(Insect insect)
    {
        if (dropStun > 0f) insect.ApplyEffect(new StunEffect(insect, dropStun, 1, source));
    }

    private void OnDestroy()
    {
        // gone without ending (the level unloaded): nothing to set down
        carried.Clear();
        if (elementalVortex) WindPrimer.OnWindshearReaction -= OnWindshear;
    }

    // the beam's wind colours (Tommy, 2026-12-04: like the beam), a speck picks one between them
    private static readonly Color SpeckDark = new Color32(0x6F, 0xCB, 0xD9, 0xFF);
    private static readonly Color SpeckLight = new Color32(0xDE, 0xFA, 0xFE, 0xFF);

    // the funnel's shape (Tommy, 2026-12-04: like a tornado, small at the bottom and larger on top, seen from higher up, a
    // wider foot; proposal numbers): how tall it looks, how wide its foot, how much faster it widens near the top, how fast it
    // spins (radians a second) and how round its rings look from the camera (1 straight down, 0 side on)
    private const float FunnelHeight = 2.2f;
    private const float FunnelFoot = 0.25f;
    private const float FunnelFlare = 1.8f;
    private const float FunnelSpin = 6f;
    private const float FunnelTilt = 0.6f;
    // a speck's size, and how much smaller and fainter it is on the far side of its ring than on the near side
    private static readonly Vector2 SpeckSize = new Vector2(0.035f, 0.07f);
    private const float FarSize = 0.7f, FarAlpha = 0.45f;
    private ParticleSystem.Particle[] specks;

    // the tornado: small dust specks (the anemone vortex's dust material, DandelionData.cycloneDustMaterial) each rising from
    // its foot to its top over its life while it circles the middle, its ring widening faster the higher it goes, from a
    // narrow foot to as wide as its reach at the top (ShapeFunnel places them every frame). in its own space, so it goes
    // along with it
    private void BuildFunnel(DandelionData d)
    {
        Material material = d != null ? d.cycloneDustMaterial : null;
        if (material == null) return;
        funnel = MakeDust("Funnel", material, "Non-Colliders_Air");

        ParticleSystem.MainModule main = funnel.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.5f);
        main.startSpeed = 0f;
        main.startSize = SpeckSize.y;
        // a bigger funnel (Hurricane) gets as many more specks, so it looks as thick
        main.maxParticles = Mathf.CeilToInt(900 * scale);
        ParticleSystem.EmissionModule emission = funnel.emission;
        emission.rateOverTime = 420f * scale;
        // born at the foot; ShapeFunnel moves them from there
        ParticleSystem.ShapeModule shape = funnel.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = funnel.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.4f));
        funnel.Play();
    }

    // every speck where its age puts it: up the funnel by how far through its life it is, round the middle by its own
    // start angle and the spin, out by the funnel's width at that height (a little more or less for each speck)
    private void ShapeFunnel()
    {
        if (funnel == null) return;
        int max = funnel.main.maxParticles;
        if (specks == null || specks.Length < max) specks = new ParticleSystem.Particle[max];
        int count = funnel.GetParticles(specks);
        float foot = FunnelFoot * scale, height = FunnelHeight * scale;
        float top = Mathf.Max(foot, radius);
        for (int i = 0; i < count; i++)
        {
            float life = Mathf.Max(0.01f, specks[i].startLifetime);
            float age = life - specks[i].remainingLifetime;
            float t = Mathf.Clamp01(age / life);
            uint seed = specks[i].randomSeed;
            float phase = (seed % 6283u) / 1000f;
            float spread = 0.85f + 0.3f * ((seed / 6283u) % 1000u) / 1000f;
            float ring = (foot + (top - foot) * Mathf.Pow(t, FunnelFlare)) * spread;
            float angle = phase + age * FunnelSpin;
            float sin = Mathf.Sin(angle);
            // the far side of a ring (up the screen) further from the camera, so the near side draws over it
            specks[i].position = new Vector3(Mathf.Cos(angle) * ring, t * height + sin * ring * FunnelTilt, sin * ring);
            float near = 0.5f - 0.5f * sin;
            float shade = ((seed / 6283000u) % 1000u) / 1000f;
            Color32 colour = Color.Lerp(SpeckDark, SpeckLight, shade) * vortexTint;
            colour.a = (byte)Mathf.RoundToInt(255f * Mathf.Lerp(FarAlpha, 1f, near));
            specks[i].startColor = colour;
            specks[i].startSize = Mathf.Lerp(SpeckSize.x, SpeckSize.y, ((seed / 7u) % 1000u) / 1000f) * Mathf.Lerp(FarSize, 1f, near);
        }
        funnel.SetParticles(specks, count);
    }

    // a particle system of specks that only move where ShapeFunnel puts them
    private ParticleSystem MakeDust(string name, Material material, string layer)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem dust = go.AddComponent<ParticleSystem>();
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = dust.main;
        main.loop = true;
        main.playOnAwake = false;
        main.duration = 1f;
        main.startColor = new ParticleSystem.MinMaxGradient(SpeckDark, SpeckLight);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        // each speck comes in quickly, then fades to nothing
        ParticleSystem.ColorOverLifetimeModule color = dust.colorOverLifetime;
        color.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.75f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingLayerName = layer;
        // nearest the camera drawn last, so the near side of the funnel covers its far side
        renderer.sortMode = ParticleSystemSortMode.Depth;
        return dust;
    }
}

// what the cyclone carried coming down (Tommy, 2026-12-04): a short hop to its landing tile, a Stun once there (Tommy,
// 2026-12-06: an extra second immobilized), then the walk back onto its path by the cyclone's own rule (the walk is set as it
// lands and starts when the stun is over)
public class CycloneDropEffect : HomeRunFlightEffect
{
    private readonly float _stun;
    private readonly List<Vector3> _route;
    private readonly int _waypoint;

    public CycloneDropEffect(Entity target, Entity source, Vector3 from, Vector3 to, float flightTime, List<Vector3> route, int waypoint,
        float stun = 1f)
        : base(target, source, from, to, flightTime)
    {
        _stun = stun;
        _route = route;
        _waypoint = waypoint;
    }

    protected override void Landed(Insect insect) => insect.ReturnAlong(_route, _waypoint);

    public override string GetName() => "<color=#B2EBF2>Dropped</color>";
    public override string GetDescription() => $"Set down by a cyclone. Once down, it is Stunned for {_stun:0.##} {(Mathf.Approximately(_stun, 1f) ? "second" : "seconds")}, then walks on to the next waypoint of its path it can reach, never one further along than where it was heading, and goes on from there.";

    // landed: stunned there (only when the hop ran its course, not when it was cleansed or cut short)
    public override void OnNaturalExpire()
    {
        base.OnNaturalExpire();
        if (_stun > 0f && target is Insect insect && insect != null && insect.IsAlive)
            insect.ApplyEffect(new StunEffect(insect, _stun, 1, source));
    }
}
