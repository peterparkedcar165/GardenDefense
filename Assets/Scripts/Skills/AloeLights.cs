using System.Collections.Generic;
using UnityEngine;

// the Aloe Vera's gel in the world (Tommy, 2027-01-02, GD - Aloe Vera Gel Prompt, his Droplet 1, Puddles 1 and Hydrating Tsunami 1): it lends out the
// pieces her droplet, her puddles and her Tsunami are drawn with (DropletGel, PuddleGel, TsunamiGel), plays what goes off once, and moves the
// drops, bubbles, sparkles and crosses, which are on their own once they are out. places and speeds are in game pixels, up is up. one a level,
// game time, everything kept and used again
[DefaultExecutionOrder(215)]
public class AloeLights : MonoBehaviour
{
    private const string Sheet = "AloeVera/GelBits";
    // how far left of and under its pixel a cell of his sheet starts
    private const int Hangs = 3;
    // on the ground, under everything that stands on it: the water behind her wave, her puddles (AloePuddle), and the wave of a burst
    public const string GroundLayer = "Non-Colliders_Ground", BodyLayer = "Plants";
    public const int WakeOrder = 19, RingOrder = 22;
    // over the bodies: what flies off, and the same for her wave, which is over everything
    public const int CrownOrder = 5, StarOrder = 6, BitOrder = 7, WaveOrder = 50, CrestCrownOrder = 51, CrestOrder = 52;
    private const float BubbleSways = 9f;

    public enum Kind { Drop, Bubble, Sparkle, Cross }
    // what its look is told with its colour: a sparkle adds more light than a drop, a cross is a healing one (AloeGelBit.shader)
    private static readonly Color[] Told = { new Color(0f, 0f, 0f), new Color(0f, 0f, 0f), new Color(0f, 1f, 0f), new Color(1f, 0f, 0f) };

    private struct Bit
    {
        public SpriteRenderer drawn;
        public Kind kind;
        public Vector2 at, speed;
        // drag: the share of its speed it loses a second. falls: how much faster it falls each second. start: of its sway. age: under 0
        // until it starts
        public float big, drag, falls, start, age, life;
    }

    private enum Shape { Ring, Star, Crown }

    private struct Flash
    {
        public Shape shape;
        public AloePiece piece;
        public Vector2 middle;
        // a crown that goes along with this insect
        public Insect on;
        public float size, high, age, life;
    }

    private static AloeLights shared;
    private static Material bitLook;

    private readonly List<Bit> bits = new List<Bit>();
    private readonly List<Flash> flashes = new List<Flash>();
    private readonly List<TsunamiGel> waves = new List<TsunamiGel>();
    private readonly Stack<AloePiece> sparePieces = new Stack<AloePiece>();
    private readonly Stack<SpriteRenderer> spareBits = new Stack<SpriteRenderer>();
    private Sprite[] cells;
    private int ground, body;
    private float clock;

    private static AloeLights Shared => shared != null ? shared
        : shared = new GameObject("AloeLights") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<AloeLights>();

    public static int Ground => Shared.ground;
    public static int Bodies => Shared.body;

    private void Awake()
    {
        ground = SortingLayer.NameToID(GroundLayer);
        body = SortingLayer.NameToID(BodyLayer);
    }

    public static void Load()
    {
        AloePiece.Load();
        GlowArt.Sheet(Sheet);
        if (bitLook == null) bitLook = Resources.Load<Material>("AloeGelBit");
    }

    public static AloePiece Take(int sortingLayer, int order, bool inPots = false)
    {
        AloeLights all = Shared;
        AloePiece piece = all.sparePieces.Count > 0 ? all.sparePieces.Pop() : new AloePiece(all.transform);
        piece.Sort(sortingLayer, order, inPots);
        return piece;
    }

    public static void Give(ref AloePiece piece)
    {
        if (piece != null && shared != null)
        {
            piece.Hide();
            shared.sparePieces.Push(piece);
        }
        piece = null;
    }

    public static void Add(TsunamiGel wave) => Shared.waves.Add(wave);

    // ---------- once ----------

    // her droplet bursts. at: on the ground. up: how high over it, for a flyer. area: its radius. the wave is on the ground in any case
    // (the prompt's proposal)
    public static void Burst(Vector2 at, float up, float area)
    {
        AloeLights all = Shared;
        all.Play(new Flash { shape = Shape.Ring, middle = at, size = area, life = 0.4f }, all.ground, RingOrder);
        at.y += up;
        all.Play(new Flash { shape = Shape.Star, middle = at + new Vector2(0f, 10f), size = 46f, life = 0.26f }, all.body, StarOrder);
        Throw(at + new Vector2(0f, 6f), 70, 1.5f * area, 130f);
        for (int i = 0; i < 22; i++) Bubble(at + Vector2.Scale(Random.insideUnitCircle, new Vector2(0.6f, 0.36f) * area));
    }

    // gel that jumps up. late: seconds until it does. on: the insect it goes along with
    public static void Crown(Vector2 at, float radius, float high, float life, int order = CrownOrder, float late = 0f, Insect on = null) =>
        Shared.Play(new Flash { shape = Shape.Crown, middle = at, size = radius, high = high, life = life, age = -late, on = on }, Shared.body, order);

