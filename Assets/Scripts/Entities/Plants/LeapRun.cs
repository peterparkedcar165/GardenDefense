using UnityEngine;

// a run in a straight line over open ground that leaps over whatever is in the way (Tommy, 2026-12-29, GD - Leaf Assassin Prompt:
// "he runs to the new tile and jumps over obstacles in his way", the way Akali's second E carries her over walls). an obstacle, a
// cliff, water, a pot or another plant ahead is crossed in one smooth arc, several close together in one long one, and it never
// slows down for it. what is in the way goes by its real shape, not by its tile (Tommy, 2026-12-29: "make sure to use the shape of
// the colliders, similarly to plants' attack radius indicator"): Shut and High. the Leaf Assassin runs with it, to a new tile and out on the path. plain numbers, no object in the scene: the
// one that runs is put at Position and drawn Hop higher
public class LeapRun
{
    // how far ahead it looks for something to leap over, and how fine it looks at the ground
    private const float LookAhead = 0.35f, Fine = 0.05f;
    // it comes down where at least this much open ground lies, this far onto it
    private const float Clear = 0.5f, Past = 0.15f;
    // how high it leaps: over one obstacle about 0.8 tiles, less for a very short leap, and never more: over several in a row it stays
    // at its peak until it can come down (Tommy, 2026-12-29: "he doesn't jump HIGHER, he just stays at the peak height until we is able
    // to go down"). it goes up, and comes down, over this many tiles at most (Claude's numbers)
    private const float LowLeap = 0.2f, LeapPerTile = 0.45f, HighLeap = 0.8f, RiseTiles = 0.67f;
    // how long a fall from a tile up takes
    private const float FallSeconds = 0.28f;

    public Vector2 Position { get; private set; }
    // how high over the ground it is, in tiles
    public float Hop { get; private set; }
    public bool InAir { get; private set; }
    // how long it has been in the air and how long it will be
    public float AirTime { get; private set; }
    public float AirLength { get; private set; }
    // what the last step did: took off for a leap (not for a fall), came down, went over the ground
    public bool TookOff { get; private set; }
    public bool Landed { get; private set; }
    public bool Ran { get; private set; }
    // the way it goes
    public Vector2 Heading { get; private set; } = Vector2.left;

    private Vector2 _land;
    private float _height;
    // tiles it has flown, over how many it goes up, and how many times faster than that it comes down (1, but for a leap turned
    // toward something right under it)
    private float _gone, _rise, _steep = 1f;
    private bool _falling;

    // stands here, out of any leap
    public void Stand(Vector2 at)
    {
        Position = at;
        Hop = 0f;
        InAir = _falling = TookOff = Landed = Ran = false;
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
    // a leap once begun is finished first, wherever the goal goes meanwhile, unless it is told to Turn. true once it stands at the goal
    public bool Step(Vector2 goal, float speed, float seconds, Tile a = null, Tile b = null)
    {
        TookOff = Landed = Ran = false;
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
                _land = Landing(way, far, a, b, 0f, false);
                float length = Mathf.Max(0.01f, Vector2.Distance(Position, _land));
                _height = HeightOf(length);
                _rise = RiseOf(length);
                _gone = 0f;
                _steep = 1f;
                AirTime = 0f;
                AirLength = length / Mathf.Max(0.01f, speed);
                InAir = TookOff = true;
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

    // in the middle of a leap it goes for another goal instead: from here, as high as it is now, over what is in the way there and
    // down onto the first open ground. one that is already coming down is over in a moment and is finished first
    public void Turn(Vector2 goal, float speed, Tile a = null, Tile b = null)
    {
        if (!InAir || _falling || Vector2.Distance(Position, _land) < _rise) return;
        Vector2 to = goal - Position;
        float far = to.magnitude;
        if (far < 0.01f) return;
        Heading = to / far;
        float up = Mathf.Min(_gone, _rise);
        _land = Landing(Heading, far, a, b, up, true);
        float length = Mathf.Max(0.01f, Vector2.Distance(Position, _land));
        // a longer leap goes higher, up from where it is
        _height = Mathf.Max(_height, HeightOf(up + length));
        _rise = Mathf.Max(_rise, RiseOf(up + length));
        _gone = (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - Hop / _height))) * _rise;
        _steep = Mathf.Max(1f, _gone / length);
        AirLength = AirTime + length / Mathf.Max(0.01f, speed);
    }

