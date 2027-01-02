using System.Collections.Generic;
using UnityEngine;

// what elemental reactions look like on one insect (Tommy's nine saves, 2027-01-02, GD - Elemental Reactions Prompt): the two balls that fly in and the
// rings as they touch, and for as long as they are on it Freeze, Frostbite, Fracture, Brittle, Steam, Sludge, Corrosion and a Windshear's blades. one
// for each insect with everything that is on it. its body wears the colours (BodySpot.React), the rest is light round it
// (ReactionPiece). what comes off it starts on its body and doesn't follow it. it goes by the effects the insect has right now, so one that is
// renewed goes on as it was. a Wood Ant's Corrosion on a plant looks the same (the prompt's proposal)
public class ReactionLight : BodyShow
{
    private const string Sheet = "Reactions/ReactionBits";
    private const int Hangs = 5;
    private const float EndSeconds = 0.3f, ComeSeconds = 0.22f;
    // the wave of colour and the rings once the balls have touched
    private const float WashSeconds = 0.6f, RingSeconds = 0.4f;
    // a Sludge that is used up at once stays to be seen this long (the prompt's proposal)
    private const float SludgeStaysSeconds = 4f;
    // at most one star every so often for the hits Brittle adds to (the prompt's proposal) and for crits on a Fracture (claude's pick)
    private const float StarEvery = 0.1f;
    // how far out on its body things come off it, as a share of half of what is drawn of it
    private const float OnBody = 0.8f, InFracture = 0.6f;
    // over what else is on the body, and the balls that are behind it
    private const int SteamOrder = 30, SmokeOrder = 31, BitOrder = 32, RingOrder = 34, StarOrder = 35, BladeOrder = 36, BallOrder = 37, BehindOrder = 24;
    // the frost under it is on the ground, over an aloe vera's puddle
    private const string GroundLayer = "Non-Colliders_Ground";
    private const int FrostOrder = 21;

    private enum Shape { Star, Ring, Blade }

    private struct Flash
    {
        public Shape shape;
        // from the middle of its body
        public Vector2 off;
        // a star: how far it reaches, its points and which way the first one is. a ring: how far it goes from and to, and how wide it is at first.
        // a blade: which of the two
        public float a, b, c;
        public int colour;
        // age: under 0 until it starts
        public float age, life;
    }

    private enum Kind { IceSparkle, FireSparkle, Flake, WaterBubble, PoisonBubble, AcidBubble, Drop, Chip }

    private struct Bit
    {
        public Kind kind;
        // in game pixels in the world. start: of a flake's sway or a chip's turn. turns: quarters a second. shape: of a chip
        public Vector2 at, speed;
        public float big, drag, falls, start, turns, age, life;
        public int shape;
    }

    private struct Pair
    {
        public ReactionFlight flight;
        // since the balls touched, under 0 before
        public float since;
    }

    private static readonly Dictionary<Entity, ReactionLight> byBody = new Dictionary<Entity, ReactionLight>();
    private static readonly Stack<ReactionLight> spare = new Stack<ReactionLight>();
    private static readonly bool[] has = new bool[ReactionNumbers.Count];

    private readonly ReactionNumbers _numbers = new ReactionNumbers();
    private readonly ReactionPuffs _steam = new ReactionPuffs(), _smoke = new ReactionPuffs();
    private readonly List<Pair> _pairs = new List<Pair>();
    private readonly List<Flash> _flashes = new List<Flash>();
    private readonly List<Bit> _bits = new List<Bit>();
    private BodySpot _on;
    private PixelLight _frost;
    private Vector2 _frostAt;
    // a whole number of its own, the same each time something is on it
    private float _seed, _clock, _sludgeStays;
    // what is due of each thing that comes off it all the time
    private float _sparkleDue, _crackDue, _steamDue, _waterDue, _dropDue, _smokeDue, _acidDue;

    public static void Forget() => byBody.Clear();

