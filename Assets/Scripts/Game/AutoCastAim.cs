using System;
using System.Collections.Generic;
using UnityEngine;

// what a plant would cast its skill at right now and how good that cast is (Tommy, 2026-12-24, GD - Auto Cast Prompt).
// AutoCaster casts it once its score reaches the plant's PlantData.autoCastMinScore. cast runs the same code a manual cast
// runs when the player confirms the aim, so damage, cooldowns, sounds and animations stay the same
public struct AutoCastPlan
{
    public float score;
    public Action cast;
    // what it aims at, drawn by the debug overlay (Alt+A); none for a skill cast round the plant itself
    public bool hasAim;
    public Vector3 aim;

    public bool CanCast => cast != null && score > 0f;

    // a skill cast round the plant itself
    public static AutoCastPlan Now(float score, Action cast) => new AutoCastPlan { score = score, cast = cast };

    // a skill aimed at a point, a plant or a tile
    public static AutoCastPlan At(Vector3 aim, float score, Action cast) =>
        new AutoCastPlan { score = score, cast = cast, hasAim = true, aim = aim };
}

// the searches the plants' PlanAutoCast share (GD - Auto Cast Prompt): the insect score, the best circle, line, ally and
// dead tile, and who is in the fight. they only read the field, nothing here changes it
public static class AutoCastAim
{
    // how many directions a line or a half circle is tried in, besides one toward every insect it could hit
    public const int Directions = 24;
    // past this many insects only the insects themselves are tried as a circle's middle, not the points between pairs
    private const int MaxPairInsects = 40;

    // ---------- insects ----------

    // the insect score (the prompt): 1 each, plus half its current health over 1000 (at most 1 more), times 3 for an
    // elite and 5 for a boss, plus half once it is past its path's halfway point
    public static float Score(Insect insect)
    {
        float s = 1f + Mathf.Min(1f, 0.5f * Mathf.Max(0f, insect.health) / 1000f);
        if (insect.IsBoss) s *= 5f;
        else if (insect.isElite) s *= 3f;
        if (PathProgress(insect) > 0.5f) s += 0.5f;
        return s;
    }

    // a skill can hit it: alive, one of the wave, not burrowed unless the plant senses burrowed insects, not flying when
    // the skill only hits the ground, not hidden in a pitch black cave's shadow (the player can't see it there either),
    // and in the plant's clear view (InClearView: obstacles and cliffs in between hide it, unless the plant is a lobber)
    public static bool Hittable(Insect insect, Plant by, bool hitsFlying = true)
    {
        if (insect == null || !insect.IsAlive || insect.team == Team.Friendly) return false;
        if (insect.isBurrowed && (by == null || !by.DetectsBurrowed)) return false;
        if (insect.isFlying && !hitsFlying) return false;
        DarknessManager dark = DarknessManager.instance;
        if (dark != null && dark.pitchBlack && !dark.IsIlluminated(insect.transform.position)) return false;
        return by == null || InClearView(insect, by);
    }

    // Tommy, 2026-12-24: "all plants should take obstacles into account for the skill autocast, UNLESS they are lobbers".
    // a lobber (PlantData.attackStyle Lobber) sees past everything. every other plant, an aura plant too though its
    // attacks need no line, only counts an insect it has a clear straight line to, at any distance, blocked the way its
    // sight is (LineOfSight: from low ground obstacles and cliffs, from high ground only what stands up there). a flyer
    // is hidden only when the low part of the line to it is blocked, as Plant.InSight has it
    public static bool InClearView(Insect insect, Plant plant)
    {
        if (plant == null || insect == null) return true;
        if (plant.data != null && plant.data.attackStyle == AttackStyle.Lobber) return true;
        Vector2 from = plant.transform.position;
        Vector2 to = insect.transform.position;
        if (insect.isFlying)
        {
            Vector2 toward = to - from;
            float ground = toward.magnitude;
            if (ground < 0.001f) return true;
            float height = insect.GetAimPoint().y - insect.transform.position.y;
            float lowPart = height > Projectile.FliesOverHeight ? ground * Projectile.FliesOverHeight / height : ground;
            to = from + toward / ground * lowPart;
        }
        return LineOfSight.Sees(from, to, plant.OnHighground);
    }

    // an insect the plant sees within its own attack range (Tommy, 2026-12-24: first for the acorn knight's auto cast, kept
    // for other plants): one a skill can hit (Hittable), within the plant's attack range as its targeting measures it (the
    // insect's Visibility counted), seen in the dark the way the plant's attacks see (Tommy, 2026-12-24: the knight's auto
    // throw follows his sword's night rule, so a melee plant needs no light) and in its line of sight the way its attacks
    // need one (Shooter and Melee plants: an obstacle or a cliff in between hides it; a flyer only when the low part of the
    // line is blocked). Plant.SeesInRange holds the range, night and sight part
    public static bool SeenInRange(Insect insect, Plant plant, bool hitsFlying = true) =>
        plant != null && Hittable(insect, plant, hitsFlying) && plant.SeesInRange(insect);

