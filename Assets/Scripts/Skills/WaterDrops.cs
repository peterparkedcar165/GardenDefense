using System.Collections.Generic;
using UnityEngine;

// what the Waterlily's water leaves in the world (Tommy, 2027-01-01, GD - Waterlily Water Prompt): drops, little bubbles, the rings of a bubble
// that bursts, the splash on the ground and the ripples in her pond. each is on its own once it is out, whatever becomes of her or of the
// bubble. it lends out the pieces her bubbles are drawn with too, and runs the bubbles round insects (InsectBubble). places and speeds are
// in game pixels. one a level, game time, everything kept and used again
[DefaultExecutionOrder(200)]
public class WaterDrops : MonoBehaviour
{
    private const string Sheet = "Waterlily/WaterlilyDrops";
    // ten rows for each of the three sizes of a drop and of a little bubble, one for how bright it is
    private const int Lights = 10, Hangs = 3, LittleBubbles = 3;
    private const float Sways = 9f, SplashSeconds = 0.55f, RippleSeconds = 0.7f;
    private const float NoGround = float.NegativeInfinity;

    private enum RingKind { Pop, Splash, Ripple }

    private struct Drop
    {
        public SpriteRenderer drawn;
        // under 0 until it starts
        public float age, life, strong;
        public bool bubble, drawnIn, slowsAcrossOnly;
        public Vector2 at, speed;
        public float drag, falls, ground, start;
        // one that is drawn in: how far from at it starts and where, and how far it turns on its way
        public float angle, far, turns;
    }

    private struct Ring
    {
        public WaterPiece piece;
        public RingKind kind;
        public Vector2 at;
        public float size, since, life;
        public int ground;
    }

    private static WaterDrops shared;
    private readonly List<Drop> drops = new List<Drop>();
    private readonly Stack<SpriteRenderer> spareDrops = new Stack<SpriteRenderer>();
    private readonly List<Ring> rings = new List<Ring>();
    private readonly List<InsectBubble> held = new List<InsectBubble>();
    private readonly Stack<WaterPiece> sparePieces = new Stack<WaterPiece>();
    private float clock;

    private static WaterDrops Shared =>
        shared != null ? shared : shared = new GameObject("WaterDrops") { layer = LayerMask.NameToLayer("Ignore Raycast") }.AddComponent<WaterDrops>();
    // none any more as the level closes, and nothing new comes out then
    public static bool There => shared != null;

    public static void Load()
    {
        WaterPiece.Load();
        GlowArt.Sheet(Sheet);
    }

    // ---------- pieces to draw with ----------

    public static WaterPiece Take(int sortingLayer, int order)
    {
        WaterDrops all = Shared;
        WaterPiece piece = all.sparePieces.Count > 0 ? all.sparePieces.Pop() : new WaterPiece(all.transform);
        piece.Begin(sortingLayer, order);
        return piece;
    }

    public static void Give(ref WaterPiece piece)
    {
        if (piece != null && shared != null)
        {
            piece.Hide();
            shared.sparePieces.Push(piece);
        }
        piece = null;
    }

    public static void Hold(InsectBubble bubble) => Shared.held.Add(bubble);

    // ---------- drops and little bubbles ----------

    private static void Add(Drop one, int sortingLayer, int order)
    {
        WaterDrops all = Shared;
        one.drawn = all.spareDrops.Count > 0 ? all.spareDrops.Pop() : GlowArt.Make("Drop", all.transform, sortingLayer, all.gameObject.layer);
        one.drawn.sortingLayerID = sortingLayer;
        one.drawn.sortingOrder = order;
        one.drawn.enabled = false;
        all.drops.Add(one);
    }

    // drag: the share of its speed that it loses a second. falls: how much faster it falls each second
    public static void Throw(Vector2 at, Vector2 speed, float drag, float falls, float life, int sortingLayer, int order) =>
        Add(new Drop { at = at, speed = speed, drag = drag, falls = falls, life = life, strong = Random.value, ground = NoGround }, sortingLayer, order);

    // one that slows only across, and stays where it meets the ground
    public static void ThrowOnGround(Vector2 at, Vector2 speed, float drag, float falls, float life, float ground, int sortingLayer, int order) =>
        Add(new Drop { at = at, speed = speed, drag = drag, falls = falls, life = life, strong = Random.value, ground = ground, slowsAcrossOnly = true }, sortingLayer, order);

    // one that is drawn in to a place. angle, turns: in radians
    public static void DrawIn(Vector2 to, float angle, float far, float turns, float life, int sortingLayer, int order) =>
        Add(new Drop { drawnIn = true, at = to, angle = angle, far = far, turns = turns, life = life, strong = Random.value, ground = NoGround }, sortingLayer, order);

    // a little bubble: it sways. strongest: how big it can be, 0 to 1. waits: seconds until it starts
    public static void Bubble(Vector2 at, Vector2 speed, float drag, float life, float strongest, float waits, int sortingLayer, int order) =>
        Add(new Drop { bubble = true, at = at, speed = speed, drag = drag, life = life, strong = Random.Range(0f, strongest), age = -waits, start = Random.Range(0f, Mathf.PI * 2f), ground = NoGround }, sortingLayer, order);

    // ---------- rings ----------