    public static void Load()
    {
        ReactionPiece.Load();
        GlowArt.Sheet(Sheet);
    }

    private static ReactionLight On(Entity on)
    {
        // held first: the first one of a level forgets the last level's
        BodySpot spot = BodyLights.Hold(on);
        if (byBody.TryGetValue(on, out ReactionLight light))
        {
            BodyLights.Release(ref spot);
            return light;
        }
        light = spare.Count > 0 ? spare.Pop() : new ReactionLight();
        light.Begin(spot);
        byBody[on] = light;
        BodyLights.Add(light);
        return light;
    }

    private void Begin(BodySpot spot)
    {
        _on = spot;
        for (int i = 0; i < ReactionNumbers.Count; i++)
        {
            _numbers.age[i] = -1f;
            _numbers.left[i] = 0f;
        }
        _numbers.sinceCrit = _numbers.sinceBrittleHit = _numbers.sinceArmor = _numbers.meeting = 9f;
        _numbers.brittleHits = 0;
        _seed = Mathf.Abs(spot.on.GetHashCode() % 100);
        _clock = _sludgeStays = 0f;
        _sparkleDue = _crackDue = _steamDue = _waterDue = _dropDue = _smokeDue = _acidDue = 0f;
    }

    // ---------- what tells it ----------

    // two primers met (ReactionFlights)
    public static void Fly(ReactionFlight flight) => On(flight.insect)._pairs.Add(new Pair { flight = flight, since = -ReactionMeeting.Seconds });

    // an effect was put on something (Entity.ApplyEffect)
    public static void Applied(Entity on, StatusEffect effect)
    {
        if (on != null && Which(effect) >= 0) On(on);
    }

    // a critical hit on one with a Fracture
    public static void Crit(Entity on)
    {
        if (ReferenceEquals(on, null) || !byBody.TryGetValue(on, out ReactionLight light)) return;
        if (light._numbers.sinceCrit >= StarEvery) light.Star(default, 17f, 4f, 0.78f, ReactionPiece.Fire, 0.24f);
        light._numbers.sinceCrit = 0f;
    }

    // a hit Brittle adds to
    public static void BrittleHit(Entity on)
    {
        if (ReferenceEquals(on, null) || !byBody.TryGetValue(on, out ReactionLight light)) return;
        if (light._numbers.sinceBrittleHit >= StarEvery) light.Star(new Vector2(-4f, 2f), 23f, 6f, 0.4f, ReactionPiece.Glass, 0.24f);
        light._numbers.sinceBrittleHit = 0f;
        light._numbers.brittleHits++;
    }

    // Corrosion takes a second's armor
    public static void ArmorTaken(Entity on)
    {
        if (ReferenceEquals(on, null) || !byBody.TryGetValue(on, out ReactionLight light)) return;
        light._numbers.sinceArmor = 0f;
        for (int i = 0; i < 6; i++)
        {
            Vector2 way = Any();
            float speed = Random.Range(42f, 120f);
            light._bits.Add(new Bit
            {
                kind = Kind.Chip, at = light.Middle + new Vector2(0f, 3f), speed = new Vector2(way.x * speed, way.y * speed * 0.85f + 70f), drag = 2f, falls = 360f,
                start = Random.Range(0f, 4f), turns = Random.Range(3f, 8f) * (Random.value < 0.5f ? -1f : 1f), shape = Random.Range(0, 3), life = Random.Range(0.5f, 0.85f)
            });
        }
    }

    // a Sludge that is used up as it lands
    public static void SludgeUsedUp(Entity on)
    {
        if (on != null) On(on)._sludgeStays = SludgeStaysSeconds;
    }

    // the first hit of a Windshear lands now, whatever becomes of the insect. used: the element that is in the second one
    public static void Windshear(Entity on, ElementalType used)
    {
        if (on == null) return;
        ReactionLight light = On(on);
        int colour = ReactionPiece.Colour(used);
        light._flashes.Add(new Flash { shape = Shape.Blade, a = 0f, life = 0.3f });
        light._flashes.Add(new Flash { shape = Shape.Blade, a = 1f, life = 0.3f, age = -0.04f });
        light.Star(default, 32f, 8f, 0.2f, colour, 0.3f, 0.09f);
        light.Ring(6f, 32f, 5f, colour, 0.36f, 0.09f);
    }

