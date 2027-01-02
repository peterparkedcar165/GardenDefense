using System.Collections.Generic;
using UnityEngine;

// the Snowdrop's ice in the world (Tommy, 2027-01-02, GD - Snowdrop Ice Prompt): it runs what shows his snowball, his charge, his beam and his
// bond (IceShow), plays the stars and rings that go off once, and moves the flakes, the sparkles and the soft snow, which are on their own
// once they are out. it lends out the pieces all of it is drawn with. places and speeds are in game pixels, up is up. one a level, game
// time, everything kept and used again. after BodyLights, so every body is where it is drawn
[DefaultExecutionOrder(212)]
public class SnowdropLights : MonoBehaviour
{
    private const string Sheet = "Snowdrop/SnowBits";
    // the rows of his sheet: four sizes of flakes, biggest first, then three of sparkles. how far left of and under its pixel a cell starts
    private const int SparkleRow = 4, Hangs = 5;
    // how much light a bit adds, if nothing else is said
    private const float FlakeGlow = 0.05f, SparkleGlow = 0.15f;
    public const float Solid = 0.8f;

    // what is drawn in goes there, also when it moves
    public class Point { public Vector2 at; }

    // what goes off once: as his snowball hits, as a Snow Mark is set off, and the rings that close in as he charges
    public enum Flash { BallRing, BallStar, MarkStar, MarkFlake, ChargeRing }
    private static readonly float[] FlashSeconds = { 0.32f, 0.22f, 0.26f, 0.55f, 0.4f };

    private struct Burst
    {
        public Flash kind;
        public IcePiece piece;
        public Vector2 at;
        public float age;
    }

    private struct Bit
    {
        public SpriteRenderer drawn;
        public bool sparkle;
        public Vector2 at, speed;
        // under 0 until it starts
        public float age, life;
        // drag: the share of its speed it loses a second. falls: how much faster it falls each second
        public float big, drag, falls, sways, start;
        // one that is drawn in: how far from the point it starts and where, and how far it turns on its way
        public Point into;
        public float angle, far, turns;
    }

    private static SnowdropLights shared;
    private static readonly Dictionary<float, Material> looks = new Dictionary<float, Material>();
    private static readonly int GlowId = Shader.PropertyToID("_Glow");

    private readonly List<IceShow> shows = new List<IceShow>();
    private readonly List<Burst> bursts = new List<Burst>();
    private readonly List<IceCloud> clouds = new List<IceCloud>();
    private readonly List<Bit> bits = new List<Bit>();
    private readonly Stack<IcePiece> sparePieces = new Stack<IcePiece>();
    private readonly Stack<IceCloud> spareClouds = new Stack<IceCloud>();
    private readonly Stack<SpriteRenderer> spareBits = new Stack<SpriteRenderer>();
    private Sprite[] cells;
    private float clock;

