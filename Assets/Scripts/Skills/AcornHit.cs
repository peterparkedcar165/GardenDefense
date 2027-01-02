using System.Collections.Generic;
using UnityEngine;

// what goes off once where the Acorn Knight's sword, Buckler Bash, Guard Stance and buckler do something (Tommy's saves of 2027-01-02, GD - Acorn
// Knight Effects Prompt; the sword and the bash first on 2027-01-01): stars, rings, sparks, chips of wood and dust (AcornPiece). one of
// these for each time and body. a star or a ring goes with the body or stays at a spot, the rest is on its own once it is out. over the
// body it is on, under what stands in front of it
public class AcornHit : BodyShow
{
    private const int DustOrder = 18, RingOrder = 19, StarOrder = 20, SparkOrder = 21, ChipOrder = 22;
    private const float SparkFalls = 180f, SparkDrag = 3f, ChipFalls = 380f, ChipDrag = 2f, StartsOut = 4f;

    // his shield as he bashes and as he holds it, from his feet: to the side he faces and up
    private const float ShieldOut = 30f, ShieldUp = 20f, HeldOut = 11f, HeldUp = 20f;

    private struct Flash
    {
        public bool ring, mirrored;
        // from the body's middle, or from the spot
        public Vector2 off;
        // a star: how far it reaches, its points, which way the first one is and its lean. a ring: how far it goes from and to, how wide it is at
        // first and at the end, and how flat it lies
        public float a, b, c, d, flat;
        // age: under 0 until it starts
        public float age, life;
    }

    private struct Spark { public Vector2 at, speed; public float age, life; }

    private struct Chip { public Vector2 at, speed; public float start, turns, age, life; public int shape; }

    private static readonly Stack<AcornHit> spare = new Stack<AcornHit>();

    private BodySpot _on;
    // where its stars and rings are, if they don't go with the body
    private Vector2? _spot;
    private float _clock;
    private readonly List<Flash> _flashes = new List<Flash>();
    private readonly List<Spark> _sparks = new List<Spark>();
    private readonly List<Chip> _chips = new List<Chip>();
    private readonly IcePuffs _dust = new IcePuffs();

    // ---------- his sword ----------

    // a strike landed on this body, the how manieth of the strike. on: held for it, it lets go of it
    public static void Sword(BodySpot on, int which, bool down, bool toRight)
    {
        float size = which == 0 ? 1f : which == 1 ? 0.8f : 0.7f;
        AcornHit hit = New(on);
        hit.Star(default, 16f * size * (down ? 1f : 0.85f), 6f, down ? -2.58f : 1.78f, 0.2f, toRight);
        hit.Ring(default, 4f, 19.84f * size, 4f, 1f, 1f, 0.28f, toRight);
        hit.Throw(Mathf.RoundToInt((down ? 16 : 13) * size), on.Middle, down ? -125f : 125f, 35f, 17f / 35f, 160f, toRight);
    }

    // a glint on his blade just before a strike, whether it hits or not
    public static void Glint(Entity him, bool toRight, bool down) =>
        On(him, toRight, down ? 24f : 26f, down ? 52f : -2f).Star(default, down ? 13f : 11f, 4f, 0f, 0.2f, toRight);

    // ---------- Buckler Bash ----------

    // the middle of his shield as it strikes, in the world: the bash reaches from there
    public static Vector2 ShieldMiddle(Entity him, bool toRight) =>
        (AcornPiece.On(him, toRight, ShieldOut, ShieldUp) + new Vector2(0.5f, 0.5f)) / GlowArt.PixelsPerTile;

    // it lands, whether there is an insect or not. reach: in tiles
    public static void Bash(Entity him, bool toRight, float reach)
    {
        AcornHit hit = On(him, toRight, ShieldOut, ShieldUp);
        hit.Star(default, 32f, 8f, -0.2f, 0.24f, toRight);
        hit.Ring(default, 12f, reach * GlowArt.PixelsPerTile, 7f, 1.5f, 1f, 0.42f, toRight);
        for (int i = 0; i < 22; i++) hit.Throw(1, hit._spot.Value, i * 360f / 22f, 20f, 1f, 230f, false);
        hit.Dust(AcornPiece.On(him, toRight, ShieldOut, 4f), 16, 190f, 0.8f);
    }

    // an insect it hits, the how manieth, thrown straight away from his shield
    public static void Bashed(BodySpot on, int which, Vector2 shield, bool toRight)
    {
        AcornHit hit = New(on);
        hit.Star(default, 18f, 5f, -(0.3f + which), 0.24f, toRight);
        hit.Throw(2, on.Middle, Degrees(on.Middle - shield * GlowArt.PixelsPerTile), 57f, 0.5f, 184f, false);
    }

    // ---------- Guard Stance ----------

    public static void GuardUp(Entity him, bool toRight)
    {
        On(him, toRight, 22f, 24f).Star(default, 24f, 8f, -0.2f, 0.28f, toRight);
        AcornHit hit = On(him, toRight, 0f, 2f);
        hit.Ring(default, 12f, 48f, 6f, 1.4f, 0.45f, 0.42f, toRight);
        hit.Dust(AcornPiece.On(him, toRight, 0f, 0f), 10, 80f, 0.45f);
    }

