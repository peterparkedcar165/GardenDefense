using UnityEngine;

// what a plant that needs a clear line can see (Tommy, 2026-11-27), and where shots and skill lines stop. it walks a
// pixel grid of the blockers (LightMask) from the plant's middle (RayFan). flat, no heights (Tommy, 2026-11-28: "let's
// not do that height thing"): from low ground the obstacles standing on low ground (by their drawn pixels; a
// LowCollider cell never blocks) and cliffs stop a line; from high ground only the obstacles standing on high ground
// and the cliffs of the decoration tiers on it (HighgroundGround2 and up) do, so it sees down past its own cliffs and
// over everything on low ground. a flying insect is hidden only when the low part of the line to it is blocked
// (Plant.InSight; its shots climb over the rest, Projectile.FliesOverHeight). light doesn't use any of it: lights are
// round and go through everything (Tommy, 2026-11-28). insects look for what they attack by the same lines (Tommy,
// 2026-12-27, Insect.SeesTarget); what they bump into are still the physics shapes (Tile.ShapeObstacle, CliffBuilder's edges).
// what stops a line is 1 high, obstacle or cliff (Tommy, 2026-12-28: "let's consider that each obstacle/cliff is a height of
// 1"): shots, lasers and knocked insects higher than that go over it (Projectile.FliesOverHeight, Insect.OverObstacles)
public static class LineOfSight
{
    public const float MaxDistance = 40f;

    // the lines from a middle out to reach (a plant's own fan, or a placing preview's)
    public static RayFan Cast(Vector2 origin, bool fromHigh, float reach, RayFan reuse = null, float raysPerPixel = 2f) =>
        RayFan.Cast(origin, fromHigh, reach, reuse, raysPerPixel);

    // whether a point is up on high ground (where an ember bounces off an insect from, say)
    public static bool HighAt(Vector2 p) => LightMask.HighAt(p);

    // is the straight line from one point to another clear. fromHigh: a look from high ground. insect: an insect's look, which doesn't
    // go through between two touching obstacles either (Tommy, 2027-01-01, LightMask.PaintBarriers)
    public static bool Sees(Vector2 from, Vector2 to, bool fromHigh, bool insect = false)
    {
        float dist = Vector2.Distance(from, to);
        if (dist < 1e-4f) return true;
        return LightMask.Clear(from, to, LightMask.OwnCell(from), LightMask.LevelOf(from, fromHigh), insect) >= dist - 1e-4f;
    }

    // is the line from a spot on the ground up to a flying insect clear: it rises to the insect's body, so only its part
    // lower than Projectile.FliesOverHeight can be blocked, as Plant.InSight has it. between a flyer and what stands on the
    // ground it is the same line whichever of the two looks. fromHigh: the spot is on high ground
    public static bool SeesFlyer(Vector2 from, Insect flyer, bool fromHigh, bool insect = false)
    {
        Vector2 toward = (Vector2)flyer.transform.position - from;
        float ground = toward.magnitude;
        if (ground < 0.001f) return true;
        float height = flyer.GetAimPoint().y - flyer.transform.position.y;
        float lowPart = height > Projectile.FliesOverHeight ? ground * Projectile.FliesOverHeight / height : ground;
        return Sees(from, from + toward / ground * lowPart, fromHigh, insect);
    }

    // is the line between two bodies clear, each this high over the ground under it: only the part of it no higher than
    // Projectile.FliesOverHeight can be blocked (a laser jumping from insect to insect, an arrow's bounce)
    public static bool SeesBetween(Vector2 from, float fromHeight, Vector2 to, float toHeight, bool fromHigh)
    {
        const float Top = Projectile.FliesOverHeight;
        if (fromHeight > Top && toHeight > Top) return true;
        if (fromHeight > Top) from = Vector2.Lerp(to, from, (Top - toHeight) / (fromHeight - toHeight));
        else if (toHeight > Top) to = Vector2.Lerp(from, to, (Top - fromHeight) / (toHeight - fromHeight));
        return Sees(from, to, fromHigh);
    }

    // whether one step of a shot runs into something, and where. firedFrom: where it was shot, the only obstacle cell that
    // doesn't stop it (asked with the step's own start, a step that ended in a boulder's cell just short of the boulder let
    // the next one through it, until 2026-12-28)
    public static bool Blocked(Vector2 a, Vector2 b, bool fromHigh, Vector2 firedFrom, out Vector2 at) =>
        LightMask.Blocked(a, b, LightMask.OwnCell(firedFrom), LightMask.LevelOf(a, fromHigh), out at);

    // whether a whole line from a to b runs into something, and where (a skill line, a beam). fromHigh: it comes from high
    // ground
    public static bool Blocked(Vector2 a, Vector2 b, bool fromHigh, out Vector2 at) =>
        LightMask.Blocked(a, b, LightMask.LevelOf(a, fromHigh), out at);

    // the way out of the blocker a line moving along dir met at a point (a ricochet's mirror): pointing back against the
    // line, away from the blocker's surface there. levelFrom: where the line's ground was decided (its step's start)
    public static Vector2 SurfaceNormal(Vector2 at, Vector2 dir, bool fromHigh, Vector2 levelFrom) =>
        LightMask.SurfaceNormal(at, dir, LightMask.LevelOf(levelFrom, fromHigh));

    // whether a point sits on something that stops a line from this ground
    public static bool StopsAt(Vector2 p, bool fromHigh, Vector2 levelFrom) =>
        LightMask.StopsAt(p, LightMask.LevelOf(levelFrom, fromHigh));

#if UNITY_EDITOR
    // F8 readout (editor only; Plant for a selected plant, CursorIcon while placing one): what the lines from origin
    // meet, to find out why a plant sees past something it shouldn't (Tommy, 2026-11-27, Level 5)
    public static void LogReadout(string who, Vector2 origin, bool fromHigh, float range, RayFan fan, Tile tile)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[LineOfSight] {who} at ({origin.x:F3}, {origin.y:F3}), range {range:F2}, from high ground: {fromHigh}");
        if (tile != null)
            sb.AppendLine($"  tile '{tile.name}' at ({tile.transform.position.x:F3}, {tile.transform.position.y:F3}): type {tile.tileType}, isHighground {tile.isHighground}");
        else sb.AppendLine("  no tile");
        sb.AppendLine("  " + LightMask.Describe(origin));
        if (fan == null) sb.AppendLine("  no lines cast (it sees everything)");
        else
        {
            sb.AppendLine($"  {fan.Count} lines out to {fan.Reach:F2}, ground level {fan.Level}, cast for version {fan.Version}; lines stopped inside the range: {fan.HiddenWithin(range)}");
            float limit = Mathf.Min(range, fan.Reach);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float clear = fan.FirstHidden(fan.Index(dir));
                Vector2 end = origin + dir * clear;
                sb.AppendLine($"  line at {k * 45} degrees: clear for {clear:F2}" +
                              (clear < limit - 1e-3f ? $", stopped at ({end.x:F2}, {end.y:F2}): {LightMask.Describe(end + dir * 0.01f)}" : ""));
            }
        }
        Debug.Log(sb.ToString());
    }
#endif
}
