using System.Collections.Generic;
using UnityEngine;

// the Leaf Assassin's cuts in the world (Tommy, 2027-01-02, GD - Leaf Assassin Cuts Prompt, his Double strike 1, Backstab 2, Blink strike 1 and Thousand cuts 1:
// "for the colors, we're making them all violet"): each strike's cut, its star and its sparks stay where it landed, and the shadow of smoke
// is round his tile while Thousand Cuts run (LeafShade). places and speeds are in game pixels, up is up. one a level, game time,
// everything kept and used again
[DefaultExecutionOrder(213)]
public class LeafLights : MonoBehaviour
{
    private const string Sheet = "LeafAssassin/LeafBits";
    // how far left of and under its pixel a cell of his sheet starts
    private const int Hangs = 3;
    // over every body and the smoke, under the health bars
    private const string Layer = "Plants";
    private const int RingOrder = 41, CutOrder = 42, StarOrder = 43, ShardOrder = 44, SparkOrder = 45;
    // what his sparks lose of their speed a second, and how much faster they fall each second
    private const float Drag = 3.2f, Falls = 140f;

    private enum Kind { Cut, Star, Ring, Shard }

    private struct Flash
    {
        public Kind kind;
        public LeafPiece piece;
        // the pixel it is round, and a cut's two ends from there. a: the way a shard flies, 1 long
        public Vector2 middle, a, b;
        // size: how thick a cut is, how far a star reaches, or how big a shard is
        public float size, points, turn, age, life;
        // a shard's: how fast and how long it is, and how far over the middle it starts
        public float speed, length, up;
    }

    private struct Spark
    {
        public SpriteRenderer drawn;
        public Vector2 at, speed;
        public float big, age, life;
    }

    private static LeafLights shared;
    private static Material sparkLook;

    private readonly List<Flash> flashes = new List<Flash>();
    private readonly List<Spark> sparks = new List<Spark>();
    private readonly List<LeafShade> shades = new List<LeafShade>();
    private readonly Stack<LeafPiece> sparePieces = new Stack<LeafPiece>();
    private readonly Stack<SpriteRenderer> spareSparks = new Stack<SpriteRenderer>();
    private readonly Stack<LeafShade> spareShades = new Stack<LeafShade>();
    private Sprite[] cells;
    private int layer;
    private float clock;

