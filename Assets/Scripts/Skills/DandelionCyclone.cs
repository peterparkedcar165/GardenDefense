using System.Collections.Generic;
using UnityEngine;

// the dandelion's cyclone (Tommy, 2026-12-04, his apprentice wizard kit). he charges it at his position; it then goes back
// along the path, towards the entrance, at a constant speed (the worker ant's), for its time. insects in it take Wind Magic
// damage (which puts his Wind primer on them, as any Wind hit does) and are taken by weight: light ones and every flyer are
// carried along inside it, medium ones pulled in, heavy ones only slowed (InsectData.weight, elites heavy). when it ends,
// the ones it carried come down on a valid tile by the saguaro's rule and walk back onto their path (InsectLanding).
// numbers not set by Tommy are Claude's (proposal): the charge, the radius, the damage, the pull and the slow
public class DandelionCyclone : MonoBehaviour
{
    private static readonly DamageTag[] Tags = { DamageTag.AoE, DamageTag.SkillDamage };

    // how fast a carried insect circles inside it, radians a second, how far from the middle, and how high a walking one
    // is lifted (under the height a fall hurts from: Insect.ApplyGravity, 3 a second)
    private const float OrbitSpeed = 5f;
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
    private bool primerWithoutCooldown;
    private Vector3 chargeFrom;

    private readonly List<Insect> carried = new List<Insect>();
    private readonly Dictionary<Insect, float> orbitPhase = new Dictionary<Insect, float>();
    private readonly List<Insect> insectSnapshot = new List<Insect>();
    private ParticleSystem funnel, skirt;
    private bool ended;

    // the way back to an entrance from the nearest point of a path within reach of `from`: that point, then the path's
    // points back to where insects come in. null when no path comes within reach. where two entrances share the road, it
    // takes the one with the shorter way back (proposal)
    public static List<Vector3> RouteBackFrom(Vector3 from, float reach)
    {
        List<Vector3> best = null;
        float bestDistance = float.MaxValue, bestWayBack = float.MaxValue;
        foreach (List<Vector3> path in Paths())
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

    // every way in: an entrance, its lead in, then the shared path (SpawnManager); the shared path alone if there are none
    private static List<List<Vector3>> Paths()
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

    public static DandelionCyclone Create(Dandelion by, List<Vector3> route, float chargeTime, float travelTime, float speed,
        float radius, float tickInterval, float slowness, float pullSpeed, bool primerWithoutCooldown)
    {
        GameObject made = new GameObject("Dandelion Cyclone");
        DandelionCyclone cyclone = made.AddComponent<DandelionCyclone>();
        cyclone.source = by;
        cyclone.route = route;
        cyclone.chargeTime = Mathf.Max(0.01f, chargeTime);
        cyclone.chargeLeft = cyclone.chargeTime;
        cyclone.travelLeft = travelTime;
        cyclone.speed = speed;
        cyclone.radius = radius;
        cyclone.tickInterval = Mathf.Max(0.05f, tickInterval);
        cyclone.slowness = slowness;
        cyclone.pullSpeed = pullSpeed;
        cyclone.primerWithoutCooldown = primerWithoutCooldown;
        cyclone.chargeFrom = Flat(by.transform.position);
        made.transform.position = cyclone.chargeFrom;
        cyclone.BuildFunnel(by.data as DandelionData);
        return cyclone;
    }

    private void Update()
    {
        if (ended) return;
        if (source == null || !source.IsAlive)
        {
            End();
            return;
        }

        // charging: it grows at his position and slides onto the path
        if (chargeLeft > 0f)
        {
            chargeLeft -= Time.deltaTime;
            float t = 1f - Mathf.Clamp01(chargeLeft / chargeTime);
            transform.position = Vector3.Lerp(chargeFrom, route[0], t);
            transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 1f, t);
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
        float damage = source.CycloneDamagePerSecond * tickInterval;
        Vector3 centre = transform.position;
        float radiusSq = radius * radius;

        // one that died, turned friendly, burrowed or was picked up by a carrier is no longer its to hold
        carried.RemoveAll(i => i == null || !i.IsAlive || i.team == Team.Friendly || i.isBurrowed || i.carriedBy != null);
        insectSnapshot.Clear();
        insectSnapshot.AddRange(Insect.allInsects);
        foreach (Insect insect in insectSnapshot)
        {
            if (insect == null || !insect.IsAlive || insect.team == Team.Friendly || insect.isBurrowed || insect.carriedBy != null) continue;
            bool held = carried.Contains(insect);
            Vector2 apart = insect.transform.position - centre;
            if (!held && apart.sqrMagnitude > radiusSq) continue;

            if (!held && (insect.isFlying || insect.Weight == InsectWeight.Light))
            {
                carried.Add(insect);
                orbitPhase[insect] = Random.Range(0f, Mathf.PI * 2f);
                held = true;
            }
            if (held) Carry(insect, centre);
            else
            {
                Slow(insect);
                if (insect.Weight == InsectWeight.Medium) Pull(insect, centre);
            }

            if (tick && insect.IsAlive) Hit(insect, damage);
        }
    }

    // inside it, circling its middle, a walking one lifted off the ground
    private void Carry(Insect insect, Vector3 centre)
    {
        float phase = orbitPhase.TryGetValue(insect, out float p) ? p : 0f;
        float angle = phase + Time.time * OrbitSpeed;
        Vector3 at = centre + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle) * 0.5f, 0f) * OrbitRadius;
        at.z = insect.transform.position.z;
        insect.transform.position = at;