    private static int Which(StatusEffect effect) => effect switch
    {
        FreezeEffect => ReactionNumbers.Freeze,
        FrostbiteEffect => ReactionNumbers.Frostbite,
        FractureEffect => ReactionNumbers.Fracture,
        BrittleEffect => ReactionNumbers.Brittle,
        SteamEffect => ReactionNumbers.Steam,
        SludgeEffect => ReactionNumbers.Sludge,
        CorrosionEffect => ReactionNumbers.Corrosion,
        _ => -1
    };

    private void Star(Vector2 off, float radius, float points, float turn, int colour, float life, float late = 0f) =>
        _flashes.Add(new Flash { shape = Shape.Star, off = off, a = radius, b = points, c = turn, colour = colour, life = life, age = -late });

    private void Ring(float from, float to, float wide, int colour, float life, float late) =>
        _flashes.Add(new Flash { shape = Shape.Ring, a = from, b = to, c = wide, colour = colour, life = life, age = -late });

    // ---------- every frame ----------

    // the middle of the pixel its body's middle is in
    private Vector2 Middle => _on.Middle + new Vector2(0.5f, 0.5f);

    private static Vector2 Any()
    {
        float a = Random.Range(0f, Mathf.PI * 2f);
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    // anywhere on its body
    private Vector2 Spot(float share) => Middle + Vector2.Scale(Random.insideUnitCircle * share, _on.Size * 0.5f);

    // how many of something that comes so many times a second come now
    private static int Due(ref float due, float aSecond, float seconds)
    {
        due += aSecond * seconds;
        int now = (int)due;
        due -= now;
        return now;
    }

    public override bool Step(float seconds)
    {
        _clock += seconds;
        bool alive = Rhodiola.Alive(_on.on);
        _sludgeStays = alive ? Mathf.Max(0f, _sludgeStays - seconds) : 0f;
        for (int i = 0; i < has.Length; i++) has[i] = false;
        if (alive)
            foreach (StatusEffect effect in _on.on.activeEffects)
            {
                int which = Which(effect);
                if (which >= 0) has[which] = true;
            }
        has[ReactionNumbers.Sludge] |= _sludgeStays > 0f;

        _numbers.sinceCrit += seconds;
        _numbers.sinceBrittleHit += seconds;
        _numbers.sinceArmor += seconds;
        _numbers.reach = Mathf.Max(43f, _on.Size.x * 0.5f + _on.Size.y * 0.35f);
        bool any = false;
        for (int i = 0; i < ReactionNumbers.Count; i++)
        {
            if (has[i])
            {
                // one that comes again while the last one goes starts anew
                if (_numbers.left[i] < 1f)
                {
                    _numbers.age[i] = 0f;
                    _numbers.left[i] = 1f;
                    Starts(i);
                }
                else _numbers.age[i] += seconds;
                Comes(i, seconds);
            }
            else if (_numbers.age[i] >= 0f)
            {
                _numbers.age[i] += seconds;
                _numbers.left[i] -= seconds / EndSeconds;
                if (_numbers.left[i] <= 0f) { _numbers.age[i] = -1f; _numbers.left[i] = 0f; }
            }
            any |= _numbers.age[i] >= 0f;
        }
        StepPairs(seconds);
        _steam.Step(seconds);
        _smoke.Step(seconds);
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            Flash one = _flashes[i];
            one.age += seconds;
            if (one.age < one.life) _flashes[i] = one;
            else _flashes.RemoveAt(i);
        }
        for (int i = _bits.Count - 1; i >= 0; i--)
        {
            Bit one = _bits[i];
            if (Move(ref one, seconds)) { _bits[i] = one; continue; }
            _bits[i] = _bits[_bits.Count - 1];
            _bits.RemoveAt(_bits.Count - 1);
        }
        return any || _pairs.Count > 0 || _flashes.Count > 0 || _bits.Count > 0 || _steam.Count > 0 || _smoke.Count > 0;
    }