    // a hit on his guard: sparks off his shield to the one that hit him
    public static void Guarded(Entity him, bool toRight, Vector2 by)
    {
        AcornHit hit = On(him, toRight, HeldOut, HeldUp);
        hit.Throw(16, hit._spot.Value, Degrees(by * GlowArt.PixelsPerTile - hit._spot.Value), 63f, 0.5f, 210f, false);
    }

    // ---------- his buckler ----------

    // it leaves his hand. way: where it flies, 1 long
    public static void Release(Entity him, bool toRight, Vector2 way)
    {
        AcornHit hit = On(him, toRight, 26f, 27f);
        hit.Star(default, 24f, 8f, Mathf.Atan2(way.y, way.x), 0.26f, false, 1f);
        hit.Ring(default, 6f, 24f, 5f, 1.2f, 1f, 0.3f, toRight);
        hit.Dust(AcornPiece.On(him, toRight, -4f, 0f), 12, 110f, 0.45f);
    }

    // it strikes an insect in flight. on: held for it
    public static void Struck(BodySpot on, Vector2 way)
    {
        AcornHit hit = New(on);
        Vector2 off = new Vector2(0f, 4f) - way * 6f;
        hit.Star(off, 32f, 8f, -0.2f, 0.3f, way.x > 0f);
        hit.Ring(off, 6f, 39.7f, 6f, 1.2f, 1f, 0.36f, way.x > 0f);
        hit.Ring(off, 6f, 26.9f, 6f, 1.2f, 1f, 0.36f, way.x > 0f, 0.05f);
        hit.Throw(19, on.Middle + off, Degrees(way), 74f, 0.5f, 230f, false);
        hit.Chips(on.Middle + off, 7, 170f);
    }

    // it meets the ground. rest: the spot it rests on, in the world
    public static void Landed(Entity buckler, Vector2 rest)
    {
        AcornHit hit = At(buckler, Pixel(rest) + new Vector2(0f, 1f));
        hit.Ring(default, 10f, 46f, 6f, 1.4f, 0.45f, 0.4f, false);
        hit.Dust(Pixel(rest), 16, 130f, 0.45f);
    }

    // and strikes again there, with Crashing Buckler. reach: in tiles
    public static void Crashed(Entity buckler, Vector2 rest, float reach)
    {
        AcornHit hit = At(buckler, Pixel(rest));
        hit.Ring(default, 10f, reach * GlowArt.PixelsPerTile, 11f, 2f, 1f, 0.55f, false);
        hit.Star(new Vector2(0f, 6f), 44f, 10f, -0.1f, 0.34f, false);
        hit.Dust(Pixel(rest), 22, 300f, 0.9f);
        hit.Chips(Pixel(rest) + new Vector2(0f, 4f), 12, 220f);
    }

    // an insect hits it on the path: sparks to that one
    public static void BucklerHit(Entity buckler, Vector2 rest, Vector2 by)
    {
        AcornHit hit = At(buckler, Pixel(rest) + new Vector2(0f, 9f));
        hit.Ring(default, 18f, 40f, 5f, 1.2f, 0.6f, 0.32f, false);
        Vector2 way = (by * GlowArt.PixelsPerTile - hit._spot.Value).normalized;
        hit.Throw(10, hit._spot.Value + new Vector2(way.x * 22f, way.y * 10f), Degrees(way), 57f, 0.5f, 190f, false, 0f);
    }

    // he has it back
    public static void Regained(Entity him, bool toRight)
    {
        On(him, toRight, -10f, 26f).Star(default, 24f, 8f, -0.2f, 0.3f, toRight);
        On(him, toRight, 0f, 24f).Ring(default, 10f, 36f, 5f, 1.2f, 1f, 0.36f, toRight);
    }

    // ---------- what it is made of ----------

    private static AcornHit New(BodySpot on)
    {
        AcornHit hit = spare.Count > 0 ? spare.Pop() : new AcornHit();
        hit._on = on;
        hit._spot = null;
        hit._clock = 0f;
        BodyLights.Add(hit);
        return hit;
    }

    private static AcornHit At(Entity on, Vector2 spot)
    {
        AcornHit hit = New(BodyLights.Hold(on));
        hit._spot = spot;
        return hit;
    }

    private static AcornHit On(Entity him, bool toRight, float outward, float up) => At(him, AcornPiece.On(him, toRight, outward, up));

    private static Vector2 Pixel(Vector2 world) => new Vector2(Mathf.Floor(world.x * GlowArt.PixelsPerTile), Mathf.Floor(world.y * GlowArt.PixelsPerTile));
    private static float Degrees(Vector2 way) => Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;

    private void Star(Vector2 off, float radius, float points, float turn, float life, bool mirrored, float lean = 0f) =>
        _flashes.Add(new Flash { off = off, a = radius, b = points, c = turn, d = lean, life = life, mirrored = mirrored });