    // how much of its path it has walked, 0 to 1, from its waypoints (their own offsets aside)
    private static readonly Dictionary<Transform[], float> pathLengths = new Dictionary<Transform[], float>();

    public static float PathProgress(Insect insect)
    {
        Transform[] path = insect.Waypoints;
        if (path == null || path.Length < 2) return 0f;
        if (!pathLengths.TryGetValue(path, out float total))
        {
            // a path spliced for one insect is its own array, so the list is let go now and then
            if (pathLengths.Count > 64) pathLengths.Clear();
            total = 0f;
            for (int i = 1; i < path.Length; i++)
                if (path[i] != null && path[i - 1] != null) total += Vector2.Distance(path[i - 1].position, path[i].position);
            pathLengths[path] = total;
        }
        if (total <= 0f) return 0f;
        int next = insect.currentWaypointIndex;
        if (next >= path.Length) return 1f;
        next = Mathf.Max(0, next);
        float left = path[next] != null ? Vector2.Distance(insect.transform.position, path[next].position) : 0f;
        for (int i = next + 1; i < path.Length; i++)
            if (path[i] != null && path[i - 1] != null) left += Vector2.Distance(path[i - 1].position, path[i].position);
        return Mathf.Clamp01(1f - left / total);
    }

    // the best insect this plant can reach with its own attack (its range, sight and targeting rules), and its score
    public static Insect BestReachable(Plant plant, out float score, bool hitsFlying = true)
    {
        Insect best = null;
        score = 0f;
        foreach (Insect insect in Insect.allInsects)
        {
            if (!Hittable(insect, plant, hitsFlying) || !plant.CanReachInsect(insect)) continue;
            float s = Score(insect);
            if (s > score) { score = s; best = insect; }
        }
        return best;
    }

    // the scores of every insect this plant can reach, added up
    public static float ReachableScore(Plant plant)
    {
        float sum = 0f;
        foreach (Insect insect in Insect.allInsects)
            if (Hittable(insect, plant) && plant.CanReachInsect(insect)) sum += Score(insect);
        return sum;
    }

    // ---------- plants ----------

    // a plant in the fight: it hit something or was hit in the last few seconds (Entity.IsInCombat), or an insect it can
    // reach is there now
    public static bool InCombat(Plant plant)
    {
        if (plant == null || !plant.IsAlive) return false;
        if (plant.IsInCombat) return true;
        foreach (Insect insect in Insect.allInsects)
            if (Hittable(insect, plant) && plant.CanReachInsect(insect)) return true;
        return false;
    }

    // an insect has this plant as its target right now
    public static bool UnderAttack(Plant plant)
    {
        foreach (Insect insect in Insect.allInsects)
            if (insect != null && insect.IsAlive && ReferenceEquals(insect.target, plant)) return true;
        return false;
    }