    private void StepPairs(float seconds)
    {
        _numbers.meeting = 9f;
        for (int i = 0; i < _pairs.Count; i++)
        {
            Pair one = _pairs[i];
            bool flying = one.flight.state == ReactionFlight.State.Flying;
            one.since = flying ? one.flight.age - ReactionMeeting.Seconds : one.since < 0f ? 0f : one.since + seconds;
            // the insect is gone before they touched it: so are the balls
            if (one.flight.state == ReactionFlight.State.Dropped || one.since >= WashSeconds)
            {
                ReactionFlights.Free(one.flight);
                _pairs.RemoveAt(i--);
                continue;
            }
            _pairs[i] = one;
            // of two meetings the later one colours it as soon as its balls are close
            if (one.since <= -0.12f) continue;
            _numbers.meeting = one.since;
            _numbers.first = ReactionPiece.Colour(one.flight.first);
            _numbers.second = ReactionPiece.Colour(one.flight.second);
        }
    }

    // as the reaction begins
    private void Starts(int which)
    {
        switch (which)
        {
            case ReactionNumbers.Fracture:
                _numbers.sinceCrit = 9f;
                Star(default, 32f, 8f, 0.1f, ReactionPiece.Ice, 0.3f);
                Ring(5f, 32f, 4f, ReactionPiece.Fire, 0.34f, 0.05f);
                break;
            case ReactionNumbers.Brittle:
                _numbers.sinceBrittleHit = 9f;
                _numbers.brittleHits = 0;
                break;
            case ReactionNumbers.Steam:
                for (int i = 0; i < 6; i++)
                {
                    float a = (i + Random.value) / 6f * Mathf.PI * 2f, speed = Random.Range(30f, 130f);
                    Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    _steam.Add(Middle + new Vector2(way.x * 8f, way.y * 6f), new Vector2(way.x * speed, way.y * speed * 0.7f + 24f), 3f, 20f, 1f,
                        Random.Range(8.4f, 16.2f), Random.Range(0.5f, 1.1f), 0.95f);
                }
                break;
            case ReactionNumbers.Corrosion:
                _numbers.sinceArmor = 9f;
                break;
        }
    }