        VortexLiftEffect lift = insect.GetEffect<VortexLiftEffect>();
        if (lift == null) insect.ApplyEffect(new VortexLiftEffect(insect, HoldTime, source));
        else lift.duration = HoldTime;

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
    private void Pull(Insect insect, Vector3 centre)
    {
        Vector3 at = insect.transform.position;
        if (Vector2.Distance(at, centre) <= MinPullDistance) return;
        if (insect.Waypoints == null) return;
        Transform heading = insect.GetCurrentWaypoint();
        if (heading == null) return;
        if (Vector2.Dot(centre - at, heading.position - at) >= 0f) return;
        insect.PullBackTowardPreviousWaypoint(pullSpeed);
    }

    // its damage, Wind Magic. at max Skill level its Wind primer skips the insect's Wind internal cooldown and leaves it as
    // it was, so other plants' Wind hits still wait on it
    private void Hit(Insect insect, float damage)
    {
        float kept = insect.windInternalCooldown;
        if (primerWithoutCooldown) insect.windInternalCooldown = 0f;
        insect.Damage(damage, source.damageType, source.elementalType, source, false, Tags);
        if (primerWithoutCooldown && insect != null) insect.windInternalCooldown = kept;
    }

    // over: what it carried comes down, each on the valid tile nearest it, then walks back onto its path
    private void End()
    {
        if (ended) return;
        ended = true;
        Dictionary<(Transform[], int), InsectLanding.WalkBack> walks = new Dictionary<(Transform[], int), InsectLanding.WalkBack>();
        foreach (Insect insect in carried)
        {
            if (insect == null || !insect.IsAlive) continue;
            insect.RemoveEffect<VortexLiftEffect>();
            if (insect.isFlying) continue;
            InsectLanding.WalkBack walk = InsectLanding.WalkBack.For(insect, walks);
            if (walk == null) continue;
            Vector3 from = insect.transform.position;
            Tile tile = InsectLanding.NearestLanding(from, walk, LandingRings);
            if (tile == null) continue;
            Vector3 landing = tile.transform.position;
            landing.z = from.z;
            List<Vector3> back = walk.RouteFrom(tile, insect.Waypoints, from.z, out int waypoint);
            insect.ApplyEffect(new CycloneDropEffect(insect, source, from, landing, DropTime, back, waypoint));
        }
        carried.Clear();

        // its wind lets go and the dust settles on its own
        if (skirt != null) skirt.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (funnel != null)
        {
            funnel.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(gameObject, funnel.main.startLifetime.constantMax + 0.1f);
        }
        else Destroy(gameObject);
    }