    private void Play(Flash one, int sortingLayer, int order)
    {
        one.piece = Take(sortingLayer, order);
        flashes.Add(one);
    }

    // ---------- small pieces ----------

    // drops thrown out any way, and up
    public static void Throw(Vector2 at, int count, float speed, float up, int order = BitOrder)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), s = speed * Random.Range(0.35f, 1f);
            Drop(at, new Vector2(Mathf.Cos(a) * s, Mathf.Sin(a) * s * 0.75f + up * Random.Range(0.3f, 1f)), Random.value, 0.5f, 260f, Random.Range(0.45f, 0.9f), order);
        }
    }

    public static void Drop(Vector2 at, Vector2 speed, float big, float drag, float falls, float life, int order = BitOrder) =>
        Shared.Out(new Bit { kind = Kind.Drop, at = at, speed = speed, big = big, drag = drag, falls = falls, life = life }, order);

    public static void Bubble(Vector2 at) =>
        Shared.Out(new Bit { kind = Kind.Bubble, at = at, speed = new Vector2(Random.Range(-8f, 8f), Random.Range(10f, 32f)), big = Random.value, start = Random.Range(0f, Mathf.PI * 2f), life = Random.Range(0.5f, 1.2f) }, BitOrder);

    public static void Sparkle(Vector2 at, Vector2 speed, float big, float life) =>
        Shared.Out(new Bit { kind = Kind.Sparkle, at = at, speed = speed, big = big, life = life }, BitOrder);

    // rises: how fast
    public static void Cross(Vector2 at, float rises, float life, float late = 0f) =>
        Shared.Out(new Bit { kind = Kind.Cross, at = at, speed = new Vector2(0f, rises), big = Random.value, life = life, age = -late }, BitOrder);

    private void Out(Bit one, int order)
    {
        one.drawn = spareBits.Count > 0 ? spareBits.Pop() : GlowArt.Make("Bit", transform, body, gameObject.layer, bitLook);
        one.drawn.sortingOrder = order;
        one.drawn.enabled = false;
        bits.Add(one);
    }

    // ---------- every frame ----------

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        cells = GlowArt.Sheet(Sheet);
        for (int i = waves.Count - 1; i >= 0; i--)
            if (!waves[i].Step(seconds, clock)) waves.RemoveAt(i);
        for (int i = flashes.Count - 1; i >= 0; i--)
        {
            Flash one = flashes[i];
            if (one.age < one.life)
            {
                if (one.age >= 0f) Draw(ref one);
                one.age += seconds;
                flashes[i] = one;
                continue;
            }
            Give(ref one.piece);
            flashes.RemoveAt(i);
        }
        for (int i = bits.Count - 1; i >= 0; i--)
        {
            Bit one = bits[i];
            if (Move(ref one, seconds)) { bits[i] = one; continue; }
            one.drawn.enabled = false;
            spareBits.Push(one.drawn);
            bits[i] = bits[bits.Count - 1];
            bits.RemoveAt(bits.Count - 1);
        }
    }

    private static void Draw(ref Flash one)
    {
        float v = one.age / one.life;
        if (one.shape == Shape.Ring) { one.piece.Ring(one.middle, one.size, v); return; }
        if (one.shape == Shape.Star) { one.piece.Star(one.middle, one.size, 8f, 0.3f, v); return; }
        // once the insect is gone it stays where that was
        if (one.on != null)
        {
            if (!BodySpot.Shows(one.on)) { one.piece.Hide(); return; }
            one.middle = FallDust.LowestOf(one.on);
        }
        one.piece.Crown(one.middle, one.size, one.high, v);
    }

    private bool Move(ref Bit one, float seconds)
    {
        one.age += seconds;
        if (one.age < 0f) return true;
        if (one.age >= one.life) return false;
        one.speed.y -= one.falls * seconds;
        one.speed *= Mathf.Max(0f, 1f - one.drag * seconds);
        one.at += one.speed * seconds;
        if (one.kind == Kind.Bubble) one.at.x += BubbleSways * Mathf.Cos(one.start + 5f * one.age) * seconds;
        float v = one.age / one.life, left = 1f - v, solid, z;
        int row;
        switch (one.kind)
        {
            case Kind.Drop:
                z = one.big * (1f - 0.4f * v);
                row = z > 0.66f ? 0 : z > 0.33f ? 1 : 2;
                solid = Mathf.SmoothStep(0f, 1f, left / 0.4f);
                break;
            case Kind.Bubble:
                row = one.big > 0.75f ? 3 : one.big > 0.35f ? 4 : 5;
                solid = 0.95f * Mathf.SmoothStep(0f, 1f, left / 0.4f);
                break;
            case Kind.Sparkle:
                z = one.big * Mathf.Sin(Mathf.PI * v);
                row = z > 0.75f ? 6 : z > 0.4f ? 7 : 8;
                solid = 1f;
                break;
            default:
                row = one.big > 0.5f ? 9 : 10;
                solid = Mathf.Min(1f, left / 0.4f) * Mathf.Min(1f, v / 0.12f);
                break;
        }
        one.drawn.enabled = solid > 0f;
        if (solid <= 0f) return true;
        Color told = Told[(int)one.kind];
        told.a = solid;
        one.drawn.color = told;
        GlowArt.Glide(one.drawn, cells, row, one.at, Hangs);
        return true;
    }
}
