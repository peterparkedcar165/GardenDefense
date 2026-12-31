using UnityEngine;

// the lines out from one middle across the sight grid (LightMask), one every half pixel (or every pixel) round its
// reach (Tommy, 2026-11-28). a plant casts one and its targeting (CanSee, InSight) and the red part of its range circle
// (SightShade) both read it, so they can't disagree. flat (Tommy, 2026-11-28: no heights): each line knows how far it
// gets before something stops it, and everything past that is out of sight. cast again when the middle moves, its
// ground changes, it needs to reach further, or the blockers change
public sealed class RayFan
{
    public Vector2 Origin { get; private set; }
    // whether it stands on high ground, and the ground its lines start on (LightMask.LevelOf, or WalkLevelOf for one that walks,
    // whose lines only ground of another height stops)
    public bool FromHigh { get; private set; }
    public bool Walks { get; private set; }
    public int Level { get; private set; }
    public float Reach { get; private set; }
    public int Version { get; private set; }
    public int Count { get; private set; }
    private float[] _clear = new float[0];

    // whether this fan still answers for a middle, its ground and a reach
    public bool Fits(Vector2 origin, bool fromHigh, float reach, bool walks = false) =>
        Version == LightMask.Version && origin == Origin && fromHigh == FromHigh && walks == Walks && reach <= Reach;

    // raysPerPixel 2: half a pixel apart at the reach (a plant's own sight); 1 for a quick preview
    public static RayFan Cast(Vector2 origin, bool fromHigh, float reach, RayFan reuse = null, float raysPerPixel = 2f, bool walks = false)
    {
        RayFan fan = reuse ?? new RayFan();
        reach = Mathf.Max(0.25f, reach);
        int count = Mathf.Max(360, Mathf.CeilToInt(2f * Mathf.PI * reach * LightMask.PixelsPerUnit * raysPerPixel));
        if (fan._clear.Length != count) fan._clear = new float[count];
        fan.Count = count;
        fan.Origin = origin;
        fan.FromHigh = fromHigh;
        fan.Walks = walks;
        fan.Level = walks ? LightMask.WalkLevelOf(origin, fromHigh) : LightMask.LevelOf(origin, fromHigh);
        fan.Reach = reach;
        fan.Version = LightMask.Version;
        int skip = LightMask.OwnCell(origin);
        float step = 2f * Mathf.PI / count;
        for (int i = 0; i < count; i++)
        {
            float a = i * step;
            fan._clear[i] = LightMask.March(origin, new Vector2(Mathf.Cos(a), Mathf.Sin(a)), reach, skip, fan.Level);
        }
        return fan;
    }

    // the line nearest a direction
    public int Index(Vector2 d)
    {
        float a = Mathf.Atan2(d.y, d.x) / (2f * Mathf.PI);
        if (a < 0f) a += 1f;
        return Index01(a);
    }

    // the line nearest a turn (0 to 1 round from the right, counter clockwise)
    public int Index01(float turn) => Mathf.RoundToInt(turn * Count) % Count;

    // how far line i gets before something stops it (Reach when nothing does)
    public float FirstHidden(int i) => _clear[i];

    // is a point a distance along line i in sight
    public bool Seen(int i, float distance) => distance <= _clear[i] + 1e-4f;

    // how far the line toward a point gets, walked there and then when the point is past the reach
    public float Clear(Vector2 point)
    {
        Vector2 d = point - Origin;
        float dist = d.magnitude;
        if (dist < 1e-4f) return 0f;
        if (dist <= Reach) return _clear[Index(d)];
        return LightMask.March(Origin, d / dist, dist, LightMask.OwnCell(Origin), Level);
    }

    // is a point in sight from the middle (a plant or an insect standing there, or the spot it'd stand on)
    public bool Sees(Vector2 point)
    {
        float dist = Vector2.Distance(point, Origin);
        if (dist < 1e-4f) return true;
        return Clear(point) >= dist - 1e-4f;
    }

    // how many lines are stopped short of a distance (the F8 readout)
    public int HiddenWithin(float distance)
    {
        int n = 0;
        for (int i = 0; i < Count; i++) if (_clear[i] < Mathf.Min(distance, Reach) - 1e-3f) n++;
        return n;
    }
}