    private static void Add(RingKind kind, Vector2 at, float size, float life, float waits, int ground, int sortingLayer, int order) =>
        Shared.rings.Add(new Ring { piece = Take(sortingLayer, order), kind = kind, at = at, size = size, life = life, since = -waits, ground = ground });

    // where a bubble of this radius bursts
    public static void Pop(Vector2 at, float size, float life, int sortingLayer, int order) => Add(RingKind.Pop, at, size, life, 0f, 0, sortingLayer, order);

    // along the ground
    public static void Splash(Vector2 at, float size, float waits, int sortingLayer, int order) => Add(RingKind.Splash, at, size, SplashSeconds, waits, 0, sortingLayer, order);

    // in the water she floats in, on its own layer among the reflections, so only open water has it: the bank, the grass and she herself
    // cover it. none on a level whose water has no reflections, as nothing marks the water there
    public static void Ripple(Vector2 at, float size, int ground)
    {
        if (WaterReflections.Shown(out int sortingLayer, out int order)) Add(RingKind.Ripple, at, size, RippleSeconds, 0f, ground, sortingLayer, order);
    }

    // drops every way from where a small bubble bursts, less far up and down, and some more upward
    public static void Burst(Vector2 at, int count, float speed, float leastUp, float mostUp, float falls, int sortingLayer, int order)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), fast = speed * Random.Range(0.3f, 1f);
            Throw(at, new Vector2(Mathf.Cos(a) * fast, Mathf.Sin(a) * fast * 0.6f + Random.Range(leastUp, mostUp)), 0.8f, falls, Random.Range(0.45f, 0.95f), sortingLayer, order);
        }
    }

    // the bubble of her attack where it hits or breaks, and again for an echo seed
    private const float AttackPop = 21f, AttackPopSeconds = 0.34f;
    public static void AttackBurst(Vector2 at, int sortingLayer, int order)
    {
        Pop(at, AttackPop, AttackPopSeconds, sortingLayer, order);
        Burst(at, 18, 110f, 36f, 120f, 330f, sortingLayer, order + 1);
    }

    // ---------- every frame ----------

    private void LateUpdate()
    {
        float seconds = Time.deltaTime;
        if (seconds <= 0f) return;
        clock += seconds;
        for (int i = held.Count - 1; i >= 0; i--)
            if (!held[i].Step(seconds)) held.RemoveAt(i);
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            Ring ring = rings[i];
            ring.since += seconds;
            rings[i] = ring;
            if (ring.since < 0f) continue;
            if (ring.since < ring.life && (ring.kind != RingKind.Ripple || WaterReflections.Shown(out _, out _))) { Show(ring); continue; }
            Give(ref ring.piece);
            rings[i] = rings[rings.Count - 1];
            rings.RemoveAt(rings.Count - 1);
        }
        Sprite[] cells = GlowArt.Sheet(Sheet);
        for (int i = drops.Count - 1; i >= 0; i--)
        {
            Drop one = drops[i];
            one.age += seconds;
            if (one.age >= one.life)
            {
                one.drawn.enabled = false;
                spareDrops.Push(one.drawn);
                drops[i] = drops[drops.Count - 1];
                drops.RemoveAt(drops.Count - 1);
                continue;
            }
            if (one.age >= 0f) Move(ref one, seconds);
            drops[i] = one;
            if (one.age < 0f) continue;
            float v = one.age / one.life, strong = one.bubble ? one.strong : one.strong * (1f - 0.4f * v);
            int light = Mathf.RoundToInt(Lights * Mathf.SmoothStep(0f, 1f, one.drawnIn ? v / 0.25f : (1f - v) / 0.4f));
            one.drawn.enabled = light > 0;
            if (light <= 0) continue;
            int kind = one.bubble ? LittleBubbles + (strong > 0.75f ? 0 : strong > 0.35f ? 1 : 2) : strong > 0.66f ? 0 : strong > 0.33f ? 1 : 2;
            GlowArt.Glide(one.drawn, cells, kind * Lights + light - 1, one.drawnIn ? DrawnIn(one, v) : one.at, Hangs);
        }
    }

    private static Vector2 DrawnIn(Drop one, float v)
    {
        float a = one.angle + one.turns * v;
        return one.at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (one.far * (1f - v * v));
    }

    private void Move(ref Drop one, float seconds)
    {
        if (one.drawnIn) return;
        one.speed.y -= one.falls * seconds;
        float keeps = Mathf.Max(0f, 1f - one.drag * seconds);
        one.speed.x *= keeps;
        if (!one.slowsAcrossOnly) one.speed.y *= keeps;
        float was = one.at.y;
        one.at += one.speed * seconds;
        if (one.bubble) one.at.x += Mathf.Cos(5f * clock + one.start) * Sways * seconds;
        // on its way down it stops at the ground, where it lies and fades
        if (one.speed.y >= 0f || one.at.y > one.ground) return;
        one.at.y = was > one.ground ? one.ground : was;
        one.speed = Vector2.zero;
        one.falls = 0f;
        one.ground = NoGround;
    }

    private static void Show(Ring ring)
    {
        switch (ring.kind)
        {
            case RingKind.Pop: ring.piece.Pop(ring.at, ring.size, ring.since, ring.life); break;
            case RingKind.Splash: ring.piece.Splash(ring.at, ring.size, ring.since); break;
            default: ring.piece.Ripple(ring.at, ring.size, ring.since, ring.ground); break;
        }
    }
}
