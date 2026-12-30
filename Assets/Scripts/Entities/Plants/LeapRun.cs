using UnityEngine;

// a run in a straight line over open ground that leaps over whatever is in the way (Tommy, 2026-12-29, GD - Leaf Assassin Prompt:
// "he runs to the new tile and jumps over obstacles in his way", the way Akali's second E carries her over walls). an obstacle, a
// cliff, water, a pot or another plant ahead is crossed in one smooth arc, several close together in one long one, and it never
// slows down for it. the Leaf Assassin runs with it, to a new tile and out on the path. plain numbers, no object in the scene: the
// one that runs is put at Position and drawn Hop higher
public class LeapRun
{
    // how far ahead it looks for something to leap over, and how fine it looks at the ground
    private const float LookAhead = 0.35f, Fine = 0.1f;
    // it comes down where at least this much open ground lies, this far onto it
    private const float Clear = 0.5f, Past = 0.15f;
    // how high it leaps: more for a longer leap, up to a tile (a proposal of the prompt)
    private const float LowLeap = 0.4f, LeapPerTile = 0.3f, HighLeap = 1f;
    // how long a fall from a tile up takes
    private const float FallSeconds = 0.28f;

    public Vector2 Position { get; private set; }
    // how high over the ground it is, in tiles
    public float Hop { get; private set; }
    public bool InAir { get; private set; }
    // how long it has been in the air and how long it will be
    public float AirTime { get; private set; }
    public float AirLength { get; private set; }
    // what the last step did: came down, went over the ground
    public bool Landed { get; private set; }
    public bool Ran { get; private set; }
    // the way it goes
    public Vector2 Heading { get; private set; } = Vector2.left;

    private Vector2 _from, _land;
    private float _height;
    private bool _falling;

    // stands here, out of any leap
    public void Stand(Vector2 at)
    {
        Position = at;
        Hop = 0f;
        InAir = _falling = Landed = Ran = false;
    }

    // hangs this high over the ground here until it is told to stand or to fall (the Leaf Assassin dashing at a flyer)
    public void Hover(Vector2 at, float height)
    {
        Stand(at);
        Hop = Mathf.Max(0f, height);
        InAir = height > 0f;
    }

    // is this high over the ground here, and falls
    public void Fall(Vector2 at, float height)
    {
        Stand(at);
        InAir = _falling = true;
        _height = Hop = Mathf.Max(0f, height);
        AirTime = 0f;
        AirLength = FallSeconds * Mathf.Sqrt(Mathf.Max(0.04f, height));
    }

    // goes on toward the goal for this long. a and b: tiles that count as open whatever stands there (where it runs from and to).
    // a leap once begun is finished first, wherever the goal goes meanwhile. true once it stands at the goal
    public bool Step(Vector2 goal, float speed, float seconds, Tile a = null, Tile b = null)
    {
        Landed = Ran = false;
        float left = speed * seconds;
        if (InAir)
        {
            AirTime += seconds;
            if (_falling)
            {
                float t = AirTime / AirLength;
                if (t < 1f) { Hop = _height * (1f - t * t); return false; }
                Land(Position);
                return false;
            }
            float far = Vector2.Distance(Position, _land);
            if (left < far) { Fly(left); return false; }
            Land(_land);
            left -= far;
        }
        while (left > 0f)
        {
            Vector2 to = goal - Position;
            float far = to.magnitude;
            if (far < 0.01f) break;
            Vector2 way = to / far;
            Heading = way;
            if (MustLeap(way, far, a, b))
            {
                _from = Position;
                _land = Landing(way, far, a, b);
                float length = Mathf.Max(0.01f, Vector2.Distance(_from, _land));
                _height = Mathf.Min(HighLeap, LowLeap + LeapPerTile * length);
                AirTime = 0f;
                AirLength = length / Mathf.Max(0.01f, speed);
                InAir = true;
                _falling = false;
                Fly(Mathf.Min(left, length * 0.99f));
                return false;
            }
            float step = Mathf.Min(left, far, Fine);
            Position += way * step;
            left -= step;
            Ran = true;
        }
        return Vector2.Distance(goal, Position) < 0.01f;
    }

    private void Fly(float by)
    {
        Position = Vector2.MoveTowards(Position, _land, by);
        float t = Vector2.Distance(_from, Position) / Mathf.Max(0.01f, Vector2.Distance(_from, _land));
        Hop = 4f * _height * t * (1f - t);
    }

    private void Land(Vector2 at)
    {
        Stand(at);
        Landed = true;
    }

    // something to leap over right ahead: shut ground, or ground on another height (a cliff between the two)
    private bool MustLeap(Vector2 way, float far, Tile a, Tile b)
    {
        Tile here = Tile.At(Position);
        // it came down on ground it doesn't run over, under a flying insect: off it at once
        if (far > 0.5f && Shut(here, a, b)) return true;
        float to = Mathf.Min(LookAhead, far);
        for (float d = Fine; ; d += Fine)
        {
            d = Mathf.Min(d, to);
            Tile ahead = Tile.At(Position + way * d);
            if (!ReferenceEquals(ahead, here) && (Shut(ahead, a, b) || High(ahead) != High(here))) return true;
            if (d >= to) return false;
        }
    }

    // where a leap comes down: a little onto the first open ground past what it leaps over that is long enough to land on, all on
    // one height, or the goal when that comes first
    private Vector2 Landing(Vector2 way, float far, Tile a, Tile b)
    {
        bool level = High(Tile.At(Position)), over = false;
        float open = 0f, start = 0f;
        for (float d = Fine; d < far; d += Fine)
        {
            Tile tile = Tile.At(Position + way * d);
            bool shut = Shut(tile, a, b), high = High(tile);
            if (!over && !shut && high == level) continue;
            over = true;
            if (shut) { open = 0f; continue; }
            if (open <= 0f || high != level) { start = d; level = high; open = 0f; }
            open += Fine;
            if (open >= Clear - 0.001f) return Position + way * Mathf.Min(far, start + Past);
        }
        return Position + way * far;
    }

    private static bool High(Tile tile) => tile != null && tile.isHighground;

    // ground nobody runs over: an obstacle, water, a campfire, a pot, another plant, and off the map
    public static bool Shut(Tile tile, Tile a = null, Tile b = null)
    {
        if (tile == null) return true;
        if (tile == a || tile == b) return false;
        return tile.tileType == TileType.Obstacle || tile.tileType == TileType.Water || tile.tileType == TileType.WaterPotted
            || tile.tileType == TileType.Potted || tile.isHeatSource || tile.isOccupied;
    }
}