    // what comes off it all the time
    private void Comes(int which, float seconds)
    {
        switch (which)
        {
            case ReactionNumbers.Freeze:
                if (_numbers.age[which] < 0.3f) break;
                for (int due = Due(ref _sparkleDue, 7f, seconds); due > 0; due--)
                {
                    _bits.Add(new Bit { kind = Kind.IceSparkle, at = Spot(OnBody), big = Random.Range(0.5f, 1f), life = Random.Range(0.25f, 0.5f) });
                }
                break;
            case ReactionNumbers.Fracture:
                for (int due = Due(ref _crackDue, 10f, seconds); due > 0; due--)
                {
                    _bits.Add(Random.value < 0.5f
                        ? new Bit { kind = Kind.FireSparkle, at = Spot(InFracture), speed = new Vector2(Random.Range(-12f, 12f), Random.Range(16f, 44f)), big = Random.Range(0.4f, 0.9f), life = Random.Range(0.5f, 1f) }
                        : new Bit
                        {
                            kind = Kind.Flake, at = Spot(InFracture), speed = new Vector2(Random.Range(-8f, 8f), -Random.Range(10f, 26f)), big = Random.Range(0f, 0.6f),
                            start = Random.Range(0f, Mathf.PI * 2f), life = Random.Range(0.5f, 1f)
                        });
                }
                break;
            case ReactionNumbers.Steam:
                for (int due = Due(ref _steamDue, 12f, seconds); due > 0; due--)
                {
                    _steam.Add(Spot(OnBody) + new Vector2(0f, 4f), new Vector2(Random.Range(-8f, 8f), Random.Range(16f, 38f)), 0.5f, 0f, 1.4f, Random.Range(5.4f, 12f),
                        Random.Range(0.7f, 1.4f), Random.Range(0.55f, 0.9f));
                }
                for (int due = Due(ref _waterDue, 8f, seconds); due > 0; due--)
                {
                    Bubble(Kind.WaterBubble, 4f, 16f, 0.3f, 0.6f);
                }
                break;
            case ReactionNumbers.Sludge:
                for (int due = Due(ref _dropDue, 6f, seconds); due > 0; due--)
                {
                    Vector2 half = _on.Size * 0.5f;
                    bool flies = _on.on is Insect insect && insect.isFlying;
                    _bits.Add(new Bit
                    {
                        kind = Kind.Drop, at = Middle + new Vector2(Random.Range(-OnBody, OnBody) * half.x, -0.35f * half.y), speed = new Vector2(0f, -Random.Range(0f, 8f)),
                        falls = 170f, big = Random.Range(0.4f, 1f), life = flies ? 0.9f : Random.Range(0.45f, 0.6f)
                    });
                }
                break;
            case ReactionNumbers.Corrosion:
                for (int due = Due(ref _smokeDue, 16f, seconds); due > 0; due--)
                {
                    _smoke.Add(Spot(OnBody) + new Vector2(0f, 4f), new Vector2(Random.Range(-8f, 8f), Random.Range(18f, 40f)), 0.5f, 0f, 1.3f, Random.Range(3.5f, 8f),
                        Random.Range(0.5f, 1f), Random.Range(0.5f, 0.85f));
                }
                for (int due = Due(ref _acidDue, 9f, seconds); due > 0; due--)
                {
                    Bubble(Random.value < 0.6f ? Kind.PoisonBubble : Kind.AcidBubble, 3f, 12f, 0.35f, 0.7f);
                }
                break;
        }
    }

    private void Bubble(Kind kind, float slow, float fast, float shortest, float longest) =>
        _bits.Add(new Bit { kind = kind, at = Spot(OnBody), speed = new Vector2(0f, Random.Range(slow, fast)), big = Random.Range(0.3f, 1f), life = Random.Range(shortest, longest) });

    private static bool Move(ref Bit one, float seconds)
    {
        one.age += seconds;
        if (one.age >= one.life) return false;
        one.speed.y -= one.falls * seconds;
        one.speed *= Mathf.Max(0f, 1f - one.drag * seconds);
        one.at += one.speed * seconds;
        if (one.kind == Kind.Flake) one.at.x += 9f * Mathf.Cos(one.start + 5f * one.age) * seconds;
        return true;
    }

    private static float S(float z) => Mathf.SmoothStep(0f, 1f, z);

    public override void Draw()
    {
        if (_numbers.Work(Time.time, _seed)) _on.React(_numbers, _seed);
        DrawFrost();
        ReactionPiece.Fog(_on, SteamOrder, _steam, _clock, false);
        ReactionPiece.Fog(_on, SmokeOrder, _smoke, _clock, true);
        foreach (Bit one in _bits) Draw(one);
        foreach (Flash one in _flashes)
            if (one.age >= 0f) Draw(one);
        foreach (Pair one in _pairs)
        {
            int first = ReactionPiece.Colour(one.flight.first), second = ReactionPiece.Colour(one.flight.second);
            if (one.since < 0f)
            {
                float u = Mathf.Clamp01(1f + one.since / ReactionMeeting.Seconds);
                for (int which = 0; which < 2; which++)
                {
                    bool behind = ReactionMeeting.Behind(which, u);
                    ReactionPiece.Ball(_on, !behind, behind ? BehindOrder : BallOrder, which, u, which == 0 ? first : second);
                }
            }
            else if (one.since < RingSeconds)
            {
                float v = one.since / RingSeconds, r = Mathf.Lerp(5f, 28f, 1f - Mathf.Pow(1f - v, 2.2f)), w = Mathf.Lerp(5f, 1.2f, v);
                ReactionPiece.Ring(_on, RingOrder, r, w, v, first);
                ReactionPiece.Ring(_on, RingOrder + 1, 0.72f * r, 0.8f * w, v, second);
            }
        }
    }