    private void OnDestroy()
    {
        // gone without ending (the level unloaded): nothing to set down
        carried.Clear();
    }

    // dust colours, a speck picks one between them (the pickaxe's rock dust, DustPuff)
    private static readonly Color DustDark = new Color32(0x7A, 0x6A, 0x5A, 0xFF);
    private static readonly Color DustLight = new Color32(0xD8, 0xCB, 0xB5, 0xFF);

    // the tornado (Tommy, 2026-12-04: bigger, dust instead of glitter): a funnel of dust specks leaving its narrow foot and
    // spreading as they rise, spinning round its middle, about 2.5 tall and as wide at the top as its reach, over a skirt of
    // dust swirling on the ground round its foot. both made in code with the anemone vortex's dust material
    // (DandelionData.cycloneDustMaterial), in its own space so they go along with it
    private void BuildFunnel(DandelionData d)
    {
        Material material = d != null ? d.cycloneDustMaterial : null;
        if (material == null) return;
        funnel = MakeDust("Funnel", material, "Non-Colliders_Air");
        skirt = MakeDust("Skirt", material, "Non-Colliders_Ground");

        // the funnel: a cone pointing up the screen, its specks spinning round the upright axis, which reads as a whirl
        ParticleSystem.MainModule main = funnel.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 2.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.maxParticles = 800;
        ParticleSystem.EmissionModule emission = funnel.emission;
        emission.rateOverTime = 320f;
        ParticleSystem.ShapeModule shape = funnel.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 26f;
        shape.radius = 0.3f;
        shape.rotation = new Vector3(-90f, 0f, 0f);
        ParticleSystem.VelocityOverLifetimeModule velocity = funnel.velocityOverLifetime;
        velocity.orbitalY = new ParticleSystem.MinMaxCurve(4f);
        ParticleSystem.SizeOverLifetimeModule size = funnel.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 1.6f));

        // the skirt: a flattened ring on the ground round its foot, swirling and spreading out
        main = skirt.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
        main.maxParticles = 300;
        emission = skirt.emission;
        emission.rateOverTime = 140f;
        shape = skirt.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        shape.radiusThickness = 0.6f;
        shape.scale = new Vector3(1f, 0.45f, 1f);
        velocity = skirt.velocityOverLifetime;
        velocity.orbitalZ = new ParticleSystem.MinMaxCurve(3f);
        velocity.radial = new ParticleSystem.MinMaxCurve(0.3f);

        funnel.Play();
        skirt.Play();
    }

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
        main.startColor = new ParticleSystem.MinMaxGradient(DustDark, DustLight);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        ParticleSystem.ShapeModule shape = dust.shape;
        shape.enabled = true;
        shape.arc = 360f;

        ParticleSystem.VelocityOverLifetimeModule velocity = dust.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f);
        velocity.orbitalX = new ParticleSystem.MinMaxCurve(0f);
        velocity.orbitalY = new ParticleSystem.MinMaxCurve(0f);
        velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
        velocity.radial = new ParticleSystem.MinMaxCurve(0f);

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
        return dust;
    }
}

// what the cyclone carried coming down (Tommy, 2026-12-04): a short hop to its landing tile, then the walk back onto its path,
// as a home run's knockback ends (HomeRunFlightEffect)
public class CycloneDropEffect : HomeRunFlightEffect
{
    public CycloneDropEffect(Entity target, Entity source, Vector3 from, Vector3 to, float flightTime, List<Vector3> route, int waypoint)
        : base(target, source, from, to, flightTime, route, waypoint) { }

    public override string GetName() => "<color=#B2EBF2>Dropped</color>";
    public override string GetDescription() => "Set down by a cyclone. Once down, it walks to the nearest waypoint of its path, never one further along than where it was heading, and goes on from there.";
}