    private void Ring(Vector2 off, float from, float to, float wide, float wideAtEnd, float flat, float life, bool mirrored, float late = 0f) =>
        _flashes.Add(new Flash { ring = true, off = off, a = from, b = to, c = wide, d = wideAtEnd, flat = flat, life = life, age = -late, mirrored = mirrored });

    // way, spread: in degrees, every second one only so much of the spread off the way. mirrored: to his right
    private void Throw(int count, Vector2 middle, float way, float spread, float halfOnly, float speed, bool mirrored, float startsOut = StartsOut)
    {
        for (int i = 0; i < count; i++)
        {
            float off = spread * (i % 2 == 0 ? halfOnly : 1f), a = (way + Random.Range(-off, off)) * Mathf.Deg2Rad;
            Vector2 goes = new Vector2((mirrored ? -1f : 1f) * Mathf.Cos(a), Mathf.Sin(a));
            _sparks.Add(new Spark { at = middle + new Vector2(0.5f, 0.5f) + goes * startsOut, speed = goes * (speed * Random.Range(0.45f, 1.25f)), life = Random.Range(0.18f, 0.5f) });
        }
    }

    private void Chips(Vector2 middle, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), v = speed * Random.Range(0.35f, 1f);
            _chips.Add(new Chip
            {
                at = middle, speed = new Vector2(Mathf.Cos(a) * v, Mathf.Sin(a) * v * 0.85f + 60f), shape = Random.Range(0, 3), start = Random.Range(0f, 4f),
                turns = Random.Range(3f, 8f) * (Random.value < 0.5f ? -1f : 1f), life = Random.Range(0.45f, 0.85f)
            });
        }
    }

    // flat: how much of it goes up and down
    private void Dust(Vector2 middle, int count, float speed, float flat)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i + Random.value) / count * Mathf.PI * 2f, v = speed * Random.Range(0.5f, 1f);
            Vector2 way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            _dust.Add(middle + new Vector2(way.x * 8f, way.y * 4f), new Vector2(way.x * v, way.y * v * flat + 8f), 3.6f, Random.Range(4f, 8.5f), Random.Range(0.4f, 0.8f), 0.95f);
        }
    }

    // ---------- every frame ----------

    public override bool Step(float seconds)
    {
        _clock += seconds;
        for (int i = _flashes.Count - 1; i >= 0; i--)
        {
            Flash one = _flashes[i];
            one.age += seconds;
            if (one.age < one.life) _flashes[i] = one;
            else _flashes.RemoveAt(i);
        }
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            Spark one = _sparks[i];
            one.age += seconds;
            Fly(ref one.at, ref one.speed, SparkFalls, SparkDrag, seconds);
            if (one.age < one.life) { _sparks[i] = one; continue; }
            _sparks[i] = _sparks[_sparks.Count - 1];
            _sparks.RemoveAt(_sparks.Count - 1);
        }
        for (int i = _chips.Count - 1; i >= 0; i--)
        {
            Chip one = _chips[i];
            one.age += seconds;
            Fly(ref one.at, ref one.speed, ChipFalls, ChipDrag, seconds);
            if (one.age < one.life) { _chips[i] = one; continue; }
            _chips[i] = _chips[_chips.Count - 1];
            _chips.RemoveAt(_chips.Count - 1);
        }
        _dust.Step(seconds);
        return _flashes.Count > 0 || _sparks.Count > 0 || _chips.Count > 0 || _dust.Count > 0;
    }

    private static void Fly(ref Vector2 at, ref Vector2 speed, float falls, float drag, float seconds)
    {
        speed.y -= falls * seconds;
        speed *= Mathf.Max(0f, 1f - drag * seconds);
        at += speed * seconds;
    }

    public override void Draw()
    {
        AcornPiece.Dust(_on, true, DustOrder, _dust, _clock);
        foreach (Flash one in _flashes)
        {
            if (one.age < 0f) continue;
            float v = one.age / one.life, far = AcornPiece.Out(v);
            Vector2 at = (_spot ?? _on.Middle) + one.off;
            if (one.ring) AcornPiece.Ring(_on, RingOrder, at, Mathf.Lerp(one.a, one.b, far), Mathf.Lerp(one.c, one.d, v), v, one.flat, one.mirrored);
            else AcornPiece.Star(_on, StarOrder, at, one.a, one.b, one.c, v, one.d, one.mirrored);
        }
        foreach (Spark one in _sparks) AcornPiece.Spark(_on, SparkOrder, one.at, one.speed, Mathf.SmoothStep(0f, 1f, (1f - one.age / one.life) / 0.55f));
        foreach (Chip one in _chips)
            AcornPiece.Bit(_on, true, ChipOrder, AcornPiece.ChipRow + 4 * one.shape + (Mathf.FloorToInt(one.start + one.turns * one.age) & 3), one.at, Mathf.Min(1f, (1f - one.age / one.life) / 0.25f));
    }

    public override void End()
    {
        BodyLights.Release(ref _on);
        spare.Push(this);
    }
}