    private static float HeightOf(float length) => Mathf.Min(HighLeap, LowLeap + LeapPerTile * length);
    private static float RiseOf(float length) => Mathf.Max(0.01f, Mathf.Min(RiseTiles, length * 0.5f));

    private void Fly(float by)
    {
        Vector2 before = Position;
        Position = Vector2.MoveTowards(Position, _land, by);
        _gone += Vector2.Distance(before, Position);
        // up, level at its peak, and down as it went up
        float t = Mathf.Clamp01(Mathf.Min(_gone, Vector2.Distance(Position, _land) * _steep) / _rise);
        Hop = _height * t * (2f - t);
    }

    private void Land(Vector2 at)
    {
        Stand(at);
        Landed = true;
    }

    // something to leap over right ahead: shut ground, or ground on another height (a cliff's edge between the two)
    private bool MustLeap(Vector2 way, float far, Tile a, Tile b)
    {
        // it came down on ground it doesn't run over, under a flying insect: off it at once
        bool stuck = Shut(Position, a, b), level = High(Position);
        if (stuck && far > 0.5f) return true;
        float to = Mathf.Min(LookAhead, far);
        for (float d = Fine; ; d += Fine)
        {
            d = Mathf.Min(d, to);
            Vector2 ahead = Position + way * d;
            if ((!stuck && Shut(ahead, a, b)) || High(ahead) != level) return true;
            if (d >= to) return false;
        }
    }

    // where a leap comes down: a little onto the first open ground past what it leaps over that is long enough to land on, all on
    // one height, or the goal when that comes first. obstacle tiles next to each other are one long leap (Tommy, 2026-12-29: "add them
    // up so that the leaf assassin jumps longer"): it never comes down on one, also where nothing is drawn on it. least: not nearer
    // than this. over: it is in the air already, so the first open ground will do
    private Vector2 Landing(Vector2 way, float far, Tile a, Tile b, float least, bool over)
    {
        bool level = High(Position);
        float open = 0f, start = 0f;
        for (float d = Fine; d < far; d += Fine)
        {
            Vector2 at = Position + way * d;
            bool shut = d < least || Shut(at, a, b) || Taken(Tile.At(at), a, b), high = High(at);
            if (!over && !shut && high == level) continue;
            over = true;
            if (shut) { open = 0f; continue; }
            if (open <= 0f || high != level) { start = d; level = high; open = 0f; }
            open += Fine;
            if (open >= Clear - 0.001f) return Position + way * Mathf.Min(far, start + Past);
        }
        return Position + way * far;
    }

    // a tile with something on it, the whole of it
    private static bool Taken(Tile tile, Tile a, Tile b) => tile != a && tile != b
        && (tile.tileType == TileType.Obstacle || tile.tileType == TileType.Potted || tile.isOccupied);

    // up on a cliff, out to its drawn edge, as the range circle has it
    private static bool High(Vector2 at) => LightMask.HighAt(at);

    // half a tile, the circle every plant's collider is
    private const float PlantRadius = 0.5f;

    // ground nobody runs over: an obstacle where it is drawn, as the range circle has it (the small gaps between two are shut too),
    // one that doesn't block sight by its own collider, another plant or a pot by a plant's round collider, and the whole tile of
    // water, of a campfire and off the map, which have no shape of their own (Claude's reading). a and b: tiles that are open, but never their water: from a tile on water, the
    // Waterlily's, he leaps to land and back onto it (Tommy, 2026-12-29: "counts water as an obstacle, so jumps over it")
    public static bool Shut(Vector2 at, Tile a = null, Tile b = null)
    {
        Tile tile = Tile.At(at);
        if (tile == null) return true;
        if (tile.tileType == TileType.Water || tile.tileType == TileType.WaterPotted) return true;
        if (tile == a || tile == b) return false;
        if (LightMask.ObstacleAt(at) || tile.isHeatSource) return true;
        if (tile.tileType == TileType.Obstacle && !tile.obstacleBlocksSight)
        {
            ObstacleZone zone = tile.GetComponentInChildren<ObstacleZone>();
            return zone == null || !zone.TryGetComponent(out Collider2D shape) || shape.OverlapPoint(at);
        }
        return (tile.tileType == TileType.Potted || tile.isOccupied)
            && ((Vector2)tile.transform.position - at).sqrMagnitude <= PlantRadius * PlantRadius;
    }
}