    private static LeafLights Shared => shared != null ? shared
        : shared = new GameObject("LeafLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<LeafLights>();

    private void Awake() => layer = SortingLayer.NameToID(Layer);

    public static void Load()
    {
        LeafPiece.Load();
        LeafShade.Load();
        GlowArt.Sheet(Sheet);
        if (sparkLook == null) sparkLook = Resources.Load<Material>("LeafAssassinBit");
    }

    // ---------- his strikes ----------

    // his attack, each of its two strikes, as it lands. fromLeft: he is on the insect's left. everything in here is for him on its right
    // and mirrored on its left
    public static void DoubleStrike(Insect insect, bool fromLeft, bool second)
    {
        if (!BodySpot.Shows(insect)) return;
        LeafLights all = Shared;
        float side = fromLeft ? -1f : 1f, high = second ? -13.5f : 13.5f;
        Vector2 middle = Pixel(insect.GetAimPoint(), 6f * side), a = new Vector2(16f * side, high), b = -a;
        all.Cut(middle, a, b, 4f, 0.24f);
        all.Star(middle, 25f, 4f, Turned(second ? 1.5f : 0.5f, fromLeft), 0.22f);
        all.Burst(middle, 24, b - a, 0.6f, 230f);
    }

    // on top of that for a strike from behind (Tommy: "add some extra particle options for when a backstab is dealt", his Backstab 2): a bigger star, and shards and more
    // sparks that fly out of the insect's front, away from him
    public static void Backstab(Insect insect, bool fromLeft, bool second)
    {
        if (!BodySpot.Shows(insect)) return;
        LeafLights all = Shared;
        float away = fromLeft ? 1f : -1f;
        Vector2 middle = Pixel(insect.GetAimPoint(), -4f * away);
        all.Star(middle, 46f, 8f, Turned(second ? 1.2f : 0.2f, fromLeft), 0.28f);
        for (int i = 0; i < 14; i++)
        {
            float g = Random.Range(-0.62f, 0.62f);
            all.Add(new Flash
            {
                kind = Kind.Shard, middle = middle, a = new Vector2(Mathf.Cos(g) * away, Mathf.Sin(g)), life = 0.41f, size = Random.Range(0.6f, 1f),
                speed = Random.Range(150f, 420f), length = Random.Range(5f, 13f), up = Random.Range(-5f, 5f)
            }, ShardOrder);
        }
        all.Burst(middle + new Vector2(6f * away, 0f), 24, new Vector2(away, 0f), 0.5f, 380f);
    }

    // his Special, as it strikes a flyer. it stays there while the flyer falls
    public static void FlyerStrike(Insect flyer, Vector2 way)
    {
        if (!BodySpot.Shows(flyer)) return;
        LeafLights all = Shared;
        bool fromLeft = way.x > 0f;
        float side = fromLeft ? -1f : 1f;
        Vector2 middle = Pixel(flyer.GetAimPoint());
        all.Cut(middle, new Vector2(27f * side, -2f), new Vector2(-37f * side, 1f), 6f, 0.24f);
        all.Cut(middle, new Vector2(19f * side, 5f), new Vector2(-19f * side, 6f), 1.8f, 0.19f);
        all.Cut(middle, new Vector2(19f * side, -9f), new Vector2(-19f * side, -4f), 1.8f, 0.19f);
        all.Star(middle, 32f, 6f, Turned(0f, fromLeft), 0.26f);
        all.Add(new Flash { kind = Kind.Ring, middle = middle, life = 0.32f }, RingOrder);
        all.Burst(middle, 32, way, 0.8f, 260f);
    }

    // one strike of Thousand Cuts, his own or a shadow clone's. way: where he dashes, 1 long
    private const float CutReach = 55f;

    public static void Through(Insect insect, Vector2 way)
    {
        if (!BodySpot.Shows(insect)) return;
        LeafLights all = Shared;
        Vector2 middle = Pixel(insect.GetAimPoint());
        all.Cut(middle, way * -CutReach, way * CutReach, 5f, 0.5f);
        // turned another way each time, and never with a point straight to the left, where his star of five has its seam
        float point = Mathf.PI * 2f / 5f;
        all.Star(middle, 21f, 5f, Mathf.PI + point * (Random.Range(0, 5) + 0.5f) + Random.Range(-0.45f, 0.45f), 0.22f);
        all.Burst(middle, 6, way, 0.7f, 240f);
    }

    // the shadow of smoke, from his cast until his Thousand Cuts are over. cast again before that, the one that is there stays (claude's reading)
    public static void Shade(LeafAssassin of)
    {
        LeafLights all = Shared;
        foreach (LeafShade one in all.shades)
            if (one.IsOf(of)) return;
        LeafShade shade = all.spareShades.Count > 0 ? all.spareShades.Pop() : new LeafShade(all.transform);
        shade.Begin(of);
        all.shades.Add(shade);
    }

    // the pixel a place is in, this many pixels to the right of it
    private static Vector2 Pixel(Vector3 at, float right = 0f) =>
        new Vector2(Mathf.Floor(at.x * GlowArt.PixelsPerTile + right), Mathf.Floor(at.y * GlowArt.PixelsPerTile));

    // a star's turn, mirrored from left to right or not
    private static float Turned(float turn, bool mirrored) => mirrored ? Mathf.PI - turn : turn;

    private void Cut(Vector2 middle, Vector2 a, Vector2 b, float thick, float life) =>
        Add(new Flash { kind = Kind.Cut, middle = middle, a = a, b = b, size = thick, life = life }, CutOrder);

    private void Star(Vector2 middle, float radius, float points, float turn, float life) =>
        Add(new Flash { kind = Kind.Star, middle = middle, size = radius, points = points, turn = turn, life = life }, StarOrder);

    private void Add(Flash one, int order)
    {
        one.piece = sparePieces.Count > 0 ? sparePieces.Pop() : new LeafPiece(transform);
        one.piece.Sort(layer, order);
        flashes.Add(one);
    }

    // sparks the way something goes, give or take this angle in radians
    private void Burst(Vector2 middle, int count, Vector2 way, float spread, float speed)
    {
        float along = Mathf.Atan2(way.y, way.x);
        for (int i = 0; i < count; i++)
        {
            float a = along + Random.Range(-spread, spread), s = speed * Random.Range(0.35f, 1f);
            SpriteRenderer drawn = spareSparks.Count > 0 ? spareSparks.Pop() : GlowArt.Make("Spark", transform, layer, gameObject.layer, sparkLook);
            drawn.sortingOrder = SparkOrder;
            sparks.Add(new Spark
            {
                drawn = drawn, at = middle + new Vector2(0.5f, 0.5f), speed = new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a) * s + 16f),
                big = Random.Range(0.4f, 1f), life = Random.Range(0.2f, 0.45f)
            });
        }
    }

    // ---------- every frame ----------

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        cells = GlowArt.Sheet(Sheet);
        for (int i = shades.Count - 1; i >= 0; i--)
        {
            if (shades[i].Step(seconds, clock)) continue;
            spareShades.Push(shades[i]);
            shades.RemoveAt(i);
        }
        for (int i = flashes.Count - 1; i >= 0; i--)
        {
            Flash one = flashes[i];
            if (one.age < one.life)
            {
                Draw(one);
                one.age += seconds;
                flashes[i] = one;
                continue;
            }
            one.piece.Hide();
            sparePieces.Push(one.piece);
            flashes.RemoveAt(i);
        }
        for (int i = sparks.Count - 1; i >= 0; i--)
        {
            Spark one = sparks[i];
            if (Move(ref one, seconds)) { sparks[i] = one; continue; }
            one.drawn.enabled = false;
            spareSparks.Push(one.drawn);
            sparks[i] = sparks[sparks.Count - 1];
            sparks.RemoveAt(sparks.Count - 1);
        }
    }

    private static void Draw(in Flash one)
    {
        float v = one.age / one.life;
        if (one.kind == Kind.Cut) one.piece.Cut(one.middle, one.a, one.b, one.size, v);
        else if (one.kind == Kind.Star) one.piece.Star(one.middle, one.size, one.points, one.turn, v);
        else if (one.kind == Kind.Ring) one.piece.Ring(one.middle, Mathf.Lerp(9.6f, 32f, 1f - Mathf.Pow(1f - v, 2.2f)), Mathf.Lerp(4f, 1.2f, v), v);
        else
        {
            Vector2 head = one.a * (8f + one.speed * (1f - Mathf.Exp(-5f * one.age)) / 5f) + new Vector2(0f, one.up - 60f * one.age * one.age);
            one.piece.Shard(one.middle, head - one.a * (one.length * (1f - 0.6f * v)), head, Mathf.Max(1f, 2.4f * one.size * (1f - 0.7f * v)), 1f - v * v * v);
        }
    }

    private bool Move(ref Spark one, float seconds)
    {
        one.age += seconds;
        if (one.age >= one.life) return false;
        one.speed.y -= Falls * seconds;
        one.speed *= Mathf.Max(0f, 1f - Drag * seconds);
        one.at += one.speed * seconds;
        float z = one.big * Mathf.Sin(Mathf.PI * one.age / one.life);
        GlowArt.Glide(one.drawn, cells, z > 0.75f ? 0 : z > 0.4f ? 1 : 2, one.at, Hangs);
        one.drawn.enabled = true;
        return true;
    }
}