    private static SnowdropLights Shared
    {
        get
        {
            if (shared != null) return shared;
            SnowBondLight.Forget();
            return shared = new GameObject("SnowdropLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<SnowdropLights>();
        }
    }

    public static void Load()
    {
        IcePiece.Load();
        GlowArt.Sheet(Sheet);
        Look(FlakeGlow);
        Look(SparkleGlow);
    }

    public static void Add(IceShow show) => Shared.shows.Add(show);

    // ---------- pieces to draw with ----------

    public static IcePiece Take(int sortingLayer, int order)
    {
        SnowdropLights all = Shared;
        IcePiece piece = all.sparePieces.Count > 0 ? all.sparePieces.Pop() : new IcePiece(all.transform);
        piece.Sort(sortingLayer, order);
        return piece;
    }

    public static void Give(ref IcePiece piece)
    {
        if (piece != null && shared != null)
        {
            piece.Hide();
            shared.sparePieces.Push(piece);
        }
        piece = null;
    }

    // soft snow: to add puffs to, until it is let go
    public static IceCloud Cloud(int sortingLayer, int order, float solid = Solid)
    {
        SnowdropLights all = Shared;
        IceCloud cloud = all.spareClouds.Count > 0 ? all.spareClouds.Pop() : new IceCloud();
        cloud.Begin(sortingLayer, order, solid);
        all.clouds.Add(cloud);
        return cloud;
    }

    // one cell of his sheet, for who moves it itself (his bond, a marked insect)
    public static SpriteRenderer TakeBit(int sortingLayer, int order, Material look)
    {
        SnowdropLights all = Shared;
        SpriteRenderer drawn = all.spareBits.Count > 0 ? all.spareBits.Pop() : GlowArt.Make("Bit", all.transform, sortingLayer, all.gameObject.layer, look);
        drawn.sortingLayerID = sortingLayer;
        drawn.sortingOrder = order;
        if (drawn.sharedMaterial != look) drawn.sharedMaterial = look;
        drawn.enabled = false;
        return drawn;
    }

    public static void GiveBit(SpriteRenderer drawn)
    {
        if (drawn == null || shared == null) return;
        drawn.enabled = false;
        shared.spareBits.Push(drawn);
    }

    public static Sprite[] Cells => GlowArt.Sheet(Sheet);

    // the look of the bits that add this much light: one for all of them, so they go out together
    public static Material Look(float glow)
    {
        if (looks.TryGetValue(glow, out Material look) && look != null) return look;
        Material made = Resources.Load<Material>("SnowdropIceBit");
        if (made == null) return null;
        look = new Material(made) { name = "SnowdropIceBit" };
        look.SetFloat(GlowId, glow);
        looks[glow] = look;
        return look;
    }

    // solid: 0 to 1
    public static void Place(SpriteRenderer drawn, Sprite[] cells, int row, Vector2 at, float solid)
    {
        drawn.enabled = solid > 0f;
        if (solid <= 0f) return;
        drawn.color = new Color(1f, 1f, 1f, solid);
        GlowArt.Glide(drawn, cells, row, at, Hangs);
    }

    // on a body
    public static void Place(BodySpot on, int row, Vector2 at, float solid, float glow, bool inFront, int order)
    {
        if (solid > 0f) on.Spark(Cells, row, at, Hangs, inFront, order, Look(glow)).color = new Color(1f, 1f, 1f, solid);
    }

    // the row of a sparkle. big: how big it can be. v: 0 to 1 over its life
    public static int SparkleOf(float big, float v)
    {
        float z = big * Mathf.Sin(Mathf.PI * v);
        return SparkleRow + (z > 0.75f ? 0 : z > 0.4f ? 1 : 2);
    }

    // ---------- once ----------

    public static void Play(Flash kind, Vector2 at, int sortingLayer, int order) =>
        Shared.bursts.Add(new Burst { kind = kind, piece = Take(sortingLayer, order), at = at });

    private static void Draw(in Burst one)
    {
        float v = one.age / FlashSeconds[(int)one.kind], left = 1f - v;
        switch (one.kind)
        {
            case Flash.BallRing: one.piece.Ring(one.at, 6f + 14f * (1f - Mathf.Pow(left, 2.2f)), Mathf.Lerp(4f, 1.2f, v), v); break;
            case Flash.BallStar: one.piece.Star(one.at, 20f, 6f, 0.3f, v); break;
            case Flash.MarkStar: one.piece.Star(one.at, 24f, 6f, 0.5f, v); break;
            case Flash.MarkFlake: one.piece.Flake(one.at, 24f, 0.5f + 0.4f * v, 2.2f, Mathf.Pow(left, 1.1f), 1f, Mathf.SmoothStep(0f, 1f, 6f * v)); break;
            default: one.piece.Ring(one.at, Mathf.Lerp(36.8f, 4f, Mathf.SmoothStep(0f, 1f, v)), Mathf.Lerp(1.2f, 3f, v), 0.25f * left); break;
        }
    }

    // ---------- flakes and sparkles ----------

    // late: the share of its life it may start late, at most
    public static void Fall(Vector2 at, int sortingLayer, int order, float late = 0f) =>
        Fall(at, Vector2.zero, Random.Range(0.7f, 1.5f), sortingLayer, order, late);

    // a falling flake with a speed of its own on top
    public static void Fall(Vector2 at, Vector2 speed, float life, int sortingLayer, int order, float late = 0f) =>
        Shared.Out(new Bit
        {
            at = at, speed = speed + new Vector2(Random.Range(-8f, 8f), -Random.Range(6f, 22f)), big = Random.value, sways = 9f,
            start = Random.Range(0f, Mathf.PI * 2f), life = life, age = -Random.Range(0f, late) * life
        }, sortingLayer, order);

    // one that is thrown: it slows down and falls faster and faster
    public static void Throw(Vector2 at, Vector2 speed, float drag, float falls, float big, float life, int sortingLayer, int order) =>
        Shared.Out(new Bit { at = at, speed = speed, drag = drag, falls = falls, big = big, sways = 9f, start = Random.Range(0f, Mathf.PI * 2f), life = life }, sortingLayer, order);

    // one that blows along, straight
    public static void Blow(bool sparkle, Vector2 at, Vector2 speed, float big, float life, int sortingLayer, int order) =>
        Shared.Out(new Bit { sparkle = sparkle, at = at, speed = speed, big = big, life = life }, sortingLayer, order);

    // one that is drawn in from somewhere round the point. turns: in radians
    public static void DrawIn(Point into, bool sparkle, float far, float turns, float big, float life, int sortingLayer, int order) =>
        Shared.Out(new Bit { sparkle = sparkle, into = into, angle = Random.Range(0f, Mathf.PI * 2f), far = far, turns = turns, big = big, life = life }, sortingLayer, order);

    private void Out(Bit one, int sortingLayer, int order)
    {
        one.drawn = TakeBit(sortingLayer, order, Look(one.sparkle ? SparkleGlow : FlakeGlow));
        bits.Add(one);
    }

    // ---------- every frame ----------

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        cells = Cells;
        for (int i = shows.Count - 1; i >= 0; i--)
            if (!shows[i].Step(seconds)) shows.RemoveAt(i);
        for (int i = clouds.Count - 1; i >= 0; i--)
        {
            if (clouds[i].Step(seconds, clock)) continue;
            spareClouds.Push(clouds[i]);
            clouds.RemoveAt(i);
        }
        for (int i = bursts.Count - 1; i >= 0; i--)
        {
            Burst one = bursts[i];
            if (one.age < FlashSeconds[(int)one.kind])
            {
                Draw(one);
                one.age += seconds;
                bursts[i] = one;
                continue;
            }
            Give(ref one.piece);
            bursts.RemoveAt(i);
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit one = bits[i];
            if (Move(ref one, seconds)) { bits[i] = one; continue; }
            GiveBit(one.drawn);
            bits[i] = bits[bits.Count - 1];
            bits.RemoveAt(bits.Count - 1);
        }
    }

    private bool Move(ref Bit one, float seconds)
    {
        one.age += seconds;
        if (one.age < 0f) return true;
        if (one.age >= one.life) return false;
        float v = one.age / one.life;
        if (one.into != null)
        {
            float a = one.angle + one.turns * v;
            one.at = one.into.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (one.far * (1f - v * v));
        }
        else
        {
            one.speed.y -= one.falls * seconds;
            one.speed *= Mathf.Max(0f, 1f - one.drag * seconds);
            one.at += one.speed * seconds;
            if (one.sways > 0f) one.at.x += Mathf.Cos(one.start + 5f * one.age) * one.sways * seconds;
        }
        if (one.sparkle) Place(one.drawn, cells, SparkleOf(one.big, v), one.at, 1f);
        else Place(one.drawn, cells, one.big > 1f ? 0 : one.big > 0.66f ? 1 : one.big > 0.33f ? 2 : 3, one.at, Mathf.Min(1f, (1f - v) / 0.35f) * Mathf.Min(1f, v / 0.08f));
        return true;
    }
}

// something of his that SnowdropLights runs
public abstract class IceShow
{
    // seconds: of game time since the last frame, never 0. false once it is over: it has given back its pieces by then
    public abstract bool Step(float seconds);
}