    // the living plant nearest a point, but not except
    public static Plant NearestPlant(Vector2 to, Plant except = null)
    {
        Plant best = null;
        float bestSqr = float.MaxValue;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive || plant == except) continue;
            float sqr = ((Vector2)plant.transform.position - to).sqrMagnitude;
            if (sqr < bestSqr) { bestSqr = sqr; best = plant; }
        }
        return best;
    }

    // the plant rule scores most (0 or less: never picked), and that score
    public static Plant BestAlly(Func<Plant, float> rule, out float score)
    {
        Plant best = null;
        score = 0f;
        foreach (Plant plant in Plant.allPlants)
        {
            if (plant == null || !plant.IsAlive) continue;
            float s = rule(plant);
            if (s > score) { score = s; best = plant; }
        }
        return best;
    }

    // ---------- fallen plants ----------

    // the fallen plant most worth bringing back (the prompt): the highest level (its three paths' levels together),
    // then the most Sun spent on it
    public static Tile BestDeadTile()
    {
        Tile best = null;
        int bestLevel = -1, bestSun = -1;
        foreach (KeyValuePair<Vector2Int, Tile> entry in Tile.allTiles)
        {
            Tile tile = entry.Value;
            if (tile == null || !tile.HasDeadPlant) continue;
            DeadPlantRecord record = tile.deadPlant;
            int level = record.path1Level + record.path2Level + record.path3Level;
            if (level > bestLevel || (level == bestLevel && record.totalSunSpent > bestSun))
            {
                best = tile;
                bestLevel = level;
                bestSun = record.totalSunSpent;
            }
        }
        return best;
    }

    // ---------- areas ----------

    // an insect the search counts: where it will be when the skill lands and what it is worth (its score times weigh)
    private struct Spot
    {
        public Insect insect;
        public Vector2 at;
        public float value;
    }

    private static readonly List<Spot> spots = new List<Spot>();

    // every insect the skill could hit, each where it will be lead seconds from now (Insect.PredictPosition: along its
    // path, round its corners, at its speed) and worth Score times weigh; weigh 0 leaves it out
    private static void Gather(Plant by, Func<Insect, float> lead, Func<Insect, float> weigh, bool hitsFlying)
    {
        spots.Clear();
        foreach (Insect insect in Insect.allInsects)
        {
            if (!Hittable(insect, by, hitsFlying)) continue;
            float w = weigh != null ? weigh(insect) : 1f;
            if (w <= 0f) continue;
            float t = lead != null ? lead(insect) : 0f;
            Vector3 at = t > 0f ? insect.PredictPosition(t) : insect.transform.position;
            spots.Add(new Spot { insect = insect, at = at, value = Score(insect) * w });
        }
    }

    // the circle of this radius that catches the most, by score: its middle tried on every insect it could hit and
    // halfway between any two close ones, each where it will be when the skill lands (lead seconds from now). reach above
    // 0 keeps the middle within that far of from; 0 or less, anywhere. false when it would catch nothing
    public static bool BestCircle(Plant by, Vector3 from, float reach, float radius, Func<Insect, float> lead,
        Func<Insect, float> weigh, out Vector3 centre, out float score, bool hitsFlying = true)
    {
        Gather(by, lead, weigh, hitsFlying);
        centre = from;
        score = 0f;
        if (spots.Count == 0 || radius <= 0f) return false;

        float best = 0f;
        Vector2 bestAt = from;
        int n = spots.Count;
        bool pairs = n <= MaxPairInsects;
        float pairReach = 4f * radius * radius;
        for (int i = 0; i < n; i++)
        {
            Consider(spots[i].at, from, reach, radius, ref best, ref bestAt);
            if (!pairs) continue;
            for (int j = i + 1; j < n; j++)
                if ((spots[i].at - spots[j].at).sqrMagnitude <= pairReach)
                    Consider((spots[i].at + spots[j].at) * 0.5f, from, reach, radius, ref best, ref bestAt);
        }
        if (best <= 0f) return false;
        centre = new Vector3(bestAt.x, bestAt.y, from.z);
        score = best;
        return true;
    }

    private static void Consider(Vector2 at, Vector2 from, float reach, float radius, ref float best, ref Vector2 bestAt)
    {
        if (reach > 0f && (at - from).sqrMagnitude > reach * reach) return;
        float sqr = radius * radius, s = 0f;
        for (int k = 0; k < spots.Count; k++)
            if ((spots[k].at - at).sqrMagnitude <= sqr) s += spots[k].value;
        if (s > best) { best = s; bestAt = at; }
    }

    // the directions worth trying from a point: Directions evenly round, and one toward every insect a skill could hit
    public static void CandidateDirections(Plant by, Vector2 from, List<Vector2> into, bool hitsFlying = true)
    {
        into.Clear();
        for (int i = 0; i < Directions; i++)
        {
            float a = i * Mathf.PI * 2f / Directions;
            into.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
        }
        foreach (Insect insect in Insect.allInsects)
        {
            if (!Hittable(insect, by, hitsFlying)) continue;
            Vector2 toward = (Vector2)insect.transform.position - from;
            if (toward.sqrMagnitude > 0.0001f) into.Add(toward.normalized);
        }
    }

    private static readonly List<Vector2> directions = new List<Vector2>();

    // the best straight line out of from, this long and wide: what it catches by score (insects where they will be when
    // it reaches them, lead), plus extra(direction, length) when given (plants it heals or shields). stopsFor: the line
    // ends at the first obstacle that plant's line of sight stops at, as the skill does. needsInsect: a line that catches
    // no insect scores 0 whatever extra says. false when no line scores
    public static bool BestLine(Plant by, Vector3 from, float length, float width, Func<Insect, float> lead,
        Func<Insect, float> weigh, Plant stopsFor, Func<Vector2, float, float> extra, bool needsInsect,
        out Vector2 direction, out float score, bool hitsFlying = true)
    {
        Gather(by, lead, weigh, hitsFlying);
        CandidateDirections(by, from, directions, hitsFlying);
        direction = Vector2.right;
        score = 0f;
        float half = width * 0.5f;
        foreach (Vector2 dir in directions)
        {
            float reach = length;
            if (stopsFor != null && LineOfSight.Blocked(from, (Vector2)from + dir * length, stopsFor.OnHighground, out Vector2 blockedAt))
                reach = Vector2.Distance(from, blockedAt);
            float s = 0f;
            bool caught = false;
            foreach (Spot spot in spots)
            {
                Vector2 offset = spot.at - (Vector2)from;
                float along = Vector2.Dot(offset, dir);
                if (along < 0f || along > reach) continue;
                if (Mathf.Abs(offset.x * dir.y - offset.y * dir.x) > half) continue;
                s += spot.value;
                caught = true;
            }
            if (needsInsect && !caught) continue;
            if (extra != null) s += extra(dir, reach);
            if (s > score) { score = s; direction = dir; }
        }
        return score > 0f;
    }

    // whether a point lies in the line out of from along dir, this long and wide
    public static bool InLine(Vector2 point, Vector2 from, Vector2 dir, float length, float width)
    {
        Vector2 offset = point - from;
        float along = Vector2.Dot(offset, dir);
        return along >= 0f && along <= length && Mathf.Abs(offset.x * dir.y - offset.y * dir.x) <= width * 0.5f;
    }
}