    private void Draw(in Flash one)
    {
        float v = one.age / one.life;
        switch (one.shape)
        {
            case Shape.Star: ReactionPiece.Star(_on, StarOrder, one.off, one.a, one.b, one.c, v, one.colour); break;
            case Shape.Ring: ReactionPiece.Ring(_on, RingOrder, Mathf.Lerp(one.a, one.b, 1f - Mathf.Pow(1f - v, 2.2f)), Mathf.Lerp(one.c, 1.2f, v), v, one.colour); break;
            default: ReactionPiece.Blade(_on, BladeOrder, one.a, v); break;
        }
    }

    private void Draw(in Bit one)
    {
        float v = one.age / one.life, left = 1f - v, solid, z;
        int row;
        switch (one.kind)
        {
            case Kind.IceSparkle:
            case Kind.FireSparkle:
                z = one.big * Mathf.Sin(Mathf.PI * v);
                row = (one.kind == Kind.IceSparkle ? 0 : 3) + (z > 0.75f ? 0 : z > 0.4f ? 1 : 2);
                solid = 1f;
                break;
            case Kind.Flake:
                row = one.big > 0.33f ? 6 : 7;
                solid = Mathf.Min(1f, left / 0.35f) * Mathf.Min(1f, v / 0.08f);
                break;
            case Kind.Drop:
                z = one.big * (1f - 0.4f * v);
                row = z > 0.66f ? 17 : z > 0.33f ? 18 : 19;
                solid = S(left / 0.4f);
                break;
            case Kind.Chip:
                row = 20 + 4 * one.shape + (Mathf.FloorToInt(one.start + one.turns * one.age) & 3);
                solid = Mathf.Min(1f, left / 0.25f);
                break;
            default:
                row = (one.kind == Kind.WaterBubble ? 8 : one.kind == Kind.PoisonBubble ? 11 : 14) + (one.big > 0.75f ? 0 : one.big > 0.35f ? 1 : 2);
                solid = 0.95f * S(left / 0.4f);
                break;
        }
        if (solid > 0f) _on.Spark(GlowArt.Sheet(Sheet), row, one.at, Hangs, true, BitOrder, ReactionPiece.BitLook).color = new Color(1f, 1f, 1f, solid);
    }

    // the frost on the ground at its shadow
    private void DrawFrost()
    {
        float there = _numbers.age[ReactionNumbers.Frostbite] < 0f ? 0f : S(_numbers.age[ReactionNumbers.Frostbite] / ComeSeconds) * S(_numbers.left[ReactionNumbers.Frostbite]);
        if (there <= 0f)
        {
            if (_frost != null) _frost.drawn.enabled = false;
            return;
        }
        if (_on.on is Insect insect && insect != null) _frostAt = (Vector2)insect.ShadowMiddle * GlowArt.PixelsPerTile;
        if (_frost == null || _frost.drawn == null)
        {
            // the last one went with its level
            _frost?.Gone();
            _frost = ReactionPiece.Frost(SortingLayer.NameToID(GroundLayer), FrostOrder);
        }
        if (_frost == null) return;
        ReactionPiece.Frost(_frost, _frostAt, there);
        _frost.drawn.enabled = _on.Seen;
    }

    public override void End()
    {
        // not ==: the insect may be gone already, which reads as null but still has its place here
        if (byBody.TryGetValue(_on.on, out ReactionLight light) && light == this) byBody.Remove(_on.on);
        BodyLights.Release(ref _on);
        if (_frost != null && _frost.drawn != null) _frost.drawn.enabled = false;
        spare.Push(this);
    }
}
